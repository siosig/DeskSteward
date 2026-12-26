namespace WindowsMetrics.Services.Abstractions.DesktopPins;

public enum DesktopPinConnectStage
{
    None,
    Activate,
    QueryService,
}

public interface IDesktopPinShell : IDisposable
{
    int Connect(out DesktopPinConnectStage failedStage);

    void Disconnect();

    int GetAppUserModelId(nint hwnd, out string? appUserModelId);

    int IsAppIdPinned(string appUserModelId, out bool pinned);

    int PinAppId(string appUserModelId);

    int UnpinAppId(string appUserModelId);

    int IsWindowPinned(nint hwnd, out bool pinned);

    int PinWindow(nint hwnd);

    int UnpinWindow(nint hwnd);

    bool IsWindowOwnedBy(nint hwnd, string processName);
}
