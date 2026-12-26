using System.Globalization;
using System.Text;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.Models.Power;
using WindowsMetrics.Services.Abstractions.Overlays;
using WindowsMetrics.Services.Abstractions.Power;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Services.Power;

/// <summary>Changing, backing up and restoring the power mode, and reflecting it on the indicator.</summary>
public sealed class PowerModeController(
    IPowerModeService power,
    PowerModeBackup backup,
    IIndicatorWindow indicator,
    Func<bool> isIndicatorEnabled,
    Action<string> notify)
{
    private static readonly CompositeFormat PowerModeBalloonFormat = CompositeFormat.Parse(UiStrings.PowerMode_Balloon);

    public PowerMode Current => power.GetCurrent();

    /// <summary>Restores a backup left by a previous abnormal termination. The screen is updated by the caller's startup procedure.</summary>
    public void RestoreOnStartup()
    {
        if (backup.TryLoad(out PowerMode mode))
        {
            power.SetMode(mode);
            backup.Delete();
            FeatureLog.Power.Information("Restored power mode from backup: {Mode}", mode);
        }
    }

    public void Set(PowerMode mode)
    {
        backup.Save(power.GetCurrent());
        power.SetMode(mode);
        RefreshIndicatorColor();
    }

    public void ToggleAndNotify()
    {
        backup.Save(power.GetCurrent());
        PowerMode next = power.Toggle();
        RefreshIndicatorColor();
        notify(string.Format(CultureInfo.CurrentCulture, PowerModeBalloonFormat, PowerModeNames.GetDisplayName(next)));
    }

    public void RestoreBackup()
    {
        if (backup.TryLoad(out PowerMode mode))
        {
            power.SetMode(mode);
            backup.Delete();
            RefreshIndicatorColor();
        }
    }

    public void RefreshIndicatorColor()
    {
        if (isIndicatorEnabled())
        {
            indicator.SetPowerMode(power.GetCurrent());
        }
    }
}
