using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Yanzi
{
    /// <summary>What is special about browsers: a page takes its time to arrive, and the frame around it looks the same before and after.</summary>
    sealed partial class Body
    {
        internal static bool Web(Win w) { return browsers.Contains(w.App); }

        /// <summary>The window under a bubble of the browser, such as "translate this page?". The bubble has no page of its own, and waiting for one to load in it took 18 s.</summary>
        internal Win Beneath(Win front)
        {
            IntPtr owner = Web(front) ? Native.GetWindow(front.Handle, 4) : IntPtr.Zero; if (owner == IntPtr.Zero || !Windows.Shown(owner)) return front;
            var under = Windows.Describe(owner); return Web(under) && reader.Page(front.Handle) < 0 ? under : front;
        }

        /// <summary>Letters and digits only: 「Tic Tac Toe」 is the page called 「Tic-Tac-Toe - Play」.</summary>
        static string Bare10(string s) { return Regex.Replace(s.ToLowerInvariant(), @"[^\p{L}\p{N}]+", ""); }
        static readonly Regex offer = new Regex(@"^(翻译\s.*页面|Translate\s.*page)", RegexOptions.IgnoreCase), translate = new Regex("翻译|译成|译为|translat", RegexOptions.IgnoreCase);

        /// <summary>Edge offers to translate every page in another language. The bubble covers a corner of the page and costs a round, so it is closed, unless the task is about translating or the window is not ours.</summary>
        void Decline()
        {
            if (translate.IsMatch(Goal)) return;
            foreach (var w in Windows.All())
            {
                IntPtr r, owner = Web(w) && offer.IsMatch(w.Title) ? Native.GetWindow(w.Handle, 4) : IntPtr.Zero;
                if (owner != IntPtr.Zero && !strangers.Contains(owner)) Native.SendMessageTimeout(w.Handle, 0x10, IntPtr.Zero, IntPtr.Zero, 2, 500, out r);
            }
        }

        /// <summary>One cell of a table on the page in front, by what its row and its column are called: .tokyo 的 TLD Manager. null when there is no such table.</summary>
        string Crossed(string row, string col)
        {
            for (; ; Nap.For(150))
            {
                foreach (var g in reader.Grids().OrderByDescending(x => x.Count))
                {
                    int total; sheets.Add(Windows.Describe(Native.GetForegroundWindow()).Title, g, false, out total); if (total == 0) continue; sheets.Short(g is Grid ? ((Grid)g).There : 0);
                    string v = sheets.Cell(row, col); if (v != null) return v;
                }
                if (Clock.Ms - came > 2500) return null;        // a long table can follow a second after the rest of the page
            }
        }

        /// <summary>The icon of the tab in front turns for as long as its page is loading. That is the same in every language.</summary>
        bool Turning(Win front)
        {
            var tab = reader.Read(900).Items.FirstOrDefault(i => i.Kind == "标签页" && i.On && i.Window == front.Handle); if (tab == null) return false; var a = eye.Now(); Nap.Fixed(40);
            return eye.Changed(a, eye.Now(), new Rectangle(tab.Box.X, tab.Box.Y, Math.Min(tab.Box.Width / 2, tab.Box.Height * 3 / 2), tab.Box.Height)) > 2;
        }

        static readonly Regex busy = new Regex(@"正在(准备|搜索|加载|载入|查询|处理|生成|连接|下载|打开|登录)|(搜索|加载|载入|查询|处理|生成)中|请稍[候等]|\b(loading|searching|preparing|please wait)\b", RegexOptions.IgnoreCase);

        /// <summary>A page that says itself that it is still at work, although the icon of its tab has come to rest.</summary>
        static string Working(Win front, Scene s) { var page = Sheet(s, front.Handle); var i = page == null ? null : s.Items.FirstOrDefault(x => x != page && x.Name.Length <= 24 && page.Box.Contains(x.Center) && busy.IsMatch(x.Name)); return i == null ? null : "页面上还写着「" + i.Name.Trim() + "」"; }
        string excuse;      // what the page said when waiting for it was given up

        static Item Sheet(Scene s, IntPtr window) { return s.Items.Where(i => i.Kind == "文档" && i.Window == window).OrderByDescending(i => i.Box.Width * i.Box.Height).FirstOrDefault(); }

        /// <summary>The address of the page in front.</summary>
        string Address() { IntPtr h = Native.GetForegroundWindow(); if (!Web(Windows.Describe(h))) return null; var page = Sheet(reader.Read(900), h); return page == null ? null : page.Value; }

        /// <summary>What comes after this step, as soon as anybody has said so.</summary>
        public Func<Act> Ahead8;
        string bound8; Rectangle stands8; long stood8, peered8, early8;       // bound8: the site that has been asked for. early8: when somebody went on although the page was still loading
        /// <summary>The page is still loading, but what the next step presses or fills in is there, once, and has stopped moving: nobody waits for the rest. What is to be read may still be on its way, so reading waits for all of it.</summary>
        bool Near8(Win front)
        {
            if (Ahead8 == null || Clock.Ms - peered8 < 90) return false; peered8 = Clock.Ms; var n = Ahead8(); if (n == null || n.Verb != "click" && n.Verb != "fill" || string.IsNullOrEmpty(n.Target) || n.Target.IndexOf('{') >= 0 || numbered.IsMatch(n.Target) || spot.IsMatch(n.Target)) return false;
            var all = reader.Read(700); var page = Sheet(all, front.Handle); if (page == null) return false; if (bound8 != null) { Uri at; if (!Uri.TryCreate(page.Value ?? "", UriKind.Absolute, out at) || !Bare8(at.Host).Equals(Bare8(bound8), StringComparison.OrdinalIgnoreCase)) return false; }
            string name = n.Target.Trim(' ', '「', '」', '"'), want = Key(name), less = Key(sort.Replace(name, "")); bool field = n.Verb == "fill", seeks = field && searching.IsMatch(name); if (want.Length == 0) return false;
            var hits = all.Items.Where(i => i != page && !i.Words && !i.Disabled && page.Box.Contains(i.Center) && (field ? i.Kind == "输入框" : i.Kind == "链接" || i.Kind == "按钮" || i.Kind == "菜单项" || i.Kind == "标签页") && (Key(i.Name) == want || less.Length > 1 && Key(i.Name) == less || seeks && searching.IsMatch(i.Name))).GroupBy(i => i.Center.X / 40 + "," + i.Center.Y / 24).ToList();
            if (hits.Count != 1) { stands8 = Rectangle.Empty; return false; } var box = hits[0].First().Box; if (box != stands8) { stands8 = box; stood8 = Clock.Ms; return false; } if (Clock.Ms - stood8 < 150) return false; stands8 = Rectangle.Empty; early8 = Clock.Ms; return true;
        }
        static string Bare8(string host) { return host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host.Substring(4) : host; }
        /// <summary>It was filled in while the page was still loading, and some pages wipe their fields when their programs come to life. Then it is done once more, on the finished page.</summary>
        Outcome Kept8(Act a, Outcome o)
        {
            if (a.Verb != "fill" || !o.Ok || early8 == 0 || Clock.Ms - early8 > 5000) return o; early8 = 0; string want = Key(a.Text ?? ""); if (want.Length == 0 || want.IndexOf('=') >= 0) return o; var front = Windows.Describe(Native.GetForegroundWindow()); Nap.Fixed(90);
            var on = reader.Focused(); if (on != null && on.Kind == "输入框" && (on.Password || Key(on.Value ?? "").Contains(want))) return o; if (!Loaded(5000)) return o; on = reader.Focused(); if (on != null && on.Kind == "输入框" && Key(on.Value ?? "").Contains(want)) return o; var again = Carry(a, eye.Now()); Add(again, "网页那时还没加载完，填的字被它清掉了，又填了一次"); return again;
        }

        /// <summary>Waits until the page in front has loaded and there is something on it. False when that takes too long. from: the address of the page that is being left; for as long as it still stands there, the new one has not come.</summary>
        bool Loaded(int ms, string from = null)
        {
            long shown = -1; bool woke = false; long look = Clock.Ms + 3500; for (long t = Clock.Ms, calm = -1; ; Nap.For(30))
            {
                var front = Beneath(Windows.Describe(Native.GetForegroundWindow())); if (!Web(front)) return true; if (from == null && endless == front.Handle + front.Title) { Entire(front); return true; } long t1 = Clock.Ms; int letters = reader.Page(front.Handle); long t2 = Clock.Ms; bool turning = Turning(front); if (Environment.GetEnvironmentVariable("YANZI_TIMES") != null) Console.WriteLine("  page at " + (t1 - t) + ": " + letters + " letters in " + (t2 - t1) + " ms, " + (turning ? "turning" : "still") + " after " + (Clock.Ms - t2)); if (letters > 0 && !turning) { endless = null; Entire(front); return true; }
                if (turning) calm = -1; else if (calm < 0) calm = Clock.Ms; if (letters > 0 && shown < 0 && (from == null || Address() != from)) shown = Clock.Ms; if (turning && shown >= 0 && Near8(front)) return true;
                if (letters == 0 && calm >= 0 && Clock.Ms - calm > 1500) { Entire(front); return true; }       // a page of nothing but pictures
                if (shown >= 0 && !woke && Clock.Ms - shown > 1300) { woke = true; reader.Wake(front.Handle); Nap.Fixed(260); letters = reader.Page(front.Handle); if (letters >= 800) { endless = front.Handle + front.Title; return true; } }
                if (shown >= 0 && letters > 200 && Clock.Ms - shown > 2500) { endless = front.Handle + front.Title; Entire(front); return true; }       // one that never stops loading
                if (letters < 200 && turning && from == null && Clock.Ms > look) { look = Clock.Ms + 900; if (letters < 0 ? Clock.Ms - t > 5000 : Hidden(front) > 1500) { endless = front.Handle + front.Title; return true; } }       // a game: all picture and no words, and the advertisements beside it never stop loading
                if (Clock.Ms - t > ms) { bool some = Entire(front); endless = front.Handle + front.Title; return some; }
            }
        }

        string endless;       // a page that was still loading when there was enough on it to go on with. It is not waited for a second time

        /// <summary>A browser hands over only the first piece of a page while something on it, often a script from a site that cannot be reached, is still loading: the picture is full, and there are fifty letters.
        /// Moving the focus makes it catch up. Only for a page that has just come. True when there is something to read.</summary>
        bool Entire(Win front)
        {
            double view; int letters, turns = 1; if (Clock.Ms - came < 15000 || endless == front.Handle + front.Title) reader.Wake(front.Handle); for (long t = Clock.Ms; ; Nap.For(80))
            {
                letters = reader.Page(front.Handle, out view); if (letters >= 1000) break; long gone = Clock.Ms - t;
                bool few = letters * view < 60 && view < 0.7, full = !few && letters < 300 && Hidden(front) > 3500; if (!few && !full || gone > (few ? 4000 : 1500)) break;       // few: several screens long and hardly a word on it. full: hardly a word, and much to be seen
                if (gone > 500 * turns) { turns++; reader.Wake(front.Handle); }
            }
            return letters > 0;
        }

        /// <summary>How much the page shows that the program has no words for.</summary>
        int Hidden(Win front)
        {
            var s = reader.Read(900); var page = Sheet(s, front.Handle); if (page == null) return 0; var known = s.Items.Where(i => i.Window == front.Handle && i != page && i.Name.Length + i.Value.Length > 0 && i.Kind != "图片" && i.Box.Width * (long)i.Box.Height < page.Box.Width * (long)page.Box.Height / 3).Select(i => i.Box); return eye.Ink(eye.Latest, page.Box, known);
        }

        /// <summary>After a press in a browser: when a page is on its way because of it, waits until it is there.</summary>
        void Follow(Outcome o, string from)
        {
            var front = Beneath(Windows.Describe(Native.GetForegroundWindow())); if (!Web(front) || !Turning(front) && reader.Page(front.Handle) > 0) return;
            if (endless == front.Handle + front.Title) { long t = Clock.Ms; while (Clock.Ms - t < 450 && Address() == from) Nap.For(30); if (Address() == from) { eye.Settle(eye.Latest, 100, 100, 600); return; } }       // it was still loading before the press, so that says nothing about the press
            if (!Loaded(9000, from)) Add(o, "网页还没加载完"); else eye.Settle(eye.Latest, 120, 120, 900);
        }

        static int Times(string all, string want) { int n = 0; for (int i = all.IndexOf(want, StringComparison.Ordinal); i >= 0; i = all.IndexOf(want, i + want.Length, StringComparison.Ordinal)) n++; return n; }

        /// <summary>Whether a page says something. What stands in a search field, in the address or on a tab does not count: it was there before the page came.</summary>
        bool Says(Win front, string want, Scene s)
        {
            var page = Sheet(s, front.Handle); if (page == null) return false; var inside = s.Items.Where(i => i != page && page.Box.Contains(i.Center)).ToList();
            return inside.Any(i => Key(i.Name).Contains(want) || i.Kind != "输入框" && Key(i.Value).Contains(want)) || Times(Key(reader.Whole(60000) ?? ""), want) > inside.Count(i => i.Kind == "输入框" && Key(i.Value).Contains(want));
        }

        /// <summary>What stands under a name on a page, line by line, as "label: value": Iceland, and below it Capital: Reykjavik. The text of the page knows that. On the screen the nearest thing beside Iceland is the next country. Null when there is nothing of the kind.</summary>
        List<string[]> Block(string name)
        {
            string want = Key(name); if (want.Length < 2) return null; var lines = (reader.Whole(1500000) ?? "").Split('\n', '\r').Select(Bald).Where(l => l.Length > 0).ToList(); var found = new List<List<string[]>>();
            for (int i = 0; i < lines.Count; i++)
            {
                if (Key(lines[i]) != want) continue; var l = new List<string[]>();
                for (int k = i + 1; k < lines.Count && l.Count < 14; k++) { var m = Sheets.titled.Match(lines[k]); if (m.Success) { l.Add(new[] { m.Groups[1].Value.Trim(), m.Groups[2].Value.Trim() }); continue; } m = Sheets.headed.Match(lines[k]); if (m.Success && k + 1 < lines.Count && !Sheets.headed.IsMatch(lines[k + 1])) { l.Add(new[] { m.Groups[1].Value.Trim(), lines[++k] }); continue; } break; }
                if (l.Count > 0) found.Add(l);
            }
            return found.Count == 0 || found.Select(l => string.Join("\n", l.Select(x => x[0] + ":" + x[1]))).Distinct().Count() > 1 ? null : found[0];
        }

        /// <summary>What a page says about some words, when they are plain text and no field or button: the rest of the line after a label, or the line they stand in. null when they are not there, or in too many places to tell.</summary>
        string Line(string what)
        {
            if (!Web(Windows.Describe(Native.GetForegroundWindow()))) return null; string want = Key(what); var lines = (reader.Whole(60000) ?? "").Split('\n', '\r').Select(Bald).Where(l => l.Length > 0).ToList(); if (want.Length < 2) return null;
            var label = lines.Select(l => Regex.Match(l, "^" + Regex.Escape(what.Trim(' ', '「', '」', '"')) + @"\s*[:：]\s*(.+)$", RegexOptions.IgnoreCase)).Where(m => m.Success).Select(m => m.Groups[1].Value.Trim()).Distinct().ToList(); if (label.Count == 1) return label[0];
            var same = lines.FirstOrDefault(l => Key(l) == want); if (same != null) return same; var with = lines.Where(l => l.Length <= 240 && Key(l).Contains(want)).Distinct().ToList(); return with.Count == 1 ? with[0] : null;
        }

        /// <summary>An address without a browser goes to the one the goal names, then to the one in front, so that a task does not end up in two of them.</summary>
        string Same(string what)
        {
            if (!Regex.IsMatch(what.Trim(), @"^(https?://|www\.)", RegexOptions.IgnoreCase)) return what; string app = Windows.Describe(Native.GetForegroundWindow()).App, to = Regex.IsMatch(what.Trim(), "^http", RegexOptions.IgnoreCase) ? what.Trim() : "https://" + what.Trim();
            string with = Regex.IsMatch(Goal, "edge", RegexOptions.IgnoreCase) ? "msedge" : Regex.IsMatch(Goal, "chrome|谷歌浏览器", RegexOptions.IgnoreCase) ? "chrome" : browsers.Contains(app) ? app.ToLowerInvariant() : null; return with == null ? to : with + " " + to;
        }
    }
}
