using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using DeskSteward.Composition;
using DeskSteward.Infrastructure.Settings;
using DeskSteward.Infrastructure.Power;
using DeskSteward.Services;
using DeskSteward.Services.Abstractions.Power;
using DeskSteward.Services.DesktopPins;
using DeskSteward.Services.Power;
using DeskSteward.Views.Settings;
using DeskSteward.Services.Abstractions;
using DeskSteward.Services.Abstractions.Features;
using DeskSteward.Services.Features;
using DeskSteward.Tests.Support.Features;
using DeskSteward.Services.Scraping;
using DeskSteward.Tests.Support;
using DeskSteward.ViewModels;
using DeskSteward.ViewModels.Settings;
using DeskSteward.Services.Abstractions.Weather;
using DeskSteward.Services.Weather;

namespace DeskSteward.Tests.Composition;

[Collection(WpfCollection.Name)]
public sealed class CompositionTests(WpfFixture wpf)
{
    private const string TestRegPath = @"Software\DeskStewardTests_Composition";

    private static string UniqueName() => $"DeskStewardTests_{Guid.NewGuid():N}";

    private async Task<ServiceProvider> BuildProviderAsync()
    {
        var application = await wpf.RunAsync(() => Application.Current);
        var services = new ServiceCollection().AddDeskSteward(application);
        // The later registration is the one resolved, so the user's actual settings are not touched.
        services.AddSingleton(_ => new AppSettings(TestRegPath));
        services.AddSingleton<IFeatureSettingsStore>(_ => new FakeFeatureSettingsStore());
        services.AddSingleton<IKurokoGuard>(_ => new FakeKurokoGuard());
        return services.BuildServiceProvider();
    }

    [Fact]
    public void TryAcquire_NameAlreadyHeld_ReturnsNull()
    {
        var name = UniqueName();
        using var first = SingleInstanceGuard.TryAcquire(name);

        Assert.NotNull(first);
        Assert.Null(SingleInstanceGuard.TryAcquire(name));
    }

    [Fact]
    public void TryAcquire_AfterDispose_AcquiresAgain()
    {
        var name = UniqueName();
        SingleInstanceGuard.TryAcquire(name)!.Dispose();

        using var second = SingleInstanceGuard.TryAcquire(name);

        Assert.NotNull(second);
    }

    [Fact]
    public void TryAcquire_TwoNames_HoldsBoth()
    {
        var (first, second) = (UniqueName(), UniqueName());
        using var guard = SingleInstanceGuard.TryAcquire(first, second);

        Assert.NotNull(guard);
        Assert.Null(SingleInstanceGuard.TryAcquire(first));
        Assert.Null(SingleInstanceGuard.TryAcquire(second));
    }

    [Fact]
    public void TryAcquire_SecondNameAlreadyHeld_ReleasesTheFirst()
    {
        var (first, second) = (UniqueName(), UniqueName());
        using var holder = SingleInstanceGuard.TryAcquire(second);

        Assert.Null(SingleInstanceGuard.TryAcquire(first, second));
        using var reacquired = SingleInstanceGuard.TryAcquire(first);
        Assert.NotNull(reacquired);
    }

    [Fact]
    public void TryAcquire_TwoNamesAfterDispose_AcquiresBothAgain()
    {
        var (first, second) = (UniqueName(), UniqueName());
        var guard = SingleInstanceGuard.TryAcquire(first, second)!;
        guard.Dispose();
        guard.Dispose();

        using var again = SingleInstanceGuard.TryAcquire(first, second);

        Assert.NotNull(again);
    }

    [Fact]
    public async Task AddDeskSteward_Services_CanBeResolved()
    {
        await using var provider = await BuildProviderAsync();

        Assert.Single(provider.GetServices<IHostedService>().OfType<ScrapeHostedService>());
        Assert.NotNull(provider.GetRequiredService<MainViewModel>());
        Assert.NotNull(provider.GetRequiredService<SnapshotPump>());
        Assert.NotNull(provider.GetRequiredService<SettingsWindowViewModel>());
        var service = provider.GetRequiredService<WeatherService>();
        Assert.Same(service, provider.GetRequiredService<IWeatherMonitor>());
        Assert.Contains(service, provider.GetServices<IHostedService>());
        Assert.Same(provider.GetRequiredService<OpenMeteoClient>(), provider.GetRequiredService<IRegionSearch>());
    }

    [Fact]
    public async Task AddDeskSteward_FeatureHost_IsSharedAcrossItsInterfaces()
    {
        await using var provider = await BuildProviderAsync();

        var host = provider.GetRequiredService<FeatureHost>();

        Assert.Same(host, provider.GetRequiredService<IFeatureHost>());
        Assert.Same(host, provider.GetRequiredService<ITrayFeatures>());
    }

    // The real implementations on the real feature thread. Settings, backup, state and the signal name are
    // replaced so that nothing of the user's is touched.
    [Fact]
    public async Task AddDeskSteward_FeatureHost_StartsAndStopsWithTheRealImplementations()
    {
        var directory = Path.Combine(Path.GetTempPath(), UniqueName());
        var application = await wpf.RunAsync(() => Application.Current);
        var services = new ServiceCollection().AddDeskSteward(application);
        var store = new FakeFeatureSettingsStore();
        store.Stored.Features.Hotkeys = true;
        store.Stored.Features.ProcessPriority = true;
        services.AddSingleton<IFeatureSettingsStore>(_ => store);
        services.AddSingleton<IKurokoGuard>(_ => new FakeKurokoGuard());
        services.AddSingleton(sp => new PowerModeBackup(directory, sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IPowerToggleListener>(_ => new PowerToggleListener(UniqueName()));
        services.AddSingleton(_ => new DesktopPinRecordStore(directory));
        await using var provider = services.BuildServiceProvider();
        var host = provider.GetRequiredService<FeatureHost>();
        var notifications = new List<string>();
        host.NotificationRequested += notifications.Add;

        await host.StartAsync();
        var state = host.GetTrayState();
        await host.ApplyAsync(s => s.Features.Hotkeys = false);
        await host.StopAsync();

        Assert.False(host.Status.IsKurokoRunning);
        Assert.False(state.IsIndicatorEnabled);
        Assert.Empty(notifications);
    }

    [Fact]
    public async Task AddDeskSteward_SettingsWindow_CanBeBuilt()
    {
        var application = await wpf.RunAsync(() => Application.Current);
        var services = new ServiceCollection().AddDeskSteward(application);
        services.AddSingleton(_ => new AppSettings(TestRegPath));
        services.AddSingleton<IFeatureSettingsStore>(_ => new FakeFeatureSettingsStore());
        services.AddSingleton<IKurokoGuard>(_ => new FakeKurokoGuard());
        await using var provider = services.BuildServiceProvider();

        await wpf.RunAsync(() =>
        {
            var window = provider.GetRequiredService<SettingsWindow>();
            window.Initialize();
            window.Close();
            return true;
        });
    }

    [Fact]
    public async Task AddDeskSteward_UserSettings_IsTheAppSettingsInstance()
    {
        await using var provider = await BuildProviderAsync();

        Assert.Same(provider.GetRequiredService<AppSettings>(), provider.GetRequiredService<IUserSettings>());
    }
}
