using DeskSteward.Models;
using DeskSteward.Models.Display;

namespace DeskSteward.Services.Parsing.Domains;

internal sealed class MemoryMetricsParser
{
    private const string WindowsMemoryPrefix = "windows_memory_";
    private const string DimmTemperatureMetric = "lhm_memory_temperature_celsius";

    private readonly Dictionary<string, double> _dimmIdToTempC = [with(StringComparer.OrdinalIgnoreCase)];
    private double _memTotalBytes;

    public MemoryInfo Current { get; private set; } = new();

    public void Update(IReadOnlyList<FlatMetric> metrics)
    {
        bool hasDimm = metrics.HasMetric(DimmTemperatureMetric);
        bool hasWindowsMem = metrics.HasPrefix(WindowsMemoryPrefix);
        if (!hasDimm && !hasWindowsMem) return;

        if (hasDimm) UpdateDimmTemperatures(metrics);
        Current = Parse(metrics, hasWindowsMem);
    }

    private MemoryInfo Parse(IReadOnlyList<FlatMetric> metrics, bool hasWindowsMem)
    {
        double total = metrics.GaugeOrZero("windows_memory_physical_total_bytes");
        double available = metrics.GaugeOrZero("windows_memory_available_bytes");
        double commitLimit = metrics.GaugeOrZero("windows_memory_commit_limit_bytes");
        double committed = metrics.GaugeOrZero("windows_memory_committed_bytes");

        if (total > 0) _memTotalBytes = total;
        if (_memTotalBytes <= 0) _memTotalBytes = 1;

        // A DIMM-temperature-only batch has no usage amount, so carry over the previous value.
        double availableBytes = hasWindowsMem ? available : Current.AvailableBytes;
        double totalBytes = hasWindowsMem ? _memTotalBytes : (Current.TotalBytes > 0 ? Current.TotalBytes : _memTotalBytes);
        double pagefileTotal = hasWindowsMem ? commitLimit : Current.PagefileTotalBytes;
        double pagefileUsed = hasWindowsMem ? Math.Max(0, committed) : Current.PagefileUsedBytes;

        double? minT = null, maxT = null, avgT = null;
        int count = _dimmIdToTempC.Count;
        if (count > 0)
        {
            var values = _dimmIdToTempC.Values;
            minT = values.Min();
            maxT = values.Max();
            avgT = values.Average();
        }

        return new MemoryInfo
        {
            AvailableBytes = availableBytes,
            TotalBytes = totalBytes,
            PagefileTotalBytes = pagefileTotal,
            PagefileUsedBytes = pagefileUsed,
            MinTempC = minT,
            MaxTempC = maxT,
            AvgTempC = avgT,
            TempSampleCount = count,
        };
    }

    private void UpdateDimmTemperatures(IReadOnlyList<FlatMetric> metrics)
    {
        // Replace all entries when a batch with temperatures arrives, so that no stale values remain.
        _dimmIdToTempC.Clear();
        foreach (var f in metrics.Where(f => f.Name == DimmTemperatureMetric))
        {
            var key = f.Labels.GetValueOrDefault("hardwareId", "");
            if (string.IsNullOrEmpty(key))
                key = f.Labels.GetValueOrDefault("sensorName", "");
            if (string.IsNullOrEmpty(key)) continue;
            _dimmIdToTempC[key] = f.Value;
        }
    }
}
