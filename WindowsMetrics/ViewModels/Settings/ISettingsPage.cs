using WindowsMetrics.Models.Features;

namespace WindowsMetrics.ViewModels.Settings;

public interface ISettingsPage
{
    void Load(FeatureSettings snapshot);

    /// <summary>Copies the values on the UI thread and returns an edit the feature thread can run.</summary>
    Action<FeatureSettings> CaptureEdit();
}
