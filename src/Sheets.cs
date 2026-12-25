using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>Tables and lists that were read, kept whole. The model says what to work out; the sums, counts and comparisons are done here, exactly.</summary>
    sealed partial class Sheets
    {
        sealed class Sheet { public string From = ""; public string[] Head; public List<string[]> Rows = new List<string[]>(); public bool List; public int There; public char Cut; public int Odd; public string[] Top; public DataTable Made; public bool Joined, Grouped, Part, Unnamed; public List<KeyValuePair<string, string>> Papers; public string Called, Counted, Aim, Ranked; public bool Fell; public Sheet Of6; public List<int> Nth7; /* which piece of a text each row was, counted before anything was picked out */ public List<List<string[]>> Parts; public Dictionary<string, string> Also; }      // There: see Grid
        static string Strange(Sheet s) { return s.Odd == 0 ? "" : "，另有 " + s.Odd + " 行的格子比标题行多，没有算在内，要另外看"; }
        static string Size(Sheet s) { return s.There == 0 ? "表格共 " + s.Rows.Count + " 行" + Strange(s) : s.There > 0 ? "列表里一共有 " + s.There + " 行，只读到前 " + s.Rows.Count + " 行" : "只读到前 " + s.Rows.Count + " 行，后面还有没读到的"; }
        /// <summary>Says of the last table whether it was read to the end. A limit of this program must never look like the size of the table.</summary>
        public string Short(int there) { if (all.Count == 0) return ""; all.Last().There = there; return Size(all.Last()); }
        readonly List<Sheet> all = new List<Sheet>();
        /// <summary>The whole text that was read last, line breaks and all. Empty when it was a table on the screen.</summary>
        public string Text = "";
        /// <summary>Answers a model picked out of a long text. Unlike what this program reads, counts or adds up, they still have to be proven.</summary>
        public readonly HashSet<string> Said = new HashSet<string>();
        static readonly string[] line = { "内容" };
        /// <summary>The last answer, for {结果} and {结果.列名} in what is typed next.</summary>
        public readonly Dictionary<string, string> Got = new Dictionary<string, string>();
        public bool Wide { get { return all.Any(x => !x.List && x.Head.Length > 1); } }
        readonly List<string> found = new List<string>();       // everything the program has worked out or taken in this run: a later result does not make an earlier one a guess
        void Recall(string value) { if (string.IsNullOrEmpty(value) || value.Length > 4000 || found.Count > 0 && found[found.Count - 1] == value) return; found.Add(value); if (found.Count > 400) found.RemoveAt(0); }
        public void Keep(string value, string name = null) { Got.Clear(); Got[""] = value; if (!string.IsNullOrEmpty(name)) Got[name] = value; many = false; written = null; Recall(value); }
        bool many;       // the last answer is one row with several columns, or several lines: which part is wanted has to be said
        readonly HashSet<string> manifold = new HashSet<string>();

        public string Goal = "";

        /// <summary>Of several lines the one that is a single figure with the very unit that is asked for: 79 天, next to 2 月, 2 周, 4 天. null when that is not clear.</summary>
        string Lone(string name, Dictionary<string, string> of)
        {
            if (of.Keys.Any(x => x.Length > 0)) return null; var lines = of[""].Split(new[] { " / " }, StringSplitOptions.None).Select(x => Regex.Match(x.Trim(), @"^-?\d[\d.,]*\s*([^\d\s,，./:：()（）]{1,4})$")).Where(m => m.Success).ToList();
            foreach (var asked in new[] { name, Goal }) { var fit = lines.Where(m => asked.Contains(m.Groups[1].Value)).ToList(); if (fit.Count == 1) return fit[0].Value; if (fit.Count > 1) return null; } return null;
        }

        static string Which(string name, Dictionary<string, string> of)
        {
            var heads = of.Keys.Where(x => x.Length > 0).ToList(); if (heads.Count > 0) return "「" + name + "」是一整行，写明要哪一列：" + string.Join("、", heads.Take(24).Select(h => "{" + name + "." + h + "}"));
            var units = Regex.Matches(of[""], @"\d\s*([^\d\s,，./:：()（）]{1,4})").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().Take(4); return "「" + name + "」有几行：" + of[""] + "。写明要哪一个" + (units.Any() ? "，如 " + string.Join("、", units.Select(u => "{" + name + "." + u + "}")) : "") + "，或者直接写出要的字";
        }

        /// <summary>What was taken straight from the screen, by the name it was asked for: {处理器}, or a part of it: {大小.字节}.</summary>
        readonly Dictionary<string, Dictionary<string, string>> taken = new Dictionary<string, Dictionary<string, string>>();
        public void Take(string name, string value, string[] heads, string[] cells)
        {
            Keep(value); if (heads != null) for (int i = 0; i < Math.Min(heads.Length, cells.Length); i++) if (heads[i].Length > 0) Got[heads[i]] = cells[i]; taken[name] = new Dictionary<string, string>(Got);
            many = Got.Count > 2 && cells.Skip(1).Count(c => c.Trim().Length > 0) > 1 || heads == null && value.Contains(" / ") && Regex.IsMatch(value, @"\d"); if (many) manifold.Add(name); else manifold.Remove(name);
        }

        /// <summary>Several things taken at once: each has its name, and {结果} alone would be anyone's guess.</summary>
        public void Several(string said, IEnumerable<KeyValuePair<string, string>> each = null) { Keep(said); if (each != null) foreach (var e in each) if (e.Key.Length > 0) Got[e.Key] = e.Value; many = true; }

        /// <summary>The last answer gets a name of the model's own: get 设备名称 为 {名字}.</summary>
        public void Alias(string name) { taken[name] = new Dictionary<string, string>(Got); if (many) manifold.Add(name); else manifold.Remove(name); }

        /// <summary>One cell of the last table, by what its row and its column are called. null when there is no such row or column.</summary>
        public string Cell(string row, string col)
        {
            var s = all.Last(); string head = Nearest(s.Head, col), want = Clean(row); if (head == null) return null; int c = Array.IndexOf(s.Head, head); const StringComparison any = StringComparison.OrdinalIgnoreCase;
            var fit = s.Rows.Where(r => r.Any(x => string.Equals(x, want, any))).ToList(); if (fit.Count == 0) fit = s.Rows.Where(r => r.Any(x => x.IndexOf(want, any) >= 0)).ToList(); if (fit.Count == 0) return null;
            if (fit.Select(r => r[c]).Distinct().Count() > 1) throw new Miss("表格里有 " + fit.Count + " 行都有「" + want + "」，不知道要哪一行。先 read，再用 data rows where 挑出来"); return fit[0][c];
        }

        /// <summary>Every table that has a name, as it would be written into a file.</summary>
        public Dictionary<string, string> Tables8()
        {
            Func<string, string> cell = x => { x = (x ?? "").Replace('⏎', ' '); return x.IndexOf(',') >= 0 || x.IndexOf('"') >= 0 || x.IndexOf('\n') >= 0 ? "\"" + x.Replace("\"", "\"\"") + "\"" : x; }; var o = new Dictionary<string, string>();
            foreach (var t in all.ToList()) if (t.Called != null && !t.List && t.Head != null && t.Head.Length > 0 && t.Rows.Count > 0) o[t.Called] = string.Join("\n", new[] { t.Head }.Concat(t.Rows).Select(r => string.Join(",", r.Select(cell)))); return o;
        }

        /// <summary>A name the model gave something itself: note 版本=23H2, and {版本} from then on.</summary>
        /// <summary>What was kept under a name, as a text with its lines. Null when there is nothing of that name.</summary>
        /// <summary>All that was looked up and has a name, for the question where a value comes from.</summary>
        public IEnumerable<string> Holds() { return found.Concat(taken.Values.SelectMany(d => d.Values)).Concat(Got.Values).Where(v => v != null && v.Length > 0).Select(v => v.Length > 20000 ? v.Substring(0, 20000) : v).ToList(); }
        public string Held(string name) { Dictionary<string, string> held; return taken.TryGetValue(name, out held) ? held[""].Replace('⏎', '\n') : null; }
        public void Name(string name, string value) { taken[name] = new Dictionary<string, string> { { "", value } }; manifold.Remove(name); }

        /// <summary>A row with the names of its columns, so that the right one can be asked for.</summary>
        public static string Told(string value, string[] heads, string[] cells) { return heads == null || heads.Length < 2 ? value : string.Join(" | ", Enumerable.Range(0, Math.Min(heads.Length, cells.Length)).Where(i => heads[i].Length > 0 && cells[i].Trim().Length > 0).Select(i => heads[i] + "：" + (cells[i].Length > 40 ? cells[i].Substring(0, 40) + "…" : cells[i]))); }

        string Part(Dictionary<string, string> from, string name, string k)
        {
            string hit = Nearest(from.Keys, k); if (hit != null) { string word9 = from[hit].Trim().Length == 0 ? Body.Empty9(Goal, hit) : null; if (word9 != null) return word9; if (from[hit].Trim().Length == 0) throw new Miss("「" + name + "」的「" + hit + "」没有内容：那一格是空的，或者没有显示出来"); return from[hit]; }
            var pair = from[""].Split(new[] { " / " }, StringSplitOptions.None).Select(x => Regex.Match(x.Trim(), "^" + Regex.Escape(k) + @"\s*[：:]\s*(.+)$", RegexOptions.IgnoreCase)).FirstOrDefault(x => x.Success); if (pair != null) return pair.Groups[1].Value.Trim();
            if (Regex.IsMatch(k, "^(版本号?|version)$", RegexOptions.IgnoreCase)) { var ver = Regex.Matches(from[""], @"(?<![\w.])[vV]?\d+(?:\.\d+)+(?![\w.])").Cast<Match>().Select(x => x.Value).Distinct().ToList(); if (ver.Count == 1) return ver[0]; }
            const string figure = @"(-?\d{1,3}(?:[,，]\d{3})+(?:\.\d+)?|-?\d+(?:\.\d+)?)"; var found = Regex.Matches(from[""], figure + (Regex.IsMatch(k, "^(数字|数值?|number|num)$", RegexOptions.IgnoreCase) ? "" : @"\s*" + Regex.Escape(k)), RegexOptions.IgnoreCase).Cast<Match>().Select(x => Regex.Replace(x.Groups[1].Value, "[,，]", "")).Distinct().ToList(); if (found.Count == 1) return found[0];
            var own = from[""].Split(new[] { " / " }, StringSplitOptions.None).Select(x => Regex.Match(x.Trim(), "^" + figure + @"\s*\w{0,4}$")).Where(x => x.Success && (x.Value.EndsWith(k, StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(k, "^数"))).Select(x => Regex.Replace(x.Groups[1].Value, "[,，]", "")).Distinct().ToList(); if (own.Count == 1) return own[0];
            var said = Regex.IsMatch(k, @"^[\u4e00-\u9fff]{2}") ? Regex.Matches(from[""], @"(-?\d[\d.,]*\s*[A-Za-z%]{0,3})\s*" + k.Substring(0, 2)).Cast<Match>().Select(x => x.Groups[1].Value.Trim()).Distinct().ToList() : new List<string>(); if (said.Count == 1) return said[0];       // 可用空间, of "247 GB 可用，共 399 GB"
            if (found.Count == 0 && k.Length > 1 && name.Contains(k) && Regex.IsMatch(from[""], "^" + figure + @"\s*\S{0,4}$")) return from[""];       // {C 盘可用空间.可用空间}
            if (found.Count > 1) throw new Miss("「" + name + "」是「" + from[""] + "」，里面的「" + k + "」有好几个：" + string.Join("、", found) + "。看清楚要哪一个，用 get 直接取那一处");
            throw new Miss("「" + name + "」里没有「" + k + "」，它是「" + from[""] + "」" + (from.Count > 1 ? "，有这些列：" + string.Join("、", from.Keys.Where(x => x.Length > 0)) : ""));
        }

        /// <summary>The rows of a table that are called this, in whatever column it stands. Null when there is none, or no such table.</summary>
        public string Row9(string of, string what)
        {
            var s = Named6(of); if (s == null || s.List || s.Rows.Count == 0) return null; what = what.Trim(' ', '「', '」', '"', '“', '”', '\''); if (what.Length < 2) return null;
            foreach (var fits in new Func<string, bool>[] { c => string.Equals(c.Trim(), what, StringComparison.OrdinalIgnoreCase), c => Tongue.Twin(c, what), c => c.IndexOf(what, StringComparison.OrdinalIgnoreCase) >= 0 }) for (int k = 0; k < s.Head.Length; k++) { var hit = s.Rows.Where(r => k < r.Length && fits(r[k])).Select(r => r[k]).Distinct().ToList(); if (hit.Count == 1 && hit[0].IndexOf('\'') < 0) return Ask6("rows {" + of + "} where [" + s.Head[k] + "] = '" + hit[0] + "'"); } return null;
        }

        /// <summary>The last answer written out by hand, letter for letter, but with a line break lost or added: then the answer itself is meant.</summary>
        public string Whole(string text)
        {
            if (text == null || !text.Contains("⏎")) return text; string last; Got.TryGetValue("", out last); string bare = Regex.Replace(text, @"[\s⏎]", ""); foreach (var x in new[] { last, written }) if (x != null && x.Contains("⏎") && Regex.Replace(x, @"[\s⏎]", "") == bare) return x; return text;
        }

        /// <summary>Puts the last answer into a text. The model may write on before it has seen it.</summary>
        /// <summary>PostgreSQL 16 的 Final Release 日期, asked of a table: the one column whose name stands in these words, and the one row with a cell that stands in the rest of them. Null when that is not plain.</summary>
        public static string Cross(IList<string[]> table, string want)
        {
            var head = table[0]; var cols = Enumerable.Range(0, head.Length).Where(i => head[i].Trim().Length > 1 && want.IndexOf(head[i].Trim(), StringComparison.OrdinalIgnoreCase) >= 0).OrderByDescending(i => head[i].Trim().Length).ToList(); if (cols.Count == 0) return null; string of = head[cols[0]].Trim();
            if (cols.Skip(1).Any(i => of.IndexOf(head[i].Trim(), StringComparison.OrdinalIgnoreCase) < 0) || head.Count(h => string.Equals(h.Trim(), of, StringComparison.OrdinalIgnoreCase)) > 1) return null; string rest = want.Remove(want.IndexOf(of, StringComparison.OrdinalIgnoreCase), of.Length);
            var words = Regex.Matches(rest, @"[A-Za-z0-9][\w.+-]*|[\u4e00-\u9fff]{2,}").Cast<Match>().Select(m => m.Value).ToList(); if (words.Count == 0) return null;
            var rows = table.Skip(1).Where(r => r.Length == head.Length && Enumerable.Range(0, r.Length).Any(i => i != cols[0] && r[i].Trim().Length > 0 && (words.Any(w => string.Equals(w, r[i].Trim(), StringComparison.OrdinalIgnoreCase)) || r[i].Trim().Length > 2 && rest.IndexOf(r[i].Trim(), StringComparison.OrdinalIgnoreCase) >= 0))).ToList();
            return rows.Count == 1 && rows[0][cols[0]].Trim().Length > 0 ? rows[0][cols[0]].Trim() : null;
        }

        /// <summary>move {大文件} -> 文件夹, when {大文件} are rows of a folder window: their names are meant, not size and date.</summary>
        public string Files(string text)
        {
            return Regex.Replace(text ?? "", @"\{\s*([^{}.．:：]{1,24}?)\s*\}", m =>
            {
                string of = m.Groups[1].Value; Dictionary<string, string> held; if (!taken.TryGetValue(of, out held)) held = Regex.IsMatch(of, "^(结果|result)$", RegexOptions.IgnoreCase) ? Got : null;
                string h = held == null || held.Count < 3 || held[""].Split('⏎', '\n').Where(x => x.Trim().Length > 0).All(x => Regex.IsMatch(x.Trim(), @"^[A-Za-z]:\\")) /* find gives whole paths */ ? null : held.Keys.FirstOrDefault(k => Regex.IsMatch(k, "^(名称|文件名|Name|File name)$", RegexOptions.IgnoreCase)); return h == null ? m.Value : "{" + of + "." + h + "}";
            });
        }

        static readonly Regex same4 = new Regex(@"^(?:的|值|内容|全文|文字|文本|结果|数字|数值|名字|名称|数据|表格?|列|\d|[()（）「」\s._\-])*$");
        /// <summary>The name that was meant when it was not written quite as it was given: {价格的值} for 价格, {语文} for 平均语文 when nothing else has 语文 in it. {一班语文} is not {一班}.</summary>
        string Akin4(string of)
        {
            var longer = taken.Keys.Where(x => x.Contains(of)).ToList(); if (longer.Count == 1) return longer[0]; if (longer.Count > 1) return longer.FirstOrDefault(x => same4.IsMatch(x.Replace(of, ""))); return taken.Keys.Where(x => x.Length > 0 && of.Contains(x) && same4.IsMatch(of.Replace(x, ""))).OrderByDescending(x => x.Length).FirstOrDefault();
        }

        static readonly Regex nth4 = new Regex(@"\{\s*「?([^{}\[\]]{1,60}?)」?\s*\[\s*(\d{1,4})\s*\]\s*(?:[.．]\s*([^{}\[\]]{1,30}?))?\s*\}|\{\s*「?([^{}\[\].．]{1,60}?)」?\s*[.．]\s*([^{}\[\]]{1,30}?)\s*\[\s*(\d{1,4})\s*\]\s*\}");
        /// <summary>{平均分[0]} and {排名[1].姓名}: one item of a list or of a column, counted from nought as in a program. Where no nought is written, nobody can tell which one is meant.</summary>
        public string Nth4(string text)
        {
            var found = nth4.Matches(text).Cast<Match>().Where(m => !taken.ContainsKey(m.Value.Trim('{', '}', ' '))).ToList(); if (found.Count == 0) return text; bool nought = found.Any(m => int.Parse(m.Groups[1].Success ? m.Groups[2].Value : m.Groups[6].Value) == 0);
            return nth4.Replace(text, m =>
            {
                if (taken.ContainsKey(m.Value.Trim('{', '}', ' '))) return m.Value; bool first = m.Groups[1].Success; string of = (first ? m.Groups[1] : m.Groups[4]).Value.Trim(), col = (first ? m.Groups[3] : m.Groups[5]).Value.Trim(), n = (first ? m.Groups[2] : m.Groups[6]).Value; int at = int.Parse(n);
                if (col.Length == 0 && Held(of) == null) { int dot = of.LastIndexOfAny(new[] { '.', '．' }); if (dot > 0) { col = of.Substring(dot + 1).Trim(); of = of.Substring(0, dot).Trim(); } }
                if (!nought) throw new Miss("「" + m.Value + "」的方括号里从几数起说不清。第一个写 [0]，第二个写 [1]，或者先 data rows where 条件 挑出那一行"); var l = col.Length > 0 ? Column9(of, col) : null; if (l == null) { string held = Held(col.Length > 0 ? of + "." + col : of); if (held == null) throw new Miss("还没有取过「" + of + (col.Length > 0 ? "." + col : "") + "」，取过的有：" + string.Join("、", taken.Keys)); l = held.Split('\n').ToList(); }
                if (at >= l.Count) throw new Miss("「" + of + "」只有 " + l.Count + " 个，没有第 " + (at + 1) + " 个"); return l[at];
            });
        }

        static readonly Regex amount8 = new Regex(@"^(?<n>-?\d[\d.,]*)\s*(?<u>\p{L}{1,8})$");
        /// <summary>{天数}天 with 299 天 in it: the unit stands there once, not twice.</summary>
        internal static string Once8(string value, string after) { var m = amount8.Match(value.Trim()); return m.Success && after.StartsWith(m.Groups["u"].Value, StringComparison.OrdinalIgnoreCase) ? m.Groups["n"].Value : value; }

        public string Fill(string text)
        {
            text = Nth4(text); string whole8 = text; text = Regex.Replace(text, @"\{\s*「?([^{}「」\n]{1,30}?)」?\s*\}(?=\p{L})", m => { string n8 = m.Groups[1].Value; if (!taken.ContainsKey(n8) || manifold.Contains(n8) || !taken[n8].ContainsKey("")) return m.Value; string v8 = taken[n8][""] ?? "", o8 = Once8(v8, whole8.Substring(m.Index + m.Length)); return o8 == v8 ? m.Value : o8; });
            text = Regex.Replace(text, @"\{\s*(?:回车|换行|另起一行|enter|newline|br|\\n)\s*\}", m => taken.ContainsKey(m.Value.Trim('{', '}', ' ')) ? m.Value : "⏎", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"\{\s*(?:(?:结果|result)\s*[.．]\s*)?(?:表格|整张表|table|csv)\s*\}", m => { if (taken.ContainsKey("表格") || Got.ContainsKey("表格")) return m.Value; var s = all.LastOrDefault(x => !x.List) ?? all.LastOrDefault(); if (s == null) throw new Miss("还没有读过表格，先 read"); if (written == null && s.There != 0) throw new Miss(Size(s) + "，没读完，不能整张写出来"); return written ?? Write(s, Table(s).Select("", "[" + Nr + "]")); }, RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"\{\s*(?:结果|result)\s*(?:[.．:：的]\s*([^{}]*?))?\s*\}", m =>
            {
                if (Got.Count == 0) throw new Miss("还没有结果可以填，先用 get、data 或 calc"); string k = m.Groups[1].Value; string one = k.Length == 0 && many ? Lone("", Got) : null; if (k.Length == 0 && many && one == null) throw new Miss(Which("结果", Got)); return one ?? (k.Length == 0 ? Got[""] : Part(Got, "结果", k));
            }, RegexOptions.IgnoreCase);
            foreach (var name in taken.Keys.OrderByDescending(x => x.Length).ToList()) text = Regex.Replace(text, @"\{\s*「?" + Regex.Escape(name) + @"」?\s*(?:[.．]\s*「?([^{}「」]{1,20}?)」?)?\s*\}", m => { if (m.Groups[1].Success) return Piece(name, m.Groups[1].Value); string one = manifold.Contains(name) ? Lone(name, taken[name]) : null; if (one != null) return one; if (manifold.Contains(name)) throw new Miss(Which(name, taken[name])); return taken[name][""]; });       // word for word, whatever signs the name has in it
            var hole = Regex.Match(text, @"\{\s*([\u4e00-\u9fff][^{}"":;,，；]{0,30})\}"); if (taken.Count == 0) { if (hole.Success) throw new Miss("还没有取过「" + hole.Groups[1].Value + "」，先用 get 取到，再写 {" + hole.Groups[1].Value + "}"); return text; }
            return Regex.Replace(text, @"\{\s*[「""]?([^{}「」"":：,，]{1,60}?)[」""]?\s*(?:[.．]\s*([^{}"".．]{1,20}?))?\s*\}", m =>
            {
                string of = m.Groups[1].Value, k = m.Groups[2].Value; if (!taken.ContainsKey(of) && k.Length > 0 && taken.ContainsKey(of + "." + k)) { of += "." + k; k = ""; }
                string hit = taken.Keys.FirstOrDefault(x => x == of) ?? (Regex.IsMatch(of, @"[\[\]()+*/<>=]") ? null : Akin4(of)); if (hit == null) throw new Miss("还没有取过「" + of + "」，取过的有：" + string.Join("、", taken.Keys)); string one = k.Length == 0 && manifold.Contains(hit) ? Lone(of, taken[hit]) : null; if (one != null) return one; if (k.Length == 0 && manifold.Contains(hit)) throw new Miss(Which(hit, taken[hit])); return k.Length == 0 ? taken[hit][""] : Piece(hit, k);
            });
        }

        void Keep(Sheet s, DataTable t, IEnumerable<DataRow> rows, string main)
        {
            Got.Clear(); many = false; var list = rows.ToList(); written = Write(s, list); decimal v; for (int i = 0; i < s.Head.Length; i++) { int c = i; Got[s.Head[i]] = string.Join("、", list.Select(r => { string x = s.Rows[(int)r[Nr]][c]; return t.Columns[c].DataType == typeof(decimal) && Number(x, out v) && !x.Contains("%") ? Show(v) : x; })); } Got[""] = main;
        }

        string written;        // what {表格} stands for

        /// <summary>Rows the way their file writes them: the same heading, the same separator. This is what goes back into a file.</summary>
        static string Write(Sheet s, IEnumerable<DataRow> rows)
        {
            char cut = s.Cut == '\0' ? ',' : s.Cut; Func<string, string> cell = x => x.IndexOf(cut) >= 0 || x.IndexOf('"') >= 0 ? "\"" + x.Replace("\"", "\"\"") + "\"" : x; var lines = rows.Select(r => s.Rows[(int)r[Nr]]); if (s.List) return string.Join("⏎", lines.Select(r => r[0])); lines = new[] { s.Top ?? s.Head }.Concat(lines);
            return string.Join("⏎", lines.Select(r => string.Join(cut.ToString(), r.Select(cell))));
        }

        static string Clean(string s) { return Regex.Replace(s ?? "", @"\s+", " ").Trim(); }
        static bool Number(string s, out decimal v) { s = Regex.Replace(s, @"[¥￥$€,，\s元]", ""); v = 0; bool share = s.EndsWith("%", StringComparison.Ordinal); if (share) s = s.TrimEnd('%'); if (s.Length == 0 || s.Length > 1 && s[0] == '0' && s[1] != '.' || !decimal.TryParse(s, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v)) return false; if (share) v /= 100; return s.Length < 16; }

        static char Cutter; static int Oddities;       // of the text that was split last: what it has between its cells, and how many of its lines have more cells than the heading

        /// <summary>Splits a text into a table when its lines are one, or into a list when they are short. null for ordinary prose.</summary>
        public static List<string[]> Parse(string text, out bool list)
        {
            list = false; Cutter = '\0'; Oddities = 0; var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Where(l => l.Trim().Length > 0).ToList(); if (lines.Count < 2) return null;
            foreach (char cut in new[] { '\t', ',', '，', ';', '|' })
            {
                var rows = lines.Select(l => Cells(l, cut)).ToList(); int n = rows[0].Length; decimal d; if (n < 2 || rows.Count(r => r.Length == n) < rows.Count * (cut == '\t' ? 0.6 : 0.9) || rows[0].Any(c => c.Length == 0 || c.Length > 24) || Enumerable.Range(0, n).Any(i => Number(rows[0][i], out d) && !(year.IsMatch(rows[0][i]) && rows.Skip(1).Any(r => i < r.Length && r[i].Length > 0 && !year.IsMatch(r[i])))) || Enumerable.Range(0, n).Any(i => Alike(rows, i))) continue;
                Cutter = cut; Oddities = rows.Count(r => r.Length > n); return rows.Where(r => r.Length <= n).Select(r => r.Length == n ? r : r.Concat(Enumerable.Repeat("", n - r.Length)).ToArray()).ToList();       // a line may end early, its last cells are empty then
            }
            if (lines.Count >= 3 && lines.All(l => l.Trim().Length <= 60)) { list = true; return lines.Select(l => new[] { l.TrimEnd() }).ToList(); } return null;
        }

        static readonly Regex year = new Regex(@"^(?:19|20)\d\d$");

        static readonly Regex crowns9 = new Regex(@"^(?:姓名|名字|人员|员工|成员|参会人员?|编号|序号|工号|学号|卡号|证件号码?|身份证号码?|日期|时间|电话|手机|(?:手机|电话)号码?|联系(?:电话|方式|人)|邮箱(?:地址)?|电子邮[件箱]|地址|网址|链接|商品(?:名称?|编号|编码)?|产品(?:名称?|编号|型号)?|名称|品名|型号|条码|部门|班级|城市|省份|地区|国家|门店|店名|公司(?:名称?)?|单位(?:名称)?|客户(?:名称?|编号)?|供应商|订单(?:号|编号)|(?:快递|运|物流)?单号|车牌号?|金额|数量|价格|单价|类别|分类|类型|标题|书名|片名|文件名|关键词|备注|name|full name|e-?mail|phone|id|date|url|link|title|city|country|product|sku|amount|price|quantity)$", RegexOptions.IgnoreCase), files9 = new Regex(@"\.(?:csv|tsv|xls[xmb]?|et|ods)\b", RegexOptions.IgnoreCase);
        /// <summary>A single column out of a table file, 姓名 above the names or a word above nothing but numbers. Its first line names it: counted among the others, every count would be one too many.</summary>
        static bool Crown9(Sheet s)
        {
            if (!s.List || s.Grouped || s.Part || s.Joined || s.There != 0 || s.Rows.Count < 3 || !files9.IsMatch(s.From)) return false; string f = s.Rows[0][0].Trim(); if (f.Length == 0 || f.Length > 16 || f.Any(char.IsDigit) || !f.Any(char.IsLetter) || s.Rows.Skip(1).Any(r => string.Equals(r[0].Trim(), f, StringComparison.OrdinalIgnoreCase))) return false;
            return crowns9.IsMatch(f) || s.Rows.Skip(1).All(r => r[0].Any(char.IsDigit) && !r[0].Any(char.IsLetter));
        }
        static int Count9(Sheet s) { return s.Rows.Count - (Crown9(s) ? 1 : 0); }

        /// <summary>Whether the first line is one like all the others: "数量 3" above "数量 5" names no column. Taking it for a heading would lose a line without a word.</summary>
        static bool Alike(List<string[]> rows, int i)
        {
            Func<string, string> mold = c => Regex.Replace(c, @"\d[\d,.]*", "#"); string first = mold(rows[0][i]); return first.Contains("#") && first != "#" && !Regex.IsMatch(first, @"^#\s*[年月日季]") && rows.Count > 1 && rows.Skip(1).Count(r => i < r.Length && mold(r[i]) == first) * 2 > rows.Count - 1;
        }

        internal static readonly Regex titled = new Regex(@"^(\p{L}[^:：]{0,39}?)\s*[:：]\s*(?!//)(\S.*)$"), headed = new Regex(@"^(\p{L}[^:：]{0,39}?)\s*[:：]$");

        /// <summary>A page or a text that says the same about one thing after another: Iceland, below it Capital: Reykjavik and Population: 308910, then the next country. Made into a table, so that `data` can find, count and compare. Null when there are fewer than three of a kind.</summary>
        static readonly Regex signed = new Regex(@"^(?:by|文\s*/|作者)\s+(\p{L}[^:：，,]{1,60}?)\s*(?:\([a-z ]{2,12}\))?$");       // by Albert Einstein (about)
        public static List<string[]> Blocks(string text)
        {
            var lines = text.Split('\n').Select(Clean).Where(l => l.Length > 0).ToList(); var found = new List<KeyValuePair<string, List<string[]>>>(); List<string[]> now = null; string before = "";
            for (int i = 0; i < lines.Count; i++)
            {
                string k = null, v = null; var m = titled.Match(lines[i]); var by1 = m.Success || before.Length < 12 && now == null ? Match.Empty : signed.Match(lines[i]); if (by1.Success) { k = "作者"; v = by1.Groups[1].Value.Trim(); } else if (m.Success) { k = m.Groups[1].Value.Trim(); v = m.Groups[2].Value.Trim(); } else if ((m = headed.Match(lines[i])).Success && i + 1 < lines.Count && !headed.IsMatch(lines[i + 1]) && !titled.IsMatch(lines[i + 1])) { k = m.Groups[1].Value.Trim(); v = now != null && i + 2 < lines.Count && signed.IsMatch(lines[i + 2]) ? "" : lines[++i]; /* no tags at all: what follows is the next one */ }
                if (k == null) { before = lines[i]; now = null; continue; } if (now == null || now.Any(x => x[0] == k)) { now = new List<string[]>(); found.Add(new KeyValuePair<string, List<string[]>>(before, now)); before = ""; } now.Add(new[] { k, v });
            }
            var loose = found.ToList(); found = found.Where(x => x.Value.Count > 1).ToList(); if (found.Count < 3) return null; var most = found.GroupBy(x => string.Join("\n", x.Value.Select(y => y[0]))).OrderByDescending(g => g.Count()).First(); if (most.Count() < 3) return null;
            var heads = most.Key.Split('\n').ToList(); var some = loose.Where(x => x.Value.Count(y => heads.Contains(y[0])) * 2 >= heads.Count && (x.Value.Count > 1 || x.Value[0][0] == "作者")).ToList();       /* one that has an author and no tags is one all the same */ foreach (var g in some.SelectMany(x => x.Value).GroupBy(y => y[0]).Where(g => !heads.Contains(g.Key) && g.Count() * 10 >= some.Count).Take(6).ToList()) heads.Add(g.Key);
            bool called = some.Count(x => x.Key.Length > 0) * 2 > some.Count; Func<string, IEnumerable<string>> lead = x => called ? new[] { x } : new string[0]; string title = heads.Contains("名称") ? "名字" : "名称";
            return new[] { lead(title).Concat(heads).ToArray() }.Concat(some.Select(x => lead(x.Key).Concat(heads.Select(h => { var y = x.Value.FirstOrDefault(z => z[0] == h); return y == null ? "" : y[1]; })).ToArray())).ToList();
        }

        static readonly Regex money = new Regex(@"^(?:[¥￥$£€]|RMB|CN¥|HK\$|US\$)\s*\d[\d,]*(?:\.\d+)?(?:\s*起)?$|^\d[\d,]*(?:\.\d+)?\s*(?:元|円|USD|EUR|GBP)(?:\s*起)?$", RegexOptions.IgnoreCase);

        /// <summary>A page of goods: a name, a price, "in stock", a button, and the same again for the next one. When the prices stand equally far apart, the lines around each of them are one row. Null when it is no such page.</summary>
        public static List<string[]> Shelf(string text)
        {
            var lines = text.Split('\n').Select(Clean).Where(l => l.Length > 0).ToList(); var at = Enumerable.Range(0, lines.Count).Where(i => money.IsMatch(lines[i])).ToList(); if (at.Count < 3) return null;
            var apart = at.Zip(at.Skip(1), (a, b) => b - a).GroupBy(g => g).OrderByDescending(g => g.Count()).First(); int k = apart.Key; if (k < 2 || k > 12) return null; at = at.Where(i => at.Contains(i - k) || at.Contains(i + k)).ToList(); if (at.Count < 3 || at.Zip(at.Skip(1), (a, b) => b - a).Any(g => g != k)) return null;
            int lead = Enumerable.Range(1, k - 1).FirstOrDefault(d => at[0] - d >= 0 && at.Select(i => lines[i - d]).Distinct().Count() * 10 >= at.Count * 7 && at.Count(i => Regex.IsMatch(lines[i - d], @"\p{L}{2}")) * 10 >= at.Count * 9); if (lead == 0) return null;
            var head = new List<string> { "名称" }; var from = new List<int> { -lead }; for (int d = 1 - lead; d < k - lead; d++) { int e = d; if (d != 0 && at.Select(i => i + e < lines.Count ? lines[i + e] : "").Distinct().Count() < 2) continue; head.Add(d == 0 ? "价格" : "说明" + (head.Count(h => h.StartsWith("说明", StringComparison.Ordinal)) + 1)); from.Add(d); }
            return new[] { head.ToArray() }.Concat(at.Select(i => from.Select(d => i + d < lines.Count ? lines[i + d] : "").ToArray())).ToList();
        }

        static readonly Regex liked = new Regex(@"^(?:\d[\d,]*(?:\.\d+)?\s*(?:万|亿|[kKwWmM])?\+?|赞)$"), firstly = new Regex(@"(?:前|头)\s*(\d{1,3}|[一两二三四五六七八九十]{1,3})\s*(?:条|个|篇|则|张|行)"), picky = new Regex(@"排序|从[高多大新]到|从[低少小旧]到|最[高多大低少小新]|超过|大于|小于|不到|以上|以下|至少|包含|含有|关于|带有");

        /// <summary>A page of posts: a title, who wrote it, how many liked it, and the same again. The number ends each of them; a post without a title has only a name before it. Null when it is no such page.</summary>
        public static List<string[]> Feed(string text)
        {
            var lines = text.Replace('\uFFFC', ' ').Split('\n').Select(Clean).Where(l => l.Length > 0 && l != "直播" && l != "直播中").ToList(); var rows = new List<string[]>(); int from = 0, whole = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                if (!liked.IsMatch(lines[i]) || i + 1 < lines.Count && liked.IsMatch(lines[i + 1])) continue;       // 451 and then 1.1万: somebody is called 451
                int n = i - from; from = i + 1; if (n == 0) continue; if (n == 2) whole++; bool bare = n == 1 || n > 4 && lines[i - 2].Length <= 2; rows.Add(new[] { bare ? "（无标题）" : lines[i - 2], lines[i - 1], lines[i] == "赞" ? "0" : lines[i] });
            }
            return rows.Count < 6 || whole * 10 < (rows.Count - 1) * 7 || rows.Select(r => r[0] + r[1]).Distinct().Count() * 10 < rows.Count * 8 ? null : new[] { new[] { "标题", "作者", "点赞" } }.Concat(rows).ToList();
        }

        /// <summary>The first so many posts, one on each line, with what was asked for of each. Null when the question picks or sorts them: then it is one for data.</summary>
        public string Posts(List<string[]> posts, string asked, string name)
        {
            var m = firstly.Match(asked); if (!m.Success) m = firstly.Match(Goal); if (!m.Success || picky.IsMatch(Goal)) return null; string d = m.Groups[1].Value; int n = Regex.IsMatch(d, @"^\d+$") ? int.Parse(d) : d == "十" ? 10 : d.Length == 1 ? "一二三四五六七八九".IndexOf(d == "两" ? "二" : d, StringComparison.Ordinal) + 1 : d.StartsWith("十", StringComparison.Ordinal) ? 10 + "一二三四五六七八九".IndexOf(d[1]) + 1 : ("一二三四五六七八九".IndexOf(d[0]) + 1) * 10 + (d.Length > 2 ? "一二三四五六七八九".IndexOf(d[2]) + 1 : 0);
            string of = Regex.IsMatch(asked, "标题|题目|作者|博主|昵称|点赞|赞数") ? asked : Goal; bool t = Regex.IsMatch(of, "标题|题目|名称"), w = Regex.IsMatch(of, "作者|博主|昵称|谁发"), l = Regex.IsMatch(of, "赞|喜欢数|热度"); if (!t && !w && !l) t = w = l = true;
            var lines = posts.Skip(1).Take(n).Select((r, i) => (i + 1) + ". " + string.Join(" ｜ ", new[] { t ? r[0] : null, w ? r[1] : null, l ? r[2] + " 赞" : null }.Where(x => x != null))).ToList(); string all1 = string.Join("⏎", lines); Keep(all1); if (name != null) Name(name, all1);
            return (lines.Count < n ? "页面上现在只有 " + lines.Count + " 条" : "前 " + n + " 条") + "，一条一行，记成了 {" + (name ?? "结果") + "}，原样写出来就是 type {" + (name ?? "结果") + "}：" + all1;
        }

        static readonly Regex label = new Regex(@"(?<k>[\u4e00-\u9fffA-Za-z]{1,10})\s*[:：=]?\s*(?<v>[¥￥$]?\s*-?\d[\d,]*(?:\.\d+)?\s*[\u4e00-\u9fff%°]{0,4})(?=[\s，,、;；。|)）]|$)");

        /// <summary>苹果 单价 2.7 元，数量 3: every line names its own figures. When the question asks for one of these names, the lines are made into a table.</summary>
        static string priced;
        static readonly Regex logged = new Regex(@"^\W?\d{4}[-/.]\d{1,2}[-/.]\d{1,2}[ T]\d{1,2}:\d{2}(?::\d{2}(?:[.,]\d+)?)?\S*\s+\W?(?<l>[A-Za-z]{3,9}|信息|警告|错误|调试|严重)\W?(?=\s)"), levels = new Regex(@"日志级别|级别|等级|\blevel\b|\bseverity\b", RegexOptions.IgnoreCase);

        /// <summary>级别 = ERROR, asked of the lines of a log: the word behind the time. A line that only speaks of an ERROR is none.</summary>
        Sheet Logged(string query)
        {
            var m = levels.Match(query); var s = all.LastOrDefault(x => !x.Grouped); if (!m.Success || s == null || !s.List || s.Rows.Count < 2) return null; var t = Table(s); var found = s.Rows.Select(r => logged.Match(r[0])).ToList(); if (found.Count(x => x.Success) * 10 < s.Rows.Count * 9) return null;
            if (!t.Columns.Contains(m.Value)) { t.Columns.Add(m.Value, typeof(string)); foreach (DataRow r in t.Rows) { var f = found[(int)r[Nr]]; r[m.Value] = f.Success ? f.Groups["l"].Value : ""; } } priced = "「" + m.Value + "」按每行时间后面的那个词算"; if (!Regex.IsMatch(query, @"\bby\s|按|每[种个类]|分组|\bgroup\b", RegexOptions.IgnoreCase)) return null;
            var o = new Sheet { From = s.From, Head = new[] { m.Value, "原文" }, Cut = ' ', Joined = true }; for (int i = 0; i < s.Rows.Count; i++) o.Rows.Add(new[] { found[i].Success ? found[i].Groups["l"].Value : "", s.Rows[i][0] }); return o;
        }

        /// <summary>sum 金额, and there is no such thing in the lines, but each has a price and a number of pieces: what is meant is one times the other. The answer says so.</summary>
        string Priced(string query)
        {
            var m = Regex.Match(query, @"^(?:sum|max|min|avg|average|rows|list|select)\b[^'""「]*?(?<![\w*×])(?<x>总金额|金额|总价|总额|小计|合计)(?![\w*×])", RegexOptions.IgnoreCase); if (!m.Success) return query; var x = m.Groups["x"]; if (all.Any(s => !s.Grouped && s.Head.Any(h => h.IndexOf(x.Value, StringComparison.Ordinal) >= 0))) return query;
            var sheet = all.LastOrDefault(s => !s.List && !s.Grouped); List<string> names = sheet == null ? null : sheet.Head.ToList();
            if (names == null) { var lines = (meant ?? Exact).Split('\n').Where(l => l.Trim().Length > 0).ToList(); if (lines.Count < 2 || lines.Count > 20000) return query; var found = lines.Select(l => label.Matches(l).Cast<Match>().Select(k => k.Groups["k"].Value).ToList()).ToList(); names = found[0].Distinct().Where(k => found.All(f => f.Contains(k))).ToList(); }
            var one = names.Where(n => Regex.IsMatch(n, "^(单价|售价|价格|单位价格)$")).ToList(); var many = names.Where(n => Regex.IsMatch(n, "^(数量|个数|件数|份数|箱数|盒数|瓶数)$")).ToList(); if (one.Count != 1 || many.Count != 1) return query;
            priced = "没有「" + x.Value + "」这一项，按 " + one[0] + "*" + many[0] + " 算的"; return query.Substring(0, x.Index) + one[0] + "*" + many[0] + query.Substring(x.Index + x.Length);
        }

        void Labels(string query)
        {
            var lines = (meant ?? Exact).Split('\n').Where(l => l.Trim().Length > 0).ToList(); if (lines.Count < 2 || lines.Count > 20000) return; var found = lines.Select(l => label.Matches(l).Cast<Match>().ToList()).ToList();
            var names = found[0].Concat(found[1]).Select(m => m.Groups["k"].Value).Distinct().Where(k => found.Count(f => f.Any(m => m.Groups["k"].Value == k)) * 10 >= lines.Count * 9).ToList(); if (names.Count == 0 || !names.Any(n => query.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0) || all.Any(x => !x.List && names.All(n => x.Head.Contains(n, StringComparer.OrdinalIgnoreCase)))) return;
            var s = new Sheet { From = all.Count > 0 ? all.Last().From : "全文", Head = new[] { "名称" }.Concat(names).ToArray(), Cut = ',', Joined = true }; for (int i = 0; i < lines.Count; i++) { int k = i; string l = lines[i]; int at = found[i].Count == 0 ? l.Length : found[i][0].Index; s.Rows.Add(new[] { l.Substring(0, at).Trim(' ', '\t', '，', ',', '：', ':', '、', '-', '·') }.Concat(names.Select(n => { var hit = found[k].FirstOrDefault(m => m.Groups["k"].Value == n); return hit == null ? "" : hit.Groups["v"].Value.Trim(); })).ToArray()); }
            if (s.Rows.All(r => r[0].Length == 0)) { s.Head = s.Head.Skip(1).ToArray(); s.Rows = s.Rows.Select(r => r.Skip(1).ToArray()).ToList(); if (s.Head.Length < 2) return; } all.Add(s);
        }

        static string[] Cells(string s, char cut)
        {
            var o = new List<string>(); var c = new StringBuilder(); bool held = false;
            for (int i = 0; i < s.Length; i++) { if (s[i] == '"') { if (held && i + 1 < s.Length && s[i + 1] == '"') { c.Append('"'); i++; } else held = !held; } else if (s[i] == cut && !held) { o.Add(Clean(c.ToString())); c.Clear(); } else c.Append(s[i]); }
            o.Add(Clean(c.ToString())); return o.ToArray();
        }

        /// <summary>Keeps a table whose first row names the columns. Another page of the same table joins it. Returns how many rows were new and how many there are now.</summary>
        public int Add(string from, List<string[]> rows, bool list, out int total, bool whole = false)
        {
            total = 0; if (rows == null || rows.Count < (list ? 1 : 2)) return 0; var head = list ? line : rows[0].Select(Clean).Select(h => sorter.Replace(h, "$1")).ToArray(); if (!list && (head.Length < 2 || head.All(h => h.Length == 0))) return 0;
            for (int i = 0; i < head.Length; i++) { if (head[i].Length == 0) head[i] = "列" + (i + 1); for (int k = 0; k < i; k++) if (head[k] == head[i]) head[i] += i + 1; }
            var s = all.FirstOrDefault(x => x.List == list && x.Head.SequenceEqual(head) && (!list && !whole || x.From == from)); if (s == null) { s = new Sheet { From = from, Head = head, List = list, Top = list ? null : rows[0].Select(Clean).ToArray() }; all.Add(s); } else { all.Remove(s); all.Add(s); }
            s.Cut = Cutter; s.Odd = Oddities; Cutter = '\0'; Oddities = 0; s.Made = null; if (list || whole) s.Rows.Clear(); var have = new HashSet<string>(s.Rows.Select(r => string.Join("\t", r))); int fresh = 0, was = s.Rows.Count;
            foreach (var r in rows.Skip(list ? 0 : 1)) { var c = Enumerable.Range(0, head.Length).Select(i => i >= r.Length ? "" : list ? r[i].TrimEnd() : Clean(r[i])).ToArray(); if (c.All(x => x.Length == 0) || was > 0 && have.Contains(string.Join("\t", c))) continue; s.Rows.Add(c); fresh++; }
            total = s.Rows.Count; return fresh;
        }

        /// <summary>Another file that was read before and has the same columns. They are not one table until that is asked for: mostly only one of them is meant.</summary>
        public string Twin()
        {
            if (all.Count < 2 || all.Last().List) return ""; var s = all.Last(); var l = all.Where(x => x != s && !x.Joined && !x.List && x.Head.SequenceEqual(s.Head)).Select(x => x.From).ToList(); return l.Count == 0 ? "" : "。之前读的「" + string.Join("」「", l) + "」列也一样，现在算的只是「" + s.From + "」；要合在一起先写 data merge";
        }

        /// <summary>"对 {账} ..." names the table that is meant: the text that was kept under that name.</summary>
        string Of(string query)
        {
            var m = Regex.Match(query, @"^(?:对|从|在|用|按|\bfor\b|\bfrom\b|\bin\b)?\s*\{\s*([^{}]{1,24}?)\s*\}\s*(?:里面?|之?中|内|的)?\s*[，,：:]?\s*(?=\S)", RegexOptions.IgnoreCase); if (!m.Success) return query; string of = m.Groups[1].Value; var s = Fetch(of); if (s != null) { all.Remove(s); all.Add(s); only3 = s; meant = Held(of); return query.Substring(m.Length); }
            if (Held(of) == null) { if (Regex.IsMatch(of, "^(全文|正文|文本|表格|表|结果|内容|table|text)$", RegexOptions.IgnoreCase)) return query.Substring(m.Length); throw new Miss("还没有取过「" + of + "」" + (taken.Count > 0 ? "，取过的有：" + string.Join("、", taken.Keys) : "")); }
            About(of); return query.Substring(m.Length);
        }

        /// <summary>A text that is no table is asked about under its name: from here on it is the one in hand.</summary>
        void About(string of) { string text = Held(of); if (text == null) return; Text = Exact = text; Loose = true; }

        /// <summary>The text or table that was read last also goes by this name.</summary>
        public void Link(string name) { if (all.Count > 0) all.Last().Called = name; }
        /// <summary>The one column of a list gets the name it was asked for by.</summary>
        public void Head8(string name) { var s = all.LastOrDefault(); if (s != null && s.List && s.Head.Length == 1 && name.Length > 0) { s.Head = new[] { name }; s.Made = null; } }
        Sheet Fetch(string of)
        {
            var s = all.LastOrDefault(x => x.Called == of); if (s != null) return s; string text = Held(of); if (text == null) return null; string[] two1; if (shaped.TryGetValue(of, out two1) && taken.ContainsKey(of) && taken[of][""] == two1[0]) text = two1[1].Replace('⏎', '\n'); bool list; int total; var of8 = Chosen8(text); if (of8 != null) { Add(of, of8, true, out total, true); all.Last().Called = of; return all.Last(); } var rows = Parse(text, out list); if (rows == null || list) { var told6 = Described6(text); if (told6 != null) { rows = told6; list = false; } } if (rows == null) return null; Add(of, rows, list, out total, true); var made1 = all.Last(); made1.Called = of; if (made1.Head.Length > 1 && !made1.Unnamed && all.Any(x => x.Unnamed && x.Head[0] == made1.Head[0] && made1.Head.Skip(1).Count(h => x.Head.Contains(h)) * 2 >= made1.Head.Length - 1)) { made1.Unnamed = true; made1.Made = null; } return made1;
        }

        /// <summary>Lines that were picked out of a list are lines still, whatever columns could be seen in them. Null when they are something else.</summary>
        List<string[]> Chosen8(string text)
        {
            var l = text.Replace('⏎', '\n').Split('\n').Where(x => x.Trim().Length > 0).ToList(); if (l.Count == 0 || l.Count > 20000) return null; foreach (var s in all.Where(x => x.List && x.Rows.Count > l.Count)) { var known = new HashSet<string>(s.Rows.Select(r => r[0].Trim())); if (l.All(x => known.Contains(x.Trim()))) return l.Select(x => new[] { x.Trim() }).ToList(); } return null;
        }
        /// <summary>Whether a figure stands in a column of bytes.</summary>
        public bool Bytes8(string n) { string bare = n.Replace(",", ""); return all.Any(s => { int c = Array.IndexOf(s.Head, "字节"); return c >= 0 && s.Rows.Any(r => r[c] == bare); }); }

        static string Line(Sheet s, string[] r) { return Regex.Replace(string.Join(s.Cut == '\0' ? "," : s.Cut.ToString(), r), @"\s+", ""); }

        /// <summary>How many lines of a text that is about to be written stand word for word in a table or list that was read: that many were copied by hand.</summary>
        public int Copied(IEnumerable<string> lines) { var known = new HashSet<string>(all.SelectMany(s => s.Rows.Select(r => Line(s, r)))); return lines.Count(l => known.Contains(Regex.Replace(l, @"\s+", ""))); }

        /// <summary>What can be counted about a table that has been written: how many rows, what became of the rows that were read, and which columns run in order. No model sees that reliably.</summary>
        public string Facts(string text, string goal)
        {
            bool list; var rows = text == null ? null : Parse(text, out list); list = rows != null && rows[0].Length == 1; Cutter = '\0'; Oddities = 0; if (rows == null || rows.Count < 3) return ""; var read = all.Where(x => !x.Grouped && x.There == 0 && x.List == list && x.Head.Length == rows[0].Length).ToList(); if (read.Count == 0) return ""; bool headed = !list && read.Any(x => x.Head.SequenceEqual(rows[0].Select(Clean)));
            var own = rows.Skip(headed ? 1 : 0).ToList(); if (own.Count < 2) return ""; Func<string[], string> flat = r => Regex.Replace(string.Join("\u0001", r), @"\s+", ""); var from = read.Where(x => !x.Joined).ToList(); var there = from.SelectMany(x => x.Rows).GroupBy(flat).ToDictionary(g => g.Key, g => g.Count()); var here = own.GroupBy(flat).ToDictionary(g => g.Key, g => g.Count()); int have;
            var strange = own.Where(r => !there.ContainsKey(flat(r))).ToList(); if (strange.Count * 2 > own.Count) return ""; var o = new StringBuilder("\n程序数过写出来的这份：" + (headed ? "不算标题行 " : "") + own.Count + " 行；读过的有 " + string.Join("、", from.Select(x => "「" + x.From + "」" + x.Rows.Count + " 行")));
            var lost = from.SelectMany(x => x.Rows).GroupBy(flat).Where(g => g.Count() > (here.TryGetValue(g.Key, out have) ? have : 0)).ToList(); int gone = lost.Sum(g => g.Count() - (here.TryGetValue(g.Key, out have) ? have : 0)); if (gone > 0) o.Append("，其中 " + gone + " 行没有写进去" + (gone <= 6 ? "（" + string.Join("；", lost.Select(g => string.Join(",", g.First()))) + "）" : "")); if (strange.Count > 0) o.Append("；写出来的有 " + strange.Count + " 行和读过的都对不上（" + string.Join("；", strange.Take(4).Select(r => string.Join(",", r))) + "）");
            if (Regex.IsMatch(goal, "排序|排好|排列|顺序|从[大多高新早]到[小少低旧晚]|从[小少低旧晚]到[大多高新早]|降序|升序|\\bsort|\\border", RegexOptions.IgnoreCase))
                for (int c = 0; c < rows[0].Length; c++)
                {
                    decimal v; var n = own.Select(r => c < r.Length && Number(r[c], out v) ? (decimal?)v : null).ToList(); if (n.Any(x => x == null) || n.Distinct().Count() < 2) continue; int up = 0, down = 0, rise = -1, fall = -1; for (int i = 1; i < n.Count; i++) { if (n[i] > n[i - 1]) { up++; if (rise < 0) rise = i; } if (n[i] < n[i - 1]) { down++; if (fall < 0) fall = i; } }
                    string name = headed ? "「" + Clean(rows[0][c]) + "」" : "第 " + (c + 1) + " 列"; int at = up > down ? fall : rise; o.Append(up == 0 ? "；" + name + "是从大到小排好的" : down == 0 ? "；" + name + "是从小到大排好的" : "；" + name + "没有排好：第 " + at + " 行是 " + own[at - 1][c] + "，下一行是 " + own[at][c]);
                }
            return o.Append("。这些数是准的，和目标对一下；目标只要其中一部分时，少几行是对的。").ToString();
        }

        const string Counts = @"sum|avg|average|mean|count|max|min|求和|合计|总和|汇总|平均值?|计数|个数|数量|最大值?|最小值?";
        static readonly Regex[] groupings =
        {
            new Regex(@"^(?<how>" + Counts + @")\s*[\(（]?\s*(?<col>.*?)\s*[\)）]?\s*(?:\bwhere\b\s*(?<where>.+?)\s*)?[，,]?\s*(?:\bgroup(?:ed)?\s+by\b|\bby\b|\bper\b|按照?|每个|每种)\s*(?<by>.+?)\s*(?:分组|分类|分别|汇总|统计)?\s*(?:\bwhere\b\s*(?<where>.+))?$", RegexOptions.IgnoreCase),
            new Regex(@"^(?:\bgroup(?:ed)?\s+by\b|按照?|每个|每种)\s*(?<by>\S+?)\s*(?:分组|分类|分别)?\s*[，,的]?\s*(?:统计|计算|算|对|把)?\s*(?<how>" + Counts + @")\s*[\(（]?\s*(?<col>.*?)\s*[\)）]?$", RegexOptions.IgnoreCase),
            new Regex(@"^(?:\bgroup(?:ed)?\s+by\b|按照?|每个|每种)\s*(?<by>\S+?)\s*(?:分组|分类|分别)?\s*[，,的]?\s*(?:统计|计算|算|对|把)?\s*(?<col>\S+?)\s*(?:列|的)?\s*(?<how>" + Counts + @")$", RegexOptions.IgnoreCase),
        };

        static readonly Regex spans = new Regex(@"^(?:(?<of>.+?)\s*(?:的|\s|\.)\s*)?(?<span>年份?|月份?|季度|星期几?|周几|year|month|quarter|weekday)$|^(?<span>year|month|quarter|weekday)\s*[\(（]\s*(?<of>.+?)\s*[\)）]$", RegexOptions.IgnoreCase);

        /// <summary>The month, year, quarter or day of the week a date falls into. null when that cannot be said.</summary>
        static string Span(string cell, string span)
        {
            decimal v, z; string form; if (!Moment(cell, out v, out z, out form)) return null; int y = (int)(v / 10000000000m), m = (int)(v / 100000000m % 100), day = (int)(v / 1000000m % 100); span = span.ToLowerInvariant(); if (m < 1 || m > 12) return null; string year = y > 0 ? y.ToString("0000", CultureInfo.InvariantCulture) : "";
            if (span[0] == '年' || span == "year") return y > 0 ? year : null; if (span[0] == '月' || span == "month") return y > 0 ? year + "-" + m.ToString("00", CultureInfo.InvariantCulture) : m + "月"; if (span[0] == '季' || span == "quarter") return (y > 0 ? year + " 年第 " : "第 ") + ((m + 2) / 3) + " 季度"; if (y < 1 || day < 1 || day > DateTime.DaysInMonth(y, m)) return null; return "星期" + "日一二三四五六"[(int)new DateTime(y, m, day).DayOfWeek];
        }

        /// <summary>data sum 金额 by 类别 sort desc: one figure for each kind, as a small table of its own. Null when the question is not of that sort.</summary>
        static readonly Regex ordered = new Regex(@"[，,;；]?\s*(?:并|再|然后)?(?:结果)?\s*(?:\b(?:sort(?:ed)?|order)\b(?:\s+by)?|(?:按照?|以)\s*(?=[^，,]*?(?:排序|排列|降序|升序|从[大多高]到[小少低]|从[小少低]到[大多高]|\bdesc\b|\basc\b))|排序)\s*(.*)$", RegexOptions.IgnoreCase);
        static int Amount(string said) { int at = "一二三四五六七八九十".IndexOf(said, StringComparison.Ordinal); return at >= 0 ? at + 1 : said == "两" ? 2 : int.Parse(said, CultureInfo.InvariantCulture); }

        string Groups(string query)
        {
            if (all.All(x => x.List)) return null; string q = query, sort = null; int most = 0; bool tail = false; var few = fewer.Match(q); if (few.Success && few.Index > 3 && !Inside(q, few.Index)) { most = Amount(few.Groups["n"].Value); tail = few.Groups["last"].Success; q = q.Substring(0, few.Index).TrimEnd(); } var k = q.Length < 2 ? Match.Empty : ordered.Match(q, 1); if (k.Success) { sort = k.Groups[1].Value; q = q.Substring(0, k.Index).Trim(); }
            string none = null; foreach (var form in groupings)
            {
                var m = form.Match(q); if (!m.Success || q.Count(x => x == '\'') % 2 == 1) continue; string by = m.Groups["by"].Value.Trim(), col = m.Groups["col"].Value.Trim(), how = m.Groups["how"].Value.ToLowerInvariant(), where = m.Groups["where"].Value.Trim(); bool count = Regex.IsMatch(how, "^(count|计数|个数|数量)$"); if (Regex.IsMatch(col, @"^(\*|行数?|条数?|记录数?|rows?)$", RegexOptions.IgnoreCase)) col = ""; if (!count && col.Length == 0) continue;
                var s = all.AsEnumerable().Reverse().FirstOrDefault(x => !x.List && !x.Grouped && Named(Table(x), by) != null && (col.Length == 0 || Named(Table(x), col) != null)); string span = null, on = null; var sp = spans.Match(by);
                if (s == null && sp.Success) { s = all.AsEnumerable().Reverse().FirstOrDefault(x => { if (x.List || x.Grouped || col.Length > 0 && Named(Table(x), col) == null) return false; var e = Table(x); var dates = e.Columns.Cast<DataColumn>().Where(y => y.ExtendedProperties["when"] != null).Select(y => y.ColumnName).ToList(); string said = sp.Groups["of"].Success ? Named(e, sp.Groups["of"].Value) : dates.Count == 1 ? dates[0] : null; if (said == null || !dates.Contains(said)) return false; on = said; return true; }); if (s != null) span = sp.Groups["span"].Value; }
                string label = null, told = null; if (s == null && count && col.Length > 0 && where.Length == 0)       // 按 姓名 计数 迟到次数: no column of that name. It is what the numbers are to be called, and it may say which rows count
                {
                    var over = all.AsEnumerable().Reverse().FirstOrDefault(x => !x.List && !x.Grouped && Named(Table(x), by) != null); if (over != null)
                    {
                        string stem = Regex.Replace(col, @"\s*(?:的)?\s*(?:次数|数量|人数|个数|行数|条数|总数|计数|数|count)$", "", RegexOptions.IgnoreCase).Trim(); var cols = stem.Length == 0 ? null : Enumerable.Range(0, over.Head.Length).Where(i => over.Rows.Any(r => r[i].Trim() == stem)).ToList();
                        if (stem.Length == 0) s = over; else if (cols.Count == 1) { s = over; where = over.Head[cols[0]] + "='" + stem + "'"; told = "「" + over.Head[cols[0]] + "」是「" + stem + "」的"; } else throw new Miss("「" + col + "」不是列名，不知道要数哪些行。写明条件：data count where 列名='值' by " + by + "。列有：" + string.Join("、", over.Head));
                        label = col; col = "";
                    }
                }
                if (s == null) { if (none == null && Regex.IsMatch(by, @"^[\w ]{1,20}$")) none = by; continue; } if (s.There != 0) throw new Miss(Size(s) + "，这样算出来不对。先用窗口里的筛选或搜索把范围缩小，再 read");
                var t = Table(s); string b = span != null ? on : Named(t, by), c = col.Length == 0 ? null : Named(t, col); int at = t.Columns[b].Ordinal; if (!count && t.Columns[c].DataType != typeof(decimal)) throw new Miss(Mixed(t, t.Columns[c], "不全是数字，不能算")); DataRow[] rows; try { rows = t.Select(where.Length == 0 ? "" : Where(t, where), "[" + Nr + "]"); } catch (EvaluateException e) { throw new Miss("条件看不懂：" + where + "（" + e.Message + "）"); } catch (SyntaxErrorException e) { throw new Miss("条件看不懂：" + where + "（" + e.Message + "）"); }
                string top = span == null ? s.Head[at] : span[0] == '年' || span == "year" ? "年份" : span[0] == '月' || span == "month" ? "月份" : span[0] == '季' || span == "quarter" ? "季度" : "星期"; Func<DataRow, string> kind = r => span == null ? s.Rows[(int)r[Nr]][at].Trim() : Span(s.Rows[(int)r[Nr]][at], span) ?? ""; var use = rows.Where(r => kind(r).Length > 0 && (c == null || !(r[c] is DBNull) && r[c].ToString().Length > 0)).ToList(); if (use.Count == 0) throw new Miss("没有符合条件的行"); string word = count ? "行数" : how.StartsWith("a", StringComparison.Ordinal) || how == "mean" || how.StartsWith("平", StringComparison.Ordinal) ? "平均" : how == "max" || how.StartsWith("最大", StringComparison.Ordinal) ? "最大" : how == "min" || how.StartsWith("最小", StringComparison.Ordinal) ? "最小" : "合计";
                var sums = use.GroupBy(kind).Select(g => { var v = count ? null : g.Select(r => (decimal)r[c]).ToList(); return new { of = g.Key, v = count ? g.Count() : word == "合计" ? v.Sum() : word == "平均" ? Math.Round(v.Average(), 6) : word == "最大" ? v.Max() : v.Min() }; }).ToList();
                if (sort != null) { bool down = Regex.IsMatch(sort, @"\bdesc\b|降序|从[大多高]到[小少低]|从新到旧", RegexOptions.IgnoreCase); string by2 = Regex.Replace(sort, @"\b(desc|asc)\b|降序|升序|从[大多高]到[小少低]|从[小少低]到[大多高]|从新到旧|从旧到新|排序|排列", "", RegexOptions.IgnoreCase).Trim(); bool own = by2.Length > 0 && (Named(t, by2) == b && (c == null || Named(t, by2) != c) || by2 == by || by2 == top); sums = own ? (down ? sums.OrderByDescending(x => x.of, StringComparer.CurrentCulture) : sums.OrderBy(x => x.of, StringComparer.CurrentCulture)).ToList() : (down ? sums.OrderByDescending(x => x.v) : sums.OrderBy(x => x.v)).ToList(); }
                int kinds = sums.Count; if (most > 0 && sums.Count > most) sums = tail ? sums.Skip(sums.Count - most).ToList() : sums.Take(most).ToList(); var level = most > 0 && kinds > sums.Count ? use.GroupBy(kind).Select(g => g.Count()).ToList() : null;
                var made = new Sheet { From = s.From + " 按" + top, Head = new[] { top, count ? label ?? "行数" : s.Head[t.Columns[c].Ordinal] }, Cut = s.Cut, Grouped = true, Joined = true }; foreach (var x in sums) made.Rows.Add(new[] { x.of, count ? Show(x.v) : Show(x.v, t.Columns[c]) }); all.RemoveAll(x => x.Grouped && x.Called == null); all.Add(made);
                char cut = made.Cut == '\0' ? ',' : made.Cut; var lines = made.Rows.Select(r => string.Join(cut.ToString(), r)).ToList(); Keep(string.Join("⏎", lines)); written = made.Head[0] + cut + made.Head[1] + "⏎" + Got[""]; foreach (var r in made.Rows) Got[r[0]] = r[1]; if (made.Rows.Count == 1) { Got[top] = made.Rows[0][0]; Got[made.Head[1]] = made.Rows[0][1]; if (count) foreach (var call in new[] { "次数", "行数", "数量", "个数" }) if (!Got.ContainsKey(call)) Got[call] = made.Rows[0][1]; many = true; } int left = rows.Length - use.Count;
                return "按「" + top + "」分成 " + kinds + " 类，" + (kinds > sums.Count ? "只取了" + (tail ? "最后" : "前") + " " + sums.Count + " 类" + (count && sort != null && !tail && level.Count(x => x == (int)sums.Last().v) > sums.Count(x => x.v == sums.Last().v) ? "（后面还有数目一样的，并列）" : "") + "，" : "") + (count ? "各有几行" : "「" + made.Head[1] + "」的" + word) + "：" + string.Join("；", made.Rows.Take(40).Select(r => r[0] + " " + r[1])) + (made.Rows.Count > 40 ? "；……" : "") + (left > 0 ? "。有 " + left + " 行是空的，没有算" : "") + (where.Length > 0 ? "。只算了" + (told ?? "符合条件的 ") + rows.Length + " 行" : s.Part ? "" : "。没有加条件，表里 " + s.Rows.Count + " 行都算了") + "。{结果} 是这 " + lines.Count + " 行，写成「" + lines[0] + "」这样；{表格} 上面多一行标题「" + written.Substring(0, written.IndexOf('⏎')) + "」";
            }
            if (none != null && !Regex.IsMatch(query, @"^count\s+\S+$", RegexOptions.IgnoreCase)) throw new Miss("没有「" + none + "」这一列，分不了类。列有：" + string.Join("；", all.Where(x => !x.List && !x.Grouped).Reverse().Take(2).Select(x => string.Join("、", x.Head)))); return null;
        }

        /// <summary>The last answer gets a name of its own. Rows that were picked or sorted are typed as a table, with their heading.</summary>
        readonly Dictionary<string, string[]> shaped = new Dictionary<string, string[]>();       // rows that go by a name and are written without their heading, and the same with it: they still are a table with columns
        public void Call(string name, string query)
        {
            var d = new Dictionary<string, string>(Got); if (written != null && !plainly && Regex.IsMatch(query, @"^(?:\S*\{[^{}]*\}\S*\s*)?(rows|list|select|sort|order|add|加|增加|新增|添加|merge|union|concat|append|合并|合起来|合成一张|合在一起|拼起来)", RegexOptions.IgnoreCase)) d[""] = written; taken[name] = d; if (written != null && d[""] != written && Count1(written.Split('⏎')[0]) > 1) shaped[name] = new[] { d[""], written }; else shaped.Remove(name); if (just) chosenAs = name; if (many) manifold.Add(name); else manifold.Remove(name);
        }

        /// <summary>data merge: every table that was read and has the columns of the last one, one below the other. Rows that are alike all stay.</summary>
        string Merge(string names)
        {
            string sort = null; var k = Regex.Match(names, @"[，,;；]?\s*(?:并|再|然后)?\s*(?:\b(?:sort(?:ed)?|order)\b(?:\s+by)?|(?:按照?|以)\s*(?=[^，,]*?(?:排序|排列|降序|升序|从[大多高]到[小少低]|从[小少低]到[大多高]|\bdesc\b|\basc\b))|排序)\s*(.*)$", RegexOptions.IgnoreCase); if (k.Success) { sort = Regex.Replace(k.Groups[1].Value, "排序|排列|[，,。]", " ").Trim(); names = names.Substring(0, k.Index); }
            var held = Regex.Matches(names, @"\{\s*([^{}]{1,24}?)\s*\}").Cast<Match>().Select(x => x.Groups[1].Value).Distinct().ToList(); foreach (var x in held) if (Fetch(x) == null) throw new Miss(Held(x) == null ? "还没有取过「" + x + "」，先 read 全文 为 {" + x + "}" : "{" + x + "} 不是表格，合不了"); if (all.Count == 0) throw new Miss("还没有读过表格，每份都要先 read"); if (held.Count > 1) { var pick = held.Select(Fetch).ToList(); if (pick.Any(x => !x.Head.SequenceEqual(pick[0].Head))) throw new Miss("这几份的列不一样，合不成一张：" + string.Join("；", pick.Select(x => x.From + " 的列是 " + string.Join("、", x.Head)))); foreach (var x in pick) { all.Remove(x); all.Add(x); } }
            if (all.All(x => x.Joined)) throw new Miss("读过的只有这一张，没有别的可以合。几份文件要合，每一份单独 read 一次"); var last = all.Last(x => !x.Joined); var some = all.Where(x => !x.Joined && x.List == last.List && x.Head.SequenceEqual(last.Head)).ToList(); var said = some.Where(x => names.IndexOf(Regex.Replace(x.From, @"\.\w+$", ""), StringComparison.OrdinalIgnoreCase) >= 0).ToList(); if (said.Count > 1) some = said; if (held.Count > 1) some = held.Select(Fetch).ToList();
            if (some.Count < 2) { var other = all.Where(x => !x.Joined && x != last).Select(x => "「" + x.From + "」的列是 " + string.Join("、", x.Head)).ToList(); throw new Miss("列和「" + last.From + "」一样的表只读过这一份，每份都要先 read" + (other.Count > 0 ? "。" + string.Join("；", other.Take(3)) : "")); } foreach (var x in some) if (x.There != 0) throw new Miss("「" + x.From + "」" + Size(x) + "，不能合并");
            var s = new Sheet { From = string.Join(" + ", some.Select(x => x.From)), Head = last.Head, List = last.List, Cut = some[0].Cut, Top = some[0].Top, Joined = true, Odd = some.Sum(x => x.Odd) }; foreach (var x in some) s.Rows.AddRange(x.Rows); all.RemoveAll(x => x.Joined && x.Called == null); all.Add(s); var whole6 = Table(s); Keep(s, whole6, whole6.Select("", "[" + Nr + "]"), s.Rows.Count.ToString(CultureInfo.InvariantCulture)); string made = "合成了一张，共 " + s.Rows.Count + " 行：" + string.Join("，", some.Select(x => x.From + " " + x.Rows.Count + " 行")) + Strange(s); if (sort != null) return made + "。" + Ask("rows sort " + sort); return made + "。接着的 data 算的就是这一张，整张写出来是 type {表格}";
        }

        /// <summary>A text that is neither a table nor a list still has lines to pick from.</summary>
        void Lines() { if (!Loose || Exact.Length == 0) return; Loose = false; var s = new Sheet { From = "全文", Head = line, List = true }; s.Rows.AddRange(Exact.Split('\n').Where(l => l.Trim().Length > 0).Select(l => new[] { l.TrimEnd() })); all.Add(s); }
        public bool Loose;       // the text read last gave no table
        public readonly Dictionary<string, int> Alike8 = new Dictionary<string, int>();       // lists that a model has copied out of a text and whose rows are all the same: most often one thing that stands there twice

        /// <summary>What the last table looks like, for the notes.</summary>
        public string About()
        {
            if (all.Count == 0) return ""; var s = all.Last(); return Size(s) + "，列：" + string.Join("、", s.Head) + "。" + (s.Rows.Count <= 12 ? "全部" : "前 3 行") + "：" + string.Join("；", s.Rows.Take(s.Rows.Count <= 12 ? 12 : 3).Select(r => string.Join(" | ", r)));
        }

        const string Nr = "\uE000";        // the number of a row; no heading ever looks like this
        static bool Own(string name) { return name.Length > 0 && name[0] != '\uE000' && name[0] != '\uE001'; }
        static readonly Regex blank = new Regex(@"^(-+|—+|–|/|[?？]+|…+|N/?A|null|none|无|暂无|未知|未填|待定)$", RegexOptions.IgnoreCase);        // no value, in words
        static readonly Regex measure = new Regex(@"^(第|No\.?|#|约|£|HK\$|US\$|RMB)?\s*([-+]?\d[\d,]*(?:\.\d+)?)(\s*)([^\d\s.,，、:：;；()（）/|\-~～][^\d|~～]{0,9})?$", RegexOptions.IgnoreCase);

        /// <summary>1,229 KB, 1.2万, 79 天 or 第3名 as a number and its unit; the unit of the last one is 第…名.</summary>
        static bool Measure(string s, out decimal v, out string gap, out string unit)
        {
            v = 0; gap = unit = ""; var m = measure.Match(s.Trim().TrimEnd('+', '＋'));       /* 10万+ */ if (!m.Success || !decimal.TryParse(m.Groups[2].Value.Replace(",", ""), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v)) return false; gap = m.Groups[3].Value; unit = (m.Groups[1].Success ? m.Groups[1].Value + "…" : "") + m.Groups[4].Value.Trim(); return true;
        }

        /// <summary>What a unit is worth among its kind: 1 amounts of data, 2 round figures such as 1.2万, 3 anything else, which only compares with itself.</summary>
        static decimal Scale(string unit, out int kind)
        {
            string u = unit.Trim().ToUpperInvariant(); kind = 1; if (u == "字节" || u == "B" || u == "BYTE" || u == "BYTES") return 1m; var m = Regex.Match(u, "^([KMGT])I?B$"); if (m.Success) { decimal f = 1024m; for (int k = "KMGT".IndexOf(m.Groups[1].Value[0]); k > 0; k--) f *= 1024m; return f; }
            kind = 2; switch (u) { case "": return 1m; case "千": case "K": return 1000m; case "万": return 10000m; case "百万": case "M": return 1000000m; case "千万": return 10000000m; case "亿": return 100000000m; } kind = 3; return 1m;
        }

        const string clock = @"(?:[ T]+(\d{1,2}):(\d{2})(?::(\d{2})(?:\.\d+)?)?Z?\s*([AP]M)?)?$"; const string months = "JanFebMarAprMayJunJulAugSepOctNovDec";
        static readonly Regex dated = new Regex(@"^(\d{4})\s*[-/.年]\s*(\d{1,2})(?:\s*[-/.月]\s*(\d{1,2})\s*日?|\s*月)?" + clock, RegexOptions.IgnoreCase), dayed = new Regex(@"^()(\d{1,2})月(\d{1,2})日?" + clock, RegexOptions.IgnoreCase), timed = new Regex(@"^(\d{1,2}):(\d{2})(?::(\d{2}))?$"), here = new Regex(@"^(\d{1,2})/(\d{1,2})/(\d{4})" + clock, RegexOptions.IgnoreCase);
        static readonly Regex english = new Regex(@"^(?:(?:Mon|Tue|Wed|Thu|Fri|Sat|Sun)[a-z]*,?\s+)?(?:([A-Z][a-z]{2,8})\.?\s+(?:(\d{1,2})(?:st|nd|rd|th)?,?\s+)?(\d{4})|(\d{1,2})(?:st|nd|rd|th)?\s+([A-Z][a-z]{2,8})\.?,?\s+(\d{4}))$", RegexOptions.IgnoreCase);

        /// <summary>The first and the last second a date or a time stands for, as one figure: 2026/9/5 is 20260905000000 to 20260905235959. form: only moments written alike can be compared.</summary>
        public static bool Moment(string s, out decimal from, out decimal to, out string form)
        {
            from = to = 0; form = ""; s = s.Trim(); int y = 0, mo = -1, d = -1, h = -1, mi = -1, se = -1; string half = ""; Func<Group, int> n = g => g.Success && g.Length > 0 ? int.Parse(g.Value, CultureInfo.InvariantCulture) : -1; var m = dated.Match(s); if (!m.Success) m = dayed.Match(s);
            if (m.Success) { y = Math.Max(0, n(m.Groups[1])); mo = n(m.Groups[2]); d = n(m.Groups[3]); h = n(m.Groups[4]); mi = n(m.Groups[5]); se = n(m.Groups[6]); half = m.Groups[7].Value; form = y > 0 ? "年月日" : "月日"; if (d < 0 && h >= 0) return false; }
            else if ((m = timed.Match(s)).Success) { h = n(m.Groups[1]); mi = n(m.Groups[2]); se = n(m.Groups[3]); form = se < 0 ? "时分" : "时分秒"; }
            else if ((m = english.Match(s)).Success) { bool first = m.Groups[1].Success; string name = m.Groups[first ? 1 : 5].Value; int at = months.IndexOf(name.Substring(0, 3), StringComparison.OrdinalIgnoreCase); if (at < 0 || at % 3 != 0) return false; mo = at / 3 + 1; d = n(m.Groups[first ? 2 : 4]); y = n(m.Groups[first ? 3 : 6]); form = "年月日"; }
            else if ((m = here.Match(s)).Success)       // 5/9/2026 means one day here and another there: only the order this Windows itself uses can be right
            {
                char order = CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern.TrimStart()[0]; if (order != 'M' && order != 'd') return false; mo = n(m.Groups[order == 'M' ? 1 : 2]); d = n(m.Groups[order == 'M' ? 2 : 1]); y = n(m.Groups[3]); h = n(m.Groups[4]); mi = n(m.Groups[5]); se = n(m.Groups[6]); half = m.Groups[7].Value; form = "年月日";
            }
            else return false;
            if (half.Length > 0) { if (h < 1 || h > 12) return false; h = h % 12 + (char.ToUpperInvariant(half[0]) == 'P' ? 12 : 0); } if (form[0] != '时' && (mo < 1 || mo > 12 || d == 0 || d > 31) || h > 23 || mi > 59 || se > 59) return false;
            decimal day = form[0] == '时' ? 0 : y * 10000000000m; from = day + (mo < 0 ? 0 : mo * 100000000m) + (form[0] == '时' ? 0 : (d < 0 ? 1 : d) * 1000000m) + Math.Max(h, 0) * 10000m + Math.Max(mi, 0) * 100m + Math.Max(se, 0);
            to = day + (mo < 0 ? 0 : mo * 100000000m) + (form[0] == '时' ? 0 : (d < 0 ? 31 : d) * 1000000m) + (h < 0 ? 23 : h) * 10000m + (mi < 0 ? 59 : mi) * 100m + (se < 0 ? 59 : se); return true;
        }

        /// <summary>A number the way its column writes it: with its unit.</summary>
        static string Show(decimal v, DataColumn c)
        {
            var unit = c.ExtendedProperties["unit"] as string; if (unit == null) return Show(v); int kind = (int)c.ExtendedProperties["kind"], k; if (unit.Length == 0) { if (kind == 2) return Show(v); unit = v >= 1073741824m ? "GB" : v >= 1048576m ? "MB" : "KB"; }
            string n = Show(Math.Round(v / (kind == 3 ? 1m : Scale(unit, out k)), 2)); int cut = unit.IndexOf('…'); return cut >= 0 ? unit.Substring(0, cut) + n + c.ExtendedProperties["gap"] + unit.Substring(cut + 1) : n + c.ExtendedProperties["gap"] + unit;
        }

        /// <summary>The rows with what their columns really hold: numbers, amounts with a unit, moments in time. Whatever is none of these stays text, and text is never compared by size: "9" would be more than "10".</summary>
        static DataTable Table(Sheet s)
        {
            if (s.Made != null) return s.Made; var t = new DataTable { Locale = new CultureInfo("zh-CN") }; if (s.Unnamed) t.ExtendedProperties["unnamed"] = true; decimal v, z; string gap, unit, form; int kind; var turn = new List<Func<string, object>>(); var when = new List<int>();
            for (int i = 0; i < s.Head.Length; i++)
            {
                int c = i; var cells = s.Rows.Select(r => r[c]).Where(x => x.Length > 0 && !blank.IsMatch(x)); bool some = cells.Any(); string title = s.Head[i]; for (int again = 2; t.Columns.Contains(title); again++) title = s.Head[i] + again; var col = t.Columns.Add(title, some && cells.All(x => Number(x, out v)) ? typeof(decimal) : typeof(string));
                if (col.DataType == typeof(decimal)) { turn.Add(x => { decimal n; return Number(x, out n) ? (object)n : DBNull.Value; }); continue; } turn.Add(x => x); if (!some) continue;
                if (cells.All(x => Moment(x, out v, out z, out form))) { var forms = cells.Select(x => { Moment(x, out v, out z, out form); return form; }).Distinct().ToList(); if (forms.Count == 1) { col.ExtendedProperties["when"] = "\uE001" + i; col.ExtendedProperties["form"] = forms[0]; when.Add(i); } continue; }
                if (!cells.All(x => Measure(x, out v, out gap, out unit))) continue; var units = cells.Where(x => { Measure(x, out v, out gap, out unit); return v != 0; }).Select(x => { Measure(x, out v, out gap, out unit); return unit; }).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); var kinds = units.Select(u => { Scale(u, out kind); return kind; }).Distinct().ToList(); if (units.Count == 0 || units.Count > 1 && (kinds.Count > 1 || kinds[0] == 3)) continue;
                int own = kinds[0]; col.DataType = typeof(decimal); col.ExtendedProperties["unit"] = units.Count == 1 ? units[0] : ""; col.ExtendedProperties["kind"] = own; Measure(cells.First(), out v, out gap, out unit); col.ExtendedProperties["gap"] = gap; turn[i] = x => { decimal n; string g, u; int k; return Measure(x, out n, out g, out u) ? (object)(own == 3 ? n : n * Scale(u, out k)) : DBNull.Value; };
            }
            foreach (int i in when) t.Columns.Add("\uE001" + i, typeof(decimal)); t.Columns.Add(Nr, typeof(int));
            for (int k = 0; k < s.Rows.Count; k++) { var row = t.NewRow(); for (int i = 0; i < s.Head.Length; i++) row[i] = turn[i](s.Rows[k][i]); foreach (int i in when) if (Moment(s.Rows[k][i], out v, out z, out form)) row["\uE001" + i] = v; row[Nr] = k; t.Rows.Add(row); }
            return s.Made = t;
        }

        /// <summary>The name that is meant: the same one, else one that begins with it, else one that has it inside, else the longest one it has inside. "TLD Manager" is the column "TLD Manager / Purpose" and not "TLD".</summary>
        static string Nearest(IEnumerable<string> names, string want)
        {
            var all = names.Where(n => n.Length > 0).ToList(); const StringComparison any = StringComparison.OrdinalIgnoreCase; if (want.Length == 0) return null;
            return all.FirstOrDefault(n => n == want) ?? all.FirstOrDefault(n => string.Equals(n, want, any)) ?? all.FirstOrDefault(n => n.StartsWith(want, any)) ?? all.FirstOrDefault(n => n.IndexOf(want, any) >= 0) ?? all.Where(n => want.IndexOf(n, any) >= 0).OrderByDescending(n => n.Length).FirstOrDefault() ?? Other(all, want);
        }

        /// <summary>The one name that says the same in the other language.</summary>
        static string Other(System.Collections.Generic.List<string> names, string want) { var l = names.Where(n => Tongue.Same(n, want)).ToList(); return l.Count == 1 ? l[0] : l.Count == 0 && names.Count > 0 && names[0] == "名称" && Regex.IsMatch(want, "^(书名|商品名称?|产品名称?|品名|名字|标题|题目|书|商品|国家|国家名称?|国名|地区|城市|电影|电影名称?|片名|公司|公司名称?|歌名|作品|名言|名句|语录|句子|引文|引言|文字|笔记|帖子|文章|新闻|条目|诗名?|歌曲|人物)$") ? "名称" : null; }

        static string Named(DataTable t, string name) { return Nearest(t.Columns.Cast<DataColumn>().Select(x => x.ColumnName).Where(Own), name.Trim().Trim('[', ']', '\'', '"', '「', '」', '“', '”', '`')); }

        static readonly Regex sorter = new Regex(@"^(.+?)(?:\s+\d+)?\s+\1\s*[:：]\s*activate to\b.*$", RegexOptions.IgnoreCase);       // "TLD 1603 TLD: Activate to sort" is a heading that can be pressed

        static readonly Regex tagged = new Regex(@"^(?:tags?|keywords?|labels?|标签|关键[词字]|话题|分类标签)$", RegexOptions.IgnoreCase); static readonly char[] apart2 = { ' ', ',', '，', '、', ';', '；', '|', '/', '#' };
        /// <summary>Among tags a word is a whole one: life is not in lifestyle. Null when no row has it as such.</summary>
        static string Word(DataTable t, DataColumn c, string word)
        {
            if (word.Length == 0) return null; var cells = t.Rows.Cast<DataRow>().Select(r => r[c] as string ?? "").ToList(); if (!cells.Any(x => x.Split(apart2).Any(y => string.Equals(y.Trim(), word, StringComparison.OrdinalIgnoreCase)))) return null;
            string n = "[" + c.ColumnName + "]", w = Regex.Replace(word, @"[\[\]%*]", "[$0]").Replace("'", "''"); var used = apart2.Where(s => cells.Any(x => x.IndexOf(s) >= 0)).Select(s => s == '*' ? "[*]" : s.ToString()).ToList();
            return "(" + string.Join(" OR ", new[] { n + " LIKE '" + w + "'" }.Concat(used.Select(s => n + " LIKE '" + w + s + "%'")).Concat(used.Select(s => n + " LIKE '%" + s + w + "'")).Concat(used.SelectMany(s => used.Select(e => n + " LIKE '%" + s + w + e + "%'")))) + ")";
        }

        /// <summary>A column in a condition may be named by a part of its name.</summary>
        static string Full(DataTable t, string w)
        {
            return Regex.Replace(w, @"(^\s*|\(\s*|\bAND\s+|\bOR\s+|\bNOT\s+)([^\s\[\]'()<>=!][^\[\]'()<>=!]*?)\s*(?=(?:不包含|包含|contains\b|like\b|<>|>=|<=|=|>|<))", m =>
            {
                string name = m.Groups[2].Value.Trim(); if (t.Columns.Contains(name)) return m.Value; string real = Named(t, name);
                if (real == null && guessing)       // 国家 = Iceland, written before the table was seen, and its column is called 名称: the value itself says which column is meant
                {
                    var rest = Regex.Match(w.Substring(m.Index + m.Length), @"^\s*=\s*(?:'([^']+)'|([^'()\[\]<>=]+?))\s*(?=$|\)|\b(?:AND|OR)\b)", RegexOptions.IgnoreCase); string value = (rest.Groups[1].Success ? rest.Groups[1].Value : rest.Groups[2].Value).Trim();
                    var at = value.Length == 0 ? new List<DataColumn>() : t.Columns.Cast<DataColumn>().Where(c => Own(c.ColumnName) && c.DataType == typeof(string) && t.Rows.Cast<DataRow>().Any(r => string.Equals((r[c] as string ?? "").Trim(), value, StringComparison.OrdinalIgnoreCase))).ToList(); if (at.Count == 1) { real = at[0].ColumnName; guessed = "没有「" + name + "」这一列，「" + value + "」在「" + real + "」这一列，按它算的"; }
                }
                return real == null ? m.Value : m.Groups[1].Value + "[" + real + "] ";
            }, RegexOptions.IgnoreCase);
        }

        /// <summary>Turns a condition as people write it into one that DataTable understands.</summary>
        static readonly Regex named = new Regex(@"\G\s*($|[<>=!)+\-*/%,]|不包含|包含|(?:and|or|like|contains|in|is|between)\b)", RegexOptions.IgnoreCase);       // what may follow the name of a column. In 类别 = 交通费 the word 交通 is none
        static readonly string[][] told = { new[] { "大于等于|不小于|不少于|至少", ">=" }, new[] { "小于等于|不大于|不超过|至多|最多", "<=" }, new[] { "大于|超过|多于|晚于", ">" }, new[] { "小于|少于|不到|早于", "<" }, new[] { "等于", "=" } };

        Sheet only3;       // the table a question names itself. When the columns are not in it, another table that has them would give a wrong answer that looks right

        static readonly Regex line8 = new Regex(@"(?<![\w\[])(?:整|每一?|这一?|该)?(?:行|行内容|行文字|文本|文字|内容|全文|line|row|text|content|value|值)(?=\s*(?:<>|>=|<=|=|<|>|不包含|包含|contains\b|(?:not\s+)?(?:like|in)\b))", RegexOptions.IgnoreCase);
        /// <summary>行 != '删除这一行', of a text that is a table of one column: the lines themselves are meant, whatever that column is called.</summary>
        static string Line8(DataTable t, string w)
        {
            var own = t.Columns.Cast<DataColumn>().Select(c => c.ColumnName).Where(Own).ToList(); if (own.Count != 1) return w; return Regex.Replace(w, "'[^']*'|[^']+", m => m.Value[0] == '\'' ? m.Value : line8.Replace(m.Value, x => string.Equals(x.Value, own[0], StringComparison.OrdinalIgnoreCase) ? x.Value : "[" + own[0] + "]"));
        }

        static string Where(DataTable t, string w)
        {
            w = Regex.Replace(Regex.Replace(w, "[「」“”‘’\"]", "'"), "'[^']*'|[^']+", m =>       // what stands in quotes is left as it is
            {
                if (m.Value[0] == '\'') return m.Value; string x = m.Value.Replace("！=", "<>").Replace("!=", "<>").Replace("≠", "<>").Replace("==", "=").Replace("＝", "=").Replace("≥", ">=").Replace("≤", "<=").Replace("＞", ">").Replace("＜", "<"); foreach (var say in told) x = Regex.Replace(x, "(?:" + say[0] + @")\s*(?=$|\d)", say[1] + " "); return Regex.Replace(Regex.Replace(x, @"\s*(&&|并且|而且|且)\s*", " AND "), @"\s*(\|\||或者|或)\s*", " OR ");
            }); w = Full(t, w); w = Line8(t, w);
            var names = t.Columns.Cast<DataColumn>().Select(c => c.ColumnName).Where(Own).OrderByDescending(n => n.Length).ToList(); var o = new StringBuilder();
            for (int i = 0; i < w.Length; )
            {
                if (w[i] == '\'') { int e = w.IndexOf('\'', i + 1); if (e < 0) e = w.Length - 1; o.Append(w, i, e - i + 1); i = e + 1; continue; }
                if (w[i] == '[') { int e = w.IndexOf(']', i); if (e < 0) e = w.Length - 1; o.Append(w, i, e - i + 1); i = e + 1; continue; }
                var hit = names.FirstOrDefault(n => string.Compare(w, i, n, 0, n.Length, StringComparison.OrdinalIgnoreCase) == 0); if (hit != null && named.Match(w, i + hit.Length).Success) { o.Append('[').Append(hit).Append(']'); i += hit.Length; continue; } o.Append(w[i++]);
            }
            w = Regex.Replace(o.ToString(), @"\[([^\]]+)\]\s*(不包含|包含|contains\b)\s*(?:'([^']*)'|([^\s')]+))", m =>
            {
                var c = t.Columns[m.Groups[1].Value]; if (c != null && c.DataType == typeof(string) && tagged.IsMatch(c.ColumnName)) { string one2 = Word(t, c, (m.Groups[3].Success ? m.Groups[3].Value : m.Groups[4].Value).Trim()); if (one2 != null) return (m.Groups[2].Value == "不包含" ? "NOT " : "") + one2; } string word = Regex.Replace(m.Groups[3].Success ? m.Groups[3].Value : m.Groups[4].Value, @"[\[\]%*]", "[$0]"), of = c != null && c.DataType == typeof(decimal) ? "CONVERT([" + c.ColumnName + "], 'System.String')" : "[" + m.Groups[1].Value + "]"; return (m.Groups[2].Value == "不包含" ? "NOT " : "") + of + " LIKE '%" + word + "%'";
            }, RegexOptions.IgnoreCase);
            w = Regex.Replace(w, @"(\[[^\]]+\])\s*BETWEEN\s+('[^']*'|\S+)\s+AND\s+('[^']*'|[^\s)]+)", "($1 >= $2 AND $1 <= $3)", RegexOptions.IgnoreCase);
            return Regex.Replace(w, @"\[([^\]]+)\]\s*(<>|>=|<=|=|>|<)\s*(?:'([^']*)'|((?:(?!\s+(?:AND|OR|NOT)\b)[^'()\[\]<>=*])+)(?!\s*[\[(]))", m => { var c = t.Columns[m.Groups[1].Value]; bool said = m.Groups[3].Success; string other3 = said || c == null ? null : Other3(t, c, m.Groups[2].Value, m.Groups[4].Value.Trim()); if (other3 != null) return other3 + Regex.Match(m.Groups[4].Value, @"\s*$").Value; return c == null ? m.Value : Term(t, c, m.Groups[2].Value, (said ? m.Groups[3].Value : m.Groups[4].Value).Trim()) + (said ? "" : Regex.Match(m.Groups[4].Value, @"\s*$").Value); }, RegexOptions.IgnoreCase);
        }

        /// <summary>预订人 <> 预订人2, and the second column is called 预订预订人2: a word without quotes that stands in no row, but at the end of one heading, is that column. A word that is neither is said, because "is not X" is then true for every row.</summary>
        static string Other3(DataTable t, DataColumn c, string op, string with)
        {
            if (c.DataType != typeof(string) || with.Length < 2 || Regex.IsMatch(with, @"^[\d\s.,:：/\-+%]+$") || t.Rows.Cast<DataRow>().Any(r => string.Equals((r[c] as string ?? "").Trim(), with, StringComparison.OrdinalIgnoreCase))) return null;
            var ends = t.Columns.Cast<DataColumn>().Where(x => x != c && x.DataType == typeof(string) && Own(x.ColumnName) && x.ColumnName.EndsWith(with, StringComparison.OrdinalIgnoreCase)).ToList();
            if (ends.Count == 1) return "[" + c.ColumnName + "] " + op + " [" + ends[0].ColumnName + "]"; if (op == "<>" && !blank.IsMatch(with) && t.Rows.Count > 0 && !tagged.IsMatch(c.ColumnName)) guessed = "没有哪一行的「" + c.ColumnName + "」是「" + with + "」，也没有这样的列，所以每一行都算在内"; return null;
        }

        /// <summary>One comparison, made with what the column holds. What cannot be compared by size is refused: a wrong answer would look just like a right one.</summary>
        static string Term(DataTable t, DataColumn c, string op, string with)
        {
            string name = "[" + c.ColumnName + "]", plain = "'" + with.Replace("'", "''") + "'", when = c.ExtendedProperties["when"] as string; bool same = op == "=" || op == "<>"; decimal v, to; string gap, unit;
            if (with.Length == 0 || c.DataType == typeof(decimal) && same && blank.IsMatch(with)) return c.DataType == typeof(decimal) ? name + (op == "=" ? " IS NULL" : " IS NOT NULL") : name + " " + op + " " + plain;
            if (when != null)
            {
                string form, own = (string)c.ExtendedProperties["form"]; if (!Moment(with, out v, out to, out form) || form != own) { if (same) return name + " " + op + " " + plain; throw new Miss("「" + c.ColumnName + "」里是" + own + "，要和一样写法的比，比如 " + c.ColumnName + " " + op + " '" + t.Rows.Cast<DataRow>().Select(r => r[c].ToString()).First(x => x.Length > 0 && !blank.IsMatch(x)) + "'"); }
                Func<decimal, string> f = x => x.ToString(CultureInfo.InvariantCulture); when = "[" + when + "]"; return op == "=" ? "(" + when + " >= " + f(v) + " AND " + when + " <= " + f(to) + ")" : op == "<>" ? "(" + when + " < " + f(v) + " OR " + when + " > " + f(to) + ")" : when + " " + op + " " + f(op == ">" || op == "<=" ? to : v);
            }
            if (c.DataType == typeof(decimal))
            {
                var own = c.ExtendedProperties["unit"] as string; int kind = own == null ? 0 : (int)c.ExtendedProperties["kind"], k; if (!Number(with, out v) && !Measure(with, out v, out gap, out unit)) throw new Miss("「" + c.ColumnName + "」里是数字，不能和「" + with + "」比"); if (!Measure(with, out to, out gap, out unit)) unit = "";
                decimal by = Scale(unit, out k); if (own == null) v *= k == 2 ? by : 1m; else if (unit.Length == 0) { if (kind == 1 && own.Length == 0) throw new Miss("「" + c.ColumnName + "」里的单位不一样，条件要写明单位，比如 " + c.ColumnName + " " + op + " " + with + " MB"); if (kind != 3) v *= Scale(own, out k); }
                else if (kind == 3 ? !string.Equals(unit, own, StringComparison.OrdinalIgnoreCase) : k != kind) throw new Miss("「" + c.ColumnName + "」的单位是「" + (own.Length > 0 ? own : kind == 1 ? "KB、MB" : "万") + "」，和「" + with + "」比不了"); else v *= kind == 3 ? 1m : by; return name + " " + op + " " + v.ToString(CultureInfo.InvariantCulture);
            }
            if (!same) throw new Miss(Mixed(t, c, "比不了大小")); string tag1 = tagged.IsMatch(c.ColumnName) ? Word(t, c, with) : null; if (tag1 != null) return (op == "<>" ? "NOT " : "") + tag1;       /* 标签 = life: life is one of its tags */
            return name + " " + op + " " + plain;
        }

        /// <summary>Why a column cannot be compared or added, with some of what stands in it.</summary>
        static string Mixed(DataTable t, DataColumn c, string so)
        {
            decimal v; var odd = t.Rows.Cast<DataRow>().Select(r => r[c].ToString()).Where(x => x.Length > 0 && !blank.IsMatch(x)).Distinct().Take(4000).ToList(); var bad = odd.Where(x => !Number(x, out v)).ToList(); return "「" + c.ColumnName + "」这一列" + so + "，里面有「" + string.Join("」、「", (bad.Count > 0 ? bad : odd).Take(3)) + "」这样的写法";
        }

        static string Show(decimal v) { return v.ToString("0.########", CultureInfo.InvariantCulture); }

        static readonly Regex tests = new Regex(@"不包含|包含|<>|!=|！=|≠|>=|<=|≥|≤|=|＝|>|<|\S\s+(contains|like)\s+\S|\bbetween\b.+\band\b|\bin\s*\(|\bis\s+(not\s+)?null\b|(大于|小于|等于|超过|多于|少于|不到|至少|至多|最多|早于|晚于|不超过|不少于)\s*['「\d]", RegexOptions.IgnoreCase);

        /// <summary>sum 金额 where 类别='交通' · max 金额 where … · count where … · count 词 · rows where … sort 金额 desc · compare</summary>
        public string Ask(string query)
        {
            just = Doubt = false; var part = chosen; var of = chosenOf; string name = chosenAs; if (part != null && overall.IsMatch(query)) return One(overall.Replace(query, ""));
            if (part == null || query.IndexOf('{') >= 0 || !chains.IsMatch(query) || Regex.IsMatch(query, @"\bwhere\b|包含", RegexOptions.IgnoreCase) || all.LastOrDefault(x => !x.Grouped) != of) return One(query);
            Func<bool, string> ask = some => { if (some) all.Add(part); try { return One(query); } finally { all.Remove(part); } };
            bool first = name == null; string other = null; try { ask(!first); other = Got[""]; } catch (Miss) { } chosen = part; chosenOf = of; chosenAs = name; just = false;       // a name of its own is the way to say which rows are meant. Without one it is the rows picked just before
            string said = ask(first); if (first && chosen == null) { chosen = part; chosenOf = of; chosenAs = null; } bool clear6 = !first && whole7 == of && part7 == part; if (clear6 || !first && of.Head.Any(h => h.Length > 1 && query.Contains(h) && !part.Head.Contains(h))) { whole7 = of; part7 = part; }       /* it asked for a column that only the whole table has: so the next one is about the whole table too */ if (clear6 || other == Got[""]) return said; Doubt = true; string brief = other == null ? null : Regex.Replace(other, "[⏎]", "；"); if (brief != null && brief.Length > 80) brief = brief.Substring(0, 80) + "……";
            return said.TrimEnd('。') + (first ? "。注意：只算了上一步挑出的 " + part.Rows.Count + " 行" + (brief == null ? "" : "；整张表 " + of.Rows.Count + " 行算出来是 " + brief) + "。要整张表的就在后面加 from 全部" : "。注意：整张表 " + of.Rows.Count + " 行都算了" + (brief == null ? "" : "；只算 {" + name + "} 那 " + part.Rows.Count + " 行是 " + brief) + "，要它就在后面加 from {" + name + "}");
        }

        /// <summary>For the tests: the next question has nothing to do with the one before.</summary>
        public void Afresh() { chosen = null; }

        Sheet whole7, part7; Sheet chosen, chosenOf; string chosenAs; bool just;       // the rows a question picked last, the table they are from, and the name they were given
        /// <summary>The last answer could have meant two things, and they come out differently. It says so: somebody should look.</summary>
        public bool Doubt;
        static readonly Regex overall = new Regex(@"\s+(?:from|in|在|从|对)?\s*(?:全部|所有|整张表|整个表|全表|整份)(?:的?(?:行|数据|记录))?(?:里面?|中)?\s*$", RegexOptions.IgnoreCase),
            chains = new Regex(@"^\s*(?:(?:sum|avg|average|mean|max|min|count|sort|group|order\s+by|(?:rows|list|select)\s+(?:sort|order\s+by))\b|计数|求和|统计|汇总|合计|平均|最大|最小|排序|按|每|各)", RegexOptions.IgnoreCase);

        /// <summary>类别 = Travel on a page that shows nothing but that kind, and has no column for it: every row on it fits.</summary>
        static string Already(DataTable t, string w, string from)
        {
            return Regex.Replace(w, @"(?<=^\s*|\bAND\s+)([^\s\[\]'()<>=!]+)\s*=\s*'?([^'()\[\]<>=]+?)'?\s*(?=$|\bAND\b)", m =>
            {
                string name = m.Groups[1].Value, value = m.Groups[2].Value.Trim(); if (value.Length < 2 || Named(t, name) != null || from.IndexOf(value, StringComparison.OrdinalIgnoreCase) < 0 || t.Rows.Cast<DataRow>().Any(r => t.Columns.Cast<DataColumn>().Any(c => string.Equals((r[c] as string ?? "").Trim(), value, StringComparison.OrdinalIgnoreCase)))) return m.Value;
                guessed = "没有「" + name + "」这一列，这一页本来就是「" + value + "」的，每一行都算在内"; return "\u0001 ";
            }, RegexOptions.IgnoreCase).Replace("\u0001 AND ", "").Replace("\u0001 and ", "").Replace(" AND \u0001 ", "").Replace(" and \u0001 ", "").Replace("\u0001 ", "").Trim();
        }

        static bool guessing; static string guessed;       // a column that was named wrongly, and what was taken instead
        string One(string query)
        {
            if (first7) { string own7 = Query6(query); if (own7 != null) return own7; } guessing = true; guessed = priced = null; bared.Clear(); var apart1 = Logged(query); if (apart1 != null) all.Add(apart1); string said; try { said = Reckon(query); } finally { if (apart1 != null) all.Remove(apart1); } if (priced != null) guessed = guessed == null ? priced : guessed + "；" + priced; string only2 = null; if (bared.Count > 0 && !plainly && Got.TryGetValue("", out only2) && only2 != null && only2.IndexOf('⏎') < 0) { string n1 = Figure(only2); if (n1 != only2) { Got[""] = n1; Recall(n1); said = said.TrimEnd('。') + "。只要数字：{结果} 是 " + n1; } } return guessed == null ? said : said.TrimEnd('。') + "。注意：" + guessed;
        }

        /// <summary>rows {甲} distinct keep first: the same as unique {甲}. The first of equal lines is the one that always stays.</summary>
        static readonly Regex doubled = new Regex(@"^(?:(?:rows|list|select|lines)\s+)?(?<of>(?:(?:from|in|of)\s+)?\{[^{}]{1,30}\})?\s*(?:where\s+)?(?:distinct|unique|dedup\w*|去重|去掉重复的?行?|不重复的?行?)(?<rest>[^，,]*?)\s*(?:[，,]?\s*(?:keep(?:ing)?[\s=]*(?:the\s+)?first\w*|keep[\s=]*order|first|保留(?:第一|首)[次个行]?(?:出现)?(?:的(?:那(?:一)?(?:次|行|个))?)?|保持(?:原来的?)?顺序))*$", RegexOptions.IgnoreCase);

        /// <summary>rows add 总分 = 语文+数学+英语 sort 总分 desc limit 1: a column first, then the rows.</summary>
        static readonly Regex plus = new Regex(@"^(?:rows|list|select)\s*,?\s*(?:add|with|加上?(?:一列)?|新增)\s+(?<name>[^\s=]{1,20})\s*(?:=|＝)\s*(?<f>[^=<>]+?)(?<rest>\s*[,，]?\s*\b(?:where|sort|order|limit|top)\b.*|\s+(?:取|只取|按|排序).*)?$", RegexOptions.IgnoreCase), byline = new Regex(@"^((?:replace|替换)\s+(?:(?:在|从|对|in)?\s*\{[^{}]{1,30}\}\s*(?:中的?|里的?)?\s*)?)(?:每一?行|逐行|按行|each\s+line)(?:的|中|里|：|:)?\s*(?=\S)", RegexOptions.IgnoreCase);

        string Plus(Match m) { string did = Reckon("add " + m.Groups["name"].Value.Trim() + " = " + m.Groups["f"].Value.Trim()), then = m.Groups["rest"].Value.Trim(' ', ',', '，'); return then.Length == 0 ? did : did.TrimEnd('。') + "。" + Reckon("rows " + then); }

        string Reckon(string query)
        {
            query = byline.Replace(Regex.Replace(query.Trim(), @"^(?:replace|替换|把|将|对)\s*(\{[^{}]{1,30}\})\s*(?:里面?的?)?\s*(?:去重|去掉重复|去除重复|删除重复|unique|distinct|dedup\w*)(?:的?(?:行|项|值))?$", "unique $1", RegexOptions.IgnoreCase), "$1"); query = Regex.Replace(query, @"^(rows|list|select)\s+(\{[^{}]{1,24}\})\s+(?=(?:add|with|where|sort|order|加|新增)\b)", "$2 $1 ", RegexOptions.IgnoreCase);       // rows {甲} add …: which table comes first
            if (all.Count == 0 && Text.Length == 0) throw new Miss("还没有读过表格或名单，先用 read 读"); query = Regex.Replace(query.Trim(), @"^(按行)?(去重|去掉重复)\S*", "unique "); var once = doubled.Match(query); if (once.Success) query = "unique " + (once.Groups["of"].Value.Trim() + " " + once.Groups["rest"].Value.Trim()).Trim(); if (Regex.IsMatch(query, @"^(sort|order\s+by)\b", RegexOptions.IgnoreCase)) query = "rows " + query;
            var m = lined.Match(query); if (m.Success) return Numbered(m.Groups["of"].Value, m.Groups["how"].Value, m.Groups["by"].Success ? m.Groups["by"].Value : null); m = Regex.Match(query, @"^(?:merge|union|concat|append|合并|合起来|合成一张|合在一起|拼起来)(?![\w=])\s*(.*)$", RegexOptions.IgnoreCase | RegexOptions.Singleline); if (m.Success) return Merge(m.Groups[1].Value); m = swap.Match(query); if (m.Success) return Swap(m); m = kinds1.Match(query); if (m.Success) return Kinds(m.Groups["of"].Value.Trim(), m.Groups["by"].Value.Trim(' ', '「', '」', '[', ']', '`')); plainly = false; meant = null; only3 = null; query = Priced(From(Of(Tidy(query)))); m = plus.Match(query); if (m.Success) return Plus(m); Labels(query); m = adding.Match(query); if (m.Success) return Added(m.Groups["name"].Value.Trim(), m.Groups["sum"].Value.Trim(), m.Groups["sort"].Value.Trim(), only3);
            var extra = Formula(ref query); if (extra != null) { all.Add(extra); try { return Reckon(query); } finally { all.Remove(extra); } }       // 单价*数量 is no column. Taking the nearest name for it gave the sum of the prices
            m = Regex.Match(query, @"^(?!(?:rows|list|select|sum|avg|average|max|min|count|compare|diff|unique|distinct|add)\b)(?<x>[^\s'=<>]+)\s+(?<how>sum|avg|average|max|min|count)(?<more>(?:\s+(?:by|where|sort)\b.*)?)$", RegexOptions.IgnoreCase); if (m.Success) query = m.Groups["how"].Value + " " + m.Groups["x"].Value + m.Groups["more"].Value;       // 金额 sum by 类别
            m = Regex.Match(query, @"^(?<how>max|min)\s+(?<x>\S+?(?:次数|人数|个数|数量|条数|行数))\s+(?<by>by\s+\S+)$", RegexOptions.IgnoreCase); if (m.Success && !all.Any(x => !x.Grouped && x.Head.Any(h => string.Equals(h, m.Groups["x"].Value, StringComparison.OrdinalIgnoreCase)))) query = "count " + m.Groups["x"].Value + " " + m.Groups["by"].Value + (m.Groups["how"].Value.ToLowerInvariant() == "max" ? " sort desc" : " sort asc") + " limit 1";       // who has the most of what has to be counted first
            int most = 0; bool tail = false, soft = false; string cols = null; if (Regex.IsMatch(query, @"^(rows|list|select)\b", RegexOptions.IgnoreCase)) for (int turn = 0; turn < 2; turn++)
            {
                var few = fewer.Match(query); if (most == 0 && few.Success && few.Index > 3 && !Inside(query, few.Index)) { most = Amount(few.Groups["n"].Value); tail = few.Groups["last"].Success; query = query.Substring(0, few.Index).TrimEnd(); }
                few = only1.Match(query); if (cols == null && few.Success && !Inside(query, few.Index)) { cols = few.Groups["cols"].Value.Trim(); query = query.Substring(0, few.Index).TrimEnd(); }
                few = only2.Match(query); if (cols == null && few.Success && !Inside(query, few.Index)) { cols = few.Groups["cols"].Value.Trim(); soft = true; query = query.Substring(0, few.Index).TrimEnd(); }
            }
            m = Regex.Match(query, @"^(?:rows|list|select)\s+where\s+[「""'\[]?(?<x>[^\s'=<>「」""\[\]]{1,30})[」""'\]]?$", RegexOptions.IgnoreCase); if (!m.Success) m = Regex.Match(query, @"^(?:rows|list|select)\s+where\s+[「""'\[]?(?<c>列名?|字段名?|项目?|名称|标签|属性|键|column|field|key|label|name)[」""'\]]?\s*(?:==?|是|为)\s*[「""']?(?<x>[^'=<>「」""\[\]]{1,40}?)[」""']?$", RegexOptions.IgnoreCase); var two = m.Success ? all.LastOrDefault(x => !x.List && !x.Grouped) : null; if (two != null && two.Head.Length == 2 && two.There == 0 && !two.Head.Any(h1 => string.Equals(h1.Trim(), m.Groups["c"].Value, StringComparison.OrdinalIgnoreCase)))       // UPC | b4fd5943413e089a: names on the left, values on the right, and no heading above them
            {
                var lines2 = new[] { two.Top ?? two.Head }.Concat(two.Rows).Where(r => string.Equals(Clean(r[0]), Clean(m.Groups["x"].Value), StringComparison.OrdinalIgnoreCase)).ToList(); if (lines2.Count == 1 && lines2[0][1].Trim().Length > 0) { Keep(lines2[0][1].Trim()); return "「" + lines2[0][0].Trim() + "」是「" + lines2[0][1].Trim() + "」。写出来就是 type {结果}"; }
            }
            string each = Groups(query); if (each != null) return each; if (Regex.IsMatch(query, @"^(rows|list|select|unique|distinct)\b|^count\s+where\b", RegexOptions.IgnoreCase)) Lines(); m = Regex.Match(query, @"^(sum|avg|average|max|min|count|rows|list|select|compare|diff|unique|distinct)\b\s*(.*)$", RegexOptions.IgnoreCase | RegexOptions.Singleline); if (!m.Success) throw new Miss("data 后面写 sum、avg、max、min、count、rows、sort、unique（去掉重复）、compare，或 replace 旧的 => 新的");
            string what = m.Groups[1].Value.ToLowerInvariant(), rest = m.Groups[2].Value.Trim(); if (what == "compare" || what == "diff") return Compare(rest); if (what == "unique" || what == "distinct") return Once(rest); bool pick = what == "rows" || what == "list" || what == "select", work = !pick && what != "count";
            string where = "", sort = ""; var k = Regex.Match(rest, @"\b(sort|order\s+by)\b\s*(.+)$", RegexOptions.IgnoreCase); if (k.Success) { sort = k.Groups[2].Value.Trim(); rest = rest.Substring(0, k.Index).Trim(); } k = Regex.Match(rest, @"\bwhere\b\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.Singleline); if (k.Success) { where = k.Groups[1].Value.Trim(); rest = rest.Substring(0, k.Index).Trim(); }
            else if (tests.IsMatch(rest)) { k = work ? Regex.Match(rest, @"^(\S+)\s+(.+)$", RegexOptions.Singleline) : Match.Empty; if (work && !k.Success) throw new Miss("条件前面要写 where，比如 data sum 金额 where 类别='交通'"); where = work ? k.Groups[2].Value : rest; rest = work ? k.Groups[1].Value : ""; }        // the word "where" left out
            k = Regex.Match(where, @"^\{\s*([^{}]{1,24}?)\s*\}"); if (k.Success) { string of1 = k.Groups[1].Value; var named1 = Fetch(of1); if (named1 != null) { all.Remove(named1); all.Add(named1); only3 = named1; } else if (Held(of1) != null) { About(of1); Lines(); } }
            var said = pick || what == "count" ? Says(where) : null; if (said != null) where = "";
            if (pick) rest = Regex.Replace(rest, @"\bfrom\b.*$|^\*$", "", RegexOptions.IgnoreCase).Trim(); if (Regex.IsMatch(rest, @"^(\*|全部|所有)?\s*的?(行|行数|条|条数|记录|记录数|rows?|lines?|数量|总数|全部|所有)?$", RegexOptions.IgnoreCase) && !all.Any(x => !x.List && x.Head.Contains(rest))) rest = "";
            // The last one that has the columns in question; without any, simply the last one that was read.
            bool whole = work && (what == "sum" || what.StartsWith("av", StringComparison.Ordinal)) || what == "count"; Func<Sheet, bool> fits = x => { if (whole && x.Grouped) return false; var e = Table(x); if (work && Named(e, rest) == null) return false; if (where.Length == 0) return true; try { e.Clone().Select(Where(e, where)); return true; } catch (Miss) { return true; } catch (InvalidExpressionException) { return false; } };
            if (what == "count" && rest.Length > 0 && where.Length == 0 && said == null && !all.Any(x => x.Head.Contains(rest, StringComparer.OrdinalIgnoreCase))) return Times(rest); if (all.Count == 0) throw new Miss("读到的是一篇文字，不是表格，只能用 data count 词 来数");
            Func<bool, Sheet> best = by => { guessing = by; return all.AsEnumerable().Reverse().FirstOrDefault(x => !x.List && fits(x)); };
            var s = only3 != null && all.Contains(only3) ? only3 : (work || where.Length > 0 ? best(false) ?? best(true) ?? all.AsEnumerable().Reverse().FirstOrDefault(fits) : whole ? all.LastOrDefault(x => !x.Grouped) : null) ?? all.Last(); if (s.There > 0 && !s.Part && what == "count" && where.Length == 0 && rest.Length == 0 && said == null) { Keep(s.There.ToString(CultureInfo.InvariantCulture)); return s.There + " 行（列表自己报的总数）"; }
            if (pick && cols != null && where.Length == 0 && meant == null && (s.List || Heads(Table(s), cols) == null)) { guessing = false; s = all.AsEnumerable().Reverse().FirstOrDefault(x => !x.List && !x.Grouped && Heads(Table(x), cols) != null) ?? s; }       /* the text read last is no table: the columns are those of the table before it */
            guessing = true; guessed = null; if (s.There != 0 && !pick) throw new Miss(Size(s) + "，这样算出来不对。先用窗口里的筛选或搜索把范围缩小，再 read"); var t = Table(s); string columns = "。列有：" + string.Join("、", s.Head); DataRow[] rows; if (where.Length > 0 && s.From.Length > 0) where = Already(t, where, s.From); string filter = where.Length == 0 ? "" : Where(t, where), only = "", odd = "";
            try { try { t.CaseSensitive = true; rows = t.Select(filter, "[" + Nr + "]"); } finally { t.CaseSensitive = false; } if (filter.Length > 0) { var loose = t.Select(filter, "[" + Nr + "]"); if (rows.Length == 0) rows = loose; else if (loose.Length != rows.Length) odd = "；不分大小写的话是 " + loose.Length + " 行"; } } catch (EvaluateException e) { throw new Miss("条件看不懂：" + where + "（" + e.Message + "）" + columns); } catch (SyntaxErrorException e) { throw new Miss("条件看不懂：" + where + "（" + e.Message + "）" + columns); }
            if (said != null) { Func<StringComparison, DataRow[]> fit = how => rows.Where(r => said(string.Join(" ", s.Rows[(int)r[Nr]]), how)).ToArray(); var close = fit(StringComparison.Ordinal); var wide = fit(StringComparison.OrdinalIgnoreCase); if (close.Length > 0 && close.Length != wide.Length) odd = "；不分大小写的话是 " + wide.Length + " 行"; rows = close.Length > 0 ? close : wide; only = "符合条件的"; }
            var view = !pick ? null : cols != null ? Heads(t, cols) : rest.Length > 0 ? Heads(t, rest) : null; string lack = null; if (cols != null && view == null) { if (!soft) throw new Miss("没有「" + cols + "」这一列" + columns); lack = "没有叫「" + cols + "」的列，给的是整行"; Doubt = true; cols = null; if (guessed == null) guessed = lack; else guessed += "；" + lack; }
            if (view != null && cols == null && view.Count == 1 && !s.Head.Any(h => string.Equals(h, rest.Trim('「', '」', '"', '\'', '[', ']'), StringComparison.OrdinalIgnoreCase)) && rows.Any(r => s.Rows[(int)r[Nr]].Any(x => x.IndexOf(rest, StringComparison.OrdinalIgnoreCase) >= 0))) view = null;       // a word that stands in the rows, not the name of a column
            if (pick && rest.Length > 0 && view == null) { if (where.Length > 0) throw new Miss("看不懂「" + rest + "」" + columns); string word = rest.Trim('「', '」', '"', '“', '”', '\''); var wide = rows.Where(r => s.Rows[(int)r[Nr]].Any(x => x.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)).ToArray(); rows = wide.Where(r => s.Rows[(int)r[Nr]].Any(x => x.IndexOf(word, StringComparison.Ordinal) >= 0)).ToArray(); if (rows.Length == 0) rows = wide; only = "有「" + word + "」的"; if (wide.Length > rows.Length) odd = "；另有 " + (wide.Length - rows.Length) + " 行只是大小写不同，没有算"; }
            string of = "（在" + (s.Grouped ? "上一步分好类的 " : " ") + s.Rows.Count + " 行里" + (where.Length > 0 ? "，符合条件的 " + rows.Length + " 行" : "") + Strange(s) + "）" + (rows.Length == 0 && where.Length > 0 ? Has(s, filter) : "") + (pick ? "" : odd); Func<DataRow, string> full = r => string.Join(" | ", s.Rows[(int)r[Nr]]);
            if (what == "count" && rows.Length > 0 && (int)rows[0][Nr] == 0 && Crown9(s)) { rows = rows.Skip(1).ToArray(); of = "（第一行「" + s.Rows[0][0].Trim() + "」是标题，没算在内）"; }
            if (what == "count") { if (rest.Length > 0) { int at = Array.FindIndex(s.Head, x => string.Equals(x, rest, StringComparison.OrdinalIgnoreCase)); rows = rows.Where(r => s.Rows[(int)r[Nr]][at].Length > 0).ToArray(); only = "「" + rest + "」有内容的 "; } Keep(rows.Length.ToString(CultureInfo.InvariantCulture)); return only + rows.Length + " 行" + of; }
            if (pick)
            {
                if (sort.Length > 0) { bool down = Regex.IsMatch(sort, @"\bdesc\b|降序|从大到小|从高到低|从新到旧", RegexOptions.IgnoreCase); string by = Named(t, Regex.Replace(sort, @"\b(desc|asc)\b|降序|升序|从大到小|从小到大|从高到低|从低到高|从新到旧|从旧到新", "", RegexOptions.IgnoreCase)); if (by == null) throw new Miss("没有「" + sort + "」这一列" + columns); if (s.Head.Contains(by)) { s.Ranked = by; s.Fell = down; } var ver9 = Versions9(s, by); if (ver9 != null) { var none9 = rows.OrderBy(r => ver9[(int)r[Nr]] == null); rows = (down ? none9.ThenByDescending(r => ver9[(int)r[Nr]], StringComparer.Ordinal) : none9.ThenBy(r => ver9[(int)r[Nr]], StringComparer.Ordinal)).ToArray(); } else { by = Order(t, by, true); var keep = new HashSet<DataRow>(rows); rows = t.Select("", "[" + by + "] " + (down ? "DESC" : "ASC") + ", [" + Nr + "] ASC").Where(keep.Contains).OrderBy(r => r[by] is DBNull).ToArray(); } }
                int whole1 = rows.Length; if (most > 0 && rows.Length > most) rows = tail ? rows.Skip(rows.Length - most).ToArray() : rows.Take(most).ToArray(); if (rows.Length < whole1) odd += "；一共有 " + whole1 + " 行，只取了" + (tail ? "最后" : "前") + " " + rows.Length + " 行";
                sorted1 = null; if (sort.Length > 0 && rows.Length > 0 && rows.Length == s.Rows.Count && !s.Grouped) Arranged(s, rows.Select(r => s.Rows[(int)r[Nr]])); chosen = null; chosenAs = null; if (rows.Length > 0 && rows.Length < s.Rows.Count && !s.Grouped) { if (!s.Part) chosenOf = s; chosen = new Sheet { From = s.From, Head = s.Head, List = s.List, Cut = s.Cut, Top = s.Top, There = s.There, Part = true, Unnamed = s.Unnamed }; foreach (var r in rows) chosen.Rows.Add(s.Rows[(int)r[Nr]]); just = true; }
                if (view != null && rows.Length > 0)
                {
                    var part = new Sheet { From = s.From, Head = view.ToArray(), Cut = s.Cut, Joined = true, Unnamed = s.Unnamed && view[0] == s.Head[0] }; var at = view.Select(h => Array.IndexOf(s.Head, h)).ToList(); var figs = new HashSet<string>(bared.Select(x => Named(t, x)).Where(x => x != null)); foreach (var r in rows) part.Rows.Add(at.Select(i => figs.Contains(s.Head[i]) ? Figure(s.Rows[(int)r[Nr]][i]) : s.Rows[(int)r[Nr]][i]).ToArray()); char cut = s.Cut == '\0' ? ',' : s.Cut; bool table1 = view.Count > 1 && (Goal.Length == 0 || Regex.IsMatch(Goal, @"\.(csv|tsv)\b", RegexOptions.IgnoreCase)); /* 1,000 Places to See is one cell in a table, and needs its quotation marks there */ var lines = part.Rows.Select(r => string.Join(cut.ToString(), r.Select(x => table1 && (x.IndexOf(cut) >= 0 || x.IndexOf('"') >= 0) ? "\"" + x.Replace("\"", "\"\"") + "\"" : x))).ToList();
                    var tp = Table(part); Keep(part, tp, tp.Rows.Cast<DataRow>(), string.Join("⏎", lines)); plainly = true; return only + "共 " + rows.Length + " 行，只取「" + string.Join("」「", view) + "」：" + string.Join("；", lines.Take(15)) + (lines.Count > 15 ? "；……" : "") + odd + "。{结果} 是这 " + lines.Count + " 行，不带标题；{表格} 上面多一行标题";
                }
                if (rows.Length == 0) { var odd1 = Regex.Match(query, @"\{[^{}]*\}"); if (odd1.Success) throw new Miss("看不懂这一句：" + odd1.Value + " 不是算过的名字，或者写错了地方。写成 rows where 列 = 值，要去掉重复的行就写 unique " + odd1.Value); }       // not understood, and that is not the same as "there is none"
                Keep(s, t, rows, string.Join("；", rows.Select(full))); if (rows.Length > 1 && (s.List || s.Head.Length > 1)) Got[""] = written; /* several rows are never wanted as one line */ bool one1 = rows.Length == 1 && s.Head.Length > 1 && !s.List && s.Rows[(int)rows[0][Nr]].Count(x => x.Trim().Length > 0) > 1; if (one1) many = true; /* and one row is hardly ever wanted with bars between its cells */ if (rows.Length == 0) return "没有" + (only.Length > 0 ? only : "符合条件的") + "行" + of; return only + "共 " + rows.Length + " 行：" + string.Join("；", rows.Take(15).Select(full)) + (rows.Length > 15 ? "；……" : "") + (s.There != 0 ? "（" + Size(s) + "，别的行里可能还有）" : "") + odd + (one1 ? "。写其中一格要说明是哪一列，比如 {结果." + s.Head[s.Head.Length - 1] + "}；整行连同标题写成文件就 type {表格}" : "。要写成文件就 type {表格}");
            }
            string col = Named(t, rest); if (col == null) throw new Miss("没有「" + rest + "」这一列" + columns); bool add = what == "sum" || what.StartsWith("av", StringComparison.Ordinal); if (t.Columns[col].DataType != typeof(decimal) && add) throw new Miss(Mixed(t, t.Columns[col], "不全是数字，不能相加"));
            string key = add ? col : Order(t, col, false); var kept = rows.Where(r => !(r[key] is DBNull)).ToList(); if (kept.Count == 0) return "没有符合条件的行" + of; if (kept.Count < rows.Length) of += "，有 " + (rows.Length - kept.Count) + " 行的「" + col + "」是空的，没有算";
            if (add) { Keep(Show(what == "sum" ? kept.Sum(r => (decimal)r[col]) : Math.Round(kept.Average(r => (decimal)r[col]), 6), t.Columns[col])); return Got[""] + of; }
            var order = (what == "max" ? kept.OrderByDescending(r => (decimal)r[key]) : kept.OrderBy(r => (decimal)r[key])).ToList(); object top = order[0][key]; var same = order.TakeWhile(r => r[key].Equals(top)).ToList(); string own = s.Rows[(int)order[0][Nr]][t.Columns[col].Ordinal]; Keep(s, t, same, key == col && t.Columns[col].ExtendedProperties["unit"] == null && !own.Contains("%") ? Show((decimal)top) : own);
            return (what == "max" ? "最大的是 " : "最小的是 ") + string.Join("；", same.Take(5).Select(full)) + (same.Count > 1 ? "（" + same.Count + " 行并列）" : "") + of;
        }

        public string Exact = "";       // the text read last, with every empty line it has
        static readonly Regex swap = new Regex(@"^(?:(?:replace|replaceall|convert|reformat|format|替换|全部替换|转换|改写)\b\s*(?:把|将)?|把|将)\s*(.+?)\s*(?:=>|->|→|⇒|=＞|(?:都|全部|统一)?(?:改成|换成|改为|换为|替换成|替换为|写成|转成|转为|变成)|\bwith\b|\bto\b)\s*(.*)$", RegexOptions.IgnoreCase | RegexOptions.Singleline);

        /// <summary>data replace 2026/3/5 => 2026年3月5日, and the ways a model writes the same in its own words.</summary>
        string Swap(Match m)
        {
            string from = m.Groups[1].Value.Trim(), to = m.Groups[2].Value.Trim(), name = null, text = Exact; bool alike = false, gone8 = false; colOf = null; var k = Regex.Match(to, @"\s*[，,；;。]?\s*(?:并|再|然后)?(?:把)?(?:新的)?(?:结果|全文|内容|新内容|新的内容)?\s*(?:记?为|记?作|记成|记到|存为|存成|存到|存入|存回|保存为|保存到|写成|写回到?|写到|写入|放回|放进|放到|更新到?|叫做?|\bas\b|\binto\b|->|→|=>)\s*\{\s*([^{}]{1,24}?)\s*\}\s*$", RegexOptions.IgnoreCase); if (k.Success) { name = k.Groups[1].Value; to = to.Substring(0, k.Index).Trim(); }
            foreach (var part in new[] { @"^(?:在|对|从|\bin\b)?\s*\{\s*([^{}]{1,24}?)\s*\}\s*(?:里面?|之?中|内)?的?\s*[，,：:]?\s*(?=\S)", @"(?:(?<=\S)|^)\s*[，,（(]?\s*(?:在|对|从|用|\bin\b|\bon\b|\bfrom\b)\s*\{\s*([^{}]{1,24}?)\s*\}\s*(?:里面?|之?中|内|上)?\s*[)）。]?\s*$" })
            {
                bool first = part[0] == '^'; string at = first ? from : to; k = Regex.Match(at, part, RegexOptions.IgnoreCase); if (!k.Success || text.IndexOf(at, StringComparison.Ordinal) >= 0) continue;       // a letter to fill in may itself say {姓名}
                string of = k.Groups[1].Value; Dictionary<string, string> held; if (taken.TryGetValue(of, out held)) text = held[""].Replace('⏎', '\n'); else if (Columned(of)) text = string.Join("\n", colOf.Rows.Select(r => r[colAt])); else if (!Regex.IsMatch(of, "^(全文|正文|文本|文件|内容|text)$", RegexOptions.IgnoreCase)) throw new Miss("还没有取过「" + of + "」" + (taken.Count > 0 ? "，取过的有：" + string.Join("、", taken.Keys) : ""));
                if (first) from = from.Substring(k.Length); else { to = to.Substring(0, k.Index).Trim(); gone8 = to.Length == 0; }
            }
            if (!pattern.IsMatch(from) && Regex.IsMatch(from, @"\\r?\\?n|\\n")) { string lines = from.Replace("\\r\\n", "\n").Replace("\\n", "\n"); if (text.IndexOf(from, StringComparison.Ordinal) < 0) from = text.IndexOf(lines, StringComparison.Ordinal) >= 0 ? "「" + lines + "」" : lines.Trim('\n'); }       // the way a line break is written in a program
            if (pattern.IsMatch(from)) { string six = colOf == null ? null : Matched6(from, to, name); return six ?? Rewritten(from, to, text, name); }
            string own = text; if (Regex.Matches(from + "\n" + to, @"\{[^{}\n]{1,24}\}").Cast<Match>().Any(x => own.IndexOf(x.Value, StringComparison.Ordinal) < 0 && Goal.IndexOf(x.Value, StringComparison.Ordinal) < 0)) { string plain = taken.Count > 0 ? Fill(from + "\n=>\n" + to) : from + to; if (plain.Contains("⏎") || Regex.IsMatch(plain, @"\{[^{}\n]{1,24}\}")) throw new Miss("看不懂这一句，只写 data replace 旧的 => 新的，要起名就在最后加 为 {名}"); var two = Regex.Split(plain, "\n=>\n"); if (two.Length == 2) { from = two[0]; to = two[1]; } }
            k = Regex.Match(to, @"^(.+?)[\s，,；;。]+(?:并|再|然后|最后)?(?:写回|写到|写入|放回|存|保存|记|在|对|把|将|结果|整篇|全文|其他|其余|其它)[^\n]*$"); if (k.Success && Goal.Length > 0 && Goal.IndexOf(to, StringComparison.Ordinal) < 0 && Goal.IndexOf(k.Groups[1].Value, StringComparison.Ordinal) >= 0) to = k.Groups[1].Value;       // the rest is about the step, not part of the new words
            from = Regex.Replace(from, @"^(?:全文|文中|文件|文档|内容|里面|其中)(?:里面?|中)?的?\s*", ""); k = Regex.Match(from, @"^(?:所有|全部|每个|每一个)?的?\s*(?:像|形如|类似于?|例如|like)\s*"); if (k.Success) { alike = true; from = from.Substring(k.Length); } k = Regex.Match(from, @"(?<=[\d日」”""])\s*(?:这样|这种|那样|之类)?(?:写法|格式|样子)?的?(?:日期|时间|电话号码|电话|手机号码?|号码|金额|数字|写法|格式)$|(?<=.)(?:这样|这种|那样)(?:写法|格式|样子)?的?$"); if (k.Success) { alike = true; from = from.Substring(0, k.Index); }
            to = Regex.Replace(to, @"^像\s*(?=\S)|\s*(?:这样|这种|那样)(?:的)?(?:写法|格式|样子)?的?$|(?<=[\dYMDymd日])\s*(?:的)?(?:写法|格式|样子)$", ""); Func<string, string> bare = x => { x = x.Trim(); foreach (var q in new[] { "「」", "“”", "\"\"", "''", "‘’", "``" }) if (x.Length >= 2 && x[0] == q[0] && x[x.Length - 1] == q[1]) return x.Substring(1, x.Length - 2); return x; };
            if (gone8) to = "空"; if (to.Length == 0) throw new Miss("换成什么没有写。要删掉就写 data replace 「旧的」 => 「」"); from = bare(from); to = to == "空" ? "" : bare(to); if (to.Length == 0) from = Lined8(text, from); if (text.Length == 0) throw new Miss("还没有读过全文，先 read 全文"); List<string> done; string left, now = Recast.All(text, from, to, alike, out done, out left);
            if (colOf != null) { var cells = now.Split('\n'); if (cells.Length == colOf.Rows.Count) return Recolumn(cells, name, "换了 " + done.Count + " 处：" + string.Join("、", done.Distinct().Take(8)) + left); colOf = null; }
            Exact = now; string whole = now.Replace("\n", "⏎"); Keep(whole); if (name != null) Name(name, whole); return "换了 " + done.Count + " 处：" + string.Join("、", done.Distinct().Take(8)) + (done.Distinct().Count() > 8 ? " 等" : "") + left + "，其余和原文一字不差，空行也照原样。整篇新内容就是 {" + (name ?? "结果") + "}，写回去：key ctrl+a，再 type {" + (name ?? "结果") + "}";
        }

        /// <summary>Nothing is put in the place of a whole line: then the line goes, and does not stay behind as an empty one.</summary>
        string Lined8(string text, string from)
        {
            if (from.Length == 0 || from.IndexOf('\n') >= 0 || !Regex.IsMatch(Goal ?? "", "行|line", RegexOptions.IgnoreCase)) return from; int every = 0, whole = 0; for (int i = text.IndexOf(from, StringComparison.Ordinal); i >= 0; i = text.IndexOf(from, i + from.Length, StringComparison.Ordinal)) { every++; int z = i + from.Length; if ((i == 0 || text[i - 1] == '\n') && (z == text.Length || text[z] == '\n')) whole++; }
            if (every == 0 || every != whole) return from; if (text.Replace(from + "\n", "").IndexOf(from, StringComparison.Ordinal) < 0) return from + "\n"; return text.EndsWith("\n" + from, StringComparison.Ordinal) && every == 1 ? "\n" + from : from;
        }

        static readonly Regex pattern = new Regex(@"\\[dwsDWSb]|\[[^\]\s]*-[^\]\s]*\]|\(\.[*+]|\.\*");

        /// <summary>data replace (\d{4})/(\d+)/(\d+) => $1年$2月$3日</summary>
        string Rewritten(string from, string to, string text, string name)
        {
            var k = Regex.Match(from, @"^/(.+)/[gimu]*$"); if (k.Success) from = k.Groups[1].Value; Regex r; try { r = new Regex(Grammar.Bare(from), RegexOptions.Multiline, TimeSpan.FromSeconds(2)); } catch (ArgumentException e) { throw new Miss("这个写法不对：" + e.Message); }
            to = Regex.Replace(Grammar.Bare(to), @"\\(\d)", "$${$1}").Replace("⏎", "\n"); if (text.Length == 0) throw new Miss("还没有读过全文，先 read 全文"); var done = new List<string>(); string now; bool before = Regex.IsMatch(from, @"^\(?(?:\\d|\[0-9\])"), after = Regex.IsMatch(from, @"(?:\\d|\[0-9\])(?:[+*]|\{[\d,]+\})?\)?$"); int cut = 0;
            try { now = r.Replace(text, m => { if (before && m.Index > 0 && char.IsDigit(text[m.Index - 1]) || after && m.Index + m.Length < text.Length && char.IsDigit(text[m.Index + m.Length])) { cut++; return m.Value; } string with = m.Result(to); if (with != m.Value) done.Add(m.Value + " → " + with); return with; }); } catch (RegexMatchTimeoutException) { throw new Miss("这个写法太慢了，换简单一点的"); } if (done.Count == 0) throw new Miss("全文里没有对得上「" + from + "」的");
            Exact = now; string whole = now.Replace("\n", "⏎"); Keep(whole); if (name != null) Name(name, whole); name = name ?? "结果"; return "换了 " + done.Count + " 处：" + string.Join("、", done.Distinct().Take(8)) + (done.Distinct().Count() > 8 ? " 等" : "") + (cut > 0 ? "；有 " + cut + " 处是更长的数字的一部分，没有动" : "") + "，其余和原文一字不差，空行也照原样。整篇新内容就是 {" + name + "}，写回去：key ctrl+a，再 type {" + name + "}";
        }

        // ---- what a model adds to a question in its own words

        const string Take1 = @"(?:然后|再|并)?\s*(?:只)?(?:取出?|要|返回|输出|显示|列出|保留|留下|给出)?\s*";
        static readonly Regex fewer = new Regex(@"[\s，,;；]+" + Take1 + @"(?:(?:最?前面?的?|头|(?<last>最后))\s*(?<n>\d{1,4}|[一两二三四五六七八九十])|第\s*(?<n>[1一]))\s*(?:行|条|个|名|位|项)\s*$|\s+(?:limit|top|first|head|(?<last>last|tail))\s+(?<n>\d{1,4})\s*(?:rows?|lines?)?\s*$", RegexOptions.IgnoreCase);
        static readonly Regex only1 = new Regex(@"[\s，,;；]+(?:然后|再|并)?\s*(?:只)?(?:取出?|要|返回|输出|显示|列出|保留|留下|给出)\s*(?:其中)?的?\s*(?<cols>[^<>=']+?)\s*(?:这\s*[一二两三四几]?|[一二两三四])?\s*(?:列|栏|字段)\s*$", RegexOptions.IgnoreCase);
        static readonly Regex only2 = new Regex(@"[\s，,;；]+(?:然后|再|并)?\s*(?:只)?(?:取出?|返回|输出|显示|列出|保留|select|show|return)\s*(?:其中)?的?\s*(?<cols>[^<>='0-9][^<>=']*?)\s*$", RegexOptions.IgnoreCase);       // 取 首都, 人口
        static readonly Regex adding = new Regex(@"^(?:add|compute|derive|加上?|增加|新增|添加|加入|多加)\s*(?:一|1)?\s*(?:个|列|栏)?\s*(?:column|col|新?列|字段)?\s*[「""]?(?<name>[^「」""=＝:：]+?)[」""]?\s*(?:=|＝|:|：|\bas\b)\s*(?<sum>.+?)(?:[，,]?\s*(?:sort|order\s+by|排序)\s*(?<sort>.+))?$", RegexOptions.IgnoreCase);
        static readonly Regex holds = new Regex(@"^(?:\{[^{}]+\}|\[?(?:整?一?行(?:内容|文字)?|每一?行|全文|文本|文字|内容|正文|line|text|row|content)\]?)\s*(?:里面?|中)?\s*(?<how>不包含|不含有?|没有|not\s+like|not\s+contains?|does\s+not\s+contain|包含|包括|含有?|带有?|有|contains?|includes?|has|like|不?以|starts?\s*with|begins?\s*with|ends?\s*with)\s*[\(（]?\s*(?:'(?<word>[^']+)'|「(?<word>[^」]+)」|""(?<word>[^""]+)""|(?<word>[^\s'「」""]+?))\s*[\)）]?\s*(?<end>开头|开始|结尾|结束)?的?$", RegexOptions.IgnoreCase);
        string meant;       // the text the question names
        bool plainly;       // the last answer is some columns only: its lines, not a table with a heading

        static bool Inside(string q, int at) { string before = q.Substring(0, at); return before.Count(x => x == '\'') % 2 == 1 || before.Count(x => x == '"') % 2 == 1 || Regex.IsMatch(before, @"(?:包含|contains|like|=|<|>)\s*$", RegexOptions.IgnoreCase); }

        /// <summary>rows where … from {甲}: the table that is meant, named in the middle.</summary>
        string From(string query)
        {
            var m = Regex.Match(query, @"\s+(?:from|in|在|从)\s*\{\s*([^{}]{1,24}?)\s*\}(?:里面?|中)?(?=\s|$|[，,])", RegexOptions.IgnoreCase); if (!m.Success || Inside(query, m.Index)) return query; string of = m.Groups[1].Value; var s = Fetch(of);
            if (s != null) { all.Remove(s); all.Add(s); only3 = s; meant = Held(of); } else if (Held(of) == null && !Regex.IsMatch(of, "^(全文|正文|文本|表格|表|结果|内容|table|text)$", RegexOptions.IgnoreCase)) throw new Miss("还没有取过「" + of + "」" + (taken.Count > 0 ? "，取过的有：" + string.Join("、", taken.Keys) : "")); else About(of); return query.Remove(m.Index, m.Length);
        }

        /// <summary>行 包含 'ERROR' and 行 不包含 'test': a test for whole lines. Null when the condition is about columns.</summary>
        Func<string, StringComparison, bool> Says(string where)
        {
            if (where.Length == 0) return null; bool any = Regex.IsMatch(where, @"\s(?:or)\s|或者|\|\|", RegexOptions.IgnoreCase); var parts = Regex.Split(where, any ? @"\s+or\s+|\s*或者\s*|\s*\|\|\s*" : @"\s+and\s+|\s*(?:并且|而且|同时)\s*|\s*&&\s*", RegexOptions.IgnoreCase).Select(x => holds.Match(x.Trim())).ToList(); if (parts.Any(x => !x.Success)) return null;
            if (all.Any(x => !x.List && parts.Any(p => x.Head.Any(h => p.Value.StartsWith(h, StringComparison.OrdinalIgnoreCase))))) return null; var tests1 = parts.Select(p =>
            {
                string how = p.Groups["how"].Value.ToLowerInvariant(), word = p.Groups["word"].Value, end = p.Groups["end"].Value; bool not = how[0] == '不' || how[0] == '没' || how.StartsWith("not", StringComparison.Ordinal) || how.StartsWith("does", StringComparison.Ordinal), first = how.StartsWith("start", StringComparison.Ordinal) || how.StartsWith("begin", StringComparison.Ordinal) || end.StartsWith("开", StringComparison.Ordinal), last = how.StartsWith("end", StringComparison.Ordinal) || end.StartsWith("结", StringComparison.Ordinal);
                if (how.EndsWith("like", StringComparison.Ordinal) && word.Contains("%")) { first = !word.StartsWith("%", StringComparison.Ordinal); last = !word.EndsWith("%", StringComparison.Ordinal); word = word.Trim('%'); if (first && last) first = last = false; }
                return new Func<string, StringComparison, bool>((l, c) => (first ? l.TrimStart().StartsWith(word, c) : last ? l.TrimEnd().EndsWith(word, c) : l.IndexOf(word, c) >= 0) != not);
            }).ToList(); return (l, c) => any ? tests1.Any(x => x(l, c)) : tests1.All(x => x(l, c));
        }

        /// <summary>The columns a list of names means, in that order. Null when one of them is none.</summary>
        List<string> Heads(DataTable t, string names)
        {
            foreach (var cut in new[] { @"\s*(?:[,，、；;]|\band\b|和|与|及)\s*", @"[,，、；;\s]+" }) { var o = Regex.Split(names.Trim(), cut, RegexOptions.IgnoreCase).Where(x => x.Trim().Length > 0).Select(x => Named(t, x)).ToList(); if (o.Count > 0 && o.All(x => x != null)) return o.Distinct().ToList(); }
            // The first column of such a table has no heading on the page, 名称 is what the program calls it. The one name in front that fits nothing is that one: 国家, 人口, 面积
            if (t.ExtendedProperties.ContainsKey("unnamed"))
            {
                var asked = Regex.Split(names.Trim(), @"\s*[,，、；;]\s*").Where(x => x.Trim().Length > 0).ToList(); var fits = asked.Select(x => Named(t, x)).ToList(); string first = t.Columns.Cast<DataColumn>().Select(x => x.ColumnName).FirstOrDefault(Own);
                if (first != null && asked.Count > 1 && fits.Count(x => x == null) == 1 && fits[0] == null && !fits.Contains(first)) { int k = 0;       // only when it is asked for first: 元首 behind 首都 is something the table does not have
                    fits[k] = first; string told = "没有叫「" + asked[k].Trim() + "」的列，用的是「" + first + "」"; if (guessed == null) guessed = told; else if (!guessed.Contains(told)) guessed += "；" + told; return fits.Distinct().ToList(); }
            }
            return null;
        }

        /// <summary>The table that was just read has no heading of its own over its first column.</summary>
        public void Nameless() { if (all.Count > 0 && all[all.Count - 1].Head.Length > 1 && (all[all.Count - 1].Head[0] == "名称" || all[all.Count - 1].Head[0] == "名字")) { all[all.Count - 1].Unnamed = true; all[all.Count - 1].Made = null; } }

        /// <summary>单价*数量 inside a question: worked out for every row, as one more column that goes by that name. Null when there is none in it.</summary>
        Sheet Formula(ref string query)
        {
            if (!Regex.IsMatch(query, "[*×/÷+＋−－-]")) return null;
            foreach (var s in all.AsEnumerable().Reverse().Where(x => !x.List && !x.Grouped))
            {
                string name = "(?:" + string.Join("|", s.Head.OrderByDescending(h => h.Length).Select(Regex.Escape)) + ")", one = @"[\[「]?(?:" + name + @"|\d+(?:\.\d+)?)[\]」]?";
                foreach (Match m in Regex.Matches(query, @"(?<![\w'""])[(（]*\s*" + one + @"(?:\s*[)）]*\s*[*×/÷+＋−－-]\s*[(（]*\s*" + one + @")+\s*[)）]*(?![\w'""])", RegexOptions.IgnoreCase))
                {
                    if (!Regex.IsMatch(m.Value, name, RegexOptions.IgnoreCase) || Inside(query, m.Index)) continue; string f = m.Value.Trim(); while (f.Length > 2 && "(（".IndexOf(f[0]) >= 0 && ")）".IndexOf(f[f.Length - 1]) >= 0 && Even(f.Substring(1, f.Length - 2))) f = f.Substring(1, f.Length - 2).Trim();
                    f = Regex.Replace(Regex.Replace(f, @"[\[\]「」]", ""), @"\s*([*×/÷+＋−－()（）-])\s*", "$1"); if (all.Any(x => x.Head.Any(h => string.Equals(h, f, StringComparison.OrdinalIgnoreCase)))) { if (m.Value.Trim() == f) continue; query = query.Substring(0, m.Index) + " " + f + " " + query.Substring(m.Index + m.Length); return Formula(ref query); } var made = Even(f) ? Worked(s, f, f) : null; if (made == null) continue; query = query.Substring(0, m.Index) + " " + f + " " + query.Substring(m.Index + m.Length); return made;
                }
            }
            return null;
        }
        static bool Even(string s) { int n = 0; foreach (char c in s) { if (c == '(' || c == '（') n++; else if (c == ')' || c == '）') n--; if (n < 0) return false; } return n == 0; }

        /// <summary>A table with one more column, or with one of its own filled in, worked out row by row. Null when that is no formula.</summary>
        static Sheet Worked(Sheet s, string name, string formula)
        {
            var t = Table(s); var used = new List<int>(); string f = Regex.Replace(formula, @"[\[\]「」]", ""); foreach (int i in Enumerable.Range(0, s.Head.Length).OrderByDescending(i => s.Head[i].Length)) { string now = Regex.Replace(f, Regex.Escape(s.Head[i]).Replace("\\ ", "\\s*"), ((char)(0xE100 + i)).ToString(), RegexOptions.IgnoreCase); if (now != f) used.Add(i); f = now; }
            f = Regex.Replace(f, @"[^\uE100-\uE1FF\d\s.,，*×/÷+＋−－()（）-]{2,}", m1 =>       // Area, where the column is called Area (km2)
            {
                if (Regex.IsMatch(m1.Value, "^(?:round|四舍五入)$", RegexOptions.IgnoreCase)) return m1.Value; var like = Enumerable.Range(0, s.Head.Length).Where(x1 => s.Head[x1].IndexOf(m1.Value, StringComparison.OrdinalIgnoreCase) >= 0).ToList(); if (like.Count != 1) return m1.Value; if (!used.Contains(like[0])) used.Add(like[0]); return ((char)(0xE100 + like[0])).ToString();
            });
            if (used.Count == 0 || Regex.IsMatch(Regex.Replace(f, @"^\s*(?:round|四舍五入)\s*(?=[(（])", "", RegexOptions.IgnoreCase), @"[^\uE100-\uE1FF\d\s.,，*×/÷+＋−－()（）-]")) return null; foreach (int i in used) if (t.Columns[i].DataType != typeof(decimal)) throw new Miss(Mixed(t, t.Columns[i], "不全是数字，不能算"));
            Func<string, int> after = x => { var p = Regex.Match(x, @"\.(\d+)"); return p.Success ? p.Groups[1].Length : 0; }; int places = used.Max(i => { var n = s.Rows.Select(r => r[i]).Where(x => x.Length > 0).Select(after).Distinct().ToList(); return n.Count == 1 ? n[0] : 0; }), at = Array.FindIndex(s.Head, h => string.Equals(h, name, StringComparison.OrdinalIgnoreCase)); bool fresh = at < 0, exact1 = Regex.IsMatch(f, @"^\s*(?:round|四舍五入)\s*[(（].*[,，]\s*\d\s*[)）]\s*$", RegexOptions.IgnoreCase);       // so many places were asked for
            var made = new Sheet { From = s.From, Cut = s.Cut, Odd = s.Odd, There = s.There, Joined = true, Unnamed = s.Unnamed, Also = s.Also, Counted = s.Counted, Grouped = s.Grouped && s.Called != null, Ranked = s.Ranked, Fell = s.Fell, Head = fresh ? s.Head.Concat(new[] { name }).ToArray() : s.Head, Top = !fresh || s.Top == null ? s.Top : s.Top.Concat(new[] { name }).ToArray() };
            for (int k = 0; k < s.Rows.Count; k++)
            {
                var row = t.Rows[k]; string v = ""; if (used.All(i => !(row[i] is DBNull))) { string sum = f; foreach (int i in used) sum = sum.Replace(((char)(0xE100 + i)).ToString(), "(" + Show((decimal)row[i]) + ")"); int n; try { v = Sums.Work(sum, out n); if (!exact1 && after(v) < places) v = decimal.Parse(v, CultureInfo.InvariantCulture).ToString("F" + places, CultureInfo.InvariantCulture); } catch (Miss) { v = ""; } }
                var r = fresh ? s.Rows[k].Concat(new[] { v }).ToArray() : (string[])s.Rows[k].Clone(); if (!fresh) r[at] = v; made.Rows.Add(r);
            }
            return made.Rows.All(r => r[fresh ? r.Length - 1 : at].Length == 0) ? null : made;
        }

        /// <summary>data add 金额 = 单价*数量: the whole table with that column.</summary>
        string Added(string name, string formula, string sort, Sheet only = null)
        {
            formula = Sums.Rounded(formula); var from = only != null ? new List<Sheet> { only } : all.AsEnumerable().Reverse().Where(x => !x.List && !x.Grouped).ToList(); if (from.Count == 0) throw new Miss("读到的不是表格，加不了列"); foreach (var s in from)
            {
                var made = Worked(s, name, formula); if (made == null) continue; if (s.There != 0) throw new Miss(Size(s) + "，没读完，加不了列"); if (s.Joined) all.Remove(s); all.Add(made); int at = Array.FindIndex(made.Head, h => string.Equals(h, name, StringComparison.OrdinalIgnoreCase)), none = made.Rows.Count(r => r[at].Length == 0);
                string told = (made.Head.Length > s.Head.Length ? "加了一列" : "填好了") + "「" + name + "」= " + formula + (none > 0 ? "，有 " + none + " 行缺数，空着" : ""); if (sort.Length > 0) return told + "。" + Ask("rows sort " + sort); var t = Table(made); Keep(made, t, t.Select("", "[" + Nr + "]"), string.Join("⏎", made.Rows.Select(r => r[at]))); return told + "，共 " + made.Rows.Count + " 行：" + string.Join("；", made.Rows.Take(15).Select(r => string.Join(" | ", r))) + (made.Rows.Count > 15 ? "；……" : "") + "。整张写出来是 type {表格}";
            }
            throw new Miss("看不懂「" + formula + "」，用列名和 + - * / 写，比如 data add 金额 = 单价*数量。列有：" + string.Join("、", from[0].Head));
        }

        /// <summary>The column that puts the rows in order. Words may be sorted, but there is no largest among them.</summary>
        static readonly Regex version9 = new Regex(@"版本号?$|^(?:python\s*)?version$|\bversion$|^ver\.?$|\brelease$", RegexOptions.IgnoreCase), release9 = new Regex(@"^[vV]?\d+(?:\.\d+)*(?:[-+.]?[A-Za-z]+\.?\d*)?$");       // 3.14 comes after 3.9
        static string Order(DataTable t, string col, bool words)
        {
            var c = t.Columns[col]; string when = c.ExtendedProperties["when"] as string; if (when != null || c.DataType == typeof(decimal)) return when ?? col; decimal v; if (!words) throw new Miss(Mixed(t, c, "比不了大小"));
            var cells = t.Rows.Cast<DataRow>().Select(r => r[c].ToString()).Where(x => x.Length > 0 && !blank.IsMatch(x)).ToList(); if (cells.Count(x => Number(x, out v) || Regex.IsMatch(x, @"^[-+]?\d+(\.\d+)?\s*\D{0,6}$")) * 2 > cells.Count) throw new Miss(Mixed(t, c, "排不了大小")); return col;
        }

        /// <summary>How often a word stands in what was read last. In how many lines it stands is another question.</summary>
        string Times(string word)
        {
            word = Regex.Replace(word.Trim(), @"\s*(这个|这两个|这几个)?(词|字|单词|词语|一词)?\s*(一共)?\s*(出现)?(了|过)?(几次|多少次|的?次数)?$", ""); word = word.Trim('「', '」', '"', '“', '”', '\'', '‘', '’', ' '); if (word.Length == 0) throw new Miss("要数哪个词，写 data count 词"); var by8 = Regex.Match(word, @"^(?:by|group\s+by|按)\s*(?<c>[^\s{}]{1,20})(?:\s+(?:sort|order|limit|desc|asc)\b.*)?$", RegexOptions.IgnoreCase); if (by8.Success) throw new Miss("没有「" + by8.Groups["c"].Value + "」这一列，分不了类" + (Text.Length > 0 ? "。内容是一行行的文字，先切出这一列：data replace (要的那一段) => $1 in {名} 为 {" + by8.Groups["c"].Value + "}，再 data count by" : "")); bool sheet = Text.Length == 0; if (sheet && all.Last().There != 0) throw new Miss(Size(all.Last()) + "，没读完，数出来不对");
            var lines = sheet ? all.Last().Rows.Select(r => string.Join("\t", r)).ToList() : Text.Split('\n').ToList(); bool latin = Regex.IsMatch(word, @"^[A-Za-z0-9_ ]+$"); var any = new Regex(Regex.Escape(word), RegexOptions.IgnoreCase); var whole = latin ? new Regex(@"(?<![A-Za-z0-9_])" + Regex.Escape(word) + @"(?![A-Za-z0-9_])", RegexOptions.IgnoreCase) : any;
            if (Goal.Length > 0 && !lines.Any(l => any.IsMatch(l)) && heads6.Matches(Goal).Cast<Match>().Any(h => h.Groups["h"].Value.Split(',').Any(x => x.Trim() == word))) throw new Miss("「" + word + "」是目标里的列名，读过的内容里没有这几个字，不能去数它。要按它统计，写 data count by 列名；内容是一行行的文字，就先切出这一列：data replace (要的那一段) => $1 in {名} 为 {" + word + "}");       // a nought here once went into a file
            int n = lines.Sum(l => whole.Matches(l).Count), wide = lines.Sum(l => any.Matches(l).Count), on = lines.Count(l => whole.IsMatch(l)), exact = lines.Sum(l => whole.Matches(l).Cast<Match>().Count(m => m.Value == word)); Keep(n.ToString(CultureInfo.InvariantCulture)); Got["次数"] = Got[""]; Got["行数"] = on.ToString(CultureInfo.InvariantCulture); many = sheet && n != on; return "「" + word + "」出现 " + n + " 次，在 " + on + " 行里" + (exact < n && exact > 0 ? "；其中 " + (n - exact) + " 次大小写不同" : "") + (wide > n ? "；算上夹在别的词里的一共 " + wide + " 次" : "") + (sheet ? "（只数了表格里的）" : "");
        }

        /// <summary>Nothing fits a condition: often only because the table calls it something else. Says what the columns in question do hold.</summary>
        static string Has(Sheet s, string filter)
        {
            var o = new StringBuilder(); foreach (var name in Regex.Matches(filter, @"\[([^\]]+)\]").Cast<Match>().Select(m => m.Groups[1].Value).Distinct())
            {
                int c = name[0] == '\uE001' ? int.Parse(name.Substring(1), CultureInfo.InvariantCulture) : Array.IndexOf(s.Head, name); if (c < 0) continue; string shown = s.Head[c]; var kinds = s.Rows.Select(r => r[c]).Where(v => v.Length > 0).Distinct().Take(400).ToList(); o.Append("。「").Append(shown).Append(kinds.Count <= 12 ? "」里只有：" : "」里的写法像：").Append(string.Join("、", kinds.Take(kinds.Count <= 12 ? 12 : 4)));
            }
            return o.ToString();
        }

        /// <summary>Each line, or each value of a column, only once, in the order of its first appearance. For a plain list {结果} is the whole text to write back.</summary>
        static readonly Regex spaced9 = new Regex("(?:空(?:出|上|开)?|隔)(?:一|1)个?空?行|空行(?:隔开|分开|分隔)"), lined = new Regex(@"^(?:number|编号|加序号|每行前?面?加上?序号)\s*(?:(?:from\s+)?(?<of>\{[^{}]{1,24}\}))?\s*(?:里?的?每一?行)?\s*[，,]?\s*(?:(?:by|每个|每组|按)\s*(?<by>[^\s「“""',，]{1,20}?)\s*(?:分别|各自|分组|重新)?\s*(?=$|[\s「“""',，]))?\s*[，,]?\s*(?:如|像|格式[是为]?|写成|as|like)?\s*(?:[「“""']?(?<how>(?<=[「“""'])[^「」“”""'\d{]{0,4}(?:0{0,4}1|\{\s*(?:序号|n|i|index)\s*\})[^「」“”""'\d]{0,4}|0{0,4}1)[」”""']?(?:\s*(?:这样|开始))?)?\s*$", RegexOptions.IgnoreCase);

        /// <summary>data number {甲} 「1. 」: every line gets its number in front, written the way the example shows. Empty lines stay as they are and are not counted.</summary>
        string Numbered(string of, string how, string by7)
        {
            how = Regex.Replace(how, @"\{[^{}]*\}", "1"); string name7 = of.Trim('{', '}', ' '); var s7 = name7.Length == 0 || itself.IsMatch(name7) && !taken.ContainsKey(name7) ? all.Count == 0 ? null : Latest1() : Named6(name7);
            if (s7 != null && !s7.List && s7.Head.Length > 1 && (by7 != null || how.Length > 0 && how.All(char.IsDigit)))       // a table: the numbers are a column of its own, and begin anew with every group
            {
                string col7 = by7 == null ? null : Head6(s7, by7, true); if (by7 != null && col7 == null) throw new Miss("没有「" + by7 + "」这一列，列有：" + string.Join("、", s7.Head)); int c7 = col7 == null ? -1 : Array.IndexOf(s7.Head, col7), wide7 = Math.Max(1, how.Length); var count7 = new Dictionary<string, int>(); var num7 = s7.Rows.Select(r => { string k = c7 < 0 ? "" : r[c7].Trim(); int v; count7.TryGetValue(k, out v); count7[k] = ++v; return v.ToString(CultureInfo.InvariantCulture).PadLeft(wide7, '0'); }).ToArray(); string told7 = Put6(s7, s7.Called, "序号", num7, by7 == null ? "从 1 开始" : "每个" + by7 + "从 1 开始"); made6 = all.LastOrDefault(); return told7;
            }
            if (s7 != null && !s7.List && by7 == null && s7.Nth7 != null && s7.Nth7.Count == s7.Rows.Count && s7.Rows.Count > 0 && Array.IndexOf(s7.Head, "全文") >= 0)       // the parts of a text: each with the number that it has there, also when only some of them were picked
            {
                if (how.Length == 0) how = "1. "; int c9 = Array.IndexOf(s7.Head, "全文"), p9 = how.IndexOfAny("01".ToCharArray()), w9 = how.IndexOf('1') - p9 + 1; bool gap9 = spaced9.IsMatch(Goal ?? ""); var l9 = s7.Rows.Select((r, i) => how.Substring(0, p9) + s7.Nth7[i].ToString(CultureInfo.InvariantCulture).PadLeft(w9, '0') + how.Substring(p9 + w9) + r[c9]).ToList(); Keep(string.Join(gap9 ? "⏎⏎" : "⏎", l9)); Text = Exact = Got[""].Replace('⏎', '\n');
                return "给 " + l9.Count + " 段都加了序号，用的是它在原文里是第几段：" + string.Join("；", l9.Take(6).Select(x => x.Length > 40 ? x.Substring(0, 40) + "…" : x)) + (gap9 ? "。段与段之间已经空了一行" : "") + "。写出来是 type {结果}";
            }
            string key1 = of.Trim('{', '}', ' '), all1 = Exact.Length > 0 ? Exact : Text, text = key1.Length == 0 ? all1 : Held(key1) ?? (Regex.IsMatch(key1, "^(?:全文|原文|内容|文字|文本|文件)$") ? all1 : null); if (string.IsNullOrEmpty(text) || text.Trim().Length == 0) throw new Miss(of.Length > 0 ? "没有叫 " + of + " 的文字，先 read 全文 为 " + of : "还没有读过全文，先用 read"); if (how.Length == 0) how = "1. ";
            int at = how.IndexOfAny("01".ToCharArray()), n = 0, wide6 = how.IndexOf('1') - at + 1; var lines = text.Replace("\r\n", "\n").Replace('⏎', '\n').TrimEnd('\n').Split('\n').Select(l => l.Trim().Length == 0 ? l : how.Substring(0, at) + (s7 != null && s7.Nth7 != null && n < s7.Nth7.Count && s7.Nth7.Count == s7.Rows.Count ? s7.Nth7[n++] : ++n).ToString(CultureInfo.InvariantCulture).PadLeft(wide6, '0') + how.Substring(at + wide6) + l).ToList();
            var full = lines.Where(l => l.Trim().Length > 0).ToList(); bool had = full.Count > 1 && text.Split('\n').Where(l => l.Trim().Length > 0).All(l => Regex.IsMatch(l, @"^\s*\d{1,3}\s*[.、)）]")); Keep(string.Join("⏎", lines)); Func<string, string> cut = l => l.Length > 60 ? l.Substring(0, 60) + "…" : l;
            return (had ? "注意：原来每行前面就有序号，现在又加了一层。" : "") + "给 " + n + " 行都加了序号：第一行「" + cut(full[0]) + "」，最后一行「" + cut(full[full.Count - 1]) + "」" + (lines.Count > n ? "；空行没有算" : "") + "。写回去是 key ctrl+a，再 type {结果}";
        }

        string Once(string column)
        {
            column = Regex.Replace(column, @"^(where|by|按)\b", "").Trim(); if (Regex.IsMatch(column, "[,，、]") && !all.Any(x => !x.List && x.Head.Contains(column))) { string many3 = Query6("rows distinct 取 " + Regex.Replace(column, @"^(?:只?取|on|of|columns?|列)\s*", "", RegexOptions.IgnoreCase)); if (many3 != null) return many3; throw new Miss("unique 后面的「" + column + "」看不懂。列有：" + string.Join("、", all.Last().Head)); } var s = (column.Length == 0 ? null : all.AsEnumerable().Reverse().FirstOrDefault(x => !x.List && Named(Table(x), column) != null)) ?? all.Last(); if (s.There != 0) throw new Miss(Size(s) + "，没读完不能去重");
            var t = Table(s); int c = s.List || column.Length == 0 ? -1 : Array.IndexOf(s.Head, Named(t, column)); Func<DataRow, string> part = r => { var x = s.Rows[(int)r[Nr]]; return c >= 0 ? x[c] : s.List ? x[0].Trim() : string.Join(" | ", x); }; var had = t.Select("", "[" + Nr + "]").Where(r => part(r).Length > 0).ToList();
            var once = had.GroupBy(part).Select(g => g.First()).ToList(); string table3 = Write(s, once); Keep(s.List || c >= 0 ? string.Join("⏎", once.Select(part)) : table3.Substring(table3.IndexOf('⏎') + 1)); written = table3;
            return "去掉重复的 " + (had.Count - once.Count) + " 行，剩 " + once.Count + " 行：" + string.Join("、", once.Take(40).Select(part)) + (once.Count > 40 ? "……" : "") + "。要写回文件：key ctrl+a，再 type " + (s.List ? "{结果}" : "{表格}");
        }

        /// <summary>Line by line, whatever the order: what only one of the last two texts has.</summary>
        /// <summary>What only one of two lists has. files: the names of files were compared, not what is in them, nor when they were changed.</summary>
        public string Differ(string a, List<string> x, string b, List<string> y, bool files)
        {
            var kind = files ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal; HashSet<string> inX = new HashSet<string>(x, kind), inY = new HashSet<string>(y, kind); var onlyA = x.Where(l => !inY.Contains(l)).Distinct(kind).ToList(); var onlyB = y.Where(l => !inX.Contains(l)).Distinct(kind).ToList(); Func<List<string>, string> say = l => l.Count == 0 ? "没有" : string.Join("、", l.Take(40)) + (l.Count > 40 ? "……共 " + l.Count + " 条" : "");
            string by = Regex.IsMatch(Goal, "一行一|每行|逐行|分行|各占一行|一个一行") ? "⏎" : "、"; Got.Clear(); written = null; many = onlyA.Count > 0 && onlyB.Count > 0 && files; Got[a] = string.Join(by, onlyA); Got[b] = string.Join(by, onlyB); Got[""] = string.Join(by, onlyA.Concat(onlyB));
            return "只在「" + a + "」里有：" + say(onlyA) + "。只在「" + b + "」里有：" + say(onlyB) + "。两份都有的 " + x.Distinct(kind).Count(l => inY.Contains(l)) + " 条" + (files ? "（只比了文件名，没有比内容）" : "");
        }

        string Compare(string names)
        {
            var two = all.Where(s => names.Length > 0 && s.From.Length > 0 && names.IndexOf(Regex.Replace(s.From, @"\s+-\s.*$|\.\w+$", ""), StringComparison.OrdinalIgnoreCase) >= 0).ToList(); if (two.Count != 2) two = all.Skip(Math.Max(0, all.Count - 2)).ToList(); if (two.Count < 2) throw new Miss("只读过一份，要先用 read 把两份都读了"); Sheet a = two[0], b = two[1]; foreach (var x0 in two) if (x0.There != 0) throw new Miss("「" + x0.From + "」" + Size(x0) + "，不能对比");
            bool files = two.All(s => !s.List && s.Head.Length > 3 && s.Head[0] == "名称" && s.Head.Contains("修改日期") && s.Head.Contains("字节")); Func<Sheet, List<string>> flat = s => s.Rows.Select(r => files ? r[0].Trim() : Clean(string.Join(" | ", r))).ToList(); Func<Sheet, string> named1 = s => files ? Regex.Replace(s.From, @"\s+-\s+(文件资源管理器|File Explorer)$", "") : s.From;
            if (!files && a.List && b.List) { string six = Valued6(named1(a), flat(a), named1(b), flat(b)); if (six != null) return six; } return Differ(named1(a), flat(a), named1(b), flat(b), files);
        }
    }
}
