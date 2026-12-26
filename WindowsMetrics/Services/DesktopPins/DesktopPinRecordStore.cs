using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Services.DesktopPins;

/// <summary>Record of this application having applied show on all desktops.</summary>
/// <remarks>A record whose Window is non-zero is a per-window application, and its AppUserModelId is empty.</remarks>
public sealed record DesktopPinRecord(string ProcessName, string AppUserModelId, long Window = 0);

/// <summary>
/// Storage of application records. So as not to remove settings the user made themselves, removal is limited to these records.
/// The caller serializes the calls.
/// </summary>
/// <remarks>For tests: injects the state directory.</remarks>
public sealed class DesktopPinRecordStore(string stateDirectory)
{
    private const string FileName = "desktop-pins.json";
    private const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        NewLine = "\n",
    };

    private readonly string _stateDirectory = stateDirectory;
    private readonly List<DesktopPinRecord> _records = [];
    private bool _isDirty;
    private bool _isLoadPending;

    /// <summary>For production: uses %LOCALAPPDATA%\WindowsMetrics\state.</summary>
    public DesktopPinRecordStore()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WindowsMetrics",
            "state"))
    {
    }

    public string FilePath { get; } = Path.Combine(stateDirectory, FileName);

    public IReadOnlyList<DesktopPinRecord> Records => _records;

    public void Load()
    {
        _records.Clear();
        _isDirty = false;
        _isLoadPending = !TryMergeFromFile();
    }

    // Adds the records in the file to memory. Returns false if it cannot be read (re-read before saving).
    private bool TryMergeFromFile()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return true;
            }

            StoreDocument? document;
            try
            {
                document = JsonSerializer.Deserialize<StoreDocument>(File.ReadAllText(FilePath, Encoding.UTF8), JsonOptions);
            }
            catch (JsonException ex)
            {
                FeatureLog.Settings.Warning(ex, "desktop pin records: parse error");
                MoveAsBroken();
                return true;
            }

            if (document is null || document.SchemaVersion != CurrentSchemaVersion)
            {
                FeatureLog.Settings.Warning("desktop pin records: unsupported document");
                MoveAsBroken();
                return true;
            }

            foreach (StorePin? pin in document.Pins ?? [])
            {
                if (pin is not null && !string.IsNullOrEmpty(pin.ProcessName)
                    && (!string.IsNullOrEmpty(pin.AppUserModelId) || pin.Window != 0))
                {
                    DesktopPinRecord record = new(pin.ProcessName, pin.AppUserModelId ?? "", pin.Window);
                    if (IndexOf(record) < 0)
                    {
                        _records.Add(record);
                    }
                }
            }
            return true;
        }
        catch (Exception ex)
        {
            FeatureLog.Settings.Warning(ex, "desktop pin records: load failed");
            return false;
        }
    }

    /// <summary>True if added. False if it already exists. Does not write to the file.</summary>
    public bool Add(DesktopPinRecord record)
    {
        if (IndexOf(record) >= 0)
        {
            return false;
        }
        _records.Add(record);
        _isDirty = true;
        return true;
    }

    /// <summary>True if removed. Does not write to the file.</summary>
    public bool Remove(DesktopPinRecord record)
    {
        int index = IndexOf(record);
        if (index < 0)
        {
            return false;
        }
        _records.RemoveAt(index);
        _isDirty = true;
        return true;
    }

    /// <summary>Writes unsaved changes. On failure, keeps the changes and returns false.</summary>
    public bool Save()
    {
        if (!_isDirty)
        {
            return true;
        }

        // Merge first so that records that have not been loaded are not lost by overwriting.
        if (_isLoadPending)
        {
            if (!TryMergeFromFile())
            {
                return false;
            }
            _isLoadPending = false;
        }

        try
        {
            StoreDocument document = new()
            {
                SchemaVersion = CurrentSchemaVersion,
                Pins = _records.ConvertAll(r => (StorePin?)new StorePin { ProcessName = r.ProcessName, AppUserModelId = r.AppUserModelId, Window = r.Window }),
            };
            Directory.CreateDirectory(_stateDirectory);
            string tempPath = FilePath + ".tmp";
            File.WriteAllText(
                tempPath,
                JsonSerializer.Serialize(document, JsonOptions) + "\n",
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tempPath, FilePath, overwrite: true);
            _isDirty = false;
            return true;
        }
        catch (Exception ex)
        {
            FeatureLog.Settings.Warning(ex, "desktop pin records: save failed");
            return false;
        }
    }

    private int IndexOf(DesktopPinRecord record) => _records.FindIndex(r =>
        string.Equals(r.ProcessName, record.ProcessName, StringComparison.OrdinalIgnoreCase)
        && string.Equals(r.AppUserModelId, record.AppUserModelId, StringComparison.Ordinal)
        && r.Window == record.Window);

    private void MoveAsBroken() => File.Move(FilePath, FilePath + ".broken", overwrite: true);

    private sealed class StoreDocument
    {
        [JsonPropertyName("schemaVersion")]
        public int SchemaVersion { get; set; }

        [JsonPropertyName("pins")]
        public List<StorePin?>? Pins { get; set; }
    }

    private sealed class StorePin
    {
        [JsonPropertyName("processName")]
        public string? ProcessName { get; set; }

        [JsonPropertyName("appUserModelId")]
        public string? AppUserModelId { get; set; }

        [JsonPropertyName("window")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public long Window { get; set; }
    }
}
