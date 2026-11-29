<#
.SYNOPSIS
    リリースのタグと版を確かめる。
.DESCRIPTION
    次を順に確かめ、1 つでも外れたら理由を出して終了コード 1 で終わる。
      1. タグが v<版> の形（小文字の v）
      2. origin/main がある（fetch-depth: 0 で取得していること）
      3. -Commit が origin/main に含まれる
      4. Directory.Build.props の <Version> がタグから v を外したものと完全一致する
    すべて通ったら版の文字列だけを出力して終了コード 0 で終わる。
    GitHub Actions のワークフローから呼ぶほか、手元でも実行できる。
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Tag,
    [Parameter(Mandatory)][string]$Commit
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$scriptsDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent $scriptsDir
$csproj = Join-Path $repoRoot 'src\AutoSwitch.App\AutoSwitch.App.csproj'

# 1. タグの形（-cmatch で大文字の V は通さない）
if ($Tag -cnotmatch '^v(.+)$') {
    throw "Tag '$Tag' must be of the form v<version> (lowercase 'v' followed by the version)."
}
$tagVersion = $Matches[1]

# 2. origin/main の有無
& git -C $repoRoot rev-parse --verify --quiet 'origin/main' *> $null
if ($LASTEXITCODE -ne 0) {
    throw "origin/main was not found. Fetch the full history (fetch-depth: 0)."
}

# 3. -Commit が origin/main に含まれるか
& git -C $repoRoot merge-base --is-ancestor $Commit 'origin/main' *> $null
if ($LASTEXITCODE -ne 0) {
    throw "$Commit is not contained in origin/main."
}

# 4. Directory.Build.props の Version とタグの一致（大文字小文字も区別）
# restore などの表示が混ざっても版だけ取れるよう、最後の空でない行を使う
$out = & dotnet msbuild $csproj -getProperty:Version 2>$null
if ($LASTEXITCODE -ne 0) {
    throw "dotnet msbuild failed to read <Version> (exit code $LASTEXITCODE)."
}
$lines = @($out | ForEach-Object { "$_".Trim() } | Where-Object { $_ -ne '' })
if ($lines.Count -eq 0) {
    throw "dotnet msbuild returned no <Version>."
}
$version = $lines[-1]
if (-not ($version -ceq $tagVersion)) {
    throw "Tag $Tag has version '$tagVersion' but <Version> in Directory.Build.props is '$version'."
}

# 5. 版だけを出力する
$version
