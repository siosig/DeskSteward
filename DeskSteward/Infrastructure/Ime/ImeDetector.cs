using System.Diagnostics;
using DeskSteward.Infrastructure.Interop;
using DeskSteward.Models.Ime;
using DeskSteward.Services.Abstractions.Ime;

namespace DeskSteward.Infrastructure.Ime;

/// <summary>Determines the IME state from IMM32 and the foreground window.</summary>
public sealed class ImeDetector : IImeDetector
{
    /// <summary>
    /// Returns the IME ON/OFF state of <paramref name="queryWindow"/>. Success indicates whether either method obtained it.
    /// </summary>
    public static (bool IsOpen, bool Success) GetImeOpenStatus(nint queryWindow)
    {
        // Treating another thread's value as success yields a false OFF (measured in Notepad on Windows 11), so
        // do not query anything but queryWindow, even on failure.
        nint imeWnd = NativeMethods.ImmGetDefaultIMEWnd(queryWindow);
        if (imeWnd != 0)
        {
            // Use SendMessageTimeout so that an unresponsive window does not block.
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

        // If retrieval fails, focusWindow is 0, and SelectQueryWindow picks the foreground window.
        var guiInfo = GUITHREADINFO.Create();
        nint focusWindow = NativeMethods.GetGUIThreadInfo(foregroundThreadId, ref guiInfo) ? guiInfo.HwndFocus : 0;

        nint queryWindow = ImeStateRules.SelectQueryWindow(hwndForeground, focusWindow);
        uint queryThreadId = queryWindow == hwndForeground
            ? foregroundThreadId
            : NativeMethods.GetWindowThreadProcessId(queryWindow, out _);

        // The input language is also determined on the thread being queried.
        nint hkl = NativeMethods.GetKeyboardLayout(queryThreadId);
        int langId = (int)(hkl & 0xFFFF);

        (bool imeOpen, bool imeSuccess) = GetImeOpenStatus(queryWindow);

        LanguageType language = ImeLanguageRules.GetLanguageType(langId);
        if (ImeLanguageRules.IsTerminalProcess(processName) && trackedLanguageForTerminal.HasValue)
        {
            language = trackedLanguageForTerminal.Value;
        }

        // Display non-Japanese languages the same as IME OFF.
        if (language != LanguageType.Japanese)
        {
            imeOpen = false;
        }

        return new ImeDetectionResult(
            new LanguageInfo(language, imeOpen), imeSuccess, hwndForeground, foregroundThreadId, queryWindow, queryThreadId);
    }

    // Return an empty string without throwing on process exit or access denial.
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
