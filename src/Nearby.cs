using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>Long papers are shown cut. What an answer speaks of and what stands in the part that was left out is looked up here, so that nothing is called made up only because nobody was shown it.</summary>
    static class Nearby
    {
        const int wide = 90; static readonly Regex token = new Regex(@"[A-Za-z][A-Za-z0-9]*|\d+(?:[.,:]\d+)*|[\u4e00-\u9fa5]+");
        struct Bit { public string Word; public int At, Weight; }
        /// <summary>Words and numbers as they are, Chinese in pairs of signs.</summary>
        static IEnumerable<Bit> Bits(string s)
        {
            foreach (Match m in token.Matches(s ?? "")) { string v = m.Value.ToLowerInvariant(); if (v[0] >= '\u4e00') { for (int i = 0; i + 1 < v.Length; i++) yield return new Bit { Word = v.Substring(i, 2), At = m.Index + i, Weight = 1 }; } else if (v.Length > 1) yield return new Bit { Word = v, At = m.Index, Weight = 3 }; }
        }
        static Dictionary<string, List<int>> Index(IList<string> texts)
        {
            var o = new Dictionary<string, List<int>>(); for (int d = 0; d < texts.Count; d++) foreach (var b in Bits(texts[d])) { List<int> l; if (!o.TryGetValue(b.Word, out l)) o[b.Word] = l = new List<int>(); int at = d * 100000 + b.At / wide; if (l.Count == 0 || l[l.Count - 1] != at) l.Add(at); } return o;
        }
        /// <summary>Where most of these words stand close together, and how much they weigh there.</summary>
        static int Best(List<Bit> words, Dictionary<string, List<int>> index, out int at)
        {
            var sum = new Dictionary<int, int>(); foreach (var w in words) { List<int> l; if (!index.TryGetValue(w.Word, out l) || l.Count > 400) continue; foreach (int p in l) { int n; sum.TryGetValue(p, out n); sum[p] = n + w.Weight; } } int best = 0; at = -1; foreach (var x in sum) { int next; sum.TryGetValue(x.Key + 1, out next); if (x.Value + next > best || x.Value + next == best && x.Key < at) { best = x.Value + next; at = x.Key; } } return best;
        }
        /// <summary>The places of the full papers that fit what is said and are not among what is shown, ready to be put below it. Empty when every paper is there as a whole.</summary>
        internal static string Of(string said, IList<KeyValuePair<string, string>> papers, string shown)
        {
            var cut = papers.Where(p => p.Value.Trim('\n').Length > 400 && !shown.Contains(p.Value.Trim('\n'))).Take(12).ToList(); if (cut.Count == 0) return "";
            int done = shown.IndexOf("\n已经做过：\n", StringComparison.Ordinal); if (done > 0) shown = shown.Substring(0, done); var all = Index(cut.Select(p => p.Value).ToList()); var seen = Index(new[] { shown }); var found = new List<KeyValuePair<int, int>>();
            foreach (var one in Regex.Split(said ?? "", @"[\n。；;！？!?]").Select(x => x.Trim()).Where(x => x.Length >= 6).Distinct().Take(80)) { var words = Bits(one).GroupBy(b => b.Word).Select(g => g.First()).ToList(); int whole = words.Sum(w => w.Weight), at, there; if (whole < 5) continue; int full = Best(words, all, out at), had = Best(words, seen, out there); if (full >= 5 && full >= whole * 0.3 && full > had * 1.25) found.Add(new KeyValuePair<int, int>(full - had, at)); }
            var o = new StringBuilder(); var taken = new List<int>(); foreach (var f in found.OrderByDescending(x => x.Key)) { if (taken.Count == 9) break; if (taken.Any(t => Math.Abs(t - f.Value) < 2)) continue; taken.Add(f.Value); var p = cut[f.Value / 100000]; int from = Math.Max(0, f.Value % 100000 * wide - 40), to = Math.Min(p.Value.Length, from + wide * 2 + 90); o.Append("{").Append(p.Key).Append("} …").Append(Regex.Replace(p.Value.Substring(from, to - from), @"\s+", " ").Trim()).Append("…\n"); }
            bool foreign = cut.Any(p => p.Value.Count(c => c >= '\u4e00' && c <= '\u9fa5') < p.Value.Length * 0.2);
            return "\n\n====== 上面省掉的部分里，和要核对的话有关的几处（也是资料，写着就算有依据）======\n" + (o.Length == 0 ? "（按字词找过，没有）\n" : o.ToString()) + (foreign ? "有的资料是外文，没有列出来的不等于资料里没有。" : "");
        }
    }
}
