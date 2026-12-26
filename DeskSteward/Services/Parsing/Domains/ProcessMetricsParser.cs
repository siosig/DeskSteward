using DeskSteward.Models;
using DeskSteward.Models.Display;

namespace DeskSteward.Services.Parsing.Domains;

/// <summary>Finds the top processes by memory usage and CPU usage.</summary>
internal sealed class ProcessMetricsParser(CounterRateTable rates, ProcessNameCache processNames)
{
    public ProcessSnapshot[] TopByMemory { get; private set; } = [];

    public ProcessSnapshot[] TopByCpu { get; private set; } = [];

    public void Update(IReadOnlyList<FlatMetric> metrics)
    {
        if (metrics.HasMetric("windows_process_working_set_bytes"))
        {
            processNames.Update(metrics, "windows_process_working_set_bytes");
            TopByMemory = ParseTopByMemory(metrics);
        }
        if (metrics.HasMetric("windows_process_cpu_time_seconds_total"))
        {
            processNames.Update(metrics, "windows_process_cpu_time_seconds_total");
            TopByCpu = ParseTopByCpu(metrics);
        }
    }

    private static ProcessSnapshot[] ParseTopByMemory(IReadOnlyList<FlatMetric> metrics) =>
        metrics.Where(f => f.Name == "windows_process_working_set_bytes")
            .GroupBy(f => (
                f.Labels.GetValueOrDefault("process", ""),
                f.Labels.GetValueOrDefault("process_id", "0")))
            .Select(g => new ProcessSnapshot
            {
                Name         = g.Key.Item1,
                Pid          = long.TryParse(g.Key.Item2, out var p) ? p : 0,
                MemoryBytes  = g.Max(x => x.Value),
            })
            .OrderByDescending(p => p.MemoryBytes)
            .Take(5).ToArray();

    private ProcessSnapshot[] ParseTopByCpu(IReadOnlyList<FlatMetric> metrics)
    {
        var result = new List<ProcessSnapshot>();
        var groups = metrics.Where(f => f.Name == "windows_process_cpu_time_seconds_total" && f.IsCumulative)
                            .Where(f => f.Labels.GetValueOrDefault("process", "") is not ("Idle" or "_Total"))
                            .GroupBy(f => (
                                f.Labels.GetValueOrDefault("process", ""),
                                f.Labels.GetValueOrDefault("process_id", "0")));

        foreach (var g in groups)
        {
            double totalRate = 0;
            foreach (var p in g)
            {
                var mode = p.Labels.GetValueOrDefault("mode", "");
                var key = $"proc_cpu|{g.Key.Item1}|{g.Key.Item2}|{mode}";
                var rate = rates.Update(key, p);
                if (rate.HasValue) totalRate += rate.Value * 100;
            }
            result.Add(new ProcessSnapshot
            {
                Name       = g.Key.Item1,
                Pid        = long.TryParse(g.Key.Item2, out var pid) ? pid : 0,
                CpuPercent = Math.Clamp(totalRate, 0, 400),
            });
        }
        return result.OrderByDescending(p => p.CpuPercent).Take(5).ToArray();
    }
}
