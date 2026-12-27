using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

public sealed class DependencyReportTests
{
    private static readonly ItemResult Failed = new("PawnIO", ItemStatus.Failed, "It is not installed.", "Check the connection.");
    private static readonly ItemResult Warned = new("LibreHardwareMonitor", ItemStatus.Warning, "Firewall is off.", "Turn it on.");

    [Fact]
    public void ToDialogText_Failure_ListsItemRemedyLogAndRetry()
    {
        var report = new DependencyReport([Failed, new("windows_exporter", ItemStatus.Ready, "Ready.")]);

        var text = report.ToDialogText(@"C:\logs\a.log");

        Assert.True(report.HasFailure);
        Assert.True(report.NeedsAttention);
        Assert.StartsWith("Setup could not finish these items:", text);
        Assert.Contains("- PawnIO: It is not installed.", text);
        Assert.Contains("What to do: Check the connection.", text);
        Assert.Contains("Then run DeskSteward Setup again.", text);
        Assert.Contains(@"Log: C:\logs\a.log", text);
        Assert.DoesNotContain("windows_exporter", text);
    }

    [Fact]
    public void ToDialogText_WarningOnly_OmitsRetry()
    {
        var report = new DependencyReport([Warned]);

        var text = report.ToDialogText("log");

        Assert.False(report.HasFailure);
        Assert.True(report.NeedsAttention);
        Assert.StartsWith("Setup finished, but these items need attention:", text);
        Assert.Contains("- LibreHardwareMonitor: Firewall is off.", text);
        Assert.DoesNotContain("Then run", text);
    }

    [Fact]
    public void ToDialogText_FailureAndWarning_ListsBoth()
    {
        var text = new DependencyReport([Failed, Warned]).ToDialogText("log");

        Assert.Contains("PawnIO", text);
        Assert.Contains("LibreHardwareMonitor", text);
    }
}
