using CommunityToolkit.Mvvm.ComponentModel;
using DeskSteward.Models;
using DeskSteward.Models.Display;

namespace DeskSteward.ViewModels;

/// <summary>State for displaying total network traffic, its trend, and the top processes.</summary>
public sealed partial class NetworkViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string InterfaceName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial double SendBytesPerSec { get; private set; }

    [ObservableProperty]
    public partial double RecvBytesPerSec { get; private set; }

    [ObservableProperty]
    public partial NetworkProcessSnapshot[] TopProcesses { get; private set; } = [];

    public BiDirSparklineBuffer Sparkline { get; } = new(30);

    // Sparkline stays the same instance while its contents change, so redraws are signaled by notifying this number.
    [ObservableProperty]
    public partial int SparklineRevision { get; private set; }

    public void Apply(MetricsSnapshot snapshot)
    {
        InterfaceName = snapshot.Network.InterfaceName;
        SendBytesPerSec = snapshot.Network.TotalSendBytesPerSec;
        RecvBytesPerSec = snapshot.Network.TotalRecvBytesPerSec;
        TopProcesses = snapshot.TopNetworkProcesses;
        Sparkline.Push(snapshot.Network.TotalRecvBytesPerSec, snapshot.Network.TotalSendBytesPerSec);
        SparklineRevision++;
    }
}
