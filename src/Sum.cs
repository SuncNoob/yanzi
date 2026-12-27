using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>
    /// What an expression comes to, written the way people and models write mathematics: 2x, 3(x+1), x^2, √2, \frac{1}{2}, sin 30°, |x|. It draws the curves of a lesson, it checks what a lesson claims before anybody sees it,
    /// and it says whether what the person has answered is right.
    /// </summary>
    sealed class Sum
    {
        readonly string s; int i; readonly IDictionary<string, double> vars; Sum(string text, IDictionary<string, double> vars) { s = text; this.vars = vars; }

        /// <summary>Throws a Miss when it is not something that can be reckoned.</summary>
        public static double Of(string text, IDictionary<string, double> vars = null) { var p = new Sum(Plain(text), vars ?? new Dictionary<string, double>()); if (p.s.Length == 0) throw new Miss("没有写要算什么"); double v = p.Add(); if (p.i < p.s.Length) throw new Miss("「" + text.Trim() + "」里的「" + p.s.Substring(p.i) + "」算不了"); return v; }
        public static bool Try(string text, IDictionary<string, double> vars, out double v) { v = 0; try { v = Of(text, vars); return !double.IsNaN(v) && !double.IsInfinity(v); } catch (Miss) { return false; } }

        static string Braced(string t, string name, Func<string, string, string> make, int parts)
        {
            for (int guard = 0; guard < 60; guard++)
            {
                int at = t.IndexOf(name, StringComparison.Ordinal); if (at < 0) return t; int k = at + name.Length; string opt = null; if (k < t.Length && t[k] == '[') { int e = t.IndexOf(']', k); if (e < 0) return t; opt = t.Substring(k + 1, e - k - 1); k = e + 1; } var got = new List<string>();
                for (int n = 0; n < parts; n++) { while (k < t.Length && t[k] == ' ') k++; if (k >= t.Length) return t; if (t[k] != '{') { got.Add(t[k].ToString()); k++; continue; } int deep = 0, from = k; for (; k < t.Length; k++) { if (t[k] == '{') deep++; else if (t[k] == '}' && --deep == 0) break; } if (k >= t.Length) return t; got.Add(t.Substring(from + 1, k - from - 1)); k++; }
                t = t.Substring(0, at) + (parts == 2 ? make(got[0], got[1]) : make(got[0], opt)) + t.Substring(k);
            }
            return t;
        }

        /// <summary>LaTeX and the signs of a keyboard become one and the same plain writing.</summary>
        internal static string Plain(string t)
        {
            t = t.Replace("$", "").Replace("===", "=").Replace("==", "=").Replace("**", "^").Replace("\\left", "").Replace("\\right", "").Replace("\\dfrac", "\\frac").Replace("\\tfrac", "\\frac").Replace("\\,", "").Replace("\\;", "").Replace("\\ ", " ").Replace("\\!", ""); t = Regex.Replace(t, @"(\d)\s*\\frac\s*\{\s*(\d+)\s*\}\s*\{\s*(\d+)\s*\}", "($1+$2/$3)"); t = Braced(t, "\\text", (a, b) => "", 1); t = Braced(t, "\\mathrm", (a, b) => a, 1); t = Braced(t, "\\frac", (a, b) => "((" + a + ")/(" + b + "))", 2); t = Braced(t, "\\sqrt", (a, b) => b == null ? "sqrt(" + a + ")" : "((" + a + ")^(1/(" + b + ")))", 1);
            foreach (var x in new[] { "\\times", "*", "\\cdot", "*", "\\div", "/", "\\pi", "π", "^\\circ", "°", "^{\\circ}", "°", "\\circ", "°", "\\leqslant", "≤", "\\geqslant", "≥", "\\leq", "≤", "\\geq", "≥", "\\le", "≤", "\\ge", "≥", "\\neq", "≠", "\\ne", "≠", "\\approx", "≈", "\\lt", "<", "\\gt", ">", "×", "*", "·", "*", "÷", "/", "−", "-", "–", "-", "＋", "+", "＝", "=", "（", "(", "）", ")", "，", ",", "：", ":", "；", ";", "²", "^2", "³", "^3", "½", "(1/2)", "\\%", "%", "[", "(", "]", ")", "\\{", "(", "\\}", ")", "{", "(", "}", ")", "\\log", "log", "\\ln", "ln", "\\lg", "lg", "\\sin", "sin", "\\cos", "cos", "\\tan", "tan", "\\cot", "cot", "\\arcsin", "arcsin", "\\arccos", "arccos", "\\arctan", "arctan", "\\alpha", "α", "\\beta", "β", "\\theta", "θ" }.Select((v, n) => new { v, n }).GroupBy(x => x.n / 2).Select(g => g.Select(x => x.v).ToArray())) t = t.Replace(x[0], x[1]);
            t = Regex.Replace(t, @"(?<=\d),(?=\d{3}(?!\d))", ""); return t.Trim();
        }

        void Blank() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        char Peek { get { Blank(); return i < s.Length ? s[i] : '\0'; } }
        double Add() { double v = Mul(); while (true) { char c = Peek; if (c == '+') { i++; v += Mul(); } else if (c == '-') { i++; v -= Mul(); } else return v; } }
        bool Starts() { char c = Peek; return char.IsLetterOrDigit(c) || c == '(' || c == '√' || c == '.' || c == 'π'; }
        double Mul() { double v = Sign(); while (true) { char c = Peek; if (c == '*') { i++; v *= Sign(); } else if (c == '/') { i++; v /= Sign(); } else if (Starts()) v *= Pow(); else return v; } }
        double Sign() { char c = Peek; if (c == '-') { i++; return -Sign(); } if (c == '+') { i++; return Sign(); } return Pow(); }
        double Pow() { double v = After(Atom()); if (Peek == '^') { i++; double e = Sign(); if (v < 0 && Math.Abs(e - Math.Round(e)) > 1e-12) { double odd = 1 / e; if (Math.Abs(odd - Math.Round(odd)) < 1e-9 && (long)Math.Round(odd) % 2 != 0) return -Math.Pow(-v, e); } v = After(Math.Pow(v, e)); } return v; }
        double After(double v) { while (true) { char c = i < s.Length ? s[i] : '\0'; if (c == '%') { i++; v /= 100; } else if (c == '°') { i++; v *= Math.PI / 180; } else if (c == '!' && (i + 1 >= s.Length || s[i + 1] != '=')) { i++; if (v < 0 || v > 170 || v != Math.Floor(v)) throw new Miss("阶乘只能算不太大的整数"); double f = 1; for (int n = 2; n <= v; n++) f *= n; v = f; } else return v; } }

        static readonly string[] names = { "arcsin", "arccos", "arctan", "asin", "acos", "atan", "sqrt", "cbrt", "abs", "exp", "sin", "cos", "tan", "cot", "sec", "csc", "log", "ln", "lg" };
        double Atom()
        {
            char c = Peek; if (c == '(') { i++; double v = Add(); if (Peek != ')') throw new Miss("括号没有配上：" + s); i++; return v; }
            if (c == '|') { i++; double v = Add(); if (Peek != '|') throw new Miss("绝对值的竖线没有配上：" + s); i++; return Math.Abs(v); } if (c == '√') { i++; return Math.Sqrt(Atom()); } if (c == 'π') { i++; return Math.PI; }
            var n = number.Match(s, i); if (n.Success) { i += n.Length; return double.Parse(n.Value, CultureInfo.InvariantCulture); }
            foreach (var f in names) if (string.CompareOrdinal(s, i, f, 0, f.Length) == 0 && !vars.ContainsKey(f))
                {
                    i += f.Length; double b = 10, power = 1; if (f == "log" && Peek == '_') { i++; b = Atom(); } if (Peek == '^') { i++; power = Atom(); } double v = Peek == '(' ? After(Atom()) : Run(); switch (f) { case "sqrt": v = Math.Sqrt(v); break; case "cbrt": v = v < 0 ? -Math.Pow(-v, 1 / 3.0) : Math.Pow(v, 1 / 3.0); break; case "abs": v = Math.Abs(v); break; case "exp": v = Math.Exp(v); break; case "sin": v = Math.Sin(v); break; case "cos": v = Math.Cos(v); break; case "tan": v = Math.Tan(v); break; case "cot": v = 1 / Math.Tan(v); break; case "sec": v = 1 / Math.Cos(v); break; case "csc": v = 1 / Math.Sin(v); break; case "arcsin": case "asin": v = Math.Asin(v); break; case "arccos": case "acos": v = Math.Acos(v); break; case "arctan": case "atan": v = Math.Atan(v); break; case "ln": v = Math.Log(v); break; default: v = Math.Log(v) / Math.Log(b); break; }
                    return power == 1 ? v : Math.Pow(v, power);
                }
            string mine = vars.Keys.Where(k => k.Length > 0 && string.CompareOrdinal(s, i, k, 0, k.Length) == 0).OrderByDescending(k => k.Length).FirstOrDefault(); if (mine != null) { i += mine.Length; return vars[mine]; } if (string.CompareOrdinal(s, i, "pi", 0, 2) == 0) { i += 2; return Math.PI; } if (c == 'e') { i++; return Math.E; }
            throw new Miss(c == '\0' ? "「" + s + "」没有写完" : char.IsLetter(c) ? "「" + c + "」是多少没有说" : "「" + s.Substring(i) + "」算不了");
        }
        /// <summary>sin 2x means sin(2x), and sin x cos x two of them.</summary>
        double Run() { double v = Sign(); while (Starts() && !names.Any(f => string.CompareOrdinal(s, i, f, 0, f.Length) == 0)) v *= Pow(); return v; }
        static readonly Regex number = new Regex(@"\G(?:\d+(?:\.\d+)?|\.\d+)");

        // ---- what a lesson claims ----
        static readonly Regex relation = new Regex(@"(<=|>=|!=|≤|≥|≠|≈|=|<|>)");
        public static string Short(double v) { return Math.Abs(v) >= 1e15 || v != 0 && Math.Abs(v) < 1e-6 ? v.ToString("0.####e0", CultureInfo.InvariantCulture) : (Math.Round(v, 6) + 0.0).ToString("0.######", CultureInfo.InvariantCulture); }
        static bool Near(double a, double b, bool about) { double d = Math.Abs(a - b), m = Math.Max(1, Math.Max(Math.Abs(a), Math.Abs(b))); return about ? d <= Math.Max(0.006, m * 0.006) : d <= m * 1e-6; }
        static readonly Regex rounded = new Regex(@"^\s*-?\d+\.(\d{2,})\s*$");

        /// <summary>"x=2: x^2-5x+6=0; 2x=4". Null when all of it holds, else what does not, with both sides reckoned.</summary>
        public static string Wrong(string claim)
        {
            bool rough = false; string t = Plain(claim); var vars = new Dictionary<string, double>(); int cut = t.IndexOf(':'); if (cut > 0)
            {
                rough = Regex.IsMatch(t.Substring(0, cut), @"=\s*-?\d*\.\d{3,}\s*(?:[,;]|$)"); /* x=0.4472 stands for 1/√5: what comes out is only as good as that */ foreach (var one in t.Substring(0, cut).Split(',', ';')) { var kv = one.Split('='); if (kv.Length == 2 && kv[0].Trim().Length > 0) try { vars[kv[0].Trim()] = Of(kv[1], vars); } catch (Miss) { } } t = t.Substring(cut + 1);       // words before the colon that give no value are only a heading
            }
            int held = 0; foreach (var one in t.Split(';').SelectMany(x => x.Split(',').All(y => relation.IsMatch(y)) ? x.Split(',') : new[] { x })) if (one.Trim().Length > 0)
                {
                    var bits = relation.Split(one); if (bits.Length < 3) return "「" + one.Trim() + "」里没有等号，没法验"; try
                    {
                        for (int n = 0; n + 2 < bits.Length; n += 2)
                        {
                            double a = Of(bits[n], vars), b = Of(bits[n + 2], vars); string r = bits[n + 1]; bool ok = !double.IsNaN(a) && !double.IsNaN(b) && (r == "=" ? Near(a, b, false) || (rough || Regex.IsMatch(one, @"\d\.\d{4,}")) && Math.Abs(a - b) <= (rough ? 0.002 : 0.0005) * (a == 0 || b == 0 ? 1 : Math.Max(Math.Abs(a), Math.Abs(b))) /* measured against the size of the number: 0.0091 is not 0.0081 */ || rounded.IsMatch(bits[n + 2]) && Math.Abs(a - b) <= 0.5001 * Math.Pow(10, -rounded.Match(bits[n + 2]).Groups[1].Length) : r == "≈" ? Near(a, b, true) : r == "≠" || r == "!=" ? !Near(a, b, false) : r == "<" ? a < b && !Near(a, b, false) : r == ">" ? a > b && !Near(a, b, false) : r == "≤" || r == "<=" ? a < b || Near(a, b, false) : a > b || Near(a, b, false));
                            if (!ok) return "「" + one.Trim() + "」" + (vars.Count > 0 ? "把 " + string.Join("、", vars.Select(x => x.Key + "=" + Short(x.Value))) + " 代进去" : "算出来") + "不成立：左边是 " + Short(a) + "，右边是 " + Short(b); held++;
                        }
                    }
                    catch (Miss m) { return "「" + one.Trim() + "」验不了：" + m.Message; }
                }
            return held == 0 ? "「" + claim.Trim() + "」里没有可以验的式子" : null;
        }

        static readonly Regex fluff = new Regex(@"^(?:我?(?:觉得|算的|算出来的?|猜)|大概|可能|好像|约|答案?是?|等于|应该是?|就是|是不是|是|=|＝|[A-Za-z]\s*[=＝])+|(?:吧|吗|呢|啊|么|对吗|对不对|[?？。!！~～\s])+$|\s+");
        static readonly Regex unit = new Regex(@"(?<=[\d)π])\s*(?:平方|立方)?(?:厘米|毫米|分米|千米|公里|米|平方米|千克|公斤|克|吨|元|块钱?|角|分钟|分|小时|秒|天|个|只|人|度|岁|本|支|棵|页|cm|mm|km|m|kg|g|s|h)(?:\^?[23²³])?$");
        /// <summary>1 when the answer is right, 0 when it is not, -1 when that cannot be told by reckoning.</summary>
        public static int Right(string said, string wanted)
        {
            Func<string, string> bare = x => { x = x.Replace("$", "").Replace("^{\\circ}", "°").Replace("^\\circ", "°").Replace("\\%", "%").Trim(); for (int n = 0; n < 3; n++) x = fluff.Replace(x, ""); return unit.Replace(x, ""); }; string a = bare(said), b = bare(wanted); if (a.Length == 0) return -1; if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return 1; double u, v; var none = new Dictionary<string, double>(); foreach (var mark in new[] { "°", "%" }) if (a.EndsWith(mark, StringComparison.Ordinal) != b.EndsWith(mark, StringComparison.Ordinal) && Try(a.Replace(mark, ""), none, out u) && Try(b.Replace(mark, ""), none, out v) && Near(u, v, false)) return 1; /* 60 and 60°, 25 and 25% */ bool sum = Try(b, none, out v); if (sum) return Try(a, none, out u) ? Near(u, v, false) || Regex.IsMatch(a, @"\.\d{2}") && Near(u, v, true) ? 1 : 0 : -1;
            Func<string, string[]> parts = x => Regex.Split(x.Trim('{', '}'), "[,，、;；或和]|以及").Where(p => p.Trim().Length > 0).Select(bare).ToArray(); var many = parts(b); if (!Regex.IsMatch(b, "^[（(]") && many.Length > 1 && many.All(x => Try(x, none, out v))) { var his = parts(a); if (!his.All(x => Try(x, none, out u))) return -1; var w = many.Select(x => Of(x)).OrderBy(x => x).ToArray(); var h = his.Select(x => Of(x)).OrderBy(x => x).ToArray(); return w.Length == h.Length && w.Zip(h, (x, y) => Near(x, y, false)).All(x => x) ? 1 : 0; }
            if (Same(a, b)) return 1; return -1;
        }
        /// <summary>Two expressions with letters in them that come to the same for any numbers: 2(x+1) and 2x+2.</summary>
        static bool Same(string a, string b)
        {
            var ea = relation.Split(Plain(a)); var eb = relation.Split(Plain(b)); if (ea.Length != eb.Length) return false; var letters = Regex.Matches(a + b, "[A-Za-zα-ω]").Cast<Match>().Select(m => m.Value).Distinct().Where(x => x != "e" && x != "π").ToList(); if (letters.Count == 0 || letters.Count > 5) return false; var seeds = new[] { 0.7310585, 1.9318516, 3.1622, 0.2718 };
            for (int n = 0; n < ea.Length; n++) { if (n % 2 == 1) { if (ea[n] != eb[n]) return false; continue; } foreach (double z in seeds) { var at = new Dictionary<string, double>(); for (int k = 0; k < letters.Count; k++) at[letters[k]] = z + 0.37 * k; double u, v; if (!Try(ea[n], at, out u) || !Try(eb[n], at, out v) || !Near(u, v, false)) return false; } } return true;
        }
    }
}
