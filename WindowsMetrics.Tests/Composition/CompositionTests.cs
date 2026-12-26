using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using WindowsMetrics.Composition;
using WindowsMetrics.Infrastructure.Settings;
using WindowsMetrics.Infrastructure.Power;
using WindowsMetrics.Services;
using WindowsMetrics.Services.Abstractions.Power;
using WindowsMetrics.Services.DesktopPins;
using WindowsMetrics.Services.Power;
using WindowsMetrics.Views.Settings;
using WindowsMetrics.Services.Abstractions;
using WindowsMetrics.Services.Abstractions.Features;
using WindowsMetrics.Services.Features;
using WindowsMetrics.Tests.Support.Features;
using WindowsMetrics.Services.Scraping;
using WindowsMetrics.Tests.Support;
using WindowsMetrics.ViewModels;

namespace WindowsMetrics.Tests.Composition;

[Collection(WpfCollection.Name)]
public sealed class CompositionTests(WpfFixture wpf)
{
    private const string TestRegPath = @"Software\WindowsMetricsTests_Composition";

    private static string UniqueName() => $"WindowsMetricsTests_{Guid.NewGuid():N}";

    private async Task<ServiceProvider> BuildProviderAsync()
    {
        var application = await wpf.RunAsync(() => Application.Current);
        var services = new ServiceCollection().AddWindowsMetrics(application);
        // 後から登録した方が解決されるので、利用者の実際の設定に触れない。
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
    public async Task AddWindowsMetrics_Services_CanBeResolved()
    {
        await using var provider = await BuildProviderAsync();

        Assert.Single(provider.GetServices<IHostedService>().OfType<ScrapeHostedService>());
        Assert.NotNull(provider.GetRequiredService<MainViewModel>());
        Assert.NotNull(provider.GetRequiredService<SnapshotPump>());
    }

    [Fact]
    public async Task AddWindowsMetrics_FeatureHost_IsSharedAcrossItsInterfaces()
    {
        await using var provider = await BuildProviderAsync();

        var host = provider.GetRequiredService<FeatureHost>();

        Assert.Same(host, provider.GetRequiredService<IFeatureHost>());
        Assert.Same(host, provider.GetRequiredService<ITrayFeatures>());
    }

    // The real implementations on the real feature thread. Settings, backup, state and the signal name are
    // replaced so that nothing of the user's is touched.
    [Fact]
    public async Task AddWindowsMetrics_FeatureHost_StartsAndStopsWithTheRealImplementations()
    {
        var directory = Path.Combine(Path.GetTempPath(), UniqueName());
        var application = await wpf.RunAsync(() => Application.Current);
        var services = new ServiceCollection().AddWindowsMetrics(application);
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
    public async Task AddWindowsMetrics_SettingsWindow_CanBeBuilt()
    {
        var application = await wpf.RunAsync(() => Application.Current);
        var services = new ServiceCollection().AddWindowsMetrics(application);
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
    public async Task AddWindowsMetrics_UserSettings_IsTheAppSettingsInstance()
    {
        await using var provider = await BuildProviderAsync();

        Assert.Same(provider.GetRequiredService<AppSettings>(), provider.GetRequiredService<IUserSettings>());
    }
}
