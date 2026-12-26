using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WindowsMetrics.Services.Abstractions;
using WindowsMetrics.ViewModels;
using WindowsMetrics.Views.Shell;

namespace WindowsMetrics;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly IWindowPositionStore _positionStore;
    private readonly DispatcherTimer _desktopTimer;

    public MainWindow(MainViewModel viewModel, IWindowPositionStore positionStore)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _positionStore = positionStore;
        DataContext = viewModel;

        // Load the icon from the embedded manifest resource: a relative pack URI in XAML
        // needs Assembly.Location (empty in single-file publish) and crashes InitializeComponent().
        using (var iconStream = AppIconResource.OpenStream())
        {
            if (iconStream is not null)
            {
                Icon = BitmapFrame.Create(iconStream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            }
        }

        viewModel.Calendar.PropertyChanged += OnCalendarChanged;
        Loaded += OnLoaded;
        Closing += OnClosing;

        // Explorer offers no public change notification for desktop switches, so poll.
        _desktopTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _desktopTimer.Tick += (_, _) => _viewModel.Desktop.Refresh();
        _desktopTimer.Start();
        _viewModel.Desktop.Refresh();
    }

    private const int WM_NCHITTEST = 0x0084;
    private const int HTRIGHT = 11;
    private const int HTLEFT = 10;
    private const int HTBOTTOMRIGHT = 17;
    private const int HTBOTTOMLEFT = 16;
    private const int ResizeGrip = 6; // px

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_NCHITTEST)
        {
            NativeMethods.GetCursorPos(out var pt);
            var left   = Left;
            var right  = Left + ActualWidth;
            var bottom = Top + ActualHeight;
            bool nearRight  = pt.X >= right  - ResizeGrip;
            bool nearLeft   = pt.X <= left   + ResizeGrip;
            bool nearBottom = pt.Y >= bottom - ResizeGrip;

            if (nearRight && nearBottom) { handled = true; return (IntPtr)HTBOTTOMRIGHT; }
            if (nearLeft  && nearBottom) { handled = true; return (IntPtr)HTBOTTOMLEFT; }
            if (nearRight)               { handled = true; return (IntPtr)HTRIGHT; }
            if (nearLeft)                { handled = true; return (IntPtr)HTLEFT; }
        }
        return IntPtr.Zero;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        source?.AddHook(WndProc);

        MicaHelper.Apply(this);
        var pos = _positionStore.Load();
        if (pos.HasValue)
        {
            Left = pos.Value.Left;
            Top = pos.Value.Top;
            Width = Math.Clamp(pos.Value.Width, 260, 800);
        }
        else
        {
            // Default: top-right
            var screen = System.Windows.SystemParameters.WorkArea;
            Left = screen.Right - Width - 16;
            Top = screen.Top + 16;
        }

        SyncClockTimer();
        _viewModel.Settings.Initialize();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        _positionStore.Save(new WindowPosition(Left, Top, Width));
    }

    private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    public void ToggleSettings() => _viewModel.Settings.TogglePanelCommand.Execute(null);

    private void CalendarHeader_Toggle(object sender, MouseButtonEventArgs e) =>
        _viewModel.Calendar.ToggleCommand.Execute(null);

    private void OnCalendarChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CalendarViewModel.IsExpanded))
            SyncClockTimer();
    }

    // 閉じている間は時計を描き直す必要がないので、タイマーも止める。
    private void SyncClockTimer()
    {
        if (_viewModel.Calendar.IsExpanded) DtSection.StartTimer(); else DtSection.StopTimer();
    }
}
