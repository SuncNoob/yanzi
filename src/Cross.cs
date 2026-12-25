using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>
    /// What is written is held against the tables it came from, and what is said to be done against the steps that were carried out.
    /// Both models can take a wrong row, leave a condition out, or overlook that a step was refused. The program has the tables and the list of steps, so it counts.
    /// </summary>
    sealed partial class Sheets
    {
        static string Flat(string x) { return Regex.Replace(x.Trim().Trim('"', '“', '”', '「', '」'), @"\s+", "").ToLowerInvariant(); }
        static readonly Regex worth1 = new Regex(@"^[^\d\p{L}\-]{0,3}(-?\d{1,3}(?:[,，]\d{3})+(?:\.\d+)?|-?\d+(?:\.\d+)?)\s*[\p{L}%/²]{0,4}$");
        /// <summary>A cell that is a number, with a currency or a unit at most: £26.08, 1,200 元.</summary>
        static bool Worth1(string x, out decimal v, out int places) { v = 0; places = 0; var m = worth1.Match(x.Trim().Trim('"')); if (!m.Success) return false; string n = m.Groups[1].Value.Replace(",", "").Replace("，", ""); int dot = n.IndexOf('.'); places = dot < 0 ? 0 : Math.Min(8, n.Length - dot - 1); return decimal.TryParse(n, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v); }
        static bool Same2(string a, string b)
        {
            if (Flat(a) == Flat(b)) return true; decimal v, w; int p, q; if (!Worth1(a, out v, out p) || !Worth1(b, out w, out q)) return false; p = Math.Min(p, q); return v == w || Math.Round(v, p, MidpointRounding.AwayFromZero) == Math.Round(w, p, MidpointRounding.AwayFromZero);
        }

        static readonly string[][] coins = { new[] { "英镑", "£" }, new[] { "美元", "$" }, new[] { "美金", "$" }, new[] { "欧元", "€" }, new[] { "日元", "¥" }, new[] { "人民币", "¥￥元" }, new[] { "元", "¥￥元" } };
        static readonly Regex things1 = new Regex(@"^(?:.{0,6}(?:名称?|标题|题目|姓名)|国家|地区|城市|商品|产品|书|电影|公司|作品|项目|条目|name|title|country|item|product)$", RegexOptions.IgnoreCase);

        /// <summary>Which column of a table each cell of the heading means. Null when one of them cannot be told.</summary>
        static int[] Meant1(Sheet s, string[] want, List<Sheet> before, out bool[] money)
        {
            int n = want.Length; var at = Enumerable.Repeat(-1, n).ToArray(); var used = new HashSet<int>(); money = new bool[n]; decimal v; int z; Action<int, Func<int, bool>> look = (i, fit) => { if (at[i] >= 0) return; var l = Enumerable.Range(0, s.Head.Length).Where(c => !used.Contains(c) && fit(c)).ToList(); if (l.Count == 1) { at[i] = l[0]; used.Add(l[0]); } };
            for (int i = 0; i < n; i++) { string w = want[i]; look(i, c => string.Equals(s.Head[c], w, StringComparison.OrdinalIgnoreCase)); } for (int i = 0; i < n; i++) { string w = want[i]; look(i, c => Tongue.Same(s.Head[c], w)); }
            for (int i = 0; i < n; i++) { var coin = coins.FirstOrDefault(x => x[0] == want[i]); if (coin == null || at[i] >= 0) continue; look(i, c => s.Rows.All(r => r[c].Trim().Length == 0 || Worth1(r[c], out v, out z) && r[c].IndexOfAny(coin[1].ToCharArray()) >= 0)); money[i] = at[i] >= 0; if (money[i]) continue;       /* the sign may have been taken away since: the table it came from still has it, or it is the only column of figures that is left */ look(i, c => before.Any(x => { int k = Array.IndexOf(x.Head, s.Head[c]); return k >= 0 && x.Rows.Count > 0 && x.Rows.All(r => r[k].Trim().Length == 0 || Worth1(r[k], out v, out z) && r[k].IndexOfAny(coin[1].ToCharArray()) >= 0); })); if (at[i] < 0 && at.Count(x => x < 0) == 1) look(i, c => s.Rows.All(r => Worth1(r[c], out v, out z))); money[i] = at[i] >= 0; }
            for (int i = 0; i < n; i++) { string w = want[i]; if (things1.IsMatch(w)) look(i, c => c == 0 && s.Head[0] == "名称"); } for (int i = 0; i < n; i++) { string w = want[i]; look(i, c => w.Length > 1 && s.Head[c].Length > 1 && (s.Head[c].Contains(w) || w.Contains(s.Head[c]))); }
            if (at.All(c => c >= 0)) return at; int known = at.Count(c => c >= 0); if (s.Head.Length == n && known > 0 && Enumerable.Range(0, n).All(i => at[i] < 0 || at[i] == i)) return Enumerable.Range(0, n).ToArray();       // as many columns as the heading has, and those that can be told stand where they should
            return null;
        }

        static Sheet Seen1(string text) { if (text == null) return null; bool list; var rows = Parse(text.Replace('⏎', '\n'), out list); Cutter = '\0'; Oddities = 0; if (rows == null || list || rows.Count < 2) return null; var s = new Sheet { Head = rows[0] }; s.Rows.AddRange(rows.Skip(1)); return s; }

        /// <summary>The heading a table itself has, as it is written in a file. Null when the name is no table.</summary>
        public string Top3(string name)
        {
            if (itself.IsMatch(name) && !taken.ContainsKey(name)) return written == null ? null : written.Split('⏎')[0]; var keep = all.ToList(); var called = keep.Select(x => x.Called).ToList(); Sheet s = null; try { s = Fetch(name); } finally { all.Clear(); all.AddRange(keep); for (int i = 0; i < keep.Count; i++) keep[i].Called = called[i]; }
            return s == null || s.List || s.Unnamed ? null : string.Join(",", s.Top ?? s.Head);
        }

        /// <summary>The table in hand under the heading that the goal gives: its columns in that order, and figures alone where the heading says what they are in. Null when that cannot be told, or when nothing is there.</summary>
        public string Laid(string name, string heading, out string how)
        {
            how = null; var want = heading.Split(',').Select(x => x.Trim()).ToArray(); bool last = itself.IsMatch(name) && !taken.ContainsKey(name); var tries = new List<Sheet>(); if (last)
            {
                if (written == null || Regex.IsMatch(name, "^(结果|result)$", RegexOptions.IgnoreCase) && !(Got.ContainsKey("") && Got[""].Length > 0 && written.EndsWith(Got[""], StringComparison.Ordinal))) return null; tries.Add(Seen1(written)); var l = all.Count == 0 ? null : Latest1(); if (l != null && !l.List) tries.Add(l);
            }
            else { var keep = all.ToList(); var called = keep.Select(x => x.Called).ToList(); try { tries.Add(Fetch(name)); } finally { all.Clear(); all.AddRange(keep); for (int i = 0; i < keep.Count; i++) keep[i].Called = called[i]; } }
            foreach (var s in tries)
            {
                bool[] money; if (s == null || s.List || s.There != 0 || s.Rows.Count == 0) continue; var at = Meant1(s, want, all, out money); if (at == null) continue; bool bare = Regex.IsMatch(Goal, "只(?:写|要|留|填)(?:纯)?数字|纯数字|不(?:带|要|写)(?:单位|符号|货币)"); decimal v; int z;
                for (int i = 0; i < want.Length; i++) { int c = at[i]; if (!money[i] && bare && s.Rows.All(r => r[c].Trim().Length == 0 || Worth1(r[c], out v, out z))) money[i] = true; }
                Func<string, string> cell = x => x.IndexOf(',') >= 0 || x.IndexOf('"') >= 0 ? "\"" + x.Replace("\"", "\"\"") + "\"" : x; var o = new List<string> { string.Join(",", want) }; o.AddRange(s.Rows.Select(r => string.Join(",", at.Select((c, i) => cell(money[i] ? Figure(r[c]) : r[c].Trim())))));
                how = "按目标的第一行排的：" + string.Join("，", want.Select((w, i) => w + (s.Head[at[i]] == w ? "" : "←" + s.Head[at[i]]) + (money[i] ? "（只留数字）" : ""))); return string.Join("⏎", o);
            }
            foreach (var s in tries) { string six = s == null || s.List || s.There != 0 || s.Rows.Count == 0 ? null : Laid6(s, want, out how); if (six != null) return six; } return null;
        }

        /// <summary>For whoever wrote the wrong table: which one has the columns of the heading.</summary>
        public string Fits(string heading)
        {
            var want = heading.Split(',').Select(x => x.Trim()).ToArray(); var hit = all.LastOrDefault(s => s.Called != null && s.Rows.Count > 0 && s.Head.Length == want.Length && Enumerable.Range(0, want.Length).All(i => string.Equals(s.Head[i], want[i], StringComparison.OrdinalIgnoreCase))); return hit == null ? "" : "。{" + hit.Called + "} 正是这几列，写 type {" + hit.Called + "}，第一行会自动带上，后面要加合计就再加一行";
        }

        /// <summary>How many cells a line of a .csv has.</summary>
        public static int Count1(string line) { return Cells(line, ',').Length; }

        /// <summary>1,000 Places to See is one cell. Whoever types such a row into a .csv by hand forgets its quotation marks.</summary>
        public string Quoted(string text)
        {
            if (text.IndexOf(',') < 0) return text; var cells = all.Where(s => !s.List).SelectMany(s => s.Rows).SelectMany(r => r).Where(c => c.Length > 3 && c.Length < 300 && c.IndexOf(',') > 0 && c.IndexOf('"') < 0 && c.Any(char.IsLetter)).Distinct().OrderByDescending(c => c.Length).Take(300).ToList(); if (cells.Count == 0) return text;
            return string.Join("⏎", text.Split('⏎', '\n').Select(l =>
            {
                foreach (var c in cells) { int at = l.IndexOf(c, StringComparison.Ordinal), end = at + c.Length; if (at < 0 || at > 0 && l[at - 1] != ',' || end < l.Length && l[end] != ',' || at == 0 && end == l.Length || l.Substring(0, at).Count(x => x == '"') % 2 == 1) continue; l = l.Substring(0, at) + "\"" + c + "\"" + l.Substring(end); } return l;
            }));
        }

        /// <summary>Lines that mix up two rows of a table, and names that do not meet a condition the goal sets. Null when nothing is wrong, or when it cannot be told. own: the lines were typed by hand.</summary>
        public string Crossed(string text, string goal, bool own)
        {
            var lines = text.Replace('⏎', '\n').Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Where(l => l.Trim().Length > 0).ToList(); string nth9 = Placed9(lines); if (nth9 != null) return nth9; if (lines.Count < 2 || lines.Count > 400) return null; bool list; var rows = Parse(string.Join("\n", lines), out list); Cutter = '\0'; Oddities = 0; if (rows == null) rows = lines.Select(l => new[] { l.Trim() }).ToList();
            var read = all.Where(x => !x.Grouped && !x.List && x.There == 0 && x.Rows.Count > 2 && x.Head.Length > 1 && x.Rows.Count * x.Head.Length < 30000).GroupBy(x => string.Join("\u0001", x.Head)).Select(g => g.OrderByDescending(x => x.Rows.Count).First()).Reverse().Take(4).ToList();       // of a table that was read twice the longer one: the other is a part of it
            foreach (var s in read) { string bad = (own && rows[0].Length > 1 ? Mingled(rows, s) : null) ?? Stray(rows, s, goal); if (bad != null) return bad; } return null;
        }

        static readonly Regex nth9 = new Regex(@"^\s*[【\[(（]?第\s*(?<n>\d{1,4}|[一二三四五六七八九十]{1,3})\s*(?<u>段|条|行|节|首|篇|句)[】\])）]?\s*[：:、.．,，]?\s*(?<t>\S.{7,})$");
        /// <summary>第3段：雨从下午… where the text says that it is the second: the number does not go with the words. Null when that cannot be told.</summary>
        string Placed9(List<string> lines)
        {
            var said = lines.Select(l => nth9.Match(l)).Where(m => m.Success).ToList(); if (said.Count == 0 || said.Count > 60) return null; Func<string, string> bare = x => Regex.Replace(x, @"\s+", ""); var texts9 = new[] { Exact, Text }.Concat(taken.Values.Select(d => d.ContainsKey("") ? d[""] : "")).Where(x => x != null && x.Length > 40).Select(x => x.Replace("\r\n", "\n").Replace('⏎', '\n')).Where(x => !nth9.IsMatch(x.Split('\n')[0])).Distinct().Take(12).ToList();
            foreach (var m in said)
            {
                string w = m.Groups["n"].Value, start = bare(m.Groups["t"].Value); int n; if (!int.TryParse(w, out n)) { const string num = "一二三四五六七八九"; n = w == "十" ? 10 : w[0] == '十' ? 10 + num.IndexOf(w[1]) + 1 : w.EndsWith("十", StringComparison.Ordinal) ? (num.IndexOf(w[0]) + 1) * 10 : w.Length == 3 ? (num.IndexOf(w[0]) + 1) * 10 + num.IndexOf(w[2]) + 1 : num.IndexOf(w[0]) + 1; } if (start.Length > 24) start = start.Substring(0, 24); bool found = false, right = false; int at = 0;
                foreach (var t in texts9) foreach (var parts in new[] { Regex.Split(t.Trim('\n'), @"\n[ \t　]*\n\s*"), t.Split('\n').Where(l => l.Trim().Length > 0).ToArray() }) { if (parts.Length < 2) continue; for (int i = 0; i < parts.Length; i++) if (bare(parts[i]).StartsWith(start, StringComparison.Ordinal)) { found = true; if (i + 1 == n) right = true; else if (at == 0) at = i + 1; } }
                if (found && !right) return "「" + Scene.Cut(m.Groups["t"].Value, 24) + "」在原文里是第 " + at + " " + m.Groups["u"].Value + "，不是第 " + n + " " + m.Groups["u"].Value;
            }
            return null;
        }

        string Mingled(List<string[]> rows, Sheet s)
        {
            int p0 = -1, k0 = -1, most = 1, z; decimal v; Dictionary<string, int> at = null; for (int k = 0; k < s.Head.Length; k++)
            {
                var seen = new Dictionary<string, int>(); bool twice = false; for (int i = 0; i < s.Rows.Count && !twice; i++) { string f = Flat(s.Rows[i][k]); if (f.Length == 0) continue; if (seen.ContainsKey(f)) twice = true; else seen[f] = i; } if (twice || seen.Count * 10 < s.Rows.Count * 9 || s.Rows.Take(5).All(r => Worth1(r[k], out v, out z))) continue;
                for (int p = 0; p < rows[0].Length; p++) { int hits = rows.Count(r => p < r.Length && seen.ContainsKey(Flat(r[p]))); if (hits > most) { most = hits; p0 = p; k0 = k; at = seen; } }
            }
            if (k0 < 0 || most * 10 < (rows.Count - 1) * 6) return null; var keys = new HashSet<string>(rows.Where(r => p0 < r.Length).Select(r => Flat(r[p0]))); var about = new Dictionary<string, List<string>>();       // all that any table says about each name
            foreach (var r in all.SelectMany(x => x.Rows)) foreach (var c in r) { string f = Flat(c); if (!keys.Contains(f)) continue; List<string> l; if (!about.TryGetValue(f, out l)) about[f] = l = new List<string>(); l.AddRange(r); }
            foreach (var r in rows)
            {
                int i; if (p0 >= r.Length || !at.TryGetValue(Flat(r[p0]), out i)) continue; List<string> mine; if (!about.TryGetValue(Flat(r[p0]), out mine)) continue; string name = r[p0].Trim().Trim('"');
                for (int q = 0; q < r.Length; q++)
                {
                    string cell = r[q].Trim(); if (q == p0 || Flat(cell).Length < 2 || mine.Any(c => Same2(c, cell)) || Worth1(cell, out v, out z) && cell.Count(char.IsDigit) < 3) continue;
                    for (int d = 0; d < s.Head.Length; d++)
                    {
                        if (d == k0) continue; int col = d; var where = Enumerable.Range(0, s.Rows.Count).Where(j => Same2(s.Rows[j][col], cell)).Take(2).ToList(); if (where.Count != 1 || where[0] == i) continue;
                        return "「" + name + "」这一行写的「" + cell + "」，在读到的表里是「" + s.Rows[where[0]][k0].Trim() + "」的" + s.Head[d] + "，「" + name + "」的" + s.Head[d] + "是「" + s.Rows[i][d].Trim() + "」。让程序来写就不会串行：data rows 取要的列 为 {甲}，再 type {甲}";
                    }
                }
            }
            return null;
        }

        static readonly Regex apart3 = new Regex(@"[A-Za-z]:\\[^\s，。；、：:""“”「」（）()]*|https?://\S+|(?:第一行|表头|标题行|列名)[^。；\n]*"), more1 = new Regex(@"最|超过|大于|小于|不到|不足|以上|以下|至少|至多|之前|之后|以前|以后|早于|晚于|高于|低于|多于|少于|并且|而且|同时|前\s*[\d一二三四五六七八九十两]+\s*(?![\s\d一二三四五六七八九十两]*页)");
        /// <summary>Whether the goal names this value, and not to leave it out.</summary>
        static bool Wished(string goal, string value)
        {
            var m = Regex.Match(goal, (Regex.IsMatch(value, @"^[A-Za-z0-9_\-]+$") ? @"(?<![A-Za-z0-9_\-])" + Regex.Escape(value) + @"(?![A-Za-z0-9_\-])" : Regex.Escape(value)), RegexOptions.IgnoreCase); if (!m.Success) return false; string before = goal.Substring(Math.Max(0, m.Index - 8), Math.Min(8, m.Index)), after = goal.Substring(m.Index + m.Length, Math.Min(8, goal.Length - m.Index - m.Length));
            return !Regex.IsMatch(before, "不|除|非|没|无|去掉|排除|删|剔") && !Regex.IsMatch(after, "以外|之外|除外|不要|不算|去掉|删掉|排除");
        }

        /// <summary>The goal wants what has the tag life, or what belongs to one department, and a name was written that has not.</summary>
        string Stray(List<string[]> rows, Sheet s, string goal)
        {
            string wish = apart3.Replace(goal, " "); int z; decimal v; for (int d = 0; d < s.Head.Length; d++)
            {
                int c0 = d; bool tags = tagged.IsMatch(s.Head[d]); Func<string, IEnumerable<string>> bits = x => tags ? x.Split(apart2).Select(y => y.Trim()).Where(y => y.Length > 0) : new[] { x.Trim() }; var kinds = s.Rows.SelectMany(r => bits(r[c0])).Distinct(StringComparer.OrdinalIgnoreCase).Take(800).ToList(); if (!tags && (kinds.Count < 2 || kinds.Count > 12 || kinds.Count * 2 > s.Rows.Count)) continue;
                var asked = kinds.Where(x => x.Length > 1 && x.Length <= 30 && !Worth1(x, out v, out z) && Wished(wish, x)).ToList(); if (asked.Count == 0 || asked.Count > 4) continue; var meets = new HashSet<int>(Enumerable.Range(0, s.Rows.Count).Where(i => bits(s.Rows[i][c0]).Any(b => asked.Contains(b, StringComparer.OrdinalIgnoreCase)))); if (meets.Count == 0 || meets.Count == s.Rows.Count) continue;
                int p0 = -1, k0 = -1, most = 1; Dictionary<string, List<int>> at = null; for (int k = 0; k < s.Head.Length; k++)
                {
                    if (k == d) continue; var seen = new Dictionary<string, List<int>>(); for (int i = 0; i < s.Rows.Count; i++) { string f = Flat(s.Rows[i][k]); if (f.Length == 0) continue; List<int> l; if (!seen.TryGetValue(f, out l)) seen[f] = l = new List<int>(); l.Add(i); } if (s.Rows.Take(5).All(r => Worth1(r[k], out v, out z))) continue;
                    for (int p = 0; p < rows[0].Length; p++) { int hits = rows.Count(r => p < r.Length && seen.ContainsKey(Flat(r[p]))); if (hits > most) { most = hits; p0 = p; k0 = k; at = seen; } }
                }
                if (k0 < 0 || most * 10 < (rows.Count - 1) * 8) continue; List<string> good = new List<string>(), odd = new List<string>(); foreach (var r in rows) { List<int> of; if (p0 >= r.Length || !at.TryGetValue(Flat(r[p0]), out of)) continue; (of.Any(meets.Contains) ? good : odd).Add(r[p0].Trim().Trim('"')); } if (good.Count == 0) continue;
                var has = new HashSet<string>(good.Concat(odd).Select(Flat)); if (at.Keys.All(has.Contains)) continue;       /* the whole table was written: nothing was picked */ var lost = meets.OrderBy(i => i).Select(i => s.Rows[i][k0].Trim()).Where(x => x.Length > 0 && !has.Contains(Flat(x))).Distinct().ToList(); string which = "「" + s.Head[d] + "」" + (tags ? "里有" : "是") + "「" + string.Join("」或「", asked) + "」";
                string how = "。让程序来挑：data rows where " + s.Head[d] + (tags ? " 包含 " : " = ") + asked[0] + " 取 " + s.Head[k0] + " 列 为 {甲}，要去重就再 data unique {甲} 为 {乙}，然后 type {乙}";
                if (odd.Count > 0 && odd.Count <= good.Count) return "目标要的是" + which + "的，表里 " + string.Join("、", odd.Distinct().Take(6)) + " 没有这一条，不该写进来" + (lost.Count > 0 ? "；有这一条却没写到的是 " + string.Join("、", lost.Take(8)) : "") + how;
                if (odd.Count == 0 && lost.Count > 0 && tags && asked.Count == 1 && !more1.IsMatch(wish)) return "目标要的是" + which + "的，表里还有 " + string.Join("、", lost.Take(8)) + " 也是，没有写到" + how;
            }
            return null;
        }

        Sheet colOf; int colAt; string colIn;       // the column that a replacement is made in, and what its table is called
        /// <summary>data replace £ => 空 in {书.价格}: only in this column.</summary>
        bool Columned(string of)
        {
            colOf = null; int dot = of.IndexOfAny(new[] { '.', '．' }); if (dot < 1) return false; string name = of.Substring(0, dot).Trim(), col = of.Substring(dot + 1).Trim(); bool last = itself.IsMatch(name) && !taken.ContainsKey(name); if (!last && !taken.ContainsKey(name) && !all.Any(x => x.Called == name)) return false;
            var s = last ? all.LastOrDefault(x => !x.List && !x.Grouped) : Fetch(name); string head = s == null || s.List ? null : Nearest(s.Head, col); if (head == null) return false; colOf = s; colAt = Array.IndexOf(s.Head, head); colIn = name; return true;
        }

        /// <summary>The new values take the place of the old column, or stand beside it under a name of their own.</summary>
        string Recolumn(string[] values, string name, string told)
        {
            var s = colOf; string of = colIn, head = name ?? s.Head[colAt]; colOf = null; if (name != null) { int dot6 = name.IndexOfAny(new[] { '.', '．' }); if (dot6 > 0 && name.Substring(0, dot6).Trim() == of) head = name = name.Substring(dot6 + 1).Trim(); } int at = Array.FindIndex(s.Head, h => string.Equals(h, head, StringComparison.OrdinalIgnoreCase)); bool fresh = at < 0; if (fresh) at = s.Head.Length; int put = at;
            var made = new Sheet { From = s.From, Cut = s.Cut, Odd = s.Odd, There = s.There, Joined = true, Unnamed = s.Unnamed, Head = fresh ? s.Head.Concat(new[] { head }).ToArray() : s.Head, Top = !fresh || s.Top == null ? s.Top : s.Top.Concat(new[] { head }).ToArray() };
            for (int i = 0; i < s.Rows.Count; i++) { var r = (fresh ? s.Rows[i].Concat(new[] { "" }) : s.Rows[i]).ToArray(); r[put] = values[i].Trim(); made.Rows.Add(r); } if (s.Joined) all.Remove(s); all.Add(made); var t = Table(made); Keep(made, t, t.Select("", "[" + Nr + "]"), string.Join("⏎", made.Rows.Select(r => r[put]))); string own = Got[""];
            if (!itself.IsMatch(of) || taken.ContainsKey(of)) { var whole = new Dictionary<string, string>(Got); whole[""] = written; taken[of] = whole; manifold.Remove(of); foreach (var x in all) if (x.Called == of) x.Called = null; made.Called = of; } if (name != null) { taken[name] = new Dictionary<string, string> { { "", own } }; manifold.Remove(name); }
            return told + "。" + (fresh ? "新的一列叫「" + head + "」，加进" : "「" + head + "」这一列换好了，在") + (itself.IsMatch(of) ? "表里" : " {" + of + "} 里") + "：" + string.Join("；", made.Rows.Take(8).Select(r => string.Join(" | ", r))) + (made.Rows.Count > 8 ? "；……" : "");
        }

        /// <summary>{人民币} that was worked out for every row of {书} is a column of that table: calc goes on with it row by row.</summary>
        string Owned(string f)
        {
            return Regex.Replace(f, @"\{\s*([^{}.．]{1,24}?)\s*\}", m => { string n = m.Groups[1].Value; Dictionary<string, string> held; if (itself.IsMatch(n) || !taken.TryGetValue(n, out held) || held[""].IndexOf('⏎') < 0) return m.Value; int lines = held[""].Split('⏎').Length; var s = all.LastOrDefault(x => x.Called != null && x.Called != n && x.Head.Contains(n) && x.Rows.Count == lines); return s == null ? m.Value : "{" + s.Called + "." + n + "}"; });
        }

        Sheet sorted1, sortedOf;       // the last table in the order it was asked for
        static readonly Regex ordered5 = new Regex("在最?前(?![面方])|从[大多高早新前]到[小少低晚旧后]|从[小少低晚旧]到[大多高早新]|升序|降序|倒序|排序|排列|排好|按[^，。；]{1,20}排|先后|排名|名次|sorted|order", RegexOptions.IgnoreCase);

        /// <summary>A table was put in order, and that was given no name of its own. When the goal wants an order at all, the table itself stands like that from now on: whoever sorts {甲} and then writes {甲} means the sorted one.</summary>
        public string Stay1()
        {
            var s = sortedOf; if (sorted1 == null || s == null || string.IsNullOrEmpty(s.Called) || !all.Contains(s) || !ordered5.IsMatch(Goal)) return null; string of = s.Called, text = Held(of); var was = s.Rows.ToList(); var now = sorted1.Rows.ToList(); if (was.Count != now.Count || was.SequenceEqual(now)) return null;
            if (text != null && taken[of].ContainsKey("")) { var lines = text.Split('\n').Where(l => l.Trim().Length > 0).ToList(); int above = lines.Count - was.Count; if (above == 0 || above == 1) taken[of][""] = string.Join("⏎", lines.Take(above).Concat(now.Select(r => lines[above + was.IndexOf(r)]))); foreach (var k in taken[of].Keys.Where(x => x.Length > 0).ToList()) { int c = Array.IndexOf(s.Head, k); if (c >= 0 && taken[of][k].Split('、').Length == was.Count) { var cells = taken[of][k].Split('、'); taken[of][k] = string.Join("、", now.Select(r => cells[was.IndexOf(r)])); } } }
            s.Rows.Clear(); s.Rows.AddRange(now); s.Made = null; sorted1 = null; return "。{" + of + "} 也按这个顺序排好了";
        }

        /// <summary>Under 英镑 stand figures, and not £ once more. text: rows that are about to be typed, with the heading on top or below a heading that is there already.</summary>
        public string Unsigned5(string text, string heading)
        {
            var lines = text.Split('⏎').ToList(); if (heading == null || lines.All(l => l.Trim().Length == 0)) return text; var want = heading.Split(',').Select(x => x.Trim()).ToArray(); var at = Enumerable.Range(0, want.Length).Where(i => coins.Any(c => c[0] == want[i])).ToList(); if (at.Count == 0) return text;
            bool list; var rows = lines.Select(l => l.Trim().Length == 0 ? null : Parse(want.Length > 1 ? string.Join(",", want.Select((x, i) => "c" + i)) + "\n" + l : l, out list)).ToList(); Cutter = '\0'; Oddities = 0; decimal v; int z; var body = rows.Where(r => r != null && r.Count == 2 && r[1].Length == want.Length).ToList(); if (body.Count == 0) return text;
            for (int k = 0; k < lines.Count; k++)
            {
                var r = rows[k]; if (r == null || r.Count != 2 || r[1].Length != want.Length) continue; var cells = r[1].ToArray(); bool any = false; foreach (int i in at) { string sign = coins.First(c => c[0] == want[i])[1], x = cells[i].Trim(); if (x.Length > 0 && x.IndexOfAny(sign.ToCharArray()) >= 0 && Worth1(x, out v, out z)) { cells[i] = Figure(x); any = true; } }
                if (any) lines[k] = string.Join(",", cells.Select(x => x.IndexOf(',') >= 0 || x.IndexOf('"') >= 0 ? "\"" + x.Replace("\"", "\"\"") + "\"" : x));
            }
            return string.Join("⏎", lines);
        }

        /// <summary>In the middle of a loop over files or rows {合同.金额} means the row of the one whose turn it is, and not the whole column. Null when no single row belongs to it.</summary>
        public string Mine5(string of, string col, IDictionary<string, string> now)
        {
            var s = all.LastOrDefault(x => x.Called == of); if (s == null || s.List || s.Rows.Count < 2) return null; bool bare = Regex.IsMatch(col, @"[.．]数字$"); if (bare) col = Regex.Replace(col, @"[.．]数字$", ""); string head = Nearest(s.Head, col); int c = head == null ? -1 : Array.IndexOf(s.Head, head); if (c < 0) return null;
            foreach (var key in new[] { "文件名", "路径", "名字", "名称", "值" }.Concat(now.Keys).Distinct()) { string x; if (!now.TryGetValue(key, out x) || (x = x.Trim()).Length < 2) continue; var hits = s.Rows.Where(r => r.Any(y => string.Equals(y.Trim(), x, StringComparison.OrdinalIgnoreCase))).Take(2).ToList(); if (hits.Count == 1) return bare ? Figure(hits[0][c]) : hits[0][c].Trim(); }
            return null;
        }
        void Arranged(Sheet s, IEnumerable<string[]> rows) { sortedOf = s; sorted1 = new Sheet { From = s.From, Head = s.Head, List = s.List, Cut = s.Cut, Top = s.Top, There = s.There, Unnamed = s.Unnamed }; sorted1.Rows.AddRange(rows); }
        /// <summary>The rows that were asked for last, in the order they were given.</summary>
        Sheet Latest1() { var last = all.LastOrDefault(x => !x.Grouped); return just && chosen != null ? chosen : sorted1 != null && last == sortedOf ? sorted1 : last ?? all.LastOrDefault(); }

        static readonly Regex hole1 = new Regex(@"\{\s*「?([^{}⏎]{1,48}?)」?\s*\}"), number1 = new Regex(@"\s*[.．]\s*(?:数字|数值|数|number|num)$", RegexOptions.IgnoreCase);
        static readonly Regex alone7 = new Regex(@"^\s*\{[^{}]+\}\s*$"), inline7 = new Regex("顿号|逗号(?:隔开|分隔|分开|连)|用\\s*[「“\"'][、，,；;][」”\"']|写成一行|放在一行|同一行|一行里");
        /// <summary>type 书名,价格⏎{书.名称},{书.价格.数字}: a line with several columns of one table in it is written once for every row. Null for a line of any other kind.</summary>
        List<string> Rowed(string line, bool quote)
        {
            var holes = hole1.Matches(line).Cast<Match>().Select(m => m.Groups[1].Value.Trim()).ToList(); if (holes.Count == 1 && alone7.IsMatch(line) && holes[0].IndexOfAny(new[] { '.', '．' }) > 0 && !taken.ContainsKey(holes[0]) && !inline7.IsMatch(Goal))       // {李.标题} with nothing else on its line: one line for each
            {
                var v7 = number1.IsMatch(holes[0]) ? null : Values(holes[0]); if (v7 != null && v7.Count > 1) return v7;
            }
            if (holes.Count < 2) return null; var bare = holes.Select(h => number1.Replace(h, "")).ToList(); Sheet s = null; string of = null;
            foreach (var h in bare) { int dot = taken.ContainsKey(h) ? -1 : h.IndexOfAny(new[] { '.', '．' }); if (dot < 1) continue; string name = h.Substring(0, dot).Trim(); bool last = itself.IsMatch(name) && !taken.ContainsKey(name); if (!last && !taken.ContainsKey(name) && !all.Any(x => x.Called == name)) continue; if (of != null && of != name) return null; of = name; }
            if (of != null) { if (!itself.IsMatch(of) || taken.ContainsKey(of)) { var keep = all.ToList(); var called = keep.Select(x => x.Called).ToList(); try { s = Fetch(of); } finally { all.Clear(); all.AddRange(keep); for (int i = 0; i < keep.Count; i++) keep[i].Called = called[i]; } } else s = Latest1(); } else { s = all.Count == 0 ? null : Latest1(); if (s != null && !bare.All(h => s.Head.Contains(h) || taken.ContainsKey(h) && taken[h][""].IndexOf('⏎') < 0)) s = null; if (s != null && bare.All(h => taken.ContainsKey(h) && taken[h][""].IndexOf('⏎') < 0)) return null; }
            if (s == null && of != null) return null; var cols = new List<List<string>>(); int n = s == null ? 0 : s.Rows.Count;
            for (int i = 0; i < holes.Count; i++)
            {
                string h = bare[i], col = h; Dictionary<string, string> held; bool own = taken.TryGetValue(h, out held); if (!own && of != null && h.StartsWith(of, StringComparison.Ordinal) && h.Length > of.Length) col = h.Substring(of.Length).TrimStart(' ', '.', '．'); int c = s == null || own && s.Called != of && !s.Head.Contains(h) ? -1 : Array.IndexOf(s.Head, (own ? s.Head.FirstOrDefault(x => x == h) : Nearest(s.Head, col)) ?? "\u0001");
                if (own && held[""].IndexOf('⏎') < 0) { cols.Add(null); continue; } List<string> l; if (c >= 0) l = s.Rows.Select(r => r[c].Trim()).ToList(); else if (own && s == null) l = held[""].Split('⏎').ToList(); else if (own) throw new Miss("{" + h + "} 和 {" + (of ?? "表格") + "} 的行对不上号，不能一行行配起来。先把它算成同一张表的一列，再写 {" + (of ?? "表格") + "." + h + "}"); else return null;
                if (n == 0) n = l.Count; if (l.Count != n) return null; if (number1.IsMatch(holes[i])) l = l.Select(Figure).ToList(); cols.Add(l);
            }
            if (n < 2 || cols.Count(x => x != null) < 2) return null; var o = new List<string>(); for (int k = 0; k < n; k++) { int at = 0, row = k; o.Add(hole1.Replace(line, m => { var l = cols[at++]; if (l == null) return m.Value; string v = l[row]; return quote && (v.IndexOf(',') >= 0 || v.IndexOf('"') >= 0) ? "\"" + v.Replace("\"", "\"\"") + "\"" : v; })); } return o;
        }
        /// <summary>How many rows the last text was written out for.</summary>
        public int Spread;
        public string Rowed1(string text, bool quote) { Spread = 0; if (text.IndexOf('{') < 0) return text; return string.Join("⏎", text.Split('⏎').SelectMany(l => { var r = Rowed(l, quote); if (r == null) return new List<string> { l }; Spread = r.Count; return r; })); }

        /// <summary>{表.新名} where {表} is a text that was read: its column of that name.</summary>
        string Piece(string name, string k)
        {
            var from = taken[name]; if (from.Count < 2 && from[""].IndexOf('⏎') > 0) { var l = Values(name + "." + k); if (l != null && l.Count > 1) return string.Join("、", l); } return Part(from, name, k);
        }
    }

    sealed partial class Body
    {
        readonly List<KeyValuePair<string, string>> owed = new List<KeyValuePair<string, string>>(); readonly HashSet<string> dunned = new HashSet<string>(), deeds = new HashSet<string>();
        static readonly Regex byhand1 = new Regex(@"重命名|改名|粘贴|移动到|复制到|剪切|解压|压缩|rename|paste|\bcut\b|move to|copy to|extract", RegexOptions.IgnoreCase), naming2 = new Regex(@"改名|重命名|改成新名|\brename\b", RegexOptions.IgnoreCase);

        /// <summary>Files that were to be renamed, moved or copied: a step that was refused stays owed until one of that kind has worked.</summary>
        void Count1(Act a, Outcome o)
        {
            if (a.Verb == "rename" || a.Verb == "move" || a.Verb == "copy" || a.Verb == "shortcut" || a.Verb == "zip" || a.Verb == "unzip" || a.Verb == "mkdir") { if (o.Ok) { deeds.Add(a.Verb); owed.RemoveAll(x => x.Key == a.Verb); } else if (!owed.Any(x => x.Value == a.Raw)) owed.Add(new KeyValuePair<string, string>(a.Verb, a.Raw)); return; }
            if (o.Ok && (a.Verb == "drag" || a.Verb == "key" && Regex.IsMatch(a.Text, @"\bf2\b|ctrl\+[vx]\b", RegexOptions.IgnoreCase) || (a.Verb == "click" || a.Verb == "double" || a.Verb == "right") && byhand1.IsMatch(a.Target))) { owed.Clear(); deeds.Add("rename"); deeds.Add("move"); deeds.Add("copy"); }
        }

        /// <summary>What the goal wants done with files and what no step has done. Said once: whoever knows better may still finish.</summary>
        public string Owed()
        {
            if (Free) return null; var left = owed.Where(x => dunned.Add(x.Value)).ToList(); if (left.Count > 0) return "「" + string.Join("」、「", left.Take(3).Select(x => Yanzi.Scene.Cut(x.Value, 160))) + "」当时没有做成，之后也没有再做。目标要的就是它时，先把它做成";
            string wish = Regex.Replace(Goal, @"[A-Za-z]:\\[^\s，。；、：:""“”「」（）()]*|[^\s，。；、「」]*\.\w{2,4}\b", " "); if (!deeds.Contains("rename") && naming2.IsMatch(wish) && wish.Contains("文件") && !Regex.IsMatch(wish, "如果|要是|假如|是否|不要改名|不改名|别改名") && dunned.Add("rename")) return "目标要改名，到现在没有一个文件改过名"; return null;
        }

        /// <summary>For the check at the end: it reads a long list of steps, and one line that says 没做成 is easily missed.</summary>
        public string Debts { get { return owed.Count == 0 || Free ? "" : "\n程序记着，这几步没有做成，之后也没有再做：「" + string.Join("」、「", owed.Take(5).Select(x => Yanzi.Scene.Cut(x.Value, 200))) + "」。目标要的就是它们时，算没做到，不管操作的人怎么说。"; } }

        static readonly Regex places1 = new Regex(@"(?:保留|精确到|四舍五入(?:到|保留)?|取到?|舍入到)\s*(?:小数点后)?\s*(?<n>[0-6零一两二三四])\s*位(?:小数)?|(?<n>保留整数|取整|四舍五入到整数|精确到个位)");
        /// <summary>人民币……保留两位小数, says the goal: a column or a sum of that name is rounded like that from the start.</summary>
        string Rounding(string text)
        {
            if (Goal.Length == 0) return text; var m = naming.Match(text); if (!m.Success) return text; string f = m.Groups[1].Value.Trim(), full5 = m.Groups[2].Value.Trim(), name = full5.Substring(full5.LastIndexOfAny(new[] { '.', '．' }) + 1).Trim(); if (name.Length < 2 || Regex.IsMatch(f, "round|四舍五入|保留|取整|精确", RegexOptions.IgnoreCase) || !Regex.IsMatch(f, @"[*/×÷]")) return text; var parts = Regex.Split(Goal, @"[。；;\n]");
            for (int i = 0; i < parts.Length; i++) { if (parts[i].IndexOf(name, StringComparison.Ordinal) < 0) continue; var p = places1.Match(parts[i]); if (!p.Success && i + 1 < parts.Length && Regex.IsMatch(parts[i + 1], @"^\s*(?:结果|都|均|全部|数字)?\s*(?:保留|精确|四舍五入|取整)")) p = places1.Match(parts[i + 1]); if (!p.Success || !Meant2(parts[i], parts[i].IndexOf(p.Value, StringComparison.Ordinal), name)) continue; string n = p.Groups["n"].Value; return f + (n.Length > 1 ? " 取整" : " 保留" + n + "位小数") + " 为 {" + full5 + "}"; } return text;
        }

        /// <summary>金额 = 数量 × 单价，保留两位小数 speaks of 金额, and not of 数量. at: where the words about the places begin, -1 when they are in the next sentence.</summary>
        bool Meant2(string sentence, int at, string name)
        {
            string front = at < 0 ? sentence : sentence.Substring(0, at); if (Regex.IsMatch(front, @"(?:都|均|全部|一律)\s*$") || at < 0) return true; var said = Regex.Split(front, "[，,（(]").Select(x => x.Trim()).Where(x => Regex.IsMatch(x, @"\p{L}") && !Regex.IsMatch(x, "^(?:结果|并|再|然后|最后|数字)+$")).ToList(); if (said.Count == 0) return true;
            var by9 = said.Where(x => x.IndexOf(name, StringComparison.Ordinal) >= 0).ToList(); if (by9.Count > 0 && by9.All(x => Regex.Matches(x, @"(?<by>(?:按照?|用|以|根据|依照?|照|乘以?|除以|[*/×÷])\s*[「“]?)?" + Regex.Escape(name)).Cast<Match>().All(y => y.Groups["by"].Success))) return false;       // 按现汇买入价算……，写到 x.txt，只写数字，保留两位小数
            string last = said[said.Count - 1]; int eq = last.IndexOf('='); string left = eq > 0 ? last.Substring(0, eq) : last; /* 按现汇买入价算……保留两位小数: what it is worked out with is not what is rounded */ var uses9 = Regex.Matches(left, @"(?<by>(?:按照?|用|以|根据|依照?|照|乘以?|除以|[*/×÷])\s*[「“]?)?" + Regex.Escape(name)); if (uses9.Count > 0 && uses9.Cast<Match>().All(x => x.Groups["by"].Success)) return false; var heads = heading1.Matches(Goal).Cast<Match>().SelectMany(x => x.Groups["h"].Value.Split(',')).Select(x => x.Trim()).Where(x => x.Length > 1).ToList(); return !heads.Any(h => left.Contains(h)) || left.IndexOf(name, StringComparison.Ordinal) >= 0;
        }

        /// <summary>Whether what is typed now goes into a .csv.</summary>
        bool Tabular1()
        {
            var front = Windows.Describe(Native.GetForegroundWindow()); if (!string.Equals(front.App, "notepad", StringComparison.OrdinalIgnoreCase)) return false; var m = Regex.Match(front.Title, @"\.(\w{1,5})(?: - |$)"); if (m.Success) return Regex.IsMatch(m.Groups[1].Value, "^(csv|tsv)$", RegexOptions.IgnoreCase); return Regex.IsMatch(Goal, @"\.csv\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(Goal, @"\.(txt|md|log)\b", RegexOptions.IgnoreCase);
        }

        /// <summary>A row that is typed for each of many begins on a line of its own.</summary>
        string Below(string text)
        {
            if (turns == null || text.IndexOf('⏎') >= 0 || lesson.Any(l => Regex.IsMatch(l, @"^\s*(?:open|save|key|fill|switch)\b", RegexOptions.IgnoreCase))) return text; var front = Windows.Describe(Native.GetForegroundWindow()); if (!string.Equals(front.App, "notepad", StringComparison.OrdinalIgnoreCase) || Dialog(front)) return text;
            var doc = reader.Focused(); string has = doc == null || doc.Kind != "文档" && doc.Kind != "输入框" ? "" : doc.Value ?? ""; return has.Length == 0 || has.EndsWith("\r", StringComparison.Ordinal) || has.EndsWith("\n", StringComparison.Ordinal) ? text : "⏎" + text;
        }

        static readonly Regex heading1 = new Regex(@"第一行\s*(?:是|为|写成?|写上|要写|放)?\s*(?:标题|表头|列名)?\s*[：:]?\s*[「“""]?(?<h>[^\s,，。；;、：:「」“”""（）()]{1,24}(?:,\s*[^\s,，。；;、：:「」“”""（）()]{1,24})+)");
        /// <summary>The heading that the goal gives for a .csv. Null when it gives none, or when there are several files and it is not said which one this is.</summary>
        string Heading1(string path)
        {
            var m = heading1.Matches(Goal).Cast<Match>().ToList(); if (m.Count == 0) return null; Func<Match, string> of = x => Regex.Replace(x.Groups["h"].Value, @"\s*,\s*", ","); int files = absent.Count(p => p.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)); if (m.Count == 1 && files <= 1) return of(m[0]);
            int at = path == null ? -1 : Goal.IndexOf(Path.GetFileName(path), StringComparison.OrdinalIgnoreCase); if (at < 0) return null; var next = m.FirstOrDefault(x => x.Index > at); if (next == null) return null; string between = Goal.Substring(at + Path.GetFileName(path).Length, next.Index - at - Path.GetFileName(path).Length); return Regex.IsMatch(between, @"\.\w{3,4}(?!\w)") ? null : of(next);
        }

        static readonly Regex whole1 = new Regex(@"^(?:(?<h>[^{}⏎]+)⏎)?\{\s*(?<of>[^{}.．]{1,24}?)\s*\}(?<rest>(?:⏎[^⏎]*)*)$");
        /// <summary>type {表格} on an empty page of a .csv whose first line the goal gives: the columns are put in that order. text: what it would be otherwise.</summary>
        string Laid1(string raw, string text, string path, out string how)
        {
            how = null; var m = whole1.Match(raw.Trim().Trim('⏎')); if (!m.Success) return text; Func<string, string> flat = l => Regex.Replace(l.Replace('，', ','), "[\\s\"]", "").ToLowerInvariant(); if (m.Groups["h"].Success) { var two9 = text.Split('⏎'); string own3 = two9.Length > 2 && two9[0].IndexOf(',') > 0 && Sheets.Count1(two9[0]) == Sheets.Count1(two9[1]) ? sheets.Top3(m.Groups["of"].Value) : null; if (two9.Length > 2 && two9[0].IndexOf(',') > 0 && (flat(two9[0]) == flat(two9[1]) || own3 != null && flat(own3) == flat(two9[1]))) text = string.Join("⏎", two9.Where((l, i) => i != 1)); }       // the heading was typed, and the table brings its own along, perhaps in other words
            string head = Heading1(path); if (head == null) return text; if (m.Groups["h"].Success && flat(m.Groups["h"].Value) != flat(head)) return text;
            var lines = text.Split('⏎', '\n').Where(l => l.Trim().Length > 0).ToList(); int n = Sheets.Count1(head); if (lines.Count > 1 && flat(lines[0]) == flat(head) && lines.All(l => Sheets.Count1(l) == n)) return text; string laid = sheets.Laid(m.Groups["of"].Value, head, out how); return laid == null ? text : laid + (m.Groups["rest"].Length > 0 ? sheets.Whole(sheets.Fill(m.Groups["rest"].Value)) : "");
        }
        /// <summary>Whether the table in hand can go into this file as it is, under the goal's heading.</summary>
        public bool Lays(string path) { if (!Regex.IsMatch(path.Trim(' ', '「', '」', '"'), @"\.csv$", RegexOptions.IgnoreCase)) return false; string how, head = Heading1(path.Trim(' ', '「', '」', '"')); return head != null && sheets.Laid("表格", head, out how) != null; }
        bool Fresh1() { if (keyed == "ctrl+a") return true; var doc = reader.Focused(); return doc != null && (doc.Kind == "文档" || doc.Kind == "输入框") && (doc.Value ?? "").Trim().Length == 0; }

        static string Flat5(string s) { return Regex.Replace((s ?? "").Replace('，', ','), "[\\s\"⏎]", "").ToLowerInvariant(); }
        /// <summary>What stands on the page that is being written.</summary>
        string Page5() { var doc = reader.Focused(); return doc != null && (doc.Kind == "文档" || doc.Kind == "输入框") ? doc.Value ?? "" : ""; }
        /// <summary>The page has the goal's heading and nothing else: what comes next are the rows.</summary>
        bool Topped5(string has, string path) { string head = Flat5(has).Length == 0 ? null : Heading1(path); return head != null && Flat5(has) == Flat5(head); }
        /// <summary>Rows that bring their heading along lose it when it is the one line that stands there already.</summary>
        static string Once5(string has, string text)
        {
            string only = has.Trim('\r', '\n', ' ', '⏎'), t = text.TrimStart('⏎'); int cut = t.IndexOf('⏎'); if (cut < 1 || only.Length < 3 || only.IndexOf(',') < 0 || only.IndexOfAny(new[] { '\r', '\n', '⏎' }) >= 0 || Flat5(t.Substring(0, cut)) != Flat5(only)) return text; return t.Substring(cut + 1);
        }

        /// <summary>A .csv begins with the heading that the goal gives, and no row has more cells than the heading.</summary>
        void Ruled(string text, string what)
        {
            if (Free || !Tabular1()) return; var lines = text.Replace('⏎', '\n').Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(l => l.Trim().TrimStart('\uFEFF')).Where(l => l.Length > 0).ToList(); if (lines.Count < 2) return; if (what == "写" && keyed != "ctrl+a") { var doc = reader.Focused(); if (doc != null && doc.Value != null && doc.Value.Trim().Length > 0) return; }       /* rows that are added to a page have no heading */ Func<string, string> flat = l => Regex.Replace(l.Replace('，', ','), "[\\s\"]", "").ToLowerInvariant(); string bad = null;
            var want = heading1.Matches(Goal).Cast<Match>().Select(m => m.Groups["h"].Value).Distinct().ToList(); int files = Regex.Matches(Goal, @"[^\s\\，。、]+\.csv\b", RegexOptions.IgnoreCase).Cast<Match>().Select(m => m.Value.ToLowerInvariant()).Distinct().Count();
            if (want.Count > 0 && files <= Math.Max(1, want.Count) + 1 && !want.Any(w => flat(w) == flat(lines[0]))) bad = "目标要第一行是「" + want[0] + "」，这里第一行是「" + Yanzi.Scene.Cut(lines[0], 80) + "」" + sheets.Fits(want[0]);
            if (bad == null) { int n = Sheets.Count1(lines[0]); if (n > 1) { var odd = lines.Skip(1).FirstOrDefault(l => Sheets.Count1(l) > n); if (odd != null) bad = "第一行有 " + n + " 格，「" + Yanzi.Scene.Cut(odd, 100) + "」这一行有 " + Sheets.Count1(odd) + " 格。格子里面有逗号的，那一格两头要加英文引号；让程序来写就不会错：type {表格}"; } }
            if (bad != null && warned.Add("ruled " + bad)) throw new Miss(bad + "。先没有" + what + "；确定原来的就对，原样再写一遍");
        }

        /// <summary>Holds an answer back once when the tables that were read say something else.</summary>
        void Across(string text, bool own, string what)
        {
            if (Free || Gate.Prompt(Windows.Describe(Native.GetForegroundWindow()))) return; string bad = sheets.Crossed(text, Goal, own); if (bad == null || !warned.Add("across " + bad)) return; throw new Miss(bad + "。先没有" + what + "；确定原来的就对，原样再写一遍");
        }

        readonly Dictionary<string, string> former = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);       // a file that these steps have renamed, and what it was called at first
        void Renamed1(string was, string now) { string first; if (!former.TryGetValue(was, out first)) first = was; else former.Remove(was); if (string.Equals(first, now, StringComparison.OrdinalIgnoreCase)) former.Remove(now); else former[now] = first; }

        /// <summary>The files of a folder by the names a list knows them under: renamed a moment ago, they still are the ones that the list speaks of.</summary>
        List<string> Known1(string dir, List<string> there, List<string> want, out int turned)
        {
            int n = 0; var known = new HashSet<string>(want.Select(v => v.Trim()), StringComparer.OrdinalIgnoreCase); var o = there.Select(f => { string was; if (known.Contains(f) || !former.TryGetValue(Path.Combine(dir, f), out was) || !string.Equals(Path.GetDirectoryName(was), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) || !known.Contains(Path.GetFileName(was))) return f; n++; return Path.GetFileName(was); }).ToList(); turned = n; return o;
        }

        /// <summary>1,000 Places,£26.08,239.936: a comma between figures may belong to a number or stand between two cells. True when there is a way to read it in which every figure is known.</summary>
        static bool Either(string line, string all)
        {
            var at = Regex.Matches(line, @"(?<=\d),(?=\d{3})").Cast<Match>().Select(m => m.Index).ToList(); if (at.Count == 0 || at.Count > 7) return false; var known = new Dictionary<string, bool>(); Func<string, bool> stands = f => { bool ok; if (!known.TryGetValue(f, out ok)) known[f] = ok = Stands(f, all); return ok; };
            for (int way = 1; way < 1 << at.Count; way++) { var c = line.ToCharArray(); for (int i = 0; i < at.Count; i++) if ((way >> i & 1) == 1) c[at[i]] = ' '; if (Figures(new string(c)).All(stands)) return true; } return false;
        }
    }
}
