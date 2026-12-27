using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Yanzi
{
    /// <summary>
    /// Leads the jobs: one has the computer, the others wait, and none is forgotten. It starts them, lets them rest, and goes on with them.
    /// All of it happens on one thread, the one that `on` leads to. It shows nothing: what is to be seen of it is up to whoever listens.
    /// </summary>
    sealed class Lead
    {
        public readonly Desk Desk; public Brain Brain; public int MostSeconds; public bool Loud; public Func<string, string> AskPerson;
        public Action<Job, string> Say = delegate { }, Taken = delegate { }, Tell = delegate { }; public Action<Job, Ending> Ended = delegate { }; public Func<Job, Pilot, Query, string> Pose; public Func<System.Drawing.Rectangle> Card;
        public readonly List<string> After = new List<string>();       // wishes that can wait until this is done
        readonly Apps apps; readonly Routes ways; readonly Action<Action> on; readonly string folder; Task<Eye> warm;
        public Lead(Desk desk, Apps apps, Routes ways, string folder, Action<Action> on) { Desk = desk; this.apps = apps; this.ways = ways; this.folder = folder; this.on = on; }
        public Job Now { get { return Desk.Now; } }

        /// <summary>They are about to say something: the eye is opened now, so that it need not be waited for afterwards. And closed again when nothing came.</summary>
        public void Ready() { if (warm == null && Now == null) warm = Task.Run(() => new Eye(1280)); }
        public void Unready() { var w = warm; warm = null; if (w != null) w.ContinueWith(t => { if (t.Status == TaskStatus.RanToCompletion) t.Result.Dispose(); }); }
        Eye Open() { var w = warm; warm = null; try { return w == null ? new Eye(1280) : w.Result; } catch (AggregateException) { return new Eye(1280); } }

        /// <summary>Does what was meant. False when that is something for the card: to show a job, to ask what is to be done, or nothing.</summary>
        public bool Do(Desk.Sense s, IntPtr from, Marks marks, string behind, long pressed)
        {
            switch (s.What)
            {
                case Desk.Does.Also: Also(s.Words); return true;
                case Desk.Does.Rest: if (Now == null) return false; Rest(false, s.Words); return true;
                case Desk.Does.Drop: if (s.Job == null) return false; Drop(s.Job); return true;
                case Desk.Does.Aside: if (Now != null) Rest(true, null); if (s.Words.Length == 0) return false; Go(s.Words, null, from, null, behind, pressed); return true;
                case Desk.Does.Resume: Resume(s.Job, s.Words, from, pressed); return true;
                case Desk.Does.Back: if (s.Job.Open) Resume(s.Job, null, from, pressed); else { if (Now != null) Rest(true, null); Go(s.Words, s.Job, from, null, behind, pressed); } return true;
                case Desk.Does.About: Go(s.Words, s.Job, from, marks, behind, pressed); return true;
                case Desk.Does.New: New(s.Words, from, marks, behind, pressed); return true;
            }
            return false;
        }

        /// <summary>Something new. While a job rests, words that do not say so plainly may as well be about that one.</summary>
        void New(string words, IntPtr from, Marks marks, string behind, long pressed)
        {
            var r = Desk.Resting().LastOrDefault(); if (r == null || r.Back || marks != null || Brain == null || Straight.Of(words, apps, (a, b) => true) != null) { Go(words, null, from, marks, behind, pressed); return; }
            Task.Run(() => { int kind = Desk.Sorted(Brain, r, words, 2); on(() => { if (kind == 1 && r.State == Job.Rests && Now == null) Resume(r, words, from, pressed); else { if (Now != null) Rest(true, null); Go(words, null, from, marks, behind, pressed); } }); });
        }

        /// <summary>More words while something is being done. What is plainly about that goes to it at once.</summary>
        void Also(string words)
        {
            var j = Now; if (j == null) { Go(words, null, IntPtr.Zero, null, null, 0); return; } if (Desk.Plainly(words, j)) { Add(j, words); return; }
            var quick = Straight.Of(words, apps, (a, b) => true); if (quick != null && quick.Answers) { try { string said = string.Join("，", quick.Pieces.Select(p => p.Do())), had = j.Aside8; j.Passing = had == null ? said : had + "，" + said; j.Passed = Clock.Ms; Say(j, said); return; } catch (Miss) { } }       // 现在几点: that is said in passing
            Task.Run(() => { int kind = Desk.Sorted(Brain, j, words, 1); on(() =>
            {
                if (Now != j) { if (kind == 1 && j.State == Job.Rests) { j.Held = Joined(j.Held, words); return; } if (Now == null) Go(words, kind == 1 ? j : null, IntPtr.Zero, null, null, 0); else After.Add(words); return; }       // it was over before that was clear
                if (kind == 1) Add(j, words); else if (kind == 2) { Rest(true, null); Go(words, null, IntPtr.Zero, null, null, 0); } else { After.Add(words); Say(j, "记下了，做完这个就做"); }
            }); });
        }
        void Add(Job j, string words) { Desk.Said(j, words); j.Pilot.Heed(words); }
        static string Joined(string a, string b) { a = (a ?? "").Trim(); b = (b ?? "").Trim(); return a.Length == 0 ? b.Length == 0 ? null : b : b.Length == 0 ? a : a + "。" + b; }

        /// <summary>Lets go of the computer and keeps everything. back: until something else has been done, then it goes on by itself.</summary>
        public void Rest(bool back, string words)
        {
            var j = Now; if (j == null) return; j.Held = Joined(j.Held, words); j.Pilot.Rest(back ? "（他让你先去办了另一件事，现在回来接着做。屏幕上可能换了窗口，先看清楚，再从停下的地方接着往下做）" : null); Desk.Rest(j, back);
        }

        public void Drop(Job j) { bool now = Now == j; Desk.Drop(j); if (j.Pilot != null) j.Pilot.Stop(); if (!now) Next(); }

        /// <summary>Goes on with a job that rests, or was left unfinished. words: what they have added.</summary>
        public void Resume(Job j, string words, IntPtr from, long pressed)
        {
            var now = Now; if (now == j) { if (!string.IsNullOrWhiteSpace(words)) Add(j, words); return; } if (now != null) Rest(true, null); string all = Joined(j.Held, words); j.Held = null; if (all != null) Desk.Said(j, all);
            if (j.State != Job.Rests || j.Pilot == null) { Launch(j, true, null, all, from, null, null, pressed); return; }
            Unready(); var p = j.Pilot; Desk.Start(j); Say(j, "接着做"); Task.Run(() => { if (now != null) now.Pilot.Still(3000); Front(from); Person.Forget(); p.Resume(all); });
        }

        /// <summary>Starts a wish. about: the job that it follows from.</summary>
        public void Go(string goal, Job about, IntPtr from, Marks marks, string behind, long pressed) { Launch(new Job { Wish = goal }, false, about, null, from, marks, behind, pressed); }

        void Launch(Job j, bool carry, Job about, string words, IntPtr from, Marks marks, string behind, long pressed)
        {
            long seen = Clock.Ms; var others = Desk.Resting().Where(x => x != j && x.Pilot != null).Select(x => x.Pilot).ToList(); var own = Open(); var reader = new Reader(); var body = new Body(own, reader, apps); body.Welcome(from); var log = new Log(Path.Combine(folder, "runs"), Loud); var old = j.Book; if (pressed > 0) log.Add("seen", "", "ms", seen - pressed);       // by now the bird has said that it was heard
            var p = new Pilot(own, reader, body, Brain, log) { MostSeconds = MostSeconds, Ways = about != null || carry ? null : ways, Onward = carry && old != null, Pressed = pressed, Marks = marks, Behind = behind, Recent = Desk.Brief(about ?? j), Recall = Desk.Record, AskPerson = AskPerson };
            if (carry) p.Carry(j, words); else if (about != null) p.After(about); j.Pilot = p; j.Eye = own; Desk.Start(j);
            p.Say = w => on(() => { if (Now == j) Say(j, w); }); p.Taken = w => on(() => { j.Meant = w; if (Now == j) Taken(j, w); }); p.Tell = l => on(() => { if (Now == j) Tell(j, l); }); if (Pose != null) p.Pose = q => Pose(j, p, q); p.Card = Card; string goal = j.Wish;
            Task.Run(() =>
            {
                Ending e = null; try { foreach (var o in others) o.Still(3000); if (carry && old != null) Undo.Open = old; Front(from); Person.Forget(); e = p.Run(goal); }
                catch (Exception) { on(() => Over(j, p, new Ending { Ok = false, Text = "没有做完：程序自己出了意外" })); throw; } finally { own.Dispose(); log.Dispose(); }
                on(() => Over(j, p, e)); if (e.Ok && !e.Thought && !e.Straight) p.Learn(goal, e.Seconds);
            });
        }

        /// <summary>The window they came from is in front again, before anything is done in it.</summary>
        static void Front(IntPtr window) { if (window == IntPtr.Zero) return; Windows.Raise(window); for (long t = Clock.Ms; Native.GetForegroundWindow() != window && Clock.Ms - t < 100; ) Thread.Sleep(5); }

        void Over(Job j, Pilot p, Ending e)
        {
            j.Book = p.Changes ?? j.Book; j.Eye = null; bool dropped = j.State == Job.Dropped; string late = dropped ? null : p.Unheard(); if (dropped) { e.Ok = false; e.Text = "停下了"; j.Ending = e; Desk.Left(j); } else Desk.End(j, e);
            if (late != null && Now == null) { Ended(j, e); Go(late, j, IntPtr.Zero, null, null, 0); return; } Ended(j, e); Next();
        }

        /// <summary>What has been waiting goes on, when nothing else has the computer.</summary>
        public void Next()
        {
            if (Now != null) return; var w = Desk.Waiting(); if (w != null) { Resume(w, null, IntPtr.Zero, 0); return; } if (After.Count == 0 || Desk.Resting().Count > 0) return; string g = After[0]; After.RemoveAt(0); Go(g, null, IntPtr.Zero, null, null, 0);
        }

        /// <summary>The program is left: what was being done is written down as it stands.</summary>
        public void Leave() { Unready(); foreach (var j in Desk.Resting().Concat(Now == null ? new Job[0] : new[] { Now })) if (j.Pilot != null) j.Pilot.Stop(); Desk.Keep(true); }
    }
}
