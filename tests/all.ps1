# all.ps1 : the checks that need no model, no internet and no screen, five at a time. Build first. Ends with "all well", or with the lines that are wrong.
$OutputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false); $bad = 0
if (-not (Test-Path (Join-Path (Split-Path -Parent $PSScriptRoot) 'yanzi.exe'))) { 'build first: build.ps1'; exit 1 }
$rounds = ('plans', 'tables', 'gate', 'facts', 'js'), ('make', 'more', 'cells', 'pages', 'later'), ('slim', 'deck', 'codes', 'fuzz', 'talk'), ('stall', 'files', 'lessons', 'seen')
foreach ($round in $rounds) {
  $running = foreach ($t in $round) {
    $out = Join-Path $env:TEMP "yanzi-$t-$PID.out"; $with = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSScriptRoot\$t.ps1`"") + @(if ($t -eq 'slim') { '-Quick' })
    @{ Name = $t; Out = $out; Of = Start-Process powershell -ArgumentList $with -RedirectStandardOutput $out -WindowStyle Hidden -PassThru }
  }
  foreach ($r in $running) {
    $r.Of.WaitForExit(); $said = @(Get-Content $r.Out -Encoding UTF8); Remove-Item $r.Out; $ok = @($said -match '^ok').Count
    if ("$($said[-1])" -match 'all well$') { "$($r.Name) all well, $ok checks" } else { $bad++; "$($r.Name) :"; $said -match 'WRONG' }
  }
}
if ($bad) { exit 1 } else { 'all well' }
