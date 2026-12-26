using CommunityToolkit.Mvvm.ComponentModel;
using WindowsMetrics.Models.Display;
using WindowsMetrics.Models.Trends;

namespace WindowsMetrics.ViewModels;

public sealed partial class GpuViewModel(TrendSeriesBuffer usageTrend) : ObservableObject
{
    public TrendSeriesBuffer UsageTrend { get; } = usageTrend;

    [ObservableProperty]
    public partial int TrendRevision { get; private set; }

    [ObservableProperty]
    public partial double OverallPercent { get; private set; }

    [ObservableProperty]
    public partial double? TemperatureCelsius { get; private set; }

    [ObservableProperty]
    public partial double? MinTempC { get; private set; }

    [ObservableProperty]
    public partial double? MaxTempC { get; private set; }

    [ObservableProperty]
    public partial double? AvgTempC { get; private set; }

    [ObservableProperty]
    public partial GpuProcessSnapshot[] TopProcesses { get; private set; } = [];

    public void Apply(MetricsSnapshot snapshot)
    {
        var gpu = snapshot.Gpu;
        OverallPercent = gpu.OverallPercent;
        TemperatureCelsius = gpu.TemperatureCelsius;
        MinTempC = gpu.MinTempC;
        MaxTempC = gpu.MaxTempC;
        AvgTempC = gpu.AvgTempC;
        TopProcesses = gpu.Processes;
    }

    public void AdvanceTrend() => TrendRevision++;
}
