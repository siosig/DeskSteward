using CommunityToolkit.Mvvm.ComponentModel;
using WindowsMetrics.Services.Abstractions;

namespace WindowsMetrics.ViewModels;

/// <summary>フォントの選択を扱う。変更はその場で保存し、反映する。</summary>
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
        // 保存済みの値を画面に写すだけなので、書き戻さない。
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
