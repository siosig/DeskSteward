using WindowsMetrics.Infrastructure.DesktopPins;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Services.Abstractions.Hotkeys;
using WindowsMetrics.Services.Abstractions.Windows;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Infrastructure.Hotkeys;

/// <summary>仮想デスクトップの切り替え・作成・削除と、前面のウィンドウの移動。Windows 11 以降に限る。</summary>
public sealed class VirtualDesktopCommands(IWindowFinder windows) : IVirtualDesktopCommands
{
    // https://learn.microsoft.com/windows/win32/inputdev/virtual-key-codes
    private const ushort VkControl = 0x11;
    private const ushort VkLeft = 0x25;
    private const ushort VkRight = 0x27;
    private const ushort VkF4 = 0x73;
    private const ushort VkD = 'D';

    public CommandError? SwitchNext() => SendDesktopShortcut(VkRight);

    public CommandError? SwitchPrevious() => SendDesktopShortcut(VkLeft);

    public CommandError? CreateNew() => SendDesktopShortcut(VkD);

    public CommandError? CloseCurrent() => SendDesktopShortcut(VkF4);

    public CommandError? MoveForegroundWindow(int cmdId)
    {
        if (!IsSupported())
        {
            return CommandError.PlatformNotSupported;
        }

        (uint direction, bool follow) = CommandArguments.WindowMoveFor(cmdId);
        nint hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == 0)
        {
            return CommandError.ApiCallFailed;
        }

        using DesktopPinShell shell = new(windows);
        int hr = shell.Connect(out _);
        if (hr >= 0)
        {
            hr = shell.MoveWindowToAdjacentDesktop(hwnd, direction);
        }

        if (hr < 0)
        {
            FeatureLog.Command.Warning("Failed to move to the virtual desktop: id={CmdId} hr=0x{Hr:X8}", cmdId, hr);
            return CommandError.ApiCallFailed;
        }

        return follow
            ? SendDesktopShortcut(direction == CommandArguments.DirectionLeft ? VkLeft : VkRight)
            : null;
    }

    private static bool IsSupported() => CommandArguments.IsWindows11OrLater(Environment.OSVersion.Version);

    // 押されたままの修飾キーを離してから Win+Ctrl+キーを送る。
    private static CommandError? SendDesktopShortcut(ushort key) => IsSupported()
        ? WindowShortcutCommands.Send((ushort)NativeConstants.VK_LWIN, VkControl, key)
        : CommandError.PlatformNotSupported;
}
