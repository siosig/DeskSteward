using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WindowsMetrics.Services.Abstractions;

namespace WindowsMetrics.ViewModels;

/// <summary>フォントの選択と設定パネルの開閉を扱う。</summary>
public sealed partial class SettingsViewModel(IUserSettings settings, IAppFontService fonts) : ObservableObject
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

    [ObservableProperty]
    public partial bool IsPanelVisible { get; private set; }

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

    [RelayCommand]
    private void TogglePanel() => IsPanelVisible = !IsPanelVisible;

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
