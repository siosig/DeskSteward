using WindowsMetrics.Models.Input;

namespace WindowsMetrics.Services.Abstractions.Input;

public interface IKeyboardHook
{
    bool IsRunning { get; }

    /// <summary>Installs the hook for as long as the returned lease lives. Null when it cannot be installed.</summary>
    IDisposable? Acquire();

    // Every callback below runs on the hook thread.
    void SetImeKeyCallback(Action<int>? callback);

    void SetLanguageSwitchCallback(Action? callback);

    void SetControlKeyCallback(Action<bool>? callback);

    void SetKeyDownCallback(Action<HotkeyPress>? callback);

    void ResetControlKeyState();
}
