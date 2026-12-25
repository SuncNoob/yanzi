using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Yanzi
{
    /// <summary>
    /// Trains between two towns on a day. The railway's own page shows them to everybody, without signing in, but its form is hard to fill in for a program and takes a person half a minute: with the short names of the
    /// two stations in the address it opens on the answer. Nothing is booked here.
    /// </summary>
    static class Rails
    {
        /// <summary>What was asked for. Until: 24:00 when nothing is said about the time.</summary>
        public sealed class Ride { public string From, To, Kinds = "", Seat, Said = ""; public DateTime Day; public int Since, Until = 1440; public bool Free; }
        public sealed class Train { public string No, From, To, Go, Come, Took, Later; public string[] Seats; public int At { get { return Minutes(Go); } } public int Ride { get { return Minutes(Took); } } }

        static readonly Regex asked = new Regex(@"^(?:火车票|高铁票?|动车票?|车票|火车|车次|12306)\s*[:：]?\s*(?<a>[\u4e00-\u9fff]{2,8}?)\s*(?:到|去|至|->|→|—|-|\s)\s*(?<b>[\u4e00-\u9fff]{2,8})\s+(?<d>20\d\d-\d{1,2}-\d{1,2})(?<w>(?:[\s,，、].*)?)$");
        static readonly Regex span = new Regex(@"(?<a>\d{1,2})(?:[:：](?<am>\d\d)|\s*点(?<ah>半)?)?\s*(?:到|至|-|—|~|～)\s*(?<b>\d{1,2})(?:[:：](?<bm>\d\d)|\s*点(?<bh>半)?)"), after = new Regex(@"(?<a>\d{1,2})(?:[:：](?<am>\d\d)|\s*点(?<ah>半)?)\s*(?<w>以后|之后|后|以前|之前|前)");
        static readonly string[] seats = { "商务座", "优选一等座", "一等座", "二等座", "高级软卧", "软卧", "硬卧", "软座", "硬座", "无座", "其他" };
        static int Minutes(string clock) { int c = (clock ?? "").IndexOf(':'); return c < 0 ? 0 : int.Parse(clock.Substring(0, c)) * 60 + int.Parse(clock.Substring(c + 1)); }
        static int Clocked(Match m, string h) { return Math.Min(1440, int.Parse(m.Groups[h].Value) * 60 + (m.Groups[h + "m"].Success ? int.Parse(m.Groups[h + "m"].Value) : m.Groups[h + "h"].Success ? 30 : 0)); }

        /// <summary>From where, to where, when and which ones, or null when it is about something else.</summary>
        public static Ride Asked(string words)
        {
            var m = asked.Match((words ?? "").Trim()); DateTime d; if (!m.Success || !DateTime.TryParse(m.Groups["d"].Value, out d)) return null; string w = m.Groups["w"].Value.Trim(' ', ',', '，', '、'); var o = new Ride { From = m.Groups["a"].Value, To = m.Groups["b"].Value, Day = d, Said = w, Free = Regex.IsMatch(w, "有票|有座|余票") };
            var s = span.Match(w); var t = after.Match(w); if (s.Success) { o.Since = Clocked(s, "a"); o.Until = Clocked(s, "b"); if (o.Until <= o.Since) o.Until = 1440; } else if (t.Success) { int at = Clocked(t, "a"); if (Regex.IsMatch(w, "下午|晚上|傍晚") && at < 720) at += 720; if (t.Groups["w"].Value.EndsWith("后", StringComparison.Ordinal)) o.Since = at; else o.Until = at; }
            else foreach (var p in new[] { "凌晨 0 6", "早上 5 10", "清早 5 10", "早晨 5 10", "上午 6 12", "中午 11 14", "下午 12 18", "傍晚 16 20", "晚上 18 24", "夜里 20 24" }) { var c = p.Split(' '); if (w.Contains(c[0])) { o.Since = int.Parse(c[1]) * 60; o.Until = int.Parse(c[2]) * 60; break; } }
            string kind = Regex.Match(words.Trim(), "^(?:高铁|动车)").Value + " " + w; if (kind.Contains("高铁")) o.Kinds += "GC"; if (kind.Contains("动车")) o.Kinds += "D"; o.Seat = seats.Where(x => w.Contains(x)).OrderByDescending(x => x.Length).FirstOrDefault(); return o;
        }

        static Dictionary<string, string> codes;       // the name of every station, and its three letters
        /// <summary>The list the railway publishes for its own page: @bjb|北京北|VAP|…</summary>
        public static Dictionary<string, string> Read(string list) { var o = new Dictionary<string, string>(); foreach (var r in (list ?? "").Split('@').Skip(1)) { var c = r.Split('|'); if (c.Length > 2 && !o.ContainsKey(c[1])) o[c[1]] = c[2]; } return o; }
        static string Code(Dictionary<string, string> all, ref string name) { string s; if (all.TryGetValue(name, out s)) return s; string bare = Regex.Replace(name, "(?:火车站|高铁站|站|市)$", ""); if (all.TryGetValue(bare, out s)) { name = bare; return s; } return null; }

        /// <summary>The address on which the trains stand. all: the stations, or null to fetch them.</summary>
        public static string Address(string from, string to, DateTime day, Dictionary<string, string> all = null)
        {
            if (all == null) { if (codes == null || codes.Count == 0) codes = Read(Look.Plain("https://kyfw.12306.cn/otn/resources/js/framework/station_name.js", 7000)); all = codes; } if (all.Count == 0) throw new Miss("12306 的车站名单取不到。换个地方查，比如 open https://trains.ctrip.com/");
            string a = Code(all, ref from), b = Code(all, ref to); if (a == null || b == null) throw new Miss("12306 里没有叫「" + (a == null ? from : to) + "」的车站，写城市名或者准确的站名"); if (day.Date < DateTime.Today) throw new Miss("那天已经过去了，日期要从今天算起"); if (day.Date > DateTime.Today.AddDays(15)) throw new Miss("12306 只卖 15 天以内的票，" + day.ToString("M 月 d 日") + "的还查不到");
            return "https://kyfw.12306.cn/otn/leftTicket/init?linktypeid=dc&fs=" + Uri.EscapeDataString(from) + "," + a + "&ts=" + Uri.EscapeDataString(to) + "," + b + "&date=" + day.ToString("yyyy-MM-dd") + "&flag=N,N,Y";
        }

        static readonly Regex row = new Regex(@"(?m)^(?<no>[A-Z]?\d{1,4})\n(?:(?!\d)[^\n]{1,10}\n)?(?:查看票价[^\n]*\n)?(?<a>[\u4e00-\u9fff]{2,8})\n(?<b>[\u4e00-\u9fff]{2,8})\n(?<go>\d\d:\d\d)\n(?<come>\d\d:\d\d)\n(?<took>\d{1,3}:\d\d)\n(?<day>[^\n]{1,8}到达)\n(?<s>(?:(?:--|有|无|候补|\*|\d{1,3})\n)+)");
        /// <summary>The trains on that page. It has a line for every cell, eleven cells of seats to a train, and names a train once for every station it stops at in either town.</summary>
        public static List<Train> Trains(string text)
        {
            string s = string.Join("\n", (text ?? "").Split('\n').Select(x => x.Trim(' ', '\r', '\t', '\uFFFC')).Where(x => x.Length > 0)) + "\n"; return row.Matches(s).Cast<Match>().Select(m => new Train { No = m.Groups["no"].Value, From = m.Groups["a"].Value, To = m.Groups["b"].Value, Go = m.Groups["go"].Value, Come = m.Groups["come"].Value, Took = m.Groups["took"].Value, Later = m.Groups["day"].Value == "当日到达" ? "" : m.Groups["day"].Value.Replace("到达", ""), Seats = m.Groups["s"].Value.TrimEnd('\n').Split('\n') }).ToList();
        }

        static bool Has(string cell) { return cell == "有" || Regex.IsMatch(cell, "^[1-9]"); }
        static string Seat(Train t, string name) { int i = Array.IndexOf(seats, name); return i >= 0 && i < t.Seats.Length ? t.Seats[i] : "--"; }
        static bool Free(Train t, string seat) { return seat != null ? Has(Seat(t, seat)) : t.Seats.Take(9).Any(Has); }       // standing is no seat

        /// <summary>One station of a train in each town: the one that was asked for, or else the one that most trains use.</summary>
        static List<Train> Once(List<Train> all, Ride ask)
        {
            foreach (bool to in new[] { false, true }) { string name = Regex.Replace(to ? ask.To : ask.From, "(?:火车站|高铁站|站)$", ""); Func<Train, string> at = t => to ? t.To : t.From; if (all.Any(t => at(t) == name) && !all.Any(t => at(t) != name && at(t).StartsWith(name, StringComparison.Ordinal))) all = all.Where(t => at(t) == name).ToList(); }
            var from = all.GroupBy(t => t.From).ToDictionary(g => g.Key, g => g.Count()); var into = all.GroupBy(t => t.To).ToDictionary(g => g.Key, g => g.Count()); return all.GroupBy(t => t.No).Select(g => g.OrderByDescending(t => from[t.From]).ThenByDescending(t => into[t.To]).First()).OrderBy(t => t.At).ToList();
        }

        static string Long(int minutes) { return minutes < 60 ? minutes + " 分钟" : minutes / 60 + " 小时" + (minutes % 60 > 0 ? " " + minutes % 60 + " 分" : ""); }
        static string Line(Train t) { return t.No + " " + t.From + " " + t.Go + " → " + t.To + " " + t.Later + t.Come + "，" + Long(t.Ride) + "，" + string.Join("、", new[] { 3, 2, 1, 0, 6, 5, 4, 8, 7, 9, 10 }.Where(i => i < t.Seats.Length && t.Seats[i] != "--").Select(i => seats[i] + (Regex.IsMatch(t.Seats[i], @"^\d") ? " 剩 " + t.Seats[i] + " 张" : " " + t.Seats[i]))); }

        /// <summary>The trains that fit, a line to each, under a line with what can be counted. Null when the page has none at all.</summary>
        public static string Lines(string text, Ride ask)
        {
            var all = Trains(text); if (all.Count == 0) return null; var once = Once(all, ask); var fit = once.Where(t => t.At >= ask.Since && t.At < ask.Until && (ask.Kinds.Length == 0 || ask.Kinds.IndexOf(t.No[0]) >= 0)).ToList(); string odd = ""; if (fit.Count == 0) { odd = "你要的（" + ask.Said + "）一趟也没有，下面是那天全部的车。"; fit = once; }
            string seat = ask.Seat ?? (fit.Count(t => Seat(t, "二等座") != "--") * 2 > fit.Count ? "二等座" : null); var free = fit.Where(t => Free(t, seat)).ToList(); int kept = fit.Count; if (ask.Free && free.Count > 0) fit = free; string what = seat == null ? "有座位" : seat + "还有票";
            string head = odd + kept + " 趟，" + (free.Count == 0 ? "没有一趟" + what : what + "的 " + free.Count + " 趟") + (free.Count == 0 ? "" : "，最早的是 " + free[0].No + "（" + free[0].Go + " 开），最快的是 " + string.Join("、", free.Where(t => t.Ride == free.Min(x => x.Ride)).Take(3).Select(t => t.No + "（" + t.Go + " 开，" + Long(t.Ride) + "）"))) + "。"; return head + "\n" + string.Join("\n", fit.Select(Line));
        }
    }

    sealed partial class Body
    {
        /// <summary>The trains on the page in front, as soon as they are there.</summary>
        public Stock Trains9(Rails.Ride ask)
        {
            string s = null, text = ""; for (long t = Clock.Ms; ; Thread.Sleep(200)) { text = reader.Whole(400000) ?? ""; s = Rails.Lines(text, ask); if (s != null && Clock.Ms - t > 300) break; if (Regex.IsMatch(text, "没有查询到|没有符合|很抱歉") || Clock.Ms - t > 9000) break; }
            if (s == null) throw new Miss("12306 开着，可是没有列出车次。看一眼画面，或者换个地方查"); return new Stock { Title = "12306 上 " + ask.Day.ToString("M 月 d 日") + " " + ask.From + "到" + ask.To + (ask.Said.Length > 0 ? "（" + ask.Said + "）" : "") + "的车，按开车时间排。同一趟车停好几站的，只列最常用的那一站。候补是卖完了要排队", Text = s, Address = Address() };
        }
    }
}
