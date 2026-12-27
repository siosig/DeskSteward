#requires -Version 7
<#
.SYNOPSIS
  Builds the setup bundle: the per-user MSI of DeskSteward plus the steps that install and configure its dependencies.
.PARAMETER AcceptWixEula
  You accept the WiX v7 OSMF EULA (https://docs.firegiant.com/wix/osmf/) for this run only.
.OUTPUTS
  artifacts/installer/DeskSteward-<version>-x64-setup.exe (the file to distribute).
  artifacts/installer/DeskSteward-v<version>-win-x64.zip (for users who do not run the installer).
  The MSI in the same folder and artifacts/dependencies/ are intermediate files.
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
$csproj = Join-Path $root 'DeskSteward/DeskSteward.csproj'

$version = ([xml](Get-Content $csproj)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1

if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }

# Command-line properties override the self-contained single-file defaults in the csproj.
dotnet publish $csproj -c $Configuration -o $publishDir `
    -p:PublishSelfContained=false -p:PublishSingleFile=false `
    -p:PublishReadyToRun=false -r win-x64 --self-contained false `
    "-p:OutputPath=$buildDir\\"
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

# A leftover MSI must never pass for this build's output (seen once: build succeeded, old MSI stayed).
$msi = Join-Path $outDir "DeskSteward-$version-x64.msi"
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

# The helper is self-contained: it has to run even when the .NET runtime could not be installed.
$helperDir = Join-Path $root 'artifacts/publish-dependency-setup'
if (Test-Path $helperDir) { Remove-Item $helperDir -Recurse -Force }
dotnet publish (Join-Path $root 'DeskSteward.DependencySetup/DeskSteward.DependencySetup.csproj') `
    -c $Configuration -o $helperDir -p:Version=$version
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish of the dependency setup helper failed' }

# The bundle embeds hashes of the files it is built from, so only the pinned files may reach WiX.
$dependencyDir = Join-Path $root 'artifacts/dependencies'
New-Item -ItemType Directory -Path $dependencyDir -Force | Out-Null
$dependencies = @{}
$definitions = Get-Content (Join-Path $root 'WindowsSetup/Dependencies.wxi') -Raw
foreach ($define in [regex]::Matches($definitions, '<\?define (\w+)(Url|Sha256) = "([^"]+)" \?>')) {
    $name = $define.Groups[1].Value
    if (-not $dependencies.ContainsKey($name)) { $dependencies[$name] = @{} }
    $dependencies[$name][$define.Groups[2].Value] = $define.Groups[3].Value
}
foreach ($dependency in $dependencies.Values) {
    $file = Join-Path $dependencyDir ($dependency.Url -split '/')[-1]
    if (-not (Test-Path $file) -or (Get-FileHash $file -Algorithm SHA256).Hash -ne $dependency.Sha256) {
        Invoke-WebRequest -Uri $dependency.Url -OutFile $file
        if ((Get-FileHash $file -Algorithm SHA256).Hash -ne $dependency.Sha256) {
            Remove-Item $file -Force
            throw "SHA-256 mismatch: $($dependency.Url)"
        }
    }
}

$setup = Join-Path $outDir "DeskSteward-$version-x64-setup.exe"
if (Test-Path $setup) { Remove-Item $setup -Force }
dotnet build (Join-Path $root 'WindowsSetup/WindowsSetup.wixproj') -c $Configuration --no-incremental `
    -p:ProductVersion=$version "-p:MsiPath=$msi" `
    "-p:HelperPath=$(Join-Path $helperDir 'DeskSteward.DependencySetup.exe')" `
    "-p:DependencyDir=$dependencyDir\" -o $outDir @eulaArgs
if ($LASTEXITCODE -ne 0) { throw 'setup bundle build failed' }

if (-not (Test-Path $setup)) { throw "Setup was not written to $setup" }

# WiX copies the downloadable files next to the bundle, where Burn would use them instead of downloading.
foreach ($dependency in $dependencies.Values) {
    Remove-Item (Join-Path $outDir ($dependency.Url -split '/')[-1]) -Force -ErrorAction SilentlyContinue
}
Get-Item $setup

# The zip is for users who do not run the installer: the self-contained exe, plus the script that
# sets up the dependencies with the same helper and the same pinned versions.
$zipDir = Join-Path $root 'artifacts/publish-zip'
if (Test-Path $zipDir) { Remove-Item $zipDir -Recurse -Force }
dotnet publish $csproj -c $Configuration -o $zipDir "-p:OutputPath=$(Join-Path $root 'artifacts/build-zip')\\"
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish of the single exe failed' }
$zipHelperDir = New-Item -ItemType Directory -Path (Join-Path $zipDir 'dependency-setup') -Force
Copy-Item (Join-Path $root 'tools/Setup-Dependencies.ps1') $zipDir
Copy-Item (Join-Path $helperDir 'DeskSteward.DependencySetup.exe') $zipHelperDir
Copy-Item (Join-Path $root 'WindowsSetup/Dependencies.wxi') $zipHelperDir
$zip = Join-Path $outDir "DeskSteward-v$version-win-x64.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $zipDir '*') -DestinationPath $zip
Get-Item $zip
