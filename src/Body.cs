using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Yanzi
{
    sealed class Outcome
    {
        public bool Ok = true;
        public bool Break;          // what was written after this action no longer fits the screen
        public bool Made;           // held back because it looks made up
        public bool Skip;           // there was nothing to do, so it was no step
        public bool Halted;         // they wanted the computer in the middle of it
        public string Note = "";
        public int Ms;
    }

    class Miss : Exception { public bool Made; public Miss(string m) : base(m) { } }       // Made: held back because it looks made up
    /// <summary>A search that brought nothing that fits. What: the words.</summary>
    sealed class Barren : Miss { public readonly string What; public bool Late; public Barren(string what, string m) : base(m) { What = what; } }

    enum Risk { None, Ask, Never }

    /// <summary>Holds back only what cannot be taken back. The words below decide when to stop and think; whether the person wanted it is judged by the model, or by the person.</summary>
    static class Gate
    {
        static readonly Regex sends = new Regex(@"发送|群发|发布|发表|提交|支付|付款|下单|购买|转账|汇款|充值|订阅|投递|^(确认|确定)?预订$|\b(send|post|publish|submit|pay|buy|purchase|transfer|subscribe|check ?out)\b|place (your |my )?order", RegexOptions.IgnoreCase);
        static readonly Regex about = new Regex(@"支付宝|(已|未|待)(发送|发布|提交|支付|付款|下单|购买)|(发送|发布|提交|支付|付款|购买|转账|充值|订阅)(记录|历史|时间|日期|方式|说明|须知|设置|管理|状态|成功|失败|结果|中心|指南|帮助|人|到)|购买力|\b(sent|posts|blog post|post(s|ed|er)|pay(ment)? (history|methods?|settings))\b", RegexOptions.IgnoreCase);     // these only speak of it
        static readonly Regex ends = new Regex(@"永久删除|彻底删除|清空回收站|格式化|卸载|替换目标中的文件|replace the files? in the destination|不保存|放弃更改|放弃修改|恢复出厂|重置此电脑|抹掉|清除数据|permanently delete|don.?t save|discard|empty recycle bin|^format|uninstall|factory reset|^erase", RegexOptions.IgnoreCase);
        static readonly Regex kills = new Regex(@"^(?:结束(?:任务|进程树?)|强制(?:退出|结束|关闭)|end (?:task|process(?: tree)?)|force (?:quit|close|stop)|删除(?:卷|磁盘分区|分区)|delete (?:volume|partition))\b", RegexOptions.IgnoreCase);      // ends a program with all it has not saved
        static readonly Regex leaves = new Regex(@"^(关机|重启|注销|睡眠|休眠|锁定|断开连接|shut down|restart|sign out|log off|sleep|hibernate|lock)$", RegexOptions.IgnoreCase);
        static readonly string[] chats = { "WeChat", "Weixin", "WXWork", "DingTalk", "Feishu", "Lark", "QQ", "TIM", "Telegram", "Slack", "Teams", "ms-teams", "OUTLOOK", "olk" };
        static readonly string[] prompts = { "WindowsTerminal", "OpenConsole", "conhost", "cmd", "powershell", "pwsh" };
        static readonly Regex asks = new Regex(@"^\s*(systeminfo|ipconfig|hostname|whoami|ver|winver|dir|ls|cd|type|cat|echo|cls|clear|tasklist|where|tree|ping|tracert|nslookup|netstat|driverquery|exit|get-[\w-]+|gci|gc|\$env:\w+|\$psversiontable[\w.]*|wmic\s+.*\b(get|list)\b.*|date\s+/t|time\s+/t)\b", RegexOptions.IgnoreCase), sifts = new Regex(@"^\s*(findstr|find|more|sort|sort-object|select|select-object|select-string|where-object|format-\w+|measure-object|ft|fl|out-string)\b", RegexOptions.IgnoreCase);
        public static bool Prompt(Win w) { return prompts.Contains(w.App, StringComparer.OrdinalIgnoreCase) && !(Regex.IsMatch(w.App, "^(powershell|pwsh)$", RegexOptions.IgnoreCase) && Regex.IsMatch(w.Class, "^(WindowsForms|HwndWrapper)")); }       // a script can also show an ordinary window

        /// <summary>A command line can do anything. Only commands that just show something go through without being asked about.</summary>
        public static Risk Line(string text, Win front, out string why)
        {
            why = null; if (!Prompt(front)) return Risk.None;
            foreach (var line in text.Split('⏎', '\n').Where(x => x.Trim().Length > 0)) if (Regex.IsMatch(line, @"[>&;`]|\$\(") || line.Split('|').Where((p, i) => !(i == 0 ? asks : sifts).IsMatch(p)).Any()) { why = "在命令行里运行「" + line.Trim() + "」"; return Risk.Ask; }
            return Risk.None;
        }
        static readonly string[] links = { "MindCenter" };     // the program this cloud desktop is reached through

        public static bool Private(Win w) { return chats.Contains(w.App, StringComparer.OrdinalIgnoreCase) || links.Contains(w.App); }

        public static Risk Press(string name, Win on, out string why)
        {
            name = Regex.Replace(name, @"\(&?\w\)|&", "").Trim();
            if (links.Contains(on.App)) { why = "这是连接这台云电脑的程序，不能动"; return Risk.Never; }
            if (leaves.IsMatch(name)) { why = "这会断开这台电脑"; return Risk.Never; }
            if (kills.IsMatch(name) || on.App == "Taskmgr" && name == "结束") { why = "点「" + name + "」（" + on.App + "「" + on.Title + "」），那个程序会被强行关掉，没存的内容会丢"; return Risk.Ask; }
            if (name.Length <= 24 && sends.IsMatch(about.Replace(name, "")) || ends.IsMatch(name)) { why = "点「" + name + "」（" + on.App + "「" + on.Title + "」）"; return Risk.Ask; }
            why = null; return Risk.None;
        }

        public static Risk Key(string combo, Win front, out string why)
        {
            string k = combo.ToLowerInvariant().Replace(" ", ""); why = null;
            if (k == "win+l" || k == "ctrl+alt+delete" || k == "ctrl+alt+del" || k == "alt+f4" && (Windows.Shell(front) || Windows.Bar(front))) { why = "这会断开这台电脑"; return Risk.Never; }
            if (links.Contains(front.App)) { why = "前台是连接这台云电脑的程序，不能动"; return Risk.Never; }
            bool enter = k == "enter" || k == "return" || k == "ctrl+enter" || k == "alt+s";
            if (k == "ctrl+enter") { why = "在 " + front.App + "「" + front.Title + "」里按 " + combo + "，多半会把内容发出去"; return Risk.Ask; }
            if (enter && chats.Contains(front.App, StringComparer.OrdinalIgnoreCase)) { why = "在 " + front.App + "「" + front.Title + "」里按 " + combo + "，会把内容发出去"; return Risk.Ask; }
            if ((k == "delete" || k == "del") && string.Equals(front.App, "Taskmgr", StringComparison.OrdinalIgnoreCase)) { why = "在任务管理器里按 " + combo + "，会强行结束选中的程序，没存的内容会丢"; return Risk.Ask; }
            if ((k == "delete" || k == "del") && string.Equals(front.App, "regedit", StringComparison.OrdinalIgnoreCase)) { why = "删除注册表里选中的项"; return Risk.Ask; }
            if (k == "shift+delete" || k == "shift+del") { why = "永久删除选中的内容"; return Risk.Ask; }
            return Risk.None;
        }

        /// <summary>Keys that change nothing in an open document.</summary>
        public static bool Harmless(string k)
        {
            return Regex.IsMatch(k, @"^(((ctrl|shift)\+)*(up|down|left|right|home|end|pageup|pagedown|pgup|pgdn|tab)|esc|escape|f\d+|alt(\+\w+)?|ctrl\+(n|o|t|c|f|a|shift\+n|shift\+s)|alt\+f4)$", RegexOptions.IgnoreCase);
        }
    }

    /// <summary>Programs by the names people use for them.</summary>
    sealed class Apps
    {
        static readonly Dictionary<string, string> known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            {"记事本","notepad.exe"},{"notepad","notepad.exe"},{"计算器","calc.exe"},{"calculator","calc.exe"},{"calc","calc.exe"},{"画图","mspaint.exe"},{"paint","mspaint.exe"},{"文件资源管理器","explorer.exe"},{"资源管理器","explorer.exe"},{"explorer","explorer.exe"},{"file explorer","explorer.exe"},
            {"edge","msedge.exe"},{"microsoft edge","msedge.exe"},{"edge 浏览器","msedge.exe"},{"chrome","chrome.exe"},{"google chrome","chrome.exe"},{"谷歌浏览器","chrome.exe"},{"设置","ms-settings:"},{"settings","ms-settings:"},{"windows 设置","ms-settings:"},{"任务管理器","taskmgr.exe"},{"task manager","taskmgr.exe"},
            {"此电脑","shell:MyComputerFolder"},{"这台电脑","shell:MyComputerFolder"},{"我的电脑","shell:MyComputerFolder"},{"this pc","shell:MyComputerFolder"},{"回收站","shell:RecycleBinFolder"},{"recycle bin","shell:RecycleBinFolder"},{"下载","shell:Downloads"},{"downloads","shell:Downloads"},{"桌面","shell:Desktop"},{"desktop","shell:Desktop"},{"文档","shell:Personal"},{"documents","shell:Personal"},{"图片","shell:My Pictures"},{"pictures","shell:My Pictures"},
            {"控制面板","control.exe"},{"control panel","control.exe"},{"excel","excel.exe"},{"word","winword.exe"},{"powerpoint","powerpnt.exe"},
            {"设备管理器","devmgmt.msc"},{"磁盘管理","diskmgmt.msc"},{"计算机管理","compmgmt.msc"},{"事件查看器","eventvwr.msc"},{"任务计划程序","taskschd.msc"},{"服务","services.msc"},{"性能监视器","perfmon.msc"},{"资源监视器","resmon.exe"},{"系统信息","msinfo32.exe"},{"字符映射表","charmap.exe"},
            {"注册表编辑器","regedit.exe"},{"本地组策略编辑器","gpedit.msc"},{"证书管理器","certmgr.msc"},{"磁盘清理","cleanmgr.exe"},{"远程桌面连接","mstsc.exe"},{"网络连接","ncpa.cpl"},{"程序和功能","appwiz.cpl"},{"系统属性","sysdm.cpl"},{"电源选项","powercfg.cpl"},{"屏幕键盘","osk.exe"},{"放大镜","magnify.exe"} };
        readonly Dictionary<string, string> menu = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly ManualResetEvent ready = new ManualResetEvent(false);

        public Apps()
        {
            var t = new Thread(delegate()
            {
                try
                {
                    dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic items = shell.NameSpace("shell:AppsFolder").Items();
                    foreach (dynamic i in items) { string name = i.Name, path = i.Path; if (name.Length > 0) lock (menu) menu[name] = path; }
                }
                catch (Exception e) { Trace.WriteLine("start menu: " + e.Message); }   // names in `known` and full paths still work
                finally { ready.Set(); }
            });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
        }

        /// <summary>The program behind a name people use, as its process is called. null when it is not a usual one.</summary>
        static readonly Regex ending = new Regex(@"\.exe$", RegexOptions.IgnoreCase);
        public static string Exe(string name) { string f; return known.TryGetValue(ending.Replace(name.Trim(), ""), out f) && f.EndsWith(".exe", StringComparison.Ordinal) ? f.Substring(0, f.Length - 4) : null; }

        /// <summary>Whether this is the usual name of a program that comes with Windows.</summary>
        public static bool Known(string name) { string f; return known.TryGetValue(ending.Replace(name.Trim(), ""), out f) && Regex.IsMatch(f, @"\.(exe|msc|cpl)$") && f != "explorer.exe" && !f.StartsWith("ms", StringComparison.Ordinal) | f == "mspaint.exe" | f == "msinfo32.exe" | f == "mstsc.exe"; }

        /// <summary>The file behind a name such as mspaint or services.msc, where Windows itself would look for it. null when there is none.</summary>
        static string Tool(string name)
        {
            if (!Regex.IsMatch(name, @"^[\w.+-]{2,40}$")) return null; var ends = Regex.IsMatch(name, @"\.(exe|msc|cpl)$", RegexOptions.IgnoreCase) ? new[] { "" } : new[] { ".exe", ".msc" };
            foreach (var root in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine }) foreach (var e in ends)
                using (var k = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + name + e)) { string p = k == null ? null : (k.GetValue(null) as string ?? "").Trim('"'); if (!string.IsNullOrEmpty(p) && File.Exists(Environment.ExpandEnvironmentVariables(p))) return Environment.ExpandEnvironmentVariables(p); }
            foreach (var dir in (Environment.SystemDirectory + ";" + Environment.GetEnvironmentVariable("PATH")).Split(';').Where(x => x.Trim().Length > 0)) foreach (var e in ends)
                try { string p = Path.Combine(dir.Trim().Trim('"'), name + e); if (File.Exists(p)) return p; } catch (ArgumentException) { }       // PATH may hold anything
            return null;
        }

        /// <summary>What `open` is told for exactly this name, and nothing that only resembles it. Null when no program is called so.</summary>
        public string Exact(string name)
        {
            string file; name = name.Trim(); if (known.TryGetValue(name, out file) || known.TryGetValue(ending.Replace(name, ""), out file)) { if (!file.EndsWith(".exe", StringComparison.Ordinal) || !Regex.IsMatch(file, "^(?:excel|winword|powerpnt|chrome)")) return name; return Tool(Path.GetFileNameWithoutExtension(file)) != null ? name : null; }
            if (!ready.WaitOne(1200)) return null; string plain = name.Replace(" ", ""); lock (menu) { var l = menu.Keys.Where(k => string.Equals(k.Replace(" ", ""), plain, StringComparison.OrdinalIgnoreCase)).ToList(); return l.Count == 1 ? l[0] : null; }
        }

        public string Find(string name)
        {
            string file; if (known.TryGetValue(name, out file) || known.TryGetValue(Regex.Replace(name, @"\.exe$", "", RegexOptions.IgnoreCase), out file)) return file;
            file = known.Values.FirstOrDefault(v => v.Equals(name, StringComparison.OrdinalIgnoreCase) || v.Equals(name + ".exe", StringComparison.OrdinalIgnoreCase)); if (file != null) return file;
            if (Regex.IsMatch(name, @"^(https?|ms-[\w-]+|file):", RegexOptions.IgnoreCase) || Regex.IsMatch(name, @"^[a-zA-Z]:[\\/]|^\\\\|^%")) return Environment.ExpandEnvironmentVariables(name);
            if (Regex.IsMatch(name, @"^(www\.)?[\w-]+(\.[\w-]+)*\.(com|cn|org|net|io|ai|gov|edu)(/\S*)?$", RegexOptions.IgnoreCase)) return "https://" + name;
            string tool = Tool(name); if (tool != null) return tool; ready.WaitOne(4000);
            lock (menu)
            {
                string id; if (menu.TryGetValue(name, out id)) return "shell:AppsFolder\\" + id;
                var near = menu.Keys.Where(k => k.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0 && k.Length > 2).OrderBy(k => Math.Abs(k.Length - name.Length)).FirstOrDefault();
                return near == null ? null : "shell:AppsFolder\\" + menu[near];
            }
        }

        static string Browser()
        {
            using (var choice = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice"))
            {
                string id = choice == null ? null : choice.GetValue("ProgId") as string; if (id == null) return null;
                using (var run = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(id + @"\shell\open\command"))
                {
                    var m = Regex.Match(run == null ? "" : run.GetValue(null) as string ?? "", "^\"([^\"]+)\""); return m.Success ? m.Groups[1].Value : null;
                }
            }
        }

        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int SHParseDisplayName(string name, IntPtr context, out IntPtr item, uint wanted, IntPtr got);
        [System.Runtime.InteropServices.DllImport("shell32.dll")] static extern int SHOpenFolderAndSelectItems(IntPtr item, uint count, IntPtr some, uint flags);

        /// <summary>Asks the Explorer that is already running. Started as a program it takes four times as long, and for every folder a process of its own stays behind for good.</summary>
        static void Explore(string path, string name)
        {
            if (path.Length > 0 && File.Exists(path))        // show the file in its folder instead of running it
            {
                int bad = 0; var t = new Thread(() => { IntPtr i; bad = SHParseDisplayName(path, IntPtr.Zero, out i, 0, IntPtr.Zero); if (bad == 0) { bad = SHOpenFolderAndSelectItems(i, 0, IntPtr.Zero, 0); System.Runtime.InteropServices.Marshal.FreeCoTaskMem(i); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); if (bad != 0) throw new Miss("打不开「" + name + "」所在的文件夹"); return;
            }
            string at = path.Length > 0 ? path : "shell:::{52205fd8-5dfb-447d-801a-d0b52f2e83e1}";       // what Win+E opens
            foreach (string verb in path.Length > 0 ? new[] { "opennewwindow", "" } : new[] { "" }) try { using (Process.Start(new ProcessStartInfo(at) { UseShellExecute = true, Verb = verb })) { } return; } catch (Win32Exception e) { if (verb.Length == 0) throw new Miss("打不开「" + name + "」：" + e.Message); }
        }

        public void Start(string name)
        {
            if (Regex.IsMatch(name.Trim(), @"^[a-zA-Z]:\\[^""]*\.(?:html?|mhtml?)$", RegexOptions.IgnoreCase) && File.Exists(name.Trim())) name = new Uri(name.Trim()).AbsoluteUri;       // a page on the disk is a page
            string place; var inside = Regex.Match(name.Trim(), @"^(?:(?:文件)?资源管理器|(?:file |windows )?explorer)\s*[\s>]\s*[「""]?([^「」""\\/:]+?)[」""]?$", RegexOptions.IgnoreCase); if (inside.Success && known.TryGetValue(inside.Groups[1].Value.Trim(), out place) && place.StartsWith("shell:", StringComparison.Ordinal)) name = inside.Groups[1].Value.Trim();       // 文件资源管理器 此电脑
            // "open Edge https://…" or "open 记事本 C:\\…" names both the program and what to open in it.
            var both = Regex.Match(name, @"^(.+?)\s+(https?://.+|[a-zA-Z]:\\.*)$", RegexOptions.IgnoreCase); string with = "", what;
            if (both.Success && (what = Find(both.Groups[1].Value)) != null) with = (what == "msedge.exe" || what == "chrome.exe" ? "--new-window " : "") + "\"" + both.Groups[2].Value.Trim('"', '「', '」').Replace("\"", "%22") + "\"";
            else what = Find(name);
            if (what == "explorer.exe") { Explore(both.Success ? Environment.ExpandEnvironmentVariables(both.Groups[2].Value.Trim('"', '「', '」')) : "", name); return; }
            if (with.EndsWith("\\\"", StringComparison.Ordinal)) { string dir = with.Trim('"').TrimEnd('\\'); with = dir.Length == 2 ? dir + "\\" : "\"" + dir + "\""; }       // a backslash before the last quote would swallow it
            if (what == null) throw new Miss("没找到叫「" + name + "」的程序");
            // A page opens in a window of its own, away from the tabs the person already has.
            if (with.Length > 0) { }
            else if (Regex.IsMatch(what, "^(?:https?|file):", RegexOptions.IgnoreCase)) { string b = Browser(); if (b != null && Regex.IsMatch(b, @"(msedge|chrome|brave)\.exe$", RegexOptions.IgnoreCase)) { with = "--new-window \"" + what.Replace("\"", "%22") + "\""; what = b; } }
            else if (what == "msedge.exe" || what == "chrome.exe") with = "--new-window";
            try { using (Process.Start(new ProcessStartInfo(what, with) { UseShellExecute = true })) { } }
            catch (Win32Exception e) { throw new Miss("打不开「" + name + "」：" + e.Message); }
            catch (FileNotFoundException) { throw new Miss("没有这个文件：" + name); }
        }
    }

    /// <summary>Exact sums. A model copies numbers well and adds them badly.</summary>
    static class Sums
    {
        static readonly Regex day1 = new Regex(@"(?:(?:date|datetime|to_date|日期)\s*[(（]\s*[""'“”‘’「」]?\s*)?(?<!\d)(?<y>(?:19|20)\d\d)\s*[-/.年,，]\s*(?<m>\d{1,2})\s*[-/.月,，]\s*(?<d>\d{1,2})(?!\d)\s*日?\s*[""'“”‘’「」]?(?:\s*[)）])?", RegexOptions.IgnoreCase);

        /// <summary>2027-02-03 - 2026-12-23 is 42 days, and 2026-12-23 + 30 is a day again. Null when it is no sum of days.</summary>
        static string Days(string text)
        {
            var at = day1.Matches(text).Cast<Match>().ToList(); if (at.Count == 0 || at.Count > 2) return null; var day = new List<DateTime>(); foreach (var m in at) { DateTime d; if (!DateTime.TryParse(m.Groups["y"].Value + "-" + m.Groups["m"].Value + "-" + m.Groups["d"].Value, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d)) return null; day.Add(d); }
            string s = text; for (int i = at.Count - 1; i >= 0; i--) s = s.Remove(at[i].Index, at[i].Length).Insert(at[i].Index, i == 0 ? "\u0001" : "\u0002"); bool back = Regex.IsMatch(s, "DATEDIF", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\.\s*(?:days|TotalDays)\b|DATEDIFF?|\bdays?\b|\bday\b|[""'“”‘’「」\s()（）,，;；=]|相差|之间|隔了?|从|的?天数|几天|多少天|是|有|天|日", "", RegexOptions.IgnoreCase); if (s == "\u0001\u0002" && back) return (day[1] - day[0]).Days.ToString(); if (Regex.IsMatch(s, "^\u0001[-−－–—]\u0002$")) return (day[0] - day[1]).Days.ToString(); if (Regex.IsMatch(s, "^\u0001(?:到|至|~|～|and|to|和|与)?\u0002$", RegexOptions.IgnoreCase)) return Math.Abs((day[1] - day[0]).Days).ToString();
            var by = Regex.Match(s, @"^\u0001([-+−－＋])(\d{1,5})$"); return by.Success && at.Count == 1 ? day[0].AddDays("+＋".IndexOf(by.Groups[1].Value[0]) >= 0 ? int.Parse(by.Groups[2].Value) : -int.Parse(by.Groups[2].Value)).ToString("yyyy-MM-dd") : null;
        }

        static readonly Regex rounding = new Regex(@"[，,]?\s*(?:四舍五入)?\s*(?:到|保留|取|精确到)\s*(?:小数点后)?\s*(?<n>[0-6零一两二三四])\s*位(?:小数)?\s*$|[，,]?\s*(?<n>取整|四舍五入到整数|保留整数|到整数)\s*$");
        /// <summary>23.21 * 9.2 保留两位小数 is round(23.21 * 9.2, 2).</summary>
        public static string Rounded(string text) { var m = rounding.Match(text); if (!m.Success || m.Index < 1) return text; string n = m.Groups["n"].Value; int at = "零一二三四".IndexOf(n[0]); return "round(" + text.Substring(0, m.Index).Trim() + ", " + (n.Length > 1 ? "0" : n == "两" ? "2" : at >= 0 && n.Length == 1 && !char.IsDigit(n[0]) ? at.ToString() : n) + ")"; }

        public static string Work(string text, out int numbers)
        {
            string span = Days(text); if (span != null) { numbers = 2; return span; } text = Rounded(text);
            string s = Regex.Replace(text, @"(?<=\d),(?=\d{3})|[\s¥￥元=？?]", "").Replace('×', '*').Replace('x', '*').Replace('X', '*').Replace('÷', '/').Replace('−', '-').Replace('－', '-').Replace('＋', '+').Replace('（', '(').Replace('）', ')'); int at = 0; numbers = 0; decimal v;
            var whole = Regex.Match(s, @"^(?:round|四舍五入)\((.+)[,，](\d)\)$", RegexOptions.IgnoreCase); int places = whole.Success ? int.Parse(whole.Groups[2].Value) : -1; if (whole.Success) s = whole.Groups[1].Value;
            try { v = Sum(s, ref at, ref numbers); } catch (OverflowException) { throw new Miss("数字太大：" + text); } catch (DivideByZeroException) { throw new Miss("除数是 0：" + text); }
            if (at < s.Length || numbers == 0) throw new Miss("calc 后面只写算式，比如 calc 12.5+3*2；要四舍五入写 calc round(42.1648, 2)"); if (places >= 0) return Math.Round(v, places, MidpointRounding.AwayFromZero).ToString("F" + places, System.Globalization.CultureInfo.InvariantCulture); return Math.Round(v, 8).ToString("0.########", System.Globalization.CultureInfo.InvariantCulture);
        }
        static readonly Regex sum = new Regex(@"(?<![\d./\\-])\(?\d[\d.,]*(?:\s*[-+*/×÷−－＋]\s*\(?\d[\d.,]*%?\)?)+(?![\d/\\-])");

        static readonly Regex dated = new Regex(@"(?<!\d)(\d{4})\s*(?:年|[-/.])\s*(\d{1,2})\s*(?:月|[-/.])\s*(\d{1,2})\s*日?(?!\d)");
        /// <summary>The sums that stand in a text, worked out: a wrong key on a calculator shows a wrong answer that looks quite right.</summary>
        public static string Proof(string text)
        {
            var o = new List<string>(); foreach (Match m in sum.Matches(text))
            {
                if (!Regex.IsMatch(m.Value, "[+*×÷＋]") || Regex.IsMatch(m.Value, @"^\d{4}[-/]\d{1,2}[-/]\d{1,2}$")) continue; int n; try { string v = Work(m.Value, out n); if (n > 1) o.Add(m.Value.Trim() + " = " + v); } catch (Miss) { }
            }
            string plain = Regex.Replace(text, @"[A-Za-z]:\\\S+|https?://\S+", " "); if (Regex.IsMatch(plain, "相差|差多少|差几|相隔|间隔|隔了|多少天|几天|天数|days", RegexOptions.IgnoreCase))       // between two days that the goal names itself
            {
                var days = dated.Matches(plain).Cast<Match>().Select(m => { DateTime d; return DateTime.TryParse(m.Groups[1].Value + "-" + m.Groups[2].Value + "-" + m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d) ? d : DateTime.MinValue; }).ToList();
                if (days.Count == 2 && days.All(d => d > DateTime.MinValue) && days[0] != days[1]) { int gap = Math.Abs((days[1] - days[0]).Days); o.Add(days[0].ToString("yyyy-MM-dd") + " 到 " + days[1].ToString("yyyy-MM-dd") + " 相差 " + gap + " 天（两头都算进去才是 " + (gap + 1) + " 天）"); }
            }
            return string.Join("；", o.Distinct());
        }
        static decimal Sum(string s, ref int i, ref int n) { decimal v = Product(s, ref i, ref n); while (i < s.Length && (s[i] == '+' || s[i] == '-')) { char c = s[i++]; decimal w = Product(s, ref i, ref n); v = c == '+' ? v + w : v - w; } return v; }
        static decimal Product(string s, ref int i, ref int n) { decimal v = One(s, ref i, ref n); while (i < s.Length && (s[i] == '*' || s[i] == '/')) { char c = s[i++]; decimal w = One(s, ref i, ref n); v = c == '*' ? v * w : v / w; } return v; }
        static decimal One(string s, ref int i, ref int n)
        {
            if (i < s.Length && s[i] == '-') { i++; return -One(s, ref i, ref n); } if (i < s.Length && s[i] == '+') { i++; return One(s, ref i, ref n); }
            if (i < s.Length && s[i] == '(') { i++; decimal v = Sum(s, ref i, ref n); if (i >= s.Length || s[i++] != ')') throw new Miss("算式少了右括号"); return v; }
            int from = i; while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++; decimal x; if (!decimal.TryParse(s.Substring(from, i - from), System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out x)) throw new Miss("calc 后面只写算式，比如 calc 12.5+3*2"); n++; if (i < s.Length && s[i] == '%') { i++; x /= 100; } return x;
        }
    }

    /// <summary>Carries out one action and says what came of it.</summary>
    sealed partial class Body
    {
        static readonly Regex cell = new Regex(@"^[「""]?([^「」""]+?)(?:[」""]?\s*[.．]|[」""]\s*的|\s的\s)\s*[「""]?([^.．「」""\\/]{1,20})[」""]?$");
        static readonly Regex numbered = new Regex(@"^e(\d+)$", RegexOptions.IgnoreCase), spot = new Regex(@"^[\(\[]?\s*(\d{1,4})(?:\.\d+)?\s*[,，\s]\s*(\d{1,4})(?:\.\d+)?\s*[\)\]]?$");
        readonly Eye eye; readonly Reader reader; readonly Apps apps; public Apps Programs { get { return apps; } }
        public Frame Seen;              // what the model was looking at when it wrote the lines being carried out
        public Scene Scene = new Scene();
        public void Welcome(IntPtr window) { strangers.Remove(window); }      // the window the person was in when they asked
        public readonly List<string> Notes = new List<string>();
        public Func<string, bool> Allow = delegate { return false; };
        public Func<bool> Handed;       // somebody else goes on with this: then nobody waits any longer for a window that does not come
        public Action<Rectangle, string> Show = delegate { };
        long picked = -100000;
        public Frame Fresh; public IntPtr FreshIn;          // how the window that was opened last looked at first
        public string Goal { get { return sheets.Goal; } set { sheets.Goal = value; Since = DateTime.Now; absent = Unmade(value); Disk.Fresh4(value); } } DateTime Since = DateTime.Now; Item aimed;        // what the last target turned out to be
        public Func<string, Point?> Spot = delegate { return null; };           // finds something in the picture itself, in screen pixels, for programs that do not say what is in them
        readonly IntPtr first = Native.GetForegroundWindow();                   // where the person was when this began
        readonly HashSet<IntPtr> strangers;                                     // windows that were open before this run
        readonly HashSet<string> kept5 = new HashSet<string>(); System.Threading.Tasks.Task<List<string>> bringing;       // documents a program brought back by itself when it opened, and the look at them that is still going on
        HashSet<string> relics { get { var b = System.Threading.Interlocked.Exchange(ref bringing, null); if (b != null) try { foreach (var n in b.Result) kept5.Add(n); } catch (AggregateException e) { Trace.WriteLine("relics: " + e.InnerException.Message); } return kept5; } }
        static readonly HashSet<string> forgetful = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "mspaint", "msinfo32", "charmap", "Taskmgr", "mmc", "control", "regedit", "SystemSettings", "CalculatorApp", "calc", "ApplicationFrameHost", "cleanmgr", "resmon", "perfmon", "dxdiag", "winver", "osk", "Magnify", "SnippingTool", "mstsc", "rundll32", "eventvwr" };       // programs that never bring a document back
        static readonly HashSet<string> browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "msedge", "chrome", "brave", "firefox" };

        public Body(Eye e, Reader r, Apps a) { eye = e; reader = r; apps = a; strangers = new HashSet<IntPtr>(Windows.All().Where(w => !Windows.Shell(w) && !Windows.Bar(w)).Select(w => w.Handle)); r.Mine = w => { try { Ours(w); return true; } catch (Miss) { return false; } }; r.Moved = () => e.MovedAt; }

        static readonly Regex front9 = new Regex("当前|现在打开的|正在|前台|屏幕上|截图|截个图|截(?:一)?张图|这一?(?:个|篇|张|条|页|段|份|封|款|件)?(?:窗口|网页|页面|网站|文章|视频|二维码|码|图|表|邮件|帖子|商品|评论|问卷)");
        /// <summary>The person's own windows stay out of bounds unless the goal speaks of them.</summary>
        void Ours(Win w)
        {
            if (Dry.Page != null) return; IntPtr h = w.Handle; while (Native.GetWindow(h, 4) != IntPtr.Zero) h = Native.GetWindow(h, 4);
            if (!strangers.Contains(h)) return; var root = Windows.Describe(h); if (Spoken(root) || h == first && (front9.IsMatch(Goal ?? "") || Pilot.Before10(Goal ?? ""))) { strangers.Remove(h); return; }
            throw new Miss("「" + Yanzi.Scene.Cut(root.Title.Length > 0 ? root.Title : root.App, 40) + "」是用户原来就开着的窗口，任务没有提到它，不能动" + (ours9 != IntPtr.Zero && ours9 != h && Windows.Shown(ours9) ? "。你自己开的「" + Yanzi.Scene.Cut(Windows.Describe(ours9).Title, 40) + "」在它后面，写 switch 它的名字" : ""));
        }

        bool Spoken(Win w) { string goal = Key(Goal ?? ""); return Key(w.App).Length > 1 && goal.Contains(Key(w.App)) || Key(w.Title).Length > 1 && goal.Contains(Key(w.Title)); }

        /// <summary>Programs like Settings only ever have one window. When the goal needs one that was already running, the window that came forward is ours to use from here on.</summary>
        void Adopt(IntPtr was, string what)
        {
            IntPtr h = Native.GetForegroundWindow(); var w = Windows.Describe(h); string exe = Apps.Exe(what); bool same = h == was && !(exe != null && string.Equals(w.App, exe, StringComparison.OrdinalIgnoreCase)) && !(apps.Find(what) ?? "").StartsWith("ms-settings", StringComparison.OrdinalIgnoreCase); if (same || Gate.Private(w)) return;
            while (Native.GetWindow(h, 4) != IntPtr.Zero) h = Native.GetWindow(h, 4); strangers.Remove(h);
        }

        /// <summary>Whether a title names this document. A new page goes by its first line, and that may well begin with the name of a file.</summary>
        static bool Shows(string title, string name) { return Regex.IsMatch(title, @"(?:^[*●•\s]*|\s[-–—]\s|[\\/])" + Regex.Escape(name) + @"(?:[*●•\s]*$|[*●•\s]*\s[-–—]\s|\s?[(\[（])", RegexOptions.IgnoreCase); }

        void Unchanged(Win w)
        {
            if (Newly(w)) return; string old = relics.FirstOrDefault(r => Shows(w.Title, r)); if (old != null) throw new Miss("「" + old + "」是程序自己带回来的旧文件，不能改；要写新内容，先按 ctrl+n 新建");
        }

        /// <summary>The page in front is the empty file that was made for this answer a moment ago. No old one goes by that name.</summary>
        bool Newly(Win w) { return blank != null && w.App.Equals("notepad", StringComparison.OrdinalIgnoreCase) && Shows(w.Title, Path.GetFileName(blank)) && Size(blank) == 0 && !Twins5().Any(); }
        static List<string> Brought(IEnumerable<string> names, string mine) { return names.Where(n => Regex.IsMatch(n, @"\.\w{1,5}$") && !Regex.IsMatch(n, @"\.(exe|com|bat|cmd|msc)$", RegexOptions.IgnoreCase) && !string.Equals(n, mine, StringComparison.OrdinalIgnoreCase)).Distinct().ToList(); }

        static string Document(string tab) { tab = tab.Trim().TrimEnd('。', '.'); int cut = tab.LastIndexOf(". ", StringComparison.Ordinal); return (cut > 0 ? tab.Substring(0, cut) : tab).Trim(); }

        void Remember(string opened, Outcome o)
        {
            var front = Windows.Describe(Native.GetForegroundWindow()); if (browsers.Contains(front.App) || Windows.Shell(front) || front.App == "explorer" || forgetful.Contains(front.App)) return; string mine = "";
            try { mine = Path.GetFileName(opened); } catch (ArgumentException) { mine = opened; }
            string asked1 = Regex.Match(opened, @"[A-Za-z]:\\[^*?""<>|]*$").Value.Trim(); if (asked1.Length > 3 && relics.Contains(mine) && Shows(front.Title, mine) && !front.Title.StartsWith("*", StringComparison.Ordinal) && (!string.Equals(asked1, blank, StringComparison.OrdinalIgnoreCase) || Page5().Trim().Length == 0)) relics.Remove(mine);       // it had come back by itself, and now it was asked for. A page that should be empty and is not stays an old one
            if (Newly(front) && Dry.Page == null) { var before5 = relics; bringing = System.Threading.Tasks.Task.Run(() => Brought(reader.Read(1200).Items.Where(i => i.Kind == "标签页").Select(i => Document(i.Name)).ToList(), mine)); return; }       // nothing has to wait for this
            var kept = Brought(reader.Read(1200).Items.Where(i => i.Kind == "标签页").Select(i => Document(i.Name)).Concat(new[] { front.Title.Split(new[] { " - " }, StringSplitOptions.None)[0].TrimStart('*') }), mine); foreach (var n in kept) relics.Add(n);
            if (!kept.Any(n => Shows(front.Title, n))) return;       // what we opened is in front; the old ones only sit in other tabs
            if (string.Equals(front.App, "notepad", StringComparison.OrdinalIgnoreCase) && Apps.Exe(opened) == "notepad")      // whoever opens Notepad wants an empty page
            {
                if (Anew(front)) { Add(o, "开了一页新的空白文档"); return; }
            }
            o.Break = true; Add(o, "这个窗口带回了以前的文件「" + kept.First(n => Shows(front.Title, n)) + "」，不能改它，先按 ctrl+n 新建");
        }

        /// <summary>A page of its own in Notepad, for new words that must not go into an old file.</summary>
        bool Anew(Win front)
        {
            Hand.PlainLetters(); Hand.Press("ctrl+n"); for (long t = Clock.Ms; Clock.Ms - t < 1500; Nap.Till(30)) { var now = Windows.Describe(Native.GetForegroundWindow()); if (now.Title != front.Title && !relics.Any(r => Shows(now.Title, r))) { eye.Settle(eye.Latest, 150, 80, 600); return true; } } return false;
        }

        IntPtr used, ours9, vain9; string vainAs9, barred9;       // ours9: the last window of this task that was in front. vain9: where something was waited for and did not come
        static IntPtr Root9(IntPtr h) { for (IntPtr up; (up = Native.GetWindow(h, 4)) != IntPtr.Zero; h = up) { } return h; }

        /// <summary>When a notice has taken the keyboard, the window that was in use gets it back. The notice stays where it is.</summary>
        public void Back()
        {
            if (Person.Held) Person.Lets();       // they are writing on our card: no window comes up now
            var w = Windows.Describe(Native.GetForegroundWindow()); if (Web(w)) Decline();
            for (long t = Clock.Ms; (w.Handle == IntPtr.Zero || w.App == "yanzi" || !Native.IsWindowVisible(w.Handle)) && Clock.Ms - t < 150; w = Windows.Describe(Native.GetForegroundWindow())) Nap.Till(15);       // between two windows nothing is in front for a moment. When it stays that way, the uppermost window of this task gets the keyboard
            IntPtr root9 = Root9(w.Handle); if (root9 != w.Handle && root9 != ours9 && strangers.Contains(root9) && ours9 != IntPtr.Zero && Windows.Shown(ours9) && !Spoken(Windows.Describe(root9))) { Windows.Raise(ours9); return; }       /* a question of a window that has nothing to do with this */ if (!strangers.Contains(root9) && !w.Popup && !Windows.Bar(w) && !Windows.Shell(w) && w.App != "yanzi" && w.Handle != IntPtr.Zero) ours9 = root9;
            if (!Windows.Notice(w) && w.Handle != IntPtr.Zero && w.App != "yanzi" && Native.IsWindowVisible(w.Handle)) { if (w.Handle != IntPtr.Zero && !Windows.Bar(w) && !Windows.Shell(w)) used = w.Handle; return; }
            IntPtr to = used != IntPtr.Zero && Windows.Shown(used) ? used : Windows.All().Where(x => !x.Popup && x.Title.Length > 0 && x.App != "yanzi" && x.App != "ShellExperienceHost" && !Windows.Bar(x) && !Windows.Shell(x) && (!strangers.Contains(x.Handle) || Spoken(x))).Select(x => x.Handle).FirstOrDefault(); if (to != IntPtr.Zero) Windows.Raise(to);
        }

        static readonly Regex level4 = new Regex(@"(?<=(?:^|⏎)[^⏎{}]{1,40}[：:=＝][ ]?)\{([^{}]{1,60})\}(?=\s*(?:$|⏎))"), few4 = new Regex(@"(?<![第前后每共])(?:[一两二三四五六]|(?<!\d)[1-6])\s*行(?!\s*(?:写|放|存|记)?\s*(?:一|1)\s*[个条份张位句首部篇段项人次])");
        /// <summary>DNS：{服务器} with two servers in it: where the goal counts the lines, both stand in that one line.</summary>
        string Level4(string text)
        {
            if (!few4.IsMatch(Goal)) return text; return level4.Replace(text, m => { string v; try { v = sheets.Fill(m.Value); } catch (Miss) { return m.Value; } var l = v.Split('⏎').Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); return l.Count < 2 || l.Count > 6 || l.Any(x => x.Length > 60) ? m.Value : string.Join("、", l); });
        }

        const string silent9 = " note calc data compose glean look ask done read get wait ";       // steps after which the window in front looks as it did before
        public Outcome Do(Act a)
        {
            a = Plainer(Meaning(a)); a.Target = Disk.Theirs9(a.Target); a.To = Disk.Theirs9(a.To); if (a.Verb == "save") a.Text = Disk.Theirs9(a.Text); Stage8(a); a.Text = sheets.Real6(a.Text); a.Target = sheets.Real6(a.Target); a.To = sheets.Real6(a.To); Byrow5(a); string mine = turns != null && !shown && a.Verb != "each" && a.Verb != "next" ? Common(a) : null; Back(); long t = Clock.Ms; var before = eye.Before(); var was = Windows.Describe(Native.GetForegroundWindow()); Outcome o; string own = a.Text, hope = a.Expect == null ? "" : Key(a.Expect);
            // A window that said so before proves nothing about this action.
            var stale = new HashSet<IntPtr>(hope.Length == 0 ? new IntPtr[0] : Windows.All().Where(w => Key(w.Title).Contains(hope)).Select(w => w.Handle).ToArray());
            twin9 = null; if (stored9 > 0 && a.Verb != "click" && a.Verb != "key" && a.Verb != "wait" && a.Verb != "look") stored9 = 0; try { if (!Free && (a.Verb == "type" || a.Verb == "fill")) { string past9 = sheets.Passed9(own); if (past9 != null) throw new Miss(past9); } Rigid(a); if (a.Verb == "type" || a.Verb == "fill" || a.Verb == "save") { a.Text = Today9(Suffix9(a.Text)); a.Target = Suffix9(a.Target); } if (a.Verb == "type" || a.Verb == "fill" || a.Verb == "note" || a.Verb == "save" || a.Verb == "rename" || a.Verb == "move" || a.Verb == "copy" || a.Verb == "shortcut" || a.Verb == "zip" || a.Verb == "unzip" || a.Verb == "mkdir") { if (a.Verb == "rename") a.Text = Disk.Hide(a.Text); if (unread != null && sheets.Got.Count == 0 && Regex.IsMatch(a.Text, @"\{\s*(结果|result)\s*\}", RegexOptions.IgnoreCase)) Answer(); if (a.Verb == "move" || a.Verb == "copy" || a.Verb == "shortcut" || a.Verb == "zip" || a.Verb == "unzip" || a.Verb == "mkdir") { a.Text = sheets.Files(a.Text); a.Target = sheets.Files(a.Target); } if (a.Verb == "type" && !Free) a.Text = Level4(a.Text); string raw = a.Text; a.Text = sheets.Whole(sheets.Fill(a.Verb == "type" ? sheets.Rowed1(Numbered(sheets.Nth4(a.Text)), Tabular1()) : a.Verb == "rename" ? Spread8(Numbered(a.Text)) : Numbered(a.Text))); if (a.Verb == "rename") a.Text = Dashed8(a.Text); if (a.Verb == "type" && !Free) a.Text = Aired8(raw, a.Text); if (a.Verb == "type" && !Free && whole1.IsMatch(raw.Trim().Trim('⏎')) && Tabular1() && (Fresh1() || Topped5(Page5(), blank))) { string how1; a.Text = Laid1(raw, a.Text, blank, out how1); if (how1 != null) formed = how1; } own = a.Text == raw ? raw : sheets.Whole(raw) != raw ? "" : Regex.Replace(raw, @"\{[^{}]*\}", " "); string picks = a.Verb == "type" && !Free ? Picked1(raw) : null; if (picks != null) { a.Text = picks; own = ""; } if (a.Verb == "type" && !Free && a.Text.IndexOf('⏎') >= 0 && Tabular1()) { a.Text = Holes9(Places6(sheets.Unsigned5(a.Text, Heading1(blank)), Heading1(blank)), Heading1(blank)); if (keyed != "ctrl+a") a.Text = Once5(Page5(), a.Text); } if (a.Verb == "type" && raw.Contains("}%")) a.Text = a.Text.Replace("%%", "%"); foreach (var v in sheets.Said) if (a.Text.Contains(v) && !raw.Contains(v)) own += "⏎" + v; a.Target = sheets.Fill(Numbered(a.Target)); if (a.Verb == "move" || a.Verb == "copy" || a.Verb == "shortcut" || a.Verb == "zip" || a.Verb == "unzip" || a.Verb == "mkdir") a.To = Dashed8(sheets.Fill(a.To)); if (a.Verb != "type" && a.Verb != "fill" && a.Verb != "note") Unmeant8(a.Verb == "rename" ? a.Text : a.Verb == "save" ? a.Target : a.To); if (a.Verb == "type" && !Free && !Seeking(a)) a.Text = Formed(raw, a.Text); if (a.Verb == "type" && a.Text.Length > 0) { a.Text = Apart1(Below(a.Text), keyed); if (Tabular1()) a.Text = sheets.Quoted(a.Text); } } leads = (a.Verb == "type" || a.Verb == "fill") && !Free && Seeking(a); if (!leads && !Free && a.Verb == "type") { ByHand(own); if (!Repeating && a.Text.IndexOf('⏎') > 0) { Ruled(a.Text, "写"); Across(a.Text, Key(Regex.Replace(own, @"[⏎,，\t]", "")).Length > 0, "写"); } } if (!leads && (a.Verb == "type" || a.Verb == "fill" || a.Verb == "calc")) Vet(a.Verb == "calc" ? a.Text : own, a.Verb == "calc"); o = Carry(a, before); if (early8 > 0) o = Kept8(a, o); if (a.Verb == "get" && o.Ok) Likely1(a, o, before); }
            catch (Miss m) { o = new Outcome { Ok = false, Break = true, Note = m.Message, Made = m.Made }; }
            if (o.Ok && a.Verb == "read") Reseen4(); if (o.Ok && a.Verb == "fill") Held9(a, o); if (twin9 != null && o.Ok) { string call9 = "这里叫「" + twin9 + "」"; Add(o, call9); if (a.Verb == "get") Notes.Add("「" + a.Target + "」：" + call9); } Count1(a, o); if (o.Ok && !leads && (a.Verb == "type" || a.Verb == "fill")) { Proven(a.Text, own); Vouch(own); } if (o.Ok && formed != null) Add(o, formed); formed = null;
            if (o.Ok && a.Verb != "note" && a.Verb != "calc" && a.Verb != "data" && a.Verb != "compose" && a.Verb != "glean")
            {
                if (a.Expect != null) { if (Appears(a.Expect, 5000, 1300, stale)) Add(o, "看到了「" + a.Expect + "」"); else { o.Break = true; Add(o, "没有出现「" + a.Expect + "」" + (a.Verb == "click" && spot.IsMatch(a.Target) ? "，坐标估不准就写「它上面的字」，会放大画面去找" : "")); } }
                var now = Beneath(Windows.Describe(Native.GetForegroundWindow()));
                if ((now.Handle != was.Handle || now.Title != was.Title) && Web(now)) came = Clock.Ms; if (now.Handle != was.Handle || now.Title != was.Title) Add(o, "现在前台是" + now.App + "「" + Yanzi.Scene.Cut(now.Title, 50) + "」");
            }
            if (mine != null && turns != null && o.Ok && !o.Skip && a.Verb != "look" && a.Verb != "ask" && a.Verb != "done" && !o.Note.Contains("画面没有变化")) lesson.Add(mine); if (o.Ok && !o.Break && silent9.IndexOf(" " + a.Verb + " ", StringComparison.Ordinal) < 0) reader.Ahead(true); o.Ms = (int)(Clock.Ms - t);
            return o;
        }

        /// <summary>{e37} after `get e37`: the value goes by the name that number has in the list the model was looking at.</summary>
        string Numbered(string text) { return Regex.Replace(text, @"\{\s*(e\d{1,4})\s*((?:[.．][^{}]{1,20})?)\}", m => { var i = Scene.Items.FirstOrDefault(x => "e" + x.Id == m.Groups[1].Value); return i == null || i.Name.Length == 0 ? m.Value : "{" + Yanzi.Scene.Cut(i.Name, 60) + m.Groups[2].Value + "}"; }); }

        /// <summary>Many lines of a table, written out again by the model: one that is wrong or left out is noticed by nobody. The program can do it exactly, so this is refused once.</summary>
        void ByHand(string own)
        {
            var lines = own.Split('⏎', '\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); if (lines.Count < 4) return; int n = sheets.Copied(lines); if (n < 4 || n * 10 < lines.Count * 6 || !warned.Add("by hand " + Key(own))) return;
            throw new Miss("这里有 " + n + " 行是照着读过的内容自己抄的，抄错、抄漏一行谁也看不出来，先没有写。让程序来写：几份合成一张 data merge，挑行 data rows where 条件，排序 data rows sort 列 desc，再 type {表格}；整篇照搬就 read 全文 为 {甲}，再 type {甲}。只是在后面加一行就 type {甲}⏎要加的那一行。实在只能手写，原样再写一遍");
        }

        /// <summary>What the program can count about the document in front, when these steps have written it.</summary>
        public string Facts()
        {
            var w = Windows.Describe(Native.GetForegroundWindow()); if (Web(w) || w.Class == "CabinetWClass" || !(Regex.IsMatch(w.Title, @"^\*|无标题|未命名|untitled", RegexOptions.IgnoreCase) || made.Any(f => w.Title.IndexOf(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase) >= 0))) return ""; return sheets.Facts(reader.Whole(200000), Goal);
        }

        string formed;

        /// <summary>How the goal wants an answer written, taken from its own example ("像 v1.2.3") or from "只写数字". null when it says nothing, or more than one thing.</summary>
        static readonly Regex filed9x = new Regex(@"(?:文件夹?(?:的?名字?|名称)?|命名|改名)\s*(?:为|成)?\s*$"), ending9x = new Regex(@"\.(?:txt|csv|md|docx?|xlsx?|pdf|png|jpe?g|gif|bmp|zip|json|xml|html?|srt|lrc|ini|log|mp3|mp4|wav)$", RegexOptions.IgnoreCase);       // what a file is to be called says nothing about the words in it
        static List<string> Samples(string goal)
        {
            return Regex.Matches(goal, @"(?:像|形如|例如|比如|写成|改成|格式[是为]?)\s*[「“""]?([A-Za-z]{0,6}[-_.]?\d(?:[\w.\-/:]*\w)?)[」”""]?\s*(?=这样|这种|的|[)）」，,。；;]|$)").Cast<Match>().Where(m => !filed9x.IsMatch(goal.Substring(0, m.Index)) && !ending9x.IsMatch(m.Groups[1].Value)).Select(m => m.Groups[1].Value).Where(x => x.Length > 1).Distinct().ToList();
        }

        /// <summary>只写「左」或「右」: the only answers the goal allows. null when it names none.</summary>
        static List<string> Allowed(string goal)
        {
            var m = Regex.Match(goal, @"只(?:能|要|用)?(?:写|填|答|回答|写成)?\s*[「“""]([^「」“”""]{1,12})[」”""]\s*(?:(?:或者?|还是|、|/|，或者?)\s*[「“""]([^「」“”""]{1,12})[」”""]\s*)+"); if (!m.Success) return null; var o = new List<string> { m.Groups[1].Value }; foreach (Capture c in m.Groups[2].Captures) o.Add(c.Value); return o.Any(x => o.Any(y => y != x && y.Contains(x))) ? null : o;
        }

        static Regex Shape(string goal, out string sample)
        {
            var all = Samples(goal); sample = all.Count == 1 ? "像 " + all[0] + " 这样" : "只写数字"; if (all.Count > 1) return null;
            if (all.Count == 0) return Regex.IsMatch(goal, "只(写|要|填|留)(这个|那个)?(数字|数)(?![\u4e00-\u9fff]*(和|与|、))") ? new Regex(@"(?<![\w.,])-?\d[\d,]*(?:\.\d+)?(?![\w]|[.,]\d)") : null;
            var b = new System.Text.StringBuilder(@"(?<![\w.])"); foreach (Match p in Regex.Matches(all[0], @"\d+|[A-Za-z]+|[^\dA-Za-z]")) b.Append(char.IsDigit(p.Value[0]) ? @"\d+" : !char.IsLetter(p.Value[0]) ? Regex.Escape(p.Value) : p.Length == 1 ? "[" + char.ToLowerInvariant(p.Value[0]) + char.ToUpperInvariant(p.Value[0]) + "]" : "[A-Za-z]+"); return new Regex(b.Append(@"(?!\w|\.\d)").ToString());
        }

        /// <summary>The value of a field often says more than the goal wants, such as "v26.15.1 LTS". A value that is put in as a whole is cut to the form the goal shows; words the model has written itself are only questioned, once.</summary>
        static readonly Regex dated = new Regex(@"\d{4}\s*年\s*\d{1,2}\s*月\s*\d{1,2}\s*[日号]|(?<!\d)\d{4}[-/.]\d{1,2}[-/.]\d{1,2}(?!\d)");
        string Formed(string raw, string text) { string note = null; string t = Formed(raw, text, ref note, false); if (note != null) formed = note; return t; }
        string Formed(string raw, string text, ref string note, bool quiet)
        {
            if (!quiet) Alike8(raw, text);
            var shown = Samples(Goal); if (shown.Count == 1 && text.Length < 4000)       // a date in another form: the program writes it the way the goal shows
            {
                string was = null; text = string.Join("⏎", text.Split('⏎').Select(l => { string n = l.Trim().Length > 40 ? null : Recast.Day(l, shown[0]); if (n == null && l.Trim().Length <= 40 && Regex.IsMatch(raw.Trim(), @"^\{[^{}]+\}$")) { var only1 = dated.Matches(Bald(l)); if (only1.Count == 1) n = Recast.Day(only1[0].Value, shown[0]); } if (n != null && was == null) was = l.Trim() + " 写成了 " + n; return n ?? l; })); if (was != null) { note = "目标要像 " + shown[0] + " 这样写，所以 " + was; return text; }
            }
            var few = Allowed(Goal); if (few != null && text.Trim().Length <= 40 && !few.Contains(Bald(text.Trim())) && !Regex.IsMatch(text, @"[\r\n⏎不未没无非关禁停]")) { var one = few.Where(x => text.Contains(x)).ToList(); if (one.Count == 1) { note = "目标只要" + string.Join("或", few.Select(x => "「" + x + "」")) + "，所以写成了「" + one[0] + "」"; return one[0]; } }
            string sample, bare = text.Trim(); if (bare.Length == 0 || bare.Length > 80 || Regex.IsMatch(bare, @"[\r\n⏎]")) return text; var shape = Shape(Goal, out sample); if (shape == null) return text;
            var hits = shape.Matches(Bald(bare)).Cast<Match>().Select(m => m.Value).Distinct().ToList(); if (hits.Count == 0 && !quiet && shown.Count == 1 && Short8(Bald(bare), shown[0]) && warned.Add("part " + Key(bare))) throw new Miss("目标要" + sample + "，「" + bare + "」少了一段，先没有写。再看准一眼：是不是取错了一项；真的就是这样，原样再写一遍");
            if (hits.Count != 1 || hits[0] == Bald(bare) || sample == "只写数字" && bare.IndexOf(',') > 0 && !Regex.IsMatch(bare, @"^[\d,.]+$") && Tabular1() || bare.IndexOf(',') > 0 && Regex.IsMatch(Goal, @"\.csv\b|第一行是\s*[^\s,，]{1,20}[,，]", RegexOptions.IgnoreCase) && Sheets.Count1(bare) > 1) return text;       /* 英镑只写数字 speaks of one column, not of the whole row */
            var said1 = Regex.Match(bare, @"^([^：:]{1,30})[：:]\s*(\S.*)$"); if (said1.Success && said1.Groups[2].Value.Trim().Trim('"') == hits[0] && Regex.IsMatch(Goal, @"[：:]\s*(?:值|数值|内容|结果|答案)|每行|共\s*[一二两三四五六七八九十\d]+\s*行|[二两三四五六七八九十]行|分行|一行一|一项一行|逐行|逐项|各占?一行|各写?一行|每一?项|列(?:成|个|一[张份个])[^，。]{0,6}(?:表|清单)")) return text;       /* 项目：值 on every line is what the goal wants */
            if (Regex.IsMatch(raw.Trim(), @"^\{[^{}]+\}$")) { note = "目标要" + sample + "，所以只写了「" + hits[0] + "」"; return hits[0]; }
            if (quiet || !warned.Add("form " + Key(bare))) return text; throw new Miss("目标要" + sample + "，「" + bare + "」里多了别的字，先没有写。如果这就是那一项，只写 " + hits[0] + "；本来就要这么写，原样再写一遍");
        }

        /// <summary>{版本.号} where the page shows the same version in two places: two lines that are the same, although the goal wants one. Asked once.</summary>
        void Alike8(string raw, string text)
        {
            var only = Regex.Match(raw.Trim().Trim('⏎'), @"^\{\s*([^{}.．]+?)\s*(?:[.．][^{}]+)?\}$"); int many; if (!only.Success || !sheets.Alike8.TryGetValue(only.Groups[1].Value, out many)) return;
            var l = Regex.Split(text, @"\r?\n|⏎").Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); if (l.Count < 2 || l.Distinct().Count() > 1 || !warned.Add("alike " + only.Groups[1].Value)) return;
            throw new Miss("抄出来的 " + many + " 条一模一样，都是「" + Yanzi.Scene.Cut(l[0], 60) + "」，先没有写。如果原文只是把同一个东西写了 " + many + " 遍，目标只要一个，就只写一行；真的要 " + many + " 行，原样再写一遍");
        }

        /// <summary>3.16 where the goal shows 3.1.2: the same kind of number with a part missing.</summary>
        internal static bool Short8(string bare, string sample) { var parts = Regex.Match(sample, @"^\d+(?:([.\-:])\d+)(?:\1\d+)+$"); return parts.Success && Regex.IsMatch(bare, @"^\d+(?:" + Regex.Escape(parts.Groups[1].Value) + @"\d+)*$") && bare.Split(parts.Groups[1].Value[0]).Length < sample.Split(parts.Groups[1].Value[0]).Length; }

        static void Add(Outcome o, string more) { o.Note = o.Note.Length == 0 ? more : o.Note + "；" + more; }

        string tapped;     // what the step before has clicked
        string keyed;      // what the step before has pressed or typed
        public bool Straight;      // the page of Settings that the goal is about was opened without a detour, and nothing has been done since
        static readonly Regex side = new Regex(@"^(?:主页|系统|蓝牙和其他设备|网络和\s?Internet|个性化|应用|帐户|账户|时间和语言|游戏|辅助功能|隐私和安全性?|Windows\s?更新|Home|System|Bluetooth & devices|Network & internet|Personali[sz]ation|Apps|Accounts|Time & language|Gaming|Accessibility|Privacy & security|Windows Update)$", RegexOptions.IgnoreCase);
        static readonly Regex adds = new Regex(@"(?:加|添|补|追加|写)(?:[^。，；,;「」]{0,10}?|[^。，；,;「」]{0,14}[A-Za-z]:\\[^。，；,;「」]{1,160}?)(?:一|1|新)?行(?!数)|另起一行|换一?行|新的?一行");

        /// <summary>A file that was there before and that these steps have not made themselves.</summary>
        public bool Covers(string path) { path = Environment.ExpandEnvironmentVariables(path.Trim()); return Regex.IsMatch(path, @"^[a-zA-Z]:\\") && path.IndexOfAny(Path.GetInvalidPathChars()) < 0 && File.Exists(path) && !made.Contains(path) && !Ours8(path) && !Itself8(path, Windows.Describe(Native.GetForegroundWindow())); }

        /// <summary>Whether this very file stands open in front, so that saving it needs no other window and no question.</summary>
        bool Itself8(string path, Win front) { return !Dialog(front) && File.Exists(path) && front.Title.IndexOf(Path.GetFileName(path), StringComparison.OrdinalIgnoreCase) >= 0 && files.Keys.Concat(made).Where(f => string.Equals(Path.GetFileName(f), Path.GetFileName(path), StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).DefaultIfEmpty("").All(f => string.Equals(f, path, StringComparison.OrdinalIgnoreCase)); }       // two files in two folders can have the same name
        /// <summary>The same, for a plan that is about to write this file anew.</summary>
        public bool Front8(string path) { path = Environment.ExpandEnvironmentVariables((path ?? "").Trim(' ', '「', '」', '"')); var front = Windows.Describe(Native.GetForegroundWindow()); return path.IndexOfAny(Path.GetInvalidPathChars()) < 0 && string.Equals(front.App, "notepad", StringComparison.OrdinalIgnoreCase) && Itself8(path, front); }
        /// <summary>What the last step is about to do to a file that was there before. The check that is made meanwhile has to know it.</summary>
        public string Altering8(string path) { path = Environment.ExpandEnvironmentVariables((path ?? "").Trim()); return path.Length == 0 || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !File.Exists(path) || made.Contains(path) ? null : path; }

        bool tried6;       // the plain way of working out a sum is being tried, and the other one comes after it
        Outcome Carry(Act a, Frame before)
        {
            Kept9(a); if (!Free && a.Verb == "calc") { string past9 = sheets.Passed9(a.Text); if (past9 != null) throw new Miss(past9); }
            if ((a.Verb == "type" || a.Verb == "fill" || a.Verb == "open") && Regex.IsMatch(a.Verb == "open" ? a.Target ?? "" : a.Text ?? "", @"^\W*javascript\s*:", RegexOptions.IgnoreCase)) Shut8(a.Verb == "open" ? new Win { App = "msedge", Title = "", Class = "" } : Windows.Describe(Native.GetForegroundWindow()));
            if (Dry.Page != null) { var sham = Sham6(a); if (sham != null) { if (a.Verb != "wait") keyed = a.Verb == "key" ? a.Text.Trim().ToLowerInvariant() : a.Verb == "type" ? a.Text.Trim() : null; return sham; } } var o = new Outcome(); string keyed1 = keyed; if (a.Verb != "type" && a.Verb != "save" && a.Verb != "wait" && a.Verb != "data" && a.Verb != "calc" && a.Verb != "compose" && a.Verb != "note" && a.Verb != "look" && !(a.Verb == "key" && a.Text.Trim().ToLowerInvariant() == "enter")) surely = IntPtr.Zero; if (a.Verb != "wait") keyed = a.Verb == "key" ? a.Text.Trim().ToLowerInvariant() : a.Verb == "type" ? a.Text.Trim() : null;
            if (Straight && a.Verb != "wait")       // the goal's own page is open, and the model still thinks that it has to go there
            {
                Straight = false; if (a.Verb == "click" && a.Hold == null) { var n1 = numbered.Match(a.Target); var i1 = n1.Success && Scene != null ? Scene.Items.FirstOrDefault(x => "e" + x.Id == a.Target.Trim().ToLowerInvariant()) : null; string side1 = i1 != null ? i1.Name : a.Target; if (side.IsMatch(Bald(side1.Trim(' ', '「', '」', '"')))) { o.Skip = true; Add(o, "已经直接打开了要找的那一页，没有点它，先在这一页上找"); return o; } }
            }
            if (a.Verb == "type" && keyed1 != null && !Regex.IsMatch(a.Text, @"^\s*(?:⏎|\n)") && adds.IsMatch(Goal) && (Regex.IsMatch(keyed1, @"(?:^|\s)(?:ctrl\+)?end$") || Regex.IsMatch(keyed1, @"^\{[^{}]+\}$")))       // one more line: it begins on a line of its own
            {
                var w1 = Windows.Describe(Native.GetForegroundWindow()); string all1 = string.Equals(w1.App, "notepad", StringComparison.OrdinalIgnoreCase) && !Dialog(w1) ? SaveAs.All(w1.Handle) : null;
                if (!string.IsNullOrEmpty(all1) && !Regex.IsMatch(all1, @"[\r\n]$") && (Regex.IsMatch(keyed1, "end$") || Regex.IsMatch(all1, @"[\r\n]"))) { a = new Act { Verb = "type", Target = a.Target, Text = "⏎" + a.Text, Raw = a.Raw }; Add(o, "最后一行后面没有换行，先换了一行"); }
            }
            string tap1 = tapped; if (a.Verb != "wait") tapped = a.Verb == "click" ? a.Target : null;
            if (a.Verb == "type" && tap1 != null && day.IsMatch(a.Text) && Regex.IsMatch(tap1, "日期|date", RegexOptions.IgnoreCase) && !Web(Windows.Describe(Native.GetForegroundWindow())) && reader.Read(900).Items.Any(i => i.Kind == "按钮" && Regex.IsMatch(i.Name, "日期|date", RegexOptions.IgnoreCase) && Key(i.Name).Contains(Key(tap1.Trim(' ', '「', '」', '"'))))) return Carry(new Act { Verb = "fill", Target = tap1, Text = a.Text.Trim(), Raw = a.Raw }, before);       // a button that opens a calendar takes no letters
            switch (a.Verb)
            {
                case "open": if (a.Target.IndexOf("ms-settings:", StringComparison.OrdinalIgnoreCase) >= 0) { string to2 = Rightly(a.Target); if (to2 != a.Target) { a = new Act { Verb = "open", Target = to2, Text = a.Text, Raw = a.Raw, Expect = a.Expect }; Add(o, "这一页的地址是 " + to2.Substring(to2.IndexOf("ms-settings:", StringComparison.OrdinalIgnoreCase))); } }
                    {
                        if (a.Target.IndexOf('{') >= 0)       // open {网址}: the one address in what was read
                        {
                            string real = sheets.Fill(a.Target).Replace('⏎', ' ').Trim(); var urls = address1.Matches(real).Cast<Match>().Select(u => u.Value.TrimEnd('.', ',', ';', ':')).Distinct().ToList(); if (urls.Count > 1) throw new Miss("里面有 " + urls.Count + " 个网址，写明打开哪一个：" + string.Join("、", urls.Take(8)));
                            a = new Act { Verb = "open", Target = urls.Count == 1 ? "Edge " + urls[0] : real, Text = a.Text, Raw = a.Raw, Expect = a.Expect };
                        }
                        var pages = Page(a.Target); if (pages != null) { string start = pages[0]; Open(start, before); Remember(start, o); foreach (var part in pages.Skip(1)) { var step = Carry(new Act { Verb = "click", Target = part, Raw = "click " + part }, eye.Now()); if (!step.Ok || step.Break) { o.Break = true; Add(o, step.Note); return o; } } return o; }
                        var whole = Regex.Match(a.Target, @"[a-zA-Z]:\\.*$"); string gone = whole.Success ? Gone(whole.Value.Trim().Trim('"', '」', ' ')) : null, new8 = gone == null ? null : Fresh8(Goal, a.Target); if (gone != null && new8 == null) throw new Miss(gone); string way; if (new8 == null) way = Sheet(Same(a.Target)); else { string soon8 = soon; soon = new8; try { way = Sheet("记事本"); } finally { soon = soon8; } whole = Match.Empty; Add(o, "还没有这个文件，开了新的一页。写好以后 save " + new8); } if (whole.Success) Watch(whole.Value.Trim('"', '」', ' ')); var site = Regex.Match(way, @"https?://[^\s""]+", RegexOptions.IgnoreCase); var reach = !site.Success ? null : Look.Mute(site.Value) ? System.Threading.Tasks.Task.FromResult(false) : Look.Reach(site.Value, 4400); Open(way, before); string shut9 = site.Success ? barred9 ?? Barred9() : null; if (shut9 != null)
                        {
                            string stuck9 = ours9 != IntPtr.Zero ? Windows.Describe(ours9).App : Windows.Describe(Native.GetForegroundWindow()).App, other9 = stuck9.Equals("msedge", StringComparison.OrdinalIgnoreCase) ? "chrome" : "Edge"; IntPtr r9; if (ours9 != IntPtr.Zero && !strangers.Contains(ours9)) Native.SendMessageTimeout(ours9, 0x10, IntPtr.Zero, IntPtr.Zero, 2, 500, out r9); if (apps.Find(other9) == null) throw new Miss("「" + shut9 + "」这个提示挡住了 " + stuck9 + "，要他自己点掉，不能替他点。只是看内容就写 read 网址，不用浏览器；非用浏览器不可就 ask 他");
                            Open(other9 + " " + site.Value, eye.Now()); Add(o, stuck9 + " 被它自己的提示「" + shut9 + "」挡住了，是用 " + other9 + " 打开的"); if (barred9 != null || Barred9() != null) throw new Miss("两个浏览器都被提示挡住了。写 read 网址，不用浏览器");
                        }
                        if (reach != null && !reach.Result) { string no = Dead9(new Uri(site.Value).Host); if (no != null) throw new Miss(no); } if (site.Success) { early8 = 0; bound8 = new Uri(site.Value).Host; bool there; try { there = Loaded(9000); } finally { bound8 = null; } string no = Refusal9(); for (int k = 0; k < (Swift11 ? 1 : 2) && no != null; k++) { Nap.Fixed(k == 0 ? 1200 : 2800); Hand.Press("f5"); Nap.Fixed(500); there = Loaded(4000); string still = Refusal9(); if (still == null) Add(o, "第一次网站报错「" + no + "」，刷新以后好了"); no = still; } if (no != null) throw new Miss("网站没有让看这一页，它说「" + no + "」。隔几秒刷新过还是这样，不要再开这个网址。换一个来源；只有这里有的话，you 请他自己在这个浏览器里点开，他点开了你再接着看"); if (!there) Add(o, "网页还没加载完"); } Remember(way, o); var path = Regex.Match(a.Target, @"[a-zA-Z]:\\.*$"); string file = path.Success ? path.Value.Trim('"', '」') : ""; Fresh = null; FreshIn = IntPtr.Zero;
                        if (pictures.IsMatch(file) && File.Exists(file)) { string p = Picture(file); if (p != null) Add(o, p); eye.Rest(130, 1200); } Fresh = eye.Before(); FreshIn = Native.GetForegroundWindow(); return o;
                    }
                case "switch": Switch(a.Target); eye.Settle(before, 250, 120, 1200); return o;
                case "click": case "double": case "triple": case "right": case "hover":
                    if (a.Verb == "click" && Done9(a.Target, o)) return o;
                    {
                        if (a.Verb == "click" && Regex.IsMatch(a.Target, @"^「?[^「」<>]{1,40}(\s*[>›＞]\s*[^「」<>]{1,40})+」?$") && reader.Treed()) return Carry(new Act { Verb = "tree", Target = a.Target.Trim('「', '」', ' '), Raw = a.Raw }, before);
                        if (a.Verb == "click" && (Turn(a.Target, o) || Aside(a.Target, o))) return o;
                        if (a.Verb == "right") Above(a.Target, before); string what; Point p = Place(a.Target, out what); if (a.Verb != "hover") Guard(what, p); string in8 = a.Verb == "double" && aimed != null && aimed.Kind != "画面" && Windows.Describe(Native.GetForegroundWindow()).Class == "CabinetWClass" ? Here() : null, item8 = in8 == null ? null : Bald(aimed.Name); string from = a.Verb == "hover" ? null : Address(); bool blind = a.Verb == "click" && (aimed == null || aimed.Kind == "画面"); var had = blind ? reader.Focused() : null;
                        if (a.Verb == "hover") Hand.Hover(p); else Hand.Click(p, a.Verb == "right", a.Verb == "double" ? 2 : a.Verb == "triple" ? 3 : 1, a.Hold); if (a.Verb == "click" && blind && Paints(Windows.Describe(Native.GetForegroundWindow()))) inked = p;
                        var c = eye.Settle(before, 380, 130, 1800, aimed == null || a.Verb == "hover" ? new Rectangle(p.X - 24, p.Y - 24, 48, 48) : aimed.Box); if (in8 != null) Arrive8(in8, item8);
                        if (a.Verb == "right") { bool up = false; for (long s = Clock.Ms; !up && Clock.Ms - s < 1600; Nap.Till(50)) up = reader.Read(900).Items.Any(i => i.Kind == "菜单项" && i.Window != IntPtr.Zero && Windows.Describe(i.Window).Popup); if (up) { eye.Rest(48, 600); return o; } c = eye.Settle(before, 0, 0, 0); }
                        if (a.Verb != "hover" && (aimed == null || aimed.Kind != "输入框" && aimed.Kind != "复选框" && aimed.Kind != "单选" && aimed.Kind != "下拉框")) Follow(o, from);
                        if (c.Cells == 0 && a.Verb == "click" && early8 > 0 && Clock.Ms - early8 < 6000) { early8 = 0; if (Loaded(5000)) return Carry(a, eye.Now()); }       // pressed before the page was ready to hear it
                        if (c.Cells == 0 && a.Verb != "hover") Add(o, "画面没有变化");
                        if (blind) { var has = reader.Focused(); if (has != null && has.Kind != "文档" && has.Name.Length > 0 && (had == null || has.Name != had.Name)) Add(o, "点到了" + has.Kind + "「" + Yanzi.Scene.Cut(has.Name, 60) + "」"); }       // aimed by eye: say what was really hit
                        if (a.Verb == "click" && what.Length > 0) { var tick = reader.Read(900).Items.FirstOrDefault(i => (i.Kind == "复选框" || i.Kind == "单选") && i.Name == what && Math.Abs(i.Center.Y - p.Y) < 40); if (tick != null) Add(o, "「" + what + "」现在是" + (tick.On ? "已选" : "未选")); } return o;
                    }
                case "select":
                    {
                        Ours(Windows.Describe(Native.GetForegroundWindow())); string got = reader.Mark(a.Target, a.To); if (got != null) { eye.Settle(before, 160, 70, 600); Add(o, "选中了「" + Yanzi.Scene.Cut(got, 60) + "」"); return o; }
                        if (a.To.Length > 0) throw new Miss("没有找到能选中的「" + a.Target + "」到「" + a.To + "」"); string what; Point p = Place(a.Target.TrimEnd('⏎'), out what, true); Guard("", p); Hand.Click(p, false, 3, null); eye.Settle(before, 300, 110, 900); Add(o, "用三击选的，看一眼对不对"); return o;
                    }
                case "save": if (!Free && !Repeating && Regex.IsMatch(a.Target, @"\.(txt|csv|tsv|md)\W*$", RegexOptions.IgnoreCase)) { var page1 = reader.Focused(); if (page1 != null && (page1.Kind == "文档" || page1.Kind == "输入框") && page1.Value != null && page1.Value.Length < 40000 && page1.Value.Trim().IndexOfAny(new[] { '\r', '\n' }) > 0) { Ruled(page1.Value, "存"); Across(page1.Value, true, "存"); } } Save(a.Target, o); Uncut(a.Target); return o;
                case "rename":
                    {
                        if (Shift(a, o)) return o;
                        if (pasted.Length == 1 && Regex.Replace(Key(a.Target.Trim(' ', '「', '」')), @"-(副本|copy)(\(\d+\))?(?=\.|$)", "") == Key(pasted[0]) && Key(a.Target.Trim(' ', '「', '」')) != Key(pasted[0])) { a = new Act { Verb = a.Verb, Target = pasted[0], Text = a.Text, Raw = a.Raw }; Add(o, "粘贴过来的叫「" + pasted[0] + "」"); }
                        string what; Point p = Place(a.Target, out what); Guard("", p); Hand.Click(p, false, 1, null); eye.Settle(before, 260, 110, 900); Hand.PlainLetters(); Hand.Press("f2"); var box = Edits(1500); if (box == null) throw new Miss("「" + a.Target + "」没有进入改名状态");
                        Hand.Press("ctrl+a"); Nap.Fixed(30); Hand.Type(a.Text); Nap.Fixed(60); box = reader.Focused(); if (box != null && box.Value.Length > 0 && box.Value != a.Text) { Hand.Press("ctrl+a"); Hand.Type(a.Text); Nap.Fixed(60); }
                        Hand.Press("enter"); eye.Settle(eye.Latest, 300, 140, 1500); if (Named(a.Text, 1500) == null) { o.Break = true; Add(o, "没有看到新名字「" + a.Text + "」"); } else Add(o, "看到了「" + a.Text + "」"); return o;
                    }
                case "drag":
                    {
                        string x, y; Point p, q; dragging = true; try { p = Place(a.Target, out x); q = Place(a.To, out y); } finally { dragging = false; } Guard(x, p); var drawn = Scene.Items.Where(i => i.Kind == "区域").ToList(); string where = drawn.Count == 0 ? "" : "。能画的区域" + string.Join("；", drawn.Select(i => "从 " + i.Box.X * 1000 / eye.ScreenW + "," + i.Box.Y * 1000 / eye.ScreenH + " 到 " + i.Box.Right * 1000 / eye.ScreenW + "," + i.Box.Bottom * 1000 / eye.ScreenH));
                        if (spot.IsMatch(a.Target) && drawn.Count > 0 && !drawn.Any(i => i.Box.Contains(p))) { var on = Scene.Items.FirstOrDefault(i => !i.Words && i.Box.Contains(p)); throw new Miss("起点" + (on != null ? "落在" + on.Kind + "「" + on.Name + "」上，" : "") + "不在画布里" + where); }
                        var room = drawn.FirstOrDefault(i => i.Center == p && i.Center == q); if (room != null)     // the whole of it, corner to corner
                        { var r = Rectangle.Inflate(room.Box, -room.Box.Width / 25, -room.Box.Height / 25); if (a.Hold == "shift") { int cut = Math.Min(r.Width, r.Height); r = new Rectangle(r.X + (r.Width - cut) / 2, r.Y + (r.Height - cut) / 2, cut, cut); } p = r.Location; q = new Point(r.Right, r.Bottom); }
                        else if (Math.Abs(p.X - q.X) < 6 && Math.Abs(p.Y - q.Y) < 6) { Hand.Click(p, false, 1, null); eye.Settle(before, 380, 130, 1800); Add(o, "起点和终点是同一处，就点了一下"); return o; }
                        if (a.Hold == "shift") { int side = Math.Min(Math.Abs(q.X - p.X), Math.Abs(q.Y - p.Y)); q = new Point(p.X + Math.Sign(q.X - p.X) * side, p.Y + Math.Sign(q.Y - p.Y) * side); }        // not every program looks at the shift key
                        Hand.Drag(p, q, a.Hold); if (Paints(Windows.Describe(Native.GetForegroundWindow())) && drawn.Any(i => i.Box.Contains(p))) inked = p; eye.Settle(before, 400, 160, 1800); if (eye.Changed(before, eye.Latest, Rectangle.FromLTRB(Math.Min(p.X, q.X) - 4, Math.Min(p.Y, q.Y) - 4, Math.Max(p.X, q.X) + 4, Math.Max(p.Y, q.Y) + 4)) < 12) Add(o, "拖过的地方没有变化" + where); return o;
                    }
                case "move": case "copy": case "shortcut": Shift(a, o); return o; case "mkdir": Folders8(a, o); return o;
                case "zip": case "unzip": Packed(a, o); return o;
                case "tree":
                    {
                        Ours(Windows.Describe(Native.GetForegroundWindow())); var path = Regex.Split(a.Target, @"\s*(?:>|›|＞|→|->)\s*").Select(x => Grammar.Bare(x)).Where(x => x.Length > 0).ToArray(); string call = null; var last1 = path.Length == 0 ? Match.Empty : Regex.Match(path[path.Length - 1], @"^(?:(.*?)\s*(?:存?为|记为|\bas\b)?\s*)\{\s*([^{}]{1,24}?)\s*\}$", RegexOptions.IgnoreCase); if (last1.Success) { call = last1.Groups[2].Value; path = path.Take(path.Length - 1).Concat(last1.Groups[1].Value.Trim().Length > 0 ? new[] { last1.Groups[1].Value.Trim() } : new string[0]).ToArray(); }       // 网络适配器 > {名单}: the name for what hangs below it
                        if (path.Length == 0) throw new Miss("tree 后面写一层层的名字，比如 tree Windows 日志 > 系统"); Rectangle at; string inside = null;       // inside: the last name is no branch of the tree, it stands in the list beside it
                        for (long s = Clock.Ms; ; Nap.For(200)) try { try { at = reader.Branch(path, Key); } catch (Miss) { if (path.Length < 2 || inside != null) throw; inside = path.Last(); path = path.Take(path.Length - 1).ToArray(); at = reader.Branch(path, Key); } break; } catch (System.Runtime.InteropServices.COMException) { if (Clock.Ms - s > 8000) throw new Miss("这棵树没有回应，再试一次"); }       // the program is still busy loading
                        if (at.Width < 2 || at.Height < 2) throw new Miss("「" + path.Last() + "」不在看得到的地方"); int lag = Windows.Parts(Native.GetForegroundWindow()).Count > 1 ? 1500 : 0; Hand.Click(new Point(at.X + Math.Min(at.Width / 2, 60), at.Y + at.Height / 2), false, 1, null); eye.Settle(before, 400, 180, 3000); reader.Rest(lag); if (inside == null)
                        {
                            Add(o, "选中了「" + path.Last() + "」"); var twigs = reader.Twigs(); if (twigs.Count > 0) { sheets.Keep(string.Join("⏎", twigs)); sheets.Alias(path.Last()); if (call != null) sheets.Alias(call); Notes.Add("「" + path.Last() + "」下面有 " + twigs.Count + " 项：" + string.Join("；", twigs.Take(200))); Add(o, "它下面有 " + twigs.Count + " 项：" + string.Join("；", twigs.Take(12)) + (twigs.Count > 12 ? "；……" : "") + "。要把它们一行一个写出来就 type {" + (call ?? "结果") + "}"); } else if (call != null) Add(o, "它下面没有别的了"); return o;
                        }
                        Item one = null; for (long s = Clock.Ms; one == null && Clock.Ms - s < 3000; Nap.Till(80)) one = reader.Read(900).Items.FirstOrDefault(i => (i.Kind == "列表项" || i.Kind == "数据项") && !i.Disabled && Key(i.Name) == Key(inside)); if (one == null) throw new Miss("「" + path.Last() + "」下面没有「" + inside + "」，旁边的列表里也没有");
                        Hand.Click(Aim(one), false, 1, null); eye.Settle(eye.Latest, 300, 130, 1500); Add(o, "「" + inside + "」不在树里，在「" + path.Last() + "」的列表里，选中了它"); return o;
                    }
                case "find":
                    {
                        string what = a.Target.Trim(), root = null; var named = naming.Match(what); if (named.Success) { var got4 = Carry(new Act { Verb = "find", Target = named.Groups[1].Value.Trim(), Raw = a.Raw }, before); sheets.Alias(named.Groups[2].Value.Trim()); return got4; } var m = Regex.Match(what, @"^(.+?)\s*(?:在|从|\bin\b|\bunder\b|\bfrom\b|->|@)\s*[「""“]?([A-Za-z]:\\[^「」""“”]*?)[」""”]?\s*(?:里面?|之?中|下面?|内)?(?:查?找|搜索)?$", RegexOptions.IgnoreCase); if (m.Success) { what = m.Groups[1].Value; root = m.Groups[2].Value.Trim().TrimEnd('，', ',', '；', ';'); }
                        else { m = Regex.Match(what, @"^(?:在|从)?\s*[「""“]?([A-Za-z]:\\[^「」""“”]+?)[」""”]?\s*(?:里面?|之?中|下面?|内)\s*的?\s*(?:查?找|搜索)?\s*(.+)$"); if (m.Success) { root = m.Groups[1].Value; what = m.Groups[2].Value; } else if (Regex.IsMatch(what, @"^[A-Za-z]:\\") && Directory.Exists(Path.GetDirectoryName(what) ?? "")) { root = Path.GetDirectoryName(what); what = Path.GetFileName(what); } else root = Here(); }
                        if (root == null) throw new Miss("在哪个文件夹里找没有写：find 名字 在 C:\\目录"); if (!Directory.Exists(root)) throw new Miss("没有这个文件夹：" + root); what = what.Trim(' ', '「', '」', '"', '“', '”'); string told = Sought(root, what); if (told == null) throw new Miss("「" + root + "」里一层层都找过了，没有名字是或者包含「" + what + "」的文件和文件夹"); Notes.Add(told); Add(o, told); return o;
                    }
                case "each": return Each(a, o);
                case "next": return Others(a, Do, () => false);
                case "read": eye.Rest(130, 700); Notes.RemoveAll(n => n.Length == 0); Study(a.Text, o); return o;
                case "get":
                    {
                        var lines6 = Regex.Match(a.Target, @"^(?:这里|全文|总共|一共)?(?:有)?(?:的)?(?:总?行数|条数|总数|个数|[几多]少?[行条个])(?:\s*(?:存?为|记为|\bas\b)\s*\{\s*(?<n>[^{}]{1,24}?)\s*\})?$", RegexOptions.IgnoreCase); if (lines6.Success && string.Equals(Windows.Describe(Native.GetForegroundWindow()).App, "notepad", StringComparison.OrdinalIgnoreCase))
                        {
                            string page6 = reader.Whole(1500000) ?? ""; int n6 = page6.Replace("\r\n", "\n").Split('\n', '\r').Count(l => l.Trim().Length > 0); bool head6 = n6 > 1 && Tabular1() && Heading1(blank) != null; if (head6) n6--; sheets.Take("行数", n6.ToString(), null, null); if (lines6.Groups["n"].Success) sheets.Alias(lines6.Groups["n"].Value); Notes.Add("这一页有 " + n6 + " 行" + (head6 ? "，标题没有算" : "")); Add(o, "有 " + n6 + " 行" + (head6 ? "，标题没有算" : "")); return o;
                        }
                        var title4 = Regex.Match(a.Target.Trim(), @"^[「“""]?(?:(?:这个|当前|本)?(?:网页|页面|标签页?)的?)?标题[」”""]?(?:\s*(?:存?为|记为|\bas\b)\s*\{\s*(?<n>[^{}]{1,24}?)\s*\})?$"); if (title4.Success && Regex.IsMatch(Goal, "(?:网页|页面|标签页?)的?标题"))       // the title of a page is what its window says, not the largest words in the picture
                        {
                            var page4 = Windows.Describe(Native.GetForegroundWindow()); string own4 = !Web(page4) ? "" : Regex.Replace(Regex.Replace(page4.Title, @"\s+-\s+(?:Microsoft\W*Edge|Google Chrome|Mozilla Firefox)\s*$", "", RegexOptions.IgnoreCase), @"\s+-\s+(?:用户配置|个人|Profile|Personal|工作|Work)\s*\d*\s*$", "", RegexOptions.IgnoreCase); own4 = Regex.Replace(own4, @"\s*和另外 \d+ 个页面$|\s+and \d+ more pages?$", "", RegexOptions.IgnoreCase).Trim();
                            if (own4.Length > 0) { sheets.Take("标题", own4, null, null); if (title4.Groups["n"].Success) sheets.Alias(title4.Groups["n"].Value); Notes.Add("网页自己的标题是「" + own4 + "」"); Add(o, "是「" + own4 + "」（网页自己的标题）"); return o; }
                        }
                        if (Regex.IsMatch(a.Target, @"^\s*\{[^{}]+\}\s*(?:\[\s*-?\d+\s*\]|\.\s*(?:first|last)\b)")) return Carry(new Act { Verb = "calc", Text = a.Target.Trim(), Raw = a.Raw }, before);       // get {排序}[0].结束
                        var many1 = Regex.Match(a.Target, @"^(?<w>[^{}]{3,90}?)\s*(?:(?:从|来自|\bfrom\b|\bin\b)\s*(?<of>\{\s*[^{}]{1,24}\s*\})\s*(?:里面?|中|内)?\s*)?(?:存?为|记为|\bas\b)\s*(?<to>\{[^{}]{1,30}\}(?:\s*[，,、和]\s*\{[^{}]{1,30}\})+)$", RegexOptions.IgnoreCase);
                        if (many1.Success)       // get Status, Created from {网页} 为 {状态}, {日期}
                        {
                            var w1 = Regex.Split(many1.Groups["w"].Value, @"\s*[，,、]\s*|\s+(?:和|and)\s+").Where(x => x.Trim().Length > 0).ToList(); var to1 = Regex.Matches(many1.Groups["to"].Value, @"\{[^{}]+\}").Cast<Match>().Select(q => q.Value).ToList();
                            if (w1.Count == to1.Count) { var told1 = new List<string>(); for (int i = 0; i < w1.Count; i++) told1.Add(to1[i] + " " + Carry(new Act { Verb = "get", Target = w1[i] + (many1.Groups["of"].Success ? " 从 " + many1.Groups["of"].Value : "") + " 为 " + to1[i], Raw = a.Raw }, before).Note); Add(o, string.Join("；", told1)); return o; }
                        }
                        if (Both9(a, o)) return o;
                        var kept = Regex.Match(a.Target, @"^(.+?)\s*(?:从|来自|\bfrom\b|\bin\b)\s*(\{\s*[^{}]{1,24}\s*\})\s*(?:里面?|中|内)?(?:\s*(?:存?为|记为|\bas\b)\s*(\{[^{}]{1,30}\}))?$", RegexOptions.IgnoreCase); if (kept.Success) return Carry(Grammar.Parse("data 从 " + kept.Groups[2].Value + " 中提取 " + kept.Groups[1].Value.Trim() + (kept.Groups[3].Success ? " 为 " + kept.Groups[3].Value : "")), before);       // out of a text that was read before, not from the screen
                        var ref1 = Regex.Match(a.Target, @"^\{\s*([^{}]{1,50}?)\s*\}(?:\s*的?\s*(?:值|内容|文字))?$"); if (ref1.Success) { string v = sheets.Fill("{" + ref1.Groups[1].Value + "}"), of1 = ref1.Groups[1].Value.Replace(".", " "); sheets.Take(of1, v, null, null); Notes.Add("「" + of1 + "」是 " + Yanzi.Scene.Cut(v, 400)); Add(o, "是「" + Yanzi.Scene.Cut(v, 200) + "」"); return o; }       // get {结果.Final Release}
                        var one1 = Regex.Match(a.Target, @"^\{\s*([^{}.．]{1,24}?)\s*\}\s*(?:的|[.．])?\s*([^\s{}]{1,20})$"); if (one1.Success && sheets.Held(one1.Groups[1].Value) != null) { string v = sheets.Fill("{" + one1.Groups[1].Value + "." + one1.Groups[2].Value + "}"), col1 = one1.Groups[2].Value; sheets.Take(col1, v, null, null); Notes.Add("「" + col1 + "」是 " + v); Add(o, "是「" + Yanzi.Scene.Cut(v, 200) + "」"); return o; }       // one column of a row that was picked before
                        var into = calling.Match(a.Target); if (into.Success) { var got2 = Carry(new Act { Verb = "get", Target = Grammar.Bare(into.Groups[1].Value), Raw = a.Raw }, before); sheets.Alias(into.Groups[2].Value.Trim()); return got2; }
                        var calc2 = Windows.Describe(Native.GetForegroundWindow()); if ((calc2.Title == "计算器" || calc2.Title == "Calculator") && Regex.IsMatch(a.Target, "天|相差|相隔|间隔|差值|日期差|days|difference", RegexOptions.IgnoreCase))       // 79 天, and above it 间隔天数 2 月, 2 周, 4 天
                        {
                            var words2 = reader.Read(900).Items.Where(i => i.Words).Select(i => Bald(i.Name).Trim()).ToList(); string days2 = !words2.Any(x => Regex.IsMatch(x, "^(?:差值|Difference)$", RegexOptions.IgnoreCase)) ? null : words2.Select(x => Regex.Match(x, @"^(?:间隔天数\s*|Difference\s*)?(\d[\d,]*\s*(?:天|days?))$", RegexOptions.IgnoreCase)).Where(q => q.Success).Select(q => q.Groups[1].Value).LastOrDefault() ?? (words2.Any(x => Regex.IsMatch(x, "相同日期|Same dates", RegexOptions.IgnoreCase)) ? "0 天" : null);
                            if (days2 != null) { string of2 = a.Target.Trim(' ', '「', '」', '"'); sheets.Take(of2, days2, null, null); Notes.RemoveAll(n => n.StartsWith("「" + of2 + "」是 ", StringComparison.Ordinal)); Notes.Add("「" + of2 + "」是 " + days2); Add(o, "是「" + days2 + "」"); return o; }
                        }
                        var entire = Regex.Match(a.Target, @"^(.{4,}?)\s*的?\s+(?:的\s*)?(?:title|标题|全名|全称|完整的?(?:名称|标题|书名|名字)|text|文字)$", RegexOptions.IgnoreCase); if (entire.Success && reader.Read(900).Items.Any(i => i.Name.Length > 0 && Key(i.Name).StartsWith(Key(Grammar.Bare(entire.Groups[1].Value)), StringComparison.Ordinal))) return Carry(new Act { Verb = "get", Target = Grammar.Bare(entire.Groups[1].Value), Raw = a.Raw }, before);
                        var disk = drive.Match(a.Target); if (disk.Success && Dry.Page == null && Windows.Describe(Native.GetForegroundWindow()).Class == "CabinetWClass" && Regex.IsMatch(a.Target, @"可用|剩|空闲|\bfree\b", RegexOptions.IgnoreCase))       // Windows itself knows it, in the same words as the Explorer. No other window has to come up for that
                        {
                            string left8 = Machine.Left8(disk.Groups[1].Value[0]); if (left8 != null) { string of8 = Yanzi.Scene.Cut(a.Target.Trim(' ', '「', '」', '"'), 60); sheets.Take(of8, left8, null, null); Notes.RemoveAll(n => n.StartsWith("「" + of8 + "」是 ", StringComparison.Ordinal)); Notes.Add("「" + of8 + "」是 " + left8); Add(o, "是「" + left8 + "」（问的是 Windows 自己）"); return o; }
                        }
                        if (disk.Success && Regex.IsMatch(a.Target, "可用|剩|空闲|空间|容量|大小|free", RegexOptions.IgnoreCase) && Windows.Describe(Native.GetForegroundWindow()).Class == "CabinetWClass" && Key(Windows.Describe(Native.GetForegroundWindow()).Title).IndexOf("此电脑", StringComparison.Ordinal) < 0 && !reader.Read(900).Items.Any(i => i.Kind == "列表项" && Bald(i.Name).EndsWith("(" + disk.Groups[1].Value.ToUpperInvariant() + ":)", StringComparison.Ordinal))) Open("此电脑", before);       // the room on a drive is shown there and nowhere else
                        var several = Several(a.Target); if (several != null && !reader.Read(900).Items.Any(i => Key(i.Name) == Key(a.Target)))
                        {
                            var told = new List<string>(); var none = new List<string>(); var each8 = new List<KeyValuePair<string, string>>();
                            try { foreach (var n in several) try { told.Add("「" + n + "」" + Carry(new Act { Verb = "get", Target = n, Raw = "get " + n }, before).Note); if (sheets.Got.ContainsKey("")) each8.Add(new KeyValuePair<string, string>(n, sheets.Got[""])); } catch (Miss) { none.Add(n); hurry = true; } } finally { hurry = false; }
                            if (told.Count == 0) throw new Miss("屏幕上没有找到「" + string.Join("」、「", none) + "」，取不到"); sheets.Several(string.Join(" / ", told), each8); Add(o, string.Join("；", told)); if (none.Count > 0) { o.Break = true; Add(o, "没有找到「" + string.Join("」、「", none) + "」，要到别的窗口去取"); } return o;
                        }
                        if (Web(Windows.Describe(Native.GetForegroundWindow())) && !numbered.IsMatch(a.Target))
                        {
                            string title1 = Key(a.Target.Trim(' ', '「', '」', '"')); if (title1.Length >= 4) { string h = reader.Headline(); if (h != null && Key(h) == title1) { string head1 = Yanzi.Scene.Cut(a.Target.Trim(' ', '「', '」', '"'), 60); sheets.Take(head1, h, null, null); Notes.Add("网页的大标题是 " + h); Add(o, "是「" + h + "」（网页的大标题）"); return o; } }       // the heading itself, not what stands below it
                            var whose = possessive.Match(a.Target.Trim()); string of = (whose.Success ? whose.Groups[1].Value : a.Target).Trim(' ', '「', '」', '"'), what1 = whose.Success ? whose.Groups[2].Value.Trim() : null; var under = Block(of); if (under != null && (what1 != null || under.Count > 1))
                            {
                                Func<string, string> bare = x => Key(Regex.Replace(x, @"\s*[(（].*?[)）]\s*$", "")); var fit = what1 == null ? null : under.Where(l => Key(l[0]) == Key(what1)).Concat(under.Where(l => bare(l[0]) == bare(what1))).Concat(under.Where(l => Key(l[0]).Contains(Key(what1)))).Concat(under.Where(l => Tongue.Same(l[0], what1))).FirstOrDefault(); string all1 = string.Join(" / ", under.Select(l => l[0] + ": " + l[1]));
                                if (what1 != null && fit == null) throw new Miss("「" + of + "」下面没有叫「" + what1 + "」的，有这些：" + Yanzi.Scene.Cut(all1, 400) + "。写 get " + of + " 的 " + under[0][0] + " 这样");
                                if (fit != null) { sheets.Take(of + "." + what1, fit[1], null, null); Notes.Add("「" + of + "」的「" + fit[0] + "」是 " + Yanzi.Scene.Cut(fit[1], 400)); Add(o, "是「" + Yanzi.Scene.Cut(fit[1], 200) + "」"); return o; }
                                sheets.Take(Yanzi.Scene.Cut(of, 60), all1, under.Select(l => l[0]).ToArray(), under.Select(l => l[1]).ToArray()); Notes.RemoveAll(n => n.StartsWith("「" + of + "」下面是 ", StringComparison.Ordinal)); Notes.Add("「" + of + "」下面是 " + Yanzi.Scene.Cut(all1, 500)); Add(o, "下面有这几行：" + Yanzi.Scene.Cut(all1, 300) + "。要哪一项就写 {" + of + "." + under[0][0] + "}"); return o;
                            }
                        }
                        var m = numbered.Match(a.Target); Item it; List<Item> seen; string asked = a.Target, called = ""; var part = cell.Match(a.Target.Trim()); if (!part.Success) { var said = possessive.Match(a.Target.Trim()); if (said.Success && Headed(said.Groups[2].Value)) part = said; else { var tail7 = tail6.Match(a.Target.Trim()); if (tail7.Success && Rows.In(Native.GetForegroundWindow(), true).Count > 0 && Headed(tail7.Groups[2].Value)) part = tail7; } }       // "Print Spooler 的启动类型", or without 的, when there is a column of that name
                        var cross = m.Success ? Match.Empty : crossing.Match(a.Target.Trim()); if (cross.Success && Web(Windows.Describe(Native.GetForegroundWindow())))
                        {
                            string of = cross.Groups[1].Value.Trim(), col = cross.Groups[2].Value.Trim(), one = Crossed(of, col);
                            if (one != null) { if (one.Length == 0) throw new Miss("「" + of + "」的「" + col + "」是空的"); sheets.Take(of + "." + col, one, null, null); Notes.Add("「" + of + "」的「" + col + "」是 " + Yanzi.Scene.Cut(one, 400)); Add(o, "是「" + Yanzi.Scene.Cut(one, 200) + "」"); return o; }
                        }
                        if (part.Success)       // 「Print Spooler」.启动类型: one column of one row
                        {
                            string of = part.Groups[1].Value.Trim(), col = part.Groups[2].Value.Trim(); var row = Rowed(of) ?? Named(of, a.Target.Contains("」") || part.Value.Contains("的") ? 1500 : 300, true, true); Under(row, reader.Read(900).Items); int c = row == null || row.Cells == null ? -1 : Array.FindIndex(row.Heads, h => Key(h) == Key(col));
                            if (c >= 0) { string one = row.Cells[c].Trim(); if (one.Length == 0) throw new Miss("「" + of + "」的「" + col + "」是空的"); sheets.Take(of + "." + col, one, null, null); Notes.Add("「" + of + "」的「" + col + "」是 " + Yanzi.Scene.Cut(one, 400)); Add(o, "是「" + Yanzi.Scene.Cut(one, 200) + "」"); return o; }
                        }
                        var from5 = Windows.Describe(Native.GetForegroundWindow()); if (from5.Title == "计算器" || from5.Title == "Calculator")       // get 升: the unit names the value in the converter
                        {
                            string unit = Key(Regex.Replace(a.Target.Trim(' ', '「', '」', '"'), @"\s*(?:的\s*)?(?:数?值|数目?|结果|数字|输出框?)$", "")); Func<List<Match>> turns8 = () => reader.Read(900).Items.Select(i => converted.Match(Bald(i.Name))).Where(x => x.Success).ToList(); var turned = turns8(); if (turned.Count > 1 && unit.Length > 0 && !turned.Any(x => Key(x.Groups["u"].Value) == unit) && !Regex.IsMatch(a.Target, "转换|换算|结果|显示|输入|输出|convert", RegexOptions.IgnoreCase) && Into8(Regex.Replace(a.Target.Trim(' ', '「', '」', '"'), @"\s*(?:的\s*)?(?:数?值|数目?|结果|数字|输出框?)$", ""))) turned = turns8(); var hit = turned.Where(x => Key(x.Groups["u"].Value) == unit).ToList(); string way = string.Join("，", turned.Select(x => x.Value).Distinct());
                            if (Regex.IsMatch(a.Target.Trim(' ', '「', '」', '"'), "^(?:换算|转换)?后?的?(?:结果|输出|得数|答案)的?(?:数?值|数字|数)?$")) hit = turned.Where(x => Regex.IsMatch(x.Value, "^(?:转换成|转换为|Converts? into)", RegexOptions.IgnoreCase)).Take(1).ToList();       // the result is what it was turned into
                            if (unit.Length > 0 && hit.Count > 0 && hit.All(x => x.Value == hit[0].Value)) { string v = hit[0].Groups["v"].Value + " " + hit[0].Groups["u"].Value, of = a.Target.Trim(' ', '「', '」', '"'); sheets.Take(of, v, null, null); Notes.RemoveAll(n => n.StartsWith("「" + of + "」是 ", StringComparison.Ordinal)); Notes.Add("「" + of + "」是 " + v); Add(o, "是「" + v + "」"); return o; }
                            if (turned.Count > 1 && unit.Length > 0 && hit.Count == 0 && !Regex.IsMatch(a.Target, "转换|换算|结果|显示|convert", RegexOptions.IgnoreCase) && !reader.Read(900).Items.Any(i => Key(i.Name).Contains(unit) || Key(i.Value).Contains(unit))) throw new Miss("换算的单位里没有「" + a.Target.Trim(' ', '「', '」') + "」，现在是：" + way + "。先换「输出单元」，再取");
                        }
                        Action<string> give = v => { v = Unmarked8(v); string of = Yanzi.Scene.Cut(a.Target.Trim(' ', '「', '」', '"'), 60); sheets.Take(of, v, null, null); Notes.RemoveAll(n => n.StartsWith("「" + of + "」是 ", StringComparison.Ordinal)); Notes.Add("「" + of + "」是 " + v); Add(o, "是「" + v + "」"); };
                        if (headline.IsMatch(a.Target.Trim(' ', '「', '」', '"')) && Web(Windows.Describe(Native.GetForegroundWindow()))) { string v = null; int calm8 = 0; for (long t = Clock.Ms; ; Nap.For(70)) { v = reader.Headline(); if (v != null || reader.Headings != null || Clock.Ms - t > 1100) break; calm8 = Turning(Windows.Describe(Native.GetForegroundWindow())) ? 0 : calm8 + 1; if (calm8 > 2) break; } if (v != null) { give(v); return o; }
                            if (reader.Headings == null) { bool shown8; v = reader.Titled8(out shown8); if (v != null) { give(v); Add(o, shown8 ? "网页没有标出哪一行是大标题，这一行和网页的标题一样" : "网页上没有标出大标题，这是网页自己的标题，也就是标签上的字"); return o; } } throw new Miss(reader.Headings != null ? "网页上有 " + reader.Headings.Count + " 个大标题：" + string.Join("、", reader.Headings.Take(8)) + "，写明要哪一个" : "这个网页没有标出大标题，看画面定"); }
                        if (Regex.IsMatch(a.Target, "进制|HEX|DEC|OCT|BIN", RegexOptions.IgnoreCase)) { string v = Within(a.Target, reader.Read(900).Items); if (v != null) { give(v); return o; } }
                        if (Regex.IsMatch(a.Target, "结果|显示|答案|得数|result|display|answer", RegexOptions.IgnoreCase))       // what a calculator shows is called "显示为 381"
                        {
                            Nap.For(60); var shown = reader.Read(900).Items.Select(i => Regex.Match(Bald(i.Name), @"^(?:显示为|Display is)\s*(-?\d[\d.,]*)$", RegexOptions.IgnoreCase)).FirstOrDefault(x => x.Success);
                            if (shown != null) { string v = Regex.Replace(shown.Groups[1].Value, @"(?<=\d),(?=\d{3})", ""), of = a.Target.Trim(' ', '「', '」', '"'); sheets.Take(of, v, null, null); Notes.RemoveAll(n => n.StartsWith("「" + of + "」是 ", StringComparison.Ordinal)); Notes.Add("「" + of + "」是 " + v); Add(o, "是「" + v + "」"); return o; }
                        }
                        if (m.Success) { int id = int.Parse(m.Groups[1].Value); seen = Scene.Items; it = seen.FirstOrDefault(x => x.Id == id); if (it == null) throw new Miss("清单里没有 " + a.Target); asked = it.Name; if (Yanzi.Scene.Long(it) && it.Value.Trim().Length == 0) { string full = Bald(it.Name), of = Yanzi.Scene.Cut(it.Name, 60); sheets.Take(of, full, null, null); Notes.Add("「" + of + "」的全文是 " + Yanzi.Scene.Cut(full, 400)); Add(o, "全文是「" + Yanzi.Scene.Cut(full, 400) + "」"); return o; } }
                        else
                        {
                            var first = reader.Read(900).Items; string less = Regex.Replace(a.Target.Trim(' ', '「', '」'), "(?:号码?|的?数值|的?值|数目|名称)$", ""); if (less.Length >= 2 && less.Length < a.Target.Length && first.Any(i => Key(i.Name).Contains(Key(less))) && !first.Any(i => Key(i.Name).Contains(Key(a.Target))) && Akin(a.Target) == null) { var got3 = Carry(new Act { Verb = "get", Target = less, Raw = a.Raw }, before); sheets.Alias(Yanzi.Scene.Cut(a.Target.Trim(' ', '「', '」', '"'), 60)); return got3; }
                            var where1 = Windows.Describe(Native.GetForegroundWindow()); if (!Web(where1))       // a switch has no words of its own, only on and off. The words beside it say what it is for
                            {
                                string of1 = Key(Regex.Replace(a.Target.Trim(' ', '「', '」', '"'), @"\s*的?\s*(?:现在的?|当前的?)?\s*(?:开关)?(?:状态|开关)$", "")); Func<List<Item>> turns = () => first.Where(i => i.Kind == "按钮" && i.Turned >= 0 && Key(i.Name) == of1).ToList(); var set1 = turns();
                                Func<bool> told1 = () => first.Where(i => Key(i.Name) == of1).Any(l => first.Any(i => i != l && i.Words && i.Name.Trim().Length > 0 && Math.Abs(i.Center.Y - l.Center.Y) < Math.Max(8, l.Box.Height / 2) && i.Box.X >= l.Box.Right - 4 && !Regex.IsMatch(i.Name.Trim(), "^(?:开|关|On|Off)$", RegexOptions.IgnoreCase)));       // its value stands beside it already: then it is no switch
                                for (long s1 = Clock.Ms; set1.Count == 0 && where1.Title == "设置" && first.Any(i => Key(i.Name) == of1) && Clock.Ms - s1 < 400 && !told1(); ) { Nap.Till(40); first = reader.Read(900).Items; set1 = turns(); }
                                if (set1.Count == 1) { give(set1[0].Turned == 1 ? "开" : "关"); return o; }
                            }
                            if (!first.Any(i => Key(i.Name) == Key(a.Target))) { string plain = Within(a.Target, first); if (plain != null) { give(plain); return o; } string at = Holding(a.Target, first); if (at != null) { Add(o, at); return o; } }
                            string page2 = where1.Title == "设置" && !hurry ? Elsewhere(a.Target.Trim(' ', '「', '」', '"')) : null; bool drawn2 = string.Equals(Windows.Describe(Native.GetForegroundWindow()).App, "mspaint", StringComparison.OrdinalIgnoreCase) && !Regex.IsMatch(a.Target, "宽|高|尺寸|大小|像素|缩放");       // what stands in a picture is never in the list: no use waiting for it
                            it = null; HashSet<string> saw8 = null; long saw8At = 0; bool big8 = false; for (long s = Clock.Ms; ; Nap.For(80))
                            {
                                if (reader.TiredAt > s) { string early = Within(a.Target, reader.Read(900).Items); if (early != null) { give(early); return o; } }       // every further question costs a busy program time
                                if (!big8 || reader.Read(900).Items.Any(i => Key(i.Name).Contains(Key(a.Target)))) { it = Rowed(a.Target) ?? Named(a.Target, 250, true, true); if (it != null) break; string other = Akin(a.Target); if (other != null && (it = Named(other, 1500, true, true)) != null) { asked = other; called = "（界面上叫「" + other + "」）"; break; } }
                                var now = reader.Read(900); if (!now.Partial && reader.Lasts8 > 700 && !Windows.Busy())       // everything in it has been looked at. When that says the same twice, a third time brings nothing
                                {
                                    big8 = true; var names8 = new HashSet<string>(now.Items.Select(i => Regex.Replace(Key(i.Name), @"[\d.,%]+", "#"))); if (saw8 == null || names8.Count(n => !saw8.Contains(n)) > 2 + names8.Count / 12) { saw8 = names8; saw8At = Clock.Ms; } else if (Clock.Ms - saw8At > 1000 && Within(a.Target, now.Items) == null) break;
                                } string v = Within(a.Target, now.Items); if (v != null) { give(v); return o; }
                                if (page2 != null && Clock.Ms - s > 600 && warned.Add("page " + page2 + a.Target)) { Carry(new Act { Verb = "open", Target = page2, Text = "", Raw = "open " + page2 }, before); var got4 = Carry(a, before); Add(got4, "在 " + page2 + " 这一页取的"); return got4; }       /* 时区 stands on another page of Settings */
                                if (hurry || drawn2 && Clock.Ms - s > 150 || Clock.Ms - s > (reader.TiredAt > s ? 15000 : 3700) || Still6(s, 1200) && !Windows.Busy()) break;
                            }
                            if (it == null)
                            {
                                string at = Holding(a.Target, reader.Read(900).Items); if (at != null) { Add(o, at); return o; } string line = Line(a.Target); if (line == null && !hurry && Sees != null && (!Swift || Windows.Describe(Native.GetForegroundWindow()).App == "mspaint")) { string by = Sees(a.Target); if (by != null) { string so = Yanzi.Scene.Cut(a.Target.Trim(' ', '「', '」', '"'), 60); sheets.Take(so, by, null, null); sheets.Said.Add(by); Notes.RemoveAll(n => n.StartsWith("「" + so + "」是 ", StringComparison.Ordinal)); Notes.Add("「" + so + "」是 " + Yanzi.Scene.Cut(by, 400) + "（照画面认的）"); Add(o, "是「" + Yanzi.Scene.Cut(by, 240) + "」（照画面认的）"); return o; } } if (line == null) throw new Miss("屏幕上没有找到「" + a.Target + "」，取不到" + (drive.IsMatch(a.Target) && Key(Windows.Describe(Native.GetForegroundWindow()).Title).IndexOf("此电脑", StringComparison.Ordinal) < 0 ? "。每个盘的空间在「此电脑」里看：open 此电脑" : "")); string of = Yanzi.Scene.Cut(a.Target.Trim(' ', '「', '」', '"'), 60);
                                sheets.Take(of, line, null, null); Notes.RemoveAll(n => n.StartsWith("「" + of + "」是 ", StringComparison.Ordinal)); Notes.Add("「" + of + "」是 " + Yanzi.Scene.Cut(line, 400)); Add(o, "是「" + Yanzi.Scene.Cut(line, 240) + "」"); return o;
                            }
                            seen = reader.Read(900).Items;
                        }
                        if (it.Kind == "树节点" && it.Value.Trim().Length == 0)       // an entry of a tree has no value. What stood near it was once taken for one
                        {
                            var same2 = seen.FirstOrDefault(i => i.Kind != "树节点" && !i.Words && Key(i.Name) == Key(it.Name)); if (same2 != null) it = same2; else
                            {
                                string near = seen.Where(i => i.Kind != "树节点" && Key(i.Name).StartsWith(Key(it.Name), StringComparison.Ordinal) && Key(i.Name).Length > Key(it.Name).Length && Regex.IsMatch(i.Name, @"\d")).Select(i => Yanzi.Scene.Cut(Regex.Replace(Bald(i.Name), @"\s+", " "), 80)).FirstOrDefault();
                                throw new Miss("「" + it.Name + "」是树里的一项，它自己没有值" + (near == null ? "" : "；窗口里写着「" + near + "」，要其中的哪一项就写那一项的名字") + "。要它下面有哪些用 tree，要旁边列表里的用 read");
                            }
                        }
                        if (called.Length == 0) called = Called(asked); string got = Beside(it, asked, seen); if (Key(got) == Key(it.Name)) { string set = reader.Chosen(it.Name); if (set.Length > 0) got = set; }       // the label of a drop-down list and the list itself have the same name
                        if (it.Words && it.Kind != "列标题" && seen.Any(i => i.Kind == "按钮" && got == Bald(i.Name)) && !Web(Windows.Describe(it.Window)))       // a heading at the lower edge, and nothing but a button beside it: what it stands for is further down
                        {
                            Hand.Hover(it.Center); Nap.Fixed(40); var still = eye.Now(); Hand.Scroll(-4, false); eye.Settle(still, 300, 120, 900); var after = reader.Read(900).Items; var same = after.FirstOrDefault(i => i.Kind == it.Kind && i.Name == it.Name); if (same != null) { it = same; seen = after; got = Beside(it, asked, seen); }
                        }
                        var room = Regex.Match(got, @"^\W*([\d.,]+\s*[KMGT]B)\s*(?:可用\s*[,，]\s*共|free of)\s*[\d.,]+\s*[KMGT]B$", RegexOptions.IgnoreCase); if (room.Success && Regex.IsMatch(a.Target, "可用|剩|空闲|free", RegexOptions.IgnoreCase)) got = room.Groups[1].Value;       // what is left of a drive was asked for, not its size
                        if (got.Length == 0) throw new Miss("「" + it.Name + "」旁边没有内容可以取"); string label = Yanzi.Scene.Cut(called.StartsWith("（界面上", StringComparison.Ordinal) ? a.Target : asked, 60);
                        bool pair1 = it.Heads != null && it.Cells != null && it.Heads.Length == 2 && it.Cells.Length == 2 && Regex.IsMatch(Bald(it.Heads[0]), "^(属性|名称|名字|项目|字段|键|Property|Name|Item|Field|Key)$", RegexOptions.IgnoreCase) && Regex.IsMatch(Bald(it.Heads[1]), "^(值|数值|内容|数据|Value|Data)$", RegexOptions.IgnoreCase) && Bald(it.Cells[1]).Length > 0; if (pair1) got = Bald(it.Cells[1]);       // 宽度 | 640 像素: what it is called was known before
                        got = Unmarked8(got); sheets.Take(label, got, it.Heads, it.Cells == null ? null : it.Cells.Select(Bald).ToArray()); Notes.RemoveAll(n => n.StartsWith("「" + label + "」是 ", StringComparison.Ordinal)); if (!pair1) got = Sheets.Told(got, it.Heads, it.Cells); Notes.Add("「" + label + "」是 " + Yanzi.Scene.Cut(got, 400) + called); Add(o, "是「" + Yanzi.Scene.Cut(got, 240) + "」" + called); return o;
                    }
                case "data": { if (Folders(a.Text, o)) return o; if (Regex.IsMatch(a.Text, @"^\s*get\s+\S.*(?:从|来自|\bfrom\b|\bin\b)\s*\{", RegexOptions.IgnoreCase)) return Carry(Grammar.Parse(a.Text.Trim()), before); var draw = drawing.Match(a.Text); if (draw.Success && !a.Text.Contains("=>")) { Draw(draw.Groups[1].Value.Trim(), draw.Groups[2].Value.Trim(' ', '，', ',', '：', ':'), draw.Groups[3].Success ? draw.Groups[3].Value.Trim() : null, o); return o; }
                        string asks = a.Text, calls = null; var nm = a.Text.Contains("=>") || a.Text.Contains("->") ? Match.Empty : naming.Match(a.Text); if (nm.Success && !(sheets.Held(nm.Groups[2].Value.Trim()) != null && Regex.IsMatch(nm.Groups[1].Value, @"\bwhere\b[^=<>＝]*$", RegexOptions.IgnoreCase) && !Regex.IsMatch(nm.Groups[1].Value, @"\bwhere\b.*(?:\b(?:contains?|like|includes?|between|in|is|not|starts?\s*with|ends?\s*with|matches|sort|order|limit|top|null|empty)\b|包含|含有?|开头|结尾|为空|取|排序|\))", RegexOptions.IgnoreCase))) { asks = nm.Groups[1].Value.Trim(); calls = nm.Groups[2].Value.Trim(); } string said = sheets.Ask6(asks); if (calls == null && !Free) said += sheets.Stay1(); if (calls != null) { sheets.Call6(calls, asks); said += "。这个结果也叫 {" + calls + "}"; } Notes.Add("data " + asks + " → " + said); Add(o, said); return o; }
                case "calc": { a.Text = Rounding(a.Text); string turned9 = sheets.Share9(a.Text); if (turned9 != null && warned.Add("share " + turned9)) throw new Miss(turned9); if (!tried6) { string six = Sheets.Rich6(a.Text) ? sheets.Calc6(a.Text) : null; if (six == null) { tried6 = true; try { var r6 = Carry(a, before); string f6 = r6.Ok ? sheets.Formed6(a.Text) : null; if (f6 != null) { Notes.Add("calc " + a.Text + " → " + sheets.Got[""].Replace("⏎", "；")); Add(r6, f6.TrimStart('。')); } return r6; } catch (Miss m6) { try { six = sheets.Calc6(a.Text); } catch (Miss) { } if (six == null) throw m6; } finally { tried6 = false; } } six += sheets.Formed6(a.Text); Notes.Add("calc " + a.Text + " → " + six); Add(o, six); return o; } string whole1 = sheets.Rowwise(a.Text); if (whole1 != null) { Notes.Add("calc " + a.Text + " → " + whole1); Add(o, whole1); return o; } var added = Regex.Match(a.Text, @"^(?:把|将)?\s*(?:(?<of>\{[^{}]{1,24}\})\s*(?:里面?的?)?)?(?:的)?(?:各|所有|全部|这些|上面|每)?[^\d{}+*/()（）=]{0,14}?(?:相加|加起来|加在一起|求和|的?总和|的?合计)(?:的?(?:值|数|结果))?(?<name>\s*(?:存?为|记为|=|\bas\b)\s*\{[^{}]{1,24}\})?$", RegexOptions.IgnoreCase); if (added.Success)       // 各项价钱相加: every number that was just read
                    {
                        string from1 = added.Groups["of"].Success ? sheets.Fill(added.Groups["of"].Value) : sheets.Got.ContainsKey("") ? sheets.Got[""] : ""; var parts1 = from1.Split('⏎', '；', '\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); var sums = parts1.Select(x => Regex.Matches(x, @"(?<![\d.])-?\d[\d,]*(?:\.\d+)?")).ToList();
                        if (parts1.Count > 1 && sums.All(x => x.Count == 1)) return Carry(new Act { Verb = "calc", Text = string.Join("+", sums.Select(x => x[0].Value.Replace(",", ""))) + added.Groups["name"].Value, Raw = a.Raw }, before);
                        if (parts1.Count > 0) throw new Miss("刚才取到的是「" + Yanzi.Scene.Cut(from1, 120) + "」，不是一行一个数，加不了。先把每个数都取到，或者写算式，比如 calc 12.5+3*2");
                    }
                    var named2 = naming.Match(a.Text); if (named2.Success) { var got5 = Carry(new Act { Verb = "calc", Text = named2.Groups[1].Value.Trim(), Raw = a.Raw }, before); sheets.Alias(named2.Groups[2].Value.Trim()); return got5; } string unit5, ready5 = Units5(a.Text, out unit5); if (ready5 != null) { sheets.Keep(ready5); Notes.Add(a.Text + " = " + ready5); Add(o, "等于 " + ready5 + "。" + unit5); return o; } int many; string sum = Sums.Work(!a.Text.Contains("{") ? a.Text : Regex.Replace(a.Text, @"\{[^{}]+\}", m => { string v = sheets.Fill(m.Value); var one = Regex.Matches(v, @"(?<![\d.])-?\d[\d,]*(?:\.\d+)?%?"); return one.Count == 1 && one[0].Length < v.Trim().Length ? one[0].Value : v; }), out many);       /* "18.92706 升" counts as the one number in it */ sheets.Keep(sum); Notes.Add(a.Text + " = " + sum + (many > 2 ? "（" + many + " 个数）" : "")); Add(o, "等于 " + sum + (many > 2 ? "，一共 " + many + " 个数" : "")); return o; }
                case "fill": { if (Measured8(a, before, o)) return o; var into9 = Windows.Describe(Native.GetForegroundWindow()); string bare4 = a.Text.Trim(); if (Dialog(into9) && Goal != null && Regex.IsMatch(bare4, @"^[^\\/:<>|""*?]+\.\w{1,5}$")) { var whole4 = Regex.Matches(Goal, @"[A-Za-z]:\\(?:[^\s\\<>|""*?，。；、（）]+\\)*" + Regex.Escape(bare4), RegexOptions.IgnoreCase).Cast<Match>().Select(x => x.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); if (whole4.Count == 1) bare4 = whole4[0]; }      // only the name in a save window: it would land in whatever folder was used last
                    if (Dialog(into9) && Regex.IsMatch(bare4, @"^[A-Za-z]:\\[^<>|""*?]+\.\w{1,5}$") && !a.Target.Contains("地址") && Regex.IsMatch(into9.Title, "另存|保存|存为|输出|导出|save|export", RegexOptions.IgnoreCase)) { var kept9 = Carry(new Act { Verb = "save", Target = bare4, Text = "", Raw = "save " + bare4 }, before); stored9 = Clock.Ms; return kept9; } Unit9(a, o);
                    string what; var offer6 = Windows.Describe(Native.GetForegroundWindow()).Class == "#32770" ? Offered6(a.Target, a.Text) : null; if (offer6 != null) { if (offer6.On) { Add(o, "本来就选着「" + offer6.Name + "」"); return o; } Guard("「" + offer6.Name + "」", offer6.Center); Hand.Click(offer6.Center, false, 1, null); eye.Settle(before, 260, 90, 900); Add(o, "选了「" + offer6.Name + "」"); return o; } if (a.Target.Contains("地址") && Regex.IsMatch(a.Text.Trim(), @"^[a-zA-Z]:(\\|$)") && Windows.Describe(Native.GetForegroundWindow()).Class == "CabinetWClass") return Carry(new Act { Verb = "open", Target = "文件资源管理器 " + a.Text.Trim(), Text = "", Raw = a.Raw }, before);      /* the address bar of a folder window */ if (day.IsMatch(a.Text)) Shut(); var bare1 = Regex.Match(a.Target.Trim(), @"^(.+?)\s*(?:输入|文本|编辑|下拉|选择)?(?:框|栏)$"); if (bare1.Success && Named(a.Target, 200, false, true) == null) a = new Act { Verb = "fill", Target = bare1.Groups[1].Value.Trim('「', '」', ' '), Text = a.Text, Raw = a.Raw }; var unit = Regex.Match(a.Target.Trim('「', '」', ' '), "^(年|月|周|天|日|小时|分钟|分|秒钟|秒)数$"); if (unit.Success && reader.Read(900).Items.Count(i => (i.Kind == "下拉框" || i.Kind == "输入框") && Key(i.Name) == unit.Groups[1].Value) == 1) a = new Act { Verb = "fill", Target = unit.Groups[1].Value, Text = a.Text, Raw = a.Raw }; if (day.IsMatch(a.Text) && !numbered.IsMatch(a.Target)) { var dates = reader.Read(900).Items.Where(i => i.Kind == "按钮" && (day.IsMatch(Bald(i.Value)) || Regex.IsMatch(i.Name, "日期|date", RegexOptions.IgnoreCase) && !Regex.IsMatch(i.Name, "计算|calculat", RegexOptions.IgnoreCase))).ToList(); if (dates.Count == 1 && Key(dates[0].Name) != Key(a.Target) && Regex.IsMatch(a.Target, "日期|日子|date", RegexOptions.IgnoreCase)) a = new Act { Verb = "fill", Target = dates[0].Name, Text = a.Text, Raw = a.Raw }; } Point p; filling = true; try { p = Place(a.Target, out what); } finally { filling = false; } Guard(what, p); if (aimed == null || aimed.Kind == "画面") Field(p); if (Choose(p, a.Text, before, o)) return o; Into(p); Fillable(); string root = searching.IsMatch(what) && Windows.Describe(Native.GetForegroundWindow()).Class == "CabinetWClass" ? Here() : null; Hand.Press("ctrl+a"); Nap.Fixed(8); Write(a.Text, before, o, true); Seek(a.Text, root, o); return o; }
                case "type": { var page = Windows.Describe(Native.GetForegroundWindow()); IntPtr on8 = Older.Focus(page.Handle); if (Dated.Is(on8) && day.IsMatch(a.Text)) { Dates8(on8, a.Text, o); return o; } Sure5(page); if (Paints(page)) Framed(o); if (string.Equals(page.App, "notepad", StringComparison.OrdinalIgnoreCase) && !Dialog(page) && relics.Any(r => Shows(page.Title, r)) && Anew(page)) { Add(o, "「" + page.Title.Split(new[] { " - " }, StringSplitOptions.None)[0].TrimStart('*') + "」是程序自己带回来的旧文件，所以先开了一页新的"); before = eye.Now(); } else Renew(page, a.Text, o); string root = null; if (Windows.Describe(Native.GetForegroundWindow()).Class == "CabinetWClass") { var on = reader.Focused(); if (on != null && on.Kind == "输入框" && searching.IsMatch(on.Name)) root = Here(); } string mode = Mode(a.Text); Write(a.Text, mode == null ? before : eye.Now(), o); if (mode != null) Add(o, mode); Seek(a.Text, root, o); return o; }
                case "key":
                    if (Regex.IsMatch(a.Text, @"\b(?:f12|(?:ctrl|control)\s*\+\s*shift\s*\+\s*[ijc])\b", RegexOptions.IgnoreCase)) Shut8(Windows.Describe(Native.GetForegroundWindow()));
                    if (Regex.IsMatch(a.Text.Trim(), "^(enter|return)$", RegexOptions.IgnoreCase) && Done9("保存", o)) return o; if (Named8(a.Text, o)) return o;
                    if (Clock.Ms - picked < 1500 && Regex.IsMatch(a.Text.Trim(), "^(enter|return)$", RegexOptions.IgnoreCase)) { Add(o, "日期已经选好了，不用回车"); return o; }
                    foreach (var k in Strokes(a.Text, o))
                    {
                        var front = Windows.Describe(Native.GetForegroundWindow()); string why; Weigh(Gate.Key(k, front, out why), why); if (Dialog(front)) { var on = Regex.IsMatch(k, "^(enter|return|space)$", RegexOptions.IgnoreCase) ? reader.Focused() : null; if (Regex.IsMatch(k, @"^(alt\+)?y$", RegexOptions.IgnoreCase) || on != null && on.Kind == "按钮" && Regex.IsMatch(on.Name, @"^(是|Yes)\b|^(是|Yes)\(")) Over(); }
                        if (!k.StartsWith("win", StringComparison.OrdinalIgnoreCase)) { Ours(front); if (!Gate.Harmless(k)) Unchanged(front); }
                        if ((front.App == "explorer" || Dialog(front)) && Regex.IsMatch(k, @"^((shift\+)?del(ete)?|ctrl\+d)$", RegexOptions.IgnoreCase)) Erase(front);
                        if (front.Class == "CabinetWClass" && k.Equals("ctrl+c", StringComparison.OrdinalIgnoreCase) && moving.IsMatch(Goal) && !copying.IsMatch(Goal)) { var these = Picked(front.Handle); if (these.Count > 0) throw new Miss("目标是移动，复制会把原来的也留在这里。写 move " + string.Join("、", these.Take(8).Select(Path.GetFileName)) + " -> 文件夹名，一步就行"); }
                        if (Hand.Chord(k) == null) throw new Miss("不认识的按键：" + k);
                        if (k.Equals("enter", StringComparison.OrdinalIgnoreCase) || k.Equals("return", StringComparison.OrdinalIgnoreCase)) Enter(front);
                        string from = k.Length > 4 && !k.StartsWith("ctrl", StringComparison.OrdinalIgnoreCase) ? Address() : null; Hand.PlainLetters(); string into2 = front.Class == "CabinetWClass" && Regex.IsMatch(k, @"^ctrl\+v$", RegexOptions.IgnoreCase) ? Here() : null; var had = into2 == null ? null : new HashSet<string>(Directory.GetFileSystemEntries(into2)); string in9 = null, item9 = null; bool new9 = false, back9 = false;
                        if (front.Class == "CabinetWClass")
                        {
                            new9 = Regex.IsMatch(k, @"^ctrl\+shift\+n$", RegexOptions.IgnoreCase); back9 = Regex.IsMatch(k, @"^(?:alt\+(?:up|left|right)|backspace)$", RegexOptions.IgnoreCase); bool go9 = Regex.IsMatch(k, "^(?:enter|return)$", RegexOptions.IgnoreCase) && stage8 != 3;
                            if (back9 || go9) { var on9 = reader.Focused(); bool edit9 = on9 != null && on9.Kind == "输入框"; if (edit9) back9 = false; else { in9 = Here(); if (go9 && in9 != null) { var these9 = Picked(front.Handle); if (these9.Count == 1) item9 = Path.GetFileName(these9[0]); else in9 = null; } } }
                        }
                        var mid = eye.Before(); if (!(front.Class == "CabinetWClass" && Regex.IsMatch(k, "^alt\\+(enter|return)$", RegexOptions.IgnoreCase) && Picked(front.Handle).Count == 0 && Folder.Properties(front.Handle))) Hand.Press(k); if (front.Class == "CabinetWClass" && k.Equals("f2", StringComparison.OrdinalIgnoreCase)) Add(o, "改名框里只选中了名字，没选扩展名，type 时不要再写扩展名。直接写 rename 旧名 = 新名 更稳");
                        if (opens.IsMatch(k)) for (long s = Clock.Ms; Clock.Ms - s < 1300; Nap.Till(20)) { var w = Windows.Describe(Native.GetForegroundWindow()); if (w.Handle != front.Handle && w.Handle != IntPtr.Zero || w.Title != front.Title) break; }        // a window is on its way; what is typed next belongs in it
                        eye.Settle(mid, 220, 110, 1500); if (Regex.IsMatch(k, @"^(enter|return|f5|ctrl\+r|alt\+(left|right))$", RegexOptions.IgnoreCase)) Follow(o, from);
                        if (item9 != null) Arrive8(in9, item9); else if (back9 && in9 != null) { for (long s = Clock.Ms; Clock.Ms - s < 1500 && string.Equals(Here(), in9, StringComparison.OrdinalIgnoreCase); ) Nap.For(30); eye.Rest(80, 900); }
                        if (new9) { bool box9 = false; for (long s = Clock.Ms; !box9 && Clock.Ms - s < 3500; ) { var on9 = reader.Focused(); box9 = on9 != null && on9.Kind == "输入框"; if (!box9) Nap.Till(25); } if (!box9) { o.Break = true; Add(o, "没有出现给新文件夹起名字的框，看一眼是不是没有建成"); } }       // the name is typed into that box and nowhere else
                        if (had != null)        // a copy keeps its name in another folder and gets a new one in the same
                        {
                            pasted = new string[0]; for (long s = Clock.Ms; pasted.Length == 0 && Clock.Ms - s < 1500; Nap.For(40)) pasted = Directory.GetFileSystemEntries(into2).Where(x => !had.Contains(x)).Select(Path.GetFileName).ToArray();
                            Add(o, pasted.Length == 0 ? "文件夹里没有多出文件" : "多了" + string.Join("", pasted.Take(8).Select(x => "「" + x + "」")) + (pasted.Length > 8 ? "等 " + pasted.Length + " 个" : ""));
                        }
                        else if (Regex.IsMatch(k, @"^(ctrl\+v|shift\+insert)$", RegexOptions.IgnoreCase)) { var f = reader.Focused(); string twice = f == null || f.Password ? null : Twice(f.Value); if (twice != null) Add(o, twice); }
                    }
                    return o;
                case "scroll":
                    {
                        if (a.Target.Length > 0) { string what; Hand.Hover(Place(a.Target, out what)); }
                        else { var r = Windows.Describe(Native.GetForegroundWindow()).Box; if (r.Width > 0) { Native.POINT c; Native.GetCursorPos(out c); if (!r.Contains(c.X, c.Y)) Hand.Hover(new Point(r.X + r.Width / 2, r.Y + r.Height / 2)); } }
                        Hand.Scroll(a.Text == "down" || a.Text == "left" ? -a.Count : a.Count, a.Text == "left" || a.Text == "right"); if (eye.Settle(before, 250, 120, 900).Cells > 0) return o;
                        if (a.Target.Length == 0)       // the pointer may rest on something that has nothing to scroll, such as the menu at the side
                        {
                            var r = Windows.Describe(Native.GetForegroundWindow()).Box; if (r.Width > 0) { Hand.Hover(new Point(r.X + r.Width * 3 / 5, r.Y + r.Height * 3 / 5)); Nap.Fixed(60); before = eye.Now(); Hand.Scroll(a.Text == "down" || a.Text == "left" ? -a.Count : a.Count, a.Text == "left" || a.Text == "right"); if (eye.Settle(before, 250, 120, 900).Cells > 0) return o; }
                        }
                        Add(o, "没有滚动，可能到头了"); return o;
                    }
                case "wait":
                    if (a.Target.Length == 0) { Nap.For(Math.Min(a.Count, 10000)); return o; }
                    { long began = Clock.Ms; var at9 = Beneath(Windows.Describe(Native.GetForegroundWindow())); IntPtr self = at9.Handle; string words = Key(a.Target); if (Web(at9) && Clock.Ms - came < 15000 && Bare10(a.Target).Length > 2 && Bare10(at9.Title).Contains(Bare10(a.Target))) { Add(o, "看到了"); return o; } bool web = Web(at9), again9 = vain9 == self && vainAs9 == at9.Title; if (Appears(a.Target, again9 ? 6000 : web ? 25000 : 15000, web ? 2200 : 1300, new HashSet<IntPtr>(Windows.All().Where(w => w.Handle != self && Key(w.Title).Contains(words)).Select(w => w.Handle)))) Add(o, akin != null ? "看到了（界面上叫「" + akin + "」）" : "看到了"); else if (spared8) Add(o, "不等了，下一步已经清楚"); else { o.Break = true; var behind = Windows.All().FirstOrDefault(w => w.Handle != Native.GetForegroundWindow() && words.Length > 1 && Key(w.Title).Contains(words)); if (behind != null) { Add(o, "「" + Yanzi.Scene.Cut(behind.Title, 60) + "」本来就开着，在别的窗口后面，没有新的出现。要用它就写 switch " + a.Target); return o; } vain9 = self; vainAs9 = Windows.Describe(self).Title; Add(o, "等了 " + (Clock.Ms - began + 500) / 1000 + " 秒，没有出现「" + a.Target + "」，前台是「" + Yanzi.Scene.Cut(vainAs9, 40) + "」，" + (excuse != null ? excuse + "，再等多半也没有。换条路更快，比如直接 open 那一页的网址" : "窗口里也没有新的内容")); } }
                    return o;
                case "glean": eye.Rest(130, 700); Glean(a, o); return o; case "compose": Compose(a, o); return o;
                case "note":
                    {
                        var odd = Free ? new List<string>() : Unseen(a.Text, true); foreach (var v in odd) if (Reads != null && !Reads(v)) throw new Miss("画面里没有「" + v + "」，不能记。要算的写 calc，要查的先去能看到它的窗口") { Made = true };
                        var lent4 = Regex.Match(a.Raw, @"^\s*note\s+\{[^{}]+\}\s*(?:存?为|记为|叫做?|\bas\b)\s*[「“]?(?<n>\p{L}[^\s=＝：:，,。；;{}「」“”]{0,23})[」”]?\s*$", RegexOptions.IgnoreCase); if (lent4.Success && turns == null) { string n4 = lent4.Groups["n"].Value, v4 = Regex.Replace(a.Text, @"\s*(?:存?为|记为|叫做?|\bas\b)\s*[「“]?" + Regex.Escape(n4) + @"[」”]?\s*$", "", RegexOptions.IgnoreCase).Trim(); if (v4.Length > 0) { sheets.Name(n4, v4); Notes.Add(n4 + "：" + v4); Add(o, "{" + n4 + "} 是「" + Yanzi.Scene.Cut(v4, 120) + "」"); return o; } }
                        var called = Regex.Match(a.Text, @"^\s*([^\s=＝：:，,。{}]{1,24})\s*[=＝：:]\s*([^\r\n⏎]{1,200})$"); if (turns != null && (!called.Success || Regex.IsMatch(a.Raw, @"^\s*\w+\s+[^=＝：:]*\{"))) gathered.Add(a.Text); else if (called.Success) sheets.Name(called.Groups[1].Value, called.Groups[2].Value.Trim()); else { var pair1 = Regex.Match(a.Raw, @"^\s*note\s+(?<n>[\p{L}][^\s=＝：:，,。；;{}]{1,23})\s+(?:为\s*|是\s*)?\{[^{}]+\}\s*(?<u>\S{0,6})\s*$", RegexOptions.IgnoreCase); string n2 = pair1.Groups["n"].Value; if (pair1.Success && a.Text.StartsWith(n2, StringComparison.Ordinal) && a.Text.Length > n2.Length + 1) sheets.Name(n2, a.Text.Substring(n2.Length).Trim().TrimStart('为', '是').Trim()); }
                        Notes.Add(a.Text + (odd.Count > 0 ? "（照画面认的）" : "")); return o;
                    }
                default: throw new Miss("不认识的动作：" + a.Raw);
            }
        }

        string[] pasted = new string[0];        // what the last paste brought into a folder
        long came = -9999;       // when the window in front last began to show another page
        readonly Sheets sheets = new Sheets(); public bool Doubt { get { return sheets.Doubt; } }
        /// <summary>What the goal asks for out of a picture, and is not written there.</summary>
        public string Nowhere;
        public Func<string, string> Sees;       // what the picture says about something that has no name of its own there
        public Func<string, string, string> Digest = (text, want) => Yanzi.Scene.Cut(text, 400);        // picks what matters from a long text
        static readonly Regex every = new Regex("全部|所有|每一?页|各页|整个|翻页|\\ball\\b|every", RegexOptions.IgnoreCase), paging = new Regex(@"(?:(?:最)?前面?\s*(?<n>\d{1,2}|[二两三四五六七八九十])\s*页|\bfirst\s+(?<n>\d{1,2})\s+pages|全部的?页|所有的?页|每一?页(?!\s*(?:\d|显示|最多|多少|几))|各页|翻页)(?:里面?的?|上的?|的)?", RegexOptions.IgnoreCase);

        /// <summary>How many pages are meant: 前 3 页 is 3, 全部页 as many as there are, and nothing said is the one that is open.</summary>
        internal static int Paged(string want) { var m = paging.Match(want); if (!m.Success) return 1; string g = m.Groups["n"].Value; int n; return g.Length == 0 ? 60 : int.TryParse(g, out n) ? Math.Max(1, n) : "一二三四五六七八九十".IndexOf(g == "两" ? "二" : g, StringComparison.Ordinal) + 1; }

        /// <summary>Reads all the front window holds, also what is out of view, and on request every page of a list. Tables are kept whole for `data`; from long texts only what matters goes into the notes.</summary>
        void Study(string want, Outcome o)
        {
            if (Regex.IsMatch(want.Trim(), @"^\{[^{}]+\}$") && Batch(want, null, o)) return; int most = Paged(want); if (most > 1) want = paging.Replace(want, "", 1).Trim(); var called = keeping.Match(want); string name = called.Success ? called.Groups[2].Value.Trim() : null; if (name != null) want = Regex.IsMatch(called.Groups[1].Value.Trim(), @"^((当前|这个|整个|前台)?(窗口|文档|网页|文件|页面)?的?(全文|全部|内容|整[篇页个份]|所有|文字|正文|文本)*)$") ? "" : called.Groups[1].Value.Trim();
            if (Batch(want, name, o)) return; var file = Regex.Match(want, @"^[「""“]?([A-Za-z]:\\[^「」""“”<>|*?\r\n]+?\.\w{1,6})[」""”]?\s*(?:的)?\s*(.*)$"); if (file.Success)       // a file that is to be read is opened first
            {
                string path = file.Groups[1].Value; if (!File.Exists(path)) throw new Miss("没有这个文件：" + path); if ((office9.IsMatch(path) || sheet9.IsMatch(path)) && Paper9(path, name, file.Groups[2].Value.Trim(), o)) return; if (!files.ContainsKey(path) || Windows.Describe(Native.GetForegroundWindow()).Title.IndexOf(Path.GetFileName(path), StringComparison.OrdinalIgnoreCase) < 0) { var got = Carry(new Act { Verb = "open", Target = (texts.IsMatch(path) ? "记事本 " : "") + path, Text = "", Raw = "open " + path }, eye.Now()); if (got.Note.Length > 0) Add(o, got.Note); if (!got.Ok) throw new Miss(got.Note); } want = file.Groups[2].Value.Trim(); if (Regex.IsMatch(want, "^(全文|全部|内容|全部内容|整篇|所有内容)$")) want = "";
            }
            var front = Windows.Describe(Native.GetForegroundWindow()); Ours(front); var under = Beneath(front); if (under.Handle != front.Handle && Windows.Raise(under.Handle)) front = under; if (!Loaded(8000)) Add(o, "网页还没加载完"); if (most > 1 && Web(front)) { Front1(o); front = Windows.Describe(front.Handle); } unread = null; if (want.Length > 0) sheets.Got.Clear(); string from = Regex.Replace(front.Title, @"\s+-\s+(Notepad|记事本|.*Edge|Google Chrome)$", "").TrimStart('*'), note; int total = 0, pages = 0, there = 0; bool list = false;
            if (Web(front) && Clock.Ms - came < 60000) while (Clock.Ms - reader.WokenAt < 260) Nap.For(20); if (Web(front)) for (; Clock.Ms - came < 2500; Nap.For(150)) { string first = reader.Whole(2000); if (first != null && first.Trim().Length >= 800) break; }       // on a page that has only just come, a long table can follow a second after the rest
            string folder = front.Class == "CabinetWClass" ? Here() : null; var grids = (folder != null ? new List<List<string[]>> { sheets.Shelf9(folder) } : reader.Grids()).OrderByDescending(g => g.Count).ToList(); if (folder != null && grids[0].Count == 1) { note = "「" + from + "」是空文件夹"; Notes.Add(note); Add(o, "这个文件夹是空的"); return; }
            if (grids.Count > 0)
            {
                string last = null;
                int again9 = 0, full9 = 0; var thin9 = new List<string>(); for (; pages < 60; )
                {
                    var g = grids.Count == 0 ? null : grids[0]; string now = g == null ? "" : string.Join("\n", g.Select(r => string.Join("\t", r))); if (g != null && now != last) { sheets.Add(from, g, false, out total, folder != null); pages++; full9 = Math.Max(full9, g.Count); last = now; if (g is Grid && ((Grid)g).There != 0) there = pages == 1 ? ((Grid)g).There : -1; }
                    string at9 = Web(front) ? Address() : null; if (pages >= most && !(most == 1 && every.IsMatch(want)) || !reader.Next()) break; bool turned = false, came9 = false; long since9 = 0;
                    for (long t = Clock.Ms; !turned && Clock.Ms - t < 6000; ) { Nap.For(60); grids = reader.Grids().OrderByDescending(x => x.Count).ToList(); turned = grids.Count > 0 && string.Join("\n", grids[0].Select(r => string.Join("\t", r))) != last; if (turned || at9 == null || again9 >= 2) continue; if (!came9) { string to9 = Address(); if (to9 != null && to9 != at9) { came9 = true; since9 = Clock.Ms; } } else if (Clock.Ms - since9 > 900 && grids.Count > 0 && Loaded(1500)) break; }
                    for (long t = Clock.Ms, calm9 = t; turned && at9 != null && Clock.Ms - t < 9000; Nap.For(90))       // a long table comes piece by piece, and one that is shorter than those before it may not be all there yet
                    {
                        Loaded(3000); var more9 = reader.Grids().OrderByDescending(x => x.Count).ToList(); int was9 = grids.Count == 0 ? 0 : grids[0].Count, is9 = more9.Count == 0 ? 0 : more9[0].Count; if (is9 > 0) grids = more9; if (is9 != was9) { calm9 = Clock.Ms; continue; }
                        if (is9 >= full9 || Clock.Ms - calm9 > 1800) break;
                    }
                    if (turned && at9 != null && grids.Count > 0 && grids[0].Count < full9 && reader.Goes()) thin9.Add("第 " + (pages + 1) + " 页只有 " + (grids[0].Count - 1) + " 行");
                    if (!turned && came9 && again9++ < 2) continue;       // on some sites the first step forward leads from the page without a number to page 1, which is the same one
                    if (!turned) { there = -1; break; }        // there is a next page, and it did not come
                    if (pages >= 60) there = -1;
                }
                if (thin9.Count > 0) Add(o, string.Join("，", thin9.Take(6)) + "，别的页有 " + (full9 - 1) + " 行，看看是不是本来就少"); if (total > 0) { sheets.Loose = false; sheets.Text = sheets.Exact = ""; if (name != null)
                    {
                        string whole = sheets.Fill("{表格}"), page9 = most < 2 && Web(front) && Regex.IsMatch(called.Groups[1].Value, "全文|正文|文字|文本|整[篇页]|网页|页面") && !Regex.IsMatch(name, "表|清单|列表|table|list|数据", RegexOptions.IgnoreCase) ? reader.Whole(400000) : null; if (page9 != null && page9.Length > 600 && page9.Length > whole.Length * 4)       // the text was asked for, and the table is only a small part of it
                        { page9 = page9.Replace("\r\n", "\n").Replace('\r', '\n').Trim('\n'); sheets.Name(name, page9.Replace("\n", "⏎")); sheets.Text = Regex.Replace(page9, @"\n\s*\n+", "\n"); sheets.Link(name); Add(o, "整页文字 " + page9.Length + " 个字记成了 {" + name + "}，要里面的哪一项就写 data 从 {" + name + "} 中找出 …… 为 {名}"); }
                        else { sheets.Name(name, whole); sheets.Link(name); if (Web(front)) tabled[name] = front.Title; Add(o, "整张表记成了 {" + name + "}"); }
                    } string size = sheets.Short(there); note = "「" + from + "」读了 " + pages + " 页，" + sheets.About(); Notes.Add(note); Add(o, "读了 " + pages + " 页，" + size + (there == 0 ? "，要统计就用 data" : "") + (there != 0 || folder != null ? "" : every.IsMatch(want) || most > 1 ? "" : "。如果还有下一页，用 read 全部页") + Fewer(most, front)); return; }
            }
            string all = reader.Whole(1500000); bool cut = all != null && all.Length >= 1500000; if (all == null || all.Trim().Length < 2)
            {
                Func<IEnumerable<Item>, List<string>> says = list2 => list2.Where(i => i.Kind != "按钮" && i.Kind != "菜单项" && !i.Password).Select(i => i.Value.Trim().Length > 0 && Key(i.Value) != Key(i.Name) ? Bald(i.Name) + "：" + Bald(i.Value) : Bald(i.Name)).Where(x => Regex.IsMatch(x, @"\w")).Distinct().ToList();
                var shown = says(reader.Read(1200).Items); var more = says(reader.Away(front, Web(front))).Except(shown).ToList(); if (shown.Count == 0) throw new Miss("这个窗口读不到文字，看着画面来");
                note = "「" + from + "」这一屏：" + Yanzi.Scene.Cut(string.Join(" / ", shown), 1500) + (more.Count > 0 ? "；再往下还有：" + Yanzi.Scene.Cut(string.Join(" / ", more), 1200) : ""); Notes.RemoveAll(n => n == note); Notes.Add(note); if (want.Length > 0) unread = new[] { string.Join("\n", shown.Concat(more)), want }; Add(o, "这个窗口没有全文，只记下了看得到的文字，见「记下的内容」"); return;
            }
            int filled = 0, read1 = 1; bool stuck = false; if (Web(front) && most > 1) all = Leaf(all, most, ref filled, out read1, out stuck); else if (Web(front) && all.Length < 200000) all = reader.Full(all, out filled); if (most > 1) { from += "（前 " + read1 + " 页" + (stuck ? "，后面的没有读到" : read1 < most ? "，再往后没有看到「下一页」" : "") + "）"; Add(o, stuck ? "只读到前 " + read1 + " 页，下一页没有出来" : "读了 " + read1 + " 页" + (read1 < most ? "，再往后没有看到「下一页」" : "")); if (stuck || read1 < most && most < 60) o.Break = true; } if (filled > 0) Add(o, "页面上截短的 " + filled + " 个名字已经补全"); string exact = all.Replace("\r\n", "\n").Replace('\r', '\n').Trim('\n'); all = Regex.Replace(exact, @"\n\s*\n+", "\n").Trim('\n', ' '); sheets.Text = all; sheets.Exact = cut ? "" : exact;
            if (name != null && want.Length == 0) { if (exact.Length > 200000) throw new Miss("太长了，有 " + exact.Length + " 个字，不能整篇记下。在原来的窗口 key ctrl+a ctrl+c，到新窗口 key ctrl+v"); sheets.Name(name, exact.Replace("\n", "⏎")); Add(o, "全文 " + exact.Length + " 个字记成了 {" + name + "}，原样写出来就是 type {" + name + "}"); }
            var rows = Sheets.Parse(all, out list); sheets.Loose = rows == null && !cut; if ((rows == null || list) && !Web(front) && !cut) { var told6 = sheets.Described6(all); if (told6 != null) { rows = told6; list = false; sheets.Loose = false; Add(o, "按目标说的，每行是 " + string.Join("、", told6[0])); } } if (rows != null) { sheets.Add(from, rows, list, out total, !Web(front)); if (name != null && want.Length == 0) sheets.Link(name); sheets.Short(cut ? -1 : 0); }
            string cards = null; if ((rows == null || list) && !cut) { var each = Sheets.Blocks(exact) ?? Sheets.Shelf(exact); if (each == null && Web(front) && (each = Sheets.Feed(exact)) != null) { int n; sheets.Add(from, each, false, out n, false); sheets.Loose = false; string posts = sheets.Posts(each, want, name); if (posts != null) { note = "「" + from + "」里共 " + n + " 条，" + posts; Notes.RemoveAll(x => x == note); Notes.Add(note); Add(o, "读了 " + n + " 条，" + posts); return; } cards = "。里面的 " + n + " 条读成了表格，列：标题、作者、点赞，要挑、要排、要统计就用 data"; if (name != null && want.Length == 0) sheets.Link(name); each = null; } if (each != null) { int n; sheets.Add(from, each, false, out n, !Web(front)); sheets.Nameless(); if (name != null && want.Length == 0) sheets.Link(name); sheets.Loose = false; cards = "。里面一项一项的内容读成了表格 " + n + " 行，列：" + string.Join("、", each[0]) + "，要查、要统计就用 data"; } }
            if (rows != null && !list) note = "「" + from + "」" + sheets.About(); else if (all.Length <= 1500) note = "「" + from + "」全文：" + all.Replace("\n", "⏎"); else if (Swift && name != null && want.Length == 0) { note = "「" + from + "」的全文 " + exact.Length + " 个字记成了 {" + name + "}"; later = new[] { all, want, note }; } else { unread = new[] { all, want }; note = "「" + from + "」里：" + (Answer() ?? Yanzi.Scene.Cut(all, 1200)); } if (all.Length <= 1500 && (rows == null || list) && want.Length > 0) unread = new[] { all, want }; if (name != null && want.Length > 0) { if (unread != null) Answer(); if (sheets.Got.Count > 0) { sheets.Alias(name); Add(o, "{" + name + "} 是「" + Yanzi.Scene.Cut(sheets.Got[""], 120) + "」"); } }
            Notes.RemoveAll(n => n == note); Notes.Add(note); while (Notes.Count > 1 && Notes.Sum(n => n.Length) > 9000) Notes.RemoveAt(0); Add(o, rows != null && !list ? cut ? "太长了，只读到表格的前 " + total + " 行，后面还有" : "读到表格 " + total + " 行，要统计就用 data" + sheets.Twin() : "读完了，见「记下的内容」" + (list ? "；要和另一份对比，两份都 read 之后用 data compare" : "") + cards + Fewer(most, front));
        }

        /// <summary>The goal speaks of the first three pages, and only one was read.</summary>
        string Fewer(int most, Win front) { int want = Paged(Goal); if (most == 1 && want < 2 && Web(front) && reader.Goes()) return "。这个网页还有下一页，后面的也要就写 read 全部页"; return most == 1 && want > 1 && Web(front) ? "。目标说的是" + (want < 60 ? "前 " + want + " 页" : "全部页") + "，这里只读了现在这一页；read " + (want < 60 ? "前 " + want + " 页" : "全部页") + " 会自己往后翻，一次读完" : ""; }

        /// <summary>The text of this page and of the ones behind it. stuck: there is a next page, but it did not come.</summary>
        string Leaf(string first, int most, ref int filled, out int read1, out bool stuck)
        {
            int f; var leaves = new List<string> { first.Length < 200000 ? reader.Full(first, out f) : first }; string last = first; stuck = false; long s = Clock.Ms; int twice9 = 0;
            while (leaves.Count < Math.Min(most, 30))
            {
                if (Clock.Ms - s > 45000) { stuck = true; break; } string at9 = Address(); if (!reader.Next()) break; string next = null, before = null; long since9 = 0; Nap.Fixed(120);
                for (long t = Clock.Ms; next == null && Clock.Ms - t < 9000; Nap.For(90)) { string now = reader.Whole(1500000); if (now == null || now.Trim().Length < 2 || now == last) { before = null; if (now == last && at9 != null && twice9 < 2) { if (since9 == 0) { string to9 = Address(); if (to9 != null && to9 != at9) since9 = Clock.Ms; } else if (Clock.Ms - since9 > 900 && Loaded(1500)) { twice9++; since9 = 0; at9 = Address(); if (!reader.Next()) break; t = Clock.Ms; } } continue; } if (now == before && Loaded(1500)) next = reader.Whole(1500000); before = now; }
                if (next == null) { stuck = true; break; } for (long t = Clock.Ms, t9 = t; next.Length < leaves.Max(x => x.Length) * 7 / 10 && Clock.Ms - t < 1500 && Clock.Ms - t9 < 8000; ) { Nap.For(150); string more9 = reader.Whole(1500000); if (more9 != null && more9.Length > next.Length) { next = more9; t = Clock.Ms; } }       // much shorter than the pages before: perhaps not all there yet
                last = next; leaves.Add(next.Length < 200000 ? reader.Full(next, out f) : next);
            }
            read1 = leaves.Count; return string.Join("\n", leaves);
        }

        /// <summary>Looks for a file through all the folders below one, and keeps the full paths. Null when there is none.</summary>
        string Sought(string root, string name)
        {
            bool all; var hits = Folder.Find(root, name, out all); if (hits.Count == 0) { if (!all) throw new Miss("「" + root + "」里东西太多，没有找完，还没看到「" + name + "」。换一个更靠里的文件夹再找"); return null; } sheets.Keep(string.Join("⏎", hits)); sheets.Got["路径"] = sheets.Got[""]; sheets.Got["名称"] = string.Join("、", hits.Select(Path.GetFileName)); sheets.Got["文件夹"] = string.Join("、", hits.Select(Path.GetDirectoryName).Distinct()); foreach (var h in hits.Take(50)) sheets.Said.Add(h);
            bool own = hits.All(h => string.Equals(Path.GetFileName(h), name.Trim(), StringComparison.OrdinalIgnoreCase)); return "在「" + root + "」里一层层找过，" + (own || name.IndexOfAny(new[] { '*', '?' }) >= 0 ? "" : "没有正好叫「" + name + "」的，名字里带它的") + "有 " + hits.Count + " 个：" + string.Join("；", hits.Take(12)) + (hits.Count > 12 ? "；……" : "") + (all ? "" : "（没有找完，可能还有）") + "。{结果} 就是" + (hits.Count == 1 ? "这个完整路径" : "这些完整路径，一行一个") + "，{结果.文件夹} 是它在的文件夹";
        }

        /// <summary>Something is being typed into the search box of a folder window: the program looks for it as well, so the answer does not hang on what the window lists.</summary>
        void Seek(string text, string root, Outcome o) { if (root == null || text.Trim().Length < 2 || Regex.IsMatch(text, @"[:：<>|⏎]")) return; string told = Sought(root, text.Trim()); if (told == null) return; Notes.Add(told); Add(o, told); }
        static readonly Regex searching = new Regex(@"搜索|\bsearch\b", RegexOptions.IgnoreCase);

        static readonly Regex naming = new Regex(@"^(.*\S)\s*[，,；;]?\s*(?:把)?(?:结果)?(?:记?为|记作|记成|存为|存成|存到|作为|叫做?|得到|\bas\b)\s*\{\s*([^{}]{1,24}?)\s*\}\s*$", RegexOptions.IgnoreCase | RegexOptions.Singleline);       // data sum 金额 为 {总数}
        static readonly Regex drawing = new Regex(@"^(?:从|在|对|由|用|\bfrom\b|\bin\b)?\s*\{\s*([^{}]{1,24}?)\s*\}\s*(?:里面?|之?中|内)?\s*[，,]?\s*(?:提取出?|挑出|找出|找到|取出|抽取|选出|摘出|读出|查出|得到|截取|取|找|查|\bextract\b|\bfind\b|\bget\b|\bpick\b)\s*(\S.*?)(?:\s*[，,]?\s*(?:结果)?(?:记?为|记作|记成|存为|存成|作为|叫做?|\bas\b|->|→)\s*\{\s*([^{}]{1,24}?)\s*\})?\s*$", RegexOptions.IgnoreCase | RegexOptions.Singleline);

        static readonly Regex twofold = new Regex(@"^\s*(?:compare|diff)\s+(?<a>[「""“]?[A-Za-z]:\\[^「」""“”<>|*?{}]+?[」""”]?|\{[^{}]{1,24}\})\s*(?:和|与|跟|->|vs\.?|[，,、])?\s*(?<b>[「""“]?[A-Za-z]:\\[^「」""“”<>|*?{}]+?[」""”]?|\{[^{}]{1,24}\})\s*(?:(?:结果)?(?:存?为|记为|记作|叫做?|得到|\bas\b|->|→)\s*\{\s*(?<to>[^{}]{1,24}?)\s*\})?\s*$", RegexOptions.IgnoreCase);
        string Dir(string of) { string p = of.Trim(' ', '「', '」', '"', '“', '”'); if (p.StartsWith("{", StringComparison.Ordinal)) p = (sheets.Held(p.Trim('{', '}', ' ')) ?? "").Trim(); return p.Length > 3 && p.IndexOfAny(new[] { '\n', '⏎' }) < 0 && p.IndexOfAny(Path.GetInvalidPathChars()) < 0 && Regex.IsMatch(p, @"^[A-Za-z]:\\") && Directory.Exists(p) ? p.TrimEnd('\\') : null; }

        /// <summary>data compare C:\甲 C:\乙 为 {丙}: which files only one of two folders has.</summary>
        bool Folders(string asks, Outcome o)
        {
            var m = twofold.Match(asks); if (!m.Success) return false; string x = Dir(m.Groups["a"].Value), y = Dir(m.Groups["b"].Value); if (x == null || y == null) { foreach (var g in new[] { m.Groups["a"].Value, m.Groups["b"].Value }) if (g[0] != '{' && Dir(g) == null) throw new Miss("没有这个文件夹：" + g); return (x == null) != (y == null) && Listing(m, x, y, asks, o); }
            string na = Path.GetFileName(x), nb = Path.GetFileName(y); if (string.Equals(na, nb, StringComparison.OrdinalIgnoreCase)) { na = Path.GetFileName(Path.GetDirectoryName(x)) + "\\" + na; nb = Path.GetFileName(Path.GetDirectoryName(y)) + "\\" + nb; }
            string said = Differed6(x, y, na, nb); if (m.Groups["to"].Success) { sheets.Alias(m.Groups["to"].Value); said += "。写出来：{" + m.Groups["to"].Value + "." + nb + "} 是只有「" + nb + "」里才有的，{" + m.Groups["to"].Value + "." + na + "} 是只有「" + na + "」里才有的"; } Notes.Add("data " + asks + " → " + said); Add(o, said); return true;
        }

        /// <summary>The names on both sides, and of those that both have, which are not the same inside.</summary>
        string Differed6(string x, string y, string na, string nb)
        {
            var l = Folder.List(x, false).Skip(1).Select(r => r[0]).ToList(); var r6 = Folder.List(y, false).Skip(1).Select(r => r[0]).ToList(); string said = sheets.Differ(na, l, nb, r6, true); if (!sheets.Got.ContainsKey("甲") && !sheets.Got.ContainsKey("乙")) { sheets.Got["甲"] = sheets.Got[na]; sheets.Got["乙"] = sheets.Got[nb]; }
            var both = l.Where(f => r6.Contains(f, StringComparer.OrdinalIgnoreCase) && File.Exists(Path.Combine(x, f)) && File.Exists(Path.Combine(y, f))).ToList(); long much = 0; var other = new List<string>(); bool all6 = true; foreach (var f in both) { var p = new FileInfo(Path.Combine(x, f)); var q = new FileInfo(Path.Combine(y, f)); if (p.Length != q.Length) { other.Add(f); continue; } if ((much += p.Length) > 80000000) { all6 = false; break; } try { if (!File.ReadAllBytes(p.FullName).SequenceEqual(File.ReadAllBytes(q.FullName))) other.Add(f); } catch (IOException) { all6 = false; } catch (UnauthorizedAccessException) { all6 = false; } }
            if (all6) { said = said.Replace("（只比了文件名，没有比内容）", other.Count == 0 ? "，内容也都一样" : "，其中内容不一样的有 " + other.Count + " 个：" + string.Join("、", other.Take(40))); sheets.Got["不同"] = string.Join(sheets.Got[""].Contains("⏎") ? "⏎" : "、", other); said += sheets.Changes6(na, nb, r6.Except(l, StringComparer.OrdinalIgnoreCase).ToList(), l.Except(r6, StringComparer.OrdinalIgnoreCase).ToList(), other); } return said;
        }

        /// <summary>data compare C:\照片 {表.原名} 为 {缺}: the files of a folder against the names in a list.</summary>
        bool Listing(Match m, string x, string y, string asks, Outcome o)
        {
            string side = (x == null ? m.Groups["a"].Value : m.Groups["b"].Value).Trim('{', '}', ' '), dir = x ?? y; var want = sheets.Values(side); if (want == null || want.Count == 0) return false; if (!Spoken(Path.Combine(dir, "x"))) throw new Miss("目标里没有说到「" + dir + "」。真要读它，先 open 文件资源管理器 " + dir + " 看一眼");
            int turned; var there = Known1(dir, Folder.List(dir, false).Skip(1).Select(r => r[0]).ToList(), want, out turned); if (!want.Any(v => Regex.IsMatch(v, @"\.[A-Za-z]\w{0,4}$"))) there = there.Select(Path.GetFileNameWithoutExtension).ToList(); want = want.Select(v => Regex.IsMatch(v, @"^[A-Za-z]:\\") ? Path.GetFileName(v) : v).ToList();
            string name = Path.GetFileName(dir), one = x != null ? name : side, two = x != null ? side : name; string said = sheets.Differ(one, x != null ? there : want, two, x != null ? want : there, true); sheets.Got["甲"] = sheets.Got[one]; sheets.Got["乙"] = sheets.Got[two]; var both = want.Where(v => there.Contains(v, StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); sheets.Got["都有"] = string.Join(sheets.Got[""].Contains("⏎") ? "⏎" : "、", both);
            string to = m.Groups["to"].Success ? m.Groups["to"].Value : null; if (to != null) sheets.Alias(to); string k = to ?? "结果"; said += "。写出来：{" + k + ".乙} 是只有「" + two + "」里才有的，{" + k + ".甲} 是只有「" + one + "」里才有的，{" + k + ".都有} 是两边都有的" + (turned > 0 ? "。有 " + turned + " 个文件刚改过名，是按原来的名字比的" : ""); Notes.Add("data " + asks + " → " + said); Add(o, said); return true;
        }

        static readonly Regex paged1 = new Regex(@"(?:[/?&]|^)(?:page|pageno|pagenum|paged|pg|p)(?:[/=_-])(\d{1,2})(?=\D|$)", RegexOptions.IgnoreCase);
        /// <summary>"The first three pages" begins on the first one, wherever the browser stands.</summary>
        void Front1(Outcome o)
        {
            var m = paged1.Match(Address() ?? ""); int at, n = 0; if (!m.Success || !int.TryParse(m.Groups[1].Value, out at)) return;
            for (; at > 1 && at <= 40; at--)
            {
                string was = reader.Whole(1500000), before = null; bool back1 = false; for (long t = Clock.Ms; !(back1 = reader.Back()) && n > 0 && Clock.Ms - t < 2500; ) Nap.For(200); if (!back1) break; n++; bool came1 = false; Nap.Fixed(120); for (long t = Clock.Ms; !came1 && Clock.Ms - t < 9000; Nap.For(90)) { string now = reader.Whole(1500000); if (now == null || now.Trim().Length < 2 || now == was) { before = null; continue; } came1 = now == before && Loaded(1500); before = now; } if (!came1) break;
            }
            string here1 = null; int on1 = 1; for (long t = Clock.Ms; ; Nap.For(150)) { here1 = Address() ?? ""; m = paged1.Match(here1); on1 = m.Success ? int.Parse(m.Groups[1].Value) : 1; if (on1 <= 1 || Clock.Ms - t > 1500) break; }
            if (on1 > 1 && (n > 0 || reader.Goes())) throw new Miss("要从第 1 页读起，可是现在停在第 " + on1 + " 页，没能翻回去。先 open Edge " + here1.Substring(0, m.Groups[1].Index) + "1" + here1.Substring(m.Groups[1].Index + m.Groups[1].Length) + "，再 read");       // reading on from here would pass for the first pages
            if (n > 0) Add(o, "先翻回到第 1 页");
        }

        /// <summary>What stands behind "Status:" in a text, when that label with its colon is there once and no more. Nothing a model has to look for.</summary>
        static string Labelled(string text, string want)
        {
            string w = want.Trim(' ', '「', '」', '"', ':', '：'); if (w.Length < 2 || w.Length > 30) return null; var lines = text.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); var hits = new List<string>();
            for (int i = 0; i < lines.Count; i++)
            {
                var m = Regex.Match(lines[i], "^" + Regex.Escape(w) + @"\s*[:：]\s*(.*)$", RegexOptions.IgnoreCase); if (!m.Success) continue; string v = m.Groups[1].Value.Trim(); if (v.Length == 0 && i + 1 < lines.Count) v = lines[i + 1]; hits.Add(v);
            }
            return hits.Count == 1 && hits[0].Length > 0 && hits[0].Length <= 120 && !Regex.IsMatch(hits[0], "[:：]$") ? hits[0] : null;
        }

        readonly Dictionary<string, string> tabled = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);       // names that hold only the table of a web page, and that page

        /// <summary>data 从 {甲} 中提取 最新的版本号 为 {乙}: one thing out of a text that was kept, found by the large model and handed on as it stands there.</summary>
        void Draw(string of, string want, string name, Outcome o)
        {
            var row9 = Regex.Match(want, @"^(?<x>\S.{0,40}?)\s*(?:的|所在的?|对应的?)?\s*(?:那|这|所在|对应|整)(?:一|个)?(?:行|条|项)$"); if (row9.Success) { string r9 = sheets.Row9(of, row9.Groups["x"].Value); if (r9 != null) { if (name != null) { sheets.Call6(name, "rows"); r9 += "。这个结果也叫 {" + name + "}"; } Notes.Add("{" + of + "} 里「" + row9.Groups["x"].Value + "」那一行：" + r9); Add(o, r9); return; } }
            string text = sheets.Held(of) ?? (Regex.IsMatch(of, "^(全文|正文|文本|网页|文档|内容|text)$", RegexOptions.IgnoreCase) && sheets.Text.Length > 0 ? sheets.Text : null); if (text == null) throw new Miss("还没有取过「" + of + "」，先 read 全文 为 {" + of + "}"); if (want.Length == 0) throw new Miss("要找什么没有写"); bool plain; var table = Sheets.Parse(text, out plain); var on1 = Windows.Describe(Native.GetForegroundWindow()); string from1; if (table == null && tabled.TryGetValue(of, out from1) && Web(on1) && on1.Title == from1) { string page = reader.Whole(1500000); if (page != null && page.Length > 40) text = page; }       /* rows of different length: ask the page they came from */ if (table != null && !plain && table.Count > 2 && !table[0].Any(h => h.Trim().Length > 1 && want.IndexOf(h.Trim(), StringComparison.OrdinalIgnoreCase) >= 0) && Web(Windows.Describe(Native.GetForegroundWindow()))) { string page = reader.Whole(1500000); if (page != null && page.Length > 40) { text = page; table = null; } }       /* no column is asked for: it stands somewhere else on the page */ if (table != null && !plain && table.Count > 1) { string one = Sheets.Cross(table, want); if (one != null) { sheets.Keep(one); sheets.Said.Add(one); if (name != null) sheets.Alias(name); Notes.Add("{" + of + "} 里的「" + Yanzi.Scene.Cut(want, 80) + "」是 " + one); Add(o, "是「" + Yanzi.Scene.Cut(one, 200) + "」，写出来就是 type {" + (name ?? "结果") + "}"); return; } }       /* a row and a column are named: no model has to look */ if (table != null && !plain && table.Count > 2) throw new Miss("{" + of + "} 是一张表，列有 " + string.Join("、", table[0]) + "，要精确地问：data rows where 列 > 100，data max 列，data sum 列 by 另一列");
            var rec9 = name == null || Think == null || text.Length > 60000 ? Match.Empty : Regex.Match(want, @"^(?:(?<of>[^、，,。]{1,40}?)\s*的\s*)?(?<cols>[^\s的、，,。（）()\d]{1,10}(?:\s*(?:[、，,]|和|与|以及)\s*[^\s的、，,。（）()\d]{1,10}){1,9})$"); if (rec9.Success)       // 许怀瑾 的 公司、电话、邮箱: several things at once are a row, so that each has a name of its own
            { try { only8 = rec9.Groups["of"].Value; Glean(new Act { Verb = "glean", Text = Regex.Replace(rec9.Groups["cols"].Value, @"\s*(?:[、，]|和|与|以及)\s*", ",") + " from {" + of + "} 为 {" + name + "}", Raw = "extract" }, o); return; } catch (Miss) { if (unseen8) throw; } finally { only8 = ""; } }
            string link1 = Regex.IsMatch(want, "^(?:里面?的?|其中的?|那个|唯一的?|完整的?)*(?:网址|链接|网页地址|URL|link|网址链接)(?:地址)?$", RegexOptions.IgnoreCase) ? Address1(text) : null; if (link1 != null) { sheets.Keep(link1); sheets.Said.Add(link1); if (name != null) sheets.Alias(name); Notes.Add("{" + of + "} 里的网址是 " + link1); Add(o, "是「" + link1 + "」，写出来就是 type {" + (name ?? "结果") + "}"); return; }
            var sort1 = sorts.Match(want); if (sort1.Success && (Pilot.several.IsMatch(want) || Pilot.several.IsMatch(Goal)))       // every address in a text: nothing a model has to look for
            {
                string k1 = sort1.Groups["k"].Value; var re = Regex.IsMatch(k1, "手机") ? new Regex(@"(?<!\d)1[3-9]\d{9}(?!\d)") : Regex.IsMatch(k1, "邮|mail", RegexOptions.IgnoreCase) ? new Regex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)*\.[A-Za-z]{2,}") : address1;
                var l1 = re.Matches(text).Cast<Match>().Select(x => x.Value.TrimEnd('.', ',', ';', ':')).ToList(); int whole1 = l1.Count; if (Regex.IsMatch(want + Goal, "去重|去掉重复|不重复|不要重复|重复的(?:只|去)|unique|distinct|duplicate", RegexOptions.IgnoreCase)) l1 = l1.GroupBy(x => x.ToLowerInvariant()).Select(g => g.First()).ToList();
                if (l1.Count > 0) { sheets.Keep(string.Join("⏎", l1)); foreach (var x in l1) sheets.Said.Add(x); if (name != null) sheets.Alias(name); string told1 = l1.Count + " 个" + (whole1 > l1.Count ? "（去掉了 " + (whole1 - l1.Count) + " 个重复的）" : "") + "：" + Yanzi.Scene.Cut(string.Join("；", l1), 600); Notes.Add("{" + of + "} 里的" + k1 + "有 " + told1); Add(o, told1 + "。一行一个，写出来就是 type {" + (name ?? "结果") + "}"); return; }
            }
            string mark1 = Labelled(text, want); if (mark1 != null) { sheets.Keep(mark1); sheets.Said.Add(mark1); if (name != null) sheets.Alias(name); Notes.Add("{" + of + "} 里的「" + Yanzi.Scene.Cut(want, 80) + "」是 " + mark1); Add(o, "是「" + mark1 + "」，写出来就是 type {" + (name ?? "结果") + "}"); return; }
            sheets.Got.Clear(); unread = new[] { text, want }; string said = Answer(); if (said == null || sheets.Got.Count == 0) throw new Miss("{" + of + "} 里没有找到「" + Yanzi.Scene.Cut(want, 80) + "」"); Notes.Add("{" + of + "} 里的「" + Yanzi.Scene.Cut(want, 80) + "」：" + Yanzi.Scene.Cut(said, 600)); if (name != null) sheets.Alias(name); Add(o, "是「" + Yanzi.Scene.Cut(sheets.Got[""], 200) + "」，写出来就是 type {" + (name ?? "结果") + "}");
        }

        static readonly Regex sorts = new Regex(@"^(?:里面?的?|其中的?|文中的?|全部的?|所有的?|每一?个的?|各个的?|每条的?|出现过?的?|提到的?)*(?<k>(?:电子)?(?:邮箱|邮件)(?:的?地址)?|e-?mails?(?:\s*address(?:es)?)?|手机号码?|网址|链接|URLs?)(?:地址)?(?:[\s，,、。；;：:]|并且?|且|然后|再|都|去重(?:复|后)?|去掉重复的?|不重复的?|不要重复|每行一个|一行一个|按出现的?(?:先后)?顺序|列表|清单|列出来?)*$", RegexOptions.IgnoreCase);
        static readonly Regex keeping = new Regex(@"^(.*?)\s*(?:记为|记成|记作|存为|存成|作为|叫做?|得到|为|是|=|→|->)?\s*\{\s*([^{}.:：]{1,24}?)\s*\}$");       // read 全文 为 {甲}
        string[] unread;        // the last text that was read, and what was to be found in it

        /// <summary>What was asked of the last text. The first line is the bare answer, and {结果} stands for it from then on.</summary>
        string Answer()
        {
            string all1 = Regex.Replace(unread[0], @"\s+", ""); bool many1 = Pilot.Many(unread[1]); string said = Digest(unread[0], unread[1]); unread = null; if (said == null) return null;
            if (many1) { var each = said.Split(new[] { " / " }, StringSplitOptions.None).Select(x => x.Trim().Trim('*', '`', '「', '」').Trim()).Where(x => x.Length > 0).ToList(); if (each.Count > 1 && each.All(x => all1.Contains(Regex.Replace(x, @"\s+", "")))) { sheets.Keep(string.Join("⏎", each)); foreach (var x in each) sheets.Said.Add(x); return said; } }       // several were asked for: all of them, one in each line
            string bare = said.Split(new[] { " / " }, StringSplitOptions.None)[0].Trim().Trim('*', '`', '「', '」').Trim(); if (bare.Length > 0 && bare != "无") { sheets.Keep(bare); sheets.Said.Add(bare); } return said;
        }

        static readonly Regex headline = new Regex(@"^(?:(?:这个|该)?(?:网页|页面|正文|文章|页)?(?:上|里|中)?的?)(?:大标题|主标题|一级标题|标题文字|H1)(?:的?(?:文字|内容|文本))?$", RegexOptions.IgnoreCase);

        static readonly Regex converted = new Regex(@"^(?:(?:转换自|转换成|转换为|Convert(?:s)? from|Converts? into)\s+(?<v>-?[\d.,]+(?:E[+-]?\d+)?)\s+(?<u>\S.*)|从\s*(?<v>-?[\d.,]+(?:E[+-]?\d+)?)\s*(?<u>\S.*?)\s*转换)$", RegexOptions.IgnoreCase);

        /// <summary>What the programmer view of the calculator shows for each base: 十六进制 4 E886.</summary>
        static readonly Regex bases = new Regex(@"^(十六进制|十进制|八进制|二进制|HEX|DEC|OCT|BIN)\s+([0-9A-F](?:[0-9A-F ,]*[0-9A-F])?)$", RegexOptions.IgnoreCase);

        /// <summary>A value that stands inside a longer line, behind its label: 系统  事件数: 51,971 (!) 可用的新事件. null when there is none, or more than one.</summary>
        static string Within(string what, List<Item> items)
        {
            string want = Bald(what.Trim(' ', '「', '」', '"')); if (Key(want).Length < 2) return null; var based = items.Select(i => bases.Match(Bald(i.Name))).FirstOrDefault(m => m.Success && want.IndexOf(m.Groups[1].Value, StringComparison.OrdinalIgnoreCase) >= 0); if (based != null) return Regex.Replace(based.Groups[2].Value, @"[\s,]", "");
            const string count = "(?:总数量|总数目|总数|数量|个数|数目|数)"; if (want.IndexOf('的') > 0 && want.Length - want.LastIndexOf('的') > 2) want = want.Substring(want.LastIndexOf('的') + 1); var stem = Regex.Match(want, "^(.{1,12}?)" + count + "$");       // 事件总数 is 事件数
            var label = new Regex(@"(?:^|[\s|，,；;])" + (stem.Success ? Regex.Escape(stem.Groups[1].Value) + count : Regex.Escape(want)) + @"\s*[:：]\s*(\S.*?)(?=\s*[(（|；;，]|\s{2,}|$)", RegexOptions.IgnoreCase);
            var found = items.Where(i => !i.Password && i.Name.Length < 400).Select(i => label.Match(Regex.Replace(i.Name, @"[\r\n]+", "  "))).Where(m => m.Success).Select(m => m.Groups[1].Value.Trim()).Distinct().ToList(); if (found.Count != 1) return null;
            return Regex.IsMatch(found[0], @"^\d{1,3}(,\d{3})+$") ? found[0].Replace(",", "") : found[0];
        }

        /// <summary>Some programs list a row and what stands in it one by one. Each of those belongs to the column it stands under.</summary>
        /// <summary>Is there a column of this name? A list that is still being filled, or too busy to answer, says nothing about its columns yet.</summary>
        static bool Headed(string name)
        {
            IntPtr w = Native.GetForegroundWindow(); bool console = Windows.Describe(w).App == "mmc";       // there the list comes a moment after its place in the tree was chosen
            for (long t = Clock.Ms; ; Nap.For(90)) { var heads = Rows.Heads(w); if (heads.Any(h => Key(h) == Key(name))) return true; if (heads.Count > 0 || !console && Rows.In(w, true).Count == 0 || Clock.Ms - t > 2000) return false; }
        }

        /// <summary>What was asked for is not the name of anything but stands in a cell: says in which row and under which heading, and keeps it.</summary>
        string Holding(string want, List<Item> seen)
        {
            string key = Key(want); if (key.Length == 0) return null; foreach (var i in seen) Under(i, seen);
            var held = seen.Where(i => i.Cells != null && i.Heads != null).SelectMany(i => i.Cells.Select((x, c) => new { i, c, x })).Where(x => x.c > 0 && x.c < x.i.Heads.Length && Key(x.x) == key).ToList(); if (held.Count == 0) return null;
            string v = held[0].x.Trim(), of = Yanzi.Scene.Cut(v, 60); sheets.Take(of, v, null, null); string at = "「" + of + "」是" + string.Join("、", held.Take(3).Select(x => "「" + Bald(x.i.Name) + "」的「" + x.i.Heads[x.c] + "」")) + (held.Count > 3 ? "等 " + held.Count + " 处" : ""); Notes.RemoveAll(n => n == at); Notes.Add(at); return at;
        }

        static void Under(Item row, List<Item> seen)
        {
            if (row == null || row.Cells != null || row.Kind != "列表项" && row.Kind != "数据项") return; var heads = seen.Where(i => i.Kind == "列标题" && i.Name.Length > 0 && i.Box.Width > 4 && i.Box.Bottom <= row.Center.Y && i.Box.Right > row.Box.Left && i.Box.Left < row.Box.Right + 40).ToList(); if (heads.Count < 2) return;
            int y = heads.Max(h => h.Box.Top); heads = heads.Where(h => Math.Abs(h.Box.Top - y) < 12).OrderBy(h => h.Box.X).ToList(); if (heads.Count < 2) return;
            var cells = heads.Select(h => { var c = seen.FirstOrDefault(i => i != row && (i.Words || i.Kind == "输入框" || i.Kind == "数据项" || i.Kind == "链接") && i.Kind != "列标题" && i.Window == row.Window && i.Center.Y >= row.Box.Top && i.Center.Y <= row.Box.Bottom && i.Box.Left >= h.Box.Left - 8 && i.Box.Left < h.Box.Right - 4); return c == null ? "" : Bald(c.Value.Length > 0 ? c.Value : c.Name); }).ToArray();
            if (cells.Skip(1).All(c => c.Length == 0)) return; if (cells[0].Length == 0) cells[0] = Bald(row.Name); row.Heads = heads.Select(h => Bald(h.Name)).ToArray(); row.Cells = cells;
        }

        /// <summary>The text that belongs to a label: what the field holds, what follows the label, or what stands to its right or under it.</summary>
        string Beside(Item it, string asked, List<Item> seen)
        {
            if (it.Kind == "列标题")
            {
                var on = seen.Where(i => i.Cells != null && i.On).ToList(); int c = on.Count != 1 ? -1 : Array.FindIndex(on[0].Heads, h => Key(h) == Key(asked)); if (c >= 0) return on[0].Cells[c];
                throw new Miss("「" + asked + "」是列表里的一列，要写明哪一行：get 「那一行的名字」，再写 {那一行的名字." + asked + "}");
            }
            Under(it, seen); if (it.Cells != null) { var rest2 = it.Cells.Skip(it.Cells.Length > 1 ? 1 : 0).ToList(); if (rest2.Count(x => x.Trim().Length > 0) > 1) rest2.RemoveAll(x => Regex.IsMatch(Bald(x), @"^\d{1,3}%$")); return string.Join(" | ", rest2).Trim(' ', '|'); }       // the bar that shows how full a disk is says less than the words beside it
            if (it.Kind == "下拉框" && it.Value.Trim().Length == 0) { string set = reader.Chosen(it.Name); if (set.Length > 0 && Key(set) != Key(it.Name)) return set; }
            if (it.Password) throw new Miss("这是密码框，不能取"); if (it.Value.Trim().Length > 0 && Key(it.Value) != Key(it.Name)) return it.Value.Trim();
            if (it.Kind == "输入框" && !it.Words && it.Value.Trim().Length == 0 && Key(it.Name).Length > 0 && Key(it.Name) == Key(asked)) throw new Miss("「" + Bald(it.Name) + "」是输入框，读到的内容是空的。画面上看得到里面有字，就先 note 下来");       // what stands beside an empty field is something else
            if (Regex.IsMatch(asked.Trim(), @"^[-+]?\d[\d.,]*$") && At(asked.Trim(), Bald(it.Name))) return asked.Trim();
            var unit = seen.Where(i => !i.Password && i.Kind != "文档").Select(i => Regex.Match(Bald(i.Name), @"(?<![\d.,])(-?\d[\d.,]*)\s*" + Regex.Escape(asked.Trim()) + "$")).Where(m => m.Success).Select(m => m.Groups[1].Value).Distinct().ToList(); if (unit.Count == 1 && !Regex.IsMatch(asked, @"\d")) return unit[0];
            string name = Regex.Replace(it.Name, @"[\u200B-\u200F]", "").Trim(), rest = ""; int at = name.IndexOf(asked.Trim(), StringComparison.OrdinalIgnoreCase); if (at == 0 || at > 0 && " ,，;；|、。\t".IndexOf(name[at - 1]) >= 0) rest = name.Substring(at + asked.Trim().Length).Trim(); rest = Regex.Replace(rest, @"^\(&?\w\)", "").Trim().TrimStart(':', '：', '=', '-').Trim(); if (it.Kind == "链接" && rest.Length > 24) return name;       // a title with a colon in it is one thing, not a label and its value
            if (Regex.IsMatch(rest, @"\w"))
            {
                var more = seen.Where(i => i.Kind == "文字" && i.Window == it.Window && i.Box.Y >= it.Box.Bottom - 6 && i.Box.Y - it.Box.Bottom < Math.Max(12, it.Box.Height) && Math.Abs(i.Box.X - it.Box.X) < 8 && Regex.IsMatch(Bald(i.Name), @"^[-+]?[\d.,]+\s*\w{0,4}$")).OrderBy(i => i.Box.Y).FirstOrDefault(); return more == null ? rest : rest + " / " + Bald(more.Name);
            }
            if (Regex.IsMatch(name, @"\d") && Key(name) == Key(asked)) return name; Func<Item, string> says = i => { string v = Regex.Replace(i.Value.Trim().Length > 0 ? i.Value : i.Name, @"[\u200B-\u200F]", "").Trim(); return Regex.IsMatch(v, @"\w") ? v : ""; };
            var others = seen.Where(i => i.Box != it.Box && !i.Password && i.Kind != "文档" && i.Kind != "区域" && !i.Box.Contains(it.Box) && says(i).Length > 0).ToList(); int tall = Math.Max(8, it.Box.Height);
            var inside = it.Kind != "按钮" && it.Kind != "列表项" ? new List<string>() : others.Where(i => i.Words && i.Window == it.Window && it.Box.Contains(i.Center) && Key(says(i)) != Key(name)).OrderBy(i => i.Box.Y).ThenBy(i => i.Box.X).Select(says).ToList(); if (inside.Count > 0 && inside.Count < 4) return string.Join(" / ", inside);       // the new Settings: a label and its value are one thing to press
            Func<Item, bool> press = i => (i.Kind == "按钮" || i.Kind == "链接" || i.Kind == "菜单项") && i.Value.Trim().Length == 0;       // "copy" beside a heading is something to press, not what the heading stands for
            var right = others.Where(i => i.Box.X >= it.Box.X + 4 && i.Center.X > it.Center.X && i.Box.X >= it.Box.Right - tall && Math.Abs(i.Box.Y + i.Box.Height / 2 - it.Box.Y - it.Box.Height / 2) < Math.Max(tall, Math.Min(i.Box.Height, 3 * tall)) * 0.6).OrderBy(i => press(i) ? 1 : 0).ThenBy(i => i.Box.X).FirstOrDefault();
            var below = others.Where(i => i.Box.Y >= it.Box.Bottom - 6 && i.Box.X < it.Box.Right && i.Box.Right > it.Box.X).OrderBy(i => i.Box.Y).ThenBy(i => Math.Abs(i.Box.X - it.Box.X)).ToList(); var under = below.Where(i => i.Box.Y - it.Box.Bottom < 1.6 * tall).OrderBy(i => press(i) ? 1 : 0).FirstOrDefault();
            if (right == null || press(right))       // a heading: what stands under it are names with their values
            {
                Func<Item, string> pair = i => { var v = others.Where(x => !press(x) && !others.Any(b => press(b) && b.Box.Contains(x.Center) && !b.Box.Contains(i.Center)) && x.Box.X >= i.Box.Right - 4 && Math.Abs(x.Center.Y - i.Center.Y) < tall * 0.6).OrderBy(x => x.Box.X).FirstOrDefault(); return v == null ? null : says(i).TrimEnd(':', '：') + "：" + says(v); };
                var row = below.FirstOrDefault(i => i.Words && i.Box.Y - it.Box.Bottom < 4 * tall); if (row != null && pair(row) != null)
                {
                    var rows = new List<string>(); for (int k = 0; k < 10 && row != null; k++) { string p = pair(row); if (p == null) break; rows.Add(p); var last = row; row = others.Where(i => i.Words && i.Box.Y >= last.Box.Bottom - 6 && i.Box.Y - last.Box.Bottom < 1.6 * tall && Math.Abs(i.Box.X - last.Box.X) < 12).OrderBy(i => i.Box.Y).FirstOrDefault(); }
                    return string.Join(" / ", rows);
                }
                if (right != null && under != null && !press(under)) right = null;
            }
            if (right != null && right.Words && it.Words && !Regex.IsMatch(name, "[:：]$") && right.Box.X - it.Box.Right < it.Box.Height * 0.7 && Web(Windows.Describe(it.Window)))       // words in the middle of a sentence are no label: the whole line says more
                return Yanzi.Scene.Cut(string.Join(" ", others.Where(i => i.Words && Math.Abs(i.Center.Y - it.Center.Y) < tall * 0.6).Concat(new[] { it }).OrderBy(i => i.Box.X).Select(says).Where(x => x.Length > 0)), 240);
            if (right != null) return says(right); if (under == null || Regex.IsMatch(name, "[:：]$") && Regex.IsMatch(says(under), "[:：]$")) return ""; string all = says(under);       // what stands under a label may go on for a few lines
            for (int k = 0; k < 3; k++) { var last = under; under = others.Where(i => i.Box.Y >= last.Box.Bottom - 6 && i.Box.Y - last.Box.Bottom < 0.9 * tall && Math.Abs(i.Box.X - last.Box.X) < 2 * tall).OrderBy(i => i.Box.Y).FirstOrDefault(); if (under == null) break; all += " / " + says(under); } return all;
        }

        static string Bald(string s) { return Regex.Replace(s, @"[\u200B-\u200F\u202A-\u202E\u2066-\u2069]", "").Trim(); }

        /// <summary>"2026年5月" or "May 2026" as months counted from the year 0. -1 when it is neither.</summary>
        static int Months(string name)
        {
            name = Bald(name); var m = Regex.Match(name, @"^(\d{4})\s*年\s*(\d{1,2})\s*月$"); if (m.Success) return int.Parse(m.Groups[1].Value) * 12 + int.Parse(m.Groups[2].Value) - 1; DateTime d;
            return Regex.IsMatch(name, @"^[A-Za-z]{3,10},? \d{4}$") && DateTime.TryParse("1 " + name, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d) ? d.Year * 12 + d.Month - 1 : -1;
        }

        /// <summary>A date that is picked from a calendar which drops down: goes to the month, presses the day, and reads back what the field says.</summary>
        /// <summary>A calendar that already hangs open would only be closed by the next press on its field. Puts it away first.</summary>
        void Shut()
        {
            Func<bool> open = () => reader.Read(900).Items.Any(i => i.Kind == "按钮" && Months(i.Name) >= 0); if (!open()) return; Hand.Press("esc"); for (long t = Clock.Ms; Clock.Ms - t < 900 && open(); ) Nap.Till(40); eye.Settle(eye.Latest, 90, 80, 500);
        }

        bool Calendar(Point p, Item it, int year, int month, int date, Outcome o)
        {
            if (it != null) Hand.Click(p, false, 1, null); List<Item> seen = null; Item head = null; int want = year * 12 + month - 1; bool again8 = false;
            Action look = () => { seen = reader.Read(900).Items; head = seen.FirstOrDefault(i => i.Kind == "按钮" && Months(i.Name) >= 0); }; Func<bool> there = () =>       // it comes with a movement. A press that is too early goes past it, into whatever lies behind
            {
                for (long t = Clock.Ms; head == null && Clock.Ms - t < 1800; Nap.Till(40)) look(); if (head == null) return false;
                for (long t = Clock.Ms; Clock.Ms - t < 1200; ) { var was = head.Box; eye.Rest(60, 400); look(); if (head == null) return false; if (head.Box == was) break; } return true;
            };
            Action<Point> mine = q => { uint a, f, h; Native.GetWindowThreadProcessId(Top(q), out a); Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out f); Native.GetWindowThreadProcessId(head.Window, out h); if (a != f && a != h) Ours(Windows.Describe(Top(q))); };
            if (!there()) return false;
            for (int tries = 0; tries < 4 && Months(head.Name) != want; tries++)
            {
                int far = want - Months(head.Name); if (Math.Abs(far) > 240) { Hand.Press("esc"); throw new Miss("日历离 " + year + " 年太远，要一步步来"); }
                var turn = seen.Where(i => i.Kind == "按钮" && i != head && Math.Abs(i.Center.Y - head.Center.Y) < head.Box.Height && i.Box.X > head.Box.X).OrderBy(i => i.Box.X).ToList(); if (turn.Count < 2) return false; var go = far < 0 ? turn[0] : turn[1];
                mine(go.Center); IntPtr on = Top(go.Center); int had = Months(head.Name); Hand.Click(go.Center, false, 1, null); for (long u = Clock.Ms; head != null && Months(head.Name) == had && Clock.Ms - u < 700; Nap.Till(30)) look();       // the first press shows whether it does what it should
                if (head == null) { if (it == null || again8) return false; again8 = true; Hand.Click(p, false, 1, null); if (!there()) return false; continue; }
                if (Months(head.Name) != had) for (int k = 1; k < Math.Abs(far) && Top(go.Center) == on; k++) { Hand.Click(go.Center, false, 1, null); Nap.Fixed(40); } eye.Settle(eye.Latest, 250, 160, 1600); look(); if (head == null) return false;
            }
            if (Months(head.Name) != want) { Hand.Press("esc"); throw new Miss("日历没有翻到 " + year + " 年 " + month + " 月，停在 " + Bald(head.Name)); }
            var days = seen.Where(i => i.Kind != "文字" && Regex.IsMatch(Bald(i.Name), @"^([1-9]|[12]\d|3[01])$") && i.Box.Y >= head.Box.Bottom - 4 && i.Window == head.Window).GroupBy(i => i.Kind).OrderByDescending(g => g.Count()).Take(1).SelectMany(g => g).OrderBy(i => (i.Center.Y + 8) / 20).ThenBy(i => i.Box.X).ToList(); int first = days.FindIndex(i => Bald(i.Name) == "1"), at = first + date - 1; if (Environment.GetEnvironmentVariable("YANZI_TIMES") != null) Console.WriteLine("days: " + string.Join(" ", days.Select(i => Bald(i.Name) + "@" + i.Center.X + "," + i.Center.Y)) + " head " + head.Name);
            if (first < 0 || at >= days.Count || Bald(days[at].Name) != date.ToString()) { Hand.Press("esc"); throw new Miss("日历里没有找到 " + date + " 日"); }
            mine(days[at].Center); var mid = eye.Now(); Hand.Click(days[at].Center, false, 1, null); eye.Settle(mid, 300, 130, 1200); if (it == null) { Add(o, "在日历里选了 " + year + "-" + month + "-" + date); return true; } var now = reader.Read(900).Items.FirstOrDefault(i => i.Kind == it.Kind && i.Name == it.Name && Math.Abs(i.Box.Y - it.Box.Y) < 30); var got = now == null ? null : day.Match(Bald(now.Value));
            if (got != null && got.Success && (int.Parse(got.Groups[1].Value) != year || int.Parse(got.Groups[2].Value) != month || int.Parse(got.Groups[3].Value) != date)) throw new Miss("「" + it.Name + "」现在是 " + Bald(now.Value) + "，没有选对"); Add(o, now != null && now.Value.Length > 0 ? "现在是 " + Bald(now.Value) : "选了 " + year + "-" + month + "-" + date); return true;
        }

        static readonly Regex day = new Regex(@"^\s*(\d{4})\s*[-/.年]\s*(\d{1,2})\s*[-/.月]\s*(\d{1,2})\s*日?\s*$"), yes = new Regex("^(是|要|对|勾选?|选中|已选|打开|开|true|yes|on|1|✓|√)$", RegexOptions.IgnoreCase), no = new Regex("^(否|不|不要|不勾|不选|取消|关|未选|false|no|off|0)$", RegexOptions.IgnoreCase);

        /// <summary>A date field of a classic window. What it shows afterwards is read back.</summary>
        void Dates8(IntPtr field, string text, Outcome o)
        {
            var d = day.Match(text); DateTime want; try { want = new DateTime(int.Parse(d.Groups[1].Value), int.Parse(d.Groups[2].Value), int.Parse(d.Groups[3].Value)); } catch (ArgumentException) { throw new Miss("没有「" + text.Trim() + "」这一天"); }
            string no = Dated.Set(field, want); if (no != null) throw new Miss("日期框没有填对，它现在是「" + no + "」。这种框要一段一段填：点一下年，type 四位年份，key right，再 type 月，key right，再 type 日"); Add(o, "日期框里现在是 " + want.ToString("yyyy-MM-dd"));
        }

        /// <summary>Fields that are not simply typed into: lists to choose from, boxes to tick, and dates made of three small parts.</summary>
        bool Choose(Point p, string text, Frame before, Outcome o)
        {
            if (day.IsMatch(text)) { IntPtr on8 = Dated.At(p); if (on8 == IntPtr.Zero && aimed != null && aimed.Kind == "文字") on8 = Dated.Of(aimed.Box); if (on8 != IntPtr.Zero) { Dates8(on8, text, o); return true; } }
            var items = reader.Read(1200).Items; var it = items.Where(i => !i.Words && i.Kind != "文档" && i.Box.Contains(p)).OrderBy(i => i.Box.Width * i.Box.Height).FirstOrDefault(); if (it == null) return false;
            if (it.Kind == "文字" || it.Kind == "列表项") { int low8 = Math.Max(it.Box.Height, 12) * 4; var round8 = items.Where(i => i.Kind == "下拉框" && i.Box.Contains(p) && i.Box.Height <= low8).OrderBy(i => (long)i.Box.Width * i.Box.Height).FirstOrDefault(); if (round8 != null) it = round8; }       // the words a list shows lie on top of it
            if (it.Kind == "复选框" || it.Kind == "单选")
            {
                bool on = yes.IsMatch(text.Trim()) || Key(text) == Key(it.Name); if (!on && !no.IsMatch(text.Trim())) throw new Miss("「" + it.Name + "」是勾选框，只能填 是 或 否"); if (it.On != on) { Hand.Click(Aim(it), false, 1, null); eye.Settle(before, 260, 90, 900); }
                var now = reader.Read(1200).Items.FirstOrDefault(i => i.Kind == it.Kind && i.Name == it.Name && Math.Abs(i.Box.Y - it.Box.Y) < 60); if (now != null && now.On != on) throw new Miss("「" + it.Name + "」没有变成" + (on ? "已选" : "未选")); Add(o, "「" + it.Name + "」现在是" + (on ? "已选" : "未选")); return true;
            }
            var d = day.Match(text); var box = Rectangle.Inflate(it.Kind == "数字框" ? items.Where(i => i.Kind == "输入框" && i.Box.Contains(p)).Select(i => i.Box).FirstOrDefault() : it.Box, 4, 4); var parts = items.Where(i => i.Kind == "数字框" && box.Contains(i.Center)).ToList();
            if (d.Success && parts.Count >= 3)
            {
                var want = new[] { d.Groups[1].Value, d.Groups[2].Value.PadLeft(2, '0'), d.Groups[3].Value.PadLeft(2, '0') }; var names = new[] { "年|Year", "月|Month", "日|Day" }; string got = "";
                for (int tries = 0; tries < 2; tries++)
                {
                    for (int k = 0; k < 3; k++) { var f = parts.FirstOrDefault(i => Regex.IsMatch(i.Name, "^(" + names[k] + ")", RegexOptions.IgnoreCase)); if (f == null) return false; Hand.Click(f.Center, false, 1, null); Nap.Fixed(50); Hand.Type(want[k]); Nap.Fixed(50); }
                    eye.Settle(before, 200, 90, 700); parts = reader.Read(1200).Items.Where(i => i.Kind == "数字框" && box.Contains(i.Center)).ToList(); got = string.Join("-", names.Select(n => parts.Where(i => Regex.IsMatch(i.Name, "^(" + n + ")", RegexOptions.IgnoreCase)).Select(i => i.Value.PadLeft(2, '0')).FirstOrDefault() ?? "?")); if (got == string.Join("-", want)) break;
                }
                Add(o, "现在是 " + got); return true;
            }
            if (d.Success && it.Kind != "输入框" && it.Kind != "数字框" && (day.IsMatch(Bald(it.Value)) || Regex.IsMatch(it.Name, "日期|日子|date", RegexOptions.IgnoreCase)) && Calendar(p, it, int.Parse(d.Groups[1].Value), int.Parse(d.Groups[2].Value), int.Parse(d.Groups[3].Value), o)) return true;
            return it.Kind == "下拉框" && Pick8(p, it, text, items, before, o);
        }

        /// <summary>Chooses from a drop-down list, and asks it afterwards what it shows. False when it is one that can be written in and has no such entry.</summary>
        bool Pick8(Point p, Item it, string text, List<Item> items, Frame before, Outcome o)
        {
            string want = Key(text), was = Shows8(it); if (was.Length > 0 && Key(was) == want) { Add(o, "本来就是「" + was + "」"); return true; }
            // The menu bar, and a list that lies to one side, were there before: they are no entries of this one.
            Func<List<Item>> look = () => reader.Read(1200).Items.Where(i => (i.Kind == "列表项" || i.Kind == "菜单项" || i.Kind == "数据项") && i.Name.Length > 0 && !items.Any(x => x.Kind == i.Kind && x.Name == i.Name && x.Box == i.Box && (x.Kind == "菜单项" || x.Box.Right <= it.Box.X || x.Box.X >= it.Box.Right))).ToList();
            Func<bool> free = () => { var f = reader.Focused(); return f != null && f.Kind == "输入框" && f.Box.IntersectsWith(it.Box); };
            var offers = new List<Item>(); Item pick = null; bool figure = Regex.IsMatch(text.Trim(), @"^\d{1,6}$"); Func<bool> figures = () => figure && offers.Count(i => Regex.IsMatch(Bald(i.Name), @"^\d{1,6}$")) >= 5;       // 0 to 999: only a few of them are there to be seen
            Hand.Click(p, false, 1, null); eye.Settle(before, 350, 120, 1200);
            for (int opens = 0; opens < 2 && pick == null && offers.Count == 0; opens++)
            {
                if (opens > 0) { if (free()) break; Hand.Click(p, false, 1, null); eye.Settle(eye.Latest, 350, 120, 1200); } string last = null; int same8 = 0;       // it was open already, and the click has shut it
                for (long t = Clock.Ms; pick == null && Clock.Ms - t < (figures() ? 150 : 1500); Nap.Till(60)) { offers = look(); pick = offers.FirstOrDefault(i => Key(i.Name) == want); string all = string.Join("|", offers.Select(i => i.Name + i.Box.Y)); same8 = all == last && all.Length > 0 ? same8 + 1 : 0; if (pick != null || !figure && all == last && offers.Any(i => Key(i.Name).Contains(want)) || same8 >= 4 && Clock.Ms - eye.MovedAt > 250) break; last = all; }
            }
            if (pick == null && figures())
            {
                Hand.PlainLetters(); Hand.Type(text.Trim()); Nap.Fixed(150); Hand.Press("enter"); eye.Settle(eye.Latest, 260, 110, 1000); string now = ""; for (long t = Clock.Ms; Clock.Ms - t < 900 && now != want; Nap.Till(60)) now = Key(Shows8(it));
                if (now == want) { Add(o, "选了「" + text.Trim() + "」"); return true; } throw new Miss("「" + it.Name + "」没有选到「" + text.Trim() + "」，现在是「" + now + "」");
            }
            if (pick == null && free()) return false;
            if (pick == null && offers.Count > 0) pick = Further8(it, look, offers, want, text, figure);
            if (pick == null) { Hand.Press("esc"); throw new Miss("「" + it.Name + "」里没有「" + text + "」" + (offers.Count > 0 ? "，可以选的有：" + string.Join("、", offers.Select(i => i.Name).Distinct().Take(40)) : "")); }
            string got = "", name = pick.Name;
            for (int tries = 0; tries < 2 && pick != null; tries++)
            {
                for (long t = Clock.Ms; Clock.Ms - t < 500; Nap.For(30)) { var again = look().FirstOrDefault(i => i.Kind == pick.Kind && i.Name == name); if (again == null) break; bool still = Math.Abs(again.Box.Y - pick.Box.Y) < 2; pick = again; if (still) break; }       // a list that is still unfolding: the click would hit the entry beside it
                Hand.Click(pick.Center, false, 1, null); eye.Settle(eye.Latest, 300, 110, 1200); for (int looks = 0; looks < 8; looks++) { got = Shows8(it); if (got.Length == 0 && looks > 0 || Key(got) == Key(name)) break; Nap.For(70); }
                if (got.Length == 0 || Key(got) == Key(name) || Key(got) != Key(was) && !offers.Any(i => Key(i.Name) == Key(got))) { Add(o, "选了「" + name + "」"); return true; }
                if (tries == 0) { Hand.Click(p, false, 1, null); eye.Settle(eye.Latest, 350, 120, 1200); pick = Wheel8(look, offers, Key(name)); }
            }
            Hand.Press("esc"); throw new Miss("「" + it.Name + "」没有选到「" + name + "」，现在是「" + got + "」");
        }

        /// <summary>What a drop-down list shows now. Empty when it does not say.</summary>
        string Shows8(Item it)
        {
            var now = reader.Read(900).Items.Where(i => i.Kind == it.Kind && i.Name == it.Name && Math.Abs(i.Box.Y - it.Box.Y) < 30).OrderBy(i => Math.Abs(i.Box.X - it.Box.X)).ToList(); if (now.Count > 0 && now[0].Value.Trim().Length > 0) return now[0].Value.Trim(); if (it.Name.Length == 0 || now.Count > 1) return "";
            string set = (reader.Chosen(it.Name) ?? "").Trim(); return Key(set) == Key(it.Name) ? "" : set;
        }

        /// <summary>No entry in view has exactly the name that was asked for: it may stand further up or down, or have a little more to its name. 毫升 is not 升.</summary>
        Item Further8(Item box, Func<List<Item>> look, List<Item> offers, string want, string text, bool figure)
        {
            var hit = Wheel8(look, offers, want); if (hit != null || figure) return hit; var like = offers.Where(i => Key(i.Name).Contains(want)).GroupBy(i => Key(i.Name)).Select(g => g.First()).ToList(); if (like.Count == 0) return null;
            var good = like.Where(i => Key(i.Name).StartsWith(want, StringComparison.Ordinal) || want.Length > 3).ToList(); if (good.Count == 1) return Wheel8(look, offers, Key(good[0].Name));
            Hand.Press("esc"); throw new Miss("「" + box.Name + "」里没有正好叫「" + text.Trim() + "」的，像它的有：" + string.Join("、", like.Take(12).Select(i => i.Name)) + "。要哪一个，写它的全名");
        }

        /// <summary>Turns the wheel over an open list until the entry stands there. What came by on the way is added to the list.</summary>
        Item Wheel8(Func<List<Item>> look, List<Item> offers, string want)
        {
            var now = look(); var hit = now.FirstOrDefault(i => Key(i.Name) == want); if (hit != null || now.Count == 0) return hit; long t = Clock.Ms;
            foreach (int step in new[] { 5, -5 })
            {
                string last = string.Join("|", now.Select(i => i.Name + i.Box.Y));
                for (int k = 0; k < 60 && Clock.Ms - t < 7000; k++)
                {
                    var view = Rectangle.Intersect(now.Select(i => i.Box).Aggregate(Rectangle.Union), new Rectangle(0, 0, eye.ScreenW, eye.ScreenH)); Hand.Hover(new Point(view.X + view.Width / 2, view.Y + view.Height / 2)); Hand.Scroll(step, false); eye.Settle(eye.Latest, 220, 90, 700);
                    now = look(); if (now.Count == 0) return null; foreach (var i in now) if (!offers.Any(x => x.Name == i.Name)) offers.Add(i); hit = now.FirstOrDefault(i => Key(i.Name) == want); if (hit != null) return hit;
                    string these = string.Join("|", now.Select(i => i.Name + i.Box.Y)); if (these == last) break; last = these;
                }
            }
            return null;
        }

        static readonly Regex opens = new Regex(@"^(ctrl\+(s|o|p|n|shift\+s)|f12|alt\+f4|ctrl\+w)$", RegexOptions.IgnoreCase);

        /// <summary>The field the caret is in, once there is one to write in.</summary>
        Item Edits(int ms) { for (long t = Clock.Ms; Clock.Ms - t < ms; Nap.Till(40)) { var f = reader.Focused(); if (f != null && f.Kind == "输入框") return f; } return null; }

        static bool Dialog(Win w) { return w.Class == "#32770"; }
        bool Done9(string target, Outcome o) { if (stored9 == 0 || Clock.Ms - stored9 > 20000 || !Storing9(target) || Dialog(Windows.Describe(Native.GetForegroundWindow()))) return false; stored9 = 0; Add(o, "刚才填好路径时已经存好了，不用再点"); return true; }

        /// <summary>The whole way through "save as", and a look at the disk to see that the file is really there.</summary>
        /// <summary>Saves what is in front. What stood in that file before is kept for the way back.</summary>
        static readonly Regex tail8 = new Regex("末尾|结尾|空行|空白行|换行|回车|trailing|blank line|newline", RegexOptions.IgnoreCase);
        /// <summary>Most files end with a line break, and what is typed over the whole of them does not. Nobody has asked for it to go, so it goes back before the file is saved.</summary>
        void Tail8(string path, Win front)
        {
            if (tail8.IsMatch(Goal) || !Regex.IsMatch(path, @"\.(?:txt|csv|tsv|log|md|ini|conf|cfg|srt)$", RegexOptions.IgnoreCase) || Size(path) > 200000) return; var b = Bytes(path); if (b == null || b.Length < 4 || b[b.Length - 1] != 10) return; string old = Decoded(b);
            string now = SaveAs.All(front.Handle); if (string.IsNullOrEmpty(now) || now.EndsWith("\n", StringComparison.Ordinal) || now.EndsWith("\r", StringComparison.Ordinal)) return;
            var was = old.Replace("\r\n", "\n").Split('\n').Where(x => x.Trim().Length > 0).ToList(); if (was.Count < 2) return; var have = new HashSet<string>(now.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')); if (was.Count(have.Contains) * 2 < was.Count) return; Hand.Press("ctrl+end"); Hand.Press("enter"); Nap.For(20);
        }

        void Save(string path, Outcome o) { string full = Environment.ExpandEnvironmentVariables(path.Trim()); Undo.Keep(full); bool was = File.Exists(full); try { Save8(path, o); } finally { if (File.Exists(full)) { Undo.Made(full); } } }
        void Save8(string path, Outcome o)
        {
            path = Environment.ExpandEnvironmentVariables(path.Trim()); if (!Regex.IsMatch(path, @"^[a-zA-Z]:\\|^\\\\")) throw new Miss("save 后面要写完整路径，比如 C:\\目录\\文件.txt"); string folder = Path.GetDirectoryName(path); if (!Directory.Exists(folder) && !Founded(folder, o)) throw new Miss("没有这个文件夹：" + folder);
            var front = Windows.Describe(Native.GetForegroundWindow()); Ours(front); if (front.App == "explorer" && !Dialog(front)) throw new Miss("这是文件夹窗口，没有「另存为」。要压缩：right 那个文件夹，再 click 「压缩到...」或「压缩为 ZIP 文件」"); if (Regex.IsMatch(path, @"\.(txt|csv|tsv|md|log|json|ini)$", RegexOptions.IgnoreCase) && (string.Equals(front.App, "mspaint", StringComparison.OrdinalIgnoreCase) || !Dialog(front) && Web(front))) throw new Miss((Web(front) ? "前台是网页" : "前台是画图") + "，从这里存出来的不是文字，没有存。先 open 记事本，再 type 要写的内容（取到的写 {名字}），再 save " + path); if (Regex.IsMatch(path, @"\.(?:xlsx|docx|pdf)$", RegexOptions.IgnoreCase) && !Dialog(front) && string.Equals(front.App, "notepad", StringComparison.OrdinalIgnoreCase)) { string page9 = SaveAs.All(front.Handle); if (!string.IsNullOrWhiteSpace(page9)) { Add(o, Store9(path, page9) + "，是真的 " + Path.GetExtension(path).TrimStart('.') + " 文件"); return; } } /* words under the name of a table are no table */ if (!Dialog(front)) Unchanged(front); DateTime began = DateTime.UtcNow.AddSeconds(-1); bool was = File.Exists(path); var owner = front; var laps = new List<long> { Clock.Ms };
            bool itself = was && Itself8(path, front); if (was && !Dialog(front) && (itself || string.Equals(front.App, "notepad", StringComparison.OrdinalIgnoreCase))) Tail8(path, front);
            if (!Dialog(front) && (itself || Surely5(front)) && string.Equals(path, blank, StringComparison.OrdinalIgnoreCase) && Size(path) == 0)       // Notepad was opened with this very file, so it has its name already
            {
                Hand.PlainLetters(); Hand.Press("ctrl+s"); for (long t = Clock.Ms; Clock.Ms - t < 2000 && !(Size(path) > 0 && Closed(path)); ) Nap.For(15); if (Size(path) > 0) { blank = null; Respelt9(path); papers.Remove(path); papers.Add(path); Add(o, "已保存，磁盘上有了 " + path + "，" + Inside(path)); return; } front = Windows.Describe(Native.GetForegroundWindow());
            }
            if (!Dialog(front) && itself) { Hand.PlainLetters(); Hand.Press("ctrl+s"); for (long t = Clock.Ms; Clock.Ms - t < 1500 && File.GetLastWriteTimeUtc(path) < began; ) Nap.For(12); if (File.GetLastWriteTimeUtc(path) >= began) { papers.Remove(path); papers.Add(path); Add(o, "已保存，" + Inside(path)); return; } front = Windows.Describe(Native.GetForegroundWindow()); }
            // ctrl+s writes a document that has a name back over its own file. That is only right for one without a name; any other goes through "save as", which leaves the original alone.
            if (Paints(front)) Ink(); bool nameless = Regex.IsMatch(front.Title, "无标题|未命名|未标题|untitled", RegexOptions.IgnoreCase) || string.Equals(front.App, "notepad", StringComparison.OrdinalIgnoreCase) && !Regex.IsMatch(front.Title, @"\.\w{1,5}( - |$)");
            if (!Dialog(front))
                foreach (var k in front.App == "mspaint" || Regex.IsMatch(front.App, "^(winword|excel|powerpnt|wps|et|wpp)$", RegexOptions.IgnoreCase) ? new[] { "f12", "ctrl+shift+s" } : nameless ? new[] { "ctrl+s", "ctrl+shift+s", "f12" } : new[] { "ctrl+shift+s", "f12" })
                {
                    Hand.PlainLetters(); Hand.Press(k); for (long t = Clock.Ms; Clock.Ms - t < 1700 && !Dialog(front = Windows.Describe(Native.GetForegroundWindow())); ) Nap.Till(25); if (Dialog(front)) break;
                }
            if (!Dialog(front)) { o.Break = true; Add(o, "没有出现普通的「另存为」窗口，看着画面一步步来"); return; }
            string found = null; IntPtr field = IntPtr.Zero;
            for (int round = 0; ; round++)
            {
                laps.Add(Clock.Ms); if (!Native.IsWindowVisible(field)) field = IntPtr.Zero; for (long t = Clock.Ms; field == IntPtr.Zero && Clock.Ms - t < (SaveAs.Fields(front.Handle) ? 900 : 5000); Nap.Till(15)) { var now1 = Windows.Describe(Native.GetForegroundWindow()); if (Dialog(now1)) front = now1; field = SaveAs.Box(front.Handle); }       // before the one for the name there can be another that only says that something is being printed
                for (int tries = SaveAs.Write(field, path) ? 9 : 0; tries < 9; tries++)
                {
                    var box = Edits(2500); if (box == null) throw new Miss("「另存为」里没有找到文件名框"); laps.Add(Clock.Ms); Hand.Press("ctrl+a"); Nap.Fixed(30); Hand.Type(path); Nap.Fixed(50); box = reader.Focused();
                    if (box == null || box.Value == path) break; if (tries >= 2) throw new Miss("文件名没有写对，现在是「" + box.Value + "」");
                }
                laps.Add(Clock.Ms); Format(Path.GetExtension(path), front.Handle); laps.Add(Clock.Ms);
                // While it opens, the window may put the old name back over the one just written: 成绩.csv instead of 排好.csv. So the name has to stand still before Enter.
                for (int firm = 0, tries = 0; field != IntPtr.Zero && firm < 7; Nap.For(16)) if (SaveAs.Says(field, path)) firm++; else { firm = 0; if (++tries > 12) throw new Miss("「另存为」里的文件名写不进去，每次都变回别的名字"); Nap.For(Math.Min(40 * tries, 300)); if (!Native.IsWindowVisible(field)) { IntPtr again1 = SaveAs.Box(front.Handle); if (again1 != IntPtr.Zero) field = again1; } if (Native.IsWindowVisible(field)) SaveAs.Write(field, path); }       /* it may go on putting the old name back for a while, or build the box anew */
                Hand.Press("enter"); bool asked = false, other = false; if (Environment.GetEnvironmentVariable("YANZI_TIMES") != null) Console.WriteLine("enter pressed, laps so far: " + string.Join(" ", laps.Skip(1).Zip(laps, (x, y) => (x - y).ToString())) + " " + (Clock.Ms - laps[laps.Count - 1]));
                for (long t = Clock.Ms; Clock.Ms - t < 6000 && !other; Nap.Till(15))
                {
                    front = Windows.Describe(Native.GetForegroundWindow());
                    foreach (var f in new[] { path, path + ".txt" }) if (File.Exists(f) && File.GetLastWriteTimeUtc(f) >= began) found = f;
                    if (found != null && !Dialog(front)) break;
                    if (Dialog(front) && !asked && Clock.Ms - t > 250)
                    {
                        var words = reader.Read(900); var yes = words.Items.FirstOrDefault(i => i.Kind == "按钮" && Regex.IsMatch(i.Name, @"^(是|Yes)\b|^(是|Yes)\(")); string about = Replaces(words.Items); if (about == null && yes != null && words.Items.All(i => !i.Words) && Regex.IsMatch(front.Title, "^(确认另存为|Confirm Save As)$", RegexOptions.IgnoreCase) && field != IntPtr.Zero && SaveAs.Says(field, path)) about = Path.GetFileName(path) + " 已存在";       /* its words are drawn and cannot be had, but the box for the name still says which file it is about */ if (yes == null || about == null) { if (words.Items.Any(i => i.Kind == "按钮" && Regex.IsMatch(i.Name, "^(确定|OK)$"))) { o.Break = true; Add(o, "「另存为」里弹出了提示，看一下写的是什么"); return; } continue; }
                        if (Environment.GetEnvironmentVariable("YANZI_TIMES") != null) Console.WriteLine("asked: " + about + " | field " + field + (field != IntPtr.Zero && SaveAs.Says(field, path) ? " says it" : " says something else")); if (!was || !Regex.IsMatch(about, @"(^|[\s「『“""'‘\\/])" + Regex.Escape(Path.GetFileNameWithoutExtension(path)), RegexOptions.IgnoreCase))        // it asks about some other file: never yes to that
                        {
                            var no = words.Items.FirstOrDefault(i => i.Kind == "按钮" && Regex.IsMatch(i.Name, @"^(否|No)\b|^(否|No)\(")); if (no != null) Hand.Click(no.Center, false, 1, null); else Hand.Press("esc"); IntPtr ask = front.Handle; for (long w = Clock.Ms; Clock.Ms - w < 1500 && (Native.GetForegroundWindow() == ask || SaveAs.Box(Native.GetForegroundWindow()) == IntPtr.Zero); ) Nap.Till(20);
                            if (round >= 2) { Hand.Press("esc"); throw new Miss("「另存为」要覆盖的是别的文件（" + Yanzi.Scene.Cut(about, 80) + "），点了否，没有保存"); } other = true; front = Windows.Describe(Native.GetForegroundWindow()); continue;
                        }
                        asked = true; if (!made.Contains(path) && !Ours8(path)) { Weigh(Risk.Ask, "用新内容覆盖已有的文件 " + path); Agreed.Add(path); } Hand.Click(yes.Center, false, 1, null);
                    }
                }
                if (!other) break;
            }
            laps.Add(Clock.Ms); for (long t = Clock.Ms; found != null && Clock.Ms - t < 700 && !(Closed(found) && (Clock.Ms - t > 240 || Windows.Describe(Native.GetForegroundWindow()).Title.IndexOf(Path.GetFileNameWithoutExtension(found), StringComparison.OrdinalIgnoreCase) >= 0)); ) Nap.For(15); laps.Add(Clock.Ms); if (Environment.GetEnvironmentVariable("YANZI_TIMES") != null) Console.WriteLine("laps: " + string.Join(" ", laps.Skip(1).Zip(laps, (x, y) => (x - y).ToString()))); if (found == null) { o.Break = true; Add(o, "磁盘上没有看到新保存的 " + path); return; }
            for (long t = Clock.Ms; Clock.Ms - t < (pictures.IsMatch(found) ? 9000 : 1200) && (new FileInfo(found).Length == 0 || pictures.IsMatch(found) && Picture(found) == null); ) Nap.For(40);
            made.Add(found); Respelt9(found); papers.Remove(found); papers.Add(found); Add(o, "已保存，磁盘上有了 " + found + "，" + Inside(found));
            if (pictures.IsMatch(found) && Paints(owner)) { string from = files.Keys.FirstOrDefault(f => pictures.IsMatch(f) && !string.Equals(f, found, StringComparison.OrdinalIgnoreCase) && string.Equals(Path.GetExtension(f), Path.GetExtension(found), StringComparison.OrdinalIgnoreCase) && owner.Title.IndexOf(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase) >= 0); if (from != null && Alike(files[from], Bytes(found))) { o.Break = true; Add(o, "但它和打开的 " + Path.GetFileName(from) + " 一个点都不差：要是目标要求画、写、改，那一步没有进到图里"); } }
        }

        Point? inked; static bool Paints(Win w) { return string.Equals(w.App, "mspaint", StringComparison.OrdinalIgnoreCase) && !Dialog(w); }       // where the canvas was touched last
        bool Writing() { var on = reader.Focused(); return on != null && on.Kind == "输入框"; }

        /// <summary>Words typed in Paint only go into a frame of the text tool. When none is open, the tool is taken and the same place clicked once more.</summary>
        void Framed(Outcome o)
        {
            for (long t = Clock.Ms; Clock.Ms - t < 500; Nap.Till(40)) if (Writing()) return;
            var tool = inked == null ? null : reader.Read(900).Items.FirstOrDefault(i => (i.Name == "文本" || i.Name == "Text") && !i.Words && !i.Disabled);
            if (tool != null) { Hand.Click(tool.Center, false, 1, null); Nap.Fixed(250); Hand.Click(inked.Value, false, 1, null); for (long t = Clock.Ms; Clock.Ms - t < 900; Nap.Till(40)) if (Writing()) { Add(o, "画布上没有打开的文字框，先拿了「文本」工具，在刚才的位置点开一个"); return; } }
            throw new Miss("画图里现在没有打开的文字框，字打不进去。先 click 文本，再点要写字的地方（左上角就写 click 左上角），然后再 type");
        }

        /// <summary>Words in an open frame are not yet part of the picture. Another tool puts them there.</summary>
        void Ink()
        {
            if (!Writing()) return; var tool = reader.Read(900).Items.FirstOrDefault(i => (i.Name == "铅笔" || i.Name == "Pencil") && !i.Words && !i.Disabled); if (tool == null) return;
            Hand.Click(tool.Center, false, 1, null); for (long t = Clock.Ms; Clock.Ms - t < 900 && Writing(); ) Nap.Till(40); Nap.Fixed(120);
        }

        /// <summary>Whether two pictures are the same, point for point.</summary>
        static bool Alike(byte[] a, byte[] b)
        {
            if (a == null || b == null) return false;
            try { using (var x = new Bitmap(new MemoryStream(a))) using (var y = new Bitmap(new MemoryStream(b))) { if (x.Size != y.Size || (long)x.Width * x.Height > 40000000) return false; return Points(x).SequenceEqual(Points(y)); } } catch (ArgumentException) { return false; } catch (System.Runtime.InteropServices.ExternalException) { return false; }
        }
        static byte[] Points(Bitmap b) { var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format24bppRgb); try { var o = new byte[d.Stride * d.Height]; System.Runtime.InteropServices.Marshal.Copy(d.Scan0, o, 0, o.Length); return o; } finally { b.UnlockBits(d); } }

        /// <summary>The question whether a file should be replaced, word for word. null when nothing of the kind is on the screen.</summary>
        static string Replaces(IEnumerable<Item> items) { var hit = items.Where(i => i.Kind != "按钮" && Regex.IsMatch(i.Name, "已存在|已经存在|要替换|already exists|replace it", RegexOptions.IgnoreCase)).OrderByDescending(i => i.Name.Length).FirstOrDefault(); return hit == null ? null : Regex.Replace(hit.Name, @"[\s⏎]+", " ").Trim(); }

        readonly HashSet<string> made = new HashSet<string>(StringComparer.OrdinalIgnoreCase);       // files these steps have written themselves
        readonly List<string> papers = new List<string>();       // of these the ones that were saved from a window, not copied

        /// <summary>The texts these steps have written, letter for letter, and how many lines they have. A picture shows one screenful of one window, and no model counts lines.</summary>
        public string Papers()
        {
            var o = new System.Text.StringBuilder(); string title = Windows.Describe(Native.GetForegroundWindow()).Title, open = Regex.IsMatch(title, @"^\*|无标题|未命名|untitled", RegexOptions.IgnoreCase) ? reader.Whole(20000) : null;
            Action<string, string> tell = (name, t) =>
            {
                t = t.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd('\n'); int n = t.Length == 0 ? 0 : t.Split('\n').Length; t = t.Replace("\n", "⏎"); o.Append("\n- ").Append(name).Append("：").Append(n == 0 ? "是空的" : "一共 " + n + " 行，").Append(n == 0 ? "" : t.Length > 900 ? "开头「" + t.Substring(0, 600) + "」……结尾「" + t.Substring(t.Length - 240) + "」" : "「" + t + "」");
            };
            foreach (var f in papers.AsEnumerable().Reverse().Where(x => File.Exists(x) && !pictures.IsMatch(x) && (open == null || title.IndexOf(Path.GetFileName(x), StringComparison.OrdinalIgnoreCase) < 0)).Take(8)) { var b = Bytes(f); if (b == null || b.Length > 200000 || b.Take(4000).Any(x => x == 0)) continue; string t = System.Text.Encoding.UTF8.GetString(b).TrimStart('\uFEFF'); if (!t.Contains("\uFFFD")) tell(f, t); }
            if (open != null) tell("正在保存的这一份", open); return o.Length == 0 ? "" : "\n写出来的内容，程序从文件里逐字读的（⏎ 是换行），比图准：" + o;
        }
        readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);       // files that were opened, as they were at that moment

        static byte[] Bytes(string path) { try { var i = new FileInfo(path); if (!i.Exists || i.Length > 20000000) return null; using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { var b = new byte[f.Length]; int n = 0, k; while (n < b.Length && (k = f.Read(b, n, b.Length - n)) > 0) n += k; return b; } } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        void Watch(string file) { if (file.Length == 0 || files.ContainsKey(file) || made.Contains(file)) return; var b = Bytes(file); if (b != null) files[file] = b; }

        /// <summary>Of the files that were there before and were opened: which ones are no longer what they were. Whether that was wanted, only the goal can tell.</summary>
        public string Altered() { var l = Changed(); return l.Count == 0 ? null : string.Join("、", l); }
        public List<string> Changed() { return files.Where(f => { if (!File.Exists(f.Key)) return true; var now = Bytes(f.Key); return now != null && !now.SequenceEqual(f.Value); }).Select(f => f.Key + (File.Exists(f.Key) ? "" : "（不在原处了）")).ToList(); }
        public readonly HashSet<string> Agreed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);       // files that were there before, and that the goal wants written over

        /// <summary>Whether whoever wrote a file is done with it.</summary>
        static bool Closed(string path) { try { using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)) return true; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return true; } }

        /// <summary>The list "save as type" decides what is written, whatever the name ends with. Sets it to match, and goes back to the name.</summary>
        void Format(string ext, IntPtr dialog)
        {
            if (ext.Length < 2) return; Func<List<Item>> look = () => reader.Read(900).Items; Func<string, bool> has = v => Regex.IsMatch(v, @"\*?" + Regex.Escape(ext) + @"(?!\w)|\*\.\*", RegexOptions.IgnoreCase); if (SaveAs.Shows(dialog, has)) return;
            var kind = look().FirstOrDefault(i => i.Kind == "下拉框" && Regex.IsMatch(i.Name, "类型|type", RegexOptions.IgnoreCase)); if (kind == null || kind.Value.Length == 0 || has(kind.Value) || !Regex.IsMatch(kind.Value, @"\*?\.\w{2,5}\b")) return;
            var before = eye.Now(); Hand.Click(kind.Center, false, 1, null); eye.Settle(before, 300, 110, 900); Item pick = null;
            for (long t = Clock.Ms; pick == null && Clock.Ms - t < 1200; Nap.Till(60)) pick = look().FirstOrDefault(i => i.Kind == "列表项" && has(i.Name));
            if (pick == null) { Hand.Press("esc"); return; } before = eye.Now(); Hand.Click(pick.Center, false, 1, null); eye.Settle(before, 260, 110, 900);
        }

        internal static readonly Regex pictures = new Regex(@"\.(png|jpe?g|bmp|gif|tiff?|heic|webp|ico)$", RegexOptions.IgnoreCase);

        /// <summary>Format and size of a picture, from the file itself. null when it is not one that can be read.</summary>
        static string Picture(string path)
        {
            try
            {
                var b = Bytes(path) ?? File.ReadAllBytes(path); string head = System.Text.Encoding.ASCII.GetString(b, 0, Math.Min(12, b.Length)); if (head.Length > 11 && head.Substring(4, 4) == "ftyp") return "HEIC 图片"; if (head.StartsWith("RIFF", StringComparison.Ordinal)) return "WebP 图片";
                using (var m = new MemoryStream(b)) using (var p = Image.FromStream(m, false, false)) { var f = p.RawFormat; string kind = f.Equals(System.Drawing.Imaging.ImageFormat.Png) ? "PNG" : f.Equals(System.Drawing.Imaging.ImageFormat.Jpeg) ? "JPEG" : f.Equals(System.Drawing.Imaging.ImageFormat.Bmp) ? "BMP" : f.Equals(System.Drawing.Imaging.ImageFormat.Gif) ? "GIF" : "别的格式的"; return kind + " 图片，宽 " + p.Width + " 高 " + p.Height + " 像素" + (Plain(p as Bitmap) ? "，整张都是同一种颜色，看不出画了东西" : ""); }
            }
            catch (ArgumentException) { return null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
        }

        /// <summary>Whether a picture is a single colour from edge to edge. On the screen a canvas that was filled by mistake looks like a rectangle that was asked for.</summary>
        static bool Plain(Bitmap b)
        {
            if (b == null || b.Width < 2 || b.Height < 2) return false; int all = 0, same = 0; var first = b.GetPixel(0, 0);
            for (int y = 0; y < 60; y++) for (int x = 0; x < 80; x++) { var c = b.GetPixel(x * (b.Width - 1) / 79, y * (b.Height - 1) / 59); all++; if (Math.Abs(c.R - first.R) + Math.Abs(c.G - first.G) + Math.Abs(c.B - first.B) < 24) same++; }
            return same == all;
        }

        static readonly Regex refusal9 = new Regex(@"出错啦[!！]?|错误号\s*[:：]?\s*\d{3}|(?:访问|请求|操作)(?:过于|太)频繁|(?:4(?:03|12|29)|50[234])\s*[-:：]?\s*(?:Forbidden|Precondition Failed|Too Many Requests|Bad Gateway|Service (?:Temporarily )?Unavailable|Gateway Time-?out)|Too Many Requests|Bad Gateway|Service (?:Temporarily )?Unavailable|Gateway Time-?out", RegexOptions.IgnoreCase);
        /// <summary>A page that holds nothing but the news that the server is not well or does not want this visit just now: its words, or null. An article that speaks of such things is longer.</summary>
        string Refusal9()
        {
            var top = Beneath(Windows.Describe(Native.GetForegroundWindow())); if (!Web(top)) return null; string text = (reader.Whole(900) ?? "").Trim(); if (text.Length > 600) return null; var m = refusal9.Match(top.Title + "\n" + text); if (!m.Success) return null; var more = Regex.Match(text, @"错误号\s*[:：]?\s*\d{3}[^\n]{0,4}\n?[^\n]{0,40}"); return Yanzi.Scene.Cut((more.Success ? more.Value : m.Value).Replace("\r", "").Replace("\n", " ").Trim(), 60);
        }
        static readonly Regex broken1 = new Regex(@"\bERR_[A-Z_]+|DNS_PROBE_[A-Z_]+|无法访问此网站|无法访问此页面|找不到服务器|This site can.t be reached|can.t reach this page");
        static readonly Regex inner9 = new Regex(@"(?:^[^.]+|\.(?:internal|local|lan|corp|intra|intranet|home|private))$", RegexOptions.IgnoreCase);
        /// <summary>A site whose name nobody here can tell an address for: what that means. Null when the name is known, or when nothing can be said about it.</summary>
        internal static string Unknown9(string url)
        {
            string host = Regex.Match(url, @"^(?:https?://)?([^/:?#\s]+)", RegexOptions.IgnoreCase).Groups[1].Value; if (host.Length == 0 || Regex.IsMatch(host, @"^[\d.]+$|^\[")) return null; try { var ask = System.Net.Dns.GetHostAddressesAsync(host); if (!ask.Wait(3000) || ask.Result.Length > 0) return null; } catch (AggregateException e) { var x = e.GetBaseException() as System.Net.Sockets.SocketException; if (x == null || x.SocketErrorCode != System.Net.Sockets.SocketError.HostNotFound && x.SocketErrorCode != System.Net.Sockets.SocketError.NoData) return null; }
            return "「" + host + "」这个名字在这台电脑上查不到地址，浏览器也打不开它。" + (inner9.IsMatch(host) ? "看名字是公司内网的：要连着公司的网络或者 VPN 才认得；已经连着还不行，就是那边的事，找管这个系统的人" : "多半是网址写错了，或者这个网站没有了");
        }

        /// <summary>A page that did not answer the program may still come for the browser, which is more patient and has other ways: it has the last word. Null when the page is there after all.</summary>
        string Dead9(string host)
        {
            for (long t = Clock.Ms; ; Nap.For(120))
            {
                string top = Beneath(Windows.Describe(Native.GetForegroundWindow())).Title; if (!blank1.IsMatch(top) && top.IndexOf(host, StringComparison.OrdinalIgnoreCase) < 0) return null; var no = broken1.Match(reader.Whole(1500) ?? ""); if (no.Success) { string who = Unknown9(host); if (who != null) return who; } if (no.Success) return "「" + host + "」打不开，浏览器说：" + no.Value + "。再等、再读它都没有用，换一个来源，并且告诉他换了"; if (Clock.Ms - t > 3000 && Look.Mute(host) && !Look.Stirs(host)) return "「" + host + "」连不上：先是不开浏览器去读，没有回音，现在浏览器里也是空白的。不要再开它、再读它，换一个来源，并且告诉他换了"; if (Clock.Ms - t > 7000) return "「" + host + "」等了十来秒还是空白的，浏览器还在替你等。写 read 前台 再看一次；还没有就换一个来源，并且告诉他换了";
            }
        }

        static readonly Regex blank1 = new Regex(@"^\W*(?:无标题|新标签页|新建标签页|Untitled|New Tab|about:blank)\W", RegexOptions.IgnoreCase);       // the title of a browser in which nothing has come yet
        static readonly Regex address1 = new Regex(@"https?://[^\s""'<>，。；、（）()「」]+", RegexOptions.IgnoreCase);
        /// <summary>The words with what the names in braces stand for. Null when one of them stands for nothing.</summary>
        public string Kept5(string name) { string v = sheets.Held(name); return v == null || v.Length > 300 || v.IndexOf('\n') >= 0 ? null : v; }
        public void Call5(string name, string value) { if (sheets.Held(name) != value) sheets.Name(name, value); }
        public string Filled(string words) { try { return sheets.Fill(Suffix9(words)); } catch (Miss) { return null; } }
        /// <summary>The one web address in a text, null when there is none or more than one.</summary>
        public static string Address1(string words) { var l = address1.Matches(words ?? "").Cast<Match>().Select(u => u.Value.TrimEnd('.', ',', ';', ':')).Distinct().ToList(); return l.Count == 1 ? l[0] : null; }

        sealed class Chord { public string App, Keys; public Regex Is; }
        static readonly Chord[] chords = { new Chord { App = "mspaint", Is = new Regex("^(反色|反转颜色|颜色反转|反转色彩|反相|invert( the)? colou?rs?)$", RegexOptions.IgnoreCase), Keys = "ctrl+shift+i" } };       // what a program does by keys, and shows on no button

        /// <summary>A name that is no button: the title over a group of them, or something the program only does by keys.</summary>
        bool Aside(string target, Outcome o)
        {
            string bare = target.Trim(' ', '「', '」', '"'), want = Key(bare); var front = Windows.Describe(Native.GetForegroundWindow()); if (want.Length == 0 || numbered.IsMatch(bare) || spot.IsMatch(bare) || Web(front) || Dialog(front)) return false; var now = reader.Read(900); if (now.Items.Any(i => !i.Words && Fit(i, want, false) >= 50)) return false;
            var c = chords.FirstOrDefault(x => string.Equals(front.App, x.App, StringComparison.OrdinalIgnoreCase) && x.Is.IsMatch(bare)); if (c != null) { var was = eye.Now(); Hand.PlainLetters(); Hand.Press(c.Keys); if (eye.Settle(was, 700, 150, 2500).Cells > 0) { Add(o, "按 " + c.Keys + " 做好了"); return true; } }
            string did; var last2 = eye.Now(); var of = reader.Group(bare, out did); if (of == null) return false; if (did != null) { if (did == "展开了") eye.Settle(last2, 400, 150, 1500); Add(o, did); return true; } Add(o, "「" + bare + "」是一组按钮的名字，不用点，里面有：" + string.Join("、", of.Take(16))); return true;
        }

        /// <summary>搜索框 on a web page is the field of the page, not the one the browser has in its own bar.</summary>
        Item Searched(string target)
        {
            if (!Regex.IsMatch(Key(target.Trim(' ', '「', '」', '"')), "^(?:页面上?的?|网页上?的?|站内的?)?(?:搜索(?:输入)?(?:框|栏)?|search(?:box|field|bar)?)$")) return null; var front = Windows.Describe(Native.GetForegroundWindow()); if (!Web(front)) return null;
            for (long t = Clock.Ms; Clock.Ms - t < 2200; Nap.For(70))
            {
                var s = reader.Read(900); var page = Sheet(s, front.Handle); if (page == null) continue; var fields = s.Items.Where(i => i != page && i.Kind == "输入框" && !i.Disabled && page.Box.Contains(i.Center)).ToList();
                var named = fields.FirstOrDefault(i => searching.IsMatch(i.Name)); if (named != null) return named; if (Clock.Ms - t > 500 && fields.Count == 1) return fields[0]; if (Clock.Ms - t > 900 && !s.Partial) break;
            }
            return null;
        }

        /// <summary>The folders that were made since the task began, with their whole paths. An address bar shows the same names whether they lie side by side or one inside the other.</summary>
        public string Nests8()
        {
            if (!Regex.IsMatch(Goal ?? "", "文件夹|目录|folder|director", RegexOptions.IgnoreCase)) return ""; string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var from = Regex.Matches(Goal, @"[A-Za-z]:\\[^\s「」""“”，。；、<>|*?]*").Cast<Match>().Select(m => m.Value.TrimEnd('\\')).Select(p => Directory.Exists(p + "\\") ? p + "\\" : Path.GetDirectoryName(p)).Concat(Regex.IsMatch(Goal, "桌面|desktop", RegexOptions.IgnoreCase) ? new[] { desk } : new string[0]).Where(d => !string.IsNullOrEmpty(d) && Directory.Exists(d) && !string.Equals(Path.GetPathRoot(d), d, StringComparison.OrdinalIgnoreCase)).Select(d => d.TrimEnd('\\')).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var open = new Queue<string>(from); var made = new List<string>(); int seen = 0; for (long t = Clock.Ms; open.Count > 0 && seen < 4000 && Clock.Ms - t < 400;)
            {
                string d = open.Dequeue(); string[] below; try { below = Directory.GetDirectories(d); } catch (Exception) { continue; }
                foreach (var b in below) { seen++; try { if (Directory.GetCreationTime(b) >= Since.AddSeconds(-1)) made.Add(b); } catch (Exception) { } open.Enqueue(b); }
            }
            made = made.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(); if (made.Count == 0) return "";
            return "\n程序查过磁盘，这次新建的文件夹有 " + made.Count + " 个：" + string.Join("、", made.Take(40)) + (made.Count > 40 ? " 等" : "") + "。谁在谁里面以这些路径为准，屏幕上的地址栏不算：目标要并排放的，一个套在另一个里面就算没做到。";
        }

        int stage8; string made8;       // ctrl+shift+n, the name, enter: the folder has its name. One more enter would walk into it
        void Stage8(Act a)
        {
            string s = a.Verb == "key" ? a.Text.Trim().ToLowerInvariant().Replace("return", "enter") : a.Verb; if (s == "wait" || s == "look" || s == "note") return;
            stage8 = s == "ctrl+shift+n" ? 1 : stage8 == 1 && s == "type" ? 2 : stage8 == 2 && s == "enter" ? 3 : stage8 == 3 && s == "enter" ? 4 : 0; if (stage8 == 2) made8 = a.Text.Trim();
        }
        bool Named8(string keys, Outcome o)
        {
            if (stage8 != 4 || !Regex.IsMatch(keys.Trim(), "^(enter|return)$", RegexOptions.IgnoreCase) || Windows.Describe(Native.GetForegroundWindow()).Class != "CabinetWClass") return false; stage8 = 0; string at = Here(), n = made8 ?? "";
            if (at == null || n.Length == 0 || n.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || !Directory.Exists(Path.Combine(at, n))) return false; Add(o, "「" + n + "」的名字已经定好了，所以没有再按回车：再按会走进它里面。要进去就写 double 「" + n + "」"); return true;
        }

        static readonly Regex linking = new Regex("快捷方式|shortcut", RegexOptions.IgnoreCase); readonly DateTime begun = DateTime.Now;

        /// <summary>Where the shortcuts lead that were made since the task began. On the screen they all look right.</summary>
        public string Links()
        {
            if (!linking.IsMatch(Goal)) return ""; var dirs = Regex.Matches(Goal, @"[A-Za-z]:\\[^\s「」""“”，。；、<>|*?]*").Cast<Match>().Select(m => m.Value.TrimEnd('\\')).Select(p => Directory.Exists(p + "\\") ? p + "\\" : Path.GetDirectoryName(p)).Concat(new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) }).Where(d => d != null && Directory.Exists(d)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var l = dirs.SelectMany(d => { try { return Directory.GetFiles(d, "*.lnk"); } catch (Exception) { return new string[0]; } }).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).Where(f => File.GetCreationTime(f) >= begun.AddSeconds(-1)).Take(10).ToList();
            return "\n程序从磁盘上读到的，这次新建的快捷方式：" + (l.Count == 0 ? "目标写到的文件夹和桌面上都没有" : string.Join("；", l.Select(f => { string to = Disk.Leads(f); return f + " 指向 " + (string.IsNullOrEmpty(to) ? "读不出来" : to + (File.Exists(to) || Directory.Exists(to) ? "" : "（那里什么也没有）")); })) + "。指向的要正是目标里说的那个文件，指向它的复制品就不对");
        }

        /// <summary>What a saved file really holds, so that nobody has to take the typing on trust.</summary>
        static string Inside(string path)
        {
            long size = new FileInfo(path).Length; if (size == 0 && !texts.IsMatch(path)) { long t4 = Clock.Ms; while (size == 0 && Clock.Ms - t4 < 15000) { Nap.For(200); var i4 = new FileInfo(path); size = i4.Exists ? i4.Length : 0; } } /* a browser makes the file first and prints into it afterwards */ string plain = size + " 字节"; if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return "快捷方式，指向 " + (Disk.Leads(path) ?? "读不出来"); if (pictures.IsMatch(path)) { string p = Picture(path), ext = Path.GetExtension(path).TrimStart('.').ToLowerInvariant(); return p == null ? plain + "，但不是能打开的图片" : p + (p.StartsWith("HEIC", StringComparison.Ordinal) && ext != "heic" || p.StartsWith("PNG", StringComparison.Ordinal) && ext != "png" || p.StartsWith("JPEG", StringComparison.Ordinal) && !ext.StartsWith("jp", StringComparison.Ordinal) ? "，和扩展名 ." + ext + " 不符，要在「保存类型」里选对" : ""); }
            if (size > 200000) return plain;
            try { var b = Bytes(path) ?? File.ReadAllBytes(path); if (b.Take(4000).Any(x => x == 0)) return plain; string t = System.Text.Encoding.UTF8.GetString(b).TrimStart('\uFEFF'); return t.Contains("\uFFFD") ? plain : "内容是「" + Yanzi.Scene.Cut(t, 160) + "」"; } catch (IOException) { return plain; } catch (UnauthorizedAccessException) { return plain; }
        }

        /// <summary>A folder was opened from inside its window: only when the window has got there does the next key mean that folder. A file that was opened comes up in a window of its own.</summary>
        void Arrive8(string from, string name)
        {
            string to; try { to = Path.Combine(from, name); } catch (ArgumentException) { return; } bool folder = Directory.Exists(to); IntPtr old = Native.GetForegroundWindow(); long t = Clock.Ms;
            if (folder) { string at = null; while (Clock.Ms - t < 6000 && ((at = Here()) == null || string.Equals(at.TrimEnd('\\'), from.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) Nap.For(25); if (Clock.Ms - t > 20) eye.Rest(80, 900); return; }
            while (Clock.Ms - t < 8000 && Native.GetForegroundWindow() == old && (Clock.Ms - t < 700 || Windows.Busy())) Nap.For(40);
        }

        /// <summary>The folder shown by the Explorer window in front, or null.</summary>
        static string Here()
        {
            if (Dry.Page != null) return null; IntPtr front = Native.GetForegroundWindow(); return Folder.Within<string>(2500, null, () => { dynamic w = Folder.View(front); if (w == null) return null; string p = w.Document.Folder.Self.Path; return Directory.Exists(p) ? p : null; });       // when there is no answer, full paths are needed
        }

        /// <summary>The folder that bare names are meant in: the one in front, unless they stand only in the one whose list was read last.</summary>
        string Near8(string names)
        {
            string here = Here(); if (listed == null || !Directory.Exists(listed)) return here; return here == null || !Disk.Holds8(names, here) && Disk.Holds8(names, listed) ? listed : here;
        }

        static readonly Regex hole8 = new Regex(@"\{[^{}]*\}"), known8 = new Regex(@"^\{[0-9A-Fa-f]{8}-[0-9A-Fa-f\-]{27}\}$");
        /// <summary>{left(名称, 1)}月 stands for nothing, and must not become the name of a folder. Braces that the goal has, that are there already or that Windows itself uses are names like any other.</summary>
        void Unmeant8(string name)
        {
            foreach (Match m in hole8.Matches(name ?? "")) if (!known8.IsMatch(m.Value) && Goal.IndexOf(m.Value, StringComparison.Ordinal) < 0 && !Directory.Exists(name.Trim().TrimEnd('\\'))) throw new Miss("「" + m.Value + "」不是取过的名字，不能写进文件名，什么都没有动。花括号里只能是取过的名字，不能是算式；要按名字里的字来分，就一类一类地做，其余的字写 *，比如 move C:\\目录\\1月* -> C:\\目录\\1月\\");
        }

        static readonly Regex slashed8 = new Regex(@"(?<!\d)(\d{4})/(\d{1,2})/(\d{1,2})(?!\d)"), within8 = new Regex(@"\s*(?:\s(?:in|at)|在|位于)\s*[「""“]?[A-Za-z]:\\[^{}⏎]*$");
        /// <summary>A day in the name of a file has no slashes: 2026/9/5 is written 2026-09-05.</summary>
        static string Dashed8(string name) { return slashed8.Replace(name ?? "", m => m.Groups[1].Value + "-" + m.Groups[2].Value.PadLeft(2, '0') + "-" + m.Groups[3].Value.PadLeft(2, '0')); }
        /// <summary>rename {丙.名称} = {丙.日期}_{丙.序号}.jpg in C:\照片: the new name is written out for every row.</summary>
        string Spread8(string text) { var tail = within8.Match(text); string front = tail.Success ? text.Substring(0, tail.Index) : text; return sheets.Rowed1(front, false) + tail.Value; }

        static readonly Regex aired8 = new Regex(@"(?<w>段落|自然段|段|组|条|首|句|篇|份|项|章|节|则|封|人)(?:与|和|跟)?(?:每?(?:段落|自然段|段|组|条|首|句|篇|份|项|章|节|则|封|人))?\s*(?:之间|中间)\s*(?:都|要|各|请|用|以|须)?\s*(?:空|隔|留|加)(?:出|开|上)?\s*(?:一|1)?\s*个?\s*空?行");
        /// <summary>段与段之间空一行, and the pieces come out of a name: the empty lines are put in here.</summary>
        string Aired8(string raw, string text)
        {
            var said = aired8.Match(Goal); var hole = Regex.Match(raw.Trim('⏎', ' '), @"^\{\s*([^{}]+?)\s*\}$"); if (!hole.Success || text.IndexOf('⏎') < 0) return text; var rows = sheets.Values(hole.Groups[1].Value); string flat = text.Trim('⏎'); /* pieces of several lines each stay apart, as they were in their text */ if (!said.Success && (rows == null || rows.Count(r => r.Trim().IndexOfAny(new[] { '⏎', '\n' }) > 0) * 2 <= rows.Count)) return text;
            if (rows != null && rows.Count > 1 && string.Join("⏎", rows.Select(r => r.Replace("\r\n", "⏎").Replace('\n', '⏎'))) == flat) return string.Join("⏎⏎", rows.Select(r => r.Replace("\r\n", "⏎").Replace('\n', '⏎').Trim('⏎')));
            if (!said.Success) return text; var lines = flat.Split('⏎'); return said.Groups["w"].Value.IndexOf('段') < 0 || lines.Any(l => l.Trim().Length == 0) ? text : string.Join("⏎⏎", lines);
        }

        /// <summary>New folders, made on the disk itself. The window that shows the place is told about it.</summary>
        void Folders8(Act a, Outcome o)
        {
            Unmeant8(a.Target); var news = new List<string>(); try { Add(o, Disk.Make8(a.Target, a.To, Near8(a.Target), news)); } catch (UnauthorizedAccessException e) { throw new Miss("没有权限：" + e.Message); } catch (IOException e) { throw new Miss("没做成：" + e.Message); } catch (ArgumentException e) { throw new Miss("名字看不懂：" + e.Message); } catch (NotSupportedException e) { throw new Miss("名字看不懂：" + e.Message); }
            finally { foreach (var f in news) made.Add(f); if (news.Count > 0) { Disk.Show8(news); string seen8 = Here(); if (seen8 != null && news.Any(f => string.Equals(Path.GetDirectoryName(f), seen8.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) eye.Settle(eye.Latest, 200, 100, 700); } }
        }

        /// <summary>Moves, copies or renames files on the disk itself, and remembers where those went that were opened or written before. False when the names are not those of files.</summary>
        bool Shift(Act a, Outcome o)
        {
            bool link = a.Verb == "shortcut", copy = a.Verb == "copy" || link; if (a.Verb == "copy" && linking.IsMatch(Goal) && !copying.IsMatch(Regex.Replace(Goal, "快捷方式|shortcut", "", RegexOptions.IgnoreCase))) throw new Miss("目标是建快捷方式，不是复制，没有复制。写 shortcut " + Yanzi.Scene.Cut(a.Target, 200) + " -> " + a.To + "，一步就行"); if (a.Verb == "move" && stay.IsMatch(Goal) && !moving.IsMatch(Goal)) throw new Miss("目标是复制，原来的要留在原处，没有移动。写 copy " + Yanzi.Scene.Cut(a.Target, 200) + " -> " + a.To); if (copy && moving.IsMatch(Goal) && !copying.IsMatch(Goal)) throw new Miss("目标是移动，复制会把原来的也留在原处，没有复制。写 move " + Yanzi.Scene.Cut(a.Target, 200) + " -> " + a.To);
            string here = Near8(a.Target), into1 = null; if (a.Verb == "rename")       // rename {要改.原名} = {要改.新名} in C:\目录
            {
                var place = Regex.Match(a.Text, @"^(?<n>.*?\S)\s*(?:\s(?:in|at)|在|位于)\s*[「""“]?(?<d>[A-Za-z]:\\[^「」""“”⏎\n*?<>|]+?)\\?[」""”]?$", RegexOptions.Singleline); var place2 = Regex.Match(a.Target, @"^(?:在\s*)?[「""“]?(?<d>[A-Za-z]:\\[^「」""“”⏎\n*?<>|]+?)\\?[」""”]?\s*(?:里面?|中|下)的?\s*(?<n>\S.*)$", RegexOptions.Singleline);
                if (place.Success && Directory.Exists(place.Groups["d"].Value)) { here = into1 = place.Groups["d"].Value; a = new Act { Verb = a.Verb, Target = a.Target, Text = place.Groups["n"].Value.Trim(), Raw = a.Raw, To = a.To }; } else if (place2.Success && Directory.Exists(place2.Groups["d"].Value)) { here = into1 = place2.Groups["d"].Value; a = new Act { Verb = a.Verb, Target = place2.Groups["n"].Value.Trim(), Text = a.Text, Raw = a.Raw, To = a.To }; }
            }
            var gone = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); Action<int, string> many = (n, where) => Weigh(Risk.Ask, "一次改动 " + n + " 个文件：" + where);
            string said; try { said = link ? Disk.Link(a.Target, a.To, here, gone, Since) : a.Verb == "rename" ? Disk.Rename(a.Target, a.Text, here, many, gone) : Disk.Send(a.Target, a.To, here, copy, many, gone); } catch (UnauthorizedAccessException e) { throw new Miss("没有权限：" + e.Message); } catch (IOException e) { throw new Miss("没做成：" + e.Message); } catch (ArgumentException e) { throw new Miss("名字看不懂：" + e.Message); }
            finally { if (a.Verb == "rename") foreach (var g in gone) Renamed1(g.Key, g.Value); foreach (var g in gone) { byte[] was; if (copy) { made.Add(g.Value); Undo.Made(g.Value); } else { Undo.Moved(g.Key, g.Value); if (made.Remove(g.Key)) made.Add(g.Value); if (files.TryGetValue(g.Key, out was)) { files.Remove(g.Key); files[g.Value] = was; } } } Disk.Show8(gone.Keys.Concat(gone.Values)); }
            if (said == null && into1 != null) throw new Miss("「" + into1 + "」里没有「" + Yanzi.Scene.Cut(a.Target, 120) + "」，里面有：" + Yanzi.Scene.Cut(string.Join("、", Directory.GetFileSystemEntries(into1).Select(Path.GetFileName)), 300)); if (said == null) return false; eye.Settle(eye.Latest, 260, 120, 1200); Add(o, said); return true;
        }

        void Weigh(Risk r, string why)
        {
            if (r == Risk.Never) throw new Miss(why);
            if (r == Risk.Ask && !Allow(why)) throw new Miss("没有做：" + why + "。这一步做了就收不回来，用户没有明确要求");
        }

        static IntPtr Top(Point p) { return Native.GetAncestor(Native.WindowFromPoint(new Native.POINT { X = p.X, Y = p.Y }), 2); }

        /// <summary>A window of another program lies over the place: a panel that comes out when the mouse is near, one that was left in front, an advertisement in the corner. The mouse goes away from it, ours comes forward, and a small one that floats over everything is pushed to the other side. Nothing in it is pressed.</summary>
        void Clear9(Point p, Win lid, IntPtr ours)
        {
            var mine = Windows.Describe(ours).Box; Hand.Hover(new Point(mine.X + mine.Width / 2, mine.Y + Math.Min(mine.Height / 2, 420))); for (long t = Clock.Ms; Clock.Ms - t < 600 && Top(p) == lid.Handle; ) Nap.Till(20); if (Top(p) != lid.Handle) return;
            if ((Native.GetWindowLongPtr(lid.Handle, -20).ToInt64() & 8) == 0) { Windows.Raise(ours); for (long t = Clock.Ms; Clock.Ms - t < 500 && Top(p) == lid.Handle; ) Nap.Till(20); return; }
            if (Gate.Private(lid) || (long)lid.Box.Width * lid.Box.Height > (long)eye.ScreenW * eye.ScreenH / 3) return; Native.SetWindowPos(lid.Handle, IntPtr.Zero, p.X > eye.ScreenW / 2 ? 0 : eye.ScreenW - lid.Box.Width, lid.Box.Y, 0, 0, 0x15); for (long t = Clock.Ms; Clock.Ms - t < 300 && Top(p) == lid.Handle; ) Nap.Till(20);       // SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE
        }

        /// <summary>Suggestions that dropped down from one field can lie over the next, and a press would pick one of them. Esc puts them away.</summary>
        void Uncover(Point p)
        {
            var it = aimed; if (it == null || it.Window == IntPtr.Zero) return; IntPtr lid = Top(p); if (lid != IntPtr.Zero && lid != it.Window) { var other = Windows.Describe(lid); if (other.Pid != Windows.Describe(it.Window).Pid && other.App != "yanzi" && !Windows.Bar(other) && !Windows.Shell(other)) Clear9(p, other, it.Window); }
            for (int k = 0; k < 2; k++)
            {
                IntPtr over = Top(p); if (over == it.Window || over == IntPtr.Zero) return; var w = Windows.Describe(over); if (!w.Popup || w.Class == "tooltips_class32" || w.Pid != Windows.Describe(it.Window).Pid) return;
                Hand.Press("esc"); for (long t = Clock.Ms; Clock.Ms - t < 400 && Top(p) == over; ) Nap.Till(15);
            }
        }

        /// <summary>Puts the caret into a field, and makes sure that it is that one.</summary>
        /// <summary>A place found by eye may be the button beside the field, and a click on it does something.</summary>
        void Field(Point p)
        {
            var all = reader.Read(900).Items; var under = all.Where(i => !i.Words && i.Box.Contains(p)).OrderBy(i => (long)i.Box.Width * i.Box.Height).FirstOrDefault(); if (under == null || under.Kind != "按钮" && under.Kind != "链接" && under.Kind != "标签页" && under.Kind != "菜单项") return;
            var boxes = all.Where(i => i.Kind == "输入框" && i.Name.Length > 0).Select(i => "「" + Yanzi.Scene.Cut(i.Name, 30) + "」").Distinct().Take(8).ToList(); throw new Miss("那里是" + under.Kind + "「" + Yanzi.Scene.Cut(under.Name, 30) + "」，不是输入框" + (boxes.Count > 0 ? "。现在有这些输入框：" + string.Join("、", boxes) : ""));
        }

        void Into(Point p)
        {
            var it = aimed; bool sure = it != null && it.Kind == "输入框"; long room = sure ? 4L * it.Box.Width * it.Box.Height + 4000 : 0;
            for (int tries = 0; ; tries++)
            {
                Hand.Click(p, false, 1, null); Item f = null; if (!sure) { Nap.Fixed(70); return; }
                for (long t = Clock.Ms; Clock.Ms - t < (tries == 0 ? 300 : 600); Nap.Till(15)) { f = reader.Focused(); if (f != null && f.Box.Contains(p) && (long)f.Box.Width * f.Box.Height <= room) return; }
                if (tries > 0) throw new Miss("点了「" + it.Name + "」，光标没有进去" + (f != null && f.Name.Length > 0 ? "，在「" + Yanzi.Scene.Cut(f.Name, 30) + "」上" : "")); Uncover(p);
            }
        }

        static readonly Regex looks = new Regex("搜索|查找|查询|筛选|地址|search|find|filter|address|query|url", RegexOptions.IgnoreCase);

        /// <summary>On a page, Enter can send a form or a message. Then it counts as pressing the button that would do it.</summary>
        void Enter(Win front)
        {
            if (!browsers.Contains(front.App)) return; var f = reader.Focused(); if (f == null || f.Kind != "输入框" || looks.IsMatch(f.Name) || f.Box.Height > eye.ScreenH / 14) return; string why = null;
            if (reader.Read(900).Items.Any(i => i.Kind == "按钮" && Gate.Press(i.Name, front, out why) == Risk.Ask)) Weigh(Risk.Ask, "按回车，相当于" + why);
        }

        /// <summary>What pressing this would need a judgement for. null when it can simply be pressed.</summary>
        public string Would(string target, Scene scene)
        {
            var m = numbered.Match(target); int id = m.Success ? int.Parse(m.Groups[1].Value) : 0; string want = Key(target), why; if (id == 0 && want.Length == 0) return null;
            var it = m.Success ? scene.Items.FirstOrDefault(x => x.Id == id) : scene.Items.Concat(scene.Away).Select(x => new { x, f = Fit(x, want, false, target.Trim()) }).Where(x => x.f > 0).OrderByDescending(x => x.f).Select(x => x.x).FirstOrDefault();
            return it != null && Gate.Press(it.Name, it.Window == IntPtr.Zero ? scene.Front : Windows.Describe(it.Window), out why) == Risk.Ask ? why : null;
        }

        static readonly Regex tools8 = new Regex(@"开发(?:者|人员)?工具|(?:dev|developer)\s?tools", RegexOptions.IgnoreCase), wanted8 = new Regex(@"F12|开发(?:者|人员)?工具|(?:dev|developer)\s?tools|控制台|console|审查元素|检查元素|源(?:代)?码", RegexOptions.IgnoreCase);
        /// <summary>The developer tools of a browser run whatever is typed into them, with the sign-ins of the person. They stay shut unless the goal speaks of them.</summary>
        void Shut8(Win on) { if (Web(on) && !wanted8.IsMatch(Goal ?? "")) throw new Miss("浏览器的开发工具不开，也不在里面跑脚本。页面上的东西用 read、get 取；读不到、只在画面上看得到的，看清楚了再 note。还是确定不了就用 ask 说明"); }

        void Guard(string what, Point p)
        {
            Uncover(p);
            var under = Windows.Describe(Native.GetAncestor(Native.WindowFromPoint(new Native.POINT { X = p.X, Y = p.Y }), 2)); string why; if (tools8.IsMatch(what)) Shut8(under); if (takes10.IsMatch((what ?? "").Trim()) && Web(under) && Cookies(what, reader.Read(900).Items)) throw new Miss(cookies10);
            Weigh(Gate.Press(what, under, out why), why); Ours(under); if (Dialog(under) && Regex.IsMatch(Regex.Replace(what, @"\(&?\w\)|&", "").Trim(), "^(是|yes|替换|覆盖|replace|overwrite)$", RegexOptions.IgnoreCase)) Over(); if (Regex.IsMatch(Key(what), "^(删除|移除|删除文件|delete|remove)$")) Erase(under);
        }

        /// <summary>A yes that would write over a file that is there: only for one these steps have made, or when the goal wants it.</summary>
        void Over() { string about = Replaces(reader.Read(900).Items); if (about != null && !made.Any(f => about.IndexOf(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase) >= 0 && !files.Keys.Any(k => string.Equals(Path.GetFileName(k), Path.GetFileName(f), StringComparison.OrdinalIgnoreCase)))) Weigh(Risk.Ask, "弹窗问「" + Yanzi.Scene.Cut(about, 120) + "」，回答「是」会覆盖这个已有的文件"); }

        static readonly Regex gone = new Regex(@"删|去掉|去除|移除|清理|清空|清除|卸载|丢掉|扔掉|不要了|\b(delete|remove|clear|clean|erase|uninstall|get rid)\b", RegexOptions.IgnoreCase);

        /// <summary>What was there before stays, unless the goal says that something has to go. That it could be fetched back from the recycle bin is no excuse.</summary>
        void Erase(Win on)
        {
            var f = reader.Focused(); if (f != null && (f.Kind == "输入框" || f.Kind == "文档")) return; var picked = on.App == "explorer" ? Picked(on.Handle) : new List<string>();
            if (picked.Count > 0 && picked.All(p => { try { return (Directory.Exists(p) ? Directory.GetCreationTime(p) : File.GetCreationTime(p)) >= Since; } catch (IOException) { return false; } })) return;       // these very steps made it a moment ago
            string what = picked.Count == 0 ? "选中的内容" : "「" + string.Join("」、「", picked.Take(6).Select(Path.GetFileName)) + "」" + (picked.Count > 6 ? "等 " + picked.Count + " 个" : "");
            if (!gone.IsMatch(Goal)) throw new Miss("没有做：删除" + what + "。用户没有要求删东西，原来就有的要留着，不算多余"); Weigh(Risk.Ask, "删除" + what);
        }

        static readonly Regex stay = new Regex(@"复制|拷贝|备份|副本|留着|原来的不动|\bcop(y|ies|ying)\b|duplicate|backup", RegexOptions.IgnoreCase), moving = new Regex(@"移动|移到|移入|挪|搬到|归类|归到|\bmov(e|ing)\b", RegexOptions.IgnoreCase), copying = new Regex(@"复制|拷贝|备份|副本|一份|\bcop(y|ies|ying)\b|duplicate|backup", RegexOptions.IgnoreCase);

        /// <summary>The files that are selected in a folder window, with their whole path.</summary>
        internal static List<string> Picked(IntPtr window)
        {
            return Folder.Within(2500, new List<string>(), () => { var o = new List<string>(); dynamic w = Folder.View(window); if (w != null) foreach (dynamic i in w.Document.SelectedItems()) { string p = i.Path; if (!o.Contains(p)) o.Add(p); } return o; });
        }

        void Write(string text, Frame before, Outcome o, bool whole = false)
        {
            // An empty page of Notepad says itself what is in it. Asking the window for its elements the first time takes a third of a second.
            var page8 = Windows.Describe(Native.GetForegroundWindow()); if (!whole && text.Length > 0 && string.Equals(page8.App, "notepad", StringComparison.OrdinalIgnoreCase) && !Dialog(page8) && SaveAs.All(page8.Handle) == "")
            {
                string why8; Weigh(Gate.Key(text.Contains("⏎") ? "enter" : "", page8, out why8), why8); Weigh(Gate.Line(text, page8, out why8), why8); Ours(page8); Unchanged(page8); if (text.Contains("⏎")) Enter(page8); string want8 = Flat(text);
                if (want8.Length > 0 && SaveAs.Insert(page8.Handle, text.Replace("⏎", "\r\n"))) for (long t = Clock.Ms; Clock.Ms - t < 400; Nap.Till(8)) if (Flat(SaveAs.All(page8.Handle) ?? "").IndexOf(want8, StringComparison.OrdinalIgnoreCase) >= 0) return;
            }
            var f = reader.Focused(); if (f != null && f.Password) throw new Miss("这是密码框，要由用户自己输入");
            var d = f != null && Months(f.Name) >= 0 ? day.Match(text) : Match.Empty; if (d.Success) { Ours(Windows.Describe(Native.GetForegroundWindow())); if (Calendar(Point.Empty, null, int.Parse(d.Groups[1].Value), int.Parse(d.Groups[2].Value), int.Parse(d.Groups[3].Value), o)) { picked = Clock.Ms; return; } }
            var front = Windows.Describe(Native.GetForegroundWindow()); string why; Weigh(Gate.Key(text.Contains("⏎") ? "enter" : "", front, out why), why); Weigh(Gate.Line(text, front, out why), why); Ours(front); Unchanged(front); if (text.Contains("⏎")) Enter(front);
            string want = Flat(text); bool tells = want.Length > 0 && f != null && (f.Kind == "输入框" || f.Kind == "文档" && !browsers.Contains(front.App));
            string had = whole && tells ? Flat(f.Value) : ""; Func<string, bool> left = has => had.Length > 0 && had != want && !want.Contains(had) && has.Contains(had);       // the old words are still there
            string was = tells ? f.Value : null; Func<bool> arrived = () => { var now = reader.Focused(); return now != null && now.Kind == f.Kind && now.Value != was && Flat(now.Value).IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0; };       // typing is slow on purpose: at 3 ms a sign, commas changed places with the letters before them
            for (int tries = whole && tells && f.Kind == "输入框" && !text.Contains("⏎") ? -1 : 0; tries < (whole && tells ? 3 : 1); tries++)
            {
                if (tries == -1) { if (!reader.Put(text)) continue; for (long t = Clock.Ms; Clock.Ms - t < 160; Nap.Till(20)) { var now = reader.Focused(); if (now == null || now.Kind != f.Kind) break; if (Bare(Flat(now.Value)) == Bare(want)) return; } Hand.Press("ctrl+a"); Nap.Fixed(20); continue; }
                if (tries == 1) { Hand.Press("ctrl+end"); Hand.Press("ctrl+shift+home"); Nap.Fixed(30); }       // programs of the older kind do not know ctrl+a
                if (tries == 2) { var last = reader.Focused(); if (last == null || !left(Flat(last.Value)) || !reader.Put(text)) break; } else if (tries == 0 && tells && string.Equals(front.App, "notepad", StringComparison.OrdinalIgnoreCase) && SaveAs.Insert(front.Handle, text.Replace("⏎", "\r\n"))) { } else if (text.Length <= (tells ? 30 : 160) || !Hand.Paste(text, tells ? arrived : null)) Hand.Type(text);
                // The field itself is the first to say what has arrived.
                for (long t = Clock.Ms; tells && Clock.Ms - t < 500; Nap.Till(12)) { var now = reader.Focused(); if (now == null || now.Kind != f.Kind) { tells = false; break; } string has = Flat(now.Value); if (whole && f.Kind == "输入框" ? Bare(has) == Bare(want) : has.IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0) return; }
            }
            if (!whole && tells && !text.Contains("⏎") && text.Length > 1 && text.Length <= 160)       // as long as it should be, and not the same: a sign has gone wrong on the way. It is marked and put in once more, in one piece
            {
                var now = reader.Focused(); if (now != null && now.Kind == f.Kind && was != null && now.Value.Length == was.Length + text.Length && now.Value != was) { for (int i = 0; i < text.Length; i++) Hand.Press("shift+left"); if (Hand.Paste(text, arrived) && arrived()) { Add(o, "有个字打错了，已经重新写对"); return; } }
            }
            if (whole && tells) { var last = reader.Focused(); if (last != null && last.Kind == f.Kind && left(Flat(last.Value))) throw new Miss("框里原来的字去不掉，现在是「" + Yanzi.Scene.Cut(last.Value, 80) + "」"); }
            var c = eye.Settle(before, 260, 90, 900); if (c.Cells == 0) { Add(o, "画面没有变化，可能没有输入进去"); if (f == null || f.Kind != "输入框" && f.Kind != "文档") o.Break = true; return; }
            f = reader.Focused(); if (f == null || f.Value.Length == 0) return;
            string got = Flat(f.Value); if (want.Length > 0 && got.IndexOf(want, StringComparison.OrdinalIgnoreCase) < 0) Add(o, "框里现在是「" + Yanzi.Scene.Cut(f.Value, 80) + "」");
        }

        /// <summary>Pasted or copied once too often: the same thing twice in a row, and nothing else. Doubled words and figures such as 88 are ordinary.</summary>
        static string Twice(string s)
        {
            s = Bald(s); var m = s.Length > 400 ? Match.Empty : Regex.Match(s, @"^(.+?)(?:\s*\1)+$", RegexOptions.Singleline); if (!m.Success) return null; string one = m.Groups[1].Value.Trim(); int n = one.Length == 0 ? 0 : Regex.Matches(s, Regex.Escape(one)).Count;
            return n < 2 || one.Length < 4 && Regex.IsMatch(one, @"^[\d\u4e00-\u9fffA-Za-z.\-_=*#]+$") ? null : "注意：内容是「" + Yanzi.Scene.Cut(one, 30) + "」重复了 " + n + " 遍，目标没说要重复就是多粘了";
        }

        static string Bare(string s) { return Regex.Replace(s, @"[-,()（）. ]+", "").ToLowerInvariant(); }        // many fields add dashes and commas of their own
        static string Flat(string s) { return Regex.Replace(s, @"[\s⏎]+", ""); }

        Point Real(Point frame) { return new Point(frame.X * eye.ScreenW / eye.W, frame.Y * eye.ScreenH / eye.H); }
        Point Small(Point real) { return new Point(real.X * eye.W / eye.ScreenW, real.Y * eye.H / eye.ScreenH); }

        /// <summary>Turns e12, a name or a coordinate into a point on the screen, and refuses when the screen there is no longer what the model saw.</summary>
        bool filling;       // a box is wanted, not the button that has the same name
        static bool Box(Item i) { return i.Kind == "输入框" || i.Kind == "下拉框" || i.Kind == "复选框" || i.Kind == "单选"; }
        static readonly string[][] twins = { new[] { "查找目标", "查找内容", "搜索内容", "findwhat", "查找" }, new[] { "替换为", "替换成", "替换内容", "replacewith", "替换" } };

        /// <summary>The boxes of "find and replace" have another name in each version of a program. null when it is about something else.</summary>
        /// <summary>A word that was clicked and is no field: what is typed now would go nowhere, or somewhere else.</summary>
        void Fillable()
        {
            bool press8 = aimed != null && aimed.Kind == "按钮"; if (aimed == null || !press8 && !Regex.IsMatch(aimed.Kind, "^(文字|列表项|链接|菜单项|标签页)$")) return; Nap.Fixed(60); var on = reader.Focused(); if (press8 && (on == null || !Regex.IsMatch(on.Kind, "^(按钮|数据项)$"))) return; if (!press8 && on != null && Regex.IsMatch(on.Kind, "^(输入框|下拉框|数字框|文档|数据项)$")) return; if (press8 && on.Kind == "数据项") Shut();
            var can = reader.Read(900).Items.Where(i => !i.Disabled && (i.Kind == "输入框" || i.Kind == "下拉框") && i.Name.Length > 0).Select(i => "「" + Bald(i.Name) + "」").Distinct().Take(12).ToList(); throw new Miss("「" + Bald(aimed.Name) + "」是" + aimed.Kind + "，不能填" + (can.Count > 0 ? "，能填的有：" + string.Join("、", can) : ""));
        }

        Item Twin(string target)
        {
            string want = Key(target.Trim(' ', '「', '」', '"')).TrimEnd(':'); var group = twins.FirstOrDefault(g => g.Contains(want)); if (group == null) return null;
            for (long t = Clock.Ms; Clock.Ms - t < 2600; Nap.For(60)) { var s = reader.Read(900); var it = s.Items.FirstOrDefault(i => i.Kind == "输入框" && group.Contains(Key(i.Name).TrimEnd(':'))); if (it != null) return it; if (Clock.Ms - t > 800 && !s.Partial) break; } return null;
        }

        Point Place(string target, out string name, bool words = false)
        {
            var m = numbered.Match(target); name = ""; aimed = null;
            if (m.Success)
            {
                int id = int.Parse(m.Groups[1].Value); var i = Scene.Items.FirstOrDefault(x => x.Id == id && !x.Words); if (i == null) throw new Miss("清单里没有 " + target); i = Core(i, Scene.Items);
                name = i.Name; aimed = i; var on8 = Windows.Describe(Native.GetForegroundWindow()); if (Scene.Front.Handle != IntPtr.Zero && on8.Handle != Scene.Front.Handle && !on8.Popup && on8.App == Scene.Front.App && on8.Class == Scene.Front.Class && on8.Title == Scene.Front.Title && Windows.Shown(Scene.Front.Handle))       // a second window of the same kind has come since the look: the number is that of the first one
                {
                    var same8 = reader.Read(900).Items.Where(x => x.Kind == i.Kind && x.Name == i.Name).ToList(); if (same8.Count != 1 || i.Name.Length == 0) throw new Miss("前面换成了另一个「" + Yanzi.Scene.Cut(on8.Title, 40) + "」窗口，" + target + " 是先前那个窗口的编号，重新看一眼"); aimed = same8[0]; return Aim(same8[0]);
                }
                var s = Small(i.Center); if (Seen == null || Eye.Same(Seen, eye.Latest, s, 14, 8)) return Aim(i);
                var again = reader.Read(900).Items.Where(x => x.Kind == i.Kind && x.Name == i.Name).OrderBy(x => Math.Abs(x.Box.X - i.Box.X) + Math.Abs(x.Box.Y - i.Box.Y)).FirstOrDefault();
                if (again == null) throw new Miss(target + "「" + i.Name + "」已经不在屏幕上了");
                aimed = again; return Aim(again);
            }
            m = spot.Match(target);
            if (m.Success)
            {
                int x = Math.Min(999, int.Parse(m.Groups[1].Value)), y = Math.Min(999, int.Parse(m.Groups[2].Value)); var p = new Point(x * eye.ScreenW / 1000, y * eye.ScreenH / 1000);
                if (Seen != null && !Eye.Same(Seen, eye.Latest, Small(p), 12, 10)) throw new Miss("那个位置的画面已经变了，重新看一眼");
                var under = Scene.Items.Where(i => !i.Words && i.Box.Contains(p)).OrderBy(i => i.Box.Width * i.Box.Height).FirstOrDefault(); if (under != null) name = under.Name;
                return p;
            }
            var fixed1 = Cornered(target); if (fixed1 != null) { aimed = new Item { Kind = "画面", Name = target, Box = new Rectangle(fixed1.Value.X - 1, fixed1.Value.Y - 1, 2, 2) }; return fixed1.Value; }
            if (!filling && !words) { var nav = Burger(target); if (nav != null) { name = nav.Name; aimed = nav; return Aim(nav); } Unfold(target); } var hit = (filling ? Searched(target) ?? Twin(target) : null) ?? Named(target, 3500, words); if (hit == null && !filling && !words) hit = Deeper8(target); if (hit == null) { var menu = Menu(reader.Read(900)); throw new Miss(menu.Count > 0 ? "打开的菜单里没有「" + target + "」，有的是：" + string.Join("、", menu.Take(24)) : "屏幕上没有找到「" + target + "」" + (reader.Read(900).Items.Any(i => i.Kind == "树节点") ? "。要是在左边的树里，就从看得到的那一层写起：tree 上一层 > 下一层 > " + target.Trim('「', '」') : "")); }
            if (hit.Kind != "画面" && Clock.Ms - eye.MovedAt < 110) { eye.Rest(64, 600); hit = Named(target, 500, words) ?? hit; }       // a menu that is still unfolding: take the place where it comes to rest
            name = hit.Name; aimed = hit; if (Environment.GetEnvironmentVariable("YANZI_TIMES") != null) Console.WriteLine("  at " + hit.Kind + "「" + hit.Name + "」 " + hit.Box); return Aim(hit);
        }

        bool dragging; static readonly Regex corners = new Regex(@"^(?:在)?(?:画布|图片|照片|画面|图|画)?\s*(?:的|上的?|里的?)?\s*(?<w>左上角?|右上角?|左下角?|右下角?|正?中(?:间|央|心))(?:处|位置|的?空白处?)?$");
        internal static bool Corner(string target) { return corners.IsMatch(target.Trim(' ', '「', '」', '"')); }

        /// <summary>A corner or the middle of the picture in Paint, which can be worked out. Words need room to the right and below, so for a click only the upper left corner is certain.</summary>
        Point? Cornered(string target)
        {
            var m = corners.Match(target.Trim(' ', '「', '」', '"')); if (!m.Success) return null; string w = m.Groups["w"].Value; if (!dragging && !w.StartsWith("左上", StringComparison.Ordinal)) return null; var front = Windows.Describe(Native.GetForegroundWindow()); if (!string.Equals(front.App, "mspaint", StringComparison.OrdinalIgnoreCase) || Dialog(front)) return null;
            var paper = reader.Read(900).Items.Where(i => i.Kind == "区域").OrderByDescending(i => (long)i.Box.Width * i.Box.Height).FirstOrDefault(); if (paper == null || paper.Box.Width < 40 || paper.Box.Height < 40) return null; var b = paper.Box; int dx = Math.Max(5, Math.Min(24, b.Width / 40)), dy = Math.Max(5, Math.Min(24, b.Height / 40));
            return new Point(w[0] == '左' ? b.X + dx : w[0] == '右' ? b.Right - dx : b.X + b.Width / 2, w.IndexOf('上') > 0 ? b.Y + dy : w.IndexOf('下') > 0 ? b.Bottom - dy : b.Y + b.Height / 2);
        }

        /// <summary>What an open menu offers, the innermost one first. Empty when there is none; the bar at the top of a window does not count.</summary>
        static List<string> Menu(Scene s)
        {
            return s.Items.Where(i => i.Kind == "菜单项" && i.Name.Length > 0).GroupBy(i => i.Window.ToInt64() + "/" + i.Box.X / 12).Where(g => g.Select(i => i.Box.Y / 8).Distinct().Count() >= 3).OrderByDescending(g => g.Max(i => i.Box.X)).SelectMany(g => g).Select(i => Bald(i.Name)).Distinct().ToList();
        }

        /// <summary>An entry of a list on a page is as wide as its column, and the link in it only as wide as its words. Beside the words a click does nothing.</summary>
        static Item Core(Item i, List<Item> all)
        {
            if (i.Kind != "列表项") return i; var l = all.Where(o => o != i && (o.Kind == "链接" || o.Kind == "按钮") && o.Window == i.Window && !o.Disabled && Key(o.Name) == Key(i.Name)).ToList();
            return l.FirstOrDefault(o => i.Box.Contains(o.Center)) ?? (l.Count == 1 && Math.Abs(l[0].Center.Y - i.Center.Y) < Math.Max(60, i.Box.Height * 2) ? l[0] : i);       // a page may push the link of an entry to the edge, away from the entry itself
        }

        static Point Aim(Item i)
        {
            if (i.Disabled) throw new Miss("「" + i.Name + "」是灰色的，现在不能点");
            if (i.Kind == "列表项" && i.Box.Width > i.Box.Height * 4 && Windows.Describe(Native.GetAncestor(i.Window, 2)).Class == "CabinetWClass") return new Point(i.Box.X + i.Box.Height * 5 / 4, i.Center.Y);       // a file's line is longer than its name, and beside the name the click belongs to the folder
            return i.Kind == "复选框" || i.Kind == "单选" ? new Point(i.Box.X + Math.Min(i.Box.Width / 2, 14), i.Center.Y) : i.Center;
        }

        static string Key(string s) { return Regex.Replace(s.Replace('º', '度').Replace('˚', '度').Replace('°', '度').Normalize(System.Text.NormalizationForm.FormKC), @"\(&?\w\)|&|…|\.\.\.|[\s\u200B-\u200F\u2060\uFEFF]+", "").ToLowerInvariant(); }

        static readonly Regex address = new Regex("^(地址和搜索栏|地址栏|address and search bar|address bar)", RegexOptions.IgnoreCase);
        static int Fit(Item i, string want, bool words, string exact = null)
        {
            string n = Key(i.Name); int score; if (i.Kind == "输入框" && address.IsMatch(i.Name) && !Regex.IsMatch(want, "地址|网址|address|url", RegexOptions.IgnoreCase)) return 0;
            if (n == want) score = i.Name.Trim() == exact ? 106 : 100; else if (n.StartsWith(want, StringComparison.Ordinal)) score = 70; else if (want.Length > 1 && n.Contains(want)) score = 50; else if (Key(i.Value) == want) score = 40; else return 0;
            if (words) return i.Kind == "文档" || i.Kind == "标签页" ? 0 : score + (i.Words ? 8 : 0);
            return Math.Max(1, score + (i.Words ? 0 : 8) + (i.Disabled ? -30 : 0) + (i.Kind == "文档" ? -60 : 0) - Math.Min(9, n.Length / 12));
        }

        /// <summary>When a value is wanted, the field that holds one comes before the label beside it.</summary>
        static readonly Regex sort = new Regex("(输入框|文本框|搜索框|下拉框|复选框|框|栏|按钮|按键|链接|图标|标签页|选项|工具|box|field|button|link|icon|tab)$");

        static int Rank(Item i, string want, bool words, bool only, string exact)
        {
            int f = Fit(i, want, words, exact); var m = sort.Match(want.EndsWith("搜索框", StringComparison.Ordinal) ? want.Substring(0, want.Length - 1) + "栏" : want);
            if (m.Success && m.Index > 0)       // "the search box" is a box called search
            {
                int g = Fit(i, want.Substring(0, m.Index), words); bool right = Regex.IsMatch(m.Value, "框|栏|box|field") ? i.Kind == "输入框" || i.Kind == "下拉框" || i.Kind == "复选框" || i.Kind == "数字框" : Regex.IsMatch(m.Value, "按|链接|图标|button|link|icon") ? i.Kind == "按钮" || i.Kind == "链接" || i.Kind == "菜单项" : true;
                if (g > 0 && right) f = Math.Max(f, g - 5);
            }
            return f > 0 && only && i.Value.Trim().Length > 0 && Key(i.Value) != Key(i.Name) ? f + 12 : f;
        }

        static readonly Regex sum = new Regex(@"^[\d\s.,()+\-*/×÷−=%]*\d[\s)%]*[+\-*/×÷−]\s*[\d(][\d\s.,()+\-*/×÷−=%]*$"), moded = new Regex(@"^(.+?)\s*(?:(?:计算器|转换器)?模式|(?:Calculator |Converter )?mode)$", RegexOptions.IgnoreCase);

        /// <summary>A calculator stays in the mode it was last used in. A sum typed into one that counts days goes nowhere, and the standard one does not put multiplication first.</summary>
        string Mode(string text)
        {
            var front = Windows.Describe(Native.GetForegroundWindow()); if (front.Title != "计算器" && front.Title != "Calculator" || !sum.IsMatch(text.Trim())) return null; bool mixed = Regex.IsMatch(text, @"[+\-−].*[*/×÷]|\(|[*/×÷].*[+\-−].*[*/×÷]");
            if (front.App == "win32calc")
            {
                Func<bool> full = () => reader.Read(900).Items.Any(i => i.Kind == "按钮" && Regex.IsMatch(Bald(i.Name), "^(正弦|sin|sine)$", RegexOptions.IgnoreCase)); if (!mixed || full()) return null;
                Hand.Press("alt+2"); for (long t = Clock.Ms; Clock.Ms - t < 1500; Nap.Till(60)) if (full()) { eye.Settle(eye.Latest, 160, 100, 700); return "计算器先换成了「科学型」，这样先乘除后加减"; } return null;
            }
            Func<string> now = () => reader.Read(900).Items.Select(i => moded.Match(Bald(i.Name))).Where(m => m.Success && m.Groups[1].Value != "计算").Select(m => m.Groups[1].Value.Trim()).FirstOrDefault() ?? ""; string was = now(); if (was.Length == 0 || day.IsMatch(text) && Regex.IsMatch(was, "日期|Date", RegexOptions.IgnoreCase)) return null;       // 2026/5/5 is a day there, not a sum
            if (Regex.IsMatch(was, "^(科学|Scientific)$") || Regex.IsMatch(was, "^(标准|Standard)$") && !mixed) return null;
            Hand.Press(mixed ? "alt+2" : "alt+1"); for (long t = Clock.Ms; Clock.Ms - t < 1500; Nap.For(60)) { string s = now(); if (s.Length > 0 && s != was) { eye.Settle(eye.Latest, 160, 100, 700); return "计算器原来停在「" + was + "」，先换成了「" + s + "」"; } } return null;
        }

        bool leads;     // what is being typed is only an address or something to search for
        bool hurry;     // the window is known to be complete, so what is not there now will not come

        /// <summary>"get A、B、C": the names one by one. null when it is a single name.</summary>
        static string[] Several(string target)
        {
            string s = Regex.Replace(target, @"[」""]\s*[、，,和]\s*[「""]", "、").Trim('「', '」', '"', ' '); if (!s.Contains("的")) s = Regex.Replace(s, @"(?<=[、，,][^、，,]{1,30})\s*(?:和|以及|与|及)\s*(?=[^、，,]{2,30}$)|\s+(?:和|以及|与|及)\s+", "、"); var parts = Regex.Split(s, @"\s*[、，,]\s*").Select(x => x.Trim()).Where(x => x.Length > 0).ToArray(); return parts.Length > 1 && parts.Length <= 8 && parts.All(p => p.Length <= 30) ? parts : null;
        }

        static readonly string[][] same = { new[] { "设备名称", "计算机名称", "计算机名", "电脑名称", "电脑名", "主机名", "系统名称", "devicename", "computername" }, new[] { "机带ram", "已安装的内存", "已安装的物理内存(ram)", "内存大小", "内存", "installedram" }, new[] { "处理器", "cpu", "processor" }, new[] { "逻辑处理器", "虚拟处理器", "logicalprocessors", "virtualprocessors" }, new[] { "显示结果", "计算结果", "结果", "答案", "得数", "result" } };

        /// <summary>Buttons that this Windows calls something else than people do.</summary>
        static readonly string[][] buttons = { new[] { "重设大小和倾斜", "重新调整大小", "调整大小", "重设大小", "图像大小", "调整图像大小", "resizeandskew", "resize" }, new[] { "提取", "解压缩", "解压", "开始解压", "extract" }, new[] { "纯色", "实心填充", "纯色填充", "实心", "solidcolor" } };

        /// <summary>`end` in a file that was just opened is the end of its first line. When the goal wants something added at the end of the file, that is what is meant.</summary>
        List<string> Strokes(string keys, Outcome o)
        {
            var l = keys.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList(); var w = Windows.Describe(Native.GetForegroundWindow());
            if (l.Count > 0 && l[0].Equals("end", StringComparison.OrdinalIgnoreCase) && string.Equals(w.App, "notepad", StringComparison.OrdinalIgnoreCase) && !w.Title.StartsWith("*", StringComparison.Ordinal) && Regex.IsMatch(Goal, "末尾|最后|结尾|追加|最下面|文末") && !Regex.IsMatch(Goal, @"第\s*[一二三四五六七八九十\d]+\s*行|每一?行|这一?行|那一?行")) { l[0] = "ctrl+end"; Add(o, "光标到了全文的最后"); }
            return l;
        }

        /// <summary>Tells when a label is what the goal calls something else.</summary>
        string Called(string asked) { string key = Key(asked).TrimEnd(':', '：'); var group = same.FirstOrDefault(g => g.Contains(key)); if (group == null || Key(Goal).Contains(key)) return ""; string other = group.Where(x => x != key && Key(Goal).Contains(x)).OrderByDescending(x => x.Length).FirstOrDefault(); return other == null ? "" : "（就是目标里说的「" + other + "」，这里叫「" + asked.Trim(' ', '「', '」', '"') + "」）"; }

        static readonly Regex calling = new Regex(@"^(.+?)\s*(?:的?\s*值)?\s*(?:为|是|叫做?|记为|记作|存为|存成|作为|=|＝|->|→)?\s*\{\s*([^{}.:：]{1,24}?)\s*\}$");      // get 设备名称 为 {名字}
        static readonly Regex crossing = new Regex(@"^[「""]?(.+?)[」""]?\s*(?:这一|那一|所在)?(?:行|条)?(?:里|中)?\s*的\s*[「""]?([^的「」""]+?)[」""]?\s*(?:(?:这一|那一)?(?:列|栏))?(?:\s*的?值)?$");      // 「.tokyo」行的 TLD Manager
        /// <summary>2550 × 1600 (推荐): what Settings thinks of a value is no part of it.</summary>
        string Unmarked8(string v) { return Regex.IsMatch(Goal, "推荐|recommended", RegexOptions.IgnoreCase) ? v : Regex.Replace(v, @"(?<=\S)\s*[（(]\s*(?:推荐|建议|Recommended)\s*[）)]\s*$", "", RegexOptions.IgnoreCase); }
        static readonly Regex tail6 = new Regex(@"^[「""]?(\S.*?)[」""]?\s+[「""]?([^\s「」""]{2,12})[」""]?$");
        static readonly Regex possessive = new Regex(@"^[「""]?(.+?)[」""]?\s*的\s*[「""]?([^的「」""]+)[」""]?$");
        static readonly Regex drive = new Regex(@"(?<![A-Za-z])([A-Za-z])\s*(?:盘|[:：](?=\s|的|$))");      // people say "C 盘", Windows writes "(C:)"

        /// <summary>The label that says the same in other words: 版本号 for "Windows 版本号", 设备名称 for 电脑名称. null when there is none.</summary>
        string Akin(string asked)
        {
            string key = Key(asked); Func<string, string> han = x => Regex.Replace(x, @"[^\u4e00-\u9fff]", ""); string want = han(key); var front = Windows.Describe(Native.GetForegroundWindow()); if (Web(front)) return null; var here8 = reader.Read(900).Items; bool vast8 = Clock.Ms - reader.TiredAt < 10000 && reader.TiredAt > 0 || front.Class != "ApplicationFrameWindow" && front.Class != "WinUIDesktopWin32WindowClass" && (reader.Lasts8 > 400 || here8.Count > 100);       // the list of processes: going through what it holds out of view once took seven seconds
            var words = here8.Concat(vast8 ? new List<Item>() : reader.Away(front, false)).Where(i => i.Kind == "文字").Select(i => Bald(i.Name).TrimEnd(':', '：')).Where(n => n.Length > 0).Distinct().ToList();
            var disk = drive.Match(asked); if (disk.Success) { string mark = "(" + disk.Groups[1].Value.ToUpperInvariant() + ":)"; var it = reader.Read(900).Items.FirstOrDefault(i => i.Kind == "列表项" && Bald(i.Name).EndsWith(mark, StringComparison.Ordinal)); if (it != null) return it.Name; }
            var group = same.FirstOrDefault(g => g.Contains(key)); if (group != null) { string hit = words.FirstOrDefault(n => group.Contains(Key(n))); if (hit != null) return hit; }
            return want.Length < 3 ? null : words.Where(n => { string k = han(Key(n)); return k.Length >= 2 && k.Length * 2 >= want.Length && want.EndsWith(k, StringComparison.Ordinal); }).OrderByDescending(n => han(Key(n)).Length).FirstOrDefault();
        }

        /// <summary>A line of a list with columns that has exactly this name. A field further down often shows the same name again, without what belongs to it.</summary>
        Item Rowed(string name)
        {
            string want = Key(name); if (want.Length == 0) return null; var all = reader.Read(900).Items; foreach (var i in all.Where(x => (x.Kind == "列表项" || x.Kind == "数据项") && Key(x.Name) == want)) { Under(i, all); if (i.Cells != null && i.Heads != null && i.Heads.Length > 1) return i; }
            var other = Twin9(all, name, x => x.Kind == "列表项" || x.Kind == "数据项"); if (other != null) { Under(other, all); if (other.Cells != null && other.Heads != null && other.Heads.Length > 1) return other; twin9 = null; } return null;
        }

        readonly Dictionary<string, long> barren8 = new Dictionary<string, long>();
        /// <summary>Going through all that a large window holds out of view takes seconds. What was not there a moment ago is not looked for again as long as nothing has been pressed.</summary>
        bool Reveal8(string key, Func<Item, int> fit)
        {
            string at = Native.GetForegroundWindow() + "|" + key; long last; if (barren8.TryGetValue(at, out last) && last > Hand.At && Clock.Ms - last < 9000) return false; long t = Clock.Ms; bool got = reader.Reveal(fit); if (!got && Clock.Ms - t > 500) barren8[at] = Clock.Ms; return got;
        }

        static readonly Regex closes10 = new Regex(@"^(?:关闭|关掉|关上|close|dismiss|[x×✕✖])(?:广告|提示|弹窗| ?ads?)?$", RegexOptions.IgnoreCase);
        internal static readonly Regex takes10 = new Regex(@"^(?:accept|allow|agree(?: to)?|i (?:accept|agree)|同意|接受|允许)(?: ?(?:all|全部|所有))?(?: ?(?:cookies?|并(?:继续|关闭)|(?:and|&) (?:continue|close)))?$|^(?:全部|所有)(?:接受|同意|允许)$", RegexOptions.IgnoreCase), spares10 = new Regex(@"^(?:reject|decline|refuse|deny|disagree)(?: ?(?:all|optional|non.?essential))?(?: cookies?)?$|^(?:(?:use |accept |allow )?only |use )?(?:strictly )?(?:necessary|essential|required)(?: cookies)?(?: only)?$|^(?:全部)?拒绝(?:全部|所有|非必要)?(?: ?cookies?)?$|^(?:仅|只)(?:使?用|限|接受|允许)?(?:必要|必需).{0,8}$|^continue without accepting$", RegexOptions.IgnoreCase);
        /// <summary>Whether a button gives a web site leave to gather what it likes about the person. That is theirs to give: refusing is what is done unasked.</summary>
        bool Cookies(string name, IEnumerable<Item> all) { return takes10.IsMatch((name ?? "").Trim()) && !Regex.IsMatch(Goal ?? "", "cookie|接受|同意|accept|agree", RegexOptions.IgnoreCase) && all.Any(i => (i.Name ?? "").IndexOf("cookie", StringComparison.OrdinalIgnoreCase) >= 0); }
        static Item Spare(IEnumerable<Item> all) { return all.FirstOrDefault(i => !i.Disabled && !i.Words && spares10.IsMatch((i.Name ?? "").Trim())); }
        const string cookies10 = "这是同意网站收集信息的按钮，他没有说要同意，不点。页面上没有「拒绝」，就到「管理」「设置」（Manage、Settings）里拒绝；挡不着要做的事就不管它";
        Item Named(string name, int ms, bool words = false, bool only = false)       // only: from the list, never by pointing at the picture
        {
            string want = Key(name); if (want.Length == 0) return null; long t = Clock.Ms; int seen = 0; bool scrolled = false, opened = false, turned = false, far = false, asked8 = false;       // far: a long page, whose text has said already what is on it
            while (true)
            {
                var all = reader.Read(1200); var page = Web(all.Front) ? Sheet(all, all.Front.Handle) : null; bool shut10 = page != null && closes10.IsMatch(name.Trim()); /* 「关闭」 on a page is the button of the advertisement or the notice, never the tab or the window that the page is in */ if (page != null && !words && !only && Cookies(name, all.Items)) { var spare = Spare(all.Items); if (spare != null) return spare; throw new Miss(cookies10); } var best = all.Items.Where(i => !(page != null && !page.Box.Contains(i.Center) && (shut10 || i.Kind == "输入框" && Key(i.Name) == "搜索框"))).Select(i => new { i, f = Rank(i, want, words, only, name.Trim()) }).Where(x => x.f > 0).Select(x => new { x.i, f = x.f + (page != null && x.i != page && page.Box.Contains(x.i.Center) ? 80 : 0) + (filling && Box(x.i) ? 60 : 0) }).OrderByDescending(x => x.f).FirstOrDefault();
                if (!asked8 && !only && Web(all.Front) && (best == null || filling && !(Box(best.i) && Key(best.i.Name) == want))) { asked8 = true; var blank = reader.Blank(i => Key(i.Name) == want ? 100 : filling ? Fit(i, want, false) : 0); if (blank != null) { eye.Settle(eye.Latest, 160, 90, 700); return blank; } }
                if (best != null) return only ? best.i : Core(best.i, all.Items);
                if (!scrolled) { scrolled = true; int into = Web(all.Front) ? reader.Into(name.Trim()) : -2; far = into != -2; bool both8 = !far && Regex.IsMatch(name, "[A-Za-z]{3}|[\u4e00-\u9fff]{2}"); if (both8) turned = true;       // the same thing in the other language is looked for on the same way through
                    if (into == 1 || !far && Reveal8(want + (words ? "|w" : ""), i => { int f = Fit(i, want, words); return f > 44 || !both8 ? f : Tongue.Twin(i.Name, name) ? 45 : f; })) { eye.Settle(eye.Latest, 260, 110, 900); continue; } }
                var other = Twin9(all.Items, name.Trim(), i => words || !i.Words); if (other != null) return only ? other : Core(other, all.Items); if (!turned) { turned = true; if (!far && Regex.IsMatch(name, "[A-Za-z]{3}|[\u4e00-\u9fff]{2}") && Reveal8(want + "|t", i => Tongue.Twin(i.Name, name) ? 100 : 0)) { eye.Settle(eye.Latest, 260, 110, 900); continue; } }
                var group = buttons.FirstOrDefault(g => g.Contains(want)); var alt = group == null ? null : all.Items.Where(i => !i.Words && !i.Disabled).Select(i => new { i, f = group.Max(g => Fit(i, g, false)) }).Where(x => x.f >= 60).OrderByDescending(x => x.f).FirstOrDefault(); if (alt != null) return alt.i;
                if (Clock.Ms - t > 450 && Clock.Ms - eye.MovedAt > 250 && Menu(all).Count > 0) return null;       // a menu is open and says what it has
                if (!only && !opened && !words && Clock.Ms - t > 120 && !Web(all.Front))       // kept under a button that has a part of its name: opened, and looked into
                {
                    opened = true; string by = reader.Expand(n => { string k = Key(n); return k.Length >= 2 && k.Length < want.Length && want.Contains(k); }); if (by != null) { for (long u = Clock.Ms; Clock.Ms - u < 1200; Nap.Till(60)) if (reader.Read(900).Items.Any(i => !i.Words && Fit(i, want, words) > 0)) { eye.Settle(eye.Latest, 90, 90, 600); break; } if (reader.Read(900).Items.Any(i => !i.Words && Fit(i, want, words) > 0)) continue; Hand.Press("esc"); eye.Settle(eye.Latest, 150, 90, 600); }
                }
                // Not in the list: many programs draw their own buttons. Let the model point at it in the picture, now and once more at the end.
                if (only) { if (hurry && Clock.Ms - t > 120 || Clock.Ms - t > ms || Still6(t, 1200) && !Windows.Busy()) return null; Nap.Till(90); continue; }       // at rest: waiting longer brings nothing
                if (seen == 0 && Clock.Ms - t > 250 || seen == 1 && Clock.Ms - t > ms - 900) { seen++; var p = Spot(name); if (p != null && shut10 && !page.Box.Contains(p.Value)) p = null; if (p != null) return new Item { Kind = "画面", Name = name, Box = new Rectangle(p.Value.X - 1, p.Value.Y - 1, 2, 2) }; }
                if (Clock.Ms - t > ms) return null;
                Nap.Till(120);
            }
        }

        /// <summary>Waits for some words to show up. Gives up early once nothing has moved for a while and no program is busy, because then waiting longer would not bring them.</summary>
        /// <summary>Whether nothing has moved for a while. A program that was too busy to answer stands still as well, so it gets more time once it is back.</summary>
        bool Still6(long since, int ms) { return Rested(eye.Told ? Math.Min(since, Math.Max(Hand.At, Math.Max(eye.MovedAt, opened6))) : since, ms); }       // nothing has moved since the last press, and that is long enough ago
        long opened6;       // when a program or a page was opened last
        bool Rested(long since, int ms) { bool tired = reader.TiredAt > since; return Clock.Ms - Math.Max(Math.Max(since, eye.MovedAt), tired ? reader.TiredAt : 0) > (tired ? Math.Max(ms, 7000) : ms); }

        bool Appears(string text, int ms, int still, HashSet<IntPtr> stale)
        {
            spared8 = false; bool asked = false; akin = null; string want = Key(text), app = Apps.Exe(text), had = null, code = want.Length == 1 && want[0] > 127 ? "u+" + ((int)want[0]).ToString("x4") : null; long t = Clock.Ms, since = t; bool below = false;       // code: a single sign may be named by its number
            while (true)
            {
                if (Enough8 != null && Enough8()) { spared8 = true; return false; } if (app != null && string.Equals(Windows.Describe(Native.GetForegroundWindow()).App, app, StringComparison.OrdinalIgnoreCase)) return true;
                IntPtr front = Native.GetForegroundWindow(); var win = Windows.Describe(front); bool web = Web(win); if (Windows.All().Any(w => (w.Handle == front || !stale.Contains(w.Handle)) && Key(w.Title).Contains(want)) && (!web || reader.Page(front) > 0 && !Turning(win))) return true;
                var s = reader.Read(1200); if (web ? Says(win, want, s) : s.Items.Any(i => Key(i.Name).Contains(want) || Key(i.Value).Contains(want) || code != null && Key(i.Name).Contains(code)) || Rows.Has(front, i => Fit(i, want, false))) return true;
                string now = string.Join("\n", s.Items.Select(i => i.Kind + Regex.Replace(i.Name, @"\d[\d.,:%]*", "#"))); if (now != had || s.Items.Count < 5) { had = now; since = Clock.Ms; }       // a running graph or clock moves all the time and brings nothing new
                if (Clock.Ms - t > 350 && !below) { below = true; int into = web ? reader.Into(text.Trim()) : -2; if (into == 1 || into == -2 && reader.Reveal(i => Fit(i, want, true))) { eye.Settle(eye.Latest, 200, 110, 900); return true; } }      // there already, only out of view
                excuse = web ? Working(win, s) ?? (Turning(win) ? "网页一直在加载" : null) : null; if (Clock.Ms - t > ms || !(excuse != null && Clock.Ms - t < (s.Items.Count > 14 ? 11000 : ms)) && (Rested(web ? Math.Max(t, since) : t, still) || Clock.Ms - Math.Max(since, Math.Min(reader.TiredAt, t + 5000)) > 3 * still) && (!Windows.Busy() || Clock.Ms - t > 9000)) return false;
                if (!asked && !web && Clock.Ms - t > 500 && s.Items.Count > 5) { asked = true; var group = same.FirstOrDefault(g => g.Contains(want)); if (group != null) { akin = s.Items.Select(i => Bald(i.Name).TrimEnd(':', '：')).FirstOrDefault(n => group.Contains(Key(n))); if (akin != null) return true; } }
                Nap.Till(100);
            }
        }

        string akin;        // the word that was there in place of the one waited for
        public Func<bool> Enough8; bool spared8;       // Enough8: somebody knows by now how to go on without it

        /// <summary>A browser that asks something in one window (leave this page?) lets nobody use any other window of its own until that has been answered. The words of the question, or null. It takes no time when nothing is being asked.</summary>
        string Barred9()
        {
            Func<Win, bool> stands = x => x.Popup && x.Title.Length > 0 && browsers.Contains(x.App) && Root9(x.Handle) != x.Handle && strangers.Contains(Root9(x.Handle)); var asks = Windows.All().Where(stands).ToList(); if (asks.Count == 0) return null;
            for (int i = 0; i < 6; i++, Nap.For(110))
            {
                IntPtr f = Native.GetForegroundWindow(), top = Root9(f); if (top == ours9 || !strangers.Contains(top)) continue; if (top != f) { var w = Windows.Describe(f); if (browsers.Contains(w.App)) return w.Title.Length > 0 ? w.Title : "一个提示"; }
                string app = ours9 == IntPtr.Zero ? "" : Windows.Describe(ours9).App; var q = asks.FirstOrDefault(x => string.Equals(x.App, app, StringComparison.OrdinalIgnoreCase)); if (i == 5 && q != null) return q.Title;       // the new window does not come forward at all
            } return null;
        }

        void Switch(string name)
        {
            string want = Key(name); Win best = null;
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (best != null || !Native.IsWindowVisible(h)) return true; int cloaked; if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                var w = Windows.Describe(h); if (w.Title.Length > 0 && w.App != "yanzi" && (Key(w.Title).Contains(want) || Key(w.App) == want)) best = w; return true;
            }, IntPtr.Zero);
            if (best == null)       // it may be a tab of the browser in front
            {
                var tab = Web(Windows.Describe(Native.GetForegroundWindow())) ? reader.Read(900).Items.FirstOrDefault(i => i.Kind == "标签页" && Key(i.Name).Contains(want)) : null; if (tab == null) throw new Miss("没有打开着的「" + name + "」窗口"); Hand.Click(tab.Center, false, 1, null); return;
            }
            Ours(best);
            if (!Windows.Raise(best.Handle)) throw new Miss("「" + best.Title + "」切不到前面来"); if (browsers.Contains(best.App)) { string shut = Barred9(); if (shut != null) throw new Miss("「" + shut + "」这个提示挡住了 " + best.App + "，要他自己点掉。只是看内容就写 read 网址，不用浏览器"); }
        }

        /// <summary>Whether a folder window has got as far as showing the folder, or has the file selected that it was opened for.</summary>
        static bool Listed(IntPtr window, string path) { return Folder.Within(450, false, () => Listed8(window, path)); }
        static bool Listed8(IntPtr window, string path)
        {
            try
            {
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                foreach (dynamic w in shell.Windows()) if ((long)w.HWND == window.ToInt64() && !(bool)w.Busy) { if (path.Length == 0 || File.Exists(path) && (int)w.Document.SelectedItems().Count > 0 || Directory.Exists(path) && string.Equals(((string)w.Document.Folder.Self.Path).TrimEnd('\\'), path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return true; }
            }
            catch (Exception e) { Trace.WriteLine("folder: " + e.Message); }    // then it is waited for like any other window
            return false;
        }

        /// <summary>The program was started once more and its window is still on the way: then the one that has been open all along is not it.</summary>
        static bool Coming8(Win there, DateTime since)
        {
            bool yes = false; foreach (var p in Process.GetProcessesByName(there.App)) using (p) try { if (p.Id != (int)there.Pid && p.StartTime >= since) yes = true; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } return yes;
        }

        void Open(string what, Frame before)
        {
            var begun8 = DateTime.Now; barred9 = null; var old = new HashSet<IntPtr>(Windows.All().Select(w => w.Handle)); IntPtr front = Native.GetForegroundWindow(); Hand.Nudge(); long go = Clock.Ms; opened6 = go; apps.Start(what); opened6 = Clock.Ms; long t = Clock.Ms, since = 0; IntPtr late = IntPtr.Zero; string tail = "", exe = Apps.Exe(what); Func<bool> other = () => exe != null && !string.Equals(Windows.Describe(Native.GetForegroundWindow()).App, exe, StringComparison.OrdinalIgnoreCase);
            var path = Regex.Match(what, @"[a-zA-Z]:\\.*$"); if (path.Success) { tail = Key(path.Value.TrimEnd('\\', '"', '」').Split('\\').Last()); Undo.Watch(path.Value.Trim().TrimEnd('"', '」')); }
            while (Clock.Ms - t < 9000)
            {
                if (Clock.Ms - t > 2200 && Handed != null && Handed()) return; Nap.Till(40); IntPtr now = Native.GetForegroundWindow();
                if (now != front && now != IntPtr.Zero && Windows.Shown(now)) { var w = Windows.Describe(now); if (!w.Popup && !Windows.Bar(w) && !Windows.Shell(w) && !Windows.Notice(w) && w.App != "yanzi" && !(Clock.Ms - t < 2500 && old.Contains(now) && other())) break; }       /* a window of another program that was open before only came forward because the one above it went away */
                var made = Windows.All().FirstOrDefault(w => !old.Contains(w.Handle) && !w.Popup && w.Title.Length > 0 && w.App != "yanzi");
                if (made != null) { if (late != made.Handle) { late = made.Handle; since = Clock.Ms; } else if (Clock.Ms - since > 300) { Windows.Raise(late); break; } }      // opened behind another window
                else if (Clock.Ms - t > 900 && Eye.Diff(before, eye.Latest).Cells > 6 && Clock.Ms - eye.MovedAt > 60 && !other()) break;        // an open window took it, such as a new browser tab. Anything else that moved meanwhile was not it
                else if (Clock.Ms - t > 700 && !what.Contains("://"))     // it was open already
                {
                    string name = tail.Length > 0 ? tail : Key(what); bool settings = what.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase);
                    var there = Windows.All().FirstOrDefault(w => !w.Popup && !Windows.Bar(w) && !Windows.Shell(w) && w.App != "yanzi" && (settings ? w.Title == "设置" || w.Title == "Settings" : name.Length > 1 && Key(w.Title).StartsWith(name, StringComparison.Ordinal)));
                    if (there == null && tail.Length == 0 && !settings && Clock.Ms - t > 2500) { string self = exe ?? (Regex.IsMatch(what, @"^[\w-]{2,30}(?:\.exe)?$") ? Regex.Replace(what, @"\.exe$", "", RegexOptions.IgnoreCase) : null); if (self != null) there = Windows.All().FirstOrDefault(w => !w.Popup && w.Title.Length > 0 && string.Equals(w.App, self, StringComparison.OrdinalIgnoreCase)); }       // it has only this one window
                    if (there != null && tail.Length == 0 && old.Contains(there.Handle) && Clock.Ms - t < 5000 && Coming8(there, begun8)) continue;       /* a file that is already on the screen is what was asked for */ if (there != null && (there.Handle == Native.GetForegroundWindow() || Windows.Raise(there.Handle))) { strangers.Remove(there.Handle); return; }
                }
            }
            if (Clock.Ms - t >= 9000 && (Eye.Diff(before, eye.Latest).Cells <= 6 || late == IntPtr.Zero && Windows.Shell(Windows.Describe(Native.GetForegroundWindow())))) throw new Miss("「" + what + "」没有打开窗口"); Action front2 = () => { if (!Windows.Notice(Windows.Describe(Native.GetForegroundWindow()))) return; if (late == IntPtr.Zero) late = Windows.All().Where(w => !old.Contains(w.Handle) && !w.Popup && w.Title.Length > 0 && w.App != "yanzi").Select(w => w.Handle).FirstOrDefault(); if (late != IntPtr.Zero && Windows.Raise(late)) used = late; }; front2();
            if (Handed != null && Handed()) { Adopt(front, what); return; } Func<bool> under = () => { IntPtr f = Native.GetForegroundWindow(); if (f == late) return false; if (Windows.Describe(f).Pid != Windows.Describe(late).Pid) return true; f = Root9(f); return f != late && old.Contains(f); }; for (long s = Clock.Ms; late != IntPtr.Zero && Windows.Shown(late) && under(); Nap.For(120)) if (Windows.Raise(late)) break; else if (Clock.Ms - s > 400 && what.Contains("://")) { ours9 = Root9(late); barred9 = Barred9(); if (barred9 != null) return; } else if (Clock.Ms - s > 2500) throw new Miss("「" + what + "」的窗口开了，但还在后面，用 switch 「" + Yanzi.Scene.Cut(Windows.Describe(late).Title, 40) + "」把它放到前面");
            if (Clock.Ms - t >= 9000 && late == IntPtr.Zero && other() && Native.GetForegroundWindow() == front) throw new Miss("「" + what + "」没有打开窗口"); Adopt(front, what); if (late != IntPtr.Zero && Windows.Shown(late)) ours9 = Root9(late); else { IntPtr top = Root9(Native.GetForegroundWindow()); if (!strangers.Contains(top)) ours9 = top; }
            long up = Clock.Ms; var here = Windows.Describe(Native.GetForegroundWindow()); bool known = false;
            if (here.Class == "CabinetWClass") for (long s = Clock.Ms; !known && Clock.Ms - s < 2000; Nap.Till(30)) known = Listed(here.Handle, path.Success ? path.Value.Trim('"', '」', ' ') : "");
            else if (here.Class == "Notepad" && (tail.Length == 0 || blank != null && what.EndsWith(blank, StringComparison.OrdinalIgnoreCase))) for (long s = Clock.Ms; !known && Clock.Ms - s < 700; Nap.Till(15)) known = SaveAs.Writes(here.Handle);
            eye.Rest(known ? 48 : 130, known ? 1500 : 3500); long quiet = Clock.Ms;
            // A splash screen is at rest too. Wait until there is something inside the window besides its frame.
            for (long s = Clock.Ms; !known && Clock.Ms - s < 4000 && reader.Read(1200).Items.Count(i => i.Kind != "菜单项") <= 3; ) { front2(); Nap.Till(120); }
            if (Environment.GetEnvironmentVariable("YANZI_TIMES") != null) Console.WriteLine("open: start " + (t - go) + " window " + (up - t) + " quiet " + (quiet - up) + " read " + (Clock.Ms - quiet));
        }
    }
}
