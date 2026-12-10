# .NET SDK を上げ、修正の入ったランタイムで exe を作る（Issue #16）

## 目的

配る exe（Native AOT）には、作った SDK が知っている .NET ランタイムが入る。いまの `global.json`（`10.0.400`）では、12 月の修正（ランタイム 10.0.16、2026-12-08）より前の 10.0.15 が入る。CI と開発の PC の SDK も、NuGet の脆弱性（CVE-2026-136567）が直る前の版である。

- 今回: SDK を 10.0.405 に上げ、ランタイム 10.0.16 で exe を作れるようにする。
- これから: 古いランタイムのまま配ることが、人の注意に頼らず起きないようにする（HUMAN の目的: 古いランタイムで配らないこと）。

## ゴール

- `global.json` の SDK が `10.0.405`（`rollForward: latestPatch` は変えない）。ci・build・release の 3 つの workflow は `global-json-file` でこれを入れる。
- リリースの zip を作るとき、exe に入ったランタイムの版が、Microsoft が公開しているその系列（`net10.0` なら 10.0）の最新のランタイムより古ければ、失敗して止まる。

## 非ゴール

- 依存の自動更新（Dependabot など）。HUMAN は案 B を選ばなかった。
- 公開済みの v0.2.0 を作り直すこと。次の版から直る。
- 開発の PC の SDK の更新は作者の作業（`winget upgrade Microsoft.DotNet.SDK.10` など、管理者権限が要る）。リポジトリは変えない。
- ソースからのビルド（`Install-TrayApp.ps1`、フレームワーク依存）が使うランタイムは利用者の PC のもので、この仕組みの外。

## アンチゴール

- 最新の版を確かめられないとき（ネットワークの失敗、形式の違い）に、黙って通すこと。確かめられなければ失敗にする（fail closed）。
- 普段の CI（ci.yml・build.yml）を、Microsoft の公開に合わせて落とすこと。止めるのはリリースのときだけ。

## 案（HUMAN が A を選んだ）

- **A（採用）**: 今回 10.0.405 に上げ、リリースの workflow で、exe のランタイムが最新の修正版より古ければ止める。古いランタイムで配ることが仕組みとして起きない。新しい修正が出た直後のリリースは、`global.json` を上げる PR を挟む必要がある。
- B: Dependabot で `global.json` を上げる PR を毎月自動で作る。上げ忘れは減るが、マージせずにリリースすれば古いまま配れる。毎月 PR が届く。
- C: 上げるだけで、手順書に「確かめる」と書く。人が忘れたら防げない。

## 設計

- **最新の版**: Microsoft の release metadata（`https://builds.dotnet.microsoft.com/dotnet/release-metadata/<系列>/releases.json`）の `latest-runtime`。系列は App の `TargetFramework`（`net10.0-windows` → `10.0`）から決める。
- **exe に入った版**: その publish で使った AOT のランタイムパックの版（いま `New-ReleaseZip.ps1` が `license pack: microsoft.netcore.app.runtime.nativeaot.win-x64 10.0.15` と出しているもの）。
- **比べ方**: 版として比べ（文字列ではなく）、exe の版 < 最新なら失敗。失敗のメッセージに 2 つの版と、`global.json` を上げる PR をすること、を出す。同じか新しければ、2 つの版をログに出して通す。
- **置き場所**: `scripts/New-ReleaseZip.ps1` の中（release.yml から呼ばれ、AOT の publish をするのはここだけ）。手元で動かすときも同じく確かめる。
- **文書**: `docs/release.md` の「workflow が止まる条件」の 4（publish）に足し、止まったときの直し方（`global.json` を上げる PR → マージ → タグを打ち直す）を「やり直し」に書く。

## 確かめ方

- 手元: 版を比べる部分と、metadata を読む部分を、古い・同じ・新しい・取れない、の場合で確かめる（AOT の publish は手元でできない）。
- Actions の試し（#14 と同じ、一時的なコミットで release.yml をブランチの push で動かし、戻す）: 10.0.405 で `license pack: … 10.0.16` と、確かめが通ったことのログを見る。
- 古い SDK で止まることも 1 回確かめたい（試しのブランチで `global.json` を 10.0.400 にして失敗することを見る）。

## 作る人に任せること

- ランタイムの版をどこから取るか（パックのフォルダ、`obj/project.assets.json`、`dotnet msbuild -getProperty` など）。publish が実際に使った版であること。
- 確かめる処理を、別の関数・スクリプトに分けるか。テストのしやすさで決めてよい。
- 開発の PC の SDK を上げた後に、手元の確認をそのまま `dotnet.exe` で流すこと（作者が更新した後）。

## レビューの記録

Codex（read-only、MCP サーバ 0 件、起動ログ clean）。

| 回 | run directory | 対象 HEAD | 比較元 | verdict | 採用 |
|---|---|---|---|---|---|
| 1 | `20261210-115428-spec` | `b7630cf` | なし（新しい文書） | APPROVE | 採用 |

- 直した D: なし。S / H: なし。
- 残る限界: レビュアは試しの run のログ、作者の PC の SDK、brainstorming の会話そのものを見ていない（HUMAN の決定は Claude Code が列挙したもので、漏れがありうる）。実装では、比べるランタイムの版が実際の publish のものであることを示す必要がある。
- HUMAN の工程承認: 「承認」（2026-12-10、HEAD `9e56e1b`）。
