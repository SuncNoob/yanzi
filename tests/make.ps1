# make.ps1 : the files the program writes itself: Word, Excel, PDF, pictures, and the few lines of JavaScript it runs. Also who made a program and where it came from. Each is made and read again. Without a model and without the screen. Prints ok or WRONG for each.
$OutputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false); $y = Split-Path -Parent $PSScriptRoot; $utf = [Text.UTF8Encoding]::new($false); $script:bad = 0; $n = "`n"; $q = '"'
$as = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$y\yanzi.exe")); $any = [Reflection.BindingFlags]'Static,Public,NonPublic,Instance'; $make = $as.GetType('Yanzi.Make'); $paper = $as.GetType('Yanzi.Paper'); $stock = $as.GetType('Yanzi.Stock'); $run = $as.GetType('Yanzi.Script').GetMethod('Run', $any)
function Say($name, $good, $got) { if ($good) { "ok     $name" } else { $script:bad++; $g = "$got"; "WRONG  $name : $($g.Substring(0, [Math]::Min(500, $g.Length)) -replace "`n", ' / ')" } }
function Call($m, $a) { try { , $make.GetMethod($m, $any).Invoke($null, [object[]]$a) } catch { "MISS $($_.Exception.GetBaseException().Message)" } }
function Read1($p) { $s = $paper.GetMethod('Of', $any).Invoke($null, @($p, $null)); "$($stock.GetProperty('Text').GetValue($s, $null))`n$(@($stock.GetField('Sure', $any).GetValue($s)) -join "`n")" }
$t = Join-Path $env:TEMP "yanzi-make-$PID"; New-Item -ItemType Directory -Force $t | Out-Null
try {
  # a calendar file
  $r = Call 'Diary' @("BEGIN:VCALENDAR`r`nVERSION:2.0`r`nBEGIN:VEVENT`r`nSUMMARY:甲`r`nBEGIN:VALARM`r`nTRIGGER:-PT30M`r`nEND:VALARM`r`nEND:VEVENT`r`nBEGIN:VEVENT`r`nUID:7`r`nDTSTAMP:20261224T000000Z`r`nSUMMARY:乙`r`nEND:VEVENT`r`nEND:VCALENDAR")
  Say 'a calendar file' ([regex]::Matches($r, '(?m)^UID:').Count -eq 2 -and [regex]::Matches($r, '(?m)^DTSTAMP:\d{8}T\d{6}Z').Count -eq 2 -and $r -match 'UID:7' -and $r -match 'SUMMARY:甲' -and [regex]::Matches($r, 'END:VEVENT').Count -eq 2) $r
  # Word
  [IO.File]::WriteAllBytes("$t\a.docx", (Call 'Word' @("# 会议纪要${n}${n}周五 15:00，**305** 室 <A&B>${n}- 演示稿：沈青${n}- 访客证：周砚${n}| 事 | 谁 |${n}|---|---|${n}| 订会议室 | 陆遥 |${n}完"))); $r = Read1 "$t\a.docx"
  Say 'a Word file' ($r -match "会议纪要${n}周五 15:00，305 室 <A&B>" -and $r -match '订会议室\t陆遥') $r
  $swap = [Collections.Generic.List[Collections.Generic.KeyValuePair[string,string]]]::new(); $swap.Add([Collections.Generic.KeyValuePair[string,string]]::new('周五 15:00，305', '周四 16:30，302')); $swap.Add([Collections.Generic.KeyValuePair[string,string]]::new('陆遥', '贺兰')); $e = $make.GetMethod('Edited', $any).Invoke($null, [object[]]@("$t\a.docx", $swap.PSObject.BaseObject)); [IO.File]::WriteAllBytes("$t\b.docx", $e); $r = Read1 "$t\b.docx"
  Say 'words changed that lie in several pieces' ($r -match '周四 16:30，302 室' -and $r -match '订会议室\t贺兰' -and $r -match '演示稿：沈青') $r
  # Excel
  [IO.File]::WriteAllBytes("$t\a.xlsx", (Call 'Excel' @("品名,数量,单价,金额,日期,手机,占比${n}打印纸,20,25,=B2*C2,2026-12-01,13800001234,12.5%${n}${q}墨盒,黑${q},3,${q}1,360.5${q},=B3*C3,2026/12/2,013900005678,50%${n}合计,,,=SUM(D2:D3),,,"))); Add-Type -AssemblyName System.IO.Compression.FileSystem; $z = [IO.Compression.ZipFile]::OpenRead("$t\a.xlsx"); $x = (New-Object IO.StreamReader($z.GetEntry('xl/worksheets/sheet1.xml').Open())).ReadToEnd(); $z.Dispose()
  Say 'a workbook: numbers, formulas, days, and telephone numbers as words' ($x -match '<c r="B2"><v>20</v>' -and $x -match '<c r="D2"><f>B2\*C2</f>' -and $x -match '<c r="C3" s="3"><v>1360.5</v>' -and $x -match '<c r="E2" s="2"><v>46357</v>' -and $x -match '<c r="F2" t="inlineStr">' -and $x -match '<c r="G2" s="4"><v>0.125</v>') $x
  $a = [object[]]@("$t\a.xlsx", 'B2 = 40; 表!A3 = 墨盒（彩）；C3 = 1,000', 0, [Collections.Generic.List[string]]::new().PSObject.BaseObject); $e = $make.GetMethod('Cells', $any).Invoke($null, $a); [IO.File]::WriteAllBytes("$t\b.xlsx", $e); $r = Read1 "$t\b.xlsx"
  Say 'a few cells filled anew, and the total reckoned again' ($a[2] -eq 3 -and $r -match '墨盒（彩）' -and $r -match '1000' -and $r -match '合计\t+4000') $r
  try { $null = $make.GetMethod('Cells', $any).Invoke($null, [object[]]@("$t\a.xlsx", '没有!B2 = 4', 0, [Collections.Generic.List[string]]::new().PSObject.BaseObject)); $r = 'did it' } catch { $r = $_.Exception.GetBaseException().Message }; Say 'a sheet that is not there' ($r -match '没有叫「没有」的工作表，有：表') $r
  # PDF
  $b = Call 'Pdf' @("# 通知${n}- 周五停水${n}| 楼 | 时间 |${n}| 3 栋 | 9:00 |"); if ($b -is [string]) { Say 'a PDF' $false $b } else { [IO.File]::WriteAllBytes("$t\a.pdf", $b); $r = Read1 "$t\a.pdf"; Say 'a PDF' ([Text.Encoding]::ASCII.GetString($b, 0, 5) -eq '%PDF-' -and $r -match '周五停水') "$($b.Length) $r" }
  [IO.File]::WriteAllText("$t\p.html", '<meta charset="utf-8"><style>h1{color:green}</style><h1>藤椅保养</h1><table border=1><tr><td>除尘</td><td>每周</td></tr></table>', $utf); $b = Call 'Printed' @("$t\p.html"); if ($b -is [string]) { Say 'a page printed as it is' $false $b } else { [IO.File]::WriteAllBytes("$t\p.pdf", $b); $r = Read1 "$t\p.pdf"; Say 'a page printed as it is' ($r -match '藤椅保养' -and $r -match '每周') $r }
  # where a program came from and who signed it
  Copy-Item (Get-ChildItem "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Google\Chrome\Application\chrome.exe" -ErrorAction SilentlyContinue | Select-Object -First 1).FullName "$t\good.exe"; $r = Read1 "$t\good.exe"; Say 'a true signature' ($r -match '有真的数字签名，签的是「(Microsoft Corporation|Google LLC)」') $r
  $b = [IO.File]::ReadAllBytes("$t\good.exe"); $b[$b.Length / 2] = $b[$b.Length / 2] -bxor 1; [IO.File]::WriteAllBytes("$t\bent.exe", $b); $r = Read1 "$t\bent.exe"; Say 'a file that was changed after it was signed' ($r -match '签名对不上') $r
  Copy-Item "$y\yanzi.exe" "$t\plain.exe"; Set-Content -LiteralPath "$t\plain.exe" -Stream Zone.Identifier -Value "[ZoneTransfer]`r`nZoneId=3`r`nReferrerUrl=http://www.example.com/a.html`r`nHostUrl=http://dl.example.com/x/setup.exe?t=1"; $r = Read1 "$t\plain.exe"; Say 'no signature, and where it was downloaded' ($r -match '没有数字签名' -and $r -match '来自 dl\.example\.com/x/setup\.exe，下载的那个页面是 www\.example\.com/a\.html') $r
  # pictures
  Add-Type -AssemblyName System.Drawing; $rnd = [Random]::new(7); $p = [Drawing.Bitmap]::new(2400, 1600); $g = [Drawing.Graphics]::FromImage($p); for ($i = 0; $i -lt 2500; $i++) { $c = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb($rnd.Next(256), $rnd.Next(256), $rnd.Next(256))); $g.FillEllipse($c, $rnd.Next(2400), $rnd.Next(1600), $rnd.Next(20, 160), $rnd.Next(20, 160)); $c.Dispose() }; $g.Dispose(); $p.Save("$t\big.png"); $p.Save("$t\big.jpg", [Drawing.Imaging.ImageFormat]::Jpeg); $p.Dispose()
  function Pic($f, $how, $end) { $a = [object[]]@("$t\$f", $how, $end, [Drawing.Size]::Empty); $b = $make.GetMethod('Picture', $any).Invoke($null, $a); $i = [Drawing.Image]::FromStream([IO.MemoryStream]::new($b)); $o = [pscustomobject]@{ Bytes = $b.Length; W = $i.Width; H = $i.Height; End = $a[2]; Is = $i.RawFormat }; $i.Dispose(); $o }
  $r = Pic 'big.jpg' '小于 200KB' '.jpg'; Say 'a picture under 200 KB' ($r.Bytes -le 204800 -and $r.Bytes -gt 100000) $r; $r = Pic 'big.png' '宽 1080 转 90' '.png'; Say 'narrower, and turned' ($r.H -gt $r.W -and $r.W -eq 1080) $r; $r = Pic 'big.png' '裁 295x413 不超过 60 KB' '.jpg'; Say 'cut for a passport' ($r.W -eq 295 -and $r.H -eq 413 -and $r.Bytes -le 61440) $r
  $l = [Collections.Generic.List[string]]::new(); $l.Add("$t\big.png"); $l.Add("$t\big.jpg"); $b = $make.GetMethod('Album', $any).Invoke($null, [object[]]@($l.PSObject.BaseObject, '')); [IO.File]::WriteAllBytes("$t\album.pdf", $b); $s = [Text.Encoding]::ASCII.GetString($b); Say 'two pictures as one PDF' ($s -match '/Count 2' -and $s.StartsWith('%PDF-1.4') -and $s.TrimEnd().EndsWith('%%EOF')) $b.Length
} finally { Remove-Item $t -Recurse -Force -ErrorAction SilentlyContinue }
# a few lines of JavaScript
function J($name, $code, $want, $texts) { $d = [Collections.Generic.Dictionary[string,string]]::new(); if ($texts) { foreach ($k in $texts.Keys) { $d[$k] = $texts[$k] } }; try { $r = $run.Invoke($null, [object[]]@($code.PSObject.BaseObject, $d.PSObject.BaseObject, 1500)) } catch { $r = 'MISS ' + $_.Exception.GetBaseException().Message }; Say "js: $name" ($r -match $want) $r }
J 'a loan' "let r = 0.031/12, n = 360, p = 1200000;${n}const m = p*r*Math.pow(1+r,n)/(Math.pow(1+r,n)-1);${n}print('每月', m.toFixed(2))" '^每月 5124\.20$' @{}
J 'the loan helpers' "const a = loan(1000000, 0.031, 360), m = loan(1200000, 3.1, 360).月供;${n}print(a.月供.toFixed(2), Math.round(a.利息), Math.round(months(1000000, 0.031, m)))" '^4270\.16 537259 272$' @{}
J 'a loan by what is paid a month' "const m = loan(1200000, 0.031, 360), k = loan(1000000, 0.031, m.月供), w = loan(1000000, 3.1, {月供: 100});${n}print(k.月数, Math.round(k.利息), Math.round(m.利息 - k.利息), w.月数, loan('100万', '3.1%', 360) ? 1 : 0)" '^272 39\d{4} 25\d{4} Infinity 1$' @{}
J 'a table with quotes and thousands' "let r = csv(甲);${n}print(r.length, r.reduce((s, x) => s + num(x['金额(元)']), 0));${n}print(toCsv(r.map(x => ({名: x.品名, 价: num(x['金额(元)'])}))))" '^3 3710\n名,价\n拿铁,1428' @{ '甲' = "品名,金额(元)${n}拿铁,${q}1,428${q}${n}美式,660 元${n}${q}可颂,大${q},${q}¥1,622.00${q}" }
J 'the same name again, and one of ours' "const 甲 = csv(甲);${n}const rows = 甲.length;${n}print(rows)" '^2$' @{ '甲' = "a,b${n}1,2${n}3,4" }
J 'lines that are ready' "let o = ['姓名,手机'];${n}o.push('沈青,' + phone('138-0000-1234'));${n}print(toCsv(o))" '^姓名,手机\n沈青,13800001234$' @{}
J 'telephone numbers' "print(['+86 139 0000 5678','0086-136-0000-5555','（138）0000 1234','一三六零零零零五五五五','１３８００００１２３４'].map(phone).join(' '))" '^13900005678 13600005555 13800001234 13600005555 13800001234$' @{}
J 'days' "print(days('2026-12-24','2027/2/17'), ymd('2026年3月5日'), days('2028-02-28','2028-03-01'))" '^55 2026-03-05 2$' @{}
J 'numbers' "print(num('1.2万'), num('(1,200)'), num('12.5%'), num('—'), num('￥3,000.50'), num('约 30 元'), num(''))" '^12000 -1200 0.125 0 3000.5 30 0$' @{}
J 'a value and no print' "csv(甲).map(r => r.b).join('+')" '^2\+4$' @{ '甲' = "a,b${n}1,2${n}3,4" }
J 'return' "const x = 6*7;${n}return x" '^42$' @{}
J 'a mistake in line 2' "let a = 1;${n}let b = a +* 2;" 'MISS js 第 2 行写错了' @{}
J 'an error while it runs' "let a = 1;${n}let b = null;${n}print(b.c)" 'MISS js 第 3 行出错' @{}
J 'nothing printed' 'let a = 1;' 'MISS js 跑完了' @{}
J 'nothing of the computer is there' "print(typeof require, typeof fetch, typeof XMLHttpRequest, typeof ActiveXObject, typeof WScript, typeof window, typeof process)" '^(undefined ?){7}$' @{}
J 'a workbook with a title above the table' "print(csv(甲).length, csv(甲)[0].品名)" '^2 货 1$' @{ '甲' = "【工作表 采购】${n}采购单${n}品名`t金额${n}货 1`t500${n}货 2`t480" }
J 'for ever' 'while (true) {}' 'MISS js 跑了 1 秒还没有完' @{}
if ($script:bad) { "$($script:bad) WRONG" } else { 'make all well' }
