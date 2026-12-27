namespace DeskSteward.DependencySetup;

internal sealed class ExporterItem(
    IServiceManager services, IInstalledSoftware software, IMetricsProbe probe, SetupLog log)
{
    private const string Item = "windows_exporter";
    private const string Service = Requirements.ExporterServiceName;
    private const string ConfigFileFlag = "config.file";
    private const string ExpectedMetric = "windows_cpu_";
    private static readonly TimeSpan ResponseTimeout = TimeSpan.FromSeconds(60);

    public async Task<ItemResult> ConfigureAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await ApplyAsync(cancellationToken);
        }
        catch (DependencySetupException e)
        {
            // The inner exception may quote the configuration file, so only the detail is logged.
            log.Error($"{Item}: {e.Message}");
            return new ItemResult(Item, ItemStatus.Failed, e.Message, e.Remedy);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.Error($"{Item}: unexpected error.", e);
            return new ItemResult(Item, ItemStatus.Failed, "An unexpected error occurred.", SetupRemedies.CheckLog);
        }
    }

    private async Task<ItemResult> ApplyAsync(CancellationToken cancellationToken)
    {
        if (!services.Exists(Service))
        {
            const int port = Requirements.ExporterPort;
            throw probe.IsPortInUse(port)
                ? new DependencySetupException(
                    $"Port {port} is used by another program.",
                    $"Run \"netstat -ano\" to find the program that uses port {port}, and stop it or change its port.")
                : new DependencySetupException("The service is not installed.", SetupRemedies.CheckDownload);
        }

        var imagePath = services.GetImagePath(Service);
        var commandLine = ServiceCommandLine.Parse(imagePath);

        var version = software.GetFileVersion(commandLine.Executable)
            ?? throw new FileNotFoundException("The service executable was not found.");
        if (version < Requirements.MinimumExporterVersion)
        {
            throw new DependencySetupException(
                $"Version {version} is too old ({Requirements.MinimumExporterVersion} or later is needed).",
                "Update windows_exporter.");
        }

        var configYaml = await ReadConfigAsync(commandLine.GetFlag(ConfigFileFlag), cancellationToken);
        var required = ExporterSettings.Resolve(commandLine, configYaml).ApplyRequired(commandLine);
        var rewrite = !ReferenceEquals(required, commandLine);
        var changed = rewrite;
        var succeeded = false;
        try
        {
            if (rewrite)
            {
                var names = required.Arguments
                    .Except(commandLine.Arguments, StringComparer.Ordinal)
                    .Select(a => a.Split('=')[0]);
                log.Info($"{Item}: setting {string.Join(", ", names)}.");
                services.SetImagePath(Service, required.ToImagePath());
            }

            // Set before starting: a disabled service cannot be started.
            if (!services.IsAutomatic(Service))
            {
                log.Info($"{Item}: setting the startup type to automatic.");
                services.SetAutomatic(Service);
                changed = true;
            }

            if (rewrite || !services.IsRunning(Service))
            {
                log.Info($"{Item}: restarting the service.");
                services.Restart(Service);
                changed = true;
            }

            if (!await probe.WaitForAsync(
                Requirements.ExporterMetricsUrl, ExpectedMetric, ResponseTimeout, cancellationToken))
            {
                throw new DependencySetupException(
                    $"It did not respond on port {Requirements.ExporterPort}.",
                    "Restart the PC. If it still fails, check the log.");
            }

            succeeded = true;
        }
        finally
        {
            if (rewrite && !succeeded)
            {
                Restore(imagePath);
            }
        }

        return changed
            ? new ItemResult(Item, ItemStatus.Changed, "Configured.")
            : new ItemResult(Item, ItemStatus.Ready, "Already configured.");
    }

    private static async Task<string?> ReadConfigAsync(string? path, CancellationToken cancellationToken)
    {
        if (path is null)
        {
            return null;
        }

        try
        {
            return await File.ReadAllTextAsync(path, cancellationToken);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new DependencySetupException(
                "Its configuration file could not be read.",
                "Correct or remove the file named in the service's --config.file option.",
                e);
        }
    }

    // A failure here must not hide the one that caused the restore.
    private void Restore(string imagePath)
    {
        try
        {
            log.Warn($"{Item}: restoring the previous command line.");
            services.SetImagePath(Service, imagePath);
            services.Restart(Service);
        }
        catch (Exception e)
        {
            log.Error($"{Item}: the previous command line could not be restored.", e);
        }
    }
}
