# インストーラ（setup.exe）で配る

## 目的

PC に詳しくない一般の人でも「落として、ダブルクリックして、次へを押せば使える」ようにする。いまの zip 版は、展開先を自分で決める、ブロック解除か SmartScreen を越える、自動起動をトレイメニューで自分で ON にする、更新では exe を手で差し替える、アンインストールは 4 手順で Run キーの消し忘れもありうる、という流れで、PC に詳しい人には難しくないが一般の人には敷居が高い（HUMAN）。

## ゴール / 非ゴール / してはいけないこと

- ゴール: Release に、zip と並べてユーザー単位のインストーラ `AutoSwitchForInzone-<版>-win-x64-setup.exe` と、その `.sha256` を付ける。タグの push で GitHub Actions が作る（いまの `release.yml` に足す）。
- ゴール: 管理者権限なしでインストールでき、スタートメニューから起動でき、「設定 → アプリ」からアンインストールできる。
- ゴール: インストール中に「Windows 起動時に開始」を選べる（新規インストールでは最初から ON）。完了画面から起動できる。
- ゴール: 新しい setup.exe を上から実行すれば更新になる。設定とログは残る。
- ゴール: アンインストールで exe と自動起動の登録（Run キーの値）を消す。設定とログ（`%LOCALAPPDATA%\AutoSwitchForInzone`）を消すかは、その場でユーザーに聞く。
- ゴール: README（英語・日本語）の「インストール」「更新」「アンインストール」を、setup.exe を主、zip を「インストールしないで使いたい人向け」として書き直す。
- 非ゴール: コード署名、SmartScreen を出さないこと（インストーラにしても出る。署名か Microsoft Store は別に検討する）。
- 非ゴール: Microsoft Store（MSIX）、winget、自動更新・更新の通知、MSI、全ユーザー向け（管理者）インストール、デスクトップのショートカット、x64 以外。
- 非ゴール: zip 版から setup.exe へ移る人への案内と、そのための作り（まだ zip 版を入れている利用者はいないとみなす）。
- 非ゴール: アプリ（`src/`）のコードの変更。
- 非ゴール: 版を上げること、タグを打つこと、Release を公開すること（いつもどおり別の PR と HUMAN の手で行う）。
- してはいけないこと: 管理者権限を求めること。起動中のアプリを強制終了すること。ユーザーに聞かずに設定とログを消すこと。zip を配るのをやめること。

## 決めたこと（HUMAN）

- 配り方: **A. ユーザー単位のインストーラ（Inno Setup）**。B. Microsoft Store（MSIX）は、署名・SmartScreen・更新を Store が引き受けるが、MSIX では HKCU Run の自動起動が使えず StartupTask への作り替えと審査が要る。C. 自動更新つき（Velopack など）は依存が増え、SmartScreen も残り、いまの更新頻度では割に合わない。winget は一般の人が使わないので外した。
- 使ってもらう相手: 一般の人（PC に詳しくない人）。
- zip は上級者向けに残す。
- zip 版から移る人: **考えない**。まだ誰もインストールしていないとみなす（Codex の 2 回目のレビューで移行の案内の不備が続けて出たときの HUMAN の判断）。
- アンインストール時の設定とログ: **聞く**（「設定とログも削除しますか？」）。既定の答えは「いいえ」（残す）。サイレントアンインストールでは残す。
- 以下は Claude が提案し、HUMAN が異を唱えなかったもの:
  - 入れる場所: `%LOCALAPPDATA%\Programs\AutoSwitchForInzone`（Inno Setup のユーザー単位の既定 `{userpf}` の下）。
  - スタートメニューにショートカットを作る。デスクトップには作らない。
  - インストーラの言語は Windows の表示言語に合わせる（日本語なら日本語、それ以外は英語）。言語を選ぶ画面は出さない。
  - ライセンス（`LICENSE`）を表示する画面を出す。
  - 更新のとき、アプリが起動中なら「終了してください」と出して待つ。

## 制約（調べて分かったこと）

- 自動起動はアプリが `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` の値 `AutoSwitchForInzone` に `"<exe のパス>"`（引用符つき、引数なし）を書く方式（`src/AutoSwitch.App/AutoStartRegistration.cs`）。トレイメニューのチェックは値の**有無だけ**を見る。インストーラが同じ値名・同じ書式で書けば、アプリのコードを変えずにチェックに反映される。
- 二重起動防止の Mutex は `Local\AutoSwitchForInzone.SingleInstance`（`src/AutoSwitch.App/Program.cs`）。Inno Setup の `AppMutex` で起動中を判定できる。
- 設定とログは exe の場所に関係なく `%LOCALAPPDATA%\AutoSwitchForInzone`（`AppPaths.cs`）。インストール先（`...\Programs\AutoSwitchForInzone`）とは別のフォルダ。
- 配る exe は `scripts/New-ReleaseZip.ps1` が Native AOT で publish した単一の `AutoSwitch.App.exe`（.NET のランタイム不要）。zip にはほかに `LICENSE`、`dotnet-LICENSE.txt`、`dotnet-THIRD-PARTY-NOTICES.txt` が入る。
- いまのリポジトリには `.ico` が無い（トレイのアイコンはコードで描いている）。exe にもアイコンのリソースは埋め込まれていない。
- `release.yml` は windows-latest で動き、zip と `.sha256`（`<小文字の 16 進> *<ファイル名>`、LF、BOM なし）を作って下書きの Release に付ける。
- `scripts/Install-TrayApp.ps1`（ソースからビルドする人向け）は `%LOCALAPPDATA%\AutoSwitchForInzone\bin` に入れる。インストーラとは別の場所になる。
- 作者の PC には zip 版が `%LOCALAPPDATA%\AutoSwitchForInzone\bin` に入っていて、Run キーはそこを指している（作者は自分で移る。案内は書かない）。

## 検討した案

- **A. Inno Setup のユーザー単位のインストーラ（採用）**: 作業が小さく、一般の人に見慣れた「次へ → 完了」の流れになる。Japanese の翻訳が Inno Setup に同梱されている。
- B. Microsoft Store（MSIX）: 一般の人には一番やさしいが、自動起動の作り替え・審査・ストアの登録が要り、作業が大きい。SmartScreen の対策として後で検討する。
- C. Velopack などの自動更新つきインストーラ: 依存が増え、署名しないと SmartScreen は残る。
- （外した）winget: 一般の人は使わない。

## 設計

### 成果物とファイル

- `installer/AutoSwitchForInzone.iss`: Inno Setup のスクリプト。版、入れるファイルのフォルダ、出力先はコマンドラインの `/D` で渡す。
- `scripts/New-ReleaseInstaller.ps1`: `New-ReleaseZip.ps1` が zip に詰める前にそろえたフォルダ（`<OutputDirectory>\stage`。exe と 3 つのライセンスの表示が入っている。`publish` フォルダにはライセンスの表示が無いので使わない）を入力に、`ISCC.exe` で setup.exe を作る。作った setup.exe のパスを出力する。失敗したら例外で止まる。
- `release.yml`: zip の段の後に「setup.exe を作る」「setup.exe の SHA256 を作る」を足し、下書きの Release に zip・setup.exe と、それぞれの `.sha256` の 4 つを付ける。setup.exe を作れなければ Release を作らない。
- 出力の名前: `AutoSwitchForInzone-<版>-win-x64-setup.exe`。

### インストーラの動き

- `PrivilegesRequired=lowest`。管理者権限を求めない。
- `AppId` は固定の GUID（一度決めたら変えない。更新とアンインストールの識別に使われる）。
- 入れるもの: `AutoSwitch.App.exe`、`LICENSE`、`dotnet-LICENSE.txt`、`dotnet-THIRD-PARTY-NOTICES.txt`。
- 画面の流れ: ライセンス → 追加のタスク（「Windows 起動時に開始」）→ インストール → 完了（「AutoSwitch for INZONE を起動する」、既定で ON）。インストール先の選択画面とスタートメニューのフォルダの選択画面は出さない（一般の人に聞くことを減らす）。
- 言語: English と Japanese。表示言語で選び、選ぶ画面は出さない。独自の文言（タスク名、アンインストール時の質問など）も両方の言語で書く。
- スタートメニュー: `AutoSwitch for INZONE` のショートカット（exe を指す）。
- 「アプリ」の一覧に出る名前は `AutoSwitch for INZONE`、発行元は `rurute`、版は `<版>`、アイコンは exe。

### 自動起動（Run キー）

- チェックボックス「Windows 起動時に開始」の最初の状態: 新規インストールでは ON。更新（同じ `AppId` が入っている）では、いまの Run キーに値 `AutoSwitchForInzone` があれば ON、無ければ OFF（トレイメニューで後から切り替えた状態を尊重する）。
- ON で進めたら、値 `AutoSwitchForInzone` に `"<インストール先>\AutoSwitch.App.exe"` を書く（既にあれば上書き。zip 版の古いパスもこれで新しい場所を指す）。
- OFF で進めたら、値 `AutoSwitchForInzone` を消す（古いパスを指したまま残さない）。
- アンインストールでは値を消す。

### 起動中のアプリ

- インストール（更新）とアンインストールの開始時に、`AppMutex=Local\AutoSwitchForInzone.SingleInstance` で起動中を判定し、起動中なら「トレイメニューの『終了』で終了してから続けてください」と出して待つ（再試行・中止を選べる）。強制終了はしない。Restart Manager による自動終了（`CloseApplications`）も使わない。
- 完了画面から起動するアプリは、インストーラと同じユーザー権限（昇格なし）で動く。

### アンインストール

1. 起動中なら上の「起動中のアプリ」に従う。
2. exe・ライセンスの表示・ショートカット・Run キーの値を消す。
3. 「設定とログ（`%LOCALAPPDATA%\AutoSwitchForInzone`）も削除しますか？」と聞く。既定は「いいえ」。サイレントアンインストールでは聞かずに残す。
4. 「はい」なら、アプリが作るものだけを消す: `config.json`、`config.json.tmp`（保存の途中で残ったもの）、`logs\` フォルダ。そのうえで `%LOCALAPPDATA%\AutoSwitchForInzone` が空なら消す。**フォルダごとは消さない**（Claude の判断）。このフォルダには zip 版の展開先の例や `Install-TrayApp.ps1` の入れ先である `bin\` がありうるので、setup.exe 版を消しただけで別の exe まで消してはいけない。消せないファイルがあっても止まらず、残ったものはそのままにする。

### SmartScreen

- setup.exe は署名しないので、ダウンロードして開くと「Windows によって PC が保護されました」が出ることがある（ファイルの評判、ダウンロードのしかた、Windows のセキュリティ設定で変わる）。README には、出たときの「詳細情報 → 実行」を zip と同じように書く。インストールされた exe には Mark of the Web が付かない見込みなので、起動時には出ないと見ているが、保証はしない（実機で記録する）。

### ドキュメント

- README.md / README.ja.md: 「インストール」を setup.exe の手順を主に書き直す。zip は「インストールしないで使う」として残す。「更新」「アンインストール」も setup.exe を主に書く。
- `docs/release.md`: 下書きの確かめに setup.exe の項目（SHA256、インストール、起動、アンインストール）を足す。workflow が止まる条件の表に setup.exe の段を足す。
- `docs/manual-test-installer.md`: 実機で確かめる項目（下の「確かめ方」）を書く。

## 確かめ方

自動テストはしない（インストーラの動きは実機でしか見られない）。`New-ReleaseInstaller.ps1` を手元か Actions で動かし、`docs/manual-test-installer.md` に沿って実機で確かめる:

- 新規インストール（日本語の Windows）: 管理者権限を求めない。ライセンス → タスク → 完了の流れ。完了画面から起動し、初回の設定画面が開く。Run キーが新しいパスを指す。トレイメニューの「Windows 起動時に開始」にチェックが付いている。スタートメニューから起動できる。「アプリ」の一覧に出る。
- 自動起動を OFF でインストール: Run キーの値が無い。
- 更新: アプリ起動中に新しい setup.exe を実行すると終了を求められる。終了して続けると、設定がそのまま残る。トレイで自動起動を OFF にしてから更新すると、チェックボックスが OFF で始まる。
- アンインストール: 「いいえ」で設定とログが残る。「はい」で `config.json` と `logs\` が消える。`%LOCALAPPDATA%\AutoSwitchForInzone\bin` に別の exe があるときは、それは残る（フォルダも残る）。どちらでも exe・ショートカット・Run キーの値が消える。
- 英語の表示言語（できれば）: 画面と独自の文言が英語になる。
- SmartScreen: 出るか出ないかは合否の条件にしない（評判、ダウンロードのしかた、Windows のセキュリティ設定で変わる）。setup.exe とインストール後の exe のそれぞれで、出たか、「詳細情報 → 実行」で進めたかを、ダウンロードのしかた（ブラウザ・`gh` など）とあわせて記録する。

## Builder に任せること

- Inno Setup の版と、windows-latest での入手方法（ランナーに入っていればそれを使う。無ければ版を固定して入れる）。
- `.iss` の細かい書き方（`[Code]` の Pascal で書く部分、独自の文言の置き方）。
- `AppId` の GUID の値。
- `UsePreviousTasks=no` にして、自動起動のチェックボックスの初期状態は上の「自動起動」の規則だけで決める（Inno Setup が前回の選択を覚える働きと食い違わないように）（Claude の判断）。
- 古い版での上書き（ダウングレード）は止めない（Inno Setup の既定のまま）（Claude の判断）。
- `VersionInfoVersion` には版の数字の部分（`-` より前）だけを渡す（Claude の判断）。
- setup.exe のアイコン（`.ico` が無いので、Inno Setup の既定のままでよい。アイコンを作るのは別の話）。

## レビューの記録

Codex（`codex exec`、read-only、MCP サーバは 0 件、起動ログの確認は 3 回とも clean）による独立レビュー。GitHub の Issue は無く、要求源は brainstorming での HUMAN の決定（Claude Code が列挙したもので、漏れがありうる）。

| 回 | run directory | 対象 HEAD | 比較元 | verdict | 採用 |
|---|---|---|---|---|---|
| 1 | `20261209-222058-spec` | `d153990` | なし（新しい文書） | CHANGES_REQUESTED | 採用（ゲート 0・A〜D を満たす） |
| 2 | `20261209-222317-spec` | `30f6a25` | `d153990` | CHANGES_REQUESTED | 採用（同上） |
| 3 | `20261209-222620-spec` | `7a27ac2` | `30f6a25` | APPROVE | 採用（同上） |

- 直した D:
  - F1: インストーラの入力を、ライセンスの表示がそろった `stage` フォルダに改めた（publish のフォルダには無い）。
  - F2: SmartScreen が出るか出ないかを合否の条件から外し、出たかどうかを記録する形にした。
  - F3: zip 版から移るときの「古いフォルダを消す」案内が設定とログを消しうる点を直した。
  - F4: 移行の案内がインストール先と重なると新しい exe を消しうる点。同じ箇所に続けて D が出たので HUMAN に報告し、HUMAN の判断（まだ利用者がいないので既存ユーザーは考えない）で移行の案内ごと外した。
- S / H: なし。
- 残る限界: レビュアは会話の原文を読んでいない（HUMAN の決定の列挙に漏れがありうる）。作者の PC の状態、ビルドした exe のリソース、インストーラ・SmartScreen・Mark of the Web の実際の動きは確かめていない。APPROVE は文書が要求源と整合するという判定であって、実装済み・テスト済み・HUMAN の承認のどれでもない。
- HUMAN の工程承認: 「承認します、計画に進めて」（2026-12-09、HEAD `62a5c5a`）。
