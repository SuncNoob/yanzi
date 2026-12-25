using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Yanzi
{
    /// <summary>A video on bilibili as somebody sees it who opens its page without signing in: what it is called, how it does, and the few comments that are shown to everybody. Read from the addresses that the page itself asks, without opening a browser.</summary>
    static class Tube
    {
        static readonly Regex video = new Regex(@"^https?://(?:www\.|m\.)?bilibili\.com/video/(?<b>BV[0-9A-Za-z]{10})", RegexOptions.IgnoreCase);
        /// <summary>The number behind the letters: the site counts its videos, and writes the number in a kind of base 58.</summary>
        internal static long Number(string bv)
        {
            const string signs = "FcwAPNKTMug3GV5Lj7EJnHpWsx4tb8haYeviqBz6rkCy12mUSDQX9RdoZf"; var a = bv.ToCharArray(); char x = a[3]; a[3] = a[9]; a[9] = x; x = a[4]; a[4] = a[7]; a[7] = x; long n = 0; for (int i = 3; i < 12; i++) { int k = signs.IndexOf(a[i]); if (k < 0) return 0; n = n * 58 + k; } return (n & 2251799813685247L) ^ 23442827791579L;
        }
        static string Many(string n) { double v; return !double.TryParse(n, NumberStyles.Any, CultureInfo.InvariantCulture, out v) ? n : v >= 100000 ? (v / 10000).ToString("0.#", CultureInfo.InvariantCulture) + " 万" : v.ToString("#,0", CultureInfo.InvariantCulture); }
        static string Line(string s, int most) { s = Regex.Replace(s, @"\s+", " ").Trim(); return s.Length > most ? s.Substring(0, most) + "…" : s; }

        /// <summary>The comments in the answer of the site. count: how many there are in all.</summary>
        internal static string Voices(object said, out int shown, out string count)
        {
            var b = new StringBuilder(); shown = 0; count = Sky.Said(said, "data", "page", "count"); var top = Sky.In(said, "data", "upper", "top"); if (top != null) b.Append("置顶 ").Append(Sky.Said(top, "member", "uname")).Append("：").Append(Line(Sky.Said(top, "content", "message"), 300)).Append('\n'); var all = Sky.In(said, "data", "replies") as object[]; if (all == null) return b.ToString();
            foreach (var r in all) { shown++; b.Append(shown).Append(". ").Append(Sky.Said(r, "member", "uname")).Append("（赞 ").Append(Many(Sky.Said(r, "like"))).Append("，").Append(Sky.Said(r, "reply_control", "time_desc")).Append("）：").Append(Line(Sky.Said(r, "content", "message"), 500)).Append('\n'); var under = Sky.In(r, "replies") as object[]; if (under != null) foreach (var u in under.Take(5)) b.Append("   - 回复 ").Append(Sky.Said(u, "member", "uname")).Append("（赞 ").Append(Many(Sky.Said(u, "like"))).Append("）：").Append(Line(Sky.Said(u, "content", "message"), 300)).Append('\n'); int more; if (int.TryParse(Sky.Said(r, "rcount"), out more) && under != null && more > under.Length) b.Append("   - 这一条下面一共 ").Append(more).Append(" 条回复\n"); }
            return b.ToString();
        }

        static readonly Regex rack = new Regex(@"^https?://(?:api\.bilibili\.com/x/web-interface/(?:popular|ranking/v2)(?:/precious|/series/one)?(?:\?.*)?$|(?:www\.|m\.)?bilibili\.com/v/popular(?:/(?:all|(?<r>rank)(?:/all)?))?/?(?:\?.*)?$)", RegexOptions.IgnoreCase);
        /// <summary>A count the way people write it: one decimal from ten thousand on.</summary>
        static string Tenk(string n) { double v; return !double.TryParse(n, NumberStyles.Any, CultureInfo.InvariantCulture, out v) ? n : v >= 10000 ? (v / 10000).ToString("0.#", CultureInfo.InvariantCulture) + "万" : v.ToString("0", CultureInfo.InvariantCulture); }

        /// <summary>The videos of one of the site's own lists as a table, in the order of the list. The answer of the site is thirty thousand letters long, of which a model sees the beginning and the end: it had the places wrong. Null when there is no list in it.</summary>
        internal static string Charted(object said)
        {
            var all = Sky.In(said, "data", "list") as object[]; if (all == null) return null; var b = new StringBuilder("名次,标题,UP主,播放,点赞,时长,链接,简介\n"); int n = 0; double secs; Func<string, string> cell = x => x.IndexOf(',') >= 0 || x.IndexOf('"') >= 0 ? "\"" + x.Replace("\"", "\"\"") + "\"" : x;
            foreach (var v in all) { string bv = Sky.Said(v, "bvid"), title = Line(Sky.Said(v, "title"), 120); if (bv.Length == 0 || title.Length == 0) continue; n++; b.Append(n).Append(',').Append(cell(title)).Append(',').Append(cell(Line(Sky.Said(v, "owner", "name"), 40))).Append(',').Append(Tenk(Sky.Said(v, "stat", "view"))).Append(',').Append(Tenk(Sky.Said(v, "stat", "like"))).Append(',').Append(double.TryParse(Sky.Said(v, "duration"), NumberStyles.Any, CultureInfo.InvariantCulture, out secs) ? TimeSpan.FromSeconds(secs).ToString(secs >= 3600 ? @"h\:mm\:ss" : @"m\:ss") : "").Append(",https://www.bilibili.com/video/").Append(bv).Append(',').Append(cell(Line(Sky.Said(v, "desc"), 60))).Append('\n'); }
            return n == 0 ? null : b.ToString().TrimEnd();
        }

        internal static bool Racked(string url) { return url != null && rack.IsMatch(url); }
        /// <summary>One of the lists by its address, or by the address of the page that shows it. Null when it is none, or when the site gives nothing out.</summary>
        static Look.Page Rack(string url, CancellationToken stop)
        {
            var m = rack.Match(url ?? ""); if (!m.Success) return null; bool top = m.Groups["r"].Success || url.IndexOf("ranking/v2", StringComparison.OrdinalIgnoreCase) >= 0; string from = url.IndexOf("api.bilibili", StringComparison.OrdinalIgnoreCase) >= 0 ? url : "https://api.bilibili.com/x/web-interface/" + (top ? "ranking/v2?rid=0&type=all" : "popular?ps=20");
            var ask = Task.Run(() => Sky.Read(Sky.Get(from, "https://www.bilibili.com/", stop))); try { ask.Wait(7000); } catch (AggregateException) { stop.ThrowIfCancellationRequested(); } string t = ask.Status == TaskStatus.RanToCompletion ? Charted(ask.Result) : null; return t == null ? null : new Look.Page { Title = top ? "B站全站排行榜，按名次" : "B站热门，按热门名次", Url = url, Text = t };
        }

        /// <summary>Null when it is not such an address, or when nothing is given out.</summary>
        public static Look.Page Of(string url, CancellationToken stop)
        {
            var m = video.Match(url ?? ""); if (!m.Success) return Rack(url, stop); string bv = m.Groups["b"].Value; long n = Number(bv); if (n <= 0) return null; Func<string, Task<object>> ask = u => Task.Run(() => Sky.Read(Sky.Get(u, "https://www.bilibili.com/", stop))); string api = "https://api.bilibili.com/x/";
            var parts = ask(api + "player/pagelist?bvid=" + bv); var tags = ask(api + "tag/archive/tags?bvid=" + bv); var words = ask(api + "v2/reply?type=1&sort=1&pn=1&ps=20&oid=" + n); var view = ask(api + "web-interface/view?bvid=" + bv); try { Task.WaitAll(new Task[] { parts, tags, words, view }, 7000); } catch (AggregateException) { stop.ThrowIfCancellationRequested(); }
            Func<Task<object>, object> had = t => t.Status == TaskStatus.RanToCompletion ? t.Result : null; object v = Sky.In(had(view), "data"), w = had(words); var p = Sky.In(had(parts), "data") as object[]; string title = Sky.Said(v, "title"); if (title.Length == 0 && p != null && p.Length > 0) title = Sky.Said(p[0], "part"); int shown = 0; string count = ""; string talk = w == null ? "" : Voices(w, out shown, out count); if (title.Length == 0 && talk.Length == 0) return null;
            var b = new StringBuilder("标题：").Append(title).Append('\n'); double secs; if (v != null) { b.Append("UP 主：").Append(Sky.Said(v, "owner", "name")); if (double.TryParse(Sky.Said(v, "pubdate"), NumberStyles.Any, CultureInfo.InvariantCulture, out secs)) b.Append("，").Append(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(secs).ToLocalTime().ToString("yyyy-MM-dd HH:mm")).Append(" 发布"); b.Append("\n播放 ").Append(Many(Sky.Said(v, "stat", "view"))).Append("，点赞 ").Append(Many(Sky.Said(v, "stat", "like"))).Append("，投币 ").Append(Many(Sky.Said(v, "stat", "coin"))).Append("，收藏 ").Append(Many(Sky.Said(v, "stat", "favorite"))).Append("，弹幕 ").Append(Many(Sky.Said(v, "stat", "danmaku"))).Append("\n简介：").Append(Line(Sky.Said(v, "desc"), 1200)).Append('\n'); }
            if (p != null && p.Length > 0 && double.TryParse(Sky.Said(p[0], "duration"), out secs)) b.Append("时长：").Append(TimeSpan.FromSeconds(secs).ToString(secs >= 3600 ? @"h\:mm\:ss" : @"m\:ss")).Append(p.Length > 1 ? "，一共 " + p.Length + " 集" : "").Append('\n'); var t9 = Sky.In(had(tags), "data") as object[]; if (t9 != null && t9.Length > 0) b.Append("标签：").Append(string.Join("、", t9.Select(x => Sky.Said(x, "tag_name")))).Append('\n');
            int whole; int.TryParse(count, out whole); b.Append("\n评论区"); if (talk.Length == 0) b.Append("没有读到"); else b.Append("（一共 ").Append(Many(count)).Append(" 条，按赞排").Append(whole > shown * 2 ? "，没登录只给看最前面这 " + shown + " 条和它们下面的回复。答的时候说清楚只看到这些，不要说成全部" : "").Append("）：\n").Append(talk); return new Look.Page { Title = title, Url = "https://www.bilibili.com/video/" + bv, Text = b.ToString().TrimEnd() };
        }
    }
}
