using WindowsMetrics.Models;
using WindowsMetrics.Services;
using WindowsMetrics.Tests.Support;

namespace WindowsMetrics.Tests;

public class MetricsParserCharacterizationTests
{
    private const ulong Second = 1_000_000_000;

    private static FlatMetric Gauge(string name, double value, params (string Key, string Value)[] labels) =>
        new(name, labels.ToDictionary(l => l.Key, l => l.Value), value, Second, false);

    private static FlatMetric Counter(string name, double value, ulong second, params (string Key, string Value)[] labels) =>
        new(name, labels.ToDictionary(l => l.Key, l => l.Value), value, second * Second, true);

    private static FlatMetric Dimm(string hardwareId, double celsius) =>
        Gauge("lhm_memory_temperature_celsius", celsius, ("hardwareId", hardwareId));

    private static FlatMetric GpuEngine(double value, ulong second, string processId) =>
        Counter("windows_gpu_engine_time_seconds_total", value, second,
            ("process_id", processId), ("engtype", "3D"), ("luid", "0x1"));

    private static FlatMetric ProcessCpu(double value, ulong second, string process, string processId) =>
        Counter("windows_process_cpu_time_seconds_total", value, second,
            ("process", process), ("process_id", processId), ("mode", "user"));

    private static List<FlatMetric> WindowsExporterBatch(ulong second) =>
    [
        Gauge("windows_memory_physical_total_bytes", 16_000),
        Gauge("windows_memory_available_bytes", 4_000),
        Gauge("windows_memory_commit_limit_bytes", 20_000),
        Gauge("windows_memory_committed_bytes", 5_000),
        Gauge("windows_thermalzone_temperature_celsius", 27.5),
        Counter("windows_cpu_time_seconds_total", second * 0.5, second, ("mode", "idle"), ("core", "0")),
        GpuEngine(second * 0.5, second, "100"),
        Counter("windows_logical_disk_read_bytes_total", second * 1000, second, ("volume", "C:")),
        Counter("windows_net_bytes_sent_total", second * 300, second, ("nic", "eth0")),
        Gauge("windows_process_working_set_bytes", 700, ("process", "app"), ("process_id", "100")),
        ProcessCpu(second * 0.25, second, "app", "100"),
    ];

    private static List<FlatMetric> LhmBatch() =>
    [
        Dimm("dimm0", 40),
        Gauge("lhm_cpu_temperature_celsius", 55, ("sensorName", "CPU Package")),
        Gauge("lhm_gpunvidia_temperature_celsius", 45, ("sensorName", "GPU Core")),
        Gauge("lhm_motherboard_temperature_celsius", 35, ("sensorName", "System")),
    ];

    [Fact]
    public void Parse_AlternatingProviderBatches_KeepsBothProvidersValues()
    {
        var parser = new MetricsParser(new StubDriveModelProvider());
        parser.Parse(WindowsExporterBatch(1));
        parser.Parse(LhmBatch());
        var afterWindows = parser.Parse(WindowsExporterBatch(2));
        var afterLhm = parser.Parse(LhmBatch());

        foreach (var snapshot in new[] { afterWindows, afterLhm })
        {
            Assert.Equal(16_000, snapshot.Memory.TotalBytes);
            Assert.Equal(4_000, snapshot.Memory.AvailableBytes);
            Assert.Equal(40, snapshot.Memory.MaxTempC);
            Assert.Equal(50, snapshot.Cpu.IdlePercent);
            Assert.Equal(55, snapshot.Cpu.TemperatureCelsius);
            Assert.Equal(50, snapshot.Gpu.OverallPercent);
            Assert.Equal(45, snapshot.Gpu.TemperatureCelsius);
            Assert.Equal(35, snapshot.Temperatures.SysCelsius);
            Assert.Equal(1000, Assert.Single(snapshot.Disks).ReadBytesPerSec);
            Assert.Equal(300, snapshot.Network.TotalSendBytesPerSec);
            Assert.Equal(700, Assert.Single(snapshot.TopMemoryProcesses).MemoryBytes);
            Assert.Equal(25, Assert.Single(snapshot.TopCpuProcesses).CpuPercent);
        }
    }

    [Fact]
    public void Parse_LhmCpuTemperatureThenThermalZone_UsesLhmValue()
    {
        var parser = new MetricsParser(new StubDriveModelProvider());
        parser.Parse([Gauge("lhm_cpu_temperature_celsius", 55, ("sensorName", "CPU Package"))]);

        var snapshot = parser.Parse([Gauge("windows_thermalzone_temperature_celsius", 27.5)]);

        Assert.Equal(55, snapshot.Cpu.TemperatureCelsius);
    }

    [Fact]
    public void Parse_NoLhmCpuTemperature_UsesThermalZoneValue()
    {
        var parser = new MetricsParser(new StubDriveModelProvider());

        var snapshot = parser.Parse([Gauge("windows_thermalzone_temperature_celsius", 27.5)]);

        Assert.Equal(27.5, snapshot.Cpu.TemperatureCelsius);
    }

    [Fact]
    public void Parse_DimmTemperatureOnlyBatch_KeepsUsageAndReplacesTemperature()
    {
        var parser = new MetricsParser(new StubDriveModelProvider());
        var first = parser.Parse([.. WindowsExporterBatch(1), Dimm("dimm0", 40)]);

        var snapshot = parser.Parse([Dimm("dimm0", 48)]);

        Assert.Equal(first.Memory.TotalBytes, snapshot.Memory.TotalBytes);
        Assert.Equal(first.Memory.AvailableBytes, snapshot.Memory.AvailableBytes);
        Assert.Equal(20_000, snapshot.Memory.PagefileTotalBytes);
        Assert.Equal(5_000, snapshot.Memory.PagefileUsedBytes);
        Assert.Equal(48, snapshot.Memory.MinTempC);
        Assert.Equal(48, snapshot.Memory.MaxTempC);
        Assert.Equal(48, snapshot.Memory.AvgTempC);
    }

    [Fact]
    public void Parse_DimmMissingFromLaterBatch_ExcludesItFromStats()
    {
        var parser = new MetricsParser(new StubDriveModelProvider());
        var first = parser.Parse([Dimm("dimm0", 40), Dimm("dimm1", 60)]);

        var snapshot = parser.Parse([Dimm("dimm0", 42)]);

        Assert.Equal(2, first.Memory.TempSampleCount);
        Assert.Equal(50, first.Memory.AvgTempC);
        Assert.Equal(1, snapshot.Memory.TempSampleCount);
        Assert.Equal(42, snapshot.Memory.MinTempC);
        Assert.Equal(42, snapshot.Memory.MaxTempC);
        Assert.Equal(42, snapshot.Memory.AvgTempC);
    }

    [Fact]
    public void Parse_PhysicalTotalNeverReceived_UsesOneAsTotal()
    {
        var parser = new MetricsParser(new StubDriveModelProvider());

        var snapshot = parser.Parse([Gauge("windows_memory_available_bytes", 4_000)]);

        Assert.Equal(1, snapshot.Memory.TotalBytes);
    }

    [Fact]
    public void Parse_GpuProcessName_ComesOnlyFromEarlierBatches()
    {
        var parser = new MetricsParser(new StubDriveModelProvider());
        var workingSet = Gauge("windows_process_working_set_bytes", 700, ("process", "app"), ("process_id", "100"));
        parser.Parse([GpuEngine(0, 1, "100")]);

        var sameBatch = parser.Parse([GpuEngine(0.5, 2, "100"), workingSet]);
        var nextBatch = parser.Parse([GpuEngine(1.0, 3, "100")]);

        Assert.Equal("100", Assert.Single(sameBatch.Gpu.Processes).Name);
        var process = Assert.Single(nextBatch.Gpu.Processes);
        Assert.Equal("app", process.Name);
        Assert.Equal(100, process.Pid);
        Assert.Equal(50, process.UsagePercent);
    }

    [Fact]
    public void Parse_GpuRateUnavailable_KeepsUsageAndProcessesAsUnknown()
    {
        var parser = new MetricsParser(new StubDriveModelProvider());
        parser.Parse([GpuEngine(10, 1, "100")]);
        var valid = parser.Parse([GpuEngine(10.5, 2, "100")]);

        var snapshot = parser.Parse([GpuEngine(0, 3, "100")]);

        Assert.True(valid.Gpu.IsUsageKnown);
        Assert.False(snapshot.Gpu.IsUsageKnown);
        Assert.Equal(50, snapshot.Gpu.OverallPercent);
        Assert.Same(valid.Gpu.Processes, snapshot.Gpu.Processes);
    }

    [Fact]
    public void Parse_DiskCounterReset_UsesLastValidRate()
    {
        static List<FlatMetric> Batch(double value, ulong second) =>
        [
            Counter("windows_logical_disk_read_bytes_total", value * 1, second, ("volume", "C:")),
            Counter("windows_logical_disk_write_bytes_total", value * 2, second, ("volume", "C:")),
            Counter("windows_logical_disk_reads_total", value * 3, second, ("volume", "C:")),
            Counter("windows_logical_disk_writes_total", value * 4, second, ("volume", "C:")),
        ];
        var parser = new MetricsParser(new StubDriveModelProvider());
        parser.Parse(Batch(1000, 1));
        parser.Parse(Batch(1500, 2));

        var disk = Assert.Single(parser.Parse(Batch(10, 3)).Disks);

        Assert.Equal(500, disk.ReadBytesPerSec);
        Assert.Equal(1000, disk.WriteBytesPerSec);
        Assert.Equal(1500, disk.IopsRead);
        Assert.Equal(2000, disk.IopsWrite);
    }

    [Fact]
    public void Parse_NetworkCounterReset_UsesLastValidRate()
    {
        static List<FlatMetric> Batch(double value, ulong second) =>
        [
            Counter("windows_net_bytes_sent_total", value, second, ("nic", "eth0")),
            Counter("windows_net_bytes_received_total", value * 2, second, ("nic", "eth0")),
        ];
        var parser = new MetricsParser(new StubDriveModelProvider());
        parser.Parse(Batch(1000, 1));
        parser.Parse(Batch(1500, 2));

        var network = parser.Parse(Batch(10, 3)).Network;

        Assert.Equal(500, network.TotalSendBytesPerSec);
        Assert.Equal(1000, network.TotalRecvBytesPerSec);
    }

    [Fact]
    public void Parse_CpuProcesses_ExcludesIdleAndTotalAndKeepsTopFiveCappedAt400()
    {
        static List<FlatMetric> Batch(ulong second)
        {
            var elapsed = second - 1;
            return
            [
                ProcessCpu(elapsed * 9.0, second, "Idle", "0"),
                ProcessCpu(elapsed * 9.0, second, "_Total", "1"),
                ProcessCpu(elapsed * 10.0, second, "huge", "2"),
                ProcessCpu(elapsed * 0.5, second, "a", "3"),
                ProcessCpu(elapsed * 0.25, second, "b", "4"),
                ProcessCpu(elapsed * 0.125, second, "c", "5"),
                ProcessCpu(elapsed * 0.0625, second, "d", "6"),
                ProcessCpu(elapsed * 0.03125, second, "e", "7"),
            ];
        }
        var parser = new MetricsParser(new StubDriveModelProvider());
        parser.Parse(Batch(1));

        var processes = parser.Parse(Batch(2)).TopCpuProcesses;

        Assert.Equal(["huge", "a", "b", "c", "d"], processes.Select(p => p.Name));
        Assert.Equal([400.0, 50, 25, 12.5, 6.25], processes.Select(p => p.CpuPercent!.Value));
    }

    [Fact]
    public void Parse_MixedVolumes_ReturnsOnlyDriveLettersInOrder()
    {
        var parser = new MetricsParser(new StubDriveModelProvider());
        string[] volumes = ["D:", "HarddiskVolume1", "C:", "_Total", "1:", @"C:\mount"];

        var snapshot = parser.Parse(
            [.. volumes.Select(v => Gauge("windows_logical_disk_size_bytes", 1000, ("volume", v)))]);

        Assert.Equal(["C:", "D:"], snapshot.Disks.Select(d => d.DriveLetter));
    }

    [Fact]
    public void Parse_EmptyBatch_CarriesOverAllValues()
    {
        var parser = new MetricsParser(new StubDriveModelProvider());
        parser.Parse(WindowsExporterBatch(1));
        parser.Parse(LhmBatch());
        var previous = parser.Parse(WindowsExporterBatch(2));

        var snapshot = parser.Parse([]);

        Assert.Same(previous.Memory, snapshot.Memory);
        Assert.Equal(previous.Cpu, snapshot.Cpu);
        Assert.Equal(previous.Gpu, snapshot.Gpu);
        Assert.Same(previous.Temperatures, snapshot.Temperatures);
        Assert.Same(previous.Disks, snapshot.Disks);
        Assert.Same(previous.Network, snapshot.Network);
        Assert.Same(previous.TopMemoryProcesses, snapshot.TopMemoryProcesses);
        Assert.Same(previous.TopCpuProcesses, snapshot.TopCpuProcesses);
    }

    [Theory]
    [InlineData("HS-SSD-FUTURE 1024G", "HS-SSD-FUTURE 1024G", 41)]
    [InlineData("HS-SSD-FUTURE 1024G", "HIKVISION HS-SSD-FUTURE 1024G", 41)]
    [InlineData("HS-SSD-FUTURE 1024G", "Other Drive", 0)]
    public void Parse_DiskTemperature_MatchesExactThenPartialModelName(
        string driveModel, string sensorHardwareName, double expected)
    {
        var models = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["C"] = driveModel };
        var parser = new MetricsParser(new StubDriveModelProvider(models));
        parser.Parse([Gauge("lhm_storage_temperature_celsius", 41,
            ("sensorName", "Composite Temperature"), ("hardwareName", sensorHardwareName))]);

        var snapshot = parser.Parse(WindowsExporterBatch(1));

        Assert.Equal(expected, Assert.Single(snapshot.Disks).TemperatureCelsius);
    }
}
