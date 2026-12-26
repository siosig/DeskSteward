using System.Diagnostics;

namespace WindowsMetrics.Models.Priority;

public static class PriorityLevelMapping
{
    public static ProcessPriorityClass ToProcessPriorityClass(PriorityLevel level) => level switch
    {
        PriorityLevel.Idle => ProcessPriorityClass.Idle,
        PriorityLevel.BelowNormal => ProcessPriorityClass.BelowNormal,
        PriorityLevel.Normal => ProcessPriorityClass.Normal,
        PriorityLevel.AboveNormal => ProcessPriorityClass.AboveNormal,
        PriorityLevel.High => ProcessPriorityClass.High,
        PriorityLevel.Realtime => ProcessPriorityClass.RealTime,
        _ => ProcessPriorityClass.Normal,
    };
}
