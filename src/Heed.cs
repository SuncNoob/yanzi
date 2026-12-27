using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Yanzi
{
    /// <summary>
    /// Being spoken to while it works, and making room. Whatever is said goes into the very next thought. Whoever wants the computer for themselves gets it at once, and the job waits with everything it knows until it may go on.
    /// There is no hour at which a job is over: it goes on for as long as something comes of it, and stops when nothing does any more.
    /// </summary>
    sealed partial class Pilot
    {
        readonly Queue<string> heard8 = new Queue<string>(); readonly List<string> said8 = new List<string>(); readonly ManualResetEventSlim free8 = new ManualResetEventSlim(true), still8 = new ManualResetEventSlim(false);
        volatile bool turned8, ended8, asleep8; volatile CancellationTokenSource cut8; volatile string why8; long looked8, freed8, halted8; bool anew8, carried8, begun9; string before8; int turns8;
        /// <summary>What else was done lately, a line for each, for words that point at something. And the whole record of one of these.</summary>
        public string Recent; public Func<int, string> Recall;
        /// <summary>When they pressed the key that sent it off.</summary>
        public long Pressed;

        /// <summary>They say something more about it while it is being done.</summary>
        public void Heed(string words) { if (string.IsNullOrWhiteSpace(words)) return; lock (heard8) heard8.Enqueue(words.Trim()); Turn8(); }
        /// <summary>It lets go of the computer at once and keeps all it knows. why: what is to be told to the model about the time in between.</summary>
        public void Rest(string why) { if (ended8) return; why8 = why; halted8 = Clock.Ms; still8.Reset(); free8.Reset(); Turn8(); }
        public bool Resting { get { return !free8.IsSet; } }
        /// <summary>Until the hands are really off.</summary>
        public bool Still(int ms) { return ended8 || still8.Wait(ms); }
        public void Resume(string words) { if (!string.IsNullOrWhiteSpace(words)) lock (heard8) heard8.Enqueue(words.Trim()); freed8 = Clock.Ms; turned8 = true; free8.Set(); }
        /// <summary>What was said when it was too late to be part of it. Null when there is nothing.</summary>
        public string Unheard() { lock (heard8) { string all = heard8.Count == 0 ? null : string.Join("，", heard8); heard8.Clear(); return all; } }
        /// <summary>What has been done, in its own words, for the record.</summary>
        public List<string> Story() { try { return past.ToList(); } catch (ArgumentException) { return new List<string>(); } }

        /// <summary>Where its record is.</summary>
        public string Runs { get { return log.Folder; } }
        /// <summary>What it has taken the wish to be.</summary>
        public string Taken8 { get { return meant; } }

        volatile CancellationTokenSource round8;
        /// <summary>For a question to a model whose answer is of no use any more as soon as they say something or take the computer.</summary>
        CancellationToken Here8 { get { var r = round8; if (r == null || r.IsCancellationRequested && !turned8) round8 = r = CancellationTokenSource.CreateLinkedTokenSource(stop.Token); if (turned8) r.Cancel(); return r.Token; } }

        void Turn8() { turned8 = true; var m = mind9; foreach (var c in new[] { cut8, round8, m == null ? null : m.Cut }) if (c != null) try { c.Cancel(); } catch (ObjectDisposedException) { } catch (AggregateException) { } }

        /// <summary>For as long as they want it to. The screen, the list of changes and the clock belong to somebody else meanwhile.</summary>
        void Idle8()
        {
            if (free8.IsSet) return; long t = Clock.Ms; bool theirs = why8 == null, twins = Twins.Wanted; Hand.Release(); eye.Doze = true; var book = Undo.Open; var meter = Meter.Aside(); var open = new HashSet<IntPtr>(Windows.All().Select(w => w.Handle)); log.Add("rests", why8 ?? "", "after", t - halted8); asleep8 = true; still8.Set();
            try { free8.Wait(stop.Token); } catch (OperationCanceledException) { return; }
            asleep8 = false; still8.Reset(); Undo.Open = book; Twins.Wanted = twins; Meter.Again(meter); long back = Clock.Ms; Meter.Add('p', t, back); waited += back - t; eye.Doze = false; body.Again8(theirs, open); for (long w = Clock.Ms; Clock.Ms - w < 600 && eye.Now().At < back; ) Thread.Sleep(5); log.Add("goes on", "", "rested", back - t);
        }

        /// <summary>What it knows about the screen is old: it is looked at again before anything else.</summary>
        void Afresh8(bool screen) { if (screen) screen9 = true; holds9.Clear(); just9.Clear(); opened9 = null; strayed = true; looked8 = Clock.Ms; }

        /// <summary>Rests if it has to, and takes in what has been said. True when either has happened: then what was written before that counts no longer.</summary>
        bool Heeded8()
        {
            if (!turned8 && free8.IsSet) return false; bool any = false; while (!free8.IsSet && !stop.IsCancellationRequested) { string why = why8; Idle8(); if (stop.IsCancellationRequested) return false; any = true; Afresh8(screen9 || !wise || why == null); past.Add(why ?? "（他自己动了一会儿电脑，现在交还给你。先看清楚变了什么，再接着做；他已经做好的不要重做，也不要改回去）"); }
            turned8 = false; lock (heard8) while (heard8.Count > 0) { string w = heard8.Dequeue(); Again9(w); said8.Add(w); past.Add("他插话说：" + w); log.Add("heard", w); Meter.Count("words"); body.Notes.Add("用户说：" + w); if (Body.Hands9(w)) body.Handing = true; any = anew8 = true; meant = null; looked9 = false; first9 = null; dry8 = weight8 = strikes8 = 0; owed9 = parting9 = last9 = false; } return any;
        }
        /// <summary>Whether something was said that nobody has taken in yet.</summary>
        bool Spoken8 { get { lock (heard8) return heard8.Count > 0; } }

        /// <summary>From here on it is thought about, with all that is known by now.</summary>
        Ending Anew8(string goal, long t0, int rounds, int actions)
        {
            if (begun9) { try { decided9.Wait(4000, stop.Token); } catch (OperationCanceledException) { } var m = mind9; if (m != null) try { m.Cut.Cancel(); } catch (ObjectDisposedException) { } }
            if (stocks.Count == 0 && facts9.Count == 0) { Peek9(goal); Words8(Clock.Ms + 2300); } Afresh8(true); wished9 = goal; return Mind9(goal, Put9(Case9(goal, false), false), t0, rounds, actions);
        }

        /// <summary>Their hands come first. True when they have pressed something since the screen was last looked at: what was written about it then is not carried out any more.</summary>
        bool Yield8()
        {
            if (Person.Busy)
            {
                long t = Clock.Ms; int told = 0; while (Person.Busy && !stop.IsCancellationRequested && !turned8) { int now = Person.Taken ? 2 : 1; if (now > told && Clock.Ms - t > 200) { told = now; Say(now == 2 ? "你先用，我等着" : "你在用，我等一下"); } Thread.Sleep(20); }
                Meter.Add('p', t, Clock.Ms); waited += Clock.Ms - t; if (Clock.Ms - t > 1500) log.Add("made way", Person.Told8, "ms", Clock.Ms - t);
            }
            return looked8 > 0 && Person.Struck > looked8;
        }
        /// <summary>Words that point at something that was done or said before.</summary>
        static readonly Regex points8 = new Regex(@"刚才|刚刚|方才|之前|上[次回]|上一?[个份条篇次回]|前面|上面|那[个份张篇些次回几]|第[一二两三四五六七八九十\d]+[个份条篇款家项种本部集]|换[一个种成]|另一?[种个]|别的(?:办法|方式|方法|做法)|不对|不行|不是这|重新|重来|再(?:来|做|找|写|试|给|帮)|继续|接着|回到|同样|照(?:着|这|那)|还是|剩下|其[他它余]几|改(?:成|一下|短|长)");
        const string Hands8 = "（他自己动了一下电脑，画面可能变了，先看一眼再接着做）";
        static readonly HashSet<string> quiet8 = new HashSet<string> { "move", "copy", "rename", "zip", "unzip", "shortcut", "mkdir", "data", "calc", "note" };       // done without the mouse and the keys: nobody has to wait with that

        // ---- how long a job may take: as long as something comes of it ----
        readonly HashSet<string> known8 = new HashSet<string>(); int dry8, weight8, strikes8, told8; Task<bool> astray8;
        static readonly Regex solid8 = new Regex(@"^(?:save|fill|type|get|data|calc|move|copy|rename|delete|zip|unzip|put|cell|image|media|pdf|merge|remind|shrink|hear|restore|select|glean|compose|shortcut|mkdir|print|change|qr|volume|printer|autostart|写好了)"), named8 = new Regex(@"\{[^{}]*\}");
        /// <summary>What the last round has brought: 3 something on the disk or a word of theirs, 2 something that was not known or not done before, 1 only another screen or another draft of its own, 0 nothing at all.</summary>
        int Gained8()
        {
            int best = 0; Stock[] all; lock (stocks) all = stocks.ToArray(); foreach (var s in all) if (known8.Add("s" + s.Shown.Count + "/" + (s.Late ? s.Path + "" : s.Text.Length + "/" + s.Text.GetHashCode()))) best = Math.Max(best, s.Title.EndsWith("稿子", StringComparison.Ordinal) || s.Title.StartsWith("js ", StringComparison.Ordinal) ? 1 : 2);
            for (; told8 < past.Count; told8++) { string x = past[told8]; if (x.Contains(" → 没做成：") || !x.Contains(" → ") && !solid8.IsMatch(x)) continue; if (known8.Add("p" + named8.Replace(x, ""))) best = Math.Max(best, solid8.IsMatch(x) || !wise && x.StartsWith("read", StringComparison.Ordinal) ? 2 : 1); }
            if (body.Scene != null && known8.Add("v" + body.Scene.Mark()) && best == 0) best = 1;
            foreach (var a in asked9) if (known8.Add("a" + a.Key + "\n" + a.Value)) best = 3; if (known8.Add("w" + said8.Count) && said8.Count > 0) best = 3; foreach (var f in Undo.Files()) try { var i = new FileInfo(f); if (known8.Add("f" + f + "|" + (i.Exists ? i.Length + "/" + i.LastWriteTimeUtc.Ticks : ""))) best = 3; } catch (IOException) { } catch (UnauthorizedAccessException) { } return best;
        }
        /// <summary>
        /// How badly it goes: 0 is well, 3 is time for another way, 5 is time to write down what there is, 8 is the end.
        /// Rounds that bring nothing at all are counted. All others may go on for as long as they like, but every now and then somebody reads what was done lately and says whether it still comes nearer, or only goes round in circles.
        /// </summary>
        int Dry8(string goal)
        {
            if (astray8 != null && astray8.IsCompleted) { bool lost = false; try { lost = astray8.Result; } catch (AggregateException) { } astray8 = null; log.Add("astray", lost ? "在原地打转" : "在往前走"); if (lost) { strikes8++; dry8 = Math.Max(dry8, strikes8 == 1 ? 3 : 5); } else { strikes8 = 0; if (dry8 < 5) dry8 = 0; } }
            int g = Gained8(); if (g >= 2 && strikes8 < 2 || g == 3 && dry8 < 5) dry8 = 0; else if (g == 0 || last9) dry8++; weight8 += 4 - g; if (dry8 > 1) log.Add("dry", dry8.ToString(), "gained", g);
            if (weight8 >= 24 && astray8 == null) { weight8 = 0; var lately = past.Skip(Math.Max(0, past.Count - 18)).Select(x => "- " + Yanzi.Scene.Cut(x.Replace("\n", " "), 150)).ToList(); string want = goal + string.Concat(said8.Select(x => "\n他又说：" + x)); astray8 = Task.Run(() => Astray8(want, lately)); } return dry8;
        }
        bool Astray8(string want, List<string> lately)
        {
            var r = brain.Ask(brain.Fast, new[] { Brain.Turn("user", "一个助手在电脑上替人办事。\n要办的事：" + Yanzi.Scene.Cut(want, 1500) + "\n\n它最近做的（从早到晚）：\n" + string.Join("\n", lately) + "\n\n它是还在一项一项往前走（每步都弄到新的东西、处理新的一项，离做完更近），还是在原地打转（反复试同一件事，来回翻同样的东西，或者材料早就够了还在找）？只回两个字：往前 或 打转") }, 6, null, stop.Token); return r.Error == null && r.Text.Contains("打转");
        }
        /// <summary>What is said when it does not get any further by itself.</summary>
        string Stuck8() { string had = Had9(120); return "没有做完，先停在这里" + (why9 == null || jargon9.IsMatch(why9) ? "" : "\n- 卡在：" + Yanzi.Scene.Cut(why9, 120)) + (had.Length > 0 ? "\n- 已经弄到的都留着" : "") + "\n- 说「继续」我就接着做，也可以告诉我换个什么办法"; }
        /// <summary>Only for tests: a run that is given so many seconds and no more.</summary>
        bool Over8(long t0) { return MostSeconds > 0 && Clock.Ms - t0 - waited > MostSeconds * 1000L; }

        /// <summary>
        /// The model did not answer. It is asked again after a pause that gets longer every time: a line that breaks for a minute is no reason to give a job up. True when there is no use in asking.
        /// </summary>
        bool Silent8(Reply r)
        {
            if (silent9++ == 0) mute8 = Clock.Ms; bool refused = r.Status >= 400 && r.Status < 500 && r.Status != 408 && r.Status != 429; if (silent9 >= (refused ? 2 : MostSeconds > 0 ? 3 : 5) && (refused || MostSeconds > 0 || Clock.Ms - mute8 > 600000)) return true; var pause = new[] { 100, 700, 2000, 4000, 8000, 15000, 30000 };
            long t = Clock.Ms; int ms = pause[Math.Min(silent9 - 1, pause.Length - 1)]; if (silent9 > 2) Say("连不上模型，连上就接着做"); while (Clock.Ms - t < ms && !stop.IsCancellationRequested && !turned8) Thread.Sleep(50);
            while (!stop.IsCancellationRequested && !turned8 && MostSeconds == 0 && !Line8()) Thread.Sleep(500); Meter.Add('n', t, Clock.Ms); return false;
        }
        long mute8;
        static bool Line8() { try { return NetworkInterface.GetIsNetworkAvailable(); } catch (NetworkInformationException) { return true; } }

        // ---- taking up what was left ----
        /// <summary>Goes on with a job that another run has left unfinished: all that was known, done and said then is known again.</summary>
        public void Carry(Job j, string words)
        {
            carried8 = true; Earlier = null; var was = j.Pilot; if (was != null)
            {
                Earlier = was.Earlier; before8 = was.before8; Behind = null; Stock[] all; lock (was.stocks) all = was.stocks.ToArray(); Bring8(all, was.Changes); lock (was.stocks) used9.UnionWith(was.used9); asked9.AddRange(was.asked9); facts9.AddRange(was.facts9.Except(facts9)); past.AddRange(was.past); said8.AddRange(was.said8); draft9 = was.draft9; due9 = was.due9; dueto9 = was.dueto9; mused9 = was.mused9; former9 = was.first9; screen9 = was.screen9; foreach (var h in was.shown11) if (Native.IsWindowVisible(h)) shown11.Add(h); foreach (var x in was.offered11) if (Native.IsWindowVisible(x.Value)) offered11[x.Key] = x.Value; if (shown11.Count > 0) posed10 = was.posed10; asked11 = was.asked11; old11 = new HashSet<Stock>(was.old11);
                foreach (var x in was.put9) put9[x.Key] = x.Value; foreach (var x in was.laid9) laid9[x.Key] = x.Value; body.Inherit(was.body); string late = was.Unheard(); if (late != null) said8.Add(late);
            }
            else { body.Follows8 = true; past.AddRange(j.Did); said8.AddRange(j.Words); if (j.Files.Count > 0) facts9.Add("上次已经存下的文件：" + string.Join("、", j.Files.Take(12))); }
            past.Add("（上次做到这里停了" + (string.IsNullOrEmpty(j.Text) ? "" : "：" + Yanzi.Scene.Cut(j.Text.Replace("\n", " "), 400)) + "。现在他要你接着做。先看清楚画面和文件现在是什么样，做好的不要重做，从没做完的地方接下去）"); Afresh8(true); if (!string.IsNullOrWhiteSpace(words)) { said8.Add(words); past.Add("他说：" + words); anew8 = true; } else meant = j.Meant;
        }

        /// <summary>How the thing before this was done, for 换一种方式: which steps, and with what.</summary>
        static string Steps8(IEnumerable<string> did) { var l = did.Where(x => x.Contains(" → ") && !x.Contains(" → 没做成：")).Select(x => Yanzi.Scene.Cut(x.Replace("\n", " "), 150)).ToList(); return l.Count == 0 ? null : string.Join("\n", l.Skip(Math.Max(0, l.Count - 14)).Select(x => "- " + x)); }

        /// <summary>After a job of which only the record is left, as when the program was started anew in between.</summary>
        public void After(Job j)
        {
            if (j.Pilot != null) { After(j.Pilot, j.Wish, j.Ending ?? new Ending { Ok = j.State == Job.Done, Text = j.Text, Next = j.Next, Files = j.Files }); return; }
            body.Follows8 = true; Earlier = "他说：" + j.Wish + string.Concat(j.Words.Select(w => "\n他又说：" + w)) + "\n你答：" + Yanzi.Scene.Cut(j.Text ?? "", 3000) + (j.Next != null ? "\n你还建议：" + j.Next : "") + (j.Files.Count > 0 ? "\n存下的文件：" + string.Join("、", j.Files.Take(8)) : ""); before8 = Steps8(j.Did);
        }
    }

    sealed partial class Body
    {
        static readonly Dictionary<string, DateTime> shelf8 = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);       // what the jobs on this desk have written, and when each file was last written by them
        static readonly Regex another8 = new Regex(@"(?:再|另|还要|还想要)[^，。；]{0,6}?(?:一|两|三|几)(?:份|版|篇|封|套)|另存|(?:别|不要|不用)(?:盖|覆盖|替换)|(?:保留|留着)(?:刚才|上一?|原来|之前|前面)");
        /// <summary>This goes on from an earlier job: 再加一张表 means the file that was made then.</summary>
        public bool Follows8;
        /// <summary>A file one of the jobs on this desk has written and that nobody has touched since.</summary>
        bool Ours8(string path) { DateTime then; if (!Follows8 || another8.IsMatch(Goal ?? "")) return false; lock (shelf8) if (!shelf8.TryGetValue(path, out then)) return false; try { return File.Exists(path) && File.GetLastWriteTimeUtc(path) <= then.AddSeconds(2); } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        /// <summary>at: when they were written, for files of which only the record is left.</summary>
        public static void Shelve8(IEnumerable<string> files, DateTime? at = null) { foreach (var f in files) try { if (File.Exists(f)) lock (shelf8) shelf8[f] = at ?? File.GetLastWriteTimeUtc(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

        /// <summary>What belongs to this job, when it ends: whoever goes on with it later may look at these windows.</summary>
        public void Own8() { Shelve8(made.ToList()); own8.Clear(); foreach (var w in Windows.All()) if (!strangers.Contains(w.Handle)) own8.Add(w.Handle); }
        readonly HashSet<IntPtr> own8 = new HashSet<IntPtr>();

        /// <summary>Goes on where another run has left off: what had a name then has it still.</summary>
        public void Inherit(Body was)
        {
            sheets.Inherit(was.sheets); foreach (var w in was.own8) strangers.Remove(w); foreach (var n in was.Notes) Notes.Add(n); foreach (var f in was.made) made.Add(f); foreach (var f in was.Agreed) Agreed.Add(f); foreach (var f in was.files) if (!files.ContainsKey(f.Key)) files[f.Key] = f.Value; used = was.used; ours9 = was.ours9; Handing = was.Handing;
        }

        /// <summary>The computer was somebody else's for a while. When they have worked on it themselves, the window they left in front is the one to go on with. After another job our own comes back, and what was opened meanwhile is none of our business.</summary>
        public void Again8(bool theirs, HashSet<IntPtr> before)
        {
            if (theirs) { var w = Windows.Describe(Native.GetForegroundWindow()); if (w.Handle != IntPtr.Zero && w.App != "yanzi" && !Windows.Bar(w) && !Windows.Shell(w) && Native.IsWindowVisible(w.Handle)) { strangers.Remove(Root9(w.Handle)); strangers.Remove(w.Handle); ours9 = Root9(w.Handle); used = w.Handle; } return; }
            foreach (var w in Windows.All()) if (!before.Contains(w.Handle)) strangers.Add(w.Handle); IntPtr to = used != IntPtr.Zero && Windows.Shown(used) ? used : ours9; if (to != IntPtr.Zero && Windows.Shown(to)) Windows.Raise(to);
        }
    }

    sealed partial class Sheets
    {
        public void Inherit(Sheets was) { foreach (var x in was.taken) if (!taken.ContainsKey(x.Key)) taken[x.Key] = x.Value; foreach (var x in was.Got) if (!Got.ContainsKey(x.Key)) Got[x.Key] = x.Value; foreach (var x in was.Said) Said.Add(x); }
    }

    /// <summary>Whether a program is still busy with something: it reads, writes or reckons.</summary>
    static class Life
    {
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint how, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr h, out long born, out long gone, out long kernel, out long user);

        /// <summary>A number that gets larger by one for every 64 KB that go in or out and, when reckoning counts as well, for every 50 ms of it.</summary>
        public static long Of(uint pid, bool reckons)
        {
            IntPtr h = pid == 0 ? Native.GetCurrentProcess() : OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return 0;
            try { Native.IOCOUNTERS c; long born, gone, kernel, user, n = 0; if (Native.GetProcessIoCounters(h, out c)) n += (long)((c.read + c.written + c.other) / 65536); if (reckons && GetProcessTimes(h, out born, out gone, out kernel, out user)) n += (kernel + user) / 500000; return n; } finally { if (pid != 0) CloseHandle(h); }
        }
    }
}
