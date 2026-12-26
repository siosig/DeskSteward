using WindowsMetrics.Models.Overlays;
using WindowsMetrics.Models.Power;

namespace WindowsMetrics.Services.Abstractions.Overlays;

using Point = System.Drawing.Point;

public interface IIndicatorWindow
{
    void ApplySettings(MouseCursorIndicatorSettings settings);

    void SetPowerMode(PowerMode mode);

    void SetText(string? imeOnText);

    void MoveTo(Point cursorScreenPosition);

    void Show();

    void Hide();
}
