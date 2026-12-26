using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DeskSteward.Services.Abstractions;

namespace DeskSteward.ViewModels;

/// <summary>Handles the open/closed state of the calendar.</summary>
public sealed partial class CalendarViewModel(IUserSettings settings) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ToggleGlyph))]
    public partial bool IsExpanded { get; private set; } = settings.IsCalendarExpanded;

    public string ToggleGlyph => IsExpanded ? "▼" : "▶";

    [RelayCommand]
    private void Toggle()
    {
        IsExpanded = !IsExpanded;
        settings.IsCalendarExpanded = IsExpanded;
        settings.Save();
    }
}
