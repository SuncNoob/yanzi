using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>Tables that stand in no window: the days from one date to another, with people taking turns; and a text whose times are all moved by the same amount.</summary>
    sealed partial class Sheets
    {
        const string day9 = @"(?<y>\d{4})\s*[-/.年]\s*(?<m>\d{1,2})\s*[-/.月]\s*(?<d>\d{1,2})\s*日?";
        static readonly Regex days9 = new Regex(@"^\s*(?:dates?|days|calendar|roster|日期表?|日历|排期|排班)\s*(?:from\b|从|自|：|:)?\s*(?=\d{4})", Any6), when9 = new Regex(day9), named9b = new Regex(@"\s*(?:记?为|存为|存成|作为|叫做?|\bas\b|->|→)\s*\{\s*(?<to>[^{}.．]{1,24}?)\s*\}\s*$", Any6);
        static readonly Regex turnsof9 = new Regex(@"(?:轮流|轮换|轮班|循环|依次|轮到|按顺序|\bcycle\b|\brotate\b|\bwith\b|\bby\b)?\s*(?:排|用|取|写|填)?\s*(?<of>\{[^{}]{1,40}\})\s*(?:轮流|循环|依次)?\s*(?:(?:作为?|叫做?|列名|\bas\b)\s*[「""“]?(?<col>[^\s「」""“”{},，。]{1,12})[」""”]?)?", Any6);
        static DateTime? Day9(Match m) { DateTime d; return DateTime.TryParseExact(m.Groups["y"].Value + "-" + m.Groups["m"].Value.PadLeft(2, '0') + "-" + m.Groups["d"].Value.PadLeft(2, '0'), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : (DateTime?)null; }

        /// <summary>data dates 2027-01-04 到 2027-01-15 工作日 轮流 {名单} 为 {表}. Null when the question is another one.</summary>
        string Days9(string q)
        {
            if (!days9.IsMatch(q)) return null; string name = null; var to = named9b.Match(q); if (to.Success) { name = to.Groups["to"].Value; q = q.Substring(0, to.Index); }
            var at = when9.Matches(q).Cast<Match>().ToList(); if (at.Count < 2) throw new Miss("要写从哪天到哪天：data dates 2027-01-04 到 2027-01-15 工作日 轮流 {名单} 为 {表}"); var a = Day9(at[0]); var b = Day9(at[1]); if (a == null || b == null) throw new Miss("没有这一天：" + (a == null ? at[0].Value : at[1].Value)); if (b < a || (b.Value - a.Value).TotalDays > 4000) throw new Miss("日期的先后不对，或者隔得太久");
            string how = q.Substring(at[1].Index + at[1].Length); var not = new HashSet<DateTime>(at.Skip(2).Where(m => Regex.IsMatch(q.Substring(0, m.Index), @"(?:不含|不排|除了?|跳过|去掉|except|skip|without)[^{}]*$", Any6)).Select(Day9).Where(d => d != null).Select(d => d.Value)); how = when9.Replace(how, "");
            const string week = "日一二三四五六"; bool free = Regex.IsMatch(how, @"工作日|周末(?:不|除外)|(?:不含|不排|跳过|除了?|去掉|没有)\s*(?:周末|周六|星期六|双休)|周六[、和,，]?\s*周?日\s*(?:不|除外|跳过)|weekdays?|workdays?|business", Any6); var only = Regex.Match(how, @"(?:每|只要|只排|逢)\s*(?<w>(?:(?:周|星期)?[一二三四五六日天]\s*[、和,，]?\s*)+)"); var keep = only.Success && !free ? only.Groups["w"].Value.Replace('天', '日').Where(c => week.IndexOf(c) >= 0).Select(c => (DayOfWeek)week.IndexOf(c)).ToList() : null; if (!only.Success && Regex.IsMatch(how, "只要周末|只排周末")) keep = new List<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday };
            var step = Regex.Match(how, @"(?:每隔?|every)\s*(?<n>\d+|[两三四五六七])\s*(?:天|日|days?)", Any6); int by = 1; if (step.Success && !int.TryParse(step.Groups["n"].Value, out by)) by = "两三四五六七".IndexOf(step.Groups["n"].Value, StringComparison.Ordinal) + 2; if (step.Success && step.Value.StartsWith("每隔", StringComparison.Ordinal)) by++;
            var people = new List<KeyValuePair<string, List<string>>>(); foreach (Match m in turnsof9.Matches(how)) { string of = m.Groups["of"].Value.Trim('{', '}', ' ', '　'); int dot = of.IndexOfAny(new[] { '.', '．' }); var cells = (dot > 0 ? Column9(of.Substring(0, dot).Trim(), of.Substring(dot + 1).Trim()) : null) ?? (Held(of) == null ? null : Held(of).Replace('⏎', '\n').Split('\n').ToList()); var s6 = cells == null || dot < 0 && Named6(of) != null && !Named6(of).List ? Named6(of) : null; if (s6 != null) cells = s6.Rows.Select(r => r[0]).ToList(); if (cells == null) throw new Miss("还没有取过「" + of + "」，先 read"); cells = cells.Select(x => Regex.Replace(x.Trim(), @"^\s*(?:\d{1,3}\s*[.、)）]|[-•·*])\s*", "")).Where(x => x.Length > 0).ToList(); if (cells.Count == 1) cells = Regex.Split(cells[0], @"\s*[、,，;；]\s*|\s{2,}").Where(x => x.Length > 0).ToList(); if (cells.Count == 0) throw new Miss("「" + of + "」是空的"); people.Add(new KeyValuePair<string, List<string>>(m.Groups["col"].Success ? m.Groups["col"].Value : dot > 0 ? of.Substring(dot + 1).Trim() : "", cells)); }
            var wanted = Wanted9(Goal).Where(x => !Regex.IsMatch(x, "^(?:日期|日子|星期几?|周几?|礼拜|序号|编号|第几天|date|day|weekday|no\\.?)$", Any6)).ToList(); for (int i = 0; i < people.Count; i++) if (!wanted.Contains(people[i].Key)) { if (wanted.Count == people.Count) people[i] = new KeyValuePair<string, List<string>>(wanted[i], people[i].Value); else if (people[i].Key.Length == 0) people[i] = new KeyValuePair<string, List<string>>("轮到", people[i].Value); }
            string pre = Regex.IsMatch(Goal, "星期[一二三四五六日天]") && !Regex.IsMatch(Goal, "周[一二三四五六日]\\s*(?:这样|的格式|这种)") ? "星期" : Regex.IsMatch(Goal, "礼拜[一二三四五六日天]") ? "礼拜" : "周"; var rows = new List<string[]> { new[] { "日期", "星期", "序号" }.Concat(people.Select(p => p.Key)).ToArray() }; int n = 0; for (var d = a.Value; d <= b.Value; d = d.AddDays(by)) { if (not.Contains(d) || free && (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) || keep != null && !keep.Contains(d.DayOfWeek)) continue; rows.Add(new[] { d.ToString("yyyy-MM-dd"), pre + week[(int)d.DayOfWeek], (n + 1).ToString() }.Concat(people.Select(p => p.Value[n % p.Value.Count])).ToArray()); n++; }
            if (n == 0) throw new Miss("这段时间里一天也不剩，条件写得太窄了：" + how.Trim()); int total; Add(name ?? "日期", rows, false, out total, true); Loose = false; Text = Exact = ""; var s9 = all[all.Count - 1]; var t9 = Table(s9); Keep(s9, t9, t9.Select("", "[" + Nr + "]"), ""); Got[""] = written; made6 = s9; if (name != null) { Alias(name); Link(name); }
            return "排出 " + n + " 天：" + string.Join("；", rows.Skip(1).Take(8).Select(r => string.Join(" ", r.Where((x, i) => i != 2)))) + (n > 8 ? "；……；" + string.Join(" ", rows.Last().Where((x, i) => i != 2)) : "") + "。" + (free ? "周六周日没有排，法定假日没有另外扣掉。" : "") + "列有 " + string.Join("、", rows[0]) + (name != null ? "，这张表叫 {" + name + "}" : "") + "，写出来是 type {表格}";
        }

        /// <summary>The columns that the goal names for the first line of a file.</summary>
        static List<string> Wanted9(string goal) { var m = Regex.Match(goal ?? "", @"(?:第一行|首行|表头|标题行|列名?|列是|列为)\s*(?:依次)?(?:是|写成?|为|用|：|:)?\s*[「""“]?(?<l>[^「」""“”。；;\n]{3,120})"); return !m.Success ? new List<string>() : m.Groups["l"].Value.Split(',', '，', '、').Select(x => x.Trim()).TakeWhile(x => x.Length > 0 && x.Length <= 12 && !Regex.IsMatch(x, "写成|按|每|存|只写|保留")).ToList(); }

        // ---- times

        static readonly Regex moves9 = new Regex(@"^\s*(?:shift|delay|advance|平移|偏移|移动|调整|(?:时间)?(?:整体|全部|都)?(?=提前|推[后迟]|延[后迟]|加|减))\s*(?:时间)?\s*(?<of>\{[^{}.．]{1,24}\})?\s*(?:里面?|之?中|中?的)?\s*(?:所有|全部|每个|整体)?的?\s*(?:时间|字幕)?\s*(?:都|by\b)?\s*(?<sign>[-+−–]|提前|推[后迟]|延[后迟]|加|减|早|晚|earlier|later)?\s*(?<n>\d+(?:\.\d+)?)\s*(?<u>毫秒|ms|秒钟?|s(?:ec(?:ond)?s?)?|分钟?|m(?:in(?:ute)?s?)?|小时|h(?:ours?)?)\s*(?<after>earlier|later|提前|推[后迟]|延[后迟])?\s*$", Any6);
        static readonly Regex stamp9 = new Regex(@"(?<![\d:.,])(?<h>\d{1,3}):(?<m>[0-5]\d):(?<s>[0-5]\d)(?:(?<c>[,.])(?<f>\d{1,3}))?(?![\d:])", RegexOptions.Compiled), lyric9 = new Regex(@"(?<=\[)(?<m>\d{1,3}):(?<s>[0-5]\d)(?:(?<c>[.:])(?<f>\d{1,3}))?(?=\])", RegexOptions.Compiled);

        /// <summary>data shift {字幕} -2.5 秒 为 {新}: every time in a text, moved by the same amount and written the way it was.</summary>
        string Moved9(string q)
        {
            string name = null; var to = named9b.Match(q); string rest = q; if (to.Success) { name = to.Groups["to"].Value; rest = q.Substring(0, to.Index); } var m = moves9.Match(rest); if (!m.Success) return null; string of = m.Groups["of"].Value.Trim('{', '}', ' '), text = of.Length > 0 ? Held(of) : Exact.Length > 0 ? Exact : Text; if (string.IsNullOrEmpty(text)) { if (of.Length == 0) return null; throw new Miss("还没有取过「" + of + "」，先 read 全文 为 {" + of + "}"); }
            string way = m.Groups["sign"].Value + m.Groups["after"].Value + (Regex.IsMatch(rest, @"^\s*(?:advance)\b", Any6) ? "earlier" : ""), unit = m.Groups["u"].Value.ToLowerInvariant(); bool back = Regex.IsMatch(way, "[-−–]|提前|减|早|earlier", Any6); decimal ms = decimal.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture) * (unit == "毫秒" || unit == "ms" ? 1 : unit[0] == '秒' || unit[0] == 's' ? 1000 : unit[0] == '分' || unit[0] == 'm' ? 60000 : 3600000); if (back) ms = -ms; int n = 0, low = 0, round = 0;
            Func<Match, bool, string> move = (x, hours) =>
            {
                string f = x.Groups["f"].Value; long was = (hours ? long.Parse(x.Groups["h"].Value) * 3600000 : 0) + long.Parse(x.Groups["m"].Value) * 60000 + long.Parse(x.Groups["s"].Value) * 1000 + (f.Length == 0 ? 0 : (long)(decimal.Parse("0." + f, CultureInfo.InvariantCulture) * 1000)), now = was + (long)ms; n++; if (now < 0) { now = 0; low++; }
                long one = f.Length == 0 ? 1000 : f.Length == 1 ? 100 : f.Length == 2 ? 10 : 1; if (now % one != 0) { round++; now = (now + one / 2) / one * one; } long h = hours ? now / 3600000 : 0, mi = (now - h * 3600000) / 60000, se = now / 1000 % 60; return (hours ? h.ToString().PadLeft(x.Groups["h"].Length, '0') + ":" : "") + mi.ToString("00") + ":" + se.ToString("00") + (f.Length == 0 ? "" : x.Groups["c"].Value + (now % 1000 / one).ToString().PadLeft(f.Length, '0'));
            };
            string made = stamp9.Replace(text, x => move(x, true)); if (n == 0) made = lyric9.Replace(text, x => move(x, false)); if (n == 0) throw new Miss("里面没有 00:01:02,500 或 [01:02.50] 这样的时间"); Keep(made.Replace("\r\n", "\n").Replace("\n", "⏎")); if (name != null) { Alias(name); Name(name, made.Replace("\r\n", "\n").Replace("\n", "⏎")); }
            var a = stamp9.Match(text); var b = stamp9.Match(made); if (!a.Success) { a = lyric9.Match(text); b = lyric9.Match(made); } return n + " 处时间都" + (back ? "提前" : "推后") + "了 " + m.Groups["n"].Value + " " + m.Groups["u"].Value + "，第一处 " + a.Value + " → " + b.Value + (low > 0 ? "；注意：有 " + low + " 处会早于 0，写成了 0" : "") + (round > 0 ? "；有 " + round + " 处四舍五入到了原来的精度" : "") + "。别的字一个没动，整篇是 {" + (name ?? "结果") + "}";
        }

        // ---- a text that is a table

        /// <summary>The table that was laid out of a text when it was read, heading first. Null when there is none, or only a few lines, or when it is a piece of it.</summary>
        public List<string[]> Behind9(string name, string text)
        {
            var s = name.Length > 0 && name.IndexOf('\\') < 0 ? Named6(name) : null; if (s != null && !s.List && !s.Unnamed && s.There == 0 && s.Rows.Count > 4 && s.Head.Length > 1) return new List<string[]> { s.Head }.Concat(s.Rows).ToList(); if (string.IsNullOrEmpty(text) || text.Length > 2000000) return null;
            char cut = Cutter; int odd = Oddities; bool list; var rows = Parse(text, out list); Cutter = cut; Oddities = odd; return rows == null || list || rows.Count < 6 || rows[0].Length < 2 ? null : rows;
        }
        /// <summary>The column of this name, also when it has it in the other language. -1 when there is none, or more than one.</summary>
        public static int Column8(string[] head, string name) { int k = Array.FindIndex(head, h => string.Equals(h.Trim(), name, StringComparison.OrdinalIgnoreCase)); if (k >= 0) return k; var twin = Enumerable.Range(0, head.Length).Where(i => Tongue.Twin(head[i], name)).ToList(); return twin.Count == 1 ? twin[0] : -1; }

        // ---- a share of the wrong half

        static readonly Regex free9 = new Regex("可用|剩余|空闲|未用|还剩|剩下|free|available|remaining|unused", Any6), used9 = new Regex("已用|已使用|占用|用掉|用了|used", Any6), rest9 = new Regex(@"(?<![\d.\w}])(?:1|100\s*%?)\s*[-−–]\s*\(?\s*(?:100\s*\*\s*)?(?<a>[\d.,]+|\{[^{}]+\})\s*[/÷]\s*(?<b>[\d.,]+|\{[^{}]+\})"), part9 = new Regex(@"^\s*(?:round\s*)?\(*\s*(?<a>[\d.,]+|\{[^{}]+\})\s*[/÷]\s*(?<b>[\d.,]+|\{[^{}]+\})", Any6);
        /// <summary>1 - 可用 / 容量 where the goal asks for what is left, or 已用 / 容量: that is the other half. Null when the sum is all right, or when it cannot be told.</summary>
        public string Share9(string sum)
        {
            string goal = Goal ?? ""; if (!Regex.IsMatch(goal, "%|百分|比例|占比|percent", Any6)) return null; bool left = Regex.IsMatch(goal, "剩余|还剩|剩下|可用|空闲|free|available|remaining", Any6), gone = Regex.IsMatch(goal, "已用|已使用|使用率|占用|用了|用掉|used|usage", Any6); if (left == gone) return null; var m = rest9.Match(sum); bool other = m.Success; if (!other) { m = part9.Match(sum); if (!m.Success) return null; }
            string a = m.Groups["a"].Value, name; if (a[0] == '{') name = a.Trim('{', '}', ' '); else { string digits = Regex.Replace(a, "[^0-9]", ""); if (digits.Length < 3) return null; var of = taken.Where(t => t.Value.Any(v => v.Value != null && Regex.Replace(v.Value, "[,，]", "").Contains(a.Replace(",", "")))).Select(t => t.Key).Where(k => free9.IsMatch(k) != used9.IsMatch(k)).Distinct().ToList(); if (of.Count != 1) return null; name = of[0]; }
            bool isfree = free9.IsMatch(name), isused = used9.IsMatch(name); if (isfree == isused) return null; bool gives = isfree != other; /* true: what is left */ if (gives == left) return null;
            return "「" + name + "」" + (isfree ? "本来就是剩下的" : "是用掉的") + "，这样算出来是" + (left ? "用掉的" : "剩下的") + "比例，目标要的是" + (left ? "剩余" : "已用") + "的。改成 calc round(" + (isfree == left ? "" : "(1 - ") + a + " / " + m.Groups["b"].Value + (isfree == left ? "" : ")") + " * 100, 1)";
        }

        // ---- files that are the same

        static readonly Regex twins9 = new Regex("重复|一模一样|去重|内容(?:都|完全)?(?:一样|相同|一致)|(?:一样|相同|同样|一致)的?(?:文件|图片|照片|内容|副本)|duplicate|identical", Any6);
        /// <summary>The list of a folder. When the goal is about files that hold the same, three more columns say which ones do, byte for byte.</summary>
        public List<string[]> Shelf9(string dir)
        {
            var rows = Folder.List(dir); if (rows.Count < 3 || !twins9.IsMatch(Goal ?? "")) return rows; int size = Array.IndexOf(rows[0], "字节"); if (size < 0) return rows; var print = new string[rows.Count]; long much = 0;
            foreach (var same in Enumerable.Range(1, rows.Count - 1).Where(i => rows[i][size].Length > 0).GroupBy(i => rows[i][size]))
            {
                if (same.Count() == 1) { print[same.First()] = "独-" + same.Key; continue; } foreach (int i in same) { much += long.Parse(same.Key); if (much > 1500000000) return rows; try { using (var sha = SHA1.Create()) using (var f = new FileStream(Path.Combine(dir, rows[i][0]), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) print[i] = BitConverter.ToString(sha.ComputeHash(f), 0, 6).Replace("-", ""); } catch (IOException) { return rows; } catch (UnauthorizedAccessException) { return rows; } }
            }
            var count = print.Where(p => p != null).GroupBy(p => p).ToDictionary(g => g.Key, g => g.Count()); var nth = new Dictionary<string, int>(); for (int i = 0; i < rows.Count; i++) { int k = 0; if (i > 0 && print[i] != null) { nth.TryGetValue(print[i], out k); nth[print[i]] = ++k; } rows[i] = rows[i].Concat(i == 0 ? new[] { "指纹", "相同数", "组内第几" } : print[i] == null ? new[] { "", "", "" } : new[] { print[i], count[print[i]].ToString(), k.ToString() }).ToArray(); } return rows;
        }
        /// <summary>What these columns mean, in a sentence. Null when they are not there.</summary>
        public static string Shelved9(List<string[]> rows) { int c = Array.IndexOf(rows[0], "组内第几"); if (c < 0) return null; int more = rows.Skip(1).Count(r => r[c].Length > 0 && r[c] != "1"), sets = rows.Skip(1).Count(r => r[c] == "2"); return "指纹一样的就是内容一模一样（逐字节比过），相同数是一共几个，组内第几按文件名排：" + (more == 0 ? "没有内容重复的文件" : sets + " 组重复，多余的 " + more + " 个就是 data rows where 组内第几 > 1"); }
    }
}
