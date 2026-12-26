namespace WindowsMetrics.Models.Power;

public enum PowerMode
{
    BestPowerEfficiency = 0,

    Balanced = 1,

    BestPerformance = 2,
}

public static class PowerModeColors
{
    public static string GetIndicatorColorHex(PowerMode mode) => mode switch
    {
        PowerMode.BestPowerEfficiency => "#3B82F6",
        PowerMode.Balanced => "#EF4444",
        PowerMode.BestPerformance => "#EAB308",
        _ => "#EF4444",
    };
}
