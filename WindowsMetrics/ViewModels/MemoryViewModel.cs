using CommunityToolkit.Mvvm.ComponentModel;
using WindowsMetrics.Models.Display;
using WindowsMetrics.Models.Trends;

namespace WindowsMetrics.ViewModels;

public sealed partial class MemoryViewModel(TrendSeriesBuffer usageTrend) : ObservableObject
{
    public TrendSeriesBuffer UsageTrend { get; } = usageTrend;

    [ObservableProperty]
    public partial int TrendRevision { get; private set; }

    [ObservableProperty]
    public partial double UsedBytes { get; private set; }

    [ObservableProperty]
    public partial double TotalBytes { get; private set; }

    [ObservableProperty]
    public partial double UsagePercent { get; private set; }

    [ObservableProperty]
    public partial double PagefileUsedBytes { get; private set; }

    [ObservableProperty]
    public partial double PagefileTotalBytes { get; private set; }

    [ObservableProperty]
    public partial double PagefilePercent { get; private set; }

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
        var memory = snapshot.Memory;
        UsedBytes = memory.UsedBytes;
        TotalBytes = memory.TotalBytes;
        UsagePercent = memory.UsagePercent;
        PagefileTotalBytes = memory.PagefileTotalBytes;
        PagefileUsedBytes = memory.PagefileUsedBytes;
        PagefilePercent = memory.PagefilePercent;
        MinTempC = memory.MinTempC;
        MaxTempC = memory.MaxTempC;
        AvgTempC = memory.AvgTempC;
        TopProcesses = snapshot.TopMemoryProcesses;
    }

    public void AdvanceTrend() => TrendRevision++;
}
