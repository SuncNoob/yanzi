# later.ps1 : what is to be said at its time: how the time is understood, when it comes round again, what is due, what is forgotten. Without a model and without the screen. Prints ok or WRONG for each.
$OutputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false); $y = Split-Path -Parent $PSScriptRoot; $script:bad = 0
$as = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$y\yanzi.exe")); $any = [Reflection.BindingFlags]'Static,Public,NonPublic,Instance'
$later = $as.GetType('Yanzi.Later'); $box = Join-Path $env:TEMP 'yanzi-later.txt'; Remove-Item -LiteralPath $box -ErrorAction SilentlyContinue; $later.GetField('Place', $any).SetValue($null, $box)
function Say($name, $good, $got) { if ($good) { "ok     $name" } else { $script:bad++; "WRONG  $name : $got" } }
function Raw($m, $a) { try { , $later.GetMethod($m, $any).Invoke($null, [object[]]$a) } catch { "MISS $($_.Exception.GetBaseException().Message)" } }
$now = [datetime]'2026-12-25 14:20:30'          # a Friday

# the time as it is said, and as it is understood
foreach ($c in @(
    @('2026-12-28 15:00 开会，带上样品', '2026-12-28 15:00||开会，带上样品'), @('2026年12月28日 周一 09:05 交表', '2026-12-28 09:05||交表'), @('30 分钟后 关火', '2026-12-25 14:51||关火'), @('2小时后，取快递。', '2026-12-25 16:21||取快递'),
    @('15:00 开会', '2026-12-25 15:00||开会'), @('9:00 吃药', '2026-12-26 09:00||吃药'), @('每天 22:30 睡觉', '2026-12-25 22:30|每天|睡觉'), @('每日 8:00：喝水', '2026-12-26 08:00|每天|喝水'), @('工作日 9:00 打卡', '2026-12-28 09:00|工作日|打卡'), @('每个工作日 18:00 写日报', '2026-12-25 18:00|工作日|写日报'),
    @('每周一 9:00 交周报', '2026-12-28 09:00|每周一|交周报'), @('每周一、三、五 7:30 跑步', '2026-12-28 07:30|每周一三五|跑步'), @('每周二到周四 10:00 盘点', '2026-12-29 10:00|每周二三四|盘点'), @('每星期天 20:00 给妈妈打电话', '2026-12-27 20:00|每周日|给妈妈打电话'), @('周末 10:00 浇花', '2026-12-26 10:00|每周六日|浇花'),
    @('每月5日 9:00 交房租', '2027-01-05 09:00|每月5日|交房租'), @('每月31号 9:00 对账', '2026-12-31 09:00|每月31日|对账'), @('每年3月8日 8:00 妈妈生日', '2027-03-08 08:00|每年3月8日|妈妈生日'))) {
    Remove-Item -LiteralPath $box -ErrorAction SilentlyContinue; $said = Raw 'Set' @($c[0], $now); $l = if (Test-Path $box) { @([IO.File]::ReadAllLines($box))[0] }; $x = "$l" -split "`t"; Say $c[0] (($x -join '|') -eq $c[1] -and $said -like '记下了：*') "$l / $said" }
foreach ($c in @(@('2026-12-20 9:00 过去的事', '已经过了'), @('2026-02-30 9:00 没有的一天', '没有这一天'), @('有空的时候 收衣服', '没有看懂什么时候'), @('每月40日 9:00 收租', '没有看懂是哪几天'))) { $r = Raw 'Set' @($c[0], $now); Say $c[0] ($r -like "MISS *$($c[1])*") $r }

# when it comes round again
foreach ($c in @(@('每月31日', '9:00', '2027-01-31 09:00', '2027-02-28 09:00'), @('工作日', '9:00', '2026-12-25 09:00', '2026-12-28 09:00'), @('每年2月29日', '9:00', '2027-02-28 09:00', '2028-02-29 09:00'), @('每周六日', '10:00', '2026-12-26 10:00', '2026-12-27 10:00'), @('每天', '0:00', '2026-12-31 00:00', '2027-01-01 00:00'))) { $r = Raw 'Next' @($c[0], [timespan]$c[1], [datetime]$c[2]); Say "$($c[0]) after $($c[2])" ($r.ToString('yyyy-MM-dd HH:mm') -eq $c[3]) $r }

# what is due is given out once; what comes round again stays
Remove-Item -LiteralPath $box -ErrorAction SilentlyContinue; $null = Raw 'Set' @('15:00 开会', $now); $null = Raw 'Set' @('每天 15:00 喝水', $now); $null = Raw 'Set' @('16:00 取快递', $now); $null = Raw 'Set' @('15:00 开会', $now)
Say 'the same thing twice is kept once' (@([IO.File]::ReadAllLines($box)).Count -eq 3) ([IO.File]::ReadAllText($box)); Say 'not yet' ((Raw 'Due' @([datetime]'2026-12-25 14:59:59')).Count -eq 0) ''
$d = Raw 'Due' @([datetime]'2026-12-25 15:00:01'); $w = @($d | ForEach-Object { $_.GetType().GetField('Text').GetValue($_) }) -join '|'; Say 'two are due' ($w -eq '开会|喝水' -or $w -eq '喝水|开会') $w; $d = Raw 'Due' @([datetime]'2026-12-25 15:00:05'); Say 'only once' ($d.Count -eq 0) $d.Count
$d = Raw 'Due' @([datetime]'2026-12-29 08:00:00'); $w = @($d | ForEach-Object { $_.GetType().GetField('Text').GetValue($_) }) -join '|'; Say 'what was missed is said once, not four times' ($w -eq '喝水|取快递' -or $w -eq '取快递|喝水') $w; $r = [IO.File]::ReadAllText($box); Say 'the next time is ahead' ($r -like '2026-12-29 15:00*每天*喝水*') $r

# forgetting, and taking that back
$null = Raw 'Set' @('2026-12-30 9:00 交表', $now); $r = Raw 'Drop' @('交表'); Say 'forgotten' ($r -eq '取消了：交表' -and [IO.File]::ReadAllText($box) -notlike '*交表*') $r; $r = Raw 'Drop' @('搬家'); Say 'nothing of that name' ($r -like 'MISS 没有记着「搬家」*喝水*') $r; $null = Raw 'Set' @('2026-12-30 9:00 喝水泡茶', $now); $r = Raw 'Drop' @('喝水泡'); Say 'half a name' ($r -eq '取消了：喝水泡茶') $r; $r = Raw 'Drop' @('全部'); Say 'all of them' ($r -eq '取消了：喝水' -and @([IO.File]::ReadAllLines($box)).Count -eq 0) $r
$s = Raw 'List' @(); Say 'an empty list says so' ($s.GetType().GetField('Title', $any).GetValue($s) -eq '他还没有让你到点提醒过什么') ''
$null = Raw 'Set' @("2026-12-30 9:00 第一行`n第二行", $now); $d = Raw 'Due' @([datetime]'2026-12-30 09:00:00'); Say 'two lines stay two' ($d[0].GetType().GetField('Text').GetValue($d[0]) -eq "第一行`n第二行") ''
Remove-Item -LiteralPath $box -ErrorAction SilentlyContinue

# which wishes are about it, and how many pages were asked for
$must = $as.GetType('Yanzi.Pilot').GetMethods($any) | Where-Object { $_.Name -eq 'Must9' } | Select-Object -First 1; foreach ($g in '三点提醒我开会', '半小时后叫我', '每天早上九点提醒我打卡', '明早八点叫我起床', '取消开会的提醒', '我有哪些提醒', '打卡的提醒不要了', '10 分钟后喊我一声', '到点叫我') { Say "a wish: $g" ($must.Invoke($null, @($g))) '' }
$paged = $as.GetType('Yanzi.Pilot').GetMethod('Leaves9', $any); foreach ($c in @(@('用 a.csv 做 3 页 PPT', 4, $true), @('用 a.csv 做 3 页 PPT', 3, $false), @('做成 PPT，不超过 8 页', 7, $false), @('做成 PPT，不超过 8 页', 9, $true), @('做成 PPT，8 页以内', 9, $true), @('做个 10 页左右的 PPT', 11, $false), @('把第 3 页改成表格', 6, $false), @('把讨论做成 PPT', 6, $false))) { $r = $paged.Invoke($null, @($c[0], "，一共 $($c[1]) 页")); Say "$($c[0]) : $($c[1])" (($r.Length -gt 0) -eq $c[2]) $r }

# how a text is parted into pages
$deck = $as.GetType('Yanzi.Deck').GetMethod('Read', $any); function Titles($t) { $s = $deck.Invoke($null, @($t)); @($s | ForEach-Object { $_.GetType().GetField('Title', $any).GetValue($_) }) -join '|' }; $n = "`n"
foreach ($c in @(@("### 第1页${n}# 一${n}- a${n}### 第2页${n}# 二${n}- b", '一|二'), @("第 1 页${n}今年的数${n}- a${n}${n}第 2 页${n}明年的事${n}- b", '今年的数|明年的事'), @("【第1页】${n}**开场**${n}【第2页】${n}- 要点在前${n}- b", '开场|要点在前'), @("# 一${n}- a${n}# 二${n}- 第 2 页见表", '一|二'), @("# 封面：新年礼盒${n}${n}# 第2页：去年${n}- a", '新年礼盒|去年'), @("### 封面${n}# 周报${n}- 12月${n}${n}### 整体${n}# 涨了${n}- a${n}### 对比${n}# 总店领跑${n}- b", '周报|涨了|总店领跑'), @("# 封面${n}新年礼盒方案${n}2026${n}# 去年${n}- a", '新年礼盒方案|去年'), @("# 一${n}- a${n}### 小结${n}# 二${n}- b", '一|二'), @("# 封面${n}- 标题：秋季新品${n}# 款式${n}- b", '秋季新品|款式'), @("第1页${n}图：C:\a\b.png${n}第2页${n}# 尾${n}- b", '第1页|尾'))) { $r = Titles $c[0]; Say "pages: $($c[1])" ($r -eq $c[1]) $r }

# digits counted, and a number too short that stands in a page
$au = $as.GetType('Yanzi.Audit'); $rk = $au.GetMethod('Reckoned', $any); foreach ($c in @(@('手机号填的是 1380000123，只有 9 位，要 11 位', $true), @('手机号填的是 1380000123，只有 10 位，要 11 位', $false), @('1380000123 应该是 11 位', $false), @('单号 SF3107264851920 查不到', $false), @('身份证 110101199003074514 共 18 位', $false), @('订单 20261225001 后 4 位是 5001', $false))) { $r = $rk.Invoke($null, @($c[0])); Say "digits: $($c[0])" (($null -ne $r) -eq $c[1]) $r }
$of = $au.GetMethod('Of', $any); $r = $of.Invoke($null, @('<label>手机号</label><input type="text" id="p" value="1380000123">', [datetime]'2026-12-25')) -join '；'; Say 'a short number in a page' ($r -like '*1380000123*只有 10 位*') $r
$tw = $au.GetMethod('Twisted', $any); foreach ($c in @(@('松风店销售额下降 -0.5%，建议排查原因', $true), @('松风店销售额下降 19.7%', $false), @('环比 -19.7%', $false), @('同比增长 -5%', $false), @('下降 3-5%', $false), @('退货减少了 -4 单', $true), @('| 下降 | -5% |', $false))) { $r = $tw.Invoke($null, @($c[0])); Say "signs: $($c[0])" (($null -ne $r) -eq $c[1]) $r }
$hv = $au.GetMethod('Halved', $any); $table = "门店,本周销售额,上周销售额,退货`n木石文具总店,48200,45100,4`n松风店,21600,26900,9`n河岸店,17900,15200,1`n青石路店,9800,9750,2"; $flows = "日期,客户,金额`n12-01,河岸书店,300`n12-02,青石酒店,100`n12-05,河岸书店,200`n12-06,松风店,90"
foreach ($c in @(@('木石文具总店贡献过半，松风店下滑', $table, $true), @('木石文具总店贡献近一半', $table, $false), @('木石文具总店不到一半', $table, $false), @('- 松风店的退货超过一半', $table, $false), @('- 河岸店的退货超过一半', $table, $true), @('松风店退货占了大半', "$table`n合计,97500,96950,16", $false), @('河岸书店占了一半以上', $flows, $false), @('青石酒店占了一半以上', $flows, $true), @('一半以上的人同意', $table, $false), @('时间过半，任务也过半', $table, $false))) { $r = $hv.Invoke($null, [object[]]@($c[0], [string[]]@($c[1]))); Say "halves: $($c[0])" (($null -ne $r) -eq $c[2]) $r }
$vr = $as.GetType('Yanzi.Vetter').GetMethod('Read', $any); $talk = "错：「松风店本周降5300元」 应该是：降了5300元，数字本身没算错。等等，再核对一遍。`n1. 总销售额：48200+21600+17900+9800=97500，正确。`n6. 木石文具总店贡献过半：48200/97500≈49.4%，不到一半，写「过半」是错。`n7. 松风店下降19.7%：正确。"; $a = [object[]]@($talk, $table, '本周总销售额 97500 元，木石文具总店贡献过半，松风店下降19.7%', $null); $r = $vr.Invoke($null, $a); Say 'a look that thinks aloud' ($r.Count -eq 1 -and $r[0] -like '6.*过半*') ($r -join ' / ')
$a = [object[]]@("1. 总额：97500，正确`n2. 退货：16，对`n没错", $table, '总额 97500，退货 16', $null); $r = $vr.Invoke($null, $a); Say 'a look that finds nothing' ($r.Count -eq 0) ($r -join ' / ')
if ($script:bad) { "`n$script:bad wrong"; exit 1 } else { "`nall well" }
