using DeskSteward.Models;
using DeskSteward.Models.Display;
using DeskSteward.Services.Sensors;

namespace DeskSteward.Services.Parsing.Domains;

internal sealed class CpuMetricsParser(CounterRateTable rates)
{
    private const string CpuPrefix = "windows_cpu_";
    private const string ThermalZoneMetric = "windows_thermalzone_temperature_celsius";
    private const string PackageTemperatureMetric = "lhm_cpu_temperature_celsius";
    private const string CpuTimeMetric = "windows_cpu_time_seconds_total";
    private const string CStateMetric = "windows_cpu_cstate_seconds_total";

    // Usage and temperature come from different sources, so keep them separate so that one batch does not erase the other.
    private CpuInfo Usage { get; set; } = new();
    private double? _thermalZoneC;
    private double? _lhmCpuPackageC;
    private (double? Min, double? Max, double? Avg) _cpuCoreStats;

    // Once an LHM package temperature has been obtained, it takes precedence over the ACPI temperature.
    public CpuInfo Current => Usage with
    {
        TemperatureCelsius = _lhmCpuPackageC ?? _thermalZoneC,
        MinTempC = _cpuCoreStats.Min,
        MaxTempC = _cpuCoreStats.Max,
        AvgTempC = _cpuCoreStats.Avg,
    };

    public void Update(IReadOnlyList<FlatMetric> metrics)
    {
        if (metrics.HasPrefix(CpuPrefix))
            Usage = ParseUsage(metrics);
        if (metrics.HasMetric(ThermalZoneMetric))
            _thermalZoneC = metrics.PositiveGauge(ThermalZoneMetric);
        if (metrics.HasMetric(PackageTemperatureMetric))
        {
            _lhmCpuPackageC = HardwareSensorSelector.SelectCpuPackage(metrics);
            _cpuCoreStats = HardwareSensorSelector.SelectCpuCoreStats(metrics);
        }
    }

    private CpuInfo ParseUsage(IReadOnlyList<FlatMetric> metrics)
    {
        double? dpc    = ModeRate(metrics, CpuTimeMetric, "mode", "dpc");
        double? intr   = ModeRate(metrics, CpuTimeMetric, "mode", "interrupt");
        double? user   = ModeRate(metrics, CpuTimeMetric, "mode", "user");
        double? priv   = ModeRate(metrics, CpuTimeMetric, "mode", "privileged");
        double? idle   = ModeRate(metrics, CpuTimeMetric, "mode", "idle");
        double? c1     = ModeRate(metrics, CStateMetric, "state", "c1");
        double? c2     = ModeRate(metrics, CStateMetric, "state", "c2");
        double? c3     = ModeRate(metrics, CStateMetric, "state", "c3");

        return new CpuInfo
        {
            C1Percent = c1,
            C2Percent = c2,
            C3Percent = c3,
            DpcPercent = dpc,
            InterruptPercent = intr,
            UserPercent = user,
            SystemPercent = priv,
            IdlePercent = idle,
        };
    }

    private double? ModeRate(IReadOnlyList<FlatMetric> metrics, string metricName, string labelKey, string labelValue)
    {
        var points = metrics.Where(f => f.Name == metricName &&
                                        f.IsCumulative &&
                                        f.Labels.TryGetValue(labelKey, out var v) && v == labelValue).ToList();
        if (points.Count == 0) return null;

        double totalRate = 0;
        int validCount = 0;
        foreach (var p in points)
        {
            var coreId = p.Labels.GetValueOrDefault("core", "");
            var key = $"{metricName}|core={coreId}|{labelKey}={labelValue}";
            var rate = rates.Update(key, p);
            if (rate.HasValue) { totalRate += rate.Value * 100; validCount++; }
        }
        if (validCount == 0) return null;
        return Math.Clamp(totalRate / validCount, 0, 100);
    }
}
