namespace WindowsMetrics.Models.DesktopPins;

public enum DesktopPinFailureKind
{
    None,
    Disconnected,
    NoView,
    Unsupported,
    Other,
}

public static class DesktopPinHResults
{
    public const int RpcServerUnavailable = unchecked((int)0x800706BA);
    public const int RpcCallFailed = unchecked((int)0x800706BE);
    public const int Disconnected = unchecked((int)0x80010108);
    public const int ServerDied = unchecked((int)0x80010007);
    public const int ServerDiedDne = unchecked((int)0x80010012);
    public const int ObjectNotConnected = unchecked((int)0x800401FD);
    public const int ElementNotFound = unchecked((int)0x8002802B);
    // ERROR_NOT_FOUND. Views of windows that do not appear on the taskbar have no AppUserModelID and return this.
    public const int AppIdNotFound = unchecked((int)0x80070490);
    public const int NoInterface = unchecked((int)0x80004002);
    public const int NotImplemented = unchecked((int)0x80004001);
    public const int Unexpected = unchecked((int)0x8000FFFF);
    public const int Fail = unchecked((int)0x80004005);

    public static DesktopPinFailureKind Classify(int hr) => hr switch
    {
        >= 0 => DesktopPinFailureKind.None,
        RpcServerUnavailable or RpcCallFailed or Disconnected or ServerDied or ServerDiedDne or ObjectNotConnected
            => DesktopPinFailureKind.Disconnected,
        ElementNotFound => DesktopPinFailureKind.NoView,
        NoInterface or NotImplemented => DesktopPinFailureKind.Unsupported,
        _ => DesktopPinFailureKind.Other,
    };
}
