using CommunityToolkit.Mvvm.ComponentModel;
using DeskSteward.Models.Display;

namespace DeskSteward.ViewModels;

/// <summary>Displays the state of each drive.</summary>
public sealed partial class DiskViewModel : ObservableObject
{
    [ObservableProperty]
    public partial DiskInfo[] Disks { get; private set; } = [];

    public void Apply(MetricsSnapshot snapshot) => Disks = snapshot.Disks;
}
