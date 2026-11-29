$ErrorActionPreference = 'Continue'
$exe = $args[0]
$script = Join-Path $PWD 'scripts\Test-ReleaseTag.ps1'
$fail = 0
function Run($name, $tag, $commit, $expCode, $expOut) {
  Write-Host "=== case $name ($exe): -Tag $tag -Commit $commit"
  $o = @(& $exe -NoProfile -ExecutionPolicy Bypass -File $script -Tag $tag -Commit $commit 2>&1)
  $code = $LASTEXITCODE
  Write-Host "exit code: $code"
  Write-Host "output:"
  $o | ForEach-Object { Write-Host "  [$_]" }
  $ok = ($code -eq $expCode)
  if ($null -ne $expOut) {
    $ok = $ok -and (@($o).Count -eq 1) -and ("$($o[0])" -ceq $expOut)
  }
  if ($ok) { Write-Host "RESULT $name PASS" } else { Write-Host "RESULT $name FAIL"; $script:fail++ }
}
Run 'a' 'v0.1.0' 'origin/main' 0 '0.1.0'
Run 'b' 'v0.1.1' 'origin/main' 1 $null
Run 'c' 'v0.1.0' 'HEAD' 1 $null
(Get-Content Directory.Build.props -Raw) -replace '<Version>[^<]*</Version>', '<Version>0.2.0-rc1</Version>' | Set-Content Directory.Build.props -NoNewline
Get-Content Directory.Build.props | Select-String Version
Run 'd1' 'v0.2.0-rc1' 'origin/main' 0 '0.2.0-rc1'
Run 'd2' 'v0.2.0' 'origin/main' 1 $null
git checkout -- Directory.Build.props
Run 'e1' '0.1.0' 'origin/main' 1 $null
Run 'e2' 'V0.1.0' 'origin/main' 1 $null
if ($fail -gt 0) { Write-Host "$fail case(s) failed"; exit 1 }
exit 0
