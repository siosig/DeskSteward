using CommunityToolkit.Mvvm.ComponentModel;
using DeskSteward.Services.Abstractions;

namespace DeskSteward.ViewModels;

/// <summary>State for displaying the current virtual desktop name.</summary>
public sealed partial class DesktopViewModel(IVirtualDesktopReader reader) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasName))]
    public partial string? Name { get; private set; }

    public bool HasName => Name is not null;

    public void Refresh() => Name = reader.ReadCurrentName();
}
