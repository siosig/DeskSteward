using CommunityToolkit.Mvvm.ComponentModel;
using WindowsMetrics.Models;

namespace WindowsMetrics.ViewModels;

/// <summary>全取得先の接続状態をまとめて表示する。</summary>
public sealed partial class ConnectionViewModel : ObservableObject
{
    [ObservableProperty]
    public partial ConnectionState State { get; private set; } = ConnectionState.AllOffline;

    [ObservableProperty]
    public partial string Tooltip { get; private set; } = string.Empty;

    public void Apply(IReadOnlyDictionary<MetricsProvider, ProviderHealth> states)
    {
        if (states.Count == 0)
        {
            State = ConnectionState.AllOffline;
            Tooltip = string.Empty;
            return;
        }

        var onlineCount = states.Values.Count(h => h.IsOnline);
        State = onlineCount == states.Count
            ? ConnectionState.AllOnline
            : onlineCount == 0
                ? ConnectionState.AllOffline
                : ConnectionState.Degraded;

        Tooltip = string.Join(Environment.NewLine,
            states.OrderBy(kv => kv.Key).Select(kv => FormatProviderLine(kv.Key, kv.Value)));
    }

    private static string FormatProviderLine(MetricsProvider provider, ProviderHealth health)
    {
        var name = ProviderDisplayName(provider);
        if (health.IsOnline)
            return $"{name}: online (last update {health.LastSuccess:HH:mm:ss})";
        if (health.OfflineSince is null)
            return $"{name}: connecting...";

        var reason = string.IsNullOrEmpty(health.LastError) ? string.Empty : $" ({health.LastError})";
        return $"{name}: offline since {health.OfflineSince:HH:mm:ss}{reason}";
    }

    private static string ProviderDisplayName(MetricsProvider provider) => provider switch
    {
        MetricsProvider.WindowsExporter => "windows_exporter",
        MetricsProvider.LibreHardwareMonitor => "LibreHardwareMonitor",
        _ => provider.ToString(),
    };
}
