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
        public string Name = ""; public readonly List<Page> Pages = new List<Page>(); public int Held;        // Held: how many claims have been checked and hold

        static readonly Regex title = new Regex(@"^#+\s*(?:第?\s*[\d一二三四五六七八九十]+\s*[步、.．:：)）]\s*)?(?<t>.*)$"), drawn = new Regex(@"^(?:图|画)\s*[：:]?\s*(?<t>.+)$"), claimed = new Regex(@"^(?:验算?|检验)\s*[：:]?\s*(?<t>.+)$"), sign = new Regex(@"^(?:圈|框|线|划线|下划线|箭头|点)\s*(?:「|\[)"), asks = new Regex(@"^问\s*[：:]?\s*(?<t>.+)$"), answers = new Regex(@"^答案?\s*[：:]?\s*(?<t>.+)$"), hints = new Regex(@"^提示\s*[：:]?\s*(?<t>.+)$");

        /// <summary>Throws a Miss that says what is wrong, for whoever wrote it.</summary>
        public static Lesson Of(string name, IEnumerable<string> lines)
        {
            var l = new Lesson { Name = name.Trim(' ', '「', '」', '：', ':') }; var figure = new Figure(); Page p = null; var wrong = new List<string>(); Func<Page> page = () => { if (p == null) { p = new Page { Figure = figure, At = 1 }; l.Pages.Add(p); } return p; };
            foreach (var raw in lines)
            {
                string s = raw.Trim(); if (s.Length == 0 || s.StartsWith("```", StringComparison.Ordinal)) continue; if (s[0] == '#') { p = new Page { Title = title.Match(s).Groups["t"].Value.Trim(), Figure = figure, At = l.Pages.Count + 1 }; l.Pages.Add(p); continue; }
                Match m = claimed.Match(s); if (m.Success) { page(); string no = Sum.Wrong(m.Groups["t"].Value); if (no != null) wrong.Add("验 " + m.Groups["t"].Value.Trim() + "：" + no); else l.Held++; continue; }
                m = drawn.Match(s); if (m.Success && !Regex.IsMatch(m.Groups["t"].Value, "^(?:像|的|里|中|上|形|象|出|一)")) { page(); foreach (var one in m.Groups["t"].Value.Split('；', ';')) try { figure.Add(one, p.At); p.New = true; } catch (Miss x) { wrong.Add(x.Message); } continue; }
                if (sign.IsMatch(s)) { page().Signs.Add(s); continue; } m = asks.Match(s); if (m.Success) { page().Ask = m.Groups["t"].Value.Trim(); continue; } if (p != null && p.Ask != null) { m = answers.Match(s); if (m.Success) { p.Answer = m.Groups["t"].Value.Trim(); continue; } m = hints.Match(s); if (m.Success) { p.Hint = m.Groups["t"].Value.Trim(); continue; } } page().Words.Add(s);
            }
            l.Pages.RemoveAll(x => x.Words.Count == 0 && x.Ask == null && !x.New && x.Signs.Count == 0); if (l.Pages.Count == 0) throw new Miss("lesson 里没有写步骤。每一步先写一行 # 这一步做什么，下面写话"); foreach (var x in l.Pages.Where(x => x.Title.Length == 0)) x.Title = x.Ask != null ? "你来试试" : l.Name; for (int i = 0; i < l.Pages.Count; i++)
            {
                var x = l.Pages[i]; string all = x.Title + "\n" + string.Join("\n", x.Words) + "\n" + x.Ask + "\n" + x.Hint; if (x.Ask != null && x.Answer.Length == 0) wrong.Add("第 " + (i + 1) + " 步问了他，下面还要一行 答案 …"); int long1 = Tex.Cut(string.Join("", x.Words)).Sum(t => t.Key ? 6 : t.Value.Length); if (long1 > 230) wrong.Add("第 " + (i + 1) + " 步有 " + long1 + " 个字，太长了，拆成两步"); foreach (var f in Tex.Cut(all).Where(t => t.Key)) { string no = Untrue(f.Value); if (no != null) wrong.Add("第 " + (i + 1) + " 步" + no); else if (Plainly(f.Value) || Pairs(f.Value).Any()) l.Held++; }
            }
            if (wrong.Count > 0) throw new Miss("讲稿里有 " + wrong.Count + " 处不对，还没有给他看：\n  " + string.Join("\n  ", wrong.Distinct().Take(8)) + "\n改对了整篇重写一遍"); return l;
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
