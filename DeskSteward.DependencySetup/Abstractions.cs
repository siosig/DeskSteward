using System.Collections.Immutable;
using System.Xml.Linq;

namespace DeskSteward.DependencySetup;

internal enum TaskAccount { InteractiveUser, LocalSystem }

/// <summary>The user signed in to the session Setup runs in, not the account used to elevate.</summary>
internal sealed record SessionUser(string Sid, string AccountName, string ProfilePath, TaskAccount TaskAccount);

internal interface IServiceManager
{
    bool Exists(string name);
    string GetImagePath(string name);
    bool IsAutomatic(string name);
    bool IsRunning(string name);
    void SetImagePath(string name, string imagePath);
    void SetAutomatic(string name);

    /// <summary>Restarts the service, starting it when stopped. 30 s limit per transition.</summary>
    void Restart(string name);
}

internal interface ITaskScheduler
{
    XDocument? Read(string name);
    void Register(string name, XDocument definition);
    void Run(string name);
}

internal interface IFirewall
{
    ImmutableArray<FirewallRule> FindByName(string name);
    void ReplaceWithInboundBlock(string name, int port);
    bool IsEnabledForAllProfiles();
}

internal interface ILhmProcesses
{
    ImmutableArray<string> GetExecutablePaths();

    /// <summary>10 s limit; throws DependencySetupException when one remains.</summary>
    void StopAll();
}

internal interface IMetricsProbe
{
    Task<bool> WaitForAsync(Uri url, string expectedText, TimeSpan timeout, CancellationToken cancellationToken);
    bool IsPortInUse(int port);
}

internal interface IInstalledSoftware
{
    ImmutableArray<string> GetDesktopRuntimeVersions();
    Version? GetPawnIoVersion();

    /// <summary>Follows links; null when the file is missing.</summary>
    Version? GetFileVersion(string path);
}
