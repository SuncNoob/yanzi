# tables.ps1 : questions about small tables whose answers are known. Without a model and without the screen. Prints ok or WRONG for each.
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false); $y = Split-Path -Parent $PSScriptRoot; $utf = [Text.UTF8Encoding]::new($false); $script:bad = 0; $tmp = Join-Path $env:TEMP "yanzi-tables-$PID.txt"
function Table($text, $asks) {
  [IO.File]::WriteAllText($tmp, $text, $utf); $keys = @($asks.Keys); $sent = @($keys | ForEach-Object { $_ -replace '"', '\"' }); $said = (& "$y\yanzi.exe" data $tmp @sent | Out-String) -replace "`r", ''; $at = 0
  foreach ($k in $keys) { $i = $said.IndexOf($k, $at); $next = [array]::IndexOf($keys, $k) + 1; $j = if ($next -lt $keys.Count) { $said.IndexOf("`n" + $keys[$next] + '  ', [math]::Max($i, 0)) } else { $said.Length }; if ($j -lt 0) { $j = $said.Length }; $part = if ($i -ge 0) { $said.Substring($i, $j - $i) } else { '' }; $at = [math]::Max($i, 0) + 1; if ($part -match $asks[$k]) { "ok     $k" } else { $script:bad++; "WRONG  $k : $($part.Trim())" } }
}
$t = "`t"; $n = "`n"
Table ("名称${t}修改日期${t}类型${t}大小${n}合同.pdf${t}2026/12/23 4:41${t}PDF${t}1,240 KB${n}录音.m4a${t}2026/9/5 10:00${t}M4A${t}3,310 KB${n}草稿.docx${t}2026/12/1 0:10${t}DOCX${t}88 KB${n}产品图.png${t}2026/12/9 8:00${t}PNG${t}940 KB${n}合照.jpg${t}2026/12/10 9:30${t}JPG${t}1,010 KB${n}旧的${t}2026/1/2 9:30${t}文件夹${t}") ([ordered]@{
  'rows where 大小 > 1 MB' = '共 2 行：合同\.pdf[^；]*；录音\.m4a'
  'rows where 大小 > 1000' = '共 3 行'
  'rows where 大小 大于 1MB and 类型 = PDF' = '共 1 行：合同'
  'rows where 大小 = 88 KB' = '共 1 行：草稿'
  'rows where 大小 > 1 小时' = '-- .*比不了'
  'rows where 修改日期 < 2026/12/1' = '共 2 行：录音\.m4a[^；]*；旧的'
  'rows where 修改日期 > 2026/12/1' = '共 3 行：合同'
  "rows where 修改日期 = '2026-12-01'" = '共 1 行：草稿'
  'rows where 修改日期 between 2026/12/9 and 2026/12/10' = '共 2 行：产品图\.png[^；]*；合照'
  "rows where 修改日期 >= '2026年12月' and 大小 < 1000 KB" = '共 2 行：草稿\.docx[^；]*；产品图'
  'max 修改日期' = '最大的是 合同'
  'min 修改日期' = '最小的是 旧的'
  'rows sort 修改日期 desc' = '共 6 行：合同\.pdf[^；]*；合照\.jpg[^；]*；产品图\.png[^；]*；草稿\.docx[^；]*；录音\.m4a[^；]*；旧的'
  'sort 大小' = '共 6 行：草稿\.docx[^；]*；产品图\.png[^；]*；合照\.jpg[^；]*；合同\.pdf[^；]*；录音\.m4a[^；]*；旧的'
  'sum 大小' = '→ 6588 KB.*有 1 行的「大小」是空的'
  'max 大小' = '\{结果\} 3,310 KB'
  'rows 文件夹' = '有「文件夹」的共 1 行：旧的'
})
Table "姓名,班级,分数`n林晚,二班,75`n周屿,三班,62`n顾长宁,二班,88`n江若水,一班,9`n许知远,一班,71`n林晚,二班,75" ([ordered]@{
  'rows sort 分数 desc' = '\{表格\} 姓名,班级,分数⏎顾长宁,二班,88⏎林晚,二班,75⏎林晚,二班,75⏎许知远,一班,71⏎周屿,三班,62⏎江若水,一班,9'
  '按行去重' = '剩 5 行'
  'unique' = '\{表格\} 姓名,班级,分数⏎林晚,二班,75⏎周屿,三班,62⏎顾长宁,二班,88⏎江若水,一班,9⏎许知远,一班,71\s*$'
  "sum 分数 班级='一班'" = '→ 80'
  'avg 分数 where 班级=一班' = '→ 40'
  'count where 分数 < 70' = '→ 2 行'
  'count 一班' = '出现 2 次，在 2 行里'
  'count' = '→ 6 行'
  'rows where 分数 >= 75分 and 班级 不包含 三' = '共 3 行'
  'rows where 班级 > 一班' = '-- .*比不了大小'
  'sum 班级' = '-- .*不能相加'
})
Table "商品,销量,时长,名次,备注`n甲,1.2万,30 分钟,第10名,打 50% 折`n乙,9876,2 小时,第3名,且末`n丙,345,45 分钟,第1名,交通费`n丁,-,10 分钟,第2名,交通" ([ordered]@{
  'max 销量' = '\{结果\} 1\.2万'
  'rows where 销量 > 5000' = '共 2 行：甲[^；]*；乙'
  'rows where 销量 > 1万' = '共 1 行：甲'
  'sum 销量' = '→ 22221.*有 1 行'
  'max 时长' = '→ 2 小时'
  'rows where 时长 > 30' = '-- .*比不了大小'
  'rows sort 时长' = '共 4 行：丁[^；]*；甲[^；]*；丙[^；]*；乙'
  'rows sort 名次' = '共 4 行：丙[^；]*；丁[^；]*；乙[^；]*；甲'
  "rows where 备注 包含 '50%'" = '共 1 行：甲'
  "rows where 备注 = '且末'" = '共 1 行：乙'
  'rows where 备注 = 交通费 or 备注 = 且末' = '共 '
  "rows where 备注 包含 '交通' and 销量 = -" = '共 1 行：丁'
})
Table "日期,项目,金额`n2026-03-01,午饭,32`n2026-03-02,打车,18.5`n2026-03-03,书`n2026-03-04,水果,苹果,25`n2026-03-05,咖啡,28`n2026-03-06,晚饭,45`n2026-03-07,电影,60`n2026-03-08,地铁,6`n2026-03-09,早饭,9`n2026-03-10,邮费,12`n2026-03-11,午饭,30`n2026-03-12,午饭,30`n2026-03-13,午饭,30`n2026-03-14,午饭,30`n2026-03-15,午饭,30`n2026-03-16,午饭,30`n2026-03-17,午饭,30`n2026-03-18,午饭,30`n2026-03-19,午饭,30`n2026-03-20,午饭,30" ([ordered]@{ 'sum 金额' = '→ 510.5.*另有 1 行的格子比标题行多.*有 1 行的「金额」是空的'; 'count where 日期 >= 2026-03-10 and 日期 <= 2026-03-12' = '→ 3 行' })
Table "Version,Date,Size,#`nA,`"Dec. 5, 2025`",12 MB,1`nB,`"Oct 2, 2024`",1.5 GB,2`nC,`"Feb 14, 2025`",900 KB,3" ([ordered]@{
  'max Date' = '最大的是 A'
  "rows where Date < '2025-01-01'" = '共 1 行：B'
  'max Size' = '\{结果\} 1\.5 GB'
  'rows where Size > 10' = '-- .*写明单位'
  'rows where Size > 10MB sort Size' = '共 2 行：A[^；]*；B'
  'rows where # = 2' = '共 1 行：B'
  "rows where Date > 2025" = '-- .*比如'
})
Table "春天来得早。`n祖父说，春天不是一天到的，春天是一点一点到的。`n桌上的春茶还冒着热气。" ([ordered]@{ 'count 春天' = '出现 3 次，在 2 行里'; 'count 「春天」这个词出现几次' = '出现 3 次'; 'count 春' = '出现 4 次，在 3 行里' })
Table "The cat saw the other cat. There is a caterpillar.`nThen the cat left." ([ordered]@{ 'count cat' = '出现 3 次，在 2 行里；算上夹在别的词里的一共 4 次'; 'count the' = '出现 3 次，在 2 行里；其中 1 次大小写不同' })
Table "项目会议纪要`n上次开会是 2026/6/17，这次定在 2026/5/16。`n`n进度大约完成了 1/2，设计稿 2026/8/12 前交。`n编号 2026/13/45 和 12026/3/5 不是日期，还有一种写法 2026-9-1。" ([ordered]@{
  'replace 2026/3/5 => 2026年3月5日' = '换了 3 处：2026/6/17 → 2026年6月17日、[^；]*；有 1 处不像真的日期，没有动；别的写法的日期没有动：2026-9-1，[\s\S]*\{结果\} 项目会议纪要⏎上次开会是 2026年6月17日，这次定在 2026年5月16日。⏎⏎进度大约完成了 1/2，设计稿 2026年8月12日 前交。⏎编号 2026/13/45 和 12026/3/5 不是日期，还有一种写法 2026-9-1。'
  'replace 像 2026/3/5 这样的日期 => 2026-03-05' = '2026/5/16 → 2026-05-16'
  '把 2026/3/5 的日期改成 2026年3月5日 为 {乙}' = '换了 3 处[\s\S]*type \{乙\}'
  'replace 日期 => 2026-03-05' = '换了 4 处[\s\S]*写法 2026-09-01。'
  'replace 2026/3/5 => YYYY-MM-DD' = '2026/6/17 → 2026-06-17'
  'replace 2026/3/5 => 3月5日' = '2026/6/17 → 6月17日'
  'replace 2026/3/5 => March 5, 2026' = '2026/6/17 → June 17, 2026'
  'replace 2026/3/5 => 5 Mar 2026' = '2026/5/16 → 16 May 2026'
  'replace 「设计稿」 => 「」' = '换了 1 处[\s\S]*1/2， 2026/8/12 前交'
  'replace 「没有的词」 => 「有」' = '-- 全文里没有「没有的词」'
  'replace 2026/6/17 => 2026/6/18' = '换了 1 处：2026/6/17 → 2026/6/18'
})
Table "林晚 13812345678，备用 13900001111，订单 202612230001。`n周屿 021-55501999" ([ordered]@{
  'replace 13600000000 => 136-0000-0000' = '换了 2 处：13812345678 → 138-1234-5678、13900001111 → 139-0000-1111'
  'replace 13812345678 => 138-1234-5678' = '换了 1 处[^；]*；写法像它的另外还有 1 处，没有动'
  'replace 像 13812345678 => 138-1234-5678' = '换了 2 处'
})
Table "咖啡 1234.5 元，蛋糕 88 元，房租 12500 元。共 3 样。" ([ordered]@{
  'replace 像 1234.5 元 => 1,234.50 元' = '换了 3 处：1234\.5 元 → 1,234\.50 元、88 元 → 88\.00 元、12500 元 → 12,500\.00 元'
  'replace 像 1234.5 => 1,234.50' = '-- 单是一个数'
  'replace 88 元 => 98 元' = '换了 1 处：88 元 → 98 元'
})
Table "甲方：松江公司`n乙方：乙公司，下称乙公司`n`n乙公司应在 3 日内答复" ([ordered]@{
  'replace 乙公司 => 松风书店 在 {全文} 中，结果存为 {乙}' = '换了 3 处：乙公司 → 松风书店，[\s\S]*\{结果\} 甲方：松江公司⏎乙方：松风书店，下称松风书店⏎⏎松风书店应在 3 日内答复'
  'replace 乙公司 => 松风书店，存为 {乙}' = '换了 3 处：乙公司 → 松风书店，其余和原文一字不差，空行也照原样。整篇新内容就是 \{乙\}'
  'replace 乙公司 => 松风书店 在 {全文} 中' = '换了 3 处：乙公司 → 松风书店，其余和原文一字不差，空行也照原样。整篇新内容就是 \{结果\}'
  'replace 在 {全文} 里 乙公司 => 松风书店 为 {丙}' = '换了 3 处：乙公司 → 松风书店，其余和原文一字不差，空行也照原样。整篇新内容就是 \{丙\}'
  'replace 乙公司 => 松风书店 in {全文} as {丁}' = '换了 3 处：乙公司 → 松风书店，其余和原文一字不差，空行也照原样。整篇新内容就是 \{丁\}'
  'replace 乙公司 => 松风书店 写回 {己}' = '换了 3 处：乙公司 → 松风书店，其余和原文一字不差，空行也照原样。整篇新内容就是 \{己\}'
  'replace 乙公司 => 松风书店 在 {戊} 中' = '-- 还没有取过「戊」'
  'replace 乙公司 => 松风 {书店} 有限公司' = '-- '
})
Table "尊敬的 {姓名}先生：`n{姓名}先生的订单已经寄出。" ([ordered]@{ 'replace {姓名}先生 => 张三先生' = '换了 2 处：\{姓名\}先生 → 张三先生'; 'replace {姓名} => 张三' = '换了 2 处：\{姓名\} → 张三' })
Table "The cat saw a caterpillar.`nThen the cat left." ([ordered]@{ 'replace cat => dog' = '换了 2 处：cat → dog；还有 1 处「cat」是更长的词的一部分，没有动'; 'replace cat with dog' = '换了 2 处' })
[IO.File]::WriteAllText("$tmp.2", "产品,地区,销售额`n台灯,华东,500`n椅子,华北,900", $utf)
Table "产品,地区,销售额`n台灯,华东,500`n书架,华南,300" ([ordered]@{
  'sum 销售额' = '→ 1400'
  'merge' = '合成了一张，共 4 行：file 2 行，file2 2 行'
  'avg 销售额' = '→ 550'
  'rows sort 销售额 desc' = '\{表格\} 产品,地区,销售额⏎椅子,华北,900⏎台灯,华东,500⏎台灯,华东,500⏎书架,华南,300'
  'max 销售额' = '最大的是 椅子'
}); Remove-Item "$tmp.2"
Table "产品,数量`n台灯,5`n书架,3" ([ordered]@{ 'merge' = '-- 列和「file」一样的表只读过这一份' })
# One thing after another, each with the same few lines below its name, as on many pages
Table "Countries of the World`nA single page that lists information about all the countries.`nIceland`nCapital: Reykjavik`nPopulation: 308910`nArea (km2): 103000.0`nItaly`nCapital: Rome`nPopulation: 60340328`nArea (km2): 301230.0`nJersey`nCapital: Saint Helier`nPopulation: 90812`nArea (km2): 116.0`nJordan`nCapital: Amman`nPopulation: 6407085`nArea (km2): 92300.0" ([ordered]@{
  "rows where 名称='Iceland'" = '共 1 行：Iceland \| Reykjavik \| 308910 \| 103000'
  "rows where 国家 = Iceland" = '共 1 行：Iceland \| Reykjavik \| 308910'
  'rows where 国家 in (Iceland, Norway) 取 国家,人口' = '只取「名称」「Population」：Iceland,308910'
  'rows where 国度 = Iceland' = '共 1 行：Iceland \| Reykjavik[\s\S]*注意：没有「国度」这一列，「Iceland」在「名称」这一列'
  'max Population' = '最大的是 Italy \| Rome \| 60340328'
  'count' = '4 行'
  "rows where 首都='Rome'" = '共 1 行：Italy'
  "rows where 首都='Paris'" = '没有符合条件的行'
  'rows sort Population desc limit 2' = 'Italy[^；]*；Jordan'
  'rows where 国家 = Iceland 取 首都, 人口' = '只取「Capital」「Population」：Reykjavik,308910'
  'rows where 名称 = Iceland 取 Capital, Population' = '只取「Capital」「Population」：Reykjavik,308910'
  'rows where 国家 = Iceland 取 首都、元首' = '共 1 行：Iceland \| Reykjavik[\s\S]*没有叫「首都、元首」的列，给的是整行'
  '人口 max' = '最大的是 Italy'
})
Table "姓名：张三`n部门：研发`n电话：101`n`n姓名：李四`n部门：市场`n电话：102`n`n姓名：王五`n部门：研发`n电话：103" ([ordered]@{ "count where 部门='研发'" = '2 行（在 3 行里'; "rows where 姓名='李四'" = '李四 \| 市场 \| 102' })
Table "姓名,日期,状态`n张三,3月1日,迟到`n李四,3月1日,正常`n张三,3月2日,迟到`n李四,3月2日,迟到`n王五,3月2日,正常" ([ordered]@{ '迟到次数 max by 姓名' = '张三 2[\s\S]*迟到'; 'max 迟到次数 by 姓名' = '张三 2' })
Table "姓名,部门`n张三,研发`n李四,市场`n王五,研发" ([ordered]@{ "count where 组='研发'" = '2 行（在 3 行里，符合条件的 2 行）。注意：没有「组」这一列，「研发」在「部门」这一列'; "count where 组='财务'" = '-- ' })
Table "UPC,b4fd5943413e089a`nProduct Type,Books`nPrice (excl. tax),£57.31`nAvailability,In stock (14 available)" ([ordered]@{ 'rows where UPC' = '「UPC」是「b4fd5943413e089a」'; 'rows where Product Type' = '-- |Books'; 'rows where 库存' = '-- |In stock' })
# A page of goods: name, price, stock, button, over and over
$goods = "Books`nTravel`n3 results.`n"; foreach ($g in @('Himalayas,£45.17,In stock', 'Little Dribbling (Notes #2),£23.21,In stock', 'See America,£48.87,Sold out', '1000 Places,£26.08,In stock')) { $goods += (($g -split ',') -join "`n") + "`nAdd to basket`n" }
Table $goods ([ordered]@{ 'rows sort 价格 asc limit 1' = 'Little Dribbling \(Notes #2\)(?: \| |,)£23.21'; 'rows sort 价格 asc 取第1行' = 'Little Dribbling'; 'rows where 价格 < 46 取 名称' = 'Himalayas；Little Dribbling \(Notes #2\)；1000 Places'; 'count 价格 < 30' = '2'; 'max 价格' = '48.87'; 'rows sort 价格 desc 取 书名' = 'See America；1000|See America；Himalayas' })
# A question right after rows where: the rows that were just picked are meant, and the answer says what the whole table would give
Table "日期,姓名,状态`n1日,林晚,正常`n1日,沈南乔,迟到`n2日,许知远,正常`n2日,沈南乔,迟到`n3日,许知远,正常`n3日,许知远,迟到`n4日,林晚,请假" ([ordered]@{
  'count 姓名 by 姓名 sort desc' = '许知远 3；[\s\S]*没有加条件，表里 7 行都算了'
  "rows where 状态='迟到'" = '共 3 行'
  'then count 姓名 by 姓名 sort desc' = '沈南乔 2；许知远 1[\s\S]*注意：只算了上一步挑出的 3 行；整张表 7 行算出来是 许知远,3[\s\S]*\{结果\} 沈南乔,2⏎许知远,1\s'
  'then count' = '3 行[\s\S]*注意：只算了上一步挑出的 3 行；整张表 7 行算出来是 7。要整张表的就在后面加 from 全部'
  'then count from 全部' = '→ 7 行（在 7 行里'
  'then count 姓名 by 姓名 from 全部' = '许知远 3。没有加条件，表里 7 行都算了'
  "then rows where 状态='正常'" = '共 3 行'
  "then count where 姓名='许知远'" = '3 行（在 7 行里，符合条件的 3 行'
  'then rows sort 姓名' = '注意：只算了上一步挑出的 3 行'
  'then rows' = '共 3 行'
  'then max 日期' = '在 7 行里'
  "rows where 状态='请假'" = '共 1 行'
  'count 状态 by 状态' = '正常 3；迟到 3；请假 1'
  '按 姓名 计数 迟到次数 sort desc 取第一行' = '分成 2 类，只取了前 1 类，各有几行：沈南乔 2。只算了「状态」是「迟到」的3 行'
  '按 姓名 计数 次数 sort desc 取前两行' = '分成 3 类，只取了前 2 类，各有几行：许知远 3；[^；]* 2（|只取了前 2 类（后面还有数目一样的，并列）'
  '按 姓名 计数 早退次数' = '-- 「早退次数」不是列名'
  "count 姓名 where 状态='迟到' by 姓名 sort desc limit 1" = '沈南乔 2。只算了符合条件的 3 行'
})
Table "日期,类别,金额`n2026-01-01,日用,94.12`n2026-03-16,交通,90.71`n2026-03-04,交通,86.64`n2026-01-28,书籍,76.39`n2026-02-01,,5" ([ordered]@{
  'sum 金额 by 类别 sort desc' = '分成 3 类，「金额」的合计：交通 177\.35；日用 94\.12；书籍 76\.39。有 1 行是空的[\s\S]*\{结果\} 交通,177\.35⏎日用,94\.12⏎书籍,76\.39\s[\s\S]*\{表格\} 类别,金额⏎交通,177\.35⏎日用'
  'sum 金额' = '→ 352\.86（在 5 行里'
  'max 金额' = '最大的是 交通 \| 177\.35（在上一步分好类的 3 行里'
  'sum 金额 group by 类别 sort 金额 asc' = '：书籍 76\.39；日用 94\.12；交通 177\.35'
  '按 类别 求和 金额，结果按 金额 desc 排序' = '：交通 177\.35；日用 94\.12；书籍 76\.39'
  '按类别对金额求和' = '：日用 94\.12；交通 177\.35；书籍 76\.39'
  'count by 类别 sort desc' = '各有几行：交通 2；'
  'count' = '→ 5 行'
  'avg 金额 by 类别' = '「金额」的平均：日用 94\.12；交通 88\.675；书籍'
  'max 金额 by 类别' = '「金额」的最大：日用 94\.12；交通 90\.71；书籍'
  'sum 金额 by 类别 where 金额 > 80 sort desc' = '分成 2 类，「金额」的合计：交通 177\.35；日用 94\.12。'
  'sum 金额 where 金额 > 80 by 类别' = '分成 2 类，「金额」的合计：日用 94\.12；交通 177\.35。'
  'sum 金额 by 月份' = '按「月份」分成 3 类，「金额」的合计：2026-01 170\.51；2026-03 177\.35；2026-02 5'
  'sum 金额 by 月份 sort 月份' = '：2026-01 170\.51；2026-02 5；2026-03 177\.35[\s\S]*\{表格\} 月份,金额⏎2026-01,170\.51'
  '按月统计金额合计' = '分成 3 类，「金额」的合计：2026-01 170\.51'
  'count by 星期' = '各有几行：星期四 1；星期一 1；星期三 2；星期日 1'
  'sum 金额 by 季度' = '分成 1 类，「金额」的合计：2026 年第 1 季度 352\.86'
  'sum 金额 by 部门' = '-- 没有「部门」这一列，分不了类'
  'sum 日期 by 类别' = '-- '
})
Table "2026-12-10 04:12:33 ERROR disk is full on volume D while writing the nightly backup`n2026-12-10 05:12:33 INFO  the last run finished without any error, it took 35 minutes and 12 seconds`n`n2026-12-11 06:00:00 WARN  the mail server did not answer, trying again in half a minute from now" ([ordered]@{
  'rows ERROR' = '有「ERROR」的共 1 行：[^；]*；另有 1 行只是大小写不同，没有算[\s\S]*\{表格\} 2026-12-10 04:12:33 ERROR disk is full on volume D while writing the nightly backup\s*$'
  'rows INFO' = '\{表格\} 2026-12-10 05:12:33 INFO  the last run finished without any error, it took'
  'count error' = '出现 2 次，在 2 行里；其中 1 次大小写不同'
})
Table "商品,单价,数量`n台灯,89.5,2`n椅子,240,1`n挂钟,35.25,4`n地毯,,3" ([ordered]@{
  'sum 单价*数量' = '→ 560（在 4 行里.*有 1 行的「单价\*数量」是空的'
  'sum 数量 * 单价 where 数量 > 1' = '→ 320'
  'sum 单价' = '→ 364\.75'
  'max 单价*数量' = '最大的是 椅子 \| 240 \| 1 \| 240'
  'rows where 单价 * 数量 > 150 sort 单价*数量 desc' = '共 2 行：椅子[^；]*；台灯'
  'avg 单价*0.9' = '→ '
  'add 金额 = 单价*数量' = '加了一列「金额」= 单价\*数量，有 1 行缺数，空着，共 4 行：台灯 \| 89\.5 \| 2 \| 179；[\s\S]*\{表格\} 商品,单价,数量,金额⏎台灯,89\.5,2,179⏎椅子,240,1,240⏎挂钟,35\.25,4,141⏎地毯,,3,\s*$'
  'sum 金额' = '→ 560'
  'add 金额 = 单价*数量 sort 金额 desc' = '填好了「金额」[\s\S]*\{表格\} 商品,单价,数量,金额⏎椅子,240,1,240⏎台灯'
  'add 总价 = 单价*件数' = '-- 看不懂「单价\*件数」'
})
Table "姓名,班级,分数`n林晚,二班,75`n周屿,三班,62`n顾长宁,二班,88`n江若水,一班,9`n许知远,一班,71" ([ordered]@{
  'rows sort 分数 desc 取前 2 行' = '共 2 行：顾长宁[^；]*；林晚[^；，]*,75[；，]一共有 5 行，只取了前 2 行[\s\S]*\{表格\} 姓名,班级,分数⏎顾长宁,二班,88⏎林晚,二班,75\s*$'
  'rows sort 分数 desc limit 3' = '共 3 行：顾长宁[^；]*；林晚[^；]*；许知远'
  'rows where 班级 = 二班 取第一行' = '共 1 行：林晚'
  'rows 最后两行' = '共 2 行：江若水[^；]*；许知远'
  'select 姓名, 分数 where 分数 > 70 order by 分数 desc' = '共 3 行，只取「姓名」「分数」：顾长宁,88；林晚,75；许知远,71[\s\S]*\{结果\} 顾长宁,88⏎林晚,75⏎许知远,71\s[\s\S]*\{表格\} 姓名,分数⏎顾长宁,88'
  'rows where 班级 = 二班，取 姓名 列' = '共 2 行，只取「姓名」：林晚；顾长宁[\s\S]*\{结果\} 林晚⏎顾长宁\s'
  'rows where 班级 = 二班 只要姓名和分数两列' = '共 2 行，只取「姓名」「分数」：林晚,75；顾长宁,88'
  'rows where 分数 < 70 取 电话 列' = '-- 没有「电话」这一列'
  "rows where 行 包含 '一班'" = '符合条件的共 2 行：江若水[^；]*；许知远'
  "count where 行 不包含 '一班'" = '→ 符合条件的3 行|→ 符合条件的 ?3 行'
  'rows 二班' = '有「二班」的共 2 行'
})
Table "2026-12-10 ERROR disk is full`n2026-12-10 INFO no error was found`n2026-12-11 WARN mail is late`n2026-12-11 ERROR backup stopped" ([ordered]@{
  "rows where 行 contains 'ERROR'" = '共 2 行：[^；]*disk is full；[^；]*backup stopped；不分大小写的话是 3 行[\s\S]*\{表格\} 2026-12-10 ERROR disk is full⏎2026-12-11 ERROR backup stopped\s*$'
  "rows where {全文} contains 'ERROR' and {全文} not contains 'disk'" = '共 1 行：2026-12-11 ERROR'
  "rows where line starts with '2026-12-11' 取第一行" = '共 1 行：2026-12-11 WARN'
  "rows where 行 以 'stopped' 结尾" = '共 1 行：2026-12-11 ERROR'
})
Table "上次 2026/6/17，这次 2026/5/16。编号 12026/3/5 不是日期。" ([ordered]@{
  'replace (\d{4})/(\d{1,2})/(\d{1,2}) => $1年$2月$3日' = '换了 2 处：2026/6/17 → 2026年6月17日、2026/5/16 → 2026年5月16日；有 1 处是更长的数字的一部分，没有动[\s\S]*\{结果\} 上次 2026年6月17日，这次 2026年5月16日。编号 12026/3/5 不是日期。'
  'replace 在 {全文} 中 「(\d+)/(\d+)/(\d+)」 => 「\3.\2.\1」 为 {乙}' = '换了 3 处：2026/6/17 → 17\.6\.2026[\s\S]*type \{乙\}'
  'replace [0-9]+号 => x' = '-- 全文里没有对得上'
})
Table "姓名,语文,数学,英语`n陆一舟,72,78,85`n沈星河,92,98,93`n许南风,95,73,78" ([ordered]@{
  'rows {全文} add 总分 = 语文+数学+英语 sort 总分 desc limit 1' = '沈星河[^；]*283'
  'rows add 总分 = 语文+数学+英语 where 总分 > 240' = '共 2 行'
})
Table "顾念,13600004584`n叶知微,13800002078" ([ordered]@{
  'replace {全文} 每行 (.+),(.+) => $2,$1' = '\{结果\} 13600004584,顾念⏎13800002078,叶知微'
})
Table "2026-12-10 04:34:27 ERROR disk is full`n2026-12-11 08:00:01 INFO  last ERROR count was reset`n2026-12-12 09:10:11 WARN  slow answer`n2026-12-13 10:00:00 ERROR timeout" ([ordered]@{
  'rows where 级别 = ERROR in {全文}' = '共 2 行：2026-12-10 04:34:27 ERROR disk is full；2026-12-13 10:00:00 ERROR timeout[\s\S]*按每行时间后面的那个词算'
  "rows where 级别 = 'INFO'" = '共 1 行：2026-12-11 08:00:01 INFO  last ERROR'
  'count where level = error' = '→ 2'
  'count by 级别' = 'ERROR[ ,]2'
})
Table "苹果 单价 2.7 元，数量 3`n牛奶 单价 12 元，数量 2`n面包 单价 8.5 元，数量 1" ([ordered]@{
  'count' = '→ 3 行'
  'sum 单价*数量' = '→ 40.6'
  'sum 金额' = '→ 40.6[\s\S]*没有「金额」这一项，按 单价\*数量 算的'
  'sum 金额 from {全文} 为 {合计}' = '→ 40.6'
  'max 总价' = '最大的是 牛奶'
  'add 金额 = 单价*数量' = '共 3 行：苹果 \| 2\.7 元 \| 3 \| 8\.1；牛奶'
  'max 单价' = '最大的是 牛奶'
  'rows where 数量 > 1 取 名称 列' = '共 2 行，只取「名称」：苹果；牛奶'
})
Table "地区,2023,2024`n华东,120,130`n华北,90,85" ([ordered]@{ 'sum 2024' = '→ 215'; 'rows sort 2023 desc 取第一行' = '共 1 行：华东'; 'count' = '→ 2 行' })
Table "日期,类别,金额`n2026-01-01,日用,94.12`n2026-03-16,交通,90.71`n2026-03-04,交通,86.64`n2026-01-28,书籍,76.39`n2026-06-13,餐饮,69.30`n2026-04-04,餐饮,68.04" ([ordered]@{
  'sum 金额 group by 类别 sort desc' = '交通[^\d]*177\.35.*餐饮[^\d]*137\.34.*日用[^\d]*94\.12.*书籍[^\d]*76\.39'
  'sum 金额 按 类别 降序' = '交通[^\d]*177\.35.*餐饮[^\d]*137\.34.*日用[^\d]*94\.12.*书籍[^\d]*76\.39'
  'sum 金额 by 类别 order by 金额 desc' = '交通[^\d]*177\.35.*餐饮[^\d]*137\.34.*日用[^\d]*94\.12.*书籍[^\d]*76\.39'
  'count group by 类别' = '交通[^\d]*2.*书籍[^\d]*1|书籍[^\d]*1.*交通[^\d]*2'
})
Table "Domain`tType`tTLD Manager / Purpose`n.tokyo`tgeneric`tGMO Registry, Inc.`n.osaka`tgeneric`tOsaka Registry Co., Ltd.`n.jp`tcountry-code`tJapan Registry Services Co., Ltd." ([ordered]@{
  "rows where Domain = '.tokyo' 取 TLD Manager / Purpose 列" = 'GMO Registry, Inc\.\s*$'
  "rows where Domain = "".tokyo""，取 TLD Manager / Purpose 列" = 'GMO Registry, Inc\.\s*$'
})
Table "1班,40 人`n2班,38 人`n3班,41 人" ([ordered]@{ 'count' = '→ 3 行' })
Table "项目：房租 3200 元`n项目：水电 215.5 元`n项目：网费 99 元" ([ordered]@{ 'count' = '→ 3 行' })
Table "林晚`n周屿`n林晚`n许知远`n周屿" ([ordered]@{
  'rows {全文} distinct keep first 为 {乙}' = '林晚[\s\S]*周屿[\s\S]*许知远\s*$|林晚⏎周屿⏎许知远'
  'rows distinct' = '林晚⏎周屿⏎许知远'
  'unique {全文} 保留第一次出现的' = '林晚⏎周屿⏎许知远'
  '{全文} 去重，保持原来的顺序' = '林晚⏎周屿⏎许知远'
  'rows where {不认识} 有意思' = '--'
})
Table ("买牛奶${n}给妈妈打电话${n}${n}把 3 本书还给图书馆${n}") ([ordered]@{
  'number {全文} 「1. 」' = '1\. 买牛奶⏎2\. 给妈妈打电话⏎⏎3\. 把 3 本书还给图书馆'
  'number' = '给 3 行都加了序号'
  'number {全文} 像「(1) 」这样' = '\(1\) 买牛奶⏎\(2\) 给妈妈'
  'number {没有} 「1. 」' = '--'
})
Table ("UPC,b4fd5943413e089a${n}Product Type,Books${n}Tax,0.00${n}Availability,In stock (14 available)") ([ordered]@{
  'rows where 列 = UPC' = '是「b4fd5943413e089a」'
  'rows where 字段 = Availability' = '是「In stock \(14 available\)」'
  'rows where 名称 = 没有' = '--'
})
foreach ($c in @('November 9, 2028', '2020-03-15', '2028-11-09'), @('2028年11月9日', '2020-03-15', '2028-11-09'), @('April 1999', '2020-03', '1999-04'), @('2026/3/5', '2020年3月15日', '2026年3月5日'), @('2020-03-15', '2020-03-15', '-'), @('Sept 5, 2026', '2020/3/5', '2026/9/5'), @('April 1999', '2020-03-15', '-'), @('16.16', '2020-03-15', '-'), @('9 November 2028', '15/03/2020', '09/11/2028')) { $r = (& "$y\yanzi.exe" like $c[0] $c[1] | Out-String).Trim(); if ($r -eq $c[2]) { "ok     $($c[0]) like $($c[1])" } else { $script:bad++; "WRONG  $($c[0]) like $($c[1]) : $r" } }
# what the twelve longer tasks showed: lists of values, short names, one sum for every row, only the number of a cell, groups
Table ("名称,人口,面积 (km2)${n}China,1330044000,9596960${n}India,1173108018,3287590${n}Brazil,201103330,8511965${n}Chad,10543464,1284000") ([ordered]@{
  'rows where 名称 in (China, India, Brazil)' = '共 3 行：China'
  "rows where 名称 in ('China','India')" = '共 2 行：China'
  'rows where `名称` not in (China, India, Brazil)' = '共 1 行：Chad'
  'rows where 名称 属于 (Chad)' = '共 1 行：Chad'
  'add 密度 = `人口` / `面积` 保留一位小数' = '138\.6；India[^；]*356\.8；Brazil[^；]*23\.6'
  'calc {表格.人口} / {表格.面积} 保留1位小数 为 {密度2}' = '「密度2」= .*138\.6；India'
  'calc {表格.人口} * 2' = '「算出来的」'
  'calc 12.5*2' = 'an ordinary sum|等于 25'
  'add 倍 = 没有的列 * 2' = '-- 看不懂'
})
Table ("文件名,供应商,合同金额${n}甲.txt,云帆,`"93,000 元`"${n}乙.txt,青禾,`"70,300 元`"${n}丙.txt,云帆,`"8,150 元`"") ([ordered]@{
  'rows 取 文件名、合同金额.数字 列' = '\{结果\} 甲\.txt,93000⏎乙\.txt,70300⏎丙\.txt,8150'
  'rows 取 文件名,合同金额.数字 列 sort 合同金额 desc' = '\{结果\} 甲\.txt,93000⏎乙\.txt,70300'
  'rows 取 文件名,合同金额.数字 sort 合同金额' = '\{结果\} 丙\.txt,8150⏎乙\.txt,70300'
  'rows 取 文件名、合同金额 列' = '93,000 元'
  'sum 合同金额.数字' = '\{结果\} 171450'
  'sum 合同金额' = '\{结果\} 171450'
  'rows sort 合同金额 取 文件名 列' = '\{结果\} 丙\.txt⏎乙\.txt⏎甲\.txt'
  'rows 取 文件名,合同金额 列' = '\{结果\} 甲\.txt,"93,000 元"'
  'group by 供应商' = '分成 2 组：云帆 2 行、青禾 1 行'
  '按 供应商 分组' = '分成 2 组'
  'each 供应商' = '云帆：供应商=云帆；青禾：'
  'each' = '甲\.txt：文件名=甲\.txt\|供应商=云帆'
  'sum 合同金额 by 供应商 sort desc' = '云帆 101150'
})
$lq = [char]0x201C; $rq = [char]0x201D
Table ("Quotes to Scrape${n}Login${n}${lq}The world as we have created it is a process.${rq}${n}by Albert Einstein (about)${n}Tags: change thinking world${n}${lq}There are only two ways to live your life.${rq}${n}by Albert Einstein (about)${n}Tags: inspirational life live${n}${lq}It is impossible to live without failing: so be it.${rq}${n}by J.K. Rowling (about)${n}${lq}Of lifestyle and other things.${rq}${n}by Bob Marley (about)${n}Tags: lifestyle music${n}${lq}A day without sunshine is like, you know, night.${rq}${n}by Steve Martin (about)${n}Tags: humor life${n}Next →${n}Top Ten tags${n}love${n}life") ([ordered]@{
  'rows where 标签 contains life' = '共 2 行：“There'
  'rows where Tags 包含 lifestyle' = '共 1 行：“Of'
  'rows where 标签 不包含 life' = '共 3 行'
  'rows 取 作者 列' = '共 5 行[^@]*J\.K\. Rowling'
  'rows where 作者 = "Bob Marley"' = '共 1 行'
  'rows 取 名言,作者 列' = '只取「名称」「作者」'
})
# a tag may be asked for with =, the rows of a list that was picked by hand are held against the table
Table ("名称,作者,Tags${n}${lq}甲${rq},Albert Einstein,change thinking world${n}${lq}乙${rq},Albert Einstein,inspirational life live${n}${lq}丙${rq},Elie Wiesel,love hate opposite${n}${lq}丁${rq},Dr. Seuss,life${n}${lq}戊${rq},Mark Twain,books friends life${n}${lq}己${rq},Bob Marley,lifestyle music") ([ordered]@{
  'rows where 标签 = life' = '共 3 行'
  'rows where Tags = lifestyle' = '共 1 行'
  "rows where 标签 <> 'life'" = '共 3 行'
  'check 把带有 life 标签的名言的作者写下来，一行一个 || Albert Einstein⏎Elie Wiesel⏎Dr. Seuss⏎Mark Twain' = 'Elie Wiesel 没有这一条'
  'check 把带有 life 标签的名言的作者写下来，一行一个 || Albert Einstein⏎Dr. Seuss⏎Mark Twain' = 'nothing wrong'
  'check 把带有 life 标签的名言的作者写下来，一行一个 || Albert Einstein⏎Dr. Seuss' = '还有 Mark Twain 也是'
  'check 除了 life 标签的，其他名言的作者写下来 || Albert Einstein⏎Elie Wiesel⏎Bob Marley⏎Dr. Seuss' = 'nothing wrong'
  'data rows where Tags = life 取 作者 为 {乙}' = '共 3 行'
  'data unique {乙} 为 {丙}' = '剩 3 行：Albert Einstein、Dr\. Seuss、Mark Twain'
  'data rows where 作者 = "Bob Marley" 取 作者 为 {丁}' = '共 1 行'
  'data unique {丁}' = '剩 1 行：Bob Marley'
  'data rows {乙}' = '共 3 行[^@]*Mark Twain'
  'data count {乙}' = '\{结果\} 3'
  'data rows 取 作者 为 {戊}' = '共 6 行'
  'data unique {戊} 为 {己}' = '去掉重复的 1 行，剩 5 行'
  'data replace {戊} 去重' = '去掉重复的 1 行，剩 5 行'
  'check 把所有作者写下来 || Albert Einstein⏎Elie Wiesel⏎Dr. Seuss⏎Mark Twain⏎Bob Marley' = 'nothing wrong'
})
Table ("名称,价格,库存${n}Full Moon over Noah's Ark,£49.43,12${n}`"1,000 Places to See Before You Die`",£26.08,3${n}Vagabonding,£36.94,40${n}The Great Railway Bazaar,£30.54,7${n}A Year in Provence,£56.88,28") ([ordered]@{
  'check 书单存成 x.csv || 书名,英镑⏎Vagabonding,36.94⏎A Year in Provence,30.54⏎The Great Railway Bazaar,30.54' = '「A Year in Provence」这一行写的「30\.54」，在读到的表里是「The Great Railway Bazaar」的价格'
  'check 书单存成 x.csv || 书名,英镑⏎Vagabonding,36.94⏎A Year in Provence,56.88⏎The Great Railway Bazaar,30.54' = 'nothing wrong'
  'check 书单存成 x.csv || 书名,英镑,人民币⏎Vagabonding,36.94,339.85⏎A Year in Provence,56.88,523.30⏎The Great Railway Bazaar,30.54,280.97' = 'nothing wrong'
  'data replace £ => 空 in {甲.价格}' = '「价格」这一列换好了[^@]*Vagabonding \| 36\.94 \| 40[^@]*\{结果\} 49\.43⏎26\.08'
  'calc {甲.价格} * 9.2 保留两位小数 为 {人民币}' = '加了一列「人民币」[^@]*454\.76'
  'data {甲} rows sort 价格 asc' = '\{表格\} 名称,价格,库存,人民币⏎"1,000 Places to See Before You Die",26\.08,3,239\.94⏎The Great Railway Bazaar'
  'type 书名,英镑,人民币⏎{名称},{价格},{人民币}' = '书名,英镑,人民币⏎"1,000 Places to See Before You Die",26\.08,239\.94⏎The Great Railway Bazaar,30\.54,280\.97⏎Vagabonding,36\.94,339\.85⏎Full Moon'
  'data {甲} rows where 库存 > 10 sort 库存 desc 为 {多}' = '共 3 行'
  'type {多.名称} | {多.库存}' = 'Vagabonding \| 40⏎A Year in Provence \| 28⏎Full Moon over Noah''s Ark \| 12'
  'type 一共 {多.名称}' = '一共 Vagabonding、A Year in Provence、'
  'type 1,000 Places to See Before You Die,26.08,239.94⏎Vagabonding,36.94,339.85' = '→ "1,000 Places to See Before You Die",26\.08,239\.94⏎Vagabonding,36\.94'
  'data replace £ => 空 in {甲.名称} 为 {书名}' = '--|换了|不用换'
  'calc {人民币} * 2 为 {两倍}' = '加了一列「两倍」[^@]*909\.52'
  'each' = ''
})
Table ("商品,供应商,库存,安全库存,单价${n}龙井,青山,12,20,68${n}银针,青山,30,15,120${n}乌龙,青山,5,16,45.5${n}茶匙,和木,40,30,18${n}茶盘,和木,3,6,260") ([ordered]@{
  'data rows where 库存 < 安全库存 取 供应商,商品,库存,安全库存,单价 为 {乙}' = '\{结果\} 青山,龙井,12,20,68⏎青山,乌龙,5,16,45\.5⏎和木,茶盘,3,6,260'
  'calc {乙.安全库存} * 2 - {乙.库存} 为 {数量}' = '加了一列「数量」[^@]*和木 \| 茶盘 \| 3 \| 6 \| 260 \| 9'
  'calc {数量} * {乙.单价} 为 {金额}' = '加了一列「金额」[^@]*1228\.5'
  'type 商品,数量,金额⏎{乙.商品},{乙.数量},{乙.金额}' = '→ 商品,数量,金额⏎龙井,28,1904⏎乌龙,27,1228\.5⏎茶盘,9,2340'
  'data rows {乙} where 供应商 = 青山 取 商品,金额 列 为 {丙}' = '\{结果\} 龙井,1904⏎乌龙,1228\.5'
  'data sum 金额 from {丙}' = '\{结果\} 3132\.5'
  'type {丙}' = '→ 龙井,1904⏎乌龙,1228\.5$'
})
Table ("原名,新名${n}IMG_1.jpg,海边.jpg${n}IMG_2.jpg,书店.jpg${n}IMG_3.jpg,石板路.jpg") ([ordered]@{
  'type {甲.原名} = {甲.新名}' = 'IMG_1\.jpg = 海边\.jpg⏎IMG_2\.jpg = 书店\.jpg⏎IMG_3'
  'type {甲.新名}' = '→ 海边\.jpg⏎书店\.jpg⏎石板路\.jpg'
  'data unique {甲} 为 {乙}' = '剩 3 行'
  'data replace {甲} 去重 为 {丙}' = '剩 3 行'
})
Table ("日期,地区,金额,时长${n}2026-01-05,华东,100,30 分钟${n}2026-02-11,华北,50,2 小时${n}2026-03-30,华东,25.5,45 分钟${n}2026-04-01,华东,70,10 分钟${n}2026-12-31,华北,9,1 小时") ([ordered]@{
  'data sum 金额 by 季度,地区 为 {季}' = '分成 4 类[^@]*华东,125\.5[^@]*华北,50[^@]*华东,70[^@]*华北,9'
  'data sum 金额 by 地区 为 {各地}' = '华东[ ,]195\.5；华北[ ,]59'
  'data merge {甲} {各地} on 地区 为 {并}' = '共 5 行[^@]*2026-01-05[^@]*100[^@]*195\.5'
  'data max 时长 from {甲}' = '→ 2 小时'
  'data sum 时长 from {甲}' = '→ 265 分钟'
  'data rows {甲} where 时长 > 1 小时' = '共 1 行：2026-02-11'
  'data rows {甲} where 时长 >= 60 分钟' = '共 2 行：2026-02-11[^；]*；2026-12-31'
  'data rows {甲} where 时长 > 30' = '-- .*比不了大小'
  'calc {甲.时长} * 2 为 {双}' = '-- .*不能'
  'data rows {甲} where 金额 > 20 为 {丁}' = '共 4 行'
  'data rows sort {丁.金额} desc 为 {戊}' = '共 4 行：2026-01-05[^；]*；2026-04-01[^；]*；2026-02-11[^；]*；2026-03-30'
  'data rows {甲} distinct 地区 为 {区}' = '共 2 行：2026-01-05,华东,100[^；]*；2026-02-11,华北,50'
  'data rows {甲} sort 金额 desc 取 地区,金额 前 2 为 {前二}' = '\{表格\} 地区,金额⏎华东,100⏎华东,70(?![\d,⏎])'
  'data count {甲} by 地区 为 {次}' = '华东[ ,]3；华北[ ,]2'
  'calc rank({甲.金额}) 为 {名次}' = '加了一列「名次」[^@]*25\.5[^；]*4；[^；]*70[^；]*2'
  'calc if({甲.金额} > 60, "大", "小") 为 {大小}' = '100[^；]*大；[^；]*50[^；]*小'
  'calc left({甲.日期}, 7) 为 {月份}' = '2026-01；[^@]*2026-12'
  'calc sum({甲.金额}) / count({甲.金额}) 为 {均}' = '50\.9'
  'calc {甲}[0].金额 为 {头}' = '100'
  'calc {甲.金额} + {甲.地区} 为 {怪}' = '100华东|--'
})
Table ("第一章 雨夜${n}雨下了一夜。${n}他没有睡。${n}第二章 来信${n}信是早上到的。") ([ordered]@{
  'data split {甲} by 第*章 为 {章}' = '切成了 2 段：第一章 雨夜、第二章 来信'
  'type {章.标题}' = '→ 第一章 雨夜⏎第二章 来信'
  'data split {甲} by 第X节 为 {节}' = '-- .*切不开'
})
Table ("红茶、绿茶、红豆") ([ordered]@{ 'data replace 红 => 白, 绿 => 青 为 {换}' = '白茶、青茶、白豆' })
$many = Join-Path $env:TEMP "yanzi-tables-$PID"; New-Item -ItemType Directory $many -Force | Out-Null
foreach ($p in @('行政', '12,340.50'), @('市场', '8,000.00'), @('研发', '91,020.25')) { [IO.File]::WriteAllText("$many\$($p[0]).txt", "部门：$($p[0])`r`n月份：2026 年 11 月`r`n支出：$($p[1]) 元`r`n经办人已核对。", $utf) }
$log8 = "2026-12-21 08:10:00 [ERROR] E1001 request failed`n2026-12-21 08:21:00 [INFO] retry after ERROR ok`n2026-12-22 08:13:00 [ERROR] E2040 request failed`n2026-12-22 08:32:00 [WARN] slow answer`n2026-12-23 08:16:00 [ERROR] E2040 request failed`n2026-12-23 09:19:00 [ERROR] E3307 request failed`n2026-12-23 09:20:00 [INFO] retry after ERROR ok"
Table $log8 ([ordered]@{ "rows where 级别 = 'ERROR'" = '\{结果\} 2026-12-21 08:10:00 \[ERROR\] E1001 request failed⏎2026-12-22 08:13'; 'then count by 错误代码 sort 次数 desc' = '\{结果\} E2040,2⏎E\d+,1⏎E\d+,1'; 'then count by 名字' = '没有「名字」这一列'; 'count by 日期' = '2026-12-23,3' })
Table "文件,时间,字节`na.txt,2026/9/5 7:05,2048`nb.txt,2026/12/20 18:30,1048576" ([ordered]@{ 'rows add 日 = left(时间, 10)' = 'a\.txt[^；⏎]*2026/09/05[；⏎]'; 'rows where days(时间, 2026-12-23) > 90 取 文件' = '\{结果\} a\.txt\s'; 'rows where days(2026-12-23, 时间) > 90 取 文件' = '\{结果\} a\.txt\s'; 'rows where days(时间, 2026-12-23) < 0 取 文件' = 'a\.txt[⏎；]b\.txt' })
$r = (& "$y\yanzi.exe" data "$many\*.txt" 'rows 取 部门,支出.数字 列 sort 支出 desc' 'sum 支出.数字' | Out-String); foreach ($w in '合成一张表，一份一行，列：文件名、名字、部门、月份、支出', '\{结果\} 研发,91020\.25⏎行政,12340\.50⏎市场,8000\.00', '\{结果\} 111360\.75') { if ($r -match $w) { "ok     $w" } else { "WRONG  $w : $r"; $script:bad++ } }
Remove-Item "$many\*.txt"; foreach ($p in 1..3) { [IO.File]::WriteAllText("$many\$p.csv", "商品,数量`n苹果$p,$p`n梨$p,$($p * 2)", $utf) }
$r = (& "$y\yanzi.exe" data "$many\*.csv" 'sum 数量' 'rows 取 商品,数量 列' | Out-String); foreach ($w in '接成了一张表，共 6 行', '\{结果\} 18', '\{表格\} 商品,数量⏎苹果1,1⏎梨1,2⏎苹果2,2') { if ($r -match $w) { "ok     $w" } else { "WRONG  $w : $r"; $script:bad++ } }; Remove-Item $many -Recurse -Force
$one = Join-Path $env:TEMP "yanzi-one-$PID.csv"      # a single column: its first line names it and is no row
foreach ($c in @("姓名`n王小雨`n李雷`n韩梅梅`n赵六`n", 'count', '4 行（第一行「姓名」是标题'), @("姓名`n王小雨`n李雷`n韩梅梅`n赵六`n", 'count {甲}', '\{结果\} 4\s'), @("姓名`n王小雨`n李雷`n韩梅梅`n赵六`n", 'rows sort 内容 asc', '\{结果\} 姓名⏎'), @("到会`n1001`n1002`n1003`n", 'count', '\{结果\} 3\s'), @("苹果`n香蕉`n梨`n", 'count', '\{结果\} 3\s'), @("姓名`n姓名`n李雷`n王小雨`n", 'count', '\{结果\} 4\s')) { [IO.File]::WriteAllText($one, $c[0], $utf); $r = (& "$y\yanzi.exe" data $one $c[1] | Out-String); if ($r -match $c[2]) { "ok     $($c[1]) : $($c[2])" } else { "WRONG  $($c[1]) : $r"; $script:bad++ } }; Remove-Item $one
Remove-Item $tmp, $many -Recurse -ErrorAction SilentlyContinue; if ($script:bad) { "$($script:bad) WRONG" } else { 'tables all well' }
