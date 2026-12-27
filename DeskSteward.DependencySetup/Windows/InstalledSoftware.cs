using System.Collections.Immutable;
using System.Diagnostics;
using Microsoft.Win32;

namespace DeskSteward.DependencySetup;

internal sealed class InstalledSoftware : IInstalledSoftware
{
    private const string PawnIoUninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO";

    public ImmutableArray<string> GetDesktopRuntimeVersions()
    {
        string folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "dotnet", "shared", "Microsoft.WindowsDesktop.App");
        return Directory.Exists(folder)
            ? [.. Directory.EnumerateDirectories(folder).Select(path => Path.GetFileName(path))]
            : [];
    }

    public Version? GetPawnIoVersion() =>
        ReadPawnIoVersion(RegistryView.Registry64) ?? ReadPawnIoVersion(RegistryView.Registry32);

    public Version? GetFileVersion(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        // A link carries no version resource, and File.Exists is true even when its target is gone.
        string target = new FileInfo(path).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? path;
        if (!File.Exists(target))
        {
            return null;
        }

        FileVersionInfo info = FileVersionInfo.GetVersionInfo(target);
        return new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart);
    }

    private static Version? ReadPawnIoVersion(RegistryView view)
    {
        using RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
        using RegistryKey? key = root.OpenSubKey(PawnIoUninstallKey);
        return Version.TryParse(key?.GetValue("DisplayVersion") as string, out Version? version) ? version : null;
    }
}
