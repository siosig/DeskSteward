using DeskSteward.Models.Weather;
using DeskSteward.Services.Abstractions;
using DeskSteward.ViewModels;

namespace DeskSteward.Tests.ViewModels;

public sealed class SettingsAndCalendarViewModelTests
{
    private readonly FakeSettings _settings = new();
    private readonly FakeFonts _fonts = new();

    private FontSettingsViewModel CreateInitialized()
    {
        var viewModel = new FontSettingsViewModel(_settings, _fonts);
        viewModel.Initialize();
        return viewModel;
    }

    [Fact]
    public void Initialize_SavedValues_SelectsThemWithoutSaving()
    {
        var viewModel = CreateInitialized();

        Assert.Equal("Consolas", viewModel.SelectedFontFamily);
        Assert.Equal(12, viewModel.SelectedFontSize);
        Assert.Equal(0, _settings.SaveCount);
        Assert.Empty(_fonts.Applied);
    }

    [Fact]
    public void SelectedFontFamily_Changed_AppliesAndSavesOnce()
    {
        var viewModel = CreateInitialized();

        viewModel.SelectedFontFamily = "Arial";

        Assert.Equal(("Arial", 11.6), Assert.Single(_fonts.Applied));
        Assert.Equal("Arial", _settings.FontFamilyName);
        Assert.Equal(1, _settings.SaveCount);
    }

    [Fact]
    public void SelectedFontSize_Changed_AppliesAndSavesOnce()
    {
        var viewModel = CreateInitialized();

        viewModel.SelectedFontSize = 14;

        Assert.Equal(("Consolas", 14d), Assert.Single(_fonts.Applied));
        Assert.Equal(14, _settings.FontSize);
        Assert.Equal(1, _settings.SaveCount);
    }

    [Fact]
    public void Selection_Null_IsIgnored()
    {
        var viewModel = CreateInitialized();

        viewModel.SelectedFontFamily = null;
        viewModel.SelectedFontSize = null;

        Assert.Empty(_fonts.Applied);
        Assert.Equal("Consolas", _settings.FontFamilyName);
        Assert.Equal(11.6, _settings.FontSize);
        Assert.Equal(0, _settings.SaveCount);
    }

    [Fact]
    public void Toggle_Twice_SavesEachTime()
    {
        var viewModel = new CalendarViewModel(_settings);

        viewModel.ToggleCommand.Execute(null);
        Assert.True(_settings.IsCalendarExpanded);
        Assert.Equal("▼", viewModel.ToggleGlyph);

        viewModel.ToggleCommand.Execute(null);
        Assert.False(_settings.IsCalendarExpanded);
        Assert.Equal("▶", viewModel.ToggleGlyph);
        Assert.Equal(2, _settings.SaveCount);
    }

    private sealed class FakeSettings : IUserSettings
    {
        public string FontFamilyName { get; set; } = "Consolas";
        public double FontSize { get; set; } = 11.6;
        public bool IsCalendarExpanded { get; set; }
        public WeatherSettings Weather { get; set; } = WeatherSettings.Default;
        public int SaveCount { get; private set; }
        public void Save() => SaveCount++;
    }

    private sealed class FakeFonts : IAppFontService
    {
        public List<(string Family, double Size)> Applied { get; } = [];
        public IReadOnlyList<string> GetInstalledFamilies() => ["Arial", "Consolas"];
        public void Apply(string familyName, double size) => Applied.Add((familyName, size));
    }
}
