using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace Yanzi
{
    /// <summary>
    /// A first glance at a picture with Windows' own recognition, on this computer and in a tenth of a second. It misreads letters now and then,
    /// so nothing is ever decided by it. It is enough to set out with, it tells where the lines stand, so that a careful reader can take several
    /// pieces of the picture at once, and when both have read the same, there is no reason to think again.
    /// </summary>
    static class Glance
    {
        internal sealed class Row { public string Text; public Rectangle Box; public int Parts; public List<KeyValuePair<string, Rectangle>> Bits = new List<KeyValuePair<string, Rectangle>>(); }       // Bits: each word of it, and where it stands
        static int none; static readonly ConcurrentBag<object> idle = new ConcurrentBag<object>(); static readonly SemaphoreSlim room = new SemaphoreSlim(4);       // a reader takes one picture at a time, so there are up to four of them
        /// <summary>This Windows does not read pictures.</summary>
        public static bool Blind { get { return none > 2; } }
        static readonly ConditionalWeakTable<byte[], List<Row>> seen = new ConditionalWeakTable<byte[], List<Row>>();       // seen: the same picture is not looked at twice

        static T Wait<T>(IAsyncOperation<T> o) { long till = Clock.Ms + 4000; while (o.Status == AsyncStatus.Started) { if (Clock.Ms > till) { o.Cancel(); throw new TimeoutException(); } Thread.Sleep(1); } if (o.Status == AsyncStatus.Error) throw new COMException(o.ErrorCode == null ? "" : o.ErrorCode.Message); if (o.Status == AsyncStatus.Canceled) throw new OperationCanceledException(); return o.GetResults(); }

        /// <summary>The lines of a picture from top to bottom, and where they stand. Null when this Windows cannot do it.</summary>
        public static List<Row> Rows(byte[] file)
        {
            List<Row> had; if (seen.TryGetValue(file, out had)) return had; if (none > 2) return null; try { had = Read(file); if (had != null) try { seen.Add(file, had); } catch (ArgumentException) { } return had; }
            catch (TypeLoadException) { none = 9; } catch (FileNotFoundException) { none = 9; } catch (BadImageFormatException) { none = 9; } catch (InvalidCastException) { none = 9; } catch (PlatformNotSupportedException) { none = 9; }
            catch (COMException) { none++; } catch (TimeoutException) { none++; } catch (OperationCanceledException) { none++; } catch (ArgumentException) { none++; } catch (UnauthorizedAccessException) { none++; } catch (InvalidOperationException) { none++; } return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static List<Row> Read(byte[] file)
        {
            room.Wait(); object one = null; try { if (!idle.TryTake(out one)) one = OcrEngine.TryCreateFromUserProfileLanguages(); if (one == null) { none = 9; return null; } return Read((OcrEngine)one, file); } finally { if (one != null) idle.Add(one); room.Release(); }
        }

        static List<Row> Read(OcrEngine reader, byte[] file)
        {
            var parts = new List<Row>();
            using (var s = new InMemoryRandomAccessStream())
            {
                using (var w = new DataWriter(s)) { w.WriteBytes(file); long till = Clock.Ms + 4000; var o = w.StoreAsync(); while (o.Status == AsyncStatus.Started) { if (Clock.Ms > till) throw new TimeoutException(); Thread.Sleep(1); } if (o.Status == AsyncStatus.Error) throw new COMException(); w.DetachStream(); }
                s.Seek(0); var d = Wait(BitmapDecoder.CreateAsync(s)); if (d.PixelWidth > OcrEngine.MaxImageDimension || d.PixelHeight > OcrEngine.MaxImageDimension) return null; using (var b = Wait(d.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied)))
                    foreach (var line in Wait(reader.RecognizeAsync(b)).Lines)
                    {
                        var t = new StringBuilder(); var box = Rectangle.Empty; double right = 0; var bits = new List<KeyValuePair<string, Rectangle>>(); foreach (var w in line.Words) { var r = w.BoundingRect; var one = new Rectangle((int)r.X, (int)r.Y, Math.Max(1, (int)r.Width), Math.Max(1, (int)r.Height)); if (t.Length > 0 && (r.X - right > one.Height * 0.45 || latin(t[t.Length - 1]) && w.Text.Length > 0 && latin(w.Text[0]) && r.X - right > one.Height * 0.12)) t.Append(' '); t.Append(w.Text); bits.Add(new KeyValuePair<string, Rectangle>(w.Text, one)); right = r.X + r.Width; box = box.IsEmpty ? one : Rectangle.Union(box, one); }
                        if (t.Length > 0 && !box.IsEmpty) parts.Add(new Row { Text = t.ToString(), Box = box, Parts = 1, Bits = bits });
                    }
            }
            return Joined(parts);
        }
        static bool latin(char c) { return c < 128 && char.IsLetter(c); }

        /// <summary>What stands side by side belongs to one row, from left to right.</summary>
        internal static List<Row> Joined(List<Row> parts)
        {
            var rows = new List<List<Row>>(); foreach (var p in parts.OrderBy(x => x.Box.Top + x.Box.Height / 2)) { List<Row> best = null; foreach (var r in rows) { int top = r.Min(x => x.Box.Top), bottom = r.Max(x => x.Box.Bottom), over = Math.Min(bottom, p.Box.Bottom) - Math.Max(top, p.Box.Top); if (over * 2 > Math.Min(bottom - top, p.Box.Height) && Math.Min(bottom - top, p.Box.Height) * 3 > Math.Max(bottom - top, p.Box.Height) && !r.Any(x => x.Box.Left < p.Box.Right && p.Box.Left < x.Box.Right)) best = r; } if (best != null) best.Add(p); else rows.Add(new List<Row> { p }); }
            return rows.Select(r => { var l = r.OrderBy(x => x.Box.Left).ToList(); var s = new StringBuilder(l[0].Text); for (int i = 1; i < l.Count; i++) s.Append(l[i].Box.Left - l[i - 1].Box.Right > l[i].Box.Height * 1.2 ? " | " : " ").Append(l[i].Text); return new Row { Text = s.ToString(), Box = l.Select(x => x.Box).Aggregate(Rectangle.Union), Parts = l.Count, Bits = l.SelectMany(x => x.Bits).ToList() }; }).OrderBy(x => x.Box.Top).ToList();
        }
        static string Bare9(string t) { return Regex.Replace(t.Normalize(NormalizationForm.FormKC), @"[\W_]+", "").ToLowerInvariant(); }
        /// <summary>Where some words stand: the very words, or, when they are long enough for that, what differs from them by a misread letter or two. Empty when they are not there.</summary>
        internal static Rectangle Where(List<Row> rows, string words, Func<Rectangle, bool> rather = null)
        {
            var l = Every(rows, words); if (rather != null && l.Any(x => rather(x.Key))) l.RemoveAll(x => !rather(x.Key)); if (l.Count == 0) return Rectangle.Empty; int least = l.Min(x => x.Value); int tall = l.Where(x => x.Value == least).Max(x => x.Key.Height); return l.Where(x => x.Value == least && x.Key.Height * 5 >= tall * 4).OrderBy(x => x.Key.Y).ThenBy(x => x.Key.X).First().Key;       // what stands there several times is meant where it stands largest, and first
        }
        /// <summary>All places where these words stand, each with the number of letters that were read otherwise.</summary>
        internal static List<KeyValuePair<Rectangle, int>> Every(List<Row> rows, string words)
        {
            var o = new List<KeyValuePair<Rectangle, int>>(); string want = Bare9(words); if (rows == null || want.Length == 0) return o; int most = want.Length < 4 ? 0 : want.Length / 5; foreach (var r in rows)
            {
                var all = new StringBuilder(); var of = new List<KeyValuePair<int, int>>(); for (int i = 0; i < r.Bits.Count; i++) { string b = Bare9(r.Bits[i].Key); for (int k = 0; k < b.Length; k++) of.Add(new KeyValuePair<int, int>(i, k * 1000 / b.Length)); all.Append(b); } string s = all.ToString(); if (s.Length == 0) continue; var hits = new List<int[]>(); for (int i = s.IndexOf(want, StringComparison.Ordinal); i >= 0; i = i + want.Length >= s.Length ? -1 : s.IndexOf(want, i + want.Length, StringComparison.Ordinal)) hits.Add(new[] { i, i + want.Length - 1, 0 });
                if (hits.Count == 0 && most > 0) { int from = 0, to = 0, off = int.MaxValue; var cost = new int[want.Length + 1]; var start = new int[want.Length + 1]; for (int i = 0; i <= want.Length; i++) cost[i] = i; for (int j = 0; j < s.Length; j++) { int left = cost[0], was = start[0]; cost[0] = 0; start[0] = j + 1; for (int i = 1; i <= want.Length; i++) { int up = cost[i], us = start[i], c = left + (want[i - 1] == s[j] ? 0 : 1), cs = i == 1 ? j : was; if (up + 1 < c) { c = up + 1; cs = us; } if (cost[i - 1] + 1 < c) { c = cost[i - 1] + 1; cs = start[i - 1]; } left = up; was = us; cost[i] = c; start[i] = cs; } if (cost[want.Length] < off) { off = cost[want.Length]; from = Math.Min(start[want.Length], j); to = j; } } if (off <= most) hits.Add(new[] { from, to, off }); }
                foreach (var h in hits) { Rectangle box = Rectangle.Empty; for (int k = h[0]; k <= h[1]; k++) { var bit = r.Bits[of[k].Key].Value; int len = Math.Max(1, Bare9(r.Bits[of[k].Key].Key).Length), x = bit.X + bit.Width * of[k].Value / 1000; var one = new Rectangle(x, bit.Y, Math.Max(1, bit.Width / len + 1), bit.Height); box = box.IsEmpty ? one : Rectangle.Union(box, one); } o.Add(new KeyValuePair<Rectangle, int>(box, h[2])); }
            }
            return o;
        }
        static int Weight(string t) { return t.Count(char.IsLetterOrDigit); }

        /// <summary>The picture in up to so many pieces from top to bottom, cut only where the paper is empty. One piece when there is little on it, or when it is set in columns that are read one after the other.</summary>
        public static List<byte[]> Pieces(byte[] jpeg, List<Row> rows, int most)
        {
            var whole = new List<byte[]> { jpeg }; if (rows == null || rows.Count < 5 || most < 2) return whole; int all = rows.Sum(r => Weight(r.Text)), want = Math.Min(Math.Min(most, rows.Count / 2), (all + 24) / 38); if (want < 2) return whole;
            if (rows.Count(r => r.Parts > 1 && r.Text.Split(new[] { " | " }, StringSplitOptions.None).Count(x => Weight(x) >= 11) >= 2) >= 3) return whole;
            using (var from = new Bitmap(new MemoryStream(jpeg)))
            {
                int w = from.Width, h = from.Height; if (h < 240 || w < 120) return whole; int stride; byte[] px; using (var b = from.Clone(new Rectangle(0, 0, w, h), PixelFormat.Format24bppRgb)) { var at = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, b.PixelFormat); stride = at.Stride; px = new byte[stride * h]; Marshal.Copy(at.Scan0, px, 0, px.Length); b.UnlockBits(at); }
                var cuts = new List<int> { 0 }; int sum = 0, next = 1; for (int i = 0; i + 1 < rows.Count && next < want; i++)
                {
                    sum += Weight(rows[i].Text); if (sum * want < all * next - all / 6) continue; int top = Math.Max(rows.Take(i + 1).Max(r => r.Box.Bottom), cuts[cuts.Count - 1] + 70), low = Math.Min(rows.Skip(i + 1).Min(r => r.Box.Top), h - 70); int y = Quiet(px, stride, w, top, low); if (y < 0) continue; cuts.Add(y); while (next < want && sum * want >= all * next - all / 6) next++;
                }
                if (cuts.Count < 2) return whole; cuts.Add(h); var o = new List<byte[]>(); for (int i = 0; i + 1 < cuts.Count; i++) using (var piece = from.Clone(new Rectangle(0, cuts[i], w, cuts[i + 1] - cuts[i]), PixelFormat.Format24bppRgb)) o.Add(Eye.Encode(piece, 92)); return o;
            }
        }

        /// <summary>The middle of the widest band without any writing on it between two heights. -1 when there is none, or when the upright rules of a table run through: a cell may be taller than one line, and a row wants its heading.</summary>
        static int Quiet(byte[] px, int stride, int w, int top, int low)
        {
            if (low - top < 5) return -1; var many = new int[low - top]; for (int y = top; y < low; y++) { int n = 0, at = y * stride; for (int x = 2; x < w; x++) { int a = at + x * 3, b = a - 6; if (Math.Abs(px[a] - px[b]) + Math.Abs(px[a + 1] - px[b + 1]) + Math.Abs(px[a + 2] - px[b + 2]) > 90) n++; } many[y - top] = n; }
            int least = many.Min(), best = 0, where = -1; if (least > 5) return -1; for (int i = 0; i < many.Length;) { if (many[i] > least + 2) { i++; continue; } int k = i; while (k < many.Length && many[k] <= least + 2) k++; if (k - i > best) { best = k - i; where = top + (i + k) / 2; } i = k; } return best >= 4 ? where : -1;
        }

        /// <summary>The rough words, for a reader who has the picture before him as well.</summary>
        public static string Told(List<Row> rows) { return rows == null ? "" : string.Join("\n", rows.Select(r => Tidy(r.Text))); }

        /// <summary>It tears figures apart and takes a dash for the word one. What is certain is put right.</summary>
        internal static string Tidy(string s)
        {
            s = Regex.Replace(s, "[０-９]", m => ((char)(m.Value[0] - '０' + '0')).ToString()); s = Regex.Replace(s, @"(?<=\d)\s*[．·•・](?=\d)", "."); s = Regex.Replace(s, @"(?<=\d)\s*[，,]\s*(?=\d{3}(?!\d))", ","); s = Regex.Replace(s, @"(?<=\d)\s*：\s*(?=\d)", ":"); s = Regex.Replace(s, @"(?<=\d)\s*[一—–]\s*(?=\d)", "-"); s = Regex.Replace(s, @"(?<!\d)((?:19|20)\d\d)[-.](\d{1,2})[-.](\d{1,2})(?!\d)", "$1-$2-$3");
            s = Regex.Replace(s, @"(?<=[\u4e00-\u9fff（(「《：，。；、])[^\S\n]+(?=[\d\u4e00-\u9fff（(「《：，。；、）)」》])", ""); s = Regex.Replace(s, @"(?<=\d)[^\S\n]+(?=[\u4e00-\u9fff：，。；、）)」》%％])", ""); return s.Trim();
        }

        /// <summary>Two pictures of one and the same sheet, by what stands on them: 2 when every letter and figure is the same, 1 when every figure is and nearly every letter, 0 otherwise.</summary>
        internal static int Twin(string a, string b)
        {
            string p = Bare(a ?? ""), q = Bare(b ?? ""); if (p.Length < 16 || q.Length < 16) return 0; if (p == q) return 2; Func<string, string> digits = s => new string(s.Where(char.IsDigit).ToArray()); string x = digits(p); if (x.Length < 10 || x != digits(q)) return 0;
            Func<string, HashSet<string>> pairs = s => new HashSet<string>(Enumerable.Range(0, s.Length - 1).Select(i => s.Substring(i, 2))); var u = pairs(p); var v = pairs(q); return u.Intersect(v).Count() >= Math.Max(u.Count, v.Count) * 0.88 ? 1 : 0;
        }

        /// <summary>The bare letters and figures of a sentence.</summary>
        internal static string Bare(string s) { return new string(s.Where(char.IsLetterOrDigit).ToArray()); }

        /// <summary>Whether a careful reading says what the first glance said: every figure, and nearly all of the letters.</summary>
        internal static bool Same(string rough, string careful)
        {
            Func<string, string> figures = s => Regex.Replace(Regex.Replace(Tidy(s), @"(?<!\d)\.|\.(?!\d)", " "), @"[^\d.\n]+", " "); string a = figures(rough), b = figures(careful), run = Regex.Replace(a, @"\s+", ""); foreach (char c in "0123456789.") if (a.Count(x => x == c) != b.Count(x => x == c)) return false; if (b.Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries).Any(x => !run.Contains(x))) return false;
            Func<string, string> letters = s => new string(s.Where(char.IsLetter).ToArray()).ToLowerInvariant(); string p = letters(rough), q = letters(careful); if (q.Length < 2) return true; var pairs = new HashSet<string>(Enumerable.Range(0, Math.Max(0, p.Length - 1)).Select(i => p.Substring(i, 2))); int hit = Enumerable.Range(0, q.Length - 1).Count(i => pairs.Contains(q.Substring(i, 2))); return hit >= (q.Length - 1) * 0.8;
        }
    }
}
