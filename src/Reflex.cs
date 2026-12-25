using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Yanzi
{
    /// <summary>
    /// What has to be done first often stands in the goal itself: 用记事本打开 C:\…, 用 Edge 打开 https://…, 打开任务管理器.
    /// That step is under way while the model is still looking at the first picture. When the model then writes the same step, it has been done already.
    /// </summary>
    sealed partial class Body
    {
        static readonly Regex polite = new Regex(@"^(?:(?:请你?|帮我|麻烦你?|先|现在)\s*)+"),
            into = new Regex(@"^(?:(?:用|使用|在)\s*)?(?:Microsoft\s*|Windows\s*(?:自带的|里的|的)?\s*)?「?(?<app>Edge|记事本|画图|文件资源管理器|资源管理器)」?\s*(?:浏览器)?\s*(?:里|中|来)?\s*(?<do>打开|整理|查看|看|把)\s*(?:文件夹|文件|网页|网址|网站|页面)?\s*(?<what>https?://\S+|[A-Za-z]:\\.+)", RegexOptions.IgnoreCase | RegexOptions.Singleline),
            inside8 = new Regex(@"^(?:(?:用|使用)\s*(?:Windows\s*(?:自带的|里的|的)?\s*)?「?(?:文件资源管理器|资源管理器)」?\s*[，,]?\s*)?在\s*「?(?<what>[A-Za-z]:\\[^，。；、：:*?""<>|\r\n「」]*?)」?\s*(?:这个)?(?:文件夹|目录)?\s*(?:里面?|中|下面?|内)\s*(?:面)?\s*[，,]?\s*(?:新建|建|创建|再建|建立)", RegexOptions.IgnoreCase),
            comes8 = new Regex(@"(?:写[到进入成在]|存[为成到在入]|保存(?:[为到成在])?|另存为?|导出[到为成]?|生成|新建|做成|放[到进在]|记[到进在]|汇总[到成]|整理[到成])\s*(?:一个|这个|新的?)?\s*(?:文件|文本|记事本)?\s*[「""“]?\s*$"),
            bare = new Regex(@"^(?<do>打开)\s*(?:文件夹|文件)?\s*(?<what>[A-Za-z]:\\.+)", RegexOptions.Singleline),
            program = new Regex(@"^(?:打开|启动|运行)\s*(?:Windows\s*(?:自带的|里的|的)?\s*)?(?:「(?<name>[^」]{2,16})」|(?<name>[\u4e00-\u9fff]{2,8}?)(?=里|中|的|，|,|。|（|\(|$))", RegexOptions.IgnoreCase),
            counting = new Regex(@"^(?:用|使用|在)\s*(?:Windows\s*(?:自带的|的)?\s*)?「?计算器", RegexOptions.IgnoreCase),
            link = new Regex(@"^https?://[^\s，。；、！？（）()「」“”'""<>]+", RegexOptions.IgnoreCase),
            words = new Regex(@"\.(txt|csv|tsv|log|md|json|xml|ini|cfg|ya?ml|srt)$", RegexOptions.IgnoreCase);

        /// <summary>Where an `open` leads: the address, the path, or the program behind the name. Two ways of writing the same come out alike.</summary>
        public string Leads(string what)
        {
            var m = Regex.Match(what, @"https?://([^\s，。；、「」]+)|([a-zA-Z]:\\[^""」]*)"); if (m.Success) return (m.Groups[1].Success ? m.Groups[1].Value : m.Value).Trim().TrimEnd('/', '\\').ToLowerInvariant();
            string name = what.Trim().Trim('「', '」', '"'); var way = Page(name); if (way != null) return string.Join(">", way).ToLowerInvariant(); string file = apps.Find(name) ?? name; return file.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) || file.StartsWith("ms-", StringComparison.OrdinalIgnoreCase) ? file.ToLowerInvariant() : Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
        }

        static readonly Regex settings = new Regex(@"^(?:(?:打开|进入|启动|在|从|到|去)\s*)?Windows\s*(?:1[01])?\s*(?:自带的|系统|的)?\s*「?设置」?\s*(?:应用|窗口)?", RegexOptions.IgnoreCase);

        /// <summary>What people ask Settings for, and the page that says it.</summary>
        static readonly string[][] asked1 = {
            new[] { "display", "分辨率|缩放比例|刷新率|显示方向|夜间模式" }, new[] { "personalization-colors", "浅色|深色|主题色|强调色|透明效果" }, new[] { "personalization-background", "桌面背景|壁纸" }, new[] { "taskbar", "任务栏" }, new[] { "about", "处理器|机带\\s*RAM|设备名称|电脑名称|计算机名|安装日期|Windows\\s*版本|操作系统版本|系统类型" },
            new[] { "dateandtime", "时区|自动设置时间" }, new[] { "regionlanguage", "国家或地区|区域格式|显示语言|首选语言" }, new[] { "clipboard", "剪贴板" }, new[] { "defaultapps", "默认浏览器|默认应用|默认程序" }, new[] { "startupapps", "开机(?:自动|时)?启动|启动应用|自启动" }, new[] { "powersleep", "睡眠|休眠|关闭屏幕|屏幕关闭|电源模式" }, new[] { "windowsupdate", "Windows\\s*更新|检查更新" },
            new[] { "mousetouchpad", "鼠标(?!指针(?:的)?(?:大小|颜色|样式))" }, new[] { "storagesense", "存储感知|临时文件" }, new[] { "network-proxy", "代理" }, new[] { "sound", "音量|扬声器|麦克风" }, new[] { "notifications", "通知" } };

        /// <summary>Addresses that sound right and that Windows does not know: it shows some page, or none.</summary>
        static readonly Dictionary<string, string> astray = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "time-language", "dateandtime" }, { "timeandlanguage", "dateandtime" }, { "time-and-language", "dateandtime" }, { "timelanguage", "dateandtime" }, { "timezone", "dateandtime" }, { "time-zone", "dateandtime" }, { "time", "dateandtime" }, { "datetime", "dateandtime" }, { "date-time", "dateandtime" }, { "date-and-time", "dateandtime" }, { "language", "regionlanguage" }, { "region", "regionlanguage" }, { "language-region", "regionlanguage" }, { "storage", "storagesense" }, { "apps", "appsfeatures" }, { "apps-features", "appsfeatures" }, { "installed-apps", "appsfeatures" }, { "update", "windowsupdate" }, { "updates", "windowsupdate" }, { "windows-update", "windowsupdate" }, { "power", "powersleep" }, { "battery", "powersleep" }, { "power-sleep", "powersleep" }, { "systeminfo", "about" }, { "system-info", "about" }, { "system-about", "about" }, { "deviceinfo", "about" }, { "device-info", "about" }, { "colors", "personalization-colors" }, { "color", "personalization-colors" }, { "background", "personalization-background" }, { "default-apps", "defaultapps" }, { "startup", "startupapps" }, { "startup-apps", "startupapps" }, { "mouse", "mousetouchpad" }, { "touchpad", "devices-touchpad" }, { "wifi", "network-wifi" }, { "proxy", "network-proxy" }, { "ethernet", "network-ethernet" }, { "screen", "display" }, { "notification", "notifications" }, { "audio", "sound" }, { "printer", "printers" } };
        static string Rightly(string target) { return Regex.Replace(target, @"ms-settings:([a-zA-Z\-]+)", m => { string right; return astray.TryGetValue(m.Groups[1].Value, out right) ? "ms-settings:" + right : m.Value; }, RegexOptions.IgnoreCase); }
        /// <summary>时区 is asked for and another page of Settings is open: which page has it.</summary>
        static string Elsewhere(string what) { var fit = asked1.Where(x => Regex.IsMatch(what, "^\\s*(?:现在的?|当前的?)?\\s*(?:" + x[1] + ")", RegexOptions.IgnoreCase)).ToList(); return fit.Count == 1 ? "ms-settings:" + fit[0][0] : null; }

        /// <summary>The page of Settings the goal is about: named as a way (系统 > 系统信息), or known by what is asked for. Null when it is neither, or could be more than one.</summary>
        static string Asked1(string rest)
        {
            string first = rest.Split('。', '；')[0]; first = Regex.Split(first, "用记事本|保存为|存为|写进|写到")[0]; var fit = asked1.Where(x => Regex.IsMatch(first, x[1], RegexOptions.IgnoreCase)).ToList(); string known = fit.Count == 1 ? "ms-settings:" + fit[0][0] : null;
            var way = Regex.Match(rest, @"^\s*的?\s*「([^」]{2,40})」"); if (!way.Success) return known; var p = Page("设置 > " + way.Groups[1].Value); if (p == null || p.Count != 1 || p[0] == "ms-settings:") return known; return known != null && !Regex.IsMatch(way.Groups[1].Value, "[>›＞→/]") ? known : p[0];       // 「时间和语言」 alone is only the way there
        }

        /// <summary>The step the goal begins with, in the words of `open`. Null when it is not plain, or when what it names is not there.</summary>
        public static string Evident(string goal) { string also; return Evident(goal, out also); }

        /// <summary>also: a folder that something is to be done with. The window shows the folder above it, and going into it would be of no use.</summary>
        public static string Evident(string goal, out string also)
        {
            also = null;
            string g = polite.Replace(goal.Trim(), ""); var set = settings.Match(g); if (set.Success) { string page = Asked1(g.Substring(set.Length)); if (page != null) return page; } var in8 = inside8.Match(g); if (in8.Success && Directory.Exists(in8.Groups["what"].Value.Trim())) return "文件资源管理器 " + in8.Groups["what"].Value.Trim(); var m = into.Match(g); if (!m.Success) m = bare.Match(g);
            if (!m.Success) { if (counting.IsMatch(g)) return "计算器"; if (Regex.IsMatch(g, @"^(?:用|使用|在)\s*(?:Windows\s*(?:自带的|的)?\s*)?「?画图」?\s*(?:里|中)?\s*(?:新建|画|创建)")) return "画图"; m = program.Match(g); return m.Success && Apps.Known(m.Groups["name"].Value.Trim()) ? m.Groups["name"].Value.Trim() : null; }
            string app = m.Groups["app"].Value, what = m.Groups["what"].Value, how = m.Groups["do"].Value; var url = link.Match(what); if (url.Success) return app.Equals("Edge", StringComparison.OrdinalIgnoreCase) && how == "打开" ? "Edge " + url.Value : null;
            string path = Named(what); if (path == null) return null; bool file = File.Exists(path); string after = what.Substring(path.Length).TrimStart(' ', '\\', '」', '"');
            if (!file && Regex.IsMatch(after, @"^(?:这个|整个)?(?:文件夹|目录)?\s*的\s*(?:属性|大小|名)")) return null;
            if (app == "记事本") return file && words.IsMatch(path) ? "记事本 " + path : null; if (app == "画图") return file && pictures.IsMatch(path) ? "画图 " + path : null; if (app.Length == 0) return !file ? "文件资源管理器 " + path : words.IsMatch(path) ? "记事本 " + path : null; if (app.Equals("Edge", StringComparison.OrdinalIgnoreCase)) return null;
            // Of a folder it matters whether something is to be done in it or with it. In the second case the window has to show the folder above.
            if (!file && how == "把" && !Regex.IsMatch(after, "^(?:里|中|下|内)")) { also = path.ToLowerInvariant(); path = Path.GetDirectoryName(path); if (path == null) return null; } return "文件资源管理器 " + path;
        }

        /// <summary>right 照片 while the window shows what is inside 照片: the folder itself is meant, and that can only be seen from the folder above. Otherwise the click would land on the tab of the window.</summary>
        void Above(string target, Frame before)
        {
            if (Windows.Describe(Native.GetForegroundWindow()).Class != "CabinetWClass") return; string here = Here(), name = Key(target.Trim('「', '」', ' ')); if (here == null || name.Length == 0 || Key(Path.GetFileName(here)) != name || Path.GetDirectoryName(here) == null) return;
            if (!reader.Read(900).Items.Any(i => i.Kind == "列表项" && Key(i.Name) == name)) Open("文件资源管理器 " + Path.GetDirectoryName(here), before);
        }

        public bool Swift;       // the steps come from the plan at the moment, and nobody looks at the screen between them
        string[] later;

        /// <summary>The gist of a long text was put off while nobody needed it. Now somebody looks again. last: nothing has been worked out since.</summary>
        public void CatchUp(bool last)
        {
            Swift = false; var l = later; later = null; if (l == null || !last) return;       // whatever was needed from it has been worked out by now
            int at = Notes.IndexOf(l[2]); if (at < 0) return; string said; if (last) { unread = new[] { l[0], l[1] }; said = Answer(); } else said = Digest(l[0], l[1]); if (said != null) Notes[at] = l[2] + "，里面：" + said;
        }

        /// <summary>fill 打印机 = Microsoft Print to PDF, in a dialog that shows its printers as a list: the entry of that name. Null when there is a field of the first name, or not exactly one such entry.</summary>
        public Item Offered6(string target, string text)
        {
            var front = Windows.Describe(Native.GetForegroundWindow()); if (front.Class != "#32770" || Key(text).Length < 2) return null; string name = Key(target.Trim(' ', '「', '」', '"'));
            for (long t = Clock.Ms; ; Nap.For(60))
            {
                var here = reader.Read(900).Items; if (here.Any(i => (i.Kind == "输入框" || i.Kind == "下拉框") && Key(i.Name) == name)) return null; var hits = here.Where(i => i.Kind == "列表项" && !i.Disabled && Key(i.Name) == Key(text)).ToList();
                if (hits.Count == 1) return hits[0]; if (hits.Count > 1 || Clock.Ms - t > 1500) return null;
            }
        }

        /// <summary>Whether the window in front has exactly one thing of this name, so that nobody has to look which one is meant.</summary>
        static readonly Regex showsDay = new Regex(@"^\D{0,3}\d{4}\D{1,3}\d{1,2}\D{1,3}\d{1,2}\D{0,3}$");       // a button that shows the date it opens a calendar for
        public bool Plainly(string target, bool field)
        {
            string want = Key(target.Trim(' ', '「', '」', '"')); if (want.Length == 0 || numbered.IsMatch(target) || spot.IsMatch(target)) return false; string less = field ? "" : Key(sort.Replace(target.Trim(' ', '「', '」', '"'), ""));       // 文本工具 is the button 文本
            var front = Windows.Describe(Native.GetForegroundWindow()); bool web = Web(front), far = false, menu = !web && !field && burger.IsMatch(target.Trim(' ', '「', '」', '"')); if (web && !field && leaf.IsMatch(target.Trim(' ', '「', '」', '"'))) { for (long t = Clock.Ms; Clock.Ms - t < 2500; Nap.For(120)) if (stands.IsMatch(reader.Whole(1500000) ?? "")) return true; return false; }
            for (long t = Clock.Ms; ; Nap.For(80))
            {
                var here = reader.Read(900).Items; var hits = here.Where(i => !i.Words && !i.Disabled && i.Kind != "区域" && i.Kind != "窗口" && (i.Kind == "输入框" || i.Kind == "下拉框" || !field || i.Kind == "按钮" && showsDay.IsMatch(Bald(i.Value))) && Key(i.Name) == want).GroupBy(i => i.Center.X / 40 + "," + i.Center.Y / 24).ToList();
                if (hits.Count == 0 && less.Length > 1 && less != want) hits = here.Where(i => !i.Words && !i.Disabled && (i.Kind == "按钮" || i.Kind == "链接" || i.Kind == "菜单项" || i.Kind == "标签页" || i.Kind == "单选" || i.Kind == "复选框") && Key(i.Name) == less).GroupBy(i => i.Center.X / 40 + "," + i.Center.Y / 24).ToList();
                if (hits.Count > 1) { var sure = hits.Where(g => g.Any(i => i.Kind == "链接" || i.Kind == "按钮" || i.Kind == "菜单项" || i.Kind == "标签页")).ToList(); if (sure.Count == 1) hits = sure; }       // a link and the line of the list it stands in
                if (hits.Count == 1) return true; if (hits.Count > 1) return false; if (menu) { if (here.Any(i => i.Kind == "按钮" && unfold.IsMatch(Bald(i.Name)))) return true; }
                else if (!web && !field && want.Length >= 2 && here.Count(i => (i.Kind == "列表项" || i.Kind == "菜单项") && !i.Disabled && (want.Length >= 3 ? Key(i.Name).StartsWith(want, StringComparison.Ordinal) : Bald(i.Name).StartsWith(target.Trim(' ', '「', '」', '"') + " ", StringComparison.OrdinalIgnoreCase))) == 1) return true;       // 日期计算 计算器
                if (!web && !field && !far && Clock.Ms - t > 200 && here.Count > 4) { far = true; if (reader.Beyond(i => !i.Words && !i.Disabled && (Key(i.Name) == want || want.Length >= 2 && i.Kind == "列表项" && Key(i.Name).StartsWith(want, StringComparison.Ordinal))) == 1) return true; }       // further down in the same list
                if (!web && !field && !menu && Clock.Ms - t > 300 && here.Count(i => i.Kind == "下拉框" && !i.Disabled) == 1) return true;       // or inside the only list that drops down
                if (!web && !field && Clock.Ms - t > 300 && here.Any(i => i.Kind == "按钮" && unfold.IsMatch(Bald(i.Name)))) return true;       // it can only be behind that button
                if (web && !field && !far && here.Count > 12) { far = true; if (reader.Beyond(i => !i.Words && !i.Disabled && Key(i.Name) == want) == 1) return true; }       // further down on the page
                if (Clock.Ms - t > (web && here.Count <= 12 ? 2500 : 900)) return false;
            }
        }

        /// <summary>The one text file the goal wants written and that is not there yet, or null.</summary>
        public string Wanted() { var l = target.Matches(Goal).Cast<Match>().Select(m => m.Groups[1].Value.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); return l.Count == 1 && (!File.Exists(l[0]) || Size(l[0]) == 0) ? l[0] : null; }

        /// <summary>The file that the Notepad window in front shows, when these steps have opened it.</summary>
        public string Paper1() { string title = Windows.Describe(Native.GetForegroundWindow()).Title; return files.Keys.Concat(made).FirstOrDefault(f => title.IndexOf(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase) >= 0); }

        /// <summary>
        /// The programmer view of the calculator takes a number in the base that is chosen there. on: that base. want: the one in which the goal gives this number, null when that cannot be told.
        /// False in every other view.
        /// </summary>
        public bool Based(string goal, string number, out string on, out string want)
        {
            on = want = null; var all = reader.Read(900).Items.Where(i => bases.IsMatch(Bald(i.Name))).ToList(); if (all.Count < 3) return false;
            var now = all.FirstOrDefault(i => i.On); if (now != null) on = Called1(bases.Match(Bald(now.Name)).Groups[1].Value); string n = Regex.Escape(number.TrimEnd('=', ' '));
            var said = Regex.Match(goal, @"(十六|十|八|二)进制(?:的|数字?|整数|表示|是|为|[：:「“\s])*" + n + @"(?![\dA-Fa-f])"); if (!said.Success) said = Regex.Match(goal, @"(?<![\dA-Fa-f])" + n + @"[」”\s]*(?:从|由|是|这个|[（(])*\s*(十六|十|八|二)进制(?!数?(?:是|为)?(?:多少|什么))");
            if (said.Success) want = said.Groups[1].Value + "进制"; else if (Regex.IsMatch(number, @"[2-9]") && !Regex.IsMatch(number, "[A-Fa-f]")) want = "十进制"; return true;
        }

        static string Called1(string s) { switch (s.ToUpperInvariant()) { case "HEX": return "十六进制"; case "DEC": return "十进制"; case "OCT": return "八进制"; case "BIN": return "二进制"; default: return s; } }

        /// <summary>How many lines this text will have once the names in braces are filled in. 0 when that cannot be said yet.</summary>
        public int High(string text) { try { return sheets.Whole(sheets.Fill(text)).Trim('⏎', '\n', ' ').Split('⏎', '\n').Length; } catch (Miss) { return 0; } }

        /// <summary>What will stand in the file once these steps are done: a new page of Notepad, words, saving. Null when they are anything else.</summary>
        public string Draft(List<Act> steps, out string path)
        {
            path = null; if (steps.Count < 3 || steps[0].Verb != "open" || Apps.Exe(steps[0].Target.Trim()) != "notepad") return null; var to1 = steps.FirstOrDefault(x => x.Verb == "save"); string into1 = to1 == null ? "" : to1.Target.Trim(' ', '「', '」', '"'); bool csv1 = Regex.IsMatch(into1, @"\.(csv|tsv)$", RegexOptions.IgnoreCase); var b = new System.Text.StringBuilder(); int i = 1;
            try { for (; i < steps.Count; i++) if (steps[i].Verb == "type") { string note = null, t = steps[i].Text; string how1, full1 = sheets.Whole(sheets.Fill(sheets.Rowed1(Numbered(t), csv1))); if (Free) { b.Append(full1); continue; } if (csv1 && (b.Length == 0 || Topped5(b.ToString(), into1))) full1 = Laid1(t, full1, into1, out how1); string picks5 = Picked1(t, csv1, b.Length == 0, into1); if (picks5 != null) full1 = picks5; if (csv1 && full1.IndexOf('⏎') >= 0) full1 = Once5(b.ToString(), Places6(sheets.Unsigned5(full1, Heading1(into1)), Heading1(into1))); full1 = Formed(t, full1, ref note, true); if (i > 1 && steps[i - 1].Verb == "type") full1 = Broken5(b.ToString(), full1, csv1); b.Append(csv1 ? sheets.Quoted(full1) : full1); } else if (steps[i].Verb == "key" && Regex.IsMatch(steps[i].Text.Trim(), "^(enter|return)$", RegexOptions.IgnoreCase)) b.Append("\n"); else break; } catch (Miss) { return null; }
            if (b.Length == 0 || i >= steps.Count || steps[i].Verb != "save" || steps.Skip(i + 1).Any(x => x.Verb != "done" && x.Verb != "move" && x.Verb != "copy" && x.Verb != "rename" && x.Verb != "zip" && x.Verb != "shortcut" && x.Verb != "mkdir" && !(x.Verb == "key" && Regex.IsMatch(x.Text.Trim(), @"^alt\+f4$", RegexOptions.IgnoreCase)))) return null; path = steps[i].Target.Trim(' ', '「', '」', '"'); return Regex.IsMatch(path, @"^[A-Za-z]:\\.+\.(txt|csv|tsv|md|log|json|ini)$", RegexOptions.IgnoreCase) ? Even2(b.ToString()) : null;
        }

        static string Even2(string s) { return s.Replace("⏎", "\n").Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd('\n', ' '); }

        /// <summary>Whether this is what the file on the disk holds, letter for letter.</summary>
        public bool Wrote(string path, string text) { var b = File.Exists(path) ? Bytes(path) : null; return b != null && Even2(System.Text.Encoding.UTF8.GetString(b).TrimStart('\uFEFF')) == text; }

        /// <summary>A table that went into a .csv with nothing between its columns. Said once; whoever saves it again means it.</summary>
        void Uncut(string path)
        {
            path = path.Trim(' ', '「', '」', '"'); if (!sheets.Wide || !Regex.IsMatch(path, @"\.(csv|tsv)$", RegexOptions.IgnoreCase) || !File.Exists(path)) return; var b = Bytes(path); string t = b == null ? "" : System.Text.Encoding.UTF8.GetString(b).Trim('\uFEFF', '\r', '\n', ' ');
            if (t.Length < 12 || Regex.IsMatch(t, @"[,，;\t]") || !warned.Add("csv " + Key(path))) return; throw new Miss("存是存了，但「" + Path.GetFileName(path) + "」里一个逗号也没有，各列没有分开，不是一张表。整张表写出来是 type {表格}：先 key ctrl+a，再 type，再 save");
        }

        /// <summary>What the program counted when it held a text against the tables that were read.</summary>
        public string Compared(string text) { return sheets.Facts(text, Goal); }

        static readonly Regex unfold = new Regex(@"^(打开导航(菜单|窗格)?|open navigation( menu| pane)?)$", RegexOptions.IgnoreCase);

        internal static bool Unfolds8(string name) { name = name.Trim(' ', '「', '」', '"'); return burger.IsMatch(name) || burger8.IsMatch(name) || unfold.IsMatch(name); }
        static readonly Regex burger = new Regex(@"^(?:[^\s，。的]{0,8}的?)?(?:左上角|左侧|左边)的?(?:汉堡|导航|三条?横线|主)(?:菜单|导航)?(?:按钮|图标)?$|^[^\s，。的]{1,8}的?(?:左上角|左侧|左边)的?菜单(?:按钮|图标)?$|^(左上角的?|左侧的?)?(?:(汉堡|导航|三横线?|三条横线|主导航|左侧导航)(菜单)?(按钮|图标|窗格|栏)?|主?菜单(按钮|图标))$");

        static readonly Regex burger8 = new Regex("^(?:(?:左上角|左侧|左边)的?菜单|主?菜单)$");       // only where nothing on the screen has that very name

        /// <summary>压缩为 ZIP 文件 is asked for, and the open menu has 压缩到..., with ZIP 文件 behind it. An entry that begins alike and unfolds is looked into.</summary>
        Item Deeper8(string target)
        {
            string want = Key(target.Trim(' ', '「', '」', '"')); var s = reader.Read(900); if (want.Length < 4 || Menu(s).Count == 0) return null; Func<Item, string> bare = i => Key(Bald(i.Name)).TrimEnd('.', '…');
            var doors = s.Items.Where(i => i.Kind == "菜单项" && !i.Disabled).Where(i => { string n = bare(i); int k = 0; while (k < n.Length && k < want.Length && n[k] == want[k]) k++; return k >= 2 && n.Length < want.Length; }).ToList(); if (doors.Count != 1 || !reader.Folds(doors[0].Center)) return null;
            var had = new HashSet<string>(s.Items.Where(i => i.Kind == "菜单项").Select(i => i.Name)); Hand.Click(doors[0].Center, false, 1, null); Func<Item> inner = () => reader.Read(900).Items.Where(i => i.Kind == "菜单项" && !i.Disabled && !had.Contains(i.Name) && bare(i).Length >= 2 && (want.Contains(bare(i)) || bare(i).Contains(want))).OrderByDescending(i => bare(i).Length).FirstOrDefault();
            for (long t = Clock.Ms; Clock.Ms - t < 1500; Nap.Till(50)) if (inner() != null) { eye.Rest(64, 600); return inner(); } return null;
        }

        /// <summary>The button with the three lines, which every program calls differently. Null when nothing like it was asked for, or it is not there.</summary>
        Item Burger(string target)
        {
            string of = target.Trim(' ', '「', '」', '"'); bool plain = burger8.IsMatch(of); if (!plain && !burger.IsMatch(of)) return null;
            for (long t = Clock.Ms; ; Nap.For(60)) { var items = reader.Read(900).Items; if (plain && items.Any(i => !i.Words && Regex.IsMatch(Key(i.Name), "^主?菜单$"))) return null; var nav = items.FirstOrDefault(i => i.Kind == "按钮" && !i.Disabled && unfold.IsMatch(Bald(i.Name))); if (nav != null || Clock.Ms - t > (plain ? 260 : 700)) return nav; }
        }

        static readonly Regex leaf = new Regex(@"^(?:(?:去|到|翻到|跳到|go to)\s*)?(?:page\s*(?<n>\d{1,3})|第\s*(?<n>\d{1,3})\s*页|(?<n>\d{1,3})\s*页)(?:\s*的?\s*(?:链接|按钮|link))?$", RegexOptions.IgnoreCase), stands = new Regex(@"\bpage\s+(?<at>\d{1,4})\s+of\s+(?<of>\d{1,4})\b|第\s*(?<at>\d{1,4})\s*[/／]\s*(?<of>\d{1,4})\s*页|第\s*(?<at>\d{1,4})\s*页\s*[，,/／]?\s*共\s*(?<of>\d{1,4})\s*页", RegexOptions.IgnoreCase);

        /// <summary>Page 3 of a site that offers nothing but "next": turns one page after another, and reads each time where it is. False when this is no such page, or the page has a link of that very name.</summary>
        bool Turn(string target, Outcome o)
        {
            var m = leaf.Match(target.Trim(' ', '「', '」', '"')); if (!m.Success) return false; var front = Windows.Describe(Native.GetForegroundWindow()); if (!Web(front)) return false; string name = Key(target.Trim(' ', '「', '」', '"'));
            Loaded(8000); if (reader.Read(900).Items.Any(i => !i.Words && Key(i.Name) == name) || reader.Beyond(i => !i.Words && Key(i.Name) == name) > 0) return false; var on = stands.Match(reader.Whole(1500000) ?? ""); if (!on.Success) return false;
            int want = int.Parse(m.Groups["n"].Value), at = int.Parse(on.Groups["at"].Value), of = int.Parse(on.Groups["of"].Value); if (want < 1 || want > of) throw new Miss("一共只有 " + of + " 页，没有第 " + want + " 页"); if (want < at || want - at > 30) return false; if (want == at) { Add(o, "已经在第 " + at + " 页，共 " + of + " 页"); return true; }
            while (at < want)
            {
                if (!reader.Next()) throw new Miss("到了第 " + at + " 页，没有找到「下一页」"); int now = at;
                for (long t = Clock.Ms; now == at && Clock.Ms - t < 12000; ) { Nap.For(90); var x = stands.Match(reader.Whole(1500000) ?? ""); if (x.Success) now = int.Parse(x.Groups["at"].Value); else if (Clock.Ms - t > 1500) Loaded(3000); }
                if (now == at) throw new Miss("点了「下一页」，还是第 " + at + " 页"); at = now; came = Clock.Ms;
            }
            if (at != want) throw new Miss("翻过了头，现在在第 " + at + " 页"); Loaded(8000); eye.Settle(eye.Latest, 200, 120, 1500); Add(o, "一页页翻到了第 " + at + " 页，共 " + of + " 页"); return true;
        }

        static readonly Regex pages8 = new Regex("^(?:标准|科学|绘图|程序员|日期计算|货币|体积|容量|长度|重量和质量|重量|质量|温度|能量|面积|速度|时间|功率|数据|压力|角度)$");
        /// <summary>Many of the newer programs keep their pages behind one button at the top left. What cannot be seen anywhere else is looked for there.</summary>
        void Unfold(string target)
        {
            if (numbered.IsMatch(target) || spot.IsMatch(target)) return; string want = Key(target.Trim(' ', '「', '」', '"')); if (want.Length == 0) return; Item nav = null; bool page8 = Counts8() && pages8.IsMatch(want);
            for (long t = Clock.Ms; !page8; Nap.For(70))       // the choice may be waiting inside the only drop-down list there is
            {
                var s = reader.Read(900); if (Web(s.Front) || s.Items.Any(i => Fit(i, want, false) > 0) || s.Items.Any(i => !i.Words && !i.Disabled && i.Kind != "输入框" && Key(i.Name).Length >= 2 && Key(i.Name).Length < want.Length && want.Contains(Key(i.Name)))) break; /* 翻转 is there, and 水平翻转 is kept under it */ var drops = s.Items.Where(i => i.Kind == "下拉框" && !i.Disabled).ToList(); if (drops.Count != 1) break; if (Clock.Ms - t < 350) continue;
                Hand.Click(Aim(drops[0]), false, 1, null); for (long u = Clock.Ms; Clock.Ms - u < 900; Nap.Till(50)) if (reader.Read(900).Items.Any(i => (i.Kind == "列表项" || i.Kind == "菜单项") && Fit(i, want, false) > 0)) { eye.Settle(eye.Latest, 120, 100, 700); return; }
                Hand.Press("esc"); eye.Settle(eye.Latest, 150, 90, 600); break;
            }
            for (long t = Clock.Ms; ; Nap.For(70)) { var s = reader.Read(900); nav = Web(s.Front) ? null : s.Items.FirstOrDefault(i => i.Kind == "按钮" && unfold.IsMatch(Bald(i.Name))); if (s.Items.Any(i => Fit(i, want, false) > 0)) return; if (nav == null && page8 && Clock.Ms - t < 1500) continue; if (nav == null) return; if (page8 || Clock.Ms - t > 450) break; }
            Hand.Click(Aim(nav), false, 1, null); for (long t = Clock.Ms; Clock.Ms - t < 1300; Nap.Till(50)) if (reader.Read(900).Items.Any(i => Fit(i, want, false) > 0)) { eye.Settle(eye.Latest, 120, 100, 700); return; }
            var there = reader.Read(900).Items.Where(i => i.Kind == "列表项" && i.Name.Length > 0).Select(i => Bald(i.Name)).Distinct().Take(20).ToList(); Hand.Press("esc"); eye.Settle(eye.Latest, 150, 90, 700); throw new Miss("屏幕上没有找到「" + target.Trim('「', '」', ' ') + "」，左上角的导航里也没有" + (there.Count > 0 ? "，那里有：" + string.Join("、", there) : ""));
        }

        /// <summary>Whether Notepad was opened with this very file, so that saving takes no time worth using.</summary>
        public bool Named1(string path) { return blank != null && string.Equals(path.Trim(), blank, StringComparison.OrdinalIgnoreCase); }

        static readonly Dictionary<string, string> pages = new Dictionary<string, string> {
            { "系统", "system" }, { "系统>屏幕", "display" }, { "系统>显示", "display" }, { "系统>声音", "sound" }, { "系统>通知", "notifications" }, { "系统>专注", "quiethours" }, { "系统>电源", "powersleep" }, { "系统>电源和电池", "powersleep" }, { "系统>存储", "storagesense" }, { "系统>就近共享", "crossdevice" }, { "系统>多任务处理", "multitasking" }, { "系统>激活", "activation" }, { "系统>疑难解答", "troubleshoot" }, { "系统>恢复", "recovery" }, { "系统>投影到此电脑", "project" }, { "系统>远程桌面", "remotedesktop" }, { "系统>剪贴板", "clipboard" }, { "系统>关于", "about" }, { "系统>系统信息", "about" },
            { "蓝牙和其他设备", "bluetooth" }, { "蓝牙和其他设备>设备", "connecteddevices" }, { "蓝牙和其他设备>打印机和扫描仪", "printers" }, { "蓝牙和其他设备>鼠标", "mousetouchpad" }, { "蓝牙和其他设备>触摸板", "devices-touchpad" }, { "蓝牙和其他设备>笔和windowsink", "pen" }, { "蓝牙和其他设备>自动播放", "autoplay" }, { "蓝牙和其他设备>usb", "usb" }, { "蓝牙和其他设备>摄像头", "camera" },
            { "网络和internet", "network" }, { "网络和internet>以太网", "network-ethernet" }, { "网络和internet>wlan", "network-wifi" }, { "网络和internet>vpn", "network-vpn" }, { "网络和internet>代理", "network-proxy" }, { "网络和internet>拨号", "network-dialup" }, { "网络和internet>移动热点", "network-mobilehotspot" }, { "网络和internet>高级网络设置", "network-advancedsettings" },
            { "个性化", "personalization" }, { "个性化>背景", "personalization-background" }, { "个性化>颜色", "personalization-colors" }, { "个性化>主题", "themes" }, { "个性化>锁屏界面", "lockscreen" }, { "个性化>开始", "personalization-start" }, { "个性化>任务栏", "taskbar" }, { "个性化>字体", "fonts" }, { "个性化>触摸键盘", "personalization-touchkeyboard" }, { "个性化>文本输入", "personalization-textinput" },
            { "应用", "appsfeatures" }, { "应用>安装的应用", "appsfeatures" }, { "应用>应用和功能", "appsfeatures" }, { "应用>高级应用设置", "advanced-apps" }, { "应用>默认应用", "defaultapps" }, { "应用>可选功能", "optionalfeatures" }, { "应用>启动", "startupapps" }, { "应用>离线地图", "maps" }, { "应用>视频播放", "videoplayback" },
            { "帐户", "accounts" }, { "帐户>你的信息", "yourinfo" }, { "帐户>登录选项", "signinoptions" }, { "帐户>电子邮件和帐户", "emailandaccounts" }, { "帐户>其他用户", "otherusers" }, { "时间和语言", "dateandtime" }, { "时间和语言>日期和时间", "dateandtime" }, { "时间和语言>语言和区域", "regionlanguage" }, { "时间和语言>输入", "typing" }, { "时间和语言>键入", "typing" }, { "时间和语言>语音", "speech" },
            { "辅助功能", "easeofaccess" }, { "辅助功能>文本大小", "easeofaccess-display" }, { "辅助功能>视觉效果", "easeofaccess-visualeffects" }, { "辅助功能>鼠标指针和触控", "easeofaccess-mousepointer" }, { "辅助功能>文本光标", "easeofaccess-cursor" }, { "辅助功能>放大镜", "easeofaccess-magnifier" }, { "辅助功能>颜色滤镜", "easeofaccess-colorfilter" }, { "辅助功能>对比度主题", "easeofaccess-highcontrast" }, { "辅助功能>讲述人", "easeofaccess-narrator" }, { "辅助功能>音频", "easeofaccess-audio" }, { "辅助功能>字幕", "easeofaccess-closedcaptioning" }, { "辅助功能>键盘", "easeofaccess-keyboard" }, { "辅助功能>鼠标", "easeofaccess-mouse" },
            { "隐私和安全性", "privacy" }, { "隐私和安全性>windows安全中心", "windowsdefender" }, { "隐私和安全性>查找我的设备", "findmydevice" }, { "隐私和安全性>开发者选项", "developers" }, { "隐私和安全性>常规", "privacy-general" }, { "windows更新", "windowsupdate" }, { "windows更新>更新历史记录", "windowsupdate-history" }, { "windows更新>高级选项", "windowsupdate-options" } };

        /// <summary>设置 > 系统 > 屏幕: the page itself where Windows has an address for it (ms-settings:display), and the names still to be clicked after that. Null when this is no way through Settings.</summary>
        public static List<string> Page(string what)
        {
            var m = Regex.Match(what.Trim(), @"^「?(?:Windows\s*)?(?:的)?设置」?\s*[>›＞→/]\s*(\S.*)$", RegexOptions.IgnoreCase); if (!m.Success) return null; var parts = m.Groups[1].Value.Split('>', '›', '＞', '→', '/').Select(p => p.Trim().Trim('「', '」')).Where(p => p.Length > 0).ToList();
            Func<string, string> key = p => Key(p).Replace("账户", "帐户"); for (int n = parts.Count; n > 0; n--) { string uri; if (pages.TryGetValue(string.Join(">", parts.Take(n).Select(key)), out uri)) return new[] { "ms-settings:" + uri }.Concat(parts.Skip(n)).ToList(); } return new[] { "ms-settings:" }.Concat(parts).ToList();
        }

        static readonly Regex paths = new Regex(@"[A-Za-z]:\\[^，。；、：:*?""<>|\r\n「」（(]*?\.\w{1,5}(?!\w)");
        /// <summary>The one text file the goal wants to have made, null when there is none or more than one.</summary>
        public string Outcome1() { var l = absent.Where(p => Regex.IsMatch(p, @"\.(txt|md)$", RegexOptions.IgnoreCase)).ToList(); return l.Count == 1 ? l[0] : null; }
        /// <summary>What a text file holds, null when it is not there.</summary>
        public string Holds1(string path) { var b = File.Exists(path) ? Bytes(path) : null; return b == null || b.Length > 100000 ? null : Even2(System.Text.Encoding.UTF8.GetString(b).TrimStart('\uFEFF')); }

        /// <summary>Whether this is only a title that stands over other things: words of that name are there, and nothing that can be pressed is called so.</summary>
        public bool Heading(string target)
        {
            string want = Key(target.Trim(' ', '「', '」', '"')); if (want.Length < 2 || numbered.IsMatch(target) || spot.IsMatch(target)) return false; var front = Windows.Describe(Native.GetForegroundWindow()); if (Web(front)) return false;
            var here = reader.Read(900).Items; return here.Any(i => i.Words && Key(i.Name) == want) && !here.Any(i => !i.Words && Key(i.Name) == want);
        }

        /// <summary>A question or a window for saving that these steps have left open: whatever it belongs to is not finished.</summary>
        public string Open1()
        {
            var w = Windows.Describe(Native.GetForegroundWindow()); if (!Dialog(w) || !Regex.IsMatch(w.Title, "^(?:确认.{0,6}|另存为|保存.{0,6}|打开|替换.{0,6}|Save As|Confirm.{0,12})$", RegexOptions.IgnoreCase) || Regex.IsMatch(Goal, "窗口|对话框|弹窗|dialog", RegexOptions.IgnoreCase)) return null;
            return "还开着「" + w.Title + "」这个窗口，没有回答它，这一步还没有做完";
        }

        /// <summary>What nobody has to judge: a file the goal wants to have made is not there, is empty, or has the ending of a text and holds none. Null when there is nothing of the kind.</summary>
        public string Unfit()
        {
            var own = absent.Where(p => { string d = Path.GetDirectoryName(p), n = Path.GetFileName(p); return d != null && Directory.Exists(d) && !Regex.IsMatch(n, @"[\u4e00-\u9fff]\s|\s[\u4e00-\u9fff]"); }).ToList(); if (own.Count == 0) return null;
            foreach (var p in own.Where(p => File.Exists(p) && Regex.IsMatch(p, @"\.(txt|csv|tsv|md|log|json|ini)$", RegexOptions.IgnoreCase)))
            {
                var b = Bytes(p); if (b == null) continue; if (b.Length == 0) return Path.GetFileName(p) + " 是空的，里面什么都没有"; bool wide = b.Length > 1 && (b[0] == 0xFF && b[1] == 0xFE || b[0] == 0xFE && b[1] == 0xFF);
                if (!wide && b.Take(4000).Any(x => x == 0)) return Path.GetFileName(p) + " 里不是文字，是 " + b.Length + " 字节的" + (Picture(p) ?? "别的东西") + "。要重新写：open 记事本，type 要写的内容（取到的写 {名字}），再 save " + p;
            }
            foreach (var p in own.Where(p => File.Exists(p) && Regex.IsMatch(p, @"\.(txt|md)$", RegexOptions.IgnoreCase)))        // 写到 网络.txt，两行
            {
                var m8 = Regex.Match(Goal, Regex.Escape(Path.GetFileName(p)) + @"[」""”']?\s*[，,：:（(]?\s*(?:一共|总共|共|正好|只写|只|就)?\s*(?<n>[两二三四五六七八九十]|\d{1,2})\s*行(?=[，,。；;：:）)]|\s*$)"); var b8 = m8.Success ? Bytes(p) : null; if (b8 == null) continue; int n8 = Count9(m8.Groups["n"].Value); var l8 = Decoded(b8).Split('\n').Select(x => x.Trim('\r', ' ', '\t', '\uFEFF')).Where(x => x.Length > 0).ToList(); if (n8 < 1 || l8.Count == n8) continue;
                return Path.GetFileName(p) + " 要的是 " + n8 + " 行，现在是 " + l8.Count + " 行：" + Yanzi.Scene.Cut(string.Join("⏎", l8), 300) + "。" + (l8.Count > n8 ? "一项有几个值的写在同一行，用顿号隔开" : "缺的补上") + "。改好整篇再 save " + p;
            }
            if (Regex.IsMatch(Goal, @"画(?!图|板|布|面|质|册|廊|像)|写上|加上|标出|\bdraw", RegexOptions.IgnoreCase) && !Regex.IsMatch(Goal, @"空白|纯.{0,3}色|[填铺涂画]满|整(?:张|个|幅|块)|背景", RegexOptions.IgnoreCase)) foreach (var p in own.Where(p => File.Exists(p) && Regex.IsMatch(p, @"\.(png|jpe?g|bmp|gif)$", RegexOptions.IgnoreCase))) { string seen4 = Picture(p); if (seen4 != null && seen4.Contains("看不出画了东西")) return Path.GetFileName(p) + " 整张都是同一种颜色，看不出画了东西。要画的形状得比画布小，四周留出底色：先 key ctrl+z 退回去，重新画好，再 save " + p; }
            if (own.All(p => !File.Exists(p) && !Directory.Exists(p)) && !Regex.IsMatch(Goal, @"如果|要是|假如|若|不存在|有没有|是否|\bif\b", RegexOptions.IgnoreCase)) return "磁盘上没有 " + string.Join("、", own.Take(3)) + "，目标里要的就是它"; return null;
        }

        string[] absent = new string[0];       // files the goal speaks of that were not there when the work began
        static string[] Unmade(string goal) { return paths.Matches(goal).Cast<Match>().Select(m => m.Value.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Where(p => !File.Exists(p) && !Directory.Exists(p)).ToArray(); }

        /// <summary>For the last check: of the files the goal speaks of, which ones did not exist. A file that was to be changed and was made anew instead looks right on the screen.</summary>
        public string Absent(string but = null) { var l = absent.Where(p => !string.Equals(p, but, StringComparison.OrdinalIgnoreCase)).ToList(); return l.Count == 0 ? "" : "\n程序查过磁盘：" + string.Join("；", l.Select(p => p + " 开始时不存在，" + (File.Exists(p) ? "现在的这个是这次才做出来的" : "现在也没有"))) + "。目标本来就要做出它，这很正常；目标是要打开它看、改它里面原有的内容，那它就是缺了，自己新建一个来代替，算没做到。"; }

        /// <summary>open 记事本 C:\…\缺失.txt, for a text that the goal wants written into that very file, which is not there yet: a new page is meant. The path, or null.</summary>
        public static string Fresh8(string goal, string what)
        {
            var m = Regex.Match(what ?? "", @"^(?:(?:用\s*)?(?:Windows\s*)?(?:记事本|notepad(?:\.exe)?)\s+)?[「""“]?(?<p>[A-Za-z]:\\[^「」""“”<>|*?]+?\.(?:txt|csv|tsv|md|log))[」""”]?\s*$", RegexOptions.IgnoreCase); if (!m.Success) return null; string path = m.Groups["p"].Value.Trim(); try { if (File.Exists(path) || Directory.Exists(path) || !Directory.Exists(Path.GetDirectoryName(path))) return null; } catch (ArgumentException) { return null; }
            int at = (goal ?? "").IndexOf(path, StringComparison.OrdinalIgnoreCase); return at > 0 && comes8.IsMatch(goal.Substring(Math.Max(0, at - 20), Math.Min(20, at))) ? path : null;
        }

        /// <summary>A file that is to be opened and is not there: Notepad would offer to make it, and after that it looks as if it had been there all along. Null when there is nothing wrong.</summary>
        string Gone(string path)
        {
            try { if (!Regex.IsMatch(path, @"\.\w{1,5}$") || File.Exists(path) || Directory.Exists(path)) return null; string dir = Path.GetDirectoryName(path); if (dir == null) return null; if (!Directory.Exists(dir)) return "磁盘上没有 " + path + "，连文件夹 " + dir + " 也没有。先用 find 找，找不到就用 ask 说明";
                var there = Directory.GetFileSystemEntries(dir).Select(Path.GetFileName).ToList(); return "磁盘上没有 " + path + "。这个文件夹里" + (there.Count == 0 ? "是空的" : "有：" + string.Join("、", there.Take(12)) + (there.Count > 12 ? " 等 " + there.Count + " 个" : "")) + "。目标是要写出这个新文件：open 记事本，写好以后 save 到这个路径。目标是要看它、改它：做不了，不要新建，也不要拿别的文件代替，用 ask 说明缺了什么"; }
            catch (ArgumentException) { return null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
        }

        string blank;       // the file the answer goes into, made empty when Notepad was opened. Then saving is ctrl+s, and the long way through "save as" is not needed
        IntPtr surely;       // the window whose page was opened for the answer and was empty when the writing began, although another file has the same name
        IEnumerable<string> Twins5() { return files.Keys.Concat(made).Where(f => !string.Equals(f, blank, StringComparison.OrdinalIgnoreCase) && string.Equals(Path.GetFileName(f), Path.GetFileName(blank), StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); }
        void Sure5(Win page)
        {
            if (surely != IntPtr.Zero || blank == null || Size(blank) != 0 || !string.Equals(page.App, "notepad", StringComparison.OrdinalIgnoreCase) || Dialog(page) || page.Title.IndexOf(Path.GetFileName(blank), StringComparison.OrdinalIgnoreCase) < 0 || Twins5().Any(f => Size(f) == 0)) return;
            string has8 = SaveAs.All(page.Handle); if (has8 != null) { if (has8.Trim().Length == 0) surely = page.Handle; return; } var doc = reader.Focused(); if (doc != null && (doc.Kind == "文档" || doc.Kind == "输入框") && (doc.Value ?? "").Trim().Length == 0) surely = page.Handle;
        }
        /// <summary>Only then may the page be saved under the name it has: it was empty before anything was written, nothing else has been touched since, and the text of the other file is not in it.</summary>
        bool Surely5(Win front)
        {
            if (surely == IntPtr.Zero || front.Handle != surely || blank == null || front.Title.IndexOf(Path.GetFileName(blank), StringComparison.OrdinalIgnoreCase) < 0) return false; string now = Flat5(Page5()); if (now.Length == 0) return false;
            try { return Twins5().All(f => { string was = Flat5(Decoded(File.ReadAllBytes(f)).Replace('\n', '⏎')); return was.Length > 0 && !now.Contains(was); }); } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }
        static readonly Regex target = new Regex(@"(?:保存为|保存到|保存成|保存在|另存为|存为|存成|存到|存在|写到|写入|写进)\s*「?([A-Za-z]:\\[^，。；、：:*?""<>|\r\n「」（(]*?\.(?:txt|csv|tsv|md|log|json))(?!\w)", RegexOptions.IgnoreCase);
        static long Size(string path) { try { return new FileInfo(path).Length; } catch (IOException) { return -1; } }

        /// <summary>open 记事本, for the one text file that the goal wants written and that is not there yet: Notepad is opened with it. Not when the person has a Notepad window of their own, because it would become a tab in that one.</summary>
        string Sheet(string what)
        {
            if (Apps.Exe(what) != "notepad") return what; var l = soon != null ? new List<string> { soon } : turns != null ? new List<string>() : target.Matches(Goal).Cast<Match>().Select(m => m.Groups[1].Value.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (soon == null && turns == null && absent.Count(p => Regex.IsMatch(p, @"\.(txt|csv|tsv|md|log|json)$", RegexOptions.IgnoreCase) && !File.Exists(p)) > 1) return what;       /* several files are to be written, and nobody has said which one comes now */ if (l.Count != 1 || blank != null && Size(blank) == 0 || File.Exists(l[0]) || !Directory.Exists(Path.GetDirectoryName(l[0])) || Dry.Page == null && Windows.All().Any(w => w.Class == "Notepad" && strangers.Contains(w.Handle))) return what;
            try { using (File.Create(l[0])) { } } catch (IOException) { return what; } catch (UnauthorizedAccessException) { return what; } blank = l[0]; made.Add(blank); return "记事本 " + blank;
        }

        /// <summary>At the end: a file that was made for an answer and never got one goes away again.</summary>
        public void Leave() { try { if (blank != null && Size(blank) == 0) File.Delete(blank); } catch (IOException) { } catch (UnauthorizedAccessException) { } blank = null; }

        /// <summary>The longest beginning of this text that is a file or a folder on the disk, ending where a path can end.</summary>
        static string Named(string text)
        {
            string p = Regex.Match(text, @"^[A-Za-z]:\\[^，。；、：:*?""<>|\r\n「」]*").Value.TrimEnd();
            for (int n = p.Length; n > 3; n--) if (n == p.Length || p[n] == ' ' || "里中下内的这".IndexOf(p[n]) >= 0) { string q = p.Substring(0, n).TrimEnd(' ', '\\'); if (q.Length > 3 && (File.Exists(q) || Directory.Exists(q))) return q; } return null;
        }
    }
}
