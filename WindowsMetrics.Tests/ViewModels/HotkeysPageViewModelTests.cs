using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.Tests.Support.Features;
using WindowsMetrics.ViewModels.Settings;

namespace WindowsMetrics.Tests.ViewModels;

public sealed class HotkeysPageViewModelTests
{
    private readonly FakeSettingsDialogs _dialogs = new();

    private HotkeyEditViewModel Edit(HotkeyEntry? entry = null) => new(entry, _dialogs);

    [Fact]
    public void Launch_WithoutTarget_IsRejected()
    {
        HotkeyEditViewModel viewModel = Edit();

        Assert.False(viewModel.TryAccept(out string? error));
        Assert.Equal(UiStrings.HotkeyEdit_TargetRequired, error);
        Assert.Null(viewModel.Result);
    }

    [Fact]
    public void SwitchingToCommand_ClearsExe_AndSetsTheSequence()
    {
        HotkeyEditViewModel viewModel = Edit(new HotkeyEntry { Exe = "a.exe" });
        viewModel.IsCommand = true;
        viewModel.AddStepCommand.Execute(null);
        viewModel.IntervalSeconds = 0.5;

        Assert.True(viewModel.TryAccept(out _));

        HotkeyEntry result = viewModel.Result!;
        Assert.Equal(string.Empty, result.Exe);
        Assert.Equal(CommandCatalog.All[0].Id, result.Cmd);
        Assert.Equal(500, result.Sequence!.IntervalMs);
        Assert.Single(result.Sequence.Following);
    }

    [Fact]
    public void SwitchingToLaunch_ClearsCmdAndSequence()
    {
        var entry = new HotkeyEntry();
        entry.SetCommands([new HotkeyCommand { Cmd = 1 }, new HotkeyCommand { Cmd = 2 }], 200);
        HotkeyEditViewModel viewModel = Edit(entry);
        viewModel.IsLaunch = true;
        viewModel.Exe = "b.exe";

        Assert.True(viewModel.TryAccept(out _));

        Assert.Equal("b.exe", viewModel.Result!.Exe);
        Assert.Equal(-1, viewModel.Result.Cmd);
        Assert.Null(viewModel.Result.Sequence);
    }

    [Fact]
    public void Accept_KeepsTheItemsTheDialogDoesNotShow()
    {
        var entry = new HotkeyEntry { Exe = "a.exe", Icon = 3, Category = 12, Sound = "s.wav", Opacity = 128, Ask = true };

        HotkeyEditViewModel viewModel = Edit(entry);
        Assert.True(viewModel.TryAccept(out _));

        HotkeyEntry result = viewModel.Result!;
        Assert.Equal((3, 12, "s.wav", 128, true), (result.Icon, result.Category, result.Sound, result.Opacity, result.Ask));
    }

    [Fact]
    public void UnimplementedCommand_StaysSelectable()
    {
        HotkeyEditViewModel viewModel = Edit(new HotkeyEntry { Cmd = 21 });

        Assert.Equal(21, viewModel.SelectedCommandId);
        Assert.Contains(viewModel.CommandChoices, choice => choice.Id == 21);
    }

    [Fact]
    public void Interval_IsUsableOnlyWithTwoOrMoreCommands()
    {
        HotkeyEditViewModel viewModel = Edit();
        Assert.False(viewModel.CanUseInterval);

        viewModel.AddStepCommand.Execute(null);

        Assert.True(viewModel.CanUseInterval);
    }

    [Fact]
    public void Page_LoadThenCapture_KeepsTheSettings()
    {
        var settings = new FeatureSettings();
        settings.Features.Hotkeys = true;
        settings.HotkeySettings.Hotkeys = [new HotkeyEntry { Note = "n", Exe = "a.exe", Vkey = 'A' }];
        var page = new HotkeysPageViewModel(_dialogs);
        page.Load(settings);

        FeatureSettings target = settings.Clone();
        page.CaptureEdit()(target);

        Assert.True(target.Features.Hotkeys);
        HotkeyEntry entry = Assert.Single(target.HotkeySettings.Hotkeys);
        Assert.Equal(("n", "a.exe", (int)'A'), (entry.Note, entry.Exe, entry.Vkey));
        Assert.Single(page.Rows);
    }
}
