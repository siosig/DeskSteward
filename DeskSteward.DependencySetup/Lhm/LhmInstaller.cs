using System.IO;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace DeskSteward.DependencySetup;

/// <summary>Installs the bundled LibreHardwareMonitor under Program Files.</summary>
internal sealed class LhmInstaller(LhmLocator locator, ILhmProcesses processes, SetupFolders folders, SetupLog log)
{
    public void Install(SessionUser user, string zipPath)
    {
        if (locator.Find(user) is { } usable)
        {
            log.Info($"LibreHardwareMonitor {usable.FileVersion} is already at {usable.ExecutablePath}.");
            return;
        }

        var target = Path.Combine(folders.ProgramFiles, "LibreHardwareMonitor");
        var staging = $"{target}.new-{Guid.NewGuid():N}";
        try
        {
            ZipFile.ExtractToDirectory(zipPath, staging);
            CopyOutdatedConfig(user, staging);
            Replace(target, staging);
        }
        catch (Exception exception) when (exception
            is IOException or UnauthorizedAccessException or InvalidDataException or DependencySetupException)
        {
            log.Error("LibreHardwareMonitor could not be installed.", exception);
            TryDelete(staging);
            if (exception is DependencySetupException)
            {
                throw;
            }

            throw new DependencySetupException(
                "LibreHardwareMonitor could not be installed.", SetupRemedies.CheckLog, exception);
        }

        log.Info($"LibreHardwareMonitor was installed in {target}.");
    }

    private void CopyOutdatedConfig(SessionUser user, string staging)
    {
        if (locator.FindOutdated(user) is not { } outdated || !File.Exists(outdated.ConfigPath))
        {
            return;
        }

        // The old folder may be writable by the user. A link or junction is not followed, and only the
        // key/value settings are rewritten, so this elevated process cannot be made to publish another file.
        try
        {
            using var source = LinkFreeFile.OpenRead(outdated.ConfigPath);
            if (source is null)
            {
                log.Warn("The settings of the old LibreHardwareMonitor were not carried over: its path is a link.");
                return;
            }

            var entries = XDocument.Load(source)
                .Element("configuration")?.Elements("appSettings").Elements("add")
                .Select(entry => (Key: (string?)entry.Attribute("key"), Value: (string?)entry.Attribute("value")))
                .Where(entry => entry.Key is not null && entry.Value is not null)
                .ToList();
            if (entries is { Count: > 0 })
            {
                new XDocument(new XElement("configuration", new XElement("appSettings", entries.Select(entry =>
                    new XElement("add", new XAttribute("key", entry.Key!), new XAttribute("value", entry.Value!))))))
                    .Save(Path.Combine(staging, Path.GetFileName(outdated.ConfigPath)));
            }
        }
        catch (XmlException exception)
        {
            log.Warn($"The settings of the old LibreHardwareMonitor were not carried over: line {exception.LineNumber}.");
        }
    }

    private void Replace(string target, string staging)
    {
        if (!Directory.Exists(target))
        {
            Directory.Move(staging, target);
            return;
        }

        if (processes.GetExecutablePaths().Any(path => LhmLocator.IsUnder(path, target)))
        {
            processes.StopAll();
        }

        var old = $"{target}.old-{Guid.NewGuid():N}";
        Directory.Move(target, old);
        try
        {
            Directory.Move(staging, target);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Directory.Move(old, target);
            throw;
        }

        TryDelete(old);
    }

    // A leftover folder is harmless, so it must not hide the outcome of the installation.
    private void TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            log.Warn($"Could not delete {folder}: {exception.Message}");
        }
    }
}
