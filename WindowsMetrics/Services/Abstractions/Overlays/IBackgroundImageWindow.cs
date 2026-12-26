using WindowsMetrics.Models.Overlays;

namespace WindowsMetrics.Services.Abstractions.Overlays;

public interface IBackgroundImageWindow
{
    /// <summary>Safe to call on any thread.</summary>
    void NotifyControlKey(bool isDown);

    /// <summary>Raised when a missed Ctrl release is detected.</summary>
    event Action? ControlKeyStateStale;

    /// <summary>Raised when a drag has been committed.</summary>
    event Action<BackgroundImagePosition>? PositionCommitted;

    void ApplySettings(BackgroundImageSettings settings);

    void Show();

    void Hide();
}
