using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Yanzi
{
    /// <summary>
    /// Finds the boards that are drawn with lines in a picture of the screen, without being told where they are. A model that is asked for the place of a board is often wide of the mark;
    /// lines that cross each other at equal distances are not to be mistaken for anything else.
    /// </summary>
    static class Seek
    {
        /// <summary>Box goes from the first line to the last, or to where the lines end when there is no frame. Rows and Cols count the squares between the lines. Cut: a part of it is covered, or out of sight.</summary>
        public sealed class Found { public Rectangle Box; public int Rows, Cols; public double Step; public bool Cut; public double Left, Right, Up, Down;        // how far the lines go on beyond the last one across them, in squares
            /// <summary>Makes it as large as it is said to be, where the lines themselves go on: the outermost line of a board is often one with the frame around it. When they do not say on which side a single row is missing, the place that was guessed says it.</summary>
            public bool Grow(int rows, int cols, Rectangle guess, Rectangle page)
            {
                if (rows < Rows || cols < Cols || rows - Rows > 2 || cols - Cols > 2 || rows == Rows && cols == Cols) return false; double l = Left, r = Right, u = Up, d = Down, x0 = Box.X, y0 = Box.Y; int ny = Rows, nx = Cols; bool one = rows - Rows < 2 && cols - Cols < 2, told = one && guess.Width > 20 && guess.Height > 20; /* one row short, and the lines run on a long way: they have met with something else that stands there */ while (ny < rows) { if (Math.Max(u, d) < 0.6) { if (!told) return false; if (Box.Y - guess.Y > guess.Bottom - Box.Bottom) u = 1; else d = 1; } ny++; if (u >= d) { u--; y0 -= Step; } else d--; } while (nx < cols) { if (Math.Max(l, r) < 0.6) { if (!told) return false; if (Box.X - guess.X > guess.Right - Box.Right) l = 1; else r = 1; } nx++; if (l >= r) { l--; x0 -= Step; } else r--; }
                if (!one && Math.Max(Math.Max(l, r), Math.Max(u, d)) > 0.6 || page.Width > 0 && (x0 < page.X - 4 || y0 < page.Y - 4 || x0 + nx * Step > page.Right + 4 || y0 + ny * Step > page.Bottom + 4)) return false; Rows = ny; Cols = nx; Box = Rectangle.FromLTRB((int)Math.Round(x0), (int)Math.Round(y0), (int)Math.Round(x0 + nx * Step), (int)Math.Round(y0 + ny * Step)); Cut = false; return true;
            }
            public override string ToString() { return Rows + "x" + Cols + " " + Box.X + "," + Box.Y + " " + Box.Width + "x" + Box.Height + (Cut ? " cut " + string.Join("/", new[] { Left, Right, Up, Down }.Select(x => x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))) : ""); } }
        sealed class Line { public double At; public int From, To, Set; public int Long { get { return To - From; } } }

        public static List<Found> Boards(Shot s)
        {
            var o = new List<Found>(); if (s == null || s.W < 60 || s.H < 60) return o; var v = Lines(s, true); var h = Lines(s, false); if (v.Count < 2 || h.Count < 2 || v.Count * (long)h.Count > 6000000) return o;
            var all = v.Concat(h).ToArray(); for (int i = 0; i < all.Length; i++) all[i].Set = i; Func<int, int> top = null; top = i => { while (all[i].Set != i) i = all[i].Set = all[all[i].Set].Set; return i; };
            for (int i = 0; i < v.Count; i++) for (int k = 0; k < h.Count; k++) if (h[k].At >= v[i].From - 5 && h[k].At <= v[i].To + 5 && v[i].At >= h[k].From - 5 && v[i].At <= h[k].To + 5) { int a = top(i), b = top(v.Count + k); if (a != b) all[a].Set = b; }
            foreach (var g in Enumerable.Range(0, all.Length).GroupBy(top)) { var f = Grid(g.Where(i => i < v.Count).Select(i => all[i]).ToList(), g.Where(i => i >= v.Count).Select(i => all[i]).ToList()); if (f == null) continue; f.Box.Offset(s.At.Location); o.Add(f); }
            return o.OrderByDescending(f => f.Box.Width * (long)f.Box.Height).ToList();
        }

        /// <summary>Straight lines and straight edges. One that is broken by a stone or a letter goes on behind it.</summary>
        static List<Line> Lines(Shot s, bool down)
        {
            int n = down ? s.W : s.H, m = down ? s.H : s.W; var o = new List<Line>(); var last = new List<Line>(); var px = s.Px; for (int i = 1; i < n; i++)
            {
                int from = -1, end = -1, on = 0, piece = -1, off = 0; for (int k = 0; k <= m; k++)
                {
                    bool e = false; if (k < m) { int a = down ? px[k * s.W + i - 1] : px[(i - 1) * s.W + k], b = down ? px[k * s.W + i] : px[i * s.W + k]; e = a != b && Math.Abs((a >> 16 & 255) - (b >> 16 & 255)) + Math.Abs((a >> 8 & 255) - (b >> 8 & 255)) + Math.Abs((a & 255) - (b & 255)) > 26; }
                    if (e) { if (piece < 0) piece = k; off = 0; continue; } if (piece >= 0 && ++off <= 2 && k < m) continue;
                    if (piece >= 0) { int to = k - off + (k == m ? 1 : 0), w = to - piece; if (w >= 9) { if (from >= 0 && piece - end <= 46) { end = to; on += w; } else { Put(o, i, from, end, on); from = piece; end = to; on = w; } } piece = -1; off = 0; }
                }
                Put(o, i, from, end, on);
            }
            // The two sides of one line, and the steps of a soft edge, are one line.
            o = o.OrderBy(l => l.At).ToList(); var one = new List<Line>(); var near = new List<double[]>(); foreach (var l in o)
            {
                int hit = -1; for (int i = one.Count - 1; i >= 0; i--) { if (l.At - near[i][1] > 12) { if (l.At - near[i][1] > 60) break; continue; } var a = one[i]; int both = Math.Min(a.To, l.To) - Math.Max(a.From, l.From); if (l.At - near[i][0] <= 12 && both > 0.6 * Math.Min(a.Long, l.Long) && both > 0.35 * Math.Max(a.Long, l.Long)) { hit = i; break; } }
                if (hit < 0) { one.Add(new Line { At = l.At, From = l.From, To = l.To }); near.Add(new[] { l.At, l.At }); } else { var a = one[hit]; a.From = Math.Min(a.From, l.From); a.To = Math.Max(a.To, l.To); near[hit][1] = l.At; a.At = (near[hit][0] + l.At) / 2 - 0.5; }
            }
            return one;
        }
        static void Put(List<Line> o, int at, int from, int end, int on) { if (from >= 0 && end - from >= 44 && on >= (end - from) * 0.5) o.Add(new Line { At = at, From = from, To = end }); }

        /// <summary>How far nearly all of them go beyond the edge. That some go on into something that stands beside the board says nothing.</summary>
        static double Most(IEnumerable<double> l) { var a = l.OrderBy(x => x).ToArray(); return a[a.Length / 4]; }
        /// <summary>Whether lines that touch each other are a board: equal squares, two lines each way at the least.</summary>
        static Found Grid(List<Line> v, List<Line> h)
        {
            if (v.Count < 2 || h.Count < 2) return null; double lv = v.Max(l => l.Long), lh = h.Max(l => l.Long); v = v.Where(l => l.Long >= lv * 0.55).ToList(); h = h.Where(l => l.Long >= lh * 0.55).ToList(); if (v.Count < 2 || h.Count < 2) return null;
            double x0, px, y0, py; int nx, ny; if (!Even(v.Select(l => l.At).ToList(), out x0, out px, out nx) || !Even(h.Select(l => l.At).ToList(), out y0, out py, out ny)) return null;
            if (nx == 1 && ny > 1 && Math.Abs(px / py - 1) > 0.1) return null; if (Math.Abs(px / py - 1) > 0.09) return null; double p = (px + py) / 2, left = Most(h.Select(l => x0 - l.From)), right = Most(h.Select(l => l.To - (x0 + nx * px))), up = Most(v.Select(l => y0 - l.From)), down = Most(v.Select(l => l.To - (y0 + ny * py)));
            bool cut = false; int l0 = 0, r0 = 0, u0 = 0, d0 = 0; Sides(left / px, right / px, ref l0, ref r0, ref cut); Sides(up / py, down / py, ref u0, ref d0, ref cut); x0 -= l0 * px; nx += l0 + r0; y0 -= u0 * py; ny += u0 + d0; if (nx < 2 || ny < 2 || nx > 45 || ny > 45 || p < 11) return null;
            return new Found { Rows = ny, Cols = nx, Step = p, Cut = cut, Left = left / px - l0, Right = right / px - r0, Up = up / py - u0, Down = down / py - d0, Box = Rectangle.FromLTRB((int)Math.Round(x0), (int)Math.Round(y0), (int)Math.Round(x0 + nx * px), (int)Math.Round(y0 + ny * py)) };
        }
        /// <summary>Lines that go on beyond the last one across them by one square on both sides are a board without a frame. On one side only: something lies over the rest of it.</summary>
        static void Sides(double a, double b, ref int first, ref int last, ref bool cut)
        {
            if (a > 0.72 && b > 0.72 && a < 1.3 && b < 1.3) { first = last = 1; return; } if (a > 0.86 && a < 1.14 && b <= 0.16) { first = 1; return; } if (b > 0.86 && b < 1.14 && a <= 0.16) { last = 1; return; } /* the outermost line itself does not show, being the same colour as what lies beside it */ if (a > 0.16 || b > 0.16) cut = true;
        }
        /// <summary>The distance at which the lines follow each other. A few may be missing behind stones, and a few too many are let pass.</summary>
        static bool Even(List<double> l, out double at, out double step, out int n)
        {
            l.Sort(); at = l[0]; step = 0; n = 0; if (l.Count == 2) { step = l[1] - l[0]; n = 1; return step >= 11; } double best = 0; for (int i = 0; i < l.Count; i++) for (int k = i + 1; k < l.Count && k < i + 4; k++)
                {
                    double d = l[k] - l[i]; if (d < 11) continue; double slack = Math.Max(2.2, d * 0.055), a = l[i], q = d; List<double> on = null; for (int turn = 0; turn < 3; turn++) { on = l.Where(x => Math.Abs(x - a - Math.Round((x - a) / q) * q) <= slack).ToList(); if (on.Count < 3) break; double sk = 0, sx = 0, skk = 0, skx = 0; foreach (double x in on) { double t = Math.Round((x - a) / q); sk += t; sx += x; skk += t * t; skx += t * x; } double det = on.Count * skk - sk * sk; if (det < 1e-9) break; q = (on.Count * skx - sk * sx) / det; a = (sx - q * sk) / on.Count; } if (on == null || on.Count < 3 || q < 11) continue;
                    var ks = on.Select(x => (int)Math.Round((x - a) / q)).Distinct().OrderBy(x => x).ToList(); int lo = ks[0], hi = ks[ks.Count - 1]; while (ks.Count > 3 && !ks.Contains(lo + 1)) { ks.RemoveAt(0); lo = ks[0]; } while (ks.Count > 3 && !ks.Contains(hi - 1)) { ks.RemoveAt(ks.Count - 1); hi = ks[ks.Count - 1]; } double full = ks.Count / (double)(hi - lo + 1), used = ks.Count / (double)l.Count; if (full < 0.6 || used < 0.5) continue; double worth = ks.Count * full * full; if (worth > best + 0.01) { best = worth; at = a + lo * q; step = q; n = hi - lo; }
                }
            return best > 0;
        }
    }
}
