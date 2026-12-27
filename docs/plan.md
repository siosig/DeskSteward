---
description: "Design of DeskSteward: layers and dependency direction, data flow, threads of the integrated features, FeatureHost, hook sharing, exclusion with Kuroko, current weather, carry-over from the previous version (WindowsMetrics), UiStrings, publish settings, MSI, setup bundle and dependency helper, icon, shutdown, static analysis exceptions, C# 15 / .NET 11 features not adopted, and test policy. Read it before changing the structure or configuration."
updated: 2026-12-27
---

# DeskSteward design

## Structure

The solution (`DeskSteward.slnx`) consists of three projects.

- `DeskSteward`: the WPF application itself (it also uses the WinForms `NotifyIcon` for the tray icon).
- `DeskSteward.DependencySetup`: the helper program that setup runs with administrator rights (see "Dependency helper").
- `DeskSteward.Tests`: xUnit v3 tests.

The installer projects `WindowsInstaller/` (MSI) and `WindowsSetup/` (bundle) are WiX projects and are not part of the slnx.

`DeskSteward` stays a single project and is split into layers by folder (namespace).

| Layer | Main contents | Layers it may reference |
| --- | --- | --- |
| `Models/` | Snapshot (`Display/MetricsSnapshot`), trend data (`Trends/`), clock calculation (`Clock/`), settings and rules of the integrated features (folders named after features, such as `Features/`, `Ime/`, and `Hotkeys/`), UI text (`Localization/`), weather types (`Weather/`) | None |
| `Services/` | Ports to the outside (`Abstractions/`), parsing (`MetricsParser`, `Parsing/`), sensor selection (`Sensors/`), collection (`Scraping/`), `MetricsChannel`, `SnapshotPump`, logic of the integrated features (`Features/FeatureHost` and folders named after features), `Diagnostics/FeatureLog`, weather fetching and updating (`Weather/`) | Models |
| `Infrastructure/` | Registry (`Settings/AppSettings`, `WindowPositionStore`, `FeatureSettingsStore`), virtual desktops, WMI, Dispatcher implementation, Win32 (`Interop/`), feature thread (`Threading/`), hook and foreground monitoring (`Input/`), marker and background image windows (`Overlays/`), carry-over from the previous version (`Legacy/`), OS operations of each feature, current position (`Weather/`) | Services, Models |
| `ViewModels/` | Screen state. `MainViewModel`, a child ViewModel per area, pages of the settings window (`Settings/`) | Services, Models |
| `Views/` (including `MainWindow`) | Presentation (`Sections/`, `Controls/`, `Converters/`, `Settings/`), Win32, tray, Mica, fonts, icon (`Shell/`) | ViewModels, `Services.Abstractions`, Models |
| `Composition/` (including `App`) | DI registration (`ServiceRegistration`, `FeatureRegistration`, `WeatherRegistration`), logging setup, single instance | All |

The marker and background image windows are Win32 windows without XAML, so they live in `Infrastructure/Overlays` (`Views` cannot reference `Infrastructure`). In addition to the layer direction, `LayerDependencyTests` checks that `Models` does not reference `FeatureLog` or `Serilog`, that `Models` and `Services` do not use the registry, the current time, and the like directly, and that they do not use `DllImport`.

`DeskSteward.Tests/Architecture/LayerDependencyTests` enforces the dependency direction by scanning the sources. Mixing pure conversions, the registry, WMI, Win32, and the tray in `Services` would make the dependency direction unreadable, so types that touch the OS were moved to `Infrastructure` and `Views/Shell`. Interfaces exist only for ports that tests replace or that cross layers.

`App.Application_Startup` performs startup. If the first argument is `/powertoggle`, it either asks the resident instance through a named event (`Infrastructure/Power/PowerToggleSignal`; `DeskSteward_PowerToggle` first, then `WindowsMetrics_PowerToggle` of the previous version) or, if neither event exists, switches the mode on the spot, and exits without creating a host or a log. Otherwise it acquires `SingleInstanceGuard` (if it cannot, it exits without creating anything; see the section "Carry-over from the previous version"), configures Serilog with `LoggingSetup`, and registers services in the Generic Host with `ServiceRegistration.AddDeskSteward`. It carries over the data of the previous version with `LegacyDataImporter`, reads the settings and applies the font, starts the host, then prepares `MainWindow`, `SnapshotPump`, and the tray in that order and shows the window. After that it starts `FeatureHost.StartAsync` without awaiting it, so that a failing feature neither delays nor ends the metrics display.

Data flows as follows.

1. `ScrapeHostedService` (`BackgroundService`) runs an independent `PeriodicTimer` loop for each scrape target (`ScrapeTarget`) and collects with `PrometheusScraper`.
2. The shared `MetricsParser` turns the result into a `MetricsSnapshot` and writes it to the `Writer` of `MetricsChannel`, on success and on failure alike. On failure it still emits a snapshot that keeps the last values, so the UI never goes blank. `MetricsParser` calls a parser per area (`Parsing/Domains/`).
3. `SnapshotPump` reads with `MetricsChannel.Reader.ReadAllAsync` and calls `MainViewModel.Apply` on the UI thread through `IUiDispatcher`, one snapshot at a time. `MetricsChannel` is an unbounded channel with a single reader.
4. `MainViewModel.Apply` updates the child ViewModels, and each section redraws on change notifications from its own ViewModel.

`SnapshotPump` is not a `BackgroundService` so that a failure to apply a snapshot does not stop the whole host. When applying fails, it logs the error once, stops only the screen updates, and keeps the application running.

ViewModels are written with CommunityToolkit.Mvvm `[ObservableProperty]` (partial properties) and `[RelayCommand]`, to remove hand-written change notification and code-behind relaying. The generated setters do not notify when the value is equal, so trends that must be redrawn even with the same value are notified through a revision number that increases every time (`TrendRevision`).

## Threads of the integrated features

The integrated features run apart from the UI thread of the metrics display, so that macro waits do not stall the display and differences in DPI awareness are not brought into the main window.

| Thread | Responsibility |
| --- | --- |
| WPF UI thread | Main window, tray, settings window |
| Feature thread (`DeskSteward.Features`, STA, Per-Monitor V2) | `FeatureHost`, markers and background images, foreground window notifications, cursor tracking, hotkey execution, power mode switching |
| Hook thread (`DeskSteward.KeyboardHook`) | Only the low-level keyboard hook callback. The received work is moved to the feature thread |
| Thread pool | IME detection, priority monitoring, showing on all desktops, placement of launched apps |

- `Infrastructure/Threading/FeatureThread` (`IFeatureDispatcher`) creates the thread on first use. Unhandled exceptions in work items are logged, and processing continues.
- The feature thread never waits synchronously for the UI thread. The only case where the UI thread waits for the feature thread is `StopForSessionEnd` at logoff and the like (2-second limit).
- Processing that handles monitor coordinates (enumerating monitors, reading and applying placement, pixel checks) switches its thread to Per-Monitor V2 with `DpiAwarenessScope`. The DPI awareness of the process and of the main window is not changed.

## FeatureHost

`Services/Features/FeatureHost` is in charge of starting, stopping, and applying the settings of the integrated features, and one instance implements `IFeatureHost` (settings window), `ITrayFeatures` (tray), and `IFeatureCommands` (internal commands).

- Only the feature thread reads and writes the actual settings, and other threads receive copies. A change from the settings window runs on the feature thread as an edit operation passed to `ApplyAsync`, and proceeds in the order of value rounding, saving, and applying.
- `SyncFeatures` aligns the running behavior with the settings (at start, after apply, and after toggling). A disabled feature creates no hook, timer, or monitor. Each step catches its exceptions individually, so one failure does not stop the others. While Kuroko is resident (`allowed` is false), it stops the markers, background images, rules, and hotkeys, and empties the hotkey list in the tray.
- `RulesFeature` passes a copy (`Clone`) of the rules to the priority monitor (`ProcessPriorityMonitor`). The monitor runs on another thread and compares the state of the rules by value, so it does not share the actual settings.
- `FeatureHost` calls back into itself through the internal commands (`CommandExecutor`), so `AppCommands` receives a `Func<IFeatureCommands>` to avoid a DI cycle.
- The static `FeatureLog` is used by the ported code, and the existing code stays with `ILogger<T>`. `LoggingLevelSwitch` changes the log level only for the integrated features.

## Sharing the keyboard hook

The low-level keyboard hook is consolidated into the single `Infrastructure/Input/KeyboardHook`, shared by IME monitoring and hotkeys. With the reference count of `Acquire`, it installs the hook on a dedicated thread when the first user appears and removes it when the last user returns it. The callback does not consume keys and does not write logs, format text, or wait.

## Exclusion with Kuroko

While any automatic feature is enabled, `Infrastructure/Features/KurokoGuard` holds the mutex `Kuroko_SingleInstance`. Running at the same time as the original Kuroko would double the hooks, markers, and rule application. If the mutex cannot be acquired, Kuroko is considered resident, the automatic features are treated as disabled, and the user is notified. The mutex is released when all of them are disabled.

## Carry-over from the previous version

The name before 3.0.0 is WindowsMetrics. Code related to the old name lives in `Infrastructure/Legacy/`.

- `LegacyNames` is the only place for the constants of the old name (mutex, power toggle event, registry key, folder name under `%LOCALAPPDATA%`). No other application code contains the old name.
- `LegacyDataImporter` copies the registry values and state files of the previous version to the new locations. `App.Application_Startup` calls it once, after `BuildHost()` (logging is available) and before `ApplySettings`. It does not overwrite anything that already exists and neither changes nor deletes the old data. A failure is logged, startup continues, and the copy is retried on the next start.
- Whether to carry over is decided by the DWORD `LegacyImportCompleted` under `HKCU\Software\DeskSteward` (1 means completed). The MSI creates this key before the first start, so the presence of the key cannot be used.
- `SingleInstanceGuard.TryAcquire(params ReadOnlySpan<string>)` acquires and holds both mutexes, `DeskSteward_SingleInstance` first and then `WindowsMetrics_SingleInstance` of the previous version. If the previous version is already running, this application exits; if the previous version is started later, it exits because its own mutex already exists. The carry-over runs after the mutexes are acquired, so the previous version is not running at that time.
- If the automatic startup of the previous version was disabled in Windows Settings, that state is not carried over to the entry with the new name, because Windows manages it per value name in an undocumented format.

## UI text in UiStrings

UI text is kept in `Models/Localization/UiStrings.resx` (English, `NeutralLanguage` is `en`) and `UiStrings.ja.resx` (Japanese). The accessors are written by hand in `internal static class UiStrings`, so that key additions are readable in diffs without relying on designer-generated code and XAML can reference them with `x:Static` as a `Models` type. Tests pin that all resx keys match the accessors and that both languages have the same keys and format placeholders.

The display language is chosen by `CultureInfo.CurrentUICulture` (the Windows display language) and resx fallback (Japanese for Japanese, neutral English otherwise). No code sets the language. So that logs do not depend on the display language, the `formatProvider` in `LoggingSetup` is `CultureInfo.InvariantCulture`.

## Analog clock in the calendar

`Views/Controls/AnalogClock` draws in `OnRender` and is placed behind the date in `CalendarSection`. The calculations are separated into `Models/Clock/` (angles in `ClockGeometry`, the displayed month when the date rolls over in `CalendarRollover`). The 1-second update timer runs only while the section is visible.

## Virtual desktop name

`Infrastructure/Desktop/VirtualDesktopReader` reads `CurrentVirtualDesktop`, `VirtualDesktopIDs`, and `Desktops\{GUID}\Name` under `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops`, and the 500 ms `DispatcherTimer` of `MainWindow` applies it by calling `DesktopViewModel.Refresh`. This structure is not an official specification, so an unexpected shape only hides the display. Showing the desktop name does not use the internal COM interface (`IVirtualDesktopManagerInternal`), because its definition changes between Windows builds. Showing a window on all desktops and moving windows between desktops have no public API, so they rely on internal COM and are built so that a failure stops only those features.

## Current weather

The weather display is independent of the integrated features: it does not run on `FeatureHost`, because it uses neither hooks nor the feature thread and has nothing to do with the exclusion with Kuroko. `Composition/WeatherRegistration.AddWeather` registers it.

- `Services/Weather/WeatherService` is both a `BackgroundService` and the `IWeatherMonitor` that the ViewModels read. Its loop checks the wall clock every 15 seconds while the display is enabled and waits indefinitely while it is disabled, so no location lookup, communication, or periodic work happens then. `RequestRefresh` (after a settings change) cancels the current wait or fetch. `Changed` is raised on an arbitrary thread.
- One fetch is done by `WeatherFetcher`. The region is the manually chosen one if set; otherwise `ILocationProvider` (`Infrastructure/Weather/WindowsLocationProvider`, WinRT `Geolocator`) supplies the position, which is rounded to two decimals before it is sent. The weather and region search come from Open-Meteo (`OpenMeteoClient`), and the name of the current position from BigDataCloud (`RegionNameClient`); if the name lookup fails, the coordinates are shown instead.
- The next update is 10 minutes after a success. After a failure it is retried in 1, 2, 4, 8, and then 10 minutes, and after a location denial in 1 minute. A value is shown for at most 1 hour from the time it was fetched.
- The HTTP clients throw, and `WeatherFetcher` turns the exceptions into a `WeatherFailure`. `WeatherService` also catches unexpected exceptions, because an exception escaping a `BackgroundService` would stop the whole host.
- The named `HttpClient` `weather` follows the proxy settings of the OS, unlike `scrape`, which is for loopback only. Coordinates and region names are not written to the log, and neither the weather nor the current position is saved. The HTTP client times out after 10 seconds. The region name lookup is cut off after 3 seconds (its failure shows the coordinates), and the position is requested with a cached value up to 10 minutes old and a timeout of 8 seconds. The region name is reused while the rounded position and the language stay the same.

## Runtime and SDK

- The runtime is .NET 11 and the language is C# 15. All projects target `net11.0-windows10.0.22000.0`, and `LangVersion` is left unspecified so that the TFM default applies (to avoid managing the TFM and language version mapping twice). The OS version in the TFM is needed to call the WinRT `Geolocator` without adding a NuGet package; 22000 is the first Windows 11 build, which matches the supported OS. It adds the Windows SDK projection (`Microsoft.Windows.SDK.NET.dll`), and the published `DeskSteward.exe` grew from 89,242,023 to 108,428,799 bytes (about 19 MB; measured with .NET SDK 11.0.101).
- `global.json` sets `version` to `11.0.101`, `rollForward` to `latestFeature`, and `allowPrerelease` to `false`. The floor is 11.0.101 so that no SDK older than this version, which includes CVE fixes, can build. `latestFeature` allows 11.0.1xx through 11.0.9xx at or above the floor and does not move to 12 or later. It expresses major version 11 while using a newer SDK needs no edit of `global.json`. `latestMajor` would also accept SDK 12 and so does not express the major version, and `disable` would require an edit on every SDK update.
- In an environment without a matching SDK, `dotnet build` stops with "A compatible .NET SDK was not found", showing the requested version and the location of `global.json`.

### Recorded exception

The user's .NET rules require .NET 10 (LTS). By the user's explicit request on 2026-11-13, this project adopted .NET 11 (STS) as an exception to that rule. Because it is STS, a move to the next LTS (.NET 12) will be needed.

## Publish settings and their reasons

The publish settings in `DeskSteward/DeskSteward.csproj` are as follows.

| Property | Value | Reason |
| --- | --- | --- |
| `PublishRuntimeIdentifier` | `win-x64` | Target RID. A plain `RuntimeIdentifier` also affects `dotnet build`, so it is not used. |
| `PublishSelfContained` | `true` | Bundles the .NET runtime so that users need no additional installation. A plain `SelfContained` is not used (a plain property would also affect `dotnet build`). |
| `PublishSingleFile` | `true` | Ships a single exe. |
| `EnableCompressionInSingleFile` | `true` | Compresses the assemblies inside the single file to limit its size. |
| `IncludeNativeLibrariesForSelfExtract` | `true` | Includes native libraries in the exe as well. |
| `IncludeAllContentForSelfExtract` | `true` | In .NET 11, without it the WPF mixed-mode DLL (`DirectWriteForwarder.dll`) cannot be read from the single file at startup and the app crashes with `BadImageFormatException` (confirmed with .NET 11 SDK 11.0.100). It extracts to a temporary directory on the first start. |
| `PublishTrimmed` | `false` | WinForms depends on COM marshalling and is not trim-safe. |
| `PublishReadyToRun` | `true` | Speeds up startup without trimming. |
| `CopyOutputSymbolsToPublishDirectory` | `false` | Keeps `.pdb` out of the publish output. It remains in the `bin/` build output, so symbols for crash analysis stay available locally. `DebugType` is left at its default. |

With these settings, the output of `dotnet publish` is the single file `DeskSteward.exe`.

## MSI installer, framework-dependent

- `WindowsInstaller/` (WiX v7, `WindowsInstaller.wixproj` and `Package.wxs`) packages the framework-dependent publish output into a per-user MSI. It is generated by `Build-Installer.ps1` (output: `artifacts/installer/DeskSteward-<version>-x64.msi`, an intermediate file that the setup bundle carries and that is not distributed on its own). The script builds the MSI with `--no-incremental`, because the WiX incremental build does not detect changes in the publish output taken in by `Files` and produces an MSI with stale binaries. It also deletes an MSI of the same version before the build and fails if none exists after the build.
- Building with WiX v7 requires agreeing to the OSMF EULA. The agreement is not written into the repository (putting `AcceptEula` in the `.wixproj` would make anyone who clones it agree without knowing). The person building agrees with `Build-Installer.ps1 -AcceptWixEula` (for that run only) or `wix eula accept wix7`.
- The self-contained and single-file settings of the csproj (section "Publish settings and their reasons") are not changed. The script overrides `PublishSelfContained=false`, `PublishSingleFile=false`, and `PublishReadyToRun=false` on the command line and separates `OutputPath` into `artifacts/build-fdd/` to avoid the lock on `bin/` by a running exe.
- Prerequisite check: the MSI refuses to install unless the `DotNetCompatibilityCheck` of `WixToolset.Netfx.wixext` (desktop, x64, 11.0.0) is satisfied.
- The install location is `%LOCALAPPDATA%\Programs\DeskSteward` (no administrator rights needed). Per-user components with a file key path trigger ICE38, ICE64, and ICE91 (ICE61 is covered in the upgrade item of this list), so they are intentionally suppressed with `SuppressIces`.
- Registration as a startup app (the HKCU Run key) is part of the main feature `Main` and always happens. As an optional feature, a major upgrade would carry over an earlier "not selected" state and the app would not be registered. Users can turn it off in Windows Settings.
- `MajorUpgrade` specifies `AllowSameVersionUpgrades="yes"`, which removes an installed older or same version before installing again (a rebuild does not change the version number). ICE61, which points out that the same version falls within the removal range, is suppressed with `SuppressIces`. Installing over a newer version is refused. Uninstall deletes the install folder.
- The `UpgradeCode` is unchanged from the MSI of the previous version (WindowsMetrics), so `MajorUpgrade` removes the old product and replaces it. No extra processing removes entries with the old name.
- `InstallerPackage_ReplacesInstalledVersionsAndRegistersStartup` in `PublishConfigurationTests` pins the same-version replacement and the registration.

## Setup bundle (setup.exe)

The only installer distributed to users is `DeskSteward-<version>-x64-setup.exe`, built by `WindowsSetup/` (a WiX Burn bundle). Downloading, verification, elevation, and the screens are left to Burn rather than written by hand. The `Chain` is in the following order.

| Package | Content | On failure |
| --- | --- | --- |
| `DesktopRuntime` | .NET 11 Desktop Runtime | Continue |
| `WindowsExporter` | windows_exporter MSI (only when there is no service) | Continue |
| `PawnIo` | PawnIO | Continue |
| `LibreHardwareMonitorFiles` | `install-lhm` of the helper extracts the zip | Continue |
| `ConfigureDependencies` | `configure` of the helper sets up, starts, and checks. It has no detect condition, so it also runs on repair | Abort |
| `DeskStewardMsi` | DeskSteward MSI (embedded in the bundle) | Abort |

- Reason for the order: LibreHardwareMonitor stops at startup without PawnIO, and the MSI fails its launch condition without the .NET 11 Desktop Runtime.
- The four dependency packages are `Vital="no"` so that setup reaches `ConfigureDependencies` even when one of them fails, and names every missing item.
- The dependencies and `ConfigureDependencies` are `Permanent="yes"`, so the dependencies remain after uninstall, because other software may use them too.
- Dependencies are not embedded; they use `Compressed="no"` and are downloaded from official URLs.
- The screen uses the `rtfLicense` theme and shows what setup installs and changes (`Changes.rtf`) in the license box.

After building the MSI, `Build-Installer.ps1` publishes the helper, prepares the files of `Dependencies.wxi` in `artifacts/dependencies/` and verifies their SHA-256, and builds the bundle with `--no-incremental`.

After building the bundle, `Build-Installer.ps1` also makes `DeskSteward-v<version>-win-x64.zip`: the self-contained single-file exe, `tools/Setup-Dependencies.ps1`, and the helper with `Dependencies.wxi`. The script reads the versions from that file and runs the helper with `install-lhm` and `configure --ui-level 4 --without-runtime`, so the rules for judging and configuring exist only in the helper. Its downloads go to a new folder under Program Files, which standard users cannot write to.

### Updating dependency versions

1. Update the file name, URL, and SHA-256 in `WindowsSetup/Dependencies.wxi`. This is the only place for URLs and SHA-256 values. Keep one definition per line (the build script reads them with a regular expression).
2. Review the minimum versions. Keep `DeskSteward.DependencySetup/Requirements.cs` and the `DetectCondition` values in `WindowsSetup/Bundle.wxs` consistent.
3. Update the versions written in `WindowsSetup/Changes.rtf`.

## Dependency helper

`DeskSteward.DependencySetup` has the commands `install-lhm` and `configure --ui-level <number>`. So that it runs even on a PC where the runtime could not be installed, it is published self-contained, as a single file, and trimmed, and it shares no code with the DeskSteward app.

- It stores no state and judges from the PC every time. Items that meet the requirements are not rewritten.
- Operations on the OS sit behind the interfaces in `Abstractions.cs`, and the implementations are in `Windows/`. `schtasks.exe` and `netsh.exe` are started by their absolute path under `System32` with an argument list. P/Invoke uses `LibraryImport` and is collected in `NativeMethods.cs`.
- Expected failures are `DependencySetupException` (with a description and a remedy), turned into a result at the entry point of each item.
- Error dialogs and the final dialog are shown topmost (`MB_SETFOREGROUND | MB_TOPMOST`), because a dialog without an owner can open behind the setup screen.
- The target user is the user of the current session, not of the elevated process. If they differ, the task runs as SYSTEM.
- An existing LibreHardwareMonitor executable is used only when it is under Program Files or an administrator task already starts it, so that an executable the user can modify is never newly started with higher privileges.
- A task that runs as SYSTEM and a task that gains privileges are created anew without carrying over the existing content. Registration deletes a task of the same name before creating it (so the old security descriptor does not remain). A SYSTEM task must have as its only action a single `Exec` that starts that executable (no arguments; the working directory is unset or the folder of the executable).
- Settings of an old LibreHardwareMonitor are carried over only when the file that was opened is the one the path names (a link or junction is not followed), and only its key/value entries are rewritten.
- The web server of LibreHardwareMonitor listens on all addresses, so the firewall rule is created before it is started.
- Right after LibreHardwareMonitor is stopped, its port 8085 is checked every 0.5 seconds, up to 6 times (about 2.5 seconds of waiting), because the listener of a process that just exited can stay visible for a moment. If the port is still in use, the item fails with `Port 8085 is used by another program.`.
- The firewall state is read from the profiles, and also from `SOFTWARE\Policies\Microsoft\WindowsFirewall\<profile>` (`EnableFirewall` = 0 means off). If it is off either way, setup shows the warning.
- The command line and configuration file of windows_exporter can contain the user's secrets, so they are not logged.

## Icon embedding

`Assets\app.ico` is embedded in the exe as an `EmbeddedResource` (`LogicalName="DeskSteward.Assets.app.ico"`) and read with `AppIconResource.OpenStream()`. Both the tray (`new Icon(Stream)`) and the window (`BitmapFrame.Create(Stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad)`) use this path. `OnLoad` finishes decoding at load time, so the stream can be closed with `using`.

This approach was chosen for the following reasons.

- A manifest resource is part of the assembly itself, so it does not depend on the extraction location of the single file or on whether a file exists.
- A relative pack URI in XAML makes `InitializeComponent()` fail in a single file, where `Assembly.Location` is empty. This path is avoided.
- Both the WinForms `Icon` and the WPF `BitmapFrame` can be created from a stream, so there is a single loading path.

Placing the icon as an adjacent file with `ExcludeFromSingleFile` was dropped because the publish output would not be a single exe. Self-extraction through `IncludeAllContentForSelfExtract` was not used for the icon, because it needs write access to the extraction location and increases the risk of failing to start in environments without it. `ApplicationIcon` (the file icon of the exe) remains as before.

## Shutdown sequence

Code after an `await` in the WPF `Application.Exit` does not run (measured with a small WPF app). Cleanup that must be awaited is therefore done before `Shutdown()`.

The tray `Exit` (a second and later request is ignored) proceeds in the following order.

1. Dispose the tray icon, hide the window, and close the settings window.
2. Wait up to 5 seconds for `FeatureHost.StopAsync` and dispose `FeatureThread`. The listeners, hotkeys, monitoring, markers and background images, power mode backup, and mutex are cleaned up in that order. Showing on all desktops is not released.
3. Wait up to 5 seconds for `IHost.StopAsync`.
4. Dispose the host and call `Shutdown()`. `Closing` runs here and the window position is saved.

`Application_Exit` does only synchronous work (disposing the tray if it is left, `FeatureHost.StopForSessionEnd`, releasing `SingleInstanceGuard`, `Log.CloseAndFlush`). A second launch and logoff also pass through here. At logoff it does not wait for the host `StopAsync` and waits only up to 2 seconds for the features to stop.

In .NET 11, if `ExecuteAsync` of a `BackgroundService` has failed, `IHost.StopAsync` rethrows that exception. The await of step 3 is wrapped in `try`/`catch (Exception)`, recorded with `Log.Warning`, and shutdown continues. The failure itself was already logged by the host when it happened. Exceptions and timeouts in step 2 are also recorded with `Log.Warning`, and shutdown continues.

Source: https://learn.microsoft.com/en-us/dotnet/core/compatibility/extensions/11/ihost-runasync-stopasync-throw-backgroundservice-failure

## Static analysis

`Directory.Build.props` (applied only to `.csproj`) sets `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild=true`, and `TreatWarningsAsErrors=true`, and the style rules are selected in `.editorconfig`. The compound value of `AnalysisLevel` takes precedence over `AnalysisMode`, so `AnalysisMode` is not written.

The exceptions are as follows.

| Rule | Handling | Reason |
| --- | --- | --- |
| CA1707 | Disabled for tests only | Keeps test names in the `Target_Condition_Result` form |
| CA1001 | Suppressed by an attribute on `App` | The lifetime of `Application` equals that of the process, and shutdown processing disposes the resources |
| CA1711 | Suppressed by an attribute on `WpfCollection` | Follows the naming of xUnit collection definitions |
| NU1901 to NU1904 | Stay as warnings | A vulnerability announcement alone must not stop a build of unchanged code |
| IDE0005 | Not enabled | Enforcing it at build needs `GenerateDocumentationFile`, which affects the publish output and CS1591 |
| IDE0305 | Not enabled | `ToArray()` is easier to read for LINQ chains |

Win32 calls use `[LibraryImport]` and are collected in `Views/Shell/NativeMethods` for the screen and in `Infrastructure/Interop/` for the integrated features. The generated code needs `AllowUnsafeBlocks=true` (no hand-written `unsafe`).

## C# 15 / .NET 11 features not adopted

Collection expression arguments (`[with(...)]`), extension blocks, and partial properties are used. The following were not adopted.

| Target | Reason for not adopting |
| --- | --- |
| `union`, `closed` | Existing tests read the properties of the candidate `ProviderHealth` directly. Rewriting for three states would spread widely |
| Labeled `break` / `continue` | There is no flag used to leave nested loops |
| Extension indexers | A named method shows better whether 0, null, or the last value is returned |
| Memory safety rules | Require the `preview` language version |
| Turning `MemoryInfo`, `DiskInfo`, and the like into records | Changes the meaning of equality. Only `sealed` is added |
| Rewriting `PrometheusTextParser` around `Span` | There is no performance requirement or measurement |
| Making the reads in `PrometheusScraper` asynchronous | Changes the thread during reads and how timeouts take effect |
| Moving `DateTimeOffset.Now` to `TimeProvider` | Only for the displayed time, the constructors used by existing tests would change |
| Specifying a comparer in `OrderBy` for drive letters and font names | The order of the font list could change |
| Implementing `ConvertBack` in converters | They are used only by one-way bindings and are never called |
| Cleaning up counters of exited processes | It is a behavior change that affects rate calculation, so it is separate work |

Source: https://learn.microsoft.com/dotnet/csharp/whats-new/csharp-15

## Test policy

- Screen tests assemble the actual sections in a collection fixture with one STA thread (`WpfFixture`) and check that there are zero binding errors and what strings are displayed. `App` is not instantiated; only the resources of `App.xaml` are loaded (instantiating it would run the real startup). `Application.Shutdown` is not called (it would overwrite the user's window position).
- Tests run on Microsoft.Testing.Platform. The `test.runner` setting in `global.json` is required, and `dotnet test` fails without it. Run with `dotnet test --solution DeskSteward.slnx`. Add `--coverlet --coverlet-output-format cobertura` to collect coverage.
- `InstallerProject_DoesNotAcceptWixEula` in `PublishConfigurationTests` pins that the `.wixproj` does not contain `AcceptEula`. `InstallerScript_BuildsTheMsiNonIncrementally` pins the `--no-incremental` option in `Build-Installer.ps1`.
- `PublishConfigurationTests` pins the value of each publish setting property, that plain `RuntimeIdentifier` and `SelfContained` are unset, that the icon is an `EmbeddedResource` rather than `Content` (with a `LogicalName` matching `AppIconResource.ResourceName`), that DeskSteward and DeskSteward.Tests have the TFM `net11.0-windows10.0.22000.0`, that the packages tied to .NET (`System.Management`, `Microsoft.Extensions.Hosting`, `Microsoft.Extensions.Http`) are 11.x, and that `global.json` has major version 11, `latestFeature`, and `allowPrerelease=false`.
- The bundle checks in `PublishConfigurationTests` pin the order of the `Chain`, `Permanent` and `Vital` of the dependencies, that `ConfigureDependencies` has no detect condition, that the four downloaded files are not embedded and have https URLs and 64-digit SHA-256 values, that the collectors of windows_exporter match `Requirements.RequiredCollectors`, that `Changes.rtf` and the failure page text name the dependencies, and that `WindowsSetup.wixproj` has no `AcceptEula`.
- The helper is tested in `DeskSteward.Tests/DependencySetup/` with stand-ins for the OS boundaries. The implementations in `Windows/` are not covered by automated tests and are checked manually on a virtual machine.
- `WeatherServiceTests` pins the update and retry timing of the weather: the 10-minute update, the backoff of 1, 2, 4, and 8 minutes capped at 10, the 1-minute retry after a location denial, the 1-hour expiry, the reset after the clock is set back, and that disabling cancels the fetch in progress. The other `Weather` tests pin the fetch, the parsing, and the types.
- `AppIconResourceTests` pins that the embedded icon can be read from the assembly and that its bytes match `Assets\app.ico` in the repository.
- `RepositoryConventionTests` pins that the old name appears only in allow-listed files, that comments and `.md` files other than `.ja.md` contain no Japanese, and that translated documents have the same number of `##` and `###` headings.
- `LegacyDataImporterTests` pins what is carried over, that nothing is overwritten, that the old data is unchanged, and the retry after a failure. The tests use registry keys containing a GUID and temporary folders.
- `UiCultureTests` pins that the UI text is Japanese under `ja-JP` and English under `en-US` and `fr-FR`.
