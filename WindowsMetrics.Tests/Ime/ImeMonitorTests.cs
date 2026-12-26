using WindowsMetrics.Models.Ime;
using WindowsMetrics.Services.Ime;
using WindowsMetrics.Tests.Support.Features;

namespace WindowsMetrics.Tests.Ime;

public sealed class ImeMonitorTests : IDisposable
{
    private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(30);
    private static readonly TimeSpan Verification = TimeSpan.FromMilliseconds(200);

    private readonly FakeImeDetector _detector = new();
    private readonly FakePixelImeDetector _pixel = new();
    private readonly FakeKeyboardHook _keyboard = new();
    private readonly FakeForegroundWatcher _watcher = new();
    private readonly FakeForegroundWindowInfo _window = new();
    private readonly ManualTimeProvider _time = new();
    private readonly List<LanguageInfo> _states = [];
    private readonly ImeMonitor _monitor;

    public ImeMonitorTests()
    {
        _monitor = new ImeMonitor(_detector, _pixel, _keyboard, _watcher, _window, new InlineDispatcher(), _time);
        _monitor.ImeStateChanged += _states.Add;
    }

    public void Dispose() => _monitor.Dispose();

    private void StartAndSettle()
    {
        _monitor.Start();
        _time.Advance(Debounce);
        _states.Clear();
    }

    [Fact]
    public void Start_ChecksStateAfterDebounce()
    {
        _detector.IsImeOn = true;

        _monitor.Start();
        Assert.Empty(_states);
        _time.Advance(Debounce);

        Assert.Equal(new LanguageInfo(LanguageType.Japanese, true), Assert.Single(_states));
    }

    [Fact]
    public void ImeKey_NotifiesEstimateImmediately()
    {
        StartAndSettle();

        _keyboard.ImeKey!(ImeStateRules.VkKanji);

        Assert.Equal(new LanguageInfo(LanguageType.Japanese, true), Assert.Single(_states));
        Assert.True(_monitor.CurrentState.IsImeOn);
    }

    [Fact]
    public void ImeKey_IsVerifiedByReliableDetection()
    {
        StartAndSettle();

        _keyboard.ImeKey!(ImeStateRules.VkImeOn);
        _time.Advance(Verification);

        Assert.Equal([true, false], _states.Select(s => s.IsImeOn));
        Assert.Equal(0, _pixel.DetectCount);
    }

    [Fact]
    public void UnreliableDetection_UsesPixelResult()
    {
        _detector.Reliable = false;
        _pixel.Result = true;

        _monitor.Start();
        _time.Advance(Debounce);

        Assert.True(Assert.Single(_states).IsImeOn);
        Assert.Equal(1, _pixel.DetectCount);
    }

    [Fact]
    public void ForegroundSwitch_RechecksState()
    {
        StartAndSettle();
        _window.Window = 200;
        _detector.IsImeOn = true;

        _watcher.Changed!();
        _time.Advance(Debounce);

        Assert.True(Assert.Single(_states).IsImeOn);
    }

    [Fact]
    public void LanguageSwitch_ForcesNotification()
    {
        StartAndSettle();
        _time.Advance(Verification);

        _keyboard.LanguageSwitch!();

        Assert.Single(_states);
    }

    [Fact]
    public void Stop_DetachesCallbacksAndCancelsTimer()
    {
        _detector.IsImeOn = true;
        _monitor.Start();

        _monitor.Stop();
        _time.Advance(Verification);

        Assert.Empty(_states);
        Assert.Null(_keyboard.ImeKey);
        Assert.Null(_keyboard.LanguageSwitch);
        Assert.False(_keyboard.IsRunning);
        Assert.False(_watcher.IsRunning);
        Assert.Equal(0, _time.ActiveTimerCount);
    }

    [Fact]
    public void Start_AfterStop_MonitorsAgain()
    {
        StartAndSettle();
        _monitor.Stop();
        _detector.IsImeOn = true;

        _monitor.Start();
        _time.Advance(Debounce);

        Assert.True(Assert.Single(_states).IsImeOn);
        Assert.Equal(1, _keyboard.LeaseCount);
    }

    [Fact]
    public void Start_RetriesHookThatFailedToInstall()
    {
        _keyboard.AcquireSucceeds = false;
        _monitor.Start();
        _keyboard.AcquireSucceeds = true;

        _monitor.Start();

        Assert.Equal(1, _keyboard.LeaseCount);
    }

    [Fact]
    public void TimerCheckFailure_IsContainedAndLaterChecksRun()
    {
        _detector.Failure = new InvalidOperationException("detection failed");
        _monitor.Start();
        _time.Advance(Debounce);
        _detector.Failure = null;
        _detector.IsImeOn = true;

        _watcher.Changed!();
        _time.Advance(Debounce);

        Assert.True(Assert.Single(_states).IsImeOn);
    }

    [Fact]
    public void Dispose_ReleasesHookAndSubscription()
    {
        _monitor.Start();

        _monitor.Dispose();

        Assert.False(_keyboard.IsRunning);
        Assert.False(_watcher.IsRunning);
    }
}
