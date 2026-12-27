using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>
    /// Whether a page is fit to be put in front of somebody. What has been read is remembered here, so that a page can be judged before it is opened, and without being fetched a second time.
    /// Only what can be told for certain is told: that there is nothing on it, that it is gone, or that it lets nobody read on without paying. Whether it is any good is for the model to say, who has read it.
    /// </summary>
    static class Vet
    {
        sealed class Kept { public string Title, Text, Flaw; }
        static readonly ConcurrentDictionary<string, Kept> had = new ConcurrentDictionary<string, Kept>(StringComparer.OrdinalIgnoreCase);
        static string Key(string url) { return Regex.Replace((url ?? "").Trim(), @"^https?://(?:www\.)?|#.*$|/$|/(?=\?)", "", RegexOptions.IgnoreCase); }

        /// <summary>Remembers what a page says, under each of its addresses, and what is wrong with it. beside: what is written on its buttons.</summary>
        public static void Keep(string title, string text, string beside, params string[] urls) { if (string.IsNullOrEmpty(text)) return; text = text.Replace('⏎', '\n'); if (had.Count > 300) had.Clear(); var k = new Kept { Title = title ?? "", Text = text, Flaw = Flaw(text, beside) }; foreach (var u in urls) if (!string.IsNullOrEmpty(u)) had[Key(u)] = k; }
        /// <summary>A page that has been read already, or null.</summary>
        public static Look.Page Had(string url) { Kept k; return had.TryGetValue(Key(url), out k) ? new Look.Page { Title = k.Title, Url = url, Text = k.Text, Flaw = k.Flaw } : null; }

        static readonly Regex shut = new Regex(@"还剩\s*\d+\s*页(?:未读|可)|试读(?:已?结束|到此)|(?:付费|购买|充值|开通(?:VIP|会员))后?(?:即可|才能|可以?)?(?:继续)?(?:查看|阅读|解锁|下载)(?:全文|完整|剩余|全部|本)|剩余\s*\d+\s*%?[^。\n]{0,8}(?:付费|未读|解锁)|此处为(?:付费|会员)内容|(?:\d\s*张?|下载[^，。\n]{0,4}|所需|兑换)(?:下载券|文库券|学贝)|(?:下载券|文库券|学贝)\s*(?:下载|兑换|[:：]?\s*\d)|加入资料篮", RegexOptions.IgnoreCase),
            files = new Regex(@"资料编号|文档(?:格式|大小|页数)|下载(?:所需|需要|本文|文档|该资源|该资料)|所需(?:积分|点数|金币|下载币|学点)", RegexOptions.IgnoreCase), surely = new Regex(@"资料编号|文档(?:格式|大小|页数)\s*[:：]|所需(?:积分|点数|金币|下载币|学点)", RegexOptions.IgnoreCase), sheets = new Regex(@"上传者|上传人|页数\s*[:：]?\s*\d|收藏.{0,6}下载|下载.{0,6}收藏"),       // the page of a file, for certain and most likely
            till = new Regex(@"\d+\s*(?:积分|金币|下载币|学点)|(?:积分|金币|下载币|学点)\s*[:：]?\s*\d+|[¥￥]\s*\d|\d\s*元\s*(?:下载|购买)|付费下载|购买(?:本|该)(?:资料|文档|套)", RegexOptions.IgnoreCase), club = new Regex(@"VIP|会员|充值", RegexOptions.IgnoreCase),       // what it costs, and that it may cost something
            gone = new Regex(@"页面(?:不存在|找不到了?|已(?:被)?删除|走丢)|404\s*(?:Not Found|错误|页面)|(?:内容|文章|视频|帖子|商品|页面)(?:已|已经)(?:被)?(?:下架|删除|失效)|Page not found|没有知识存在的荒原|应用程序中的服务器错误|(?:访问|查看|请求|查找)的(?:页面|内容|资源|网页)(?:可能)?(?:不存在|已被删除|找不到)|HTTP\s*(?:Status|错误|Error)?\s*404", RegexOptions.IgnoreCase), broke = new Regex(@"HTTP\s*(?:Status|错误|Error)?\s*50[0234]", RegexOptions.IgnoreCase),       // broke: a server that fell over; an article about such an error is longer
            guarded = new Regex("安全验证|人机验证|访问(?:异常|过于频繁|受限)|请(?:完成|通过)验证|verify you are (?:a )?human|enable JavaScript and cookies", RegexOptions.IgnoreCase),
            member = new Regex(@"(?:登录|注册|关注)(?:后|即可|才能)(?:可|即可|才能)?(?:继续)?(?:查看|阅读|浏览|解锁)(?!(?:更多|全部|完整|剩余)?(?:精彩|热门)?(?:评论|回复|留言|弹幕))(?:全文|更多|完整|剩余|全部)?|(?:sign in|log in|subscribe) to (?:continue|read)", RegexOptions.IgnoreCase);

        /// <summary>The words of a page without the list of its links.</summary>
        static string Body9(string text) { int cut = (text ?? "").IndexOf(Body.linked9, StringComparison.Ordinal); return cut < 0 ? text ?? "" : text.Substring(0, cut); }

        /// <summary>The page says of itself that there is nothing.</summary>
        internal static bool Gone(string text) { string t = Body9(text); int n = Regex.Replace(t, @"\s+", "").Length; return n < 1500 && gone.IsMatch(t) || n < 400 && broke.IsMatch(t); }

        public const string Empty = "那一页上几乎没有内容";
        /// <summary>What is wrong with a page, in words for the model. Null when nothing is.</summary>
        public static string Flaw(string text, string beside = null)
        {
            string t = Body9(text); int n = Regex.Replace(t, @"\s+", "").Length; if (n < 1500 && guarded.IsMatch(t)) return "那个网站要先过一道验证"; if (n < 1500 && gone.IsMatch(t) || n < 400 && broke.IsMatch(t)) return "那一页已经没有了"; string all = beside == null ? t : t + "\n" + beside; if (shut.IsMatch(all)) return "要付费或下载才看得全"; if (files.IsMatch(all) && till.IsMatch(all) || surely.IsMatch(all) && club.IsMatch(all) || sheets.IsMatch(all) && till.IsMatch(all)) return "是卖资料的页面，要付费或下载才看得全"; if (n < 1500 && member.IsMatch(t)) return "要登录才看得全"; if (n < 120) return Empty; return null;
        }

        static bool Bare(char c) { return char.IsLetterOrDigit(c); }
        static bool Ends(char c) { return "，。；：？！,;?!\n\r\t“”\"「」（）()《》【】".IndexOf(c) >= 0; }
        /// <summary>Where in a text these words stand, whatever blanks and signs there are between them: first letter and the one after the last. Null when they are not there.</summary>
        static int[] Where(string text, string words)
        {
            var at = new List<int>(); var b = new StringBuilder(); for (int i = 0; i < text.Length; i++) if (Bare(text[i])) { b.Append(char.ToLowerInvariant(text[i])); at.Add(i); } string want = new string((words ?? "").Where(Bare).Select(char.ToLowerInvariant).ToArray()); if (want.Length < 2) return null; int k = b.ToString().IndexOf(want, StringComparison.Ordinal); return k < 0 ? null : new[] { at[k], at[k + want.Length - 1] + 1 };
        }
        /// <summary>
        /// The words as the page really has them, from one comma or full stop to the next, short enough for an address. A sentence that was copied with a slip is found by what is most like it. Null when the page has nothing like it.
        /// </summary>
        public static string Clause(string text, string words)
        {
            string t = Body9(text); var w = Where(t, words); if (w == null)
            {
                string want = new string((words ?? "").Where(Bare).Select(char.ToLowerInvariant).ToArray()); if (want.Length < 6) return null; string best = null; double most = 0; foreach (var l in t.Split('\n')) { if (l.Length < 4) continue; string y = new string(l.Where(Bare).Select(char.ToLowerInvariant).ToArray()); int hit = 0; for (int i = 0; i + 2 <= want.Length; i++) if (y.IndexOf(want.Substring(i, 2), StringComparison.Ordinal) >= 0) hit++; double v = hit / (double)(want.Length - 1); if (v > most) { most = v; best = l; } } if (best == null || most < 0.7) return null;
                string head = null; for (int n = Math.Min(want.Length, 14); n >= 5 && head == null; n--) for (int i = 0; i + n <= want.Length; i++) if (Where(best, want.Substring(i, n)) != null) { head = want.Substring(i, n); break; } if (head == null) return null; int from = t.IndexOf(best, StringComparison.Ordinal); w = Where(best, head); w[0] += from; w[1] += from;
            }
            int a = w[0], e = Math.Min(w[1], w[0] + 60); for (int i = 0; i < 24 && a > 0 && !Ends(t[a - 1]); i++) a--; if (a > 0 && !Ends(t[a - 1])) a = w[0]; while (a < e && !Bare(t[a])) a++; int stop = e; for (int i = a; i < e; i++) if (t[i] == '\n' || t[i] == '\t') { stop = i; break; } e = stop; for (int i = 0; i < 30 && e < t.Length && !Ends(t[e]); i++) e++; if (e - a > 70) { int cut = -1; for (int i = a + 6; i < a + 70 && i < t.Length; i++) if (Ends(t[i])) cut = i; e = cut > 0 ? cut : a + 40; } while (e > a && !Bare(t[e - 1])) e--; return e - a < 2 ? null : t.Substring(a, e - a);
        }

        static readonly Regex tex11 = new Regex(@"\\\(.*?\\\)|\\\[.*?\\\]|\$+[^$\n]+\$+", RegexOptions.Singleline);
        /// <summary>Words that a browser really writes on the page: a formula in TeX stands there as something else, so the longest plain piece near it is looked for instead.</summary>
        internal static string Bald(string text, string words)
        {
            if (words == null || !Regex.IsMatch(words, @"\\[(\[]|\\\)|\$")) return words; int at = text.IndexOf(words, StringComparison.Ordinal); if (at < 0) return words; string near = tex11.Replace(text.Substring(at, Math.Min(400, text.Length - at)), "\n"); var best = Regex.Split(near, @"[\n，。；：,;:（）()]+").Select(x => x.Trim()).Where(x => x.Length >= 5 && x.IndexOf('\\') < 0 && x.IndexOf('$') < 0).Take(6).Where(x => text.IndexOf(x, StringComparison.Ordinal) >= at /* the browser goes to the first place where it stands */).OrderByDescending(x => x.Length).FirstOrDefault(); return best ?? words;
        }

        /// <summary>The address of a page together with the words it is to open at. Browsers of the Chrome family scroll to them and lay colour under them.</summary>
        public static string At(string url, string words)
        {
            if (string.IsNullOrEmpty(words)) return url; string w = Uri.EscapeDataString(Regex.Replace(words, @"\s+", " ").Trim()).Replace("-", "%2D"); int old = url.IndexOf(":~:", StringComparison.Ordinal); if (old >= 0) url = url.Substring(0, old).TrimEnd('#'); return url + (url.IndexOf('#') >= 0 ? "" : "#") + ":~:text=" + w;
        }

        static readonly Regex holes = new Regex(@"(?:已知函数|若|设|则|且|为|是|当|即|[=＝])\s*[，,。；;]|[，,]\s*[，,。]");
        /// <summary>A problem whose formulas are pictures: what is read has gaps where they stood.</summary>
        public static bool Holes(string text, string from) { int at = text.IndexOf(from, StringComparison.Ordinal); if (at < 0) return false; string x = text.Substring(at, Math.Min(260, text.Length - at)); return holes.Matches(x).Count >= 2; }

        static readonly Regex noise = new Regex("(?:帮|替|给|跟|和)我|一下子?|一[个篇道部些张首本家款条份]|几[个篇道部张首本家款条]|搜索|搜|找|查|推荐|看看|讲讲?|挑|选|打开|请|麻烦|想要?|需要|好看|好用|好的|比较|最好|最新|有没有|什么|哪[个家款]|怎么|吧|呢|吗|的|了");
        /// <summary>Whether a page speaks of the matter at all. Only a Chinese page can be held against Chinese words.</summary>
        public static bool Speaks(string text, params string[] about)
        {
            string t = Body9(text); int han = t.Count(c => c >= 0x4e00 && c <= 0x9fff); if (han < 80) return true; bool any = false; foreach (var a in about) { string w = noise.Replace(a ?? "", " ").Trim(); if (Regex.Replace(w, @"\W+", "").Length < 2) continue; any = true; if (Look.Fits(w, t) >= 0.25) return true; } return !any;
        }
    }
}
