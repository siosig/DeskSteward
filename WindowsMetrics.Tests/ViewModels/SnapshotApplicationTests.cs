using WindowsMetrics.Models;
using WindowsMetrics.Models.Display;
using WindowsMetrics.Tests.Support;

namespace WindowsMetrics.Tests.ViewModels;

[Collection(WpfCollection.Name)]
public sealed class SnapshotApplicationTests(WpfFixture wpf)
{
    private const MetricsProvider Exporter = MetricsProvider.WindowsExporter;
    private const MetricsProvider Lhm = MetricsProvider.LibreHardwareMonitor;

    private static readonly DateTimeOffset At = new(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(9));

    private static ProviderHealth Online(MetricsProvider provider) =>
        ProviderHealth.CreateInitial(provider).WithSuccess(At);

    private static ProviderHealth Offline(MetricsProvider provider, string error = "timeout") =>
        ProviderHealth.CreateInitial(provider).WithFailure(At, error);

    private static MetricsSnapshot WithStates(params ProviderHealth[] states) =>
        new() { ProviderStates = states.ToDictionary(s => s.Provider) };

    private async Task<(ConnectionState State, string Tooltip)> ApplyStatesAsync(params ProviderHealth[] states)
    {
        using var host = new SectionTestHost(wpf);
        await host.ApplyAsync(WithStates(states));
        return (host.ConnectionState, host.ConnectionTooltip);
    }

    [Fact]
    public async Task Connection_NoProviders_IsAllOfflineWithEmptyTooltip()
    {
        var (state, tooltip) = await ApplyStatesAsync();

        Assert.Equal(ConnectionState.AllOffline, state);
        Assert.Equal(string.Empty, tooltip);
    }

    [Fact]
    public async Task Connection_AllSucceeded_IsAllOnlineInProviderOrder()
    {
        var (state, tooltip) = await ApplyStatesAsync(Online(Lhm), Online(Exporter));

        Assert.Equal(ConnectionState.AllOnline, state);
        Assert.Equal(
            "windows_exporter: online (last update 03:04:05)" + Environment.NewLine +
            "LibreHardwareMonitor: online (last update 03:04:05)",
            tooltip);
    }

    [Fact]
    public async Task Connection_AllFailed_IsAllOfflineWithReasonOnlyWhenPresent()
    {
        var (state, tooltip) = await ApplyStatesAsync(Offline(Exporter), Offline(Lhm, error: ""));

        Assert.Equal(ConnectionState.AllOffline, state);
        Assert.Equal(
            "windows_exporter: offline since 03:04:05 (timeout)" + Environment.NewLine +
            "LibreHardwareMonitor: offline since 03:04:05",
            tooltip);
    }

    [Fact]
    public async Task Connection_Mixed_IsDegraded()
    {
        var (state, _) = await ApplyStatesAsync(Online(Exporter), Offline(Lhm));

        Assert.Equal(ConnectionState.Degraded, state);
    }

    [Fact]
    public async Task Connection_NeverScraped_IsAllOfflineAndConnecting()
    {
        var (state, tooltip) = await ApplyStatesAsync(ProviderHealth.CreateInitial(Exporter));

        Assert.Equal(ConnectionState.AllOffline, state);
        Assert.Equal("windows_exporter: connecting...", tooltip);
    }

    [Fact]
    public async Task Sparkline_FailedSnapshots_AreStillPlotted()
    {
        using var host = new SectionTestHost(wpf);

        await host.ApplyAsync(
            new MetricsSnapshot { Origin = new SnapshotOrigin(Exporter, Succeeded: false) },
            new MetricsSnapshot { Origin = new SnapshotOrigin(Lhm, Succeeded: false) },
            new MetricsSnapshot());

        Assert.Equal(3, host.SparklinePointCount);
    }

    [Theory]
    [InlineData(Exporter, true, 1, 0)]
    [InlineData(Exporter, false, 0, 0)]
    [InlineData(Lhm, true, 0, 1)]
    [InlineData(Lhm, false, 0, 0)]
    public async Task TrendRevisions_BySnapshotOrigin_AdvanceOnlyOnOwnSuccess(
        MetricsProvider provider, bool succeeded, int usage, int board)
    {
        using var host = new SectionTestHost(wpf);

        await host.ApplyAsync(SampleSnapshots.Full() with { Origin = new SnapshotOrigin(provider, succeeded) });

        Assert.Equal((usage, board), (host.UsageTrendRevision, host.BoardTrendRevision));
    }

    [Fact]
    public async Task Apply_ConsecutiveWrites_RunInOrderOnUiThread()
    {
        using var host = new SectionTestHost(wpf);
        var snapshots = Enumerable.Range(1, 20)
            .Select(i => new MetricsSnapshot { Memory = new MemoryInfo { TotalBytes = i } })
            .ToArray();

        await host.ApplyAsync(snapshots);

        Assert.Equal(
            Enumerable.Range(1, 20).Select(i => new AppliedSnapshot(i, OnUiThread: true)),
            host.Applied);
    }
}
