# DeskSteward

Windows 11 向けの軽量なデスクトップ補助ツール（WPF / .NET 11）。CPU・メモリ・GPU・ディスク・ネットワーク・温度センサーを表示するシステムモニターに加え、ホットキー・起動アプリ・プロセス優先度ルール・IME の印などの[統合機能](#統合機能)でデスクトップ操作を補助する。

> English version: [README.md](README.md)

## できること

画面は Windows の表示言語が日本語の PC で撮影した。天気の下の地域名は塗りつぶしている。

<table>
<tr>
<th>PC の状態をひと目で確認する</th>
<th>デスクトップ操作を補助する</th>
</tr>
<tr>
<td valign="top" width="320">
<img src="docs/images/main-window.png" width="300" alt="DeskSteward のメインウィンドウ。天気、アナログ時計付きカレンダー、メモリ、CPU、GPU、マザーボード温度、ディスク、通信量を表示">
</td>
<td valign="top">
<p><b>グローバルホットキー</b>: 仮想デスクトップやモニター間のウィンドウ移動、メディア操作、電源モードの切り替えなどを割り当てる。</p>
<img src="docs/images/settings-hotkeys.png" width="420" alt="設定画面のホットキータブ。キーの組み合わせと動作の一覧">
<p><b>プロセス優先度ルール</b>: 裏で動くアプリの優先度を下げ、E コアに固定する。</p>
<img src="docs/images/settings-priority-rules.png" width="420" alt="設定画面の優先度ルールタブ。プロセス名、優先度、E コア制限の一覧">
</td>
</tr>
</table>

- **システムモニター**: メモリとページファイル、CPU、GPU、ディスク I/O、ネットワークを推移グラフ付きで表示し、メモリ・CPU・GPU の使用量が多いプロセス Top5 も並べる。
- **温度とファン**: CPU、GPU、マザーボード、メモリ、ドライブ。
- **日時と天気**: アナログ時計付きカレンダーと、地域の現在の天気（天気は初期状態で無効）。
- **デスクトップ補助**: IME の印、ウィンドウ位置を復元する起動アプリ、全仮想デスクトップ表示、ホットキー、優先度ルール。詳細は[統合機能](#統合機能)を参照。

## 目次

1. [できること](#できること)
2. [概要](#概要)
3. [動作要件](#動作要件)
4. [DeskSteward の導入](#desksteward-の導入)
5. [zip 版の依存ソフトの導入](#zip-版の依存ソフトの導入)
6. [動作確認](#動作確認)
7. [統合機能](#統合機能)
8. [設定](#設定)
9. [セキュリティ上の注意](#セキュリティ上の注意)
10. [トラブルシューティング](#トラブルシューティング)
11. [ライセンス](#ライセンス)

## 概要

DeskSteward が依存するのは、ローカルで動く 2 つのソフトウェアだけ。初期状態で無効の[天気の表示](#統合機能)を有効にしない限り、ループバックアドレス以外のネットワークには通信しない（[セキュリティ上の注意](#セキュリティ上の注意)を参照）。

画面の文言（メインウィンドウ、トレイメニュー、設定画面、ダイアログ、通知）は、Windows の表示言語が日本語なら日本語、それ以外は英語になる。固有名詞・単位・技術名は翻訳しない。ログとインストーラのメッセージは英語。

| ソフトウェア | 接続先 | 取得するもの | 既定周期 |
| --- | --- | --- | --- |
| [windows_exporter](https://github.com/prometheus-community/windows_exporter) | `http://127.0.0.1:9182/metrics` | CPU 使用率・C ステート、メモリ、GPU 使用率、ディスク I/O、ネットワーク、プロセス Top5、ACPI 熱ゾーン（下記のフォールバック用途のみ） | 1 秒 |
| **[LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor)**（必須） | `http://127.0.0.1:8085/metrics` | CPU パッケージ/コア・GPU・マザーボード・DIMM・ストレージの各温度 | 5 秒 |

**LibreHardwareMonitor がなければ、CPU・GPU・マザーボード・メモリー・ストレージのいずれの温度も表示できない。** また LibreHardwareMonitor 自体はハードウェアセンサーを読むために**管理者権限での実行が必須**。LibreHardwareMonitor がないと、CPU カードはマシンの ACPI 熱ゾーン（実際の CPU 温度ではなく、機種によっては値が変化しない粗い代替値）にフォールバックする。

```mermaid
flowchart LR
    WM[DeskSteward] -->|HTTP GET 1秒ごと<br/>ポート9182| WE[windows_exporter]
    WM -->|HTTP GET 5秒ごと<br/>ポート8085| LHM[LibreHardwareMonitor]
```

DeskSteward 自身は待ち受けポートを一切開かない。発信先は 2 つのローカルサービスだけで、天気の表示を有効にした場合に限り、[セキュリティ上の注意](#セキュリティ上の注意)に挙げるサービスにも HTTPS で接続する。

## 動作要件

| 項目 | 要件 |
| --- | --- |
| OS | Windows 10（21H2 以降）または Windows 11、あるいは Windows Server 2016 以降（windows_exporter 側に Server 2012 R2 以前との既知の互換性問題あり） |
| .NET | セットアップは、.NET 11 Desktop Runtime x64 が無ければ導入する。Releases の zip は自己完結型（.NET 11 ランタイム同梱）で追加インストール不要。ソースからビルドする場合は [.NET 11 SDK](https://dotnet.microsoft.com/download)（11.0.101 以降の 11.0.x。`global.json` で指定）が必要。x86-64-v2 以上の CPU が必要（Windows 11 の要件を満たす PC なら該当） |
| 権限 | DeskSteward 本体は標準ユーザーで動作する。**LibreHardwareMonitor は管理者権限が必須。** windows_exporter は SYSTEM 権限の Windows サービスとして動作する |

## DeskSteward の導入

### 方法 A: セットアップを実行（推奨）

`DeskSteward-<version>-x64-setup.exe` は、DeskSteward と依存ソフトをまとめて導入します。必要なものは、Windows 11（x64）、インターネット接続、管理者の承認です。

1. DeskSteward が起動中なら、トレイから終了します。
2. [Releases](../../releases) ページから `DeskSteward-<version>-x64-setup.exe` をダウンロードして実行します。setup.exe が添付されていないリリースは、方法 B で導入してください。
3. セットアップはコード署名されていないため、Windows SmartScreen が「認識されないアプリ」と警告することがあります。**詳細情報** → **実行** を選びます。
4. 導入・変更する内容を読んでチェックを入れ、インストールを開始して、管理者の確認を承認します。

完了できない項目があると、セットアップは項目名と対処を示し、DeskSteward 本体を導入しません。対処してから、もう一度実行してください。完了した項目はそのまま残ります。ログは `%SystemRoot%\Logs\DeskSteward` にあります。失敗画面の **Log file** リンクでは、インストーラ全体のログを開けます。

### セットアップが導入・変更するもの

セットアップは、不足しているものだけを公式の配布元から取得し、照合してから実行します。要件を満たす導入済みのものは、入れ直しません。

| 項目 | 無い場合に導入する版 | 導入済みのものを使う条件 |
| --- | --- | --- |
| .NET 11 Desktop Runtime x64 | 11.0.1 | バージョン 11 である |
| windows_exporter | 0.32.2 | Windows サービスになっていて、0.31.0 以降である。古い版は更新を求めます |
| PawnIO（LibreHardwareMonitor がセンサーを読むためのカーネルドライバー。プロプライエタリで無償） | 2.2.0 | 2.0 以降である |
| LibreHardwareMonitor | 0.9.6（`%ProgramFiles%\LibreHardwareMonitor`） | 0.9.5 以降で、`%ProgramFiles%` 配下にあるか、管理者権限のログオン時タスクがすでに起動している |

設定は次のように変更します。

- windows_exporter: サービスを自動起動にし、DeskSteward が必要とするコレクタを有効にして、この PC 内からの接続に限ります。他の機器からは接続できなくなります。
- LibreHardwareMonitor: Web サーバーをポート 8085・認証なしで有効にし、管理者権限で起動するログオン時タスクを登録して、受信を遮断するファイアウォール規則 `Block LibreHardwareMonitor Web Server` を作ります。設定の変更中は再起動します。サインイン中の利用者と別のアカウントで管理者の確認を承認した場合、タスクは SYSTEM で動き、使うのは `%ProgramFiles%` 配下のものだけです。SYSTEM で動くタスクや権限が上がるタスクは、既存のものを書き換えず、新しく作り直します。
- DeskSteward: 現在の利用者だけに、`%LOCALAPPDATA%\Programs\DeskSteward` へ導入します。スタートメニューにショートカットを作り、スタートアップアプリに登録します（不要なら「設定」→「アプリ」→「スタートアップ」でオフにします）。

Windows Defender ファイアウォールが無効の場合は、規則で遮断できないため、警告を示して完了します。

### 依存ソフトの手動削除

DeskSteward をアンインストール（「設定」→「アプリ」→「インストールされているアプリ」）しても、依存ソフトとその設定は残ります。削除する場合は、管理者権限の PowerShell で次を実行します。ほかで使っているものは飛ばしてください。

1. **windows_exporter** とそのサービス。セットアップで導入したものは「インストールされているアプリ」に表示されないため、次の方法で削除します。

   ```powershell
   $entry = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' | Where-Object DisplayName -eq 'windows_exporter'
   msiexec /x $entry.PSChildName
   ```

   winget で導入した場合は `winget uninstall --id Prometheus.WindowsExporter` を実行します。手動で登録したサービスは、`Stop-Service windows_exporter` と `Remove-Service windows_exporter` で削除します。

2. **LibreHardwareMonitor** のログオン時タスク、フォルダー、ファイアウォール規則。別の場所に導入したもの（winget など）は、その場所から削除してください。

   ```powershell
   Get-ScheduledTask -TaskName "LibreHardwareMonitor*" | Unregister-ScheduledTask -Confirm:$false
   Stop-Process -Name LibreHardwareMonitor -ErrorAction SilentlyContinue
   Remove-Item "$env:ProgramFiles\LibreHardwareMonitor" -Recurse -Force
   Remove-NetFirewallRule -DisplayName "Block LibreHardwareMonitor Web Server"
   ```

3. **PawnIO**: 「インストールされているアプリ」で `PawnIO` をアンインストールします。
4. **.NET 11 Desktop Runtime**: ほかのアプリが使っていなければ、同じ画面でアンインストールします。

### 方法 A2: setup.exe を作る

`Build-Installer.ps1` は、**framework-dependent** ビルドを MSI（`WindowsInstaller/`）にまとめ、セットアップのバンドル（`WindowsSetup/`）に入れます。どちらも [WiX v7](https://wixtoolset.org/) のプロジェクトです。.NET 11 SDK と PowerShell 7 が必要です。ビルド時には、照合のために依存ソフトのインストーラをダウンロードします。setup.exe には同梱せず、実行時にダウンロードします。

**WiX の使用許諾（インストーラをビルドする場合のみ）。** WiX v7 は、[Open Source Maintenance Fee（OSMF）の EULA](https://docs.firegiant.com/wix/osmf/) に同意しないとビルドできません。同意の方法は次の 2 つです。

- `pwsh ./Build-Installer.ps1 -AcceptWixEula`: その実行だけに効きます。
- `wix eula accept wix7`: 利用者・PC ごとに 1 回です（`wix` のコマンドラインツールが必要）。

WiX のバイナリ版を収益活動に使い、年間総収入が US$10,000 以上の利用者には、メンテナンス料がかかります。料金の対象外でも同意は必要です。アプリの利用や方法 A・B・C には関係しません。

```powershell
pwsh ./Build-Installer.ps1 -AcceptWixEula   # -> artifacts/installer/DeskSteward-<version>-x64-setup.exe
```

同じフォルダーにできる MSI は中間生成物です。

### 方法 B: zip 版をダウンロード

1. [Releases](../../releases) ページから `DeskSteward-vX.Y.Z-win-x64.zip` をダウンロードします。
2. 任意の場所に展開して `DeskSteward.exe` を実行します。自己完結型なので、.NET ランタイムの追加インストールは不要です。zip には `Setup-Dependencies.ps1` と `dependency-setup` フォルダーも入っています。使うのは依存ソフトを用意するときだけです。
3. 実行ファイルはコード署名されていないため、初回実行時に Windows SmartScreen が「認識されないアプリ」と警告することがあります。**詳細情報** → **実行** を選びます。署名証明書を持たないオープンソースの未署名バイナリでは想定内の挙動です。
4. [zip 版の依存ソフトの導入](#zip-版の依存ソフトの導入)に従って、依存ソフトを用意します。

### 方法 C: ソースからビルド

```powershell
git clone git@github.com:siosig/DeskSteward.git
cd DeskSteward
dotnet build DeskSteward.slnx -c Release
# Releases のダウンロードと同じ、自己完結の単一 DeskSteward.exe を作る場合:
dotnet publish DeskSteward/DeskSteward.csproj -c Release -o publish/win-x64
```

`dotnet publish` を実行すると `publish/win-x64` に `DeskSteward.exe` の 1 ファイルだけが出力される（アイコンは exe に埋め込み、`.pdb` は出力しない）。`-r`・`--self-contained` の指定も不要（プロジェクト側で win-x64・自己完結が publish 時の既定になっている）。

## zip 版の依存ソフトの導入

方法 A のセットアップを使う場合、この節の作業は不要です。zip 版や自分でビルドした版を使う場合にだけ実施してください。

### 推奨: `Setup-Dependencies.ps1`

zip を展開したフォルダーで実行します。

```powershell
powershell -ExecutionPolicy Bypass -File .\Setup-Dependencies.ps1
```

実行の確認と管理者権限の確認の後、依存ソフトについてセットアップと同じことを行います。不足分（windows_exporter、PawnIO、LibreHardwareMonitor）を公式サイトからダウンロードして SHA-256 を照合し、設定したうえで、対応が必要な項目を表示します。zip の exe には不要なので、.NET ランタイムは導入しません。何度実行しても安全です。`-Yes` を付けると実行の確認を省きます。リポジトリから使う場合は、先に `pwsh ./Build-Installer.ps1` を実行してから `tools/Setup-Dependencies.ps1` を実行してください。

### 代替: `winget configure`

この方法は、同じ検査を通りません。LibreHardwareMonitor を利用者のフォルダーに置き、そこから管理者権限で起動するため、利用者の権限で動くプログラムが実行ファイルを差し替えて管理者権限を得られます。上のスクリプトを使ってください。

リポジトリには [WinGet 構成ファイル](https://learn.microsoft.com/ja-jp/windows/package-manager/configuration/) が同梱されており、2 つの依存ソフトの導入と DeskSteward が必要とする設定を 1 回（UAC プロンプト 1 回）で適用できます。

```powershell
winget configure validate -f .config/configuration.winget
winget configure test     -f .config/configuration.winget
winget configure          -f .config/configuration.winget --accept-configuration-agreements
```

これにより、windows_exporter が Windows サービスとして導入され（コレクタ: `cpu,memory,system,logical_disk,net,process,gpu`、`127.0.0.1:9182` のみで待ち受け、ファイアウォール例外なし）、LibreHardwareMonitor が winget で導入され、リモート Web サーバーがポート 8085 で有効化され、管理者権限でログオン時に起動するタスクが登録され、ポート 8085 へのインバウンド接続がブロックされます（LibreHardwareMonitor はループバック限定にできないため、ファイアウォールで代替します）。初回実行時は必要な DSC モジュール（`Microsoft.WinGet.DSC`、`PSDscResources`）が PowerShell Gallery から自動取得されます。

`winget configure` の再実行は安全です（すでに望む状態の項目には手を加えません）。

**windows_exporter の更新について**: `winget upgrade` はサービス稼働中の実行ファイルを差し替えられません。`Stop-Service windows_exporter` でサービスを停止してから更新し、`Start-Service windows_exporter` で再開してください。

### 手動での導入

`winget configure` が使えない環境では、同じ結果に手動で到達できます。

1. **windows_exporter**: `winget install --id Prometheus.WindowsExporter --exact --scope machine`（または [Releases](https://github.com/prometheus-community/windows_exporter/releases) から MSI を入手）。`%ProgramData%\windows_exporter\config.yaml` を作成します。

   ```yaml
   collectors:
     enabled: cpu,memory,system,logical_disk,net,process,gpu
   web:
     listen-address: 127.0.0.1:9182
   log:
     level: warn
   ```

   続けてサービスとして登録・起動します（管理者権限の PowerShell）。

   ```powershell
   $exe = "$env:ProgramFiles\WinGet\Links\windows_exporter.exe"
   New-Service -Name windows_exporter -BinaryPathName "`"$exe`" --config.file=`"$env:ProgramData\windows_exporter\config.yaml`"" -DisplayName "windows_exporter" -StartupType Automatic
   Start-Service windows_exporter
   ```

2. **LibreHardwareMonitor**: `winget install --id LibreHardwareMonitor.LibreHardwareMonitor --exact`。**管理者権限で**起動し、`Options` → `Remote Web Server` の `Port` を `8085` にして `Run` にチェックを入れます。

3. **ログオン時に管理者権限で自動起動**（管理者権限の PowerShell）。

   ```powershell
   $Action    = New-ScheduledTaskAction -Execute "C:\path\to\LibreHardwareMonitor.exe"
   $Trigger   = New-ScheduledTaskTrigger -AtLogOn
   $Principal = New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType Interactive -RunLevel Highest
   # 既定値のままだと 72 時間で停止し、バッテリー駆動では起動しない
   $Settings  = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
   Register-ScheduledTask -TaskName "LibreHardwareMonitor" -Action $Action -Trigger $Trigger -Principal $Principal -Settings $Settings
   ```

4. **LibreHardwareMonitor の Web サーバーをネットワークから遮断**（管理者権限の PowerShell。バインドアドレスをループバック限定にできないため）。

   ```powershell
   New-NetFirewallRule -DisplayName "Block LibreHardwareMonitor Web Server" -Direction Inbound -Action Block -Protocol TCP -LocalPort 8085
   ```

## 動作確認

DeskSteward を起動する前に、両エンドポイントが期待どおり応答するか確かめる。

**windows_exporter — 既定無効のコレクタが効いているか**

```powershell
$lines = (Invoke-WebRequest -Uri "http://127.0.0.1:9182/metrics" -UseBasicParsing).Content -split "`n"
$lines | Select-String "^windows_process_working_set_bytes"          # プロセス一覧
$lines | Select-String "^windows_gpu_engine_time_seconds_total"            # GPU 使用率
```

2 つとも 1 行以上返れば `process` / `gpu` が有効。空なら `ENABLED_COLLECTORS`（または `config.yaml` の `collectors.enabled`）の指定漏れ。

**LibreHardwareMonitor — 各温度センサーが取れるか**

```powershell
$lhm = (Invoke-WebRequest -Uri "http://127.0.0.1:8085/metrics" -UseBasicParsing).Content -split "`n"
$lhm | Select-String "^lhm_cpu_temperature_celsius"                    # CPU（パッケージ/コア別）
$lhm | Select-String "^lhm_gpu\w+_temperature_celsius"                 # GPU
$lhm | Select-String "^lhm_motherboard_temperature_celsius"            # マザーボード（マザー行）
$lhm | Select-String "^lhm_memory_temperature_celsius"                 # DIMM（m: メモリ 行）
```

いずれも 1 行以上返るはず。何も返らないコマンドがある場合、該当カードの温度（および CPU・GPU・マザーの最小・最大・平均の行）は「--」になる。多くは LibreHardwareMonitor が管理者権限で起動していないため（ハードウェアセンサーを読むには昇格が必須）だが、そのセンサー自体をハードウェアが公開していない場合もある（一部のマザーボードは「マザー」行の全項目を報告しない、等。[トラブルシューティング](#トラブルシューティング)を参照）。

## 統合機能

以前は別アプリ Kuroko で提供していた次の機能を、DeskSteward に統合しています。1 つのプロセスと 1 つのトレイアイコンで動き、管理者権限は不要です。**自動で動く機能は、初期状態ですべて無効です。** 使う機能を設定画面で有効にしてください。

| 機能 | 内容 |
| --- | --- |
| IME インジケーター | 日本語 IME が ON の間、マウスカーソルの近くに印を表示します。色は電源モードに応じて変わります（最適な電力効率: 青、バランス: 赤、最適なパフォーマンス: 黄） |
| 背景画像 | 日本語 IME が ON の間、画面の隅に画像を表示します。Ctrl を押しながらドラッグすると移動でき、位置は保存されます |
| 電源モードの切り替え | トレイメニュー、ホットキー、`/powertoggle` で切り替えます（常に使えます） |
| プロセス優先度ルール | 指定したプロセスの優先度を自動で設定します。E コアを持つ CPU では E コアに限定することもできます（最大 30 件） |
| 全デスクトップ表示 | 指定したアプリを、仮想デスクトップの「すべてのデスクトップに表示する」設定にします（最大 30 件） |
| 起動アプリ | DeskSteward の起動時に登録したプログラムを起動し、保存した位置・サイズ・仮想デスクトップ・表示状態を復元します（最大 30 件） |
| グローバルホットキー | キーの組み合わせに、アプリ・URL・フォルダの起動、または内部コマンド（音量、電源、ウィンドウ操作、仮想デスクトップ、テキスト貼り付けなど）を割り当てます。内部コマンドは 1 つのキーに最大 50 件を順に実行できます |
| 現在の天気 | カレンダーの上に、Windows の位置情報または指定した地域の現在の天気と気温（℃）を表示します |

### 設定画面

メインウィンドウの ⚙、またはトレイの `設定` で開きます。タブは 7 つです。

| タブ | 設定する内容 |
| --- | --- |
| フォント | 表示フォントとサイズ（選ぶとすぐに保存されます） |
| 全般 | IME インジケーター、背景画像、ログレベル |
| 天気 | 天気の表示の有効化、地域（名前で検索して指定するか、Windows の位置情報を使う） |
| 優先度ルール | 機能の有効化、ルール、監視の間隔 |
| 全デスクトップ表示 | 機能の有効化、ルール、状態の確認 |
| 起動アプリ | 機能の有効化、プログラム、引数、ウィンドウの配置（次の起動から反映されます） |
| ホットキー | 機能の有効化、キーと動作の割り当て |

フォント以外の変更は、「OK」または「適用」で反映されます。

### トレイメニュー

トレイアイコンを右クリックすると、インジケーターの表示切り替え、背景画像の表示切り替え、電源モードの選択、ホットキーの実行（ホットキー機能が有効で、トレイ表示を指定した項目がある場合）、`設定`、`終了` を選べます。アイコンをクリックすると設定画面を開きます。ダブルクリックすると、メインウィンドウも表示します。メインウィンドウを閉じても、統合機能は動き続けます。

### `/powertoggle`

```powershell
DeskSteward.exe /powertoggle
```

電源モードがバランスなら「最適な電力効率」に、それ以外ならバランスに切り替えます。DeskSteward が起動中なら常駐側が切り替えて通知し、起動していなければ切り替えだけを行って終了します。

### 保存先

統合機能の設定は、レジストリ `HKEY_CURRENT_USER\Software\DeskSteward\Features` の値 `settings` に JSON で保存されます。全デスクトップ表示の適用記録などの状態は `%LOCALAPPDATA%\DeskSteward\state` に保存されます。

### WindowsMetrics からの乗り換え

DeskSteward は、3.0.0 より前の版では WindowsMetrics という名前でした。

1. セットアップを実行する前、または新しい単体の `DeskSteward.exe` を起動する前に、WindowsMetrics をトレイから終了します。
2. セットアップを実行すると、MSI で導入した旧版が置き換わります。単体の exe 版を使っている場合は、旧 `WindowsMetrics.exe` を削除して新しい exe を使います。
3. DeskSteward を起動します。初回起動で、設定と状態ファイルが引き継がれます。旧キー `HKCU\Software\WindowsMetrics` と旧ログは残ります。

次の点にも注意してください。

- WindowsMetrics に戻すと、引き継ぎ時点の設定で動きます。
- 旧 `WindowsMetrics.exe` を指す自作のショートカット、ホットキー項目、タスク（`/powertoggle` を含む）は書き直してください。旧 exe の `/powertoggle` は DeskSteward に届きません。
- 初回の引き継ぎに失敗した場合は、次の起動で再試行します。その間に DeskSteward が保存した値は、旧版の値で上書きしません。
- Windows の設定で旧版の自動起動を無効にしていた場合は、DeskSteward の項目を改めて無効にしてください。

### Kuroko からの移行

Kuroko と DeskSteward の統合機能は同時に動きません。Kuroko が起動している間、統合機能は停止し、通知と設定画面の警告で知らせます（メトリクスの表示は続きます）。

1. Kuroko と DeskSteward の両方を終了します。Kuroko の設定が古い場合は、先に Kuroko 1.5.19 を一度起動して設定を保存し直してください。
2. リポジトリのルートで、移行スクリプトを実行します（PowerShell 7 が必要です）。`-WhatIf` を付けると、何も書き込まずに件数を確認できます。

   ```powershell
   pwsh ./tools/Migrate-KurokoSettings.ps1 -WhatIf
   pwsh ./tools/Migrate-KurokoSettings.ps1
   ```

3. Kuroko の自動起動を解除するか、Kuroko をアンインストールしてから、DeskSteward を起動します。

スクリプトは、Kuroko の設定を変更も削除もしません。Kuroko で使っていた機能は、有効にした状態で移行します。移行先に設定がある場合は、控えを残してから上書きします。

### 非公開の仕組みを使う機能の注意

全デスクトップ表示や仮想デスクトップ間の移動は、Windows が公開していない仕組みを使います。Windows の更新で動かなくなる可能性があります。その場合は該当する機能だけが停止して理由を表示し、登録内容は保持します。

- 全デスクトップ表示は、Microsoft Store 系（UWP）のアプリを対象外とします。
- 全デスクトップ表示のルールは、削除または無効にして適用すると解除されます。アプリの終了やアンインストールでは解除されません。
- 優先度の変更やウィンドウ操作の対象が管理者権限を必要とする場合は、昇格せずに失敗を表示します。

## 設定

設定はレジストリ `HKEY_CURRENT_USER\Software\DeskSteward` に保存される。値が無ければ既定値で動く。

| 値名 | 型 | 既定 | 内容 |
| --- | --- | --- | --- |
| `WindowsExporterIntervalMs` | DWORD | `1000` | windows_exporter のポーリング間隔（ミリ秒、250〜60000 にクランプ） |
| `LhmIntervalMs` | DWORD | `5000` | LibreHardwareMonitor のポーリング間隔（同範囲） |
| `WindowsExporterUrl` | String | `http://127.0.0.1:9182/metrics` | windows_exporter の接続先 |
| `LhmUrl` | String | `http://127.0.0.1:8085/metrics` | LibreHardwareMonitor の接続先 |
| `FontFamilyName` | String | `Cascadia Mono` | 表示フォント |
| `FontSize` | String | `11` | フォントサイズ（8〜24 にクランプ） |
| `IsCalendarExpanded` | DWORD | `0` | カレンダーセクションの初期展開状態 |
| `IsWeatherEnabled` | DWORD | `0` | 天気の表示の有効化（`1` で有効） |
| `WeatherRegionName` | String | （なし） | 指定した地域の名前。地域の値が無ければ Windows の位置情報を使う |
| `WeatherRegionDetail` | String | （なし） | 指定した地域の上位の行政区画と国 |
| `WeatherRegionLatitude` | String | （なし） | 指定した地域の緯度 |
| `WeatherRegionLongitude` | String | （なし） | 指定した地域の経度 |

値を変更したら DeskSteward を再起動して反映する。例: windows_exporter の周期を 1 秒から 2 秒に変え、比較的重い `process` コレクタを問い合わせから除外する。

```powershell
Set-ItemProperty -Path 'HKCU:\Software\DeskSteward' -Name 'WindowsExporterIntervalMs' -Value 2000 -Type DWord
Set-ItemProperty -Path 'HKCU:\Software\DeskSteward' -Name 'WindowsExporterUrl' `
  -Value 'http://127.0.0.1:9182/metrics?collect[]=cpu&collect[]=memory&collect[]=system&collect[]=logical_disk&collect[]=net&collect[]=gpu' -Type String
```

（クエリ文字列から `process` を外すと、プロセス Top5 の表示は空になる。このデータは `process` コレクタからしか取れないため。）

## セキュリティ上の注意

どちらのエンドポイントにも認証がない。`process` コレクタを有効にすると、稼働中の全プロセス名と PID がポートに到達できる相手なら誰でも読める状態になる。

- windows_exporter は必ず `127.0.0.1` に限定する。ファイアウォール例外を作らないこと。
- LibreHardwareMonitor の Web サーバーは `127.0.0.1` に限定できません。ファイアウォール規則 `Block LibreHardwareMonitor Web Server` がネットワークからの接続を防ぐため、削除しないでください。Windows Defender ファイアウォールが無効の間は、他の機器からポート 8085 に接続できるおそれがあります。有効にするか、使用中のファイアウォールソフトで TCP ポート 8085 の受信を遮断してください。
- 別マシンから値を見たい場合は、ポートを直接公開せず SSH でトンネルすること。

天気の表示は初期状態で無効である。無効な間は、位置の取得も気象サービスへの通信も行わない。有効にすると、次の内容を HTTPS で送る。

| 送信先 | 送る内容 |
| --- | --- |
| [Open-Meteo](https://open-meteo.com/) | 天気の取得のために、小数 2 桁（約 1 km）に丸めた位置。地域の検索では検索した地域名。検索は、チェックを入れれば保存前でも実行できる |
| [BigDataCloud](https://www.bigdatacloud.com/) | 地域名を調べるために、丸めた位置。送るのは Windows が返した現在地だけで、指定した地域の座標は送らない |

- Open-Meteo の無料 API は**非商用の利用**に限られる（[利用規約](https://open-meteo.com/en/terms)）。規約はリクエスト数の上限も定め、座標を含みうるアクセスログを 90 日間保持するとしている。DeskSteward を商用で使う場合は、天気の表示を無効のままにするか、先に規約を確認すること。
- BigDataCloud の無料の逆ジオコーディングは、リクエストを送る端末自身の現在地を変換する用途に限られる（[フェアユースポリシー](https://www.bigdatacloud.com/support/fair-use-policy-for-free-client-side-reverse-geocoding-api)）。取得に失敗した場合は、地域名の代わりに座標を表示する。
- 気象データは [Open-Meteo.com](https://open-meteo.com/)（[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)）、地域の検索データは [GeoNames](https://www.geonames.org/) による。

## トラブルシューティング

| 症状 | 原因 | 対処 |
| --- | --- | --- |
| 何も表示されない | windows_exporter サービスが停止している | `Get-Service windows_exporter` で状態確認し、`Start-Service windows_exporter` で起動、スタートアップの種類を「自動」にする |
| 何も表示されない（サービスは稼働中） | ポート 9182 を他プロセスが使用中 | `netstat -ano \| Select-String ":9182"` で PID を特定。競合するならサービス側のポートを変更し `WindowsExporterUrl` も合わせる |
| CPU 温度が低い値で固定される | LibreHardwareMonitor が動いていない（または管理者権限で動いていない）ため、ACPI 熱ゾーンにフォールバックしている。機種によっては熱ゾーンの値が変化しない | LibreHardwareMonitor を**管理者として**起動する。[動作確認](#動作確認)の `lhm_cpu_temperature_celsius` で確認する |
| GPU 温度が「--」 | LibreHardwareMonitor の出力に "GPU Core" センサーが見つからない | `lhm_gpu*_temperature_celsius` が返るか確認する。内蔵 GPU や一部の古い GPU は温度センサーを公開しないことがある |
| 「マザー」行の一部が「--」 | マザーボードのセンサーチップが、DeskSteward が認識するセンサー名を使っていない | `lhm_motherboard_temperature_celsius` の `sensorName` を、プロジェクトの `contracts/hardware-temperature-metrics.md` にある別名一覧と突き合わせる。認識できない名前は推測せず「--」にする仕様 |
| DIMM・ストレージ温度が出ない | LibreHardwareMonitor が管理者権限で動いていない | タスクスケジューラの登録が「最上位の特権で実行する」になっているか確認。手動起動なら右クリック →「管理者として実行」 |
| プロセス Top5・GPU 使用率が空 | windows_exporter の `process` / `gpu` コレクタが無効 | `ENABLED_COLLECTORS`（または `config.yaml`）にすべて含めて再適用し、[動作確認](#動作確認)のコマンドで検証する |
| ストレージ温度がドライブレターに紐付かない | WMI のディスクモデル名と LibreHardwareMonitor のハードウェア名が一致しない | `Get-CimInstance Win32_DiskDrive \| Select-Object Model` と LibreHardwareMonitor の表示名を突き合わせる。アプリ側のあいまい一致でも拾えない表記揺れがあり得る |
| スリープ復帰後に温度の更新が止まる | LibreHardwareMonitor がセンサーを見失う既知の挙動 | LibreHardwareMonitor を再起動する。頻発するならスリープ復帰イベントをトリガーに再起動するタスクを登録する |
| 見覚えのない依存先が LAN から見える | `LISTEN_ADDR` の指定漏れ、または LibreHardwareMonitor のファイアウォール規則が未適用 | windows_exporter をループバック指定で再導入する。`Block LibreHardwareMonitor Web Server` 規則が存在し有効か確認する |
| SmartScreen でダウンロード・起動がブロックされる | 実行ファイルが未署名 | 「詳細情報」→「実行」を選ぶか、自分でソースからビルドする |
| アプリ自身のログに手掛かりがない | 仕様どおり、接続状態の変化のみを記録している | `%LOCALAPPDATA%\DeskSteward\logs\desksteward-*.log` の該当時刻付近の Warning・Information を確認する |

## ライセンス

[MIT](LICENSE) — Copyright (c) 2026 Daisuke ITO
