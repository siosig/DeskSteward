using System.IO;
using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

public sealed class SetupLogTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Write_LevelsAndException_RecordsOneEntryPerCall()
    {
        string path;
        using (var log = new SetupLog(_folder, "configure", TimeProvider.System))
        {
            path = log.Path;
            log.Info("hello");
            log.Warn("careful");
            log.Error("broke", new InvalidOperationException("boom"));
        }

        var text = File.ReadAllText(path);

        Assert.Matches(@"dependency-setup-\d{8}-\d{6}-configure\.log$", path);
        Assert.Matches(@"\d{4}-\d{2}-\d{2}T[^ ]+ \[INF\] hello", text);
        Assert.Contains("[WRN] careful", text);
        Assert.Contains("[ERR] broke", text);
        Assert.Contains("System.InvalidOperationException: boom", text);
    }
}
