using System.IO;
using DeskSteward.Infrastructure.StartupApps;
using DeskSteward.Models.StartupApps;

namespace DeskSteward.Tests.StartupApps.Services;

/// <summary>
/// Tests for <see cref="StartupAppLauncher"/>. No actual process is started;
/// only nonexistent paths and the running test process itself are used.
/// </summary>
public sealed class StartupAppLauncherTests
{
    private static string MissingExePath() =>
        Path.Combine(Path.GetTempPath(), $"desksteward-missing-{Guid.NewGuid():N}.exe");

    [Fact]
    public void Launch_MissingFile_ReturnsFileNotFound()
    {
        StartupLaunchResult result = new StartupAppLauncher().Launch(MissingExePath(), string.Empty);

        Assert.Equal(StartupLaunchResult.FileNotFound, result);
    }

    [Fact]
    public void IsRunning_CurrentTestProcess_ReturnsTrue()
    {
        string? path = Environment.ProcessPath;
        Assert.NotNull(path);

        Assert.True(new StartupAppLauncher().IsRunning(path));
    }

    [Fact]
    public void IsRunning_UnknownName_ReturnsFalse() =>
        Assert.False(new StartupAppLauncher().IsRunning(MissingExePath()));
}
