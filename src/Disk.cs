using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Yanzi
{
    /// <summary>Moves, copies and renames files the way Explorer does, so that ctrl+z there takes it back, and never onto a file that is there already.</summary>
    static class Disk
    {
        /// <summary>A folder of somebody who does not exist on this computer (C:\Users\name\Desktop) means the one of the person who is here.</summary>
        internal static string Theirs9(string s) { return string.IsNullOrEmpty(s) || s.IndexOf(@"\Users\", StringComparison.OrdinalIgnoreCase) < 0 ? s : Regex.Replace(s, @"[A-Za-z]:\\Users\\[^\\/:*?""<>|\r\n⏎]{1,40}(?=\\)", m => Directory.Exists(m.Value) ? m.Value : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), RegexOptions.IgnoreCase); }

        static readonly Regex apart = new Regex(@"\s*[,，、;；]\s*|(?<=\.\w{1,6})\s+(?=\S)|(?<=」)\s*(?=「)"), counter = new Regex("\uE010(\\d*)\uE011"), order = new Regex(@"\{\s*(?:序号|编号|数字|顺序号|index|num|n|i|#)\s*(?:[:：]\s*(\d+))?\s*\}", RegexOptions.IgnoreCase);
        static bool There(string p) { return File.Exists(p) || Directory.Exists(p); }

        /// <summary>Files have come, gone or changed their names. A window that shows their folder hears of it at once, and not when it next looks.</summary>
        internal static void Show8(IEnumerable<string> paths)
        {
            try { foreach (var dir in paths.Select(p => { try { return Path.GetDirectoryName(p.TrimEnd('\\')); } catch (ArgumentException) { return null; } catch (PathTooLongException) { return null; } }).Where(x => x != null && x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(12).ToList()) Native.SHChangeNotify(0x1000, 0x3005, dir, null); }
            catch (System.Runtime.InteropServices.COMException) { }
        }
        static bool Alike(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        /// <summary>{序号} is worked out here, not a name to look up. Hides it until then.</summary>
        public static string Hide(string name) { return order.Replace(name, m => "\uE010" + m.Groups[1].Value + "\uE011"); }

        static string Full(string p, string here)
        {
            p = Environment.ExpandEnvironmentVariables(p.Trim().Trim('「', '」', '"', '“', '”').Trim()); if (p.IndexOfAny(Path.GetInvalidPathChars()) >= 0) throw new Miss("名字里有不能用的字符：" + p); if (p.LastIndexOf(':') > 1) throw new Miss("看不懂这个路径：" + p); if (Path.IsPathRooted(p)) return p; if (here == null) throw new Miss("前台不是文件夹窗口，要写完整路径"); string at = Path.Combine(here, p); return at.IndexOfAny(new[] { '*', '?' }) >= 0 ? at : Path.GetFullPath(at);
        }

        /// <summary>One name in each line, as find and data give them, or several in one line. A line that is there as it stands is one name, whatever signs are in it.</summary>
        static IEnumerable<string> Pieces(string what, string here)
        {
            var lines = what.Split(new[] { '⏎', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries); if (lines.Length < 2) return apart.Split(what);
            return lines.SelectMany(l => { string t = l.Trim().Trim('「', '」', '"', '“', '”').Trim(); return t.Length > 0 && t.IndexOfAny(Path.GetInvalidPathChars()) < 0 && t.IndexOfAny(new[] { '*', '?' }) < 0 && t.LastIndexOf(':') <= 1 && (here != null || Path.IsPathRooted(t)) && There(Full(t, here)) ? new[] { t } : apart.Split(l); });
        }

        /// <summary>The files a list names, in the folder in front or by their whole path. A name may hold * or leave its ending out. none: names that nothing fits.</summary>
        /// <summary>Whether every name of a list stands in this folder.</summary>
        internal static bool Holds8(string what, string here) { var none = new List<string>(); try { return Find(what, here, none, true).Count > 0 && none.Count == 0; } catch (Miss) { return false; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
        internal static List<string> Find(string what, string here, List<string> none, bool folders)
        {
            var o = new List<string>(); string whole = what.Trim().Trim('「', '」', '"', '“', '”').Trim(); if (whole.IndexOfAny(Path.GetInvalidPathChars()) < 0 && whole.IndexOfAny(new[] { '*', '⏎' }) < 0 && whole.LastIndexOf(':') <= 1 && (here != null || Path.IsPathRooted(whole)) && There(Full(whole, here))) return new List<string> { Full(whole, here) };       // one name with a comma in it
            if (whole.IndexOfAny(Path.GetInvalidPathChars()) < 0 && whole.IndexOfAny(new[] { '*', '?', '⏎' }) < 0 && whole.LastIndexOf(':') <= 1 && (here != null || Path.IsPathRooted(whole)) && There(Full(whole, here) + ".lnk")) return new List<string> { Full(whole, here) + ".lnk" };       // Explorer never shows the ending of a shortcut
            foreach (var part in Pieces(what, here).Where(x => x.Trim().Length > 0))
            {
                string p = Full(part, here), dir = Path.GetDirectoryName(p), name = Path.GetFileName(p); if (!Directory.Exists(dir)) throw new Miss("没有这个文件夹：" + dir); string[] hit;
                if (name.IndexOfAny(new[] { '*', '?' }) >= 0) hit = (folders ? Directory.GetFileSystemEntries(dir, name) : Directory.GetFiles(dir, name)).Where(f => (File.GetAttributes(f) & (FileAttributes.Hidden | FileAttributes.System)) == 0).OrderBy(Path.GetFileName, new Folder.Natural()).ToArray(); else hit = There(p) ? new[] { p } : new string[0];
                if (hit.Length == 0 && name.Length > 0 && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0) { hit = Directory.GetFiles(dir, name + ".*").Where(f => Alike(Path.GetFileNameWithoutExtension(f), name)).ToArray(); if (hit.Length > 1) throw new Miss("有好几个文件叫「" + name + "」：" + string.Join("、", hit.Select(Path.GetFileName)) + "，名字要写全"); }
                if (hit.Length == 0) none.Add(part.Trim()); o.AddRange(hit);
            }
            return o.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        internal static void Mine(IEnumerable<string> files, string what)
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows), programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles); if (files.Any(f => f.StartsWith(windows, StringComparison.OrdinalIgnoreCase) || f.StartsWith(programs, StringComparison.OrdinalIgnoreCase) || f.Length < 4)) throw new Miss("系统文件夹里的东西不能" + what);
        }

        static int Do(uint what, List<string> from, List<string> to) { var op = new Native.SHFILEOPSTRUCT { func = what, from = string.Join("\0", from) + "\0\0", to = string.Join("\0", to) + "\0\0", flags = 0x40 | 0x10 | 0x200 | 0x400 | 0x4 | 1 /* 0x4: without its own progress window, which now and then came to the front and took the place of the folder */ }; return Native.SHFileOperation(ref op); }

        /// <summary>Which program holds a file that would not move. Without the reason nobody can think of another way.</summary>
        static string Why(IEnumerable<string> files) { var l = files.Where(File.Exists).Take(20).ToArray(); string who = l.Length == 0 ? null : Stuff.Holder(l); return who == null ? "" : "。正被「" + who + "」占着，它不关就改不动、移不走，复制可以"; }

        /// <summary>Into the recycle bin, from where it can be taken back.</summary>
        internal static bool Bin(List<string> files) { Mine(files, "删"); return Do(3, files, new List<string>()) == 0 && !files.Any(There); }

        static string Rest(string dir, int most) { return Scene.Cut(string.Join("、", Directory.GetFileSystemEntries(dir).Select(Path.GetFileName)), most); }

        /// <summary>Puts files into a folder, which is made when it is missing, or one file under a new name. gone: every file with its new place.</summary>
        public static string Send(string what, string into, string here, bool copy, Action<int, string> many, Dictionary<string, string> gone)
        {
            string verb = copy ? "复制" : "移动", target = Full(into, here).TrimEnd('\\'); var none = new List<string>(); var files = Find(what, here, none, true).Where(f => !Alike(f, target)).ToList(); if (files.Count == 0) throw new Miss("没有找到 " + string.Join("、", none.DefaultIfEmpty(what))); if (none.Count > 0) throw new Miss("没有找到 " + string.Join("、", none) + "，一个都没有" + verb);
            bool named = files.Count == 1 && File.Exists(files[0]) && !Directory.Exists(target) && Path.GetExtension(target).Length > 1 && (Alike(Path.GetExtension(target), Path.GetExtension(files[0])) || Regex.IsMatch(target, @"\.[A-Za-z]\w{1,4}$") && !into.TrimEnd().EndsWith("\\", StringComparison.Ordinal)); string dir = named ? Path.GetDirectoryName(target) : target;
            Mine(copy ? new List<string> { target } : files.Concat(new[] { target }).ToList(), verb); var places = files.Select(f => named ? target : Path.Combine(target, Path.GetFileName(f))).ToList(); if (!named && files.Any(f => Directory.Exists(f) && (target + "\\").StartsWith(f + "\\", StringComparison.OrdinalIgnoreCase))) throw new Miss("不能把文件夹放进它自己里面");
            var clash = places.Where(There).Select(Path.GetFileName).ToList(); if (clash.Count > 0) { lock (inway4) foreach (var p in places.Where(There)) inway4.Add(p); throw new Miss("那里已经有同名的 " + string.Join("、", clash) + "，没有" + verb + "。盖掉原来就有的文件我不做，也不要给它改名让位：没有同名的照样" + verb + "，这几个最后说明没有" + verb); } if (files.Count > 200) many(files.Count, dir); bool made = !Directory.Exists(dir); if (made) { Directory.CreateDirectory(dir); Undo.Made(dir); }
            int r = Do(copy ? 2u : 1u, files, places); var bad = Enumerable.Range(0, files.Count).Where(i => !There(places[i]) || copy != There(files[i]) || copy && File.Exists(files[i]) && new FileInfo(files[i]).Length != new FileInfo(places[i]).Length).Select(i => Path.GetFileName(files[i])).ToList(); for (int i = 0; i < files.Count; i++) if (There(places[i])) gone[files[i]] = places[i]; if (r != 0 || bad.Count > 0) throw new Miss("没有全部" + verb + "成，没成的：" + string.Join("、", bad.DefaultIfEmpty("系统说错误 " + r)) + Why(files.Where(f => bad.Contains(Path.GetFileName(f)))));
            string list = string.Join("、", files.Take(20).Select(Path.GetFileName)) + (files.Count > 20 ? " 等" : ""), old = Path.GetDirectoryName(files[0]); return (made ? "新建了文件夹 " + Path.GetFileName(dir) + "，" : "") + verb + "了 " + files.Count + " 个：" + list + (named ? "，新名字 " + Path.GetFileName(target) : "") + (copy ? "，在 " + dir + "；原来的都还在" : "；原处还有：" + Rest(old, 160));
        }

        static readonly Regex called8 = new Regex(@"「[^「」]+」|“[^“”]+”|""[^""]+""|[^,，、;；⏎\r\n]+");
        /// <summary>New folders, several at once, and whatever is missing above them. One that is there already is no mistake. A bare name that follows one with a path lies beside that one.</summary>
        public static string Make8(string names, string into, string here, List<string> made)
        {
            string home = into != null && into.Trim().Length > 0 ? Full(into, here) : here, beside = null; var all = new List<string>();
            foreach (Match m in called8.Matches(names))
            {
                string part = m.Value.Trim().Trim('「', '」', '“', '”', '"').Trim().Replace('/', '\\').TrimEnd('\\'); if (part.Length == 0) continue; bool way = part.IndexOf('\\') >= 0; if (Regex.IsMatch(part, "^[A-Za-z]:$")) throw new Miss("「" + part + "」是盘，不是文件夹"); string p = way || beside == null ? Full(part, home) : Path.Combine(beside, part);
                foreach (var one in p.Substring(Path.GetPathRoot(p).Length).Split('\\')) if (one.Trim().Length == 0 || one.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new Miss("「" + part + "」不能当文件夹的名字，一个都没有建"); if (way) beside = Path.GetDirectoryName(p); all.Add(p);
            }
            if (all.Count == 0) throw new Miss("没有说要建哪个文件夹"); all = all.Distinct(StringComparer.OrdinalIgnoreCase).ToList(); Mine(all, "建"); foreach (var p in all) { string root = Path.GetPathRoot(p); if (!Directory.Exists(root)) throw new Miss("没有这个盘：" + root); for (string q = p; q != null; q = Path.GetDirectoryName(q)) if (File.Exists(q)) throw new Miss("那里已经有一个叫「" + Path.GetFileName(q) + "」的文件，建不了同名的文件夹"); }
            var old = new List<string>(); foreach (var p in all) { var up = new Stack<string>(); for (string q = p; q != null && !Directory.Exists(q); q = Path.GetDirectoryName(q)) up.Push(q); if (up.Count == 0) { if (!made.Contains(p, StringComparer.OrdinalIgnoreCase)) old.Add(p); continue; } Directory.CreateDirectory(p); foreach (var q in up) { Undo.Made(q); made.Add(q); } }
            Func<List<string>, string> told = l => string.Join("；", l.GroupBy(Path.GetDirectoryName, StringComparer.OrdinalIgnoreCase).Select(x => x.Key + " 里：" + string.Join("、", x.Take(30).Select(Path.GetFileName)) + (x.Count() > 30 ? " 等 " + x.Count() + " 个" : ""))); return (made.Count > 0 ? "新建了 " + made.Count + " 个文件夹。" + told(made) : "") + (old.Count > 0 ? (made.Count > 0 ? "。" : "") + "本来就有的：" + told(old) : "");
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int most, IntPtr data, uint flags); void GetIDList(out IntPtr list); void SetIDList(IntPtr list); void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int most); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int most); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir); void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int most); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args); void GetHotkey(out short key); void SetHotkey(short key); void GetShowCmd(out int how); void SetShowCmd(int how);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder icon, int most, out int index); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string icon, int index); void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint zero); void Resolve(IntPtr window, uint flags); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }

        /// <summary>The shell wants a thread of its own kind.</summary>
        static T Alone<T>(Func<T> f) { T r = default(T); Exception bad = null; var t = new Thread(() => { try { r = f(); } catch (Exception e) { bad = e; } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); if (bad != null) throw new IOException(bad.Message); return r; }

        /// <summary>Where a shortcut leads to, null when it cannot be read. On the screen every shortcut looks right.</summary>
        public static string Leads(string link)
        {
            try { return Alone(() => { var l = (IShellLinkW)new ShellLink(); ((IPersistFile)l).Load(link, 0); var b = new StringBuilder(1024); l.GetPath(b, b.Capacity, IntPtr.Zero, 4); return b.ToString(); }); } catch (IOException) { return null; }
        }

        /// <summary>Shortcuts, called what Explorer calls them. gone: every file with its shortcut.</summary>
        public static string Link(string what, string into, string here, Dictionary<string, string> gone, DateTime since)
        {
            var none = new List<string>(); var files = Find(what, here, none, true); if (files.Count == 0 || none.Count > 0) throw new Miss("没有找到 " + string.Join("、", none.DefaultIfEmpty(what)) + "，没有建快捷方式"); string to = into.Trim().Trim('「', '」', '"').Trim();
            string target = to.Length == 0 ? Path.GetDirectoryName(files[0]) : Regex.IsMatch(to, "^(桌面|desktop)$", RegexOptions.IgnoreCase) ? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) : Full(to, here).TrimEnd('\\'); bool named = files.Count == 1 && target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase); string dir = named ? Path.GetDirectoryName(target) : target;
            Mine(new[] { target }, "建快捷方式"); if (File.Exists(dir)) throw new Miss("「" + dir + "」是文件，不是文件夹"); if (!Directory.Exists(dir)) Directory.CreateDirectory(dir); var said = new List<string>();
            foreach (var one in files)
            {
                string f = one, at = named ? target : Path.Combine(dir, Path.GetFileName(f) + " - 快捷方式.lnk"); if (There(at) && Alike(Leads(at) ?? "", f)) { gone[f] = at; said.Add(Path.GetFileName(at) + "（本来就有）"); continue; } if (There(at) && named) throw new Miss("那里已经有 " + Path.GetFileName(at) + "，没有建"); for (int n = 2; There(at); n++) at = Path.Combine(dir, Path.GetFileName(f) + " - 快捷方式 (" + n + ").lnk"); string put = at;
                string stray = new[] { Path.GetDirectoryName(f), here, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) }.Where(d => d != null && Directory.Exists(d) && !Alike(d.TrimEnd('\\'), dir)).Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(d => Directory.GetFiles(d, "*.lnk")).FirstOrDefault(x => File.GetCreationTime(x) >= since && Alike(Leads(x) ?? "", f));       // these very steps made it a moment ago, in the wrong place
                if (stray != null && Do(1, new List<string> { stray }, new List<string> { put }) == 0 && There(put)) { gone[f] = put; said.Add(Path.GetFileName(put) + "（刚才建在 " + Path.GetDirectoryName(stray) + " 的那个，挪了过来）"); continue; }
                Alone(() => { var l = (IShellLinkW)new ShellLink(); l.SetPath(f); l.SetWorkingDirectory(Directory.Exists(f) ? f : Path.GetDirectoryName(f)); ((IPersistFile)l).Save(put, true); return true; }); string leads = Leads(at); if (!Alike(leads ?? "", f)) throw new Miss("建了 " + Path.GetFileName(at) + "，但它指向 " + (leads ?? "读不出来")); gone[f] = at; said.Add(Path.GetFileName(at));
            }
            return "建好了快捷方式：" + string.Join("、", said) + "，在 " + dir + "，指向 " + Scene.Cut(string.Join("、", files), 300) + "；原来的没有动";
        }

        /// <summary>New names for files, one by one or numbered. null when nothing here is called that.</summary>
        static readonly HashSet<string> inway4 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);       // files whose name stood in the way of a copy
        static bool Move4;       // the goal itself speaks of renaming or of keeping the old ones
        public static void Fresh4(string goal) { lock (inway4) inway4.Clear(); Move4 = Regex.IsMatch(goal ?? "", "改名|重命名|改成|改为|备份|旧的?.{0,6}留|留.{0,6}旧|让位|rename|back ?up", RegexOptions.IgnoreCase); }
        public static string Rename(string what, string to, string here, Action<int, string> many, Dictionary<string, string> gone)
        {
            string bare = what.Trim(' ', '「', '」', '"', '“', '”'); if (here == null && !Regex.IsMatch(bare, @"^[a-zA-Z]:\\")) return null; if (Regex.IsMatch(bare, "^(全部|所有)(的?文件)?$")) bare = "*"; var none = new List<string>(); var olds = Find(bare == "*" ? bare : what, here, none, false); if (olds.Count == 0) return null; string left1 = null; if (none.Count > 0)       // a list has names in it that this folder has not: the others still get theirs
            {
                var all1 = Pieces(what, here).Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); var new1 = (to.IndexOfAny(new[] { '⏎', '\n' }) >= 0 ? to.Split('⏎', '\n') : apart.Split(to)).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                if (all1.Count == new1.Count && all1.Count > 1 && !counter.IsMatch(to) && none.Count < all1.Count) { var keep = Enumerable.Range(0, all1.Count).Where(i => !none.Contains(all1[i])).ToList(); if (keep.Count == olds.Count) { to = string.Join("⏎", keep.Select(i => new1[i])); left1 = "；名单里有、这里没有的 " + none.Count + " 个跳过了：" + string.Join("、", none.Take(20)); none.Clear(); } }
            }
            if (none.Count > 0) throw new Miss("没有找到 " + string.Join("、", none) + "，一个都没有改");
            List<string> news; if (counter.IsMatch(to)) { news = new List<string>(); for (int i = 0; i < olds.Count; i++) { int k = i; news.Add(counter.Replace(to, m => m.Length == 2 ? (k + 1).ToString() : (int.Parse(m.Groups[1].Value) + k).ToString().PadLeft(m.Groups[1].Length, '0'))); } } else news = olds.Count == 1 ? new List<string> { to } : (to.IndexOfAny(new[] { '⏎', '\n' }) >= 0 ? to.Split('⏎', '\n') : apart.Split(to)).Where(x => x.Trim().Length > 0).ToList();
            if (news.Count != olds.Count) throw new Miss("有 " + olds.Count + " 个文件，写了 " + news.Count + " 个新名字，没有改。一批按顺序编号就写 rename *.jpg = 名字_{序号}.jpg；每组各自从 1 编号，先 data number {表} by 列 \"01\" 为 {丙}，再 rename {丙.名称} = {丙.列}_{丙.序号}.jpg"); var said = new List<string>(); string kept = null, turned = null;
            for (int i = 0; i < olds.Count; i++)
            {
                string old = olds[i], dir = Path.GetDirectoryName(old), n = news[i].Trim().Trim('「', '」', '"', '“', '”').Trim(); if (n.Contains("\\")) { if (!Alike(Path.GetDirectoryName(n) ?? "", dir)) throw new Miss("改名不能换文件夹，换文件夹用 move"); n = Path.GetFileName(n); } if (n.Length == 0 || n.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new Miss("「" + n + "」不能当文件名");
                string ext = File.Exists(old) ? Path.GetExtension(old) : ""; if (ext.Length > 0 && !n.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) { if (Regex.IsMatch(n, @"\.[A-Za-z][A-Za-z0-9]{0,4}$")) turned = ext + " → " + Path.GetExtension(n); else { n += ext; kept = ext; } } news[i] = Path.Combine(dir, n); said.Add(Path.GetFileName(old) + " → " + n);
            }
            lock (inway4) if (!Move4 && olds.Any(o => inway4.Contains(o))) throw new Miss("没有做：给「" + string.Join("」、「", olds.Where(o => inway4.Contains(o)).Take(6).Select(Path.GetFileName)) + "」改名让位。用户没有这样要求，多出来的文件也是错的。这几个最后说明没有盖掉"); Mine(olds, "改名"); if (news.Distinct(StringComparer.OrdinalIgnoreCase).Count() < news.Count) throw new Miss("有两个新名字是一样的，没有改"); var clash = news.Where(n => There(n) && !olds.Contains(n, StringComparer.OrdinalIgnoreCase)).Select(Path.GetFileName).ToList(); if (clash.Count > 0) throw new Miss("已经有叫 " + string.Join("、", clash) + " 的，没有改"); if (olds.SequenceEqual(news)) return "本来就叫这个名字"; if (olds.Count > 200) many(olds.Count, here);
            var from = olds; int r = 0; if (Enumerable.Range(0, olds.Count).Any(i => !Alike(olds[i], news[i]) && olds.Contains(news[i], StringComparer.OrdinalIgnoreCase))) { from = olds.Select((f, i) => Path.Combine(Path.GetDirectoryName(f), "~yz" + i + "~" + Path.GetExtension(f))).ToList(); r = Do(1, olds, from); }       // a name that another one of them still has
            if (r == 0) r = Do(1, from, news); var bad = Enumerable.Range(0, olds.Count).Where(i => !There(news[i])).Select(i => Path.GetFileName(olds[i])).ToList(); if (r != 0 || bad.Count > 0) throw new Miss("没有全部改成，没成的：" + string.Join("、", bad) + Why(olds.Where(There))); for (int i = 0; i < olds.Count; i++) gone[olds[i]] = news[i];
            return "改好了" + (olds.Count > 1 ? " " + olds.Count + " 个" : "") + "：" + string.Join("、", said.Take(12)) + (said.Count > 12 ? " 等" : "") + (kept != null ? "（扩展名 " + kept + " 没有变）" : "") + (turned != null ? "（扩展名变了：" + turned + "）" : "") + left1 + "；现在这里有：" + Rest(Path.GetDirectoryName(news[0]), 200);
        }
    }
}
