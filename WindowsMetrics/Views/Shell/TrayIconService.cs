using System.Drawing;
using System.Windows.Forms;
using WindowsMetrics.Services.Abstractions;
using WindowsMetrics.Services.Abstractions.Features;

namespace WindowsMetrics.Views.Shell;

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
            Text = "WindowsMetrics",
            ContextMenuStrip = _menu.Menu,
            Visible = true
        };
        _notifyIcon.MouseDoubleClick += (_, _) => ShowWindow();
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
            () => _notifyIcon.ShowBalloonTip(BalloonMilliseconds, "WindowsMetrics", message, ToolTipIcon.None));

    private static void OnUiThread(Action action) => System.Windows.Application.Current.Dispatcher.Invoke(action);

    // 終了の処理はこのアイコンを破棄するので、メニューのイベントを抜けてから実行する。
    private void OnExit() => System.Windows.Application.Current.Dispatcher.InvokeAsync(_requestExit);

    public void Dispose()
    {
        _features.NotificationRequested -= OnNotificationRequested;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
    }
}
