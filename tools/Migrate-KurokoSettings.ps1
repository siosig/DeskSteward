#requires -Version 7
<#
.SYNOPSIS
Moves the Kuroko settings and the all-desktops apply records to DeskSteward once.

.DESCRIPTION
The source values and files are neither changed nor deleted. Existing destination values and files are kept under other names.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$SourceKey = 'HKCU:\Software\Kuroko\Config',
    [string]$DestinationKey = 'HKCU:\Software\DeskSteward\Features',
    [string]$SourceStateDirectory = "$env:LOCALAPPDATA\Kuroko\state",
    [string]$DestinationStateDirectory = "$env:LOCALAPPDATA\DeskSteward\state",
    [switch]$SkipProcessCheck
)

$ErrorActionPreference = 'Stop'

$messages = if ((Get-UICulture).TwoLetterISOLanguageName -eq 'ja') {
    @{
        Running         = '{0} が動作中です。終了してから、このスクリプトを実行し直してください。'
        ListSeparator   = '、'
        NoSource        = '移植元の設定がありません: {0} の値 {1}'
        SchemaVersion   = '移植元の schemaVersion が 9 ではありません。Kuroko 1.5.19 を一度起動して設定を保存し直してから実行してください。'
        Action          = 'Kuroko の設定と適用記録を書き込む'
        CountMismatch   = '照合に失敗しました。{0} の件数が一致しません (移植元 {1}、移植先 {2})。'
        ContentMismatch = '照合に失敗しました。書き込んだ設定が移植元と一致しません。'
        Item            = '項目'
        Count           = '件数'
        Hotkeys         = 'ホットキー'
        Categories      = 'カテゴリ'
        Priority        = '優先度'
        AllDesktops     = '全デスクトップ'
        StartupApps     = '起動アプリ'
        ApplyRecords    = '適用記録'
        Enabled         = '有効にする機能: {0}'
        None            = 'なし'
        NextStep        = '次の操作: Kuroko の自動起動を解除するかアンインストールしてから、DeskSteward を起動してください。'
    }
}
else {
    @{
        Running         = '{0} is running. Quit it, then run this script again.'
        ListSeparator   = ', '
        NoSource        = 'The source settings do not exist: value {1} of {0}'
        SchemaVersion   = 'The source schemaVersion is not 9. Start Kuroko 1.5.19 once, save the settings again, then run this script.'
        Action          = 'Write the Kuroko settings and apply records'
        CountMismatch   = 'Verification failed. The count of {0} differs (source {1}, destination {2}).'
        ContentMismatch = 'Verification failed. The written settings differ from the source.'
        Item            = 'Item'
        Count           = 'Count'
        Hotkeys         = 'Hotkeys'
        Categories      = 'Categories'
        Priority        = 'Priority rules'
        AllDesktops     = 'All desktops'
        StartupApps     = 'Startup apps'
        ApplyRecords    = 'Apply records'
        Enabled         = 'Features to enable: {0}'
        None            = 'none'
        NextStep        = 'Next: disable Kuroko''s auto-start or uninstall it, then start DeskSteward.'
    }
}

$valueName = 'settings'
$recordFileName = 'desktop-pins.json'
$notCompared = 'schemaVersion', 'features', 'isFirstLaunch'

$documentOptions = [System.Text.Json.JsonDocumentOptions]::new()
$documentOptions.AllowTrailingCommas = $true
$documentOptions.CommentHandling = [System.Text.Json.JsonCommentHandling]::Skip

# JsonObject and JsonArray are enumerable, so they are unrolled when output from a function or block. Pass nodes by assignment.
function Test-JsonTrue($Node) {
    $null -ne $Node -and $Node.ToJsonString() -eq 'true'
}

function Get-RecordCount([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        return 0
    }

    $document = [System.Text.Json.Nodes.JsonNode]::Parse((Get-Content -LiteralPath $Path -Raw))
    return [int](${document}?['pins']?.Count)
}

function Get-SettingCounts($Root, [int]$RecordCount) {
    [ordered]@{
        ($messages.Hotkeys)      = [int](${Root}?['hotkeySettings']?['hotkeys']?.Count)
        ($messages.Categories)   = [int](${Root}?['hotkeySettings']?['categories']?.Count)
        ($messages.Priority)     = [int](${Root}?['processPriorityRules']?.Count)
        ($messages.AllDesktops)  = [int](${Root}?['desktopPinRules']?.Count)
        ($messages.StartupApps)  = [int](${Root}?['startupApps']?.Count)
        ($messages.ApplyRecords) = $RecordCount
    }
}

if (-not $SkipProcessCheck) {
    $running = @(Get-Process -Name 'Kuroko', 'DeskSteward', 'WindowsMetrics' -ErrorAction SilentlyContinue)
    if ($running.Count -gt 0) {
        $names = ($running.ProcessName | Sort-Object -Unique) -join $messages.ListSeparator
        throw ($messages.Running -f $names)
    }
}

$json = $null
if (Test-Path -LiteralPath $SourceKey) {
    $json = (Get-Item -LiteralPath $SourceKey).GetValue($valueName, $null, 'DoNotExpandEnvironmentNames')
}
if ($json -isnot [string]) {
    throw ($messages.NoSource -f $SourceKey, $valueName)
}

$source = [System.Text.Json.Nodes.JsonNode]::Parse($json, $null, $documentOptions)
if (${source}?['schemaVersion']?.ToJsonString() -ne '9') {
    throw $messages.SchemaVersion
}

# Baseline for verification after writing. The destination default is hidden, so the source default (shown) is made explicit.
$expected = $source.DeepClone()
foreach ($key in $notCompared) {
    $null = $expected.Remove($key)
}
if ($null -eq $expected['mouseCursorIndicator']) {
    $expected['mouseCursorIndicator'] = [System.Text.Json.Nodes.JsonNode]::Parse('{}')
}
if ($null -eq $expected['mouseCursorIndicator']['isVisible']) {
    $expected['mouseCursorIndicator']['isVisible'] = [System.Text.Json.Nodes.JsonNode]::Parse('true')
}

$features = [ordered]@{ processPriority = $false; desktopPins = $false; startupApps = $false; hotkeys = $false }
$featureLists = @{ processPriority = 'processPriorityRules'; desktopPins = 'desktopPinRules'; startupApps = 'startupApps' }
foreach ($feature in $featureLists.Keys) {
    foreach ($item in $source[$featureLists[$feature]]) {
        if (Test-JsonTrue (${item}?['isEnabled'])) {
            $features[$feature] = $true
        }
    }
}
foreach ($item in ${source}?['hotkeySettings']?['hotkeys']) {
    if ($null -ne $item -and -not (Test-JsonTrue ($item['disable']))) {
        $features.hotkeys = $true
    }
}

$result = [System.Text.Json.Nodes.JsonObject]::new()
$result['schemaVersion'] = [System.Text.Json.Nodes.JsonNode]::Parse('1')
$result['features'] = [System.Text.Json.Nodes.JsonNode]::Parse(($features | ConvertTo-Json -Compress))
foreach ($property in $expected.DeepClone().GetEnumerator()) {
    $copy = $null
    if ($null -ne $property.Value) {
        $copy = $property.Value.DeepClone()
    }
    $result[$property.Key] = $copy
}

# Broken apply records stop here, before anything is written.
$sourceRecordPath = Join-Path $SourceStateDirectory $recordFileName
$sourceRecordCount = Get-RecordCount $sourceRecordPath
$sourceCounts = Get-SettingCounts $source $sourceRecordCount

if ($PSCmdlet.ShouldProcess($DestinationKey, $messages.Action)) {
    $timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'

    if (-not (Test-Path -LiteralPath $DestinationKey)) {
        $null = New-Item -Path $DestinationKey -Force
    }
    $destination = Get-Item -LiteralPath $DestinationKey
    $previous = $destination.GetValue($valueName, $null, 'DoNotExpandEnvironmentNames')
    if ($null -ne $previous) {
        $null = New-ItemProperty -LiteralPath $DestinationKey -Name "$valueName.before-migration-$timestamp" `
            -Value $previous -PropertyType $destination.GetValueKind($valueName)
    }

    $serializerOptions = [System.Text.Json.JsonSerializerOptions]::new()
    $serializerOptions.WriteIndented = $true
    $serializerOptions.Encoder = [System.Text.Encodings.Web.JavaScriptEncoder]::UnsafeRelaxedJsonEscaping
    # Newlines inside strings are escaped, so only formatting newlines are replaced.
    $text = $result.ToJsonString($serializerOptions).Replace("`r`n", "`n") + "`n"
    $null = New-ItemProperty -LiteralPath $DestinationKey -Name $valueName -Value $text -PropertyType String -Force

    $destinationRecordPath = Join-Path $DestinationStateDirectory $recordFileName
    if (Test-Path -LiteralPath $sourceRecordPath -PathType Leaf) {
        $null = New-Item -ItemType Directory -Path $DestinationStateDirectory -Force
        if (Test-Path -LiteralPath $destinationRecordPath) {
            Rename-Item -LiteralPath $destinationRecordPath -NewName "$recordFileName.before-migration-$timestamp"
        }
        Copy-Item -LiteralPath $sourceRecordPath -Destination $destinationRecordPath
    }

    $written = [System.Text.Json.Nodes.JsonNode]::Parse(
        (Get-Item -LiteralPath $DestinationKey).GetValue($valueName, $null, 'DoNotExpandEnvironmentNames'))
    $writtenRecordCount = 0
    if (Test-Path -LiteralPath $sourceRecordPath -PathType Leaf) {
        $writtenRecordCount = Get-RecordCount $destinationRecordPath
    }
    $writtenCounts = Get-SettingCounts $written $writtenRecordCount
    foreach ($name in $sourceCounts.Keys) {
        if ($sourceCounts[$name] -ne $writtenCounts[$name]) {
            throw ($messages.CountMismatch -f $name, $sourceCounts[$name], $writtenCounts[$name])
        }
    }

    foreach ($key in $notCompared) {
        $null = $written.Remove($key)
    }
    if (-not [System.Text.Json.Nodes.JsonNode]::DeepEquals($expected, $written)) {
        throw $messages.ContentMismatch
    }
}

$sourceCounts.GetEnumerator() |
    ForEach-Object { [pscustomobject]@{ ($messages['Item']) = $_.Key; ($messages['Count']) = $_.Value } } |
    Format-Table -AutoSize |
    Out-String

$enabled = @($features.Keys | Where-Object { $features[$_] })
$messages.Enabled -f ($enabled.Count -gt 0 ? ($enabled -join ', ') : $messages.None)

if (-not $WhatIfPreference) {
    $messages.NextStep
}
