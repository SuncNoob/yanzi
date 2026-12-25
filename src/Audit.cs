using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>
    /// What can be counted is counted by the program, so that whoever judges a text does not have to: days that do not exist, hours that run backwards or overlap, products and sums that do not add up,
    /// numbers with a digit missing, one value that is nothing like its neighbours. A model reads over such things; and where it does work them out, that takes seconds and is sometimes wrong.
    /// </summary>
    static class Audit
    {
        static readonly Regex day = new Regex(@"(?<!\d)(?:(?<y>(?:19|20)\d\d)\s*(?:年|[-/.])\s*)?(?<m>\d{1,2})\s*(?<s>月|[-/.])\s*(?<d>\d{1,2})(?!\d|[.:：%])\s*[日号]?(?:\s*[（(，, ]?\s*(?:星期|周|礼拜)(?<w>[一二三四五六日天]))?");
        static readonly Regex hours = new Regex(@"(?<!\d)(?<a>[01]?\d|2[0-4])\s*[:：]\s*(?<b>[0-5]\d)(?!\d)(?:\s*(?:-|—|–|~|～|到|至)+\s*(?<c>[01]?\d|2[0-4])\s*[:：]\s*(?<e>[0-5]\d)(?!\d))?");
        static readonly Regex mobile = new Regex(@"(?<![\d.\-])1[3-9]\d(?:[ \-]?\d){4,11}(?![\d.])"), total = new Regex(@"^\s*(?:合\s*计|总\s*计|总\s*额|总\s*价|小\s*计|共\s*计|(?:grand\s*)?total|sum)\b?", RegexOptions.IgnoreCase), figure = new Regex(@"^\s*[¥￥$]?\s*(-?\d[\d,]*(?:\.\d+)?)\s*(?:元|块|件|个|%)?\s*$");
        const string week = "日一二三四五六";

        /// <summary>What does not hold in this text. Every line is certain: it has been worked out, not judged. today: the year of a day without one is the nearest.</summary>
        public static List<string> Of(string text, DateTime today)
        {
            var o = new List<string>(); if (string.IsNullOrEmpty(text) || text.Length > 400000) return o; Days(text, today, o); Hours(text, o); if (travels.IsMatch(text)) Trip(text, today, o);
            foreach (Match m in mobile.Matches(text)) { int n = m.Value.Count(char.IsDigit); if (n != 11 && Regex.IsMatch(m.Value, @"[ \-]") | Near(text, m.Index)) o.Add("「" + m.Value.Trim() + "」" + (n < 11 ? "只有 " : "有 ") + n + " 位数字，手机号应该是 11 位。对的号码只有他知道：要替他改好就 ask 他，不要自己补"); }
            var cut = Regex.Matches(text, @"(?<![\d.])\d\.\d{2,}[Ee]\+1[1-9](?!\d)"); if (cut.Count > 0) o.Insert(0, "「" + cut[0].Value + "」这样的有 " + cut.Count + " 个：是 Excel 把长号码当数字存成了科学计数法，后面几位已经丢了，从这份文件里变不回来，只能从别处找原来的号码，不许自己补"); Worked(text, o); foreach (var t in Tables(text)) { Sums(t, o); Twice(t, o); } return o.Distinct().Take(24).ToList();
        }

        static readonly Regex numbered8 = new Regex(@"^\s*(?<n>\d{1,2})\s*[.．、)）·•]\s*(?=\S)"), equation8 = new Regex(@"^\s*(?:[^\d=＝]{0,16}[:：]\s*)?(?<e>[\d(（][\d\s.,+＋\-−–×xX*÷/()（）]*[\d)）])\s*[=＝]\s*(?<r>-?\d[\d,]*(?:\.\d+)?)\s*(?:元|块)?\s*$");
        /// <summary>Sums on lines of their own, as in homework and on bills, worked out once more.</summary>
        static void Worked(string text, List<string> o)
        {
            if (text.IndexOf('=') < 0 && text.IndexOf('＝') < 0) return; var l = text.Split('\n').SelectMany(x => x.Split('|')).Select(x => x.Trim()).Where(x => x.Length > 0 && x.Length < 90).ToList(); var at = l.Select(x => numbered8.Match(x)).Where(m => m.Success).Select(m => int.Parse(m.Groups["n"].Value)).ToList(); bool listed = at.Count >= 3 && at.Select((n, i) => n == i + 1).All(x => x); int all = 0; var bad = new List<string>(); var c = CultureInfo.InvariantCulture;
            foreach (var x in l) { var n = listed ? numbered8.Match(x) : Match.Empty; string line = n.Success ? x.Substring(n.Length) : x; var m = equation8.Match(line); if (!m.Success) continue; string e = m.Groups["e"].Value; int i = 0; double v; if (!Regex.IsMatch(e, @"[\d)）]\s*[+＋\-−–×xX*÷/]\s*[\d(（]") || !Sum8(e, ref i, out v) || i < e.Length) continue; string r = m.Groups["r"].Value.Replace(",", ""); double said = double.Parse(r, c); int dot = r.IndexOf('.'); if (e.IndexOfAny("÷/".ToCharArray()) >= 0 && said == Math.Floor(v)) { all++; continue; } all++; if (Math.Abs(v - said) > Math.Pow(10, dot < 0 ? 0 : -(r.Length - dot - 1)) * 0.501 + Math.Abs(v) * 1e-9 || dot < 0 && Math.Abs(v - said) > 1e-6 && Math.Abs(v - Math.Round(v)) < 1e-9) bad.Add((n.Success ? "第 " + n.Groups["n"].Value + " 题 " : "") + "「" + line.Trim() + "」应该是 " + Math.Round(v, 4).ToString("0.####", c)); }
            if (bad.Count > 0) o.Add("算式程序验算过 " + all + " 个，不对的 " + bad.Count + " 个：" + string.Join("；", bad.Take(20)) + (all > bad.Count ? "。别的 " + (all - bad.Count) + " 个都对" : "")); else if (all > 2) o.Add("算式程序验算过 " + all + " 个，都对");
        }
        static bool Sum8(string s, ref int i, out double v)
        {
            v = 0; double t; if (!Term8(s, ref i, out v)) return false; while (true) { while (i < s.Length && s[i] == ' ') i++; if (i >= s.Length || "+＋-−–".IndexOf(s[i]) < 0) return true; bool plus = "+＋".IndexOf(s[i]) >= 0; i++; if (!Term8(s, ref i, out t)) return false; v = plus ? v + t : v - t; }
        }
        static bool Term8(string s, ref int i, out double v)
        {
            v = 0; double t; if (!Part8(s, ref i, out v)) return false; while (true) { while (i < s.Length && s[i] == ' ') i++; if (i >= s.Length || "×xX*÷/".IndexOf(s[i]) < 0) return true; bool times = "×xX*".IndexOf(s[i]) >= 0; i++; if (!Part8(s, ref i, out t) || !times && t == 0) return false; v = times ? v * t : v / t; }
        }
        static bool Part8(string s, ref int i, out double v)
        {
            v = 0; while (i < s.Length && s[i] == ' ') i++; if (i >= s.Length) return false; if (s[i] == '(' || s[i] == '（') { i++; if (!Sum8(s, ref i, out v)) return false; while (i < s.Length && s[i] == ' ') i++; if (i >= s.Length || s[i] != ')' && s[i] != '）') return false; i++; return true; }
            var m = Regex.Match(s.Substring(i), @"^\d[\d,]*(?:\.\d+)?"); if (!m.Success) return false; i += m.Length; return double.TryParse(m.Value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out v);
        }

        const string amount = @"\d[\d,]*(?:\.\d+)?\s*[%％]?\s*(?:(?:h|kg|km)(?![A-Za-z])|[元天张件人个年月套台次份倍小时分钟]{0,2})"; static readonly Regex worked = new Regex(@"(?<![\d.,/\-])(?<!\d\s*[:：])(?<!(?:[+＋−–×*÷/加减乘除扣]|[\d）)％%\u4e00-\u9fff]\s*[xX\-])\s*[^\d\s+＋\-−–×*÷/=＝≈，。；：:,;]{0,10}\s*)(?<e>" + amount + @"(?:\s*[+＋\-−–×xX*÷/]\s*" + amount + @")+)\s*(?<q>[=＝≈])\s*(?<r>-?\d[\d,]*(?:\.\d+)?)\s*(?<p>[%％])?"), part = new Regex(@"(?<o>[+＋\-−–×xX*÷/])?\s*(?<n>\d[\d,]*(?:\.\d+)?)\s*(?<p>[%％])?");
        static readonly Regex count9 = new Regex(@"(?<![\d.,\-])(?<n>\d{5,30})(?![\d.])(?<b>[^\d。；\n]{0,12}?)(?<c>\d{1,2})\s*位(?!小数|数以)");
        /// <summary>Somebody is said to have more than half of it, and the tables know better. Null when it is so, or when it cannot be told.</summary>
        internal static string Halved(string text, IEnumerable<string> papers)
        {
            foreach (Match m in Regex.Matches(text ?? "", @"[^\n，。；;|>]{0,40}(?<!不|未|没|没有)(?:过半|超过?一半|一半以上|半数以上|超过?半数|占了?大半)")) { string best = null; double most = 0; bool right = false; foreach (var t in (papers ?? new string[0]).SelectMany(x => Tables(x ?? ""))) foreach (int names in Enumerable.Range(0, t[0].Length).Where(c => t.Skip(1).Any(r => Cell(r, c).Length >= 2 && Read(Cell(r, c)) == null && m.Value.Contains(Cell(r, c)))).ToList()) { var rows = t.Skip(1).Where(r => Cell(r, names).Length >= 2 && !total.IsMatch(Cell(r, names))).ToList(); var said = rows.Select(r => Cell(r, names)).Distinct().Where(x => m.Value.Contains(x)).ToList(); if (said.Count != 1) continue; for (int c = 0; c < t[0].Length; c++) { if (c == names) continue; var all = rows.Select(r => new { who = Cell(r, names), v = Read(Cell(r, c)) }).ToList(); if (all.Count(x => x.v == null) * 4 > all.Count || all.Any(x => x.v < 0)) continue; double sum = all.Sum(x => (double)(x.v ?? 0)), its = all.Where(x => x.who == said[0]).Sum(x => (double)(x.v ?? 0)); if (sum <= 0) continue; if (its / sum > 0.497) right = true; else if (its / sum > most) { most = its / sum; best = "「" + said[0] + "」在「" + Cell(t[0], c) + "」里占 " + (most * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%"; } } } if (!right && best != null) return "「" + m.Value.Trim().TrimStart('-', '#', '*', ' ') + "」：算过了，" + best + "，不到一半，别的列也没有过半"; } return null;
        }

        /// <summary>下降 -5% says it twice, and more often than not the number belongs to something else.</summary>
        internal static string Twisted(string text) { var m = Regex.Match(text ?? "", @"[^\n，。；;、|>]{0,18}(?:下降|下滑|下跌|减少|降低|回落)(?:了|约|近|大约)?\s*(?<n>[-−–]\s?\d[\d.,]*\s*(?:%|％|个百分点|元|万|笔|单|人|件))"); return !m.Success ? null : "「" + m.Value.Trim() + "」：说了下降就不带负号。先看清 " + m.Groups["n"].Value + " 是不是它自己的数，再写对"; }

        static readonly Regex piecewise = new Regex(@"(?<![\d.,])(?<n>\d+(?:\.\d+)?)\s*(?:小?(?:个|颗|只|头|根|条|把|瓶|盒|包|袋|罐|张|本|台|件|枚|粒|支|箱|桶|套|双|盆|朵|束|卷|份|片|瓣|筒|听|杯|碗|盘)|小块)");
        /// <summary>A list of what is to be bought, with half a thing on it that is sold by the piece. Null when there is none. In an answer only what stands behind 买 counts, for there the need is told, too.</summary>
        public static string Halves(string text, bool spoken)
        {
            var o = new List<string>(); foreach (var raw in (text ?? "").Split('\n')) { string l = Regex.Replace(raw, @"（[^）]*）|\([^)]*\)", ""); if (spoken && !l.Contains("买") || Regex.IsMatch(l, "不用买|不买|够了|足够|够用")) continue; var m = piecewise.Matches(l).Cast<Match>().LastOrDefault(); if (m == null) continue; double n = double.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture); if (n == Math.Floor(n) || Regex.IsMatch(l.Substring(0, m.Index), @"[要需用共]\s*(?:约|大约)?\s*$")) continue; o.Add("「" + Scene.Cut(l.Trim().TrimStart('-', ' '), 40) + "」"); if (o.Count == 4) break; }
            return o.Count == 0 ? null : string.Concat(o) + "：论个买的，买不到半个。往上凑成整数（js 里用 Math.ceil），清单里和回答里写一样的数";
        }
        const string yuan = @"(?<n>\d[\d,]*(?:\.\d+)?)\s*(?:元|块钱?)"; static readonly Regex topped = new Regex(yuan + @"(?:[^\d。；;\n×xX*]{0,14}?(?:再|另|外|还)?加(?:上)?[^\d。；;\n×xX*每]{0,16}?" + yuan + @")+[^\d。；;\n×xX*每]{0,14}?(?:一共|总共|合计|共计|总计|加起来|共)[^\d。；;\n]{0,8}?(?<all>\d[\d,]*(?:\.\d+)?)\s*(?:元|块)");
        static readonly Regex sums = new Regex(@"(?<![\d.,])(?<n>\d[\d,]*(?:\.\d+)?)\s*(?<w>万)?\s*(?:元|块)");
        /// <summary>An amount of money in a line that stands in none of the papers and in nothing that was reckoned, and is not two of those added, taken away or multiplied either: it was added up in the head. Null when all have a home.</summary>
        public static string Homeless(string line, string papers)
        {
            var c = System.Globalization.CultureInfo.InvariantCulture; var have = new HashSet<double>(Regex.Matches(Apart(papers), @"\d[\d,]*(?:\.\d+)?").Cast<Match>().Select(m => m.Value.Replace(",", "")).Where(x => x.Length < 13).Select(x => Math.Round(double.Parse(x, c), 2))); if (have.Count == 0 || have.Count > 600) return null;
            foreach (Match m in sums.Matches(line ?? "")) { double v = double.Parse(m.Groups["n"].Value.Replace(",", ""), c) * (m.Groups["w"].Success ? 10000 : 1), near = m.Groups["w"].Success ? Math.Max(v * 0.006, 51) : v == Math.Floor(v) ? 0.51 : 0.006; if (v < 10) continue; Func<double, bool> there = x => have.Contains(Math.Round(x, 2)); if (have.Any(x => Math.Abs(x - v) <= near || Math.Abs(x * 10000 - v) <= near || Math.Abs(x / 100 - v) <= 0.006)) continue; if (have.Any(x => there(v - x) || there(v + x) || x > 1 && (there(v / x) || there(v * x)))) continue; return m.Value.Trim(); } return null;
        }

        /// <summary>An amount in the answer that has no home, while a figure of the same size that js has printed is not in the answer at all: it was copied wrongly. Gives the two, or null.</summary>
        public static KeyValuePair<string, string>? Miscopied(string answer, string js, string papers)
        {
            var c = System.Globalization.CultureInfo.InvariantCulture; Func<string, List<double>> all = t => Regex.Matches(t ?? "", @"(?<![\d.,:])\d[\d,]*(?:\.\d+)?(?![\d:])").Cast<Match>().Select(m => m.Value.Replace(",", "")).Where(x => x.Length < 13).Select(x => double.Parse(x, c)).ToList(); var said = all(answer);
            foreach (var l in (answer ?? "").Split('\n')) { string odd = Homeless(l, papers); if (odd == null || odd.Contains("万")) continue; double v = double.Parse(sums.Match(odd).Groups["n"].Value.Replace(",", ""), c); var near = all(Apart(js)).Where(x => x >= 10 && x > v / 2 && x < v * 2 && !said.Any(y => Math.Abs(y - x) <= 0.51 || Math.Abs(y * 10000 - x) <= x * 0.006)).OrderBy(x => Math.Abs(x - v)).ToList(); if (near.Count > 0) return new KeyValuePair<string, string>(odd, near[0].ToString("0.##", c)); } return null;
        }

        static readonly Regex thousands = new Regex(@"""[^""\n]*""|(?<![\d,.])\d{1,3}(?:,\d{3})+(?![\d,])|,"); static Tuple<string, string> apart1;
        /// <summary>In a row of a table the comma stands between two values: 「260,38,14.62%」 are three figures, 「1,260 元」 is one. Taken for one, they made the program call right answers wrong.</summary>
        internal static string Apart(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf(',') < 0) return text ?? ""; var had = apart1; if (had != null && had.Item1 == text) return had.Item2; string o = thousands.Replace(text, m => m.Length > 1 ? m.Value : " , "); apart1 = Tuple.Create(text, o); return o;
        }

        /// <summary>The two sides of an equals sign differ, and yet it may be meant so: 39 ÷ 4 = 9 余 3, 90 分钟 × 2 = 3 小时, 5000 × 12 = 6 万, 12-28 = 4 天, a = b + c. A check that may be wrong says nothing.</summary>
        static bool Meant9(string sum, string after, double all, double said)
        {
            if (Regex.IsMatch(after, @"^\s*[元天张件人个年月套台次份倍小时分钟]{0,2}\s*[+＋\-−–×xX*÷/]\s*[\d（(]|^\s*[万亿千百kKwW]|^\s*[^\s\d，。；,;]{0,3}\s*(?:余|剩|…|\.\.\.|多)")) return true;
            if (sum.IndexOfAny("÷/".ToCharArray()) >= 0 && said == Math.Floor(said) && Math.Abs(all - said) < 1) return true; var two = Regex.Match(sum.Trim(), @"^(?<a>\d{1,4}(?:\.\d{1,2})?)\D{0,3}?\s*[\-−–]\s*(?<b>\d{1,4}(?:\.\d{1,2})?)\D{0,3}$");
            if (two.Success && Regex.IsMatch(after, @"^\s*(?:天|日|晚|周|夜|页|个|人|号|点|章|集)")) { var c = System.Globalization.CultureInfo.InvariantCulture; double a = double.Parse(two.Groups["a"].Value, c), b = double.Parse(two.Groups["b"].Value, c); if (b > a && (said == b - a || said == b - a + 1 || a != Math.Floor(a) || b != Math.Floor(b))) return true; } /* 10-12 = 3 天 */
            if (said == 0 || all == 0 || !Regex.IsMatch(after, @"^\s*(?:小时|分钟|分|秒|天|周|星期|年|个?月|公斤|斤|千克|克|吨|kg|g|mg|ml|mL|L|升|毫升|米|厘米|毫米|公里|km|m|cm|mm|TB|GB|MB|KB|T|G|M|K|平)")) return false; double times = Math.Max(all / said, said / all); return new[] { 2.0, 7, 10, 12, 24, 30, 60, 100, 365, 1000, 1024, 3600, 10000 }.Any(x => Math.Abs(times - x) <= x * 0.012);
        }

        /// <summary>A sum that stands in a sentence, worked out once more. What is wrong with it, or null.</summary>
        public static string Reckoned(string line)
        {
            foreach (Match m in topped.Matches(line ?? "")) { string ahead1 = line.Substring(0, m.Index); ahead1 = ahead1.Substring(ahead1.LastIndexOfAny("。；;\n".ToCharArray()) + 1); if (Regex.IsMatch(ahead1, yuan + "|每|人均|单价|平均|各")) continue; /* there was more to add, or it is for one only */ var c = System.Globalization.CultureInfo.InvariantCulture; double all = m.Groups["n"].Captures.Cast<Capture>().Sum(x => double.Parse(x.Value.Replace(",", ""), c)), said = double.Parse(m.Groups["all"].Value.Replace(",", ""), c); if (Math.Abs(all - said) > 0.51) return "「" + m.Value.Trim() + "」算错了，加起来是 " + Math.Round(all, 2).ToString("#,0.##", c) + "。改对了再写一遍，由它推出来的话也一起改"; }
            foreach (Match m in count9.Matches(line ?? "")) { int has = m.Groups["n"].Value.Length, said = int.Parse(m.Groups["c"].Value); if (has != said && !Regex.IsMatch(m.Groups["b"].Value, "应|要|需|必须|得|不|够|少|差|前|后|第|补|到|成|多|末|尾|中间|其中|每")) return "「" + m.Groups["n"].Value + "」数过了，是 " + has + " 位，不是 " + said + " 位。改对了再写一遍，由它推出来的话也一起改"; }
            foreach (Match m in worked.Matches(line ?? ""))
            {
                var c = System.Globalization.CultureInfo.InvariantCulture; double all = 0, term = 0; char sign = '+'; bool ok = true, first = true; foreach (Match x in part.Matches(m.Groups["e"].Value)) { double v = double.Parse(x.Groups["n"].Value.Replace(",", ""), c) / (x.Groups["p"].Success ? 100 : 1); char o = x.Groups["o"].Success ? x.Groups["o"].Value[0] : '+'; if (first) { term = v; first = false; } else if ("×xX*".IndexOf(o) >= 0) term *= v; else if ("÷/".IndexOf(o) >= 0) { if (v == 0) { ok = false; break; } term /= v; } else { all += sign == '+' ? term : -term; sign = "-−–".IndexOf(o) >= 0 ? '-' : '+'; term = v; } }
                if (!ok || Regex.IsMatch(m.Groups["e"].Value.Trim(), @"^(?:[1-9]|1[0-2])\s*/\s*(?:[1-9]|[12]\d|3[01])$")) continue; /* 1/2 is a day as often as it is a half */ all += sign == '+' ? term : -term; string r = m.Groups["r"].Value.Replace(",", ""); double said = double.Parse(r, c); if (Meant9(m.Groups["e"].Value, line.Substring(m.Index + m.Length), all, said)) continue; if (m.Groups["p"].Success) all *= 100; int dot = r.IndexOf('.'); double near = Math.Pow(10, dot < 0 ? 0 : -(r.Length - dot - 1)) * 0.51 + Math.Abs(all) * (m.Groups["q"].Value == "≈" ? 0.06 : 0.002); if (Math.Abs(all - said) <= near || m.Groups["p"].Success == false && Math.Abs(all * 100 - said) <= near * 100 && line.IndexOf('%') >= 0) continue; return "「" + m.Value.Trim() + "」算错了，应该是 " + Math.Round(all, 2).ToString("#,0.##", c) + (m.Groups["p"].Success ? "%" : "") + "。改对了再写一遍，由它推出来的话也一起改";
            }
            return null;
        }

        static readonly Regex counted = new Regex(@"^[\s\-*•·|]*(?<w>[A-Za-z\u4e00-\u9fff（）()·]{2,14}?)\s*[：:|,，\t]?\s*(?<n>-?\d[\d,]*(?:\.\d+)?)\s*(?<u>[\u4e00-\u9fff%％]{0,2}|kg|g|ml|L|km|m|cm)(?![A-Za-z\d])"), tallied = new Regex(@"(?<![\d.])(?<n>-?\d[\d,]*(?:\.\d+)?)\s*(?<u>[\u4e00-\u9fff%％]{0,2}|kg|g|ml|L|km|m|cm)(?![A-Za-z\d])");
        /// <summary>A figure that the program has worked out for something, and a line that gives another one for it: 「洋葱 2 个」 was reckoned, 「洋葱 1 个」 is written. Says so, or gives null. A line that has the right one among others is let through.</summary>
        public static string Strayed(string reckoned, string text)
        {
            reckoned = Apart(reckoned); var known = new Dictionary<string, List<KeyValuePair<double, string>>>(); var c = System.Globalization.CultureInfo.InvariantCulture; Func<string, double, bool> beside = (w, x) => (x >= 10 || x != Math.Floor(x)) && reckoned.Split('\n').Take(400).Any(l => l.Contains(w) && Regex.Matches(l, @"\d[\d,]*(?:\.\d+)?").Cast<Match>().Any(m => m.Length < 13 && Math.Abs(double.Parse(m.Value.Replace(",", ""), c) - x) < 0.0006)); foreach (var l in reckoned.Split('\n').Take(400)) { var m = counted.Match(l.TrimEnd('\r')); if (!m.Success || m.Groups["u"].Length == 0) continue; string w = m.Groups["w"].Value.Trim(); if (w.Length < 2) continue; List<KeyValuePair<double, string>> all; if (!known.TryGetValue(w, out all)) known[w] = all = new List<KeyValuePair<double, string>>(); foreach (Match x in tallied.Matches(l)) if (x.Groups["u"].Length > 0) all.Add(new KeyValuePair<double, string>(double.Parse(x.Groups["n"].Value.Replace(",", ""), c), x.Groups["u"].Value)); }
            foreach (var l in reckoned.Split('\n').Take(400)) foreach (var k in known) if (l.Contains(k.Key)) foreach (Match x in tallied.Matches(l)) if (x.Groups["u"].Length > 0) k.Value.Add(new KeyValuePair<double, string>(double.Parse(x.Groups["n"].Value.Replace(",", ""), c), x.Groups["u"].Value)); /* 陆遥 给 周砚 190.80 元 says something about 周砚, too */ if (known.Count == 0) return null; foreach (var l in Regex.Split(text ?? "", @"[\n；;。]")) { var here = known.Keys.Where(k => l.Contains(k)).OrderByDescending(k => k.Length).ToList(); for (int i = 0; i < here.Count; i++) { string w = here[i]; if (here.Take(i).Any(k => k.Contains(w) && !l.Replace(k, "").Contains(w))) continue; int at = l.IndexOf(w, StringComparison.Ordinal) + w.Length, end = here.Where(k => k != w).Select(k => l.IndexOf(k, StringComparison.Ordinal)).Where(k => k >= at).DefaultIfEmpty(l.Length).Min(); string part = l.Substring(at, end - at), close = Regex.Split(part, @"[，、]|,(?!\d{3})")[0]; var unit = known[w].Select(x => x.Value).Distinct().ToList(); foreach (string u in unit) { var said = tallied.Matches(part).Cast<Match>().Where(x => x.Groups["u"].Value.StartsWith(u, StringComparison.Ordinal) || u.StartsWith(x.Groups["u"].Value, StringComparison.Ordinal) && x.Groups["u"].Length > 0).Select(x => { string z = x.Groups["n"].Value.Replace(",", ""); int dot = z.IndexOf('.'); return new[] { double.Parse(z, c), Math.Pow(10, dot < 0 ? 0 : dot + 1 - z.Length) * 0.51 }; }).ToList(); var right = known[w].Where(x => x.Value == u).Select(x => x.Key).ToList(); if (said.Count > 0 && tallied.Matches(close).Cast<Match>().Any(x => x.Groups["u"].Length > 0 && (x.Groups["u"].Value.StartsWith(u, StringComparison.Ordinal) || u.StartsWith(x.Groups["u"].Value, StringComparison.Ordinal))) && !said.Any(x => beside(w, Math.Abs(x[0])) || right.Any(y => Math.Abs(Math.Abs(x[0]) - Math.Abs(y)) <= (y == Math.Floor(y) ? 0.006 : x[1]) || right.Any(z => z > y && Math.Abs(z - y - x[0]) < 0.006)))) return "「" + Scene.Cut((w + part).Trim(), 60) + "」和 js 算出来的「" + w + " " + string.Join("、", right.Distinct().Take(4).Select(x => x.ToString("#,0.##", c) + u)) + "」不一样。抄错了就改成算出来的那个；说的本来就是另一个数，把 答： 原样再写一遍就行，不用重算"; } } } return null;
        }

        static bool Near(string text, int at) { string b = Regex.Replace(text.Substring(Math.Max(0, at - 200), Math.Min(200, at)), @"<[^<>]*>|<[^<>]*$", " ").TrimEnd(); return Regex.IsMatch(b.Substring(Math.Max(0, b.Length - 14)), "电话|手机|联系|热线|报名|咨询|tel|phone|mobile", RegexOptions.IgnoreCase); }

        static void Days(string text, DateTime today, List<string> o)
        {
            var y0 = Regex.Match(text, @"(?<!\d)(20\d\d)\s*年"); int said = 0; foreach (Match m in day.Matches(text))
            {
                bool full = m.Groups["y"].Success; if (!full && m.Groups["s"].Value != "月") continue; int mo = int.Parse(m.Groups["m"].Value), d = int.Parse(m.Groups["d"].Value), y; if (full) y = int.Parse(m.Groups["y"].Value); else if (y0.Success) y = int.Parse(y0.Groups[1].Value); else { y = today.Year; DateTime near; if (mo >= 1 && mo <= 12 && d >= 1 && d <= DateTime.DaysInMonth(y, mo) && ((near = new DateTime(y, mo, d)) - today).TotalDays < -183) y++; }
                string it = "「" + m.Value.Trim().TrimEnd('，', ',', '（', '(') + "」"; if (mo < 1 || mo > 12 || d < 1) { if (full) o.Add(it + "：没有这个日期"); continue; }
                int most = DateTime.DaysInMonth(y, mo); if (d > most) { o.Add(it + "：没有这一天，" + y + " 年 " + mo + " 月只有 " + most + " 天"); continue; }
                char w = week[(int)new DateTime(y, mo, d).DayOfWeek]; if (m.Groups["w"].Success) { char s = m.Groups["w"].Value[0] == '天' ? '日' : m.Groups["w"].Value[0]; if (s != w) { if (!full && !y0.Success) { int other = new[] { today.Year, today.Year + 1, today.Year - 1 }.FirstOrDefault(z => DateTime.DaysInMonth(z, mo) >= d && week[(int)new DateTime(z, mo, d).DayOfWeek] == s); if (other != 0) continue; } o.Add(it + "：星期不对，" + y + " 年的这一天是星期" + w); } }
                else if (full && said++ < 4) o.Add(it + "是星期" + w + (y == today.Year || Math.Abs((new DateTime(y, mo, d) - today.Date).TotalDays) < 400 ? "，" + Away(new DateTime(y, mo, d), today.Date) : ""));
            }
        }

        static string Away(DateTime d, DateTime today) { int n = (int)(d - today).TotalDays; return n == 0 ? "就是今天" : n > 0 ? "还有 " + n + " 天" : "已经过去 " + -n + " 天"; }

        sealed class Span { public int From, To; public string Said; }
        static void Hours(string text, List<string> o)
        {
            var now = new List<Span>(); Action close = () => { for (int i = 0; i < now.Count; i++) for (int k = i + 1; k < now.Count; k++) { int over = Math.Min(now[i].To, now[k].To) - Math.Max(now[i].From, now[k].From); if (over > 0 && now[i].Said != now[k].Said) o.Add("「" + now[i].Said + "」和「" + now[k].Said + "」是同一天的，重叠了 " + over + " 分钟"); } now.Clear(); };
            foreach (var line in text.Split('\n', '⏎'))
            {
                if (day.Matches(line).Cast<Match>().Any(m => m.Groups["s"].Value == "月" || m.Groups["y"].Success) || Regex.IsMatch(line, @"^\s*(?:第\s*[一二三四五六七八九十\d]+\s*天|周[一二三四五六日]|星期[一二三四五六日天]|day\s*\d+)", RegexOptions.IgnoreCase)) close(); foreach (Match m in hours.Matches(line))
                {
                    if (!m.Groups["c"].Success) continue; int a = int.Parse(m.Groups["a"].Value) * 60 + int.Parse(m.Groups["b"].Value), b = int.Parse(m.Groups["c"].Value) * 60 + int.Parse(m.Groups["e"].Value); if (b < a && a < 21 * 60) { o.Add("「" + m.Value.Trim() + "」：结束比开始早"); continue; }
                    if (b > a) now.Add(new Span { From = a, To = b, Said = Scene.Cut((m.Value + line.Substring(m.Index + m.Length)).Trim(), 26) });
                }
            }
            close();
        }

        static readonly Regex travels = new Regex("机场|高铁|动车|火车|航班|登机|入住|酒店|出差|行程"), heading = new Regex(@"^\s*(?:第\s*[一二三四五六七八九十\d]+\s*天\s*[：:，,（(]?\s*)?(?:20\d\d\s*年\s*)?(?<m>\d{1,2})\s*月\s*(?<d>\d{1,2})\s*[日号]"), arrives = new Regex(@"^\s*(?:抵达|到达|落地|到)(?!\s*\d{1,2}\s*[:：])"), night = new Regex("夜车|卧铺|过夜|红眼|通宵"),
            lodged = new Regex(@"(?:(?<m>\d{1,2})\s*月\s*)(?<d>\d{1,2})\s*[日号]\s*(?:下午|晚上?)?\s*入住[^\n]{0,14}?(?:(?<n>\d{1,2})\s*月\s*)?(?<e>\d{1,2})\s*[日号]\s*(?:中午|上午|早上)?\s*(?:退房|离店)");
        /// <summary>For somebody who travels: how little time there is between getting somewhere and the next thing, and the nights for which no room is written down.</summary>
        static void Trip(string text, DateTime today, List<string> o)
        {
            Func<string, string, DateTime?> on = (mo, d) => { int m = int.Parse(mo), n = int.Parse(d); if (m < 1 || m > 12 || n < 1 || n > 31) return null; int y = today.Year; if (n > DateTime.DaysInMonth(y, m)) return null; var t = new DateTime(y, m, n); return (t - today).TotalDays < -183 ? t.AddYears(1) : t; }; Func<DateTime, string> plain = t => t.Month + " 月 " + t.Day + " 日";
            int end = -1; string was = null; var days = new List<DateTime>(); var away = new HashSet<DateTime>(); foreach (var line in text.Split('\n', '⏎'))
            {
                var h = heading.Match(line); if (h.Success && !line.Contains("入住")) { var t = on(h.Groups["m"].Value, h.Groups["d"].Value); if (t != null) days.Add(t.Value); end = -1; } if (days.Count > 0 && night.IsMatch(line)) away.Add(days[days.Count - 1]);
                foreach (Match m in hours.Matches(line)) { int a = int.Parse(m.Groups["a"].Value) * 60 + int.Parse(m.Groups["b"].Value); string said = Scene.Cut(line.Substring(m.Index).Trim(), 22); if (end >= 0 && a >= end && a - end < 90) o.Add("「" + was + "」到「" + said + "」中间只有 " + (a - end) + " 分钟，路上要花的时间也在里面"); end = m.Groups["c"].Success ? int.Parse(m.Groups["c"].Value) * 60 + int.Parse(m.Groups["e"].Value) : arrives.IsMatch(line.Substring(m.Index + m.Length)) ? a : -1; was = said; }
            }
            var rooms = lodged.Matches(text).Cast<Match>().Select(m => new { From = on(m.Groups["m"].Value, m.Groups["d"].Value), To = on(m.Groups["n"].Success ? m.Groups["n"].Value : m.Groups["m"].Value, m.Groups["e"].Value) }).Where(r => r.From != null && r.To != null).ToList(); if (rooms.Count == 0 || days.Count < 2) return;
            for (var t = days.Min(); t < days.Max(); t = t.AddDays(1)) if (!away.Contains(t) && !rooms.Any(r => t >= r.From.Value && t < r.To.Value)) o.Add(plain(t) + "那一晚没有订房：写着的是 " + string.Join("、", rooms.Select(r => plain(r.From.Value) + "入住、" + plain(r.To.Value) + "退房")) + "，" + plain(days.Max()) + "还有安排");
        }

        /// <summary>Lines that stand together and have the same number of cells.</summary>
        static IEnumerable<List<string[]>> Tables(string text)
        {
            var o = new List<string[]>(); foreach (var line in text.Split('\n', '⏎').Concat(new[] { "" }))
            {
                string l = line.TrimEnd('\r'); char by = l.IndexOf('\t') >= 0 ? '\t' : l.IndexOf('|') >= 0 ? '|' : ','; var cells = by != ',' ? l.Trim('|', ' ').Split(by) : l.Split(',', '，'); if (by == ',' && (o.Count == 0 || cells.Length != o[0].Length)) cells = Regex.Split(l, @"[,，](?!(?<=\d[,，])\d{3}(?![\d\-]))"); /* 12,860 is one number, unless the heading says that they are two */ if (cells.Length >= 2 && !Regex.IsMatch(l, @"^[\s|:\-]+$") && (o.Count == 0 || Math.Abs(cells.Length - o[0].Length) <= 1 || total.IsMatch(cells[0]))) { o.Add(cells.Select(x => x.Trim()).ToArray()); continue; }
                if (Regex.IsMatch(l, @"^[\s|:\-]+$") && l.Trim().Length > 0) continue; if (o.Count >= 3) yield return o; o = new List<string[]>(); if (cells.Length >= 2) o.Add(cells.Select(x => x.Trim()).ToArray());
            }
        }

        static decimal? Read(string s) { var m = figure.Match(s ?? ""); decimal v; return m.Success && decimal.TryParse(m.Groups[1].Value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out v) ? v : (decimal?)null; }
        static string Told(decimal v) { return v.ToString("#,0.####", CultureInfo.InvariantCulture); }
        static readonly Regex purse = new Regex(@"(?:不超过|不高于|控制在|预算(?:改成|改到|改为|是|在|为|大概|大约|约|就|只有)?)\s*(?<n>\d[\d,]*)\s*(?<k>万)?\s*(?:元|块钱?|人民币)?(?![\d.]|\s*(?:个|寸|人|天|份|字|张|公里|小时|分钟|页|条|次|%|岁|平|kg|公斤|斤|[A-Za-z]))|(?<![\d.])(?<n>\d[\d,]*)\s*(?<k>万)?\s*(?:元|块钱?|人民币)\s*(?:以内|以下|之内|封顶|内)|(?<![\d.])(?<n>\d[\d,]{2,})\s*(?<k>万)?\s*(?:以内|以下|之内|封顶)"), costly = new Regex(@"(?<![\d.,\-–~])(?<n>\d[\d,]*(?:\.\d+)?)\s*(?<k>万)?\s*(?:元|块)(?!\s*(?:以内|以下|以上|左右的?券|券|优惠|红包))"), seeking = new Regex("找|推荐|挑|选|买|搜|对比|比一比|哪款|哪个|哪台");
        /// <summary>He said how much it may cost at the most, the last time he said it counts, and this line offers him something that costs more and does not say so. Null when it is all right.</summary>
        internal static string Beyond(string his, string line, bool first)
        {
            if (his == null || line == null || !seeking.IsMatch(his)) return null; Func<Match, double> much = m => { double v; return double.TryParse(m.Groups["n"].Value.Replace(",", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out v) ? v * (m.Groups["k"].Success ? 10000 : 1) : 0; }; double most = purse.Matches(his).Cast<Match>().Select(much).LastOrDefault(); if (most <= 0) return null;
            if (!Regex.IsMatch(line, @"^\s*(?:[-*•]|\d{1,2}[.、)）])|https?:") && !(first && Regex.IsMatch(line, "推荐|选|买")) || Regex.IsMatch(line, "超|高出|贵出|多花|一共|合计|总共|总价|加起来|押金|原价[^，。]*$")) return null;
            var asks = costly.Matches(line).Cast<Match>().Select(much).Where(x => x > 0).ToList(); return asks.Count == 0 || asks.Min() <= most ? null : "他说的是 " + most.ToString("0.##", CultureInfo.InvariantCulture) + " 元以内，这一样要 " + asks.Min().ToString("0.##", CultureInfo.InvariantCulture) + " 元，超了。换一样不超的；真的找不到，就在这一行写明超了多少";
        }

        static readonly Regex heavy = new Regex(@"(?<n>\d+(?:\.\d+)?)\s*(?<u>公斤|千克|kg|斤)重?的?\s*(?<w>[\u4e00-\u9fff]{0,2}?(?:行李箱|箱子|箱|背包|包|袋子|袋))|(?<w>(?:[\u4e00-\u9fff](?=箱|包|袋))?(?:行李箱|箱子|箱|背包|包|袋子|袋))(?:重|有|是|装了|称了|称出来)?了?\s*(?<n>\d+(?:\.\d+)?)\s*(?<u>公斤|千克|kg|斤)", RegexOptions.IgnoreCase);
        /// <summary>The bags and boxes he speaks of, with what each of them weighs.</summary>
        internal static List<KeyValuePair<string, double>> Loads(string said, out string unit)
        {
            var had = new List<KeyValuePair<string, double>>(); unit = "公斤"; foreach (Match m in heavy.Matches(said ?? "")) { string w = m.Groups["w"].Value; if (had.Any(x => x.Key == w)) return new List<KeyValuePair<string, double>>(); unit = m.Groups["u"].Value; had.Add(new KeyValuePair<string, double>(w, double.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture))); } return had;
        }

        /// <summary>Taken out of one bag and put into the other: the first gets lighter, the second heavier. An answer had it the other way round, with the right weights beside it. Null when it fits, or when nothing is moved.</summary>
        internal static string Carried(string goal, string answer)
        {
            string unit; var had = Loads(goal, out unit); if (had.Count < 2 || had.Count > 6 || string.IsNullOrEmpty(answer)) return null; Func<string, string> name = x => Regex.Escape(x.TrimEnd('子')) + "子?";
            Func<KeyValuePair<string, double>, int> way = x => { bool up = false, down = false; foreach (Match m in Regex.Matches(answer, name(x.Key) + @"\s*(?:到|为|是|变成|变为|剩|只有|只剩|就是|降到|加到|→|:|：)?\s*(?<a>\d+(?:\.\d+)?)(?:\s*(?:公斤|千克|kg|斤))?(?:\s*(?:→|->|变成|变为|到|降到|加到)\s*(?<b>\d+(?:\.\d+)?))?(?![\d.])(?!\s*(?:件|个|元|块|天|号|月|点|只|次|寸|%|分|小时))", RegexOptions.IgnoreCase)) { double v = double.Parse((m.Groups["b"].Success ? m.Groups["b"] : m.Groups["a"]).Value, CultureInfo.InvariantCulture); if (v > x.Value) up = true; else if (v < x.Value) down = true; } return up == down ? 0 : up ? 1 : -1; };
            foreach (var a in had) foreach (var b in had) if (a.Key != b.Key && Regex.IsMatch(answer, "(?:(?:从|把|将)" + name(a.Key) + "(?:里面|里|中)?|" + name(a.Key) + @"(?:里面|里|中))[^，。；;\n]{0,16}?(?:(?:塞|放|装|挪|移|转|拿|搬|换|匀)(?:到|进|入|给|去|在)?|到|进|入|给)了?" + name(b.Key)) && (way(a) > 0 || way(b) < 0)) return "东西挪反了：" + a.Key + "原来 " + a.Value.ToString(CultureInfo.InvariantCulture) + "，" + b.Key + "原来 " + b.Value.ToString(CultureInfo.InvariantCulture) + "，照你写的挪完以后的数，应该是从" + b.Key + "里拿出来，放进" + a.Key + "。从哪边拿几" + unit + "，那边就少几" + unit + "，另一边多几" + unit + "。把这一处改对，别的不动";
            return null;
        }

        static string Cell(string[] r, int c) { return c < r.Length ? r[c] : ""; }

        static readonly Regex people = new Regex("姓名|名字|名称|联系人|收件人|收货人|客户|会员|^(?:人|谁|name)$", RegexOptions.IgnoreCase), phones = new Regex("手机|电话|联系方式|^(?:tel|phone|mobile)", RegexOptions.IgnoreCase), spoken = new Regex("[〇零幺一二三四五六七八九]{3}"); const string digits = "零一二三四五六七八九";
        /// <summary>The bare digits of a telephone number: 0086-136 0000 3333, （136）00003333 and 一三六零零零零三三三三 are one and the same.</summary>
        static string Dialled(string s)
        {
            var b = new StringBuilder(); foreach (char c in (s ?? "").Normalize(NormalizationForm.FormKC)) { int k = c == '〇' ? 0 : c == '幺' ? 1 : digits.IndexOf(c); if (k >= 0) b.Append(k); else if (c >= '0' && c <= '9') b.Append(c); }
            string n = b.ToString(); foreach (var p in new[] { "0086", "86" }) if (n.StartsWith(p, StringComparison.Ordinal) && n.Length - p.Length == 11 && n[p.Length] == '1') return n.Substring(p.Length); return n;
        }

        /// <summary>What is in a list more than once: the same telephone number in another spelling or under another name, and the same row.</summary>
        static void Twice(List<string[]> t, List<string> o)
        {
            foreach (var g in t.Skip(1).Where(r => r.Count(x => x.Length > 0) > 1).GroupBy(r => string.Join("\t", r)).Where(g => g.Count() > 1).Take(6)) o.Add("「" + string.Join("，", g.First().Where(x => x.Length > 0).Take(4)) + "」这一行一模一样地写了 " + g.Count() + " 遍");
            int c = Array.FindIndex(t[0], x => phones.IsMatch(x)); if (c < 0) return; string name = t[0][c]; int called = Array.FindIndex(t[0], x => people.IsMatch(x)); if (called < 0) { int first = Array.FindIndex(t[0], x => x != t[0][c] && x.Length > 0); var all = first < 0 ? new List<string>() : t.Skip(1).Select(r => Cell(r, first)).Where(x => x.Length > 0).ToList(); if (all.Count == 0 || all.Distinct().Count() * 2 <= all.Count) return; } /* 门店, 网店, 门店: that is where they come from, and not who they are */ var rows = t.Skip(1).Where(r => Cell(r, c).Length > 0 && Regex.Replace(Cell(r, c), @"[\d\s\-－()（）+＋/.零〇○幺一二两三四五六七八九转]", "").Length < 3).Select(r => new { who = called >= 0 && Cell(r, called).Length > 0 ? Cell(r, called) : r.Where((x, i) => i != c && x.Length > 0 && Read(x) == null).FirstOrDefault() ?? "", by = r.Where((x, i) => i != c && i != called && x.Length > 0 && Read(x) == null).Skip(called < 0 ? 1 : 0).FirstOrDefault() ?? "", was = Cell(r, c), n = Dialled(Cell(r, c)) }).ToList();
            foreach (var g in rows.Where(r => r.who.Length > 0 && r.n.Length >= 7).GroupBy(r => r.who).Where(g => g.Select(r => r.n).Distinct().Count() > 1).Take(6)) o.Add("叫「" + g.Key + "」的不是一个人，" + name + "不一样：" + string.Join("、", g.GroupBy(r => r.n).Select(x => (x.First().by + " " + x.Key).Trim())) + "。别处只写了这个名字时，分不清是哪一个，要问他");
            foreach (var g in rows.Where(r => r.n.Length >= 7).GroupBy(r => r.n).Where(g => g.Count() > 1).Take(12)) { var who = g.Select(r => r.who).Distinct().ToList(); o.Add(who.Count == 1 ? "「" + who[0] + "」有 " + g.Count() + " 行，" + name + "是同一个：" + g.Key : name + " " + g.Key + " 写在了 " + who.Count + " 个不同的名下：" + string.Join("、", who) + "，共 " + g.Count() + " 行，名字不同就是不同的人，去重时每个人都要留一行"); }
            foreach (var r in rows.Where(r => spoken.IsMatch(r.was)).Take(6)) o.Add("「" + r.who + "」的" + name + "是用汉字写的，就是 " + r.n);
        }

        /// <summary>Who stood in a list and is not in the one that was made from it. Somebody who disappears without a word is the worst that can happen to a list. Null when nobody did, or when it was so many that it was meant.</summary>
        public static string Lost(string was, string now)
        {
            var a = Tables(was ?? "").OrderByDescending(t => t.Count).FirstOrDefault(); var b = Tables(now ?? "").OrderByDescending(t => t.Count).FirstOrDefault(); if (a == null || b == null || a.Count < 4) return null;
            for (int c = 0; c < a[0].Length; c++)
            {
                string head = a[0][c]; if (head.Length == 0 || Read(head) != null || !b[0].Contains(head)) continue; var all = a.Skip(1).Where(r => !r.Take(2).Any(x => total.IsMatch(x))).Select(r => Cell(r, c)).Where(x => x.Length > 0 && Read(x) == null && !phones.IsMatch(head)).ToList(); var each = all.Distinct().ToList(); if (each.Count < 3 || each.Count * 2 < all.Count || each.Any(x => x.Length > 40)) continue;
                var gone = each.Where(x => now.IndexOf(x, StringComparison.Ordinal) < 0).ToList(); if (gone.Count > 0 && gone.Count * 2 <= each.Count) return "原来「" + head + "」这一列里的 " + string.Join("、", gone.Take(8)) + (gone.Count > 8 ? " 等 " + gone.Count + " 个" : "") + " 在新表里一行都没有了";
            }
            // The columns may have been cut up or named anew: then a row is looked for by what stands in it.
            Func<string, string> bare = x => Regex.Replace(x, @"[\W_]+", "").ToLowerInvariant(); var there = b.Skip(1).Select(r => r.Select(bare).Where(x => x.Length > 1).Distinct().ToArray()).Where(r => r.Length > 0).ToList(); var olds = a.Skip(1).Where(r => !r.Take(2).Any(x => total.IsMatch(x)) && r.Count(x => x.Length > 0) > 0).Select(r => new { r, s = bare(string.Concat(r)) }).Where(x => x.s.Length > 3).ToList(); if (olds.Count < 4 || there.Count < 3 || there.Count > 4000 || olds.Count > 4000) return null;
            var none = olds.Where(o => !there.Any(r => { int hit = r.Count(x => o.s.Contains(x)); return hit * 10 >= r.Length * 6 && (hit > 1 || r.Length == 1); })).ToList(); return none.Count > 0 && none.Count * 3 <= olds.Count ? "原来有 " + olds.Count + " 行，里面这 " + none.Count + " 行在新表里找不到：" + string.Join("、", none.Take(6).Select(o => "「" + Yanzi.Scene.Cut(string.Join(" ", o.r.Where(x => x.Length > 0)), 40) + "」")) + (none.Count > 6 ? " 等" : "") : null;
        }

        static readonly Regex termed9 = new Regex(@"(?<![\d.])(?<n>\d{1,3}|[一二两三四五六七八九十]{1,3})\s*个?\s*(?<u>工作日|天)");
        /// <summary>Three days that have become three working days, or the other way round, where the same thing is spoken of. Null when there are none.</summary>
        public static string Termed(string was, string now)
        {
            if (was == null || now == null || !was.Contains("工作日") && !now.Contains("工作日") || was.Length > 60000 || now.Length > 60000) return null; Func<string, int> n = x => { int k; if (int.TryParse(x, out k)) return k; int t = x.IndexOf('十'); Func<string, int> one = c => c.Length == 0 ? 0 : c == "两" ? 2 : "一二三四五六七八九".IndexOf(c[0]) + 1; return t < 0 ? one(x) : (t == 0 ? 1 : one(x.Substring(0, t))) * 10 + one(x.Substring(t + 1)); };
            Func<string, IEnumerable<Tuple<int, bool, string, string>>> parts = s => Regex.Split(s, @"[。！？!?；;\n]").SelectMany(c => termed9.Matches(c).Cast<Match>().Select(m => Tuple.Create(n(m.Groups["n"].Value), m.Groups["u"].Value == "工作日", c.Trim(), m.Value.Trim()))); Func<string, HashSet<string>> pairs = c => { var w = Regex.Replace(termed9.Replace(c, " "), @"[\d\s\W_]+", " "); return new HashSet<string>(Enumerable.Range(0, Math.Max(0, w.Length - 1)).Select(i => w.Substring(i, 2)).Where(x => x.IndexOf(' ') < 0)); };
            var olds = parts(was).ToList(); foreach (var b in parts(now)) { if (olds.Any(x => x.Item1 == b.Item1 && x.Item2 == b.Item2)) continue; var mine = pairs(b.Item3); var a = olds.FirstOrDefault(x => x.Item1 == b.Item1 && x.Item2 != b.Item2 && pairs(x.Item3).Count(mine.Contains) >= 2); if (a != null) return "「" + Yanzi.Scene.Cut(b.Item3, 60) + "」里写的是「" + b.Item4 + "」，原来说的是「" + a.Item4 + "」（" + Yanzi.Scene.Cut(a.Item3, 50) + "），一个算周末一个不算，不是一回事"; } return null;
        }

        /// <summary>Rows that stand in a new table more often than in the one it was made from: put in once more while something else was being put right. Null when there are none.</summary>
        public static string Doubled(string was, string now)
        {
            var a = Tables(was ?? "").OrderByDescending(t => t.Count).FirstOrDefault(); var b = Tables(now ?? "").OrderByDescending(t => t.Count).FirstOrDefault(); if (a == null || b == null || b.Count < 4 || a.Count > 4000 || b.Count > 4000) return null; Func<string, string> bare = x => Regex.Replace(x, @"[\W_]+", "").ToLowerInvariant();
            var twice = b.Skip(1).Where(r => r.Count(x => x.Length > 0) > 1).GroupBy(r => string.Join("\t", r.Select(bare)).TrimEnd('\t')).Where(g => g.Count() > 1 && g.Key.Length > 5).ToList(); if (twice.Count == 0 || twice.Count * 3 > b.Count) return null; var olds = a.Skip(1).Select(r => bare(string.Concat(r))).ToList();
            var bad = twice.Where(g => { var cells = g.First().Select(bare).Where(x => x.Length > 1).ToArray(); int there = cells.Length == 0 ? 0 : olds.Count(o => cells.Count(o.Contains) * 10 >= cells.Length * 6); return there > 0 && there < g.Count(); }).ToList(); return bad.Count == 0 ? null : string.Join("、", bad.Take(5).Select(g => "「" + Yanzi.Scene.Cut(string.Join(" ", g.First().Where(x => x.Length > 0)), 40) + "」")) + (bad.Count > 5 ? " 等 " + bad.Count + " 行" : "") + "在新表里写了不止一遍，原来的表里没有这么多";
        }

        static readonly Regex dotted = new Regex(@"\d+(?:\s*[-/.年月]\s*\d+)+"), aday = new Regex(@"^\s*(?:(?:19|20)\d\d\s*[-/.年]\s*)?(?<m>\d{1,2})\s*[-/.月]\s*(?<d>\d{1,2})\s*[日号]?(?:\s+\d{1,2}:\d{2}(?::\d{2})?)?\s*$");
        /// <summary>Days in a new table that are in none of the papers it was made from, while the others of the same column are: somebody has taken a month for a day. Null when all are there, or when the whole column was worked out.</summary>
        public static string Drifted(IEnumerable<string> was, string now)
        {
            var t = Tables(now ?? "").OrderByDescending(x => x.Count).FirstOrDefault(); string all = string.Join("\n", was); if (t == null || t.Count < 4 || Regex.IsMatch(all, "[一二三四五六七八九十]月[一二三四五六七八九十]")) return null; var known = new HashSet<int>();
            foreach (Match m in dotted.Matches(all)) { var n = Regex.Matches(m.Value, @"\d+").Cast<Match>().Select(x => x.Length > 2 ? 99 : int.Parse(x.Value)).ToArray(); for (int i = 0; i + 1 < n.Length; i++) { known.Add(n[i] * 100 + n[i + 1]); known.Add(n[i + 1] * 100 + n[i]); } }
            foreach (Match m in Regex.Matches(all, @"(?<!\d)20\d\d(\d\d)(\d\d)(?!\d)")) known.Add(int.Parse(m.Groups[1].Value) * 100 + int.Parse(m.Groups[2].Value)); foreach (Match m in Regex.Matches(all, @"(?<![\d.])4\d{4}(?!\d)")) { var d = DateTime.FromOADate(int.Parse(m.Value)); known.Add(d.Month * 100 + d.Day); } if (known.Count == 0) return null;
            for (int c = 0; c < t[0].Length; c++)
            {
                var cells = t.Skip(1).Select(r => Cell(r, c)).Where(x => x.Length > 0).ToList(); var days = cells.Select(x => aday.Match(x)).ToList(); if (days.Count < 3 || days.Any(m => !m.Success) || cells.All(x => x.IndexOf('.') >= 0)) continue; var each = cells.Zip(days, (x, m) => new { x, at = int.Parse(m.Groups["m"].Value) * 100 + int.Parse(m.Groups["d"].Value) }).GroupBy(x => x.at).ToList(); var strange = each.Where(g => !known.Contains(g.Key)).ToList();
                if (strange.Count > 0 && strange.Count * 2 <= each.Count) return "新表「" + t[0][c] + "」这一列里的 " + string.Join("、", strange.Take(5).Select(g => g.First().x)) + (strange.Count > 5 ? " 等" : "") + "，原来的资料里没有这一天";
            }
            return null;
        }

        /// <summary>Lines of a text of theirs that have no like in the one that was made from it. Null when all are there in some form, or when the new one is something else altogether.</summary>
        public static string Faded(string was, string now)
        {
            Func<string, string> bare = x => Regex.Replace(x, @"[\W_]+", ""); Func<string, HashSet<string>> twos = x => { var o = new HashSet<string>(); for (int i = 0; i + 1 < x.Length; i++) o.Add(x.Substring(i, 2)); return o; }; var a = (was ?? "").Split('\n').Select(x => x.Trim()).Where(x => bare(x).Length > 7).ToList(); if (a.Count < 4 || a.Count > 200 || now.Length > was.Length * 3 || now.Length * 3 < was.Length) return null;
            var all = twos(bare(now)); var gone = a.Where(x => { var t = twos(bare(x)); return t.Count(all.Contains) * 4 < t.Count; }).ToList(); return gone.Count > 0 && gone.Count * 2 <= a.Count ? "他原来写的「" + string.Join("」「", gone.Take(4).Select(x => Yanzi.Scene.Cut(x, 40))) + "」在新的里面没有了" : null;
        }

        /// <summary>How many rows a table has below its head. 0 when it is no table.</summary>
        public static int Rows(string text) { var t = Tables(text ?? "").OrderByDescending(x => x.Count).FirstOrDefault(); return t == null || t.Count < 2 ? 0 : t.Skip(1).Count(r => r.Any(x => x.Trim().Length > 0)); }

        static void Sums(List<string[]> t, List<string> o)
        {
            var head = t[0].All(x => Read(x) == null) ? t[0] : null; var rows = head == null ? t : t.Skip(1).ToList(); int wide = rows.Count == 0 ? 0 : rows.Max(r => r.Length); if (rows.Count < 2 || wide > 40) return; Func<int, string> name = c => head != null && c < head.Length && head[c].Length > 0 ? head[c] : "第 " + (c + 1) + " 列"; Func<string[], string> who = r => r.FirstOrDefault(x => x.Length > 0 && Read(x) == null) ?? r[0];
            var plain = rows.Where(r => !r.Take(2).Any(x => total.IsMatch(x))).ToList(); var fixedAt = new Dictionary<string[], KeyValuePair<int, decimal>>(); var nums = Enumerable.Range(0, wide).Where(c => plain.Count(r => Read(Cell(r, c)) != null) * 10 >= plain.Count * 6).ToList();
            foreach (int k in nums) foreach (int i in nums) foreach (int j in nums)       // 数量 × 单价 = 金额, found by itself: in most of the rows it is so
            {
                if (i >= j || k == i || k == j) continue; var full = plain.Where(r => Read(Cell(r, i)) != null && Read(Cell(r, j)) != null && Read(Cell(r, k)) != null).ToList(); if (full.Count < 3) continue; Func<string[], bool> right = r => Math.Abs(Read(Cell(r, i)).Value * Read(Cell(r, j)).Value - Read(Cell(r, k)).Value) <= Math.Max(0.02m, Math.Abs(Read(Cell(r, k)).Value) * 0.0005m); int ok = full.Count(right); if (ok * 10 < full.Count * 6 || ok < 2 || full.All(r => Read(Cell(r, i)) == 1 || Read(Cell(r, j)) == 1)) continue;
                foreach (var r in full.Where(r => !right(r))) { decimal should = Read(Cell(r, i)).Value * Read(Cell(r, j)).Value, is1 = Read(Cell(r, k)).Value; fixedAt[r] = new KeyValuePair<int, decimal>(k, should); o.Add("「" + who(r) + "」的" + name(k) + "写的是 " + Told(is1) + "，" + name(i) + " " + Told(Read(Cell(r, i)).Value) + " × " + name(j) + " " + Told(Read(Cell(r, j)).Value) + " 应该是 " + Told(should) + "，差 " + Told(is1 - should)); }
                if (ok == full.Count) o.Add(name(i) + " × " + name(j) + " = " + name(k) + "：每一行都对");
            }
            int from = 0; for (int y = 0; y < rows.Count; y++)
            {
                if (!rows[y].Take(2).Any(x => total.IsMatch(x))) continue; var above = rows.Skip(from).Take(y - from).Where(r => !r.Take(2).Any(x => total.IsMatch(x))).ToList(); from = y + 1; if (above.Count < 2) continue; foreach (int c in nums.Concat(Enumerable.Range(0, rows[y].Length)).Distinct())
                {
                    var v = Read(Cell(rows[y], c)); int at = c; if (v == null) continue; if (above.Count(r => Read(Cell(r, at)) != null) < 2) { at = nums.Count > 0 ? nums.Last() : -1; if (at < 0 || rows[y].Count(x => Read(x) != null) != 1) continue; } decimal sum = above.Sum(r => Read(Cell(r, at)) ?? 0); if (Math.Abs(sum - v.Value) <= Math.Max(0.02m, Math.Abs(sum) * 0.0001m)) { o.Add("「" + rows[y].First(x => x.Length > 0) + "」的" + name(at) + "加得对：" + Told(sum)); continue; } if (Regex.IsMatch(name(at), "单价|均价|平均|比例|占比|率|价格|序号")) continue;
                    var mend = above.Where(r => fixedAt.ContainsKey(r) && fixedAt[r].Key == at).ToList(); decimal right = sum + mend.Sum(r => fixedAt[r].Value - Read(Cell(r, at)).Value); o.Add("「" + rows[y].First(x => x.Length > 0) + "」写的是 " + Told(v.Value) + "，上面各行的" + name(at) + "加起来是 " + Told(sum) + (mend.Count > 0 ? "，把算错的行改对以后应该是 " + Told(right) : "") + "，差 " + Told(v.Value - (mend.Count > 0 ? right : sum)));
                }
            }
            Odd(plain, nums, name, who, o);
        }

        /// <summary>One value that is nothing like the others of its kind: a slip of the finger, or something that has to be looked into.</summary>
        static void Odd(List<string[]> rows, List<int> nums, Func<int, string> name, Func<string[], string> who, List<string> o)
        {
            if (rows.Count < 8) return; int kind = Enumerable.Range(0, rows[0].Length).Where(c => !nums.Contains(c)).Where(c => { int n = rows.Select(r => Cell(r, c)).Distinct().Count(); return n >= 2 && n * 4 <= rows.Count; }).DefaultIfEmpty(-1).First();
            foreach (int c in nums)
            {
                if (Regex.IsMatch(name(c), "编号|序号|号码|电话|单号|年份|id$", RegexOptions.IgnoreCase)) continue; foreach (var g in rows.GroupBy(r => kind < 0 ? "" : Cell(r, kind)))
                {
                    var v = g.Select(r => new { r, n = Read(Cell(r, c)) }).Where(x => x.n != null).ToList(); if (v.Count < 6) continue; var s = v.Select(x => x.n.Value).OrderBy(x => x).ToList(); decimal mid = s[s.Count / 2]; if (mid <= 0) continue; var odd = v.Where(x => x.n.Value * 3 < mid || x.n.Value > mid * 3).ToList(); if (odd.Count == 0 || odd.Count > Math.Max(1, v.Count / 6)) continue;
                    foreach (var x in odd) { decimal ratio = x.n.Value == 0 ? 0 : x.n.Value < mid ? mid / x.n.Value : x.n.Value / mid; o.Add("「" + string.Join(" ", x.r.Where((z, i) => !nums.Contains(i) && z.Length > 0)) + "」的" + name(c) + "是 " + Told(x.n.Value) + "，" + (kind < 0 ? "其余各行" : "「" + g.Key + "」其余各行") + "在 " + Told(s.Where(z => odd.All(q => q.n.Value != z)).Min()) + " 到 " + Told(s.Where(z => odd.All(q => q.n.Value != z)).Max()) + " 之间" + (ratio > 7 && ratio < 13 ? "，差不多正好 10 倍，像是" + (x.n.Value < mid ? "少打" : "多打") + "了一位" : "")); }
                }
                foreach (var g in rows.GroupBy(r => kind < 0 ? "" : Cell(r, kind)))       // going up or down all the way
                {
                    var v = g.Select(r => Read(Cell(r, c))).Where(x => x != null).Select(x => x.Value).ToList(); if (v.Count < 6 || v[0] <= 0) continue; int up = 0, down = 0; for (int i = 1; i < v.Count; i++) if (v[i] > v[i - 1]) up++; else if (v[i] < v[i - 1]) down++; decimal by = (v[v.Count - 1] - v[0]) * 100 / v[0]; if (Math.Abs(by) >= 15 && Math.Max(up, down) >= v.Count - 2) o.Add((kind < 0 ? "" : "「" + g.Key + "」的") + name(c) + "从 " + Told(v[0]) + " 一路" + (by > 0 ? "涨" : "跌") + "到 " + Told(v[v.Count - 1]) + "，" + (by > 0 ? "+" : "") + Math.Round(by) + "%");
                }
            }
        }
    }
}
