using WindowsMetrics.Models.Display;
using WindowsMetrics.Models.Trends;

namespace WindowsMetrics.ViewModels;

/// <summary>セクションの ViewModel を束ね、取得結果を適用する順序を決める。</summary>
public sealed class MainViewModel
{
    private readonly MetricTrends _trends = new();

    public MainViewModel(SettingsViewModel settings, CalendarViewModel calendar, DesktopViewModel desktop)
    {
        Settings = settings;
        Calendar = calendar;
        Desktop = desktop;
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
    public SettingsViewModel Settings { get; }
    public CalendarViewModel Calendar { get; }
    public DesktopViewModel Desktop { get; }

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
