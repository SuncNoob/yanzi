using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>Rules that go by the days before a date: giving a ticket back, cancelling a room, telling the landlord. A model now and then takes three days for more than seven, and the wrong step of the table follows from it. So the days between the day he speaks of and the days in the papers are counted here.</summary>
    static class Ahead
    {
        const string many = @"(?:\d+|[一二两三四五六七八九十]+)\s*(?:个?\s*工作日|天|日(?!期)|个?\s*小时|个?\s*(?:自然)?月|周|个?\s*星期)";
        static readonly Regex steps = new Regex(@"(?:前|提前|不足|不到|不满|少于|超过|满|距离?|离)[^。；;\n\d]{0,8}" + many + "|" + many + @"\s*(?:以内|之内|以前|之前|以上|内|前|通知|无理由)"), notice = new Regex(@"提前[^。；;\n]{0,14}(?:天|日|月|周|星期)|通知"),
            day = new Regex(@"(?<![\d.:：/-])(?:(?<y>20\d\d)\s*[-/.年]\s*(?<m>1[0-2]|0?[1-9])\s*[-/.月]\s*(?<d>3[01]|[12]\d|0?[1-9])(?!\d)|(?<m>1[0-2]|0?[1-9])\s*月\s*(?<d>3[01]|[12]\d|0?[1-9])\s*[日号])"), clock = new Regex(@"\G[\s\S]{0,26}?(?<![\d:：])(?<a>[01]?\d|2[0-3])[:：](?<b>[0-5]\d)(?!\d)"),
            over = new Regex(@"\G\s*[日号]?\s*(?:才|刚|就)?(?:在\S{1,6})?(?:买|下单|收到|签收|拿到|入职|签|订|办|交|到货|开始租|住进)"), asks = new Regex("能(?:不能)?(?:退|取消|改|换)|退得|退多少|来得及|过期|到期|赔多少|扣多少|(?:还有|还剩)(?:几天|多久|多少天)");
        static string Day(DateTime d) { return d.Month + " 月 " + d.Day + " 日（周" + "日一二三四五六"[(int)d.DayOfWeek] + "）"; }

        /// <summary>The day that is meant. Without a year it is the next one, unless it is only just over or he says that something was done on it.</summary>
        static DateTime? Meant(Match m, string text, DateTime now)
        {
            int y = m.Groups["y"].Success ? int.Parse(m.Groups["y"].Value) : now.Year, k = int.Parse(m.Groups["m"].Value), d = int.Parse(m.Groups["d"].Value); if (d > DateTime.DaysInMonth(y, k)) return null; var x = new DateTime(y, k, d); if (m.Groups["y"].Success) return x;
            bool was = over.Match(text, m.Index + m.Length).Success; return x < now.Date ? was || (now.Date - x).TotalDays <= 65 ? x : x.AddYears(1) : was && x > now.Date ? x.AddYears(-1) : x;
        }

        /// <summary>his: what he said. texts: the papers. Null when no paper has a rule that goes by days, or he speaks of no day.</summary>
        internal static string Of(string his, IEnumerable<string> texts, DateTime now)
        {
            his = Regex.Replace(his ?? "", @"[A-Za-z]:\\[^\s，。；]*|https?://\S+", " "); var all = texts.Where(t => t != null && t.Length > 0 && t.Length < 60000).ToList(); var rules = all.Where(t => steps.IsMatch(t)).ToList(); if (rules.Count == 0) return null;
            var said = new List<DateTime>(); foreach (Match m in day.Matches(his)) { var d = Meant(m, his, now); if (d != null) said.Add(d.Value); } foreach (Match w in Dayof.word.Matches(his)) { var d = Dayof.Means(w, now.Date); if (d != null) said.Add(d.Value); } if (said.Count == 0 && asks.IsMatch(his)) said.Add(now.Date); said = said.Distinct().ToList(); if (said.Count == 0 || said.Count > 3) return null;
            Func<List<string>, Dictionary<DateTime, DateTime?>> dates = of => { var o = new Dictionary<DateTime, DateTime?>(); foreach (var t in of) foreach (Match m in day.Matches(t)) { var d = Meant(m, t, now); if (d == null) continue; var c = clock.Match(t, m.Index + m.Length); DateTime? at = c.Success ? d.Value.AddMinutes(int.Parse(c.Groups["a"].Value) * 60 + int.Parse(c.Groups["b"].Value)) : (DateTime?)null; DateTime? had; if (!o.TryGetValue(d.Value, out had) || had == null) o[d.Value] = at; } return o; };
            var there = dates(all); if (there.Count > 8) there = dates(rules); if (there.Count > 8) return null; string rule = string.Join("\n", rules); bool hours = Regex.IsMatch(rule, @"\d\s*个?\s*小时"), work = rule.Contains("工作日"); var lines = new List<string>();
            foreach (var d in said)
            {
                var ends = there.Keys.Where(t => t != d && Math.Abs((t - d).TotalDays) <= 400).OrderBy(t => Math.Abs((t - d).TotalDays)).Take(4).ToList(); if (d != now.Date && !ends.Contains(now.Date) && (d < now.Date || notice.IsMatch(rule))) ends.Add(now.Date);
                foreach (var t in ends)
                {
                    DateTime a = d < t ? d : t, b = d < t ? t : d; string l = (a == now.Date ? "今天 " : "") + Day(a) + "到" + (b == now.Date ? "今天 " : " ") + Day(b) + "是 " + (int)(b - a).TotalDays + " 天"; DateTime? at; if (work) l += "，中间周一到周五有 " + Enumerable.Range(0, (int)(b - a).TotalDays).Count(i => a.AddDays(i).DayOfWeek != DayOfWeek.Saturday && a.AddDays(i).DayOfWeek != DayOfWeek.Sunday) + " 天（节假日没有扣）";
                    if (hours && d < t && there.TryGetValue(t, out at) && at != null) l += d == now.Date ? "，从现在到 " + at.Value.ToString("HH:mm") + " 还有 " + (int)(at.Value - now).TotalHours + " 小时" : "，到 " + at.Value.ToString("HH:mm") + " 还有 " + (int)(at.Value - d.AddDays(1)).TotalHours + " 到 " + (int)(at.Value - d).TotalHours + " 小时"; if (!lines.Contains(l)) lines.Add(l);
                }
            }
            return lines.Count == 0 ? null : "日子程序数好了，是哪一档、来不来得及照这个定，不要自己再数：" + string.Join("；", lines.Take(7));
        }
    }
}
