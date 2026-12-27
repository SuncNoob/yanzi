using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Yanzi
{
    /// <summary>Showing something to the person instead of doing it for them: marks on the screen and in pictures, an explanation in steps, a game played together.</summary>
    sealed partial class Pilot
    {
        // ---- how it is done: told to the model only when the wish is of that kind ----
        static readonly Regex teaching10 = new Regex("讲[^，。]{0,8}(?<![问标主话专])题|(?:教|辅导)[我他她][^，。]{0,6}(?:题|算|数学|几何)|[这那][道个]题|[做解]题|数学|几何|方程|定理|三角形|抛物线|(?<!Excel|表格|代码)[^，。]{0,4}(?:二次|一次|三角|指数|对数)函数|(?:题|式子?|步)[^，。]{0,6}(?:不会|没看?懂|不懂|不明白)|为什么等于"), marking10 = new Regex("标注|标[一出记明]|圈[一出住起]|画[个一]?[圈框箭]|指给我|在哪[里儿]?[点按]|该点哪|点哪[里儿个]|教我(?:用|怎么|点|操作)|哪个按钮|高亮"), playing10 = new Regex("(?:陪|和|跟|同)[我他她你][^，。]{0,8}(?:玩|下(?![周午载个单面班次])|打(?![开电印算招包])[牌球游])|下[一两]?[盘局]|(?:玩|来)[一两]?[把盘局]|棋|2048|扫雷|数独|消消乐|小游戏|网页游戏|玩.{0,8}游戏|sudoku|minesweeper|tic.?tac.?toe|gomoku", RegexOptions.IgnoreCase), hands10 = new Regex("讲[^，。]{0,8}(?<![问标主话专])题|讲[^，。]{0,8}(?:定理|公式|方程|函数|几何)|(?:教|辅导)[我他她][^，。]{0,6}(?:题|算|数学|点|用)|[这那][道个]题|数学题|标注|圈[出住起]|画[个一]?[圈框箭]|指给我|该点哪|点哪[里儿个]|(?:陪|和|跟)[我他她你][^，。]{0,8}(?:玩|下(?![周午载个单面班次])|打(?![开电印算招包])[牌球游])|下[一两]?[盘局]|[玩来][一两]?[把盘局]|五子棋|井字棋|四子棋|黑白棋|2048|扫雷|数独|消消乐|小游戏|网页游戏");
        const string lessonHow10 = @"【讲题】写 lesson，不要把解答堆在 答： 里。先自己从头算一遍，再分 3 到 7 步写，每步一件事，不超过 80 个字，用他听得懂的话说清这一步为什么这样做：
lesson 求顶点
# 先看式子
抛物线是 $y = x^2 - 4x + 3$，要找最低的那一点。
图 函数 x^2-4x+3 从 -1 到 5
# 配成平方
$x^2 - 4x + 3 = (x-2)^2 - 1$
验 x=5: x^2-4x+3=(x-2)^2-1
图 点 V 2,-1；竖线 x=2
# 你来试试
问 $y = x^2 + 6x + 5$ 的顶点横坐标是多少？
提示 先看 $-\frac{b}{2a}$
答案 -3
end
- 式子都写在 $ 里，用 LaTeX。每个算出来的结果写一行 验 字母=值: 要成立的式子，程序真的去算，错了会退给你，他看不到。只写数、字母和运算，写不成算式的话不用验。
- 图 只有几何题和函数题才画，应用题、概率题不硬画。一行里用分号隔开，行首一定写 图：函数 式子 从 a 到 b；点 A 1,0；线 A B；虚线 A B；向量 A B；三角形 A B C；多边形 A B C D；圆 O 3；角 A B C 60°；直角 A B C；标 A B 5 cm；涂 A B C；竖线 x=2；横线 y=1；坐标系。垂足、中点、交点不用自己算：点 H 垂足 C A B（C 到 AB）；点 M 中点 A B；点 P 交点 A B C D。前面步骤画过的后面还在，新画的自动变红。几何题一定画图，圆心也先写 点 O 0,0，点的坐标要和题目的长度、角度对得上。
- 带字母的式子也要验：给字母代一个具体的数，验 a=2: (1+a^2+ln(a))-(2*ln(a)+3/2)=a^2-ln(a)-1/2。化简、移项、代入最值的每一步都这样验，最容易错在正负号上。
- 讲稿里不写代码。要试选项、数个数、找配对，先单独写 js，看到结果再写 lesson。「只有这个满足」这类话，别的都试过才能写。
- 题是你出的，他没见过：第 1 步标题写 题目，把原题写全，已知什么、问什么、选项都在，末尾写出处；这一步可以超过 80 个字。
- 要高考数学题：先 read https://app.xixi-ai.com/tiku ，那是最近高考真题的目录，每一题写着考什么；挑一道合他要求的，read 那一题的网页，再 show 它 到 「题目开头那一句」。目录里没有他要的年份、考试或类型，或者读不出来，就直接 search。
- 别的题要从网上找：先 search「哪年 哪张卷子 第几题 考什么 解析」这样具体的词，专讲一道题的网页才有读得全的原题；整张卷子的网页公式多半是图片，读不全，不要一张张去读。最多搜三次，找不到读得全的就自己出一道同类型的。
- 题是从网上找的：先把题解完、验完，再 show 那一页 到 「题目开头那一句」，原题就在他眼前，不用再抄；第 1 步加一行 框 「题目开头那几个字」。
- 讲稿是写好了给他看的，不许边写边想（「等等」「换个思路」「这样不行」）。没解出来就先写 想 … end 或 js 把它解完、验完，再写 lesson，只写走得通的那一条路。
- 要指着屏幕上的原题讲，在那一步写 圈 「题里的字」 或 线 「题里的字」 几个字。
- 他要的是讲懂，不是代写：最后一步出一道同类的小题问他（问、提示、答案 各一行），答案也写一行 验。他只要答案时才直接 答：。
- 他中途问为什么，程序会把他的话交给你：只针对那一处再写一个短的 lesson，一到两步，讲完自动接回原来的下一步。
"; bool told10;
        static readonly Regex alone10 = new Regex("(?:帮|替|给)我[^，。]{0,12}(?:赢|玩|下|打|扫|填|通关|过关|闯|消|拼|做完|解)|你(?:来|自己|替我)(?:玩|下|打|扫|填)|代打"), both10 = new Regex("一起|我们|咱|轮流|一人一|陪我|和我|跟我|我先|你先|我走|提示|教我");
        static readonly Regex site10 = new Regex(@"https?://\S+|[A-Za-z]:\\[^\s，。]+"), plays10 = new Regex("玩|棋|赢|输|[这一]局|[这一]盘|过关|通关|闯关|代打|填完|走一?步|轮到|游戏");
        /// <summary>Whether it is asked to play. The address of a game that is only to be photographed or read is no such wish.</summary>
        internal static bool Playing10(string w) { string rest = site10.Replace(w, " "); return playing10.IsMatch(rest) || playing10.IsMatch(w) && (plays10.IsMatch(rest) || !shot10.IsMatch(w) && !kept9.IsMatch(rest)); }
        /// <summary>To be shown, explained or played, and no other place is named: then what stands in front of him is meant.</summary>
        internal static bool Before10(string w) { return w.IndexOf("://", StringComparison.Ordinal) < 0 && Paper.Named(w).Count == 0 && (hands10.IsMatch(w) || marking10.IsMatch(w) || Regex.IsMatch(w, "这一?[页盘局屏题步]|这几[家款]|这道|这里|眼前")); }
        static readonly Regex sums10 = new Regex(@"[a-zA-Zαθ]\s*(?:\^|[²³])|(?<![A-Za-z])[xyn]\s*[=＝<>≤≥]|[=＝]\s*0(?![\d.])|\d\s*[×÷]\s*\d|概率|几分之|分数|面积|体积|周长|圆[心周]|半径|斜边|直角|夹角|函数|导数|求导|极[值限]|单调区间|积分|数列|向量|矩阵|行列式|不等式|因式|因数|倍数|质数|鸡兔|骰子|排列组合|方差|根号|平方根|立方|对数|正弦|余弦|勾股|证明题?|应用题|奥数|[初高][中一二三]|[一二三四五六]年级|小学"), wonder10 = new Regex("讲|教|解释|为什么|为啥|怎么[解算求做证来得拆]|看不懂|没懂|不懂|不会|辅导");
        /// <summary>What a mark in a lesson was to say, as a line of words. Null when it was only to point.</summary>
        static string Lost10(string sign) { var m = Regex.Match(sign ?? "", "^\\S{1,3}\\s*(?:\\d+\\s*)?[「\"](?<a>[^」\"]+)[」\"]\\s*(?<b>\\S.*)$"); return m.Success ? m.Groups["a"].Value.Trim() + "：" + m.Groups["b"].Value.Trim() : null; }
        /// <summary>Whether the whole game is to be played for the person. 「你替我下」 says so, whatever stands beside it.</summary>
        static bool Alone10(string w) { return Regex.IsMatch(w, "你(?:来|就|都)?(?:替|帮)我(?:下|玩|走|打|落子)(?!一[步手]|哪|个?几)") || alone10.IsMatch(w) && !both10.IsMatch(w); }
        /// <summary>Whether something is to be explained that is reckoned.</summary>
        static readonly Regex seeks11 = new Regex("找|搜|查|推荐|有没有|[来要][一个篇段点]"), about11 = new Regex("(?:讲|教|解释|介绍|说)[^，。；\n]{0,18}?的[^，。；\n]{0,8}?(?:文章|视频|网页|网站|资料|书|课程|公开课|纪录片|动画|电影|故事|帖子|播客|科普)(?=\\s*(?:$|[，。；、！？!?\n]|吧|呢|吗|给|来|看|，))");       // an article that explains something is to be found, not to be given by us
        static bool Teaching10(string w) { w = w ?? ""; if (seeks11.IsMatch(w)) w = about11.Replace(w, " "); return teaching10.IsMatch(w) || wonder10.IsMatch(w) && sums10.IsMatch(w); }
        /// <summary>What there is to know about teaching, marking and playing. Null for any other wish.</summary>
        string Shows10(string goal)
        {
            string w = goal + "\n" + string.Join("\n", said8); var s = new System.Text.StringBuilder(); if (Teaching10(w)) { told10 = true; if (since11 == 0) since11 = Clock.Ms; s.Append(lessonHow10); } if (marking10.IsMatch(w)) s.Append(@"【标注画面】写 mark，一行画一处，连着写就一起出现，最多 6 处，每处的话不超过 12 个字。要他照着做的，按先后编号：mark 1 圈 「文件」 先点它。要点开才看得见的，先标眼前这一步，写 等他，看到新画面再标下一步，不替他点。画完就写 答：，一两句说清看哪里；红圈会一直留到画面变了为止。画面上的红笔是你自己画的。
"); if (Playing10(w)) s.Append(@"【一起玩】先 open 他说的游戏（他已经开着的就用那一个；没说网站的，网址不许凭记忆写，先 search 「游戏名 在线 双人」这样的话，再开搜到的、不用登录就能玩的网页），看到棋盘再写：
game 五子棋
盘 [左,上,右,下] 15x15
他 颜色，我 颜色
方式 对下
end
- 会的有 井字棋、五子棋、四子棋、黑白棋、2048、扫雷、数独、消消乐、n 子连线。左,上,右,下 换成你在图上量出来的四个数（整个屏幕的 0 到 1000），只框格子，不带边上的字和按钮；带格子线的棋盘程序自己找得准，看不准位置就只写 盘 行x列。行列数照图数。颜色写图上真有的（红、蓝、黑、白、X、O），棋盘还空着、看不出就不写这一行，程序看谁落的子就知道。
- 网页两边和底下的 Discover more、推广、写着「广告」的都不点；换单人、双人、难度的按钮多半紧挨着棋盘，常是没有字的小图标（一个小人、下面写着 1，点它就变成两个人玩），写 click 它的位置。他要和你两个人下，先换好模式，棋盘上不替他落子。点过模式先写 look，看清棋盘再写 game。cookie 提示挡不着棋盘就不管它，要点只点拒绝。read 出来的字里常有没显示出来的弹窗（Game Over 之类），输没输、完没完只看图；他的那一盘还能接着玩，就不开新的。赢了网页要名字、要登记成绩的，点取消，不替他填。
- 方式：对下（他一边，你一边）、一起（两人一边，轮流走，对付网页）、提示（他走，你只在屏幕上圈出该走哪，说为什么）、代打（他说帮我赢、替我玩、玩到多少分，就是你自己玩）。他说陪他下、跟他下，又没有电脑对手，就是 对下；有电脑对手就是 一起。先手是你就加一行 先手 我；他说让着点就加 让着。
- 扫雷加一行 雷 10。数独直接用键盘填；网页自己有 1 到 9 的数字键的，加一行 键 [左,上,右,下]，框住那几个键，留着备用。
- 程序自己看棋盘、等他走完、几十毫秒就接上，不用你一步步看；要你时会告诉你为什么。他随时能自己动手，也随时能说话。
- 跑酷、跳一跳这种看见障碍就按键的，写 盯 [左,上,右,下] -> space，框住小人前面那一段路。别的游戏：你走一步写 click 「名字」、click 463,812（没有名字的地方，0 到 1000）或 key，再写 等他。
- 和陌生人对战、有奖金或排名的网络比赛不替他打，只能陪练。人机验证不做，请他自己来。
"); return s.Length == 0 ? null : s.ToString();
        }

        // ---- marks ----
        static readonly Regex marks9 = new Regex(@"^(?:mark|标注|圈出)\s+(?<w>.+)$", RegexOptions.IgnoreCase), onto9 = new Regex(@"^[「""]?(?<f>[A-Za-z]:\\[^「」""\[\]|<>*?]+?\.(?:png|jpe?g|bmp|gif|tiff?))[」""]?\s+(?<w>.+?)(?:\s*(?:->|→|=>)\s*[「""]?(?<to>[A-Za-z]:\\[^「」""|<>*?]+?\.(?:png|jpe?g|bmp))[」""]?)?$", RegexOptions.IgnoreCase),
            sign9a = new Regex(@"^(?:(?<n>\d{1,2})\s*[.、)）]?\s+)?(?<k>圈|方?框|下?划?线|箭头|点)\s*(?:「(?<t>[^「」]+)」|(?<t>e\d{1,4})(?!\w)|\[\s*(?<b>\d{1,4}(?:\s*[,，]\s*\d{1,4}){1,3})\s*\])\s*[：:，,]?\s*(?<w>.*)$");
        List<Sign> chalked9 = new List<Sign>(); readonly Dictionary<string, List<Sign>> onto = new Dictionary<string, List<Sign>>(StringComparer.OrdinalIgnoreCase); long chalkedIn9 = -1;

        /// <summary>One line of marks. Says what came of it, or throws a Miss.</summary>
        string Mark9(string w, int turn)
        {
            if (Regex.IsMatch(w.Trim(), "^(?:清|擦|clear|off)", RegexOptions.IgnoreCase)) { chalked9.Clear(); Chalk.Clear(); return "都擦掉了"; } var file = onto9.Match(w); if (file.Success) return MarkFile9(file.Groups["f"].Value, file.Groups["w"].Value.Trim(), file.Groups["to"].Success ? file.Groups["to"].Value : null);
            var s = Sign9(w, Front9()); if (chalkedIn9 != turn) { chalked9 = new List<Sign>(); chalkedIn9 = turn; } chalked9.Add(s); Chalk.Show(chalked9, new[] { Slip.Stands }); return "画好了，就在他屏幕上" + (s.Text.Length > 0 ? "，旁边写着「" + s.Text + "」" : "");
        }
        Rectangle Front9() { eye.Now(); return reader.Stage(); }

        /// <summary>What is to be drawn, and around what. The thing is looked for by its name first, then in the picture by its letters, and last by its looks.</summary>
        Sign Sign9(string line, Rectangle area, bool ask = true)
        {
            var m = sign9a.Match(line.Trim()); if (!m.Success) throw new Miss("这一行看不懂。写成 mark 圈 「画面上的字」 要说的话；圈 可以换成 框、线、箭头；没有字的地方写 [左,上,右,下]，都是 0 到 1000"); string k = m.Groups["k"].Value; var s = new Sign { Kind = k.EndsWith("框", StringComparison.Ordinal) ? "框" : k.EndsWith("线", StringComparison.Ordinal) ? "线" : k, Text = m.Groups["w"].Value.Trim().Trim('「', '」'), Asked = m.Groups["t"].Value.Trim() }; if (m.Groups["n"].Success) s.Number = int.Parse(m.Groups["n"].Value); if (s.Text.Length > 60) throw new Miss("标在画面上的话有 " + s.Text.Length + " 个字，太长，会把画面盖住。不超过 30 个字，多的写在 答： 里");
            if (m.Groups["b"].Success) { s.Box = Within9(m.Groups["b"].Value, new Rectangle(0, 0, eye.ScreenW, eye.ScreenH)); return s; } s.Box = Regex.IsMatch(s.Asked, @"^e\d{1,4}$") ? body.Whereabouts(s.Asked) : typed10.IsMatch(s.Asked + " " + s.Text) ? Typed10(s.Asked, area) : Rectangle.Empty; if (s.Box.IsEmpty) s.Box = Find9(s.Asked, area, ask); if (s.Box.IsEmpty) throw new Miss("前台画面上没有找到「" + s.Asked + "」，没有画。照抄画面上真有的字，或者写位置 [左,上,右,下]；不在眼前就先 scroll 或 open 到它"); return s;
        }
        static readonly Regex typed10 = new Regex("(?:搜索|输入|查找|填写?)的?(?:框|栏|的?地方)|文本框|搜索条"); 
        /// <summary>A box to write in is meant, not the words that somebody has written in it or that stand elsewhere as well.</summary>
        Rectangle Typed10(string what, Rectangle area)
        {
            Look9(area); var boxes = scene10.Items.Where(i => i.Window == scene10.Front.Handle && i.Kind == "输入框" && i.Box.Width > 20 && i.Box.Height > 8 && area.IntersectsWith(i.Box) && !Regex.IsMatch(i.Name, "地址|Address")).ToList(); if (boxes.Count == 0) return Rectangle.Empty; Func<string, bool> has = x => x != null && x.IndexOf(what, StringComparison.OrdinalIgnoreCase) >= 0;
            var one = boxes.FirstOrDefault(i => has(i.Name) || has(i.Value)) ?? boxes.FirstOrDefault(i => Regex.IsMatch(i.Name, "搜索|查找|search", RegexOptions.IgnoreCase)) ?? (boxes.Count == 1 ? boxes[0] : null); if (one == null) return Rectangle.Empty; var r = Rectangle.Intersect(one.Box, area); log.Add("where", what + " → " + r.X + "," + r.Y + " " + r.Width + "x" + r.Height, "by", "输入框"); return r;
        }
        static readonly Regex promises10 = new Regex("(?:再|接着|继续)[^，。]{0,4}(?:标|圈|指给)|(?:进去|点开|点了|点完|打开|点进去)[^，。]{0,3}(?:之后|以后|后)?[，,]?我?(?:再|接着|继续)(?:标|圈|指|告诉|说|教)|(?:点完|点好|点了)[^。]{0,4}(?:告诉我|跟我说|说一声)"); int follows10;
        static Rectangle Within9(string four, Rectangle of) { var n = Regex.Matches(four, @"\d{1,6}").Cast<Match>().Select(x => int.Parse(x.Value)).ToArray(); if (n.Any(x => x > 1000)) for (int i = 0; i < n.Length; i++) n[i] = (int)Math.Min(1000L, n[i] * 1000L / Math.Max(1, i % 2 == 0 ? of.Width : of.Height)); /* counted in dots, not in thousandths */ if (n.Length < 4) return new Rectangle(of.X + n[0] * of.Width / 1000 - 14, of.Y + n[n.Length - 1] * of.Height / 1000 - 14, 28, 28); return Rectangle.FromLTRB(of.X + Math.Min(n[0], n[2]) * of.Width / 1000, of.Y + Math.Min(n[1], n[3]) * of.Height / 1000, of.X + Math.Max(n[0], n[2]) * of.Width / 1000, of.Y + Math.Max(n[1], n[3]) * of.Height / 1000); }

        /// <summary>Where something stands in the window in front. Empty when it is not to be seen there.</summary>
        internal Rectangle Find9(string what, Rectangle area, bool ask = true)
        {
            long from = Clock.Ms; Func<string, string> bare = x => Regex.Replace((x ?? "").Normalize(System.Text.NormalizationForm.FormKC), @"\s+", "").ToLowerInvariant(); string want = bare(what), way = "名字"; if (want.Length == 0) return Rectangle.Empty; Look9(area); var scene = scene10; double all = (double)area.Width * area.Height; Func<Item, bool> fits = i => i.Window == scene.Front.Handle && i.Box.Width > 1 && i.Box.Height > 1 && area.IntersectsWith(i.Box) && i.Box.Width * (double)i.Box.Height < all * 0.3;
            // A page says of things that nobody sees that they are there. Where the words can be read in the picture, the picture decides.
            var named = scene.Items.Where(i => fits(i) && bare(i.Name) == want).OrderBy(i => i.Box.Width * i.Box.Height).ToList(); var read = Glance.Every(rows10, what); Func<Rectangle, Rectangle, bool> near = (a, b) => { a.Inflate(6, 6); return a.IntersectsWith(b) && Rectangle.Intersect(a, b).Width * 2 >= b.Width; }; Rectangle r = Rectangle.Empty; Func<Rectangle, double> shows = box => { box.Inflate(3, 3); string there = bare(string.Concat(rows10.SelectMany(x => x.Bits).Where(x => box.Contains(x.Value.X + x.Value.Width / 2, x.Value.Y + x.Value.Height / 2)).Select(x => x.Key))); int same = want.Distinct().Count(c => there.IndexOf(c) >= 0); return there.Length == 0 ? 0 : same == 0 ? -1 : same / (double)want.Distinct().Count(); };
            if (read.Count > 0) { way = "认字"; var boxes = scene.Items.Where(i => i.Window == scene.Front.Handle && i.Kind == "输入框").ToList(); int bar = boxes.Where(i => Regex.IsMatch(i.Name, "地址|Address")).Select(i => i.Box.Bottom + 3).DefaultIfEmpty(0).Max(); r = Glance.Where(rows10, what, x => x.Y >= bar && !boxes.Any(i => i.Box.Height < 80 && i.Box.Contains(x.X + x.Width / 2, x.Y + x.Height / 2)));       // what somebody has typed, or the address, is not the thing itself
                var it = named.FirstOrDefault(i => near(i.Box, r)); if (it != null) r = it.Box; } else if (named.Count > 0) { var best = named.OrderByDescending(i => shows(i.Box)).First(); if (shows(best.Box) >= 0) r = best.Box; }       // other words stand where it says it is: then it is hidden behind them
            if (r.IsEmpty && want.Length >= 2) { way = "名字里有"; var one = scene.Items.Where(i => fits(i) && bare(i.Name).Contains(want) && bare(i.Name).Length < want.Length * 6 + 12).OrderBy(i => bare(i.Name).Length).ThenBy(i => i.Box.Width * i.Box.Height).FirstOrDefault(); if (one != null) r = one.Box; }
            if (r.IsEmpty && ask && brain != null) { way = "看图"; var p = Spot(what); if (p != null) { var at = p.Value; var hit = scene.Items.Where(i => i.Window == scene.Front.Handle && i.Box.Contains(at) && i.Box.Width * (double)i.Box.Height < all * 0.04).OrderBy(i => i.Box.Width * i.Box.Height).FirstOrDefault(); r = hit != null ? hit.Box : new Rectangle(at.X - 26, at.Y - 18, 52, 36); } } r.Intersect(area); log.Add("where", what + " → " + (r.IsEmpty ? "没有" : r.X + "," + r.Y + " " + r.Width + "x" + r.Height), "by", way, "ms", Clock.Ms - from); return r;
        }
        /// <summary>Light on dark becomes dark on light: light letters on a coloured ground are read badly otherwise.</summary>
        static void Contrary(Bitmap b)
        {
            var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadWrite, System.Drawing.Imaging.PixelFormat.Format32bppRgb); try { var px = new int[b.Width * b.Height]; System.Runtime.InteropServices.Marshal.Copy(d.Scan0, px, 0, px.Length); for (int i = 0; i < px.Length; i++) { int p = px[i], least = 255 - Math.Min(p >> 16 & 255, Math.Min(p >> 8 & 255, p & 255)); px[i] = least << 16 | least << 8 | least; } System.Runtime.InteropServices.Marshal.Copy(px, 0, d.Scan0, px.Length); } finally { b.UnlockBits(d); }
        }
        Scene scene10; List<Glance.Row> rows10; long at10 = -100000; string of10 = "";
        /// <summary>What the window in front says of itself, and what can be read in its picture, larger than life so that small print can be read as well. Several marks in a row need it only once.</summary>
        void Look9(Rectangle area)
        {
            string of = Native.GetForegroundWindow() + " " + area + " " + Windows.Describe(Native.GetForegroundWindow()).Title; if (scene10 != null && of == of10 && Clock.Ms - at10 < 2500 && Person.Struck < at10) return; var reading = System.Threading.Tasks.Task.Run(() => reader.Read(1200, true)); rows10 = new List<Glance.Row>(); area.Intersect(new Rectangle(0, 0, eye.ScreenW, eye.ScreenH)); if (area.Width >= 8 && area.Height >= 8)
            {
                double f = Math.Min(2, 2500.0 / Math.Max(area.Width, area.Height)); byte[] file, dark; using (var b = new Bitmap(area.Width, area.Height)) using (var big = new Bitmap((int)(area.Width * f), (int)(area.Height * f)))
                {
                    using (var g = Graphics.FromImage(b)) { g.CopyFromScreen(area.Location, Point.Empty, area.Size); foreach (var own in new[] { eye.Hide, Slip.Stands }) if (!own.IsEmpty) g.FillRectangle(Brushes.White, own.X - area.X, own.Y - area.Y, own.Width, own.Height); } using (var g = Graphics.FromImage(big)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, new Rectangle(0, 0, big.Width, big.Height)); } file = Eye.Encode(big, 94); Contrary(big); dark = Eye.Encode(big, 94);
                }
                var other = System.Threading.Tasks.Task.Run(() => Glance.Rows(dark)); foreach (var r in (Glance.Rows(file) ?? new List<Glance.Row>()).Concat(other.Result ?? new List<Glance.Row>())) { var one = new Glance.Row { Text = r.Text }; foreach (var x in r.Bits) one.Bits.Add(new KeyValuePair<string, Rectangle>(x.Key, new Rectangle(area.X + (int)(x.Value.X / f), area.Y + (int)(x.Value.Y / f), Math.Max(4, (int)Math.Ceiling(x.Value.Width / f)), Math.Max(4, (int)Math.Ceiling(x.Value.Height / f))))); rows10.Add(one); }
            }
            scene10 = reading.Result; of10 = of; at10 = Clock.Ms;
        }

        /// <summary>The same into a picture file. The file he gave stays as it is; several lines for one new file are drawn together.</summary>
        string MarkFile9(string from, string w, string to)
        {
            if (!File.Exists(from)) throw new Miss("没有 " + from); if (to == null) to = Path.Combine(Path.GetDirectoryName(from), Path.GetFileNameWithoutExtension(from) + "_标注.png"); if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase)) throw new Miss("不能盖掉原图，-> 后面换一个新名字"); string own; lock (onto) own = onto.Keys.FirstOrDefault(k => k.EndsWith("|" + from, StringComparison.OrdinalIgnoreCase) && k.StartsWith(to + "|", StringComparison.OrdinalIgnoreCase)); string key = own ?? to + "|" + from; if (own == null && File.Exists(to) && !Undo.New(to)) throw new Miss("已经有 " + to + " 了，换一个名字");
            byte[] raw = File.ReadAllBytes(from); using (var b = new Bitmap(new MemoryStream(raw)))
            {
                var m = sign9a.Match(w); if (!m.Success) throw new Miss("这一行看不懂。写成 mark C:\\图\\a.png 圈 「图里的字」 要说的话 -> C:\\图\\a_标注.png；没有字的地方写 [左,上,右,下]，都是 0 到 1000"); var s = new Sign { Kind = m.Groups["k"].Value.EndsWith("框", StringComparison.Ordinal) ? "框" : m.Groups["k"].Value.EndsWith("线", StringComparison.Ordinal) ? "线" : m.Groups["k"].Value, Text = m.Groups["w"].Value.Trim().Trim('「', '」'), Asked = m.Groups["t"].Value }; if (m.Groups["n"].Success) s.Number = int.Parse(m.Groups["n"].Value); var whole = new Rectangle(0, 0, b.Width, b.Height);
                if (m.Groups["b"].Success) s.Box = Within9(m.Groups["b"].Value, whole); else { double f = Math.Min(2, 2500.0 / Math.Max(b.Width, b.Height)); using (var big = new Bitmap((int)(b.Width * f), (int)(b.Height * f))) { using (var g = Graphics.FromImage(big)) { g.Clear(Color.White); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, new Rectangle(0, 0, big.Width, big.Height)); } var file = Eye.Encode(big, 94); var r = Glance.Where(Glance.Rows(file), s.Asked); if (!r.IsEmpty) s.Box = new Rectangle((int)(r.X / f), (int)(r.Y / f), (int)Math.Ceiling(r.Width / f), (int)Math.Ceiling(r.Height / f)); else if (brain != null) { var p = brain.Find(s.Asked, file, stop.Token); if (p != null) s.Box = new Rectangle(p.Value.X * b.Width / 1000 - b.Width / 40, p.Value.Y * b.Height / 1000 - b.Width / 40, b.Width / 20, b.Width / 20); } } if (s.Box.IsEmpty) throw new Miss("图里没有找到「" + s.Asked + "」。照抄图里真有的字，或者写位置 [左,上,右,下]，都是 0 到 1000"); }
                if (s.Kind == "圈" && (s.Box.Width > b.Width * 0.55 || s.Box.Height > b.Height * 0.55)) s.Kind = "框"; var edge = new Rectangle(0, 0, b.Width, b.Height); edge.Inflate(-b.Width / 90, -b.Width / 90); if (s.Box.IntersectsWith(edge)) s.Box = Rectangle.Intersect(s.Box, edge);       // a ring around nearly everything would run off the picture
                List<Sign> l; lock (onto) { if (!onto.TryGetValue(key, out l)) onto[key] = l = new List<Sign>(); l.Add(s); } string sort = Path.GetExtension(to).ToLowerInvariant(); Directory.CreateDirectory(Path.GetDirectoryName(to)); File.WriteAllBytes(to, Chalk.Onto(b, l, sort)); Undo.Made(to); return "画进 " + to + " 了，原图没有动";
            }
        }

        // ---- an explanation in steps ----
        static readonly Regex lessons9 = new Regex(@"^(?:lesson|讲题|讲解)\s*[：:]?\s*(?<w>.*)$", RegexOptions.IgnoreCase), on9 = new Regex(@"^(?:下一步|继续|接着讲?|往下讲?|懂了|明白了?|嗯+|好的?|ok|知道了|会了|next)[。.!！~]*$", RegexOptions.IgnoreCase), back9 = new Regex("^(?:上一步|退回去?|回去|前一步|再看一遍上一步)[。.!！~]*$"), wonders9 = new Regex(@"为什么|为啥|怎么|什么意思|哪来|不懂|没懂|不会|不明白|没明白|看不懂|讲讲|解释|[?？]$|吗$|呢$"); List<Lesson.Page> rest9; readonly Dictionary<Lesson.Page, System.Threading.Tasks.Task<string>> solving11 = new Dictionary<Lesson.Page, System.Threading.Tasks.Task<string>>(); int unsaid9, faults9;

        const string unposed10 = "他没见过这道题，还没有给他看：第 1 步要把原题写全，标题写 题目，已知什么、问什么、有选项的把选项都写上，末尾写出处（哪年哪张卷子，自己出的就写自己出的）。整篇重写一遍"; bool posed10, unshown10;
        static readonly Regex finds10 = new Regex("(?:找|搜|查|挑|选|出|来|整(?!理)|弄)(?:[一二两三几]|个|些|点)?[道个套]?[^，。！？：:这那]{0,14}(?<![问标主话专课议])题(?!.{0,3}[：:])|讲(?:解|讲)?[一两几][道个][^，。！？：:这那]{0,14}(?<![问标主话专课议])题(?!.{0,3}[：:])");
        /// <summary>Whether the problem is still to be found or made up. Then he does not know it.</summary>
        internal static bool Finds10(string wish) { return finds10.IsMatch(wish ?? ""); }
        static string Reckoned10(string code, Dictionary<string, string> texts) { try { string s = Script.Run(code, texts, 3000).Trim(); return s.Length == 0 ? "什么都没有算出来" : Yanzi.Scene.Cut(s.Replace("\r", "").Replace("\n", " ⏎ "), 400); } catch (Miss x) { return "跑不了：" + Yanzi.Scene.Cut(x.Message, 120); } }

        /// <summary>A problem is being explained to him. Work on a table with marks in 数学 is no such thing.</summary>
        bool Drill11() { return told10 && wonder10.IsMatch(Wished9) && !made11.IsMatch(Wished9) && Paper.Named(Wished9).Count == 0; }
        long since11; int sums11, unheard11 /* a lesson he let lie, and how much he had said by then */; bool lesson11, alone11;       // when the search for a problem began; how often it was reckoned; whether a lesson has been given
        /// <summary>A problem has been looked for long enough: one that is made up and explained now is worth more to him than one that is found much later. Null while there is time.</summary>
        string Own11()
        {
            if (since11 == 0 || lesson11 || shown11.Count > 0 || opened9 != null && opened9 != sought11 || !Finds10(wished9) || !Shows11() || !wonder10.IsMatch(wished9) || made11.IsMatch(wished9) || Paper.Named(wished9).Count > 0 || Regex.IsMatch(wished9, @"第\s*[\d一二三四五六七八九十]+\s*[道题小]|原题|真题|(?:19|20)\d\d\s*年?") /* that very one is wanted, or many of them: one that is made up is no use */ || !alone11 && Clock.Ms - since11 - waited < 22000) return null; if (alone11) return "不要再找，也不要再 show。手上有一道类型对、题目和解法都读全了的，就不开网页了：把题一字不差抄进 lesson 第 1 步 题目 里，照它讲。一道都没有，才自己出一道同样类型、同样难度的。先写 想 … end 解完，再写 lesson，第 1 步标题写 题目，把题写全，末尾写 自己出的"; return "找了 " + (Clock.Ms - since11 - waited) / 1000 + " 秒，还没有把原题给他看。手上有一道读得全的，就马上 show 那一页 到 「题目开头那一句」，接着写 lesson；没有就不要再找，自己出一道同样类型、同样难度的：先写 想 … end 解完，再写 lesson，第 1 步标题写 题目，把题写全，末尾写 自己出的";
        }
        /// <summary>Whether a line goes looking once more although the time for that is over.</summary>
        bool Hunts11(string line) { return since11 != 0 && (alone11 || Clock.Ms - since11 - waited > 30000) && Own11() != null && line.IndexOf("app.xixi-ai.com/tiku", StringComparison.OrdinalIgnoreCase) < 0 && Regex.IsMatch(line, @"^(?:search|搜索?|(?:read|open)\s+[「""]?https?://)", RegexOptions.IgnoreCase); }

        /// <summary>The question at the end of a lesson is worked out once more by somebody who is not told the answer, while he is still reading the steps. Gives the answer that holds, null when that cannot be told, and an empty text when nobody knows.</summary>
        string Solved11(string story, string ask, string answer)
        {
            var got = Reckon11("讲过的题（只在小题提到它时才用得上）：\n" + story + "\n\n小题：" + ask); if (got == null) return null; int same = Sum.Right(got, answer); if (same == 1) return answer;
            string last = Reckon11("讲过的题（只在小题提到它时才用得上）：\n" + story + "\n\n小题：" + ask + "\n\n有两个人算过，一个得 " + answer + "，一个得 " + got + "。把两个答案都代回题目里检查：是不是满足每一个条件；问最大、最小的，有没有更大、更小的也满足（举得出例子就算有）。都不对就写你算出来的"); if (last == null) return same < 0 ? null : ""; if (Sum.Right(last, answer) == 1) return answer; return Sum.Right(last, got) == 1 ? got : same < 0 ? null : ""; /* two ways to write the same thing are no reason to drop the question */
        }
        static readonly Regex source11 = new Regex(@"(?:19|20)\d\d\s*年?[^，。；：:）)\n]{0,18}(?:卷|真题|中考|高考|联考|模拟|期[中末]|竞赛)[^，。；）)\n]{0,10}"), sent11 = new Regex(@"[，。；？！,;?!\n（）()：:]+"), row11 = new Regex(@"(?m)^\W*第\s*(?<n>\d+)\s*步\W*错\W*?「(?<a>[^「」\n]+)」\W*应该是?\W*?「(?<b>[^「」\n]+)」");
        int failed11;       // how often a lesson has gone back because a sum did not come out
        string problem11;       // the problem of the lesson that is going on
        /// <summary>Whether two texts put the same problem: the numbers are the same, and most of the words.</summary>
        static bool Same11(string old, string now)
        {
            Func<string, string> bare = x => new string(Regex.Replace(x ?? "", "[₀-₉]", m => ((char)(m.Value[0] - '₀' + '0')).ToString()).Where(char.IsLetterOrDigit).ToArray()); Func<string, List<string>> of = x => Regex.Matches(x ?? "", @"\d+(?:\.\d+)?").Cast<Match>().Select(m => m.Value).Distinct().ToList(); var had = of(old); var has = of(now); if (has.Count > 0 && has.Count(had.Contains) < has.Count * 0.8) return false; string a = bare(old), b = bare(now); if (b.Length < 4) return true; int same = 0; for (int i = 0; i + 1 < b.Length; i++) if (a.IndexOf(b.Substring(i, 2), StringComparison.OrdinalIgnoreCase) >= 0) same++; return same >= (b.Length - 1) * (has.Count >= 2 ? 0.35 : 0.6);
        }
        /// <summary>The page in front of him has another problem on it than the one that is going to be explained: it only confuses, and goes. The whole problem stands on the card.</summary>
        void Other11(Lesson.Page first)
        {
            if (shown11.Count == 0 || last11.Key == null || lists11.IsMatch(last11.Key) || !Finds10(wished9) || first.Ask != null || first.Title != "题目") return; var p = Vet.Had(last11.Key); if (p == null || starts11 < 0 || starts11 >= p.Text.Length) return; string there = Regex.Replace(p.Text.Substring(starts11, Math.Min(1500, p.Text.Length - starts11)), "[₀-₉]", m => ((char)(m.Value[0] - '₀' + '0')).ToString()); var numbers = Regex.Matches(Regex.Replace(source11.Replace(string.Join("\n", first.Words), " "), "[₀-₉]", m => ((char)(m.Value[0] - '₀' + '0')).ToString()), @"\d+(?:\.\d+)?").Cast<Match>().Select(m => m.Value).Distinct().ToList(); if (numbers.Count < 2 || numbers.Count(x => Regex.IsMatch(there, @"(?<![\d.])" + Regex.Escape(x) + @"(?![\d])")) >= numbers.Count * 0.6) return;
            log.Add("other problem", last11.Key); string his = Key9(last11.Key); foreach (var h in shown11.Where(h => Native.IsWindowVisible(h) && offered11.Any(x => x.Value == h && x.Key == his)).ToList()) if (Close11(h)) { shown11.Remove(h); foreach (var k in offered11.Where(x => x.Value == h).Select(x => x.Key).ToList()) offered11.Remove(k); } last11 = new KeyValuePair<string, string>(); opened9 = null; first.Signs.Clear();
        }
        /// <summary>An examination paper is only named as the source when the problem has been read there. Otherwise it says that it is made after it.</summary>
        void Sourced11(Lesson.Page first)
        {
            if (posed10 && shown11.Count > 0 || !Finds10(wished9)) return; int at = first.Words.FindIndex(x => source11.IsMatch(x)); if (at < 0 && (shown11.Count > 0 || first.Ask != null || first.Title != "题目" || made11.IsMatch(wished9) || Regex.IsMatch(string.Join("", first.Words), "自己出|自编|原创|改编|仿|出自|选自|来自"))) return; string named = at < 0 ? "" : source11.Match(first.Words[at]).Value; if (named.Contains("仿")) return; Func<string, string> bare = x => new string((x ?? "").Where(char.IsLetterOrDigit).ToArray()); var parts = sent11.Split(string.Join("\n", first.Words)).Select(bare).Where(x => x.Length >= 7).ToList(); bool read; lock (stocks) read = stocks.Where(s => s.Address != null || s.Title.StartsWith("上网搜", StringComparison.Ordinal)).Select(s => bare(s.Text)).Any(t => parts.Count(x => t.Contains(x)) >= 2); if (read) return; if (at < 0) { first.Words.Add("（没找到题目写全的原题，这一道是自己出的）"); return; } first.Words[at] = first.Words[at].Replace(named, "仿 " + named.Trim() + "，原卷没有核对过"); log.Add("source", named);
        }
        /// <summary>The whole lesson is worked through once more by somebody who has not written it, while he is reading the problem. What seems wrong is looked at by a third one, who believes neither. Gives what is wrong, and what belongs there.</summary>
        List<KeyValuePair<Lesson.Page, string[]>> Proofed11(Lesson.Page[] pages, List<string> doubts)
        {
            var none = new List<KeyValuePair<Lesson.Page, string[]>>(); string all = string.Join("\n", pages.Select((x, i) => "第 " + (i + 1) + " 步 " + x.Title + "：" + string.Join(" ", x.Words) + (x.Ask == null ? "" : " 小题：" + x.Ask))); Func<string, int, string> ask = (what, think) => { var r = Meter.Checking(() => brain.Ask(brain.Deep, new[] { Brain.Turn("user", new object[] { Brain.Words(what) }) }, 700, null, stop.Token, false, think)); return r.Error != null ? null : r.Text; };
            string said = ask("下面是一份马上要给学生看的数学讲稿。照题目自己从头推一遍，再一步一步对：每个等式、化简、移项、正负号、代入的值、最后的答案，有没有算错或者推错的。只挑算错、推错的；措辞、详略、讲法、小题的难易都不管；小题不用解。\n全对就只写两个字：没错\n有错，一处一行，照这个样子写，「」里只放那一小段式子，照抄讲稿的写法（连 $ 和 LaTeX 一起）：\n第 3 步 错「$x=2$」应该是「$x=-2$」\n前面错了、后面跟着错的，每一处都写。" + (doubts.Count == 0 ? "" : "\n程序验算时这几行对不上，讲稿里和它们有关的地方重点看（也可能只是这几行自己写错了）：\n" + string.Join("\n", doubts.Take(6))) + "\n\n讲稿：\n" + all, 2000); if (said == null) { if (doubts.Count > 0) throw new Miss("没有核对成"); return none; } var rows = row11.Matches(said).Cast<Match>().Where(m => { int n = int.Parse(m.Groups["n"].Value); return n >= 1 && n <= pages.Length && m.Groups["a"].Value.Trim() != m.Groups["b"].Value.Trim(); }).Take(8).ToList(); if (rows.Count == 0) return none;
            string last = ask("一份数学讲稿，有人说下面几处写错了。他可能看走了眼，讲稿也可能真错了：都不要信，自己照题目从头推一遍再判。\n每一处写一行：第 1 处 真错，或者 第 1 处 没错。只有讲稿那一处在数学上不成立，而且他改的是对的，才写 真错。\n\n讲稿：\n" + all + "\n\n" + string.Join("\n", rows.Select((m, i) => "第 " + (i + 1) + " 处：第 " + m.Groups["n"].Value + " 步里的「" + m.Groups["a"].Value + "」应该是「" + m.Groups["b"].Value + "」")), 2000); if (last == null) { if (doubts.Count > 0) throw new Miss("没有核对成"); return none; } for (int i = 0; i < rows.Count; i++) if (Regex.IsMatch(last, @"第\s*" + (i + 1) + @"\s*处\W*真错")) none.Add(new KeyValuePair<Lesson.Page, string[]>(pages[int.Parse(rows[i].Groups["n"].Value) - 1], new[] { rows[i].Groups["a"].Value.Trim(), rows[i].Groups["b"].Value.Trim() })); return none;
        }
        string Reckon11(string what)
        {
            if (brain == null) return null; var r = Meter.Checking(() => brain.Ask(brain.Deep, new[] { Brain.Turn("user", new object[] { Brain.Words("算下面这道小题。一步一步算，算完代回去检查一遍，不超过 200 个字。最后单独写一行：\n答案：（只写答案本身：一个数或一个式子，不带单位和解释）\n\n" + what) }) }, 1200, null, stop.Token, false, 900)); if (r.Error != null) return null; var m = Regex.Matches(r.Text, @"(?m)^\W*答案\s*[：:]\s*\**\s*(?<a>[^\r\n]+?)\s*\**\s*$"); return m.Count == 0 ? null : m[m.Count - 1].Groups["a"].Value.Trim(' ', '。'); /* the brackets stay: (1,+∞) is an answer */
        }

        /// <summary>Shows it page by page. Null when he has been through it, else what he said, for the model.</summary>
        string Teach9(string name, List<string> lines)
        {
            sums11 = 0; if (unheard11 == said8.Count + 1) throw new Miss("上一篇讲解他没有往下看，不要再讲。写 答：，一两句说清讲到哪了"); if (!told10 && !lines.Any(x => x.TrimStart().StartsWith("#", StringComparison.Ordinal))) { told10 = true; throw new Miss("还没有给他看：没有分步。照下面的写法整篇重写一遍\n" + lessonHow10); } List<string> rest; var codes = Lesson.Codes(lines, out rest); Lesson l = null; string odd = null; try { l = Lesson.Of(name, rest, faults9 > 0 || rest9 != null, failed11 > 0); /* in between, a drawing that leans on the one before is left out and is no reason to begin again */ } catch (Miss x) { if (codes.Count == 0) { faults9++; if (x.Message.Contains("不成立")) failed11++; throw; } odd = x.Message; }
            if (codes.Count > 0) { var texts = new Dictionary<string, string>(); lock (stocks) foreach (var s in stocks) texts[s.Name] = s.Text; throw new Miss("讲稿里夹着 " + codes.Count + " 段代码，他看不懂，还没有给他看。程序替你跑了：\n" + string.Join("\n", codes.Take(5).Select((c, i) => "  第 " + (i + 1) + " 段 → " + Reckoned10(c, texts))) + "\n整篇重写：只写给人看的话，不要有代码。你写的结论和跑出来的对不上，就以跑出来的为准，把道理重新想清楚" + (odd == null ? "" : "\n" + odd) + (rest9 != null || !Finds10(Wished9) || Lesson.Posed(rest) ? "" : "\n" + unposed10)); }
            string mused11 = Muses11(rest); if (mused11 != null && faults9 < 3) { faults9++; throw new Miss("讲稿里有你自己边想边改的话：「" + mused11 + "」，还没有给他看。先写 想 … end 或 js 把题解完、验完，再把整篇重写一遍，只写走得通的那一条路"); }
            if (!unshown10 && Own11() == null && shown11.Count == 0 && opened9 == null && Finds10(wished9) && Sees11(wished9) && Regex.IsMatch(wished9, "找|搜|查|挑|选")) { unshown10 = true; throw new Miss("他要的是找来的题，还没有给他看原题，讲稿先不放。先 show 那一页 到 「题目开头那一句」，再写 lesson；真找不到读得全的，就自己出一道，第 1 步把题写全，标题写 题目，末尾写明是自己出的"); }
            if (!posed10 && rest9 == null /* the rest of a lesson that began with it */ && Finds10(Wished9) && !Lesson.Posed(rest)) { posed10 = true; throw new Miss(unposed10); } if (l.Sums && l.Held == 0 && l.Doubts.Count == 0 && unsaid9++ < 1) throw new Miss("讲稿里有算式，却一处都没有验过" + (l.Unread.Count > 0 ? "（" + l.Unread[0] + "）" : "") + "。每个结果加一行 验 x=3: 2x+1=7（冒号前写字母的值，后面写要成立的式子），程序替你算，对了才给他看。整篇重写一遍"); int first = 0; if (rest9 != null && l.Pages[0].Title == "题目" && l.Pages[0].Ask == null && problem11 != null) { if (!Same11(problem11, string.Join("\n", l.Pages.TakeWhile(x => x.Title == "题目" && x.Ask == null).SelectMany(x => x.Words)))) rest9 = null; /* another problem: what was left of the old lesson does not belong to it */ else while (l.Pages.Count > 1 && l.Pages[0].Title == "题目" && l.Pages[0].Ask == null && !l.Pages[0].New) l.Pages.RemoveAt(0); /* he has read the problem already */ } bool more11 = rest9 != null; if (rest9 != null) { if (!l.Pages.Any(x => x.Ask != null) || !rest9.Any(x => x.Ask != null)) l.Pages.AddRange(rest9); /* it has gone on to the end itself: the same steps are not shown twice */ rest9 = null; }
            faults9 = 0; failed11 = 0; lesson11 = true; string story11 = Yanzi.Scene.Cut(string.Join("\n", l.Pages.Where(x => x.Ask == null).SelectMany(x => x.Words)), 1500); foreach (var x in l.Pages.Where(x => x.Ask != null && !solving11.ContainsKey(x) && !(x.Figure.Any && Regex.IsMatch(x.Ask, "图")))) { string a = string.Join("\n", x.Words.Concat(new[] { x.Ask })), b = x.Answer; solving11[x] = System.Threading.Tasks.Task.Run(() => Solved11(story11, a, b)); } if (!more11) { Other11(l.Pages[0]); Sourced11(l.Pages[0]); var told = Vet.Had(last11.Key); problem11 = l.Pages[0].Title == "题目" && l.Pages[0].Ask == null ? string.Join("\n", l.Pages.TakeWhile(x => x.Title == "题目" && x.Ask == null).SelectMany(x => x.Words)) : shown11.Count > 0 && told != null && starts11 >= 0 && starts11 < told.Text.Length ? Yanzi.Scene.Cut(told.Text.Substring(starts11), 600) : null; } var pages11 = l.Pages.ToArray(); var proof11 = brain == null ? null : System.Threading.Tasks.Task.Run(() => Proofed11(pages11, l.Doubts)); bool paused11 = false; foreach (var x in l.Unread) log.Add("unread", x); foreach (var x in l.Doubts) log.Add("doubt", x); log.Add("lesson", l.Name, "pages", l.Pages.Count, "held", l.Held); int k = first, wrong = 0; string lead = null; bool through11 = false; Func<bool> late11 = () => { var t = proof11; if (t == null) return false; if (!t.IsCompleted) Say("核对讲稿"); try { t.Wait(10000, stop.Token); } catch (AggregateException) { } catch (OperationCanceledException) { } return through11 = t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && t.Result.Count > 0; }; /* he is through, and only now it is known that something was wrong: he is taken back to it */ while (true)
            {
                if (proof11 != null && (k > 0 || l.Pages.Count == 1) && (proof11.IsCompleted || !paused11))
                {
                    var t = proof11; long from = Clock.Ms; if (!t.IsCompleted) Say("核对讲稿"); int patience = l.Doubts.Count > 0 && !paused11 ? 25000 : 10000; paused11 = true; List<KeyValuePair<Lesson.Page, string[]>> bad = null; try { if (t.Wait(patience, stop.Token)) { proof11 = null; bad = t.Result; } } catch (AggregateException) { } catch (OperationCanceledException) { } if (t.IsCompleted) proof11 = null; log.Add("proofed", bad == null ? "?" : bad.Count.ToString(), "ms", Clock.Ms - from); string left = null;
                    foreach (var x in bad ?? new List<KeyValuePair<Lesson.Page, string[]>>()) { int at = x.Key.Words.FindIndex(y => y.Contains(x.Value[0])); log.Add("mended", x.Value[0], "to", x.Value[1], "found", at >= 0); if (at >= 0) { x.Key.Words[at] = x.Key.Words[at].Replace(x.Value[0], x.Value[1]); int seen = l.Pages.IndexOf(x.Key); if (seen >= 0 && (seen < k || seen == k && through11)) { k = seen; lead = "刚才这里写错了一处，改过来了"; } } else if (x.Key.Title.Contains(x.Value[0]) || (x.Key.Hint ?? "").Contains(x.Value[0])) { x.Key.Title = x.Key.Title.Replace(x.Value[0], x.Value[1]); x.Key.Hint = (x.Key.Hint ?? "").Replace(x.Value[0], x.Value[1]); } else if (!x.Key.Words.Any(y => y.Contains(x.Value[1]))) left = (left == null ? "" : left + "；") + "「" + x.Value[0] + "」应该是「" + x.Value[1] + "」"; }
                    if (left != null) { Chalk.Clear(); return "他看完了第 " + k + " 步，核对时发现后面有写错的：" + left + "。从第 " + (k + 1) + " 步起重写一篇 lesson，前面的不要重复，改对了接着往下讲，最后还是出一道小题"; }
                    if (through11 && lead == null) { Chalk.Clear(); return null; } through11 = false; if (t.IsFaulted && l.Doubts.Count > 0 && lead == null) lead = "有几处没核对成，看的时候自己也算一遍";
                }
                var p = l.Pages[k]; System.Threading.Tasks.Task<string> solved; if (solving11.TryGetValue(p, out solved) && solved != null && k > 0)
                {
                    solving11[p] = null; /* once is enough */ if (!solved.IsCompleted) Say("核对小题的答案"); string right = null; long from = Clock.Ms; try { if (solved.Wait(12000, stop.Token)) right = solved.Result; } catch (AggregateException) { } catch (OperationCanceledException) { } log.Add("solved", p.Ask, "said", p.Answer, "is", right ?? "?", "ms", Clock.Ms - from); if (right != null && right.Length > 0 && right != p.Answer) { p.Answer = right; p.Hint = ""; /* the hint led to the wrong one */ }
                    if (right == "" && l.Pages.Count > 1) { l.Pages.RemoveAt(k); if (k >= l.Pages.Count) { k = l.Pages.Count - 1; if (late11()) continue; Chalk.Clear(); return null; } continue; /* a question nobody can answer for certain is not asked */ }
                }
                bool last = k == l.Pages.Count - 1, asks = p.Ask != null; if (p.Signs.Count > 0) { var signs = new List<Sign>(); var lost = new List<string>(); foreach (var s in p.Signs) try { signs.Add(Sign9(s, Front9(), false)); } catch (Miss x) { log.Add("miss", x.Message); var says = Lost10(s); if (says != null && !p.Words.Contains(says)) lost.Add(says); } p.Words.InsertRange(0, lost); /* there is nothing on the screen to point at: what was to stand there is said on the page instead */ if (signs.Count > 0) Chalk.Show(signs, new[] { Slip.Stands }); else Chalk.Clear(); } else Chalk.Clear();
                var choices = asks ? (p.Hint.Length > 0 && wrong == 0 && (lead == null || !lead.StartsWith("提示", StringComparison.Ordinal)) ? new[] { "给点提示", "看答案" } : new[] { "看答案" }) : (last ? new[] { "懂了", "没懂", "出一道类似的" } : new[] { "下一步", "没懂" }).Concat(k > 0 && !last ? new[] { "上一步" } : new string[0]).ToArray();
                string text = p.Title + (l.Pages.Count > 1 ? "　" + (k + 1) + "/" + l.Pages.Count : "") + (lead == null ? "" : "\n" + lead) + (p.Words.Count > 0 ? "\n" + string.Join("\n", p.Words) : "") + (asks ? "\n" + p.Ask : ""); var page = p; bool goes = false; Func<string, bool> on = said => { said = Meant9(said, choices); if (asks) return goes = !(last && (said == "看答案" ? false : Sum.Right(said, page.Answer) == 1)) && (said == "给点提示" || said == "看答案" || Sum.Right(said, page.Answer) >= 0 || on9.IsMatch(said) || back9.IsMatch(said)); return goes = !last && on9.IsMatch(said) || back9.IsMatch(said) && l.Pages.Count > 1; };
                string got = Ask9(new Query { Text = text, Choices = choices, Soft = asks, Hint = asks ? "写你的答案" : "哪里没懂，直接问", Draw = p.Pictured ? (Func<int, float, Bitmap>)((w, z) => page.Figure.Draw(w, z, page.At)) : null, Keep = on }); if (got == null) { Chalk.Clear(); if (turned8 || stop.IsCancellationRequested) return "讲到第 " + (k + 1) + " 步停下了"; rest9 = l.Pages.Skip(k).ToList(); unheard11 = said8.Count + 1; return "讲到" + l.Told(k) + "，他没有往下看。不要再讲，写 答：，一两句说清讲到哪了"; }
                got = got.Trim(); if (asks && solving11.TryGetValue(p, out solved) && solved != null) { /* the question came first of all: what is right is known by the time he has answered */ solving11[p] = null; if (!solved.IsCompleted) Say("核对小题的答案"); string right = null; try { if (solved.Wait(12000, stop.Token)) right = solved.Result; } catch (AggregateException) { } catch (OperationCanceledException) { } log.Add("solved", p.Ask, "said", p.Answer, "is", right ?? "?"); if (right == "") { rest9 = null; Chalk.Clear(); return "他答：「" + got + "」。这道小题的答案没有核对出来，不要照原来的答案判：自己重新算准，再写 1 到 3 步 lesson 讲给他"; } if (right != null && right != p.Answer) { p.Answer = right; p.Hint = ""; } } string was = lead; lead = null; if (back9.IsMatch(got)) { k = Math.Max(0, k - 1); wrong = 0; continue; } if (asks)
                {
                    if (got == "给点提示") { lead = p.Hint.Length > 0 ? "提示：" + p.Hint : "原来的提示不对，拿掉了。先自己试试"; continue; } int ok = got == "看答案" || on9.IsMatch(got) ? 0 : Sum.Right(got, p.Answer); if (got == "看答案" || on9.IsMatch(got)) { lead = "答案是 " + p.Answer; wrong = 0; if (last) { p = new Lesson.Page { Title = "答案", Figure = p.Figure, At = p.At, Words = new List<string> { p.Answer } }; l.Pages.Add(p); lead = null; } k++; continue; }
                    if (ok == 1) { wrong = 0; if (last) { if (late11()) continue; Chalk.Clear(); return null; } lead = "对了，就是 " + p.Answer; k++; continue; } if (ok == 0 && !wonders9.IsMatch(got)) { if (++wrong < 2) { lead = "「" + got + "」不对，再想想" + (p.Hint.Length > 0 ? "。提示：" + p.Hint : ""); continue; } wrong = 0; lead = "还是不对，答案是 " + p.Answer; if (last) { l.Pages.Add(new Lesson.Page { Title = "看看答案", Figure = p.Figure, At = p.At, Words = new List<string>() }); } k++; continue; }
                    rest9 = l.Pages.Skip(k + 1).ToList(); Chalk.Clear(); return "讲到" + l.Told(k) + "，他答：「" + got + "」。是答案就判断对不对，是问题就讲明白。只写讲这一处的 lesson，1 到 3 步，后面的 " + rest9.Count + " 步程序会接着讲，不要重写";
                }
                if (on9.IsMatch(got)) { if (last) { if (late11()) continue; Chalk.Clear(); return null; } k++; continue; } if (got == "出一道类似的" && late11()) continue; Chalk.Clear(); if (got == "出一道类似的") return "这道讲完了，他要一道类似的自己做。写一篇新的 lesson：第一步就用 问 把新题给他（配 答案 和 提示），后面几步讲这道新题怎么做";
                rest9 = l.Pages.Skip(k + 1).ToList(); return "讲到" + l.Told(k) + "，他说：「" + got + "」。换一个更浅的讲法，从他卡住的地方讲起，能举具体的数就举。只写讲这一处的 lesson，1 到 3 步" + (rest9.Count > 0 ? "，后面的 " + rest9.Count + " 步程序会接着讲，不要重写" : "");
            }
        }

        // ---- games ----
        static readonly Regex games9 = new Regex(@"^(?:game|下棋|玩)\s*[：:]?\s+(?<w>\S.*)$", RegexOptions.IgnoreCase), watch9 = new Regex(@"^盯\s*\[\s*(?<b>\d{1,4}(?:\s*[,，]\s*\d{1,4}){3})\s*\]\s*(?:(?<l>\d{2,4})\s*(?:毫秒|ms)?)?\s*(?:->|→|=>|按)\s*(?<k>[A-Za-z]+)\s*$");
        /// <summary>Plays until the game is over, or until the model or the person is wanted.</summary>
        string Game9(string name, List<string> lines, out string over)
        {
            if (!Playing10(Wished9) && !plays10.IsMatch(site10.Replace(Wished9, " "))) throw new Miss("他没有要你玩，没有开局。他要的做完了就写 答：");
            var g = Game.Of(name, lines, new Rectangle(0, 0, eye.ScreenW, eye.ScreenH)); if (g.Way == "一起" && Alone10(Wished9)) g.Way = "代打"; g.Aim = Game.Aimed(Wished9); g.Off = () => stop.IsCancellationRequested || turned8; g.Say = w => Say(w); g.Note = (a, b) => log.Add(a, b); g.Reads = Numbers9; long from = Clock.Ms; screen9 = true; try { return g.Play(out over); } finally { Meter.Add('p', from, Clock.Ms); waited += Clock.Ms - from; }
        }
        /// <summary>Numbers whose shape the program does not know are read once by a model.</summary>
        int[] Numbers9(Rectangle box, int rows, int cols)
        {
            if (brain == null) return null; byte[] file; using (var b = new Bitmap(box.Width, box.Height)) { using (var g = Graphics.FromImage(b)) g.CopyFromScreen(box.Location, Point.Empty, box.Size); file = Eye.Encode(b, 92); } var r = brain.Quick("你照着图抄数字，一个都不能错。", "图是一个 " + rows + " 行 " + cols + " 列的数字棋盘。一行一行抄下每格里的数，空格写 0，数之间用逗号。只写这 " + rows + " 行，不要写别的。", null, file, 300, null, stop.Token); if (r == null || r.Error != null) return null; var n = Regex.Matches(r.Text ?? "", @"\d+").Cast<Match>().Select(x => x.Value.Length > 7 ? -1 : int.Parse(x.Value)).ToArray(); log.Add("numbers", r.Text ?? ""); return n.Length == rows * cols ? n : null;
        }
        string Reflex9(Match m, out int hits) { var box = Within9(m.Groups["b"].Value, new Rectangle(0, 0, eye.ScreenW, eye.ScreenH)); int lead = m.Groups["l"].Success ? int.Parse(m.Groups["l"].Value) : 230; long from = Clock.Ms; string end = Game.Reflex(box, m.Groups["k"].Value.ToLowerInvariant(), lead, () => stop.IsCancellationRequested || turned8, out hits); waited += Clock.Ms - from; return end == "停了" ? null : end; }

        /// <summary>Waits until he has done something with his hands, and until the picture has come to rest after it.</summary>
        string Him9()
        {
            long from = Clock.Ms, had = Math.Min(struck10, Person.Struck);       /* since our own last step: somebody quick has moved before we have said that it is their turn */ var before = eye.Now(); while (Person.Struck <= had || Person.Quiet < 300) { if (stop.IsCancellationRequested || turned8) return null; if (Clock.Ms - from > 240000 && Person.Quiet > 200000) { waited += Clock.Ms - from; return ""; } Thread.Sleep(40); } eye.Settle(before, 900, 420, 5000); Meter.Add('p', from, Clock.Ms); waited += Clock.Ms - from; return "他动过了，画面也停下来了";
        }
    }
}
