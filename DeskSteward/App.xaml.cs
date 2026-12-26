using System.Diagnostics.CodeAnalysis;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using DeskSteward.Composition;
using DeskSteward.Infrastructure.Legacy;
using DeskSteward.Infrastructure.Power;
using DeskSteward.Infrastructure.Settings;
using DeskSteward.Infrastructure.Threading;
using DeskSteward.Services.Features;
using DeskSteward.Services;
using DeskSteward.Services.Abstractions;
using DeskSteward.Services.Abstractions.Features;
using DeskSteward.ViewModels;
using DeskSteward.Views.Settings;
using DeskSteward.Views.Shell;

namespace DeskSteward;

[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "The Application lives as long as the process, and the resources it owns are disposed during shutdown.")]
public partial class App : Application
{
    private const string InstanceName = "DeskSteward_SingleInstance";
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(5);

    private SingleInstanceGuard? _instanceGuard;
    private IHost? _host;
    private MainWindow? _mainWindow;
    private TrayIconService? _trayIcon;
    private bool _exitRequested;
    private FeatureHost? _featureHost;
    private FeatureThread? _featureThread;

    private async void Application_Startup(object sender, StartupEventArgs e)
    {
        // Before the single-instance check, so that it works while the app is resident.
        if (e.Args is [var first, ..] && string.Equals(first, "/powertoggle", StringComparison.OrdinalIgnoreCase))
        {
            // Without a resident instance the mode is switched here, with no notification and no backup.
            if (!PowerToggleSignal.TrySignal() && !PowerToggleSignal.TrySignal(LegacyNames.PowerToggleEvent))
            {
                new PowerModeService().Toggle();
            }
            Shutdown();
            return;
        }

        _instanceGuard = SingleInstanceGuard.TryAcquire(InstanceName, LegacyNames.SingleInstance);
        if (_instanceGuard is null)
        {
            Shutdown();
            return;
        }

        _host = BuildHost();
        // The guard above ensures that the previous version is not running while its data is copied.
        LegacyDataImporter.CreateDefault().Import();
        ApplySettings(_host.Services);
        await _host.StartAsync();

        _mainWindow = _host.Services.GetRequiredService<MainWindow>();
        _host.Services.GetRequiredService<SnapshotPump>()
            .Start(_host.Services.GetRequiredService<MainViewModel>().Apply);
        _trayIcon = new TrayIconService(
            _mainWindow,
            _host.Services.GetRequiredService<ISettingsWindowOpener>(),
            _host.Services.GetRequiredService<ITrayFeatures>(),
            RequestExitAsync);
        _mainWindow.Show();
        StartFeatures(_host.Services);
    }

    // Not awaited: the metrics window must not wait for the features, and their failure must not end the app.
    private async void StartFeatures(IServiceProvider services)
    {
        _featureHost = services.GetRequiredService<FeatureHost>();
        _featureThread = services.GetRequiredService<FeatureThread>();
        try
        {
            await _featureHost.StartAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "The integrated features failed to start");
        }
    }

    private async Task StopFeaturesAsync()
    {
        var featureHost = _featureHost;
        _featureHost = null;
        if (featureHost is null) return;

        try
        {
            await featureHost.StopAsync().WaitAsync(StopTimeout);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "The integrated features did not stop cleanly");
        }
        _featureThread?.Dispose();
    }

    private IHost BuildHost()
    {
        Log.Logger = LoggingSetup.CreateLogger();

        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Logging.AddSerilog(dispose: true);
        builder.Services.AddDeskSteward(this);
        return builder.Build();
    }

    private static void ApplySettings(IServiceProvider services)
    {
        var settings = services.GetRequiredService<AppSettings>();
        settings.Load();
        foreach (var warning in settings.LoadWarnings)
            Log.Warning("AppSettings: {Warning}", warning);
        services.GetRequiredService<IAppFontService>().Apply(settings.FontFamilyName, settings.FontSize);
    }

    // Application.Exit does not run await continuations, so cleanup that must be awaited happens before Shutdown().
    private async Task RequestExitAsync()
    {
        if (_exitRequested) return;
        _exitRequested = true;

        DisposeTrayIcon();
        _mainWindow?.Hide();
        _host?.Services.GetRequiredService<SettingsWindowOpener>().Close();
        try
        {
            await StopFeaturesAsync();
            await StopHostAsync();
        }
        finally
        {
            Shutdown();
        }
    }

    private async Task StopHostAsync()
    {
        using var host = _host;
        _host = null;
        if (host is null) return;

        try
        {
            await host.StopAsync(StopTimeout);
        }
        catch (Exception ex)
        {
            // Since .NET 11, StopAsync rethrows a BackgroundService's ExecuteAsync failure.
            // The failure was already logged by the host when it happened; keep shutting down.
            Log.Warning(ex, "Host stop reported a background service failure");
        }
    }

    private void DisposeTrayIcon()
    {
        _trayIcon?.Dispose();
        _trayIcon = null;
    }

    private void Application_Exit(object sender, ExitEventArgs e)
    {
        DisposeTrayIcon();
        _featureHost?.StopForSessionEnd();
        _featureHost = null;
        _instanceGuard?.Dispose();
        Log.CloseAndFlush();
    }
}
