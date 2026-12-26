using DeskSteward.Models;
using DeskSteward.Models.Display;
using DeskSteward.Services.Sensors;

namespace DeskSteward.Services.Parsing.Domains;

internal sealed class GpuMetricsParser(CounterRateTable rates, ProcessNameCache processNames)
{
    private const string EngineTimeMetric = "windows_gpu_engine_time_seconds_total";

    private static readonly string[] TemperatureMetricNames =
    [
        "lhm_gpunvidia_temperature_celsius", "lhm_gpuamd_temperature_celsius", "lhm_gpuintel_temperature_celsius",
    ];

    // Usage and temperature come from different sources, so keep them separate so that one batch does not erase the other.
    private GpuInfo _usage = new();
    private double? _coreC;
    private (double? Min, double? Max, double? Avg) _stats;

    public GpuInfo Current => _usage with
    {
        TemperatureCelsius = _coreC,
        MinTempC = _stats.Min,
        MaxTempC = _stats.Max,
        AvgTempC = _stats.Avg,
    };

    public void Update(IReadOnlyList<FlatMetric> metrics)
    {
        if (metrics.HasMetric(EngineTimeMetric))
            _usage = ParseUsage(metrics);
        if (metrics.Any(f => TemperatureMetricNames.Contains(f.Name)))
        {
            _coreC = HardwareSensorSelector.SelectGpuCore(metrics);
            _stats = HardwareSensorSelector.SelectGpuStats(metrics);
        }
    }

    private GpuInfo ParseUsage(IReadOnlyList<FlatMetric> metrics)
    {
        // Even when IsCumulative is false, the value is actually a monotonically increasing counter, so convert it to a rate
        // before summing per engtype (seconds/second = usage ratio).
        var byEngine = new Dictionary<string, double>();
        var byPid    = new Dictionary<string, double>();
        int validRates = 0;
        foreach (var p in metrics.Where(f => f.Name == EngineTimeMetric))
        {
            var engtype = p.Labels.GetValueOrDefault("engtype", "");
            var pid     = p.Labels.GetValueOrDefault("process_id", "");
            var luid    = p.Labels.GetValueOrDefault("luid", "");
            var key     = $"gpu|{luid}|{engtype}|{pid}";
            var rate    = rates.Update(key, p);
            if (rate.HasValue)
            {
                validRates++;
                byEngine[engtype] = byEngine.GetValueOrDefault(engtype, 0) + rate.Value;
                byPid[pid]        = byPid.GetValueOrDefault(pid, 0) + rate.Value;
            }
        }

        if (validRates == 0) return new GpuInfo { OverallPercent = _usage.OverallPercent, Processes = _usage.Processes };
        double overall = Math.Clamp(byEngine.Values.Max() * 100.0, 0, 100);

        var processes = byPid
            .OrderByDescending(kv => kv.Value)
            .Take(5)
            .Select(kv =>
            {
                long pid = long.TryParse(kv.Key, out var p) ? p : 0;
                string name = processNames.NameOrDefault(pid, kv.Key);
                return new GpuProcessSnapshot
                {
                    Name         = name,
                    Pid          = pid,
                    UsagePercent = Math.Clamp(kv.Value * 100.0, 0, 400),
                };
            })
            .ToArray();

        return new GpuInfo { OverallPercent = overall, Processes = processes, IsUsageKnown = true };
    }
}
