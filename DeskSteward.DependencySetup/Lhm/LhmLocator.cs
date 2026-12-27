using System.IO;
using System.Xml.Linq;

namespace DeskSteward.DependencySetup;

/// <summary>Finds the LibreHardwareMonitor executable to use.</summary>
internal sealed class LhmLocator(ITaskScheduler tasks, ILhmProcesses processes, IInstalledSoftware software, SetupFolders folders)
{
    private const string ExecutableName = "LibreHardwareMonitor.exe";
    private const string InstallFolderName = "LibreHardwareMonitor";
    private const string WingetPattern = "LibreHardwareMonitor.LibreHardwareMonitor_*";

    // This executable ends up in an elevated task, so a folder the user can write to is accepted
    // only when an elevated task already runs it: otherwise Setup would create a way to elevate.
    public LhmInstallation? Find(SessionUser user)
    {
        var alreadyElevated = TaskCommands(user, task => LogonTask.RunsElevatedFor(task, user))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Candidates(user).FirstOrDefault(found =>
            found.FileVersion >= Requirements.MinimumLhmVersion
            && (IsUnderProgramFiles(found.ExecutablePath) || alreadyElevated.Contains(found.ExecutablePath)));
    }

    /// <summary>The first executable that fails only the version requirement; used to carry its settings over.</summary>
    public LhmInstallation? FindOutdated(SessionUser user) =>
        Candidates(user).FirstOrDefault(found => found.FileVersion < Requirements.MinimumLhmVersion);

    internal static bool IsUnder(string path, string folder) =>
        Path.GetFullPath(path).StartsWith(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);

    // Existing executables in the order of preference, limited to locations the task account may run.
    private IEnumerable<LhmInstallation> Candidates(SessionUser user)
    {
        foreach (var path in Paths(user))
        {
            if (Path.IsPathFullyQualified(path)
                && (user.TaskAccount != TaskAccount.LocalSystem || IsUnderProgramFiles(path))
                && software.GetFileVersion(path) is { } version)
            {
                yield return new LhmInstallation(path, version);
            }
        }
    }

    private bool IsUnderProgramFiles(string path) =>
        IsUnder(path, folders.ProgramFiles) || IsUnder(path, folders.ProgramFilesX86);

    private IEnumerable<string> TaskCommands(SessionUser user, Func<XDocument, bool> include)
    {
        foreach (var name in (string[])[Requirements.LhmTaskName, $"{Requirements.LhmTaskName}-{user.Sid}"])
        {
            if (tasks.Read(name) is { } task && include(task) && LogonTask.GetExecutablePath(task) is { } command)
            {
                yield return command;
            }
        }
    }

    private IEnumerable<string> Paths(SessionUser user)
    {
        foreach (var path in TaskCommands(user, _ => true))
        {
            yield return path;
        }

        foreach (var path in processes.GetExecutablePaths())
        {
            yield return path;
        }

        yield return Path.Combine(folders.ProgramFiles, InstallFolderName, ExecutableName);

        var userPackages = Path.Combine(user.ProfilePath, "AppData", "Local", "Microsoft", "WinGet", "Packages");
        var machinePackages = Path.Combine(folders.ProgramFiles, "WinGet", "Packages");
        foreach (var packages in (string[])[userPackages, machinePackages])
        {
            if (!Directory.Exists(packages))
            {
                continue;
            }

            foreach (var folder in Directory.EnumerateDirectories(packages, WingetPattern))
            {
                yield return Path.Combine(folder, ExecutableName);
            }
        }
    }
}
