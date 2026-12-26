using WindowsMetrics.Models.StartupApps;
using WindowsMetrics.Services.Features;
using WindowsMetrics.Tests.Support.Features;

namespace WindowsMetrics.Tests.Features;

public sealed class FeatureHostStartupTests : IDisposable
{
    private const string ExePath = @"C:\apps\app.exe";

    private readonly FeatureHostHarness _harness = new();

    private FeatureHost Host => _harness.Host;

    public void Dispose() => _harness.Dispose();

    [Fact]
    public async Task Enabled_LaunchesOnceAtStartAndReportsTheStatus()
    {
        Arrange(enabled: true);
        int changes = 0;
        Host.StatusChanged += () => changes++;

        await Host.StartAsync();
        int changesAtStart = changes;
        RunTimers();
        await Host.ApplyAsync(_ => { });
        RunTimers();

        Assert.Equal(ExePath, Assert.Single(_harness.Launcher.Launched).ExePath);
        Assert.Equal(StartupAppState.Launched, Host.StartupAppStatus.GetState("app.exe"));
        Assert.True(changes > changesAtStart);
    }

    [Fact]
    public async Task Disabled_DoesNotLaunch()
    {
        Arrange(enabled: false);

        await Host.StartAsync();
        RunTimers();

        Assert.Empty(_harness.Launcher.Launched);
    }

    [Fact]
    public async Task KurokoRunning_DoesNotLaunch()
    {
        Arrange(enabled: true);
        _harness.Guard.KurokoRunning = true;

        await Host.StartAsync();
        RunTimers();

        Assert.Empty(_harness.Launcher.Launched);
    }

    [Fact]
    public async Task EnabledLater_DoesNotLaunchImmediately()
    {
        Arrange(enabled: false);
        await Host.StartAsync();

        await Host.ApplyAsync(s => s.Features.StartupApps = true);
        RunTimers();

        Assert.Empty(_harness.Launcher.Launched);
    }

    [Fact]
    public async Task Stop_CancelsTheScheduledLaunch()
    {
        Arrange(enabled: true);
        await Host.StartAsync();

        await Host.StopAsync();
        RunTimers();

        Assert.Empty(_harness.Launcher.Launched);
    }

    [Fact]
    public async Task CapturePlacement_AsksTheService()
    {
        _harness.Launcher.Running.Add(ExePath);

        PlacementCapture capture = await Host.CapturePlacementAsync(ExePath);

        Assert.Equal(PlacementCaptureError.WindowNotFound, capture.Error);
    }

    private void Arrange(bool enabled)
    {
        _harness.Store.Stored.Features.StartupApps = enabled;
        _harness.Store.Stored.StartupApps.Add(new StartupApp { ExePath = ExePath });
    }

    private void RunTimers() => _harness.Time.Advance(TimeSpan.Zero);
}
