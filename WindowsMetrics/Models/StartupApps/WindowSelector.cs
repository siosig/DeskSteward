namespace WindowsMetrics.Models.StartupApps;

public static class WindowSelector
{
    public static AppWindow? Select(
        IReadOnlyList<AppWindow> windows, nint previous, IReadOnlySet<nint> eligibleFrameless) =>
        Pick(windows.Where(w => w.HasFrame), previous)
        ?? Pick(windows.Where(w => !w.HasFrame && eligibleFrameless.Contains(w.Hwnd)), previous);

    private static AppWindow? Pick(IEnumerable<AppWindow> candidates, nint previous)
    {
        AppWindow? first = null;
        foreach (AppWindow window in candidates)
        {
            if (window.Hwnd == previous)
            {
                return window;
            }

            first ??= window;
        }

        return first;
    }
}
