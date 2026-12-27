#requires -Version 5.1
<#
.SYNOPSIS
  Installs and configures the software DeskSteward reads its values from, without the installer.
.DESCRIPTION
  For users of the zip release or a self-built exe. Downloads the missing items (windows_exporter,
  PawnIO, LibreHardwareMonitor) from their official sites, checks their SHA-256, and runs the same
  helper the installer uses to configure them. The .NET runtime is not installed: the exe in the
  zip carries its own. Run it again at any time; items that already meet the requirements are kept.
.PARAMETER Yes
  Do not ask for confirmation.
#>
[CmdletBinding()]
param(
    [switch]$Yes,
    # Set for the elevated window this script opens, so the result stays readable.
    [switch]$Pause
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

# The zip has the helper beside this script; a repository checkout has it in the build output.
$helperDir = Join-Path $PSScriptRoot 'dependency-setup'
$helper = Join-Path $helperDir 'DeskSteward.DependencySetup.exe'
$definitionsFile = Join-Path $helperDir 'Dependencies.wxi'
if (-not (Test-Path $helper)) {
    $root = Split-Path $PSScriptRoot -Parent
    $helper = Join-Path $root 'artifacts\publish-dependency-setup\DeskSteward.DependencySetup.exe'
    $definitionsFile = Join-Path $root 'WindowsSetup\Dependencies.wxi'
}
if (-not (Test-Path $helper) -or -not (Test-Path $definitionsFile)) {
    throw 'The setup helper was not found. Use the files from the release zip, or run Build-Installer.ps1 first.'
}

$principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"", '-Pause')
    if ($Yes) { $arguments += '-Yes' }
    Start-Process -FilePath (Get-Process -Id $PID).Path -Verb RunAs -ArgumentList $arguments
    Write-Host 'Continuing in the administrator window.'
    return
}

Write-Host @'
This script installs, when missing, and configures:
  - windows_exporter (MIT): a service that starts automatically and accepts connections from this PC only
  - PawnIO (proprietary, free of charge): a kernel driver that LibreHardwareMonitor uses to read sensors
  - LibreHardwareMonitor (MPL-2.0): web server on port 8085 without authentication, started with
    administrator rights when you sign in, and a firewall rule that blocks incoming connections to that port
Items that already meet the requirements are left unchanged.
'@
if (-not $Yes -and (Read-Host 'Continue? [y/N]') -ne 'y') { return }

$dependencies = @{}
$definitions = Get-Content $definitionsFile -Raw
foreach ($define in [regex]::Matches($definitions, '<\?define (\w+)(Url|Sha256) = "([^"]+)" \?>')) {
    $name = $define.Groups[1].Value
    if (-not $dependencies.ContainsKey($name)) { $dependencies[$name] = @{} }
    $dependencies[$name][$define.Groups[2].Value] = $define.Groups[3].Value
}

# Downloads run with administrator rights, so they go where standard users cannot replace them.
$work = Join-Path $env:ProgramFiles "DeskSteward-setup-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $work | Out-Null
$rebootNeeded = $false

function Get-Dependency([string]$Name, [string]$FileName) {
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor
        [Net.SecurityProtocolType]::Tls12
    $file = Join-Path $work $FileName
    Write-Host "Downloading $($dependencies[$Name].Url)"
    Invoke-WebRequest -Uri $dependencies[$Name].Url -OutFile $file -UseBasicParsing
    if ((Get-FileHash $file -Algorithm SHA256).Hash -ne $dependencies[$Name].Sha256) {
        Remove-Item $file -Force
        throw "SHA-256 mismatch: $($dependencies[$Name].Url)"
    }
    $file
}

function Invoke-Step([string]$Name, [scriptblock]$Step) {
    # One failed item must not stop the others; the configure step names what is still missing.
    try { & $Step }
    catch { Write-Warning "${Name}: $($_.Exception.Message)" }
}

try {
    Invoke-Step 'windows_exporter' {
        if (Get-Service -Name windows_exporter -ErrorAction SilentlyContinue) { return }
        $msi = Get-Dependency 'WindowsExporter' 'windows_exporter.msi'
        $process = Start-Process msiexec.exe -Wait -PassThru -ArgumentList @(
            '/i', "`"$msi`"", '/qn', '/norestart',
            'ENABLED_COLLECTORS=cpu,memory,system,logical_disk,net,process,gpu',
            'LISTEN_ADDR=127.0.0.1', 'LISTEN_PORT=9182')
        if ($process.ExitCode -eq 3010) { $script:rebootNeeded = $true }
        elseif ($process.ExitCode -ne 0) { throw "msiexec exited with code $($process.ExitCode)." }
    }

    Invoke-Step 'PawnIO' {
        $key = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO'
        $installed = Get-ItemProperty "HKLM:\$key" -ErrorAction SilentlyContinue
        if ($installed -and [version]$installed.DisplayVersion -ge [version]'2.0.0') { return }
        $setup = Get-Dependency 'PawnIo' 'PawnIO_setup.exe'
        $process = Start-Process $setup -Wait -PassThru -ArgumentList '-install', '-silent'
        if ($process.ExitCode -eq 3010) { $script:rebootNeeded = $true }
        elseif ($process.ExitCode -ne 0) { throw "PawnIO setup exited with code $($process.ExitCode)." }
    }

    Copy-Item $helper $work
    $localHelper = Join-Path $work (Split-Path $helper -Leaf)

    Invoke-Step 'LibreHardwareMonitor' {
        Get-Dependency 'LibreHardwareMonitor' 'LibreHardwareMonitor.zip' | Out-Null
        $process = Start-Process $localHelper -Wait -PassThru -ArgumentList 'install-lhm'
        if ($process.ExitCode -ne 0) { throw "The helper exited with code $($process.ExitCode)." }
    }

    # UI level 4 makes the helper show the items that need attention in a dialog.
    $process = Start-Process $localHelper -Wait -PassThru -ArgumentList 'configure', '--ui-level', '4', '--without-runtime'
    if ($process.ExitCode -eq 0) {
        Write-Host 'Done. Start DeskSteward.exe.' -ForegroundColor Green
    }
    else {
        Write-Warning "Some items could not be set up. See $env:SystemRoot\Logs\DeskSteward and run this script again."
    }
    if ($rebootNeeded) { Write-Warning 'Restart Windows to finish the installation.' }
    $exitCode = $process.ExitCode
}
finally {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
if ($Pause) { Read-Host 'Press Enter to close' | Out-Null }
exit $exitCode
