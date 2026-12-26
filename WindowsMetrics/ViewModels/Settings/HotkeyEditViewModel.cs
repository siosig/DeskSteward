using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Input;
using WindowsMetrics.Models.Localization;

namespace WindowsMetrics.ViewModels.Settings;

public sealed record CommandChoice(int Id, string Display);

/// <summary>The hotkey dialog: one entry, including its sequence of internal commands.</summary>
public sealed partial class HotkeyEditViewModel : ObservableObject
{
    private readonly ISettingsDialogs _dialogs;
    private readonly HotkeyEntry _original;
    private readonly CommandStepList _steps;
    private int _vkey;

    // Set while the step list changes, so that the selections the controls write back are ignored.
    private bool _updating;

    public HotkeyEditViewModel(HotkeyEntry? existing, ISettingsDialogs dialogs)
    {
        _dialogs = dialogs;
        _original = existing?.Clone() ?? new HotkeyEntry();
        bool isCommand = _original.Cmd >= 0;

        _vkey = _original.Vkey;
        Note = _original.Note;
        Ctrl = (_original.Modifiers & ModifierFlags.Control) != 0;
        Alt = (_original.Modifiers & ModifierFlags.Alt) != 0;
        Shift = (_original.Modifiers & ModifierFlags.Shift) != 0;
        Win = (_original.Modifiers & ModifierFlags.Win) != 0;
        IsCommand = isCommand;
        Exe = _original.Exe;
        Args = isCommand ? string.Empty : _original.Args;
        Dir = _original.Dir;
        Disable = _original.Disable;
        MultInst = _original.MultInst;
        TrayMenu = _original.TrayMenu;
        AutoStart = _original.AutoStart;
        Admin = _original.Admin;

        _steps = new CommandStepList(
            isCommand ? _original.GetCommands() : [new HotkeyCommand { Cmd = CommandCatalog.All[0].Id }]);
        IntervalSeconds = (_original.Sequence?.IntervalMs ?? CommandSequence.DefaultIntervalMs) / 1000d;
        CommandChoices = CreateChoices(_steps.Items);
        RefreshSteps();
    }

    /// <summary>The entry after <see cref="TryAccept"/> succeeded.</summary>
    public HotkeyEntry? Result { get; private set; }

    [ObservableProperty]
    public partial string Note { get; set; }

    public string ShortcutText => HotkeyDisplayText.VkeyToString(_vkey);

    [ObservableProperty]
    public partial bool Ctrl { get; set; }

    [ObservableProperty]
    public partial bool Alt { get; set; }

    [ObservableProperty]
    public partial bool Shift { get; set; }

    [ObservableProperty]
    public partial bool Win { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLaunch))]
    public partial bool IsCommand { get; set; }

    public bool IsLaunch
    {
        get => !IsCommand;
        set => IsCommand = !value;
    }

    [ObservableProperty]
    public partial string Exe { get; set; }

    [ObservableProperty]
    public partial string Args { get; set; }

    [ObservableProperty]
    public partial string Dir { get; set; }

    [ObservableProperty]
    public partial bool Disable { get; set; }

    [ObservableProperty]
    public partial bool MultInst { get; set; }

    [ObservableProperty]
    public partial bool TrayMenu { get; set; }

    [ObservableProperty]
    public partial bool AutoStart { get; set; }

    [ObservableProperty]
    public partial bool Admin { get; set; }

    public IReadOnlyList<CommandChoice> CommandChoices { get; }

    public ObservableCollection<string> StepTexts { get; } = [];

    public int SelectedStepIndex
    {
        get => _steps.SelectedIndex;
        set
        {
            if (!_updating)
            {
                _steps.Select(value);
                NotifySelection();
            }
        }
    }

    public int SelectedCommandId
    {
        get => _steps.Selected.Cmd;
        set
        {
            if (!_updating && value != _steps.Selected.Cmd)
            {
                ReplaceSelected(_steps.Selected with { Cmd = value });
            }
        }
    }

    public string StepArgs
    {
        get => _steps.Selected.Args;
        set
        {
            if (!_updating && value != _steps.Selected.Args)
            {
                ReplaceSelected(_steps.Selected with { Args = value });
            }
        }
    }

    [ObservableProperty]
    public partial double IntervalSeconds { get; set; }

    public bool CanUseInterval => _steps.Items.Count > 1;

    /// <summary>Takes the key pressed in the shortcut field and the modifiers held with it.</summary>
    public void RecordShortcut(int vkey, int modifiers)
    {
        _vkey = vkey;
        OnPropertyChanged(nameof(ShortcutText));
        Ctrl = (modifiers & ModifierFlags.Control) != 0;
        Alt = (modifiers & ModifierFlags.Alt) != 0;
        Shift = (modifiers & ModifierFlags.Shift) != 0;
        Win = (modifiers & ModifierFlags.Win) != 0;
    }

    public bool TryAccept(out string? error)
    {
        if (IsLaunch && string.IsNullOrWhiteSpace(Exe))
        {
            error = UiStrings.HotkeyEdit_TargetRequired;
            return false;
        }
        Result = BuildEntry();
        error = null;
        return true;
    }

    // Starts from a copy of the original, so that the items this dialog does not show are kept.
    private HotkeyEntry BuildEntry()
    {
        HotkeyEntry entry = _original.Clone();
        entry.Note = Note;
        entry.Vkey = _vkey;
        entry.Modifiers = (Ctrl ? ModifierFlags.Control : 0) | (Alt ? ModifierFlags.Alt : 0)
            | (Shift ? ModifierFlags.Shift : 0) | (Win ? ModifierFlags.Win : 0);
        entry.Dir = Dir;
        entry.Disable = Disable;
        entry.MultInst = MultInst;
        entry.TrayMenu = TrayMenu;
        entry.AutoStart = AutoStart;
        entry.Admin = Admin;
        if (IsCommand)
        {
            entry.Exe = string.Empty;
            entry.SetCommands(_steps.Items, (int)Math.Round(IntervalSeconds * 1000));
        }
        else
        {
            entry.Exe = Exe;
            entry.Args = Args;
            entry.Cmd = -1;
            entry.Sequence = null;
        }
        return entry;
    }

    [RelayCommand]
    private void Browse()
    {
        if (_dialogs.BrowseFile(UiStrings.HotkeyEdit_ExecutableFilter) is { } path)
        {
            Exe = path;
        }
    }

    private bool CanAddStep => _steps.CanAdd;

    private bool CanRemoveStep => _steps.CanRemove;

    private bool CanMoveStepUp => _steps.CanMoveUp;

    private bool CanMoveStepDown => _steps.CanMoveDown;

    [RelayCommand(CanExecute = nameof(CanAddStep))]
    private void AddStep() => ChangeSteps(_steps.AddCopy);

    [RelayCommand(CanExecute = nameof(CanRemoveStep))]
    private void RemoveStep() => ChangeSteps(_steps.RemoveSelected);

    [RelayCommand(CanExecute = nameof(CanMoveStepUp))]
    private void MoveStepUp() => ChangeSteps(_steps.MoveUp);

    [RelayCommand(CanExecute = nameof(CanMoveStepDown))]
    private void MoveStepDown() => ChangeSteps(_steps.MoveDown);

    private void ChangeSteps(Action operation)
    {
        _updating = true;
        operation();
        RefreshSteps();
    }

    private void RefreshSteps()
    {
        _updating = true;
        StepTexts.Clear();
        for (int i = 0; i < _steps.Items.Count; i++)
        {
            StepTexts.Add(HotkeyDisplayText.DescribeStep(i + 1, _steps.Items[i]));
        }
        _updating = false;
        OnPropertyChanged(nameof(CanUseInterval));
        NotifySelection();
    }

    private void ReplaceSelected(HotkeyCommand command)
    {
        _steps.ReplaceSelected(command);
        _updating = true;
        StepTexts[_steps.SelectedIndex] = HotkeyDisplayText.DescribeStep(_steps.SelectedIndex + 1, command);
        _updating = false;
        // Replacing the row drops the list's selection; this restores it.
        OnPropertyChanged(nameof(SelectedStepIndex));
    }

    private void NotifySelection()
    {
        OnPropertyChanged(nameof(SelectedStepIndex));
        OnPropertyChanged(nameof(SelectedCommandId));
        OnPropertyChanged(nameof(StepArgs));
        AddStepCommand.NotifyCanExecuteChanged();
        RemoveStepCommand.NotifyCanExecuteChanged();
        MoveStepUpCommand.NotifyCanExecuteChanged();
        MoveStepDownCommand.NotifyCanExecuteChanged();
    }

    // An ID without an execution path stays selectable, so that an existing entry keeps its value.
    private static List<CommandChoice> CreateChoices(IReadOnlyList<HotkeyCommand> commands) =>
    [
        .. CommandCatalog.All.Select(entry => new CommandChoice(entry.Id, $"{entry.Category}: {entry.Label}")),
        .. commands.Select(command => command.Cmd)
            .Distinct()
            .Where(id => id >= 0 && !CommandCatalog.IsImplemented(id))
            .Select(id => new CommandChoice(id, CommandCatalog.LabelFor(id))),
    ];
}
