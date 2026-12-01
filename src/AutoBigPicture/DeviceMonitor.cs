using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AutoBigPicture;

internal sealed class DeviceMonitor : NativeWindow, IDisposable
{
    private const int WmDeviceChange = 0x0219;
    private const int WmHotkey = 0x0312;
    private const int DbtDeviceArrival = 0x8000;
    private const int DbtDeviceRemoveComplete = 0x8004;
    private const int DbtDeviceTypeInterface = 0x00000005;
    private const int DeviceNotifyWindowHandle = 0x00000000;
    private const int HotkeyId = 1;
    private const int MaxNotificationSize = 64 * 1024;
    private const int MaxDetailSize = 32 * 1024;
    private const uint DigcfPresent = 0x00000002;
    private const uint DigcfDeviceInterface = 0x00000010;

    private static readonly Guid[] InterfaceGuids =
    [
        new("4D1E55B2-F16F-11CF-88CB-001111000030"),
        new("A5DCBF10-6530-11D2-901F-00C04FB951ED"),
    ];

    private static readonly int DeviceInterfaceNameOffset =
        Marshal.OffsetOf<DEV_BROADCAST_DEVICEINTERFACE_W>(
            nameof(DEV_BROADCAST_DEVICEINTERFACE_W.dbcc_name)).ToInt32();

    private static readonly int DetailPathOffset =
        Marshal.OffsetOf<SP_DEVICE_INTERFACE_DETAIL_DATA_W>(
            nameof(SP_DEVICE_INTERFACE_DETAIL_DATA_W.DevicePath)).ToInt32();

    private readonly object _gate = new();
    private readonly Action<string> _log;
    private readonly List<IntPtr> _notificationHandles = [];
    private readonly Dictionary<string, DeviceRule> _presentDevices = new(StringComparer.OrdinalIgnoreCase);
    private DeviceRuleMatcher.CompiledRule[] _compiledRules = [];
    private uint _hotkeyModifiers;
    private Keys _hotkeyKey;
    private string _hotkeyText = "";
    private bool _hasHotkey;
    private bool _hotkeyRegistered;
    private bool _started;
    private bool _shutdown;

    public DeviceMonitor(IEnumerable<DeviceRule> rules, Action<string> log)
    {
        _log = log;
        SetRules(rules);
    }

    public void Start()
    {
        if (_started || _shutdown)
        {
            return;
        }

        try
        {
            CreateHandle(new CreateParams());
            RegisterNotifications();
            RebuildPresence();
            ApplyHotkey();
            _started = true;
        }
        catch
        {
            Shutdown();
            throw;
        }
    }

    public event Action<DeviceRule, string>? ControllerArrived;
    public event Action<DeviceRule, string>? ControllerRemoved;
    public event Action<string>? DeviceEvent;
    public event Action? HotkeyPressed;

    public bool HasPresentController
    {
        get
        {
            lock (_gate)
            {
                return _presentDevices.Count > 0;
            }
        }
    }

    public bool HotkeyRegistered => _hotkeyRegistered;

    public void SetRules(IEnumerable<DeviceRule> rules)
    {
        DeviceRuleMatcher.CompiledRule[] compiled = DeviceRuleMatcher.Compile(rules);
        lock (_gate)
        {
            _compiledRules = compiled;
            _presentDevices.Clear();
        }

        if (Handle != IntPtr.Zero)
        {
            RebuildPresence();
        }
    }

    public void SetHotkey(string hotkey)
    {
        if (_shutdown)
        {
            return;
        }

        if (!HotkeyParser.TryParse(hotkey, out uint modifiers, out Keys key))
        {
            _log($"Invalid hotkey: {hotkey}");
            return;
        }

        _hotkeyModifiers = modifiers;
        _hotkeyKey = key;
        _hotkeyText = hotkey;
        _hasHotkey = true;
        ApplyHotkey();
    }

    public bool IsControllerPresent()
    {
        if (_shutdown)
        {
            return false;
        }

        DeviceRuleMatcher.CompiledRule[] rules = GetRulesSnapshot();
        return EnumerateInterfacePaths()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Any(path => DeviceRuleMatcher.Match(DeviceRuleMatcher.Normalize(path), rules) is not null);
    }

    private void ApplyHotkey()
    {
        if (_shutdown || !_hasHotkey || Handle == IntPtr.Zero)
        {
            return;
        }

        if (_hotkeyRegistered)
        {
            UnregisterHotKey(Handle, HotkeyId);
            _hotkeyRegistered = false;
        }

        _hotkeyRegistered = RegisterHotKey(Handle, HotkeyId, _hotkeyModifiers, (uint)_hotkeyKey);
        if (!_hotkeyRegistered)
        {
            _log($"Could not register hotkey {_hotkeyText}: " +
                 new Win32Exception(Marshal.GetLastWin32Error()).Message);
        }
    }

    private void Shutdown()
    {
        if (_shutdown)
        {
            return;
        }

        _shutdown = true;
        _started = false;
        if (_hotkeyRegistered && Handle != IntPtr.Zero)
        {
            UnregisterHotKey(Handle, HotkeyId);
            _hotkeyRegistered = false;
        }

        foreach (IntPtr handle in _notificationHandles)
        {
            UnregisterDeviceNotification(handle);
        }

        _notificationHandles.Clear();
        DeviceEvent = null;
        ControllerArrived = null;
        ControllerRemoved = null;
        HotkeyPressed = null;

        lock (_gate)
        {
            _presentDevices.Clear();
        }

        if (Handle != IntPtr.Zero)
        {
            DestroyHandle();
        }
    }

    public void Dispose()
    {
        Shutdown();
        GC.SuppressFinalize(this);
    }

    protected override void WndProc(ref Message m)
    {
        if (_shutdown)
        {
            base.WndProc(ref m);
            return;
        }

        if (m.Msg == WmHotkey)
        {
            if (m.WParam.ToInt32() == HotkeyId)
            {
                HotkeyPressed?.Invoke();
            }

            return;
        }

        if (m.Msg == WmDeviceChange && m.LParam != IntPtr.Zero)
        {
            long eventType = m.WParam.ToInt64();
            if (Marshal.ReadInt32(m.LParam) < Marshal.SizeOf<DEV_BROADCAST_HDR>())
            {
                base.WndProc(ref m);
                return;
            }

            var header = Marshal.PtrToStructure<DEV_BROADCAST_HDR>(m.LParam);
            if (header.dbch_devicetype == DbtDeviceTypeInterface &&
                header.dbch_size >= DeviceInterfaceNameOffset + sizeof(char) &&
                header.dbch_size <= MaxNotificationSize)
            {
                int maxChars = (header.dbch_size - DeviceInterfaceNameOffset) / sizeof(char);
                string path = ReadNulTerminatedUnicode(
                    IntPtr.Add(m.LParam, DeviceInterfaceNameOffset),
                    maxChars);
                if (eventType == DbtDeviceArrival)
                {
                    HandleArrival(path);
                }
                else if (eventType == DbtDeviceRemoveComplete)
                {
                    HandleRemoval(path);
                }
            }
        }

        base.WndProc(ref m);
    }

    internal static string ReadNulTerminatedUnicode(IntPtr address, int maxChars)
    {
        if (maxChars <= 0)
        {
            return "";
        }

        string raw = Marshal.PtrToStringUni(address, maxChars) ?? "";
        int terminator = raw.IndexOf('\0');
        return terminator >= 0 ? raw[..terminator] : raw;
    }

    private DeviceRuleMatcher.CompiledRule[] GetRulesSnapshot()
    {
        lock (_gate)
        {
            return _compiledRules;
        }
    }

    private void HandleArrival(string path)
    {
        string normalized = DeviceRuleMatcher.Normalize(path);
        DeviceRule? rule = DeviceRuleMatcher.Match(normalized, GetRulesSnapshot());
        if (rule is null)
        {
            if (DeviceRuleMatcher.HasVendorId(normalized))
            {
                DeviceEvent?.Invoke($"Ignored device arrival: {DeviceRuleMatcher.Describe(path)}");
            }

            return;
        }

        bool isNew;
        lock (_gate)
        {
            isNew = !_presentDevices.ContainsKey(normalized);
            _presentDevices[normalized] = rule;
        }

        if (!isNew)
        {
            return;
        }

        DeviceEvent?.Invoke($"Controller arrival [{rule.Name}]: {DeviceRuleMatcher.Describe(path)}");
        if (rule.LaunchOnArrival)
        {
            ControllerArrived?.Invoke(rule, normalized);
        }
    }

    private void HandleRemoval(string path)
    {
        string normalized = DeviceRuleMatcher.Normalize(path);
        DeviceRule? removedRule;
        lock (_gate)
        {
            removedRule = _presentDevices.TryGetValue(normalized, out DeviceRule? rule) ? rule : null;
            if (removedRule is not null)
            {
                _presentDevices.Remove(normalized);
            }
        }

        if (removedRule is null)
        {
            if (DeviceRuleMatcher.HasVendorId(normalized))
            {
                DeviceEvent?.Invoke($"Ignored device removal: {DeviceRuleMatcher.Describe(path)}");
            }

            return;
        }

        DeviceEvent?.Invoke($"Controller removal [{removedRule.Name}]: {DeviceRuleMatcher.Describe(path)}");
        if (removedRule.CloseOnRemoval && !HasPresentController)
        {
            ControllerRemoved?.Invoke(removedRule, normalized);
        }
    }

    private void RebuildPresence()
    {
        DeviceRuleMatcher.CompiledRule[] rules = GetRulesSnapshot();
        var present = new Dictionary<string, DeviceRule>(StringComparer.OrdinalIgnoreCase);
        var messages = new List<string>();
        foreach (string path in EnumerateInterfacePaths().Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string normalized = DeviceRuleMatcher.Normalize(path);
            DeviceRule? rule = DeviceRuleMatcher.Match(normalized, rules);
            if (rule is null)
            {
                continue;
            }

            present[normalized] = rule;
            messages.Add($"Controller present [{rule.Name}]: {DeviceRuleMatcher.Describe(path)}");
        }

        lock (_gate)
        {
            _presentDevices.Clear();
            foreach (KeyValuePair<string, DeviceRule> pair in present)
            {
                _presentDevices[pair.Key] = pair.Value;
            }
        }

        foreach (string message in messages)
        {
            DeviceEvent?.Invoke(message);
        }
    }

    private List<string> EnumerateInterfacePaths()
    {
        List<string> paths = [];
        foreach (Guid interfaceGuid in InterfaceGuids)
        {
            Guid interfaceGuidCopy = interfaceGuid;
            IntPtr deviceInfoSet = SetupDiGetClassDevs(
                ref interfaceGuidCopy,
                IntPtr.Zero,
                IntPtr.Zero,
                DigcfPresent | DigcfDeviceInterface);

            if (deviceInfoSet == IntPtr.Zero || deviceInfoSet == new IntPtr(-1))
            {
                continue;
            }

            try
            {
                var interfaceData = new SP_DEVICE_INTERFACE_DATA
                {
                    cbSize = Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>(),
                };

                for (uint index = 0; SetupDiEnumDeviceInterfaces(
                         deviceInfoSet,
                         IntPtr.Zero,
                         ref interfaceGuidCopy,
                         index,
                         ref interfaceData);
                     index++)
                {
                    var deviceInfoData = new SP_DEVINFO_DATA
                    {
                        cbSize = Marshal.SizeOf<SP_DEVINFO_DATA>(),
                    };

                    SetupDiGetDeviceInterfaceDetail(
                        deviceInfoSet,
                        ref interfaceData,
                        IntPtr.Zero,
                        0,
                        out uint requiredSize,
                        ref deviceInfoData);

                    if (requiredSize < DetailPathOffset + sizeof(char) ||
                        requiredSize > MaxDetailSize)
                    {
                        continue;
                    }

                    IntPtr detail = Marshal.AllocHGlobal(checked((int)requiredSize));
                    try
                    {
                        Marshal.WriteInt32(
                            detail,
                            0,
                            Marshal.SizeOf<SP_DEVICE_INTERFACE_DETAIL_DATA_W>());
                        if (SetupDiGetDeviceInterfaceDetail(
                                deviceInfoSet,
                                ref interfaceData,
                                detail,
                                requiredSize,
                                out _,
                                ref deviceInfoData))
                        {
                            string path = ReadNulTerminatedUnicode(
                                IntPtr.Add(detail, DetailPathOffset),
                                (int)(requiredSize - DetailPathOffset) / sizeof(char));
                            if (!string.IsNullOrWhiteSpace(path))
                            {
                                paths.Add(path);
                            }
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detail);
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(deviceInfoSet);
            }
        }

        return paths;
    }

    private void RegisterNotifications()
    {
        foreach (Guid interfaceGuid in InterfaceGuids)
        {
            IntPtr notificationHandle = RegisterInterfaceNotification(interfaceGuid);
            if (notificationHandle == IntPtr.Zero)
            {
                _log($"RegisterDeviceNotification failed for {interfaceGuid}: " +
                     new Win32Exception(Marshal.GetLastWin32Error()).Message);
            }
            else
            {
                _notificationHandles.Add(notificationHandle);
            }
        }
    }

    private IntPtr RegisterInterfaceNotification(Guid interfaceGuid)
    {
        var filter = new DEV_BROADCAST_DEVICEINTERFACE_W
        {
            dbcc_size = Marshal.SizeOf<DEV_BROADCAST_DEVICEINTERFACE_W>(),
            dbcc_devicetype = DbtDeviceTypeInterface,
            dbcc_reserved = 0,
            dbcc_classguid = interfaceGuid,
            dbcc_name = "",
        };

        IntPtr filterPointer = Marshal.AllocHGlobal(filter.dbcc_size);
        try
        {
            Marshal.StructureToPtr(filter, filterPointer, false);
            return RegisterDeviceNotification(
                Handle,
                filterPointer,
                DeviceNotifyWindowHandle);
        }
        finally
        {
            Marshal.DestroyStructure<DEV_BROADCAST_DEVICEINTERFACE_W>(filterPointer);
            Marshal.FreeHGlobal(filterPointer);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr RegisterDeviceNotification(
        IntPtr hRecipient,
        IntPtr notificationFilter,
        uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterDeviceNotification(IntPtr handle);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(
        ref Guid classGuid,
        IntPtr enumerator,
        IntPtr hwndParent,
        uint flags);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(
        IntPtr deviceInfoSet,
        IntPtr deviceInfoData,
        ref Guid interfaceClassGuid,
        uint memberIndex,
        ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(
        IntPtr deviceInfoSet,
        ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData,
        IntPtr deviceInterfaceDetailData,
        uint deviceInterfaceDetailDataSize,
        out uint requiredSize,
        ref SP_DEVINFO_DATA deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [StructLayout(LayoutKind.Sequential)]
    private struct DEV_BROADCAST_HDR
    {
        public int dbch_size;
        public int dbch_devicetype;
        public int dbch_reserved;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEV_BROADCAST_DEVICEINTERFACE_W
    {
        public int dbcc_size;
        public int dbcc_devicetype;
        public int dbcc_reserved;
        public Guid dbcc_classguid;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 1)]
        public string dbcc_name;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVICE_INTERFACE_DATA
    {
        public int cbSize;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVINFO_DATA
    {
        public int cbSize;
        public Guid ClassGuid;
        public int DevInst;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SP_DEVICE_INTERFACE_DETAIL_DATA_W
    {
        public int cbSize;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 1)]
        public string DevicePath;
    }
}
