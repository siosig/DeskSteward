using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Tests.Support.Features;
using WindowsMetrics.ViewModels.Settings;

namespace WindowsMetrics.Tests.ViewModels;

public sealed class PriorityPageViewModelTests
{
    private readonly FakeSettingsDialogs _dialogs = new();
    private readonly FakeFeatureHost _host = new();

    private PriorityPageViewModel Load(params ProcessPriorityRule[] rules)
    {
        var viewModel = new PriorityPageViewModel(_host, _dialogs);
        viewModel.Load(new FeatureSettings { ProcessPriorityRules = [.. rules] });
        return viewModel;
    }

    private static FeatureSettings Capture(PriorityPageViewModel viewModel)
    {
        var settings = new FeatureSettings();
        viewModel.CaptureEdit()(settings);
        return settings;
    }

    [Fact]
    public void AddEditDelete_ChangeTheCapturedRules()
    {
        PriorityPageViewModel viewModel = Load();

        _dialogs.PriorityResult = new ProcessPriorityRule { ProcessName = "a" };
        viewModel.AddCommand.Execute(null);
        Assert.Equal("a", Assert.Single(Capture(viewModel).ProcessPriorityRules).ProcessName);

        _dialogs.PriorityResult = new ProcessPriorityRule { ProcessName = "b" };
        viewModel.EditCommand.Execute(null);
        Assert.Equal("b", Assert.Single(Capture(viewModel).ProcessPriorityRules).ProcessName);

        viewModel.DeleteCommand.Execute(null);
        Assert.Empty(Capture(viewModel).ProcessPriorityRules);
    }

    [Fact]
    public void Add_OverTheLimit_ShowsAMessage()
    {
        PriorityPageViewModel viewModel = Load(
            [.. Enumerable.Range(0, FeatureLimits.MaxPriorityRules).Select(i => new ProcessPriorityRule { ProcessName = $"p{i}" })]);
        _dialogs.PriorityResult = new ProcessPriorityRule { ProcessName = "extra" };

        viewModel.AddCommand.Execute(null);

        Assert.Equal(FeatureLimits.MaxPriorityRules, viewModel.Rows.Count);
        Assert.Equal(UiStrings.Priority_LimitReached, Assert.Single(_dialogs.Messages));
    }

    [Fact]
    public void Dialog_RejectsAnEmptyName()
    {
        var viewModel = new PriorityRuleEditViewModel(null, []) { ProcessName = "  " };

        Assert.False(viewModel.TryAccept(out string? error));
        Assert.Equal(UiStrings.Common_ProcessNameRequired, error);
        Assert.Null(viewModel.Result);
    }

    [Fact]
    public void Dialog_SuggestsRunningNamesByPrefix()
    {
        var viewModel = new PriorityRuleEditViewModel(null, ["notepad", "Note", "code"]) { ProcessName = "no" };

        Assert.Equal(["notepad", "Note"], viewModel.Suggestions);
    }
}
