using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Accessibility;

namespace Yanzi
{
    /// <summary>
    /// The dialogs of classic Windows programs, asked part by part with plain window messages. This is for a dialog whose reading interface does not answer:
    /// the print window of Notepad falls silent there now and then, because the page behind it waits for it, while every button in it still tells its name.
    /// </summary>
    static class Older
    {
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref Info info);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")] static extern IntPtr Get(IntPtr hwnd, uint msg, IntPtr w, StringBuilder text, uint flags, uint ms, out IntPtr result);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] static extern IntPtr Place(IntPtr hwnd, uint msg, IntPtr w, ref Native.RECT r, uint flags, uint ms, out IntPtr result);
        [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h, uint id, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        [StructLayout(LayoutKind.Sequential)] struct Info { public int Size, Flags; public IntPtr Active, Focus, Capture, Menu, Moving, Caret; public int Left, Top, Right, Bottom; }

        static string Kind(IntPtr h) { var s = new StringBuilder(64); Native.GetClassName(h, s, 64); return s.ToString(); }
        public static string Text(IntPtr h, uint msg = 0x0D, int w = 1024) { var s = new StringBuilder(1024); IntPtr r; return Get(h, msg, new IntPtr(w), s, 2, 200, out r) == IntPtr.Zero ? "" : s.ToString(); }
        static int Ask(IntPtr h, uint msg, int w) { IntPtr r; return Native.SendMessageTimeout(h, msg, new IntPtr(w), IntPtr.Zero, 2, 200, out r) == IntPtr.Zero ? -1 : (int)r.ToInt64(); }

        /// <summary>打印(&P) is shown as 打印(P).</summary>
        static string Shown(string s) { return System.Text.RegularExpressions.Regex.Replace(s, "&(.)", "$1").Trim(); }

        public static bool Fits(Win w) { return w.Class == "#32770"; }

        /// <summary>Whether part of the dialog is drawn by Windows itself, as in the file dialogs. Its words cannot be had this way.</summary>
        public static bool Drawn(IntPtr window) { bool yes = false; Native.EnumChildWindows(window, delegate(IntPtr h, IntPtr l) { if (Kind(h) == "DirectUIHWND" && Native.IsWindowVisible(h)) yes = true; return !yes; }, IntPtr.Zero); return yes; }

        /// <summary>The part of the window that has the keyboard.</summary>
        public static IntPtr Focus(IntPtr window)
        {
            uint process; var i = new Info(); i.Size = Marshal.SizeOf(typeof(Info)); return GetGUIThreadInfo(Native.GetWindowThreadProcessId(window, out process), ref i) ? i.Focus : IntPtr.Zero;
        }

        public static List<Item> Items(IntPtr window)
        {
            var o = new List<Item>(); var parts = new List<IntPtr>(); Native.EnumChildWindows(window, delegate(IntPtr h, IntPtr l) { if (parts.Count < 300 && Native.IsWindowVisible(h)) parts.Add(h); return true; }, IntPtr.Zero);
            foreach (var w in Windows.All()) { if (w.Handle == window) break; if (w.Popup && w.Class == "ComboLBox") parts.Add(w.Handle); }       // a list that hangs open
            string label = ""; IntPtr focus = Focus(window); long t = Clock.Ms;
            foreach (var h in parts)
            {
                Native.RECT r; if (Clock.Ms - t > 2500 || !Native.GetWindowRect(h, out r)) continue; var box = Rectangle.FromLTRB(r.L, r.T, r.R, r.B); if (box.Width < 3 || box.Height < 3) continue;
                string kind = Kind(h); int style = (int)(Native.GetWindowLongPtr(h, -16).ToInt64() & 0xFFFFFFFF); Item i = null; string above = Kind(Native.GetAncestor(h, 1));
                if (kind == "Button")
                {
                    int type = style & 0xF; if (type == 7) { label = ""; continue; }       // only a frame around others
                    bool box1 = type == 2 || type == 3 || type == 5 || type == 6, one = type == 4 || type == 9; i = new Item { Kind = box1 ? "复选框" : one ? "单选" : "按钮", Name = Shown(Text(h)) }; if (i.Name.Length == 0 && !box1) continue;
                    if (box1 || one) { i.On = Ask(h, 0xF0, 0) == 1; if (box1) i.Turned = i.On ? 1 : 0; } label = "";
                }
                else if (kind == "Static") { int type = style & 0x1F; if (type >= 3 && type <= 9 || type >= 14 && type <= 18) continue; string s = Shown(Text(h)); if (s.Length == 0) continue; i = new Item { Kind = "文字", Name = s, Words = true }; label = s; }
                else if (kind == "Edit" || kind.StartsWith("RichEdit", StringComparison.OrdinalIgnoreCase))
                {
                    bool secret = (style & 0x20) != 0 || Reader.Hush(label); i = new Item { Kind = "输入框", Name = label.TrimEnd(':', '：', ' '), Fixed = (style & 0x800) != 0, Password = secret, Value = secret ? "" : Text(h) }; label = "";
                }
                else if (kind == "ComboBox") { if (Native.FindWindowEx(h, IntPtr.Zero, "Edit", null) != IntPtr.Zero) continue; /* one that can be written in: the field inside it is listed */ i = new Item { Kind = "下拉框", Name = label.TrimEnd(':', '：', ' '), Value = Text(h) }; label = ""; }
                else if (kind == "ListBox" || kind == "ComboLBox")
                {
                    int n = Ask(h, 0x18B, 0), top = Math.Max(0, Ask(h, 0x18E, 0)); if ((style & 0x30) != 0 && (style & 0x40) == 0) continue;       // drawn by the program, without words
                    for (int k = top; k < Math.Min(n, top + 40); k++) { var p = new Native.RECT(); IntPtr done; if (Place(h, 0x198, new IntPtr(k), ref p, 2, 200, out done) == IntPtr.Zero) break; var at = Rectangle.Intersect(new Rectangle(box.X + p.L, box.Y + p.T, p.R - p.L, p.B - p.T), box); if (at.Height < 4) break; string s = Shown(Text(h, 0x189, k)); if (s.Length > 0) o.Add(new Item { Window = window, Kind = "列表项", Name = s, Box = at, On = Ask(h, 0x187, k) == 1 }); }
                    continue;
                }
                else if (kind.IndexOf("SysListView32", StringComparison.OrdinalIgnoreCase) >= 0) { o.AddRange(Inside(h, window, "列表项", box)); continue; }
                else if (kind.IndexOf("SysTabControl32", StringComparison.OrdinalIgnoreCase) >= 0) { o.AddRange(Inside(h, window, "标签页", box)); continue; }
                if (i == null) continue; i.Window = window; i.Box = box; i.Disabled = !IsWindowEnabled(h); i.Focused = h == focus; if (i.Disabled && i.Words) i.Disabled = false; o.Add(i);
            }
            return o;
        }

        /// <summary>The entries of a list or the pages of a dialog, by the older accessibility interface. It asks them by window messages as well, but the time is limited all the same.</summary>
        static List<Item> Inside(IntPtr h, IntPtr window, string kind, Rectangle view)
        {
            return Reader.Soon1(() =>
            {
                var o = new List<Item>(); var id = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71"); object got; if (AccessibleObjectFromWindow(h, 0xFFFFFFFC, ref id, out got) != 0) return o; var a = got as IAccessible; if (a == null) return o; int n = Math.Min(a.accChildCount, 60);
                for (int k = 1; k <= n; k++) { int x, y, w, d; string s; try { s = (a.get_accName(k) ?? "").Trim(); a.accLocation(out x, out y, out w, out d, k); } catch (COMException) { continue; } catch (ArgumentException) { continue; } var at = Rectangle.Intersect(new Rectangle(x, y, w, d), view); if (s.Length == 0 || at.Height < 4 || at.Width < 4) continue; int state = 0; try { object v = a.get_accState(k); if (v is int) state = (int)v; } catch (COMException) { } o.Add(new Item { Window = window, Kind = kind, Name = Shown(s), Box = at, On = (state & 2) != 0 }); }
                return o;
            }, new List<Item>(), 700);
        }
    }
}
