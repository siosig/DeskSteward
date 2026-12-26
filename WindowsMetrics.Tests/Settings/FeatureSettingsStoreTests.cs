using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Win32;
using WindowsMetrics.Infrastructure.Settings;
using WindowsMetrics.Models.Features;
using WindowsMetrics.Models.Hotkeys;
using WindowsMetrics.Models.Overlays;
using WindowsMetrics.Models.StartupApps;

namespace WindowsMetrics.Tests.Settings;

[Collection("OsState")]
public sealed class FeatureSettingsStoreTests : IDisposable
{
    private const string BrokenName = "settings.broken-20260102-030405";

    private readonly string _regPath = $@"Software\WindowsMetrics.Tests\FeatureSettings\{Guid.NewGuid():N}";
    private readonly FeatureSettingsStore _store;

    public FeatureSettingsStoreTests() => _store = new FeatureSettingsStore(new FixedTimeProvider(), _regPath);

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_regPath, throwOnMissingSubKey: false);

    [Fact]
    public void Load_WithoutValue_ReturnsDefaults()
    {
        FeatureSettings settings = _store.Load();

        Assert.Equal(FeatureSettingsJson.Serialize(new FeatureSettings()), FeatureSettingsJson.Serialize(settings));
    }

    [Theory]
    [InlineData("{ broken")]
    [InlineData("null")]
    [InlineData("""{"pollingIntervalSeconds":"one"}""")]
    public void Load_BrokenText_MovesValueAsideAndReturnsDefaults(string text) =>
        AssertMovedAside(text, RegistryValueKind.String);

    [Fact]
    public void Load_NonStringValue_MovesValueAsideAndReturnsDefaults() =>
        AssertMovedAside(5, RegistryValueKind.DWord);

    [Fact]
    public void Load_UnreadableRegistry_ReturnsDefaultsAndSaveReturnsFalse()
    {
        // A key name over 255 characters makes every registry call fail.
        var store = new FeatureSettingsStore(new FixedTimeProvider(), new string('a', 300));

        Assert.Equal(1, store.Load().PollingIntervalSeconds);
        Assert.False(store.Save(new FeatureSettings()));
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var settings = new FeatureSettings { ImeOnText = "か", LogLevel = LogLevel.Debug };
        settings.Features.Hotkeys = true;
        settings.HotkeySettings.Hotkeys.Add(new HotkeyEntry { Exe = "C:/a.exe" });
        settings.BackgroundImage.Position =
            new BackgroundImagePosition("DISPLAY1", BackgroundImageAnchor.BottomRight, 24.0, 16.0);

        Assert.True(_store.Save(settings));

        Assert.Equal(FeatureSettingsJson.Serialize(settings), FeatureSettingsJson.Serialize(_store.Load()));
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(_regPath);
        Assert.Equal(FeatureSettingsJson.Serialize(settings), key?.GetValue(FeatureSettingsStore.ValueName));
    }

    [Fact]
    public void Fixture_RoundTripsByteForByte()
    {
        // A checkout may convert the fixture to CRLF.
        string fixture = File.ReadAllText(FixturePath()).ReplaceLineEndings("\n");

        Assert.Equal(fixture, FeatureSettingsJson.Serialize(FeatureSettingsJson.Deserialize(fixture)));
    }

    [Fact]
    public void Deserialize_AllowsCommentsAndTrailingCommas()
    {
        FeatureSettings settings = FeatureSettingsJson.Deserialize("""
            {
              // comment
              "pollingIntervalSeconds": 5,
            }
            """);

        Assert.Equal(5, settings.PollingIntervalSeconds);
    }

    [Fact]
    public void Serialize_TopLevelKeyOrder_MatchesContract()
    {
        using JsonDocument doc = SerializeToDocument(new FeatureSettings());

        AssertKeyOrder(
            doc.RootElement,
            "schemaVersion", "features", "mouseCursorIndicator", "imeOnText", "imeOffText",
            "processPriorityRules", "pollingIntervalSeconds", "logLevel", "pixelVerificationIntervalMs",
            "hotkeySettings", "backgroundImage", "desktopPinRules", "startupApps");
        AssertKeyOrder(
            doc.RootElement.GetProperty("features"), "processPriority", "desktopPins", "startupApps", "hotkeys");
    }

    [Fact]
    public void Serialize_NestedKeyOrder_MatchesContract()
    {
        var settings = new FeatureSettings();
        settings.StartupApps.Add(new StartupApp { Placement = new WindowPlacement { Width = 1, Height = 1 } });
        var entry = new HotkeyEntry();
        entry.SetCommands([new HotkeyCommand { Cmd = 117 }, new HotkeyCommand { Cmd = 2 }], 100);
        settings.HotkeySettings.Hotkeys.Add(entry);
        settings.BackgroundImage.Position =
            new BackgroundImagePosition("DISPLAY1", BackgroundImageAnchor.BottomRight, 24.0, 16.0);

        using JsonDocument doc = SerializeToDocument(settings);
        JsonElement root = doc.RootElement;

        JsonElement app = root.GetProperty("startupApps")[0];
        AssertKeyOrder(app, "exePath", "arguments", "isEnabled", "placement");
        AssertKeyOrder(app.GetProperty("placement"), "desktop", "x", "y", "width", "height", "state");
        AssertKeyOrder(
            root.GetProperty("mouseCursorIndicator"), "isVisible", "size", "opacity", "offsetX", "offsetY");
        JsonElement hotkeys = root.GetProperty("hotkeySettings");
        AssertKeyOrder(hotkeys, "hotkeys", "categories", "globalOptions");
        AssertKeyOrder(
            hotkeys.GetProperty("globalOptions"),
            "hookMode", "distinguishLeftRightModifiers", "foregroundExcludeProcesses", "mouseDelayMs",
            "playSoundOnExecution");
        JsonElement sequence = hotkeys.GetProperty("hotkeys")[0].GetProperty("sequence");
        AssertKeyOrder(sequence, "intervalMs", "following");
        AssertKeyOrder(sequence.GetProperty("following")[0], "cmd", "args");
        JsonElement background = root.GetProperty("backgroundImage");
        AssertKeyOrder(background, "isVisible", "size", "opacity", "imagePath", "position");
        AssertKeyOrder(background.GetProperty("position"), "monitorId", "anchor", "offsetX", "offsetY");
    }

    [Fact]
    public void Serialize_Defaults_UsesSavedForm()
    {
        string json = FeatureSettingsJson.Serialize(new FeatureSettings());

        Assert.Contains("\"schemaVersion\": 1,", json);
        Assert.Contains("\n  \"mouseCursorIndicator\"", json);
        Assert.Contains("\"processPriorityRules\": []", json);
        Assert.Contains("\"position\": null", json);
        Assert.Contains("\"imagePath\": \"\"", json);
        Assert.Contains("\"あ\"", json);
        Assert.EndsWith("}\n", json);
        Assert.DoesNotContain("\r", json);
    }

    [Theory]
    [InlineData(32.0, "32.0")]
    [InlineData(128.0, "128.0")]
    [InlineData(512.0, "512.0")]
    public void Serialize_IntegralDoubles_KeepDecimalPoint(double size, string expected)
    {
        var settings = new FeatureSettings();
        settings.BackgroundImage.Size = size;
        settings.BackgroundImage.Position =
            new BackgroundImagePosition("DISPLAY1", BackgroundImageAnchor.TopLeft, 24.0, 16.0);

        string json = FeatureSettingsJson.Serialize(settings);

        Assert.Contains($"\"size\": {expected}", json);
        Assert.Contains("\"offsetX\": 24.0", json);
        Assert.Contains("\"offsetY\": 16.0", json);
    }

    [Fact]
    public void Serialize_EscapesBackslashButNotSlash()
    {
        const string MonitorId = @"\\?\DISPLAY#GSM1388#4&125707d6&0&UID8388688#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";
        var settings = new FeatureSettings();
        settings.HotkeySettings.Hotkeys.Add(new HotkeyEntry { Exe = "C:/path/to/app.exe" });
        settings.BackgroundImage.Position =
            new BackgroundImagePosition(MonitorId, BackgroundImageAnchor.BottomRight, 24.0, 16.0);

        string json = FeatureSettingsJson.Serialize(settings);

        Assert.Contains("C:/path/to/app.exe", json);
        Assert.Contains($"\"monitorId\": \"{MonitorId.Replace("\\", "\\\\")}\"", json);
        Assert.Equal(MonitorId, FeatureSettingsJson.Deserialize(json).BackgroundImage.Position?.MonitorId);
    }

    [Fact]
    public void Serialize_SingleCommandEntry_OmitsSequence()
    {
        var settings = new FeatureSettings();
        settings.HotkeySettings.Hotkeys.Add(new HotkeyEntry { Cmd = 2 });

        Assert.DoesNotContain("\"sequence\"", FeatureSettingsJson.Serialize(settings));
    }

    [Fact]
    public void Deserialize_IgnoresUnknownKeysAndFillsMissingOnes()
    {
        FeatureSettings settings = FeatureSettingsJson.Deserialize(
            """{"schemaVersion":2,"isFirstLaunch":false,"logLevel":"warn","someFutureField":"ignored"}""");

        Assert.Equal(FeatureSettings.CurrentSchemaVersion, settings.SchemaVersion);
        Assert.Equal(LogLevel.Warn, settings.LogLevel);
        Assert.False(settings.Features.Hotkeys);
    }

    [Fact]
    public void Deserialize_SequenceWithoutInterval_UsesDefaultAndDropsEmptyFollowing()
    {
        FeatureSettings settings = FeatureSettingsJson.Deserialize("""
            {"hotkeySettings":{"hotkeys":[
              {"cmd":117,"sequence":{"following":[{"cmd":2,"args":""}]}},
              {"cmd":117,"sequence":{"following":[]}}
            ]}}
            """);

        Assert.Equal(CommandSequence.DefaultIntervalMs, settings.HotkeySettings.Hotkeys[0].Sequence?.IntervalMs);
        Assert.Null(settings.HotkeySettings.Hotkeys[1].Sequence);
    }

    private void AssertMovedAside(object value, RegistryValueKind kind)
    {
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(_regPath))
        {
            key.SetValue(FeatureSettingsStore.ValueName, value, kind);
        }

        FeatureSettings settings = _store.Load();

        Assert.Equal(1, settings.PollingIntervalSeconds);
        using RegistryKey? after = Registry.CurrentUser.OpenSubKey(_regPath);
        Assert.Null(after?.GetValue(FeatureSettingsStore.ValueName));
        Assert.Equal(value, after?.GetValue(BrokenName));
    }

    private static JsonDocument SerializeToDocument(FeatureSettings settings) =>
        JsonDocument.Parse(FeatureSettingsJson.Serialize(settings));

    private static void AssertKeyOrder(JsonElement element, params string[] expected) =>
        Assert.Equal(expected, element.EnumerateObject().Select(p => p.Name).ToArray());

    private static string FixturePath([CallerFilePath] string testFile = "") =>
        Path.Combine(Path.GetDirectoryName(testFile)!, "..", "fixtures", "settings-v1-sample.json");

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
