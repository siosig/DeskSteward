using WindowsMetrics.Models;
using WindowsMetrics.Models.Display;

namespace WindowsMetrics.Services.Parsing.Domains;

/// <summary>論理ディスクの指標と、ストレージの温度をドライブごとにまとめる。</summary>
internal sealed class DiskMetricsParser(CounterRateTable rates, IReadOnlyDictionary<string, string> driveToModel)
{
    private readonly Dictionary<string, double> _modelToTemp = [with(StringComparer.OrdinalIgnoreCase)];

    public DiskInfo[] Current { get; private set; } = [];

    public void Update(IReadOnlyList<FlatMetric> metrics)
    {
        // 同じバッチの温度を反映するため、温度の更新をディスクの解析より先に行う。
        if (metrics.HasMetric("lhm_storage_temperature_celsius"))
            UpdateTemperatures(metrics);
        if (metrics.HasLabel("volume"))
            Current = ParseDisks(metrics);
    }

    private void UpdateTemperatures(IReadOnlyList<FlatMetric> metrics)
    {
        foreach (var f in metrics.Where(f => f.Name == "lhm_storage_temperature_celsius"))
        {
            var sensor = f.Labels.GetValueOrDefault("sensorName", "");
            if (sensor != "Composite Temperature" && sensor != "Temperature") continue;
            var hw = f.Labels.GetValueOrDefault("hardwareName", "").Trim();
            if (!string.IsNullOrEmpty(hw))
                _modelToTemp[hw] = f.Value;
        }
    }

    private DiskInfo[] ParseDisks(IReadOnlyList<FlatMetric> metrics)
    {
        var volumes = metrics
            .Where(f => f.Labels.ContainsKey("volume"))
            .Select(f => f.Labels["volume"])
            .Where(v => v.Length == 2 && char.IsLetter(v[0]) && v[1] == ':')
            .Distinct()
            .OrderBy(v => v)
            .ToList();

        return volumes.Select(vol => new DiskInfo
        {
            DriveLetter      = vol,
            TemperatureCelsius = LookupTemperature(vol),
            ReadBytesPerSec  = rates.RateOrLast(metrics, "windows_logical_disk_read_bytes_total", "volume", vol),
            WriteBytesPerSec = rates.RateOrLast(metrics, "windows_logical_disk_write_bytes_total", "volume", vol),
            IopsRead         = rates.RateOrLast(metrics, "windows_logical_disk_reads_total", "volume", vol),
            IopsWrite        = rates.RateOrLast(metrics, "windows_logical_disk_writes_total", "volume", vol),
            UsagePercent     = ComputeUsagePercent(metrics, vol),
        }).ToArray();
    }

    private double LookupTemperature(string volume)
    {
        var letter = volume.TrimEnd(':');
        if (!driveToModel.TryGetValue(letter, out var model)) return 0;

        if (_modelToTemp.TryGetValue(model, out var temp)) return temp;

        // LHM はモデル名の前にブランド名を付けることがある（例 "HIKVISION HS-SSD-FUTURE 1024G"）。
        foreach (var kv in _modelToTemp)
        {
            if (kv.Key.Contains(model, StringComparison.OrdinalIgnoreCase) ||
                model.Contains(kv.Key, StringComparison.OrdinalIgnoreCase))
                return kv.Value;
        }

        return 0;
    }

    private static double? ComputeUsagePercent(IReadOnlyList<FlatMetric> metrics, string volume)
    {
        var sizeBytes = metrics.PositiveGauge("windows_logical_disk_size_bytes", "volume", volume);
        var freeBytes = metrics.PositiveGauge("windows_logical_disk_free_bytes", "volume", volume);

        if (sizeBytes > 0 && freeBytes.HasValue)
            return Math.Clamp((sizeBytes.Value - freeBytes.Value) / sizeBytes.Value * 100, 0, 100);

        return null;
    }
}
