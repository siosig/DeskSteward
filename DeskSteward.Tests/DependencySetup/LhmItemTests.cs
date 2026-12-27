using System.Collections.Immutable;
using System.IO;
using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

/// <summary>Stand-in for the Windows Firewall that records rule creations.</summary>
internal sealed class FakeFirewall : IFirewall
{
    public List<FirewallRule> Rules { get; } = [];

    public int Replacements { get; private set; }

    public bool Enabled { get; set; } = true;

    public Exception? Failure { get; set; }

    /// <summary>Runs inside ReplaceWithInboundBlock, to observe what happened before it.</summary>
    public Action? Replacing { get; set; }

    public ImmutableArray<FirewallRule> FindByName(string name) => [.. Rules];

    public void ReplaceWithInboundBlock(string name, int port)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        Replacing?.Invoke();
        Replacements++;
        Rules.Add(FirewallRule.Parse($"v2.33|Action=Block|Active=TRUE|Dir=In|Protocol=6|LPort={port}|Name={name}|"));
    }

    public bool IsEnabledForAllProfiles() => Enabled;
}

public sealed class LhmItemTests : IDisposable
{
    private readonly LhmSandbox _pc = new();
    private readonly FakeFirewall _firewall = new();
    private readonly FakeMetricsProbe _probe = new();
    private readonly SetupLog _log;

    public LhmItemTests() => _log = new SetupLog(_pc.Folders.LogFolder, "configure", TimeProvider.System);

    public void Dispose()
    {
        _log.Dispose();
        _pc.Dispose();
    }

    private LhmItem NewItem() =>
        new(_pc.NewLocator(), _pc.Processes, _pc.Tasks, _firewall, _probe, _pc.User, _log);

    private Task<ItemResult> ConfigureAsync(bool pawnIoReady = true) =>
        NewItem().ConfigureAsync(pawnIoReady, TestContext.Current.CancellationToken);

    [Fact]
    public async Task ConfigureAsync_FreshInstall_BlocksPortBeforeStartingAndRegistersTask()
    {
        var path = _pc.AddExecutable(_pc.InstallFolder, "0.9.6");
        var startedBeforeRule = false;
        _firewall.Replacing = () => startedBeforeRule = _pc.Tasks.RunNames.Count > 0;

        var result = await ConfigureAsync();

        Assert.Equal(ItemStatus.Changed, result.Status);
        Assert.False(startedBeforeRule);
        Assert.Equal(1, _firewall.Replacements);
        Assert.Equal(["LibreHardwareMonitor"], _pc.Tasks.RunNames);
        Assert.Equal("LibreHardwareMonitor", Assert.Single(_pc.Tasks.Registrations).Name);
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(path)!, "LibreHardwareMonitor.config")));
    }

    // Installed, configured, registered, blocked and running.
    private string ArrangeConfigured(string extraSettings = "", bool webServer = true)
    {
        var path = _pc.AddExecutable(_pc.InstallFolder, "0.9.6");
        File.WriteAllText(
            new LhmInstallation(path, new Version(0, 9, 6)).ConfigPath,
            $"""
            <configuration><appSettings>
              <add key="runWebServerMenuItem" value="{(webServer ? "true" : "false")}" />
              {extraSettings}
            </appSettings></configuration>
            """);
        _pc.Tasks.Tasks["LibreHardwareMonitor"] = LogonTask.Create(_pc.User, path);
        _firewall.Rules.Add(FirewallRule.Parse("v2.33|Action=Block|Active=TRUE|Dir=In|Protocol=6|LPort=8085|Name=x|"));
        _pc.Processes.Paths.Add(path);
        return path;
    }

    [Fact]
    public async Task ConfigureAsync_AlreadyConfigured_ReadyWithoutAnyChange()
    {
        ArrangeConfigured();

        var result = await ConfigureAsync();

        Assert.Equal(ItemStatus.Ready, result.Status);
        Assert.Empty(_pc.Tasks.Registrations);
        Assert.Empty(_pc.Tasks.RunNames);
        Assert.Equal(0, _firewall.Replacements);
        Assert.Equal(0, _pc.Processes.StopCount);
    }

    [Fact]
    public async Task ConfigureAsync_WebServerOff_FixesOnlyRequiredKeysAndRestarts()
    {
        var path = ArrangeConfigured("""<add key="theme" value="dark" />""", webServer: false);

        var result = await ConfigureAsync();

        var config = File.ReadAllText(new LhmInstallation(path, new Version(0, 9, 6)).ConfigPath);
        Assert.Equal(ItemStatus.Changed, result.Status);
        Assert.Contains("key=\"runWebServerMenuItem\" value=\"true\"", config);
        Assert.Contains("key=\"theme\" value=\"dark\"", config);
        Assert.Equal(["LibreHardwareMonitor"], _pc.Tasks.RunNames);
    }

    [Fact]
    public async Task ConfigureAsync_NotInstalled_Fails()
    {
        var result = await ConfigureAsync();

        AssertFailed(result, "It is not installed.", SetupRemedies.CheckDownload);
    }

    [Fact]
    public async Task ConfigureAsync_PawnIoMissing_DoesNotStart()
    {
        _pc.AddExecutable(_pc.InstallFolder, "0.9.6");

        var result = await ConfigureAsync(pawnIoReady: false);

        AssertFailed(result, "It was not started because PawnIO is missing.", "Resolve the PawnIO item first.");
        Assert.Empty(_pc.Tasks.RunNames);
    }

    [Fact]
    public async Task ConfigureAsync_FirewallRuleCannotBeCreated_StopsThere()
    {
        _pc.AddExecutable(_pc.InstallFolder, "0.9.6");
        _firewall.Failure = new InvalidOperationException("denied");

        var result = await ConfigureAsync();

        AssertFailed(
            result, "The firewall rule for port 8085 could not be created.",
            "Turn on the Windows Defender Firewall service.");
        Assert.Empty(_pc.Tasks.Registrations);
        Assert.Empty(_pc.Tasks.RunNames);
    }

    [Fact]
    public async Task ConfigureAsync_FirewallOff_Warns()
    {
        ArrangeConfigured();
        _firewall.Enabled = false;

        var result = await ConfigureAsync();

        Assert.Equal(ItemStatus.Warning, result.Status);
        Assert.Equal("Windows Defender Firewall is off, so other devices may reach port 8085.", result.Detail);
        Assert.Equal("Turn it on, or block inbound TCP port 8085 in your firewall software.", result.Remedy);
    }

    [Fact]
    public async Task ConfigureAsync_CannotStop_Fails()
    {
        ArrangeConfigured(webServer: false);
        _pc.Processes.Stopping = () => throw new DependencySetupException(
            "It is running and could not be stopped.", "Exit LibreHardwareMonitor from the notification area.");

        var result = await ConfigureAsync();

        AssertFailed(
            result, "It is running and could not be stopped.",
            "Exit LibreHardwareMonitor from the notification area.");
    }

    [Fact]
    public async Task ConfigureAsync_NoResponse_Fails()
    {
        ArrangeConfigured();
        _probe.Responds = false;

        var result = await ConfigureAsync();

        AssertFailed(result, "It did not respond on port 8085.", "Restart the PC. If it still fails, check the log.");
    }

    [Fact]
    public async Task ConfigureAsync_PortTakenByAnotherProgram_DoesNotStart()
    {
        ArrangeConfigured();
        _probe.Responds = false;
        _probe.PortInUse = true;

        var result = await ConfigureAsync();

        Assert.Equal("Port 8085 is used by another program.", result.Detail);
        Assert.Contains("netstat -ano", result.Remedy);
        Assert.Empty(_pc.Tasks.RunNames);
    }

    private static void AssertFailed(ItemResult result, string detail, string remedy)
    {
        Assert.Equal(ItemStatus.Failed, result.Status);
        Assert.Equal(detail, result.Detail);
        Assert.Equal(remedy, result.Remedy);
    }

    [Fact]
    public async Task ConfigureAsync_OtherUsersTask_RegistersUnderSidName()
    {
        var path = _pc.AddExecutable(_pc.InstallFolder, "0.9.6");
        var other = _pc.User with { Sid = "S-1-5-21-9-9-9-1002", AccountName = @"PC\bob" };
        _pc.Tasks.Tasks["LibreHardwareMonitor"] = LogonTask.Create(other, path);

        await ConfigureAsync();

        Assert.Equal($"LibreHardwareMonitor-{_pc.User.Sid}", Assert.Single(_pc.Tasks.Registrations).Name);
    }
}
