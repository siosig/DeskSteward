using System.IO;
using System.Text.Json;
using WindowsMetrics.Models.Power;
using WindowsMetrics.Services.Power;

namespace WindowsMetrics.Tests.Power;

/// <summary>
/// Tests for <see cref="PowerModeBackup"/>.
/// The public API is only Save(PowerMode) / TryLoad(out PowerMode)
/// (see the remarks in PowerModeBackup.cs), so a test that injects the save time directly is
/// not possible. Instead, <see cref="Save_WritesSchemaVersion1WithTimestampAndProcessId"/> verifies
/// the JSON actually written and confirms the compatibility of the wire format.
/// </summary>
public sealed class PowerModeBackupTests
{
    // A unique temporary directory per test, deleted on disposal (leave no side effects on the real file system).
    private sealed class TempDir : IDisposable
    {
        public string Path { get; }

        public TempDir()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "wm_pwbk_" + Environment.ProcessId + "_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch
            {
                // Best effort. A failure in test cleanup does not fail the test itself.
            }
        }
    }

    [Fact]
    public void RoundTripSaveAndLoad_ReturnsSameMode()
    {
        using TempDir tmp = new();
        PowerModeBackup backup = new(tmp.Path, TimeProvider.System);

        Assert.True(backup.Save(PowerMode.BestPerformance));

        Assert.True(backup.TryLoad(out PowerMode loaded));
        Assert.Equal(PowerMode.BestPerformance, loaded);
    }

    [Fact]
    public void Save_WritesSchemaVersion1WithTimestampAndProcessId()
    {
        using TempDir tmp = new();
        PowerModeBackup backup = new(tmp.Path, TimeProvider.System);
        long before = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        Assert.True(backup.Save(PowerMode.BestPowerEfficiency));
        long after = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        using var doc = JsonDocument.Parse(File.ReadAllText(backup.FilePath));
        Assert.Equal(1, doc.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("BestPowerEfficiency", doc.RootElement.GetProperty("previousMode").GetString());
        long savedAt = doc.RootElement.GetProperty("savedAtUnixMs").GetInt64();
        Assert.InRange(savedAt, before, after);
        Assert.Equal((uint)Environment.ProcessId, doc.RootElement.GetProperty("processId").GetUInt32());
    }

    [Fact]
    public void TryLoad_FileMissing_ReturnsFalse()
    {
        using TempDir tmp = new();
        PowerModeBackup backup = new(tmp.Path, TimeProvider.System);

        Assert.False(backup.TryLoad(out _));
    }

    [Fact]
    public void TryLoad_UnsupportedSchemaVersion_DeletesFileAndReturnsFalse()
    {
        using TempDir tmp = new();
        PowerModeBackup backup = new(tmp.Path, TimeProvider.System);
        WriteRawJson(backup.FilePath, """{"schemaVersion":99,"previousMode":"Balanced","savedAtUnixMs":1,"processId":1}""");

        Assert.False(backup.TryLoad(out _));
        Assert.False(File.Exists(backup.FilePath));
    }

    [Fact]
    public void TryLoad_InvalidPreviousMode_DeletesFileAndReturnsFalse()
    {
        using TempDir tmp = new();
        PowerModeBackup backup = new(tmp.Path, TimeProvider.System);
        WriteRawJson(backup.FilePath, """{"schemaVersion":1,"previousMode":"NotAMode","savedAtUnixMs":1,"processId":1}""");

        Assert.False(backup.TryLoad(out _));
        Assert.False(File.Exists(backup.FilePath));
    }

    [Fact]
    public void Delete_IsIdempotent()
    {
        using TempDir tmp = new();
        PowerModeBackup backup = new(tmp.Path, TimeProvider.System);
        Assert.True(backup.Save(PowerMode.BestPowerEfficiency));

        backup.Delete();
        Assert.False(File.Exists(backup.FilePath));

        // The second call does not throw either (deletion is idempotent).
        backup.Delete();
        Assert.False(File.Exists(backup.FilePath));
    }

    private static void WriteRawJson(string path, string json)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
    }
}
