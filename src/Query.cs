using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>One value for every row of a table.</summary>
    sealed class Col6 { public object[] All; public string Name; public bool Days7; }

    /// <summary>A day, and the way it was written.</summary>
    sealed class Day6 { public DateTime At; public string Form; public override string ToString() { return At.ToString(Form, CultureInfo.InvariantCulture); } }

    /// <summary>
    /// Questions about tables and sums over their columns, read sign by sign. Every word has to make sense, otherwise the question is not taken at all: a part that is passed over
    /// would give an answer that looks just like a right one. What a value is, a number, a day or a word, is seen from the value itself.
    /// </summary>
    sealed partial class Sheets
    {
        /// <summary>Not a question this reader understands. Somebody else may.</summary>
        sealed class Odd6 : Exception { public Odd6(string m) : base(m) { } }
        sealed class Tab6 { public Sheet S; }
        sealed class Row6 { public Sheet S; public string[] R; }

        // ---- values

        static readonly Regex day6 = new Regex(@"^(?<y>\d{4})\s*(?<a>[-/.年])\s*(?<m>\d{1,2})\s*(?<b>[-/.月])\s*(?<d>\d{1,2})\s*(?<z>日?)(?:[ T]+(?<h>\d{1,2}):(?<n>\d{2})(?::(?<s>\d{2}))?)?$");
        static Day6 Date6(object o)
        {
            var d = o as Day6; if (d != null) return d; var t = o as string; if (t == null) return null; var m = day6.Match(t.Trim()); if (!m.Success) return null; Func<string, int> n = k => m.Groups[k].Success ? int.Parse(m.Groups[k].Value, CultureInfo.InvariantCulture) : 0; int y = n("y"), mo = n("m"), da = n("d"), h = n("h"), mi = n("n"), se = n("s"); if (y < 1 || mo < 1 || mo > 12 || da < 1 || da > DateTime.DaysInMonth(y, mo) || h > 23 || mi > 59 || se > 59) return null;
            string a = m.Groups["a"].Value, b = m.Groups["b"].Value; bool wide = a == "-" || m.Groups["m"].Value[0] == '0' || m.Groups["d"].Value[0] == '0'; Func<string, string> q = x => x == "/" ? "'/'" : x == "-" || x == "." ? x : "'" + x + "'"; string form = "yyyy" + q(a) + (wide ? "MM" : "M") + q(b) + (wide ? "dd" : "d") + (m.Groups["z"].Length > 0 ? "'日'" : ""); if (m.Groups["h"].Success) form += m.Groups["s"].Success ? " HH:mm:ss" : " HH:mm"; return new Day6 { At = new DateTime(y, mo, da, h, mi, se), Form = form };
        }
        static bool None6(object o) { var s = o as string; return o == null || s != null && s.Trim().Length == 0; }
        /// <summary>A number, an amount with a unit, or a share. Nothing else is one: 第 3 章 is a title.</summary>
        static bool Num6(object o, out decimal v)
        {
            v = 0; if (o is decimal) { v = (decimal)o; return true; } if (o is Span9) { v = Worth9((Span9)o); return true; } if (o is bool) { v = (bool)o ? 1 : 0; return true; } var s = o as string; if (s == null) return false; s = s.Trim(); if (s.Length == 0 || blank.IsMatch(s)) return false; if (Number(s, out v)) return true; string gap, unit; int kind; if (!Measure(s, out v, out gap, out unit)) return false; decimal by = Scale(unit, out kind); if (kind != 3) v *= by; return true;
        }
        /// <summary>For sums the one figure in 18000 元/月 is good enough.</summary>
        static bool Fig6(object o, out decimal v) { if (Num6(o, out v)) return true; var s = o as string; if (s == null || Date6(o) != null) return false; string f = Figure(s); return f != s && Number(f, out v); }
        static string Text6(object o)
        {
            if (o == null) return ""; if (o is decimal) return Show((decimal)o); if (o is Span9) return Show(Worth9((Span9)o)); if (o is bool) return (bool)o ? "是" : "否"; var l = o as List<object>; if (l != null) return string.Join("⏎", l.Select(Text6)); var r = o as Row6; if (r != null) return string.Join(",", r.R); return o.ToString();
        }
        static bool True6(object o) { if (o == null) return false; if (o is bool) return (bool)o; decimal v; if (Num6(o, out v)) return v != 0; string s = Text6(o).Trim(); return s.Length > 0 && !Regex.IsMatch(s, "^(?:否|false|no|不是|没有)$", RegexOptions.IgnoreCase); }

        // ---- units

        static readonly Dictionary<string, KeyValuePair<string, decimal>> kin6 = "时:毫秒=0.001,ms=0.001,秒=1,秒钟=1,s=1,sec=1,secs=1,second=1,seconds=1,分=60,分钟=60,min=60,mins=60,minute=60,minutes=60,小时=3600,个小时=3600,时=3600,h=3600,hr=3600,hrs=3600,hour=3600,hours=3600,天=86400,日=86400,day=86400,days=86400,周=604800,星期=604800,week=604800,weeks=604800;重:毫克=0.001,mg=0.001,克=1,g=1,两=50,斤=500,公斤=1000,千克=1000,kg=1000,吨=1000000,t=1000000;长:毫米=1,mm=1,厘米=10,cm=10,分米=100,dm=100,米=1000,m=1000,千米=1000000,公里=1000000,km=1000000;容:毫升=1,ml=1,升=1000,l=1000"
            .Split(';').SelectMany(f => f.Substring(2).Split(',').Select(x => new { K = f.Substring(0, 1), U = x.Split('=') })).ToDictionary(x => x.U[0], x => new KeyValuePair<string, decimal>(x.K, decimal.Parse(x.U[1], CultureInfo.InvariantCulture)), StringComparer.OrdinalIgnoreCase);
        /// <summary>The figure as it is written, and its unit: 45 and 分钟. An empty unit for a bare number, null for what is no amount. kind: see Scale.</summary>
        static string Unit6(object o, out decimal v, out int kind)
        {
            v = 0; kind = 0; if (o is decimal) { v = (decimal)o; return ""; } var s = o as string; if (s == null) return null; s = s.Trim(); if (s.Length == 0 || blank.IsMatch(s)) return null; string gap, unit; if (Number(s, out v)) return ""; if (!Measure(s, out v, out gap, out unit)) return null; Scale(unit, out kind); return unit;
        }
        /// <summary>30 分钟 and 2 小时 in one column: the figures alone say nothing. Fine as long as one can be turned into the other, and nothing without a unit is laid against them.</summary>
        static void Even6(object column, object other, string so)
        {
            var c = column as Col6; if (c == null) return; decimal v; int k; var u = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); bool sizes = false; foreach (var x in c.All) { string n = Unit6(x, out v, out k); if (n == null || k != 3 && k != 1) continue; sizes |= k == 1; if (!u.ContainsKey(n)) u[n] = Text6(x).Trim(); } if (u.Count < 2) return; bool same = sizes || u.Keys.All(kin6.ContainsKey) && u.Keys.Select(n => kin6[n].Key).Distinct().Count() == 1;
            var with = other as Col6 != null ? ((Col6)other).All.FirstOrDefault(x => !None6(x)) : other; string bare = other == null ? "?" : Unit6(with, out v, out k); if (same && bare != "") return; throw new Miss("「" + c.Name + "」这一列" + so + "，里面有「" + string.Join("」、「", u.Values.Take(3)) + "」这样不同的单位" + (same ? "，要比的数后面写上单位" : ""));
        }
        /// <summary>Amounts of one kind in different units, all in the one that is used most.</summary>
        static List<object> Alike6(List<object> l, out string unit)
        {
            unit = null; decimal v; int k; var u = l.Select(x => Unit6(x, out v, out k)).ToList(); var names = u.Where(x => x != null && x.Length > 0).GroupBy(x => x, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).Select(g => g.Key).ToList(); if (names.Count < 2 || u.Any(x => x == null || x.Length == 0) || !names.All(kin6.ContainsKey)) return l; string to = names[0]; unit = to; return l.Select((x, i) => { Unit6(x, out v, out k); return (object)(v * kin6[u[i]].Value / kin6[to].Value); }).ToList();
        }

        /// <summary>Which of two comes first. Null when they cannot be compared.</summary>
        static int? Cmp6(object a, object b)
        {
            if (None6(a) || None6(b)) return null; if (a is Span9 || b is Span9) { Span9 p9 = At9(a), q9 = At9(b); if (p9 != null && q9 != null) return p9.H.CompareTo(q9.H); } decimal v, w; int ka, kb; string ua = Unit6(a, out v, out ka), ub = Unit6(b, out w, out kb); if (ua != null && ub != null && (ka == 1 || ka == 3 || kb == 1 || kb == 3)) { if (ua.Length == 0 || ub.Length == 0 || string.Equals(ua, ub, StringComparison.OrdinalIgnoreCase)) return v.CompareTo(w); if (ka == 3 && kb == 3) { KeyValuePair<string, decimal> p, q; if (kin6.TryGetValue(ua, out p) && kin6.TryGetValue(ub, out q) && p.Key == q.Key) return (v * p.Value).CompareTo(w * q.Value); return null; } if (ka != kb) return null; } if (Num6(a, out v) && Num6(b, out w)) return v.CompareTo(w); if (a is decimal && Fig6(b, out w)) return ((decimal)a).CompareTo(w); if (b is decimal && Fig6(a, out v)) return v.CompareTo((decimal)b); Day6 d = Date6(a), e = Date6(b); if (d != null && e != null) return d.Form.IndexOf(':') < 0 != e.Form.IndexOf(':') < 0 ? d.At.Date.CompareTo(e.At.Date) : d.At.CompareTo(e.At);       /* 2026/12/1 0:10 is not after 2026/12/1, it is that day */
            if (d == null != (e == null)) { decimal year7; var day7 = d ?? e; if (Num6(d == null ? a : b, out year7) && year7 >= 1900 && year7 < 2100 && year7 == Math.Floor(year7)) return d == null ? ((int)year7).CompareTo(day7.At.Year) : day7.At.Year.CompareTo((int)year7); }
            decimal f, t, g, u; string x, y; if (Moment(Text6(a), out f, out t, out x) && Moment(Text6(b), out g, out u, out y) && x == y) return t < g ? -1 : f > u ? 1 : 0; return null;
        }
        static bool Same6(object a, object b)
        {
            if (None6(a) || None6(b)) return None6(a) && None6(b); int? c = Cmp6(a, b); if (c != null) return c == 0; return string.Equals(Text6(a).Trim(), Text6(b).Trim(), StringComparison.OrdinalIgnoreCase);
        }

        static object Each6(Func<object[], object> f, params object[] a)
        {
            int n = -1; string name = null; foreach (var x in a) { var c = x as Col6; if (c == null) continue; if (n >= 0 && c.All.Length != n) throw new Odd6("行数不同"); n = c.All.Length; name = name ?? c.Name; } if (n < 0) return f(a);
            var o = new object[n]; for (int i = 0; i < n; i++) { int k = i; o[i] = f(a.Select(x => { var c = x as Col6; return c == null ? x : c.All[k]; }).ToArray()); } return new Col6 { All = o, Name = name };
        }

        static object Add6(object a, object b)
        {
            object s9 = Sum9(a, b, '+'); if (s9 != null) return s9; decimal v, w; if (Num6(a, out v) && Num6(b, out w)) return v + w; Day6 d = Date6(a); if (d != null && Fig6(b, out w)) return new Day6 { At = d.At.AddDays((double)w), Form = d.Form }; d = Date6(b); if (d != null && Fig6(a, out v)) return new Day6 { At = d.At.AddDays((double)v), Form = d.Form };
            if (None6(a) && (None6(b) || Num6(b, out w)) || None6(b) && Num6(a, out v)) return null; return Text6(a) + Text6(b);
        }
        static object Sub6(object a, object b)
        {
            object s9 = Sum9(a, b, '-'); if (s9 != null) return s9; Day6 d = Date6(a), e = Date6(b); decimal v, w; if (d != null && e != null) return Math.Round((decimal)(d.At - e.At).TotalDays, 6); if (d != null && Fig6(b, out w)) return new Day6 { At = d.At.AddDays(-(double)w), Form = d.Form }; if (Fig6(a, out v) && Fig6(b, out w)) return v - w; return null;
        }
        static object Mul6(object a, object b, char how)
        {
            object s9 = how == '*' || how == '/' ? Sum9(a, b, how) : null; if (s9 != null) return s9; decimal v, w; if (!Fig6(a, out v) || !Fig6(b, out w)) return null; if (how != '*' && w == 0) return null; try { switch (how) { case '*': return v * w; case '/': return v / w; case '\\': return Math.Floor(v / w); case '^': return (decimal)Math.Pow((double)v, (double)w); default: return v - w * Math.Floor(v / w); } } catch (OverflowException) { return null; }
        }

        static readonly Regex sums6 = new Regex("^(?:sum|total|avg|average|mean|max|min|count|counta|median|求和|合计|总和|平均值?|最大值?|最小值?|计数|个数)$", RegexOptions.IgnoreCase);
        static object Whole6(string how, IEnumerable<object> cells)
        {
            var l = cells.Where(x => !None6(x)).ToList(); how = how.ToLowerInvariant(); if (Regex.IsMatch(how, "^(?:count|计数|个数)")) return (decimal)l.Count; if (l.Count == 0) return null; decimal v; Even6(new Col6 { Name = "它", All = l.ToArray() }, null, "比不了大小"); if (Regex.IsMatch(how, "^(?:max|min|最)")) { bool up = how.StartsWith("max", StringComparison.Ordinal) || how.StartsWith("最大", StringComparison.Ordinal); object best = l[0]; foreach (var x in l.Skip(1)) { int? c = Cmp6(x, best); if (c == null) return null; if (up ? c > 0 : c < 0) best = x; } int k1; string u1 = Unit6(best, out v, out k1); if (k1 == 3 && l.Any(x => { decimal z; int k2; return !string.Equals(Unit6(x, out z, out k2) ?? u1, u1, StringComparison.OrdinalIgnoreCase); })) return best; return Num6(best, out v) && !(best is string && Text6(best).IndexOfAny("%:：".ToCharArray()) >= 0) ? (object)v : best; }
            string in6; l = Alike6(l, out in6); var n = new List<decimal>(); foreach (var x in l) { if (!Fig6(x, out v)) throw new Miss("「" + Scene.Cut(Text6(x), 40) + "」不是数字，不能相加"); n.Add(v); } if (in6 != null && Regex.IsMatch(how, "^(?:sum|total|avg|average|mean|求和|合计|总和|平均)")) return Show(Math.Round(how[0] == 'a' || how[0] == 'm' || how[0] == '平' ? n.Sum() / n.Count : n.Sum(), 6)) + " " + in6; if (Regex.IsMatch(how, "^(?:sum|total|求和|合计|总和)")) return n.Sum(); if (how == "median") { n.Sort(); return n.Count % 2 == 1 ? n[n.Count / 2] : (n[n.Count / 2 - 1] + n[n.Count / 2]) / 2; } return n.Sum() / n.Count;
        }

        // ---- columns

        static readonly Regex counts6 = new Regex("^(?:人数|次数|份数|个数|数量|条数|行数|件数|张数|本数|首数|篇数|场数|天数|总数|计数|数目|count|cnt|num|total|n)$", RegexOptions.IgnoreCase);
        static string Head6(Sheet s, string col, bool loose)
        {
            col = col.Trim().Trim('「', '」', '[', ']', '"', '`', '\''); if (col.Length == 0) return null; string hit = s.Head.FirstOrDefault(h => string.Equals(h, col, StringComparison.OrdinalIgnoreCase)); if (hit != null) return hit; if (s.Also != null && s.Also.TryGetValue(col, out hit)) return hit; if (s.Counted != null && counts6.IsMatch(col)) return s.Counted; if (!loose) return null; if (Hidden6(s, col) != null) return null; return Nearest(s.Head, col);
        }
        static string Stem6(string f) { int dot = f.LastIndexOf('.'); return dot > 0 && f.Length - dot <= 6 ? f.Substring(0, dot) : f; }
        /// <summary>What a table does not say itself and what follows from it: the month of its days, the first letter of its words, the ending of its files.</summary>
        static object[] Hidden6(Sheet s, string col)
        {
            Func<string, int> at = p => Array.FindIndex(s.Head, h => Regex.IsMatch(h, "^(?:" + p + ")$", RegexOptions.IgnoreCase)); if (Regex.IsMatch(col, "^(?:扩展名|后缀名?|ext|extension)$", RegexOptions.IgnoreCase)) { int f = at("名称|文件名|文件|name"); return f < 0 ? null : s.Rows.Select(r => { string x = r[f], b = Stem6(x); return (object)(b.Length < x.Length ? x.Substring(b.Length + 1) : ""); }).ToArray(); }
            if (Regex.IsMatch(col, "^(?:名次|排名|rank|排位)$", RegexOptions.IgnoreCase) && s.Ranked != null && s.Head.Contains(s.Ranked)) { int k = Array.IndexOf(s.Head, s.Ranked); var v = s.Rows.Select(r => (object)r[k]).ToList(); return v.Select(x => None6(x) ? null : (object)(decimal)(1 + v.Count(y => { int? c = Cmp6(y, x); return c != null && (s.Fell ? c > 0 : c < 0); }))).ToArray(); }
            if (Regex.IsMatch(col, "^(?:名字|主名|主文件名|文件主名|stem|basename)$", RegexOptions.IgnoreCase)) { int f = at("名称|文件名|文件"); return f < 0 ? null : s.Rows.Select(r => (object)Stem6(r[f])).ToArray(); } if (Regex.IsMatch(col, "^(?:序号|行号|编号|row_?number|index)$", RegexOptions.IgnoreCase) || s.Nth7 != null && Regex.IsMatch(col, "^第?几?段$")) return s.Nth7 != null && s.Nth7.Count == s.Rows.Count ? s.Nth7.Select(i => (object)(decimal)i).ToArray() : Enumerable.Range(1, s.Rows.Count).Select(i => (object)(decimal)i).ToArray(); if (s.List || s.Head.Length == 1) { var of7 = Lined7(s, col); if (of7 != null) return of7; }
            if (Regex.IsMatch(col, "^(?:首字母|首字|第一个字母?|initial)$", RegexOptions.IgnoreCase)) { var text = Enumerable.Range(0, s.Head.Length).Where(i => { decimal v; return s.Rows.All(r => !Num6(r[i], out v) && Date6(r[i]) == null); }).ToList(); return text.Count == 0 ? null : s.Rows.Select(r => { string x = r[text[0]].Trim(); return (object)(x.Length == 0 ? "" : x.Substring(0, 1)); }).ToArray(); }
            var span = Regex.Match(col, "^(?<k>年份?|月份?|季度|星期几?|周几|year|month|quarter|weekday)$", RegexOptions.IgnoreCase); if (span.Success) { var days = Enumerable.Range(0, s.Head.Length).Where(i => s.Rows.Any(r => r[i].Trim().Length > 0) && s.Rows.All(r => r[i].Trim().Length == 0 || Date6(r[i]) != null)).ToList(); return days.Count != 1 ? null : s.Rows.Select(r => (object)(Span(r[days[0]], span.Groups["k"].Value) ?? "")).ToArray(); } return null;
        }
        /// <summary>8,000.00 元 as a number is 8000.00 and not 8000: only what does not belong to the number goes.</summary>
        static object Kept8(object from, object to)
        {
            var a = from as Col6; var b = to as Col6; if (a == null || b == null || a.All.Length != b.All.Length) return to;
            return new Col6 { Name = b.Name, All = a.All.Select((c, i) => { string f = c is string ? Figure((string)c) : null; decimal v; return f != null && b.All[i] is decimal && decimal.TryParse(f, NumberStyles.Any, CultureInfo.InvariantCulture, out v) && v == (decimal)b.All[i] ? (object)f : b.All[i]; }).ToArray() };
        }
        /// <summary>The first ten signs of 2026/9/5 7:05 are its day only when month and day have two figures each.</summary>
        static string Even8(string s) { var m = Regex.Match(s, @"^\s*(\d{4})([-/.])(\d{1,2})\2(\d{1,2})(?=\D|$)"); return !m.Success ? s : m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value.PadLeft(2, '0') + m.Groups[2].Value + m.Groups[4].Value.PadLeft(2, '0') + s.Substring(m.Index + m.Length); }
        static readonly Regex code7 = new Regex(@"(?<![A-Za-z0-9_.\-/\\])(?:[A-Za-z]{1,6}[-_]?\d{2,8}|(?<=(?:代码|错误码|编码|编号|单号|code|err(?:or)?)\s*[:：=#]?\s*)\d{2,8})(?![A-Za-z0-9_])", RegexOptions.IgnoreCase), level7 = new Regex(@"(?<![A-Za-z])(?:ERROR|ERR|WARN(?:ING)?|INFO|DEBUG|TRACE|FATAL|CRITICAL)(?![A-Za-z])|(?<=\[)(?:错误|警告|信息|调试|严重)(?=\])"), hour7 = new Regex(@"(?<![\d:])(\d{1,2}):\d{2}(?::\d{2})?"), day7 = new Regex(@"(?<!\d)\d{4}[-/.]\d{1,2}[-/.]\d{1,2}(?!\d)");
        /// <summary>The lines of a log have no columns, but each has one code, one level, one day: 错误代码 is meant by its name. Null when a good part of the lines has none, or more than one.</summary>
        static object[] Lined7(Sheet s, string col)
        {
            Func<string, string> of; if (Regex.IsMatch(col, "^(?:错误|故障|异常|状态)?(?:代码|编码|码|编号|code)$", RegexOptions.IgnoreCase)) of = l => { var m = code7.Matches(l).Cast<Match>().Select(x => x.Value).Distinct().ToList(); return m.Count == 1 ? m[0] : null; };
            else if (Regex.IsMatch(col, "^(?:日志)?(?:级别|等级|level)$", RegexOptions.IgnoreCase)) of = l => { var m = level7.Match(l); return m.Success ? m.Value : null; }; else if (Regex.IsMatch(col, "^(?:日期|date)$", RegexOptions.IgnoreCase)) of = l => { var m = day7.Match(l); return m.Success ? m.Value : null; }; else if (Regex.IsMatch(col, "^(?:小时|钟点|hour)$", RegexOptions.IgnoreCase)) of = l => { var m = hour7.Match(l); return m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture).ToString("00", CultureInfo.InvariantCulture) : null; }; else return null;
            var v = s.Rows.Select(r => (object)of(r[0])).ToArray(); return v.Length > 0 && v.Count(x => x != null) * 10 >= v.Length * 9 ? v : null;
        }
        static Col6 Cells6(Sheet s, string head) { int c = Array.IndexOf(s.Head, head); return new Col6 { Name = head, All = s.Rows.Select(r => (object)(c < r.Length ? r[c] : "")).ToArray() }; }

        /// <summary>The table of this name. The order of the others stays as it is.</summary>
        Sheet Named6(string of)
        {
            if (itself.IsMatch(of) && !taken.ContainsKey(of)) return all.Count == 0 ? null : Latest1(); if (!taken.ContainsKey(of) && !all.Any(x => x.Called == of)) return null; var keep = all.ToList(); var called = keep.Select(x => x.Called).ToList(); Sheet s; try { s = Fetch(of); } catch (Miss) { s = null; } finally { all.Clear(); all.AddRange(keep); for (int i = 0; i < keep.Count; i++) keep[i].Called = called[i]; Cutter = '\0'; Oddities = 0; } return s;
        }

        // ---- reading

        sealed class Read6
        {
            const RegexOptions Any = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
            static readonly Regex date = new Regex(@"\G\d{4}\s*[-/年.]\s*\d{1,2}\s*[-/月.]\s*\d{1,2}(?!\d)\s*日?(?:[ T]\d{1,2}:\d{2}(?::\d{2})?)?"), number = new Regex(@"\G(?<n>\d{1,3}(?:,\d{3})+(?:\.\d+)?|\d+(?:\.\d+)?|\.\d+)(?:\s*(?<w>[KMGT]i?B|字节|个?小时|分钟|秒钟?|毫秒|周|星期|毫克|千克|公斤|克|斤|两|吨|毫米|厘米|分米|千米|公里|米|毫升|升|kg|mg|g|km|cm|mm|ml|hours?|hrs?|minutes?|mins?|seconds?|secs?)(?![\w\u4e00-\u9fff])|\s*(?<u>千|万|亿)(?![\w\u4e00-\u9fff])|\s*(?<d>天|日|days?)(?![\w\u4e00-\u9fff])|(?<p>\s*%)(?!\s*[\d({（\p{L}]))?", Any), glued = new Regex(@"\G\d[\w.\-]*[\u4e00-\u9fffA-Za-z_][\w.\-]*"),
                quoted = new Regex("\\G(?:\"(?<v>[^\"]*)\"|'(?<v>[^']*)'|“(?<v>[^”]*)”|‘(?<v>[^’]*)’|「(?<v>[^」]*)」)"), brace = new Regex(@"\G\{\s*(?<v>[^{}]{1,60}?)\s*\}"), box = new Regex(@"\G(?:\[(?<v>[^\[\]]{1,40})\]|`(?<v>[^`]{1,40})`)"), call = new Regex(@"\G(?<f>[A-Za-z_][A-Za-z_0-9]*|四舍五入|向上取整|向下取整|取整|求和|合计|平均值?|最大值?|最小值?|计数|个数|字数|长度|左|右|如果|今天)\s*[(（]"),
                named = new Regex(@"\G\s*[.．]\s*(?<f>[A-Za-z_][A-Za-z_0-9]*|[\u4e00-\u9fff]{1,12})(?<o>\s*\()?"), index = new Regex(@"\G\s*\[\s*(?<a>-?\d+)?\s*(?<c>:)?\s*(?<b>-?\d+)?\s*\]"), or = new Regex(@"\G(?:or\b|\|\||或者|或(?!许))", Any), and = new Regex(@"\G(?:and\b|&&|并且|而且|同时|且)", Any), not = new Regex(@"\G(?:not\b|!(?!=)|非(?=\s*[({（])|不满足)", Any),
                cmp = new Regex(@"\G(?<o>>=|<=|<>|!=|==|≠|≥|≤|＝|=(?!>|~)|>|<|大于等于|不小于|不少于|至少|小于等于|不大于|不超过|至多|不等于|不是(?!空)|大于|超过|多于|高于|晚于|小于|少于|不到|低于|早于|等于|是(?!\s*空|否))"), isnull = new Regex(@"\G(?:is\s+(?<n>not\s+)?(?:null|none|empty|blank)\b|(?<n>不)?(?:为空|是空的?)|(?<n>不是)空的?|(?<n>有内容|有值|非空))", Any),
                has = new Regex(@"\G(?<n>not\s+|does\s+not\s+|不|没有?)?(?<o>contains?\b|includes?\b|包含|包括|含有|含|like\b|starts?\s*with\b|begins?\s*with\b|ends?\s*with\b|matches\b|match\b|regexp?\b|=~|~=)", Any), edge = new Regex(@"\G(?<n>不)?以\s*(?:「(?<v>[^」]+)」|[""'“‘](?<v>[^""'”’]+)[""'”’]|(?<v>\S+?))\s*(?<o>开头|开始|结尾|结束)"), within = new Regex(@"\G(?<n>not\s+|不)?(?:in\b|属于|在(?=\s*[({（\[]))", Any), between = new Regex(@"\Gbetween\b", Any), open = new Regex(@"\G[(（]"), close = new Regex(@"\G[)）]"), comma = new Regex(@"\G[,，、；;]"),
                plain = new Regex(@"\G[^\s()（）,，；;&|<>=!{}\[\]""'“”「」]+"), stop = new Regex(@"\G(?:and|or|sort|order|by|on|limit|top|first|last|desc|asc|from|in|where|distinct|select|columns?|group|取|只取|按|前\s*[\d一二三四五六七八九十]|后\s*\d|且|或|并且|或者|而且|降序|升序|排序|为)(?![\w\u4e00-\u9fff])|\G(?:取|只取|只要|前\s*\d|按(?=[^,，]{1,16}(?:降序|升序|倒序|排序|从[大高多新晚小低少旧早])))", Any), follows = new Regex(@"\G(?:不?(?:包含|等于|大于|小于|超过|为空|以)|至少|至多|多于|少于|高于|低于|早于|晚于|不到|是|在|不在|属于|不属于|和|与|及|按|从|列|降序|升序|排序)");
            readonly Sheets o; public readonly Sheet S; readonly string q; int i; bool right; readonly List<string> heads; public readonly HashSet<string> Used = new HashSet<string>();
            public Read6(Sheets own, Sheet s, string text) { o = own; S = s; q = text; heads = s == null ? new List<string>() : s.Head.Concat(s.Also == null ? new string[0] : s.Also.Keys.Where(k => k.Length > 1)).Where(h => h.Trim().Length > 0).OrderByDescending(h => h.Length).ToList(); }
            void Skip() { while (i < q.Length && char.IsWhiteSpace(q[i])) i++; }
            public bool Done { get { Skip(); return i >= q.Length; } }
            public string Left { get { return q.Substring(Math.Min(i, q.Length)); } }
            public Match Take(Regex r) { Skip(); if (i > q.Length) return null; var m = r.Match(q, i); if (!m.Success || m.Index != i || m.Length == 0) return null; i += m.Length; return m; }
            public bool Sees(Regex r) { int was = i; bool yes = Take(r) != null; i = was; return yes; }
            Exception Odd() { return new Odd6("看不懂「" + Scene.Cut(Left.Length > 0 ? Left : q, 60) + "」"); }

            /// <summary>An expression and what its values are to be called.</summary>
            public KeyValuePair<string, object> Item() { Skip(); int from = i; var v = Or(); string said = q.Substring(from, i - from).Trim(); var c = v as Col6; var m = Regex.Match(said, @"^\{\s*(?:[^{}.．]+[.．])?\s*([^{}.．]+?)\s*\}$"); return new KeyValuePair<string, object>(m.Success ? m.Groups[1].Value : c != null && c.Name != null && Regex.Replace(said, @"[「」\[\]`\s]", "").Equals(Regex.Replace(c.Name, @"\s", ""), StringComparison.OrdinalIgnoreCase) ? c.Name : said, v); }

            public object Or() { var a = And(); while (Take(or) != null) { var b = And(); a = Each6(x => True6(x[0]) || True6(x[1]), a, b); } return a; }
            object And() { var a = Not(); while (Take(and) != null) { var b = Not(); a = Each6(x => True6(x[0]) && True6(x[1]), a, b); } return a; }
            object Not() { if (Take(not) != null) { var b = Not(); return Each6(x => !True6(x[0]), b); } return Test(); }

            object Right() { bool was = right; right = true; try { return Cat(); } finally { right = was; } }
            object Test()
            {
                var a = Cat(); for (; ; )
                {
                    Match m; if ((m = Take(isnull)) != null) { bool no = m.Groups["n"].Success; a = Each6(x => None6(x[0]) != no, a); continue; }
                    if ((m = Take(edge)) != null) { string v = m.Groups["v"].Value; bool no = m.Groups["n"].Success, head = m.Groups["o"].Value[0] == '开'; a = Each6(x => (head ? Text6(x[0]).Trim().StartsWith(v, StringComparison.OrdinalIgnoreCase) : Text6(x[0]).Trim().EndsWith(v, StringComparison.OrdinalIgnoreCase)) != no, a); continue; }
                    if (Take(between) != null) { var lo = Right(); if (Take(and) == null) throw Odd(); var hi = Right(); Even6(a, lo, "比不了大小"); a = Each6(x => { int? c = Cmp6(x[0], x[1]), d = Cmp6(x[0], x[2]); return c != null && d != null && c >= 0 && d <= 0; }, a, lo, hi); continue; }
                    if ((m = Take(within)) != null) { bool no = m.Groups["n"].Success; var l = List(); a = Each6(x => l.Any(y => Same6(x[0], y)) != no, a); continue; }
                    if ((m = Take(has)) != null)
                    {
                        bool no = m.Groups["n"].Success; string how = m.Groups["o"].Value.ToLowerInvariant(); var b = Right(); a = Each6(x => { string t = Text6(x[0]), w = Text6(x[1]).Trim(); if (w.Length == 0) return false; const StringComparison any = StringComparison.OrdinalIgnoreCase; bool yes; if (how.StartsWith("start", StringComparison.Ordinal) || how.StartsWith("begin", StringComparison.Ordinal)) yes = t.Trim().StartsWith(w, any); else if (how.StartsWith("end", StringComparison.Ordinal)) yes = t.Trim().EndsWith(w, any); else if (how[0] == 'm' || how[0] == 'r' || how[0] == '=' || how[0] == '~') { try { yes = Regex.IsMatch(t, w, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)); } catch (ArgumentException) { throw new Miss("这个写法不对：" + w); } } else if (how == "like" && w.IndexOfAny(new[] { '%', '*' }) >= 0) yes = Regex.IsMatch(t.Trim(), "^" + Regex.Escape(w).Replace("%", ".*").Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase | RegexOptions.Singleline); else yes = t.IndexOf(w, any) >= 0 || Kind6(t, w); return yes != no; }, a, b); continue;
                    }
                    if ((m = Take(cmp)) == null) return a; string op = m.Groups["o"].Value; Skip(); var top = Regex.Match(q.Substring(i), @"^(?<f>max|min|最大值?|最小值?)(?!\s*[(（\w])", Any); object with; if (top.Success) { var c = a as Col6; if (c == null) throw Odd(); i += top.Length; with = Whole6(top.Groups["f"].Value, c.All); } else with = Right(); int want = "≥>=大于等于不小于不少于至少".Contains(op) && op != ">" && op != "=" && op != "大于" && op != "等于" ? 2 : op == "<=" || op == "≤" || op == "小于等于" || op == "不大于" || op == "不超过" || op == "至多" ? -2 : op == "<>" || op == "!=" || op == "≠" || op == "不等于" || op == "不是" ? 9 : op == ">" || op == "大于" || op == "超过" || op == "多于" || op == "高于" || op == "晚于" ? 1 : op == "<" || op == "小于" || op == "少于" || op == "不到" || op == "低于" || op == "早于" ? -1 : 0;
                    a = Spans7(a, ref with); { var c7 = a as Col6; decimal w7, z7; if (c7 != null && c7.Days7 && (want == 1 || want == 2) && Num6(with, out w7) && w7 > 0 && c7.All.Any(x => x is decimal) && c7.All.All(x => !(x is decimal) || (decimal)x <= 0)) { a = new Col6 { Name = c7.Name, Days7 = true, All = c7.All.Select(x => Num6(x, out z7) ? (object)(-z7) : x).ToArray() }; } } var left = a; bool sure = false, some = false; if (want != 0 && want != 9) { Even6(a, with, "比不了大小"); Even6(with, a, "比不了大小"); } a = Each6(x => { if (want == 0) return Same6(x[0], x[1]) || x[1] is string && Kind6(Text6(x[0]), (string)x[1]); if (want == 9) return !(Same6(x[0], x[1]) || x[1] is string && Kind6(Text6(x[0]), (string)x[1])); if (None6(x[0]) || None6(x[1])) return false; some = true; int? c = Cmp6(x[0], x[1]); if (c == null) return false; sure = true; return want == 1 ? c > 0 : want == -1 ? c < 0 : want == 2 ? c >= 0 : c <= 0; }, a, with); if (some && !sure) { var c1 = left as Col6; throw new Miss("「" + (c1 != null ? c1.Name : Text6(left)) + "」和「" + Scene.Cut(Text6(with is Col6 ? ((Col6)with).All.FirstOrDefault() : with), 40) + "」比不了大小"); }
                }
            }
            /// <summary>月份 = 5, and the months of this table read 2026-05: then only the month counts. The same for 季度 = 2 or Q2, and 星期 = 三.</summary>
            static object Spans7(object a, ref object with)
            {
                var c = a as Col6; if (c == null || c.Name == null) return a; string t = with is decimal ? ((decimal)with).ToString(CultureInfo.InvariantCulture) : with as string; if (t == null) return a; t = t.Trim(); Match m; var cells = c.All.Where(x => !None6(x)).Select(Text6).ToList(); if (cells.Count == 0) return a;
                if (Regex.IsMatch(c.Name, "^(?:月份?|month)$", Any) && (m = Regex.Match(t, @"^(\d{1,2})\s*(?:月份?)?$")).Success && cells.All(x => Regex.IsMatch(x, @"^\d{4}-\d{2}$"))) { with = decimal.Parse(m.Groups[1].Value); return new Col6 { Name = c.Name, All = c.All.Select(x => None6(x) ? null : (object)decimal.Parse(Text6(x).Substring(5))).ToArray() }; }
                if (Regex.IsMatch(c.Name, "^(?:季度|quarter)$", Any) && (m = Regex.Match(t, @"^(?:第?\s*([1-4一二三四])\s*(?:季度?)?|Q([1-4]))$", Any)).Success && cells.All(x => Regex.IsMatch(x, @"^\d{4}\D{1,5}[1-4]\D{0,4}$"))) { string n = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value; int at = "一二三四".IndexOf(n[0]); with = at >= 0 ? at + 1m : decimal.Parse(n); return new Col6 { Name = c.Name, All = c.All.Select(x => None6(x) ? null : (object)decimal.Parse(Regex.Match(Text6(x), @"^\d{4}\D{1,5}([1-4])").Groups[1].Value)).ToArray() }; }
                if (Regex.IsMatch(c.Name, "^(?:星期几?|周几|weekday)$", Any) && (m = Regex.Match(t, @"^(?:星期|周|礼拜)?\s*([1-7一二三四五六日天])$")).Success && cells.All(x => Regex.IsMatch(x, "^(?:星期|周)[一二三四五六日天]$"))) { string d = m.Groups[1].Value; int at = "1234567".IndexOf(d[0]); if (at >= 0) d = "一二三四五六日"[at].ToString(); if (d == "天") d = "日"; with = d; return new Col6 { Name = c.Name, All = c.All.Select(x => None6(x) ? null : (object)Text6(x).Substring(Text6(x).Length - 1).Replace("天", "日")).ToArray() }; }
                return a;
            }

            List<object> List()
            {
                Match m = Take(brace); if (m != null) { var l = o.Values(m.Groups["v"].Value); if (l == null) throw Odd(); return l.Select(x => (object)x).ToList(); } if (Take(open) == null && !(i < q.Length && (q[i] == '[' || q[i] == '【'))) throw Odd(); if (q[i] == '[' || q[i] == '【') i++; var o1 = new List<object>(); for (; ; ) { Skip(); if (i >= q.Length) throw Odd(); if (")）]】".IndexOf(q[i]) >= 0) { i++; return o1; } if (Take(comma) != null) continue; var v = Right(); var c = v as Col6; if (c != null) o1.AddRange(c.All); else if (v is List<object>) o1.AddRange((List<object>)v); else o1.Add(v); }
            }

            object Cat() { var a = Sum(); for (; ; ) { Skip(); if (i < q.Length && q[i] == '&' && !(i + 1 < q.Length && q[i + 1] == '&')) { i++; var b = Sum(); a = Each6(x => Text6(x[0]) + Text6(x[1]), a, b); } else return a; } }
            object Sum() { var a = Product(); for (; ; ) { Skip(); char c = i < q.Length ? q[i] : ' '; if (c == '+' || c == '＋') { i++; var b = Product(); if (!(a is string) && !(b is string)) { Even6(a, 1m, "不能直接算"); Even6(b, 1m, "不能直接算"); } a = Each6(x => Add6(x[0], x[1]), a, b); } else if (c == '-' && !(i + 1 < q.Length && q[i + 1] == '>') || c == '−' || c == '－' || c == '–') { i++; var b = Product(); Even6(a, 1m, "不能直接算"); Even6(b, 1m, "不能直接算"); a = Each6(x => Sub6(x[0], x[1]), a, b); } else return a; } }
            object Product()
            {
                var a = Power(); for (; ; )
                {
                    Skip(); char c = i < q.Length ? q[i] : ' '; char how = c == '*' || c == '×' || c == '✕' ? '*' : c == '/' || c == '÷' ? '/' : c == '%' ? '%' : ' '; if (how == ' ') { var w = Regex.Match(Left, @"^(?:(?<m>mod)|(?<d>div))\b", Any); if (!w.Success) return a; how = w.Groups["m"].Success ? '%' : '\\'; i += w.Length; } else { i++; if (how == '/' && i < q.Length && q[i] == '/') { i++; how = '\\'; } }
                    var b = Power(); Even6(a, 1m, "不能直接算"); Even6(b, 1m, "不能直接算"); a = Each6(x => Mul6(x[0], x[1], how), a, b);
                }
            }
            object Power() { var a = Unary(); Skip(); if (i < q.Length && (q[i] == '^' || q[i] == '*' && i + 1 < q.Length && q[i + 1] == '*')) { i += q[i] == '^' ? 1 : 2; var b = Power(); return Each6(x => Mul6(x[0], x[1], '^'), a, b); } return a; }
            object Unary() { Skip(); if (i < q.Length && (q[i] == '-' || q[i] == '−' || q[i] == '－')) { i++; var a = Unary(); return Each6(x => { decimal v; return Fig6(x[0], out v) ? (object)(-v) : null; }, a); } if (i < q.Length && q[i] == '+') { i++; return Unary(); } return Post(); }

            object Post()
            {
                var a = Atom(); for (; ; )
                {
                    if (i >= q.Length) return a; var m = index.Match(q, i); if (m.Success && m.Index == i && (m.Groups["a"].Success || m.Groups["b"].Success)) { i += m.Length; int n = m.Groups["a"].Success ? int.Parse(m.Groups["a"].Value) : 0; if (m.Groups["c"].Success) { int e = m.Groups["b"].Success ? int.Parse(m.Groups["b"].Value) : int.MaxValue; a = Each6(x => Slice(x[0], n, e), a); } else a = At(a, n); continue; }
                    m = named.Match(q, i); if (!m.Success || m.Index != i) return a; string f = m.Groups["f"].Value; i += m.Length; if (m.Groups["o"].Success) { var args = Args(); args.Insert(0, a); a = Call(f, args, true); continue; }
                    var t = a as Tab6; if (t != null) { a = Field(t.S, f); continue; } var r = a as Row6; if (r != null) { string h = Head6(r.S, f, true); if (h == null) throw Odd(); a = r.R[Array.IndexOf(r.S.Head, h)]; continue; } if (Regex.IsMatch(f, "^(?:str|dt|values?|iloc|loc|列)$", Any)) continue; var n9 = Call(f, new List<object> { a }, true); a = Regex.IsMatch(f, "^(?:数字|数值|number|num)$", Any) ? Kept8(a, n9) : n9;
                }
            }
            static object Slice(object x, int from, int to) { var l = x as List<object>; if (l != null) { int n = l.Count, a = from < 0 ? Math.Max(0, n + from) : Math.Min(from, n), b = to < 0 ? n + to : Math.Min(to, n); return l.Skip(a).Take(Math.Max(0, b - a)).ToList(); } string s = Text6(x); { int n = s.Length, a = from < 0 ? Math.Max(0, n + from) : Math.Min(from, n), b = to < 0 ? n + to : Math.Min(to, n); return b > a ? s.Substring(a, b - a) : ""; } }
            object At(object a, int n)
            {
                var t = a as Tab6; if (t != null) { int k = n < 0 ? t.S.Rows.Count + n : n; if (k < 0 || k >= t.S.Rows.Count) throw new Miss("没有第 " + (n + 1) + " 行，一共 " + t.S.Rows.Count + " 行"); return new Row6 { S = t.S, R = t.S.Rows[k] }; }
                var c = a as Col6; if (c != null && !c.All.Any(x => x is List<object>)) { int k = n < 0 ? c.All.Length + n : n; if (k < 0 || k >= c.All.Length) throw new Miss("没有第 " + (n + 1) + " 个，一共 " + c.All.Length + " 个"); return c.All[k]; }
                return Each6(x => { var l = x[0] as List<object>; if (l != null) { int k = n < 0 ? l.Count + n : n; return k < 0 || k >= l.Count ? null : l[k]; } string s = Text6(x[0]); int j = n < 0 ? s.Length + n : n; return j < 0 || j >= s.Length ? "" : s.Substring(j, 1); }, a);
            }
            object Field(Sheet s, string f)
            {
                string h = Head6(s, f, true); var hid = h == null ? Hidden6(s, f) : null; if (h == null && hid == null) { if (Regex.IsMatch(f, "^(?:count|length|len|size|行数|条数|个数|数量|总数)$", Any)) return (decimal)Count9(s); if (s.List || s.Head.Length == 1) { var c8 = Cells6(s, s.Head[0]); var n8 = Call(f, new List<object> { c8 }, true); return Regex.IsMatch(f, "^(?:数字|数值|number|num)$", Any) ? Kept8(c8, n8) : n8; } throw new Miss("「" + (s.Called ?? s.From) + "」里没有「" + f + "」这一列，有：" + string.Join("、", s.Head)); } var c = h != null ? Cells6(s, h) : new Col6 { Name = f, All = hid }; return Own(s, c);
            }
            object Own(Sheet s, Col6 c)
            {
                if (S == null || s == S || S.Rows.Count == s.Rows.Count && S.Rows.Zip(s.Rows, (a, b) => a[0] == b[0]).All(x => x)) { Used.Add(c.Name); return c; } if (c.All.Length == 1) return c.All[0]; return new Col6 { Name = c.Name, All = c.All };
            }

            object Ref(string c)
            {
                c = c.Trim('「', '」', '"', ' '); Dictionary<string, string> held; bool own = o.taken.TryGetValue(c, out held); string v = own ? held[""] : null;
                if (S != null) { string h = S.Head.FirstOrDefault(x => string.Equals(x, c, StringComparison.OrdinalIgnoreCase)); if (h != null && !(own && S.Rows.Count > 1 && v.IndexOf('⏎') < 0 && v.IndexOf('、') < 0)) { Used.Add(h); return Cells6(S, h); } if (c == S.Called || S.Aim == c || Regex.IsMatch(c, "^(?:行|line|row|当前行|整行|段落?)$", Any) && !own) return S.List || S.Head.Length == 1 ? (object)Cells6(S, S.Head[0]) : new Tab6 { S = S }; }
                if (own) { var t = v.IndexOf('⏎') < 0 && held.Count < 2 ? null : o.Named6(c); if (t != null) return t.List || t.Head.Length == 1 ? Own(t, Cells6(t, t.Head[0])) : new Tab6 { S = t }; if (o.manifold.Contains(c)) v = o.Fill("{" + c + "}"); return v; }
                if (o.all.Any(x => x.Called == c)) { var t = o.Named6(c); return t.List || t.Head.Length == 1 ? Own(t, Cells6(t, t.Head[0])) : new Tab6 { S = t }; } var m = Regex.Match(c, @"^(?<of>[^.．\[\]]{1,24}?)\s*\[\s*(?<n>-?\d+)\s*\]\s*[.．]\s*(?<c>.+)$"); if (m.Success) { var t = Of(m.Groups["of"].Value); if (t == null) throw Odd(); return At(Field(t, m.Groups["c"].Value), int.Parse(m.Groups["n"].Value)); }
                m = Regex.Match(c, @"^(?<c>.+?)\s*\[\s*(?<n>-?\d+)\s*\]$"); if (m.Success) return At(Ref(m.Groups["c"].Value), int.Parse(m.Groups["n"].Value)); m = Regex.Match(c, @"^(?<of>[^.．]{1,24}?)\s*[.．]\s*(?<c>.+?)(?<n>[.．](?:数字|数值|number|num))?$"); if (m.Success) { var t = Of(m.Groups["of"].Value); if (t != null) { var x = Field(t, m.Groups["c"].Value); return m.Groups["n"].Success ? Kept8(x, Call("数字", new List<object> { x }, true)) : x; } if (o.taken.ContainsKey(m.Groups["of"].Value.Trim())) return o.Fill("{" + c + "}").Trim(); }
                if (S != null) { string h = Head6(S, c, false); if (h != null) { Used.Add(h); return Cells6(S, h); } var hid = Hidden6(S, c); if (hid != null) return new Col6 { Name = c, All = hid }; } if (itself.IsMatch(c)) { if (S != null && S == o.Latest1()) return new Tab6 { S = S }; string got; if (o.Got.TryGetValue("", out got)) return got; } throw Odd();
            }
            Sheet Of(string name) { name = name.Trim(); return S != null && (S.Called == name || S.Aim == name) ? S : o.Named6(name); }

            List<object> Args() { var l = new List<object>(); bool was = right; right = false; try { for (; ; ) { Skip(); if (Take(close) != null) return l; if (l.Count > 0 && Take(comma) == null) throw Odd(); if (Take(close) != null) return l; l.Add(Loose()); } } finally { right = was; } }
            /// <summary>An argument may be a word without quotes: days, YYYY-MM-DD.</summary>
            object Loose() { int was = i; try { return Or(); } catch (Odd6) { i = was; Skip(); var m = Regex.Match(Left, @"^[A-Za-z\-/:年月日 ]{1,20}(?=\s*[,，)）])"); if (!m.Success) throw; i += m.Length; return m.Value.Trim(); } }

            object Atom()
            {
                Skip(); if (i >= q.Length) throw Odd(); Match m; if ((m = Take(date)) != null) return m.Value.Trim(); string near = null; foreach (var h in heads) if (string.Compare(q, i, h, 0, h.Length, StringComparison.OrdinalIgnoreCase) == 0 && Ends(h, i + h.Length)) { near = h; break; }
                if (near != null && !(right && !char.IsLetter(near[0]))) { i += near.Length; string real = Head6(S, near, false); Used.Add(real); return Cells6(S, real); }
                if (right && (m = Take(glued)) != null) { if (number.Match(m.Value).Length == m.Length) i -= m.Length; else return m.Value; } if ((m = Take(number)) != null) { decimal v = decimal.Parse(m.Groups["n"].Value.Replace(",", ""), CultureInfo.InvariantCulture); int kind; if (m.Groups["w"].Success) return Show(v) + " " + m.Groups["w"].Value; if (m.Groups["u"].Success) v *= Scale(m.Groups["u"].Value, out kind); return m.Groups["p"].Success ? v / 100 : v; }
                if ((m = Take(quoted)) != null) { string v = m.Groups["v"].Value.Replace("\\n", "⏎").Replace("\\t", "\t").Replace("\\\\", "\\"); if (!right && heads.Any(h => h == v)) { string real = Head6(S, v, false); Used.Add(real); return Cells6(S, real); } return Regex.IsMatch(v, @"\{[^{}]{1,40}\}") ? Woven(v) : v; } if (Take(open) != null) { bool was = right; right = false; object v; try { v = Or(); } finally { right = was; } if (Take(close) == null) throw Odd(); return v; }
                if ((m = Take(brace)) != null) return Ref(m.Groups["v"].Value); if ((m = Take(call)) != null) return Call(m.Groups["f"].Value, Args(), false); if ((m = Take(box)) != null) { string real = S == null ? null : Head6(S, m.Groups["v"].Value, true); if (real == null) throw Odd(); Used.Add(real); return Cells6(S, real); }
                m = Regex.Match(Left, @"^(?<w>true|false|null|none|today|now|今天|现在)(?![\w\u4e00-\u9fff(（])", Any); if (m.Success) { i += m.Length; switch (m.Groups["w"].Value.ToLowerInvariant()) { case "true": return true; case "false": return false; case "null": case "none": return null; case "now": case "现在": return new Day6 { At = DateTime.Now, Form = "yyyy-MM-dd HH:mm" }; default: return new Day6 { At = DateTime.Today, Form = "yyyy-MM-dd" }; } }
                if (!right) { m = Regex.Match(Left, @"^[\u4e00-\u9fff]{1,8}(?![\w\u4e00-\u9fff(（])"); var hid = m.Success && S != null ? Hidden6(S, m.Value) : null; if (hid != null) { i += m.Length; return new Col6 { Name = m.Value, All = hid }; } if (m.Success && S != null && S.Counted != null && counts6.IsMatch(m.Value)) { i += m.Length; Used.Add(S.Counted); return Cells6(S, S.Counted); } throw Odd(); }
                var words = new List<string>(); while (!Done && !Sees(stop) && (m = Take(plain)) != null) { words.Add(m.Value); if (i < q.Length && !char.IsWhiteSpace(q[i])) break; } if (words.Count == 0) throw Odd(); return string.Join(" ", words);
            }
            bool Ends(string h, int at) { if (at >= q.Length) return true; char c = q[at], z = h[h.Length - 1]; if (!char.IsLetterOrDigit(c) && c != '_') return true; if (z < 128 && c >= 0x4e00 && char.IsLetterOrDigit(z)) return true; var m = follows.Match(q, at); return m.Success && m.Index == at; }
            /// <summary>"第{组号}组：{名字}": the values stand inside the words.</summary>
            object Woven(string v) { var parts = Regex.Split(v, @"(\{[^{}]{1,40}\})").Where(x => x.Length > 0).Select(x => x[0] == '{' && x[x.Length - 1] == '}' ? Ref(x.Trim('{', '}')) : x).ToArray(); return Each6(x => string.Concat(x.Select(Text6)), parts); }

            static string Str(object x) { return Text6(x); }
            object Call(string name, List<object> a, bool method)
            {
                string f = name.ToLowerInvariant(); int n = a.Count; for (int k = 0; k < n; k++) { var t = a[k] as Tab6; if (t != null) { if (n == 1 && Regex.IsMatch(f, "^(?:count|len|length|size|rows|行数|个数|计数)$")) return (decimal)Count9(t.S); if (t.S.Head.Length != 1) throw Odd(); a[k] = Cells6(t.S, t.S.Head[0]); } }
                Func<int, object> arg = k => k < n ? a[k] : null; Func<object, decimal, decimal> num = (x, or1) => { decimal v; return Fig6(x, out v) ? v : or1; }; Func<Func<object[], object>, object> each = g => Each6(g, a.ToArray()); Func<Func<decimal, object>, object> one = g => Each6(x => { decimal v; return Fig6(x[0], out v) ? g(v) : null; }, a[0]);
                if (n >= 1 && sums6.IsMatch(f)) { if (n == 1) { var c = a[0] as Col6; if (c != null) return Whole6(f, c.All); var l = a[0] as List<object>; if (l != null) return Whole6(f, l); return a[0]; } return each(x => Whole6(f, x)); }
                object t9x = Timed9(f, a); if (t9x != null) return t9x;
                switch (f)
                {
                    case "round": case "四舍五入": { int p = (int)num(arg(1), 0); return one(v => Math.Round(v, Math.Max(0, Math.Min(10, p)), MidpointRounding.AwayFromZero)); }
                    case "ceil": case "ceiling": case "roundup": case "向上取整": return one(v => Math.Ceiling(v)); case "floor": case "rounddown": case "向下取整": case "trunc": return one(v => Math.Floor(v)); case "int": case "取整": case "integer": return one(v => Math.Truncate(v)); case "abs": case "绝对值": return one(v => Math.Abs(v)); case "sqrt": return one(v => v < 0 ? null : (object)(decimal)Math.Sqrt((double)v)); case "mod": return each(x => Mul6(x[0], x[1], '%')); case "pow": case "power": return each(x => Mul6(x[0], x[1], '^'));
                    case "number": case "num": case "value": case "float": case "decimal": case "数字": case "数值": case "数": case "to_number": case "tonumber": return one(v => v);
                    case "len": case "length": case "字数": case "长度": case "size": return each(x => { var l = x[0] as List<object>; return (decimal)(l != null ? l.Count : Str(x[0]).Replace("⏎", "").Length); });
                    case "left": case "左": return each(x => { string s = Even8(Str(x[0])); int k = (int)num(x.Length > 1 ? x[1] : 1m, 1); return s.Substring(0, Math.Max(0, Math.Min(k, s.Length))); }); case "right": case "右": return each(x => { string s = Str(x[0]); int k = (int)num(x.Length > 1 ? x[1] : 1m, 1); return s.Substring(Math.Max(0, s.Length - Math.Max(0, k))); });
                    case "mid": case "substr": case "substring": return each(x => { string s = Even8(Str(x[0])); int from = (int)num(x.Length > 1 ? x[1] : 1m, 1) - 1; if (from < 0) from = 0; if (from >= s.Length) return ""; int k = x.Length > 2 ? (int)num(x[2], s.Length) : s.Length; return s.Substring(from, Math.Max(0, Math.Min(k, s.Length - from))); });
                    case "upper": case "ucase": case "toupper": return each(x => Str(x[0]).ToUpperInvariant()); case "lower": case "lcase": case "tolower": return each(x => Str(x[0]).ToLowerInvariant()); case "trim": case "strip": return each(x => x.Length > 1 ? Str(x[0]).Trim().Trim(Str(x[1]).ToCharArray()) : Str(x[0]).Trim()); case "str": case "string": case "tostring": return each(x => Str(x[0]));
                    case "find": case "indexof": case "instr": case "search": case "charindex": case "position": return each(x => { string s = Str(x[0]), w = Str(x[1]); if (s.Length < w.Length) { var z = s; s = w; w = z; } return (decimal)(s.IndexOf(w, StringComparison.OrdinalIgnoreCase) + 1); });
                    case "replace": case "substitute": return each(x => { string w = Str(x[1]); return w.Length == 0 ? Str(x[0]) : Str(x[0]).Replace(w, x.Length > 2 ? Str(x[2]) : ""); }); case "concat": case "concatenate": case "concat_ws": return each(x => string.Concat(x.Select(Str)));
                    case "split": return each(x => { string s = Str(x[0]), w = x.Length > 1 ? Str(x[1]) : ""; return (w.Length == 0 ? Regex.Split(s.Trim(), @"\s+") : s.Split(new[] { w }, StringSplitOptions.None)).Select(y => (object)y.Trim()).ToList(); });
                    case "join": case "textjoin": { int at = a.FindIndex(x => x is Col6 && !((Col6)x).All.Any(y => y is List<object>) || x is List<object>); string sep = Str(a.FirstOrDefault(x => x is string) ?? "、"); if (at >= 0) return string.Join(sep, (a[at] is Col6 ? ((Col6)a[at]).All : ((List<object>)a[at]).ToArray()).Select(Str)); return each(x => { var l = x.OfType<List<object>>().FirstOrDefault(); return l == null ? null : string.Join(sep, l.Select(Str)); }); }
                    case "contains": case "includes": case "包含": return each(x => Str(x[0]).IndexOf(Str(x[1]), StringComparison.OrdinalIgnoreCase) >= 0); case "startswith": return each(x => Str(x[0]).StartsWith(Str(x[1]), StringComparison.OrdinalIgnoreCase)); case "endswith": return each(x => Str(x[0]).EndsWith(Str(x[1]), StringComparison.OrdinalIgnoreCase)); case "isnull": case "isblank": case "isempty": case "isna": return each(x => None6(x[0]));
                    case "if": case "iif": case "如果": case "when": if (n < 2) throw Odd(); return each(x => True6(x[0]) ? x[1] : x.Length > 2 ? x[2] : null); case "ifs": return each(x => { for (int k = 0; k + 1 < x.Length; k += 2) if (True6(x[k])) return x[k + 1]; return x.Length % 2 == 1 ? x[x.Length - 1] : null; });
                    case "coalesce": case "ifnull": case "iferror": case "ifna": case "nvl": case "fillna": return each(x => x.FirstOrDefault(y => !None6(y)));
                    case "today": case "今天": case "curdate": return new Day6 { At = DateTime.Today, Form = "yyyy-MM-dd" }; case "now": return new Day6 { At = DateTime.Now, Form = "yyyy-MM-dd HH:mm" };
                    case "date": case "to_date": case "todate": case "datetime": case "datevalue": case "parsedate": case "parse_date": case "日期": if (n >= 3) return each(x => { decimal y1, m1, d1; if (!Fig6(x[0], out y1) || !Fig6(x[1], out m1) || !Fig6(x[2], out d1)) return null; try { return new Day6 { At = new DateTime((int)y1, 1, 1).AddMonths((int)m1 - 1).AddDays((double)d1 - 1), Form = "yyyy-MM-dd" }; } catch (ArgumentException) { return null; } }); return each(x => { var d = Date6(x[0]); return d == null ? null : new Day6 { At = d.At, Form = d.Form.Split(' ')[0] }; });
                    case "year": case "年": case "month": case "月": case "day": case "日": case "hour": case "minute": return each(x => { var d = Date6(x[0]); if (d == null) { decimal v; string form; decimal z; if (f == "day" && Num6(x[0], out v)) return v; if (!Moment(Str(x[0]), out v, out z, out form) || form[0] == '时') return null; return f[0] == 'y' || f == "年" ? null : f == "month" || f == "月" ? (object)Math.Floor(v / 100000000m % 100) : Math.Floor(v / 1000000m % 100); } return (decimal)(f == "year" || f == "年" ? d.At.Year : f == "month" || f == "月" ? d.At.Month : f == "day" || f == "日" ? d.At.Day : f == "hour" ? d.At.Hour : d.At.Minute); });
                    case "quarter": case "季度": return each(x => { var d = Date6(x[0]); return d == null ? null : (object)(decimal)((d.At.Month + 2) / 3); }); case "weekday": case "dayofweek": return each(x => { var d = Date6(x[0]); return d == null ? null : (object)(decimal)((int)d.At.DayOfWeek == 0 ? 7 : (int)d.At.DayOfWeek); });
                    case "days": case "totaldays": case "天数": case "total_days": if (n == 1) return each(x => { decimal v; return Fig6(x[0], out v) ? (object)v : null; }); { var d7 = each(x => Sub6(x[0], x[1])); var l7 = d7 as Col6; if (l7 != null) l7.Days7 = true; return d7; }       /* days(修改日期, 今天) > 90: written the wrong way round, every one would be below nought */ case "datediff": case "datedif": case "date_diff": case "days_between": { var two = a.Where(x => x is Col6 || Date6(x) != null).ToList(); if (two.Count != 2) throw Odd(); return Each6(x => { object v = Sub6(x[0], x[1]); return v is decimal ? Math.Abs((decimal)v) : v; }, two[0], two[1]); }
                    case "dateadd": case "adddays": case "date_add": { var d = a.FirstOrDefault(x => x is Col6 && ((Col6)x).All.Any(y => Date6(y) != null) || Date6(x) != null); var by = a.FirstOrDefault(x => x != d && !(x is string && !Regex.IsMatch((string)x, @"^-?\d+$"))); if (d == null || by == null) throw Odd(); return Each6(x => Add6(x[0], x[1]), d, by); } case "edate": case "addmonths": return each(x => { var d = Date6(x[0]); decimal v; return d == null || !Fig6(x[1], out v) ? null : new Day6 { At = d.At.AddMonths((int)v), Form = d.Form }; });
                    case "text": case "format": case "to_char": case "strftime": case "tochar": case "date_format": return each(x => Shaped(x[0], x.Length > 1 ? Str(x[1]) : "")); case "zfill": case "lpad": case "padleft": case "padstart": case "pad": return each(x => Str(x[0]).PadLeft((int)num(x.Length > 1 ? x[1] : 2m, 2), x.Length > 2 && Str(x[2]).Length > 0 ? Str(x[2])[0] : '0'));
                    case "rank": case "排名": { var c = a[0] as Col6; if (c == null) throw Odd(); bool up = n > 1 && Regex.IsMatch(Str(a[1]), "asc|升|^1$", Any); return new Col6 { Name = "名次", All = c.All.Select(x => None6(x) ? null : (object)(decimal)(1 + c.All.Count(y => { int? k = Cmp6(y, x); return k != null && (up ? k < 0 : k > 0); }))).ToArray() }; }
                    case "row_number": case "rownum": case "row": case "rownumber": if (S == null) throw Odd(); return new Col6 { Name = "序号", All = Enumerable.Range(1, S.Rows.Count).Select(k => (object)(decimal)k).ToArray() }; case "cumsum": case "running_sum": { var c = a[0] as Col6; if (c == null) throw Odd(); decimal t = 0; return new Col6 { Name = c.Name, All = c.All.Select(x => { decimal v; if (Fig6(x, out v)) t += v; return (object)t; }).ToArray() }; }
                    case "last": case "first": { var c = a[0] as Col6; if (c != null) return At(c, f == "last" ? -1 : 0); var l = a[0] as List<object>; if (l != null && l.Count > 0) return f == "last" ? l[l.Count - 1] : l[0]; throw Odd(); } case "unique": case "distinct": { var c = a[0] as Col6; if (c == null) throw Odd(); return c.All.GroupBy(Str).Select(g => g.First()).ToList(); }
                    case "扩展名": case "后缀": case "ext": return each(x => { string s = Str(x[0]), b = Stem6(s); return b.Length < s.Length ? s.Substring(b.Length + 1) : ""; }); case "名字": case "stem": case "主名": return each(x => { string s = Str(x[0]); return Stem6(s.Substring(s.LastIndexOf('\\') + 1)); });
                }
                throw Odd();
            }
            /// <summary>text(3, "00") is 03, text(d, "yyyy年M月") is 2026年3月.</summary>
            static object Shaped(object x, string form)
            {
                form = form.Trim(); if (None6(x)) return ""; if (form.Length == 0) return Text6(x); decimal v; if (Regex.IsMatch(form, @"^[^\d#]*[0#][0#,]*(?:\.[0#]+)?%?[^\d#]*$") && Fig6(x, out v)) return v.ToString(form.Contains("%") ? form : form, CultureInfo.InvariantCulture); var m = Regex.Match(form, @"^(?:%|\{:|:)?(?:,)?\.?(\d+)?(?:\.(\d))?[fd]?\}?$"); if (m.Success && Fig6(x, out v)) return m.Groups[2].Success ? v.ToString("F" + m.Groups[2].Value, CultureInfo.InvariantCulture) : form.Contains(".") ? v.ToString("F" + m.Groups[1].Value, CultureInfo.InvariantCulture) : v.ToString("D0", CultureInfo.InvariantCulture);
                var d = Date6(x); if (d == null) throw new Odd6("看不懂「" + form + "」"); string g = Regex.Replace(form, "%Y", "yyyy"); g = g.Replace("%m", "MM").Replace("%d", "dd").Replace("%H", "HH").Replace("%M", "mm").Replace("YYYY", "yyyy").Replace("DD", "dd"); if (!Regex.IsMatch(g, "[yMd]")) { g = g.Replace("m", "M"); } if (Regex.IsMatch(g, "yyyy.*mm") && !g.Contains("MM")) g = g.Replace("mm", "MM"); g = Regex.Replace(g, "[年月日号/]", "'$0'"); return d.At.ToString(g.Length == 1 ? "%" + g : g, CultureInfo.InvariantCulture);
            }
        }

        // ---- a column more

        static readonly Regex naming6 = new Regex(@"^(?<f>.*\S)\s*[，,；;]?\s*(?:记?为|记作|存为|存成|作为|叫做?|得到|->|→|=>|\bas\b)\s*\{\s*(?<n>[^{}]{1,40}?)\s*\}\s*$", RegexOptions.IgnoreCase | RegexOptions.Singleline), refs6 = new Regex(@"\{\s*(?<of>[^{}.．\[\]]{1,24}?)\s*(?:\[[^\]]*\])?\s*(?:[.．]\s*(?<c>[^{}]{1,40}?))?\s*\}");

        /// <summary>The tables a sum can be about: those it names, otherwise the ones in hand, the last one first.</summary>
        List<Sheet> About6(string text)
        {
            var l = new List<Sheet>(); foreach (Match m in refs6.Matches(text)) { string of = m.Groups["of"].Value; if (!m.Groups["c"].Success && taken.ContainsKey(of)) { int rows6 = taken[of][""].Split('⏎').Length; var own6 = rows6 < 2 ? null : all.LastOrDefault(x => x.Called != of && !x.List && x.Rows.Count == rows6 && x.Head.Contains(of)); if (own6 != null) { if (!l.Contains(own6)) l.Add(own6); continue; } } var s = m.Groups["c"].Success || !taken.ContainsKey(of) || taken[of][""].IndexOf('⏎') >= 0 || taken[of].Count > 1 ? Named6(of) : null; if (s != null && !l.Contains(s)) l.Add(s); if (s == null && !m.Groups["c"].Success) { var c = all.LastOrDefault(x => !x.List && x.Head.Contains(of)); if (c != null && !l.Contains(c) && !(taken.ContainsKey(of) && taken[of][""].IndexOf('⏎') < 0 && c.Rows.Count > 1)) l.Add(c); } }
            if (l.Count == 0) { if (all.Count > 0) { var now = Latest1(); if (now != null) l.Add(now); } foreach (var s in Enumerable.Reverse(all)) if (!l.Contains(s)) l.Add(s); } l.Add(null); return l;
        }

        /// <summary>calc in any form a table program knows: one more column when columns go into it, otherwise one value. Null when it is not understood.</summary>
        public string Calc6(string text)
        {
            var nm = naming6.Match(text); string f = (nm.Success ? nm.Groups["f"].Value : text).Trim(), name = nm.Success ? nm.Groups["n"].Value : null; f = Sums.Rounded(f); f = Regex.Replace(f, @"^\s*=\s*", ""); string own = null; if (name != null) { var o5 = Regex.Match(name, @"^([^.．]+)[.．]\s*([^.．]+)$"); if (o5.Success) { own = o5.Groups[1].Value.Trim(); name = o5.Groups[2].Value.Trim(); } } string odd = null, kept9 = null; aim9 = Aim9(name, Goal); f = Whole9x(f, ref kept9); var fixed1 = Regex.Match(f, @"^(?:round|四舍五入)\s*[(（].*[,，]\s*(\d)\s*[)）]$", RegexOptions.IgnoreCase | RegexOptions.Singleline); int digits = fixed1.Success ? int.Parse(fixed1.Groups[1].Value) : -1;
            foreach (var s in About6(f))
            {
                object v; var r = new Read6(this, s, f); try { v = Plain9x(r.Or()); if (!r.Done) { odd = odd ?? "看不懂「" + Scene.Cut(r.Left, 60) + "」"; continue; } } catch (Odd6 e) { odd = odd ?? e.Message; continue; }
                Func<object, string> say = x => digits >= 0 && x is decimal ? ((decimal)x).ToString("F" + digits, CultureInfo.InvariantCulture) : x is decimal ? Show(Math.Round((decimal)x, 8)) : Text6(x); var c = v as Col6; var list = v as List<object>; if (v is Tab6 || v is Row6) continue;
                if (c == null || s == null) { if (c != null) list = c.All.ToList(); if (list != null) { string l = string.Join("⏎", list.Select(say)); Keep(l); if (name != null) Name(own != null ? own + "." + name : name, l); return "有 " + list.Count + " 个：" + Scene.Cut(l.Replace("⏎", "；"), 400) + (name != null ? "。一行一个，叫 {" + name + "}" : ""); } if (None6(v) && !(v is string)) throw new Miss("「" + f + "」算不出来，里面有空的或者不是数字"); string one = say(v); Keep(one); if (name != null) Alias(own != null ? own + "." + name : name); return "等于 " + one + (name != null ? "，叫 {" + name + "}" : ""); }
                if (s.There != 0) throw new Miss(Size(s) + "，没读完，加不了列"); if (c.All.Length != s.Rows.Count) continue; if (c.All.All(None6) && s.Rows.Count > 0) throw new Miss("「" + f + "」一行也算不出来：里面的格子不是数字，也不是日期。第一行是 " + string.Join(" | ", s.Rows[0])); return Put6(s, own, name ?? "算出来的", c.All.Select(say).ToArray(), f) + (kept9 != null ? "。" + kept9 : "");
            }
            if (odd != null) why6 = odd; return null;
        }
        string why6;       // where the reading stopped

        static readonly Regex rich6 = new Regex(@"&|//|\[\s*-?\d+\s*\]|\*\*|\b(?!round\b)[A-Za-z_]{2,}\s*\(|[""“”]|\bmod\b|(?:如果|向上取整|向下取整|取整|求和|合计|最大值?|最小值?|平均值?)\s*[(（]", RegexOptions.IgnoreCase);
        /// <summary>A sum with functions, words or single cells in it.</summary>
        public static bool Rich6(string text) { return text != null && text.IndexOf('{') >= 0 && rich6.IsMatch(text); }

        Sheet made6;       // the table the last question made
        /// <summary>The answer gets a name. The name stands for this answer alone from now on, and what is known about its columns stays with it.</summary>
        public void Call6(string name, string query)
        {
            var one = made6; made6 = null; Call(name, query); foreach (var x in all) if (x.Called == name && x != one) x.Called = null; if (one == null) return; one.Called = name; if (!all.Contains(one)) all.Insert(0, one);
        }

        static readonly Regex col6 = new Regex(@"\{\s*(?<of>[^{}.．\[\]]{1,24}?)\s*[.．]\s*(?<c>[^{}]{1,40}?)(?<n>\s*[.．]\s*(?:数字|数值|数|number|num))?\s*\}");
        /// <summary>{丙.月租_2} is {丙.2026} by now: a column that had to get another name still answers to the ones it might have had.</summary>
        public string Real6(string s)
        {
            if (s == null || s.IndexOf('{') < 0 || !all.Any(x => x.Also != null || x.Counted != null)) return s; return col6.Replace(s, m => { var t = all.LastOrDefault(x => x.Called == m.Groups["of"].Value && (x.Also != null || x.Counted != null)); string c = m.Groups["c"].Value; if (t == null || t.Head.Contains(c)) return m.Value; string h = Head6(t, c, false); return h == null || h == c ? m.Value : "{" + m.Groups["of"].Value + "." + h + m.Groups["n"].Value + "}"; });
        }

        /// <summary>The table with one more column, in the place of the old one and under its name.</summary>
        string Put6(Sheet s, string own, string name, string[] cells, string how)
        {
            int at = Array.FindIndex(s.Head, h => string.Equals(h, name, StringComparison.OrdinalIgnoreCase)); bool fresh = at < 0; if (fresh) at = s.Head.Length; string of = s.Called ?? own; var top = s.Top != null && s.Top.Length == s.Head.Length ? s.Top : null;
            var made = new Sheet { From = s.From, Cut = s.Cut, Odd = s.Odd, Joined = true, Grouped = s.Grouped, Unnamed = s.Unnamed, Counted = s.Counted, Also = s.Also, Aim = s.Aim, Called = of, Head = fresh ? s.Head.Concat(new[] { name }).ToArray() : s.Head, Top = top == null ? null : fresh ? top.Concat(new[] { name }).ToArray() : top }; if (s.List) made.Head = new[] { s.Head[0], name }; for (int i = 0; i < s.Rows.Count; i++) { var r = fresh ? s.Rows[i].Concat(new[] { "" }).ToArray() : s.Rows[i].ToArray(); r[at] = Clean(cells[i]); made.Rows.Add(r); }
            all.Remove(s); foreach (var x in all) if (of != null && x.Called == of) x.Called = null; all.Add(made); chosen = null; chosenAs = null; just = false; sorted1 = null; var t = Table(made); Keep(made, t, t.Select("", "[" + Nr + "]"), string.Join("⏎", cells)); if (of != null) { var whole = new Dictionary<string, string>(Got); whole[""] = written; taken[of] = whole; manifold.Remove(of); shaped.Remove(of); } if (!taken.ContainsKey(name) || !all.Any(x => x.Called == name)) { taken[name] = new Dictionary<string, string> { { "", string.Join("⏎", cells) } }; manifold.Remove(name); }
            int none = cells.Count(x => x.Length == 0); return (fresh ? "加了一列" : "填好了") + "「" + name + "」= " + Scene.Cut(how, 120) + (none > 0 ? "，有 " + none + " 行算不出来，空着" : "") + "，共 " + made.Rows.Count + " 行：" + string.Join("；", made.Rows.Take(15).Select(r => string.Join(" | ", r))) + (made.Rows.Count > 15 ? "；……" : "") + "。整张写出来是 type " + (of != null ? "{" + of + "}" : "{表格}") + "，这一列单独叫 {" + name + "}";
        }

        // ---- questions

        sealed class Want6
        {
            public string Verb = "", WhatName, Ranked; public object[] Where; public object What; public bool Once, Tail, Fell; public int Most; public bool? Down; public readonly List<KeyValuePair<string, object[]>> By = new List<KeyValuePair<string, object[]>>(), Take = new List<KeyValuePair<string, object[]>>(); public readonly List<KeyValuePair<object[], bool>> Sort = new List<KeyValuePair<object[], bool>>(); public readonly List<object[]> OnceBy = new List<object[]>();
        }
        const RegexOptions Any6 = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        static readonly Regex split6 = new Regex(@"^\s*(?:split|cut|拆分|切分|切开|拆开|分割)\s*(?:把|将)?\s*\{\s*(?<of>[^{}]{1,24}?)\s*\}\s*(?:里面?|中)?\s*(?:by|at|on|按照?|在|用|从)\s*(?:每一?[个行])?\s*[「“""']?(?<how>[^「」“”""]{1,24}?)[」”""']?\s*(?:分开|切开|拆开|分割|拆分)?\s*$", Any6), verb6 = new Regex(@"^\s*(?<v>rows|list|select|sort|count|sum|avg|average|mean|max|min|median|unique|distinct|dedupe?|top)\b", Any6), from6 = new Regex(@"(?:(?<=^|\s)(?:from|in|of|on|从|对|在)\s*)?\{\s*(?<of>[^{}.．\[\]]{1,24}?)\s*\}(?:\s*(?:里面?|中))?(?=\s|$|[,，])", Any6),
            where6 = new Regex(@"\G(?:where\b|条件[是为]?|其中|满足|if\b|when\b)", Any6), by6 = new Regex(@"\G(?:group(?:ed)?\s+by\b|by\b|per\b|按照?|每个|每种)", Any6), sort6 = new Regex(@"\G(?:(?:sort(?:ed)?|order(?:ed)?)(?:\s+by)?\b|排序|(?:按照?|以)(?=[^,，]*?(?:降序|升序|倒序|排序|从[大高多新晚小低少旧早]|\bdesc\b|\basc\b)))", Any6), down6 = new Regex(@"\G(?:(?<d>desc(?:ending)?\b|降序|倒序|从[大高多新晚]到[小低少旧早])|asc(?:ending)?\b|升序|正序|从[小低少旧早]到[大高多新晚])(?:排序|排列)?", Any6), order6 = new Regex(@"\G(?:排序|排列|来?排)"),
            take6 = new Regex(@"\G(?:只?取出?|只要|只留|保留|输出|返回|选取|选出|列出|显示|select\b|columns?\b|cols?\b)", Any6), column6 = new Regex(@"\G(?:这?[一二两三四五几\d]?\s*(?:列|栏|字段))"), once6 = new Regex(@"\G(?:distinct\b|unique\b|dedup\w*|去重|去掉重复的?行?|不重复的?)", Any6), most6 = new Regex(@"\G(?:只?[取要留]?\s*(?:最?前面?的?|头)\s*(?<n>\d{1,4}|[一两二三四五六七八九十])\s*(?:行|条|个|名|位|项|天|本|首|张|支|家|款|篇|人|大)?(?![\w\u4e00-\u9fff])|(?:limit|top|first|head)\s+(?<n>\d{1,4})\b(?:\s*rows?\b)?)", Any6), tail6 = new Regex(@"\G(?:只?[取要留]?\s*最?后面?的?\s*(?<n>\d{1,4}|[一两二三四五六七八九十])\s*(?:行|条|个|名|位|项|天)|(?:last|tail)\s+(?<n>\d{1,4})\b(?:\s*rows?\b)?)", Any6),
            comma6 = new Regex(@"\G[,，、；;]"), called6 = new Regex(@"\G(?:as\b|作为|叫做?|命名为|改名为|=>|->|→|为)\s*[「""'\[]?(?<n>[^\s,，、」""'\]{}]{1,24})[」""'\]]?", Any6), group6 = new Regex(@"\G(?:分组|分类|汇总|统计|各自|分别)");

        /// <summary>What the plain way of answering is known to pass over in silence.</summary>
        /// <summary>A count by a column that is there. The plain way makes it, and it knows about the rows that were picked before.</summary>
        bool Known6(string q)
        {
            if (overall.IsMatch(q) && q.IndexOf('{') < 0) return true; var m = Regex.Match(q, @"^\s*count\b(?<a>.*?)\b(?:group\s+)?by\s+(?<k>[^\s,，、{}]+)\s*(?:(?:sort|order\s+by)\s+[^\s{}]+\s*)?(?:desc|asc|降序|升序)?\s*(?:limit\s+\d+)?\s*$", Any6); if (!m.Success || m.Groups["a"].Value.IndexOf('{') >= 0) return false; var s = all.LastOrDefault(x => !x.Grouped && !x.List); string k = m.Groups["k"].Value; return s != null && (s.Head.Contains(k) || Regex.IsMatch(k, "^(?:星期|周|月份?|年份?|季度|日期?)$"));
        }

        static readonly Regex ordered7 = new Regex(@"\b(?:sort|order\s+by|limit|top|first|last|desc|asc)\b|排序|降序|升序|倒序|从[大高多新晚小低少旧早]到|前\s*[\d一二两三四五六七八九十]|最后\s*\d", Any6);       // 646 questions asked both ways: with these words the plain way went wrong in 225 of them, without a word
        bool first7;        // rows were picked just before, and the question may go on with them: that is sorted out in the older place, which then asks here
        static bool Beyond6(string q)
        {
            if (split6.IsMatch(q)) return true; if (Regex.IsMatch(q, @"^\s*(?:rows\s+(?:max|min)\s+[^\s(（]|count\s+(?:distinct|unique|不同的?|不重复的?)\s*\S)", Any6)) return true; if (Regex.IsMatch(q, @"^\s*(?:rows|list|select|sort)\b", Any6) && ordered7.IsMatch(q)) return true; if (Regex.IsMatch(q, @"^\s*(?:merge|join)\b.*?(?:\b(?:on|by|using)\b|按|\b(?:left|inner|outer|full)\b)", Any6)) return true; if (Regex.IsMatch(q, @"^\s*rows\s*(?:from\s*)?\{[^{}.]+\}\s*(?:distinct|unique|去重)\b", Any6)) return true; if (Regex.IsMatch(q, @"\{[^{}.．]+[.．][^{}]+\}|^\s*rows\b[^<>=]*?(?<!sort |order )\bby\s+\S|\bby\s+[^\s,，、]+\s*[,，、]\s*[^\s,，、]", Any6)) return true;  if (Regex.IsMatch(q, @"\bdistinct\b|\bunique\b|去重", Any6) && Regex.IsMatch(q, @"\b(?:sort|order|limit|top|where|by)\b|排序|前\s*\d|取", Any6) && !Regex.IsMatch(q, @"^\s*(?:unique|distinct)\b[^{]*$", Any6)) return true; if (Regex.IsMatch(q, @"^\s*count\b.*\b(?:by|sort|in|from)\b", Any6) || Regex.IsMatch(q, @"^\s*sum\s+1\b", Any6)) return true;
            if (Regex.IsMatch(q, @"(?:取|select)\s*[^{}]*?\s前\s*\d+\s*$", Any6)) return true; if (Regex.IsMatch(q, @"\{[^{}.．]+[.．][^{}]+\}\s*(?:[<>=!]=?|like|contains|in\b)|(?:[<>=!]=?|like|contains)\s*\{[^{}.．]+[.．][^{}]+\}", Any6)) return true; return Regex.IsMatch(q, @"\b(?:len|left|right|mid|month|year|round|upper|lower|abs|days|startswith|endswith|trim|replace)\s*\(|\blike\b", Any6);
        }

        /// <summary>data …, first in the plain way, and where that gives up or is known to drop something, word by word.</summary>
        static readonly Regex added8 = new Regex(@"^\s*(?:(?:rows|list|select)\s*,?\s*)?(?:add|with|加上?(?:一列)?|新增(?:一列)?)\s+(?:(?:to|in|给)?\s*\{(?<of>[^{}.]{1,24})\}\s*)?[「""']?(?<name>[^\s=「」""'{}]{1,20})[」""']?\s*(?:=|＝)\s*(?<f>[^=<>]*?\w\s*\(.*?\)[^=<>]*?)(?<rest>\s+(?:where|sort|order|limit|top|取|只取|按|排序)\b?.*)?$", Any6 | RegexOptions.Singleline);
        /// <summary>A name the table has only in the other language is put in its place. Null when there is none like that.</summary>
        string Turned9(ref string q)
        {
            var of = Regex.Match(q, @"\{\s*([^{}.．]{1,24}?)\s*\}"); var s = of.Success ? Named6(of.Groups[1].Value) : all.LastOrDefault(); if (s == null || s.Rows.Count > 3000) return null; var told = new List<string>(); string swapped = q;
            foreach (var w in Regex.Matches(q, @"'([^']{3,60})'|""([^""]{3,60})""|「([^」]{3,60})」").Cast<Match>().Select(m => m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value).Distinct().Take(12)) { if (!Regex.IsMatch(w, @"^[\p{L}\d \-().]+$") || s.Rows.Any(r => r.Any(c => c.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0))) continue; var twins = s.Rows.SelectMany(r => r).Where(c => Tongue.Twin(c, w)).Distinct().Take(3).ToList(); if (twins.Count != 1) continue; swapped = swapped.Replace(w, twins[0]); told.Add("「" + w + "」在表里叫「" + twins[0] + "」"); }
            if (told.Count == 0) return null; q = swapped; return string.Join("，", told);
        }

        /// <summary>A question that finds nothing: perhaps the table has the name in the other language (Windows Update, Windows 更新). And if not, what comes near is worth more than the first three rows.</summary>
        public string Ask6(string q)
        {
            made6 = null; turn9x = Wish9(q); string made9 = Days9(q) ?? Moved9(q) ?? Append9(q) ?? Spare9(q) ?? Sums9(q); if (made9 != null) return made9; string turned9 = q.IndexOfAny(new[] { '\'', '"', '「' }) < 0 || Regex.IsMatch(q, @"^\s*(?:replace|number|split|替换)", Any6) ? null : Turned9(ref q); if (turned9 != null) { string at9 = Ask9(q); return at9.TrimEnd('。') + "。" + turned9; }
            string said = null; Miss none = null; try { said = Ask9(q); } catch (Miss m) { if (!Regex.IsMatch(m.Message, "^没有[^。：]{0,60}行(?:。|$)")) throw; none = m; } if (none == null && !said.StartsWith("没有", StringComparison.Ordinal)) return said;
            var of = Regex.Match(q, @"\{\s*([^{}.．]{1,24}?)\s*\}"); var s = of.Success ? Named6(of.Groups[1].Value) : all.LastOrDefault(); var words = Regex.Matches(q, @"'([^']{2,60})'|""([^""]{2,60})""|「([^」]{2,60})」").Cast<Match>().Select(m => (m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value).Trim('%', '*', ' ')).Where(x => x.Length > 1).Distinct().Take(4).ToList(); if (s == null || words.Count == 0 || s.Rows.Count > 5000) { if (none != null) throw none; return said; }
            var bits = words.SelectMany(w => Regex.Matches(w, @"[A-Za-z]{3,}|\d{3,}|[\u4e00-\u9fff]{2,}").Cast<Match>().Select(m => m.Value)).SelectMany(b => b[0] > 127 && b.Length > 2 ? Enumerable.Range(0, b.Length - 1).Select(i => b.Substring(i, 2)) : new[] { b }).Distinct().ToList(); var near = s.Rows.SelectMany(r => r).Where(c => c.Length > 1 && c.Length < 60 && bits.Any(b => c.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0)).Distinct().OrderByDescending(c => bits.Count(b => c.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0)).Take(6).ToList(); string hint = near.Count == 0 ? "" : "。相近的有：" + string.Join("、", near);
            if (none != null) throw new Miss(none.Message.TrimEnd('。') + hint); return said.TrimEnd('。') + hint;
        }

        static readonly Regex added9 = new Regex(@"^\s*(?:(?:rows|list|select)\s*,?\s*)?(?:add|with|加上?(?:一列)?|新增(?:一列)?)\s+(?:(?:to|in|给)?\s*\{(?<of>[^{}.]{1,24})\}\s*)?[「""']?(?<name>[^\s=「」""'{}]{1,20})[」""']?\s*(?:=|＝)\s*(?<f>[^=<>]+?)(?<rest>\s+(?:where|sort|order|limit|top|取|只取|按|排序)\b?.*)?$", Any6 | RegexOptions.Singleline);
        /// <summary>data …, and data add 日 = left(时间, 10), which is a sum for every row.</summary>
        string Ask9(string q)
        {
            try { return Asked6(q); }
            catch (Miss e8) { var m = added8.Match(q); if (!m.Success && e8.Message.IndexOf("不全是数字", StringComparison.Ordinal) >= 0) m = added9.Match(q); if (!m.Success) throw; string of = m.Groups["of"].Success ? m.Groups["of"].Value + "." : "", did; try { did = Calc6(m.Groups["f"].Value.Trim() + " 为 {" + of + m.Groups["name"].Value + "}"); } catch (Miss) { did = null; } if (did == null) throw; string rest = m.Groups["rest"].Value.Trim(); return rest.Length == 0 ? did : did.TrimEnd('。') + "。" + Asked6("rows " + rest); }
        }

        string Asked6(string q)
        {
            why6 = null; made6 = null; string said = q.IndexOf('>') >= 0 || q.IndexOf('→') >= 0 ? Replaced6(q) : null; if (said != null) return said; var last6 = all.Count > 0 ? all[all.Count - 1] : null; if ((turn9x != null || Beyond6(q)) && !Known6(q)) { if (chosen != null && q.IndexOf('{') < 0) { first7 = true; try { return Ask(q); } catch (Miss) { if (why6 == null) throw; } finally { first7 = false; } } else { said = Query6(q); if (said != null) return said; } } try { said = Ask(q); var now6 = all.Count > 0 ? all[all.Count - 1] : null; if (now6 != last6 && now6 != null && !now6.Grouped && Regex.IsMatch(q, @"^\s*(?:(?:rows|list|select)\s*,?\s*)?(?:add|with|加|新增|增加|添加)", Any6)) made6 = now6; if (now6 != last6 && now6 != null && now6.Grouped) { made6 = now6; if (Regex.IsMatch(q, @"^\s*(?:count|计数|统计)", Any6)) now6.Counted = now6.Head[now6.Head.Length - 1]; } if (said.StartsWith("没有", StringComparison.Ordinal) && Regex.IsMatch(q, @"^\s*rows\b", Any6)) { var kept = new Dictionary<string, string>(Got); string was = written; string more = null; try { more = Query6(q); } catch (Miss) { } if (more != null) return more; Got.Clear(); foreach (var k in kept) Got[k.Key] = k.Value; written = was; } return said; } catch (Miss m) { try { said = Query6(q); } catch (Miss n) { throw m.Message.StartsWith("看不懂", StringComparison.Ordinal) || m.Message.StartsWith("条件看不懂", StringComparison.Ordinal) ? n : m; } if (said != null) return said; throw; }
        }

        /// <summary>For comparing the two: only the one, or only the other.</summary>
        public string Only7(string q, bool other) { why6 = null; made6 = null; if (!other) return Ask(q); string said = Query6(q); if (said == null) throw new Miss("看不懂 " + why6); return said; }

        string Query6(string q)
        {
            var cut = split6.Match(q); if (cut.Success) return Split7(cut.Groups["of"].Value, cut.Groups["how"].Value.Trim()); var j = Regex.Match(q, @"^\s*(?:merge|join|合并|连接|关联)\s*(?<r>.+)$", Any6 | RegexOptions.Singleline); if (j.Success) return Join6(j.Groups["r"].Value.Trim()); var v = verb6.Match(q); string verb = "rows", rest = q; if (v.Success) { verb = v.Groups["v"].Value.ToLowerInvariant(); rest = q.Substring(v.Length); } else if (!Regex.IsMatch(q, @"^\s*\{[^{}.]+\}\s*(?:where|sort|取|前|distinct|by)\b", Any6)) { var t = Regex.Match(q, @"^\s*(?<t>\{[^{}.．]{1,24}\})\s*(?<q>\S.*)$", RegexOptions.Singleline); if (t.Success && verb6.IsMatch(t.Groups["q"].Value)) { v = verb6.Match(t.Groups["q"].Value); verb = v.Groups["v"].Value.ToLowerInvariant(); rest = " " + t.Groups["t"].Value + " " + t.Groups["q"].Value.Substring(v.Length); } else return null; }
            string named = null; Sheet src = null; var f = from6.Match(rest); for (; f.Success; f = f.NextMatch()) { if (Quoted6(rest, f.Index)) continue; string of = f.Groups["of"].Value, before = rest.Substring(0, f.Index); if (Regex.IsMatch(before, @"(?:[<>=!~+\-*/&(,，]|\b(?:where|and|or|not|like|contains|by|sort|on|in)|包含|取|按)\s*$", Any6) && !Regex.IsMatch(f.Value, @"^\s*(?:from|in|of|on|从|对|在)\b", Any6)) continue; var s = Named6(of); if (s == null) { string text = Held(of); if (text == null) return null; s = Lines6(of, text); } if (s == null) return null; named = of; src = s; rest = rest.Remove(f.Index, f.Length); break; }
            var tries = src != null ? new List<Sheet> { src } : About6(rest).Where(x => x != null).ToList(); if (src == null) foreach (var l in tries.Where(x => x.List).ToList()) l.Aim = l.Aim ?? null; if (tries.Count == 0) return null; string odd = null; foreach (var s in tries) { var r = new Read6(this, s, rest); var w = new Want6 { Verb = verb }; try { Clauses6(r, w, s); } catch (Odd6 e) { odd = odd ?? e.Message; continue; } if (s.There != 0 && !(w.Verb == "rows" && w.Most > 0 && w.Sort.Count == 0)) throw new Miss(Size(s) + "，这样算出来不对。先用窗口里的筛选或搜索把范围缩小，再 read"); try { return Answer6(s, w, rest); } catch (Odd6 e) { odd = odd ?? e.Message; } }
            why6 = odd; return null;
        }
        static bool Quoted6(string q, int at) { string b = q.Substring(0, at); return b.Count(c => c == '"') % 2 == 1 || b.Count(c => c == '\'') % 2 == 1 || b.Count(c => c == '「') > b.Count(c => c == '」'); }

        /// <summary>A text as a list of its lines. An empty line is none.</summary>
        Sheet Lines6(string of, string text) { var s = new Sheet { From = of, Head = line, List = true, Called = of }; s.Rows.AddRange(text.Replace('⏎', '\n').Split('\n').Where(l => l.Trim().Length > 0).Select(l => new[] { l.TrimEnd() })); return s.Rows.Count == 0 ? null : s; }

        static object[] Full6(object v, Sheet s) { var c = v as Col6; if (c != null) { if (c.All.Length != s.Rows.Count) throw new Odd6("行数不同"); return c.All; } if (v is Tab6 || v is Row6 || v is List<object>) throw new Odd6("不是一列"); return Enumerable.Repeat(v, s.Rows.Count).ToArray(); }

        void Clauses6(Read6 r, Want6 w, Sheet s)
        {
            bool work = Regex.IsMatch(w.Verb, "^(?:sum|avg|average|mean|max|min|median|count)$"); if (w.Verb == "unique" || w.Verb.StartsWith("d", StringComparison.Ordinal)) { w.Once = true; w.Verb = "rows"; Keys6(r, w, s); } if (w.Verb == "top") { var n = r.Take(new Regex(@"\G\d{1,4}")); if (n == null) throw new Odd6("top 后面没有数"); w.Most = int.Parse(n.Value); w.Verb = "rows"; } if (w.Verb == "sort") { w.Verb = "rows"; Order6(r, w, s); } if (w.Verb == "list" || w.Verb == "select") w.Verb = "rows"; Match m;
            while (!r.Done)
            {
                if (r.Take(comma6) != null) continue; if (!work && w.Where == null && w.Take.Count == 0 && (m = r.Take(top7)) != null) { var v7 = Full6(r.Item().Value, s); object best = Whole6(m.Groups["f"].Value, v7); w.Where = v7.Select(x => (object)(best != null && !None6(x) && Same6(x, best))).ToArray(); continue; } if ((m = r.Take(most6)) != null) { w.Most = Amount(m.Groups["n"].Value); continue; } if ((m = r.Take(tail6)) != null) { w.Most = Amount(m.Groups["n"].Value); w.Tail = true; continue; }
                if (r.Take(where6) != null) { if (w.Where != null) throw new Odd6("两个条件"); w.Where = Full6(r.Or(), s); continue; } if (r.Take(sort6) != null) { Order6(r, w, s); continue; } if (r.Take(by6) != null) { do { var k = r.Item(); w.By.Add(new KeyValuePair<string, object[]>(k.Key, Full6(k.Value, s))); } while (r.Take(comma6) != null && !r.Done && !r.Sees(sort6) && !r.Sees(where6) && !r.Sees(take6)); r.Take(group6); continue; }
                if (r.Take(once6) != null) { w.Once = true; Keys6(r, w, s); continue; } if ((m = r.Take(down6)) != null) { w.Down = m.Groups["d"].Success; continue; }
                if (r.Take(take6) != null || !work && w.Take.Count == 0 && w.Where == null && w.Sort.Count == 0 && w.By.Count == 0) { do { var k = r.Item(); string name = k.Key; if ((m = r.Take(called6)) != null) name = m.Groups["n"].Value; w.Take.Add(new KeyValuePair<string, object[]>(name, Full6(k.Value, s))); } while (r.Take(comma6) != null && !r.Done && !r.Sees(sort6) && !r.Sees(where6) && !r.Sees(most6)); r.Take(column6); continue; }
                if (work && w.What == null) { var k = r.Item(); w.What = k.Value; w.WhatName = k.Key; if (!(w.What is Col6) && !(w.What is decimal)) throw new Odd6("不是一列"); r.Take(column6); continue; } throw new Odd6("看不懂「" + Scene.Cut(r.Left, 60) + "」");
            }
            if (work && w.What == null && w.Verb != "count") { if (s.Head.Length > 1) throw new Odd6("没说算哪一列"); w.What = Cells6(s, s.Head[0]); w.WhatName = s.Called ?? s.Head[0]; }
        }
        static readonly Regex top7 = new Regex(@"\G(?<f>max|min)\s+(?=[^\s(（])", Any6);      // rows max 数量: the rows that have the most
        static void Keys6(Read6 r, Want6 w, Sheet s) { r.Take(new Regex(@"\G(?:on\b|by\b|按照?|列)", Any6)); while (!r.Done && !r.Sees(sort6) && !r.Sees(where6) && !r.Sees(take6) && !r.Sees(most6) && !r.Sees(down6)) { w.OnceBy.Add(Full6(r.Item().Value, s)); if (r.Take(comma6) == null) break; } }
        static void Order6(Read6 r, Want6 w, Sheet s)
        {
            var d = r.Take(down6); if (d != null || r.Done) { w.Down = d != null && d.Groups["d"].Success; return; } if (r.Sees(take6) || r.Sees(most6)) { w.Down = false; return; } if (w.By.Count > 0 || Regex.IsMatch(w.Verb, "^(?:sum|avg|average|mean|max|min|count)$"))       // count by 错误代码 sort 次数 desc: the count itself is what is sorted by
            {
                var m8 = Regex.Match(r.Left, @"^\s*(?<c>出现次数|次数|数量|行数|条数|件数|个数|人数|总数|数目|计数|总额|合计|总和|总计|平均值?|count|cnt|num|total|sum|avg)(?![\w\u4e00-\u9fff])", RegexOptions.IgnoreCase); if (m8.Success && !s.Head.Contains(m8.Groups["c"].Value) && r.Take(new Regex(@"\G" + Regex.Escape(m8.Groups["c"].Value))) != null) { d = r.Take(down6); r.Take(order6); w.Down = d != null && d.Groups["d"].Success; return; }
            }
            do { var v = r.Item().Value; d = r.Take(down6); r.Take(order6); if (w.Sort.Count == 0 && v is Col6 && s.Head.Contains(((Col6)v).Name)) { w.Ranked = ((Col6)v).Name; w.Fell = d != null && d.Groups["d"].Success; } w.Sort.Add(new KeyValuePair<object[], bool>((v is Col6 ? Versions9(s, ((Col6)v).Name) : null) ?? Full6(v, s), d != null && d.Groups["d"].Success)); } while (r.Take(comma6) != null && !r.Done && !r.Sees(take6) && !r.Sees(where6) && !r.Sees(most6));
        }

        static int Rank6(object a, object b) { bool x = None6(a), y = None6(b); if (x || y) return x && y ? 0 : x ? 1 : -1; int? c = Cmp6(a, b); return c ?? string.Compare(Text6(a), Text6(b), StringComparison.CurrentCultureIgnoreCase); }
        static List<int> Sorted6(List<int> at, object[] key, bool down) { Even6(new Col6 { Name = "它", All = key }, null, "排不了大小"); return down ? at.OrderBy(i => None6(key[i]) ? 1 : 0).ThenByDescending(i => key[i], Comparer<object>.Create(Rank6)).ToList() : at.OrderBy(i => key[i], Comparer<object>.Create(Rank6)).ToList(); }

        /// <summary>What a number of rows is to be called: the word the goal's heading has for it.</summary>
        string Counted6(IEnumerable<string> not) { var heads = heads6.Matches(Goal).Cast<Match>().SelectMany(m => m.Groups["h"].Value.Split(',')).Select(x => x.Trim()).Where(x => counts6.IsMatch(x) && !not.Contains(x)).Distinct().ToList(); return heads.Count == 1 ? heads[0] : null; }
        static readonly Regex heads6 = new Regex(@"(?:第一行|表头|标题行|列名)\s*(?:是|为|写成?|写上|要写|放)?\s*(?:标题|表头|列名)?\s*[：:]?\s*[「“""]?(?<h>[^\s,，。；;、：:「」“”""（）()]{1,24}(?:,\s*[^\s,，。；;、：:「」“”""（）()]{1,24})+)");

        /// <summary>金额.数字 is the column 金额 without its unit, and 金额 is what stands above it.</summary>
        static string[] Heads9(IEnumerable<string> keys) { var l = keys.ToArray(); var b = l.Select(k => Regex.Replace(k, @"\s*[.．]\s*(?:数字|数值|数|number|num)$", "", RegexOptions.IgnoreCase)).ToArray(); return b.All(x => x.Length > 0) && b.Distinct(StringComparer.OrdinalIgnoreCase).Count() == b.Length ? b : l; }

        string Answer6(Sheet s, Want6 w, string asked)
        {
            var at = Enumerable.Range(0, s.Rows.Count).Where(i => w.Where == null || True6(w.Where[i])).ToList(); string under = w.Where == null ? "" : "符合条件的 "; bool crown9 = at.Count > 1 && at[0] == 0 && Crown9(s); if (crown9 && w.Verb != "rows") { at.RemoveAt(0); under = "第一行「" + s.Rows[0][0].Trim() + "」是标题，没算；" + under; } char cut = s.Cut == '\0' ? ',' : s.Cut;
            if (w.Verb == "rows")
            {
                if (w.By.Count > 0 && w.Take.Count == 0 && !w.Once) { if (w.Where == null && w.Sort.Count == 0 && w.Most == 0) foreach (var k in w.By.AsEnumerable().Reverse()) at = at.GroupBy(i => Text6(k.Value[i])).SelectMany(g => g).ToList(); else throw new Odd6("by 用在这里看不懂"); } if (w.Once) { int was = at.Count; at = at.Where(i => s.Rows[i].Any(x => x.Trim().Length > 0)).GroupBy(i => w.OnceBy.Count > 0 ? string.Join("\u0001", w.OnceBy.Select(k => Text6(k[i]).Trim())) : w.Take.Count > 0 ? string.Join("\u0001", w.Take.Select(k => Text6(k.Value[i]).Trim())) : s.List ? s.Rows[i][0].Trim() : string.Join("\u0001", s.Rows[i])).Select(g => g.First()).ToList(); under += "去掉重复的 " + (was - at.Count) + " 行，"; }
                if (w.Down != null && w.Sort.Count == 0) w.Sort.Add(new KeyValuePair<object[], bool>(w.OnceBy.Count > 0 ? w.OnceBy[0] : w.Take.Count > 0 ? w.Take[0].Value : s.Rows.Select(r => (object)r[0]).ToArray(), w.Down.Value)); foreach (var k in w.Sort.AsEnumerable().Reverse()) at = Sorted6(at, k.Key, k.Value); if (crown9 && w.Sort.Count > 0 && w.Most == 0) { at.Remove(0); at.Insert(0, 0); /* its heading stays on top */ } if (w.Sort.Count == 0 && turn9x != null) at = Turn9x(s, at); int whole = at.Count; if (w.Most > 0 && at.Count > w.Most) at = w.Tail ? at.Skip(at.Count - w.Most).ToList() : at.Take(w.Most).ToList(); string part = at.Count < whole ? "，一共有 " + whole + " 行，只取了" + (w.Tail ? "最后" : "前") + " " + at.Count + " 行" : "";
                var made = new Sheet { From = s.From, Cut = s.Cut, Joined = true, Unnamed = s.Unnamed && w.Take.Count == 0, Nth7 = s.Nth7 == null || s.Nth7.Count != s.Rows.Count ? null : at.Select(i => s.Nth7[i]).ToList() }; if (w.Take.Count > 0) { made.Head = Heads9(w.Take.Select(k => k.Key)); foreach (int i in at) made.Rows.Add(w.Take.Select(k => Text6(k.Value[i]).Trim()).ToArray()); made.List = made.Head.Length == 1; } else { made.Head = s.Head; made.Top = s.Top; made.List = s.List; made.Also = s.Also; made.Counted = s.Counted; foreach (int i in at) made.Rows.Add(s.Rows[i]); } if (w.Ranked != null) { s.Ranked = w.Ranked; s.Fell = w.Fell; if (made.Head.Contains(w.Ranked)) { made.Ranked = w.Ranked; made.Fell = w.Fell; } }
                if (made.Rows.Count == 0) { Keep(""); written = null; throw new Miss("没有" + (under.Length > 0 ? under : "") + "行" + (w.Where != null ? "。表里的写法像：" + string.Join("；", s.Rows.Take(3).Select(r => string.Join(" | ", r))) : "")); }
                bool all1 = w.Take.Count == 0 && made.Rows.Count == s.Rows.Count && !s.Grouped && w.Sort.Count > 0; sorted1 = null; if (all1) Arranged(s, made.Rows); chosen = null; chosenAs = null; just = false; plainly = made.List; if (!all1) { chosenOf = s; chosen = made; made.Part = true; just = true; } var lines = made.Rows.Select(r => string.Join(cut.ToString(), r.Select(x => made.Head.Length > 1 && (x.IndexOf(cut) >= 0 || x.IndexOf('"') >= 0) ? "\"" + x.Replace("\"", "\"\"") + "\"" : x))).ToList(); var t = Table(made); Keep(made, t, t.Rows.Cast<DataRow>(), string.Join("⏎", lines)); made6 = made; if (!made.List && (w.Take.Count == 0 || lines.Count < 2)) Got[""] = written; many = made.Rows.Count == 1 && made.Head.Length > 1;
                return under + "共 " + made.Rows.Count + " 行" + (w.Take.Count > 0 ? "，只取「" + string.Join("」「", made.Head) + "」" : "") + "：" + string.Join("；", lines.Take(15)) + (lines.Count > 15 ? "；……" : "") + part + "。写出来就是 type " + (made.List ? "{结果}" : "{表格}");
            }
            bool count = w.Verb == "count"; if (w.Once && count && w.By.Count == 0 && w.Take.Count == 0) { var k7 = w.OnceBy.Count > 0 ? w.OnceBy : w.What == null ? new List<object[]>() : new List<object[]> { Full6(w.What, s) }; int kinds7 = at.Where(i => k7.Count == 0 || k7.Any(k => !None6(k[i]))).GroupBy(i => k7.Count == 0 ? string.Join("\u0001", s.Rows[i]) : string.Join("\u0001", k7.Select(k => Text6(k[i]).Trim()))).Count(); Keep(Show(kinds7)); return kinds7 + "（" + under + at.Count + " 行里不同的有这么多）"; } if (w.Once) throw new Odd6("看不懂 distinct"); if (w.Take.Count > 0) throw new Odd6("看不懂「取」"); var vals = w.What == null ? null : Full6(w.What, s); if (count && vals != null && w.By.Count == 0 && (w.Down != null || w.Sort.Count > 0)) { w.By.Add(new KeyValuePair<string, object[]>(w.WhatName, vals)); vals = null; } if (w.What is decimal && w.Verb == "sum") { count = (decimal)w.What == 1; if (count) vals = null; }
            if (w.By.Count == 0) { if (w.Sort.Count > 0 || w.Most > 0) throw new Odd6("看不懂排序"); object one = count ? (object)(decimal)(vals == null ? at.Count : at.Count(i => !None6(vals[i]))) : Whole6(w.Verb, at.Select(i => vals[i])); if (one == null) throw new Miss("没有符合条件的行"); string v = one is decimal ? Show(Math.Round((decimal)one, 6)) : Text6(one); Keep(v); return v + "（" + under + at.Count + " 行" + (count ? "" : "的「" + w.WhatName + "」") + "）"; }
            string label = count ? Counted6(w.By.Select(k => k.Key)) ?? (w.Sort.Count == 0 ? "行数" : "行数") : w.What is Col6 && Regex.IsMatch(w.WhatName ?? "", @"[+\-*/()（）]") ? "合计" : w.WhatName; if (w.By.Any(k => k.Key == label)) label += "合计"; var groups = at.Where(i => w.By.Any(k => !None6(k.Value[i]))).GroupBy(i => string.Join("\u0001", w.By.Select(k => Text6(k.Value[i]).Trim()))).Select(g => new { Rows = g.ToList(), Key = w.By.Select(k => k.Value[g.First()]).ToArray(), V = count ? (decimal)(vals == null ? g.Count() : g.Count(i => !None6(vals[i]))) : Whole6(w.Verb, g.Select(i => vals[i])) }).Where(g => g.V != null).ToList(); if (groups.Count == 0) throw new Miss("没有符合条件的行");
            if (w.Down != null) groups = (w.Down.Value ? groups.OrderByDescending(g => g.V, Comparer<object>.Create(Rank6)) : groups.OrderBy(g => g.V, Comparer<object>.Create(Rank6))).ToList(); foreach (var k in w.Sort.AsEnumerable().Reverse()) { int same = w.By.FindIndex(b => b.Value.SequenceEqual(k.Key)); if (same >= 0) groups = (k.Value ? groups.OrderByDescending(g => g.Key[same], Comparer<object>.Create(Rank6)) : groups.OrderBy(g => g.Key[same], Comparer<object>.Create(Rank6))).ToList(); else if (vals != null && vals.SequenceEqual(k.Key) || w.What is Col6 && ((Col6)w.What).All.SequenceEqual(k.Key)) groups = (k.Value ? groups.OrderByDescending(g => g.V, Comparer<object>.Create(Rank6)) : groups.OrderBy(g => g.V, Comparer<object>.Create(Rank6))).ToList(); else throw new Odd6("看不懂按什么排"); }
            int kinds = groups.Count; if (w.Most > 0 && groups.Count > w.Most) groups = w.Tail ? groups.Skip(groups.Count - w.Most).ToList() : groups.Take(w.Most).ToList(); int places = count || !(w.What is Col6) ? 0 : at.Select(i => { var p = Regex.Match(Text6(vals[i]), @"\.(\d+)\D*$"); return p.Success ? p.Groups[1].Length : 0; }).DefaultIfEmpty(0).Max(); bool even = !count && at.All(i => { var p = Regex.Match(Text6(vals[i]), @"\.(\d+)\D*$"); return (p.Success ? p.Groups[1].Length : 0) == places; }) && places > 0;
            var o = new Sheet { Of6 = s, Parts = groups.Select(g => g.Rows.Select(i => s.Rows[i]).ToList()).ToList(), From = s.From + " 按" + string.Join("、", w.By.Select(k => k.Key)), Head = w.By.Select(k => k.Key).Concat(new[] { label }).ToArray(), Cut = s.Cut, Grouped = true, Joined = true, Counted = count ? label : null }; foreach (var g in groups) o.Rows.Add(g.Key.Select(x => Text6(x).Trim()).Concat(new[] { g.V is decimal ? even && w.Verb == "sum" ? ((decimal)g.V).ToString("F" + places, CultureInfo.InvariantCulture) : Show(Math.Round((decimal)g.V, 6)) : Text6(g.V) }).ToArray()); all.RemoveAll(x => x.Grouped && x.Called == null); all.Add(o); made6 = o; chosen = null; chosenAs = null; just = false; sorted1 = null;
            var l6 = o.Rows.Select(r => string.Join(cut.ToString(), r)).ToList(); Keep(string.Join("⏎", l6)); written = string.Join(cut.ToString(), o.Head) + "⏎" + Got[""]; if (o.Head.Length == 2) foreach (var r in o.Rows) Got[r[0]] = r[1]; o.Aim = null; plainly = false; return "按「" + string.Join("、", w.By.Select(k => k.Key)) + "」分成 " + kinds + " 类" + (kinds > groups.Count ? "，只取了" + (w.Tail ? "最后" : "前") + " " + groups.Count + " 类" : "") + "，" + (count ? "各有几行" : "「" + label + "」") + "：" + string.Join("；", l6.Take(40)) + (l6.Count > 40 ? "；……" : "") + (w.Where != null ? "。只算了符合条件的 " + at.Count + " 行" : "") + "。写出来就是 type {表格}，第一行是「" + string.Join(cut.ToString(), o.Head) + "」";
        }

        // ---- two tables side by side

        static readonly Regex on6 = new Regex(@"\G(?:on\b|by\b|using\b|按照?|以|通过|根据)", Any6), kind6 = new Regex(@"\G(?:how\s*=\s*)?[""']?(?<k>inner|left|right|outer|full|内|左|右|全|外)[""']?(?:\s*(?:outer\s*)?join|\s*连接|\s*合并)?", Any6), pair6 = new Regex(@"\G\s*(?:\{\s*(?:[^{}.．]+[.．]\s*)?(?<a>[^{}.．]+?)\s*\}|「(?<a>[^」]+)」|(?<a>[^\s,，、=＝{}]+))(?:\s*(?:==?|＝)\s*(?:\{\s*(?:[^{}.．]+[.．]\s*)?(?<b>[^{}.．]+?)\s*\}|「(?<b>[^」]+)」|(?<b>[^\s,，、=＝{}]+)))?");

        /// <summary>data merge {甲} {乙} on 商品: the rows that belong together side by side. Null when nothing says what they have in common.</summary>
        string Join6(string text)
        {
            var names = new List<string>(); int i = 0; Match m; var lead = new Regex(@"\G[\s,，、+&]*(?:(?:with|and|和|与|到)\s*)?\{\s*(?<of>[^{}.．]{1,24}?)\s*\}", Any6); while ((m = lead.Match(text, i)).Success && m.Index == i) { names.Add(m.Groups["of"].Value); i += m.Length; } if (names.Count < 2) return null; var t = names.Select(Named6).ToList(); if (t.Any(x => x == null || x.List && x.Head.Length < 2)) return null; string kind = null, then = null; var keys = new List<string[]>(); text = text.Substring(i).Trim(); i = 0;
            while (i < text.Length)
            {
                while (i < text.Length && (char.IsWhiteSpace(text[i]) || ",，;；".IndexOf(text[i]) >= 0)) i++; if (i >= text.Length) break; if ((m = kind6.Match(text, i)).Success && m.Index == i) { kind = m.Groups["k"].Value.ToLowerInvariant(); i += m.Length; continue; } if ((m = sort6.Match(text, i)).Success && m.Index == i || (m = where6.Match(text, i)).Success && m.Index == i || (m = take6.Match(text, i)).Success && m.Index == i) { then = "rows " + text.Substring(i); break; }
                if ((m = on6.Match(text, i)).Success && m.Index == i) { i += m.Length; for (; ; ) { m = pair6.Match(text, i); if (!m.Success || m.Index != i) return null; string a = m.Groups["a"].Value.Trim(), b = m.Groups["b"].Success ? m.Groups["b"].Value.Trim() : a; keys.Add(new[] { a, b }); i += m.Length; var c = new Regex(@"\G\s*(?:[,，、]|and\b|且|和)\s*", Any6).Match(text, i); if (c.Success && c.Index == i && !take6.IsMatch(text, i + c.Length) && !sort6.IsMatch(text, i + c.Length)) i += c.Length; else break; } continue; } return null;
            }
            if (keys.Count == 0) { if (t.All(x => x.Head.SequenceEqual(t[0].Head))) return null; var both = t[0].Head.Where(h => t.All(x => x.Head.Contains(h, StringComparer.OrdinalIgnoreCase)) && h != "文件名").ToList(); if (both.Count == 0) return null; keys.AddRange(both.Select(h => new[] { h, h })); }
            foreach (var x in t) if (x.There != 0) throw new Miss("「" + x.From + "」" + Size(x) + "，不能合并"); var at = t.Select((x, n) => keys.Select(k => { string want = n == 0 ? k[0] : k[1]; string h = Head6(x, want, true) ?? Head6(x, n == 0 ? k[1] : k[0], true); return h; }).ToArray()).ToList(); Func<int, string[], string[]> value = (n, r) => keys.Select((k, z) => { int c = at[n][z] == null ? -1 : Array.IndexOf(t[n].Head, at[n][z]); if (c >= 0) return Key6(r[c]); var hid = Hidden6(t[n], n == 0 ? k[0] : k[1]); return hid == null ? null : Key6(Text6(hid[t[n].Rows.IndexOf(r)])); }).ToArray();
            for (int n = 0; n < t.Count; n++) for (int z = 0; z < keys.Count; z++) if (at[n][z] == null && Hidden6(t[n], n == 0 ? keys[z][0] : keys[z][1]) == null) throw new Miss("{" + names[n] + "} 里没有「" + (n == 0 ? keys[z][0] : keys[z][1]) + "」这一列，有：" + string.Join("、", t[n].Head));
            var stems = t.Select((x, n) => Regex.IsMatch(x.From ?? "", @"\.\w{2,5}$") ? Stem6(System.IO.Path.GetFileName(x.From)) : names[n]).ToList(); var goal = heads6.Matches(Goal).Cast<Match>().SelectMany(x => x.Groups["h"].Value.Split(',')).Select(x => x.Trim()).ToList(); var also = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var head = keys.Select((k, z) => at[0][z] ?? k[0]).ToList(); var from = new List<int[]>();
            for (int n = 0; n < t.Count; n++) for (int c = 0; c < t[n].Head.Length; c++) { string h = t[n].Head[c]; if (at[n].Contains(h)) { int z = Array.IndexOf(at[n], h); if (n > 0 && h != head[z] && !also.ContainsKey(h)) also[h] = head[z]; continue; } var clash = Enumerable.Range(0, t.Count).Where(x => t[x].Head.Contains(h, StringComparer.OrdinalIgnoreCase) && !at[x].Contains(h)).ToList(); string name = h; if (clash.Count > 1) { int alone = t[n].Head.Count(y => !at[n].Contains(y) && clash.All(x => t[x].Head.Contains(y))); name = alone == 1 && goal.Contains(stems[n]) ? stems[n] : stems[n] + h; int k = clash.IndexOf(n) + 1; var calls = new List<string>(); foreach (var side in new[] { stems[n], names[n], k.ToString(CultureInfo.InvariantCulture), clash.Count == 2 ? k == 1 ? "x" : "y" : null, clash.Count == 2 ? k == 1 ? "旧" : "新" : null, clash.Count == 2 ? k == 1 ? "old" : "new" : null, clash.Count == 2 ? k == 1 ? "left" : "right" : null }) if (side != null) { calls.AddRange(new[] { h + "_" + side, side + "_" + h, h + side, side + h, side + "." + h, h + "." + side, h + "(" + side + ")", h + "（" + side + "）" }); if (alone == 1 && side.Length > 1) calls.Add(side); if (alone == 1 && side == names[n]) calls.Add(side); } foreach (var x in calls) if (!also.ContainsKey(x) && x != name) also[x] = name; if (k == 1 && !also.ContainsKey(h)) also[h] = name; } if (head.Contains(name)) name += (n + 1).ToString(CultureInfo.InvariantCulture); head.Add(name); from.Add(new[] { n, c }); }
            var maps = Enumerable.Range(0, t.Count).Select(n => t[n].Rows.GroupBy(r => string.Join("\u0001", value(n, r))).ToDictionary(g => g.Key, g => g.ToList())).ToList(); bool bothWanted = Regex.IsMatch(Goal, "都有|共有|两[边份年个月]都|同时(?:在|有)|in both", Any6), lookup = Enumerable.Range(1, t.Count - 1).All(n => maps[n].Values.All(g => g.Count == 1)) && !t.All(x => x.Grouped) && from.GroupBy(f => t[f[0]].Head[f[1]]).All(g => g.Count() == 1) && maps[0].Values.Any(g => g.Count > 1);
            bool inner = kind == "inner" || kind == "内" || kind == null && bothWanted, only = kind == "left" || kind == "左" || kind == null && lookup; var order = maps[0].Keys.ToList(); if (!inner && !only) for (int n = 1; n < t.Count; n++) order.AddRange(maps[n].Keys.Where(k => !order.Contains(k)).ToList()); var made = new Sheet { From = string.Join(" + ", stems), Head = head.ToArray(), Cut = t[0].Cut, Joined = true, Also = also }; var lone = t.Select(x => new List<string>()).ToList(); var none = new List<string>();
            foreach (var key in order) for (int n = 0; n < t.Count; n++) if (maps[n].ContainsKey(key) && Enumerable.Range(0, t.Count).Any(x => x != n && !maps[x].ContainsKey(key))) { lone[n].Add(key.Replace("\u0001", "、")); break; }
            for (int n = 1; n < t.Count; n++) foreach (var key in maps[n].Keys) if (!maps[0].ContainsKey(key) && (inner || only)) none.Add(key.Replace("\u0001", "、"));
            var rows = new List<KeyValuePair<int, string[]>>(); foreach (var key in order)
            {
                if (inner && maps.Any(x => !x.ContainsKey(key))) continue; if (only && !maps[0].ContainsKey(key)) continue; var sets = maps.Select((x, n) => x.ContainsKey(key) ? x[key].Select(r => r).ToList() : new List<string[]> { null }).ToList(); IEnumerable<string[][]> mix = new[] { new string[0][] }; foreach (var set in sets) { var with = set; mix = mix.SelectMany(a => with.Select(b => a.Concat(new[] { b }).ToArray())); }
                foreach (var each in mix) { int first = Enumerable.Range(0, t.Count).First(n => each[n] != null); var cells = new List<string>(); for (int z = 0; z < keys.Count; z++) { int c = at[first][z] == null ? -1 : Array.IndexOf(t[first].Head, at[first][z]); cells.Add(c >= 0 ? each[first][c].Trim() : value(first, each[first])[z]); } foreach (var f in from) cells.Add(each[f[0]] == null ? t[f[0]].Grouped ? "0" : "" : each[f[0]][f[1]].Trim()); rows.Add(new KeyValuePair<int, string[]>(each[0] == null ? int.MaxValue : t[0].Rows.IndexOf(each[0]), cells.ToArray())); }
            }
            made.Rows.AddRange(rows.OrderBy(r => r.Key).Select(r => r.Value)); if (made.Rows.Count == 0) throw new Miss("按「" + string.Join("、", keys.Select(k => k[0])) + "」一行也对不上。{" + names[0] + "} 里像：" + string.Join("、", maps[0].Keys.Take(4)) + "；{" + names[1] + "} 里像：" + string.Join("、", maps[1].Keys.Take(4))); all.Add(made); made6 = made; chosen = null; chosenAs = null; just = false; sorted1 = null; plainly = false; var tb = Table(made); Keep(made, tb, tb.Rows.Cast<DataRow>(), ""); Got[""] = written;
            string told = "按「" + string.Join("、", keys.Select(k => k[0])) + "」一行行对起来了，共 " + made.Rows.Count + " 行，列：" + string.Join("、", made.Head) + "。" + string.Join("；", made.Rows.Take(12).Select(r => string.Join(" | ", r))) + (made.Rows.Count > 12 ? "；……" : ""); for (int n = 0; n < t.Count; n++) if (lone[n].Count > 0) told += "。只在 {" + names[n] + "} 里有：" + string.Join("、", lone[n].Take(12)) + (lone[n].Count > 12 ? " 等 " + lone[n].Count + " 个" : "") + (inner ? "，没有放进来" : ""); if (none.Count > 0) told += "。没有用上的：" + string.Join("、", none.Distinct().Take(12)); if (then == null) return told; string more = Query6(then) ?? Ask(then); return told + "。" + more;
        }
        static string Key6(string x) { decimal v; x = x.Trim(); return Number(x, out v) && x.IndexOf('%') < 0 ? Show(v) : x.ToLowerInvariant(); }
    }
}
