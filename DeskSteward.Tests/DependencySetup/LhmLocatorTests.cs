using System.IO;
using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

public sealed class LhmLocatorTests : IDisposable
{
    private const string Winget = "LibreHardwareMonitor.LibreHardwareMonitor_Microsoft.Winget.Source_8wekyb3d8bbwe";

    private readonly LhmSandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    [Fact]
    public void Find_NothingInstalled_ReturnsNull() => Assert.Null(_pc.NewLocator().Find(_pc.User));

    [Fact]
    public void Find_EveryCandidate_ReturnsThemInOrder()
    {
        var own = _pc.AddExecutable(_pc.PathOf("own"), "0.9.5");
        var perSid = _pc.AddExecutable(_pc.PathOf("sid"), "0.9.5");
        var running = _pc.AddExecutable(_pc.PathOf("running"), "0.9.5");
        var installed = _pc.AddExecutable(_pc.InstallFolder, "0.9.5");
        _pc.AddExecutable(
            Path.Combine(_pc.Profile, "AppData", "Local", "Microsoft", "WinGet", "Packages", Winget), "0.9.5");
        var machineWinget = _pc.AddExecutable(
            Path.Combine(_pc.Folders.ProgramFiles, "WinGet", "Packages", Winget), "0.9.5");
        _pc.Tasks.Tasks["LibreHardwareMonitor"] = LogonTask.Create(_pc.User, own);
        _pc.Tasks.Tasks[$"LibreHardwareMonitor-{_pc.User.Sid}"] = LogonTask.Create(_pc.User, perSid);
        _pc.Processes.Paths.Add(running);
        var locator = _pc.NewLocator();

        var found = new List<string>();
        while (locator.Find(_pc.User) is { } installation)
        {
            found.Add(installation.ExecutablePath);
            _pc.Software.Files.Remove(installation.ExecutablePath);
        }

        Assert.Equal([own, perSid, installed, machineWinget], found);
    }

    [Theory]
    [InlineData("HighestAvailable", true)]
    [InlineData("LeastPrivilege", false)]
    public void Find_UserFolderCopy_AcceptedOnlyWhenAnElevatedTaskAlreadyRunsIt(string runLevel, bool accepted)
    {
        var path = _pc.AddExecutable(_pc.PathOf("own"), "0.9.6");
        var task = LogonTask.Create(_pc.User, path);
        task.Descendants().Single(e => e.Name.LocalName == "RunLevel").Value = runLevel;
        _pc.Tasks.Tasks["LibreHardwareMonitor"] = task;
        _pc.Processes.Paths.Add(path);

        Assert.Equal(accepted ? path : null, _pc.NewLocator().Find(_pc.User)?.ExecutablePath);
    }

    [Fact]
    public void Find_OutdatedVersion_IsSkippedAndReportedAsOutdated()
    {
        var old = _pc.AddExecutable(_pc.PathOf("running"), "0.9.4");
        var installed = _pc.AddExecutable(_pc.InstallFolder, "0.9.5");
        _pc.Processes.Paths.Add(old);
        var locator = _pc.NewLocator();

        Assert.Equal(new LhmInstallation(installed, new Version(0, 9, 5)), locator.Find(_pc.User));
        Assert.Equal(new LhmInstallation(old, new Version(0, 9, 4)), locator.FindOutdated(_pc.User));
    }

    [Fact]
    public void Find_LocalSystem_AcceptsOnlyProgramFilesFolders()
    {
        var user = _pc.NewUser(TaskAccount.LocalSystem);
        _pc.Processes.Paths.Add(_pc.AddExecutable(_pc.PathOf("running"), "0.9.5"));
        _pc.Processes.Paths.Add(_pc.AddExecutable(_pc.PathOf("Program Files Other"), "0.9.5"));
        _pc.Processes.Paths.Add(_pc.AddExecutable(_pc.Folders.ProgramFiles + @"\..\escaped", "0.9.5"));
        var x86 = _pc.AddExecutable(Path.Combine(_pc.Folders.ProgramFilesX86, "LHM"), "0.9.5");
        _pc.Processes.Paths.Add(x86);

        Assert.Equal(x86, _pc.NewLocator().Find(user)?.ExecutablePath);
    }

    [Fact]
    public void FindOutdated_LocalSystemOutsideProgramFiles_ReturnsNull()
    {
        _pc.Processes.Paths.Add(_pc.AddExecutable(_pc.PathOf("running"), "0.9.4"));

        Assert.Null(_pc.NewLocator().FindOutdated(_pc.NewUser(TaskAccount.LocalSystem)));
    }
}
