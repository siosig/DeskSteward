using System.Diagnostics;

namespace WindowsMetrics.Services.Abstractions.Priority;

public readonly record struct ProcessPriorityEntry(int ProcessId, ProcessPriorityClass CurrentPriorityClass);

public interface IProcessPriorityService
{
    IReadOnlyList<ProcessPriorityEntry> GetProcessPriorities(string processNameNoExt);

    bool SetPriority(int processId, ProcessPriorityClass priorityClass);

    nint? GetAffinity(int processId);

    bool SetAffinity(int processId, nint affinityMask);

    bool IsAccessibleForControl(string processNameNoExt);

    int AccessDeniedCount { get; }

    IReadOnlyList<string> GetRunningProcessNames();
}
