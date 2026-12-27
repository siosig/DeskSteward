using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

public sealed class ProgramTests
{
    [Theory]
    [InlineData("install-lhm", 0, "install-lhm")]
    [InlineData("configure", 4, "configure", "--ui-level", "4")]
    public void ParseArguments_ValidCommand_ReturnsIt(string name, int level, params string[] args)
    {
        var command = DeskSteward.DependencySetup.Program.ParseArguments(args);

        Assert.NotNull(command);
        Assert.Equal(name, command.Name);
        Assert.Equal(level, command.UiLevel);
    }

    [Fact]
    public void ParseArguments_WithoutRuntime_SkipsOnlyWhenAsked()
    {
        var command = DeskSteward.DependencySetup.Program.ParseArguments(
            ["configure", "--ui-level", "4", "--without-runtime"]);

        Assert.True(command?.WithoutRuntime);
        Assert.False(DeskSteward.DependencySetup.Program.ParseArguments(["configure", "--ui-level", "4"])?.WithoutRuntime);
    }

    [Theory]
    [InlineData]
    [InlineData("configure")]
    [InlineData("configure", "--ui-level", "full")]
    [InlineData("install-lhm", "extra")]
    [InlineData("uninstall")]
    public void ParseArguments_UsageError_ReturnsNull(params string[] args) =>
        Assert.Null(DeskSteward.DependencySetup.Program.ParseArguments(args));
}
