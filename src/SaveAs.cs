using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Yanzi
{
    /// <summary>The "save as" window that comes with Windows, asked directly. Reading it like any other window costs a fifth of a second each time.</summary>
    static class SaveAs
    {
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref Info info);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint process);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint kind);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string kind, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")] static extern IntPtr Get(IntPtr hwnd, uint msg, IntPtr w, StringBuilder text, uint flags, uint ms, out IntPtr result);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")] static extern IntPtr Set(IntPtr hwnd, uint msg, IntPtr w, string text, uint flags, uint ms, out IntPtr result);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] static extern IntPtr Set(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);
        [StructLayout(LayoutKind.Sequential)] struct Info { public int Size, Flags; public IntPtr Active, Focus, Capture, Menu, Moving, Caret; public int Left, Top, Right, Bottom; }

        static string Text(IntPtr h) { var s = new StringBuilder(2048); IntPtr r; return Get(h, 0x0D, new IntPtr(2048), s, 2, 300, out r) == IntPtr.Zero ? "" : s.ToString(); }
        static string Kind(IntPtr h) { var s = new StringBuilder(64); Native.GetClassName(h, s, 64); return s.ToString(); }

        /// <summary>Whether the keyboard already writes into the text of a window. Quicker to ask than to look.</summary>
        public static bool Writes(IntPtr window)
        {
            uint process; var i = new Info(); i.Size = Marshal.SizeOf(typeof(Info)); if (!GetGUIThreadInfo(GetWindowThreadProcessId(window, out process), ref i) || i.Focus == IntPtr.Zero) return false;
            string kind = Kind(i.Focus); return kind == "Edit" || kind.StartsWith("RichEdit", StringComparison.Ordinal);
        }

        /// <summary>Puts text where the cursor is, all of it at once: with quick typing one sign now and then takes the place of the one before it. ctrl+z takes it back, and the clipboard is left alone. False when the keyboard is not in a field that knows this.</summary>
        public static bool Insert(IntPtr window, string text)
        {
            uint process; var i = new Info(); i.Size = Marshal.SizeOf(typeof(Info)); if (!GetGUIThreadInfo(GetWindowThreadProcessId(window, out process), ref i) || i.Focus == IntPtr.Zero) return false;
            string kind = Kind(i.Focus); IntPtr r; return (kind == "Edit" || kind.StartsWith("RichEdit", StringComparison.Ordinal)) && Set(i.Focus, 0xC2, new IntPtr(1), text, 2, 2000, out r) != IntPtr.Zero;
        }

        /// <summary>All that stands in the text field the keyboard is in, letter for letter. Null when it is no such field.</summary>
        public static string All(IntPtr window)
        {
            uint process; var i = new Info(); i.Size = Marshal.SizeOf(typeof(Info)); if (!GetGUIThreadInfo(GetWindowThreadProcessId(window, out process), ref i) || i.Focus == IntPtr.Zero) return null; string kind = Kind(i.Focus); if (kind != "Edit" && !kind.StartsWith("RichEdit", StringComparison.Ordinal)) return null;
            IntPtr n; if (Set(i.Focus, 0x0E, IntPtr.Zero, IntPtr.Zero, 2, 500, out n) == IntPtr.Zero || n.ToInt64() > 2000000) return null; var s = new StringBuilder((int)n + 2); IntPtr r; return Get(i.Focus, 0x0D, new IntPtr(s.Capacity), s, 2, 1500, out r) == IntPtr.Zero ? null : s.ToString();
        }

        /// <summary>The box for the name, once the keyboard is in it. Zero while the window is still being built.</summary>
        public static IntPtr Box(IntPtr dialog)
        {
            uint process; var i = new Info(); i.Size = Marshal.SizeOf(typeof(Info)); if (!GetGUIThreadInfo(GetWindowThreadProcessId(dialog, out process), ref i) || i.Focus == IntPtr.Zero) return IntPtr.Zero;
            return Kind(i.Focus) == "Edit" && GetAncestor(i.Focus, 2) == dialog && Kind(GetAncestor(i.Focus, 1)) == "ComboBox" ? i.Focus : IntPtr.Zero;
        }

        /// <summary>Puts the whole path into the box, in place of what is selected there, the way typing does. Setting the text of the box is not enough: the window is not told of it, and goes on to save under the old name. False when the box then says something else.</summary>
        public static bool Write(IntPtr box, string path) { IntPtr r; Set(box, 0xB1, IntPtr.Zero, new IntPtr(-1), 2, 500, out r); Set(box, 0xC2, new IntPtr(1), path, 2, 500, out r); return Text(box) == path; }

        /// <summary>Whether there is anything to write in or to choose from in a window. A window that only tells how far something has got has neither.</summary>
        public static bool Fields(IntPtr dialog) { bool yes = false; Native.EnumChildWindows(dialog, delegate(IntPtr h, IntPtr l) { string k = Kind(h); if ((k == "Edit" || k == "ComboBox" || k == "DirectUIHWND") && Native.IsWindowVisible(h)) yes = true; return !yes; }, IntPtr.Zero); return yes; }

        /// <summary>Whether the box still says what was written into it.</summary>
        public static bool Says(IntPtr box, string path) { return Text(box) == path; }

        /// <summary>Whether a list in the window, such as "save as type", is already set to something that fits. The name itself does not count.</summary>
        public static bool Shows(IntPtr dialog, Func<string, bool> fits)
        {
            bool yes = false; Native.EnumChildWindows(dialog, delegate(IntPtr h, IntPtr l) { if (Kind(h) == "ComboBox" && FindWindowEx(h, IntPtr.Zero, "Edit", null) == IntPtr.Zero && fits(Text(h))) yes = true; return !yes; }, IntPtr.Zero); return yes;
        }
    }
}
