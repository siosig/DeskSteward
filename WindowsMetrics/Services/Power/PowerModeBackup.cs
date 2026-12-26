using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using WindowsMetrics.Models.Power;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Services.Power;

/// <summary>
/// Backup for restoring the power mode after an abnormal termination.
/// It is saved to %LOCALAPPDATA%\WindowsMetrics\state\power-mode-backup.json, and the JSON fields are
/// schemaVersion / previousMode / savedAtUnixMs / processId. The format is kept so that existing files can be read.
/// </summary>
/// <remarks>
/// Callers only need to handle previousMode, so the public API is <see cref="Save"/>(PowerMode) /
/// <see cref="TryLoad"/>(out PowerMode), and schemaVersion, savedAtUnixMs and processId are
/// confined to the internal DTO (<see cref="BackupRecord"/>).
/// </remarks>
public sealed class PowerModeBackup(string stateDirectory, TimeProvider timeProvider)
{
    private const string BackupFileName = "power-mode-backup.json";
    private const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
    };

    /// <summary>For production: uses %LOCALAPPDATA%\WindowsMetrics\state.</summary>
    public static PowerModeBackup CreateDefault(TimeProvider timeProvider) => new(DefaultStateDirectory(), timeProvider);

    /// <summary>Directory where the backup file is placed.</summary>
    public string StateDirectory { get; } = stateDirectory;

    /// <summary>Absolute path of the backup file (public for tests).</summary>
    public string FilePath { get; } = Path.Combine(stateDirectory, BackupFileName);

    /// <summary>
    /// Saves the current power mode as a backup (atomic write: write to .tmp, then
    /// replace with File.Move. The policy is to write to a temporary file and then replace).
    /// savedAtUnixMs and processId are assigned automatically from the values at the time of the call. Returns false without throwing on failure.
    /// </summary>
    public bool Save(PowerMode previousMode)
    {
        var record = new BackupRecord
        {
            SchemaVersion = CurrentSchemaVersion,
            PreviousMode = ToStableString(previousMode),
            SavedAtUnixMs = timeProvider.GetUtcNow().ToUnixTimeMilliseconds(),
            ProcessId = (uint)Environment.ProcessId,
        };

        string content;
        try
        {
            content = JsonSerializer.Serialize(record, JsonOptions) + "\n";
        }
        catch (Exception ex)
        {
            FeatureLog.Power.Warning(ex, "PowerModeBackup save: serialize failed");
            return false;
        }

        return WriteAtomic(content);
    }

    /// <summary>
    /// Reads the existing file. Returns false if it does not exist, is corrupt, has a schemaVersion mismatch, or has an invalid previousMode.
    /// An invalid file is deleted internally and is not evaluated again.
    /// </summary>
    public bool TryLoad(out PowerMode previousMode)
    {
        previousMode = PowerMode.Balanced;

        if (!File.Exists(FilePath))
        {
            return false;
        }

        string text;
        try
        {
            text = File.ReadAllText(FilePath, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            FeatureLog.Power.Warning(ex, "PowerModeBackup tryLoad: failed to open file");
            return false;
        }

        BackupRecord? record;
        try
        {
            record = JsonSerializer.Deserialize<BackupRecord>(text, JsonOptions);
        }
        catch (JsonException ex)
        {
            FeatureLog.Power.Warning(ex, "PowerModeBackup tryLoad: parse error");
            DeleteFileCore();
            return false;
        }

        if (record is null)
        {
            FeatureLog.Power.Warning("PowerModeBackup tryLoad: parse error: null document");
            DeleteFileCore();
            return false;
        }

        if (record.SchemaVersion != CurrentSchemaVersion)
        {
            FeatureLog.Power.Warning("PowerModeBackup tryLoad: unsupported schemaVersion={SchemaVersion}", record.SchemaVersion);
            DeleteFileCore();
            return false;
        }

        if (!TryParseStableString(record.PreviousMode, out PowerMode parsedMode))
        {
            FeatureLog.Power.Warning("PowerModeBackup tryLoad: invalid previousMode={PreviousMode}", record.PreviousMode);
            DeleteFileCore();
            return false;
        }

        previousMode = parsedMode;
        return true;
    }

    /// <summary>Deletes the backup file (cleanup on normal termination). Not an error if it does not exist.</summary>
    public void Delete() => DeleteFileCore();

    private static string DefaultStateDirectory() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WindowsMetrics",
        "state");

    private bool WriteAtomic(string content)
    {
        try
        {
            Directory.CreateDirectory(StateDirectory);
            string tempPath = FilePath + ".tmp";
            // UTF-8 without BOM (policy of writing to a temporary file and then replacing)
            File.WriteAllText(tempPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tempPath, FilePath, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            FeatureLog.Power.Warning(ex, "PowerModeBackup save: atomic write failed");
            return false;
        }
    }

    private void DeleteFileCore()
    {
        TryDeleteFile(FilePath);
        // Also delete the .tmp file if it remains (cleanup after a crash).
        TryDeleteFile(FilePath + ".tmp");
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex)
        {
            // Deletion is best effort.
            FeatureLog.Power.Debug(ex, "PowerModeBackup delete failed");
        }
    }

    private static string ToStableString(PowerMode mode) => mode switch
    {
        PowerMode.BestPowerEfficiency => "BestPowerEfficiency",
        PowerMode.Balanced => "Balanced",
        PowerMode.BestPerformance => "BestPerformance",
        _ => "Balanced",
    };

    private static bool TryParseStableString(string value, out PowerMode mode)
    {
        PowerMode? parsed = value switch
        {
            "BestPowerEfficiency" => PowerMode.BestPowerEfficiency,
            "Balanced" => PowerMode.Balanced,
            "BestPerformance" => PowerMode.BestPerformance,
            _ => null,
        };
        mode = parsed ?? PowerMode.Balanced;
        return parsed is not null;
    }

    // DTO dedicated to the JSON wire format. The field names and types are the file format itself.
    private sealed class BackupRecord
    {
        [JsonPropertyName("schemaVersion")]
        public int SchemaVersion { get; set; }

        [JsonPropertyName("previousMode")]
        public string PreviousMode { get; set; } = string.Empty;

        [JsonPropertyName("savedAtUnixMs")]
        public long SavedAtUnixMs { get; set; }

        [JsonPropertyName("processId")]
        public uint ProcessId { get; set; }
    }
}
