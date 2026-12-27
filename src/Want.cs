using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>
    /// What kind of looking-up a wish asks for, told from its words alone and without a model: something to be looked at and chosen from, which is opened in front of the person, or something that only has to be known or written down, which is looked up quietly.
    /// And whether it says too little to begin with, so that one question comes before anything is searched.
    /// </summary>
    sealed partial class Pilot
    {
        static readonly Regex
            price11 = new Regex(@"比价|同款|平替", RegexOptions.IgnoreCase),
            own11 = new Regex(@"(?:这|那)(?:几|两|些|一?)\s*(?:[个家款页篇张道题句段词字份封条本]|东西)|这里|眼前|屏幕|选中|桌面(?!壁纸|背景|收纳|摆件)|文件夹|硬盘|剪贴板|回收站|电脑(?:里|上)|(?:微信|邮箱|邮件|设置|记事本|开始菜单|资源管理器|窗口|页面|网页|软件|程序|表格?|文档)(?:里|上|中)|(?:合同|发票|账单|工资表|考勤表?|报价单)(?!模板|范本|样本|怎么|格式|软件)|[A-Za-z]:\\|\.(?:docx?|xlsx?|pptx?|pdf|csv|txt|md|png|jpe?g|zip)(?![A-Za-z])|(?<![帮给替跟和])我(?:上(?:周|个?月|次|回|午)|昨|前(?:天|几|两)|之前|以前|刚才?|存|拍|下载|写|发|收到|收藏)|我的(?!世界)[^，。]{0,6}(?:文件|照片|文档|简历|邮件|订单|收藏|快递|笔记|作业|电脑|日历|日程)", RegexOptions.IgnoreCase),
            made11 = new Regex(@"(?:存|保存|导出|写|整理|汇总|列|归|填|翻译|做)(?:成|到|进|入|为|下来)|存(?:一?份|桌面)|(?<!怎么)(?<!如何)(?<!教我)(?<!学)(?<!做)(?:写|整理|汇总|起草|列|出|生成|做)[一几两]?[份篇张封段个]?[^，。；的]{0,12}?(?:报告|方案|总结|文档|清单|对比表?|表格?|攻略|稿|周报|日报|信|计划|纪要|PPT)(?!的|[^，。]{0,4}(?:教程|模板|视频|软件|网站|工具))|写[一几两]?[个份篇段封条]|核对|核实|查证(?!件)", RegexOptions.IgnoreCase),
            number11 = new Regex(@"天气|气温|下雨|汇率|股价|限行|几[点度]|一共|总共|合计|加起来|\d\s*(?:乘|除|加|减)", RegexOptions.IgnoreCase),
            search11 = new Regex(@"搜|(?:百度|谷歌|必应|google|bing)一?下", RegexOptions.IgnoreCase),
            goods11 = new Regex(@"(?:查|看|搜|比|问)[^，。]{0,14}(?:价格|价钱|多少钱|报价)|比(?:较|一?比)[^，。]{0,16}(?:几|两|哪|和|跟|与)|多少钱|对比一?下|值得买|值不值", RegexOptions.IgnoreCase),
            pick11 = new Regex(@"(?:找|挑|选|推荐|买)(?:一?下|找|选)?(?:点儿?|一?些|(?:[一二两三四五几]|\d{1,2})?\s*[个款部副双本台件条套张首篇道家只瓶箱盒辆把支节门集种份间段])(?!人|时间|理由|借口|重点|要点|[^，。]{0,4}(?:错|毛病|问题))|推荐(?!信|人|位|系统|算法|码)|种草|测评|评测|有没有[^，。]{0,14}(?:教程|视频|文章|网站|图|题|课|软件|工具|书|片|电影|剧|店|地方|好[看用玩吃听]的|便宜)|哪[个款部本家里儿]?(?:好|值得|便宜|划算|有卖|能[买下学修看玩]|可以买|买|卖)|哪[个款部本家][^，。]{0,6}(?:便宜|划算|值得)|有(?:什么|哪些)[^，。]{0,4}(?:适合|推荐|好[看用玩吃听])|去哪|怎么(?:选|挑|玩)|好看|好玩|好吃|想看|要看|网上有|有没有[^，。]{0,4}卖", RegexOptions.IgnoreCase),
            fact11 = new Regex(@"几[号岁月年日]|多[大高远久长重]|多少(?!钱)|谁|哪(?:年|月|天|日|一[年月天日]|国)|什么时候|何时|什么意思|是什么|是不是|对不对|为什么|为啥|区别", RegexOptions.IgnoreCase),
            look11 = new Regex(@"^(?:请|麻烦你?|你|先|帮我|给我|替我|我想|想|我要|上网|在?网上|到网上)*(?:查|找|看|了解|介绍)(?:一?下|一?[查找看])|(?:教程|视频|攻略|图片|照片|壁纸|菜谱|食谱|文章|网课|网站|官网|做法|新闻)(?:看看|吗|呢|吧|$)|(?:煮|炒|炖|蒸|烤|腌|焖|煎|炸|熬|系|折|叠|织|缝|疏通|清洗)[^，。]{0,6}$|怎么(?:煮|炒|炖|蒸|烤|腌|焖|煎|炸|熬|系|折|叠|织|缝|疏通|清洗|打领带)|怎么做(?:好吃)?[？?]?$", RegexOptions.IgnoreCase),
            local11 = new Regex(@"(?<!云)电脑(?!配置|推荐|桌)|聊天|快递|单号|内存|磁盘|[CDE]\s*盘|网速|电池|电量|蓝牙|打印机|音量|日程|日历|提醒|微信|邮件|邮箱|文件|代码|(?:Word|Excel|PPT|js)|作业|公式|题$|把|删|压缩|打开|打印|合并|裁|旋转|翻译|改", RegexOptions.IgnoreCase);
        static readonly Regex makes11 = new Regex("出(?:一|几|两|道|个)|考考");       // a problem to be made up, not found
        /// <summary>1: to be opened for the person. -1: to be looked up quietly. 0: the words do not say. The first kind that fits decides, in this order: his own things and what is to be written come before every word for searching.</summary>
        internal static int Judge11(string wish)
        {
            string w = Regex.Replace(wish ?? "", @"https?://\S+", " "); if (price11.IsMatch(w)) return 1; if (own11.IsMatch(w) || made11.IsMatch(w) || number11.IsMatch(w)) return -1; if (search11.IsMatch(w) || goods11.IsMatch(w) || pick11.IsMatch(w)) return 1; if (fact11.IsMatch(w)) return -1; if (Finds10(w) && !makes11.IsMatch(w)) return 1; return look11.IsMatch(w) && !local11.IsMatch(w) ? 1 : 0;
        }
        /// <summary>Whether something on the web is wanted that a person looks at and chooses from with their own eyes.</summary>
        internal static bool Sees11(string wish) { return Judge11(wish) == 1; }
        /// <summary>The same for the errand that is going on. What he said last decides, if it says anything about it; what was talked about before this errand does not count.</summary>
        bool Shows11() { foreach (var x in said8.AsEnumerable().Reverse().Concat(asked9.Select(a => a.Value).Reverse())) { int j = Judge11(x); if (j != 0) return j > 0; } return Sees11(wished9); }

        static readonly Regex steps11 = new Regex("打开|点(?:击|开|一下)|输入|然后|搜索框|切到|回车|播放第");
        /// <summary>To be looked for on the web, and no steps are given: that has to be thought about, whatever the first line of the model says.</summary>
        internal static bool Webs11(string wish) { return Sees11(wish) && !steps11.IsMatch(wish); }

        const string stem11 = @"^(?:(?:请|麻烦你?|你|帮我|给我|替我|我想要?|想要?|我要|再|上网|网上)*(?<v>找找看?|搜搜看?|查查|看看|找一?下|搜一?下|查一?下|推荐一?下|找|搜索?|查|买|推荐|挑|选|来|看))?(?:点儿?|些|(?:[一二两三四五几]|\d{1,2})?[个款部副双条张份本台件只])?(?:(?:好看|好用|好听|便宜|合适|不错|有意思|耐用|漂亮|好)的?)*", tail11 = @"(?:看看|推荐|吧|呗|呢|吗|一下)*[。！!？?\s]*$";
        static readonly Regex budget11 = new Regex(@"[，,、\s]*(?:预算)?\s*(?:[一二两三四五六七八九十百千万\d]+\s*(?:块钱?|元)?\s*(?:以内|以下|左右|上下|之内)|(?:便宜|实惠)(?:点儿?|一点)?的?)[，,\s]*"),
            fitted11 = new Regex(stem11 + "(?<n>手机壳|手机套|保护壳|保护套|钢化膜|手机膜|贴膜)" + tail11), typed11 = new Regex(stem11 + "(?<n>表带|墨盒|硒鼓|滤芯|雨刮器?)" + tail11), empty11 = new Regex(stem11 + "(?<n>资料|材料|东西|文章|图片|视频|信息|内容|网站|教程)" + tail11), film11 = new Regex(stem11 + "(?<n>电影|片子|剧|电视剧|综艺|动漫)" + tail11), ears11 = new Regex(stem11 + "(?<n>(?:蓝牙)?耳机)" + tail11);
        /// <summary>The one question without whose answer a search would be wasted, asked at once and before any model. Null when the wish says enough, or when a guess does no harm.</summary>
        internal static Query Lacks11(string wish)
        {
            string w = budget11.Replace((wish ?? "").Trim(), ""); Match m; if (w.Length > 24) return null;
            if (fitted11.IsMatch(w)) return new Query { Text = "给哪款手机用？\n直接打型号就行，比如 iPhone 17 Pro", Choices = new[] { "先不管型号，看看款式" } }; if ((m = typed11.Match(w)).Success) return new Query { Text = "给哪个型号用？\n把要配的那台机器的型号打进来" };
            if ((m = empty11.Match(w)).Success && m.Groups["v"].Value.Length > 0 && !m.Groups["v"].Value.StartsWith("看", StringComparison.Ordinal)) return new Query { Text = m.Groups["n"].Value == "东西" ? "找什么东西？" : "找哪方面的" + m.Groups["n"].Value + "？\n拿来做什么用，也可以一起说" };
            if ((m = film11.Match(w)).Success && m.Groups["v"].Value.Length > 0) return new Query { Text = "想看哪种？", Choices = new[] { "轻松好笑", "悬疑烧脑", "感人的", "随便，挑高分的" } }; if ((m = ears11.Match(w)).Success && m.Groups["v"].Value.Length > 0) return new Query { Text = "主要什么时候戴？" + (w.Length < (wish ?? "").Trim().Length ? "" : "\n预算也可以一起说"), Choices = new[] { "通勤降噪", "运动", "打游戏", "随便，挑口碑好的" } }; return null;
        }
        bool wide11x;       // the question has been asked already
        /// <summary>Asks it. Null when there was nothing to ask or it was answered, else how the errand ends.</summary>
        string Short11(string goal)
        {
            if (Earlier != null || Marks != null || AskPerson == null && Pose == null || Paper.Named(goal).Count > 0) return null; var q = Lacks11(goal); if (q == null) return null; wide11x = true; string said = Ask9(q); if (said == null) return "等你回答：" + q.Text.Split('\n')[0]; if (refuses9.IsMatch(said)) return "好，不找了"; asked9.Add(new KeyValuePair<string, string>(q.Text.Split('\n')[0], said)); body.Notes.Add("用户说：" + said); return null;
        }
    }
}
