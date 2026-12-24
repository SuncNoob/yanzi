using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Yanzi
{
    sealed partial class Pilot
    {
        /// <summary>Ways that only some goals need. They are told when the goal speaks of the matter, so that nobody has to read through them otherwise.</summary>
        internal static string Tips9(string goal)
        {
            var l = new List<string>(); Action<string, string> tip = (when, say) => { if (Regex.IsMatch(goal, when, RegexOptions.IgnoreCase)) l.Add(say); };
            tip("截(?:个|张|一张|下)?图|截屏|抓图|screenshot", @"给一个窗口截图：它在前台时 key alt+printscreen，再 open 画图，key ctrl+v，save C:\目录\图.png，存下来的就只有那个窗口");
            tip(@"(?:网页|https?:)[^。；]*(?:PDF)|PDF[^。；]{0,12}(?:网页|https?:)", @"网页存成 PDF：open Edge 网址，key ctrl+p，click 打印，save C:\目录\名字.pdf");
            tip(@"PDF", @"PDF 里的文字不用打开就能读：read C:\目录\文件.pdf 为 {甲}；一批 PDF 各抄几项写 extract 列1,列2 from C:\目录\*.pdf 为 {表}");
            tip("重复|一模一样|(?:一样|相同|同样)的?(?:文件|图片|照片|内容)|内容(?:都|完全)?(?:一样|相同)", @"找内容一样的文件：read C:\目录 为 {甲}，会多出 指纹、相同数、组内第几（按文件名排）三列，多余的就是 data rows {甲} where 组内第几 > 1 sort 名称 为 {多余}，再 move C:\目录\{多余.名称} -> 文件夹");
            tip("排班|轮流|轮值|轮班|值班|值日|每天(?:安排)?[一1]个?人", "排日期、排班：data dates 2027-01-04 到 2027-01-15 不含周末 轮流 {人} 为 {表}，日期、星期和轮到谁都排好了，不要自己一天天写");
            tip(@"字幕|\.srt|\.lrc|\.vtt|时间轴", @"整篇的时间一起提前或推后：read C:\目录\片.srt 为 {甲}，data shift {甲} -2.5 秒 为 {乙}，再 type {乙}");
            return l.Count == 0 ? "" : "\n这件事用得上的做法：\n- " + string.Join("\n- ", l) + "\n";
        }
    }
}
