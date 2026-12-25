using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>What the everyday formulas of a sheet give, reckoned without Excel. One that leans on anything not known here has no answer: Excel finds it when the file is opened.</summary>
    sealed class Formula
    {
        /// <summary>No answer yet, or none that can be found here.</summary>
        public sealed class Open : Exception { }
        /// <summary>The answer is an error, the way Excel writes it.</summary>
        public sealed class Bad : Exception { public Bad(string what) : base(what) { } }
        sealed class Block { public int Wide, High; public object[] Of; public object this[int c, int r] { get { return Of[r * Wide + c]; } } }

        static readonly Regex number = new Regex(@"\G(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?"), called = new Regex(@"\G([A-Za-z][A-Za-z0-9_.]*)\s*\("), area = new Regex(@"\G\$?([A-Za-z]{1,3})\$?(\d{1,7})(?:\s*:\s*\$?([A-Za-z]{1,3})\$?(\d{1,7}))?(?![A-Za-z0-9_(!.])"), columns = new Regex(@"\G\$?([A-Za-z]{1,3})\s*:\s*\$?([A-Za-z]{1,3})(?![A-Za-z0-9_(!.])"), truth = new Regex(@"\G(TRUE|FALSE)(?![A-Za-z0-9_(])", RegexOptions.IgnoreCase), sheet = new Regex(@"\G(?:'(?<n>(?:[^'\[\]]|'')+)'|(?<n>[\p{L}\p{N}_][\p{L}\p{N}_.]*))!");
        readonly string s; int i; readonly Func<string, object> cell; readonly int last, deep; readonly Dictionary<string, object> kept;
        Formula(string text, Func<string, object> cell, int last, int deep, Dictionary<string, object> kept) { if (deep > 40) throw new Open(); s = text; this.cell = cell; this.last = last; this.deep = deep; this.kept = kept; }

        /// <summary>A number, words, or true and false. cell gives what stands in one: null when it is blank. last: the lowest row in use.</summary>
        public static object Of(string f, Func<string, object> cell, int last) { return Among(f, cell, last, null); }
        /// <summary>The same in a book of several sheets: cell also gives what stands in 「表!A1」, and for 「表!」 alone the lowest row in use there. kept: the ranges that were read before, for the next formula that wants them.</summary>
        public static object Among(string f, Func<string, object> cell, int last, Dictionary<string, object> kept)
        {
            try { return One(new Formula(f.TrimStart('='), cell, last, 0, kept).All()) ?? 0.0; }       // a formula with too little in its brackets, or a number no date can hold: Excel is the one to say so
            catch (ArgumentException) { throw new Open(); } catch (ArithmeticException) { throw new Open(); } catch (FormatException) { throw new Open(); } catch (InvalidCastException) { throw new Open(); } catch (IndexOutOfRangeException) { throw new Open(); }
        }

        /// <summary>The same formula some cells further: what is not nailed down with a $ moves along.</summary>
        public static string Moved(string f, int across, int down)
        {
            if (across == 0 && down == 0) return f; var b = new StringBuilder(); var parts = f.Split('"'); for (int k = 0; k < parts.Length; k++) { if (k > 0) b.Append('"'); b.Append(k % 2 == 1 ? parts[k] : Regex.Replace(parts[k], @"'(?:[^']|'')+'(?=!)|(?<![A-Za-z0-9_.$])(\$?)([A-Za-z]{1,3})(\$?)(\d{1,7})(?![A-Za-z0-9_(.!])", m => { if (!m.Groups[4].Success) return m.Value; int c = m.Groups[1].Length > 0 ? Column(m.Groups[2].Value) : Column(m.Groups[2].Value) + across, r = int.Parse(m.Groups[4].Value) + (m.Groups[3].Length > 0 ? 0 : down); return c < 0 || r < 1 ? "#REF!" : m.Groups[1].Value + Letters(c) + m.Groups[3].Value + r; })); } return b.ToString();
        }
        public static int Column(string l) { int n = 0; foreach (char c in l.ToUpperInvariant()) n = n * 26 + c - 'A' + 1; return n - 1; }
        public static string Letters(int c) { string o = ""; for (c++; c > 0; c = (c - 1) / 26) o = (char)('A' + (c - 1) % 26) + o; return o; }

        object All() { object v = Compared(); Blank(); if (i < s.Length) throw new Open(); return v; }
        object Ev(string part) { return new Formula(part, cell, last, deep + 1, kept).All(); }
        void Blank() { while (i < s.Length && s[i] <= ' ') i++; }
        bool Eat(string w) { Blank(); if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) return false; i += w.Length; return true; }

        static object One(object v) { var b = v as Block; if (b == null) return v; if (b.Of.Length != 1) throw new Open(); return b.Of[0]; }
        static double Num(object v)
        {
            v = One(v); if (v == null) return 0; if (v is double) return (double)v; if (v is bool) return (bool)v ? 1 : 0; double n; string t = ((string)v).Trim(); if (double.TryParse(t, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out n)) return n; if (t.EndsWith("%", StringComparison.Ordinal) && double.TryParse(t.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out n)) return n / 100; DateTime d; if (Regex.IsMatch(t, @"^\d{4}[-/.年]\d{1,2}[-/.月]\d{1,2}日?$") && DateTime.TryParse(Regex.Replace(t.TrimEnd('日'), "[年月.]", "-"), CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d.ToOADate(); throw new Bad("#VALUE!");
        }
        static string Words(object v) { v = One(v); return v == null ? "" : v is double ? Math.Round((double)v, 10).ToString("0.##########", CultureInfo.InvariantCulture) : v is bool ? (bool)v ? "TRUE" : "FALSE" : (string)v; }
        static bool Yes(object v) { v = One(v); return v is bool ? (bool)v : v is string ? string.Equals((string)v, "TRUE", StringComparison.OrdinalIgnoreCase) : Num(v) != 0; }
        static int Versus(object a, object b)
        {
            if (a == null) a = b is string ? (object)"" : b is bool ? (object)false : 0.0; if (b == null) b = a is string ? (object)"" : a is bool ? (object)false : 0.0;
            if (a is double && b is double) { double d = (double)a - (double)b; return Math.Abs(d) <= 1e-10 * Math.Max(1, Math.Abs((double)a)) ? 0 : d < 0 ? -1 : 1; } if (a is string && b is string) return string.Compare((string)a, (string)b, StringComparison.CurrentCultureIgnoreCase); if (a is bool && b is bool) return ((bool)a).CompareTo((bool)b); Func<object, int> sort = x => x is double ? 0 : x is string ? 1 : 2; return sort(a).CompareTo(sort(b));
        }

        object Compared() { object a = Joined(); while (true) { string op = Eat("<=") ? "<=" : Eat(">=") ? ">=" : Eat("<>") ? "<>" : Eat("<") ? "<" : Eat(">") ? ">" : Eat("=") ? "=" : null; if (op == null) return a; int c = Versus(One(a), One(Joined())); a = op == "=" ? c == 0 : op == "<>" ? c != 0 : op == "<" ? c < 0 : op == ">" ? c > 0 : op == "<=" ? c <= 0 : c >= 0; } }
        object Joined() { object a = Sum(); while (Eat("&")) a = Words(a) + Words(Sum()); return a; }
        object Sum() { object a = Product(); while (true) { if (Eat("+")) a = Num(a) + Num(Product()); else if (Eat("-")) a = Num(a) - Num(Product()); else return a; } }
        object Product() { object a = Power(); while (true) { if (Eat("*")) a = Num(a) * Num(Power()); else if (Eat("/")) { double x = Num(a), y = Num(Power()); if (y == 0) throw new Bad("#DIV/0!"); a = x / y; } else return a; } }
        object Power() { object a = Signed(); while (Eat("^")) a = Math.Pow(Num(a), Num(Signed())); return a; }
        object Signed() { if (Eat("-")) return -Num(Signed()); if (Eat("+")) return Signed(); object a = Atom(); while (Eat("%")) a = Num(a) / 100; return a; }

        object Atom()
        {
            Blank(); if (i >= s.Length) throw new Open(); if (Eat("(")) { object v = Compared(); if (!Eat(")")) throw new Open(); return v; }
            if (s[i] == '"') { var b = new StringBuilder(); for (i++; i < s.Length; i++) if (s[i] != '"') b.Append(s[i]); else if (i + 1 < s.Length && s[i + 1] == '"') { b.Append('"'); i++; } else { i++; return b.ToString(); } throw new Open(); }
            var m = sheet.Match(s, i); if (m.Success) { string on = m.Groups["n"].Value.Replace("''", "'") + "!"; i += m.Length; object low = cell(on); if (!(low is double)) throw new Open(); return Area(on, (int)(double)low); }
            m = number.Match(s, i); if (m.Success) { i += m.Length; return double.Parse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture); } m = truth.Match(s, i); if (m.Success) { i += m.Length; return char.ToUpperInvariant(m.Value[0]) == 'T'; }
            m = called.Match(s, i); if (m.Success)
            {
                i += m.Length; var a = new List<string>(); int from = i, open = 1; bool said = false; for (; i < s.Length && open > 0; i++) { char c = s[i]; if (c == '"') said = !said; else if (said) continue; else if (c == '(') open++; else if (c == ')') { if (--open == 0 && (a.Count > 0 || s.Substring(from, i - from).Trim().Length > 0)) a.Add(s.Substring(from, i - from)); } else if (c == ',' && open == 1) { a.Add(s.Substring(from, i - from)); from = i + 1; } } if (open > 0) throw new Open(); return Call(Regex.Replace(m.Groups[1].Value.ToUpperInvariant(), @"^_XLFN\.", ""), a);
            }
            return Area("", last);
        }
        object Area(string on, int low)
        {
            var m = area.Match(s, i); if (m.Success) { i += m.Length; int c0 = Column(m.Groups[1].Value), r0 = int.Parse(m.Groups[2].Value), c1 = m.Groups[3].Success ? Column(m.Groups[3].Value) : c0, r1 = m.Groups[4].Success ? int.Parse(m.Groups[4].Value) : r0; return Taken(on, low, Math.Min(c0, c1), Math.Min(r0, r1), Math.Max(c0, c1), Math.Max(r0, r1)); }
            m = columns.Match(s, i); if (m.Success) { i += m.Length; int c0 = Column(m.Groups[1].Value), c1 = Column(m.Groups[2].Value); return Taken(on, low, Math.Min(c0, c1), 1, Math.Max(c0, c1), low); } throw new Open();
        }
        Block Taken(string on, int low, int c0, int r0, int c1, int r1) { if (r1 > r0) r1 = Math.Max(r0, Math.Min(r1, low)); int w = c1 - c0 + 1, h = r1 - r0 + 1; if ((long)w * h > 400000) throw new Open(); string key = kept == null || w * h < 9 ? null : on + c0 + "," + r0 + "," + c1 + "," + r1; object had; if (key != null && kept.TryGetValue(key, out had)) return (Block)had; var b = new Block { Wide = w, High = h, Of = new object[w * h] }; for (int r = 0; r < h; r++) for (int c = 0; c < w; c++) b.Of[r * w + c] = cell(on + Letters(c0 + c) + (r0 + r)); if (key != null && kept.Count < 300) kept[key] = b; return b; }

        /// <summary>A condition as COUNTIF has it: a value, or a comparison written as words, with * and ? for any letters.</summary>
        static Func<object, bool> Fits(object want)
        {
            want = One(want); var t = want as string; if (t == null) return x => x != null && Versus(x, want ?? 0.0) == 0 && (x is double) == (want is double || want == null); var m = Regex.Match(t, @"^(<=|>=|<>|<|>|=)?(.*)$", RegexOptions.Singleline); string op = m.Groups[1].Value, rest = m.Groups[2].Value; double n; bool figure = double.TryParse(rest, NumberStyles.Float, CultureInfo.InvariantCulture, out n);
            if (op == "" || op == "=" || op == "<>") { bool not = op == "<>"; Regex like = Regex.IsMatch(rest, "[*?]") ? new Regex("^" + Regex.Escape(rest).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase | RegexOptions.Singleline) : null; return x => (figure && x is double ? Math.Abs((double)x - n) < 1e-9 : rest.Length == 0 ? x == null || x as string == "" : like != null ? x is string && like.IsMatch((string)x) : x != null && string.Equals(Words(x), rest, StringComparison.OrdinalIgnoreCase)) != not; }
            return x => { if (figure) { if (!(x is double)) return false; double d = (double)x; return op == "<" ? d < n : op == ">" ? d > n : op == "<=" ? d <= n : d >= n; } if (!(x is string)) return false; int c = Versus(x, rest); return op == "<" ? c < 0 : op == ">" ? c > 0 : op == "<=" ? c <= 0 : c >= 0; };
        }
        static double Cut(double x, int digits, int way) { decimal p = 1; for (int k = 0; k < Math.Abs(digits); k++) p *= 10; decimal v; try { v = digits >= 0 ? (decimal)x * p : (decimal)x / p; } catch (OverflowException) { return x; } v = way == 0 ? Math.Round(v, MidpointRounding.AwayFromZero) : way > 0 ? (v < 0 ? Math.Floor(v) : Math.Ceiling(v)) : Math.Truncate(v); return (double)(digits >= 0 ? v / p : v * p); }
        static DateTime Day(double n) { if (n < 0 || n > 2958465) throw new Bad("#NUM!"); return DateTime.FromOADate(n); }
        static string Styled(double n, string how)
        {
            string k = how.ToLowerInvariant(); if (k.Contains("h")) throw new Open(); if (Regex.IsMatch(k, "aaaa")) return Day(n).ToString("dddd", CultureInfo.GetCultureInfo("zh-CN")); if (Regex.IsMatch(k, "aaa")) return Day(n).ToString("dddd", CultureInfo.GetCultureInfo("zh-CN")).Replace("星期", ""); if (Regex.IsMatch(k, "[yd]|m月")) return Day(n).ToString(k.Replace('m', 'M'), CultureInfo.InvariantCulture); if (Regex.IsMatch(how, @"^[#0,.%元¥￥\s-]+$")) return n.ToString(how, CultureInfo.InvariantCulture); throw new Open();
        }

        object Call(string f, List<string> a)
        {
            Func<int, object> v = k => { if (k >= a.Count || a[k].Trim().Length == 0) return null; return One(Ev(a[k])); }; Func<int, double> n = k => Num(v(k)); Func<int, double, double> or = (k, d) => k < a.Count && a[k].Trim().Length > 0 ? n(k) : d; Func<int, Block> block = k => { if (k >= a.Count) throw new Open(); object x = Ev(a[k]); return x as Block ?? new Block { Wide = 1, High = 1, Of = new[] { x } }; };
            Func<int, List<object>> things = from => { var l = new List<object>(); for (int k = from; k < a.Count; k++) l.AddRange(block(k).Of); return l; }; Func<int, List<double>> figures = from => things(from).OfType<double>().ToList(); Func<List<double>, double> mean = l => { if (l.Count == 0) throw new Bad("#DIV/0!"); return l.Average(); };
            Func<int, bool[]> fits = from => { bool[] o = null; for (int k = from; k + 1 < a.Count; k += 2) { var b = block(k).Of; var ok = Fits(v(k + 1)); if (o == null) o = Enumerable.Repeat(true, b.Length).ToArray(); if (b.Length != o.Length) throw new Bad("#VALUE!"); for (int j = 0; j < b.Length; j++) o[j] &= ok(b[j]); } if (o == null) throw new Open(); return o; };
            Func<int, int, List<double>> picked = (which, from) => { var b = block(which).Of; var ok = fits(from); var l = new List<double>(); for (int j = 0; j < b.Length && j < ok.Length; j++) if (ok[j] && b[j] is double) l.Add((double)b[j]); return l; };
            switch (f)
            {
                case "SUM": return figures(0).Sum(); case "AVERAGE": return mean(figures(0)); case "COUNT": return (double)figures(0).Count; case "COUNTA": return (double)things(0).Count(x => x != null); case "COUNTBLANK": return (double)things(0).Count(x => x == null || x as string == "");
                case "MAX": { var l = figures(0); return l.Count == 0 ? 0.0 : l.Max(); } case "MIN": { var l = figures(0); return l.Count == 0 ? 0.0 : l.Min(); } case "PRODUCT": return figures(0).Aggregate(1.0, (x, y) => x * y);
                case "MEDIAN": { var l = figures(0); if (l.Count == 0) throw new Bad("#NUM!"); l.Sort(); return l.Count % 2 == 1 ? l[l.Count / 2] : (l[l.Count / 2 - 1] + l[l.Count / 2]) / 2; }
                case "LARGE": case "SMALL": { var l = block(0).Of.OfType<double>().ToList(); l.Sort(); int k = (int)n(1); if (k < 1 || k > l.Count) throw new Bad("#NUM!"); return f == "SMALL" ? l[k - 1] : l[l.Count - k]; }
                case "SUBTOTAL": { var l = figures(1); switch ((int)n(0) % 100) { case 1: return mean(l); case 2: return (double)l.Count; case 3: return (double)things(1).Count(x => x != null); case 4: return l.Count == 0 ? 0.0 : l.Max(); case 5: return l.Count == 0 ? 0.0 : l.Min(); case 9: return l.Sum(); } throw new Open(); }
                case "SUMPRODUCT": { var l = Enumerable.Range(0, a.Count).Select(k => block(k).Of).ToList(); if (l.Any(x => x.Length != l[0].Length)) throw new Bad("#VALUE!"); double sum = 0; for (int j = 0; j < l[0].Length; j++) { double p = 1; foreach (var x in l) p *= x[j] is double ? (double)x[j] : 0; sum += p; } return sum; }
                case "RANK": case "RANK.EQ": { double x = n(0); bool up = or(2, 0) != 0; var l = block(1).Of.OfType<double>().ToList(); if (!l.Any(y => Math.Abs(y - x) < 1e-9)) throw new Bad("#N/A"); return 1.0 + l.Count(y => up ? y < x - 1e-9 : y > x + 1e-9); }
                case "COUNTIF": case "COUNTIFS": return (double)fits(0).Count(x => x); case "SUMIF": return picked(a.Count > 2 ? 2 : 0, 0).Sum(); case "AVERAGEIF": return mean(picked(a.Count > 2 ? 2 : 0, 0)); case "SUMIFS": return picked(0, 1).Sum(); case "AVERAGEIFS": return mean(picked(0, 1)); case "MAXIFS": { var l = picked(0, 1); return l.Count == 0 ? 0.0 : l.Max(); } case "MINIFS": { var l = picked(0, 1); return l.Count == 0 ? 0.0 : l.Min(); }
                case "ROUND": return Cut(n(0), (int)or(1, 0), 0); case "ROUNDUP": return Cut(n(0), (int)or(1, 0), 1); case "ROUNDDOWN": case "TRUNC": return Cut(n(0), (int)or(1, 0), -1); case "INT": return Math.Floor(n(0)); case "ABS": return Math.Abs(n(0)); case "SQRT": { double x = n(0); if (x < 0) throw new Bad("#NUM!"); return Math.Sqrt(x); } case "POWER": return Math.Pow(n(0), n(1)); case "SIGN": return (double)Math.Sign(n(0)); case "PI": return Math.PI;
                case "MOD": { double x = n(0), y = n(1); if (y == 0) throw new Bad("#DIV/0!"); return x - y * Math.Floor(x / y); } case "CEILING": { double y = or(1, 1); return y == 0 ? 0 : Math.Ceiling(n(0) / y - 1e-10) * y; } case "FLOOR": { double y = or(1, 1); return y == 0 ? 0 : Math.Floor(n(0) / y + 1e-10) * y; }
                case "IF": return Yes(v(0)) ? a.Count > 1 ? v(1) : true : a.Count > 2 ? v(2) : false; case "IFS": for (int k = 0; k + 1 < a.Count; k += 2) if (Yes(v(k))) return v(k + 1); throw new Bad("#N/A"); case "AND": return things(0).Where(x => x != null).All(Yes); case "OR": return things(0).Where(x => x != null).Any(Yes); case "NOT": return !Yes(v(0)); case "TRUE": return true; case "FALSE": return false;
                case "IFERROR": try { return v(0); } catch (Bad) { return v(1); } case "ISERROR": try { v(0); return false; } catch (Bad) { return true; } case "ISBLANK": return v(0) == null; case "ISNUMBER": return v(0) is double; case "ISTEXT": return v(0) is string; case "NA": throw new Bad("#N/A");
                case "SWITCH": { object x = v(0); for (int k = 1; k + 1 < a.Count; k += 2) if (Versus(x, v(k)) == 0) return v(k + 1); if (a.Count % 2 == 0) return v(a.Count - 1); throw new Bad("#N/A"); }
                case "VLOOKUP": case "HLOOKUP": { object x = v(0); var b = block(1); int k = (int)n(2) - 1; bool flat = f == "HLOOKUP", near = a.Count < 4 || a[3].Trim().Length > 0 && Yes(v(3)); int all = flat ? b.Wide : b.High, hit = -1; if (k < 0 || k >= (flat ? b.High : b.Wide)) throw new Bad("#REF!"); for (int j = 0; j < all; j++) { object y = flat ? b[j, 0] : b[0, j]; if (near) { if (y != null && Versus(y, x) <= 0) hit = j; else if (y != null) break; } else if (y != null && Versus(y, x) == 0) { hit = j; break; } } if (hit < 0) throw new Bad("#N/A"); return flat ? b[hit, k] : b[k, hit]; }
                case "XLOOKUP": { object x = v(0); var b = block(1); var to = block(2); for (int j = 0; j < b.Of.Length; j++) if (b.Of[j] != null && Versus(b.Of[j], x) == 0) { if (to.Of.Length != b.Of.Length) throw new Open(); return to.Of[j]; } if (a.Count > 3) return v(3); throw new Bad("#N/A"); }
                case "MATCH": { object x = v(0); var b = block(1).Of; int how = (int)or(2, 1), hit = -1; for (int j = 0; j < b.Length; j++) { if (b[j] == null) continue; int c = Versus(b[j], x); if (how == 0) { if (c == 0) { hit = j; break; } } else if (how > 0 ? c <= 0 : c >= 0) hit = j; else break; } if (hit < 0) throw new Bad("#N/A"); return hit + 1.0; }
                case "INDEX": { var b = block(0); int r = (int)or(1, 0), c = (int)or(2, 0); if (b.High == 1 && a.Count < 3) { c = r; r = 1; } if (c == 0 && b.Wide == 1) c = 1; if (r < 1 || c < 1) throw new Open(); if (r > b.High || c > b.Wide) throw new Bad("#REF!"); return b[c - 1, r - 1]; }
                case "LEFT": { string t = Words(v(0)); return t.Substring(0, Math.Max(0, Math.Min(t.Length, (int)or(1, 1)))); } case "RIGHT": { string t = Words(v(0)); int k = Math.Max(0, Math.Min(t.Length, (int)or(1, 1))); return t.Substring(t.Length - k); } case "MID": { string t = Words(v(0)); int from = (int)n(1) - 1; if (from < 0) throw new Bad("#VALUE!"); return from >= t.Length ? "" : t.Substring(from, Math.Max(0, Math.Min(t.Length - from, (int)n(2)))); }
                case "LEN": return (double)Words(v(0)).Length; case "TRIM": return Regex.Replace(Words(v(0)).Trim(), " +", " "); case "UPPER": return Words(v(0)).ToUpperInvariant(); case "LOWER": return Words(v(0)).ToLowerInvariant(); case "CONCATENATE": case "CONCAT": return string.Concat(things(0).Select(Words)); case "TEXTJOIN": { bool skip = Yes(v(1)); return string.Join(Words(v(0)), things(2).Where(x => !skip || Words(x).Length > 0).Select(Words)); }
                case "SUBSTITUTE": if (a.Count > 3) throw new Open(); { string t = Words(v(0)), from = Words(v(1)); return from.Length == 0 ? t : t.Replace(from, Words(v(2))); } case "FIND": case "SEARCH": { int at = Words(v(1)).IndexOf(Words(v(0)), (int)or(2, 1) - 1, f == "FIND" ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase); if (at < 0) throw new Bad("#VALUE!"); return at + 1.0; } case "VALUE": return n(0); case "TEXT": return Styled(n(0), Words(v(1))); case "REPT": return string.Concat(Enumerable.Repeat(Words(v(0)), Math.Max(0, Math.Min(2000, (int)n(1)))));
                case "TODAY": return DateTime.Today.ToOADate(); case "NOW": return DateTime.Now.ToOADate(); case "DATE": return new DateTime((int)n(0), 1, 1).AddMonths((int)n(1) - 1).AddDays((int)n(2) - 1).ToOADate(); case "YEAR": return (double)Day(n(0)).Year; case "MONTH": return (double)Day(n(0)).Month; case "DAY": return (double)Day(n(0)).Day; case "DAYS": return n(0) - n(1); case "EDATE": return Day(n(0)).AddMonths((int)n(1)).ToOADate(); case "EOMONTH": { var d = Day(n(0)); return new DateTime(d.Year, d.Month, 1).AddMonths((int)n(1) + 1).AddDays(-1).ToOADate(); }
                case "WEEKDAY": { int w = (int)Day(n(0)).DayOfWeek, how = (int)or(1, 1); if (how == 1) return w + 1.0; if (how == 2) return w == 0 ? 7.0 : w; if (how == 3) return (w + 6) % 7 + 0.0; throw new Open(); } case "NETWORKDAYS": { double x = n(0), y = n(1); var free = a.Count > 2 ? new HashSet<double>(block(2).Of.OfType<double>()) : new HashSet<double>(); int k = 0; for (double d = Math.Min(x, y); d <= Math.Max(x, y) && k < 40000; d++) { var w = Day(d).DayOfWeek; if (w != DayOfWeek.Saturday && w != DayOfWeek.Sunday && !free.Contains(d)) k++; } return x <= y ? k : -(double)k; }
                case "DATEDIF": { DateTime x = Day(n(0)), y = Day(n(1)); if (y < x) throw new Bad("#NUM!"); int months = (y.Year - x.Year) * 12 + y.Month - x.Month - (y.Day < x.Day ? 1 : 0); switch (Words(v(2)).ToUpperInvariant()) { case "D": return (y - x).TotalDays; case "M": return (double)months; case "Y": return (double)(months / 12); case "YM": return (double)(months % 12); } throw new Open(); }
            } throw new Open();
        }
    }
}
