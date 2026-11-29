# zip 配布の実機確認

- 対象 spec: [`superpowers/specs/2026-11-29-release-zip-design.md`](superpowers/specs/2026-11-29-release-zip-design.md)（Issue #3）「確かめ方」の実機
- 記録方針: シリアル番号・ユーザー名・エンドポイント ID の GUID など、個人・端末固有の値はマスクする。ログの行は、日時・レベル・本文をそのまま写す。結果の欄は確認したときに埋める。

## 対象の zip

マージ前の試しの run（ブランチの push で動かした一時的な workflow）が artifact として作った `AutoSwitchForInzone-0.1.0-win-x64.zip`。試しの run の ID と、ビルドしたコミット（7 文字）は、下の結果の記録に書く。

- 項目 1〜4 と 6: 作業環境に落としてある zip を使う（ブラウザを通していないので、SmartScreen の警告は出ない）。
- 項目 5: GitHub の artifact を**ブラウザで**落とした zip を使う。

## 結果の記録

- 確認日:
- 試しの run:
- ビルドしたコミット（7 文字）:
- 環境:

## 準備

- インストール済みのアプリがあれば、トレイメニューの「終了」で終了する（二重起動はできない）。
- `%LOCALAPPDATA%\AutoSwitchForInzone\config.json` を別の場所へ退避しておく（最後に戻す）。
- 自動起動の登録（HKCU の Run キー、値名 `AutoSwitchForInzone`）の今の値を控えておく。
- zip を好きな場所へ展開する（例: 一時フォルダ）。直下に `AutoSwitch.App.exe` などが並ぶ。

## 結果

| # | 確かめること | 結果 | 証跡・メモ |
|---|---|---|---|
| 1 | 展開した exe を起動すると、日本語で表示され、起動ログが `[INFO] AutoSwitch for INZONE 0.1.0+<7 文字> を開始します。` になり、7 文字が試しの run がビルドしたコミットと合う | | |
| 2 | Buds をケースから出す・ケースへ戻してふたを閉じる（接続・切断）で、再生が切り替わる | | |
| 3 | トレイメニューから設定画面が開き、変更して保存できる | | |
| 4 | トレイメニューの「Windows ログオン時の自動起動(&A)」で ON（チェックを付ける）にすると Run キーの `AutoSwitchForInzone` が展開した場所の exe を指す。OFF（チェックを外す）にすると消える | | |
| 5 | ブラウザで落とした zip をそのまま展開して起動すると SmartScreen の警告が出て、「詳細情報 → 実行」で起動できる。zip のプロパティで「許可する」にしてから展開すると警告が出ない | | |
| 6 | .NET が入っていない環境で、展開して起動できる（用意できなければ「未確認（環境なし）」と書く） | | |

### 手順の補足

- 1: 起動ログは `%LOCALAPPDATA%\AutoSwitchForInzone\logs\AutoSwitchForInzone.log`。
- 4: Run キーは `reg query HKCU\Software\Microsoft\Windows\CurrentVersion\Run /v AutoSwitchForInzone` で見る。
- 5: 「許可する」は、zip を右クリック → プロパティ →「全般」の下の「許可する」にチェック → 適用、のあとで展開する。展開してから許可しても、展開済みの exe には効かない。

## 後片付け

- 展開したアプリを、トレイメニューの「終了」で終了する。
- 展開したフォルダと、落とした zip を消す。
- `config.json` を退避前のものへ戻す。
- インストール済みのアプリの自動起動を付け直す。Run キーの `AutoSwitchForInzone` を `%LOCALAPPDATA%\AutoSwitchForInzone\bin\AutoSwitch.App.exe` に戻し（控えた値と同じにする）、インストール済みのアプリを起動する。
