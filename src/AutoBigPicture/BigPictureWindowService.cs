namespace AutoBigPicture;

internal interface IBigPictureWindowService
{
    bool TryFind(out IntPtr handle);

    bool Focus(IntPtr handle);

    bool MoveToMonitor(string monitorId);
}

internal sealed class BigPictureWindowService : IBigPictureWindowService
{
    private readonly IBigPictureWindowDetector _detector;

    public BigPictureWindowService() : this(new BigPictureWindowDetector())
    {
    }

    internal BigPictureWindowService(IBigPictureWindowDetector detector) => _detector = detector;

    public bool TryFind(out IntPtr handle) => _detector.TryFind(out handle);

    public bool Focus(IntPtr handle) => handle != IntPtr.Zero && SteamWindow.FocusBigPicture(handle);

    public bool MoveToMonitor(string monitorId) =>
        TryFind(out IntPtr hwnd) && SteamWindow.MoveBigPictureToMonitor(monitorId, hwnd);
}
