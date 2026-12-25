using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>
    /// What is to be said to the person at its time. It is kept in one small file beside the program, so nothing is lost while the program or the computer is off: what was missed is said as soon as it is back.
    /// </summary>
    static class Later
    {
        /// <summary>Every: empty for once, or 每天, 工作日, 每周一三五, 每月5日, 每年12月25日.</summary>
        public sealed class Item { public DateTime At; public string Every = "", Text = ""; }
        static readonly object one = new object(); internal static string Place = Path.Combine(Access.Folder, "later.txt");

        static List<Item> Load()
        {
            var o = new List<Item>(); if (!File.Exists(Place)) return o; foreach (var l in File.ReadAllLines(Place, Encoding.UTF8)) { var p = l.Split('\t'); DateTime at; if (p.Length >= 3 && DateTime.TryParseExact(p[0], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) o.Add(new Item { At = at, Every = p[1], Text = string.Join("\t", p.Skip(2)).Replace("⏎", "\n") }); } return o.OrderBy(x => x.At).ToList();
        }
        static void Save(List<Item> l) { File.WriteAllLines(Place, l.OrderBy(x => x.At).Select(x => x.At.ToString("yyyy-MM-dd HH:mm") + "\t" + x.Every + "\t" + x.Text.Replace("\r", "").Replace("\n", "⏎")), Encoding.UTF8); }

        const string clock = @"(?<h>[01]?\d|2[0-4])[:：](?<m>[0-5]\d)";
        static readonly Regex once = new Regex(@"^(?<y>\d{4})\s*[-/.年]\s*(?<mo>\d{1,2})\s*[-/.月]\s*(?<d>\d{1,2})\s*日?\s*(?:[（(]?(?:星期|周)[一二三四五六日天][）)]?\s*)?" + clock + @"\s*[，,：:]?\s*(?<t>\S[\s\S]*)$"), today = new Regex("^" + clock + @"\s*[，,：:]?\s*(?<t>\S[\s\S]*)$"), soon = new Regex(@"^(?<n>\d{1,5})\s*(?<u>分钟?|小时|个小时)\s*(?:以后|之后|后)\s*[，,：:]?\s*(?<t>\S[\s\S]*)$"),
            often = new Regex(@"^(?<e>每[天日]|每个?工作日|工作日|每?周末|每?(?:个)?(?:周|星期)\s*[一二三四五六日天](?:\s*(?:到|至|-|~|、|,|，|和)?\s*(?:周|星期)?[一二三四五六日天])*|每个?月\s*\d{1,2}\s*[日号]|每年\s*\d{1,2}\s*月\s*\d{1,2}\s*[日号]?)\s*(?:的)?\s*" + clock + @"\s*[，,：:]?\s*(?<t>\S[\s\S]*)$");

        /// <summary>One of the forms above from the words for it. Null when it makes no sense.</summary>
        static string Rule(string e)
        {
            e = Regex.Replace(e, @"\s+", ""); if (Regex.IsMatch(e, "^每[天日]$")) return "每天"; if (e.EndsWith("工作日", StringComparison.Ordinal)) return "工作日"; if (e.EndsWith("周末", StringComparison.Ordinal)) return "每周六日"; var m = Regex.Match(e, @"^每个?月(\d+)"); if (m.Success) { int d = int.Parse(m.Groups[1].Value); return d < 1 || d > 31 ? null : "每月" + d + "日"; } m = Regex.Match(e, @"^每年(\d+)月(\d+)"); if (m.Success) { int mo = int.Parse(m.Groups[1].Value), d = int.Parse(m.Groups[2].Value); return mo < 1 || mo > 12 || d < 1 || d > DateTime.DaysInMonth(2024, mo) ? null : "每年" + mo + "月" + d + "日"; }
            const string week = "一二三四五六日"; string s = Regex.Replace(e.Replace('天', '日'), "每个?|周|星期|[、,，和]", ""); s = Regex.Replace(s, "(.)[到至~-](.)", x => { int a = week.IndexOf(x.Groups[1].Value[0]), b = week.IndexOf(x.Groups[2].Value[0]); return a < 0 || b < a ? "" : week.Substring(a, b - a + 1); }); s = string.Concat(week.Where(c => s.IndexOf(c) >= 0)); return s.Length == 0 ? null : s.Length == 7 ? "每天" : s == "一二三四五" ? "工作日" : "每周" + s;
        }
        static bool Falls(string every, DateTime d)
        {
            int w = ((int)d.DayOfWeek + 6) % 7; if (every == "每天") return true; if (every == "工作日") return w < 5; if (every.StartsWith("每周", StringComparison.Ordinal)) return every.IndexOf("一二三四五六日"[w], 2) >= 0; var m = Regex.Match(every, @"^每月(\d+)日$"); if (m.Success) return d.Day == Math.Min(int.Parse(m.Groups[1].Value), DateTime.DaysInMonth(d.Year, d.Month)); m = Regex.Match(every, @"^每年(\d+)月(\d+)日$"); return m.Success && d.Month == int.Parse(m.Groups[1].Value) && d.Day == Math.Min(int.Parse(m.Groups[2].Value), DateTime.DaysInMonth(d.Year, d.Month));
        }
        internal static DateTime Next(string every, TimeSpan at, DateTime after) { for (var d = after.Date; ; d = d.AddDays(1)) if (Falls(every, d) && d + at > after) return d + at; }

        public static string Day(DateTime d, DateTime now) { int n = (d.Date - now.Date).Days; string w = "周" + "日一二三四五六"[(int)d.DayOfWeek]; return (n == 0 ? "今天" : n == 1 ? "明天" : n == 2 ? "后天" : n == -1 ? "昨天" : (d.Year == now.Year ? "" : d.Year + "年") + d.Month + "月" + d.Day + "日") + (n == 0 ? "" : " " + w) + " " + d.ToString("H:mm"); }

        /// <summary>Remembers one thing. line: the time, then what is to be said. Says how it was understood.</summary>
        public static string Set(string line, DateTime now)
        {
            line = line.Trim().Trim('「', '」', '"').Trim(); var i = new Item(); Match m; if ((m = once.Match(line)).Success) { try { i.At = new DateTime(int.Parse(m.Groups["y"].Value), int.Parse(m.Groups["mo"].Value), int.Parse(m.Groups["d"].Value)); } catch (ArgumentOutOfRangeException) { throw new Miss("没有这一天：" + line.Substring(0, m.Groups["t"].Index).Trim()); } i.At += Clock(m); if (i.At <= now) throw new Miss("这个时间已经过了（现在是 " + now.ToString("M月d日 H:mm") + "）。他说的多半是以后的那一次，算清楚再写"); }
            else if ((m = today.Match(line)).Success) { i.At = now.Date + Clock(m); if (i.At <= now) i.At = i.At.AddDays(1); } else if ((m = soon.Match(line)).Success) { double n = double.Parse(m.Groups["n"].Value) * (m.Groups["u"].Value.StartsWith("分", StringComparison.Ordinal) ? 1 : 60); i.At = now.AddMinutes(n); if (i.At.Second > 0) i.At = i.At.AddSeconds(60 - i.At.Second); i.At = new DateTime(i.At.Year, i.At.Month, i.At.Day, i.At.Hour, i.At.Minute, 0); }
            else if ((m = often.Match(line)).Success) { i.Every = Rule(m.Groups["e"].Value); if (i.Every == null) throw new Miss("「" + m.Groups["e"].Value + "」没有看懂是哪几天"); i.At = Next(i.Every, Clock(m), now); } else throw new Miss("没有看懂什么时候。写成 remind 2026-12-25 15:00 开会，或者 remind 30 分钟后 关火、remind 每天 9:00 打卡、remind 每周一 9:00 交周报、remind 每月5日 9:00 交房租");
            i.Text = m.Groups["t"].Value.Trim().TrimEnd('。'); lock (one) { var all = Load(); if (!all.Any(x => x.At == i.At && x.Every == i.Every && x.Text == i.Text)) { all.Add(i); Save(all); Undo.Did("提醒「" + Scene.Cut(i.Text, 20) + "」", () => { lock (one) { var l = Load(); int n = l.RemoveAll(x => x.Text == i.Text && x.Every == i.Every); Save(l); return n > 0; } }); } } return "记下了：" + (i.Every.Length > 0 ? i.Every + " " + i.At.ToString("H:mm") + "，第一次是" : "") + Day(i.At, now) + "，提醒「" + i.Text + "」。" + (i.Every == "工作日" ? "工作日就是周一到周五，法定放假和调休它不认得，告诉他一声。" : "") + "到点小鸟会带着这句话出来；那时电脑关着或者燕子没开，下次打开就补上";
        }
        /// <summary>Once more, a little later. That is no change anybody would want to take back.</summary>
        public static void Again(string text, DateTime at) { lock (one) { var all = Load(); all.Add(new Item { At = new DateTime(at.Year, at.Month, at.Day, at.Hour, at.Minute, 0), Text = text }); Save(all); } }
        static TimeSpan Clock(Match m) { return new TimeSpan(int.Parse(m.Groups["h"].Value), int.Parse(m.Groups["m"].Value), 0); }

        /// <summary>Forgets what these words name.</summary>
        public static string Drop(string words)
        {
            words = words.Trim().Trim('「', '」', '"').Trim(); lock (one)
            {
                var all = Load(); bool every = Regex.IsMatch(words, "^(?:全部|所有|都|全)"); var hit = every ? all.ToList() : all.Where(x => x.Text == words).ToList(); if (hit.Count == 0) hit = all.Where(x => x.Text.IndexOf(words, StringComparison.OrdinalIgnoreCase) >= 0 || x.At.ToString("H:mm") == words).ToList(); if (hit.Count == 0) hit = all.Where(x => words.IndexOf(x.Text, StringComparison.OrdinalIgnoreCase) >= 0).ToList(); if (hit.Count == 0) throw new Miss("没有记着「" + words + "」" + (all.Count == 0 ? "，现在一件都没有记" : "。记着的有：" + string.Join("、", all.Select(x => x.Text)))); if (hit.Count > 1 && !every) throw new Miss("对得上的有 " + hit.Count + " 件：" + string.Join("、", hit.Select(x => Day(x.At, DateTime.Now) + " " + x.Text)) + "。写全一点，都不要就写 remind 取消 全部"); Save(all.Except(hit).ToList()); Undo.Did("取消的提醒", () => { lock (one) { var l = Load(); l.AddRange(hit); Save(l); return true; } }); return "取消了：" + string.Join("、", hit.Select(x => x.Text));
            }
        }

        public static bool Any { get { try { lock (one) return Load().Count > 0; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } } }
        public static Stock List() { List<Item> l; lock (one) l = Load(); var now = DateTime.Now; return new Stock { Title = l.Count == 0 ? "他还没有让你到点提醒过什么" : "他让你到点提醒的，一共 " + l.Count + " 件，每行是 下一次 | 多久一次 | 说什么", Text = string.Join("\n", l.Select(x => Day(x.At, now) + " | " + (x.Every.Length == 0 ? "就一次" : x.Every) + " | " + x.Text)) }; }

        /// <summary>What has come due. Each is given out once; what comes again gets its next time.</summary>
        public static List<Item> Due(DateTime now)
        {
            lock (one) { if (!File.Exists(Place)) return new List<Item>(); List<Item> all; try { all = Load(); } catch (IOException) { return new List<Item>(); } var due = all.Where(x => x.At <= now).Select(x => new Item { At = x.At, Every = x.Every, Text = x.Text }).ToList(); if (due.Count == 0) return due; foreach (var x in all.Where(x => x.At <= now && x.Every.Length > 0)) x.At = Next(x.Every, x.At.TimeOfDay, now); all.RemoveAll(x => x.At <= now); try { Save(all); } catch (IOException) { return new List<Item>(); } catch (UnauthorizedAccessException) { return new List<Item>(); } return due; }
        }
    }
}
