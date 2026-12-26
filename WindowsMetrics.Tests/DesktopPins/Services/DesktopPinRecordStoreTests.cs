using System.IO;
using WindowsMetrics.Services.DesktopPins;

namespace WindowsMetrics.Tests.DesktopPins.Services;

public sealed class DesktopPinRecordStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "WindowsMetricsTests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void SaveAndLoad_RoundTrips()
    {
        var store = new DesktopPinRecordStore(_directory);
        Assert.True(store.Add(new DesktopPinRecord("notepad", "App.Id")));
        Assert.True(store.Save());

        var loaded = new DesktopPinRecordStore(_directory);
        loaded.Load();

        Assert.Equal(new DesktopPinRecord("notepad", "App.Id"), Assert.Single(loaded.Records));
        byte[] bytes = File.ReadAllBytes(loaded.FilePath);
        Assert.Equal((byte)'{', bytes[0]);
        Assert.DoesNotContain((byte)'\r', bytes);
    }

    [Fact]
    public void SaveAndLoad_WindowRecord()
    {
        var store = new DesktopPinRecordStore(_directory);
        store.Add(new DesktopPinRecord("a", "", 0x60A7E));
        Assert.True(store.Save());

        var loaded = new DesktopPinRecordStore(_directory);
        loaded.Load();

        Assert.Equal(new DesktopPinRecord("a", "", 0x60A7E), Assert.Single(loaded.Records));
    }

    [Fact]
    public void Add_DuplicateReturnsFalse()
    {
        var store = new DesktopPinRecordStore(_directory);
        Assert.True(store.Add(new DesktopPinRecord("a", "Id")));

        Assert.False(store.Add(new DesktopPinRecord("A", "Id")));
        Assert.True(store.Add(new DesktopPinRecord("a", "id")));
        Assert.True(store.Remove(new DesktopPinRecord("A", "Id")));
        Assert.False(store.Remove(new DesktopPinRecord("A", "Id")));
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{"schemaVersion":2,"pins":[]}""")]
    [InlineData("null")]
    public void Load_InvalidDocumentIsMovedAside(string content)
    {
        var store = new DesktopPinRecordStore(_directory);
        Directory.CreateDirectory(_directory);
        File.WriteAllText(store.FilePath, content);

        store.Load();

        Assert.Empty(store.Records);
        Assert.False(File.Exists(store.FilePath));
        Assert.Equal(content, File.ReadAllText(store.FilePath + ".broken"));
    }

    [Fact]
    public void Load_DropsIncompleteEntries()
    {
        var store = new DesktopPinRecordStore(_directory);
        Directory.CreateDirectory(_directory);
        File.WriteAllText(
            store.FilePath,
            """{"schemaVersion":1,"pins":[null,{"processName":"","appUserModelId":"x"},{"processName":"a"},{"processName":"b","appUserModelId":"y"}]}""");

        store.Load();

        Assert.Equal("b", Assert.Single(store.Records).ProcessName);
    }

    [Fact]
    public void Save_AfterFailureRetries()
    {
        var store = new DesktopPinRecordStore(_directory);
        Directory.CreateDirectory(store.FilePath);
        store.Add(new DesktopPinRecord("a", "Id"));

        Assert.False(store.Save());

        Directory.Delete(store.FilePath);
        Assert.True(store.Save());
        Assert.True(File.Exists(store.FilePath));
    }

    [Fact]
    public void Save_AfterLoadFailureKeepsExistingRecords()
    {
        DesktopPinRecordStore writer = new(_directory);
        writer.Add(new DesktopPinRecord("old", "Old.Id"));
        Assert.True(writer.Save());

        DesktopPinRecordStore store = new(_directory);
        using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            store.Load();
            store.Add(new DesktopPinRecord("new", "New.Id"));
            Assert.False(store.Save());
        }
        Assert.True(store.Save());

        DesktopPinRecordStore reader = new(_directory);
        reader.Load();
        Assert.Equal(["new", "old"], reader.Records.Select(r => r.ProcessName).Order());
    }
}
