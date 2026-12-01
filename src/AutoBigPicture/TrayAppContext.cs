using System.Drawing;
using System.Windows.Forms;

namespace AutoBigPicture;

internal sealed class TrayAppContext : ApplicationContext
{
    private const string AppName = "Auto Big Picture";

    private readonly IAppLogger _logger;
    private readonly IConfigStore _configStore;
    private readonly IStartupRegistryService _startup;
    private readonly SteamLauncher _steamLauncher;
    private readonly IUiActionScheduler _scheduler;
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _menu;
    private readonly UiDispatcher _ui;
    private readonly ToolStripMenuItem _pauseItem;
    private readonly ToolStripMenuItem _startupItem;
    private readonly DeviceMonitor _monitor;
    private AppConfig _config;
    private DiagnosticsForm? _diagnostics;
    private LogViewerForm? _logViewer;
    private bool _automationPaused;
    private bool _disposed;
    private Icon? _lastTrayIcon;
    private string? _lastTrayText;

    public TrayAppContext(IAppLogger logger)
    {
        _logger = logger;
        _configStore = new ConfigStore(logger);
        _startup = new StartupRegistryService(logger);

        try
        {
            _configStore.MigrateLegacyFiles();
            _startup.MigrateLegacyEntry();
            _config = _configStore.Load();
            _configStore.SaveIfChanged(_config);
        }
        catch (Exception error)
        {
            _config = ConfigValidator.Normalize(new AppConfig());
            _logger.LogFailure(error);
        }

        _logger.Log("Starting Auto Big Picture");

        _menu = new ContextMenuStrip();
        _ui = new UiDispatcher(_menu);
        _ = _menu.Handle;
        _scheduler = new UiActionScheduler(logger, _ui);
        _steamLauncher = new SteamLauncher(logger);
        _steamLauncher.Status += AddDiagnostic;
        _steamLauncher.Error += NotifyError;
        _steamLauncher.BigPictureReady += PositionBigPicture;

        _menu.Items.Add("Launch Steam Big Picture now", null, (_, _) => LaunchBigPicture(true));
        _menu.Items.Add("Close Steam Big Picture now", null, (_, _) => CloseBigPicture());
        _pauseItem = new ToolStripMenuItem("Pause automation");
        _pauseItem.Click += (_, _) => TogglePause();
        _menu.Items.Add(_pauseItem);
        _menu.Items.Add("Recheck controller", null, (_, _) => RecheckController());
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Settings...", null, (_, _) => OpenSettings());
        _menu.Items.Add("Diagnostics...", null, (_, _) => OpenDiagnostics());
        _menu.Items.Add("Log...", null, (_, _) => OpenLog());
        _menu.Items.Add(new ToolStripSeparator());
        _startupItem = new ToolStripMenuItem("Enable Start with Windows");
        _startupItem.Click += (_, _) => _startup.SetEnabled(!_startup.IsEnabled());
        _menu.Items.Add(_startupItem);
        _menu.Items.Add("Exit", null, (_, _) => ExitApp());
        _menu.Opening += (_, _) =>
        {
            _startupItem.Text = _startup.IsEnabled()
                ? "Disable Start with Windows"
                : "Enable Start with Windows";
            _pauseItem.Checked = _automationPaused;
            _pauseItem.Text = _automationPaused ? "Resume automation" : "Pause automation";
        };

        _tray = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Visible = true,
            ContextMenuStrip = _menu,
        };
        _tray.DoubleClick += (_, _) => LaunchBigPicture(true);

        _monitor = new DeviceMonitor(_config.ActiveRules, _logger.Log);
        _monitor.DeviceEvent += message =>
        {
            _logger.Log(message);
            AddDiagnostic(message);
            UpdateTrayIcon();
        };
        _monitor.ControllerArrived += (rule, _) =>
        {
            if (_automationPaused)
            {
                _logger.Log($"Automation paused; ignored arrival for {rule.Name}");
                return;
            }

            _logger.Log($"Launch requested by {rule.Name}");
            AddDiagnostic($"Launch requested by {rule.Name}");
            _scheduler.Schedule(
                WorkKey.Launch,
                TimeSpan.FromSeconds(_config.LaunchDelaySeconds),
                () => LaunchBigPicture());
        };
        _monitor.ControllerRemoved += (rule, _) =>
        {
            if (_automationPaused || !_config.CloseOnControllerRemoved || !rule.CloseOnRemoval)
            {
                return;
            }

            _logger.Log("Close requested by controller removal");
            AddDiagnostic("Close requested by controller removal");
            _scheduler.Schedule(
                WorkKey.Close,
                TimeSpan.FromSeconds(_config.CloseDelaySeconds),
                CloseBigPicture);
        };
        _monitor.HotkeyPressed += () =>
        {
            _logger.Log("Hotkey pressed");
            AddDiagnostic("Hotkey pressed");
            LaunchBigPicture(true);
        };

        _monitor.SetHotkey(_config.Hotkey);
    }

    public void Start()
    {
        if (_disposed)
        {
            return;
        }

        _monitor.Start();
        if (!_monitor.HotkeyRegistered && _config.ShowErrorNotifications)
        {
            NotifyError($"Could not register hotkey {_config.Hotkey}");
        }

        UpdateTrayIcon();
        _logger.Log($"Monitor started; {_config.ActiveRules.Count()} device rule(s), hotkey {_config.Hotkey}");

        if (_config.LaunchOnStartIfConnected && _monitor.HasPresentController)
        {
            _logger.Log("Controller already connected at startup");
            AddDiagnostic("Controller already connected at startup");
            _scheduler.Schedule(
                WorkKey.Launch,
                TimeSpan.FromSeconds(_config.LaunchDelaySeconds),
                () => LaunchBigPicture(true));
        }
    }

    private void LaunchBigPicture(bool force = false) => _steamLauncher.Launch(_config, force);

    private void CloseBigPicture() => _steamLauncher.Close();

    private void RecheckController()
    {
        if (_monitor.IsControllerPresent())
        {
            _logger.Log("Manual recheck: controller present");
            AddDiagnostic("Manual recheck: controller present");
            LaunchBigPicture(true);
        }
        else
        {
            _logger.Log("Manual recheck: controller not present");
            AddDiagnostic("Manual recheck: controller not present");
        }
    }

    private void PositionBigPicture()
    {
        if (string.IsNullOrWhiteSpace(_config.BigPictureMonitorId) || _disposed)
        {
            return;
        }

        _scheduler.Schedule(
            WorkKey.Position,
            TimeSpan.FromSeconds(6),
            () => PositionBigPictureAttempt(0));
    }

    private void PositionBigPictureAttempt(int attempt)
    {
        if (_disposed || string.IsNullOrWhiteSpace(_config.BigPictureMonitorId))
        {
            return;
        }

        if (_steamLauncher.MoveBigPictureToMonitor(_config.BigPictureMonitorId))
        {
            string message = $"Moved Steam Big Picture to monitor {_config.BigPictureMonitorId}";
            _logger.Log(message);
            AddDiagnostic(message);
            return;
        }

        if (attempt < 29)
        {
            _scheduler.Schedule(
                WorkKey.Position,
                TimeSpan.FromMilliseconds(500),
                () => PositionBigPictureAttempt(attempt + 1));
        }
        else
        {
            _logger.Log($"Could not find Steam Big Picture window for monitor {_config.BigPictureMonitorId}");
        }
    }

    private void TogglePause()
    {
        _automationPaused = !_automationPaused;
        if (_automationPaused)
        {
            _scheduler.CancelAll();
        }

        _logger.Log(_automationPaused ? "Automation paused" : "Automation resumed");
        AddDiagnostic(_automationPaused ? "Automation paused" : "Automation resumed");
        UpdateTrayIcon();
    }

    private void OpenSettings()
    {
        using var form = new SettingsForm(_config);
        if (form.ShowDialog() != DialogResult.OK)
        {
            return;
        }

        _config = ConfigValidator.Normalize(form.Config);
        _configStore.SaveIfChanged(_config);
        _scheduler.CancelAll();
        _monitor.SetRules(_config.ActiveRules);
        _monitor.SetHotkey(_config.Hotkey);
        if (!_monitor.HotkeyRegistered && _config.ShowErrorNotifications)
        {
            NotifyError($"Could not register hotkey {_config.Hotkey}");
        }

        UpdateTrayIcon();
        _logger.Log("Settings saved");
        AddDiagnostic("Settings saved");
    }

    private void OpenDiagnostics()
    {
        if (_diagnostics is null || _diagnostics.IsDisposed)
        {
            _diagnostics = new DiagnosticsForm();
        }

        _diagnostics.Show();
        _diagnostics.BringToFront();
    }

    private void OpenLog()
    {
        if (_logViewer is null || _logViewer.IsDisposed)
        {
            _logViewer = new LogViewerForm(_logger.LogPath);
        }
        else
        {
            _logViewer.RefreshLog();
        }

        _logViewer.Show();
        _logViewer.BringToFront();
    }

    private void AddDiagnostic(string message)
    {
        if (_disposed || _diagnostics is null || _diagnostics.IsDisposed)
        {
            return;
        }

        _diagnostics.Add(message);
    }

    private void UpdateTrayIcon() => _ui.Post(UpdateTrayIconCore);

    private void UpdateTrayIconCore()
    {
        if (_disposed)
        {
            return;
        }

        string status = _automationPaused
            ? "paused"
            : _monitor.HasPresentController
                ? "controller connected"
                : "waiting";
        Icon icon = _automationPaused ? SystemIcons.Warning : SystemIcons.Application;
        string text = $"{AppName} ({status}) - {_config.Hotkey}";
        if (!Equals(_lastTrayIcon, icon))
        {
            _tray.Icon = icon;
            _lastTrayIcon = icon;
        }

        if (!string.Equals(_lastTrayText, text, StringComparison.Ordinal))
        {
            _tray.Text = text;
            _lastTrayText = text;
        }
    }

    private void NotifyError(string message)
    {
        if (_disposed || !_config.ShowErrorNotifications)
        {
            return;
        }

        _ui.Post(() =>
        {
            if (!_disposed)
            {
                _tray.ShowBalloonTip(5000, AppName, message, ToolTipIcon.Error);
            }
        });
    }

    private void ExitApp() => ExitThread();

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _scheduler.Dispose();
            _diagnostics?.Dispose();
            _logViewer?.Dispose();
            _monitor.Dispose();
            _tray.Visible = false;
            _tray.Icon = null;
            _tray.Dispose();
            _menu.Dispose();
        }

        base.Dispose(disposing);
    }
}
