using CommunityToolkit.Mvvm.ComponentModel;
using WindowsMetrics.Services.Abstractions;

namespace WindowsMetrics.ViewModels;

/// <summary>現在の仮想デスクトップ名を表示する状態。</summary>
public sealed partial class DesktopViewModel(IVirtualDesktopReader reader) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasName))]
    public partial string? Name { get; private set; }

    public bool HasName => Name is not null;

    public void Refresh() => Name = reader.ReadCurrentName();
}
