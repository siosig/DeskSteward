using System.Collections.Immutable;
using System.Globalization;

namespace DeskSteward.DependencySetup;

/// <summary>One value of the FirewallRules registry key.</summary>
internal sealed record FirewallRule(ImmutableDictionary<string, ImmutableArray<string>> Fields)
{
    // Any of these narrows what the rule applies to.
    private static readonly string[] NarrowingKeys =
        ["Profile", "App", "Svc", "LA4", "LA6", "RA4", "RA6", "RPort", "IF", "IFType"];

    public static FirewallRule Parse(string value)
    {
        var fields = value
            .Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .Where(pair => pair.Length == 2)
            .GroupBy(pair => pair[0], pair => pair[1], StringComparer.OrdinalIgnoreCase)
            .ToImmutableDictionary(g => g.Key, g => g.ToImmutableArray(), StringComparer.OrdinalIgnoreCase);
        return new FirewallRule(fields);
    }

    public bool BlocksInboundTcp(int port) =>
        Has("Action", "Block")
        && Has("Active", "TRUE")
        && Has("Dir", "In")
        && Has("Protocol", "6")
        && Has("LPort", port.ToString(CultureInfo.InvariantCulture))
        && !NarrowingKeys.Any(Fields.ContainsKey);

    private bool Has(string key, string expected) =>
        Fields.TryGetValue(key, out var values) && values.Contains(expected, StringComparer.OrdinalIgnoreCase);
}
