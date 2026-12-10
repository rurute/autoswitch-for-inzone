<#
.SYNOPSIS
  scripts/Test-RuntimeIsLatest.ps1 と scripts/Get-PublishedRuntimeVersion.ps1 のテスト（Issue #16）。Pester は使わない。
  ネットワークに出ない（metadata と restore の記録は一時フォルダに書いて渡す）。ci.yml から pwsh で呼ぶ。
  1 つでも失敗すれば終了コード 1。
#>
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$scripts = Split-Path -Parent $PSScriptRoot
$isLatest = Join-Path $scripts 'Test-RuntimeIsLatest.ps1'
$getVersion = Join-Path $scripts 'Get-PublishedRuntimeVersion.ps1'
$work = Join-Path ([IO.Path]::GetTempPath()) ("asfi-rt-tests-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
$script:failures = 0

function Write-TestFile([string]$name, [string]$text) {
    $path = Join-Path $work $name
    [IO.File]::WriteAllText($path, $text, (New-Object System.Text.UTF8Encoding($false)))
    return $path
}

# 呼び出しが通ることを確かめる。$expectedOutput を渡せば、出力（文字列）も比べる
function Assert-Passes([string]$name, [string]$script, [hashtable]$arguments, [string]$expectedOutput) {
    try {
        if (-not (Test-Path -LiteralPath $script)) { throw "スクリプトが無い: $script" }
        $output = & $script @arguments
        if ($PSBoundParameters.ContainsKey('expectedOutput') -and "$output" -ne $expectedOutput) {
            throw "出力が '$output'（期待 '$expectedOutput'）"
        }
        Write-Host "OK   $name"
    }
    catch {
        Write-Host "FAIL $name : $($_.Exception.Message)"
        $script:failures++
    }
}

# 呼び出しが throw することを確かめる。$mustContain の文字列がすべてメッセージに含まれること
function Assert-Throws([string]$name, [string]$script, [hashtable]$arguments, [string[]]$mustContain = @()) {
    if (-not (Test-Path -LiteralPath $script)) {
        Write-Host "FAIL $name : スクリプトが無い: $script"
        $script:failures++
        return
    }
    try {
        & $script @arguments | Out-Null
    }
    catch {
        $message = $_.Exception.Message
        $missing = @($mustContain | Where-Object { -not $message.Contains($_) })
        if ($missing.Count -eq 0) {
            Write-Host "OK   $name"
        }
        else {
            Write-Host "FAIL $name : メッセージに $($missing -join ', ') が無い: $message"
            $script:failures++
        }
        return
    }
    Write-Host "FAIL $name : throw しなかった"
    $script:failures++
}

try {
    # --- Test-RuntimeIsLatest.ps1 ------------------------------------------
    $latest16 = Write-TestFile 'latest16.json' '{"latest-release":"10.0.16","latest-runtime":"10.0.16","latest-sdk":"10.0.405"}'
    $noRuntime = Write-TestFile 'noruntime.json' '{"latest-release":"10.0.16"}'

    Assert-Passes '同じ' $isLatest @{ RuntimeVersion = '10.0.16'; Channel = '10.0'; MetadataPath = $latest16 }
    Assert-Passes '新しい' $isLatest @{ RuntimeVersion = '10.0.17'; Channel = '10.0'; MetadataPath = $latest16 }
    Assert-Throws '古い' $isLatest @{ RuntimeVersion = '10.0.15'; Channel = '10.0'; MetadataPath = $latest16 } @('10.0.15', '10.0.16', 'global.json')
    Assert-Throws '桁の比べ（文字列なら誤る）' $isLatest @{ RuntimeVersion = '10.0.9'; Channel = '10.0'; MetadataPath = $latest16 } @('10.0.9', '10.0.16')
    Assert-Throws 'latest-runtime が無い' $isLatest @{ RuntimeVersion = '10.0.16'; Channel = '10.0'; MetadataPath = $noRuntime } @('latest-runtime')
    Assert-Throws '版として読めない' $isLatest @{ RuntimeVersion = '10.0.0-rc.1.25451.107'; Channel = '10.0'; MetadataPath = $latest16 } @('10.0.0-rc.1.25451.107')
    Assert-Throws '取得できない' $isLatest @{ RuntimeVersion = '10.0.16'; Channel = '10.0'; MetadataPath = (Join-Path $work 'missing.json') }

    # --- Get-PublishedRuntimeVersion.ps1 ------------------------------------
    # 形は実際の restore の記録（project.assets.json）と同じ。NativeAOT のランタイムパックだけを見ること
    function New-Assets([string]$nativeAotVersion) {
        $deps = @('{"name":"Microsoft.AspNetCore.App.Runtime.win-x64","version":"[10.0.8, 10.0.8]"}')
        if ($nativeAotVersion) { $deps += '{"name":"Microsoft.NETCore.App.Runtime.NativeAOT.win-x64","version":"' + $nativeAotVersion + '"}' }
        $deps += '{"name":"Microsoft.NETCore.App.Runtime.win-x64","version":"[10.0.8, 10.0.8]"}'
        $deps += '{"name":"runtime.win-x64.Microsoft.DotNet.ILCompiler","version":"[10.0.8, 10.0.8]"}'
        return '{"version":3,"project":{"frameworks":{"net10.0-windows":{"targetAlias":"net10.0-windows","downloadDependencies":[' + ($deps -join ',') + ']}}}}'
    }
    $assets = Write-TestFile 'assets.json' (New-Assets '[10.0.16, 10.0.16]')
    $noAot = Write-TestFile 'assets-noaot.json' (New-Assets '')
    $range = Write-TestFile 'assets-range.json' (New-Assets '[10.0.15, 10.0.16]')

    Assert-Passes 'assets' $getVersion @{ AssetsPath = $assets } '10.0.16'
    Assert-Throws 'NativeAOT が無い' $getVersion @{ AssetsPath = $noAot } @('Microsoft.NETCore.App.Runtime.NativeAOT.win-x64')
    Assert-Throws '範囲' $getVersion @{ AssetsPath = $range } @('[10.0.15, 10.0.16]')
    Assert-Throws 'ファイルが無い' $getVersion @{ AssetsPath = (Join-Path $work 'missing-assets.json') }

    # --- Get-ReleaseBuildInfo.ps1（dotnet が要る。CI と開発の PC にはある）------------------
    # TargetFramework は MSBuild が評価した値を使う。先に条件付きの PropertyGroup が別の TargetFramework を書いていても、
    # 実際にビルドに使われる値（ここでは net10.0-windows）から系列を決めること
    $buildInfo = Join-Path $scripts 'Get-ReleaseBuildInfo.ps1'
    $projectDir = Join-Path $work 'proj'
    New-Item -ItemType Directory -Path $projectDir | Out-Null
    $csproj = Join-Path $projectDir 'Probe.csproj'
    [IO.File]::WriteAllText($csproj, @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup Condition="'$(Configuration)' == 'NotUsed'">
    <TargetFramework>net9.0-windows</TargetFramework>
  </PropertyGroup>
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
  </PropertyGroup>
</Project>
'@, (New-Object System.Text.UTF8Encoding($false)))
    try {
        if (-not (Test-Path -LiteralPath $buildInfo)) { throw "スクリプトが無い: $buildInfo" }
        $info = & $buildInfo -ProjectPath $csproj
        if ($info.Channel -ne '10.0') { throw "Channel が '$($info.Channel)'（期待 '10.0'）" }
        if (-not ([IO.Path]::IsPathRooted($info.AssetsPath) -and $info.AssetsPath.EndsWith('project.assets.json'))) {
            throw "AssetsPath が '$($info.AssetsPath)'"
        }
        Write-Host 'OK   系列は評価した TargetFramework から'
    }
    catch {
        Write-Host "FAIL 系列は評価した TargetFramework から : $($_.Exception.Message)"
        $script:failures++
    }
}
finally {
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}

if ($script:failures -gt 0) {
    Write-Host "失敗: $($script:failures) 件"
    exit 1
}
Write-Host 'すべて成功'
exit 0
