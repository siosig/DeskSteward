using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Models.Power;
using WindowsMetrics.Services.Abstractions.Power;

namespace WindowsMetrics.Infrastructure.Power;

/// <summary>Gets, sets and toggles the Windows 11 power mode (power overlay scheme).</summary>
public sealed class PowerModeService : IPowerModeService
{
    // ERROR_SUCCESS (winerror.h). Both overlay scheme functions return a Win32 error code.
    private const uint ErrorSuccess = 0;

    /// <summary>Returns Balanced if the API call fails.</summary>
    public PowerMode GetCurrent() =>
        NativeMethods.PowerGetActualOverlayScheme(out Guid current) == ErrorSuccess
            ? GuidToPowerMode(current)
            : PowerMode.Balanced;

    public bool SetMode(PowerMode mode) =>
        NativeMethods.PowerSetActiveOverlayScheme(PowerModeToGuid(mode)) == ErrorSuccess;

    /// <summary>Balanced goes to best power efficiency, any other mode goes to Balanced. Returns the destination even if setting fails.</summary>
    public PowerMode Toggle()
    {
        PowerMode next = GetCurrent() == PowerMode.Balanced
            ? PowerMode.BestPowerEfficiency
            : PowerMode.Balanced;
        SetMode(next);
        return next;
    }

    private static Guid PowerModeToGuid(PowerMode mode) => mode switch
    {
        PowerMode.BestPowerEfficiency => NativeConstants.GuidPowerOverlayBestPowerEfficiency,
        PowerMode.Balanced => NativeConstants.GuidPowerOverlayBalanced,
        PowerMode.BestPerformance => NativeConstants.GuidPowerOverlayBestPerformance,
        _ => NativeConstants.GuidPowerOverlayBalanced,
    };

    private static PowerMode GuidToPowerMode(Guid guid)
    {
        if (guid == NativeConstants.GuidPowerOverlayBestPowerEfficiency)
        {
            return PowerMode.BestPowerEfficiency;
        }

        if (guid == NativeConstants.GuidPowerOverlayBestPerformance)
        {
            return PowerMode.BestPerformance;
        }

        return PowerMode.Balanced;
    }
}
