namespace AutoBigPicture;

internal static class RulePolicy
{
    public static bool IsUsable(DeviceRule? rule) =>
        rule is not null && !string.IsNullOrWhiteSpace(rule.Id);

    public static string NormalizeId(string? value) =>
        Truncate(
            (value ?? string.Empty).Trim().ToUpperInvariant().Replace('#', '&'),
            AppLimits.MaxIdLength);

    public static string NormalizeName(string? value)
    {
        string name = (value ?? string.Empty).Trim();
        if (name.Length == 0 || name.Contains("8BitDo", StringComparison.OrdinalIgnoreCase))
        {
            name = AppLimits.DefaultRuleName;
        }

        return Truncate(name, AppLimits.MaxTextLength);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
