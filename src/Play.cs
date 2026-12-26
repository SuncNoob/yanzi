using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Yanzi
{
    /// <summary>
    /// A game on a web page, played with the person: against them, on their side, or only as the one who whispers. The model says once which game it is and where the board stands. From there on no model is asked:
    /// the program reads the board from the screen, waits for their move or the page's, thinks for a moment and makes its own. Whoever takes the mouse has it; the program waits.
    /// </summary>
    sealed class Game
    {
        public string Name = "", Kind = "", Mine = "", Theirs = "", Way = ""; public Rectangle Guess, Pad; public int Rows, Cols, K, Bombs, PadRows, PadCols; public bool Cross, Falls, Soft, Told, Begins;       // Mine, Theirs: the colours; Way: 对下, 一起, 提示, 代打; Begins: the program makes the first move
        public Func<bool> Off = () => false; public Action<string> Say = delegate { }; public Action<string, string> Note = delegate { }; public Func<Rectangle, int, int, int[]> Reads; public Rectangle Screen; Board board; IntPtr window; public int Moves;

        static readonly Regex place = new Regex(@"\[\s*(\d{1,4})\s*[,，]\s*(\d{1,4})\s*[,，]\s*(\d{1,4})\s*[,，]\s*(\d{1,4})\s*\]"), size = new Regex(@"(\d{1,2})\s*(?:[x×X*]|行)\s*(\d{1,2})");
        /// <summary>What the model has written about it. Throws a Miss when something is wanting.</summary>
        public static Game Of(string name, IEnumerable<string> lines, Rectangle screen)
        {
            var g = new Game { Name = name.Trim(' ', '「', '」', '：', ':'), Screen = screen }; string n = g.Name.ToLowerInvariant(); var own = Regex.Match(n, @"(\d{1,2}|[三四五六])\s*(?:子|连|个)"); Action<string, int, int, int, bool, bool> set = (kind, r, c, k, cross, falls) => { g.Kind = kind; g.Rows = r; g.Cols = c; g.K = k; g.Cross = cross; g.Falls = falls; };
            if (n.Contains("井字") || n.Contains("圈叉") || n.Contains("tic")) set("row", 3, 3, 3, false, false); else if (n.Contains("五子") || n.Contains("gomoku")) set("row", 15, 15, 5, true, false); else if (n.Contains("四子") || n.Contains("connect") || n.Contains("屏风")) set("row", 6, 7, 4, false, true); else if (n.Contains("黑白") || n.Contains("翻转") || n.Contains("奥赛罗") || n.Contains("reversi") || n.Contains("othello")) set("turn", 8, 8, 0, false, false); else if (n.Contains("2048")) set("merge", 4, 4, 0, false, false); else if (n.Contains("扫雷") || n.Contains("mine")) set("mine", 0, 0, 0, false, false); else if (n.Contains("数独") || n.Contains("sudoku")) set("nine", 9, 9, 0, false, false); else if (n.Contains("消消") || n.Contains("三消") || n.Contains("match")) set("swap", 0, 0, 0, false, false); else if (own.Success) { int k; if (!int.TryParse(own.Groups[1].Value, out k)) k = "三四五六".IndexOf(own.Groups[1].Value, StringComparison.Ordinal) + 3; set("row", 0, 0, k, false, false); }
            else throw new Miss("game 只会这几种：井字棋、五子棋、四子棋、黑白棋、2048、扫雷、数独、消消乐，还有「n 子连线」。别的游戏自己看图走：click 走一步，再写 等他，等他或网页走完了再看图");
            foreach (var raw in lines)
            {
                string l = raw.Trim(); if (l.Length == 0) continue; var at = place.Match(l); Rectangle box = Rectangle.Empty; if (at.Success) { var v = Enumerable.Range(1, 4).Select(i => Math.Min(1000, int.Parse(at.Groups[i].Value))).ToArray(); box = Rectangle.FromLTRB(screen.X + v[0] * screen.Width / 1000, screen.Y + v[1] * screen.Height / 1000, screen.X + v[2] * screen.Width / 1000, screen.Y + v[3] * screen.Height / 1000); } var many = size.Match(at.Success ? l.Remove(at.Index, at.Length) : l);
                if (Regex.IsMatch(l, "^(?:数字)?键")) { g.Pad = box; g.PadRows = many.Success ? int.Parse(many.Groups[1].Value) : 1; g.PadCols = many.Success ? int.Parse(many.Groups[2].Value) : 9; continue; } if (Regex.IsMatch(l, "^棋?盘")) { g.Guess = box; if (many.Success) { g.Rows = int.Parse(many.Groups[1].Value); g.Cols = int.Parse(many.Groups[2].Value); } if (Regex.IsMatch(l, "交叉|线上")) g.Cross = true; else if (Regex.IsMatch(l, "格子|格里|方格")) g.Cross = false; if (Regex.IsMatch(l, "下落|落子|掉")) g.Falls = true; continue; }
                if (Regex.IsMatch(l, "让着|让一让|放水|简单")) g.Soft = true; var way = Regex.Match(l, "对下|一起|提示|代打"); if (way.Success) g.Way = way.Value; if (Regex.IsMatch(l, @"^(?:先手|先走)\s*[：:]?\s*(?:我|燕子)|(?:我|燕子)先")) g.Begins = true; var bombs = Regex.Match(l, @"^(?:地?雷)\s*[：:]?\s*(\d+)"); if (bombs.Success) g.Bombs = int.Parse(bombs.Groups[1].Value);
                foreach (Match m in Regex.Matches(l, @"(他|我们|我|对面|电脑|网页)\s*(?:执|用|是|[：:])?\s*(黑|白|红|黄|蓝|绿|橙|紫|灰|[xXoO×○叉圈])")) { bool us = m.Groups[1].Value.StartsWith("我", StringComparison.Ordinal); if (us) g.Mine = m.Groups[2].Value; else if (m.Groups[1].Value == "他") g.Told = true; if (!us) g.Theirs = m.Groups[2].Value; if (m.Groups[1].Value == "他") g.his = m.Groups[2].Value; }
            }
            if (g.Way.Length == 0) g.Way = g.Kind == "row" || g.Kind == "turn" ? "对下" : g.Kind == "nine" ? "提示" : "一起"; if (g.Way != "对下" && g.his.Length > 0) { if (g.Mine.Length == 0) g.Mine = g.his; if (g.Theirs == g.his) g.Theirs = ""; } if (g.Rows < 2 || g.Cols < 2) throw new Miss("没有写棋盘有几行几列。盘 [左,上,右,下] 后面写 9x9 这样的行x列"); if (g.Kind == "row" && g.K > Math.Max(g.Rows, g.Cols)) throw new Miss("棋盘比要连的个数还小"); return g;
        }
        string his = "";
        public string Title { get { return Name.Length > 0 ? Name : "这盘"; } }

        // ---- looking, waiting, moving ----
        static IntPtr Front() { return Native.GetAncestor(Native.GetForegroundWindow(), 3); }       // 3: a bubble or a box in front counts as the window it belongs to
        static readonly uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        /// <summary>Another window is in front of the game: nothing is read and nothing is pressed.</summary>
        bool Away()
        {
            var f = Front(); if (f == window) return false; uint pid, had; Native.GetWindowThreadProcessId(f, out pid); if (pid == me) return false; if (f == IntPtr.Zero) return true; Native.GetWindowThreadProcessId(window, out had);
            /* a browser that has just been opened may put another window in the place of its first one: the same program and the same page, so it is the game still */
            if ((had == 0 || !Native.IsWindowVisible(window)) && pid == owner || pid == owner && page9.Length > 0 && Windows.Describe(f).Title == page9) { Note("window", "换了一个窗口，还是这一页"); window = f; return false; } return true;
        }
        uint owner; string page9 = "";
        /// <summary>2048: how far he wants it to go; 0 when he has not said.</summary>
        public int Aim;
        internal static int Aimed(string wish) { var m = Regex.Match(wish ?? "", @"(?:到|成|合出?|凑出?|拼出?|弄出)\s*(\d{1,6})(?!\d|\s*(?:分|步|点|盘|局|秒))"); int v; return m.Success && int.TryParse(m.Groups[1].Value, out v) && v >= 8 && (v & v - 1) == 0 ? v : 0; }
        long idle; Rectangle whole;
        /// <summary>Our own marks lie on the board, and nothing is read through them. When something under them changes they go, and we look afresh. False when somebody has said something meanwhile.</summary>
        bool Under()
        {
            if (!Chalk.Any) return true; Shot was = null, veil = null; long from = Clock.Ms, away = 0; while (Chalk.Any)
            {
                if (Off()) return false; if (Away()) { if (away == 0) away = Clock.Ms; if (Clock.Ms - away > 400) break; Thread.Sleep(80); continue; } away = 0; var s = Shot.Of(whole); if (s == null) { Thread.Sleep(60); continue; }
                if (veil == null) { if (was != null && Same(was, s)) veil = s; else if (Clock.Ms - from > 4000) break; was = s; Thread.Sleep(45); continue; } if (Clock.Ms - idle > 240000 && Person.Quiet > 200000 || !Same(veil, s)) break; Thread.Sleep(60);
            }
            Chalk.Clear(); Thread.Sleep(90); return true;
        }
        /// <summary>The board as soon as it stands still. Null when somebody has said something meanwhile.</summary>
        Shot Calm(int most = 2600)
        {
            Shot was = null; long from = Clock.Ms, still = 0; bool told = false; if (!Under()) return null; from = Clock.Ms; while (true)
            {
                if (Off()) return null; if (Away()) { if (!told) { told = true; Say("你先忙，回到游戏我接着玩"); } if (Person.Quiet > 200000 && Clock.Ms - from > 240000) return null; Thread.Sleep(120); was = null; continue; }
                if (told) { told = false; from = Clock.Ms; } var s = Shot.Of(whole); if (s == null) { Thread.Sleep(60); continue; } if (was != null && Same(was, s)) { if (still == 0) still = Clock.Ms; if (Clock.Ms - still >= 130) return s; } else still = 0; was = s; if (Clock.Ms - from > most) return s; Thread.Sleep(35);
            }
        }
        static bool Same(Shot a, Shot b) { int off = 0, most = Math.Max(20, a.Px.Length / 1500); for (int i = 0; i < a.Px.Length; i += 2) { int p = a.Px[i], q = b.Px[i]; if (p != q && Math.Abs((p >> 16 & 255) - (q >> 16 & 255)) + Math.Abs((p >> 8 & 255) - (q >> 8 & 255)) + Math.Abs((p & 255) - (q & 255)) > 40 && ++off > most) return false; } return true; }
        /// <summary>The person has the mouse first. Afterwards it is back where they had it, unless that is on the board: a pointer that rests on a cell changes how it looks.</summary>
        bool Hands() { long t = Clock.Ms; while (Person.Quiet < 240 && Clock.Ms - t < 2600) { if (Off()) return false; Thread.Sleep(20); } return !Off() && !Away(); }
        bool Press(Point p, bool right = false) { if (!Hands()) return false; Chalk.Clear(); Native.POINT a; Native.GetCursorPos(out a); Hand.Click(p, right, 1, null); Thread.Sleep(45); Back(new Point(a.X, a.Y)); Moves++; return true; }
        void Back(Point old) { var b = board.Box; if (!b.Contains(old)) { Hand.Move(old); return; } int below = b.Bottom + 14, side = b.Right + 14; Hand.Move(side < Screen.Right - 4 ? new Point(side, b.Y + b.Height / 2) : new Point(b.X + b.Width / 2, Math.Min(below, Screen.Bottom - 4))); }
        int Pointer() { Native.POINT a; Native.GetCursorPos(out a); return board.Under(new Point(a.X, a.Y)); }

        Seek.Found seen;       // the board as its own lines show it; null when it has none
        /// <summary>Where the board is. The lines on the screen have the first word, what the model has said comes after them. When the lower end is out of sight, or an advertisement lies over it, the page is moved.</summary>
        Board Placed()
        {
            for (int turn = 0; ; turn++)
            {
                var r = Windows.Describe(window).Box; r.Intersect(Screen); var s = Shot.Of(r); var all = Seek.Boards(s); seen = null; double best = 0; foreach (var f in all) { double v = Fits(f, r); if (v > best) { best = v; seen = f; } } if (all.Count > 0) Note("lines", string.Join("；", all.Take(6)) + (seen == null ? "" : " → " + seen));
                if (seen != null && seen.Cut && turn < 4 && seen.Box.Y - r.Y > r.Height / 5) { Say("把棋盘挪出来"); Native.POINT a; Native.GetCursorPos(out a); if (!Hands()) break; Hand.Move(new Point(seen.Box.X + seen.Box.Width / 2, seen.Box.Y + Math.Min(seen.Box.Height, 200) / 2)); Hand.Scroll(-Math.Max(1, (seen.Box.Y - r.Y - r.Height / 6) / 200), false); Thread.Sleep(420); Hand.Move(new Point(a.X, a.Y)); Thread.Sleep(80); continue; }
                break;
            }
            if (seen != null && seen.Cut) { string part = "棋盘有一部分被挡住或在画面外（看得见 " + seen.Rows + "x" + seen.Cols + "）"; seen = null; throw new Miss(part + "。先把盖在上面的广告、说明收起来，或者 scroll 到整个棋盘都看得见，再写 game，行列数照整个棋盘的写"); }
            if (seen != null) { bool on = Kind == "row" && K > 4 && (Cross ? seen.Rows != Rows || seen.Cols != Cols : seen.Rows == Rows - 1 && seen.Cols == Cols - 1) && seen.Rows % 2 == 0 && seen.Rows % 10 != 0 && seen.Rows != 16; if (Kind == "mine") { var fine = Board.Fit(seen.Box, seen.Rows, seen.Cols, false, Screen, false); if (Math.Abs(fine.Box.X - seen.Box.X) < seen.Step * 0.4 && Math.Abs(fine.Box.Y - seen.Box.Y) < seen.Step * 0.4 && Math.Abs(fine.Box.Width - seen.Box.Width) < seen.Step * 0.5) { Note("fine", fine.Box + " 清楚 " + fine.Sure.ToString("0.0", CultureInfo.InvariantCulture)); return fine; } } /* squares that are raised have two edges each: which one of them is the border is found out here */ return Board.On(seen, on); }
            if (Guess.Width < 20 || Guess.Height < 20) throw new Miss("画面上没有找到带格子线的 " + Rows + "x" + Cols + " 棋盘。棋盘真的在眼前，就看图量出位置写上：盘 [左,上,右,下] " + Rows + "x" + Cols + "；还没出来就先点开它"); var made = Board.Fit(Guess, Rows, Cols, Cross, Screen, Kind == "row" && K > 4 || Kind == "mine" || Kind == "swap"); if (Kind == "row" && Math.Max(Math.Abs(made.Rows - Rows), Math.Abs(made.Cols - Cols)) > 1) throw new Miss("写的位置上不是 " + Rows + "x" + Cols + " 的棋盘。照现在的图重新量 盘 的位置"); return made;
        }
        /// <summary>How well a board that was found is the one that is meant. 0: it is another one.</summary>
        double Fits(Seek.Found f, Rectangle page)
        {
            int r = Cross ? Rows - 1 : Rows, c = Cross ? Cols - 1 : Cols; double v; if (f.Cut && f.Rows * 3 > r * 2 && f.Cols * 3 > c * 2) f.Grow(r, c, Guess, page); if (f.Rows == r && f.Cols == c) { v = 3; f.Cut = false; } else if (Kind == "row" && K > 4 && f.Cols >= 9 && (f.Rows >= 9 || f.Cut && f.Rows > 4)) v = 2.4 + (Math.Abs(f.Rows - Rows) + Math.Abs(f.Cols - Cols) < 3 ? 0.3 : 0); else if (Kind == "mine" && f.Cols >= 8 && (f.Rows >= 8 || f.Cut)) v = 2.4; else if (Kind == "swap" && f.Rows > 4 && f.Cols > 4 && Math.Abs(f.Rows - Rows) + Math.Abs(f.Cols - Cols) < 3) v = 2.2; else if (f.Cut && f.Cols == c && f.Rows < r) v = 2; else return 0;
            var both = Rectangle.Intersect(f.Box, Guess); double over = both.Width * (double)both.Height, area = f.Box.Width * (double)f.Box.Height; if (Guess.Width > 0) v += over / Math.Max(1, area + Guess.Width * (double)Guess.Height - over); return v + 0.5 * Math.Min(1, area / (page.Width * (double)page.Height) * 8);
        }
        /// <summary>Whether the stone has come to lie between the places that were taken for the cells: then the lines are the places and not the squares, or the other way about. Puts that right.</summary>
        bool Shifted(Shot before, Shot after, int at)
        {
            if (seen == null || Kind != "row" || K < 5 || before == null || after == null || before.W != after.W || before.H != after.H) return false; var p = board.At(at); double st = board.Step; int n = 0; double sx = 0, sy = 0; for (int y = Math.Max(0, (int)(p.Y - st * 1.1) - after.At.Y); y < Math.Min(after.H, p.Y + st * 1.1 - after.At.Y); y++) for (int x = Math.Max(0, (int)(p.X - st * 1.1) - after.At.X); x < Math.Min(after.W, p.X + st * 1.1 - after.At.X); x++) { int a = before.Px[y * after.W + x], b = after.Px[y * after.W + x]; if (Math.Abs((a >> 16 & 255) - (b >> 16 & 255)) + Math.Abs((a >> 8 & 255) - (b >> 8 & 255)) + Math.Abs((a & 255) - (b & 255)) > 90) { n++; sx += x; sy += y; } } if (n < st * st * 0.15) return false;
            double fx = Math.Abs(sx / n + after.At.X - p.X) / st, fy = Math.Abs(sy / n + after.At.Y - p.Y) / st; Note("landed", fx.ToString("0.00", CultureInfo.InvariantCulture) + " " + fy.ToString("0.00", CultureInfo.InvariantCulture)); if (Math.Abs(fx - 0.5) > 0.2 || Math.Abs(fy - 0.5) > 0.2) return false; int cx = (int)(sx / n) + after.At.X, cy = (int)(sy / n) + after.At.Y;
            board = Board.On(seen, !Cross); Cross = board.Cross; Rows = board.Rows; Cols = board.Cols; whole = board.Box; whole.Intersect(Screen); empty = null; kinds.Clear(); us = them = -1; var s = Calm(); if (s == null) return true; var looks = Looks(s, true); int here = board.Under(new Point(cx, cy)); if (here >= 0 && looks[here] > 0 && looks[here] < 9) { us = looks[here] - 1; them = 1 - us; } Note("board", board.Box + " " + Rows + "x" + Cols + (Cross ? " 交叉点" : " 格子") + " 照落子改过来的"); return true;
        }

        /// <summary>Plays until it is over, or until the model or the person is wanted. over: what came of it, for the person. Otherwise it gives what the model has to know.</summary>
        public string Play(out string over)
        {
            over = null; window = Front(); Native.GetWindowThreadProcessId(window, out owner); page9 = Windows.Describe(window).Title ?? ""; Chalk.Clear(); Native.POINT a; Native.GetCursorPos(out a); if (Guess.Contains(new Point(a.X, a.Y))) { Hand.Move(new Point(Math.Min(Screen.Right - 4, Guess.Right + 24), a.Y)); Thread.Sleep(120); } board = Placed(); Rows = board.Rows; Cols = board.Cols; Cross = board.Cross; whole = board.Box; whole.Intersect(Screen); Note("board", board.Box + " " + Rows + "x" + Cols + (Cross ? " 交叉点" : "") + (seen != null ? " 自己找到的" : " 清楚 " + board.Sure.ToString("0.0", CultureInfo.InvariantCulture))); idle = Clock.Ms;
            try { switch (Kind) { case "row": return Pieces(out over); case "turn": return Pieces(out over); case "merge": return Merge(out over); case "mine": return Sweep(out over); case "nine": return Fill(out over); default: return Swap(out over); } } finally { Chalk.Clear(); }
        }
        string Lost(string what) { return what + "。看图：弹出了输赢，或者玩完了，就写 答：告诉他；还在玩，就照现在的图把 盘 的位置重新写一遍 game"; }
        string Broke(string board1) { return Title + "玩到一半他说话了，或者停了。盘面现在是：\n" + board1 + "\n先答他的话；还要玩就把 game 再写一遍"; }

        // ---- two colours: in a row, reversi ----
        int[] empty; readonly List<int[]> kinds = new List<int[]>(); int us = -1, them = -1;       // which of the two looks is ours
        static double Like(int[] p, int[] ground, string word)
        {
            if (word.Length == 0) return 0; if ("xX×叉oO○圈".IndexOf(word, StringComparison.Ordinal) >= 0) { bool mid = false; int n = 0; for (int y = 4; y <= 5; y++) for (int x = 4; x <= 5; x++) { int i = (y * Board.Side + x) * 3; if (Math.Abs(p[i] - ground[i]) + Math.Abs(p[i + 1] - ground[i + 1]) + Math.Abs(p[i + 2] - ground[i + 2]) > 75) n++; } mid = n >= 2; return mid == "xX×叉".IndexOf(word, StringComparison.Ordinal) >= 0 ? 1 : 0; }
            long r = 0, g = 0, b = 0; int c = 0; for (int i = 0; i < p.Length; i += 3) if (Math.Abs(p[i] - ground[i]) + Math.Abs(p[i + 1] - ground[i + 1]) + Math.Abs(p[i + 2] - ground[i + 2]) > 75) { r += p[i]; g += p[i + 1]; b += p[i + 2]; c++; } if (c == 0) return 0; var t = Color.FromArgb((int)(r / c), (int)(g / c), (int)(b / c)); double light = t.GetBrightness(), full = (Math.Max(t.R, Math.Max(t.G, t.B)) - Math.Min(t.R, Math.Min(t.G, t.B))) / 255.0, hue = t.GetHue(); Func<double, double> near = h => { double d = Math.Abs(hue - h); if (d > 180) d = 360 - d; return full * Math.Max(0, 1 - d / 60); };
            switch (word) { case "黑": return 1 - light; case "白": return light - full * 0.4; case "灰": return 1 - Math.Abs(light - 0.5) - full; case "红": return near(0); case "橙": return near(30); case "黄": return near(52); case "绿": return near(120); case "蓝": return near(220); case "紫": return near(285); default: return 0; }
        }
        void Who() { if (us >= 0 && them >= 0 || kinds.Count == 0) return; if (kinds.Count == 1) { if (Mine.Length + Theirs.Length == 0) return; double a = Like(kinds[0], empty, Mine), b = Like(kinds[0], empty, Theirs); if (Mine.Length == 0) a = 0.45; if (Theirs.Length == 0) b = 0.45; if (Math.Abs(a - b) < 0.05) return; if (a > b) { us = 0; them = 1; } else { us = 1; them = 0; } return; } if (us >= 0 || them >= 0) { if (us < 0) us = 1 - them; else them = 1 - us; return; } if (Mine.Length + Theirs.Length == 0) return; double one = Like(kinds[0], empty, Mine) + Like(kinds[1], empty, Theirs), two = Like(kinds[1], empty, Mine) + Like(kinds[0], empty, Theirs); if (Math.Abs(one - two) < 0.02) return; us = one > two ? 0 : 1; them = 1 - us; }

        /// <summary>Learns what an empty cell looks like, from the board as it stands at the beginning.</summary>
        void Ground(List<int[]> all)
        {
            var groups = Board.Alike(all, 24); List<int> g; if (Falls) g = groups.OrderByDescending(x => x.Count(i => i < Cols)).ThenByDescending(x => x.Count).First(); else if (Kind == "turn") { g = groups.Where(x => x.Count > 1 || groups.Count < 3).OrderByDescending(x => { var t = Board.Tone(all[x[0]]); return Math.Max(t.R, Math.Max(t.G, t.B)) - Math.Min(t.R, Math.Min(t.G, t.B)) + x.Count * 0.4; }).First(); } else if (all.Count <= 16) g = groups.OrderBy(x => Board.Rough(all[x[0]]) - x.Count * 0.2).First(); else g = groups[0]; empty = Board.Mean(g.Select(i => all[i]).ToList()); rims = null; if (!Cross) return;
            /* the crossings at the rim lie half outside: each side has a look of its own when nothing stands there, and so has each corner */
            rims = new int[all.Count][]; Action<Func<int, bool>> side = on => { var l = Enumerable.Range(0, all.Count).Where(on).ToList(); if (l.Count < 3) return; var most = Board.Alike(l.Select(i => all[i]).ToList(), 24).OrderByDescending(x => x.Count).First(); var mean = Board.Mean(most.Select(n => all[l[n]]).ToList()); foreach (int i in l) rims[i] = mean; }; Func<int, bool> inner = c => c > 0 && c < Cols - 1, middle = r => r > 0 && r < Rows - 1; side(i => i / Cols == 0 && inner(i % Cols)); side(i => i / Cols == Rows - 1 && inner(i % Cols)); side(i => i % Cols == 0 && middle(i / Cols)); side(i => i % Cols == Cols - 1 && middle(i / Cols)); foreach (int i in new[] { 0, Cols - 1, (Rows - 1) * Cols, Rows * Cols - 1 }) rims[i] = all[i];
        }
        int[][] rims;
        /// <summary>The board as numbers: 0 nothing, 1 the first look, 2 the second, 9 something else.</summary>
        int[] Looks(Shot s, bool learn)
        {
            var all = Enumerable.Range(0, board.Count).Select(i => board.Patch(s, i, Cross ? 0.6 : 0.66)).ToList(); if (empty == null) Ground(all); var o = new int[all.Count]; for (int i = 0; i < o.Length; i++)
            {
                if (Board.Covers(all[i], Cross && rims != null && rims[i] != null ? rims[i] : empty) < (Cross ? 0.35 : 0.13)) continue; /* the dots on a board of crossings are no stones: a stone covers its place */ var d = kinds.Select((k, n) => new { n, d = Board.Far(k, all[i]) }).OrderBy(x => x.d).ToList(); if (d.Count > 0 && d[0].d < 30) { o[i] = d[0].n + 1; continue; } if (kinds.Count < 2 && learn && (d.Count == 0 || d[0].d > 42)) { kinds.Add(all[i]); o[i] = kinds.Count; continue; } if (d.Count == 2 && d[0].d < 75 && d[0].d < d[1].d * 0.62 || d.Count == 1 && d[0].d < 42) { o[i] = d[0].n + 1; continue; } o[i] = 9;
            }
            return o;
        }
        int[] Sides(int[] looks) { return looks.Select(x => x == 0 || x == 9 ? 0 : x - 1 == us ? 1 : 2).ToArray(); }
        string Drawn(int[] b) { var s = new StringBuilder(); for (int r = 0; r < Rows; r++) { for (int c = 0; c < Cols; c++) s.Append(b[r * Cols + c] == 0 ? "·" : b[r * Cols + c] == 1 ? "我" : "对"); s.Append('\n'); } return s.ToString().TrimEnd(); }
        string Where(int i) { return "第 " + (i / Cols + 1) + " 行第 " + (i % Cols + 1) + " 列"; }

        string Pieces(out string over)
        {
            over = null; int[] was = null, sides = null; bool against = Way == "对下"; int begins = 0, last = 0, odd = 0, tried = 0, hinted = -1, put = -1; long acted = -1, struck = Person.Struck; bool asked = false, sure = false, turned = false; int ends = 0; if (Rows != 8 && Kind == "turn") return "黑白棋只会 8x8 的";
            while (true)
            {
                var s = Calm(); if (s == null) return Broke(sides == null ? "还没看清" : Drawn(sides)); if (Clock.Ms - idle > 240000 && Person.Quiet > 200000) { over = "先停在这，想接着下就说一声"; return null; } var looks = Looks(s, was == null || Person.Struck > struck || acted > 0 || Pointer() < 0); if (was != null) { int over1 = Pointer(); if (over1 >= 0 && looks[over1] != was[over1] && was[over1] == 0 && Person.Struck <= struck) looks[over1] = 0; }
                int unknown = looks.Count(x => x == 9), changed = was == null ? 0 : Enumerable.Range(0, looks.Length).Count(i => looks[i] != was[i]), gone = was == null ? 0 : Enumerable.Range(0, looks.Length).Count(i => was[i] != 0 && looks[i] == 0), stood = was == null ? 0 : was.Count(x => x != 0); bool clean = looks.All(x => x == 0) || Kind == "turn" && looks.Count(x => x != 0) == 4 && stood > 5;
                if (was != null && !clean && (unknown > 0 || (Kind == "row" ? gone > 0 || changed > 4 : gone > 0))) { if (ends != 0 && ++odd > 5) { over = ends == 1 ? Won(true, against) : "下满了，这盘平手"; return null; } if (++odd > 14) return Lost("盘面突然变得认不出来（" + changed + " 格和刚才不一样）"); Thread.Sleep(150); continue; } odd = 0; if (was != null && clean && stood > (Kind == "turn" ? 4 : 0)) { Say("新的一盘"); was = null; last = 0; begins = 0; acted = -1; asked = false; if (Mine.Length + Theirs.Length == 0 && !against) { } Chalk.Clear(); }
                if (was == null && unknown > looks.Length / 3) return Lost("棋盘认不出来，可能位置框得不准"); Who(); if (was == null || changed > 0) { idle = Clock.Ms; hinted = -1; tried = 0; }
                var fresh = was == null ? new List<int>() : Enumerable.Range(0, looks.Length).Where(i => was[i] == 0 && looks[i] != 0).ToList(); int mark = was == null ? -1 : acted > 0 ? put : Person.Struck > struck ? Pointer() : -1; if (mark >= 0 && fresh.Contains(mark) && looks[mark] < 3 && kinds.Count <= 2) { /* the stone that lies where the press was says whose colour it is, whatever has been written about it */ sure = true; int k = looks[mark] - 1; bool ours1 = acted > 0 || !against; if (us != (ours1 ? k : 1 - k)) { if (us >= 0) Note("colours", "写反了，照落下的子改过来"); us = ours1 ? k : 1 - k; them = 1 - us; begins = 0; } }
                if (fresh.Count > 0 && (us < 0 || them < 0))       // whose is it? the one who has just moved shows it
                { bool own = acted > 0; int lies = own ? put : !against && Person.Struck > struck ? Pointer() : -1; if (lies < 0 || !fresh.Contains(lies)) lies = fresh[0]; int k = looks[lies] - 1; /* a quick page has answered before we look: of two new stones the one where the press was is ours */ if (kinds.Count <= 2 && k < 2) { if (own || !against && Person.Struck > struck) { us = k; them = 1 - k; } else { them = k; us = 1 - k; } } }
                if (Kind == "turn" && !against && !sure && !turned && Moves == 0 && kinds.Count == 2 && looks.Count(x => x == 1 || x == 2) == 4) { bool first = Like(kinds[0], empty, "黑") > Like(kinds[1], empty, "黑"); us = first ? 0 : 1; them = 1 - us; } /* black begins, and on most pages that is the person */
                if (us < 0 && looks.Any(x => x != 0)) { if (kinds.Count == 2 || !against) return "棋盘上已经有子，还不知道哪种颜色是谁的。game 里加一行 " + (against ? "他 黑，我 白" : "我们 黑，对面 白") + "（照实际的写）再写一遍"; them = 0; us = 1; }
                if (fresh.Count > 0) { bool two = fresh.Any(i => looks[i] - 1 == us) && fresh.Any(i => looks[i] - 1 == them); last = two ? acted > 0 || Person.Struck > struck ? 2 : 1 : looks[fresh[fresh.Count - 1]] - 1 == us ? 1 : 2; } was = looks; struck = Math.Max(struck, Person.Struck); acted = -1; sides = Sides(looks); int ours = sides.Count(x => x == 1), theirs = sides.Count(x => x == 2); int turn;
                if (Kind == "row")
                {
                    var row = new InRow(Rows, Cols, K, Falls, sides); int[] line; int won = row.Winner(out line); if (Moves == 0 && last == 0 && (won != 0 || Math.Abs(ours - theirs) > 1)) return Lost("一上来就看见 " + ours + " 个我方、" + theirs + " 个对方的子" + (won != 0 ? "，还连成了" : "") + "：要么这一盘早就下完了，先点开新的一局；要么棋盘的位置不对"); if (won != 0) { over = Won(won == 1, against); return null; } if (row.Full) { over = "下满了，这盘平手"; return null; } if (begins == 0 && ours + theirs > 0) begins = ours > theirs ? 1 : theirs > ours ? 2 : against ? (Begins ? 1 : 2) : 1; if (begins == 0) turn = against ? Begins ? 1 : 2 : 1; else turn = ours == theirs ? begins : 3 - begins; if (ours + theirs > 0 && Math.Abs(ours - theirs) > 1) turn = last == 0 ? 1 : 3 - last;
                }
                else
                {
                    var m1 = Turning.Moves(sides, 1); var m2 = Turning.Moves(sides, 2); if (m1.Count == 0 && m2.Count == 0) { over = ours == theirs ? "下完了，" + ours + " 比 " + theirs + "，平手" : Won(ours > theirs, against) + "，" + Math.Max(ours, theirs) + " 比 " + Math.Min(ours, theirs); return null; } if (last != 0) turn = 3 - last; else { bool dark = us >= 0 && kinds.Count == 2 && Like(kinds[us], empty, "黑") > Like(kinds[them], empty, "黑"); turn = (ours + theirs) % 2 == 0 == dark ? 1 : 2; } if (turn == 1 && m1.Count == 0) turn = 2; else if (turn == 2 && m2.Count == 0) turn = 1;
                }
                bool mine = turn == 1 && (against || Way == "代打" || Way == "一起" && ours % 2 == (Begins ? 0 : 1)), hint = turn == 1 && Way == "提示"; if (!mine && !hint) { if (!asked || changed > 0) { asked = true; Say(turn == 1 ? "这一步你来" : against ? ours + theirs == 0 ? "你先下" : "轮到你" : "等对面走"); } if (turn == 2 && !against && !sure && !turned && Clock.Ms - idle > 5000) { /* which colour is ours was only said, not seen; a page that waits as long as this is waiting for us */ turned = true; Note("colours", "等了 5 秒对面没动，换过来当成轮到我们"); int x = us; us = them; them = x; if (last != 0) last = 3 - last; begins = begins == 0 ? 0 : 3 - begins; idle = Clock.Ms; asked = false; continue; } if (turn == 1 && Way == "一起" && hinted < 0 && ours + theirs > 0 && Clock.Ms - idle > 9000) { /* they are thinking for a while: where we would go is shown, and the move stays theirs */ string tip; int to = Kind == "row" ? new InRow(Rows, Cols, K, Falls, sides).Best(1, 600, Soft, out tip) : Turning.Best(sides, 1, 600, Soft, out tip); if (to >= 0) { hinted = to; Chalk.Show(new[] { new Sign { Kind = "圈", Box = board.Cell(to, 0.62), Text = "要不下这儿？" + tip } }, null, true); } } Thread.Sleep(70); continue; } if (hint && hinted >= 0 && Chalk.Any) { Thread.Sleep(90); continue; }
                string why; long think = Clock.Ms; int at = Kind == "row" ? new InRow(Rows, Cols, K, Falls, sides).Best(1, Rows * Cols > 60 ? 900 : 600, Soft, out why) : Turning.Best(sides, 1, 700, Soft, out why); if (at < 0) { Thread.Sleep(100); continue; } Note("move", Where(at) + " " + why + " " + (Clock.Ms - think) + " ms"); if (hint) { hinted = at; Say("下" + Where(at)); Chalk.Show(new[] { new Sign { Kind = "圈", Box = board.Cell(at, 0.62), Text = why } }, null, true); continue; }
                Say(why); if (against && Clock.Ms - think < 260) Thread.Sleep(260); int press = Falls && tried > 0 ? at % Cols : at; if (tried >= 3) return Lost("点了" + Where(at) + "，没有落子"); tried++; if (Kind == "row") { var then = (int[])sides.Clone(); then[at] = 1; int[] line; var end = new InRow(Rows, Cols, K, Falls, then); ends = end.Winner(out line) == 1 ? 1 : end.Full ? 2 : 0; }       /* many pages grey the board out or lay a box over it the moment it is over */ var bare = s; if (!Press(board.At(press))) continue; acted = Clock.Ms; put = at; long wait = Clock.Ms; while (Clock.Ms - wait < 1700) { if (Off()) return Broke(Drawn(sides)); var s2 = Shot.Of(whole); if (s2 != null && Looks(s2, false)[at] != 0) break; if (Clock.Ms - wait > 350 && Moves < 3 && Shifted(bare, s2, at)) { was = null; last = 0; begins = 1; acted = -1; tried = 0; break; } Thread.Sleep(40); }
            }
        }
        string Won(bool we, bool against) { return against ? we ? "这盘我赢了，再来一盘？" : "你赢了！" : we ? "我们赢了！" : "这盘输给对面了"; }

        // ---- numbers in cells ----
        readonly List<KeyValuePair<int[], int>> values = new List<KeyValuePair<int[], int>>(); bool begged;
        /// <summary>The numbers of the board; blank for a cell with nothing in it. A look that was read once is known from then on.</summary>
        int[] Numbers(Shot s, int blank, int unread)
        {
            var o = new int[board.Count]; var hard = new List<int>(); var known = new List<KeyValuePair<Rectangle, int>>(); for (int i = 0; i < o.Length; i++)
            {
                var p = board.Patch(s, i, 0.8); var had = values.Select(v => new { v.Value, d = Board.Far(v.Key, p) }).OrderBy(x => x.d).FirstOrDefault(); var cell = board.Cell(i, 0.84); cell.Offset(-s.At.X, -s.At.Y); if (had != null && had.d < 2.2) { o[i] = had.Value; if (o[i] > 0) known.Add(new KeyValuePair<Rectangle, int>(cell, o[i])); continue; } int n = Digits.Read(s, cell); o[i] = n == -1 ? blank : n == -2 ? unread : n; if (n > 0) known.Add(new KeyValuePair<Rectangle, int>(cell, n)); if (n == -2) hard.Add(i); if (n != -2 && values.Count < 400) values.Add(new KeyValuePair<int[], int>(p, o[i]));
            }
            foreach (int i in hard) { var cell = board.Cell(i, 0.84); cell.Offset(-s.At.X, -s.At.Y); int n = Digits.Like(s, cell, known); if (n > 0) { o[i] = n; if (values.Count < 400) values.Add(new KeyValuePair<int[], int>(board.Patch(s, i, 0.8), n)); } if (hard.Count < 6) Note("hard", "第 " + (i / Cols + 1) + " 行第 " + (i % Cols + 1) + " 列 → " + (n > 0 ? "和盘上别的 " + n + " 一个样子" : "认不准")); }
            return o;
        }
        void Learn(Shot s, int[] real) { for (int i = 0; i < real.Length; i++) values.Add(new KeyValuePair<int[], int>(board.Patch(s, i, 0.8), real[i])); }
        string Grid(int[] b) { return string.Join("\n", Enumerable.Range(0, Rows).Select(r => string.Join(" ", b.Skip(r * Cols).Take(Cols).Select(x => x < 0 ? "?" : x.ToString())))); }

        string Merge(out string over)
        {
            over = null; if (Rows != Cols) return "2048 的盘要是正方形的"; int[] was = null; bool mine = Begins || Way == "代打"; int odd = 0, tried = 0, hinted = -1, best = 0; long struck = Person.Struck; Func<int, bool> two = v => v == 0 || v >= 2 && (v & v - 1) == 0 || v >= 3 && v % 3 == 0;
            while (true)
            {
                var s = Calm(700); if (s == null) return Broke(was == null ? "还没看清" : Grid(was)); if (Clock.Ms - idle > 240000 && Person.Quiet > 200000) { over = "先停在这，最大的到了 " + best; return null; } var b = Numbers(s, 0, -1); if (b.Any(x => x < 0 || !two(x))) { if (++odd == 6 && Reads != null && !begged) { begged = true; var got = Reads(whole, Rows, Cols); if (got != null && got.All(two)) { Learn(s, got); odd = 0; continue; } } if (odd > 14) { over = best >= 2048 ? "到 " + best + " 了！" : null; return over != null ? null : Lost("盘上的数认不出来"); } Thread.Sleep(120); continue; } odd = 0; if (b.All(x => x == 0)) { if (++tried > 20) return Lost("盘上一个数都没有"); Thread.Sleep(150); continue; }
                bool same = was != null && Merging.Same(b, was); if (was != null && !same) { idle = Clock.Ms; tried = 0; hinted = -1; if (Person.Struck > struck) { struck = Person.Struck; mine = Way != "提示"; } else if (Way == "一起") mine = false; } if (b.Max() > best) { if (best > 0 && b.Max() >= 128) Say("出 " + b.Max() + " 了"); best = b.Max(); } was = b; if (Aim > 0 && best >= Aim) { over = Moves == 0 ? "这一盘上已经有 " + best + " 了，不是我刚玩出来的。要开新的一盘就说一声" : "到 " + best + " 了！想接着玩就说一声"; return null; } string why; int way = Merging.Best(b, Rows, Way == "代打" ? 60 : 140, out why); if (way < 0) { over = "走不动了，最大的到了 " + best; return null; }
                if (Way == "提示") { if (hinted != way || !Chalk.Any) { hinted = way; Say(why); int row = way == 0 ? 0 : way == 2 ? Rows - 1 : Rows / 2, col = way == 3 ? 0 : way == 1 ? Cols - 1 : Cols / 2; Chalk.Show(new[] { new Sign { Kind = "箭头", Box = board.Cell(row * Cols + col, 0.7), Text = why } }, null, true); } Thread.Sleep(90); continue; }
                if (Way == "代打") { if (Person.Struck > struck) { if (Person.Quiet < 2500) { Say("你来，停手了我接着"); Thread.Sleep(150); continue; } struck = Person.Struck; } } else if (!mine) { Say("你来一步"); Thread.Sleep(80); continue; } if (tried >= 4) return Lost("按了方向键，数字没有动"); tried++; if (!Hands()) continue; Say(why); Note("move", why); Hand.Press(new[] { "up", "right", "down", "left" }[way]); Moves++; for (long t = Clock.Ms; Clock.Ms - t < 500 && !Off(); Thread.Sleep(25)) { var s2 = Shot.Of(whole); if (s2 != null && !Same(s, s2)) break; } if (Way == "一起") { } else mine = true;
            }
        }

        // ---- minesweeper ----
        string Sweep(out string over)
        {
            over = null; bool told = false, helped = false; int odd = 0; long struck = Person.Struck; int[] was = null; int guess = -1; while (true)
            {
                var s = Calm(1200); if (s == null) return Broke("第几格开了要看图"); if (Clock.Ms - idle > 240000 && Person.Quiet > 200000) { over = "先停在这，想接着扫就说一声"; return null; } string lost; var b = Field(s, out lost); if (b == null) return Lost(lost); int strange = b.Count(x => x == -3), before = was == null ? 0 : was.Count(x => x == -3);
                if (strange >= before + 3) { if (++odd < 5) { Thread.Sleep(200); continue; } return was == null ? Lost("有几格认不出来") : "这盘停了：盘上一下子有 " + strange + " 格变了样。可能是扫完了，网页弹出框来要名字登记成绩，框盖住了棋盘；也可能是踩到了雷。看图分清是哪一种再说：有弹框就点「取消」，不替他填名字，然后写 答：告诉他结果"; /* what a box over the board means, only the picture tells */ } odd = 0;       /* one or two that cannot be read are figures of an odd make; mines come up all at once */
                bool changed = was == null || !Merging.Same(was, b); if (changed) { idle = Clock.Ms; helped = false; guess = -1; } was = b; if (Person.Struck > struck) struck = Person.Struck;
                if (b.All(x => x < 0)) { if (Way == "代打") { if (!Press(board.At(Rows / 2 * Cols + Cols / 2))) continue; Thread.Sleep(250); continue; } if (!told) { told = true; Say("你先随便点一格"); } Thread.Sleep(100); continue; }
                int left = b.Count(x => x == -1 || x == -2); var r = Mines.Read(b.Select(x => x == -2 ? -1 : x == -3 ? 0 : x).ToArray(), Rows, Cols, Bombs > 0 ? Math.Min(0.6, Math.Max(0.05, Bombs / (double)board.Count)) : 0.17); if (r.Safe.Count == 0 && r.Bad.Count >= left || Bombs > 0 && left <= Bombs) { over = "扫完了，一颗没踩"; return null; }
                if (r.Safe.Count > 0)
                {
                    int f = r.Safe[0]; Func<int, string> why = i => { int from; return r.From.TryGetValue(i, out from) && from >= 0 ? "旁边的 " + b[from] + " 已经够数，这里没雷" : "几个数合起来看，这里没雷"; }; if (Way == "提示") { if (!helped || !Chalk.Any) { helped = true; Say("圈起来的几格一定没雷"); Chalk.Show(r.Safe.Take(4).Select((i, n) => new Sign { Kind = "圈", Box = board.Cell(i, 0.7), Text = n == 0 ? why(i) : "" }).ToList(), null, true); } Thread.Sleep(90); continue; }
                    if (Way == "一起" && Person.Quiet < 1100) { Thread.Sleep(60); continue; } Say(r.Safe.Count > 1 ? "有 " + r.Safe.Count + " 格一定没雷，我来开" : why(f)); Note("safe", string.Join(" ", r.Safe.Select(Where))); foreach (int i in r.Safe) { if (Off()) return Broke("看图"); if (Way == "一起" && Person.Struck > struck) break; if (!Press(board.At(i))) break; Thread.Sleep(30); } Thread.Sleep(80); continue;
                }
                if (Way == "代打" && r.Guess >= 0) { Say("只能猜了，挑了最稳的一格"); Note("guess", Where(r.Guess) + " " + r.Risk.ToString("0.00", CultureInfo.InvariantCulture)); if (Press(board.At(r.Guess))) Thread.Sleep(200); continue; } if ((guess < 0 || !Chalk.Any) && r.Guess >= 0) { guess = r.Guess; int pc = (int)Math.Round(r.Risk * 100); Say("剩下的只能猜，你来定"); Chalk.Show(new[] { new Sign { Kind = "圈", Box = board.Cell(guess, 0.7), Text = "这格最稳，踩雷的可能 " + pc + "%" } }, null, true); } Thread.Sleep(90);
            }
        }
        readonly List<int[]> shut = new List<int[]>();       // what a cell looks like that nobody has opened yet; on some pages there are two kinds, like the squares of a chessboard
        /// <summary>The field as numbers: -1 shut, -2 a flag, -3 something else, else how many mines are around. Null when it cannot be told what is shut.</summary>
        internal int[] Field(Shot s, out string lost)
        {
            lost = null; var all = Enumerable.Range(0, board.Count).Select(i => board.Patch(s, i, 0.94)).ToList(); var num = Enumerable.Range(0, board.Count).Select(i => { var c = board.Cell(i, 0.8); c.Offset(-s.At.X, -s.At.Y); return Digits.Read(s, c); }).ToArray(); Func<int, bool> tells = i => num[i] >= 1 && num[i] <= 8;
            if (shut.Count == 0)
            {
                var groups = Board.Alike(all, 12).Where(g => num[g[0]] == -1 && (g.Count > 1 || all.Count < 30)).ToList(); var open = Enumerable.Range(0, all.Count).Where(tells).ToList(); if (open.Count == 0) { foreach (var g in groups.OrderByDescending(g => g.Count).Take(2)) if (g.Count * 4 > all.Count) shut.Add(all[g[0]]); } else foreach (var g in groups) { double inner = open.Average(i => (double)Rim(all[i], all[g[0]])), least = open.Min(i => Rim(all[i], all[g[0]])); if (least > 16 && inner > 24) shut.Add(all[g[0]]); }
                if (shut.Count == 0) { lost = "分不清哪些格子还没有翻开"; return null; }
            }
            var b = new int[board.Count]; for (int i = 0; i < b.Length; i++) { int rim = shut.Min(k => Rim(k, all[i])), whole1 = (int)shut.Min(k => Board.Far(k, all[i])); if (rim >= 8) for (int d = 0; d < 9; d++) { if (d == 4) continue; var p = board.Patch(s, i, 0.94, d % 3 - 1, d / 3 - 1); rim = Math.Min(rim, shut.Min(k => Rim(k, p))); whole1 = Math.Min(whole1, (int)shut.Min(k => Board.Far(k, p))); }       /* a cell of 24 pixels does not always begin where it is reckoned to */ if (tells(i) && rim > 12) b[i] = num[i]; else if (rim < 16) b[i] = num[i] == -1 && whole1 < 24 ? -1 : -2; else b[i] = num[i] == -1 && !Busy(all[i]) ? 0 : -3; } return b;
        }
        /// <summary>Whether something stands in the middle of a cell, even when it is no writing: a mine, say, whose spikes reach the edge.</summary>
        static bool Busy(int[] p) { int least = 999, most = 0; for (int y = 2; y < Board.Side - 2; y++) for (int x = 2; x < Board.Side - 2; x++) { int i = (y * Board.Side + x) * 3, v = p[i] + p[i + 1] + p[i + 2]; least = Math.Min(least, v); most = Math.Max(most, v); } return most - least > 150; }
        internal string Rims(Shot s) { return string.Join("\n", Enumerable.Range(0, Math.Min(6, Rows)).Select(r => string.Join(" ", Enumerable.Range(0, Cols).Select(c => shut.Min(k => Rim(k, board.Patch(s, r * Cols + c, 0.94))).ToString("000"))))); }
        internal static Game Seen(Board b) { return new Game { board = b, Rows = b.Rows, Cols = b.Cols }; }
        /// <summary>How far two cells differ at their very edge: writing stands in the middle, and a lid is seen by its rim.</summary>
        static int Rim(int[] a, int[] b) { int n = 0, sum = 0; for (int y = 0; y < Board.Side; y++) for (int x = 0; x < Board.Side; x++) if (y == 0 || x == 0 || y == Board.Side - 1 || x == Board.Side - 1) { int i = (y * Board.Side + x) * 3; sum += Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]); n++; } return sum / n; }

        // ---- sudoku ----
        /// <summary>One number in it is wrong: when it can only be this one, the board is solved without it. Null when it might be another as well.</summary>
        int[] Mended(int[] b)
        {
            int[] one = null; var clash = Nine.Clash(b, Rows); foreach (int i in clash != null ? (IEnumerable<int>)clash : Enumerable.Range(0, b.Length).Where(i => b[i] != 0)) { var c = (int[])b.Clone(); c[i] = 0; int many; var w = Nine.Whole(c, Rows, out many); if (w == null || many != 1) continue; if (one != null) return null; one = w; } return one;
        }
        /// <summary>The number keys that the page itself has. How they are arranged is read from what stands on them; null when it does not read 1, 2, 3 there.</summary>
        Point[] Keys()
        {
            var r = Pad; r.Intersect(Screen); if (r.Width < 40 || r.Height < 12) return null; var s = Shot.Of(r); if (s == null) return null; Point[] best = null; int most = Rows / 2; foreach (var z in new[] { new[] { PadRows, PadCols }, new[] { 1, 9 }, new[] { 3, 3 }, new[] { 9, 1 }, new[] { 2, 5 }, new[] { 5, 2 }, new[] { 3, 4 }, new[] { 4, 3 } })
            {
                int rr = z[0], cc = z[1], ok = 0; if (rr * cc < Rows) continue; var at = new Point[Rows]; for (int k = 0; k < Rows; k++) { int w = s.W / cc, h = s.H / rr; var c = new Rectangle(k % cc * s.W / cc + w / 8, k / cc * s.H / rr + h / 8, w * 3 / 4, h * 3 / 4); if (Digits.Read(s, c) == k + 1) ok++; at[k] = new Point(s.At.X + c.X + c.Width / 2, s.At.Y + c.Y + c.Height / 2); } if (ok > most) { most = ok; best = at; }
            }
            return best;
        }
        string Fill(out string over)
        {
            over = null; int[] was = null, given = null, whole1 = null; int odd = 0, tried = 0, hinted = -1, put = -1, slips = 0; bool mine = Begins || Way == "代打", pads = false; Point[] keys = null; long struck = Person.Struck; Action<int, int> enter = (where, v1) => { if (!Press(board.At(where))) return; Thread.Sleep(60); if (!pads) Hand.Press(v1.ToString()); else Hand.Click(keys[v1 - 1], false, 1, null); put = where; Thread.Sleep(90); }; while (true)
            {
                var s = Calm(900); if (s == null) return Broke(was == null ? "还没看清" : Grid(was)); if (Clock.Ms - idle > 240000 && Person.Quiet > 200000) { over = "先停在这，想接着填就说一声"; return null; } var b = Numbers(s, 0, -1); if (b.Any(x => x > Rows || x < 0)) { if (++odd == 5 && Reads != null && !begged) { begged = true; var got = Reads(whole, Rows, Cols); if (got != null && got.All(x => x >= 0 && x <= Rows)) for (int i = 0; i < b.Length; i++) if (b[i] < 0 || b[i] > Rows) values.Add(new KeyValuePair<int[], int>(board.Patch(s, i, 0.8), got[i])); } if (odd > 12) { int which = Array.FindIndex(b, x => x > Rows || x < 0); return Lost("第 " + (which / Cols + 1) + " 行第 " + (which % Cols + 1) + " 列的数认不准"); } Thread.Sleep(120); continue; } odd = 0;
                if (given == null) { given = b; int many; whole1 = Nine.Whole(b, Rows, out many); if (whole1 == null) whole1 = Mended(b); if (b.Count(x => x != 0) < Rows) return Lost("盘上认出来的数太少"); if (whole1 == null) { var c = Nine.Clash(b, Rows); if (c != null) { Chalk.Show(c.Select(i => new Sign { Kind = "圈", Box = board.Cell(i, 0.7), Text = i == c[0] ? "这两个 " + b[i] + " 撞上了" : "" }).ToList(), null, true); Thread.Sleep(900); } return "按认出来的数，这一盘没有解。认出来的是：\n" + Grid(b) + "\n看图核对：有认错的就把 盘 的位置写准再来；是他填错了就告诉他"; } }
                bool changed = was != null && !Merging.Same(was, b); if (changed) { idle = Clock.Ms; tried = 0; hinted = -1; if (Person.Struck > struck) { struck = Person.Struck; mine = Way != "提示"; } else if (Way == "一起") mine = false; } if (was != null && b.Count(x => x != 0) < given.Count(x => x != 0) - 2) { if (++odd > 6) return Lost("盘面突然变了"); Thread.Sleep(200); continue; } was = b; if (b.All(x => x != 0)) { over = Merging.Same(b, whole1) ? "填完了，全对" : "填满了，可是有几格不对"; if (over.EndsWith("全对", StringComparison.Ordinal)) return null; }
                int bad = Enumerable.Range(0, b.Length).FirstOrDefault(i => b[i] != 0 && b[i] != whole1[i]); if (b[bad] != 0 && b[bad] != whole1[bad]) { over = null; if (bad == put && Person.Struck <= struck || Way == "代打" && slips < 3) { /* that was us, and not them: the key was another one than was thought */ if (++slips > 3) return Lost(Where(bad) + "要填 " + whole1[bad] + "，按出来的却是 " + b[bad]); Note("slip", Where(bad) + " " + b[bad] + " → " + whole1[bad]); if (!pads && keys == null) keys = Keys(); pads = !pads && keys != null; Say("按岔了，改过来"); enter(bad, whole1[bad]); Thread.Sleep(200); continue; } if (hinted != bad + 1000 || !Chalk.Any) { hinted = bad + 1000; Say(Where(bad) + "的 " + b[bad] + " 不对"); Chalk.Show(new[] { new Sign { Kind = "圈", Box = board.Cell(bad, 0.7), Text = "这个 " + b[bad] + " 不对，再看看" } }, null, true); } Thread.Sleep(100); continue; }
                string why; int v, at = Nine.Next(b, Rows, out v, out why); if (at < 0) return Lost("接不下去了"); if (Way == "提示") { if (hinted != at || !Chalk.Any) { hinted = at; Say("看看" + Where(at)); Chalk.Show(new[] { new Sign { Kind = "圈", Box = board.Cell(at, 0.7), Text = why } }, null, true); } Thread.Sleep(100); continue; } if (!mine) { Say("你填一格"); Thread.Sleep(90); continue; }
                if (tried == 2 && !pads) { keys = keys ?? Keys(); pads = keys != null; } if (tried >= (pads ? 5 : 2)) return "点了格子再按数字，没有填进去。这个网页大概要点它自己的数字键：game 里加一行 键 [左,上,右,下] 行x列（框住 1 到 " + Rows + " 的那排键）再写一遍"; tried++; Say(Where(at) + "填 " + v + "：" + why); Note("fill", Where(at) + " " + v + " " + why); enter(at, v); if (Way == "代打") mine = true;
            }
        }

        // ---- three alike ----
        string Swap(out string over)
        {
            over = null; int[] was = null; bool mine = Begins || Way == "代打"; int tried = 0, hinted = -1, odd = 0; long struck = Person.Struck; while (true)
            {
                var s = Calm(4000); if (s == null) return Broke("看图"); if (Clock.Ms - idle > 240000 && Person.Quiet > 200000) { over = "先停在这，想接着玩就说一声"; return null; } var all = Enumerable.Range(0, board.Count).Select(i => board.Patch(s, i, 0.7)).ToList(); foreach (var p in all) { var near = kinds.Select((k, n) => new { n, d = Board.Far(k, p) }).OrderBy(x => x.d).FirstOrDefault(); if (near == null || near.d > 17) { if (kinds.Count > 60) kinds.Clear(); kinds.Add(p); } } var b = all.Select(p => { var near = kinds.Select((k, n) => new { n, d = Board.Far(k, p) }).OrderBy(x => x.d).First(); return near.n + 1; }).ToArray(); if (b.GroupBy(x => x).Count(g => g.Count() >= 3) < 3) { if (++odd > 12) return Lost("认不出盘上的图案"); Thread.Sleep(200); continue; } odd = 0;
                if (was != null && !Merging.Same(was, b)) { idle = Clock.Ms; tried = 0; hinted = -1; if (Person.Struck > struck) { struck = Person.Struck; mine = Way != "提示"; } else if (Way == "一起") mine = false; } was = b; int from, to; string why; if (!Swapping.Best((int[])b.Clone(), Rows, Cols, out from, out to, out why)) { if (++tried > 10) return Lost("找不到能消的"); Thread.Sleep(400); continue; }
                if (Way == "提示") { if (hinted != from || !Chalk.Any) { hinted = from; Say(why); Chalk.Show(new[] { new Sign { Kind = "圈", Box = board.Cell(from, 0.8), Text = why }, new Sign { Kind = "圈", Box = board.Cell(to, 0.8) } }, null, true); } Thread.Sleep(100); continue; } if (!mine) { Say("你来一步"); Thread.Sleep(90); continue; } if (tried >= 4) return Lost("换了两个，没有消掉"); Say(why); if (!Hands()) continue; tried++; if (tried % 2 == 1) { Hand.Click(board.At(from), false, 1, null); Thread.Sleep(90); Hand.Click(board.At(to), false, 1, null); } else Hand.Drag(board.At(from), board.At(to), null); Back(board.At(from)); Moves++; Thread.Sleep(260); if (Way == "代打") mine = true;
            }
        }

        // ---- quick fingers ----
        internal static Action<string> Each;
        /// <summary>Presses a key whenever something comes along a lane: the earlier the faster it comes. Ends when nothing moves there any more, or when the person says so. The other keys belong to them.</summary>
        public static string Reflex(Rectangle lane, string key, int lead, Func<bool> off, out int pressed)
        {
            pressed = 0; long began = Clock.Ms; lane.Intersect(System.Windows.Forms.Screen.PrimaryScreen.Bounds); if (lane.Width < 40 || lane.Height < 8) return "盯的地方太小"; IntPtr window = Front(); long moved = Clock.Ms, last = -10000, at = 0; int was = -1; long took = -10000; bool due = true, high = true;       /* a short tap is a short jump: enough for something low and narrow, and sooner down again */ double speed = 0; Shot old = null; while (true)
            {
                if (off()) return "停了"; if (Front() != window) return "游戏不在前台了"; long now = Clock.Ms; var s = Shot.Of(lane); if (s == null) { Thread.Sleep(5); continue; } var many = new Dictionary<int, int>(); for (int i = 0; i < s.Px.Length; i += 7) { int q = s.Px[i] & 0xF0F0F0, n; many.TryGetValue(q, out n); many[q] = n + 1; } int ground = many.OrderByDescending(x => x.Value).First().Key | 0x080808, first = -1, need = Math.Max(3, s.H / 9);
                for (int x = 0; x < s.W && first < 0; x++) { int n = 0; for (int y = 0; y < s.H; y++) { int p = s.Px[y * s.W + x]; if (Math.Abs((p >> 16 & 255) - (ground >> 16 & 255)) + Math.Abs((p >> 8 & 255) - (ground >> 8 & 255)) + Math.Abs((p & 255) - (ground & 255)) > 120) n++; } if (n >= need) first = x; }
                int wide = 0, top = s.H; if (first >= 0) for (int x = first, bare = 0; x < s.W && bare < s.H / 3; x++) { int n = 0; for (int y = 0; y < s.H; y++) { int p = s.Px[y * s.W + x]; if (Math.Abs((p >> 16 & 255) - (ground >> 16 & 255)) + Math.Abs((p >> 8 & 255) - (ground >> 8 & 255)) + Math.Abs((p & 255) - (ground & 255)) > 120) { n++; if (y < top) top = y; } } if (n >= 2) { wide = x - first + 1; bare = 0; } else bare++; }
                if (old != null && !Same(old, s)) moved = now; old = s; if (now - moved > 3500) return "画面停了，这一局大概结束了"; if (first >= 0 && was > first && now > at && was - first < s.W / 2) { double v = (was - first) / (double)(now - at); if (speed == 0) speed = v; else if (v < speed * 1.8) speed = speed * 0.8 + v * 0.2; } if (first < 0 || was >= 0 && first > was + s.W / 8) due = true;       /* the one that was jumped has gone by */
                if (first >= 0 && due && now - last > 45 && (speed > 0 ? first / speed <= lead - wide / speed / 2 : first < s.W / 4)) { bool lands = now - took > (high ? 600 : 450), tall = wide > s.H * 0.9 || top < s.H * 0.2; if (Each != null) Each((now - began) + " at " + first + " wide " + wide + " speed " + speed.ToString("0.00", CultureInfo.InvariantCulture) + (lands ? "" : " again")); last = Clock.Ms; Hand.Press(key, lands && tall ? 110 : 20); pressed++; if (lands) { took = last; due = false; high = tall; } }       /* pressed in the air it does nothing, so then it is pressed again */ was = first; at = now; Thread.Sleep(4);
            }
        }
    }
}
