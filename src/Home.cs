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
        readonly Desk desk; readonly Lead lead; Job shown; readonly List<Job> unread = new List<Job>(); Query folded8; bool other8; long pressed;       // shown: the job whose answer is on the card. unread: answers that came while something else was on it. other8: they said that something else comes first, and have still to say what
        Pilot now { get { var j = desk.Now; return j == null ? null : j.Pilot; } }
        Brain brain = Access.Brain(); string draft = "", hint = "", carry = ""; long shownAt; Card show; IntPtr was, front; TaskCompletionSource<string> answer; CancellationTokenSource hearing; bool want, closing, small, away;

        public Nest(EventWaitHandle call, string picture)
        {
            desk = new Desk(picture != null ? null : Path.Combine(Access.Folder, "desk.json")); lead = new Lead(desk, apps, ways, Access.Folder, On) { Brain = brain, Say = Says, Taken = (j, w) => Works8(w), Tell = Tell, Pose = Pose, Ended = Ended, Card = () => card.Usual(Bird.Home) }; line.Owner = card; Bird.Moved = r => Cover(); Bird.Free = () => now == null; Bird.Pressed += delegate { Called8(); }; Action<string[]> take = f => { foreach (var x in f) if (!given.Contains(x, StringComparer.OrdinalIgnoreCase)) given.Add(x); Wish(); }; Bird.Handed += take; card.Handed += take; card.Free = () => now == null && (show == Card.Wish || show == Card.Answer);
            Bird.Held += delegate { if (brain == null || !brain.Ears || show == Card.Meet) return; pressed = Clock.Ms; if (show == Card.None) { if (folded8 != null) Called(); else if (now != null) Look(true); else Wish(true); want = false; } Hear(); }; Bird.Released += delegate { var h = hearing; if (h != null) h.Cancel(); };
            card.Placed += Placed; card.Clicked += Clicked; card.Chosen += Chosen; card.Unpicked += f => { given.Remove(f); Wish(); }; line.Said += Said; line.Escaped += Dismiss; line.Parted += Parted; line.Pasted = Pasted; line.Takes = n => show == Card.Question && !digits8 && card.Choice(n) != null; line.Numbered += n => { if (show == Card.Question && card.Choice(n) != null && Clock.Ms - shownAt > 500) Chosen(card.Choice(n)); };
            // Whoever looks in while it works can say something at once, and it waits for that. When nothing comes, it goes on.
            fade.Tick += delegate { if (show == Card.Work) { if (!line.Visible) fade.Stop(); else if (line.Typed.Length > 0 || hearing != null) shownAt = Clock.Ms; else if (Clock.Ms - shownAt > 5000) { fade.Stop(); closing = true; line.Hide(); closing = false; Person.Held = false; card.Typing(false); if (front != IntPtr.Zero) Windows.Raise(front); } return; } if (show != Card.Answer || !small) { fade.Stop(); return; } if (card.Whole.Contains(Cursor.Position) || line.Visible) shownAt = Clock.Ms; else if (Clock.Ms - shownAt > 11000) Close(true); };
            menu.Items.Add(new ToolStripMenuItem("之前的几件")); menu.Items.Add("设置", null, delegate { Settings(); }); menu.Items.Add("运行记录", null, delegate { string runs = Path.Combine(Access.Folder, "runs"); Directory.CreateDirectory(runs); System.Diagnostics.Process.Start(runs); }); menu.Items.Add("退出", null, delegate { lead.Leave(); Application.Exit(); });
            Bird.Asked += delegate { var past = (ToolStripMenuItem)menu.Items[0]; past.DropDownItems.Clear(); foreach (var j in desk.Latest(6)) { var one = j; past.DropDownItems.Add(j.When(DateTime.Now) + "　" + j.Short(16) + (j.State == Job.Done ? "" : "（" + j.State + "）"), null, delegate { Answer(one); }); } past.Visible = past.DropDownItems.Count > 0; menu.Items[1].Enabled = now == null; Windows.Raise(Bird.Handle); menu.Show(Bird.PointToScreen(Point.Empty), ToolStripDropDownDirection.AboveRight); };
            ThreadPool.RegisterWaitForSingleObject(call, delegate { On(() => { if (show == Card.None) Called(); }); }, null, -1, false);
            Person.Call += delegate { On(Called8); };
            Windows.Card8 = Native.GetCurrentThreadId(); Person.Watch(); Person.Halt += delegate { var p = now; if (p != null) p.Rest(null); On(() => { var j = desk.Now; if (j == null) return; lead.Rest(false, null); Answer(j); }); }; if (picture != null) { Bird.Shown += delegate { Bird.BeginInvoke((Action)(() => Sitting(picture))); }; return; }
            Bird.Shown += delegate { if (brain == null) Bird.BeginInvoke((Action)Settings); else Bird.Set(Mood.Done, "点我，或连按两下 Ctrl"); }; bell.Tick += delegate { Ring9(); }; bell.Start();
        }

        public void Dispose() { fade.Dispose(); bell.Dispose(); menu.Dispose(); line.Dispose(); card.Dispose(); wing.Dispose(); Bird.Dispose(); }
        void On(Action what) { try { Bird.BeginInvoke(what); } catch (InvalidOperationException) { } }
        bool Ears { get { return posing || brain != null && brain.Ears; } } bool posing;
        /// <summary>Whatever is ours on the screen is nothing to be looked at or waited for.</summary>
        void Cover() { var j = desk.Now; var e = j == null ? null : j.Eye; if (e != null) { e.Hide = Bird.Spot; e.Cover = card.Whole; } }

        // ---- the card ----
        void Placed()
        {
            Cover(); var at = card.LineAt; if (at.IsEmpty) return; if (want && !line.Visible && show == Card.Answer) From8(); if (line.Visible) { line.Lie(at); line.Cue(hint); want = false; carry = ""; return; } if (!want) return; want = false; if (carry.Length > 0) { line.Typed = carry; carry = ""; } line.Open(at, hint); card.Typing(true); if (show == Card.Work) Person.Held = true;
        }
        /// <summary>The window they are in at this moment: what they say about an answer that has been standing there for a while belongs to that one, not to the one of an hour ago.</summary>
        void From8() { IntPtr f = Native.GetForegroundWindow(); if (f != IntPtr.Zero && f != Bird.Handle && f != line.Handle && f != card.Handle) was = f; }
        void Hint(string words) { hint = words; card.Add(Slip.Part.Line, words); }

        /// <summary>Puts the card away, and the bird goes home. next: an answer that has been waiting behind it comes up then.</summary>
        void Close(bool next = false) { if (show == Card.Wish) lead.Unready(); Shut(); if (next && show == Card.Answer && unread.Count > 0) { var j = unread[0]; unread.RemoveAt(0); show = Card.None; Answer(j); return; } if (away) Home9(null); else { Bird.Gone = false; Cover(); } show = Card.None; }
        /// <summary>They press the bird, or its place on the taskbar while it sits on the card, or Ctrl twice. A card that is open already is written on: somebody who aims at the bird in the moment in which the answer comes up must not hit what lies behind it.</summary>
        void Called8() { if (show == Card.None) Called(); else if (show == Card.Wish) Dismiss(); else if (show == Card.Bell) { rings.Clear(); Close(); Wish(); } else if (!line.Visible && !card.LineAt.IsEmpty) { want = true; Placed(); } }
        /// <summary>They want something from us, and no card is open yet.</summary>
        void Called() { if (folded8 != null) { var q = folded8; folded8 = null; Question(q, answer); } else if (now != null) Look(true); else Wish(); }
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
            show = Card.Wish; card.Begin(Bird.Home, Rectangle.Empty, Ears); card.picking = true; if (given.Count > 0) card.Add(Slip.Part.Files, "", given.ToArray()); else if (marks != null) card.Add(Slip.Part.Mark, marks.Told); Hint(greet ?? (given.Count == 0 && marks != null ? marks.Words != null ? "拿这段做什么？" : marks.Files.Count > 1 ? "拿它们做什么？" : "拿它做什么？" : given.Count > 1 ? "拿它们做什么？" : given.Count > 0 ? "拿它做什么？" : "要做什么？")); greet = null; line.Secret = false; var left = other8 || given.Count > 0 ? null : desk.Offer(); if (left != null) card.Add(Slip.Part.Next, "", goon + left.Short(14)); if (carry.Length == 0) carry = draft; draft = ""; Bird.Gone = true; want = !quiet; card.Lay(); brain.Prepare(); lead.Ready();
        }

        const string goon = "接着做：";

        /// <summary>What they have marked in the window they came from: then they need not say what 这个 is.</summary>
        void Marked(IntPtr window) { marks = null; if (window == IntPtr.Zero) return; Task.Run(() => { var m = Body.Marked9(window); if (m.Any) On(() => { if (show != Card.Wish || was != window || given.Count > 0) return; marks = m; Wish(!line.Visible && !want); }); }); }
        Marks marks;

        /// <summary>What it is doing just now, for somebody who wants to know, with a way to take over or to say it differently.</summary>
        void Look(bool called = false)
        {
            var j = desk.Now; if (show == Card.Question || j == null) return; bool again = show == Card.Work; if (!again) { front = Native.GetForegroundWindow(); Shut(); } show = Card.Work; if (called) { want = true; shownAt = Clock.Ms; fade.Start(); } card.Begin(Bird.Home, Rectangle.Empty, Ears); card.picking = false; card.Tell(j.Meant ?? Scene.Cut(j.Wish, 60));
            foreach (var s in j.Steps.Where(x => x != j.Meant && x != j.Wish).Reverse().Take(4).Reverse()) card.Tell("- " + Scene.Cut(s, 60)); foreach (var w in lead.After) card.Tell("- 做完再办：" + Scene.Cut(w, 40)); card.Soft = true; card.Add(Slip.Part.Choices, "", "我自己来", "不做了"); Hint("想改就直接说"); Bird.Gone = true; card.Lay();
        }
        long until8; string next8;       // until when the bird keeps what it has just said, and what it is to say then
        /// <summary>What it is at just now. An answer that has only just been given is left there long enough to be read.</summary>
        void Works8(string words) { if (Clock.Ms < until8) { next8 = words; return; } next8 = null; Bird.Set(Mood.Working, words); }
        void Stays5() { until8 = Clock.Ms + 3500; next8 = null; Task.Run(() => { Thread.Sleep(3600); On(() => { if (Clock.Ms < until8) return; var j = desk.Now; if (j != null && next8 != null) Works8(next8); }); }); }
        void Says(Job j, string words) { words = words == null ? "" : words.Replace("⏎", " "); if (words != "接着做" && (j.Steps.Count == 0 || j.Steps[j.Steps.Count - 1] != words)) j.Steps.Add(words); if (words.Length > 0 && j.Passing != null && Clock.Ms - j.Passed < 200 && j.Passing.EndsWith(words, StringComparison.Ordinal)) { until8 = 0; Works8(words); Stays5(); } else Works8(words); if (show == Card.Work && !line.Visible) Look(); }

        // ---- what was to be said later ----
        readonly System.Windows.Forms.Timer bell = new System.Windows.Forms.Timer { Interval = 3000 }; readonly List<Later.Item> rings = new List<Later.Item>(); long rung;
        /// <summary>Looks whether something is due. It comes at once, but never over a question that waits for them, and not into the middle of what they are typing.</summary>
        void Ring9()
        {
            if (++kept % 5 == 0 && now != null) desk.Keep(false); var due = Later.Due(DateTime.Now); rings.AddRange(due); if (rings.Count == 0) return; if (due.Count > 0) rung = 0; if (show == Card.Question || show == Card.Meet || hearing != null || show == Card.Wish && line.Typed.Length > 0) return; if (show == Card.Bell && due.Count == 0) { if (rung == 1 && Clock.Ms - shownAt > 60000) { rung = 2; System.Media.SystemSounds.Exclamation.Play(); } return; }
            if (show == Card.Answer && !small && due.Count == 0 && Clock.Ms - shownAt < 60000) return; Bell9();
        }
        void Bell9()
        {
            beneath = show == Card.Answer && !small && shown != null; Shut(); if (away) { away = false; wing.Hide(); } show = Card.Bell; var now9 = DateTime.Now; card.Begin(Bird.Home, Rectangle.Empty, false); card.picking = false; Func<Later.Item, bool> late = i => now9 - i.At > TimeSpan.FromMinutes(6);
            if (rings.Count == 1) { foreach (var l in rings[0].Text.Split('\n')) card.Tell(l); card.Tell(Later.Day(rings[0].At, now9) + (rings[0].Every.Length > 0 ? "，" + rings[0].Every : "") + (late(rings[0]) ? "，那时燕子没开着" : "")); } else { card.Tell("到点的有 " + rings.Count + " 件"); foreach (var i in rings.Take(8)) card.Tell("- " + Later.Day(i.At, now9) + "　" + i.Text.Replace("\n", "，")); if (rings.Any(late)) card.Tell("早过了的几件，那时燕子没开着"); }
            card.Add(Slip.Part.Choices, "", "知道了", "10 分钟后再说"); Bird.Gone = true; shownAt = Clock.Ms; card.Lay(); if (rung == 0) { rung = 1; System.Media.SystemSounds.Exclamation.Play(); }
        }
        int kept; bool beneath;       // an answer was open when it came, and is shown again afterwards
        void Heard9() { rings.Clear(); Close(); if (beneath && shown != null) { beneath = false; Answer(shown); } }

        void Dismiss()
        {
            if (show == Card.Bell) { Heard9(); return; }
            if (show == Card.Question) { var j = desk.Now; var a = answer; if (j != null) { lead.Rest(false, null); Close(); Bird.Set(Mood.Idle, "先停着，叫我就接着做"); } else if (a != null) a.TrySetResult(null); return; } if (show == Card.Wish) { given.Clear(); line.Typed = ""; } bool back = show == Card.Wish && other8; other8 = false; Close(true); if (back) lead.Next();       // nothing else after all: then it goes on with what it had
        }

        void Clicked(string what)
        {
            switch (what)
            {
                case "写": if (!line.Visible) { want = true; Placed(); } break; case "关": Dismiss(); break; case "说话": if (hearing != null) hearing.Cancel(); else Hear(); break;
                case "还原": card.Turn(Slip.Part.Foot, "正在还原"); card.Lay(); var of = shown; Task.Run(() => { string said = Undo.BackIn(of == null ? null : of.Book); On(() => { if (of == null) return; desk.Know(of, of.Text + "\n（他按了「还原」：" + said + "）"); if (of.Ending != null) of.Ending.Text = of.Text; if (show == Card.Answer && shown == of) Paint(of, new Ending { Ok = true, Text = said }); }); }); break;
            }
        }

        void Chosen(string what)
        {
            if (show == Card.Meet) { Picked9(what); return; }
            if (show == Card.Bell) { if (what.StartsWith("10", StringComparison.Ordinal)) foreach (var i in rings) Later.Again(i.Text, DateTime.Now.AddMinutes(10)); Heard9(); return; }
            pressed = Clock.Ms; if (show == Card.Question) { var a = answer; if (a != null) a.TrySetResult(what); return; } if (show == Card.Wish) { var j = desk.Offer(); if (j != null && what.StartsWith(goon, StringComparison.Ordinal)) { line.Typed = ""; Take(new Desk.Sense { What = Desk.Does.Resume, Job = j }); } return; }
            if (show == Card.Work) { if (desk.Now != null) Take(new Desk.Sense { What = what == "不做了" ? Desk.Does.Drop : Desk.Does.Rest, Job = desk.Now }); return; } if (show != Card.Answer) return; if (what.StartsWith(also, StringComparison.Ordinal)) { Close(true); return; } From8();
            if (shown != null && shown.Open && (what == "接着做" || what == "不做了")) { Take(new Desk.Sense { What = what == "接着做" ? Desk.Does.Resume : Desk.Does.Drop, Job = shown }); return; } Take(new Desk.Sense { What = shown == null ? Desk.Does.New : Desk.Does.About, Job = shown, Words = what });
        }
        const string also = "看「";

        void Said(string text)
        {
            if (show == Card.Meet) { Given9(text); return; } pressed = Clock.Ms; bool files = show == Card.Wish && given.Count > 0;
            if (show == Card.Question)       // an answer, unless it is plainly something else: that they do it themselves, or that another thing comes first
            {
                var s = desk.Of(text, null); if (s.What == Desk.Does.Rest || s.What == Desk.Does.Aside || s.What == Desk.Does.Back) { Take(s); return; } var a = answer; if (a != null) a.TrySetResult(text); return;
            }
            bool fresh = other8; other8 = false; if (show == Card.Wish) line.Typed = ""; Take(files || fresh && desk.Now == null ? new Desk.Sense { What = Desk.Does.New, Words = text } : desk.Of(text, show == Card.Answer ? shown : null));
        }

        /// <summary>What they have said is taken up: something is to be seen of that at once, and then it is done.</summary>
        void Take(Desk.Sense s)
        {
            bool wished = show == Card.Wish; IntPtr from = show == Card.Work || show == Card.Question ? front : was; string words = s.Words; if (s.What == Desk.Does.New && given.Count > 0) words += "（" + (given.Count > 1 ? "这些文件：" : "这个文件：") + string.Join("、", given) + "）"; var had = wished && s.What != Desk.Does.Resume ? marks : null; if (s.What == Desk.Does.New || s.What == Desk.Does.About) { given.Clear(); marks = null; }
            var a = answer; bool asking = show == Card.Question; if (s.What == Desk.Does.Nothing || s.What == Desk.Does.Rest && desk.Now == null) { Close(true); return; } if (s.What == Desk.Does.Show) { if (desk.Now != null) Look(true); else if (s.Job != null) Answer(s.Job); else { greet = "还没有可以接着做的事，直接说要做什么"; Wish(); } return; }
            Shut(); if (away) Home9(null); show = Card.None; Bird.Gone = false; until8 = 0; string behind = null; if (from != IntPtr.Zero) { var w = Windows.Describe(from); if (w.Title.Length > 0 && w.Class != "Progman" && w.Class != "WorkerW" && w.Class != "Shell_TrayWnd") behind = w.Title; }
            switch (s.What)
            {
                case Desk.Does.Rest: Bird.Set(Mood.Idle, "你来，好了叫我接着做"); break; case Desk.Does.Drop: Bird.Set(Mood.Idle, s.Job == null ? "" : "好，不做了"); break; case Desk.Does.Also: Bird.Set(Mood.Working, "好，" + words); break;
                case Desk.Does.Resume: case Desk.Does.Back: Bird.Set(Mood.Working, "接着做" + s.Job.Short()); break; default: if (words.Length > 0) Bird.Set(Mood.Working, words); break;
            }
            s.Words = words; bool done = lead.Do(s, from, had, behind, pressed); Cover(); if (asking && a != null) a.TrySetResult(null); if (!done && s.What == Desk.Does.Aside) { other8 = true; greet = "先做哪一件？"; Wish(); }
        }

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
        bool renew;
        /// <summary>The answer comes in while it is being written: the wire rises, line by line.</summary>
        void Tell(Job j, string words)
        {
            if (show == Card.Wish || show == Card.Meet || show == Card.Bell || show == Card.Answer && shown != j && !small) return; if (words == null) { if (show == Card.Answer) { card.Begin(Bird.Home, Rectangle.Empty, Ears); card.picking = false; card.Tell(j.Meant ?? "换个说法"); card.Lay(); renew = true; } return; }       // what was said is taken back and said again
            if (renew) { renew = false; card.Begin(Bird.Home, Rectangle.Empty, Ears); card.picking = false; }
            if (show != Card.Answer || shown != j) { if (!Stays8()) Shut(); if (away) { away = false; wing.Hide(); } show = Card.Answer; shown = j; small = false; card.Begin(Bird.Home, Rectangle.Empty, Ears); card.picking = false; Bird.Gone = true; } if (line.Visible) card.Drop(Slip.Part.Line); card.Tell(words); if (line.Visible) Hint("接着说"); card.Lay();
        }
        /// <summary>The answer comes up just when they are about to write something: the line stays open, with what is on it, and moves along to the new card. Otherwise their next words would land in whatever window lies behind.</summary>
        bool Stays8() { if (!line.Visible || show != Card.Work || hearing != null) return false; fade.Stop(); Person.Held = false; return true; }

        /// <summary>A job is over. When something else is on the card, it waits behind that.</summary>
        void Ended(Job j, Ending e)
        {
            bool others = desk.Now != null && desk.Now != j, nothing = Undo.CountIn(j.Book) == 0; if (j.State == Job.Dropped && nothing || !e.Thought && e.Ok && nothing && e.Seconds < 12 && j.Aside8 == null && !(line.Visible && show == Card.Work)) { if (!others && (show == Card.None || show == Card.Work || show == Card.Answer && shown == j)) { Close(); until8 = 0; Bird.Set(e.Ok ? Mood.Done : Mood.Idle, e.Ok ? e.Text : ""); if (e.Ok && desk.Waiting() != null) Stays5(); } return; }
            if (show == Card.Question || show == Card.Wish || show == Card.Meet || show == Card.Bell || show == Card.Answer && shown != j && !small) { unread.Add(j); if (show == Card.Answer) { card.Drop(Slip.Part.Line); card.Add(Slip.Part.Next, "", also + j.Short() + "」的结果"); Hint("接着说"); card.Lay(); } return; }
            if (!others) Bird.Set(Mood.Idle, ""); Answer(j);
        }

        /// <summary>What came of a job. One that is not finished says so, and can be gone on with.</summary>
        void Answer(Job j)
        {
            var e = j.Ending; if (j.State == Job.Rests || j.State == Job.Doing) e = new Ending { Ok = false, Thought = true, Text = (j.State == Job.Rests ? "停着：" : "在做：") + (j.Meant ?? Scene.Cut(j.Wish, 60)) + string.Concat(j.Steps.Where(x => x != j.Meant && x != j.Wish).Reverse().Take(4).Reverse().Select(x => "\n- " + Scene.Cut(x, 60))) }; else if (e == null) e = new Ending { Ok = j.State == Job.Done, Thought = true, Text = j.Text.Length > 0 ? j.Text : j.State == Job.Done ? "做好了" : "没有做完", Next = j.Next, Files = j.Files };
            Paint(j, e);
        }

        /// <summary>First what came of it, then what is new, then what could be next, and a way back.</summary>
        void Paint(Job j, Ending e)
        {
            if (show != Card.Answer && !Stays8()) Shut(); if (away) { away = false; wing.Hide(); } show = Card.Answer; shown = j; bool halted = j.State == Job.Dropped, open = j.Open && j.State != Job.Doing; small = !e.Thought && (e.Ok || halted) && !open; card.Begin(Bird.Home, Rectangle.Empty, Ears, !e.Ok && !halted && j.State != Job.Rests); card.picking = false; foreach (var l in e.Text.Split('\n')) card.Tell(l); if (j.Aside8 != null) card.Tell("你刚才问的：" + j.Aside8);
            var files = e.Files.Where(f => File.Exists(f) || Directory.Exists(f)).Take(6).ToArray(); if (files.Length > 0) card.Add(Slip.Part.Files, "", files); string asks1 = Pilot.Wants9(e.Next); if (e.Next != null && asks1 == null) card.Add(Slip.Part.Next, "", e.Next); if (open) { if (j.State == Job.Rests) card.Add(Slip.Part.Choices, "", "接着做", "不做了"); else if (e.Next == null) card.Add(Slip.Part.Next, "", "接着做"); } if (unread.Count > 0) card.Add(Slip.Part.Next, "", also + unread[0].Short() + "」的结果"); var foot = new List<string>(); if (j.State != Job.Doing && Undo.CountIn(j.Book) > 0) foot.Add("还原"); if (e.Thought && e.Text.Length > 60) foot.Add("复制"); if (foot.Count > 0) card.Add(Slip.Part.Foot, "", foot.ToArray());
            Hint(asks1 ?? "接着说"); Bird.Gone = true; want = carry.Length > 0; shownAt = Clock.Ms; card.Lay(); if (small) fade.Start();
        }

        /// <summary>
        /// Waits for the person: for their word, or for what they were asked to do with their own hands. Called from the thread of the work.
        /// That something is done with their hands is noticed. Only when they were busy with it, have stopped, and nothing was seen of it, can they say so themselves.
        /// </summary>
        string Pose(Job j, Pilot p, Query q)
        {
            var a = new TaskCompletionSource<string>(); On(() => { if (!p.Resting) Question(q, a); }); long t = Clock.Ms, seen = t; int hand = Person.Touched; bool offered = q.Until == null, folded = false;
            while (!a.Task.Wait(90))
            {
                if (!offered && Clock.Ms - t > 9000 && Person.Touched > hand && Person.Quiet > 6000) { offered = true; On(() => { if (answer != a || show != Card.Question) return; card.Drop(Slip.Part.Choices); card.Add(Slip.Part.Choices, "", q.Choices); card.Lay(); }); }
                if (p.Stopped || p.Resting) break; if (q.Until != null && Clock.Ms - seen > 1200) { if (q.Until()) a.TrySetResult("好了"); seen = Clock.Ms; }
                if (!folded && Clock.Ms - t > 240000 && Person.Quiet > 60000) { folded = true; On(() => { if (answer != a || show != Card.Question || line.Typed.Length > 0) return; Shut(); show = Card.None; folded8 = q; if (away) Home9(null); else { Bird.Gone = false; Cover(); } Bird.Set(Mood.Trouble, "等你回答"); }); }       // nobody is there: the card does not stand about, the bird keeps the question
            }
            string said = a.Task.IsCompleted ? a.Task.Result : null; bool stays = p.Stopped || p.Resting; if (said != null && !stays && q.Keep != null && q.Keep(said)) { using (var on = new ManualResetEventSlim()) { On(() => { if (answer == a) { answer = null; folded8 = null; if (show == Card.Question) goes9 = true; } on.Set(); }); on.Wait(1000); } Person.Forget(); return said; /* the next page of the same card comes at once */ } using (var home = new ManualResetEventSlim()) { On(() => { if (answer == a) { answer = null; folded8 = null; } if (stays || desk.Now != j) { home.Set(); return; } bool ours = Native.GetForegroundWindow() == line.Handle; if (show == Card.Question || show == Card.None) { Shut(); show = Card.None; } Bird.Set(Mood.Working, j.Meant ?? Scene.Cut(j.Wish, 60)); if (ours && front != IntPtr.Zero) Windows.Raise(front); if (away) Home9(() => { try { home.Set(); } catch (ObjectDisposedException) { } }); else { Bird.Gone = show != Card.None; Cover(); home.Set(); } }); home.Wait(1400); } Person.Forget(); return said;
        }

        static readonly Regex done = new Regex("好了|完成|可以了|已经?登"); bool goes9;       // goes9: the card stays for what comes next
        bool digits8;       // the answer may begin with a digit, such as 17 Pro
        void Question(Query q, TaskCompletionSource<string> a)
        {
            digits8 = q.Digits;
            if (goes9 && show == Card.Question && card.Open9) { closing = true; if (line.Visible) line.Hide(); line.Typed = ""; Person.Held = false; closing = false; } else { Shut(); front = Native.GetForegroundWindow(); } goes9 = false; show = Card.Question; answer = a; var at = q.At; at.Intersect(Screen.PrimaryScreen.Bounds); if (at.Width < 2 || at.Height < 2) at = Rectangle.Empty; bool hands = q.Until != null; card.Begin(Bird.Home, at, Ears && !hands); card.picking = false; if (q.Draw == null && q.Keep == null) card.Wonder(); card.Soft = hands || q.Soft; if (hands) card.Slim(); foreach (var l in q.Text.Split('\n')) card.Tell(l); if (q.Draw != null) card.Show(q.Draw);
            var first = hands ? q.Choices.Where(c => !done.IsMatch(c)).ToArray() : q.Choices; if (first.Length > 0) card.Add(Slip.Part.Choices, "", first); if (!hands) Hint(q.Hint ?? (q.Choices.Length > 0 ? "或者直接说" : "直接说")); Bird.Set(Mood.Trouble, ""); Bird.Gone = true; shownAt = Clock.Ms; Action open = () => { if (answer != a) return; want = !hands && !Person.Busy; shownAt = Clock.Ms; card.Lay(); };
            if (at.IsEmpty) { open(); return; } landed = card.Landing(); away = true; wing.Go(Bird.Bird1, Bird.Size1, landed, card.BirdSize, open);
        }

        // ---- yanzi sit <folder>: takes a picture of each state, for checking the look, then leaves ----
        void Answer6(Ending e) { Answer(new Job { Wish = "看看", State = e.Ok ? Job.Done : Job.Left, Text = e.Text, Ending = e, Book = Undo.Open }); }
        void Sitting(string folder)
        {
            string a = Path.Combine(folder, "9月销售.csv"), b = Path.Combine(folder, "门店照片"); File.WriteAllText(a, "x"); Directory.CreateDirectory(b); var s = Screen.PrimaryScreen.Bounds; int n = 0; var t = new System.Windows.Forms.Timer { Interval = 900 }; posing = true; var said = new TaskCompletionSource<string>();
            Action<string> snap = name => { using (var bmp = new Bitmap(s.Width, s.Height)) { using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(s.Location, Point.Empty, s.Size); bmp.Save(Path.Combine(folder, name + ".png")); } };
            Action<Action> fresh = x => { Shut(); wing.Hide(); away = false; show = Card.None; answer = null; Bird.Gone = false; given.Clear(); rings.Clear(); x(); };
            var all = new List<KeyValuePair<string, Action>> {
                new KeyValuePair<string, Action>("1-home", () => { }), new KeyValuePair<string, Action>("2-wish", () => { brain = brain ?? new Brain(new Door { Url = "http://127.0.0.1:9", Key = "", Deep = "a", Fast = "b" }); Wish(); }), new KeyValuePair<string, Action>("3-files", () => fresh(() => { given.Add(a); given.Add(b); Wish(); })),
                new KeyValuePair<string, Action>("4-work", () => fresh(() => Bird.Set(Mood.Working, "你想知道哪家店卖得最好"))), new KeyValuePair<string, Action>("5-look", () => fresh(() => { var j = new Job { Wish = "看看哪家店卖得最好", Meant = "你想知道哪家店卖得最好" }; j.Steps.AddRange(new[] { "读 9月销售.csv", "按门店加总", "存成 门店排名.csv" }); lead.After.Add("把结果发给店长群"); desk.Start(j); Look(); lead.After.Clear(); })),
                new KeyValuePair<string, Action>("5b-rests", () => fresh(() => { var j = desk.Now; desk.Rest(j, false); Bird.Set(Mood.Idle, "你来，好了叫我接着做"); })), new KeyValuePair<string, Action>("5c-goon", () => fresh(() => Wish())), new KeyValuePair<string, Action>("5d-halted", () => fresh(() => { var j = desk.Offer(); Answer(j); desk.Drop(j); })),
                new KeyValuePair<string, Action>("6-answer", () => fresh(() => { File.WriteAllText(Path.Combine(folder, "门店排名.csv"), "x"); Undo.Begin(); Undo.Made(Path.Combine(folder, "门店排名.csv")); Answer6(new Ending { Ok = true, Thought = true, Text = "河岸店 9 月的数少打了一位，先别往上报\n- 河岸店 9 月只有 18,740，其他月份都在 18.2 万到 19 万之间，刚好差 10 倍\n- 松风店全年涨了 56%，是涨得最快的一家\n- 云桥店 12 月跌回 8 万，比 11 月少四成", Next = "写条消息问河岸店", Files = new List<string> { Path.Combine(folder, "门店排名.csv") } }); })),
                new KeyValuePair<string, Action>("6-doors", () => fresh(() => Answer6(new Ending { Ok = true, Thought = true, Text = "打开了一个两分钟的，一步一停，跟着做就行\n- 播放最多，讲的是最常用的四手结\n- 想要更正式的温莎结：《三分钟学会温莎结》 https://www.bilibili.com/video/BV1xx411c7mD\n- 只想看图：https://zh.wikihow.com/tie-a-tie", Next = "再找一个温莎结的" }))),
                new KeyValuePair<string, Action>("7-draft", () => fresh(() => Answer6(new Ending { Ok = true, Thought = true, Text = "写好了，抓的是第 41 分钟绝杀那一段\n> 看到最后那球出手前他还回头确认了一眼时间，手心都是汗，这才叫心里有数\n> 原来那场他手指是缠着胶布打的，回看慢动作才发现", Next = "填进评论框" }))),
                new KeyValuePair<string, Action>("8-ask", () => fresh(() => Question(new Query { Text = "两个都像你说的合同，看哪一份？\n- 供货合同_2026.docx，上周改过\n- 供货合同_旧.docx，去年的", Choices = new[] { "2026 那份", "两份对比" } }, said))),
                new KeyValuePair<string, Action>("9-there", () => fresh(() => Question(new Query { Text = "请在这里登录，登好我就接着做", Choices = new[] { "好了", "算了" }, At = new Rectangle(s.Width / 2 - 160, s.Height / 2 - 90, 320, 60), Until = () => false }, said))), new KeyValuePair<string, Action>("10-send", () => fresh(() => Question(new Query { Text = "就这样发吗？", Choices = new[] { "发出去", "换一条" }, At = new Rectangle(s.Width / 6, s.Height * 2 / 3, s.Width / 3, 70) }, said))),
                new KeyValuePair<string, Action>("11-trouble", () => fresh(() => Answer6(new Ending { Ok = false, Thought = true, Text = "这个文件被 Excel 占着，改不了名\n- 试过直接改名和复制一份，都写不进去\n- 关掉 Excel 里的「日报.xlsx」就行", Next = "关掉后再改" }))), new KeyValuePair<string, Action>("13-meet", () => fresh(() => { door = new Door(); free = false; sure.Clear(); begun = true; Onward(); })), new KeyValuePair<string, Action>("14-key", () => fresh(() => { door = new Door { Url = "https://gateway.example.com/v1" }; Onward(); })), new KeyValuePair<string, Action>("15-which", () => fresh(() => { door = new Door { Url = "https://gateway.example.com/v1" }; names = new List<string> { "kimi-k3.1-pro", "qwen3.8-max", "deepseek-v4-pro", "qwen3.7-plus", "text-embedding-v4", "qwen3.8-omni-flash" }; Which("deep", null); })), new KeyValuePair<string, Action>("16-wrong", () => fresh(() => { door = new Door { Url = "https://gateway.example.com/v1" }; Wrong("连不上 gateway.example.com：没有按时回答"); })), new KeyValuePair<string, Action>("17-set", () => fresh(() => { door = new Door { Url = "https://gateway.example.com/v1" }; Meet("接的是 " + Host(), new[] { "- 大模型 " + door.Deep, "- 快模型 " + door.Fast }, "url", "换网关就贴新的地址", new[] { "换大模型", "换快模型", "换密钥" }); })),
                new KeyValuePair<string, Action>("18-bell", () => fresh(() => { rung = 1; rings.Add(new Later.Item { At = DateTime.Now, Text = "开会，带上样品" }); Bell9(); })), new KeyValuePair<string, Action>("19-bells", () => fresh(() => { rung = 1; rings.Add(new Later.Item { At = DateTime.Today.AddDays(-1).AddHours(16), Text = "取快递，取件码在短信里" }); rings.Add(new Later.Item { At = DateTime.Now, Text = "交周报", Every = "每周五" }); Bell9(); })),
                new KeyValuePair<string, Action>("12-small", () => fresh(() => Answer6(new Ending { Ok = true, Text = "17 个文件分进了 6 个文件夹", Files = new List<string> { b } }))) };
            bool late = false; t.Tick += delegate { if (n > 0 && !late && all[n - 1].Value != null && (all[n - 1].Key == "9-there" || all[n - 1].Key == "10-send")) { late = true; return; } late = false; if (n > 0) snap(all[n - 1].Key); if (n >= all.Count) { t.Stop(); fresh(() => { }); Application.Exit(); return; } all[n].Value(); if (all[n].Key == "9-there") { var mid = new System.Windows.Forms.Timer { Interval = 260 }; mid.Tick += delegate { mid.Dispose(); snap("9-flight"); }; mid.Start(); } n++; }; t.Start();
        }
    }
}
