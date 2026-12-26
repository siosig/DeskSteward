namespace DeskSteward.Models.Input;

public static class VirtualKeys
{
    public const int Back = 0x08;
    public const int Tab = 0x09;
    public const int Return = 0x0D;
    public const int Shift = 0x10;
    public const int Control = 0x11;
    public const int Menu = 0x12;
    public const int Pause = 0x13;
    public const int CapsLock = 0x14;

    // 0x15 is shared by Kana and Hangul.
    public const int Kana = 0x15;
    public const int Hangeul = 0x15;
    public const int ImeOn = 0x16;
    public const int Kanji = 0x19;
    public const int ImeOff = 0x1A;
    public const int Escape = 0x1B;
    public const int Convert = 0x1C;
    public const int NonConvert = 0x1D;
    public const int Space = 0x20;
    public const int Prior = 0x21;
    public const int Next = 0x22;
    public const int End = 0x23;
    public const int Home = 0x24;
    public const int Left = 0x25;
    public const int Up = 0x26;
    public const int Right = 0x27;
    public const int Down = 0x28;
    public const int Snapshot = 0x2C;
    public const int Insert = 0x2D;
    public const int Delete = 0x2E;
    public const int LWin = 0x5B;
    public const int RWin = 0x5C;
    public const int Apps = 0x5D;
    public const int F1 = 0x70;
    public const int F2 = 0x71;
    public const int F3 = 0x72;
    public const int F4 = 0x73;
    public const int F5 = 0x74;
    public const int F6 = 0x75;
    public const int F7 = 0x76;
    public const int F8 = 0x77;
    public const int F9 = 0x78;
    public const int F10 = 0x79;
    public const int F11 = 0x7A;
    public const int F12 = 0x7B;
    public const int F13 = 0x7C;
    public const int F14 = 0x7D;
    public const int F15 = 0x7E;
    public const int F16 = 0x7F;
    public const int F17 = 0x80;
    public const int F18 = 0x81;
    public const int F19 = 0x82;
    public const int F20 = 0x83;
    public const int F21 = 0x84;
    public const int F22 = 0x85;
    public const int F23 = 0x86;
    public const int F24 = 0x87;
    public const int NumLock = 0x90;
    public const int Scroll = 0x91;
    public const int LShift = 0xA0;
    public const int RShift = 0xA1;
    public const int LControl = 0xA2;
    public const int RControl = 0xA3;
    public const int LMenu = 0xA4;
    public const int RMenu = 0xA5;
    public const int VolumeMute = 0xAD;
    public const int VolumeDown = 0xAE;
    public const int VolumeUp = 0xAF;
    public const int MediaNextTrack = 0xB0;
    public const int MediaPrevTrack = 0xB1;
    public const int MediaStop = 0xB2;
    public const int MediaPlayPause = 0xB3;
    public const int LaunchMail = 0xB4;
    public const int LaunchMediaSelect = 0xB5;
    public const int LaunchApp1 = 0xB6;
    public const int LaunchApp2 = 0xB7;
    public const int ProcessKey = 0xE5;
    public const int DbeAlphanumeric = 0xF0;

    // Depending on the keyboard, 0xF3 and 0xF4 act as full-width/half-width or IME toggle.
    public const int DbeSbcsChar = 0xF3;
    public const int OemAuto = 0xF3;
    public const int DbeDbcsChar = 0xF4;
    public const int OemEnlw = 0xF4;
}
