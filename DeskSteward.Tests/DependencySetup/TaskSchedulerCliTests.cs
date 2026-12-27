using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

/// <summary>Read-only queries against the real Task Scheduler.</summary>
public sealed class TaskSchedulerCliTests
{
    private static readonly TaskSchedulerCli Tasks = new(new SetupFolders("", "", ""));

    [Fact]
    public void Read_RegisteredTask_ReturnsItsDefinition() =>
        Assert.Equal("Task", Tasks.Read(@"\Microsoft\Windows\Defrag\ScheduledDefrag")?.Root?.Name.LocalName);

    [Fact]
    public void Read_UnregisteredTask_ReturnsNull() =>
        Assert.Null(Tasks.Read($"desksteward-test-{Guid.NewGuid():N}"));
}