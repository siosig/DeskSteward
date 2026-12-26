using System.Management;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using DeskSteward.Services.Abstractions;

namespace DeskSteward.Infrastructure.Wmi;

/// <summary>Looks up the model name per drive letter from the WMI associations of disks, partitions, and logical drives.</summary>
public sealed partial class WmiDriveModelProvider(ILogger<WmiDriveModelProvider> logger) : IDriveModelProvider
{
    public IReadOnlyDictionary<string, string> GetDriveModels()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var diskModels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using var q1 = new ManagementObjectSearcher("SELECT DeviceID, Model FROM Win32_DiskDrive");
            foreach (ManagementObject d in q1.Get())
                diskModels[(string)d["DeviceID"]] = ((string)d["Model"]).Trim();

            var partToDisk = new Dictionary<string, string>();
            using var q2 = new ManagementObjectSearcher(
                "SELECT Antecedent, Dependent FROM Win32_DiskDriveToDiskPartition");
            foreach (ManagementObject r in q2.Get())
            {
                var diskId = ExtractDeviceId((string)r["Antecedent"]).Replace("\\\\", "\\");
                var partId = ExtractDeviceId((string)r["Dependent"]);
                if (!string.IsNullOrEmpty(diskId) && !string.IsNullOrEmpty(partId))
                    partToDisk[partId] = diskId;
            }

            using var q3 = new ManagementObjectSearcher(
                "SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition");
            foreach (ManagementObject r in q3.Get())
            {
                var partId = ExtractDeviceId((string)r["Antecedent"]);
                var logDev = ExtractDeviceId((string)r["Dependent"]);
                var letter = logDev.TrimEnd(':');
                if (!string.IsNullOrEmpty(letter) && partToDisk.TryGetValue(partId, out var diskId)
                    && diskModels.TryGetValue(diskId, out var model))
                    result[letter] = model;
            }
        }
        catch (Exception ex)
        {
            // The model name is used only to match temperatures, so startup continues even on failure.
            LogQueryFailed(logger, ex);
        }

        return result;
    }

    private static string ExtractDeviceId(string wmiPath)
    {
        var m = DeviceIdPattern().Match(wmiPath);
        return m.Success ? m.Groups[1].Value : string.Empty;
    }

    [GeneratedRegex(@"DeviceID=""([^""]+)""")]
    private static partial Regex DeviceIdPattern();

    [LoggerMessage(LogLevel.Warning, "Failed to read drive models from WMI")]
    private static partial void LogQueryFailed(ILogger logger, Exception exception);
}
