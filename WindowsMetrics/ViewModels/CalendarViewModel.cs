using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WindowsMetrics.Services.Abstractions;

namespace WindowsMetrics.ViewModels;

/// <summary>カレンダーの開閉状態を扱う。</summary>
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
