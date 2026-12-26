using CommunityToolkit.Mvvm.ComponentModel;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.Models.Priority;

namespace WindowsMetrics.ViewModels.Settings;

/// <summary>The priority rule dialog.</summary>
public sealed partial class PriorityRuleEditViewModel : ObservableObject
{
    private const int MaxSuggestions = 20;
    private IReadOnlyList<string> ProcessNames { get; }

    public PriorityRuleEditViewModel(ProcessPriorityRule? existing, IReadOnlyList<string> processNames)
    {
        ProcessNames = processNames;
        ProcessPriorityRule source = existing ?? new ProcessPriorityRule();
        ProcessName = source.ProcessName;
        Priority = source.TargetPriority;
        IsEnabled = source.IsEnabled;
        UseECoreOnly = source.UseECoreOnly;
        MaxBackoffExponent = source.ValidatedMaxBackoffExponent();
    }

    /// <summary>The rule after <see cref="TryAccept"/> succeeded.</summary>
    public ProcessPriorityRule? Result { get; private set; }

    public IReadOnlyList<PriorityLevel> Priorities { get; } = Enum.GetValues<PriorityLevel>();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Suggestions), nameof(HasSuggestions))]
    public partial string ProcessName { get; set; }

    public IReadOnlyList<string> Suggestions => Suggest(ProcessNames, ProcessName);

    public bool HasSuggestions => Suggestions.Count > 0;

    [ObservableProperty]
    public partial PriorityLevel Priority { get; set; }

    [ObservableProperty]
    public partial bool IsEnabled { get; set; }

    [ObservableProperty]
    public partial bool UseECoreOnly { get; set; }

    [ObservableProperty]
    public partial double MaxBackoffExponent { get; set; }

    public bool TryAccept(out string? error)
    {
        var rule = new ProcessPriorityRule
        {
            ProcessName = ProcessName,
            TargetPriority = Priority,
            IsEnabled = IsEnabled,
            UseECoreOnly = UseECoreOnly,
            MaxBackoffExponent = (int)Math.Round(MaxBackoffExponent),
        };
        if (!rule.IsValid())
        {
            error = UiStrings.Common_ProcessNameRequired;
            return false;
        }
        Result = rule;
        error = null;
        return true;
    }

    internal static IReadOnlyList<string> Suggest(IReadOnlyList<string> names, string prefix) =>
        prefix.Length == 0
            ? []
            : [.. names.Where(n => n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).Take(MaxSuggestions)];
}
