using System.IO;
using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Services.DesktopPins;

namespace WindowsMetrics.Tests.DesktopPins.Services;

public sealed class DesktopPinServiceTests : IDisposable
{
    private const int AccessDenied = unchecked((int)0x80070005);

    // Wait time sufficiently longer than the total of the retries (100 + 200 + 400 ms).
    private const int SettleMs = 1500;

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "WindowsMetricsTests", Guid.NewGuid().ToString("N"));
    private readonly FakeDesktopPinShell _shell = new();
    private readonly ManualResetEventSlim _providerGate = new(true);
    private readonly SemaphoreSlim _providerEntered = new(0);
    private readonly DesktopPinService _service;
    private int _providerCalls;

    public DesktopPinServiceTests()
    {
        _service = new DesktopPinService(_shell, new DesktopPinRecordStore(_directory), Foreground);
    }

    // The app disposes it on the feature thread, which is STA; waiting for several handles at once throws there.
    [Fact]
    public void Dispose_OnAnStaThread_DoesNotThrow()
    {
        Exception? failure = null;
        var thread = new Thread(() => failure = Record.Exception(_service.Dispose));
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(failure);
    }

    public void Dispose()
    {
        _providerGate.Set();
        _service.Dispose();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private (nint Hwnd, string ProcessName) Foreground()
    {
        Interlocked.Increment(ref _providerCalls);
        _providerEntered.Release();
        _providerGate.Wait(TimeSpan.FromSeconds(10));
        return (1, "a");
    }

    private static List<DesktopPinRule> Rules() => [new() { ProcessName = "a" }];

    private int ProviderCalls => Volatile.Read(ref _providerCalls);

    private void StartAndSettle()
    {
        _service.Start(Rules());
        Thread.Sleep(SettleMs);
    }

    [Fact]
    public void Notify_WithoutRules_DoesNotCallProvider()
    {
        _service.Start([]);
        _service.NotifyForegroundChanged();
        Thread.Sleep(SettleMs);

        Assert.Equal(0, ProviderCalls);
    }

    [Fact]
    public void Start_AppliesForegroundAndRaisesStatusChanged()
    {
        int raised = 0;
        _service.StatusChanged += () => Interlocked.Increment(ref raised);

        StartAndSettle();

        Assert.Equal(DesktopPinRuleState.Applied, _service.Status.GetRuleStatus("a").State);
        Assert.Equal(1, ProviderCalls);
        Assert.Equal(1, Volatile.Read(ref raised));
    }

    [Fact]
    public void Failure_RetriesAtMostTwice()
    {
        for (int i = 0; i < 10; i++)
        {
            _shell.PinResults.Enqueue(AccessDenied);
        }

        StartAndSettle();

        Assert.Equal(3, ProviderCalls);
        Assert.Equal(DesktopPinRuleState.Failed, _service.Status.GetRuleStatus("a").State);
    }

    [Fact]
    public void NewNotification_ResetsAttempts()
    {
        for (int i = 0; i < 10; i++)
        {
            _shell.PinResults.Enqueue(AccessDenied);
        }
        StartAndSettle();

        _service.NotifyForegroundChanged();
        Thread.Sleep(SettleMs);

        Assert.Equal(6, ProviderCalls);
    }

    [Fact]
    public void NotificationsDuringRun_AreCoalescedIntoOneRerun()
    {
        _providerGate.Reset();
        _service.Start(Rules());
        Assert.True(_providerEntered.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));

        _service.NotifyForegroundChanged();
        Thread.Sleep(300);
        _service.NotifyForegroundChanged();
        Thread.Sleep(300);
        _providerGate.Set();
        Thread.Sleep(SettleMs);

        Assert.Equal(2, ProviderCalls);
    }

    [Fact]
    public void StartAndUpdateRules_ApplyToOpenWindowsOnce()
    {
        int enumerations = 0;
        FakeDesktopPinShell shell = new();
        using DesktopPinService service = new(
            shell,
            new DesktopPinRecordStore(Path.Combine(_directory, "sweep")),
            () => (0, string.Empty),
            () =>
            {
                Interlocked.Increment(ref enumerations);
                return [(2, "b")];
            });

        service.Start([new() { ProcessName = "b" }]);
        Thread.Sleep(SettleMs);
        Assert.Equal(DesktopPinRuleState.Applied, service.Status.GetRuleStatus("b").State);

        service.NotifyForegroundChanged();
        Thread.Sleep(SettleMs);
        Assert.Equal(1, Volatile.Read(ref enumerations));

        service.UpdateRules([new() { ProcessName = "b" }]);
        Thread.Sleep(SettleMs);
        Assert.Equal(2, Volatile.Read(ref enumerations));
    }

    [Fact]
    public void Dispose_StopsWorkAndDisposesShell()
    {
        StartAndSettle();

        _service.Dispose();
        _service.NotifyForegroundChanged();
        _service.RequestProbe();
        _service.UpdateRules(Rules());
        Thread.Sleep(SettleMs);

        Assert.Equal(1, ProviderCalls);
        Assert.Equal(1, _shell.Count("Dispose"));
    }
}
