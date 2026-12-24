using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>What a goal says about the shape of things: what stands in every line of a file, how a figure is to be written, what a difference between two folders is called.</summary>
    sealed partial class Sheets
    {
        const string word6 = @"[^\s,，、|；;。：:「」“”""（）()]{1,12}";
        static readonly Regex each6 = new Regex(@"(?:每一?[行条]|一行一[条个])\s*(?:都?是|写着|写的是|记着|写了|有|为|的?格式[是为]?)?\s*[：:]?\s*[「“""（(]?\s*(?<h>" + word6 + @"(?:[ \t,，、|]+" + word6 + @"){1,8})\s*(?=[」”""）)，,。；;\n]|$)");

        /// <summary>每行是「任务名 开始日期 天数」, and every line of the file has just as many parts: then it is a table, and these are its columns. Null otherwise.</summary>
        public List<string[]> Described6(string text)
        {
            if (Goal.Length == 0 || string.IsNullOrEmpty(text) || text.Length > 2000000) return null; List<string> lines = null;
            foreach (Match m in each6.Matches(Goal))
            {
                var head = Regex.Split(m.Groups["h"].Value.Trim(), @"[\s,，、|]+").Where(x => x.Length > 0).ToArray(); if (head.Length < 2 || head.Distinct().Count() < head.Length) continue; lines = lines ?? text.Replace("\r\n", "\n").Replace('⏎', '\n').Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList(); if (lines.Count == 0) return null;
                foreach (var cut in new[] { "\t", "|", ",", "，", "、", " " })
                {
                    if (!lines.All(l => l.IndexOf(cut, StringComparison.Ordinal) > 0)) continue; var by = new Regex(cut == " " ? @"\s+" : @"\s*" + Regex.Escape(cut) + @"\s*"); var rows = lines.Select(l => by.Split(l, cut == " " ? head.Length : 0)).ToList(); if (!rows.All(r => r.Length == head.Length && r.All(c => c.Trim().Length > 0))) continue;
                    if (rows[0].SequenceEqual(head)) rows.RemoveAt(0); if (rows.Count == 0) return null; rows.Insert(0, head); return rows;
                }
            }
            return null;
        }

        static readonly Regex section6 = new Regex(@"^\s*(?<m>[#＃]{1,4}\s*|[【\[〔]\s*|[一二三四五六七八九十\d]{1,3}\s*[、.．]\s*)?(?<k>[^\s：:。，,；;【】\[\]#＃][^：:。，,；;【】\[\]]{0,14}?)\s*[】\]〕]?\s*(?<c>[：:])?\s*$");
        /// <summary>What stands below a heading that has a line of its own, down to the next heading.</summary>
        Dictionary<string, string> Sections6(string text)
        {
            var o = new Dictionary<string, string>(); var lines = text.Split('\n').Select(l => l.TrimEnd()).ToList(); Func<string, string> head = l => { var m = section6.Match(l); if (!m.Success) return null; string k = m.Groups["k"].Value.Trim(); return k.Length > 1 && (m.Groups["c"].Success || m.Groups["m"].Success && !char.IsDigit(m.Groups["m"].Value[0]) || Goal.Contains("「" + k + "」") || Goal.Contains("“" + k + "”")) ? k : null; };
            for (int i = 0; i < lines.Count; i++)
            {
                string k = head(lines[i]); if (k == null) continue; var below = new List<string>(); int n = i + 1; for (; n < lines.Count && head(lines[n]) == null && !tag.IsMatch(lines[n]); n++) below.Add(lines[n]); while (below.Count > 0 && below[below.Count - 1].Trim().Length == 0) below.RemoveAt(below.Count - 1); while (below.Count > 0 && below[0].Trim().Length == 0) below.RemoveAt(0); if (below.Count > 0) o[k] = o.ContainsKey(k) ? null : string.Join("⏎", below); i = n - 1;
            }
            foreach (var k in o.Where(x => x.Value == null).Select(x => x.Key).ToList()) o.Remove(k); return o;
        }

        // ---- how a figure is to be written

        static readonly Regex sample6 = new Regex(@"^(?<a>[^\d.%]{0,6})(?<n>\d+(?:\.\d+)?)(?<b>[^\d]{0,6})$");
        /// <summary>涨幅写成 12.5% 这样: the example that the goal gives for this column, or null.</summary>
        Match Example6(string name)
        {
            if (Goal.Length == 0 || string.IsNullOrEmpty(name) || name.Length < 2) return null; var m = Regex.Match(Goal, Regex.Escape(name) + @"\s*(?:都|要|全部|一律|统一)?\s*(?:写成|写作|写为|显示成|显示为|记成|格式[是为像]?|用|像|如)\s*[「“""]?(?<e>[^\s「」“”""，,。；;（）()]{1,14}?)[」”""]?\s*(?:这样|这种|的?样子|的?格式|的?形式|的?写法)"); if (!m.Success) return null; var s = sample6.Match(m.Groups["e"].Value); return s.Success ? s : null;
        }
        static string Like6(decimal v, Match e, bool hundred)
        {
            string n = e.Groups["n"].Value, b = e.Groups["b"].Value; int dot = n.IndexOf('.'), places = dot < 0 ? 0 : n.Length - dot - 1; if (b.StartsWith("%", StringComparison.Ordinal) && !hundred) v *= 100; v = Math.Round(v, places, MidpointRounding.AwayFromZero); string s = v.ToString("F" + places, CultureInfo.InvariantCulture); if (dot < 0 && n.Length > 1 && n[0] == '0') s = s.PadLeft(n.Length, '0'); return e.Groups["a"].Value + s + b;
        }

        /// <summary>A figure that was just worked out is written the way the goal shows it. Says what it did, or null.</summary>
        public string Formed6(string text)
        {
            var nm = naming6.Match(text); if (!nm.Success) return null; string name = nm.Groups["n"].Value, f = nm.Groups["f"].Value; int dot = name.LastIndexOfAny(new[] { '.', '．' }); if (dot > 0) name = name.Substring(dot + 1).Trim(); var e = Example6(name); if (e == null) return null; bool percent = e.Groups["b"].Value.StartsWith("%", StringComparison.Ordinal), hundred = Regex.IsMatch(f, @"\*\s*100(?![\d.])|(?<![\d.])100\s*\*|百分"); if (!percent && Regex.IsMatch(f, "[\"“]")) return null; decimal v;
            var s = all.LastOrDefault(x => x.Head.Contains(name) && !x.List); if (s != null && s.Rows.Count > 0)
            {
                int c = Array.IndexOf(s.Head, name); var cells = s.Rows.Select(r => r[c].Trim()).ToList(); if (cells.All(x => x.Length == 0) || !cells.All(x => x.Length == 0 || decimal.TryParse(x, NumberStyles.Number, CultureInfo.InvariantCulture, out v))) return null; var now = cells.Select(x => x.Length == 0 ? x : Like6(decimal.Parse(x, NumberStyles.Number, CultureInfo.InvariantCulture), e, hundred)).ToList(); if (now.SequenceEqual(cells)) return null;
                Dictionary<string, string> held; string was = string.Join("⏎", cells); for (int i = 0; i < now.Count; i++) { s.Rows[i] = s.Rows[i].ToArray(); s.Rows[i][c] = now[i]; } s.Made = null; if (taken.TryGetValue(name, out held) && held[""] == was) taken[name] = new Dictionary<string, string> { { "", string.Join("⏎", now) } };
                var t = Table(s); Keep(s, t, t.Select("", "[" + Nr + "]"), string.Join("⏎", now)); if (s.Called != null && taken.ContainsKey(s.Called)) { var whole = new Dictionary<string, string>(Got); whole[""] = written; taken[s.Called] = whole; manifold.Remove(s.Called); shaped.Remove(s.Called); } return "。「" + name + "」按目标写成了 " + now[0] + " 这样";
            }
            string one = Got.ContainsKey("") ? Got[""] : ""; if (!decimal.TryParse(one, NumberStyles.Number, CultureInfo.InvariantCulture, out v)) return null; string said = Like6(v, e, hundred); if (said == one) return null; Keep(said); Alias(nm.Groups["n"].Value); return "。按目标写成 " + said;
        }

        /// <summary>The cells of one line, null when there are not that many.</summary>
        public static string[] Split6(string line, int cells)
        {
            if (line.Trim().Length == 0) return null; bool list; var r = Parse(string.Join(",", Enumerable.Range(0, cells).Select(k => "c" + k)) + "\n" + line, out list); Cutter = '\0'; Oddities = 0; return r != null && r.Count == 2 && r[1].Length == cells ? r[1] : null;
        }

        /// <summary>图片 stands for every kind of picture in a folder's list, whatever Windows calls the kind.</summary>
        static bool Kind6(string type, string word)
        {
            string p; switch (word) { case "图片": case "图像": case "照片": case "image": case "picture": p = "jpe?g|png|gif|bmp|webp|tiff?|heic|svg|ico|jfif|图片|图像|image"; break; case "视频": case "video": p = "mp4|mov|avi|mkv|wmv|flv|webm|m4v|视频|video"; break; case "音频": case "音乐": case "歌曲": case "audio": case "music": p = "mp3|wav|flac|m4a|aac|ogg|wma|音频|audio"; break; case "文档": case "document": p = "docx?|pdf|txt|rtf|odt|md|文本文档|文档|document"; break; case "表格": case "电子表格": p = "xlsx?|csv|ods|工作表|表格"; break; case "压缩包": case "压缩文件": case "archive": p = "zip|rar|7z|tar|gz|压缩"; break; default: { var e8 = Regex.Match(word.Trim(), @"^(?:\*?\.)?(?<e>[A-Za-z][A-Za-z0-9]{1,4})$"); if (!e8.Success) return false; string x8 = e8.Groups["e"].Value.ToLowerInvariant(); if (x8 == "txt" && Regex.IsMatch(type, "文本文档|text document", RegexOptions.IgnoreCase)) return true; return Regex.IsMatch(type.Trim(), "^(?:" + (x8 == "jpg" || x8 == "jpeg" ? "jpe?g" : x8) + @")\s*(?:文件|file|图片文件|图像)$", RegexOptions.IgnoreCase); } }
            return Regex.IsMatch(type.Trim(), @"^(?:" + p + @")\b|^(?:" + p + @")\s*文件|(?:图片|图像|视频|音频|文档|压缩)", RegexOptions.IgnoreCase) && Regex.IsMatch(type, "(?:" + p + ")", RegexOptions.IgnoreCase);
        }

        // ---- two of a kind

        static readonly Regex pairs6 = new Regex(@"^\s*(?<k>[^=：:#;\[][^=：:]{0,60}?)\s*[=：:]\s*(?<v>.*?)\s*$");
        /// <summary>Two lists of 名 = 值: which values are others now. As a table under the goal's own heading. Null when they are not of this kind.</summary>
        string Valued6(string a, List<string> x, string b, List<string> y)
        {
            Func<List<string>, List<string[]>> cut = l => { string part = ""; var o = new List<string[]>(); foreach (var s in l) { var h = Regex.Match(s, @"^\s*\[(?<n>[^\]]+)\]\s*$"); if (h.Success) { part = h.Groups["n"].Value + "."; continue; } if (Regex.IsMatch(s, @"^\s*(?:[#;]|//)")) continue; var m = pairs6.Match(s); if (!m.Success) return null; o.Add(new[] { part + m.Groups["k"].Value.Trim(), m.Groups["v"].Value }); } return o; };
            var p = cut(x); var q = cut(y); if (p == null || q == null || p.Count < 2 || q.Count < 2 || p.Select(r => r[0]).Distinct().Count() < p.Count || q.Select(r => r[0]).Distinct().Count() < q.Count) return null; var was = p.ToDictionary(r => r[0], r => r[1]); var now = q.ToDictionary(r => r[0], r => r[1]); if (!was.Keys.Any(now.ContainsKey)) return null;
            bool shorter = was.Keys.All(k => k.IndexOf('.') > 0 && was.Keys.Count(z => z.Substring(z.IndexOf('.') + 1) == k.Substring(k.IndexOf('.') + 1)) == 1) && now.Keys.All(k => now.Keys.Count(z => z.Substring(z.IndexOf('.') + 1) == k.Substring(k.IndexOf('.') + 1)) == 1); Func<string, string> name = k => shorter ? k.Substring(k.IndexOf('.') + 1) : k;
            var changed = p.Where(r => now.ContainsKey(r[0]) && now[r[0]] != r[1]).Select(r => new[] { name(r[0]), r[1], now[r[0]] }).ToList(); var gone = p.Where(r => !now.ContainsKey(r[0])).ToList(); var come = q.Where(r => !was.ContainsKey(r[0])).ToList(); bool more = Regex.IsMatch(Goal, "新增|增加|删除|删掉|没有了|多出|少了|added|removed", RegexOptions.IgnoreCase); if (more) { changed.AddRange(gone.Select(r => new[] { name(r[0]), r[1], "" })); changed.AddRange(come.Select(r => new[] { name(r[0]), "", r[1] })); }
            var want = heads6.Matches(Goal).Cast<Match>().Select(m => m.Groups["h"].Value.Split(',').Select(z => z.Trim()).ToArray()).FirstOrDefault(h => h.Length == 3) ?? new[] { "项", "旧值", "新值" }; var s6 = new Sheet { From = a + " → " + b, Head = want, Cut = ',', Joined = true }; s6.Rows.AddRange(changed); if (changed.Count == 0) { Keep("没有"); return "两边都有的项，值全都一样"; }
            all.Add(s6); made6 = s6; chosen = null; just = false; var t = Table(s6); Keep(s6, t, t.Select("", "[" + Nr + "]"), ""); Got[""] = written; many = false; return "值改过的有 " + (changed.Count - (more ? gone.Count + come.Count : 0)) + " 项：" + string.Join("；", changed.Take(20).Select(r => string.Join(" | ", r))) + (gone.Count > 0 ? "。只在「" + a + "」里有：" + string.Join("、", gone.Select(r => name(r[0]))) : "") + (come.Count > 0 ? "。只在「" + b + "」里有：" + string.Join("、", come.Select(r => name(r[0]))) : "") + (more || gone.Count + come.Count == 0 ? "" : "，没有放进表里") + "。写出来就是 type {表格}，第一行是「" + string.Join(",", want) + "」";
        }

        /// <summary>Two folders: which files came, which went, and which are not the same any more. As a table when the goal has a heading of two columns for it.</summary>
        public string Changes6(string a, string b, List<string> come, List<string> gone, List<string> other)
        {
            Func<string, string, string> said = (words, usual) => { var m = Regex.Match(Goal, words); return m.Success ? m.Value : usual; }; var head = heads6.Matches(Goal).Cast<Match>().Select(m => m.Groups["h"].Value.Split(',').Select(z => z.Trim()).ToArray()).FirstOrDefault(h => h.Length == 2 && Regex.IsMatch(h[1], "变化|状态|情况|差异|类型|说明|改动|change|status", RegexOptions.IgnoreCase)); if (head == null) return null;
            var s6 = new Sheet { From = a + " → " + b, Head = head, Cut = ',', Joined = true }; foreach (var f in come) s6.Rows.Add(new[] { f, said("新增|增加|新加", "新增") }); foreach (var f in gone) s6.Rows.Add(new[] { f, said("删除|删掉|移除", "删除") }); foreach (var f in other) s6.Rows.Add(new[] { f, said("修改|改动|变更", "修改") }); if (s6.Rows.Count == 0) return null; var nat = new Folder.Natural(); s6.Rows.Sort((p, q) => nat.Compare(p[0], q[0]));
            var parts = new Dictionary<string, string>(Got); all.Add(s6); made6 = s6; chosen = null; just = false; var t = Table(s6); Keep(s6, t, t.Select("", "[" + Nr + "]"), ""); Got[""] = written; many = false; foreach (var k in parts) if (k.Key.Length > 0 && !Got.ContainsKey(k.Key)) Got[k.Key] = k.Value; return "。按目标的表头排成了一张表：" + string.Join("；", s6.Rows.Take(20).Select(r => string.Join(" | ", r))) + "。写出来就是 type {表格}，第一行是「" + string.Join(",", head) + "」";
        }

        /// <summary>Under a heading with cells that the table itself does not have, but that follow from it: the rank, or what belongs to each group. Null when one of them cannot be told.</summary>
        string Laid6(Sheet s, string[] want, out string how)
        {
            how = null; var used = new HashSet<string>(); var cols = new object[want.Length][]; var told = new string[want.Length]; Func<string, object[]> column = h => s.Rows.Select(r => (object)r[Array.IndexOf(s.Head, h)].Trim()).ToArray();
            for (int turn = 0; turn < 3; turn++) for (int i = 0; i < want.Length; i++)
            {
                if (cols[i] != null) continue; string w = want[i], h = turn == 0 ? Head6(s, w, false) : turn == 1 ? s.Head.Where(x => !used.Contains(x) && (Tongue.Same(x, w) || x.Length > 1 && w.Length > 1 && (x.Contains(w) || w.Contains(x)))).Take(2).ToList().Count == 1 ? s.Head.First(x => !used.Contains(x) && (Tongue.Same(x, w) || x.Length > 1 && w.Length > 1 && (x.Contains(w) || w.Contains(x)))) : null : null; if (h != null && used.Add(h)) { cols[i] = column(h); told[i] = h; continue; } if (turn != 2) continue;
                if (s.Parts == null) { var hid = Hidden6(s, w); if (hid != null) { cols[i] = hid; told[i] = w; continue; } } var left = s.Head.Where(x => !used.Contains(x)).ToList(); int open = cols.Count(c => c == null);
                if (s.Parts != null && s.Parts.Count == s.Rows.Count && s.Of6 != null) { string from = s.Of6.List || s.Of6.Head.Length == 1 ? s.Of6.Head[0] : Head6(s.Of6, w, true); if (from != null && open > left.Count && (left.Count == 0 || i == want.Length - 1 || s.Of6.Head.Contains(w))) { int c = Array.IndexOf(s.Of6.Head, from); string by = Between6(w); cols[i] = s.Parts.Select(p => (object)string.Join(by, p.Select(r => r[c].Trim()).Where(x => x.Length > 0))).ToArray(); told[i] = "这一组的" + (s.Of6.List ? "内容" : from); continue; } }
                if (left.Count == 1 && open == 1 || left.Count == open && left.Count + used.Count == s.Head.Length) { used.Add(left[0]); cols[i] = column(left[0]); told[i] = left[0]; }
            }
            if (cols.Any(c => c == null)) return null; Func<string, string> cell = x => x.IndexOf(',') >= 0 || x.IndexOf('"') >= 0 ? "\"" + x.Replace("\"", "\"\"") + "\"" : x; how = "按目标的第一行排的：" + string.Join("，", want.Select((w, i) => w + (told[i] == w ? "" : "←" + told[i]))); return string.Join("⏎", new[] { string.Join(",", want) }.Concat(Enumerable.Range(0, s.Rows.Count).Select(k => string.Join(",", cols.Select(c => cell(Text6(c[k])))))));
        }
        /// <summary>同一组的单词用空格隔开</summary>
        string Between6(string of) { var m = Regex.Match(Goal, @"用\s*[「“""]?(?<s>空格|顿号|逗号|分号|斜杠|竖线|加号|[、,，;；/|+])[」”""]?\s*(?:来|符号)?\s*(?:隔开|分开|分隔|连接|连起来|隔)"); switch (m.Groups["s"].Value) { case "空格": return " "; case "顿号": case "": return "、"; case "逗号": return ","; case "分号": return ";"; case "斜杠": return "/"; case "竖线": return "|"; case "加号": return "+"; default: return m.Groups["s"].Value; } }

        /// <summary>data split {全文} by 第*章: a text cut at its headings, a row for every piece.</summary>
        string Split7(string of, string how)
        {
            string text = Held(of); if (text == null) throw new Miss("还没有取过「" + of + "」，先 read 全文 为 {" + of + "}"); var lines = text.Replace("\r\n", "\n").Split('\n').ToList(); string how7 = how.Trim(' ', '"', '\'', '「', '」', '“', '”', '/'); bool blanks7 = Regex.IsMatch(text.Trim().Replace("\r\n", "\n"), @"\n[ \t　]*\n"), gap = Regex.IsMatch(how7, @"^(?:每?个?(?:空行|空白行|段落?|自然段)|blank\s*lines?|empty\s*lines?|paragraphs?|(?:⏎|\\n|\\r){2,}\+?|\\n\\s\*\\n)$", RegexOptions.IgnoreCase), each7 = !gap && Regex.IsMatch(how7, @"^(?:每?一?行|换行符?|回车|⏎|\\n|\\r\\n|lines?|newlines?)$", RegexOptions.IgnoreCase); if (each7 && blanks7) gap = true; string p = Regex.Escape(how).Replace("\\ ", " ").Replace("\\*", "*"); p = Regex.Replace(p, @"(?<=第)\s*(?:[XxNn一1]|\.{2,3}|…+|几|\*)\s*(?=[^\s*])", "*"); p = p.Replace("*", "[^\\n]{1,12}?"); Regex head; try { head = new Regex(@"^\s*" + p, RegexOptions.IgnoreCase); } catch (ArgumentException) { throw new Miss("看不懂按什么切：「" + how + "」。写一行标题的样子，比如 data split {" + of + "} by 第*章 为 {章}"); }
            var s = new Sheet { From = of, Head = new[] { "标题", "正文", "全文" }, Cut = ',', Joined = true }; string title = null, swapped8 = ""; var body = new List<string>(); int before = 0; Action close = () => { while (body.Count > 0 && body[body.Count - 1].Trim().Length == 0) body.RemoveAt(body.Count - 1); while (body.Count > 0 && body[0].Trim().Length == 0) body.RemoveAt(0); if (title != null) s.Rows.Add(new[] { title, string.Join("⏎", body), title + (body.Count > 0 ? "⏎" + string.Join("⏎", body) : "") }); else before = body.Count(l => l.Trim().Length > 0); body.Clear(); };
            if (!gap && !each7 && blanks7 && !lines.Any(head.IsMatch)) { gap = true; swapped8 = "。没有一行是「" + how + "」这样开头的，改成按空行切"; } if (each7 && !gap) { foreach (var l in lines.Where(x => x.Trim().Length > 0)) s.Rows.Add(new[] { l.Trim(), l.TrimEnd(), l.TrimEnd() }); before = 0; } else if (gap) { foreach (var l in lines.Concat(new[] { "" })) { if (l.Trim().Length > 0) { if (title == null) title = l.Trim(); else body.Add(l.TrimEnd()); continue; } if (title != null) close(); title = null; } before = 0; foreach (var r7 in s.Rows) if (r7[1].Length == 0) r7[1] = r7[2]; } else { foreach (var l in lines) { if (head.IsMatch(l)) { close(); title = l.Trim(); } else body.Add(l.TrimEnd()); } close(); }
            if (s.Rows.Count == 0) throw new Miss("没有一行是「" + how + "」这样开头的，切不开。开头几行是：" + string.Join("；", lines.Where(l => l.Trim().Length > 0).Take(4).Select(l => Scene.Cut(l.Trim(), 40)))); s.Nth7 = Enumerable.Range(1, s.Rows.Count).ToList(); all.Add(s); made6 = s; chosen = null; just = false; sorted1 = null; plainly = false; var t = Table(s); Keep(s, t, t.Select("", "[" + Nr + "]"), ""); Got[""] = written; many = false;
            return "切成了 " + s.Rows.Count + " 段：" + string.Join("、", s.Rows.Take(30).Select(r => Scene.Cut(r[0], 40))) + (s.Rows.Count > 30 ? "……" : "") + (before > 0 ? "。第一个标题前面还有 " + before + " 行，没有放进来" : "") + swapped8 + "。每段各做一份就写 each {名}，里面用 {标题}（第一行）、{正文}（不带标题行）、{全文}（带标题行）、{序号}（它是原文里的第几段）";
        }

        /// <summary>data replace (\d{4})-(\d{2}) => $2月 in {甲.名称} 为 {甲.月份}: a new column with what was found, not with the rest of the name around it. A new name for a file keeps the rest.</summary>
        string Matched6(string from, string to, string name)
        {
            string head = colOf.Head[colAt], target = name == null ? head : name.Substring(name.LastIndexOfAny(new[] { '.', '．' }) + 1).Trim(); if (target == head || Regex.IsMatch(target, "名|路径|name|标题|内容|正文|全文", RegexOptions.IgnoreCase) || !Regex.IsMatch(to, @"\$\{?\d|\\\d")) return null; Regex r; try { r = new Regex(Grammar.Bare(Regex.Replace(from, @"^/(.+)/[gimu]*$", "$1")), RegexOptions.None, TimeSpan.FromSeconds(2)); } catch (ArgumentException) { return null; }
            to = Regex.Replace(Grammar.Bare(to), @"\\(\d)", "$${$1}"); to = Regex.Replace(to, @"\$(\d)", "$${$1}"); bool plain = Regex.IsMatch(Goal, @"(?<!\d)[1-9](?=[月日号季周])") && !Regex.IsMatch(Goal, @"(?<![\d-])0[1-9](?=[月日号季周])"); int none = 0; var cells = colOf.Rows.Select(x => { var m = r.Match(x[colAt]); if (!m.Success) { none++; return ""; } string v = m.Result(to); return plain ? Regex.Replace(v, @"^0+(?=\d)", "") : v; }).ToArray(); if (none == cells.Length) throw new Miss("「" + head + "」里没有对得上「" + from + "」的");
            return Recolumn(cells, name, "从「" + head + "」里取出了「" + target + "」：" + string.Join("、", cells.Where(x => x.Length > 0).Distinct().Take(12)) + (none > 0 ? "，有 " + none + " 行没有，空着" : ""));
        }

        // ---- several changes at once

        static readonly Regex arrow6 = new Regex(@"\s*(?:=>|->|→|⇒)\s*");
        /// <summary>data replace " => “, " => ”, ０ => 0 in {甲} 为 {乙}: one after the other in one text. The same thing twice on the left means by turns. Null when there is only one change.</summary>
        string Replaced6(string q)
        {
            var m = Regex.Match(q, @"^\s*(?:replace(?:all)?|替换|全部替换)\s+(?<p>.+?)(?:\s*[，,]?\s*(?:在|对|从|\bin\b|\bof\b|\bfrom\b)\s*\{\s*(?<of>[^{}.．]{1,24}?)\s*\}\s*(?:里面?|中)?)?(?:\s*(?:记?为|存为|存成|\bas\b|->|→|=>)\s*\{\s*(?<to>[^{}]{1,24}?)\s*\})?\s*$", RegexOptions.IgnoreCase | RegexOptions.Singleline); if (!m.Success || arrow6.Matches(m.Groups["p"].Value).Count < 2) return null;
            string of = m.Groups["of"].Value, text = of.Length > 0 ? Held(of) : Exact.Length > 0 ? Exact : null; if (text == null) return null; var bits = Regex.Split(m.Groups["p"].Value.Trim(), @"\s*[,，、;；]\s*(?=[^,，、;；]*?(?:=>|->|→|⇒))"); var two = new List<string[]>(); foreach (var bit in bits) { var p = arrow6.Match(bit); if (!p.Success) return null; Func<string, string> bare = x => { x = x.Trim(); foreach (var k in new[] { "「」", "``" }) if (x.Length >= 2 && x[0] == k[0] && x[x.Length - 1] == k[1]) return x.Substring(1, x.Length - 2); if (x.Length > 2 && (x[0] == '"' && x[x.Length - 1] == '"' || x[0] == '\'' && x[x.Length - 1] == '\'' || x[0] == '“' && x[x.Length - 1] == '”')) return x.Substring(1, x.Length - 2); return x == "空" ? "" : x; }; string from = bare(bit.Substring(0, p.Index)), to = bare(bit.Substring(p.Index + p.Length)); if (from.Length == 0) return null; string text6 = text; if (Regex.Matches(to, @"\{[^{}]{1,40}\}").Cast<Match>().Any(x => text6.IndexOf(x.Value, StringComparison.Ordinal) < 0)) to = Fill(to); two.Add(new[] { from, to }); }
            var done = new List<string>(); var none = new List<string>(); int n = 0; for (int i = 0; i < two.Count; i++)
            {
                string from = two[i][0]; if (two.Take(i).Any(p => p[0] == from)) continue; var turns6 = two.Where(p => p[0] == from).Select(p => p[1]).ToList(); int at = 0, hits = 0; if (turns6.Count > 1) { text = Regex.Replace(text, Regex.Escape(from), x => { hits++; return turns6[at++ % turns6.Count]; }); if (hits % turns6.Count != 0) none.Add("「" + from + "」一共 " + hits + " 个，配不成对"); }
                else if (from.Length < 3 || turns6[0].IndexOf('⏎') >= 0) { hits = Regex.Matches(text, Regex.Escape(from)).Count; text = text.Replace(from, turns6[0].Replace("⏎", "\n")); } else { List<string> l; string left; try { text = Recast.All(text, from, turns6[0], false, out l, out left); hits = l.Count; } catch (Miss) { hits = 0; } }
                n += hits; if (hits > 0) done.Add("「" + from + "」" + hits + " 处"); else none.Add("没有「" + from + "」");
            }
            if (n == 0) throw new Miss("一处也没有换：" + string.Join("，", none)); Exact = text; string whole = text.Replace("\n", "⏎"), name = m.Groups["to"].Success ? m.Groups["to"].Value : null; Keep(whole); if (name != null) { Name(name, whole); foreach (var s in all) if (s.Called == name) s.Called = null; } return "换了 " + n + " 处：" + string.Join("，", done) + (none.Count > 0 ? "。注意：" + string.Join("，", none) : "") + "，其余和原文一字不差，空行也照原样。整篇新内容就是 {" + (name ?? "结果") + "}";
        }

        /// <summary>A letter to fill in says {姓名} itself. On the left side these signs stand for themselves.</summary>
        public bool Holes6(string of, string hole) { string t = Held(of); return t != null && t.IndexOf(hole, StringComparison.Ordinal) >= 0; }

        /// <summary>type {甲} 取 名次,姓名,总分 when 名次 is not in the table but follows from its order. Null when that does not work out.</summary>
        public string Pick6(string of, List<string> cols, bool heading)
        {
            string said; var kept = new Dictionary<string, string>(Got); string was = written; try { said = Query6("rows {" + of + "} 取 " + string.Join(",", cols)); } catch (Miss) { said = null; } if (said == null || written == null) { Got.Clear(); foreach (var k in kept) Got[k.Key] = k.Value; written = was; return null; } return heading ? written : written.Substring(written.IndexOf('⏎') + 1);
        }
    }

    sealed partial class Body
    {
        /// <summary>How many places the goal wants behind the point in this column, -1 when it does not say. sure: it speaks of this very column.</summary>
        int Digits6(string name, out bool sure)
        {
            sure = false; if (Goal.Length == 0 || name.Length < 2) return -1; var parts = Regex.Split(Goal, @"[。；;\n]");
            for (int i = 0; i < parts.Length; i++) { if (parts[i].IndexOf(name, StringComparison.Ordinal) < 0) continue; var p = places1.Match(parts[i]); if (!p.Success || !Meant2(parts[i], parts[i].IndexOf(p.Value, StringComparison.Ordinal), name)) continue; string front = parts[i].Substring(0, parts[i].IndexOf(p.Value, StringComparison.Ordinal)); var said = Regex.Split(front, "[，,（(]").Select(x => x.Trim()).Where(x => Regex.IsMatch(x, @"\p{L}")).ToList(); sure = said.Count > 0 && said[said.Count - 1].EndsWith(name, StringComparison.Ordinal); string n = p.Groups["n"].Value; int z; return n.Length > 1 || n.Length == 0 ? 0 : int.TryParse(n, out z) ? z : "零一二三四五六七八九".IndexOf(n == "两" ? "二" : n, StringComparison.Ordinal); } return -1;
        }

        /// <summary>大小（MB，保留一位小数）: the unit the goal wants for this column. Null when it names none.</summary>
        string Asked8(string name)
        {
            if (name.Length < 2) return null; var m = Regex.Match(Goal, Regex.Escape(name) + @"\s*(?:[（(]\s*(?:单位\s*[：:是为]?\s*)?(?<u>[KMGT]B|字节|bytes)(?=\s*[，,、；;）)])|(?:都|要|统一|一律)?(?:用|以|按|换算成|换成|写成|单位是|单位为|单位用)\s*(?<u>[KMGT]B|字节|bytes)(?:\s*(?:为单位|作单位|来写|表示))?)", RegexOptions.IgnoreCase); return m.Success ? m.Groups["u"].Value.ToUpperInvariant() : null;
        }
        /// <summary>123,392 KB under a heading that is to be in MB is 120.5. A bare number counts as bytes only when it stands in a list's column of bytes.</summary>
        void Scaled8(List<string> lines, int col, int wide, string unit, int places)
        {
            const string scale = "BKMGT"; int to = unit[0] == '字' || unit == "BYTES" ? 0 : scale.IndexOf(unit[0]); for (int k = 0; k < lines.Count; k++)
            {
                var r = Sheets.Split6(lines[k], wide); if (r == null) continue; var m = Regex.Match(r[col].Trim(), @"^(?<n>[\d,]+(?:\.\d+)?)\s*(?<u>[KMGT]B|B|字节|bytes?)?$", RegexOptions.IgnoreCase); decimal v; if (!m.Success || !decimal.TryParse(m.Groups["n"].Value.Replace(",", ""), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out v)) continue; string u = m.Groups["u"].Value.ToUpperInvariant(); int from = u.Length == 0 ? sheets.Bytes8(m.Groups["n"].Value) ? 0 : -1 : u[0] == '字' || u[0] == 'B' ? 0 : scale.IndexOf(u[0]); if (from < 0 || u.Length > 0 && from == to && places < 0) continue;
                for (int s = from; s < to; s++) v /= 1024; for (int s = to; s < from; s++) v *= 1024; r = r.ToArray(); r[col] = places >= 0 ? Math.Round(v, places, MidpointRounding.AwayFromZero).ToString("F" + places, CultureInfo.InvariantCulture) : Math.Round(v, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture); lines[k] = string.Join(",", r.Select(x => x.IndexOf(',') >= 0 || x.IndexOf('"') >= 0 ? "\"" + x.Replace("\"", "\"\"") + "\"" : x));
            }
        }

        /// <summary>Rows that are about to be typed below this heading: a sum gets as many places as the goal wants. What the source itself wrote stays as it is.</summary>
        string Places6(string text, string heading)
        {
            if (heading == null) return text; var want = heading.Split(',').Select(x => x.Trim()).ToArray(); if (want.Length < 2) return text; var lines = text.Split('⏎').ToList(); bool sure; decimal v; for (int i = 0; i < want.Length; i++) { string unit = Asked8(want[i]); if (unit != null) Scaled8(lines, i, want.Length, unit, Digits6(want[i], out sure)); }
            for (int i = 0; i < want.Length; i++)
            {
                int d = Digits6(want[i], out sure); if (d < 0) continue; int c = i; var rows = lines.Select(l => Sheets.Split6(l, want.Length)).ToList();
                var cells = rows.Select(r => r == null ? null : r[c].Trim()).ToList(); Func<string, bool> plain = x => x != null && Regex.IsMatch(x, @"^-?\d+(?:\.\d+)?$"); var some = cells.Where(plain).ToList(); if (some.Count == 0 || !sure && some.All(x => x.IndexOf('.') < 0) || some.All(x => { int p = x.IndexOf('.'); return (p < 0 ? 0 : x.Length - p - 1) == d; })) continue;
                for (int k = 0; k < lines.Count; k++) { if (!plain(cells[k])) continue; v = Math.Round(decimal.Parse(cells[k], CultureInfo.InvariantCulture), d, MidpointRounding.AwayFromZero); var r = rows[k].ToArray(); r[c] = v.ToString("F" + d, CultureInfo.InvariantCulture); lines[k] = string.Join(",", r.Select(x => x.IndexOf(',') >= 0 || x.IndexOf('"') >= 0 ? "\"" + x.Replace("\"", "\"\"") + "\"" : x)); }
            }
            return string.Join("⏎", lines);
        }
    }
}
