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
        sealed class Route { public string goal { get; set; } public string steps { get; set; } public double seconds { get; set; } }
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

        /// <summary>The most similar goal that has been reached, with its steps. null when nothing comes close.</summary>
        public string Like(string goal)
        {
            var me = Gist(goal); if (me.Count == 0) return null; Route best = null; double most = 0.6;
            lock (all) foreach (var r in all) { var g = Gist(r.goal); double same = 2.0 * g.Count(me.Contains) / Math.Max(1, g.Count + me.Count); if (same >= most) { most = same; best = r; } }
            return best == null ? null : "目标是「" + best.goal + "」，当时这样做成的：\n" + best.steps;
        }

        /// <summary>Keeps the newest way to each kind of goal.</summary>
        public void Keep(string goal, string steps, double seconds)
        {
            var me = Gist(goal);
            lock (all)
            {
                all.RemoveAll(r => { var g = Gist(r.goal); return 2.0 * g.Count(me.Contains) / Math.Max(1, g.Count + me.Count) > 0.92; }); all.Add(new Route { goal = goal, steps = steps, seconds = seconds }); if (all.Count > 400) all.RemoveAt(0);
                try { File.WriteAllLines(file, all.Select(r => json.Serialize(r)), new UTF8Encoding(false)); } catch (IOException) { } catch (UnauthorizedAccessException) { }        // then it is only remembered until the program ends
            }
        }
    }
}
