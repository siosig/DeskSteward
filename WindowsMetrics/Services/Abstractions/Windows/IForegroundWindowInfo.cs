namespace WindowsMetrics.Services.Abstractions.Windows;

public interface IForegroundWindowInfo
{
    nint GetForegroundWindow();

    int GetKeyboardLanguageId(nint hwnd);
}
