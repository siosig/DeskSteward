namespace WindowsMetrics.Models.DesktopPins;

public sealed class DesktopPinRuleSet
{
    private readonly HashSet<string> _names;

    private DesktopPinRuleSet(HashSet<string> names)
    {
        _names = names;
    }

    public static DesktopPinRuleSet Empty { get; } = new([with(StringComparer.OrdinalIgnoreCase)]);

    public static DesktopPinRuleSet Create(IEnumerable<DesktopPinRule> rules)
    {
        HashSet<string> names = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (DesktopPinRule rule in rules)
        {
            string name = rule.NormalizedProcessName();
            if (rule.IsEnabled
                && name.Length > 0
                && !string.Equals(name, DesktopPinRuleValidator.UwpHostProcessName, StringComparison.OrdinalIgnoreCase))
            {
                names.Add(name);
            }
        }
        return new DesktopPinRuleSet(names);
    }

    public bool HasEnabledRules => _names.Count > 0;

    public IReadOnlyCollection<string> EnabledNames => _names;

    public bool IsEnabled(string normalizedProcessName) => _names.Contains(normalizedProcessName);
}
