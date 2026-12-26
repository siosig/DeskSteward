using System.Diagnostics;
using WindowsMetrics.Services.Abstractions.Priority;

namespace WindowsMetrics.Tests.Support.Features;

/// <summary>Keeps the priority of real processes unchanged.</summary>
internal sealed class FakeProcessPriorityService : IProcessPriorityService
{
    public Dictionary<string, List<ProcessPriorityEntry>> MockProcesses { get; } = [with(StringComparer.OrdinalIgnoreCase)];

    public HashSet<string> Inaccessible { get; } = [with(StringComparer.OrdinalIgnoreCase)];

    public int GetCalls { get; private set; }

    public int SetCalls { get; private set; }

    public bool FailSetPriority { get; set; }

    public int AccessDeniedCount { get; set; }

    public IReadOnlyList<string> RunningNames { get; set; } = [];

    public IReadOnlyList<string> GetRunningProcessNames() => RunningNames;

    public IReadOnlyList<ProcessPriorityEntry> GetProcessPriorities(string processNameNoExt)
    {
        GetCalls++;

        // A copy, so that SetPriority does not affect a snapshot being enumerated.
        return MockProcesses.TryGetValue(processNameNoExt, out List<ProcessPriorityEntry>? list) ? [.. list] : [];
    }

    public bool SetPriority(int processId, ProcessPriorityClass priorityClass)
    {
        SetCalls++;
        if (FailSetPriority)
        {
            return false;
        }

        foreach (List<ProcessPriorityEntry> list in MockProcesses.Values)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].ProcessId == processId)
                {
                    list[i] = list[i] with { CurrentPriorityClass = priorityClass };
                }
            }
        }

        return true;
    }

    public nint? GetAffinity(int processId) => 1;

    public bool SetAffinity(int processId, nint affinityMask) => true;

    public bool IsAccessibleForControl(string processNameNoExt) => !Inaccessible.Contains(processNameNoExt);
}

internal sealed class FakeECoreCpuInfo : IECoreCpuInfo
{
    public bool HasECores { get; set; }

    public nint ECoreMask { get; set; }
}
