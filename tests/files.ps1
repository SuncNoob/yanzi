# files.ps1 : who asks for a file gets one; pictures get into Word and PDF; what is said when it is stuck. Without a model, without the screen. Prints ok or WRONG for each.
$OutputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false); $y = Split-Path -Parent $PSScriptRoot; $script:bad = 0; $n = "`n"
$as = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$y\yanzi.exe")); $any = [Reflection.BindingFlags]'Static,Public,NonPublic,Instance'; $make = $as.GetType('Yanzi.Make'); $mind = $as.GetTypes() | Where-Object { $_.GetField('wants9', $any) } | Select-Object -First 1
function Say($name, $good, $got) { if ($good) { "ok     $name" } else { $script:bad++; "WRONG  $name : $got" } }
function Call($m, $a) { try { , $make.GetMethod($m, $any).Invoke($null, [object[]]$a) } catch { "MISS $($_.Exception.GetBaseException().Message)" } }
$wants = $mind.GetField('wants9', $any).GetValue($null)
foreach ($s in '打开小红书，搜元旦假期的搞笑埂给我写一个汇总word', '搜索最热香水产品，写一个word推荐带图片的', '写一个word给我。内容要多。', '给我一份Excel', '写个ppt', '弄个PDF给我', '来一份幻灯片') { Say "a file: $s" $wants.IsMatch($s) 'not seen' }
foreach ($s in '这句话什么意思', '帮我想一句回复', '今天天气怎么样', 'what does password mean') { Say "no file: $s" (-not $wants.IsMatch($s)) 'taken for a file' }
$plain = $mind.GetMethod('Plainly9', $any)
foreach ($c in @('save {稿} -> C:\a\汇总.docx', '他没有说要文件，没有存。把结果直接写在 答： 里，他想存会说', '「汇总.docx」没有存成'), @('save {稿} -> C:\a\汇总.docx', '没有存成：它正被「Word」占着。不要问他，也不要去关它', '「汇总.docx」没有存成：它正被「Word」占着'), @('click 「登录」', '先 open 要登录的网页', '同一个地方试了几次都没成')) { $g = $plain.Invoke($null, @($c[0], $c[1])); Say "stuck: $($c[2])" ($g -eq $c[2]) $g }
$t = Join-Path $env:TEMP "yanzi-files-$PID"; New-Item -ItemType Directory -Force $t | Out-Null; Add-Type -AssemblyName System.Drawing, System.IO.Compression.FileSystem
try {
  foreach ($k in @('一.png', 1440, 852), @('二 (1).jpg', 300, 900)) { $b = [Drawing.Bitmap]::new($k[1], $k[2]); $g = [Drawing.Graphics]::FromImage($b); $g.Clear([Drawing.Color]::Tomato); $g.Dispose(); $b.Save("$t\$($k[0])", $(if ($k[0] -match 'png') { [Drawing.Imaging.ImageFormat]::Png } else { [Drawing.Imaging.ImageFormat]::Jpeg })); $b.Dispose() }
  $text = "# 两张图${n}第一张${n}![一](C:\)${n}- ![二]($t\二 (1).jpg)${n}| 甲 | 乙 |${n}| 1 | 2 |${n}完".Replace('(C:\)', "($t\一.png)")
  $w = Call 'Word' @($text); if ($w -is [byte[]]) {
    [IO.File]::WriteAllBytes("$t\a.docx", $w); $z = [IO.Compression.ZipFile]::OpenRead("$t\a.docx"); $names = @($z.Entries | ForEach-Object FullName); $r = [IO.StreamReader]::new($z.GetEntry('word/document.xml').Open()); $x = [xml]$r.ReadToEnd(); $r.Close(); $r = [IO.StreamReader]::new($z.GetEntry('word/_rels/document.xml.rels').Open()); $l = [xml]$r.ReadToEnd(); $r.Close(); $z.Dispose()
    $pics = @($x.SelectNodes("//*[local-name()='blip']")); Say 'two pictures in Word' ($pics.Count -eq 2 -and @($names -match '^word/media/').Count -eq 2 -and -not $x.OuterXml.Contains('![')) "$($pics.Count) $names"
    Say 'every picture is tied' (@($pics | Where-Object { $id = $_.GetAttribute('embed', 'http://schemas.openxmlformats.org/officeDocument/2006/relationships'); $l.Relationships.Relationship | Where-Object { $_.Id -eq $id -and $names -contains "word/$($_.Target)" } }).Count -eq 2) $l.OuterXml
    $e = @($x.SelectNodes("//*[local-name()='extent']")); Say 'they keep their shape and fit the page' ([math]::Abs([double]$e[0].cx / $e[0].cy - 1440 / 852) -lt 0.01 -and [long]$e[0].cx -le 5731510 -and [long]$e[1].cy -le 5400000) "$($e[0].cx) $($e[0].cy) $($e[1].cy)"
  } else { Say 'two pictures in Word' $false $w }
  $p = Call 'Pdf' @($text); $s = if ($p -is [byte[]]) { [Text.Encoding]::GetEncoding(28591).GetString($p) } else { "$p" }; Say 'two pictures in a PDF' ([regex]::Matches($s, '/Subtype\s*/Image').Count -ge 2) $s.Substring(0, [Math]::Min(200, $s.Length))
  foreach ($k in @("![x]($t\gone.png)", '没有这张图'), @('![x](https://example.com/a.jpg)', '还在网上')) { $g = Call 'Word' @($k[0]); Say "it says so: $($k[1])" ("$g" -match $k[1]) "$g" }
  Say 'counted' ((Call 'Pictures' @($text)) -eq 2) (Call 'Pictures' @($text))
} finally { Remove-Item -Recurse -Force -LiteralPath $t -ErrorAction SilentlyContinue }
if ($script:bad) { "$($script:bad) WRONG"; exit 1 } else { 'all well' }
