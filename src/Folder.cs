using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Yanzi
{
    /// <summary>What a folder window is about, straight from the folder: its list on the screen only holds the rows that fit, and sizes are rounded there.</summary>
    static class Folder
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Info { public IntPtr Icon; public int Index; public uint Attributes; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHGetFileInfoW")] static extern IntPtr About(string path, uint attributes, ref Info info, uint size, uint flags);
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, EntryPoint = "StrCmpLogicalW")] static extern int Order(string a, string b);
        public sealed class Natural : IComparer<string> { public int Compare(string a, string b) { return Order(a, b); } }

        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IServices { [PreserveSig] int QueryService(ref Guid service, ref Guid kind, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("00000114-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IOleWindow { [PreserveSig] int GetWindow(out IntPtr window); [PreserveSig] int ContextSensitiveHelp(bool enter); }

        static int waiting;
        /// <summary>
        /// The Explorer answers in its own time. Asked in the moment when a window of it is just coming up, it once kept everybody waiting for twenty seconds.
        /// So the question is put on a thread of its own, and nobody waits longer than that for the answer.
        /// </summary>
        public static T Within<T>(int ms, T otherwise, Func<T> ask)
        {
            if (waiting > 4) return otherwise; var said = otherwise; var done = new System.Threading.ManualResetEvent(false); System.Threading.Interlocked.Increment(ref waiting);
            var t = new System.Threading.Thread(() => { try { said = ask(); } catch (Exception e) { Trace.WriteLine("explorer: " + e.Message); } finally { System.Threading.Interlocked.Decrement(ref waiting); done.Set(); } }) { IsBackground = true }; t.Start(); return done.WaitOne(ms) ? said : otherwise;
        }

        /// <summary>The folder view a window shows. One window can hold several tabs, each with a view of its own, and only one of them is in front. Null when it shows no folder.</summary>
        public static dynamic View(IntPtr window)
        {
            IntPtr tab = Native.FindWindowEx(window, IntPtr.Zero, "ShellTabWindowClass", null); dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")), any = null;
            foreach (dynamic w in shell.Windows())
            {
                if ((long)w.HWND != window.ToInt64()) continue; if (tab == IntPtr.Zero) return w; if (any == null) any = w;
                var browser = new Guid("000214E2-0000-0000-C000-000000000046"); object o, raw = w; IntPtr h; var services = raw as IServices; if (services == null || services.QueryService(ref browser, ref browser, out o) != 0) continue; var mine = o as IOleWindow; if (mine != null && mine.GetWindow(out h) == 0 && h == tab) return w;
            }
            return any;
        }

        static readonly System.Text.RegularExpressions.Regex shots = new System.Text.RegularExpressions.Regex(@"^\.(jpe?g|png|bmp|gif|tiff?)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        /// <summary>How many points wide and high a picture is, from its first bytes. Null when it cannot be told.</summary>
        static System.Drawing.Size? Measure(string path)
        {
            try { using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var i = System.Drawing.Image.FromStream(f, false, false)) return i.Size; }
            catch (ArgumentException) { } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ExternalException) { } return null;
        }

        /// <summary>The list as the window shows it, with the exact size in one more column, and in two more how wide and high the pictures are.</summary>
        public static List<string[]> List(string folder, bool sizes = true)
        {
            var wide = new List<System.Drawing.Size?> { null }; long t = Clock.Ms;
            var o = new List<string[]> { new[] { "名称", "修改日期", "类型", "大小", "字节" } }; var kinds = new Dictionary<string, string>(); bool all = false; try { all = Equals(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Hidden", 0), 1); } catch (IOException) { }
            foreach (var x in new DirectoryInfo(folder).EnumerateFileSystemInfos().Where(x => all ? (x.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != (FileAttributes.Hidden | FileAttributes.System) : (x.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0).OrderBy(x => x is FileInfo).ThenBy(x => x.Name, new Natural()))
            {
                var file = x as FileInfo; string end = file == null ? "\\" : x.Extension.ToLowerInvariant(), kind; if (!kinds.TryGetValue(end, out kind)) { var i = new Info(); About(file == null ? "x" : "x" + end, file == null ? 0x10u : 0x80u, ref i, (uint)Marshal.SizeOf(typeof(Info)), 0x410); kinds[end] = kind = i.Type ?? ""; }
                wide.Add(sizes && file != null && shots.IsMatch(end) && Clock.Ms - t < 3000 ? Measure(x.FullName) : null); o.Add(new[] { x.Name, x.LastWriteTime.ToString("g", CultureInfo.CurrentCulture), kind, file == null ? "" : ((file.Length + 1023) / 1024).ToString("N0", CultureInfo.InvariantCulture) + " KB", file == null ? "" : file.Length.ToString(CultureInfo.InvariantCulture) });
            }
            if (wide.Any(x => x != null)) for (int i = 0; i < o.Count; i++) o[i] = o[i].Concat(i == 0 ? new[] { "宽", "高" } : wide[i] == null ? new[] { "", "" } : new[] { wide[i].Value.Width.ToString(CultureInfo.InvariantCulture), wide[i].Value.Height.ToString(CultureInfo.InvariantCulture) }).ToArray();
            return o;
        }

        static readonly HashSet<string> dull = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "AppData", "Windows", "Program Files", "Program Files (x86)", "ProgramData", "$Recycle.Bin", "System Volume Information", "node_modules", ".git", "Recovery", "PerfLogs" };
        /// <summary>Looks for files and folders by name, however deep they lie: the very name first, then the name without its ending, then names that contain it. Where people keep nothing comes last, and not at all when the very name was found before. all: false when there was more than could be looked through.</summary>
        public static List<string> Find(string root, string name, out bool all)
        {
            var o = new List<string>[] { new List<string>(), new List<string>(), new List<string>() }; name = name.Trim().TrimEnd('\\'); bool open = name.IndexOfAny(new[] { '*', '?' }) >= 0; var like = open ? new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(name).Replace("\\*", ".*").Replace("\\?", ".") + "$", System.Text.RegularExpressions.RegexOptions.IgnoreCase) : null; bool whole = false, over = false;
            var work = System.Threading.Tasks.Task.Run(() =>
            {
                var next = new Queue<string>(); var last = new Queue<string>(); next.Enqueue(root); int seen = 0; while (next.Count + last.Count > 0)
                {
                    if (next.Count == 0) lock (o) if (o[0].Count > 0) return; bool low = next.Count == 0; string at = (low ? last : next).Dequeue(); var inside = new List<FileSystemInfo>(); try { foreach (var x in new DirectoryInfo(at).EnumerateFileSystemInfos()) { if (over || ++seen > 600000) return; inside.Add(x); } } catch (UnauthorizedAccessException) { } catch (IOException) { } catch (System.Security.SecurityException) { }
                    foreach (var x in inside.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
                    {
                        if (over) return; bool folder = (x.Attributes & FileAttributes.Directory) != 0; if (folder && (x.Attributes & FileAttributes.ReparsePoint) == 0) (low || dull.Contains(x.Name) ? last : next).Enqueue(x.FullName);
                        int k = open ? like.IsMatch(x.Name) ? 0 : -1 : string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase) ? 0 : string.Equals(Path.GetFileNameWithoutExtension(x.Name), name, StringComparison.OrdinalIgnoreCase) ? 1 : x.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0 ? 2 : -1; if (k >= 0) lock (o) o[k].Add(x.FullName);
                    }
                } whole = true;
            });
            for (long t = Clock.Ms; !work.Wait(100); ) { long p = Clock.Ms - t; bool some; lock (o) some = o[0].Count > 0; if (p > (some ? 5000 : 12000)) break; } over = true; lock (o) { all = whole || work.IsCompleted && o[0].Count > 0; return (o.FirstOrDefault(x => x.Count > 0) ?? o[0]).ToList(); }
        }

        /// <summary>Opens the properties of the folder a window shows. The window does it itself, so they stay open like any others. False when it is no folder.</summary>
        public static bool Properties(IntPtr window)
        {
            try { dynamic w = View(window); if (w != null) { w.Document.Folder.Self.InvokeVerb("properties"); return true; } }
            catch (Exception e) { Trace.WriteLine("folder: " + e.Message); } return false;
        }
    }
}
