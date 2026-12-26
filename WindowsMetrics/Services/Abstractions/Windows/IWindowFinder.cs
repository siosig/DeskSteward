namespace WindowsMetrics.Services.Abstractions.Windows;

public interface IWindowFinder
{
    nint FindWindowByExeName(string exeFullPathOrName);

    bool BringWindowToFront(nint hwnd);

    string GetProcessNameByHwnd(nint hwnd);

    (nint Hwnd, string ProcessName) GetForegroundTarget();

    IReadOnlyList<(nint Hwnd, string ProcessName)> GetVisibleWindows();
}
