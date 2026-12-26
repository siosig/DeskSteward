using DeskSteward.Models.Overlays;
using DeskSteward.Models.Power;

namespace DeskSteward.Services.Abstractions.Overlays;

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
