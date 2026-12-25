using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>The words of a PDF file, line by line, without opening it. Understood is what offices, browsers and Windows' own PDF printer write. A scanned page has no words, and a locked file is left alone.</summary>
    sealed partial class Pdf
    {
        sealed class Tag { public string Of; }                 // /Name
        sealed class Link { public int At; }                   // 12 0 R
        sealed class Op { public string Of; }                  // a word of the page's own little language
        sealed class Flow { public Dictionary<string, object> Head; public byte[] Raw; }
        sealed class Face { public Dictionary<int, string> Map; public bool Two, Plain2, Blind; public Encoding Local; public Dictionary<int, double> Wide = new Dictionary<int, double>(); public double Usual = 500; }
        sealed class Piece { public double X0, X1, Y, H; public string Text; }

        static readonly Encoding latin = Encoding.GetEncoding(28591), western = Encoding.GetEncoding(1252);
        readonly Dictionary<int, object> things = new Dictionary<int, object>(); readonly Dictionary<object, Face> faces = new Dictionary<object, Face>(); int lost, seen;

        /// <summary>Null when there are no words to be had: scanned, locked, or written in a way that is not known here.</summary>
        public static string Text(byte[] file)
        {
            if (file.Length < 60 || file.Length > 60000000 || latin.GetString(file, 0, Math.Min(1024, file.Length)).IndexOf("%PDF", StringComparison.Ordinal) < 0) return null;
            try { return new Pdf().Whole(file); } catch (FormatException) { return null; } catch (ArgumentException) { return null; } catch (InvalidDataException) { return null; } catch (InvalidCastException) { return null; } catch (IndexOutOfRangeException) { return null; }
        }

        /// <summary>The pictures of a scanned file, page by page, as JPEG. Empty when there are none that can be read here.</summary>
        public static List<byte[]> Shown(byte[] file, int most)
        {
            var p = new Pdf(); try { p.Whole(file); } catch (FormatException) { } catch (ArgumentException) { } catch (InvalidDataException) { } catch (InvalidCastException) { } catch (IndexOutOfRangeException) { }
            var o = new List<byte[]>(); foreach (var f in p.things.OrderBy(x => x.Key).Select(x => x.Value).OfType<Flow>().Where(f => p.Called(f.Head, "Subtype") == "Image")) { if (o.Count >= most) break; try { var j = p.Picture(f); if (j != null) o.Add(j); } catch (ArgumentException) { } catch (InvalidCastException) { } catch (InvalidDataException) { } catch (System.Runtime.InteropServices.ExternalException) { } } return o;
        }

        byte[] Picture(Flow f) { using (var p = Plate(f)) return p == null ? null : Small(p); }
        /// <summary>The dots of a picture that stands in the file. Null when it is too small, too large, or kept in a way that is not known here.</summary>
        System.Drawing.Bitmap Plate(Flow f)
        {
            int w = (int)Number(f.Head, "Width", 0), h = (int)Number(f.Head, "Height", 0); if (w < 200 || h < 100 || (long)w * h > 60000000) return null; object how = At(f.Head, "Filter"); var steps = how is Tag ? new List<string> { ((Tag)how).Of } : how is List<object> ? ((List<object>)how).Select(Real).OfType<Tag>().Select(t => t.Of).ToList() : new List<string>(); string last = steps.LastOrDefault();
            if (last == "DCTDecode" || last == "DCT") { var b = f.Raw; if (steps.Count > 1) b = Data(new Flow { Raw = f.Raw, Head = new Dictionary<string, object> { { "Filter", steps.Take(steps.Count - 1).Select(x => (object)new Tag { Of = x }).ToList() } } }); return new System.Drawing.Bitmap(new MemoryStream(b)); }
            if (last != "FlateDecode" && last != "Fl" && last != null) return null; var d = Data(f); int bits = (int)Number(f.Head, "BitsPerComponent", 8), row1 = (w * bits + 7) / 8; var parms = At(f.Head, "DecodeParms") as Dictionary<string, object>; bool guess = parms != null && Number(parms, "Predictor", 1) >= 10; int over = guess ? 1 : 0, parts = 0; foreach (int n in new[] { 3, 1, 4 }) if (d.Length >= (long)((w * n * bits + 7) / 8 + over) * h) { parts = n; if (n == 3 || n == 1) break; } if (d.Length >= (long)((w * 4 * bits + 7) / 8 + over) * h && bits == 8) parts = 4; if (parts == 0 || bits != 8 && !(bits == 1 && parts == 1)) return null;
            int line = (w * parts * bits + 7) / 8, unit = Math.Max(1, parts * bits / 8); var above = new byte[line]; var now = new byte[line]; var b1 = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            {
                var into = b1.LockBits(new System.Drawing.Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.WriteOnly, b1.PixelFormat); var o = new byte[into.Stride]; for (int y = 0, at = 0; y < h; y++)
                {
                    int way = guess ? d[at++] : 0; Buffer.BlockCopy(d, at, now, 0, line); at += line; if (way > 0) for (int x = 0; x < line; x++) { int a = x >= unit ? now[x - unit] : 0, u = above[x], c = x >= unit ? above[x - unit] : 0, add = way == 1 ? a : way == 2 ? u : way == 3 ? (a + u) / 2 : 0; if (way == 4) { int q = a + u - c, qa = Math.Abs(q - a), qu = Math.Abs(q - u), qc = Math.Abs(q - c); add = qa <= qu && qa <= qc ? a : qu <= qc ? u : c; } now[x] = (byte)(now[x] + add); }
                    for (int x = 0; x < w; x++) { byte r, g, k; if (parts == 3) { r = now[3 * x]; g = now[3 * x + 1]; k = now[3 * x + 2]; } else if (parts == 4) { int ink = 255 - now[4 * x + 3]; r = (byte)((255 - now[4 * x]) * ink / 255); g = (byte)((255 - now[4 * x + 1]) * ink / 255); k = (byte)((255 - now[4 * x + 2]) * ink / 255); } else r = g = k = bits == 1 ? (byte)((now[x / 8] >> (7 - x % 8) & 1) * 255) : now[x]; o[3 * x] = k; o[3 * x + 1] = g; o[3 * x + 2] = r; }
                    System.Runtime.InteropServices.Marshal.Copy(o, 0, into.Scan0 + y * into.Stride, into.Stride); var t = above; above = now; now = t;
                }
                b1.UnlockBits(into); return b1;
            }
        }

        static byte[] Small(System.Drawing.Image i) { double k = Math.Min(1.0, 1600.0 / Math.Max(i.Width, i.Height)); using (var to = new System.Drawing.Bitmap(Math.Max(1, (int)(i.Width * k)), Math.Max(1, (int)(i.Height * k)), System.Drawing.Imaging.PixelFormat.Format24bppRgb)) { using (var g = System.Drawing.Graphics.FromImage(to)) { g.Clear(System.Drawing.Color.White); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(i, 0, 0, to.Width, to.Height); } return Eye.Encode(to, 85); } }

        static readonly Regex begins = new Regex(@"(?<!\d)(\d{1,9})\s+\d{1,5}\s+obj(?![a-z])", RegexOptions.Compiled);
        /// <summary>Takes the file apart into its numbered things. False when it is locked.</summary>
        bool Open(byte[] file)
        {
            string s = latin.GetString(file); if (Regex.IsMatch(s, @"/Encrypt\s+\d+\s+\d+\s+R")) return false;
            for (var m = begins.Match(s); m.Success; )
            {
                int i = m.Index + m.Length, n = int.Parse(m.Groups[1].Value); object o = Read(s, ref i); var head = o as Dictionary<string, object>; Skip(s, ref i);
                if (head != null && string.CompareOrdinal(s, i, "stream", 0, 6) == 0)
                {
                    i += 6; if (i < s.Length && s[i] == '\r') i++; if (i < s.Length && s[i] == '\n') i++; object size; int len = head.TryGetValue("Length", out size) && size is double ? (int)(double)size : -1, end = len < 0 || i + len > s.Length ? -1 : i + len;
                    if (end >= 0) { int k = end; while (k < s.Length && k < end + 4 && char.IsWhiteSpace(s[k])) k++; if (string.CompareOrdinal(s, k, "endstream", 0, 9) != 0) end = -1; } if (end < 0) { end = s.IndexOf("endstream", i, StringComparison.Ordinal); if (end < 0) end = s.Length; else if (end > i && s[end - 1] == '\n') end -= end > i + 1 && s[end - 2] == '\r' ? 2 : 1; }
                    var raw = new byte[end - i]; Buffer.BlockCopy(file, i, raw, 0, raw.Length); o = new Flow { Head = head, Raw = raw }; i = end;
                }
                things[n] = o; m = begins.Match(s, Math.Max(i, m.Index + m.Length));
            }
            foreach (var pack in things.Values.OfType<Flow>().Where(f => Called(f.Head, "Type") == "ObjStm").ToList())       // many small things pressed into one
            {
                string t = latin.GetString(Data(pack)); int n = (int)Number(pack.Head, "N", 0), first = (int)Number(pack.Head, "First", 0), i = 0; for (int k = 0; k < n; k++) { object a = Read(t, ref i), b = Read(t, ref i); if (!(a is double) || !(b is double)) break; int at = first + (int)(double)b; if (at < t.Length && !things.ContainsKey((int)(double)a)) things[(int)(double)a] = Read(t, ref at); }
            }
            return true;
        }

        string Whole(byte[] file)
        {
            if (!Open(file)) return null; var pages = new List<KeyValuePair<Dictionary<string, object>, Dictionary<string, object>>>(); var root = things.Values.OfType<Dictionary<string, object>>().LastOrDefault(d => Called(d, "Type") == "Catalog"); if (root != null) Walk(At(root, "Pages") as Dictionary<string, object>, null, pages, 0);
            if (pages.Count == 0) foreach (var d in things.OrderBy(x => x.Key).Select(x => x.Value).OfType<Dictionary<string, object>>().Where(d => Called(d, "Type") == "Page")) pages.Add(new KeyValuePair<Dictionary<string, object>, Dictionary<string, object>>(d, At(d, "Resources") as Dictionary<string, object>));
            var o1 = new List<string>(); foreach (var p in pages.Take(500))
            {
                var pieces = new List<Piece>(); object body = At(p.Key, "Contents"); var parts = body is List<object> ? ((List<object>)body).Select(Real).OfType<Flow>().ToList() : body is Flow ? new List<Flow> { (Flow)body } : new List<Flow>();
                Play(string.Join("\n", parts.Select(f => latin.GetString(Data(f)))), p.Value, new[] { 1.0, 0, 0, 1, 0, 0 }, pieces, 0); Filled(p.Key, pieces); string said = Lines(pieces); if (said.Length > 0) o1.Add(said);
            }
            string all = string.Join("\n\n", o1); return seen == 0 || lost * 50 > seen || all.Trim().Length == 0 ? null : all;
        }

        void Walk(Dictionary<string, object> at, Dictionary<string, object> means, List<KeyValuePair<Dictionary<string, object>, Dictionary<string, object>>> o, int deep)
        {
            if (at == null || deep > 40 || o.Count > 5000) return; var own = At(at, "Resources") as Dictionary<string, object> ?? means; var kids = At(at, "Kids") as List<object>; if (kids == null) { o.Add(new KeyValuePair<Dictionary<string, object>, Dictionary<string, object>>(at, own)); return; }
            foreach (var k in kids) Walk(Real(k) as Dictionary<string, object>, own, o, deep + 1);
        }

        // ---- the written form: numbers, names, words, lists

        static bool Ends(char c) { return c == '(' || c == ')' || c == '<' || c == '>' || c == '[' || c == ']' || c == '{' || c == '}' || c == '/' || c == '%' || c <= ' '; }
        static void Skip(string s, ref int i) { while (i < s.Length) { if (s[i] <= ' ') i++; else if (s[i] == '%') { while (i < s.Length && s[i] != '\n' && s[i] != '\r') i++; } else return; } }

        static object Read(string s, ref int i)
        {
            Skip(s, ref i); if (i >= s.Length) return null; char c = s[i];
            if (c == '/') { int a = ++i; while (i < s.Length && !Ends(s[i])) i++; string n = s.Substring(a, i - a); if (n.IndexOf('#') >= 0) n = Regex.Replace(n, "#([0-9A-Fa-f]{2})", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString()); return new Tag { Of = n }; }
            if (c == '(') return Spoken(s, ref i);
            if (c == '<' && i + 1 < s.Length && s[i + 1] == '<')
            {
                i += 2; var d = new Dictionary<string, object>(); while (true) { Skip(s, ref i); if (i >= s.Length) return d; if (s[i] == '>') { i += 2; return d; } var k = Read(s, ref i) as Tag; if (k == null) { if (i >= s.Length) return d; continue; } d[k.Of] = Read(s, ref i); }
            }
            if (c == '<') { int a = ++i; while (i < s.Length && s[i] != '>') i++; string h = Regex.Replace(s.Substring(a, i - a), "[^0-9A-Fa-f]", ""); i++; if (h.Length % 2 == 1) h += "0"; var b = new StringBuilder(); for (int k = 0; k < h.Length; k += 2) b.Append((char)Convert.ToInt32(h.Substring(k, 2), 16)); return b.ToString(); }
            if (c == '[') { i++; var l = new List<object>(); while (true) { Skip(s, ref i); if (i >= s.Length) return l; if (s[i] == ']') { i++; return l; } int was = i; l.Add(Read(s, ref i)); if (i == was) i++; } }
            if (c == '-' || c == '+' || c == '.' || c >= '0' && c <= '9')
            {
                int a = i++; while (i < s.Length && (s[i] == '.' || s[i] == '-' || s[i] >= '0' && s[i] <= '9')) i++; double v; if (!double.TryParse(s.Substring(a, i - a), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) v = 0;
                if (c >= '0' && c <= '9' && v == Math.Floor(v)) { int k = i, z; while (k < s.Length && s[k] == ' ') k++; z = k; while (k < s.Length && s[k] >= '0' && s[k] <= '9') k++; if (k > z && k - z < 6) { int y = k; while (k < s.Length && s[k] == ' ') k++; if (k > y && k < s.Length && s[k] == 'R' && (k + 1 >= s.Length || Ends(s[k + 1]))) { i = k + 1; return new Link { At = (int)v }; } } } return v;
            }
            if (c == ')' || c == ']' || c == '>' || c == '{' || c == '}') { i++; return null; }
            int from = i; while (i < s.Length && !Ends(s[i])) i++; return new Op { Of = s.Substring(from, i - from) };
        }

        static string Spoken(string s, ref int i)
        {
            var b = new StringBuilder(); int deep = 1; i++; while (i < s.Length)
            {
                char c = s[i++]; if (c == '(') deep++; else if (c == ')') { if (--deep == 0) break; } else if (c == '\\' && i < s.Length)
                {
                    c = s[i++]; if (c >= '0' && c <= '7') { int v = c - '0'; for (int k = 0; k < 2 && i < s.Length && s[i] >= '0' && s[i] <= '7'; k++) v = v * 8 + s[i++] - '0'; b.Append((char)(v & 255)); continue; } if (c == '\r') { if (i < s.Length && s[i] == '\n') i++; continue; } if (c == '\n') continue; c = c == 'n' ? '\n' : c == 'r' ? '\r' : c == 't' ? '\t' : c == 'b' ? '\b' : c == 'f' ? '\f' : c;
                }
                b.Append(c);
            }
            return b.ToString();
        }

        object Real(object o) { for (int k = 0; o is Link && k < 20; k++) { object x; o = things.TryGetValue(((Link)o).At, out x) ? x : null; } return o; }
        object At(Dictionary<string, object> d, string name) { object o; return d != null && d.TryGetValue(name, out o) ? Real(o) : null; }
        string Called(Dictionary<string, object> d, string name) { var t = At(d, name) as Tag; return t == null ? null : t.Of; }
        double Number(Dictionary<string, object> d, string name, double otherwise) { object o = At(d, name); return o is double ? (double)o : otherwise; }

        byte[] Data(Flow f)
        {
            var b = f.Raw; object how = At(f.Head, "Filter"); var steps = how is Tag ? new List<string> { ((Tag)how).Of } : how is List<object> ? ((List<object>)how).Select(Real).OfType<Tag>().Select(t => t.Of).ToList() : new List<string>();
            foreach (string step in steps)
            {
                if (step == "FlateDecode" || step == "Fl") { if (b.Length < 3) return new byte[0]; var o = new MemoryStream(); try { using (var z = new DeflateStream(new MemoryStream(b, 2, b.Length - 2), CompressionMode.Decompress)) z.CopyTo(o); } catch (InvalidDataException) { } b = o.ToArray(); }
                else if (step == "ASCIIHexDecode" || step == "AHx") { int i = 0; b = latin.GetBytes((string)Read("<" + latin.GetString(b).Split('>')[0] + ">", ref i)); }
                else if (step == "ASCII85Decode" || step == "A85") b = Eightyfive(b);
                else return new byte[0];       // a picture, or something as rare
            }
            return b;
        }

        static byte[] Eightyfive(byte[] b)
        {
            var o = new MemoryStream(); long v = 0; int n = 0; for (int i = 0; i < b.Length; i++)
            {
                byte c = b[i]; if (c == '~') break; if (c == 'z' && n == 0) { o.Write(new byte[4], 0, 4); continue; } if (c < '!' || c > 'u') continue; v = v * 85 + (c - '!'); if (++n < 5) continue; for (int k = 3; k >= 0; k--) o.WriteByte((byte)(v >> (8 * k))); v = 0; n = 0;
            }
            if (n > 1) { for (int k = n; k < 5; k++) v = v * 85 + 84; for (int k = 3; k > 4 - n; k--) o.WriteByte((byte)(v >> (8 * k))); } return o.ToArray();
        }

        // ---- letters

        static readonly Dictionary<string, string> glyphs = new Dictionary<string, string> { { "space", " " }, { "nbspace", " " }, { "exclam", "!" }, { "quotedbl", "\"" }, { "numbersign", "#" }, { "dollar", "$" }, { "percent", "%" }, { "ampersand", "&" }, { "quotesingle", "'" }, { "quoteright", "’" }, { "quoteleft", "‘" }, { "quotedblleft", "“" }, { "quotedblright", "”" }, { "parenleft", "(" }, { "parenright", ")" }, { "asterisk", "*" }, { "plus", "+" }, { "comma", "," }, { "hyphen", "-" }, { "minus", "-" }, { "period", "." }, { "slash", "/" }, { "zero", "0" }, { "one", "1" }, { "two", "2" }, { "three", "3" }, { "four", "4" }, { "five", "5" }, { "six", "6" }, { "seven", "7" }, { "eight", "8" }, { "nine", "9" }, { "colon", ":" }, { "semicolon", ";" }, { "less", "<" }, { "equal", "=" }, { "greater", ">" }, { "question", "?" }, { "at", "@" }, { "bracketleft", "[" }, { "backslash", "\\" }, { "bracketright", "]" }, { "underscore", "_" }, { "braceleft", "{" }, { "bar", "|" }, { "braceright", "}" }, { "endash", "–" }, { "emdash", "—" }, { "bullet", "•" }, { "ellipsis", "…" }, { "fi", "fi" }, { "fl", "fl" }, { "ff", "ff" }, { "ffi", "ffi" }, { "ffl", "ffl" }, { "copyright", "©" }, { "registered", "®" }, { "trademark", "™" }, { "degree", "°" }, { "Euro", "€" }, { "sterling", "£" }, { "yen", "¥" }, { "section", "§" }, { "multiply", "×" }, { "divide", "÷" } };
        static string Glyph(string n) { string t; if (n.Length == 1) return n; if (glyphs.TryGetValue(n, out t)) return t; var m = Regex.Match(n, "^u(?:ni)?([0-9A-Fa-f]{4,5})"); return m.Success ? char.ConvertFromUtf32(Convert.ToInt32(m.Groups[1].Value, 16)) : null; }

        static string Wide(string hex) { hex = Regex.Replace(hex, @"\s", ""); if (hex.Length <= 2) return hex.Length == 0 ? "" : ((char)Convert.ToInt32(hex, 16)).ToString(); var b = new byte[hex.Length / 2]; for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16); return Encoding.BigEndianUnicode.GetString(b); }

        Face Faced(object of)
        {
            Face f; var d = Real(of) as Dictionary<string, object>; if (d == null) return new Face { Blind = true }; if (faces.TryGetValue(d, out f)) return f; f = faces[d] = new Face(); bool pair = Called(d, "Subtype") == "Type0"; f.Two = pair;
            var to = At(d, "ToUnicode") as Flow; if (to != null)
            {
                string t = latin.GetString(Data(to)); f.Map = new Dictionary<int, string>(); var room = Regex.Match(t, @"begincodespacerange\s*<([0-9A-Fa-f\s]+)>"); if (room.Success && pair) f.Two = Regex.Replace(room.Groups[1].Value, @"\s", "").Length > 2;
                foreach (Match b in Regex.Matches(t, "beginbfchar(.*?)endbfchar", RegexOptions.Singleline)) foreach (Match m in Regex.Matches(b.Groups[1].Value, @"<([0-9A-Fa-f\s]+)>\s*<([0-9A-Fa-f\s]*)>")) f.Map[Convert.ToInt32(Regex.Replace(m.Groups[1].Value, @"\s", ""), 16)] = Wide(m.Groups[2].Value);
                foreach (Match b in Regex.Matches(t, "beginbfrange(.*?)endbfrange", RegexOptions.Singleline)) foreach (Match m in Regex.Matches(b.Groups[1].Value, @"<([0-9A-Fa-f\s]+)>\s*<([0-9A-Fa-f\s]+)>\s*(?:<([0-9A-Fa-f\s]*)>|\[(.*?)\])", RegexOptions.Singleline))
                {
                    int a = Convert.ToInt32(Regex.Replace(m.Groups[1].Value, @"\s", ""), 16), z = Math.Min(Convert.ToInt32(Regex.Replace(m.Groups[2].Value, @"\s", ""), 16), a + 65535); if (m.Groups[4].Success) { foreach (Match x in Regex.Matches(m.Groups[4].Value, "<([0-9A-Fa-f\\s]*)>")) { if (a > z) break; f.Map[a++] = Wide(x.Groups[1].Value); } continue; }
                    string first = Wide(m.Groups[3].Value); if (first.Length == 0) continue; for (int k = a; k <= z; k++) f.Map[k] = first.Substring(0, first.Length - 1) + (char)(first[first.Length - 1] + (k - a));
                }
            }
            if (pair)
            {
                string kind = Called(d, "Encoding") ?? ""; if (f.Map == null || f.Map.Count == 0) { if (Regex.IsMatch(kind, "UCS2|UTF16")) f.Plain2 = true; else if (kind.StartsWith("GB", StringComparison.Ordinal)) f.Local = Encoding.GetEncoding(936); else f.Blind = true; }
                var kids = At(d, "DescendantFonts") as List<object>; var own = kids == null || kids.Count == 0 ? null : Real(kids[0]) as Dictionary<string, object>; f.Usual = Number(own, "DW", 1000); var w = At(own, "W") as List<object>;
                for (int i = 0; w != null && i + 1 < w.Count; ) { object a = Real(w[i]), b = Real(w[i + 1]); if (!(a is double)) break; int c = (int)(double)a; if (b is List<object>) { foreach (var x in (List<object>)b) f.Wide[c++] = Real(x) is double ? (double)Real(x) : f.Usual; i += 2; } else { if (!(b is double) || i + 2 >= w.Count || !(Real(w[i + 2]) is double)) break; for (int k = c; k <= (int)(double)b && k < c + 70000; k++) f.Wide[k] = (double)Real(w[i + 2]); i += 3; } }
                return f;
            }
            int at = (int)Number(d, "FirstChar", 0); var sizes = At(d, "Widths") as List<object>; if (sizes != null) foreach (var x in sizes) { object v = Real(x); f.Wide[at++] = v is double ? (double)v : 500; }
            else for (int k = 32; k < 256; k++) f.Wide[k] = "iljtfrI.,:;'|![]() ".IndexOf((char)k) >= 0 ? 285 : "mwMW@".IndexOf((char)k) >= 0 ? 850 : char.IsUpper((char)k) ? 690 : 545;
            if (Called(d, "Subtype") == "Type3") foreach (var k in f.Wide.Keys.ToList()) f.Wide[k] = f.Wide[k] * 1000 * Scale(At(d, "FontMatrix") as List<object>);
            var how = At(d, "Encoding") as Dictionary<string, object>; var other = At(how, "Differences") as List<object>; if (f.Map == null || f.Map.Count == 0) { f.Map = new Dictionary<int, string>(); for (int k = 0; k < 256; k++) f.Map[k] = western.GetString(new[] { (byte)k }); if (other != null) { int c = 0; foreach (var x in other) { object v = Real(x); if (v is double) c = (int)(double)v; else if (v is Tag) f.Map[c++] = Glyph(((Tag)v).Of) ?? "\uFFFD"; } } }
            return f;
        }
        static double Scale(List<object> m) { return m != null && m.Count > 0 && m[0] is double ? Math.Abs((double)m[0]) : 0.001; }

        // ---- the page

        static double[] Times(double[] a, double[] b) { return new[] { a[0] * b[0] + a[1] * b[2], a[0] * b[1] + a[1] * b[3], a[2] * b[0] + a[3] * b[2], a[2] * b[1] + a[3] * b[3], a[4] * b[0] + a[5] * b[2] + b[4], a[4] * b[1] + a[5] * b[3] + b[5] }; }

        void Play(string s, Dictionary<string, object> means, double[] ctm, List<Piece> o, int deep)
        {
            var kept = new Stack<double[]>(); var held = new List<object>(); Face face = null; double size = 1, gap = 0, word = 0, flat = 1, lead = 0, rise = 0; double[] tm = { 1, 0, 0, 1, 0, 0 }, line = tm; Func<int, double> n = k => k < held.Count && held[k] is double ? (double)held[k] : 0;
            Action<double, double> down = (x, y) => { line = Times(new[] { 1, 0, 0, 1, x, y }, line); tm = line; };
            Action<string> show = raw =>
            {
                if (face == null) return; var b = new StringBuilder(); double wide = 0; var codes = new List<KeyValuePair<string, double>>();
                if (face.Local != null) { string t = face.Local.GetString(latin.GetBytes(raw)); foreach (char c in t) codes.Add(new KeyValuePair<string, double>(c.ToString(), c < 128 ? 500 : 1000)); }
                else for (int i = 0; i < raw.Length; i += face.Two ? 2 : 1) { int c = face.Two ? raw[i] << 8 | (i + 1 < raw.Length ? raw[i + 1] : 0) : raw[i]; string t; double w; if (face.Blind) t = "\uFFFD"; else if (face.Plain2) t = ((char)c).ToString(); else if (!face.Map.TryGetValue(c, out t)) t = face.Two && c < 4 ? "" : "\uFFFD"; if (!face.Wide.TryGetValue(c, out w)) w = face.Usual; codes.Add(new KeyValuePair<string, double>(t, w)); if (c == 32 && !face.Two) wide += word * flat; }
                foreach (var c in codes) { b.Append(c.Key); wide += (c.Value / 1000 * size + gap) * flat; if (c.Key.Trim().Length > 0) seen++; if (c.Key == "\uFFFD") lost++; }
                var from = Times(new[] { 1, 0, 0, 1, 0, rise }, Times(tm, ctm)); tm = Times(new[] { 1, 0, 0, 1, wide, 0 }, tm); var to = Times(new[] { 1, 0, 0, 1, 0, rise }, Times(tm, ctm)); string said = b.ToString().Replace("\u00AD", "-").Replace('\u00A0', ' '); if (said.Length > 0) o.Add(new Piece { X0 = Math.Min(from[4], to[4]), X1 = Math.Max(from[4], to[4]), Y = from[5], H = Math.Max(0.5, Math.Abs(size) * Math.Sqrt(from[2] * from[2] + from[3] * from[3])), Text = said });
            };
            for (int i = 0; i < s.Length && o.Count < 400000; )
            {
                Skip(s, ref i); if (i >= s.Length) break; int was = i; object x = Read(s, ref i); if (i == was) { i++; continue; } var op = x as Op; if (op == null) { held.Add(x); if (held.Count > 200) held.RemoveAt(0); continue; }
                switch (op.Of)
                {
                    case "true": case "false": case "null": held.Add(null); continue;
                    case "q": kept.Push(ctm); break;
                    case "Q": if (kept.Count > 0) ctm = kept.Pop(); break;
                    case "cm": ctm = Times(new[] { n(0), n(1), n(2), n(3), n(4), n(5) }, ctm); break;
                    case "BT": tm = line = new[] { 1.0, 0, 0, 1, 0, 0 }; break;
                    case "Tf": { var all = At(means, "Font") as Dictionary<string, object>; object of; var name = held.Count > 1 ? held[held.Count - 2] as Tag : null; face = name != null && all != null && all.TryGetValue(name.Of, out of) ? Faced(of) : new Face { Blind = true }; size = n(held.Count - 1); break; }
                    case "Tc": gap = n(0); break;
                    case "Tw": word = n(0); break;
                    case "Tz": flat = n(0) / 100; break;
                    case "TL": lead = n(0); break;
                    case "Ts": rise = n(0); break;
                    case "Td": down(n(0), n(1)); break;
                    case "TD": lead = -n(1); down(n(0), n(1)); break;
                    case "Tm": tm = line = new[] { n(0), n(1), n(2), n(3), n(4), n(5) }; break;
                    case "T*": down(0, -lead); break;
                    case "Tj": if (held.Count > 0 && held[held.Count - 1] is string) show((string)held[held.Count - 1]); break;
                    case "'": down(0, -lead); if (held.Count > 0 && held[held.Count - 1] is string) show((string)held[held.Count - 1]); break;
                    case "\"": word = n(0); gap = n(1); down(0, -lead); if (held.Count > 2 && held[2] is string) show((string)held[2]); break;
                    case "TJ": if (held.Count > 0 && held[held.Count - 1] is List<object>) foreach (var part in (List<object>)held[held.Count - 1]) if (part is string) show((string)part); else if (part is double) tm = Times(new[] { 1, 0, 0, 1, -(double)part / 1000 * size * flat, 0 }, tm); break;
                    case "Do":
                        {
                            var all = At(means, "XObject") as Dictionary<string, object>; object of; var name = held.Count > 0 ? held[held.Count - 1] as Tag : null; var form = name != null && all != null && all.TryGetValue(name.Of, out of) ? Real(of) as Flow : null; if (form == null || deep > 6 || Called(form.Head, "Subtype") != "Form") break;
                            var m = At(form.Head, "Matrix") as List<object>; var by = m != null && m.Count == 6 && m.All(v => v is double) ? m.Select(v => (double)v).ToArray() : new[] { 1.0, 0, 0, 1, 0, 0 }; Play(latin.GetString(Data(form)), At(form.Head, "Resources") as Dictionary<string, object> ?? means, Times(by, ctm), o, deep + 1); break;
                        }
                    case "ID": { int e = i; do { e = s.IndexOf("EI", e + 1, StringComparison.Ordinal); } while (e > 0 && !(s[e - 1] <= ' ' && (e + 2 >= s.Length || s[e + 2] <= ' '))); if (e < 0) return; i = e + 2; break; }
                }
                held.Clear();
            }
        }

        /// <summary>What somebody has filled into the fields of a form lies beside the page.</summary>
        void Filled(Dictionary<string, object> page, List<Piece> o)
        {
            var notes = At(page, "Annots") as List<object>; if (notes == null) return; foreach (var a in notes.Select(Real).OfType<Dictionary<string, object>>())
            {
                if (Called(a, "Subtype") != "Widget") continue; object v = At(a, "V") ?? At(At(a, "Parent") as Dictionary<string, object>, "V"); var t = v as string; var box = At(a, "Rect") as List<object>; if (string.IsNullOrEmpty(t) || box == null || box.Count != 4 || !box.All(x => x is double)) continue;
                if (t.StartsWith("\u00FE\u00FF", StringComparison.Ordinal)) t = Encoding.BigEndianUnicode.GetString(latin.GetBytes(t.Substring(2))); double low = Math.Min((double)box[1], (double)box[3]), high = Math.Abs((double)box[3] - (double)box[1]), h = Math.Min(12, Math.Max(4, high * 0.7)); seen += t.Length; o.Add(new Piece { X0 = (double)box[0], X1 = Math.Max((double)box[0], (double)box[2]), Y = low + (high - h) / 2 + h * 0.2, H = h, Text = t.Replace('\r', ' ').Replace('\n', ' ') });
            }
        }

        static bool Far(char c) { return c >= '\u2E80' && c <= '\u9FFF' || c >= '\uF900' && c <= '\uFAFF' || c >= '\uFF00' && c <= '\uFFEF' || c >= '\uAC00' && c <= '\uD7AF'; }
        /// <summary>Pieces that stand at one height are one line. A wide gap is the next column.</summary>
        static string Lines(List<Piece> all)
        {
            var lines = new List<List<Piece>>(); foreach (var p in all.Where(x => x.Text.Trim().Length > 0 || x.Text.Length > 0 && x.X1 > x.X0).OrderByDescending(x => x.Y)) { var l = lines.Count == 0 ? null : lines[lines.Count - 1]; if (l != null && Math.Abs(l[0].Y - p.Y) <= 0.42 * Math.Max(l.Max(x => x.H), p.H)) l.Add(p); else lines.Add(new List<Piece> { p }); }
            var o = new List<string>(); double before = double.NaN, high = 0; foreach (var l in lines)
            {
                var b = new StringBuilder(); Piece last = null; foreach (var p in l.OrderBy(x => x.X0))
                {
                    if (last != null)
                    {
                        if (p.Text == last.Text && Math.Abs(p.X0 - last.X0) < 0.12 * p.H) continue;       // drawn twice, to look bold
                        double gap = p.X0 - last.X1, h = Math.Min(p.H, last.H); bool open = b.Length > 0 && char.IsWhiteSpace(b[b.Length - 1]) || char.IsWhiteSpace(p.Text[0]), both = b.Length > 0 && Far(b[b.Length - 1]) && Far(p.Text[0]);
                        if (gap > 1.5 * h) { while (b.Length > 0 && b[b.Length - 1] == ' ') b.Length--; b.Append('\t'); } else if (!open && gap > (both ? 0.6 : 0.17) * h) b.Append(' ');
                    }
                    b.Append(b.Length > 0 && b[b.Length - 1] == '\t' ? p.Text.TrimStart(' ') : p.Text); last = p;
                }
                string t = Regex.Replace(b.ToString(), " {2,}", " ").Trim(' ', '\t'); if (t.Length == 0) continue; double y = l[0].Y, tall = l.Max(x => x.H); if (!double.IsNaN(before) && before - y > 2.1 * Math.Max(high, tall)) o.Add(""); o.Add(t); before = y; high = tall;
            }
            return string.Join("\n", o);
        }
    }
}
