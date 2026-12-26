using CommunityToolkit.Mvvm.ComponentModel;
using WindowsMetrics.Models.Display;
using WindowsMetrics.Models.Trends;

namespace WindowsMetrics.ViewModels;

public sealed partial class CpuViewModel(TrendSeriesBuffer usageTrend) : ObservableObject
{
    public TrendSeriesBuffer UsageTrend { get; } = usageTrend;

    [ObservableProperty]
    public partial int TrendRevision { get; private set; }

    [ObservableProperty]
    public partial double? TemperatureCelsius { get; private set; }

    [ObservableProperty]
    public partial double? C1Percent { get; private set; }

    [ObservableProperty]
    public partial double? C2Percent { get; private set; }

    [ObservableProperty]
    public partial double? C3Percent { get; private set; }

    [ObservableProperty]
    public partial double? DpcPercent { get; private set; }

    [ObservableProperty]
    public partial double? InterruptPercent { get; private set; }

    [ObservableProperty]
    public partial double? TotalUsagePercent { get; private set; }

    [ObservableProperty]
    public partial double? MinTempC { get; private set; }

    [ObservableProperty]
    public partial double? MaxTempC { get; private set; }

    [ObservableProperty]
    public partial double? AvgTempC { get; private set; }

    [ObservableProperty]
    public partial ProcessSnapshot[] TopProcesses { get; private set; } = [];

    public void Apply(MetricsSnapshot snapshot)
    {
        var cpu = snapshot.Cpu;
        TemperatureCelsius = cpu.TemperatureCelsius;
        C1Percent = cpu.C1Percent;
        C2Percent = cpu.C2Percent;
        C3Percent = cpu.C3Percent;
        DpcPercent = cpu.DpcPercent;
        InterruptPercent = cpu.InterruptPercent;
        TotalUsagePercent = cpu.TotalUsagePercent;
        MinTempC = cpu.MinTempC;
        MaxTempC = cpu.MaxTempC;
        AvgTempC = cpu.AvgTempC;
        TopProcesses = snapshot.TopCpuProcesses;
    }

    public void AdvanceTrend() => TrendRevision++;
}
