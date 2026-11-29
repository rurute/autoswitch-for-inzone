# ビルド済みの zip を付けて GitHub の Release を作る（Issue #3）

## 目的

.NET 10 SDK がなくても使えるようにする。いまは clone して SDK でビルドするしかなく（`scripts/Install-TrayApp.ps1` がその場で `dotnet publish` する）、公開版の読者にとって敷居が高い。読み手は「ビルドはしない、落として使いたい」人である。

## ゴール / 非ゴール / してはいけないこと

- ゴール: タグ `v<バージョン>` を push すると、GitHub Actions が zip を作り、Release の**下書き**に付ける。
- ゴール: zip は、.NET を入れていない Windows 11（x64）で、展開して exe を起動するだけで動く。
- ゴール: Release の本文は、版ごとに手で書いたリリースノート（使う人向けの言葉）。
- ゴール: README の「必要なもの」と「インストール」を、zip を使う人向けとビルドする人（SDK が要る）向けに分けて書き直す。SmartScreen の警告の越え方を書く。
- ゴール: 最初の版 `v0.1.0` のリリースノートを書く。
- 非ゴール: インストーラ（Inno Setup）、winget への登録（Issue のコメントで外した。必要になったら別の Issue）。
- 非ゴール: コード署名（SignPath Foundation の OSS 枠、Azure Trusted Signing などは別の Issue で検討する）。
- 非ゴール: 自動更新・更新の通知。
- 非ゴール: x64 以外（arm64 など）。
- 非ゴール: タグを打つこと、Release を公開すること自体（この PR のマージ後、HUMAN が確かめてから行う）。
- してはいけないこと: タグと exe のバージョンが食い違った zip を出すこと。テストが落ちた版を出すこと。Release を自動で公開すること。

## 決めたこと（HUMAN）

- 作り方: **GitHub Actions**（Issue のコメントの案）。手作業だと手元の環境の違いが成果物に混ざるため。
- ランタイム: **自己完結の単一ファイル**（`-r win-x64 --self-contained -p:PublishSingleFile=true`）。trim はしない（WinForms と、UI Automation のための WPF を使っているため）（Issue のコメントの案）。
- 配置先: **配置用のスクリプトは zip に入れない**。「好きな場所に展開して exe を起動する」と README に書く。展開した場所を後から動かすと自動起動の登録先がずれることも書く（Issue のコメントの案）。
- SmartScreen: 当面は README に「詳細情報 → 実行」の手順を書く（Issue のコメントの案）。
- リリースノート: **B. 手書き**。版ごとに `docs/release-notes/v<バージョン>.md` を書き、workflow がそれを Release の本文にする。読み手はビルドしない利用者なので、PR のタイトルからの自動生成（開発者向けの粒度）では伝わらない。
- workflow: **A. タグ専用の `release.yml` を新しく作る**。`build.yml`（ブランチを試すための、ランタイムを同梱しない手動ビルド）とは目的が違い、`contents: write` の権限もこの workflow だけに付けられる。
- 以下は Claude が提案し、HUMAN が「A で進めて」で了承したもの:
  - Release は**下書き**で作る。公開の前に、Release に付いた zip を落として実機で試せるようにするため。公開は HUMAN が行う。
  - zip の中身は、exe 1 つ（ネイティブ DLL も中に入れる）、`LICENSE`、.NET ランタイムの第三者ライセンスの表示。pdb は入れない。
  - リリースノートは英語と日本語を 1 つのファイルに書く（英語が先。README と同じ順）。
  - 最初の版は `v0.1.0`。これまでの機能をまとめて書く。
  - `scripts/Install-TrayApp.ps1` は、ソースからビルドする人向けに残す（ランタイムを同梱しない、いまのまま）。

## 制約（調べて分かったこと）

- 試しに自己完結の単一ファイルで publish した（2026-11-29、手元の SDK 10.0.300、ランタイム 10.0.8）:
  - exe は 157MB、zip にすると 66MB。フレームワーク依存なら 1MB 未満。
  - 日本語のサテライト（`ja\*.resources.dll`）は exe の中に入り、`ja\` フォルダは出ない。
  - WPF のネイティブ DLL 5 つ（`D3DCompiler_47_cor3.dll`、`PenImc_cor3.dll`、`PresentationNative_cor3.dll`、`vcruntime140_cor3.dll`、`wpfgfx_cor3.dll`）が exe の横に出る。exe 1 つにするには `IncludeNativeLibrariesForSelfExtract=true` が要る（起動時に一時フォルダへ展開される）。
  - pdb が 4 つ出る（zip には入れない）。
- 設定とログは exe の場所に関係なく `%LOCALAPPDATA%\AutoSwitchForInzone` に置かれる（`AppPaths.cs`）。自動起動は `Environment.ProcessPath` を Run キーに登録する（`Program.cs:90`）。exe をどこに置いても動くが、置き場所を変えたら自動起動を付け直す必要がある（手順は `docs/operations-minimal-csharp.md` の移動の節）。
- バージョン番号の元は `Directory.Build.props` の `<Version>`（いまは `0.1.0`）。起動ログとトレイメニューに出る。タグはまだ 1 つもない。
- ダウンロードした zip を Windows の機能で展開すると、展開したファイルにも「インターネットから来た」印（Mark of the Web）が付き、exe を開くと SmartScreen の警告が出る。zip のプロパティで「許可する」にしてから展開すれば出ない。
- .NET ランタイムのライセンスと第三者の表示は、自己完結の publish で復元したランタイムパック（Windows の NuGet キャッシュ `%USERPROFILE%\.nuget\packages` の下。WSL のホームではない）にある（`microsoft.netcore.app.runtime.win-x64` の `LICENSE.TXT`・`THIRD-PARTY-NOTICES.TXT`、`microsoft.windowsdesktop.app.runtime.win-x64` の `LICENSE`）。
- CI（`ci.yml`）と `build.yml` は windows-latest、SDK は `global.json`（10.0.300、latestPatch）。

## 検討した案

- workflow:
  - **A. タグ専用の `release.yml`（採用）**。
  - B. `build.yml` にタグのトリガーを足す: 条件分岐が増え、ランタイムを同梱するかの分岐と書き込み権限が試しのビルドにも及ぶ。
  - C. 手元のスクリプトで作って `gh release` で上げる: 手元の環境の違いが成果物に混ざる。Issue の方針と合わない。
- リリースノート:
  - **B. 手書き（採用）**。
  - A. GitHub の自動生成: 手間はないが、PR のタイトル（開発者向け）が並ぶ。

## 設計

### 1. `release.yml`

- トリガー: `push` の `tags: ['v*']`。権限は `contents: write`。runs-on は windows-latest。SDK は `global.json`。
- 順に行い、どれかが失敗したら Release を作らない:
  0. **タグの確かめ**: タグのコミットが `origin/main` に含まれる（下の「Claude の判断」）。含まれなければ失敗する。
  1. **版の確かめ**: タグ名から `v` を外したものが、`Directory.Build.props` の `<Version>` と一致する。違えば失敗する（どちらの値だったかをログに出す）。
  - 0 と 1 は、タグ名（と確かめるコミット）を引数に取るスクリプト（`scripts/` に置く。名前は builder に任せる）にまとめ、workflow はそれを呼ぶ。workflow の外でも、一致・食い違い・`main` に無いコミットを渡して振る舞いを確かめられるようにするため（下の「確かめ方」）。
  2. **リリースノートの確かめ**: `docs/release-notes/v<バージョン>.md` がある。無ければ失敗する。
  3. **テスト**: `dotnet test --solution AutoSwitchForInzone.sln -c Release`（CI と同じ）。
  4. **publish**: `src/AutoSwitch.App/AutoSwitch.App.csproj` を `-c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`。結果に exe が 1 つだけあり、ほかの dll が無いことを確かめる。
  5. **zip**: 名前は `AutoSwitchForInzone-<バージョン>-win-x64.zip`。中身はフォルダを挟まず、直下に `AutoSwitch.App.exe`、`LICENSE`、.NET の表示（下記）。pdb は入れない。
  6. **SHA256**: zip の SHA256 を `AutoSwitchForInzone-<バージョン>-win-x64.zip.sha256`（`<16進> *<ファイル名>` の 1 行）にして一緒に付ける。
  7. **Release の下書き**: タイトルは `AutoSwitch for INZONE <バージョン>`。本文はリリースノートのファイル。zip と sha256 を付ける。下書き（`--draft`）で作り、公開しない。同じタグの Release が既にあれば失敗する（上書きしない）。
- .NET の表示: ランタイムパックの `LICENSE.TXT`・`THIRD-PARTY-NOTICES.TXT`（NETCore）と `LICENSE`（WindowsDesktop）を zip に入れる。名前の付け方（例: `dotnet-LICENSE.txt`）と、パックの場所の見つけ方は builder に任せる。手で写したものを repo に置くのではなく、そのビルドで使ったパックから取る。

### 2. リリースノート

- 置き場所: `docs/release-notes/v<バージョン>.md`。英語の節、日本語の節の順。
- 書くこと: その版で使う人から見て何が変わったか（入ったこと・直したこと・気を付けること）。前の版から上げる人への注意（あれば）。動作の条件（Windows 11 x64、INZONE Buds のドングル）。SmartScreen の警告が出ること（README の該当の節へのリンク）。
- 書かないこと: Issue や PR の番号の羅列、内部の作り。
- `v0.1.0`: 最初の版なので、これまでの機能（接続・切断での再生・録音の切り替え、設定画面、自動起動、タスクバーの残量表示、英語と日本語の表示）をまとめて書く。

### 3. README（`README.md` と `README.ja.md` の両方）

- 「必要なもの」: zip を使う人は Windows 11（x64）と INZONE Buds のドングルだけ。.NET は要らない。.NET 10 SDK はソースからビルドする人だけが要る、と分ける。
- 「インストール」: Release から zip を落とす → （任意）zip のプロパティで「許可する」→ 好きな場所に展開する → exe を起動する。初回の設定画面・自動起動の ON の手順は今のまま。SmartScreen の警告が出たら「詳細情報 → 実行」。署名していない理由と、zip の SHA256 の確かめ方（`Get-FileHash`）を短く書く。
- 展開した場所を後で動かすと自動起動の登録先がずれること、動かすときの手順（運用文書の移動の節へのリンク）を書く。
- 上げるとき: トレイメニューで終了 → exe を新しいものに置き換える → 起動する。設定とログは `%LOCALAPPDATA%\AutoSwitchForInzone` に残る。
- 「ソースからビルドする」: いまの `Install-TrayApp.ps1` の手順をここに移す（SDK が要る、ランタイムは同梱しない）。
- 「アンインストール」: 展開したフォルダも消す、を足す。
- 「開発」: `release.yml` と、リリースの手順（`<Version>` を上げる → リリースノートを書く → マージ → タグを打つ → 下書きを確かめて公開する）を書く。

### 4. 手順書

- `docs/release.md`（日本語）に、リリースの手順を書く: `<Version>` とリリースノートを同じ PR で直す → マージ → `main` でタグ `v<バージョン>` を打って push → workflow の完了を待つ → 下書きの zip を落として、.NET の無い環境（または入っていても）で起動を確かめる → 公開する。失敗したときのやり直し（タグを消して打ち直す、下書きを消す）。

## 確かめ方

- 自動のテストにできる部分は少ない（workflow と zip）。workflow の中の確かめ（版・ノート・exe 1 つ）が、出してはいけないものを止める。
- **タグの確かめ・版の確かめ（0 と 1）**: スクリプトを手元で直接呼んで確かめる。(a) `v` + `<Version>` で、`main` に含まれるコミット → 通る。(b) `<Version>` と食い違うタグ → 失敗し、両方の値を出す。(c) `main` に含まれないコミット（このブランチの先頭など）→ 失敗する。期待はこの spec の 0 と 1 の定めから決まる。
- **workflow の 2〜6（ノート・テスト・publish・zip・sha256）**: この PR の中で、試しのための一時的なコミットを足して GitHub Actions で動かす。その一時的なコミットでは、トリガーをこのブランチへの push に変え、タグ名の代わりに `v` + `<Version>` を使い、0（タグの確かめ）と 7（Release の作成）を飛ばす。本物の `v*` タグは打たず、Release も作らない。できた zip と sha256 は workflow の artifact で受け取る。確かめたら、その一時的なコミットを戻すコミットを足し、PR の最終の `release.yml` がタグの push だけで動き、0〜7 をすべて行う形に戻っていることを差分で確かめる。
- **7（Release の下書きの作成）**: マージ前には動かさない。マージ後の本番のタグで初めて動く。下書きで作るので、失敗しても、出来が悪くても公開されない。やり直しの手順は `docs/release.md` に書く。この限界は PR に書く。
- 実機（`docs/manual-test-release-zip.md`）: 試しのビルドの zip を落として展開し、起動して、日本語の表示・接続と切断での切り替え・設定画面・自動起動の ON/OFF（登録先が展開した場所の exe になる）を見る。SmartScreen の警告の出方（ブラウザで落として展開したとき）を見る。.NET の無い環境での確認は、用意できれば行う（できなければ限界として書く）。
- マージ後の本番（`v0.1.0` のタグ）は、HUMAN の確認を取ってから打つ。下書きの zip を確かめて、HUMAN が公開する。

## Claude の判断（builder check を受けて決めたもの）

- タグの形: `<Version>` と完全に一致すればよい（`v0.2.0-rc1` のような版も、`<Version>` が `0.2.0-rc1` なら通る）。プレリリースの印を Release に付けるかなどの区別はしない。
- タグのコミットが `main` に含まれることを確かめる（版の確かめの前）。マージしていないブランチから出さないため。含まれなければ失敗する。

## builder に任せること

- `release.yml` の書き方（PowerShell か bash か、Release の作成に `gh` を使うか action を使うか）。
- `<Version>` の読み取り方（MSBuild の `-getProperty:Version` など）。
- .NET の表示のファイル名と、ランタイムパックの見つけ方。
- 試しに動かすやり方（上の条件のうえで）。
- README の文面と節の並び。

## レビューの記録

- 1 回目: run `20261129-113703-spec`、対象 HEAD `553582a`、比較元なし（新しい文書）、verdict CHANGES_REQUESTED、採用（採用ゲート 0・A〜D を満たす。MCP 起動ログ clean）。
  - F1（D）: `main` に含まれるかの確かめが必須のため、マージ前の試しがその確かめで止まり、版の確かめまで届かない → タグと版の確かめをタグ名を引数に取るスクリプトにまとめて手元で直接確かめ、workflow の 2〜6 は一時的なコミット（ブランチへの push、`v` + `<Version>`、0 と 7 を飛ばす）で試して戻す、と書いた。Release の下書きの作成はマージ後の本番で初めて動くことを限界として書いた。
  - 評価できなかった資料として、Issue の本文が渡っていない（取得の誤りでコメントだけだった）こと、ランタイムパックを WSL のホームで探して見つからなかったことが挙がった → 2 回目で Issue の本文を足し、spec にランタイムパックの場所（Windows の NuGet キャッシュ）を書いた。
- 2 回目: run `20261129-114051-spec`、対象 HEAD `4b5c149`、比較元 `553582a`、verdict APPROVE、採用（採用ゲート 0・A〜D を満たす。MCP 起動ログ clean）。F1 は addressed。新しい指摘なし。
- S / H: なし。
- 残る限界: レビュアは publish の試し（サイズ、サテライト、ネイティブ DLL）を再現していない。SmartScreen と .NET の無い環境での起動は確かめていない。第三者の表示の全文は読んでいない。HUMAN の決定は Claude Code が列挙したもので、漏れがありうる。リモートのタグは、レビューの後に Claude Code が `git ls-remote --tags` で 0 件と確かめた。
- APPROVE は文書が要求源に整合しているというレビュアの判定であり、実装済み・テスト成功・HUMAN の承認のどれでもない。
- HUMAN の工程承認: 「承認」（2026-11-29、HEAD `af948fe`）
