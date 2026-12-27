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

        /// <summary>One page is put in front of the person. Says what came of it, or throws a Miss with the reason why it was not opened.</summary>
        string Offer11(string line, string url, string words)
        {
            string dream = Dreamt9(url); if (dream != null) throw new Miss(dream); bool task = Finds10(wished9); if (task && string.IsNullOrWhiteSpace(words) && !lists11.IsMatch(url)) throw new Miss("没有给他看：题在那一页的哪里，他找不到。写上题目开头那一句：show 网址 到 「题目开头那一句」"); bool unread = false; string at = null, name = Regex.Replace(url, "^https?://(?:www\\.)?|/.*$", ""); if (!lists11.IsMatch(url))
            {
                var p = Vet.Had(url); if (p == null) { Say("先看一眼 " + name); p = Look.At(url, stop.Token); if (p != null) p = Vet.Had(url) ?? p; } unread = p == null && solid11.IsMatch(url); if (p == null && !unread) throw new Miss("没有给他看：这一页后台读不出来，不知道里面好不好。换一条读得出来的"); string flaw = unread ? null : p.Flaw; if (flaw != null) throw new Miss("没有给他看：" + flaw + "。换一条，或者换几个词再 search；都不行就照实说没找到好的");
                if (!unread) {
                var asked = new List<string> { wished9, meant ?? "" }; asked.AddRange(said8); lock (stocks) asked.AddRange(stocks.Select(s => Regex.Match(s.Title, "^上网搜「(.+)」").Groups[1].Value).Where(x => x.Length > 0)); if (!Vet.Speaks(p.Title + "\n" + p.Text, asked.ToArray())) throw new Miss("没有给他看：那一页讲的是「" + Yanzi.Scene.Cut(p.Title, 40) + "」，和他要的对不上。换一条");
                if (!string.IsNullOrWhiteSpace(words)) { at = Vet.Clause(p.Text, words); if (at == null) throw new Miss("没有给他看：那一页里没有「" + Yanzi.Scene.Cut(words, 40) + "」这句话。照抄那一页正文里真有的一句，或者只写 show 网址"); if (task && Vet.Holes(p.Text, at)) throw new Miss("没有给他看：那一页上的公式是图片，题目读出来缺了一块，讲不准。换一道读得全的"); } if (p.Title.Length > 0) name = p.Title; }
            }
            name = Yanzi.Scene.Cut(name, 40); string key = Key9(url); IntPtr open; if (offered11.TryGetValue(key, out open) && Native.IsWindowVisible(open)) { Windows.Raise(open); if (at != null) body.Reach11(at); screen9 = true; holds9.Clear(); return "「" + name + "」已经在他面前开着" + (at != null ? "，停在「" + Yanzi.Scene.Cut(at, 30) + "」" : ""); }
            if (offered11.Count >= 3) throw new Miss("已经给他开了 3 页，再开就乱了。别的写进 答： 里带上地址，他点一下就开"); Say("打开 " + name); var o = Step(new Act { Verb = "open", Target = Vet.At(url, unread ? words : at), Raw = line }); screen9 = true; holds9.Clear(); if (!o.Ok) throw new Miss(o.Note); string over = Shown11(at); offered11[key] = openedIn9; opened9 = key; if (unread) at = Judged11(key, words, ref name); if (task && !lists11.IsMatch(url)) posed10 = true; /* the problem stands before him, it need not be copied out */
            return "在他面前打开了「" + name + "」" + (at != null && there11 ? "，停在「" + Yanzi.Scene.Cut(at, 30) + "」" : at != null ? "，那一句没有滚到眼前，答： 里别说停在哪一句" : unread && !string.IsNullOrWhiteSpace(words) ? "，停在开头：那一页上没找到「" + Yanzi.Scene.Cut(words, 30) + "」这句，答： 里别说停在哪一句" : "") + (over == null ? "" : "。" + over);
        }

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
            shut = false; string over = Shown11(null); if (over != null || Given11(url) || Vet.Had(url) != null) return over; string name = null; try { Judged11(Key9(url), null, ref name); return null; } catch (Miss m) { shut = true; return m.Message; }
        }

        /// <summary>An address that is not to be judged: a list to look through, a front door, a page of results, or one the person gave.</summary>
        bool Given11(string url) { Uri u; return lists11.IsMatch(url) || !Uri.TryCreate(url, UriKind.Absolute, out u) || u.Query.Length > 1 || u.AbsolutePath.Length < 2 || Plain9(wished9).IndexOf(u.Host.Replace("www.", ""), StringComparison.OrdinalIgnoreCase) >= 0; }
        /// <summary>What is wrong with a page that the model wants to open for him, found out before he sees it. Null when nothing is, or when it cannot be told without a browser.</summary>
        string Before11(string url)
        {
            if (Given11(url) || !Shows11()) return null; var p = Vet.Had(url); if (p == null && !solid11.IsMatch(url) && !Look.Mute(url)) { Say("先看一眼 " + Regex.Replace(url, "^https?://(?:www\\.)?|/.*$", "")); var ask = Task.Run(() => Look.At(url, stop.Token)); try { if (ask.Wait(3000, stop.Token)) p = ask.Result; } catch (AggregateException) { } catch (OperationCanceledException) { } } return p == null ? null : p.Flaw;
        }

        /// <summary>A page has just been opened for the person: it stands beside the card and not under it, nothing lies over it, and it is not cleared away at the end. Gives what could not be put right, or null.</summary>
        string Shown11(string words)
        {
            if (!Person.Busy) body.Settle11(); openedIn9 = Page11(); openedAs9 = Windows.Describe(openedIn9).Title; shown11.Add(openedIn9); there11 = false; if (Away11()) return null; long t = Clock.Ms; bool beside = Card != null && ours10.Contains(openedIn9) && body.Beside11(Card()); Func<bool> off = () => stop.IsCancellationRequested || turned8 || Away11(); string over = body.Uncover11(off, x => log.Add("uncovered", x)); bool there = there11 = words != null && !off() && body.Reach11(words); openedAs9 = Windows.Describe(openedIn9).Title; log.Add("shown", openedAs9, "beside", beside, "there", there || words == null, "over", over ?? "", "ms", Clock.Ms - t); return over;
        }

        bool there11;       // the words were seen on the page that was opened last
        /// <summary>The window with the page that has just come up. While it was loading he may have gone back to something of his own, and that is not it; nor is the bubble in which a browser offers to translate.</summary>
        IntPtr Page11() { var h = body.Mine11; if (h != IntPtr.Zero && ours10.Contains(h) && Native.IsWindowVisible(h) && Body.Web(Windows.Describe(h))) return h; var w = body.Beneath(Windows.Describe(Native.GetForegroundWindow())); if (Body.Web(w) && ours10.Contains(w.Handle)) return w.Handle; var mine = Windows.All().FirstOrDefault(x => Body.Web(x) && ours10.Contains(x.Handle) && !shown11.Contains(x.Handle)); return mine != null ? mine.Handle : w.Handle; }
        /// <summary>He is at work himself, or something else has come to the front: hands off.</summary>
        bool Away11() { return Person.Busy || body.Beneath(Windows.Describe(Native.GetForegroundWindow())).Handle != openedIn9; }

        /// <summary>They wanted something to look at, pages were found, and none of them has been opened: that is no moment to answer. Says so, or gives null.</summary>
        string Unshown11(string whole)
        {
            if (shown11.Count > 0 || opened9 != null && opened9 != sought11 || chalked9.Count > 0 || !Shows11() || Undo.Files().Count > 0 || Before10(wished9) || this9.IsMatch(wished9)) return null; bool found; lock (stocks) found = stocks.Any(s => !old11.Contains(s) && (s.Title.StartsWith("上网搜", StringComparison.Ordinal) || s.Title.StartsWith("网页「", StringComparison.Ordinal))); if (!found && shut11 == 0 && (Earlier != null || Knows11()) || Regex.IsMatch(whole, "没有?(?:找到|搜到|挑出)|找不到|搜不到")) return null; if (!found && shut11 == 0) return "他要的是能看、能挑、能点的东西，你还没有上网找，光凭记忆说的靠不住。先 search，挑最好的那一页写 show 网址 到 「那一页里的一句话」，再写 答：";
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

        /// <summary>The last line of an answer that recommends something: the way to everything that was found, for somebody who wants to look round themselves.</summary>
        string Rest11(string text)
        {
            if (Claims11(text)) return text.TrimEnd() + "\n- 说明一下：网页没有打开，找到的不是要付费，就是读不出来或者对不上";
            if (!Shows11() || Undo.Files().Count > 0 || Finds10(wished9) || Regex.Matches(text, @"https?://\S+").Cast<Match>().Any(m => lists11.IsMatch(m.Value)) || offered11.Keys.Any(k => lists11.IsMatch("https://" + k)) || offered11.Keys.Any(k => lists11.IsMatch("https://www." + k))) return text; string last, his = wished9 + " " + (meant ?? "") + " " + string.Join(" ", said8.Concat(asked9.Skip(asked11).Select(a => a.Value))); lock (stocks) last = stocks.Where(s => !old11.Contains(s)).Select(s => Regex.Match(s.Title, "^上网搜「(.+)」").Groups[1].Value).Where(x => x.Length > 0).OrderByDescending(x => Look.Fits(x, his)).ThenByDescending(x => x.Length).FirstOrDefault();       /* what was looked up on the side is not what he asked for */ if (last == null) return text;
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
