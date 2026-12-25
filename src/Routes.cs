using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Yanzi
{
    /// <summary>
    /// The ways that have led to a goal before. A second time the same kind of thing is asked for, the steps can be written down in one go instead of being found again screen by screen.
    /// They stay on this computer, in routes.jsonl beside the program, and deleting that file forgets them.
    /// </summary>
    sealed class Routes
    {
        sealed class Route { public string goal { get; set; } public string steps { get; set; } public double seconds { get; set; } public string done { get; set; } public string said { get; set; } }
        readonly string file; readonly List<Route> all = new List<Route>(); readonly JavaScriptSerializer json = new JavaScriptSerializer();

        public Routes(string path)
        {
            file = path; if (!File.Exists(path)) return;
            foreach (var l in File.ReadAllLines(path)) if (l.Trim().Length > 0) try { all.Add(json.Deserialize<Route>(l)); } catch (ArgumentException) { } catch (InvalidOperationException) { }       // a broken line only costs that one route
        }

        /// <summary>What a goal is about, without the paths, numbers and quoted names that differ from one time to the next.</summary>
        static HashSet<string> Gist(string goal)
        {
            string s = Regex.Replace(goal, @"[a-zA-Z]:\\[^\s，。、；""」]*|https?://\S+|[「“""][^」”""]*[」”""]|\d+([.:/-]\d+)*", " ").ToLowerInvariant(); s = Regex.Replace(s, @"[\p{P}\p{S}]+", " "); var o = new HashSet<string>();
            foreach (var w in Regex.Split(s, @"\s+")) if (Regex.IsMatch(w, "^[a-z]+$")) o.Add(w); else for (int i = 0; i + 1 < w.Length; i++) o.Add(w.Substring(i, 2)); return o;
        }

        internal static string Bare8(string goal) { return Regex.Replace(Regex.Replace(goal, @"^\s*(?:(?:请你?|帮我|麻烦你?|给我|替我|再)\s*)+", ""), @"[\s，,。.！!；;、：:「」“”‘’""']+", "").ToLowerInvariant(); }
        /// <summary>The steps that led to this very wish before, or to one that differs only in its files, figures and names. null when it is new, or when the steps hold only for that one time.</summary>
        public Way Known(string goal)
        {
            string b = Bare8(goal); Route[] l; lock (all) l = all.ToArray(); var r = l.LastOrDefault(x => Bare8(x.goal) == b); if (r != null) return Proved.Settled(goal, r.steps) ? new Way { Steps = r.steps, Said = r.said, Done = r.done == null ? null : r.done.Split('\n'), Same = true } : null;
            foreach (var x in l.Reverse()) { string s = Proved.Carried(x.goal, x.steps, goal); if (s != null && Proved.Settled(goal, s)) return new Way { Steps = s }; } return null;
        }
        /// <summary>These steps have led to the goal and were judged right: what each came to, and what was answered.</summary>
        public void Prove(string goal, string steps, IEnumerable<string> done, string said, double seconds)
        {
            Keep(goal, steps, seconds); string b = Bare8(goal); lock (all) { var r = all.LastOrDefault(x => Bare8(x.goal) == b); if (r == null) return; r.done = string.Join("\n", done.Select(Proved.One)); r.said = said; Save(); }
        }

        /// <summary>What was written of its own last time is not written again: 写一首诗 wants a new one.</summary>
        static string Unwritten8(Route r) { return string.Join("\n", r.steps.Split('\n').Select(l => { var a = Grammar.Parse(l); return a != null && a.Verb == "type" && a.Text.IndexOf('{') < 0 && !Pilot.Said(r.goal, a.Text) ? "type （这次要写的内容）" : l; })); }

        /// <summary>The most similar goal that has been reached, with its steps. null when nothing comes close.</summary>
        public string Like(string goal)
        {
            var me = Gist(goal); if (me.Count == 0) return null; Route best = null; double most = 0.6;
            lock (all) foreach (var r in all) { var g = Gist(r.goal); double same = 2.0 * g.Count(me.Contains) / Math.Max(1, g.Count + me.Count); if (same >= most) { most = same; best = r; } }
            return best == null ? null : "目标是「" + best.goal + "」，当时这样做成的：\n" + Unwritten8(best);
        }

        /// <summary>Keeps the newest way to each wish, and no more than a few wishes of the same kind.</summary>
        public void Keep(string goal, string steps, double seconds)
        {
            var me = Gist(goal); string b = Bare8(goal);
            lock (all)
            {
                all.RemoveAll(r => Bare8(r.goal) == b); var kin = all.Where(r => { var g = Gist(r.goal); return 2.0 * g.Count(me.Contains) / Math.Max(1, g.Count + me.Count) > 0.92; }).ToList(); foreach (var r in kin.Take(Math.Max(0, kin.Count - 5))) all.Remove(r);
                all.Add(new Route { goal = goal, steps = steps, seconds = seconds }); if (all.Count > 400) all.RemoveAt(0); Save();
            }
        }
        void Save() { try { File.WriteAllLines(file, all.Select(r => json.Serialize(r)), new UTF8Encoding(false)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }       // then it is only remembered until the program ends
    }
}
