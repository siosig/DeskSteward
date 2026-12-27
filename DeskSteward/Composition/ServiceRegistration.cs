using System.Net.Http;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using DeskSteward.Infrastructure.Desktop;
using DeskSteward.Infrastructure.Settings;
using DeskSteward.Infrastructure.Threading;
using DeskSteward.Infrastructure.Wmi;
using DeskSteward.Models;
using DeskSteward.Services;
using DeskSteward.Services.Abstractions;
using DeskSteward.Services.Scraping;
using DeskSteward.ViewModels;
using DeskSteward.ViewModels.Settings;
using DeskSteward.Views.Settings;
using DeskSteward.Views.Shell;

namespace DeskSteward.Composition;

internal static class ServiceRegistration
{
    // TrayIconService is not registered, so that it can be disposed before the host stops.
    public static IServiceCollection AddDeskSteward(this IServiceCollection services, Application application)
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

        return services.AddFeatures().AddWeather(application).AddScraping();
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
