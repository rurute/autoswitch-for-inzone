<#
.SYNOPSIS
  publish の restore の記録（project.assets.json）から、Native AOT のランタイムパック（exe に入るランタイム）の版を返す（Issue #16）。
  New-ReleaseZip.ps1 から呼ぶ。読めなければ例外で止まる。

.DESCRIPTION
  -r win-x64 -p:PublishAot=true で restore すると、project.frameworks の downloadDependencies に
  Microsoft.NETCore.App.Runtime.NativeAOT.win-x64 が "[10.0.16, 10.0.16]" の形で記録される。NuGet のキャッシュのフォルダではなく、
  この記録を見るので、キャッシュに残っている別の版に左右されない。

.PARAMETER AssetsPath
  project.assets.json のパス（MSBuild の ProjectAssetsFile）。
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$AssetsPath
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$packName = 'Microsoft.NETCore.App.Runtime.NativeAOT.win-x64'

if (-not (Test-Path -LiteralPath $AssetsPath -PathType Leaf)) {
    throw "restore の記録が無い: $AssetsPath"
}
$assets = Get-Content -LiteralPath $AssetsPath -Raw -Encoding UTF8 | ConvertFrom-Json

$frameworks = @($assets.project.frameworks.PSObject.Properties)
if ($frameworks.Count -ne 1) {
    throw "restore の記録の project.frameworks がちょうど 1 つではない（$($frameworks.Count) 個）: $AssetsPath"
}

$dependencies = $frameworks[0].Value.PSObject.Properties['downloadDependencies']
$packs = @(if ($dependencies) { @($dependencies.Value) | Where-Object { $_.name -ieq $packName } })
if ($packs.Count -ne 1) {
    throw "restore の記録に $packName がちょうど 1 つではない（$($packs.Count) 個。-r win-x64 -p:PublishAot=true の publish の記録か）: $AssetsPath"
}

$range = [string]$packs[0].version
if ($range -notmatch '^\[\s*([^,\s]+)\s*,\s*([^\]\s]+)\s*\]$' -or $Matches[1] -ne $Matches[2]) {
    throw "$packName の版が 1 つに決まっていない: $range"
}
return $Matches[1]
