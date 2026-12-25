using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Yanzi
{
    /// <summary>Steps that go wrong for reasons somebody at the screen would see at once: two fields that hang together, a name in the other language, a file name with two endings, an empty cell for which the goal has a word.</summary>
    sealed partial class Body
    {
        static readonly Regex ending9 = new Regex(@"^[^\\/:*?""<>|⏎\r\n]+(?<e>\.(?:txt|csv|tsv|md|log|json|xml|html?|rtf|docx?|xlsx?|pptx?|pdf|png|jpe?g|bmp|gif|webp|tiff?|wav|mp3|m4a|mp4|mov|zip|bak|ini))$", RegexOptions.IgnoreCase);
        /// <summary>{名称}.pdf, where the name is 二.txt: 二.pdf is meant.</summary>
        /// <summary>What is about to be typed, with this year in a day that is today: see Stuff.Thisyear.</summary>
        string Today9(string text) { return text == null || !text.Contains("20") ? text : Stuff.Thisyear(text, (Goal ?? "") + "\n" + string.Join("\n", Notes), DateTime.Now, false); }
        string Suffix9(string text) { return text == null || text.IndexOf("}.", StringComparison.Ordinal) < 0 ? text : Regex.Replace(text, @"\{[^{}]{1,40}\}(?=\.[A-Za-z]\w{1,4}(?![\w.]))", m => { string v; try { v = sheets.Fill(m.Value); } catch (Miss) { return m.Value; } var e = ending9.Match(v); return e.Success ? v.Substring(0, v.Length - e.Groups["e"].Length) : m.Value; }); }

        long stored9;       // when a file was last saved by filling in its path, so that a click on 保存 behind it has nothing left to do
        static bool Storing9(string target) { return Regex.IsMatch(Key(target ?? ""), "^(?:保存|保存s|save|确定|ok)$"); }

        static readonly string[][] units9 = { new[] { "^(?:像素|pixels?|px)", @"(?:像素|pixels?|px)" }, new[] { "^(?:百分比|百分数|percent(?:age)?|%)", @"(?:%|％|百分|percent)" }, new[] { "^(?:厘米|cm|centi)", @"(?:厘米|公分|cm)" }, new[] { "^(?:毫米|mm|milli)", @"(?:毫米|mm)" }, new[] { "^(?:英寸|inch)", @"(?:英寸|吋|inch|in\b)" }, new[] { "^(?:磅|points?|pt)", @"(?:磅|pt\b|points?)" } };
        /// <summary>A window that lets one choose between 百分比 and 像素 takes 400 for either. Which one is meant stands in the goal or in the step.</summary>
        void Unit9(Act a, Outcome o)
        {
            if (Counts8()) return;
            var n = Regex.Match(a.Text ?? "", @"^\s*(?<n>\d[\d.,]{0,12})\s*(?<u>\D{0,8})$"); if (!n.Success) return; var here = reader.Read(900).Items.Where(i => i.Kind == "单选" && !i.Disabled).ToList(); if (here.Count < 2) return; string want = null, words = n.Groups["u"].Value.Trim(), num = Regex.Escape(n.Groups["n"].Value);
            foreach (var u in units9) { if (!here.Any(i => Regex.IsMatch(i.Name.Trim(), u[0], RegexOptions.IgnoreCase))) continue; if (words.Length > 0 ? Regex.IsMatch(words, "^" + u[1], RegexOptions.IgnoreCase) : Regex.IsMatch(Goal ?? "", @"(?<![\d.])" + num + @"(?![\d.])\s*(?:(?:[x×*＊乘]|，|,|、|宽|高|长|和|\s)+\s*\d[\d.]*)?\s*(?:个)?\s*" + u[1], RegexOptions.IgnoreCase) || Regex.IsMatch(Goal ?? "", @"\d\s*(?:[x×*＊乘]\s*)" + num + @"\s*(?:个)?\s*" + u[1], RegexOptions.IgnoreCase)) { if (want != null) return; want = u[0]; } }
            if (words.Length > 0 && want != null) a.Text = n.Groups["n"].Value; if (want == null) return; var it = here.First(i => Regex.IsMatch(i.Name.Trim(), want, RegexOptions.IgnoreCase)); if (it.On) return;
            var was = eye.Now(); Hand.Click(Aim(it), false, 1, null); eye.Settle(was, 260, 90, 900); Add(o, "要的是" + it.Name.Trim() + "，先选了「" + it.Name.Trim() + "」"); filled9.Clear();
        }

        static bool Counts8() { string t = Windows.Describe(Native.GetForegroundWindow()).Title; return t == "计算器" || t == "Calculator"; }
        internal static readonly Regex source8 = new Regex(@"^(?:(?:转换自|Convert(?:s)? from)\s+(?<v>-?[\d.,]+(?:E[+-]?\d+)?)\s+(?<u>\S.*)|从\s*(?<v>-?[\d.,]+(?:E[+-]?\d+)?)\s*(?<u>\S.*?)\s*转换)$", RegexOptions.IgnoreCase);
        static readonly Regex amount8 = new Regex(@"^(?<n>[-−]?\d[\d,]*(?:\.\d+)?)\s*(?<u>[^\d\s][^\d]{0,14})?$"), field8 = new Regex(@"^(?:从|输入|源|原|被?换算|转换|要换算|要转换|待换算|待转换|第一个|上面|左边|左侧|from|input|value)?的?(?:数?值|数字|数量|数|框)?$", RegexOptions.IgnoreCase);

        /// <summary>fill 英里 = 26.2 in the converter of the calculator. The unit is no field of its own: it says in what the number is given. So the unit is chosen when it is another one, and the number is typed in.</summary>
        /// <summary>Whether the converter is in front and this is a number for it.</summary>
        public bool Measures8(Act a) { return Counts8() && amount8.IsMatch((a.Text ?? "").Trim()) && reader.Read(900).Items.Any(i => source8.IsMatch(Bald(i.Name))); }

        bool Measured8(Act a, Frame before, Outcome o)
        {
            if (!Counts8()) return false; var n = amount8.Match((a.Text ?? "").Trim()); if (!n.Success) return false; Func<Item> line = () => reader.Read(900).Items.FirstOrDefault(i => source8.IsMatch(Bald(i.Name))); var from = line(); if (from == null) return false;
            string name = Regex.Replace(a.Target.Trim(' ', '「', '」', '"'), @"(?<=.)\s*(?:的\s*)?(?:数?值|数字|数量|输入框?)$", "").Trim(); if (numbered.IsMatch(name) || spot.IsMatch(name)) return false; string unit = field8.IsMatch(name) || Regex.IsMatch(name, "单位|单元|unit", RegexOptions.IgnoreCase) ? n.Groups["u"].Value.Trim() : name;
            if (unit.Length > 0 && Key(unit) != Key(source8.Match(Bald(from.Name)).Groups["u"].Value))
            {
                var items = reader.Read(900).Items; var lists = items.Where(i => i.Kind == "下拉框" && !i.Disabled).OrderBy(i => i.Box.Y).ThenBy(i => i.Box.X).ToList(); var list = lists.FirstOrDefault(i => Regex.IsMatch(i.Name, "输入|源|input|from", RegexOptions.IgnoreCase)) ?? lists.FirstOrDefault(); if (list == null) return false;
                Pick8(Aim(list), list, unit, items, before, o); eye.Rest(64, 600); for (long t = Clock.Ms; (from = line()) == null && Clock.Ms - t < 900; ) Nap.Till(40); if (from == null) throw new Miss("选好了单位，没有看到要填数的地方");
            }
            string want = n.Groups["n"].Value.Replace(",", "").Replace('−', '-'); decimal num = decimal.Parse(want, System.Globalization.CultureInfo.InvariantCulture); Func<bool> shows = () => { var i = line(); decimal v; return i != null && decimal.TryParse(source8.Match(Bald(i.Name)).Groups["v"].Value.Replace(",", ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) && v == num; };
            for (int tries = 0; tries < 2 && !shows(); tries++)
            {
                Hand.Click(from.Center, false, 1, null); Nap.Fixed(40); var clear = reader.Read(900).Items.FirstOrDefault(i => i.Kind == "按钮" && Regex.IsMatch(Bald(i.Name), "^(?:清除条目|清除|Clear entry|Clear)$", RegexOptions.IgnoreCase)); if (clear != null) Hand.Click(Aim(clear), false, 1, null); else Hand.Press("esc"); Nap.Fixed(30);
                Hand.PlainLetters(); Hand.Type(want.TrimStart('-')); if (want[0] == '-') Hand.Press("f9"); for (long t = Clock.Ms; Clock.Ms - t < 900 && !shows(); ) Nap.Till(30);
            }
            var now = line(); if (!shows()) throw new Miss("数没有填进去，现在是「" + (now == null ? "" : Bald(now.Name)) + "」"); var made = reader.Read(900).Items.Select(i => Bald(i.Name)).FirstOrDefault(x => converted.IsMatch(x) && !source8.IsMatch(x)); Add(o, "现在是「" + Bald(now.Name) + "」" + (made == null ? "" : "「" + made + "」")); return true;
        }

        /// <summary>get 公里, and the converter shows another unit: it is chosen first. False when there is no such unit.</summary>
        bool Into8(string unit)
        {
            if (!Counts8() || !Regex.IsMatch(unit, @"^[^\s\d「」{}=]{1,14}$")) return false; var items = reader.Read(900).Items; if (!items.Any(i => source8.IsMatch(Bald(i.Name)))) return false; var list = items.FirstOrDefault(i => i.Kind == "下拉框" && !i.Disabled && Regex.IsMatch(i.Name, "输出|目标|output|\\bto\\b", RegexOptions.IgnoreCase)); if (list == null) return false;
            try { if (!Pick8(Aim(list), list, unit, items, eye.Now(), new Outcome())) return false; } catch (Miss) { return false; } eye.Rest(64, 600); for (long t = Clock.Ms; Clock.Ms - t < 600 && !reader.Read(900).Items.Any(i => { var m = converted.Match(Bald(i.Name)); return m.Success && Key(m.Groups["u"].Value) == Key(unit); }); ) Nap.Till(30); return true;
        }

        readonly List<string[]> filled9 = new List<string[]>(); IntPtr where9; bool tied9;
        /// <summary>Two fields can hang together: in Paint the height follows the width. What was filled in before has to be there still.</summary>
        void Held9(Act a, Outcome o)
        {
            if (tied9) return; IntPtr w = Native.GetForegroundWindow(); if (w != where9) { filled9.Clear(); where9 = w; } string name = (a.Target ?? "").Trim(), value = (a.Text ?? "").Trim(); if (name.Length == 0 || !Regex.IsMatch(value, @"^\d[\d.,]{0,12}$")) return;
            var before = filled9.Where(f => f[0] != name).ToList(); filled9.RemoveAll(f => f[0] == name); filled9.Add(new[] { name, value }); if (before.Count == 0) return; Nap.Fixed(120); Func<string, string> now = n => { var it = Named(n, 200, false, true); return it == null ? null : (it.Value ?? "").Trim(); };
            var lost = before.Select(f => new { f, v = now(f[0]) }).Where(x => x.v != null && Regex.IsMatch(x.v, @"^\d[\d.,]{0,12}$") && x.v != x.f[1]).ToList(); if (lost.Count == 0) return;
            var tie = reader.Read(900).Items.FirstOrDefault(i => !i.Words && Regex.IsMatch(i.Name, "纵横比|长宽比|宽高比|aspect", RegexOptions.IgnoreCase) && i.Turned != 0); if (tie == null) { o.Break = true; Add(o, "填了这一个以后，「" + lost[0].f[0] + "」变成了 " + lost[0].v + "，不再是刚才填的 " + lost[0].f[1]); return; }
            tied9 = true; try
            {
                var was = eye.Now(); Hand.Click(tie.Center, false, 1, null); eye.Settle(was, 260, 90, 900); foreach (var f in before.Concat(new[] { new[] { name, value } }).ToList()) Carry(new Act { Verb = "fill", Target = f[0], Text = f[1], Raw = "fill " + f[0] + " = " + f[1] }, eye.Now()); Nap.Fixed(120);
                string last = now(name); bool held = lost.All(x => now(x.f[0]) == x.f[1]) && (last == null || last == value); if (!held) o.Break = true; Add(o, "这两格会互相带动，所以关掉了「" + Yanzi.Scene.Cut(tie.Name, 20) + "」" + (held ? "，" + string.Join("，", before.Concat(new[] { new[] { name, value } }).Select(f => f[0] + " 是 " + f[1])) : "，但还是没有填对，看一眼"));
            }
            finally { tied9 = false; }
        }

        static readonly Regex both9 = new Regex(@"^[「""]?(?<of>[^「」""{}]{1,60}?)[」""]?\s*的\s*(?<w>[^的「」""{}\\/:：]{1,24}?(?:\s*(?:[，,、]|和|与|以及|及)\s*[^的「」""{}\\/:：，,、]{1,24}?)+)\s*(?:记?为|存为|叫做?|作为|\bas\b|=|→|->)\s*\{\s*(?<to>[^{}.．]{1,24}?)\s*\}$", RegexOptions.IgnoreCase);
        /// <summary>get Print Spooler 的状态和启动类型 为 {ps}: one row, several of its columns, kept as {ps.状态} and {ps.启动类型}.</summary>
        bool Both9(Act a, Outcome o)
        {
            var m = both9.Match((a.Target ?? "").Trim()); if (!m.Success) return false; string of = m.Groups["of"].Value.Trim(), to = m.Groups["to"].Value.Trim(), lost = null; var cols = Regex.Split(m.Groups["w"].Value, @"\s*(?:[，,、]|和|与|以及|及)\s*").Select(x => x.Trim()).Where(x => x.Length > 0).ToArray(); if (cols.Length < 2 || cols.Length > 8) return false; var vals = new string[cols.Length]; var told = new List<string>();
            for (int i = 0; i < cols.Length; i++)
            {
                try { Carry(new Act { Verb = "get", Target = of + " 的 " + cols[i], Raw = a.Raw }, eye.Now()); string v; vals[i] = sheets.Got.TryGetValue("", out v) ? v : ""; told.Add(cols[i] + " 是 " + Yanzi.Scene.Cut(vals[i], 80)); }
                catch (Miss e) { if (!e.Message.EndsWith("是空的", StringComparison.Ordinal)) { lost = lost ?? e.Message; if (i == 0) throw; continue; } vals[i] = Empty9(Goal, cols[i]) ?? ""; told.Add(cols[i] + " 那一格是空的" + (vals[i].Length > 0 ? "，按目标写 " + vals[i] : "")); }
            }
            sheets.Take(to, string.Join(" / ", cols.Zip(vals, (c, v) => c + ": " + v)), cols, vals.Select(v => v ?? "").ToArray()); string all = string.Join("，", told); Notes.Add("「" + of + "」的" + all + "。记成了 {" + to + "}"); Add(o, all + "。要哪一项写 {" + to + "." + cols[0] + "}" + (lost != null ? "。" + lost : "")); if (lost != null) o.Break = true; return true;
        }

        /// <summary>What the goal wants in an empty cell of this column: 没有在运行的，状态写 已停止. Or, for any column: 没写的写「无」. Null when it says nothing about it.</summary>
        public static string Empty9(string goal, string col)
        {
            var m = Regex.Match(goal ?? "", @"(?:没有?|不|未|空)[^，。；;,\n]{0,14}[，,]?\s*(?:的话)?[，,]?\s*[「""“]?" + Regex.Escape((col ?? "").Trim()) + @"[」""”]?\s*(?:这一?列|那一?[列栏格]|一栏|栏|里)?\s*(?:就|都|则|一律|统一)?\s*(?:写成?|填成?|记为?|标为?|用)\s*[「“""'‘]?(?<w>[^\s，。；;,「」“”""'’、]{1,12})[」”""'’]?(?=\s*(?:$|[，。；;,、）)]))", RegexOptions.IgnoreCase); return col != null && col.Trim().Length > 0 && m.Success ? m.Groups["w"].Value : Nothing9(goal);
        }

        /// <summary>A table with holes, where the goal has a word for them. The line with the sum keeps its holes.</summary>
        string Holes9(string text, string heading)
        {
            if (heading == null) return text; var head = heading.Split(',', '，', '\t').Select(x => x.Trim()).ToArray(); if (head.Length < 2) return text; var words = head.Select(h => Empty9(Goal, h)).ToArray(); if (words.All(string.IsNullOrEmpty)) return text;
            return string.Join("⏎", text.Split('⏎').Select(l => { if (l.IndexOf('"') >= 0 || Regex.IsMatch(l, @"^\s*(?:合计|总计|小计|总共|平均|总和|共计|total)", RegexOptions.IgnoreCase)) return l; char by = l.IndexOf('\t') >= 0 ? '\t' : ','; var c = l.Split(by); if (c.Length != head.Length || c.All(x => x.Trim().Length == 0)) return l; return string.Join(by.ToString(), c.Select((x, i) => x.Trim().Length == 0 && !string.IsNullOrEmpty(words[i]) ? words[i] : x)); }));
        }

        /// <summary>¥68.00 in one row and 23.50 in the next: the same money, so the sign goes. Also when the goal wants a sum or a number of decimals.</summary>
        void Unsigned9(List<string[]> rows, int c)
        {
            var sign = new Regex(@"^(?:[¥￥]|RMB|CNY|人民币)\s*(?<n>-?\d[\d,]*(?:\.\d+)?)$|^(?<n>-?\d[\d,]*(?:\.\d+)?)\s*(?:元|圆|块钱?)$", RegexOptions.IgnoreCase); var cells = rows.Skip(1).Select(r => r[c]).Where(x => x.Trim().Length > 0).ToList(); int with = cells.Count(x => sign.IsMatch(x)), bare = cells.Count(x => Regex.IsMatch(x, @"^-?\d[\d,]*(?:\.\d+)?$")); if (with == 0 || Regex.IsMatch(Goal, "[¥￥]\\s*\\d|货币符号|人民币符号|带单位|\\d\\s*元(?:这样|的格式)")) return;
            if (bare == 0 && !Regex.IsMatch(Goal, "小数|合计|总金额|总额|总和|求和|相加|一共多少")) return; foreach (var r in rows.Skip(1)) { var m = sign.Match(r[c]); if (m.Success) r[c] = m.Groups["n"].Value; }
        }

        string twin9;       // what a row is called here, when the goal has its name in the other language
        /// <summary>Windows Update is asked for, and this Windows calls it Windows 更新.</summary>
        Item Twin9(IEnumerable<Item> l, string name, Func<Item, bool> fits) { var hits = l.Where(i => fits(i) && i.Name.Length > 0 && Key(i.Name) != Key(name) && Tongue.Twin(i.Name, name)).ToList(); if (hits.Count == 0 || hits.Select(i => Key(i.Name)).Distinct().Count() > 1) return null; twin9 = Bald(hits[0].Name); return hits[0]; }
    }

    static partial class Terms9
    {
        const string table = "windows update|windows 更新;update|更新;firewall|防火墙;search|搜索;audio|音频;event log|事件日志;installer|安装程序;security center|安全中心;security|安全;error reporting|错误报告;remote desktop|远程桌面;bluetooth|蓝牙;camera|相机|摄像头;calculator|计算器;notepad|记事本;paint|画图;settings|设置;task scheduler|任务计划程序;disk|磁盘;network|网络;microsoft store|应用商店;store|商店;backup|备份;photos|照片;clock|时钟;mail|邮件;calendar|日历;maps|地图;weather|天气;sound recorder|录音机;snipping tool|截图工具;task manager|任务管理器;control panel|控制面板;downloads|下载;documents|文档;pictures|图片;music|音乐;videos|视频;desktop|桌面;font cache|字体缓存;fonts|字体;themes|主题;time|时间;management|管理;service|服务;services|服务;server|服务器;client|客户端;workstation|工作站;power|电源;license manager|许可证管理器;diagnostic|诊断;location|定位|位置;notifications|通知;notification|通知;printer|打印机;delivery optimization|传递优化;storage|存储;memory|内存;system|系统;display|显示;keyboard|键盘;mouse|鼠标;language|语言;recycle bin|回收站;this pc|此电脑;file explorer|文件资源管理器;user|用户;users|用户;device|设备;devices|设备;connection|连接;connections|连接;manager|管理器;host|主机;policy|策略;certificate|证书;credential|凭据;credentials|凭据;process|进程;battery|电池;sound|声音;privacy|隐私;accounts|帐户|账户;account|帐户|账户;apps|应用;app|应用;games|游戏;optional features|可选功能;virtual disk|虚拟磁盘;volume shadow copy|卷影复制";
        public static readonly List<string[]> All = table.Split(';').Select(x => x.Split('|')).ToList(), English = All.OrderByDescending(x => x[0].Length).ToList();
    }
}
