using System.Diagnostics;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Models.Ime;
using WindowsMetrics.Services.Abstractions.Ime;

namespace WindowsMetrics.Infrastructure.Ime;

/// <summary>IMM32 と前面ウィンドウから IME の状態を判定する。</summary>
public sealed class ImeDetector : IImeDetector
{
    /// <summary>
    /// <paramref name="queryWindow"/> の IME の ON/OFF を返す。Success はいずれかの方法で取得できたかを表す。
    /// </summary>
    public static (bool IsOpen, bool Success) GetImeOpenStatus(nint queryWindow)
    {
        // 別スレッドの値を成功と扱うと誤った OFF になる (Windows 11 のメモ帳で実測) ので、
        // 失敗しても queryWindow 以外には問い合わせない。
        nint imeWnd = NativeMethods.ImmGetDefaultIMEWnd(queryWindow);
        if (imeWnd != 0)
        {
            // 応答しないウィンドウで止まらないように SendMessageTimeout を使う。
            nint sendResult = NativeMethods.SendMessageTimeoutW(
                imeWnd,
                (uint)NativeConstants.WM_IME_CONTROL,
                (nuint)NativeConstants.IMC_GETOPENSTATUS,
                0,
                NativeConstants.SMTO_ABORTIFHUNG,
                100,
                out nuint result);
            if (sendResult != 0)
            {
                return (result != 0, true);
            }
        }

        nint hImc = NativeMethods.ImmGetContext(queryWindow);
        if (hImc != 0)
        {
            bool isOpen = NativeMethods.ImmGetOpenStatus(hImc);
            NativeMethods.ImmReleaseContext(queryWindow, hImc);
            return (isOpen, true);
        }

        return (false, false);
    }

    public ImeDetectionResult GetCurrentImeState(LanguageType? trackedLanguageForTerminal)
    {
        nint hwndForeground = NativeMethods.GetForegroundWindow();
        if (hwndForeground == 0)
        {
            return new ImeDetectionResult(new LanguageInfo(LanguageType.English, false), false, 0, 0, 0, 0);
        }

        uint foregroundThreadId = NativeMethods.GetWindowThreadProcessId(hwndForeground, out uint pid);
        string processName = GetProcessNameNoExt(pid);

        // 取得に失敗したら focusWindow は 0 で、SelectQueryWindow が前面ウィンドウを選ぶ。
        var guiInfo = GUITHREADINFO.Create();
        nint focusWindow = NativeMethods.GetGUIThreadInfo(foregroundThreadId, ref guiInfo) ? guiInfo.HwndFocus : 0;

        nint queryWindow = ImeStateRules.SelectQueryWindow(hwndForeground, focusWindow);
        uint queryThreadId = queryWindow == hwndForeground
            ? foregroundThreadId
            : NativeMethods.GetWindowThreadProcessId(queryWindow, out _);

        // 入力言語も問い合わせ先のスレッドで判定する。
        nint hkl = NativeMethods.GetKeyboardLayout(queryThreadId);
        int langId = (int)(hkl & 0xFFFF);

        (bool imeOpen, bool imeSuccess) = GetImeOpenStatus(queryWindow);

        LanguageType language = ImeLanguageRules.GetLanguageType(langId);
        if (ImeLanguageRules.IsTerminalProcess(processName) && trackedLanguageForTerminal.HasValue)
        {
            language = trackedLanguageForTerminal.Value;
        }

        // 日本語以外は IME OFF と同じ表示にする。
        if (language != LanguageType.Japanese)
        {
            imeOpen = false;
        }

        return new ImeDetectionResult(
            new LanguageInfo(language, imeOpen), imeSuccess, hwndForeground, foregroundThreadId, queryWindow, queryThreadId);
    }

    // プロセスの終了やアクセス拒否では、例外を投げずに空文字列を返す。
    private static string GetProcessNameNoExt(uint pid)
    {
        if (pid == 0)
        {
            return string.Empty;
        }

        try
        {
            using var process = Process.GetProcessById((int)pid);
            return process.ProcessName;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }
}
