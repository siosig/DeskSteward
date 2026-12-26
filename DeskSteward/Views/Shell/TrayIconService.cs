using System.Drawing;
using System.Windows.Forms;
using DeskSteward.Services.Abstractions;
using DeskSteward.Services.Abstractions.Features;

namespace DeskSteward.Views.Shell;

public sealed class TrayIconService : IDisposable
{
    private const int BalloonMilliseconds = 3000;

    private readonly NotifyIcon _notifyIcon;
    private readonly TrayMenu _menu;
    private readonly MainWindow _mainWindow;
    private readonly ITrayFeatures _features;
    private readonly Func<Task> _requestExit;

    public TrayIconService(
        MainWindow mainWindow, ISettingsWindowOpener settings, ITrayFeatures features, Func<Task> requestExit)
    {
        _mainWindow = mainWindow;
        _features = features;
        _requestExit = requestExit;

        Icon icon;
        using (var iconStream = AppIconResource.OpenStream())
        {
            icon = iconStream is not null ? new Icon(iconStream) : SystemIcons.Application;
        }

        _menu = new TrayMenu(features, () => OnUiThread(settings.Open), OnExit);
        _notifyIcon = new NotifyIcon
        {
            Icon = icon,
            Text = "DeskSteward",
            ContextMenuStrip = _menu.Menu,
            Visible = true
        };
        // A double-click also brings the main window back, the only way to do so once it is hidden. Its first
        // click has already opened the settings, so they are brought to the front again afterwards.
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) OnUiThread(settings.Open);
        };
        _notifyIcon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            ShowWindow();
            OnUiThread(settings.Open);
        };
        features.NotificationRequested += OnNotificationRequested;
    }

    private void ShowWindow() => OnUiThread(() =>
    {
        _mainWindow.Show();
        _mainWindow.Activate();
    });

    // Raised on any thread. Posted so that a notification never blocks the feature thread.
    private void OnNotificationRequested(string message) =>
        System.Windows.Application.Current.Dispatcher.InvokeAsync(
            () => _notifyIcon.ShowBalloonTip(BalloonMilliseconds, "DeskSteward", message, ToolTipIcon.None));

    private static void OnUiThread(Action action) => System.Windows.Application.Current.Dispatcher.Invoke(action);

    // Exit processing disposes this icon, so run it after leaving the menu event.
    private void OnExit() => System.Windows.Application.Current.Dispatcher.InvokeAsync(_requestExit);

    public void Dispose()
    {
        _features.NotificationRequested -= OnNotificationRequested;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
    }
}
