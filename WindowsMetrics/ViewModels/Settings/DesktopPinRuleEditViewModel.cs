using CommunityToolkit.Mvvm.ComponentModel;
using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Models.Localization;

namespace WindowsMetrics.ViewModels.Settings;

/// <summary>The show-on-all-desktops rule dialog.</summary>
public sealed partial class DesktopPinRuleEditViewModel : ObservableObject
{
    private readonly IReadOnlyList<string> _otherNames;
    private IReadOnlyList<string> ProcessNames { get; }

    public DesktopPinRuleEditViewModel(
        DesktopPinRule? existing, IReadOnlyList<string> otherNames, IReadOnlyList<string> processNames)
    {
        _otherNames = otherNames;
        ProcessNames = processNames;
        DesktopPinRule source = existing ?? new DesktopPinRule();
        ProcessName = source.ProcessName;
        IsEnabled = source.IsEnabled;
    }

    /// <summary>The rule after <see cref="TryAccept"/> succeeded.</summary>
    public DesktopPinRule? Result { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Suggestions), nameof(HasSuggestions))]
    public partial string ProcessName { get; set; }

    public IReadOnlyList<string> Suggestions => PriorityRuleEditViewModel.Suggest(ProcessNames, ProcessName);

    public bool HasSuggestions => Suggestions.Count > 0;

    [ObservableProperty]
    public partial bool IsEnabled { get; set; }

    public bool TryAccept(out string? error)
    {
        error = DesktopPinRuleValidator.Validate(ProcessName, _otherNames) switch
        {
            DesktopPinRuleError.None => null,
            DesktopPinRuleError.EmptyName => UiStrings.Common_ProcessNameRequired,
            DesktopPinRuleError.DuplicateName => UiStrings.DesktopPinEdit_DuplicateName,
            _ => UiStrings.DesktopPinEdit_UnsupportedProcess,
        };
        if (error is not null)
        {
            return false;
        }
        Result = new DesktopPinRule { ProcessName = ProcessName, IsEnabled = IsEnabled };
        return true;
    }
}
