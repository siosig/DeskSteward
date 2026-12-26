using WindowsMetrics.Models.Power;
using WindowsMetrics.Services.Abstractions.Power;

namespace WindowsMetrics.Tests.Support.Features;

/// <summary>In-memory power mode. Never touches the OS.</summary>
internal sealed class FakePowerModeService(CallLog log) : IPowerModeService
{
    public PowerMode Mode { get; set; } = PowerMode.Balanced;

    public PowerMode NextToggle { get; set; } = PowerMode.BestPerformance;

    public PowerMode GetCurrent() => Mode;

    public bool SetMode(PowerMode mode)
    {
        log.Add($"power.SetMode({mode})");
        Mode = mode;
        return true;
    }

    public PowerMode Toggle()
    {
        log.Add("power.Toggle");
        Mode = NextToggle;
        return Mode;
    }
}
