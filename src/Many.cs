using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Yanzi
{
    /// <summary>One of many things that are to be treated alike: a file, a line, a row, or all the rows of one kind.</summary>
    sealed class Turn { public string Name = ""; public readonly Dictionary<string, string> Values = new Dictionary<string, string>(); public object Rows; }

    /// <summary>
    /// The same thing for many. A set of small files becomes one table, a sum is worked out for every row, and what has been done once is done again for all the others:
    /// the model shows the way with the first one, and only the names change for the rest.
    /// </summary>
    sealed partial class Sheets
    {
        static readonly Regex member = new Regex(@"(?<=(?:\bwhere|\band|\bor|并且|而且|或者|且|或|[(（])\s*)(?<c>\[[^\]]+\]|「[^」]+」|[^\s'""(（){}\[\]=<>，,]+?)\s*(?<not>\bnot\b\s*|不)?(?:\bin\b|属于|在)\s*(?:[(（\[【]\s*(?<l>(?:'[^']*'|""[^""]*""|「[^」]*」|[^()（）\[\]【】{}])+?)\s*[)）\]】]|\{\s*(?<of>[^{}]{1,40}?)\s*\})", RegexOptions.IgnoreCase);
        static readonly Regex one1 = new Regex(@"'(?<v>[^']*)'|""(?<v>[^""]*)""|「(?<v>[^」]*)」|(?<v>[^,，、;；'""「」]+)"), cell1 = new Regex(@"\{\s*(?<of>[^{}.．]{1,24}?)\s*[.．]\s*(?<col>[^{}]{1,40}?)\s*\}"), itself = new Regex("^(结果|result|表格|表|table)$", RegexOptions.IgnoreCase);

        /// <summary>原名 in (甲, 乙) and 原名 not in {缺.乙}: one comparison for each value. The words need no quotes, and the list may come from an earlier result.</summary>
        string Among(string query)
        {
            return member.Replace(query, m =>
            {
                List<string> values; if (m.Groups["of"].Success) { values = Values(m.Groups["of"].Value); if (values == null) return m.Value; }
                else { if (Inside(query, m.Index)) return m.Value; values = one1.Matches(m.Groups["l"].Value).Cast<Match>().Select(x => x.Groups["v"].Value.Trim()).Where(x => x.Length > 0).ToList(); }
                bool not = m.Groups["not"].Success; if (values.Count == 0) return not ? "'a' = 'a'" : "'a' = 'b'"; return "(" + string.Join(not ? " AND " : " OR ", values.Distinct().Take(500).Select(v => m.Groups["c"].Value + (not ? " <> '" : " = '") + v.Replace("'", "’") + "'")) + ")";
            });
        }

        static readonly Regex kinds1 = new Regex(@"^(?:group|split|分组|拆分|分开)\s*(?:\{\s*(?<of>[^{}]{1,24}?)\s*\})?\s*(?:\bby\b|按照?|\bper\b)\s*(?<by>[^\s{},，]{1,24})\s*(?:分组|分开|来分)?$|^按照?\s*(?<by>[^\s{},，]{1,24}?)\s*(?:分组|分开)$", RegexOptions.IgnoreCase);
        static readonly Regex first1 = new Regex(@"^(?<p>rows|list|select)\s*[，,]?\s*(?<c>(?:只)?(?:取出?|返回|输出|显示|列出|保留)\s*[^<>=']+?)\s*(?:列|栏|字段)?\s*[，,]?\s+(?<r>(?:where|sort|order|from)\b.*)$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        readonly List<string> bared = new List<string>();       // the columns of which only the number is wanted

        /// <summary>The ways a model writes a question that mean the same as the plain one: `列` in backquotes, a list of values in brackets, 金额.数字, the columns named before the condition.</summary>
        string Tidy(string query)
        {
            query = Regex.Replace(query.Replace("`", ""), @"^(?<v>rows|list|select|sort|count|unique|max|min|avg|sum|add)\s+(?:(?:from|in|of|on|从|对)\s*)?(?<t>\{[^{}.]{1,24}\})(?:\s+(?=\S)|\s*$)", "${t} ${v} ", RegexOptions.IgnoreCase); query = Among(query); query = bare1.Replace(query, m => { if (Inside(query, m.Index) || all.Any(x => x.Head.Contains(m.Value.Trim()))) return m.Value; if (!Regex.IsMatch(query.Substring(0, m.Index), @"\bwhere\b(?!.*(?:取|只要|\bselect\b|\bsort\b))", RegexOptions.IgnoreCase | RegexOptions.Singleline)) bared.Add(m.Groups["c"].Value); return m.Groups["c"].Value; });
            var early = first1.Match(query); return early.Success ? early.Groups["p"].Value + " " + early.Groups["r"].Value.Trim() + " " + early.Groups["c"].Value.Trim() + " 列" : query;
        }

        /// <summary>The values a name stands for: the cells of one column, or the lines of a list. Null when it is a whole table, or nothing at all.</summary>
        public List<string> Values(string of)
        {
            var keep = all.ToList(); var called = keep.Select(x => x.Called).ToList(); try
            {
                int dot = taken.ContainsKey(of) ? -1 : of.IndexOfAny(new[] { '.', '．' }); string name = (dot > 0 ? of.Substring(0, dot) : of).Trim(), col = dot > 0 ? of.Substring(dot + 1).Trim() : null; Dictionary<string, string> held; if (!taken.TryGetValue(name, out held) && !all.Any(x => x.Called == name)) return null;
                var s = Fetch(name); if (s != null && (s.List || s.Head.Length == 1) && col == null) return s.Rows.Select(r => r[0].Trim()).Where(x => x.Length > 0).ToList(); if (s != null && col == null) return null; string head = s == null ? null : Nearest(s.Head, col); if (head != null) { int c = Array.IndexOf(s.Head, head); return s.Rows.Select(r => r[c].Trim()).Where(x => x.Length > 0).ToList(); }
                if (held == null) return null; string v = col == null ? held[""] : Part(held, name, col); return (v.IndexOf('⏎') < 0 && v.IndexOf('\n') < 0 ? v.Split('、') : v.Split('⏎', '\n')).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            }
            finally { all.Clear(); all.AddRange(keep); for (int i = 0; i < keep.Count; i++) keep[i].Called = called[i]; }
        }

        /// <summary>calc {乙.价格} * 9.2 保留两位小数 为 {丙}: the same sum for every row, as one more column of that table. Null when it is an ordinary sum.</summary>
        public string Rowwise(string text)
        {
            var nm = Regex.Match(text, @"^(?<f>.*\S)\s*[，,；;]?\s*(?:记?为|记作|存为|存成|作为|叫做?|得到|=|\bas\b)\s*\{\s*(?<n>[^{}]{1,24}?)\s*\}\s*$", RegexOptions.IgnoreCase | RegexOptions.Singleline); string f = nm.Success ? nm.Groups["f"].Value : text, name = nm.Success ? nm.Groups["n"].Value : "算出来的", of = null; Sheet s = null; f = Owned(f);
            foreach (Match c in cell1.Matches(f))
            {
                string x = c.Groups["of"].Value; Sheet one = itself.IsMatch(x) && !taken.ContainsKey(x) ? just && chosen != null ? chosen : Newest9(f) ?? all.LastOrDefault(y => !y.List && !y.Grouped) : taken.ContainsKey(x) || all.Any(y => y.Called == x) ? Fetch(x) : null; string head1 = one == null || one.List || one.Rows.Count < 2 ? null : Nearest(one.Head, c.Groups["col"].Value); if (head1 == null) continue; Dictionary<string, string> held1; if (!taken.TryGetValue(x, out held1) && itself.IsMatch(x)) held1 = Got; if (held1 != null && held1.ContainsKey(head1) && held1[head1].IndexOf('、') < 0) continue;       /* one value, not a column of them */ if (of != null && of != x) return null; of = x; s = one;
            }
            if (s == null) return null; var own5 = Regex.Match(name, @"^([^.．]+)[.．]\s*([^.．]+)$"); if (own5.Success && (own5.Groups[1].Value.Trim() == of || all.Any(x => x.Called == own5.Groups[1].Value.Trim()))) name = own5.Groups[2].Value.Trim();       /* {甲.人民币} is a column called 人民币 */ f = cell1.Replace(f, c => c.Groups["of"].Value == of ? "「" + Nearest(s.Head, c.Groups["col"].Value) + "」" : c.Value); if (f.IndexOf('{') >= 0) f = Fill(f); all.Remove(s); all.Add(s); string did = Added(name, f, "", s), values = Got[""]; var made = all.Last(); bool own = !itself.IsMatch(of) || taken.ContainsKey(of);
            if (own) { var whole = new Dictionary<string, string>(Got); whole[""] = written; taken[of] = whole; manifold.Remove(of); foreach (var x in all) if (x.Called == of) x.Called = null; made.Called = of; } taken[name] = new Dictionary<string, string> { { "", values } }; manifold.Remove(name); return did + "。这一列单独叫 {" + name + "}" + (own ? "，也已经加进 {" + of + "} 了" : "");
        }

        /// <summary>What there is to go through: the lines of a list, the rows of a table, or its rows kind by kind.</summary>
        public List<Turn> Turns(string of, string by)
        {
            Sheet s; if (of.Length == 0 || itself.IsMatch(of) && !taken.ContainsKey(of)) { s = Latest1(); if (s == null) throw new Miss("还没有读过表格或名单，先用 read 读"); }
            else
            {
                Func<IEnumerable<string>, List<Turn>> plain = l => l.Select(x => { var t = new Turn { Name = x }; t.Values["值"] = x; return t; }).ToList(); if (by == null && !taken.ContainsKey(of) && of.IndexOfAny(new[] { '.', '．' }) > 0) { var cells = Values(of); if (cells != null) return plain(cells); }
                if (!taken.ContainsKey(of) && !all.Any(x => x.Called == of)) throw new Miss("还没有取过「" + of + "」" + (taken.Count > 0 ? "，取过的有：" + string.Join("、", taken.Keys) : "")); s = Fetch(of); if (s == null) return plain(Held(of).Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0));
            }
            if (s.There != 0) throw new Miss(Size(s) + "，没读完，不能一个个做"); if (by == null) return s.Rows.Select((r, nth) => { var t = new Turn { Name = r.FirstOrDefault(x => x.Trim().Length > 0) ?? "" }; if (s.List || s.Head.Length == 1) { t.Values["值"] = r[0].Trim(); if (s.Head[0] != "内容" && !t.Values.ContainsKey(s.Head[0])) t.Values[s.Head[0]] = r[0].Trim(); } else for (int i = 0; i < s.Head.Length; i++) t.Values[s.Head[i]] = r[i]; if (!s.Head.Contains("序号")) t.Values["序号"] = (s.Nth7 != null && s.Nth7.Count == s.Rows.Count ? s.Nth7[nth] : nth + 1).ToString(CultureInfo.InvariantCulture); return t; }).ToList();
            string head = Nearest(s.Head, by); if (head == null) throw new Miss("没有「" + by + "」这一列，列有：" + string.Join("、", s.Head)); int c = Array.IndexOf(s.Head, head);
            lent9 = s; lentAs9 = of.Length > 0 && !(itself.IsMatch(of) && !taken.ContainsKey(of)) ? of : s.Called; return s.Rows.Where(r => r[c].Trim().Length > 0).GroupBy(r => r[c].Trim()).Select(g => { var part = new Sheet { From = g.Key, Head = s.Head, Cut = s.Cut, Top = s.Top, Joined = true, Unnamed = s.Unnamed }; part.Rows.AddRange(g); var t = new Turn { Name = g.Key, Rows = part }; t.Values[head] = g.Key; if (by != head) t.Values[by] = g.Key; return t; }).ToList();
        }

        /// <summary>data group {乙} by 供应商: which kinds there are, and how to go on from there.</summary>
        string Kinds(string of, string by)
        {
            var l = Turns(of, by); Keep(string.Join("⏎", l.Select(x => x.Name))); return "按「" + by + "」分成 " + l.Count + " 组：" + string.Join("、", l.Take(30).Select(x => x.Name + " " + ((Sheet)x.Rows).Rows.Count + " 行")) + (l.Count > 30 ? "……" : "") + "。每组各做一份就写 each " + (of.Length > 0 ? "{" + of + "} " : "") + "by " + by + "，接着写第一组的做法，最后写 next";
        }

        Dictionary<string, Dictionary<string, string>> aside;        // the names as they were before the first turn
        /// <summary>From here on the names stand for this one.</summary>
        public void Enter(Turn r, string also)
        {
            if (aside == null) aside = new Dictionary<string, Dictionary<string, string>>(taken); foreach (var v in r.Values) { taken[v.Key] = new Dictionary<string, string> { { "", v.Value } }; manifold.Remove(v.Key); }
            var d = new Dictionary<string, string>(r.Values); string main; d[""] = r.Values.TryGetValue("路径", out main) || r.Values.TryGetValue("值", out main) ? main : r.Name; foreach (var n in new[] { "它", also }) if (!string.IsNullOrEmpty(n)) { taken[n] = d; manifold.Remove(n); }
            var part = r.Rows as Sheet; if (part == null) return; all.RemoveAll(x => x.Called == "组" || x == loan9); loan9 = null; if (lentAs9 != null && lentAs9 != "组") { foreach (var x in all) if (x.Called == lentAs9) x.Called = null; loan9 = new Sheet { From = part.From, Head = part.Head, Cut = part.Cut, Top = part.Top, Joined = true, Unnamed = part.Unnamed, Called = lentAs9 }; loan9.Rows.AddRange(part.Rows); all.Add(loan9); } all.Add(part); part.Called = "组"; chosen = null; just = false; var t = Table(part); Keep(part, t, t.Select("", "[" + Nr + "]"), ""); Got[""] = written; taken["组"] = new Dictionary<string, string>(Got); manifold.Remove("组"); if (loan9 != null) { taken[lentAs9] = new Dictionary<string, string>(Got); manifold.Remove(lentAs9); shaped.Remove(lentAs9); }
        }

        /// <summary>The turns are over: the names that only stood for one of them are gone, whatever else was named on the way stays.</summary>
        public void Over(IEnumerable<Turn> turns, string also) { foreach (var k in turns.SelectMany(t => t.Values.Keys).Concat(new[] { "它", "组", also ?? "它", loan9 != null ? lentAs9 : "它" }).Distinct().ToList()) { Dictionary<string, string> was; if (aside != null && aside.TryGetValue(k, out was)) taken[k] = was; else taken.Remove(k); } all.RemoveAll(x => x.Called == "组" || x == loan9); if (loan9 != null) { foreach (var x in all) if (x.Called == lentAs9) x.Called = null; lent9.Called = lentAs9; } loan9 = lent9 = null; lentAs9 = null; aside = null; }
        Sheet lent9, loan9; string lentAs9;       // while a loop goes through the rows group by group, the name of the table stands for the group whose turn it is
        public string Lent9 { get { return loan9 != null ? lentAs9 : null; } }

        static readonly Regex tag = new Regex(@"^\s*(?:[-•·*]\s*)?(?<k>\p{L}[^：:\r\n,，。；;|]{0,15}?)\s*[：:]\s*(?!//)(?<v>\S.*?)\s*$");
        /// <summary>The documents behind such a table, for whoever wants more out of them than its columns. Null for any other table.</summary>
        public List<KeyValuePair<string, string>> Papers4(string name) { var s = Named6(name); return s == null ? null : s.Papers; }

        /// <summary>Several files of one kind as one table: files with the same columns one below the other, the others with a row each and a column for every label they share.</summary>
        public string Stack(string from, List<KeyValuePair<string, string>> files, List<string> at9 = null)
        {
            char cut = '\0'; var grids = new List<List<string[]>>(); foreach (var f in files) { bool list; var rows = Parse(f.Value, out list); if (cut == '\0') cut = Cutter; Cutter = '\0'; Oddities = 0; grids.Add(rows == null || list ? null : rows); } string told;
            var s = new Sheet { From = from, Cut = cut == '\0' ? ',' : cut, Joined = true }; Text = Exact = string.Join("\n\n", files.Select(f => "【" + f.Key + "】\n" + f.Value.Trim('\n'))); Loose = false;
            if (grids.All(g => g != null && g[0].Select(Clean).SequenceEqual(grids[0][0].Select(Clean))))
            {
                var head = grids[0][0].Select(Clean).ToArray(); for (int i = 0; i < head.Length; i++) { if (head[i].Length == 0) head[i] = "列" + (i + 1); for (int k = 0; k < i; k++) if (head[k] == head[i]) head[i] += i + 1; } s.Head = head.Concat(new[] { head.Contains("文件名") ? "来自文件" : "文件名" }).ToArray(); for (int i = 0; i < files.Count; i++) foreach (var r in grids[i].Skip(1)) s.Rows.Add(Enumerable.Range(0, head.Length).Select(k => k < r.Length ? Clean(r[k]) : "").Concat(new[] { files[i].Key }).ToArray());
                told = files.Count + " 个文件的列都一样，接成了一张表，共 " + s.Rows.Count + " 行（" + string.Join("、", files.Take(12).Select((f, i) => f.Key + " " + (grids[i].Count - 1) + " 行")) + (files.Count > 12 ? " 等" : "") + "），最后多一列「" + s.Head.Last() + "」。写出来时不要这一列，就写 data rows 取 " + string.Join("、", head) + " 列";
            }
            else
            {
                var found = files.Select(f => f.Value.Split('\n').Select(l => tag.Match(l)).Where(m => m.Success).GroupBy(m => m.Groups["k"].Value.Trim()).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First().Groups["v"].Value)).ToList(); int least = files.Count < 3 ? files.Count : (files.Count * 6 + 9) / 10; var names = found.SelectMany(d => d.Keys).Distinct().Where(k => k != "文件名" && found.Count(d => d.ContainsKey(k)) >= least).Take(24).ToList(); var below6 = files.Select(f => Sections6(f.Value)).ToList(); foreach (var k in below6.SelectMany(d => d.Keys).Distinct().Where(k => k != "文件名" && !names.Contains(k) && below6.Count(d => d.ContainsKey(k)) >= least).Take(12).ToList()) { names.Add(k); for (int i = 0; i < files.Count; i++) if (below6[i].ContainsKey(k)) found[i][k] = below6[i][k]; } bool stem = !names.Contains("名字");
                if (names.Count > 0)
                {
                    s.Head = new[] { "文件名" }.Concat(stem ? new[] { "名字" } : new string[0]).Concat(names).ToArray(); for (int i = 0; i < files.Count; i++) { var d = found[i]; s.Rows.Add(new[] { files[i].Key }.Concat(stem ? new[] { System.IO.Path.GetFileNameWithoutExtension(files[i].Key) } : new string[0]).Concat(names.Select(k => { string v; return d.TryGetValue(k, out v) ? Clean(v) : ""; })).ToArray()); }
                    s.Papers = files; var lack = names.SelectMany(k => Enumerable.Range(0, files.Count).Where(i => !found[i].ContainsKey(k)).Select(i => files[i].Key + " 没有「" + k + "」")).ToList(); told = "读了 " + files.Count + " 个文件，合成一张表，一份一行，列：" + string.Join("、", s.Head) + (lack.Count > 0 ? "（" + string.Join("，", lack.Take(6)) + "，空着）" : "") + "。只要数字写 " + names[names.Count - 1] + ".数字";
                }
                else { s.Papers = files; s.Head = new[] { "文件名", "名字", "内容" }; foreach (var f in files) s.Rows.Add(new[] { f.Key, System.IO.Path.GetFileNameWithoutExtension(f.Key), Clean(f.Value) }); told = "读了 " + files.Count + " 个文件，一份一行，列：文件名、名字、内容（全文，写成了一行）"; }
            }
            if (at9 != null && !s.Head.Contains("路径") && s.Rows.Count == at9.Count) { var i9 = at9.Select(p => new System.IO.FileInfo(p)).ToList(); s.Head = s.Head.Concat(new[] { "修改日期", "大小", "路径" }).ToArray(); for (int i = 0; i < at9.Count; i++) s.Rows[i] = s.Rows[i].Concat(new[] { i9[i].LastWriteTime.ToString("g", CultureInfo.CurrentCulture), ((i9[i].Length + 1023) / 1024).ToString("N0", CultureInfo.InvariantCulture) + " KB", at9[i] }).ToArray(); }
            s.Top = s.Head; all.Add(s); chosen = null; just = false; var t = Table(s); Keep(s, t, t.Select("", "[" + Nr + "]"), ""); Got[""] = written; return told + "：" + string.Join("；", s.Rows.Take(12).Select(r => { string l = string.Join(" | ", r); return l.Length > 160 ? l.Substring(0, 160) + "…" : l; })) + (s.Rows.Count > 12 ? "；……" : "");
        }

        static readonly Regex bare1 = new Regex(@"(?<c>[^\s,，、;；]+?)\s*[.．的]\s*(?:数字|数值|数|number|num)(?=\s*(?:$|[,，、;；\s]))", RegexOptions.IgnoreCase), amount1 = new Regex(@"-?\d{1,3}(?:[,，]\d{3})+(?:\.\d+)?|-?\d+(?:\.\d+)?");
        /// <summary>70,300 元 is 70300. A cell with several figures, or with none, stays as it is.</summary>
        static string Figure(string x) { var n = amount1.Matches(x); return n.Count == 1 ? n[0].Value.Replace(",", "").Replace("，", "") : x; }
    }

    sealed partial class Body
    {
        static readonly Regex texts = new Regex(@"\.(txt|csv|tsv|log|md|json|xml|ini|yaml|yml|srt|vtt|lrc|ass|vcf|ics|eml|conf|cfg|toml|properties|sql)$", RegexOptions.IgnoreCase), idle1 = new Regex(@"^(?:里面?|中|下)?的?(?:所有|全部|每个|每一?份|各个?)?的?(?:文件)?的?(?:全文|全部内容|内容|全部|所有内容|正文|文字)?$");
        static readonly Regex wild = new Regex(@"^[「""“]?(?<d>[A-Za-z]:\\(?:[^「」""“”<>|*?\r\n]*\\)?)(?<n>[^「」""“”<>|\\\r\n\s]*[*?][^「」""“”<>|\\\r\n\s]*)[」""”]?\s*(?<rest>.*)$");
        static readonly Regex within = new Regex(@"^[「""“]?(?<d>[A-Za-z]:\\[^「」""“”<>|*?\r\n]+?)[」""”]?\\?\s*(?:这个)?(?:文件夹|目录)?\s*(?:里面?|下面?|之?中|之?内|的)\s*的?\s*(?:所有|全部|每一?个|每一?份|各个?)\s*的?\s*(?<e>txt|csv|md|log)?\s*(?:文本|文字)?\s*(?:文件|文档|份)?\s*(?<rest>.*)$", RegexOptions.IgnoreCase);

        string swapped7;       // said once: other files were taken than those the plan had guessed
        /// <summary>Whether the goal itself speaks of this kind of file.</summary>
        bool Spelled7(string ending)
        {
            string e = ending.ToLowerInvariant(), other = e.StartsWith("doc", StringComparison.Ordinal) ? "word" : e.StartsWith("xls", StringComparison.Ordinal) ? "excel" : e.StartsWith("ppt", StringComparison.Ordinal) ? "powerpoint|幻灯片" : e == "jpg" || e == "jpeg" ? "jpe?g" : null; return Goal.IndexOf(e, StringComparison.OrdinalIgnoreCase) >= 0 || other != null && Regex.IsMatch(Goal, other, RegexOptions.IgnoreCase);
        }

        /// <summary>The files that are meant: C:\目录\*.txt, C:\目录 里的所有文件, or a list of paths that was found before. Null when these words mean no set of files.</summary>
        List<string> Several(string want, out string rest)
        {
            rest = ""; want = want.Trim(); var m = Regex.Match(want, @"^\{\s*(?<of>[^{}]{1,24}?)\s*\}\s*(?<rest>.*)$");
            if (m.Success) { string held = sheets.Held(m.Groups["of"].Value) ?? (Regex.IsMatch(m.Groups["of"].Value, "^(结果|result)$", RegexOptions.IgnoreCase) && sheets.Got.ContainsKey("") ? sheets.Got[""].Replace('⏎', '\n') : null); var l = (held ?? "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); if (l.Count == 0 || !l.All(x => Regex.IsMatch(x, @"^[A-Za-z]:\\[^*?""<>|]+$") && File.Exists(x))) return null; rest = m.Groups["rest"].Value.Trim(); return l; }
            string dir, like = "*"; m = wild.Match(want); if (m.Success) { dir = m.Groups["d"].Value; like = m.Groups["n"].Value; } else { m = within.Match(want); if (!m.Success) return null; dir = m.Groups["d"].Value; if (m.Groups["e"].Success) like = "*." + m.Groups["e"].Value; } if (!Directory.Exists(dir)) { if (like == "*") return null; throw new Miss("没有这个文件夹：" + dir); }
            rest = m.Groups["rest"].Value.Trim(); var kind = new Regex("^" + Regex.Escape(like).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase); var there = new DirectoryInfo(dir).GetFiles().Where(f => (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0).OrderBy(f => f.Name, new Folder.Natural()).ToList(); var fits = there.Where(f => kind.IsMatch(f.Name)).Select(f => f.FullName).ToList(); swapped7 = null;
            if (fits.Count == 0 && there.Count > 0 && Regex.IsMatch(like, @"^\*\.\w{1,5}$") && !Spelled7(like.Substring(2)) && there.Select(f => f.Extension.ToLowerInvariant()).Distinct().Count() == 1 && there[0].Extension.Length > 1) { fits = there.Select(f => f.FullName).ToList(); swapped7 = "没有 " + like.Substring(1) + " 文件，文件夹里都是 " + there[0].Extension.ToLowerInvariant() + "，用的是这些"; }       /* the plan was written before anybody had looked into the folder */ return fits;
        }

        /// <summary>Only folders the person spoke of, or that are open in front, are read without being shown.</summary>
        bool Spoken(string file) { if (sheets.Said.Contains(file)) return true; string here = Windows.Describe(Native.GetForegroundWindow()).Class == "CabinetWClass" ? Here() : null; for (string d = Path.GetDirectoryName(file); d != null && d.Length > 3; d = Path.GetDirectoryName(d)) if (Goal.IndexOf(d, StringComparison.OrdinalIgnoreCase) >= 0 || here != null && string.Equals(here, d, StringComparison.OrdinalIgnoreCase)) return true; return Free; }

        static string Decoded(byte[] b)
        {
            string t; if (b.Length > 1 && b[0] == 0xFF && b[1] == 0xFE) t = Encoding.Unicode.GetString(b); else if (b.Length > 1 && b[0] == 0xFE && b[1] == 0xFF) t = Encoding.BigEndianUnicode.GetString(b); else try { t = new UTF8Encoding(false, true).GetString(b); } catch (ArgumentException) { t = Encoding.GetEncoding("GB18030").GetString(b); }
            return t.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');
        }

        /// <summary>read C:\目录\*.txt 为 {甲}: a set of small files at once, straight from the disk. False when no set is meant.</summary>
        static readonly Regex listing1 = new Regex(@"^[「""“]?(?<d>[A-Za-z]:\\[^「」""“”<>|*?\r\n]*?)\\?[」""”]?\s*(?:这个)?(?:文件夹|目录)?\s*(?:里面?|下面?|中|内)?的?\s*(?:所有|全部)?\s*(?:文件|图片|照片)?\s*(?:名|的?名字|的?名称|的?尺寸|的?大小|的?信息)?\s*(?:列表|清单|名单)?$");
        string listed;       // the folder that was read last without being opened
        public bool Shelved { get { return listed != null; } }

        /// <summary>read C:\目录: what is in it, as the table a folder window would show.</summary>
        bool Inventory(string want, string name, Outcome o)
        {
            var m = listing1.Match(want.Trim()); if (!m.Success) return false; string dir = m.Groups["d"].Value.TrimEnd('\\'), full7 = want.Trim().Trim('「', '」', '"', '“', '”', ' ').TrimEnd('\\'); if (Directory.Exists(full7)) dir = full7; /* a folder may well be called 照片 */ if (dir.Length < 3 || !Directory.Exists(dir)) return false; if (!Spoken(Path.Combine(dir, "x"))) throw new Miss("目标里没有说到「" + dir + "」。真要读它，先 open 文件资源管理器 " + dir + " 看一眼");
            var rows = sheets.Shelf9(dir); string from = Path.GetFileName(dir); if (rows.Count == 1) { Notes.Add("「" + from + "」是空文件夹"); Add(o, "这个文件夹是空的"); return true; } int total; unread = null; sheets.Add(from, rows, false, out total, true); sheets.Loose = false; sheets.Text = sheets.Exact = ""; listed = dir;
            string told = "「" + from + "」里" + sheets.About(); if (name != null) { string whole = sheets.Fill("{表格}"); sheets.Name(name, whole); sheets.Link(name); told += "。这张表叫 {" + name + "}"; } string same9 = Sheets.Shelved9(rows); if (same9 != null) told += "。" + same9; Notes.Add("read " + want + " → " + told); Add(o, sheets.Short(0) + "，要挑、要统计就用 data" + (name != null ? "；整张表叫 {" + name + "}" : "") + (same9 != null ? "。" + same9 : "")); return true;
        }

        /// <summary>read C:\目录\*.pdf: there is nothing in them to read as text, so what is meant is which ones there are.</summary>
        bool Listed6(string dir, List<string> set, string name, string want, Outcome o)
        {
            var rows = Folder.List(dir); if (rows.Count < 2 || !set.All(f => string.Equals(Path.GetDirectoryName(f), dir, StringComparison.OrdinalIgnoreCase))) return false; var these = new HashSet<string>(set.Select(Path.GetFileName), StringComparer.OrdinalIgnoreCase); var some = new List<string[]> { rows[0].Concat(new[] { "路径" }).ToArray() }; some.AddRange(rows.Skip(1).Where(r => these.Contains(r[0])).Select(r => r.Concat(new[] { Path.Combine(dir, r[0]) }).ToArray())); if (some.Count != set.Count + 1) return false;
            string from = Path.GetFileName(dir); int total; unread = null; sheets.Add(from, some, false, out total, true); sheets.Loose = false; sheets.Text = sheets.Exact = ""; listed = dir; string told = "「" + from + "」里符合的 " + set.Count + " 个文件（不是文字文件，列的是文件清单，没有读里面的内容）：" + sheets.About(); if (name != null) { string whole = sheets.Fill("{表格}"); sheets.Name(name, whole); sheets.Link(name); told += "。这张表叫 {" + name + "}"; } Notes.Add("read " + want + " → " + told); Add(o, "这些不是文字文件，列出了文件清单：" + sheets.Short(0) + (name != null ? "；整张表叫 {" + name + "}" : "")); return true;
        }

        bool Batch(string want, string name, Outcome o)
        {
            string rest; if (want.Trim().Length < 3) return false; if (Inventory(want, name, o)) return true; var set = Several(want, out rest); if (set == null) return false; if (set.Count == 0) throw new Miss("没有符合的文件：" + want); string dir = Path.GetDirectoryName(set[0]); if (!set.All(Spoken)) throw new Miss("目标里没有说到「" + dir + "」。真要读它，先 open 文件资源管理器 " + dir + " 看一眼");
            var printed9 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); long t9 = Clock.Ms; foreach (var f in set.Where(f => sheet9.IsMatch(f))) { if (Clock.Ms - t9 > 9000) { printed9.Clear(); break; } string p9 = Printed9(f); if (p9 != null) printed9[f] = p9; }
            var some = set.Where(f => texts.IsMatch(f) || office9.IsMatch(f) || printed9.ContainsKey(f)).ToList(); if (some.Count == 0 && Listed6(dir, set, name, want, o)) return true; if (some.Count == 0) throw new Miss("这些不是文字文件：" + string.Join("、", set.Take(6).Select(Path.GetFileName)) + "。一份一份 open 了再看"); if (some.Count > 400 || some.Where(f => texts.IsMatch(f)).Sum(f => new FileInfo(f).Length) > 6000000) throw new Miss("一共 " + some.Count + " 个文件，太多或太大，一次读不了。写得窄一点，比如 *2026*.txt");
            var more4 = new List<string>(); bool twin = some.Select(Path.GetFileName).Distinct(StringComparer.OrdinalIgnoreCase).Count() < some.Count; var pairs = some.Select(f => { var b = Bytes(f); if (b == null) throw new Miss("打不开 " + f); Watch(f); string said9 = printed9.ContainsKey(f) ? printed9[f] : office9.IsMatch(f) ? Office9(f) : null; if (said9 != null && leaves4 != null && leaves4.Count > 1 && office9.IsMatch(f)) { string how4; var one4 = Joined4(leaves4, out how4); if (one4 != null) { said9 = string.Join("\n", one4.Select(r => string.Join("\t", r))); more4.Add("「" + Path.GetFileName(f) + "」里 " + how4); } else more4.Add("「" + Path.GetFileName(f) + "」只读了工作表「" + leaves4[0].Key + "」" + Others4(leaves4.Skip(1), hidden4, f)); } if (office9.IsMatch(f) && said9 == null) throw new Miss("读不出这个文件里的文字：" + f); return new KeyValuePair<string, string>(twin ? f : Path.GetFileName(f), said9 ?? Decoded(b)); }).ToList();
            string told = (swapped7 != null ? swapped7 + "。" : "") + sheets.Stack(Path.GetFileName(dir.TrimEnd('\\')), pairs, printed9.Count == some.Count && some.All(f => string.Equals(Path.GetDirectoryName(f), dir, StringComparison.OrdinalIgnoreCase)) ? some : null); if (name != null) { sheets.Alias(name); sheets.Link(name); told += "。这张表叫 {" + name + "}"; } if (some.Count < set.Count) told += "。另有 " + (set.Count - some.Count) + " 个" + (set.Except(some).All(sheet9.IsMatch) ? "里面没有文字（多半是扫描的图），没有读：" : "不是文字文件，没有读：") + string.Join("、", set.Except(some).Take(6).Select(Path.GetFileName));
            if (more4.Count > 0) told += "。" + string.Join("。", more4.Take(6)); unread = idle1.IsMatch(rest) ? null : new[] { sheets.Text, rest }; Notes.Add("read " + want + " → " + told); Add(o, told); return true;
        }

        List<Turn> turns; int lap; string also; bool shown, asked3; readonly List<string> lesson = new List<string>(), gathered = new List<string>();
        public bool Looping { get { return turns != null; } }
        bool Repeating { get { return turns != null && shown; } }
        public string Which { get { return turns == null ? "" : "第 " + (lap + 1) + " 个「" + Yanzi.Scene.Cut(turns[lap].Name, 40) + "」"; } }
        /// <summary>For the model: that it is in the middle of showing how it is done.</summary>
        public string Course { get { return turns == null ? null : shown ? "each 停在" + Which + "，一共 " + turns.Count + " 个。先把这一个做完，再写 next 接着做后面的" : "正在用" + Which + "示范，一共 " + turns.Count + " 个。它做完了就写 next，剩下的会照着自动做，不要自己一个个做"; } }

        /// <summary>Somebody says that the task is done while there are still some to do. Said once; whoever says it again means it.</summary>
        public string Undone() { if (turns == null) return null; if (lap + 1 >= turns.Count || asked3) { Forget(); return null; } asked3 = true; return "each 一共 " + turns.Count + " 个，才做到" + Which + "。写 next，后面的会照着自动做"; }

        static Turn File1(string path) { var t = new Turn { Name = Path.GetFileName(path) }; t.Values["路径"] = path; t.Values["文件名"] = t.Name; t.Values["名字"] = Path.GetFileNameWithoutExtension(path); t.Values["文件夹"] = Path.GetDirectoryName(path); t.Values["扩展名"] = Path.GetExtension(path).TrimStart('.'); return t; }
        static readonly Dictionary<string, string> called1 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "完整路径", "路径" }, { "文件路径", "路径" }, { "path", "路径" }, { "文件", "路径" }, { "file", "路径" }, { "文件名称", "文件名" }, { "名称", "文件名" }, { "filename", "文件名" }, { "name", "名字" }, { "主名", "名字" }, { "文件名（不带扩展名）", "名字" }, { "stem", "名字" }, { "ext", "扩展名" }, { "value", "值" }, { "item", "值" }, { "每一个", "值" }, { "行", "值" }, { "项", "值" }, { "这一项", "值" }, { "当前项", "值" }, { "每一项", "值" }, { "element", "值" } };

        /// <summary>each C:\目录\*.txt, each {名单}, each {表} by 供应商: the first one is shown, and `next` does the others the same way.</summary>
        Outcome Each(Act a, Outcome o)
        {
            if (turns != null) { if (lesson.Count > 0) throw new Miss("上一个 each 还没有做完，先写 next"); Forget(); }
            string t = a.Target.Trim().TrimEnd(':', '：', '，', ',').Trim(), by = null, name = null, rest; var m = Regex.Match(t, @"^(?<x>\{[^{}]+\}|.*?\S)\s*(?:\bby\b|按照?|\bper\b)\s*(?<by>[^{}\\]{1,24}?)\s*(?:分组|分开|来分|一组)?$", RegexOptions.IgnoreCase); if (m.Success) { t = m.Groups["x"].Value.Trim(); by = m.Groups["by"].Value.Trim(' ', '「', '」'); }
            m = Regex.Match(t, @"^(?:每一?[个份行项条张])?\s*(?<v>\{[^{}]{1,16}\}|[^\s\\:{}]{1,12})\s+(?:in|of|from|在|来自|从)\s+(?<x>\S.*)$", RegexOptions.IgnoreCase); if (m.Success) { name = m.Groups["v"].Value.Trim('{', '}', ' '); t = m.Groups["x"].Value.Trim(); }
            var set = by == null ? Several(t, out rest) : null; string dir = t.Trim('「', '」', '"', ' '); if (set == null && by == null && Regex.IsMatch(dir, @"^[A-Za-z]:\\") && Directory.Exists(dir)) set = Several(dir.TrimEnd('\\') + "\\*", out rest); List<Turn> l; string left2 = null;
            if (set != null) { if (!set.All(Spoken)) throw new Miss("目标里没有说到这个文件夹，先打开它看一眼"); l = set.Select(File1).ToList(); }
            else { var of = Regex.Match(t, @"^\{\s*([^{}]{1,40}?)\s*\}"); if (!of.Success && t.Length > 0 && !Regex.IsMatch(t, @"^[^\s\\:]{1,24}$")) throw new Miss("each 后面写 C:\\目录\\*.txt、{名单} 或 {表} by 列名"); l = sheets.Turns(of.Success ? of.Groups[1].Value : t, by); if (l.Count > 0 && l.All(x => x.Values.ContainsKey("值") && Regex.IsMatch(x.Values["值"], @"^[A-Za-z]:\\") && File.Exists(x.Values["值"]))) l = l.Select(x => File1(x.Values["值"])).ToList(); if (by == null) l = Filed(l, out left2); }
            if (l.Count == 0) throw new Miss("一个都没有，没有要做的"); if (l.Count > 300) throw new Miss("一共 " + l.Count + " 个，太多，先挑出要做的"); turns = l; lap = 0; lap6 = -1; also = name; shown = asked3 = false; lesson.Clear(); gathered.Clear(); sheets.Enter(l[0], name);
            string can = string.Join("，", l[0].Values.Where(v => v.Key != "文件夹" && v.Key != "扩展名" && v.Value.Length > 0).Take(8).Select(v => "{" + v.Key + "} 是 " + Yanzi.Scene.Cut(v.Value, 60))) + (l[0].Rows != null ? "，{表格} 是这一组的行" + (sheets.Lent9 != null ? "，{" + sheets.Lent9 + "} 在这一轮里也只指这一组" : "") : "");
            string told = (set != null && swapped7 != null ? swapped7 + "。" : "") + "一共 " + l.Count + " 个：" + string.Join("、", l.Take(20).Select(x => Yanzi.Scene.Cut(x.Name, 40))) + (l.Count > 20 ? "……" : "") + (left2 != null ? "（文件夹 " + left2 + " 没有算在内）" : "") + "。先做第 1 个：" + can + "。做完它就写 next，剩下的照着自动做"; Notes.Add("each " + a.Target + " → " + told); Add(o, told); return o;
        }

        /// <summary>The rows of a folder's list are files, with a path each. The folders among them are not what is gone through, unless there is nothing else.</summary>
        List<Turn> Filed(List<Turn> l, out string left)
        {
            left = null; if (l.Count == 0) return l; string key = l.All(x => x.Values.ContainsKey("名称") && x.Values.ContainsKey("类型")) ? "名称" : l.All(x => x.Values.ContainsKey("值") && Regex.IsMatch(x.Values["值"], @"^[^\\/:*?""<>|\r\n]+\.\w{1,5}$")) ? "值" : null; if (key == null || l.Any(x => x.Values[key].Trim().Length == 0 || x.Values[key].IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)) return l;
            string dir = new[] { listed, Here() }.FirstOrDefault(d => d != null && l.All(x => File.Exists(Path.Combine(d, x.Values[key])) || Directory.Exists(Path.Combine(d, x.Values[key])))); if (dir == null) return l;
            var files = l.Where(x => File.Exists(Path.Combine(dir, x.Values[key]))).ToList(); if (files.Count > 0 && files.Count < l.Count) { left = string.Join("、", l.Except(files).Take(6).Select(x => x.Name)); l = files; } foreach (var x in l) foreach (var v in File1(Path.Combine(dir, x.Values[key])).Values) if (!x.Values.ContainsKey(v.Key)) x.Values[v.Key] = v.Value; return l;
        }

        /// <summary>The loop goes over groups of rows, one group a turn.</summary>
        public bool Bunch6 { get { return turns != null && turns[lap].Rows != null; } }

        void Forget() { if (turns != null) sheets.Over(turns, also); turns = null; looked9 = false; lesson.Clear(); gathered.Clear(); shown = false; also = null; }

        /// <summary>{文件名} and the like stand for the one whose turn it is, in every kind of step.</summary>
        readonly HashSet<string> own6 = new HashSet<string>(); int lap6 = -1;       // the names that the steps of this turn have given themselves
        static readonly Regex given7 = new Regex(@"(?:记?为|记作|存为|叫做?|得到|->|→|=>|\bas\b)\s*\{\s*([^{}.．]{1,24}?)\s*\}\s*$", RegexOptions.IgnoreCase);
        static string Called1(Act a) { if (a.Verb != "data" && a.Verb != "calc" && a.Verb != "get" && a.Verb != "read" && a.Verb != "find" && a.Verb != "glean" && a.Verb != "compose") return null; var m = given7.Match(a.Text ?? ""); if (!m.Success) m = given7.Match(a.Target ?? ""); return m.Success ? m.Groups[1].Value : null; }
        /// <summary>The name at the end of a step is not a place to be filled in.</summary>
        static string Kept6(string s, string name) { return s == null ? null : given7.Replace(s, m => m.Value.Replace("{", "\uE010").Replace("}", "\uE011")); }

        public Act Meaning(Act a)
        {
            if (turns == null || a.Verb == "each" || a.Verb == "next" || ((a.Target ?? "") + a.Text + a.To + a.Expect).IndexOf('{') < 0) return a; if (lap != lap6) { lap6 = lap; own6.Clear(); } var v = turns[lap].Values; if (own6.Count > 0) v = v.Where(x => !own6.Contains(x.Key)).ToDictionary(x => x.Key, x => x.Value); if (a.Verb == "calc" && Sheets.Rich6(a.Text)) v = v.ToDictionary(x => x.Key, x => Regex.IsMatch(x.Value.Trim(), @"^[-+]?[\d.,]+%?$") || x.Value.IndexOf('"') >= 0 ? x.Value : "\"" + x.Value + "\"");       /* a word in a sum is a word, not a name */ string given6 = Called1(a); if (given6 != null) { own6.Add(given6); a = new Act { Verb = a.Verb, Target = Kept6(a.Target, given6), To = a.To, Text = Kept6(a.Text, given6), Hold = a.Hold, Expect = a.Expect, Raw = a.Raw, Count = a.Count }; } Func<string, string> put = s => s == null ? null : Here2(s, v, a.Verb == "save" || a.Verb == "fill" || a.Verb == "type").Replace('\uE010', '{').Replace('\uE011', '}'); if (a.Verb == "data" && a.Text.IndexOf('>') > 0 && Regex.IsMatch(a.Text, @"^\s*(?:replace|替换)\b", RegexOptions.IgnoreCase)) { var of6 = Regex.Match(a.Text, @"(?:在|\bin\b|\bof\b|从)\s*\{\s*([^{}]{1,24}?)\s*\}"); if (of6.Success) a = new Act { Verb = a.Verb, Target = a.Target, To = a.To, Text = Regex.Replace(a.Text, @"\{([^{}]{1,24})\}(?=\s*(?:=>|->|→))", m => sheets.Holes6(of6.Groups[1].Value, m.Value) ? "\uE010" + m.Groups[1].Value + "\uE011" : m.Value), Hold = a.Hold, Expect = a.Expect, Raw = a.Raw, Count = a.Count }; }
            return new Act { Verb = a.Verb, Target = put(a.Target), To = put(a.To), Text = (put(a.Text) ?? "").Replace('\uE010', '{').Replace('\uE011', '}'), Hold = a.Hold, Expect = put(a.Expect), Raw = a.Raw, Count = a.Count };
        }

        static readonly Regex person6 = new Regex(@"文件名(?:就)?是(?:每个人的|各人的)?\s*(?:人名|姓名|名字)(?![\w.])");       // the name of the person is the name of the file, without its ending
        string Here2(string s, Dictionary<string, string> v, bool cut = false)
        {
            if (cut && s.IndexOf("}.", StringComparison.Ordinal) > 0) s = Regex.Replace(s, @"\{\s*(?<k>[^{}.．]{1,24}?)\s*\}(?=\.[A-Za-z]\w{1,4}(?![\w.]))", m => { string hit, real, k = m.Groups["k"].Value; if (!v.TryGetValue(k, out hit) && !(called1.TryGetValue(k, out real) && v.TryGetValue(real, out hit))) return m.Value; var e = ending9.Match(hit); return e.Success ? hit.Substring(0, hit.Length - e.Groups["e"].Length) : m.Value; });       // {名称}.pdf, and the name is 二.txt
            s = Regex.Replace(s, @"\{\s*(?<of>[^{}.．]{1,24}?)\s*[.．]\s*(?<col>[^{}]{1,24}?)\s*\}", m => sheets.Mine5(m.Groups["of"].Value, m.Groups["col"].Value, v) ?? m.Value); return Regex.Replace(s, @"\{\s*(?:(?<it>它|each|item|this|当前|" + Regex.Escape(also ?? "它") + @")\s*(?:[.．]\s*|(?=\}))|)(?<k>[^{}.．]{0,40}?)\s*\}", m =>
            {
                string k = m.Groups["k"].Value, hit, real; if (k == "文件名" && person6.IsMatch(Goal) && s.IndexOf('\\') < 0 && v.TryGetValue("名字", out hit)) return hit; if (k.Length == 0) return m.Groups["it"].Success ? v.TryGetValue("路径", out hit) || v.TryGetValue("值", out hit) ? hit : turns[lap].Name : m.Value; if (v.TryGetValue(k, out hit)) return hit; return called1.TryGetValue(k, out real) && v.TryGetValue(real, out hit) ? hit : m.Value;
            });
        }

        bool Telling(string key, string value) { return key != "文件夹" && key != "扩展名" && value.Trim().Length > 1 && !Regex.IsMatch(value, @"^\d{1,3}$") && turns.Any(t => { string x; return !t.Values.TryGetValue(key, out x) || x != value; }); }

        /// <summary>The step the way it has to stand for all the others: names instead of what is only true of the first one.</summary>
        string Common(Act a)
        {
            string s = numbered.IsMatch((a.Target ?? "").Trim()) || numbered.IsMatch((a.To ?? "").Trim()) ? Grammar.Told(a, Scene) : a.Raw; string keep = null; foreach (Match p in Regex.Matches(s, @"[A-Za-z]:\\[^「」""“”<>|*?⏎\r\n{}]*\\")) for (string d = p.Value.TrimEnd('\\'); keep == null && d != null && d.Length > 3; d = Path.GetDirectoryName(d)) if (Regex.IsMatch(Goal, Regex.Escape(d) + @"(?![\p{L}\p{N}_\-])", RegexOptions.IgnoreCase)) keep = d;       /* a folder that the goal itself names is the same one for all */ if (keep != null) s = s.Replace(keep + "\\", "\uE2FF");
            foreach (var v in turns[lap].Values.Where(x => Telling(x.Key, x.Value)).OrderByDescending(x => x.Value.Length)) s = Regex.Replace(s, @"\{[^{}]*\}|(?<![\p{L}\p{N}])" + Regex.Escape(v.Value) + @"(?![\p{L}\p{N}])", m => m.Value[0] == '{' ? m.Value : "{" + v.Key + "}", RegexOptions.IgnoreCase); return keep == null ? s : s.Replace("\uE2FF", keep + "\\");
        }

        /// <summary>What was typed and then replaced as a whole was a mistake on the way. The others are spared it.</summary>
        static List<string> Slim5(List<string> way)
        {
            var l = way.ToList(); Func<string, string> verb = x => { var a = Grammar.Parse(x); return a == null ? "" : a.Verb; }; Func<string, bool> all = x => Regex.IsMatch(x, @"^\s*key\s+ctrl\s*\+\s*a\s*$", RegexOptions.IgnoreCase), quiet = x => { string v = verb(x); return v == "data" || v == "calc" || v == "get" || v == "note" || v == "glean" || v == "compose"; };
            for (int i = l.Count - 1; i > 0; i--)
            {
                if (!all(l[i])) continue; int next = i + 1; while (next < l.Count && quiet(l[next])) next++; if (next >= l.Count || verb(l[next]) != "type") continue;       // ctrl+a and then ctrl+c is something else
                for (int k = i - 1; k >= 0 && (quiet(l[k]) || verb(l[k]) == "type" || all(l[k])); k--) if (!quiet(l[k])) { l.RemoveAt(k); i--; }
            }
            return l;
        }

        static string Plain5(string s) { return string.Join("⏎", s.Split('⏎', '\n').Select(l => Regex.Replace(Regex.Replace(Regex.Replace(l, "[\\s\"]", ""), @"(?<=\.\d*?)0+(?=$|,)", ""), @"\.(?=$|,)", "")).Where(l => l.Length > 0)).ToLowerInvariant(); }

        /// <summary>The rows of the first group, written out one by one and all of them right: remembered as the table of the group, so that the step holds for the others as well.</summary>
        void Byrow5(Act a)
        {
            if (a.Verb != "type" || turns == null || shown || turns.Count < 2 || turns[lap].Rows == null || a.Text.IndexOf('{') >= 0) return; string how, head = Heading1(blank); if (head == null) return; string laid = sheets.Laid("表格", head, out how); if (laid == null) return; string t = Plain5(a.Text), full = Plain5(laid); bool with = t == full; if (!with && t != Plain5(laid.Substring(laid.IndexOf('⏎') + 1))) return;
            a.Text = with ? head + "⏎{表格}" : "{表格} 取 " + head + " 列"; a.Raw = "type " + a.Text;
        }

        /// <summary>What is only true of the first one must not be written down for all of them.</summary>
        void Rigid(Act a)
        {
            if (looked9) return; try { Rigid9(a); } catch (Miss) { if (warned.Add("rigid " + lap + " " + Key((a.Target ?? "") + a.Text))) throw; looked9 = true; }
        }

        bool looked9;       // the values of each item are read by eye, so that the steps of the first one are no model for the others: each is done by hand
        void Rigid9(Act a)
        {
            if (turns == null || shown || turns.Count < 2 || a.Verb != "type" && a.Verb != "fill" && a.Verb != "note" && a.Verb != "save" && a.Verb != "rename") return; string left = Regex.Replace(Regex.Replace(Common(a), @"^\s*\w+\s*", ""), @"\{[^{}]*\}", " "), wish = Even(Goal); const string so = "，别的那几个就不对了。先取到它并起个名（data 从 {…} 取 …… 为 {名}，或 get、calc），再写 {名}。真是一个个看着画面认的，原样再写一遍，后面每一个就都这样看着做";
            var odd = Figures(left).FirstOrDefault(f => f.Count(char.IsDigit) > 2 && !plain.Contains(f) && !At(f, wish)); if (odd != null) throw new Miss("这一步后面要照着对每一个做，里面写死了「" + odd + "」" + so); if (a.Verb == "save" || sheets.Text.Length == 0) return; string seen = Key(sheets.Text.Length > 60000 ? sheets.Text.Substring(0, 60000) : sheets.Text), asked = Key(Goal);
            foreach (var x in Regex.Split(left, @"[⏎\n,，;；|｜\t]+").Select(Key)) if (x.Length > 4 && !asked.Contains(x) && seen.Contains(x)) throw new Miss("这一步后面要照着对每一个做，里面写死了第一个才有的「" + Yanzi.Scene.Cut(x, 40) + "」" + so);
        }

        /// <summary>The same steps again for all the others, each in its turn. Stops at the first one that does not work, and goes on from there once that one has been put right.</summary>
        string soon;       // the file that the page about to be opened will be saved as, known from the first one
        /// <summary>When Notepad is to be opened empty and saved under a name a few steps later, it can be opened with that file at once.</summary>
        string Soon(List<string> way, int at)
        {
            var a = Grammar.Parse(way[at]); if (a == null || a.Verb != "open" || Apps.Exe(a.Target.Trim()) != "notepad") return null; var to = way.Skip(at + 1).Select(Grammar.Parse).TakeWhile(x => x == null || x.Verb != "open").FirstOrDefault(x => x != null && x.Verb == "save"); if (to == null) return null;
            try { string p = Filled(to.Target); return p != null && Regex.IsMatch(p, @"^[A-Za-z]:\\[^*?""<>|{}]+\.(txt|csv|tsv|md|log|json)$", RegexOptions.IgnoreCase) && Path.GetFileName(p).IndexOfAny(Path.GetInvalidFileNameChars()) < 0 ? p : null; } catch (Miss) { return null; }
        }

        /// <summary>The plan says which file the page that is opened next will be saved as.</summary>
        public void Awaits(IEnumerable<Act> next)
        {
            soon = null; var to = next == null ? null : next.TakeWhile(x => x.Verb != "open" && x.Verb != "next").FirstOrDefault(x => x.Verb == "save"); if (to == null) return; if (turns != null)
            {
                if (shown || to.Target.IndexOf('{') < 0) return; string one = (Filled(Meaning(to).Target) ?? "").Trim(' ', '「', '」', '"'); if (!Regex.IsMatch(one, @"^[A-Za-z]:\\[^*?""<>|{}]+\.(txt|csv|tsv|md|log|json)$", RegexOptions.IgnoreCase) || File.Exists(one) || !Spoken(one)) return; string dir = Path.GetDirectoryName(one); if (!Directory.Exists(dir)) { var o = new Outcome(); if (!Founded(dir, o)) return; Notes.Add(o.Note); } soon = one; return;
            } string p = to.Target.Trim(' ', '「', '」', '"'); if (Regex.IsMatch(p, @"^[A-Za-z]:\\[^*?""<>|{}]+\.(txt|csv|tsv|md|log|json)$", RegexOptions.IgnoreCase) && Goal.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0) soon = p;
        }

        public Outcome Others(Act a, Func<Act, Outcome> step, Func<bool> stopped)
        {
            long t = Clock.Ms; if (turns == null) return new Outcome { Ok = true, Skip = true, Note = "没有在做 each，不用写 next" }; if (lesson.Count == 0) return new Outcome { Ok = false, Break = true, Note = "第 1 个还没有做，先写它的做法" };
            if (looked9 && lap + 1 < turns.Count) { lap++; lesson.Clear(); sheets.Enter(turns[lap], also); string at9 = Which + "，一共 " + turns.Count + " 个：" + string.Join("，", turns[lap].Values.Where(v => v.Key != "文件夹" && v.Key != "扩展名" && v.Value.Length > 0).Take(8).Select(v => "{" + v.Key + "} 是 " + Yanzi.Scene.Cut(v.Value, 60))); Notes.Add("next → 现在是" + at9); return new Outcome { Ms = (int)(Clock.Ms - t), Break = true, Note = "现在是" + at9 + "。这一个也照着看、照着做，做完再写 next" }; }
            shown = true; int from = lap;
            while (lap + 1 < turns.Count)
            {
                lap++; sheets.Enter(turns[lap], also);
                var way = Slim5(lesson); for (int i = 0; i < way.Count; i++)
                {
                    string line = way[i]; soon = Soon(way, i); if (stopped()) return new Outcome { Ok = false, Break = true, Ms = (int)(Clock.Ms - t), Note = "停在" + Which }; var r = step(Grammar.Parse(line)); soon = null;
                    if (!r.Ok || r.Break) return new Outcome { Ok = false, Break = true, Made = r.Made, Ms = (int)(Clock.Ms - t), Note = "做到" + Which + "时停在「" + line + "」：" + r.Note + "。前面 " + lap + " 个都做完了。先把这一个做完，再写 next 接着做后面的" };
                }
            }
            int n = turns.Count; string names = string.Join("、", turns.Skip(from + 1).Take(12).Select(x => Yanzi.Scene.Cut(x.Name, 40))) + (n - from > 13 ? " 等" : ""), told = n == 1 ? "只有这一个，做完了" : "其余 " + (n - from - 1) + " 个也照着做完了：" + names + "。一共 " + n + " 个，都做了"; var lines = gathered.ToList(); Forget();
            var named = Regex.Match(a.Target + " " + a.Text, @"(?:记?为|存为|得到|叫做?|=|->|as)\s*\{\s*([^{}]{1,24}?)\s*\}", RegexOptions.IgnoreCase); var cols = Regex.Match(a.Target + " " + a.Text, @"(?:列名?|标题|表头|columns?|heads?)\s*(?:是|为|[:：])?\s*(?<c>[^{}]+?)\s*$", RegexOptions.IgnoreCase); string call = named.Success ? named.Groups[1].Value : "清单";
            if (lines.Count > 0) { string whole = (cols.Success ? Regex.Replace(cols.Groups["c"].Value.Trim(' ', '「', '」'), @"\s*[,，、]\s*", ",") + "⏎" : "") + string.Join("⏎", lines); sheets.Keep(whole); sheets.Alias(call); told += "。每个 note 的一行合起来叫 {" + call + "}：" + Yanzi.Scene.Cut(whole, 500) + "。写出来就是 type {" + call + "}"; } Notes.Add("next → " + told); return new Outcome { Ms = (int)(Clock.Ms - t), Note = told };
        }

        /// <summary>A folder that the person wants to have, and that is not there yet, is made when something is to be put into it.</summary>
        bool Founded(string folder, Outcome o)
        {
            string parent = Path.GetDirectoryName(folder), name = Path.GetFileName(folder); if (parent == null || name.Length == 0 || !Directory.Exists(parent)) return false; bool said = Goal.IndexOf(folder, StringComparison.OrdinalIgnoreCase) >= 0 || Goal.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0 && Regex.IsMatch(Goal, "新建|建一?个|建好|创建|建立|要建|没有就建|new folder|create|make", RegexOptions.IgnoreCase) && Spoken(folder + "\\x"); if (!said) return false;
            Directory.CreateDirectory(folder); Add(o, "新建了文件夹 " + folder); return true;
        }

        readonly HashSet<string> penned = new HashSet<string>();        // the first lines of what was typed in this run
        static string First(string s) { int cut = s.IndexOfAny(new[] { '⏎', '\r', '\n' }); return (cut < 0 ? s : s.Substring(0, cut)).Trim(); }

        /// <summary>The same table is being written once more into the page that has it already: the new one takes the place of the old one, and is not put behind it.</summary>
        void Renew(Win page, string text, Outcome o)
        {
            string first = First(text); bool paper = string.Equals(page.App, "notepad", StringComparison.OrdinalIgnoreCase) && !Dialog(page); if (paper && first.Length > 3 && text.Contains("⏎") && penned.Contains(first)) { var doc = reader.Focused(); string has = doc == null || doc.Kind != "文档" && doc.Kind != "输入框" ? "" : doc.Value; if (has.Trim('\r', '\n').Length > first.Length && First(has) == first) { Hand.Press("ctrl+a"); Thread.Sleep(40); Add(o, "这一页里已经有同样开头的内容，整篇换成了新的"); } }
            if (paper && first.Length > 3) penned.Add(first);
        }
    }

    sealed partial class Pilot
    {
        /// <summary>`next`: what was shown with the first one, done for all the others. Nobody looks in between, but every step is carried out and checked like any other.</summary>
        Outcome Repeat(Act a)
        {
            return body.Others(a, x => { while (Person.Busy && !stop.IsCancellationRequested) Thread.Sleep(60); Say(Grammar.Plain(x, null)); var r = Step(x); log.Add(r.Ok ? "act" : "miss", x.Raw + (r.Ok ? (r.Note.Length > 0 ? " → " + r.Note : " → 完成") : " → 没做成：" + r.Note), "ms", r.Ms, "by", "each " + body.Which); return r; }, () => stop.IsCancellationRequested);
        }
    }
}
