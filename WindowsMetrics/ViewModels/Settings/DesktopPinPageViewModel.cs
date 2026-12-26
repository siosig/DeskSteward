using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.Services.Abstractions.Features;

namespace WindowsMetrics.ViewModels.Settings;

public sealed partial class DesktopPinRow(string processName, string enabled) : ObservableObject
{
    public string ProcessName { get; } = processName;

    public string Enabled { get; } = enabled;

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsFailed { get; set; }
}

/// <summary>The All desktops tab: the switch, the rules and their state.</summary>
public sealed partial class DesktopPinPageViewModel(IFeatureHost host, ISettingsDialogs dialogs)
    : ListPageViewModel<DesktopPinRule, DesktopPinRow>
{
    private const string NoStatus = "—";
    private IReadOnlyList<string> _processNames = [];

    /// <summary>Why Explorer cannot be used; empty while it can.</summary>
    [ObservableProperty]
    public partial string AvailabilityText { get; private set; } = string.Empty;

    protected override int MaxItems => FeatureLimits.MaxDesktopPinRules;

    public override void Load(FeatureSettings snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        IsFeatureEnabled = snapshot.Features.DesktopPins;
        ResetItems(snapshot.DesktopPinRules.Select(rule => rule.Clone()));
        UpdateStatus();
        _ = LoadProcessNamesAsync();
    }

    public override Action<FeatureSettings> CaptureEdit()
    {
        bool isEnabled = IsFeatureEnabled;
        DesktopPinRule[] rules = [.. Items.Select(rule => rule.Clone())];
        return settings =>
        {
            settings.Features.DesktopPins = isEnabled;
            settings.DesktopPinRules = [.. rules.Select(rule => rule.Clone())];
        };
    }

    /// <summary>Updates the status column and the reason in place. Call on the UI thread.</summary>
    public void UpdateStatus()
    {
        DesktopPinStatusSnapshot snapshot = host.DesktopPinStatus;
        for (int i = 0; i < Math.Min(Rows.Count, Items.Count); i++)
        {
            Apply(Rows[i], Items[i], snapshot);
        }

        string? format = snapshot.Availability switch
        {
            DesktopPinAvailability.Disconnected => UiStrings.DesktopPin_Disconnected,
            DesktopPinAvailability.Unsupported => UiStrings.DesktopPin_Unsupported,
            _ => null,
        };
        AvailabilityText = format is null ? string.Empty : Format(format, snapshot.AvailabilityHResult);
    }

    protected override DesktopPinRule? CreateItem() =>
        dialogs.EditDesktopPinRule(null, [.. Items.Select(r => r.ProcessName)], _processNames);

    protected override DesktopPinRule? EditItem(DesktopPinRule existing) =>
        dialogs.EditDesktopPinRule(
            existing,
            [.. Items.Where(r => !ReferenceEquals(r, existing)).Select(r => r.ProcessName)],
            _processNames);

    protected override DesktopPinRow ToRow(DesktopPinRule item)
    {
        var row = new DesktopPinRow(item.ProcessName, item.IsEnabled ? "○" : string.Empty);
        Apply(row, item, host.DesktopPinStatus);
        return row;
    }

    protected override void OnLimitReached() => dialogs.ShowMessage(UiStrings.DesktopPin_LimitReached);

    private static void Apply(DesktopPinRow row, DesktopPinRule rule, DesktopPinStatusSnapshot snapshot)
    {
        DesktopPinRuleStatus status = snapshot.GetRuleStatus(rule.NormalizedProcessName());
        row.Status = !rule.IsEnabled ? NoStatus : status.State switch
        {
            DesktopPinRuleState.Applied => UiStrings.DesktopPin_Applied,
            DesktopPinRuleState.Failed => Format(UiStrings.DesktopPin_Failed, status.HResult),
            _ => UiStrings.DesktopPin_NotApplied,
        };
        row.IsFailed = rule.IsEnabled && status.State == DesktopPinRuleState.Failed;
    }

    private static string Format(string format, int hresult) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(format), hresult);

    private async Task LoadProcessNamesAsync() => _processNames = await host.GetRunningProcessNamesAsync();
}
