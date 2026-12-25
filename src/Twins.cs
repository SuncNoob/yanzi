using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Yanzi
{
    /// <summary>Which pictures of a folder show the very same: a smaller copy, one that was pressed harder, one that was saved in another format or turned. They are compared by what can be seen in them, not by their names.</summary>
    static class Twins
    {
        internal sealed class Face { public string Name, Path; public int W, H, Turn; public long Size; public byte[] Dots; public bool Flat; }
        const int Grid = 128, Wide = 512;
        /// <summary>Whether somebody asks for it: it takes a moment, so a folder is not looked at like this every time.</summary>
        internal static volatile bool Wanted;

        static byte[] Pixels(byte[] b, int w, int h)
        {
            var i = new BitmapImage(); i.BeginInit(); i.StreamSource = new MemoryStream(b); i.CacheOption = BitmapCacheOption.OnLoad; i.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; i.DecodePixelWidth = w; i.DecodePixelHeight = h; i.EndInit(); i.Freeze(); var c = new FormatConvertedBitmap(i, PixelFormats.Bgra32, null, 0); var px = new byte[w * h * 4]; c.CopyPixels(px, w * 4, 0); return px;
        }

        /// <summary>How bright it is, dot by dot, the right way up; each dot is the mean of four.</summary>
        static byte[] Grey(Face f, int w, int h)
        {
            bool lies = f.Turn == 6 || f.Turn == 8; int dw = lies ? h : w, dh = lies ? w : h; var px = Pixels(Paper.Bytes(f.Path, 80000000), dw * 2, dh * 2); var g = new byte[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int fx = x, fy = y; if (f.Turn == 3) { fx = dw - 1 - x; fy = dh - 1 - y; } else if (f.Turn == 6) { fx = y; fy = dh - 1 - x; } else if (f.Turn == 8) { fx = dw - 1 - y; fy = x; } int sum = 0; for (int v = 0; v < 2; v++) for (int u = 0; u < 2; u++) { int p = ((fy * 2 + v) * dw * 2 + fx * 2 + u) * 4, a = px[p + 3]; sum += ((px[p] * 29 + px[p + 1] * 150 + px[p + 2] * 77 >> 8) * a + 255 * (255 - a)) / 255; } g[y * w + x] = (byte)(sum / 4); } return g;
        }

        /// <summary>Place by place, whether the same thing is drawn in both: 1 is the same everywhere, 0 something else in one place. Making a picture smaller or pressing it blurs a digit, but it stays that digit.</summary>
        internal static double Alike(Face a, Face b, ConcurrentDictionary<string, byte[]> kept)
        {
            int w = Math.Max(64, Math.Min(560, Math.Min(a.W, b.W) / 2)), h = Math.Max(64, Math.Min(1200, (int)Math.Round(w * (double)a.H / a.W))); byte[] p, q; Func<Face, byte[]> grey = f => kept.GetOrAdd(f.Path + "|" + w + "|" + h, k => Grey(f, w, h)); try { p = grey(a); q = grey(b); } catch (IOException) { return 0; } catch (NotSupportedException) { return 0; } catch (UnauthorizedAccessException) { return 0; } catch (InvalidOperationException) { return 0; } catch (ArgumentException) { return 0; }
            const int size = 10; double worst = 1; for (int y = 0; y + size <= h; y += size / 2) for (int x = 0; x + size <= w; x += size / 2)
                {
                    double sa = 0, sb = 0, aa = 0, bb = 0, ab = 0; for (int v = 0; v < size; v++) for (int u = 0; u < size; u++) { double m = p[(y + v) * w + x + u], n = q[(y + v) * w + x + u]; sa += m; sb += n; aa += m * m; bb += n * n; ab += m * n; }
                    const double k = size * size; double va = aa / k - sa * sa / k / k, vb = bb / k - sb * sb / k / k; if (Math.Max(va, vb) < 400) continue; worst = Math.Min(worst, (ab / k - sa * sb / k / k) / Math.Sqrt(Math.Max(va, 1) * Math.Max(vb, 1)));
                }
            return worst;
        }

        /// <summary>A picture as 128 by 128 dots, each the mean of what lies in its place. Null when it cannot be read.</summary>
        internal static Face Of(string path)
        {
            try
            {
                byte[] b = Paper.Bytes(path, 80000000); int turn = 1, w, h; using (var s = new MemoryStream(b)) { var f = BitmapFrame.Create(s, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None); w = f.PixelWidth; h = f.PixelHeight; try { var m = f.Metadata as BitmapMetadata; object v = m == null ? null : m.GetQuery("/app1/ifd/{ushort=274}"); if (v is ushort) turn = (ushort)v; } catch (NotSupportedException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } }
                var px = Pixels(b, Wide, Wide);
                var sum = new int[Grid * Grid * 3]; int cell = Wide / Grid; for (int y = 0; y < Wide; y++) for (int x = 0; x < Wide; x++) { int p = (y * Wide + x) * 4, a = px[p + 3], q = (y / cell * Grid + x / cell) * 3; for (int k = 0; k < 3; k++) sum[q + k] += (px[p + k] * a + 255 * (255 - a)) / 255; }
                var dots = new byte[sum.Length]; for (int y = 0; y < Grid; y++) for (int x = 0; x < Grid; x++) { int fx = x, fy = y; if (turn == 3) { fx = Grid - 1 - x; fy = Grid - 1 - y; } else if (turn == 6) { fx = y; fy = Grid - 1 - x; } else if (turn == 8) { fx = Grid - 1 - y; fy = x; } for (int k = 0; k < 3; k++) dots[(y * Grid + x) * 3 + k] = (byte)(sum[(fy * Grid + fx) * 3 + k] / (cell * cell)); }
                return new Face { Name = Path.GetFileName(path), Path = path, Turn = turn, W = turn == 6 || turn == 8 ? h : w, H = turn == 6 || turn == 8 ? w : h, Size = b.Length, Dots = dots, Flat = Even(dots) };
            }
            catch (NotSupportedException) { return null; } catch (FormatException) { return null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } catch (OverflowException) { return null; } catch (System.Runtime.InteropServices.COMException) { return null; }
        }

        /// <summary>How far two pictures are apart with so many dots on each side: on the whole, and in the one place where they differ most. A spoon that lies there in one of them is a small part of the whole and much in its place.</summary>
        internal static double[] Apart(Face a, Face b, int side)
        {
            int n = Grid / side; double all = 0, most = 0; for (int y = 0; y < side; y++) for (int x = 0; x < side; x++) { int d = 0; for (int k = 0; k < 3; k++) { int sum = 0; for (int v = 0; v < n; v++) for (int h = 0; h < n; h++) { int i = ((y * n + v) * Grid + x * n + h) * 3 + k; sum += a.Dots[i] - b.Dots[i]; } d = Math.Max(d, Math.Abs(sum) / (n * n)); } all += d; most = Math.Max(most, d); } return new[] { all / (side * side), most };
        }

        /// <summary>At first sight the same. Pressing a picture hard moves all its colours a little; another thing in it moves a few dots, and the rest not at all.</summary>
        static bool Near(Face a, Face b)
        {
            if (Math.Abs((double)a.W / a.H / ((double)b.W / b.H) - 1) > 0.02) return false; int small = Math.Min(Math.Min(a.W, a.H), Math.Min(b.W, b.H)); var d = Apart(a, b, 32); if (d[0] > 7 || d[1] > (small < 160 ? 28 : 20)) return false; var f = Apart(a, b, small < 160 ? 32 : small < 640 ? 64 : 128); return f[1] <= 48 && (a.Flat || f[1] <= 12 || f[1] <= 40 * Math.Max(f[0], 0.25));
        }

        /// <summary>2: the very same. 0: another one. 1: a sheet, a screenshot whose writing is too small in one of them to say; two receipts from one form differ in a few digits only. Measured on photographs pressed to a tenth and shrunk to a twelfth, and on pages of writing with one digit changed.</summary>
        internal static int Kin(Face a, Face b, ConcurrentDictionary<string, byte[]> kept)
        {
            if (!Near(a, b)) return 0; double r = Alike(a, b, kept); bool size = Math.Abs(a.W - b.W) <= a.W * 0.02; if (!a.Flat && !b.Flat) return r >= (size ? 0.7 : 0.3) ? 2 : 0; return r >= 0.9 ? 2 : r < (size ? 0.7 : 0.45) ? 0 : 1;
        }

        /// <summary>Much of it is one and the same light colour: paper, a screenshot.</summary>
        static bool Even(byte[] dots) { var n = new int[4096]; for (int i = 0; i < Grid * Grid; i++) if (Math.Min(dots[i * 3], Math.Min(dots[i * 3 + 1], dots[i * 3 + 2])) >= 192) n[(dots[i * 3] >> 4) << 8 | (dots[i * 3 + 1] >> 4) << 4 | dots[i * 3 + 2] >> 4]++; return n.Max() * 10 > Grid * Grid * 3; }

        /// <summary>The groups of pictures that are one and the same, the clearest of each at its head; those of which it cannot be said; and how many could be read.</summary>
        internal static List<List<Face>> Groups(IEnumerable<string> paths, int most, List<Face[]> doubts, out int looked)
        {
            var l = paths.ToArray(); var f = new Face[l.Length]; long until = Clock.Ms + most; var many = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount - 1) }; Parallel.For(0, l.Length, many, i => { if (Clock.Ms < until) f[i] = Of(l[i]); }); looked = f.Count(x => x != null);
            var o = new List<List<Face>>(); var kept = new ConcurrentDictionary<string, byte[]>(); var rest = f.Where(x => x != null).OrderByDescending(x => (long)x.W * x.H).ThenByDescending(x => x.Size).ThenBy(x => x.Name.Length).ToList(); until = Clock.Ms + most;
            while (rest.Count > 0)
            {
                var heads = new List<List<Face>>(); var pairs = new List<KeyValuePair<List<Face>, Face>>(); foreach (var x in rest) { var into = heads.FirstOrDefault(g => Near(g[0], x)); if (into == null) heads.Add(new List<Face> { x }); else pairs.Add(new KeyValuePair<List<Face>, Face>(into, x)); }
                var kin = new int[pairs.Count]; bool late = Clock.Ms > until; Parallel.For(0, pairs.Count, many, i => { kin[i] = late ? 1 : Kin(pairs[i].Key[0], pairs[i].Value, kept); }); o.AddRange(heads); rest = new List<Face>();
                for (int i = 0; i < pairs.Count; i++) if (kin[i] == 2) pairs[i].Key.Add(pairs[i].Value); else { if (kin[i] == 1) doubts.Add(new[] { pairs[i].Key[0], pairs[i].Value }); if (late) o.Add(new List<Face> { pairs[i].Value }); else rest.Add(pairs[i].Value); }
            }
            return o;
        }

        /// <summary>What is to be said about the pictures of a folder. Null when there are fewer than two.</summary>
        internal static string About(IEnumerable<string> paths)
        {
            var l = paths.ToList(); if (l.Count < 2) return null; int looked; var doubts = new List<Face[]>(); var all = Groups(l, 6000, doubts, out looked); var same = all.Where(g => g.Count > 1).ToList(); Func<Face, string> told = x => x.Name + "（" + x.W + "×" + x.H + "，" + Stuff.Told(x.Size) + "）"; string left = looked < l.Count ? "。还有 " + (l.Count - looked) + " 张读不出来，没有比" : ""; if (doubts.Count > 0) left = "。看着像同一张、但是字太小程序比不准的有 " + doubts.Count + " 对，没有算在同一张里：" + string.Join("；", doubts.Take(20).Select(x => told(x[0]) + " 和 " + told(x[1]))) + "。这几对先把两张都 read 一遍，号码、日期、金额全一样才算同一张，对不出来就留着，告诉他" + left;
            if (same.Count == 0) return "程序把 " + looked + " 张图的画面两两比过了：没有两张是同一张" + left; return "程序把 " + looked + " 张图的画面两两比过了，缩小的、压过的、换了格式的都算在内，不看名字。同一张的有 " + same.Count + " 组，每组第一张最清楚，后面的是多出来的，一共多出 " + same.Sum(g => g.Count - 1) + " 张：" + string.Join("；", same.Take(40).Select(g => string.Join(" ＝ ", g.Select(told)))) + "。别的 " + all.Count(g => g.Count == 1) + " 张各是各的，名字像、画面像的也不是同一张" + left;
        }
    }
}
