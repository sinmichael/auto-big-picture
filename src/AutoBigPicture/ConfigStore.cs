using System.Text.Json;
using System.Text.Json.Serialization;

namespace AutoBigPicture;

internal interface IConfigStore
{
    void MigrateLegacyFiles();

    AppConfig Load();

    void SaveIfChanged(AppConfig config);
}

internal sealed class ConfigStore : IConfigStore
{
    private const string LegacyDirectoryName = "8bitdo-autolaunch";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };

    private readonly IAppLogger _logger;
    private readonly Func<IReadOnlyList<string>> _monitorIdsProvider;

    public ConfigStore(IAppLogger logger, Func<IReadOnlyList<string>>? monitorIdsProvider = null)
    {
        _logger = logger;
        _monitorIdsProvider = monitorIdsProvider ?? SteamWindow.GetMonitorIds;
    }

    public void MigrateLegacyFiles()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.ConfigDirectory);

            string legacyDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                LegacyDirectoryName);
            string legacyConfig = Path.Combine(legacyDirectory, "config.json");
            if (!File.Exists(AppPaths.ConfigPath) && File.Exists(legacyConfig))
            {
                File.Copy(legacyConfig, AppPaths.ConfigPath);
            }

            string legacyLog = Path.Combine(legacyDirectory, "autolaunch.log");
            if (!File.Exists(_logger.LogPath) && File.Exists(legacyLog))
            {
                File.Copy(legacyLog, _logger.LogPath);
            }
        }
        catch (Exception error)
        {
            _logger.LogFailure(error);
        }
    }

    public AppConfig Load()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.ConfigDirectory);
            if (!File.Exists(AppPaths.ConfigPath))
            {
                AppConfig initial = ConfigValidator.Normalize(new AppConfig());
                File.WriteAllText(AppPaths.ConfigPath, JsonSerializer.Serialize(initial, JsonOptions));
            }

            string json = File.ReadAllText(AppPaths.ConfigPath);
            AppConfig config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();
            bool hasRules;
            using (JsonDocument document = JsonDocument.Parse(json))
            {
                hasRules = document.RootElement.TryGetProperty("device_rules", out _);
            }

            IReadOnlyList<string> monitorIds = [];
            if (config.LegacyBigPictureMonitor is int legacyMonitor &&
                legacyMonitor >= 0 &&
                string.IsNullOrWhiteSpace(config.BigPictureMonitorId))
            {
                try
                {
                    monitorIds = _monitorIdsProvider();
                }
                catch (Exception error)
                {
                    _logger.LogFailure(error);
                }
            }

            ApplyLegacyMigrations(config, hasRules, monitorIds);
            return ConfigValidator.Normalize(config);
        }
        catch (Exception error)
        {
            TryBackupBadConfig();
            _logger.LogFailure(error);
            return ConfigValidator.Normalize(new AppConfig());
        }
    }

    public void SaveIfChanged(AppConfig config)
    {
        try
        {
            AppConfig snapshot = config.Clone();
            snapshot.LegacyDeviceIds = null;
            snapshot.LegacyBigPictureMonitor = null;
            string json = JsonSerializer.Serialize(snapshot, JsonOptions);
            if (File.Exists(AppPaths.ConfigPath) &&
                string.Equals(File.ReadAllText(AppPaths.ConfigPath), json, StringComparison.Ordinal))
            {
                return;
            }

            Directory.CreateDirectory(AppPaths.ConfigDirectory);
            File.WriteAllText(AppPaths.ConfigPath, json);
        }
        catch (Exception error)
        {
            _logger.LogFailure(error);
        }
    }

    internal static void ApplyLegacyMigrations(
        AppConfig config,
        bool hasRules,
        IReadOnlyList<string> monitorIds)
    {
        if (!hasRules && config.LegacyDeviceIds is { Count: > 0 })
        {
            config.DeviceRules = config.LegacyDeviceIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => new DeviceRule { Name = AppLimits.DefaultRuleName, Id = id })
                .ToList();
        }

        if (!string.IsNullOrWhiteSpace(config.BigPictureMonitorId) ||
            config.LegacyBigPictureMonitor is not int legacyMonitor ||
            legacyMonitor < 0 ||
            legacyMonitor >= monitorIds.Count)
        {
            return;
        }

        config.BigPictureMonitorId = monitorIds[legacyMonitor];
    }

    private void TryBackupBadConfig()
    {
        try
        {
            if (File.Exists(AppPaths.ConfigPath))
            {
                File.Copy(AppPaths.ConfigPath, AppPaths.ConfigPath + ".bad", true);
            }
        }
        catch
        {
        }
    }
}
