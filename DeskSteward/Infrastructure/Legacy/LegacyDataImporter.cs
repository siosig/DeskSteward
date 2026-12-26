using System.IO;
using Microsoft.Win32;
using DeskSteward.Infrastructure.Settings;
using DeskSteward.Services.Diagnostics;

namespace DeskSteward.Infrastructure.Legacy;

/// <summary>Copies the settings and state files of the previous app name, without overwriting or changing the source.</summary>
internal sealed class LegacyDataImporter(
    string sourceRegPath, string destinationRegPath,
    string sourceStateDirectory, string destinationStateDirectory)
{
    public const string CompletedValueName = "LegacyImportCompleted";
    private const string TemporarySuffix = ".importing";
    private const string StateFolder = "state";
    private const string AppFolder = "DeskSteward";

    // Written by the installer at the top level, so they belong to the old installation only.
    private static readonly HashSet<string> InstallerValueNames =
        [with(StringComparer.OrdinalIgnoreCase), "StartMenuShortcut", "Installed"];

    public static LegacyDataImporter CreateDefault()
    {
        string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new LegacyDataImporter(
            LegacyNames.RegistryPath,
            AppSettings.DefaultRegPath,
            Path.Combine(localData, LegacyNames.LocalDataFolder, StateFolder),
            Path.Combine(localData, AppFolder, StateFolder));
    }

    /// <summary>Returns true if the import is complete, now or from an earlier start.</summary>
    public bool Import()
    {
        try
        {
            if (IsCompleted()) return true;

            int valueCount = CopyRegistry();
            int fileCount = CopyStateFiles();
            MarkCompleted();

            if (valueCount > 0 || fileCount > 0)
            {
                FeatureLog.Settings.Information(
                    "Imported {ValueCount} registry values and {FileCount} state files from the previous version",
                    valueCount, fileCount);
            }

            return true;
        }
        catch (Exception ex)
        {
            FeatureLog.Settings.Error(ex, "Failed to import data from the previous version; it is retried on the next start");
            return false;
        }
    }

    private bool IsCompleted()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(destinationRegPath);
        return key?.GetValue(CompletedValueName) is 1;
    }

    private void MarkCompleted()
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(destinationRegPath);
        key.SetValue(CompletedValueName, 1, RegistryValueKind.DWord);
    }

    private int CopyRegistry()
    {
        using RegistryKey? source = Registry.CurrentUser.OpenSubKey(sourceRegPath);
        if (source is null) return 0;

        using RegistryKey destination = Registry.CurrentUser.CreateSubKey(destinationRegPath);
        return CopyKey(source, destination, InstallerValueNames);
    }

    private static int CopyKey(RegistryKey source, RegistryKey destination, HashSet<string>? excludedNames)
    {
        int count = CopyValues(source, destination, excludedNames);
        foreach (string name in source.GetSubKeyNames())
        {
            using RegistryKey sourceChild = source.OpenSubKey(name)
                ?? throw new IOException($"Registry subkey '{name}' disappeared during the import.");
            using RegistryKey destinationChild = destination.CreateSubKey(name);
            count += CopyKey(sourceChild, destinationChild, excludedNames: null);
        }

        return count;
    }

    private static int CopyValues(RegistryKey source, RegistryKey destination, HashSet<string>? excludedNames)
    {
        var existing = new HashSet<string>(destination.GetValueNames(), StringComparer.OrdinalIgnoreCase);
        int count = 0;
        foreach (string name in source.GetValueNames())
        {
            if (existing.Contains(name) || excludedNames?.Contains(name) == true) continue;

            object? value = source.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (value is null) continue;

            destination.SetValue(name, value, source.GetValueKind(name));
            count++;
        }

        return count;
    }

    private int CopyStateFiles()
    {
        if (!Directory.Exists(sourceStateDirectory)) return 0;

        int count = 0;
        foreach (string sourceFile in Directory.EnumerateFiles(sourceStateDirectory, "*.json"))
        {
            string destinationFile = Path.Combine(destinationStateDirectory, Path.GetFileName(sourceFile));
            if (File.Exists(destinationFile)) continue;

            // Copy under a temporary name first so that an interrupted copy never looks complete.
            Directory.CreateDirectory(destinationStateDirectory);
            string temporaryFile = destinationFile + TemporarySuffix;
            File.Copy(sourceFile, temporaryFile, overwrite: true);
            File.Move(temporaryFile, destinationFile);
            count++;
        }

        return count;
    }
}
