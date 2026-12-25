# talk.ps1 : what people mean by the short things they say while something is being done or after it: go on, not that one, back to the other thing. Without a model, the screen or the internet. talk.txt has what was going on, the words, and what must come of them.
$OutputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false); $y = Split-Path -Parent $PSScriptRoot
$said = @((& "$y\yanzi.exe" desk "$PSScriptRoot\talk.txt" | Out-String -Width 4000) -replace "`r", '' -split "`n" | Where-Object { $_ }); $said | ForEach-Object { if ($_ -match '^ok' -or $_ -match ' words, \d+ wrong$') { $_ } else { "WRONG  $_" } }
if ("$($said[-1])" -match '\D0 wrong$') { 'talk all well' } else { 'some WRONG' }
