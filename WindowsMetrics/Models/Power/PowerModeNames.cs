using WindowsMetrics.Models.Localization;

namespace WindowsMetrics.Models.Power;

public static class PowerModeNames
{
    public static string GetDisplayName(PowerMode mode) => mode switch
    {
        PowerMode.BestPowerEfficiency => UiStrings.PowerMode_BestPowerEfficiency,
        PowerMode.Balanced => UiStrings.PowerMode_Balanced,
        PowerMode.BestPerformance => UiStrings.PowerMode_BestPerformance,
        _ => UiStrings.PowerMode_Balanced,
    };
}
