using WindowsMetrics.Services.Abstractions;

namespace WindowsMetrics.Views.Settings;

/// <summary>Shows one settings window, or brings the open one to the front.</summary>
public sealed class SettingsWindowOpener(Func<SettingsWindow> createWindow) : ISettingsWindowOpener
{
    private SettingsWindow? _window;

    public void Open()
    {
        if (_window is { } open)
        {
            open.Activate();
            return;
        }

        SettingsWindow window = createWindow();
        window.Closed += (_, _) => _window = null;
        window.Initialize();
        _window = window;
        window.Show();
        window.Activate();
    }

    public void Close() => _window?.Close();
}
