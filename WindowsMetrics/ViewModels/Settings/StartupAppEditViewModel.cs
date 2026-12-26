using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.Models.StartupApps;

namespace WindowsMetrics.ViewModels.Settings;

/// <summary>The startup app dialog.</summary>
public sealed partial class StartupAppEditViewModel : ObservableObject
{
    private IReadOnlyList<string> OtherPaths { get; }

    private Func<string, Task<PlacementCapture>> Capture { get; }

    private ISettingsDialogs Dialogs { get; }

    public StartupAppEditViewModel(
        StartupApp? existing,
        IReadOnlyList<string> otherPaths,
        Func<string, Task<PlacementCapture>> capture,
        ISettingsDialogs dialogs)
    {
        OtherPaths = otherPaths;
        Capture = capture;
        Dialogs = dialogs;
        StartupApp source = existing ?? new StartupApp();
        ExePath = source.ExePath;
        Arguments = source.Arguments;
        IsEnabled = source.IsEnabled;
        Placement = source.Placement;
    }

    /// <summary>The app after <see cref="TryAccept"/> succeeded.</summary>
    public StartupApp? Result { get; private set; }

    [ObservableProperty]
    public partial string ExePath { get; set; }

    [ObservableProperty]
    public partial string Arguments { get; set; }

    [ObservableProperty]
    public partial bool IsEnabled { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlacementText))]
    [NotifyCanExecuteChangedFor(nameof(ClearPlacementCommand))]
    public partial WindowPlacement? Placement { get; private set; }

    public string PlacementText => StartupAppText.ForPlacement(Placement);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAccept))]
    [NotifyCanExecuteChangedFor(nameof(CapturePlacementCommand))]
    public partial bool IsCapturing { get; private set; }

    public bool CanAccept => !IsCapturing;

    /// <summary>Set when the dialog closes, so that a pending capture is discarded.</summary>
    public bool IsClosed { get; set; }

    private bool HasPlacement => Placement is not null;

    /// <summary>A null error with false means the user declined or a capture is running.</summary>
    public bool TryAccept(out string? error)
    {
        error = null;
        if (IsCapturing)
        {
            return false;
        }
        string path = StartupAppValidator.NormalizePath(ExePath);
        error = Validate(path);
        if (error is not null
            || (IsEnabled && !File.Exists(path) && !Dialogs.Confirm(UiStrings.StartupAppEdit_FileNotFoundConfirm)))
        {
            return false;
        }
        Result = new StartupApp
        {
            ExePath = path,
            Arguments = Arguments,
            IsEnabled = IsEnabled,
            Placement = Placement,
        };
        return true;
    }

    [RelayCommand]
    private void Browse()
    {
        if (Dialogs.BrowseFile(UiStrings.StartupAppEdit_Filter) is { } path)
        {
            ExePath = path;
        }
    }

    [RelayCommand(CanExecute = nameof(CanAccept))]
    private async Task CapturePlacementAsync()
    {
        string path = StartupAppValidator.NormalizePath(ExePath);
        if (Validate(path) is { } error)
        {
            Dialogs.ShowMessage(error);
            return;
        }
        IsCapturing = true;
        try
        {
            PlacementCapture capture = await Capture(path);
            if (IsClosed)
            {
                return;
            }
            if (capture.Placement is { } placement)
            {
                Placement = placement;
            }
            else
            {
                Dialogs.ShowMessage(StartupAppText.ForCaptureError(capture.Error));
            }
        }
        finally
        {
            IsCapturing = false;
        }
    }

    [RelayCommand(CanExecute = nameof(HasPlacement))]
    private void ClearPlacement() => Placement = null;

    private string? Validate(string path) => StartupAppValidator.Validate(path, OtherPaths) switch
    {
        StartupAppError.EmptyPath => UiStrings.StartupAppEdit_EmptyPath,
        StartupAppError.NotAbsoluteExe => UiStrings.StartupAppEdit_NotAbsoluteExe,
        StartupAppError.DuplicateName => UiStrings.StartupAppEdit_DuplicateName,
        _ => null,
    };
}
