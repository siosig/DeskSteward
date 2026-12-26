# WindowsMetrics 設計

## 構成

ソリューション（`WindowsMetrics.slnx`）は 2 つのプロジェクトからなる。

- `WindowsMetrics`: WPF アプリ本体（WinForms の `NotifyIcon` をトレイアイコンに併用する）。
- `WindowsMetrics.Tests`: xUnit v3 のテスト。

`WindowsMetrics` の主なフォルダの役割は次のとおり。

| フォルダ | 役割 |
| --- | --- |
| `Services/` | 設定（`AppSettings`）、パース（`MetricsParser`・`Parsing/`）、取得（`Scraping/`）、`MetricsChannel`、トレイアイコン、ウィンドウ位置、アイコン資源（`AppIconResource`） |
| `ViewModels/` | 画面の状態（`MainViewModel`） |
| `Views/` | セクションごとの UserControl（`Sections/`）、グラフ描画（`Controls/`）、値の変換（`Converters/`） |
| `Models/` | スナップショット（`Display/MetricsSnapshot`）、推移データ（`Trends/`）、時計の計算（`Clock/`）、プロバイダーの状態など |

起動は `App.Application_Startup` が行う。単一インスタンスのミューテックスを取り、Serilog を設定し、Generic Host（`Host.CreateApplicationBuilder`）に `AppSettings`・`MetricsChannel`・`MetricsParser`・`MainViewModel`・`MainWindow`・`PrometheusScraper`・`ScrapeHostedService` を登録して開始する。

データの流れは次のとおり。

1. `ScrapeHostedService`（`BackgroundService`）が取得先（`ScrapeTarget`）ごとに独立した `PeriodicTimer` のループを回し、`PrometheusScraper` で取得する。
2. 共有の `MetricsParser` で `MetricsSnapshot` にし、成功・失敗のどちらでも `MetricsChannel` の `Writer` に書く。失敗時も最後の値を引き継いだスナップショットを出すので、UI は空にならない。
3. `MainViewModel` が `MetricsChannel.Reader.ReadAllAsync` で読み、UI スレッドで画面の状態を更新する。`MetricsChannel` は読み手 1 つの無制限チャネルである。

## カレンダーのアナログ時計

`Views/Controls/AnalogClock` が `OnRender` で描き、`CalendarSection` の日付の背面に置く。計算は `Models/Clock/`（角度は `ClockGeometry`、日付またぎ時の表示月は `CalendarRollover`）に分ける。更新の 1 秒タイマーは、セクションが見えている間だけ動く。

## 仮想デスクトップ名

`Services/VirtualDesktopReader` が `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops` の `CurrentVirtualDesktop`・`VirtualDesktopIDs`・`Desktops\{GUID}\Name` を読み、`MainWindow` が 500 ms の `DispatcherTimer` で反映する。この構造は公式仕様ではないので、想定外の形なら表示を隠すだけにする。内部 COM インターフェース（`IVirtualDesktopManagerInternal`）は、Windows のビルドで定義が変わるため使わない。

## ランタイムと SDK

- ランタイムは .NET 11、言語は C# 15。両プロジェクトとも `net11.0-windows` を対象にし、`LangVersion` は指定せず TFM の既定に任せる（TFM と言語版の対応を二重に管理しないため）。
- `global.json` は `version` を `11.0.101`、`rollForward` を `latestFeature`、`allowPrerelease` を `false` にしている。下限を 11.0.101 にしたのは、CVE の修正を含むこの版より古い SDK でビルドさせないためである。`latestFeature` は下限以降の 11.0.1xx から 11.0.9xx までを許し 12 以降へは進まない。主版 11 を示しつつ、新しい SDK を使うだけなら `global.json` の書き換えは要らない。`latestMajor` は SDK 12 でも通ってしまい主版を示せず、`disable` は SDK の更新のたびに書き換えが要る。
- 対応する SDK が無い環境では、`dotnet build` が「A compatible .NET SDK was not found」と要求した版・`global.json` の場所を出して止まる。

### 例外の記録

ユーザーの .NET ルールは .NET 10（LTS）を必須とする。本プロジェクトは 2026-11-13 のユーザーの明示的な依頼により、このルールの例外として .NET 11（STS）を採った。STS のため、次の LTS（.NET 12）への移行が必要になる。

## 公開設定とその理由

`WindowsMetrics/WindowsMetrics.csproj` の公開設定は次のとおり。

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

これで `dotnet publish` の出力は `WindowsMetrics.exe` の 1 ファイルだけになる。

## MSI インストーラ（framework-dependent）

- `WindowsInstaller/`（WiX v7、`WindowsInstaller.wixproj`・`Package.wxs`）が、framework-dependent の publish 出力を per-user の MSI にまとめる。生成は `Build-Installer.ps1`（出力: `artifacts/installer/WindowsMetrics-<version>-x64.msi`）。スクリプトは MSI を `--no-incremental` でビルドする。WiX の増分ビルドは `Files` で取り込む publish 出力の変化を検知せず、古いバイナリ入りの MSI を出すためである。あわせて、ビルド前に同じ版の MSI を消し、ビルド後に無ければ失敗する。
- WiX v7 のビルドには OSMF EULA への同意が要る。同意はリポジトリに書かない（`.wixproj` に `AcceptEula` を置くと、複製した人が知らずに同意したことになる）。ビルドする人が `Build-Installer.ps1 -AcceptWixEula`（その実行だけ）か `wix eula accept wix7` で同意する。
- csproj の self-contained・単一ファイルの設定（上節）は変えない。スクリプトがコマンドラインで `PublishSelfContained=false`・`PublishSingleFile=false`・`PublishReadyToRun=false` を上書きし、`OutputPath` を `artifacts/build-fdd/` に分けて、実行中の exe による `bin/` のロックを避ける。
- 前提確認: `WixToolset.Netfx.wixext` の `DotNetCompatibilityCheck`（desktop・x64・11.0.0）が満たされないと MSI は導入を拒否する。
- 導入先は `%LOCALAPPDATA%\Programs\WindowsMetrics`（管理者権限不要）。ファイルがキーパスの per-user コンポーネントは ICE38・ICE64・ICE91 に触れるため（ICE61 は次項）、`SuppressIces` で意図的に抑止している。
- スタートアップアプリへの登録（HKCU の Run キー）は本体の機能 `Main` に含め、常に行う。任意機能にすると、大型アップグレードが以前の「選択なし」を引き継ぎ、登録されないためである。利用者は Windows の「設定」でオフにできる。
- `MajorUpgrade` に `AllowSameVersionUpgrades="yes"` を指定し、導入済みの古い版と同じ版を削除してから入れ直す（作り直しても版番号が変わらないため）。同じ版が削除の範囲に入ることを指摘する ICE61 は `SuppressIces` で抑止する。新しい版の上への導入は拒否する。アンインストールで導入フォルダを削除する。
- `PublishConfigurationTests` の `InstallerPackage_ReplacesInstalledVersionsAndRegistersStartup` が、同じ版の置き換えと登録を固定する。

## アイコンの埋め込み

`Assets\app.ico` は `EmbeddedResource`（`LogicalName="WindowsMetrics.Assets.app.ico"`）として exe に埋め込み、`AppIconResource.OpenStream()` で読む。トレイ（`new Icon(Stream)`）とウィンドウ（`BitmapFrame.Create(Stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad)`）の両方がこの経路を使う。`OnLoad` で読み込み時にデコードを終えるので、ストリームは `using` で閉じてよい。

この方式を選んだ理由は次のとおり。

- マニフェストリソースはアセンブリ自体に含まれるので、単一ファイルの展開先やファイルの有無に依存しない。
- XAML の相対 pack URI は、`Assembly.Location` が空になる単一ファイルでは `InitializeComponent()` が落ちる。この経路を避けられる。
- WinForms の `Icon` と WPF の `BitmapFrame` がどちらもストリームから作れるので、読み込みの経路を 1 つにできる。

`ExcludeFromSingleFile` で隣接ファイルとして置く方式は、公開出力が exe 1 つにならないのでやめた。`IncludeAllContentForSelfExtract` による自己展開は、展開先への書き込みが要り、書き込めない環境で起動に失敗する恐れが増えるので採らなかった。`ApplicationIcon`（exe のファイルアイコン）は従来どおり残す。

## .NET 11 の挙動変更への追従

.NET 11 では、`BackgroundService` の `ExecuteAsync` が失敗していると `IHost.StopAsync` がその例外を再スローする。`ScrapeHostedService` は `BackgroundService` で、`App.Application_Exit`（`async void`）が `StopAsync` を await するので、何もしないと終了時に未処理例外になり、ミューテックスの解放とログのフラッシュが飛ばされる。

そのため `App.Application_Exit` は `StopAsync` の await を `try`/`catch (Exception)` で囲み、`Log.Warning` に記録して後始末（ミューテックスの解放・`Log.CloseAndFlushAsync`）を続ける。失敗そのものはホストが発生時に記録済みである。

出典: https://learn.microsoft.com/en-us/dotnet/core/compatibility/extensions/11/ihost-runasync-stopasync-throw-backgroundservice-failure

## テスト方針

- テストは Microsoft.Testing.Platform で実行する。`global.json` の `test.runner` の指定が必要で、無いと `dotnet test` が失敗する。実行は `dotnet test --solution WindowsMetrics.slnx`。カバレッジは `--coverlet --coverlet-output-format cobertura` を足して取る。
- `PublishConfigurationTests` の `InstallerProject_DoesNotAcceptWixEula` が、`.wixproj` に `AcceptEula` を書いていないことを固定する。`InstallerScript_BuildsTheMsiNonIncrementally` が、`Build-Installer.ps1` の `--no-incremental` の指定を固定する。
- `PublishConfigurationTests` が、公開設定の各プロパティの値、素の `RuntimeIdentifier`・`SelfContained` が未設定であること、アイコンが `Content` でなく `EmbeddedResource`（`LogicalName` が `AppIconResource.ResourceName` と一致）であること、両プロジェクトの TFM が `net11.0-windows` であること、.NET に連動するパッケージ（`System.Management`・`Microsoft.Extensions.Hosting`・`Microsoft.Extensions.Http`）が 11.x であること、`global.json` が主版 11・`latestFeature`・`allowPrerelease=false` であることを固定する。
- `AppIconResourceTests` が、埋め込みアイコンがアセンブリから読めることと、そのバイト列がリポジトリの `Assets\app.ico` と一致することを固定する。
