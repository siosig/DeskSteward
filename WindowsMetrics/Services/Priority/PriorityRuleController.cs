using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Services.Abstractions.Priority;

namespace WindowsMetrics.Services.Priority;

/// <summary>Pausing and resuming process priority rules, and determining whether they can be controlled.</summary>
public sealed class PriorityRuleController(
    Func<FeatureSettings> settings, Action save, ProcessPriorityMonitor monitor, IProcessPriorityService service)
{
    public void SetRuleEnabled(string processName, bool enabled)
    {
        bool changed = false;
        foreach (ProcessPriorityRule rule in settings().ProcessPriorityRules)
        {
            if (string.Equals(rule.NormalizedProcessName(), processName, StringComparison.OrdinalIgnoreCase))
            {
                rule.IsEnabled = enabled;
                changed = true;
            }
        }
        if (changed)
        {
            SaveAndApply();
        }
    }

    public void PauseAll()
    {
        foreach (ProcessPriorityRule rule in settings().ProcessPriorityRules)
        {
            rule.IsEnabled = false;
        }
        SaveAndApply();
    }

    /// <summary>Returns, per rule, whether it cannot be controlled due to insufficient administrator privileges.</summary>
    public IReadOnlyList<bool> ProbeAccessibility(IReadOnlyList<ProcessPriorityRule> rules)
    {
        List<bool> blocked = [with(rules.Count)];
        foreach (ProcessPriorityRule rule in rules)
        {
            blocked.Add(rule.IsValid() && !service.IsAccessibleForControl(rule.NormalizedProcessName()));
        }
        return blocked;
    }

    private void SaveAndApply()
    {
        save();
        monitor.UpdateRules(settings().ProcessPriorityRules);
    }
}
