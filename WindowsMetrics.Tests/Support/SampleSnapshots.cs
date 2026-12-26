using WindowsMetrics.Models;
using WindowsMetrics.Models.Display;

namespace WindowsMetrics.Tests.Support;

public static class SampleSnapshots
{
    private const double KiB = 1024;
    private const double MiB = 1024 * KiB;
    private const double GiB = 1024 * MiB;

    public static MetricsSnapshot Initial() => new();

    public static MetricsSnapshot Full() => new()
    {
        Memory = Memory(minTemp: 38, maxTemp: 82, avgTemp: 45),
        TopMemoryProcesses =
        [
            new ProcessSnapshot { Name = "chrome", Pid = 1234, MemoryBytes = 1.5 * GiB },
            new ProcessSnapshot { Name = "code", Pid = 42, MemoryBytes = 512 * MiB },
        ],
        Cpu = new CpuInfo
        {
            TemperatureCelsius = 55.5,
            C1Percent = 10,
            C2Percent = 20,
            C3Percent = 30,
            DpcPercent = 1,
            InterruptPercent = 2,
            IdlePercent = 87.5,
            MinTempC = 50,
            MaxTempC = 60,
            AvgTempC = 55,
        },
        TopCpuProcesses = [new ProcessSnapshot { Name = "chrome", Pid = 1234, CpuPercent = 12.34 }],
        Gpu = new GpuInfo
        {
            OverallPercent = 33.25,
            TemperatureCelsius = 48,
            IsUsageKnown = true,
            MinTempC = 47,
            MaxTempC = 85,
            AvgTempC = 66,
            Processes = [new GpuProcessSnapshot { Name = "game", Pid = 99, UsagePercent = 30.5 }],
        },
        TopNetworkProcesses =
        [
            new NetworkProcessSnapshot { Name = "chrome", Pid = 1234, SendBytesPerSec = 2 * KiB, RecvBytesPerSec = 5 * MiB },
        ],
        Temperatures = new HardwareTemperatures
        {
            SysCelsius = 35,
            BoardCpuCelsius = 41,
            MosCelsius = 52,
            PchCelsius = 44,
            SockCelsius = 39,
            PcieCelsius = 36,
            M2Celsius = 81,
            FanRpm = 1200,
        },
        Disks =
        [
            new DiskInfo
            {
                DriveLetter = "C:",
                TemperatureCelsius = 38,
                IopsRead = 12.5,
                UsagePercent = 7,
                ReadBytesPerSec = MiB,
                WriteBytesPerSec = 2 * KiB,
            },
        ],
        Network = new NetworkInfo { InterfaceName = "Ethernet", TotalRecvBytesPerSec = 3 * MiB, TotalSendBytesPerSec = KiB },
    };

    /// <summary>Temperatures and usage rates are unavailable; everything else has a value.</summary>
    public static MetricsSnapshot WithoutTemperaturesAndUsage() => new()
    {
        Memory = Memory(minTemp: null, maxTemp: null, avgTemp: null),
        TopMemoryProcesses = [new ProcessSnapshot { Name = "idle", Pid = 7 }],
        TopCpuProcesses = [new ProcessSnapshot { Name = "idle", Pid = 7 }],
        Disks = [new DiskInfo { DriveLetter = "D:" }],
        Network = new NetworkInfo { InterfaceName = "Ethernet" },
    };

    public static MetricsSnapshot Network(double recv, double send) =>
        new() { Network = new NetworkInfo { TotalRecvBytesPerSec = recv, TotalSendBytesPerSec = send } };

    private static MemoryInfo Memory(double? minTemp, double? maxTemp, double? avgTemp) => new()
    {
        TotalBytes = 32 * GiB,
        AvailableBytes = 8 * GiB,
        PagefileTotalBytes = 8 * GiB,
        PagefileUsedBytes = 2 * GiB,
        MinTempC = minTemp,
        MaxTempC = maxTemp,
        AvgTempC = avgTemp,
    };
}
