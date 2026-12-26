using System.Diagnostics;
using WindowsMetrics.Infrastructure.Priority;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Services.Abstractions.Priority;

namespace WindowsMetrics.Tests.Priority.Services;

/// <summary>Guards process enumeration, priority retrieval and the mapping to the Win32 priority class.</summary>
public sealed class ProcessPriorityServiceTests
{
    [Fact]
    public void EnumerateDistinctProcessNames_ReturnsNonEmpty() =>
        Assert.NotEmpty(ProcessPriorityService.EnumerateDistinctProcessNames());

    [Fact]
    public void EnumerateDistinctProcessNames_NoDuplicates()
    {
        IReadOnlyList<string> names = ProcessPriorityService.EnumerateDistinctProcessNames();
        for (int i = 1; i < names.Count; i++)
        {
            Assert.NotEqual(0, string.Compare(names[i - 1], names[i], StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void EnumerateDistinctProcessNames_AreSorted()
    {
        IReadOnlyList<string> names = ProcessPriorityService.EnumerateDistinctProcessNames();
        for (int i = 1; i < names.Count; i++)
        {
            Assert.True(string.Compare(names[i - 1], names[i], StringComparison.OrdinalIgnoreCase) < 0);
        }
    }

    [Theory]
    [InlineData(PriorityLevel.Idle, ProcessPriorityClass.Idle)]
    [InlineData(PriorityLevel.BelowNormal, ProcessPriorityClass.BelowNormal)]
    [InlineData(PriorityLevel.Normal, ProcessPriorityClass.Normal)]
    [InlineData(PriorityLevel.AboveNormal, ProcessPriorityClass.AboveNormal)]
    [InlineData(PriorityLevel.High, ProcessPriorityClass.High)]
    [InlineData(PriorityLevel.Realtime, ProcessPriorityClass.RealTime)]
    public void PriorityLevelMapping_MapsToExpectedProcessPriorityClass(PriorityLevel level, ProcessPriorityClass expected) =>
        Assert.Equal(expected, PriorityLevelMapping.ToProcessPriorityClass(level));

    [Fact]
    public void GetProcessPriorities_FindsOwnProcessBySelfName()
    {
        using var self = Process.GetCurrentProcess();
        var service = new ProcessPriorityService();

        IReadOnlyList<ProcessPriorityEntry> entries = service.GetProcessPriorities(self.ProcessName);

        Assert.Contains(entries, e => e.ProcessId == Environment.ProcessId);
    }

    [Fact]
    public void IsAccessibleForControl_UnknownProcessName_ReturnsTrue() =>
        Assert.True(new ProcessPriorityService().IsAccessibleForControl("this-process-should-not-exist-xyz123"));

    [Fact]
    public void IsAccessibleForControl_OwnProcess_ReturnsTrue()
    {
        using var self = Process.GetCurrentProcess();

        Assert.True(new ProcessPriorityService().IsAccessibleForControl(self.ProcessName));
    }
}
