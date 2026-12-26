using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace WindowsMetrics.Infrastructure.Interop;

// Consolidates Win32 structures, constants, and delegates. Values are based on the official Win32 API documentation (learn.microsoft.com).

#region Structures

// Fixed-length UTF-16 buffers instead of ByValTStr. LibraryImport source generation requires blittable structures.
[InlineArray(32)]
internal struct FixedChar32
{
    private ushort _element;

    public override readonly string ToString()
    {
        ReadOnlySpan<ushort> units = this;
        return FixedChars.ToString(units);
    }
}

[InlineArray(128)]
internal struct FixedChar128
{
    private ushort _element;

    public override readonly string ToString()
    {
        ReadOnlySpan<ushort> units = this;
        return FixedChars.ToString(units);
    }
}

internal static class FixedChars
{
    public static string ToString(ReadOnlySpan<ushort> units)
    {
        ReadOnlySpan<char> chars = MemoryMarshal.Cast<ushort, char>(units);
        int end = chars.IndexOf('\0');
        return new string(end < 0 ? chars : chars[..end]);
    }
}

[StructLayout(LayoutKind.Sequential)]
internal struct POINT
{
    public int X;
    public int Y;
}

[StructLayout(LayoutKind.Sequential)]
internal struct SIZE
{
    public int CX;
    public int CY;
}

[StructLayout(LayoutKind.Sequential)]
internal struct RECT
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;

    public readonly int Width => Right - Left;
    public readonly int Height => Bottom - Top;
}

// https://learn.microsoft.com/windows/win32/api/wingdi/ns-wingdi-blendfunction
[StructLayout(LayoutKind.Sequential)]
internal struct BLENDFUNCTION
{
    public byte BlendOp;
    public byte BlendFlags;
    public byte SourceConstantAlpha;
    public byte AlphaFormat;
}

// https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-windowpos
[StructLayout(LayoutKind.Sequential)]
internal struct WINDOWPOS
{
    public nint Hwnd;
    public nint HwndInsertAfter;
    public int X;
    public int Y;
    public int Cx;
    public int Cy;
    public uint Flags;
}

// https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-msg
// For the manual message pump (PeekMessageW/TranslateMessage/DispatchMessageW) of the dedicated HookEngine thread.
[StructLayout(LayoutKind.Sequential)]
internal struct MSG
{
    public nint Hwnd;
    public uint Message;
    public nuint WParam;
    public nint LParam;
    public uint Time;
    public POINT Pt;
}

// https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-kbdllhookstruct
[StructLayout(LayoutKind.Sequential)]
internal struct KBDLLHOOKSTRUCT
{
    public uint VkCode;
    public uint ScanCode;
    public uint Flags;
    public uint Time;
    public nint DwExtraInfo;
}

// https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-msllhookstruct
[StructLayout(LayoutKind.Sequential)]
internal struct MSLLHOOKSTRUCT
{
    public POINT Pt;
    public uint MouseData;
    public uint Flags;
    public uint Time;
    public nint DwExtraInfo;
}

// https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-guithreadinfo
[StructLayout(LayoutKind.Sequential)]
internal struct GUITHREADINFO
{
    public uint CbSize;
    public uint Flags;
    public nint HwndActive;
    public nint HwndFocus;
    public nint HwndCapture;
    public nint HwndMenuOwner;
    public nint HwndMoveSize;
    public nint HwndCaret;
    public RECT RcCaret;

    public static GUITHREADINFO Create() => new() { CbSize = (uint)Marshal.SizeOf<GUITHREADINFO>() };
}

// Used by WindowCommands.MaximizeActiveWindow to determine whether the window is maximized.
// https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-windowplacement
[StructLayout(LayoutKind.Sequential)]
internal struct WINDOWPLACEMENT
{
    public uint Length;
    public uint Flags;
    public uint ShowCmd;
    public POINT PtMinPosition;
    public POINT PtMaxPosition;
    public RECT RcNormalPosition;

    public static WINDOWPLACEMENT Create() => new() { Length = (uint)Marshal.SizeOf<WINDOWPLACEMENT>() };
}

// https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-monitorinfoexw
[StructLayout(LayoutKind.Sequential)]
internal struct MONITORINFOEXW
{
    public uint CbSize;
    public RECT RcMonitor;
    public RECT RcWork;
    public uint DwFlags;
    public FixedChar32 SzDevice;

    public static MONITORINFOEXW Create() => new() { CbSize = (uint)Marshal.SizeOf<MONITORINFOEXW>() };
}

// Monitor identifiers returned by EnumDisplayDevicesW. Fixed-length Unicode strings are declared the same way as in MONITORINFOEXW.
// https://learn.microsoft.com/windows/win32/api/wingdi/ns-wingdi-display_devicew
[StructLayout(LayoutKind.Sequential)]
internal struct DISPLAY_DEVICEW
{
    public uint Cb;
    public FixedChar32 DeviceName;
    public FixedChar128 DeviceString;
    public uint StateFlags;
    public FixedChar128 DeviceID;
    public FixedChar128 DeviceKey;

    public static DISPLAY_DEVICEW Create() => new() { Cb = (uint)Marshal.SizeOf<DISPLAY_DEVICEW>() };
}

// https://learn.microsoft.com/windows/win32/api/wingdi/ns-wingdi-devmodew (only the range needed for the rotation of cmd 18/23)
[StructLayout(LayoutKind.Sequential)]
internal struct DEVMODEW
{
    public FixedChar32 DmDeviceName;
    public ushort DmSpecVersion;
    public ushort DmDriverVersion;
    public ushort DmSize;
    public ushort DmDriverExtra;
    public uint DmFields;

    public int DmPositionX;
    public int DmPositionY;
    public uint DmDisplayOrientation;
    public uint DmDisplayFixedOutput;

    public short DmColor;
    public short DmDuplex;
    public short DmYResolution;
    public short DmTTOption;
    public short DmCollate;
    public FixedChar32 DmFormName;
    public ushort DmLogPixels;
    public uint DmBitsPerPel;
    public uint DmPelsWidth;
    public uint DmPelsHeight;
    public uint DmDisplayFlagsOrNup;
    public uint DmDisplayFrequency;
    public uint DmICMMethod;
    public uint DmICMIntent;
    public uint DmMediaType;
    public uint DmDitherType;
    public uint DmReserved1;
    public uint DmReserved2;
    public uint DmPanningWidth;
    public uint DmPanningHeight;
}

// https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-input
[StructLayout(LayoutKind.Sequential)]
internal struct INPUT
{
    public uint Type;
    public InputUnion U;
}

[StructLayout(LayoutKind.Explicit)]
internal struct InputUnion
{
    [FieldOffset(0)] public MOUSEINPUT Mi;
    [FieldOffset(0)] public KEYBDINPUT Ki;
}

[StructLayout(LayoutKind.Sequential)]
internal struct MOUSEINPUT
{
    public int Dx;
    public int Dy;
    public uint MouseData;
    public uint Flags;
    public uint Time;
    public nint ExtraInfo;
}

[StructLayout(LayoutKind.Sequential)]
internal struct KEYBDINPUT
{
    public ushort Vk;
    public ushort Scan;
    public uint Flags;
    public uint Time;
    public nint ExtraInfo;
}

// https://learn.microsoft.com/windows/win32/api/wingdi/ns-wingdi-bitmapinfoheader
// Since bmiColors of BITMAPINFO is not referenced for 32bpp/BI_RGB, only the header is defined.
[StructLayout(LayoutKind.Sequential)]
internal struct BITMAPINFOHEADER
{
    public uint BiSize;
    public int BiWidth;
    public int BiHeight;
    public ushort BiPlanes;
    public ushort BiBitCount;
    public uint BiCompression;
    public uint BiSizeImage;
    public int BiXPelsPerMeter;
    public int BiYPelsPerMeter;
    public uint BiClrUsed;
    public uint BiClrImportant;
}

#endregion

#region delegate

internal delegate nint LowLevelKeyboardProc(int nCode, nint wParam, nint lParam);
internal delegate nint LowLevelMouseProc(int nCode, nint wParam, nint lParam);
internal delegate void WinEventProc(nint hWinEventHook, uint eventType, nint hwnd, int idObject, int idChild, uint idEventThread, uint dwmsEventTime);
internal delegate bool EnumWindowsProc(nint hwnd, nint lParam);
internal delegate bool MonitorEnumProc(nint hMonitor, nint hdcMonitor, ref RECT lprcMonitor, nint dwData);

#endregion
