using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Yanzi
{
    /// <summary>
    /// What the person is to see, to choose from or to press is opened in front of them, at the very words it is about. It is read first, where nobody sees it: a page that wants money, that is gone or that speaks of something else never comes up.
    /// What the program only wants to know itself is looked up quietly and never opens a window.
    /// </summary>
    sealed partial class Pilot
    {
        readonly HashSet<IntPtr> shown11 = new HashSet<IntPtr>(); readonly Dictionary<string, IntPtr> offered11 = new Dictionary<string, IntPtr>();       // windows that were opened for the person to look at, and what is in them
        /// <summary>A blank in the words of a search, and a full stop after the line, are slips of the pen.</summary>
        static readonly Regex shows11 = new Regex(@"^(?:show|给他看|打开给他看)\s+[「""<]?https?://", RegexOptions.IgnoreCase), joined11 = new Regex(@"^(?<a>\S+\s+[「""<]?https?://[^\s?]+\?)(?<q>.*?)(?<b>\s*(?:(?:到|停在|->|→)\s*[「""“].*|[「“].*)?)$");
        internal static string Joined11(string l) { l = Regex.Replace(l.Trim(), "(?<=[」”\"])[。.]$", ""); var m = joined11.Match(l); return m.Success && lists11.IsMatch(Regex.Replace(m.Groups["a"].Value, @"^\S+\s+[「""<]?", "")) ? m.Groups["a"].Value + Regex.Replace(m.Groups["q"].Value.Trim(), @"\s+", "%20") + m.Groups["b"].Value : l; }
        int shut11;       // pages that were opened, found wanting and shut again
        public Func<Rectangle> Card;        // where the answer is going to stand
        static readonly Regex offers11 = new Regex(@"^(?:show|给他看|打开给他看)\s+[「""<]?(?<u>https?://[^\s「」""<>，。；、]+)[」"">]?\s*(?:到|停在|at|->|→)?\s*(?:[「""“](?<w>.{2,160}?)[」""”]\s*)?$", RegexOptions.IgnoreCase),
            lists11 = new Regex(@"^https?://(?:search\.smzdm\.com[/?]|search\.bilibili\.com[/?]|(?:cn\.|www\.)?bing\.com/(?:search|images|videos|maps|news)|www\.douban\.com/search|s\.weibo\.com[/?]|top\.baidu\.com[/?]|github\.com/(?:trending|search)|www\.zhihu\.com/search)", RegexOptions.IgnoreCase);       // lists that are made for looking through. What stands on them is not vouched for

        int vain11, starts11 = -1; static readonly Regex bank11 = new Regex(@"^https?://app\.xixi-ai\.com/tiku/", RegexOptions.IgnoreCase) /* nothing but examination problems, each whole */, kinds11 = new Regex("导数|概率|数列|圆锥曲线|椭圆|抛物线|双曲线|立体几何|解三角形|三角函数|向量|排列组合|勾股|相似三角形|二次函数|一元二次方程|不等式|复数|对数"), tube11 = new Regex(@"^https?://(?:[^/]+\.)?(?:bilibili\.com|douyin\.com|youtube\.com|youku\.com|ixigua\.com|v\.qq\.com|haokan\.baidu\.com)/", RegexOptions.IgnoreCase), engine11 = new Regex(@"^https?://(?:cn\.|www\.|m\.)?(?:bing\.com/search|baidu\.com/(?:s|baidu)\?|google\.[a-z.]+/search|sogou\.com/web|so\.com/s\?)", RegexOptions.IgnoreCase), results11 = new Regex("(?:百度|谷歌|必应|google|bing|搜狗|360)[^，。]{0,4}(?:一下|搜|查)|(?:百度|谷歌|必应|google|bing|搜狗|360)[，,\\s]*(?:搜|查)|(?:用|去|上|在|到|打开)\\s*(?:百度|谷歌|必应|google|bing|搜狗)(?!百科|网盘|文库|地图|翻译)|搜索(?:结果|页)|(?:全部|所有)的?结果|搜(?:出来|到)的?[^，。]{0,4}(?:都|哪些)", RegexOptions.IgnoreCase);       // the results of a search engine, and a wish for just those
        bool Results11() { return results11.IsMatch(wished9 + "\n" + string.Join("\n", said8)); }
        readonly HashSet<string> guessed11 = new HashSet<string>();       // addresses that stood nowhere and that nobody could read
        /// <summary>It names one certain page by a number, on a site that he has not spoken of: made up for sure when nobody can read it.</summary>
        bool Banned11(string url) { Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) && Regex.IsMatch(Uri.UnescapeDataString(u.PathAndQuery), @"\d{4,}") && Plain9(Wished9).IndexOf(u.Host.Replace("www.", ""), StringComparison.OrdinalIgnoreCase) < 0; }
        /// <summary>The words of a search in an address, with the blanks a model leaves in them.</summary>
        internal static string Spaced11(string w) { var m = Regex.Match(w, @"^(?<a>https?://[^\s?]+\?(?:\S*&)?(?:q|wd|query|keywords?|kw|word|s|search|search_query|search_text|text|key)=)(?<q>[^\s「」{}]+(?:[ \u3000]+[^\s「」{}]+)+)$", RegexOptions.IgnoreCase); return m.Success && m.Groups["q"].Value.IndexOf("://", StringComparison.Ordinal) < 0 ? m.Groups["a"].Value + Regex.Replace(m.Groups["q"].Value, @"\s+", "%20") : w; }
        /// <summary>Whether an address stands in nothing that was read or said: then it comes from memory, and is most likely made up.</summary>
        bool Guess11(string url) { Uri u; if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.PathAndQuery.Length < 2) return false; string way = u.Authority.Replace("www.", "") + Uri.UnescapeDataString(u.PathAndQuery).TrimEnd('/'); return Uri.UnescapeDataString(Known9()).IndexOf(way, StringComparison.OrdinalIgnoreCase) < 0; }
        /// <summary>One page is put in front of the person. Says what came of it, or throws a Miss with the reason why it was not opened.</summary>
        string Offer11(string line, string url, string words)
        {
            string dream = Dreamt9(url) ?? Dreamt11(url); if (dream != null) throw new Miss(dream); if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !Typed11(url)) { string safe = "https://" + url.Substring(7); Look.Page same = null; var ask = Task.Run(() => Look.At(safe, stop.Token)); try { if (ask.Wait(3000, stop.Token)) same = ask.Result; } catch (AggregateException) { } catch (OperationCanceledException) { } if (same == null || same.Text.Length < 200) throw new Miss("没有给他看：这个网站没有加密，浏览器会先拦他一道。换一条 https 的；别处都没有，就把网址写进 答：，说一句点开时浏览器会问"); url = safe; } if (engine11.IsMatch(url) && !Results11()) throw new Miss("没有给他看：那只是搜索结果，还得他自己一条条翻。从里面挑最好的一条，show 那一页自己的网址"); bool task = Finds10(wished9); if (task && told10 && ++vain11 > 2) alone11 = true; if (task && string.IsNullOrWhiteSpace(words) && !lists11.IsMatch(url)) throw new Miss("没有给他看：题在那一页的哪里，他找不到。写上题目开头那一句：show 网址 到 「题目开头那一句」"); bool unread = false; int begins = -1; string at = null, name = Regex.Replace(url, "^https?://(?:www\\.)?|/.*$", ""); if (!lists11.IsMatch(url))
            {
                var p = Vet.Had(url); if (p == null) { Say("先看一眼 " + name); p = Look.At(url, stop.Token); if (p != null) p = Vet.Had(url) ?? p; } unread = p == null && solid11.IsMatch(url); if (p == null && !unread) throw new Miss("没有给他看：这一页后台读不出来，不知道里面好不好。换一条读得出来的"); string flaw = unread ? null : p.Flaw; if (flaw != null) throw new Miss("没有给他看：" + flaw + "。换一条，或者换几个词再 search；都不行就照实说没找到好的");
                if (!unread) {
                var asked = new List<string> { wished9, meant ?? "" }; asked.AddRange(said8); lock (stocks) asked.AddRange(stocks.Select(s => Regex.Match(s.Title, "^上网搜「(.+)」").Groups[1].Value).Where(x => x.Length > 0)); if (!(task && (Kinds11().Count > 0 || bank11.IsMatch(url))) && !Vet.Speaks(p.Title + "\n" + p.Text, asked.ToArray())) throw new Miss("没有给他看：那一页讲的是「" + Yanzi.Scene.Cut(p.Title, 40) + "」，和他要的对不上。换一条");
                var kinds = task ? Kinds11() : new List<string>(); if (kinds.Count > 0 && !kinds.Any(x => Regex.IsMatch(p.Title + "\n" + p.Text, Signs11(x), RegexOptions.IgnoreCase))) throw new Miss("没有给他看：他要的是「" + string.Join("、", kinds) + "」的题，那一页不是。换一道"); if (!string.IsNullOrWhiteSpace(words)) { at = Vet.Clause(p.Text, words); if (at == null && (task || !tube11.IsMatch(url) && p.Title.IndexOf(words.Trim(), StringComparison.OrdinalIgnoreCase) < 0) /* a title stands at the top anyway, and a video has no place to stop at */) throw new Miss("没有给他看：那一页里没有「" + Yanzi.Scene.Cut(words, 40) + "」这句话。照抄那一页正文里真有的一句" + (task ? "，要是题目开头那一句" : "，或者只写 show 网址")); if (task && told10 && (tube11.IsMatch(url) || !Lesson.Posed(new[] { p.Text.Substring(p.Text.IndexOf(at, StringComparison.Ordinal)).Replace('\n', ' ').Replace('#', ' ') }.Select(x => Yanzi.Scene.Cut(x, 320))))) throw new Miss("没有给他看：「" + Yanzi.Scene.Cut(at, 30) + "」那里没有写着题目。视频、目录、标题都不算原题，换一页题目写全的"); if (task && Vet.Holes(p.Text, at)) throw new Miss("没有给他看：那一页上的公式是图片，题目读出来缺了一块，讲不准。换一道读得全的"); } if (at != null) { begins = p.Text.IndexOf(at, StringComparison.Ordinal); at = Vet.Bald(p.Text, at); } if (p.Title.Length > 0) name = p.Title; }
            }
            name = Yanzi.Scene.Cut(name, 40); string key = Key9(url); IntPtr open; if (offered11.TryGetValue(key, out open) && Native.IsWindowVisible(open)) { Windows.Raise(open); if (at != null) body.Reach11(at); screen9 = true; holds9.Clear(); return "「" + name + "」已经在他面前开着" + (at != null ? "，停在「" + Yanzi.Scene.Cut(at, 30) + "」" : ""); }
            if (offered11.Count >= 3) throw new Miss("已经给他开了 3 页，再开就乱了。别的写进 答： 里带上地址，他点一下就开"); Say("打开 " + name); Outcome o; var had = Tops10(); body.Swift11 = true; try { o = Step(new Act { Verb = "open", Target = Vet.At(url, unread ? words : at), Raw = line }); } finally { body.Swift11 = false; } screen9 = true; holds9.Clear(); if (!o.Ok) { IntPtr bad = body.Mine11; if (!o.Halted && bad != IntPtr.Zero && !had.Contains(bad) && !shown11.Contains(bad) && Body.Web(Windows.Describe(bad))) Close11(bad); /* a page that only says no is not left standing there */ throw new Miss(o.Note); } string over = Shown11(at); offered11[key] = openedIn9; opened9 = key; if (unread) at = Judged11(key, words, ref name); else if (!lists11.IsMatch(url)) { string now = Named11(openedAs9); if (now.Length > 0) name = Yanzi.Scene.Cut(now, 40); } last11 = new KeyValuePair<string, string>(url, at); starts11 = begins; from11[key] = url; Tidy11(url); Learn11(url); if (task && !lists11.IsMatch(url)) posed10 = true; /* the problem stands before him, it need not be copied out */
            return "在他面前打开了「" + name + "」" + (at != null && there11 ? "，停在「" + Yanzi.Scene.Cut(at, 30) + "」" : at != null ? "，那一句没有滚到眼前，答： 里别说停在哪一句" : unread && !string.IsNullOrWhiteSpace(words) ? "，停在开头：那一页上没找到「" + Yanzi.Scene.Cut(words, 30) + "」这句，答： 里别说停在哪一句" : "") + (over == null ? "" : "。" + over);
        }

        static string Named11(string title) { return Regex.Replace(title ?? "", @"\s+[-–—]\s+(?:Google Chrome|(?:用户配置|个人|Profile)[^-]*-\s+Microsoft.{0,3}Edge|Microsoft.{0,3}Edge|Mozilla Firefox)\s*$", "").Trim(); }
        readonly HashSet<IntPtr> looks11 = new HashSet<IntPtr>(); readonly HashSet<string> mined11 = new HashSet<string>(); readonly HashSet<Stock> learnt11 = new HashSet<Stock>();       // windows the program searched in for itself; lists that were only opened to pick from; pages that were noted without being asked for
        KeyValuePair<string, string> last11; readonly Dictionary<string, string> from11 = new Dictionary<string, string>(); string whole11;       // the page that was opened last, and the list it was picked from
        /// <summary>The page he is to see stands there. What was only opened to find it goes: the search itself, and a list it was picked from. The way back to the list stays in the answer.</summary>
        static readonly Regex lists12 = new Regex("(?:打开|看看?|给我看|逛)[^，。]{0,12}(?:有哪些|有什么|热搜|榜|列表|搜索结果)|搜出来|热搜");       // the list itself is what he wants to see
        /// <summary>A window the program searched in is one only as long as results stand in it.</summary>
        static bool Seeks11(IntPtr h) { string t = Windows.Describe(h).Title; return search10.IsMatch(t) || wall11.IsMatch(t); }
        void Tidy11(string url)
        {
            foreach (var h in looks11.Where(h => h != openedIn9 && !shown11.Contains(h)).ToList()) { if (Native.IsWindowVisible(h) && Seeks11(h)) Close11(h); looks11.Remove(h); }
            if (lists11.IsMatch(url) || lists12.IsMatch(wished9 + "\n" + string.Join("\n", said8))) return; string page = Regex.Replace(Regex.Replace(url, "^https?://(?:www\\.)?|[?#].*$", ""), "/$", ""); foreach (var s in learnt11.Where(s => s.Address != null && lists11.IsMatch(s.Address) && s.Text.IndexOf(page, StringComparison.OrdinalIgnoreCase) >= 0)) mined11.Add(Key9(s.Address)); foreach (var k in offered11.Keys.Where(k => mined11.Contains(k)).ToList()) { IntPtr h = offered11[k]; if (h == openedIn9 || !Native.IsWindowVisible(h) || !Close11(h)) continue; shown11.Remove(h); offered11.Remove(k); if (!from11.TryGetValue(k, out whole11)) whole11 = null; }
        }
        /// <summary>What stands on the page he is looking at belongs to what is known. Otherwise an answer that speaks of it would be taken for made up.</summary>
        void Learn11(string url)
        {
            try
            {
                Stock s; if (lists11.IsMatch(url)) { if (Away11()) return; s = body.Before9(16000, 70); if (s.Text.Length < 200) return; } else { lock (stocks) if (stocks.Any(x => x.Address != null && Key9(x.Address) == Key9(url))) return; var p = Vet.Had(url); if (p == null || p.Text.Length < 200) return; s = new Stock { Title = "网页「" + p.Title + "」 " + url, Text = p.Text.Length > 16000 ? p.Text.Substring(0, 16000) + "……" : p.Text, Address = url }; }
                Hold9(s, null); learnt11.Add(s);
            }
            catch (Miss) { }
        }
        /// <summary>The page that was opened for him has gone, and it was not he who shut it: it is put back before the answer speaks of it.</summary>
        void Again11()
        {
            if (last11.Key == null || Person.Struck > put11 || said8.Any(x => Regex.IsMatch(x, "关(?!于|注|键|心|系|联)")) || shown11.Count == 0 || !Shows11() || Person.Busy || shown11.Any(h => Native.IsWindowVisible(h) || Person.In(h))) return; Say("把那一页放回来"); var o = Step(new Act { Verb = "open", Target = Vet.At(last11.Key, last11.Value), Raw = "show " + last11.Key }); if (!o.Ok) return; Shown11(last11.Value); offered11[Key9(last11.Key)] = openedIn9; opened9 = Key9(last11.Key); log.Add("put back", last11.Key); Tidy11(last11.Key);
        }
        /// <summary>The lines the program itself has put under an answer. Nobody has to check them.</summary>
        static string Bare11(string text) { return string.Join("\n", text.Split('\n').Where(l => !l.StartsWith("- 看全部结果：", StringComparison.Ordinal) && !l.StartsWith("- 说明一下：网页没有打开", StringComparison.Ordinal))); }

        /// <summary>Good places that let nobody but a browser read them. Such a page is read as soon as it is open, and shut again when there is something wrong with it.</summary>
        static readonly Regex solid11 = new Regex(@"^https?://(?:[^/]+\.)?(?:baike\.baidu\.com|zhihu\.com|wikipedia\.org|douban\.com|mp\.weixin\.qq\.com|gov\.cn|edu\.cn|xinhuanet\.com|people\.com\.cn|cctv\.com|thepaper\.cn|sspai\.com|github\.com|microsoft\.com|apple\.com)(?:[/:?#]|$)", RegexOptions.IgnoreCase);
        /// <summary>Shuts a window that was opened for this errand and that he has not touched.</summary>
        bool Close11(IntPtr h) { if (!ours10.Contains(h) || Person.In(h)) return false; Native.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); return true; }
        string Judged11(string key, string words, ref string name)
        {
            if (Away11()) return null; /* he is busy with something else: nothing is read, and nothing is shut */ var page = body.Before9(16000, 0); string flaw = Vet.Flaw(page.Text); if (flaw == Vet.Empty) { Nap.Fixed(900); page = body.Before9(16000, 0); flaw = Vet.Flaw(page.Text); if (flaw == Vet.Empty) flaw = null; /* a browser that is busy says nothing yet, and that is no fault of the page */ } if (flaw != null) { IntPtr h = openedIn9; shown11.Remove(h); offered11.Remove(key); opened9 = null; shut11++; throw new Miss((Close11(h) ? "打开看了一眼就关掉了：" : "打开看了，不能算数：") + flaw + "。换一条"); }
            string title = Regex.Match(page.Title, "「(.*)」").Groups[1].Value; if (title.Length > 0) name = Yanzi.Scene.Cut(title, 40); string at = string.IsNullOrWhiteSpace(words) ? null : Vet.Clause(page.Text, words); if (at == null && !string.IsNullOrWhiteSpace(words) && body.Sees11(words)) at = words; return at != null && !Away11() && (there11 = body.Reach11(at)) ? at : null;
        }
        /// <summary>The same for a page the model has opened without a look at it first. An address the person gave themselves, a front door and a page of results are left as they are. Gives what there is to say about it; shut tells that it is gone again.</summary>
        string Opened11(string url, out bool shut)
        {
            shut = false; string over = Shown11(null); if (over != null || Vet.Had(url) != null) return over; if (Given11(url)) { if (lists11.IsMatch(url) || engine11.IsMatch(url) || !Guess11(url) || Away11()) return over; string there; try { there = body.Before9(16000, 0).Text; } catch (Miss) { return over; } if (!Vet.Gone(there)) return over; IntPtr h = openedIn9; shown11.Remove(h); opened9 = null; shut11++; shut = true; guessed11.Add(Key9(url)); return (Close11(h) ? "打开看了一眼就关掉了：" : "打开看了，不能算数：") + "那一页没有东西，网址是猜的。从搜到的结果里挑，不要再猜网址"; } string name = null; try { Judged11(Key9(url), null, ref name); return null; } catch (Miss m) { shut = true; return m.Message; }
        }

        /// <summary>An address that is not to be judged: a list to look through, a front door, a page of results, or one the person gave.</summary>
        /// <summary>The kinds of problem he asked for. What he said last counts.</summary>
        List<string> Kinds11() { foreach (var s in said8.AsEnumerable().Reverse().Concat(new[] { wished9 })) { var k = kinds11.Matches(s ?? "").Cast<Match>().Select(m => m.Value).Distinct().ToList(); if (k.Count > 0) return k; } return new List<string>(); }
        /// <summary>What a page with such a problem has on it. Few of them carry the name of their own kind.</summary>
        static string Signs11(string kind)
        {
            switch (kind)
            {
                case "导数": return "导数|求导|导函数|切线|单调|f['′]"; case "概率": return "概率|随机|骰|摸[出到球]|抽[取出到]|分布列"; case "数列": return @"数列|a_\{?n|等差|等比|前\s*n\s*项"; case "圆锥曲线": return "圆锥曲线|椭圆|双曲线|抛物线|焦点|离心率"; case "立体几何": return "立体|棱[锥柱台]|圆[锥柱台]|二面角|平面"; case "解三角形": return "三角形|内角|对边|triangle|△"; case "三角函数": return "三角函数|sin|cos|tan"; case "向量": return "向量|\\\\vec|overrightarrow"; case "排列组合": return "排列|组合|种不同|多少种|[选排]法"; case "勾股": return "勾股|直角|斜边"; case "相似三角形": return "相似|∽|\\\\sim"; case "二次函数": return "二次函数|抛物线|x\\^\\{?2|x²"; case "一元二次方程": return "二次方程|x\\^\\{?2|x²"; case "不等式": return "不等式|[<>≤≥]|\\\\[lg]e?q?\\b"; case "复数": return "复数|虚[数部]"; case "对数": return "对数|\\bln|\\\\ln|log"; default: return Regex.Escape(kind);
            }
        }
        /// <summary>Whether he has named this site himself.</summary>
        bool Typed11(string url) { Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) && (Plain9(wished9) + "\n" + string.Join("\n", said8)).IndexOf(u.Host.Replace("www.", ""), StringComparison.OrdinalIgnoreCase) >= 0; }
        bool Given11(string url) { Uri u; return lists11.IsMatch(url) || !Uri.TryCreate(url, UriKind.Absolute, out u) || u.Query.Length > 1 || u.AbsolutePath.Length < 2 || Plain9(wished9).IndexOf(u.Host.Replace("www.", ""), StringComparison.OrdinalIgnoreCase) >= 0; }
        /// <summary>What is wrong with a page that the model wants to open for him, found out before he sees it. Null when nothing is, or when it cannot be told without a browser.</summary>
        string Before11(string url)
        {
            if (Given11(url) || !Shows11()) return null; var p = Vet.Had(url); if (p == null && !solid11.IsMatch(url) && !Look.Mute(url)) { Say("先看一眼 " + Regex.Replace(url, "^https?://(?:www\\.)?|/.*$", "")); var ask = Task.Run(() => Look.At(url, stop.Token)); try { if (ask.Wait(3000, stop.Token)) p = ask.Result; } catch (AggregateException) { } catch (OperationCanceledException) { } } return p == null ? null : p.Flaw;
        }

        /// <summary>A page has just been opened for the person: it stands beside the card and not under it, nothing lies over it, and it is not cleared away at the end. Gives what could not be put right, or null.</summary>
        string Shown11(string words)
        {
            if (!Person.Busy) body.Settle11(); openedIn9 = Page11(); openedAs9 = Windows.Describe(openedIn9).Title; shown11.Add(openedIn9); looks11.Remove(openedIn9); put11 = Clock.Ms; there11 = false; if (Away11()) return null; long t = Clock.Ms; bool beside = Card != null && ours10.Contains(openedIn9) && body.Beside11(Card()); Func<bool> off = () => stop.IsCancellationRequested || turned8 || Away11(); string over = body.Uncover11(off, x => log.Add("uncovered", x)); bool there = there11 = words != null && !off() && body.Reach11(words); openedAs9 = Windows.Describe(openedIn9).Title; log.Add("shown", openedAs9, "beside", beside, "there", there || words == null, "over", over ?? "", "ms", Clock.Ms - t); return over;
        }

        long put11;       // when a page was put up last
        bool there11;       // the words were seen on the page that was opened last
        /// <summary>The window with the page that has just come up. While it was loading he may have gone back to something of his own, and that is not it; nor is the bubble in which a browser offers to translate.</summary>
        IntPtr Page11() { var h = body.Mine11; if (h != IntPtr.Zero && ours10.Contains(h) && Native.IsWindowVisible(h) && Body.Web(Windows.Describe(h))) return h; var w = body.Beneath(Windows.Describe(Native.GetForegroundWindow())); if (Body.Web(w) && ours10.Contains(w.Handle)) return w.Handle; var mine = Windows.All().FirstOrDefault(x => Body.Web(x) && ours10.Contains(x.Handle) && !shown11.Contains(x.Handle)); return mine != null ? mine.Handle : w.Handle; }
        /// <summary>He is at work himself, or something else has come to the front: hands off.</summary>
        bool Away11() { return Person.Busy || body.Beneath(Windows.Describe(Native.GetForegroundWindow())).Handle != openedIn9; }

        /// <summary>They wanted something to look at, pages were found, and none of them has been opened: that is no moment to answer. Says so, or gives null.</summary>
        bool Owes11() { return !(shown11.Count > 0 || opened9 != null && opened9 != sought11 || chalked9.Count > 0 || !Shows11() || Undo.Files().Count > 0 || Before10(wished9) || this9.IsMatch(wished9)); }
        /// <summary>The same, said before the answer is written and not after it.</summary>
        string Due11() { if (!Owes11()) return null; lock (stocks) if (!stocks.Any(s => !old11.Contains(s) && (s.Title.StartsWith("上网搜", StringComparison.Ordinal) || s.Title.StartsWith("网页「", StringComparison.Ordinal)))) return null; return "他要的是能看、能挑、能点的，找到的还没有打开给他。这一次就写两样：先一行 show 网址 到 「那一页里的一句话」（挑最好的那一页），紧接着写 " + (Drill11() ? "lesson，把这道题讲完" : "答：") + "。还差什么没读到，才先 read"; }
        string Unshown11(string whole)
        {
            if (!Owes11()) return null; bool found; lock (stocks) found = stocks.Any(s => !old11.Contains(s) && (s.Title.StartsWith("上网搜", StringComparison.Ordinal) || s.Title.StartsWith("网页「", StringComparison.Ordinal))); if (!found && shut11 == 0 && (Earlier != null || Knows11()) || Regex.IsMatch(whole, "没有?(?:找到|搜到|挑出)|找不到|搜不到")) return null; if (!found && shut11 == 0) return "他要的是能看、能挑、能点的东西，你还没有上网找，光凭记忆说的靠不住。先 search，挑最好的那一页写 show 网址 到 「那一页里的一句话」，再写 答：";
            return "他要的是能看、能挑、能点的东西，" + (shut11 > 0 ? "刚才打开的不好，已经关掉了，他面前现在什么也没有。" : "你只在后台看过，还没有给他打开。") + "挑最好的那一页写 show 网址 到 「那一页里的一句话」，再写 答：。真的没有拿得出手的，就照实说没找到好的";
        }

        /// <summary>Whether this answer rests on something: what the machine itself says, a file that was read, or something that was done for him. Then it is not told from memory, whatever the words of the wish look like.</summary>
        bool Knows11() { lock (stocks) if (stocks.Any(s => !old11.Contains(s))) return true; return past.Any(p => p.Contains(" → ") && !p.Contains(" → 没") && !p.StartsWith("想", StringComparison.Ordinal)); }

        /// <summary>What an answer recommends is looked at once more, quietly and all at the same time: a line that leads to a page which is gone, or which wants money before it says anything, is left out.</summary>
        string Doors11(string text)
        {
            if (text.IndexOf("http", StringComparison.OrdinalIgnoreCase) < 0 || !Shows11()) return text; var all = link9.Matches(text).Cast<Match>().Select(m => m.Value.TrimEnd('.', ',')).Distinct().Where(u => !Given11(u)).Take(6).ToList(); if (all.Count == 0) return text;
            var ask = all.Where(u => Vet.Had(u) == null && !solid11.IsMatch(u) && !Look.Mute(u)).Select(u => Task.Run(() => Look.At(u, stop.Token))).ToArray(); if (ask.Length > 0) { Say("看一眼推荐的几页还在不在"); try { Task.WaitAll(ask, 3000, stop.Token); } catch (AggregateException) { } catch (OperationCanceledException) { } }
            var bad = all.Where(u => { var p = Vet.Had(u); return p != null && p.Flaw != null; }).ToList(); if (bad.Count == 0) return text; log.Add("doors", string.Join("\n", bad.Select(u => u + " " + Vet.Had(u).Flaw))); var o = new List<string>(); foreach (var l in text.Split('\n')) { var b = bad.FirstOrDefault(u => l.Contains(u)); if (b == null) o.Add(l); else if (!Regex.IsMatch(l, @"^\s*(?:[-*•·]|\d{1,2}[.、)）])")) o.Add(l.Replace(b, "").TrimEnd()); } return string.Join("\n", o);
        }

        /// <summary>It says that a page is open, and none is.</summary>
        bool Claims11(string text) { return shown11.Count == 0 && opened9 == null && Shows11() && Regex.IsMatch(text, "(?<!没有?)(?<!没能)(?<!不能)打开了|(?:已经?|都)(?:给你|帮你|为你)打开") && !past.Any(p => Regex.IsMatch(p, "^(?:open|show|打开) .* → (?!没)", RegexOptions.IgnoreCase | RegexOptions.Singleline)); }

        /// <summary>What was wrong in a draft that he has never seen is no news for him.</summary>
        string Mending11(string text)
        {
            if (Earlier != null || said8.Count > 0) return text; var lines = text.Split('\n'); var kept = lines.Where((l, i) => i == 0 || !Regex.IsMatch(l, @"^\s*[-*•·]?\s*(?:刚才|之前|前面|上一稿|原来|原稿)我?(?:写|说|给|列|放)的.{0,300}(?:不对|写错|错了|有误|没有这个|改成|改为|换成|删掉|去掉)")).ToArray(); if (kept.Length < lines.Length) log.Add("mending", string.Join("\n", lines.Except(kept))); return string.Join("\n", kept);
        }

        /// <summary>The last line of an answer that recommends something: the way to everything that was found, for somebody who wants to look round themselves.</summary>
        string Rest11(string text)
        {
            if (Claims11(text)) return text.TrimEnd() + "\n- 说明一下：网页没有打开，找到的不是要付费，就是读不出来或者对不上";
            if (!Shows11() || Undo.Files().Count > 0 || Finds10(wished9) || Regex.Matches(text, @"https?://\S+").Cast<Match>().Any(m => lists11.IsMatch(m.Value)) || offered11.Keys.Any(k => lists11.IsMatch("https://" + k)) || offered11.Keys.Any(k => lists11.IsMatch("https://www." + k))) return text; if (whole11 != null) return text.TrimEnd() + "\n- 看全部结果：" + whole11; string last, his = wished9 + " " + (meant ?? "") + " " + string.Join(" ", said8.Concat(asked9.Skip(asked11).Select(a => a.Value))); lock (stocks) last = stocks.Where(s => !old11.Contains(s)).Select(s => Regex.Match(s.Title, "^上网搜「(.+)」").Groups[1].Value).Where(x => x.Length > 0).OrderByDescending(x => Look.Fits(x, his)).ThenByDescending(x => x.Length).FirstOrDefault();       /* what was looked up on the side is not what he asked for */ if (last == null) return text;
            return text.TrimEnd() + "\n- 看全部结果：" + (Regex.IsMatch(wished9, "视频") ? "https://search.bilibili.com/all?keyword=" : "https://cn.bing.com/search?q=") + Uri.EscapeDataString(last);
        }

        static readonly Regex wide11 = new Regex(@"^(?:请|麻烦|能不能|可以)?(?:你)?(?:帮我?|给我?|替我?)?(?:我)?(?:想|要|想要)?(?:找|推荐|买|挑|选|搜|来)(?:一下|找)?(?:一?[个款部副双本台件条套张首家]|一?点儿?|一?些|几[个款部本首])(?:好看|好用|好玩|好听|好吃|便宜|不错|合适|靠谱|好)?的?(?<w>[^，。！？,!?\s\d]{1,6}?)(?:看看|看一?下|吧|呗|呢|吗|给我)*[。！？!?~]*$");
        /// <summary>A wish that names a kind of thing and nothing else, so that a guess would most likely be wrong. A hint for the model, which knows better whether that matters.</summary>
        internal static string Wide11(string wish) { var m = wide11.Match((wish ?? "").Trim()); return !m.Success || m.Groups["w"].Value.IndexOf('的') >= 0 ? null : "他只说了「" + m.Groups["w"].Value.Trim() + "」，别的都没说。差了哪一样就会白找，开搜之前先写一行 ask 问那一样（只问一句，给两三个选项），他答了再搜；真的猜错也没关系就直接做，不要问"; }

        static readonly Regex muses11 = new Regex(@"(?:^|[，。！？；：\s])(?:等等|等一下|不对)[，,。！!？?…]|换个思路(?:试|想|看|[，,：:。！])|(?:这样|这么|这条路)(?:做|算)?(?:好像|似乎)?(?:不行|走不通)[，,。]|(?:我|让我)(?:再|重新|先)(?:想想|想一下|算一?[下遍]|试试|试一?[下试]|检查)|(?:好像|似乎)(?:不对|算错|错了)|算错了|重新(?:来过|算一遍|整理一下思路)|前面(?:写|算)错了?");
        /// <summary>The first line of a lesson in which somebody is still thinking it out instead of explaining it. Null when there is none.</summary>
        internal static string Muses11(IEnumerable<string> lines) { return lines.Where(l => !Regex.IsMatch(l.Trim(), "^(?:提示|答案|问|验|图)")).Select(l => new { l, m = muses11.Match(l) }).Where(x => x.m.Success).Select(x => Yanzi.Scene.Cut(x.l.Trim(), 50)).FirstOrDefault(); }
    }

    sealed partial class Body
    {
        static readonly Regex closes11 = new Regex(@"^(?:(?:点击)?(?:关闭|关掉|关上)|跳过|暂不(?:登录|需要|开启)?|先不登录|以后再说|稍后再说|下次再说|不了|不用了|close|dismiss|no,? thanks|not now|skip|maybe later|[x×✕✖╳])(?:\s*(?:广告|提示|弹窗|弹出?层|按钮|对话框|窗口|ads?|dialog|popup|modal))?$", RegexOptions.IgnoreCase);
        /// <summary>A page is being opened for the person: when the site says no it is tried once more and not twice, for there are others.</summary>
        internal bool Swift11;
        /// <summary>The window that the last opening brought up.</summary>
        internal IntPtr Mine11 { get { return ours9; } }
        /// <summary>Shuts the bubble in which a browser offers to translate the page.</summary>
        internal void Settle11() { Decline(); }
        static string Plain11(string s) { return new string((s ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray()); }

        /// <summary>
        /// Takes away what lies over the page in front: an advertisement, a box that wants somebody to sign in, a question about cookies, which is always answered with no. Such things often come a second after the page. Nothing is agreed to and nobody is signed in.
        /// Gives what is still in the way, in words for the model, or null.
        /// </summary>
        public string Uncover11(Func<bool> off, Action<string> note)
        {
            long from = Clock.Ms; int gone = 0; bool refused = false; string left = null, home = null; var tried = new List<Point>(); bool looked = false, escaped = false; while (!off() && Clock.Ms - from < (left == null ? 1500 : 7000))
            {
                var front = Beneath(Windows.Describe(Native.GetForegroundWindow())); if (!Web(front)) return null; int hands = Person.Touched; Func<bool> gone0 = () => off() || Person.Touched != hands || Beneath(Windows.Describe(Native.GetForegroundWindow())).Handle != front.Handle; /* looking takes a while, and meanwhile he may have come back */ var all = reader.Read(900, true); var page = Sheet(all, front.Handle); if (page == null) { Nap.Fixed(120); continue; } var area = Rectangle.Intersect(page.Box, new Rectangle(0, 0, eye.ScreenW, eye.ScreenH));
                if (!refused && all.Items.Any(i => (i.Name ?? "").IndexOf("cookie", StringComparison.OrdinalIgnoreCase) >= 0)) { var no = Spare(all.Items.Where(i => area.Contains(i.Center))); if (no != null) { refused = true; if (gone0()) return null; Hand.Click(no.Center, false, 1, null); eye.Settle(eye.Now(), 250, 120, 900); note("cookies: " + no.Name); continue; } }
                if (area.Width < 300 || area.Height < 200) return null; if (tried.Count == 0) home = page.Value; else if (Led11(home, page.Value)) { if (gone0()) return null; if (tried.Count >= 4) return left; Hand.Press("alt+left"); note("that led away: back again"); tried.Add(tried[tried.Count - 1]); Nap.Fixed(600); continue; } var lid = Lid.Of(Yanzi.Shot.Of(area)); if (lid == null) { if (left != null) { note("gone after " + (Clock.Ms - from) + " ms"); left = null; from = Clock.Ms - 900; gone++; if (gone > 3) return null; } Nap.Fixed(200); continue; }
                left = "上面还盖着一层东西，关不掉。答： 里跟他说一声点它的叉"; var near = lid.Box; near.Inflate(near.Width / 5 + 60, near.Height / 5 + 80); Point? at = null; string by = null; Func<Point, bool> fresh = p => tried.Count(q => Math.Abs(q.X - p.X) + Math.Abs(q.Y - p.Y) <= 14) < (Clock.Ms - from < 900 ? 1 : 2);       /* a box that is still coming in does not hear the first press */
                var named = all.Items.Where(i => !i.Disabled && area.Contains(i.Center) && near.Contains(i.Center) && i.Box.Width < lid.Box.Width && closes11.IsMatch((i.Name ?? "").Trim()) && fresh(i.Center)).OrderBy(i => i.Words).ThenBy(i => Math.Abs(i.Center.X - lid.Box.Right) + Math.Abs(i.Center.Y - lid.Box.Y)).FirstOrDefault(); if (named != null) { at = named.Center; by = "「" + named.Name.Trim() + "」"; }
                if (at == null) foreach (var c in lid.Crosses) if (fresh(c)) { at = c; by = "cross"; break; } if (at == null && !escaped) { escaped = true; if (gone0()) return null; Hand.Press("esc"); note("esc, " + lid); Nap.Fixed(350); continue; }
                if (at == null && !looked) { looked = true; var p = Spot("盖在网页上面那个弹窗的关闭按钮（叉）"); if (p != null && near.Contains(p.Value) && fresh(p.Value)) { at = p; by = "seen"; } } if (at == null || tried.Count >= 4) return left;
                if (gone0()) return null; tried.Add(at.Value); int tabs = Tabs11(all, page, front.Handle); string was = page.Value; note(by + " at " + at.Value.X + "," + at.Value.Y + ", " + lid); Hand.Click(at.Value, false, 1, null); Nap.Fixed(380);
                var then = reader.Read(900); if (gone0()) return null; var sheet = Sheet(then, front.Handle); if (sheet != null && tabs > 0 && Tabs11(then, sheet, front.Handle) > tabs && sheet.Value != was) { Hand.Press("ctrl+w"); note("that was a door: shut again"); Nap.Fixed(300); }       // it was part of the advertisement
            }
            if (left == null || off()) return null; var last = Beneath(Windows.Describe(Native.GetForegroundWindow())); var still = Web(last) ? Sheet(reader.Read(900), last.Handle) : null; return still == null || Lid.Of(Yanzi.Shot.Of(Rectangle.Intersect(still.Box, new Rectangle(0, 0, eye.ScreenW, eye.ScreenH)))) == null ? null : left;
        }

        /// <summary>The tabs of the browser itself. A page may have tabs of its own, and they come back when a box over it is closed.</summary>
        static int Tabs11(Scene s, Item page, IntPtr window) { return s.Items.Count(i => i.Kind == "标签页" && i.Window == window && !page.Box.Contains(i.Center)); }
        /// <summary>Whether a press has led to another page. A box may have an address of its own, below that of the page.</summary>
        static bool Led11(string home, string now) { Uri a, b; if (!Uri.TryCreate(home ?? "", UriKind.Absolute, out a) || !Uri.TryCreate(now ?? "", UriKind.Absolute, out b)) return false; return !a.Host.Equals(b.Host, StringComparison.OrdinalIgnoreCase) || Uri.UnescapeDataString(home).IndexOf(Uri.UnescapeDataString(b.AbsolutePath).TrimEnd('/'), StringComparison.OrdinalIgnoreCase) < 0; }

        /// <summary>Whether the page in front shows these words just now. When not, goes to where they stand.</summary>
        public bool Reach11(string words)
        {
            string want = Plain11(words); if (want.Length > 14) want = want.Substring(0, 14); if (want.Length < 2) return true; if (Sight11(want)) return true; string first = Yanzi.Scene.Cut(words, 18).TrimEnd('…'); try { Named(first, 1500, true, true); } catch (Miss) { } return Sight11(want);
        }
        public bool Sees11(string words) { string want = Plain11(words); return want.Length > 3 && Sight11(want.Substring(0, Math.Min(14, want.Length))); }
        bool Sight11(string want)
        {
            var all = reader.Read(900, true); var page = Sheet(all, all.Front.Handle); if (page == null) return false; var view = Rectangle.Intersect(page.Box, new Rectangle(0, 0, eye.ScreenW, eye.ScreenH)); return all.Items.Any(i => i != page && i.Kind != "输入框" && i.Kind != "标签页" && i.Window == all.Front.Handle && i.Box.Height > 4 && i.Box.Height < view.Height * 2 / 3 && view.Contains(i.Center) && Plain11(i.Name).Contains(want));
        }

        /// <summary>Puts a window of ours beside the card with the answer, when there is room enough for both. A page is no use under it.</summary>
        public bool Beside11(Rectangle card)
        {
            var w = Beneath(Windows.Describe(Native.GetForegroundWindow())); IntPtr h = w.Handle; if (card.IsEmpty || !Web(w)) return false; var s = Screen.FromHandle(h).WorkingArea; if (!s.IntersectsWith(card)) return false; int gap = card.Width / 36, right = s.Right - card.Right - gap, left = card.X - gap - s.X, least = card.Width * 21 / 10; if (Math.Max(right, left) < least) return false;
            var to = right >= left ? new Rectangle(card.Right + gap, s.Y, right, s.Height) : new Rectangle(s.X, s.Y, left, s.Height); if (Native.IsZoomed(h)) Native.ShowWindow(h, 9); if (!Native.SetWindowPos(h, IntPtr.Zero, to.X, to.Y, to.Width, to.Height, 0x14)) return false; if (to.Contains(Cursor.Position)) Hand.Move(new Point(right >= left ? card.Right + gap / 2 : card.X - gap / 2, s.Bottom - 8)); /* a pointer left standing on the page folds out its menus */ var before = eye.Now(); eye.Settle(before, 200, 120, 900); return true;
        }
    }
}
