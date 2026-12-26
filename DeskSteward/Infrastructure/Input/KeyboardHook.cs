using DeskSteward.Infrastructure.Interop;
using DeskSteward.Models.Input;
using DeskSteward.Services.Abstractions.Input;
using DeskSteward.Services.Diagnostics;

namespace DeskSteward.Infrastructure.Input;

/// <summary>Hosts WH_KEYBOARD_LL on a dedicated thread. Keys are only observed, not consumed.</summary>
/// <remarks>
/// If the installing thread stops pumping messages, Windows treats it as exceeding LowLevelHooksTimeout and
/// silently removes the hook, so a dedicated thread hosts it. The callback does not allocate, log, or wait.
/// </remarks>
public sealed class KeyboardHook : IKeyboardHook
{
    private const nint WmKeyUp = 0x0101;
    private const nint WmSysKeyUp = 0x0105;

    private readonly Lock _gate = new();
    private readonly ControlKeyTracker _controlKeyTracker = new();

    // Held in a field so that the delegate is not collected while registered.
    private readonly LowLevelKeyboardProc _hookProc;

    private volatile Action<int>? _imeKeyCallback;
    private volatile Action? _languageSwitchCallback;
    private volatile Action<bool>? _controlKeyCallback;
    private volatile Action<HotkeyPress>? _keyDownCallback;

    private Thread? _thread;
    private int _leaseCount;
    private volatile bool _stopRequested;
    private volatile bool _isRunning;

    public KeyboardHook() => _hookProc = HookProc;

    public bool IsRunning => _isRunning;

    public IDisposable? Acquire()
    {
        lock (_gate)
        {
            if (_leaseCount == 0 && !StartThread())
            {
                return null;
            }

            _leaseCount++;
            return new Lease(this);
        }
    }

    public void SetImeKeyCallback(Action<int>? callback) => _imeKeyCallback = callback;

    public void SetLanguageSwitchCallback(Action? callback) => _languageSwitchCallback = callback;

    public void SetControlKeyCallback(Action<bool>? callback) => _controlKeyCallback = callback;

    public void SetKeyDownCallback(Action<HotkeyPress>? callback) => _keyDownCallback = callback;

    public void ResetControlKeyState() => _controlKeyTracker.Reset();

    internal void HandleKey(uint vkCode, bool isKeyUp)
    {
        if (!isKeyUp)
        {
            HandleKeyDown(vkCode);
        }

        if (_controlKeyTracker.OnKey(vkCode, isKeyUp))
        {
            _controlKeyCallback?.Invoke(_controlKeyTracker.IsDown);
        }
    }

    private void HandleKeyDown(uint vkCode)
    {
        if (IsImeKey(vkCode))
        {
            _imeKeyCallback?.Invoke((int)vkCode);
        }

        if (vkCode == VirtualKeys.Space && (IsDown(VirtualKeys.LWin) || IsDown(VirtualKeys.RWin)))
        {
            _languageSwitchCallback?.Invoke();
        }

        if (_keyDownCallback is { } keyDown && !IsModifierKey(vkCode))
        {
            keyDown(new HotkeyPress((int)vkCode, ReadModifiers()));
        }
    }

    private static bool IsImeKey(uint vkCode) => (int)vkCode is
        VirtualKeys.Kana or VirtualKeys.Kanji or VirtualKeys.Convert or VirtualKeys.NonConvert or
        VirtualKeys.ImeOn or VirtualKeys.ImeOff or VirtualKeys.OemAuto or VirtualKeys.OemEnlw;

    private static bool IsModifierKey(uint vkCode) => (int)vkCode is
        VirtualKeys.Shift or VirtualKeys.LShift or VirtualKeys.RShift or
        VirtualKeys.Control or VirtualKeys.LControl or VirtualKeys.RControl or
        VirtualKeys.Menu or VirtualKeys.LMenu or VirtualKeys.RMenu or
        VirtualKeys.LWin or VirtualKeys.RWin;

    private static int ReadModifiers()
    {
        int modifiers = 0;
        if (IsDown(VirtualKeys.Control))
        {
            modifiers |= ModifierFlags.Control;
        }

        if (IsDown(VirtualKeys.Shift))
        {
            modifiers |= ModifierFlags.Shift;
        }

        if (IsDown(VirtualKeys.Menu))
        {
            modifiers |= ModifierFlags.Alt;
        }

        if (IsDown(VirtualKeys.LWin) || IsDown(VirtualKeys.RWin))
        {
            modifiers |= ModifierFlags.Win;
        }

        return modifiers;
    }

    private static bool IsDown(int virtualKey) => (NativeMethods.GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    private unsafe nint HookProc(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= 0 && lParam != 0)
        {
            bool keyDown = wParam is (nint)NativeConstants.WM_KEYDOWN or (nint)NativeConstants.WM_SYSKEYDOWN;
            bool keyUp = wParam is WmKeyUp or WmSysKeyUp;
            if (keyDown || keyUp)
            {
                HandleKey(((KBDLLHOOKSTRUCT*)lParam)->VkCode, keyUp);
            }
        }

        return NativeMethods.CallNextHookEx(0, nCode, wParam, lParam);
    }

    private bool StartThread()
    {
        _stopRequested = false;

        using var ready = new ManualResetEventSlim(false);
        var thread = new Thread(() => RunHookThread(ready))
        {
            IsBackground = true,
            Name = "DeskSteward.KeyboardHook",
        };
        thread.Start();
        ready.Wait();

        if (!_isRunning)
        {
            thread.Join();
            FeatureLog.Hook.Warning("Keyboard hook could not be installed");
            return false;
        }

        _thread = thread;
        FeatureLog.Hook.Information("Keyboard hook started");
        return true;
    }

    private void RunHookThread(ManualResetEventSlim ready)
    {
        nint hook = NativeMethods.SetWindowsHookExW(
            NativeConstants.WH_KEYBOARD_LL, _hookProc, NativeMethods.GetModuleHandleW(0), 0);
        _isRunning = hook != 0;
        ready.Set();

        if (hook == 0)
        {
            return;
        }

        while (!_stopRequested)
        {
            uint waitResult = NativeMethods.MsgWaitForMultipleObjects(0, 0, false, 100, NativeConstants.QS_ALLINPUT);
            if (waitResult == NativeConstants.WAIT_OBJECT_0)
            {
                while (NativeMethods.PeekMessageW(out MSG msg, 0, 0, 0, NativeConstants.PM_REMOVE))
                {
                    NativeMethods.TranslateMessage(in msg);
                    NativeMethods.DispatchMessageW(in msg);
                }
            }
        }

        NativeMethods.UnhookWindowsHookEx(hook);
        _isRunning = false;
    }

    private void Release()
    {
        lock (_gate)
        {
            if (--_leaseCount > 0)
            {
                return;
            }

            _stopRequested = true;
            _thread?.Join();
            _thread = null;
            FeatureLog.Hook.Information("Keyboard hook stopped");
        }
    }

    private sealed class Lease(KeyboardHook owner) : IDisposable
    {
        private KeyboardHook? _owner = owner;

        public void Dispose() => Interlocked.Exchange(ref _owner, null)?.Release();
    }
}
