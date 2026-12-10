<#
.SYNOPSIS
  リリースの publish（Release、win-x64、Native AOT）について、MSBuild が評価した値から、restore の記録（project.assets.json）の場所と
  .NET の系列（TargetFramework の net10.0-windows → 10.0）を返す（Issue #16）。New-ReleaseZip.ps1 から呼ぶ。読めなければ例外で止まる。

.DESCRIPTION
  csproj の XML を直接読まず、dotnet msbuild -getProperty で評価後の値を聞く。条件付きの PropertyGroup や Directory.Build.props、
  UNC からのビルドで出力が移る場合（UseArtifactsOutput）も、実際のビルドと同じ値になる。
  -getProperty を 2 つ渡すと、MSBuild は {"Properties":{...}} の JSON で答える。

.PARAMETER ProjectPath
  App の csproj のパス。

.OUTPUTS
  AssetsPath（project.assets.json の絶対パス）と Channel（例: 10.0）を持つオブジェクト。
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ProjectPath
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$output = & dotnet msbuild $ProjectPath -getProperty:ProjectAssetsFile -getProperty:TargetFramework -p:Configuration=Release -p:RuntimeIdentifier=win-x64 -p:PublishAot=true
if ($LASTEXITCODE -ne 0) {
    throw "MSBuild から ProjectAssetsFile と TargetFramework を取れない（終了コード $LASTEXITCODE）: $ProjectPath"
}
$text = ($output | Out-String).Trim()
try {
    $properties = ($text | ConvertFrom-Json).Properties
}
catch {
    throw "MSBuild の出力を JSON として読めない: $text"
}

$assetsProperty = $properties.PSObject.Properties['ProjectAssetsFile']
$assetsPath = if ($assetsProperty) { [string]$assetsProperty.Value } else { '' }
if (-not ([IO.Path]::IsPathRooted($assetsPath) -and $assetsPath.EndsWith('project.assets.json'))) {
    throw "MSBuild の ProjectAssetsFile が project.assets.json の絶対パスではない: '$assetsPath'"
}

$frameworkProperty = $properties.PSObject.Properties['TargetFramework']
$targetFramework = if ($frameworkProperty) { [string]$frameworkProperty.Value } else { '' }
if ($targetFramework -notmatch '^net(\d+\.\d+)') {
    throw "MSBuild の TargetFramework '$targetFramework' から .NET の系列を読めない"
}

[pscustomobject]@{
    AssetsPath = $assetsPath
    Channel    = $Matches[1]
}
