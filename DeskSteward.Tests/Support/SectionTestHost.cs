using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using DeskSteward.Infrastructure.Desktop;
using DeskSteward.Infrastructure.Settings;
using DeskSteward.Models;
using DeskSteward.Models.Display;
using DeskSteward.Services.Abstractions;
using DeskSteward.Tests.Support.Features;
using DeskSteward.ViewModels;
using DeskSteward.Views.Sections;

namespace DeskSteward.Tests.Support;

public sealed record AppliedSnapshot(double MemoryUsedBytes, bool OnUiThread);

internal sealed class NoSettingsWindow : ISettingsWindowOpener
{
    public void Open()
    {
    }
}

/// <summary>Applies snapshots to the view model and builds the views bound to it.</summary>
public sealed class SectionTestHost : IDisposable
{
    private const double SectionWidth = 300;
    private const string TestRegPath = @"Software\DeskStewardTests_MainWindow";

    private readonly WpfFixture _wpf;
    private readonly MainViewModel _viewModel;
    private readonly List<AppliedSnapshot> _applied = [];

    public SectionTestHost(WpfFixture wpf)
    {
        _wpf = wpf;
        var settings = new AppSettings(TestRegPath);
        _viewModel = new MainViewModel(
                        new CalendarViewModel(settings),
            new DesktopViewModel(new VirtualDesktopReader()),
            new NoSettingsWindow(),
            new WeatherViewModel(Weather, new InlineUiDispatcher()));

    }

    internal FakeWeatherMonitor Weather { get; } = new();
    public IReadOnlyList<AppliedSnapshot> Applied => _applied;
    public ConnectionState ConnectionState => _viewModel.Connection.State;
    public string ConnectionTooltip => _viewModel.Connection.Tooltip;
    public int UsageTrendRevision => _viewModel.Memory.TrendRevision;
    public int BoardTrendRevision => _viewModel.Temperature.TrendRevision;
    public int SparklinePointCount => _viewModel.Network.Sparkline.ToPoints(SectionWidth, 30).Pos.Length;

    public async Task ApplyAsync(params MetricsSnapshot[] snapshots)
    {
        // Flows into the dispatcher operations queued below.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        foreach (var snapshot in snapshots)
        {
            await _wpf.Dispatcher.InvokeAsync(() =>
            {
                _viewModel.Apply(snapshot);
                _applied.Add(new AppliedSnapshot(_viewModel.Memory.UsedBytes, _wpf.Dispatcher.CheckAccess()));
            });
        }
    }

    /// <summary>Must be called on the UI thread.</summary>
    public T Build<T>() where T : FrameworkElement, new()
    {
        var section = new T { DataContext = ContextFor(typeof(T)) };
        Layout(section);
        return section;
    }

    // Mirrors the DataContext that MainWindow.xaml gives each section.
    private object ContextFor(Type section) =>
        section == typeof(MemorySection) || section == typeof(ProcessMemorySection) ? _viewModel.Memory
        : section == typeof(CpuSection) ? _viewModel.Cpu
        : section == typeof(GpuSection) ? _viewModel.Gpu
        : section == typeof(TemperatureSection) ? _viewModel.Temperature
        : section == typeof(DiskSection) ? _viewModel.Disk
        : section == typeof(NetworkTotalSection) || section == typeof(NetworkProcessSection) ? _viewModel.Network
        : section == typeof(WeatherSection) ? _viewModel.Weather
        : _viewModel;

    /// <summary>Must be called on the UI thread. The window is never shown, so Loaded does not run.</summary>
    public MainWindow BuildMainWindow()
    {
        var window = new MainWindow(_viewModel, new WindowPositionStore(TestRegPath));
        Layout((FrameworkElement)window.Content);
        return window;
    }

    public static void Layout(FrameworkElement element)
    {
        element.Measure(new Size(SectionWidth, double.PositiveInfinity));
        element.Arrange(new Rect(0, 0, SectionWidth, element.DesiredSize.Height));
        element.UpdateLayout();
        element.Dispatcher.Invoke(() => { }, DispatcherPriority.Background);
        element.UpdateLayout();
    }

    /// <summary>The text of every TextBlock under <paramref name="root"/>, in visual tree order.</summary>
    public static string[] ReadTexts(DependencyObject root)
    {
        var texts = new List<string>();
        Collect(root, texts);
        return [.. texts];
    }

    private static void Collect(DependencyObject node, List<string> texts)
    {
        if (node is TextBlock block)
        {
            texts.Add(new TextRange(block.ContentStart, block.ContentEnd).Text);
            return;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            Collect(VisualTreeHelper.GetChild(node, i), texts);
    }

    // Keeps the using statements in the tests; the host owns nothing that needs releasing.
    public void Dispose()
    {
    }
}
