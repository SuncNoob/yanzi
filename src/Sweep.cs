using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Yanzi
{
    /// <summary>
    /// The end of a job: what was asked for lies there, and nothing else. Windows that were only opened on the way are shut the way a person shuts them, files that were only needed on the way go into the recycle bin.
    /// What the person had open, what they have worked in meanwhile, and what they asked to see stays. Nothing is forced: a window that asks whether to save something stays open, and they hear of it.
    /// </summary>
    sealed partial class Pilot
    {
        HashSet<IntPtr> stood10 = new HashSet<IntPtr>(); HashSet<IntPtr> lately10; long struck10; readonly HashSet<IntPtr> ours10 = new HashSet<IntPtr>();       // what was open before; what was open after the last step; what came up while this program was at work
        static HashSet<IntPtr> Tops10() { var o = new HashSet<IntPtr>(); Native.EnumWindows(delegate(IntPtr h, IntPtr l) { if (Native.IsWindowVisible(h) && Native.GetWindow(h, 4) == IntPtr.Zero) o.Add(h); return true; }, IntPtr.Zero); return o; }
        void Stand10() { stood10 = Tops10(); lately10 = stood10; struck10 = Person.Struck; ours10.Clear(); }
        /// <summary>After each step, and before the next: windows that have come up without the person having pressed anything are ours.</summary>
        void New10(bool surely)
        {
            if (lately10 == null) return; var now = Tops10(); long struck = Person.Struck; if (surely || struck == struck10) foreach (var h in now) if (!lately10.Contains(h) && !stood10.Contains(h)) ours10.Add(h); lately10 = now; struck10 = struck;
        }

        static readonly Regex stay10 = new Regex("别关|不要关|不用关|先不关|留着|开着|放着|保持打开"), parts10 = new Regex("[，,。；;！!？?\\n]+|然后|接着|最后|之后|并且|同时"),
            strong10 = new Regex("多少|什么|哪[个些里儿]|吗|几[个条点号时]|怎么|为什么|谁|是否|有没有|总结|概括|归纳|整理|汇总|对比|比较|分析|列出|告诉我|提取|统计|收集|写[成到个一份进入]|写(?:一?[下篇])|做[成个份一]|生成|导出|存[到成为进下]|保存|记[到下录在]|翻译|转成", RegexOptions.IgnoreCase),
            weak10 = new Regex("查|搜|找|读|看看|了解"), show10 = new Regex("打开|启动|运行|给我看|让我看|我要看|显示|播放|放(?:一?[首段个部集]|点)|听|切到|切换到|停在|翻到|跳到|登[录陆入]|填|提交|下单|购物车|结账|预[约订]|报名|订[票餐酒座]|买|付款|发(?:给|送|布|帖|微信|消息|邮件|出|一)|回复|评论|点赞|收藏|关注|设置|设[成为]|调[到成高低大小]|开启|关闭|玩|陪|下[一盘棋]|棋|讲|教|标[注出]|圈|指给|^\\s*(?:open|play|show)\\b", RegexOptions.IgnoreCase),
            there10 = new Regex("页面[上里]|网页[上里]|屏幕上|浏览器里|窗口里|已经?(?:帮你|给你|为你)?(?:打开|填|登录|停)|打开了|停在|请你?(?:登录|扫码|确认|点)|需要你|等你|你来(?!的)|扫码"),
            wall11 = new Regex("^(?:访问异常|百度安全验证|安全验证|人机验证|验证码|Just a moment|Attention Required)", RegexOptions.IgnoreCase) /* a page that only wants proof that he is a person */, search10 = new Regex("百度一下|百度搜索|_百度|\\s-\\s搜索|必应|\\bBing\\b|Google\\s*(?:搜索|Search)|搜狗搜索|360搜索|\\s-\\s検索|\\s-\\sSearch\\b", RegexOptions.IgnoreCase), engines10 = new Regex("百度|必应|谷歌|搜狗|google|bing|搜索", RegexOptions.IgnoreCase), unsaved10 = new Regex(@"^\s*[*●•]|^(?:未命名|无标题|Untitled|文档\s?\d+|工作簿\s?\d+|演示文稿\s?\d+|Document\d+|Book\d+)", RegexOptions.IgnoreCase);
        /// <summary>What is wanted in the end: something to be read or a file (false), or a window that is to stand there (true).</summary>
        internal static bool Wants10(string wish, bool files, string answer)
        {
            wish = Regex.Replace(wish ?? "", @"https?://\S+|[A-Za-z]:\\[^\s，。；]+|[「“""《][^」”""》]*[」”""》]", "□"); foreach (var p in parts10.Split(wish).Reverse()) { if (strong10.IsMatch(p)) return false; if (show10.IsMatch(p)) return true; if (weak10.IsMatch(p)) return !files && (answer ?? "").Trim().Length < 20; } return !files;
        }

        /// <summary>Shuts what was only opened on the way. Gives what could not be shut, in words for the person, or null.</summary>
        string Sweep10(string goal, Ending e)
        {
            New10(false); string last = said8.Count > 0 ? said8[said8.Count - 1] : goal, all = goal + "\n" + string.Join("\n", said8); if (stay10.IsMatch(all) || Chalk.Any || ours10.Count == 0) return null; var files = e.Files ?? new List<string>(); string text = e.Text ?? ""; bool stands = Wants10(last, files.Count > 0, text) || files.Count == 0 && Shows11(); IntPtr front = Native.GetForegroundWindow(); while (Native.GetWindow(front, 4) != IntPtr.Zero) front = Native.GetWindow(front, 4); if (Windows.Describe(front).App == "yanzi") front = IntPtr.Zero;
            var open = Windows.All().Where(w => ours10.Contains(w.Handle) && w.App != "yanzi" && !Windows.Shell(w) && !Windows.Bar(w) && !Windows.Notice(w) && w.Title.Length > 0).ToList(); if (front == IntPtr.Zero && open.Count > 0) front = open[0].Handle; bool points = there10.IsMatch(text); var go = new List<Win>(); var kept = new List<string>(); var open9 = new List<string>(); foreach (var w in open)
            {
                string why = Person.In(w.Handle) ? "he worked in it" : looks11.Contains(w.Handle) && !shown11.Contains(w.Handle) && wall11.IsMatch(w.Title) ? null : looks11.Contains(w.Handle) && !shown11.Contains(w.Handle) && search10.IsMatch(w.Title) && (!Shows11() || lesson11 || shown11.Any(Native.IsWindowVisible)) ? null : shown11.Contains(w.Handle) ? "it was opened for him" : unsaved10.IsMatch(w.Title) ? "not saved" : files.Any(f => w.Title.IndexOf(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase) >= 0 || w.App != "explorer" && Path.GetFileNameWithoutExtension(f).Length > 3 && w.Title.IndexOf(Path.GetFileNameWithoutExtension(f), StringComparison.OrdinalIgnoreCase) >= 0) ? "shows what was made" : stands ? w.Handle != front && search10.IsMatch(w.Title) && !engines10.IsMatch(all) ? null : "he wants to see it" : points && w.Handle == front ? "the answer speaks of it" : null; if (why == null) go.Add(w); else { kept.Add(w.Title + " (" + why + ")"); if (why == "not saved" && !stands) open9.Add(w.Title); }
            }
            if (kept.Count > 0) log.Add("kept", string.Join("；", kept.Select(x => Yanzi.Scene.Cut(x, 80)))); if (go.Count > 0 && Directory10()) { log.Add("kept", "a download is still going on"); go.Clear(); } if (go.Count == 0 && open9.Count == 0) return null; long t0 = Clock.Ms; foreach (var w in go) Native.PostMessage(w.Handle, 0x10, IntPtr.Zero, IntPtr.Zero); var left = open9; int gone = go.Count; while (go.Count > 0 && Clock.Ms - t0 < 1500)
            {
                Thread.Sleep(20); go.RemoveAll(w => !Native.IsWindowVisible(w.Handle)); if (go.Count == 0) break; foreach (var w in go.ToList()) { IntPtr ask = Native.GetWindow(w.Handle, 6); if (ask == IntPtr.Zero || ask == w.Handle || !Native.IsWindowVisible(ask) || Native.IsWindowEnabled(w.Handle)) continue; Native.PostMessage(ask, 0x10, IntPtr.Zero, IntPtr.Zero); left.Add(w.Title); gone--; go.Remove(w); }       // it asks about something that is not saved: that is not for us to answer
            }
            foreach (var w in go) { left.Add(w.Title); gone--; } log.Add("swept", gone + " windows" + (left.Count > 0 ? ", still there: " + string.Join("；", left) : ""), "ms", Clock.Ms - t0); return left.Count == 0 ? null : "「" + Yanzi.Scene.Cut(left[0], 30) + "」" + (left.Count > 1 ? "等 " + left.Count + " 个窗口" : "") + "没有关：里面好像有没存的东西，你看一眼";
        }
        static bool Directory10() { try { string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"); return Directory.Exists(d) && Directory.EnumerateFiles(d, "*.crdownload").Any(f => (DateTime.Now - File.GetLastWriteTime(f)).TotalSeconds < 20); } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }

        static readonly Regex several10 = new Regex(@"(?:\d+|[两几二三四五六七八九十]+)\s*(?:个|份|张)\s*(?:文件|图片?|照片|截图|表)|(?:文件|图片?|照片|截图|素材|中间)[^，。]{0,6}(?:在|放|存)"), pictures10 = new Regex(@"\.(?:png|jpe?g|gif|bmp|webp)$", RegexOptions.IgnoreCase), rough10 = new Regex(@"\.(?:png|jpe?g|gif|bmp|webp|txt|csv|tsv|json|html?|md|xml|tmp|log|js|py)$", RegexOptions.IgnoreCase);
        /// <summary>Files that were made on the way to another one, and that neither the wish nor the answer speaks of: into the recycle bin, from where 还原 brings them back. Gives how many.</summary>
        int Bin10(string goal, Ending e)
        {
            var files = (e.Files ?? new List<string>()).Where(File.Exists).ToList(); if (files.Count < 2) return 0; string said = Wished9 + "\n" + goal, all = said + "\n" + (e.Text ?? ""); Func<string, bool> named = f => all.IndexOf(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase) >= 0 || Path.GetFileNameWithoutExtension(f).Length > 2 && all.IndexOf(Path.GetFileNameWithoutExtension(f), StringComparison.OrdinalIgnoreCase) >= 0;
            var end = files.Where(f => named(f) && !rough10.IsMatch(f)).ToList(); Func<string, bool> stem = f => end.Any(x => string.Equals(Path.GetFileNameWithoutExtension(x), Path.GetFileNameWithoutExtension(f), StringComparison.OrdinalIgnoreCase)) && all.IndexOf(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase) < 0; string apart = all; foreach (var f in end) apart = Regex.Replace(apart, Regex.Escape(f), " ", RegexOptions.IgnoreCase); if (end.Count == 0 || stay10.IsMatch(all) || several10.IsMatch(all)) return 0; DateTime done = end.Max(f => File.GetLastWriteTimeUtc(f)); var go = files.Where(f => !end.Contains(f) && (!named(f) || stem(f)) && rough10.IsMatch(f) && Undo.New(f) && File.GetLastWriteTimeUtc(f) <= done && !Regex.IsMatch(said, pictures10.IsMatch(f) ? "图|照片|素材|壁纸|头像|封面|png|jpg" : "(?i)txt|csv|json|html|文本|记事本|网页文件|" + Regex.Escape(Path.GetExtension(f).TrimStart('.'))) && apart.IndexOf(Path.GetFileName(Path.GetDirectoryName(f)) + "\\", StringComparison.OrdinalIgnoreCase) < 0).ToList();
            if (go.Count == 0) return 0; try { if (!Disk.Bin(go)) return 0; } catch (Miss) { return 0; } foreach (var f in go) Undo.Binned(f); log.Add("binned", string.Join("；", go.Select(Path.GetFileName))); foreach (var d in go.Select(Path.GetDirectoryName).Distinct().ToList()) try { if (Undo.New(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch (IOException) { } catch (UnauthorizedAccessException) { } return go.Count;
        }

        /// <summary>After a job that went well.</summary>
        void Tidy10(string goal, Ending e)
        {
            try { int binned = Bin10(goal, e); if (binned > 0) { e.Files = Undo.Files(); e.Text = Then9((e.Text ?? "").TrimEnd(), "\n- 路上用的 " + binned + " 个中间文件进了回收站"); } string left = Sweep10(goal, e); if (left != null) e.Text = Then9((e.Text ?? "").TrimEnd(), "\n- " + left); }
            catch (Exception x) { log.Add("tidy", x.ToString()); }       // what was asked for is done; a window more or less does not spoil it
        }

        static readonly Regex kinds10 = new Regex(@"(?:存|写|做|生成|导出|输出|转|弄|整理|汇总|放|记|排)(?:一?[个份篇张下]|[成到为进入出在]|好|放)+[^，。；！？\n]{0,14}?(?<k>word|docx?|excel|xlsx?|ppt|pptx|pdf|幻灯片|演示文稿)(?!\s*(?:的?(?:大纲|提纲|思路|技巧|内容|模板|公式|教程|方法)|里|中|上))", RegexOptions.IgnoreCase), asking10 = new Regex("怎么|如何|怎样|能不能|可不可以|教我|步骤是");
        /// <summary>A kind of file was asked for, and none of that kind has been made. Says so, or gives null.</summary>
        internal static string Kind10(string wish, IEnumerable<string> made, Func<string, bool> running)
        {
            wish = Regex.Replace(wish ?? "", @"[A-Za-z]:\\\S+", "□"); var m = kinds10.Match(wish); if (!m.Success || asking10.IsMatch(wish)) return null; string k = m.Groups["k"].Value.ToLowerInvariant(), name, ends; string[] apps; if (k.StartsWith("doc", StringComparison.Ordinal) || k == "word") { name = "Word"; ends = "docx?|wps"; apps = new[] { "WINWORD", "wps" }; } else if (k.StartsWith("x", StringComparison.Ordinal) || k == "excel") { name = "Excel"; ends = "xlsx?|xlsm|et|csv"; apps = new[] { "EXCEL", "et" }; } else if (k == "pdf") { name = "PDF"; ends = "pdf"; apps = new string[0]; } else { name = "PPT"; ends = "pptx?|dps"; apps = new[] { "POWERPNT", "wpp" }; }
            return made.Any(f => Regex.IsMatch(f, @"\.(?:" + ends + ")$", RegexOptions.IgnoreCase)) || apps.Any(running) ? null : "他要的是 " + name + " 文件，到现在一个都没有做出来。先把内容写成 text，再 save {名字} 完整路径" + (name == "Word" ? ".docx" : name == "Excel" ? ".xlsx" : name == "PDF" ? ".pdf" : ".pptx") + "；真的做不出来就写 停：说清楚差在哪";
        }
        static readonly Regex lost10 = new Regex(@"[A-Za-z]:\\[^\s，。；、「」“”""*?<>|:：（）()]+?\.[A-Za-z0-9]{2,5}(?![A-Za-z0-9.])"), no10 = new Regex("没有?(?!问题)|不[在存能了]|未|删|回收站|失败|原来的|移走|改名");
        /// <summary>Before the answer goes out: is it the thing that was asked for, and does it lie where the answer says? Null when it does.</summary>
        string Astray10(string goal, string answer)
        {
            var made = Undo.Files(); string kind = Kind10(Wished9.Trim().Length > 0 ? Wished9 : goal, made, a => Windows.All().Any(w => string.Equals(w.App, a, StringComparison.OrdinalIgnoreCase))); if (kind != null) return kind; foreach (var f in made.Where(File.Exists)) if (new FileInfo(f).Length == 0 && Path.GetExtension(f).Length > 0) return Path.GetFileName(f) + " 是空的，里面什么都没有。重新写好再 save"; foreach (var l in (answer ?? "").Split('\n')) { if (no10.IsMatch(l)) continue; foreach (Match m in lost10.Matches(l)) if (!File.Exists(m.Value) && !Directory.Exists(m.Value)) return "答里写的 " + m.Value + " 不在磁盘上" + (made.Count > 0 ? "。真的做出来的是 " + string.Join("、", made.Take(4)) : "，这个文件还没有做出来"); } return null;
        }
    }
}
