using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Yanzi
{
    static class Program
    {
        [MTAThread]
        static string Sum6(Sheets s, string q)
        {
            if (Sheets.Rich6(q)) { string x = s.Calc6(q); if (x != null) return x; } try { return s.Rowwise(q) ?? s.Calc6(q) ?? "an ordinary sum"; } catch (Miss) { string x = s.Calc6(q); if (x == null) throw; return x; }
        }
        static int Main(string[] args)
        {
            var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true }; Console.SetOut(output); System.Threading.ThreadPool.SetMinThreads(32, 32);       // a question that another program does not answer keeps its thread, and must not hold up the others
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { try { string to = Path.Combine(Access.Folder, "runs"); Directory.CreateDirectory(to); File.AppendAllText(Path.Combine(to, "意外.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + e.ExceptionObject + "\r\n\r\n", Encoding.UTF8); } catch (IOException) { } catch (UnauthorizedAccessException) { } try { Console.Error.WriteLine(e.ExceptionObject); } catch (IOException) { } System.Diagnostics.Process.GetCurrentProcess().Kill(); };       // the last words, for whoever looks into it. Then out at once: Windows would write the memory of this program to a file, and the key is in there
            string cmd = args.Length > 0 ? args[0] : ""; if (cmd == "" || cmd == "sit") return Home.Run(cmd == "sit" && args.Length > 1 ? args[1] : null);
            if (cmd == "icon" && args.Length > 1) { Badge.Save(args[1]); return 0; }       // yanzi icon <file.ico>: for building only
            if (cmd == "check") { string told; var d = Access.Load(); if (d.Url.Length == 0) { Console.WriteLine("还没有设置网关"); return 2; } var b = Trial.Run(d, out told); Console.WriteLine(told); if (b != null) b.Rest(); return b == null ? 1 : 0; }       // yanzi check: whether the gateway that was set up answers
            using (var eye = new Eye(1280))
            {
                if (cmd == "see")       // yanzi see <file.jpg>: what the model would be shown
                {
                    System.Threading.Thread.Sleep(600); long t = Clock.Ms; var f = eye.Now(); var j = Eye.Jpeg(f, 1280, 72, true); long took = Clock.Ms - t; File.WriteAllBytes(args[1], j);
                    Console.WriteLine("screen {0}x{1}, picture {2}x{3}, grab {4} ms, wait+encode {5} ms, {6} KB", eye.ScreenW, eye.ScreenH, eye.W, eye.H, eye.GrabMs, took, j.Length / 1024); return 0;
                }
                if (cmd == "show") return Pilot.Show(args, eye);       // yanzi show marks, lessons and games, without a model. For developing
                if (cmd == "both" && args.Length > 2)      // yanzi both <table> <file with questions>: what the two ways of answering say, side by side. For developing
                {
                    string kept7 = File.ReadAllText(args[1], Encoding.UTF8).Replace("\r\n", "\n").Trim('\n'); bool list7; int total7; var rows7 = Sheets.Parse(kept7, out list7); foreach (var q in File.ReadAllLines(args[2], Encoding.UTF8).Where(x => x.Trim().Length > 0))
                    {
                        var said = new string[3]; for (int i = 0; i < 3; i++) { var s7 = new Sheets { Text = kept7 }; s7.Add("file", rows7, list7, out total7, true); if (q.Contains("{甲")) { string all7 = s7.Fill("{表格}"); s7.Name("甲", all7); s7.Link("甲"); } try { if (i == 2) s7.Ask6(q); else s7.Only7(q, i == 1); said[i] = s7.Fill(q.StartsWith("rows", StringComparison.Ordinal) || q.Contains(" by ") ? "{表格}" : "{结果}"); } catch (Miss m) { said[i] = "-- " + Scene.Cut(m.Message, 90); } catch (Exception e) { said[i] = "!! " + e.GetType().Name + " " + Scene.Cut(e.Message, 90); } }
                        Console.WriteLine((said[0] == said[1] ? "SAME " : said[0].StartsWith("--", StringComparison.Ordinal) ? "NEW  " : said[1].StartsWith("--", StringComparison.Ordinal) ? "OLD  " : "DIFF ") + q + "\n     old " + said[0] + "\n     new " + said[1] + "\n     now " + said[2]);
                    }
                    return 0;
                }
                if (cmd == "data" && args.Length > 2)      // yanzi data <file> "<question>"…: what `data` answers about a table or a text in a file
                {
                    if (args[1].Contains("*")) { var many = new Sheets(); string dir1 = Path.GetDirectoryName(args[1]); Console.WriteLine(many.Stack("files", new DirectoryInfo(dir1).GetFiles(Path.GetFileName(args[1])).OrderBy(x => x.Name).Select(x => new System.Collections.Generic.KeyValuePair<string, string>(x.Name, File.ReadAllText(x.FullName, Encoding.UTF8).TrimStart('\uFEFF').Replace("\r\n", "\n"))).ToList())); foreach (var q in args.Skip(2)) { string said; try { said = "→ " + many.Ask6(q); } catch (Miss m) { said = "-- " + m.Message; } Console.WriteLine(q + "  " + said + "\n    {结果} " + many.Fill("{结果}") + "\n    {表格} " + many.Fill("{表格}")); } return 0; }
                    string text = File.ReadAllText(args[1], Encoding.UTF8).Replace("\r\n", "\n").Trim('\n'); bool list; int total; var sheets = new Sheets { Text = text }; var rows = Sheets.Parse(text, out list); sheets.Loose = rows == null; if (rows != null) sheets.Add(args[1].EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ? "file.csv" : "file", rows, list, out total, true); var each = rows == null || list ? (Sheets.Blocks(text) ?? Sheets.Shelf(text) ?? Sheets.Feed(text)) : null; if (each != null) { sheets.Add("file", each, false, out total, true); sheets.Nameless(); sheets.Loose = false; } if (File.Exists(args[1] + ".2")) sheets.Add("file2", Sheets.Parse(File.ReadAllText(args[1] + ".2", Encoding.UTF8).Replace("\r\n", "\n").Trim('\n'), out list), list, out total, true);
                    if (args.Skip(2).Any(x => x.Contains("{甲"))) { string all1 = sheets.Fill("{表格}"); sheets.Name("甲", all1); sheets.Link("甲"); }       // the way `read … 为 {甲}` leaves it
                    foreach (var q0 in args.Skip(2))
                    {
                        string q = q0; sheets.Exact = text; if (q.StartsWith("goal ", StringComparison.Ordinal)) { sheets.Goal = q.Substring(5); continue; } if (q.StartsWith("type ", StringComparison.Ordinal)) { string typed; try { typed = "→ " + sheets.Quoted(sheets.Fill(sheets.Rowed1(q.Substring(5), true))); } catch (Miss m) { typed = "-- " + m.Message; } Console.WriteLine(q0 + "  " + typed); continue; }
                        if (q.StartsWith("check ", StringComparison.Ordinal)) { var two = q.Substring(6).Split(new[] { " || " }, 2, StringSplitOptions.None); Console.WriteLine(q0 + "  → " + (sheets.Crossed(two[1], two[0], true) ?? "nothing wrong")); continue; }
                        var name1 = System.Text.RegularExpressions.Regex.Match(q, @"^((?:then )?(?:data|calc) .*\S)\s+为\s*\{([^{}]+)\}$"); if (name1.Success && !q.StartsWith("calc ", StringComparison.Ordinal)) q = name1.Groups[1].Value; q = System.Text.RegularExpressions.Regex.Replace(q, "^(then )?data ", "$1"); if (!q.StartsWith("then ", StringComparison.Ordinal)) sheets.Afresh(); string said; try { said = "→ " + (q.StartsWith("calc ", StringComparison.Ordinal) ? Sum6(sheets, q.Substring(5)) : q == "each" || q.StartsWith("each ", StringComparison.Ordinal) ? string.Join("；", sheets.Turns("", q.Length > 5 ? q.Substring(5).Trim() : null).Select(x => x.Name + "：" + string.Join("|", x.Values.Select(v => v.Key + "=" + v.Value)))) : sheets.Ask6(q.StartsWith("then ", StringComparison.Ordinal) ? q.Substring(5) : q)); } catch (Miss m) { said = "-- " + m.Message; } if (name1.Success && !q0.StartsWith("calc ", StringComparison.Ordinal) && said.StartsWith("→", StringComparison.Ordinal)) sheets.Call6(name1.Groups[2].Value, q); string got; try { got = sheets.Fill("{结果}"); } catch (Miss m) { got = "?? " + m.Message; } string whole; try { whole = sheets.Fill("{表格}"); } catch (Miss m) { whole = "?? " + m.Message; } Console.WriteLine(q0 + "  " + said + "\n    {结果} " + got + "\n    {表格} " + whole); } return 0;
                }
                if (cmd == "pdf" && args.Length > 1) { foreach (string x in args.Skip(1).SelectMany(p => p.Contains("*") ? Directory.GetFiles(Path.GetDirectoryName(p), Path.GetFileName(p)) : new[] { p })) { long t = Clock.Ms; string s = Pdf.Text(File.ReadAllBytes(x)); Console.WriteLine("== {0}  {1} ms, {2}", Path.GetFileName(x), Clock.Ms - t, s == null ? "no words" : s.Length + " signs"); if (s != null) Console.WriteLine((s.Length > 1500 ? s.Substring(0, 1500) + "…" : s).Replace("\t", " <TAB> ")); } return 0; }      // yanzi pdf <files>: the words in them
                if (cmd == "desk" && args.Length > 1) return Desk.Table(args[1]);      // yanzi desk <file with words>: which of the last jobs they mean, and what is to be done with it
                if (cmd == "known" && args.Length > 1) { Proved.Table(args[1]); return 0; }      // yanzi known <file>: a wish, its steps and another wish. Which steps the second one gets without anybody thinking
                if (cmd == "straight" && args.Length > 1) { Straight.Table(args[1]); return 0; }      // yanzi straight <file with wishes>: which of them need no thought, and what is done then
                if (cmd == "first" && args.Length > 1) { foreach (var g in File.ReadAllLines(args[1], Encoding.UTF8)) Console.WriteLine((Body.Evident(g) ?? "-") + "  <  " + (g.Length > 70 ? g.Substring(0, 70) : g)); return 0; }      // yanzi first <file with goals>: which step each of them begins with by itself
                if (cmd == "rest" && args.Length > 1) { using (var log = new Log(Path.Combine(Path.GetTempPath(), "yanzi-rest"), false)) foreach (var one in File.ReadAllText(args[1], Encoding.UTF8).Replace("\r\n", "\n").Split(new[] { "\n===\n" }, StringSplitOptions.RemoveEmptyEntries)) { var r0 = new Reader(); Console.WriteLine(new Pilot(eye, r0, new Body(eye, r0, new Apps()), null, log).Rest5(one.Trim('\n').Split('\n'))); } return 0; }      // yanzi rest <file>: what is left of a plan once some of it is done; touches nothing
                if (cmd == "like" && args.Length > 2) { Console.WriteLine(Recast.Day(args[1], args[2]) ?? "-"); return 0; }      // yanzi like <date> <example>: the date written the way the example is
                var reader = new Reader();
                if (cmd == "read")      // yanzi read: the front window as text
                {
                    reader.Read(3000); var s = reader.Read(3000, true); Console.WriteLine(s.Describe(eye.ScreenW, eye.ScreenH, 120)); if (args.Length > 1) { string w = reader.Whole(3000) ?? "(no text)"; Console.WriteLine("whole: " + w.Replace("\r", "\\r").Replace("\n", "\\n")); } if (args.Length > 1) foreach (var i in s.Away) Console.WriteLine("away {0}「{1}」 {2}", i.Kind, i.Name, i.Box); Console.WriteLine("{0} items in {1} ms", s.Items.Count, s.Ms); return 0;
                }
                if (cmd == "grow")      // yanzi grow <line>: carries out one line, then says how much text and how many rows the page has hands over, for six seconds
                {
                    var body = new Body(eye, reader, new Apps()) { Free = true }; var o = body.Do(Grammar.Parse(args[1])); Console.WriteLine("{0} ms {1}", o.Ms, o.Note); long t0 = Clock.Ms;
                    while (Clock.Ms - t0 < 6000) { long t = Clock.Ms; string w = reader.Whole(1500000); long m = Clock.Ms; var g = reader.Grids(); Console.WriteLine("{0,5}: text {1} in {2} ms, tables {3} in {4} ms", t - t0, w == null ? -1 : w.Length, m - t, string.Join(",", g.Select(x => x.Count)), Clock.Ms - m); System.Threading.Thread.Sleep(150); } return 0;
                }
                if (cmd == "split")     // yanzi split <file>: how written lines are understood; touches nothing
                { foreach (var line in File.ReadAllLines(args[1])) { Console.WriteLine(line); foreach (var part in Grammar.Split(line)) { var a = Grammar.Parse(part); Console.WriteLine("    " + (a == null ? "?? " + part : a.Verb + " | " + a.Target + " | " + a.To + " | " + a.Text + " | " + a.Expect)); } } return 0; }
                if (cmd == "do")        // yanzi do <file> [strict]: carries out written lines, with no model
                {
                    Pulse.Begin(); Pulse.Fine(true); for (long w0 = Clock.Ms; !eye.Told && Clock.Ms - w0 < 1000; ) System.Threading.Thread.Sleep(5); Meter.Begin(); var body = new Body(eye, reader, new Apps()) { Free = args.Length < 3 }; long t0 = Clock.Ms, begun = Clock.Ms; bool ok = true; var me = System.Threading.Thread.CurrentThread; new System.Threading.Thread(() => { long told = 0; while (true) { System.Threading.Thread.Sleep(500); if (Clock.Ms - begun > 7000 && told != begun) { told = begun; Console.WriteLine("       stuck for 7 s: " + Pilot.Stack(me)); } } }) { IsBackground = true }.Start();
                    var script1 = File.ReadAllLines(args[1], Encoding.UTF8).SelectMany(l => l.StartsWith("goal ", StringComparison.Ordinal) ? new[] { l } : Grammar.Split(l).ToArray()).ToList(); for (int n1 = 0; n1 < script1.Count; n1++)
                    {
                        string line = script1[n1];
                        if (line.StartsWith("goal ", StringComparison.Ordinal)) { body.Goal = line.Substring(5).Trim(); continue; } bool may = line.StartsWith("~ ", StringComparison.Ordinal);       /* ~ in front: this one may go wrong */ var a = Grammar.Parse(may ? line.Substring(2) : line); if (a == null) { if (line.Trim().Length > 0) Console.WriteLine("?? " + line); continue; }
                        if (a.Verb == "look") { foreach (var w in Windows.All().Take(9)) Console.WriteLine("   {0}{1} {2} [{3}] {4} {5}", w.Handle == Native.GetForegroundWindow() ? "FRONT " : "", w.App, w.Class, w.Title, w.Box, w.Popup ? "popup" : ""); if (Environment.GetEnvironmentVariable("YANZI_COUNT") != null) { Console.WriteLine("   " + reader.Count(Native.GetForegroundWindow())); Native.EnumChildWindows(Native.GetForegroundWindow(), delegate(IntPtr h, IntPtr l) { var w = Windows.Describe(h); if (Native.IsWindowVisible(h) && w.Box.Width > 30 && w.Box.Height > 14) Console.WriteLine("     child {0} {1} in {2}: {3}", w.Class, w.Box, Windows.Describe(Native.GetAncestor(h, 1)).Class, reader.Count(h).Split('\n')[0]); return true; }, IntPtr.Zero); } Console.WriteLine(reader.Read(1500).Describe(eye.ScreenW, eye.ScreenH, 60)); continue; }
                        if (a.Verb == "ask") { for (int i = 0; i < 24; i++) { System.Threading.Thread.Sleep(125); var c = new Native.CURSORINFO { size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.CURSORINFO)) }; Native.GetCursorInfo(ref c); if (i % 4 == 0) Console.WriteLine("   last moved {0} ms ago, now {1} cells, cursor {2} flags {3}, wait is {4}, hung {5}", Clock.Ms - eye.MovedAt, eye.Latest.Moved, c.cursor, c.flags, Native.LoadCursor(IntPtr.Zero, new IntPtr(32514)), Native.IsHungAppWindow(Native.GetForegroundWindow())); } continue; }
                        if (a.Verb == "done") { Console.WriteLine("done " + a.Text); break; }
                        if (a.Verb == "open" && !body.Free) body.Awaits(script1.Skip(n1 + 1).Select(x => Grammar.Parse(x.StartsWith("~ ", StringComparison.Ordinal) ? x.Substring(2) : x)).Where(x => x != null)); begun = Clock.Ms; Meter.Step(a.Verb); body.Seen = null; if (!body.Free) body.Witness(body.Scene = reader.Read(900, true)); var o = a.Verb == "next" ? body.Others(a, x => { var r1 = body.Do(x); Console.WriteLine("       {0,5} ms  {1}  {2}{3}", r1.Ms, r1.Ok && !r1.Break ? "ok" : "--", x.Raw, r1.Note.Length > 0 ? "  → " + r1.Note : ""); return r1; }, () => false) : body.Do(a); Meter.Done(o.Ok); string of1 = Meter.Of((int)(Clock.Ms - begun)); Console.WriteLine("{0,5} ms  {1}  {2}{3}  [{4}]", o.Ms, o.Ok && !o.Break ? "ok" : "--", a.Raw, o.Note.Length > 0 ? "  → " + o.Note : "", of1);
                        if ((!o.Ok || o.Break) && !may) { ok = false; break; }
                    }
                    string debt = body.Owed(); if (debt != null) Console.WriteLine("owed: " + debt); body.Leave(); string where1; Meter.Told(out where1); Console.WriteLine("total {0} ms", Clock.Ms - t0); Console.WriteLine("meter " + where1); Console.WriteLine("eye {0}, one look {1} ms", eye.Told ? "told by Windows" : "copies the screen", eye.GrabMs); return ok ? 0 : 1;
                }
                if (cmd == "dry" && args.Length > 1) return Dry.Run(args[1], args.Skip(2).ToArray(), eye, reader);       // yanzi dry <cases> [name …]: for developing only
                if (cmd == "probe" && args.Length > 2)       // yanzi probe <in> <out>: for measuring only. Every text file in there is a question: lines "deep|fast", "think 500", "most 900", "image <path>", an empty line, then the words
                {
                    var brain = Access.Brain(); if (brain == null) { Console.WriteLine("no model address or key yet"); return 2; } Directory.CreateDirectory(args[2]); int at = 3; if (args.Length > 3) int.TryParse(args[3], out at);
                    System.Threading.Tasks.Parallel.ForEach(new DirectoryInfo(args[1]).GetFiles("*.txt").OrderBy(x => x.Name), new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = at }, f =>
                    {
                        var all = File.ReadAllText(f.FullName, Encoding.UTF8).Replace("\r\n", "\n"); int cut = all.IndexOf("\n\n", StringComparison.Ordinal); string model = brain.Deep; int think = 0, most = 900; var parts = new System.Collections.Generic.List<object>(); foreach (var h in all.Substring(0, cut).Split('\n')) { var w = h.Split(new[] { ' ' }, 2); if (w[0] == "fast") model = brain.Fast; else if (w[0] == "think") think = int.Parse(w[1]); else if (w[0] == "most") most = int.Parse(w[1]); else if (w[0] == "image") parts.Add(Brain.Picture(File.ReadAllBytes(w[1].Trim()))); }
                        parts.Add(Brain.Words(all.Substring(cut + 2))); var r = brain.Ask(model, new[] { Brain.Turn("user", parts.ToArray()) }, most, null, System.Threading.CancellationToken.None, false, think); File.WriteAllText(Path.Combine(args[2], f.Name), "first " + r.First + " ms, total " + r.Total + " ms, in " + r.In + ", out " + r.Out + "\n\n" + (r.Error ?? r.Text), new UTF8Encoding(false)); Console.WriteLine("{0}: {1} ms, out {2}{3}", f.Name, r.Total, r.Out, r.Error == null ? "" : " ERROR " + r.Error);
                    }); brain.Rest(); return 0;
                }
                if (cmd == "ideas" && args.Length > 2) { var brain = Access.Brain(); if (brain == null) { Console.WriteLine("no model address or key yet"); return 2; } brain.Prepare(); Pilot.Ideas(brain, args[1], args[2]); brain.Rest(); return 0; }       // yanzi ideas <goals> <out>: for developing only
                if (cmd == "sorts" && args.Length > 2) { var brain = Access.Brain(); if (brain == null) { Console.WriteLine("no model address or key yet"); return 2; } brain.Prepare(); Pilot.Sorts(brain, args[1], args[2]); brain.Rest(); return 0; }       // yanzi sorts <goals> <out>: for developing only
                if (cmd == "second" && args.Length > 1) { var brain = Access.Brain(); if (brain == null) { Console.WriteLine("no model address or key yet"); return 2; } brain.Prepare(); Pilot.Replay(brain, args[1]); brain.Rest(); return 0; }       // yanzi second <file>: for measuring only
                if (cmd == "hear" && args.Length > 1)       // yanzi hear <file.wav>: what a spoken goal is understood as
                {
                    var brain = Access.Brain(); if (brain == null) { Console.WriteLine("no model address or key yet"); return 2; } brain.Prepare(); System.Threading.Thread.Sleep(1500); long t = Clock.Ms; string error, words = brain.Hear(File.ReadAllBytes(args[1]), out error); Console.WriteLine(error ?? words); Console.WriteLine("{0} ms", Clock.Ms - t); brain.Rest(); return error == null ? 0 : 1;
                }
                if (cmd == "plain" && args.Length > 1)      // yanzi plain "<goal>" [seconds]: for measuring only, the usual way
                {
                    var brain = Access.Brain(); if (brain == null) { Console.WriteLine("no model address or key yet"); return 2; } int most;
                    using (var log = new Log(Path.Combine(Access.Folder, "runs"), true))
                    using (var stop = new System.Threading.CancellationTokenSource())
                    { var body = new Body(eye, reader, new Apps()); Person.Watch(); Person.Halt += stop.Cancel; var end = Plain.Run(args[1], args.Length > 2 && int.TryParse(args[2], out most) ? most : 300, eye, body, brain, log, stop.Token); Console.WriteLine((end.Ok ? "完成：" : "没有完成：") + end.Text); Console.WriteLine(log.Folder); return end.Ok ? 0 : 1; }
                }
                if (cmd == "run" && args.Length > 1)        // yanzi run "<goal>" [seconds]
                {
                    var brain = Access.Brain(); if (brain == null) { Console.WriteLine("no model address or key yet"); return 2; }
                    using (var log = new Log(Path.Combine(Access.Folder, "runs"), true))
                    {
                        var body = new Body(eye, reader, new Apps()); var pilot = new Pilot(eye, reader, body, brain, log) { Ways = new Routes(Path.Combine(Access.Folder, "routes.jsonl")) }; int most; Person.Watch(); Person.Halt += pilot.Stop; var perch = Perch.Up(r => eye.Hide = r); if (perch != null) pilot.Say = w => perch.Set(Mood.Working, w); if (args.Length > 2 && int.TryParse(args[2], out most)) pilot.MostSeconds = most;
                        pilot.AskPerson = Player.Here(); var end = pilot.Run(args[1]); Console.WriteLine((end.Ok ? "完成：" : "没有完成：") + end.Text + (end.Next != null ? "\n建议：" + end.Next : "")); Console.WriteLine(log.Folder); if (end.Ok && !end.Thought) pilot.Learn(args[1], end.Seconds); return end.Ok ? 0 : 1;
                    }
                }
                if (cmd == "talk" && args.Length > 1) return Talk.Run(args[1], args.Length > 2 ? args[2] : "");      // yanzi talk <file> [seconds]: what is said in it, one after the other, as in a talk
                if (cmd == "peek" && args.Length > 1) { foreach (var p in args.Skip(1).SelectMany(a => File.Exists(a) || Directory.Exists(a) || a.StartsWith("http", StringComparison.Ordinal) ? new[] { a } : Paper.Named(a).DefaultIfEmpty(a))) { long t = Clock.Ms; try { if (p.StartsWith("http", StringComparison.Ordinal)) { var w = Look.At(p, System.Threading.CancellationToken.None); Console.WriteLine(w == null ? "nothing" : w.Title + "\n" + Scene.Cut(w.Text, 1500)); } else if (p.StartsWith("search ", StringComparison.Ordinal)) foreach (var w in Look.For(p.Substring(7), 5, 600, System.Threading.CancellationToken.None)) Console.WriteLine((w.Flaw == null ? "" : "[" + w.Flaw + "] ") + w.Title + " | " + w.Url + "\n    " + (w.Text.Length > 0 ? w.Text : "(only) " + w.Said).Replace("\n", " / ")); else if (p.StartsWith("space ", StringComparison.Ordinal)) Console.WriteLine(Stuff.Space(p.Substring(6), 9000)); else { var s = Paper.Of(p, null); s.Name = "甲"; Console.WriteLine(s.Told(6000)); if (args.Contains("-pictures")) for (int i = 0; i < s.Shown.Count; i++) File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "yanzi-peek-" + i + ".jpg"), s.Shown[i]); } } catch (Miss m) { Console.WriteLine("-- " + m.Message); } Console.WriteLine("   ({0} ms)\n", Clock.Ms - t); } return 0; }       // yanzi peek <file, folder, address, "search …", "space C:\"> …: what can be told about it without a model
                Console.WriteLine("yanzi run \"<goal>\" [seconds] | see <file.jpg> | read | do <file>"); return 2;
            }
        }
    }
}
