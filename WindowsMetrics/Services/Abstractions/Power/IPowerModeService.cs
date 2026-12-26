using WindowsMetrics.Models.Power;

namespace WindowsMetrics.Services.Abstractions.Power;

public interface IPowerModeService
{
    PowerMode GetCurrent();

    bool SetMode(PowerMode mode);

    PowerMode Toggle();
}
