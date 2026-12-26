using WindowsMetrics.Models.StartupApps;

namespace WindowsMetrics.Tests.StartupApps;

public sealed class StartupAppTests
{
    [Theory]
    [InlineData("  C:\\a\\b.exe  ", "C:\\a\\b.exe")]
    [InlineData("\"C:\\a b\\c.exe\"", "C:\\a b\\c.exe")]
    [InlineData("\"", "\"")]
    public void NormalizePath_TrimsSpacesAndQuotes(string input, string expected) => Assert.Equal(expected, StartupAppValidator.NormalizePath(input));

    [Theory]
    [InlineData("", StartupAppError.EmptyPath)]
    [InlineData("  \"\"  ", StartupAppError.EmptyPath)]
    [InlineData("b.exe", StartupAppError.NotAbsoluteExe)]
    [InlineData("C:\\a\\b.lnk", StartupAppError.NotAbsoluteExe)]
    [InlineData("C:\\other\\APP.exe", StartupAppError.DuplicateName)]
    [InlineData("C:\\a\\b.exe", StartupAppError.None)]
    public void Validate_ReturnsExpected(string input, StartupAppError expected) => Assert.Equal(expected, StartupAppValidator.Validate(input, ["C:\\x\\app.exe"]));

    [Fact]
    public void Clone_CopiesValuesIntoNewInstance()
    {
        var app = new StartupApp
        {
            ExePath = "C:\\a\\b.exe",
            Arguments = "-x",
            IsEnabled = false,
            Placement = new WindowPlacement { Desktop = 1, Width = 10, Height = 20 },
        };

        StartupApp copy = app.Clone();

        Assert.NotSame(app, copy);
        Assert.Equal("b.exe", copy.ExeFileName());
        Assert.Equal("-x", copy.Arguments);
        Assert.False(copy.IsEnabled);
        Assert.Equal(app.Placement, copy.Placement);
    }
}
