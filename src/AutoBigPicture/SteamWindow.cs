using System.Runtime.InteropServices;

namespace AutoBigPicture;

internal static class SteamWindow
{
    private const int SwRestore = 9;
    private const int MonitorInfoPrimary = 0x00000001;
    private const int PositionTolerance = 4;

    public static bool FocusBigPicture(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }

        ShowWindow(hwnd, SwRestore);
        return SetForegroundWindow(hwnd);
    }

    public static (IReadOnlyList<string> Ids, IReadOnlyList<string> Labels) GetMonitorChoices()
    {
        var ids = new List<string>();
        var labels = new List<string>();
        foreach (MonitorSnapshot monitor in GetMonitors())
        {
            int width = monitor.Bounds.Right - monitor.Bounds.Left;
            int height = monitor.Bounds.Bottom - monitor.Bounds.Top;
            string primary = monitor.IsPrimary ? " (primary)" : "";
            ids.Add(monitor.Id);
            labels.Add($"{monitor.Id} {width}x{height}{primary}");
        }

        return (ids, labels);
    }

    public static IReadOnlyList<string> GetMonitorIds()
    {
        return GetMonitors()
            .Select(monitor => monitor.Id)
            .ToList();
    }

    public static bool MoveBigPictureToMonitor(string monitorId, IntPtr hwnd)
    {
        if (string.IsNullOrWhiteSpace(monitorId) || hwnd == IntPtr.Zero)
        {
            return false;
        }

        List<MonitorSnapshot> monitors = GetMonitors();
        MonitorSnapshot? target = FindMonitor(monitors, monitorId);
        if (target is null || !GetWindowRect(hwnd, out RECT current))
        {
            return false;
        }

        RECT bounds = target.Value.Bounds;
        if (Math.Abs(current.Left - bounds.Left) <= PositionTolerance &&
            Math.Abs(current.Top - bounds.Top) <= PositionTolerance &&
            Math.Abs(current.Right - bounds.Right) <= PositionTolerance &&
            Math.Abs(current.Bottom - bounds.Bottom) <= PositionTolerance)
        {
            return true;
        }

        return MoveWindow(
            hwnd,
            bounds.Left,
            bounds.Top,
            bounds.Right - bounds.Left,
            bounds.Bottom - bounds.Top,
            true);
    }

    private static List<MonitorSnapshot> GetMonitors()
    {
        var monitors = new List<MonitorSnapshot>();
        MonitorEnumProc callback = (
            IntPtr hMonitor,
            IntPtr hdcMonitor,
            ref RECT monitorRect,
            IntPtr dwData) =>
        {
            var info = new MONITORINFOEX
            {
                cbSize = Marshal.SizeOf<MONITORINFOEX>(),
            };
            if (GetMonitorInfoEx(hMonitor, ref info))
            {
                monitors.Add(new MonitorSnapshot(
                    info.szDevice,
                    info.rcMonitor,
                    (info.dwFlags & MonitorInfoPrimary) != 0));
            }

            return true;
        };
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
        return monitors;
    }

    private static MonitorSnapshot? FindMonitor(List<MonitorSnapshot> monitors, string monitorId)
    {
        return monitors.FirstOrDefault(monitor =>
            string.Equals(monitor.Id, monitorId, StringComparison.OrdinalIgnoreCase));
    }

    private readonly record struct MonitorSnapshot(string Id, RECT Bounds, bool IsPrimary);

    private delegate bool MonitorEnumProc(
        IntPtr hMonitor,
        IntPtr hdcMonitor,
        ref RECT lprcMonitor,
        IntPtr dwData);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hwnd, int command);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(
        IntPtr hdc,
        IntPtr lprcClip,
        MonitorEnumProc lpfnEnum,
        IntPtr dwData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfoEx(IntPtr hMonitor, ref MONITORINFOEX lpmi);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern bool MoveWindow(
        IntPtr hWnd,
        int x,
        int y,
        int width,
        int height,
        bool repaint);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public int dwFlags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }
}
