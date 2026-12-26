using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>Reads a single number out of a cell by its shape, on this computer: what the everyday typefaces look like is known beforehand.</summary>
    static class Digits
    {
        const int W = 10, H = 14; sealed class Form { public int N; public double[] Ink; public double Wide; } static List<Form> forms; static readonly object door = new object();
        static List<Form> Forms()
        {
            lock (door)
            {
                if (forms != null) return forms; var o = new List<Form>(); foreach (var name in new[] { "Arial", "Segoe UI", "Verdana", "Tahoma", "Trebuchet MS", "Times New Roman", "Georgia", "Consolas", "Courier New", "Microsoft YaHei UI", "Arial Black", "Comic Sans MS" }) foreach (var style in new[] { FontStyle.Regular, FontStyle.Bold })
                        try { using (var f = new Font(name, 56, style, GraphicsUnit.Pixel)) { if (!f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) continue; for (int n = 0; n < 10; n++) using (var b = new Bitmap(90, 90, PixelFormat.Format32bppRgb)) { using (var g = Graphics.FromImage(b)) { g.Clear(Color.White); g.TextRenderingHint = TextRenderingHint.AntiAlias; g.DrawString(n.ToString(), f, Brushes.Black, 14, 6); } var l = Pieces(Shot.Of(b, Rectangle.Empty), new Rectangle(0, 0, 90, 90), 0.1); if (l.Count != 1) continue; o.Add(new Form { N = n, Ink = Ink(l[0]), Wide = l[0].Box.Width / (double)l[0].Box.Height }); } } } catch (ArgumentException) { }
                foreach (var open4 in new[] { "..##.## .##..## .##..## ####### ####### ....### ....### ....###", "##...## ##...## ##...## ####### ####### .....## .....## .....##", "...#..# ..##..# .##...# ##....# ####### ......# ......# ......#" }) { var l = open4.Split(' '); var on = l.SelectMany(x => x.Select(c => c == '#')).ToArray(); o.Add(new Form { N = 4, Ink = Ink(new Piece { Box = new Rectangle(0, 0, l[0].Length, l.Length), On = on, Wide = l[0].Length }), Wide = l[0].Length / (l.Length + 0.5) }); }       // the four that is open at the top, which none of the fonts has
                return forms = o;
            }
        }
        internal sealed class Piece { public Rectangle Box; public bool[] On; public int Wide; }
        static int Far(int a, int b) { return Math.Abs((a >> 16 & 255) - (b >> 16 & 255)) + Math.Abs((a >> 8 & 255) - (b >> 8 & 255)) + Math.Abs((a & 255) - (b & 255)); }
        /// <summary>What stands on the ground of a cell, piece by piece from left to right. What reaches its edge is the frame and not writing.</summary>
        static List<Piece> Pieces(Shot s, Rectangle r, double least)
        {
            r.Intersect(new Rectangle(0, 0, s.W, s.H)); var o = new List<Piece>(); int w = r.Width, h = r.Height; if (w < 6 || h < 6) return o; var many = new Dictionary<int, int>(); for (int y = r.Y; y < r.Bottom; y++) for (int x = r.X; x < r.Right; x++) { int q = s.Px[y * s.W + x] & 0xF8F8F8, n; many.TryGetValue(q, out n); many[q] = n + 1; } int ground = many.OrderByDescending(x => x.Value).First().Key | 0x040404;
            int most = 0; var far = new int[w * h]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int d = Far(s.Px[(y + r.Y) * s.W + x + r.X], ground); far[y * w + x] = d; if (d > most && x > w / 8 && x < w - w / 8 && y > h / 8 && y < h - h / 8) most = d; } if (most < 70) return o; int cut = Math.Max(40, most * 42 / 100); var seen = new bool[w * h]; var stack = new Stack<int>();
            for (int i = 0; i < far.Length; i++) { if (seen[i] || far[i] < cut) continue; var on = new List<int>(); int l = w, t = h, e = -1, b = -1; seen[i] = true; stack.Push(i); while (stack.Count > 0) { int p = stack.Pop(), px = p % w, py = p / w; on.Add(p); if (px < l) l = px; if (px > e) e = px; if (py < t) t = py; if (py > b) b = py; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int nx = px + dx, ny = py + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue; int q = ny * w + nx; if (!seen[q] && far[q] >= cut) { seen[q] = true; stack.Push(q); } } } if (l == 0 || t == 0 || e == w - 1 || b == h - 1 || b - t + 1 < h * least) continue; int bw = e - l + 1, bh = b - t + 1; var m = new bool[bw * bh]; foreach (int p in on) m[(p / w - t) * bw + p % w - l] = true; o.Add(new Piece { Box = new Rectangle(l, t, bw, bh), On = m, Wide = bw }); }
            if (o.Count == 0) return o; int tall = o.Max(p => p.Box.Height); return o.Where(p => p.Box.Height > tall * 0.7).OrderBy(p => p.Box.X).ToList();
        }
        static double[] Ink(Piece p)
        {
            var o = new double[W * H]; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { double x0 = x * (double)p.Box.Width / W, x1 = (x + 1) * (double)p.Box.Width / W, y0 = y * (double)p.Box.Height / H, y1 = (y + 1) * (double)p.Box.Height / H, sum = 0, all = 0; for (int yy = (int)y0; yy < y1 && yy < p.Box.Height; yy++) for (int xx = (int)x0; xx < x1 && xx < p.Box.Width; xx++) { double a = (Math.Min(xx + 1, x1) - Math.Max(xx, x0)) * (Math.Min(yy + 1, y1) - Math.Max(yy, y0)); all += a; if (p.On[yy * p.Wide + xx]) sum += a; } o[y * W + x] = all > 0 ? sum / all : 0; } return o;
        }
        /// <summary>The number in a cell; -1 when nothing stands there, -2 when what stands there is not a number.</summary>
        public static int Read(Shot s, Rectangle cell)
        {
            var l = Pieces(s, cell, 0.2); if (l.Count == 0) return -1; if (l.Count > 6) return -2; long v = 0; foreach (var p in l) { var ink = Ink(p); double wide = p.Box.Width / (double)p.Box.Height, best = 9, next = 9; int n = -1; foreach (var f in Forms()) { double d = Math.Abs(wide - f.Wide) * 0.45; for (int i = 0; i < ink.Length; i++) d += Math.Abs(ink[i] - f.Ink[i]) / ink.Length; if (d < best) { if (f.N != n) next = best; best = d; n = f.N; } else if (d < next && f.N != n) next = d; } if (best > 0.27 || best > 0.17 && next - best < 0.02) return -2; v = v * 10 + n; } return v > 9999999 ? -2 : (int)v;
        }
        /// <summary>The number that a cell shows, told by the other cells of the same board: one page writes all its fives alike. -2 when it looks like none of them, or like two.</summary>
        public static int Like(Shot s, Rectangle cell, IEnumerable<KeyValuePair<Rectangle, int>> known)
        {
            var l = Pieces(s, cell, 0.2); if (l.Count != 1) return -2; var ink = Ink(l[0]); double wide = l[0].Box.Width / (double)l[0].Box.Height, best = 9, next = 9; int n = -2; foreach (var k in known) { var q = Pieces(s, k.Key, 0.2); if (q.Count != 1) continue; var other = Ink(q[0]); double d = Math.Abs(wide - q[0].Box.Width / (double)q[0].Box.Height) * 0.45; for (int i = 0; i < ink.Length; i++) d += Math.Abs(ink[i] - other[i]) / ink.Length; if (d < best) { if (k.Value != n) next = best; best = d; n = k.Value; } else if (d < next && k.Value != n) next = d; } return best < 0.13 && next - best > 0.03 ? n : -2;
        }
        /// <summary>Whether anything at all stands in the cell.</summary>
        public static bool Blank(Shot s, Rectangle cell) { return Pieces(s, cell, 0.12).Count == 0; }
    }

    /// <summary>A board on the screen: where its cells are, and what each of them looks like. The model says roughly where it is; the lines themselves say it to the pixel.</summary>
    sealed class Board
    {
        public Rectangle Box; public int Rows, Cols; public bool Cross; double x0, y0, px, py; public double Sure;        // x0, y0: the middle of the first cell; px, py: from one to the next
        public int Count { get { return Rows * Cols; } } public double Step { get { return Math.Min(px, py); } }
        public Point At(int i) { return new Point((int)Math.Round(x0 + i % Cols * px), (int)Math.Round(y0 + i / Cols * py)); }
        public Rectangle Cell(int i, double part) { var p = At(i); int w = Math.Max(4, (int)(px * part)), h = Math.Max(4, (int)(py * part)); return new Rectangle(p.X - w / 2, p.Y - h / 2, w, h); }
        /// <summary>The cell at a place, or -1.</summary>
        public int Under(Point p) { int c = (int)Math.Round((p.X - x0) / px), r = (int)Math.Round((p.Y - y0) / py); return r < 0 || c < 0 || r >= Rows || c >= Cols ? -1 : r * Cols + c; }

        /// <summary>A board whose lines have been found already.</summary>
        public static Board On(Seek.Found f, bool cross)
        {
            var b = new Board { Rows = cross ? f.Rows + 1 : f.Rows, Cols = cross ? f.Cols + 1 : f.Cols, Cross = cross, px = f.Box.Width / (double)f.Cols, py = f.Box.Height / (double)f.Rows, Sure = 99 }; b.x0 = f.Box.X + (cross ? 0 : b.px / 2); b.y0 = f.Box.Y + (cross ? 0 : b.py / 2); b.Box = f.Box; if (cross) b.Box.Inflate((int)(b.px / 2), (int)(b.py / 2)); return b;
        }
        public static Board Fit(Rectangle guess, int rows, int cols, bool cross, Rectangle screen, bool count = true) { double w = guess.Width / (double)(cross ? cols - 1 : cols), h = guess.Height / (double)(cross ? rows - 1 : rows); var r = guess; r.Inflate((int)(w * 1.3) + 4, (int)(h * 1.3) + 4); r.Intersect(screen); return Fit(Shot.Of(r), guess, rows, cols, cross, count); }
        internal static Board Fit(Shot s, Rectangle guess, int rows, int cols, bool cross, bool count = true)
        {
            var b = new Board { Rows = rows, Cols = cols, Cross = cross }; double pw = guess.Width / (double)(cross ? cols - 1 : cols), ph = guess.Height / (double)(cross ? rows - 1 : rows); if (s == null) throw new Miss("这块画面取不到"); int l = guess.X - s.At.X, t = guess.Y - s.At.Y; var gx = Edges(s, true, t, t + guess.Height); double sx, sy; int nx = cross ? cols : cols + 1, ny = cross ? rows : rows + 1; double ox = l, oy = t, qx = pw, qy = ph;
            sx = Lattice(gx, nx, ref ox, ref qx, 0.13); var gy = Edges(s, false, (int)ox, (int)(ox + qx * (nx - 1))); bool square = Math.Abs(pw / ph - 1) < 0.1; if (square) { double c = t + guess.Height / 2.0; qy = qx; oy = c - qy * (ny - 1) / 2; } sy = Lattice(gy, ny, ref oy, ref qy, square ? 0.03 : 0.13); if (square && Math.Abs(qx / qy - 1) > 0.04) { }
            if (count && nx > 9) { int k = Recount(gx, nx, ref ox, qx); cols += k - nx; nx = k; b.Cols = cols; gy = Edges(s, false, (int)ox, (int)(ox + qx * (nx - 1))); } if (count && ny > 9) { int k = Recount(gy, ny, ref oy, qy); rows += k - ny; ny = k; b.Rows = rows; }
            b.px = qx; b.py = qy; b.x0 = s.At.X + ox + (cross ? 0 : qx / 2); b.y0 = s.At.Y + oy + (cross ? 0 : qy / 2); b.Sure = Math.Min(sx, sy); double hw = cross ? qx * 0.5 : 0, hh = cross ? qy * 0.5 : 0; b.Box = Rectangle.FromLTRB((int)(s.At.X + ox - hw), (int)(s.At.Y + oy - hh), (int)Math.Ceiling(s.At.X + ox + qx * (nx - 1) + hw), (int)Math.Ceiling(s.At.Y + oy + qy * (ny - 1) + hh)); return b;
        }
        /// <summary>On a big board nobody counts the lines right at a glance: a line at the end that is not there goes, one that is there beyond the end comes in.</summary>
        static int Recount(double[] g, int n, ref double at, double step)
        {
            Func<double, double> line = x => { int i = (int)Math.Round(x); double m = 0; for (int k = i - 1; k <= i + 1; k++) if (k >= 0 && k < g.Length) m = Math.Max(m, g[k]); return m; }; Func<double, double> clear = x => line(x) - (line(x - step * 0.5) + line(x + step * 0.5)) / 2; double a = at; var l = Enumerable.Range(1, n - 2).Select(i => line(a + i * step)).OrderBy(v => v).ToList(); double usual = l[l.Count / 2]; int was = n;
            while (n > was - 3 && line(at) < usual * 0.3) { at += step; n--; } while (n > was - 3 && line(at + (n - 1) * step) < usual * 0.3) n--; while (n < was + 3 && at - step >= 0 && clear(at - step) > usual * 0.7) { at -= step; n++; } while (n < was + 3 && at + n * step < g.Length && clear(at + n * step) > usual * 0.7) n++; return n;
        }
        /// <summary>How much changes from one column of the picture to the next, or from one line to the next.</summary>
        static double[] Edges(Shot s, bool across, int from, int to)
        {
            int n = across ? s.W : s.H; from = Math.Max(0, from); to = Math.Min(across ? s.H : s.W, to); var o = new double[n]; if (to <= from) return o; for (int i = 1; i < n - 1; i++) { double sum = 0; for (int k = from; k < to; k++) { int a = across ? s.Px[k * s.W + i - 1] : s.Px[(i - 1) * s.W + k], b = across ? s.Px[k * s.W + i + 1] : s.Px[(i + 1) * s.W + k], c = across ? s.Px[k * s.W + i] : s.Px[i * s.W + k]; sum += Math.Min(60, Math.Max(Gap(a, b), Math.Max(Gap(a, c), Gap(c, b)))); } o[i] = sum / (to - from); } return o;
        }
        static int Gap(int a, int b) { return (Math.Abs((a >> 16 & 255) - (b >> 16 & 255)) + Math.Abs((a >> 8 & 255) - (b >> 8 & 255)) + Math.Abs((a & 255) - (b & 255))) / 3; }
        /// <summary>Finds n lines at equal distances, near where they are said to be. Gives how much stronger the lines are than what lies between them, 0 when there are none to be seen: then what was said stays.</summary>
        static double Lattice(double[] g, int n, ref double at, ref double step, double loose)
        {
            Func<double, double> peak = x => { int i = (int)Math.Round(x); double m = 0; for (int k = i - 1; k <= i + 1; k++) if (k >= 0 && k < g.Length) m = Math.Max(m, g[k]); return m; }; double best = double.MinValue, a = at, p = step, mid = at + step * (n - 1) / 2, strong = 0; double wide = Math.Max(0.25, step / 160); for (double q = step * (1 - loose); q <= step * (1 + loose); q += wide / Math.Max(1, (n - 1) / 6.0)) for (double c = mid - step * 0.95; c <= mid + step * 0.95; c += 1)
                {
                    double x = c - q * (n - 1) / 2; if (x < -2 || x + q * (n - 1) > g.Length + 1) continue; double sum = 0, least = 99, second = 99, between = 0; for (int i = 0; i < n; i++) { double v = peak(x + i * q); sum += v; if (v < least) { second = least; least = v; } else if (v < second) second = v; if (i > 0) between += g[Math.Max(0, Math.Min(g.Length - 1, (int)Math.Round(x + (i - 0.5) * q)))]; } double line = sum / n, gap = between / Math.Max(1, n - 1), beyond = (peak(x - q) + peak(x + n * q)) / 2; double v1 = line + 0.8 * Math.Min(second, line) - 0.7 * gap - 0.35 * Math.Min(beyond, line) - Math.Abs(q / step - 1) * 6 - Math.Abs(c - mid) / step * 1.2; if (v1 > best) { best = v1; a = x; p = q; strong = line - gap; }
                }
            if (strong < 1.2) return 0; Func<double, double> here = x => { int i = (int)Math.Floor(x); double f = x - i; return i < 0 || i + 1 >= g.Length ? 0 : g[i] * (1 - f) + g[i + 1] * f; };       // now to a fraction of a pixel: over thirty small cells a small error adds up
            double top = -1, a2 = a, p2 = p; for (double q = p - 3.0 / (n - 1); q <= p + 3.0 / (n - 1) + 1e-9; q += 0.25 / (n - 1)) for (double x = a - 2.5; x <= a + 2.5; x += 0.25) { double sum = 0; for (int i = 0; i < n; i++) sum += here(x + i * q); sum -= (Math.Abs(x - a) + Math.Abs(q - p) * (n - 1)) * 0.01; if (sum > top) { top = sum; a2 = x; p2 = q; } } at = a2; step = p2; return strong;
        }

        // ---- what a cell looks like ----
        public const int Side = 10;
        /// <summary>The middle of a cell, as a few hundred numbers.</summary>
        public int[] Patch(Shot s, int i, double part, int dx = 0, int dy = 0)
        {
            var r = Cell(i, part); r.Offset(dx - s.At.X, dy - s.At.Y); var o = new int[Side * Side * 3]; for (int y = 0; y < Side; y++) for (int x = 0; x < Side; x++) { int xa = r.X + x * r.Width / Side, xb = Math.Max(xa + 1, r.X + (x + 1) * r.Width / Side), ya = r.Y + y * r.Height / Side, yb = Math.Max(ya + 1, r.Y + (y + 1) * r.Height / Side), red = 0, green = 0, blue = 0, n = 0; for (int yy = Math.Max(0, ya); yy < yb && yy < s.H; yy++) for (int xx = Math.Max(0, xa); xx < xb && xx < s.W; xx++) { int p = s.Px[yy * s.W + xx]; red += p >> 16 & 255; green += p >> 8 & 255; blue += p & 255; n++; } if (n == 0) n = 1; int k = (y * Side + x) * 3; o[k] = red / n; o[k + 1] = green / n; o[k + 2] = blue / n; } return o;
        }
        public static double Far(int[] a, int[] b) { long d = 0; for (int i = 0; i < a.Length; i++) d += Math.Abs(a[i] - b[i]); return d / (double)a.Length; }
        /// <summary>How much of it, 0 to 1, is something else than on the other.</summary>
        public static double Covers(int[] a, int[] b) { int n = 0; for (int i = 0; i < a.Length; i += 3) if (Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]) > 75) n++; return n * 3.0 / a.Length; }
        public static int[] Mean(IList<int[]> l) { var o = new int[l[0].Length]; for (int i = 0; i < o.Length; i++) { long s = 0; foreach (var x in l) s += x[i]; o[i] = (int)(s / l.Count); } return o; }
        public static Color Tone(int[] p) { long r = 0, g = 0, b = 0; for (int i = 0; i < p.Length; i += 3) { r += p[i]; g += p[i + 1]; b += p[i + 2]; } int n = p.Length / 3; return Color.FromArgb((int)(r / n), (int)(g / n), (int)(b / n)); }
        public static double Rough(int[] p) { double d = 0; for (int i = 0; i + 3 < p.Length; i++) if (i / 3 % Side != Side - 1) d += Math.Abs(p[i] - p[i + 3]); return d / p.Length; }
        /// <summary>Puts together what looks alike.</summary>
        public static List<List<int>> Alike(IList<int[]> all, double near) { var o = new List<List<int>>(); for (int i = 0; i < all.Count; i++) { var best = o.Select(g => new { g, d = Far(all[g[0]], all[i]) }).OrderBy(x => x.d).FirstOrDefault(); if (best != null && best.d < near) best.g.Add(i); else o.Add(new List<int> { i }); } return o.OrderByDescending(g => g.Count).ToList(); }
    }
}
