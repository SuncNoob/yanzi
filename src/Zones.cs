using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>What time it is somewhere else, by the rules Windows keeps for every zone, summer time included. People get this wrong twice a year, and models do so at any time.</summary>
    static class Zones
    {
        static readonly string[] places =
        {
            "纽约|华盛顿|波士顿|费城|迈阿密|亚特兰大|多伦多|渥太华|美东|美国东部=Eastern Standard Time", "芝加哥|休斯[敦顿]|达拉斯|奥斯汀|美中部|美国中部=Central Standard Time", "丹佛|盐湖城=Mountain Standard Time", "洛杉矶|旧金山|西雅图|硅谷|圣地亚哥|圣何塞|拉斯维加斯|波特兰|温哥华|美西|美国西部=Pacific Standard Time", "夏威夷|檀香山=Hawaiian Standard Time",
            "伦敦|英国|爱丁堡|曼彻斯特|剑桥|牛津|都柏林|爱尔兰=GMT Standard Time", "里斯本|葡萄牙=GMT Standard Time", "巴黎|法国|马德里|西班牙|巴塞罗那|布鲁塞尔|比利时|哥本哈根|丹麦=Romance Standard Time", "柏林|德国|慕尼黑|法兰克福|汉堡|罗马|意大利|米兰|阿姆斯特丹|荷兰|苏黎世|瑞士|日内瓦|维也纳|奥地利|斯德哥尔摩|瑞典|挪威|奥斯陆=W. Europe Standard Time", "布拉格|捷克|布达佩斯|匈牙利=Central Europe Standard Time", "华沙|波兰=Central European Standard Time", "赫尔辛基|芬兰|基辅|乌克兰=FLE Standard Time", "雅典|希腊=GTB Standard Time",
            "莫斯科=Russian Standard Time", "伊斯坦布尔|土耳其=Turkey Standard Time", "迪拜|阿联酋|阿布扎比=Arabian Standard Time", "沙特|利雅得=Arab Standard Time", "以色列|特拉维夫=Israel Standard Time", "开罗|埃及=Egypt Standard Time", "南非|约翰内斯堡|开普敦=South Africa Standard Time", "肯尼亚|内罗毕=E. Africa Standard Time", "尼日利亚|拉各斯=W. Central Africa Standard Time",
            "印度(?!尼)|孟买|新德里|班加罗尔=India Standard Time", "曼谷|泰国|河内|越南|胡志明市|雅加达=SE Asia Standard Time", "新加坡|吉隆坡|马来西亚|马尼拉|菲律宾=Singapore Standard Time", "东京|日本|大阪|京都=Tokyo Standard Time", "首尔|韩国|釜山=Korea Standard Time", "悉尼|墨尔本|堪培拉=AUS Eastern Standard Time", "布里斯班=E. Australia Standard Time", "珀斯=W. Australia Standard Time", "奥克兰|新西兰|惠灵顿=New Zealand Standard Time", "圣保罗|里约=E. South America Standard Time", "布宜诺斯艾利斯|阿根廷=Argentina Standard Time", "墨西哥城=Central Standard Time (Mexico)", "北京|上海|中国|国内=China Standard Time"
        };
        static readonly Regex asks = new Regex(@"时差|几点|\d\s*(?:点|:\d\d)|[一二两三四五六七八九十]\s*点|当地时间|上午|下午|晚上|早上|凌晨|开会|会议|通话|打电话|视频会|上班|\d\s*[ap]\.?m\b|o'clock", RegexOptions.IgnoreCase), wide = new Regex("美国(?!东部|中部|西部)|加拿大|澳大利亚|澳洲");

        static TimeZoneInfo By(string id) { try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch (TimeZoneNotFoundException) { return null; } catch (InvalidTimeZoneException) { return null; } }
        static string Hours(double h) { return Math.Abs(h).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " 小时"; }
        static string Clocked(double h) { int m = (int)Math.Round(h * 60); return m / 60 + ":" + (m % 60).ToString("00"); }

        /// <summary>For a wish that speaks of an hour and of another place: how far apart the two are, until when, and when both are awake or at work. Null when it does not.</summary>
        internal static List<string> Of(string goal, DateTime now, TimeZoneInfo home)
        {
            string said = Regex.Replace(goal, @"[A-Za-z]:\\[^\s，。；]*|https?://\S+", " "); var o = new List<string>(); if (!asks.IsMatch(said)) return o; string own = home.Id == "China Standard Time" ? "北京" : "这边";
            var there = new List<KeyValuePair<string, TimeZoneInfo>>(); foreach (var p in places) { int cut = p.LastIndexOf('='); var m = Regex.Match(said, "(?:" + p.Substring(0, cut) + ")(?!产|进口|代购|制造|药|料理|菜|签证|买|带回|带来|寄来|的?(?:牌子|货))"); if (!m.Success) continue; var z = By(p.Substring(cut + 1)); if (z != null && z.Id != home.Id && there.All(x => x.Value.Id != z.Id)) there.Add(new KeyValuePair<string, TimeZoneInfo>(m.Value, z)); }
            if (there.Count == 0 && wide.IsMatch(said)) { string w = wide.Match(said).Value; bool south = w[0] == '澳'; o.Add(w + "不止一个时区，他没说是哪个城市。" + (south ? "悉尼" : "东部（纽约）和西部（洛杉矶）") + "的写在下面，拿不准就问他"); foreach (var x in south ? new[] { "悉尼=AUS Eastern Standard Time" } : new[] { "纽约=Eastern Standard Time", "洛杉矶=Pacific Standard Time" }) { var z = By(x.Split('=')[1]); if (z != null) there.Add(new KeyValuePair<string, TimeZoneInfo>(x.Split('=')[0], z)); } }
            foreach (var x in there.Take(3))
            {
                Func<DateTime, double> gap = d => (x.Value.GetUtcOffset(TimeZoneInfo.ConvertTimeToUtc(d, home)) - home.GetUtcOffset(d)).TotalHours; var noon = DateTime.SpecifyKind(now.Date.AddHours(12), DateTimeKind.Unspecified); double g = gap(noon); if (Math.Abs(g) < 0.01) { o.Add(x.Key + "和" + own + "没有时差"); continue; }
                DateTime? turn = null; for (int i = 1; i < 200 && turn == null; i++) if (gap(noon.AddDays(i)) != g) turn = noon.AddDays(i); var a = DateTime.SpecifyKind(now.Date.AddHours(9), DateTimeKind.Unspecified); Func<double, string> day = h => h < 0 ? "前一天 " : h >= 24 ? "第二天 " : "";
                var s = new StringBuilder(x.Key + "比" + own + (g < 0 ? "晚 " : "早 ") + Hours(g) + (turn != null ? "（到 " + turn.Value.AddDays(-1).ToString("yyyy年M月d日") + " 都是这样，之后是" + (gap(turn.Value) < 0 ? "晚 " : "早 ") + Hours(gap(turn.Value)) + "）" : "") + "。对着看："); s.Append(string.Join("，", new[] { 9.0, 15, 18 }.Select(h => x.Key + " " + Clocked(h) + " = " + own + day(h - g) + (day(h - g).Length == 0 ? " " : "") + Clocked((h - g + 24) % 24))));
                Func<double, double, string> both = (from, to) => { var l = new List<string>(); double? at = null; for (double h = 0; h <= 24; h += 0.5) { double far = ((h + g) % 24 + 24) % 24; bool ok = h < 24 && h >= from && h < to && far >= from && far < to; if (ok && at == null) at = h; if (!ok && at != null) { double f = at.Value + g; l.Add(own + " " + Clocked(at.Value) + "–" + Clocked(h) + "（" + x.Key + day(f) + (day(f).Length == 0 ? " " : "") + Clocked((f + 24) % 24) + "–" + Clocked(((h + g) % 24 + 24) % 24) + "）"); at = null; } } return l.Count == 0 ? "没有" : string.Join("、", l); };
                string work = both(9, 18); s.Append("。两边都在上班（9 点到 18 点）的时候：").Append(work); s.Append("；两边都醒着（8 点到 22 点）的时候：").Append(both(8, 22)); o.Add(s.ToString());
            }
            if (o.Count > 0) o[0] = "时差程序算好了，直接用，不用再推一遍。" + o[0]; return o;
        }
    }
}
