using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;

namespace Yanzi
{
    /// <summary>
    /// What lies over a page that somebody wants to look at: an advertisement, or a box that wants them to sign in, with the page grown dim behind it. A dimmed page gives itself away:
    /// its white has become a grey that is the same everywhere, and nothing on it is brighter than that grey except the thing that lies on top. Its cross often has no name, so it is looked for in the picture.
    /// </summary>
    static class Lid
    {
        public sealed class Found
        {
            public Rectangle Box; public int Dim; public List<Point> Crosses = new List<Point>();       // on the screen. Dim: how bright the white of the page still is
            public override string ToString() { return "dim " + Dim + ", " + Box.X + "," + Box.Y + " " + Box.Width + "x" + Box.Height + ", crosses " + string.Join(" ", Crosses.Select(p => p.X + "," + p.Y)); }
        }
        static int Most(int p) { return Math.Max((p >> 16) & 255, Math.Max((p >> 8) & 255, p & 255)); }
        static int Least(int p) { return Math.Min((p >> 16) & 255, Math.Min((p >> 8) & 255, p & 255)); }
        static int Light(int p) { return (((p >> 16) & 255) * 30 + ((p >> 8) & 255) * 59 + (p & 255) * 11) / 100; }

        /// <summary>Null when nothing lies over the page.</summary>
        public static Found Of(Shot s)
        {
            if (s == null || s.W < 300 || s.H < 200) return null; var greys = new int[256]; int seen = 0; for (int y = 2; y < s.H; y += 5) for (int x = 2; x < s.W; x += 5) { int p = s.Px[y * s.W + x], m = Most(p); seen++; if (m - Least(p) <= 9) greys[m]++; }
            int dim = -1, most = 0; for (int g = 44; g <= 208; g++) { int n = 0; for (int k = g - 3; k <= g + 3; k++) n += greys[k]; if (n > most) { most = n; dim = g; } } if (dim < 0 || most < seen * 0.2) return null;
            int c = Math.Max(6, s.W / 160), w = s.W / c, h = s.H / c; var bright = new bool[w * h]; int all = 0; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int n = 0, of = 0; for (int b = 1; b < c; b += 2) for (int a = 1; a < c; a += 2) { of++; if (Most(s.Px[(y * c + b) * s.W + x * c + a]) > dim + 22) n++; } if (n * 10 >= of * 4) { bright[y * w + x] = true; all++; } }
            if (all == 0) return null; var had = new bool[w * h]; var stack = new Stack<int>(); int best = 0, x0 = 0, y0 = 0, x1 = 0, y1 = 0; for (int i = 0; i < bright.Length; i++)
            {
                if (!bright[i] || had[i]) continue; int n = 0, l = w, t = h, r = 0, u = 0; had[i] = true; stack.Push(i); while (stack.Count > 0) { int k = stack.Pop(), x = k % w, y = k / w; n++; l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); u = Math.Max(u, y); for (int d = 0; d < 4; d++) { int a = x + (d == 0 ? 1 : d == 1 ? -1 : 0), b = y + (d == 2 ? 1 : d == 3 ? -1 : 0); if (a < 0 || b < 0 || a >= w || b >= h) continue; int z = b * w + a; if (bright[z] && !had[z]) { had[z] = true; stack.Push(z); } } }
                if (n > best) { best = n; x0 = l; y0 = t; x1 = r; y1 = u; }
            }
            var box = Rectangle.FromLTRB(x0 * c, y0 * c, (x1 + 1) * c, (y1 + 1) * c); double part = box.Width * (double)box.Height / (s.W * (double)s.H); if (box.Width < s.W / 9 || box.Height < s.H / 9 || part < 0.02 || part > 0.8 || all - best > w * h * 0.12) return null;       // a grey page with white cards has many bright places, a dimmed one has the one that lies on top
            if (box.Bottom >= s.H - 2 * c && box.Height > s.H * 0.6) return null;       // a column or a sheet of paper runs off the page, a box stands free
            int lit = 0; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { if (bright[y * w + x] || x >= x0 - 1 && x <= x1 + 1 && y >= y0 - 1 && y <= y1 + 1) continue; bool any = false; for (int b = 1; b < c && !any; b += 2) for (int a = 1; a < c && !any; a += 2) any = Most(s.Px[(y * c + b) * s.W + x * c + a]) > dim + 60; if (any) lit++; } if (lit * 100 > w * h) return null;       // under a dimmed page the letters are dim as well, on a dark one they are light
            int mid = box.X + box.Width / 2; if (mid < s.W * 0.2 || mid > s.W * 0.8) return null; var f = new Found { Dim = dim, Box = box }; double scale = Math.Max(1, s.W / 1280.0); f.Crosses = Crosses(s, box, scale).Select(p => new Point(p.X + s.At.X, p.Y + s.At.Y)).ToList(); f.Box.Offset(s.At.Location); return f;
        }

        /// <summary>Crosses around the upper right corner of the box, inside and outside, and below its middle: the likeliest one first.</summary>
        static List<Point> Crosses(Shot s, Rectangle box, double scale)
        {
            int far = (int)(110 * scale); var o = new List<KeyValuePair<Point, double>>(); var places = new[] { Rectangle.FromLTRB(box.Right - far, box.Y - far, box.Right + far, box.Y + far), Rectangle.FromLTRB(box.X + box.Width / 2 - (int)(40 * scale), box.Bottom - (int)(10 * scale), box.X + box.Width / 2 + (int)(40 * scale), box.Bottom + far) }; for (int k = 0; k < 2; k++)
            {
                var r = Rectangle.Intersect(places[k], new Rectangle(0, 0, s.W, s.H)); for (int y = r.Y; y < r.Bottom; y++) for (int x = r.X; x < r.Right; x++) for (int h = 5; h <= 20 * scale; h++)
                {
                    double v = Cross(s, x, y, h); if (v <= 0) continue; double away = k == 0 ? Math.Sqrt(Math.Pow(x - box.Right, 2) + Math.Pow(y - box.Y, 2)) / far : 0.8 + Math.Abs(x - box.X - box.Width / 2) / (double)far; o.Add(new KeyValuePair<Point, double>(new Point(x, y), away - Math.Min(0.35, h / (40 * scale)) - v * 0.15));
                }
            }
            var take = new List<Point>(); foreach (var p in o.OrderBy(x => x.Value).Select(x => x.Key)) { if (take.All(q => Math.Abs(q.X - p.X) + Math.Abs(q.Y - p.Y) > 24 * scale)) take.Add(p); if (take.Count == 4) break; } return take;
        }

        /// <summary>How surely two strokes cross here, each of them h long from the middle to its end: 0 is no cross. Along the strokes there is ink, straight up, down, left and right of the middle there is none, and beyond the ends it stops.</summary>
        static double Cross(Shot s, int x, int y, int h)
        {
            int far = h * 3 / 2 + 1; if (x < far || y < far || x + far >= s.W || y + far >= s.H) return 0; Func<int, int, int> at = (dx, dy) => Light(s.Px[(y + dy) * s.W + x + dx]); int ink = at(0, 0), n = Math.Max(3, h * 3 / 5), m = Math.Max(4, h * 9 / 10), ground = (at(n, 0) + at(-n, 0) + at(0, n) + at(0, -n)) / 4, deep = ink - ground; if (Math.Abs(deep) < 55) return 0;
            for (int d = 0; d < 4; d++) { int a = d == 0 ? 1 : d == 1 ? -1 : 0, b = d == 2 ? 1 : d == 3 ? -1 : 0; if (Math.Abs(at(a * n, b * n) - ground) > Math.Abs(deep) * 0.3 || Math.Abs(at(a * m, b * m) - ground) > Math.Abs(deep) * 0.35) return 0; }
            double sum = 0; int ends = 0; for (int d = 0; d < 4; d++)
            {
                int a = d < 2 ? 1 : -1, b = d % 2 == 0 ? 1 : -1; for (int k = 1; k <= 4; k++) { int q = Math.Max(1, h * k * 9 / 40); double v = Math.Max((at(a * q, b * q) - ground) / (double)deep, Math.Max((at(a * q + a, b * q) - ground) / (double)deep, (at(a * q, b * q + b) - ground) / (double)deep)); if (v < 0.42) return 0; sum += Math.Min(1, v); }
                int e = h * 7 / 5 + 1; if ((at(a * e, b * e) - ground) / (double)deep < 0.35) ends++;
            }
            return ends >= 3 ? sum / 16 : 0;
        }
    }
}
