using System;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>How many letters fit into a time: what can be read in it, and what can be said in it. People misjudge that, and so do models.</summary>
    static class Pace
    {
        const string time = @"(?<n>\d+(?:\.\d+)?|[一二两三四五六七八九十]+|半)\s*(?:个\s*)?(?<u>秒钟?|分钟|分(?=[^\d]|$))(?<h>半)?", aloud = "发言|演讲|讲话|讲稿|口播|致辞|致词|自我介绍|主持|配音|旁白|解说|台词|朗读|朗诵|脱口秀|讲(?!座|课|义|解)|说(?!明|法)|念|播(?!放)", silent = "(?:看|读|扫|浏览|翻)(?:得|能)?(?:完|懂|明白|清楚)";
        static readonly Regex before = new Regex(time + @"\s*(?:之?内|以内|左右|上下)?\s*(?:就|都)?\s*(?:能|可以|够)?\s*(?:的|里)?\s*(?<w>" + aloud + "|" + silent + ")"), after = new Regex("(?<w>" + aloud + @")(?:稿子?|完|个|一?下|上|到|要|能|大概|大约|控制在|\s){0,3}" + time);
        static double Number(string s) { double d; if (s == "半") return 0.5; if (double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) return d; const string of = "零一二三四五六七八九"; s = s.Replace('两', '二'); int at = s.IndexOf('十'); if (at < 0) return s.Length == 1 ? of.IndexOf(s[0]) : 0; int a = at == 0 ? 1 : of.IndexOf(s[at - 1]), b = at == s.Length - 1 ? 0 : of.IndexOf(s[at + 1]); return a * 10 + b; }

        /// <summary>The letters that fit the time he spoke of, 0 when he spoke of none. said: whether it is to be spoken.</summary>
        internal static int Letters(string goal, out bool said, out string span)
        {
            said = false; span = null; string g = Regex.Replace(goal ?? "", @"[A-Za-z]:\\[^\s，。；]*|https?://\S+|\d{1,2}[:：]\d\d", " "); if (!Regex.IsMatch(g, "写|改|缩|精简|压|整理|做|起草|来一?[段个篇份]|准备|生成|弄")) return 0; var m = before.Match(g); if (!m.Success) m = after.Match(g); if (!m.Success) return 0;
            double n = Number(m.Groups["n"].Value) + (m.Groups["h"].Success ? 0.5 : 0), s = m.Groups["u"].Value[0] == '秒' ? n : n * 60; if (s < 5 || s > 3600) return 0; said = Regex.IsMatch(m.Groups["w"].Value, "^(?:" + aloud + ")$"); span = m.Groups["n"].Value + (m.Groups["u"].Value[0] == '秒' ? "秒" : "分钟") + (m.Groups["h"].Success ? "半" : ""); double k = s * (said ? 4 : 8); return (int)(Math.Round(k / 10) * 10);
        }

        /// <summary>For the facts: what his time means in letters. Null when he spoke of none.</summary>
        internal static string Of(string goal)
        {
            bool said; string span; int n = Letters(goal, out said, out span); if (n == 0) return null;
            return said ? span + "大约讲得完 " + n + " 个字（平常说话一分钟 240 个字上下），写到 " + (int)(n * 0.85) + " 到 " + (int)(n * 1.1) + " 个字正好" : span + "大约看得完 " + n + " 个字（平常人一分钟看 500 个字上下）" + (n >= 480 ? "，全文就写在这个数以内" : "。要对方知道的、要对方定的，都写在最前面这 " + n + " 个字里；其余的能删就删，删不掉的隔一行放后面，全文不超过 " + n * 2 + " 个字");
        }

        /// <summary>Counted the way people count the letters of a text: a Chinese letter is one, a word or a number is one.</summary>
        internal static int Count(string text) { return Regex.Matches(text ?? "", @"[\u3400-\u9fff\u3040-\u30ff\uac00-\ud7af]|[A-Za-z0-9][A-Za-z0-9.,:/%'\-]*").Count; }

        /// <summary>Whether this text is far from what fits into his time. Null when it is all right.</summary>
        internal static string Misfit(string goal, string text)
        {
            bool said; string span; int n = Letters(goal, out said, out span), has = Count(text); if (n == 0 || has < 20) return null;
            if (said) return has > n * 1.3 ? "这一稿 " + has + " 个字，" + span + "讲不完（大约 " + n + " 个字）。没有存，删到 " + (int)(n * 1.1) + " 个字以内再存" : has < n * 0.6 ? "这一稿只有 " + has + " 个字，讲不满" + span + "（大约 " + n + " 个字）。没有存，把手上有的内容讲细一点再存，不许编；实在没有内容可加，就照样再存一遍并告诉他" : null;
            if (n >= 480) return has > n * 1.4 ? "这一稿 " + has + " 个字，" + span + "看不完（大约 " + n + " 个字）。没有存，删到 " + n + " 个字上下再存" : null; return has > n * 2.4 ? "这一稿 " + has + " 个字，" + span + "看不完（大约 " + n + " 个字）。没有存。最前面 " + n + " 个字里写清楚结论和要对方定的事，其余的能删就删，全文不超过 " + n * 2 + " 个字" : null;
        }
    }
}
