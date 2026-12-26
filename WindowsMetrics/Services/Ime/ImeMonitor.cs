using Serilog.Events;
using WindowsMetrics.Models.Ime;
using WindowsMetrics.Services.Abstractions.Features;
using WindowsMetrics.Services.Abstractions.Ime;
using WindowsMetrics.Services.Abstractions.Input;
using WindowsMetrics.Services.Abstractions.Windows;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Services.Ime;

/// <summary>Watches the IME state, with a 30 ms debounce and a 200 ms verification window for optimistic updates.</summary>
/// <remarks>
/// <see cref="Start"/> and <see cref="Stop"/> are called on the feature thread. <see cref="ImeStateChanged"/> is raised
/// on the hook thread (IME keys), a timer thread (debounced checks) or the feature thread (language switch).
/// </remarks>
public sealed class ImeMonitor(
    IImeDetector imeDetector,
    IPixelImeDetector pixelDetector,
    IKeyboardHook keyboardHook,
    IForegroundWatcher foregroundWatcher,
    IForegroundWindowInfo foregroundWindow,
    IFeatureDispatcher dispatcher,
    TimeProvider timeProvider) : IDisposable
{
    private const int DebounceDelayMs = 30;
    private const int VerificationDelayMs = 200;

    private readonly Lock _stateLock = new();
    private ITimer? _debounceTimer;
    private IDisposable? _keyboardLease;
    private IDisposable? _foregroundSubscription;
    private Type? _lastTickErrorType;
    private int _runningFlag; // 0 = stopped, 1 = running (operated with Interlocked)
    private int _isChecking;  // 0 = idle, 1 = checking (prevents concurrent checks)
    private bool _disposed;

    // State read and written only under _stateLock.
    private LanguageInfo _lastState = new(LanguageType.English, false);
    private bool _trackedImeState;
    private LanguageType? _trackedLanguageForTerminal;
    private long? _optimisticUpdateTimestamp;

    // Advanced on each key that changes the inferred state. A check that started before the latest key is stale and is
    // discarded, so that the inference is not overwritten with a value read before the key press.
    private long _keyGeneration;

    /// <summary>Raised when the IME state changes.</summary>
    public event Action<LanguageInfo>? ImeStateChanged;

    /// <summary>The latest IME state currently held.</summary>
    public LanguageInfo CurrentState
    {
        get { lock (_stateLock) { return _lastState; } }
    }

    private bool IsRunning => Volatile.Read(ref _runningFlag) != 0;

    /// <summary>Starts monitoring and performs the initial check.</summary>
    public bool Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (Interlocked.Exchange(ref _runningFlag, 1) != 0)
        {
            // Retries a hook that could not be installed by an earlier call.
            _keyboardLease ??= keyboardHook.Acquire();
            return true;
        }

        _debounceTimer = timeProvider.CreateTimer(OnDebounceTick, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        keyboardHook.SetImeKeyCallback(OnImeKeyPressed);
        keyboardHook.SetLanguageSwitchCallback(OnLanguageSwitchDetected);
        _keyboardLease = keyboardHook.Acquire();
        FeatureLog.Ime.Information("ImeMonitor.Start: KeyboardHook={KbdOk}", _keyboardLease is not null);

        _foregroundSubscription = foregroundWatcher.Subscribe(OnForegroundChanged);

        // Initial check.
        OnForegroundChanged();
        return true;
    }

    /// <summary>Stops monitoring and releases the hook and the subscription.</summary>
    public void Stop()
    {
        if (Interlocked.Exchange(ref _runningFlag, 0) == 0)
        {
            return;
        }

        // Stop the timer and wait for a running callback to complete.
        _debounceTimer?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _debounceTimer = null;

        // The hook is a shared instance, so only the own callbacks and lease are removed.
        keyboardHook.SetImeKeyCallback(null);
        keyboardHook.SetLanguageSwitchCallback(null);
        _keyboardLease?.Dispose();
        _keyboardLease = null;

        _foregroundSubscription?.Dispose();
        _foregroundSubscription = null;

        FeatureLog.Ime.Information("ImeMonitor.Stop");
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Stop();
        _disposed = true;
    }

    private void OnForegroundChanged()
    {
        if (!IsRunning)
        {
            return;
        }

        _debounceTimer?.Change(TimeSpan.FromMilliseconds(DebounceDelayMs), Timeout.InfiniteTimeSpan);
    }

    // An unhandled exception on a timer thread would terminate the process.
    private void OnDebounceTick(object? state)
    {
        if (!IsRunning)
        {
            return;
        }

        try
        {
            CheckImeState(forceUpdate: false);
            _lastTickErrorType = null;
        }
        catch (Exception ex)
        {
            if (_lastTickErrorType != ex.GetType())
            {
                _lastTickErrorType = ex.GetType();
                FeatureLog.Ime.Error(ex, "ImeMonitor.OnDebounceTick: check failed");
            }
        }
    }

    // Pixel detection is used only when IMM32 cannot be read, the tracked state is resynchronized only by a definite
    // result, and the tracked state is used as is when no determination is possible.
    private void CheckImeState(bool forceUpdate)
    {
        if (Interlocked.CompareExchange(ref _isChecking, 1, 0) != 0)
        {
            return;
        }

        try
        {
            nint hwndForeground = foregroundWindow.GetForegroundWindow();
            if (hwndForeground == 0)
            {
                FeatureLog.Ime.Debug("ImeMonitor.CheckImeState: skipped (no foreground window)");
                return;
            }

            LanguageType? trackedLanguageForTerminal;
            long generationAtStart;
            lock (_stateLock)
            {
                trackedLanguageForTerminal = _trackedLanguageForTerminal;
                generationAtStart = _keyGeneration;
            }

            ImeDetectionResult detection = imeDetector.GetCurrentImeState(trackedLanguageForTerminal);
            LanguageType language = detection.State.Language;
            bool immIsOpen = detection.State.IsImeOn;
            bool immReliable = detection.ReliableStatus;

            bool? pixelIsOn = ImeStateRules.NeedsPixelFallback(language, immReliable)
                ? pixelDetector.DetectImeStateTimed(language)
                : null;

            LanguageInfo state;
            bool stale;
            bool trackedSnapshot;
            ImeStateSource source;
            bool shouldFire;
            lock (_stateLock)
            {
                stale = _keyGeneration != generationAtStart;
                trackedSnapshot = _trackedImeState;

                ImeResolution resolution = ImeStateRules.Resolve(language, immIsOpen, immReliable, pixelIsOn, trackedSnapshot);
                source = resolution.Source;
                state = new LanguageInfo(language, resolution.IsImeOn);

                if (!stale && resolution.ResyncsTrackedState)
                {
                    _trackedImeState = resolution.IsImeOn;
                }

                bool stateChanged = state != _lastState;
                long elapsed = _optimisticUpdateTimestamp is { } optimisticAt
                    ? (long)timeProvider.GetElapsedTime(optimisticAt).TotalMilliseconds
                    : long.MaxValue;
                shouldFire = ImeStateRules.ShouldFire(stale, stateChanged, forceUpdate, elapsed, VerificationDelayMs);

                if (shouldFire)
                {
                    _lastState = state;
                }
            }

            // Checked first so that not even argument boxing occurs while diagnostic logging is disabled.
            if (FeatureLog.LevelSwitch.MinimumLevel <= LogEventLevel.Debug)
            {
                FeatureLog.Ime.Debug(
                    "ImeMonitor.CheckImeState: fg=0x{ForegroundWindow:X}/{ForegroundThreadId} query=0x{QueryWindow:X}/{QueryThreadId} " +
                    "lang={Language} imm={ImmIsOpen} reliable={ImmReliable} pixel={PixelIsOn} tracked={TrackedImeState} source={Source} ime={ImeOn} stale={Stale} fire={Fire}",
                    detection.ForegroundWindow, detection.ForegroundThreadId, detection.QueryWindow, detection.QueryThreadId,
                    language, immIsOpen, immReliable, pixelIsOn, trackedSnapshot, source, state.IsImeOn, stale, shouldFire);
            }

            if (shouldFire)
            {
                ImeStateChanged?.Invoke(state);
            }
        }
        finally
        {
            Interlocked.Exchange(ref _isChecking, 0);
        }
    }

    // Runs on the hook thread without marshaling to add no delay. No logging here: hook callbacks must stay light.
    private void OnImeKeyPressed(int vkCode)
    {
        LanguageInfo optimisticState;

        lock (_stateLock)
        {
            if (ImeStateRules.InferFromKey(vkCode, _trackedImeState) is not { } inference)
            {
                return;
            }

            _trackedImeState = inference.IsImeOn;
            if (inference.ImpliesJapaneseLanguage)
            {
                _trackedLanguageForTerminal = LanguageType.Japanese;
            }

            _keyGeneration++;
            optimisticState = new LanguageInfo(LanguageType.Japanese, _trackedImeState);
            _lastState = optimisticState;
            _optimisticUpdateTimestamp = timeProvider.GetTimestamp();
        }

        ImeStateChanged?.Invoke(optimisticState);

        // Verify the estimate after 200 ms.
        _debounceTimer?.Change(TimeSpan.FromMilliseconds(VerificationDelayMs), Timeout.InfiniteTimeSpan);
    }

    // Win+Space language switching, notified on the hook thread.
    private void OnLanguageSwitchDetected() => dispatcher.Post(ApplyLanguageSwitch);

    private void ApplyLanguageSwitch()
    {
        if (!IsRunning)
        {
            return;
        }

        nint hwnd = foregroundWindow.GetForegroundWindow();
        if (hwnd == 0)
        {
            return;
        }

        int langId = foregroundWindow.GetKeyboardLanguageId(hwnd);

        lock (_stateLock)
        {
            _trackedLanguageForTerminal = ImeLanguageRules.GetLanguageType(langId);
        }

        CheckImeState(forceUpdate: true);
    }
}
