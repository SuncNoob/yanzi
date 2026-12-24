using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Accessibility;

namespace Yanzi
{
    /// <summary>A table as it was read. There: how many lines it has in truth when not all of them were read, -1 when nobody knows, 0 when this is all of it.</summary>
    sealed class Grid : List<string[]> { public int There; }

    /// <summary>
    /// The lists of classic Windows programs: Services, Registry Editor, System Information and most older business software.
    /// Asking for every cell the usual way takes half a minute for a few hundred rows. The older accessibility interface answers row by row, and only the rows in view have to be asked for.
    /// </summary>
    static class Rows
    {
        [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h, uint id, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        const uint Client = 0xFFFFFFFC; const int Many = 4000;

        static int Ask(IntPtr h, uint msg, int w) { IntPtr r; return Native.SendMessageTimeout(h, msg, (IntPtr)w, IntPtr.Zero, 2, 700, out r) == IntPtr.Zero ? 0 : (int)r.ToInt64(); }
        public static int Count(IntPtr list) { return Ask(list, 0x1004, 0); }

        /// <summary>1 when a list shows its rows in columns, -1 when it is too busy to say.</summary>
        static int View(IntPtr h) { IntPtr r; return Native.SendMessageTimeout(h, 0x108F, IntPtr.Zero, IntPtr.Zero, 2, 700, out r) == IntPtr.Zero ? -1 : (int)r.ToInt64(); }

        /// <summary>Such lists in a window, as long as they show their rows in columns. any: also those that have no rows yet, or are too busy to say.</summary>
        public static List<IntPtr> In(IntPtr window, bool any = false)
        {
            var o = new List<IntPtr>(); var s = new StringBuilder(128);
            Native.EnumChildWindows(window, delegate(IntPtr h, IntPtr l) { s.Length = 0; Native.GetClassName(h, s, 128); if (s.ToString().IndexOf("SysListView32", StringComparison.OrdinalIgnoreCase) >= 0 && Native.IsWindowVisible(h)) { int view = View(h); if (view == 1 && (any || Count(h) > 0) || view < 0 && any) o.Add(h); }; return true; }, IntPtr.Zero);
            return o;
        }

        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int kind, out uint x, out uint y);

        /// <summary>Windows draws a program that does not know about the scaling of the screen at its old size and stretches it. Its lists give their places as if it were not stretched.</summary>
        static double Stretch(IntPtr h) { uint own = GetDpiForWindow(h), x, y; return own == 0 || GetDpiForMonitor(MonitorFromWindow(h, 2), 0, out x, out y) != 0 || x == 0 ? 1 : (double)x / own; }

        static IAccessible Of(IntPtr h)
        {
            var id = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71"); object o; if (h == IntPtr.Zero || AccessibleObjectFromWindow(h, Client, ref id, out o) != 0) return null; return o as IAccessible;
        }

        public static IntPtr Header(IntPtr list) { IntPtr r; return Native.SendMessageTimeout(list, 0x101F, IntPtr.Zero, IntPtr.Zero, 2, 700, out r) == IntPtr.Zero ? IntPtr.Zero : r; }

        static string Name(IAccessible a, int child) { try { return (a.get_accName(child) ?? "").Trim(); } catch (COMException) { return ""; } catch (ArgumentException) { return ""; } }
        static string More(IAccessible a, int child) { try { return (a.get_accDescription(child) ?? "").Trim(); } catch (COMException) { return ""; } catch (ArgumentException) { return ""; } }

        /// <summary>The names of the columns, from left to right.</summary>
        static List<string> Columns(IntPtr list)
        {
            var o = new List<string>(); var a = Of(Header(list)); if (a == null) return o; int n = 0; try { n = a.accChildCount; } catch (COMException) { }
            for (int i = 1; i <= Math.Min(n, 60); i++) o.Add(Name(a, i)); return o;
        }

        /// <summary>The names of the columns of all such lists in a window.</summary>
        public static List<string> Heads(IntPtr window) { return In(window).SelectMany(Columns).Where(h => h.Length > 0).ToList(); }

        /// <summary>"状态: 正在运行, 启动类型: 自动" becomes one text for each column. The names are known, so a comma inside a text does no harm.</summary>
        static string[] Cells(string first, string rest, List<string> heads)
        {
            var o = new string[Math.Max(1, heads.Count)]; for (int i = 0; i < o.Length; i++) o[i] = ""; o[0] = first; int at = 0, open = -1, from = 0;
            for (int c = 1; c < heads.Count; c++)
            {
                if (heads[c].Length == 0) continue; int hit = -1, end = 0;
                foreach (var colon in new[] { ": ", ":", "：" }) { string mark = heads[c] + colon; for (int p = rest.IndexOf(mark, at, StringComparison.Ordinal); p >= 0; p = rest.IndexOf(mark, p + 1, StringComparison.Ordinal)) if (p == 0 || p > 1 && (rest[p - 1] == ' ' && (rest[p - 2] == ',' || rest[p - 2] == '，' || rest[p - 2] == ';') || rest[p - 1] == ',' || rest[p - 1] == ';' || rest[p - 1] == '，')) { hit = p; end = p + mark.Length; break; } if (hit >= 0) break; }
                if (hit < 0) continue; if (open > 0) o[open] = rest.Substring(from, hit - from).Trim().TrimEnd(',', ';', '，').Trim(); open = c; from = end; at = end;
            }
            if (open > 0) o[open] = rest.Substring(from).Trim(); else if (rest.Length > 0 && o.Length > 1) o[1] = rest; return o;
        }

        /// <summary>The rows in view, ready for the list the models get.</summary>
        public static List<Item> Shown(IntPtr list, IntPtr window)
        {
            var o = new List<Item>(); var a = Of(list); if (a == null) return o; int n = Count(list), top = Ask(list, 0x1027, 0), page = Ask(list, 0x1028, 0); var heads = Columns(list); Native.RECT v; Native.GetWindowRect(list, out v); var view = Rectangle.FromLTRB(v.L, v.T, v.R, v.B); long t = Clock.Ms; double by = Stretch(list); bool own = Windows.Describe(list).Class.StartsWith("WindowsForms", StringComparison.Ordinal);
            for (int i = top; i < Math.Min(n, top + page + 1) && Clock.Ms - t < 600; i++)
            {
                int x = 0, y = 0, w = 0, h = 0; string name = Name(a, i + 1); try { a.accLocation(out x, out y, out w, out h, i + 1); } catch (COMException) { continue; } catch (ArgumentException) { continue; }
                if (i == top && Environment.GetEnvironmentVariable("YANZI_ROWS") != null) Console.WriteLine("    first row 「" + name + "」 at " + x + "," + y + " " + w + "x" + h + ", list " + view + ", stretch " + by + ", heads " + heads.Count);
                var box = Rectangle.Intersect(new Rectangle(v.L + (int)((x - v.L) * by), v.T + (int)((y - v.T) * by), (int)(w * by), (int)(h * by)), view); if (by != 1) { var other = Rectangle.Intersect(new Rectangle((int)(x * by), (int)(y * by), (int)(w * by), (int)(h * by)), view); if (other.Width * other.Height > box.Width * box.Height || own && other.Width * other.Height == box.Width * box.Height) box = other; }       // lists drawn by .NET count from the corner of the screen
                if (box.Height < 4 || box.Width < 4) continue; int state = 0; try { object s = a.get_accState(i + 1); if (s is int) state = (int)s; } catch (COMException) { }
                var cells = Cells(name, More(a, i + 1), heads); var it = new Item { Window = window, Kind = "列表项", Name = name, Box = box, On = (state & 2) != 0, Focused = (state & 4) != 0 && (state & 2) != 0, Heads = heads.ToArray(), Cells = cells };
                it.Value = string.Join(" | ", cells.Skip(1).Select(c => c.Length > 30 ? c.Substring(0, 30) + "…" : c)).TrimEnd(' ', '|'); it.Spot = new Point(box.X + Math.Min(60, box.Width / 3), box.Y + box.Height / 2); o.Add(it);
            }
            if (o.Count > 0 && heads.Count > 1) o.Insert(0, new Item { Window = window, Kind = "列标题", Words = true, Name = string.Join(" | ", heads), Box = new Rectangle(view.X, view.Y, view.Width, 22) });
            return o;
        }

        /// <summary>The whole list as a table, with the names of the columns on top.</summary>
        public static List<string[]> Table(IntPtr list)
        {
            var o = new Grid(); var a = Of(list); if (a == null) return o; var heads = Columns(list); int all = Count(list), n = Math.Min(all, Many); long t = Clock.Ms; if (heads.Count == 0) heads.Add("名称"); o.Add(heads.ToArray());
            for (int i = 1; i <= n && Clock.Ms - t < 6000; i++) o.Add(Cells(Name(a, i), heads.Count > 1 ? More(a, i) : "", heads)); if (o.Count - 1 < all) o.There = all; return o;
        }

        /// <summary>Whether a row that fits is in the list, in view or not.</summary>
        public static bool Has(IntPtr window, Func<Item, int> fit) { return Look(window, fit, false); }

        /// <summary>Brings the row that fits best into view. False when no row does.</summary>
        public static bool Reveal(IntPtr window, Func<Item, int> fit) { return Look(window, fit, true); }

        static bool Look(IntPtr window, Func<Item, int> fit, bool show)
        {
            foreach (var list in In(window))
            {
                var a = Of(list); if (a == null) continue; int n = Math.Min(Count(list), Many), best = -1, most = 44, room = n < Many ? 2500 : 500; long t = Clock.Ms;       // of a log with fifty thousand lines only the start is worth a look
                for (int i = 0; i < n && Clock.Ms - t < room; i++) { int f = fit(new Item { Kind = "列表项", Name = Name(a, i + 1), Value = "" }); if (f > most) { most = f; best = i; if (f >= 100) break; } }
                if (best >= 0) { if (show) Ask(list, 0x1013, best); return true; }
            }
            return false;
        }
    }
}
