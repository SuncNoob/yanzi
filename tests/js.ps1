$OutputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$as = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$(Split-Path -Parent $PSScriptRoot)\yanzi.exe")); $any = [Reflection.BindingFlags]'Static,Public,NonPublic,Instance'
$run = $as.GetType('Yanzi.Script').GetMethod('Run', $any); $script:bad = 0
function J($name, $code, $want, $texts) { $d = [Collections.Generic.Dictionary[string,string]]::new(); if ($texts) { foreach ($k in $texts.Keys) { $d[$k] = $texts[$k] } }; $w = [Diagnostics.Stopwatch]::StartNew(); try { $r = $run.Invoke($null, [object[]]@($code.PSObject.BaseObject, $d.PSObject.BaseObject, 3000)) } catch { $r = 'MISS ' + $_.Exception.GetBaseException().Message }; $ok = $r -match $want; if (-not $ok) { $script:bad++ }; "$(if ($ok) { 'ok    ' } else { 'WRONG ' }) $name  $($w.ElapsedMilliseconds) ms : $($r.Substring(0, [Math]::Min(300, $r.Length)) -replace "`n", ' / ')" }
$n = "`n"; $q = '"'
J 'a loan' "let r = 0.031/12, n = 360, p = 1200000;${n}const m = p*r*Math.pow(1+r,n)/(Math.pow(1+r,n)-1);${n}print('每月', m.toFixed(2), '总利息', (m*n-p).toFixed(2))" '^每月 5124\.\d\d 总利息 \d+' @{}
J 'a table with quotes and thousands' "let r = csv(甲);${n}print(r.length, r.reduce((s, x) => s + num(x['金额(元)']), 0));${n}print(toCsv(r.map(x => ({名: x.品名, 价: num(x['金额(元)'])}))))" '^3 3710\n名,价\n拿铁,1428' @{ '甲' = "品名,金额(元)${n}拿铁,${q}1,428${q}${n}美式,660 元${n}${q}可颂,大${q},${q}¥1,622.00${q}" }
J 'the same name again' "const 甲 = csv(甲);${n}print(甲.length)" '^2$' @{ '甲' = "a,b${n}1,2${n}3,4" }
J 'in braces' "for (const r of csv({甲})) { print(`${r.a}) }" 'MISS|1' @{ '甲' = "a,b${n}1,2" }
J 'telephone numbers' "print(['138-0000-1234','+86 139 0000 5678','0086-136-0000-5555','（138）0000 1234','一三六零零零零五五五五','１３８００００１２３４'].map(phone).join(' '))" '^13800001234 13900005678 13600005555 13800001234 13600005555 13800001234$' @{}
J 'days' "print(days('2026-12-24','2027/2/17'), ymd('2026年3月5日'), ymd('3月5日').length, days('2028-02-28','2028-03-01'))" '^55 2026-03-05 10 2$' @{}
J 'numbers' "print(num('1.2万'), num('(1,200)'), num('12.5%'), num('—'), num('￥3,000.50'), num('约 30 元'), num(''))" '^12000 -1200 0.125 0 3000.5 30 0$' @{}
J 'no print but a value' "csv(甲).map(r => r.b)" '^\["2","4"\]$|2.*4' @{ '甲' = "a,b${n}1,2${n}3,4" }
J 'return' "const x = 6*7;${n}return x" '^42$' @{}
J 'a mistake in line 2' "let a = 1;${n}let b = a +* 2;" 'MISS js 第 2 行写错了' @{}
J 'an error while it runs' "let a = 1;${n}let b = null;${n}print(b.c)" 'MISS js 第 3 行出错' @{}
J 'nothing printed' "let a = 1;" 'MISS js 跑完了' @{}
J 'no file, no network' "print(typeof require, typeof fetch, typeof XMLHttpRequest, typeof ActiveXObject, typeof WScript, typeof window, typeof process)" '^(undefined ?){7}$' @{}
J 'sheets of a workbook' "print(csv(甲).length, csv(甲)[0].品名)" '^2 货 1$' @{ '甲' = "【工作表 采购】${n}采购单${n}品名`t金额${n}货 1`t500${n}货 2`t480" }
J 'one way of writing a day in one column' "print(toCsv([{日期:'2026-12-1',数:1},{日期:'2026-12-02',数:2}]))" '^日期,数\s2026-12-01,1\s2026-12-02,2$' @{}
J 'paying back early' "var r = prepay(1200000, 0.031, 360, 0, 200000); print(r.现在.月供, r.现在.利息, '|', r.减少月供.月供, r.减少月供.省利息, '|', r.缩短年限.月供, r.缩短年限.月数, r.缩短年限.省利息)" '^5124\.2 6447\d\d\.\d+ \| 4270\.16 1074\d\d\.\d+ \| 5124\.2 27[12] 25[12]\d\d\d(\.\d+)?$' @{}
J 'paying back early, some years on' "var r = prepay(1000000, 4.2, 240, 36, 1e6); print(typeof r.还清, r.还清 && r.还清.要还 > 880000 && r.还清.要还 < 900000)" '^object true$' @{}
J 'who did not come' "print(toCsv(rollcall(csv(甲), 乙)))" '沈青,河岸书店,有,[\s\S]*欧阳宁,城南小学,有,欧阳老师[\s\S]*贺兰,河岸印刷厂,有,賀蘭,写法不一样[\s\S]*江月,半亩花店,有人替[\s\S]*林小满,青石酒店,有,小满[\s\S]*王磊,木石文具,没有,,[\s\S]*王磊,松风咖啡,有[\s\S]*白露,,名单外' @{ '甲' = "姓名,单位${n}沈青,河岸书店${n}欧阳宁,城南小学${n}贺兰,河岸印刷厂${n}江月,半亩花店${n}林小满,青石酒店${n}王磊,木石文具${n}王磊,松风咖啡"; '乙' = "沈青（书店）${n}欧阳老师${n}小满（青石酒店）${n}賀蘭${n}王磊 松风咖啡${n}白露 — 替江月来的" }
J 'tables that name their columns otherwise' "print(toCsv(stack({ 一月: csv(甲), 二月: csv(乙) }, '月份')))" '^日期,品名,数量,金额,月份\s+2026-01-05,杯子,3,60,一月\s+2026-01-06,木筷,,,一月\s+2026-02-01,杯子,5,1100,二月\s*$' @{ '甲' = "日期,品名,数量,金额${n}2026/1/5,杯子,3,60元${n}2026/1/6,木筷,,"; '乙' = "商品,销售额,件数,销售日期${n}杯子,`"1,100`",5,2月1日${n}合计,1100,5," }
J 'who pays whom' "print(share([{ 付: '陆遥', 钱: 540, 给: '全部', 说: '晚饭' }, { 付: '周砚', 钱: 120, 给: ['周砚', '沈青'], 说: '门票' }, { 付: '沈青', 钱: 90, 给: '除了陆遥' }], ['陆遥', '周砚', '沈青']))" '一共花了 750 元，3 笔[\s\S]*转 2 次就清了：\s+沈青 转给 陆遥 195 元\s+周砚 转给 陆遥 165 元' @{}
J 'shares by head, and money already given back' "print(share([{ 付: '甲', 钱: 900, 给: { 甲: 2, 乙: 1, 丙: 3 } }, { 付: '乙', 钱: 100, 给: ['甲'], 说: '已转' }], ['甲', '乙', '丙']))" '一共花了 900 元，1 笔[\s\S]*甲 付了 900 元，自己该出 400 元[\s\S]*丙 转给 甲 450 元\s+乙 转给 甲 50 元' @{}
J 'for ever' "while (true) {}" 'MISS js 跑了 3 秒还没有完' @{}
$big = "id,金额${n}" + ((1..20000 | ForEach-Object { "$_,$($_ % 97)" }) -join $n); J 'twenty thousand rows' "print(csv(甲).reduce((s, r) => s + num(r.金额), 0))" '^\d+$' @{ '甲' = $big }
# pictures of numbers: the days stand as far apart as they are, also over the new year and when the newest comes first
$path = 'var m = /<path d="M([\d.]+) ([\d.]+)L([\d.]+) [\d.]+L([\d.]+) ([\d.]+)/.exec(s);'
J 'a line over days with a gap' "var s = chart({ 图: '折线', 横: ['12-01', '12-02', '12-11'], 数: [1, 2, 3] }); $path print(((m[3] - m[1]) / (m[4] - m[1])).toFixed(2))" '^0\.10$' @{}
J 'a line over the new year' "var s = chart({ 图: '折线', 横: ['12-30', '12-31', '01-10'], 数: [1, 2, 3] }); $path print(((m[3] - m[1]) / (m[4] - m[1])).toFixed(2))" '^0\.09$' @{}
J 'the newest first' "var s = chart({ 图: '折线', 横: ['2026-12-03', '2026-12-02', '2026-12-01'], 数: [3, 2, 1] }); $path print(+m[5] < +m[2], s.indexOf('12/1<') < s.indexOf('12/3<'))" '^true true$' @{}
J 'the newest first, without years' "var s = chart({ 图: '折线', 横: ['12-03', '12-02', '12-01'], 数: [3, 2, 1] }); $path print(+m[5] < +m[2])" '^true$' @{}
J 'names are no days' "var s = chart({ 图: '折线', 横: ['一店', '二店', '三店'], 数: [1, 2, 3] }); $path print(((m[3] - m[1]) / (m[4] - m[1])).toFixed(2))" '^0\.50$' @{}
J 'one number too few' "chart({ 图: '柱', 横: ['a', 'b', 'c'], 数: [1, 2] })" 'MISS .*对不上' @{}
foreach ($k in '折线', '柱', '横条', '环') { $d = [Collections.Generic.Dictionary[string,string]]::new(); $c = "print(chart({ 图: '$k', 标题: 'A & B < C', 横: ['一', '二', '三'], 数: $(if ($k -eq '环') { '[3, 4, 5]' } else { "{ '去年': [3, -4, 5], '今年': [4, null, 9] }" }), 单位: '元', 说明: '试一试' }))"; $r = try { $run.Invoke($null, [object[]]@($c, $d.PSObject.BaseObject, 3000)) } catch { 'MISS ' + $_.Exception.GetBaseException().Message }; $x = $null; try { $x = [xml]$r } catch { }; if ($x -and $x.DocumentElement.Name -eq 'svg') { "ok     a picture: $k" } else { $script:bad++; "WRONG  a picture: $k : $($r.Substring(0, [Math]::Min(300, $r.Length)))" } }
# the cheapest way to split things over several orders: every way is tried
$pay = 'function (g) { var s = g.reduce(function (a, x) { return a + x.价; }, 0), c = s >= 100 ? s - 30 : s >= 60 ? s - 12 : s; if (g.length === 2) c = Math.min(c, s - Math.min(g[0].价, g[1].价) / 2); return c; }'
J 'the cheapest way to split' "print(split([{ 名: '伞', 价: 60 }, { 名: '杯', 价: 30 }, { 名: '灯', 价: 58 }, { 名: '本', 价: 28 }], $pay))" '^最低一共 132，分成 2 份\n第 1 份 88：伞、灯\n第 2 份 44：杯、本\n比一比：全放在一起 146，每样单独 164$' @{}
J 'the split is the lowest there is' "var L = [31, 17, 44, 9, 26, 12, 38], f = function (g) { var s = g.reduce(function (a, b) { return a + b; }, 0); return s >= 80 ? s - 22 : s >= 50 ? s - 13 : s; }, low = 1e9; (function go(i, gs) { if (i === L.length) { var c = gs.reduce(function (a, g) { return a + f(g); }, 0); if (c < low) low = c; return; } gs.forEach(function (g) { g.push(L[i]); go(i + 1, gs); g.pop(); }); gs.push([L[i]]); go(i + 1, gs); gs.pop(); })(0, []); print(split(L, f).indexOf('最低一共 ' + low + '，') === 0)" '^true$' @{}
J 'one order is the best' "print(split([{ 名: 'a', 价: 50 }, { 名: 'b', 价: 60 }], function (g) { var s = g.reduce(function (a, x) { return a + x.价; }, 0); return s >= 100 ? s - 40 : s; }))" '^最低一共 70，不用分，放在一起\n第 1 份 70：a、b\n比一比：全放在一起 70，每样单独 110$' @{}
J 'boxes that hold only so much' "print(split([7, 5, 4, 3, 1], function (g) { return g.reduce(function (a, b) { return a + b; }, 0) > 10 ? false : 1; }).split('\n')[0])" '^最低一共 2，分成 2 份$' @{}
J 'nothing goes' "split([12], function (g) { return false; })" 'MISS .*没有一种分法' @{}
J 'fourteen are too many' "split(dates('2027-01-01', 14), function () { return 1; })" 'MISS .*最多 13 样' @{}
J 'thirteen in time' "print(split(dates('2027-01-01', 13).map(function (x, i) { return i + 1; }), function (g) { var s = g.reduce(function (a, b) { return a + b; }, 0); return s >= 30 ? s - 9 : s; }).length > 20)" '^true$' @{}
# a calendar file: hours of this place, repeated the way they say, with a bell
$one = "print(ics([{ 名: '例会, 甲', 起: '2027-03-02 08:00', 止: '09:40', 地: '3 楼', 重复: '每周', 次数: 8, 提前: '30 分钟' }]))"
J 'a calendar entry' $one '^BEGIN:VCALENDAR\nVERSION:2\.0[\s\S]*BEGIN:VTIMEZONE[\s\S]*DTSTART;TZID=Asia/Shanghai:20270302T080000\nDTEND;TZID=Asia/Shanghai:20270302T094000\nRRULE:FREQ=WEEKLY;COUNT=8\nSUMMARY:例会\\, 甲\nLOCATION:3 楼\nBEGIN:VALARM\nACTION:DISPLAY\nDESCRIPTION:例会\\, 甲\nTRIGGER:-PT30M\nEND:VALARM\nEND:VEVENT\nEND:VCALENDAR$' @{}
J 'every other week, and the last time' "ics([{ 名: '课', 起: '2027-03-04 8:00', 止: '2027-03-04 9:40', 重复: '每两周', 次数: 8 }]); print(__n.join('|'))" '^日历里会是这样：课：2027-03-04 周四 08:00–09:40，每两周，共 8 次，最后一次 2027-06-10 周四\|一共 1 条，重复的都算上是 8 次，最后一次在 2027-06-10 周四$' @{}
J 'a whole day, a bell the morning before' "print(ics([{ 名: '纪念日', 起: '2027-05-20', 重复: '每年', 提前: '1 天' }]))" 'DTSTART;VALUE=DATE:20270520\nDTEND;VALUE=DATE:20270521\nRRULE:FREQ=YEARLY\n[\s\S]*TRIGGER:-PT15H\n' @{}
J 'on three days of the week, up to a day' "ics([{ 名: '跑步', 起: '2027-03-02 07:00', 长: 40, 重复: '每周一三五', 到: '2027-03-12' }]); print(__n[0])" '跑步：2027-03-03 周三 07:00–07:40，每周一三五，共 5 次，最后一次 2027-03-12 周五$' @{}
J 'working days' "print(ics([{ 名: '晨会', 起: '2027-03-06 09:00', 长: 15, 重复: '工作日', 次数: 3, 提前: [10, '1 小时'] }]))" 'DTSTART;TZID=Asia/Shanghai:20270308T090000\nDTEND;TZID=Asia/Shanghai:20270308T091500\nRRULE:FREQ=WEEKLY;BYDAY=MO,TU,WE,TH,FR;COUNT=3[\s\S]*TRIGGER:-PT10M[\s\S]*TRIGGER:-PT1H\n' @{}
J 'over midnight' "print(ics({ 名: '夜车', 起: '2027-03-06 23:10', 止: '06:20' }))" 'DTSTART;TZID=Asia/Shanghai:20270306T231000\nDTEND;TZID=Asia/Shanghai:20270307T062000' @{}
J 'long lines are folded' "print(ics({ 名: Array(60).join('长'), 起: '2027-03-06 10:00' }).split('\n').every(function (l) { return unescape(encodeURIComponent(l)).length <= 75; }))" '^true$' @{}
J 'a word it does not know' "ics([{ 名: 'x', 起: '2027-03-06', 颜色: '红' }])" 'MISS .*没有「颜色」这一项' @{}
J 'a repetition it does not know' "ics([{ 名: 'x', 起: '2027-03-06', 重复: '有空就来' }])" 'MISS .*重复 能写' @{}
# a day by the clock. Every gap is looked at again here, not by the helper itself
$day = "var m = t.map(function (r) { var p = r.时间.split(':'); return [r.做什么, +p[0] * 60 + +p[1]]; }), far = function (a, b, h) { return m.every(function (x, i) { return m.every(function (y, j) { return i === j || x[0] !== a || (b && y[0] !== b) || Math.abs(x[1] - y[1]) >= h * 60; }); }); };"
J 'four things in one day that must keep apart' "var t = clock({ 起: '7:00', 止: '23:30', 饭: ['7:30','12:00','18:30'], 排: [{ 名: '奥', 时: '7:00' }, { 名: '阿', 时: ['8:00','12:30','19:00'], 左右: 15, 自隔: 4 }, { 名: '蒙', 次: 3, 空腹: [1, 2] }, { 名: '益', 次: 2 }], 隔: [['蒙', '别的', 2], ['益', '阿', 2]] });${n}$day${n}print(t.length, far('蒙', null, 2), far('益', '阿', 2), far('阿', '阿', 4), m.filter(function (x) { return x[0] === '蒙'; }).every(function (x) { return [450, 720, 1110].every(function (f) { return x[1] <= f - 60 || x[1] >= f + 120; }); }), m.every(function (x) { return x[1] >= 420 && x[1] <= 1410; }), m[0].join(' '))" '^9 true true true true true 奥 420$' @{}
J 'feeding, a bath and some sun' "var t = clock({ 起: '6:30', 止: '22:00', 排: [{ 名: '喂奶', 次: 5, 自隔: 3, 说: '左右轮换' }, { 名: '洗澡', 窗: ['18:00-20:00'] }, { 名: '晒太阳', 时: ['9:30', '16:00'], 左右: 20 }], 隔: [['洗澡', '喂奶', 1], ['晒太阳', '别的', '30 分钟']] });${n}$day${n}print(t.length, far('喂奶', '喂奶', 3), far('洗澡', '喂奶', 1), far('晒太阳', null, 0.5), Object.keys(t[0]).join(' '), m.filter(function (x) { return x[0] === '洗澡'; }).every(function (x) { return x[1] >= 1080 && x[1] <= 1200; }))" '^8 true true true 时间 做什么 说明 true$' @{}
J 'a day that has no room for it' "clock({ 起: '8:00', 止: '12:00', 排: [{ 名: '甲', 次: 4, 自隔: 2 }, { 名: '乙' }] })" '^MISS js：这些条件凑不到一起，每一种都试过了，排不出来。放宽下面任意一条就能排，去 ask 他放宽哪一条：甲每两次至少隔 2 小时$' @{}
J 'a wish written in the wrong place' "clock({ 起: '7:00', 止: '22:00', 空腹: [1, 2], 排: [{ 名: '甲', 次: 2 }] })" 'MISS .*没有「空腹」这一项.*「空腹」写在「排」里那一样事的括号里' @{}
J 'a day with hardly any room' "var t = clock({ 起: '7:00', 止: '23:30', 饭: ['7:30','12:00','18:30'], 排: [{ 名: '奥', 次: 1, 时: ['7:00'] }, { 名: '阿', 次: 3, 自隔: 4 }, { 名: '蒙', 次: 3, 空腹: [1, 2], 自隔: 4 }, { 名: '益', 次: 2, 自隔: 4 }], 隔: [['蒙', '阿', 2], ['蒙', '益', 2], ['蒙', '奥', 2], ['益', '阿', 2]] });${n}$day${n}print(t.length, far('蒙', null, 2), far('益', '阿', 2), far('阿', '阿', 4), far('蒙', '蒙', 4), far('益', '益', 4))" '^9 true true true true true$' @{}
J 'what goes with the meals' "var t = clock({ 起: '7:00', 止: '23:30', 饭: ['7:30','12:00','18:30'], 排: [{ 名: '奥', 饭前: 0.5, 窗: ['7:00-7:00'] }, { 名: '阿', 饭后: 0.5, 自隔: 4 }, { 名: '蒙', 次: 3, 空腹: [1, 2] }, { 名: '益', 次: 2 }], 隔: [['蒙', '别的', 2], ['益', '阿', 2]] }); print(t.map(function (r) { return r.时间 + r.做什么; }).join(' '))" '^07:00奥 08:00阿 10:00蒙 12:30阿 14:30益 16:30蒙 19:00阿 21:00益 23:00蒙$' @{}
J 'only with breakfast, and the wished hour before an even spread' "var t = clock({ 起: '7:00', 止: '23:30', 饭: ['7:30','12:00','18:30'], 排: [{ 名: '奥', 饭前: 0.5, 哪顿: '早' }, { 名: '阿', 饭后: 0.5, 自隔: 4 }, { 名: '蒙', 次: 3, 空腹: [1, 2], 自隔: 4 }, { 名: '益', 次: 2, 自隔: 4 }], 隔: [['蒙', '奥', 2], ['蒙', '阿', 2], ['蒙', '益', 2], ['益', '阿', 2]] }); print(t.filter(function (r) { return /[奥阿]/.test(r.做什么); }).map(function (r) { return r.时间 + r.做什么; }).join(' '), t.length)" '^07:00奥 08:00阿 12:30阿 19:00阿 9$' @{}
J 'meals and gaps written into the brackets of one thing' "var t = clock({ 起: '7:00', 止: '23:30', 排: [{ 名: '奥', 饭前: 0.5, 哪顿: '早' }, { 名: '阿', 饭: ['7:30','12:00','18:30'], 饭后: 0.5, 自隔: 4 }, { 名: '蒙', 次: 3, 空腹: [1, 2], 隔: [['蒙', '奥', 2], ['阿', 2], ['蒙', '益', 2]] }, { 名: '益', 次: 2, 隔: [['益', '阿', 2], ['益', '蒙', 2]] }] }); print(t.map(function (r) { return r['时间'] + r['做什么']; }).join(' '))" '^07:00奥 08:00阿 10:00蒙 12:30阿 14:30益 16:30蒙 19:00阿 2\d:\d\d. 2\d:\d\d.' @{}
J 'an empty stomach, and nobody said how often' "clock({ 饭: ['7:30'], 排: [{ 名: '蒙', 空腹: [1, 2] }] })" 'MISS .*「蒙」要空腹，没写一天几次' @{}
J 'a meal that is not there' "clock({ 饭: ['7:30'], 排: [{ 名: '甲', 饭后: 1, 哪顿: '晚' }] })" 'MISS .*哪顿 写 早、午、晚' @{}
J 'a thing kept apart from itself' "clock({ 起: '8:00', 止: '12:00', 排: [{ 名: '甲', 次: 4 }], 隔: [['甲', '甲', 2]] })" 'MISS .*甲每两次至少隔 2 小时' @{}
J 'a month of a year, and years of two digits' "print(['2026-12', '2026/3', '26-12-24', '12/24/26', '25/12', '12-45', '2026-12-24 08:30'].map(function (x) { var d = day(x); return isNaN(d) ? 'no' : ymd(d); }).join(' '), new Date().getFullYear())" '^2026-12-01 2026-03-01 2026-12-24 2026-12-24 (\d{4})-12-25 no 2026-12-24 \1$' @{}
J 'when someone can retire' "print([['1964-12', 60], ['1965-01', 60], ['1976-08', 60], ['1976-09', 60], ['1973-05', 55], ['1981-09', 55], ['1975-02', 50], ['1975-03', 50], ['1984-11', 50]].map(function (x) { return retire(x[0], x[1]).晚几个月; }).join(' ')); var r = retire('1973年5月', 55); print(r.退休, r.那时, r.自愿最早, r.商量最晚, r.最少缴费)" '^0 1 35 36 11 36 1 2 60\s+2029-04 55 岁 11 个月 2028-05 2032-04 15 年$' @{}
J 'retire: from what age' "retire('1973-05', 58)" 'MISS .*60（男）、55（女干部）或 50（女工人）' @{}
J 'an hour nobody can read' "clock({ 排: [{ 名: '甲', 时: '半夜' }] })" 'MISS .*看不懂的钟点「半夜」（甲）' @{}
function T($name, $code, $want) { $r = "$($run.Invoke($null, [object[]]@($code, [Collections.Generic.Dictionary[string,string]]::new(), 3000)))"; $r = $as.GetType('Yanzi.Script').GetField('Notes', $any).GetValue($null) -join ' / '; $ok = $r -match $want; if (-not $ok) { $script:bad++ }; "$(if ($ok) { 'ok    ' } else { 'WRONG ' }) $name : $($r.Substring(0, [Math]::Min(300, $r.Length)))" }
T 'a pair nobody said anything about is named' "clock({ 起: '7:00', 止: '23:30', 饭: ['7:30','12:00','18:30'], 排: [{ 名: '阿', 饭后: 0.5, 自隔: 4 }, { 名: '蒙', 次: 3, 空腹: [1, 2], 自隔: 4 }, { 名: '益', 次: 2, 自隔: 4 }], 隔: [['蒙', '阿', 2], ['蒙', '益', 2]] })" '这几对没写进「隔」：阿和益，最近只隔 \d+ 分钟。翻回资料'
T 'every pair was named, or nothing was to keep apart' "clock({ 起: '7:00', 止: '23:30', 排: [{ 名: '甲', 次: 3, 自隔: 3 }, { 名: '乙' }] })" '^写进去的 1 条都满足：甲每两次至少隔 3 小时 / 钟点照抄'
J 'something to keep apart that is not on the list' "clock({ 排: [{ 名: '甲', 次: 2 }], 隔: [['甲', '丙', 1]] })" 'MISS .*「隔」里的「丙」不在要排的事里' @{}
# a workbook with more than one sheet: each is a table of its own
$book = @{ '甲' = "【工作表 订单】`n编号`t金额`nK1`t5`nK2`t6`n`n【工作表 客户】`n编号`t名称`nK1`t松风`n" }
J 'the first sheet, the one that is named, all of them' "print(csv(甲).length, csv(甲, '客户')[0].名称, csv(甲, 2)[0].名称, Object.keys(sheets(甲)).join(), sheets('a,b\n1,2').表[0].b, csv('a,b\n1,2').length)" '^2 松风 松风 订单,客户 2 1$' $book
J 'a sheet that is not there' "csv(甲, '库存')" 'MISS .*没有叫「库存」的工作表，有：订单、客户' $book
# what is asked for by its name in quotes, by its path or by the name of its file is what is meant. What is not there is said, and is no empty table
$shop = @{ '表' = "店,额`n河岸店,5`n松风店,7"; 'C:\账\城西店.csv' = "日期,额`n2026-12-01,31`n2026-12-02,29" }
J 'a table by its name in quotes' "print(csv('{表}').length, csv('表')[1].店, csv(表)[0].额)" '^2 松风店 5$' $shop
J 'a table by its path' "print(csv('C:\\账\\城西店.csv').length, csv('城西店.csv')[1].额, csv(read('C:/账/城西店.csv')).length)" '^2 29 2$' $shop
J 'a file that was not read' "csv('C:\\账\\别的.csv')" 'MISS js：这里没有「C:\\账\\别的.csv」.*现在有的资料：表、' $shop
J 'a line of its own is a text all the same' "print(csv('a,b').length, csv('a,b\n1,2')[0].b)" '^0 2$' $shop
# what newer engines have and the one in Windows lacks
J 'trimEnd, replaceAll, at, flat' "print('  a '.trimEnd().length, 'x-y-z'.replaceAll('-', '+'), [1,2,3].at(-1), 'abc'.at(-1), [[1,[2]],[3]].flat().length, [1,2].flatMap(function (x) { return [x, x]; }).length)" '^3 x\+y\+z 3 c 3 4$' @{}
J 'groups, entries, last of a kind' "var g = Object.groupBy([5,12,7,30], function (x) { return x > 9 ? '大' : '小'; }); print(g.大.join('/'), Object.fromEntries([['a',1],['b',2]]).b, [5,12,7,30].findLast(function (x) { return x < 10; }), Array.from('a1b22'.matchAll(/\d+/g)).map(function (m) { return m[0]; }).join('/'))" '^12/30 2 7 1/22$' @{}
J 'a loop over a list meets its own things only' "var n = 0; for (var i in [4,5]) n++; for (var k in 'ab') n++; print(n, [3,1,2].toSorted().join(''))" '^4 123$' @{}
if ($script:bad) { "$($script:bad) WRONG" } else { 'js all well' }
