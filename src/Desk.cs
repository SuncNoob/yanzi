using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Yanzi
{
    /// <summary>One thing they asked for, from the first word to the last: what was said, what has been done, what came of it.</summary>
    sealed class Job
    {
        public const string Doing = "在做", Rests = "停着", Left = "没做完", Done = "做完了", Dropped = "不做了";
        public string Wish = "", Meant, State = Doing, Text = "", Next; public List<string> Words = new List<string>(), Did = new List<string>(), Files = new List<string>(); public DateTime Begun = DateTime.Now, Last = DateTime.Now;
        [ScriptIgnore] public Pilot Pilot; [ScriptIgnore] public Ending Ending; [ScriptIgnore] public Undo.Book Book; [ScriptIgnore] public Eye Eye; [ScriptIgnore] public bool Back; [ScriptIgnore] public string Held, Passing; [ScriptIgnore] public long Passed; [ScriptIgnore] public readonly List<string> Steps = new List<string>();       // Back: it was put aside for something else and goes on by itself when that is done. Held: what they said when they took the computer
        /// <summary>What was answered in passing while this was being done, as long as it can hardly have been read.</summary>
        [ScriptIgnore] public string Aside8 { get { return Passing != null && Clock.Ms - Passed < 15000 ? Passing : null; } }
        [ScriptIgnore] public bool Open { get { return State == Rests || State == Left; } }

        static readonly Regex polite = new Regex(@"^(?:请|麻烦你?|帮我|给我|帮忙|你|先|把|再|去|来|\s)+"), aside = new Regex(@"（(?:这些?个?文件|也就是存成)[^）]*）");
        /// <summary>A few words that say which one it is.</summary>
        public string Short(int most = 12) { string s = aside.Replace(Wish, "").Replace("\n", " ").Trim(); s = Regex.Replace(s, @"[A-Za-z]:\\(?:[^\\\s，。；、]+\\)*(?<n>[^\\\s，。；、]+)\\?", "${n}"); string p = polite.Replace(s, ""); if (p.Length > 1) s = p; int cut = s.IndexOfAny("，。；！？\n".ToCharArray()); if (cut >= 4) s = s.Substring(0, cut); return s.Length <= most ? s : s.Substring(0, most) + "…"; }
        public string When(DateTime now) { var d = now - Last; return d.TotalMinutes < 1.5 ? "刚才" : d.TotalMinutes < 60 ? (int)d.TotalMinutes + " 分钟前" : d.TotalHours < 24 && Last.Date == now.Date ? "今天 " + Last.ToString("H:mm") : Last.Date == now.Date.AddDays(-1) ? "昨天 " + Last.ToString("H:mm") : Last.ToString("M月d日 H:mm"); }
        /// <summary>All there is about it, for whoever has to know more than the one line.</summary>
        public string Told() { return "他说：" + Wish + string.Concat(Words.Select(w => "\n他又说：" + w)) + (Meant == null ? "" : "\n你理解的是：" + Meant) + (Did.Count == 0 ? "" : "\n做过的：\n" + string.Join("\n", Did.Select(x => "- " + Scene.Cut(x.Replace("\n", " "), 300)))) + "\n" + (Text.Length > 0 ? "你答：" + Text : "还没有答他") + (Next == null ? "" : "\n你还建议：" + Next) + (Files.Count == 0 ? "" : "\n存下的文件：" + string.Join("、", Files)) + "\n（" + State + "）"; }
    }

    /// <summary>
    /// What lies on the desk: the last things that were asked for, what came of them and what is still open. It knows which one is meant by 继续, 换一种 or 回到刚才. It decides and remembers, and shows nothing.
    /// What is plain is decided here at once. Only when words come in while something is being done, and may be about something else, is a model asked.
    /// </summary>
    sealed class Desk
    {
        public enum Does { New, About, Also, Rest, Drop, Aside, Resume, Back, Show, Nothing }
        /// <summary>What is meant. Job: which one it is about. Words: what is left of the sentence when the part that says it is taken away.</summary>
        public sealed class Sense { public Does What; public Job Job; public string Words = ""; public override string ToString() { return What + (Job == null ? "" : " [" + Job.Short() + "]") + (Words.Length == 0 ? "" : " «" + Words + "»"); } }

        const int Most = 14; static readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; readonly string file; readonly List<Job> jobs = new List<Job>(); readonly object gate = new object();
        public Job Now { get; private set; }

        public Desk(string file)
        {
            this.file = file; if (file == null || !File.Exists(file)) return;
            try { var l = json.Deserialize<List<Job>>(File.ReadAllText(file, Encoding.UTF8)); if (l != null) jobs.AddRange(l.Where(j => j != null && !string.IsNullOrEmpty(j.Wish) && DateTime.Now - j.Last < TimeSpan.FromDays(7))); foreach (var j in jobs) { j.Begun = j.Begun.ToLocalTime(); j.Last = j.Last.ToLocalTime(); if (j.State == Job.Doing || j.State == Job.Rests) j.State = Job.Left; Body.Shelve8(j.Files, j.Last.ToUniversalTime()); } }       // the program ended in the middle of it
            catch (ArgumentException) { } catch (InvalidOperationException) { } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        void Save(bool wait = false)
        {
            if (file == null) return; string all; lock (gate) { while (jobs.Count > Most) { var old = jobs.FirstOrDefault(j => j != Now && j.State != Job.Rests); if (old == null) break; jobs.Remove(old); } all = json.Serialize(jobs.Select(j => new Job { Wish = j.Wish, Meant = j.Meant, State = j.State, Text = Scene.Cut(j.Text ?? "", 6000), Next = j.Next, Words = j.Words.ToList(), Did = j.Did.Skip(Math.Max(0, j.Did.Count - 60)).Select(x => Scene.Cut(x, 700)).ToList(), Files = j.Files.Take(30).ToList(), Begun = j.Begun, Last = j.Last }).ToList()); }
            int mine = Interlocked.Increment(ref turn); WaitCallback write = delegate { lock (paper) { if (mine < written) return; written = mine; try { File.WriteAllText(file + ".new", all, new UTF8Encoding(false)); if (File.Exists(file)) File.Replace(file + ".new", file, null); else File.Move(file + ".new", file); } catch (IOException) { } catch (UnauthorizedAccessException) { } } }; if (wait) write(null); else ThreadPool.QueueUserWorkItem(write);
        }
        int turn, written; readonly object paper = new object();
        /// <summary>Writes down how far things are, so that nothing is lost when the program ends in the middle of it.</summary>
        public void Keep(bool wait) { lock (gate) foreach (var j in jobs.Where(j => j == Now || j.State == Job.Rests)) Note(j); Save(wait); }

        // ---- what happens to them ----
        public void Start(Job j) { lock (gate) { jobs.Remove(j); jobs.Add(j); Now = j; j.State = Job.Doing; j.Back = false; j.Last = DateTime.Now; } Save(); }
        /// <summary>It is put aside. back: until what comes now is done, and then it goes on by itself.</summary>
        public void Rest(Job j, bool back) { lock (gate) { if (Now == j) Now = null; j.State = Job.Rests; j.Back = back; j.Last = DateTime.Now; Note(j); } Save(); }
        public void Drop(Job j) { lock (gate) { if (Now == j) Now = null; j.State = Job.Dropped; j.Back = false; j.Last = DateTime.Now; Note(j); } Save(); }
        public void Left(Job j) { lock (gate) { Note(j); j.Text = "他说不做了，停在半路"; } Save(); }
        public void Said(Job j, string words) { lock (gate) j.Words.Add(words); }
        public void Know(Job j, string text) { j.Text = text; Save(); }
        public void End(Job j, Ending e)
        {
            lock (gate) { if (Now == j) Now = null; Note(j); j.Ending = e; j.Text = e.Text ?? ""; j.Next = e.Next; j.Files = e.Files.ToList(); j.State = e.Ok ? Job.Done : Job.Left; j.Back = false; j.Last = DateTime.Now; foreach (var old in jobs.Where(x => x != j && x.State != Job.Rests).Reverse<Job>().Skip(4)) { if (old.Pilot != null) { Note(old); old.Pilot = null; } } } Save();       // of the older ones only the record is kept
        }
        static void Note(Job j) { if (j.Pilot == null) return; j.Did = j.Pilot.Story(); j.Meant = j.Pilot.Taken8 ?? j.Meant; }

        // ---- which there are ----
        /// <summary>The one that has been put aside for something else and is to go on now.</summary>
        public Job Waiting() { lock (gate) return Now != null ? null : jobs.LastOrDefault(j => j.State == Job.Rests && j.Back); }
        public List<Job> Resting() { lock (gate) return jobs.Where(j => j.State == Job.Rests).ToList(); }
        /// <summary>The one that 接着做 means: what rests comes first, then what was left last.</summary>
        public Job Open() { lock (gate) return jobs.LastOrDefault(j => j.State == Job.Rests) ?? jobs.LastOrDefault(j => j.State == Job.Left); }
        public Job Last() { lock (gate) return jobs.LastOrDefault(j => j != Now); }
        public List<Job> Latest(int most) { lock (gate) return jobs.Where(j => j != Now).Reverse<Job>().Take(most).ToList(); }
        /// <summary>The one to be offered without a word: it rests, or it is the last one, was not finished and is not from yesterday.</summary>
        public Job Offer() { lock (gate) { var r = jobs.LastOrDefault(j => j.State == Job.Rests); if (r != null) return r; var l = jobs.LastOrDefault(); return l != null && l.State == Job.Left && DateTime.Now - l.Last < TimeSpan.FromHours(12) ? l : null; } }

        /// <summary>The others, one line for each, for a model that has to find out what somebody means.</summary>
        public string Brief(Job but)
        {
            var l = Latest(7).Where(j => j != but).Take(5).ToList(); return l.Count == 0 ? null : string.Join("\n", l.Select(j => Number(j) + ". " + j.When(DateTime.Now) + "：" + Scene.Cut(j.Wish.Replace("\n", " "), 70) + (j.State == Job.Done ? j.Text.Length > 0 ? " → " + Scene.Cut(j.Text.Split('\n')[0], 60) : "" : "（" + j.State + "）")));
        }
        int Number(Job j) { lock (gate) return jobs.IndexOf(j) + 1; }
        public string Record(int number) { lock (gate) return number < 1 || number > jobs.Count ? null : jobs[number - 1].Told(); }

        // ---- what is meant ----
        const RegexOptions Any = RegexOptions.IgnoreCase;
        static readonly Regex yes = new Regex(@"^(?:好|好的|好吧|好嘞|好啊|行|行吧|可以|嗯+|ok|okay|要|来吧|就这么办|没问题)(?:啊|呀|哈|啦)?$", Any), filler = new Regex(@"^(?:哦+|噢|哎|诶|欸|喂|那|对|对了|是|是的|燕子|不好意思|麻烦你?|辛苦了?|谢谢你?|多谢|谢了|没事了?|没有了|没别的了?|就这样|就这些|知道了|明白了?|收到|thanks?|thank you)(?:啊|呀|哈|了|啦)?$", Any);
        static readonly Regex halt = new Regex(@"^(?:你)?(?:先)?(?:停|停下|停下来|停一下|停一停|停会儿?|先停|暂停|暂停一下|暂停会儿?|等|等下|等一下|等等|等一等|等会儿?|等一会儿?|等我一下|等我一会儿?|稍等|稍等一下|稍等会儿?|打住|别动|别动了|别点|别点了|先别动|先别弄|先别做|先别点|慢着|歇会儿?|歇一下|歇着|等着|先等着|停手|让开|让一下|stop|wait|pause|hold on|hang on)(?:先)?(?:吧|啊|呀|哈)?$", Any);
        static readonly Regex mine = new Regex(@"^(?:还是|让|换)?(?:由)?我(?:先|自己|亲自|自个儿|这边)*(?:来|弄|做|搞|操作|处理|用|动手|接手|看)+(?:一下|一会儿?|会儿|两下|下|吧|就行|就好|就可以|电脑|鼠标|键盘|用)*$", Any), myself = new Regex(@"^(?:还是|让|换)?我(?:(?:先|自己|亲自|自个儿)+(?:来|去)?|来|去)(?!说|讲|告诉|补充|问|想)\S+", Any);
        static readonly Regex go = new Regex(@"^(?:你|你就|就|请|那就?|我|这边|可以|再)*(?:(?:继续|接着|往下|接下去|继续往下|接着往下)(?:做|来|弄|干|搞|走|写|跑|执行|处理|吧|下去|啊|呀)*|(?:你来|换你|该你|轮到你|交给你|还给你|给你|你接手|你上)(?:来|了|吧|做|弄|啦)*|go on|go ahead|continue|resume|carry on|keep going)$", Any);
        static readonly Regex ready = new Regex(@"^(?:我|这边|都|已经|可以)*(?:好|弄好|搞定|完事|做好|弄完|填好|登好|登录好|登录|登上|选好|改好|处理好|用好|用完|忙完|看完|都好|可以|行|完)了(?:啊|呀|吧)?$", Any);
        static readonly Regex drop = new Regex(@"^(?:那|就|还是)?(?:算了|不用了|不用做了|不做了|别做了|不弄了|别弄了|不搞了|取消|取消吧|停掉|停止|不要了|不需要了|作罢|到此为止|放弃|别管了|cancel|forget it|never mind)(?:吧|啊|呀)?$", Any);
        static readonly Regex aside = new Regex(@"^(?:你|要不|咱们?)?先(?:帮我|给我|替我|去|来|做|办|弄|搞|处理|干|看|忙|一?下)*(?:(?:另外?|别|其他|其它)(?:外)?(?:的)?(?:一|两|几)?(?:件|个|样)?(?:的)?)(?:事情?|活儿?|任务|东西)?(?:吧)?$|^(?:这个|这件事?|它|手上的?|手头的?)*先(?:放|搁|停|不管|别管|不做|不弄|别做|别弄)(?:一放|着|下|一边|在一边|一下)*(?:这个|这件事?|它|手上的?|手头的?)*(?:吧)?$|^(?:插|打断|急)(?:一|个|下)*(?:件|个)?(?:急?事|队|下)?$|^(?:有|来了?)(?:一|个|件)*急事$", Any);
        static readonly Regex back = new Regex(@"^(?:你|再|那|就|我们|咱们?|先)*(?:回到|回去|回过头来?|转回|切回|返回|接回|继续|接着|捡起|拿起)(?:做|弄|来|搞|看|处理|到)*(?:刚才|刚刚|之前|前面|上一?[个件]|原来|先前|那|第一|最早|没做完|没弄完|停下|停着|放下)(?:做|弄|的|那|一|停|下|了|着|没做完|被打断)*(?:个|件|边)?(?<what>[^，。；！？]{0,16}?)(?:的)?(?:事情?|活儿?|任务|工作)?(?:上)?(?:去|来|吧|上去|上来)*$|^(?:刚才|之前|上一?[个件])(?:那[个件])?(?<what>)(?:的)?(?:任务|事情?|活儿?|工作)?(?:继续|接着|接着做|继续做|往下做)(?:吧)?$", Any),
            named = new Regex(@"^(?:你|再|那|就|先)*(?:回到|转回|切回|返回|接回|继续做?|接着做)(?<what>[^，。；！？]{2,16}?)(?:的|那个|那件|这个|这件)*(?:事情?|活儿?|任务|工作)(?:上)?(?:去|来|吧)*$", Any);
        static readonly Regex asks = new Regex(@"^(?:刚才|那个|那件|这个|这件|它|任务|事情?|的)*(?:现在)?(?:做|弄|搞|进行|走|干)?(?:到)(?:哪|哪儿|哪里|哪一?步|什么程度)(?:一步)?(?:了|啦)?$|^(?:进展|进度)(?:如何|怎么样|呢)?$|^(?:怎么样|好了|弄好|做好|做完|搞定|完成)(?:了)?(?:没有?|吗|没|么)$|^怎么样(?:了|啦)?$|^(?:还要|还得|还有|要)?多久(?:啊|呢)?$|^(?:在|你在)?(?:干|做|忙)(?:什么|啥|嘛)(?:呢)?$", Any);
        static readonly Regex strong = new Regex(@"刚才|刚刚(?!好)|方才|上(?:一)?[次回](?!班)|(?:上面|前面|之前)(?:那|的|说|写|找|做|存|列|给)|你(?:刚|之前|上次)|(?:其他|其它|另外|剩下|其余)(?:的)?(?:那)?几[个份张条篇家]");
        static readonly Regex bound = new Regex(@"^\s*(?:再(?:找|来|给|写|做|多|加|试|短|长|换|发|存|弄|改)|第[一二两三四五六七八九十\d]+(?:个|份|条|篇|款|家|项|种|本|部|集)|换(?:一|个|种|成)|另外?(?:一|那|几)|(?:就|都|也)?(?:用|要|选)(?:那|第)|把(?:它|那)|它|这(?:个|份|篇|张|条|些)?(?:也)?(?:不行|不对|不好|太|不是|可以|不错)|(?:写|说|弄|做|讲|改|语气|口气|再|更)[^，。]{1,5}(?:一点|一些|点|些)$)|(?:^|[，,。；\s])换(?:一)?(?:个|种)(?:$|[，,。；\s]|办法|方式|方法|做法|说法|写法|角度)"),
            light = new Regex(@"^\s*(?:再(?!见)|接着|继续|然后|还有|另外|顺便|也|那(?!个网|家|台)|把(?:它|他|她|那|这个?结果)|它们?|就(?:用|要|选|按|这)|用(?:那|这|第)|要(?:那|第)|选(?:那|第)|换(?:一|个|种|成|另)|改(?!名)|不对|不是|不行|太|为什么|怎么(?:会|是|没)|还是|都(?!市)|全部|只要|除了)|那(?:个|份|张|篇|些|几个|一[个份张])|换(?:一|个|种)[^，。]{0,4}(?:方式|办法|方法|做法|说法|写法|角度|种)|第[一二两三四五六七八九十\d]+(?:个|份|条|篇|款|家|项|种|本|部|集)|同样|照(?:着)?(?:这个|这样|上面)"),
            made = new Regex(@"(?:找到|查到|搜到|写|写好|存|存好|存下|整理|整理好|总结|总结好|列|列好|翻译|翻译好|做|做好|拟|拟好|下载|下载好|读到)的");
        static readonly Regex own = new Regex(@"[A-Za-z]:\\|https?://|\.(?:txt|csv|md|docx?|xlsx?|pptx?|pdf|png|jpe?g|zip)(?![A-Za-z])", Any), clause = new Regex(@"[，,。.；;！!？?~～\s]+|：|:(?=\s)", Any);

        /// <summary>What these words want, as far as it can be told from the words. near: the job whose answer is open in front of them.</summary>
        public Sense Of(string said, Job near)
        {
            string w = said.Trim(); var now = Now; bool h = false, m = false, o = false, r = false, d = false, a = false, y = false, f = false, b = false, q = false; int at = 0; string name = null;
            while (at < w.Length)       // the sentence is read from the left, piece by piece, for as long as the pieces only say what is to become of the job
            {
                var cut = clause.Match(w, at); if (cut.Success && cut.Index == at) { at += cut.Length; continue; } int end = cut.Success ? cut.Index : w.Length; string p = w.Substring(at, end - at);
                if (halt.IsMatch(p)) h = true; else if (mine.IsMatch(p)) m = true; else if (asks.IsMatch(p)) q = true; else if (go.IsMatch(p)) o = true; else if (yes.IsMatch(p)) y = true; else if (ready.IsMatch(p)) r = true; else if (drop.IsMatch(p)) d = true; else if (aside.IsMatch(p)) a = true; else if (filler.IsMatch(p)) f = true; else { var to = back.Match(p); string of = to.Success ? to.Groups["what"].Value.Trim() : ""; if (!to.Success) { to = named.Match(p); of = to.Groups["what"].Value.Trim(); if (to.Success && Which(of, j => j != now) == null) break; } if (!to.Success || own.IsMatch(p)) break; b = true; if (of.Length > 0) name = of; } at = end;
            }
            string rest = at >= w.Length ? "" : w.Substring(at).Trim(); bool only = rest.Length == 0; Func<Does, Job, string, Sense> s = (x, j, t) => new Sense { What = x, Job = j, Words = t };
            if (!only && !o) { var last9 = clause.Split(rest).LastOrDefault(x => x.Length > 0); if (last9 != null && last9.Length < rest.Length && go.IsMatch(last9)) { o = true; rest = rest.Substring(0, rest.LastIndexOf(last9, StringComparison.Ordinal)).TrimEnd('，', ',', '。', '；', ';', ' ', '！', '!'); } }       // 我把日期改好了，你继续
            if (now != null)
            {
                if (a) return s(Does.Aside, now, rest); if (b && only) { var to = Which(name, j => j != now && j.Open) ?? Which(name, j => j != now); return to == null ? s(Does.Show, now, "") : s(Does.Back, to, to.Open ? "" : w); }
                if (h || m) { if (only) return s(Does.Rest, now, ""); if (h && myself.IsMatch(rest)) return s(Does.Rest, now, rest); return s(Does.Also, now, w); } if (!only && at == 0 && w.Length <= 8 && !clause.IsMatch(w) && myself.IsMatch(w)) return s(Does.Rest, now, w);
                if (d) return only ? s(Does.Drop, now, "") : s(Does.Also, now, w); if (only) return s(q || o ? Does.Show : Does.Nothing, now, ""); return s(Does.Also, now, w);
            }
            var open = near != null && near.Open ? near : Open(); var last = near ?? Last(); if (b) { var to = Which(name, j => j.Open) ?? (name != null ? Which(name, j => true) : null) ?? Before() ?? last; return to == null ? s(only ? Does.Show : Does.New, null, only ? "" : w) : to.Open ? s(Does.Resume, to, rest) : s(Does.About, to, w); }
            if ((o || r && open != null || q && only) && (only || o || open != null && open.State == Job.Rests)) { if (open != null && (open.State == Job.Rests || open == last || near == null)) return q && !o && !r ? s(Does.Show, open, "") : s(Does.Resume, open, rest); if (last != null && last.Next != null && only && !q) return s(Does.About, last, last.Next); return last == null ? s(only ? Does.Show : Does.New, null, only ? "" : w) : s(q && !o ? Does.Show : Does.About, last, q && !o ? "" : w); }
            if (a) return only ? s(Does.Aside, null, "") : s(Does.New, null, rest); if (d && only) return s(Does.Drop, open != null && (open.State == Job.Rests || open == last) ? open : null, ""); if (y && last != null && DateTime.Now - last.Last < TimeSpan.FromMinutes(20)) { if (only && last.Next != null) return s(Does.About, last, last.Next); if (!only && w.Length <= 12 && !own.IsMatch(w)) return s(Does.About, last, w); }
            if ((h || m || y || f || r) && only) return s(h || m ? Does.Rest : Does.Nothing, null, ""); if (last == null) return s(Does.New, null, w); bool names = own.IsMatch(w); if (strong.IsMatch(w)) return s(Does.About, Best(w) ?? last, w); if (near != null) return s(Does.About, last, w); if (names) return s(Does.New, null, w);
            var ago = DateTime.Now - last.Last; if (w.Length <= 30 && bound.IsMatch(w) && ago < TimeSpan.FromHours(24) || w.Length <= 26 && light.IsMatch(w) && ago < TimeSpan.FromMinutes(60)) return s(Does.About, Best(w) ?? last, w); if (made.IsMatch(w)) { var of = Best(w); if (of != null && Shares(w, of) >= 2) return s(Does.About, of, w); } return s(Does.New, null, w);
        }

        /// <summary>The one before the last: that is where 回到刚才 leads when nothing is open and something else was done in between.</summary>
        Job Before() { var l = Latest(2); return l.Count < 2 ? null : l[1]; }
        Job Which(string name, Func<Job, bool> fit) { List<Job> l; lock (gate) l = jobs.Where(j => j != Now && fit(j)).ToList(); if (l.Count == 0) return null; if (name == null) return l.LastOrDefault(j => j.State == Job.Rests) ?? l[l.Count - 1]; var best = l.Select((j, i) => new { Job = j, Value = Shares(name, j) + i * 0.01 }).OrderByDescending(x => x.Value).First(); return best.Value >= 1 ? best.Job : null; }

        static readonly Regex common = new Regex(@"刚才|刚刚|方才|上一?[次回]|之前|前面|上面|那[个份张篇些几]|这[个份张篇些几]|第[一二两三四五六七八九十\d]+[个份条篇款家项种本部集]?|换[一个种成]*|一[个种下份]|不错|可以|用那个?|方式|办法|方法|做法|帮我|给我|继续|接着|回到|任务|事情|的|了|吧|你|我|把|再|就|也|都|是|在|用|要|看|做|弄|找到?|存下?");
        /// <summary>How many pairs of signs the words have in common with what a job was about.</summary>
        static double Shares(string words, Job j)
        {
            string all = (j.Wish + "\n" + j.Meant + "\n" + string.Join("\n", j.Words) + "\n" + j.Text + "\n" + string.Join("\n", j.Files)).ToLowerInvariant(); double n = 0; foreach (Match p in Regex.Matches(common.Replace(words.ToLowerInvariant(), " "), @"[a-z0-9]{2,}|[\u4e00-\u9fff]+")) { if (p.Value[0] < 0x4e00) { if (all.Contains(p.Value)) n += 2; continue; } for (int i = 0; i + 1 < p.Length; i++) if (all.Contains(p.Value.Substring(i, 2))) n++; } return n;
        }
        /// <summary>Which of the last jobs the words fit best. The last one, unless another fits clearly better.</summary>
        Job Best(string words)
        {
            var l = Latest(8).Where(j => j.State != Job.Dropped).ToList(); if (l.Count == 0) return null; double first = Shares(words, l[0]); var best = l.Skip(1).Select(j => new { Job = j, Value = Shares(words, j) }).OrderByDescending(x => x.Value).FirstOrDefault(); return best != null && best.Value >= first + 1 ? best.Job : l[0];
        }

        /// <summary>
        /// Words that came in while something was being done: 1 they are about that, 2 they are about something else that is wanted at once, 3 something else that can come afterwards.
        /// A wrong 1 costs nothing much, since whoever does the job hears all of it. So that is what is said when it is not sure.
        /// </summary>
        public static int Sorted(Brain brain, Job j, string words, int unsure)
        {
            string doing = Scene.Cut(j.Wish.Replace("\n", " "), 400) + (j.Meant == null ? "" : "\n助手的理解：" + j.Meant) + (j.Words.Count == 0 ? "" : "\n他后来补过：" + string.Join("；", j.Words.Skip(Math.Max(0, j.Words.Count - 3))));
            using (var cut = new CancellationTokenSource())
            {
                cut.CancelAfter(2500); var r = brain.Ask(brain.Fast, new[] { Brain.Turn("user", "一个助手正在电脑上替他办事。\n在办的事：" + doing + "\n\n他这时说了一句：「" + words + "」\n\n这句话属于哪一种？\n1 还是这件事：补充、更正、追加要求、换个做法、告诉一个情况、问一句，或者是顺着这件事的结果再做点什么\n2 另一件不相干的事，听口气现在就要\n3 另一件不相干的事，等这件办完再办也行\n拿不准就是 " + (unsure == 1 ? 1 : 2) + "。只回一个数字。") }, 4, null, cut.Token); var n = Regex.Match(r.Text ?? "", "[123]"); return r.Error != null || !n.Success ? unsure : int.Parse(n.Value);
            }
        }
        /// <summary>Whether the words are about what is being done, so plainly that nobody has to be asked.</summary>
        public static bool Plainly(string words, Job j) { return words.Length <= 6 || light.IsMatch(words) && !own.IsMatch(words) && words.Length < 20 || strong.IsMatch(words) || Shares(words, j) >= 2; }

        /// <summary>yanzi desk <file>: what is meant by each of these words. For checking without a model. A line is a state, a tab, and the words; behind a second tab stands what should come out.</summary>
        public static int Table(string from)
        {
            int bad = 0, all = 0; foreach (var l in File.ReadAllLines(from, Encoding.UTF8).Select(x => x.Trim('\uFEFF')).Where(x => x.Contains('\t')))
            {
                var c = l.Split('\t'); var k = new Desk(null); Func<string, string, string, string, int, Job> put = (wish, state, text, next, ago) => { var j = new Job { Wish = wish, State = state, Text = text, Next = next, Last = DateTime.Now.AddMinutes(-ago) }; k.jobs.Add(j); return j; };
                if (c[0] != "fresh") { put("在网上找五个免费的图标素材网站", Job.Done, "找到 5 个，最好用的是 Icons8\n- 第二个资源是 Flaticon\n- 第三个资源是 Iconfont", null, c[0] == "old" ? 400 : 9); if (c[0] == "two" || c[0] == "left2" || c[0] == "working2") put("把 D:\\发票 里的 PDF 按月份归类", c[0] == "two" ? Job.Done : Job.Left, "分成了 3 个月", null, 5); }
                if (c[0] == "next") put("总结 D:\\会议.docx", Job.Done, "一共定了三件事", "写成邮件发给组里", 1); if (c[0] == "left") put("把周报填进网页表单", Job.Left, "停下了", null, 1); if (c[0] == "rest") put("把周报填进网页表单", Job.Rests, "", null, 1); if (c[0].StartsWith("working", StringComparison.Ordinal)) k.Now = put("给王老师写一封请假邮件", Job.Doing, "", null, 0);
                string got = k.Of(c[1].Replace("\\n", "\n"), c.Length > 3 && c[3] == "near" || c[0] == "near" ? k.Last() : null).ToString(); bool ok = c.Length < 3 || got == c[2]; all++; if (!ok) bad++; Console.WriteLine((ok ? "ok   " : "BAD  ") + c[0] + " | " + c[1] + " → " + got + (ok ? "" : "   (should be " + c[2] + ")"));
            }
            Console.WriteLine(all + " words, " + bad + " wrong"); return bad == 0 ? 0 : 1;
        }
    }
}
