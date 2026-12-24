using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Yanzi
{
    /// <summary>Small things a careful person does without thinking: taking the value that looks the way the goal says, the half of a line that was asked for, a new line for a new row.</summary>
    sealed partial class Body
    {
        /// <summary>zip and unzip. What comes out of an archive counts as made by these steps.</summary>
        void Packed(Act a, Outcome o)
        {
            bool open = a.Verb == "unzip"; string what = open ? "解压" : "压缩", here = Near8(a.Target); string inside = here == null ? Inside1() : null; if (inside != null) here = Path.GetDirectoryName(inside); var put = new List<string>(); Action<int, string> many = (n, where) => Weigh(Risk.Ask, "一次" + what + " " + n + " 个文件：" + where);
            string to = a.To.Trim(' ', '「', '」', '"', '“', '”'); if (to.Length > 0 && Path.IsPathRooted(to)) { Disk.Mine(new[] { to }, "放"); if (!Spoken(Path.Combine(to.TrimEnd('\\'), "x"))) throw new Miss("目标里没有说到「" + to + "」，没有" + what + "到那里"); }
            try
            {
                if (open) { string dir; string said = Zip.Open(a.Target, a.To, here, put, many, out dir); listed = dir; Add(o, said); return; }
                var none = new List<string>(); var from = Disk.Find(a.Target.Trim().TrimEnd('\\'), here, none, true); if (from.Count == 0 || none.Count > 0) throw new Miss("没有找到 " + string.Join("、", none.DefaultIfEmpty(a.Target)) + "，没有压缩"); Add(o, Zip.Pack(from, a.To, here, put, many, p => made.Contains(p) || File.GetCreationTime(p) >= Since));
            }
            catch (UnauthorizedAccessException e) { throw new Miss("没有权限：" + e.Message); } catch (InvalidDataException) { throw new Miss("这个压缩包坏了，或者是不认识的格式"); } catch (IOException e) { throw new Miss("没做成：" + e.Message); }
            finally { foreach (var f in put) made.Add(f); if (put.Count > 0) eye.Settle(eye.Latest, 200, 120, 900); }
        }

        /// <summary>The archive that the window in front shows the inside of, as if it were a folder.</summary>
        static string Inside1()
        {
            if (Windows.Describe(Native.GetForegroundWindow()).Class != "CabinetWClass") return null; try { dynamic w = Folder.View(Native.GetForegroundWindow()); if (w == null) return null; string p = w.Document.Folder.Self.Path; int at = p.IndexOf(".zip", StringComparison.OrdinalIgnoreCase); if (at < 0) return null; p = p.Substring(0, at + 4); return File.Exists(p) ? p : null; } catch (Exception e) { System.Diagnostics.Trace.WriteLine("explorer: " + e.Message); return null; }
        }

        static readonly Regex like2 = new Regex(@"(?<what>[^，。；;、：:（()）\n]{1,24}?)\s*[（(][^（）()\n]{0,40}?(?:像|比如|例如|形如|类似于?)\s*[「“""]?(?<as>[A-Za-z0-9][A-Za-z0-9._\-/:]{1,19})[」”""]?[^（）()\n]{0,16}[）)]");
        /// <summary>22H2 as a pattern: figures where it has figures, letters where it has letters.</summary>
        static Regex Shape5(string sample)
        {
            return new Regex(@"(?<![A-Za-z0-9])" + Regex.Replace(sample, @"\d+|[A-Za-z]+|[^A-Za-z0-9]", m => char.IsDigit(m.Value[0]) ? @"\d{1," + (m.Length + 2) + "}" : char.IsLetter(m.Value[0]) ? "[A-Za-z]{" + m.Length + "}" : Regex.Escape(m.Value)) + @"(?![A-Za-z0-9])", RegexOptions.IgnoreCase);
        }
        static readonly Regex halves = new Regex(@"^\W*(?<free>[\d.,]+\s*[KMGTP]B)\s*(?:可用|free)\W*(?:共|总共|of)?\s*(?<all>[\d.,]+\s*[KMGTP]B)\W*$", RegexOptions.IgnoreCase);

        /// <summary>After a get: the goal says that the version looks like 22H2, and what was found is the edition; or the line has two sizes, and only one of them was asked for.</summary>
        void Likely1(Act a, Outcome o, Frame before)
        {
            string v; if (Free || !sheets.Got.TryGetValue("", out v) || v.Length == 0 || v.Length > 200) return; var into = calling.Match(a.Target); string label = (into.Success ? into.Groups[1].Value : a.Target).Trim(' ', '「', '」', '"'), name = into.Success ? into.Groups[2].Value.Trim() : null, words = label + " " + (name ?? "");
            var two = halves.Match(v); if (two.Success)
            {
                string one = Regex.IsMatch(words, "可用|剩|空闲|还有|free|left", RegexOptions.IgnoreCase) ? two.Groups["free"].Value : Regex.IsMatch(words, "总|共|全部|容量|大小|多大|total|size|capacity", RegexOptions.IgnoreCase) ? two.Groups["all"].Value : null; if (one == null) return;
                sheets.Take(Yanzi.Scene.Cut(label, 60), one, null, null); if (name != null) sheets.Alias(name); Notes.Add("「" + (name ?? label) + "」是 " + one); o.Note = o.Note.Replace("是「" + Yanzi.Scene.Cut(v, 200) + "」", "是「" + one + "」，整行写的是「" + Bald(v) + "」"); return;
            }
            if (Regex.IsMatch(v.Trim(), @"^\d[\d,]{3,}\s*(?:字节|bytes)$", RegexOptions.IgnoreCase) && (Regex.IsMatch(Goal, @"(?<![A-Za-z])[KMGT]i?B(?![A-Za-z])", RegexOptions.IgnoreCase) || !Regex.IsMatch(Goal, "占|比例|百分|几成|[%％]|相差|差多少|精确|准确")) && !Regex.IsMatch(Goal + words, "字节|bytes", RegexOptions.IgnoreCase))       // 429,390,671,872 字节, and beside it 399 GB
            {
                var near7 = Sized7(v); if (near7 != null) { sheets.Take(Yanzi.Scene.Cut(label, 60), near7, null, null); if (name != null) sheets.Alias(name); Notes.RemoveAll(n => n.StartsWith("「" + label + "」是 ", StringComparison.Ordinal)); Notes.Add("「" + (name ?? label) + "」是 " + near7); o.Note = "是「" + near7 + "」，也就是 " + v.Trim(); return; }
            }
            string asked = Key(label); if (asked.Length < 2 || Web(Windows.Describe(Native.GetForegroundWindow()))) return; foreach (Match m in like2.Matches(Goal))
            {
                string what = Key(m.Groups["what"].Value); if (what.Length < 2 || !what.Contains(asked) && !asked.Contains(what)) continue; var shape = Shape5(m.Groups["as"].Value); if (shape.IsMatch(v)) return;
                var seen = reader.Read(900, true); if (!seen.Items.Concat(seen.Away).Any(i => Key(i.Name).Contains(asked) && Key(i.Name) != asked)) { Thread.Sleep(350); seen = reader.Read(900, true); }       /* a page that has only just come */ foreach (var n in seen.Items.Concat(seen.Away).Select(i => Bald(i.Name)).Where(n => n.Length <= label.Length + 8 && Key(n) != asked && Key(n).Contains(asked)).Distinct().Take(4).ToList())
                {
                    string w; try { Carry(new Act { Verb = "get", Target = n, Raw = "get " + n }, before); } catch (Miss) { continue; } if (!sheets.Got.TryGetValue("", out w) || !shape.IsMatch(w)) continue;
                    sheets.Alias(Yanzi.Scene.Cut(label, 60)); if (name != null) sheets.Alias(name); Notes.Add("「" + (name ?? label) + "」是 " + w); o.Note = "是「" + w + "」。目标说像 " + m.Groups["as"].Value + " 这样，所以取的是「" + n + "」；「" + label + "」写的是 " + v; return;
                }
                var only7 = seen.Items.Concat(seen.Away).SelectMany(i => new[] { Bald(i.Name), i.Value ?? "" }).SelectMany(x => shape.Matches(x).Cast<Match>().Select(y => y.Value)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); if (only7.Count == 1)       /* the one thing in this window that looks like that */ { sheets.Take(Yanzi.Scene.Cut(label, 60), only7[0], null, null); if (name != null) sheets.Alias(name); Notes.Add("「" + (name ?? label) + "」是 " + only7[0]); o.Note = "是「" + only7[0] + "」：目标说像 " + m.Groups["as"].Value + " 这样，这个窗口里只有它像；「" + label + "」旁边写的是 " + Yanzi.Scene.Cut(v, 60); return; }
                sheets.Take(Yanzi.Scene.Cut(label, 60), v, null, null); if (name != null) sheets.Alias(name); Add(o, "目标说像「" + m.Groups["as"].Value + "」这样，这个不像，看看是不是要取别的一项"); return;
            }
        }

        /// <summary>The same size as Windows writes it beside the bytes, on the same line of the window. Null when there is none.</summary>
        string Sized7(string bytes)
        {
            var all = reader.Read(900).Items; var me = all.FirstOrDefault(i => Key(Bald(i.Name)) == Key(bytes) || Key(i.Value ?? "") == Key(bytes)); if (me == null) return null; double exact; if (!double.TryParse(Regex.Match(bytes, @"[\d,]+").Value.Replace(",", ""), out exact)) return null;
            foreach (var i in all.Where(x => x != me && Math.Abs(x.Center.Y - me.Center.Y) < 16).OrderBy(x => Math.Abs(x.Center.X - me.Center.X))) { var q = Regex.Match(Bald(i.Name).Trim(), @"^([\d.,]+)\s*([KMGT])B$", RegexOptions.IgnoreCase); double n; if (q.Success && double.TryParse(q.Groups[1].Value.Replace(",", ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out n) && Math.Abs(n * Math.Pow(1024, "KMGT".IndexOf(char.ToUpperInvariant(q.Groups[2].Value[0])) + 1) / exact - 1) < 0.02) return q.Value; }
            return null;
        }

        static readonly Regex summed = new Regex(@"^\s*(?<f>sum|avg|average|mean|max|min|count|合计|求和|总和|平均值?|最大值?|最小值?|计数)\s*[(（]\s*(?<c>\{[^{}]+\})\s*[)）]\s*(?<rest>(?:存?为|记为|->|=>|=|\bas\b).*)?$", RegexOptions.IgnoreCase);
        static readonly Regex picked1 = new Regex(@"^\{\s*(?<of>[^{}.．]{1,24}?)\s*\}\s*的?\s*(?:取|只要|只取|select)\s*(?<c>(?:[^{}⏎]|\{[^{}⏎]{1,24}\}){2,80}?)\s*(?:这?[几两三四]?列)?$", RegexOptions.IgnoreCase);

        /// <summary>type {表格} 取 商品,数量 列 without the words that say which columns.</summary>
        public static string Unpicked(string text) { return picked1.Replace(text.Trim(), "{${of}}"); }

        /// <summary>The same thing said another way: calc sum({甲.支出}) is a question to the table.</summary>
        Act Plainer(Act a)
        {
            if (a.Verb == "calc") { var m = summed.Match(a.Text); if (m.Success) return new Act { Verb = "data", Text = m.Groups["f"].Value.ToLowerInvariant() + " " + m.Groups["c"].Value + (m.Groups["rest"].Success ? " " + m.Groups["rest"].Value : ""), Expect = a.Expect, Raw = a.Raw }; } return a;
        }

        /// <summary>type {表格} 取 商品,数量,金额 列: these columns, with a heading when it goes into a .csv. Null when it is not written like that.</summary>
        string Picked1(string raw) { return picked1.IsMatch(raw.Trim()) ? Picked1(raw, Tabular1(), Fresh1(), blank) : null; }
        string Picked1(string raw, bool csv, bool fresh, string path)
        {
            var m = picked1.Match(raw.Trim()); if (!m.Success) return null; var cols = Regex.Split(m.Groups["c"].Value.Trim(), @"\s*[,，、]\s*|\s+").Select(x => Regex.Replace(x.Trim('{', '}', ' ', '「', '」'), @"^[^.．]+[.．]", "")).Where(x => x.Length > 0).ToList(); if (cols.Count == 0) return null; string how, head = csv ? Heading1(path) : null; if (head != null && Sheets.Count1(head) != cols.Count) head = null;
            string laid = (head == null ? null : sheets.Laid(m.Groups["of"].Value, head, out how)) ?? sheets.Laid(m.Groups["of"].Value, string.Join(",", cols), out how) ?? sheets.Pick6(m.Groups["of"].Value, cols, true); if (laid == null) throw new Miss("「" + m.Groups["of"].Value + "」里没有这几列：" + string.Join("、", cols) + "。先 data rows 取 " + string.Join("、", cols) + " 列 为 {丙}，再 type {丙}");
            return csv && fresh ? laid : laid.Substring(laid.IndexOf('⏎') + 1);
        }

        static readonly Regex divided5 = new Regex(@"^(?:round\s*\()?\s*(?<x>\{[^{}]+\})\s*(?<d>(?:/\s*\(?\s*(?:1024|1000)(?:\s*\*\s*(?:1024|1000))*\s*\)?\s*)+)(?:[,，]\s*\d\s*\))?\s*(?:(?:保留|取整|四舍五入).*)?$", RegexOptions.IgnoreCase);
        /// <summary>round({容量}/1024/1024/1024, 2), and {容量} is 399 GB already: the plan was written before anybody had seen the number. Null when it is nothing of the kind.</summary>
        string Units5(string formula, out string note)
        {
            note = null; var m = divided5.Match(formula.Trim()); string v = m.Success ? Filled(m.Groups["x"].Value) : null; if (v == null) return null; var q = Regex.Match(v.Trim(), @"^(-?\d[\d,]*(?:\.\d+)?)\s*([KMGT])i?B$", RegexOptions.IgnoreCase); if (!q.Success || Regex.Matches(m.Groups["d"].Value, "1024|1000").Count != "KMGT".IndexOf(char.ToUpperInvariant(q.Groups[2].Value[0])) + 1) return null;
            note = "「" + v.Trim() + "」本来就是 " + q.Groups[2].Value.ToUpperInvariant() + "B，不用再换算"; return q.Groups[1].Value.Replace(",", "");
        }

        static readonly Regex rows1 = new Regex(@"每行|一行|逐行|分行|[二三四五六七八九十两\d]\s*行|第[二三四五]行"), pair5 = new Regex(@"^\s*(?<k>[^：:⏎]{1,24})[：:]\s*\S");
        /// <summary>A whole row typed right behind another whole row of the same page belongs on a line of its own.</summary>
        string Apart1(string text, string before)
        {
            if (Free || before == null || before.Length < 2 || text.Length == 0 || text[0] == '⏎' || Regex.IsMatch(before, @"⏎\s*$")) return text; var front = Windows.Describe(Native.GetForegroundWindow()); if (!string.Equals(front.App, "notepad", StringComparison.OrdinalIgnoreCase) || Dialog(front)) return text;
            var doc = reader.Focused(); string has = doc == null || doc.Kind != "文档" && doc.Kind != "输入框" ? "" : doc.Value ?? ""; if (has.Trim().Length == 0 || Regex.IsMatch(has, @"[\r\n]$")) return text; var lines = has.Split('\r', '\n').Where(l => l.Trim().Length > 0).ToList(); string last = lines[lines.Count - 1].TrimEnd(), next = First(text);
            if (!last.EndsWith(before.Substring(before.LastIndexOf('⏎') + 1).Trim(), StringComparison.Ordinal)) return text;       // the caret may be somewhere else
            return Broken5(has, text, Tabular1());
        }

        /// <summary>The same for a page that is only being thought of.</summary>
        string Broken5(string has, string text, bool csv)
        {
            if (has.Trim().Length == 0 || text.Length == 0 || text[0] == '⏎' || Regex.IsMatch(has, @"[\r\n⏎]$")) return text; var lines = has.Split('\r', '\n', '⏎').Where(l => l.Trim().Length > 0).ToList(); string last = lines[lines.Count - 1].TrimEnd(), next = First(text);
            if (csv) { int n = Sheets.Count1(last); return n > 1 && Sheets.Count1(next) == n && Sheets.Count1(lines[0]) == n && !last.EndsWith(",", StringComparison.Ordinal) && !next.StartsWith(",", StringComparison.Ordinal) ? "⏎" + text : text; }
            var a = pair5.Match(last); var b = pair5.Match(next); return rows1.IsMatch(Goal) && a.Success && b.Success && Key(a.Groups["k"].Value) != Key(b.Groups["k"].Value) && !Regex.IsMatch(last, @"[，,、；;（(]$") ? "⏎" + text : text;
        }
    }
}
