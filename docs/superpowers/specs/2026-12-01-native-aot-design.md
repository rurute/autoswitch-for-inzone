# 配布物とメモリを小さくする（Native AOT と Win32 の画面へ移す）

## 目的

配布物とメモリを小さくする（HUMAN が挙げた理由は「サイズとメモリ」）。

いまの v0.1.0 は、使う人から見て大きく、重い。

- ダウンロードする zip が 68 MiB、展開した exe が 165 MiB。そのうちアプリ自身のコードは 0.24 MiB で、残りはすべて .NET のランタイム（WinForms と WPF を含む）。
- トレイに常駐しているだけで、プライベート 87 MiB を使う（ピークは 140 MiB）。

調べた結果（下の「制約」）、重さのほとんどは画面まわり（WinForms・WPF・マネージドの UI Automation）から来ている。大きさのほとんどは、ランタイムを丸ごと同梱する publish の形から来ている。そこで、画面を Win32 で直接作り直し、Native AOT で publish する。

## ゴール / 非ゴール / してはいけないこと

- ゴール: 配布の zip を **3 MiB 以下**、exe を **6 MiB 以下**にする。
- ゴール: 常駐中のプライベートを **20 MiB 以下**にする。タスクバーの残量表示を ON にし、起動して 1 分たったあとの平均で測る。
- ゴール: 使う人から見た振る舞いは変えない。トレイのアイコンとメニュー、設定画面の項目と動き、タスクバーの残量表示、日英の文言、自動起動、設定とログの置き場所、終了コードは、いまのまま。
- ゴール: Core・Hid・Audio と、そのテストには手を入れない（AOT で動くことを確かめ済み。下の「制約」）。
- 非ゴール: 新しい機能。見た目の作り直し（設定画面の配置やアイコンの絵は、いまのものに合わせる）。
- 非ゴール: タスクバーの測り方を変えること（1 秒おきに UI Automation で測るのは、いまのまま）。軽くする工夫は、測って足りなかったときに別の設計で行う。
- 非ゴール: Rust など、ほかの言語への書き直し。
- 非ゴール: x64 以外、コード署名、インストーラ。
- してはいけないこと: 設定ファイル（`config.json`）の形やログの形を変えること。前の版から上げた人の設定と自動起動の登録が、そのまま使えなくなること。
- してはいけないこと: AOT・trim の警告を残したまま出すこと（警告は、動くはずのものが動かないことの印）。
- してはいけないこと: 画面の失敗（描けない、タスクバーが見つからないなど）で、監視と切り替えが止まること（いまの設計と同じ）。

## 決めたこと（HUMAN）

- 目的は**サイズとメモリ**。
- 言語は **C# のまま、Native AOT にする**。Rust（と C++・Go など）と比べ、試作の結果を見てから決めた（下の「検討した案」）。
- 下の「HUMAN に決めてもらうこと」は、すべて**おすすめのとおり**（2026-12-01、「全部おすすめどおりで進めて」）。
  1. ゴールの数字は zip 3 MiB 以下、exe 6 MiB 以下、プライベート 20 MiB 以下（表示 ON）。
  2. 段階 2 のあとで一度出す。ただし、SDK を上げた版は v0.1.1 として別に出た（rurute/autoswitch-for-inzone#10・#11）。作業のブランチは 1 つなので、段階 2〜5 は 1 つの PR にまとめた（下の「実装の記録」）。
  3. 設定画面は `CreateWindowEx` でコントロールを並べ、文言の長さを測って大きさを決める。
  4. ソースからのビルドは、フレームワーク依存のまま残す。

## 制約（調べて分かったこと）

### いまの配布物の中身（v0.1.0、2026-12-01 に Release の zip から調べた）

exe の中に 462 のファイルが入っている（合計 162 MB、圧縮なし）。

| 部分 | 大きさ | 入っている理由 |
|---|---|---|
| .NET の基本ランタイム | 75.7 MB | trim しないので、使わないものも入る |
| WPF | 51.9 MB | `UseWPF`。使い道は `TaskbarProbe.cs` の UI Automation だけ |
| WinForms | 33.8 MB | トレイ、設定画面、オーバーレイ。デザイナー用の `System.Windows.Forms.Design.dll`（6 MB）も入る |
| アプリ自身（5 つの dll） | 0.24 MB | |

### 試作で測ったこと（2026-12-01、`tools/AotProbe`）

`tools/AotProbe` は、製品から画面を除き、監視だけを製品と同じ Core・Hid・Audio で動かす試作。`.github/workflows/aot-probe.yml` が、AOT と JIT（.NET 同梱の単一ファイル）の 2 通りに publish する。メモリは作者の環境で、それぞれ 3 分動かして測った。最初の 1 分は除いた平均。

| | exe | zip | ワーキングセット | プライベート |
|---|---|---|---|---|
| v0.1.0（画面あり、JIT） | 165.2 MiB | 68.2 MiB | 83.4 MiB | 86.8 MiB |
| 試作（画面なし、JIT） | 70.3 MiB | 31.6 MiB | 39.0 MiB | 10.6 MiB |
| 試作（画面なし、AOT） | 3.0 MiB | 1.42 MiB | 18.0 MiB | 6.0 MiB |

- v0.1.0 のメモリは、`Get-Process` で 1 回だけ読んだ値。読んだときのタスクバーの残量表示の ON/OFF は記録していない。
- プライベートを減らしたのは、ほとんどが**画面を外したこと**（−76 MiB）。AOT の分は −4.6 MiB。
- exe と zip を減らしたのは、ほとんどが **AOT**。画面を外すだけでは 70 MiB にとどまる。
- そのため、製品のメモリが軽くなるかどうかは、**画面をどう作るか**で決まる。

### AOT で動くことを確かめたもの

- Core・Hid・Audio は、AOT のアナライザー（`IsAotCompatible`）でも、ILCompiler の publish でも、警告が 0 件。
- 文言のリソース（`.resx` と日本語のサテライト）が、AOT でも英語と日本語の両方で引ける。
- Core Audio の COM（`GeneratedComInterface`。`typeof(T).GUID` を含む）が AOT で動く。再生と録音のデバイスの一覧、既定のデバイスが取れた。
- ドングルとの通信と、監視のループが AOT で動く（3 分の間、止まらずに問い合わせを続けた）。AOT での切り替えそのものは、まだ確かめていない（段階 5 の手動の確かめで見る）。

### 制約

- `System.Drawing.Common`（`Bitmap`・`Graphics`・`Font`・`Icon`）は WindowsDesktop の一部で、WinForms を外すと使えない。`System.Drawing.Primitives`（`Rectangle`・`Point`・`Size`・`Color`）と `Microsoft.Win32.Registry` は基本のランタイムにあるので、そのまま使える。
- いまの描画（`BatteryOverlayRenderer`・`TrayIcons`）と、そのテスト（`GetPixel` で色を確かめる）は `Bitmap` を使っている。
- アプリの DPI の扱いは、WinForms の既定の SystemAware（`ApplicationConfiguration.Initialize`）。オーバーレイと測定だけが、呼ぶ間だけスレッドを Per-Monitor V2 に切り替えている。
- Native AOT の publish には、MSVC のリンカー（Visual Studio の「C++ によるデスクトップ開発」）が要る。GitHub Actions の windows-latest には入っている。手元でソースからビルドする人には、新しい要件になる。
- `global.json` の SDK（10.0.300 の系列）では、ランタイムと ILCompiler が 10.0.11 になる。10.0.11 は GHSA-p3jp-9v83-76w9（Brotli のデコーダー）の対象で、NU1903 が AOT の publish を止める。修正版は 10.0.14 以降（SDK 10.0.114 か 10.0.403 以降）。v0.1.0 の exe も 10.0.11 を同梱している。

## 検討した案

- **A. C# の Native AOT と、Win32 で直接作った画面（採用）**。Core・Hid・Audio とテストを残せる。試作で exe 3 MiB、プライベート 6 MiB（画面なし）。
- B. Rust で全部書き直す: exe とプライベートは、A よりさらに数 MiB 小さくなる見込み。だが Core・Hid・Audio とテストを捨てる。書き直しが重いのは、どちらも画面のほうで、差の割に手間が大きい。
- C. C++ で Win32 を直接: 最も小さいが、メモリ安全を自分で守る必要がある。B と同じく全部書き直し。
- D. C# の JIT のまま、画面だけ Win32 にする: メモリはほぼ A に近い（試作の JIT でプライベート 10.6 MiB）。だが exe は 70 MiB、zip は 31 MiB で、サイズの目的を満たさない。
- E. C# の JIT のまま、単一ファイルを圧縮し、WPF だけ外す: zip はあまり変わらない（いまも zip で圧縮されている）。WinForms が残るので、メモリの目的を満たさない。
- （外した）.NET を同梱しない（フレームワーク依存）: exe は 1 MiB 未満だが、使う人に .NET を入れてもらうことになり、README の「.NET は要らない」が成り立たない。

## 設計

### 1. プロジェクトの形

- `AutoSwitch.App`:
  - `UseWindowsForms` と `UseWPF` を外す。`TargetFramework` は `net10.0-windows`、`OutputType` は `WinExe` のまま。
  - `PublishAot` を `true` にする。ビルドのときから AOT のアナライザーが働く。
  - `app.manifest` を足す。中身は、DPI の扱い（いまと同じ SystemAware）、コモンコントロール v6（ボタンやコンボボックスを Windows 11 の見た目にするため）、対応 OS（Windows 10/11）。
  - Win32 の呼び出しは `LibraryImport`、ウィンドウプロシージャは `UnmanagedCallersOnly` で書く。そのために `AllowUnsafeBlocks` を有効にする（Audio と同じ）。Hid の `DllImport` はそのままにする。
- `AutoSwitch.Core`・`AutoSwitch.Hid`・`AutoSwitch.Audio` に `IsAotCompatible` を付ける。`TreatWarningsAsErrors` と合わせて、AOT の警告が出たらビルドが止まるようにする。コードは変えない。
- `AutoSwitch.App.Tests` も `UseWindowsForms` を外す。

### 2. Win32 の土台（`AutoSwitch.App/Win32/`）

WinForms が受け持っていたことを、次のように置き換える。

| WinForms | 置き換え |
|---|---|
| `Application.Run` / `ExitThread` | 自前のメッセージループ（`GetMessage` → 設定画面の `IsDialogMessage` → `TranslateMessage` → `DispatchMessage`）と、`PostQuitMessage` |
| 隠し `Control` の `BeginInvoke`（監視スレッドから UI スレッドへ渡す） | 隠しウィンドウ 1 つと、`ConcurrentQueue<Action>` と、`PostMessage(WM_APP + n)` |
| `System.Windows.Forms.Timer`（オーバーレイの 300 ms） | 隠しウィンドウの `SetTimer` |
| `Application.ThreadException` | ウィンドウプロシージャの入口で例外を受け止め、いまの `OnThreadException` と同じ経路（`Fatal` → 終了コード 1 → ループを抜ける）へ流す。ネイティブのコードへ例外を投げ返さない |
| `MessageBox.Show` | `MessageBoxW`（同じボタンとアイコン、同じタイトル `AutoSwitch for INZONE`） |

- 隠しウィンドウは、メッセージ専用（`HWND_MESSAGE`）ではなく、見えない普通のトップレベルウィンドウにする。メッセージ専用のウィンドウには、Explorer の再起動を知らせる `TaskbarCreated` や `WM_SETTINGCHANGE` の一斉送信が届かないため。
- ウィンドウクラスの登録、作成、破棄、ウィンドウプロシージャから C# のオブジェクトへのつなぎ（`GWLP_USERDATA` と `GCHandle`）は、この土台にまとめる。トレイ、オーバーレイ、設定画面は、この土台を使う。

### 3. トレイ（`TrayApplicationContext` を置き換える）

- `Shell_NotifyIconW` でアイコンを出す（`NOTIFYICON_VERSION_4`）。コールバックのメッセージは隠しウィンドウで受ける。
- メニューは `CreatePopupMenu` と `AppendMenuW` で作る。項目と順番、`&` のアクセスキー、版の表示（押せない項目）は、いまのまま。
  - 自動起動の項目のチェックと押せる・押せないは、いまの `SyncAutoStartCheck` と同じ規則で、メニューを出す直前に毎回読み直す。
  - メニューを出す前に `SetForegroundWindow` を呼び、出したあとに `WM_NULL` を送る。こうしないと、メニューの外をクリックしても閉じない（Win32 のよく知られた癖）。
- ダブルクリック（`WM_LBUTTONDBLCLK`）で設定画面を開く。
- `TaskbarCreated` を受けたら、アイコンを出し直す（Explorer が再起動したとき。WinForms の `NotifyIcon` がしていたこと）。
- ツールチップは、いまの文言とテスト（`LocalizationTests.TooltipFitsNotifyIconLimit`）の上限を守る。
- 後片付けの順番は、いまの `Release` と同じにする（購読の解除 → 設定画面 → オーバーレイ → 監視の停止 → アイコンとメニュー）。

### 4. 描画（`BatteryOverlayRenderer`・`TrayIcons`）

- `System.Drawing.Common` の代わりに、**GDI+ のフラット API**（`gdiplus.dll` の `Gdip*` 関数）を直接呼ぶ薄い包みを作る。いまの描画は GDI+ の上で動いているので、同じ関数を同じ順に呼べば、ほぼ同じ見た目になる。Direct2D と DirectWrite は COM の呼び出しが多く、見た目の差も出やすいので使わない。
- 描いた結果は、自前の型（例 `PixelImage`。幅、高さ、premultiplied な BGRA のバイト列）で持つ。
  - オーバーレイへは `CreateDIBSection` で HBITMAP にして `UpdateLayeredWindow` に渡す。
  - トレイへは `CreateIconIndirect` で HICON にする。
  - テストは `PixelImage` からピクセルを読む。いまの `GetPixel` の確かめ方（色と許容差）は変えない。
- `IOverlaySurface.ShowAt(Rectangle, Bitmap)` の `Bitmap` を `PixelImage` に替える。`Rectangle` はそのまま。
- GDI+ の初期化（`GdiplusStartup`）と終わり（`GdiplusShutdown`）は、アプリの起動時と終了時に 1 回ずつ。

### 5. タスクバーの残量表示

- `TaskbarOverlayWindow`: `NativeWindow` を、2 の土台で作るウィンドウに替える。拡張スタイル（レイヤード、クリックの素通し、ツールウィンドウ、非アクティブ、最前面）、DPI の切り替え、`WM_SETTINGCHANGE` の通知は、いまのまま。
- `Win32TaskbarProbe` の UI Automation: WPF の `System.Windows.Automation` をやめ、COM の `IUIAutomation` を `GeneratedComInterface` で直接呼ぶ（Audio の `ComInterop.cs` と同じ書き方）。

  | いま（マネージド） | 置き換え（COM） |
  |---|---|
  | `AutomationElement.FromHandle` | `IUIAutomation.ElementFromHandle` |
  | `CacheRequest`（`BoundingRectangle`、`AutomationElementMode.None`） | `CreateCacheRequest`、`AddProperty(UIA_BoundingRectanglePropertyId)`、`put_AutomationElementMode(None)` |
  | `PropertyCondition(ClassName, …)` | `CreatePropertyCondition(UIA_ClassNamePropertyId, VARIANT(BSTR))` |
  | `FindAll(Descendants, …)` | `FindAllBuildCache(TreeScope_Descendants, …)` |
  | `Cached.BoundingRectangle` | `IUIAutomationElement.get_CachedBoundingRectangle` |

  - `CUIAutomation` は 1 回だけ作って使い回す（どのスレッドからでも呼べる）。
  - 測るたびに得た要素と配列は、Audio と同じやり方（`UniqueInstance` で包み、使い終わったらすぐ解放する）で解放する。GC を待たずに COM の参照を手放すため。
  - COM のインターフェイスは、vtable の順に、使わないメソッドも含めて宣言しなければならない。`UIAutomationClient.h` の順番どおりに写す。
- `TaskbarOverlayController`・`TaskbarOverlayPolicy`・`TaskbarBatteryOverlay` の判定と時間の流れは変えない（`System.Threading.Timer` で 1 秒おきに測り、300 ms おきに描く）。

### 6. 設定画面（`SettingsForm` を置き換える）

- Win32 の標準のコントロール（グループボックス、チェックボックス、ラベル、`CBS_DROPDOWNLIST` のコンボボックス、ボタン）で、モードレスのウィンドウとして作る。
- 配置は、いまの画面に合わせる。
  - 上に注意書き（赤字。`WM_CTLCOLORSTATIC` で色を付ける）。
  - 接続時のグループ（チェックボックス、再生、録音）。
  - 切断時のグループ（同じ形）。
  - タスクバーの残量表示のチェックボックス。
  - 右下に「保存」と「キャンセル」。
- 大きさは、文言の長さ（日本語と英語）を `GetTextExtentPoint32` で測って決める（いまの `AutoSize` の代わり）。フォントはシステムのメッセージ用フォント（`SystemParametersInfo(SPI_GETNONCLIENTMETRICS)`）。画面の中央に出す。
- キーボード: Tab で移動する（`WS_TABSTOP` と `IsDialogMessage`）。Esc でキャンセル。Enter では保存しない（いまも既定のボタンはない）。
- 枠は固定、最大化と最小化はなし。タスクバーにボタンが出る（いまの `Form` と同じ）。同時に 1 つだけ開き、2 回目は前面に出すだけ。
- 中身の決め方と保存は、いまの `SettingsFormModel`・`SettingsSaveHandler`・`SettingsFileEditor` をそのまま使う。画面は選んだ結果を渡すだけにする（いまと同じ分担）。

### 7. そのほか

- `Program`: 単一起動の Mutex、設定とログの初期化、致命的なエラーの経路、終了コードは、いまのまま。`ApplicationConfiguration.Initialize`・`Application.*` を、2 の土台に替える。
- `AutoStartRegistration` は `Environment.ProcessPath` を登録する（`Application.ExecutablePath` の代わり。いまも先に `ProcessPath` を使っている）。
- `AppVersion` はアセンブリの属性を読む。AOT でも読めることを、テストと起動ログで確かめる。
- `CoreAudioSession`・`DeviceListProvider`・`MonitorRunner`・`BoundedLog`・`AppPaths` は変えない。

### 8. ビルドと配布

- 前提: `global.json` を、修正版を含む SDK（10.0.4xx の系列など）に上げる（「制約」の脆弱性。別の作業として先に行う）。
- `release.yml`:
  - publish を `-r win-x64 -p:PublishAot=true` に替える（単一ファイルの指定は外す）。
  - 結果に exe が 1 つだけあることを確かめる手順は残す。
  - zip に入れる .NET の表示は、AOT で使ったパックの `LICENSE.TXT` と `THIRD-PARTY-NOTICES.TXT` にする。WindowsDesktop の表示は外す。どのパックから取るかは builder が確かめる。
  - publish の AOT・trim の警告が 0 件でなければ失敗させる。
- `build.yml` と `scripts/Install-TrayApp.ps1`（ソースからビルドする人向け）は、フレームワーク依存の publish のまま残す。C++ の道具が要らないため。WinForms を外すので、要るのは .NET Desktop Runtime ではなく .NET Runtime になる。README の「ソースからビルドする」を直す。
- `tools/AotProbe` と `.github/workflows/aot-probe.yml` は、最後の段階で消す。

## 段階（この順に進める。どの段階のあとでもアプリは動く）

1. **SDK を上げる**（上の「前提」。別の作業）。
2. **WPF を外す**: 5 の UI Automation を COM に替え、`UseWPF` を外す。WinForms は残す。ここでメモリを測る（WPF とマネージドの UI Automation の分がどれだけ減るかが分かる）。単独で出してもよい。
3. **描画を替える**: 4 の GDI+ の包みと `PixelImage`。テストを合わせる。WinForms はまだ残す（`PixelImage` から `Bitmap` へつなぐのは、この段階の間だけ）。
4. **画面を Win32 にする**: 2・3・5（オーバーレイのウィンドウ）・6・7 をまとめて行い、`UseWindowsForms` を外す。自前のメッセージループと WinForms のフォームは混ぜられない（Tab の移動などが壊れる）ので、この段階は分けずに行う。作業のブランチやコミットは分けてよい。
5. **AOT で配る**: 1 の `PublishAot`、8 の `release.yml`・README・運用の手順。メモリと大きさを測り、ゴールを満たすことを確かめる。試作を消す。

## 確かめ方

- 自動: `dotnet test` が通る。AOT の publish で警告が 0 件。exe が 1 つ。
- 大きさ: zip が 3 MiB 以下、exe が 6 MiB 以下（`release.yml` のログと Release の zip）。
- メモリ: 作者の環境で、タスクバーの残量表示を ON にして起動し、1 分たってから 2 分の間、10 秒おきにプライベートとワーキングセットを読む。プライベートの平均が 20 MiB 以下。読み方は次のとおり（段階 2 と 5 の前後でも同じ読み方で測り、記録を残す）。

  ```powershell
  1..12 | ForEach-Object { $p = Get-Process AutoSwitch.App; '{0:F1} {1:F1}' -f ($p.WorkingSet64/1MB), ($p.PrivateMemorySize64/1MB); Start-Sleep 10 }
  ```

- 手動: `docs/manual-test-*.md` をすべてやり直す。画面を作り直すので、特に設定画面、タスクバーの残量表示、英語対応、版の表示、リリースの zip。加えて、次の新しい確かめを手順に足す。
  - Explorer を再起動しても、トレイのアイコンが戻る。
  - 表示倍率 100% と 150% で、設定画面の文字が切れない。トレイのアイコンと残量表示がずれない。
  - 設定画面で Tab・Shift+Tab・Esc・アクセスキー（`&`）が効く。
  - メニューの外をクリックすると、メニューが閉じる。
  - 残量表示とトレイのアイコンの見た目が、いまの版と並べて見分けがつかない（スクリーンショットで比べる）。

## 危ないところ

- **UI Automation の COM の宣言の誤り**: vtable の順番がずれると、別のメソッドを呼んで落ちる。`UIAutomationClient.h` から機械的に写し、段階 2 で、いまの版と同じ位置（アプリのボタンの右端）が測れることを、ログと手動の確かめで比べる。
- **GDI+ の文字の描き方の差**: `Graphics.DrawString` と `GdipDrawString` の引数の対応を誤ると、文字の位置や太さが変わる。段階 3 で、いまの版とスクリーンショットで比べる。
- **設定画面の作り直し**: WinForms が自動でしていたこと（DPI に合わせた拡大、自動の大きさ、キーボードの移動、高コントラスト）を自分で行う。抜けやすいので、上の手動の確かめに挙げた。
- **段階 4 の大きさ**: 分けられないので、レビューとテストが重くなる。作業のコミットは、土台 → トレイ → オーバーレイのウィンドウ → 設定画面 → Program の順に分ける。
- **ソースからのビルド**: AOT の publish には C++ の道具が要る。配る zip は CI で作るので使う人には関係ないが、手元で AOT を試す開発者には要る。README に書く。

## HUMAN に決めてもらうこと

1. **ゴールの数字**: zip 3 MiB 以下、exe 6 MiB 以下、プライベート 20 MiB 以下（表示 ON）でよいか。試作の値（画面なしで 1.4 MiB、3.0 MiB、6.0 MiB）に、画面の分の余裕を見込んだもの。
2. **段階 2 のあとで一度出すか**: WPF を外すだけでメモリが大きく減る見込みなので、AOT を待たずに v0.1.1 などとして出せる。おすすめは「出す」。SDK を上げた版（脆弱性の修正）も兼ねられる。
3. **設定画面の作り方**: 案は 2 つ。
   - おすすめ: `CreateWindowEx` でコントロールを並べ、文言の長さを測って大きさを決める（上の 6）。
   - ダイアログのテンプレート（`DLGTEMPLATE`）をメモリ上で組み立てる。ダイアログ単位で配置するので DPI に強いが、文言の長さで大きさを変えにくい。
4. **ソースからのビルドの形**: フレームワーク依存のまま残すか（おすすめ。C++ の道具が要らない）、AOT にそろえるか。

## 実装の記録（2026-12-01）

設計からの差と、作って分かったこと。

- **段階 1** は、この作業とは別に `main` で済んでいた（rurute/autoswitch-for-inzone#10。`global.json` を 10.0.400 に上げた）。
- **段階 2・3・4・5** は 1 つの PR にした。作業のブランチが 1 つに決まっていて、段階 2 だけを先にマージできなかったため。段階ごとにコミットを分けた。どの段階のコミットでも CI（テスト 485 件）は通った。
- **UI Automation の COM**: `GeneratedComInterface` は使わず、vtable の位置（スロット番号）で直接呼んだ（`TaskbarButtonsAutomation`）。`IUIAutomationElement.get_CachedBoundingRectangle` が 75 番目で、`GeneratedComInterface` だと手前の 72 個のメソッドもすべて宣言しなければならないため。スロット番号は Windows の公式メタデータ（`Microsoft.Windows.SDK.Win32Metadata` の `Windows.Win32.winmd`）から数えた。`CUIAutomation`・キャッシュの頼み・条件は 1 回だけ作って使い回し、測るたびの要素はすぐ Release する。
- **描画**: GDI+ のフラット API の包み（`GdiPlus.cs`）と、描いた結果の型 `PixelImage`（premultiplied な BGRA）。トレイのアイコンの形は `HeadphonesGlyph` に 1 つにまとめた（前は `TrayIcons` と `BatteryOverlayRenderer` に同じものが 2 つあった）。
- **Win32 の土台**: `Win32/` に置いた（`Win32Window`・`MessageLoop`・`MessageWindow`・`UiTimer`・`Dialogs`・`NotifyIcon`）。トレイは `TrayApplication`、設定画面は `SettingsWindow`。トレイのメニューは開くたびに作り直す（自動起動のチェックを、開く直前に読んだ状態で出すため）。
- **設定画面の Tab の順番**: 「保存」→「キャンセル」にした（WinForms 版はボタンを右から並べたため、Tab では「キャンセル」が先だった）。
- **日本語の文言（サテライト）**: AOT の publish では、参照するプロジェクト（Core・Hid）の `ja\*.resources.dll` は exe に取り込まれて出力に残らないが、起動するプロジェクト（App）の分は、exe に取り込まれたうえで出力にも写される（SDK の `Microsoft.NETCore.Native.Publish.targets`）。zip には exe だけを入れ、`scripts/New-ReleaseZip.ps1` が exe の中に各プロジェクトの日本語の文言があることを確かめる。
- **zip の作り方**は `scripts/New-ReleaseZip.ps1` にまとめ、`release.yml` から呼ぶ。タグを打つ前に同じ手順を試せるよう、この PR の間だけ `.github/workflows/release-zip-check.yml` で同じスクリプトを走らせ、PR の最後のコミットで消した。
- **ビルドの時点の確かめ**: Core・Hid・Audio に `IsAotCompatible`、App に AOT・trim・単一ファイルのアナライザーを付けた。`PublishAot` は既定にしない（ソースからのビルドをフレームワーク依存のままにするため）。
- **バックグラウンド GC を止めた**（`ConcurrentGarbageCollection=false`）。止める前は、残量表示 ON のプライベートが約 42 MiB で頭打ちになり、ゴールの 20 MiB を超えた（リークではない。ハンドルと GDI オブジェクトは一定）。止めると 4.4 MiB になった。弊害は、全体の回収（gen2）の間もアプリが止まることだけで、GC ヒープが 1 MiB 前後のこのアプリでは 1 ミリ秒前後と見込む。gen0 の大きさ（`GCgen0size`）は、Native AOT では設定として exe に埋め込む公式の名前が無いので使わない。`scripts/New-ReleaseZip.ps1` が、この設定が exe に入っていることを確かめる。
- **結果**: exe 4.05 MiB、zip 1.87 MiB、AOT・trim の警告 0 件、同梱するランタイムは 10.0.15（CI）。常駐中のプライベートは 4.4 MiB（作者の環境、残量表示 ON）。画面の動きは実機で確かめる（[実機確認記録](../../manual-test-native-aot.md)）。
