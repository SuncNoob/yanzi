using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Yanzi
{
    /// <summary>What a file really is and says, whatever its name promises: people rename a PDF to .docx, and a table from Taipei is not written the way one from Beijing is.</summary>
    static class Stuff
    {
        /// <summary>By its first bytes: pdf, word, excel, slides, zip, picture, photo (one that Windows itself cannot open), old (Office before 2007), program, text or other.</summary>
        static readonly Regex years9 = new Regex(@"(?<!\d)20\d\d(?!\d)"), past9 = new Regex("去年|前年|往年|历年|历史|上一?年|同比"), dated9 = new Regex(@"(?<!\d)(?<y>20\d\d)(?<a>\s*[年\-/.]\s*)(?<m>\d{1,2})(?<b>\s*[月\-/.]\s*)(?<d>\d{1,2})(?!\d)");
        /// <summary>A model was taught in another year than this one, and writes that. When nobody has named the year (known: all that was said and read), a year in what it looks up is this one, and so is the year of a day that is today or close to it.</summary>
        public static string Thisyear(string text, string known, DateTime now, bool whole)
        {
            if (string.IsNullOrEmpty(text) || past9.IsMatch(known ?? "")) return text; Func<string, bool> old = y => int.Parse(y) < now.AddMonths(1).Year && int.Parse(y) >= now.Year - 2 && (known ?? "").IndexOf(y, StringComparison.Ordinal) < 0; if (whole) { string to = years9.Replace(text, m => old(m.Value) && int.Parse(m.Value) < now.Year ? now.Year.ToString() : m.Value); return to == text ? text : Regex.Replace(to, @"(?<!\d)(20\d\d年?)(?:[\s\-–~至到、]+\1)+(?!\d)", "$1"); }
            return dated9.Replace(text, m => { int mo = int.Parse(m.Groups["m"].Value), d = int.Parse(m.Groups["d"].Value); if (!old(m.Groups["y"].Value) || mo < 1 || mo > 12 || d < 1 || d > DateTime.DaysInMonth(now.Year, mo)) return m.Value; var next = now.AddMonths(1); if (mo == next.Month && Regex.IsMatch(known ?? "", "下个?月") && int.Parse(m.Groups["y"].Value) < next.Year) return next.Year + m.Value.Substring(4); double off = (new DateTime(now.Year, mo, d) - now.Date).TotalDays; return Math.Abs(off) <= 7 ? now.Year + m.Value.Substring(4) : m.Value; });
        }

        public static string Kind(byte[] b)
        {
            if (b.Length < 4) return "text"; Func<string, bool> has = s => { for (int i = 0; i < s.Length; i++) if (i >= b.Length || b[i] != s[i]) return false; return true; };
            if (Encoding.ASCII.GetString(b, 0, Math.Min(1024, b.Length)).IndexOf("%PDF", StringComparison.Ordinal) >= 0) return "pdf"; if (has("PK\u0003\u0004"))
            {
                try { using (var z = new ZipArchive(new MemoryStream(b), ZipArchiveMode.Read)) return z.GetEntry("word/document.xml") != null ? "word" : z.GetEntry("xl/workbook.xml") != null ? "excel" : z.GetEntry("ppt/presentation.xml") != null ? "slides" : "zip"; } catch (InvalidDataException) { return "zip"; }
            }
            if (b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF || b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E || has("GIF8") || has("BM") && b.Length > 60 && BitConverter.ToInt32(b, 2) == b.Length || has("II*\0") || has("MM\0*")) return "picture"; if (has("RIFF") && b.Length > 12 && b[8] == 'W' && b[9] == 'E') return "photo"; if (b.Length > 12 && b[4] == 'f' && b[5] == 't' && b[6] == 'y' && b[7] == 'p') { string brand = Encoding.ASCII.GetString(b, 8, 4); return Regex.IsMatch(brand, "^(?:hei|hev|mif|msf|avi)") ? "photo" : brand.StartsWith("M4A", StringComparison.Ordinal) ? "sound" : "film"; }
            if (has("RIFF") && b.Length > 12 && b[8] == 'W' && b[9] == 'A' || has("ID3") || has("fLaC") || has("OggS") || has("#!AM") || b[0] == 0xFF && (b[1] == 0xFB || b[1] == 0xF3 || b[1] == 0xF2 || b[1] == 0xF1 || b[1] == 0xF9)) return "sound"; if (has("RIFF") && b.Length > 12 && b[8] == 'A' && b[9] == 'V' || b[0] == 0x1A && b[1] == 0x45 && b[2] == 0xDF && b[3] == 0xA3 || b[0] == 0x30 && b[1] == 0x26 && b[2] == 0xB2 && b[3] == 0x75) return "film";
            if (b[0] == 0xD0 && b[1] == 0xCF && b[2] == 0x11) return "old"; if (has("MZ")) return "program"; if (b[0] == 0xFF && b[1] == 0xFE || b[0] == 0xFE && b[1] == 0xFF) return "text"; int none = b.Take(4000).Count(x => x == 0); return none == 0 || none > Math.Min(4000, b.Length) / 3 && Wide(b) != null ? "text" : "other";
        }
        public static readonly Dictionary<string, string> Called = new Dictionary<string, string> { { "pdf", "PDF" }, { "word", "Word 文档" }, { "excel", "Excel 表格" }, { "slides", "PPT" }, { "zip", "压缩包" }, { "picture", "图片" }, { "photo", "图片" }, { "old", "老格式的 Office 文件" }, { "program", "程序" }, { "sound", "声音文件" }, { "film", "视频" }, { "text", "文字文件" }, { "other", "二进制文件" } };

        static Encoding Wide(byte[] b) { int odd = 0, even = 0, n = Math.Min(4000, b.Length); for (int i = 0; i < n; i++) if (b[i] == 0) if (i % 2 == 1) odd++; else even++; return odd > n / 4 && even < n / 40 ? Encoding.Unicode : even > n / 4 && odd < n / 40 ? Encoding.BigEndianUnicode : null; }

        const string often = "的一是不了在人有我他这个们中来上大为和国地到以说时要就出会可也你对生能而子那得于着下自之年过发后作里用道行所然家种事成方多经么去法学如都同现当没动面起看定天分还进好小部其些主样理心她本前开但因只从想实日军者意无力它与长把机十民第公此已工使情明性知全三又关点正业外将两高间由问很最重并物手应战向头文体政美相见被利什二等产或新己制身果加西斯月话合回特代内信表化老给世位次度门任常先海通教儿原东声提立及比员解水名真论处走义各入几口认条平系气题活尔更别打女变四神总何电数安少报才结反受目太量再感建务做接必场件计管期市直德资命山金指克许统区保至队形社便空决治展马科司五基眼书非则听白却界达光放强即像难且权思王象完设式色路记南品住告类求据程北边死张该交规万取拉格望觉术领共确传师观清今切院让识候带导争运姓名地址备注编号单价客户订产库存这個們來為國說時會對學過發後裡種經麼樣沒當動還進實軍無與長機間問關點業將兩高門體見產應戰頭話報結題變數場計區隊決馬書聽達強難權術領確傳師觀讓識帶導爭運電備註編號單價庫訂戶總數量貨價";
        static readonly HashSet<char> known = new HashSet<char>(often);
        static double Sense(string t) { int han = 0, good = 0, bad = 0; foreach (char c in t) { if (c >= '\u4E00' && c <= '\u9FFF') { han++; if (known.Contains(c)) good++; } else if (c == '\uFFFD' || c >= '\uE000' && c <= '\uF8FF' || c >= '\u3400' && c <= '\u4DBF' || c >= '\u0080' && c < '\u00A0') bad++; } return han + bad == 0 ? 0.5 : (good - 2.0 * bad) / (han + bad); }

        /// <summary>Each of the old ways keeps its few thousand everyday characters together in one place. Read the right way, nearly all of a text comes from there; read the wrong way, much of it does not.</summary>
        static double Firsts(byte[] b, string read, int id)
        {
            int all = 0, first = 0; for (int i = 0; i < b.Length; i++) { if (b[i] < 0x81) continue; if (id == 932 && b[i] >= 0xA1 && b[i] <= 0xDF || i + 1 >= b.Length) continue; int a = b[i], c = b[++i]; if (id == 54936 ? a >= 0xA1 && a <= 0xA9 && c >= 0xA1 : id == 950 ? a >= 0xA1 && a <= 0xA3 : a <= 0x84) continue; all++; if (id == 54936 ? a >= 0xB0 && a <= 0xD7 && c >= 0xA1 : id == 950 ? a >= 0xA4 && a <= 0xC6 && (c >= 0x40 && c <= 0x7E || c >= 0xA1 && c <= 0xFE) : a >= 0x88 && a <= 0x97) first++; } return all == 0 ? 0.5 : first / (double)all;
        }

        /// <summary>The words of a text file. how: the way it was written, when that is not the usual one. Of the old ways that fit, the one that gives the more common characters is the right one.</summary>
        public static string Decode(byte[] b, out string how)
        {
            how = null; string t; if (b.Length > 1 && b[0] == 0xFF && b[1] == 0xFE) t = Encoding.Unicode.GetString(b); else if (b.Length > 1 && b[0] == 0xFE && b[1] == 0xFF) t = Encoding.BigEndianUnicode.GetString(b);
            else
            {
                try { t = new UTF8Encoding(false, true).GetString(b); } catch (ArgumentException)
                {
                    var wide = Wide(b); if (wide != null) { t = wide.GetString(b); how = "UTF-16"; } else
                    {
                        byte[] some = b.Length > 60000 ? b.Take(60000).ToArray() : b; var ways = new[] { new { name = "GBK", id = 54936 }, new { name = "Big5（繁体）", id = 950 }, new { name = "Shift-JIS（日文）", id = 932 } }.Select(x => { var e = Encoding.GetEncoding(x.id, new EncoderReplacementFallback("?"), new DecoderReplacementFallback("\uFFFD")); string s = e.GetString(some); double v = 0.4 * Sense(s) + 0.6 * Firsts(some, s, x.id); if (x.id == 932) v += s.Count(c => c >= '\u3040' && c <= '\u30FF') > s.Length / 12 ? 0.5 : -0.3; if (x.id == 54936) v += 0.06; return new { x.name, e, v }; }).OrderByDescending(x => x.v).ToList();
                        t = ways[0].e.GetString(b); how = ways[0].name;
                    }
                }
            }
            return t.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');
        }

        [StructLayout(LayoutKind.Sequential)] struct WHO { public int Pid; public System.Runtime.InteropServices.ComTypes.FILETIME Since; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct HOLD { public WHO Who; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string App; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Service; public int Type; public uint Status, Session; [MarshalAs(UnmanagedType.Bool)] public bool Again; }
        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] static extern int RmStartSession(out uint session, int flags, StringBuilder key);
        [DllImport("rstrtmgr.dll")] static extern int RmEndSession(uint session);
        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] static extern int RmRegisterResources(uint session, uint files, string[] names, uint apps, WHO[] who, uint services, string[] called);
        [DllImport("rstrtmgr.dll")] static extern int RmGetList(uint session, out uint needed, ref uint n, [In, Out] HOLD[] list, ref uint why);

        /// <summary>A program that has a file open. Fixed: a service, the desktop itself or a part of Windows, which nobody closes.</summary>
        internal sealed class Grip { public int Pid; public string Name = ""; public bool Window, Fixed; public DateTime Since; }

        /// <summary>The programs that have these files open. Empty when none has, or Windows does not say.</summary>
        internal static List<Grip> Holders(params string[] files)
        {
            var o = new List<Grip>(); uint s; if (RmStartSession(out s, 0, new StringBuilder(64)) != 0) return o; try
            {
                if (RmRegisterResources(s, (uint)files.Length, files, 0, null, 0, null) != 0) return o; uint need, n = 12, why = 0; var l = new HOLD[12]; if (RmGetList(s, out need, ref n, l, ref why) != 0) return o; int me, here; using (var p = System.Diagnostics.Process.GetCurrentProcess()) { me = p.Id; here = p.SessionId; }
                foreach (var x in l.Take((int)n))
                {
                    string exe = "", a = (x.App ?? "").Trim(); bool sees = false; int at = -1; try { using (var p = System.Diagnostics.Process.GetProcessById(x.Who.Pid)) { exe = p.ProcessName; at = p.SessionId; sees = p.MainWindowHandle != IntPtr.Zero; } } catch (ArgumentException) { } catch (InvalidOperationException) { }
                    o.Add(new Grip { Pid = x.Who.Pid, Name = a.Length == 0 ? exe : exe.Length == 0 || a.IndexOf(exe, StringComparison.OrdinalIgnoreCase) >= 0 ? a : a + "（" + exe + "）", Window = sees, Fixed = x.Type == 3 || x.Type == 4 || x.Type == 1000 || x.Who.Pid == me || at != here, Since = DateTime.FromFileTime((long)x.Who.Since.dwHighDateTime << 32 | (uint)x.Who.Since.dwLowDateTime) });
                }
                return o;
            }
            catch (DllNotFoundException) { return o; } finally { RmEndSession(s); }
        }
        /// <summary>Which program has these files open. Null when none has, or Windows does not say.</summary>
        public static string Holder(params string[] files) { var l = Holders(files); return l.Count == 0 ? null : string.Join("、", l.Select(x => x.Name).Where(x => x.Length > 0).Distinct()); }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr safe, uint how, uint flags, IntPtr like);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, uint what, IntPtr w, IntPtr l);
        /// <summary>Those of the files that cannot be moved, renamed or deleted because somebody has them open. Of a folder, the files in it count.</summary>
        internal static List<string> Stuck(IEnumerable<string> files)
        {
            return files.SelectMany(f => { if (!Directory.Exists(f)) return new[] { f }; try { return Directory.EnumerateFiles(f, "*", SearchOption.AllDirectories).Take(400).ToArray(); } catch (IOException) { return new string[0]; } catch (UnauthorizedAccessException) { return new string[0]; } }).Where(File.Exists).Take(600).Where(f => { using (var h = CreateFile(f, 0x10000, 7, IntPtr.Zero, 3, 0x200000, IntPtr.Zero)) { int no = Marshal.GetLastWin32Error(); return h.IsInvalid && no == 32; } }).ToList();
        }
        /// <summary>Closes a program that has files open: the window they are in by its own cross, so that it can ask about what has not been saved. One without any window is ended.</summary>
        internal static void Close(Grip g, List<string> files)
        {
            if (g.Fixed) return; try
            {
                using (var p = System.Diagnostics.Process.GetProcessById(g.Pid))
                {
                    if (Math.Abs((p.StartTime - g.Since).TotalSeconds) > 3) return; if (!g.Window) { p.Kill(); p.WaitForExit(2000); return; } var its = Windows.All().Where(w => w.Pid == g.Pid && w.Title.Length > 0).ToList(); var hit = its.Where(w => files.Any(f => w.Title.IndexOf(Path.GetFileNameWithoutExtension(f), StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
                    if (hit.Count == 0 && its.Count > 1) return; if (its.Count == 0) p.CloseMainWindow(); else foreach (var w in hit.Count > 0 ? hit : its) PostMessage(w.Handle, 0x10, IntPtr.Zero, IntPtr.Zero);       // of several windows only the one that the file is in, and none when nobody can tell which
                }
            }
            catch (ArgumentException) { } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
        }

        // ---- what fills a disk

        [StructLayout(LayoutKind.Sequential, Pack = 4, CharSet = CharSet.Unicode)] struct FOUND { public uint Kind; public long A, B, C; public uint High, Low, R0, R1; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string Short; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr FindFirstFileEx(string at, int level, out FOUND f, int op, IntPtr filter, int flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool FindNextFile(IntPtr h, out FOUND f);
        [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr h);
        [StructLayout(LayoutKind.Sequential)] struct BIN { public int Size; public long Bytes, Items; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, ref BIN b);

        sealed class Heap { public string At; public long Bytes; public int Files; }

        /// <summary>Adds up a folder with all that is below it. Files of 200 MB and more are noted by themselves. Links to other places are not followed.</summary>
        static void Sum(string dir, Heap into, List<KeyValuePair<string, long>> big, long until)
        {
            var open = new Stack<string>(); open.Push(dir); while (open.Count > 0 && Clock.Ms < until)
            {
                string d = open.Pop(); FOUND f; IntPtr h = FindFirstFileEx(@"\\?\" + d.TrimEnd('\\') + @"\*", 1, out f, 0, IntPtr.Zero, 2); if (h == new IntPtr(-1)) continue;
                do { if (f.Name == "." || f.Name == ".." || (f.Kind & 0x400) != 0) continue; if ((f.Kind & 0x10) != 0) { open.Push(d.TrimEnd('\\') + "\\" + f.Name); continue; } long n = ((long)f.High << 32) + f.Low; into.Bytes += n; into.Files++; if (n >= 200 * Mega) lock (big) big.Add(new KeyValuePair<string, long>(d.TrimEnd('\\') + "\\" + f.Name, n)); } while (FindNextFile(h, out f)); FindClose(h);
            }
        }

        const long Giga = 1073741824, Mega = 1048576;
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static string Told(long n) { if (n >= Giga) return (n / 1073741824.0).ToString("0.0") + " GB"; if (n >= Mega) return (n / 1048576.0).ToString("0") + " MB"; return n >= 1024 ? (n / 1024) + " KB" : n + " 字节"; }

        /// <summary>What takes the room on a disk or in a folder: the largest folders two steps down, the largest files, and what Windows itself calls disposable. Only looks.</summary>
        public static string Space(string root, int most)
        {
            if (root.Length == 2 && root[1] == ':') root += "\\"; root = Path.GetFullPath(root); long until = Clock.Ms + most; var big = new List<KeyValuePair<string, long>>(); var parts = new List<Heap>(); var o = new StringBuilder(); bool disk = string.Equals(Path.GetPathRoot(root), root, StringComparison.OrdinalIgnoreCase); if (disk) { var d = new DriveInfo(root); o.Append(root + " 一共 " + Told(d.TotalSize) + "，已用 " + Told(d.TotalSize - d.TotalFreeSpace) + "，还剩 " + Told(d.TotalFreeSpace) + "\n"); }
            Func<string, IEnumerable<string>> below = d => { try { return Directory.GetDirectories(d).Where(x => (File.GetAttributes(x) & FileAttributes.ReparsePoint) == 0).ToList(); } catch (UnauthorizedAccessException) { return new string[0]; } catch (IOException) { return new string[0]; } };
            // what can be cleaned is counted beside the rest
            string home = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), win = Environment.GetFolderPath(Environment.SpecialFolder.Windows); var may = new List<string>(); var clean = Task.Run(() => Parallel.ForEach(new[] { new[] { Path.GetTempPath(), "临时文件，可以清" }, new[] { win + "\\Temp", "系统临时文件，可以清" }, new[] { win + "\\SoftwareDistribution\\Download", "更新的安装包，装完就没用了" }, new[] { home + "\\Microsoft\\Edge\\User Data\\Default\\Cache", "Edge 的缓存，可以清" }, new[] { home + "\\Google\\Chrome\\User Data\\Default\\Cache", "Chrome 的缓存，可以清" }, new[] { win + "\\..\\Windows.old", "上一个版本的 Windows，不打算退回去就可以清" }, new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), "下载文件夹，要他自己挑" } }, p => { if (!Directory.Exists(p[0])) return; var h = new Heap(); Sum(Path.GetFullPath(p[0]), h, new List<KeyValuePair<string, long>>(), until); if (h.Bytes > Mega) lock (may) may.Add(Path.GetFullPath(p[0]).TrimEnd('\\') + "  " + Told(h.Bytes) + "（" + p[1] + "）"); }));
            var jobs = new List<string>(); foreach (var a in below(root)) { string n = Path.GetFileName(a); if (Regex.IsMatch(n, "^(?:Users|Program Files|Program Files \\(x86\\)|ProgramData|用户)$", RegexOptions.IgnoreCase)) { foreach (var b in below(a)) { if (Regex.IsMatch(n, "^(?:Users|用户)$", RegexOptions.IgnoreCase)) { var inner = below(b).ToList(); if (inner.Count > 0) { foreach (var c in inner) if (Path.GetFileName(c) == "AppData") jobs.AddRange(below(c).SelectMany(below)); else jobs.Add(c); continue; } } jobs.Add(b); } } else jobs.Add(a); }
            var loose = new Heap { At = root + (disk ? "" : "\\") + "（直接放在这里的文件）" }; try { foreach (var f in new DirectoryInfo(root).GetFiles()) { loose.Bytes += f.Length; loose.Files++; if (f.Length >= 200 * Mega) big.Add(new KeyValuePair<string, long>(f.FullName, f.Length)); } } catch (UnauthorizedAccessException) { } parts.Add(loose);
            Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 12 }, d => { var h = new Heap { At = d }; Sum(d, h, big, until); lock (parts) parts.Add(h); }); bool all = Clock.Ms < until;
            o.Append("最占地方的文件夹：\n" + string.Join("\n", parts.OrderByDescending(x => x.Bytes).Where(x => x.Bytes > 30 * Mega).Take(16).Select(x => x.At + "  " + Told(x.Bytes) + "，" + x.Files + " 个文件"))); if (big.Count > 0) o.Append("\n最大的文件：\n" + string.Join("\n", big.OrderByDescending(x => x.Value).Take(12).Select(x => x.Key + "  " + Told(x.Value))));
            clean.Wait(); var bin = new BIN { Size = Marshal.SizeOf(typeof(BIN)) }; if (disk && SHQueryRecycleBin(root, ref bin) == 0 && bin.Bytes > 0) may.Add("回收站  " + Told(bin.Bytes) + "，" + bin.Items + " 个"); if (may.Count > 0) o.Append("\n可以清的地方（只是看了大小，什么都没有动）：\n" + string.Join("\n", may)); if (!all) o.Append("\n（东西太多，没有数完，大小是到目前为止的）"); return o.ToString();
        }
    }
}
