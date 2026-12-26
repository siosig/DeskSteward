using WindowsMetrics.Models;
using WindowsMetrics.Models.Display;

namespace WindowsMetrics.Services.Parsing.Domains;

/// <summary>全 NIC の送受信レートを合算する。</summary>
internal sealed class NetworkMetricsParser(CounterRateTable rates)
{
    public NetworkInfo Current { get; private set; } = new();

    public void Update(IReadOnlyList<FlatMetric> metrics)
    {
        if (!metrics.HasLabel("nic")) return;

        var nics = metrics.Where(f => f.Labels.ContainsKey("nic"))
                          .Select(f => f.Labels["nic"]).Distinct().ToList();

        double totalSend = 0, totalRecv = 0;
        foreach (var nic in nics)
        {
            totalSend += rates.RateOrLast(metrics, "windows_net_bytes_sent_total", "nic", nic) ?? 0;
            totalRecv += rates.RateOrLast(metrics, "windows_net_bytes_received_total", "nic", nic) ?? 0;
        }

        Current = new NetworkInfo
        {
            InterfaceName         = nics.FirstOrDefault() ?? string.Empty,
            TotalSendBytesPerSec  = totalSend,
            TotalRecvBytesPerSec  = totalRecv,
        };
    }
}
