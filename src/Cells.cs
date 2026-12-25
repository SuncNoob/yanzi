using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

namespace Yanzi
{
    /// <summary>What a workbook does not show at first sight: the formulas behind its totals and what they leave out, numbers that are only words to Excel, and cells with an error.</summary>
    static class Cells
    {
        static readonly Regex number = new Regex(@"^\s*-?\d[\d,]*(?:\.\d+)?\s*$"), span = new Regex(@"^[A-Z]+\(\$?([A-Z]{1,3})\$?(\d+):\$?([A-Z]{1,3})\$?(\d+)\)$", RegexOptions.IgnoreCase), sums = new Regex(@"^(?:SUM|SUBTOTAL|AVERAGE|COUNT|SUMIFS?|SUMPRODUCT)\(", RegexOptions.IgnoreCase), named = new Regex("编号|号码|电话|手机|身份证|单号|邮编|序号|工号|学号|年份|条码|型号", RegexOptions.IgnoreCase);
        sealed class One { public string At, Col, Text = "", Formula; public int Row; public bool Words, Wrong; public decimal Value { get { decimal v; return decimal.TryParse(Text.Replace(",", "").Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out v) ? v : 0; } } }

        static readonly Regex seeks = new Regex(@"(?:VLOOKUP|XLOOKUP|MATCH)\(\s*\$?(?<c>[A-Z]{1,3})\$?(?<r>\d+)\s*,\s*(?:'(?<s>[^']+)'!|(?<s>[^'!,()]+)!)?\$?(?<k>[A-Z]{1,3})\$?\d*", RegexOptions.IgnoreCase);
        /// <summary>What the sheets are called, in the order of their files.</summary>
        static List<string> Called(ZipArchive z, List<ZipArchiveEntry> sheets, Func<ZipArchiveEntry, XmlDocument> xml)
        {
            var o = sheets.Select(x => "").ToList(); var book = z.GetEntry("xl/workbook.xml"); var ways = z.GetEntry("xl/_rels/workbook.xml.rels"); if (book == null || ways == null) return o; var to = new Dictionary<string, string>(); foreach (XmlNode r in xml(ways).SelectNodes("/*/*")) if (r.Attributes["Id"] != null && r.Attributes["Target"] != null) to[r.Attributes["Id"].Value] = r.Attributes["Target"].Value.Split('/').Last();
            foreach (XmlNode s in xml(book).SelectNodes("//*[local-name()='sheet']")) { var id = s.Attributes.Cast<XmlAttribute>().FirstOrDefault(a => a.LocalName == "id" && a.Name != "id"); string at; if (id == null || s.Attributes["name"] == null || !to.TryGetValue(id.Value, out at)) continue; int i = sheets.FindIndex(x => x.Name == at); if (i >= 0) o[i] = s.Attributes["name"].Value; } return o;
        }
        static string Even(string s) { return Regex.Replace(s.Normalize(System.Text.NormalizationForm.FormKC), @"[\s\u00A0\u200B-\u200F\u2060\uFEFF]+", "").ToUpperInvariant(); }
        /// <summary>A lookup that finds nothing: is it the way the key is written, a blank behind it, a wide letter, a number kept as words, or is it really not there? The one is put right, the other has to be told.</summary>
        static List<string> Sought(List<One> l, List<string> called, List<List<One>> cells, string on, HashSet<string> clear)
        {
            var o = new List<string>(); var put = new List<string>(); var why = new List<string>(); var who = new List<string>(); var none = new List<string>(); string table = "那张", there = ""; foreach (var c in l.Where(c => c.Wrong && c.Formula != null).Take(400))
            {
                var m = seeks.Match(c.Formula); if (!m.Success) continue; string at = (m.Groups["c"].Value + m.Groups["r"].Value).ToUpperInvariant(); var key = l.FirstOrDefault(x => x.At == at); if (key == null || key.Text.Trim().Length == 0 || key.Wrong) continue; int i = m.Groups["s"].Success ? called.FindIndex(x => x.Equals(m.Groups["s"].Value.Trim(), StringComparison.OrdinalIgnoreCase)) : cells.IndexOf(l); if (i < 0) continue; if (called[i].Length > 0) table = "「" + called[i] + "」"; string col = m.Groups["k"].Value.ToUpperInvariant();
                var keys = cells[i].Where(x => x.Col == col && x.Text.Trim().Length > 0).ToList(); if (keys.Any(x => x.Text.Equals(key.Text, StringComparison.OrdinalIgnoreCase) && x.Words == key.Words)) continue; string even = Even(key.Text); var near = keys.FirstOrDefault(x => Even(x.Text) == even); clear.Add(c.At); if (near == null) { none.Add(c.At + " 查的 " + at + "「" + key.Text.Trim() + "」"); continue; }
                string odd = key.Text.Trim() == near.Text.Trim() && key.Words != near.Words ? key.Words ? "是文字格式的数字，那边是数字" : "是数字，那边是文字格式" : key.Text != key.Text.Trim() ? key.Text.TrimStart() != key.Text ? "前面多了空格" : "末尾多了空格" : near.Text != near.Text.Trim() ? "那边多了空格" : key.Text != key.Text.Normalize(System.Text.NormalizationForm.FormKC) ? "有全角字" : "写法不一样"; who.Add(c.At); why.Add(at + "「" + key.Text + "」" + odd); if (near.Text == near.Text.Trim()) put.Add(at + " = " + near.Text); there = near.Text;
            }
            if (who.Count > 0) o.Add(on + string.Join("、", who.Take(12)) + (who.Count > 12 ? " 等 " + who.Count + " 格" : "") + " 查不到，不是" + table + "表里没有，是写法对不上：" + string.Join("，", why.Take(12)) + (put.Count == who.Count ? "。把这几格改对，公式自己就重算出来了，别的都不用动，写这一行：cell 这个文件 " + string.Join("; ", put.Take(40)) + " -> 新文件" : "")); if (none.Count > 0) o.Add(on + string.Join("、", none.Take(12)) + (none.Count > 12 ? " 等 " + none.Count + " 格" : "") + "，" + table + "表里真的没有。不许编一个，要点名告诉他"); return o;
        }

        public static List<string> Of(byte[] book)
        {
            var o = new List<string>(); using (var z = new ZipArchive(new MemoryStream(book), ZipArchiveMode.Read))
            {
                Func<ZipArchiveEntry, XmlDocument> xml = e => { var d = new XmlDocument { XmlResolver = null }; using (var s = e.Open()) d.Load(s); return d; }; Func<XmlNode, string, string> inner = (n, what) => { var x = n.SelectSingleNode("./*[local-name()='" + what + "']"); return x == null ? null : x.InnerText; };
                var strings = z.GetEntry("xl/sharedStrings.xml"); var words = strings == null || strings.Length > 20000000 ? new List<string>() : xml(strings).SelectNodes("/*/*[local-name()='si']").Cast<XmlNode>().Select(x => string.Concat(x.SelectNodes(".//*[local-name()='t']").Cast<XmlNode>().Select(t => t.InnerText))).ToList();
                var sheets = z.Entries.Where(e => Regex.IsMatch(e.FullName, @"^xl/worksheets/sheet\d+\.xml$") && e.Length < 12000000).OrderBy(e => int.Parse(Regex.Match(e.Name, @"\d+").Value)).Take(12).ToList(); var cells = new List<List<One>>(); foreach (var e in sheets)
                {
                    var l = new List<One>(); cells.Add(l); foreach (XmlNode c in xml(e).SelectNodes("//*[local-name()='c']"))
                    {
                        var at = Regex.Match(c.Attributes["r"] == null ? "" : c.Attributes["r"].Value, @"^([A-Z]+)(\d+)$"); if (!at.Success) continue; string kind = c.Attributes["t"] == null ? "" : c.Attributes["t"].Value; var x = new One { At = at.Value, Col = at.Groups[1].Value, Row = int.Parse(at.Groups[2].Value), Formula = inner(c, "f"), Words = kind == "s" || kind == "inlineStr" || kind == "str", Wrong = kind == "e", Text = inner(c, "v") ?? "" }; int n;
                        if (kind == "s" && int.TryParse(x.Text, out n) && n < words.Count) x.Text = words[n]; else if (kind == "inlineStr") x.Text = string.Concat(c.SelectNodes(".//*[local-name()='t']").Cast<XmlNode>().Select(t => t.InnerText)); if (x.Formula != null && x.Formula.Length == 0) x.Formula = null; l.Add(x);
                    }
                }
                var called = Called(z, sheets, xml); foreach (var e in sheets)
                {
                    int nth = sheets.IndexOf(e); var l = cells[nth]; string on = sheets.Count > 1 ? "第 " + (nth + 1) + " 张表的 " : ""; var clear = new HashSet<string>(); o.AddRange(Sought(l, called, cells, on, clear));
                    Func<IEnumerable<One>, string> list = some => string.Join("、", some.Take(6).Select(x => x.At + "（" + x.Text.Trim() + "）")) + (some.Count() > 6 ? " 等 " + some.Count() + " 格" : ""); var told = new HashSet<One>();
                    foreach (var c in l.Where(c => c.Formula != null && sums.IsMatch(c.Formula)).OrderByDescending(c => c.Row).Take(8))
                    {
                        string say = on + c.At + " 的公式是 =" + c.Formula + "，表里现在显示 " + c.Text; var m = span.Match(c.Formula); if (m.Success && m.Groups[1].Value == m.Groups[3].Value)
                        {
                            string col = m.Groups[1].Value.ToUpperInvariant(); int from = int.Parse(m.Groups[2].Value), to = int.Parse(m.Groups[4].Value); var dumb = l.Where(x => x.Col == col && x.Row >= from && x.Row <= to && x.Words && number.IsMatch(x.Text)).ToList(); foreach (var x in dumb) told.Add(x); if (dumb.Count > 0) say += "。" + list(dumb) + " 是用文字格式存的，公式没把" + (dumb.Count > 1 ? "它们" : "它") + "算进去，少了 " + dumb.Sum(x => x.Value).ToString("#,0.####", CultureInfo.InvariantCulture) + "，改成数字格式就对了";
                            var left = l.Where(x => x.Col == col && x.Row > to && x.Row < c.Row && x.Formula == null && number.IsMatch(x.Text)).ToList(); if (c.Col == col && left.Count > 0) say += "。公式只到第 " + to + " 行，" + list(left) + " 没有算进去";
                        }
                        o.Add(say);
                    }
                    foreach (var g in l.Where(c => c.Formula == null).GroupBy(c => c.Col)) { var top = g.OrderBy(c => c.Row).First(); if (named.IsMatch(top.Text)) continue; var dumb = g.Where(c => c.Words && number.IsMatch(c.Text) && !told.Contains(c)).ToList(); if (dumb.Count > 0 && g.Count(c => !c.Words && !c.Wrong && number.IsMatch(c.Text)) >= 2) o.Add(on + list(dumb) + " 是用文字格式存的数字，Excel 求和、排序时不把它当数"); }
                    var cut = l.Where(c => !c.Words && !c.Wrong && c.Formula == null && Regex.IsMatch(c.Text, @"^\d(?:\.\d+)?[Ee]\+1[5-9]$|^\d{16,20}$")).ToList(); if (cut.Count > 0) o.Insert(0, on + string.Join("、", cut.GroupBy(c => c.Col).Take(4).Select(g => { var top = l.Where(x => x.Col == g.Key && x.Words).OrderBy(x => x.Row).FirstOrDefault(); return g.Key + " 列" + (top != null ? "「" + top.Text.Trim() + "」" : ""); })) + "有 " + cut.Count + " 个长号码是当数字存的（" + cut[0].At + " 起）。Excel 只记得住前 15 位，后面几位已经变成 0，改成文本格式也变不回来，这张表里没有了。只能从别处找原来的：导出的 csv、旧的版本、发来的原件。找不到的那几格写「待补」并点名告诉他，不许自己补，也不要把末尾是 0 的假号码留在新表里"); foreach (var c in l.Where(c => c.Wrong && !clear.Contains(c.At) && !(c.Formula != null && clear.Any(x => Regex.IsMatch(c.Formula, @"(?<![A-Z$])\$?" + Regex.Replace(x, @"\d+$", "") + @"\$?" + Regex.Match(x, @"\d+$").Value + @"(?!\d)", RegexOptions.IgnoreCase)))).Take(6)) o.Add(on + c.At + " 显示 " + c.Text + (c.Formula != null ? "，公式是 =" + c.Formula : ""));
                }
            }
            return o.Take(16).ToList();
        }
    }
}
