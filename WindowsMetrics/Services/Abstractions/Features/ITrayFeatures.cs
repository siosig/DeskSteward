using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Power;

namespace WindowsMetrics.Services.Abstractions.Features;

public interface ITrayFeatures
{
    TrayFeatureState GetTrayState();

    void ToggleIndicator();

    void ToggleBackgroundImage();

    void SetPowerMode(PowerMode mode);

    void RunHotkey(HotkeyEntry entry);

    /// <summary>Raised on any thread. The argument is the message body.</summary>
    event Action<string>? NotificationRequested;
}
