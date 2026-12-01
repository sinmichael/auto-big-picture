using System.Diagnostics;
using Microsoft.Win32;

namespace AutoBigPicture;

internal sealed class SteamLauncher
{
    private readonly IAppLogger _logger;
    private readonly IBigPictureWindowService _windows;
    private long _lastLaunchTicks = DateTime.MinValue.Ticks;

    public SteamLauncher(IAppLogger logger) : this(logger, new BigPictureWindowService())
    {
    }

    internal SteamLauncher(IAppLogger logger, IBigPictureWindowService windows)
    {
        _logger = logger;
        _windows = windows;
    }

    public event Action<string>? Status;

    public event Action<string>? Error;

    public event Action? BigPictureReady;

    public void Launch(AppConfig config, bool force = false)
    {
        if (_windows.TryFind(out IntPtr hwnd))
        {
            _logger.Log("Big Picture is already open; focusing it");
            _windows.Focus(hwnd);
            BigPictureReady?.Invoke();
            return;
        }

        DateTime lastLaunch = new(Interlocked.Read(ref _lastLaunchTicks), DateTimeKind.Utc);
        if (!force && DateTime.UtcNow - lastLaunch < TimeSpan.FromSeconds(config.CooldownSeconds))
        {
            _logger.Log($"Skipped launch; cooldown active ({config.CooldownSeconds}s)");
            return;
        }

        bool needsSteamState = config.OnlyWhenSteamRunning || !config.StartSteamIfClosed;
        bool steamRunning = !needsSteamState || IsSteamRunning();
        if (config.OnlyWhenSteamRunning && !steamRunning)
        {
            _logger.Log("Skipped launch; Steam is not running");
            Status?.Invoke("Skipped launch; Steam is not running");
            return;
        }

        if (!steamRunning && !config.StartSteamIfClosed)
        {
            _logger.Log("Skipped launch; Steam is closed and auto-start is disabled");
            Status?.Invoke("Skipped launch; Steam is closed");
            return;
        }

        try
        {
            using Process? process = Process.Start(new ProcessStartInfo("steam://open/bigpicture")
            {
                UseShellExecute = true,
            });
            Interlocked.Exchange(ref _lastLaunchTicks, DateTime.UtcNow.Ticks);
            _logger.Log("Launched Steam Big Picture via steam://open/bigpicture");
            Status?.Invoke("Launched Steam Big Picture");
            BigPictureReady?.Invoke();
            return;
        }
        catch (Exception error)
        {
            _logger.Log($"Steam URI failed ({error.GetType().Name})");
        }

        string? steamExe;
        try
        {
            steamExe = ResolveSteamExe(config);
        }
        catch (Exception resolveError)
        {
            _logger.Log($"Steam executable lookup failed ({resolveError.GetType().Name})");
            Error?.Invoke("Steam executable path is invalid");
            return;
        }

        if (steamExe is null)
        {
            _logger.Log("Failed to launch Steam Big Picture: Steam executable not found");
            Error?.Invoke("Steam executable not found");
            return;
        }

        try
        {
            using Process? fallbackProcess = Process.Start(new ProcessStartInfo(steamExe)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(steamExe) ?? string.Empty,
                ArgumentList = { "-bigpicture" },
            });
            Interlocked.Exchange(ref _lastLaunchTicks, DateTime.UtcNow.Ticks);
            _logger.Log("Launched Steam Big Picture fallback via steam.exe");
            Status?.Invoke("Launched Steam Big Picture via fallback");
            BigPictureReady?.Invoke();
            return;
        }
        catch (Exception fallbackError)
        {
            _logger.Log($"Failed to launch Steam Big Picture ({fallbackError.GetType().Name})");
            Status?.Invoke("Launch failed");
            Error?.Invoke("Could not launch Steam Big Picture");
            return;
        }
    }

    public void Close()
    {
        if (!_windows.TryFind(out _))
        {
            _logger.Log("Big Picture window not detected; requesting close anyway");
        }

        try
        {
            using Process? process = Process.Start(new ProcessStartInfo("steam://close/bigpicture")
            {
                UseShellExecute = true,
            });
            _logger.Log("Closed Steam Big Picture via steam://close/bigpicture");
            Status?.Invoke("Closed Steam Big Picture");
        }
        catch (Exception error)
        {
            _logger.Log($"Could not close Big Picture ({error.GetType().Name})");
            Status?.Invoke("Close failed");
            Error?.Invoke("Could not close Steam Big Picture");
        }
    }

    public bool MoveBigPictureToMonitor(string monitorId) => _windows.MoveToMonitor(monitorId);

    internal static bool IsSteamRunning()
    {
        try
        {
            Process[] processes = Process.GetProcessesByName("steam");
            try
            {
                return processes.Length > 0;
            }
            finally
            {
                foreach (Process process in processes)
                {
                    process.Dispose();
                }
            }
        }
        catch
        {
            return false;
        }
    }

    internal string? ResolveSteamExe(AppConfig config)
    {
        if (TryResolveCandidate(config.SteamPath, out string? configured) && configured is not null)
        {
            return configured;
        }

        string? installDir = null;
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            installDir = key?.GetValue("SteamPath") as string;
        }
        catch
        {
        }

        if (TryResolveCandidate(installDir, out string? fromRegistry) && fromRegistry is not null)
        {
            return fromRegistry;
        }

        string? programFilesX86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
        if (string.IsNullOrWhiteSpace(programFilesX86))
        {
            return null;
        }

        string defaultCandidate = Path.Combine(programFilesX86, "Steam", "steam.exe");
        return TryResolveCandidate(defaultCandidate, out string? fromDefault) ? fromDefault : null;
    }

    internal static bool TryResolveCandidate(string? candidate, out string? resolved)
    {
        resolved = null;
        if (!SteamPathValidator.TryNormalize(candidate, out string normalized, out _) ||
            !File.Exists(normalized))
        {
            return false;
        }

        resolved = normalized;
        return true;
    }
}
