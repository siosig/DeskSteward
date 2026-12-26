using WindowsMetrics.Models.Localization;
using WindowsMetrics.Services.Features;
using WindowsMetrics.Tests.Support.Features;

namespace WindowsMetrics.Tests.Features;

public sealed class FeatureHostTests : IDisposable
{
    private readonly FeatureHostHarness _harness = new();
    private readonly List<string> _notifications = [];

    private FakeFeatureSettingsStore Store => _harness.Store;

    private FakeKurokoGuard Guard => _harness.Guard;

    public void Dispose() => _harness.Dispose();

    private FeatureHost CreateHost()
    {
        _harness.Host.NotificationRequested += _notifications.Add;
        return _harness.Host;
    }

    [Fact]
    public async Task Start_EverythingOff_DoesNotHoldTheMutex()
    {
        await CreateHost().StartAsync();

        Assert.Equal(0, Guard.HoldCalls);
        Assert.Equal(1, Guard.ReleaseCalls);
    }

    [Fact]
    public async Task Start_KurokoRunning_ReportsOnce()
    {
        Store.Stored.Features.Hotkeys = true;
        Guard.KurokoRunning = true;
        FeatureHost host = CreateHost();

        await host.StartAsync();
        await host.ApplyAsync(_ => { });

        Assert.True(host.Status.IsKurokoRunning);
        Assert.Equal([UiStrings.Features_KurokoRunning], _notifications);
    }

    [Fact]
    public async Task Apply_ClampsSavesAndUpdatesTheSnapshot()
    {
        FeatureHost host = CreateHost();
        await host.StartAsync();

        await host.ApplyAsync(s => s.PollingIntervalSeconds = 0);

        Assert.Equal(1, Store.Stored.PollingIntervalSeconds);
        Assert.Equal(1, host.GetSettingsSnapshot().PollingIntervalSeconds);
        Assert.Equal(1, Store.SaveCount);
    }

    [Fact]
    public async Task Apply_SaveFails_Notifies()
    {
        Store.SaveSucceeds = false;
        FeatureHost host = CreateHost();
        await host.StartAsync();

        await host.ApplyAsync(_ => { });

        Assert.Contains(UiStrings.Settings_SaveFailed, _notifications);
    }

    [Fact]
    public async Task Snapshot_IsACopy()
    {
        FeatureHost host = CreateHost();
        await host.StartAsync();

        host.GetSettingsSnapshot().ImeOnText = "changed";

        Assert.Equal("あ", host.GetSettingsSnapshot().ImeOnText);
    }

    [Fact]
    public async Task Stop_ReleasesTheMutexOnce()
    {
        FeatureHost host = CreateHost();
        await host.StartAsync();
        int releasedAtStart = Guard.ReleaseCalls;

        await host.StopAsync();
        host.StopForSessionEnd();

        Assert.Equal(releasedAtStart + 1, Guard.ReleaseCalls);
    }
}
