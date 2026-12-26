#requires -Version 7
<#
.SYNOPSIS
Kuroko の設定と全デスクトップ表示の適用記録を WindowsMetrics へ 1 回だけ移す。

.DESCRIPTION
移植元の値とファイルは変更も削除もしない。移植先の既存の値とファイルは別名で残す。
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$SourceKey = 'HKCU:\Software\Kuroko\Config',
    [string]$DestinationKey = 'HKCU:\Software\WindowsMetrics\Features',
    [string]$SourceStateDirectory = "$env:LOCALAPPDATA\Kuroko\state",
    [string]$DestinationStateDirectory = "$env:LOCALAPPDATA\WindowsMetrics\state",
    [switch]$SkipProcessCheck
)

$ErrorActionPreference = 'Stop'

$valueName = 'settings'
$recordFileName = 'desktop-pins.json'
$notCompared = 'schemaVersion', 'features', 'isFirstLaunch'

$documentOptions = [System.Text.Json.JsonDocumentOptions]::new()
$documentOptions.AllowTrailingCommas = $true
$documentOptions.CommentHandling = [System.Text.Json.JsonCommentHandling]::Skip

# JsonObject と JsonArray は列挙できるため、関数やブロックの出力にすると展開される。ノードは代入で受け渡す。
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
        'ホットキー'     = [int](${Root}?['hotkeySettings']?['hotkeys']?.Count)
        'カテゴリ'       = [int](${Root}?['hotkeySettings']?['categories']?.Count)
        '優先度'         = [int](${Root}?['processPriorityRules']?.Count)
        '全デスクトップ' = [int](${Root}?['desktopPinRules']?.Count)
        '起動アプリ'     = [int](${Root}?['startupApps']?.Count)
        '適用記録'       = $RecordCount
    }
}

if (-not $SkipProcessCheck) {
    $running = @(Get-Process -Name 'Kuroko', 'WindowsMetrics' -ErrorAction SilentlyContinue)
    if ($running.Count -gt 0) {
        $names = ($running.ProcessName | Sort-Object -Unique) -join '、'
        throw "$names が動作中です。終了してから、このスクリプトを実行し直してください。"
    }
}

$json = $null
if (Test-Path -LiteralPath $SourceKey) {
    $json = (Get-Item -LiteralPath $SourceKey).GetValue($valueName, $null, 'DoNotExpandEnvironmentNames')
}
if ($json -isnot [string]) {
    throw "移植元の設定がありません: $SourceKey の値 $valueName"
}

$source = [System.Text.Json.Nodes.JsonNode]::Parse($json, $null, $documentOptions)
if (${source}?['schemaVersion']?.ToJsonString() -ne '9') {
    throw '移植元の schemaVersion が 9 ではありません。Kuroko 1.5.19 を一度起動して設定を保存し直してから実行してください。'
}

# 書き込み後の照合の基準。移植先の既定値は非表示なので、移植元の既定値 (表示) を明示する。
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

# 壊れた適用記録は、何も書かないうちにここで止める。
$sourceRecordPath = Join-Path $SourceStateDirectory $recordFileName
$sourceRecordCount = Get-RecordCount $sourceRecordPath
$sourceCounts = Get-SettingCounts $source $sourceRecordCount

if ($PSCmdlet.ShouldProcess($DestinationKey, 'Kuroko の設定と適用記録を書き込む')) {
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
    # 文字列内の改行はエスケープされるので、置き換わるのは書式の改行だけ。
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
            throw "照合に失敗しました。$name の件数が一致しません (移植元 $($sourceCounts[$name])、移植先 $($writtenCounts[$name]))。"
        }
    }

    foreach ($key in $notCompared) {
        $null = $written.Remove($key)
    }
    if (-not [System.Text.Json.Nodes.JsonNode]::DeepEquals($expected, $written)) {
        throw '照合に失敗しました。書き込んだ設定が移植元と一致しません。'
    }
}

$sourceCounts.GetEnumerator() |
    ForEach-Object { [pscustomobject]@{ '項目' = $_.Key; '件数' = $_.Value } } |
    Format-Table -AutoSize |
    Out-String

$enabled = @($features.Keys | Where-Object { $features[$_] })
"有効にする機能: $($enabled.Count -gt 0 ? ($enabled -join ', ') : 'なし')"

if (-not $WhatIfPreference) {
    '次の操作: Kuroko の自動起動を解除するかアンインストールしてから、WindowsMetrics を起動してください。'
}
