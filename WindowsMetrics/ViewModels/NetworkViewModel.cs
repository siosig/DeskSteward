using CommunityToolkit.Mvvm.ComponentModel;
using WindowsMetrics.Models;
using WindowsMetrics.Models.Display;

namespace WindowsMetrics.ViewModels;

/// <summary>通信量の合計・推移・上位プロセスを表示する状態。</summary>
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

    // Sparkline は同じ実体のまま中身が変わるので、描き直しはこの番号の通知で伝える。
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
