using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Ime;
using WindowsMetrics.Models.Overlays;
using WindowsMetrics.Models.Power;
using WindowsMetrics.Services.Abstractions.Features;
using WindowsMetrics.Services.Abstractions.Ime;
using WindowsMetrics.Services.Abstractions.Input;
using WindowsMetrics.Services.Abstractions.Overlays;
using WindowsMetrics.Services.Ime;
using WindowsMetrics.Services.Overlays;

namespace WindowsMetrics.Services.Features;

using Point = System.Drawing.Point;

/// <summary>
/// The indicator and the background image. Nothing is monitored, hooked or created while both are off.
/// Every member runs on the feature thread.
/// </summary>
public sealed class ImeOverlayFeature : IDisposable
{
    private readonly ImeMonitor _monitor;
    private readonly IMouseTracker _mouse;
    private readonly IKeyboardHook _keyboard;
    private readonly IIndicatorWindow _indicator;
    private readonly IBackgroundImageWindow _background;
    private readonly IPixelImeDetector _pixel;
    private readonly IFeatureDispatcher _dispatcher;
    private readonly OverlayController _controller;

    // What is shown: the settings with a switch turned off when the feature may not run.
    private FeatureSettings _effective = new();
    private bool _started;

    public ImeOverlayFeature(
        ImeMonitor monitor,
        IMouseTracker mouse,
        IKeyboardHook keyboard,
        IIndicatorWindow indicator,
        IBackgroundImageWindow background,
        IPixelImeDetector pixel,
        IFeatureDispatcher dispatcher)
    {
        _monitor = monitor;
        _mouse = mouse;
        _keyboard = keyboard;
        _indicator = indicator;
        _background = background;
        _pixel = pixel;
        _dispatcher = dispatcher;
        _controller = new OverlayController(indicator, background, () => _effective);
    }

    /// <summary>Raised on the feature thread when a dragged background image was dropped.</summary>
    public event Action<BackgroundImagePosition>? PositionCommitted;

    public void Sync(FeatureSettings settings, bool allowed, PowerMode powerMode)
    {
        _effective = settings.Clone();
        _effective.MouseCursorIndicator.IsVisible &= allowed;
        _effective.BackgroundImage.IsVisible &= allowed;
        bool wantIndicator = _effective.MouseCursorIndicator.IsVisible;
        bool wantBackground = _effective.BackgroundImage.IsVisible;

        if (!wantIndicator && !wantBackground)
        {
            Stop();
            return;
        }

        if (!_started)
        {
            _started = true;
            _monitor.ImeStateChanged += OnImeStateChanged;
            _mouse.PositionChanged += OnCursorMoved;
            _background.ControlKeyStateStale += _keyboard.ResetControlKeyState;
            _background.PositionCommitted += OnPositionCommitted;
        }

        if (wantIndicator)
        {
            _indicator.SetPowerMode(powerMode);
            _controller.ApplyIndicatorSettings(_effective);
            _mouse.Start();
        }
        else
        {
            _mouse.StopTracking();
        }

        if (wantBackground)
        {
            _controller.ApplyBackgroundImageSettings(_effective);
            _keyboard.SetControlKeyCallback(_background.NotifyControlKey);
        }
        else
        {
            _keyboard.SetControlKeyCallback(null);
        }

        _monitor.Start();
        _controller.ApplyVisibility(_monitor.CurrentState);
    }

    public void Stop()
    {
        if (!_started)
        {
            return;
        }
        _started = false;

        _monitor.ImeStateChanged -= OnImeStateChanged;
        _mouse.PositionChanged -= OnCursorMoved;
        _background.ControlKeyStateStale -= _keyboard.ResetControlKeyState;
        _background.PositionCommitted -= OnPositionCommitted;

        _keyboard.SetControlKeyCallback(null);
        _mouse.StopTracking();
        _monitor.Stop();
        _indicator.Hide();
        _background.Hide();
        _pixel.ReleaseResources();
    }

    public void Dispose()
    {
        Stop();
        (_indicator as IDisposable)?.Dispose();
        (_background as IDisposable)?.Dispose();
    }

    private void OnImeStateChanged(LanguageInfo info) => _dispatcher.Post(() =>
    {
        if (_started)
        {
            _controller.ApplyVisibility(info);
        }
    });

    private void OnCursorMoved(int x, int y) => _indicator.MoveTo(new Point(x, y));

    private void OnPositionCommitted(BackgroundImagePosition position) => PositionCommitted?.Invoke(position);
}
