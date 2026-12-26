using CommunityToolkit.Mvvm.ComponentModel;
using DeskSteward.Services.Abstractions;

namespace DeskSteward.ViewModels;

/// <summary>Handles font selection. Changes are saved and applied immediately.</summary>
public sealed partial class FontSettingsViewModel(IUserSettings settings, IAppFontService fonts) : ObservableObject
{
    private bool _isInitializing;

    [ObservableProperty]
    public partial IReadOnlyList<string> FontFamilies { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<double> FontSizes { get; private set; } = [];

    [ObservableProperty]
    public partial string? SelectedFontFamily { get; set; }

    [ObservableProperty]
    public partial double? SelectedFontSize { get; set; }

    public void Initialize()
    {
        // This only copies the saved values to the screen, so nothing is written back.
        _isInitializing = true;
        try
        {
            FontFamilies = fonts.GetInstalledFamilies();
            FontSizes = [.. Enumerable.Range(8, 17).Select(i => (double)i)];
            SelectedFontFamily = settings.FontFamilyName;
            SelectedFontSize = Math.Round(settings.FontSize);
        }
        finally
        {
            _isInitializing = false;
        }
    }

    partial void OnSelectedFontFamilyChanged(string? value)
    {
        if (_isInitializing || value is null) return;
        fonts.Apply(value, settings.FontSize);
        settings.FontFamilyName = value;
        settings.Save();
    }

    partial void OnSelectedFontSizeChanged(double? value)
    {
        if (_isInitializing || value is not { } size) return;
        fonts.Apply(settings.FontFamilyName, size);
        settings.FontSize = size;
        settings.Save();
    }
}
