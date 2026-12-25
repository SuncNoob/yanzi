using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>A table that ends with a total is added up by the program. Models get long sums wrong as often as not, and whoever looks for mistakes begins to doubt a good one.</summary>
    static class Added
    {
        static readonly Regex last = new Regex(@"^\W*(?:合\s*计|总\s*计|总\s*和|总\s*数|总\s*额|共\s*计|一共|总共|全部|小\s*计|total|sum)\W*$", RegexOptions.IgnoreCase), figure = new Regex(@"^[\s¥￥$€]*(?<n>[-−]?\d[\d,，]*(?:\.\d+)?)\s*(?<u>[^\d\s,，.。]{0,3})\s*$"), rule = new Regex(@"^[\s|:\-+]+$");

        static string[] Cells(string line)
        {
            string l = line.Trim(); if (l.Length == 0 || l.StartsWith("#", StringComparison.Ordinal)) return null;
            if (l.IndexOf('|') >= 0) return l.Trim('|').Split('|').Select(x => x.Trim(' ', '*')).ToArray(); if (line.IndexOf('\t') >= 0) return line.Split('\t').Select(x => x.Trim()).ToArray(); if (l.IndexOf(',') < 0) return null;
            var o = new List<string>(); var one = new StringBuilder(); bool quoted = false; foreach (char c in l) { if (c == '"') quoted = !quoted; else if (c == ',' && !quoted) { o.Add(one.ToString().Trim()); one.Length = 0; } else one.Append(c); } o.Add(one.ToString().Trim()); return o.ToArray();
        }
        static decimal? Value(string cell, out string unit) { unit = ""; var m = figure.Match(cell ?? ""); decimal v; if (!m.Success || !decimal.TryParse(Regex.Replace(m.Groups["n"].Value, "[,，]", "").Replace('−', '-'), NumberStyles.Number, CultureInfo.InvariantCulture, out v)) return null; unit = m.Groups["u"].Value; return v; }

        /// <summary>The totals that are the sum of what stands above them, one line for each. What does not add up is not mentioned: it may be an average or a share.</summary>
        internal static List<string> Of(string name, string text)
        {
            var o = new List<string>(); var table = new List<string[]>(); foreach (var line in (text ?? "").Replace("\r", "").Split('\n').Concat(new[] { "" }))
            {
                if (table.Count > 0 && rule.IsMatch(line) && line.Trim().Length > 2) continue; var c = Cells(line); if (c != null && c.Length > 1 && (table.Count == 0 || c.Length == table[0].Length)) { table.Add(c); continue; }
                Sums(name, table, o); table.Clear(); if (c != null && c.Length > 1) table.Add(c);
            }
            return o;
        }
        static void Sums(string name, List<string[]> t, List<string> o)
        {
            if (t.Count < 4) return; int end = t.FindLastIndex(r => last.IsMatch(r.FirstOrDefault(x => x.Length > 0) ?? "")); if (end < 3) return; int from = 1 + t.FindLastIndex(end - 1, r => last.IsMatch(r.FirstOrDefault(x => x.Length > 0) ?? "")); if (from == 0) from = 1; string u;
            for (int c = 1; c < t[0].Length; c++)
            {
                string of; var total = Value(t[end][c], out of); if (total == null) continue; decimal sum = 0; int n = 0; bool whole = true; for (int i = from; i < end && whole; i++) { string x = t[i][c]; if (x.Length == 0 || x == "-" || x == "—" || x == "/") continue; var v = Value(x, out u); if (v == null || u != of) whole = false; else { sum += v.Value; n++; } }
                if (!whole || n < 2) continue; string s = total.Value.ToString(CultureInfo.InvariantCulture); int d = s.IndexOf('.') < 0 ? 0 : s.Length - s.IndexOf('.') - 1; if (sum != total && Math.Round(sum, d, MidpointRounding.AwayFromZero) != total) continue;
                o.Add("《" + name + "》「" + t[0][c] + "」" + n + " 行加起来就是 " + t[end][c]); if (o.Count >= 8) return;
            }
        }
        /// <summary>For the second pair of eyes. Empty when there is no total.</summary>
        internal static string Told(IEnumerable<KeyValuePair<string, string>> files, string answer) { var l = files.SelectMany(f => Of(f.Key, f.Value)).Concat(Of("回答", answer)).Distinct().Take(8).ToList(); return l.Count == 0 ? "" : "程序逐行加过，下面这些合计一定对，不用再加：" + string.Join("；", l) + "。"; }
    }
}
