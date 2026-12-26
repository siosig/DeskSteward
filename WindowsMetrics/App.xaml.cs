using System.Diagnostics.CodeAnalysis;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using WindowsMetrics.Composition;
using WindowsMetrics.Infrastructure.Settings;
using WindowsMetrics.Services;
using WindowsMetrics.Services.Abstractions;
using WindowsMetrics.ViewModels;
using WindowsMetrics.Views.Shell;

namespace WindowsMetrics;

[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable",
    Justification = "Application の寿命はプロセスと同じで、所有する資源は終了の処理で破棄する。")]
public partial class App : Application
{
    private const string InstanceName = "WindowsMetrics_SingleInstance";
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(5);

    private SingleInstanceGuard? _instanceGuard;
    private IHost? _host;
    private MainWindow? _mainWindow;
    private TrayIconService? _trayIcon;
    private bool _exitRequested;

    private async void Application_Startup(object sender, StartupEventArgs e)
    {
        _instanceGuard = SingleInstanceGuard.TryAcquire(InstanceName);
        if (_instanceGuard is null)
        {
            Shutdown();
            return;
        }

        _host = BuildHost();
        ApplySettings(_host.Services);
        await _host.StartAsync();

        _mainWindow = _host.Services.GetRequiredService<MainWindow>();
        _host.Services.GetRequiredService<SnapshotPump>()
            .Start(_host.Services.GetRequiredService<MainViewModel>().Apply);
        _trayIcon = new TrayIconService(_mainWindow, RequestExitAsync);
        _mainWindow.Show();
    }

    private IHost BuildHost()
    {
        Log.Logger = LoggingSetup.CreateLogger();

        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Logging.AddSerilog(dispose: true);
        builder.Services.AddWindowsMetrics(this);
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

    // Application.Exit は await の続きを実行しないので、後始末を待つ処理は Shutdown() の前に行う。
    private async Task RequestExitAsync()
    {
        if (_exitRequested) return;
        _exitRequested = true;

        DisposeTrayIcon();
        _mainWindow?.Hide();
        try
        {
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
        _instanceGuard?.Dispose();
        Log.CloseAndFlush();
    }
}
