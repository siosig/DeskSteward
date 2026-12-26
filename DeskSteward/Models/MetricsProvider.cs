namespace DeskSteward.Models;

/// <summary>
/// One of the two local metrics sources DeskSteward polls directly over HTTP.
/// </summary>
public enum MetricsProvider
{
    WindowsExporter,
    LibreHardwareMonitor,
}
