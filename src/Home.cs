using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Yanzi
{
    /// <summary>The resident form. A second start only calls the one that is there.</summary>
    static class Home
    {
        public static int Run(string picture)
        {
            bool first; using (var one = new Mutex(true, @"Local\yanzi", out first)) using (var call = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\yanzi.call"))
            {
                if (!first) { call.Set(); return 0; }
                var t = new Thread(delegate() { Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); using (var n = new Nest(call, picture)) Application.Run(n.Bird); }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); return 0;
            }
        }
    }

    /// <summary>
    /// One bird and one card, and nothing else to learn. The bird waits at home; pressed, it asks what to do. While it works it flies, and the words beside it say what it does.
    /// When only the person can go on, it comes to them: it lands at the very place, says one sentence, and as soon as that is done it goes on by itself.
    /// The answer stays on the card until it is put away. What it changed can be taken back, and whatever is said there is about what was just done.
    /// </summary>
    sealed partial class Nest : IDisposable
    {
        enum Card { None, Wish, Work, Question, Answer, Meet, Bell }
        public readonly Perch Bird = new Perch(); readonly Slip card = new Slip(); readonly Line line = new Line(); readonly Flight wing = new Flight(); readonly System.Windows.Forms.Timer fade = new System.Windows.Forms.Timer { Interval = 400 };
        readonly Apps apps = new Apps(); readonly Routes ways = new Routes(Path.Combine(Access.Folder, "routes.jsonl")); readonly List<string> steps = new List<string>(), given = new List<string>(); readonly ContextMenuStrip menu = new ContextMenuStrip();
        Brain brain = Access.Brain(); Eye eye; Pilot now, last; Ending ended; string wish = "", meant, lastWish, next, draft = "", hint = "", carry = ""; long lastAt, shownAt; Card show; IntPtr was, front; TaskCompletionSource<string> answer; CancellationTokenSource hearing; bool want, closing, small, away, waved, spoken;

        public Nest(EventWaitHandle call, string picture)
        {
            line.Owner = card; Bird.Moved = r => Cover(); Bird.Free = () => now == null; Bird.Pressed += delegate { if (now != null) Look(true); else Wish(); }; Action<string[]> take = f => { foreach (var x in f) if (!given.Contains(x, StringComparer.OrdinalIgnoreCase)) given.Add(x); Wish(); }; Bird.Handed += take; card.Handed += take; card.Free = () => now == null && (show == Card.Wish || show == Card.Answer);
            Bird.Held += delegate { if (now != null || brain == null || !brain.Ears) return; Wish(true); Hear(); }; Bird.Released += delegate { var h = hearing; if (h != null) h.Cancel(); };
            card.Placed += Placed; card.Clicked += Clicked; card.Chosen += Chosen; card.Unpicked += f => { given.Remove(f); Wish(); }; line.Said += Said; line.Escaped += Dismiss; line.Parted += Parted; line.Pasted = Pasted; line.Takes = n => show == Card.Question && card.Choice(n) != null; line.Numbered += n => { if (show == Card.Question && card.Choice(n) != null && Clock.Ms - shownAt > 500) Chosen(card.Choice(n)); };
            // Whoever looks in while it works can say something at once, and it waits for that. When nothing comes, it goes on.
            fade.Tick += delegate { if (show == Card.Work) { if (!line.Visible) fade.Stop(); else if (line.Typed.Length > 0 || hearing != null) shownAt = Clock.Ms; else if (Clock.Ms - shownAt > 5000) { fade.Stop(); closing = true; line.Hide(); closing = false; Person.Held = false; card.Typing(false); if (front != IntPtr.Zero) Windows.Raise(front); } return; } if (show != Card.Answer || !small) { fade.Stop(); return; } if (card.Whole.Contains(Cursor.Position) || line.Visible) shownAt = Clock.Ms; else if (Clock.Ms - shownAt > 11000) Close(); };
            menu.Items.Add("刚才的结果", null, delegate { if (ended != null) Answer(ended); }); menu.Items.Add("设置", null, delegate { Settings(); }); menu.Items.Add("运行记录", null, delegate { string runs = Path.Combine(Access.Folder, "runs"); Directory.CreateDirectory(runs); System.Diagnostics.Process.Start(runs); }); menu.Items.Add("退出", null, delegate { if (now != null) now.Stop(); Application.Exit(); });
            Bird.Asked += delegate { menu.Items[0].Visible = now == null && ended != null; menu.Items[1].Enabled = now == null; Windows.Raise(Bird.Handle); menu.Show(Bird.PointToScreen(Point.Empty), ToolStripDropDownDirection.AboveRight); };
            ThreadPool.RegisterWaitForSingleObject(call, delegate { On(() => { if (show == Card.None) if (now != null) Look(true); else Wish(); }); }, null, -1, false);
            Person.Call += delegate { On(() => { if (show == Card.None) { if (now != null) Look(true); else Wish(); } else if (show == Card.Wish) Close(); else if (show == Card.Bell) { rings.Clear(); Close(); Wish(); } else if (!line.Visible && !card.LineAt.IsEmpty) { want = true; Placed(); } }); };
            Person.Watch(); Person.Halt += delegate { var p = now; if (p != null) p.Stop(); }; if (picture != null) { Bird.Shown += delegate { Bird.BeginInvoke((Action)(() => Sitting(picture))); }; return; }
            Bird.Shown += delegate { if (brain == null) Bird.BeginInvoke((Action)Settings); else Bird.Set(Mood.Done, "点我，或连按两下 Ctrl"); }; bell.Tick += delegate { Ring9(); }; bell.Start();
        }

        public void Dispose() { fade.Dispose(); bell.Dispose(); menu.Dispose(); line.Dispose(); card.Dispose(); wing.Dispose(); Bird.Dispose(); }
        void On(Action what) { try { Bird.BeginInvoke(what); } catch (InvalidOperationException) { } }
        bool Ears { get { return posing || brain != null && brain.Ears; } } bool posing;
        /// <summary>Whatever is ours on the screen is nothing to be looked at or waited for.</summary>
        void Cover() { var e = eye; if (e != null) { e.Hide = Bird.Spot; e.Cover = card.Whole; } }

        // ---- the card ----
        void Placed()
        {
            Cover(); var at = card.LineAt; if (at.IsEmpty) return; if (line.Visible) { line.Lie(at); line.Cue(hint); want = false; carry = ""; return; } if (!want) return; want = false; if (carry.Length > 0) { line.Typed = carry; carry = ""; } line.Open(at, hint); card.Typing(true); if (show == Card.Work) Person.Held = true;
        }
        void Hint(string words) { hint = words; card.Add(Slip.Part.Line, words); }

        /// <summary>Puts the card away, and the bird goes home.</summary>
        void Close() { Shut(); if (away) Home9(null); else { Bird.Gone = false; Cover(); } show = Card.None; }
        void Shut()
        {
            closing = true; fade.Stop(); want = false; Person.Held = false; if (line.Visible) { if (show == Card.Wish) draft = line.Typed; line.Hide(); } line.Typed = ""; if (hearing != null) hearing.Cancel(); card.Listening = false; card.Away(); closing = false;
        }
        void Home9(Action then) { var from = landed; away = false; wing.Go(from, card.BirdSize, Bird.Bird1, Bird.Size1, () => { Bird.Gone = false; Cover(); if (then != null) then(); }); }
        Point landed;

        long regained = -100000; int fights;
        /// <summary>
        /// The keyboard has gone from the line. When the person pressed somewhere else, the line steps back. When a window came up by itself, or one that was open is just closing, it takes the keyboard again:
        /// whatever is typed must never land somewhere else.
        /// </summary>
        void Parted()
        {
            if (closing || hearing != null) return; var spot = Bird.Spot; bool here = card.Whole.Contains(Cursor.Position) || spot.Contains(Cursor.Position); if (Clock.Ms - regained > 4000) fights = 0;
            if ((here || !Person.Went) && fights < 8) { fights++; regained = Clock.Ms; On(line.Again); return; } if (show == Card.Wish) { if (!here) Close(); return; } line.Hide(); Person.Held = false; card.Typing(false);
        }

        /// <summary>Asks what is to be done.</summary>
        void Wish(bool quiet = false)
        {
            if (now != null) return; if (brain == null) { Settings(); return; } if (show == Card.None) { IntPtr f = Native.GetForegroundWindow(); if (f != Bird.Handle && f != line.Handle && f != card.Handle) was = f; Marked(was); } if (show != Card.Wish) Shut(); else if (line.Visible) carry = line.Typed;
            show = Card.Wish; card.Begin(Bird.Home, Rectangle.Empty, Ears); card.picking = true; if (given.Count > 0) card.Add(Slip.Part.Files, "", given.ToArray()); else if (marks != null) card.Add(Slip.Part.Mark, marks.Told); Hint(greet ?? (given.Count == 0 && marks != null ? marks.Words != null ? "拿这段做什么？" : marks.Files.Count > 1 ? "拿它们做什么？" : "拿它做什么？" : given.Count > 1 ? "拿它们做什么？" : given.Count > 0 ? "拿它做什么？" : "要做什么？")); greet = null; line.Secret = false; if (carry.Length == 0) carry = draft; draft = ""; Bird.Gone = true; want = !quiet; card.Lay(); brain.Prepare();
        }

        /// <summary>What they have marked in the window they came from: then they need not say what 这个 is.</summary>
        void Marked(IntPtr window) { marks = null; if (window == IntPtr.Zero) return; Task.Run(() => { var m = Body.Marked9(window); if (m.Any) On(() => { if (show != Card.Wish || was != window || given.Count > 0) return; marks = m; Wish(!line.Visible && !want); }); }); }
        Marks marks;

        /// <summary>What it is doing just now, for somebody who wants to know, with a way to stop it or to say it differently.</summary>
        void Look(bool called = false) { if (show == Card.Question) return; bool again = show == Card.Work; if (!again) { front = Native.GetForegroundWindow(); Shut(); } show = Card.Work; if (called) { want = true; shownAt = Clock.Ms; fade.Start(); } card.Begin(Bird.Home, Rectangle.Empty, Ears); card.picking = false; card.Tell(meant ?? Scene.Cut(wish, 60)); foreach (var s in steps.Where(x => x != meant && x != wish).Reverse().Take(4).Reverse()) card.Tell("- " + Scene.Cut(s, 60)); card.Soft = true; card.Add(Slip.Part.Choices, "", "停下"); Hint("想改就直接说"); Bird.Gone = true; card.Lay(); }

        // ---- what was to be said later ----
        readonly System.Windows.Forms.Timer bell = new System.Windows.Forms.Timer { Interval = 3000 }; readonly List<Later.Item> rings = new List<Later.Item>(); long rung;
        /// <summary>Looks whether something is due. It comes at once, but never over a question that waits for them, and not into the middle of what they are typing.</summary>
        void Ring9()
        {
            var due = Later.Due(DateTime.Now); rings.AddRange(due); if (rings.Count == 0) return; if (due.Count > 0) rung = 0; if (show == Card.Question || show == Card.Meet || hearing != null || show == Card.Wish && line.Typed.Length > 0) return; if (show == Card.Bell && due.Count == 0) { if (rung == 1 && Clock.Ms - shownAt > 60000) { rung = 2; System.Media.SystemSounds.Exclamation.Play(); } return; }
            if (show == Card.Answer && !small && due.Count == 0 && Clock.Ms - shownAt < 60000) return; Bell9();
        }
        void Bell9()
        {
            beneath = show == Card.Answer && !small && ended != null; Shut(); if (away) { away = false; wing.Hide(); } show = Card.Bell; var now9 = DateTime.Now; card.Begin(Bird.Home, Rectangle.Empty, false); card.picking = false; Func<Later.Item, bool> late = i => now9 - i.At > TimeSpan.FromMinutes(6);
            if (rings.Count == 1) { foreach (var l in rings[0].Text.Split('\n')) card.Tell(l); card.Tell(Later.Day(rings[0].At, now9) + (rings[0].Every.Length > 0 ? "，" + rings[0].Every : "") + (late(rings[0]) ? "，那时燕子没开着" : "")); } else { card.Tell("到点的有 " + rings.Count + " 件"); foreach (var i in rings.Take(8)) card.Tell("- " + Later.Day(i.At, now9) + "　" + i.Text.Replace("\n", "，")); if (rings.Any(late)) card.Tell("早过了的几件，那时燕子没开着"); }
            card.Add(Slip.Part.Choices, "", "知道了", "10 分钟后再说"); Bird.Gone = true; shownAt = Clock.Ms; card.Lay(); if (rung == 0) { rung = 1; System.Media.SystemSounds.Exclamation.Play(); }
        }
        bool beneath;       // an answer was open when it came, and is shown again afterwards
        void Heard9() { rings.Clear(); Close(); if (beneath && ended != null) { beneath = false; Answer(ended); } }

        void Dismiss()
        {
            if (show == Card.Bell) { Heard9(); return; }
            if (show == Card.Question) { waved = true; var a = answer; if (a != null) a.TrySetResult(null); return; } if (show == Card.Wish) { given.Clear(); line.Typed = ""; } Close();
        }

        void Clicked(string what)
        {
            switch (what)
            {
                case "写": if (!line.Visible) { want = true; Placed(); } break; case "关": Dismiss(); break; case "说话": if (hearing != null) hearing.Cancel(); else Hear(); break;
                case "还原": card.Turn(Slip.Part.Foot, "正在还原"); card.Lay(); Task.Run(() => { string said = Undo.Back(); On(() => { if (ended != null) ended = new Ending { Ok = ended.Ok, Thought = ended.Thought, Text = ended.Text + "\n（他按了「还原」：" + said + "）" }; if (show == Card.Answer) Answer(new Ending { Ok = true, Text = said }); }); }); break;
            }
        }

        void Chosen(string what)
        {
            if (show == Card.Meet) { Picked9(what); return; }
            if (show == Card.Bell) { if (what.StartsWith("10", StringComparison.Ordinal)) foreach (var i in rings) Later.Again(i.Text, DateTime.Now.AddMinutes(10)); Heard9(); return; }
            if (show == Card.Question) { var a = answer; if (a != null) a.TrySetResult(what); } else if (show == Card.Work) { var p = now; Close(); if (p != null) p.Stop(); } else if (show == Card.Answer) Go(what, true);
        }

        void Said(string text)
        {
            if (show == Card.Meet) { Given9(text); return; }
            if (show == Card.Question) { var a = answer; if (a != null) a.TrySetResult(text); }
            else if (show == Card.Work) { var p = now; Close(); if (p == null) { Go(text, true); return; } next = text; Bird.Set(Mood.Working, text); p.Stop(); }       // changed their mind half way
            else { bool on = show == Card.Answer || Goes(text); if (show == Card.Wish) line.Typed = ""; Go(text, on); }
        }

        static readonly Regex goes = new Regex(@"^\s*(?:再|接着|继续|然后|还有|另外|那(?!个网|家|台)|把(?:它|他|她|刚才|上面|那)|刚才|上面|它们?|第[一二三四五六七八九十\d]|换|改|不对|不是)");
        /// <summary>Whether words said a little later are still about the same thing.</summary>
        bool Goes(string text) { return last != null && given.Count == 0 && Clock.Ms - lastAt < 600000 && goes.IsMatch(text); }

        // ---- the ear ----
        void Hear()
        {
            if (hearing != null || brain == null) return; var c = hearing = new CancellationTokenSource(); if (line.Visible) { carry = line.Typed; closing = true; line.Hide(); closing = false; } card.Typing(false); card.Listening = true; card.Hint = "在听"; card.Refresh9();
            Task.Run(() =>
            {
                string error = null, words = null; byte[] wav = Ear.Listen(30, v => On(() => { card.Level = v; card.Refresh9(); }), c.Token); if (wav != null) { On(() => { card.Listening = false; card.Hint = "听到了"; card.Refresh9(); }); words = brain.Hear(wav, out error); }
                On(() => { hearing = null; card.Listening = false; card.Hint = null; card.Refresh9(); if (show == Card.None) return; if (!string.IsNullOrEmpty(words)) { carry = ""; Said(words.Trim()); return; } hint = wav == null ? "没有听到声音" : "没听清，再说一遍"; want = true; Placed(); });       // then it can be written just as well
            });
        }

        // ---- the work ----
        void Go(string goal, bool on)
        {
            goal = goal.Trim(); if (given.Count > 0) goal += "（" + (given.Count > 1 ? "这些文件：" : "这个文件：") + string.Join("、", given) + "）"; given.Clear(); bool show9 = show == Card.Wish; Shut(); if (away) Home9(null); show = Card.None; Bird.Gone = false; bool same = spoken; spoken = false;
            var from = was; eye = new Eye(1280); var own = eye; var reader = new Reader(); var body = new Body(own, reader, apps); body.Welcome(from); var log = new Log(Path.Combine(Access.Folder, "runs"), false); var p = new Pilot(own, reader, body, brain, log) { MostSeconds = 600, Ways = on ? null : ways, Onward = same }; now = p; wish = goal; meant = null; steps.Clear(); waved = false; Cover();
            if (show9) p.Marks = marks; marks = null; if (on && last != null) p.After(last, lastWish, ended); if (from != IntPtr.Zero) { var w = Windows.Describe(from); if (w.Title.Length > 0 && w.Class != "Progman" && w.Class != "WorkerW" && w.Class != "Shell_TrayWnd") p.Behind = w.Title; }
            p.Say = words => On(() => { if (now != p) return; if (steps.Count == 0 || steps[steps.Count - 1] != words) steps.Add(words); Bird.Set(Mood.Working, words); if (show == Card.Work && !line.Visible) Look(); }); p.Taken = words => On(() => { if (now != p) return; meant = words; Bird.Set(Mood.Working, words); }); p.Tell = l => On(() => { if (now == p) Tell(l); }); p.Pose = q => Pose(p, q);
            Bird.Set(Mood.Working, goal); Task.Run(() =>
            {
                Ending e = null; try { if (from != IntPtr.Zero) Windows.Raise(from); Thread.Sleep(100); Person.Forget(); e = p.Run(goal); }
                catch (Exception) { On(() => { now = null; Close(); Bird.Set(Mood.Trouble, "没有做完：程序自己出了意外"); }); throw; } finally { eye = null; own.Dispose(); log.Dispose(); }
                On(() => Ended(p, goal, e)); if (e.Ok && !e.Thought) p.Learn(goal, e.Seconds);
            });
        }

        bool renew;
        /// <summary>The answer comes in while it is being written: the wire rises, line by line.</summary>
        void Tell(string words)
        {
            if (words == null) { if (show == Card.Answer) { card.Begin(Bird.Home, Rectangle.Empty, Ears); card.picking = false; card.Tell(meant ?? "换个说法"); card.Lay(); renew = true; } return; }       // what was said is taken back and said again
            if (renew) { renew = false; card.Begin(Bird.Home, Rectangle.Empty, Ears); card.picking = false; }
            if (show != Card.Answer) { if (line.Visible && show == Card.Work) carry = line.Typed; Shut(); if (away) { away = false; wing.Hide(); } show = Card.Answer; small = false; card.Begin(Bird.Home, Rectangle.Empty, Ears); card.picking = false; Bird.Gone = true; } card.Tell(words); card.Lay();
        }

        void Ended(Pilot p, string goal, Ending e)
        {
            if (now == p) now = null; last = p; lastWish = goal; ended = e; lastAt = Clock.Ms; if (e.Files.Count == 0) e.Files = Undo.Files();
            if (next != null) { string n = next; next = null; ended = new Ending { Ok = false, Text = "（做到一半，他打断了你" + (steps.Count > 0 ? "。已经做了：" + string.Join("；", steps.Skip(Math.Max(0, steps.Count - 12))) : "") + "）" }; spoken = true; Go(n, true); return; }
            bool halted = p.Stopped || waved; if (halted && Undo.Count == 0) { Close(); Bird.Set(Mood.Idle, ""); return; } if (!e.Thought && e.Ok && Undo.Count == 0) { Close(); Bird.Set(Mood.Done, e.Text); return; } if (halted) e.Text = "停下了"; Bird.Set(Mood.Idle, ""); Answer(e);
        }

        /// <summary>First what came of it, then what is new, then what could be next, and a way back.</summary>
        void Answer(Ending e)
        {
            if (line.Visible && show == Card.Work) carry = line.Typed; if (show != Card.Answer) Shut(); show = Card.Answer; bool halted = e.Text == "停下了"; small = !e.Thought && (e.Ok || halted); card.Begin(Bird.Home, Rectangle.Empty, Ears, !e.Ok && !halted); card.picking = false; foreach (var l in e.Text.Split('\n')) card.Tell(l);
            var files = e.Files.Where(f => File.Exists(f) || Directory.Exists(f)).Take(6).ToArray(); if (files.Length > 0) card.Add(Slip.Part.Files, "", files); string asks1 = Pilot.Wants9(e.Next); if (e.Next != null && asks1 == null) card.Add(Slip.Part.Next, "", e.Next); var foot = new List<string>(); if (Undo.Count > 0) foot.Add("还原"); if (e.Thought && e.Text.Length > 60) foot.Add("复制"); if (foot.Count > 0) card.Add(Slip.Part.Foot, "", foot.ToArray());
            Hint(asks1 ?? "接着说"); Bird.Gone = true; want = carry.Length > 0; shownAt = Clock.Ms; card.Lay(); if (small) fade.Start();
        }

        /// <summary>
        /// Waits for the person: for their word, or for what they were asked to do with their own hands. Called from the thread of the work.
        /// That something is done with their hands is noticed. Only when they were busy with it, have stopped, and nothing was seen of it, can they say so themselves.
        /// </summary>
        string Pose(Pilot p, Query q)
        {
            var a = new TaskCompletionSource<string>(); On(() => Question(q, a)); long t = Clock.Ms, seen = t; int hand = Person.Touched; bool offered = q.Until == null; while (!a.Task.Wait(90)) { if (!offered && Clock.Ms - t > 9000 && Person.Touched > hand && Person.Quiet > 6000) { offered = true; On(() => { if (answer != a) return; card.Drop(Slip.Part.Choices); card.Add(Slip.Part.Choices, "", q.Choices); card.Lay(); }); } if (p.Stopped || Clock.Ms - t > 900000) break; if (q.Until != null && Clock.Ms - seen > 1200) { if (q.Until()) a.TrySetResult("好了"); seen = Clock.Ms; } }
            string said = a.Task.IsCompleted ? a.Task.Result : null; using (var home = new ManualResetEventSlim()) { On(() => { answer = null; bool ours = Native.GetForegroundWindow() == line.Handle; Shut(); show = Card.None; Bird.Set(Mood.Working, meant ?? Scene.Cut(wish, 60)); if (ours && front != IntPtr.Zero) Windows.Raise(front); if (away) Home9(() => { try { home.Set(); } catch (ObjectDisposedException) { } }); else { Bird.Gone = false; Cover(); home.Set(); } }); home.Wait(1400); } Person.Forget(); return said;
        }

        static readonly Regex done = new Regex("好了|完成|可以了|已经?登");
        void Question(Query q, TaskCompletionSource<string> a)
        {
            Shut(); show = Card.Question; answer = a; front = Native.GetForegroundWindow(); var at = q.At; at.Intersect(Screen.PrimaryScreen.Bounds); if (at.Width < 2 || at.Height < 2) at = Rectangle.Empty; bool hands = q.Until != null; card.Begin(Bird.Home, at, Ears && !hands); card.picking = false; card.Wonder(); card.Soft = hands; if (hands) card.Slim(); foreach (var l in q.Text.Split('\n')) card.Tell(l);
            var first = hands ? q.Choices.Where(c => !done.IsMatch(c)).ToArray() : q.Choices; if (first.Length > 0) card.Add(Slip.Part.Choices, "", first); if (!hands) Hint(q.Choices.Length > 0 ? "或者直接说" : "直接说"); Bird.Set(Mood.Trouble, ""); Bird.Gone = true; shownAt = Clock.Ms; Action open = () => { if (answer != a) return; want = !hands && !Person.Busy; shownAt = Clock.Ms; card.Lay(); };
            if (at.IsEmpty) { open(); return; } landed = card.Landing(); away = true; wing.Go(Bird.Bird1, Bird.Size1, landed, card.BirdSize, open);
        }

        // ---- yanzi sit <folder>: takes a picture of each state, for checking the look, then leaves ----
        void Sitting(string folder)
        {
            string a = Path.Combine(folder, "9月销售.csv"), b = Path.Combine(folder, "门店照片"); File.WriteAllText(a, "x"); Directory.CreateDirectory(b); var s = Screen.PrimaryScreen.Bounds; int n = 0; var t = new System.Windows.Forms.Timer { Interval = 900 }; posing = true; var said = new TaskCompletionSource<string>();
            Action<string> snap = name => { using (var bmp = new Bitmap(s.Width, s.Height)) { using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(s.Location, Point.Empty, s.Size); bmp.Save(Path.Combine(folder, name + ".png")); } };
            Action<Action> fresh = x => { Shut(); wing.Hide(); away = false; show = Card.None; answer = null; Bird.Gone = false; given.Clear(); rings.Clear(); x(); };
            var all = new List<KeyValuePair<string, Action>> {
                new KeyValuePair<string, Action>("1-home", () => { }), new KeyValuePair<string, Action>("2-wish", () => { brain = brain ?? new Brain(new Door { Url = "http://127.0.0.1:9", Key = "", Deep = "a", Fast = "b" }); Wish(); }), new KeyValuePair<string, Action>("3-files", () => fresh(() => { given.Add(a); given.Add(b); Wish(); })),
                new KeyValuePair<string, Action>("4-work", () => fresh(() => Bird.Set(Mood.Working, "你想知道哪家店卖得最好"))), new KeyValuePair<string, Action>("5-look", () => fresh(() => { meant = "你想知道哪家店卖得最好"; steps.AddRange(new[] { "读 9月销售.csv", "按门店加总", "存成 门店排名.csv" }); Look(); })),
                new KeyValuePair<string, Action>("6-answer", () => fresh(() => { File.WriteAllText(Path.Combine(folder, "门店排名.csv"), "x"); Undo.Begin(); Undo.Made(Path.Combine(folder, "门店排名.csv")); Answer(new Ending { Ok = true, Thought = true, Text = "河岸店 9 月的数少打了一位，先别往上报\n- 河岸店 9 月只有 18,740，其他月份都在 18.2 万到 19 万之间，刚好差 10 倍\n- 松风店全年涨了 56%，是涨得最快的一家\n- 云桥店 12 月跌回 8 万，比 11 月少四成", Next = "写条消息问河岸店", Files = new List<string> { Path.Combine(folder, "门店排名.csv") } }); })),
                new KeyValuePair<string, Action>("7-draft", () => fresh(() => Answer(new Ending { Ok = true, Thought = true, Text = "写好了，抓的是第 41 分钟绝杀那一段\n> 看到最后那球出手前他还回头确认了一眼时间，手心都是汗，这才叫心里有数\n> 原来那场他手指是缠着胶布打的，回看慢动作才发现", Next = "填进评论框" }))),
                new KeyValuePair<string, Action>("8-ask", () => fresh(() => Question(new Query { Text = "两个都像你说的合同，看哪一份？\n- 供货合同_2026.docx，上周改过\n- 供货合同_旧.docx，去年的", Choices = new[] { "2026 那份", "两份对比" } }, said))),
                new KeyValuePair<string, Action>("9-there", () => fresh(() => Question(new Query { Text = "请在这里登录，登好我就接着做", Choices = new[] { "好了", "算了" }, At = new Rectangle(s.Width / 2 - 160, s.Height / 2 - 90, 320, 60), Until = () => false }, said))), new KeyValuePair<string, Action>("10-send", () => fresh(() => Question(new Query { Text = "就这样发吗？", Choices = new[] { "发出去", "换一条" }, At = new Rectangle(s.Width / 6, s.Height * 2 / 3, s.Width / 3, 70) }, said))),
                new KeyValuePair<string, Action>("11-trouble", () => fresh(() => Answer(new Ending { Ok = false, Thought = true, Text = "这个文件被 Excel 占着，改不了名\n- 试过直接改名和复制一份，都写不进去\n- 关掉 Excel 里的「日报.xlsx」就行", Next = "关掉后再改" }))), new KeyValuePair<string, Action>("13-meet", () => fresh(() => { door = new Door(); free = false; sure.Clear(); begun = true; Onward(); })), new KeyValuePair<string, Action>("14-key", () => fresh(() => { door = new Door { Url = "https://gateway.example.com/v1" }; Onward(); })), new KeyValuePair<string, Action>("15-which", () => fresh(() => { door = new Door { Url = "https://gateway.example.com/v1" }; names = new List<string> { "kimi-k3.1-pro", "qwen3.8-max", "deepseek-v4-pro", "qwen3.7-plus", "text-embedding-v4", "qwen3.8-omni-flash" }; Which("deep", null); })), new KeyValuePair<string, Action>("16-wrong", () => fresh(() => { door = new Door { Url = "https://gateway.example.com/v1" }; Wrong("连不上 gateway.example.com：没有按时回答"); })), new KeyValuePair<string, Action>("17-set", () => fresh(() => { door = new Door { Url = "https://gateway.example.com/v1" }; Meet("接的是 " + Host(), new[] { "- 大模型 " + door.Deep, "- 快模型 " + door.Fast }, "url", "换网关就贴新的地址", new[] { "换大模型", "换快模型", "换密钥" }); })),
                new KeyValuePair<string, Action>("18-bell", () => fresh(() => { rung = 1; rings.Add(new Later.Item { At = DateTime.Now, Text = "开会，带上样品" }); Bell9(); })), new KeyValuePair<string, Action>("19-bells", () => fresh(() => { rung = 1; rings.Add(new Later.Item { At = DateTime.Today.AddDays(-1).AddHours(16), Text = "取快递，取件码在短信里" }); rings.Add(new Later.Item { At = DateTime.Now, Text = "交周报", Every = "每周五" }); Bell9(); })),
                new KeyValuePair<string, Action>("12-small", () => fresh(() => Answer(new Ending { Ok = true, Text = "17 个文件分进了 6 个文件夹", Files = new List<string> { b } }))) };
            bool late = false; t.Tick += delegate { if (n > 0 && !late && all[n - 1].Value != null && (all[n - 1].Key == "9-there" || all[n - 1].Key == "10-send")) { late = true; return; } late = false; if (n > 0) snap(all[n - 1].Key); if (n >= all.Count) { t.Stop(); fresh(() => { }); Application.Exit(); return; } all[n].Value(); if (n == 8) { var mid = new System.Windows.Forms.Timer { Interval = 260 }; mid.Tick += delegate { mid.Dispose(); snap("9-flight"); }; mid.Start(); } n++; }; t.Start();
        }
    }
}
