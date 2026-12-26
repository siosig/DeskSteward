using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.Tests.Support.Features;
using WindowsMetrics.ViewModels.Settings;

namespace WindowsMetrics.Tests.ViewModels;

public sealed class DesktopPinPageViewModelTests
{
    private readonly FakeSettingsDialogs _dialogs = new();
    private readonly FakeFeatureHost _host = new();

    private DesktopPinPageViewModel Load(params DesktopPinRule[] rules)
    {
        var viewModel = new DesktopPinPageViewModel(_host, _dialogs);
        viewModel.Load(new FeatureSettings { DesktopPinRules = [.. rules] });
        return viewModel;
    }

    [Theory]
    [InlineData("")]
    [InlineData("Notepad.exe")]
    [InlineData("ApplicationFrameHost")]
    public void Dialog_RejectsInvalidNames(string name)
    {
        var viewModel = new DesktopPinRuleEditViewModel(null, ["notepad"], []) { ProcessName = name };

        Assert.False(viewModel.TryAccept(out string? error));
        Assert.NotNull(error);
        Assert.Null(viewModel.Result);
    }

    [Fact]
    public void Edit_PassesOnlyTheOtherNames()
    {
        DesktopPinPageViewModel viewModel = Load(
            new DesktopPinRule { ProcessName = "a" }, new DesktopPinRule { ProcessName = "b" });
        viewModel.SelectedIndex = 0;

        viewModel.EditCommand.Execute(null);

        Assert.Equal(["b"], _dialogs.OtherNames);
    }

    [Fact]
    public void Status_IsADashForADisabledRule_AndFollowsTheHost()
    {
        DesktopPinPageViewModel viewModel = Load(
            new DesktopPinRule { ProcessName = "off", IsEnabled = false },
            new DesktopPinRule { ProcessName = "on" });
        Assert.Equal(UiStrings.DesktopPin_NotApplied, viewModel.Rows[1].Status);

        _host.DesktopPinStatus = new DesktopPinStatusSnapshot(
            DesktopPinAvailability.Available,
            0,
            new Dictionary<string, DesktopPinRuleStatus> { ["on"] = new(DesktopPinRuleState.Applied, 0) });
        viewModel.UpdateStatus();

        Assert.Equal("—", viewModel.Rows[0].Status);
        Assert.Equal(UiStrings.DesktopPin_Applied, viewModel.Rows[1].Status);
    }

    [Fact]
    public void Add_OverTheLimit_ShowsAMessage()
    {
        DesktopPinPageViewModel viewModel = Load(
            [.. Enumerable.Range(0, FeatureLimits.MaxDesktopPinRules).Select(i => new DesktopPinRule { ProcessName = $"p{i}" })]);

        viewModel.AddCommand.Execute(null);

        Assert.Equal(UiStrings.DesktopPin_LimitReached, Assert.Single(_dialogs.Messages));
    }
}
