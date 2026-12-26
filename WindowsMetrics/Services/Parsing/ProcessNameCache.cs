using WindowsMetrics.Models;

namespace WindowsMetrics.Services.Parsing;

/// <summary>プロセス ID と名前の対応を、プロセス系の指標から蓄える。</summary>
internal sealed class ProcessNameCache
{
    private readonly Dictionary<long, string> _pidToName = [];

    public void Update(IReadOnlyList<FlatMetric> metrics, string metricName)
    {
        foreach (var f in metrics.Where(f => f.Name == metricName))
        {
            if (f.Labels.TryGetValue("process", out var name) &&
                f.Labels.TryGetValue("process_id", out var pidStr) &&
                long.TryParse(pidStr, out var pid))
            {
                _pidToName[pid] = name;
            }
        }
    }

    public string NameOrDefault(long pid, string fallback) => _pidToName.GetValueOrDefault(pid, fallback);
}
