using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Yanzi
{
    /// <summary>A presentation, a document, a workbook or a PDF made small enough to be sent. What takes the room is nearly always the pictures inside: they are drawn anew, no larger than a screen can show. Words, pages and layout stay as they are, and so does the original.</summary>
    static class Slim
    {
        static readonly Regex inside = new Regex(@"^(?:ppt|word|xl)/media/[^/]+\.(?:png|jpe?g|bmp|tiff?)$", RegexOptions.IgnoreCase), most = new Regex(@"(?:小于|不超过|低于|压到|压成|到|<=?|max)?\s*(?<n>\d+(?:\.\d+)?)\s*(?<u>KB|K|MB|M|兆)(?![A-Za-z])\s*(?:以内|以下|左右)?", RegexOptions.IgnoreCase), idle = new Regex(@"(?i)压小|压缩|缩小|一?[点些]|尽量|体积|大小|图片|里面|文件|小|尽可能|越小越好|不超过|小于|以内|以下|左右|到|的|就行|即可|[\s,，、。.]");
        /// <summary>How large a picture may be, and how finely it is kept: from hardly to be seen to only just good enough.</summary>
        static readonly int[][] steps = { new[] { 2560, 88 }, new[] { 1920, 82 }, new[] { 1600, 76 }, new[] { 1280, 70 }, new[] { 1024, 60 }, new[] { 800, 48 }, new[] { 640, 40 } };
        /// <summary>How many bytes are allowed. 0 when nothing is said.</summary>
        public static long Limit(string how) { var m = most.Match(how ?? ""); return !m.Success ? 0 : (long)(double.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture) * (m.Groups["u"].Value.StartsWith("K", StringComparison.OrdinalIgnoreCase) ? 1024 : 1048576)); }
        public static string Odd(string how) { string left = idle.Replace(most.Replace(how ?? "", " "), " ").Trim(); return left.Length == 0 ? null : left; }

        static bool Opaque(Bitmap p)
        {
            if ((p.PixelFormat & PixelFormat.Alpha) == 0 && (p.PixelFormat & PixelFormat.Indexed) == 0) return true; using (var small = new Bitmap(Math.Min(160, p.Width), Math.Min(160, p.Height), PixelFormat.Format32bppArgb)) { using (var g = Graphics.FromImage(small)) { g.InterpolationMode = InterpolationMode.NearestNeighbor; g.DrawImage(p, 0, 0, small.Width, small.Height); } for (int y = 0; y < small.Height; y++) for (int x = 0; x < small.Width; x++) if (small.GetPixel(x, y).A < 250) return false; } return true;
        }
        /// <summary>The same picture with no more dots than wanted. Null when that would not save anything. solid: it has become a JPEG.</summary>
        internal static byte[] Lighter(byte[] was, int px, int quality, out bool solid)
        {
            solid = false; try
            {
                using (var p = new Bitmap(new MemoryStream(was)))
                {
                    if ((int)p.PixelFormat == 8207 || (long)p.Width * p.Height < 60000) return null; solid = Opaque(p); if (!solid && Math.Max(p.Width, p.Height) <= px) return null; double k = Math.Min(1.0, px / (double)Math.Max(p.Width, p.Height)); using (var to = Redrawn(p, Math.Max(1, (int)Math.Round(p.Width * k)), Math.Max(1, (int)Math.Round(p.Height * k)), solid))
                    {
                        if (solid && p.PropertyIdList.Contains(0x112)) to.SetPropertyItem(p.GetPropertyItem(0x112)); byte[] o; if (solid) o = Jpeg(to, quality); else using (var m = new MemoryStream()) { to.Save(m, ImageFormat.Png); o = m.ToArray(); } return o.Length < was.Length * 0.9 ? o : null;
                    }
                }
            } catch (ArgumentException) { return null; } catch (System.Runtime.InteropServices.ExternalException) { return null; }
        }
        internal static Bitmap Redrawn(Image p, int w, int h, bool solid) { var to = new Bitmap(w, h, solid ? PixelFormat.Format24bppRgb : PixelFormat.Format32bppArgb); using (var g = Graphics.FromImage(to)) using (var a = new ImageAttributes()) { if (solid) g.Clear(Color.White); a.SetWrapMode(WrapMode.TileFlipXY); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(p, new Rectangle(0, 0, w, h), 0, 0, p.Width, p.Height, GraphicsUnit.Pixel, a); } return to; }
        internal static byte[] Jpeg(Bitmap p, int quality) { using (var m = new MemoryStream()) using (var e = new EncoderParameters(1)) { e.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality); p.Save(m, ImageCodecInfo.GetImageEncoders().First(x => x.FormatID == ImageFormat.Jpeg.Guid), e); return m.ToArray(); } }

        /// <summary>One round over an Office file. n: how many pictures have become smaller.</summary>
        static byte[] Office(byte[] file, int px, int quality, CancellationToken stop, out int n)
        {
            var parts = new List<KeyValuePair<string, byte[]>>(); using (var z = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read)) foreach (var e in z.Entries) { if (e.FullName.EndsWith("/", StringComparison.Ordinal)) continue; using (var s = e.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); parts.Add(new KeyValuePair<string, byte[]>(e.FullName, m.ToArray())); } }
            var fresh = new System.Collections.Concurrent.ConcurrentDictionary<string, KeyValuePair<string, byte[]>>(StringComparer.OrdinalIgnoreCase); var taken = new HashSet<string>(parts.Select(p => p.Key), StringComparer.OrdinalIgnoreCase); Parallel.ForEach(parts.Where(p => inside.IsMatch(p.Key) && p.Value.Length > 40000), new ParallelOptions { MaxDegreeOfParallelism = 4 }, p =>
            {
                if (stop.IsCancellationRequested) return; bool solid; byte[] b = Lighter(p.Value, px, quality, out solid); if (b == null) return; string name = p.Key; if (solid && !Regex.IsMatch(name, @"\.jpe?g$", RegexOptions.IgnoreCase)) { string bare = name.Substring(0, name.LastIndexOf('.')); name = bare + ".jpg"; lock (taken) for (int k = 2; !taken.Add(name); k++) name = bare + "_" + k + ".jpg"; } else if (!solid && !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return; fresh[p.Key] = new KeyValuePair<string, byte[]>(name, b);
            }); stop.ThrowIfCancellationRequested();
            n = fresh.Count; var moved = fresh.Where(x => x.Key != x.Value.Key).ToList(); var utf = new UTF8Encoding(false); var o = new MemoryStream(); using (var z = new ZipArchive(o, ZipArchiveMode.Create, true)) foreach (var p in parts)
            {
                KeyValuePair<string, byte[]> now; string name = p.Key; byte[] b = p.Value; if (fresh.TryGetValue(p.Key, out now)) { name = now.Key; b = now.Value; } else if (moved.Count > 0 && (name == "[Content_Types].xml" || name.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)))
                {
                    string x = Encoding.UTF8.GetString(b).TrimStart('\ufeff'); foreach (var w in moved) { string a = Path.GetFileName(w.Key), c = Path.GetFileName(w.Value.Key); x = Regex.Replace(x, "(=\"[^\"]*media/)" + Regex.Escape(a) + "(\")", m => m.Groups[1].Value + c + m.Groups[2].Value, RegexOptions.IgnoreCase); }
                    if (name == "[Content_Types].xml" && !Regex.IsMatch(x, "<Default[^>]*Extension=\"jpg\"", RegexOptions.IgnoreCase)) x = Regex.Replace(x, "(<Types[^>]*>)", "$1<Default Extension=\"jpg\" ContentType=\"image/jpeg\"/>"); b = utf.GetBytes(x);
                }
                var e = z.CreateEntry(name, Regex.IsMatch(name, @"\.(?:jpe?g|png|gif|mp4|m4a|mp3|wmv|wma|zip|xlsx|docx|pptx)$", RegexOptions.IgnoreCase) ? CompressionLevel.NoCompression : CompressionLevel.Optimal); using (var s = e.Open()) s.Write(b, 0, b.Length);
            }
            return o.ToArray();
        }

        /// <summary>What else takes room in it, in words: films and sounds are left as they are.</summary>
        static string Heavy(byte[] file)
        {
            try { using (var z = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read)) { var l = z.Entries.Where(e => e.Length > 400000 && !inside.IsMatch(e.FullName) && !e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)).OrderByDescending(e => e.CompressedLength).Take(3).ToList(); return l.Count == 0 ? "" : "。里面还有 " + string.Join("、", l.Select(e => (Film.Kinds.IsMatch(e.Name) ? "一段音视频 " : e.FullName.Contains("embeddings/") ? "一个嵌进去的文件 " : e.FullName.Contains("fonts/") ? "嵌进去的字体 " : "") + e.Name + "（" + Stuff.Told(e.CompressedLength) + "）")) + "，这些没有动"; } } catch (InvalidDataException) { return ""; }
        }

        /// <summary>The file made smaller. limit: 0 when nothing is said about how small.</summary>
        public static byte[] Of(byte[] file, string name, long limit, CancellationToken stop, out string told)
        {
            string kind = Stuff.Kind(file), end = Path.GetExtension(name).ToLowerInvariant(); bool pdf = kind == "pdf"; if (!pdf && !(file.Length > 4 && file[0] == 'P' && file[1] == 'K')) throw new Miss(Regex.IsMatch(end, @"^\.(?:ppt|doc|xls)$") ? "「" + name + "」是旧格式，压不了。请他在 Office 里另存成 " + end + "x 再来" : Regex.IsMatch(end, @"^\.(?:ppt|doc|xls)[xm]$") ? "「" + name + "」加了密码或者坏了，打不开来压" : "「" + name + "」不是 PPT、Word、Excel、PDF。图片用 image，声音视频用 media，别的用 zip"); if (limit > 0 && file.Length <= limit) throw new Miss("「" + name + "」本来就只有 " + Stuff.Told(file.Length) + "，不用压");
            byte[] best = null; int count = 0, at = 0, px = 0; for (int i = limit == 0 ? 2 : 0; i < steps.Length; i++)       // with a limit: as fine as it allows
           
            {
                stop.ThrowIfCancellationRequested(); int n; byte[] b = pdf ? Pdf.Lightened(file, steps[i][0], steps[i][1], out n) : Office(file, steps[i][0], steps[i][1], stop, out n); if (best == null || b.Length < best.Length) { best = b; count = n; at = i; px = steps[i][0]; } if (limit == 0 || b.Length <= limit || n == 0) break;
            }
            string rest = pdf ? "" : Heavy(file); if (best == null || best.Length > file.Length * 0.97) throw new Miss("「" + name + "」" + Stuff.Told(file.Length) + "，里面没有能再压小的图" + (rest.Length > 0 ? rest : "，大的不是图片") + (limit > 0 ? "。压不到那么小，可以分成几份发，或者发网盘链接" : "")); told = Stuff.Told(file.Length) + " → " + Stuff.Told(best.Length) + "，重新存了里面 " + count + " 张大图（最长边不超过 " + px + " 像素" + (at >= 4 ? "，放大看会有点糊" : "，屏幕上看不出差别") + "），文字、版式、页数都没有动" + rest; if (limit > 0 && best.Length > limit) told = "只压到 " + Stuff.Told(best.Length) + "，还没到他要的 " + Stuff.Told(limit) + "：" + told; return best;
        }
    }

    sealed partial class Pdf
    {
        /// <summary>A picture of the file with fewer dots. Null when it is better left alone: masks, black and white pages, colours that are not plain.</summary>
        Flow Lighter(Flow f, int px, int quality)
        {
            if (Called(f.Head, "Subtype") != "Image" || f.Raw.Length < 30000 || f.Head.ContainsKey("Decode") || At(f.Head, "Mask") is List<object> || Number(f.Head, "BitsPerComponent", 8) != 8) return null; object c = At(f.Head, "ColorSpace"); string space = c is Tag ? ((Tag)c).Of : null; var l = c as List<object>; if (l != null && l.Count > 0) { var t = Real(l[0]) as Tag; space = t == null ? null : t.Of; if (space == "ICCBased" && l.Count > 1) { var icc = Real(l[1]) as Flow; double n = icc == null ? 0 : Number(icc.Head, "N", 0); space = n == 3 ? "DeviceRGB" : n == 1 ? "DeviceGray" : null; } } if (space != "DeviceRGB" && space != "DeviceGray" && space != "CalRGB" && space != "CalGray") return null;
            using (var p = Plate(f)) { if (p == null || (int)p.PixelFormat == 8207) return null; double k = Math.Min(1.0, px / (double)Math.Max(p.Width, p.Height)); using (var to = Slim.Redrawn(p, Math.Max(1, (int)Math.Round(p.Width * k)), Math.Max(1, (int)Math.Round(p.Height * k)), true)) { byte[] b = Slim.Jpeg(to, quality); if (b.Length > f.Raw.Length * 0.9) return null; var head = new Dictionary<string, object>(f.Head); foreach (var x in new[] { "DecodeParms", "Length", "Metadata" }) head.Remove(x); head["Width"] = (double)to.Width; head["Height"] = (double)to.Height; head["BitsPerComponent"] = 8.0; head["ColorSpace"] = new Tag { Of = "DeviceRGB" }; head["Filter"] = new Tag { Of = "DCTDecode" }; return new Flow { Head = head, Raw = b }; } }
        }
        static byte[] Pressed(byte[] b) { using (var o = new MemoryStream()) { o.WriteByte(0x78); o.WriteByte(0x9C); using (var z = new DeflateStream(o, CompressionLevel.Optimal, true)) z.Write(b, 0, b.Length); uint a = 1, s = 0; foreach (byte x in b) { a = (a + x) % 65521; s = (s + a) % 65521; } foreach (int k in new[] { 24, 16, 8, 0 }) o.WriteByte((byte)((s << 16 | a) >> k)); return o.ToArray(); } }

        /// <summary>The whole file once more, with everything the catalogue leads to: bookmarks, forms and links stay. Only its large pictures are drawn anew, and what older versions have left behind is gone.</summary>
        internal static byte[] Lightened(byte[] file, int px, int quality, out int n)
        {
            var p = new Pdf(); if (!p.Open(file)) throw new Miss("这个 PDF 加了密，要先用密码打开、另存一份没有密码的"); var root = p.Root(); if (root == null) throw new Miss("这个 PDF 读不出目录，可能坏了"); int first = p.things.OrderBy(x => x.Key).Last(x => ReferenceEquals(x.Value, root)).Key; var masks = new HashSet<int>(); foreach (var f in p.things.Values.OfType<Flow>()) foreach (var k in new[] { "SMask", "Mask" }) { object m; if (f.Head.TryGetValue(k, out m) && m is Link) masks.Add(((Link)m).At); }
            var numbers = new Dictionary<int, int>(); var todo = new Queue<int>(); var order = new List<int>(); Func<int, string> link = old => { if (!p.things.ContainsKey(old)) return "null"; int to; if (!numbers.TryGetValue(old, out to)) { to = numbers[old] = numbers.Count + 1; todo.Enqueue(old); order.Add(old); } return to + " 0 R"; }; var o = new MemoryStream(); Action<string> put = s => { var b = latin.GetBytes(s); o.Write(b, 0, b.Length); }; put("%PDF-1.7\n%\u00e2\u00e3\u00cf\u00d3\n"); link(first); int info = 0; var about = Regex.Matches(latin.GetString(file), @"/Info\s+(\d{1,9})\s+\d+\s+R").Cast<Match>().LastOrDefault(); if (about != null && p.things.ContainsKey(int.Parse(about.Groups[1].Value))) { link(int.Parse(about.Groups[1].Value)); info = numbers[int.Parse(about.Groups[1].Value)]; }
            var at = new Dictionary<int, long>(); n = 0; while (todo.Count > 0)
            {
                int old = todo.Dequeue(); object x = p.things[old]; at[numbers[old]] = o.Position; var b = new StringBuilder().Append(numbers[old]).Append(" 0 obj\n"); var f = x as Flow; if (f == null) { Spell(x, b, link); put(b.Append("\nendobj\n").ToString()); continue; }
                if (!masks.Contains(old)) try { var less = p.Lighter(f, px, quality); if (less != null) { f = less; n++; } } catch (ArgumentException) { } catch (InvalidCastException) { } catch (InvalidDataException) { } catch (System.Runtime.InteropServices.ExternalException) { }
                var head = new Dictionary<string, object>(f.Head); byte[] raw = f.Raw; if (!head.ContainsKey("Filter") && raw.Length > 300) { var small = Pressed(raw); if (small.Length < raw.Length) { raw = small; head["Filter"] = new Tag { Of = "FlateDecode" }; head.Remove("DecodeParms"); } } head["Length"] = (double)raw.Length; Spell(head, b, link); b.Append("\nstream\n"); put(b.ToString()); o.Write(raw, 0, raw.Length); put("\nendstream\nendobj\n");
            }
            long table = o.Position; put("xref\n0 " + (numbers.Count + 1) + "\n0000000000 65535 f \n"); for (int i = 1; i <= numbers.Count; i++) put(at[i].ToString("0000000000") + " 00000 n \n"); put("trailer\n<< /Size " + (numbers.Count + 1) + " /Root 1 0 R" + (info > 0 ? " /Info " + info + " 0 R" : "") + " >>\nstartxref\n" + table + "\n%%EOF\n"); return o.ToArray();
        }
    }
}
