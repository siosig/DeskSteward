using System.Net.Http;
using System.Reflection;
using System.Windows;
using DeskSteward.Infrastructure.Weather;
using DeskSteward.Services.Abstractions.Weather;
using DeskSteward.Services.Weather;
using DeskSteward.ViewModels;
using DeskSteward.ViewModels.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace DeskSteward.Composition;

internal static class WeatherRegistration
{
    public static IServiceCollection AddWeather(this IServiceCollection services, Application application)
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
        services
            .AddHttpClient("weather", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(10);
                client.MaxResponseContentBufferSize = 1024 * 1024;
                client.DefaultRequestHeaders.UserAgent.ParseAdd($"DeskSteward/{version}");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                AutomaticDecompression = System.Net.DecompressionMethods.All,
            });

        services.AddSingleton<ILocationProvider>(_ => new WindowsLocationProvider(application.Dispatcher));
        services.AddSingleton<OpenMeteoClient>();
        services.AddSingleton<IRegionSearch>(sp => sp.GetRequiredService<OpenMeteoClient>());
        services.AddSingleton<RegionNameClient>();
        services.AddSingleton<WeatherFetcher>();
        services.AddSingleton<WeatherService>();
        services.AddSingleton<IWeatherMonitor>(sp => sp.GetRequiredService<WeatherService>());
        services.AddSingleton<WeatherViewModel>();
        services.AddTransient<WeatherPageViewModel>();
        services.AddHostedService(sp => sp.GetRequiredService<WeatherService>());
        return services;
    }
}
