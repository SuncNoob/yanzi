using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>Pages of one or several PDF files put into a new one, the way they are: every page keeps its own letters, pictures and size, and nothing is drawn anew.</summary>
    sealed partial class Pdf
    {
        /// <summary>A file and which of its pages are wanted, in that order, counted from 1. Turn: a quarter, a half or three quarters to the right.</summary>
        public sealed class Part { public byte[] File; public string Name = ""; public string Which = ""; public int Turn; public bool Bare; public readonly List<int> Left = new List<int>(); }

        sealed class Same : IEqualityComparer<object> { bool IEqualityComparer<object>.Equals(object a, object b) { return ReferenceEquals(a, b); } int IEqualityComparer<object>.GetHashCode(object o) { return RuntimeHelpers.GetHashCode(o); } }

        /// <summary>The pages with all they have from the branches above them. whose: the same pages as they stand in the file.</summary>
        void Leaves(object at, Dictionary<string, object> means, List<Dictionary<string, object>> pages, List<object> whose, int deep)
        {
            var d = Real(at) as Dictionary<string, object>; if (d == null || deep > 60 || pages.Count > 20000) return; var has = new Dictionary<string, object>(means); foreach (var k in new[] { "Resources", "MediaBox", "CropBox", "Rotate" }) if (d.ContainsKey(k)) has[k] = d[k];
            var kids = At(d, "Kids") as List<object>; if (kids != null) { foreach (var k in kids) Leaves(k, has, pages, whose, deep + 1); return; } var page = new Dictionary<string, object>(d); foreach (var h in has) page[h.Key] = h.Value; pages.Add(page); whose.Add(d);
        }
        Dictionary<string, object> Root() { return things.OrderBy(x => x.Key).Select(x => x.Value).OfType<Dictionary<string, object>>().LastOrDefault(d => Called(d, "Type") == "Catalog" && At(d, "Pages") is Dictionary<string, object>); }
        void Leaves(List<Dictionary<string, object>> pages, List<object> whose) { var root = Root(); if (root != null) Leaves(At(root, "Pages"), new Dictionary<string, object>(), pages, whose, 0); if (pages.Count == 0) foreach (var d in things.OrderBy(x => x.Key).Select(x => x.Value).OfType<Dictionary<string, object>>().Where(d => Called(d, "Type") == "Page").ToList()) { pages.Add(new Dictionary<string, object>(d)); whose.Add(d); } }

        /// <summary>How many pages it has. 0 when that cannot be told.</summary>
        public static int Count(byte[] file) { try { var p = new Pdf(); if (!p.Open(file)) return 0; var l = new List<Dictionary<string, object>>(); p.Leaves(l, new List<object>()); return l.Count; } catch (FormatException) { return 0; } catch (InvalidCastException) { return 0; } catch (ArgumentException) { return 0; } catch (IndexOutOfRangeException) { return 0; } }
        /// <summary>Whether somebody has signed it: a new file made from it no longer carries a signature that can be checked.</summary>
        public static bool Signed(byte[] file) { return Regex.IsMatch(latin.GetString(file), @"/ByteRange\s*\["); }

        static int Figure(string s) { int n; if (int.TryParse(s, out n)) return n; const string d = "零一二三四五六七八九"; s = s.Replace('两', '二'); int ten = s.IndexOf('十'); if (ten < 0) return Math.Max(0, d.IndexOf(s, StringComparison.Ordinal)); return (ten == 0 ? 1 : d.IndexOf(s[ten - 1])) * 10 + (ten + 1 < s.Length ? d.IndexOf(s[ten + 1]) : 0); }
        static readonly Regex wanted = new Regex(@"倒数第\s*(?<back>\d+|[一二两三四五六七八九十]+)\s*页?|(?<last>最后|倒数|末尾?|后)\s*(?<n>\d+|[一二两三四五六七八九十]+)?\s*页|(?<first>前)\s*(?<n>\d+|[一二两三四五六七八九十]+)\s*页|(?<odd>单数|奇数)|(?<even>双数|偶数)|(?<a>\d+)\s*页?\s*(?:-|~|－|—|–|到|至)\s*第?\s*(?:(?<b>\d+)|(?<end>最后|末|结尾|完))|(?<a>\d+)|第\s*(?<a>[一二两三四五六七八九十]+)\s*页");
        internal static readonly Regex Bares = new Regex(@"(?:并|再|顺便)?(?:去掉|去除|删掉|删除|删去|不要|跳过|剔除|除去|除掉|去)?(?:了)?(?:里面|中间|其中)?的?(?:所有|全部)?的?(?:空白(?:的)?页面?|空页|白页)(?:都|全)?(?:去掉|去除|删掉|删除|不要|跳过)?|(?:去掉|删掉|删除|不要|跳过)空白的?$"), about = new Regex(@"每\s*(?:\d+|[一二两三四五六七八九十]+)?\s*页|(?:只|就)?(?:要|取|留|抽|拿)(?:出来?|下)?|保留|提取|去掉|去除|除了|除去|删掉|删除|删去|不要|跳过|以外|之外|拆(?:成|开|分)?|分(?:成|开)?|一个|文件|一份|单独|各|合(?:并|成|到|在)?|一起|成|为|按|顺序|次序|全部|所有|整[个份本]|都|的|里面?|中间?|把|第|页|和|与|及|以|其|到|至|度|向?[左右]|(?:逆|顺)时针|旋|转|不变|原样|[\s,，、。；;.\-~－—–\d]");
        /// <summary>第 2-4 页、最后一页、前三页、去掉第 3 页: the numbers of the pages. All of them when nothing is said.</summary>
        internal static List<int> Which(string how, int all)
        {
            how = Bares.Replace(Regex.Replace(how ?? "", @"(?:向[左右])?(?:旋)?转\s*\d+\s*度?", " "), " "); string odd = Regex.Replace(about.Replace(wanted.Replace(how, " "), " "), @"\s+", " ").Trim(); if (odd.Length > 0) throw new Miss("pdf 不会「" + odd + "」，没有做。它会：挑页、排次序、去掉第 3 页、去掉空白页、转 90、几个合一个、每页一个文件。别的照实告诉他做不了"); var o = new List<int>(); foreach (Match m in wanted.Matches(how)) { Func<string, int> n = g => m.Groups[g].Success ? Figure(m.Groups[g].Value) : 1; if (m.Groups["back"].Success) { int b = all + 1 - n("back"); if (b < 1 || b > all) throw new Miss("它一共只有 " + all + " 页，没有" + m.Value); o.Add(b); } else if (m.Groups["last"].Success) o.AddRange(Enumerable.Range(1, all).Skip(all - n("n"))); else if (m.Groups["first"].Success) o.AddRange(Enumerable.Range(1, all).Take(n("n"))); else if (m.Groups["odd"].Success) o.AddRange(Enumerable.Range(1, all).Where(x => x % 2 == 1)); else if (m.Groups["even"].Success) o.AddRange(Enumerable.Range(1, all).Where(x => x % 2 == 0)); else { int a = n("a"), b = m.Groups["b"].Success ? n("b") : m.Groups["end"].Success ? all : a; if (a < 1 || b < 1 || a > all || b > all) throw new Miss("它一共只有 " + all + " 页，没有第 " + (a > all || a < 1 ? a : b) + " 页"); for (int i = a; ; i += a <= b ? 1 : -1) { o.Add(i); if (i == b) break; } } }
            if (o.Count == 0) return Enumerable.Range(1, all).ToList(); if (Regex.IsMatch(how, "去掉|去除|除了|除去|删掉|删除|删去|不要|跳过|以外|之外")) { o = Enumerable.Range(1, all).Except(o).ToList(); if (o.Count == 0) throw new Miss("去掉以后一页都不剩了"); } return o;
        }

        /// <summary>One new file out of all the parts, one after the other.</summary>
        public static byte[] Bound(IEnumerable<Part> parts, out int count)
        {
            var o = new MemoryStream(); var at = new List<long> { 0, 0, 0 }; var kids = new List<int>(); Action<string> put = s => { var b = latin.GetBytes(s); o.Write(b, 0, b.Length); }; put("%PDF-1.7\n%\u00e2\u00e3\u00cf\u00d3\n"); string layers = null; var list = parts.ToList(); foreach (var part in list)
            {
                var p = new Pdf(); var pages = new List<Dictionary<string, object>>(); var whose = new List<object>(); try { if (!p.Open(part.File)) throw new Miss("「" + part.Name + "」加了密，要先用密码打开、另存一份没有密码的"); p.Leaves(pages, whose); } catch (FormatException) { } catch (InvalidCastException) { } catch (ArgumentException) { } if (pages.Count == 0) throw new Miss("「" + part.Name + "」读不出页，可能坏了"); var want = Which(part.Which, pages.Count); if (part.Bare) { var bare = Leaf.Bare(part.File); if (bare == null) throw new Miss("「" + part.Name + "」在这台电脑上看不了页面，分不出哪几页是空白的。写明去掉第几页就行"); part.Left.Clear(); part.Left.AddRange(want.Where(bare.Contains)); want = want.Where(x => !bare.Contains(x)).ToList(); }
                var fresh = new Dictionary<object, int>(new Same()); var numbers = new Dictionary<int, int>(); var todo = new Queue<int>(); var mine = new List<KeyValuePair<int, Dictionary<string, object>>>(); foreach (int w in want) { at.Add(0); int n = at.Count - 1; kids.Add(n); if (!fresh.ContainsKey(whose[w - 1])) fresh[whose[w - 1]] = n; mine.Add(new KeyValuePair<int, Dictionary<string, object>>(n, pages[w - 1])); }
                Func<int, string> link = old => { object x; if (!p.things.TryGetValue(old, out x)) return "null"; int n; if (fresh.TryGetValue(x ?? "", out n)) return n + " 0 R"; var d = x as Dictionary<string, object>; if (d != null && (p.Called(d, "Type") == "Page" || p.Called(d, "Type") == "Pages" || p.Called(d, "Type") == "Catalog")) return "null"; if (!numbers.TryGetValue(old, out n)) { at.Add(0); n = numbers[old] = at.Count - 1; todo.Enqueue(old); } return n + " 0 R"; };
                Action<int, object> write = (n, x) => { at[n] = o.Position; var b = new StringBuilder().Append(n).Append(" 0 obj\n"); var f = x as Flow; if (f != null) { var head = new Dictionary<string, object>(f.Head); head["Length"] = (double)f.Raw.Length; Spell(head, b, link); b.Append("\nstream\n"); put(b.ToString()); o.Write(f.Raw, 0, f.Raw.Length); put("\nendstream\nendobj\n"); return; } Spell(x, b, link); put(b.Append("\nendobj\n").ToString()); };
                foreach (var m in mine) { var page = new Dictionary<string, object>(m.Value); page.Remove("Parent"); page.Remove("StructParents"); page.Remove("B"); page["Type"] = new Tag { Of = "Page" }; if (part.Turn != 0) page["Rotate"] = (double)((((int)p.Number(page, "Rotate", 0) + part.Turn) % 360 + 360) % 360); page["Parent"] = new Op { Of = "2 0 R" }; if (!page.ContainsKey("MediaBox")) page["MediaBox"] = new List<object> { 0.0, 0.0, 595.0, 842.0 }; write(m.Key, page); }
                if (list.Count == 1) { var root = p.Root(); object own; if (root != null && root.TryGetValue("OCProperties", out own)) { var b = new StringBuilder(); Spell(own, b, link); layers = b.ToString(); } } while (todo.Count > 0) { int old = todo.Dequeue(); write(numbers[old], p.things[old]); }
            }
            if (kids.Count == 0) throw new Miss("每一页都是空白的，去掉就什么都不剩了"); at[2] = o.Position; put("2 0 obj\n<< /Type /Pages /Count " + kids.Count + " /Kids [" + string.Join(" ", kids.Select(k => k + " 0 R")) + "] >>\nendobj\n"); at[1] = o.Position; put("1 0 obj\n<< /Type /Catalog /Pages 2 0 R" + (layers == null ? "" : " /OCProperties " + layers) + " >>\nendobj\n"); long table = o.Position;
            put("xref\n0 " + at.Count + "\n0000000000 65535 f \n"); for (int i = 1; i < at.Count; i++) put(at[i].ToString("0000000000") + " 00000 n \n"); put("trailer\n<< /Size " + at.Count + " /Root 1 0 R >>\nstartxref\n" + table + "\n%%EOF\n"); count = kids.Count; return o.ToArray();
        }

        static void Spell(object v, StringBuilder b, Func<int, string> link)
        {
            if (v == null) b.Append("null"); else if (v is Link) b.Append(link(((Link)v).At)); else if (v is Tag) Name(((Tag)v).Of, b); else if (v is Op) b.Append(((Op)v).Of); else if (v is double) b.Append(((double)v).ToString("0.########", CultureInfo.InvariantCulture));
            else if (v is string) { b.Append('<'); foreach (char c in (string)v) b.Append(((int)c & 255).ToString("X2")); b.Append('>'); }
            else if (v is List<object>) { b.Append('['); foreach (var x in (List<object>)v) { Spell(x, b, link); b.Append(' '); } b.Append(']'); }
            else if (v is Dictionary<string, object>) { b.Append("<< "); foreach (var x in (Dictionary<string, object>)v) { Name(x.Key, b); b.Append(' '); Spell(x.Value, b, link); b.Append(' '); } b.Append(">>"); }
            else b.Append("null");
        }
        static void Name(string n, StringBuilder b) { b.Append('/'); foreach (char c in n) if (c > ' ' && c < 127 && !Ends(c) && c != '#') b.Append(c); else b.Append('#').Append(((int)c & 255).ToString("X2")); }
    }
}
