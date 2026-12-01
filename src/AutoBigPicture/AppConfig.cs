using System.Text.Json.Serialization;

namespace AutoBigPicture;

internal sealed class AppConfig
{
    [JsonPropertyName("device_rules")]
    public List<DeviceRule> DeviceRules { get; set; } = CreateDefaultRules();

    [JsonPropertyName("device_ids")]
    public List<string>? LegacyDeviceIds { get; set; }

    [JsonPropertyName("cooldown_seconds")]
    public int CooldownSeconds { get; set; } = 8;

    [JsonPropertyName("launch_delay_seconds")]
    public int LaunchDelaySeconds { get; set; }

    [JsonPropertyName("close_on_controller_removed")]
    public bool CloseOnControllerRemoved { get; set; } = true;

    [JsonPropertyName("close_delay_seconds")]
    public int CloseDelaySeconds { get; set; } = 2;

    [JsonPropertyName("launch_on_start_if_connected")]
    public bool LaunchOnStartIfConnected { get; set; }

    [JsonPropertyName("start_steam_if_closed")]
    public bool StartSteamIfClosed { get; set; } = true;

    [JsonPropertyName("only_when_steam_running")]
    public bool OnlyWhenSteamRunning { get; set; }

    [JsonPropertyName("show_error_notifications")]
    public bool ShowErrorNotifications { get; set; } = true;

    [JsonPropertyName("hotkey")]
    public string Hotkey { get; set; } = AppLimits.DefaultHotkey;

    [JsonPropertyName("big_picture_monitor_id")]
    public string BigPictureMonitorId { get; set; } = "";

    [JsonPropertyName("big_picture_monitor")]
    public int? LegacyBigPictureMonitor { get; set; }

    [JsonPropertyName("steam_path")]
    public string SteamPath { get; set; } = "";

    [JsonIgnore]
    public IEnumerable<DeviceRule> ActiveRules => DeviceRules
        .Where(RulePolicy.IsUsable)
        .Where(rule => rule.Enabled);

    internal AppConfig Clone() => new()
    {
        DeviceRules = [.. DeviceRules.Select(rule => rule.Clone())],
        LegacyDeviceIds = LegacyDeviceIds is null ? null : [.. LegacyDeviceIds],
        CooldownSeconds = CooldownSeconds,
        LaunchDelaySeconds = LaunchDelaySeconds,
        CloseOnControllerRemoved = CloseOnControllerRemoved,
        CloseDelaySeconds = CloseDelaySeconds,
        LaunchOnStartIfConnected = LaunchOnStartIfConnected,
        StartSteamIfClosed = StartSteamIfClosed,
        OnlyWhenSteamRunning = OnlyWhenSteamRunning,
        ShowErrorNotifications = ShowErrorNotifications,
        Hotkey = Hotkey,
        BigPictureMonitorId = BigPictureMonitorId,
        LegacyBigPictureMonitor = LegacyBigPictureMonitor,
        SteamPath = SteamPath,
    };

    internal static List<DeviceRule> CreateDefaultRules() =>
    [
        new() { Name = $"{AppLimits.DefaultRuleName} 1", Id = "VID_2DC8&PID_310B" },
        new() { Name = $"{AppLimits.DefaultRuleName} 2", Id = "VID_2DC8&PID_310A" },
    ];
}

internal sealed class DeviceRule
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("launch_on_arrival")]
    public bool LaunchOnArrival { get; set; } = true;

    [JsonPropertyName("close_on_removal")]
    public bool CloseOnRemoval { get; set; } = true;

    public DeviceRule Clone() => new()
    {
        Name = Name,
        Id = Id,
        Enabled = Enabled,
        LaunchOnArrival = LaunchOnArrival,
        CloseOnRemoval = CloseOnRemoval,
    };
}

internal static class SteamPathValidator
{
    private const string ExecutableName = "steam.exe";

    public static bool TryNormalize(string? value, out string normalized, out string? error)
    {
        normalized = string.Empty;
        error = null;
        string trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return true;
        }

        if (trimmed.Length > AppLimits.MaxPathLength)
        {
            error = "The Steam path is too long.";
            return false;
        }

        try
        {
            string full = Path.GetFullPath(trimmed);
            if (Uri.TryCreate(full, UriKind.Absolute, out Uri? uri) && uri.IsUnc)
            {
                error = "Use a local Steam path, not a network path.";
                return false;
            }

            if (Directory.Exists(full))
            {
                full = Path.Combine(full, ExecutableName);
            }

            if (!string.Equals(Path.GetFileName(full), ExecutableName, StringComparison.OrdinalIgnoreCase))
            {
                error = "Select the steam.exe file.";
                return false;
            }

            normalized = full;
            return true;
        }
        catch (Exception errorValue) when (
            errorValue is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            error = "Enter a valid local path to steam.exe.";
            return false;
        }
    }
}
