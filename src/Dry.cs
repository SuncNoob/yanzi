using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Yanzi
{
    /// <summary>
    /// For developing only: plans for whole tasks are carried out on small real files, and what they write is compared with what it should be. The page of Notepad exists in memory alone,
    /// so no window is needed and dozens of tasks take seconds. Everything else is the very code that runs otherwise.
    /// </summary>
    static class Dry
    {
        public sealed class Sheet { public string Title = ""; public string Text; public bool All; }       // Text: null while no page is open. All: ctrl+a was pressed

        public static Sheet Page;       // null: the screen is real

        public static Win Front(IntPtr h) { bool open = Page.Text != null; return new Win { Handle = h, Title = open ? Page.Title + " - Notepad" : "", Class = open ? "Notepad" : "Dry", App = open ? "Notepad" : "dry", Box = new Rectangle(0, 0, 800, 600), Pid = 1 }; }

        public static Item Focus() { return Page.Text == null ? null : new Item { Kind = "文档", Name = "文本编辑器", Value = Page.Text }; }

        sealed class Case { public string Name, Goal = ""; public readonly List<string> Plan = new List<string>(); public readonly Dictionary<string, List<string>> Files = new Dictionary<string, List<string>>(), Want = new Dictionary<string, List<string>>(); public readonly List<string> Here = new List<string>(), Gone = new List<string>(); public readonly List<KeyValuePair<string, List<string>>> Said = new List<KeyValuePair<string, List<string>>>(); }

        static List<Case> Load(string file)
        {
            var all = new List<Case>(); Case c = null; List<string> into = null; foreach (var l in File.ReadAllLines(file, Encoding.UTF8))
            {
                var m = Regex.Match(l, @"^=== (.+)$"); if (m.Success) { c = new Case { Name = m.Groups[1].Value.Trim() }; all.Add(c); into = null; continue; } if (c == null) continue;
                if (l.StartsWith("goal: ", StringComparison.Ordinal)) { c.Goal = l.Substring(6).Trim(); continue; } m = Regex.Match(l, @"^--- (file|want|here|gone|plan|said)\s*(.*)$"); if (!m.Success) { if (into != null) into.Add(l); continue; } string rel = m.Groups[2].Value.Trim(); into = null;
                switch (m.Groups[1].Value) { case "file": into = c.Files[rel] = new List<string>(); break; case "want": into = c.Want[rel] = new List<string>(); break; case "plan": into = c.Plan; break; case "said": into = new List<string>(); c.Said.Add(new KeyValuePair<string, List<string>>(rel, into)); break;       /* what the model answers to a question with this word in it */ case "here": c.Here.Add(rel); break; case "gone": c.Gone.Add(rel); break; }
            }
            foreach (var x in all) foreach (var l in x.Files.Values.Concat(x.Want.Values).Concat(new[] { x.Plan })) while (l.Count > 0 && l[l.Count - 1].Trim().Length == 0) l.RemoveAt(l.Count - 1); return all;
        }

        /// <summary>yanzi dry &lt;cases&gt; [part of a name …]. What a plan says about D:\ happens in a folder of its own.</summary>
        public static int Run(string file, string[] only, Eye eye, Reader reader)
        {
            int bad = 0, n = 0; long t0 = Clock.Ms; var cases = Load(file); if (only.Length == 1 && Regex.IsMatch(only[0], @"^\d/\d$")) { int k = only[0][0] - '0', of = only[0][2] - '0'; cases = cases.Where((x, i) => i % of == k - 1).ToList(); only = new string[0]; }       // 1/3: every third one
            foreach (var c in cases.Where(x => only.Length == 0 || only.Any(o => x.Name.IndexOf(o, StringComparison.OrdinalIgnoreCase) >= 0)))
            {
                n++; string home = @"C:\yanzi-bench\p\" + Regex.Replace(c.Name, @"\W+", "_"); if (Directory.Exists(home)) Directory.Delete(home, true); Directory.CreateDirectory(home); Func<string, string> real = s => Regex.Replace(s, @"\bD:\\", home.Replace("$", "$$") + "\\");
                foreach (var f in c.Files) { var spec = Regex.Match(f.Key, @"^(?<p>.+?)(?:\s+%(?<k>\d+))?(?:\s+@(?<d>\d{4}-.+))?$"); string p = Path.Combine(home, spec.Groups["p"].Value); Directory.CreateDirectory(Path.GetDirectoryName(p)); if (spec.Groups["k"].Success) using (var fs = File.Create(p)) fs.SetLength(long.Parse(spec.Groups["k"].Value) * 1024); /* so many KB of nothing */ else if (f.Value.Count == 1 && Regex.IsMatch(f.Value[0], @"^#\d+x\d+$")) { var wh = f.Value[0].Substring(1).Split('x').Select(int.Parse).ToArray(); using (var b = new Bitmap(wh[0], wh[1])) b.Save(p, p.EndsWith("png", StringComparison.OrdinalIgnoreCase) ? System.Drawing.Imaging.ImageFormat.Png : System.Drawing.Imaging.ImageFormat.Jpeg); } else File.WriteAllText(p, string.Join("\r\n", f.Value) + "\r\n", new UTF8Encoding(false)); if (spec.Groups["d"].Success) File.SetLastWriteTime(p, DateTime.Parse(spec.Groups["d"].Value, System.Globalization.CultureInfo.InvariantCulture)); }
                Page = new Sheet(); var told = new List<string>(); string halt; long t = Clock.Ms;
                using (var log = new Log(Path.Combine(Path.GetTempPath(), "yanzi-dry", System.Diagnostics.Process.GetCurrentProcess().Id.ToString()), false)) { var body = new Body(eye, reader, new Apps()); var asked = new List<string>(); if (c.Said.Count > 0) body.Think = (q, jpeg, which, most) => { lock (asked) { asked.Add(q); var hit = c.Said.Where(x => q.Contains(x.Key)).ToList(); if (hit.Count == 0) return null; int k = asked.Count(x => x.Contains(hit[0].Key) && hit.Count > 1) - 1; return string.Join("\n", hit[Math.Max(0, Math.Min(hit.Count - 1, k))].Value); } }; var pilot = new Pilot(eye, reader, body, null, log); try { halt = pilot.Dry6(real(c.Goal), c.Plan.Select(real), told); } catch (Exception e) { halt = e.GetType().Name + " " + e.Message + " " + string.Join(" < ", (e.StackTrace ?? "").Split('\n').Take(4).Select(x => x.Trim())); } finally { body.Leave(); } }
                var wrong = new List<string>(); foreach (var w in c.Want) { string p = Path.Combine(home, w.Key), is1 = File.Exists(p) ? Flat(File.ReadAllText(p, Encoding.UTF8)) : null, want = Flat(string.Join("\n", w.Value)); if (is1 != want) wrong.Add(w.Key + (is1 == null ? " is not there" : ": 「" + Scene.Cut(is1.Replace("\n", "⏎"), 420) + "」, want 「" + Scene.Cut(want.Replace("\n", "⏎"), 420) + "」")); }
                foreach (var h in c.Here) if (!File.Exists(Path.Combine(home, h)) && !Directory.Exists(Path.Combine(home, h))) wrong.Add(h + " is not there"); foreach (var g in c.Gone) if (File.Exists(Path.Combine(home, g)) || Directory.Exists(Path.Combine(home, g))) wrong.Add(g + " is still there");
                Page = null; bool fine = wrong.Count == 0 && halt == null; if (!fine) bad++; Console.WriteLine((fine ? "ok     " : wrong.Count == 0 ? "ENDS   " : "WRONG  ") + c.Name + "  " + (Clock.Ms - t) + " ms"); if (fine && only.Length == 0) continue;
                foreach (var l in fine || only.Length > 0 ? told : told.Skip(Math.Max(0, told.Count - 3)).ToList()) Console.WriteLine("       " + Scene.Cut(l.Replace(home, "D:").Replace("\n", "⏎"), only.Length > 0 ? 700 : 330)); if (halt != null) Console.WriteLine("     stopped: " + halt.Replace(home, "D:")); foreach (var w in wrong) Console.WriteLine("     " + w);
            }
            Console.WriteLine(bad == 0 ? "all " + n + " well" : bad + " of " + n + " not yet"); Console.WriteLine((Clock.Ms - t0) + " ms"); return bad == 0 ? 0 : 1;
        }

        static string Flat(string s) { return s.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd('\n', ' '); }
    }

    sealed partial class Pilot
    {
        string halt6;       // why the plan was not followed any further

        /// <summary>For developing only: a written plan, carried out the way it is in a real run, as far as it goes by itself. Null when that is to its end.</summary>
        public string Dry6(string goal, IEnumerable<string> plan, List<string> told)
        {
            body.Goal = goal; body.Allow = why => true; foreach (var l in plan) { outline.Add(l); script.Add(l); } script.CompleteAdding(); drawn.Set(); bool over; var first = Next(0, out over); if (first == null || first.Verb == "?") return "不认识：" + (first == null ? "" : first.Raw); ready.Dequeue(); taken++;
            if (first.Verb == "open") { Until6("save", 0); body.Awaits(ready); } var o = Step(first); body.Awaits(null); past.Add(first.Raw + " → " + o.Note); int actions = 1; bool ended = false; if (o.Ok && !o.Break) { ran.Add(first); Found5(first); matched = 1; Task<string[]> early; try { ended = Follow(goal, ref actions, out early); } finally { told.AddRange(past); } } else { told.AddRange(past); return first.Raw + " → " + o.Note; }
            if (ended) return null; var left = ready.FirstOrDefault(); return (halt6 ?? "?") + (left == null ? "" : "　还剩：" + string.Join(" / ", ready.Take(12).Select(x => x.Raw)));
        }
    }

    sealed partial class Body
    {
        /// <summary>What Notepad would do, on the page that exists in memory alone. Null for steps that need no window at all.</summary>
        Outcome Sham6(Act a)
        {
            var o = new Outcome(); var p = Dry.Page; switch (a.Verb)
            {
                case "open":
                    {
                        string to = Regex.IsMatch(a.Target, @"\{") ? sheets.Fill(a.Target).Trim() : a.Target.Trim(); var file = Regex.Match(to, @"[A-Za-z]:\\.*$"); string path = file.Success ? file.Value.Trim('"', '「', '」', ' ') : null; if (path == null && Apps.Exe(to) != "notepad") throw new Miss("这里没有窗口：" + a.Raw);
                        if (path != null) { if (!File.Exists(path)) throw new Miss(Directory.Exists(path) ? "这里没有窗口：" + a.Raw : "没有这个文件：" + path); p.Text = Decoded(File.ReadAllBytes(path)); p.Title = Path.GetFileName(path); p.All = false; Watch(path); return o; }
                        string made1 = Sheet("记事本"); p.Text = ""; p.All = false; p.Title = made1 == "记事本" ? "无标题" : Path.GetFileName(blank); return o;
                    }
                case "type": if (p.Text == null) throw new Miss("没有打开的页面"); p.Text = (p.All ? "" : p.Text) + a.Text.Replace("⏎", "\r\n"); p.All = false; return o;
                case "key": { string k = a.Text.Trim().ToLowerInvariant(); if (p.Text == null) throw new Miss("没有打开的页面"); if (k == "ctrl+a") p.All = true; else if (k == "enter") { p.Text = (p.All ? "" : p.Text) + "\r\n"; p.All = false; } else if (k == "ctrl+n") { p.Text = ""; p.All = false; p.Title = "无标题"; } else if (k == "alt+f4") p.Text = null; else if (k == "delete" && p.All) { p.Text = ""; p.All = false; } return o; }
                case "wait": return o;
                case "save":
                    {
                        string to = Environment.ExpandEnvironmentVariables(a.Target.Trim().Trim('「', '」', '"')); if (p.Text == null) throw new Miss("没有打开的页面"); if (!Regex.IsMatch(to, @"^[a-zA-Z]:\\")) throw new Miss("save 后面要写完整路径，比如 C:\\目录\\文件.txt"); if (!Repeating && p.Text.Trim().IndexOfAny(new[] { '\r', '\n' }) > 0) { Ruled(p.Text, "存"); Across(p.Text, true, "存"); }
                        string dir = Path.GetDirectoryName(to); if (!Directory.Exists(dir) && !Founded(dir, o)) throw new Miss("没有这个文件夹：" + dir); File.WriteAllText(to, p.Text, new UTF8Encoding(false)); if (string.Equals(to, blank, StringComparison.OrdinalIgnoreCase)) blank = null; papers.Remove(to); papers.Add(to); p.Title = Path.GetFileName(to); Add(o, "已保存，" + Inside(to)); Uncut(to); return o;
                    }
                case "click": case "double": case "right": case "fill": case "select": case "drag": case "scroll": case "switch": case "tree": case "hover": throw new Miss("这里没有窗口：" + a.Raw);
                default: return null;
            }
        }
    }
}
