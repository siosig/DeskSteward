using CommunityToolkit.Mvvm.Input;
using DeskSteward.Models.Display;
using DeskSteward.Models.Trends;
using DeskSteward.Services.Abstractions;

namespace DeskSteward.ViewModels;

/// <summary>Aggregates the section ViewModels and determines the order in which collected results are applied.</summary>
public sealed partial class MainViewModel
{
    private readonly MetricTrends _trends = new();
    private readonly ISettingsWindowOpener _settingsWindow;

    public MainViewModel(CalendarViewModel calendar, DesktopViewModel desktop, ISettingsWindowOpener settingsWindow,
        WeatherViewModel weather)
    {
        _settingsWindow = settingsWindow;
        Calendar = calendar;
        Desktop = desktop;
        Weather = weather;
        Memory = new(_trends.MemoryUsage);
        Cpu = new(_trends.CpuUsage);
        Gpu = new(_trends.GpuUsage);
        Temperature = new(_trends);
    }

    public ConnectionViewModel Connection { get; } = new();
    public MemoryViewModel Memory { get; }
    public CpuViewModel Cpu { get; }
    public GpuViewModel Gpu { get; }
    public TemperatureViewModel Temperature { get; }
    public DiskViewModel Disk { get; } = new();
    public NetworkViewModel Network { get; } = new();
    public CalendarViewModel Calendar { get; }
    public DesktopViewModel Desktop { get; }
    public WeatherViewModel Weather { get; }

    [RelayCommand]
    private void OpenSettings() => _settingsWindow.Open();

    public void Apply(MetricsSnapshot snapshot)
    {
        Connection.Apply(snapshot.ProviderStates);
        Memory.Apply(snapshot);
        Cpu.Apply(snapshot);
        Gpu.Apply(snapshot);
        Temperature.Apply(snapshot);
        Disk.Apply(snapshot);
        Network.Apply(snapshot);

        var advanced = _trends.Record(snapshot);
        if (advanced.HasFlag(TrendGroups.Usage))
        {
            Memory.AdvanceTrend();
            Cpu.AdvanceTrend();
            Gpu.AdvanceTrend();
        }

        if (advanced.HasFlag(TrendGroups.BoardTemperature))
            Temperature.AdvanceTrend();
    }
}
