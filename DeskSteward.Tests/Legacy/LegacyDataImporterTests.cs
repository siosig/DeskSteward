using System.IO;
using Microsoft.Win32;
using DeskSteward.Infrastructure.Legacy;

namespace DeskSteward.Tests.Legacy;

[Collection("OsState")]
public sealed class LegacyDataImporterTests : IDisposable
{
    private const string Unexpanded = @"%TEMP%\legacy";
    private static readonly byte[] Binary = [1, 2, 3];

    private readonly string _rootPath = $@"Software\DeskStewardTests_Legacy_{Guid.NewGuid():N}";
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("DeskStewardTests_Legacy_");

    private string SourcePath => _rootPath + @"\Source";
    private string DestinationPath => _rootPath + @"\Destination";
    private string SourceState => Path.Combine(_folder.FullName, "source", "state");
    private string DestinationState => Path.Combine(_folder.FullName, "destination", "state");

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_rootPath, throwOnMissingSubKey: false);
        _folder.Delete(recursive: true);
    }

    [Fact]
    public void Import_Registry_CopiesValuesAndSubKeysKeepingKinds()
    {
        SetValue(SourcePath, "Text", "hello", RegistryValueKind.String);
        SetValue(SourcePath, "Number", 42, RegistryValueKind.DWord);
        SetValue(SourcePath, "Data", Binary, RegistryValueKind.Binary);
        SetValue(SourcePath, "Path", Unexpanded, RegistryValueKind.ExpandString);
        SetValue(SourcePath + @"\Features", "settings", "{}", RegistryValueKind.String);
        SetValue(SourcePath + @"\Features\Nested", "Installed", 7, RegistryValueKind.DWord);

        Assert.True(CreateImporter().Import());

        AssertValue(DestinationPath, "Text", "hello", RegistryValueKind.String);
        AssertValue(DestinationPath, "Number", 42, RegistryValueKind.DWord);
        AssertValue(DestinationPath, "Data", Binary, RegistryValueKind.Binary);
        AssertValue(DestinationPath, "Path", Unexpanded, RegistryValueKind.ExpandString);
        AssertValue(DestinationPath + @"\Features", "settings", "{}", RegistryValueKind.String);
        AssertValue(DestinationPath + @"\Features\Nested", "Installed", 7, RegistryValueKind.DWord);
    }

    [Fact]
    public void Import_LeavesSourceUnchanged()
    {
        SetValue(SourcePath, "Path", Unexpanded, RegistryValueKind.ExpandString);
        SetValue(SourcePath, "Installed", 1, RegistryValueKind.DWord);
        WriteFile(SourceState, "a.json", "source");

        Assert.True(CreateImporter().Import());

        using RegistryKey key = Registry.CurrentUser.OpenSubKey(SourcePath)!;
        Assert.Equal(["Installed", "Path"], key.GetValueNames().Order(StringComparer.Ordinal));
        AssertValue(SourcePath, "Path", Unexpanded, RegistryValueKind.ExpandString);
        AssertValue(SourcePath, "Installed", 1, RegistryValueKind.DWord);
        Assert.Equal(["a.json"], FileNames(SourceState));
        Assert.Equal("source", File.ReadAllText(Path.Combine(SourceState, "a.json")));
    }

    [Fact]
    public void Import_DoesNotOverwriteExistingValuesOrFiles()
    {
        SetValue(SourcePath, "Text", "old", RegistryValueKind.String);
        SetValue(SourcePath + @"\Features", "settings", "old", RegistryValueKind.String);
        SetValue(DestinationPath, "TEXT", "new", RegistryValueKind.String);
        SetValue(DestinationPath + @"\Features", "settings", "new", RegistryValueKind.String);
        WriteFile(SourceState, "a.json", "old");
        WriteFile(DestinationState, "a.json", "new");

        Assert.True(CreateImporter().Import());

        AssertValue(DestinationPath, "Text", "new", RegistryValueKind.String);
        AssertValue(DestinationPath + @"\Features", "settings", "new", RegistryValueKind.String);
        Assert.Equal("new", File.ReadAllText(Path.Combine(DestinationState, "a.json")));
    }

    [Fact]
    public void Import_SkipsTopLevelInstallerValues()
    {
        SetValue(SourcePath, "StartMenuShortcut", 1, RegistryValueKind.DWord);
        SetValue(SourcePath, "Installed", 1, RegistryValueKind.DWord);

        Assert.True(CreateImporter().Import());

        using RegistryKey key = Registry.CurrentUser.OpenSubKey(DestinationPath)!;
        Assert.Equal([LegacyDataImporter.CompletedValueName], key.GetValueNames());
    }

    [Fact]
    public void Import_CopiesOnlyJsonFilesAndReplacesLeftoverTemporaryFile()
    {
        WriteFile(SourceState, "a.json", "content");
        WriteFile(SourceState, "b.txt", "other");
        WriteFile(DestinationState, "a.json.importing", "partial");

        Assert.True(CreateImporter().Import());

        Assert.Equal(["a.json"], FileNames(DestinationState));
        Assert.Equal("content", File.ReadAllText(Path.Combine(DestinationState, "a.json")));
    }

    [Fact]
    public void Import_WithoutOldData_MarksCompleted()
    {
        Assert.True(CreateImporter().Import());

        AssertValue(DestinationPath, LegacyDataImporter.CompletedValueName, 1, RegistryValueKind.DWord);
    }

    [Fact]
    public void Import_WhenAlreadyCompleted_CopiesNothing()
    {
        SetValue(DestinationPath, LegacyDataImporter.CompletedValueName, 1, RegistryValueKind.DWord);
        SetValue(SourcePath, "Text", "old", RegistryValueKind.String);
        WriteFile(SourceState, "a.json", "old");

        Assert.True(CreateImporter().Import());

        using RegistryKey key = Registry.CurrentUser.OpenSubKey(DestinationPath)!;
        Assert.Null(key.GetValue("Text"));
        Assert.False(Directory.Exists(DestinationState));
    }

    [Fact]
    public void Import_WhenCopyFails_ReturnsFalseAndSucceedsOnRetry()
    {
        SetValue(SourcePath, "Text", "old", RegistryValueKind.String);
        WriteFile(SourceState, "a.json", "old");
        // A regular file where the state folder belongs makes the folder impossible to create.
        WriteFile(Path.GetDirectoryName(DestinationState)!, "state", "blocker");

        Assert.False(CreateImporter().Import());

        using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(DestinationPath))
        {
            Assert.Null(key?.GetValue(LegacyDataImporter.CompletedValueName));
        }

        File.Delete(DestinationState);

        Assert.True(CreateImporter().Import());
        AssertValue(DestinationPath, LegacyDataImporter.CompletedValueName, 1, RegistryValueKind.DWord);
        Assert.Equal("old", File.ReadAllText(Path.Combine(DestinationState, "a.json")));
    }

    [Fact]
    public void Import_WhenMarkIsZero_Imports()
    {
        SetValue(DestinationPath, LegacyDataImporter.CompletedValueName, 0, RegistryValueKind.DWord);
        SetValue(SourcePath, "Text", "old", RegistryValueKind.String);

        Assert.True(CreateImporter().Import());

        AssertValue(DestinationPath, "Text", "old", RegistryValueKind.String);
        AssertValue(DestinationPath, LegacyDataImporter.CompletedValueName, 1, RegistryValueKind.DWord);
    }

    private LegacyDataImporter CreateImporter() =>
        new(SourcePath, DestinationPath, SourceState, DestinationState);

    private static void SetValue(string path, string name, object value, RegistryValueKind kind)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(path);
        key.SetValue(name, value, kind);
    }

    private static void AssertValue(string path, string name, object expected, RegistryValueKind kind)
    {
        using RegistryKey key = Registry.CurrentUser.OpenSubKey(path)!;
        Assert.Equal(kind, key.GetValueKind(name));
        Assert.Equal(expected, key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames));
    }

    private static void WriteFile(string directory, string name, string content)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, name), content);
    }

    private static IEnumerable<string?> FileNames(string directory) =>
        Directory.EnumerateFiles(directory).Select(Path.GetFileName).Order(StringComparer.Ordinal);
}
