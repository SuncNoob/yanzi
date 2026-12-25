using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Yanzi
{
    /// <summary>
    /// A wish that says by itself, word for word, what is to be done: 打开计算器. 音量调到 30. 打开记事本，写上「买牛奶」，存到 D:\清单.txt. 128*3-3 等于多少.
    /// Nobody has to think about that. The program does it at once, and afterwards asks the computer whether it is so.
    /// Only when every part of the wish is one of these. One word that is not understood, and the models get the whole of it, as if this had never been.
    /// </summary>
    sealed class Straight
    {
        public sealed class Piece { public string Name = ""; public Act Act; public Func<string> Do; public Func<bool> So; public string Said, Call; public bool Answers; public Func<bool> There; }       // Do: what the program does by itself, and what came of it. So: whether it is so. Said: what the person hears
        public readonly List<Piece> Pieces = new List<Piece>();
        public bool Answers { get { return Pieces.Count > 0 && Pieces.All(p => p.Answers); } }

        readonly Apps apps; readonly Func<string, string, bool> wrote; string open, typed, path, into; Straight(Apps a, Func<string, string, bool> w) { apps = a; wrote = w; }

        static readonly Regex joint = new Regex(@"^(?:(?:然后|接着|随后|之后|最后|再|并且|并|完了|好了以后|写完|存好)\s*)+"), asking = new Regex(@"^(?:(?:先|顺便|顺手|另外|对了|那就?(?![个些份张篇封段里边天次位年月种样么])|哦|嗯|好的?(?![了吃看听用玩友人处几])|请你?|帮我|麻烦你?|给我|替我|你|能不能|可以|能|快|直接|燕子)\s*)+"), tail = new Regex(@"\s*(?:(?:吧|谢谢你?|好吗|可以吗|行吗|呗|啦|哈|哦|呀)\s*)+$");
        const string quotes = "「」“”『』";

        /// <summary>The parts of a wish. What stands in quotes belongs together, and so do the commas inside a number.</summary>
        static List<string> Parts(string goal)
        {
            var o = new List<string>(); var s = new StringBuilder(); int deep = 0; bool straight = false; for (int i = 0; i < goal.Length; i++)
            {
                char c = goal[i]; int q = quotes.IndexOf(c); if (q >= 0) deep = Math.Max(0, deep + (q % 2 == 0 ? 1 : -1)); if (c == '"') straight = !straight; bool number = c == ',' && i > 0 && i + 1 < goal.Length && char.IsDigit(goal[i - 1]) && char.IsDigit(goal[i + 1]);
                if (deep == 0 && !straight && !number && "，,。；;！!\r\n".IndexOf(c) >= 0) { o.Add(s.ToString()); s.Length = 0; } else s.Append(c);
            }
            if (deep > 0 || straight) return new List<string>(); o.Add(s.ToString()); return o.Select(x => tail.Replace(asking.Replace(joint.Replace(asking.Replace(x.Trim(), ""), ""), ""), "").Trim()).Where(x => x.Length > 0 && !Regex.IsMatch(x, "^(?:谢谢你?|麻烦了|辛苦了?|嗨|你好)$")).ToList();
        }

        /// <summary>Null when anything in it needs thought.</summary>
        public static Straight Of(string goal, Apps apps, Func<string, string, bool> wrote)
        {
            if (goal.Length > 200) return null; var parts = Parts(goal); if (parts.Count == 0 || parts.Count > 5) return null; var s = new Straight(apps, wrote); foreach (var p in parts) if (!s.Take(p)) return null; if (s.into != null || s.path == null && s.typed != null && s.Pieces.Last().Name == "close") return null;       /* what was written would be lost */ return s.Pieces.Count > 0 && (parts.Count == 1 || !s.Pieces.Any(p => p.Answers)) ? s : null;
        }

        /// <summary>Words that are to be written exactly as they stand here. Null when they may only describe what is to be written.</summary>
        static string Literal(string t)
        {
            t = t.Trim(); var m = Regex.Match(t, "^(?:「([^「」]+)」|“([^“”]+)”|『([^『』]+)』|\"([^\"]+)\")$"); if (m.Success) { string x = m.Groups.Cast<Group>().Skip(1).First(g => g.Success).Value; return x.IndexOfAny("{}".ToCharArray()) >= 0 || x.Length <= 10 && Regex.IsMatch(x, "今天|现在|当前|日期|时间|结果|姓名|名字|标题|密码|内容|上面|刚才") ? null : x.Replace("\r\n", "⏎").Replace('\n', '⏎'); }
            return Regex.IsMatch(t, @"^[A-Za-z0-9][\x20-\x7e]*$") && t.IndexOfAny("{}<>\\\"".ToCharArray()) < 0 && t.Length <= 120 ? t : null;
        }

        static string Desk { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }
        static readonly Regex place = new Regex(@"^(?:我的?|电脑)?(?<w>桌面|下载|文档|图片)(?:文件夹|目录)?(?:上面?|里面?|中|下面?)?的?"), named = new Regex(@"^(?:，|,)?\s*(?:名字?(?:叫|为|是)?|叫做?|命名为|起名叫?|文件名(?:叫|为|是)?)?\s*「?(?<n>[^\\/:*?""<>|「」\r\n]{1,80}?)」?$");
        static string Where(string word) { string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); return word == "桌面" ? Desk : word == "下载" ? Path.Combine(home, "Downloads") : word == "图片" ? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); }
        static readonly Regex full = new Regex(@"^「?(?<p>[A-Za-z]:\\(?:[^\\/:*?""<>|「」\r\n]+\\)*[^\\/:*?""<>|「」\r\n]*?)」?$");

        /// <summary>D:\清单.txt, 桌面 叫 清单.txt. Null when it is no plain place.</summary>
        static string Spot(string said) { said = said.Trim(); var m = full.Match(said); if (m.Success) return m.Groups["p"].Value.TrimEnd(); m = place.Match(said); if (!m.Success) return null; string rest = said.Substring(m.Length).Trim(), at = Where(m.Groups["w"].Value); if (rest.Length == 0) return at; var n = named.Match(rest); return n.Success ? Path.Combine(at, n.Groups["n"].Value.Trim()) : null; }

        static readonly string[][] sites = { new[] { "百度", "www.baidu.com" }, new[] { "必应", "cn.bing.com" }, new[] { "哔哩哔哩|b站|bilibili|小破站", "www.bilibili.com" }, new[] { "知乎", "www.zhihu.com" }, new[] { "微博|新浪微博", "weibo.com" }, new[] { "小红书", "www.xiaohongshu.com" }, new[] { "淘宝", "www.taobao.com" }, new[] { "天猫", "www.tmall.com" }, new[] { "京东", "www.jd.com" }, new[] { "拼多多", "www.pinduoduo.com" }, new[] { "豆瓣", "www.douban.com" }, new[] { "抖音", "www.douyin.com" }, new[] { "优酷", "www.youku.com" }, new[] { "爱奇艺", "www.iqiyi.com" }, new[] { "腾讯视频", "v.qq.com" }, new[] { "12306|铁路12306", "www.12306.cn" }, new[] { "携程", "www.ctrip.com" }, new[] { "github", "github.com" }, new[] { "youtube|油管", "www.youtube.com" }, new[] { "谷歌|google", "www.google.com" }, new[] { "维基百科", "zh.wikipedia.org" }, new[] { "什么值得买", "www.smzdm.com" }, new[] { "网易云音乐|网易云", "music.163.com" }, new[] { "qq邮箱", "mail.qq.com" }, new[] { "163邮箱|网易邮箱", "mail.163.com" }, new[] { "gmail", "mail.google.com" }, new[] { "高德地图", "ditu.amap.com" }, new[] { "百度地图", "map.baidu.com" } };

        static readonly Dictionary<string, string> pages = new Dictionary<string, string> { { "显示", "display" }, { "屏幕", "display" }, { "声音", "sound" }, { "通知", "notifications" }, { "电源", "powersleep" }, { "电源和睡眠", "powersleep" }, { "存储", "storagesense" }, { "蓝牙", "bluetooth" }, { "蓝牙和其他设备", "bluetooth" }, { "鼠标", "mousetouchpad" }, { "打印机", "printers" }, { "打印机和扫描仪", "printers" }, { "网络", "network-status" }, { "网络和Internet", "network-status" }, { "WLAN", "network-wifi" }, { "WiFi", "network-wifi" }, { "Wi-Fi", "network-wifi" }, { "无线网络", "network-wifi" }, { "个性化", "personalization" }, { "壁纸", "personalization-background" }, { "背景", "personalization-background" }, { "桌面背景", "personalization-background" }, { "锁屏", "lockscreen" }, { "主题", "themes" }, { "任务栏", "taskbar" }, { "应用", "appsfeatures" }, { "安装的应用", "appsfeatures" }, { "默认应用", "defaultapps" }, { "启动", "startupapps" }, { "启动应用", "startupapps" }, { "开机启动", "startupapps" }, { "账户", "yourinfo" }, { "日期和时间", "dateandtime" }, { "时间", "dateandtime" }, { "语言", "regionlanguage" }, { "语言和区域", "regionlanguage" }, { "输入法", "regionlanguage" }, { "辅助功能", "easeofaccess" }, { "Windows 更新", "windowsupdate" }, { "更新", "windowsupdate" }, { "系统更新", "windowsupdate" }, { "关于", "about" }, { "系统信息", "about" }, { "剪贴板", "clipboard" }, { "多任务处理", "multitasking" }, { "代理", "network-proxy" }, { "隐私", "privacy" } };
        static readonly Regex setup = new Regex(@"^(?:Windows\s*|系统|电脑)?(?:的)?「?设置」?(?:应用)?(?:里面?的?|中的?|的|\s*[>›→]\s*|\s+)\s*「?(?<p>[\w\- \u4e00-\u9fff]{2,16}?)」?(?:设置|页面?|选项|那一?页)?$", RegexOptions.IgnoreCase), setup2 = new Regex(@"^「?(?<p>[\w\- \u4e00-\u9fff]{2,10}?)」?设置(?:页面?)?$", RegexOptions.IgnoreCase);

        /// <summary>What `open` is to be told for the thing they name, and what they call it. Null when there is no such thing, or more than one.</summary>
        string Thing(string x, out string call)
        {
            call = x = x.Trim(); if (x.Length == 0 || x.Length > 180) return null; if (Regex.IsMatch(x, "^「[^「」]+」$")) call = x = x.Trim('「', '」');
            var web = Regex.Match(x, @"^(?:https?://[^\s，。；、「」]+|(?:www\.)?[\w-]+(?:\.[\w-]+)*\.(?:com|cn|org|net|io|ai|gov|edu)(?:/[^\s，。；、「」]*)?)$", RegexOptions.IgnoreCase); if (web.Success) return Regex.IsMatch(x, "^http", RegexOptions.IgnoreCase) ? x : "https://" + x;
            var at = full.Match(x); if (at.Success) { string p = at.Groups["p"].Value.TrimEnd().TrimEnd('\\'); if (p.Length == 2) p += "\\"; if (!Directory.Exists(p) && !File.Exists(p)) { string less = Regex.Replace(p, @"\s*(?:这个|那个)?(?:文件夹|目录)$", "").TrimEnd('\\'); if (Directory.Exists(less)) { p = less; call = Path.GetFileName(less); } } return Directory.Exists(p) ? "文件资源管理器 " + p : File.Exists(p) && !Runs(p) ? p : null; }
            var drive = Regex.Match(x, @"^([A-Za-z])\s*盘(?:根目录)?$"); if (drive.Success) { string p = drive.Groups[1].Value.ToUpperInvariant() + ":\\"; return Directory.Exists(p) ? "文件资源管理器 " + p : null; }
            var folder = Regex.Match(x, @"^(?:我的?)?(桌面|下载|文档|图片)(?:文件夹|目录)$"); if (folder.Success) { call = folder.Groups[1].Value; return "文件资源管理器 " + Where(call); }
            var inside = place.Match(x); if (inside.Success && inside.Length < x.Length) { string p = Only(Where(inside.Groups["w"].Value), Regex.Replace(x.Substring(inside.Length).Trim().Trim('「', '」'), @"(?:这个|那个)$", "")); if (p == null) return null; call = Path.GetFileName(p); return Directory.Exists(p) ? "文件资源管理器 " + p : Runs(p) ? null : p; }
            var set = setup.Match(x); if (!set.Success) set = setup2.Match(x); if (set.Success) { string page = pages.Where(p => string.Equals(p.Key.Replace(" ", ""), set.Groups["p"].Value.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)).Select(p => p.Value).FirstOrDefault(); return page == null ? null : "ms-settings:" + page; }
            string app = apps.Exact(x); if (app != null) return app; string plain = Regex.Replace(x, @"\s*(?:网站|官网|网页版|网页|首页|的)$", "").Replace(" ", ""); var site = sites.FirstOrDefault(s => s[0].Split('|').Any(n => string.Equals(n, plain, StringComparison.OrdinalIgnoreCase))); return site == null ? null : "https://" + site[1];
        }
        static bool Runs(string p) { return Regex.IsMatch(p, @"\.(?:exe|com|bat|cmd|msi|ps1|vbs|js|reg|scr|hta|jar|url)$", RegexOptions.IgnoreCase); }       // a program from anywhere is not started just like that
        /// <summary>The one thing in this folder that is called so, with or without its ending.</summary>
        static string Only(string dir, string name)
        {
            if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || !Directory.Exists(dir)) return null; string p = Path.Combine(dir, name); if (File.Exists(p) || Directory.Exists(p)) return p; if (name.Length < 2) return null;
            try { var l = Directory.GetFileSystemEntries(dir).Where(f => string.Equals(Path.GetFileNameWithoutExtension(f), name, StringComparison.OrdinalIgnoreCase)).Take(2).ToList(); return l.Count == 1 ? l[0] : null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
        }

        static readonly Regex opens = new Regex(@"^(?:打开|启动|运行|开一下|开启|去|进入?)\s*(?:一下|一个)?\s*(?<x>.+)$"), writes = new Regex(@"^(?:(?:打开|用|在|到)\s*(?:一个|个)?\s*「?(?<x>记事本|notepad)」?\s*(?:里面?|中|上|来)?\s*)?(?:输入|写上|写下|写入|写|键入|打上|敲上)\s*(?:(?:下面|以下)?(?:这|的)?(?:一)?(?:句话|几个字|行文字|行字|段文字|段话|行内容|句|行)|(?:下面|以下)的?(?:文字|内容|字)|文字|内容)?\s*[:：]?\s*(?<t>.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline), saves = new Regex(@"^(?:把它|它)?\s*(?:保存|另存|存)\s*(?:为|到|成|在|进|至)\s*(?<p>.+)$"),
            closes = new Regex(@"^(?:把\s*(?<y>.{1,24}?)\s*)?(?:关闭|关掉|关了|关上|关|退出)\s*(?<x>.{0,24})$"), loud = new Regex(@"^(?:把)?(?:电脑|系统)?(?:的)?(?:音量|声音)\s*(?:调|开|设|改|放|弄)?(?:到|成|为|至|置为|置成)?\s*(?<n>百分之\s*)?(?<v>\d{1,3})\s*[%％]?$"), louder = new Regex(@"^(?:把)?(?:电脑|系统)?(?:的)?(?:音量|声音)\s*(?:再)?(?:调|开|放|弄)?\s*(?<w>大|小|高|低|响|轻)\s*(?:一点儿?|点儿?|些|一些)$|^(?<w>大|小)\s*(?:一点儿?|点儿?)?声(?:一点儿?|点儿?)?$"), silent = new Regex(@"^(?:电脑|系统)?(?:静音|关掉声音|把声音关掉|关声音|别出声)$"), heard = new Regex(@"^(?:取消静音|解除静音|关掉静音|打开声音|把声音打开|恢复声音)$"),
            folds = new Regex(@"^(?:把)?(?:这个|当前|现在的?)?(?:窗口)?(?<w>最小化|最大化|还原)(?:这个|当前)?(?:窗口)?$"), bare = new Regex(@"^(?:最小化(?:所有|全部)(?:的)?窗口|(?:把)?(?:所有|全部)(?:的)?窗口(?:都)?最小化|显示桌面|回到?桌面)$"), turns = new Regex(@"^(?:切换?到|切回|切去|换到)\s*「?(?<x>[^「」]{1,40}?)」?\s*(?:窗口|那边|界面)?$");

        static readonly Regex sum = new Regex(@"^(?<a>(?:算一?算|算一?下|计算(?:一下)?|算|口算)\s*[:：]?)?\s*(?<e>[(（]?\s*\d[\d\s.,+\-*/×xX÷−()（）%]*)\s*(?<b>=|＝|等于|是|得)?\s*(?<c>多少|几)?\s*[?？]?$"), clock = new Regex(@"^(?:现在|当前|此刻)?(?:是)?\s*(?:几点(?:钟|了)?|什么时间|时间是?多少)(?:了)?\s*[?？]?$"), today = new Regex(@"^(?:今天|今日)(?:是)?\s*(?:几号|几月几[号日]|多少号|星期几|周几|礼拜几|几月几[号日]星期几|什么日子|哪天)\s*(?:了)?[?？]?$"),
            room = new Regex(@"^(?:我的?|电脑)?\s*(?<d>[A-Za-z])\s*盘\s*(?:现在)?(?:还|一共)?(?:剩下?|有|剩余|可用)?\s*(?:多少|多大|几个?\s*G)?\s*(?:空间|地方|容量)?\s*(?:还?剩?多少|多大)?\s*(?:可用|没用)?\s*[?？]?$"), power = new Regex(@"^(?:电脑|笔记本)?(?:的)?(?:还)?(?:剩|有)?(?:电池|电量|多少电)(?:还)?(?:剩|有|是)?(?:多少|几成)?(?:电)?\s*[?？]?$"), memory = new Regex(@"^(?:电脑|这台电脑|系统)?(?:的)?内存\s*(?:现在)?(?:还)?(?:剩下?|有|用了|占用)\s*(?:多少|多大)\s*[?？]?$");

        static readonly Regex makes = new Regex(@"^(?:在\s*(?<w>.+?)\s*(?:里面?|中|下面?|上面?)?\s*)?(?:新建|创建|建立|建)\s*(?:一个|个)?\s*(?:(?:名字?叫|名为|叫做?|命名为)\s*)?(?:「(?<n>[^「」\\/:*?""<>|]{1,60})」|(?<n>[^「」\\/:*?""<>|，]{1,40}?))\s*(?:的)?\s*文件夹$|^(?:在\s*(?<w>.+?)\s*(?:里面?|中|下面?|上面?)?\s*)?(?:新建|创建|建立|建)\s*(?:一个|个)?\s*文件夹\s*(?:，)?\s*(?:名字?叫|名为|叫做?|命名为)?\s*(?:「(?<n>[^「」\\/:*?""<>|]{1,60})」|(?<n>[^「」\\/:*?""<>|，的]{1,40}))$"),
            calls = new Regex(@"^(?:把|将)\s*(?<a>[A-Za-z]:\\.+?|「[A-Za-z]:\\[^「」]+」)\s*(?:重命名|改名字?|更名)\s*(?:为|成|叫)\s*「?(?<b>[^\\/:*?""<>|「」]{1,120}?)」?$"), carries = new Regex(@"^(?:把|将)\s*(?<a>[A-Za-z]:\\.+?|「[A-Za-z]:\\[^「」]+」)\s*(?<v>移动?|挪|搬|放|复制|拷贝)\s*(?:一份)?\s*(?:到|进)\s*(?<b>.+?)\s*(?:里面?|中|下面?|上)?$");

        static Act Line(string verb, string target, string text = "", string to = "") { return new Act { Verb = verb, Target = target, Text = text, To = to, Raw = verb + (target.Length > 0 ? " " + target : "") + (to.Length > 0 ? " -> " + to : "") + (text.Length > 0 ? (target.Length > 0 ? " -> " : " ") + text : "") }; }
        void Add(string name, Act act, string said, Func<bool> so = null) { Pieces.Add(new Piece { Name = name, Act = act, Said = said, So = so }); }
        void Know(string name, Func<string> tell) { Pieces.Add(new Piece { Name = name, Do = tell, Answers = true }); }

        /// <summary>One part of the wish. False when it is not plain.</summary>
        bool Take(string p)
        {
            Match m;
            string q8 = Regex.Replace(p, @"^用\s*(?:文件)?资源管理器\s*(?=在|新建|创建|建)", ""); if ((m = several8.Match(q8)).Success && Rows8(m, q8 != p) || (m = makes.Match(q8)).Success && Made(m, q8 != p)) return true; if ((m = calls.Match(p)).Success) return Called(m); if ((m = carries.Match(p)).Success) return Carried(m);
            if ((m = writes.Match(p)).Success)
            {
                string t = Literal(m.Groups["t"].Value); bool here = m.Groups["x"].Success; if (t == null || typed != null || !here && open != "记事本") return false; if (here && open == null) Opened("记事本", "记事本"); if (open != "记事本") return false;
                typed = t; Add("type", Line("type", "", t), "写进记事本了", () => path != null || Shows(t)); return true;
            }
            if ((m = saves.Match(p)).Success)
            {
                string to = Spot(m.Groups["p"].Value); if (to != null && typed != null && path == null && into == null && Directory.Exists(to)) { into = to; return true; } if (to == null || typed == null || path != null || !Regex.IsMatch(to, @"\.(?:txt|csv|tsv|md|log|json)$", RegexOptions.IgnoreCase) || File.Exists(to) || !Directory.Exists(Path.GetDirectoryName(to))) return false;
                Saved(to); return true;
            }
            if (into != null && path == null)       // 存到桌面，叫 清单.txt
            {
                m = Regex.Match(p, @"^(?:文件)?(?:名字?|叫做?|命名)\s*(?:叫做?|为|是)?\s*「?(?<n>[^\\/:*?""<>|「」]{1,80}?)」?$"); if (!m.Success) return false; string n = m.Groups["n"].Value.Trim(), to = Path.Combine(into, Path.GetExtension(n).Length == 0 ? n + ".txt" : n); if (!Regex.IsMatch(to, @"\.(?:txt|csv|tsv|md|log|json)$", RegexOptions.IgnoreCase) || File.Exists(to)) return false; into = null; Saved(to); return true;
            }
            if ((m = silent.Match(p)).Success) { Pieces.Add(new Piece { Name = "sound", Do = () => { Sound.Set("静音"); return "静音了"; } }); return true; } if (heard.IsMatch(p)) { Pieces.Add(new Piece { Name = "sound", Do = () => Louder(Sound.Set("取消静音")) }); return true; }
            if ((m = loud.Match(p)).Success && int.Parse(m.Groups["v"].Value) <= 100) { string v = m.Groups["v"].Value; Pieces.Add(new Piece { Name = "sound", Do = () => Louder(Sound.Set(v)) }); return true; } if ((m = louder.Match(p)).Success) { string w = "大高响".Contains(m.Groups["w"].Value) ? "大一点" : "小一点"; Pieces.Add(new Piece { Name = "sound", Do = () => Louder(Sound.Set(w)) }); return true; }
            if (bare.IsMatch(p)) { Add("desktop", Line("key", "", "win+d"), "窗口都收起来了", () => Windows.Shell(Windows.Describe(Native.GetForegroundWindow()))); return true; }
            if ((m = folds.Match(p)).Success && Pieces.Count == 0) { string w = m.Groups["w"].Value; Pieces.Add(new Piece { Name = "fold", Do = () => Folded(w) }); return true; }
            if ((m = closes.Match(p)).Success) return Closed((m.Groups["y"].Success ? m.Groups["y"].Value : m.Groups["x"].Value).Trim(' ', '「', '」'));
            if ((m = turns.Match(p)).Success && Pieces.Count == 0) { string x = m.Groups["x"].Value.Trim(); var h = Seek(x); if (h == IntPtr.Zero) return false; Pieces.Add(new Piece { Name = "switch", Do = () => { if (!Windows.Raise(h)) throw new Miss("「" + x + "」的窗口没有到前面来"); return "切过来了"; }, So = () => Native.GetForegroundWindow() == h }); return true; }
            if (Pieces.Count == 0 && Knows(p)) return true;
            if ((m = opens.Match(p)).Success)
            {
                if (Pieces.Any(q => q.Name != "open")) return false; string call, x = m.Groups["x"].Value, to = Thing(x, out call); if (to != null) { Opened(call, to); return true; }
                var each = Regex.Split(x, @"\s*(?:以及|还有|和|与|跟|及|、)\s*").Where(y => y.Trim().Length > 0).ToList(); if (each.Count < 2 || each.Count > 4) return false; var all = new List<KeyValuePair<string, string>>(); foreach (var y in each) { to = Thing(y, out call); if (to == null || all.Any(z => z.Value == to)) return false; all.Add(new KeyValuePair<string, string>(call, to)); }
                foreach (var y in all) Opened(y.Key, y.Value); return true;
            }
            return false;
        }

        void Saved(string to) { path = to; string t = typed; Add("save", Line("save", to), "存好了：" + to, () => wrote(to, t)); }

        static string Louder(string said) { var m = Regex.Match(said, @"音量 (\d+%)"); return m.Success ? "音量 " + m.Groups[1].Value : said; }

        void Opened(string call, string to)
        {
            var last = Pieces.LastOrDefault(p => p.Name == "open"); if (last != null) last.So = last.There;       // another one comes in front of it
            open = call; string exe = Apps.Exe(to); bool web = Regex.IsMatch(to, "^https?:", RegexOptions.IgnoreCase); Func<Win, bool> fits = w =>
            {
                if (web) return Regex.IsMatch(w.App, "^(?:msedge|chrome|brave|firefox)$", RegexOptions.IgnoreCase); if (exe != null) return exe == "calc" ? w.Title == "计算器" || w.Title == "Calculator" : string.Equals(w.App, exe, StringComparison.OrdinalIgnoreCase) || w.Title.IndexOf(call, StringComparison.OrdinalIgnoreCase) >= 0;
                if (to.StartsWith("ms-settings:", StringComparison.Ordinal)) return w.Title == "设置" || w.Title == "Settings"; if (to.StartsWith("文件资源管理器", StringComparison.Ordinal)) return w.Class == "CabinetWClass"; return w.Handle != IntPtr.Zero && !Windows.Shell(w) && !Windows.Bar(w);
            };
            if (to.StartsWith("文件资源管理器 ", StringComparison.Ordinal)) { base8 = to.Substring(8).Trim(); last8 = null; } Add("open", Line("open", to), call + (Regex.IsMatch(call, @"[\x21-\x7e]$") ? " " : "") + "打开了", () => typed != null || path != null || fits(Windows.Describe(Native.GetForegroundWindow()))); var mine = Pieces[Pieces.Count - 1]; mine.Call = call; mine.There = () => Windows.All().Where(Mine).Any(fits);
        }

        /// <summary>Whether the page in front shows these words.</summary>
        static bool Shows(string t) { return Windows.Describe(Native.GetForegroundWindow()).Title.StartsWith("*", StringComparison.Ordinal) || t.Length > 0 && Windows.Describe(Native.GetForegroundWindow()).App.Equals("notepad", StringComparison.OrdinalIgnoreCase); }

        static bool Mine(Win w) { return !w.Popup && w.Title.Length > 0 && w.App != "yanzi" && !Windows.Bar(w) && !Windows.Shell(w) && !Windows.Notice(w); }
        /// <summary>The one window that goes by this name. Zero when there is none, or more than one.</summary>
        IntPtr Seek(string name)
        {
            string exe = Apps.Exe(name), key = name.Replace(" ", ""); if (key.Length < 2) return IntPtr.Zero; var all = Windows.All().Where(Mine).ToList(); var l = all.Where(w => exe != null && exe != "calc" && string.Equals(w.App, exe, StringComparison.OrdinalIgnoreCase) || w.Title.Replace(" ", "").IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0).ToList(); return l.Count == 1 ? l[0].Handle : IntPtr.Zero;
        }

        bool Closed(string x)
        {
            bool own = open != null && (x.Length == 0 || x == "它" || x == "窗口" || x == "这个窗口" || string.Equals(x, open, StringComparison.OrdinalIgnoreCase) || x == open + "窗口"); if (open != null && !own) return false; IntPtr h = IntPtr.Zero;
            if (!own) { if (Pieces.Count > 0 || x.Length == 0) return false; if (Regex.IsMatch(x, "^(?:这个|当前|现在的?)?(?:窗口|程序|软件)$")) { h = Native.GetForegroundWindow(); if (!Mine(Windows.Describe(h))) return false; } else h = Seek(Regex.Replace(x, @"(?:的)?窗口$", "")); if (h == IntPtr.Zero) return false; }
            Pieces.Add(new Piece { Name = "close", Do = () =>
            {
                if (own) h = Native.GetForegroundWindow(); var w = Windows.Describe(h); if (Windows.Shell(w) || Windows.Bar(w) || Gate.Private(w)) throw new Miss("前面不是要关的窗口"); IntPtr got; Native.SendMessageTimeout(h, 0x112, new IntPtr(0xF060), IntPtr.Zero, 2, 1500, out got);       // what the cross in the corner sends
                for (long t = Clock.Ms; Clock.Ms - t < 2500; Nap.Till(20)) if (!Native.IsWindowVisible(h)) return own ? "" : x.Length > 0 && !Regex.IsMatch(x, "窗口|程序|软件") ? x + "关掉了" : "关掉了"; throw new Miss("「" + Scene.Cut(w.Title, 40) + "」还没有关上，看看它在问什么");
            } }); return true;
        }

        static string Folded(string how)
        {
            var w = Windows.Describe(Native.GetForegroundWindow()); if (!Mine(w)) throw new Miss("前面没有窗口"); Native.ShowWindow(w.Handle, how == "最小化" ? 6 : how == "最大化" ? 3 : 9); for (long t = Clock.Ms; Clock.Ms - t < 1200; Nap.Till(15)) if (how == "最小化" ? Native.IsIconic(w.Handle) : how == "最大化" ? Native.IsZoomed(w.Handle) : !Native.IsZoomed(w.Handle) && !Native.IsIconic(w.Handle)) return "窗口" + how + "了"; throw new Miss("这个窗口不能" + how);
        }

        string base8, last8;       // the folder that this wish opens, and the one it has made last
        /// <summary>Where new folders go: 在桌面, 在 D 盘, 在里面, 在它里面, 在「我的资料」里. Null when that is not plain.</summary>
        string At8(string w)
        {
            w = w.Trim(); if (w.Length == 0) return base8; string bare8 = w.Trim('「', '」', '“', '”', '"', ' '); if (last8 != null && string.Equals(Path.GetFileName(last8), bare8, StringComparison.OrdinalIgnoreCase)) return last8; if (base8 != null && string.Equals(Path.GetFileName(base8), bare8, StringComparison.OrdinalIgnoreCase)) return base8;
            if (Regex.IsMatch(w, "^(?:它|这个?|那个?|该|这个新|新)(?:文件夹|目录)?的?(?:里面?|里头|中|下面?)?$")) return last8 ?? base8; if (Regex.IsMatch(w, "^(?:里面?|里头|其中?|其下)$")) return last8 == null ? base8 : null;
            string at = Spot(w); if (at == null && Regex.IsMatch(w, @"^[A-Za-z]\s*盘(?:根目录)?$")) at = w.Substring(0, 1).ToUpperInvariant() + ":\\"; if (at == null || !Directory.Exists(at)) at = Spot(Regex.Replace(w, @"\s*(?:这个|那个)?(?:文件夹|目录)$", "")); return at != null && Directory.Exists(at) ? at : null;
        }
        static bool Fit8(string n) { return n.Length > 0 && n.Length <= 60 && n.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !n.EndsWith(".", StringComparison.Ordinal) && !Regex.IsMatch(n, "^(?:新|空|几个|两个|三个|[一二三四五六七八九十\\d]+个)$|分别|每|各|日期|今天|按|名字|姓名|月份|^(?:用|以|根据|从|把)|等$|之类|…|到\\d|至\\d"); }
        void Make8(string at, List<string> names, bool shows)
        {
            if (shows && Pieces.Count == 0 && Directory.Exists(at)) Opened(Path.GetFileName(at).Length > 0 ? Path.GetFileName(at) : at, "文件资源管理器 " + at);
            var all = names.Select(n => Path.Combine(at, n)).ToList(); last8 = all.Count == 1 ? all[0] : null; Pieces.Add(new Piece { Name = "folder", Do = () =>
            {
                var file = all.FirstOrDefault(File.Exists); if (file != null) throw new Miss("那里已经有一个叫「" + Path.GetFileName(file) + "」的文件"); var old = all.Where(Directory.Exists).ToList(); foreach (var p in all.Except(old)) { Directory.CreateDirectory(p); Undo.Made(p); } Disk.Show8(all.Except(old)); string had = string.Join("、", old.Select(Path.GetFileName));
                if (all.Count == 1) return old.Count > 0 ? "「" + had + "」本来就有：" + all[0] : "建好了：" + all[0]; return (old.Count == all.Count ? "" : "建好了 " + (all.Count - old.Count) + " 个文件夹：" + string.Join("、", all.Except(old).Select(Path.GetFileName))) + (old.Count > 0 ? (old.Count == all.Count ? "" : "；") + had + " 本来就有" : "");
            }, So = () => all.All(Directory.Exists), Said = at + " + " + string.Join("、", names) });
        }
        bool Made(Match m, bool shows)
        {
            string at = At8(m.Groups["w"].Value), n = m.Groups["n"].Value.Trim(); if (at == null || !Fit8(n) || n.IndexOf('、') >= 0 || Regex.IsMatch(n, "[两二三四五六七八九十\\d]\\s*个$")) return false; Make8(at, new List<string> { n }, shows); return true;
        }
        static readonly Regex several8 = new Regex(@"^(?:在\s*(?<w>.+?)\s*(?:里面?|中|下面?|上面?)?\s*)?(?:分别|再)?\s*(?:新建|创建|建立|建好|建)\s*(?:(?<c>[两二三四五六七八九十\d]{1,2})\s*个)?\s*(?:子|新的?)?文件夹\s*[,，]?\s*(?:[:：]|(?:名字?)?(?:分别)?(?:叫做?|是|为|命名为)\s*[:：]?)\s*(?<l>.{1,160})$|^(?:在\s*(?<w>.+?)\s*(?:里面?|中|下面?|上面?)?\s*)?(?:分别|再)?\s*(?:新建|创建|建立|建好|建)\s*(?<l>.{1,160}?)\s*(?:这)?\s*(?<c>[两二三四五六七八九十\d]{1,2})\s*个(?:子|新的?)?文件夹$"), quoted8 = new Regex(@"^\s*(?:(?:「(?<n>[^「」]+)」|“(?<n>[^“”]+)”|""(?<n>[^""]+)"")\s*(?:、|，|,|和|与|及|以及|还有|\s)*)+$");
        /// <summary>建三个文件夹：照片、合同、发票. When they say how many, it has to be as many.</summary>
        bool Rows8(Match m, bool shows)
        {
            string at = At8(m.Groups["w"].Value), l = m.Groups["l"].Value.Trim(), c = m.Groups["c"].Value; if (at == null) return false; int many = 0; if (c.Length > 0 && !int.TryParse(c, out many)) { int k = "一二三四五六七八九十".IndexOf(c[0]); many = c == "两" ? 2 : c.Length == 1 && k >= 0 ? k + 1 : -1; if (many < 0) return false; }
            var q = quoted8.Match(l); List<string> names; if (q.Success) names = q.Groups["n"].Captures.Cast<Capture>().Select(x => x.Value.Trim()).ToList(); else { if (Regex.IsMatch(l, "[「」“”\"]")) return false; names = Regex.Split(l, @"\s*[、，,]\s*(?:和|与|以及|还有)?\s*").Select(x => x.Trim()).ToList(); if (names.Count > 1 && names.Count != many || names.Count == 1 && many == 2) { var last = Regex.Split(names[names.Count - 1], @"\s*(?:以及|还有|和|与)\s*"); if (last.Length == 2 && last.All(x => x.Length > 0) && (many == 0 ? names.Count > 1 : names.Count + 1 == many)) { names.RemoveAt(names.Count - 1); names.AddRange(last); } } }
            if (many > 0 && names.Count != many || names.Count < (m.Groups["c"].Success ? 2 : 1) || names.Count > 20 || !names.All(Fit8) || names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count) return false; Make8(at, names, shows); return true;
        }

        static string There(string a) { a = a.Trim().Trim('「', '」').TrimEnd('\\'); return File.Exists(a) || Directory.Exists(a) ? a : null; }
        bool Called(Match m)
        {
            string a = There(m.Groups["a"].Value), b = m.Groups["b"].Value.Trim(); if (a == null || b.Length == 0 || b.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return false; string end = Path.GetExtension(a); if (File.Exists(a) && Path.GetExtension(b).Length == 0) b += end; else if (File.Exists(a) && !string.Equals(Path.GetExtension(b), end, StringComparison.OrdinalIgnoreCase)) return false; string to = Path.Combine(Path.GetDirectoryName(a), b); if (File.Exists(to) || Directory.Exists(to)) return false;
            Add("rename", Line("rename", a, b), "改好了：" + to, () => (File.Exists(to) || Directory.Exists(to)) && !(File.Exists(a) || Directory.Exists(a)) || string.Equals(a, to, StringComparison.OrdinalIgnoreCase)); return true;
        }
        bool Carried(Match m)
        {
            string a = There(m.Groups["a"].Value), b = Spot(m.Groups["b"].Value); if (a == null || b == null || !Directory.Exists(b)) return false; bool copy = m.Groups["v"].Value == "复制" || m.Groups["v"].Value == "拷贝"; string to = Path.Combine(b, Path.GetFileName(a)); if (File.Exists(to) || Directory.Exists(to) || (b + "\\").StartsWith(a + "\\", StringComparison.OrdinalIgnoreCase)) return false;
            Add("carry", Line(copy ? "copy" : "move", a, "", b), (copy ? "复制好了：" : "放过去了：") + to, () => (File.Exists(to) || Directory.Exists(to)) && copy == (File.Exists(a) || Directory.Exists(a))); return true;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] sealed class MEMORY { public int size = 64, load; public ulong total, free, a, b, c, d, e; }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] MEMORY m);
        static string Big(double n) { return n >= 1099511627776.0 ? (n / 1099511627776.0).ToString("0.##", CultureInfo.InvariantCulture) + " TB" : (n / 1073741824.0).ToString("0.#", CultureInfo.InvariantCulture) + " GB"; }

        /// <summary>What the computer simply knows.</summary>
        bool Knows(string p)
        {
            var m = sum.Match(p); if (m.Success && (m.Groups["a"].Success || m.Groups["b"].Success || m.Groups["c"].Success || p.EndsWith("?", StringComparison.Ordinal) || p.EndsWith("？", StringComparison.Ordinal)))
            {
                string e = m.Groups["e"].Value.Trim(), v; int n; if (!Regex.IsMatch(e, @"[+\-*/×xX÷−]")) return false; try { v = Sums.Work(e, out n); } catch (Miss) { return false; } if (n < 2) return false; Know("sum", () => e + " = " + v); return true;
            }
            if (clock.IsMatch(p)) { Know("clock", () => DateTime.Now.ToString("H:mm", CultureInfo.InvariantCulture)); return true; } if (today.IsMatch(p)) { Know("today", () => { var d = DateTime.Now; return d.Year + " 年 " + d.Month + " 月 " + d.Day + " 日，星期" + "日一二三四五六"[(int)d.DayOfWeek]; }); return true; }
            m = room.Match(p); if (m.Success && Regex.IsMatch(p, "多少|多大|几")) { string at = m.Groups["d"].Value.ToUpperInvariant() + ":\\"; try { var d = new DriveInfo(at); if (!d.IsReady) return false; } catch (ArgumentException) { return false; } Know("room", () => { var d = new DriveInfo(at); return at.Substring(0, 1) + " 盘还剩 " + Big(d.AvailableFreeSpace) + "，一共 " + Big(d.TotalSize); }); return true; }
            if (memory.IsMatch(p)) { Know("memory", () => { var x = new MEMORY(); GlobalMemoryStatusEx(x); return "内存还剩 " + Big(x.free) + "，一共 " + Big(x.total) + "，用了 " + x.load + "%"; }); return true; }
            if (power.IsMatch(p) && Regex.IsMatch(p, "多少|几成")) { var b = System.Windows.Forms.SystemInformation.PowerStatus; if ((b.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) != 0 || b.BatteryLifePercent > 1) { Know("power", () => "这台电脑没有电池，一直插着电"); return true; } Know("power", () => "还有 " + (b.BatteryLifePercent * 100).ToString("0", CultureInfo.InvariantCulture) + "%" + (b.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? "，正插着电" : "，没插电")); return true; }
            return false;
        }

        /// <summary>For the checks without a screen: what each wish comes to.</summary>
        public static void Table(string from)
        {
            var apps = new Apps(); foreach (var l in File.ReadAllLines(from, Encoding.UTF8).Select(x => x.Trim('\uFEFF', ' ')).Where(x => x.Length > 0)) { var s = Of(l.Replace("\\n", "\n"), apps, (a, b) => true); Console.WriteLine(l + "\t" + (s == null ? "-" : string.Join(" | ", s.Pieces.Select(p => p.Act != null ? p.Act.Raw : p.Answers ? "= " + Regex.Replace(p.Do(), @"\d+(?:\.\d+)? (?=GB|TB)", "N ") : "(" + p.Name + (p.Said != null ? " " + p.Said : "") + ")")))); }
        }
    }

    sealed partial class Pilot
    {
        /// <summary>Does it without asking anybody, when nobody has to be asked. Null when it needs thought after all: then what has been done so far stands in the record, and the models go on from there.</summary>
        Ending Straight8(string goal, long t0)
        {
            if (Marks != null || stop.IsCancellationRequested) return null; looked8 = Clock.Ms; var s = Straight.Of(goal, body.Programs, (path, text) => body.Wrote(path, text)); if (s == null) return null; log.Add("straight", string.Join(" | ", s.Pieces.Select(p => p.Act != null ? p.Act.Raw : p.Name))); int n = 0; var said = new List<string>(); body.Awaits(null); if (s.Pieces.Any(p => p.Name == "save")) body.Awaits(s.Pieces.Where(p => p.Act != null).Select(p => p.Act));
            foreach (var p in s.Pieces)
            {
                if (!p.Answers && Yield8() && n > 0) { past.Add(Hands8); return null; } if (turned8) return null; if (stop.IsCancellationRequested) return End(false, "已停止", t0, 0, n); string told = p.Said, what = p.Act != null ? p.Act.Raw : p.Name; long t = Clock.Ms;
                if (p.Act != null) { Say(Grammar.Plain(p.Act, null)); var o = Step(p.Act); n++; if (p.Name == "open") body.Awaits(null); string all = what + (o.Ok ? o.Note.Length > 0 ? " → " + o.Note : " → 完成" : " → 没做成：" + o.Note); past.Add(all); log.Add(o.Ok ? "act" : "miss", all, "ms", o.Ms, "of", gone7, "by", "straight"); if (o.Ok) { trail.Add(all); ran.Add(p.Act); } if (!o.Ok || o.Break) { log.Add("thought", "这一步没有照直做成，交给模型"); return null; } }
                else try { bool mine = Meter.Step(p.Name); try { told = p.Do(); } finally { if (mine) Meter.Done(true); } if (!p.Answers) { n++; string all = p.Name + " → " + (told.Length > 0 ? told : "完成"); past.Add(all); log.Add("act", all, "ms", Clock.Ms - t, "by", "straight"); } } catch (Miss x) { past.Add(p.Name + " → 没做成：" + x.Message); log.Add("miss", p.Name + "：" + x.Message, "ms", Clock.Ms - t, "by", "straight"); return null; } catch (IOException x) { past.Add(p.Name + " → 没做成：" + x.Message); log.Add("miss", p.Name + "：" + x.Message); return null; } catch (UnauthorizedAccessException x) { past.Add(p.Name + " → 没做成：" + x.Message); log.Add("miss", p.Name + "：" + x.Message); return null; } catch (System.Runtime.InteropServices.COMException x) { past.Add(p.Name + " → 没做成：" + x.Message); log.Add("miss", p.Name + "：" + x.Message); return null; }
                if (!string.IsNullOrEmpty(told) && !(p.Name == "open" && s.Pieces.Any(q => q.Name == "type"))) said.Add(told);
            }
            for (long t = Clock.Ms; ; Nap.Till(15)) { var no = s.Pieces.FirstOrDefault(p => p.So != null && p.Name != "open" && !p.So() || p.So != null && p.Name == "open" && !s.Pieces.Any(q => q.Name == "close") && !p.So()); if (no == null) break; if (Clock.Ms - t > 1200) { log.Add("thought", "做完去查，这一步对不上：" + (no.Act != null ? no.Act.Raw : no.Name)); past.Add("（程序去核对，" + (no.Act != null ? no.Act.Raw : no.Name) + " 对不上）"); return null; } }
            bool saved = s.Pieces.Any(p => p.Name == "save"); if (saved) said = s.Pieces.Where(p => p.Name == "save").Select(p => p.Said).ToList(); else if (s.Pieces.Count > 1 && s.Pieces.All(p => p.Name == "open")) said = new List<string> { string.Join("、", s.Pieces.Select(p => p.Call)) + "都打开了" }; if (Spoken8) return null; var e = End(true, string.Join("，", said), t0, 0, n); e.Straight = true; e.Thought = s.Answers; return e;
        }
    }
}
