using Serilog.Events;
using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Services.Abstractions.DesktopPins;
using WindowsMetrics.Services.Diagnostics;

namespace WindowsMetrics.Services.DesktopPins;

public enum DesktopPinOutcome
{
    Completed,
    RetryLater,
}

/// <summary>
/// Decides when to apply and remove show on all desktops. Has neither threads nor timers.
/// The caller serializes the calls (only reading <see cref="Status"/> is allowed from any thread).
/// </summary>
public sealed class DesktopPinEngine(IDesktopPinShell shell, DesktopPinRecordStore store)
{
    private readonly IDesktopPinShell _shell = shell;
    private readonly DesktopPinRecordStore _store = store;
    private readonly Dictionary<string, DesktopPinRuleStatus> _ruleStatuses = [with(StringComparer.OrdinalIgnoreCase)];
    private readonly Dictionary<string, int> _loggedApplyFailures = [with(StringComparer.OrdinalIgnoreCase)];
    private readonly Dictionary<DesktopPinRecord, int> _loggedReleaseFailures = [];
    private DesktopPinAvailability _availability = DesktopPinAvailability.Unknown;
    private int _availabilityHResult;
    // HRESULT for which a call reported not supported. While it is non-zero, a successful connection alone does not make it available again.
    private int _unsupportedCallHResult;
    private volatile DesktopPinStatusSnapshot _status = DesktopPinStatusSnapshot.Initial;

    /// <summary>Returns the same reference as long as the content does not change.</summary>
    public DesktopPinStatusSnapshot Status => _status;

    public void Probe() => TryConnect(out _);

    public DesktopPinOutcome EvaluateForeground(DesktopPinRuleSet rules, nint hwnd, string processName, bool isFinalAttempt)
    {
        string name = CppTrim.StripExeAndTrim(processName);
        if (!rules.IsEnabled(name))
        {
            return DesktopPinOutcome.Completed;
        }

        // On disconnection (such as an Explorer restart), reconnect only once and retry.
        for (int pass = 0; ; pass++)
        {
            if (!TryConnect(out _))
            {
                return DesktopPinOutcome.RetryLater;
            }

            int hr = Apply(hwnd, name);
            DesktopPinFailureKind kind = DesktopPinHResults.Classify(hr);
            switch (kind)
            {
                case DesktopPinFailureKind.None:
                    return DesktopPinOutcome.Completed;

                case DesktopPinFailureKind.NoView:
                    FeatureLog.DesktopPin.Debug("no application view: {ProcessName}", name);
                    return DesktopPinOutcome.RetryLater;

                case DesktopPinFailureKind.Disconnected:
                    _shell.Disconnect();
                    if (pass == 0)
                    {
                        continue;
                    }
                    SetAvailability(DesktopPinAvailability.Disconnected, hr);
                    return DesktopPinOutcome.RetryLater;

                case DesktopPinFailureKind.Unsupported:
                    _unsupportedCallHResult = hr;
                    SetAvailability(DesktopPinAvailability.Unsupported, hr);
                    _shell.Disconnect();
                    return DesktopPinOutcome.Completed;

                default:
                    if (!isFinalAttempt)
                    {
                        return DesktopPinOutcome.RetryLater;
                    }
                    SetRuleStatus(name, new DesktopPinRuleStatus(DesktopPinRuleState.Failed, hr));
                    if (IsNewFailure(_loggedApplyFailures, name, hr))
                    {
                        FeatureLog.DesktopPin.Warning("failed to pin: {ProcessName} hr={HResult}", name, Format(hr));
                    }
                    return DesktopPinOutcome.Completed;
            }
        }
    }

    /// <summary>Applies to open windows in bulk. Recording failures and retrying are left to the foreground switch side.</summary>
    public void ApplyToWindows(DesktopPinRuleSet rules, IReadOnlyList<(nint Hwnd, string ProcessName)> windows)
    {
        foreach ((nint hwnd, string processName) in windows)
        {
            EvaluateForeground(rules, hwnd, processName, isFinalAttempt: false);
            if (_availability == DesktopPinAvailability.Unsupported)
            {
                return;
            }
        }
    }

    /// <summary>Removes what was applied for rules that are no longer enabled. Returns true if removals are still pending.</summary>
    public bool ReleaseOrphans(DesktopPinRuleSet rules)
    {
        RemoveDisabledStatuses(rules);

        var targets = _store.Records.Where(r => !rules.IsEnabled(r.ProcessName)).ToList();
        bool pending = false;
        foreach (DesktopPinRecord record in targets)
        {
            // Do not remove while an enabled rule uses the same app.
            bool shared = record.Window == 0 && _store.Records.Any(o => o.Window == 0 && rules.IsEnabled(o.ProcessName)
                && string.Equals(o.AppUserModelId, record.AppUserModelId, StringComparison.Ordinal));
            if (shared)
            {
                _store.Remove(record);
                continue;
            }

            int hr = Release(record);
            if (hr >= 0)
            {
                _store.Remove(record);
                _loggedReleaseFailures.Remove(record);
                continue;
            }

            pending = true;
            if (IsNewFailure(_loggedReleaseFailures, record, hr))
            {
                FeatureLog.DesktopPin.Warning("failed to unpin: {ProcessName} hr={HResult}", record.ProcessName, Format(hr));
            }
        }

        _store.Save();
        return pending;
    }

    private static string Format(int hr) => $"0x{hr:X8}";

    private static bool IsNewFailure<TKey>(Dictionary<TKey, int> logged, TKey key, int hr) where TKey : notnull
    {
        if (logged.TryGetValue(key, out int previous) && previous == hr)
        {
            return false;
        }
        logged[key] = hr;
        return true;
    }

    private bool TryConnect(out int hr)
    {
        hr = _shell.Connect(out DesktopPinConnectStage stage);
        if (hr >= 0)
        {
            if (_unsupportedCallHResult == 0)
            {
                SetAvailability(DesktopPinAvailability.Available, 0);
            }
            return true;
        }

        bool disconnected = stage == DesktopPinConnectStage.Activate
            || DesktopPinHResults.Classify(hr) == DesktopPinFailureKind.Disconnected;
        SetAvailability(disconnected ? DesktopPinAvailability.Disconnected : DesktopPinAvailability.Unsupported, hr);
        return false;
    }

    /// <summary>Applies to the foreground window while connected, and returns the HRESULT.</summary>
    private int Apply(nint hwnd, string name)
    {
        int hr = _shell.GetAppUserModelId(hwnd, out string? appId);
        if (hr == DesktopPinHResults.AppIdNotFound)
        {
            return ApplyToWindow(hwnd, name);
        }
        if (hr < 0)
        {
            return hr;
        }
        if (string.IsNullOrEmpty(appId))
        {
            return DesktopPinHResults.Unexpected;
        }

        hr = _shell.IsAppIdPinned(appId, out bool pinned);
        if (hr < 0)
        {
            return hr;
        }

        if (pinned)
        {
            // An app without a record was set by the user, so it is not recorded (nor removed).
            bool recorded = _store.Records.Any(r => string.Equals(r.AppUserModelId, appId, StringComparison.Ordinal));
            if (recorded && _store.Add(new DesktopPinRecord(name, appId)))
            {
                _store.Save();
            }
        }
        else
        {
            hr = _shell.PinAppId(appId);
            if (hr < 0)
            {
                return hr;
            }
            _store.Add(new DesktopPinRecord(name, appId));
            _store.Save();
            FeatureLog.DesktopPin.Information("pinned to all desktops: {ProcessName}", name);
        }

        return Applied(name);
    }

    /// <summary>Windows without an app ID are applied per window.</summary>
    private int ApplyToWindow(nint hwnd, string name)
    {
        int hr = _shell.IsWindowPinned(hwnd, out bool pinned);
        if (hr >= 0 && !pinned)
        {
            hr = _shell.PinWindow(hwnd);
            if (hr >= 0)
            {
                DropClosedWindowRecords(name);
                _store.Add(new DesktopPinRecord(name, "", hwnd));
                _store.Save();
                FeatureLog.DesktopPin.Information("pinned window to all desktops: {ProcessName}", name);
            }
        }

        return hr < 0 ? hr : Applied(name);
    }

    private void DropClosedWindowRecords(string name)
    {
        var closed = _store.Records
            .Where(r => r.Window != 0
                && string.Equals(r.ProcessName, name, StringComparison.OrdinalIgnoreCase)
                && !_shell.IsWindowOwnedBy((nint)r.Window, r.ProcessName))
            .ToList();
        foreach (DesktopPinRecord record in closed)
        {
            _store.Remove(record);
        }
    }

    private int Applied(string name)
    {
        _loggedApplyFailures.Remove(name);
        MarkCallSucceeded();
        SetRuleStatus(name, new DesktopPinRuleStatus(DesktopPinRuleState.Applied, 0));
        return 0;
    }

    private int Release(DesktopPinRecord record)
    {
        for (int pass = 0; ; pass++)
        {
            if (!TryConnect(out int hr))
            {
                return hr;
            }

            hr = record.Window == 0 ? UnpinApp(record) : UnpinWindow(record);

            if (DesktopPinHResults.Classify(hr) != DesktopPinFailureKind.Disconnected)
            {
                if (hr >= 0)
                {
                    MarkCallSucceeded();
                }
                return hr;
            }

            _shell.Disconnect();
            if (pass > 0)
            {
                SetAvailability(DesktopPinAvailability.Disconnected, hr);
                return hr;
            }
        }
    }

    private int UnpinApp(DesktopPinRecord record)
    {
        int hr = _shell.IsAppIdPinned(record.AppUserModelId, out bool pinned);
        return hr >= 0 && pinned ? LogUnpinned(_shell.UnpinAppId(record.AppUserModelId), record) : hr;
    }

    private int UnpinWindow(DesktopPinRecord record)
    {
        nint hwnd = (nint)record.Window;
        // The handle of a closed window can be reused by another app.
        if (!_shell.IsWindowOwnedBy(hwnd, record.ProcessName))
        {
            return 0;
        }

        int hr = _shell.IsWindowPinned(hwnd, out bool pinned);
        return hr >= 0 && pinned ? LogUnpinned(_shell.UnpinWindow(hwnd), record) : hr;
    }

    private static int LogUnpinned(int hr, DesktopPinRecord record)
    {
        if (hr >= 0)
        {
            FeatureLog.DesktopPin.Information("unpinned from all desktops: {ProcessName}", record.ProcessName);
        }
        return hr;
    }

    private void MarkCallSucceeded()
    {
        _unsupportedCallHResult = 0;
        SetAvailability(DesktopPinAvailability.Available, 0);
    }

    private void SetAvailability(DesktopPinAvailability availability, int hr)
    {
        if (availability == _availability && hr == _availabilityHResult)
        {
            return;
        }

        _availability = availability;
        _availabilityHResult = hr;
        LogEventLevel level = availability == DesktopPinAvailability.Available ? LogEventLevel.Information : LogEventLevel.Warning;
        FeatureLog.DesktopPin.Write(level, "availability: {Availability} hr={HResult}", availability, Format(hr));
        Publish();
    }

    private void SetRuleStatus(string name, DesktopPinRuleStatus status)
    {
        if (_ruleStatuses.TryGetValue(name, out DesktopPinRuleStatus previous) && previous == status)
        {
            return;
        }
        _ruleStatuses[name] = status;
        Publish();
    }

    private void RemoveDisabledStatuses(DesktopPinRuleSet rules)
    {
        var removed = _ruleStatuses.Keys.Where(k => !rules.IsEnabled(k)).ToList();
        foreach (string name in removed)
        {
            _ruleStatuses.Remove(name);
            _loggedApplyFailures.Remove(name);
        }
        if (removed.Count > 0)
        {
            Publish();
        }
    }

    private void Publish() => _status = new DesktopPinStatusSnapshot(_availability, _availabilityHResult, _ruleStatuses);
}
