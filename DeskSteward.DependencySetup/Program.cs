using System.Globalization;

namespace DeskSteward.DependencySetup;

/// <summary>
/// One invocation: "install-lhm", or "configure" with the UI level of the bundle. WithoutRuntime skips
/// the .NET runtime check, for the script that serves the self-contained exe.
/// </summary>
internal sealed record SetupCommand(string Name, int UiLevel, bool WithoutRuntime = false);

internal static class Program
{
    private const string InstallLhm = "install-lhm";
    private const string Configure = "configure";
    private const string UiLevelOption = "--ui-level";
    private const string WithoutRuntimeOption = "--without-runtime";
    private const int FullUiLevel = 4;
    private const int Success = 0;
    private const int Failure = 1603;
    private const int UsageError = 1639;
    private const string DialogTitle = "DeskSteward Setup";
    private const string LhmArchiveName = "LibreHardwareMonitor.zip";

    internal static SetupCommand? ParseArguments(string[] args) => args switch
    {
        [InstallLhm] => new SetupCommand(InstallLhm, 0),
        [Configure, UiLevelOption, var level]
            when int.TryParse(level, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            => new SetupCommand(Configure, value),
        [Configure, UiLevelOption, var level, WithoutRuntimeOption]
            when int.TryParse(level, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            => new SetupCommand(Configure, value, WithoutRuntime: true),
        _ => null,
    };

    public static async Task<int> Main(string[] args)
    {
        if (ParseArguments(args) is not { } command)
        {
            return UsageError;
        }

        var folders = new SetupFolders(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Logs", "DeskSteward"));
        using var log = new SetupLog(folders.LogFolder, command.Name, TimeProvider.System);
        try
        {
            return command.Name == InstallLhm
                ? Install(folders, log)
                : await ConfigureAsync(folders, log, command);
        }
        catch (Exception e)
        {
            log.Error("Setup failed unexpectedly.", e);
            if (command.UiLevel == FullUiLevel)
            {
                MessageDialog.Show(
                    DialogTitle,
                    $"Setup could not configure the dependencies.\n\nLog: {log.Path}",
                    isError: true);
            }

            return Failure;
        }
    }

    private static int Install(SetupFolders folders, SetupLog log)
    {
        var processes = new LhmProcesses();
        var locator = new LhmLocator(new TaskSchedulerCli(folders), processes, new InstalledSoftware(), folders);
        new LhmInstaller(locator, processes, folders, log)
            .Install(SessionUserReader.Read(), Path.Combine(AppContext.BaseDirectory, LhmArchiveName));
        return Success;
    }

    private static async Task<int> ConfigureAsync(SetupFolders folders, SetupLog log, SetupCommand command)
    {
        var software = new InstalledSoftware();
        var probe = new MetricsProbe();
        var processes = new LhmProcesses();
        var tasks = new TaskSchedulerCli(folders);
        var user = SessionUserReader.Read();

        ItemResult[] runtime = command.WithoutRuntime ? [] : [new RuntimeItem(software).Check()];
        var pawnIo = new PawnIoItem(software).Check();
        var exporter = await new ExporterItem(new ServiceManager(), software, probe, log)
            .ConfigureAsync(CancellationToken.None);
        var lhm = await new LhmItem(
                new LhmLocator(tasks, processes, software, folders),
                processes, tasks, new FirewallCli(), probe, user, log)
            .ConfigureAsync(pawnIo.Status != ItemStatus.Failed, CancellationToken.None);

        var report = new DependencyReport([.. runtime, pawnIo, exporter, lhm]);
        foreach (var item in report.Items)
        {
            log.Info($"{item.Item}: {item.Status}. {item.Detail}");
        }

        if (report.NeedsAttention && command.UiLevel == FullUiLevel)
        {
            MessageDialog.Show(DialogTitle, report.ToDialogText(log.Path), report.HasFailure);
        }

        return report.HasFailure ? Failure : Success;
    }
}
