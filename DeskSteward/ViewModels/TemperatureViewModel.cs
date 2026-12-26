using CommunityToolkit.Mvvm.ComponentModel;
using DeskSteward.Models.Display;
using DeskSteward.Models.Trends;

namespace DeskSteward.ViewModels;

/// <summary>State for displaying the motherboard temperatures and their trends.</summary>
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
