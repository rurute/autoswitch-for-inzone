<#
.SYNOPSIS
  exe に入った .NET ランタイムの版が、その系列で Microsoft が公開している最新のランタイムより古くないかを確かめる（Issue #16）。
  New-ReleaseZip.ps1 から呼ぶ。古ければ、または確かめられなければ（取得の失敗・形の違い）、例外で止まる。

.DESCRIPTION
  最新の版は Microsoft の release metadata（releases.json）の latest-runtime。版は [version] として比べる（文字列では比べない）。
  古いランタイムで配らないための確かめなので、確かめられないときは通さない。

.PARAMETER RuntimeVersion
  exe に入ったランタイムの版（例: 10.0.16）。

.PARAMETER Channel
  系列（例: 10.0）。

.PARAMETER MetadataUri
  releases.json の URI。既定は https://builds.dotnet.microsoft.com/dotnet/release-metadata/<Channel>/releases.json。

.PARAMETER MetadataPath
  releases.json のファイルのパス（テスト用）。MetadataUri の代わりに使う。
#>
[CmdletBinding(DefaultParameterSetName = 'Uri')]
param(
    [Parameter(Mandatory = $true)]
    [string]$RuntimeVersion,

    [Parameter(Mandatory = $true)]
    [string]$Channel,

    [Parameter(ParameterSetName = 'Uri')]
    [string]$MetadataUri,

    [Parameter(Mandatory = $true, ParameterSetName = 'Path')]
    [string]$MetadataPath
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$runtime = $null
if (-not [version]::TryParse($RuntimeVersion, [ref]$runtime)) {
    throw "exe のランタイムの版 '$RuntimeVersion' を版として読めない"
}

if ($PSCmdlet.ParameterSetName -eq 'Path') {
    $source = $MetadataPath
    try {
        $metadata = Get-Content -LiteralPath $MetadataPath -Raw -Encoding UTF8 | ConvertFrom-Json
    }
    catch {
        throw "$Channel の release metadata を読めない（$source）: $($_.Exception.Message)"
    }
}
else {
    if (-not $MetadataUri) {
        $MetadataUri = "https://builds.dotnet.microsoft.com/dotnet/release-metadata/$Channel/releases.json"
    }
    $source = $MetadataUri
    try {
        $metadata = Invoke-RestMethod -Uri $MetadataUri -UseBasicParsing
    }
    catch {
        throw "$Channel の release metadata を取得できない（$source）: $($_.Exception.Message)"
    }
}

$property = $metadata.PSObject.Properties['latest-runtime']
if (-not $property -or -not $property.Value) {
    throw "$Channel の release metadata に latest-runtime が無い（$source）"
}
$latestText = [string]$property.Value
$latest = $null
if (-not [version]::TryParse($latestText, [ref]$latest)) {
    throw "$Channel の release metadata の latest-runtime '$latestText' を版として読めない（$source）"
}

if ($runtime -lt $latest) {
    throw "exe のランタイム $RuntimeVersion が $Channel の最新 $latestText より古い。global.json の SDK を上げる PR をマージしてから、タグを打ち直すこと（docs/release.md）"
}
Write-Host "runtime: $RuntimeVersion（$Channel の最新 $latestText）: OK"
