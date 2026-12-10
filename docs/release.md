# リリースの手順

- 対象 spec: [`superpowers/specs/2026-11-29-release-zip-design.md`](superpowers/specs/2026-11-29-release-zip-design.md)（Issue #3）
- 仕組み: `v*` のタグを push すると、`.github/workflows/release.yml` が Native AOT の exe を詰めた zip、ユーザー単位のインストーラ（setup.exe）、それぞれの SHA256 を作り、GitHub の Release を**下書き**で作る。公開は手で行う。
- zip を作るのは `scripts/New-ReleaseZip.ps1`（[Native AOT の設計](superpowers/specs/2026-12-01-native-aot-design.md)）。手元でも `scripts\New-ReleaseZip.ps1 -Version <版>` で同じ zip を作れる（MSVC のリンカーが要る）。
- setup.exe を作るのは `scripts/New-ReleaseInstaller.ps1`（[インストーラの設計](superpowers/specs/2026-12-09-installer-design.md)、定義は `installer/AutoSwitchForInzone.iss`）。Inno Setup 6 が要る（手元なら `winget install JRSoftware.InnoSetup`）。`-StageDirectory` に zip を展開したフォルダを渡せば、AOT のビルドなしで `scripts\New-ReleaseInstaller.ps1 -Version <版> -StageDirectory <フォルダ>` で作れる。

## 手順

1. **版を上げる**: `Directory.Build.props` の `<Version>` を直し、`docs/release-notes/v<版>.md` を書く（英語の節、日本語の節の順）。同じ PR に入れる。
2. PR をマージし、`main` を最新にする。

   ```powershell
   git checkout main
   git pull
   ```

3. **タグを打って push する**。タグは `v` + `<Version>` と完全に一致させる（例: `<Version>` が `0.1.0` なら `v0.1.0`）。

   ```powershell
   git tag v<版>
   git push origin v<版>
   ```

4. GitHub の Actions で、Release の run が完了するのを待つ。失敗したら下の「やり直し」へ。
5. **下書きを確かめる**: Releases の下書きを開き、zip・setup.exe と、それぞれの `.sha256` を落とす。
   1. SHA256 を確かめる。`Get-FileHash -Algorithm SHA256 <zip>` の値が、`.sha256` の 16 進と一致する（大文字・小文字は区別しない）。
   2. 展開する。直下に `AutoSwitch.App.exe`、`LICENSE`、`dotnet-LICENSE.txt`、`dotnet-THIRD-PARTY-NOTICES.txt` があり、フォルダを挟んでいない。pdb と `ja\` フォルダが無い（日本語の文言は exe に入っている）。
   3. 起動を確かめる。インストール済みのアプリがあれば先に終了する（二重起動はできない）。起動ログに `[INFO] AutoSwitch for INZONE <版>+<7 文字> を開始します。` の行が出る。可能なら .NET を入れていない環境でも起動を確かめる。
   4. setup.exe を確かめる。SHA256 が `.sha256` と一致する。インストールして起動ログに版が出る（[実機確認](manual-test-installer.md)の確認 1 と同じ）。「設定 → アプリ」からアンインストールできる。
   5. タイトルが `AutoSwitch for INZONE <版>`、本文が `docs/release-notes/v<版>.md` と同じであることを見る。
6. 問題がなければ、下書きを**公開する**。

## workflow が止まる条件

どれかが失敗したら、その先へ進まず、Release を作らない。

| # | 段階 | 止まる条件 |
|---|---|---|
| 0 | タグの確かめ | タグのコミットが `origin/main` に含まれない（マージしていないブランチからは出せない） |
| 1 | 版の確かめ | タグ名から `v` を外したものが `Directory.Build.props` の `<Version>` と一致しない |
| 2 | リリースノートの確かめ | `docs/release-notes/v<版>.md` が無い |
| 3 | テスト | `dotnet test` が失敗する |
| 4 | publish | publish が失敗する。AOT・trim の警告が 1 件でもある。結果が `AutoSwitch.App.exe` 1 つだけではない（pdb と `*.resources.dll` は数えない）。exe に app.manifest か日本語の文言か app.ico のアイコンが入っていない。exe に入った .NET ランタイムが、Microsoft が公開しているその系列の最新の版より古い（ログの `runtime pack:`。最新の版を取得できないときも止まる）。古い版に既知の脆弱性があれば、NuGet の監査（NU1903）で restore の時点で止まることもある |
| 5 | zip | .NET の表示（AOT のランタイムパックの `LICENSE.TXT` と `THIRD-PARTY-NOTICES.TXT`）が見つからない |
| 6 | setup.exe | Inno Setup を入れられない（配布物の SHA256 が違う、インストールに失敗する）。stage に 4 つのファイルがそろっていない。`ISCC.exe` が失敗する。setup.exe ができていない |
| 7 | SHA256 | （通常は止まらない。zip か setup.exe ができていなければ失敗する） |
| 8 | Release の下書き | 同じタグの Release が既にある。または `gh release create` が失敗する |

0 と 1 は `scripts/Test-ReleaseTag.ps1 -Tag <タグ> -Commit <コミット>` が行う。手元でも同じ引数で呼べる。

## やり直し

タグを打ち直す前に、前の試みの跡を消す。**段階 8 の「Release が既にある」の確かめは、下書きを見つけられるかが確かめられていない。** workflow が重複の下書きを止めてくれるとは当てにせず、下書きが残っていないかを自分で確かめて消す。

1. 残っている Release（下書きを含む）を確かめる。`gh release list` は下書きも表示する。

   ```powershell
   gh release list
   ```

2. 下書き（または公開済みの Release）が残っていれば消す。

   ```powershell
   gh release delete v<版> --yes
   ```

3. リモートのタグを消す。

   ```powershell
   git push --delete origin v<版>
   ```

4. ローカルのタグを消す。

   ```powershell
   git tag -d v<版>
   ```

5. 原因を直す。`main` に入れる必要がある直しは、PR を作ってマージする（タグのコミットは `origin/main` に含まれていなければならない）。
   ランタイムが古くて止まったときは、`global.json` の `sdk.version` を、その系列の最新の SDK（[.NET のダウンロード](https://dotnet.microsoft.com/download/dotnet) か、release metadata の `latest-sdk`）に上げる PR を作る。
6. `main` を最新にして、手順 3 から打ち直す。

公開済みの Release を消すと、落とした人のリンクが切れる。公開してから見つかった問題は、タグを消さず、版を上げて出し直すほうがよい。
