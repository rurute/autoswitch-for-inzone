<#
.SYNOPSIS
  ユーザー単位のインストーラ（setup.exe）を作る。release.yml から呼ぶ。

.DESCRIPTION
  scripts/New-ReleaseZip.ps1 が zip に詰める前にそろえたフォルダ（<OutputDirectory>\stage）を入力に、
  Inno Setup 6 の ISCC.exe で installer\AutoSwitchForInzone.iss をコンパイルし、
  AutoSwitchForInzone-<Version>-win-x64-setup.exe を作る。
  設計は docs/superpowers/specs/2026-12-09-installer-design.md。
  手元では、公開済みの zip を展開したフォルダを -StageDirectory に渡せば、Native AOT のビルドなしで作れる。
  失敗したら例外で止まる。作った setup.exe のパスを出力する。

.PARAMETER Version
  版（例: 0.3.0、0.3.0-rc1）。setup.exe の名前に入る。

.PARAMETER StageDirectory
  入れる 4 つのファイル（AutoSwitch.App.exe、LICENSE、dotnet-LICENSE.txt、dotnet-THIRD-PARTY-NOTICES.txt）があるフォルダ。

.PARAMETER OutputDirectory
  setup.exe を置くフォルダ。既定はリポジトリの直下の artifacts\release。

.PARAMETER IsccPath
  ISCC.exe のパス。既定は Program Files (x86) の Inno Setup 6、無ければ %LOCALAPPDATA%\Programs の Inno Setup 6
  （winget でユーザー単位に入れた場合）。
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [Parameter(Mandatory = $true)]
    [string]$StageDirectory,

    [string]$OutputDirectory,

    [string]$IsccPath
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Split-Path -Parent $PSScriptRoot
if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $root 'artifacts\release'
}

# --- 1) ISCC.exe -------------------------------------------------------------
if (-not $IsccPath) {
    $IsccPath = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'
    if (-not (Test-Path -LiteralPath $IsccPath)) {
        $IsccPath = Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'
    }
}
if (-not (Test-Path -LiteralPath $IsccPath)) {
    throw "ISCC.exe が見つからない: $IsccPath（Inno Setup 6 を入れること）"
}

# --- 2) 入れるファイル -----------------------------------------------------------
if (-not (Test-Path -LiteralPath $StageDirectory -PathType Container)) {
    throw "StageDirectory が見つからない: $StageDirectory"
}
$stage = (Resolve-Path -LiteralPath $StageDirectory).ProviderPath
$required = 'AutoSwitch.App.exe', 'LICENSE', 'dotnet-LICENSE.txt', 'dotnet-THIRD-PARTY-NOTICES.txt'
$missing = @($required | Where-Object { -not (Test-Path -LiteralPath (Join-Path $stage $_) -PathType Leaf) })
if ($missing.Count -gt 0) {
    throw "StageDirectory に足りないファイルがある: $($missing -join ', ')"
}

# --- 3) 版 --------------------------------------------------------------------
$numeric = ($Version -split '-', 2)[0]
if ($numeric -notmatch '^\d+\.\d+\.\d+$') {
    throw "版の数字の部分が <数>.<数>.<数> の形ではない: $Version"
}

# --- 4) コンパイル ---------------------------------------------------------------
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$out = (Resolve-Path -LiteralPath $OutputDirectory).ProviderPath
$name = "AutoSwitchForInzone-$Version-win-x64-setup.exe"
$setup = Join-Path $out $name
if (Test-Path -LiteralPath $setup) {
    Remove-Item -LiteralPath $setup -Force
}

$iss = Join-Path $root 'installer\AutoSwitchForInzone.iss'
& $IsccPath /Q "/DAppVersion=$Version" "/DAppVersionNumeric=$numeric" "/DStageDir=$stage" "/O$out" $iss | Out-Host
if ($LASTEXITCODE -ne 0) {
    throw "ISCC.exe が失敗した（終了コード $LASTEXITCODE）"
}

# --- 5) 結果 --------------------------------------------------------------------
if (-not (Test-Path -LiteralPath $setup -PathType Leaf)) {
    throw "setup.exe ができていない: $setup"
}
Write-Host "setup: $setup ($([math]::Round((Get-Item -LiteralPath $setup).Length / 1MB, 2)) MiB)"
Write-Output $setup
