using System.Collections.Immutable;

namespace DeskSteward.DependencySetup;

internal static class Requirements
{
    public static readonly Version MinimumExporterVersion = new(0, 31, 0);
    public static readonly Version MinimumLhmVersion = new(0, 9, 5);
    public static readonly Version MinimumPawnIoVersion = new(2, 0, 0);
    public const int DesktopRuntimeMajor = 11;
    public const string ExporterServiceName = "windows_exporter";
    public const int ExporterPort = 9182;
    public const int LhmPort = 8085;
    public static readonly Uri ExporterMetricsUrl = new("http://127.0.0.1:9182/metrics");
    public static readonly Uri LhmMetricsUrl = new("http://127.0.0.1:8085/metrics");
    public static readonly ImmutableArray<string> RequiredCollectors =
        ["cpu", "memory", "system", "logical_disk", "net", "process", "gpu"];
    public const string DefaultCollectors = "cpu,memory,logical_disk,physical_disk,net,os,service,system";
    // Same names as .config/configuration.winget, so a PC configured with it gets no duplicates.
    public const string LhmTaskName = "LibreHardwareMonitor";
    public const string FirewallRuleName = "Block LibreHardwareMonitor Web Server";
}
