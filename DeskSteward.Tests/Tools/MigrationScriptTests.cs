using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Win32;
using DeskSteward.Infrastructure.Settings;
using DeskSteward.Models.Features;

namespace DeskSteward.Tests.Tools;

[Collection("OsState")]
public sealed class MigrationScriptTests : IDisposable
{
    private const string RecordFileName = "desktop-pins.json";
    private const string Records =
        """{"schemaVersion":1,"pins":[{"processName":"notepad","appUserModelId":"Sample.App"}]}""";

    private readonly string _rootKey = $@"Software\DeskStewardTests_Migration_{Guid.NewGuid():N}";
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("DeskStewardTests_Migration_");

    private string SourcePath => _rootKey + @"\Source";

    private string DestinationPath => _rootKey + @"\Destination";

    private string SourceState => Path.Combine(_temp.FullName, "source");

    private string DestinationState => Path.Combine(_temp.FullName, "destination");

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_rootKey, throwOnMissingSubKey: false);
        _temp.Delete(recursive: true);
    }

    [Fact]
    public async Task Migrate_FullFixture_StoreLoadsEveryItem()
    {
        string fixture = ReadFixture();
        SeedSource(fixture);

        await AssertRunSucceedsAsync();

        FeatureSettings loaded = new FeatureSettingsStore(TimeProvider.System, DestinationPath).Load();
        JsonObject actual = WithoutMigrationKeys(FeatureSettingsJson.Serialize(loaded));
        Assert.True(JsonNode.DeepEquals(WithoutMigrationKeys(fixture), actual), actual.ToJsonString());
        Assert.Equal(FeatureSettings.CurrentSchemaVersion, loaded.SchemaVersion);
        Assert.Equal(Records, File.ReadAllText(Path.Combine(DestinationState, RecordFileName)));
        string written = Assert.IsType<string>(ReadValue(DestinationPath, FeatureSettingsStore.ValueName));
        Assert.DoesNotContain("\r", written, StringComparison.Ordinal);
        Assert.DoesNotContain("isFirstLaunch", written, StringComparison.Ordinal);
        Assert.Contains("\"imeOnText\": \"あ\"", written, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, true, false, true, true)]
    [InlineData(true, false, true, false, false)]
    public async Task Migrate_EnablesOnlyFeaturesWithEnabledItems(
        bool invert, bool priority, bool pins, bool startupApps, bool hotkeys)
    {
        JsonNode source = JsonNode.Parse(ReadFixture())!;
        if (invert)
        {
            SetAll(source["processPriorityRules"]!, "isEnabled", false);
            SetAll(source["desktopPinRules"]!, "isEnabled", true);
            SetAll(source["startupApps"]!, "isEnabled", false);
            SetAll(source["hotkeySettings"]!["hotkeys"]!, "disable", true);
        }

        SeedSource(source.ToJsonString());

        await AssertRunSucceedsAsync();

        FeatureSwitches features = new FeatureSettingsStore(TimeProvider.System, DestinationPath).Load().Features;
        Assert.Equal(
            (priority, pins, startupApps, hotkeys),
            (features.ProcessPriority, features.DesktopPins, features.StartupApps, features.Hotkeys));
    }

    [Fact]
    public async Task Migrate_WithoutIndicatorVisibility_ShowsIndicator()
    {
        SeedSource("""{"schemaVersion":9}""");

        await AssertRunSucceedsAsync();

        FeatureSettings loaded = new FeatureSettingsStore(TimeProvider.System, DestinationPath).Load();
        Assert.True(loaded.MouseCursorIndicator.IsVisible);
    }

    [Fact]
    public async Task Migrate_KeepsSourceAndPreviousDestination()
    {
        string fixture = ReadFixture();
        SeedSource(fixture);
        SetValue(DestinationPath, FeatureSettingsStore.ValueName, "old settings");
        Directory.CreateDirectory(DestinationState);
        File.WriteAllText(Path.Combine(DestinationState, RecordFileName), "old records");

        await AssertRunSucceedsAsync();

        Assert.Equal(fixture, ReadValue(SourcePath, FeatureSettingsStore.ValueName));
        using (RegistryKey source = Registry.CurrentUser.OpenSubKey(SourcePath)!)
        {
            Assert.Single(source.GetValueNames());
        }

        Assert.Equal(Records, File.ReadAllText(Path.Combine(SourceState, RecordFileName)));
        Assert.Single(Directory.GetFiles(SourceState));

        using RegistryKey destination = Registry.CurrentUser.OpenSubKey(DestinationPath)!;
        string backup = Assert.Single(
            destination.GetValueNames(),
            n => n.StartsWith("settings.before-migration-", StringComparison.Ordinal));
        Assert.Equal("old settings", destination.GetValue(backup));
        string recordBackup = Assert.Single(
            Directory.GetFiles(DestinationState, RecordFileName + ".before-migration-*"));
        Assert.Equal("old records", File.ReadAllText(recordBackup));
    }

    [Fact]
    public async Task Migrate_WhatIf_WritesNothing()
    {
        SeedSource(ReadFixture());

        await AssertRunSucceedsAsync("-WhatIf");

        AssertNothingWritten();
    }

    [Theory]
    [InlineData("""{"schemaVersion":8}""")]
    [InlineData("""{"imeOnText":"a"}""")]
    public async Task Migrate_OtherSchemaVersion_FailsWithoutWriting(string json)
    {
        SeedSource(json);

        (int exitCode, string output) = await RunAsync();

        Assert.True(exitCode != 0, output);
        Assert.Contains("1.5.19", output, StringComparison.Ordinal);
        AssertNothingWritten();
    }

    [Theory]
    [InlineData("ja-JP", "有効にする機能:")]
    [InlineData("en-US", "Features to enable:")]
    [InlineData("fr-FR", "Features to enable:")]
    public async Task Migrate_MessagesFollowUICulture(string culture, string expected)
    {
        SeedSource(ReadFixture());
        string script = Path.Combine(FindRepositoryRoot(), "tools", "Migrate-KurokoSettings.ps1");
        string command =
            "[Console]::OutputEncoding = [Text.Encoding]::UTF8; " +
            $"[cultureinfo]::CurrentUICulture = '{culture}'; " +
            $"& {Quote(script)} -SourceKey {Quote(@"HKCU:\" + SourcePath)} " +
            $"-DestinationKey {Quote(@"HKCU:\" + DestinationPath)} " +
            $"-SourceStateDirectory {Quote(SourceState)} " +
            $"-DestinationStateDirectory {Quote(DestinationState)} " +
            "-SkipProcessCheck -WhatIf";

        (int exitCode, string output) = await RunPwshAsync(Encoding.UTF8, "-Command", command);

        Assert.True(exitCode == 0, output);
        Assert.Contains(expected, output, StringComparison.Ordinal);
        AssertNothingWritten();
    }

    private static string Quote(string value) => $"'{value.Replace("'", "''", StringComparison.Ordinal)}'";

    private static void SetAll(JsonNode items, string name, bool value)
    {
        foreach (JsonNode? item in items.AsArray())
        {
            item![name] = value;
        }
    }

    private static JsonObject WithoutMigrationKeys(string json)
    {
        JsonObject root = JsonNode.Parse(json)!.AsObject();
        root.Remove("schemaVersion");
        root.Remove("features");
        root.Remove("isFirstLaunch");
        return root;
    }

    private static object? ReadValue(string path, string name)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(path);
        return key?.GetValue(name);
    }

    private static void SetValue(string path, string name, string value)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(path);
        key.SetValue(name, value, RegistryValueKind.String);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "DeskSteward.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("DeskSteward.slnx was not found above the test output directory.");
    }

    private static string ReadFixture() => File.ReadAllText(
        Path.Combine(FindRepositoryRoot(), "DeskSteward.Tests", "fixtures", "settings-v9-full.json"));

    private static string? FindPwsh() => (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
        .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
        .Select(directory => Path.Combine(directory, "pwsh.exe"))
        .FirstOrDefault(File.Exists);

    private void SeedSource(string json)
    {
        SetValue(SourcePath, FeatureSettingsStore.ValueName, json);
        Directory.CreateDirectory(SourceState);
        File.WriteAllText(Path.Combine(SourceState, RecordFileName), Records);
    }

    private void AssertNothingWritten()
    {
        using RegistryKey? destination = Registry.CurrentUser.OpenSubKey(DestinationPath);
        Assert.Null(destination);
        Assert.False(Directory.Exists(DestinationState));
    }

    private async Task AssertRunSucceedsAsync(params string[] extraArguments)
    {
        (int exitCode, string output) = await RunAsync(extraArguments);
        Assert.True(exitCode == 0, output);
    }

    private Task<(int ExitCode, string Output)> RunAsync(params string[] extraArguments) =>
        RunPwshAsync(
            encoding: null,
            [
            "-File", Path.Combine(FindRepositoryRoot(), "tools", "Migrate-KurokoSettings.ps1"),
            "-SourceKey", @"HKCU:\" + SourcePath,
            "-DestinationKey", @"HKCU:\" + DestinationPath,
            "-SourceStateDirectory", SourceState,
            "-DestinationStateDirectory", DestinationState,
            "-SkipProcessCheck",
            .. extraArguments,
            ]);

    private static async Task<(int ExitCode, string Output)> RunPwshAsync(Encoding? encoding, params string[] arguments)
    {
        string? pwsh = FindPwsh();
        Assert.SkipUnless(pwsh is not null, "pwsh is not installed.");

        var start = new ProcessStartInfo(pwsh!)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = encoding,
            StandardErrorEncoding = encoding,
        };
        foreach (string argument in (string[])["-NoProfile", "-NonInteractive", .. arguments])
        {
            start.ArgumentList.Add(argument);
        }

        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        using Process process = Process.Start(start)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<string> error = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        return (process.ExitCode, await output + await error);
    }
}
