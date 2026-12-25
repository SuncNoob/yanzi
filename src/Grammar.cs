using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>One line of what the model writes. Lines, not JSON: a line can be carried out the moment it ends, while the next is still being written.</summary>
    sealed class Act
    {
        public string Verb, Target = "", To = "", Text = "", Hold, Expect, Raw;
        public int Count = 1;
    }

    static class Grammar
    {
        static readonly Dictionary<string, string> alias = new Dictionary<string, string> {
            {"open","open"},{"launch","open"},{"start","open"},{"goto","open"},{"switch","switch"},{"focus","switch"},{"click","click"},{"tap","click"},{"left_click","click"},{"double","double"},{"double_click","double"},{"doubleclick","double"},{"triple","triple"},{"triple_click","triple"},{"tripleclick","triple"},{"select","select"},{"mark","select"},{"save","save"},{"saveas","save"},{"rename","rename"},{"shortcut","shortcut"},{"link","shortcut"},{"read","read"},{"find","find"},{"locate","find"},{"get","get"},{"take","get"},{"copy","get"},{"calc","calc"},{"data","data"},{"move_files","move"},{"mv","move"},{"calculate","calc"},{"right","right"},{"right_click","right"},
            {"rightclick","right"},{"hover","hover"},{"move","move"},{"tree","tree"},{"expand","tree"},{"drag","drag"},{"type","type"},{"input","type"},{"write","type"},{"fill","fill"},{"key","key"},{"press","key"},{"hotkey","key"},{"keys","key"},{"scroll","scroll"},{"wait","wait"},{"look","look"},{"note","note"},{"ask","ask"},{"done","done"},{"finish","done"},{"each","each"},{"foreach","each"},{"for","each"},{"next","next"},{"endeach","next"},{"repeat","next"},{"unzip","unzip"},{"extract","unzip"},{"glean","glean"},{"提取","glean"},{"抽取","glean"},{"抄出","glean"},{"compose","compose"},{"rewrite","compose"},{"translate","compose"},{"summarize","compose"},{"summarise","compose"},{"classify","compose"},{"翻译","compose"},{"改写","compose"},{"总结","compose"},{"概括","compose"},{"解压","unzip"},{"zip","zip"},{"compress","zip"},{"pack","zip"},{"压缩","zip"},{"mkdir","mkdir"},{"md","mkdir"},{"newfolder","mkdir"},{"新建文件夹","mkdir"},{"建文件夹","mkdir"} };
        static readonly string[] pairs = { "「」", "『』", "“”", "‘’", "\"\"", "''", "``" };
        static readonly Regex numbering = new Regex(@"^(?:[-*•]\s+|\d{1,2}[.)、]\s*)"), number = new Regex(@"^\d+$");

        public static string Bare(string s)
        {
            s = s.Trim();
            foreach (var p in pairs) if (s.Length >= 2 && s[0] == p[0] && s[s.Length - 1] == p[1] && s.IndexOf(p[1], 1) == s.Length - 1) return s.Substring(1, s.Length - 2);
            return s;
        }

        /// <summary>The action in words for the person watching.</summary>
        public static string Plain(Act a, Scene seen)
        {
            Func<string, string> name = t => { var m = Regex.Match(t, @"^e(\d+)$"); if (m.Success && seen != null) { int id = int.Parse(m.Groups[1].Value); var i = seen.Items.Find(x => x.Id == id); return i == null ? t : "「" + Scene.Cut(i.Name.Length > 0 ? i.Name : i.Kind, 18) + "」"; } return Regex.IsMatch(t, @"^\W*\d+\D+\d+\W*$") ? "这里" : "「" + Scene.Cut(t, 24) + "」"; };
            switch (a.Verb)
            {
                case "each": return "一个一个来：" + a.Target; case "next": return "照着做其余的"; case "open": return "打开 " + a.Target; case "switch": return "切到 " + a.Target; case "click": return "点" + name(a.Target); case "double": return "双击" + name(a.Target); case "triple": return "三击" + name(a.Target); case "select": return "选中" + name(a.Target); case "save": return "保存为 " + a.Target; case "rename": return "把" + name(a.Target) + "改名为 " + a.Text; case "right": return "右键点" + name(a.Target); case "hover": return "移到" + name(a.Target);
                case "fill": return "在" + name(a.Target) + "填 " + a.Text; case "type": return "输入 " + a.Text; case "key": return "按 " + a.Text; case "scroll": return "滚动"; case "drag": return "拖动" + name(a.Target); case "move": return "把 " + a.Target + " 移到 " + a.To; case "shortcut": return "给 " + a.Target + " 建快捷方式" + (a.To.Length > 0 ? "，放到 " + a.To : ""); case "copy": return "把 " + a.Target + " 复制到 " + a.To; case "mkdir": return "新建文件夹 " + a.Target.Replace("⏎", "、"); case "unzip": return "解压 " + a.Target; case "zip": return "压缩 " + a.Target; case "tree": return "展开 " + a.Target; case "find": return "找 " + a.Target; case "wait": return a.Target.Length > 0 ? "等「" + a.Target + "」出现" : "等一下"; case "note": return "记下 " + a.Text; case "read": return "读全文"; case "glean": return "抄出 " + a.Text; case "compose": return "写 " + a.Text; case "get": return "取" + name(a.Target) + "的内容"; case "calc": return "算 " + a.Text; case "data": return "统计 " + a.Text; default: return a.Raw;
            }
        }

        static readonly Regex numbered = new Regex(@"^e(\d+)(?:-e\d+)?$", RegexOptions.IgnoreCase);
        static readonly Regex its8 = new Regex(@"^(e\d+)\s*(?:里面?|中)?(?:的|'s\b)?\s*(?:文本|文字|内容|值|数值|名字|名称|text|value)\s*(?=$|(?:存?为|记为|as\b)\s*\{)", RegexOptions.IgnoreCase);       // get e40 的文本 is get e40
        static readonly Regex lined8 = new Regex(@"^(e\d+)\s*(?:链接|按钮|复选框|下拉框|输入框|列表项|菜单项?|单选(?:按钮|框)?|滑块|数字框|标签页?|文字|树节点|数据项|文档|列标题|图片|图标|选项)?\s*「[^「」]*」\s*(?=$|=|＝|->|→|\?\?|(?:存?为|记为|as\b)\s*\{)", RegexOptions.IgnoreCase);       // click e40 链接「X」 is click e40: the whole line, the way it stands in the list they are shown
        static readonly Regex sorted4 = new Regex(@"^(?:链接|按钮|复选框|下拉框|输入框|列表项|菜单项?|单选(?:按钮|框)?|标签页?|文字|树节点|数据项|列标题|图标|选项)\s*(?=「[^」]+」)");       // link 「X」 is 「X」: some models name the kind as well, the way it stands in the list they are shown

        /// <summary>The same action with names in place of the numbers, to be held against a plan that was written without the screen. Where a name would not be the only one, the number stays.</summary>
        public static Act Byname(Act a, Scene seen)
        {
            if (seen == null || !numbered.IsMatch(a.Target ?? "") && !numbered.IsMatch(a.To ?? "")) return a;
            Func<string, string> name = t => { var m = numbered.Match(t ?? ""); if (!m.Success) return t; int id = int.Parse(m.Groups[1].Value); var i = seen.Items.Find(x => x.Id == id); return i == null || i.Kind == "区域" || i.Name.Trim().Length == 0 || seen.Items.FindAll(x => x.Kind == i.Kind && x.Name == i.Name && !x.Words).Count > 1 ? t : i.Name; };
            return new Act { Verb = a.Verb, Target = name(a.Target), To = name(a.To), Text = a.Text, Hold = a.Hold, Expect = a.Expect, Raw = a.Raw, Count = a.Count };
        }

        /// <summary>The action as it was written, with names in place of the numbers: a number means something only on the screen it was written for.</summary>
        public static string Told(Act a, Scene seen)
        {
            string raw = a.Raw; if (seen == null) return raw; int from = 0;
            foreach (var t in new[] { a.Target, a.To })
            {
                var m = numbered.Match(t ?? ""); if (!m.Success) continue; int id = int.Parse(m.Groups[1].Value), at = raw.IndexOf(t, from, StringComparison.Ordinal); var i = seen.Items.Find(x => x.Id == id); if (i == null || i.Kind == "区域" || at < 0) continue;
                string n = i.Name.Length > 0 ? "「" + Scene.Cut(i.Name, 40) + "」" : "那个没有名字的" + i.Kind; var twins = seen.Items.FindAll(x => x.Kind == i.Kind && x.Name == i.Name && !x.Words); if (i.Name.Length > 0 && twins.Count > 1) n += "（" + twins.Count + " 个里的第 " + (twins.IndexOf(i) + 1) + " 个）";
                raw = raw.Substring(0, at) + n + raw.Substring(at + t.Length); from = at + n.Length;
            }
            return raw;
        }

        static readonly Regex glued = new Regex(@"\s(?=(?:open|switch|find|tree|click|double|triple|right|ctrl\+click|shift\+click|shift\+drag|fill|type|key|scroll|select|save|rename|move|copy|read|get|calc|data|(?:shift\+)?drag|wait|note|ask|done)\s+\S|done\s*$)", RegexOptions.IgnoreCase), named = new Regex(@"^.*?\.\w{1,5}[」""]?(?=\s+(?:open|switch|click|double|triple|right|fill|type|key|scroll|select|save|rename|move|copy|read|get|calc|data|drag|wait|note|ask|done)\b)", RegexOptions.IgnoreCase), quoted = new Regex("「[^」]*」|“[^”]*”|\"[^\"]*\"");
        /// <summary>Now and then the model forgets the line break between two actions. Splits them again, but never inside words that are to be typed.</summary>
        public static IEnumerable<string> Split(string line) { return Apart(line).SelectMany(Chain); }

        static readonly Regex chain = new Regex(@"^(?:click|tap)\s+(?<way>[^「」""“”<>›→?]+(?:[>›→][^「」""“”<>›→?]+)+)[>›→]?$", RegexOptions.IgnoreCase);

        static readonly Regex heads = new Regex(@"^(?<head>data\s+(?:从|在|对|由)?\s*\{[^{}]{1,24}\}\s*(?:里面?|之?中|内)?\s*[，,]?\s*)(?<rest>(?:提取|取|找|查|挑|抽|选|读).+\})$", RegexOptions.IgnoreCase), asks = new Regex(@"^\s*(?:再|然后|并|和)?\s*(?:提取出?|挑出|找出|找到|取出|抽取|选出|摘出|读出|查出|得到|截取|取|找|查)?\s*(?<w>[^{}]{2,60}?)\s*(?:存?为|记为|记作|作为|->|→)\s*(?<to>\{[^{}]{1,24}\})\s*$");
        static readonly Regex days = new Regex(@"^fill\s+(?:日期\s*)?从\s*=?\s*(\d{4}\s*[-/.年]\s*\d{1,2}\s*[-/.月]\s*\d{1,2}\s*日?)\s*(?:到|至|~|－|-)\s*(\d{4}\s*[-/.年]\s*\d{1,2}\s*[-/.月]\s*\d{1,2}\s*日?)$", RegexOptions.IgnoreCase);       // fill 从 2026/5/5 到 2026/7/23
        static readonly Regex pair = new Regex(@"^(?:click|tap)\s+(?<a>「[^「」]{1,30}」|[^「」，,]{1,20}?)\s*[，,]\s*(?:再|然后|并)?\s*(?:选择|选中|点击|点开|点|选)\s*(?<b>「[^「」]{1,40}」|[^「」，,]{1,30})$", RegexOptions.IgnoreCase);       // click 菜单按钮，选择 温度

        /// <summary>click 文件 > 另存为 > PNG 图片: one click after the other. A name that only ends with such a sign (下一步 >) stays whole.</summary>
        // Several steps in one line, the way a plan likes to be written: click 菜单按钮，选择 温度，fill 华氏度 为 451，get 摄氏度 为 {结果}
        static readonly Regex opens = new Regex(@"^(?:click|tap|fill|key|press|get|save|open|read|scroll|switch|wait|find)\s", RegexOptions.IgnoreCase), joint = new Regex(@"(?:\s*[，；]\s*(?:然后|接着|最后|再|并)?|\s+(?:然后|接着|最后|再|并))\s*(?=(?:click|fill|get|key|type|save|open|read|calc|data|wait|scroll|find|switch|rename|move|copy)\s+\S)", RegexOptions.IgnoreCase);
        static readonly Regex enters = new Regex(@"^(?<fill>fill\s+.*\S)\s*(?:后|之后|然后|并|再|[，,])\s*(?:按下?|key|press)\s*(?:回车键?|enter)$", RegexOptions.IgnoreCase), backwards = new Regex(@"^fill\s+(?<v>[\d「“\""][^=＝]*?)\s+(?:在|到|into|in)\s*(?<x>[^=＝\s]{1,20}?)\s*(?:输入框|文本框|框|栏|里|中)?$", RegexOptions.IgnoreCase);
        static readonly Regex picks = new Regex(@"^(?:然后|接着|最后|再|并)?\s*(?:选择|选中|点击|点开|点|选)\s*(?<b>\S.{0,38})$"), puts = new Regex(@"^(?:然后|接着|最后|再|并)?\s*在\s*(?<x>[^，]{1,20}?)\s*(?:里面?|中|处)?\s*(?:填入?|输入(?!框)|写上?)\s*(?<v>\S.*)$"), sets = new Regex(@"^(?<x>[^，]{1,20}?)\s*(?:填入?|输入(?!框)|选择?为?|设为)\s*(?<v>\S.*)$"), framed = new Regex(@"^(?:然后|接着|最后|再|并)?\s*在\s*(?<x>[^，]{2,12}?)\s*(?:处|位置)?\s*(?:单击一?下?|点击一?下?|点一下|点|拖出|拖动?画?出?|拉出|画出?)\s*(?:一个|出)?\s*(?:文本框|文字框|输入框)?$"), becomes = new Regex(@"^fill\s+(?<x>[^=＝\s「」]{1,20}?)\s*(?:(?<!行)为|填入?|设为|设成|输入(?!框)|选为?)\s+(?<v>\S.*)$", RegexOptions.IgnoreCase);
        static string Unquote(string t) { t = t.Trim(); return t.Length > 2 && (t[0] == '「' && t[t.Length - 1] == '」' || t[0] == '“' && t[t.Length - 1] == '”' || t[0] == '"' && t[t.Length - 1] == '"') ? t.Substring(1, t.Length - 2).Trim() : t; }

        static IEnumerable<string> Chain(string line)
        {
            string whole = line.Trim(); if (Regex.IsMatch(whole, @"^(?:type|fill)\s", RegexOptions.IgnoreCase)) whole = Regex.Replace(whole, @"\{\s*(?:enter|回车|换行|newline)\s*\}", "⏎", RegexOptions.IgnoreCase); if (whole != line.Trim()) line = whole;
            if (opens.IsMatch(whole))
            {
                var held = quoted.Matches(whole).Cast<Match>().ToList(); var parts = new List<string>(); int from = 0; foreach (Match j in joint.Matches(whole)) { if (held.Any(q => j.Index > q.Index && j.Index < q.Index + q.Length) || j.Index == 0) continue; parts.Add(whole.Substring(from, j.Index - from)); from = j.Index + j.Length; }
                if (parts.Count > 0) { parts.Add(whole.Substring(from)); return parts.SelectMany(Chain); }
                var on = enters.Match(whole); if (on.Success) return Chain(on.Groups["fill"].Value).Concat(new[] { "key enter" }); var turns = becomes.Match(whole); if (turns.Success && whole.IndexOf('=') < 0) return new[] { "fill " + turns.Groups["x"].Value + " = " + Unquote(turns.Groups["v"].Value) }; var back = backwards.Match(whole); if (back.Success) return new[] { "fill " + back.Groups["x"].Value.Trim() + " = " + Unquote(back.Groups["v"].Value) };
                if (Regex.IsMatch(whole, @"^(?:click|tap)\s", RegexOptions.IgnoreCase) && whole.IndexOf('，') > 0)
                {
                    var bits = Regex.Split(whole, "，").Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); var steps = new List<string> { bits[0] }; foreach (var x in bits.Skip(1)) { var p = framed.Match(x); if (p.Success) { steps.Add("click " + p.Groups["x"].Value.Trim()); continue; } p = picks.Match(x); if (p.Success) { steps.Add("click " + Unquote(p.Groups["b"].Value)); continue; } p = puts.Match(x); if (!p.Success) p = sets.Match(x); if (!p.Success) break; steps.Add("fill " + p.Groups["x"].Value.Trim() + " = " + Unquote(p.Groups["v"].Value)); }
                    if (bits.Count > 1 && steps.Count == bits.Count) return Chain(steps[0]).Concat(steps.Skip(1));
                }
            }
            var head1 = heads.Match(line.Trim()); if (head1.Success)       // data 从 {甲} 取 版本 为 {一}, 取 日期 为 {二}
            {
                var each1 = Regex.Split(head1.Groups["rest"].Value, @"(?<=\})\s*[，,；;]\s*").Select(x => asks.Match(x)).ToList();
                if (each1.Count > 1 && each1.All(x => x.Success)) return each1.Select(x => head1.Groups["head"].Value + "提取 " + x.Groups["w"].Value.Trim() + " 为 " + x.Groups["to"].Value);
            }
            var span = days.Match(line.Trim()); if (span.Success) return new[] { "fill 「开始日期」 = " + span.Groups[1].Value.Trim(), "fill 「结束日期」 = " + span.Groups[2].Value.Trim() }; var two = pair.Match(line.Trim()); if (two.Success) return new[] { "click " + two.Groups["a"].Value.Trim(), "click " + two.Groups["b"].Value.Trim() }; var m = chain.Match(line.Trim()); if (!m.Success) return new[] { line }; return Regex.Split(m.Groups["way"].Value, @"\s*[-=]?[>›→]\s*").Select(x => x.Trim()).Where(x => x.Length > 0).Select(x => "click " + x);
        }

        static readonly Regex summed = new Regex(@"^read\s+(?<d>data\s+(?:sum|count|avg|average|mean|max|min|rows|sort|top|求和|合计|计数)\b.*)$", RegexOptions.IgnoreCase), topped = new Regex(@"^read\s+(?:(?:这个?|当前)?(?:网页|页面|网站|页)?(?:上|里|中)?的?)?(?:大标题|主标题|一级标题)(?:的?(?:文字|内容|文本))?(?<to>\s*(?:存?为|记为|记作)\s*\{[^{}]+\})?$", RegexOptions.IgnoreCase);
        static readonly char[] spaced8 = " ,，、;；。".ToCharArray();
        const string Plain8 = @"\d{4}\s*[-/.年]\s*\d{1,2}\s*[-/.月]\s*\d{1,2}\s*日?|-?\d+(?:\.\d+)?%?|「[^「」]{1,60}」|\{[^{}]{1,30}\}", Name8 = @"(?:「[^「」]{1,20}」|[^\s\d=＝,，、;；「」{}][^\s=＝,，、;；「」{}]{0,11})";
        /// <summary>fill 开始日期 = 2026-05-05, 结束日期 = 2026-07-23: several fields in one line. Only where every value is a date, a number, or stands between marks, so that nothing of a text is taken for the name of a field.</summary>
        static readonly Regex sets8 = new Regex(@"^\S+\s+(?:(?<a>" + Name8 + @")\s*[=＝]\s*(?<x>" + Plain8 + @")(?:\s*[,，、;；]\s*|\s+|\s*$)){2,8}$");
        static IEnumerable<string> Apart(string line)
        {
            string s = numbering.Replace(line.Trim(), "").Trim(); int from = 0;
            var sum = summed.Match(s); if (sum.Success) { yield return "read 表格"; yield return sum.Groups["d"].Value; yield break; } var top = topped.Match(s); if (top.Success) { yield return "get 大标题" + top.Groups["to"].Value; yield break; }
            while (true)
            {
                string rest = s.Substring(from), verb; int cut = 0; while (cut < rest.Length && !char.IsWhiteSpace(rest[cut])) cut++; if (!alias.TryGetValue(rest.Substring(0, cut).ToLowerInvariant().Replace("ctrl+", "").Replace("shift+", ""), out verb)) break;
                var span = verb != "fill" ? Match.Empty : Regex.Match(rest, @"^\S+\s+从\s*(?<a>\d[^到至]{4,20}?)\s*(?:到|至)\s*(?<b>\d.{4,20})$"); if (span.Success) { yield return "fill 开始日期 = " + span.Groups["a"].Value.Trim(spaced8); yield return "fill 结束日期 = " + span.Groups["b"].Value.Trim(spaced8); yield break; }       // both ends of a stretch of time in one line
                var both = verb != "fill" ? Match.Empty : Regex.Match(rest, @"^\S+\s+(?<a>[^\s\d=＝「」]{1,12}?)\s*[=＝]?\s*(?<x>\d+(?:\.\d+)?%?)\s*[,，、;；]?\s*(?<b>[^\s\d=＝,，、;；「」.%到至年月日/:：-]{1,12}?)\s*[=＝]?\s*(?<y>\d+(?:\.\d+)?%?)$"); if (both.Success) { yield return "fill " + both.Groups["a"].Value + " = " + both.Groups["x"].Value; yield return "fill " + both.Groups["b"].Value + " = " + both.Groups["y"].Value; yield break; }       // fill 水平 50 垂直 50
                var sets9 = verb != "fill" ? Match.Empty : sets8.Match(rest); if (sets9.Success) { for (int k = 0; k < sets9.Groups["a"].Captures.Count; k++) yield return "fill " + sets9.Groups["a"].Captures[k].Value + " = " + sets9.Groups["x"].Captures[k].Value; yield break; }
                var put = verb != "save" ? Match.Empty : Regex.Match(rest, @"^\S+\s+(?<what>\{[^{}]{1,40}\})\s*(?:到|为|存为|->|→|\bto\b|\bas\b)?\s*(?<path>[A-Za-z]:\\\S.*)$", RegexOptions.IgnoreCase | RegexOptions.Singleline); if (!put.Success && verb == "save") put = Regex.Match(rest, @"^\S+\s+(?<path>[A-Za-z]:\\[^{}<>|*?]*?\.\w{1,5})\s*[，,：:]?\s*(?:写入|写上|内容为|内容是|内容|\bwith\b|=|<-|←)\s*(?<what>\S.*)$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                if (!put.Success && verb == "type") put = Regex.Match(rest, @"^\S+\s+(?<path>[A-Za-z]:\\[^{}<>|*?]*?\.\w{1,5})\s*[，,：:]?\s*(?:写入|写上|内容为|内容是|内容)\s*[：:]?\s*(?<what>\S.*?)\s*[，,]?\s*(?:(?:并|然后|再|\band\b)\s*)?(?:save|保存|存盘|ctrl\+s)$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                if (!put.Success && verb == "type") put = Regex.Match(rest, @"^\S+\s+(?<what>\S.*?)\s*(?:-|=)?(?:>|→)+\s*(?:save\s+|保存到?\s*)?(?<path>[A-Za-z]:\\[^{}<>|*?]*?\.(?:txt|csv|tsv|md|log|json))$", RegexOptions.IgnoreCase | RegexOptions.Singleline); if (!put.Success && verb == "type") put = Regex.Match(rest, @"^\S+\s+(?<what>\S.*[}」”""])\s*(?:到|存到|存为|存成|存入|保存到|保存为|写到|写进|写入|save(?:\s+(?:to|as))?|to|as)\s*(?<path>[A-Za-z]:\\[^{}<>|*?]*?\.(?:txt|csv|tsv|md|log|json))$", RegexOptions.IgnoreCase | RegexOptions.Singleline);       // type {甲} > C:\a.txt
                if (!put.Success && verb == "type" && Regex.IsMatch(rest, @"^(?:write|写入|写)\s", RegexOptions.IgnoreCase)) { put = Regex.Match(rest, @"^\S+\s+(?<path>[A-Za-z]:\\[^{}<>|*?]*?\.(?:txt|csv|tsv|md|log|json))\s*[，,：:]?\s*(?:写入|写上|内容为|内容是|内容|\bwith\b|=|<-|←)\s*[：:]?\s*(?<what>\S.*)$", RegexOptions.IgnoreCase | RegexOptions.Singleline); if (!put.Success) put = Regex.Match(rest, @"^\S+\s+(?<path>[A-Za-z]:\\[^{}<>|*?]*?\.(?:txt|csv|tsv|md|log|json))\s*[，,：:]?\s+(?<what>\{[^{}]{1,40}\})$", RegexOptions.IgnoreCase); }       // where, and then what: one line that says the whole
                if (put.Success) { yield return "open 记事本"; yield return "type " + put.Groups["what"].Value.Trim(); yield return "save " + put.Groups["path"].Value.Trim(); yield break; }       // what to write and where, in one line
                if (verb == "rename" || verb == "save") { var ext = named.Match(rest); if (!ext.Success) break; yield return rest.Substring(0, ext.Length); from += ext.Length; while (from < s.Length && char.IsWhiteSpace(s[from])) from++; continue; }
                bool free = verb == "type" || verb == "fill" || verb == "note" || verb == "ask" || verb == "done"; int look = free ? rest.IndexOf(" ?? ", StringComparison.Ordinal) : cut; if (look < 0) break;
                var held = quoted.Matches(rest).Cast<Match>().ToList(); Match next = null; for (var m = glued.Match(rest, Math.Min(rest.Length, look + (free ? 4 : 0))); m.Success; m = m.NextMatch()) if (rest.Substring(cut, m.Index - cut).Trim().Length > 0 && !held.Any(q => m.Index > q.Index && m.Index < q.Index + q.Length)) { next = m; break; }
                if (next == null) break; yield return rest.Substring(0, next.Index); from += next.Index + 1;
            }
            yield return s.Substring(from);
        }

        static readonly Regex named9 = new Regex(@"(?:为|记作|存为|叫做?|\bas\b|->|→|=>)\s*\{\s*[^{}.．]{1,24}?\s*\}\s*$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        /// <summary>null when the line is not an action.</summary>
        public static Act Parse(string line)
        {
            string s = numbering.Replace(line.Trim(), "").Trim(); if (s.Length == 0 || s.StartsWith("```")) return null;
            if (s.Length > 1 && s[0] == '`' && s[s.Length - 1] == '`') s = s.Substring(1, s.Length - 2).Trim();
            s = Regex.Replace(s, @"^(?:key|press|按住?)\s+(ctrl|shift)\s*\+\s*(?:click|点击?)\s*(?=\S)", "$1+click ", RegexOptions.IgnoreCase);       // key ctrl+click 「合同.pdf」
            var a = new Act { Raw = s }; int q = s.LastIndexOf(" ?? ", StringComparison.Ordinal);
            if (q > 0) { a.Expect = Bare(s.Substring(q + 4)); if (a.Expect.Length == 0) a.Expect = null; s = s.Substring(0, q).TrimEnd(); }
            int cut = 0; while (cut < s.Length && !char.IsWhiteSpace(s[cut]) && s[cut] != '「' && s[cut] != ':' && s[cut] != '：') cut++;
            string verb, first = s.Substring(0, cut).ToLowerInvariant(); if (first == "ctrl+click" || first == "shift+click") { a.Hold = first.Substring(0, first.Length - 6); first = "click"; } if (first == "shift+drag" || first == "ctrl+drag") { a.Hold = first.Substring(0, first.Length - 5); first = "drag"; }
            if (!alias.TryGetValue(first, out verb)) return null;
            if (first == "copy" && Regex.IsMatch(s, @"->|→|\s(到|to|into)\s", RegexOptions.IgnoreCase)) verb = "copy"; if (first == "extract" && !Regex.IsMatch(s, @"^\S+\s+\S.*?\.(?:zip|7z|rar|cab)\b", RegexOptions.IgnoreCase) && named9.IsMatch(s)) verb = "glean"; if (first == "write" && named9.IsMatch(s) && Regex.IsMatch(s, @"\bfrom\b|\busing\b|^\S+\s+(?:把|将|按|根据|照)|\{[^{}]+\}.*\{", RegexOptions.IgnoreCase)) verb = "compose"; string rest = s.Substring(cut); if (rest.Length > 0 && (rest[0] == ':' || rest[0] == '：')) rest = rest.Substring(1); rest = rest.Trim(); a.Verb = verb; if (verb == "click" || verb == "double" || verb == "right" || verb == "hover" || verb == "get" || verb == "fill" || verb == "select") rest = lined8.Replace(sorted4.Replace(rest, ""), "$1 ").Trim(); if (verb == "get") rest = its8.Replace(rest, "$1 ").Trim();
            switch (verb)
            {
                case "type": case "note": case "ask": case "done": case "read": case "calc": case "data": case "glean": a.Text = Bare(rest); break; case "compose": a.Text = Bare(first == "write" || first == "compose" || first == "rewrite" ? rest : first + " " + rest); break;
                case "key": a.Text = Bare(rest); break;
                case "wait": { string t = Bare(rest); var m = Regex.Match(t, @"^(\d{1,5}(?:\.\d+)?)\s*(秒钟?|s|secs?|seconds?|毫秒|ms)?$", RegexOptions.IgnoreCase); if (m.Success) { double n = double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture); a.Count = (int)(Regex.IsMatch(m.Groups[2].Value, "^(毫秒|ms)$", RegexOptions.IgnoreCase) || m.Groups[2].Length == 0 && n > 60 ? n : n * 1000); } else { a.Count = 0; a.Target = t; } break; }
                case "fill": case "rename":
                    {
                        int e = rest.IndexOf(" = ", StringComparison.Ordinal), n = 3; if (e < 0) { e = rest.IndexOf('='); n = 1; } if (e < 0 && verb == "rename") { var to = Regex.Match(rest, @"\s*(->|→|=>)\s*|\s+(改?为|改成|to)\s+", RegexOptions.IgnoreCase); if (to.Success) { e = to.Index; n = to.Length; } }
                        if (e < 0 && verb == "fill") { var into = Regex.Match(rest, @"^(?<v>\S.*?)\s+(?:在|到|into|in)\s+(?<f>\S.*)$", RegexOptions.IgnoreCase); if (into.Success) { a.Target = Bare(into.Groups["f"].Value); a.Text = Bare(into.Groups["v"].Value); break; } }       // fill 96 在 天
                        if (e < 0 && verb == "fill") { var amount = Regex.Match(rest, @"^(?<v>-?\d+(?:[.,]\d+)*)\s*(?<u>\p{L}[^\s\d=＝「」{}]{0,11})$"); if (amount.Success) { a.Target = amount.Groups["u"].Value; a.Text = amount.Groups["v"].Value; break; } }       // fill 26.2 英里
                        if (e < 0 && verb == "fill") { var pair = Regex.Match(rest, @"^(「[^」]+」|\S+)\s+(?=\S)"); if (pair.Success) { e = pair.Groups[1].Length; n = pair.Length - e; } }       // fill 搜索框 textwrap.shorten
                        if (e <= 0) return null; a.Target = Bare(rest.Substring(0, e)); a.Text = Bare(rest.Substring(e + n)); if (verb == "fill") a.Text = Regex.Replace(a.Text, @"^(\d{4}\s*[-/.年]\s*\d{1,2}\s*[-/.月]\s*\d{1,2}\s*日?)\s*[,，、;；。]$", "$1"); break;
                    }
                case "select": { var set9 = Regex.Match(rest, @"^(「[^」]+」|""[^""]+""|e\d{1,4}|[^=＝「」""]{1,30}?)\s*[=＝]\s*(\S.*)$"); if (set9.Success && rest.IndexOf("->", StringComparison.Ordinal) < 0) { a.Verb = "fill"; a.Target = Bare(set9.Groups[1].Value); a.Text = Bare(set9.Groups[2].Value); break; } int e = rest.IndexOf("->", StringComparison.Ordinal), n = 2; if (e < 0) { e = rest.IndexOf('→'); n = 1; } a.Target = Bare(e < 0 ? rest : rest.Substring(0, e)); a.To = e < 0 ? "" : Bare(rest.Substring(e + n)); break; }
                case "mkdir": { int e = rest.IndexOf("->", StringComparison.Ordinal), n = 2; if (e < 0) { e = rest.IndexOf('→'); n = 1; } if (rest.Length == 0 || e == 0) return null; a.Target = e < 0 ? rest.Trim() : rest.Substring(0, e).Trim(); a.To = e < 0 ? "" : Bare(rest.Substring(e + n)); break; }
                case "drag": case "move": case "copy": case "shortcut": case "zip": case "unzip":
                    {
                        int e = rest.IndexOf("->", StringComparison.Ordinal), n = 2; if (e < 0) { e = rest.IndexOf('→'); n = 1; } if (e < 0 && verb != "drag") { var to = Regex.Match(rest, @"\s+(到|至|to|into)\s+", RegexOptions.IgnoreCase); if (to.Success) { e = to.Index; n = to.Length; } }
                        if (e < 0 && (verb == "shortcut" || verb == "zip" || verb == "unzip") && rest.Length > 0) { a.Target = Bare(rest); a.To = ""; break; } if (e <= 0) return null; a.Target = Bare(rest.Substring(0, e)); a.To = Bare(rest.Substring(e + n)); break;
                    }
                case "scroll":
                    {
                        a.Text = "down"; a.Count = 5; var keep = new List<string>();
                        foreach (var w in rest.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            string l = w.ToLowerInvariant(); int c;
                            if (l == "up" || l == "down" || l == "left" || l == "right") a.Text = l; else if (number.IsMatch(l) && int.TryParse(l, out c)) a.Count = Math.Max(1, Math.Min(40, c)); else keep.Add(w);
                        }
                        a.Target = Bare(string.Join(" ", keep.ToArray())); break;
                    }
                case "each": a.Target = Regex.Replace(rest, @"^(?:each|every|对于?)\s+", "", RegexOptions.IgnoreCase).Trim(); break;
                default: a.Target = Bare(rest); break;
            }
            if (a.Target.Length == 0 && (verb == "open" || verb == "switch" || verb == "click" || verb == "double" || verb == "triple" || verb == "select" || verb == "get" || verb == "tree" || verb == "find" || verb == "save" || verb == "right" || verb == "hover")) return null;
            if (a.Text.Length == 0 && (verb == "type" || verb == "key" || verb == "note" || verb == "calc" || verb == "data" || verb == "glean" || verb == "compose")) return null;
            return a;
        }
    }
}
