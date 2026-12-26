using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Overlays;
using WindowsMetrics.Tests.Support.Features;
using WindowsMetrics.ViewModels.Settings;

namespace WindowsMetrics.Tests.ViewModels;

public sealed class GeneralPageViewModelTests
{
    private static readonly BackgroundImagePosition Moved = new("monitor", BackgroundImageAnchor.BottomRight, 10, 20);

    private readonly FakeSettingsDialogs _dialogs = new();

    private GeneralPageViewModel Loaded(FeatureSettings settings)
    {
        var viewModel = new GeneralPageViewModel(_dialogs);
        viewModel.Load(settings);
        return viewModel;
    }

    [Fact]
    public void CaptureEdit_AfterLoad_ChangesNothing()
    {
        var settings = new FeatureSettings { LogLevel = LogLevel.Error, ImeOnText = "JP" };
        settings.MouseCursorIndicator.Size = 34.5;
        settings.BackgroundImage.ImagePath = @"C:\image.png";
        settings.BackgroundImage.Position = Moved;
        FeatureSettings target = settings.Clone();

        Loaded(settings).CaptureEdit()(target);

        Assert.Equal("JP", target.ImeOnText);
        Assert.Equal(settings.ImeOffText, target.ImeOffText);
        Assert.Equal(LogLevel.Error, target.LogLevel);
        Assert.Equal(34.5, target.MouseCursorIndicator.Size);
        Assert.Equal(settings.MouseCursorIndicator.Opacity, target.MouseCursorIndicator.Opacity);
        Assert.Equal(settings.MouseCursorIndicator.OffsetX, target.MouseCursorIndicator.OffsetX);
        Assert.Equal(settings.BackgroundImage.Size, target.BackgroundImage.Size);
        Assert.Equal(@"C:\image.png", target.BackgroundImage.ImagePath);
        Assert.Equal(Moved, target.BackgroundImage.Position);
    }

    [Fact]
    public void CaptureEdit_WithoutReset_KeepsThePositionMovedWhileOpen()
    {
        var settings = new FeatureSettings();
        GeneralPageViewModel viewModel = Loaded(settings);
        settings.BackgroundImage.Position = Moved;

        viewModel.CaptureEdit()(settings);

        Assert.Equal(Moved, settings.BackgroundImage.Position);
    }

    [Fact]
    public void ResetPosition_ClearsThePositionOnlyWhenApplied()
    {
        var settings = new FeatureSettings();
        settings.BackgroundImage.Position = Moved;
        GeneralPageViewModel viewModel = Loaded(settings);

        viewModel.ResetPositionCommand.Execute(null);

        Assert.False(viewModel.ResetPositionCommand.CanExecute(null));
        Assert.Equal(Moved, settings.BackgroundImage.Position);
        viewModel.CaptureEdit()(settings);
        Assert.Null(settings.BackgroundImage.Position);
    }

    [Fact]
    public void Load_ClearsThePendingReset()
    {
        var settings = new FeatureSettings();
        GeneralPageViewModel viewModel = Loaded(settings);
        viewModel.ResetPositionCommand.Execute(null);

        viewModel.Load(settings);

        Assert.True(viewModel.ResetPositionCommand.CanExecute(null));
    }

    [Fact]
    public void EmptyImeText_IsNotWritten()
    {
        var settings = new FeatureSettings();
        GeneralPageViewModel viewModel = Loaded(settings);
        string expected = settings.ImeOnText;
        viewModel.ImeOnText = string.Empty;

        viewModel.CaptureEdit()(settings);

        Assert.Equal(expected, settings.ImeOnText);
    }

    [Fact]
    public void BrowseAndClear_SetTheImagePath()
    {
        GeneralPageViewModel viewModel = Loaded(new FeatureSettings());
        _dialogs.BrowseResult = @"C:\image.png";

        viewModel.BrowseImageCommand.Execute(null);
        Assert.Equal(@"C:\image.png", viewModel.ImagePath);

        viewModel.ClearImageCommand.Execute(null);
        Assert.Equal(string.Empty, viewModel.ImagePath);
    }
}
