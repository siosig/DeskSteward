using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Services.Abstractions.Features;

namespace WindowsMetrics.ViewModels.Settings;

public sealed partial class PriorityRow(string processName, string priority, string eCore, string enabled)
    : ObservableObject
{
    public string ProcessName { get; } = processName;

    public string Priority { get; } = priority;

    public string ECore { get; } = eCore;

    public string Enabled { get; } = enabled;

    /// <summary>The rights are not enough to control the process.</summary>
    [ObservableProperty]
    public partial bool IsBlocked { get; set; }
}

/// <summary>The Priority rules tab: the switch, the rules and the polling interval.</summary>
public sealed partial class PriorityPageViewModel(IFeatureHost host, ISettingsDialogs dialogs)
    : ListPageViewModel<ProcessPriorityRule, PriorityRow>
{
    private readonly HashSet<ProcessPriorityRule> _blocked = [];
    private IReadOnlyList<string> _processNames = [];

    [ObservableProperty]
    public partial double PollingIntervalSeconds { get; set; }

    [ObservableProperty]
    public partial string AccessDeniedText { get; private set; } = string.Empty;

    protected override int MaxItems => FeatureLimits.MaxPriorityRules;

    public override void Load(FeatureSettings snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        IsFeatureEnabled = snapshot.Features.ProcessPriority;
        PollingIntervalSeconds = snapshot.PollingIntervalSeconds;
        _blocked.Clear();
        ResetItems(snapshot.ProcessPriorityRules.Select(rule => rule.Clone()));
        UpdateStatus();
        _ = LoadProcessNamesAsync();
        _ = ProbeAsync([.. Items]);
    }

    public override Action<FeatureSettings> CaptureEdit()
    {
        bool isEnabled = IsFeatureEnabled;
        int interval = (int)Math.Round(PollingIntervalSeconds);
        ProcessPriorityRule[] rules = [.. Items.Select(rule => rule.Clone())];
        return settings =>
        {
            settings.Features.ProcessPriority = isEnabled;
            settings.PollingIntervalSeconds = interval;
            settings.ProcessPriorityRules = [.. rules.Select(rule => rule.Clone())];
        };
    }

    /// <summary>Updates the warning about denied access. Call on the UI thread.</summary>
    public void UpdateStatus()
    {
        int count = host.AccessDeniedCount;
        AccessDeniedText = count > 0
            ? string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(UiStrings.Priority_AccessDenied), count)
            : string.Empty;
    }

    protected override ProcessPriorityRule? CreateItem() => Probed(dialogs.EditPriorityRule(null, _processNames));

    protected override ProcessPriorityRule? EditItem(ProcessPriorityRule existing) =>
        Probed(dialogs.EditPriorityRule(existing, _processNames));

    protected override PriorityRow ToRow(ProcessPriorityRule item) =>
        new(item.ProcessName, item.TargetPriority.ToString(), Mark(item.UseECoreOnly), Mark(item.IsEnabled))
        {
            IsBlocked = _blocked.Contains(item),
        };

    protected override void OnLimitReached() => dialogs.ShowMessage(UiStrings.Priority_LimitReached);

    private static string Mark(bool value) => value ? "○" : string.Empty;

    private ProcessPriorityRule? Probed(ProcessPriorityRule? rule)
    {
        if (rule is not null)
        {
            _ = ProbeAsync([rule]);
        }
        return rule;
    }

    private async Task LoadProcessNamesAsync() => _processNames = await host.GetRunningProcessNamesAsync();

    // The host answers true for a rule whose process cannot be controlled.
    private async Task ProbeAsync(IReadOnlyList<ProcessPriorityRule> rules)
    {
        IReadOnlyList<bool> blocked = await host.ProbeRuleAccessibilityAsync(rules);
        for (int i = 0; i < Math.Min(rules.Count, blocked.Count); i++)
        {
            if (blocked[i])
            {
                _blocked.Add(rules[i]);
            }
        }
        for (int i = 0; i < Math.Min(Rows.Count, Items.Count); i++)
        {
            Rows[i].IsBlocked = _blocked.Contains(Items[i]);
        }
    }
}
