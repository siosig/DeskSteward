---
description: "User-facing specification of DeskSteward (display sections, weather, title bar, tray, settings window, IME indicator and background image, power mode, process priority, all desktops, startup apps, hotkeys, /powertoggle, metric sources, deliverables, storage, legacy data import, display language, logs, setup and dependencies, uninstall). Read it when checking behavior, defaults, or the valid ranges of settings."
updated: 2026-12-27
---

# DeskSteward Specification

## Overview

DeskSteward is a WPF desktop widget that continuously shows Windows system metrics (CPU, memory, GPU, disk, network, temperature). It periodically scrapes the Prometheus-format endpoints exposed by windows_exporter and LibreHardwareMonitor and displays the values. It also provides a Japanese IME state indicator and background image, power mode switching, process priority rules, show-on-all-desktops rules, startup apps, and global hotkeys (the "integrated features" below). It can also show the current weather and temperature of the region you are in (disabled initially; see "Weather").

- Target OS: Windows 11 x64
- Target CPU: x86-64-v2 or later (any PC that meets the Windows 11 requirements qualifies)
- Runtime: .NET 11. The exe distributed in the zip is self-contained and needs no separate installation. The app installed by setup.exe is framework-dependent, and setup.exe installs the .NET 11 Desktop Runtime if it is missing
- Privileges: the app runs without administrator rights. Administrator approval is requested only once, when setup.exe runs (the zip version needs none). While the app runs, operations on targets that require administrator rights are shown as failures, and elevation is never requested
- Display language: on-screen text (main window, all tray items, settings window, dialogs, notifications, and display names of internal commands) is Japanese when the Windows display language is Japanese, and English otherwise. The language is determined at startup, and a change takes effect at the next start. Proper nouns, units, technical names, and text entered by the user are not translated. Logs are always in English. The screens and messages of setup and the installer are in English

The integrated features that run automatically (IME indicator, background image, process priority monitoring, applying show-on-all-desktops rules, startup apps, hotkeys) are all disabled initially. Each one is enabled in the settings window. A disabled feature performs no keyboard monitoring or periodic monitoring. Power mode switching (tray and `/powertoggle`) is always available.

## Features

### Display sections

The main window lays out the following sections from top to bottom (`MainWindow.xaml`).

| Section | Content |
| --- | --- |
| Weather | Current weather, temperature, and region name (`WeatherSection`). Shown above the date and calendar frame only while the weather display is enabled, and not affected by expanding or collapsing the calendar (see "Weather") |
| Date and time | Current date and time (`DateTimeSection`). The heading is `📅 Date & time` (`📅 日付と時刻` in the Japanese UI) |
| Calendar | Calendar with month navigation. Clicking the heading expands or collapses it. A faint analog clock with a second hand is drawn behind the weekdays and dates (`AnalogClock`). For legibility, the hour hand is blue and the minute hand red, both drawn darker than the dial, and the second hand is white. When the date changes, the "today" highlight moves, and if the current month was shown, the calendar follows to the new month (`CalendarSection`). Weekdays are `Su` to `Sa` (`日` to `土` in the Japanese UI) |
| Memory | Used, total, and usage percentage of physical memory and the pagefile (`MemorySection`) |
| Process memory | Minimum, maximum, and average memory temperature, and the top processes by memory usage (`ProcessMemorySection`) |
| CPU | Temperature, usage, minimum, maximum, and average temperature, the C1, C2, C3, DPC, and interrupt ratios, and the top processes by CPU usage (`CpuSection`) |
| GPU | Temperature, usage, minimum, maximum, and average temperature, and the top processes by GPU usage (`GpuSection`) |
| Temperature | Temperatures of motherboard parts (SYS, CPU, MOS, PCH, Sock, PCIe, M2) (`TemperatureSection`) |
| Disk | Temperature, read and write speed, IOPS, and usage of each drive (`DiskSection`) |
| Network (total) | Interface name, receive and send speed, and a trend graph (`NetworkTotalSection`) |
| Network (per process) | Top processes by traffic (`NetworkProcessSection`) |

Fixed headings and labels follow the display language. `CPU:`, `GPU:`, `C1` to `C3`, `DPC`, `Int`, and the names of motherboard parts are not translated.

| Where used | Japanese UI | English UI |
| --- | --- | --- |
| Memory | `メモリ:`, `ページファイル:` | `Memory:`, `Pagefile:` |
| Process memory | `m: メモリ` | `m: Memory` |
| Minimum, maximum, and average temperature | `最小`, `最大`, `平均` | `min`, `max`, `avg` |
| Motherboard temperature | `マザー:` | `Mother:` |
| Network | `通信:`, `N: ネットワーク` | `Net:`, `N: Network` |

A failure in an integrated feature does not stop the metrics display. The integrated features keep running while the main window is closed and hidden.

### Title bar

The name of the current virtual desktop is shown to the right of the connection status dot and the app name. It follows a desktop switch within 500 ms. An unnamed desktop is shown by its position number as `Desktop N` (`デスクトップ N` in the Japanese UI). A long name is truncated at the end, and a tooltip shows the full name. Nothing is shown when the name cannot be determined. The ⚙ button at the top right opens the settings window.

### Tray icon

`TrayIconService` shows an icon in the notification area (the tooltip is `DeskSteward`).

| Order | Right-click menu item | Behavior |
| --- | --- | --- |
| 1 | `Toggle indicator` | Toggles the IME indicator. A check mark shows the state |
| 2 | `Toggle background image` | Toggles the background image. A check mark shows the state |
| 3 | Separator | |
| 4 | `Power mode` | Submenu with `Best power efficiency`, `Balanced`, and `Best performance`. The current mode is checked. Selecting one switches the mode and shows a notification |
| 5 | `Hotkeys` | Lists the entries that have tray display enabled and are not disabled; selecting one runs it. The item is hidden when there are none, when the hotkey feature is disabled, or while the predecessor app Kuroko is running. An entry without a name is shown as `(Untitled)` |
| 6 | Separator | |
| 7 | `Settings` | Opens the settings window. The main window is not shown |
| 8 | Separator | |
| 9 | `Exit` | Exits the app |

- Item names follow the display language. The table above shows the English UI; `Settings` and `Exit` are `設定` and `終了` in the Japanese UI.
- A left click opens the settings window. A double click shows the main window and then opens the settings window in front.
- The close button of the window does not exit; it hides the window (`MainWindow.CloseBtn_Click`).
- `Exit` immediately removes the icon and the window, closes the settings window, stops the integrated features (up to 5 seconds), stops metrics scraping (up to 5 seconds), flushes the logs, and then ends the process. A launch during that time is treated as a second instance.
- Notifications are shown as balloons titled `DeskSteward`.

### Settings window

The ⚙ button and `Settings` in the tray open the same settings window (titled `DeskSteward Settings`, or `DeskSteward 設定` in the Japanese UI). If it is already open, it is brought to the front, and it is not modal. The `OK`, `Cancel`, and `Apply` buttons are at the bottom. `OK` applies and closes; `Cancel` and the close button discard the changes and close. All three buttons are disabled while changes are being applied.

| Tab | Items |
| --- | --- |
| `Font` | Font name and size (8 to 24). A selection is saved and applied immediately. `Cancel` does not revert it |
| `General` | Indicator visibility, size, opacity (step 0.05), X and Y offsets, IME ON text, and IME OFF text. Background image visibility, size, opacity, image file (browse and clear), reset to the default position, and a note about dragging. Log level (6 levels) |
| `Weather` | Weather display on/off with a note on what is sent, current region, return to the Windows location, region search and candidates, link to the Windows location settings, data attribution |
| `Priority rules` | Feature on/off, rule list (process name, priority, E-cores only, enabled), polling interval, warning about denied attempts |
| `All desktops` | Feature on/off, rule list (process name, enabled, status), reason why it is unavailable |
| `Startup apps` | Feature on/off, list (program, enabled, placement, result) |
| `Hotkeys` | Feature on/off, list (key, action, comment). A tooltip in the action column shows the full text |

- The enabled column of a list shows `○` when enabled and is empty when disabled. The status and result columns show `—` for disabled entries.
- Failed rows and rows of rules that lack privileges have a different background color.
- While the predecessor app Kuroko is running, a warning banner is shown at the top of the window (see "Running alongside Kuroko").
- If saving fails, the values stay in effect only while the app is running, and a balloon reports it.
- Numeric fields change by one step with the up and down keys, and are clamped to the valid range when focus leaves the field or Enter is pressed. A value that is not a number reverts to the previous one.

The expanded or collapsed state of the calendar is also saved. The window position and width are saved during application shutdown (the window's `Closing` triggered by `Shutdown`). The close button only hides the window, so nothing is saved then. These are restored at startup.

## IME indicator and background image

The indicator is a small mark that appears near the mouse cursor, and the background image is a separate image that appears in a corner of the screen. The two are independent; a setting of one does not affect the other.

| Target | Display condition |
| --- | --- |
| Indicator | The input language is Japanese, the IME is ON, and the indicator is enabled |
| Background image | The input language is Japanese, the IME is ON, and the background image is enabled |

Both are hidden when the IME is OFF or the input state is not Japanese. The indicator text is the IME ON text (default `あ`, 1 to 8 characters). The IME OFF text (default `A`) is only saved and is not used for drawing.

| Indicator item | Default | Valid range |
| --- | --- | --- |
| X and Y offsets (logical px from the cursor position) | 15, 15 | ±1000000. If the indicator would leave the screen, its position is corrected when drawn |
| Size (side length, logical px) | 34 | 20 to 100 |
| Opacity | 0.9 | 0.10 to 1.00 |

The background color of the indicator follows the Windows power mode. If the mode cannot be read, it is treated as `Balanced`.

| Power mode | Color |
| --- | --- |
| `Best power efficiency` | Blue (`#3B82F6`) |
| `Balanced` | Red (`#EF4444`) |
| `Best performance` | Yellow (`#EAB308`) |

| Background image item | Default | Valid range |
| --- | --- | --- |
| Size (side length, logical px; scaled by the DPI of the monitor it is shown on) | 128 | 32 to 512 |
| Opacity | 1.0 | 0.10 to 1.00 |
| Image file (absolute path of a PNG) | Empty (bundled image) | — |

- The image is drawn to fit inside a square while keeping its aspect ratio. If the specified file cannot be read, the bundled image is used; if that cannot be read either, nothing is shown.
- An image that has never been moved is placed at the top right of the work area of the primary monitor, 16 logical px from the right and top edges.
- It accepts mouse input only while Ctrl is held, and can then be moved by dragging with the left button. Otherwise input passes through to the windows below.
- The position is fixed where the button is released, and is moved inward if it would extend beyond the work area. It is saved as the monitor identifier, the reference corner, and the distance from that corner (0 to 100000 logical px), and is kept across restarts.
- If the saved monitor does not exist, the image is shown on the primary monitor, and the saved position is not rewritten.
- Pressing `Reset to default position` and applying returns it to the never-moved state.

## Power mode

The three Windows power modes are covered: `Best power efficiency`, `Balanced`, and `Best performance`.

- The switch operation alternates between `Best power efficiency` and `Balanced`. If the current mode is `Best performance`, it switches to `Balanced`.
- Before switching, the current mode is saved as a backup. If a backup remains at the next start, that mode is restored and the backup is deleted. This prevents the mode from staying changed after an abnormal exit.
- A normal exit deletes the backup.
- There are three routes: the tray submenu, the internal commands of hotkeys, and `/powertoggle`. A switch made while the app is resident is reported with the balloon `Power mode: <name>`.

## Process priority

Processes with the specified names are monitored at a fixed interval, and their priority is changed automatically. Monitoring runs only when the feature is enabled and there is at least one enabled rule.

| Item | Description | Default | Valid range |
| --- | --- | --- | --- |
| Number of rules | | None | Up to 30 |
| Polling interval (seconds) | | 1 | 1 to 1800 |
| Process name | Matched without the trailing `.exe` | None | Must not be empty |
| Priority | `Idle`, `BelowNormal`, `Normal`, `AboveNormal`, `High`, `Realtime` | `Normal` | 6 levels |
| Enabled | | Enabled | |
| E-cores only | Runs the target only on E-cores. No restriction on CPUs without E-cores | Disabled | |
| Max backoff exponent | Upper limit of the exponential backoff while applying keeps failing | 6 | 0 to 10 |

Rules for processes that cannot be operated without administrator rights are shown in a different color in the list, with the number of denied attempts.

## All desktops

The virtual desktop option "show on all desktops" is applied automatically to apps specified by process name. Only regular desktop apps are covered; Microsoft Store (UWP) apps are not.

- Up to 30 rules. Process names are matched ignoring case and the trailing `.exe`. Empty names, duplicates, and `ApplicationFrameHost` cannot be registered.
- Rules are applied to all visible target windows when saved and at startup. A rule that could not be applied at startup is retried, doubling the interval from 100 ms, up to the attempt with a 10-minute interval (about 24 minutes after startup). If saving adds enabled rules, retrying starts again from 100 ms.
- Rules are also applied when a target window comes to the foreground. On failure, it retries after 200 ms and 400 ms.
- The setting is applied per app and also covers windows the same app opens later. A window without an app identifier is handled per window. The focus, position, size, and show state of the target are not changed.
- If the setting is removed manually or lost due to an Explorer restart, it is applied again the next time the window comes to the foreground, as long as the rule is enabled.
- When a rule is deleted or disabled and saved, only the setting applied by this app is removed. The same applies when the feature is disabled. A setting the user made before the rule was applied is not removed.
- If removal is impossible because the window is hidden, a record is kept and removal is retried the next time the foreground changes.
- Exiting or uninstalling the app does not remove the setting. To revert it, delete the rule and save first.
- The status column shows `Not applied`, `Applied`, or `Failed (error code)`, and `—` for disabled rules.
- This feature uses a mechanism that Windows does not publish, so a Windows update may stop it from working. In that case, only this feature is stopped with the reason displayed, and the registered rules are kept.

## Startup apps

When this app starts, it launches the registered programs and applies the saved placement (virtual desktop, coordinates, size, show state). The list holds up to 30 entries.

- An entry has the absolute path of an `.exe`, arguments, an enabled flag, and a placement. The same file name (case-insensitive) cannot be registered twice. A disabled entry is neither launched nor placed.
- Launching happens only once, when this app starts. An entry enabled later in the settings window is not launched until the next start.
- No elevation dialog is shown. A program that requires elevation is shown as `Needs admin`.
- If the target is already running, it is not launched and only the placement is applied. Without a placement, the result is `Already running`. A failure of one entry does not affect the others.
- Saving a placement reads from the running target window the virtual desktop number counted from the left (starting at 1), the top-left coordinates, the width and height, and the show state (`Normal`, `Maximized`, `Minimized`). Hidden windows (including those stored in the tray) cannot be read.
- Placement is attempted up to 10 times at 1-second intervals after the window appears. It is complete once the window matches the target for 5 seconds (30 seconds for borderless windows and when the virtual desktop cannot be determined). Waiting ends 180 seconds after startup.
- If the saved virtual desktop does not exist, only the coordinates are applied on the current desktop and the result is `Position only`. If the saved rectangle does not overlap any monitor by at least 32×32 px, it is moved into the work area of the nearest monitor. Input focus is not moved.

## Global hotkeys

A key combination is assigned to opening an app, URL, or folder, or to running an internal command. The list holds up to 256 entries. The pressed keys still reach other apps, and holding them runs the action on every auto-repeat.

| Action type | Condition | Behavior |
| --- | --- | --- |
| Launch | `exe` is not empty | Opens an executable, URL, or folder. Arguments and a working directory can be specified |
| Internal command | `exe` is empty and the command ID is 0 to 120 or 200 to 299 | Runs volume, power, window, virtual desktop, text pasting, and similar operations |

- Matching requires an exact match of the key and modifier keys (Ctrl, Shift, Alt, Win; left and right are not distinguished). If several entries share a combination, the first one is used.
- A launch that does not allow multiple instances brings an existing window of the same executable to the front and stops there.
- Commands are chosen from the list in the edit dialog. A name describes the actual behavior, and ends with the Windows default shortcut when one exists.
- The arguments of macros (IDs 26, 27, 74) accept, in addition to typed text, `\rep`, `\sleep`, `\n`, `\t`, and key names such as `{CTRL}`, `{ALT}`, `{SHIFT}`, `{WIN+}`, and `{ENTER}`.
- The argument of volume (ID 78) is `M` (toggle mute), `V+n` or `V-n` (raise or lower by n%), or `Vn` (set to n%).

### Internal commands of this app

| ID | Behavior |
| --- | --- |
| 200 / 203 | Toggle the indicator / background image |
| 201 | Toggle pixel-based verification of the IME state |
| 202 | Reload the settings |
| 210 / 211 / 212 | Switch the power mode (with notification) / set `Best performance` / restore from the backup |
| 220 / 221 / 222 | Disable / enable the priority rule for the process name in the argument / disable all rules |
| 230 / 231 | Move the foreground window to the next / previous monitor (Win+Shift+→ / ←) |
| 232 / 233 | Snap left / right (Win+← / →) |
| 234 / 235 | Restore or minimize (Win+↓) / maximize vertically (Win+Shift+↑) |
| 236 / 237 | Move the foreground window to the next / previous virtual desktop |
| 238 / 239 | Do 236 / 237, then switch the view as well |

Commands 116 to 119 (switch, create, and delete virtual desktops) and 236 to 239 work on Windows 11 (build 22000 or later). Commands 236 to 239 use a mechanism that Windows does not publish, so a Windows update may stop them from working. Commands that send shortcuts first release any modifier keys still held down.

### Command sequences

Internal commands can be registered in order on one hotkey (they can be added, deleted, and reordered, and the same command can be registered repeatedly). A launch cannot be part of a sequence.

| Item | Behavior |
| --- | --- |
| Number of commands | 1 to 50 |
| Interval | One per hotkey. The wait between the end of one command and the start of the next. Default 0.1 seconds, 0 to 60 seconds |
| Overlap | Ignored while a sequence with the same content (commands, arguments, interval) is running. Sequences with different content run concurrently |
| Failure | Logged, and the remaining commands continue |
| Interruption | There is no dedicated operation. Exiting the app cancels the remaining commands. Saving the settings does not cancel them |
| Power operations | Commands placed after shutdown, restart, or sleep are not guaranteed to run |

### Entry flags and global settings

| Flag | Meaning |
| --- | --- |
| Disabled | Does nothing even when matched |
| Allow multiple instances | A launch does not look for an existing window |
| Show in tray menu | Also shown in the tray menu |
| Run at startup | Runs once when this app starts. If enabled later, it takes effect from the next start |
| Administrator | Launches as administrator |

- When `hookMode` in the global settings is `None`, the keyboard is not monitored and only execution from the tray is available. The other values (`LowLevel`, `SystemHotKey`, `Auto`) all use a low-level keyboard hook.
- When a window with administrator rights is in the foreground, this app may be unable to operate it.

## Command-line arguments

Only the first argument is interpreted. The only supported one is `/powertoggle` (case-insensitive); others are ignored.

| Situation | Behavior |
| --- | --- |
| This app is resident | Requests the switch through the named event `DeskSteward_PowerToggle` and exits. The resident instance switches and shows a notification |
| The legacy version (WindowsMetrics) is resident | If `DeskSteward_PowerToggle` does not exist, requests the switch through `WindowsMetrics_PowerToggle` next and exits |
| Neither is resident (neither event exists) | Switches in place and exits. No notification is shown and no backup is created |

`/powertoggle` is processed before the single-instance check, so it works while the app is resident. The `/powertoggle` of a leftover legacy exe does not reach DeskSteward, so rewrite the caller to use the new exe.

## Single instance and running alongside Kuroko

### Single instance

Named mutexes prevent multiple instances. Both `DeskSteward_SingleInstance` and the legacy name `WindowsMetrics_SingleInstance` are held, so the legacy and new versions are never resident at the same time, whichever starts first. The one started later exits immediately (`Composition/SingleInstanceGuard`).

### Running alongside Kuroko

While at least one automatically running feature is enabled, this app also holds the mutex of its predecessor Kuroko (`Kuroko_SingleInstance`). If Kuroko started first and the mutex cannot be acquired, the indicator, background image, process priority, show-on-all-desktops rules, and hotkeys are stopped so that hooks and indicators are not duplicated. Startup apps are not launched at startup (they are not run in a start during which Kuroko is resident). The hotkey list in the tray is empty. A balloon and the warning banner in the settings window report this. After exiting Kuroko, the features start working when the settings are applied or toggled from the tray (startup apps do not run until the next start).

## Metric sources

| Source | Default URL | Default scrape interval |
| --- | --- | --- |
| windows_exporter | `http://127.0.0.1:9182/metrics` | 1000 ms |
| LibreHardwareMonitor | `http://127.0.0.1:8085/metrics` | 5000 ms |

- The defaults are defined by `ScrapeTarget.DefaultWindowsExporterUrl`, `DefaultLhmUrl`, and related members.
- The URLs and scrape intervals can be changed through registry values (`AppSettings.WindowsExporterUrl`, `LhmUrl`, `WindowsExporterIntervalMs`, `LhmIntervalMs`). They cannot be changed in the settings window.
- A URL must be an absolute http or https URL; if it is invalid, the default is used and a warning is logged. Scrape intervals are clamped to 250 to 60000 ms.
- `ScrapeHostedService` performs the scraping without a proxy (the sources are always on loopback).

## Weather

The weather display is disabled initially. While it is disabled, the app does not obtain the position, sends nothing, runs no periodic processing, and shows nothing. It is enabled on the `Weather` tab of the settings window. A failure here does not affect the other sections.

The target region comes from the Windows location service. A region chosen manually takes precedence, and the Windows location is then not used. The weather tab takes effect with `OK` or `Apply` (which saves it) and is discarded by `Cancel`. While the check box on the tab is on, a region search sends the entered text even before the settings are saved. Applying while the weather is unavailable retries at once.

| Destination | Data sent | When |
| --- | --- | --- |
| Open-Meteo forecast (`api.open-meteo.com`) | Coordinates rounded to two decimals (about 1 km) | At each update |
| Open-Meteo geocoding (`geocoding-api.open-meteo.com`) | Search text and language (`ja` or `en`). In the Japanese UI, a variant of the text with `市` added or the trailing `市`, `区`, `町`, or `村` removed is also sent | When a region is searched |
| BigDataCloud (`api.bigdatacloud.net`) | Rounded coordinates of the position obtained from Windows, and language. Coordinates of a manually chosen region are never sent | When the region name of a new position is needed |

All requests use HTTPS and the proxy settings of the OS. No registration or key is needed. If the region name cannot be obtained, the coordinates are shown instead.

The section shows a symbol and name of the weather (clear, partly cloudy, cloudy, fog, drizzle, rain, snow, thunderstorm, or unknown), the temperature in °C with one decimal, the region name, and a link to `Open-Meteo.com`. The tooltip shows the full region name and the update time.

| Item | Behavior |
| --- | --- |
| Update interval | 10 minutes |
| Retry after a failure | After 1, 2, 4, and 8 minutes, then every 10 minutes. While location access is denied, every 1 minute |
| Expiry | A value is shown for up to 1 hour after it was fetched. After that, a message replaces it. When location access is denied, the value is removed at once |
| Messages without a value | Loading, weather unavailable, location could not be determined, or location access is off (with a link to the Windows location settings) |

Data attribution: weather data by [Open-Meteo.com](https://open-meteo.com/) ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)), place names from [GeoNames](https://www.geonames.org/), and region names of the current position from [BigDataCloud](https://www.bigdatacloud.com/). The free API of Open-Meteo is for non-commercial use.

## Deliverables

There are two deliverables.

| Deliverable | Content |
| --- | --- |
| `DeskSteward-<version>-x64-setup.exe` | Setup. It installs and configures the missing dependencies and then installs the app per user. Dependencies are not bundled; they are downloaded from their official sites and checked against SHA-256. It is not code-signed |
| `DeskSteward-v<version>-win-x64.zip` | `DeskSteward.exe` (self-contained including the .NET 11 runtime), `Setup-Dependencies.ps1`, and the `dependency-setup` folder. The script sets up windows_exporter, PawnIO, and LibreHardwareMonitor the same way setup does; it does not install the .NET runtime |
- The icon and the default background image are embedded in the exe. The `.pdb` is not published.
- Publish command of the exe in the zip: `dotnet publish DeskSteward/DeskSteward.csproj -c Release -o publish/win-x64`
- setup.exe installs the app per user with the MSI it carries and registers auto-start. It replaces the MSI of the legacy version (WindowsMetrics), leaving no auto-start entry, shortcut, or install directory under the old name.
- Command that builds setup.exe: `pwsh ./Build-Installer.ps1`
- The first version of DeskSteward is 3.0.0.

### Dependencies

setup.exe runs on x64 Windows, and its first screen lists what it installs and changes. Items that meet the requirement are not installed again.

| Item | Requirement | Action when not met |
| --- | --- | --- |
| .NET 11 Desktop Runtime | 11.0.0 or later | Installed |
| windows_exporter | The service exists and the version is 0.31.0 or later | Installed if there is no service. An older version is not updated and is reported as a failure |
| PawnIO (the kernel driver that LibreHardwareMonitor uses to read sensors) | 2.0.0 or later | Installed |
| LibreHardwareMonitor | Version 0.9.5 or later, and either under `%ProgramFiles%` or `%ProgramFiles(x86)%`, or already started by an administrator task of the target user | Installed in `%ProgramFiles%\LibreHardwareMonitor` |

Setup then configures them as follows.

- windows_exporter: enables the required collectors (`cpu`, `memory`, `system`, `logical_disk`, `net`, `process`, `gpu`), restricts listening to this PC (`127.0.0.1:9182`), and makes the service start automatically. Other devices can no longer connect. If the service does not respond after its command line is changed, the change is undone.
- LibreHardwareMonitor: enables the web server on port 8085 without authentication and starts it with a task at logon. A firewall rule that blocks incoming connections to port 8085 is created before it is started.
- The logon task runs with the highest privileges of the current user if elevation keeps that user, and as SYSTEM if it does not (a standard user). It has no execution time limit, and it starts and keeps running on battery power.
- If Windows Defender Firewall is off for any profile, including when Group Policy turns it off, other devices can reach port 8085. In this case setup shows a warning and completes.

A failed item does not stop the remaining items, and one dialog at the end (shown in front of other windows) names each item and what to do (runs without a UI only write the log and the exit code). If any item fails, the app is not installed. Finished items are kept, so resolve the problem and run setup.exe again. The record is written to `%SystemRoot%\Logs\DeskSteward\dependency-setup-<date and time>-<command>.log`.

### Uninstall

Uninstalling DeskSteward from Windows Settings removes the app. The dependencies (.NET 11 Desktop Runtime, windows_exporter, LibreHardwareMonitor, PawnIO) and their settings, such as the service, the task, and the firewall rule, remain.

## Storage

### Basic settings

Basic settings are saved in the registry under `HKEY_CURRENT_USER\Software\DeskSteward` (`AppSettings.DefaultRegPath`). `AppSettings.Save()` writes the following values.

| Value name | Type | Content |
| --- | --- | --- |
| `FontFamilyName` | REG_SZ | Font name |
| `FontSize` | REG_SZ | Font size (invariant culture string) |
| `IsCalendarExpanded` | REG_DWORD | Calendar state (1 is expanded) |
| `IsWeatherEnabled` | REG_DWORD | Weather display (1 is enabled; disabled if missing or not a DWORD) |
| `WeatherRegionName` | REG_SZ | Name of the manually chosen region |
| `WeatherRegionDetail` | REG_SZ | Parent administrative areas (may be empty) |
| `WeatherRegionLatitude` | REG_SZ | Latitude (invariant culture string) |
| `WeatherRegionLongitude` | REG_SZ | Longitude (invariant culture string) |

`WindowPositionStore.Save()` writes `Left`, `Top`, and `Width` (all REG_DWORD) to the same key. `AppSettings.Load()` also reads the source URLs and scrape intervals (`WindowsExporterUrl`, `LhmUrl`, `WindowsExporterIntervalMs`, `LhmIntervalMs`) from that key. The app does not write them.

The four `WeatherRegion` values exist only while a region is chosen manually. If the name is blank or a coordinate is missing or invalid, the Windows location is used and a warning is logged. Fetched weather and the current position are not saved.

### Settings of the integrated features

All items are saved as JSON in the value `settings` (REG_SZ) under `HKEY_CURRENT_USER\Software\DeskSteward\Features` (`schemaVersion` is 1).

| Key | Content | Default |
| --- | --- | --- |
| `features` | On/off of `processPriority`, `desktopPins`, `startupApps`, `hotkeys` | All disabled |
| `mouseCursorIndicator` | Indicator visibility, size, opacity, offsets | Hidden |
| `imeOnText`, `imeOffText` | Indicator text. Leading and trailing whitespace is removed, empty falls back to the default, truncated to 8 characters | `あ`, `A` |
| `processPriorityRules`, `pollingIntervalSeconds` | Priority rules and polling interval | Empty, 1 |
| `logLevel` | `trace`, `debug`, `info`, `warn`, `error`, `critical` | `warn` |
| `pixelVerificationIntervalMs` | Interval of pixel-based verification of the IME state (0 disables it; 0 to 60000) | 2000 |
| `hotkeySettings` | Hotkeys (up to 256), categories (up to 32), global settings | Empty |
| `backgroundImage` | Background image visibility, size, opacity, image, position | Hidden |
| `desktopPinRules` | Show-on-all-desktops rules (up to 30) | Empty |
| `startupApps` | Startup apps (up to 30) | Empty |

- Values are clamped to their valid ranges when loaded and applied. Unknown keys are skipped, and missing keys get default values.
- If the JSON is corrupt, a type does not match, or the value is not a string, it is moved to `settings.broken-<yyyyMMdd-HHmmss>` in the same key and the app starts with defaults.

### State files

They are placed in `%LOCALAPPDATA%\DeskSteward\state\`.

| File | Content |
| --- | --- |
| `power-mode-backup.json` | Power mode before switching. Deleted on normal exit or after restoring at the next start |
| `desktop-pins.json` | Record of the show-on-all-desktops settings applied by this app |

### Import from the legacy version

The legacy version means the releases before 3.0.0, named WindowsMetrics. If the import has not been completed, DeskSteward copies the legacy data to the new locations at startup.

| Target | Legacy location | Destination | Content |
| --- | --- | --- | --- |
| Settings | `HKCU\Software\WindowsMetrics` | `HKCU\Software\DeskSteward` | All values and subkeys (including the set-aside values of corrupt settings). The top-level `StartMenuShortcut` and `Installed` are excluded |
| State files | `%LOCALAPPDATA%\WindowsMetrics\state\*.json` | `%LOCALAPPDATA%\DeskSteward\state\` | Power mode backup and show-on-all-desktops record |

- Anything that already exists at the destination is not overwritten. Legacy data is neither changed nor deleted.
- The completion mark is the DWORD `LegacyImportCompleted`=1 in `HKCU\Software\DeskSteward`. The import is also marked complete when there is no legacy data.
- A failure is logged, startup continues, and the import is retried at the next start.
- Logs are not moved.
- Shortcuts, hotkey entries, and tasks that the user created to point to the legacy exe are not rewritten.

### Migration from Kuroko

The app does not read Kuroko's storage. Migration is done with the one-time script `tools/Migrate-KurokoSettings.ps1` (PowerShell 7; not included in the deliverables). Run it after exiting Kuroko, DeskSteward, and the legacy WindowsMetrics (the script checks whether `Kuroko`, `DeskSteward`, or `WindowsMetrics` is running). Its on-screen output is in Japanese or English.

- It migrates settings in the Kuroko 1.5.19 format (`schemaVersion` 9) and `desktop-pins.json`, and enables the features that were in use in Kuroko. The power mode backup is not migrated.
- Kuroko's settings are neither changed nor deleted. If the destination already has a value, a copy is kept before it is overwritten.
- With `-WhatIf`, nothing is written and only the counts are shown.

### Logs

Serilog writes to `%LOCALAPPDATA%\DeskSteward\logs\` (file name `desksteward-<date>.log`). A new file is started each day, files are split at 1 MiB, and up to 5 files are kept.

- The minimum level is Information (Warning for the `Microsoft` and `System` namespaces).
- Logs of the integrated features follow the log level on the `General` tab of the settings window (default Warning).
- Passwords, clipboard contents, and macro bodies are not logged.
- Coordinates, region names, and region search text are not logged.
- If loading the basic settings reverted any value to its default, it is logged as Warning at startup.
