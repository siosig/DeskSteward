using CommunityToolkit.Mvvm.ComponentModel;
using WindowsMetrics.Models.Display;

namespace WindowsMetrics.ViewModels;

/// <summary>ドライブごとの状態を表示する。</summary>
public sealed partial class DiskViewModel : ObservableObject
{
    [ObservableProperty]
    public partial DiskInfo[] Disks { get; private set; } = [];

    public void Apply(MetricsSnapshot snapshot) => Disks = snapshot.Disks;
}
