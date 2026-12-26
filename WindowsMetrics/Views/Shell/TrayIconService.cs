using System.Drawing;
using System.Windows;
using System.Windows.Forms;

namespace WindowsMetrics.Views.Shell;

public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly MainWindow _mainWindow;
    private readonly Func<Task> _requestExit;

    public TrayIconService(MainWindow mainWindow, Func<Task> requestExit)
    {
        _mainWindow = mainWindow;
        _requestExit = requestExit;

        Icon icon;
        using (var iconStream = AppIconResource.OpenStream())
        {
            icon = iconStream is not null ? new Icon(iconStream) : SystemIcons.Application;
        }

        var menu = new ContextMenuStrip();
        menu.Items.Add("Settings", null, (_, _) => OnSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => OnExit());

        _notifyIcon = new NotifyIcon
        {
            Icon = icon,
            Text = "WindowsMetrics",
            ContextMenuStrip = menu,
            Visible = true
        };
        _notifyIcon.MouseDoubleClick += (_, _) => ShowWindow();
    }

    private void ShowWindow()
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            _mainWindow.Show();
            _mainWindow.Activate();
        });
    }

    private void OnSettings()
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            _mainWindow.Show();
            _mainWindow.Activate();
            _mainWindow.ToggleSettings();
        });
    }

    // 終了の処理はこのアイコンを破棄するので、メニューのイベントを抜けてから実行する。
    private void OnExit() => System.Windows.Application.Current.Dispatcher.InvokeAsync(_requestExit);

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
