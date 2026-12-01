namespace AutoBigPicture;

internal interface IBigPictureWindowDetector
{
    bool TryFind(out IntPtr handle);
}

internal interface IBigPictureWindowMatcher
{
    bool IsMatch(WindowSnapshot window);
}

internal sealed class BigPictureWindowMatcher : IBigPictureWindowMatcher
{
    private const string SteamClassName = "SDL_app";
    private const string LegacyTitle = "Steam Big Picture Mode";

    private readonly IProcessNameLookup _processNames;

    public BigPictureWindowMatcher() : this(new ProcessNameLookup())
    {
    }

    internal BigPictureWindowMatcher(IProcessNameLookup processNames) => _processNames = processNames;

    public bool IsMatch(WindowSnapshot window)
    {
        if (!window.IsVisible || !_processNames.IsSteam(window.ProcessId))
        {
            return false;
        }

        return string.Equals(window.ClassName, SteamClassName, StringComparison.OrdinalIgnoreCase) ||
            window.Title.Contains(LegacyTitle, StringComparison.OrdinalIgnoreCase);
    }
}

internal sealed class BigPictureWindowDetector : IBigPictureWindowDetector
{
    private readonly IWindowProbe _probe;
    private readonly IBigPictureWindowMatcher _matcher;

    public BigPictureWindowDetector() : this(new Win32WindowProbe(), new BigPictureWindowMatcher())
    {
    }

    internal BigPictureWindowDetector(IWindowProbe probe, IBigPictureWindowMatcher matcher)
    {
        _probe = probe;
        _matcher = matcher;
    }

    public bool TryFind(out IntPtr handle)
    {
        handle = IntPtr.Zero;
        foreach (WindowSnapshot window in _probe.EnumerateWindows())
        {
            if (!_matcher.IsMatch(window))
            {
                continue;
            }

            handle = window.Handle;
            return true;
        }

        return false;
    }
}
