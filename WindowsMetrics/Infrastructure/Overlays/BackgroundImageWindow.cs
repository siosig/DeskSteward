using System.Diagnostics;
using System.Runtime.InteropServices;
using WindowsMetrics.Infrastructure.Interop;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Overlays;
using WindowsMetrics.Models.Screens;
using WindowsMetrics.Services.Abstractions.Overlays;
using WindowsMetrics.Services.Abstractions.Screens;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Infrastructure.Overlays;

using Point = System.Drawing.Point;

/// <summary>
/// Window that shows the background image bottom-most and click-through while the IME is ON, and can be dragged
/// with Ctrl. The caller decides whether to show it.
/// </summary>
public sealed class BackgroundImageWindow(IDisplayInfo displays) : LayeredWindow, IBackgroundImageWindow
{
    // Window-internal message for the Ctrl key state.
    // https://learn.microsoft.com/windows/win32/winmsg/wm-app
    private const int WM_APP_CONTROL_KEY = NativeConstants.WM_APP + 0x10;
    // Window-internal message that schedules re-enabling after a modal display disabled the window.
    private const int WM_APP_REENABLE = NativeConstants.WM_APP + 0x11;

    private Bitmap? _bitmap;
    private Rectangle _lastRect;
    // Effective DPI of the display target monitor; a drag reloads the image when it crosses to another DPI.
    private uint _renderDpi;
    private string? _loadedImagePath;
    private BackgroundImageSettings _settings = new();

    private readonly IDisplayInfo _displays = displays;
    private readonly DragSession _drag = new();
    // The grabbable state last applied, to avoid needless SetWindowLongPtrW/SetWindowPos calls.
    private bool _currentGrabbable;

    // Set when Relayout() is called during a drag; consumed right after commit or cancel.
    private bool _relayoutPending;

    /// <inheritdoc/>
    protected override bool BottomMost => true;

    /// <summary>
    /// Posts the pressed state of the Ctrl key to the UI thread. Does nothing without a window handle.
    /// </summary>
    public void NotifyControlKey(bool isDown)
    {
        if (Handle != 0)
        {
            NativeMethods.PostMessageW(Handle, WM_APP_CONTROL_KEY, (nuint)(isDown ? 1 : 0), 0);
        }
    }

    /// <summary>Raised when a missed Ctrl release is detected.</summary>
    public event Action? ControlKeyStateStale;

    /// <summary>Raised when committing a drag has determined the drop position.</summary>
    public event Action<BackgroundImagePosition>? PositionCommitted;

    /// <summary>Applies the size, opacity, image and position, and redraws.</summary>
    public void ApplySettings(BackgroundImageSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        Relayout();
    }

    /// <summary>Shows with the latest layout. Does nothing if already shown.</summary>
    public override void Show()
    {
        if (IsShown)
        {
            return;
        }
        Relayout();
        base.Show();
        PinToBottom();
        ApplyHitTestMode();
    }

    /// <summary>
    /// Hides the window. A drag is committed at the current position and a press is canceled first. The window
    /// always returns to click-through.
    /// </summary>
    public override void Hide()
    {
        if (_drag.IsActive)
        {
            CommitOrCancelDrag(releaseCapture: true);
        }
        base.Hide();
        ApplyHitTestMode();
    }

    // Decodes the image again only when the physical size or the image path changes, because decoding is costly.
    /// <inheritdoc/>
    protected override void Relayout()
    {
        EnsureHandleCreated();

        if (_drag.IsActive)
        {
            // Deferred so that the position and size during the drag are not disrupted.
            _drag.UpdateMonitors(_displays.GetMonitors());
            _relayoutPending = true;
            return;
        }

        int logicalSize = LogicalSize();

        var stopwatch = Stopwatch.StartNew();

        // Resolve DevicePath only when there is a remembered position, to avoid additional API calls otherwise.
        bool includeDevicePath = _settings.Position is not null;
        IReadOnlyList<MonitorInfo> monitors = _displays.GetMonitors(includeDevicePath);
        BackgroundImagePlacement.PlacementResult? placement = BackgroundImagePlacement.Resolve(
            monitors, _settings.Position, logicalSize, BackgroundImageLayout.DefaultLogicalMargin);
        if (placement is null)
        {
            // Retried on the next trigger (WM_DISPLAYCHANGE etc.).
            FeatureLog.Display.Warning("BackgroundImageWindow.Relayout: failed to get monitor information. Keeping the latest rectangle.");
            return;
        }
        Rectangle rect = placement.Rect;

        // Baseline for detecting a DPI crossing during a drag.
        _renderDpi = placement.Monitor.DpiX == 0 ? 96 : placement.Monitor.DpiX;

        bool sourceChanged = _bitmap is null || _bitmap.Width != rect.Width || _bitmap.Height != rect.Height
            || _loadedImagePath != _settings.ImagePath;
        if (sourceChanged)
        {
            Bitmap? decoded = BackgroundImageSource.Load(_settings.ImagePath, rect.Width, rect.Height);
            if (decoded is not null)
            {
                ReplaceBitmap(decoded, rect);
            }
            // On decode failure the existing bitmap is kept and the next Relayout() retries.
        }
        else if (_bitmap is not null)
        {
            // Only the opacity or position changed: present again without decoding.
            Present(_bitmap, new Point(rect.X, rect.Y), ComputeAlpha());
        }

        _lastRect = rect;
        // UpdateLayeredWindow does not change the Z order, so settle position and Z order explicitly.
        PinToBottom();

        if (placement.UsedPrimaryFallback)
        {
            // The remembered position is not rewritten, so that it applies again when the monitor is reconnected.
            FeatureLog.Display.Debug("BackgroundImageWindow.Relayout: the monitor it was placed on was not found; showing on the primary.");
        }
        FeatureLog.Display.Debug("BackgroundImageWindow.Relayout: elapsed time {ElapsedMs} ms", stopwatch.Elapsed.TotalMilliseconds);
    }

    private int LogicalSize()
    {
        double clampedSize = Math.Clamp(_settings.Size, FeatureLimits.BackgroundImageMinSize, FeatureLimits.BackgroundImageMaxSize);
        return (int)Math.Round(clampedSize);
    }

    // Same formula as the cursor indicator, so that the same number gives the same density.
    private byte ComputeAlpha()
    {
        double clampedOpacity = Math.Clamp(_settings.Opacity, 0.1, 1.0);
        return (byte)Math.Clamp((int)Math.Round(clampedOpacity * 255.0), 0, 255);
    }

    // Replaces the displayed image and disposes of the old one.
    private void ReplaceBitmap(Bitmap bitmap, Rectangle rect)
    {
        _bitmap?.Dispose();
        _bitmap = bitmap;
        _loadedImagePath = _settings.ImagePath;
        Present(bitmap, rect.Location, ComputeAlpha());
    }

    private void PinToBottom()
    {
        if (Handle == 0)
        {
            return;
        }
        NativeMethods.SetWindowPos(
            Handle, NativeConstants.HWND_BOTTOM, _lastRect.X, _lastRect.Y, 0, 0,
            NativeConstants.SWP_NOACTIVATE | NativeConstants.SWP_NOSIZE);
    }

    private void MoveOnly(Rectangle rect) =>
        NativeMethods.SetWindowPos(
            Handle, 0, rect.X, rect.Y, 0, 0,
            NativeConstants.SWP_NOSIZE | NativeConstants.SWP_NOZORDER | NativeConstants.SWP_NOACTIVATE);

    // Shown, and either Ctrl is pressed or a press/drag is in progress (which lasts until the button is released).
    private bool ShouldBeGrabbable { get => IsShown && (field || _drag.IsActive); set; }

    // Matches WS_EX_TRANSPARENT to ShouldBeGrabbable. WS_EX_LAYERED stays (pixels with alpha 0 remain ungrabbable).
    // Applying the style change needs SetWindowPos with SWP_FRAMECHANGED.
    // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowlongptrw
    // https://learn.microsoft.com/windows/win32/winmsg/window-features#layered-windows
    private void ApplyHitTestMode()
    {
        bool target = ShouldBeGrabbable;
        if (target == _currentGrabbable || Handle == 0)
        {
            return;
        }
        int ex = NativeMethods.GetWindowLongPtrW(Handle, NativeConstants.GWL_EXSTYLE);
        ex = target ? (ex & ~NativeConstants.WS_EX_TRANSPARENT) : (ex | NativeConstants.WS_EX_TRANSPARENT);
        nint result = NativeMethods.SetWindowLongPtrW(Handle, NativeConstants.GWL_EXSTYLE, ex);
        // 0 can also be a valid previous value, so check the last error too.
        if (result == 0 && Marshal.GetLastPInvokeError() != 0)
        {
            // _currentGrabbable is not updated, so the next evaluation retries.
            FeatureLog.Display.Warning("BackgroundImageWindow.ApplyHitTestMode: SetWindowLongPtrW failed.");
            return;
        }
        NativeMethods.SetWindowPos(
            Handle, 0, 0, 0, 0, 0,
            NativeConstants.SWP_NOMOVE | NativeConstants.SWP_NOSIZE | NativeConstants.SWP_NOZORDER
                | NativeConstants.SWP_NOACTIVATE | NativeConstants.SWP_FRAMECHANGED);
        _currentGrabbable = target;
    }

    // Recovery from a missed Ctrl release (screen lock, another hook swallowing the key-up, etc.).
    private void HandleStaleControlKey()
    {
        ShouldBeGrabbable = false;
        ApplyHitTestMode();
        ControlKeyStateStale?.Invoke();
    }

    // Start of a press with Ctrl: records the start state and takes mouse capture.
    private void BeginPress()
    {
        NativeMethods.GetCursorPos(out POINT cursor);
        _drag.Begin(new Point(cursor.X, cursor.Y), _lastRect, _displays.GetMonitors());
        NativeMethods.SetCapture(Handle);
        ApplyHitTestMode();
    }

    // Follows the pointer. Crossing into a monitor with another DPI reloads the image at that monitor's size.
    private void ContinueDrag()
    {
        NativeMethods.GetCursorPos(out POINT cursorPoint);
        var cursor = new Point(cursorPoint.X, cursorPoint.Y);

        int cxDrag = NativeMethods.GetSystemMetrics(NativeConstants.SM_CXDRAG);
        int cyDrag = NativeMethods.GetSystemMetrics(NativeConstants.SM_CYDRAG);
        if (_drag.Move(cursor, cxDrag, cyDrag) is not { } move)
        {
            return;
        }
        Rectangle rect = move.Rect;

        // Present() applies position and size at once, so the move-only call is made only without a resize.
        if (move.Monitor is { } monitor && TryRescale(monitor, cursor, rect) is { } rescaled)
        {
            rect = rescaled;
        }
        else
        {
            MoveOnly(rect);
        }
        _lastRect = rect;
    }

    // Returns the new rectangle when the image was reloaded for the DPI of the monitor, otherwise null.
    private Rectangle? TryRescale(MonitorInfo monitor, Point cursor, Rectangle rect)
    {
        uint monitorDpi = monitor.DpiX == 0 ? 96 : monitor.DpiX;
        if (monitorDpi == _renderDpi)
        {
            return null;
        }

        int newSize = BackgroundImagePlacement.SizeFor(monitor, LogicalSize());
        Bitmap? bitmap = BackgroundImageSource.Load(_settings.ImagePath, newSize, newSize);
        if (bitmap is null)
        {
            FeatureLog.Display.Warning("BackgroundImageWindow: reload during drag failed. Continuing to move with the old bitmap and size.");
            return null;
        }

        Rectangle rescaled = BackgroundImagePlacement.RescaleAroundGrabPoint(rect, cursor, newSize);
        ReplaceBitmap(bitmap, rescaled);
        _renderDpi = monitorDpi;
        // From now on, translate relative to this point.
        _drag.Rebase(cursor, rescaled);
        return rescaled;
    }

    // Commits a drag or cancels a press. The phase returns to None before ReleaseCapture, so that the resulting
    // WM_CAPTURECHANGED is ignored.
    private void CommitOrCancelDrag(bool releaseCapture)
    {
        bool wasDragging = _drag.End();
        if (releaseCapture)
        {
            NativeMethods.ReleaseCapture();
        }

        if (wasDragging)
        {
            CommitPosition();
        }

        ApplyHitTestMode();
        if (_relayoutPending)
        {
            _relayoutPending = false;
            Relayout();
        }
    }

    // Snaps the dropped rectangle and notifies the position to remember.
    private void CommitPosition()
    {
        IReadOnlyList<MonitorInfo> monitors = _displays.GetMonitors(includeDevicePath: true);
        BackgroundImagePlacement.CommitResult? result = BackgroundImagePlacement.Commit(monitors, _lastRect);
        if (result is null)
        {
            FeatureLog.Display.Warning("BackgroundImageWindow: could not get monitor information when committing the drop. The position is not remembered.");
            return;
        }

        ApplyCommittedRect(result.Rect);
        _lastRect = result.Rect;
        _renderDpi = result.Monitor.DpiX == 0 ? 96 : result.Monitor.DpiX;
        FeatureLog.Display.Information(
            "BackgroundImageWindow: position committed. monitorId={MonitorId} anchor={Anchor} offsetX={OffsetX} offsetY={OffsetY}",
            result.Position.MonitorId, result.Position.Anchor, result.Position.OffsetX, result.Position.OffsetY);
        PositionCommitted?.Invoke(result.Position);
    }

    private void ApplyCommittedRect(Rectangle rect)
    {
        if (rect.Width != _lastRect.Width || rect.Height != _lastRect.Height)
        {
            // Snapping changed the size (e.g. shrunk to fit the work area), so decode again.
            Bitmap? bitmap = BackgroundImageSource.Load(_settings.ImagePath, rect.Width, rect.Height);
            if (bitmap is not null)
            {
                ReplaceBitmap(bitmap, rect);
            }
            else
            {
                FeatureLog.Display.Warning("BackgroundImageWindow: reload on commit failed. Applying only the position with the existing bitmap.");
                MoveOnly(rect);
            }
        }
        else if (rect != _lastRect)
        {
            MoveOnly(rect);
        }
    }

    /// <inheritdoc/>
    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case WM_APP_CONTROL_KEY:
                ShouldBeGrabbable = m.WParam != 0;
                ApplyHitTestMode();
                return;

            case NativeConstants.WM_MOUSEACTIVATE:
                // Suppress activation. https://learn.microsoft.com/windows/win32/inputdev/wm-mouseactivate
                m.Result = NativeConstants.MA_NOACTIVATE;
                return;

            case NativeConstants.WM_SETCURSOR when OnSetCursor(ref m):
                return;

            case (int)NativeConstants.WM_LBUTTONDOWN:
            case NativeConstants.WM_LBUTTONDBLCLK:
                OnButtonDown(ref m);
                return;

            case NativeConstants.WM_MOUSEMOVE:
                OnMouseMove(ref m);
                return;

            case NativeConstants.WM_LBUTTONUP when _drag.IsActive:
                CommitOrCancelDrag(releaseCapture: true);
                return;

            case NativeConstants.WM_CAPTURECHANGED when _drag.IsActive && m.LParam != Handle:
                // No ReleaseCapture, to avoid re-entry.
                CommitOrCancelDrag(releaseCapture: false);
                return;

            // Form.ShowDialog() disables all top-level windows of the UI thread. To stay draggable while the
            // settings screen is open, re-enable asynchronously (calling EnableWindow here would re-enter).
            case NativeConstants.WM_ENABLE when m.WParam == 0:
                NativeMethods.PostMessageW(Handle, WM_APP_REENABLE, 0, 0);
                break;

            case WM_APP_REENABLE:
                NativeMethods.EnableWindow(Handle, true);
                return;
        }
        base.WndProc(ref m);
    }

    private static bool IsControlPressed() =>
        (NativeMethods.GetAsyncKeyState(NativeConstants.VK_CONTROL) & 0x8000) != 0;

    // Returns true when the message is handled.
    // https://learn.microsoft.com/windows/win32/menurc/wm-setcursor
    private bool OnSetCursor(ref Message m)
    {
        // LOWORD(lParam) is the hit test result.
        int hitTest = unchecked((short)(long)m.LParam);
        if (hitTest != NativeConstants.HTCLIENT)
        {
            return false;
        }
        if (!_drag.IsActive && !IsControlPressed())
        {
            HandleStaleControlKey();
            return false;
        }
        NativeMethods.SetCursor(NativeMethods.LoadCursorW(0, NativeConstants.IDC_SIZEALL));
        m.Result = 1;
        return true;
    }

    private void OnButtonDown(ref Message m)
    {
        if (_drag.IsActive)
        {
            return;
        }
        if (!IsControlPressed())
        {
            HandleStaleControlKey();
            base.WndProc(ref m);
            return;
        }
        BeginPress();
    }

    private void OnMouseMove(ref Message m)
    {
        if (!_drag.IsActive)
        {
            if (!IsControlPressed())
            {
                HandleStaleControlKey();
            }
            base.WndProc(ref m);
        }
        else if (((int)m.WParam & NativeConstants.MK_LBUTTON) == 0)
        {
            CommitOrCancelDrag(releaseCapture: true);
        }
        else
        {
            ContinueDrag();
        }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && _drag.IsActive)
        {
            // Cancel only: a position is not committed when exiting during a drag.
            _drag.End();
            NativeMethods.ReleaseCapture();
        }
        if (disposing)
        {
            _bitmap?.Dispose();
            _bitmap = null;
        }
        base.Dispose(disposing);
    }
}
