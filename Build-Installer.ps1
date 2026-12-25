#requires -Version 7
<#
.SYNOPSIS
  Publishes WindowsMetrics framework-dependent and packages it into a per-user MSI.
.PARAMETER AcceptWixEula
  You accept the WiX v7 OSMF EULA (https://docs.firegiant.com/wix/osmf/) for this run only.
.OUTPUTS
  artifacts/installer/WindowsMetrics-<version>-x64.msi
#>
[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [switch]$AcceptWixEula
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$publishDir = Join-Path $root 'artifacts/publish-fdd'
$buildDir = Join-Path $root 'artifacts/build-fdd'
$outDir = Join-Path $root 'artifacts/installer'
$csproj = Join-Path $root 'WindowsMetrics/WindowsMetrics.csproj'

$version = ([xml](Get-Content $csproj)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1

if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }

# Command-line properties override the self-contained single-file defaults in the csproj.
dotnet publish $csproj -c $Configuration -o $publishDir `
    -p:PublishSelfContained=false -p:PublishSingleFile=false `
    -p:PublishReadyToRun=false -r win-x64 --self-contained false `
    "-p:OutputPath=$buildDir\\"
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

# A leftover MSI must never pass for this build's output (seen once: build succeeded, old MSI stayed).
$msi = Join-Path $outDir "WindowsMetrics-$version-x64.msi"
if (Test-Path $msi) { Remove-Item $msi -Force }

# @(...) keeps a one-element result an array; splatting a string would pass it character by character.
$eulaArgs = @(if ($AcceptWixEula) { '-p:AcceptEula=wix7' })
# --no-incremental: WiX's up-to-date check ignores the files harvested from PublishDir,
# so an incremental build would ship the previous binaries.
dotnet build (Join-Path $root 'WindowsInstaller/WindowsInstaller.wixproj') -c $Configuration --no-incremental `
    -p:ProductVersion=$version "-p:PublishDir=$publishDir\" -o $outDir @eulaArgs
if ($LASTEXITCODE -ne 0) {
    throw 'wix build failed. If the log shows WIX7015, read the OSMF EULA (https://docs.firegiant.com/wix/osmf/) and rerun with -AcceptWixEula to accept it.'
}

if (-not (Test-Path $msi)) { throw "MSI was not written to $msi" }
Get-ChildItem $outDir -Filter *.msi
