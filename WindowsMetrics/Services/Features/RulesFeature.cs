using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Services.Abstractions.Features;
using WindowsMetrics.Services.Abstractions.Windows;
using WindowsMetrics.Services.DesktopPins;
using WindowsMetrics.Services.Priority;

namespace WindowsMetrics.Services.Features;

/// <summary>Process priority and show-on-all-desktops rules. Every member runs on the feature thread.</summary>
public sealed class RulesFeature(
    ProcessPriorityMonitor priority, DesktopPinService desktopPins, IForegroundWatcher foreground, IFeatureDispatcher dispatcher)
{
    private IDisposable? _subscription;
    private bool _priorityRunning;
    private bool _desktopPinsStarted;
    private bool _desktopPinsEnabled;

    /// <summary>Raised on any thread.</summary>
    public event Action? DesktopPinStatusChanged;

    public DesktopPinStatusSnapshot DesktopPinStatus => desktopPins.Status;

    public void RequestProbe() => desktopPins.RequestProbe();

    public void Sync(FeatureSettings settings, bool allowed)
    {
        SyncPriority(settings, allowed && settings.Features.ProcessPriority);
        SyncDesktopPins(settings, allowed && settings.Features.DesktopPins);
    }

    public void Stop()
    {
        priority.Stop();
        _priorityRunning = false;
        _subscription?.Dispose();
        _subscription = null;
        if (_desktopPinsStarted)
        {
            desktopPins.StatusChanged -= OnDesktopPinStatusChanged;
            _desktopPinsStarted = false;
        }
        // Applied show-on-all-desktops settings are intentionally left in place.
        desktopPins.Dispose();
    }

    private void SyncPriority(FeatureSettings settings, bool enabled)
    {
        bool wanted = enabled && settings.ProcessPriorityRules.Any(r => r.IsEnabled);
        if (!wanted)
        {
            if (_priorityRunning)
            {
                priority.Stop();
                _priorityRunning = false;
            }
            return;
        }

        // The monitor works on another thread and keys its state by value, so it gets copies.
        ProcessPriorityRule[] rules = [.. settings.ProcessPriorityRules.Select(r => r.Clone())];
        if (_priorityRunning)
        {
            priority.UpdateRules(rules);
            priority.UpdatePollingInterval(settings.PollingIntervalSeconds);
        }
        else
        {
            priority.Start(rules, settings.PollingIntervalSeconds);
            _priorityRunning = true;
        }
    }

    private void SyncDesktopPins(FeatureSettings settings, bool enabled)
    {
        _desktopPinsEnabled = enabled;
        if (enabled)
        {
            if (_desktopPinsStarted)
            {
                desktopPins.UpdateRules(settings.DesktopPinRules);
            }
            else
            {
                _desktopPinsStarted = true;
                desktopPins.StatusChanged += OnDesktopPinStatusChanged;
                desktopPins.Start(settings.DesktopPinRules);
            }
            _subscription ??= foreground.Subscribe(desktopPins.NotifyForegroundChanged);
        }
        else if (_desktopPinsStarted)
        {
            // Releases what this app applied. The subscription stays until nothing is left to release, because
            // records that cannot be removed yet are retried when the foreground changes.
            desktopPins.UpdateRules([]);
        }
    }

    private void OnDesktopPinStatusChanged()
    {
        DesktopPinStatusChanged?.Invoke();
        dispatcher.Post(() =>
        {
            if (!_desktopPinsEnabled && !desktopPins.HasPendingRelease)
            {
                _subscription?.Dispose();
                _subscription = null;
            }
        });
    }
}
