using System.ComponentModel;
using System.Diagnostics;
using System.Media;
using System.Runtime.InteropServices;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Services.Abstractions.Hotkeys;

namespace WindowsMetrics.Infrastructure.Hotkeys;

/// <summary>システムの画面やツールを開くなどの、その他のコマンド。</summary>
public sealed class SystemCommands : ISystemCommands
{
    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-messagebeep
    private const uint MbOk = 0x00000000;

    public CommandError? Execute(int cmdId, string param) => cmdId switch
    {
        6 => ShellOpen("taskmgr.exe"),
        12 => ShellOpen("control.exe"),
        22 => PlaySoundFile(param),
        24 => string.IsNullOrEmpty(param) ? CommandError.InvalidCommand : ShellOpen(param),
        61 => ClearClipboard(),
        66 => CaptureScreen(),
        70 => OpenSettings(param),
        85 => OpenSettings("display"),
        86 => OpenSettings("sound"),
        87 => OpenSettings("personalization"),
        88 => OpenSettings("network-status"),
        95 => ShellOpen("explorer.exe"),
        96 => ShellOpen("notepad.exe"),
        97 => ShellOpen("calc.exe"),
        98 => ShellOpen("mspaint.exe"),
        99 => ShellOpen("cmd.exe"),
        104 => OpenSettings("windowsupdate"),
        105 => OpenSettings("appsfeatures"),
        109 => ShellOpen(string.IsNullOrEmpty(param) ? "explorer.exe" : param),
        113 => OpenSettings("printers"),
        114 => OpenSettings("bluetooth"),
        _ => CommandError.InvalidCommand,
    };

    private static CommandError? OpenSettings(string page) => ShellOpen("ms-settings:" + page);

    private static CommandError? PlaySoundFile(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            _ = NativeMethods.MessageBeep(MbOk);
            return null;
        }

        try
        {
            // 読み込みは同期で行って不正なファイルを検出し、再生は非同期にする。
            using SoundPlayer player = new(path);
            player.Load();
            player.Play();
            return null;
        }
        catch (Exception)
        {
            return CommandError.ApiCallFailed;
        }
    }

    private static CommandError? ClearClipboard()
    {
        if (!NativeMethods.OpenClipboard(0))
        {
            return CommandError.ApiCallFailed;
        }

        NativeMethods.EmptyClipboard();
        NativeMethods.CloseClipboard();
        return null;
    }

    // 画面の取り込みは、OS 標準の PrintScreen の動作に任せる。
    private static CommandError? CaptureScreen()
    {
        ushort key = (ushort)NativeConstants.VK_SNAPSHOT;
        INPUT[] inputs =
        [
            new() { Type = NativeConstants.INPUT_KEYBOARD, U = new InputUnion { Ki = new KEYBDINPUT { Vk = key } } },
            new()
            {
                Type = NativeConstants.INPUT_KEYBOARD,
                U = new InputUnion { Ki = new KEYBDINPUT { Vk = key, Flags = NativeConstants.KEYEVENTF_KEYUP } },
            },
        ];
        uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
        return sent == 0 ? CommandError.ApiCallFailed : null;
    }

    private static CommandError? ShellOpen(string target)
    {
        ProcessStartInfo startInfo = new(target) { UseShellExecute = true, Verb = "open" };
        try
        {
            // 既存のプロセスが再利用されると null が返るが、失敗ではない。
            using Process? process = Process.Start(startInfo);
            return null;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return CommandError.ApiCallFailed;
        }
    }
}
