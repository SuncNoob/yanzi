# plans.ps1 : what is left of a plan once some of it has been done, in whatever order. Without a model and without the screen.
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false); $y = Split-Path -Parent $PSScriptRoot; $utf = [Text.UTF8Encoding]::new($false); $bad = 0; $tmp = Join-Path $env:TEMP "yanzi-plans-$PID.txt"
$plan = 'get 版本号 为 {版本}', 'open 服务', 'get Print Spooler 的启动类型 为 {启动类型}', 'open 日期和时间设置', 'get 时区 为 {时区}', 'open 此电脑', 'get C盘的总容量 为 {容量}', 'open 记事本', 'type {版本} {启动类型} {时区} {容量}', 'save C:\yanzi-bench\巡检.txt'
$two = 'open Edge https://a.example/', 'get 价格 为 {甲}', 'open Edge https://b.example/', 'get 价格 为 {乙}', 'open 记事本', 'type {甲} {乙}'
$cases = @(
  @('looked up in another order', (@('open ms-settings:about', 'note Windows 版本：23H2', 'open ms-settings:datetime-language', 'get 时区 => UTC+08:00', '---') + $plan), '^open 服务 / get Print Spooler 的启动类型 为 \{启动类型\} / open 此电脑 / get C盘的总容量 为 \{容量\} / open 记事本 / type [^#]*save [^#]*# (?=.*版本=23H2)(?=.*时区=UTC\+08:00)'),
  @('the first page is done, the second not', (@('open Edge https://a.example/', 'get 价格 => 11', '---') + $two), '^open Edge https://b\.example/ / get 价格 为 \{乙\} / open 记事本 / type \{甲\} \{乙\} # (?=.*甲=11)(?=.*乙=(,|$))'),
  @('one name on two pages, both done', (@('open Edge https://a.example/', 'get 价格 => 11', 'open Edge https://b.example/', 'get 价格 => 22', '---') + $two), '^open 记事本 / type \{甲\} \{乙\} # (?=.*甲=11)(?=.*乙=22)'),
  @('one name on two pages, the second first: nothing is guessed', (@('open Edge https://b.example/', 'get 价格 => 22', '---') + $two), '^strayed: |^get 价格 为 \{乙\} / open Edge https://a'),
  @('at the second place already', (@('open 服务', '---') + $plan[1..9]), '^get Print Spooler'),
  @('the place that comes third is open', (@('open 此电脑', '---', 'open 服务', 'get Print Spooler 的启动类型 为 {启动类型}') + $plan[5..9]), '^get C盘的总容量 为 \{容量\} / open 服务 / get Print Spooler 的启动类型 为 \{启动类型\} / open 记事本'),
  @('something was typed: no change of order', (@('open 记事本', 'type 你好', '---') + $plan[1..9]), '^strayed: '),
  @('as planned', (@('open 服务', 'get Print Spooler 的启动类型 => 自动', '---') + $plan[1..9]), '^open 日期和时间设置 / .*启动类型=自动')
)
[IO.File]::WriteAllText($tmp, (($cases | ForEach-Object { $_[1] -join "`n" }) -join "`n===`n"), $utf); $said = @((& "$y\yanzi.exe" rest $tmp | Out-String) -replace "`r", '' -split "`n" | Where-Object { $_ }); Remove-Item $tmp; Remove-Item "$env:TEMP\yanzi-rest" -Recurse -ErrorAction SilentlyContinue
for ($i = 0; $i -lt $cases.Count; $i++) { if ("$($said[$i])" -match $cases[$i][2]) { "ok     $($cases[$i][0])" } else { $bad++; "WRONG  $($cases[$i][0]) : $($said[$i])" } }
if ($bad) { "$bad WRONG" } else { 'plans all well' }
