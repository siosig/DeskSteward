using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Localization;

namespace WindowsMetrics.ViewModels.Settings;

/// <summary>The General tab: the indicator, the background image and the log level.</summary>
public sealed partial class GeneralPageViewModel(ISettingsDialogs dialogs) : ObservableObject, ISettingsPage
{
    private const double MaxIndicatorOffset = 1_000_000;

    [ObservableProperty]
    public partial bool IsIndicatorVisible { get; set; }

    [ObservableProperty]
    public partial double IndicatorSize { get; set; }

    [ObservableProperty]
    public partial double IndicatorOpacity { get; set; }

    [ObservableProperty]
    public partial double OffsetX { get; set; }

    [ObservableProperty]
    public partial double OffsetY { get; set; }

    [ObservableProperty]
    public partial string ImeOnText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ImeOffText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsBackgroundImageVisible { get; set; }

    [ObservableProperty]
    public partial double BackgroundImageSize { get; set; }

    [ObservableProperty]
    public partial double BackgroundImageOpacity { get; set; }

    [ObservableProperty]
    public partial string ImagePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int LogLevelIndex { get; set; }

    // Pressing "reset position" writes nothing until the settings are applied.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ResetPositionCommand))]
    public partial bool IsPositionResetPending { get; private set; }

    public IReadOnlyList<string> LogLevels { get; } = ["trace", "debug", "info", "warn", "error", "critical"];

    public void Load(FeatureSettings snapshot)
    {
        IsIndicatorVisible = snapshot.MouseCursorIndicator.IsVisible;
        IndicatorSize = snapshot.MouseCursorIndicator.Size;
        IndicatorOpacity = snapshot.MouseCursorIndicator.Opacity;
        OffsetX = Math.Clamp(snapshot.MouseCursorIndicator.OffsetX, -MaxIndicatorOffset, MaxIndicatorOffset);
        OffsetY = Math.Clamp(snapshot.MouseCursorIndicator.OffsetY, -MaxIndicatorOffset, MaxIndicatorOffset);
        ImeOnText = snapshot.ImeOnText;
        ImeOffText = snapshot.ImeOffText;
        IsBackgroundImageVisible = snapshot.BackgroundImage.IsVisible;
        BackgroundImageSize = snapshot.BackgroundImage.Size;
        BackgroundImageOpacity = snapshot.BackgroundImage.Opacity;
        ImagePath = snapshot.BackgroundImage.ImagePath;
        LogLevelIndex = (int)snapshot.LogLevel;
        IsPositionResetPending = false;
    }

    public Action<FeatureSettings> CaptureEdit()
    {
        bool isIndicatorVisible = IsIndicatorVisible;
        double indicatorSize = IndicatorSize;
        double indicatorOpacity = IndicatorOpacity;
        double offsetX = OffsetX;
        double offsetY = OffsetY;
        string imeOnText = ImeOnText;
        string imeOffText = ImeOffText;
        bool isBackgroundImageVisible = IsBackgroundImageVisible;
        double backgroundImageSize = BackgroundImageSize;
        double backgroundImageOpacity = BackgroundImageOpacity;
        string imagePath = ImagePath;
        int logLevelIndex = LogLevelIndex;
        bool resetPosition = IsPositionResetPending;

        return settings =>
        {
            settings.MouseCursorIndicator.IsVisible = isIndicatorVisible;
            settings.MouseCursorIndicator.Size = indicatorSize;
            settings.MouseCursorIndicator.Opacity = indicatorOpacity;
            settings.MouseCursorIndicator.OffsetX = offsetX;
            settings.MouseCursorIndicator.OffsetY = offsetY;
            settings.BackgroundImage.IsVisible = isBackgroundImageVisible;
            settings.BackgroundImage.Size = backgroundImageSize;
            settings.BackgroundImage.Opacity = backgroundImageOpacity;
            settings.BackgroundImage.ImagePath = imagePath;
            if (resetPosition)
            {
                settings.BackgroundImage.Position = null;
            }

            // An empty field means "no change".
            if (!string.IsNullOrEmpty(imeOnText))
            {
                settings.ImeOnText = imeOnText;
            }
            if (!string.IsNullOrEmpty(imeOffText))
            {
                settings.ImeOffText = imeOffText;
            }
            if (logLevelIndex >= 0)
            {
                settings.LogLevel = (LogLevel)logLevelIndex;
            }
        };
    }

    [RelayCommand]
    private void BrowseImage()
    {
        if (dialogs.BrowseFile(UiStrings.General_PngFilter) is { } path)
        {
            ImagePath = path;
        }
    }

    [RelayCommand]
    private void ClearImage() => ImagePath = string.Empty;

    private bool CanResetPosition => !IsPositionResetPending;

    [RelayCommand(CanExecute = nameof(CanResetPosition))]
    private void ResetPosition() => IsPositionResetPending = true;
}
