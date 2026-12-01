namespace AutoBigPicture;

internal static class ConfigValidator
{
    public static AppConfig Normalize(AppConfig source)
    {
        var config = new AppConfig
        {
            CooldownSeconds = Math.Clamp(source.CooldownSeconds, 0, AppLimits.MaxCooldownSeconds),
            LaunchDelaySeconds = Math.Clamp(source.LaunchDelaySeconds, 0, AppLimits.MaxDelaySeconds),
            CloseDelaySeconds = Math.Clamp(source.CloseDelaySeconds, 0, AppLimits.MaxDelaySeconds),
            CloseOnControllerRemoved = source.CloseOnControllerRemoved,
            LaunchOnStartIfConnected = source.LaunchOnStartIfConnected,
            StartSteamIfClosed = source.StartSteamIfClosed,
            OnlyWhenSteamRunning = source.OnlyWhenSteamRunning,
            ShowErrorNotifications = source.ShowErrorNotifications,
            Hotkey = NormalizeHotkey(source.Hotkey),
            BigPictureMonitorId = Truncate(source.BigPictureMonitorId?.Trim() ?? "", AppLimits.MaxPathLength),
            SteamPath = NormalizeSteamPath(source.SteamPath),
        };

        config.DeviceRules = (source.DeviceRules ?? [])
            .Where(RulePolicy.IsUsable)
            .Take(AppLimits.MaxRules)
            .Select(rule => new DeviceRule
            {
                Name = RulePolicy.NormalizeName(rule.Name),
                Id = RulePolicy.NormalizeId(rule.Id),
                Enabled = rule.Enabled,
                LaunchOnArrival = rule.LaunchOnArrival,
                CloseOnRemoval = rule.CloseOnRemoval,
            })
            .GroupBy(rule => rule.Id, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToList();

        if (config.DeviceRules.Count == 0)
        {
            config.DeviceRules = AppConfig.CreateDefaultRules();
        }

        return config;
    }

    private static string NormalizeHotkey(string? value)
    {
        string hotkey = Truncate(value?.Trim() ?? "", AppLimits.MaxTextLength);
        return HotkeyParser.TryParse(hotkey, out _, out _) ? hotkey : AppLimits.DefaultHotkey;
    }

    private static string NormalizeSteamPath(string? value)
    {
        string path = Truncate(value?.Trim() ?? "", AppLimits.MaxPathLength);
        return SteamPathValidator.TryNormalize(path, out string normalized, out _) ? normalized : "";
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
