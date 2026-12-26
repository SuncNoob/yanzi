using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace Yanzi
{
    static class Clock
    {
        static readonly Stopwatch watch = Stopwatch.StartNew();
        public static long Ms { get { return watch.ElapsedMilliseconds; } }
    }

    static class Native
    {
        // Marks our own input, so the hooks can tell it from the person's.
        public static readonly UIntPtr Mine = new UIntPtr(0x59414E5Au);

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx, dy; public uint data, flags, time; public UIntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort vk, scan; public uint flags, time; public UIntPtr extra; }
        [StructLayout(LayoutKind.Explicit)] public struct UNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public UNION u; }
        [StructLayout(LayoutKind.Sequential)] public struct BITMAPINFO { public int size, width, height; public short planes, bits; public int compression, image, xppm, yppm, used, important, colors; }
        [StructLayout(LayoutKind.Sequential)] public struct KBDLL { public uint vk, scan, flags, time; public UIntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] public struct MSLL { public POINT pt; public uint data, flags, time; public UIntPtr extra; }

        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO bi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, uint rop);
        [DllImport("gdi32.dll")] public static extern bool GdiFlush();
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd); [DllImport("user32.dll")] public static extern bool LockSetForegroundWindow(uint what);       // 1: no other program can put its window in front, 2: they can again
        [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd); [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr hwnd); [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint what, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        [StructLayout(LayoutKind.Sequential)] public struct IOCOUNTERS { public ulong reads, writes, others, read, written, other; }
        [DllImport("kernel32.dll")] public static extern bool GetProcessIoCounters(IntPtr process, out IOCOUNTERS c);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hwnd, StringBuilder s, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hwnd, StringBuilder s, int max);
        public delegate bool EnumProc(IntPtr hwnd, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct SHFILEOPSTRUCT { public IntPtr window; public uint func; public string from, to; public ushort flags; public bool aborted; public IntPtr names; public string title; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern void SHChangeNotify(int what, uint flags, string one, string two);
        [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr parent, EnumProc f, IntPtr l);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT value, int size);
        [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint how);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
        [DllImport("imm32.dll")] public static extern IntPtr ImmGetDefaultIMEWnd(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);
        [DllImport("user32.dll")] public static extern uint GetDoubleClickTime();
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

        [StructLayout(LayoutKind.Sequential)] public struct CURSORINFO { public int size, flags; public IntPtr cursor; public POINT at; }
        [DllImport("user32.dll")] public static extern bool GetCursorInfo(ref CURSORINFO c);
        [DllImport("user32.dll")] public static extern IntPtr LoadCursor(IntPtr module, IntPtr id);
        [DllImport("user32.dll")] public static extern bool IsHungAppWindow(IntPtr hwnd);

        public delegate void WinEventProc(IntPtr hook, uint what, IntPtr window, int thing, int child, uint thread, uint at);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint from, uint to, IntPtr module, WinEventProc f, uint pid, uint thread, uint flags);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);
        [StructLayout(LayoutKind.Sequential)] public struct POWERTHROTTLING { public uint version, control, state; }
        [DllImport("kernel32.dll")] public static extern bool SetProcessInformation(IntPtr process, int what, ref POWERTHROTTLING s, int size);
        [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentProcess();
        [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl)] public static extern unsafe int memcmp(void* a, void* b, UIntPtr n);

        public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, HookProc f, IntPtr module, uint thread);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
    }

    sealed class Win
    {
        public IntPtr Handle;
        public string Title, Class, App;
        public Rectangle Box;
        public bool Popup;
        public uint Pid;
    }

    /// <summary>The windows a person would say are open, top first.</summary>
    static class Windows
    {
        static readonly Dictionary<uint, string> apps = new Dictionary<uint, string>();

        public static string App(uint pid)
        {
            lock (apps)
            {
                string name;
                if (apps.TryGetValue(pid, out name)) return name;
                try { using (var p = Process.GetProcessById((int)pid)) name = p.ProcessName; }
                catch (ArgumentException) { name = ""; }
                catch (InvalidOperationException) { name = ""; }
                if (apps.Count > 400) apps.Clear();
                apps[pid] = name;
                return name;
            }
        }

        public static Win Describe(IntPtr h)
        {
            if (Dry.Page != null && h == Native.GetForegroundWindow()) return Dry.Front(h); var w = new Win { Handle = h, Title = "", Class = "", App = "" };
            if (h == IntPtr.Zero) return w;
            var s = new StringBuilder(512);
            Native.GetWindowText(h, s, 512); w.Title = s.ToString();
            s.Length = 0; Native.GetClassName(h, s, 512); w.Class = s.ToString();
            Native.GetWindowThreadProcessId(h, out w.Pid); w.App = App(w.Pid);
            Native.RECT r; Native.GetWindowRect(h, out r); w.Box = Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
            long style = Native.GetWindowLongPtr(h, -16).ToInt64();
            w.Popup = (style & 0x80000000L) != 0 && (style & 0x00C00000L) != 0x00C00000L; // WS_POPUP without a caption: menus, lists, tooltips
            return w;
        }

        public static bool Shown(IntPtr h)
        {
            if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return false;
            int cloaked; if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return false;
            Native.RECT r; Native.GetWindowRect(h, out r); return r.R - r.L > 4 && r.B - r.T > 4;
        }

        public static List<Win> All()
        {
            var list = new List<Win>(); var seen = new HashSet<IntPtr>();
            Native.EnumWindows(delegate(IntPtr h, IntPtr l) { seen.Add(h); if (Shown(h)) list.Add(Describe(h)); return true; }, IntPtr.Zero);
            // That leaves out what Windows itself draws on top of everything, such as the Start menu and "open with".
            int n = 0; var top = new List<Win>(); for (IntPtr h = Native.FindWindowEx(IntPtr.Zero, IntPtr.Zero, null, null); h != IntPtr.Zero && n++ < 3000; h = Native.FindWindowEx(IntPtr.Zero, h, null, null)) if (!seen.Contains(h) && Shown(h)) { var w = Describe(h); if (w.App != "TextInputHost") top.Add(w); }
            list.InsertRange(0, top); return list;
        }

        /// <summary>The pointer shows the hourglass, or the program in front does not answer. (The small "starting" pointer says nothing about the window in front.)</summary>
        public static bool Busy()
        {
            var c = new Native.CURSORINFO { size = Marshal.SizeOf(typeof(Native.CURSORINFO)) };
            return Native.GetCursorInfo(ref c) && c.cursor != IntPtr.Zero && c.cursor == Native.LoadCursor(IntPtr.Zero, new IntPtr(32514)) || Native.IsHungAppWindow(Native.GetForegroundWindow());
        }

        static readonly HashSet<IntPtr> silent = new HashSet<IntPtr>();       // windows that were waited for once and did not come back

        /// <summary>One visible part of a window for each of its threads.</summary>
        public static List<IntPtr> Parts(IntPtr window)
        {
            var o = new Dictionary<uint, IntPtr>(); uint pid; o[Native.GetWindowThreadProcessId(window, out pid)] = window;
            Native.EnumChildWindows(window, delegate(IntPtr h, IntPtr l) { uint p, thread = Native.GetWindowThreadProcessId(h, out p); if (!o.ContainsKey(thread) && Native.IsWindowVisible(h)) o[thread] = h; return true; }, IntPtr.Zero); return o.Values.ToList();
        }

        /// <summary>Waits until every part of a window answers again. The list in the Event Viewer runs in a thread of its own and stands still for up to twenty seconds while it fetches a large log. From outside nothing shows: the window answers, and nothing is being calculated. lag: how long after a click such a part may take to begin.</summary>
        public static void Calm(IntPtr window, int most, int lag)
        {
            for (long from = Clock.Ms, since = from; ; System.Threading.Thread.Sleep(80))
            {
                IntPtr r; var parts = Parts(window); bool all = parts.All(h => Native.SendMessageTimeout(h, 0, IntPtr.Zero, IntPtr.Zero, 2, 100, out r) != IntPtr.Zero); long now = Clock.Ms;       // looked up anew each time: another page brings other parts
                if (!all) { lag = 300; since = now; } else if (now - since >= lag) { lock (silent) silent.Remove(window); if (now - from > 1500 && Environment.GetEnvironmentVariable("YANZI_TIMES") != null) Console.WriteLine("    waited " + (now - from) + " ms for an answer"); return; }
                lock (silent) { if (silent.Contains(window)) return; if (now - from > most) { silent.Add(window); return; } }
            }
        }

        public static bool Shell(Win w) { return w.Class == "Progman" || w.Class == "WorkerW"; }
        /// <summary>A message from Windows in the corner of the screen, or a gadget or an advertisement that some other program lets float over everything. It can take the keyboard, though nobody has chosen it.</summary>
        public static bool Notice(Win w) { return w.Popup && w.App != "yanzi" && w.Class != "#32768" && (long)w.Box.Width * w.Box.Height < 140000 && (Native.GetWindowLongPtr(w.Handle, -20).ToInt64() & 0x88) == 0x88 || string.Equals(w.App, "ShellExperienceHost", StringComparison.OrdinalIgnoreCase) && (w.Title == "新通知" || w.Title.Equals("New notification", StringComparison.OrdinalIgnoreCase)); }
        public static bool Bar(Win w) { return w.Class == "Shell_TrayWnd" || w.Class == "Shell_SecondaryTrayWnd"; }

        public static uint Card8;       // the thread that our own card lives on
        /// <summary>Brings a window to the front; Windows only allows this right after input from the same program. While they are writing on our card nothing comes in front of it: that waits until they are done.</summary>
        public static bool Raise(IntPtr h)
        {
            if (Person.Held && Card8 != 0 && Native.GetCurrentThreadId() != Card8) Person.Lets();
            if (Native.IsIconic(h)) Native.ShowWindow(h, 9);
            if (Native.GetForegroundWindow() == h) return true;
            Hand.Nudge();
            uint pid; uint other = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid), me = Native.GetCurrentThreadId();
            IntPtr answer; bool awake = Native.SendMessageTimeout(Native.GetForegroundWindow(), 0, IntPtr.Zero, IntPtr.Zero, 2, 80, out answer) != IntPtr.Zero;      // joined to a program that is busy, one waits as long as it does
            bool joined = awake && other != 0 && other != me && Native.AttachThreadInput(me, other, true);
            if (awake) Native.BringWindowToTop(h); Native.SetForegroundWindow(h);
            if (joined) Native.AttachThreadInput(me, other, false);
            Func<int, bool> there = n => { for (int i = 0; i < n; i++) { if (Native.GetForegroundWindow() == h) return true; System.Threading.Thread.Sleep(15); } return Native.GetForegroundWindow() == h; };
            if (there(Notice(Describe(Native.GetForegroundWindow())) ? 6 : 20)) return true;
            // What Windows itself draws, such as a notice, does not let go that easily.
            var r = Describe(h).Box; foreach (int share in new[] { 50, 62, 74, 38, 26 })       // nobody can refuse a click on the empty part of the title bar
            {
                var p = new Point(r.X + r.Width * share / 100, Math.Max(r.Y, 0) + 16); IntPtr hit; if (Native.GetAncestor(Native.WindowFromPoint(new Native.POINT { X = p.X, Y = p.Y }), 2) != h) continue;
                if (Native.SendMessageTimeout(h, 0x84, IntPtr.Zero, new IntPtr(p.Y << 16 | p.X & 0xFFFF), 2, 200, out hit) == IntPtr.Zero || hit.ToInt64() != 2) continue; Hand.Click(p, false, 1, null); if (there(20)) return true;
            }
            return false;
        }
    }
}
