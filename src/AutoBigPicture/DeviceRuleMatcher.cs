namespace AutoBigPicture;

internal static class DeviceRuleMatcher
{
    internal readonly record struct CompiledRule(DeviceRule Rule, string Id);

    public static CompiledRule[] Compile(IEnumerable<DeviceRule> rules) =>
        rules
            .Where(RulePolicy.IsUsable)
            .Where(rule => rule.Enabled)
            .Select(rule => rule.Clone())
            .Select(rule => new CompiledRule(rule, RulePolicy.NormalizeId(rule.Id)))
            .Where(compiledRule => compiledRule.Id.Length > 0)
            .ToArray();

    public static string Normalize(string path) =>
        (path ?? string.Empty).ToUpperInvariant().Replace('#', '&');

    public static string Describe(string path)
    {
        string normalized = Normalize(path);
        int vendor = normalized.IndexOf("VID_", StringComparison.Ordinal);
        int product = normalized.IndexOf("PID_", StringComparison.Ordinal);
        if (vendor >= 0 && product > vendor)
        {
            return normalized[vendor..Math.Min(normalized.Length, product + 8)];
        }

        return normalized.Length <= 64 ? normalized : normalized[..64] + "...";
    }

    public static bool HasVendorId(string normalizedPath) =>
        normalizedPath.Contains("VID_", StringComparison.Ordinal);

    public static DeviceRule? Match(string normalizedPath, CompiledRule[] rules)
    {
        foreach (CompiledRule compiledRule in rules)
        {
            if (ContainsId(normalizedPath, compiledRule.Id))
            {
                return compiledRule.Rule;
            }
        }

        return null;
    }

    private static bool ContainsId(string path, string id)
    {
        int index = path.IndexOf(id, StringComparison.Ordinal);
        while (index >= 0)
        {
            int end = index + id.Length;
            bool previousOk = index == 0 || !IsIdCharacter(path[index - 1]);
            bool nextOk = end == path.Length || !IsIdCharacter(path[end]);
            if (previousOk && nextOk)
            {
                return true;
            }

            index = path.IndexOf(id, index + 1, StringComparison.Ordinal);
        }

        return false;
    }

    private static bool IsIdCharacter(char value) =>
        char.IsLetterOrDigit(value) || value == '_';
}
