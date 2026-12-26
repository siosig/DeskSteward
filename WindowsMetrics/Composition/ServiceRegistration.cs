using System.Net.Http;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using WindowsMetrics.Infrastructure.Desktop;
using WindowsMetrics.Infrastructure.Settings;
using WindowsMetrics.Infrastructure.Threading;
using WindowsMetrics.Infrastructure.Wmi;
using WindowsMetrics.Models;
using WindowsMetrics.Services;
using WindowsMetrics.Services.Abstractions;
using WindowsMetrics.Services.Scraping;
using WindowsMetrics.ViewModels;
using WindowsMetrics.ViewModels.Settings;
using WindowsMetrics.Views.Settings;
using WindowsMetrics.Views.Shell;

namespace WindowsMetrics.Composition;

internal static class ServiceRegistration
{
    // TrayIconService は登録しない。ホストの停止より先に破棄するためである。
    public static IServiceCollection AddWindowsMetrics(this IServiceCollection services, Application application)
    {
        services.AddSingleton<IUiDispatcher>(_ => new WpfUiDispatcher(application.Dispatcher));
        services.AddSingleton(_ => new AppSettings());
        services.AddSingleton<IUserSettings>(sp => sp.GetRequiredService<AppSettings>());
        services.AddSingleton<IWindowPositionStore>(_ => new WindowPositionStore());
        services.AddSingleton<IVirtualDesktopReader>(_ => new VirtualDesktopReader());
        services.AddSingleton<IAppFontService>(_ => new AppFontService(application));
        services.AddSingleton<IDriveModelProvider, WmiDriveModelProvider>();

        services.AddSingleton<MetricsChannel>();
        services.AddSingleton<MetricsParser>();
        services.AddSingleton<SnapshotPump>();

        services.AddSingleton<FontSettingsViewModel>();
        services.AddSingleton<ISettingsDialogs, SettingsDialogs>();
        services.AddTransient<SettingsWindowViewModel>();
        services.AddTransient<SettingsWindow>();
        services.AddSingleton(sp => new SettingsWindowOpener(sp.GetRequiredService<SettingsWindow>));
        services.AddSingleton<ISettingsWindowOpener>(sp => sp.GetRequiredService<SettingsWindowOpener>());
        services.AddSingleton<CalendarViewModel>();
        services.AddSingleton<DesktopViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        return services.AddFeatures().AddScraping();
    }

    private static IServiceCollection AddScraping(this IServiceCollection services)
    {
        services
            .AddHttpClient("scrape")
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                UseProxy = false, // targets are always loopback; no proxy resolution needed.
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            });
        services.AddSingleton<PrometheusScraper>();
        services.AddSingleton<IReadOnlyList<ScrapeTarget>>(sp =>
            sp.GetRequiredService<AppSettings>().CreateScrapeTargets());
        services.AddHostedService<ScrapeHostedService>();
        return services;
    }
}
