using DeskSteward.Models;
using DeskSteward.Models.Display;
using DeskSteward.Services.Abstractions;
using DeskSteward.Services.Parsing;
using DeskSteward.Services.Parsing.Domains;

namespace DeskSteward.Services;

public sealed class MetricsParser
{
    /// <summary>
    /// Name prefixes this parser actually consumes. Scrapers pass this to
    /// <see cref="PrometheusTextParser.Parse"/> so unrelated series (e.g. the bulk of
    /// windows_exporter's process/gpu memory metrics we never read) are dropped before they
    /// ever become a <see cref="FlatMetric"/>.
    /// </summary>
    public static readonly IReadOnlyCollection<string> RequiredMetricPrefixes =
    [
        "windows_cpu_",
        "windows_memory_",
        "windows_process_working_set_bytes",
        "windows_process_cpu_time_seconds_total",
        "windows_logical_disk_",
        "windows_net_bytes_",
        "windows_gpu_engine_time_seconds_total",
        "windows_thermalzone_temperature_celsius",
        "lhm_memory_temperature_celsius",
        "lhm_storage_temperature_celsius",
        "lhm_cpu_temperature_celsius",
        "lhm_gpunvidia_temperature_celsius",
        "lhm_gpuamd_temperature_celsius",
        "lhm_gpuintel_temperature_celsius",
        "lhm_motherboard_temperature_celsius",
        "lhm_motherboard_fan_rpm",
    ];

    private readonly MemoryMetricsParser _memory = new();
    private readonly CpuMetricsParser _cpu;
    private readonly GpuMetricsParser _gpu;
    private readonly BoardTemperatureParser _board = new();
    private readonly DiskMetricsParser _disk;
    private readonly NetworkMetricsParser _network;
    private readonly ProcessMetricsParser _process;

    public MetricsParser(IDriveModelProvider driveModels)
    {
        var rates = new CounterRateTable();
        var processNames = new ProcessNameCache();
        _cpu = new CpuMetricsParser(rates);
        _gpu = new GpuMetricsParser(rates, processNames);
        _disk = new DiskMetricsParser(rates, driveModels.GetDriveModels());
        _network = new NetworkMetricsParser(rates);
        _process = new ProcessMetricsParser(rates, processNames);
    }

    public MetricsSnapshot Parse(IReadOnlyList<FlatMetric> flat)
    {
        // Update only the areas included in the batch; keep the previous values for the rest.
        // GPU process names are looked up in the table built up to the previous batch, so update process after gpu.
        _memory.Update(flat);
        _cpu.Update(flat);
        _gpu.Update(flat);
        _board.Update(flat);
        _disk.Update(flat);
        _network.Update(flat);
        _process.Update(flat);

        return new MetricsSnapshot
        {
            ReceivedAt = DateTimeOffset.Now,
            Memory = _memory.Current,
            Cpu = _cpu.Current,
            Gpu = _gpu.Current,
            Temperatures = _board.Current,
            Disks = _disk.Current,
            Network = _network.Current,
            TopMemoryProcesses = _process.TopByMemory,
            TopCpuProcesses = _process.TopByCpu,
            TopNetworkProcesses = [],
        };
    }
}
