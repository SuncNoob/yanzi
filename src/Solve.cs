using System;
using System.Collections.Generic;
using System.Linq;

namespace Yanzi
{
    /// <summary>So many in a row, with or without the pieces falling down: noughts and crosses, five in a row, four in a row. 1 is ours, 2 the other side.</summary>
    sealed class InRow
    {
        readonly int rows, cols, k; readonly bool falls; readonly int[][] lines, through; readonly int[] b, ours, theirs; readonly long[] worth; long score; long until; bool late; const long Won = 1000000000;
        public InRow(int rows, int cols, int k, bool falls, int[] board)
        {
            this.rows = rows; this.cols = cols; this.k = k; this.falls = falls; var l = new List<int[]>(); foreach (var d in new[] { new[] { 0, 1 }, new[] { 1, 0 }, new[] { 1, 1 }, new[] { 1, -1 } }) for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++) { int er = r + d[0] * (k - 1), ec = c + d[1] * (k - 1); if (er < 0 || er >= rows || ec < 0 || ec >= cols) continue; l.Add(Enumerable.Range(0, k).Select(n => (r + d[0] * n) * cols + c + d[1] * n).ToArray()); }
            lines = l.ToArray(); through = Enumerable.Range(0, rows * cols).Select(i => Enumerable.Range(0, lines.Length).Where(n => lines[n].Contains(i)).ToArray()).ToArray(); b = new int[rows * cols]; ours = new int[lines.Length]; theirs = new int[lines.Length]; worth = new long[k + 1]; worth[1] = 1; for (int n = 2; n < k; n++) worth[n] = worth[n - 1] * 11; worth[k] = Won; for (int i = 0; i < b.Length; i++) if (board[i] != 0) Put(i, board[i]);
        }
        long Of(int n) { return ours[n] > 0 && theirs[n] > 0 ? 0 : ours[n] > 0 ? worth[ours[n]] : theirs[n] > 0 ? -worth[theirs[n]] : 0; }
        void Put(int i, int who) { b[i] = who; foreach (int n in through[i]) { score -= Of(n); if (who == 1) ours[n]++; else theirs[n]++; score += Of(n); } }
        void Take(int i) { int who = b[i]; b[i] = 0; foreach (int n in through[i]) { score -= Of(n); if (who == 1) ours[n]--; else theirs[n]--; score += Of(n); } }
        bool Wins(int i, int who) { foreach (int n in through[i]) if (who == 1 ? theirs[n] == 0 && ours[n] == k - 1 : ours[n] == 0 && theirs[n] == k - 1) return true; return false; }
        /// <summary>Whose row is full: 1, 2, or 0. where: the cells of it.</summary>
        public int Winner(out int[] where) { for (int n = 0; n < lines.Length; n++) if (ours[n] == k || theirs[n] == k) { where = lines[n]; return ours[n] == k ? 1 : 2; } where = null; return 0; }
        public bool Full { get { return b.All(x => x != 0); } }

        /// <summary>The cells that can be played, the promising ones first.</summary>
        List<int> Moves(int who, int most)
        {
            var o = new List<int>(); if (falls) { for (int c = 0; c < cols; c++) for (int r = rows - 1; r >= 0; r--) if (b[r * cols + c] == 0) { o.Add(r * cols + c); break; } }
            else if (b.Length <= 36) { for (int i = 0; i < b.Length; i++) if (b[i] == 0) o.Add(i); }
            else { for (int i = 0; i < b.Length; i++) { if (b[i] != 0) continue; int r = i / cols, c = i % cols; bool near = false; for (int y = Math.Max(0, r - 2); y <= Math.Min(rows - 1, r + 2) && !near; y++) for (int x = Math.Max(0, c - 2); x <= Math.Min(cols - 1, c + 2); x++) if (b[y * cols + x] != 0) { near = true; break; } if (near) o.Add(i); } if (o.Count == 0) o.Add(rows / 2 * cols + cols / 2); }
            return o.Select(i => new KeyValuePair<long, int>(Pull(i, who), i)).OrderByDescending(x => x.Key).Take(most).Select(x => x.Value).ToList();
        }
        long Pull(int i, int who) { long v = -(Math.Abs(i / cols * 2 - rows + 1) + Math.Abs(i % cols * 2 - cols + 1)); foreach (int n in through[i]) { int a = who == 1 ? ours[n] : theirs[n], z = who == 1 ? theirs[n] : ours[n]; if (z == 0) v += worth[Math.Min(k, a + 1)] * 3; if (a == 0 && z > 0) v += worth[Math.Min(k, z + 1)] * 2; } return v; }

        long Deep(int depth, long low, long high, int who, int last, int most)
        {
            if (Clock.Ms > until) { late = true; return 0; } if (depth == 0) return who == 1 ? score : -score; var all = Moves(who, most); if (all.Count == 0) return 0; if (all.Any(i => Wins(i, who))) return Won + depth; long best = long.MinValue / 2; foreach (int i in all) { Put(i, who); long v = -Deep(depth - 1, -high, -low, 3 - who, i, most); Take(i); if (late) return 0; if (v > best) best = v; if (v > low) low = v; if (low >= high) break; } return best;
        }

        /// <summary>The move for one side, and in a few words why. soft: plays along instead of playing to win.</summary>
        public int Best(int who, int ms, bool soft, out string why)
        {
            why = ""; until = Clock.Ms + ms; late = false; var all = Moves(who, b.Length <= 49 ? 49 : 14); if (all.Count == 0) return -1; foreach (int i in all) if (Wins(i, who)) { why = "这里就连成 " + k + " 个了"; return i; } var must = all.Where(i => Wins(i, 3 - who)).ToList(); if (must.Count > 0) { why = must.Count > 1 ? "对面两头都能连上，只能先堵一头" : "不堵这里，对面下一步就连成了"; return must[0]; }
            int pick = all[0]; var order = all; if (soft) { var some = new List<KeyValuePair<long, int>>(); foreach (int i in all) { Put(i, who); some.Add(new KeyValuePair<long, int>(who == 1 ? score : -score, i)); Take(i); } var top = some.OrderByDescending(x => x.Key).Take(Math.Min(4, Math.Max(1, some.Count / 2))).ToList(); pick = top[new Random().Next(top.Count)].Value; }
            else for (int depth = 1; depth <= (b.Length <= 9 ? 9 : 16); depth++)
                {
                    long best = long.MinValue / 2, low = long.MinValue / 2; int one = -1; var got = new List<KeyValuePair<long, int>>(); foreach (int i in order) { Put(i, who); long v = -Deep(depth - 1, long.MinValue / 2, -low, 3 - who, i, b.Length <= 49 ? 49 : depth > 3 ? 10 : 14); Take(i); if (late) break; got.Add(new KeyValuePair<long, int>(v, i)); if (v > best) { best = v; one = i; } if (v > low) low = v; } if (one >= 0 && (!late || got.Count > 1 && one != order[0])) pick = one; if (late || best > Won / 2 || best < -Won / 2 && depth > 4) break; order = got.OrderByDescending(x => x.Key).Select(x => x.Value).ToList();
                }
            why = Why(pick, who); return pick;
        }
        string Why(int i, int who)
        {
            int[] me = who == 1 ? ours : theirs, other = who == 1 ? theirs : ours; int near = through[i].Count(n => other[n] == 0 && me[n] == k - 2), held = through[i].Count(n => me[n] == 0 && other[n] == k - 2), wide = through[i].Count(n => me[n] == 0 && other[n] == k - 3 && k > 3); Put(i, who); var next = Moves(3 - who, 99).Count == 0 ? 0 : Enumerable.Range(0, b.Length).Count(x => b[x] == 0 && (!falls || x + cols >= b.Length || b[x + cols] != 0) && Wins(x, who)); Take(i);
            if (next >= 2) return "走完两头都能连，对面堵不过来"; if (held >= 2) return "对面快要成了，先压住"; if (near > 0) return "逼对面来堵"; if (held > 0) return "先断掉对面这条线"; if (b.All(x => x == 0) || Math.Abs(i / cols * 2 - rows + 1) <= 1 && Math.Abs(i % cols * 2 - cols + 1) <= 1) return "占住中间，四面都能连"; return wide > 0 ? "顺手挡一下对面" : "往自己的连线上靠";
        }
    }

    /// <summary>Reversi. 1 is ours.</summary>
    static class Turning
    {
        static readonly int[] weight = Weights(); static int[] Weights() { var q = new[] { 120, -20, 20, 5, -20, -40, -5, -5, 20, -5, 15, 3, 5, -5, 3, 3 }; var o = new int[64]; for (int r = 0; r < 8; r++) for (int c = 0; c < 8; c++) o[r * 8 + c] = q[Math.Min(r, 7 - r) * 4 + Math.Min(c, 7 - c)]; return o; }
        internal static List<int> Flips(int[] b, int i, int who) { var o = new List<int>(); if (b[i] != 0) return o; int r = i / 8, c = i % 8; for (int dr = -1; dr <= 1; dr++) for (int dc = -1; dc <= 1; dc++) { if (dr == 0 && dc == 0) continue; int y = r + dr, x = c + dc, n = 0; while (y >= 0 && y < 8 && x >= 0 && x < 8 && b[y * 8 + x] == 3 - who) { y += dr; x += dc; n++; } if (n == 0 || y < 0 || y > 7 || x < 0 || x > 7 || b[y * 8 + x] != who) continue; for (int k = 1; k <= n; k++) o.Add((r + dr * k) * 8 + c + dc * k); } return o; }
        internal static List<int> Moves(int[] b, int who) { return Enumerable.Range(0, 64).Where(i => b[i] == 0 && Flips(b, i, who).Count > 0).OrderByDescending(i => weight[i]).ToList(); }
        internal static int[] Play(int[] b, int i, int who) { var o = (int[])b.Clone(); foreach (int f in Flips(b, i, who)) o[f] = who; o[i] = who; return o; }
        static long until; static bool late;
        static int Deep(int[] b, int depth, int low, int high, int who, bool passed)
        {
            if (Clock.Ms > until) { late = true; return 0; } var all = Moves(b, who); if (all.Count == 0) { if (passed) { int d = b.Count(x => x == who) - b.Count(x => x == 3 - who); return d * 1000; } return -Deep(b, depth, -high, -low, 3 - who, true); } if (depth <= 0) { int v = 0; for (int i = 0; i < 64; i++) if (b[i] != 0) v += b[i] == who ? weight[i] : -weight[i]; return v + 9 * (all.Count - Moves(b, 3 - who).Count); }
            int best = int.MinValue / 2; foreach (int i in all) { int v = -Deep(Play(b, i, who), depth - 1, -high, -low, 3 - who, false); if (late) return 0; if (v > best) best = v; if (v > low) low = v; if (low >= high) break; } return best;
        }
        public static int Best(int[] b, int who, int ms, bool soft, out string why)
        {
            why = ""; var all = Moves(b, who); if (all.Count == 0) return -1; int pick = all[0]; if (soft) pick = all[new Random().Next(Math.Min(3, all.Count))]; else { until = Clock.Ms + ms; late = false; int left = b.Count(x => x == 0); for (int depth = 1; depth <= left; depth++) { int low = int.MinValue / 2, one = -1; foreach (int i in all) { int v = -Deep(Play(b, i, who), depth - 1, int.MinValue / 2, -low, 3 - who, false); if (late) break; if (v > low) { low = v; one = i; } } if (late) break; pick = one; } }
            int r = pick / 8, c = pick % 8; int then = Moves(Play(b, pick, who), 3 - who).Count; why = (r == 0 || r == 7) && (c == 0 || c == 7) ? "角上的子再也翻不回去" : then == 0 ? "走完对面没有地方可下" : then <= 3 ? "走完对面只剩 " + then + " 个地方能下" : r == 0 || r == 7 || c == 0 || c == 7 ? "占住边，不容易被翻" : "少翻几个，把好位置留着"; return pick;
        }
    }

    /// <summary>2048. A board holds the numbers themselves, 0 for nothing. The ways are up, right, down, left.</summary>
    static class Merging
    {
        internal static readonly string[] Ways = { "上", "右", "下", "左" };
        /// <summary>One push. made: the largest number that has come together.</summary>
        internal static int[] Push(int[] b, int n, int way, out int made)
        {
            made = 0; var o = new int[n * n]; for (int l = 0; l < n; l++) { int at = 0, held = 0; for (int k = 0; k < n; k++) { int i = way == 0 ? k * n + l : way == 2 ? (n - 1 - k) * n + l : way == 3 ? l * n + k : l * n + n - 1 - k; int v = b[i]; if (v == 0) continue; if (held == v) { Set(o, n, way, l, at++, v * 2); made = Math.Max(made, v * 2); held = 0; } else { if (held != 0) Set(o, n, way, l, at++, held); held = v; } } if (held != 0) Set(o, n, way, l, at, held); } return o;
        }
        static void Set(int[] o, int n, int way, int l, int k, int v) { o[way == 0 ? k * n + l : way == 2 ? (n - 1 - k) * n + l : way == 3 ? l * n + k : l * n + n - 1 - k] = v; }
        internal static bool Same(int[] a, int[] b) { for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
        // A line of four is one number of sixteen bits: what it is worth and what it becomes when it is pushed is reckoned once.
        static float[] worth; static ushort[] left, right; static readonly object door = new object();
        static void Ready()
        {
            lock (door)
            {
                if (worth != null) return; var w = new float[65536]; left = new ushort[65536]; right = new ushort[65536]; var p4 = Enumerable.Range(0, 16).Select(i => Math.Pow(i, 4)).ToArray(); var p3 = Enumerable.Range(0, 16).Select(i => Math.Pow(i, 3.5)).ToArray(); for (int r = 0; r < 65536; r++)
                {
                    var c = new[] { r & 15, r >> 4 & 15, r >> 8 & 15, r >> 12 }; double sum = 0, up = 0, down = 0; int empty = 0, merge = 0, was = 0, run = 0; foreach (int x in c) { sum += p3[x]; if (x == 0) empty++; else { if (x == was) run++; else if (run > 0) { merge += 1 + run; run = 0; } was = x; } } if (run > 0) merge += 1 + run; for (int i = 1; i < 4; i++) if (c[i - 1] > c[i]) down += p4[c[i - 1]] - p4[c[i]]; else up += p4[c[i]] - p4[c[i - 1]]; w[r] = (float)(200000 + 270 * empty + 700 * merge - 47 * Math.Min(up, down) - 11 * sum);
                    var o = new int[4]; int at = 0, held = 0; foreach (int x in c) { if (x == 0) continue; if (held == x && x < 15) { o[at++] = x + 1; held = 0; } else { if (held != 0) o[at++] = held; held = x; } } if (held != 0) o[at] = held; left[r] = (ushort)(o[0] | o[1] << 4 | o[2] << 8 | o[3] << 12);
                }
                for (int r = 0; r < 65536; r++) right[Turned(r)] = (ushort)Turned(left[r]); worth = w;
            }
        }
        static int Turned(int r) { return (r & 15) << 12 | (r >> 4 & 15) << 8 | (r >> 8 & 15) << 4 | r >> 12; }
        static ulong Flip(ulong b) { ulong o = 0; for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) o |= (b >> (r * 16 + c * 4) & 15) << (c * 16 + r * 4); return o; }
        static ulong Slide(ulong b, ushort[] way) { return way[b & 65535] | (ulong)way[b >> 16 & 65535] << 16 | (ulong)way[b >> 32 & 65535] << 32 | (ulong)way[b >> 48] << 48; }
        static float Lines(ulong b) { return worth[b & 65535] + worth[b >> 16 & 65535] + worth[b >> 32 & 65535] + worth[b >> 48]; }
        static ulong Go(ulong b, int way) { return way == 3 ? Slide(b, left) : way == 1 ? Slide(b, right) : Flip(Slide(Flip(b), way == 0 ? left : right)); }
        sealed class Search { public long Until; public bool Late; public int Seen; public Dictionary<ulong, float> Known = new Dictionary<ulong, float>(); }
        static float Move(ulong b, int depth, float chance, Search s) { float best = 0; for (int w = 0; w < 4; w++) { ulong o = Go(b, w); if (o != b) best = Math.Max(best, Turn(o, depth - 1, chance, s)); } return best; }
        static float Turn(ulong b, int depth, float chance, Search s)
        {
            if (depth <= 0 || chance < 0.0004f) return Lines(b) + Lines(Flip(b)); if ((++s.Seen & 255) == 0 && Clock.Ms > s.Until) s.Late = true; if (s.Late) return 0; float known; ulong key = b * 31 + (ulong)depth; if (s.Known.TryGetValue(key, out known)) return known; int free = 0; for (int i = 0; i < 64; i += 4) if ((b >> i & 15) == 0) free++; if (free == 0) return Lines(b) + Lines(Flip(b)); float sum = 0, each = chance / free; for (int i = 0; i < 64; i += 4) if ((b >> i & 15) == 0) sum += 0.9f * Move(b | 1ul << i, depth, each * 0.9f, s) + 0.1f * Move(b | 2ul << i, depth, each * 0.1f, s); sum /= free; s.Known[key] = sum; return sum;
        }
        /// <summary>The way to push, or -1 when nothing moves any more.</summary>
        public static int Best(int[] b, int n, int ms, out string why)
        {
            why = ""; int best = -1; if (n == 4) { Ready(); ulong a = 0; for (int i = 0; i < 16; i++) { int e = 0; for (int v = b[i]; v > 1; v >>= 1) e++; a |= (ulong)Math.Min(15, e) << (i * 4); } var s = new Search { Until = Clock.Ms + ms }; for (int depth = 1; depth <= 7; depth++) { s.Known.Clear(); float top = -1; int one = -1; for (int w = 0; w < 4 && !s.Late; w++) { ulong o = Go(a, w); if (o == a) continue; float v = Turn(o, depth, 1, s); if (v > top) { top = v; one = w; } } if (s.Late || one < 0) break; best = one; } }
            if (best < 0) { double top = -1; for (int w = 0; w < 4; w++) { int made; var o = Push(b, n, w, out made); if (Same(o, b)) continue; double v = made + o.Count(x => x == 0) * 40 + (w == 3 || w == 2 ? 5 : 0); if (v > top) { top = v; best = w; } } } if (best < 0) return -1; int m; Push(b, n, best, out m); int most = b.Max(); why = m >= 32 || m > 0 && m >= most ? "往" + Ways[best] + "能并出 " + m : m > 0 ? "往" + Ways[best] + "，顺手并掉两个 " + m / 2 : "往" + Ways[best] + "，把大的 " + most + " 稳在边上"; return best;
        }
    }

    /// <summary>Minesweeper. -1 is a cell that is still shut, -2 a flag, 0 to 8 what an open one says.</summary>
    static class Mines
    {
        internal sealed class Says { public List<int> Safe = new List<int>(), Bad = new List<int>(); public Dictionary<int, int> From = new Dictionary<int, int>(); public int Guess = -1; public double Risk = 1; }       // From: the number that proves it
        static IEnumerable<int> Round(int i, int rows, int cols) { int r = i / cols, c = i % cols; for (int y = Math.Max(0, r - 1); y <= Math.Min(rows - 1, r + 1); y++) for (int x = Math.Max(0, c - 1); x <= Math.Min(cols - 1, c + 1); x++) if (y != r || x != c) yield return y * cols + x; }
        sealed class Rule { public HashSet<int> Of; public int Many, At; }
        public static Says Read(int[] b, int rows, int cols, double thick = 0.17)
        {
            var o = new Says(); var rules = new List<Rule>(); for (int i = 0; i < b.Length; i++) if (b[i] > 0) { var shut = Round(i, rows, cols).Where(x => b[x] < 0).ToList(); if (shut.Count > 0) rules.Add(new Rule { Of = new HashSet<int>(shut), Many = b[i], At = i }); } var bad = new HashSet<int>(); var safe = new HashSet<int>(); Action<int, int> isbad = (x, at) => { if (bad.Add(x)) o.From[x] = at; }, issafe = (x, at) => { if (safe.Add(x)) o.From[x] = at; };
            for (bool more = true; more; )
            {
                more = false; foreach (var r in rules) { int was = r.Of.Count; foreach (int x in r.Of.ToList()) if (bad.Contains(x)) { r.Of.Remove(x); r.Many--; } else if (safe.Contains(x)) r.Of.Remove(x); if (r.Of.Count == 0) continue; if (r.Many <= 0) { foreach (int x in r.Of.ToList()) issafe(x, r.At); more = true; } else if (r.Many == r.Of.Count) { foreach (int x in r.Of.ToList()) isbad(x, r.At); more = true; } } rules.RemoveAll(r => r.Of.Count == 0); if (more) continue;
                var fresh = new List<Rule>(); foreach (var a in rules) foreach (var z in rules) if (a != z && a.Of.Count < z.Of.Count && a.Of.IsSubsetOf(z.Of)) { var d = new HashSet<int>(z.Of.Except(a.Of)); int n = z.Many - a.Many; if (n == 0) { foreach (int x in d) if (safe.Add(x)) { o.From[x] = -1; more = true; } } else if (n == d.Count) { foreach (int x in d) if (bad.Add(x)) { o.From[x] = -1; more = true; } } else if (rules.Count + fresh.Count < 400 && !rules.Concat(fresh).Any(q => q.Of.SetEquals(d))) fresh.Add(new Rule { Of = d, Many = n, At = -1 }); } if (!more && fresh.Count > 0) { rules.AddRange(fresh); more = true; }
            }
            if (safe.Count == 0)
            {
                var risk = new Dictionary<int, double>(); var left = rules.ToList(); double odds = thick / (1 - thick); while (left.Count > 0)
                {
                    var group = new List<Rule> { left[0] }; left.RemoveAt(0); var cells = new HashSet<int>(group[0].Of); for (bool more = true; more; ) { more = false; foreach (var r in left.ToList()) if (r.Of.Overlaps(cells)) { group.Add(r); left.Remove(r); cells.UnionWith(r.Of); more = true; } } var l = cells.OrderBy(x => x).ToList(); if (l.Count > 26) { foreach (int x in l) risk[x] = group.Where(r => r.Of.Contains(x)).Max(r => r.Many / (double)r.Of.Count); continue; }
                    var on = new double[l.Count]; double whole = 0; var is1 = new bool[l.Count]; var mine = group.Select(r => l.Select((x, n) => r.Of.Contains(x) ? n : -1).Where(n => n >= 0).ToArray()).ToArray(); int seen = 0; Action<int, double> go = null; go = (at, w) => { if (seen > 400000) return; seen++; for (int g = 0; g < group.Count; g++) { int have = 0, open = 0; foreach (int n in mine[g]) if (n < at) { if (is1[n]) have++; } else open++; if (have > group[g].Many || have + open < group[g].Many) return; } if (at == l.Count) { whole += w; for (int n = 0; n < l.Count; n++) if (is1[n]) on[n] += w; return; } is1[at] = false; go(at + 1, w); is1[at] = true; go(at + 1, w * odds); is1[at] = false; }; go(0, 1);
                    if (whole > 0) for (int n = 0; n < l.Count; n++) { risk[l[n]] = on[n] / whole; if (on[n] == 0) { safe.Add(l[n]); o.From[l[n]] = -1; } else if (on[n] >= whole * 0.999999) bad.Add(l[n]); }
                }
                if (safe.Count == 0) { foreach (int i in Enumerable.Range(0, b.Length)) { if (b[i] != -1 || bad.Contains(i)) continue; double r; if (!risk.TryGetValue(i, out r)) r = thick; if (r < o.Risk - 1e-9) { o.Risk = r; o.Guess = i; } } }
            }
            o.Safe = safe.Where(x => b[x] == -1).ToList(); o.Bad = bad.ToList(); return o;
        }
    }

    /// <summary>Sudoku of any usual size. 0 is an empty cell.</summary>
    static class Nine
    {
        static void Shape(int n, out int h, out int w) { h = n == 9 ? 3 : n == 4 ? 2 : n == 6 ? 2 : n == 16 ? 4 : 1; w = n / h; }
        internal static IEnumerable<int> Peers(int i, int n) { int h, w; Shape(n, out h, out w); int r = i / n, c = i % n; for (int k = 0; k < n; k++) { if (k != c) yield return r * n + k; if (k != r) yield return k * n + c; } int y0 = r / h * h, x0 = c / w * w; for (int y = y0; y < y0 + h; y++) for (int x = x0; x < x0 + w; x++) if (y != r && x != c) yield return y * n + x; }
        static int Can(int[] b, int i, int n) { int m = (1 << (n + 1)) - 2; foreach (int p in Peers(i, n)) m &= ~(1 << b[p]); return m; }
        static int Bits(int m) { int c = 0; while (m != 0) { m &= m - 1; c++; } return c; } static int Low(int m) { int i = 0; while ((m & 1) == 0) { m >>= 1; i++; } return i; }
        /// <summary>Two cells that cannot both be right, or null.</summary>
        public static int[] Clash(int[] b, int n) { for (int i = 0; i < b.Length; i++) if (b[i] != 0) foreach (int p in Peers(i, n)) if (p > i && b[p] == b[i]) return new[] { i, p }; return null; }
        /// <summary>The whole answer, or null. many: how many answers there are, at most two are looked for.</summary>
        public static int[] Whole(int[] given, int n, out int many) { var b = (int[])given.Clone(); int[] found = null; int count = 0, tries = 0; Func<bool> go = null; go = () => { if (++tries > 300000) return true; int best = -1, least = 99, can = 0; for (int i = 0; i < b.Length; i++) if (b[i] == 0) { int m = Can(b, i, n), c = Bits(m); if (c < least) { least = c; best = i; can = m; if (c <= 1) break; } } if (best < 0) { if (found == null) found = (int[])b.Clone(); return ++count >= 2; } while (can != 0) { int v = Low(can); can &= can - 1; b[best] = v; if (go()) return true; b[best] = 0; } return false; }; if (Clash(b, n) != null) { many = 0; return null; } go(); many = count; return found; }
        /// <summary>The next cell that can be filled, the way a person would find it, and why.</summary>
        public static int Next(int[] b, int n, out int value, out string why)
        {
            int h, w; Shape(n, out h, out w); value = 0; why = ""; int many = 0, free = b.Count(x => x == 0); if (free == 0) return -1; var can = Enumerable.Range(0, b.Length).Select(i => b[i] == 0 ? Can(b, i, n) : 0).ToArray(); var units = new List<KeyValuePair<string, int[]>>(); for (int k = 0; k < n; k++) { int q = k; units.Add(new KeyValuePair<string, int[]>("这一宫", Enumerable.Range(0, n).Select(z => (q / (n / w) * h + z / w) * n + q % (n / w) * w + z % w).ToArray())); units.Add(new KeyValuePair<string, int[]>("第 " + (k + 1) + " 行", Enumerable.Range(0, n).Select(z => q * n + z).ToArray())); units.Add(new KeyValuePair<string, int[]>("第 " + (k + 1) + " 列", Enumerable.Range(0, n).Select(z => z * n + q).ToArray())); }
            foreach (var u in units) { var open = u.Value.Where(i => b[i] == 0).ToArray(); if (open.Length == 1 && Bits(can[open[0]]) == 1) { value = Low(can[open[0]]); why = u.Key + "只差这一格，缺的是 " + value; return open[0]; } } foreach (var u in units) for (int v = 1; v <= n; v++) { if (u.Value.Any(i => b[i] == v)) continue; var at = u.Value.Where(i => (can[i] >> v & 1) == 1).ToArray(); if (at.Length == 1) { value = v; why = u.Key + "里，" + v + " 只有这一格放得下"; return at[0]; } } for (int i = 0; i < b.Length; i++) if (b[i] == 0 && Bits(can[i]) == 1) { value = Low(can[i]); why = "同行、同列、同宫已经有了别的数，只剩 " + value; return i; }
            var all = Whole(b, n, out many); if (all == null) return -2; int best = Enumerable.Range(0, b.Length).Where(i => b[i] == 0).OrderBy(i => Bits(can[i])).First(); value = all[best]; why = "这格填别的数，后面都走不通，只能是 " + value; return best;
        }
    }

    /// <summary>Three alike in a row: which two neighbours to change over. Every number is a look, 0 is what cannot be moved.</summary>
    static class Swapping
    {
        static int Gone(int[] b, int rows, int cols, int[] near) { var hit = new HashSet<int>(); foreach (int i in near) { if (b[i] == 0) continue; int r = i / cols, c = i % cols; foreach (var d in new[] { new[] { 0, 1 }, new[] { 1, 0 } }) { var l = new List<int> { i }; for (int s = -1; s <= 1; s += 2) for (int k = 1; ; k++) { int y = r + d[0] * s * k, x = c + d[1] * s * k; if (y < 0 || y >= rows || x < 0 || x >= cols || b[y * cols + x] != b[i]) break; l.Add(y * cols + x); } if (l.Count >= 3) foreach (int x in l) hit.Add(x); } } return hit.Count; }
        public static bool Best(int[] b, int rows, int cols, out int from, out int to, out string why)
        {
            from = to = -1; why = ""; double top = 0; for (int i = 0; i < b.Length; i++) foreach (int j in new[] { i % cols < cols - 1 ? i + 1 : -1, i + cols < b.Length ? i + cols : -1 }) { if (j < 0 || b[i] == 0 || b[j] == 0 || b[i] == b[j]) continue; int t = b[i]; b[i] = b[j]; b[j] = t; int n = Gone(b, rows, cols, new[] { i, j }); t = b[i]; b[i] = b[j]; b[j] = t; double v = n >= 3 ? n + i / cols * 0.05 : 0; if (v > top) { top = v; from = i; to = j; } } if (from < 0) return false; why = "换这两个，一次消 " + (int)top + " 个"; return true;
        }
    }
}
