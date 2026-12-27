using System.IO;
using System.Xml.Linq;
using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

public sealed class LhmConfigTests
{
    private static XDocument Config(params (string Key, string Value)[] settings) =>
        new(new XElement("configuration",
            new XElement("appSettings",
                settings.Select(s => new XElement("add", new XAttribute("key", s.Key), new XAttribute("value", s.Value))))));

    private static (string Key, string Value)[] Settings(XDocument config) =>
        [.. config.Root!.Element("appSettings")!.Elements("add")
            .Select(e => ((string)e.Attribute("key")!, (string)e.Attribute("value")!))];

    [Fact]
    public void Meets_NullConfig_ReturnsFalse() => Assert.False(LhmConfig.Meets(null));

    [Fact]
    public void Meets_OnlyWebServerEnabled_ReturnsTrue() =>
        Assert.True(LhmConfig.Meets(Config(("runWebServerMenuItem", "true"))));

    [Theory]
    [InlineData("listenerPort", "8085", true)]
    [InlineData("listenerPort", "8086", false)]
    [InlineData("listenerIp", "?", true)]
    [InlineData("listenerIp", "+", true)]
    [InlineData("listenerIp", "127.0.0.1", false)]
    [InlineData("authenticationEnabled", "false", true)]
    [InlineData("authenticationEnabled", "true", false)]
    [InlineData("startMinMenuItem", "false", true)]
    [InlineData("minCloseMenuItem", "false", true)]
    public void Meets_AdditionalKey_JudgesValue(string key, string value, bool expected) =>
        Assert.Equal(expected, LhmConfig.Meets(Config(("runWebServerMenuItem", "true"), (key, value))));

    [Theory]
    [InlineData("false")]
    [InlineData(null)]
    public void Meets_WebServerNotEnabled_ReturnsFalse(string? value) =>
        Assert.False(LhmConfig.Meets(value is null ? Config() : Config(("runWebServerMenuItem", value))));

    [Fact]
    public void WithRequired_ExistingConfig_FixesOnlyUnmetKeysAndKeepsOrder()
    {
        var original = Config(
            ("theme", "dark"), ("listenerPort", "9000"), ("listenerIp", "+"),
            ("authenticationEnabled", "true"), ("startMinMenuItem", "false"));

        var result = LhmConfig.WithRequired(original);

        Assert.Equal(
            [
                ("theme", "dark"), ("listenerPort", "8085"), ("listenerIp", "+"),
                ("authenticationEnabled", "false"), ("startMinMenuItem", "false"), ("runWebServerMenuItem", "true"),
            ],
            Settings(result));
        Assert.True(LhmConfig.Meets(result));
    }

    [Fact]
    public void WithRequired_ExistingConfig_DoesNotModifyInput()
    {
        var original = Config(("listenerPort", "9000"));

        LhmConfig.WithRequired(original);

        Assert.Equal([("listenerPort", "9000")], Settings(original));
    }

    [Fact]
    public void WithRequired_NullConfig_CreatesRequiredAndMinimizeKeys()
    {
        var result = LhmConfig.WithRequired(null);

        Assert.Equal(
            [
                ("runWebServerMenuItem", "true"), ("listenerPort", "8085"), ("listenerIp", "?"),
                ("authenticationEnabled", "false"), ("startMinMenuItem", "true"), ("minCloseMenuItem", "true"),
            ],
            Settings(result));
        Assert.True(LhmConfig.Meets(result));
    }

    [Fact]
    public void ConfigPath_Installation_IsBesideExecutable()
    {
        var folder = Path.Combine(@"C:\Tools", "LibreHardwareMonitor");
        var installation = new LhmInstallation(Path.Combine(folder, "LibreHardwareMonitor.exe"), new Version(0, 9, 5));

        Assert.Equal(Path.Combine(folder, "LibreHardwareMonitor.config"), installation.ConfigPath);
    }
}
