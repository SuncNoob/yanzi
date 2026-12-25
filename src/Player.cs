using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>For developing only: stands in for the person when a task is tried out. Every line of the file is "question => answer"; 1x in front: only the first time. yn: for questions that want a yes or a no. What was asked is written down.</summary>
    sealed class Player
    {
        readonly List<string[]> says = new List<string[]>(); readonly string to; readonly HashSet<string[]> used = new HashSet<string[]>();
        Player(string from, string to) { this.to = to; foreach (var l in File.ReadAllLines(from, Encoding.UTF8)) { var m = Regex.Match(l, @"^(?:(1x|yn)\s+)?(.+?)\s*=>\s*(.*)$"); if (m.Success) says.Add(new[] { m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value }); } }

        /// <summary>Null when nobody is to be played.</summary>
        public static Func<string, string> Here() { string from = Environment.GetEnvironmentVariable("YANZI_ANSWERS"); return from == null || !File.Exists(from) ? (Func<string, string>)null : new Player(from, Environment.GetEnvironmentVariable("YANZI_ASKED")).Answer; }

        string Answer(string question)
        {
            bool yn = Regex.IsMatch(question, "回答 是 或 否"); var line = says.FirstOrDefault(x => (x[0] == "yn") == yn && !used.Contains(x) && Regex.IsMatch(question, x[1], RegexOptions.Singleline)); string said = line != null ? line[2] : yn ? "否" : null; if (line != null && line[0] == "1x") used.Add(line);
            if (to != null) File.AppendAllText(to, question.Replace("\r", "").Replace("\n", "⏎") + "  ⇒  " + (said ?? "（没有人回答）") + "\r\n", Encoding.UTF8); return said;
        }
    }
}
