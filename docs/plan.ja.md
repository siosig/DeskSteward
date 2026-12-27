---
description: "DeskSteward の設計（層の構成と依存の向き・データの流れ・統合した機能のスレッドと FeatureHost・フックの共有・Kuroko との排他・現在の天気・旧版（WindowsMetrics）からの引き継ぎ・UiStrings・公開設定・MSI・セットアップのバンドルと依存の補助プログラム・アイコン・終了処理・静的解析の例外・見送った C# 15 / .NET 11 の機能・テスト方針）。構造や設定を変える作業のときに読む。"
updated: 2026-12-27
---

# DeskSteward 設計

## 構成

ソリューション（`DeskSteward.slnx`）は 3 つのプロジェクトからなる。

- `DeskSteward`: WPF アプリ本体（WinForms の `NotifyIcon` をトレイアイコンに併用する）。
- `DeskSteward.DependencySetup`: セットアップが管理者権限で起動する補助プログラム（「依存の補助プログラム」の節）。
- `DeskSteward.Tests`: xUnit v3 のテスト。

インストーラの `WindowsInstaller/`（MSI）と `WindowsSetup/`（バンドル）は WiX のプロジェクトで、slnx に入れない。

`DeskSteward` は 1 プロジェクトのまま、フォルダ（名前空間）で層に分ける。

| 層 | 主な内容 | 参照してよい層 |
| --- | --- | --- |
| `Models/` | スナップショット（`Display/MetricsSnapshot`）、推移データ（`Trends/`）、時計の計算（`Clock/`）、統合した機能の設定と規則（`Features/`・`Ime/`・`Hotkeys/` など機能名のフォルダ）、文言（`Localization/`）、天気の型（`Weather/`） | なし |
| `Services/` | 外部への口（`Abstractions/`）、パース（`MetricsParser`・`Parsing/`）、センサーの選択（`Sensors/`）、取得（`Scraping/`）、`MetricsChannel`、`SnapshotPump`、統合した機能のロジック（`Features/FeatureHost` と機能名のフォルダ）、`Diagnostics/FeatureLog`、天気の取得と更新（`Weather/`） | Models |
| `Infrastructure/` | レジストリ（`Settings/AppSettings`・`WindowPositionStore`・`FeatureSettingsStore`）、仮想デスクトップ、WMI、Dispatcher の実装、Win32（`Interop/`）、機能スレッド（`Threading/`）、フックと前面の監視（`Input/`）、印と背景画像のウィンドウ（`Overlays/`）、旧版からの引き継ぎ（`Legacy/`）、機能ごとの OS 操作、現在地の取得（`Weather/`） | Services、Models |
| `ViewModels/` | 画面の状態。`MainViewModel` と領域ごとの子 ViewModel、設定画面のページ（`Settings/`） | Services、Models |
| `Views/`（`MainWindow` を含む） | 表示（`Sections/`・`Controls/`・`Converters/`・`Settings/`）、Win32・トレイ・Mica・フォント・アイコン（`Shell/`） | ViewModels、`Services.Abstractions`、Models |
| `Composition/`（`App` を含む） | DI の登録（`ServiceRegistration`・`FeatureRegistration`・`WeatherRegistration`）、ログの設定、単一インスタンス | すべて |

印と背景画像のウィンドウは XAML を使わない Win32 のウィンドウなので、`Infrastructure/Overlays` に置く（`Views` は `Infrastructure` を参照できないため）。`LayerDependencyTests` は、層の向きに加えて、`Models` が `FeatureLog`・`Serilog` を参照しないこと、`Models` と `Services` がレジストリや現在時刻などを直接使わないこと、`DllImport` を使わないことも検査する。

依存の向きは `DeskSteward.Tests/Architecture/LayerDependencyTests` がソースを走査して守る。`Services` に純粋な変換・レジストリ・WMI・Win32・トレイが混在すると依存の向きが読めないので、OS に触れる型を `Infrastructure` と `Views/Shell` へ出した。インターフェースは、テストで差し替えるか層をまたぐ口にだけ置く。

起動は `App.Application_Startup` が行う。最初の引数が `/powertoggle` なら、常駐側へ名前付きイベントで依頼し（`Infrastructure/Power/PowerToggleSignal`。`DeskSteward_PowerToggle`、次に旧版の `WindowsMetrics_PowerToggle`）、どちらのイベントも無ければその場で切り替え、ホストもログも作らずに終了する。それ以外は `SingleInstanceGuard` を取得し（取得できなければ何も作らずに終了する。「旧版からの引き継ぎ」の節）、`LoggingSetup` で Serilog を設定し、Generic Host に `ServiceRegistration.AddDeskSteward` で登録する。`LegacyDataImporter` で旧版のデータを引き継ぎ、設定を読んでフォントを適用し、ホストを開始してから、`MainWindow`・`SnapshotPump`・トレイの順に用意してウィンドウを表示する。その後に `FeatureHost.StartAsync` を待たずに始める。機能の失敗でメトリクスの表示を遅らせたり終了させたりしないためである。

データの流れは次のとおり。

1. `ScrapeHostedService`（`BackgroundService`）が取得先（`ScrapeTarget`）ごとに独立した `PeriodicTimer` のループを回し、`PrometheusScraper` で取得する。
2. 共有の `MetricsParser` で `MetricsSnapshot` にし、成功・失敗のどちらでも `MetricsChannel` の `Writer` に書く。失敗時も最後の値を引き継いだスナップショットを出すので、UI は空にならない。`MetricsParser` は領域ごとのパーサー（`Parsing/Domains/`）を呼ぶ。
3. `SnapshotPump` が `MetricsChannel.Reader.ReadAllAsync` で読み、`IUiDispatcher` を通して UI スレッドで `MainViewModel.Apply` を 1 件ずつ呼ぶ。`MetricsChannel` は読み手 1 つの無制限チャネルである。
4. `MainViewModel.Apply` が子 ViewModel に反映し、各セクションは自分の ViewModel の変更通知で描き直す。

`SnapshotPump` を `BackgroundService` にしないのは、反映の失敗でホスト全体が止まらないようにするためである。反映に失敗すると、エラーを 1 回ログに残して画面の更新だけを止め、アプリは残す。

ViewModel は CommunityToolkit.Mvvm の `[ObservableProperty]`（partial プロパティ）と `[RelayCommand]` で書く。手書きの変更通知とコードビハインドの中継をなくすためである。生成される setter は同値を通知しないので、同じ値でも再描画が要る推移は、毎回増える改訂番号（`TrendRevision`）で通知する。

## 統合した機能のスレッド

統合した機能は、メトリクス表示の UI スレッドから分けて動かす。マクロの待ちが表示を止めないようにし、DPI 認識の違いをメインウィンドウに持ち込まないためである。

| スレッド | 担当 |
| --- | --- |
| WPF の UI スレッド | メインウィンドウ・トレイ・設定画面 |
| 機能スレッド（`DeskSteward.Features`、STA、Per-Monitor V2） | `FeatureHost`、印と背景画像、前面ウィンドウの通知、カーソルの追跡、ホットキーの実行、電源モードの切り替え |
| フックのスレッド（`DeskSteward.KeyboardHook`） | 低レベルキーボードフックのコールバックだけ。受けた処理は機能スレッドへ移す |
| スレッドプール | IME の判定、優先度の監視、全デスクトップ表示、起動アプリの配置 |

- `Infrastructure/Threading/FeatureThread`（`IFeatureDispatcher`）は、最初に使うときにスレッドを作る。処理の未捕捉の例外は記録して続ける。
- 機能スレッドは UI スレッドを同期的に待たない。UI スレッドが機能スレッドを待つのは、ログオフ等の `StopForSessionEnd`（上限 2 秒）だけである。
- モニターの座標を扱う処理（モニターの列挙、配置の取得と適用、ピクセルの判定）は、`DpiAwarenessScope` でそのスレッドを Per-Monitor V2 にする。プロセスとメインウィンドウの DPI 認識は変えない。

## FeatureHost

`Services/Features/FeatureHost` が、統合した機能の開始・停止・設定の反映を受け持ち、`IFeatureHost`（設定画面）・`ITrayFeatures`（トレイ）・`IFeatureCommands`（内部コマンド）を同じ実体で実装する。

- 設定の実体は機能スレッドだけが読み書きし、他のスレッドには複製を渡す。設定画面の変更は、`ApplyAsync` に渡す編集の処理として機能スレッドで実行し、値の丸め・保存・反映の順に進める。
- `SyncFeatures` が、設定と実際の動作をそろえる（開始時・適用・切り替えの後）。無効な機能はフック・タイマー・監視を作らない。各手順は個別に例外を捕まえ、1 つの失敗で他を止めない。Kuroko が常駐中（`allowed` が偽）なら、印・背景画像・規則・ホットキーを止め、トレイのホットキー一覧を空にする。
- `RulesFeature` は、優先度の監視（`ProcessPriorityMonitor`）に規則の複製（`Clone`）を渡す。監視は別のスレッドで動き、規則の状態を値で比べるため、設定の実体を共有しない。
- `FeatureHost` は内部コマンド（`CommandExecutor`）を通じて自分自身を呼び返すので、`AppCommands` には `Func<IFeatureCommands>` を渡して DI の循環を避ける。
- 静的な `FeatureLog` は移植したコードが使い、既存のコードは `ILogger<T>` のままにする。ログのレベルは `LoggingLevelSwitch` で、統合した機能の分だけ切り替える。

## キーボードフックの共有

低レベルキーボードフックは `Infrastructure/Input/KeyboardHook` の 1 つにまとめ、IME の監視とホットキーが共有する。`Acquire` の参照数で、最初の利用者が現れたら専用スレッドでフックを入れ、最後の利用者が返したら外す。コールバックはキーを消費せず、ログの出力・整形・待ちをしない。

## Kuroko との排他

自動の機能が 1 つでも有効な間、`Infrastructure/Features/KurokoGuard` が Mutex `Kuroko_SingleInstance` を保持する。移植元の Kuroko と同時に動くと、フック・印・ルール適用が二重になるためである。取得できなければ Kuroko が常駐中とみなし、自動の機能を無効として扱って通知する。全部無効にすると解放する。

## 旧版からの引き継ぎ

3.0.0 より前の名前は WindowsMetrics である。旧名に関わるコードは `Infrastructure/Legacy/` に置く。

- `LegacyNames` は旧名の定数（Mutex、電源切り替えのイベント、レジストリキー、`%LOCALAPPDATA%` のフォルダー名）の唯一の置き場所である。アプリのほかのコードには旧名を書かない。
- `LegacyDataImporter` は、旧版のレジストリの値と状態ファイルを新しい保存先へ写す。`App.Application_Startup` で、`BuildHost()` の後（ログが使える）、`ApplySettings` の前に 1 回呼ぶ。既にあるものは上書きせず、旧データは変更も削除もしない。失敗はログに記録して起動を続け、次の起動で再試行する。
- 引き継ぎの要否は、`HKCU\Software\DeskSteward` の DWORD `LegacyImportCompleted`（1 なら完了）で判定する。このキーは MSI が初回起動の前に作るので、キーの有無では判定できない。
- `SingleInstanceGuard.TryAcquire(params ReadOnlySpan<string>)` は、`DeskSteward_SingleInstance`、旧版の `WindowsMetrics_SingleInstance` の順に両方の Mutex を取得して保持する。先に旧版が動いていれば本アプリが終了し、後から旧版を起動すれば、旧版は自分の Mutex が既にあるので終了する。引き継ぎは Mutex の取得後なので、旧版が動いていない状態で行える。
- Windows の設定で旧版の自動起動を無効にしていても、その状態は新名の項目に引き継がれない。Windows が値の名前ごとに非公開の形式で管理するためである。

## 文言（UiStrings）

画面の文言は `Models/Localization/UiStrings.resx`（英語、`NeutralLanguage` は `en`）と `UiStrings.ja.resx`（日本語）に置く。アクセサは `internal static class UiStrings` に手書きする。デザイナー生成のコードに頼らず、キーの追加が差分で読め、`Models` の型として XAML の `x:Static` から参照できるようにするためである。resx の全キーとアクセサの一致、両言語のキーと書式の位置の一致は、テストで固定する。

表示言語は、`CultureInfo.CurrentUICulture`（Windows の表示言語）と resx のフォールバックで選ぶ（日本語なら日本語、ほかは中立の英語）。言語を設定するコードは持たない。ログは表示言語に左右されないように、`LoggingSetup` の `formatProvider` を `CultureInfo.InvariantCulture` にする。

## カレンダーのアナログ時計

`Views/Controls/AnalogClock` が `OnRender` で描き、`CalendarSection` の日付の背面に置く。計算は `Models/Clock/`（角度は `ClockGeometry`、日付またぎ時の表示月は `CalendarRollover`）に分ける。更新の 1 秒タイマーは、セクションが見えている間だけ動く。

## 仮想デスクトップ名

`Infrastructure/Desktop/VirtualDesktopReader` が `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops` の `CurrentVirtualDesktop`・`VirtualDesktopIDs`・`Desktops\{GUID}\Name` を読み、`MainWindow` の 500 ms の `DispatcherTimer` が `DesktopViewModel.Refresh` を呼んで反映する。この構造は公式仕様ではないので、想定外の形なら表示を隠すだけにする。デスクトップ名の表示には、内部 COM インターフェース（`IVirtualDesktopManagerInternal`）を使わない。Windows のビルドで定義が変わるためである。全デスクトップ表示とウィンドウのデスクトップ間の移動は、公開の API が無いので内部 COM に頼り、失敗してもその機能だけが止まるようにする。

## 現在の天気

天気の表示は統合した機能から独立しており、`FeatureHost` には載せない。フックも機能スレッドも使わず、Kuroko との排他とも関係が無いためである。登録は `Composition/WeatherRegistration.AddWeather` が行う。

- `Services/Weather/WeatherService` は `BackgroundService` であり、ViewModel が読む `IWeatherMonitor` でもある。ループは、表示が有効な間は 15 秒ごとに壁時計を調べ、無効な間は無期限に待つので、無効時は位置の取得・通信・定期処理が起きない。`RequestRefresh`（設定の変更後）は、実行中の待ちや取得を取り消す。`Changed` は任意のスレッドで起きる。
- 1 回の取得は `WeatherFetcher` が行う。地域は手動指定があればそれを使い、無ければ `ILocationProvider`（`Infrastructure/Weather/WindowsLocationProvider`、WinRT の `Geolocator`）が現在地を返し、小数 2 桁に丸めてから送る。天気と地域の検索は Open-Meteo（`OpenMeteoClient`）、現在地の地域名は BigDataCloud（`RegionNameClient`）から取る。地域名の取得に失敗したら、代わりに座標を表示する。
- 次の更新は、成功の 10 分後である。失敗の後は 1・2・4・8 分、以後 10 分で再試行し、位置情報の拒否は 1 分後に再試行する。値の表示は取得から 1 時間までである。
- HTTP のクライアントは例外を投げ、`WeatherFetcher` が `WeatherFailure` に変える。`WeatherService` は想定外の例外も捕まえる。`BackgroundService` から例外が漏れるとホスト全体が止まるためである。
- 名前付き `HttpClient` の `weather` は、ループバック専用の `scrape` と違い、OS のプロキシ設定に従う。座標と地域名はログに書かず、天気と現在地は保存しない。HTTP クライアントは 10 秒で打ち切る。地域名の取得は 3 秒で打ち切り、失敗したら座標を表示する。位置情報は 10 分以内のキャッシュを許し、8 秒で打ち切る。丸めた座標と言語が変わらない間は、前回の地域名を再利用する。

## ランタイムと SDK

- ランタイムは .NET 11、言語は C# 15。どのプロジェクトも `net11.0-windows10.0.22000.0` を対象にし、`LangVersion` は指定せず TFM の既定に任せる（TFM と言語版の対応を二重に管理しないため）。TFM に OS の版を指定するのは、NuGet パッケージを足さずに WinRT の `Geolocator` を呼ぶためである。22000 は Windows 11 の最初のビルドで、対象 OS と一致する。これで Windows SDK の投影（`Microsoft.Windows.SDK.NET.dll`）が加わり、公開した `DeskSteward.exe` は 89,242,023 バイトから 108,428,799 バイトに増えた（約 19 MB。.NET SDK 11.0.101 で実測）。
- `global.json` は `version` を `11.0.101`、`rollForward` を `latestFeature`、`allowPrerelease` を `false` にしている。下限を 11.0.101 にしたのは、CVE の修正を含むこの版より古い SDK でビルドさせないためである。`latestFeature` は下限以降の 11.0.1xx から 11.0.9xx までを許し 12 以降へは進まない。主版 11 を示しつつ、新しい SDK を使うだけなら `global.json` の書き換えは要らない。`latestMajor` は SDK 12 でも通ってしまい主版を示せず、`disable` は SDK の更新のたびに書き換えが要る。
- 対応する SDK が無い環境では、`dotnet build` が「A compatible .NET SDK was not found」と要求した版・`global.json` の場所を出して止まる。

### 例外の記録

ユーザーの .NET ルールは .NET 10（LTS）を必須とする。本プロジェクトは 2026-11-13 のユーザーの明示的な依頼により、このルールの例外として .NET 11（STS）を採った。STS のため、次の LTS（.NET 12）への移行が必要になる。

## 公開設定とその理由

`DeskSteward/DeskSteward.csproj` の公開設定は次のとおり。

| プロパティ | 値 | 理由 |
| --- | --- | --- |
| `PublishRuntimeIdentifier` | `win-x64` | 対象 RID。素の `RuntimeIdentifier` は `dotnet build` にも効くので使わない。 |
| `PublishSelfContained` | `true` | .NET ランタイムを同梱し、利用者に追加インストールを求めない。素の `SelfContained` は使わない（上と同じ理由）。 |
| `PublishSingleFile` | `true` | 配布物を 1 つの exe にする。 |
| `EnableCompressionInSingleFile` | `true` | 単一ファイル内のアセンブリを圧縮してサイズを抑える。 |
| `IncludeNativeLibrariesForSelfExtract` | `true` | ネイティブライブラリも exe に含める。 |
| `IncludeAllContentForSelfExtract` | `true` | .NET 11 では、これが無いと起動時に WPF の混在モード DLL（`DirectWriteForwarder.dll`）を単一ファイルから読めず `BadImageFormatException` で落ちる（.NET 11 SDK 11.0.100 で確認）。初回起動時に一時ディレクトリへ展開する。 |
| `PublishTrimmed` | `false` | WinForms は COM マーシャリングに依存し、トリミングに対して安全でない。 |
| `PublishReadyToRun` | `true` | トリミングなしで起動を速くする。 |
| `CopyOutputSymbolsToPublishDirectory` | `false` | `.pdb` を公開出力に入れない。`bin/` のビルド出力には残るので、クラッシュ解析用のシンボルは手元に残せる。`DebugType` は既定のまま。 |

これで `dotnet publish` の出力は `DeskSteward.exe` の 1 ファイルだけになる。

## MSI インストーラ（framework-dependent）

- `WindowsInstaller/`（WiX v7、`WindowsInstaller.wixproj`・`Package.wxs`）が、framework-dependent の publish 出力を per-user の MSI にまとめる。生成は `Build-Installer.ps1`（出力: `artifacts/installer/DeskSteward-<version>-x64.msi`。セットアップのバンドルが内蔵する中間生成物で、単体では配らない）。スクリプトは MSI を `--no-incremental` でビルドする。WiX の増分ビルドは `Files` で取り込む publish 出力の変化を検知せず、古いバイナリ入りの MSI を出すためである。あわせて、ビルド前に同じ版の MSI を消し、ビルド後に無ければ失敗する。
- WiX v7 のビルドには OSMF EULA への同意が要る。同意はリポジトリに書かない（`.wixproj` に `AcceptEula` を置くと、複製した人が知らずに同意したことになる）。ビルドする人が `Build-Installer.ps1 -AcceptWixEula`（その実行だけ）か `wix eula accept wix7` で同意する。
- csproj の self-contained・単一ファイルの設定（「公開設定とその理由」の節）は変えない。スクリプトがコマンドラインで `PublishSelfContained=false`・`PublishSingleFile=false`・`PublishReadyToRun=false` を上書きし、`OutputPath` を `artifacts/build-fdd/` に分けて、実行中の exe による `bin/` のロックを避ける。
- 前提確認: `WixToolset.Netfx.wixext` の `DotNetCompatibilityCheck`（desktop・x64・11.0.0）が満たされないと MSI は導入を拒否する。
- 導入先は `%LOCALAPPDATA%\Programs\DeskSteward`（管理者権限不要）。ファイルがキーパスの per-user コンポーネントは ICE38・ICE64・ICE91 に触れるため（ICE61 は次項）、`SuppressIces` で意図的に抑止している。
- スタートアップアプリへの登録（HKCU の Run キー）は本体の機能 `Main` に含め、常に行う。任意機能にすると、大型アップグレードが以前の「選択なし」を引き継ぎ、登録されないためである。利用者は Windows の「設定」でオフにできる。
- `MajorUpgrade` に `AllowSameVersionUpgrades="yes"` を指定し、導入済みの古い版と同じ版を削除してから入れ直す（作り直しても版番号が変わらないため）。同じ版が削除の範囲に入ることを指摘する ICE61 は `SuppressIces` で抑止する。新しい版の上への導入は拒否する。アンインストールで導入フォルダを削除する。
- 旧版（WindowsMetrics）の MSI から `UpgradeCode` を変えていないので、`MajorUpgrade` が旧製品を削除して置き換える。旧名の項目を消す処理は足さない。
- `PublishConfigurationTests` の `InstallerPackage_ReplacesInstalledVersionsAndRegistersStartup` が、同じ版の置き換えと登録を固定する。

## セットアップのバンドル（setup.exe）

利用者に配るインストーラは、`WindowsSetup/`（WiX の Burn バンドル）が作る `DeskSteward-<version>-x64-setup.exe` だけである。取得・照合・昇格・画面は Burn に任せ、自作しない。`Chain` は次の順である。

| パッケージ | 内容 | 失敗の扱い |
| --- | --- | --- |
| `DesktopRuntime` | .NET 11 Desktop Runtime | 続行 |
| `WindowsExporter` | windows_exporter の MSI（サービスが無いときだけ） | 続行 |
| `PawnIo` | PawnIO | 続行 |
| `LibreHardwareMonitorFiles` | 補助プログラムの `install-lhm` が zip を展開する | 続行 |
| `ConfigureDependencies` | 補助プログラムの `configure` が設定・起動・確認をする。検出条件を付けず、修復でも動く | 中止 |
| `DeskStewardMsi` | DeskSteward の MSI（バンドルに内蔵） | 中止 |

- 順序の理由: LibreHardwareMonitor は PawnIO が無いと起動時に止まり、MSI は .NET 11 Desktop Runtime が無いと起動条件で失敗する。
- 依存の 4 パッケージを `Vital="no"` にするのは、1 つが失敗しても `ConfigureDependencies` まで進め、不足する項目をすべて示すためである。
- 依存と `ConfigureDependencies` は `Permanent="yes"` にし、アンインストールしても依存を残す。他のソフトウェアも使いうるためである。
- 依存は同梱せず、`Compressed="no"` で公式の URL から取得する。
- 画面は `rtfLicense` テーマで、ライセンスの欄に導入・変更する内容（`Changes.rtf`）を示す。

`Build-Installer.ps1` は、MSI のビルドに続けて補助プログラムを publish し、`Dependencies.wxi` のファイルを `artifacts/dependencies/` に用意して SHA-256 を照合し、バンドルを `--no-incremental` でビルドする。

`Build-Installer.ps1` は、バンドルの後に `DeskSteward-v<版>-win-x64.zip` も作る。中身は自己完結の単一 exe、`tools/Setup-Dependencies.ps1`、補助プログラムと `Dependencies.wxi` である。スクリプトは版をそのファイルから読み、補助プログラムを `install-lhm` と `configure --ui-level 4 --without-runtime` で実行する。判定と設定の規則は補助プログラムにだけ置く。ダウンロード先は、一般ユーザーが書き込めない Program Files の下の新しいフォルダーである。

### 版の上げ方

1. `WindowsSetup/Dependencies.wxi` のファイル名・URL・SHA-256 を更新する。URL と SHA-256 の置き場所はここだけである。1 定義 1 行を守る（ビルドスクリプトが正規表現で読む）。
2. 最低版を見直す。`DeskSteward.DependencySetup/Requirements.cs` と `WindowsSetup/Bundle.wxs` の `DetectCondition` を揃える。
3. `WindowsSetup/Changes.rtf` に書いた版を合わせる。

## 依存の補助プログラム

`DeskSteward.DependencySetup` は、コマンド `install-lhm` と `configure --ui-level <数値>` を持つ。ランタイムの導入に失敗した PC でも動くように、自己完結・単一ファイル・トリミングありで publish し、DeskSteward 本体とはコードを共有しない。

- 状態は保存せず、毎回 PC から判定する。条件を満たす項目は書き換えない。
- OS への操作は `Abstractions.cs` のインターフェースの背後に置き、実装は `Windows/` に集める。`schtasks.exe` と `netsh.exe` は `System32` の絶対パスと引数のリストで起動する。P/Invoke は `LibraryImport` で `NativeMethods.cs` に集める。
- 予期する失敗は `DependencySetupException`（説明と対処を持つ）にし、項目の入口で結果に変える。
- エラーのダイアログと最後のダイアログは最前面に出す（`MB_SETFOREGROUND | MB_TOPMOST`）。所有者の無いダイアログはセットアップ画面の後ろに開きうるためである。
- 対象の利用者は、昇格したプロセスではなく現在のセッションの利用者とする。両者が違えば、タスクは SYSTEM で動かす。
- LibreHardwareMonitor の既存の実体は、Program Files の下にあるか、管理者権限タスクがすでに起動している場合にだけ使う。利用者が書き換えられる実体を、新たに高い権限で起動しないためである。
- SYSTEM で動かすタスクと権限が上がるタスクは、既存の内容を引き継がずに作り直す。登録は、同名のタスクを削除してから作る（古いセキュリティ記述子を残さない）。SYSTEM のタスクは、操作がその実体を起動する `Exec` 1 つだけ（引数なし、作業フォルダーは指定なしか実体のフォルダー）であることを条件にする。
- 古い LibreHardwareMonitor の設定は、開いたファイルがパスの示すものと同じ場合にだけ引き継ぐ（リンクとジャンクションはたどらない）。書き出すのはキーと値の項目だけである。
- LibreHardwareMonitor の Web サーバーはすべてのアドレスで待ち受けるので、ファイアウォール規則を作ってから起動する。
- LibreHardwareMonitor を止めた直後は、ポート 8085 を 0.5 秒間隔で最大 6 回確認する（確認の間の待ちは最大約 2.5 秒）。停止したプロセスの待ち受けが一時的に残るためである。それでも使用中なら、`Port 8085 is used by another program.` で項目を失敗にする。
- ファイアウォールの状態は各プロファイルに加え、`SOFTWARE\Policies\Microsoft\WindowsFirewall\<プロファイル>` の `EnableFirewall` が 0 なら無効とみなす。どちらでも無効なら、導入は警告を示す。
- windows_exporter のコマンドラインと設定ファイルの中身は、利用者の秘密が入り得るのでログに書かない。

## アイコンの埋め込み

`Assets\app.ico` は `EmbeddedResource`（`LogicalName="DeskSteward.Assets.app.ico"`）として exe に埋め込み、`AppIconResource.OpenStream()` で読む。トレイ（`new Icon(Stream)`）とウィンドウ（`BitmapFrame.Create(Stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad)`）の両方がこの経路を使う。`OnLoad` で読み込み時にデコードを終えるので、ストリームは `using` で閉じてよい。

この方式を選んだ理由は次のとおり。

- マニフェストリソースはアセンブリ自体に含まれるので、単一ファイルの展開先やファイルの有無に依存しない。
- XAML の相対 pack URI は、`Assembly.Location` が空になる単一ファイルでは `InitializeComponent()` が落ちる。この経路を避けられる。
- WinForms の `Icon` と WPF の `BitmapFrame` がどちらもストリームから作れるので、読み込みの経路を 1 つにできる。

`ExcludeFromSingleFile` で隣接ファイルとして置く方式は、公開出力が exe 1 つにならないのでやめた。`IncludeAllContentForSelfExtract` による自己展開は、展開先への書き込みが要り、書き込めない環境で起動に失敗する恐れが増えるので採らなかった。`ApplicationIcon`（exe のファイルアイコン）は従来どおり残す。

## 終了処理

WPF の `Application.Exit` で `await` した後の処理は実行されない（小さな WPF アプリで実測）。そのため、待つ必要がある後始末は `Shutdown()` の前に行う。

トレイの `Exit`（2 回目以降の要求は無視する）は、次の順に進める。

1. トレイのアイコンを破棄し、ウィンドウを隠し、設定画面を閉じる。
2. `FeatureHost.StopAsync` を最大 5 秒待ち、`FeatureThread` を破棄する。待ち受け・ホットキー・監視・印と背景画像・電源モードのバックアップ・Mutex を順に片付ける。全デスクトップ表示は解除しない。
3. `IHost.StopAsync` を最大 5 秒待つ。
4. ホストを破棄し、`Shutdown()` を呼ぶ。ここで `Closing` が走り、ウィンドウの位置が保存される。

`Application_Exit` は同期処理だけを行う（残っていればトレイの破棄、`FeatureHost.StopForSessionEnd`、`SingleInstanceGuard` の解放、`Log.CloseAndFlush`）。二重起動とログオフもここを通る。ログオフ時はホストの `StopAsync` を待たず、機能の停止だけを最大 2 秒待つ。

.NET 11 では、`BackgroundService` の `ExecuteAsync` が失敗していると `IHost.StopAsync` がその例外を再スローする。3 の await は `try`/`catch (Exception)` で囲み、`Log.Warning` に記録して終了を続ける。失敗そのものはホストが発生時に記録済みである。2 の例外と時間切れも `Log.Warning` に記録して続ける。

出典: https://learn.microsoft.com/en-us/dotnet/core/compatibility/extensions/11/ihost-runasync-stopasync-throw-backgroundservice-failure

## 静的解析

`Directory.Build.props`（`.csproj` だけに適用）で `AnalysisLevel=latest-recommended`・`EnforceCodeStyleInBuild=true`・`TreatWarningsAsErrors=true` にし、書き方の規則は `.editorconfig` で選ぶ。`AnalysisLevel` の複合値は `AnalysisMode` より優先されるので、`AnalysisMode` は書かない。

例外は次のとおり。

| 規則 | 扱い | 理由 |
| --- | --- | --- |
| CA1707 | テストだけ無効 | テスト名の `対象_条件_結果` を保つ |
| CA1001 | `App` の属性で抑制 | `Application` の寿命はプロセスと同じで、終了処理が破棄する |
| CA1711 | `WpfCollection` の属性で抑制 | xUnit のコレクション定義の命名に合わせる |
| NU1901〜NU1904 | 警告のまま | 脆弱性の公表だけで、コードを変えていないビルドを止めない |
| IDE0005 | 有効にしない | ビルドで効かせるには `GenerateDocumentationFile` が要り、公開出力と CS1591 に影響する |
| IDE0305 | 有効にしない | LINQ の連鎖は `ToArray()` の方が読みやすい |

Win32 の呼び出しは `[LibraryImport]` で、画面用は `Views/Shell/NativeMethods`、統合した機能用は `Infrastructure/Interop/` に集める。生成コードのために `AllowUnsafeBlocks=true` が要る（手書きの `unsafe` は書かない）。

## C# 15 / .NET 11 の機能で見送ったもの

コレクション式の引数（`[with(...)]`）、拡張ブロック、partial プロパティは使う。次は見送った。

| 対象 | 見送る理由 |
| --- | --- |
| `union`・`closed` | 候補の `ProviderHealth` は既存テストがプロパティを直接読む。3 状態のために書き換えが広がる |
| ラベル付き `break`／`continue` | 多重ループを抜けるフラグが無い |
| 拡張インデクサー | 名前付きメソッドの方が、0・null・最後の値のどれを返すか読み取れる |
| memory safety の規則 | `preview` の言語版が要る |
| `MemoryInfo`・`DiskInfo` 等の record 化 | 等価比較の意味が変わる。`sealed` だけを付ける |
| `PrometheusTextParser` の `Span` 中心への書き直し | 性能の要求と計測が無い |
| `PrometheusScraper` の読み取りの非同期化 | 読み取り中のスレッドとタイムアウトの効き方が変わる |
| `DateTimeOffset.Now` の `TimeProvider` 化 | 表示時刻のためだけに、既存テストが使うコンストラクターが変わる |
| ドライブ文字とフォント名の `OrderBy` の比較子指定 | フォント一覧の並び順が変わりうる |
| Converter の `ConvertBack` の実装 | 一方向の束縛だけで呼ばれない |
| 終了したプロセスのカウンターの掃除 | 率の計算に影響する動作変更なので、別の作業とする |

出典: https://learn.microsoft.com/dotnet/csharp/whats-new/csharp-15

## テスト方針

- 画面のテストは、STA スレッドを 1 本持つコレクションフィクスチャ（`WpfFixture`）で実際のセクションを組み立て、束縛エラーが 0 件であることと表示文字列を確かめる。`App` は生成せず、`App.xaml` の資源だけを読み込む（生成すると実際の起動処理が走る）。`Application.Shutdown` は呼ばない（利用者のウィンドウ位置を上書きするため）。
- テストは Microsoft.Testing.Platform で実行する。`global.json` の `test.runner` の指定が必要で、無いと `dotnet test` が失敗する。実行は `dotnet test --solution DeskSteward.slnx`。カバレッジは `--coverlet --coverlet-output-format cobertura` を足して取る。
- `PublishConfigurationTests` の `InstallerProject_DoesNotAcceptWixEula` が、`.wixproj` に `AcceptEula` を書いていないことを固定する。`InstallerScript_BuildsTheMsiNonIncrementally` が、`Build-Installer.ps1` の `--no-incremental` の指定を固定する。
- `RepositoryConventionTests` が、旧名を許可リストのファイル以外に書いていないこと、コメントと `.ja.md` 以外の `.md` に日本語が無いこと、対訳の `##`・`###` の見出し数が一致することを固定する。
- `LegacyDataImporterTests` が、引き継ぎの対象・上書きしないこと・旧データを変えないこと・失敗後の再試行を固定する。テストは GUID を含むレジストリキーと一時フォルダーを使う。
- `UiCultureTests` が、`ja-JP` では日本語、`en-US` と `fr-FR` では英語の文言になることを固定する。
- `PublishConfigurationTests` が、公開設定の各プロパティの値、素の `RuntimeIdentifier`・`SelfContained` が未設定であること、アイコンが `Content` でなく `EmbeddedResource`（`LogicalName` が `AppIconResource.ResourceName` と一致）であること、DeskSteward と DeskSteward.Tests の TFM が `net11.0-windows10.0.22000.0` であること、.NET に連動するパッケージ（`System.Management`・`Microsoft.Extensions.Hosting`・`Microsoft.Extensions.Http`）が 11.x であること、`global.json` が主版 11・`latestFeature`・`allowPrerelease=false` であることを固定する。
- `PublishConfigurationTests` のバンドルの検査が、`Chain` の順序、依存の `Permanent` と `Vital`、`ConfigureDependencies` に検出条件が無いこと、ダウンロードする 4 ファイルが非内蔵で https の URL と 64 桁の SHA-256 を持つこと、windows_exporter の収集項目が `Requirements.RequiredCollectors` と一致すること、`Changes.rtf` と失敗画面の文言が依存の名前を挙げること、`WindowsSetup.wixproj` に `AcceptEula` が無いことを固定する。
- 補助プログラムは `DeskSteward.Tests/DependencySetup/` で、OS の境界を代役にしてテストする。`Windows/` の実装は自動テストの対象にせず、仮想マシンで手動で確かめる。
- `WeatherServiceTests` が、天気の更新と再試行の時刻を固定する。更新は 10 分ごと、失敗の再試行は 1・2・4・8 分で上限 10 分、位置情報の拒否は 1 分後、値の失効は取得から 1 時間、時計の巻き戻しで値を消して取得し直すこと、無効化で進行中の取得を取り消すこと。ほかの `Weather` のテストが、取得・解析・型を固定する。
- `AppIconResourceTests` が、埋め込みアイコンがアセンブリから読めることと、そのバイト列がリポジトリの `Assets\app.ico` と一致することを固定する。
