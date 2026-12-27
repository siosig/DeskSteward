using System.Collections.Immutable;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace DeskSteward.DependencySetup;

/// <summary>Values DeskSteward depends on, after merging flags over the YAML file.</summary>
internal sealed record ExporterSettings(
    ImmutableArray<string> EnabledCollectors,
    ImmutableArray<string> DisabledCollectors,
    ImmutableArray<string> ListenAddresses,
    string MetricsPath)
{
    private const string EnabledFlag = "collectors.enabled";
    private const string DisabledFlag = "collectors.disabled";
    private const string ListenFlag = "web.listen-address";
    private const string PathFlag = "telemetry.path";
    private const string DefaultsToken = "[defaults]";
    private const string DefaultMetricsPath = "/metrics";
    private const string DefaultListenAddress = ":9182";

    public static ExporterSettings Resolve(ServiceCommandLine commandLine, string? configYaml)
    {
        var yaml = ReadYaml(configYaml);
        ImmutableArray<string> Values(string key, string fallback) =>
            commandLine.GetFlags(key) is [_, ..] flags ? flags
            : yaml.TryGetValue(key, out var fromFile) ? fromFile
            : [fallback];

        // A repeated listen address adds a listener; for the other settings the last value wins.
        return new ExporterSettings(
            Split(Values(EnabledFlag, DefaultsToken), lastWins: commandLine.GetFlag(EnabledFlag) is not null),
            Split(Values(DisabledFlag, ""), lastWins: commandLine.GetFlag(DisabledFlag) is not null),
            Split(Values(ListenFlag, DefaultListenAddress), lastWins: false),
            Values(PathFlag, DefaultMetricsPath)[^1]);
    }

    /// <summary>Returns the same instance when nothing is missing.</summary>
    public ServiceCommandLine ApplyRequired(ServiceCommandLine commandLine)
    {
        var result = commandLine;

        var effective = EnabledCollectors
            .SelectMany(c => c == DefaultsToken ? Requirements.DefaultCollectors.Split(',') : [c])
            .ToHashSet(StringComparer.Ordinal);
        var missing = Requirements.RequiredCollectors.Where(c => !effective.Contains(c)).ToList();
        if (missing.Count > 0)
        {
            result = result.WithFlag(EnabledFlag, string.Join(',', EnabledCollectors.Concat(missing)));
        }

        var disabled = DisabledCollectors.Where(c => !Requirements.RequiredCollectors.Contains(c)).ToList();
        if (disabled.Count != DisabledCollectors.Length)
        {
            result = result.WithFlag(DisabledFlag, string.Join(',', disabled));
        }

        var loopbackOnly = ListenAddresses.All(IsLoopback)
            && ListenAddresses.Any(a => a is "127.0.0.1:9182" or "localhost:9182");
        if (!loopbackOnly)
        {
            result = result.WithFlag(ListenFlag, $"127.0.0.1:{Requirements.ExporterPort}");
        }

        if (MetricsPath != DefaultMetricsPath)
        {
            result = result.WithFlag(PathFlag, DefaultMetricsPath);
        }

        return result;
    }

    private static bool IsLoopback(string address) =>
        address.StartsWith("127.", StringComparison.Ordinal)
        || address.StartsWith("localhost:", StringComparison.OrdinalIgnoreCase)
        || address.StartsWith("[::1]:", StringComparison.Ordinal);

    private static ImmutableArray<string> Split(ImmutableArray<string> values, bool lastWins) =>
        [.. (lastWins ? values.TakeLast(1) : values)
            .SelectMany(v => v.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))];

    // Keys may be nested mappings or dotted names; both end up as dotted names.
    private static Dictionary<string, ImmutableArray<string>> ReadYaml(string? text)
    {
        var values = new Dictionary<string, ImmutableArray<string>>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(text))
        {
            return values;
        }

        try
        {
            var stream = new YamlStream();
            stream.Load(new StringReader(text));
            switch (stream.Documents is [var document, ..] ? document.RootNode : null)
            {
                case YamlMappingNode root:
                    Flatten(root, "", values);
                    break;
                case null or YamlScalarNode { Value: null or "" or "~" or "null" }:
                    break;
                default:
                    throw Unreadable(null);
            }
        }
        catch (YamlException e)
        {
            throw Unreadable(e);
        }

        return values;
    }

    private static void Flatten(YamlMappingNode node, string prefix, Dictionary<string, ImmutableArray<string>> values)
    {
        foreach (var (keyNode, value) in node.Children)
        {
            var key = prefix + (keyNode as YamlScalarNode)?.Value;
            switch (value)
            {
                case YamlMappingNode mapping:
                    Flatten(mapping, key + ".", values);
                    break;
                case YamlSequenceNode sequence:
                    values[key] = [.. sequence.Children.OfType<YamlScalarNode>().Select(n => n.Value ?? "")];
                    break;
                case YamlScalarNode scalar:
                    values[key] = [scalar.Value ?? ""];
                    break;
            }
        }
    }

    private static DependencySetupException Unreadable(Exception? inner) => new(
        "Its configuration file could not be read.",
        "Correct or remove the file named in the service's --config.file option.",
        inner);
}
