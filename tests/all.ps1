# all.ps1 : the checks that need no model, no internet and no screen, all at the same time. Build first. Ends with "all well", or with the lines that are wrong.
$OutputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false); $bad = 0
if (-not (Test-Path (Join-Path (Split-Path -Parent $PSScriptRoot) 'yanzi.exe'))) { 'build first: build.ps1'; exit 1 }
$running = foreach ($t in 'plans', 'tables', 'gate') {
  $out = Join-Path $env:TEMP "yanzi-$t-$PID.out"
  @{ Name = $t; Out = $out; Of = Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSScriptRoot\$t.ps1`"" -RedirectStandardOutput $out -WindowStyle Hidden -PassThru }
}
foreach ($r in $running) {
  $r.Of.WaitForExit(); $said = @(Get-Content $r.Out -Encoding UTF8); Remove-Item $r.Out; $ok = @($said -match '^ok').Count
  if ("$($said[-1])" -match 'all well$') { "$($said[-1]), $ok checks" } else { $bad++; "$($r.Name) :"; $said -match 'WRONG' }
}
if ($bad) { exit 1 } else { 'all well' }
