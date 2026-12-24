using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>Writes everything that looks like one example the way a second example shows it: 2026/3/5 as 2026年3月5日, 13812345678 as 138-1234-5678, 1234.5 元 as 1,234.50 元, or simply one word as another.</summary>
    static class Recast
    {
        sealed class Bit { public char Kind; public string Text; public int Value; }     // n a figure, m the name of a month, t anything else
        static readonly string[] names = "january february march april may june july august september october november december".Split(' ');
        static readonly Regex bits = new Regex(@"[0-9]+|[A-Za-z]+|[^0-9A-Za-z]+"), codes = new Regex(@"^(?=.*[Yy])(?=.*[Mm])[\sYyMmDd年月日/\-.]+$"), amount = new Regex(@"^(\D*?)(-?\d[\d,]*(?:\.\d+)?)(\D*)$");
        static readonly Regex anyday = new Regex(@"(?<![\d.\-/])(?:\d{4}\s?[-/.年]\s?\d{1,2}\s?[-/.月]\s?\d{1,2}(?:\s?日)?|(?:January|February|March|April|May|June|July|August|September|October|November|December|Jan|Feb|Mar|Apr|Jun|Jul|Aug|Sept?|Oct|Nov|Dec)\.?\s+\d{1,2}(?:st|nd|rd|th)?,?\s+\d{4}|\d{1,2}\s+(?:January|February|March|April|May|June|July|August|September|October|November|December|Jan|Feb|Mar|Apr|Jun|Jul|Aug|Sept?|Oct|Nov|Dec)\.?,?\s+\d{4})(?![\d]|[.\-/]\d)");

        static List<Bit> Cut(string s)
        {
            var o = new List<Bit>();
            foreach (Match m in bits.Matches(s))
            {
                var b = new Bit { Text = m.Value, Kind = 't' }; string low = m.Value.ToLowerInvariant();
                if (low[0] >= '0' && low[0] <= '9') { if (low.Length < 10) { b.Kind = 'n'; b.Value = int.Parse(low, CultureInfo.InvariantCulture); } }
                else { int at = low.Length < 3 || low[0] > 127 ? -1 : Array.FindIndex(names, n => n == low || low == n.Substring(0, 3) || low == "sept" && n == "september"); if (at >= 0) { b.Kind = 'm'; b.Value = at + 1; } }
                o.Add(b);
            }
            return o;
        }

        /// <summary>Which bits are the year, the month and the day. False when this is no date.</summary>
        static bool Fields(List<Bit> s, out int year, out int month, out int day)
        {
            year = month = day = -1; var figures = Enumerable.Range(0, s.Count).Where(i => s[i].Kind == 'n').ToList(); month = s.FindIndex(b => b.Kind == 'm'); if (figures.Count + (month < 0 ? 0 : 1) > 3 || figures.Count == 0) return false;
            foreach (int i in figures) { string next = i + 1 < s.Count ? s[i + 1].Text.TrimStart() : ""; if (next.StartsWith("年", StringComparison.Ordinal)) year = i; else if (next.StartsWith("月", StringComparison.Ordinal)) month = i; else if (next.StartsWith("日", StringComparison.Ordinal) || next.StartsWith("号", StringComparison.Ordinal)) day = i; else if (s[i].Text.Length == 4 && year < 0) year = i; }
            int y = year, mo = month, d = day; var rest = figures.Where(i => i != y && i != mo && i != d).ToList();
            if (month < 0 && rest.Count == 2 && year >= 0 && rest[1] < year) { int a = s[rest[0]].Value, b = s[rest[1]].Value; char order = CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern.TrimStart()[0]; bool first = a > 12 || b <= 12 && order == 'd'; day = rest[first ? 0 : 1]; month = rest[first ? 1 : 0]; rest.Clear(); }
            foreach (int i in rest) { if (month < 0) month = i; else if (day < 0) day = i; else return false; }
            return month >= 0 && (year >= 0 || day >= 0) && s[month].Value >= 1 && s[month].Value <= 12 && (day < 0 || s[day].Value >= 1 && s[day].Value <= 31);
        }

        /// <summary>YYYY-MM-DD stands for an example as good as any.</summary>
        static string Example(string s) { return codes.IsMatch(s) ? Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(Regex.Replace(s, "[Yy]{3,4}", "2026"), "[Yy]{1,2}", "26"), "[Mm]{2}", "03"), "[Dd]{2}", "05"), "[MmDd]", m => m.Value == "M" || m.Value == "m" ? "3" : "5") : s; }

        static bool Zeros(List<Bit> s, int month, int day)
        {
            var two = new[] { month, day }.Where(i => i >= 0 && s[i].Kind == 'n').Select(i => s[i].Text).ToList(); if (two.Any(x => x.Length == 2 && x[0] == '0')) return true; if (two.Any(x => x.Length == 1)) return false; return !s.Any(b => b.Text.Contains("月"));       // 2020-12-15 shows nothing: with 年月日 none are usual, otherwise they are
        }

        static string Month(int m, string like) { string n = names[m - 1]; if (like.Length <= 4 && like.ToLowerInvariant() != names[Array.FindIndex(names, x => x.StartsWith(like.Substring(0, 3).ToLowerInvariant(), StringComparison.Ordinal))]) n = n.Substring(0, 3); return like == like.ToUpperInvariant() ? n.ToUpperInvariant() : char.ToUpperInvariant(n[0]) + n.Substring(1); }

        static string Date(int y, int m, int d, List<Bit> like, int year, int month, int day)
        {
            bool zeros = Zeros(like, month, day); var b = new StringBuilder(); for (int i = 0; i < like.Count; i++) b.Append(i == year ? like[i].Text.Length == 2 ? (y % 100).ToString("00") : y.ToString("0000") : i == month ? like[i].Kind == 'm' ? Month(m, like[i].Text) : m.ToString(zeros ? "00" : "0") : i == day ? d.ToString(zeros ? "00" : "0") : like[i].Text); return b.ToString();
        }

        /// <summary>One date the way an example shows it. null when the value is no date, or the example wants a part that the value does not have.</summary>
        public static string Day(string value, string sample)
        {
            decimal from, to; string form; int year, month, day; var like = Cut(Example(sample.Trim())); if (!Fields(like, out year, out month, out day) || year < 0 || !Sheets.Moment(value.Trim(), out from, out to, out form) || form != "年月日") return null;
            int y = (int)(from / 10000000000m), m = (int)(from / 100000000m % 100), d = (int)(from / 1000000m % 100); if (y < 1 || day >= 0 && d != (int)(to / 1000000m % 100)) return null; string o = Date(y, m, d, like, year, month, day); return o == value.Trim() ? null : o;
        }

        /// <summary>The whole text with every place written anew. from and to are the examples; alike: whatever looks like the first one, not only the very words. done: what became of what.</summary>
        public static string All(string text, string from, string to, bool alike, out List<string> done, out string left)
        {
            done = new List<string>(); left = ""; var log = done; if (from.Length == 0) throw new Miss("要换掉什么没有写。写 data replace 旧的 => 新的"); if (from == to) throw new Miss("前后写的是一样的"); from = from.Replace("⏎", "\n"); to = to.Replace("⏎", "\n");
            var a = Cut(from); var b = Cut(Example(to)); int y1, m1, d1, y2, m2, d2; bool any = Regex.IsMatch(from, "^(所有|全部|每个)?的?(日期|dates?)$", RegexOptions.IgnoreCase), day = Fields(b, out y2, out m2, out d2), dates = day && Fields(a, out y1, out m1, out d1) && Same(a, b, y1, m1, d1, y2, m2, d2); y1 = m1 = d1 = -1; if (dates) Fields(a, out y1, out m1, out d1);
            Regex find; MatchEvaluator turn; string words = Regex.Escape(from).Replace("\\ ", " "); var plain = new Regex((char.IsLetterOrDigit(from[0]) && from[0] < 128 ? "(?<![A-Za-z0-9])" : "") + words + (char.IsLetterOrDigit(from[from.Length - 1]) && from[from.Length - 1] < 128 ? "(?![A-Za-z0-9])" : "")); Func<Match, string> note = null;
            if (any) { if (!day || y2 < 0) throw new Miss("新的写法要是一个日期的样子，比如 data replace 日期 => 2026-03-05"); find = anyday; note = m => Day(m.Value, to); }
            else if (dates)
            {
                find = new Regex("(?<!\\d)" + (a[0].Kind == 'n' ? "(?<!\\d[-/.])" : "") + string.Concat(a.Select((x, i) => x.Kind == 'm' ? "([A-Za-z]{3,9})" : x.Kind == 'n' ? i == y1 ? "(\\d{" + x.Text.Length + "})" : "(\\d{1,2})" : Regex.Escape(x.Text))) + (a[a.Count - 1].Kind == 'n' ? "(?!\\d)(?![-/.]\\d)" : ""), RegexOptions.IgnoreCase);
                var at = Enumerable.Range(0, a.Count).Where(i => a[i].Kind != 't').ToList(); int gy = at.IndexOf(y1) + 1, gm = at.IndexOf(m1) + 1, gd = at.IndexOf(d1) + 1;
                note = m => { int y = gy == 0 ? 0 : int.Parse(m.Groups[gy].Value), mo, d = gd == 0 ? 1 : int.Parse(m.Groups[gd].Value); if (a[m1].Kind == 'm') { var c = Cut(m.Groups[gm].Value); if (c.Count != 1 || c[0].Kind != 'm') return null; mo = c[0].Value; } else mo = int.Parse(m.Groups[gm].Value); if (gy > 0 && a[y1].Text.Length == 2) y += 2000; if (mo < 1 || mo > 12 || d < 1 || d > (y > 0 ? DateTime.DaysInMonth(y, mo) : 31)) return null; return Date(y, mo, d, b, y2, m2, d2); };
            }
            else
            {
                string x1 = Regex.Replace(from, @"\D", ""), x2 = Regex.Replace(to, @"\D", ""); var p = amount.Match(from); var q = amount.Match(to); decimal v, w; find = null;
                if (x1.Length >= 6 && x1 == x2 && from != to) { find = new Regex("(?<!\\d)" + Regex.Replace(Regex.Escape(from).Replace("\\ ", " "), @"\d+", m => "\\d{" + m.Length + "}") + "(?!\\d)"); note = m => { string d = Regex.Replace(m.Value, @"\D", ""); int k = 0; return Regex.Replace(to, @"\d", n => d[k++].ToString()); }; }       // the same figures, set apart in another way
                else if (p.Success && q.Success && (p.Groups[1].Length > 0 || p.Groups[3].Length > 0) && decimal.TryParse(p.Groups[2].Value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out v) && decimal.TryParse(q.Groups[2].Value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out w) && Math.Round(v, 2) == Math.Round(w, 2))
                {
                    string n = q.Groups[2].Value; int dot = n.IndexOf('.'); bool long3 = n.Contains(","), fixed2 = dot >= 0; string form = (long3 ? "#,##0" : "0") + (fixed2 ? "." + new string('0', n.Length - dot - 1) : ".############################");
                    find = new Regex(Regex.Escape(p.Groups[1].Value).Replace("\\ ", " ?") + @"(?<![\d.,])(-?\d[\d,]*(?:\.\d+)?)" + (p.Groups[3].Length == 0 ? @"(?![\d.,]*\d)" : "") + Regex.Escape(p.Groups[3].Value).Replace("\\ ", " ?")); note = m => { decimal z; return decimal.TryParse(m.Groups[1].Value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out z) ? q.Groups[1].Value + z.ToString(form, CultureInfo.InvariantCulture) + q.Groups[3].Value : null; };
                }
                else if (alike) throw new Miss(p.Success && q.Success && p.Groups[1].Length + p.Groups[3].Length == 0 ? "单是一个数，会把别的数字也改掉。两边都带上单位再写，比如 data replace 像 1234.5 元 => 1,234.50 元" : "看不出「" + from + "」怎样变成「" + to + "」，两边要写同一个日期、电话或金额，比如 data replace 2026/3/5 => 2026年3月5日");
                if (find != null && !alike && plain.IsMatch(text)) { int more = find.Matches(text).Cast<Match>().Count(m => m.Value != from && note(m) != null && note(m) != m.Value); if (more > 0) left = "；写法像它的另外还有 " + more + " 处，没有动，都要换就写 data replace 像 " + from + " => " + to; find = null; }        // the very words stand there, so it is them that are meant
            }
            int skipped = 0; if (find == null) { find = plain; note = m => to; }
            turn = m => { string n = note(m); if (n == null) { skipped++; return m.Value; } if (n != m.Value) log.Add(m.Value.Replace("\n", "⏎") + " → " + (n.Length == 0 ? "（删掉）" : n.Replace("\n", "⏎"))); return n; };
            string fresh = find.Replace(text, turn); if (done.Count == 0) throw new Miss(find == plain ? "全文里没有「" + from.Replace("\n", "⏎") + "」" + (text.IndexOf(from, StringComparison.OrdinalIgnoreCase) >= 0 ? "，只在更长的词里或大小写不同" : "") : "全文里没有像「" + from + "」这样写的");
            if (skipped > 0) left += "；有 " + skipped + " 处不像真的日期，没有动"; if (dates || any) { var more = anyday.Matches(fresh).Cast<Match>().Select(m => m.Value).Where(x => Day(x, to) != null).Distinct().Take(4).ToList(); if (more.Count > 0) left += "；别的写法的日期没有动：" + string.Join("、", more); } if (find == plain) { int inside = Regex.Matches(fresh, Regex.Escape(from)).Count - (to.Contains(from) ? done.Count : 0); if (inside > 0) left += "；还有 " + inside + " 处「" + from + "」是更长的词的一部分，没有动"; }
            return fresh;
        }

        /// <summary>Whether the two examples show the same day.</summary>
        static bool Same(List<Bit> a, List<Bit> b, int y1, int m1, int d1, int y2, int m2, int d2)
        {
            if (a[m1].Value != b[m2].Value || d2 >= 0 && (d1 < 0 || a[d1].Value != b[d2].Value) || y2 >= 0 && (y1 < 0 || a[y1].Value % 100 != b[y2].Value % 100)) return false; return true;
        }
    }
}
