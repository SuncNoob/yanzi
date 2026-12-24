using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>Several figures for every group at once, a row more, and lengths of time.</summary>
    sealed partial class Sheets
    {
        // ---- times of the day

        /// <summary>A length of time, or a time of the day as the time since midnight. In which unit somebody counts shows in what is done with it: × 24 was a share of a day, / 3600 were seconds.</summary>
        sealed class Span9 { public decimal H; public char U; }       // U: h, m, s, 6 (divided by 60 once, from what is not known), or 0

        static readonly Regex clock9 = new Regex(@"^\s*(?<p>上午|早上|凌晨|中午|下午|晚上|傍晚|[ap]\.?m\.?)?\s*(?<h>\d{1,3})\s*(?:[:：]\s*(?<m>[0-5]\d)(?:\s*[:：]\s*(?<s>[0-5]\d)(?:[.,]\d{1,3})?)?|[点时]\s*(?:(?<m>[0-5]?\d)\s*分?|(?<half>半))?)\s*(?<q>[ap]\.?m\.?)?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static Span9 At9(object o)
        {
            var p = o as Span9; if (p != null) return p; var s = o as string; if (s == null || s.Length > 16) return null; var m = clock9.Match(s); if (!m.Success) return null; decimal h = int.Parse(m.Groups["h"].Value); string half = (m.Groups["p"].Value + m.Groups["q"].Value).ToLowerInvariant();
            if (h < 12 && Regex.IsMatch(half, "^(?:下午|晚上|傍晚|p)")) h += 12; if (h == 12 && Regex.IsMatch(half, "^(?:上午|凌晨|a)")) h = 0; if (m.Groups["m"].Success) h += decimal.Parse(m.Groups["m"].Value) / 60; if (m.Groups["half"].Success) h += 0.5m; if (m.Groups["s"].Success) h += decimal.Parse(m.Groups["s"].Value) / 3600; return new Span9 { H = h };
        }

        [ThreadStatic] static char aim9;       // what the column that is worked out is counted in, going by its name
        static char Aim9(string name, string goal)
        {
            string n = name ?? ""; if (Regex.IsMatch(n, "分钟|分数|minute|mins?$", RegexOptions.IgnoreCase)) return 'm'; if (Regex.IsMatch(n, "秒|second", RegexOptions.IgnoreCase)) return 's'; if (Regex.IsMatch(n, "小时|工时|hour", RegexOptions.IgnoreCase)) return 'h'; bool m = Regex.IsMatch(goal ?? "", @"(?:多少|几|按|用|以|单位是?)\s*分钟|分钟数|（分钟）|\(分钟\)"), h = Regex.IsMatch(goal ?? "", "小时|工时"); return m && !h ? 'm' : 'h';
        }
        static decimal In9(Span9 p, char u) { decimal v = u == 'm' ? p.H * 60 : u == 's' ? p.H * 3600 : p.H; return Math.Round(v, 8); }
        static decimal Worth9(Span9 p) { return In9(p, p.U == 'h' || p.U == 'm' || p.U == 's' ? p.U : aim9 == 'm' || aim9 == 's' ? aim9 : 'h'); }

        /// <summary>A length of time and a plain figure: 1 was an hour for lunch, 60 were minutes, 3600 seconds.</summary>
        static Span9 Plus9(Span9 p, decimal n, bool less)
        {
            decimal a = Math.Abs(n); char u = p.U == 'h' || p.U == 'm' || p.U == 's' ? p.U : a < 10 || !less && (a == 24 || a == 12) ? 'h' : a < 1000 ? 'm' : 's'; decimal by = n / (u == 'm' ? 60m : u == 's' ? 3600m : 1m); return new Span9 { H = less ? p.H - by : p.H + by, U = u };
        }
        /// <summary>Null: it was no length of time, or it stays a plain figure.</summary>
        static object Times9(Span9 p, decimal k, bool over)
        {
            char u = p.U; Func<char, object> to = c => new Span9 { H = p.H, U = c }; if (!over) { if (u == '\0' && k == 24) return to('h'); if (u == '\0' && k == 1440) return to('m'); if (u == '\0' && k == 86400) return to('s'); if (k == 60 && (u == '\0' || u == 'h')) return to('m'); if (k == 60 && u == 'm') return to('s'); if (k == 3600 && (u == '\0' || u == 'h')) return to('s'); return Worth9(p) * k; }
            if (k == 0) return null; if (k == 3600 && (u == '\0' || u == 's')) return to('h'); if (k == 60) { if (u == '\0') return to('6'); if (u == '6' || u == 'm') return to('h'); if (u == 's') return to('m'); } if (k == 3600000 && u == '\0') return to('h'); if (k == 60000 && u == '\0') return to('m'); if (k == 1000 && u == '\0') return to('s'); return Worth9(p) / k;
        }
        /// <summary>Sums with times in them. Null when there are none.</summary>
        static object Sum9(object a, object b, char how)
        {
            Span9 p = At9(a), q = At9(b); if (p == null && q == null || !(a is Span9) && !(b is Span9) && (p == null || q == null)) return null; decimal v;
            if (how == '-' && p != null && q != null) return new Span9 { H = p.H - q.H, U = p.U != '\0' ? p.U : q.U }; if (how == '+' && p != null && q != null) return new Span9 { H = p.H + q.H, U = p.U != '\0' ? p.U : q.U }; if (how == '/' && p != null && q != null) return q.H == 0 ? null : (object)(p.H / q.H);
            if (p != null && q == null && Num6(b, out v)) return how == '-' || how == '+' ? Plus9(p, v, how == '-') : how == '*' || how == '/' ? Times9(p, v, how == '/') : null; if (q != null && p == null && Num6(a, out v)) return how == '+' ? Plus9(q, v, false) : how == '*' ? Times9(q, v, false) : how == '-' ? (object)(v - Worth9(q)) : null; return null;
        }
        static readonly Regex unit9x = new Regex(@"^\s*(?:(?<h>hours?|hrs?|h|小时|时)|(?<m>minutes?|mins?|m|n|分钟?|分)|(?<s>seconds?|secs?|s|秒钟?))\s*$", RegexOptions.IgnoreCase);
        /// <summary>time(上班), hours(下班 - 上班), timediff(下班, 上班, "hour"). Null when it is something else.</summary>
        static object Timed9(string f, List<object> a)
        {
            char u = '\0'; var rest = new List<object>(); foreach (var x in a) { var s = x as string; var m = s == null ? null : unit9x.Match(s); if (m != null && m.Success) u = m.Groups["h"].Success ? 'h' : m.Groups["m"].Success ? 'm' : 's'; else rest.Add(x); } Func<object, bool> clocks = x => { var c = x as Col6; return c == null ? At9(x) != null : c.All.Any(y => !None6(y)) && c.All.All(y => None6(y) || At9(y) != null); };
            if (rest.Count == 0 || !clocks(rest[0])) return null; Func<char, object> give = c => Each6(x => { var p = At9(x[0]); return p == null ? null : (object)new Span9 { H = p.H, U = c }; }, rest[0]);
            switch (f)
            {
                case "time": case "timevalue": case "to_time": case "totime": case "parse_time": case "parsetime": case "strptime": case "clock": case "timedelta": case "to_timedelta": case "duration": case "时间": case "date": case "datetime": case "to_datetime": case "todatetime": case "parse": if (rest.Count == 1 || rest[1] is string && At9(rest[1]) == null) return give(u); return null;
                case "hours": case "tohours": case "to_hours": case "total_hours": case "totalhours": case "小时": case "小时数": u = 'h'; break; case "minutes": case "tominutes": case "to_minutes": case "total_minutes": case "totalminutes": case "分钟": case "分钟数": u = 'm'; break; case "seconds": case "to_seconds": case "toseconds": case "total_seconds": case "totalseconds": case "time_to_sec": case "timestamp": case "秒数": u = 's'; break;
                case "timediff": case "time_diff": case "timedif": case "datediff": case "datedif": case "date_diff": case "hours_between": case "hoursbetween": case "minutes_between": case "时间差": case "时差": if (rest.Count != 2) return null; if (f.StartsWith("hours", StringComparison.Ordinal)) u = 'h'; if (f.StartsWith("minutes", StringComparison.Ordinal)) u = 'm'; break;
                default: return null;
            }
            if (rest.Count == 1) return give(u); if (rest.Count != 2 || !clocks(rest[1])) return null; return Each6(x => { Span9 p = At9(x[0]), q = At9(x[1]); return p == null || q == null ? null : (object)new Span9 { H = Math.Abs(p.H - q.H), U = u }; }, rest[0], rest[1]);
        }
        /// <summary>What was worked out, as a figure in the unit its name speaks of.</summary>
        static object Plain9x(object v)
        {
            var c = v as Col6; if (c != null && c.All.Any(x => x is Span9)) return new Col6 { Name = c.Name, All = c.All.Select(x => x is Span9 ? (object)Worth9((Span9)x) : x).ToArray() }; return v is Span9 ? (object)Worth9((Span9)v) : v;
        }

        // ---- 去掉单位, where there is none any more

        static readonly Regex less9 = new Regex(@"\b(?:(?:mid|substr|substring)\s*\(\s*(?<x>\{[^{}]+\})\s*,\s*[01]\s*,\s*len(?:gth)?\s*\(\s*\k<x>\s*\)\s*-\s*[1-4]\s*\)|left\s*\(\s*(?<x>\{[^{}]+\})\s*,\s*len(?:gth)?\s*\(\s*\k<x>\s*\)\s*-\s*[1-4]\s*\))", RegexOptions.IgnoreCase);
        /// <summary>The plan cuts the unit off the end of every cell, and there are only figures in them: the figures stay whole.</summary>
        string Whole9x(string text, ref string said)
        {
            string told = null; string o = less9.Replace(text, m => { var cells = Values(m.Groups["x"].Value.Trim('{', '}', ' ')); if (cells == null || cells.Count == 0 || !cells.All(x => Regex.IsMatch(x, @"^[-+−]?\d[\d,]*(?:\.\d+)?$"))) return m.Value; told = m.Groups["x"].Value + " 里本来就只有数字，没有再去掉末尾的字"; return m.Groups["x"].Value; }); if (told != null) said = told; return o;
        }

        /// <summary>{表格} is what was made last. After a sum by kinds that is the table of the kinds, as long as it has every column that is asked for.</summary>
        Sheet Newest9(string f)
        {
            var g = all.Count == 0 ? null : all[all.Count - 1]; if (g == null || !g.Grouped) return null; return cell1.Matches(f).Cast<Match>().Where(c => itself.IsMatch(c.Groups["of"].Value) && !taken.ContainsKey(c.Groups["of"].Value)).All(c => g.Head.Contains(c.Groups["col"].Value.Trim())) ? g : null;
        }

        string past9;       // the picked rows that were spoken about already
        static readonly Regex used9x = new Regex(@"\{\s*(?:结果|result|表格|整张表|table|csv)\s*(?:[.．\[][^{}]*)?\}", RegexOptions.IgnoreCase);
        /// <summary>Some rows of {甲} were picked, got no name and were not used, and now {甲} itself is asked for: one of the two is not what was meant. Said once.</summary>
        public string Passed9(string text)
        {
            if (!just || chosen == null || chosenOf == null || chosenAs != null || string.IsNullOrEmpty(chosenOf.Called) || text == null) return null; string t = chosenOf.Called, key = t + " " + chosen.Rows.Count; if (used9x.IsMatch(text)) { past9 = key; return null; }
            if (past9 == key || !Regex.IsMatch(text, @"\{\s*" + Regex.Escape(t) + @"\s*(?:[.．\[][^{}]*)?\}")) return null; past9 = key;
            return "上一步从 {" + t + "} 里挑出的 " + chosen.Rows.Count + " 行还没有用上，{" + t + "} 仍是全部 " + chosenOf.Rows.Count + " 行。要挑出的那些就写 {表格}，其中一列写 {表格.列名}；真要全部，就照原样再写一次";
        }

        /// <summary>3.14 is newer than 3.9: versions are compared part by part. Null for a column that holds anything else.</summary>
        static string[] Versions9(Sheet s, string head)
        {
            int c = head == null || !version9.IsMatch(head) ? -1 : Array.IndexOf(s.Head, head); if (c < 0) return null; var l = s.Rows.Select(r => r[c].Trim()).ToList(); var seen = l.Where(x => x.Length > 0).ToList(); if (seen.Count < 2 || !seen.All(x => release9.IsMatch(x)) || !seen.Any(x => x.IndexOf('.') > 0)) return null;
            return l.Select(x => x.Length == 0 ? null : "v" + Regex.Replace(x.TrimStart('v', 'V'), @"\d+", d => d.Value.PadLeft(9, '0'))).ToArray();
        }

        // ---- 按这个顺序

        List<string> turn9x;       // the order in which the goal names what it wants
        static readonly Regex listed9 = new Regex(@"\bin\s*[(（\[]\s*(?<l>[^()（）\[\]]{3,400})[)）\]]", RegexOptions.IgnoreCase), inorder9 = new Regex(@"按照?(?:这个|这一|此|上面的?|以下|列出的?|给出的?|下面的?)\s*(?:先后)?(?:顺序|次序)|依次|in (?:this|that) order", RegexOptions.IgnoreCase);
        List<string> Wish9(string q)
        {
            if (Goal == null || !inorder9.IsMatch(Goal) || Regex.IsMatch(q, @"\b(?:sort|order\s+by|desc|asc)\b|排序|降序|升序", RegexOptions.IgnoreCase)) return null; var m = listed9.Match(q); if (!m.Success) return null; var l = Regex.Split(m.Groups["l"].Value, @"\s*[,，、;；]\s*").Select(x => x.Trim().Trim('「', '」', '"', '\'', '“', '”')).Where(x => x.Length > 0).ToList(); return l.Count > 1 ? l : null;
        }
        List<int> Turn9x(Sheet s, List<int> at) { return at.OrderBy(i => { int k = turn9x.FindIndex(w => s.Rows[i].Any(c => string.Equals(c.Trim(), w, StringComparison.OrdinalIgnoreCase))); return k < 0 ? int.MaxValue : k; }).ToList(); }

        // ---- one row more

        static readonly Regex append9 = new Regex(@"^\s*(?:append|add\s+(?:a\s+)?row|insert(?:\s+row)?|追加(?:一行)?|加一行|增加一行|添加一行|末尾加一行|最后加一行)\s*[：:]?\s*(?<c>\S.*?)\s*(?:\b(?:to|into|in)\b|到|给|进)\s*(?:表格?\s*)?\{\s*(?<of>[^{}.．]{1,24}?)\s*\}\s*(?:的?(?:末尾|最后|里))?\s*$", RegexOptions.IgnoreCase | RegexOptions.Singleline),
            append9b = new Regex(@"^\s*(?:append|add\s+(?:a\s+)?row|insert(?:\s+row)?|追加(?:一行)?|加一行|增加一行|添加一行)\s*(?:to|into|到|给|在)?\s*\{\s*(?<of>[^{}.．]{1,24}?)\s*\}\s*(?:的?(?:末尾|最后|里))?\s*[：:,，]?\s*(?:row\s*)?(?<c>\S.*?)\s*$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        /// <summary>data append 合计,,{合计} to {表}: a row below the others. Null when it is no such line.</summary>
        string Append9(string q)
        {
            var m = append9.Match(q); if (!m.Success) m = append9b.Match(q); if (!m.Success || Regex.IsMatch(m.Groups["c"].Value.Trim(), @"^\{[^{}.．]+\}$")) return null; string of = m.Groups["of"].Value; var s = Named6(of); if (s == null || s.List || s.There != 0) return null; string row = Regex.Replace(m.Groups["c"].Value.Trim(), @"^[\[(（](.*)[\])）]$", "$1", RegexOptions.Singleline); char cut = s.Cut == '\0' ? ',' : s.Cut;
            var cells = Regex.Split(row, @"\s*[,，\t]\s*(?![^{}]*\})").Select(x => x.Trim().Trim('「', '」', '"', '\'')).Select(x => Regex.Replace(x, @"^[^\s=＝：:{}]{1,16}\s*[=＝]\s*(?=\S)", "")).Select(x => x.IndexOf('{') < 0 ? x : Fill(x).Trim()).ToList(); int extra = Array.FindIndex(s.Head, h => h == "文件名" || h == "来自文件"); if (cells.Count == s.Head.Length - 1 && extra >= 0) cells.Insert(extra, ""); if (cells.Count < s.Head.Length && cells.Count > 1) return "加不了这一行：{" + of + "} 有 " + s.Head.Length + " 列（" + string.Join("、", s.Head) + "），这一行写了 " + cells.Count + " 格，空格子也要用逗号占住"; if (cells.Count != s.Head.Length) return null;
            for (int i = 0; i < cells.Count; i++) { decimal v; if (!Number(cells[i], out v) || cells[i].IndexOf('.') >= 0 && cells[i].Length - cells[i].IndexOf('.') > 6) continue; var places = s.Rows.Select(r => r[i].Trim()).Where(x => x.Length > 0).Select(x => { var p = Regex.Match(x, @"\.(\d+)\D*$"); return p.Success ? p.Groups[1].Length : 0; }).Distinct().ToList(); if (places.Count == 1 && places[0] > 0 && !cells[i].Contains("%")) cells[i] = v.ToString("F" + places[0], CultureInfo.InvariantCulture); }
            var made = new Sheet { From = s.From, Cut = s.Cut, Joined = true, Unnamed = s.Unnamed, Called = of, Head = s.Head, Top = s.Top, Also = s.Also }; made.Rows.AddRange(s.Rows); made.Rows.Add(cells.ToArray()); all.Remove(s); foreach (var x in all) if (x.Called == of) x.Called = null; all.Add(made); chosen = null; chosenAs = null; just = false; sorted1 = null; plainly = false; var t = Table(made); Keep(made, t, t.Select("", "[" + Nr + "]"), ""); Got[""] = written; made6 = made; taken[of] = new Dictionary<string, string>(Got); manifold.Remove(of); shaped.Remove(of);
            return "在 {" + of + "} 最后加了一行「" + string.Join(cut.ToString(), cells) + "」，现在共 " + made.Rows.Count + " 行，写出来是 type {" + of + "}";
        }

        // ---- nothing there to be replaced

        static readonly Regex replace9 = new Regex(@"^\s*(?:replace|替换|把)\s*[「“""']?(?<a>[^\s「」“”""'{}]{1,20})[」”""']?\s*(?:=>|->|→|换成|替换成|改成)\s*[「“""']?(?<b>[^{}]*?)[」”""']?\s*(?:\b(?:in|of|on)\b|在|从)\s*\{\s*(?<of>[^{}.．]{1,24}?)\s*[.．]\s*(?<c>[^{}]{1,24}?)\s*\}\s*(?:里面?|中|这一列)?\s*$", RegexOptions.IgnoreCase);
        /// <summary>data replace / => - in {表.日期}, and no date has a / in it: then there is nothing to do, and that is no fault.</summary>
        string Spare9(string q)
        {
            var m = replace9.Match(q); if (!m.Success) return null; var s = Named6(m.Groups["of"].Value); string head = s == null || s.List ? null : Nearest(s.Head, m.Groups["c"].Value); if (head == null) return null; int c = Array.IndexOf(s.Head, head); string a = m.Groups["a"].Value; if (s.Rows.Any(r => r[c].IndexOf(a, StringComparison.OrdinalIgnoreCase) >= 0)) return null;
            string of = m.Groups["of"].Value; all.Remove(s); all.Add(s); s.Called = of; chosen = null; chosenAs = null; just = false; sorted1 = null; plainly = false; var t = Table(s); Keep(s, t, t.Select("", "[" + Nr + "]"), ""); Got[""] = written; made6 = s; return "「" + head + "」这一列里没有「" + a + "」，不用换，{" + of + "} 没有变。前几格是：" + string.Join("、", s.Rows.Take(3).Select(r => r[c]));
        }

        // ---- several figures for every group

        static readonly Regex figure9 = new Regex(@"^\s*(?<v>count\s+(?:distinct|unique)|sum|avg|average|mean|max|min|median|count|求和|合计|总和|平均值?|最大值?|最小值?|最高|最低|计数|统计(?=\s*(?:行数|个数|次数)))\s*(?<p>[(（]\s*(?<x>[^()（）]*?)\s*[)）]|(?<x>.*?))\s*(?:(?:\bas\b|作为|叫做?|命名为|=>|->|→|为)\s*[「""'{]?(?<n>[^\s,，、「」""'{}]{1,24})[」""'}]?)?\s*$", RegexOptions.IgnoreCase | RegexOptions.Singleline),
            tail9 = new Regex(@"(?<=^|[\s)）}」])(?:(?:group\s+)?by\b|按照?|每一?[个种类](?=[^\s]{1,12}\s*$)|where\b|sort\b|order\s+by\b|limit\b|top\b|from\b|(?:in|of)\s*(?=\{)|从\s*(?=\{))", RegexOptions.IgnoreCase);
        static string Verb9(string v)
        {
            v = Regex.Replace(v.ToLowerInvariant().Trim(), @"\s+", " "); if (v.StartsWith("count ", StringComparison.Ordinal)) return "distinct"; switch (v) { case "求和": case "合计": case "总和": return "sum"; case "average": case "mean": case "平均": case "平均值": return "avg"; case "最大": case "最大值": case "最高": return "max"; case "最小": case "最小值": case "最低": return "min"; case "计数": case "统计": return "count"; default: return v; }
        }
        static readonly Dictionary<string, string> verbs9 = new Dictionary<string, string> { { "sum", "合计" }, { "avg", "平均" }, { "max", "最大" }, { "min", "最小" }, { "median", "中位数" }, { "count", "个数" }, { "distinct", "不同的个数" } };

        /// <summary>The parts between commas, and the ones inside brackets or quotation marks stay together.</summary>
        static List<string> Parts9(string s) { return Regex.Split(s, @"\s*[,，、;；]\s*(?![^()（）]*[)）])(?![^{}]*\})|\s+(?:and|和|及|以及|与)\s+(?![^()（）]*[)）])", RegexOptions.IgnoreCase).Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); }

        /// <summary>data sum 销售额, sum 退货, count by 门店 sort 销售额 desc. Null when only one figure is asked for, or when it is not understood.</summary>
        string Sums9(string q)
        {
            if (!Regex.IsMatch(q, @"^\s*(?:data\s+)?(?:sum|avg|average|mean|max|min|median|count|求和|合计|总和|平均值?|最大值?|最小值?|计数)(?![\w\u4e00-\u9fff])", RegexOptions.IgnoreCase)) return null; string named = null; var f = from6.Match(q); if (f.Success && !Quoted6(q, f.Index)) { named = f.Groups["of"].Value; q = q.Remove(f.Index, f.Length); }
            foreach (Match r in Regex.Matches(q, @"\{\s*(?<of>[^{}.．]{1,24}?)\s*[.．]\s*[^{}]{1,24}\}")) { string of = r.Groups["of"].Value; if (!taken.ContainsKey(of) && !all.Any(x => x.Called == of)) continue; if (named == null) named = of; else if (named != of) return null; } var s = named != null ? Named6(named) : Latest1(); if (s != null && s.Grouped && named == null) s = all.LastOrDefault(x => !x.Grouped && !x.List) ?? s; if (s == null || s.List || s.Head.Length < 2) return null; var src = s;
            q = Regex.Replace(q, @"\{\s*(?:[^{}.．]{1,24}?\s*[.．]\s*)?([^{}.．]{1,24}?)\s*\}", m => src.Head.Contains(m.Groups[1].Value) || !taken.ContainsKey(m.Groups[1].Value) ? "[" + m.Groups[1].Value + "]" : m.Value); var cut = tail9.Match(q); string front = (cut.Success ? q.Substring(0, cut.Index) : q).Trim(), back = cut.Success ? q.Substring(cut.Index).Trim() : "";
            var items = Parts9(front); if (items.Count == 1) { var one = figure9.Match(items[0]); var words = one.Success ? Parts9(one.Groups["x"].Value) : null; if (words != null && words.Count > 1) items = words.Select((x, i) => one.Groups["v"].Value + " " + x).ToList(); else { var bare = one.Success ? Regex.Split(one.Groups["x"].Value.Trim(), @"\s+") : null; if (bare != null && bare.Length > 1 && bare.All(x => s.Head.Contains(x.Trim('[', ']', '「', '」')))) items = bare.Select(x => one.Groups["v"].Value + " " + x).ToList(); } } if (items.Count < 2 || items.Count > 12) return null;
            var verbs = new List<string>(); var cols = new List<string>(); var names = new List<string>(); string verb = null; foreach (var it in items) { var m = figure9.Match(it); bool own = m.Success && !s.Head.Contains(it); if (own) verb = Verb9(m.Groups["v"].Value); if (verb == null) return null; string x = own ? m.Groups["x"].Value.Trim() : it, n = own && m.Groups["n"].Success ? m.Groups["n"].Value : null; if (!own) { var a = Regex.Match(it, @"^(?<x>.+?)\s*(?:\bas\b|作为|叫做?|命名为|=>|->|→|为)\s*[「""'{]?(?<n>[^\s,，、「」""'{}]{1,24})[」""'}]?$", RegexOptions.IgnoreCase); if (a.Success) { x = a.Groups["x"].Value; n = a.Groups["n"].Value; } } verbs.Add(verb); cols.Add(Regex.Replace(x, @"^(?:of|\*|行数?|个数|次数|记录|rows?)\s*$", "", RegexOptions.IgnoreCase).Trim()); names.Add(n); }
            if (cols.Where((c, i) => c.Length == 0 && verbs[i] != "count").Any() || s.There != 0) return null; try { return Grouped9(s, verbs, cols, names, back); } catch (Odd6) { return null; }
        }

        string Grouped9(Sheet s, List<string> verbs, List<string> cols, List<string> names, string back)
        {
            Func<string, KeyValuePair<string, object>> read = x => { var r = new Read6(this, s, x); var v = r.Item(); if (!r.Done) throw new Odd6("看不懂「" + r.Left + "」"); return v; }; var vals = new List<object[]>(); var heads = new List<string>();
            for (int i = 0; i < cols.Count; i++) { if (cols[i].Length == 0) { vals.Add(null); heads.Add(null); continue; } var v = read(cols[i]); vals.Add(Full6(v.Value, s)); heads.Add(v.Key.Trim('[', ']', '「', '」', ' ')); }
            var tail = Regex.Split(" " + back, @"\s(?=(?:(?:group\s+)?by|where|sort|order\s+by|limit|top)\b|按)", RegexOptions.IgnoreCase).Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); var by = new List<KeyValuePair<string, object[]>>(); object[] where = null; string sort = null; bool down = false, sorts = false; int most = 0;
            for (int k = 0; k < tail.Count; k++)
            {
                string t = tail[k]; Match m; if ((m = Regex.Match(t, @"^where\s+(?<x>.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline)).Success) { if (where != null) throw new Odd6("两个条件"); var r = new Read6(this, s, m.Groups["x"].Value); where = Full6(r.Or(), s); if (!r.Done) throw new Odd6("看不懂条件"); continue; }
                if ((m = Regex.Match(t, @"^(?:limit|top)\s+(?<n>\d{1,4})$", RegexOptions.IgnoreCase)).Success) { most = int.Parse(m.Groups["n"].Value); continue; }
                if ((m = Regex.Match(t, @"^(?:sort|order\s+by|按)\s*(?:by\s+)?(?<x>.*?)\s*(?<d>desc(?:ending)?|asc(?:ending)?|降序|升序|从[大高多]到[小低少]|从[小低少]到[大高多])?\s*(?:排序|排列|排)?$", RegexOptions.IgnoreCase)).Success && (!t.StartsWith("按", StringComparison.Ordinal) || by.Count > 0 || Regex.IsMatch(t, "排|序|从[大高多小低少]到"))) { sorts = true; sort = m.Groups["x"].Value.Trim().Trim('[', ']', '「', '」'); down = Regex.IsMatch(m.Groups["d"].Value, "^(?:desc|降|从[大高多])", RegexOptions.IgnoreCase); continue; }
                if ((m = Regex.Match(t, @"^(?:(?:group\s+)?by|按照?)\s*(?<x>.+?)\s*(?:分组|分类|汇总|统计)?$", RegexOptions.IgnoreCase)).Success && by.Count == 0) { foreach (var x in Parts9(m.Groups["x"].Value)) { var v = read(x); by.Add(new KeyValuePair<string, object[]>(v.Key.Trim('[', ']', '「', '」', ' '), Full6(v.Value, s))); } continue; } throw new Odd6("看不懂「" + t + "」");
            }
            var keys = by.Select(b => b.Key).ToList(); var label = new string[cols.Count]; for (int i = 0; i < cols.Count; i++) if (names[i] != null) label[i] = names[i]; var wanted = heads6.Matches(Goal ?? "").Cast<Match>().Select(m => m.Groups["h"].Value.Split(',').Select(x => x.Trim()).ToList()).FirstOrDefault(h => keys.Count > 0 && keys.All(h.Contains) && h.Count >= keys.Count + cols.Count); var free = wanted == null ? new List<string>() : wanted.Where(x => !keys.Contains(x) && !label.Contains(x)).ToList();
            for (int i = 0; i < cols.Count; i++) if (label[i] == null && heads[i] != null && verbs[i] != "count" && verbs[i] != "distinct") { var fit = free.Where(x => x == heads[i]).ToList(); if (fit.Count == 0) fit = free.Where(x => x.Contains(heads[i])).ToList(); if (fit.Count == 0) fit = free.Where(x => Tongue.Twin(x, heads[i])).ToList(); if (fit.Count == 1 && Enumerable.Range(0, cols.Count).Count(k => heads[k] == heads[i]) == 1) { label[i] = fit[0]; free.Remove(fit[0]); } }
            for (int i = 0; i < cols.Count; i++) if (label[i] == null && (verbs[i] == "count" || verbs[i] == "distinct")) { var fit = free.Where(x => Regex.IsMatch(x, "(?:天|次|人|件|单|条|行|个|份|张|笔|场|篇|本|家|种|款|套|台)数$|数量$|count$", RegexOptions.IgnoreCase)).ToList(); if (fit.Count > 1 && heads[i] != null) { var near = fit.Where(x => x.Contains(heads[i])).ToList(); if (near.Count == 1) fit = near; } if (fit.Count == 1 && Enumerable.Range(0, cols.Count).Count(k => label[k] == null && (verbs[k] == "count" || verbs[k] == "distinct")) == 1) { label[i] = fit[0]; free.Remove(fit[0]); } }
            for (int i = 0; i < cols.Count; i++) if (label[i] == null) { string h = heads[i] ?? "行数"; if (Regex.IsMatch(h, @"[+\-*/()（）]")) h = "合计"; bool twice = Enumerable.Range(0, cols.Count).Count(k => (heads[k] ?? "行数") == (heads[i] ?? "行数")) > 1; label[i] = heads[i] == null ? "行数" : verbs[i] == "count" || verbs[i] == "distinct" ? h + "个数" : twice || verbs[i] != "sum" ? (verbs[i] == "sum" ? "" : verbs9[verbs[i]]) + h : h; } for (int i = 0; i < label.Length; i++) for (int n = 2; keys.Contains(label[i]) || Array.IndexOf(label, label[i]) < i; n++) label[i] = Regex.Replace(label[i], @"\d$", "") + n;
            var at = Enumerable.Range(0, s.Rows.Count).Where(i => where == null || True6(where[i])).ToList(); if (at.Count == 0) throw new Miss("没有符合条件的行"); Func<List<int>, int, string> figure = (rows, i) =>
            {
                if (vals[i] == null) return Show(rows.Count); var cells = rows.Select(r => vals[i][r]).Where(x => !None6(x)).ToList(); if (verbs[i] == "count") return Show(cells.Count); if (verbs[i] == "distinct") return Show(cells.Select(x => Text6(x).Trim()).Distinct().Count()); var v = Whole6(verbs[i], cells); if (v == null) return ""; var places = cells.Select(x => { var p = Regex.Match(Text6(x), @"\.(\d+)\D*$"); return p.Success ? p.Groups[1].Length : 0; }).Distinct().ToList(); return v is decimal ? verbs[i] == "sum" && places.Count == 1 && places[0] > 0 ? ((decimal)v).ToString("F" + places[0], CultureInfo.InvariantCulture) : Show(Math.Round((decimal)v, 6)) : Text6(v);
            };
            var groups = by.Count == 0 ? new List<List<int>> { at } : at.Where(i => by.Any(b => !None6(b.Value[i]))).GroupBy(i => string.Join("\u0001", by.Select(b => Text6(b.Value[i]).Trim()))).Select(g => g.ToList()).ToList(); var made = new Sheet { From = s.From + (keys.Count > 0 ? " 按" + string.Join("、", keys) : " 合计"), Cut = s.Cut, Joined = true, Grouped = true, Of6 = s, Head = keys.Concat(label).ToArray() }; foreach (var g in groups) made.Rows.Add(by.Select(b => Text6(b.Value[g[0]]).Trim()).Concat(Enumerable.Range(0, cols.Count).Select(i => figure(g, i))).ToArray());
            for (int i = 0; i < cols.Count; i++) if (made.Rows.All(r => r[keys.Count + i].Length == 0)) throw new Miss("「" + (heads[i] ?? label[i]) + "」这一列不是数字，算不了" + verbs9[verbs[i]] + "，它像：" + string.Join("、", s.Rows.Take(3).Select(r => { int c = Array.IndexOf(s.Head, heads[i]); return c < 0 ? "" : r[c]; })));
            if (sorts) { int c = sort.Length == 0 ? keys.Count : Array.FindIndex(made.Head, h => string.Equals(h, sort, StringComparison.OrdinalIgnoreCase)); if (c < 0) { var i = heads.FindIndex(h => h != null && string.Equals(h, sort, StringComparison.OrdinalIgnoreCase)); c = i >= 0 ? keys.Count + i : -1; } object[] key; if (c >= 0) key = made.Rows.Select(r => (object)r[c]).ToArray(); else { var r = new Read6(this, made, sort); var v = r.Item(); if (!r.Done) throw new Odd6("看不懂按什么排"); key = Full6(v.Value, made); } var order = Sorted6(Enumerable.Range(0, made.Rows.Count).ToList(), key, down).Select(i => made.Rows[i]).ToList(); made.Rows.Clear(); made.Rows.AddRange(order); } int kinds = made.Rows.Count; if (most > 0 && kinds > most) made.Rows.RemoveRange(most, kinds - most); made.Parts = made.Rows.Select(r => { var k = keys.Count == 0 ? groups[0] : groups.First(g => Enumerable.Range(0, keys.Count).All(i => Text6(by[i].Value[g[0]]).Trim() == r[i])); return k.Select(i => s.Rows[i]).ToList(); }).ToList();
            all.RemoveAll(x => x.Grouped && x.Called == null); all.Add(made); made6 = made; chosen = null; chosenAs = null; just = false; sorted1 = null; plainly = false; var t9x = Table(made); Keep(made, t9x, t9x.Select("", "[" + Nr + "]"), ""); Got[""] = written; many = made.Rows.Count == 1; string how = string.Join("、", label.Select((x, i) => "「" + x + "」（" + (heads[i] != null && heads[i] != x ? heads[i] + "的" : "") + verbs9[verbs[i]] + "）"));
            return (by.Count == 0 ? "" : "按「" + string.Join("、", keys) + "」分成 " + kinds + " 类" + (made.Rows.Count < kinds ? "，只取了前 " + made.Rows.Count + " 类" : "") + "，") + "算了 " + how + "：" + string.Join("；", made.Rows.Take(30).Select(r => string.Join(",", r))) + (made.Rows.Count > 30 ? "；……" : "") + (where != null ? "。只算了符合条件的 " + at.Count + " 行" : "。表里 " + at.Count + " 行都算了") + "。写出来就是 type {表格}，第一行是「" + string.Join(",", made.Head) + "」";
        }
    }
}
