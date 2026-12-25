using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Yanzi
{
    /// <summary>
    /// Once the answer is known, it only has to be written down: Notepad, the words, the file. That takes more than a second, and the program makes sure of every letter by itself.
    /// So the large model judges the answer meanwhile, from what it rests on. When the file turns out any different from what was judged, or the judgement is not a plain yes, the usual check is made as if this one had never been.
    /// </summary>
    sealed partial class Pilot
    {
        sealed class Draft { public volatile string Path, Text; public string Lacks, Claim; public Task Said; }

        readonly List<string> outline = new List<string>(); readonly ManualResetEventSlim drawn = new ManualResetEventSlim(); int taken;       // the plan as far as it is written, whether that is all of it, and how many of its steps have been used

        /// <summary>The next step of the plan, as far as it is written by now. opened: what the wish itself has opened just before.</summary>
        Act Peek8(string opened)
        {
            string[] all; lock (outline) all = outline.ToArray(); var acts = all.SelectMany(Grammar.Split).Where(l => l.Trim().Length > 0 && !l.Trim().StartsWith("```", StringComparison.Ordinal)).Select(Grammar.Parse).ToList(); int k = opened == null ? taken : acts.Count > 0 && acts[0] != null && acts[0].Verb == "open" ? body.Leads(acts[0].Target) == body.Leads(opened) ? 1 : -1 : 0; return k >= 0 && k < acts.Count ? acts[k] : null;
        }

        /// <summary>What is left of the plan, or null when it is still being written.</summary>
        List<Act> Left(int from)
        {
            if (!drawn.Wait(2500)) return null; string[] all; lock (outline) all = outline.ToArray(); var acts = all.SelectMany(Grammar.Split).Where(l => l.Trim().Length > 0 && !l.Trim().StartsWith("```", StringComparison.Ordinal)).Select(Grammar.Parse).ToList(); return acts.Any(a => a == null) || from > acts.Count ? null : acts.Skip(from).ToList();
        }

        /// <summary>now: the step that is about to be carried out. rest: that one and all that come after it. Null when it is not the beginning of writing the answer down.</summary>
        Draft Sooner(string goal, Act now, Func<List<Act>> rest)
        {
            if (brain == null || now.Verb != "open" || Apps.Exe(now.Target.Trim()) != "notepad" || body.Loose.Count > 0) return null;
            var picture = eye.Now(); weighed = Kept(); changed0 = body.Changed(); string did = Did8(past), notes = string.Join("；", body.Notes), kept = weighed + body.Nests8(); Unshown(goal, did, notes, picture); var d = new Draft();
            d.Said = Task.Run(() =>
            {
                var steps = rest(); if (steps == null || steps.Count < 3) return; string path, text = body.Draft(steps, out path); if (text == null || !Meant(goal, path)) return; d.Path = path; d.Text = text; string claim = steps.Last().Verb == "done" ? steps.Last().Text : "", absent = body.Absent(path), flat = text.Replace("\n", "⏎");
                string ask = "用户的目标：" + goal + "\n操作的人说：" + (claim.Trim().Length > 0 ? claim : "做完了") + "\n做过的动作：\n" + did + "\n- 打开记事本，写入下面的内容，保存为 " + path + " → 正在做。程序会逐字核对磁盘上的文件，写错了会重来，所以打开记事本、写入和保存都当作已经做到，这个文件现在还没有是正常的" + (notes.Length > 0 ? "\n记下的内容：" + notes : "") +
                    string.Concat(steps.SkipWhile(x => x.Verb != "save").Skip(1).Where(x => x.Verb != "done").Select(x => "\n- 接着马上做：" + x.Raw + " → 程序会核对，没做成会停下来，这里当作已经做到")) + "\n要写进 " + path + " 的内容，逐字是（⏎ 是换行），一共 " + text.Split('\n').Length + " 行：「" + (flat.Length > 1200 ? flat.Substring(0, 800) + "」……结尾「" + flat.Substring(flat.Length - 300) : flat) + "」" + body.Compared(text) + (Sums.Proof(goal).Length > 0 ? "\n目标里的算式，程序精确算过：" + Sums.Proof(goal) + "。写进去的数和它对不上，就是按错了，算没做到。" : "") + absent + kept +
                    "\n图是写文件之前的屏幕，用来核对答案的依据，里面当然还没有记事本。" + Demands();
                string no = Verdict(new object[] { Brain.Picture(Eye.Jpeg(Seen(picture), 1280, 70, false)), Brain.Words(ask) }, ref claim); d.Lacks = no; d.Claim = claim;
            });
            return d;
        }

        /// <summary>The judgement that was made meanwhile, when it is a yes and the file holds exactly what was judged. Otherwise null.</summary>
        Task<string[]> Judged(Draft d)
        {
            if (d == null) return null; long t = Clock.Ms; while (d.Text == null && !d.Said.IsCompleted) Thread.Sleep(5); if (d.Text == null) return null;
            if (body.Loose.Count > 0 || !body.Wrote(d.Path, d.Text)) { log.Add("ready", "the file is not what was judged"); return null; }
            try { d.Said.Wait(); } catch (AggregateException) { return null; } log.Add("ready", d.Lacks == null ? "judged while it was written" : "judged, and doubted: " + d.Lacks, "waited", Clock.Ms - t); if (d.Lacks == null) return d.Claim != null ? Task.FromResult(new[] { null, d.Claim }) : null;
            return missing.IsMatch(d.Lacks) ? null : Task.FromResult(new[] { d.Lacks, d.Claim ?? "" });       // that the file is not there yet is no fault. Everything else it said about the words themselves holds: they are the same now
        }

        static readonly Regex missing = new Regex(@"(?:没有?|未|不|无)[^，。；]{0,8}(?:生成|存在|创建|建好|保存|存到|存好|存入|另存|找到|此文件|该文件|落盘)|打开记事本", RegexOptions.IgnoreCase);

        static string Demands()
        {
            return "今天是 " + DateTime.Now.ToString("yyyy-MM-dd") + "，你记忆里的版本号、价格、日期多半已经过时，不要拿它们去怀疑画面和记下的内容。\n把目标拆成几条要求，每条一行：要求 → 实际（写你在图里看到了什么，或者照抄文件内容、记下的内容；答案和依据对不上、写成了占位的字、或者没有依据，都算没做到；要写的那个文件里除了目标要的那一项还多出别的内容，也算没做到；统计出来的数，目标里的条件（哪一类、哪段时间、什么状态）都要在算它的那一步里用上，少用一个就算没做到；文件夹里本来就有的别的文件、本来就开着的窗口都不算多余，绝不要求删掉；目标给了写法的例子或说了只写什么，前后多出一个词也算没做到；界面上的叫法和目标不同、但说的明显是同一个东西，算做到，在 OK 那句里说明叫法不同）。打开了哪个程序或网址、存到了哪里这类过程，做到了就不用写，没做到才写。最多 4 行，每行不超过 25 字，「→」后面只抄关键的那个数、文字或变化。\n最后一行：全部做到就写 OK：加一句给用户看的结果（答案、数字），否则写 没完成：还差什么。";
        }
    }
}
