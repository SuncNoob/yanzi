using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>Two things that are done to a photograph with scissors and a fine brush: an edge is cut off, and the small print a camera has put into a corner is painted over with what lies around it. Only the strokes themselves are touched.</summary>
    static class Wipe
    {
        internal static readonly Regex Edge = new Regex(@"(?:裁掉|裁去|去掉|切掉|剪掉|删掉|截掉|去除|、|,|，|和|再)?\s*(?:图片?|照片)?的?\s*(?<v>最?[上下左右顶底](?:面|方|边|侧|部|端)|最[上下左右])\s*的?\s*(?>(?<n>\d+(?:\.\d+)?)\s*(?<u>%|％|像素|px)?)(?!\s*[x×*\d])", RegexOptions.IgnoreCase),
            Print = new Regex(@"(?:抹掉|抹去|抹除|去掉|去除|擦掉|擦除|消掉|消除|除掉|清掉|遮掉|盖掉)\s*(?:图片?上?|照片上?)?的?\s*(?<v>左上|右上|左下|右下|上[面边方]|下[面边方]|底部|顶部|正?中间)[角处]?\s*(?:的|上的|里的|那)?\s*(?:(?<w>\d+(?:\.\d+)?)\s*(?<p>%|％)?\s*[x×*]\s*(?<h>\d+(?:\.\d+)?)\s*(?:%|％|px|像素)?)?\s*(?:的|上的)?\s*(?:一?[行串个块])?(?:拍摄|小|橙色|黄色|白色|红色)*的?(?:日期|时间戳?|文字|小字|字样?|数字|戳记?|标记|印记|「[^」]*」)*(?:和时间)?");

        /// <summary>The picture without so much of its edges.</summary>
        internal static Rectangle Left(Size all, string how)
        {
            int l = 0, t = 0, r = all.Width, b = all.Height; foreach (Match m in Edge.Matches(how)) { double n = double.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture); string v = m.Groups["v"].Value; bool tall = v.IndexOfAny("上下顶底".ToCharArray()) >= 0; int c = (int)Math.Round(m.Groups["u"].Success && "%％".Contains(m.Groups["u"].Value) ? n / 100 * (tall ? all.Height : all.Width) : n); if (v.IndexOfAny("上顶".ToCharArray()) >= 0) t += c; else if (v.IndexOfAny("下底".ToCharArray()) >= 0) b -= c; else if (v.Contains("左")) l += c; else r -= c; } if (r - l < 20 || b - t < 20) throw new Miss("这样裁就不剩什么了，原图是 " + all.Width + "×" + all.Height); return new Rectangle(l, t, r - l, b - t);
        }

        static float[] Far(float[] a, int w, int h, int r, bool most)
        {
            var one = new float[a.Length]; var two = new float[a.Length]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float v = a[y * w + x]; for (int k = Math.Max(0, x - r); k <= Math.Min(w - 1, x + r); k++) { float c = a[y * w + k]; if (most ? c > v : c < v) v = c; } one[y * w + x] = v; }
            for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) { float v = one[y * w + x]; for (int k = Math.Max(0, y - r); k <= Math.Min(h - 1, y + r); k++) { float c = one[k * w + x]; if (most ? c > v : c < v) v = c; } two[y * w + x] = v; } return two;
        }
        static bool[] Wider(bool[] m, int w, int h, int r) { var o = new bool[m.Length]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (m[y * w + x]) for (int b = Math.Max(0, y - r); b <= Math.Min(h - 1, y + r); b++) for (int a = Math.Max(0, x - r); a <= Math.Min(w - 1, x + r); a++) if ((a - x) * (a - x) + (b - y) * (b - y) <= r * r + 1) o[b * w + a] = true; return o; }

        sealed class Blot { public int X0, X1, Y0, Y1, Dots; public int High { get { return Y1 - Y0 + 1; } } public int Broad { get { return X1 - X0 + 1; } } }
        /// <summary>The pieces that hang together, and which piece each dot belongs to.</summary>
        static List<Blot> Pieces(bool[] m, int w, int h, int[] whose)
        {
            var o = new List<Blot>(); var todo = new Stack<int>(); for (int s = 0; s < m.Length; s++) if (m[s] && whose[s] == 0)
            {
                var b = new Blot { X0 = w, Y0 = h, X1 = 0, Y1 = 0 }; o.Add(b); whose[s] = o.Count; todo.Push(s); while (todo.Count > 0) { int i = todo.Pop(), x = i % w, y = i / w; b.Dots++; b.X0 = Math.Min(b.X0, x); b.X1 = Math.Max(b.X1, x); b.Y0 = Math.Min(b.Y0, y); b.Y1 = Math.Max(b.Y1, y); for (int c = Math.Max(0, y - 1); c <= Math.Min(h - 1, y + 1); c++) for (int a = Math.Max(0, x - 1); a <= Math.Min(w - 1, x + 1); a++) { int j = c * w + a; if (m[j] && whose[j] == 0) { whose[j] = o.Count; todo.Push(j); } } }
            } return o;
        }
        /// <summary>The strokes of a line of small print: signs of one colour and nearly one height, side by side, and hardly anything of that colour elsewhere. Null when there is no such thing.</summary>
        static bool[] Strokes(float[][] c0, int w, int h, int size, out Rectangle box)
        {
            box = Rectangle.Empty; int n = w * h, r = Math.Max(5, size / 45); var c = c0.Select(x => Calm(x, w, h)).ToArray(); var light = new float[n]; var vivid = new float[n]; for (int i = 0; i < n; i++) { light[i] = 0.3f * c[2][i] + 0.59f * c[1][i] + 0.11f * c[0][i]; vivid[i] = Math.Max(c[0][i], Math.Max(c[1][i], c[2][i])) - Math.Min(c[0][i], Math.Min(c[1][i], c[2][i])); }
            var open = Far(Far(light, w, h, r, false), w, h, r, true); var close = Far(Far(light, w, h, r, true), w, h, r, false); var calm = Far(Far(vivid, w, h, r, false), w, h, r, true); var score = new float[n]; for (int i = 0; i < n; i++) score[i] = Math.Max(Math.Max(light[i] - open[i], close[i] - light[i]), vivid[i] - calm[i]);
            var ways = new List<Func<int, bool>> { i => c[2][i] > 150 && c[2][i] - c[0][i] > 70 && c[2][i] > c[1][i] - 12 && score[i] > 24, i => Math.Min(c[0][i], Math.Min(c[1][i], c[2][i])) > 190 && light[i] - open[i] > 26, i => Math.Max(c[0][i], Math.Max(c[1][i], c[2][i])) < 70 && close[i] - light[i] > 26 };       // what cameras print: orange, yellow, red; white; black
            var bins = new int[4096]; for (int i = 0; i < n; i++) if (score[i] > 45) bins[(int)c[2][i] / 16 * 256 + (int)c[1][i] / 16 * 16 + (int)c[0][i] / 16]++; foreach (int b in Enumerable.Range(0, 4096).Where(b => bins[b] > 20).OrderByDescending(b => bins[b]).Take(6)) { int q = b / 256 * 16 + 8, g = b / 16 % 16 * 16 + 8, l = b % 16 * 16 + 8; ways.Add(i => { double x = c[2][i] - q, y = c[1][i] - g, z = c[0][i] - l; return score[i] > 28 && x * x + y * y + z * z < 60 * 60; }); }
            bool[] best = null; double good = 0; foreach (var way in ways)
            {
                var m = new bool[n]; int total = 0; for (int i = 0; i < n; i++) if (way(i)) { m[i] = true; total++; } if (total < 40) continue; var whose = new int[n]; var all = Pieces(m, w, h, whose); var signs = all.Where(b => b.Dots > 5 && b.High >= Math.Max(6, size / 110) && b.High <= size / 9 && b.Broad <= b.High * 7).OrderBy(b => b.X0).ToList(); foreach (var first in signs)
                {
                    var line = new List<Blot> { first }; double high = first.High; foreach (var b in signs) if (b != first && b.X0 >= first.X0 && b.High > high * 0.55 && b.High < high * 1.6 && Math.Min(b.Y1, first.Y1) - Math.Max(b.Y0, first.Y0) > high * 0.4 && b.X0 - line.Max(x => x.X1) < high * 2.2) line.Add(b); if (line.Count < 4 && line.Sum(x => x.Broad) < high * 3.2) continue;
                    int x0 = line.Min(b => b.X0), x1 = line.Max(b => b.X1), y0 = line.Min(b => b.Y0), y1 = line.Max(b => b.Y1), dots = 0; for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if (m[y * w + x]) dots++; double full = dots / (double)((x1 - x0 + 1) * (y1 - y0 + 1)), alone = dots / (double)total, worth = dots * alone * Math.Min(1, line.Count / 6.0); if (full < 0.08 || full > 0.72 || alone < 0.3 || worth <= good) continue;
                    good = worth; int side = (int)(high * 0.8); x0 = Math.Max(0, x0 - side); x1 = Math.Min(w - 1, x1 + side); y0 = Math.Max(0, y0 - 2); y1 = Math.Min(h - 1, y1 + 2); best = new bool[n]; for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) best[y * w + x] = m[y * w + x]; box = Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
                }
            }
            if (best == null) return null; int stroke = Math.Max(2, box.Height / 11); var room = Rectangle.Intersect(new Rectangle(0, 0, w, h), Rectangle.Inflate(box, 2 * stroke + 2, 2 * stroke + 2)); var calmly = new List<float>(); for (int i = 0; i < n; i += 3) if (!room.Contains(i % w, i / w)) calmly.Add(score[i]); calmly.Sort(); double usual = Math.Max(12, calmly.Count == 0 ? 12 : calmly[(int)(calmly.Count * 0.97)] + 3);       // what stands out more than the grain does elsewhere belongs to the signs, whatever its shade
            var near = Wider(best, w, h, 2 * stroke); for (int y = room.Top; y < room.Bottom; y++) for (int x = room.Left; x < room.Right; x++) { int i = y * w + x; if (score[i] > usual || near[i] && score[i] > 12 && score[i] > usual * 0.7) best[i] = true; }
            var all1 = Enumerable.Range(0, n).Where(i => best[i]).OrderByDescending(i => score[i]).ToList(); var rim = Wider(best, w, h, 2 * stroke); var ink = new double[3]; var ground = new double[3]; int half = Math.Max(1, all1.Count / 3), free = 0; foreach (int i in all1.Take(half)) for (int z = 0; z < 3; z++) ink[z] += c[z][i] / half; for (int y = room.Top; y < room.Bottom; y++) for (int x = room.Left; x < room.Right; x++) if (!rim[y * w + x]) { free++; for (int z = 0; z < 3; z++) ground[z] += c[z][y * w + x]; }
            if (free > 20) { double far = 0; for (int z = 0; z < 3; z++) { ground[z] /= free; far += (ink[z] - ground[z]) * (ink[z] - ground[z]); } if (far > 900) for (int y = room.Top; y < room.Bottom; y++) for (int x = room.Left; x < room.Right; x++) { int i = y * w + x; if (best[i] || !rim[i]) continue; double t = 0; for (int z = 0; z < 3; z++) t += (c[z][i] - ground[z]) * (ink[z] - ground[z]) / far; if (t > 0.2) best[i] = true; } }
            return Wider(best, w, h, Math.Max(2, stroke / 2 + 1) + (usual <= 12.5 ? 3 : 0));       /* on calm ground the faintest rim would show */
        }
        static float[] Calm(float[] a, int w, int h) { var o = new float[a.Length]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float s = 0; int n = 0; for (int b = Math.Max(0, y - 1); b <= Math.Min(h - 1, y + 1); b++) for (int d = Math.Max(0, x - 1); d <= Math.Min(w - 1, x + 1); d++) { int k = b == y && d == x ? 3 : 1; s += k * a[b * w + d]; n += k; } o[y * w + x] = s / n; } return o; }

        /// <summary>The small print in that corner is painted over. Says what was done.</summary>
        internal static string Off(Bitmap p, Match how)
        {
            string v = how.Groups["v"].Value; bool wide = !(v.Contains("左") || v.Contains("右")); double fw = v.Contains("中间") ? 0.7 : wide ? 1 : 0.46, fh = v.Contains("中间") ? 0.3 : 0.16; int w = (int)(p.Width * fw), h = (int)(p.Height * fh); if (how.Groups["w"].Success) { bool part = how.Groups["p"].Success; double a = double.Parse(how.Groups["w"].Value, CultureInfo.InvariantCulture), b = double.Parse(how.Groups["h"].Value, CultureInfo.InvariantCulture); w = (int)(part ? p.Width * a / 100 : a); h = (int)(part ? p.Height * b / 100 : b); }
            w = Math.Max(40, Math.Min(p.Width, w)); h = Math.Max(24, Math.Min(p.Height, h)); int left = v.Contains("左") ? 0 : v.Contains("右") ? p.Width - w : (p.Width - w) / 2, top = v.Contains("上") || v.Contains("顶") ? 0 : v.Contains("中间") ? (p.Height - h) / 2 : p.Height - h; var part1 = new Rectangle(left, top, w, h); double k = Math.Max(1.0, Math.Min(p.Width, p.Height) / 900.0);
            var data = p.LockBits(part1, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb); try
            {
                int line = w * 4; var raw = new byte[line * h]; for (int y = 0; y < h; y++) Marshal.Copy(data.Scan0 + y * data.Stride, raw, y * line, line);       // the last row ends where the picture ends
                int sw = (int)(w / k), sh = (int)(h / k); var c = new[] { new float[sw * sh], new float[sw * sh], new float[sw * sh] }; for (int y = 0; y < sh; y++) for (int x = 0; x < sw; x++) { int ay = (int)(y * k), by1 = Math.Max(ay + 1, Math.Min(h, (int)((y + 1) * k))), ax = (int)(x * k), bx1 = Math.Max(ax + 1, Math.Min(w, (int)((x + 1) * k))); for (int z = 0; z < 3; z++) { int sum = 0; for (int yy = ay; yy < by1; yy++) for (int xx = ax; xx < bx1; xx++) sum += raw[yy * line + xx * 4 + z]; c[z][y * sw + x] = sum / (float)((by1 - ay) * (bx1 - ax)); } }
                Rectangle box; var some = Strokes(c, sw, sh, (int)(Math.Min(p.Width, p.Height) / k), out box); if (some == null) throw new Miss("在" + (v.Contains("中间") ? "中间" : v + (wide ? "" : "角")) + "没有找到像日期那样的一行小字，图没有动。看一眼它在哪个角，或者用 裁掉下边 10% 把那一条裁掉"); int bx = Math.Max(0, (int)(box.X * k) - 12), by = Math.Max(0, (int)(box.Y * k) - 12), ex = Math.Min(w, (int)(box.Right * k) + 13), ey = Math.Min(h, (int)(box.Bottom * k) + 13), bw = ex - bx, bh = ey - by;
                var mask = new bool[bw * bh]; for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) { int a = Math.Min(sw - 1, (int)((x + bx) / k)), b = Math.Min(sh - 1, (int)((y + by) / k)); mask[y * bw + x] = some[b * sw + a]; } if (k > 1) mask = Wider(mask, bw, bh, 2);
                var f = new[] { new float[bw * bh], new float[bw * bh], new float[bw * bh] }; for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) for (int z = 0; z < 3; z++) f[z][y * bw + x] = raw[(y + by) * line + (x + bx) * 4 + z]; Fill(f, mask, bw, bh);
                for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) if (mask[y * bw + x]) for (int z = 0; z < 3; z++) raw[(y + by) * line + (x + bx) * 4 + z] = (byte)Math.Max(0, Math.Min(255, f[z][y * bw + x])); for (int y = 0; y < h; y++) Marshal.Copy(raw, y * line, data.Scan0 + y * data.Stride, line); return "抹掉了" + (v.Contains("中间") ? "中间" : v + (wide ? "" : "角")) + "的一行小字（" + (int)(box.Width * k) + "×" + (int)(box.Height * k) + " 像素），底下照着周围补上了";
            } finally { p.UnlockBits(data); }
        }

        /// <summary>What is covered is filled from its rim inwards, then given the grain of its surroundings, so that it does not look like a smear.</summary>
        static void Fill(float[][] f, bool[] mask, int w, int h)
        {
            int n = w * h; var known = mask.Select(x => !x).ToArray(); var whole = f.Select(x => (float[])x.Clone()).ToArray(); var left = Enumerable.Range(0, n).Where(i => mask[i]).ToList(); while (left.Count > 0)
            {
                var done = new List<int>(); foreach (int i in left)
                {
                    int x = i % w, y = i / w; bool rim = x > 0 && known[i - 1] || x < w - 1 && known[i + 1] || y > 0 && known[i - w] || y < h - 1 && known[i + w]; if (!rim) continue; double s = 0; var v = new double[3]; for (int b = Math.Max(0, y - 5); b <= Math.Min(h - 1, y + 5); b++) for (int a = Math.Max(0, x - 5); a <= Math.Min(w - 1, x + 5); a++) { int j = b * w + a; if (!known[j]) continue; double d = 1.0 / ((a - x) * (a - x) + (b - y) * (b - y)); s += d; for (int z = 0; z < 3; z++) v[z] += d * f[z][j]; } if (s == 0) continue; for (int z = 0; z < 3; z++) f[z][i] = (float)(v[z] / s); done.Add(i);
                }
                if (done.Count == 0) break; foreach (int i in done) known[i] = true; var gone = new HashSet<int>(done); left = left.Where(i => !gone.Contains(i)).ToList();
            }
            var all = Enumerable.Range(0, n).Where(i => mask[i]).ToArray(); for (int turn = 0; turn < 24; turn++) foreach (int i in all) { int x = i % w, y = i / w; for (int z = 0; z < 3; z++) { float s = 0; int c = 0; if (x > 0) { s += f[z][i - 1]; c++; } if (x < w - 1) { s += f[z][i + 1]; c++; } if (y > 0) { s += f[z][i - w]; c++; } if (y < h - 1) { s += f[z][i + w]; c++; } f[z][i] = s / c; } }
            var free = Enumerable.Range(0, n).Where(i => { int x = i % w, y = i / w; return !mask[i] && x > 1 && x < w - 2 && y > 1 && y < h - 2 && !mask[i - 1] && !mask[i + 1] && !mask[i - w] && !mask[i + w]; }).ToArray(); if (free.Length < 50) return; var luck = new Random(7); int dx = 0, dy = 0, run = 0; foreach (int i in all)       // the grain comes in small runs, so that blades of grass stay blades of grass
            {
                if (run-- <= 0) { int j0 = free[luck.Next(free.Length)]; dx = j0 % w - i % w; dy = j0 / w - i / w; run = 6; } int x = i % w + dx, y = i / w + dy; if (x < 2 || x > w - 3 || y < 2 || y > h - 3 || mask[y * w + x]) { int j0 = free[luck.Next(free.Length)]; x = j0 % w; y = j0 / w; } int j = y * w + x; for (int z = 0; z < 3; z++) { float mean = 0; for (int b = -2; b <= 2; b++) for (int a = -2; a <= 2; a++) mean += whole[z][j + b * w + a]; mean /= 25; float g = whole[z][j] - mean; if (Math.Abs(g) < 60) f[z][i] += g; }
            }
        }
    }
}
