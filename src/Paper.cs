using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Yanzi
{
    /// <summary>Something that was looked at for the goal: a file, a folder, a page, the answers of a search. The model gets it by its name.</summary>
    sealed class Stock
    {
        string text = ""; volatile Task copying;
        /// <summary>What it says. The words of a picture may still be on their way: whoever asks here waits for them.</summary>
        public string Text { get { var c = copying; if (c != null) { long left = until == 0 ? 12000 : Math.Min(12000, until - Clock.Ms); try { if (left > 0) c.Wait((int)left); } catch (AggregateException) { } if (until == 0 || c.IsCompleted) copying = null; } return text; } set { text = value ?? ""; } }
        [ThreadStatic] static long until;
        /// <summary>Does something for which nobody waits for words any longer than until then.</summary>
        public static T By<T>(long till, Func<T> work) { long had = until; until = till; try { return work(); } finally { until = had; } }
        /// <summary>Waits a little for the words that are on their way. True when nothing is missing any more.</summary>
        public bool Ready(int ms) { var c = copying; if (c == null) return true; try { return c.Wait(Math.Max(0, ms)); } catch (AggregateException) { return true; } }
        /// <summary>What Windows read in it at first glance: quick, and not exact.</summary>
        public string Rough = "";
        public List<string> Guess = new List<string>();       // what the program has worked out from that
        /// <summary>There are words in it that have not been copied out yet.</summary>
        public bool Wordy { get { return Late && copying != null && text.Length == 0 && (Glance.Blind || Rough.Count(char.IsLetterOrDigit) >= 12); } }
        /// <summary>The careful reading brought nothing that the first glance did not have.</summary>
        public bool Agrees { get; private set; }
        /// <summary>What is there of it now, without waiting.</summary>
        public string Soon { get { return text; } }
        public bool Late, Known;       // Late: its words come after it. Known: they have been handed on
        /// <summary>Its words are being copied out while everything else goes on.</summary>
        public void Copy(Func<string> work) { Late = true; copying = Task.Run(() => { string t = work(); if (string.IsNullOrEmpty(t)) { Agrees = true; return; } var facts = Facts(t); var more = new List<string>(Sure); more.AddRange(facts); Agrees = Rough.Length > 0 && Glance.Same("图里写着：\n" + Rough, t) && new HashSet<string>(facts.Select(Glance.Bare)).SetEquals(Guess.Select(Glance.Bare)); Sure = more; text = t; }); }
        internal static List<string> Facts(string t) { var l = new List<string>(); if (t.Length < 60000) l.AddRange(Audit.Of(t, DateTime.Today)); l.AddRange(Dayof.Of(t, DateTime.Now)); return l; }
        public string Name = "", Title = "", Path, Marked; public List<string> Sure = new List<string>(); public List<byte[]> Shown = new List<byte[]>(); public string From, Address; public List<KeyValuePair<string, string>> Swaps; public string Stamp, Same; public bool Whole;       // Stamp: what the file looked like when it was read. Same: the name under which the very same thing is there already. Whole: nothing of it was left out the last time it was shown. From, Swaps: a Word file, and what is to be changed in it. Sure: what the program has worked out about it, which is certain
        public bool New = true;

        /// <summary>The way it stands in front of the model. A long one keeps its beginning and its end.</summary>
        public string Told(int most, bool soon = false)
        {
            string t = (soon ? Soon : Text).Trim('\n'); if (Title.StartsWith("js ", StringComparison.Ordinal) && t.StartsWith("<svg", StringComparison.Ordinal)) t = "（一张画好的图，svg，" + t.Length + " 个字，不用看）"; if (t.Length > most) t = t.Substring(0, most * 3 / 4) + "\n……（中间省了 " + (t.Length - most) + " 个字，要看就 read {" + Name + "} 的 某部分）……\n" + t.Substring(t.Length - most / 4);
            if (t.Length == 0 && Rough.Length > 0 && Wordy) t = "（下面是电脑一眼认出来的字，会认错、会丢小数点，只用来提醒图里有哪些内容；数和名字一律照图）\n" + Yanzi.Scene.Cut(Rough, Math.Min(most, 3000)) + (Guess.Count > 0 ? "\n照这些字算出来的（图上真这么写，就一定对）：\n- " + string.Join("\n- ", Guess) : "");
            return "【{" + Name + "}】" + Title + (t.Length > 0 ? "\n" + t : "") + (Shown.Count > 0 ? "\n（" + (Shown.Count > 1 ? Shown.Count + " 张图" : "图") + "附在后面）" : "") + (Sure.Count > 0 ? "\n程序核对过，这几条一定对：\n- " + string.Join("\n- ", Sure) : "");
        }
    }

    /// <summary>Reads what is on the disk without opening a window: a file by what it really is, a folder with the beginning of everything in it.</summary>
    static class Paper
    {
        /// <summary>The usual ending of a kind that has only one.</summary>
        static readonly Dictionary<string, string> truly9 = new Dictionary<string, string> { { "pdf", ".pdf" }, { "word", ".docx" }, { "excel", ".xlsx" }, { "slides", ".pptx" }, { "zip", ".zip" } };
        static readonly Dictionary<string, string> ends = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { ".pdf", "pdf" }, { ".docx", "word" }, { ".docm", "word" }, { ".xlsx", "excel" }, { ".xlsm", "excel" }, { ".pptx", "slides" }, { ".zip", "zip" }, { ".png", "picture" }, { ".jpg", "picture" }, { ".jpeg", "picture" }, { ".bmp", "picture" }, { ".gif", "picture" }, { ".tif", "picture" }, { ".tiff", "picture" }, { ".doc", "old" }, { ".xls", "old" }, { ".ppt", "old" }, { ".txt", "text" }, { ".csv", "text" }, { ".md", "text" }, { ".json", "text" }, { ".log", "text" }, { ".ini", "text" }, { ".xml", "text" }, { ".html", "text" }, { ".htm", "text" }, { ".srt", "text" }, { ".tsv", "text" } };

        internal static byte[] Bytes(string path, int most)
        {
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { var b = new byte[(int)Math.Min(f.Length, most)]; for (int got = 0; got < b.Length; ) { int n = f.Read(b, got, b.Length - got); if (n <= 0) { Array.Resize(ref b, got); break; } got += n; } return b; }
        }

        static string Day(DateTime t) { return t.ToString(t.Year == DateTime.Now.Year ? "M月d日 HH:mm" : "yyyy年M月d日"); }

        /// <summary>One file. eyes: copies out the words of a picture, or null when nobody is there to look.</summary>
        public static Stock Of(string path, Func<byte[], string> eyes) { return Meter.In('b', () => Of7(path, eyes)); }
        static Stock Of7(string path, Func<byte[], string> eyes)
        {
            path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('「', '」', '"', '“', '”').Trim()); if (Directory.Exists(path)) return Folder(path); var inner = Regex.Match(path, @"^(?<z>.+?\.zip)[\\/]+(?<e>.+)$", RegexOptions.IgnoreCase); if (inner.Success && File.Exists(inner.Groups["z"].Value)) return Within(inner.Groups["z"].Value, inner.Groups["e"].Value, eyes); if (!File.Exists(path)) throw new Miss(Absent(path));
            var info = new FileInfo(path); byte[] b; try { b = Bytes(path, 60000000); } catch (IOException) { string who = Stuff.Holder(path); throw new Miss("「" + info.Name + "」正被" + (who == null ? "别的程序" : "「" + who + "」") + "占着，现在读不了"); } catch (UnauthorizedAccessException) { throw new Miss("没有权限读「" + info.Name + "」"); }
            var s = new Stock { Path = path }; string kind = Stuff.Kind(b), should, end = System.IO.Path.GetExtension(path); bool known = ends.TryGetValue(end, out should); s.Title = path + "（" + Stuff.Called[kind] + "，" + (info.Length < 1024 ? info.Length + " 字节" : Stuff.Told(info.Length)) + "，" + Day(info.LastWriteTime) + " 改的）"; if (known && should != kind && !(should == "text" && kind == "other") && b.Length > 3) s.Sure.Add("名字是 " + end + "，其实是" + Stuff.Called[kind] + (truly9.ContainsKey(kind) ? "。里面没有坏，只是扩展名错了：rename " + path + " = " + System.IO.Path.GetFileNameWithoutExtension(path) + truly9[kind] + " 就能打开，样子一点不变，不用重做一份" : "")); if (info.Length == 0) { s.Sure.Add("是空文件，0 字节"); return s; } string came = Origin.From(path); if (came != null) s.Sure.Add(came);
            string how = null; switch (kind)
            {
                case "pdf": { int pages = Pdf.Count(b); if (pages > 0) s.Title = s.Title.Replace("PDF，", "PDF，" + pages + " 页，"); } string said8 = Pdf.Text(b); if (said8 != null) s.Text = said8; else { s.Shown = Yanzi.Leaf.Shown(b, 4) ?? Pdf.Shown(b, 4); s.Sure.Add(s.Shown.Count > 0 ? "是扫描件，里面是图，没有文字" : "读不出文字：可能加了密，或者是少见的扫描格式"); } break;
                case "excel": s.Text = Body.Leaves(path) ?? ""; try { s.Sure.AddRange(Cells.Of(b)); } catch (InvalidDataException) { s.Sure.Add("表格文件坏了，只读出了一部分"); } catch (System.Xml.XmlException) { s.Sure.Add("表格文件坏了，只读出了一部分"); } break;
                case "word": s.Text = Body.Leaves(path) ?? ""; break;
                case "slides": s.Text = Deck.Words(b) ?? ""; break;
                case "zip": s.Text = Packed(b); break;
                case "picture": { var j = Body.Shot(path, 1600); if (j != null) s.Shown.Add(j); using (var i = Image.FromStream(new MemoryStream(b), false, false)) s.Title = s.Title.Replace("图片，", "图片，" + Sized(i) + "，"); foreach (var c in Codes.Read(b)) s.Sure.Add("图里的二维码写的是：" + Yanzi.Scene.Cut(c, 900)); break; }
                case "sound": case "film": s.Text = Film.About(path) ?? ""; if (kind == "film" && s.Text.EndsWith("只有声音", StringComparison.Ordinal)) s.Title = s.Title.Replace("（视频", "（声音文件"); break;
                case "photo": s.Sure.Add("这种图片格式程序直接打不开，要 open 它再看屏幕"); break;
                case "old": if (end.Equals(".msi", StringComparison.OrdinalIgnoreCase)) { string by = Origin.Signed(path); s.Text = "安装包。没有运行它"; if (by != null) s.Sure.Add(by); break; } s.Text = Runs(b); s.Sure.Add("老格式，文字是从里面抠出来的，次序和格子可能不对，要看准就 open 它"); break;
                case "program": { var v = System.Diagnostics.FileVersionInfo.GetVersionInfo(path); s.Text = "它自己写的名字：" + v.ProductName + " " + v.ProductVersion + "，说明：" + v.FileDescription + "，公司：" + (string.IsNullOrWhiteSpace(v.CompanyName) ? "没有写" : v.CompanyName) + (string.IsNullOrEmpty(v.OriginalFilename) ? "" : "，原来的文件名：" + v.OriginalFilename) + "。没有运行它，这些是从文件里读的"; string by = Origin.Signed(path); if (by != null) s.Sure.Add(by); break; }
                case "text": s.Text = Stuff.Decode(b, out how); if (how != null) s.Sure.Add("不是按 UTF-8 写的，是 " + how + "。直接用记事本或 Excel 打开会乱码，上面已经转成正常的字"); break;
                default: s.Text = ""; break;
            }
            if (s.Text.Length == 0 && s.Shown.Count > 0 && eyes != null) { var shown = s.Shown.ToList(); s.Rough = string.Join("\n\n", shown.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(j => Glance.Told(Glance.Rows(j))).Where(x => x.Length > 0)); if (s.Rough.Length > 0) s.Guess = Stock.Facts("图里写着：\n" + s.Rough); s.Copy(() => { var said = shown.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(eyes).Where(x => x != null).ToList(); return said.Count > 0 ? "图里写着：\n" + string.Join("\n\n", said) : null; }); return s; } if (s.Text.Length > 0 && s.Text.Length < 60000 && kind != "zip" && kind != "sound" && kind != "film") s.Sure.AddRange(Audit.Of(s.Text, DateTime.Today)); return s;
        }

        /// <summary>What else lies in the folder of the files that were named, and one level below: an older one, the export it was made from. Null when there is nothing, or far too much.</summary>
        internal static string Beside(List<string> files)
        {
            var o = new List<string>(); int all = 0; foreach (var dir in files.Select(f => System.IO.Path.GetDirectoryName(f)).Where(d => d != null && d.Length > 3).Distinct(StringComparer.OrdinalIgnoreCase).Take(2)) try
            {
                var i = new DirectoryInfo(dir); Func<DirectoryInfo, IEnumerable<FileInfo>> some = d => d.EnumerateFiles().Take(400).Where(f => (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && !f.Name.StartsWith("~", StringComparison.Ordinal) && !files.Contains(f.FullName, StringComparer.OrdinalIgnoreCase)); Func<FileInfo, string> one = f => f.FullName.Substring(dir.Length + 1) + "（" + (f.Length < 1024 ? f.Length + " 字节" : Stuff.Told(f.Length)) + "，" + Day(f.LastWriteTime) + "）"; var near = some(i).ToList(); all += near.Count; o.AddRange(near.OrderByDescending(f => f.LastWriteTime).Take(14).Select(one)); foreach (var d in i.EnumerateDirectories().Where(d => (d.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) == 0).Take(8)) try { var l = some(d).ToList(); all += l.Count; o.AddRange(l.OrderByDescending(f => f.LastWriteTime).Take(6).Select(one)); } catch (UnauthorizedAccessException) { } catch (IOException) { }
            } catch (UnauthorizedAccessException) { } catch (IOException) { }
            return o.Count == 0 || all > 60 ? null : "同一个文件夹里还有（没有读过，用得上才读，用不上不要提）：" + string.Join("、", o.Take(24)) + (o.Count > 24 ? " 等" : "");
        }

        /// <summary>What is said when something is not there: what has a name like it, or what else is in that folder.</summary>
        internal static string Absent(string path)
        {
            string dir = null; try { dir = System.IO.Path.GetDirectoryName(path); } catch (ArgumentException) { } if (dir == null || !Directory.Exists(dir)) return "没有「" + path + "」" + (dir == null ? "" : "，连它的文件夹都没有"); var l = Directory.GetFileSystemEntries(dir).Select(System.IO.Path.GetFileName).ToList(); return "没有「" + path + "」。那个文件夹里有：" + (l.Count == 0 ? "什么都没有" : Yanzi.Scene.Cut(string.Join("、", l), 400));
        }

        /// <summary>How large a picture is the way it is seen: a telephone writes down that it was held upright, and not a taller picture.</summary>
        static string Sized(Image i) { int w = i.Width, h = i.Height; try { if (i.PropertyIdList.Contains(0x0112) && BitConverter.ToUInt16(i.GetPropertyItem(0x0112).Value, 0) >= 5) { w = i.Height; h = i.Width; } } catch (ArgumentException) { } return w + "×" + h + (h > w ? "（竖的）" : w > h ? "（横的）" : ""); }

        static ZipArchive Zipped(byte[] b) { return new ZipArchive(new MemoryStream(b), ZipArchiveMode.Read, false, Encoding.GetEncoding(54936)); }
        static byte[] Taken(ZipArchiveEntry e) { using (var from = e.Open()) using (var to = new MemoryStream()) { from.CopyTo(to); return to.ToArray(); } }

        /// <summary>What is in an archive, with the beginning of what can be read, as for a folder.</summary>
        static string Packed(byte[] b)
        {
            using (var z = Zipped(b))
            {
                var o = new StringBuilder("压缩包里有 ").Append(z.Entries.Count(e => e.Name.Length > 0)).Append(" 个文件，要读哪个就写 压缩包的路径\\里面的名字："); int seen = 0, shown = 0, many = z.Entries.Count(e => e.Name.Length > 0), most = many <= 3 ? 2500 : many <= 8 ? 500 : 160; foreach (var e in z.Entries.Where(e => e.Name.Length > 0).Take(80))
                {
                    o.Append('\n').Append(e.FullName.Replace('/', '\\')).Append(" | ").Append(e.Length < 1024 ? e.Length + " 字节" : Stuff.Told(e.Length)).Append(" | ").Append(Day(e.LastWriteTime.LocalDateTime)); if (e.Length > 0 && e.Length < 30000000 && shown < 60 && Regex.IsMatch(e.Name, @"\.(?:jpe?g|png|bmp|gif|tiff?)$", RegexOptions.IgnoreCase)) { shown++; try { var pic = Taken(e); using (var im = Image.FromStream(new MemoryStream(pic), false, false)) o.Append(" | ").Append(Sized(im)); var when = Taken(pic); if (when != null) o.Append(" | 拍于 ").Append(when.Value.ToString("yyyy-MM-dd HH:mm")); } catch (ArgumentException) { o.Append(" | 坏了，打不开"); } catch (InvalidDataException) { o.Append(" | 坏了，读不出来"); } continue; } if (e.Length == 0 || e.Length > 400000 || ++seen > 12) continue;
                    try { byte[] x = Taken(e); string how, kind = Stuff.Kind(x), t = kind == "text" ? Stuff.Decode(x, out how) : kind == "pdf" ? Pdf.Text(x) ?? "" : ""; t = Regex.Replace(t.Trim(), @"\s*\n\s*", " ⏎ "); if (t.Length > 0) o.Append(" | ").Append(t.Length > most ? t.Substring(0, most) + "……（只列了开头）" : t); } catch (InvalidDataException) { o.Append(" | 坏了，读不出来"); }
                }
                return o.ToString();
            }
        }

        /// <summary>One file out of an archive, read without unpacking the rest.</summary>
        static Stock Within(string zip, string name, Func<byte[], string> eyes)
        {
            using (var z = Zipped(Bytes(zip, 200000000)))
            {
                string want = name.Replace('/', '\\').Trim('\\'); var l = z.Entries.Where(e => e.Name.Length > 0).ToList(); var one = l.FirstOrDefault(e => string.Equals(e.FullName.Replace('/', '\\'), want, StringComparison.OrdinalIgnoreCase)) ?? l.FirstOrDefault(e => string.Equals(e.Name, System.IO.Path.GetFileName(want), StringComparison.OrdinalIgnoreCase)); if (one == null) throw new Miss("「" + System.IO.Path.GetFileName(zip) + "」里没有「" + want + "」，里面有：" + Yanzi.Scene.Cut(string.Join("、", l.Select(e => e.FullName)), 400)); if (one.Length > 60000000) throw new Miss("「" + one.Name + "」太大了，先 unzip 再读");
                string at = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "yanzi-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(at); string file = System.IO.Path.Combine(at, one.Name); try { File.WriteAllBytes(file, Taken(one)); File.SetLastWriteTime(file, one.LastWriteTime.LocalDateTime); var s = Of(file, eyes); s.Title = s.Title.Replace(file, zip + "\\" + one.FullName.Replace('/', '\\')); s.Path = zip + "\\" + one.FullName.Replace('/', '\\'); return s; } finally { Directory.Delete(at, true); }
            }
        }

        /// <summary>Single files out of an archive into a folder, in the order in which they were asked for. The archive stays as it is.</summary>
        internal static List<string> Out(string zip, IEnumerable<string> names, string into)
        {
            var o = new List<string>(); using (var z = Zipped(Bytes(zip, 1000000000))) { var l = z.Entries.Where(e => e.Name.Length > 0).ToList(); foreach (var name in names) { string want = name.Replace('/', '\\').Trim('\\'); var one = l.FirstOrDefault(e => string.Equals(e.FullName.Replace('/', '\\'), want, StringComparison.OrdinalIgnoreCase)) ?? l.FirstOrDefault(e => string.Equals(e.Name, System.IO.Path.GetFileName(want), StringComparison.OrdinalIgnoreCase)); if (one == null) throw new Miss("「" + System.IO.Path.GetFileName(zip) + "」里没有「" + want + "」，里面有：" + Yanzi.Scene.Cut(string.Join("、", l.Select(e => e.FullName)), 400)); string at = System.IO.Path.Combine(into, one.Name); if (File.Exists(at)) throw new Miss("那边已经有「" + one.Name + "」了，没有盖掉它。换个文件夹"); File.WriteAllBytes(at, Taken(one)); File.SetLastWriteTime(at, one.LastWriteTime.LocalDateTime); o.Add(at); } } return o;
        }
        internal static readonly Regex Inner = new Regex(@"^(?<z>[A-Za-z]:\\.+?\.zip)\\(?<e>.+)$", RegexOptions.IgnoreCase);

        /// <summary>The words that stand in an old Office file, as far as they can be told from the rest.</summary>
        static string Runs(byte[] b)
        {
            var o = new StringBuilder(); var run = new StringBuilder(); for (int i = 0; i + 1 < b.Length; i += 2) { char c = (char)(b[i] | b[i + 1] << 8); if (c >= ' ' && c < 127 || c >= '\u4E00' && c <= '\u9FFF' || c >= '\u3000' && c < '\u3020' || c >= '\uFF00' && c < '\uFF60' || c == '\r' || c == '\t' || c == '“' || c == '”' || c == '—') run.Append(c == '\r' ? '\n' : c); else { if (run.Length > 5) o.Append(run).Append('\n'); run.Length = 0; } if (o.Length > 60000) break; } if (run.Length > 5) o.Append(run); return o.ToString();
        }

        sealed class Leaf { public string Name, Begin = "", Kind = "", Odd = ""; public long Size; public DateTime At; public DateTime? Taken; public string Print, Path; }

        /// <summary>When a photo was taken, as the camera wrote it down.</summary>
        static DateTime? Taken(byte[] b)
        {
            try { using (var i = Image.FromStream(new MemoryStream(b), false, false)) { if (!i.PropertyIdList.Contains(0x9003)) return null; DateTime d; return DateTime.TryParseExact(Encoding.ASCII.GetString(i.GetPropertyItem(0x9003).Value).Trim('\0', ' '), "yyyy:MM:dd HH:mm:ss", null, System.Globalization.DateTimeStyles.None, out d) ? d : (DateTime?)null; } } catch (ArgumentException) { return null; }
        }

        /// <summary>A folder: every name with its size and its day, how each file begins, what is not what its name says, and what is there twice. Takes a second at most.</summary>
        public static Stock Folder(string dir)
        {
            dir = dir.TrimEnd('\\'); if (dir.EndsWith(":", StringComparison.Ordinal)) dir += "\\"; var here = new DirectoryInfo(dir); FileInfo[] files; DirectoryInfo[] below; try { files = here.GetFiles().Where(f => (f.Attributes & FileAttributes.System) == 0).ToArray(); below = here.GetDirectories().Where(f => (f.Attributes & (FileAttributes.System | FileAttributes.Hidden)) == 0).ToArray(); } catch (UnauthorizedAccessException) { throw new Miss("没有权限看「" + dir + "」"); }
            var order = new Yanzi.Folder.Natural(); var l = files.OrderBy(f => f.Name, order).Take(300).ToList(); int each = Math.Max(60, Math.Min(1500, 14000 / Math.Max(1, l.Count))); long until = Clock.Ms + 1200; var leaves = new Leaf[l.Count];
            Parallel.For(0, l.Count, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
            {
                var f = l[i]; var x = leaves[i] = new Leaf { Name = f.Name, Size = f.Length, At = f.LastWriteTime, Path = f.FullName }; if (Clock.Ms > until || f.Length > 40000000) return; try
                {
                    byte[] b = Bytes(f.FullName, 40000000); if (b.Length == 0) { x.Odd = "空文件"; return; } x.Kind = Stuff.Kind(b); string should; if (ends.TryGetValue(f.Extension, out should) && should != x.Kind && !(should == "text" && x.Kind == "other") && b.Length > 3) x.Odd = "其实是" + Stuff.Called[x.Kind]; if (b.Length > 16 && b.Length < 20000000) using (var h = MD5.Create()) x.Print = Convert.ToBase64String(h.ComputeHash(b));
                    string how, t = x.Kind == "text" ? Stuff.Decode(b, out how) : x.Kind == "pdf" ? (l.Count <= 60 && b.Length < 8000000 ? Pdf.Count(b) + " 页：" : "") + (Pdf.Text(b) ?? "（扫描件，没有文字）") : x.Kind == "word" || x.Kind == "excel" ? Body.Leaves(f.FullName) ?? "" : x.Kind == "slides" ? Deck.Words(b) ?? "" : x.Kind == "zip" ? Packed(b) : ""; if (x.Kind == "picture") { x.Taken = Taken(b); using (var im = Image.FromStream(new MemoryStream(b), false, false)) t = Sized(im); } else if ((x.Kind == "sound" || x.Kind == "film") && l.Count <= 40) t = Film.About(f.FullName) ?? "";
                    t = Regex.Replace(t.Trim(), @"\s*\n\s*", " ⏎ "); x.Begin = t.Length > each ? t.Substring(0, each) + "…" : t;
                }
                catch (IOException) { string who = Stuff.Holder(f.FullName); x.Odd = "正被" + (who ?? "别的程序") + "占着"; } catch (UnauthorizedAccessException) { x.Odd = "没有权限读"; } catch (InvalidDataException) { x.Odd = "坏了，打不开"; } catch (System.Xml.XmlException) { x.Odd = "坏了，打不开"; } catch (ArgumentException) { }
            });
            foreach (var g in leaves.Where(x => x.Print != null).GroupBy(x => x.Print).Where(g => g.Count() > 1)) { var first = g.OrderBy(x => x.Name.Length).First(); foreach (var x in g) if (x != first) x.Odd += (x.Odd.Length > 0 ? "，" : "") + "和 " + first.Name + " 一模一样"; }
            string twins = Twins.Wanted ? Twins.About(leaves.Where(x => x.Kind == "picture").Select(x => x.Path)) : null;
            var o = new StringBuilder(); foreach (var d in below.OrderBy(d => d.Name, order).Take(60)) { int n = 0; string some = ""; try { var inner = d.GetFileSystemInfos(); n = inner.Length; some = string.Join("、", inner.Take(8).Select(x => x.Name)); } catch (UnauthorizedAccessException) { } catch (IOException) { } o.Append("[文件夹] ").Append(d.Name).Append(" | ").Append(n == 0 ? "空的" : n + " 项：" + some + (n > 8 ? "…" : "")).Append('\n'); }
            foreach (var x in leaves) o.Append(x.Name).Append(" | ").Append(x.Size < 1024 ? x.Size + " 字节" : Stuff.Told(x.Size)).Append(" | ").Append(Day(x.At)).Append(x.Taken != null ? " | 拍于 " + x.Taken.Value.ToString("yyyy-MM-dd HH:mm") : x.Kind == "picture" && leaves.Any(y => y.Taken != null) ? " | 里面没有写拍摄时间" : "").Append(x.Odd.Length > 0 ? " | 【" + x.Odd + "】" : "").Append(x.Begin.Length > 0 ? " | " + x.Begin : "").Append('\n');
            return new Stock { Path = dir, Title = "文件夹 " + dir + "：" + files.Length + " 个文件" + (below.Length > 0 ? "，" + below.Length + " 个文件夹" : "") + "。每行是 名字 | 大小 | 修改时间 | 内容开头" + (leaves.Any(x => x.Kind == "picture") ? "，图片只写了尺寸，上面是什么要 read 那张图才知道" : "") + (files.Length > l.Count ? "（只列了前 " + l.Count + " 个）" : ""), Text = files.Length + below.Length == 0 ? "（空文件夹）" : o.ToString(), Sure = twins == null ? new List<string>() : new List<string> { twins } };
        }

        /// <summary>The file in an archive that these words begin with: the longest name that is really in there, or else the first word.</summary>
        static string Inside(string zip, string rest)
        {
            rest = rest.Replace('/', '\\'); try { using (var z = Zipped(Bytes(zip, 200000000))) { string best = z.Entries.Where(e => e.Name.Length > 0).SelectMany(e => new[] { e.FullName.Replace('/', '\\'), e.Name }).Where(n => rest.StartsWith(n, StringComparison.OrdinalIgnoreCase)).OrderByDescending(n => n.Length).FirstOrDefault(); if (best != null) return best; } }
            catch (InvalidDataException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } return Regex.Match(rest, @"^[^\s，。；、：！？（）,;]*").Value.TrimEnd('\\');
        }

        static readonly Regex drive = new Regex(@"(?<![A-Za-z])[A-Za-z]:\\");
        /// <summary>The paths in a sentence. A name can hold spaces, and in Chinese the next word stands right behind it: the longest beginning that is there is the one that is meant.</summary>
        public static List<string> Named(string goal)
        {
            var o = new List<string>(); foreach (Match m in drive.Matches(goal))
            {
                string rest = goal.Substring(m.Index); int stop = rest.IndexOfAny(new[] { '\n', '"', '”', '」', '<', '>', '|', '*', '?' }, 3); if (stop > 0) rest = rest.Substring(0, stop); var next = drive.Match(rest, 3); if (next.Success) rest = rest.Substring(0, next.Index); string whole = null; for (int n = rest.Length; n >= 3; n--) { string p = rest.Substring(0, n).TrimEnd(' ', '\\'); if (p.Length < 3) p += "\\"; if (File.Exists(p) || Directory.Exists(p)) { whole = p; break; } } if (whole != null && whole.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && rest.Length > whole.Length + 1 && (rest[whole.Length] == '\\' || rest[whole.Length] == '/')) { string leaf = Inside(whole, rest.Substring(whole.Length + 1)); o.Add(leaf.Length > 0 ? whole + "\\" + leaf : whole); continue; }
                var plain = Regex.Match(rest, @"^[A-Za-z]:\\[^\s，。；、：！？（）,;]*"); if (whole != null && (whole.Length > 3 || plain.Value.Length <= 4)) { if (plain.Value.Length > whole.Length + 1 && Regex.IsMatch(plain.Value, @"\.\w{1,5}$") && plain.Value.StartsWith(whole, StringComparison.OrdinalIgnoreCase) && Directory.Exists(whole)) { o.Add(plain.Value); continue; } o.Add(whole); } else if (plain.Success && plain.Value.Length > 3) o.Add(plain.Value);
            }
            return o.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    sealed partial class Body
    {
        internal static byte[] Shot(string path, int most) { return Shot9(path, most); }

        /// <summary>The words of a Word file, or every sheet of an Excel file under its name.</summary>
        internal static string Leaves(string path)
        {
            string one = Office9(path); var l = leaves4; var hidden = hidden4; if (one == null) return null; if (l == null || l.Count == 0) return one; string all = l.Count == 1 ? l[0].Value : string.Join("\n\n", l.Select(x => "【工作表 " + x.Key + "】\n" + x.Value)); return hidden != null && hidden.Count > 0 ? all + "\n（还有隐藏的工作表：" + string.Join("、", hidden) + "）" : all;
        }
    }
}
