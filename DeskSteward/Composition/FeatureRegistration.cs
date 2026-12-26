using Microsoft.Extensions.DependencyInjection;
using DeskSteward.Infrastructure.DesktopPins;
using DeskSteward.Infrastructure.Hotkeys;
using DeskSteward.Infrastructure.Power;
using DeskSteward.Infrastructure.Priority;
using DeskSteward.Infrastructure.Windows;
using DeskSteward.Services.Abstractions.DesktopPins;
using DeskSteward.Services.Abstractions.Hotkeys;
using DeskSteward.Services.Abstractions.Power;
using DeskSteward.Services.Abstractions.Priority;
using DeskSteward.Services.DesktopPins;
using DeskSteward.Services.Hotkeys;
using DeskSteward.Services.Power;
using DeskSteward.Services.Priority;
using DeskSteward.Infrastructure.StartupApps;
using DeskSteward.Services.Abstractions.StartupApps;
using DeskSteward.Services.StartupApps;
using DeskSteward.Infrastructure.Features;
using DeskSteward.Infrastructure.Ime;
using DeskSteward.Infrastructure.Input;
using DeskSteward.Infrastructure.Overlays;
using DeskSteward.Infrastructure.Screens;
using DeskSteward.Infrastructure.Settings;
using DeskSteward.Infrastructure.Threading;
using DeskSteward.Services.Abstractions.Features;
using DeskSteward.Services.Abstractions.Ime;
using DeskSteward.Services.Abstractions.Input;
using DeskSteward.Services.Abstractions.Overlays;
using DeskSteward.Services.Abstractions.Screens;
using DeskSteward.Services.Abstractions.Windows;
using DeskSteward.Services.Features;
using DeskSteward.Services.Ime;

namespace DeskSteward.Composition;

using ICommandExecutor = DeskSteward.Services.Abstractions.Hotkeys.ICommandExecutor;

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
