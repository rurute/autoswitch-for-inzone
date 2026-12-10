<#
.SYNOPSIS
  配布用の zip を作る（Native AOT で publish し、exe とライセンス表示を詰める）。release.yml から呼ぶ。

.DESCRIPTION
  1. src/AutoSwitch.App を -r win-x64 -p:PublishAot=true で publish する。AOT・trim の警告が 1 件でもあれば失敗する。
  2. 結果が AutoSwitch.App.exe 1 つだけ（pdb と、言語ごとの *.resources.dll は数えない）であることと、exe に app.manifest
     （コモンコントロール v6・DPI の扱い）、GC の設定（System.GC.Concurrent）、日本語の文言、アプリのアイコン（app.ico）が
     入っていることを確かめる。exe に入った .NET ランタイム（この publish の restore の記録にある Native AOT のランタイムパック）が、
     その系列で Microsoft が公開している最新の版より古くないことを確かめる（Test-RuntimeIsLatest.ps1。確かめられなければ止まる）。
     起動するプロジェクト自身の ja\*.resources.dll は、ILCompiler が exe に取り込んだうえで publish の結果にも写される
     （SDK の Microsoft.NETCore.Native.Publish.targets の IntermediateSatelliteAssembliesWithTargetPath）。exe だけで足りるので zip には入れない。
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
# App の csproj のパス。$project は下の日本語の文言の確かめのループで別の名前に書き換わるので、こちらを使う
$appProject = Join-Path $root 'src\AutoSwitch.App\AutoSwitch.App.csproj'
& dotnet publish $appProject -c Release -r win-x64 -p:PublishAot=true --output $publishDir 2>&1 | Tee-Object -FilePath $logPath | Out-Host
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
$files = @(Get-ChildItem -LiteralPath $publishDir -File -Recurse | Where-Object { $_.Extension -ne '.pdb' -and $_.Name -notlike '*.resources.dll' })
$files | ForEach-Object { Write-Host "publish: $($_.FullName) ($([math]::Round($_.Length / 1MB, 2)) MiB)" }
if ($files.Count -ne 1 -or $files[0].Name -ne 'AutoSwitch.App.exe') {
    throw 'publish の結果が AutoSwitch.App.exe だけではない（pdb と *.resources.dll を除く。上の一覧を見ること）'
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

# バックグラウンド GC を止める設定（AutoSwitch.App.csproj の ConcurrentGarbageCollection）が exe に埋め込まれているか。
# 外れると常駐中のメモリが数倍になる（設計の「実装の記録」）
if (-not $text.Contains('System.GC.Concurrent')) {
    throw "exe に System.GC.Concurrent の設定が入っていない"
}
Write-Host 'gc settings: OK'

# 日本語の文言が exe に入っているか。各プロジェクトの Strings.ja.resx から 1 つずつ値を取り、
# exe の中に UTF-8 のまま入っているかを見る（.resources の文字列は UTF-8 で書かれる）
foreach ($project in 'AutoSwitch.App', 'AutoSwitch.Core', 'AutoSwitch.Hid') {
    [xml]$resx = Get-Content -LiteralPath (Join-Path $root "src\$project\Strings.ja.resx") -Encoding UTF8
    $value = @($resx.root.data | Where-Object { $_.value -match '[\u3040-\u30ff]' -and $_.value.Length -ge 8 })[0].value
    $needle = [Text.Encoding]::UTF8.GetBytes($value)
    $found = $false
    for ($i = [Array]::IndexOf($bytes, $needle[0]); $i -ge 0 -and $i -le $bytes.Length - $needle.Length; $i = [Array]::IndexOf($bytes, $needle[0], $i + 1)) {
        $match = $true
        for ($j = 1; $j -lt $needle.Length; $j++) {
            if ($bytes[$i + $j] -ne $needle[$j]) { $match = $false; break }
        }
        if ($match) { $found = $true; break }
    }
    if (-not $found) {
        throw "exe に $project の日本語の文言が入っていない（'$value' が見つからない）"
    }
}
Write-Host 'ja resources: OK'

# アプリのアイコン（app.ico、ApplicationIcon）が exe のリソースに入っているか。リソースの API で読み込んで確かめる
# （ID は AppIcon.ResourceId と同じ 32512。入っていないと、エクスプローラー・スタートメニュー・設定画面でアイコンが出ない）
Add-Type -Namespace AutoSwitchRelease -Name IconCheck -MemberDefinition @'
[DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
public static extern IntPtr LoadLibraryExW(string fileName, IntPtr file, uint flags);
[DllImport("kernel32.dll")]
public static extern bool FreeLibrary(IntPtr module);
[DllImport("user32.dll", SetLastError = true)]
public static extern IntPtr LoadImageW(IntPtr instance, IntPtr name, uint type, int width, int height, uint flags);
[DllImport("user32.dll")]
public static extern bool DestroyIcon(IntPtr icon);
'@
# LOAD_LIBRARY_AS_DATAFILE | LOAD_LIBRARY_AS_IMAGE_RESOURCE
$module = [AutoSwitchRelease.IconCheck]::LoadLibraryExW($exe.FullName, [IntPtr]::Zero, 0x22)
if ($module -eq [IntPtr]::Zero) {
    throw "exe をリソースとして開けない（$($exe.FullName)）"
}
try {
    foreach ($size in 16, 32, 256) {
        # IMAGE_ICON = 1
        $icon = [AutoSwitchRelease.IconCheck]::LoadImageW($module, [IntPtr]32512, 1, $size, $size, 0)
        if ($icon -eq [IntPtr]::Zero) {
            throw "exe に app.ico のアイコンが入っていない（ID 32512、$size px）"
        }
        [void][AutoSwitchRelease.IconCheck]::DestroyIcon($icon)
    }
}
finally {
    [void][AutoSwitchRelease.IconCheck]::FreeLibrary($module)
}
Write-Host 'icon: OK'

# exe に入った .NET ランタイムが、その系列の最新の修正版より古くないか（Issue #16）。古ければ、または確かめられなければ止まる。
# 版は、この publish の restore の記録（project.assets.json）から取る。場所は publish と同じ設定で MSBuild に聞く
# （UNC からのビルドでは Directory.Build.props が出力を %LOCALAPPDATA%\AutoSwitchForInzone-build へ移すので、決め打ちにしない）。
# NuGet は入力が変わらなければ記録を書き直さないが、そのときも記録はこの publish の入力に対応している
$assetsPath = (& dotnet msbuild $appProject -getProperty:ProjectAssetsFile -p:Configuration=Release -p:RuntimeIdentifier=win-x64 -p:PublishAot=true | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or -not $assetsPath) {
    throw "restore の記録（ProjectAssetsFile）の場所を MSBuild から取れない（終了コード $LASTEXITCODE）"
}
Write-Host "assets: $assetsPath"
$runtimeVersion = & (Join-Path $PSScriptRoot 'Get-PublishedRuntimeVersion.ps1') -AssetsPath $assetsPath
Write-Host "runtime pack: $runtimeVersion"
[xml]$appCsproj = Get-Content -LiteralPath $appProject -Encoding UTF8
$targetFramework = @($appCsproj.Project.PropertyGroup | ForEach-Object { $_.SelectSingleNode('TargetFramework') } | Where-Object { $_ })[0].InnerText
if ($targetFramework -notmatch '^net(\d+\.\d+)') {
    throw "App の TargetFramework '$targetFramework' から .NET の系列を読めない"
}
$channel = $Matches[1]
Write-Host "runtime channel: $channel"
& (Join-Path $PSScriptRoot 'Test-RuntimeIsLatest.ps1') -RuntimeVersion $runtimeVersion -Channel $channel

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
