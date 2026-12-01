using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace AutoBigPicture;

internal readonly record struct WindowSnapshot(
    IntPtr Handle,
    bool IsVisible,
    int ProcessId,
    string ClassName,
    string Title);

internal interface IWindowProbe
{
    IReadOnlyList<WindowSnapshot> EnumerateWindows();
}

internal interface IProcessNameLookup
{
    bool IsSteam(int processId);
}

internal sealed class Win32WindowProbe : IWindowProbe
{
    private const int ClassNameCapacity = 256;

    public IReadOnlyList<WindowSnapshot> EnumerateWindows()
    {
        var windows = new List<WindowSnapshot>();
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd))
            {
                return true;
            }

            var title = new StringBuilder(GetWindowTextLength(hwnd) + 1);
            GetWindowText(hwnd, title, title.Capacity);

            var className = new StringBuilder(ClassNameCapacity);
            GetClassName(hwnd, className, className.Capacity);

            GetWindowThreadProcessId(hwnd, out int processId);
            windows.Add(new WindowSnapshot(
                hwnd,
                true,
                processId,
                className.ToString(),
                title.ToString()));
            return true;
        }, IntPtr.Zero);
        return windows;
    }

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hwnd, StringBuilder className, int maxCount);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int processId);
}

internal sealed class ProcessNameLookup : IProcessNameLookup
{
    public bool IsSteam(int processId)
    {
        if (processId <= 0)
        {
            return false;
        }

        try
        {
            using Process process = Process.GetProcessById(processId);
            return string.Equals(process.ProcessName, "steam", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
