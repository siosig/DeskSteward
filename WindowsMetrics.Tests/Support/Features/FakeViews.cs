using WindowsMetrics.Models.Overlays;
using WindowsMetrics.Models.Power;
using WindowsMetrics.Services.Abstractions.Overlays;

namespace WindowsMetrics.Tests.Support.Features;

using Point = System.Drawing.Point;

/// <summary>Records the calls made to the fake views in order.</summary>
internal sealed class CallLog
{
    public List<string> Calls { get; } = [];

    public void Add(string call) => Calls.Add(call);
}

internal sealed class FakeIndicatorWindow(CallLog log) : IIndicatorWindow
{
    public void ApplySettings(MouseCursorIndicatorSettings settings) => log.Add("indicator.ApplySettings");

    public void SetPowerMode(PowerMode mode) => log.Add($"indicator.SetPowerMode({mode})");

    public void SetText(string? imeOnText) => log.Add($"indicator.SetText({imeOnText})");

    public void MoveTo(Point cursorScreenPosition) => log.Add($"indicator.MoveTo({cursorScreenPosition.X},{cursorScreenPosition.Y})");

    public void Show() => log.Add("indicator.Show");

    public void Hide() => log.Add("indicator.Hide");
}

internal sealed class FakeBackgroundImageWindow(CallLog log) : IBackgroundImageWindow
{
    public bool? ControlKey { get; private set; }

    public event Action? ControlKeyStateStale;

    public event Action<BackgroundImagePosition>? PositionCommitted;

    public void NotifyControlKey(bool isDown) => ControlKey = isDown;

    public void Commit(BackgroundImagePosition position) => PositionCommitted?.Invoke(position);

    public void RaiseStale() => ControlKeyStateStale?.Invoke();

    public void ApplySettings(BackgroundImageSettings settings) => log.Add("background.ApplySettings");

    public void Show() => log.Add("background.Show");

    public void Hide() => log.Add("background.Hide");
}
