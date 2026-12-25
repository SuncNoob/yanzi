using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>「明天」 in the record of a meeting is the day after the meeting, and not the day after today. Which days such words stand for, counted from the day they were said on.</summary>
    static class Dayof
    {
        const string week = "日一二三四五六";
        internal static readonly Regex word = new Regex(@"大后天|大前天|今[天晚]|明[天晚早]|后天|昨[天晚]|前天|(?<w>下下|上上|下|上|这|本)\s*个?\s*(?:周|星期|礼拜)\s*(?<k>[一二三四五六日天])|(?<n>下|上|这|本)\s*个?\s*月\s*(?<d>3[01]|[12]\d|[1-9])\s*[日号]");
        static readonly Regex head = new Regex(@"^\W{0,3}(?:(?:会议|开会|记录|发送|发布|通话|聊天|录音|拜访)?(?:时间|日期|于)|Date|Sent)?\s*[:：]?\s*\W{0,2}(?:(?<y>20\d\d)\s*[-/.年]\s*(?<m>1[0-2]|0?[1-9])\s*[-/.月]\s*(?<d>3[01]|[12]\d|0?[1-9])(?!\d)|(?<m>1[0-2]|0?[1-9])\s*月\s*(?<d>3[01]|[12]\d|0?[1-9])\s*[日号]|(?<m>1[0-2]|0?[1-9])[-/](?<d>3[01]|[12]\d|0?[1-9])(?=\s|$|[)）\]】,，:：周星（(]))", RegexOptions.IgnoreCase);
        static string Day(DateTime d) { return d.Month + " 月 " + d.Day + " 日（周" + week[(int)d.DayOfWeek] + "）"; }

        /// <summary>The day such a word stands for when it is said on that day. Null when there is no such day.</summary>
        internal static DateTime? Means(Match m, DateTime at)
        {
            string s = m.Value; if (m.Groups["w"].Success)
            {
                int k = "一二三四五六日".IndexOf(m.Groups["k"].Value == "天" ? "日" : m.Groups["k"].Value, StringComparison.Ordinal), by = m.Groups["w"].Value == "下下" ? 2 : m.Groups["w"].Value == "下" ? 1 : m.Groups["w"].Value == "上" ? -1 : m.Groups["w"].Value == "上上" ? -2 : 0; return at.AddDays(-(((int)at.DayOfWeek + 6) % 7) + k + 7 * by);
            }
            if (m.Groups["n"].Success) { var first = new DateTime(at.Year, at.Month, 1).AddMonths(m.Groups["n"].Value == "下" ? 1 : m.Groups["n"].Value == "上" ? -1 : 0); int d = int.Parse(m.Groups["d"].Value); return d > DateTime.DaysInMonth(first.Year, first.Month) ? (DateTime?)null : first.AddDays(d - 1); }
            return at.AddDays(s == "大后天" ? 3 : s == "后天" ? 2 : s[0] == '明' ? 1 : s[0] == '今' ? 0 : s[0] == '昨' ? -1 : s == "前天" ? -2 : -3);
        }

        /// <summary>What the words for days in this text mean. A line that begins with a day which is over, or is today, says when the lines from there on were said; before the first of them nothing is known.</summary>
        internal static List<string> Of(string text, DateTime now)
        {
            var o = new List<KeyValuePair<DateTime, List<string>>>(); if (text.Length > 40000 || !word.IsMatch(text)) return new List<string>(); DateTime? at = null; foreach (var raw in text.Split('\n'))
            {
                string l = raw.Trim(); var h = head.Match(l); if (h.Success)
                {
                    int m = int.Parse(h.Groups["m"].Value), d = int.Parse(h.Groups["d"].Value), y = h.Groups["y"].Success ? int.Parse(h.Groups["y"].Value) : now.Year; at = null; if (d <= DateTime.DaysInMonth(y, m)) { var x = new DateTime(y, m, d); if (!h.Groups["y"].Success && x > now.Date && (x.AddYears(-1) - now.Date).TotalDays > -60) x = x.AddYears(-1); if (x <= now.Date && (now.Date - x).TotalDays < (h.Groups["y"].Success ? 4000 : 200)) at = x; }
                }
                if (at == null) continue; foreach (Match w in word.Matches(l)) { var d = Means(w, at.Value); if (d == null) continue; string said = "「" + Regex.Replace(w.Value, @"\s+", "") + "」是 " + Day(d.Value); int i = o.FindIndex(x => x.Key == at.Value); if (i < 0) { o.Add(new KeyValuePair<DateTime, List<string>>(at.Value, new List<string>())); i = o.Count - 1; } if (!o[i].Value.Contains(said) && o[i].Value.Count < 8) o[i].Value.Add(said); }
            }
            return o.Take(6).Select(x => "里面的日子要从说话那天算，不从今天算。" + Day(x.Key) + "那天说的：" + string.Join("，", x.Value)).ToList();
        }
    }
}
