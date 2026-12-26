using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WindowsMetrics.Models.Features;

namespace WindowsMetrics.ViewModels.Settings;

/// <summary>A tab holding an editable list. The items are copies of the settings' items.</summary>
public abstract partial class ListPageViewModel<TItem, TRow> : ObservableObject, ISettingsPage
    where TItem : class
{
    private readonly List<TItem> _items = [];

    public ObservableCollection<TRow> Rows { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditCommand), nameof(DeleteCommand))]
    public partial int SelectedIndex { get; set; } = -1;

    [ObservableProperty]
    public partial bool IsFeatureEnabled { get; set; }

    protected IReadOnlyList<TItem> Items => _items;

    protected abstract int MaxItems { get; }

    public abstract void Load(FeatureSettings snapshot);

    public abstract Action<FeatureSettings> CaptureEdit();

    protected abstract TItem? CreateItem();

    protected abstract TItem? EditItem(TItem existing);

    protected abstract TRow ToRow(TItem item);

    protected virtual void OnLimitReached()
    {
    }

    protected void ResetItems(IEnumerable<TItem> items)
    {
        _items.Clear();
        _items.AddRange(items);
        RefreshRows();
        SelectedIndex = -1;
    }

    protected void RefreshRows()
    {
        int selected = SelectedIndex;
        Rows.Clear();
        foreach (TItem item in _items)
        {
            Rows.Add(ToRow(item));
        }
        SelectedIndex = selected < Rows.Count ? selected : -1;
    }

    private bool HasSelection => SelectedIndex >= 0 && SelectedIndex < _items.Count;

    [RelayCommand]
    private void Add()
    {
        if (_items.Count >= MaxItems)
        {
            OnLimitReached();
            return;
        }
        if (CreateItem() is { } item)
        {
            _items.Add(item);
            RefreshRows();
            SelectedIndex = _items.Count - 1;
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Edit()
    {
        int index = SelectedIndex;
        if (EditItem(_items[index]) is { } edited)
        {
            _items[index] = edited;
            RefreshRows();
            SelectedIndex = index;
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Delete()
    {
        _items.RemoveAt(SelectedIndex);
        SelectedIndex = -1;
        RefreshRows();
    }
}
