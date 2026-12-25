using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>What an invitation means by the clock on this wall, and whether it runs into something else on that day. Worked out here, because a model that turns 06:00Z into a local time in its head gets it wrong now and then.</summary>
    static class Clash
    {
        internal sealed class Item { public DateTime From, To; public bool Open; public int Road; public string What = "", Place = "", Said = ""; public string Hours { get { return From.ToString("HH:mm") + (Open ? "" : "–" + (To.Date > From.Date ? "第二天 " : "") + To.ToString("HH:mm")); } } }
        static readonly Regex day = new Regex(@"(?<![\d.:])(?:(?<y>20\d\d)\s*[-/.年]\s*)?(?<m>1[0-2]|0?[1-9])\s*(?:[-/]|月)\s*(?<d>3[01]|[12]\d|0?[1-9])\s*[日号]?(?![\d:])"), span = new Regex(@"(?<![\d:])(?<a>[01]?\d|2[0-3])[:：](?<b>[0-5]\d)(?:\s*(?:-|–|—|~|～|到|至)\s*(?<c>[01]?\d|2[0-4])[:：](?<e>[0-5]\d))?(?![\d:])"), asks = new Regex("参加|能不能|能去|赶得|冲突|撞|重叠|排得|来得及|有空|空不空|时间|安排|日程|几点|改期|挪");
        static string Day(DateTime d) { return d.ToString("yyyy-MM-dd") + " 周" + "日一二三四五六"[(int)d.DayOfWeek]; }

        /// <summary>The events of a calendar file, by the clock of this place.</summary>
        internal static List<Item> Events(string ics, TimeZoneInfo home)
        {
            var o = new List<Item>(); ics = Regex.Replace(ics, @"\r?\n[ \t]", ""); foreach (Match v in Regex.Matches(ics, @"BEGIN:VEVENT([\s\S]*?)END:VEVENT"))
            {
                string b = v.Groups[1].Value; Func<string, Match> row = k => Regex.Match(b, @"(?m)^" + k + @"(?<p>;[^:\r\n]*)?:(?<v>[^\r\n]*)", RegexOptions.IgnoreCase); bool world = false, whole = false; Func<Match, DateTime?> when = m =>
                {
                    if (!m.Success) return null; var t = Regex.Match(m.Groups["v"].Value.Trim(), @"^(\d{8})(?:T(\d{4})(\d{2})?(Z)?)?$"); DateTime d; if (!t.Success || !DateTime.TryParseExact(t.Groups[1].Value + (t.Groups[2].Success ? t.Groups[2].Value : "0000"), "yyyyMMddHHmm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return null; if (!t.Groups[2].Success) { whole = true; return d; } if (t.Groups[4].Success) { world = true; return TimeZoneInfo.ConvertTimeFromUtc(d, home); } return d;
                };
                var from = when(row("DTSTART")); if (from == null) continue; var to = when(row("DTEND")); Func<string, string> said = k => row(k).Groups["v"].Value.Replace("\\,", "，").Replace("\\n", " ").Replace("\\;", "；").Trim(); string zone = Regex.Match(row("DTSTART").Groups["p"].Value, @"TZID=""?([^;:""]+)").Groups[1].Value; if (zone.Length > 0 && !Regex.IsMatch(zone, "Shanghai|China|Beijing|Chongqing|Hong_Kong|Taipei|Macau|Singapore|Perth", RegexOptions.IgnoreCase)) continue;       // another town: the model has the zones for that
                o.Add(new Item { From = from.Value, To = to ?? from.Value, Open = to == null || to == from || whole, What = said("SUMMARY"), Place = said("LOCATION"), Said = world ? "文件里写的是世界时 " + TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(from.Value, DateTimeKind.Unspecified), home).ToString("HH:mm") : whole ? "一整天" : "" });
            } return o;
        }

        /// <summary>A calendar file in which the hours stand as they were given and are marked as world time all the same: the calendar would show them eight hours late. Gives the file without the mark, or null when there is nothing to put right. words: what was read, and what was said about it.</summary>
        internal static string Homely(string ics, string words, TimeZoneInfo home)
        {
            var mark = new Regex(@"(?im)^(?<a>DTSTART|DTEND)(?<p>;[^:\r\n]*)?:(?<d>\d{8})T(?<h>\d{2})(?<m>\d{2})(?<s>\d{2})?Z(?=[ \t]*\r?$)"); var all = mark.Matches(ics).Cast<Match>().Where(m => m.Groups["a"].Value.Equals("DTSTART", StringComparison.OrdinalIgnoreCase)).ToList(); if (all.Count == 0) return null;
            Func<int, int, bool> stands = (h, m) => Regex.IsMatch(words, @"(?<![\d:：])0?" + h + @"\s*[:：]\s*" + m.ToString("00") + @"(?!\d)" + (m == 0 ? "|(?<!\\d)0?" + h + "\\s*点(?!半)" : m == 30 ? "|(?<!\\d)0?" + h + "\\s*点半" : "")); int plain = 0, moved = 0; foreach (var m in all) { DateTime d; if (!DateTime.TryParseExact(m.Groups["d"].Value + m.Groups["h"].Value + m.Groups["m"].Value, "yyyyMMddHHmm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return null; var here = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(d, DateTimeKind.Utc), home); if (here == d) return null; if (stands(d.Hour, d.Minute)) plain++; if (stands(here.Hour, here.Minute)) moved++; }
            if (plain * 5 < all.Count * 4 || moved * 2 > all.Count) return null; string zone = home.BaseUtcOffset == TimeSpan.FromHours(8) ? ";TZID=Asia/Shanghai" : ""; return mark.Replace(ics, m => m.Groups["a"].Value + zone + ":" + m.Groups["d"].Value + "T" + m.Groups["h"].Value + m.Groups["m"].Value + (m.Groups["s"].Success ? m.Groups["s"].Value : "00"));
        }

        /// <summary>What a calendar will show of this file, in a line.</summary>
        internal static string Shown(string ics, TimeZoneInfo home)
        {
            var o = Events(ics, home); if (o.Count == 0) return ""; var again = Regex.Matches(ics, @"(?im)^RRULE:").Count; return "。日历里会显示：" + string.Join("；", o.Take(6).Select(e => Day(e.From) + " " + (e.Said == "一整天" ? "全天" : e.Hours) + " " + e.What)) + (o.Count > 6 ? " 等 " + o.Count + " 条" : "") + (again > 0 ? "（有 " + again + " 条会重复）" : "");
        }

        static readonly Regex travel9 = new Regex(@"(?:开车|打车|坐车|骑车|走路|步行|地铁|高铁|公交|车程|路程|路上|赶到|赶去|赶回|过去|过来|回来|回去|单程)[^，,。；;]{0,14}?(?:(?<half>半)\s*个?\s*(?:小时|钟头)|(?<h>\d{1,2}(?:\.\d)?|[一二两三四五])\s*个?\s*(?<x>半)?\s*(?:小时|钟头)(?<x>半)?(?:\s*零?\s*(?<n>\d{1,2})\s*分钟?)?|(?<m>\d{1,3})\s*分钟?|(?<q>[一二两三])\s*刻钟)");
        /// <summary>The minutes on the road that stand in the words themselves: "it takes 40 minutes to drive back". 0 when there are none.</summary>
        static int Travel(string s)
        {
            var m = travel9.Match(s); if (!m.Success) return 0; Func<string, double> n = x => { double d; if (double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d; int i = "一二三四五".IndexOf(x, StringComparison.Ordinal); return x == "两" ? 2 : i + 1; };
            if (m.Groups["half"].Success) return 30; if (m.Groups["q"].Success) return (int)n(m.Groups["q"].Value) * 15; if (m.Groups["m"].Success) return int.Parse(m.Groups["m"].Value); return (int)Math.Round(n(m.Groups["h"].Value) * 60) + (m.Groups["x"].Success ? 30 : 0) + (m.Groups["n"].Success ? int.Parse(m.Groups["n"].Value) : 0);
        }

        /// <summary>What stands in a plan written by hand: a day on a line of its own or in front, and hours.</summary>
        internal static List<Item> Lines(string text, DateTime now)
        {
            var o = new List<Item>(); DateTime? at = null; foreach (var raw in text.Split('\n'))
            {
                string l = raw.Trim(); var d = day.Match(l); if (d.Success) { int m = int.Parse(d.Groups["m"].Value), k = int.Parse(d.Groups["d"].Value), y = d.Groups["y"].Success ? int.Parse(d.Groups["y"].Value) : now.Year; if (k > DateTime.DaysInMonth(y, m)) continue; at = new DateTime(y, m, k); if (!d.Groups["y"].Success && (at.Value - now.Date).TotalDays < -120) at = at.Value.AddYears(1); } if (at == null) continue;
                foreach (Match s in span.Matches(l)) { var from = at.Value.AddHours(int.Parse(s.Groups["a"].Value)).AddMinutes(int.Parse(s.Groups["b"].Value)); bool open = !s.Groups["c"].Success; var to = open ? from : at.Value.AddHours(int.Parse(s.Groups["c"].Value)).AddMinutes(int.Parse(s.Groups["e"].Value)); if (to < from) to = to.AddDays(1); string what = Regex.Replace(day.Replace(span.Replace(l, " "), " "), @"(?<!\S)(?:周|星期)[一二三四五六日天](?!\S)|^[\s\-–•·*|,，、:：]+|[\s,，|]+$", " ").Trim(); o.Add(new Item { From = from, To = to, Open = open, Road = Travel(what), What = what.Length > 44 ? what.Substring(0, 44) + "…" : what }); }
            } return o;
        }

        static string Named(Item x) { return x.Hours + (x.What.Length > 0 ? "「" + x.What + "」" : ""); }
        /// <summary>Whether two of them are at the same time, in minutes. 0 when not.</summary>
        static int Over(Item a, Item b) { if (a.Open && b.Open) return a.From == b.From ? 1 : 0; if (a.Open) return a.From >= b.From && a.From < b.To ? 1 : 0; if (b.Open) return Over(b, a); return Math.Max(0, (int)((a.To < b.To ? a.To : b.To) - (a.From > b.From ? a.From : b.From)).TotalMinutes); }

        /// <summary>texts: what was read, each with whether it is a calendar file.</summary>
        internal static List<string> Of(string goal, IEnumerable<string> texts, DateTime now, TimeZoneInfo home)
        {
            var o = new List<string>(); var events = new List<Item>(); var plans = new List<List<Item>>(); foreach (var t in texts) if (t.Contains("BEGIN:VEVENT")) events.AddRange(Events(t, home)); else if (t.Length < 5000) { var l = Lines(t, now); if (l.Count > 0 && l.Count <= 60) plans.Add(l); }
            foreach (var e in events.Take(6)) o.Add("「" + e.What + "」按这边的时间是 " + Day(e.From) + " " + (e.Said == "一整天" ? "" : e.Hours) + (e.Said.Length > 0 ? "（" + e.Said + "）" : "") + (e.Place.Length > 0 ? "，在 " + e.Place : "")); if (!asks.IsMatch(goal)) return o;
            foreach (var e in events.Take(6)) { var there = plans.SelectMany(p => p).Where(x => x.From.Date == e.From.Date).OrderBy(x => x.From).ToList(); if (there.Count == 0) continue; var hit = there.Where(x => Over(e, x) > 0).ToList(); var next = there.FirstOrDefault(x => x.From >= e.To && !hit.Contains(x)); var last = there.LastOrDefault(x => x.To <= e.From && !hit.Contains(x)); string road = null; var busy = hit.Concat(last == null ? new Item[0] : new[] { last }).Where(x => x.Road > 0 && !x.Open).OrderByDescending(x => x.To).FirstOrDefault(); if (busy != null && !e.Open) { var there1 = busy.To.AddMinutes(busy.Road); int late = (int)(there1 - e.From).TotalMinutes, rest = (int)(e.To - there1).TotalMinutes; road = "。" + busy.To.ToString("HH:mm") + " 才完，加上它自己写的路上 " + busy.Road + " 分钟，最快 " + there1.ToString("HH:mm") + " 到：" + (late <= 0 ? "来得及" + (late < 0 ? "，还早 " + -late + " 分钟" : "，刚好") : rest <= 0 ? "晚 " + late + " 分钟，已经散了" : "晚 " + late + " 分钟，只赶得上最后 " + rest + " 分钟") + "。第一行说来不来得及、晚多少，就用这几个数"; } o.Add((hit.Count > 0 ? "它和他那天的 " + string.Join("、", hit.Select(x => Named(x) + (x.Open || e.Open ? "" : " 撞上 " + Over(e, x) + " 分钟"))) + (hit.Any(x => x.Open || e.Open) ? " 撞在一起" : "") : "它和他那天写着的几件没有直接撞上") + (last != null ? "；前一件 " + Named(last) + "，中间隔 " + (int)(e.From - last.To).TotalMinutes + " 分钟" : "") + (next != null ? "；后一件 " + Named(next) + "，中间隔 " + (int)(next.From - e.To).TotalMinutes + " 分钟" : "") + (road ?? "。路上的时间还没有算进去：先算几点走、几点到，会剩下多少，再写第一行") + "。" + (hit.Count > 0 ? "撞上了，第一行就不能说能参加，要说会撞、差多少" : "")); }
            if (events.Count == 0 && Regex.IsMatch(goal, "冲突|撞|重叠|排得|有没有空|来得及|赶得")) foreach (var p in plans) { var l = p.Where(x => !x.Open).ToList(); var two = l.SelectMany((a, i) => l.Skip(i + 1).Where(b => Over(a, b) > 0).Select(b => Day(a.From) + " " + Named(a) + " 和 " + Named(b) + " 撞上 " + Over(a, b) + " 分钟")).Take(6).ToList(); if (two.Count > 0) o.Add("程序对过钟点：" + string.Join("；", two)); }
            return o;
        }
    }
}
