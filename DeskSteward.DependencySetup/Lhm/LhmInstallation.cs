namespace DeskSteward.DependencySetup;

/// <summary>A LibreHardwareMonitor executable found on this PC.</summary>
internal sealed record LhmInstallation(string ExecutablePath, Version FileVersion)
{
    public string ConfigPath =>
        Path.Combine(Path.GetDirectoryName(ExecutablePath)!, "LibreHardwareMonitor.config");
}
