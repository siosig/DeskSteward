# DeskSteward

A lightweight desktop helper for Windows 11 (WPF / .NET 11). Besides a system monitor widget for CPU, memory, GPU, disk, network, and temperature sensors, it helps you operate your desktop with [integrated features](#integrated-features) such as global hotkeys, startup apps, process priority rules, and an IME indicator.

> Japanese version: [README.ja.md](README.ja.md)

## What you can do

The screenshots are from a PC whose Windows display language is Japanese; on other languages the UI is in English. The region name under the weather is masked.

<table>
<tr>
<th>Watch your PC at a glance</th>
<th>Operate your desktop</th>
</tr>
<tr>
<td valign="top" width="320">
<img src="docs/images/main-window.png" width="300" alt="DeskSteward main window: weather, calendar with analog clock, memory, CPU, GPU, motherboard temperatures, disks, and network">
</td>
<td valign="top">
<p><b>Global hotkeys</b>: move windows between virtual desktops and monitors, control media, switch the power mode, and more.</p>
<img src="docs/images/settings-hotkeys.png" width="420" alt="Hotkeys tab of the settings window listing key combinations and their actions">
<p><b>Process priority rules</b>: lower the priority of background apps and keep them on E-cores.</p>
<img src="docs/images/settings-priority-rules.png" width="420" alt="Priority rules tab of the settings window listing process names, priorities, and E-core restriction">
</td>
</tr>
</table>

- **System monitor**: memory and page file, CPU, GPU, disk I/O, and network with trend graphs, plus the top-5 processes by memory, CPU, and GPU.
- **Temperatures and fan**: CPU, GPU, motherboard, memory, and drives.
- **Date, time, and weather**: calendar with an analog clock, and the current weather of your region (off by default).
- **Desktop helpers**: IME indicator, startup apps with window placement, apps shown on all virtual desktops, hotkeys, and priority rules. See [Integrated features](#integrated-features).

## Table of Contents

1. [What you can do](#what-you-can-do)
2. [Overview](#overview)
3. [Requirements](#requirements)
4. [Install DeskSteward](#install-desksteward)
5. [Install the dependencies for the zip version](#install-the-dependencies-for-the-zip-version)
6. [Verify it's working](#verify-its-working)
7. [Integrated features](#integrated-features)
8. [Configuration](#configuration)
9. [Security notes](#security-notes)
10. [Troubleshooting](#troubleshooting)
11. [License](#license)

## Overview

DeskSteward depends on exactly two other pieces of software, both running locally on your machine. It never talks to the network beyond your own loopback address, unless you turn on the [weather display](#integrated-features), which is off by default (see [Security notes](#security-notes)).

All on-screen text (main window, tray menu, settings, dialogs, and notifications) is in Japanese when the Windows display language is Japanese, and in English otherwise. Proper nouns, units, and technical names are not translated. Logs and installer messages are in English.

| Software | Endpoint it polls | What it provides | Default interval |
| --- | --- | --- | --- |
| [windows_exporter](https://github.com/prometheus-community/windows_exporter) | `http://127.0.0.1:9182/metrics` | CPU usage/C-states, memory, GPU usage, disk I/O, network, top-5 processes, ACPI thermal zone (fallback only — see below) | 1 second |
| **[LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor)** (required) | `http://127.0.0.1:8085/metrics` | CPU package/core, GPU, motherboard, DIMM, and storage temperatures | 5 seconds |

**DeskSteward cannot show any temperature reading (CPU, GPU, motherboard, memory, or storage) without LibreHardwareMonitor, and LibreHardwareMonitor itself must run with administrator rights** to read hardware sensors at all. Without it, the CPU card falls back to your machine's ACPI thermal zone — a coarse, sometimes-constant value that is not the actual CPU temperature.

```mermaid
flowchart LR
    WM[DeskSteward] -->|HTTP GET every 1s<br/>port 9182| WE[windows_exporter]
    WM -->|HTTP GET every 5s<br/>port 8085| LHM[LibreHardwareMonitor]
```

DeskSteward never opens a listening port of its own; it only makes outbound HTTP requests to these two local services, plus, only when the weather display is turned on, HTTPS requests to the services listed in [Security notes](#security-notes).

## Requirements

| Item | Requirement |
| --- | --- |
| OS | Windows 10 (21H2+) or Windows 11, or Windows Server 2016+ (windows_exporter has known compatibility issues on Server 2012 R2 and earlier) |
| .NET | Setup installs the .NET 11 Desktop Runtime x64 if it is missing. The Releases zip is self-contained (bundles its own .NET 11 runtime) — no separate install needed. Building from source requires the [.NET 11 SDK](https://dotnet.microsoft.com/download) (11.0.101 or a later 11.0.x, pinned by `global.json`). Requires an x86-64-v2 or newer CPU (any PC that meets the Windows 11 requirements qualifies). |
| Privileges | DeskSteward itself runs as a standard user. **LibreHardwareMonitor requires administrator rights.** windows_exporter runs as a Windows service under SYSTEM |

## Install DeskSteward

### Option A: Run Setup (recommended)

`DeskSteward-<version>-x64-setup.exe` installs DeskSteward together with the software it depends on. It needs Windows 11 (x64), an internet connection, and administrator approval.

1. Exit DeskSteward from the tray if it is running.
2. Download `DeskSteward-<version>-x64-setup.exe` from the [Releases](../../releases) page and run it. A release that has no setup.exe attached can be installed with Option B.
3. Because Setup isn't code-signed, Windows SmartScreen may show an "unrecognized app" warning. Click **More info** → **Run anyway**.
4. Read what Setup installs and changes, check the box, install, and approve the administrator prompt.

If an item cannot be completed, Setup names it, says what to do, and does not install DeskSteward. Fix the item and run Setup again; finished items are kept. Setup's logs are in `%SystemRoot%\Logs\DeskSteward`, and the **Log file** link on the failure page opens the log of the installer as a whole.

### What Setup installs and changes

Setup downloads only the missing items from their official sites, and verifies each download before running it. Items that already meet the requirements are not reinstalled.

| Item | Installed when missing | An existing one is used when |
| --- | --- | --- |
| .NET 11 Desktop Runtime x64 | 11.0.1 | It is version 11 |
| windows_exporter | 0.32.2 | It runs as a Windows service, version 0.31.0 or later. Setup asks you to update an older one |
| PawnIO (kernel driver that LibreHardwareMonitor uses to read sensors; proprietary, free of charge) | 2.2.0 | It is version 2.0 or later |
| LibreHardwareMonitor | 0.9.6, in `%ProgramFiles%\LibreHardwareMonitor` | It is version 0.9.5 or later, and either is under `%ProgramFiles%` or is already started by an administrator-rights logon task |

Setup also changes the following.

- windows_exporter: the service starts automatically, has the collectors DeskSteward needs, and accepts connections from this PC only. Other devices can no longer connect to it.
- LibreHardwareMonitor: its web server is enabled on port 8085 without authentication, a logon task starts it with administrator rights, and a firewall rule named `Block LibreHardwareMonitor Web Server` blocks incoming connections to the port. It is restarted while its settings change. If you approve the administrator prompt with a different account than the one signed in, the task runs as SYSTEM and only a copy under `%ProgramFiles%` is used. A task that would run as SYSTEM or gain privileges is created anew instead of being edited.
- DeskSteward: installed for the current user only in `%LOCALAPPDATA%\Programs\DeskSteward`, with a Start menu shortcut, and registered as a startup app (turn it off under Settings → Apps → Startup if you don't want it).

If Windows Defender Firewall is off, Setup finishes with a warning, because the rule cannot block anything.

### Remove the dependencies manually

Uninstalling DeskSteward (Settings → Apps → Installed apps) keeps the dependencies and their settings. To remove them, run the following in an administrator PowerShell, skipping what you still use.

1. **windows_exporter** and its service. Setup hides it from Installed apps, so uninstall it like this:

   ```powershell
   $entry = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' | Where-Object DisplayName -eq 'windows_exporter'
   msiexec /x $entry.PSChildName
   ```

   If you installed it with winget, run `winget uninstall --id Prometheus.WindowsExporter`. A service you registered by hand is removed with `Stop-Service windows_exporter` and `Remove-Service windows_exporter`.

2. **LibreHardwareMonitor**: its logon tasks, folder, and firewall rule. A copy installed elsewhere (for example by winget) has to be removed from there.

   ```powershell
   Get-ScheduledTask -TaskName "LibreHardwareMonitor*" | Unregister-ScheduledTask -Confirm:$false
   Stop-Process -Name LibreHardwareMonitor -ErrorAction SilentlyContinue
   Remove-Item "$env:ProgramFiles\LibreHardwareMonitor" -Recurse -Force
   Remove-NetFirewallRule -DisplayName "Block LibreHardwareMonitor Web Server"
   ```

3. **PawnIO**: uninstall `PawnIO` under Settings → Apps → Installed apps.
4. **.NET 11 Desktop Runtime**: uninstall it from the same list, unless another application needs it.

### Option A2: Build setup.exe

`Build-Installer.ps1` publishes a **framework-dependent** build, packages it as an MSI (`WindowsInstaller/`), and wraps it in the setup bundle (`WindowsSetup/`). Both are [WiX v7](https://wixtoolset.org/) projects. It needs the .NET 11 SDK and PowerShell 7, and downloads the dependency installers to verify them. The setup.exe does not contain them; it downloads them when it runs.

**WiX license (building the installer only).** WiX v7 requires you to accept its [Open Source Maintenance Fee (OSMF) EULA](https://docs.firegiant.com/wix/osmf/) before it will build. Accept it in one of two ways:

- `pwsh ./Build-Installer.ps1 -AcceptWixEula` — accepts for that run only.
- `wix eula accept wix7` — once per user per PC (requires the `wix` command-line tool).

If you use WiX binary releases to generate revenue and your annual gross revenue is US$10,000 or more, a maintenance fee applies; you must accept the EULA even if no fee applies to you. None of this affects running the app or Options A, B, and C.

```powershell
pwsh ./Build-Installer.ps1 -AcceptWixEula   # -> artifacts/installer/DeskSteward-<version>-x64-setup.exe
```

The MSI next to it is an intermediate file.

### Option B: Download the zip

1. Download `DeskSteward-vX.Y.Z-win-x64.zip` from the [Releases](../../releases) page.
2. Extract it anywhere and run `DeskSteward.exe`. It's self-contained; no .NET runtime install is required. The zip also holds `Setup-Dependencies.ps1` and its `dependency-setup` folder, which you need only to set up the dependencies.
3. Because the executable isn't code-signed, Windows SmartScreen may show an "unrecognized app" warning the first time you run it. Click **More info** → **Run anyway**. This is expected for an unsigned open-source binary — there's no code-signing certificate behind this project.
4. Set up the dependencies as described in [Install the dependencies for the zip version](#install-the-dependencies-for-the-zip-version).

### Option C: Build from source

```powershell
git clone git@github.com:siosig/DeskSteward.git
cd DeskSteward
dotnet build DeskSteward.slnx -c Release
# or, to build a single self-contained DeskSteward.exe (same as the Release download):
dotnet publish DeskSteward/DeskSteward.csproj -c Release -o publish/win-x64
```

`dotnet publish` writes exactly one file, `DeskSteward.exe`, to `publish/win-x64` (the icon is embedded in the exe and no `.pdb` is published) — no `-r`/`--self-contained` flags needed (the project targets `win-x64` and self-contained by default for publishing).

## Install the dependencies for the zip version

Setup (Option A) does this for you. Follow this section only if you use the zip or your own build.

### Recommended: `Setup-Dependencies.ps1`

In the folder you extracted the zip to, run:

```powershell
powershell -ExecutionPolicy Bypass -File .\Setup-Dependencies.ps1
```

It asks for confirmation and for administrator approval, then does for the dependencies what Setup does: it downloads the missing ones (windows_exporter, PawnIO, LibreHardwareMonitor) from their official sites, checks their SHA-256, configures them, and shows the items that need attention. It does not install the .NET runtime, which the exe in the zip does not need. Running it again is safe. `-Yes` skips the confirmation. From a repository checkout, run `pwsh ./Build-Installer.ps1` first and then `tools/Setup-Dependencies.ps1`.

### Alternative: `winget configure`

This method does not install through the same checks: it places LibreHardwareMonitor in your user folder and starts it from there with administrator rights, so a program running under your account could replace it and gain those rights. Prefer the script above.

The repository ships a [WinGet Configuration file](https://learn.microsoft.com/windows/package-manager/configuration/) that installs both dependencies and applies the settings DeskSteward needs in one step (one UAC prompt).

```powershell
winget configure validate -f .config/configuration.winget
winget configure test     -f .config/configuration.winget
winget configure          -f .config/configuration.winget --accept-configuration-agreements
```

This installs windows_exporter as a Windows service (collectors: `cpu,memory,system,logical_disk,net,process,gpu`, bound to `127.0.0.1:9182` only, no firewall exception), installs LibreHardwareMonitor via winget, enables its remote web server on port 8085, registers a logon task that starts it with administrator rights, and blocks inbound connections to port 8085 (LibreHardwareMonitor cannot be restricted to loopback only, so the firewall does that job instead). The first run downloads the required DSC modules (`Microsoft.WinGet.DSC`, `PSDscResources`) from the PowerShell Gallery.

Re-running `winget configure` is safe — it only changes what's not already in the desired state.

**Updating windows_exporter**: `winget upgrade` cannot replace the executable of a running service. Stop the service first: `Stop-Service windows_exporter`, run the upgrade, then `Start-Service windows_exporter`.

### Manual setup

If `winget configure` isn't available in your environment, the same end state can be reached by hand.

1. **windows_exporter**: `winget install --id Prometheus.WindowsExporter --exact --scope machine` (or download the MSI from [Releases](https://github.com/prometheus-community/windows_exporter/releases)). Write `%ProgramData%\windows_exporter\config.yaml`:

   ```yaml
   collectors:
     enabled: cpu,memory,system,logical_disk,net,process,gpu
   web:
     listen-address: 127.0.0.1:9182
   log:
     level: warn
   ```

   Then register and start it as a service (administrator PowerShell):

   ```powershell
   $exe = "$env:ProgramFiles\WinGet\Links\windows_exporter.exe"
   New-Service -Name windows_exporter -BinaryPathName "`"$exe`" --config.file=`"$env:ProgramData\windows_exporter\config.yaml`"" -DisplayName "windows_exporter" -StartupType Automatic
   Start-Service windows_exporter
   ```

2. **LibreHardwareMonitor**: `winget install --id LibreHardwareMonitor.LibreHardwareMonitor --exact`. Launch it **as Administrator**, then `Options` → `Remote Web Server` → set `Port` to `8085` and check `Run`.

3. **Auto-start LibreHardwareMonitor at logon with admin rights** (administrator PowerShell):

   ```powershell
   $Action    = New-ScheduledTaskAction -Execute "C:\path\to\LibreHardwareMonitor.exe"
   $Trigger   = New-ScheduledTaskTrigger -AtLogOn
   $Principal = New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType Interactive -RunLevel Highest
   # The defaults stop the task after 72 hours and do not start it on battery power.
   $Settings  = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
   Register-ScheduledTask -TaskName "LibreHardwareMonitor" -Action $Action -Trigger $Trigger -Principal $Principal -Settings $Settings
   ```

4. **Block LibreHardwareMonitor's web server from the network** (administrator PowerShell; its bind address cannot be restricted to loopback):

   ```powershell
   New-NetFirewallRule -DisplayName "Block LibreHardwareMonitor Web Server" -Direction Inbound -Action Block -Protocol TCP -LocalPort 8085
   ```

## Verify it's working

Before launching DeskSteward, confirm both endpoints respond as expected.

**windows_exporter — are the disabled-by-default collectors on?**

```powershell
$lines = (Invoke-WebRequest -Uri "http://127.0.0.1:9182/metrics" -UseBasicParsing).Content -split "`n"
$lines | Select-String "^windows_process_working_set_bytes"          # process list
$lines | Select-String "^windows_gpu_engine_time_seconds_total"            # GPU usage
```

If both return at least one line, `process` / `gpu` are enabled. Empty output means `ENABLED_COLLECTORS` (or `config.yaml`'s `collectors.enabled`) is missing one of them.

**LibreHardwareMonitor — are the temperature sensors reachable?**

```powershell
$lhm = (Invoke-WebRequest -Uri "http://127.0.0.1:8085/metrics" -UseBasicParsing).Content -split "`n"
$lhm | Select-String "^lhm_cpu_temperature_celsius"                    # CPU (package/per-core)
$lhm | Select-String "^lhm_gpu\w+_temperature_celsius"                 # GPU
$lhm | Select-String "^lhm_motherboard_temperature_celsius"            # motherboard (Mother row)
$lhm | Select-String "^lhm_memory_temperature_celsius"                 # DIMM (m: Memory row)
```

Each command should return at least one line. If a command returns nothing, that card's temperature (and, for CPU/GPU/Mother, its min/max/avg row) will show "--". This is most often because LibreHardwareMonitor isn't running as Administrator — it needs elevation to read hardware sensors at all — or because your hardware doesn't expose that particular sensor (e.g. some motherboards don't report every Mother-row item; see [Troubleshooting](#troubleshooting)).

## Integrated features

The following features, formerly provided by the separate Kuroko app, are part of DeskSteward. They run in one process with one tray icon and need no administrator rights. **Every feature that runs by itself is disabled by default**; enable the ones you want in the Settings window.

| Feature | What it does |
| --- | --- |
| IME indicator | Shows a mark near the mouse cursor while the Japanese IME is on. Its color follows the power mode (best power efficiency: blue, balanced: red, best performance: yellow) |
| Background image | Shows an image in a screen corner while the Japanese IME is on. Ctrl+drag to move it; the position is saved |
| Power mode switching | From the tray menu, a hotkey, or `/powertoggle` (always available) |
| Process priority rules | Applies a priority to the processes you list, optionally restricting them to E-cores on CPUs that have them (up to 30) |
| Show on all desktops | Sets the apps you list to "Show on all desktops" for virtual desktops (up to 30) |
| Startup apps | Launches the registered programs when DeskSteward starts and restores their saved position, size, virtual desktop, and window state (up to 30) |
| Global hotkeys | Binds key combinations to launching an app, URL, or folder, or to internal commands (volume, power, window operations, virtual desktops, text pasting, and more). One key can run up to 50 internal commands in order |
| Current weather | Shows the current weather and temperature (°C) of your region above the calendar, from the Windows location or a region you choose |

### Settings window

Open it with ⚙ in the main window or `Settings` in the tray menu. It has seven tabs.

| Tab | What you configure |
| --- | --- |
| Font | Display font and size (saved as soon as you choose) |
| General | IME indicator, background image, log level |
| Weather | Turning the weather display on or off, the region (searched by name, or the Windows location) |
| Priority rules | Feature switch, rules, polling interval |
| All desktops | Feature switch, rules, status |
| Startup apps | Feature switch, programs, arguments, window placement (takes effect at the next start) |
| Hotkeys | Feature switch, key and action bindings |

Changes other than the font take effect with "OK" or "Apply".

### Tray menu

Right-click the tray icon to toggle the indicator or the background image, choose the power mode, run a hotkey (when hotkeys are enabled and some entry is marked to appear in the tray), open `Settings`, or `Exit`. Click the icon to open the settings window. Double-click also shows the main window. The integrated features keep running when the main window is closed.

### `/powertoggle`

```powershell
DeskSteward.exe /powertoggle
```

Switches from balanced to best power efficiency, and from any other mode to balanced. If DeskSteward is running, the resident instance switches the mode and shows a notification; otherwise the mode is switched and the process exits.

### Where the settings are stored

The integrated features keep their settings as JSON in the `settings` value of the registry key `HKEY_CURRENT_USER\Software\DeskSteward\Features`. State such as the record of applied show-on-all-desktops settings is kept in `%LOCALAPPDATA%\DeskSteward\state`.

### Switching from WindowsMetrics

DeskSteward was called WindowsMetrics before version 3.0.0.

1. Exit WindowsMetrics from its tray icon before you run Setup or start the new standalone `DeskSteward.exe`.
2. Install with Setup, which replaces the old MSI version, or, if you use the standalone exe, delete the old `WindowsMetrics.exe` and use the new one.
3. Start DeskSteward. On the first start it takes over your settings and state files. The old registry key `HKCU\Software\WindowsMetrics` and the old logs remain.

Also note the following.

- If you go back to WindowsMetrics, it runs with the settings as they were at the time they were taken over.
- Rewrite any shortcuts, hotkey entries, and scheduled tasks of your own that point to the old `WindowsMetrics.exe`, including those using `/powertoggle`. The old exe's `/powertoggle` does not reach DeskSteward.
- If taking over fails on the first start, DeskSteward retries at the next start. Values that DeskSteward saved in the meantime are not overwritten with the old values.
- If you had disabled the old version's auto-start in Windows settings, disable the DeskSteward entry again.

### Migrating from Kuroko

Kuroko and the integrated features do not run at the same time. While Kuroko is running, the integrated features are paused, and a notification and a warning in the Settings window tell you so (the metrics display keeps working).

1. Exit both Kuroko and DeskSteward. If your Kuroko settings are from an older version, start Kuroko 1.5.19 once and save the settings first.
2. Run the migration script from the repository root (PowerShell 7 is required). With `-WhatIf` it only reports the counts and writes nothing.

   ```powershell
   pwsh ./tools/Migrate-KurokoSettings.ps1 -WhatIf
   pwsh ./tools/Migrate-KurokoSettings.ps1
   ```

3. Turn off Kuroko's auto-start or uninstall Kuroko, then start DeskSteward.

The script neither changes nor deletes Kuroko's settings. Features you used in Kuroko are migrated as enabled. Existing destination settings are backed up before being overwritten.

### Features that rely on undocumented mechanisms

Show on all desktops and moving windows between virtual desktops use mechanisms that Windows does not publish, so a Windows update may break them. In that case only the affected feature stops and shows the reason, and your entries are kept.

- Show on all desktops does not support Microsoft Store (UWP) apps.
- What a rule applied is undone when you delete or disable the rule and apply. Exiting or uninstalling the app does not undo it.
- When changing a priority or operating a window requires administrator rights, the app does not elevate; it reports the failure.

## Configuration

Settings live in the registry at `HKEY_CURRENT_USER\Software\DeskSteward`. Missing values fall back to sensible defaults.

| Value name | Type | Default | Meaning |
| --- | --- | --- | --- |
| `WindowsExporterIntervalMs` | DWORD | `1000` | windows_exporter poll interval, in milliseconds (clamped to 250–60000) |
| `LhmIntervalMs` | DWORD | `5000` | LibreHardwareMonitor poll interval, in milliseconds (same range) |
| `WindowsExporterUrl` | String | `http://127.0.0.1:9182/metrics` | windows_exporter endpoint |
| `LhmUrl` | String | `http://127.0.0.1:8085/metrics` | LibreHardwareMonitor endpoint |
| `FontFamilyName` | String | `Cascadia Mono` | Display font |
| `FontSize` | String | `11` | Font size (clamped to 8–24) |
| `IsCalendarExpanded` | DWORD | `0` | Whether the calendar section starts expanded |
| `IsWeatherEnabled` | DWORD | `0` | Whether the weather display is on (`1`) |
| `WeatherRegionName` | String | (none) | Name of the chosen region; when no region value is set, the Windows location is used |
| `WeatherRegionDetail` | String | (none) | Upper administrative areas and country of the chosen region |
| `WeatherRegionLatitude` | String | (none) | Latitude of the chosen region |
| `WeatherRegionLongitude` | String | (none) | Longitude of the chosen region |

Restart DeskSteward after changing any value for it to take effect. Example: poll windows_exporter every 2 seconds instead of 1, and exclude the (comparatively expensive) `process` collector by querying it directly:

```powershell
Set-ItemProperty -Path 'HKCU:\Software\DeskSteward' -Name 'WindowsExporterIntervalMs' -Value 2000 -Type DWord
Set-ItemProperty -Path 'HKCU:\Software\DeskSteward' -Name 'WindowsExporterUrl' `
  -Value 'http://127.0.0.1:9182/metrics?collect[]=cpu&collect[]=memory&collect[]=system&collect[]=logical_disk&collect[]=net&collect[]=gpu' -Type String
```

(Dropping `process` from that query string means the process Top-5 sections go blank, since that data comes only from the `process` collector.)

## Security notes

Neither endpoint requires authentication. With the `process` collector enabled, every running process name and PID is readable over plain HTTP to whoever can reach the port.

- windows_exporter must always be bound to `127.0.0.1` — never add a firewall exception for it.
- LibreHardwareMonitor's web server cannot be restricted to `127.0.0.1`, so the firewall rule `Block LibreHardwareMonitor Web Server` is what keeps it off the network — keep it in place. While Windows Defender Firewall is off, other devices may reach port 8085; turn it on, or block inbound TCP port 8085 in your firewall software.
- If you need to view these values from another machine, tunnel over SSH rather than exposing the ports directly.

The weather display is off by default. While it is off, DeskSteward does not read your location or contact any weather service. Turning it on sends the following over HTTPS.

| Destination | What is sent |
| --- | --- |
| [Open-Meteo](https://open-meteo.com/) | Your position rounded to two decimal places (about 1 km), to get the weather; the region names you search for. Searching works as soon as the checkbox is ticked, even before you save |
| [BigDataCloud](https://www.bigdatacloud.com/) | The rounded position, to look up the region name. Only the location reported by Windows is sent, never the coordinates of a region you chose |

- The free Open-Meteo API is for **non-commercial use** only ([terms](https://open-meteo.com/en/terms)). Its terms also set request limits and state that access logs, which can include coordinates, are kept for 90 days. If you use DeskSteward commercially, leave the weather display off or check the terms first.
- BigDataCloud's free reverse geocoding is limited to converting the current location of the device that sends the request ([fair use policy](https://www.bigdatacloud.com/support/fair-use-policy-for-free-client-side-reverse-geocoding-api)). If the lookup fails, the coordinates are shown instead of a region name.
- Weather data by [Open-Meteo.com](https://open-meteo.com/) ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)); region search data by [GeoNames](https://www.geonames.org/).

## Troubleshooting

| Symptom | Cause | Fix |
| --- | --- | --- |
| Nothing is displayed | windows_exporter service is stopped | `Get-Service windows_exporter`, then `Start-Service windows_exporter` and set Startup type to Automatic |
| Nothing is displayed, service is running | Port 9182 is taken by another process | `netstat -ano \| Select-String ":9182"` to find the PID; if it conflicts, change the service's port and update `WindowsExporterUrl` to match |
| CPU temperature is stuck at a low, constant value | LibreHardwareMonitor isn't running (or isn't running as Administrator), so the app has fallen back to the ACPI thermal zone, which on some machines never changes | Start LibreHardwareMonitor **as Administrator**; check with `lhm_cpu_temperature_celsius` in [Verify it's working](#verify-its-working) |
| GPU temperature shows "--" | No "GPU Core" sensor was found in LibreHardwareMonitor's output for your GPU | Confirm `lhm_gpu*_temperature_celsius` returns data; integrated/older GPUs may not expose a temperature sensor to LibreHardwareMonitor at all |
| Some Mother-row items show "--" | Your motherboard's sensor chip doesn't use the sensor names DeskSteward recognizes for that item | Compare `lhm_motherboard_temperature_celsius` output's `sensorName` values against the alias list in the project's `contracts/hardware-temperature-metrics.md`; unrecognized names are shown as "--" rather than guessed |
| DIMM / storage temperatures missing | LibreHardwareMonitor isn't running with administrator rights | Check the scheduled task runs with "Run with highest privileges"; if launched manually, right-click → "Run as administrator" |
| Process Top-5 or GPU usage are empty | `process` / `gpu` collectors disabled in windows_exporter | Re-apply with all collectors listed in `ENABLED_COLLECTORS` / `config.yaml`; check with the [verification](#verify-its-working) commands above |
| Storage temperature doesn't map to the right drive letter | WMI's disk model name and LibreHardwareMonitor's hardware name don't match | Compare `Get-CimInstance Win32_DiskDrive \| Select-Object Model` against LibreHardwareMonitor's display name; the app's fuzzy-match fallback may still miss unusual naming |
| Temperatures stop updating after sleep | Known LibreHardwareMonitor behavior: it can lose track of sensors across sleep/resume | Restart LibreHardwareMonitor; if this happens consistently, register a scheduled task that restarts it on the resume-from-sleep event |
| A dependency I don't recognize is visible on my LAN | Missing `LISTEN_ADDR`, or the LibreHardwareMonitor firewall block wasn't applied | Reinstall windows_exporter with the loopback address; confirm the `Block LibreHardwareMonitor Web Server` firewall rule exists and is enabled |
| SmartScreen blocked the download/launch | The executable isn't code-signed | Click "More info" → "Run anyway", or build from source yourself |
| Nothing useful in the app's own log | N/A — by design, only connection state changes are logged | Check `%LOCALAPPDATA%\DeskSteward\logs\desksteward-*.log` for Warning/Information entries around the time of the problem |

## License

[MIT](LICENSE) — Copyright (c) 2026 Daisuke ITO
