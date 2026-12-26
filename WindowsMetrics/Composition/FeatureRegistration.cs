using Microsoft.Extensions.DependencyInjection;
using WindowsMetrics.Infrastructure.DesktopPins;
using WindowsMetrics.Infrastructure.Hotkeys;
using WindowsMetrics.Infrastructure.Power;
using WindowsMetrics.Infrastructure.Priority;
using WindowsMetrics.Infrastructure.Windows;
using WindowsMetrics.Services.Abstractions.DesktopPins;
using WindowsMetrics.Services.Abstractions.Hotkeys;
using WindowsMetrics.Services.Abstractions.Power;
using WindowsMetrics.Services.Abstractions.Priority;
using WindowsMetrics.Services.DesktopPins;
using WindowsMetrics.Services.Hotkeys;
using WindowsMetrics.Services.Power;
using WindowsMetrics.Services.Priority;
using WindowsMetrics.Infrastructure.StartupApps;
using WindowsMetrics.Services.Abstractions.StartupApps;
using WindowsMetrics.Services.StartupApps;
using WindowsMetrics.Infrastructure.Features;
using WindowsMetrics.Infrastructure.Ime;
using WindowsMetrics.Infrastructure.Input;
using WindowsMetrics.Infrastructure.Overlays;
using WindowsMetrics.Infrastructure.Screens;
using WindowsMetrics.Infrastructure.Settings;
using WindowsMetrics.Infrastructure.Threading;
using WindowsMetrics.Services.Abstractions.Features;
using WindowsMetrics.Services.Abstractions.Ime;
using WindowsMetrics.Services.Abstractions.Input;
using WindowsMetrics.Services.Abstractions.Overlays;
using WindowsMetrics.Services.Abstractions.Screens;
using WindowsMetrics.Services.Abstractions.Windows;
using WindowsMetrics.Services.Features;
using WindowsMetrics.Services.Ime;

namespace WindowsMetrics.Composition;

using ICommandExecutor = WindowsMetrics.Services.Abstractions.Hotkeys.ICommandExecutor;

internal static class FeatureRegistration
{
    public static IServiceCollection AddFeatures(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<FeatureThread>();
        services.AddSingleton<IFeatureDispatcher>(sp => sp.GetRequiredService<FeatureThread>());
        services.AddSingleton<IFeatureSettingsStore>(sp => new FeatureSettingsStore(sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IKurokoGuard>(_ => new KurokoGuard());

        services.AddSingleton<IDisplayInfo, DisplayInfo>();
        services.AddSingleton<IKeyboardHook, KeyboardHook>();
        services.AddSingleton<IMouseTracker, MouseTracker>();
        services.AddSingleton<IForegroundWatcher, ForegroundWatcher>();
        services.AddSingleton<IForegroundWindowInfo, ForegroundWindowInfo>();
        services.AddSingleton<IImeDetector, ImeDetector>();
        services.AddSingleton<IPixelImeDetector, PixelImeDetector>();
        services.AddSingleton<IIndicatorWindow, CursorIndicatorWindow>();
        services.AddSingleton<IBackgroundImageWindow, BackgroundImageWindow>();
        services.AddSingleton<ImeMonitor>();
        services.AddSingleton<ImeOverlayFeature>();

        services.AddSingleton<IWindowFinder, WindowFinder>();

        services.AddSingleton<IPowerModeService, PowerModeService>();
        services.AddSingleton(sp => PowerModeBackup.CreateDefault(sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IPowerToggleListener>(_ => new PowerToggleListener());

        services.AddSingleton<IECoreCpuInfo, ECoreCpuInfo>();
        services.AddSingleton<IProcessPriorityService, ProcessPriorityService>();
        services.AddSingleton<ProcessPriorityMonitor>();
        services.AddSingleton<IDesktopPinShell, DesktopPinShell>();
        services.AddSingleton<DesktopPinRecordStore>(_ => new DesktopPinRecordStore());
        services.AddSingleton(sp =>
        {
            var windows = sp.GetRequiredService<IWindowFinder>();
            return new DesktopPinService(
                sp.GetRequiredService<IDesktopPinShell>(),
                sp.GetRequiredService<DesktopPinRecordStore>(),
                windows.GetForegroundTarget,
                windows.GetVisibleWindows,
                sp.GetRequiredService<TimeProvider>());
        });
        services.AddSingleton<RulesFeature>();

        services.AddSingleton<IStartupAppLauncher, StartupAppLauncher>();
        services.AddSingleton<IAppWindowPlacer, AppWindowPlacer>();
        services.AddSingleton<StartupAppService>();

        services.AddHotkeys();
        services.AddSingleton<FeatureHostServices>();

        services.AddSingleton<FeatureHost>();
        services.AddSingleton<IFeatureHost>(sp => sp.GetRequiredService<FeatureHost>());
        services.AddSingleton<ITrayFeatures>(sp => sp.GetRequiredService<FeatureHost>());
        services.AddSingleton<IFeatureCommands>(sp => sp.GetRequiredService<FeatureHost>());
        return services;
    }

    private static void AddHotkeys(this IServiceCollection services)
    {
        services.AddSingleton(sp => new CommandSet
        {
            Volume = new VolumeCommands(),
            Power = new PowerCommands(),
            Window = new WindowCommands(),
            Mouse = new MouseCommands(),
            Media = new MediaCommands(),
            Text = new TextCommands(),
            Process = sp.GetRequiredService<IProcessCommands>(),
            Display = new DisplayCommands(),
            System = new SystemCommands(),
            VirtualDesktop = new VirtualDesktopCommands(sp.GetRequiredService<IWindowFinder>()),
            WindowShortcut = new WindowShortcutCommands(),
        });
        // A new service per command: its access-denied count tells whether that command was refused.
        services.AddSingleton<IProcessCommands>(_ => new ProcessCommands(() => new ProcessPriorityService()));
        // Resolved late: the host runs the commands that call back into it.
        services.AddSingleton(sp => new AppCommands(() => sp.GetRequiredService<IFeatureCommands>()));
        services.AddSingleton<ICommandExecutor, CommandExecutor>();
        services.AddSingleton(sp => new CommandSequenceRunner(
            sp.GetRequiredService<ICommandExecutor>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<IFeatureDispatcher>().Post));
        services.AddSingleton<HotkeyService>();
    }
}
