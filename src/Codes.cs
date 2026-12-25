using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;

namespace Yanzi
{
    /// <summary>
    /// The square codes people point their telephones at. Every one in a picture is read, also when it is turned, photographed from the side or partly covered, and new ones are drawn. It is all worked out here: nothing is asked and nothing is sent.
    /// </summary>
    static class Codes
    {
        // By version, 1 to 40, for the four levels of repair L M Q H: how many bytes for repair each block has, and how many blocks there are.
        static readonly int[][] own =
        {
            new[] { 0, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
            new[] { 0, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28 },
            new[] { 0, 13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 },
            new[] { 0, 17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 }
        }, blocks =
        {
            new[] { 0, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25 },
            new[] { 0, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49 },
            new[] { 0, 1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68 },
            new[] { 0, 1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81 }
        };
        static readonly int[] named = { 1, 0, 3, 2 };       // the number each level has inside the code
        static readonly byte[] exp = new byte[512], log = new byte[256];
        static Codes() { int x = 1; for (int i = 0; i < 255; i++) { exp[i] = (byte)x; log[x] = (byte)i; x <<= 1; if ((x & 256) != 0) x ^= 0x11D; } for (int i = 255; i < 512; i++) exp[i] = exp[i - 255]; }
        static int Mul(int a, int b) { return a == 0 || b == 0 ? 0 : exp[log[a] + log[b]]; }

        /// <summary>How many bytes there are in a code of this version, those for repair counted in.</summary>
        static int Room(int v) { int r = (16 * v + 128) * v + 64; if (v >= 2) { int n = v / 7 + 2; r -= (25 * n - 10) * n - 55; if (v >= 7) r -= 36; } return r / 8; }
        static int[] Spots(int v) { if (v == 1) return new int[0]; int n = v / 7 + 2, step = v == 32 ? 26 : (v * 4 + n * 2 + 1) / (n * 2 - 2) * 2; var o = new int[n]; o[0] = 6; for (int i = n - 1, at = v * 4 + 10; i >= 1; i--, at -= step) o[i] = at; return o; }

        /// <summary>What every code of this version has in common, dark or light; kept says where that is.</summary>
        static bool[,] Frame(int v, out bool[,] kept)
        {
            int n = 17 + 4 * v; var d = new bool[n, n]; var k = new bool[n, n]; Action<int, int, bool> set = (x, y, on) => { if (x < 0 || y < 0 || x >= n || y >= n) return; d[y, x] = on; k[y, x] = true; }; for (int i = 0; i < n; i++) { set(6, i, i % 2 == 0); set(i, 6, i % 2 == 0); }
            foreach (var c in new[] { new[] { 3, 3 }, new[] { n - 4, 3 }, new[] { 3, n - 4 } }) for (int a = -4; a <= 4; a++) for (int b = -4; b <= 4; b++) { int far = Math.Max(Math.Abs(a), Math.Abs(b)); set(c[0] + a, c[1] + b, far != 2 && far != 4); }
            var s = Spots(v); for (int i = 0; i < s.Length; i++) for (int j = 0; j < s.Length; j++) { if (i == 0 && j == 0 || i == 0 && j == s.Length - 1 || i == s.Length - 1 && j == 0) continue; for (int a = -2; a <= 2; a++) for (int b = -2; b <= 2; b++) set(s[i] + a, s[j] + b, Math.Max(Math.Abs(a), Math.Abs(b)) != 1); }
            for (int i = 0; i < 9; i++) { if (i != 6) { set(8, i, false); set(i, 8, false); } if (i < 8) { set(n - 1 - i, 8, false); set(8, n - 1 - i, false); } } set(8, n - 8, true); if (v >= 7) { int r = v; for (int i = 0; i < 12; i++) r = r << 1 ^ (r >> 11) * 0x1F25; int bits = v << 12 | r; for (int i = 0; i < 18; i++) { bool on = (bits >> i & 1) != 0; set(n - 11 + i % 3, i / 3, on); set(i / 3, n - 11 + i % 3, on); } }
            kept = k; return d;
        }
        static bool Masked(int mask, int x, int y) { switch (mask) { case 0: return (x + y) % 2 == 0; case 1: return y % 2 == 0; case 2: return x % 3 == 0; case 3: return (x + y) % 3 == 0; case 4: return (x / 3 + y / 2) % 2 == 0; case 5: return x * y % 2 + x * y % 3 == 0; case 6: return (x * y % 2 + x * y % 3) % 2 == 0; default: return ((x + y) % 2 + x * y % 3) % 2 == 0; } }
        static int Formed(int level, int mask) { int d = named[level] << 3 | mask, r = d; for (int i = 0; i < 10; i++) r = r << 1 ^ (r >> 9) * 0x537; return (d << 10 | r) ^ 0x5412; }
        /// <summary>Where the 15 bits stand that say which level and which mask, in their first and in their second place.</summary>
        static int[] Place(int i, bool first, int n) { if (first) return i < 6 ? new[] { 8, i } : i == 6 ? new[] { 8, 7 } : i == 7 ? new[] { 8, 8 } : i == 8 ? new[] { 7, 8 } : new[] { 14 - i, 8 }; return i < 8 ? new[] { n - 1 - i, 8 } : new[] { 8, n - 15 + i }; }
        /// <summary>The way the bits take through the code, two columns at a time, up and down.</summary>
        static IEnumerable<int[]> Path(int n, bool[,] kept) { for (int right = n - 1; right >= 1; right -= 2) { if (right == 6) right = 5; for (int t = 0; t < n; t++) for (int j = 0; j < 2; j++) { int x = right - j, y = (right + 1 & 2) == 0 ? n - 1 - t : t; if (!kept[y, x]) yield return new[] { x, y }; } } }

        // ---- drawing ----

        /// <summary>The code for a text: dark where true. Null when the text is too long for one.</summary>
        public static bool[,] Draw(string text)
        {
            byte[] data = Encoding.UTF8.GetBytes(text); int v = 0, level = 1; for (; level >= 0 && v == 0; level--) for (int t = 1; t <= 40; t++) if (4 + (t < 10 ? 8 : 16) + data.Length * 8 <= (Room(t) - own[level][t] * blocks[level][t]) * 8) { v = t; break; } if (v == 0) return null; level++; while (level < 3 && 4 + (v < 10 ? 8 : 16) + data.Length * 8 <= (Room(v) - own[level + 1][v] * blocks[level + 1][v]) * 8) level++;
            int room = Room(v) - own[level][v] * blocks[level][v]; var bits = new List<bool>(); Action<int, int> put = (x, many) => { for (int i = many - 1; i >= 0; i--) bits.Add((x >> i & 1) != 0); }; put(4, 4); put(data.Length, v < 10 ? 8 : 16); foreach (byte b in data) put(b, 8); put(0, Math.Min(4, room * 8 - bits.Count)); put(0, (8 - bits.Count % 8) % 8); for (int pad = 0xEC; bits.Count < room * 8; pad ^= 0xEC ^ 0x11) put(pad, 8); var words = new byte[room]; for (int i = 0; i < bits.Count; i++) if (bits[i]) words[i >> 3] |= (byte)(128 >> (i & 7));
            int e = own[level][v], many9 = blocks[level][v], all = Room(v), few = many9 - all % many9, size = all / many9; var gen = new int[e]; gen[e - 1] = 1; for (int i = 0, root = 1; i < e; i++, root = Mul(root, 2)) for (int j = 0; j < e; j++) { gen[j] = Mul(gen[j], root); if (j + 1 < e) gen[j] ^= gen[j + 1]; } var parts = new List<byte[]>(); for (int i = 0, at = 0; i < many9; i++) { int len = size - e + (i < few ? 0 : 1); var d = words.Skip(at).Take(len).ToArray(); at += len; var r = new int[e]; foreach (byte b in d) { int f = b ^ r[0]; for (int j = 0; j < e; j++) r[j] = (j + 1 < e ? r[j + 1] : 0) ^ Mul(gen[j], f); } parts.Add(d.Concat(r.Select(x => (byte)x)).ToArray()); }
            var o = new List<byte>(); for (int i = 0; i < size - e + 1; i++) for (int j = 0; j < many9; j++) if (i < parts[j].Length - e) o.Add(parts[j][i]); for (int i = 0; i < e; i++) for (int j = 0; j < many9; j++) o.Add(parts[j][parts[j].Length - e + i]);
            bool[,] kept, basis = Frame(v, out kept), best = null; int n = basis.GetLength(0), k = 0; foreach (var c in Path(n, kept)) { if (k < o.Count * 8) basis[c[1], c[0]] = (o[k >> 3] >> 7 - (k & 7) & 1) != 0; k++; } int least = int.MaxValue; for (int m = 0; m < 8; m++) { var t = (bool[,])basis.Clone(); for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (!kept[y, x] && Masked(m, x, y)) t[y, x] = !t[y, x]; int form = Formed(level, m); for (int i = 0; i < 15; i++) for (int twice = 0; twice < 2; twice++) { var c = Place(i, twice == 0, n); t[c[1], c[0]] = (form >> i & 1) != 0; } int bad = Ugly(t, n); if (bad < least) { least = bad; best = t; } } return best;
        }
        /// <summary>What makes a code hard to read: long stripes, blocks of one colour, things that look like its corners, too much of one colour.</summary>
        static int Ugly(bool[,] t, int n)
        {
            int bad = 0, dark = 0; for (int way = 0; way < 2; way++) for (int a = 0; a < n; a++) { int run = 0, line = 0; bool was = false; for (int b = 0; b < n; b++) { bool on = way == 0 ? t[a, b] : t[b, a]; if (way == 0 && on) dark++; if (b > 0 && on == was) { run++; if (run == 5) bad += 3; else if (run > 5) bad++; } else run = 1; was = on; line = (line << 1 | (on ? 1 : 0)) & 0x7FF; if (b >= 10 && (line == 0x5D0 || line == 0x05D)) bad += 40; } }
            for (int y = 0; y + 1 < n; y++) for (int x = 0; x + 1 < n; x++) if (t[y, x] == t[y, x + 1] && t[y, x] == t[y + 1, x] && t[y, x] == t[y + 1, x + 1]) bad += 3; return bad + Math.Abs(dark * 20 - n * n * 10) / (n * n) * 10;
        }
        /// <summary>The code as a picture, with the white edge it needs all round.</summary>
        public static byte[] Picture(string text, string end)
        {
            var t = Draw(text); if (t == null) throw new Miss("内容太长，一个二维码装不下。换成网址，或者分成几个"); int n = t.GetLength(0), one = Math.Max(6, 1000 / (n + 8)), all = (n + 8) * one; using (var p = new Bitmap(all, all, PixelFormat.Format24bppRgb)) { using (var g = Graphics.FromImage(p)) { g.Clear(Color.White); for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (t[y, x]) g.FillRectangle(Brushes.Black, (x + 4) * one, (y + 4) * one, one, one); } Make.shot = all + "×" + all; return Make.Coded(p, end); }
        }

        static readonly System.Text.RegularExpressions.Regex inside = new System.Text.RegularExpressions.Regex(@"(?<=\bsrc\s*=\s*)([""'])\s*(?:qr|二维码)\s*[:：]\s*(.+?)\s*\1", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        /// <summary>In a page that was written: <img src="qr:words"> becomes the picture of the code.</summary>
        public static string Inlined(string html) { return html.IndexOf("qr", StringComparison.OrdinalIgnoreCase) < 0 && html.IndexOf("二维码", StringComparison.Ordinal) < 0 ? html : inside.Replace(html, m => "\"data:image/png;base64," + Convert.ToBase64String(Picture(System.Net.WebUtility.HtmlDecode(m.Groups[2].Value), ".png")) + "\""); }

        // ---- reading ----

        /// <summary>What every code in a picture says, each once. Empty when there is none.</summary>
        public static List<string> Read(byte[] picture)
        {
            Bitmap p; try { p = new Bitmap(new MemoryStream(picture)); } catch (ArgumentException) { return new List<string>(); } using (p) return Read(p);
        }
        /// <summary>The same for what is on the screen now, in its full size.</summary>
        public static List<string> OnScreen(int w, int h) { using (var b = new Bitmap(w, h, PixelFormat.Format24bppRgb)) { using (var g = Graphics.FromImage(b)) g.CopyFromScreen(0, 0, 0, 0, new Size(w, h)); return Read(b); } }
        static List<string> Read(Bitmap p)
        {
            var o = new List<string>(); {
                if (p.Width < 21 || p.Height < 21 || (long)p.Width * p.Height > 120000000) return o; long t = Clock.Ms; int big = Math.Max(p.Width, p.Height); var seen = new List<View>(); var sizes = new List<int> { Math.Min(big, 1500) }; if (big > 900) sizes.Add(700); if (big > 550) sizes.Add(400); if (big < 500) sizes.Add(big * 2);
                Action<IEnumerable<int>, int[]> look = (some, ways) => { var sets = new List<Three>(); foreach (int s in some) { View v = seen.FirstOrDefault(x => x.Size == s); if (v == null) { v = new View { Size = s, W = Math.Max(21, (int)Math.Round((double)p.Width * s / big)), H = Math.Max(21, (int)Math.Round((double)p.Height * s / big)), Scale = (double)big / s }; v.Grey = Grey(p, v.W, v.H); seen.Add(v); } foreach (int way in ways) sets.AddRange(In(Inked(way == 3 ? Soft(v.Grey, v.W, v.H) : v.Grey, v.W, v.H, way), v)); } var done = new List<double[]>(); foreach (var x in sets.OrderBy(q => q.Off)) { if (Clock.Ms - t > 1300) break; var mid = new[] { (x.C[1].X + x.C[2].X) / 2 * x.V.Scale, (x.C[1].Y + x.C[2].Y) / 2 * x.V.Scale }; double wide = x.C[0].Size * x.V.Scale * 12; if (done.Any(d => Math.Abs(d[0] - mid[0]) < Math.Max(wide, d[2]) && Math.Abs(d[1] - mid[1]) < Math.Max(wide, d[2]))) continue; string got = Between(x.Ink, x.V.W, x.V.H, x.C); if (got == null) continue; done.Add(new[] { mid[0], mid[1], wide }); if (!o.Contains(got)) o.Add(got); } };
                look(sizes, new[] { 0, 2 }); if (o.Count > 0 || Clock.Ms - t > 900) return o; if (big > 1700) sizes.Add(Math.Min(big, 3200)); look(sizes, new[] { 3, 1 });
            } return o;
        }
        sealed class View { public int Size, W, H; public double Scale; public byte[] Grey; }
        sealed class Three { public Mark[] C; public double Off; public bool[] Ink; public View V; }
        static byte[] Grey(Bitmap p, int w, int h)
        {
            using (var q = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(q)) { g.Clear(Color.White); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(p, new Rectangle(0, 0, w, h), 0, 0, p.Width, p.Height, GraphicsUnit.Pixel); } var d = q.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb); var o = new byte[w * h]; try { var row = new byte[d.Stride]; for (int y = 0; y < h; y++) { System.Runtime.InteropServices.Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, w * 3); for (int x = 0; x < w; x++) o[y * w + x] = (byte)((row[x * 3] * 29 + row[x * 3 + 1] * 150 + row[x * 3 + 2] * 77) >> 8); } } finally { q.UnlockBits(d); } return o;
            }
        }
        /// <summary>Every point the mean of the nine around it: takes the grain out of photographs made in the dark.</summary>
        static byte[] Soft(byte[] g, int w, int h) { var o = (byte[])g.Clone(); for (int y = 1; y + 1 < h; y++) for (int x = 1, i = y * w + 1; x + 1 < w; x++, i++) o[i] = (byte)((g[i - w - 1] + g[i - w] + g[i - w + 1] + g[i - 1] + g[i] + g[i + 1] + g[i + w - 1] + g[i + w] + g[i + w + 1]) / 9); return o; }
        /// <summary>Which points are ink. 0: darker than what lies around them, for photographs with shadows. 1: darker than one measure for the whole picture. 2: the other way round, for light codes on dark ground.</summary>
        static bool[] Inked(byte[] g, int w, int h, int way)
        {
            var o = new bool[w * h]; if (way == 1) { var c = new long[256]; foreach (byte b in g) c[b]++; double sum = 0, below = 0, top = -1; for (int i = 0; i < 256; i++) sum += (double)i * c[i]; long n = 0; int cut = 127; for (int i = 0; i < 255; i++) { n += c[i]; if (n == 0 || n == g.Length) continue; below += (double)i * c[i]; double a = below / n, b = (sum - below) / (g.Length - n), v = (double)n * (g.Length - n) * (a - b) * (a - b); if (v > top) { top = v; cut = i; } } for (int i = 0; i < g.Length; i++) o[i] = g[i] <= cut; return o; }
            var s = new long[(w + 1) * (h + 1)]; for (int y = 0; y < h; y++) { long row = 0; for (int x = 0; x < w; x++) { row += g[y * w + x]; s[(y + 1) * (w + 1) + x + 1] = s[y * (w + 1) + x + 1] + row; } } int far = Math.Max(10, Math.Max(w, h) / 8); for (int y = 0; y < h; y++) { int y0 = Math.Max(0, y - far), y1 = Math.Min(h, y + far + 1); for (int x = 0; x < w; x++) { int x0 = Math.Max(0, x - far), x1 = Math.Min(w, x + far + 1); double mean = (double)(s[y1 * (w + 1) + x1] - s[y0 * (w + 1) + x1] - s[y1 * (w + 1) + x0] + s[y0 * (w + 1) + x0]) / ((y1 - y0) * (x1 - x0)); int v = g[y * w + x]; o[y * w + x] = way != 2 ? v < mean * 0.92 - 2 : v > mean * 1.08 + 4; } } return o;
        }

        sealed class Mark { public double X, Y, Size; public int Seen; }
        /// <summary>The corners of codes: dark, light, dark, light, dark, as one to one to three to one to one, across and down.</summary>
        static List<Mark> Marks(bool[] ink, int w, int h)
        {
            var o = new List<Mark>(); var r = new int[5]; Func<int[], bool> like = q => { int all = q.Sum(); if (all < 7) return false; double m = all / 7.0, slack = m * 0.62 + 0.4; return Math.Abs(q[0] - m) < slack && Math.Abs(q[1] - m) < slack && Math.Abs(q[2] - 3 * m) < 1.6 * slack && Math.Abs(q[3] - m) < slack && Math.Abs(q[4] - m) < slack; };
            Func<int, int, int, int, int, int[]> through = (x, y, dx, dy, most) => { var q = new int[5]; int a = x, b = y; Func<int, int, bool> on = (i, j) => ink[j * w + i]; Func<int, int, bool> fit = (i, j) => i >= 0 && j >= 0 && i < w && j < h; int k = 2; while (k >= 0) { bool want = k != 1; while (fit(a, b) && on(a, b) == want && q[k] <= most) { q[k]++; a -= dx; b -= dy; } if (q[k] == 0 || q[k] > most) return null; k--; } a = x + dx; b = y + dy; k = 2; while (k <= 4) { bool want = k != 3; while (fit(a, b) && on(a, b) == want && q[k] <= 2 * most) { q[k]++; a += dx; b += dy; } if (q[k] == 0 || q[k] > 2 * most) return null; k++; } return q; };
            for (int y = 1; y < h; y += h > 900 ? 2 : 1)
            {
                Array.Clear(r, 0, 5); int state = 0; for (int x = 0; x <= w; x++)
                {
                    bool on = x < w && ink[y * w + x]; if (on == (state % 2 == 0) && x < w) { r[state]++; continue; } if (state < 4 && !(state == 0 && r[0] == 0)) { state++; r[state] = 1; continue; } if (state == 0) continue; if (r[4] > 0 && like(r))
                    {
                        int all = r.Sum(), cx = x - r[4] - r[3] - r[2] / 2 - 1; var down = cx >= 0 && cx < w && ink[y * w + cx] ? through(cx, y, 0, 1, all) : null; if (down != null && like(down) && down.Sum() < all * 2.2 && all < down.Sum() * 2.2)
                        {
                            int up = 0; while (y - up >= 0 && ink[(y - up) * w + cx]) up++; double cy = y - up + 1 + (down[2] - 1) / 2.0; var side = through(cx, (int)Math.Round(cy), 1, 0, all); if (side != null && like(side)) { int left = 0; int yy = (int)Math.Round(cy); while (cx - left >= 0 && ink[yy * w + cx - left]) left++; double mx = cx - left + 1 + (side[2] - 1) / 2.0, size = (side.Sum() + down.Sum()) / 14.0; var near = o.FirstOrDefault(m => Math.Abs(m.X - mx) <= Math.Max(1.5, m.Size * 1.5) && Math.Abs(m.Y - cy) <= Math.Max(1.5, m.Size * 1.5) && Math.Abs(m.Size - size) <= Math.Max(1, m.Size * 0.5)); if (near == null) o.Add(new Mark { X = mx, Y = cy, Size = size, Seen = 1 }); else { near.X = (near.X * near.Seen + mx) / (near.Seen + 1); near.Y = (near.Y * near.Seen + cy) / (near.Seen + 1); near.Size = (near.Size * near.Seen + size) / (near.Seen + 1); near.Seen++; } }
                        }
                    }
                    r[0] = r[2]; r[1] = r[3]; r[2] = r[4]; r[3] = 1; r[4] = 0; state = 3;
                }
            }
            return o.Where(m => m.Seen * (h > 900 ? 2 : 1) >= m.Size * 0.7).OrderByDescending(m => m.Seen).Take(26).ToList();
        }

        /// <summary>Three corners that belong together, the likeliest first: a right angle, two sides alike, three of one size, and not too small.</summary>
        static IEnumerable<Three> In(bool[] ink, View v)
        {
            var all = Marks(ink, v.W, v.H); var sets = new List<Three>(); Func<Mark, Mark, double> far = (a, b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); for (int i = 0; i < all.Count; i++) for (int j = i + 1; j < all.Count; j++) for (int k = j + 1; k < all.Count; k++)
            {
                var m = new[] { all[i], all[j], all[k] }; double small = m.Min(x => x.Size), large = m.Max(x => x.Size); if (large > small * 1.7 + 1) continue; double ab = far(m[0], m[1]), bc = far(m[1], m[2]), ac = far(m[0], m[2]), top = Math.Max(ab, Math.Max(bc, ac)); var c = bc == top ? new[] { m[0], m[1], m[2] } : ac == top ? new[] { m[1], m[0], m[2] } : new[] { m[2], m[0], m[1] }; double p = far(c[0], c[1]), q = far(c[0], c[2]); if (Math.Min(p, q) < small * 12 || Math.Max(p, q) > Math.Min(p, q) * 1.6) continue; double off = Math.Abs(p * p + q * q - top * top) / (top * top) + Math.Abs(p - q) / Math.Max(p, q) + (large - small) / large * 0.5; if (off > 0.75) continue; if ((c[1].X - c[0].X) * (c[2].Y - c[0].Y) - (c[1].Y - c[0].Y) * (c[2].X - c[0].X) < 0) c = new[] { c[0], c[2], c[1] }; sets.Add(new Three { Off = off + 1.5 / small, C = c, Ink = ink, V = v });
            } return sets.OrderBy(x => x.Off).Take(40);
        }

        static string Between(bool[] ink, int w, int h, Mark[] c)
        {
            double ux = c[1].X - c[0].X, uy = c[1].Y - c[0].Y, vx = c[2].X - c[0].X, vy = c[2].Y - c[0].Y, lu = Math.Sqrt(ux * ux + uy * uy), lv = Math.Sqrt(vx * vx + vy * vy), lean = Math.Max(Math.Abs(ux), Math.Abs(uy)) / lu, one = (c[0].Size + c[1].Size + c[2].Size) / 3 * lean, guess = ((lu + lv) / 2 / one + 7 - 17) / 4; int near = Math.Max(1, Math.Min(40, (int)Math.Round(guess)));
            double[] ra = Ring(ink, w, h, c[0], ux / lu, uy / lu, vx / lv, vy / lv), rb = Ring(ink, w, h, c[1], ux / lu, uy / lu, vx / lv, vy / lv), rc = Ring(ink, w, h, c[2], ux / lu, uy / lu, vx / lv, vy / lv); double[] end = ra == null || rb == null || rc == null ? null : Cross(rb[2], rb[3], rb[4], rb[5], rc[6], rc[7], rc[4], rc[5]); int told = end == null ? 0 : Dotted(ink, w, h, ra, rb);
            foreach (int v in Enumerable.Range(1, 40).OrderBy(x => x == told ? -1 : Math.Abs(x - guess)).Take(near > 14 ? 7 : near > 6 ? 5 : 4))
            {
                int n = 17 + 4 * v; double k = n - 7.0; var spots = new List<double[]>(); double[] whole = end == null ? null : Square(new double[] { 0, 0, n, 0, n, n, 0, n }, new[] { ra[0], ra[1], rb[2], rb[3], end[0], end[1], rc[6], rc[7] });
                if (v >= 2) { double f = (n - 10) / k; var at = Fourth(ink, w, h, c[0].X + (ux + vx) * f, c[0].Y + (uy + vy) * f, ux / k, uy / k, vx / k, vy / k); if (at != null) spots.Add(new[] { at[0], at[1], n - 6.5 }); if (whole != null) { double[] q = Put(whole, n - 6.5, n - 6.5), a = Put(whole, n - 5.5, n - 6.5), b = Put(whole, n - 6.5, n - 5.5); at = Fourth(ink, w, h, q[0], q[1], a[0] - q[0], a[1] - q[1], b[0] - q[0], b[1] - q[1]); if (at != null) spots.Add(new[] { at[0], at[1], n - 6.5 }); } } spots.Add(new[] { c[1].X + vx, c[1].Y + vy, n - 3.5 }); if (whole != null) spots.Add(null);
                foreach (var s in spots)
                {
                    var map = s == null ? whole : Square(new[] { 3.5, 3.5, n - 3.5, 3.5, s[2], s[2], 3.5, n - 3.5 }, new[] { c[0].X, c[0].Y, c[1].X, c[1].Y, s[0], s[1], c[2].X, c[2].Y }); if (map == null) continue; var t = new bool[n, n]; bool fits = true; for (int y = 0; y < n && fits; y++) for (int x = 0; x < n; x++) { int on = 0, seen = 0; for (int q = 0; q < 5; q++) { var at = Put(map, x + 0.5 + (q == 1 ? 0.22 : q == 2 ? -0.22 : 0), y + 0.5 + (q == 3 ? 0.22 : q == 4 ? -0.22 : 0)); int ix = (int)(at[0] + 0.5), iy = (int)(at[1] + 0.5); if (at[0] < 0 || at[1] < 0 || ix >= w || iy >= h) continue; seen++; if (ink[iy * w + ix]) on++; } if (seen == 0) { if (ix9(x, n) || ix9(y, n)) continue; fits = false; break; } t[y, x] = on * 2 > seen; } if (!fits) continue;
                    string got = Decoded(t, v); if (got != null) return got; var turned = new bool[n, n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) turned[y, x] = t[x, y]; got = Decoded(turned, v); if (got != null) return got;
                }
            } return null;
        }
        static double[] Put(double[] m, double a, double b) { double z = m[6] * a + m[7] * b + 1; return new[] { (m[0] * a + m[1] * b + m[2]) / z, (m[3] * a + m[4] * b + m[5]) / z }; }
        /// <summary>Where two lines meet, each given by two points.</summary>
        static double[] Cross(double ax, double ay, double bx, double by, double cx, double cy, double dx, double dy) { double f = (ax - bx) * (cy - dy) - (ay - by) * (cx - dx); if (Math.Abs(f) < 1e-6) return null; double p = ax * by - ay * bx, q = cx * dy - cy * dx; return new[] { (p * (cx - dx) - (ax - bx) * q) / f, (p * (cy - dy) - (ay - by) * q) / f }; }

        /// <summary>The four outer corners of one of the big squares, from the dark ring itself: they show how the picture leans just there. Null when the ring runs into something else.</summary>
        static double[] Ring(bool[] ink, int w, int h, Mark m, double ux, double uy, double vx, double vy)
        {
            int x = (int)Math.Round(m.X), y = (int)Math.Round(m.Y), most = (int)(m.Size * m.Size * 70) + 60; while (x >= 0 && ink[y * w + x]) x--; while (x >= 0 && !ink[y * w + x]) x--; if (x < 0 || m.X - x > m.Size * 5.5) return null; var seen = new HashSet<int>(); var next = new Stack<int>(); next.Push(y * w + x); seen.Add(y * w + x); var best = new[] { double.MaxValue, double.MaxValue, double.MaxValue, double.MaxValue }; var o = new double[8]; while (next.Count > 0)
            {
                int i = next.Pop(), px = i % w, py = i / w; double a = px * ux + py * uy, b = px * vx + py * vy; double[] far = { a + b, b - a, -a - b, a - b }; for (int j = 0; j < 4; j++) if (far[j] < best[j]) { best[j] = far[j]; o[j * 2] = px; o[j * 2 + 1] = py; } if (seen.Count > most) return null;
                if (px > 0 && ink[i - 1] && seen.Add(i - 1)) next.Push(i - 1); if (px < w - 1 && ink[i + 1] && seen.Add(i + 1)) next.Push(i + 1); if (py > 0 && ink[i - w] && seen.Add(i - w)) next.Push(i - w); if (py < h - 1 && ink[i + w] && seen.Add(i + w)) next.Push(i + w);
            } return seen.Count < m.Size * m.Size * 10 ? null : o;
        }
        /// <summary>The version, counted from the dotted line between two of the big squares. 0 when it can not be counted.</summary>
        static int Dotted(bool[] ink, int w, int h, double[] a, double[] b)
        {
            double[] ma = Square(new double[] { 0, 0, 7, 0, 7, 7, 0, 7 }, a), mb = Square(new double[] { 0, 0, 7, 0, 7, 7, 0, 7 }, b); if (ma == null || mb == null) return 0; double[] p = Put(ma, 6.5, 6.5), q = Put(mb, 0.5, 6.5); int steps = (int)(Math.Max(Math.Abs(p[0] - q[0]), Math.Abs(p[1] - q[1])) * 2), turns = 0, run = 0; if (steps < 20) return 0; bool was = true; for (int i = 0; i <= steps; i++) { int x = (int)(p[0] + (q[0] - p[0]) * i / steps + 0.5), y = (int)(p[1] + (q[1] - p[1]) * i / steps + 0.5); if (x < 0 || y < 0 || x >= w || y >= h) return 0; bool on = ink[y * w + x]; if (on == was) { run++; continue; } if (run < 2 && turns > 0) { turns--; was = on; run++; continue; } turns++; was = on; run = 1; } int v = (int)Math.Round((turns + 13 - 17) / 4.0); return v < 1 || v > 40 ? 0 : v;
        }
        static bool ix9(int x, int n) { return x < 1 || x > n - 2; }

        /// <summary>The small square near the fourth corner, looked for where it should be. It tells how the picture leans.</summary>
        static double[] Fourth(bool[] ink, int w, int h, double px, double py, double ux, double uy, double vx, double vy)
        {
            double one = Math.Sqrt(ux * ux + uy * uy), step = Math.Max(1, one / 3); int best = 0; var at = new List<double[]>(); for (int reach = 4; reach <= 9 && best < 23; reach += 5) { best = 0; at.Clear(); for (double a = -reach * one; a <= reach * one; a += step) for (double b = -reach * one; b <= reach * one; b += step) { int good = 0; for (int i = -2; i <= 2; i++) for (int j = -2; j <= 2; j++) { int x = (int)(px + a + i * ux + j * vx + 0.5), y = (int)(py + b + i * uy + j * vy + 0.5); if (x < 0 || y < 0 || x >= w || y >= h) continue; if (ink[y * w + x] == (Math.Max(Math.Abs(i), Math.Abs(j)) != 1)) good++; } if (good > best) { best = good; at.Clear(); } if (good == best) at.Add(new[] { px + a, py + b }); } }
            if (best < 21) return null; var first = at.OrderBy(q => (q[0] - px) * (q[0] - px) + (q[1] - py) * (q[1] - py)).First(); var same = at.Where(q => Math.Abs(q[0] - first[0]) <= one * 1.2 && Math.Abs(q[1] - first[1]) <= one * 1.2).ToList(); return new[] { same.Average(q => q[0]), same.Average(q => q[1]) };
        }

        /// <summary>The map from four points to four others, as a camera sees a flat thing.</summary>
        static double[] Square(double[] from, double[] to)
        {
            var m = new double[8, 9]; for (int i = 0; i < 4; i++) { double x = from[i * 2], y = from[i * 2 + 1], X = to[i * 2], Y = to[i * 2 + 1]; double[] a = { x, y, 1, 0, 0, 0, -x * X, -y * X, X }, b = { 0, 0, 0, x, y, 1, -x * Y, -y * Y, Y }; for (int j = 0; j < 9; j++) { m[i * 2, j] = a[j]; m[i * 2 + 1, j] = b[j]; } }
            for (int c = 0; c < 8; c++) { int p = c; for (int r = c + 1; r < 8; r++) if (Math.Abs(m[r, c]) > Math.Abs(m[p, c])) p = r; if (Math.Abs(m[p, c]) < 1e-12) return null; for (int j = 0; j < 9; j++) { double q = m[c, j]; m[c, j] = m[p, j]; m[p, j] = q; } for (int r = 0; r < 8; r++) { if (r == c) continue; double f = m[r, c] / m[c, c]; for (int j = c; j < 9; j++) m[r, j] -= f * m[c, j]; } } var o = new double[8]; for (int i = 0; i < 8; i++) o[i] = m[i, 8] / m[i, i]; return o;
        }

        /// <summary>What the modules say, or null when they are no code after all.</summary>
        internal static string Decoded(bool[,] t, int v)
        {
            int n = 17 + 4 * v, level = -1, mask = 0, least = 4; for (int f = 0; f < 32; f++) { int form = Formed(f >> 3, f & 7); for (int twice = 0; twice < 2; twice++) { int off = 0; for (int i = 0; i < 15; i++) { var c = Place(i, twice == 0, n); if (t[c[1], c[0]] != ((form >> i & 1) != 0)) off++; } if (off < least) { least = off; level = f >> 3; mask = f & 7; } } } if (level < 0) return null;
            bool[,] kept; Frame(v, out kept); int all = Room(v), at = 0; var raw = new byte[all]; foreach (var c in Path(n, kept)) { if (at < all * 8 && t[c[1], c[0]] != Masked(mask, c[0], c[1])) raw[at >> 3] |= (byte)(128 >> (at & 7)); at++; }
            int e = own[level][v], many = blocks[level][v], few = many - all % many, size = all / many, k = 0; var parts = Enumerable.Range(0, many).Select(i => new byte[size + (i < few ? 0 : 1)]).ToArray(); for (int i = 0; i < size - e + 1; i++) for (int j = 0; j < many; j++) if (i < parts[j].Length - e) parts[j][i] = raw[k++]; for (int i = 0; i < e; i++) for (int j = 0; j < many; j++) parts[j][parts[j].Length - e + i] = raw[k++];
            var data = new List<byte>(); foreach (var p in parts) { if (!Mended(p, e)) return null; data.AddRange(p.Take(p.Length - e)); } return Said(data.ToArray(), v);
        }

        /// <summary>Puts right what was read wrong in one block. False when too much is wrong.</summary>
        internal static bool Mended(byte[] r, int e)
        {
            int n = r.Length; var s = new int[e]; bool clean = true; for (int i = 0; i < e; i++) { int x = 0; foreach (byte b in r) x = Mul(x, exp[i]) ^ b; s[i] = x; if (x != 0) clean = false; } if (clean) return true;
            int[] c = new int[e + 1], b9 = new int[e + 1]; c[0] = b9[0] = 1; int l = 0, m = 1, last = 1; for (int i = 0; i < e; i++) { int d = s[i]; for (int j = 1; j <= l; j++) d ^= Mul(c[j], s[i - j]); if (d == 0) { m++; continue; } var was = (int[])c.Clone(); int f = Mul(d, exp[255 - log[last]]); for (int j = 0; j + m <= e; j++) c[j + m] ^= Mul(f, b9[j]); if (2 * l <= i) { l = i + 1 - l; b9 = was; last = d; m = 1; } else m++; } if (l * 2 > e) return false;
            var omega = new int[e]; for (int i = 0; i < e; i++) for (int j = 0; j <= Math.Min(i, l); j++) omega[i] ^= Mul(c[j], s[i - j]); int found = 0; for (int p = 0; p < n; p++) { int inv = (255 - (n - 1 - p) % 255) % 255, sum = 0; for (int j = 0; j <= l; j++) if (c[j] != 0) sum ^= exp[(log[c[j]] + j * inv) % 255]; if (sum != 0) continue; found++; int top = 0, low = 0; for (int j = 0; j < e; j++) if (omega[j] != 0) top ^= exp[(log[omega[j]] + j * inv) % 255]; for (int j = 1; j <= l; j += 2) if (c[j] != 0) low ^= exp[(log[c[j]] + (j - 1) * inv) % 255]; if (low == 0) return false; int x = exp[(n - 1 - p) % 255]; r[p] ^= (byte)Mul(x, Mul(top, exp[255 - log[low]])); }
            if (found != l) return false; for (int i = 0; i < e; i++) { int x = 0; foreach (byte b in r) x = Mul(x, exp[i]) ^ b; if (x != 0) return false; } return true;
        }

        const string signs = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";
        static string Said(byte[] d, int v)
        {
            int at = 0, all = d.Length * 8; Func<int, int> take = many => { int x = 0; for (int i = 0; i < many; i++, at++) x = x << 1 | (at < all ? d[at >> 3] >> 7 - (at & 7) & 1 : 0); return x; }; int size = v < 10 ? 0 : v < 27 ? 1 : 2; var o = new StringBuilder(); var bytes = new List<byte>(); Encoding told = null; Action flush = () => { if (bytes.Count == 0) return; var b = bytes.ToArray(); bytes.Clear(); if (told != null) { o.Append(told.GetString(b)); return; } try { o.Append(new UTF8Encoding(false, true).GetString(b)); } catch (DecoderFallbackException) { o.Append(Encoding.GetEncoding("GB18030").GetString(b)); } };
            while (at + 4 <= all)
            {
                int mode = take(4); if (mode == 0) break; if (mode == 4) { int n = take(size == 0 ? 8 : 16); if (at + n * 8 > all) return null; for (int i = 0; i < n; i++) bytes.Add((byte)take(8)); continue; } flush();
                if (mode == 1) { int n = take(new[] { 10, 12, 14 }[size]); if (at + n * 10 / 3 > all) return null; for (; n >= 3; n -= 3) o.Append(take(10).ToString("000")); if (n == 2) o.Append(take(7).ToString("00")); else if (n == 1) o.Append(take(4)); }
                else if (mode == 2) { int n = take(new[] { 9, 11, 13 }[size]); if (at + n * 11 / 2 > all) return null; for (; n >= 2; n -= 2) { int x = take(11); if (x >= 2025) return null; o.Append(signs[x / 45]).Append(signs[x % 45]); } if (n == 1) { int x = take(6); if (x >= 45) return null; o.Append(signs[x]); } }
                else if (mode == 8) { int n = take(new[] { 8, 10, 12 }[size]); if (at + n * 13 > all) return null; for (int i = 0; i < n; i++) { int x = take(13); x = (x / 0xC0 << 8) + x % 0xC0; x += x < 0x1F00 ? 0x8140 : 0xC140; o.Append(Encoding.GetEncoding(932).GetString(new[] { (byte)(x >> 8), (byte)x })); } }
                else if (mode == 13) { take(4); int n = take(new[] { 8, 10, 12 }[size]); if (at + n * 13 > all) return null; for (int i = 0; i < n; i++) { int x = take(13); x = (x / 0x60 << 8) + x % 0x60; x += x < 0xA00 ? 0xA1A1 : 0xA6A1; o.Append(Encoding.GetEncoding(936).GetString(new[] { (byte)(x >> 8), (byte)x })); } }
                else if (mode == 7) { int x = take(8); if ((x & 0x80) != 0) x = (x & 0x40) == 0 ? (x & 0x3F) << 8 | take(8) : (x & 0x1F) << 16 | take(16); told = x == 26 ? Encoding.UTF8 : x == 29 ? Encoding.GetEncoding(936) : x == 32 ? Encoding.GetEncoding("GB18030") : x == 20 ? Encoding.GetEncoding(932) : null; }
                else if (mode == 3) { take(16); } else if (mode == 9) take(8); else if (mode != 5) return null;
            } flush(); return o.Length == 0 ? null : o.ToString();
        }
    }
}
