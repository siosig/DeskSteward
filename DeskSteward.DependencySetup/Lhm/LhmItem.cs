using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace DeskSteward.DependencySetup;

internal sealed class LhmItem(
    LhmLocator locator,
    ILhmProcesses processes,
    ITaskScheduler tasks,
    IFirewall firewall,
    IMetricsProbe probe,
    SessionUser user,
    SetupLog log)
{
    private const string Item = "LibreHardwareMonitor";
    private const string ExpectedMetric = "lhm_";
    private static readonly TimeSpan ResponseTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan RunningCheckTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan PortReleaseInterval = TimeSpan.FromMilliseconds(500);
    private const int PortReleaseAttempts = 6;

    public async Task<ItemResult> ConfigureAsync(bool pawnIoReady, CancellationToken cancellationToken)
    {
        try
        {
            return await ApplyAsync(pawnIoReady, cancellationToken);
        }
        catch (DependencySetupException e)
        {
            log.Error($"{Item}: {e.Message}", e.InnerException);
            return new ItemResult(Item, ItemStatus.Failed, e.Message, e.Remedy);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.Error($"{Item}: unexpected error.", e);
            return new ItemResult(Item, ItemStatus.Failed, "An unexpected error occurred.", SetupRemedies.CheckLog);
        }
    }

    private async Task<ItemResult> ApplyAsync(bool pawnIoReady, CancellationToken cancellationToken)
    {
        var installation = locator.Find(user)
            ?? throw new DependencySetupException("It is not installed.", SetupRemedies.CheckDownload);

        // The server listens on every address, so the block rule must exist before anything starts it.
        var changed = EnsureFirewallRule();
        var configChanged = EnsureConfig(installation);
        var (taskName, taskChanged) = EnsureTask(installation.ExecutablePath);
        changed |= configChanged | taskChanged;

        if (!pawnIoReady)
        {
            throw new DependencySetupException(
                "It was not started because PawnIO is missing.", "Resolve the PawnIO item first.");
        }

        if (configChanged || taskChanged
            || !await probe.WaitForAsync(
                Requirements.LhmMetricsUrl, ExpectedMetric, RunningCheckTimeout, cancellationToken))
        {
            await StartAsync(taskName, cancellationToken);
            changed = true;
        }

        if (!await probe.WaitForAsync(
            Requirements.LhmMetricsUrl, ExpectedMetric, ResponseTimeout, cancellationToken))
        {
            throw new DependencySetupException(
                $"It did not respond on port {Requirements.LhmPort}.",
                "Restart the PC. If it still fails, check the log.");
        }

        if (!firewall.IsEnabledForAllProfiles())
        {
            log.Warn($"{Item}: Windows Defender Firewall is off for at least one profile.");
            return new ItemResult(
                Item,
                ItemStatus.Warning,
                $"Windows Defender Firewall is off, so other devices may reach port {Requirements.LhmPort}.",
                $"Turn it on, or block inbound TCP port {Requirements.LhmPort} in your firewall software.");
        }

        return changed
            ? new ItemResult(Item, ItemStatus.Changed, "Configured.")
            : new ItemResult(Item, ItemStatus.Ready, "Already configured.");
    }

    private bool EnsureFirewallRule()
    {
        try
        {
            if (firewall.FindByName(Requirements.FirewallRuleName)
                .Any(rule => rule.BlocksInboundTcp(Requirements.LhmPort)))
            {
                return false;
            }

            log.Info($"{Item}: creating the firewall rule.");
            firewall.ReplaceWithInboundBlock(Requirements.FirewallRuleName, Requirements.LhmPort);
            return true;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            throw new DependencySetupException(
                $"The firewall rule for port {Requirements.LhmPort} could not be created.",
                "Turn on the Windows Defender Firewall service.",
                e);
        }
    }

    private bool EnsureConfig(LhmInstallation installation)
    {
        if (LhmConfig.Meets(ReadConfig(installation.ConfigPath, keepInvalid: false)))
        {
            return false;
        }

        // A running instance rewrites the file when it exits, so read it again after stopping.
        processes.StopAll();
        var updated = LhmConfig.WithRequired(ReadConfig(installation.ConfigPath, keepInvalid: true));
        log.Info($"{Item}: updating the web server settings.");
        var temporary = $"{installation.ConfigPath}.{Guid.NewGuid():N}.tmp";
        updated.Save(temporary);
        File.Move(temporary, installation.ConfigPath, overwrite: true);
        return true;
    }

    // Null when the file is missing or unusable; an unusable one is kept as a copy when asked.
    private XDocument? ReadConfig(string path, bool keepInvalid)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var document = XDocument.Load(path);
            if (document.Root?.Name.LocalName == "configuration")
            {
                return document;
            }
        }
        catch (XmlException e)
        {
            log.Warn($"{Item}: the configuration file is not valid XML ({e.Message}).");
        }

        if (keepInvalid)
        {
            var stamp = DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            File.Copy(path, $"{path}.invalid-{stamp}", overwrite: true);
        }

        return null;
    }

    private (string Name, bool Changed) EnsureTask(string executablePath)
    {
        var name = Requirements.LhmTaskName;
        var existing = tasks.Read(name);
        if (existing is not null && !LogonTask.BelongsTo(existing, user))
        {
            name = $"{Requirements.LhmTaskName}-{user.Sid}";
            existing = tasks.Read(name);
        }

        if (existing is not null && LogonTask.Meets(existing, user, executablePath))
        {
            return (name, false);
        }

        log.Info($"{Item}: registering the task {name}.");
        tasks.Register(name, existing is null
            ? LogonTask.Create(user, executablePath)
            : LogonTask.WithRequired(existing, user, executablePath));
        return (name, true);
    }

    // The listener of a process that just exited can stay visible for a moment.
    private async Task<bool> IsPortStillInUseAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 1; probe.IsPortInUse(Requirements.LhmPort); attempt++)
        {
            if (attempt == PortReleaseAttempts)
            {
                return true;
            }

            await Task.Delay(PortReleaseInterval, cancellationToken);
        }

        return false;
    }

    private async Task StartAsync(string taskName, CancellationToken cancellationToken)
    {
        processes.StopAll();
        if (await IsPortStillInUseAsync(cancellationToken))
        {
            throw new DependencySetupException(
                $"Port {Requirements.LhmPort} is used by another program.",
                $"Run \"netstat -ano\" to find the program that uses port {Requirements.LhmPort}, "
                + "and stop it or change its port.");
        }

        log.Info($"{Item}: starting the task {taskName}.");
        tasks.Run(taskName);
    }
}
