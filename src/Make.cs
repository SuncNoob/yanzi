using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace Yanzi
{
    /// <summary>Makes what people send to each other: a Word file, a workbook, a PDF, pictures of the right size. The program writes them itself; no Word or Excel has to be there. What is changed in a file that exists keeps the way it looks.</summary>
    static class Make
    {
        sealed class Block { public char Kind; public string Text = ""; public List<string[]> Rows; }       // 1 2 3: headings, -: a point, t: a table, p: a paragraph

        static string X(string s) { return SecurityElement.Escape(Regex.Replace(s ?? "", @"[\x00-\x08\x0B\x0C\x0E-\x1F]", "")); }
        static byte[] Pack(params string[] parts) { return Pack(null, parts); }
        static byte[] Pack(List<KeyValuePair<string, byte[]>> media, string[] parts) { using (var m = new MemoryStream()) { using (var z = new ZipArchive(m, ZipArchiveMode.Create, true)) { if (media != null) foreach (var x in media) using (var s = z.CreateEntry(x.Key, CompressionLevel.Fastest).Open()) s.Write(x.Value, 0, x.Value.Length); for (int i = 0; i < parts.Length; i += 2) using (var w = new StreamWriter(z.CreateEntry(parts[i], CompressionLevel.Optimal).Open(), new UTF8Encoding(false))) w.Write(parts[i + 1]); } return m.ToArray(); } }
        const string head = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n", types = "http://schemas.openxmlformats.org/package/2006/content-types", links = "http://schemas.openxmlformats.org/package/2006/relationships", office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships", words = "http://schemas.openxmlformats.org/wordprocessingml/2006/main", sheets = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        static readonly Regex picture = new Regex(@"^\s*(?:[-*•·]\s+)?!\[[^\]]*\]\((?<f>.+)\)\s*$");
        static string Lies(string at)
        {
            at = at.Trim().Trim('"', '<', '>').Trim(); if (at.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) at = new Uri(at).LocalPath; if (Regex.IsMatch(at, "^https?://", RegexOptions.IgnoreCase)) { string here = Look.Picture(at, 9000); if (here == null) throw new Miss("图「" + Scene.Cut(at, 80) + "」取不下来，放不进去。换一张，或者把这一行去掉"); return here; } if (!File.Exists(at)) throw new Miss("没有这张图：" + at + "。先存好它，或者把这一行去掉"); return at;
        }
        /// <summary>How many pictures a written text brings with it.</summary>
        internal static int Pictures(string text) { return Regex.IsMatch(text, @"<(?:html|body|table|p|h1)\b", RegexOptions.IgnoreCase) ? 0 : text.Replace("\r\n", "\n").Split('\n').Count(x => picture.IsMatch(x)); }
        static List<Block> Blocks(string text)
        {
            var o = new List<Block>(); var l = text.Replace("\r\n", "\n").Split('\n'); for (int i = 0; i < l.Length; i++)
            {
                string s = l[i].TrimEnd(); if (s.Trim().Length == 0) continue; if (Regex.IsMatch(s, @"^\s*\|.*\|\s*$")) { var rows = new List<string[]>(); for (; i < l.Length && Regex.IsMatch(l[i], @"^\s*\|.*\|\s*$"); i++) if (!Regex.IsMatch(l[i], @"^[\s|:\-]+$")) rows.Add(l[i].Trim().Trim('|').Split('|').Select(x => x.Trim()).ToArray()); i--; if (rows.Count > 0) o.Add(new Block { Kind = 't', Rows = rows }); continue; }
                int tabs = s.Count(c => c == '\t'); if (tabs > 0 && i + 1 < l.Length && l[i + 1].Count(c => c == '\t') == tabs) { var rows = new List<string[]>(); for (; i < l.Length && l[i].Count(c => c == '\t') == tabs; i++) rows.Add(l[i].Split('\t').Select(x => x.Trim()).ToArray()); i--; o.Add(new Block { Kind = 't', Rows = rows }); continue; }
                var shown = picture.Match(s); if (shown.Success) { o.Add(new Block { Kind = 'i', Text = Lies(shown.Groups["f"].Value) }); continue; } var h = Regex.Match(s, @"^(#{1,6})\s*(.+)$"); if (h.Success) { o.Add(new Block { Kind = (char)('0' + Math.Min(3, h.Groups[1].Length)), Text = h.Groups[2].Value.Trim() }); continue; } var d = Regex.Match(s, @"^\s*[-*•·]\s+(.+)$"); o.Add(d.Success ? new Block { Kind = '-', Text = d.Groups[1].Value } : new Block { Kind = 'p', Text = s.Trim() });
            } return o;
        }

        public static byte[] Word(string text)
        {
            var b = new StringBuilder(); Func<string, bool, string> runs = (s, bold) => string.Concat(Regex.Split(s, @"(\*\*[^*]+\*\*)").Where(x => x.Length > 0).Select(x => { bool strong = x.Length > 4 && x.StartsWith("**", StringComparison.Ordinal) && x.EndsWith("**", StringComparison.Ordinal); return "<w:r>" + (bold || strong ? "<w:rPr><w:b/></w:rPr>" : "") + "<w:t xml:space=\"preserve\">" + X(strong ? x.Substring(2, x.Length - 4) : x) + "</w:t></w:r>"; }));
            var media = new List<KeyValuePair<string, byte[]>>(); var tied = new StringBuilder();
            foreach (var k in Blocks(text))
                if (k.Kind == 'i')
                {
                    Size at; string end; byte[] shot = Deck.Shot(k.Text, out at, out end); int n = media.Count + 1; string name = "image" + n + end; media.Add(new KeyValuePair<string, byte[]>("word/media/" + name, shot)); tied.Append("<Relationship Id=\"rIdP" + n + "\" Type=\"" + office + "/image\" Target=\"media/" + name + "\"/>");
                    double f = Math.Min(1, Math.Min(5731510.0 / (at.Width * 9525.0), 5400000.0 / (at.Height * 9525.0))); string box = "cx=\"" + (long)Math.Max(1, at.Width * 9525.0 * f) + "\" cy=\"" + (long)Math.Max(1, at.Height * 9525.0 * f) + "\"", called = "id=\"" + n + "\" name=\"图 " + n + "\" descr=\"" + X(Path.GetFileNameWithoutExtension(k.Text)) + "\"";
                    b.Append("<w:p><w:r><w:drawing><wp:inline distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\"><wp:extent " + box + "/><wp:docPr " + called + "/><a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic><pic:nvPicPr><pic:cNvPr " + called + "/><pic:cNvPicPr/></pic:nvPicPr><pic:blipFill><a:blip r:embed=\"rIdP" + n + "\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill><pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext " + box + "/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr></pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r></w:p>");
                }
                else if (k.Kind == 't') { int wide = k.Rows.Max(r => r.Length); b.Append("<w:tbl><w:tblPr><w:tblStyle w:val=\"Grid\"/><w:tblW w:w=\"5000\" w:type=\"pct\"/></w:tblPr><w:tblGrid>").Append(string.Concat(Enumerable.Repeat("<w:gridCol w:w=\"" + 9000 / wide + "\"/>", wide))).Append("</w:tblGrid>"); for (int r = 0; r < k.Rows.Count; r++) { b.Append("<w:tr>"); for (int c = 0; c < wide; c++) b.Append("<w:tc><w:tcPr><w:tcW w:w=\"" + 5000 / wide + "\" w:type=\"pct\"/></w:tcPr><w:p><w:pPr><w:spacing w:before=\"40\" w:after=\"40\"/></w:pPr>").Append(runs(c < k.Rows[r].Length ? k.Rows[r][c] : "", r == 0)).Append("</w:p></w:tc>"); b.Append("</w:tr>"); } b.Append("</w:tbl><w:p/>"); }
                else b.Append("<w:p><w:pPr>").Append(k.Kind == '-' ? "<w:spacing w:after=\"60\"/><w:ind w:left=\"420\" w:hanging=\"280\"/>" : k.Kind == 'p' ? "" : "<w:pStyle w:val=\"Heading" + k.Kind + "\"/>").Append("</w:pPr>").Append(runs(k.Kind == '-' ? "•  " + k.Text : k.Text, false)).Append("</w:p>");
            Func<int, int, string> heading = (n, size) => "<w:style w:type=\"paragraph\" w:styleId=\"Heading" + n + "\"><w:name w:val=\"heading " + n + "\"/><w:basedOn w:val=\"Normal\"/><w:next w:val=\"Normal\"/><w:pPr><w:keepNext/><w:spacing w:before=\"" + (n == 1 ? 120 : 240) + "\" w:after=\"120\"/><w:outlineLvl w:val=\"" + (n - 1) + "\"/></w:pPr><w:rPr><w:b/><w:sz w:val=\"" + size + "\"/><w:szCs w:val=\"" + size + "\"/></w:rPr></w:style>"; string side = string.Concat(new[] { "top", "left", "bottom", "right", "insideH", "insideV" }.Select(x => "<w:" + x + " w:val=\"single\" w:sz=\"4\" w:space=\"0\" w:color=\"A6A6A6\"/>"));
            return Pack(media, new[] { "[Content_Types].xml", head + "<Types xmlns=\"" + types + "\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Default Extension=\"png\" ContentType=\"image/png\"/><Default Extension=\"jpg\" ContentType=\"image/jpeg\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/><Override PartName=\"/word/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml\"/></Types>",
                "_rels/.rels", head + "<Relationships xmlns=\"" + links + "\"><Relationship Id=\"rId1\" Type=\"" + office + "/officeDocument\" Target=\"word/document.xml\"/></Relationships>", "word/_rels/document.xml.rels", head + "<Relationships xmlns=\"" + links + "\"><Relationship Id=\"rId1\" Type=\"" + office + "/styles\" Target=\"styles.xml\"/>" + tied + "</Relationships>",
                "word/styles.xml", head + "<w:styles xmlns:w=\"" + words + "\"><w:docDefaults><w:rPrDefault><w:rPr><w:rFonts w:ascii=\"Microsoft YaHei\" w:hAnsi=\"Microsoft YaHei\" w:eastAsia=\"微软雅黑\" w:cs=\"Microsoft YaHei\"/><w:sz w:val=\"21\"/><w:szCs w:val=\"21\"/><w:lang w:val=\"en-US\" w:eastAsia=\"zh-CN\"/></w:rPr></w:rPrDefault><w:pPrDefault><w:pPr><w:spacing w:after=\"120\" w:line=\"312\" w:lineRule=\"auto\"/></w:pPr></w:pPrDefault></w:docDefaults><w:style w:type=\"paragraph\" w:default=\"1\" w:styleId=\"Normal\"><w:name w:val=\"Normal\"/></w:style>" + heading(1, 36) + heading(2, 28) + heading(3, 24) + "<w:style w:type=\"table\" w:styleId=\"Grid\"><w:name w:val=\"Table Grid\"/><w:tblPr><w:tblBorders>" + side + "</w:tblBorders><w:tblCellMar><w:left w:w=\"108\" w:type=\"dxa\"/><w:right w:w=\"108\" w:type=\"dxa\"/></w:tblCellMar></w:tblPr></w:style></w:styles>",
                "word/document.xml", head + "<w:document xmlns:w=\"" + words + "\" xmlns:r=\"" + office + "\" xmlns:wp=\"http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:pic=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><w:body>" + b + "<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"1440\" w:right=\"1440\" w:bottom=\"1440\" w:left=\"1440\" w:header=\"720\" w:footer=\"720\" w:gutter=\"0\"/></w:sectPr></w:body></w:document>" });
        }

        /// <summary>A Word file with a few words changed in it. The words can be spread over several pieces inside the file; they take the look of the first one.</summary>
        public static byte[] Edited(string path, List<KeyValuePair<string, string>> swaps)
        {
            var left = new List<string>(); using (var m = new MemoryStream()) { byte[] all = Paper.Bytes(path, 200000000); m.Write(all, 0, all.Length); m.Position = 0; var found = new int[swaps.Count]; using (var z = new ZipArchive(m, ZipArchiveMode.Update, true)) foreach (var e in z.Entries.Where(x => Regex.IsMatch(x.FullName, @"^(?:word/(?:document|header\d*|footer\d*|footnotes|endnotes)|ppt/(?:slides|notesSlides)/[^/]+)\.xml$")).ToList())
                {
                    var d = new XmlDocument { XmlResolver = null, PreserveWhitespace = true }; using (var s = e.Open()) d.Load(s); bool touched = false; foreach (XmlNode p in d.SelectNodes("//*[local-name()='p']"))
                    {
                        var t = p.SelectNodes(".//*[local-name()='t']").Cast<XmlElement>().Where(x => x.SelectSingleNode("ancestor::*[local-name()='p'][1]") == p).ToList(); if (t.Count == 0) continue; for (int i = 0; i < swaps.Count; i++) for (int from = 0; ; )
                            {
                                string a = swaps[i].Key, b = swaps[i].Value, whole = string.Concat(t.Select(x => x.InnerText)); int at = a.Length == 0 ? -1 : whole.IndexOf(a, from, StringComparison.Ordinal), pos = 0; if (at < 0) break; bool first = true; foreach (var n in t) { string was = n.InnerText; int begin = pos, end = pos + was.Length; pos = end; if (end <= at || begin >= at + a.Length) continue; int j = Math.Max(0, at - begin), k = Math.Min(was.Length, at + a.Length - begin); n.InnerText = was.Substring(0, j) + (first ? b : "") + was.Substring(k); n.SetAttribute("space", "http://www.w3.org/XML/1998/namespace", "preserve"); first = false; } from = at + b.Length; found[i]++; touched = true;
                            }
                    }
                    if (!touched) continue; string name = e.FullName; e.Delete(); using (var w = z.CreateEntry(name, CompressionLevel.Optimal).Open()) d.Save(w);
                }
                for (int i = 0; i < swaps.Count; i++) if (found[i] == 0) left.Add(swaps[i].Key); if (left.Count > 0) throw new Miss("在原来的文件里没有找到「" + string.Join("」「", left.Select(x => Yanzi.Scene.Cut(x, 40))) + "」：可能跨了两段或两个格子。一次只写一段里的字"); return m.ToArray(); }
        }

        static string Letters(int n) { string s = ""; for (; n >= 0; n = n / 26 - 1) s = (char)('A' + n % 26) + s; return s; }
        static int Column(string letters) { int n = 0; foreach (char c in letters.ToUpperInvariant()) n = n * 26 + (c - 'A' + 1); return n - 1; }
        static readonly Regex plain = new Regex(@"^-?(?:0|[1-9]\d{0,14})(?:\.\d{1,10})?$"), thousands = new Regex(@"^-?\d{1,3}(?:,\d{3})+(?:\.\d+)?$"), share = new Regex(@"^-?\d{1,6}(?:\.\d+)?%$"), date = new Regex(@"^(\d{4})[-/.](\d{1,2})[-/.](\d{1,2})$"), codes = new Regex("手机|电话|身份证|证件|卡号|账号|单号|编号|学号|工号|号码|邮编|条码|代码");

        /// <summary>One row after another, the way csv writes them, also when tabs stand between the cells.</summary>
        internal static List<string[]> Table(string t)
        {
            var some = t.Split('\n').Where(x => x.Trim().Length > 0).Take(30).ToList(); char sep = some.Count(x => x.Contains('\t')) > some.Count / 2 ? '\t' : some.Count(x => x.Contains(',')) == 0 && some.Any(x => Regex.IsMatch(x, @"^\s*\|.*\|\s*$")) ? '|' : ','; var o = new List<string[]>(); var row = new List<string>(); var cell = new StringBuilder(); bool q = false; if (sep == '|') return Blocks(t).Where(k => k.Kind == 't').SelectMany(k => k.Rows).ToList();
            for (int i = 0; i <= t.Length; i++) { char c = i < t.Length ? t[i] : '\n'; if (q && i < t.Length) { if (c == '"' && i + 1 < t.Length && t[i + 1] == '"') { cell.Append('"'); i++; } else if (c == '"') q = false; else cell.Append(c); continue; } if (c == '"' && cell.ToString().Trim().Length == 0) { q = true; cell.Clear(); } else if (c == sep || c == '\n') { row.Add(cell.ToString().Trim()); cell.Clear(); if (c == '\n') { if (row.Any(x => x.Length > 0)) o.Add(row.ToArray()); row.Clear(); } } else cell.Append(c); } return o;
        }

        /// <summary>A formula that counts its own cell.</summary>
        static bool Around(string formula, int row, int column)
        {
            foreach (Match m in Regex.Matches(Regex.Replace(Regex.Replace(formula, "\"[^\"]*\"", ""), @"(?:'(?:[^']|'')+'|[\p{L}\p{N}_][\p{L}\p{N}_.]*)!\$?[A-Za-z]{1,3}\$?\d*(?::\$?[A-Za-z]{1,3}\$?\d*)?", "0"), @"(?<![A-Za-z!'])\$?([A-Za-z]{1,3})\$?(\d{1,7})(?:\s*:\s*\$?([A-Za-z]{1,3})\$?(\d{1,7}))?(?![A-Za-z\d(])"))
            { int c1 = Column(m.Groups[1].Value), r1 = int.Parse(m.Groups[2].Value), c2 = m.Groups[3].Success ? Column(m.Groups[3].Value) : c1, r2 = m.Groups[4].Success ? int.Parse(m.Groups[4].Value) : r1; if (column >= Math.Min(c1, c2) && column <= Math.Max(c1, c2) && row >= Math.Min(r1, r2) && row <= Math.Max(r1, r2)) return true; } return false;
        }
        /// <summary>What the formulas give is written beside them, so that the numbers are there wherever the file is looked at, not only in Excel.</summary>
        static void Counted(List<string> parts, List<KeyValuePair<string, int>> leaves)
        {
            if (!leaves.Any(x => parts[x.Value].Contains("<f>"))) return; var all = new Dictionary<string, Tab>(StringComparer.OrdinalIgnoreCase); foreach (var x in leaves) { var d = new XmlDocument { XmlResolver = null, PreserveWhitespace = true }; d.LoadXml(parts[x.Value]); all[x.Key] = Tabbed(d, x.Key); }
            foreach (var x in leaves.Where(x => all[x.Key].Formulas.Count > 0)) { Reckon(all[x.Key], new List<string>(), n => { Tab t; return all.TryGetValue(n, out t) ? t : null; }, all.Keys); } foreach (var x in leaves.Where(x => all[x.Key].Formulas.Count > 0)) parts[x.Value] = head + all[x.Key].D.DocumentElement.OuterXml;
        }

        public static byte[] Excel(string text)
        {
            text = text.Replace("\r\n", "\n").TrimStart('\ufeff'); var parts = Regex.Split(text, @"(?m)^【工作表 (.+?)】[ \t]*$"); var tabs = new List<KeyValuePair<string, List<string[]>>>(); if (parts[0].Trim().Length > 0) tabs.Add(new KeyValuePair<string, List<string[]>>("表", Table(parts[0]))); for (int i = 1; i + 1 < parts.Length; i += 2) tabs.Add(new KeyValuePair<string, List<string[]>>(parts[i], Table(parts[i + 1]))); tabs.RemoveAll(x => x.Value.Count == 0); if (tabs.Count == 0) throw new Miss("没有能放进表格的内容。xlsx 要用 csv 那样一行一行的内容"); var o = new List<string>(); var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); string list = "", rel = "", over = ""; var leaves = new List<KeyValuePair<string, int>>();
            for (int s = 0; s < tabs.Count; s++)
            {
                var rows = tabs[s].Value; int wide = rows.Max(r => r.Length); var size = new int[wide]; var heads = rows[0]; var b = new StringBuilder(); for (int r = 0; r < rows.Count; r++)
                {
                    b.Append("<row r=\"").Append(r + 1).Append("\">"); for (int c = 0; c < rows[r].Length; c++)
                    {
                        string v = rows[r][c], at = Letters(c) + (r + 1); if (v.Length == 0) continue; size[c] = Math.Max(size[c], v.Split('\n').Max(x => x.Sum(k => k > 0x2E80 ? 2 : 1))); double n; DateTime day; var d = date.Match(v); bool code = r > 0 && c < heads.Length && codes.IsMatch(heads[c]) || Regex.IsMatch(v, @"^1\d{10}$|^\d{12,}$");
                        if (r > 0 && v.Length > 1 && v[0] == '=' && Around(v, r + 1, c)) throw new Miss(at + " 的公式 " + v + " 把它自己也算进去了，会算不出来。范围只写到上面最后一行数据，再存一次");
                        if (r > 0 && v.Length > 1 && v[0] == '=') b.Append("<c r=\"" + at + "\"><f>" + X(v.Substring(1)) + "</f></c>"); else if (r > 0 && !code && plain.IsMatch(v)) b.Append("<c r=\"" + at + "\"><v>" + v + "</v></c>"); else if (r > 0 && !code && thousands.IsMatch(v)) b.Append("<c r=\"" + at + "\" s=\"3\"><v>" + v.Replace(",", "") + "</v></c>");
                        else if (r > 0 && share.IsMatch(v) && double.TryParse(v.TrimEnd('%'), NumberStyles.Any, CultureInfo.InvariantCulture, out n)) b.Append("<c r=\"" + at + "\" s=\"4\"><v>" + (n / 100).ToString("R", CultureInfo.InvariantCulture) + "</v></c>"); else if (r > 0 && d.Success && DateTime.TryParse(d.Groups[1].Value + "-" + d.Groups[2].Value + "-" + d.Groups[3].Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out day)) b.Append("<c r=\"" + at + "\" s=\"2\"><v>" + day.ToOADate().ToString(CultureInfo.InvariantCulture) + "</v></c>");
                        else b.Append("<c r=\"" + at + "\" t=\"inlineStr\"" + (r == 0 ? " s=\"1\"" : "") + "><is><t xml:space=\"preserve\">" + X(v) + "</t></is></c>");
                    } b.Append("</row>");
                }
                string name = Regex.Replace(tabs[s].Key.Trim(), @"[\\/?*\[\]:]", " "); if (name.Length > 28) name = name.Substring(0, 28); if (name.Length == 0) name = "表"; for (int k = 2; !names.Add(name); k++) name = Regex.Replace(name, @" \d+$", "") + " " + k; int id = s + 1; list += "<sheet name=\"" + X(name) + "\" sheetId=\"" + id + "\" r:id=\"rId" + id + "\"/>"; rel += "<Relationship Id=\"rId" + id + "\" Type=\"" + office + "/worksheet\" Target=\"worksheets/sheet" + id + ".xml\"/>"; over += "<Override PartName=\"/xl/worksheets/sheet" + id + ".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>";
                o.Add("xl/worksheets/sheet" + id + ".xml"); leaves.Add(new KeyValuePair<string, int>(name, o.Count)); o.Add(head + "<worksheet xmlns=\"" + sheets + "\"><sheetViews><sheetView workbookViewId=\"0\"" + (s == 0 ? " tabSelected=\"1\"" : "") + "><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews><sheetFormatPr defaultRowHeight=\"16\"/><cols>" + string.Concat(size.Select((x, c) => "<col min=\"" + (c + 1) + "\" max=\"" + (c + 1) + "\" width=\"" + Math.Min(60, Math.Max(8, x + 3)) + "\" customWidth=\"1\"/>")) + "</cols><sheetData>" + b + "</sheetData></worksheet>");
            }
            Counted(o, leaves);
            o.AddRange(new[] { "[Content_Types].xml", head + "<Types xmlns=\"" + types + "\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" + over + "</Types>",
                "_rels/.rels", head + "<Relationships xmlns=\"" + links + "\"><Relationship Id=\"rId1\" Type=\"" + office + "/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>", "xl/_rels/workbook.xml.rels", head + "<Relationships xmlns=\"" + links + "\">" + rel + "<Relationship Id=\"rId" + (tabs.Count + 1) + "\" Type=\"" + office + "/styles\" Target=\"styles.xml\"/></Relationships>",
                "xl/workbook.xml", head + "<workbook xmlns=\"" + sheets + "\" xmlns:r=\"" + office + "\"><sheets>" + list + "</sheets><calcPr calcId=\"191029\" fullCalcOnLoad=\"1\"/></workbook>",
                "xl/styles.xml", head + "<styleSheet xmlns=\"" + sheets + "\"><numFmts count=\"2\"><numFmt numFmtId=\"164\" formatCode=\"yyyy\\-mm\\-dd\"/><numFmt numFmtId=\"165\" formatCode=\"#,##0.##\"/></numFmts><fonts count=\"2\"><font><sz val=\"11\"/><name val=\"微软雅黑\"/></font><font><b/><sz val=\"11\"/><name val=\"微软雅黑\"/></font></fonts><fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFF2F2F2\"/><bgColor indexed=\"64\"/></patternFill></fill></fills><borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs><cellXfs count=\"5\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/><xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\"/><xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/><xf numFmtId=\"165\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/><xf numFmtId=\"10\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/></cellXfs></styleSheet>" }); return Pack(o.ToArray());
        }

        static readonly Regex assigned = new Regex(@"^\s*(?:[「']?(?<s>[^!「」']+?)[」']?!)?\$?(?<c>[A-Za-z]{1,3})\$?(?<r>\d{1,7})(?:\s*[:：]\s*\$?(?<c2>[A-Za-z]{1,3})\$?(?<r2>\d{1,7}))?\s*[=＝]\s*(?<v>.*?)\s*$", RegexOptions.Singleline),
            inked = new Regex(@"^\s*(?:把|将)?\s*(?:[「']?(?<s>[^!「」']+?)[」']?!)?(?<w>.+?)\s*(?:(?<o><=|>=|<>|!=|≤|≥|≠|<|>|＜|＞|=|＝|不少于|不低于|不超过|不高于|不等于|小于|大于|不到|低于|少于|高于|超过|多于|不是|等于|是|不含|不包含|包含|含有?)\s*[「""“]?(?<x>[^「」""“”]*?)[」""”]?\s*的?|(?<e>空着|空白|为空|是空的|重复)的?)?\s*(?:格子|那几格)?\s*(?<row>整行)?\s*(?:都)?(?:标|涂|填|染|加|变)(?:成|为|上)?\s*(?<k>红|黄|绿|蓝|橙|灰|粗)(?:色|体|底|字)*\s*$", RegexOptions.Singleline);
        static readonly Dictionary<string, string[]> inks = new Dictionary<string, string[]> { { "红", new[] { "FFFFC7CE", "FF9C0006" } }, { "黄", new[] { "FFFFEB9C", "FF7F6000" } }, { "绿", new[] { "FFC6EFCE", "FF006100" } }, { "蓝", new[] { "FFDDEBF7", "FF1F4E79" } }, { "橙", new[] { "FFFCE4D6", "FF974706" } }, { "灰", new[] { "FFE7E6E6", "FF595959" } }, { "粗", new string[] { null, null } } };       // the colours that Excel itself offers for this

        /// <summary>「D4 = 480; E2:E9 = =C2*D2; 数量 <10 标红」 in its parts. A comma inside a formula parts nothing.</summary>
        static List<string> Orders(string what)
        {
            var o = new List<string>(); int deep = 0, from = 0; bool said = false; for (int i = 0; i < what.Length; i++)
            {
                char c = what[i]; if (c == '"') said = !said; else if (said) continue; else if (c == '(' || c == '（') deep++; else if (c == ')' || c == '）') deep = Math.Max(0, deep - 1); else if (deep == 0 && (c == ';' || c == '；' || (c == ',' || c == '，') && Regex.IsMatch(what.Substring(i + 1), @"^\s*(?:(?:[^,，;；!=]{1,30}!)?\$?[A-Za-z]{1,3}\$?\d{1,7}(?:\s*[:：]\s*\$?[A-Za-z]{1,3}\$?\d{1,7})?\s*[=＝]|[^;；,，=＝]{1,60}?(?:(?:标|涂|染)\s*(?:成|为)?\s*[红黄绿蓝橙灰]|加粗))"))) { o.Add(what.Substring(from, i - from)); from = i + 1; }
            } o.Add(what.Substring(from)); return o.Where(x => x.Trim().Length > 0).ToList();
        }

        /// <summary>A workbook in which some cells are filled anew or coloured. Everything else stays, and what depends on them is reckoned again.</summary>
        public static byte[] Cells(string path, string what, out int count, List<string> told)
        {
            var orders = Orders(what); if (orders.Count == 0) throw new Miss("没有写要改哪一格"); foreach (var x in orders) if (!assigned.IsMatch(x) && !inked.IsMatch(x)) throw new Miss("「" + x.Trim() + "」看不懂。写成：cell C:\\表.xlsx D4 = 480; E2:E9 = =C2*D2; 数量 <10 标红 -> C:\\表_改好.xlsx"); count = 0; int changed = 0;
            using (var m = new MemoryStream())
            {
                byte[] all = Paper.Bytes(path, 200000000); m.Write(all, 0, all.Length); m.Position = 0; using (var z = new ZipArchive(m, ZipArchiveMode.Update, true))
                {
                    Func<string, XmlDocument> load = n => { var e = z.GetEntry(n); if (e == null) return null; var d = new XmlDocument { XmlResolver = null, PreserveWhitespace = true }; using (var s = e.Open()) d.Load(s); return d; }; Action<string, XmlDocument> store = (n, d) => { var e = z.GetEntry(n); if (e != null) e.Delete(); using (var w = z.CreateEntry(n, CompressionLevel.Optimal).Open()) d.Save(w); }; var book = load("xl/workbook.xml"); var rels = load("xl/_rels/workbook.xml.rels"); if (book == null || rels == null) throw new Miss("「" + Path.GetFileName(path) + "」不是 xlsx 表格"); var strings = load("xl/sharedStrings.xml"); var said = strings == null ? new List<string>() : strings.SelectNodes("/*/*[local-name()='si']").Cast<XmlNode>().Select(x => string.Concat(x.SelectNodes(".//*[local-name()='t'][not(ancestor::*[local-name()='rPh'])]").Cast<XmlNode>().Select(y => y.InnerText))).ToList(); XmlDocument styles = null; var dressed = new Dictionary<string, string>();
                    var where = book.SelectNodes("//*[local-name()='sheets']/*").Cast<XmlElement>().Select(x => new { name = x.GetAttribute("name"), to = rels.SelectNodes("/*/*").Cast<XmlElement>().Where(r => r.GetAttribute("Id") == x.GetAttribute("id", office)).Select(r => r.GetAttribute("Target")).FirstOrDefault() }).Where(x => x.to != null).ToList(); Func<string, string> onto = x => { var k = assigned.Match(x); if (!k.Success) k = inked.Match(x); return k.Groups["s"].Success ? k.Groups["s"].Value.Trim() : where[0].name; }; Func<string, string> way = x => x.StartsWith("/", StringComparison.Ordinal) ? x.TrimStart('/') : "xl/" + x; var papers = new Dictionary<string, XmlDocument>(StringComparer.OrdinalIgnoreCase); Func<string, XmlDocument> paper = n => { XmlDocument p; if (papers.TryGetValue(n, out p)) return p; var x = where.FirstOrDefault(y => y.name.Equals(n, StringComparison.OrdinalIgnoreCase)); p = x == null ? null : load(way(x.to)); if (p != null) Unshared(p); return papers[n] = p; };
                    var some = orders.GroupBy(onto).ToList(); var touched = some.Select(g => g.Key).ToList(); foreach (bool filling in new[] { true, false }) { foreach (var g in some)
                    {
                        var on = where.FirstOrDefault(x => x.name == g.Key); if (on == null) throw new Miss("没有叫「" + g.Key + "」的工作表，有：" + string.Join("、", where.Select(x => x.name))); string file = way(on.to); var d = paper(g.Key); var data = (XmlElement)d.SelectSingleNode("//*[local-name()='sheetData']");
                        Func<int, int, bool, XmlElement> find = (r, c, make) =>
                        {
                            string at = Letters(c) + r; var row = data.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => x.GetAttribute("r") == r.ToString()); if (row == null) { if (!make) return null; row = d.CreateElement(data.Prefix, "row", sheets); row.SetAttribute("r", r.ToString()); var next = data.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => int.Parse(x.GetAttribute("r")) > r); data.InsertBefore(row, next); }
                            var cell = row.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => x.GetAttribute("r") == at); if (cell == null && make) { cell = d.CreateElement(data.Prefix, "c", sheets); cell.SetAttribute("r", at); var next = row.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => Column(Regex.Match(x.GetAttribute("r"), "^[A-Z]+").Value) > c); row.InsertBefore(cell, next); var near = c > 0 && r > 1 ? row.ChildNodes.OfType<XmlElement>().LastOrDefault(x => x != cell && Column(Regex.Match(x.GetAttribute("r"), "^[A-Z]+").Value) < c) : null; if (r == 1 && c > 0) near = row.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => x != cell); if (near != null && r == 1 && near.HasAttribute("s")) cell.SetAttribute("s", near.GetAttribute("s")); row.RemoveAttribute("spans"); } return cell;       // a new heading looks like the others
                        };
                        if (filling) foreach (var k in g.Select(x => assigned.Match(x)).Where(x => x.Success))
                        {
                            int r0 = int.Parse(k.Groups["r"].Value), c0 = Column(k.Groups["c"].Value), r1 = k.Groups["r2"].Success ? int.Parse(k.Groups["r2"].Value) : r0, c1 = k.Groups["c2"].Success ? Column(k.Groups["c2"].Value) : c0; if (r1 < r0 || c1 < c0 || (long)(r1 - r0 + 1) * (c1 - c0 + 1) > 20000) throw new Miss("「" + k.Value.Trim() + "」的范围不对"); string v0 = k.Groups["v"].Value.Trim('「', '」'); if (!v0.StartsWith("=", StringComparison.Ordinal)) v0 = v0.Trim('"'); for (int r = r0; r <= r1; r++) for (int c = c0; c <= c1; c++)
                                {
                                    var cell = find(r, c, true); changed++; string v = v0.StartsWith("=", StringComparison.Ordinal) ? Formula.Moved(v0, c - c0, r - r0) : v0; cell.RemoveAttribute("t"); foreach (var x in cell.ChildNodes.Cast<XmlNode>().ToList()) cell.RemoveChild(x); if (v.Length == 0) continue; if (v.Length > 1 && v[0] == '=' && Around(v, r, c)) throw new Miss(Letters(c) + r + " 的公式 " + v + " 把它自己也算进去了，会算不出来");
                                    if (v[0] == '=') { var f = d.CreateElement(data.Prefix, "f", sheets); f.InnerText = v.Substring(1); cell.AppendChild(f); } else if (plain.IsMatch(v) || thousands.IsMatch(v)) { var n = d.CreateElement(data.Prefix, "v", sheets); n.InnerText = v.Replace(",", ""); cell.AppendChild(n); } else { cell.SetAttribute("t", "inlineStr"); var i = d.CreateElement(data.Prefix, "is", sheets); var t = d.CreateElement(data.Prefix, "t", sheets); t.InnerText = v; i.AppendChild(t); cell.AppendChild(i); }
                                }
                        } if (filling) continue;
                        foreach (var k in g.Where(x => !assigned.IsMatch(x)).Select(x => inked.Match(x)))
                        {
                            var hits = Meant(d, said, k); var row = k.Groups["row"].Success; string ink = k.Groups["k"].Value; var names = new List<string>(); if (hits.Count > 0 && styles == null) styles = load("xl/styles.xml") ?? Bare(z, store, rels); int wide = data.SelectNodes("*/*[local-name()='c']").Cast<XmlElement>().Select(x => Column(Regex.Match(x.GetAttribute("r"), "^[A-Z]+").Value)).DefaultIfEmpty(0).Max(); var done = new HashSet<string>(); foreach (var h in hits) { names.Add(Letters(h[0]) + h[1]); for (int c = row ? 0 : h[0]; c <= (row ? wide : h[0]); c++) { if (!done.Add(c + " " + h[1])) continue; var cell = find(h[1], c, true); string was = cell.GetAttribute("s"), key = was + ink, now; if (!dressed.TryGetValue(key, out now)) dressed[key] = now = Dressed(styles, was, ink); cell.SetAttribute("s", now); } } changed += done.Count; told.Add(hits.Count == 0 ? "「" + k.Value.Trim() + "」一格都不符合，没有标" : (row ? "整行" : "") + (ink == "粗" ? "加粗" : "标" + ink) + "了 " + (row ? hits.Select(h => h[1]).Distinct().Count() + " 行：第 " + string.Join("、", hits.Select(h => h[1]).Distinct().Take(20)) + " 行" : hits.Count + " 格：" + string.Join("、", names.Take(20)) + (names.Count > 20 ? " 等" : "")));
                        } var size = d.SelectSingleNode("//*[local-name()='dimension']"); if (size != null) size.ParentNode.RemoveChild(size); store(file, d);
                    } if (!filling) break; /* everything is filled in: now what the formulas give, also in the sheets that look into these */
                        var tabs = new Dictionary<string, Tab>(StringComparer.OrdinalIgnoreCase); Func<string, Tab> tab = n => { Tab t; if (tabs.TryGetValue(n, out t)) return t; var p = paper(n); return tabs[n] = p == null ? null : Tabbed(p, n); }; var leaning = where.Where(x => touched.Contains(x.name)).ToList(); while (changed > 0) { var names = leaning.Select(x => x.name).ToList(); var next = where.Where(x => !names.Contains(x.name) && tab(x.name) != null && tab(x.name).Formulas.Any(f => Leans(Part(f, "f").InnerText, names))).ToList(); if (next.Count == 0) break; leaning.AddRange(next); }
                        var stale = leaning.Select(x => x.name).ToList(); foreach (var x in leaning) { Reckon(tab(x.name), said, tab, stale); if (!touched.Contains(x.name)) store(way(x.to), paper(x.name)); }
                    } if (styles != null) store("xl/styles.xml", styles);
                    // Excel keeps a list of the cells with formulas. It makes a new one when there is none, and calls the file broken when it is wrong.
                    if (z.GetEntry("xl/calcChain.xml") != null) { z.GetEntry("xl/calcChain.xml").Delete(); foreach (var x in rels.SelectNodes("/*/*").Cast<XmlElement>().Where(x => x.GetAttribute("Target").EndsWith("calcChain.xml", StringComparison.Ordinal)).ToList()) x.ParentNode.RemoveChild(x); store("xl/_rels/workbook.xml.rels", rels); var kinds = load("[Content_Types].xml"); foreach (var x in kinds.SelectNodes("/*/*").Cast<XmlElement>().Where(x => x.GetAttribute("PartName").EndsWith("calcChain.xml", StringComparison.Ordinal)).ToList()) x.ParentNode.RemoveChild(x); store("[Content_Types].xml", kinds); }
                    var calc = (XmlElement)book.SelectSingleNode("//*[local-name()='calcPr']"); if (calc == null) { calc = book.CreateElement(book.DocumentElement.Prefix, "calcPr", sheets); var after = book.SelectSingleNode("/*/*[local-name()='definedNames']") ?? book.SelectSingleNode("/*/*[local-name()='sheets']"); after.ParentNode.InsertAfter(calc, after); } calc.SetAttribute("fullCalcOnLoad", "1"); store("xl/workbook.xml", book);
                } count = changed; return m.ToArray();
            }
        }

        /// <summary>The cells an order to colour something means: a range, a row, or whatever stands below a heading, as far as the condition holds.</summary>
        static List<int[]> Meant(XmlDocument d, List<string> said, Match k)
        {
            var grid = new Dictionary<string, object>(); int last = 1, wide = 0; foreach (XmlElement c in d.SelectNodes("//*[local-name()='sheetData']/*/*[local-name()='c']")) { object v; try { v = Held(c, said); } catch (Formula.Bad) { v = "#"; } if (v == null) continue; string at = c.GetAttribute("r"); grid[at] = v; var p = Regex.Match(at, @"^([A-Z]+)(\d+)$"); last = Math.Max(last, int.Parse(p.Groups[2].Value)); wide = Math.Max(wide, Column(p.Groups[1].Value)); }
            string w = Regex.Replace(k.Groups["w"].Value.Trim(), "(?:这几|这两|两|几)?列?(?:里|中|下面)?的?$", ""); Func<int, int, string> words = (c, r) => { object v; return grid.TryGetValue(Letters(c) + r, out v) ? v is double ? ((double)v).ToString("0.##########", CultureInfo.InvariantCulture) : v.ToString().Trim() : ""; }; var o = new List<int[]>(); Action<int, int, int, int> take = (c0, r0, c1, r1) => { for (int r = r0; r <= Math.Min(r1, last); r++) for (int c = c0; c <= c1; c++) o.Add(new[] { c, r }); }; int head = 1; bool whole = Regex.IsMatch(w, "^(?:整张表|全表|所有(?:格子)?|每一格)$");
            foreach (var one in Regex.Split(w, @"\s*[、,，+和]\s*|\s+(?=[A-Za-z]{1,3}\d)").Where(x => x.Trim().Length > 0).Select(x => x.Trim('「', '」', '"', ' ')))
            {
                var m = Regex.Match(one, @"^\$?([A-Za-z]{1,3})\$?(\d{1,7})(?:\s*[:：-]\s*\$?([A-Za-z]{1,3})\$?(\d{1,7}))?$"); if (m.Success) { int c = Column(m.Groups[1].Value), r = int.Parse(m.Groups[2].Value); take(c, r, m.Groups[3].Success ? Column(m.Groups[3].Value) : c, m.Groups[4].Success ? int.Parse(m.Groups[4].Value) : r); continue; } m = Regex.Match(one, @"^第?\s*(\d{1,7})\s*(?:行|到第?\s*(\d{1,7})\s*行)$"); if (m.Success) { int r = int.Parse(m.Groups[1].Value); take(0, r, wide, m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : r); continue; }
                m = Regex.Match(one, @"^\$?([A-Za-z]{1,3})\s*(?:列|[:：]\s*\$?[A-Za-z]{1,3})?$"); int col = -1; for (int r = 1; r <= Math.Min(10, last) && col < 0; r++) for (int c = 0; c <= wide; c++) if (words(c, r) == one) { col = c; head = r; break; } if (whole) { take(0, 2, wide, last); break; } if (col < 0 && m.Success && Column(m.Groups[1].Value) <= wide) { col = Column(m.Groups[1].Value); head = 1; } if (col < 0) throw new Miss("表里没有叫「" + one + "」的一列，有：" + string.Join("、", Enumerable.Range(0, wide + 1).Select(c => words(c, 1)).Where(x => x.Length > 0).Take(20))); take(col, head + 1, col, last);
            }
            if (k.Groups["e"].Success) { if (k.Groups["e"].Value == "重复") { var many = o.Where(x => words(x[0], x[1]).Length > 0).GroupBy(x => x[0] + "|" + words(x[0], x[1])).Where(x => x.Count() > 1).SelectMany(x => x); return many.OrderBy(x => x[1]).ToList(); } return o.Where(x => words(x[0], x[1]).Length == 0 && Enumerable.Range(0, wide + 1).Any(c => words(c, x[1]).Length > 0)).ToList(); }
            if (!k.Groups["o"].Success) return o; string op = k.Groups["o"].Value, than = k.Groups["x"].Value.Trim(); double n; bool figure = double.TryParse(than.TrimEnd('%', '元', '分'), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out n); if (than.EndsWith("%", StringComparison.Ordinal)) n /= 100; bool part = op.Contains("含"), not = op.StartsWith("不", StringComparison.Ordinal) && (part || op == "不是" || op == "不等于") || op == "!=" || op == "<>" || op == "≠"; if (part || !Regex.IsMatch(op, "^(?:<|>|≤|≥|＜|＞|小|大|不到|低|少|高|超|多|不少|不低|不超|不高)") || op == "<>") return o.Where(x => { string t = words(x[0], x[1]); return t.Length > 0 && (part ? t.Contains(than) : figure && grid.ContainsKey(Letters(x[0]) + x[1]) && grid[Letters(x[0]) + x[1]] is double ? Math.Abs((double)grid[Letters(x[0]) + x[1]] - n) < 1e-9 : t == than) != not; }).ToList();
            if (!figure) throw new Miss("「" + k.Value.Trim() + "」要和一个数比"); bool less = Regex.IsMatch(op, "^(?:<|≤|＜|小|不到|低|少|不超|不高)"), equal = Regex.IsMatch(op, "=|≤|≥|^不[少低超高]"); return o.Where(x => { object v; if (!grid.TryGetValue(Letters(x[0]) + x[1], out v) || !(v is double)) return false; double q = (double)v; return less ? equal ? q <= n : q < n : equal ? q >= n : q > n; }).ToList();
        }

        /// <summary>What a cell shows.</summary>
        static object Held(XmlElement c, List<string> said)
        {
            string t = c.GetAttribute("t"); var v = c.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => x.LocalName == "v"); if (t == "inlineStr") { var i = c.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => x.LocalName == "is"); return i == null || i.InnerText.Length == 0 ? null : i.InnerText; } if (v == null) return null; int k; if (t == "s") return int.TryParse(v.InnerText, out k) && k >= 0 && k < said.Count ? said[k].Length > 0 ? said[k] : null : null; if (t == "str") return v.InnerText; if (t == "b") return v.InnerText == "1"; if (t == "e") throw new Formula.Bad(v.InnerText); double n; return double.TryParse(v.InnerText, NumberStyles.Any, CultureInfo.InvariantCulture, out n) ? (object)n : null;
        }

        /// <summary>The look of a cell as it was, and coloured besides: a new entry in the list of looks.</summary>
        static string Dressed(XmlDocument s, string was, string ink)
        {
            Func<string, XmlElement> list = n => (XmlElement)s.SelectSingleNode("/*/*[local-name()='" + n + "']"); Func<XmlElement, XmlElement, int> add = (l, x) => { l.AppendChild(x); int n = l.ChildNodes.OfType<XmlElement>().Count(); l.SetAttribute("count", n.ToString()); return n - 1; }; Func<XmlElement, string, XmlElement> make = (l, n) => s.CreateElement(l.Prefix, n, sheets); var looks = list("cellXfs"); var fonts = list("fonts"); var fills = list("fills"); if (looks == null || fonts == null || fills == null) throw new Miss("这个表格的样式和平常的不一样，标不了颜色");
            int k; var all = looks.ChildNodes.OfType<XmlElement>().ToList(); var old = int.TryParse(was, out k) && k < all.Count ? all[k] : all.FirstOrDefault(); var look = old != null ? (XmlElement)old.CloneNode(true) : make(looks, "xf"); var letters = fonts.ChildNodes.OfType<XmlElement>().ToList(); int f; var font = int.TryParse(look.GetAttribute("fontId"), out f) && f < letters.Count ? (XmlElement)letters[f].CloneNode(true) : make(fonts, "font"); if (ink == "粗") { if (!font.ChildNodes.OfType<XmlElement>().Any(x => x.LocalName == "b")) font.PrependChild(make(fonts, "b")); }
            else
            {
                foreach (var x in font.ChildNodes.OfType<XmlElement>().Where(x => x.LocalName == "color").ToList()) font.RemoveChild(x); var c = make(fonts, "color"); c.SetAttribute("rgb", inks[ink][1]); var after = font.ChildNodes.OfType<XmlElement>().LastOrDefault(x => Regex.IsMatch(x.LocalName, "^(?:b|i|strike|condense|extend|outline|shadow|u|vertAlign|sz)$")); if (after != null) font.InsertAfter(c, after); else font.PrependChild(c);
                var fill = make(fills, "fill"); var p = make(fills, "patternFill"); p.SetAttribute("patternType", "solid"); var a = make(fills, "fgColor"); a.SetAttribute("rgb", inks[ink][0]); var b = make(fills, "bgColor"); b.SetAttribute("indexed", "64"); p.AppendChild(a); p.AppendChild(b); fill.AppendChild(p); look.SetAttribute("fillId", add(fills, fill).ToString()); look.SetAttribute("applyFill", "1");
            } look.SetAttribute("fontId", add(fonts, font).ToString()); look.SetAttribute("applyFont", "1"); return add(looks, look).ToString();
        }
        /// <summary>A workbook without any looks gets the plainest list there is.</summary>
        static XmlDocument Bare(ZipArchive z, Action<string, XmlDocument> store, XmlDocument rels)
        {
            var d = new XmlDocument(); d.LoadXml("<styleSheet xmlns=\"" + sheets + "\"><fonts count=\"1\"><font><sz val=\"11\"/><name val=\"微软雅黑\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills><borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs><cellXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/></cellXfs></styleSheet>");
            var r = rels.CreateElement(rels.DocumentElement.Prefix, "Relationship", links); r.SetAttribute("Id", "rIdLooks"); r.SetAttribute("Type", office + "/styles"); r.SetAttribute("Target", "styles.xml"); rels.DocumentElement.AppendChild(r); store("xl/_rels/workbook.xml.rels", rels); var kinds = new XmlDocument { PreserveWhitespace = true }; using (var x = z.GetEntry("[Content_Types].xml").Open()) kinds.Load(x); var o = kinds.CreateElement(kinds.DocumentElement.Prefix, "Override", types); o.SetAttribute("PartName", "/xl/styles.xml"); o.SetAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"); kinds.DocumentElement.AppendChild(o); store("[Content_Types].xml", kinds); return d;
        }

        /// <summary>Excel writes a formula that repeats down a column only once. Here every cell gets its own, so that one can be changed without the others.</summary>
        static void Unshared(XmlDocument d)
        {
            var from = new Dictionary<string, KeyValuePair<string, string>>(); foreach (XmlElement f in d.SelectNodes("//*[local-name()='sheetData']/*/*[local-name()='c']/*[local-name()='f'][@t='shared']").Cast<XmlElement>().ToList())
            {
                string si = f.GetAttribute("si"), at = ((XmlElement)f.ParentNode).GetAttribute("r"); KeyValuePair<string, string> first; if (f.InnerText.Length > 0) from[si] = new KeyValuePair<string, string>(at, f.InnerText); else if (from.TryGetValue(si, out first)) { Func<string, int[]> place = x => { var p = Regex.Match(x, @"^([A-Z]+)(\d+)$"); return new[] { Column(p.Groups[1].Value), int.Parse(p.Groups[2].Value) }; }; var a = place(first.Key); var b = place(at); f.InnerText = Formula.Moved(first.Value, b[0] - a[0], b[1] - a[1]); } else continue; f.RemoveAttribute("t"); f.RemoveAttribute("si"); f.RemoveAttribute("ref");
            }
        }

        /// <summary>One sheet of a book while its formulas are reckoned.</summary>
        sealed class Tab { public string Name; public XmlDocument D; public Dictionary<string, XmlElement> Cells; public List<XmlElement> Formulas; public HashSet<XmlElement> Done; public int Last; public readonly Dictionary<string, object> Kept = new Dictionary<string, object>(); }
        static XmlElement Part(XmlElement c, string n) { return c.ChildNodes.OfType<XmlElement>().FirstOrDefault(x => x.LocalName == n); }
        static Tab Tabbed(XmlDocument d, string name)
        {
            var t = new Tab { Name = name, D = d, Cells = d.SelectNodes("//*[local-name()='sheetData']/*/*[local-name()='c']").Cast<XmlElement>().GroupBy(x => x.GetAttribute("r")).ToDictionary(x => x.Key, x => x.First()) }; t.Formulas = t.Cells.Values.Where(c => Part(c, "f") != null).ToList(); t.Done = new HashSet<XmlElement>(t.Cells.Values.Where(c => Part(c, "f") == null)); t.Last = t.Cells.Keys.Select(x => int.Parse(Regex.Match(x, @"\d+$").Value)).DefaultIfEmpty(1).Max(); return t;
        }
        /// <summary>Whether a formula looks into one of these sheets.</summary>
        static bool Leans(string formula, IEnumerable<string> on) { return formula.IndexOf('!') >= 0 && on.Any(n => formula.IndexOf(n + "!", StringComparison.OrdinalIgnoreCase) >= 0 || formula.IndexOf(n.Replace("'", "''") + "'!", StringComparison.OrdinalIgnoreCase) >= 0); }

        /// <summary>What formulas give after a change, reckoned here, so that the file shows the right number wherever it is read. Where that cannot be done the old result is taken away, and Excel does it when the file is opened.</summary>
        static void Reckon(Tab own, List<string> said, Func<string, Tab> other, ICollection<string> changed)
        {
            if (own == null || own.Formulas.Count == 0) return; var busy = new HashSet<XmlElement>(); long began = Clock.Ms; Func<Tab, XmlElement, bool> work = null; Func<Tab, string, object> value = (p, at) =>
            {
                int cut = at.LastIndexOf('!'); if (cut >= 0) { p = other(at.Substring(0, cut)); if (p == null) throw new Formula.Open(); if (cut == at.Length - 1) return (double)p.Last; at = at.Substring(cut + 1); } XmlElement c; if (!p.Cells.TryGetValue(at, out c)) return null;
                if (!p.Done.Contains(c) && !work(p, c) && (p == own || changed.Contains(p.Name) || Part(c, "v") == null || Part(c, "f").InnerText.IndexOf('!') >= 0)) throw new Formula.Open(); return Held(c, said);       // what stands in a sheet that nobody touched is still right, also where the formula is one we do not know
            };
            work = (p, c) =>
            {
                if (busy.Count > 60 || Clock.Ms - began > 8000 || !busy.Add(c)) return false; try
                {
                    var f = Part(c, "f"); if (f.InnerText.Length == 0 || f.GetAttribute("t") == "array") return false; object got; try { got = Formula.Among(f.InnerText, at => value(p, at), p.Last, p.Kept); } catch (Formula.Open) { return false; } catch (Formula.Bad e) { got = e; } catch (ArgumentException) { return false; } catch (OverflowException) { return false; } catch (FormatException) { return false; }
                    var v = Part(c, "v"); if (v == null) { v = p.D.CreateElement(c.Prefix, "v", sheets); c.AppendChild(v); } c.RemoveAttribute("t"); if (got is double) v.InnerText = Math.Round((double)got, 10).ToString("R", CultureInfo.InvariantCulture); else if (got is bool) { c.SetAttribute("t", "b"); v.InnerText = (bool)got ? "1" : "0"; } else if (got is Formula.Bad) { c.SetAttribute("t", "e"); v.InnerText = ((Formula.Bad)got).Message; } else { c.SetAttribute("t", "str"); v.InnerText = (string)got; } p.Done.Add(c); return true;
                } finally { busy.Remove(c); }
            };
            for (int turn = 0; turn < 5; turn++) { int had = own.Done.Count; foreach (var c in own.Formulas) if (!own.Done.Contains(c)) work(own, c); if (own.Done.Count == had) break; }
            foreach (var c in own.Formulas.Where(x => !own.Done.Contains(x) && (changed.Contains(own.Name) || Leans(Part(x, "f").InnerText, changed)))) { var v = Part(c, "v"); if (v != null) c.RemoveChild(v); }
        }

        /// <summary>A calendar file that every calendar takes: each entry needs a name of its own and the time it was written, and models leave them out.</summary>
        public static string Diary(string text)
        {
            return Regex.Replace(text, @"(?i)BEGIN:VEVENT[ \t]*\r?\n([\s\S]*?)END:VEVENT", m => { string b = m.Groups[1].Value; return "BEGIN:VEVENT\n" + (Regex.IsMatch(b, "(?im)^UID[:;]") ? "" : "UID:" + Guid.NewGuid().ToString("N") + "@yanzi\n") + (Regex.IsMatch(b, "(?im)^DTSTAMP[:;]") ? "" : "DTSTAMP:" + DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture) + "\n") + b + "END:VEVENT"; });
        }

        /// <summary>The same words as a page, for printing.</summary>
        static string Page(string text)
        {
            if (Regex.IsMatch(text, @"<(?:html|body|table|p|h1)\b", RegexOptions.IgnoreCase)) return text; Func<string, string> t = s => Regex.Replace(System.Net.WebUtility.HtmlEncode(s), @"\*\*([^*]+)\*\*", "<b>$1</b>"); var b = new StringBuilder("<!doctype html><meta charset=utf-8><style>@page{size:A4;margin:22mm 20mm}body{font:11pt/1.7 'Microsoft YaHei',sans-serif;color:#111}h1{font-size:19pt;margin:0 0 .6em}h2{font-size:14pt;margin:1.3em 0 .4em}h3{font-size:12pt;margin:1em 0 .3em}p{margin:.45em 0}ul{margin:.3em 0;padding-left:1.3em}table{border-collapse:collapse;width:100%;margin:.7em 0;font-size:10pt}td,th{border:.6pt solid #aaa;padding:4pt 7pt;text-align:left}th{background:#f3f3f3}tr{page-break-inside:avoid}</style>"); bool on = false;
            foreach (var k in Blocks(text)) { if (k.Kind == '-' != on) { b.Append(on ? "</ul>" : "<ul>"); on = !on; } if (k.Kind == 't') { b.Append("<table>"); for (int r = 0; r < k.Rows.Count; r++) b.Append("<tr>").Append(string.Concat(k.Rows[r].Select(x => (r == 0 ? "<th>" : "<td>") + t(x) + (r == 0 ? "</th>" : "</td>")))).Append("</tr>"); b.Append("</table>"); } else if (k.Kind == 'i') b.Append("<p><img style=\"max-width:100%;max-height:150mm\" src=\"").Append(System.Net.WebUtility.HtmlEncode(new Uri(k.Text).AbsoluteUri)).Append("\"></p>"); else b.Append(k.Kind == '-' ? "<li>" + t(k.Text) + "</li>" : k.Kind == 'p' ? "<p>" + t(k.Text) + "</p>" : "<h" + k.Kind + ">" + t(k.Text) + "</h" + k.Kind + ">"); } if (on) b.Append("</ul>"); return b.ToString();
        }

        /// <summary>A PDF, printed by the browser that comes with Windows, without a window and apart from the one the person uses.</summary>
        public static byte[] Pdf(string text) { return Print(text, null); }
        /// <summary>A page as it is: a file on this computer or an address, with its own look.</summary>
        public static byte[] Printed(string address) { return Print(null, address); }
        static byte[] Print(string text, string address)
        {
            string dir = Path.Combine(Path.GetTempPath(), "yanzi-print-" + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(dir); try
            {
                string page = Path.Combine(dir, "a.html"), to = Path.Combine(dir, "a.pdf"), edge = Browser(); if (edge == null) throw new Miss("没有 Edge，做不了 PDF。可以存成 docx"); if (address == null) File.WriteAllText(page, Page(text), new UTF8Encoding(false)); else address = Regex.IsMatch(address, "^(?:https?|file)://", RegexOptions.IgnoreCase) ? new Uri(address).AbsoluteUri : new Uri(Path.GetFullPath(address)).AbsoluteUri;
                using (var p = Process.Start(new ProcessStartInfo(edge, "--headless=new --disable-gpu --no-first-run --disable-extensions --no-pdf-header-footer --user-data-dir=\"" + Path.Combine(dir, "u") + "\" --print-to-pdf=\"" + to + "\" \"" + (address ?? new Uri(page).AbsoluteUri) + "\"") { UseShellExecute = false, CreateNoWindow = true })) if (!p.WaitForExit(20000)) { p.Kill(); throw new Miss("PDF 做了 20 秒还没有好，停了。可以存成 docx"); } for (long t = Clock.Ms; !File.Exists(to) && Clock.Ms - t < 3000; ) System.Threading.Thread.Sleep(50); if (!File.Exists(to)) throw new Miss("PDF 没有做成。可以存成 docx"); return File.ReadAllBytes(to);
            } finally { for (int i = 0; i < 8; i++) try { Directory.Delete(dir, true); break; } catch (IOException) { System.Threading.Thread.Sleep(150); } catch (UnauthorizedAccessException) { System.Threading.Thread.Sleep(150); } }
        }

        internal static bool Drawn(string end) { return end == ".png" || end == ".jpg" || end == ".jpeg"; }
        static readonly Regex drawing = new Regex(@"^\s*(?:<\?xml[^>]*\?>\s*|<!--.*?-->\s*)*<(?:svg|!doctype\s+html|html|head|meta|title|body|div|style|table|section|main|header|article|h[1-6]|p|ul|ol|center|span)\b", RegexOptions.IgnoreCase | RegexOptions.Singleline), sized = new Regex(@"(?:body|html|[.#][\w-]+)[^{}]{0,60}\{(?=[^}]*?\bwidth\s*:\s*(?<w>\d{3,4})px)(?=[^}]*?(?<![\w-])height\s*:\s*(?<h>\d{3,4})px)", RegexOptions.IgnoreCase);
        /// <summary>Whether a text is something a browser can draw.</summary>
        internal static bool Drawing(string text) { return drawing.IsMatch(Regex.Replace(text ?? "", @"^\s*```\w*\s*\n", "")); }

        /// <summary>A drawing, a page that was written, or a page of the web as a picture, made by the browser without a window. What says how large it is keeps its size and comes out twice as sharp; of all else the empty edge below is cut off.</summary>
        public static byte[] Shot(string text, string address, string end)
        {
            string dir = Path.Combine(Path.GetTempPath(), "yanzi-shot-" + Guid.NewGuid().ToString("N").Substring(0, 8)), edge = Browser(); if (edge == null) throw new Miss("没有 Edge 也没有 Chrome，画不成图片。可以存成 html"); Directory.CreateDirectory(dir); try
            {
                int w = 1080, h = 0, sharp = 2; string page = Path.Combine(dir, "a.html"), to = Path.Combine(dir, "a.png"); if (address != null) { w = 1200; sharp = 1; page = Regex.IsMatch(address, "^(?:https?|file)://", RegexOptions.IgnoreCase) ? new Uri(address).AbsoluteUri : new Uri(Path.GetFullPath(address)).AbsoluteUri; }
                else
                {
                    text = Regex.Replace(text, @"^\s*```\w*\s*\n|\n```\s*$", ""); var svg = Regex.Match(text, @"^\s*(?:<\?xml[^>]*\?>\s*|<!--.*?-->\s*)*(<svg\b[^>]*>)", RegexOptions.IgnoreCase | RegexOptions.Singleline); if (svg.Success)
                    {
                        Func<string, double> of = n => { var m = Regex.Match(svg.Groups[1].Value, "\\b" + n + @"\s*=\s*[""']\s*([\d.]+)(?:px)?\s*[""']", RegexOptions.IgnoreCase); double v; return m.Success && double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0; }; double a = of("width"), b = of("height"); if (a <= 0 || b <= 0) { var box = Regex.Match(svg.Groups[1].Value, @"viewBox\s*=\s*[""']\s*[-\d.]+[\s,]+[-\d.]+[\s,]+([\d.]+)[\s,]+([\d.]+)", RegexOptions.IgnoreCase); if (box.Success) { a = double.Parse(box.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture); b = double.Parse(box.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture); } else { a = 1080; b = 810; } } double k = Math.Max(1, Math.Min(4, 800 / Math.Max(1, Math.Max(a, b)))); w = (int)Math.Ceiling(a * k); h = (int)Math.Ceiling(b * k);
                        text = "<!doctype html><meta charset=utf-8><style>html,body{margin:0;background:#fff}svg{display:block;width:" + w + "px;height:" + h + "px}</style>" + text.Substring(svg.Groups[1].Index);
                    }
                    else { var size = sized.Match(text); if (size.Success) { w = int.Parse(size.Groups["w"].Value); h = int.Parse(size.Groups["h"].Value); } if (!Regex.IsMatch(text, "charset", RegexOptions.IgnoreCase)) text = "<!doctype html><meta charset=utf-8>" + Regex.Replace(text, @"^\s*<!doctype[^>]*>", "", RegexOptions.IgnoreCase); text += "<style>html,body{margin:0}::-webkit-scrollbar{display:none}" + (size.Success || Regex.IsMatch(text, @"<body\b[^>]*style|body\s*[{,]|padding", RegexOptions.IgnoreCase) ? "" : "body{padding:48px 56px;font-family:'Microsoft YaHei',sans-serif}") + "</style>"; }
                    if (w > 5000 || h > 5000) throw new Miss("这张图太大了，宽和高都不要超过 5000"); File.WriteAllText(page, text, new UTF8Encoding(false)); page = new Uri(page).AbsoluteUri;
                }
                int tall = h > 0 ? h : address != null ? 14000 : 6000; using (var p = Process.Start(new ProcessStartInfo(edge, "--headless=new --disable-gpu --no-first-run --disable-extensions --hide-scrollbars --mute-audio --force-device-scale-factor=" + sharp + " --window-size=" + w + "," + (tall + 200) + " --virtual-time-budget=" + (address != null ? 9000 : 2500) + " --user-data-dir=\"" + Path.Combine(dir, "u") + "\" --screenshot=\"" + to + "\" \"" + page + "\"") { UseShellExecute = false, CreateNoWindow = true })) if (!p.WaitForExit(25000)) { p.Kill(); throw new Miss("画了 25 秒还没有好，停了"); }
                for (long t = Clock.Ms; !File.Exists(to) && Clock.Ms - t < 3000; ) System.Threading.Thread.Sleep(50); if (!File.Exists(to)) throw new Miss("图片没有画成"); using (var all = new Bitmap(new MemoryStream(File.ReadAllBytes(to)))) { int rows = h > 0 ? Math.Min(all.Height, h * sharp) : Filled(all, 32 * sharp); if (rows < 20) throw new Miss(address != null ? "这个网页不登录打开是空的，截不到。先 open 它，再写 image 前台 -> 图片" : "画出来是空的"); using (var cut = new Bitmap(Math.Min(all.Width, w * sharp), rows, PixelFormat.Format24bppRgb)) { using (var g = Graphics.FromImage(cut)) { g.Clear(Color.White); g.DrawImage(all, new Rectangle(0, 0, cut.Width, rows), new Rectangle(0, 0, cut.Width, rows), GraphicsUnit.Pixel); } if (h > 0 && Filled(cut, 0) < 4) throw new Miss("画出来是空的"); shot = cut.Width + "×" + cut.Height; return Coded(cut, end == ".png" ? ".png" : ".jpg"); } }
            } finally { for (int i = 0; i < 8; i++) try { Directory.Delete(dir, true); break; } catch (IOException) { System.Threading.Thread.Sleep(150); } catch (UnauthorizedAccessException) { System.Threading.Thread.Sleep(150); } }
        }
        [ThreadStatic] internal static string shot;       // how large the last one came out
        internal static string Browser() { return new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles }.SelectMany(f => new[] { @"Microsoft\Edge\Application\msedge.exe", @"Google\Chrome\Application\chrome.exe" }.Select(x => Path.Combine(Environment.GetFolderPath(f), x))).FirstOrDefault(File.Exists); }
        /// <summary>How far down something is drawn, with a little air below it.</summary>
        static int Filled(Bitmap p, int air)
        {
            var d = p.LockBits(new Rectangle(0, 0, p.Width, p.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); try { var row = new int[p.Width]; int y = p.Height - 1; for (; y > 0; y--) { System.Runtime.InteropServices.Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, row.Length); int first = row[0]; bool same = true; for (int x = 1; x < row.Length && same; x += 3) same = row[x] == first; if (!same) break; } return y == 0 ? 0 : Math.Min(p.Height, y + 1 + air); } finally { p.UnlockBits(d); }
        }
        internal static byte[] Coded(Bitmap p, string end) { if (end != ".png") return Jpeg(p, 92); using (var m = new MemoryStream()) { p.Save(m, ImageFormat.Png); return m.ToArray(); } }

        // ---- pictures ----

        /// <summary>A picture the right way up: a telephone only notes how it was held.</summary>
        internal static Bitmap Upright(string path)
        {
            byte[] b = Paper.Bytes(path, 200000000); Bitmap p; try { p = new Bitmap(new MemoryStream(b)); } catch (ArgumentException)
            {
                try { var f = System.Windows.Media.Imaging.BitmapDecoder.Create(new MemoryStream(b), System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames[0]; var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(f)); var m = new MemoryStream(); e.Save(m); p = new Bitmap(m); } catch (NotSupportedException) { throw new Miss("「" + Path.GetFileName(path) + "」这种图片格式，这台电脑读不了"); } catch (FileFormatException) { throw new Miss("「" + Path.GetFileName(path) + "」不是图片，或者坏了"); }
            }
            if (p.PropertyIdList.Contains(0x112)) { int how = p.GetPropertyItem(0x112).Value[0]; var turn = how == 2 ? RotateFlipType.RotateNoneFlipX : how == 3 ? RotateFlipType.Rotate180FlipNone : how == 4 ? RotateFlipType.Rotate180FlipX : how == 5 ? RotateFlipType.Rotate90FlipX : how == 6 ? RotateFlipType.Rotate90FlipNone : how == 7 ? RotateFlipType.Rotate270FlipX : how == 8 ? RotateFlipType.Rotate270FlipNone : RotateFlipType.RotateNoneFlipNone; p.RotateFlip(turn); } return p;
        }
        internal static Bitmap Drawn(Image from, Rectangle part, int w, int h, bool white) { var o = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppArgb); using (var g = Graphics.FromImage(o)) using (var a = new ImageAttributes()) { if (white) g.Clear(Color.White); a.SetWrapMode(WrapMode.TileFlipXY); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(from, new Rectangle(0, 0, o.Width, o.Height), part.X, part.Y, part.Width, part.Height, GraphicsUnit.Pixel, a); } return o; }
        static byte[] Jpeg(Image p, long quality) { using (var flat = Drawn(p, new Rectangle(0, 0, p.Width, p.Height), p.Width, p.Height, true)) using (var solid = flat.Clone(new Rectangle(0, 0, flat.Width, flat.Height), PixelFormat.Format24bppRgb)) using (var m = new MemoryStream()) using (var e = new EncoderParameters(1)) { e.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality); solid.Save(m, ImageCodecInfo.GetImageEncoders().First(x => x.FormatID == ImageFormat.Jpeg.Guid), e); return m.ToArray(); } }
        internal static byte[] As(Image p, string end) { if (end == ".jpg" || end == ".jpeg") return Jpeg(p, 92); using (var m = new MemoryStream()) { p.Save(m, end == ".bmp" ? ImageFormat.Bmp : end == ".gif" ? ImageFormat.Gif : end == ".tif" || end == ".tiff" ? ImageFormat.Tiff : ImageFormat.Png); return m.ToArray(); } }

        static readonly Regex under = new Regex(@"(?:小于|不超过|低于|以内|<=?|max)?\s*(\d+(?:\.\d+)?)\s*(KB|K|MB|M)\b(?:\s*(?:以内|以下))?", RegexOptions.IgnoreCase), cropped = new Regex(@"(?:裁成?|crop)\s*(\d{1,5})\s*[x×*：:比]\s*(\d{1,5})", RegexOptions.IgnoreCase), turned = new Regex(@"(?:向)?(?:(?<l>左|逆时针)|(?:右|顺时针))?(?:旋转|转(?!\s*(?:成|为|换|到|存|jpe?g|png|bmp|gif|webp|tiff?|pdf|格式))|rotate)\s*(?<n>-?\d{1,3})?\s*(?:度|°)?", RegexOptions.IgnoreCase), broad = new Regex(@"(?:宽|width)\s*(\d{2,5})", RegexOptions.IgnoreCase), tall = new Regex(@"(?:高|height)\s*(\d{2,5})", RegexOptions.IgnoreCase), scaled = new Regex(@"(\d{1,3})\s*%"),
            written = new Regex(@"(?:写上?|加上?|印上?|打上?|标上?|text)?\s*(?:一行|几个|文|水印)?字?\s*[：:]?\s*(?:「(?<w>[^」]{1,120})」|“(?<w>[^”]{1,120})”|""(?<w>[^""]{1,120})"")"), corner = new Regex(@"(?:在|到|放在?)?\s*(?:图片?|照片|画面)?的?\s*(?<v>左上|右上|左下|右下|上左|上右|下左|下右|正?中间|正?中央|居中|正中|底部|下[面方边]|底下|最下|顶部|上[面方边]|最上|左[侧边]|右[侧边])[角处]?"), looks = new Regex(@"(?<k>特大|很大|大一?[点些]?|小一?[点些]?|白|黑|红|黄|蓝|灰)(?:色|字|号)*的?"),
            joined = new Regex(@"(?<v>上下|竖着?|纵向|从上到下|长图)?\s*(?<h>左右|横着?|横向|并排|从左到右)?\s*拼(?:接|起来|在一起|到一起|成)?\s*(?:一张)?(?<v>长图)?|(?<h>并排)(?:放|摆)?"), harmless = new Regex(@"(?i)jpe?g|png|bmp|gif|webp|heic|tiff?|pdf|px|像素|kb|mb|每[张个]|全部|所有|都|图片|照片|图|等比|比例|缩小?|压缩?|改成?|转[成为换]?|存成?|换成?|做成?|变成?|格式|大小|尺寸|以内|以下|不超过|小于|高|宽|最长边|长边|边|成|为|到|的|并|再|和|，|左|右|度|[\s,、；;。.:：x×*%°<=\d-]");

        /// <summary>What is asked of a picture and cannot be done here. Null when everything is understood.</summary>
        public static string Odd(string how)
        {
            string left = Wipe.Print.Replace(Wipe.Edge.Replace(how ?? "", " "), " "); foreach (var r in new[] { written, corner, joined, under, cropped, turned, broad, tall, scaled }) left = r.Replace(left, " "); left = looks.Replace(left, " "); left = Regex.Replace(harmless.Replace(left, " "), @"\s+", " ").Trim(); return left.Length == 0 ? null : left;
        }
        /// <summary>Whether anything at all is to be done to it.</summary>
        public static bool Asks(string how) { return Wipe.Print.IsMatch(how) || Wipe.Edge.IsMatch(how) || written.IsMatch(how) || under.IsMatch(how) || cropped.IsMatch(how) || turned.IsMatch(how) || broad.IsMatch(how) || tall.IsMatch(how) || scaled.IsMatch(how); }
        /// <summary>1: one below the other, 2: side by side, 0: each stays by itself.</summary>
        public static int Joined(string how) { var m = joined.Match(how); return !m.Success || !m.Value.Contains("拼") && !m.Value.Contains("并排") ? 0 : m.Groups["h"].Success ? 2 : 1; }

        /// <summary>Words on a picture: in a corner or in the middle, light on dark and dark on light, with a thin rim so that they can be read on anything.</summary>
        static void Write(Bitmap p, string words, string how)
        {
            var at = corner.Match(how); string v = at.Success ? at.Groups["v"].Value : "右下"; var kinds = looks.Matches(how).Cast<Match>().Select(x => x.Groups["k"].Value).ToList(); double small = Math.Min(p.Width, p.Height), px = Math.Max(13, small * (kinds.Any(k => k.Contains("特大") || k.Contains("很大")) ? 0.14 : kinds.Any(k => k.StartsWith("大", StringComparison.Ordinal)) ? 0.085 : kinds.Any(k => k.StartsWith("小", StringComparison.Ordinal)) ? 0.032 : 0.05)); float rim = (float)(small * 0.03);
            using (var g = Graphics.FromImage(p)) using (var face = new FontFamily("微软雅黑")) using (var f = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoClip | StringFormatFlags.MeasureTrailingSpaces })
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; SizeF size; float room = p.Width - 2 * rim; while (true) { using (var one = new Font(face, (float)px, FontStyle.Regular, GraphicsUnit.Pixel)) size = g.MeasureString(words, one, PointF.Empty, f); if (size.Width <= room || px <= 12) break; px = Math.Max(12, px * Math.Max(0.5, room / size.Width * 0.99)); } if (size.Width > room) using (var one = new Font(face, (float)px, FontStyle.Regular, GraphicsUnit.Pixel)) size = g.MeasureString(words, one, new SizeF(room, p.Height), f);
                float x = v.Contains("左") ? rim : v.Contains("右") ? p.Width - rim - size.Width : (p.Width - size.Width) / 2, y = v.Contains("上") || v.Contains("顶") ? rim : v.Contains("下") || v.Contains("底") ? p.Height - rim - size.Height : (p.Height - size.Height) / 2; x = Math.Max(0, x); y = Math.Max(0, y); double light = 0; int n = 0; for (int i = 0; i < 24; i++) for (int k = 0; k < 8; k++) { var c = p.GetPixel(Math.Min(p.Width - 1, (int)(x + size.Width * i / 23)), Math.Min(p.Height - 1, (int)(y + size.Height * k / 7))); light += c.A == 0 ? 255 : 0.3 * c.R + 0.59 * c.G + 0.11 * c.B; n++; } light /= n;
                string ink = kinds.LastOrDefault(k => "白黑红黄蓝灰".Contains(k)); Color on = ink == "白" ? Color.White : ink == "黑" ? Color.FromArgb(20, 20, 20) : ink == "红" ? Color.FromArgb(214, 32, 32) : ink == "黄" ? Color.FromArgb(255, 210, 0) : ink == "蓝" ? Color.FromArgb(24, 90, 200) : ink == "灰" ? Color.FromArgb(128, 128, 128) : light > 150 ? Color.FromArgb(24, 24, 24) : Color.White; bool bright = 0.3 * on.R + 0.59 * on.G + 0.11 * on.B > 140; using (var path = new GraphicsPath()) { path.AddString(words, face, (int)FontStyle.Regular, (float)px, new RectangleF(x, y, Math.Max(size.Width + 2, 1), size.Height + (float)px), f); using (var edge = new Pen(Color.FromArgb(150, bright ? Color.Black : Color.White), Math.Max(1.6f, (float)px * 0.11f)) { LineJoin = LineJoin.Round }) g.DrawPath(edge, path); using (var fill = new SolidBrush(on)) g.FillPath(fill, path); }
            }
        }

        /// <summary>Several pictures as one: made equally wide and put one below the other, or equally high and side by side.</summary>
        public static byte[] Strip(List<string> paths, string how, ref string end, out Size size)
        {
            bool flat = Joined(how) == 2; var all = new List<Bitmap>(); try
            {
                foreach (var x in paths) all.Add(Upright(x)); int side = flat ? all.Min(x => x.Height) : all.Min(x => x.Width); side = Math.Min(side, 2400); var to = all.Select(x => flat ? new Size(Math.Max(1, (int)Math.Round(x.Width * side / (double)x.Height)), side) : new Size(side, Math.Max(1, (int)Math.Round(x.Height * side / (double)x.Width)))).ToList(); int w = flat ? to.Sum(x => x.Width) : side, h = flat ? side : to.Sum(x => x.Height); if (w > 60000 || h > 60000 || (long)w * h > 250000000) throw new Miss("拼起来太长了（" + w + "×" + h + "），少放几张，或者先缩小");
                using (var o = new Bitmap(w, h, PixelFormat.Format32bppArgb)) { using (var g = Graphics.FromImage(o)) { g.Clear(Color.White); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; int at = 0; for (int i = 0; i < all.Count; i++) { g.DrawImage(all[i], flat ? new Rectangle(at, 0, to[i].Width, h) : new Rectangle(0, at, w, to[i].Height)); at += flat ? to[i].Width : to[i].Height; } } string temp = Path.Combine(Path.GetTempPath(), "yanzi-" + Guid.NewGuid().ToString("N") + ".png"); try { o.Save(temp, ImageFormat.Png); return Picture(temp, joined.Replace(how, " "), ref end, out size); } finally { File.Delete(temp); } }
            } finally { foreach (var x in all) x.Dispose(); }
        }

        /// <summary>One picture, the way it is wanted. end: the kind of file that comes out; it may become a jpg when only that can be small enough.</summary>
        public static byte[] Picture(string path, string how, ref string end, out Size size)
        {
            Bitmap p = Upright(path); try
            {
                Action<Bitmap> now = x => { p.Dispose(); p = x; }; string bare = Wipe.Edge.Replace(how, " "); foreach (Match x in Wipe.Print.Matches(bare)) { if (p.PixelFormat != PixelFormat.Format32bppArgb) now(Drawn(p, new Rectangle(0, 0, p.Width, p.Height), p.Width, p.Height, false)); Wipe.Off(p, x); } if (Wipe.Edge.IsMatch(how)) { var keep = Wipe.Left(p.Size, how); now(Drawn(p, keep, keep.Width, keep.Height, false)); } how = Wipe.Print.Replace(bare, " "); string whole = how; how = written.Replace(how, " "); /* what is to be written says nothing about the size */ var t = turned.Match(how); if (t.Success) { int n = t.Groups["n"].Success ? int.Parse(t.Groups["n"].Value) : 90; n = ((t.Groups["l"].Success ? -n : n) % 360 + 360) % 360; p.RotateFlip(n >= 45 && n < 135 ? RotateFlipType.Rotate90FlipNone : n >= 135 && n < 225 ? RotateFlipType.Rotate180FlipNone : n >= 225 && n < 315 ? RotateFlipType.Rotate270FlipNone : RotateFlipType.RotateNoneFlipNone); }
                var c = cropped.Match(how); if (c.Success) { int a = Math.Max(1, int.Parse(c.Groups[1].Value)), b = Math.Max(1, int.Parse(c.Groups[2].Value)); double want = a / (double)b; int w = p.Width, h = p.Height; if (w / (double)h > want) w = (int)Math.Round(h * want); else h = (int)Math.Round(w / want); var part = new Rectangle((p.Width - w) / 2, p.Height > p.Width ? (p.Height - h) / 3 : (p.Height - h) / 2, w, h); bool ratio = a < 40 && b < 40; now(Drawn(p, part, ratio ? w : a, ratio ? h : b, false)); }       // a face is rather in the upper part
                double k = 1; var m = broad.Match(how); if (m.Success) k = Math.Min(k, int.Parse(m.Groups[1].Value) / (double)p.Width); m = tall.Match(how); if (m.Success) k = Math.Min(k, int.Parse(m.Groups[1].Value) / (double)p.Height); m = scaled.Match(how); if (m.Success) k = Math.Min(k, int.Parse(m.Groups[1].Value) / 100.0); if (k < 1 && k > 0) now(Drawn(p, new Rectangle(0, 0, p.Width, p.Height), (int)Math.Round(p.Width * k), (int)Math.Round(p.Height * k), false));
                foreach (Match x in written.Matches(whole)) Write(p, x.Groups["w"].Value, how); size = p.Size; m = under.Match(how); if (!m.Success) return As(p, end); long most = (long)(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * (m.Groups[2].Value.StartsWith("M", StringComparison.OrdinalIgnoreCase) ? 1048576 : 1024)); byte[] o = As(p, end); if (o.Length <= most) return o; end = ".jpg"; for (int turn = 0; turn < 14; turn++) { int low = 45, high = 92; byte[] best = null; while (low <= high) { int q = (low + high) / 2; o = Jpeg(p, q); if (o.Length <= most) { best = o; low = q + 1; } else high = q - 1; } if (best != null) { size = p.Size; return best; } double shrink = Math.Max(0.5, Math.Min(0.88, Math.Sqrt(most / (double)o.Length))); now(Drawn(p, new Rectangle(0, 0, p.Width, p.Height), (int)(p.Width * shrink), (int)(p.Height * shrink), true)); } throw new Miss("压不到这么小：" + Path.GetFileName(path));
            } finally { p.Dispose(); }
        }

        /// <summary>Pictures as one PDF, a page for each.</summary>
        public static byte[] Album(List<string> paths, string how)
        {
            var m = new MemoryStream(); var at = new List<long>(); Action<string> w = s => { var b = Encoding.ASCII.GetBytes(s); m.Write(b, 0, b.Length); }; Action begin = () => { at.Add(m.Length); w(at.Count + " 0 obj\n"); }; w("%PDF-1.4\n%\u00e2\n"); begin(); w("<</Type/Catalog/Pages 2 0 R>>\nendobj\n"); begin(); w("<</Type/Pages/Count " + paths.Count + "/Kids[" + string.Join(" ", paths.Select((x, i) => (3 + i * 3) + " 0 R")) + "]>>\nendobj\n"); foreach (var path in paths)
            {
                string end = ".jpg"; Size s; byte[] j = Picture(path, Asks(how) ? how : "宽 2000", ref end, out s); if (end != ".jpg") throw new Miss("放不进 PDF：" + Path.GetFileName(path)); using (var i = Image.FromStream(new MemoryStream(j))) s = i.Size; bool flat = s.Width > s.Height; double pw = flat ? 842 : 595, ph = flat ? 595 : 842, k = Math.Min((pw - 24) / s.Width, (ph - 24) / s.Height), iw = s.Width * k, ih = s.Height * k; int n = at.Count + 1; Func<double, string> f = x => x.ToString("0.##", CultureInfo.InvariantCulture);
                begin(); w("<</Type/Page/Parent 2 0 R/MediaBox[0 0 " + f(pw) + " " + f(ph) + "]/Contents " + (n + 1) + " 0 R/Resources<</XObject<</I " + (n + 2) + " 0 R>>>>>>\nendobj\n"); string draw = "q " + f(iw) + " 0 0 " + f(ih) + " " + f((pw - iw) / 2) + " " + f((ph - ih) / 2) + " cm /I Do Q"; begin(); w("<</Length " + draw.Length + ">>stream\n" + draw + "\nendstream\nendobj\n"); begin(); w("<</Type/XObject/Subtype/Image/Width " + s.Width + "/Height " + s.Height + "/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/DCTDecode/Length " + j.Length + ">>stream\n"); m.Write(j, 0, j.Length); w("\nendstream\nendobj\n");
            }
            long x0 = m.Length; w("xref\n0 " + (at.Count + 1) + "\n0000000000 65535 f \n" + string.Concat(at.Select(x => x.ToString("0000000000") + " 00000 n \n")) + "trailer\n<</Size " + (at.Count + 1) + "/Root 1 0 R>>\nstartxref\n" + x0 + "\n%%EOF\n"); return m.ToArray();
        }
    }
}
