using System.IO;
using System.IO.Compression;
using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

public sealed class LhmInstallerTests : IDisposable
{
    private const string Config = "LibreHardwareMonitor.config";
    private const string OldSettings = "<configuration><appSettings><add key=\"theme\" value=\"old-theme\" /></appSettings></configuration>";

    private readonly LhmSandbox _pc = new();
    private readonly SetupLog _log;

    public LhmInstallerTests() => _log = new SetupLog(_pc.Folders.LogFolder, "install-lhm", TimeProvider.System);

    public void Dispose()
    {
        _log.Dispose();
        _pc.Dispose();
    }

    [Fact]
    public void Install_UsableInstallationExists_ChangesNothing()
    {
        var existing = _pc.AddExecutable(_pc.PathOf("own"), "0.9.5");
        _pc.Tasks.Tasks["LibreHardwareMonitor"] = LogonTask.Create(_pc.User, existing);

        Install(_pc.PathOf("missing.zip"));

        Assert.Equal(0, _pc.Processes.StopCount);
        Assert.Empty(Directory.GetFileSystemEntries(_pc.Folders.ProgramFiles));
    }

    [Fact]
    public void Install_NothingInstalled_ExtractsIntoProgramFiles()
    {
        Install(NewZip());

        Assert.Equal("new", File.ReadAllText(Path.Combine(_pc.InstallFolder, "LibreHardwareMonitor.exe")));
        Assert.Equal(0, _pc.Processes.StopCount);
        Assert.Equal([_pc.InstallFolder], Directory.GetFileSystemEntries(_pc.Folders.ProgramFiles));
    }

    [Fact]
    public void Install_OutdatedInstalled_StopsItReplacesFolderAndKeepsSettings()
    {
        _pc.Processes.Paths.Add(_pc.AddExecutable(_pc.InstallFolder, "0.9.4"));
        File.WriteAllText(Path.Combine(_pc.InstallFolder, Config), OldSettings);
        File.WriteAllText(Path.Combine(_pc.InstallFolder, "stale.dll"), "");

        Install(NewZip());

        Assert.Equal(1, _pc.Processes.StopCount);
        Assert.Equal("new", File.ReadAllText(Path.Combine(_pc.InstallFolder, "LibreHardwareMonitor.exe")));
        Assert.Contains("old-theme", File.ReadAllText(Path.Combine(_pc.InstallFolder, Config)));
        Assert.False(File.Exists(Path.Combine(_pc.InstallFolder, "stale.dll")));
        Assert.Equal([_pc.InstallFolder], Directory.GetFileSystemEntries(_pc.Folders.ProgramFiles));
    }

    [Theory]
    [InlineData("secret from another file")]
    [InlineData("<secrets />")]
    [InlineData("<configuration><connectionStrings><add name=\"db\" connectionString=\"secret\" /></connectionStrings></configuration>")]
    public void Install_OldSettingsThatAreNotConfiguration_AreNotPublished(string content)
    {
        var folder = _pc.PathOf("old");
        _pc.Processes.Paths.Add(_pc.AddExecutable(folder, "0.9.4"));
        File.WriteAllText(Path.Combine(folder, Config), content);

        Install(NewZip());

        Assert.False(File.Exists(Path.Combine(_pc.InstallFolder, Config)));
    }

    [Fact]
    public void Install_OldFolderIsAJunction_DoesNotFollowIt()
    {
        var elsewhere = _pc.PathOf("elsewhere");
        _pc.AddExecutable(elsewhere, "0.9.4");
        File.WriteAllText(Path.Combine(elsewhere, Config), OldSettings);
        var folder = _pc.PathOf("old");
        CreateJunction(folder, elsewhere);
        var executable = Path.Combine(folder, "LibreHardwareMonitor.exe");
        _pc.Software.Files[executable] = new Version(0, 9, 4);
        _pc.Processes.Paths.Add(executable);

        Install(NewZip());

        Assert.False(File.Exists(Path.Combine(_pc.InstallFolder, Config)));
        Directory.Delete(folder);
    }

    // A junction needs no privilege, unlike a symbolic link.
    private static void CreateJunction(string link, string target)
    {
        using var process = System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, target])
            {
                CreateNoWindow = true,
            })!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    [Fact]
    public void Install_OutdatedElsewhere_CopiesItsSettingsWithoutStopping()
    {
        var folder = _pc.PathOf("elsewhere");
        _pc.Processes.Paths.Add(_pc.AddExecutable(folder, "0.9.4"));
        File.WriteAllText(Path.Combine(folder, Config), OldSettings);

        Install(NewZip());

        Assert.Contains("old-theme", File.ReadAllText(Path.Combine(_pc.InstallFolder, Config)));
        Assert.Equal(0, _pc.Processes.StopCount);
    }

    [Fact]
    public void Install_BrokenZip_RemovesStagingAndThrows()
    {
        var zip = _pc.PathOf("broken.zip");
        File.WriteAllText(zip, "not a zip");

        Assert.Throws<DependencySetupException>(() => Install(zip));
        Assert.Empty(Directory.GetFileSystemEntries(_pc.Folders.ProgramFiles));
    }

    [Fact]
    public void Install_CannotStop_KeepsOldFolderAndThrows()
    {
        _pc.Processes.Paths.Add(_pc.AddExecutable(_pc.InstallFolder, "0.9.4"));
        var failure = new DependencySetupException("still running", "exit it");
        _pc.Processes.Stopping = () => throw failure;

        Assert.Same(failure, Assert.Throws<DependencySetupException>(() => Install(NewZip())));
        Assert.Equal([_pc.InstallFolder], Directory.GetFileSystemEntries(_pc.Folders.ProgramFiles));
    }

    [Fact]
    public void Install_OldFolderCannotBeRenamed_KeepsItAndThrows()
    {
        var exe = _pc.AddExecutable(_pc.InstallFolder, "0.9.4");
        using (File.Open(exe, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Throws<DependencySetupException>(() => Install(NewZip()));
        }

        Assert.Equal("0.9.4", File.ReadAllText(exe));
        Assert.Equal([_pc.InstallFolder], Directory.GetFileSystemEntries(_pc.Folders.ProgramFiles));
    }

    [Fact]
    public void Install_NewFolderCannotBeRenamed_RestoresOldFolderAndThrows()
    {
        var exe = _pc.AddExecutable(_pc.InstallFolder, "0.9.4");
        _pc.Processes.Paths.Add(exe);
        FileStream? held = null;
        // An open file inside the extracted folder makes its rename fail after the old one was moved.
        _pc.Processes.Stopping = () =>
        {
            var staging = Directory.GetDirectories(_pc.Folders.ProgramFiles, "LibreHardwareMonitor.new-*").Single();
            held = File.Open(Path.Combine(staging, "LibreHardwareMonitor.exe"), FileMode.Open, FileAccess.Read);
        };

        try
        {
            Assert.Throws<DependencySetupException>(() => Install(NewZip()));
        }
        finally
        {
            held?.Dispose();
        }

        Assert.NotNull(held);
        Assert.Equal("0.9.4", File.ReadAllText(exe));
        Assert.Empty(Directory.GetDirectories(_pc.Folders.ProgramFiles, "*.old-*"));
    }

    private void Install(string zipPath) =>
        new LhmInstaller(_pc.NewLocator(), _pc.Processes, _pc.Folders, _log).Install(_pc.User, zipPath);

    private string NewZip()
    {
        var path = _pc.PathOf("LibreHardwareMonitor.zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using var writer = new StreamWriter(zip.CreateEntry("LibreHardwareMonitor.exe").Open());
        writer.Write("new");
        return path;
    }
}
