using System.IO;
using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

public sealed class ExporterItemTests : IDisposable
{
    private const string Executable = @"C:\Program Files\windows_exporter\windows_exporter.exe";

    private const string Configured =
        "\"" + Executable + "\" --collectors.enabled=cpu,memory,system,logical_disk,net,process,gpu"
        + " --web.listen-address=127.0.0.1:9182";

    private const string Unconfigured = "\"" + Executable + "\" --log.file=secret.log";

    private readonly string _folder = Directory.CreateTempSubdirectory("exporter-item-").FullName;
    private readonly FakeServiceManager _services = new() { ImagePath = Configured };
    private readonly FakeMetricsProbe _probe = new();
    private readonly FakeSoftware _software = new();
    private readonly SetupLog _log;

    public ExporterItemTests()
    {
        _software.Files[Executable] = new Version(0, 31, 0, 0);
        _log = new SetupLog(_folder, "configure", TimeProvider.System);
    }

    public void Dispose()
    {
        _log.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private Task<ItemResult> ConfigureAsync() =>
        new ExporterItem(_services, _software, _probe, _log).ConfigureAsync(TestContext.Current.CancellationToken);

    private string ReadLog()
    {
        _log.Dispose();
        return File.ReadAllText(_log.Path);
    }

    [Fact]
    public async Task ConfigureAsync_AlreadyConfigured_ReadyWithoutChanges()
    {
        var result = await ConfigureAsync();

        Assert.Equal("windows_exporter", result.Item);
        Assert.Equal(ItemStatus.Ready, result.Status);
        Assert.Empty(_services.Calls);
        var wait = Assert.Single(_probe.Waits);
        Assert.Equal((Requirements.ExporterMetricsUrl, "windows_cpu_", TimeSpan.FromSeconds(60)), wait);
    }

    [Fact]
    public async Task ConfigureAsync_MissingSettings_RewritesImagePathAndRestarts()
    {
        _services.ImagePath = Unconfigured;

        var result = await ConfigureAsync();

        Assert.Equal(ItemStatus.Changed, result.Status);
        Assert.Equal(["SetImagePath", "Restart"], _services.Calls);
        Assert.Contains("--web.listen-address=127.0.0.1:9182", _services.ImagePath, StringComparison.Ordinal);
        var log = ReadLog();
        Assert.Contains("collectors.enabled", log, StringComparison.Ordinal);
        Assert.DoesNotContain("secret.log", log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConfigureAsync_ManualAndStopped_SetsAutomaticThenStarts()
    {
        _services.Automatic = false;
        _services.Running = false;

        var result = await ConfigureAsync();

        Assert.Equal(ItemStatus.Changed, result.Status);
        Assert.Equal(["SetAutomatic", "Restart"], _services.Calls);
    }

    [Theory]
    [InlineData(false, "The service is not installed.")]
    [InlineData(true, "Port 9182 is used by another program.")]
    public async Task ConfigureAsync_NoService_FailsWithReason(bool portInUse, string detail)
    {
        _services.Installed = false;
        _probe.PortInUse = portInUse;

        var result = await ConfigureAsync();

        Assert.Equal(ItemStatus.Failed, result.Status);
        Assert.Equal(detail, result.Detail);
        Assert.NotNull(result.Remedy);
    }

    [Fact]
    public async Task ConfigureAsync_OldVersion_FailsWithoutChanges()
    {
        _services.ImagePath = Unconfigured;
        _software.Files[Executable] = new Version(0, 30, 5);

        var result = await ConfigureAsync();

        Assert.Equal("Version 0.30.5 is too old (0.31.0 or later is needed).", result.Detail);
        Assert.Equal("Update windows_exporter.", result.Remedy);
        Assert.Empty(_services.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("collectors: [unclosed")]
    public async Task ConfigureAsync_UnreadableConfigFile_FailsWithoutChanges(string? content)
    {
        var path = Path.Combine(_folder, "config.yaml");
        if (content is not null)
        {
            await File.WriteAllTextAsync(path, content, TestContext.Current.CancellationToken);
        }

        _services.ImagePath = $"{Unconfigured} --config.file=\"{path}\"";

        var result = await ConfigureAsync();

        Assert.Equal("Its configuration file could not be read.", result.Detail);
        Assert.Empty(_services.Calls);
    }

    [Fact]
    public async Task ConfigureAsync_SettingsFromConfigFile_Ready()
    {
        var path = Path.Combine(_folder, "config.yaml");
        await File.WriteAllTextAsync(
            path,
            "collectors:\n  enabled: cpu,memory,system,logical_disk,net,process,gpu\nweb:\n  listen-address: 127.0.0.1:9182\n",
            TestContext.Current.CancellationToken);
        _services.ImagePath = $"\"{Executable}\" --config.file=\"{path}\"";

        var result = await ConfigureAsync();

        Assert.Equal(ItemStatus.Ready, result.Status);
    }

    [Fact]
    public async Task ConfigureAsync_ExposedListener_AddsOnlyWhatIsMissingAndLeavesTheConfigFile()
    {
        const string Yaml =
            "# mine\ncollectors:\n  enabled: cpu,service\nweb:\n  listen-address: 0.0.0.0:9182\n";
        var path = Path.Combine(_folder, "config.yaml");
        await File.WriteAllTextAsync(path, Yaml, TestContext.Current.CancellationToken);
        _services.ImagePath = $"\"{Executable}\" --log.level=warn --config.file=\"{path}\"";

        var result = await ConfigureAsync();

        Assert.Equal(ItemStatus.Changed, result.Status);
        var rewritten = ServiceCommandLine.Parse(_services.ImagePath);
        Assert.Equal("cpu,service,memory,system,logical_disk,net,process,gpu", rewritten.GetFlag("collectors.enabled"));
        Assert.Equal("127.0.0.1:9182", rewritten.GetFlag("web.listen-address"));
        Assert.Equal("warn", rewritten.GetFlag("log.level"));
        Assert.Equal(Yaml, await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ConfigureAsync_NoResponseAfterChange_RestoresImagePath()
    {
        _services.ImagePath = Unconfigured;
        _probe.Responds = false;

        var result = await ConfigureAsync();

        Assert.Equal("It did not respond on port 9182.", result.Detail);
        Assert.Equal("Restart the PC. If it still fails, check the log.", result.Remedy);
        Assert.Equal(Unconfigured, _services.ImagePath);
        Assert.Equal(["SetImagePath", "Restart", "SetImagePath", "Restart"], _services.Calls);
    }

    [Fact]
    public async Task ConfigureAsync_RestartThrows_RestoresImagePathAndReportsUnexpected()
    {
        _services.ImagePath = Unconfigured;
        _services.RestartFailures.Enqueue(new InvalidOperationException("boom"));

        var result = await ConfigureAsync();

        Assert.Equal(ItemStatus.Failed, result.Status);
        Assert.Equal("An unexpected error occurred.", result.Detail);
        Assert.Equal("Check the log.", result.Remedy);
        Assert.Equal(Unconfigured, _services.ImagePath);
        Assert.Contains("boom", ReadLog(), StringComparison.Ordinal);
    }
}

/// <summary>Stand-in for one Windows service; records the calls that change it.</summary>
internal sealed class FakeServiceManager : IServiceManager
{
    public bool Installed { get; set; } = true;

    public string ImagePath { get; set; } = "";

    public bool Automatic { get; set; } = true;

    public bool Running { get; set; } = true;

    public List<string> Calls { get; } = [];

    public Queue<Exception> RestartFailures { get; } = new();

    public bool Exists(string name) => Installed;

    public string GetImagePath(string name) => ImagePath;

    public bool IsAutomatic(string name) => Automatic;

    public bool IsRunning(string name) => Running;

    public void SetImagePath(string name, string imagePath)
    {
        Calls.Add(nameof(SetImagePath));
        ImagePath = imagePath;
    }

    public void SetAutomatic(string name)
    {
        Calls.Add(nameof(SetAutomatic));
        Automatic = true;
    }

    public void Restart(string name)
    {
        Calls.Add(nameof(Restart));
        if (RestartFailures.TryDequeue(out var failure))
        {
            throw failure;
        }

        Running = true;
    }
}

/// <summary>Stand-in for the metrics endpoints and the TCP ports.</summary>
internal sealed class FakeMetricsProbe : IMetricsProbe
{
    public bool Responds { get; set; } = true;

    public bool PortInUse { get; set; }

    public List<(Uri Url, string ExpectedText, TimeSpan Timeout)> Waits { get; } = [];

    public Task<bool> WaitForAsync(Uri url, string expectedText, TimeSpan timeout, CancellationToken cancellationToken)
    {
        Waits.Add((url, expectedText, timeout));
        return Task.FromResult(Responds);
    }

    public bool IsPortInUse(int port) => PortInUse;
}
