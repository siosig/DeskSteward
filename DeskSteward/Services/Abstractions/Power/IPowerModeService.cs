using DeskSteward.Models.Power;

namespace DeskSteward.Services.Abstractions.Power;

public interface IPowerModeService
{
    PowerMode GetCurrent();

    bool SetMode(PowerMode mode);

    PowerMode Toggle();
}
