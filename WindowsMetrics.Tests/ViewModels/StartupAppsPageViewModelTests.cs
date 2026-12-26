using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.Models.StartupApps;
using WindowsMetrics.Tests.Support.Features;
using WindowsMetrics.ViewModels.Settings;

namespace WindowsMetrics.Tests.ViewModels;

public sealed class StartupAppsPageViewModelTests
{
    private const string MissingExe = @"C:\WindowsMetrics-missing\tool.exe";

    private readonly FakeSettingsDialogs _dialogs = new();
    private readonly FakeFeatureHost _host = new();

    private StartupAppsPageViewModel Load(params StartupApp[] apps)
    {
        var viewModel = new StartupAppsPageViewModel(_host, _dialogs);
        viewModel.Load(new FeatureSettings { StartupApps = [.. apps] });
        return viewModel;
    }

    private static FeatureSettings Capture(StartupAppsPageViewModel viewModel)
    {
        var settings = new FeatureSettings();
        viewModel.CaptureEdit()(settings);
        return settings;
    }

    private StartupAppEditViewModel Dialog(
        StartupApp? existing, IReadOnlyList<string> otherPaths, PlacementCapture? capture = null) =>
        new(
            existing,
            otherPaths,
            _ => Task.FromResult(capture ?? new PlacementCapture(null, PlacementCaptureError.NotRunning)),
            _dialogs);

    [Fact]
    public void AddEditDelete_ChangeTheCapturedApps()
    {
        StartupAppsPageViewModel viewModel = Load(new StartupApp { ExePath = @"C:\a\a.exe" });

        _dialogs.StartupAppResult = new StartupApp { ExePath = @"C:\b\b.exe" };
        viewModel.AddCommand.Execute(null);
        Assert.Equal(2, Capture(viewModel).StartupApps.Count);

        _dialogs.StartupAppResult = new StartupApp { ExePath = @"C:\c\c.exe" };
        viewModel.EditCommand.Execute(null);
        Assert.Equal([@"C:\a\a.exe"], _dialogs.OtherPaths);
        Assert.Equal(@"C:\c\c.exe", Capture(viewModel).StartupApps[1].ExePath);

        viewModel.DeleteCommand.Execute(null);
        Assert.Single(Capture(viewModel).StartupApps);
    }

    [Fact]
    public void UpdateStatus_MarksFailedRowsOnly()
    {
        StartupAppsPageViewModel viewModel = Load(
            new StartupApp { ExePath = @"C:\a\a.exe" },
            new StartupApp { ExePath = @"C:\b\b.exe", IsEnabled = false });

        _host.StartupAppStatus = StartupAppStatusSnapshot.Empty
            .With("a.exe", StartupAppState.LaunchFailed)
            .With("b.exe", StartupAppState.LaunchFailed);
        viewModel.UpdateStatus();

        Assert.True(viewModel.Rows[0].IsFailed);
        Assert.False(viewModel.Rows[1].IsFailed);
        Assert.Equal("—", viewModel.Rows[1].Result);
    }

    [Fact]
    public void Dialog_RejectsTheSameFileName()
    {
        StartupAppEditViewModel viewModel = Dialog(null, [@"D:\other\TOOL.exe"]);
        viewModel.ExePath = MissingExe;

        Assert.False(viewModel.TryAccept(out string? error));
        Assert.Equal(UiStrings.StartupAppEdit_DuplicateName, error);
        Assert.Null(viewModel.Result);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dialog_ConfirmsAMissingFile(bool confirmed)
    {
        _dialogs.ConfirmResult = confirmed;
        StartupAppEditViewModel viewModel = Dialog(null, []);
        viewModel.ExePath = MissingExe;

        Assert.Equal(confirmed, viewModel.TryAccept(out string? error));
        Assert.Null(error);
        Assert.Equal(UiStrings.StartupAppEdit_FileNotFoundConfirm, Assert.Single(_dialogs.Messages));
    }

    [Fact]
    public async Task Dialog_SavesAndDeletesThePlacement()
    {
        var placement = new WindowPlacement { Desktop = 1, Width = 800, Height = 600 };
        StartupAppEditViewModel viewModel = Dialog(
            new StartupApp { ExePath = MissingExe, IsEnabled = false },
            [],
            new PlacementCapture(placement, PlacementCaptureError.None));

        await viewModel.CapturePlacementCommand.ExecuteAsync(null);
        Assert.True(viewModel.TryAccept(out _));
        Assert.Equal(placement, viewModel.Result?.Placement);

        viewModel.ClearPlacementCommand.Execute(null);
        Assert.True(viewModel.TryAccept(out _));
        Assert.Null(viewModel.Result?.Placement);
    }

    [Fact]
    public async Task Dialog_DisablesOkWhileCapturing()
    {
        var pending = new TaskCompletionSource<PlacementCapture>();
        var viewModel = new StartupAppEditViewModel(
            new StartupApp { ExePath = MissingExe, IsEnabled = false }, [], _ => pending.Task, _dialogs);

        Task capturing = viewModel.CapturePlacementCommand.ExecuteAsync(null);
        Assert.False(viewModel.CanAccept);
        Assert.False(viewModel.CapturePlacementCommand.CanExecute(null));
        Assert.False(viewModel.TryAccept(out _));

        pending.SetResult(new PlacementCapture(null, PlacementCaptureError.NotRunning));
        await capturing;
        Assert.True(viewModel.CanAccept);
        Assert.Equal(UiStrings.Capture_NotRunning, Assert.Single(_dialogs.Messages));
    }
}
