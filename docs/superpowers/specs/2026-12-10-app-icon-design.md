# exe とインストーラにアイコンを付ける（Issue #14）

## 目的

exe にアイコンが無いので、「設定 → アプリ」の一覧、スタートメニューのショートカット、エクスプローラーでの exe、setup.exe、設定画面のウィンドウとそのタスクバーのボタンが、Windows の既定のアイコン（空白）になる。一般の人に配るので、見た目の印象を良くする（インストーラの実機確認で HUMAN が気づいた）。

## ゴール / 非ゴール / してはいけないこと

- ゴール: アイコンの `.ico` を 1 つ用意し、exe（`AutoSwitch.App.exe`）に埋め込む。これでアプリ一覧・スタートメニュー・エクスプローラーに出る。
- ゴール: setup.exe にも同じアイコンを付ける。
- ゴール: 設定画面のウィンドウ（タイトルバーと Alt+Tab・タスクバーのボタン）に同じアイコンを付ける。
- ゴール: Native AOT で publish した配布用の exe にもアイコンが入っている。
- 非ゴール: トレイのアイコン（いまのまま、起動時にコードで描く）。タスクバーの残量表示。
- 非ゴール: 絵柄を変えること、新しい絵柄を描くこと。
- 非ゴール: ビルドのたびに `.ico` を作ること。
- してはいけないこと: トレイのアイコンとずれた絵柄にすること。AOT・trim の警告を増やすこと。

## 決めたこと（HUMAN）

- 絵柄: **トレイの「接続中」と同じ**（紫 `#9D7BFF` の角丸のタイルに白いヘッドホン。`TrayIcons` の描画）。
- 作り方: **A. 描画コードから `.ico` を一度作ってリポジトリに置く**。B（ビルドのたびに作る）は、ビルドの途中で GDI+ を使うプログラムを動かすことになり、ビルドの順番と CI が複雑になるわりに、絵柄はめったに変わらない。C（画像編集ソフトで作る）は、描画コードと別に作るのでトレイとずれていく。
- 範囲: 設定画面のウィンドウにも付ける。

## 制約（調べて分かったこと）

- トレイのアイコンは `src/AutoSwitch.App/TrayIcons.cs` が GDI+ で描く。16 単位の方眼に描いた形を `side / 16` 倍して描くので、どの大きさでも同じ絵柄になる。`TrayIcons.Render(HeadsetState, int side)` が `PixelImage`（premultiplied の BGRA）を返す（internal。テストから使っている）。
- `AutoSwitch.App.csproj` には `ApplicationIcon` が無い。`ApplicationManifest`（`app.manifest`）は Win32 のリソースとして AOT の exe にも入っている（`New-ReleaseZip.ps1` が確かめている）。
- 窓は `src/AutoSwitch.App/Win32/Win32Window.cs` が `RegisterClassExW` で窓クラスを登録して作る。いまは `hIcon`・`hIconSm` を設定していない。この基底クラスは設定画面（`SettingsWindow`）とタスクバーの残量表示（`TaskbarOverlayWindow`）が使う。
- `tools/` には動作確認用のコンソールアプリ（`AudioSmoke`、`DongleSmoke`、`LogTimingProbe`）があり、ソリューションの `tools` フォルダに入っている。
- インストーラの定義は `installer/AutoSwitchForInzone.iss`。「アプリ」の一覧のアイコンは `UninstallDisplayIcon={app}\AutoSwitch.App.exe`（exe のアイコン）。
- テストは `tests/AutoSwitch.App.Tests`（xUnit、Windows で走る）。`TrayIconsTests` が 16px の実ピクセルを確かめている。

## 設計

- `.ico` の中身: `TrayIcons.Render(HeadsetState.Connected, size)` で描いた 16・20・24・32・40・48・64・256 px。32 ビットの透過つき（`.ico` は premultiplied でない BGRA なので変換する）。256 px は PNG で入れてよい。置き場所は `src/AutoSwitch.App/app.ico`。
- 作るプログラム: `tools/` に `.ico` を書き出すコンソールアプリを足す（ソリューションの `tools` に入れる）。絵柄を変えたときは、これを動かし直して `.ico` を commit し直す。使い方は README の「開発」の節に一行書く。
- exe: `AutoSwitch.App.csproj` に `ApplicationIcon` を足す。
- 設定画面のウィンドウ: exe に入れたアイコンを読み込んで、設定画面に大小のアイコン（タイトルバー用と Alt+Tab・タスクバー用）を付ける。タスクバーの残量表示の窓は対象外（見た目を変えない）。
- setup.exe: `.iss` に `SetupIconFile` を足し、`src/AutoSwitch.App/app.ico` を指す。
- テスト: commit した `app.ico` が上の大きさをすべて持ち、各大きさの絵が `TrayIcons.Render(Connected, size)` と（GDI+ の環境の差を許す範囲で）一致することを確かめる。絵柄の描画を変えて `.ico` を作り直し忘れたときに落ちる。

## 確かめ方

- テスト（上）が通る。
- `New-ReleaseZip.ps1` で AOT の exe を作り、エクスプローラーで exe にアイコンが出る。手元で setup.exe を作ってインストールし、スタートメニュー・「アプリ」の一覧・設定画面（タイトルバーと Alt+Tab・タスクバー）にアイコンが出る。setup.exe 自体にもアイコンが出る。
- トレイのアイコンが変わっていない（接続・切断・不明）。

## Builder に任せること

- 作るプログラムの名前と、`TrayIcons.Render` の使い方（App を参照して `InternalsVisibleTo` を足すなど）。
- `.ico` の書き方の細部（256 px を PNG にするか）。
- 設定画面へのアイコンの付け方（窓クラスの `hIcon`・`hIconSm` か `WM_SETICON` か）と、exe の中のアイコンの読み込み方（リソースの ID を確かめて `LoadImageW` など）。
- テストで許す差の大きさ。
- AOT の exe にアイコンが入っていることを `New-ReleaseZip.ps1` でも確かめるか（足すなら、manifest の確かめと同じく失敗させる）。

## レビューの記録

| 回 | run directory | 対象 HEAD | 比較元 | verdict | 採用 |
|---|---|---|---|---|---|
| 1 | `20261210-111017-spec` | `08dbea0` | なし（新しい文書） | APPROVE | 採用（ゲート 0・A〜D を満たす。MCP サーバ 0 件、起動ログ clean） |

- 直した D / S / H: なし。
- 残る限界: レビュアは会話の原文を読んでいない（HUMAN の決定の列挙に漏れがありうる）。生成した `.ico`、ビルドした exe、インストーラ、画面の見た目は確かめていない。テストで許す差の大きさは実装のレビューで見る。APPROVE は文書が要求源と整合するという判定であって、実装済み・テスト済み・HUMAN の承認のどれでもない。
- HUMAN の工程承認: 「承認します、計画に進めて」（2026-12-10、HEAD `b586ba6`）。
