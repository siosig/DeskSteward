using System.Runtime.InteropServices;
using DeskSteward.Infrastructure.Interop;
using DeskSteward.Models.Hotkeys;
using DeskSteward.Services.Abstractions.Hotkeys;

namespace DeskSteward.Infrastructure.Hotkeys;

/// <summary>Sends clicks, wheel input, and cursor movement with <c>SendInput</c>.</summary>
public sealed class MouseCommands : IMouseCommands
{
    public CommandError? Execute(int cmdId) => cmdId switch
    {
        37 or 43 or 108 => Click(NativeConstants.MOUSEEVENTF_LEFTDOWN, NativeConstants.MOUSEEVENTF_LEFTUP),
        44 => Click(NativeConstants.MOUSEEVENTF_RIGHTDOWN, NativeConstants.MOUSEEVENTF_RIGHTUP),
        45 => Click(NativeConstants.MOUSEEVENTF_MIDDLEDOWN, NativeConstants.MOUSEEVENTF_MIDDLEUP),
        75 => Scroll(3),
        76 => Scroll(-3),
        79 => MoveRelative(-10, 0),
        80 => MoveRelative(10, 0),
        _ => CommandError.InvalidCommand,
    };

    private static CommandError? Click(uint downFlag, uint upFlag) =>
        Send(new MOUSEINPUT { Flags = downFlag }, new MOUSEINPUT { Flags = upFlag });

    private static CommandError? MoveRelative(int dx, int dy) =>
        Send(new MOUSEINPUT { Dx = dx, Dy = dy, Flags = NativeConstants.MOUSEEVENTF_MOVE });

    // A negative notch count goes into MouseData as is, in two's complement.
    private static CommandError? Scroll(int notches) => Send(new MOUSEINPUT
    {
        MouseData = unchecked((uint)(notches * (int)NativeConstants.WHEEL_DELTA)),
        Flags = NativeConstants.MOUSEEVENTF_WHEEL,
    });

    private static CommandError? Send(params MOUSEINPUT[] events)
    {
        INPUT[] inputs = [.. events.Select(mi => new INPUT { Type = NativeConstants.INPUT_MOUSE, U = new InputUnion { Mi = mi } })];
        uint sent = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
        return sent == 0 ? CommandError.ApiCallFailed : null;
    }
}
