using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>
    /// Where the values come from that are written down. A model that cannot see something is quick to make it up, and a made-up number looks just like a real one.
    /// The program has read every window the model was shown, so it can tell the two apart, whatever the model says.
    /// </summary>
    sealed partial class Body
    {
        sealed class Sight { public string Title, Place; public List<string> Lines; }
        readonly List<Sight> sights = new List<Sight>();                    // what the windows showed when they were last looked at
        readonly Dictionary<string, IntPtr> loose = new Dictionary<string, IntPtr>();       // values that were written although nothing had shown them, and the window they went into
        readonly Dictionary<string, HashSet<string>> clipped = new Dictionary<string, HashSet<string>>();       // the beginning of a long name, as the models see it, and what it goes on to say
        readonly HashSet<string> warned = new HashSet<string>(), wrote = new HashSet<string>();
        public Func<string, bool> Reads;        // whether these very words can be read in the picture of the window in front
        public bool Free;       // no such check: for measuring the usual way, and for lines a person wrote
        public List<string> Loose { get { lock (sights) return loose.Keys.ToList(); } }

        static readonly Regex seek = new Regex(@"地址栏|地址和搜索|网址|搜索|查找|search|address (and|bar)|\burl\b|\bfind\b", RegexOptions.IgnoreCase);

        /// <summary>Words that only lead somewhere, typed into an address bar or a search field, are no values that were written down.</summary>
        bool Seeking(Act a)
        {
            var front = Windows.Describe(Native.GetForegroundWindow()); if (string.Equals(front.App, "explorer", StringComparison.OrdinalIgnoreCase) || Dialog(front)) return true; if (a.Verb == "calc") return false; if (seek.IsMatch(a.Target)) return true;
            var f = reader.Focused(); return f != null && f.Kind == "输入框" && seek.IsMatch(f.Name);
        }

        /// <summary>A name that stands in a text which was read after it had been written down was right after all, unless that text is the very page it went into.</summary>
        void Reseen4()
        {
            lock (sights) { if (loose.Count == 0 || wrote.Contains(Where(Windows.Describe(Native.GetForegroundWindow())))) return; string all = Even(sheets.Text ?? ""), flat = Key(all); if (flat.Length == 0) return; foreach (var v in loose.Keys.Where(v => flat.Contains(Key(v)) || Figures(v).Any() && Figures(v).All(f => Stands(f, all))).ToList()) loose.Remove(v); }
        }

        /// <summary>What has been replaced or deleted since then no longer counts.</summary>
        public void Prune()
        {
            IntPtr front = Native.GetForegroundWindow(); lock (sights) if (!loose.ContainsValue(front)) return;
            string now = string.Join("\n", ((reader.Whole(60000) ?? "") + "\n" + string.Join("\n", reader.Read(900).Items.Select(i => i.Name + "\n" + i.Value))).Split('\n', '\r', '⏎').Select(Key).Where(x => x.Length > 0)); if (now.Length == 0) return;       // line by line: two names one under the other are not the one word they were by mistake
            lock (sights) foreach (var v in loose.Where(x => x.Value == front && !now.Contains(Key(x.Key))).Select(x => x.Key).ToList()) loose.Remove(v);
        }

        static string Where(Win w) { return w.Handle + (Web(w) ? w.Title : ""); }

        static IEnumerable<string> Lines(Item i)
        {
            string name = Bald(i.Name); var based = bases.Match(name); if (based.Success) name = based.Groups[1].Value + "：" + Regex.Replace(based.Groups[2].Value, @"[\s,]", ""); var value = i.Value == i.Name ? new string[0] : Yanzi.Scene.Cut(i.Value, 8000).Split('\n', '\r', '⏎').Select(Bald).Where(x => x.Length > 0).ToArray();
            if (value.Length == 0) return name.Length > 0 ? new[] { name } : new string[0]; return new[] { (name.Length > 0 ? name + "：" : "") + value[0] }.Concat(value.Skip(1));
        }

        public void Witness(Scene s)
        {
            foreach (var i in s.Items) if (!i.Password && Yanzi.Scene.Long(i)) lock (sights) { string head = Key(Yanzi.Scene.Cut(i.Name, i.Words ? 80 : 40)); HashSet<string> of; if (!clipped.TryGetValue(head, out of)) { if (clipped.Count > 600) clipped.Clear(); clipped[head] = of = new HashSet<string>(); } of.Add(Bald(i.Name)); }
            var lines = s.Items.Concat(s.Away).Where(i => !i.Password).SelectMany(Lines).ToList(); if (lines.Count > 0) See(Yanzi.Scene.Cut(s.Front.Title, 50), Where(s.Front), lines);
        }

        /// <summary>Whether a label like this stood in one of the windows.</summary>
        public bool Showed(string label) { string want = Key(label); lock (sights) return want.Length > 1 && sights.Any(s => s.Lines.Any(l => { string k = Key(l); return k == want || k.StartsWith(want + ":", StringComparison.Ordinal); })); }

        void See(string title, string place, List<string> lines)
        {
            lock (sights)
            {
                // Something made up does not become true by standing in the window it was typed into. Seen anywhere else, it was right after all.
                if (loose.Count > 0 && wrote.Contains(place)) lines = lines.Where(l => !loose.Keys.Any(v => Key(l).Contains(Key(v)))).ToList();
                else if (loose.Count > 0) { string all = Even(string.Join("\n", lines)), flat = Key(all); foreach (var v in loose.Keys.Where(v => flat.Contains(Key(v)) || Figures(v).Any() && Figures(v).All(f => Stands(f, all))).ToList()) loose.Remove(v); }
                sights.RemoveAll(x => x.Title == title); sights.Add(new Sight { Title = title, Place = place, Lines = lines }); if (sights.Count > 8) sights.RemoveAt(0);
            }
        }

        static readonly Regex figure = new Regex(@"[a-z0-9](?:[a-z0-9._\-/]|(?<=\d):(?=\d))*"), counted = new Regex(@"^\s*\d{1,2}[.、)）]\s*(?=\D)"), labelled = new Regex(@"^([A-Za-z_][A-Za-z0-9_.\- ]{0,40}(?=\s*[=＝])|[^：:=＝\d]{1,20})\s*[：:=＝]\s*(.+)$"), address2 = new Regex(@"^(https?://|www\.|[a-z]:\\|ms-settings:)", RegexOptions.IgnoreCase);
        static readonly Regex sample = new Regex(@"(比如|例如|形如|譬如|像\s*(?=[\da-zA-Z]))[^，。；;、）)]*");      // "such as 24H2" shows how it should look, not what it is

        static string Even(string s) { return Regex.Replace(Regex.Replace(s.Normalize(NormalizationForm.FormKC).ToLowerInvariant(), @"(?<=\d),(?=\d{3})", ""), @"(?<=\d)\s*[x×✕]\s*(?=\d)", " x "); }
        static List<string> Figures(string s) { return figure.Matches(Even(s)).Cast<Match>().Select(m => m.Value.TrimEnd('.', '_', '-', '/', ':')).Where(v => v.Any(char.IsDigit)).Distinct().ToList(); }

        static bool At(string f, string all) { return Regex.IsMatch(all, @"(?<!\d|\d\.)" + Regex.Escape(f) + @"(?!\d|\.\d)"); }

        static Tuple<string, HashSet<decimal>> weighed;
        /// <summary>The same number written another way: 9596960 where the page says 9596960.0.</summary>
        static bool Equal1(string f, string all)
        {
            decimal v; if (!Regex.IsMatch(f, @"^\d{3,14}(?:\.\d{1,8})?$|^\d{1,2}\.\d{1,8}$") || !decimal.TryParse(f, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out v)) return false; var had = weighed;
            if (had == null || !ReferenceEquals(had.Item1, all)) { var o = new HashSet<decimal>(); decimal w; foreach (Match m in Regex.Matches(all, @"(?<!\d|\d\.)\d{1,14}(?:\.\d{1,8})?(?!\d|\.\d)")) if (decimal.TryParse(m.Value, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out w)) o.Add(w); had = Tuple.Create(all, o); weighed = had; } return had.Item2.Contains(v);
        }

        /// <summary>Whether a figure is what is left of a longer one after rounding it or cutting it off: 42.16 of 42.16481.</summary>
        static bool Rounded(string f, string all)
        {
            var m = Regex.Match(f, @"^(\d{1,12})(?:\.(\d{1,6}))?$"); decimal want, full; if (!m.Success || !m.Groups[2].Success && m.Groups[1].Length < 2 || !decimal.TryParse(f, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out want)) return false; int places = m.Groups[2].Length; decimal step = 1; for (int k = 0; k < places; k++) step /= 10;
            foreach (Match n in Regex.Matches(all, @"(?<![\d.])\d{1,12}\.(\d{1,12})(?![\d.])")) if (n.Groups[1].Length > places && decimal.TryParse(n.Value, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out full) && (Math.Round(full, places, MidpointRounding.AwayFromZero) == want || Math.Floor(full / step) * step == want)) return true; return false;
        }

        /// <summary>Whether a figure stands somewhere in a text, also rounded, with its unit apart, or as a date that was written another way.</summary>
        static bool Stands(string f, string all)
        {
            if (At(f, all) || Rounded(f, all) || Equal1(f, all)) return true; if (Regex.IsMatch(f, @"^\d{7,20}$") && Regex.IsMatch(all, @"(?<![\d.])" + string.Join(@"[ \-\u00a0]?", f.ToCharArray()) + @"(?![\d]|\.\d)")) return true;       /* 138 0000 0000 */ var m = Regex.Match(f, @"^(\d+(\.\d+)*)[a-z]{1,5}$"); if (m.Success) return At(m.Groups[1].Value, all) || Rounded(m.Groups[1].Value, all);
            var parts = f.Split('-', '/', ':'); return parts.Length > 1 && parts.All(p => Regex.IsMatch(p, f.Contains("/") ? @"^\d+(?:\.\d+)?$" : @"^\d+$") && (At(p, all) || At(p.TrimStart('0'), all) || Equal1(p, all) || f.Contains("/") && plain.Contains(p)));
        }

        static readonly Regex plainly1 = new Regex(@"^\d{1,12}(?:\.\d{1,6})?$"), totals = new Regex(@"合计|总计|总和|总数|总额|共计|小计|total|\bsum\b", RegexOptions.IgnoreCase);
        static decimal Worth(string f) { return decimal.Parse(f, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture); }

        static readonly Regex dated1 = new Regex(@"(?<!\d)((?:19|20)\d\d)\s*[-/.年]\s*(\d{1,2})\s*[-/.月]\s*(\d{1,2})(?!\d)");
        static HashSet<DateTime> Dates(string s) { var o = new HashSet<DateTime>(); foreach (Match m in dated1.Matches(s)) { DateTime d; if (DateTime.TryParse(m.Groups[1].Value + "-" + m.Groups[2].Value + "-" + m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d)) o.Add(d); if (o.Count > 80) break; } return o; }

        /// <summary>A figure that the line itself explains was not made up: 213.53 beside a price of 23.21 when the goal names a rate of 9.2, or the sum of the lines above. It is worked out again here, so a wrong one is still caught.</summary>
        bool Derived(string f, string line, string text, string all)
        {
            if (Regex.IsMatch(f, @"^\d{1,5}(?:\.\d{1,2})?$")) { var own7 = Dates(line).OrderBy(x => x).ToList(); decimal n7 = Worth(f); for (int i = 0; i < own7.Count; i++) for (int k = i + 1; k < own7.Count; k++) { int gap = (own7[k] - own7[i]).Days; if (n7 == gap || n7 == gap + 1) return true; } var at7 = Regex.Matches(line, @"(?<![\d:])([01]?\d|2[0-4]):([0-5]\d)(?![\d:])").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value) * 60 + int.Parse(m.Groups[2].Value)).ToList(); for (int i = 0; i < at7.Count; i++) for (int k = 0; k < at7.Count; k++) { int gap = at7[k] - at7[i]; if (gap > 0 && (n7 == gap || Math.Abs(n7 - gap / 60m) < 0.051m)) return true; } }       /* 春节,2027-02-05,2027-02-11,7 */
            if (Regex.IsMatch(f, @"^\d{1,5}$") && Regex.IsMatch(Goal, "几天|多少天|天数|几日|剩.{0,6}天|days", RegexOptions.IgnoreCase)) { int days = int.Parse(f); var from1 = Dates(Goal); from1.Add(DateTime.Today); var seen1 = Dates(all); if (from1.Any(x => seen1.Any(y => { int gap = Math.Abs((y - x).Days); return gap > 0 && gap == days; }))) return true; }
            if (!plainly1.IsMatch(f) || f.Count(char.IsDigit) < 3) return false; decimal want = Worth(f); int dot = f.IndexOf('.'), places = dot < 0 ? 0 : f.Length - dot - 1; Func<decimal, bool> hit = v => Math.Round(v, places, MidpointRounding.AwayFromZero) == want;
            var near = Figures(line).Where(x => x != f && plainly1.IsMatch(x) && Stands(x, all)).Select(Worth).Distinct().Take(8).ToList(); var given = Figures(sample.Replace(Goal, " ")).Where(x => plainly1.IsMatch(x)).Select(Worth).Where(x => x != 0 && x != 1).Distinct().Take(12).ToList();
            foreach (var a in near) { foreach (var b in given.Concat(near)) if (hit(a * b) || b != 0 && hit(a / b)) return true; foreach (var b in near) if (a != b && (hit(a + b) || hit(Math.Abs(a - b)))) return true; }
            if (!totals.IsMatch(line)) return false; var above = text.Split('⏎', '\n', '\r').TakeWhile(l => l.Trim() != line.Trim()).Select(l => Regex.Split(Even(l), @"[,，\t|｜；;]|\s{2,}").Select(c => c.Trim(' ', '元', '¥', '￥', '£', '$', '"')).ToArray()).ToList();
            for (int k = 0; k < 12; k++) { var col = above.Where(c => c.Length > k && plainly1.IsMatch(c[k])).Select(c => Worth(c[k])).ToList(); if (col.Count > 1 && hit(col.Sum())) return true; } return false;
        }

        static readonly Regex english8 = new Regex(@"\b(?:(?<m>jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\.?\s+(?<d>\d{1,2})(?:st|nd|rd|th)?,?\s+(?<y>\d{4})|(?<d>\d{1,2})(?:st|nd|rd|th)?\s+(?<m>jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\.?,?\s+(?<y>\d{4}))\b", RegexOptions.IgnoreCase);       // May 14, 2026 was seen, so 2026-05-14 is no guess
        static readonly Regex month8 = new Regex(@"\b(?<m>jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\.?,?\s+(?<y>(?:19|20)\d\d)\b", RegexOptions.IgnoreCase);       // and June 1999 is 1999-06
        string Sources()
        {
            var b = new StringBuilder(sample.Replace(Goal, " ")).Append('\n').Append(DateTime.Now.ToString("yyyy-M-d")).Append('\n'); foreach (var n in Notes) b.Append(n).Append('\n'); b.Append(sheets.Text.Length > 200000 ? sheets.Text.Substring(0, 200000) : sheets.Text).Append('\n'); foreach (var held in sheets.Holds()) b.Append(held).Append('\n');
            lock (sights) foreach (var s in sights) foreach (var l in s.Lines) b.Append(l).Append('\n'); string said8 = b.ToString(); int n8 = 0; foreach (Match m in english8.Matches(said8)) { DateTime d; if (++n8 > 300) break; if (DateTime.TryParse(m.Groups["d"].Value + " " + m.Groups["m"].Value.Substring(0, 3) + " " + m.Groups["y"].Value, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d)) b.Append(d.ToString("yyyy-MM-dd yyyy-M-d", System.Globalization.CultureInfo.InvariantCulture)).Append('\n'); } n8 = 0; foreach (Match m in month8.Matches(said8)) { DateTime d; if (++n8 > 300) break; if (DateTime.TryParse("1 " + m.Groups["m"].Value.Substring(0, 3) + " " + m.Groups["y"].Value, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d)) b.Append(d.ToString("yyyy-MM yyyy-M", System.Globalization.CultureInfo.InvariantCulture)).Append('\n'); } return Even(b.ToString());
        }

        /// <summary>The values in a text that stood on no screen, in no note and not in the goal. hard: only figures and names with figures in them, which are never a matter of wording.</summary>
        List<string> Unseen(string text, bool hard)
        {
            var o = new List<string>(); string all = Sources(), flat = null;
            foreach (var raw in text.Split('⏎', '\n', '\r').Select(x => x.Trim()).Where(x => x.Length > 0 && !address2.IsMatch(x)).Take(60))
            {
                string line = counted.Replace(raw, ""); var bad = Figures(line).Where(f => !Stands(f, all)).ToList(); if (bad.Count > 0) bad = bad.Where(f => !Derived(f, line, text, all)).ToList(); if (bad.Count > 0 && Regex.IsMatch(line, @"\d[ \-]\d{3,}")) { string tight = Regex.Replace(line, @"(?<=\d)[ \-](?=\d)", ""); if (tight != line && Figures(tight).All(f => Stands(f, all))) bad.Clear(); }       /* and the other way round */ if (bad.Count > 0 && Regex.IsMatch(line, @"\d,\d{3}(?!\d)") && Figures(Regex.Replace(line, @"(?<=\d),(?=\d)", " ")).All(f => Stands(f, all))) bad.Clear();       /* 800,300 can be two numbers */ if (bad.Count > 0 && Either(line, all)) bad.Clear(); var m = labelled.Match(line); string value = m.Success ? m.Groups[2].Value.Trim() : line;
                if (bad.Count > 0) { o.Add(Yanzi.Scene.Cut(Figures(value).Any(bad.Contains) ? value : line, 60)); continue; }
                if (hard || value.Length > 24 || Figures(value).Count > 0 || Regex.IsMatch(line, @"[：:=＝]\s*$")) continue; /* 时区： or TEMP=, and what comes after it was looked up by the program */ if (flat == null) flat = Key(all); var cells7 = Regex.Split(line, @"[,，\t|｜；;]").Select(Key).Where(c => c.Length > 1).ToList(); if (cells7.Count > (line.IndexOfAny(new[] { ',', '，', '\t', '|', '｜', '；', ';' }) >= 0 ? 0 : 1) && cells7.All(flat.Contains)) continue; /* 许怀瑾,听雨轩,,xu@example.org: every cell was read, only never side by side */ if (Key(value).Length > 1 && !flat.Contains(Key(value))) o.Add(value);
            }
            return o.Distinct().ToList();
        }

        static readonly HashSet<string> plain = new HashSet<string>(Enumerable.Range(0, 13).Concat(new[] { 24, 30, 31, 52, 60, 100, 360, 365, 366, 1000, 1024, 1440, 3600, 10000, 86400, 1000000, 1048576, 100000000, 1000000000, 1073741824 }).Select(n => n.ToString()));      // for sums: hours, per cent, kilobytes

        /// <summary>A name that was shown cut short, and written with an ending of the model's own: gives the real one. null when nothing was made up.</summary>
        string Finished(string line)
        {
            string k = Key(line); lock (sights) foreach (var c in clipped) if (k.Length > c.Key.Length && k.StartsWith(c.Key, StringComparison.Ordinal)) return c.Value.Any(f => Key(f).Contains(k) || k.Contains(Key(f))) ? null : string.Join("」或「", c.Value.Take(3)); return null;
        }

        /// <summary>A line that was copied with a few letters or figures missing: gives the words as they stood on the screen. null when it is exact, or something else altogether.</summary>
        string Shorter(string line)
        {
            string k = Key(line), near = null; if (k.Length < 20 || Key(Goal).Contains(k)) return null; List<string> all; lock (sights) all = sights.SelectMany(s => s.Lines).ToList(); all.AddRange(Notes.SelectMany(n => n.Split('⏎', '\n')).Where(n => n.Length < 2000));
            foreach (var l in all)
            {
                if (l.Length < k.Length) continue; var m = labelled.Match(l); foreach (var part in new[] { l, m.Success ? m.Groups[2].Value : "" })
                {
                    string f = Key(part); if (f.Length < k.Length) continue; if (f.Contains(k) && !Regex.IsMatch(f.Replace(k, ""), @"[\w#]")) return null; if (f.Length - k.Length > Math.Max(3, k.Length * 12 / 100) || f == k) continue;
                    int at = 0; var left = new StringBuilder(); foreach (char c in f) if (at < k.Length && k[at] == c) at++; else left.Append(c); if (at == k.Length && Regex.IsMatch(left.ToString(), @"\w")) near = part.Trim();
                }
            }
            return near;
        }

        /// <summary>Holds back a figure that nobody has seen, once. Whoever means it writes it again, and the check at the end is told.</summary>
        void Vet(string text, bool sum)
        {
            if (Free || Gate.Prompt(Windows.Describe(Native.GetForegroundWindow()))) return; if (sum) text = string.Join("\n", Figures(Regex.Replace(text, @"\{[^{}]*\}", " ")).Where(f => !plain.Contains(f)));
            if (!sum) foreach (var line in text.Split('⏎', '\n').Select(x => x.Trim()).Where(x => x.Length > 24).Take(40)) { string made = Finished(line); if (made != null && warned.Add("made " + Key(line))) throw new Miss("清单里这个名字没有显示全，后面的字是猜的，先没有写。全文是「" + made + "」"); string full = Shorter(line); if (full != null && warned.Add("short " + Key(line))) throw new Miss("抄漏了字，先没有写。看到的原文是「" + full + "」。要照抄就写全；是有意去掉的，原样再写一遍"); }
            var fresh = Unseen(text, true).Where(v => warned.Add(Key(v))).ToList(); if (fresh.Count == 0) return;
            throw new Miss("「" + string.Join("」、「", fresh.Take(5)) + "」在看过的窗口、目标和记下的内容里都没有出现过，先没有写。要写的是查到的信息，就去能看到它的窗口用 get 取，再写 {名字}；是从图片里认出来的，先在那里 note 一下；真是要你自己拟的内容，原样再写一遍") { Made = true };
        }

        /// <summary>The same words once more, this time out of what the program itself has looked up: then they are no guess any longer.</summary>
        void Proven(string text, string own) { if (text == own) return; string has = Key(text), hand = Key(own); lock (sights) foreach (var v in loose.Keys.Where(v => has.Contains(Key(v)) && !hand.Contains(Key(v))).ToList()) loose.Remove(v); }

        /// <summary>Notes where a written value was read, and keeps in mind what was written without having been read anywhere.</summary>
        void Vouch(string text)
        {
            var front = Windows.Describe(Native.GetForegroundWindow()); if (Free || Gate.Prompt(front)) return; string into = Where(front); var bad = Unseen(text, false); lock (sights) { foreach (var v in text.Split('⏎', '\n').Select(x => x.Trim()).Where(x => x.Length > 0 && loose.ContainsKey(x) && !bad.Contains(x)).ToList()) loose.Remove(v); /* written again after it was looked up or worked out */ foreach (var v in bad) loose[v] = front.Handle; if (bad.Count > 0) wrote.Add(into); } Prune();
            foreach (var raw in text.Split('⏎', '\n').Select(x => x.Trim()).Where(x => x.Length > 0 && x.Length <= 90).Take(8))
            {
                if (Known(Key(raw))) continue; var m = labelled.Match(raw);
                foreach (var value in new[] { raw, m.Success ? m.Groups[2].Value.Trim() : "" })
                {
                    string bit = Key(value); if (bit.Length == 0 || Known(bit)) continue; string at = null, from = null; lock (sights) foreach (var s in sights.AsEnumerable().Reverse()) { if (s.Place == into) continue; at = s.Lines.FirstOrDefault(l => Key(l).Contains(bit)); if (at != null) { from = s.Title; break; } } if (at == null) continue;
                    int k = Math.Max(0, at.IndexOf(value, StringComparison.OrdinalIgnoreCase) - 50); Notes.Add("「" + Yanzi.Scene.Cut(value, 60) + "」是在「" + from + "」里看到的：" + (at.Length <= 120 ? at : at.Substring(k, Math.Min(120, at.Length - k)))); break;
                }
            }
        }
        bool Known(string bit) { return bit.Length == 0 || Key(Goal).Contains(bit) || Notes.Any(n => Key(n).Contains(bit)); }
    }
}
