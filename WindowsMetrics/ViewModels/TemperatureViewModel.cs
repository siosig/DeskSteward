using CommunityToolkit.Mvvm.ComponentModel;
using WindowsMetrics.Models.Display;
using WindowsMetrics.Models.Trends;

namespace WindowsMetrics.ViewModels;

/// <summary>マザーボードの温度とその推移を表示する状態。</summary>
public sealed partial class TemperatureViewModel(MetricTrends trends) : ObservableObject
{
    [ObservableProperty]
    public partial HardwareTemperatures Readings { get; private set; } = new();

    public MetricTrends Trends { get; } = trends;

    [ObservableProperty]
    public partial int TrendRevision { get; private set; }

    public void Apply(MetricsSnapshot snapshot) => Readings = snapshot.Temperatures;

    public void AdvanceTrend() => TrendRevision++;
}
