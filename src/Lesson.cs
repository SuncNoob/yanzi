using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>
    /// Something explained in steps, one at a time, at the pace of the person. The model writes it once, the program turns the pages. Before the first page comes up everything in it that can be reckoned is reckoned:
    /// sums that stand in the text, lines written for checking, angles and lengths in the drawing. What does not hold goes back, and nobody ever sees it.
    /// </summary>
    sealed class Lesson
    {
        public sealed class Page { public string Title = "", Ask, Answer = "", Hint = ""; public List<string> Words = new List<string>(), Signs = new List<string>(); public Figure Figure; public int At; public bool New; /* a question of its own does not stand beside the drawing of another one */ public bool Pictured { get { return Figure.Any && (New || Ask == null || Regex.IsMatch(Ask, "图|这[个条]|∠|角|边|点|\\\\angle|\\\\triangle")); } } }
        public string Name = ""; public readonly List<Page> Pages = new List<Page>(); public readonly List<string> Doubts = new List<string>(), /* checks that failed although the lesson had gone back once for them: he never sees these lines, but whoever checks the whole is told */ Unread = new List<string>(); /* checks that cannot be reckoned the way they are written: not wrong, only no proof */ public int Held;        // Held: how many claims have been checked and hold

        static readonly Regex title = new Regex(@"^#+\s*(?:第?\s*[\d一二三四五六七八九十]+\s*[步、.．:：)）]+\s*)?(?<t>.*)$"), drawn = new Regex(@"^(?:图|画)\s*[：:]?\s*(?<t>.+)$"), claimed = new Regex(@"^(?:验算?|检验)\s*[：:]?\s*(?<t>.+)$"), sign = new Regex(@"^(?:圈|框|线|划线|下划线|箭头|点)\s*(?:「|\[)"), asks = new Regex(@"^问\s*[：:]?\s*(?<t>.+)$"), answers = new Regex(@"^答案?\s*[：:]?\s*(?<t>.+)$"), hints = new Regex(@"^提示\s*[：:]?\s*(?<t>.+)$"), numbered = new Regex(@"^(?:第\s*[\d一二三四五六七八九十]+\s*步|\d{1,2}(?=\s*[.、．)）]))\s*[：:.、．)）]*\s*(?<t>.+)$"), rule = new Regex(@"^(?:[-*_—=]\s*){3,}$"), stars = new Regex(@"\*\*(?=\S)(.+?)(?<=\S)\*\*"), twice = new Regex(@"(?<=[」\]][^「」]{0,30})\s+(?=(?:圈|框|线|箭头|点)\s*(?:「|\[))");
        // sums that stand in the words without a $ around them: 「35 × 2 = 70」. A quotient with a rest, 7÷2=3……1, is not one
        static readonly Regex loose = new Regex(@"(?<![\dA-Za-zα-ω.)）²³^+\-−×÷*/]\s*)[\d(（][\d\s+\-−×÷*/().（）^²³]*[+×÷*/−-][\d\s+\-−×÷*/().（）^²³]*[=＝≈]\s*(?>[-−]?\d+(?:\.\d+)?)(?!\s*(?:[\dA-Za-zα-ω²³%°/×÷*+^(（…余-]|\.\.))");

        static readonly Regex coded = new Regex(@"^(?:js|javascript|run js)(?:\s*(?:存?为|->|→)?\s*\{?[^{}]{0,24}\}?)?\s*[：:]?$", RegexOptions.IgnoreCase), closed = new Regex(@"^\W*(?:end|完|结束)\W*$", RegexOptions.IgnoreCase), code = new Regex(@"^(?:var|let|const)\s+\w+\s*=|^(?:function\s*\w*|for|while|if)\s*\(.*[{;)]\s*$|^(?:print|console\.log)\s*\(|\.(?:forEach|map|filter|reduce|push|join)\s*\(|=>\s*\{|^\s*\}\s*\)?;?$|;\s*print\(");
        /// <summary>Whether something to be reckoned has been begun inside of the explanation and not ended yet. The end that comes next ends that, and not the whole.</summary>
        public static bool Coding(IEnumerable<string> lines) { bool open = false; foreach (var x in lines.Select(y => y.Trim())) if (coded.IsMatch(x)) open = true; else if (open && (closed.IsMatch(x) || Regex.IsMatch(x, @"^#+\s"))) open = false; return open; }
        /// <summary>Takes out what only a machine can read. Nobody who is learning is to see it.</summary>
        public static List<string> Codes(IEnumerable<string> lines, out List<string> rest)
        {
            var l = new List<string>(); rest = new List<string>(); List<string> own = null; bool loosely = false; foreach (var x in lines)
            {
                string s = x.Trim(); if (coded.IsMatch(s)) { own = new List<string>(); l.Add(""); loosely = false; continue; } if (own != null && !loosely) { if (closed.IsMatch(s)) { own = null; continue; } if (!Regex.IsMatch(s, @"^#+\s")) { own.Add(x); l[l.Count - 1] = string.Join("\n", own); continue; } own = null; }
                if (code.IsMatch(s)) { if (own == null) { own = new List<string>(); l.Add(""); loosely = true; } own.Add(x); l[l.Count - 1] = string.Join("\n", own); continue; } own = null; rest.Add(x);
            }
            l.RemoveAll(x => x.Trim().Length == 0); return l;
        }
        static readonly Regex posed = new Regex(@"[?？]|求|证明|多少|几[个种次条天年]|等于|值为|值是|取值|范围|[（(]\s*[)）]|_{2,}|判断|计算|解(?:方程|不等式)|最[大小]");
        /// <summary>Whether the first page says what is asked. Who has a problem looked up for him has never seen it.</summary>
        public static bool Posed(IEnumerable<string> lines) { string s = string.Join("\n", lines.Select(x => x.Trim()).SkipWhile(x => x.Length == 0 || x[0] == '#').TakeWhile(x => !x.StartsWith("#", StringComparison.Ordinal)).Where(x => !claimed.IsMatch(x))); return s.Length > 14 && posed.IsMatch(s); }
        /// <summary>「5*2+10*10=108: 5*2+10*10」 and 「总和=108: 1+3+3」: the equal sign stands before the colon. What is meant is plain.</summary>
        static readonly Regex shaped11 = new Regex(@"\\triangle|\\angle|\\odot|△|∠|⊙|三角形|四边形|多边形|正方形|长方形|梯形|菱形|矩形|扇形|[五六]边形|圆[心周弧OＯ]|圆\s*\$?\s*[OＯ]|(?<![正余])弦|半径|\\perp|⊥|垂[直足]|几何");
        /// <summary>A formula with a hole in it where something was still to be put.</summary>
        internal static readonly Regex blank11 = new Regex(@"\\(?:[dt]?frac|sqrt)\{\s*\}|\\[dt]?frac\{(?:[^{}]|\{[^{}]*\})*\}\{\s*\}|/\s*(?:\.{3}|…)\s*\}|(?<!brace)\{\s*(?:\.{3}|…)\s*\}");
        static string Meant(string claim)
        {
            var m = Regex.Match(claim, @"^(?<a>[^:：]+?)\s*[=＝]\s*(?<v>[-−]?\d+(?:\.\d+)?)\s*[:：]\s*(?<e>[^=＝<>≈≠≤≥;；]+)$"); if (!m.Success) return claim; string a = m.Groups["a"].Value.Trim(), e = m.Groups["e"].Value.Trim(); if (Regex.IsMatch(a, @"^[\d\s+\-−×÷*/().（）^²³]+$")) return a + "=" + m.Groups["v"].Value; return e.Contains(a) ? claim : e + "=" + m.Groups["v"].Value;       // the letter stands in it as well: then a value is given, and nothing is claimed
        }

        /// <summary>Throws a Miss that says what is wrong, for whoever wrote it. again: it has been sent back once already. Then what is wrong in the drawing is left out of it; what is wrong in the sums still goes back.</summary>
        public static Lesson Of(string name, IEnumerable<string> given, bool again = false, bool tired = false)
        {
            var l = new Lesson { Name = name.Trim(' ', '「', '」', '：', ':') }; var lines = given.SelectMany(x => sign.IsMatch(x.Trim()) ? twice.Split(x.Trim()) : new[] { x }).Select(x => stars.Replace(x, "$1")).Where(x => !rule.IsMatch(x.Trim())).ToList(); if (!lines.Any(x => x.TrimStart().StartsWith("#", StringComparison.Ordinal)) && lines.Count(x => numbered.IsMatch(x.Trim())) > 1) lines = lines.SelectMany(x => { var n = numbered.Match(x.Trim()); return n.Success ? new[] { "# " + name.Trim(), n.Groups["t"].Value } : new[] { x }; }).ToList(); int row = -1; Func<Figure> blank = () => { var f = new Figure(); foreach (var x in lines.Skip(Math.Max(0, row))) { var d = drawn.Match(x.Trim()); if (d.Success) foreach (var one in d.Groups["t"].Value.Split('；', ';')) f.Expect(one); } return f; }; var figure = blank(); Page p = null; bool shapes = lines.Any(x => shaped11.IsMatch(x)); var wrong = new List<string>(); var odd = new List<string>(); /* lines of the drawing that cannot be read. A few of many are left out, they are no reason to begin again */ Func<Page> page = () => { if (p == null) { p = new Page { Figure = figure, At = 1 }; l.Pages.Add(p); } return p; };
            foreach (var raw in lines)
            {
                row++; string s = raw.Trim(); if (s.Length == 0 || s.StartsWith("```", StringComparison.Ordinal)) continue; if (s[0] == '#') { p = new Page { Title = title.Match(s).Groups["t"].Value.Trim(), Figure = figure, At = l.Pages.Count + 1 }; l.Pages.Add(p); continue; }
                Match m = claimed.Match(s); if (m.Success) { page(); string no = Sum.Wrong(Meant(m.Groups["t"].Value.Trim())); if (no == null) l.Held++; else if (no.Contains("不成立")) { if (tired) l.Doubts.Add(m.Groups["t"].Value.Trim()); else wrong.Add("验 " + m.Groups["t"].Value.Trim() + "：" + no); } else l.Unread.Add(no); continue; }
                m = drawn.Match(s); if (!m.Success && Figure.Reads(s)) m = drawn.Match("图 " + s); if (m.Success && !Regex.IsMatch(m.Groups["t"].Value, "^(?:像|的|里|中|上|形|象|出|一)")) { page(); foreach (var one in m.Groups["t"].Value.Split('；', ';')) try { if (figure.Moves(one)) { figure = blank(); p.Figure = figure; } figure.Add(one, p.At); p.New = true; } catch (Miss x) { if (again || !shapes) l.Unread.Add(x.Message); /* without a figure in the problem the drawing is only an extra */ else if (Regex.IsMatch(x.Message, "看不懂|少写了点|是多少没有说")) odd.Add(x.Message); else wrong.Add(x.Message); } continue; }
                var plain11 = Regex.Match(s, @"^(圈|框|划线|下划线)\s+([^「」\[\]。，；]{2,30})$"); if (plain11.Success) s = plain11.Groups[1].Value + " 「" + plain11.Groups[2].Value.Trim() + "」"; /* the marks were forgotten */ if (sign.IsMatch(s)) { page().Signs.Add(s); continue; } m = asks.Match(s); if (m.Success) { page().Ask = m.Groups["t"].Value.Trim(); continue; } if (p != null && p.Ask == null && p.Words.Count > 0 && (answers.IsMatch(s) || hints.IsMatch(s)) && Regex.IsMatch(p.Words[p.Words.Count - 1], "[?？]|多少|几")) { p.Ask = p.Words[p.Words.Count - 1]; p.Words.RemoveAt(p.Words.Count - 1); /* the question stands there without its word */ } if (p != null && p.Ask != null) { m = answers.Match(s); if (m.Success) { p.Answer = m.Groups["t"].Value.Trim(); continue; } m = hints.Match(s); if (m.Success) { p.Hint = m.Groups["t"].Value.Trim(); continue; } } page().Words.Add(s);
            }
            int whole = lines.Select(x => drawn.Match(x.Trim())).Where(x => x.Success).Sum(x => x.Groups["t"].Value.Split('；', ';').Length); if (odd.Count > 0) { if (whole >= odd.Count * 4) l.Unread.AddRange(odd); /* only a problem about a figure cannot do without one */ else wrong.AddRange(odd); }
            l.Pages.RemoveAll(x => x.Words.Count == 0 && x.Ask == null && !x.New && x.Signs.Count == 0); if (l.Pages.Count == 0) throw new Miss("lesson 里没有写步骤。每一步先写一行 # 这一步做什么，下面写话"); Split(l.Pages); foreach (var x in l.Pages.Where(x => x.Title.Length == 0)) x.Title = x.Ask != null ? "你来试试" : l.Name; for (int i = 0; i < l.Pages.Count; i++)
            {
                var x = l.Pages[i]; string all = x.Title + "\n" + string.Join("\n", x.Words) + "\n" + x.Ask + "\n" + x.Hint; if (x.Ask != null && x.Answer.Length == 0) wrong.Add("第 " + (i + 1) + " 步问了他，下面还要一行 答案 …"); foreach (var f in Tex.Cut(all).Where(t => t.Key)) { string no = Untrue(f.Value); if (no != null) wrong.Add("第 " + (i + 1) + " 步" + no); else if (Plainly(f.Value) || Pairs(f.Value).Any()) l.Held++; }
            }
            foreach (var x in l.Pages) foreach (var part in Tex.Cut(string.Join("\n", x.Words)).Where(t => !t.Key)) foreach (Match f in loose.Matches(part.Value)) { string no = Sum.Wrong(f.Value); if (no == null) l.Held++; else if (no.Contains("不成立")) wrong.Add("第 " + (l.Pages.IndexOf(x) + 1) + " 步的" + no); }
            foreach (var x in l.Pages) { var gap = blank11.Match(string.Join("\n", x.Words) + "\n" + x.Ask + "\n" + x.Answer); if (gap.Success) wrong.Add("第 " + (l.Pages.IndexOf(x) + 1) + " 步有个式子没有写完：「" + gap.Value.Trim() + "」"); }
            if (wrong.Count > 0) throw new Miss("讲稿里有 " + wrong.Count + " 处不对，还没有给他看：\n  " + string.Join("\n  ", wrong.Distinct().Take(8)) + "\n改对了整篇重写一遍"); return l;
        }

        static int Long(IEnumerable<string> words) { return Tex.Cut(string.Join("", words)).Sum(t => t.Key ? 6 : t.Value.Length); }
        /// <summary>A page with too much on it becomes two, at the end of a line or of a sentence. That is no reason to have the whole of it written again.</summary>
        static void Split(List<Page> pages)
        {
            for (int i = 0; i < pages.Count && pages.Count < 30; i++)
            {
                var p = pages[i]; int all = Long(p.Words); if (all <= 230) continue; if (p.Words.Count == 1) { var s = Tex.In(p.Words[0]) ? new[] { p.Words[0] } : Regex.Split(p.Words[0], "(?<=[。！？；])").Where(x => x.Trim().Length > 0).ToArray(); if (s.Length < 2) continue; p.Words = s.ToList(); }
                int k = 1; while (k < p.Words.Count - 1 && Long(p.Words.Take(k + 1)) <= Math.Max(all / 2, 120)) k++; var rest = new Page { Title = p.Title, Figure = p.Figure, At = p.At, New = p.New, Words = p.Words.Skip(k).ToList(), Ask = p.Ask, Answer = p.Answer, Hint = p.Hint }; p.Words = p.Words.Take(k).ToList(); p.Ask = null; p.Answer = p.Hint = ""; pages.Insert(i + 1, rest);
            }
        }
        static readonly Regex letters = new Regex(@"\\(?:frac|dfrac|tfrac|times|div|cdot|sqrt|left|right|pi|circ|approx|neq?|leq?|geq?|leqslant|geqslant|sin|cos|tan|ln|lg|log|quad|qquad|text\{[^{}]*\}|boxed)(?![A-Za-z])|(?:sin|cos|tan|ln|lg|log)(?![A-Za-z])");
        /// <summary>Only numbers on both sides: then whether it is true can be found out.</summary>
        static bool Plainly(string f) { string t = letters.Replace(f, ""); return Regex.IsMatch(f, @"[=<>≈≠≤≥]|\\(?:approx|neq?|leq?|geq?)") && !Regex.IsMatch(t, @"[A-Za-zα-ωΑ-Ω\u3400-\u9fff:：&…⋯]|\\[a-zA-Z]|\\\\"); }
        /// <summary>「AC = \sqrt{3^2 + 4^2} = 6」: there are letters in it, and yet two neighbours that are only numbers and have to be equal.</summary>
        static IEnumerable<string> Pairs(string f)
        {
            f = Regex.Replace(Regex.Replace(f, @"\\approx(?![a-z])", "≈"), @"\\q?quad(?![a-z])", ";"); int depth = 0, from = 0; string was = null, sign = null; Func<string, bool> plain = p => Regex.IsMatch(p, @"\d|\\pi") && !Regex.IsMatch(letters.Replace(p, ""), @"[A-Za-zα-ωΑ-Ω\u3400-\u9fff:：&…⋯<>≠≤≥]|\\[a-zA-Z]|\\\\"); for (int i = 0; i <= f.Length; i++)
            {
                char c = i < f.Length ? f[i] : ';'; if (c == '{' || c == '(' || c == '（') depth++; else if (c == '}' || c == ')' || c == '）') depth--; if (depth > 0 && i < f.Length) continue; bool equal = (c == '=' || c == '≈') && (i == 0 || "<>!".IndexOf(f[i - 1]) < 0); if (!equal && ",，;；。\n".IndexOf(c) < 0) continue;
                string now = f.Substring(from, i - from).Trim(); bool good = plain(now); if (good && was != null) yield return was + " " + sign + " " + now; was = good && equal ? now : null; sign = c.ToString(); from = i + 1;
            }
        }
        static string Untrue(string f)
        {
            if (!Plainly(f)) { foreach (var p in Pairs(f)) { string bad = Sum.Wrong(p); if (bad != null && bad.Contains("不成立")) return "的 $" + p + "$ " + bad.Substring(bad.IndexOf('」') + 1); } return null; }
            f = Regex.Replace(f, @"\\(?:quad|qquad)", ";").Replace("\\boxed", ""); string no = Sum.Wrong(f); return no == null || !no.Contains("不成立") ? null : "的 $" + f.Trim() + "$ " + no.Substring(no.IndexOf('」') + 1);       // what cannot be reckoned is let through
        }
        public bool Sums { get { return Pages.Any(p => Tex.Cut(string.Join("\n", p.Words) + "\n" + p.Ask).Any(t => t.Key && t.Value.IndexOf('=') >= 0)); } }
        /// <summary>What it is about, in words, for the model that goes on with it.</summary>
        public string Told(int k) { var p = Pages[k]; return "第 " + (k + 1) + " 步「" + p.Title + "」：" + Scene.Cut(string.Join(" ", p.Words) + (p.Ask == null ? "" : " 问：" + p.Ask + "（答案 " + p.Answer + "）"), 300); }
    }
}
