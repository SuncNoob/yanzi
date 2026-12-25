using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UIAutomationClient;

namespace Yanzi
{
    sealed class Item
    {
        public int Id;
        public string Kind = "", Name = "", Value = "";
        public Rectangle Box;       // screen pixels
        public IntPtr Window;
        public bool Focused, Disabled, On, Password, Words, Fixed;     // Words: only text to read, nothing to press. Fixed: a field that cannot be written in
        public int Turned = -1;     // a switch: 1 on, 0 off, -1 when it is none
        public string[] Heads, Cells;       // a row of a classic list: the names of its columns, and what they hold
        public Point Spot;          // the part of a row that carries its name
        public Point Center { get { return Spot.IsEmpty ? new Point(Box.X + Box.Width / 2, Box.Y + Box.Height / 2) : Spot; } }
    }

    /// <summary>What is in front right now, as text: exact names and places the picture alone would leave to guessing.</summary>
    sealed class Scene
    {
        public List<Item> Items = new List<Item>(), Away = new List<Item>();      // Away: on the page, but not in view
        public Win Front = new Win { Title = "", Class = "", App = "" };
        public List<string> Others = new List<string>();
        public Item Focus;
        public int Ms;
        public bool Partial, Private;       // Private: the window in front is the person's own

        public string Describe(int screenW, int screenH, int limit)
        {
            var s = new StringBuilder();
            if (Private) return "前台是用户自己的窗口，不能动它，画面里它是灰色的。要用的程序、文件和网址都自己 open。\n";
            s.Append("前台窗口：").Append(Front.App).Append("「").Append(Front.Title).Append("」\n");
            if (Front.App == "win32calc") s.Append("换模式：click 「查看」，再 click 菜单里的（标准型、日期计算、单位转换……）。数字和算式直接 type，比如 type 12*3-4= ，不要点数字键；答案用 get 结果。\n");
            else if (Front.App == "mspaint") s.Append("画实心图形：选颜色，选形状，drag 画出来，再 click 「填充」（油漆桶），click 形状的中间。「形状填充」用的是颜色 2，多半是白色，不用它。\n");
            else if (Front.Class == "#32770" && Items.Any(i => (i.Kind == "输入框" || i.Kind == "下拉框") && System.Text.RegularExpressions.Regex.IsMatch(i.Name, "^(文件名|File name)"))) s.Append("这是选文件的窗口，不用一层层点文件夹：fill 「文件名」 = 完整路径，再 key enter。\n");
            else if (Front.App == "charmap") s.Append("字符进「复制字符」框有两种做法，只用一种：click 字符再 click 选择(S)，或者 double 字符。两种都做就会有两个。\n");
            else if (Front.Title == "计算器" || Front.Title == "Calculator") s.Append("计算器停在上次用的模式。换模式：click 「打开导航」，再 click 模式的名字（标准、日期计算、长度……）。数字和算式直接 type，比如 type 12*3-4= ，不要点数字键；答案用 get 显示结果。\n");
            if (Others.Count > 0) s.Append("后面还开着：").Append(string.Join("、", Others.Select(o => "「" + o + "」"))).Append('\n');
            if (Focus != null) s.Append("光标在：").Append(Focus.Kind).Append(Focus.Name.Length > 0 ? "「" + Cut(Focus.Name, 30) + "」" : "").Append(Focus.Value.Length > 0 ? "，内容：" + Cut(Focus.Value, 200) : "").Append('\n');
            int n = 0; bool cut = false;
            for (int k = 0; k < Items.Count; k++)
            {
                var i = Items[k]; if (Dull(i)) continue; cut |= Long(i);
                if (n++ >= limit) { s.Append("（还有 ").Append(Items.Skip(k).Count(x => !Dull(x))).Append(" 项没列出）\n"); break; }
                var c = i.Center;
                // A row of a table reads better as one line.
                int last = k; if (i.Kind == "数据项") while (last + 1 < Items.Count && Items[last + 1].Kind == "数据项" && Items[last + 1].Window == i.Window && Math.Abs(Items[last + 1].Center.Y - c.Y) <= 6 && Items[last + 1].Center.X > Items[last].Center.X) last++;
                if (last > k)
                {
                    s.Append('e').Append(i.Id).Append('-').Append('e').Append(Items[last].Id).Append(" 一行「").Append(string.Join(" | ", Items.Skip(k).Take(last - k + 1).Select(x => Cut(x.Value.Length > 0 && x.Value != x.Name ? x.Name + "=" + x.Value : x.Name, 60)))).Append("」").Append(Items.Skip(k).Take(last - k + 1).Any(x => x.On) ? " 已选" : "").Append(' ').Append(c.X * 1000 / screenW).Append(',').Append(c.Y * 1000 / screenH).Append('\n'); k = last; continue;
                }
                // So does a name with its value beside it.
                var beside = k + 1 < Items.Count ? Items[k + 1] : null; if (i.Kind == "文字" && beside != null && beside.Kind == "文字" && beside.Window == i.Window && i.Value.Length == 0 && beside.Value.Length == 0 && i.Name.Length <= 20 && beside.Name.Length > 0 && !i.Name.Any(char.IsDigit) && beside.Box.X >= i.Box.Right - 4 && Math.Abs(beside.Center.Y - c.Y) * 2 < i.Box.Height && !Items.Any(x => x.Kind == "文档" && x.Window == i.Window))
                { s.Append("· ").Append(i.Name.TrimEnd(':', '：', ' ')).Append("：").Append(Cut(beside.Name, 80)).Append(' ').Append(c.X * 1000 / screenW).Append(',').Append(c.Y * 1000 / screenH).Append('\n'); k++; continue; }
                var parts = Parts(i); if (parts.Count >= 3) { s.Append('e').Append(i.Id).Append(" 日期框「").Append(i.Name).Append("」 内容：").Append(parts.All(x => x.Value.Trim('0').Length == 0) ? "空" : string.Join("-", parts.Select(x => x.Value.PadLeft(2, '0')))).Append(' ').Append(c.X * 1000 / screenW).Append(',').Append(c.Y * 1000 / screenH).Append('\n'); continue; }
                if (i.Kind == "区域") { s.Append('e').Append(i.Id).Append(" 区域").Append(i.Name.Length > 0 ? "「" + Cut(i.Name, 40) + "」" : "").Append(" 从 ").Append(i.Box.X * 1000 / screenW).Append(',').Append(i.Box.Y * 1000 / screenH).Append(" 到 ").Append(i.Box.Right * 1000 / screenW).Append(',').Append(i.Box.Bottom * 1000 / screenH).Append("（可以在里面画、拖）\n"); continue; }
                s.Append(i.Words ? "·" : "e" + i.Id).Append(' ').Append(i.Kind);
                if (i.Name.Length > 0) s.Append("「").Append(Cut(i.Name, i.Words ? 80 : 40)).Append("」");       // see Long
                if (i.Value.Length > 0 && i.Value != i.Name) s.Append(" 内容：").Append(i.Name == "命令行" && i.Value.Length > 1800 ? "…" + i.Value.Substring(i.Value.Length - 1800) : Cut(i.Value, i.Name == "命令行" ? 1800 : 200));
                if (i.On) s.Append(" 已选"); if (i.Focused) s.Append(" 有光标"); if (i.Disabled) s.Append(" 灰色");
                s.Append(' ').Append(c.X * 1000 / screenW).Append(',').Append(c.Y * 1000 / screenH).Append('\n');
            }
            if (Away.Count > 0) s.Append("这一屏以外还有：").Append(string.Join("、", Away.Select(i => (i.Words ? "" : i.Kind) + "「" + Cut(i.Name, 24) + "」" + (i.Value.Length > 0 && i.Value != i.Name && i.Kind != "按钮" ? "=" + Cut(i.Value, 20) : "") + (i.On ? " 已选" : "")))).Append("（写名字就会自己滚过去）\n");
            if (cut) s.Append("（名字后面带 … 的没有显示全，不要自己补：click 不用写全，要抄下来就先 get 它的编号，再写 {结果}）\n");
            if (Partial) s.Append("（界面还没读完）\n");
            return s.ToString();
        }

        /// <summary>A name that the models only get the beginning of.</summary>
        public static bool Long(Item i) { return i.Name.Trim().Length > (i.Words ? 80 : 40); }

        /// <summary>All that can be told apart on this screen, to notice that nothing has come of a round.</summary>
        public string Mark() { return Front.App + "|" + string.Join("|", Items.Where(i => i.Kind != "标签页").Select(i => i.Kind + i.Name + "=" + i.Value + (i.On ? "+" : ""))); }

        static readonly System.Text.RegularExpressions.Regex frame = new System.Text.RegularExpressions.Regex(@"^(最小化|还原|最大化|刷新|查看站点信息|搜索标签页|新建标签页|添加新标签页|收藏夹|搜索图标|系统|隐藏菜单|翻译|设置及其他.*|将此页面添加到收藏夹.*|.*个人资料，请登录|进入阅读模式.*|Minimize|Maximize|Restore|Refresh|Search tabs|New tab|Favorites|View site information|Settings and more.*)$");

        /// <summary>Listed for nobody: the buttons around every window, and labels that repeat the name of the field beside them. They can still be clicked by name.</summary>
        bool Dull(Item i)
        {
            if (i.Focused) return false; if (frame.IsMatch(i.Name)) return true;
            if ((i.Name == "关闭" || i.Name == "Close") && i.Box.Top <= Front.Box.Top + 40 && i.Box.Right >= Front.Box.Right - 40) return true;
            if (i.Kind == "列表项" && !i.On) { var links = Items.Where(o => (o.Kind == "链接" || o.Kind == "按钮") && o.Window == i.Window && i.Box.Contains(o.Center)).ToList(); if (links.Any(o => o.Name == i.Name) || links.Count >= 4) return true; }       // the links in it say the same
            if (i.Kind == "数字框" || i.Name == "/" || i.Name == "显示日期选择器") { var of = Items.FirstOrDefault(o => o.Kind == "输入框" && o != i && o.Box.Contains(i.Center)); if (of != null && Parts(of).Count >= 3) return true; }
            return i.Words && Items.Any(o => !o.Words && o.Name == i.Name && Math.Abs(o.Center.Y - i.Center.Y) < 120 && Math.Abs(o.Center.X - i.Center.X) < 420);
        }

        /// <summary>The year, month and day inside a date field.</summary>
        List<Item> Parts(Item field) { return field.Kind != "输入框" ? new List<Item>() : Items.Where(o => o.Kind == "数字框" && field.Box.Contains(o.Center)).ToList(); }

        public static string Cut(string t, int max)
        {
            t = t.Replace("\r\n", "⏎").Replace('\r', '⏎').Replace('\n', '⏎').Trim();
            return t.Length <= max ? t : t.Substring(0, max) + "…";
        }
    }

    sealed partial class Reader
    {
        const int Name = 30005, Kind = 30003, Box = 30001, Enabled = 30010, Offscreen = 30022, Focus = 30008, Value = 30045, Toggle = 30086, Selected = 30079, Secret = 30019, ReadOnly = 30046, GridRow = 30064, GridColumn = 30065;
        static readonly Dictionary<int, string> kinds = new Dictionary<int, string> {
            {50000,"按钮"},{50002,"复选框"},{50003,"下拉框"},{50004,"输入框"},{50005,"链接"},{50007,"列表项"},{50009,"菜单"},{50011,"菜单项"},{50013,"单选"},{50015,"滑块"},{50016,"数字框"},{50019,"标签页"},
            {50020,"文字"},{50024,"树节点"},{50029,"数据项"},{50030,"文档"},{50031,"按钮"},{50035,"列标题"},{50006,"图片"} };
        // Not every program marks its password boxes, so the label counts too.
        static readonly System.Text.RegularExpressions.Regex secrets = new System.Text.RegularExpressions.Regex(@"密码|口令|验证码|password|passcode|\bpin\b|\bcvv\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly HashSet<string> noise = new HashSet<string> { "上一行", "下一行", "向上翻页", "向下翻页", "左移一列", "右移一列", "向左翻页", "向右翻页", "筛选器下拉列表", "Line up", "Line down", "Page up", "Page down", "Filter dropdown" };
        readonly CUIAutomation8 uia;
        readonly IUIAutomationCacheRequest cache;
        readonly IUIAutomationCondition wanted, areas;
        readonly IUIAutomationCacheRequest entire;       // a window with all that is in it, in one answer
        readonly IUIAutomationCacheRequest live; readonly IUIAutomationCondition away, unseen, below;
        static int screenW { get { return Native.GetSystemMetrics(0); } } static int screenH { get { return Native.GetSystemMetrics(1); } }

        static readonly bool times = Environment.GetEnvironmentVariable("YANZI_TIMES") != null;
        public Func<Win, bool> Mine = delegate { return true; };        // windows the person had open before are nobody's business

        public Reader()
        {
            uia = new CUIAutomation8();
            var two = (IUIAutomation2)uia; two.ConnectionTimeout = 1500; two.TransactionTimeout = 1500;
            cache = uia.CreateCacheRequest();
            foreach (var p in new[] { Name, Kind, Box, Enabled, Offscreen, Focus, Value, Toggle, Selected, Secret, ReadOnly }) cache.AddProperty(p);
            cache.AutomationElementMode = AutomationElementMode.AutomationElementMode_None; entire = uia.CreateCacheRequest(); foreach (var p in new[] { Name, Kind, Box, Enabled, Offscreen, Focus, Value, Toggle, Selected, Secret, ReadOnly }) entire.AddProperty(p); entire.AutomationElementMode = AutomationElementMode.AutomationElementMode_None; entire.TreeScope = TreeScope.TreeScope_Subtree;
            live = uia.CreateCacheRequest(); foreach (var p in new[] { Name, Kind, Box, Enabled, Offscreen, Focus, Value, Toggle, Selected, Secret, ReadOnly }) live.AddProperty(p);
            away = uia.CreateAndCondition(uia.CreateAndCondition(uia.CreatePropertyCondition(Offscreen, true), uia.CreatePropertyCondition(Enabled, true)), uia.CreateOrConditionFromArray(new[] { 50000, 50002, 50003, 50004, 50013 }.Select(k => uia.CreatePropertyCondition(Kind, k)).ToArray()));
            below = uia.CreateAndCondition(uia.CreatePropertyCondition(Offscreen, true), uia.CreateOrConditionFromArray(new[] { 50000, 50002, 50003, 50004, 50005, 50013, 50020 }.Select(k => uia.CreatePropertyCondition(Kind, k)).ToArray()));
            var types = kinds.Keys.Select(k => uia.CreatePropertyCondition(Kind, k)).ToArray();
            areas = uia.CreateAndCondition(uia.CreatePropertyCondition(Offscreen, false), uia.CreateOrConditionFromArray(new[] { 50026, 50033, 50025, 50006 }.Select(k => uia.CreatePropertyCondition(Kind, k)).ToArray()));
            unseen = uia.CreateAndCondition(uia.CreatePropertyCondition(Offscreen, true), uia.CreateOrConditionFromArray(types));
            wanted = uia.CreateAndCondition(uia.CreatePropertyCondition(Offscreen, false), uia.CreateOrConditionFromArray(types));
        }

        /// <summary>Whether a field with this label is one for a password.</summary>
        internal static bool Hush(string label) { return secrets.IsMatch(label); }

        static long lateAt;       // when a question was given up last

        /// <summary>Asks another program something it may never answer. After the time the question is dropped: the thread that asked ends when an answer comes after all, and nothing is done with that.</summary>
        internal static T Soon1<T>(Func<T> question, T none, int ms)
        {
            T r = none; Exception bad = null; var ready = new ManualResetEvent(false);
            ThreadPool.QueueUserWorkItem(delegate { try { r = question(); } catch (Exception e) { bad = e; } finally { ready.Set(); } });
            if (!ready.WaitOne(ms)) { Interlocked.Exchange(ref lateAt, Clock.Ms); if (times) Console.WriteLine("    no answer within " + ms + " ms"); return none; }
            if (bad == null) return r; if (Theirs(bad)) return none; System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(bad).Throw(); return none;
        }

        /// <summary>What another program can answer with when it is asked something it does not know: each of them is only a number on the way here, and Windows makes one of these of it.</summary>
        internal static bool Theirs(Exception e) { return e is System.Runtime.InteropServices.COMException || e is NotSupportedException || e is NotImplementedException || e is InvalidOperationException || e is ArgumentException || e is UnauthorizedAccessException || e is TimeoutException; }

        readonly HashSet<IntPtr> deaf = new HashSet<IntPtr>();       // dialogs that do not answer the reading interface, although they answer Windows itself
        bool Deaf(IntPtr h) { lock (deaf) return deaf.Contains(h); }

        readonly Dictionary<uint, long> mute = new Dictionary<uint, long>();       // programs with such a dialog, and since when: the next one they open is most likely no better

        /// <summary>A dialog of a program whose last one did not answer. It gets a third of a second to show that it does.</summary>
        bool Mute1(IntPtr h) { var w = Windows.Describe(h); long at; lock (deaf) return Older.Fits(w) && mute.TryGetValue(w.Pid, out at) && Clock.Ms - at < 60000; }

        readonly Dictionary<IntPtr, long> empty5 = new Dictionary<IntPtr, long>();       // dialogs that answer at once and have nothing to say, and since when
        /// <summary>A dialog that has been there for a while and still says that nothing is in it.</summary>
        bool Empty5(IntPtr h, bool bare) { long at; lock (deaf) { if (!bare) { empty5.Remove(h); return false; } if (empty5.TryGetValue(h, out at)) return Clock.Ms - at > 250; if (Older.Fits(Windows.Describe(h))) empty5[h] = Clock.Ms; return false; } }

        /// <summary>From now on a dialog is asked by window messages, provided it says anything that way. drawn: also when a part of it cannot be had so.</summary>
        bool Older1(IntPtr h, bool drawn)
        {
            var w = Windows.Describe(h); if (h != Native.GetForegroundWindow() || !Older.Fits(w) || !Mine(w) || !drawn && Older.Drawn(h) || !Older.Items(h).Any(i => !i.Words)) return false; if (times) Console.WriteLine("    this dialog is asked by window messages from now on"); lock (deaf) { deaf.Add(h); mute[w.Pid] = Clock.Ms; } return true;
        }

        /// <summary>The front window as it is when it has to be asked that way. Null for all others.</summary>
        Scene Plainly1()
        {
            IntPtr front = Native.GetForegroundWindow(); if (!Deaf(front)) return null; long t = Clock.Ms; var w = Windows.All().FirstOrDefault(x => x.Handle == front); if (w == null || !Older.Fits(w)) { lock (deaf) deaf.Remove(front); return null; }
            var s = new Scene { Front = w, Items = Older.Items(front) }; s.Focus = s.Items.FirstOrDefault(i => i.Focused); for (int i = 0; i < s.Items.Count; i++) s.Items[i].Id = i + 1; s.Ms = (int)(Clock.Ms - t); if (times) Console.WriteLine("  read by messages " + s.Ms + " ms, " + s.Items.Count + " items"); return s;
        }

        /// <summary>Asks the window in front something. Any program may need a while, but a dialog that has not answered after a second and a half is asked another way from then on.</summary>
        T Ask1<T>(Func<T> question, T none, int ms = 9000)
        {
            IntPtr front = Native.GetForegroundWindow(); if (Deaf(front)) return none; bool dialog = Older.Fits(Windows.Describe(front)); long before = Interlocked.Read(ref lateAt); T r = Soon1(question, none, !dialog ? ms : Math.Min(ms, Mute1(front) ? 350 : 1500)); if (dialog && Interlocked.Read(ref lateAt) != before) Older1(front, false); return r;
        }

        sealed class Going { public int Took; public long End; public Scene Live = new Scene(); public ManualResetEvent Done = new ManualResetEvent(false); public long At = Clock.Ms; public IntPtr Front; public bool Wide; }
        Going going; readonly object turn = new object(); readonly Dictionary<IntPtr, int> took = new Dictionary<IntPtr, int>(); long tiredAt, over, pause = 1000; IntPtr tired; public long TiredAt { get { return tiredAt; } }       // when the last long reading was over, and of which window

        /// <summary>Management consoles and windows with a classic list load in the same thread that answers questions, so nothing is asked until they answer at all.</summary>
        public void Rest(int lag = 0) { IntPtr h = Native.GetForegroundWindow(); if (Managed(Windows.Describe(h)) || Rows.In(h).Count > 0) Windows.Calm(h, 40000, lag); }

        /// <summary>Reads the front window and whatever pops up over it. Keeps to the budget, so a frozen program gives a shorter list; a window that is known to answer slowly gets the time it needs.</summary>
        bool Holds(bool wide) { var g = going; return g != null && g.Done.WaitOne(0) && !g.Live.Partial && g.Front == Native.GetForegroundWindow() && (!wide || g.Wide) && g.At > Hand.At && (g.Took > (Paged8(g) ? 900 : 240) && Clock.Ms - g.End < Math.Min(g.Took, 2500) || g.Live.Items.Count > 0 && Moved != null && Moved() < g.At - 40 && (Clock.Ms - g.End < 260 || Clock.Ms - g.End < 4000 && Pulse.Near < g.At)); }
        /// <summary>A web page may bring in what is waited for at any moment. Any other window that takes long to read, and has not been touched since, is left alone for as long as the reading took.</summary>
        static bool Paged8(Going g) { var f = g.Live.Front; return f == null || f.Class.StartsWith("Chrome_WidgetWin", StringComparison.Ordinal) || f.Class == "MozillaWindowClass"; }
        public Func<long> Moved;        // when the picture changed last. While it stands still, what was read a moment ago still holds

        /// <summary>How long it took to read the window in front the last time.</summary>
        public int Lasts8 { get { int ms; lock (turn) return took.TryGetValue(Native.GetForegroundWindow(), out ms) ? ms : 0; } }

        /// <summary>Waits for a reading, but no longer than its window stays in front.</summary>
        static bool Await1(Going g, int ms)
        {
            for (long t = Clock.Ms; ; ) { long left = ms - (Clock.Ms - t); if (g.Done.WaitOne((int)Math.Max(0, Math.Min(left, 80)))) return true; if (left <= 80 || Native.GetForegroundWindow() != g.Front) return g.Done.WaitOne(0); }
        }

        /// <summary>A program that is asked again the moment it has answered gets nothing else done, and what is waited for comes later.</summary>
        void Breath() { Going g; lock (turn) g = going; if (g == null || !g.Done.WaitOne(0) || g.Front != Native.GetForegroundWindow() || g.At <= Hand.At) return; int more = Math.Min(60, g.Took / 3) - (int)(Clock.Ms - g.End); if (more > 0) Nap.For(more); }

        /// <summary>Starts to read what is in front, while something else is still being done. Whoever wants it next finds it ready, or half done.</summary>
        public void Ahead(bool wide)
        {
            if (Dry.Page != null) return; IntPtr front = Native.GetForegroundWindow(); lock (turn) { if (Holds(wide) || tired == front || going != null && !going.Done.WaitOne(0) && going.Front == front && going.At > Hand.At && (!wide || going.Wide)) return; } if (Deaf(front) || Rows.In(front).Count > 0 || Managed(Windows.Describe(front))) return; ThreadPool.QueueUserWorkItem(delegate { try { Read(900, wide, true); } catch (Exception e) { System.Diagnostics.Trace.WriteLine("ahead: " + e.Message); } });
        }

        public Scene Read(int budget, bool wide = false) { return Meter.In('t', () => Read(budget, wide, false)); }
        Scene Read(int budget, bool wide, bool second)       // wide: also what the page holds out of view. second: the window changed during the first try
        {
            if (Dry.Page != null) return new Scene { Front = Dry.Front(Native.GetForegroundWindow()) };
            // Every question is answered by the program itself. One that is still loading gets no further when it is asked without a pause.
            // A slow window that has just been read, and nothing has been done to it since then: what it said still holds. Asking again would take seconds.
            var plainly = Plainly1(); if (plainly != null) return plainly; bool held; lock (turn) held = Holds(wide); if (!held) Rest(); for (; !held && tired == Native.GetForegroundWindow() && Clock.Ms - tiredAt < 10000 && Clock.Ms - over < pause; ) Nap.For(30); if (!held) Breath();
            long t = Clock.Ms; Going g; bool fresh = false; int needs;
            lock (turn)
            {
                IntPtr front = Native.GetForegroundWindow(); g = going;       // a slow window that is still being read, with nothing done to it since: wait for that one, starting over would never get there
                if (Holds(wide)) { } else if (g == null || g.Done.WaitOne(0) || g.Front != front || wide && !g.Wide || g.At <= Hand.At) { g = going = new Going { Front = front, Wide = wide }; fresh = true; } took.TryGetValue(front, out needs);
            }
            var live = g.Live;
            if (fresh) ThreadPool.QueueUserWorkItem(delegate
            {
                try { Fill(g.Live, g.Wide); }
                catch (Exception e) { g.Live.Partial = true; if (!(e is System.Runtime.InteropServices.COMException)) System.Diagnostics.Trace.WriteLine("read: " + e); }       // nobody else could catch it here, and the whole program would be gone
                finally { lock (turn) { int ms = (int)(Clock.Ms - g.At); took[g.Front] = ms; g.Took = ms; g.End = Clock.Ms; over = Clock.Ms; bool slow = ms > 2200 || g.Live.Partial && ms > 900; if (slow) { tired = g.Front; tiredAt = over; } else if (tired == g.Front && !g.Live.Partial && ms < 900) tired = IntPtr.Zero; /* a reading that broke off at once is no slow window, and one that answers quickly again is rested */ pause = Math.Max(slow ? 1000 : 700, Math.Min(ms * (slow ? 1 : 3), 2500)); } g.Done.Set(); }
            });
            bool quiet = Mute1(g.Front), finished = Await1(g, quiet ? 350 : Math.Max(budget, Math.Min(needs * 3 / 2, 4500))); if (!finished && !second && Native.GetForegroundWindow() != g.Front) return Read(budget, wide, true); if (!finished) { bool none, bare1; lock (live) { none = live.Items.Count == 0 && !live.Private; bare1 = !live.Private && live.Items.All(i => i.Window != g.Front); } if (bare1 && Older1(g.Front, quiet)) return Plainly1() ?? new Scene(); if (none) finished = Await1(g, 2500); if (none && !finished && Older1(g.Front, true)) return Plainly1() ?? new Scene(); } else { bool bare2; lock (live) bare2 = !live.Private && live.Items.All(i => i.Window != g.Front); if (Empty5(g.Front, bare2) && Older1(g.Front, false)) return Plainly1() ?? new Scene(); } var s = new Scene();      // acting blind costs more than waiting a little
            lock (live) { s.Items = live.Items.ToList(); s.Away = live.Away; s.Front = live.Front; s.Others = live.Others.ToList(); s.Focus = live.Focus; s.Partial = !finished || live.Partial; s.Private = live.Private; }
            for (int i = 0; i < s.Items.Count; i++) s.Items[i].Id = i + 1;
            s.Ms = (int)(Clock.Ms - t); if (times) Console.WriteLine("  read " + s.Ms + " ms, " + s.Items.Count + " items" + (fresh ? "" : ", the same") + (s.Partial ? ", unfinished" : "") + ": " + string.Join(" ", s.Items.Where(i => i.Kind == "图片" || i.Kind == "文字").Take(3).Select(i => Scene.Cut(i.Name, 30))));
            return s;
        }

        /// <summary>The part of the screen the front window takes up, together with the menus and lists that hang out of it.</summary>
        public Rectangle Stage()
        {
            IntPtr front = Native.GetForegroundWindow(); var screen = new Rectangle(0, 0, Native.GetSystemMetrics(0), Native.GetSystemMetrics(1)); var all = Windows.All(); var main = all.FirstOrDefault(w => w.Handle == front); if (main == null || !Mine(main)) return screen; var r = main.Box;
            foreach (var w in all) { if (w.Handle == front) break; if (w.App != "yanzi" && !Windows.Bar(w) && w.Class != "tooltips_class32" && (w.Pid == main.Pid || w.Popup && (long)w.Box.Width * w.Box.Height < (long)screen.Width * screen.Height * 3 / 4)) r = Rectangle.Union(r, w.Box); }
            r.Intersect(screen); return r.Width < 40 || r.Height < 40 ? screen : r;
        }

        readonly HashSet<IntPtr> bare = new HashSet<IntPtr>();       // windows whose labels have nothing hidden beside them

        /// <summary>A label that ends with a colon and has nothing to its right: the value may be there all the same, cut off by a window that is too narrow.</summary>
        void Hanging(Scene s, Win w)
        {
            List<Item> hang; lock (s) hang = s.Items.Where(i => i.Kind == "文字" && i.Window == w.Handle && i.Value.Length == 0 && System.Text.RegularExpressions.Regex.IsMatch(i.Name, "[:：]$") && !s.Items.Any(o => o != i && o.Box.X >= i.Box.Right - 4 && Math.Abs(o.Center.Y - i.Center.Y) < i.Box.Height * 0.7)).ToList(); lock (bare) if (hang.Count == 0 || bare.Contains(w.Handle)) return;
            var cut = Cut(w.Handle); int n = 0; foreach (var l in hang) { string v = Right(l, cut); if (v.Length > 0) { lock (s) l.Value = v; n++; } } if (n == 0) lock (bare) bare.Add(w.Handle);
        }

        /// <summary>Which parts of the screen show windows that are the person's own business: later rectangles lie on top of earlier ones.</summary>
        public List<KeyValuePair<Rectangle, bool>> Curtains()
        {
            var all = Windows.All(); all.Reverse(); return all.Where(w => !Windows.Shell(w) && !Windows.Bar(w) && w.Box.Width > 0).Select(w => new KeyValuePair<Rectangle, bool>(w.Box, w.App != "yanzi" && !Mine(w))).ToList();
        }

        void Fill(Scene s, bool wide)
        {
            whole8 = null; whole8In = IntPtr.Zero; try { Fill8(s, wide); } finally { whole8 = null; whole8In = IntPtr.Zero; }
        }
        readonly Dictionary<IntPtr, KeyValuePair<Rectangle, long>> hollow = new Dictionary<IntPtr, KeyValuePair<Rectangle, long>>();       // little windows that lie over the one in front and have nothing in them, such as a shadow or a gadget
        void Fill8(Scene s, bool wide)
        {
            var all = Windows.All(); IntPtr front = Native.GetForegroundWindow(); var pick = new List<Win>(); Win main = null;
            foreach (var w in all) if (w.Handle == front) main = w;
            if (main == null || main.App == "yanzi") main = all.FirstOrDefault(w => w.App != "yanzi" && !w.Popup && !Windows.Bar(w)) ?? new Win { Title = "", Class = "", App = "" };
            foreach (var w in all)
            {
                if (w.App == "yanzi" || Windows.Bar(w) && !Windows.Bar(main) && !Windows.Shell(main) || Windows.Notice(w) && w.Handle != main.Handle) continue;       // nobody asked for what comes up in the corner of the screen, and what it says is for the person
                if (w.Handle == main.Handle) { pick.Add(w); break; }
                if (w.Popup && w.Box.Width * w.Box.Height < screenW * screenH * 3 / 4 && w.Class != "tooltips_class32" || w.Pid == main.Pid) pick.Add(w);      // menus, lists and dialogs over the front window
            }
            if (pick.Count > 5) pick = pick.Skip(pick.Count - 5).ToList();
            lock (s)
            {
                s.Front = main;
                foreach (var w in all) if (w.Handle != main.Handle && w.Title.Length > 0 && !w.Popup && !Windows.Shell(w) && !Windows.Bar(w) && w.App != "yanzi" && s.Others.Count < 8 && !pick.Contains(w) && Mine(w)) s.Others.Add(Scene.Cut(w.Title, 40));
            }
            if (!Mine(main)) { lock (s) s.Private = true; return; }
            foreach (var w in pick)
            {
                KeyValuePair<Rectangle, long> none; if (w.Handle != main.Handle) lock (hollow) if (hollow.TryGetValue(w.Handle, out none) && none.Key == w.Box && Clock.Ms - none.Value < 3000 && Pulse.Near < none.Value) continue;
                var found = Window(w, some => { lock (s) s.Items.AddRange(some.Where(i => !s.Items.Any(o => o.Kind == i.Kind && o.Name == i.Name && o.Box == i.Box)).ToList()); });
                if (w.Handle != main.Handle) lock (hollow) { if (hollow.Count > 60) hollow.Clear(); if (found.Count == 0) hollow[w.Handle] = new KeyValuePair<Rectangle, long>(w.Box, Clock.Ms); else hollow.Remove(w.Handle); }
                lock (s) s.Items.AddRange(found.Where(i => !s.Items.Any(o => o.Kind == i.Kind && o.Name == i.Name && o.Box == i.Box)).ToList());
            }
            lock (s) { var lists = s.Items.Where(i => i.Kind == "下拉框").ToList(); if (lists.Count > 0) s.Items.RemoveAll(i => i.Kind == "按钮" && !i.Focused && lists.Any(l => l.Box.Contains(i.Box) && i.Box.Width < 60 && i.Box.Width * 2 < l.Box.Width)); }       // the small arrow of a list box is called "open" too, and is nothing of its own
            if (Gate.Prompt(main)) { string said = Printed(main.Handle); if (said.Length > 0) lock (s) { s.Items.RemoveAll(i => i.Kind == "文字" && i.Window == main.Handle); s.Items.Add(new Item { Window = main.Handle, Kind = "文档", Name = "命令行", Value = said, Box = main.Box }); } }
            var f = Focused(); if (f != null) lock (s) s.Focus = f;
            if (Managed(main) || Rows.In(main.Handle).Count > 0) return; Hanging(s, main); if (!wide) return; bool page; lock (s) page = s.Items.Any(i => i.Kind == "文档" && i.Window == main.Handle); if (page || main.Class == "ApplicationFrameWindow" || main.Class == "WinUIDesktopWin32WindowClass") { var more = Away(main, page); lock (s) s.Away = more; }      // a classic list has hundreds of rows, and going through them to look for a page keeps the program busy for half a minute
        }

        /// <summary>The last lines in a command window.</summary>
        string Printed(IntPtr window)
        {
            try
            {
                var e = uia.ElementFromHandle(window).FindFirst(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreateAndCondition(uia.CreatePropertyCondition(30040, true), uia.CreatePropertyCondition(Offscreen, false)), uia.CreateOrCondition(uia.CreatePropertyCondition(30012, "TermControl"), uia.CreatePropertyCondition(Kind, 50030)))); var t = e == null ? null : e.GetCurrentPattern(10014) as IUIAutomationTextPattern;
                return t == null ? "" : string.Join("\n", t.DocumentRange.GetText(200000).Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).Reverse().Take(40).Reverse());
            }
            catch (System.Runtime.InteropServices.COMException) { return ""; }
        }

        /// <summary>Words and fields that exist in a window although it is too small to show them.</summary>
        List<Item> Cut(IntPtr window)
        {
            var all8 = whole8In == window ? whole8 : null; if (all8 != null) return all8.Hidden.Where(e => e.CachedControlType == 50004 || e.CachedControlType == 50020).Take(600).Select(e => Make(e, window)).Where(i => !i.Password && i.Box.Width > 0).ToList();
            try
            {
                var found = uia.ElementFromHandle(window).FindAllBuildCache(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreatePropertyCondition(Offscreen, true), uia.CreateOrCondition(uia.CreatePropertyCondition(Kind, 50004), uia.CreatePropertyCondition(Kind, 50020))), cache);
                return found == null ? new List<Item>() : Enumerable.Range(0, Math.Min(found.Length, 600)).Select(k => Make(found.GetElement(k), window)).Where(i => !i.Password && i.Box.Width > 0).ToList();
            }
            catch (System.Runtime.InteropServices.COMException) { return new List<Item>(); }
        }

        static string Right(Item label, List<Item> from)
        {
            var near = from.Where(i => i.Box.X >= label.Box.Right - 4 && i.Box.X - label.Box.Right < 600 && Math.Abs(i.Center.Y - label.Center.Y) < label.Box.Height * 0.6).OrderBy(i => i.Box.X).FirstOrDefault(); return near == null ? "" : near.Value.Trim().Length > 0 ? near.Value.Trim() : near.Name;
        }

        /// <summary>Whether to keep from going through everything in a window. A classic list answers cell by cell: a few hundred services keep their window busy for minutes, and whoever asked waits as long.</summary>
        static bool Endless(IntPtr window) { return Rows.In(window).Any(l => Rows.Count(l) > 40) || Managed(Windows.Describe(window)) && Rows.In(window, true).Count > 0; }

        /// <summary>Event Viewer, Services, Device Manager and the like. A list there can be empty at one moment and have fifty thousand rows at the next; whoever is just walking through the window then does not come out for a minute.</summary>
        static bool Managed(Win w) { return w.App == "mmc"; }

        /// <summary>Fields and buttons of the page that are further down or up, so that nobody has to scroll to learn of them.</summary>
        public List<Item> Away(Win w, bool web)
        {
            var o = new List<Item>(); if (!web && Endless(w.Handle)) return o; var all8 = !web && whole8In == w.Handle ? whole8 : null;
            if (all8 != null)
            {
                foreach (var e in all8.Hidden.Where(e => below8.Contains(e.CachedControlType)).Take(300)) { if (o.Count >= 44) break; var it = Make(e, w.Handle); if (it.Name.Length > 0 && !noise.Contains(it.Name) && !o.Any(x => x.Kind == it.Kind && x.Name == it.Name)) o.Add(it); } return o;
            }
            try
            {
                var page = uia.ElementFromHandle(w.Handle); if (web) page = page.FindFirst(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreatePropertyCondition(Kind, 50030), uia.CreatePropertyCondition(Offscreen, false))); if (page == null) return o;
                var found = page.FindAllBuildCache(TreeScope.TreeScope_Descendants, web ? away : below, cache);        // pages of Settings and other new programs: their words as well, there are not many
                for (int i = 0; i < Math.Min(found.Length, 300) && o.Count < (web ? 24 : 44); i++) { var it = Make(found.GetElement(i), w.Handle); if (it.Name.Length > 0 && !noise.Contains(it.Name) && !o.Any(x => x.Kind == it.Kind && x.Name == it.Name)) o.Add(it); }
            }
            catch (System.Runtime.InteropServices.COMException) { }
            return o;
        }

        static readonly int[] below8 = { 50000, 50002, 50003, 50004, 50005, 50013, 50020 };
        /// <summary>How many things out of view fit. Nothing is scrolled.</summary>
        public int Beyond(Func<Item, bool> fit)
        {
            IntPtr front = Native.GetForegroundWindow(); if (Rows.In(front).Count > 0 || Endless(front)) return 0;
            return Ask1(() => { var found = uia.ElementFromHandle(front).FindAllBuildCache(TreeScope.TreeScope_Descendants, unseen, live); int n = 0; for (int i = 0; i < Math.Min(found.Length, 6000); i++) if (fit(Make(found.GetElement(i), IntPtr.Zero))) n++; return n; }, 0);
        }

        /// <summary>Scrolls to the thing out of view that fits best. False when there is none.</summary>
        public bool Reveal(Func<Item, int> fit)
        {
            IntPtr front = Native.GetForegroundWindow(); if (Rows.In(front).Count > 0 || Endless(front)) return Rows.Reveal(front, fit);
            var there = Ask1<IUIAutomationElement>(() =>
            {
                var found = uia.ElementFromHandle(front).FindAllBuildCache(TreeScope.TreeScope_Descendants, unseen, live); IUIAutomationElement best = null; int most = 44;
                for (int i = 0; i < Math.Min(found.Length, 6000); i++) { var e = found.GetElement(i); int f = fit(Make(e, IntPtr.Zero)); if (f > most) { most = f; best = e; } }
                return best;
            }, null);
            return there != null && Ask1(() => { var go = there.GetCurrentPattern(10017) as IUIAutomationScrollItemPattern; if (go == null) return false; go.ScrollIntoView(); return true; }, false);
        }

        /// <summary>The field of the web page in front that is called so, brought into view wherever it is. A long page needs seconds to name everything it holds, and less than a tenth of one for its few fields. Null when there is none.</summary>
        public Item Blank(Func<Item, int> fit)
        {
            IntPtr front = Native.GetForegroundWindow(); if (Dry.Page != null || Endless(front)) return null; return Ask1<Item>(() =>
            {
                var page = uia.ElementFromHandle(front).FindFirst(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreatePropertyCondition(Kind, 50030), uia.CreatePropertyCondition(Offscreen, false))); if (page == null) return null; var found = page.FindAllBuildCache(TreeScope.TreeScope_Descendants, uia.CreatePropertyCondition(Kind, 50004), live); IUIAutomationElement best = null; Item it = null; int most = 44;
                for (int i = 0; i < Math.Min(found.Length, 300); i++) { var e = found.GetElement(i); var x = Make(e, front); int f = x.Disabled || x.Fixed ? 0 : fit(x); if (f > most) { most = f; best = e; it = x; } } if (best == null) return null;
                var r = page.CurrentBoundingRectangle; var sheet = Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom); var go = best.GetCurrentPattern(10017) as IUIAutomationScrollItemPattern; if (go != null && !sheet.Contains(it.Center)) go.ScrollIntoView(); Rectangle was = Rectangle.Empty;
                for (long t = Clock.Ms; Clock.Ms - t < 1500; Nap.For(70)) { var b = best.CurrentBoundingRectangle; it.Box = Rectangle.FromLTRB(b.left, b.top, b.right, b.bottom); if (it.Box == was && it.Box.Width > 0) break; was = it.Box; }       // a page may glide there
                it.Box = Rectangle.Intersect(it.Box, sheet); return it.Box.Width > 4 && it.Box.Height > 4 ? it : null;
            }, null, 4000);
        }

        /// <summary>
        /// On a long page, goes to where the words stand. A browser takes up to nine seconds there to name everything that is out of view, and it has the text of the page at hand at once.
        /// 1: gone there, 0: they are only where one can see them already, -1: they are nowhere on the page, -2: this is no long page.
        /// </summary>
        public int Into(string words)
        {
            IntPtr front = Native.GetForegroundWindow(); if (words.Length < 2 || Dry.Page != null || Endless(front)) return -2; return Ask1(() =>
            {
                var page = uia.ElementFromHandle(front).FindFirst(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreatePropertyCondition(Kind, 50030), uia.CreatePropertyCondition(Offscreen, false))); var text = page == null ? null : page.GetCurrentPattern(10014) as IUIAutomationTextPattern; if (text == null) return -2; var rest = text.DocumentRange; if ((rest.GetText(8000) ?? "").Length < 8000) return -2; int got = -1;
                for (int i = 0; i < 12; i++)
                {
                    var r = rest.FindText(words, 0, 1); if (r == null) break; got = 0; var e = r.GetEnclosingElement(); if (e != null && e.CurrentIsOffscreen != 0) { var go = e.GetCurrentPattern(10017) as IUIAutomationScrollItemPattern; if (go != null) go.ScrollIntoView(); else r.ScrollIntoView(1); return 1; }
                    rest.MoveEndpointByRange(TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start, r, TextPatternRangeEndpoint.TextPatternRangeEndpoint_End);
                } return got;
            }, -2, 4000);
        }

        /// <summary>What a drop-down list is set to. The newer kind does not say so by itself.</summary>
        public string Chosen(string name)
        {
            if (Endless(Native.GetForegroundWindow())) return "";
            return Ask1(() =>
            {
                var box = uia.ElementFromHandle(Native.GetForegroundWindow()).FindFirst(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreatePropertyCondition(Kind, 50003), uia.CreatePropertyCondition(Name, name))); if (box == null) return "";
                var set = box.GetCurrentPattern(10001) as IUIAutomationSelectionPattern; var on = set == null ? null : set.GetCurrentSelection(); if (on != null && on.Length > 0 && (on.GetElement(0).CurrentName ?? "").Length > 0) return on.GetElement(0).CurrentName;
                var text = box.FindFirst(TreeScope.TreeScope_Descendants, uia.CreatePropertyCondition(Kind, 50020)); return text == null ? "" : text.CurrentName ?? "";
            }, "");
        }

        /// <summary>图像 over a few buttons is the name of the group and nothing to press. Says what is in it, null when no group has that name.</summary>
        public List<string> Group(string name, out string did)
        {
            did = null; if (Endless(Native.GetForegroundWindow())) return null; string what = null; var all = Ask1<List<string>>(() =>
            {
                var of = uia.ElementFromHandle(Native.GetForegroundWindow()).FindFirst(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreatePropertyCondition(Kind, 50026), uia.CreatePropertyCondition(Name, name))); if (of == null || of.GetCurrentPattern(10005) != null || of.GetCurrentPattern(10000) != null) return null;       // one that opens is something to click
                var found = of.FindAll(TreeScope.TreeScope_Descendants, uia.CreateOrCondition(uia.CreatePropertyCondition(Kind, 50000), uia.CreateOrCondition(uia.CreatePropertyCondition(Kind, 50013), uia.CreatePropertyCondition(Kind, 50003)))); var names = new List<string>();
                IUIAutomationElement one = null; for (int i = 0; i < found.Length && names.Count < 30; i++) { var b = found.GetElement(i); string n = (b.CurrentName ?? "").Trim(); if (n.Length > 0 && !names.Contains(n)) { names.Add(n); one = b; } }
                if (names.Count == 1)       // 任务栏行为 with nothing but 显示所有设置 in it: the group opens and closes, and that is what was meant
                {
                    var fold = one.GetCurrentPattern(10005) as IUIAutomationExpandCollapsePattern; if (fold == null) return null; if (fold.CurrentExpandCollapseState == ExpandCollapseState.ExpandCollapseState_Collapsed) { fold.Expand(); what = "展开了"; } else what = "已经是展开的"; Hand.At = Clock.Ms;
                }
                return names.Count == 0 ? null : names;
            }, null);
            did = what; return all;
        }

        /// <summary>水平翻转 is kept under a button called 翻转. Opens the one closed button or menu whose name fits, and says which it was. Opening changes nothing.</summary>
        public string Expand(Func<string, bool> fits)
        {
            if (Endless(Native.GetForegroundWindow())) return null;
            return Ask1<string>(() =>
            {
                var found = uia.ElementFromHandle(Native.GetForegroundWindow()).FindAll(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreatePropertyCondition(30028, true), uia.CreateAndCondition(uia.CreatePropertyCondition(30070, 0), uia.CreateAndCondition(uia.CreatePropertyCondition(Enabled, true), uia.CreateNotCondition(uia.CreatePropertyCondition(Kind, 50024))))));       // closed, and no branch of a tree
                IUIAutomationElement one = null; string name = null; for (int i = 0; i < found.Length; i++) { var e = found.GetElement(i); string n = (e.CurrentName ?? "").Trim(); if (n.Length == 0 || !fits(n)) continue; if (one != null && n != name) return null; one = e; name = n; }
                var open = one == null ? null : one.GetCurrentPattern(10005) as IUIAutomationExpandCollapsePattern; if (open == null) return null; open.Expand(); return name;
            }, null);
        }

        /// <summary>Whether what lies there unfolds into more of the same, and is closed just now.</summary>
        public bool Folds(System.Drawing.Point p)
        {
            return Ask1<object>(() => { var e = uia.ElementFromPoint(new tagPOINT { x = p.X, y = p.Y }); for (int up = 0; e != null && up < 3; up++) { if (Equals(e.GetCurrentPropertyValue(30028), true)) return Convert.ToInt32(e.GetCurrentPropertyValue(30070)) == 0; e = uia.RawViewWalker.GetParentElement(e); } return false; }, false) as bool? == true;
        }

        static IntPtr Tree(IntPtr window)
        {
            IntPtr tree = IntPtr.Zero; Native.EnumChildWindows(window, delegate(IntPtr h, IntPtr l) { var s = new System.Text.StringBuilder(128); Native.GetClassName(h, s, 128); if (s.ToString().IndexOf("SysTreeView32", StringComparison.OrdinalIgnoreCase) >= 0 && Native.IsWindowVisible(h)) tree = h; return tree == IntPtr.Zero; }, IntPtr.Zero); return tree;
        }

        /// <summary>Whether a classic tree stands in the window in front, as in Event Viewer.</summary>
        public bool Treed() { return Tree(Native.GetForegroundWindow()) != IntPtr.Zero; }

        /// <summary>Opens a tree branch by branch, down to the last name, and says where that one is on the screen. Throws when a name is not there, and says which ones are.</summary>
        public Rectangle Branch(string[] path, Func<string, string> key)
        {
            var only = uia.CreatePropertyCondition(Kind, 50024); IUIAutomationElement at = null, top = null; IntPtr front = Native.GetForegroundWindow(), tree = Tree(front);
            // Going through a whole window takes long when a list of forty thousand events stands next to the tree. A classic tree is a window of its own.
            if (tree == IntPtr.Zero && Endless(front)) throw new Miss("这个窗口里没有树"); top = uia.ElementFromHandle(tree != IntPtr.Zero ? tree : front);
            for (int k = 0; k < path.Length; k++)
            {
                string want = key(path[k]); IUIAutomationElement hit = null; var names = new List<string>(); bool self = k == 0 && path.Length > 1 && key(Windows.Describe(front).Title).Contains(want);       // 设备管理器 > 网络适配器: the first name is that of the program, and the tree starts with something else
                for (long t = Clock.Ms; hit == null && Clock.Ms - t < (self && names.Count > 0 ? 400 : names.Count == 0 && at != null && k == path.Length - 1 ? 1300 : 2500); Nap.For(70))
                {
                    names.Clear(); int best = 0; var found = at == null ? top.FindAll(TreeScope.TreeScope_Descendants, only) : at.FindAll(TreeScope.TreeScope_Children, only);
                    for (int i = 0; i < Math.Min(found.Length, 3000); i++) { var e = found.GetElement(i); string n = e.CurrentName ?? "", x = key(n); names.Add(n); int fit = x == want ? 3 : x.StartsWith(want, StringComparison.Ordinal) ? 2 : 0; if (fit > best) { best = fit; hit = e; } }
                    if (names.Count == 0 && at != null && Clock.Ms - t > 500) { var bare = at.GetCurrentPattern(10005) as IUIAutomationExpandCollapsePattern; if (bare == null || bare.CurrentExpandCollapseState == ExpandCollapseState.ExpandCollapseState_LeafNode) break; }       // nothing below it, and nothing will come
                }
                if (hit == null && self && names.Count > 0) continue; if (hit == null) throw new Miss(names.Count == 0 ? k == 0 ? "这个窗口里没有树" : "「" + path[k - 1] + "」下面没有别的了" : (k == 0 ? "树里" : "「" + path[k - 1] + "」下面") + "没有「" + path[k] + "」，有的是：" + string.Join("、", names.Distinct().Take(40)));
                at = hit; var into = at.GetCurrentPattern(10017) as IUIAutomationScrollItemPattern; if (into != null) into.ScrollIntoView(); if (k == path.Length - 1) break;
                var fold = at.GetCurrentPattern(10005) as IUIAutomationExpandCollapsePattern; if (fold != null && fold.CurrentExpandCollapseState != ExpandCollapseState.ExpandCollapseState_Expanded && fold.CurrentExpandCollapseState != ExpandCollapseState.ExpandCollapseState_LeafNode) fold.Expand();
            }
            twig = at; var r = at.CurrentBoundingRectangle; return Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom);
        }

        IUIAutomationElement twig;       // the branch that was found last

        /// <summary>What hangs below the branch that was found last, in its order. Empty when it is the end of the tree.</summary>
        public List<string> Twigs()
        {
            var o = new List<string>(); if (twig == null) return o;
            try
            {
                var fold = twig.GetCurrentPattern(10005) as IUIAutomationExpandCollapsePattern; if (fold == null || fold.CurrentExpandCollapseState == ExpandCollapseState.ExpandCollapseState_LeafNode) return o; if (fold.CurrentExpandCollapseState != ExpandCollapseState.ExpandCollapseState_Expanded) fold.Expand(); int had = -1;
                for (long t = Clock.Ms; Clock.Ms - t < 1500; Nap.For(80)) { var found = twig.FindAll(TreeScope.TreeScope_Children, uia.CreatePropertyCondition(Kind, 50024)); if (found.Length > 0 && found.Length == had) { for (int i = 0; i < Math.Min(found.Length, 2000); i++) { string n = (found.GetElement(i).CurrentName ?? "").Trim(); if (n.Length > 0) o.Add(n); } return o; } had = found.Length; }
            }
            catch (System.Runtime.InteropServices.COMException) { o.Clear(); } return o;
        }

        /// <summary>Puts a value straight into the field with the cursor. For older programs that let nothing be marked with the keys.</summary>
        public bool Put(string text)
        {
            try { var e = uia.GetFocusedElement(); if (e == null || e.CurrentIsPassword != 0) return false; var v = e.GetCurrentPattern(10002) as IUIAutomationValuePattern; if (v == null || v.CurrentIsReadOnly != 0) return false; v.SetValue(text); return true; }
            catch (System.Runtime.InteropServices.COMException) { return false; } catch (UnauthorizedAccessException) { return false; } catch (InvalidOperationException) { return false; }
        }

        public Item Focused() { return Meter.In('t', () => Focused7()); }
        Item Focused7()
        {
            if (Dry.Page != null) return Dry.Focus();
            var got = Ask1<Item>(() => { var e = uia.GetFocusedElementBuildCache(cache); return e == null ? null : Make(e, IntPtr.Zero); }, null, 2500); IntPtr front = Native.GetForegroundWindow();
            return got == null && Deaf(front) ? Older.Items(front).FirstOrDefault(i => i.Focused) : got;
        }

        static bool Alike(string got, string want) { return got != null && string.Equals(got.Trim(), want.Trim(), StringComparison.OrdinalIgnoreCase); }

        /// <summary>Selects a piece of text in the front window, exactly and without the mouse. ⏎ at the end takes the line break along. null when no text there can be selected.</summary>
        public string Mark(string from, string to)
        {
            string last = to.Length > 0 ? to : from; int breaks = last.Length - last.TrimEnd('⏎').Length; from = from.TrimEnd('⏎'); to = to.TrimEnd('⏎'); if (from.Length == 0) return null; var places = new List<IUIAutomationElement>();
            var here1 = Ask1<IUIAutomationElement>(() => uia.GetFocusedElement(), null, 2500); if (here1 != null) places.Add(here1);
            if (!Endless(Native.GetForegroundWindow())) try
            {
                var found = Ask1<IUIAutomationElementArray>(() => uia.ElementFromHandle(Native.GetForegroundWindow()).FindAll(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreatePropertyCondition(30040, true), uia.CreatePropertyCondition(Offscreen, false))), null);
                for (int i = 0; found != null && i < Math.Min(found.Length, 40); i++) places.Add(found.GetElement(i));
            }
            catch (System.Runtime.InteropServices.COMException) { }
            foreach (var p in places)
            {
                try
                {
                    var text = p.GetCurrentPattern(10014) as IUIAutomationTextPattern; if (text == null) continue; var all = text.DocumentRange; var r = all.FindText(from, 0, 1); if (r == null) continue;
                    // Browsers sometimes find the right words and mark a few letters off. Slide back until it really is the text that was asked for.
                    for (int k = 0; k < 60 && !Alike(r.GetText(from.Length + 60), from); k++) if (r.MoveEndpointByUnit(TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start, TextUnit.TextUnit_Character, -1) == 0) break;
                    if (!Alike(r.GetText(from.Length + 60), from)) continue;
                    if (to.Length > 0)
                    {
                        var rest = all.Clone(); rest.MoveEndpointByRange(TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start, r, TextPatternRangeEndpoint.TextPatternRangeEndpoint_End); var e = rest.FindText(to, 0, 1); if (e == null) continue;
                        r.MoveEndpointByRange(TextPatternRangeEndpoint.TextPatternRangeEndpoint_End, e, TextPatternRangeEndpoint.TextPatternRangeEndpoint_End);
                    }
                    if (breaks > 0) r.MoveEndpointByUnit(TextPatternRangeEndpoint.TextPatternRangeEndpoint_End, TextUnit.TextUnit_Character, breaks);
                    try { p.SetFocus(); } catch (System.Runtime.InteropServices.COMException) { }
                    string got = r.GetText(400); r.ScrollIntoView(1); r.Select();
                    for (int k = 0; k < 12; k++) { var now = text.GetSelection(); if (now != null && now.Length > 0 && now.GetElement(0).GetText(400) == got) return got; Nap.For(20); }
                    if (p.CurrentControlType == 50030 && p.CurrentClassName.Contains("Edit")) return got;
                }
                catch (Exception e) { if (!Theirs(e)) throw; }       // the pages of Settings do not know how to look for words in a text
            }
            return null;
        }

        public long WokenAt = -9999;

        /// <summary>A browser puts off telling what is on a page while something there is still loading. When the focus moves it catches up, without anything on the page being touched. A field that has the cursor gets it back.</summary>
        public bool Wake(IntPtr h) { return Meter.In('t', () => Wake7(h)); }
        bool Wake7(IntPtr h)
        {
            try
            {
                var page = uia.ElementFromHandle(h).FindFirst(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreatePropertyCondition(Kind, 50030), uia.CreatePropertyCondition(Offscreen, false))); if (page == null) return false; IUIAutomationElement on = null;
                try { on = uia.GetFocusedElement(); if (on != null && (on.CurrentControlType != 50004 && on.CurrentControlType != 50003 || page.FindFirst(TreeScope.TreeScope_Descendants, uia.CreatePropertyCondition(30008, true)) == null)) on = null; } catch (System.Runtime.InteropServices.COMException) { on = null; }
                page.SetFocus(); if (on != null) try { on.SetFocus(); } catch (System.Runtime.InteropServices.COMException) { } WokenAt = Clock.Ms; return true;
            }
            catch (System.Runtime.InteropServices.COMException) { return false; }
        }

        /// <summary>How many letters the page in a browser holds so far, up to a thousand. -1 when there is no page yet.</summary>
        public int Page(IntPtr h) { double view; return Page(h, out view); }
        public int Page(IntPtr h, out double view) { long t = Clock.Ms; int n = Page7(h, out view); Meter.Add('t', t, Clock.Ms); return n; }

        /// <summary>view: how much of the page the window shows, 1 for all of it. A page of many screens with hardly a word on it has not been handed over yet.</summary>
        int Page7(IntPtr h, out double view)
        {
            view = 1; try { var page = uia.ElementFromHandle(h).FindFirst(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreatePropertyCondition(Kind, 50030), uia.CreatePropertyCondition(Offscreen, false))); if (page == null) return -1; var roll = page.GetCurrentPattern(10004) as IUIAutomationScrollPattern; if (roll != null && roll.CurrentVerticallyScrollable != 0 && roll.CurrentVerticalViewSize > 0) view = roll.CurrentVerticalViewSize / 100; var t = page.GetCurrentPattern(10014) as IUIAutomationTextPattern; return t == null ? 0 : t.DocumentRange.GetText(1000).Trim().Length; }
            catch (System.Runtime.InteropServices.COMException) { return -1; }
        }

        /// <summary>All the text of the document in front, including what is scrolled out of view. null when the program does not offer it.</summary>
        public string Whole(int most) { return Meter.In('t', () => Whole7(most)); }
        string Whole7(int most)
        {
            if (Dry.Page != null) return Dry.Page.Text;
            if (Endless(Native.GetForegroundWindow())) return null;
            return Ask1<string>(() =>
            {
                string best = null;
                var found = uia.ElementFromHandle(Native.GetForegroundWindow()).FindAll(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreatePropertyCondition(30040, true), uia.CreateOrConditionFromArray(new[] { uia.CreatePropertyCondition(Kind, 50030), uia.CreatePropertyCondition(Kind, 50004), uia.CreatePropertyCondition(30012, "TermControl") })));
                for (int i = 0; i < Math.Min(found.Length, 12); i++)
                    try { var t = found.GetElement(i).GetCurrentPattern(10014) as IUIAutomationTextPattern; if (t == null) continue; string s = t.DocumentRange.GetText(most); if (s != null && (best == null || s.Length > best.Length)) best = s; } catch (System.Runtime.InteropServices.COMException) { }
                return best;
            }, null, 20000);
        }

        static readonly System.Text.RegularExpressions.Regex clamped = new System.Text.RegularExpressions.Regex(@"(?m)^[^\n]{8,}(?:\.\.\.|…)[^\n\r]{4,}(?=\r?$)");       // a title of two lines on a page: the browser gives what is shown, dots and all, and then the rest of it once more
        static readonly System.Text.RegularExpressions.Regex shortened = new System.Text.RegularExpressions.Regex(@"(?m)^(?<w>[^\n]{6,}?)[ \t]*(?:\.\.\.|…)(?=[ \t]*\r?$)");

        /// <summary>Names that a page shows cut short, "The Road to Little ...", written out wherever a link or a picture on the page has the whole of it. n: how many were.</summary>
        public string Full(string text, out int n)
        {
            n = 0; bool twice = clamped.IsMatch(text); if (!twice && !shortened.IsMatch(text)) return text; var names = new HashSet<string>(StringComparer.Ordinal); const int help = 30013;
            try
            {
                var ask = uia.CreateCacheRequest(); foreach (var p in new[] { Name, help }) ask.AddProperty(p); ask.AutomationElementMode = AutomationElementMode.AutomationElementMode_None;
                var found = uia.ElementFromHandle(Native.GetForegroundWindow()).FindAllBuildCache(TreeScope.TreeScope_Descendants, uia.CreateOrCondition(uia.CreatePropertyCondition(Kind, 50005), uia.CreatePropertyCondition(Kind, 50006)), ask);
                for (int i = 0; i < Math.Min(found.Length, 4000); i++) { var e = found.GetElement(i); foreach (var s in new[] { Text(e, Name), Text(e, help) }) if (s.Length > 6 && !s.EndsWith("...", StringComparison.Ordinal) && !s.EndsWith("…", StringComparison.Ordinal)) names.Add(System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ").Trim()); }
            }
            catch (System.Runtime.InteropServices.COMException) { return text; }
            int done = 0; string whole = shortened.Replace(text, m => { int after = m.Index + m.Length; while (after < text.Length && text[after] == ' ') after++; if (after < text.Length && text[after] != '\n' && text[after] != '\r' && text[after] != '\uFFFC') return m.Value; /* dots in the middle of a line shorten nothing */ string w = m.Groups["w"].Value.Trim(); var hits = names.Where(x => x.Length > w.Length && x.StartsWith(w, StringComparison.Ordinal)).Take(2).ToList(); if (hits.Count != 1) return m.Value; done++; return hits[0]; });
            if (twice) whole = clamped.Replace(whole, m => { string w = m.Value.Trim(); var hits = names.Where(x => x.Length > 8 && x.Length < w.Length && !w.Equals(x, StringComparison.Ordinal) && w.StartsWith(x.Substring(0, 6), StringComparison.Ordinal) && w.EndsWith(x.Substring(x.Length - 4), StringComparison.Ordinal)).Take(2).ToList(); return hits.Count == 1 ? hits[0] : m.Value; });
            n = done; return whole;
        }

        /// <summary>Every table in the front window, row by row, including the rows that are scrolled out of view.</summary>
        public List<List<string[]>> Grids() { return Meter.In('t', () => Grids7()); }
        List<List<string[]>> Grids7()
        {
            if (Dry.Page != null) return new List<List<string[]>>();
            var o = Rows.In(Native.GetForegroundWindow()).Select(Rows.Table).Where(t => t.Count > 1).ToList(); if (o.Count > 0 || Endless(Native.GetForegroundWindow())) return o; var ask = uia.CreateCacheRequest(); foreach (var p in new[] { Name, Value, GridRow, GridColumn }) ask.AddProperty(p); ask.AutomationElementMode = AutomationElementMode.AutomationElementMode_None;
            try
            {
                var found = Ask1<IUIAutomationElementArray>(() => uia.ElementFromHandle(Native.GetForegroundWindow()).FindAllBuildCache(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreatePropertyCondition(30029, true), uia.CreateOrCondition(uia.CreatePropertyCondition(Kind, 50029), uia.CreatePropertyCondition(Kind, 50035))), ask), null, 20000); if (found == null) return o; int row = -1, col = -1; List<string[]> now = null; var line = new List<string>();
                for (int i = 0; i < Math.Min(found.Length, 20000); i++)
                {
                    var e = found.GetElement(i); object r = e.GetCachedPropertyValue(GridRow), c = e.GetCachedPropertyValue(GridColumn); if (!(r is int) || !(c is int)) continue; int y = (int)r, x = (int)c;
                    if (now == null || y != row || x <= col) { if (now != null && line.Count > 0) now.Add(line.ToArray()); line = new List<string>(); if (now == null || y < row || y == row && x <= col) { now = new Grid(); o.Add(now); } }
                    while (line.Count < x && x < 200) line.Add(""); string v = Text(e, Value), n = Text(e, Name); line.Add(n.Length > 0 ? n : v); row = y; col = x;
                }
                if (now != null && line.Count > 0) now.Add(line.ToArray()); if (found.Length > 20000 && now is Grid) ((Grid)now).There = -1;
            }
            catch (System.Runtime.InteropServices.COMException) { }
            return o.Where(t => t.Count > 1).ToList();
        }

        static readonly System.Text.RegularExpressions.Regex onward = new System.Text.RegularExpressions.Regex(@"^\W{0,3}(?:下一?页|后一?页|next(?:\s+page)?)\W{0,3}$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        static readonly System.Text.RegularExpressions.Regex backward = new System.Text.RegularExpressions.Regex(@"^\W{0,3}(?:上一?页|前一?页|prev(?:ious)?(?:\s+page)?)\W{0,3}$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>Goes to the next page of a list when there is one, without the mouse.</summary>
        public bool Next() { return !Endless(Native.GetForegroundWindow()) && Turned(new[] { "下一页", "后一页", "下页", "下一页 >", "下一页›", "next", "NEXT", "Next", "Next page", "Next »", "Next ›", "›", "»" }, onward); }
        /// <summary>Whether there is a next page, without going there.</summary>
        public bool Goes()
        {
            IntPtr front = Native.GetForegroundWindow(); if (Endless(front)) return false; return Ask1(() => { var f = uia.ElementFromHandle(front).FindFirst(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreateAndCondition(uia.CreatePropertyCondition(Enabled, true), uia.CreatePropertyCondition(Kind, 50005)), uia.CreateOrConditionFromArray(new[] { "下一页", "后一页", "下页", "下一页 >", "next", "NEXT", "Next", "Next page", "Next →", "Next »", "Next ›", "›", "»" }.Select(n => uia.CreatePropertyCondition(Name, n)).ToArray()))); return f != null; }, false);
        }

        /// <summary>And back to the one before.</summary>
        public bool Back() { return Turned(new[] { "上一页", "前一页", "上页", "< 上一页", "‹上一页", "previous", "Previous", "Prev", "Previous page", "« Previous", "‹ Previous", "‹", "«" }, backward); }

        bool Turned(string[] names, System.Text.RegularExpressions.Regex like)
        {
            try
            {
                var found = uia.ElementFromHandle(Native.GetForegroundWindow()).FindAll(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreateAndCondition(uia.CreatePropertyCondition(Enabled, true), uia.CreateOrCondition(uia.CreatePropertyCondition(Kind, 50005), uia.CreatePropertyCondition(Kind, 50000))), uia.CreateOrConditionFromArray(names.Select(n => uia.CreatePropertyCondition(Name, n)).ToArray())));
                for (int i = 0; i < found.Length; i++) { var go = found.GetElement(i).GetCurrentPattern(10000) as IUIAutomationInvokePattern; if (go != null) { go.Invoke(); return true; } }
                var near = uia.ElementFromHandle(Native.GetForegroundWindow()).FindAllBuildCache(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreatePropertyCondition(Enabled, true), uia.CreateOrCondition(uia.CreatePropertyCondition(Kind, 50005), uia.CreatePropertyCondition(Kind, 50000))), live);       // "Next " and "下一页 →" on other pages
                for (int i = 0; near != null && i < Math.Min(near.Length, 4000); i++) { var e = near.GetElement(i); if (!like.IsMatch(Text(e, Name).Trim())) continue; var go = e.GetCurrentPattern(10000) as IUIAutomationInvokePattern; if (go != null) { go.Invoke(); return true; } }
            }
            catch (System.Runtime.InteropServices.COMException) { }
            return false;
        }

        static readonly Regex gauge = new Regex(@"^[\s\u200B-\u200F\u202A-\u202E]*\d{1,3}\s*%\s*$");      // the bar that shows how full a disk is: the words beside it say more
        /// <summary>The main heading of the page in front, as the page itself marks it. Null when it marks none, or more than one.</summary>
        public List<string> Headings;       // when a page has several of the first rank, and none of them is in its title
        public string Headline()
        {
            Headings = null;
            try
            {
                var page = uia.ElementFromHandle(Native.GetForegroundWindow()).FindFirst(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreatePropertyCondition(Kind, 50030), uia.CreatePropertyCondition(Offscreen, false))); if (page == null) return null;
                for (int level = 80051; level <= 80052; level++)
                {
                    var found = page.FindAll(TreeScope.TreeScope_Descendants, uia.CreatePropertyCondition(30173, level)); var names = new List<string>();
                    for (int i = 0; i < found.Length && i < 20; i++) { string n = System.Text.RegularExpressions.Regex.Replace(found.GetElement(i).CurrentName ?? "", @"\s+", " ").Trim(); if (n.Length > 0 && !names.Contains(n)) names.Add(n); }
                    if (names.Count > 1)       // the name of the site often is one as well. The one that the title of the page begins with is meant
                    {
                        Func<string, string> bare = x => System.Text.RegularExpressions.Regex.Replace(x, @"[\s\p{P}\p{S}]+", "").ToLowerInvariant(); string of = bare(page.CurrentName ?? ""); var fits = names.Where(n => bare(n).Length > 1 && of.StartsWith(bare(n), StringComparison.Ordinal)).ToList(); if (fits.Count == 0) fits = names.Where(n => bare(n).Length > 3 && of.Contains(bare(n))).ToList();
                        Headings = names; return fits.Count == 0 ? null : fits.OrderByDescending(n => n.Length).First();
                    }
                    if (names.Count == 1) return names[0];
                }
            }
            catch (System.Runtime.InteropServices.COMException) { } return null;
        }

        static readonly Regex parted8 = new Regex(@"\s[-–—|·_]\s|[_|]");
        /// <summary>For a page that marks no heading at all: the line on it that its title begins with, or, when the title is no more than a name, the title itself. Null when the title has the name of the site in it and no line of the page tells where that begins.</summary>
        public string Titled8(out bool shown)
        {
            shown = false; try
            {
                var page = uia.ElementFromHandle(Native.GetForegroundWindow()).FindFirst(TreeScope.TreeScope_Descendants, uia.CreateAndCondition(uia.CreatePropertyCondition(Kind, 50030), uia.CreatePropertyCondition(Offscreen, false))); if (page == null) return null; string title = System.Text.RegularExpressions.Regex.Replace(page.CurrentName ?? "", @"\s+", " ").Trim(); if (title.Length < 2 || title.Length > 200) return null;
                Func<string, string> bare = x => System.Text.RegularExpressions.Regex.Replace(x, @"[\s\p{P}\p{S}]+", "").ToLowerInvariant(); string of = bare(title); var line = Read(900).Items.Where(i => i.Words && i.Name.Length > 3 && bare(i.Name).Length > 3 && of.StartsWith(bare(i.Name), StringComparison.Ordinal)).OrderByDescending(i => i.Name.Length).FirstOrDefault(); if (line != null) { shown = true; return line.Name; }
                return parted8.IsMatch(title) || title.Length > 60 ? null : title;
            }
            catch (System.Runtime.InteropServices.COMException) { return null; }
        }

        static string Text(IUIAutomationElement e, int property) { return e.GetCachedPropertyValue(property) as string ?? ""; }
        static bool Yes(IUIAutomationElement e, int property) { object v = e.GetCachedPropertyValue(property); return v is bool && (bool)v; }

        static Item Make(IUIAutomationElement e, IntPtr window)
        {
            var r = e.CachedBoundingRectangle; int kind = e.CachedControlType; string label;
            var i = new Item { Window = window, Kind = kinds.TryGetValue(kind, out label) ? label : "控件", Name = Text(e, Name).Trim(), Value = Text(e, Value), Box = Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom) };
            i.Focused = Yes(e, Focus); i.Disabled = !Yes(e, Enabled); i.Password = Yes(e, Secret) || kind == 50004 && secrets.IsMatch(i.Name); object t = e.GetCachedPropertyValue(Toggle);
            if (t is int && (int)t < 2) i.Turned = (int)t; i.On = Yes(e, Selected) || t is int && (int)t == 1; i.Words = kind == 50020 || kind == 50006; i.Fixed = Yes(e, ReadOnly); if (i.Password || kind == 50005) i.Value = "";
            return i;
        }

        /// <summary>For finding out why something is missing: the larger things a window offers, whatever their kind.</summary>
        public string Count(IntPtr h)
        {
            var o = new StringBuilder(); var f = uia.ElementFromHandle(h).FindAllBuildCache(TreeScope.TreeScope_Descendants, uia.CreateTrueCondition(), cache); o.Append(f.Length).Append(" things");
            for (int i = 0; i < f.Length; i++) { var e = f.GetElement(i); var r = e.CachedBoundingRectangle; if ((r.right - r.left) * (long)(r.bottom - r.top) < 60000) continue; o.Append("\n     ").Append(e.CachedControlType).Append(" [").Append(e.CachedName).Append("] off=").Append(e.GetCachedPropertyValue(Offscreen)).Append(" at ").Append(r.left).Append(',').Append(r.top).Append('-').Append(r.right).Append(',').Append(r.bottom); }
            return o.ToString();
        }

        sealed class Whole8 { public List<IUIAutomationElement> Seen = new List<IUIAutomationElement>(), Areas = new List<IUIAutomationElement>(), Hidden = new List<IUIAutomationElement>(); }
        static readonly HashSet<string> vast = new HashSet<string>(StringComparer.OrdinalIgnoreCase);       // programs whose windows hold so much that it takes long to hand over all of it. They are asked for what can be seen only

        /// <summary>
        /// All that is in a window, with one question. Four questions, for what can be seen, for the wide places, for what is out of view and for what is cut off, make the program go through everything four times.
        /// Null when this window is better asked the other way.
        /// </summary>
        Whole8 Entire8(Win w)
        {
            if (browsers8.Contains(w.App)) return null; lock (vast) if (vast.Contains(w.App)) return null; long t = Clock.Ms; try
            {
                var top = uia.ElementFromHandleBuildCache(w.Handle, entire); if (top == null) return null; var o = new Whole8(); int n = 0; var way = new Stack<IUIAutomationElement>(); way.Push(top);
                while (way.Count > 0)
                {
                    var e = way.Pop(); if (n++ > 0) { int kind = e.CachedControlType; bool away1 = e.CachedIsOffscreen != 0; if (kinds.ContainsKey(kind)) (away1 ? o.Hidden : o.Seen).Add(e); if (!away1 && (kind == 50026 || kind == 50033 || kind == 50025 || kind == 50006)) o.Areas.Add(e); }
                    var kids = e.GetCachedChildren(); if (kids != null) for (int i = kids.Length - 1; i >= 0; i--) way.Push(kids.GetElement(i));
                }
                int ms = (int)(Clock.Ms - t); if (times) Console.WriteLine("    all in one " + ms + " ms, " + n + " things, " + o.Seen.Count + " to be seen"); if (ms > 900 || n > 4000) lock (vast) vast.Add(w.App); return o;
            }
            catch (System.Runtime.InteropServices.COMException) { if (Clock.Ms - t > 900) lock (vast) vast.Add(w.App); return null; }
        }
        static readonly HashSet<string> browsers8 = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "msedge", "chrome", "brave", "firefox" };
        Whole8 whole8; IntPtr whole8In;       // of the window in front, for as long as this reading lasts

        List<Item> Window(Win w, Action<List<Item>> first)
        {
            var list = new List<Item>(); IUIAutomationElement root;
            try { root = uia.ElementFromHandle(w.Handle); } catch (System.Runtime.InteropServices.COMException) { return list; }
            if (root == null) return list; long t1 = Clock.Ms; var rows = Rows.In(w.Handle).Where(h => Managed(w) || Rows.Count(h) >= 8).ToList(); if (times && Clock.Ms - t1 > 60) Console.WriteLine("    lists " + (Clock.Ms - t1) + " ms"); if (rows.Count > 0 || Managed(w)) { Classic(root, w, rows, list, first); return list; }
            var one = Entire8(w); if (one != null) { Take(one.Seen, w, list); if (one.Seen.Count > 8) { whole8 = one; whole8In = w.Handle; if (!plain.Contains(w.App)) Areas(one.Areas, w, list); return list; } list.Clear(); }
            var found = root.FindAllBuildCache(TreeScope.TreeScope_Descendants, wanted, cache); if (found == null) return list;
            Take(found, w, list);
            // After a menu has closed, some windows (Explorer among them) no longer lead to their own content from the top. Each child window still does.
            if (found.Length <= 8)
            {
                var parts = new List<IntPtr>(); Native.EnumChildWindows(w.Handle, delegate(IntPtr h, IntPtr l) { Native.RECT r; if (Native.GetAncestor(h, 1) == w.Handle && Native.IsWindowVisible(h) && Native.GetWindowRect(h, out r) && r.R - r.L > 30 && r.B - r.T > 14) parts.Add(h); return true; }, IntPtr.Zero);
                foreach (var h in parts)
                    try { var more = uia.ElementFromHandle(h).FindAllBuildCache(TreeScope.TreeScope_Descendants, wanted, cache); if (more != null && more.Length > 0) Take(more, w, list); } catch (System.Runtime.InteropServices.COMException) { }
            }
            if (!plain.Contains(w.App)) Areas(root, w, list);
            return list;
        }

        /// <summary>A window with a long classic list in it: everything around the list part by part, and the list by its rows.</summary>
        void Classic(IUIAutomationElement root, Win w, List<IntPtr> rows, List<Item> list, Action<List<Item>> first)
        {
            long t0 = Clock.Ms; foreach (var h in rows) list.AddRange(Rows.Shown(h, w.Handle)); first(list); if (times) Console.WriteLine("    rows " + (Clock.Ms - t0) + " ms, " + rows.Count + " lists"); t0 = Clock.Ms;       // the rows matter most and come at once; some of the rest can be slow
            try
            {
                var bare = root.FindAll(TreeScope.TreeScope_Children, uia.CreatePropertyCondition(30020, 0)); for (int i = 0; i < bare.Length; i++) { var f = bare.GetElement(i).FindAllBuildCache(TreeScope.TreeScope_Subtree, wanted, cache); if (f != null) Take(f, w, list); }       // the menu bar and the buttons of the frame
            }
            catch (System.Runtime.InteropServices.COMException) { }
            if (times) Console.WriteLine("    frame " + (Clock.Ms - t0) + " ms"); var parents = new HashSet<IntPtr>(); var parts = new List<IntPtr>(); Native.EnumChildWindows(w.Handle, delegate(IntPtr h, IntPtr l) { if (Native.IsWindowVisible(h)) { parents.Add(Native.GetAncestor(h, 1)); parts.Add(h); } return true; }, IntPtr.Zero);
            if (Managed(w)) rows = rows.Union(Rows.In(w.Handle, true)).ToList();
            foreach (var h in parts.Where(h => !parents.Contains(h) && !rows.Contains(h) && !rows.Contains(Native.GetAncestor(h, 1))).Take(80).OrderBy(h => slow.Contains(h)).ToList())
            {
                long t = Clock.Ms; int had = list.Count; try { var f = uia.ElementFromHandle(h).FindAllBuildCache(TreeScope.TreeScope_Subtree, wanted, cache); if (f != null) Take(f, w, list); } catch (System.Runtime.InteropServices.COMException) { }
                if (times && Clock.Ms - t > 60) Console.WriteLine("    part " + Windows.Describe(h).Class + " " + (Clock.Ms - t) + " ms"); if (Clock.Ms - t > 150) slow.Add(h); if (list.Count > had) first(list.Skip(had).ToList());
            }
        }

        readonly HashSet<IntPtr> slow = new HashSet<IntPtr>();       // parts of a window that took their time before are asked last

        static readonly HashSet<string> plain = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "msedge", "chrome", "brave", "firefox", "explorer", "notepad" };

        /// <summary>Large places a program draws itself, such as a canvas or a map: nothing in them to list, but the model has to know where they are.</summary>
        void Areas(IUIAutomationElement root, Win w, List<Item> list) { var found = root.FindAllBuildCache(TreeScope.TreeScope_Descendants, areas, cache); if (found != null) Areas(Each(found, 600), w, list); }
        void Areas(List<IUIAutomationElement> found, Win w, List<Item> list)
        {
            var keep = new List<Item>(); long whole = (long)w.Box.Width * w.Box.Height; bool paint = string.Equals(w.App, "mspaint", StringComparison.OrdinalIgnoreCase) && w.Class == "MSPaintApp" && !w.Popup;       // there a bar for fonts lies over the upper edge of the picture as soon as the text tool is chosen
            for (int k = 0; k < Math.Min(found.Count, 600); k++)
            {
                var i = Make(found[k], w.Handle); i.Box = Rectangle.Intersect(i.Box, Rectangle.Intersect(w.Box, new Rectangle(0, 0, screenW, screenH))); if ((long)i.Box.Width * i.Box.Height < whole / 7 || list.Count(o => i.Box.Contains(o.Center) && !(paint && i.Box.Height > w.Box.Height / 3 && o.Box.Bottom < i.Box.Y + Math.Max(96, i.Box.Height / 8))) > 2) continue;
                i.Kind = "区域"; i.Words = false; i.Value = ""; keep.RemoveAll(o => o.Box.Contains(i.Box)); if (!keep.Any(o => o.Box == i.Box || i.Box.Contains(o.Box))) keep.Add(i);
            }
            if (w.App == "mspaint") foreach (var i in keep) i.Box = Paper(i.Box, list); list.InsertRange(0, keep.Take(3));
        }

        static readonly System.Text.RegularExpressions.Regex measure = new System.Text.RegularExpressions.Regex(@"^(\d+)\s*[×x]\s*(\d+)\s*(像素|px|pixels)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase), percent = new System.Text.RegularExpressions.Regex(@"^\s*(\d+)\s*(%|百分比|percent)");

        /// <summary>Paint shows a small picture in the middle of a wide grey place, and only the picture can be drawn on. How large it is stands at the lower edge, and so does the enlargement. A shape drawn from edge to edge of the grey place left the picture empty.</summary>
        static Rectangle Paper(Rectangle place, List<Item> list)
        {
            var size = list.Select(i => new { i.Box.X, M = measure.Match(i.Name.Trim()) }).Where(x => x.M.Success).OrderByDescending(x => x.X).FirstOrDefault(); if (size == null) return place;        // the one further left is the size of what is selected
            var zoom = list.Where(i => i.Name == "缩放" || i.Name == "Zoom").Select(i => percent.Match(i.Value)).FirstOrDefault(m => m.Success); double z = zoom == null ? 1 : int.Parse(zoom.Groups[1].Value) / 100.0;
            int wide = (int)(int.Parse(size.M.Groups[1].Value) * z), high = (int)(int.Parse(size.M.Groups[2].Value) * z); if (wide < 8 || high < 8) return place;
            return new Rectangle(place.X + Math.Max(0, place.Width - wide) / 2, place.Y + Math.Max(0, place.Height - high) / 2, Math.Min(wide, place.Width), Math.Min(high, place.Height));
        }

        static List<IUIAutomationElement> Each(IUIAutomationElementArray found, int most) { return Enumerable.Range(0, Math.Min(found.Length, most)).Select(k => found.GetElement(k)).ToList(); }
        void Take(IUIAutomationElementArray found, Win w, List<Item> list) { Take(Each(found, 1500), w, list); }
        void Take(List<IUIAutomationElement> found, Win w, List<Item> list)
        {
            var view = Rectangle.Intersect(w.Box, new Rectangle(0, 0, screenW, screenH)); int n = Math.Min(found.Count, 1500);
            for (int k = 0; k < n && list.Count < 260; k++)
            {
                var i = Make(found[k], w.Handle); var c = i.Center;
                if (i.Box.Width < 3 || i.Box.Height < 3 || !view.Contains(c)) continue;
                bool field = i.Kind == "输入框" || i.Kind == "文档" || i.Kind == "下拉框" || i.Kind == "复选框" || i.Kind == "数字框";
                if (i.Name.Length == 0 && !field || i.Kind == "按钮" && noise.Contains(i.Name)) continue;
                var hit = Native.GetAncestor(Native.WindowFromPoint(new Native.POINT { X = c.X, Y = c.Y }), 2);
                if (hit != w.Handle && !i.Focused) { uint pid; Native.GetWindowThreadProcessId(hit, out pid); if (pid != w.Pid) continue; }       // another window covers it
                // The cells of a row belong to the row. A field to write in is no cell, even when a page keeps it inside a list.
                if (i.Kind == "输入框" && !i.Focused && (i.Fixed || w.App == "explorer" || w.Class == "#32770"))
                {
                    var row = list.LastOrDefault(o => (o.Kind == "列表项" || o.Kind == "数据项") && o.Box.Contains(c) && o.Box.Width > i.Box.Width);
                    if (row != null) { if (i.Value == row.Name || i.Value.Length == 0 && i.Name == row.Name) row.Spot = new Point(i.Box.X + Math.Min(i.Box.Width / 2, 60), c.Y); else if (i.Value.Length > 0 && row.Value.Length < 120) row.Value = row.Value == row.Name || row.Value.Length == 0 || gauge.IsMatch(row.Value) ? i.Value : gauge.IsMatch(i.Value) ? row.Value : row.Value + " | " + i.Value; continue; }
                }
                // A label inside something already listed says the same thing twice.
                if (!i.Focused && (i.Words || i.Kind == "输入框"))
                {
                    bool twice = false;
                    for (int j = list.Count - 1; j >= 0 && j >= list.Count - 60 && !twice; j--)
                    {
                        var o = list[j]; if (o.Kind == "文档" || !o.Box.Contains(c)) continue;
                        twice = o.Name == i.Name && i.Words || (o.Kind == "列表项" || o.Kind == "数据项" || o.Kind == "菜单项" || o.Kind == "按钮" || o.Kind == "标签页" || o.Kind == "树节点" || o.Kind == "链接") && o.Name.Contains(i.Name);
                    }
                    if (twice) continue;
                }
                if (i.Kind == "列表项" && i.On && i.Name.Length > 0) { var shut = list.LastOrDefault(o => o.Kind == "下拉框" && o.Window == i.Window && o.Box.Contains(i.Box) && o.Box.Height < 3 * i.Box.Height); if (shut != null) { if (shut.Value.Trim().Length == 0) shut.Value = i.Name; continue; } }       // what a closed list shows is no entry that could be clicked
                if (list.Any(o => o.Kind == i.Kind && o.Name == i.Name && o.Box == i.Box)) continue;
                list.Add(i);
            }
        }
    }
}
