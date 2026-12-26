using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Services.Abstractions.Windows;

namespace WindowsMetrics.Infrastructure.Ime;

/// <inheritdoc cref="IForegroundWindowInfo"/>
public sealed class ForegroundWindowInfo : IForegroundWindowInfo
{
    public nint GetForegroundWindow() => NativeMethods.GetForegroundWindow();

    public int GetKeyboardLanguageId(nint hwnd)
    {
        uint threadId = NativeMethods.GetWindowThreadProcessId(hwnd, out _);
        return (int)(NativeMethods.GetKeyboardLayout(threadId) & 0xFFFF);
    }
}
