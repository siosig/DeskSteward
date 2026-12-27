using System.Collections.Immutable;
using System.IO;
using System.Xml.Linq;
using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

/// <summary>Stand-in for Task Scheduler that records every call.</summary>
internal sealed class FakeTaskScheduler : ITaskScheduler
{
    public Dictionary<string, XDocument> Tasks { get; } = [with(StringComparer.OrdinalIgnoreCase)];

    public List<string> ReadNames { get; } = [];

    public List<(string Name, XDocument Definition)> Registrations { get; } = [];

    public List<string> RunNames { get; } = [];

    public XDocument? Read(string name)
    {
        ReadNames.Add(name);
        return Tasks.GetValueOrDefault(name);
    }

    public void Register(string name, XDocument definition)
    {
        Registrations.Add((name, definition));
        Tasks[name] = definition;
    }

    public void Run(string name) => RunNames.Add(name);
}

/// <summary>Stand-in for the running LibreHardwareMonitor processes.</summary>
internal sealed class FakeLhmProcesses : ILhmProcesses
{
    public List<string> Paths { get; } = [];

    public int StopCount { get; private set; }

    /// <summary>Runs inside StopAll, before the processes are removed; may throw.</summary>
    public Action? Stopping { get; set; }

    public ImmutableArray<string> GetExecutablePaths() => [.. Paths];

    public void StopAll()
    {
        StopCount++;
        Stopping?.Invoke();
        Paths.Clear();
    }
}

/// <summary>Temporary folders standing in for Program Files and the user profile.</summary>
internal sealed class LhmSandbox : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("desksteward-lhm-").FullName;

    public LhmSandbox()
    {
        Folders = new SetupFolders(
            Path.Combine(_root, "Program Files"),
            Path.Combine(_root, "Program Files (x86)"),
            Path.Combine(_root, "Logs"));
        Directory.CreateDirectory(Folders.ProgramFiles);
        User = NewUser(TaskAccount.InteractiveUser);
    }

    public SetupFolders Folders { get; }

    public SessionUser User { get; }

    public FakeSoftware Software { get; } = new();

    public FakeTaskScheduler Tasks { get; } = new();

    public FakeLhmProcesses Processes { get; } = new();

    public string InstallFolder => Path.Combine(Folders.ProgramFiles, "LibreHardwareMonitor");

    public string Profile => Path.Combine(_root, "Profile");

    public SessionUser NewUser(TaskAccount account) => new("S-1-5-21-1-2-3-1001", @"PC\alice", Profile, account);

    public LhmLocator NewLocator() => new(Tasks, Processes, Software, Folders);

    public string PathOf(params ReadOnlySpan<string> parts) => Path.Combine([_root, .. parts]);

    public string AddExecutable(string folder, string version)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "LibreHardwareMonitor.exe");
        File.WriteAllText(path, version);
        Software.Files[path] = Version.Parse(version);
        return path;
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
