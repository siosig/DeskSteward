using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

public sealed class ServiceCommandLineTests
{
    private const string Exe = @"C:\Program Files\windows_exporter\windows_exporter.exe";

    [Theory]
    [InlineData("--telemetry.path=/m")]
    [InlineData("--telemetry.path /m")]
    [InlineData("-telemetry.path=/m")]
    [InlineData("-telemetry.path /m")]
    public void GetFlag_AnySpelling_ReturnsValue(string flag) =>
        Assert.Equal("/m", ServiceCommandLine.Parse($"\"{Exe}\" {flag}").GetFlag("telemetry.path"));

    [Fact]
    public void GetFlag_RepeatedFlag_ReturnsLastAndGetFlagsReturnsAll()
    {
        var line = ServiceCommandLine.Parse("e.exe --a=1 -a 2 --ab=9 --a=3");

        Assert.Equal("3", line.GetFlag("a"));
        Assert.Equal(["1", "2", "3"], line.GetFlags("a"));
    }

    [Theory]
    [InlineData("e.exe")]
    [InlineData("e.exe --a")]
    [InlineData("e.exe --a --b=1")]
    [InlineData("e.exe a=1")]
    public void GetFlag_NoValue_ReturnsNull(string imagePath) =>
        Assert.Null(ServiceCommandLine.Parse(imagePath).GetFlag("a"));

    [Fact]
    public void Parse_QuotedPathsAndQuotes_FollowsCommandLineToArgvRules()
    {
        var line = ServiceCommandLine.Parse(
            $"\"{Exe}\"  --config.file=\"C:\\a b\\c.yml\"\t\"say \\\"hi\\\"\" x\\\\\"y z\" a\\b \"\" \"q\"\"r\"");

        Assert.Equal(Exe, line.Executable);
        Assert.Equal(
            [@"--config.file=C:\a b\c.yml", "say \"hi\"", @"x\y z", @"a\b", "", "q\"r"],
            line.Arguments);
    }

    [Fact]
    public void Parse_UnquotedExecutable_SplitsAtWhitespace()
    {
        var line = ServiceCommandLine.Parse(@"C:\e\x.exe --a=1 ");

        Assert.Equal(@"C:\e\x.exe", line.Executable);
        Assert.Equal(["--a=1"], line.Arguments);
    }

    [Fact]
    public void WithFlag_ExistingSpellings_RemovesAllAndAppendsKeepingOthers()
    {
        var line = ServiceCommandLine.Parse("e.exe --x=1 --a=1 -a 2 --y \"v w\" -a=3 --a --z")
            .WithFlag("a", "new");

        Assert.Equal("e.exe", line.Executable);
        Assert.Equal(["--x=1", "--y", "v w", "--z", "--a=new"], line.Arguments);
    }

    [Theory]
    [InlineData("")]
    [InlineData("plain")]
    [InlineData(@"C:\dir\")]
    [InlineData(@"C:\a b\")]
    [InlineData("\"")]
    [InlineData("say \"hi\"")]
    [InlineData("ends\\\\\"")]
    [InlineData("tab\there")]
    public void ToImagePath_SpecialArgument_RoundTrips(string argument)
    {
        var original = new ServiceCommandLine(Exe, [argument, "--next=1"]);

        var parsed = ServiceCommandLine.Parse(original.ToImagePath());

        Assert.Equal(original.Executable, parsed.Executable);
        Assert.Equal(original.Arguments, parsed.Arguments);
    }

    [Fact]
    public void ToImagePath_ExecutableWithSpaces_IsQuoted() =>
        Assert.Equal($"\"{Exe}\" --a=1", new ServiceCommandLine(Exe, ["--a=1"]).ToImagePath());
}
