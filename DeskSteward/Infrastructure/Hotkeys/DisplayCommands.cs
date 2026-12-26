using System.Runtime.InteropServices;
using DeskSteward.Infrastructure.Interop;
using DeskSteward.Models.Hotkeys;
using DeskSteward.Services.Abstractions.Hotkeys;

namespace DeskSteward.Infrastructure.Hotkeys;

/// <summary>Rotates the primary display. The setting is also persisted to the registry.</summary>
public sealed class DisplayCommands : IDisplayCommands
{
    // https://learn.microsoft.com/windows/win32/api/wingdi/ns-wingdi-devmodew
    private const uint FieldDisplayOrientation = 0x00000080;
    private const uint FieldPelsWidth = 0x00080000;
    private const uint FieldPelsHeight = 0x00100000;

    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-changedisplaysettingsexw
    private const uint CdsUpdateRegistry = 0x00000001;
    private const int DispChangeSuccessful = 0;

    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-enumdisplaysettingsw
    private const uint EnumCurrentSettings = unchecked((uint)-1);

    public CommandError? RotateDisplay(int degrees)
    {
        DEVMODEW dm = new() { DmSize = (ushort)Marshal.SizeOf<DEVMODEW>() };
        if (!NativeMethods.EnumDisplaySettingsW(null, EnumCurrentSettings, ref dm))
        {
            return CommandError.ApiCallFailed;
        }

        uint current = dm.DmDisplayOrientation;
        uint next = degrees switch
        {
            90 => (current + 1) % 4,
            270 => (current + 3) % 4,
            180 => (current + 2) % 4,
            _ => current,
        };

        if (next == current)
        {
            return null;
        }

        // Swap width and height only for rotations that switch between portrait and landscape (current and next orientation differ in parity).
        if ((current % 2) != (next % 2))
        {
            (dm.DmPelsWidth, dm.DmPelsHeight) = (dm.DmPelsHeight, dm.DmPelsWidth);
        }

        dm.DmDisplayOrientation = next;
        dm.DmFields = FieldDisplayOrientation | FieldPelsWidth | FieldPelsHeight;

        int result = NativeMethods.ChangeDisplaySettingsExW(null, ref dm, 0, CdsUpdateRegistry, 0);
        return result == DispChangeSuccessful ? null : CommandError.ApiCallFailed;
    }
}
