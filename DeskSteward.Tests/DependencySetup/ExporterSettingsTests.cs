using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

public sealed class ExporterSettingsTests
{
    private const string Configured = """
        collectors:
          enabled: cpu,memory,system,logical_disk,net,process,gpu
        web:
          listen-address: 127.0.0.1:9182
        """;

    private static ServiceCommandLine Line(string arguments = "") =>
        ServiceCommandLine.Parse($@"C:\we.exe {arguments}");

    [Fact]
    public void ApplyRequired_AllSatisfied_ReturnsSameInstance()
    {
        var line = Line();

        Assert.Same(line, ExporterSettings.Resolve(line, Configured).ApplyRequired(line));
    }

    [Fact]
    public void Resolve_CommandLineAndYaml_CommandLineWins()
    {
        var settings = ExporterSettings.Resolve(Line("--web.listen-address=0.0.0.0:9182"), Configured);

        Assert.Equal(["0.0.0.0:9182"], settings.ListenAddresses);
    }

    [Theory]
    [InlineData("collectors.enabled: cpu,memory\n")]
    [InlineData("collectors:\n  enabled: [cpu, memory]\n")]
    [InlineData("collectors:\n  enabled:\n    - cpu\n    - memory\n")]
    public void Resolve_NestedDottedOrSequence_ReadsCollectors(string yaml) =>
        Assert.Equal(["cpu", "memory"], ExporterSettings.Resolve(Line(), yaml).EnabledCollectors);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("# only a comment\n")]
    public void Resolve_NoSettings_UsesDefaults(string? yaml)
    {
        var settings = ExporterSettings.Resolve(Line(), yaml);

        Assert.Equal(["[defaults]"], settings.EnabledCollectors);
        Assert.Equal([":9182"], settings.ListenAddresses);
        Assert.Equal("/metrics", settings.MetricsPath);
    }

    [Fact]
    public void ApplyRequired_Defaults_AppendsOnlyMissingCollectorsAndLoopback()
    {
        var line = Line("--log.level=warn");

        var result = ExporterSettings.Resolve(line, null).ApplyRequired(line);

        Assert.Equal("[defaults],process,gpu", result.GetFlag("collectors.enabled"));
        Assert.Equal("127.0.0.1:9182", result.GetFlag("web.listen-address"));
        Assert.Equal("warn", result.GetFlag("log.level"));
    }

    [Fact]
    public void ApplyRequired_DisabledRequiredCollector_RemovesItFromDisabled()
    {
        var line = Line("--collectors.disabled=gpu,service");

        var result = ExporterSettings.Resolve(line, Configured).ApplyRequired(line);

        Assert.Equal("service", result.GetFlag("collectors.disabled"));
    }

    [Theory]
    [InlineData("127.0.0.1:9182,0.0.0.0:9182")]
    [InlineData(":9182")]
    [InlineData("127.0.0.1:9100")]
    public void ApplyRequired_NotLoopbackOnlyOnPort9182_SetsLoopback(string addresses)
    {
        var line = Line($"--web.listen-address={addresses}");

        var result = ExporterSettings.Resolve(line, Configured).ApplyRequired(line);

        Assert.Equal("127.0.0.1:9182", result.GetFlag("web.listen-address"));
    }

    [Fact]
    public void ApplyRequired_OtherMetricsPath_RestoresMetrics()
    {
        var line = Line("--telemetry.path=/probe");

        var result = ExporterSettings.Resolve(line, Configured).ApplyRequired(line);

        Assert.Equal("/metrics", result.GetFlag("telemetry.path"));
    }

    [Theory]
    [InlineData("collectors: [unclosed")]
    [InlineData("just a sentence")]
    public void Resolve_UnreadableYaml_Throws(string yaml) =>
        Assert.Throws<DependencySetupException>(() => ExporterSettings.Resolve(Line(), yaml));
}
