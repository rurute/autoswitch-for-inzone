<#
.SYNOPSIS
  配布用の zip を作る（Native AOT で publish し、exe とライセンス表示を詰める）。release.yml から呼ぶ。

.DESCRIPTION
  1. src/AutoSwitch.App を -r win-x64 -p:PublishAot=true で publish する。AOT・trim の警告が 1 件でもあれば失敗する。
  2. 結果が AutoSwitch.App.exe 1 つだけ（pdb は数えない）であることと、exe に app.manifest
     （コモンコントロール v6・DPI の扱い）が入っていることを確かめる。
  3. exe、LICENSE、.NET の表示（そのビルドで使ったパックの LICENSE.TXT と THIRD-PARTY-NOTICES.TXT）を、
     フォルダを挟まずに AutoSwitchForInzone-<Version>-win-x64.zip へ詰める。
  失敗したら例外で止まる。作った zip のパスを出力する。
  Windows で、MSVC のリンカー（Visual Studio の「C++ によるデスクトップ開発」）がある環境で動かす。

.PARAMETER Version
  zip の名前に入れる版（例: 0.2.0）。

.PARAMETER OutputDirectory
  publish の結果と zip を置くフォルダ。既定はリポジトリの直下の artifacts\release。
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Split-Path -Parent $PSScriptRoot
if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $root 'artifacts\release'
}

$publishDir = Join-Path $OutputDirectory 'publish'
$stageDir = Join-Path $OutputDirectory 'stage'
$logPath = Join-Path $OutputDirectory 'publish.log'
foreach ($dir in $publishDir, $stageDir) {
    if (Test-Path -LiteralPath $dir) {
        Remove-Item -LiteralPath $dir -Recurse -Force
    }
}
New-Item -ItemType Directory -Path $publishDir, $stageDir -Force | Out-Null

# --- 1) publish（Native AOT） -------------------------------------------------
$project = Join-Path $root 'src\AutoSwitch.App\AutoSwitch.App.csproj'
& dotnet publish $project -c Release -r win-x64 -p:PublishAot=true --output $publishDir 2>&1 | Tee-Object -FilePath $logPath | Out-Host
if ($LASTEXITCODE -ne 0) {
    throw "publish に失敗した（終了コード $LASTEXITCODE）"
}

# AOT・trim の警告は、動くはずのものが動かないことの印。1 件でもあれば出さない
$warnings = @(Select-String -LiteralPath $logPath -Pattern 'warning (IL\d+|SYSLIB\d+)' | ForEach-Object { $_.Line.Trim() } | Sort-Object -Unique)
if ($warnings.Count -gt 0) {
    $warnings | ForEach-Object { Write-Host "AOT warning: $_" }
    throw "AOT・trim の警告が $($warnings.Count) 件ある（上の一覧を見ること）"
}
Write-Host 'AOT warnings: 0'

# --- 2) 結果の確かめ -----------------------------------------------------------
$files = @(Get-ChildItem -LiteralPath $publishDir -File -Recurse | Where-Object { $_.Extension -ne '.pdb' })
$files | ForEach-Object { Write-Host "publish: $($_.FullName) ($([math]::Round($_.Length / 1MB, 2)) MiB)" }
if ($files.Count -ne 1 -or $files[0].Name -ne 'AutoSwitch.App.exe') {
    throw 'publish の結果が AutoSwitch.App.exe だけではない（上の一覧を見ること）'
}
$exe = $files[0]

# app.manifest は Win32 のリソースとして exe に入る（UTF-8 の文字列のまま）。入っていないと、
# 設定画面が古い見た目になり、DPI の扱いも変わる
$bytes = [IO.File]::ReadAllBytes($exe.FullName)
$text = [Text.Encoding]::ASCII.GetString($bytes)
foreach ($marker in 'Microsoft.Windows.Common-Controls', '<dpiAwareness') {
    if (-not $text.Contains($marker)) {
        throw "exe に app.manifest が入っていない（'$marker' が見つからない）"
    }
}
Write-Host 'manifest: OK'

# --- 3) .NET の表示 -----------------------------------------------------------
# そのビルドで復元したパックから取る。AOT のときは、どのパックにライセンスがあるかを順に探す
$packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $HOME '.nuget\packages' }
$candidates = @(
    'microsoft.netcore.app.runtime.nativeaot.win-x64',
    'runtime.win-x64.microsoft.dotnet.ilcompiler',
    'microsoft.dotnet.ilcompiler',
    'microsoft.netcore.app.runtime.win-x64'
)
$licenseDir = $null
foreach ($id in $candidates) {
    $packDir = Join-Path $packages $id
    if (-not (Test-Path -LiteralPath $packDir)) {
        continue
    }

    $versions = @(Get-ChildItem -LiteralPath $packDir -Directory)
    if ($versions.Count -ne 1) {
        throw "$id の版のフォルダがちょうど 1 つではない: $($versions.Name -join ', ')"
    }

    $dir = $versions[0].FullName
    if ((Test-Path -LiteralPath (Join-Path $dir 'LICENSE.TXT')) -and (Test-Path -LiteralPath (Join-Path $dir 'THIRD-PARTY-NOTICES.TXT'))) {
        Write-Host "license pack: $id $($versions[0].Name)"
        $licenseDir = $dir
        break
    }
}
if (-not $licenseDir) {
    throw ".NET のライセンス表示が見つからない（探したパック: $($candidates -join ', ')）"
}

# --- 4) zip -------------------------------------------------------------------
Copy-Item -LiteralPath $exe.FullName -Destination $stageDir
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination $stageDir
Copy-Item -LiteralPath (Join-Path $licenseDir 'LICENSE.TXT') -Destination (Join-Path $stageDir 'dotnet-LICENSE.txt')
Copy-Item -LiteralPath (Join-Path $licenseDir 'THIRD-PARTY-NOTICES.TXT') -Destination (Join-Path $stageDir 'dotnet-THIRD-PARTY-NOTICES.txt')

$zip = Join-Path $OutputDirectory "AutoSwitchForInzone-$Version-win-x64.zip"
if (Test-Path -LiteralPath $zip) {
    Remove-Item -LiteralPath $zip -Force
}
Compress-Archive -Path (Join-Path $stageDir '*') -DestinationPath $zip
Write-Host "zip: $zip ($([math]::Round((Get-Item -LiteralPath $zip).Length / 1MB, 2)) MiB)"
Write-Output $zip
