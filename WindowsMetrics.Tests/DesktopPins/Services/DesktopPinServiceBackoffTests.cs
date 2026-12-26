using System.IO;
using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Services.DesktopPins;

namespace WindowsMetrics.Tests.DesktopPins.Services;

public sealed class DesktopPinServiceBackoffTests : IDisposable
{
    // Wait time sufficiently longer than the total of the retries (50 + 100 + 200 ms).
    private const int SettleMs = 1500;

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "WindowsMetricsTests", Guid.NewGuid().ToString("N"));
    private readonly FakeDesktopPinShell _shell = new();
    private readonly DesktopPinService _service;
    private volatile (nint Hwnd, string ProcessName)[] _windows = [];
    private int _enumerations;

    public DesktopPinServiceBackoffTests()
    {
        _service = new DesktopPinService(
            _shell,
            new DesktopPinRecordStore(_directory),
            () => (0, string.Empty),
            () =>
            {
                Interlocked.Increment(ref _enumerations);
                return _windows;
            })
        {
            SweepBackoff = new DesktopPinBackoff(50, 200),
        };
    }

    public void Dispose()
    {
        _service.Dispose();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private static List<DesktopPinRule> Rules(params string[] names) =>
        [.. names.Select(n => new DesktopPinRule { ProcessName = n })];

    private int Enumerations => Volatile.Read(ref _enumerations);

    private DesktopPinRuleState State(string name) => _service.Status.GetRuleStatus(name).State;

    [Fact]
    public void Unapplied_IsRetriedUntilMaxDelayThenStops()
    {
        _service.Start(Rules("a"));
        Thread.Sleep(SettleMs);

        // One bulk apply at startup + three retries at 50, 100, 200 ms.
        Assert.Equal(4, Enumerations);
    }

    [Fact]
    public void WindowOpenedAfterStart_IsAppliedWithoutForegroundChange()
    {
        _service.Start(Rules("a"));
        Thread.Sleep(60);
        _windows = [(1, "a")];
        Thread.Sleep(SettleMs);

        Assert.Equal(DesktopPinRuleState.Applied, State("a"));
    }

    [Fact]
    public void AllApplied_StopsRetrying()
    {
        _windows = [(1, "a")];
        _service.Start(Rules("a"));
        Thread.Sleep(SettleMs);

        Assert.Equal(1, Enumerations);
    }

    [Fact]
    public void Retry_SkipsAppliedApps()
    {
        _windows = [(1, "a")];
        _service.Start(Rules("a", "b"));
        Thread.Sleep(SettleMs);

        Assert.Equal(4, Enumerations);
        Assert.Equal(1, _shell.Count("GetAppUserModelId"));
    }

    [Fact]
    public void AddingApp_RestartsBackoff()
    {
        _service.Start(Rules("a"));
        Thread.Sleep(SettleMs);

        _service.UpdateRules(Rules("a", "b"));
        Thread.Sleep(SettleMs);

        Assert.Equal(8, Enumerations);
    }

    [Fact]
    public void SaveWithoutNewApp_DoesNotRestartBackoff()
    {
        _service.Start(Rules("a", "b"));
        Thread.Sleep(SettleMs);

        _service.UpdateRules(Rules("a"));
        Thread.Sleep(SettleMs);

        Assert.Equal(5, Enumerations);
    }
}
