using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>Packs and unpacks .zip files on the disk itself. Nothing that is there already is ever written over.</summary>
    static class Zip
    {
        static string Clean(string p) { return Environment.ExpandEnvironmentVariables(p.Trim().Trim('「', '」', '"', '“', '”').Trim()); }
        static string Full(string p, string here) { p = Clean(p); if (p.Length == 0 || p.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || p.LastIndexOf(':') > 1) throw new Miss("看不懂这个路径：" + p); if (Path.IsPathRooted(p)) return Path.GetFullPath(p).TrimEnd('\\'); if (here == null) throw new Miss("前台不是文件夹窗口，要写完整路径"); return Path.GetFullPath(Path.Combine(here, p)).TrimEnd('\\'); }

        /// <summary>Whether anything in the archive is locked with a password. .NET says nothing about that, and unpacks rubbish.</summary>
        static bool Locked(string zip)
        {
            using (var s = new FileStream(zip, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                int most = (int)Math.Min(s.Length, 66000); var end = new byte[most]; s.Seek(-most, SeekOrigin.End); for (int got = 0; got < most; ) { int n = s.Read(end, got, most - got); if (n <= 0) break; got += n; } int at = most - 22; while (at >= 0 && !(end[at] == 0x50 && end[at + 1] == 0x4B && end[at + 2] == 5 && end[at + 3] == 6)) at--; if (at < 0) throw new Miss("「" + Path.GetFileName(zip) + "」不是完整的 zip 文件");
                long size = BitConverter.ToUInt32(end, at + 12), from = BitConverter.ToUInt32(end, at + 16); if (from + size > s.Length || size > 40000000) return false; var dir = new byte[size]; s.Seek(from, SeekOrigin.Begin); for (int got = 0; got < size; ) { int n = s.Read(dir, got, (int)size - got); if (n <= 0) break; got += n; }
                for (int k = 0; k + 46 <= dir.Length && BitConverter.ToUInt32(dir, k) == 0x02014b50; k += 46 + BitConverter.ToUInt16(dir, k + 28) + BitConverter.ToUInt16(dir, k + 30) + BitConverter.ToUInt16(dir, k + 32)) if ((BitConverter.ToUInt16(dir, k + 8) & 1) != 0) return true; return false;
            }
        }

        static string Told(IEnumerable<string> names, int most) { var l = names.ToList(); return string.Join("、", l.Take(most)) + (l.Count > most ? " 等" : ""); }

        /// <summary>Everything in an archive into a folder, which is made when it is missing. put: the files that are new.</summary>
        public static string Open(string what, string into, string here, List<string> put, Action<int, string> many, out string dir)
        {
            string zip = Full(what, here); if (!File.Exists(zip) && File.Exists(zip + ".zip")) zip += ".zip"; if (!File.Exists(zip)) throw new Miss("没有这个压缩包：" + zip); if (!Regex.IsMatch(zip, @"\.zip$", RegexOptions.IgnoreCase)) throw new Miss("只会解 .zip，这个是 " + Path.GetExtension(zip)); string to = Clean(into ?? ""); dir = to.Length == 0 ? Path.Combine(Path.GetDirectoryName(zip), Path.GetFileNameWithoutExtension(zip)) : Full(to, here);
            if (File.Exists(dir)) throw new Miss("「" + dir + "」是文件，不是文件夹"); if (Locked(zip)) throw new Miss("这个压缩包有密码，要用户自己解"); string root = dir + "\\"; bool fresh = !Directory.Exists(dir);
            using (var s = new FileStream(zip, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var z = new ZipArchive(s, ZipArchiveMode.Read, false, Encoding.GetEncoding(936)))       // names without a mark of their own are written the Chinese way
            {
                var all = z.Entries.Select(e => { string rel = e.FullName.Replace('/', '\\'); if (rel.Trim('\\').Length == 0 || rel.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || rel.IndexOf(':') >= 0) throw new Miss("压缩包里有不能用的名字：" + rel); string full = Path.GetFullPath(Path.Combine(root, rel.TrimStart('\\'))); if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new Miss("压缩包里有要写到文件夹外面去的东西，没有解压：" + rel); return new { E = e, Full = full, Folder = rel.EndsWith("\\", StringComparison.Ordinal) }; }).ToList(); var files = all.Where(x => !x.Folder).ToList();
                if (all.Count == 0) throw new Miss("这个压缩包是空的"); long bytes = files.Sum(x => x.E.Length); if (bytes > 4000000000L) throw new Miss("解开有 " + bytes / 1048576 + " MB，太大，先问用户"); var clash = files.Where(x => File.Exists(x.Full) || Directory.Exists(x.Full)).ToList();
                if (clash.Count > 0) { if (clash.Count == files.Count && clash.All(x => File.Exists(x.Full) && new FileInfo(x.Full).Length == x.E.Length)) return "已经解压过了，" + dir + " 里 " + files.Count + " 个文件都在：" + Told(files.Select(x => x.Full.Substring(root.Length)), 20); throw new Miss("那里已经有同名的 " + Told(clash.Select(x => x.Full.Substring(root.Length)), 8) + "，没有解压。换个文件夹名"); }
                if (files.Count > 200) many(files.Count, dir); foreach (var x in all) { string on = x.Folder ? x.Full : Path.GetDirectoryName(x.Full); if (!Directory.Exists(on)) Directory.CreateDirectory(on); if (x.Folder) continue; using (var from = x.E.Open()) using (var o = new FileStream(x.Full, FileMode.CreateNew, FileAccess.Write)) from.CopyTo(o); try { File.SetLastWriteTime(x.Full, x.E.LastWriteTime.LocalDateTime); } catch (IOException) { } catch (ArgumentException) { } put.Add(x.Full); }
                var bad = files.Where(x => new FileInfo(x.Full).Length != x.E.Length).ToList(); if (bad.Count > 0) throw new Miss("没有全部解开，不对的：" + Told(bad.Select(x => x.Full.Substring(root.Length)), 8)); var tops = files.Select(x => x.Full.Substring(root.Length)).Select(r => r.IndexOf('\\') < 0 ? "" : r.Substring(0, r.IndexOf('\\'))).Distinct().ToList();
                return "解压了 " + files.Count + " 个文件到 " + dir + (fresh ? "（新建的文件夹）" : "") + "：" + Told(files.Select(x => x.Full.Substring(root.Length)), 20) + (tops.Count == 1 && tops[0].Length > 0 ? "。它们都在里面的文件夹 " + Path.Combine(dir, tops[0]) + " 里" : "") + "；压缩包还在";
            }
        }

        /// <summary>Files or folders into a new archive, the way Explorer packs them: a folder goes in with its own name.</summary>
        public static string Pack(List<string> from, string into, string here, List<string> put, Action<int, string> many, Func<string, bool> mine = null)
        {
            var more = Regex.Match(into ?? "", @"\.zip[""」]?[\s，,]+(\S.*)$", RegexOptions.IgnoreCase); if (more.Success) throw new Miss("压缩包这里做不了「" + more.Groups[1].Value.Trim() + "」，什么都没有动。Windows 自带的压缩不能加密码、不能分卷，要用别的压缩软件，照实告诉他");
            string to = Clean(into ?? ""), zip = to.Length == 0 ? Path.Combine(Path.GetDirectoryName(from[0]), Path.GetFileNameWithoutExtension(from[0]) + ".zip") : Full(to, here); if (Directory.Exists(zip)) zip = Path.Combine(zip, Path.GetFileNameWithoutExtension(from[0]) + ".zip"); if (!Regex.IsMatch(zip, @"\.zip$", RegexOptions.IgnoreCase)) { if (Path.GetExtension(zip).Length > 1 && Path.GetExtension(zip).Length < 6 && Regex.IsMatch(Path.GetExtension(zip), @"^\.[a-z]\w+$")) throw new Miss("只会压成 .zip"); zip += ".zip"; }
            if (File.Exists(zip) && mine != null && mine(zip)) File.Delete(zip); if (File.Exists(zip)) throw new Miss("那里已经有 " + Path.GetFileName(zip) + "，没有压缩"); string on = Path.GetDirectoryName(zip); bool fresh = !Directory.Exists(on); if (fresh) Directory.CreateDirectory(on); var list = new List<KeyValuePair<string, string>>();
            foreach (var f in from) { string name = Path.GetFileName(f); if (File.Exists(f)) { list.Add(new KeyValuePair<string, string>(name, f)); continue; } string root = f.TrimEnd('\\') + "\\"; var under = Directory.GetFiles(f, "*", SearchOption.AllDirectories); foreach (var x in under) if (!string.Equals(x, zip, StringComparison.OrdinalIgnoreCase)) list.Add(new KeyValuePair<string, string>(name + "/" + x.Substring(root.Length).Replace('\\', '/'), x)); foreach (var d in Directory.GetDirectories(f, "*", SearchOption.AllDirectories).Concat(new[] { f })) if (!Directory.EnumerateFileSystemEntries(d).Any()) list.Add(new KeyValuePair<string, string>((name + "/" + (d + "\\").Substring(root.Length).Replace('\\', '/')).TrimEnd('/') + "/", null)); }
            if (list.Count(x => x.Value != null) > 200) many(list.Count, zip); if (list.Select(x => x.Key.ToLowerInvariant()).Distinct().Count() < list.Count) throw new Miss("有两个文件的名字一样，不能放进一个压缩包");
            try
            {
                using (var s = new FileStream(zip, FileMode.CreateNew, FileAccess.ReadWrite)) using (var z = new ZipArchive(s, ZipArchiveMode.Create)) foreach (var x in list) { var e = z.CreateEntry(x.Key, CompressionLevel.Optimal); if (x.Value == null) continue; try { e.LastWriteTime = File.GetLastWriteTime(x.Value); } catch (ArgumentOutOfRangeException) { } using (var i = new FileStream(x.Value, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var o = e.Open()) i.CopyTo(o); }
            }
            catch (Exception) { try { File.Delete(zip); } catch (IOException) { } throw; }       // half an archive is worse than none, and this one was made just now
            using (var s = new FileStream(zip, FileMode.Open, FileAccess.Read)) using (var z = new ZipArchive(s, ZipArchiveMode.Read)) if (z.Entries.Count != list.Count) throw new Miss("压缩包里的个数不对，要 " + list.Count + " 个，只有 " + z.Entries.Count + " 个"); put.Add(zip);
            return "压好了 " + zip + "，" + new FileInfo(zip).Length + " 字节" + (fresh ? "（新建了文件夹 " + Path.GetFileName(on) + "）" : "") + "，里面有 " + list.Count(x => x.Value != null) + " 个文件：" + Told(list.Where(x => x.Value != null).Select(x => x.Key), 20) + "；原来的都还在";
        }
    }
}
