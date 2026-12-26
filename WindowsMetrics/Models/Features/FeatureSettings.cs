using System.Text.Json.Serialization;
using WindowsMetrics.Models.DesktopPins;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Overlays;
using WindowsMetrics.Models.Priority;
using WindowsMetrics.Models.StartupApps;

namespace WindowsMetrics.Models.Features;

/// <summary>Every setting of the integrated features, saved as one JSON document.</summary>
public sealed class FeatureSettings : IJsonOnDeserialized
{
    public const int CurrentSchemaVersion = 1;
    private const string DefaultImeOnText = "あ";
    private const string DefaultImeOffText = "A";

    [JsonPropertyName("schemaVersion")]
    [JsonPropertyOrder(0)]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    [JsonPropertyName("features")]
    [JsonPropertyOrder(1)]
    public FeatureSwitches Features { get; set; } = new();

    [JsonPropertyName("mouseCursorIndicator")]
    [JsonPropertyOrder(2)]
    public MouseCursorIndicatorSettings MouseCursorIndicator { get; set; } = new();

    [JsonPropertyName("imeOnText")]
    [JsonPropertyOrder(3)]
    public string ImeOnText { get; set; } = DefaultImeOnText;

    [JsonPropertyName("imeOffText")]
    [JsonPropertyOrder(4)]
    public string ImeOffText { get; set; } = DefaultImeOffText;

    [JsonPropertyName("processPriorityRules")]
    [JsonPropertyOrder(5)]
    public List<ProcessPriorityRule> ProcessPriorityRules { get; set; } = [];

    [JsonPropertyName("pollingIntervalSeconds")]
    [JsonPropertyOrder(6)]
    public int PollingIntervalSeconds { get; set; } = 1;

    [JsonPropertyName("logLevel")]
    [JsonPropertyOrder(7)]
    public LogLevel LogLevel { get; set; } = LogLevel.Warn;

    [JsonPropertyName("pixelVerificationIntervalMs")]
    [JsonPropertyOrder(8)]
    public int PixelVerificationIntervalMs { get; set; } = 2000;

    [JsonPropertyName("hotkeySettings")]
    [JsonPropertyOrder(9)]
    public HotkeySettings HotkeySettings { get; set; } = new();

    [JsonPropertyName("backgroundImage")]
    [JsonPropertyOrder(10)]
    public BackgroundImageSettings BackgroundImage { get; set; } = new();

    [JsonPropertyName("desktopPinRules")]
    [JsonPropertyOrder(11)]
    public List<DesktopPinRule> DesktopPinRules { get; set; } = [];

    [JsonPropertyName("startupApps")]
    [JsonPropertyOrder(12)]
    public List<StartupApp> StartupApps { get; set; } = [];

    void IJsonOnDeserialized.OnDeserialized() => Clamp();

    /// <summary>Rounds values into their ranges and drops entries over the limits.</summary>
    public void Clamp()
    {
        SchemaVersion = CurrentSchemaVersion;
        Features ??= new FeatureSwitches();
        ClampIndicator();
        ClampPriority();
        ClampLists();
        ClampHotkeys();
        ClampBackgroundImage();
    }

    public FeatureSettings Clone() => new()
    {
        SchemaVersion = SchemaVersion,
        Features = Features.Clone(),
        MouseCursorIndicator = MouseCursorIndicator.Clone(),
        ImeOnText = ImeOnText,
        ImeOffText = ImeOffText,
        ProcessPriorityRules = [.. ProcessPriorityRules.Select(r => r.Clone())],
        PollingIntervalSeconds = PollingIntervalSeconds,
        LogLevel = LogLevel,
        PixelVerificationIntervalMs = PixelVerificationIntervalMs,
        HotkeySettings = HotkeySettings.Clone(),
        BackgroundImage = BackgroundImage.Clone(),
        DesktopPinRules = [.. DesktopPinRules.Select(r => r.Clone())],
        StartupApps = [.. StartupApps.Select(a => a.Clone())],
    };

    private void ClampIndicator()
    {
        MouseCursorIndicator ??= new MouseCursorIndicatorSettings();
        MouseCursorIndicator.Size = Math.Clamp(MouseCursorIndicator.Size, 20.0, 100.0);
        MouseCursorIndicator.Opacity = Math.Clamp(MouseCursorIndicator.Opacity, 0.1, 1.0);
        ImeOnText = ClampText(ImeOnText, DefaultImeOnText);
        ImeOffText = ClampText(ImeOffText, DefaultImeOffText);
        PixelVerificationIntervalMs = Math.Clamp(PixelVerificationIntervalMs, 0, 60000);
        if (!Enum.IsDefined(LogLevel))
        {
            LogLevel = LogLevel.Warn;
        }
    }

    private void ClampPriority()
    {
        PollingIntervalSeconds = Math.Clamp(
            PollingIntervalSeconds, FeatureLimits.MinPollingIntervalSeconds, FeatureLimits.MaxPollingIntervalSeconds);
        ProcessPriorityRules = Limit(ProcessPriorityRules, FeatureLimits.MaxPriorityRules);
        foreach (ProcessPriorityRule rule in ProcessPriorityRules)
        {
            rule.ProcessName ??= string.Empty;
            rule.MaxBackoffExponent = Math.Clamp(rule.MaxBackoffExponent, 0, 10);
        }
    }

    private void ClampLists()
    {
        DesktopPinRules = Limit(DesktopPinRules, FeatureLimits.MaxDesktopPinRules);
        foreach (DesktopPinRule rule in DesktopPinRules)
        {
            rule.ProcessName ??= string.Empty;
        }

        StartupApps = Limit(StartupApps, FeatureLimits.MaxStartupApps);
        foreach (StartupApp app in StartupApps)
        {
            app.ExePath ??= string.Empty;
            app.Arguments ??= string.Empty;
            if (app.Placement is { Width: < 1 } or { Height: < 1 })
            {
                app.Placement = null;
            }
            else if (app.Placement is { Desktop: < 0 } placement)
            {
                app.Placement = placement with { Desktop = 0 };
            }
        }
    }

    private void ClampHotkeys()
    {
        HotkeySettings ??= new HotkeySettings();
        HotkeySettings.Hotkeys = Limit(HotkeySettings.Hotkeys, FeatureLimits.MaxHotkeys);
        HotkeySettings.Categories = Limit(HotkeySettings.Categories, FeatureLimits.MaxHotkeyCategories);
        foreach (HotkeyEntry entry in HotkeySettings.Hotkeys)
        {
            if (entry.Category is < 0 or > 39)
            {
                entry.Category = 0;
            }
            entry.Sequence?.Clamp();
            if (entry.Sequence is { Following.Count: 0 })
            {
                entry.Sequence = null;
            }
        }

        HotkeyGlobalOptions options = HotkeySettings.GlobalOptions ??= new HotkeyGlobalOptions();
        options.MouseDelayMs = Math.Clamp(options.MouseDelayMs, 0, 1000);
        options.ForegroundExcludeProcesses =
            Limit(options.ForegroundExcludeProcesses, FeatureLimits.MaxForegroundExcludeProcesses);
    }

    private void ClampBackgroundImage()
    {
        BackgroundImage ??= new BackgroundImageSettings();
        BackgroundImage.Size = Math.Clamp(
            BackgroundImage.Size, FeatureLimits.BackgroundImageMinSize, FeatureLimits.BackgroundImageMaxSize);
        BackgroundImage.Opacity = Math.Clamp(BackgroundImage.Opacity, 0.1, 1.0);
        BackgroundImage.ImagePath = (BackgroundImage.ImagePath ?? string.Empty).Trim();

        if (BackgroundImage.Position is not { } position)
        {
            return;
        }
        if (!double.IsFinite(position.OffsetX) || !double.IsFinite(position.OffsetY) || !Enum.IsDefined(position.Anchor))
        {
            BackgroundImage.Position = null;
            return;
        }
        BackgroundImage.Position = position with
        {
            MonitorId = (position.MonitorId ?? string.Empty).Trim(),
            OffsetX = Math.Clamp(position.OffsetX, 0, FeatureLimits.BackgroundImageMaxPositionOffset),
            OffsetY = Math.Clamp(position.OffsetY, 0, FeatureLimits.BackgroundImageMaxPositionOffset),
        };
    }

    // A list read from JSON can be null or hold null elements.
    private static List<T> Limit<T>(List<T>? items, int max) where T : class =>
        items is null ? [] : [.. items.Where(i => i is not null).Take(max)];

    private static string ClampText(string? source, string fallback)
    {
        string trimmed = CppTrim.Trim(source ?? string.Empty);
        if (trimmed.Length == 0)
        {
            return fallback;
        }
        return trimmed.Length > FeatureLimits.MaxIndicatorTextChars
            ? trimmed[..FeatureLimits.MaxIndicatorTextChars]
            : trimmed;
    }
}
