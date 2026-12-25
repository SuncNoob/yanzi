using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>A way that is known already, for the wish that is said now. Same: it was said in these very words before. Done, Said: what the steps came to when they were last judged right, and what was answered then.</summary>
    sealed class Way { public string Steps, Said; public string[] Done; public bool Same; }

    /// <summary>
    /// What has been done once is not thought out a second time. The same wish goes by the steps that led there. A wish that differs only in its files, figures, days and quoted words gets those steps with the new ones put in.
    /// And when the very same steps have been judged right before, and each of them comes to the same kind of thing again, then the judgement holds: the program compares, and nobody has to be asked.
    /// </summary>
    static class Proved
    {
        // ---- whether steps may be done again as they are ----
        static readonly Regex changing = new Regex("最新|最近|最上|最下|最前面|最后一|第[一二三四五1-5](?:个|条|篇|张|封|项|名|位|首|部)|首[条个篇张]|头条|今[天日早晚年]|昨[天日晚]|明[天日早晚年]|后天|前天|本[周月季年]|这周|这个?月|上(?:周|个?月|星期)|下(?:周|个?月|星期)|当前|现在|此刻|刚才|刚刚|热门|热搜|推荐|随便|任意|未读|没(?:读|看|处理|完成|回)|新的|哪|谁|榜|新闻");
        static readonly Regex road = new Regex(@"[A-Za-z]:\\[^""「」<>|\r\n]*"), sheet = new Regex(@"[^\s\\/:*?""<>|「」，。、；=]+\.(?:txt|csv|tsv|xlsx?|docx?|pptx?|pdf|png|jpe?g|gif|bmp|webp|md|log|zip|json|mp[34]|mov|wav|m4a|html?|ics)\b", RegexOptions.IgnoreCase), figure = new Regex(@"\d+(?:\s?[-/.:年月]\s?\d+)*\s?日?");
        static readonly HashSet<string> aimed = new HashSet<string> { "click", "double", "right", "open", "find", "read", "drag" }, counts = new HashSet<string> { "calc", "data", "key", "wait", "scroll" }, own = new HashSet<string> { "look", "ask" }, minded = new HashSet<string> { "extract", "write", "glean", "compose", "click?" };

        static bool Named(string goal, string path)
        {
            path = Regex.Replace(path.Trim(), @"\s+(?:为|记为|存为)?\s*$", "").TrimEnd('\\', ' ', '，', ','); if (path.Length <= 2 || Pilot.Meant(goal, path)) return true; string name = path.Substring(path.LastIndexOf('\\') + 1); return (name.IndexOf('*') >= 0 || name.Trim().Length == 0) && Pilot.Under(goal, path);
        }

        /// <summary>Whether everything in these steps comes from the wish itself or stays the same from day to day. What somebody has read off the screen once, or made up, does not.</summary>
        internal static bool Settled(string goal, string steps)
        {
            var l = steps.Split('\n').Where(x => x.Trim().Length > 0).Select(Grammar.Parse).ToList(); if (l.Count < 2 || l.Any(a => a == null || own.Contains(a.Verb))) return false; bool loose = changing.IsMatch(goal); foreach (var a in l)
            {
                if (a.Verb == "done" || a.Verb == "next") continue; if ((a.Verb == "type" || a.Verb == "fill" || a.Verb == "note") && !Pilot.Said(goal, Pilot.Label6(a.Text)) && !Pilot.Dated(goal, a.Text)) return false;
                if (loose && aimed.Contains(a.Verb) && !Pilot.Said(goal, a.Target ?? "")) return false; string s = Regex.Replace(a.Raw, @"\{[^{}]*\}", "#"); bool ok = true;
                foreach (var part in Regex.Split(s, @"\s+(?:->|=>|=|in|from|为|到|sort|where)\s+|,\s+(?=[A-Za-z]:\\)")) { var p = road.Match(part); if (p.Success && !Named(goal, p.Value.Split('#')[0])) ok = false; } if (!ok) return false;
                string rest = Regex.Replace(road.Replace(s, " "), @"https?://\S+", m => { if (goal.IndexOf(m.Value.TrimEnd('/'), StringComparison.OrdinalIgnoreCase) < 0) ok = false; return " "; }); foreach (Match f in sheet.Matches(rest)) if (f.Value.IndexOf('*') < 0 && f.Value.IndexOf('#') < 0 && goal.IndexOf(f.Value, StringComparison.OrdinalIgnoreCase) < 0) ok = false; if (!ok) return false;
                if (!counts.Contains(a.Verb)) foreach (Match f in figure.Matches(rest)) if (f.Value.Count(char.IsDigit) > 1 && goal.IndexOf(f.Value.Trim(), StringComparison.Ordinal) < 0 && !Pilot.Dated(goal, f.Value)) return false;
            }
            return true;
        }

        // ---- the same thing with other files, figures and names ----
        static readonly Regex slot = new Regex(@"(?<u>https?://[^\s，。、；」”""]+)|(?<p>[A-Za-z]:\\(?:[^\s，。、；：:""“”「」<>|?*]*\.[A-Za-z0-9]{2,5}(?![A-Za-z0-9])|[^\s，。、；：:""“”「」<>|?*]*))|「(?<q>[^「」]+)」|“(?<q>[^“”]+)”|『(?<q>[^『』]+)』|""(?<q>[^""]+)""|(?<d>\d{4}\s*[-/.年]\s*\d{1,2}\s*[-/.月]\s*\d{1,2}\s*日?)|(?<f>[^\s\\/:*?""<>|「」，。、；：]+\.(?:txt|csv|tsv|xlsx?|docx?|pptx?|pdf|png|jpe?g|gif|bmp|webp|md|log|zip|json|mp[34]|mov|wav|m4a|html?|ics)(?![A-Za-z0-9]))|(?<n>\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);
        static readonly Regex before = new Regex("^(?:把|将|给|对|从|在|到|为|和|与|及|用|打开|读取?|存成?|叫)+");

        /// <summary>The wish without what changes from one time to the next, and these things one by one.</summary>
        static string Frame(string goal, out List<string[]> parts)
        {
            var o = new List<string[]>(); string frame = slot.Replace(goal, m =>
            {
                string kind = new[] { "u", "p", "q", "d", "f", "n" }.First(k => m.Groups[k].Success), v = m.Groups[kind].Value, left = ""; if (kind == "q" && Regex.IsMatch(v, @"^[A-Za-z]:\\")) kind = "p"; if (kind == "f") { left = before.Match(v).Value; if (left.Length < v.LastIndexOf('.')) v = v.Substring(left.Length); else left = ""; }
                o.Add(new[] { kind, v }); return left + "\u0001" + kind + "\u0002";
            }); parts = o; return Routes.Bare8(frame);
        }

        static int Put(ref string steps, string pattern, string mark) { int n = 0; steps = Regex.Replace(steps, pattern, m => { n++; return mark; }, RegexOptions.IgnoreCase); return n; }
        static string End(string name) { int i = name.LastIndexOf('.'); return i > name.LastIndexOf('\\') && i > 0 ? name.Substring(i).ToLowerInvariant() : ""; }

        /// <summary>The steps of an earlier wish with the files, figures and names of this one. Null when the wishes differ in anything else, or when it cannot be seen where one of these things goes.</summary>
        internal static string Carried(string was, string steps, string goal)
        {
            List<string[]> a, b; if (Frame(was, out a) != Frame(goal, out b) || a.Count != b.Count || a.Count == 0) return null; var pairs = new List<string[]>(); for (int i = 0; i < a.Count; i++)
            {
                if (a[i][0] != b[i][0]) return null; string x = a[i][1], y = b[i][1]; var known = pairs.FirstOrDefault(p => string.Equals(p[1], x, StringComparison.OrdinalIgnoreCase)); if (known != null) { if (known[2] != y) return null; continue; } pairs.Add(new[] { a[i][0], x, y });
            }
            pairs = pairs.Where(p => p[1] != p[2]).ToList(); if (pairs.Any(p => p[2].IndexOfAny(new[] { '{', '}', '\u0001' }) >= 0 || (p[0] == "p" || p[0] == "f") && End(p[1]) != End(p[2]))) return null; var marks = new List<string>(); Func<string, string> mark = to => { marks.Add(to); return "\u0001" + (char)(0x4000 + marks.Count) + "\u0002"; }; string l = steps;
            var whole = new Dictionary<string, int>(); foreach (var p in pairs.Where(p => p[0] == "p").OrderByDescending(p => p[1].Length)) whole[p[1]] = Put(ref l, Regex.Escape(p[1].TrimEnd('\\')) + (End(p[1]).Length > 0 ? "" : @"(?![^\\\s，,]*[^\\\s，,])"), mark(p[2].TrimEnd('\\')));       // every whole path first: two files can lie in one folder
            foreach (var p in pairs.OrderByDescending(p => p[1].Length))
            {
                string x = p[1], y = p[2]; int n = 0; if (p[0] == "p")
                {
                    n += whole[x]; string nx = x.TrimEnd('\\'), ny = y.TrimEnd('\\'); nx = nx.Substring(nx.LastIndexOf('\\') + 1); ny = ny.Substring(ny.LastIndexOf('\\') + 1);
                    if (nx.Length > 1 && ny.Length > 0 && nx != ny) n += Put(ref l, @"(?<![\w\\])" + Regex.Escape(nx) + @"(?![\w.])", mark(ny)); string dx = Path.GetDirectoryName(x.TrimEnd('\\')), dy = Path.GetDirectoryName(y.TrimEnd('\\')); if (End(x).Length > 0 && dx != null && dy != null && dx.Length > 3 && !string.Equals(dx, dy, StringComparison.OrdinalIgnoreCase)) n += Put(ref l, Regex.Escape(dx) + @"(?![^\\\s，,])", mark(dy));
                }
                else if (p[0] == "d")
                {
                    int[] dx = Day(x), dy = Day(y); if (dx == null || dy == null) return null; foreach (var f in new Func<int[], string>[] { d => d[0] + "-" + d[1].ToString("00") + "-" + d[2].ToString("00"), d => d[0] + "-" + d[1] + "-" + d[2], d => d[0] + "/" + d[1] + "/" + d[2], d => d[0] + "/" + d[1].ToString("00") + "/" + d[2].ToString("00"), d => d[0] + "年" + d[1] + "月" + d[2] + "日", d => d[0] + " 年 " + d[1] + " 月 " + d[2] + " 日", d => d[0] + "." + d[1] + "." + d[2] }) n += Put(ref l, @"(?<!\d)" + Regex.Escape(f(dx)) + @"(?!\d)", mark(f(dy)));
                }
                else if (p[0] == "n") n = Put(ref l, @"(?<![\d.])" + Regex.Escape(x) + @"(?!\d|\.\d)", mark(y));
                else n = Put(ref l, x.Length > 1 ? Regex.Escape(x) : @"(?<!\w)" + Regex.Escape(x) + @"(?!\w)", mark(y));
                if (n == 0) return null;       // it says something about the way that cannot be seen in the steps
            }
            return Regex.Replace(l, "\u0001(.)\u0002", m => marks[m.Groups[1].Value[0] - 0x4001]);
        }
        static int[] Day(string s) { var m = Regex.Match(s, @"(\d{4})\D+(\d{1,2})\D+(\d{1,2})"); return m.Success ? new[] { 1, 2, 3 }.Select(i => int.Parse(m.Groups[i].Value)).ToArray() : null; }

        // ---- whether it came to the same kind of thing ----
        static readonly Regex number = new Regex(@"\d+(?:[.,:/\-]\d+)*");
        /// <summary>What a step came to, without the figures that are different every time. Nothing stays nothing, and less than nothing stays that.</summary>
        static string Form(string did) { return number.Replace(did, m => m.Value.All(c => c == '0' || c == '.' || c == ',') ? "0" : "#"); }
        /// <summary>Steps whose outcome somebody has made up can never be told from their form.</summary>
        internal static bool Plain(string steps) { return steps.Split('\n').Select(Grammar.Parse).All(a => a != null && !minded.Contains(a.Verb)); }
        /// <summary>So far, every step has come to the same kind of thing as when it was judged right.</summary>
        internal static bool Alike(string[] was, IList<string> now) { return was != null && now.Count <= was.Length && now.Select((x, i) => Form(One(x)) == Form(was[i])).All(x => x); }
        internal static string One(string did) { return did.Replace("\r", "").Replace('\n', '⏎'); }

        /// <summary>The answer of the last time with the figures of this time in it. Null when one of them cannot be told.</summary>
        internal static string Again(string said, string[] was, IList<string> now, string goal)
        {
            if (string.IsNullOrEmpty(said)) return null; bool lost = false; string s = number.Replace(said, m =>
            {
                for (int i = 0; i < was.Length && i < now.Count; i++) { var a = number.Matches(was[i]).Cast<Match>().Select(x => x.Value).ToList(); int k = a.IndexOf(m.Value); if (k < 0) continue; var b = number.Matches(One(now[i])).Cast<Match>().Select(x => x.Value).ToList(); if (k < b.Count) return b[k]; }
                if (goal.IndexOf(m.Value, StringComparison.Ordinal) < 0) lost = true; return m.Value;
            }); return lost ? null : s;
        }

        /// <summary>For checking without a model. A line: the wish of before, its steps with ⏎ between them, the wish of now.</summary>
        internal static void Table(string file)
        {
            foreach (var line in File.ReadAllLines(file, Encoding.UTF8)) { var x = line.Split('\t'); if (x.Length < 3) continue; string steps = x[1].Replace('⏎', '\n'), l = Routes.Bare8(x[0]) == Routes.Bare8(x[2]) ? steps : Carried(x[0], steps, x[2]); Console.WriteLine((l == null ? "-" : (Settled(x[2], l) ? "" : "(not settled) ") + l.Replace("\n", " | ")) + "\t<\t" + x[2]); }
        }
    }
}
