# インストーラ（setup.exe）の実機確認

- 対象 spec: [`superpowers/specs/2026-12-09-installer-design.md`](superpowers/specs/2026-12-09-installer-design.md)「確かめ方」の実機
- 記録方針: シリアル番号・ユーザー名・エンドポイント ID の GUID など、個人・端末固有の値はマスクする（ユーザー名を含むパスは `%LOCALAPPDATA%` などの形で書く）。結果の欄は確認したときに埋める。

## 対象の setup.exe

マージ前の試しの run（ブランチの push で動かした一時的な workflow）が artifact として作った `AutoSwitchForInzone-<版>-win-x64-setup.exe`。試しの run の ID と、ビルドしたコミット（7 文字）は、下の結果の記録に書く。

## 結果の記録

- 確認日: 2026-12-10
- 試しの run: GitHub Actions の run `48314640106`（一時的なコミット `d394b20` をブランチの push で動かしたもの。戻したコミットは `7fd79a4`）
- ビルドしたコミット（7 文字）: `d394b20`（版は `0.2.0`。setup.exe は `AutoSwitchForInzone-0.2.0-win-x64-setup.exe`、3.37 MiB。Inno Setup はランナーに入っていたものを使った）
- 環境: 作者の PC（日本語の Windows 11 x64）。確認 1〜8 の setup.exe は artifact を `gh run download` で落としたもの（ブラウザを通していない）。確認の前に zip 版（`%LOCALAPPDATA%\AutoSwitchForInzone\bin`）を終了し、`config.json` を退避した。画面の操作は HUMAN、状態（Run キー、ファイル、アンインストールの登録、ログ）の読み取りは Claude が `powershell.exe` で行った

## 準備

- インストール済みのアプリ（zip 版など）があれば、トレイメニューの「終了」で終了する（二重起動はできない）。
- `%LOCALAPPDATA%\AutoSwitchForInzone\config.json` を別の場所へ退避しておく（確認 1 は `config.json` が無い状態で始める。最後に戻す）。
- 自動起動の登録（HKCU の Run キー、値名 `AutoSwitchForInzone`）の今の値を控えておく。
- `%LOCALAPPDATA%\AutoSwitchForInzone\bin\` の中身を控えておく（確認 6 の前提に使い、最後に同じであることを確かめる）。

## 結果

各項目の「前提」の状態を作ってから始める。

| # | 確かめること | 結果 | 証跡・メモ |
|---|---|---|---|
| 1 | 新規インストール（日本語の Windows。前提: `config.json` が無い＝退避済み）: 管理者権限を求めない。画面がライセンス → タスク（「Windows ログオン時に自動起動する」が ON、ボタンが「インストール」）→ インストール → 完了の順で、インストール先・スタートメニューのフォルダ・「準備完了」を聞かれない。完了画面から起動でき、**初回の設定画面が自動で開く**。起動ログに `<版>+<7 文字>` が出る。Run キーの値が `"%LOCALAPPDATA%\Programs\AutoSwitchForInzone\AutoSwitch.App.exe"`（引用符つき）。トレイメニューの自動起動にチェックが付いている。スタートメニューの「AutoSwitch for INZONE」から起動できる。「設定 → アプリ」に名前 `AutoSwitch for INZONE`、発行元 `rurute` で出る | ✓ | UAC なし、画面の順、タスクのチェック ON・ボタン「インストール」、準備完了のページなし、アプリ一覧に出ることは HUMAN が確認。Run キー `"%LOCALAPPDATA%\Programs\AutoSwitchForInzone\AutoSwitch.App.exe"`（引用符つき）。ショートカット `AutoSwitch for INZONE.lnk` が同じ exe を指す。アンインストールの登録は名前 `AutoSwitch for INZONE`、発行元 `rurute`、版 `0.2.0`、言語 japanese。ログ `10:42:26.169 [WARN] 再生デバイスが未設定のため切り替えません。…` の直後に `AutoSwitch for INZONE 0.2.0+d394b20 を開始します。`、`自動起動: 有効`、22 秒後に `設定画面で保存しました` 。アプリ一覧のアイコンが空白（exe にアイコンが無い。Issue #14） |
| 2 | （前提: 1 の後、アンインストールで「いいえ」を選んで消しておく）自動起動を OFF にして新規インストール: Run キーの値が無い。確かめたらトレイで自動起動を ON にしておく（3・4 の前提） | ✓ | 「いいえ」でアンインストールした後も `config.json` が残った。OFF で入れ直すと Run キーの値なし、ログ `10:45:40.782 自動起動: 無効` |
| 3 | 起動中に setup.exe を実行: 終了を求める画面が出る。終了しないで「OK」を押すと同じ画面がまた出る。トレイで終了して「OK」で進む。「キャンセル」で中止できる | ✓ | HUMAN が確認（終了しないで OK → 同じ画面、キャンセルで中止、終了してから OK で進む） |
| 4 | トレイで自動起動を OFF にしてから setup.exe を実行（更新）: タスクのチェックが OFF で始まる。そのまま進めると Run キーの値は無い。設定（`config.json`）は残っている | ✓ | ログ `10:48:03.216 自動起動を無効にしました。` → 終了 → 上書きインストール（10:48:33）でタスクのチェックが OFF で始まった（HUMAN）。インストール後も Run キーの値なし、`config.json` は残った |
| 5 | （前提: インストール済み、`config.json` と `logs\` がある）アンインストールで「いいえ」: exe・ライセンスの表示・ショートカット・Run キーの値が消え、`config.json` と `logs\` は残る | ✓ | トレイで ON にした（`10:48:55.209 自動起動を有効にしました。`）後にアンインストールして「いいえ」: インストール先のフォルダ・ショートカット・アンインストールの登録・Run キーの値が消え、`config.json` と `logs\` は残った |
| 6 | （前提: もう一度インストールし、一度起動して終了し、`config.json` と `logs\` があり、`bin\` がある）アンインストールして「はい」: `config.json` と `logs\` が消え、`bin\` とフォルダは残る | ✓ | 「はい」の後、`%LOCALAPPDATA%\AutoSwitchForInzone` は `bin` だけになった。`bin\` の 4 つのファイルは控えたハッシュと一致 |
| 7 | （前提: もう一度インストールし、一度起動して設定を保存してから終了し、`config.json` と `logs\` がある）`%LOCALAPPDATA%\Programs\AutoSwitchForInzone\unins000.exe /VERYSILENT` でアンインストール: 質問が出ない。設定とログが残る。Run キーの値が消える | ✓ | 前: `bin`・`logs`・`config.json`、Run キーの値あり（10:50:43 に設定を保存）。`unins000.exe /VERYSILENT` は終了コード 0、画面に何も出なかった（HUMAN）。後: Run キーの値・インストール先・登録が消え、`config.json` と `logs\` は残った |
| 8 | 英語の表示言語（用意できなければ「未確認（環境なし）」）: インストーラと、独自の文言（タスク、起動中の画面、削除の質問）が英語 | 一部 | 英語の Windows は用意できないので、日本語の Windows で `setup.exe /LANG=english` を使った（表示言語からの自動の選択は確かめていない）。登録の言語は english。タスク `Start at Windows logon`・完了画面・起動中の画面の本文・削除の質問が英語（HUMAN）。起動中の画面のボタンは OS の言語（日本語の「キャンセル」）。Windows 標準のメッセージボックスなので、英語の Windows なら英語になる見込み |
| 9 | SmartScreen（記録のみ。合否にしない）: ブラウザで落とした setup.exe を開いたときと、インストール後の exe を初めて起動したときに、警告が出たか、「詳細情報 → 実行」で進めたかを、落とし方とあわせて書く | 記録 | Chrome で run の artifact（release-trial）を落とし、エクスプローラーで展開した setup.exe を開くと SmartScreen の警告が出た。「詳細情報 → 実行」で進めてインストールできた（HUMAN）。インストール後の exe には Mark of the Web が無く、起動時に警告は出なかった |
| 10 | （最終レビューの指摘で足した確認）ウィザードを開いている間にアプリを起動してから「インストール」を押す: 修正前（`PrepareToInstall` で確かめない版）はファイルを置き換えられないエラー（中止・再試行・無視）が出る。修正後は「起動しています」の画面が出て、トレイで終了してから「OK」で最後までインストールできる | ✓ | 2026-12-10、手元で v0.2.0 の zip の中身から作った修正前・修正後の setup.exe で行った（HUMAN）。修正前はエラーが出て「中止」した。修正後は「起動しています」の画面が出て、終了してから最後までインストールできた |
| 11 | （アイコン、Issue #14。以下 14 まで）setup.exe のエクスプローラーの表示がアプリのアイコン | ✓ | 2026-12-10、試しの run 48456716558（コミット `c4d758b`、ログに `icon: OK`）の artifact を `gh run download` で落としたもの。紫のヘッドホンのアイコンで出た（HUMAN） |
| 12 | インストール後、スタートメニュー・「設定 → アプリ」の一覧・エクスプローラーの exe にアイコンが出る | ✓ | 3 か所とも出た（HUMAN）。インストール版が `%LOCALAPPDATA%\Programs\AutoSwitchForInzone` から起動し、ログに `0.2.0+c4d758b を開始します` |
| 13 | 設定画面: タイトルバー・Alt+Tab・タスクバーのボタンにアイコンが出る。画面の倍率も書く | ✓ | 3 か所とも出た（HUMAN）。`WS_EX_DLGMODALFRAME` を外す必要はなかった。倍率は 100% だけで確かめた（ほかの倍率は未確認） |
| 14 | トレイのアイコンが変わっていない（接続・切断・不明）。不明は、アプリを終了してドングルを抜き、アプリを起動したときに出る | ✓ | 切断（11:32:46 `Disconnected と判定`）・接続（11:38:20 `状態遷移を検知しました: Connected`）・不明（11:38:46 ドングルなしで起動、`ドングルを読めません`）のアイコンが今までと同じ（HUMAN）。挿し直して 11:39:02 に `Connected と判定` |
| 15 | （インストーラのときに後回しにした確認）アプリを起動したまま「設定 → アプリ」からアンインストール: 起動中の画面が出る。トレイで終了すると最後までアンインストールできる。Run キーの値が消え、設定は残る | ✓ | 2026-12-10、main（`db02a70`）の `.iss` と v0.2.0 の zip の中身から手元で作った setup.exe で行った（HUMAN）。起動中の画面が出て、終了してから最後までアンインストールできた。後: インストール先・アンインストールの登録・Run キーの値が消え、`config.json` は残った。この exe は v0.2.0（アイコンなし）なので、アプリ一覧のアイコンは空白だった（アイコン入りの exe では確認 12 で出ている） |

### 手順の補足

- 起動ログは `%LOCALAPPDATA%\AutoSwitchForInzone\logs\AutoSwitchForInzone.log`。
- Run キーは `reg query HKCU\Software\Microsoft\Windows\CurrentVersion\Run /v AutoSwitchForInzone` で見る。
- アンインストールは「設定 → アプリ → インストールされているアプリ」から行う（7 だけはコマンドで行う）。

## 後片付け

2026-12-10 に行った。setup.exe 版を `/VERYSILENT` でアンインストールし、`config.json` を退避前のものへ戻し（内容が一致）、Run キーを控えた値（引用符つきの `bin\AutoSwitch.App.exe`）に戻して zip 版を起動した。`bin\` の中身は控えと一致。確認 6 で `logs\` を消したので、それより前のログは残っていない。

- setup.exe 版をアンインストールする。
- `config.json` を退避前のものへ戻す。
- Run キーの `AutoSwitchForInzone` を控えた値に戻し、もとのアプリを起動する。
- `bin\` の中身が控えと同じであることを確かめる。
- 落とした setup.exe・zip を消す。

確認 11〜14（アイコン）の後片付けも 2026-12-10 に行った。zip 版を終了して `config.json` と Run キーを控え、確認の後に setup.exe 版を `/VERYSILENT` でアンインストールし（終了コード 0、インストール先は消えた）、Run キーを控えた値に戻し、`config.json` が控えと一致することを確かめて、zip 版を起動した。
