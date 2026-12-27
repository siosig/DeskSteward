using System.Globalization;
using Microsoft.Win32;
using DeskSteward.Models;
using DeskSteward.Models.Weather;
using DeskSteward.Services.Abstractions;
using DeskSteward.Services.Scraping;

namespace DeskSteward.Infrastructure.Settings;

public sealed class AppSettings(string regPath = AppSettings.DefaultRegPath) : IUserSettings
{
    public const string DefaultRegPath = @"Software\DeskSteward";

    private const string WeatherEnabledValue = "IsWeatherEnabled";
    private const string WeatherNameValue = "WeatherRegionName";
    private const string WeatherDetailValue = "WeatherRegionDetail";
    private const string WeatherLatitudeValue = "WeatherRegionLatitude";
    private const string WeatherLongitudeValue = "WeatherRegionLongitude";

    public string FontFamilyName { get; set; } = "Cascadia Mono";
    public double FontSize { get; set; } = 11.0;
    public bool IsCalendarExpanded { get; set; }
    public WeatherSettings Weather { get; set; } = WeatherSettings.Default;

    public int WindowsExporterIntervalMs { get; set; } = (int)ScrapeTarget.DefaultWindowsExporterInterval.TotalMilliseconds;
    public int LhmIntervalMs { get; set; } = (int)ScrapeTarget.DefaultLhmInterval.TotalMilliseconds;
    public Uri WindowsExporterUrl { get; set; } = ScrapeTarget.DefaultWindowsExporterUrl;
    public Uri LhmUrl { get; set; } = ScrapeTarget.DefaultLhmUrl;

    /// <summary>
    /// Human-readable warnings recorded the last time <see cref="Load"/> fell back to a default
    /// value because a registry value was missing, malformed, or out of range. The caller is
    /// expected to log these once at startup.
    /// </summary>
    public IReadOnlyList<string> LoadWarnings { get; private set; } = [];

    public void Load()
    {
        var warnings = new List<string>();
        using var key = Registry.CurrentUser.OpenSubKey(regPath);
        if (key == null)
        {
            LoadWarnings = warnings;
            return;
        }

        if (key.GetValue("FontFamilyName") is string fontName && !string.IsNullOrWhiteSpace(fontName))
            FontFamilyName = fontName;

        if (key.GetValue("FontSize") is string fontSizeStr
            && double.TryParse(fontSizeStr, System.Globalization.NumberStyles.Float,
                               System.Globalization.CultureInfo.InvariantCulture, out var fontSize))
            FontSize = Math.Clamp(fontSize, 8.0, 24.0);

        if (key.GetValue("IsCalendarExpanded") is int expanded)
            IsCalendarExpanded = expanded != 0;

        WindowsExporterIntervalMs = LoadIntervalMs(key, "WindowsExporterIntervalMs", WindowsExporterIntervalMs, warnings);
        LhmIntervalMs = LoadIntervalMs(key, "LhmIntervalMs", LhmIntervalMs, warnings);
        WindowsExporterUrl = LoadUrl(key, "WindowsExporterUrl", WindowsExporterUrl, warnings);
        LhmUrl = LoadUrl(key, "LhmUrl", LhmUrl, warnings);
        Weather = LoadWeather(key, warnings);

        LoadWarnings = warnings;
    }

    private static int LoadIntervalMs(RegistryKey key, string valueName, int fallback, List<string> warnings)
    {
        if (key.GetValue(valueName) is not int raw)
            return fallback;

        var clamped = Math.Clamp(raw, ScrapeTarget.MinIntervalMs, ScrapeTarget.MaxIntervalMs);
        if (clamped != raw)
            warnings.Add($"{valueName}={raw} is out of range [{ScrapeTarget.MinIntervalMs}, {ScrapeTarget.MaxIntervalMs}]; clamped to {clamped}.");
        return clamped;
    }

    private static Uri LoadUrl(RegistryKey key, string valueName, Uri fallback, List<string> warnings)
    {
        if (key.GetValue(valueName) is not string raw || string.IsNullOrWhiteSpace(raw))
            return fallback;

        if (Uri.TryCreate(raw, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            return uri;

        warnings.Add($"{valueName}=\"{raw}\" is not a valid absolute http(s) URL; using default {fallback}.");
        return fallback;
    }

    private static WeatherSettings LoadWeather(RegistryKey key, List<string> warnings)
    {
        bool isEnabled = key.GetValue(WeatherEnabledValue) is int enabled && enabled == 1;
        object? name = key.GetValue(WeatherNameValue);
        object? detail = key.GetValue(WeatherDetailValue);
        object? latitude = key.GetValue(WeatherLatitudeValue);
        object? longitude = key.GetValue(WeatherLongitudeValue);
        if (name is null && detail is null && latitude is null && longitude is null)
            return new WeatherSettings(isEnabled, null);

        if (name is string regionName && !string.IsNullOrWhiteSpace(regionName)
            && TryParseDegrees(latitude, out double lat) && TryParseDegrees(longitude, out double lon))
        {
            var point = new GeoPoint(lat, lon);
            if (point.IsValid)
                return new WeatherSettings(isEnabled, new WeatherRegion(regionName, detail as string ?? "", point));
        }

        warnings.Add("Weather region is incomplete or invalid; using the Windows location.");
        return new WeatherSettings(isEnabled, null);
    }

    private static bool TryParseDegrees(object? value, out double degrees)
    {
        degrees = 0;
        return value is string text
            && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out degrees);
    }

    private void SaveWeather(RegistryKey key)
    {
        key.SetValue(WeatherEnabledValue, Weather.IsEnabled ? 1 : 0, RegistryValueKind.DWord);
        if (Weather.Region is not { } region)
        {
            foreach (string valueName in (string[])[WeatherNameValue, WeatherDetailValue, WeatherLatitudeValue, WeatherLongitudeValue])
                key.DeleteValue(valueName, throwOnMissingValue: false);
            return;
        }

        key.SetValue(WeatherNameValue, region.Name, RegistryValueKind.String);
        key.SetValue(WeatherDetailValue, region.Detail, RegistryValueKind.String);
        key.SetValue(WeatherLatitudeValue, region.Location.Latitude.ToString("R", CultureInfo.InvariantCulture), RegistryValueKind.String);
        key.SetValue(WeatherLongitudeValue, region.Location.Longitude.ToString("R", CultureInfo.InvariantCulture), RegistryValueKind.String);
    }

    /// <summary>Builds the two scrape targets this instance's settings describe.</summary>
    public IReadOnlyList<ScrapeTarget> CreateScrapeTargets() =>
    [
        new ScrapeTarget(MetricsProvider.WindowsExporter, WindowsExporterUrl, TimeSpan.FromMilliseconds(WindowsExporterIntervalMs)),
        new ScrapeTarget(MetricsProvider.LibreHardwareMonitor, LhmUrl, TimeSpan.FromMilliseconds(LhmIntervalMs)),
    ];

    public void Save()
    {
        using var key = Registry.CurrentUser.CreateSubKey(regPath);
        key.SetValue("FontFamilyName", FontFamilyName, RegistryValueKind.String);
        key.SetValue("FontSize",
            FontSize.ToString(System.Globalization.CultureInfo.InvariantCulture),
            RegistryValueKind.String);
        key.SetValue("IsCalendarExpanded", IsCalendarExpanded ? 1 : 0, RegistryValueKind.DWord);
        SaveWeather(key);
    }
}
