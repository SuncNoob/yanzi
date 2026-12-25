using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace Yanzi
{
    /// <summary>
    /// A talk from a file, for trying it out without the bird: the same desk and the same lead as at home. A line is said as soon as nothing is being done.
    /// "@2.5 words" is said two and a half seconds after the last wish, into the middle of the work; "@+3 words" three seconds after whatever came before it. "!command" is what the person does with their own hands. "~words": the card with the last answer has been put away before.
    /// </summary>
    static class Talk
    {
        public static int Run(string file, string seconds)
        {
            var brain = Access.Brain(); if (brain == null) { Console.WriteLine("no model address or key yet"); return 2; } int most; int.TryParse(seconds, out most); Person.Watch();
            var todo = new BlockingCollection<Action>(); var desk = new Desk(null); long t0 = Clock.Ms, wished = t0, last = t0, idle = t0; Job over = null; Ending ended = null; Action<string> note = x => Console.WriteLine("# " + ((Clock.Ms - t0) / 1000.0).ToString("0.0") + " " + x);
            var lead = new Lead(desk, new Apps(), null, Access.Folder, todo.Add) { Brain = brain, MostSeconds = most, Loud = true, AskPerson = Player.Here() };
            lead.Taken = (j, w) => note("理解成：" + w); lead.Ended = (j, e) => { over = j; ended = e; note("「" + j.Short() + "」" + j.State); Console.WriteLine((e.Ok ? "完成：" : "没有完成：") + e.Text + (e.Next != null ? "\n建议：" + e.Next : "")); if (j.Pilot != null) Console.WriteLine(j.Pilot.Runs); };
            Person.Halt += () => todo.Add(() => { if (lead.Now != null) lead.Rest(false, null); else Environment.Exit(1); }); var lines = File.ReadAllLines(file, Encoding.UTF8).Select(x => x.Trim('\uFEFF', ' ')).Where(x => x.Length > 0).ToList(); int at = 0;
            Action<string> say = words =>
            {
                bool closed = words[0] == '~'; if (closed) words = words.Substring(1).Trim(); var s = desk.Of(words, lead.Now == null && !closed && desk.Resting().Count == 0 ? over : null); note("他说：" + words + "  ⇒  " + s); last = Clock.Ms; if (!lead.Do(s, IntPtr.Zero, null, null, last)) note("（不用动手）");
            };
            while (true)
            {
                Action a; if (todo.TryTake(out a, 20)) { a(); continue; } bool busy = lead.Now != null || desk.Waiting() != null || lead.After.Count > 0; if (busy) idle = Clock.Ms; if (at >= lines.Count) { if (Clock.Ms - idle > 800) break; continue; }
                string l = lines[at]; if (l[0] == '!') { at++; note("他自己动手：" + l.Substring(1)); using (var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c " + l.Substring(1)) { UseShellExecute = false, CreateNoWindow = true })) if (!p.WaitForExit(20000)) note("没有等到它结束"); last = Clock.Ms; continue; }
                if (l[0] == '@') { int cut = l.IndexOf(' '); bool then = l[1] == '+'; double s = double.Parse(l.Substring(then ? 2 : 1, cut - (then ? 2 : 1)), System.Globalization.CultureInfo.InvariantCulture); if (Clock.Ms - (then ? last : wished) < s * 1000) continue; at++; say(l.Substring(cut + 1).Trim()); continue; }
                if (busy || Clock.Ms - idle < 600) continue; at++; wished = Clock.Ms; say(l); idle = Clock.Ms;
            }
            lead.Leave(); return ended != null && ended.Ok ? 0 : 1;
        }
    }
}
