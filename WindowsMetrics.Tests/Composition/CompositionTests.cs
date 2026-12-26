using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using WindowsMetrics.Composition;
using WindowsMetrics.Infrastructure.Settings;
using WindowsMetrics.Services;
using WindowsMetrics.Services.Abstractions;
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
    public async Task AddWindowsMetrics_UserSettings_IsTheAppSettingsInstance()
    {
        await using var provider = await BuildProviderAsync();

        Assert.Same(provider.GetRequiredService<AppSettings>(), provider.GetRequiredService<IUserSettings>());
    }
}
