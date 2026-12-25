using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;

namespace Yanzi
{
    /// <summary>
    /// Where the time of a run goes. Whatever takes time is written down with what it was. At the end one line of the log has it all: how long until the first step, the pauses between steps,
    /// and how much of the time was the model, the programs on the screen, the network, the person, and our own waiting.
    /// </summary>
    static class Meter
    {
        struct Bit { public char Kind; public long From, To; public int Thread; }
        sealed class Did { public string Verb; public long From, To; public bool Ok; }

        // m model until its first word, w model writing, c model checking, n network, t reading the screen's elements, f waiting for a frame, j packing a picture, r a program reacting, q our own rest after it, z our own fixed sleep, s sleep between two looks, p the person, h pressing and typing, b work in the background
        static readonly object gate = new object(); static List<Bit> bits = new List<Bit>(); static List<Did> dids = new List<Did>(); static Dictionary<string, int> counts = new Dictionary<string, int>(); static long begun; static Did now;
        [ThreadStatic] static string why;       // what the model is asked for on this thread: a check goes by another name than the work itself

        /// <summary>A run begins. since: when they pressed the key for it, if that is known.</summary>
        public static void Begin(long since = 0) { lock (gate) { bits = new List<Bit>(); dids = new List<Did>(); counts = new Dictionary<string, int>(); seen = new HashSet<string>(); now = null; begun = since > 0 ? since : Clock.Ms; } }
        /// <summary>What has been measured for a job that rests while another one is done. Given back, it goes on from there.</summary>
        public static object Aside() { lock (gate) { if (now != null) { now.To = Clock.Ms; now.Ok = true; dids.Add(now); now = null; } return new object[] { bits, dids, counts, seen, begun }; } }
        public static void Again(object was) { var o = (object[])was; lock (gate) { bits = (List<Bit>)o[0]; dids = (List<Did>)o[1]; counts = (Dictionary<string, int>)o[2]; seen = (HashSet<string>)o[3]; begun = (long)o[4]; now = null; } }

        public static void Add(char kind, long from, long to) { if (to <= from) return; lock (gate) if (bits.Count < 200000) bits.Add(new Bit { Kind = kind, From = from, To = to, Thread = Thread.CurrentThread.ManagedThreadId }); }
        public static void Count(string what, int n = 1) { lock (gate) { int had; counts.TryGetValue(what, out had); counts[what] = had + n; } }
        public static int Counted(string what) { lock (gate) { int n; counts.TryGetValue(what, out n); return n; } }

        /// <summary>What is asked inside of this is a check, not a step of the work.</summary>
        public static T Checking<T>(Func<T> ask) { string was = why; why = "check"; try { return ask(); } finally { why = was; } }
        static HashSet<string> seen = new HashSet<string>();
        /// <summary>A picture goes out to a model. One that says the same as one before in this run was not needed.</summary>
        public static void Shown(string picture) { string k = picture.Length + "|" + picture.GetHashCode(); lock (gate) if (!seen.Add(k)) { int n; counts.TryGetValue("spare pictures", out n); counts["spare pictures"] = n + 1; } }
        public static void Asked(long from, int first, long to, int pictures) { bool check = why == "check"; Count("asks"); if (check) Count("checks"); if (pictures > 0) Count("pictures", pictures); if (check) Add('c', from, to); else { long word = first > 0 ? Math.Min(to, from + first) : to; Add('m', from, word); Add('w', word, to); } }

        public static T In<T>(char kind, Func<T> what) { long t = Clock.Ms; try { return what(); } finally { Add(kind, t, Clock.Ms); } }

        /// <summary>A step begins; what stands inside another step is part of that one.</summary>
        public static bool Step(string verb) { lock (gate) { if (now != null) return false; now = new Did { Verb = verb, From = Clock.Ms }; return true; } }
        public static void Done(bool ok) { lock (gate) { if (now == null) return; now.To = Clock.Ms; now.Ok = ok; dids.Add(now); now = null; } }

        /// <summary>Hands on line after line, and knows how long each one kept the program busy: until the next one is asked for.</summary>
        public static IEnumerable<string> Each(IEnumerable<string> lines, Func<string, string> verb)
        {
            foreach (var l in lines) { string v = verb(l); bool mine = v != null && Step(v); try { yield return l; } finally { if (mine) Done(true); } }
        }

        static long Covered(IEnumerable<Bit> some, long from, long to) { long sum = 0, at = from; foreach (var b in some.Where(x => x.To > from && x.From < to).OrderBy(x => x.From)) { long a = Math.Max(at, b.From), z = Math.Min(to, b.To); if (z > a) { sum += z - a; at = z; } } return sum; }

        /// <summary>What the last so many milliseconds went into, for the line of a step in the log.</summary>
        public static string Of(int ms)
        {
            long to = Clock.Ms, from = to - ms; List<Bit> l; lock (gate) l = bits.Where(x => x.To > from).ToList(); var o = new StringBuilder();
            foreach (var k in "rqzstfjhn") { long n = Covered(l.Where(x => x.Kind == k), from, to); if (n > 4) o.Append(o.Length > 0 ? " " : "").Append(k).Append(n); } return o.ToString();
        }

        static int Point(List<long> l, double at) { if (l.Count == 0) return 0; l.Sort(); return (int)l[Math.Min(l.Count - 1, (int)Math.Ceiling(at * l.Count) - 1 < 0 ? 0 : (int)Math.Ceiling(at * l.Count) - 1)]; }

        /// <summary>The whole run, every millisecond of it given to one thing: what it had to wait for most.</summary>
        public static object[] Told(out string text)
        {
            List<Bit> all; List<Did> did; long from, to = Clock.Ms; lock (gate) { all = bits.ToList(); did = dids.ToList(); if (now != null) did.Add(new Did { Verb = now.Verb, From = now.From, To = to, Ok = true }); from = begun; }
            var edges = new SortedSet<long> { from, to }; foreach (var b in all) { if (b.From > from && b.From < to) edges.Add(b.From); if (b.To > from && b.To < to) edges.Add(b.To); } foreach (var d in did) { if (d.From > from) edges.Add(d.From); if (d.To < to) edges.Add(d.To); }
            var cut = edges.ToArray(); var sums = new Dictionary<char, long>(); var opens = all.OrderBy(b => b.From).ToArray(); int next = 0; var live = new List<Bit>(); int at = 0;
            for (int i = 0; i + 1 < cut.Length; i++)
            {
                long a = cut[i], z = cut[i + 1]; while (next < opens.Length && opens[next].From <= a) live.Add(opens[next++]); live.RemoveAll(b => b.To <= a); while (at < did.Count && did[at].To <= a) at++; bool step = at < did.Count && did[at].From <= a; Func<char, bool> on = k => live.Exists(b => b.Kind == k);
                char what = on('p') ? 'p' : step ? (on('h') ? 'h' : on('r') ? 'r' : on('q') ? 'q' : on('z') ? 'z' : on('n') ? 'n' : on('t') ? 't' : on('f') ? 'f' : on('j') ? 'j' : on('s') ? 's' : on('m') || on('w') ? 'm' : on('c') ? 'c' : 'd') : on('m') || on('w') ? 'm' : on('c') ? 'c' : on('n') ? 'n' : on('b') ? 'b' : on('t') ? 't' : on('f') ? 'f' : on('j') ? 'j' : on('r') ? 'r' : on('q') ? 'q' : on('z') ? 'z' : on('s') ? 's' : 'o';
                long had; sums.TryGetValue(what, out had); sums[what] = had + z - a;
            }
            Func<string, long> of = ks => ks.Sum(k => { long n; return sums.TryGetValue(k, out n) ? n : 0; }); long total = Math.Max(1, to - from); var gaps = new List<long>(); for (int i = 1; i < did.Count; i++) gaps.Add(Math.Max(0, did[i].From - did[i - 1].To)); var good = did.FirstOrDefault(d => d.Ok);
            long first = good == null ? -1 : good.From - from, own = of("qzfjo"), system = of("rs"); int g50 = Point(gaps, 0.5), g95 = Point(gaps, 0.95); int asks = Counted("asks"), pictures = Counted("pictures"), spare = Counted("spare pictures");
            text = string.Format(CultureInfo.InvariantCulture, "{0:0.0} 秒：模型 {1:0.0}，复查 {2:0.0}，程序反应 {3:0.0}，动作 {4:0.0}，读屏 {5:0.0}，网络 {6:0.0}，自己多等 {7:0.0}，等人 {8:0.0}；第一步 {9:0.00}，间隔 {10:0.00}/{11:0.00}；问模型 {12} 次，图 {13} 张（多余 {14}），问人 {15} 次", total / 1000.0, of("m") / 1000.0, of("c") / 1000.0, system / 1000.0, of("hdb") / 1000.0, of("t") / 1000.0, of("n") / 1000.0, own / 1000.0, of("p") / 1000.0, first / 1000.0, g50 / 1000.0, g95 / 1000.0, asks, pictures, spare, Counted("questions"));
            return new object[] { "total", total, "model", of("m"), "check", of("c"), "react", of("r"), "poll", of("s"), "do", of("hdb"), "tree", of("t"), "net", of("n"), "rest", of("q"), "sleep", of("z"), "frame", of("fj"), "idle", of("o"), "person", of("p"), "first", first, "gap50", g50, "gap95", g95, "steps", did.Count, "asks", asks, "checks", Counted("checks"), "pictures", pictures, "spare", spare, "questions", Counted("questions") };
        }
    }

    /// <summary>Sleep between two looks at something that has not happened yet.</summary>
    static class Nap
    {
        /// <summary>Until something is different, at the longest that long.</summary>
        public static void Till(int ms) { Pulse.For(ms); }
        /// <summary>Always that long: two looks that are to be the same need time between them.</summary>
        public static void For(int ms) { long t = Clock.Ms; Thread.Sleep(ms); Meter.Add('s', t, Clock.Ms); }
        public static void Fixed(int ms) { long t = Clock.Ms; Thread.Sleep(ms); Meter.Add('z', t, Clock.Ms); }
    }
}
