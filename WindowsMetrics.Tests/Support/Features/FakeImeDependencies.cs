using WindowsMetrics.Models.Ime;
using WindowsMetrics.Models.Input;
using WindowsMetrics.Services.Abstractions.Ime;
using WindowsMetrics.Services.Abstractions.Input;
using WindowsMetrics.Services.Abstractions.Windows;

namespace WindowsMetrics.Tests.Support.Features;

internal sealed class FakeImeDetector : IImeDetector
{
    public LanguageType Language { get; set; } = LanguageType.Japanese;

    public bool IsImeOn { get; set; }

    public bool Reliable { get; set; } = true;

    public Exception? Failure { get; set; }

    public ImeDetectionResult GetCurrentImeState(LanguageType? trackedLanguageForTerminal) =>
        Failure is null ? new(new LanguageInfo(Language, IsImeOn), Reliable, 1, 1, 1, 1) : throw Failure;
}

internal sealed class FakePixelImeDetector : IPixelImeDetector
{
    public bool? Result { get; set; }

    public int DetectCount { get; private set; }

    public bool? DetectImeStateTimed(LanguageType language)
    {
        DetectCount++;
        return Result;
    }

    public void ReleaseResources()
    {
    }
}

internal sealed class FakeKeyboardHook : IKeyboardHook
{
    public Action<int>? ImeKey { get; private set; }

    public Action? LanguageSwitch { get; private set; }

    public bool AcquireSucceeds { get; set; } = true;

    public int LeaseCount { get; private set; }

    public bool IsRunning => LeaseCount > 0;

    public IDisposable? Acquire()
    {
        if (!AcquireSucceeds)
        {
            return null;
        }

        LeaseCount++;
        return new FakeLease(() => LeaseCount--);
    }

    public void SetImeKeyCallback(Action<int>? callback) => ImeKey = callback;

    public void SetLanguageSwitchCallback(Action? callback) => LanguageSwitch = callback;

    public void SetControlKeyCallback(Action<bool>? callback)
    {
    }

    public void SetKeyDownCallback(Action<HotkeyPress>? callback)
    {
    }

    public void ResetControlKeyState()
    {
    }
}

internal sealed class FakeForegroundWatcher : IForegroundWatcher
{
    public Action? Changed { get; private set; }

    public bool IsRunning => Changed is not null;

    public IDisposable Subscribe(Action onForegroundChanged)
    {
        Changed = onForegroundChanged;
        return new FakeLease(() => Changed = null);
    }
}

internal sealed class FakeForegroundWindowInfo : IForegroundWindowInfo
{
    public nint Window { get; set; } = 100;

    public int LanguageId { get; set; } = 0x0411;

    public nint GetForegroundWindow() => Window;

    public int GetKeyboardLanguageId(nint hwnd) => LanguageId;
}

/// <summary>Runs the release action on the first dispose only.</summary>
internal sealed class FakeLease(Action release) : IDisposable
{
    private Action? _release = release;

    public void Dispose()
    {
        _release?.Invoke();
        _release = null;
    }
}
