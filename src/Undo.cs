using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;

namespace Yanzi
{
    /// <summary>Whatever is changed on the disk for a wish is written down here, so that one press puts it all back. Nothing in here ever throws away what the person has done since.</summary>
    static class Undo
    {
        internal sealed class Step { public char How; public string From, To, Kept; public long Size; public DateTime At; public Func<bool> Again; public DateTime Was; public string Aside; }       // m moved, n new, w written over, b put into the bin, t words in a window
        /// <summary>The changes of one job. While another one is done it is put aside, and taken up again with it.</summary>
        public sealed class Book { internal List<Step> Steps = new List<Step>(); internal string Store; }
        static readonly object door = new object(); static Book book = new Book(); static List<Step> steps { get { return book.Steps; } set { book.Steps = value; } } static string store { get { return book.Store; } set { book.Store = value; } }
        /// <summary>The book that is written in just now.</summary>
        public static Book Open { get { lock (door) return book; } set { lock (door) book = value ?? new Book(); } }
        static T In<T>(Book b, Func<T> what) { lock (door) { var was = book; book = b ?? was; try { return what(); } finally { book = was; } } }
        public static List<string> FilesIn(Book b) { return b == null ? new List<string>() : In(b, () => Files()); }
        public static int CountIn(Book b) { return b == null ? 0 : In(b, () => Count); }
        public static string BackIn(Book b) { return b == null ? "没有可以还原的" : In(b, () => Back()); }

        /// <summary>A new wish. What came before stays as it is from here on.</summary>
        public static void Begin()
        {
            lock (door)
            {
                book = new Book(); store = Path.Combine(Access.Folder, "undo", DateTime.Now.ToString("MMdd-HHmmss-fff")); try { string all = Path.GetDirectoryName(store); if (Directory.Exists(all)) foreach (var old in new DirectoryInfo(all).GetDirectories().OrderByDescending(d => d.Name).Skip(20)) old.Delete(true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        static void Add(Step s) { try { if (File.Exists(s.To ?? s.From)) { var i = new FileInfo(s.To ?? s.From); s.Size = i.Length; s.At = i.LastWriteTimeUtc; } } catch (IOException) { } lock (door) steps.Add(s); }
        public static void Moved(string from, string to) { Add(new Step { How = 'm', From = from, To = to }); }
        public static void Made(string path) { lock (door) if (steps.Any(s => s.How != 'b' && string.Equals(s.To, path, StringComparison.OrdinalIgnoreCase))) { foreach (var s in steps.Where(s => string.Equals(s.To, path, StringComparison.OrdinalIgnoreCase))) try { var i = new FileInfo(path); if (i.Exists) { s.Size = i.Length; s.At = i.LastWriteTimeUtc; } } catch (IOException) { } return; } Add(new Step { How = 'n', To = path }); }
        public static void Did(string name, Func<bool> again) { lock (door) steps.Add(new Step { How = 't', From = name, Again = again }); }
        /// <summary>How many files were moved for this wish.</summary>
        public static int Moves { get { lock (door) return steps.Count(s => s.How == 'm'); } }
        /// <summary>What was moved for this wish: from where, to where.</summary>
        public static List<KeyValuePair<string, string>> Went() { lock (door) return steps.Where(s => s.How == 'm').Select(s => new KeyValuePair<string, string>(s.From, s.To)).ToList(); }
        public static List<KeyValuePair<string, string>> WentIn(Book b) { return b == null ? new List<KeyValuePair<string, string>>() : In(b, () => Went()); }
        /// <summary>Whether it was not there before this wish, under this name or the one it had first.</summary>
        public static bool New(string path) { lock (door) { for (int i = steps.Count - 1; i >= 0; i--) if (steps[i].How != 't' && string.Equals(steps[i].To, path, StringComparison.OrdinalIgnoreCase)) { if (steps[i].How == 'n') return true; if (steps[i].How == 'm') path = steps[i].From; } return false; } }
        public static void Binned(string path) { Add(new Step { How = 'b', From = path }); }

        /// <summary>To be called before a file is written over: the way it was is kept, once for each wish. Once it is written, Made says so.</summary>
        public static void Keep(string path)
        {
            lock (door) { if (store == null || !File.Exists(path) || steps.Any(s => string.Equals(s.To, path, StringComparison.OrdinalIgnoreCase))) return; try { if (new FileInfo(path).Length > 300000000) return; Directory.CreateDirectory(store); string kept = Path.Combine(store, steps.Count.ToString("000") + "-" + Path.GetFileName(path)); using (var a = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var b = File.Create(kept)) a.CopyTo(b); steps.Add(new Step { How = 'w', From = path, To = path, Kept = kept, Size = -1, Was = File.GetLastWriteTimeUtc(path) }); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

        /// <summary>A file is being opened in another program, which may write over it as soon as somebody saves there: the way it is now is kept.</summary>
        public static void Watch(string path)
        {
            try { var i = new FileInfo(path); if (i.Exists && i.Length <= 30000000 && ".exe.lnk.msi.bat.cmd.ps1.url.dll.mp4.mov.mkv.avi.mp3.wav.zip.rar.7z.iso.".IndexOf(i.Extension.ToLowerInvariant() + ".", StringComparison.Ordinal) < 0) Keep(i.FullName); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (NotSupportedException) { }
        }

        /// <summary>They said that the old ones are to stay as they are. What was written over them goes into a file beside each, unless there is a new one of that name already, and they are put back as they were. Gives the old name and the new one, which may be null.</summary>
        public static List<KeyValuePair<string, string>> Spare(Func<string, bool> old)
        {
            var o = new List<KeyValuePair<string, string>>(); List<Step> all; lock (door) all = steps.Where(x => x.How == 'w' && x.Kept != null && Differs(x) && old(x.To)).ToList(); foreach (var s in all) try
                {
                    string name = Path.GetFileName(s.To), dir = Path.GetDirectoryName(s.To); bool there; lock (door) there = steps.Any(x => x.How == 'n' && x.To != null && x.To != s.Aside && string.Equals(Path.GetFileName(x.To), name, StringComparison.OrdinalIgnoreCase) && File.Exists(x.To));
                    if (!there) { if (s.Aside == null) for (int i = 1; s.Aside == null; i++) { string to = Path.Combine(dir, Path.GetFileNameWithoutExtension(name) + "_改" + (i == 1 ? "" : i.ToString()) + Path.GetExtension(name)); if (!File.Exists(to)) s.Aside = to; } File.Copy(s.To, s.Aside, true); Made(s.Aside); }
                    File.Copy(s.Kept, s.To, true); File.SetLastWriteTimeUtc(s.To, s.Was); s.Size = -1; o.Add(new KeyValuePair<string, string>(s.To, there ? null : s.Aside));
                }
                catch (IOException) { } catch (UnauthorizedAccessException) { }
            return o;
        }

        /// <summary>How many things can be put back.</summary>
        public static int Count { get { lock (door) return steps.Count(s => s.How != 'w' || s.Size >= 0 || Differs(s)); } }
        static bool Differs(Step s) { try { return new FileInfo(s.To).Length != new FileInfo(s.Kept).Length || File.GetLastWriteTimeUtc(s.To) > File.GetLastWriteTimeUtc(s.Kept); } catch (IOException) { return false; } }

        /// <summary>The files that are new or different, for the person to open.</summary>
        public static List<string> Files() { lock (door) return steps.Where(s => s.To != null && (s.How == 'n' || s.How == 'w' && (s.Size >= 0 || Differs(s))) && (File.Exists(s.To) || Directory.Exists(s.To))).Select(s => s.To).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); }

        /// <summary>Puts everything back, the last thing first. What the person has changed in the meantime is left alone and named.</summary>
        public static string Back()
        {
            List<Step> all; lock (door) { all = Enumerable.Reverse(steps).ToList(); steps = new List<Step>(); } int done = 0; var left = new List<string>(); foreach (var s in all) try
                {
                    if (s.How == 'm') { if (!File.Exists(s.To) && !Directory.Exists(s.To) || File.Exists(s.From) || Directory.Exists(s.From)) { left.Add(Path.GetFileName(s.To)); continue; } Directory.CreateDirectory(Path.GetDirectoryName(s.From)); if (Directory.Exists(s.To)) Directory.Move(s.To, s.From); else File.Move(s.To, s.From); done++; }
                    else if (s.How == 'n') { if (Directory.Exists(s.To)) { if (!Directory.EnumerateFileSystemEntries(s.To).Any()) { Directory.Delete(s.To); done++; } else left.Add(Path.GetFileName(s.To)); continue; } if (!File.Exists(s.To)) continue; var i = new FileInfo(s.To); if (i.Length != s.Size || i.LastWriteTimeUtc != s.At) { left.Add(Path.GetFileName(s.To)); continue; } if (Disk.Bin(new List<string> { s.To })) done++; else left.Add(Path.GetFileName(s.To)); }
                    else if (s.How == 'w') { if (s.Size < 0 && !Differs(s)) continue; if (File.Exists(s.To) && s.Size >= 0 && new FileInfo(s.To).LastWriteTimeUtc != s.At) { left.Add(Path.GetFileName(s.To)); continue; } File.Copy(s.Kept, s.To, true); File.SetLastWriteTimeUtc(s.To, s.Was); done++; }
                    else if (s.How == 't') { if (s.Again()) done++; else left.Add("「" + s.From + "」"); }
                    else if (Unbin(s.From)) done++; else left.Add(Path.GetFileName(s.From));
                }
                catch (Miss) { left.Add(s.From); } catch (IOException) { left.Add(Path.GetFileName(s.To ?? s.From)); } catch (UnauthorizedAccessException) { left.Add(Path.GetFileName(s.To ?? s.From)); }
            return (done == 0 ? "没有可以还原的" : left.Count == 0 ? "都还原了" : "还原了 " + done + " 处") + (left.Count > 0 ? "\n- " + string.Join("、", left.Distinct().Take(6)) + (left.Distinct().Count() > 6 ? " 等" : "") + " 之后又动过，没有碰" : "");
        }

        /// <summary>What lies in the recycle bins of this person, the latest first: where it was, when it went there, how large it is.</summary>
        public static Stock Bin()
        {
            var l = new List<Tuple<DateTime, string, long, bool>>(); string me = WindowsIdentity.GetCurrent().User.Value; foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady)) { string bin = Path.Combine(d.Name, "$Recycle.Bin", me); if (!Directory.Exists(bin)) continue; foreach (var f in Directory.GetFiles(bin, "$I*")) try { byte[] b = File.ReadAllBytes(f); if (b.Length < 28) continue; string was = BitConverter.ToInt64(b, 0) == 2 ? Encoding.Unicode.GetString(b, 28, Math.Min(b.Length - 28, BitConverter.ToInt32(b, 24) * 2)) : Encoding.Unicode.GetString(b, 24, b.Length - 24); string thing = Path.Combine(bin, "$R" + Path.GetFileName(f).Substring(2)); bool dir = Directory.Exists(thing); if (dir || File.Exists(thing)) l.Add(Tuple.Create(DateTime.FromFileTime(BitConverter.ToInt64(b, 16)), was.TrimEnd('\0'), BitConverter.ToInt64(b, 8), dir)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            l = l.OrderByDescending(x => x.Item1).ToList(); return new Stock { Title = "回收站：" + l.Count + " 样" + (l.Count > 80 ? "，下面是最近删的 80 样" : "") + "。每行是 原来的完整路径 | 什么时候删的 | 大小", Text = l.Count == 0 ? "（空的）" : string.Join("\n", l.Take(80).Select(x => x.Item2 + (x.Item4 ? "（文件夹）" : "") + " | " + x.Item1.ToString("M月d日 HH:mm") + " | " + Stuff.Told(x.Item3))) };
        }
        /// <summary>Puts something back that lies in the recycle bin. One press on 还原 sends it there again.</summary>
        public static bool Fetch(string path) { if (!Unbin(path)) return false; if (File.Exists(path)) Made(path); return true; }

        /// <summary>Takes a file out of the recycle bin and puts it where it was. Windows keeps two files for each: one with the old place in it, and the thing itself.</summary>
        static bool Unbin(string path)
        {
            if (File.Exists(path) || Directory.Exists(path)) return false; string bin = Path.Combine(Path.GetPathRoot(path), "$Recycle.Bin", WindowsIdentity.GetCurrent().User.Value); if (!Directory.Exists(bin)) return false; string best = null; long late = 0;
            foreach (var f in Directory.GetFiles(bin, "$I*")) { byte[] b = File.ReadAllBytes(f); if (b.Length < 28) continue; string was = BitConverter.ToInt64(b, 0) == 2 ? Encoding.Unicode.GetString(b, 28, Math.Min(b.Length - 28, BitConverter.ToInt32(b, 24) * 2)) : Encoding.Unicode.GetString(b, 24, b.Length - 24); long at = BitConverter.ToInt64(b, 16); if (string.Equals(was.TrimEnd('\0'), path, StringComparison.OrdinalIgnoreCase) && at > late) { late = at; best = f; } }
            if (best == null) return false; string thing = Path.Combine(bin, "$R" + Path.GetFileName(best).Substring(2)); Directory.CreateDirectory(Path.GetDirectoryName(path)); if (Directory.Exists(thing)) Directory.Move(thing, path); else if (File.Exists(thing)) File.Move(thing, path); else return false; File.Delete(best); return true;
        }
    }
}
