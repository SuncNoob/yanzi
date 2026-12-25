using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Yanzi
{
    /// <summary>
    /// The large model writes the whole way down while the first step is still being carried out. As long as its steps are plain and each of them works, nobody has to look at the screen in between:
    /// the program goes on with the next line at once. At the first step that is not plain, or does not work, the fast model looks at the screen again as usual, and the plan is only advice from then on.
    /// </summary>
    sealed partial class Pilot
    {
        BlockingCollection<string> script = new BlockingCollection<string>();       // the plan, line by line, while it is being written
        readonly Queue<Act> ready = new Queue<Act>(); readonly List<Act> ran = new List<Act>(); bool strayed; int matched;
        const int Patience = 900;       // a look of the fast model takes about as long as waiting for the next line of the plan

        /// <summary>The next step of the plan, which stays where it is. Null when there is none (over), when it takes too long, or when a line cannot be read (strayed).</summary>
        Act Next(int ms, out bool over)
        {
            over = false; if (ms > 60 && !spoken8 && planned8 > 0 && Clock.Ms - planned8 > 2600) ms = 60;       // usually it has begun long before. Now the fast model is asked, and whoever speaks first goes on
            for (long t = Clock.Ms; ready.Count == 0; )
            {
                string line; if (!script.TryTake(out line, (int)Math.Max(0, ms - (Clock.Ms - t)))) { over = script.IsCompleted; return null; }
                Take(line);
            }
            return ready.Peek();
        }

        /// <summary>One line of the plan. What cannot be read stays in its place, so that nothing behind it is done by mistake.</summary>
        void Take(string line)
        {
            foreach (var part in Grammar.Split(line)) if (part.Trim().Length > 0 && !part.Trim().StartsWith("```", StringComparison.Ordinal))
            {
                var a = Grammar.Parse(part); if (a == null && typed9 != null && Belongs9(typed9.Text, part.Trim())) { if (ready.Count > 0 && ready.Last() == typed9) { typed9.Text += "⏎" + part.Trim(); typed9.Raw += "⏎" + part.Trim(); continue; } a = Grammar.Parse("type ⏎" + part.Trim()); }       // the next line of the same text, without the word type in front of it
                if (a == null) a = new Act { Verb = "?", Raw = part.Trim() }; if (a.Verb == "open" && Body.Fresh8(body.Goal, a.Target) != null) a = Grammar.Parse("open 记事本"); typed9 = a.Verb == "type" ? a : null; ready.Enqueue(a);
            }
        }
        Act typed9;

        /// <summary>Whether a line that is no step goes on with what was typed just before: as many commas, a name in braces, a label with something behind it, or the words of the goal.</summary>
        bool Belongs9(string typed, string line)
        {
            if (Regex.IsMatch(line, @"^(?:[（(]|//|#|[a-z]{2,12}\s+(?![^,，]*[,，]))", RegexOptions.None)) return false; Func<string, int> commas = s => s.Count(c => c == ',' || c == '，' || c == '\t'); string first = typed.Split('⏎').Last(x => x.Trim().Length > 0 || true); int n = commas(typed.Split('⏎').FirstOrDefault(x => commas(x) > 0) ?? "");
            return n > 0 && commas(line) == n || Regex.IsMatch(line, @"\{[^{}]+\}") || Regex.IsMatch(line, @"^[^：:，,。]{1,16}[：:]\s*\S") || Regex.IsMatch(line, "[\u4e00-\u9fff]{2}") && Said(body.Goal, line);
        }

        /// <summary>The steps since something was opened or a file was read.</summary>
        List<Act> Since() { int at = ran.FindLastIndex(x => x.Verb == "open" || x.Verb == "read" && Regex.IsMatch(x.Text, @"^\W?[A-Za-z]:\\")); return ran.Skip(at + 1).ToList(); }

        /// <summary>
        /// The plan often says where the answer goes, and says only afterwards, or not at all, that it has to be typed first. When there is no doubt what it is, the steps are put in order: a new page, the words, the file.
        /// </summary>
        void Mend(string goal)
        {
            if (!drawn.Wait(1500)) return; string line; while (script.TryTake(out line)) Take(line); var left = ready.ToList(); if (left.Count == 0 || left[0].Verb != "save" || !Regex.IsMatch(left[0].Target.Trim(), @"\.(txt|csv|md)$", RegexOptions.IgnoreCase) || !Meant(goal, left[0].Target) && !(body.Looping && Under(goal, left[0].Target))) return; Act text = null; int used = 1; var end2 = ran.LastOrDefault(x => x.Verb != "wait" && x.Verb != "look");
            if (left.Count > 1 && left[1].Verb == "type" && left[1].Text.Contains("{")) { text = left[1]; used = 2; }
            else if (end2 != null && (end2.Verb == "data" || end2.Verb == "calc" || end2.Verb == "each" || end2.Verb == "read" || end2.Verb == "glean") && (body.Lays(left[0].Target) || end2.Verb == "each" && body.Bunch6)) text = Grammar.Parse("type {表格}");       // the goal gives the heading, and the table has all of its columns
            else { var from = ran.Where(x => x.Verb == "get" || x.Verb == "calc" || x.Verb == "data" || x.Verb == "find" || x.Verb == "glean" || x.Verb == "compose").ToList(); if (from.Count == 0 || from.Count > 1 && from[from.Count - 1].Verb != "calc" && from[from.Count - 1].Verb != "compose") return; var end1 = from[from.Count - 1]; /* a sum is made of what was looked up before it, so it is the answer */ var name = Regex.Match(end1.Verb == "get" || end1.Verb == "find" ? end1.Target : end1.Text, @"为\s*(\{[^{}]{1,30}\})\s*$"); text = Grammar.Parse("type " + (name.Success ? name.Groups[1].Value : "{结果}")); }
            if (body.High(text.Text) == 0) return; var front = Windows.Describe(Native.GetForegroundWindow()); bool page = string.Equals(front.App, "notepad", StringComparison.OrdinalIgnoreCase) && ran.Count > 0 && ran[ran.Count - 1].Verb == "open" && Apps.Exe(ran[ran.Count - 1].Target) == "notepad";
            ready.Clear(); if (!page) ready.Enqueue(Grammar.Parse("open 记事本")); ready.Enqueue(text); ready.Enqueue(left[0]); foreach (var x in left.Skip(used)) ready.Enqueue(x);
        }

        /// <summary>The goal wants several pages, and the whole plan reads only the one that is open.</summary>
        bool Alone(Act a)
        {
            if (!Body.Web(Windows.Describe(Native.GetForegroundWindow())) || Regex.IsMatch(a.Text, @"[A-Za-z]:\\") || !drawn.Wait(1500)) return false; string line; while (script.TryTake(out line)) Take(line);
            return !ready.Skip(1).Any(x => x.Verb == "read" || x.Verb == "open" && Regex.IsMatch(x.Target, "https?://", RegexOptions.IgnoreCase) || x.Verb == "click" && Regex.IsMatch(x.Target, "页|next|[›»>]|^\\W*\\d+\\W*$", RegexOptions.IgnoreCase)) && !ran.Any(x => x.Verb == "read");
        }

        static string Bare(string s) { return Regex.Replace(s ?? "", @"[\s「」""“”]+", "").ToLowerInvariant(); }

        bool Alike(Act a, Act b) { return a.Verb == b.Verb && (a.Verb == "open" ? body.Leads(a.Target) == body.Leads(b.Target) : Same(a.Verb, Bare(a.Target), Bare(b.Target)) && Bare(a.Text) == Bare(b.Text) && Bare(a.To) == Bare(b.To)); }

        /// <summary>The names of the screen are often longer than those of the plan (颜色, 颜色 主题色、透明效果), and a way through a tree may begin one level further down.</summary>
        static bool Same(string verb, string x, string y) { if (x == y) return true; if (x.Length < 2 || y.Length < 2) return false; if (verb == "click") return x.StartsWith(y, StringComparison.Ordinal) || y.StartsWith(x, StringComparison.Ordinal); if (verb == "tree") return (">" + x).EndsWith(">" + y, StringComparison.Ordinal) || (">" + y).EndsWith(">" + x, StringComparison.Ordinal); return false; }
        static readonly Regex into5 = new Regex(@"\s*(?:记?为|存为|叫做?|\bas\b)\s*\{\s*([^{}]{1,24}?)\s*\}\s*$", RegexOptions.IgnoreCase);
        /// <summary>get 时区 and get 时区 为 {时区} ask for the same thing.</summary>
        static string Label5(string target) { return Regex.Replace(Bare(into5.Replace(target ?? "", "")), "[的之]", ""); }
        static string Name5(string target) { var m = into5.Match(target ?? ""); return m.Success ? m.Groups[1].Value.Trim() : null; }
        static bool Near5(string a, string b) { return a.Length > 1 && b.Length > 1 && (a.Contains(b) || b.Contains(a)); }

        readonly Dictionary<Act, string> found5 = new Dictionary<Act, string>();       // what each look-up gave at the time: 价格 can be something else two pages later
        void Found5(Act a) { if (a.Verb != "get") return; string n = Name5(a.Target), v = body.Kept5(into5.Replace(a.Target ?? "", "").Trim()) ?? (n == null ? null : body.Kept5(n)); if (v != null) found5[a] = v; }

        /// <summary>What has been looked up so far: what it is called, and what it says.</summary>
        List<KeyValuePair<string, string>> Known5()
        {
            var l = new List<KeyValuePair<string, string>>(); foreach (var x in ran)
            {
                if (x.Verb == "get") { string v; if (found5.TryGetValue(x, out v)) l.Add(new KeyValuePair<string, string>(Label5(x.Target), v)); }
                else if (x.Verb == "note") { var m = Regex.Match(x.Text ?? "", @"^\s*([^：:=＝⏎{}]{2,30})\s*[：:=＝]\s*([^⏎{}]{1,200}?)\s*$"); if (m.Success) l.Add(new KeyValuePair<string, string>(Label5(m.Groups[1].Value), m.Groups[2].Value)); }
            }
            return l;
        }

        /// <summary>
        /// Looking things up has no order. The places the fast model has been to already are taken out of the plan, wherever they stand in it, and the plan goes on with the next one.
        /// Only when everything so far was looking, and when it is clear which is which.
        /// </summary>
        bool Visited5()
        {
            Func<Act, bool> looks = x => x.Verb == "get" || x.Verb == "wait" || x.Verb == "look" || x.Verb == "note" || x.Verb == "open" && Apps.Exe(x.Target.Trim()) != "notepad"; if (!ran.All(looks) || body.Looping || !drawn.Wait(1500)) return false; string l; while (script.TryTake(out l)) Take(l);
            var plan = ready.ToList(); if (plan.Count == 0 || plan.Any(x => x.Verb == "?")) return false; var had = Known5(); var parts = new List<List<Act>>(); foreach (var x in plan) { if (x.Verb == "open" || parts.Count == 0) parts.Add(new List<Act>()); parts[parts.Count - 1].Add(x); }
            var by = new Dictionary<Act, int>(); foreach (var g in plan.Where(x => x.Verb == "get"))
            {
                string k = Label5(g.Target), n = Bare(Name5(g.Target) ?? ""); var at = Enumerable.Range(0, had.Count).Where(i => had[i].Key == k).ToList(); if (at.Count == 0) at = Enumerable.Range(0, had.Count).Where(i => Near5(had[i].Key, k) || Near5(had[i].Key, n)).ToList(); by[g] = at.Count == 1 ? at[0] : -1;
            }
            foreach (var twice in by.Where(x => x.Value >= 0).GroupBy(x => x.Value).Where(g => g.Count() > 1).Select(g => g.Select(x => x.Key).ToList()).ToList()) foreach (var x in twice) by[x] = -1;       // 价格 on two pages is not one thing
            var told = new List<string>(); var names = new List<KeyValuePair<string, string>>(); var kept = new List<List<Act>>(); foreach (var part in parts)
            {
                var gets = part.Where(x => x.Verb == "get").ToList(); if (gets.Count == 0 || gets.Any(g => by[g] < 0) || !part.All(x => looks(x) || x.Verb == "calc" || x.Verb == "data")) { kept.Add(part); continue; }
                foreach (var g in gets) { var it = had[by[g]]; string n = Name5(g.Target); if (n != null) names.Add(new KeyValuePair<string, string>(n, it.Value)); told.Add(into5.Replace(g.Target, "").Trim()); } var more = part.Where(x => x.Verb == "calc" || x.Verb == "data").ToList(); if (more.Count > 0) kept.Add(more);
            }
            var here = ran.LastOrDefault(x => x.Verb == "open"); int to = here == null ? -1 : kept.FindIndex(p => p[0].Verb == "open" && Alike(here, p[0])); if (to >= 0 && (Name5(here.Target) != null || !kept.Take(to).All(p => p.All(looks)) || kept[to].Skip(1).Any(x => x.Verb == "open"))) to = -1;
            if (to >= 0) { var first = kept[to].Skip(1).ToList(); kept.RemoveAt(to); if (first.Count > 0) kept.Insert(0, first); told.Add("现在这一处先做"); }
            var rest = kept.SelectMany(p => p).ToList(); if (told.Count == 0 || rest.Count == 0 || to < 0 && rest[0].Verb != "open" && rest[0].Verb != "calc" && rest[0].Verb != "data") return false;
            foreach (var n in names) body.Call5(n.Key, n.Value); ready.Clear(); foreach (var x in rest) ready.Enqueue(x); matched = ran.Count; log.Add("follow", "查过的不再查：" + string.Join("、", told)); return true;
        }

        static readonly Regex printing = new Regex("打印|列印|print", RegexOptions.IgnoreCase);
        static readonly Regex opener = new Regex(@"^(?:打开导航|opennavigation)$", RegexOptions.IgnoreCase);       // only shows what there is to choose

        /// <summary>Whether the goal itself has these words: all of them, signs and what is in braces aside.</summary>
        internal static bool Said(string goal, string words) { string g = Bare(goal); return Regex.Matches(Regex.Replace(words, @"\{[^{}]*\}", " "), @"[\w.\-]+").Cast<Match>().Select(m => Bare(m.Value).Trim('.', '-')).All(w => w.Length == 0 || g.Contains(w)); }

        /// <summary>Whether the goal names this very day, however it writes it: 2026-05-05 and 2026 年 5 月 5 日.</summary>
        internal static bool Dated(string goal, string text) { Func<Match, string> day = m => string.Join("-", new[] { 1, 2, 3 }.Select(i => int.Parse(m.Groups[i].Value))); var it = Regex.Match(text.Trim(), @"^(\d{4})\D{1,3}(\d{1,2})\D{1,3}(\d{1,2})\D{0,2}$"); return it.Success && Regex.Matches(goal, @"(\d{4})\D{1,4}(\d{1,2})\D{1,4}(\d{1,2})").Cast<Match>().Any(m => day(m) == day(it)); }
        /// <summary>He wants the file kept as it is, and the words somewhere else.</summary>
        static readonly System.Text.RegularExpressions.Regex spares8 = new System.Text.RegularExpressions.Regex("副本|备份|另存|另外存|不要(?:改|动|覆盖|碰)|别(?:改|动|覆盖|碰)|保留原|原(?:来的)?文件(?:不变|不动|留着|保留)|backup|copy", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static bool Again(Act x) { return x.Verb == "key" && Bare(x.Text) == "ctrl+s"; }

        /// <summary>A file the goal speaks of, by its whole path or by folder and name.</summary>
        internal static bool Meant(string goal, string path) { string g = goal.ToLowerInvariant(), p = path.Trim().Trim('"', '「', '」').ToLowerInvariant(); if (g.Contains(p)) return true; string dir = Path.GetDirectoryName(p); return dir != null && dir.Length > 3 && g.Contains(dir) && g.Contains(Path.GetFileName(p)); }

        /// <summary>Whether a path lies in a folder the goal names.</summary>
        internal static bool Under(string goal, string path) { for (string d = Path.GetDirectoryName(path.Trim().Trim('"', '「', '」')); d != null && d.Length > 3; d = Path.GetDirectoryName(d)) if (goal.IndexOf(d, StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }

        /// <summary>Whether this step can be carried out as it stands, without anybody looking at the screen first. ahead: a step that has to come before it.</summary>
        bool Plain(string goal, Act a, out Act ahead)
        {
            ahead = null; var said1 = a; a = body.Meaning(a); var front = Windows.Describe(Native.GetForegroundWindow()); bool paper = string.Equals(front.App, "notepad", StringComparison.OrdinalIgnoreCase) && front.Class != "#32770", folder = front.Class == "CabinetWClass", draws = string.Equals(front.App, "mspaint", StringComparison.OrdinalIgnoreCase);
            int at = ran.FindLastIndex(x => x.Verb == "open" || x.Verb == "read" && Regex.IsMatch(x.Text, @"^\W?[A-Za-z]:\\")); var since = ran.Skip(at + 1).ToList();
            bool empty = paper && at >= 0 && ran[at].Verb == "open" && Apps.Exe(ran[at].Target) == "notepad", marked = paper && since.Any(x => x.Verb == "key" && Regex.IsMatch(x.Text, @"\bctrl\+a\b", RegexOptions.IgnoreCase)), written = since.Any(x => x.Verb == "type"); var last = ran.LastOrDefault();
            switch (a.Verb)
            {
                case "open":
                    {
                        if (a.Target.Contains("{"))       // what a file or a search has just given
                        {
                            string real = body.Filled(a.Target); if (real == null) return false; if (Body.Address1(real) != null) return Regex.IsMatch(goal, "网址|链接|网页|页面|地址|url|link", RegexOptions.IgnoreCase); var found = Regex.Match(real, @"^[A-Za-z]:\\.*$"); if (!found.Success || !File.Exists(found.Value) && !Directory.Exists(found.Value)) return false;
                            for (string d = Path.GetDirectoryName(found.Value); d != null && d.Length > 3; d = Path.GetDirectoryName(d)) if (goal.IndexOf(d, StringComparison.OrdinalIgnoreCase) >= 0) return true; return false;
                        }
                        var url = Regex.Match(a.Target, @"https?://([^/\s]+)", RegexOptions.IgnoreCase); if (url.Success) return goal.IndexOf(url.Groups[1].Value, StringComparison.OrdinalIgnoreCase) >= 0; var path = Regex.Match(a.Target, @"[A-Za-z]:\\.*$");
                        if (path.Success) { string p = path.Value.Trim().Trim('"', '」'); return (File.Exists(p) || Directory.Exists(p)) && (body.Looping && Under(goal, p) || Meant(goal, p) || Meant(goal, p.TrimEnd('\\')) || p.TrimEnd('\\').Length <= 2); } return Apps.Known(a.Target.Trim()) || a.Target.Trim() == "此电脑" || Body.Page(a.Target) != null;
                    }
                case "read": { var file = Regex.Match(a.Text, @"^\W?([A-Za-z]:\\[^「」""“”<>|*?]+?\.\w{1,6})(?!\w)"); return !file.Success || Meant(goal, file.Groups[1].Value) || goal.IndexOf(Path.GetDirectoryName(file.Groups[1].Value), StringComparison.OrdinalIgnoreCase) >= 0; }
                case "get": case "data": case "calc": case "find": case "tree": case "each": case "glean": case "compose": return true; case "next": case "note": return body.Looping;
                case "wait": return a.Count <= 3000;
                case "click": case "double": case "right":
                    if (draws && a.Verb == "click" && a.Hold == null && Body.Corner(a.Target) && Bare(a.Target).Contains("左上"))       // words in a picture need the text tool first
                    {
                        string l2; if (drawn.Wait(1200)) while (script.TryTake(out l2)) Take(l2); if (ready.Count < 2 || ready.ElementAt(1).Verb != "type") return false; if (last == null || last.Verb != "click" || !Regex.IsMatch(Bare(last.Target), "^(?:文本|文字|text|a)(?:工具)?$")) ahead = Grammar.Parse("click 文本"); return true;
                    }
                    return a.Hold == null && body.Plainly(a.Target, false);
                case "fill": return (Said(goal, a.Text) || Dated(goal, a.Text)) && (body.Measures8(a) || body.Offered6(a.Target, a.Text) != null || body.Plainly(a.Target, true));
                case "type":
                    if (draws) return Said(goal, a.Text) && last != null && last.Verb == "click" && Body.Corner(last.Target);
                    if (front.Title == "计算器" || front.Title == "Calculator") { string on, want; if (!Said(goal, a.Text) || !Regex.IsMatch(a.Text.Trim(), @"^[\dA-Fa-f.,+\-*/^×÷−()=%\s]*\d[\dA-Fa-f.,+\-*/^×÷−()=%\s]*$")) return false; if (!body.Based(goal, a.Text.Trim(), out on, out want)) return true; if (want == null) return false; if (on != want) ahead = Grammar.Parse("click " + want); return true; }       // a number for the calculator is no text for a file
                    if (!Said(goal, Label6(Body.Unpicked(said1.Text))) || last != null && last.Verb == "save") return false; if (!written && Regex.IsMatch(goal, "第[二2]行|一行一|每行|逐行|分行") && body.High(a.Text) == 1 && !More6()) return false; if (empty || marked) return true; if (!written && body.Wanted() != null) { ahead = Grammar.Parse("open 记事本"); return true; } return false;       // an answer goes on an empty page, never behind the text that was read
                case "key":
                    {
                        var keys = a.Text.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (keys.Length == 0 || keys.Length > 3) return false;
                        return keys.All(k => k == "enter" ? (empty || marked) && written || last != null && last.Verb == "fill" && Regex.IsMatch(last.Target, "搜索|查找|search|地址", RegexOptions.IgnoreCase) : k == "ctrl+a" || k == "ctrl+end" ? paper : k == "esc" ? front.Class == "#32770" : k == "alt+enter" ? folder && at >= 0 && ran[at].Verb == "open" : k == "ctrl+p" ? paper && printing.IsMatch(goal) && Meant(goal, body.Paper1() ?? "?") : k == "alt+f4" ? paper && last != null && last.Verb == "save" : k == "ctrl+s" ? paper && marked && written && Meant(goal, body.Paper1() ?? "?") : false);
                    }
                case "save": return (Meant(goal, a.Target) || body.Looping && Under(goal, a.Target)) && (paper && (empty || marked) && written || draws && Body.pictures.IsMatch(a.Target.Trim(' ', '「', '」', '"')) || front.Class == "#32770" && ran.LastOrDefault(x => x.Verb != "wait" && x.Verb != "look") != null && ran.Last(x => x.Verb != "wait" && x.Verb != "look").Verb == "click" && printing.IsMatch(ran.Last(x => x.Verb != "wait" && x.Verb != "look").Target ?? "") && Regex.IsMatch(a.Target, @"\.(?:pdf|xps|oxps)\W*$", RegexOptions.IgnoreCase));       // words are never saved from Paint
                case "unzip": case "zip": return (said1.Target.Contains("{") || Meant(goal, a.Target) || Said(goal, a.Target)) && (a.To.Length == 0 || Meant(goal, a.To) || Under(goal, a.To) || Said(goal, a.To)) && (Regex.IsMatch(a.Target, @"^\W?[A-Za-z]:\\") || folder || body.Shelved);
                case "mkdir": { if (a.Target.Contains("{")) return folder || body.Shelved || Regex.IsMatch(a.Target, @"^\W?[A-Za-z]:\\"); if (!Said(goal, Regex.Replace(a.Target, @"[A-Za-z]:\\[^,，、;；「」]*\\(?=[^\\,，、;；「」]*(?:[,，、;；「」]|$))", m => Regex.Replace(m.Value.TrimEnd('\\'), @"^(.*)$", x => Directory.Exists(x.Value) ? " " : x.Value + " "))) || a.To.Length > 0 && !Said(goal, a.To) && !Directory.Exists(a.To)) return false; return folder || body.Shelved || Regex.IsMatch(a.Target, @"^\W?[A-Za-z]:\\") || Regex.IsMatch(a.To, @"^\W?[A-Za-z]:\\"); }
                case "shortcut": return (a.Target.Contains("{") || Said(goal, a.Target)) && (a.To.Length == 0 || Said(goal, a.To) || a.To.Contains("{"));
                case "rename": return a.Text.Length > 0 && (Said(goal, said1.Text) || said1.Text.Contains("{")) && (folder || body.Shelved || Regex.IsMatch(a.Text, @"\s(?:in|在)\s*[「""]?[A-Za-z]:\\") && Under(goal, Regex.Match(a.Text, @"[A-Za-z]:\\[^「」""{}]+$").Value + "\\x")); case "move": case "copy": return (said1.Target.Contains("{") || Said(goal, a.Target)) && (Said(goal, a.To) || said1.To.Contains("{")) && (folder || body.Shelved);
                default: return false;
            }
        }

        static readonly System.Text.RegularExpressions.Regex label6 = new System.Text.RegularExpressions.Regex(@"[^{}\d⏎]{1,14}(?=\{)|(?<=\})[^{}\d⏎]{1,8}");
        /// <summary>计划结束,{最后}: the words around a value only say what it is. The value itself was looked up or worked out.</summary>
        internal static string Label6(string text) { return string.Join("⏎", text.Split('⏎').Select(l => l.IndexOf('{') < 0 ? l : label6.Replace(l, m => m.Value.Any(char.IsLetter) ? "" : m.Value))); }

        /// <summary>The lines of the fast model as they come. As long as it has not said a word, and the plan is there and can go on by itself, nobody waits for it.</summary>
        IEnumerable<string> Heard8(System.Collections.Concurrent.BlockingCollection<string> lines, string goal, Action passed)
        {
            bool spoke = false, vain = false; string l;
            while (true)
            {
                if (lines.TryTake(out l, spoke || vain ? System.Threading.Timeout.Infinite : 15)) { spoke = true; yield return l; continue; }
                if (lines.IsCompleted) yield break; if (spoke || vain || stop.IsCancellationRequested || turned8 || !drawn.IsSet || !decided9.IsSet) continue; if (Ready8(goal)) { passed(); yield break; } vain = true;
            }
        }

        /// <summary>The plan is written, it begins with what has been done, and its next step needs nobody to look at the screen first. When it does not, everything is left as it was.</summary>
        bool Ready8(string goal)
        {
            if (strayed || ran.Count == 0 || broken6 != null || Mine9(0)) return false; string l; while (script.TryTake(out l)) Take(l); var was = ready.ToList(); int m = matched, k = taken; bool over; Act ahead, next = null;
            if (Caught5() && !strayed && (next = Next(0, out over)) != null && next.Verb != "done" && next.Verb != "?" && Plain(goal, next, out ahead)) return true;
            strayed = false; matched = m; taken = k; ready.Clear(); foreach (var x in was) ready.Enqueue(x); return false;
        }

        readonly Dictionary<Act, IntPtr> seen8 = new Dictionary<Act, IntPtr>();       // the window in which something was read
        static readonly System.Text.RegularExpressions.Regex single8 = new System.Text.RegularExpressions.Regex("^(?:大?标题|题目|名称|名字|姓名|作者|价格|售价|单价|总价|数量|金额|日期|时间|电话|手机号?|邮箱|地址|网址|编号|单号|型号|版本号?)$");       // one short thing each, never a whole page
        /// <summary>
        /// The fast one is about to write something under a name that the plan gives to something else: 标题 is the whole page with the one, and the heading with the other.
        /// The plan has been thought about, so what it says goes. It is looked up where the fast one has looked, before anything wrong is written.
        /// </summary>
        void Meant8(Act a)
        {
            if (a.Verb != "type" && a.Verb != "fill" && a.Verb != "save" || body.Looping || strayed) return; foreach (var n in System.Text.RegularExpressions.Regex.Matches((a.Text ?? "") + " " + (a.Target ?? ""), @"\{([^{}.]+)[^{}]*\}").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value.Trim()).Distinct().ToList())
            {
                var was = ran.LastOrDefault(x => Called6(x) == n); IntPtr at; if (was == null || was.Verb != "read" || !seen8.TryGetValue(was, out at) || !Native.IsWindow(at)) continue; if (!drawn.IsSet && (!single8.IsMatch(n) || !drawn.Wait(2600))) continue;
                string[] all; lock (outline) all = outline.ToArray(); var p = all.SelectMany(Grammar.Split).Select(Grammar.Parse).FirstOrDefault(x => x != null && Called6(x) == n); if (p == null || p.Verb != "get" || p.Target.IndexOf('{') >= 0 && Worded6(p)) continue;
                IntPtr here = Native.GetForegroundWindow(); if (here != at) Windows.Raise(at); var o = Step(p); string what = Grammar.Told(p, scene8) + (o.Ok ? (o.Note.Length > 0 ? " → " + o.Note : " → 完成") : " → 没做成：" + o.Note); log.Add(o.Ok ? "act" : "miss", what, "ms", o.Ms, "of", gone7, "by", "plan's meaning"); if (here != at && Native.IsWindow(here)) Windows.Raise(here); if (!o.Ok) continue; past.Add(what); trail.Add(what); ran.Add(p); Found5(p);
            }
        }
        Scene scene8;

        long planned8; volatile bool spoken8;       // when the plan was asked for, and whether any of it has come
        static readonly HashSet<string> alone8 = new HashSet<string> { "zip", "unzip", "move", "copy", "rename", "shortcut", "mkdir" };

        /// <summary>The plan has come, and does in one step of the program's own what the fast model has only begun to do by hand: something is open, at most a menu, and nothing has been changed. The menu is closed, and the plan goes on from here.</summary>
        bool Shorter8(string goal, Act a)
        {
            if (strayed || broken6 != null || body.Looping || ran.Count == 0 || !drawn.IsSet || !decided9.IsSet || Mine9(0) || a.Verb != "right" && a.Verb != "click" && a.Verb != "double" && a.Verb != "key" && a.Verb != "drag") return false; if (!ran.All(x => x.Verb == "open" || x.Verb == "right" || x.Verb == "wait" || x.Verb == "look" || x.Verb == "get" || x.Verb == "scroll")) return false;
            string l; while (script.TryTake(out l)) Take(l); var left = ready.ToList(); int skip = 0; while (skip < left.Count && left[skip].Verb == "open" && ran.Any(x => x.Verb == "open" && Alike(x, left[skip]))) skip++; Act ahead; if (skip >= left.Count || !alone8.Contains(left[skip].Verb) || !Plain(goal, left[skip], out ahead) || ahead != null) return false;
            if (ran[ran.Count - 1].Verb == "right") Hand.Press("esc"); ready.Clear(); foreach (var x in left.Skip(skip)) ready.Enqueue(x); taken += skip; matched = ran.Count; log.Add("follow", "计划里有更快的做法，不用一步步点：" + left[skip].Raw); return true;
        }

        static readonly Regex ways5 = new Regex(@"^(?:文件|编辑|查看|视图|开始|插入|工具|更多|选项|帮助|所有应用|全部)$|菜单|导航|选项卡|标签页?|下拉|展开|横线|侧边栏");
        /// <summary>A step that changes nothing: it only shows more of what there is to choose.</summary>
        static bool Way5(Act x) { return x.Verb == "wait" || x.Verb == "look" || x.Verb == "click" && x.Hold == null && (Body.Unfolds8(x.Target) || ways5.IsMatch(Bare(x.Target ?? ""))); }

        /// <summary>Lays what has been done so far against the plan. False when the plan does not begin like that, or is not there yet.</summary>
        bool Caught5()
        {
            bool over;
            while (matched < ran.Count)       // what has been done so far has to be the way the plan begins
            {
                // What only looked has changed nothing: the step of the plan still follows.
                var done = ran[matched]; if (done.Verb == "wait" || done.Verb == "look") { matched++; continue; } var p = Next(Patience, out over); if (p == null) { if (over) strayed = true; return false; }
                if (p == broken6)       // the step that could not be read: whatever gives its result, or the same step in other words, stands for it
                {
                    int way = Stands6(done, p); if (way > 0) { ready.Dequeue(); taken++; matched++; broken6 = null; log.Add("follow", "补好了：" + done.Raw); continue; } if (way == 0) { matched++; continue; } strayed = true; log.Add("follow", "没有照计划走：做的是 " + done.Raw + "，计划是 " + p.Raw); return false;
                }
                if (p.Verb == "save" && done.Verb == "click" && printing.IsMatch(done.Target ?? "") && Regex.IsMatch(p.Target, @"\.(?:pdf|xps|oxps)\W*$", RegexOptions.IgnoreCase)) { matched++; continue; }       // the button in the print window comes before the path
                if (Folder6(matched)) { matched += 3; continue; } if (Called6(done) != null && Called6(done) == Called6(p) && (done.Verb == "data" || done.Verb == "calc" || done.Verb == "glean" || done.Verb == "compose") && (p.Verb == "data" || p.Verb == "calc" || p.Verb == "glean" || p.Verb == "compose")) { ready.Dequeue(); taken++; matched++; continue; }       // the same result under the same name
                if (done.Verb == "open" && done.Target.Trim().StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase) && p.Verb == "open" && Regex.IsMatch(p.Target.Trim(' ', '「', '」'), @"^(?:(?:Windows\s*)?设置|ms-settings:)$", RegexOptions.IgnoreCase))       // the page itself is open already: the plan goes there step by step
                {
                    drawn.Wait(1500); string l1; while (script.TryTake(out l1)) Take(l1); var names = ready.Skip(1).TakeWhile(x => x.Verb == "click" && x.Hold == null).Take(3).Select(x => x.Target.Trim(' ', '「', '」', '"')).ToList(); int k = names.Count;
                    for (; k > 0; k--) { var to = Body.Page("设置 > " + string.Join(" > ", names.Take(k))); if (to != null && to.Count == 1 && string.Equals(to[0], done.Target.Trim(), StringComparison.OrdinalIgnoreCase)) break; }
                    if (k > 0) { for (int i = 0; i <= k; i++) { ready.Dequeue(); taken++; } matched++; continue; } if (names.Count == 0 && done.Target.Trim().Length > 12) { ready.Dequeue(); taken++; matched++; continue; }       // it only says that Settings is to be opened, and the right page of it is there already
                }
                if (done.Verb == "click" && p.Verb == "click" && opener.IsMatch(Bare(done.Target)) && !Alike(done, p)) { matched++; continue; } if (done.Verb == "click" && p.Verb == "click" && Body.Unfolds8(p.Target) && !Alike(done, p))       // the plan opens the menu first. The program has found its own way through it
                {
                    string l8; while (script.TryTake(out l8)) Take(l8); if (ready.Count < 2 && drawn.Wait(1500)) while (script.TryTake(out l8)) Take(l8); if (ready.Count > 1 && Alike(done, ready.ElementAt(1))) { ready.Dequeue(); taken++; continue; }
                }
                if (done.Verb == "type" && p.Verb == "fill" && Bare(done.Text).Length > 0 && Bare(done.Text) == Bare(p.Text)) { ready.Dequeue(); taken++; matched++; continue; }       // the box had the cursor already
                if (done.Verb == "fill" && p.Verb == "click" && Bare(done.Text).Length > 0) { string l7; if (ready.Count < 2 && drawn.Wait(1500)) while (script.TryTake(out l7)) Take(l7); var n7 = ready.Skip(1).FirstOrDefault(); if (n7 != null && (n7.Verb == "type" || n7.Verb == "fill") && Bare(n7.Text) == Bare(done.Text)) { ready.Dequeue(); ready.Dequeue(); taken += 2; matched++; continue; } }
                if (done.Verb == "click" && !Alike(done, p) && Way5(p))       // the same place, reached by another way: the plan goes on behind it
                {
                    string l9; if (!drawn.IsSet) drawn.Wait(1500); while (script.TryTake(out l9)) Take(l9); int k9 = 1; while (k9 < ready.Count && k9 < 4 && !Alike(done, ready.ElementAt(k9)) && Way5(ready.ElementAt(k9))) k9++;
                    if (k9 < ready.Count && k9 < 4 && Alike(done, ready.ElementAt(k9))) { log.Add("follow", "绕过了 " + string.Join("、", ready.Take(k9).Select(x => x.Raw)) + "，接着照计划走"); for (int i = 0; i < k9; i++) { ready.Dequeue(); taken++; } continue; }
                } if (done.Verb == "get" && p.Verb == "get" && Label5(done.Target) == Label5(p.Target)) { string n5 = Name5(p.Target), v5; if (!found5.TryGetValue(done, out v5)) v5 = null; if (n5 == null || v5 != null) { if (n5 != null && Name5(done.Target) != n5) body.Call5(n5, v5); ready.Dequeue(); taken++; matched++; continue; } } if (Alike(done, p)) { ready.Dequeue(); taken++; matched++; } else if (done.Verb == "open" && p.Verb == "open" && Regex.IsMatch(done.Target, @"\s([A-Za-z]:\\|https?://)") && done.Target.StartsWith(p.Target.Trim() + " ", StringComparison.OrdinalIgnoreCase)) { ready.Dequeue(); taken++; } else if (done.Verb == "open" && p.Verb != "open" || done.Verb == "read" || done.Verb == "get" || done.Verb == "scroll" || done.Verb == "note") matched++; else if (Visited5()) continue; else { strayed = true; log.Add("follow", "没有照计划走：做的是 " + done.Raw + "，计划是 " + p.Raw); return false; }
            }
            if (ready.Count > 0 && ready.Peek().Verb == "get" && ran.Any(x => x.Verb == "note" || x.Verb == "get")) { string k5 = Label5(ready.Peek().Target), n5 = Bare(Name5(ready.Peek().Target) ?? ""); if (Known5().Any(x => x.Key == k5 || Near5(x.Key, k5) || Near5(x.Key, n5))) Visited5(); }       // the plan starts with something that is known by now
            return true;
        }

        int sought7; Act broken6; int mended6;       // the step of the plan that was written in a way the program does not know, and how often that has happened

        /// <summary>Steps that are nothing but words: when one of them fails, the screen is as it was, and the rest of the plan is still good.</summary>
        static bool Worded6(Act a) { return a.Verb == "data" || a.Verb == "calc" || a.Verb == "glean" || a.Verb == "compose" || a.Verb == "each" || a.Verb == "get" && Regex.IsMatch(a.Target ?? "", @"(?:从|来自|\bfrom\b|\bin\b)\s*\{", RegexOptions.IgnoreCase); }

        /// <summary>Looking something up under a name of its own. When it is not found here, nothing has changed, and whoever finds it gives it that name.</summary>
        static bool Looked7(Act a) { return a.Verb == "get" && Called6(a) != null || a.Verb == "find" && Called6(a) != null; }

        /// <summary>The name a step gives its result.</summary>
        static string Called6(Act a) { string s = a.Verb == "get" || a.Verb == "find" ? a.Target : a.Verb == "data" || a.Verb == "calc" || a.Verb == "read" || a.Verb == "glean" || a.Verb == "compose" ? a.Text : null; return s == null ? null : Name5(s); }

        /// <summary>Whether what was done stands for the step that could not be read: 1 yes, 0 it only prepares it, -1 it is something else.</summary>
        int Stands6(Act done, Act p)
        {
            string n = Called6(done), want = Called6(p); if (done.Verb == "scroll" || done.Verb == "note") return 0; if (Looked7(p) && !Worded6(p) && (done.Verb == "click" || done.Verb == "tree" || done.Verb == "key" || done.Verb == "wait" || done.Verb == "fill")) return ++sought7 > 5 ? -1 : 0; if (done.Verb == "each" || p.Verb == "each") return done.Verb == p.Verb ? 1 : done.Verb == "data" || done.Verb == "calc" || done.Verb == "get" ? 0 : -1;
            if (done.Verb != "data" && done.Verb != "calc" && done.Verb != "get" && done.Verb != "read" && done.Verb != "glean" && done.Verb != "compose") return -1; if (want == null) return done.Verb == p.Verb ? 1 : 0; return n == want ? 1 : 0;
        }

        /// <summary>A new folder that the goal names was made by hand first. Saving into it would have made it as well, so the plan is not disturbed.</summary>
        bool Folder6(int at) { return at + 2 < ran.Count && ran[at].Verb == "key" && Bare(ran[at].Text) == "ctrl+shift+n" && ran[at + 1].Verb == "type" && Said(body.Goal, ran[at + 1].Text) && ran[at + 2].Verb == "key" && Bare(ran[at + 2].Text) == "enter"; }

        /// <summary>One line is typed, and the plan goes on typing behind it.</summary>
        bool More6() { for (long t = Clock.Ms; ready.Count < 2 && !script.IsCompleted && Clock.Ms - t < 900; ) { string l; if (script.TryTake(out l, 60)) Take(l); } var next = ready.Skip(1).FirstOrDefault(); return next != null && (next.Verb == "type" || next.Verb == "each" || next.Verb == "key" && Regex.IsMatch(next.Text.Trim(), "^(enter|return)$", RegexOptions.IgnoreCase)); }

        /// <summary>Takes in the plan until it has a step of this kind, or is complete. Notepad is opened with the file of the answer, so the line that says which one is worth a short wait.</summary>
        void Until6(string verb, int ms) { string l; for (long t = Clock.Ms; Clock.Ms - t < ms && !script.IsCompleted && !ready.Any(x => x.Verb == verb); ) if (script.TryTake(out l, 60)) Take(l); }

        /// <summary>For checking without a model: what is left of a plan once these steps are done. The steps, a line ---, and the plan. Behind a get stands => and what it gave.</summary>
        public string Rest5(string[] lines)
        {
            int cut = Array.IndexOf(lines, "---"); foreach (var l in lines.Take(cut)) { var two = l.Split(new[] { " => " }, 2, StringSplitOptions.None); var a = Grammar.Parse(two[0]); if (a == null) return "?? " + l; if (a.Verb == "get" && two.Length > 1) { body.Call5(into5.Replace(a.Target, "").Trim(), two[1]); if (Name5(a.Target) != null) body.Call5(Name5(a.Target), two[1]); } ran.Add(a); Found5(a); }
            foreach (var l in lines.Skip(cut + 1)) script.Add(l); script.CompleteAdding(); drawn.Set(); bool goes = Caught5(); string x1; while (script.TryTake(out x1)) Take(x1); return (goes ? "" : "strayed: ") + string.Join(" / ", ready.Select(x => x.Raw)) + " # " + string.Join(", ", ready.SelectMany(x => Regex.Matches(x.Raw, @"\{([^{}]+)\}").Cast<Match>().Select(m => m.Groups[1].Value)).Distinct().Select(n => n + "=" + body.Kept5(n)));
        }

        /// <summary>Carries the plan on from where things stand. True when it came to its end with something written: then the task is done, and only the check is left.</summary>
        bool Follow(string goal, ref int actions, out Task<string[]> early)
        {
            early = null; if (strayed || ran.Count == 0 && !again8) return false; bool over; int steps = 0; string why = null; if (!Caught5()) return false;
            body.Swift = true; Act last = null; Draft sooner = null;
            try
            {
                while (true)
                {
                    var a = Next(Patience, out over); if (a == null) { if (!over || strayed) { why = strayed ? "看不懂的一行" : null; return false; } break; } if (a.Verb == "done") break; if (Again(a) && ran.Count > 0 && ran[ran.Count - 1].Verb == "save") { log.Add("follow", "刚存过，不用再按：" + a.Raw); ready.Dequeue(); taken++; steps++; continue; } if (a.Verb == "save" && !Since().Any(x => x.Verb == "type")) { Mend(goal); a = ready.Peek(); }
                    if (stop.IsCancellationRequested || turned8) return false; if (!quiet8.Contains(a.Verb) && Yield8()) { past.Add(Hands8); why = "他动过电脑，看一眼"; return false; } if (stop.IsCancellationRequested || turned8) return false; Act ahead; Foresee(goal);
                    if (a.Verb == "click" && a.Hold == null && ready.Count > 1 && (ready.ElementAt(1).Verb == "click" || ready.ElementAt(1).Verb == "fill" || ready.ElementAt(1).Verb == "get") && body.Heading(a.Target) && body.Plainly(ready.ElementAt(1).Target, ready.ElementAt(1).Verb == "fill")) { past.Add(a.Raw + " → 这是一个标题，不用点"); log.Add("follow", "标题，不用点：" + a.Raw); ready.Dequeue(); taken++; steps++; continue; }       // 转换器, and below it 温度
                    if (a.Verb == "read" && Body.Paged(goal) > 1 && Body.Paged(a.Text) == 1 && Alone(a)) { int n1 = Body.Paged(goal); string p1 = n1 < 60 ? "前 " + n1 + " 页" : "全部页"; ready.Dequeue(); var rest1 = ready.ToList(); ready.Clear(); a = Grammar.Parse("read " + p1 + " " + a.Text); ready.Enqueue(a); foreach (var x in rest1) ready.Enqueue(x); log.Add("follow", "目标要" + p1 + "，一次读完：" + a.Raw); }
                    Act paper8 = null; if (a.Verb == "open" && !body.Looping && a.Target.IndexOfAny(new[] { '\\', '{' }) < 0 && Apps.Exe(a.Target.Trim()) == "notepad" && !spares8.IsMatch(goal) && body.Paper1() != null)       // a new page is planned for the words of a file that lies open in front: they are changed there, and no other window is written over it
                    {
                        Until6("save", 900); var l8 = ready.Take(3).ToList(); if (l8.Count == 3 && l8[0] == a && l8[1].Verb == "type" && l8[2].Verb == "save" && Meant(goal, l8[2].Target) && body.Front8(l8[2].Target)) { paper8 = a; var rest8 = ready.Skip(1).ToList(); ready.Clear(); a = Grammar.Parse("key ctrl+a"); ready.Enqueue(a); foreach (var x in rest8) ready.Enqueue(x); log.Add("follow", "这个文件就开在前面，直接在里面改：" + l8[2].Target.Trim()); }
                    }
                    if (a == broken6 || !Plain(goal, a, out ahead)) { why = a.Raw; return false; }       // somebody looks at the screen. When that comes to the same step, the plan goes on behind it
                    int from = taken; if (ahead == null) { ready.Dequeue(); taken++; } else a = ahead; var first = paper8 ?? a; if ((a.Verb == "open" || paper8 != null) && !body.Looping && !Sound8) { string l; if (drawn.IsSet) while (script.TryTake(out l)) Take(l); var known1 = drawn.IsSet ? new[] { first }.Concat(ready).ToList() : null; sooner = Sooner(goal, first, () => { if (known1 != null) return known1; var left = Left(from); if (left != null && ahead != null) left.Insert(0, first); return left; }); } Say(Grammar.Plain(a, null)); bool end = script.IsCompleted && (ready.Count == 0 || ready.Peek().Verb == "done" || ready.All(x => x.Verb == "done" || Again(x)));
                    if (brain != null && a.Verb == "save" && end && !body.Looping && !Sound8 && !body.Named1(a.Target)) { var asked = Asked(goal, "", a.Raw); early = Task.Run(() => { string said = "", no = Verdict(asked, ref said); return new[] { no, said }; }); }
                    if (a.Verb == "open") { if (Apps.Exe(a.Target.Trim()) == "notepad") Until6("save", 1800); body.Awaits(ready); } body.Ahead8 = () => Peek8(null); Outcome o; try { o = a.Verb == "next" ? Repeat(a) : Step(a); } finally { body.Ahead8 = null; } if (a.Verb == "open") body.Awaits(null); actions++; steps++; if (o.Halted) { past.Add(a.Raw + " → " + o.Note); strayed = true; early = null; return false; } string what = a.Raw + (o.Ok ? (o.Note.Length > 0 ? " → " + o.Note : " → 完成") : " → 没做成：" + o.Note); past.Add(what); log.Add(o.Ok ? "act" : "miss", what, "ms", o.Ms, "by", "plan");
                    var hit = a.Verb == "click" ? Regex.Match(o.Note, "点到了[^「」]*「([^」]+)」") : Match.Empty; if (hit.Success && !Body.Corner(a.Target) && !Bare(hit.Groups[1].Value).Contains(Bare(a.Target)) && !Bare(a.Target).Contains(Bare(hit.Groups[1].Value))) { early = null; strayed = true; why = "点到的是别的，看一眼：" + a.Raw; ran.Add(a); return false; }       // it was aimed at by eye, and something else was hit
                    if (!o.Ok || o.Break || o.Note.Contains("画面没有变化")) { early = null; if (o.Made) puzzled = true; if (!o.Ok && !o.Break && ahead == null && mended6 < 4 && (Worded6(a) || Looked7(a))) { mended6++; sought7 = 0; broken6 = a; var l6 = ready.ToList(); ready.Clear(); ready.Enqueue(a); foreach (var x in l6) ready.Enqueue(x); taken--; matched = ran.Count; why = "这一步的写法不对，补好它再接着照计划走：" + a.Raw; return false; } strayed = true; why = "这一步没成：" + a.Raw; return false; }
                    ran.Add(a); Found5(a); matched = ran.Count; trail.Add(what); last = a; if (a.Verb == "data" && body.Doubt) { strayed = true; why = "可能是两个意思，看一眼：" + a.Raw; return false; } if (a.Verb == "data" && !body.Looping && o.Note.StartsWith("没有", StringComparison.Ordinal)) { strayed = true; why = "一行也没有，看一眼：" + a.Raw; return false; }
                }
                if (early == null) early = Judged(sooner); strayed = true; bool ended = last != null && (last.Verb == "save" || last.Verb == "next" || last.Verb == "move" || last.Verb == "copy" || last.Verb == "shortcut" || last.Verb == "zip" || last.Verb == "unzip" || last.Verb == "mkdir" || last.Verb == "rename" || last.Verb == "key" && Regex.IsMatch(last.Text, @"\bctrl\+s$", RegexOptions.IgnoreCase)); why = ended ? "做到最后一步了" : "计划做完了，看一眼"; return ended;
            }
            finally { halt6 = why; body.CatchUp(last != null && last.Verb == "read"); if (why != null || steps > 0) log.Add("follow", why ?? "等下一步", "steps", steps); }
        }
    }
}
