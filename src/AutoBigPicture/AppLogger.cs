using System.Threading.Channels;

namespace AutoBigPicture;

internal interface IAppLogger
{
    string LogPath { get; }

    void Log(string message);

    void LogFailure(Exception error);

    void Shutdown();
}

internal sealed class AppLogger : IAppLogger
{
    public static IAppLogger Instance { get; } = new AppLogger();

    private const int MaxLogSize = 512 * 1024;
    private readonly Channel<string> _logChannel = Channel.CreateUnbounded<string>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
    private readonly Task _worker;
    private readonly object _gate = new();
    private readonly Dictionary<string, DateTime> _recent = new(StringComparer.Ordinal);
    private int _shutdown;

    public AppLogger() => _worker = Task.Run(DrainAsync);

    public string LogPath => AppPaths.LogPath;

    public void Log(string message)
    {
        string text = message ?? string.Empty;
        string key = text.Length > 160
            ? text[..80] + "|" + text[^80..]
            : text;
        lock (_gate)
        {
            DateTime now = DateTime.UtcNow;
            if (_recent.TryGetValue(key, out DateTime last) &&
                now - last < TimeSpan.FromSeconds(2))
            {
                return;
            }

            _recent[key] = now;
            if (_recent.Count > 256)
            {
                foreach (string stale in _recent
                    .Where(pair => now - pair.Value >= TimeSpan.FromSeconds(2))
                    .Select(pair => pair.Key)
                    .ToList())
                {
                    _recent.Remove(stale);
                }
            }
        }

        _logChannel.Writer.TryWrite(
            $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {text}{Environment.NewLine}");
    }

    public void LogFailure(Exception error)
    {
        try
        {
            Log($"Unhandled error ({error.GetType().Name})");
        }
        catch
        {
        }
    }

    public void Shutdown()
    {
        if (Interlocked.Exchange(ref _shutdown, 1) != 0)
        {
            return;
        }

        _logChannel.Writer.TryComplete();
        try
        {
            _worker.Wait(TimeSpan.FromSeconds(2));
        }
        catch
        {
        }
    }

    private async Task DrainAsync()
    {
        await foreach (string line in _logChannel.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                WriteLine(line);
            }
            catch
            {
            }
        }
    }

    private void WriteLine(string line)
    {
        Directory.CreateDirectory(AppPaths.ConfigDirectory);
        if (File.Exists(AppPaths.LogPath) &&
            new FileInfo(AppPaths.LogPath).Length + line.Length > MaxLogSize)
        {
            string text = File.ReadAllText(AppPaths.LogPath);
            int cutoff = text.LastIndexOf(
                Environment.NewLine,
                text.Length / 2,
                StringComparison.Ordinal);
            if (cutoff < 0)
            {
                cutoff = text.IndexOf(Environment.NewLine, StringComparison.Ordinal);
            }

            string tail = cutoff >= 0
                ? text[(cutoff + Environment.NewLine.Length)..]
                : "";
            File.WriteAllText(AppPaths.LogPath, tail + line);
        }
        else
        {
            File.AppendAllText(AppPaths.LogPath, line);
        }
    }
}
