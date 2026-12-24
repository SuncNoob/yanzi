using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Yanzi
{
    /// <summary>
    /// The date field of classic windows (SysDateTimePick32). It takes the year, the month and the day one after the other: a date typed in one go becomes some other day, and nothing says so.
    /// So the parts are filled in one by one, and the field is asked afterwards what it shows.
    /// </summary>
    static class Dated
    {
        static readonly Regex three = new Regex(@"(\d{1,4})\D+(\d{1,2})\D+(\d{1,4})");

        public static bool Is(IntPtr h) { if (h == IntPtr.Zero) return false; var s = new StringBuilder(128); Native.GetClassName(h, s, 128); return s.ToString().IndexOf("SysDateTimePick32", StringComparison.OrdinalIgnoreCase) >= 0; }

        /// <summary>The date fields of the window in front. Asking what lies under a point is no use: a frame drawn over the whole pane answers for them.</summary>
        static List<KeyValuePair<IntPtr, Rectangle>> All()
        {
            var o = new List<KeyValuePair<IntPtr, Rectangle>>(); Native.EnumChildWindows(Native.GetForegroundWindow(), delegate(IntPtr h, IntPtr l) { Native.RECT r; if (Is(h) && Native.IsWindowVisible(h) && Native.GetWindowRect(h, out r)) o.Add(new KeyValuePair<IntPtr, Rectangle>(h, Rectangle.FromLTRB(r.L, r.T, r.R, r.B))); return true; }, IntPtr.Zero); return o;
        }

        public static IntPtr At(Point p) { return All().Where(x => x.Value.Contains(p)).Select(x => x.Key).FirstOrDefault(); }

        /// <summary>The date field that a label belongs to: the first one to its right, or the one under it.</summary>
        public static IntPtr Of(Rectangle label)
        {
            var all = All(); int mid = label.Y + label.Height / 2, high = Math.Max(12, label.Height); var right = all.Where(x => x.Value.Left >= label.Right - 6 && x.Value.Left < label.Right + 24 * high && x.Value.Top <= mid && x.Value.Bottom >= mid).OrderBy(x => x.Value.Left).ToList(); if (right.Count > 0) return right[0].Key;
            return all.Where(x => x.Value.Top >= label.Bottom - 4 && x.Value.Top < label.Bottom + 3 * high && x.Value.Left < label.Right && x.Value.Right > label.Left).OrderBy(x => x.Value.Top).Select(x => x.Key).FirstOrDefault();
        }

        static string Order()
        {
            string s = Regex.Replace(CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern, "d{3,}|'[^']*'", ""); int y = s.IndexOf('y'), m = s.IndexOf('M'), d = s.IndexOf('d');
            return y < 0 || m < 0 || d < 0 ? "yMd" : y < m && y < d ? m < d ? "yMd" : "ydM" : m < d ? "Mdy" : "dMy";
        }

        /// <summary>The day it shows, or null when its words cannot be read as one.</summary>
        public static DateTime? Reads(IntPtr h)
        {
            string s = Older.Text(h); var m = three.Match(s); DateTime day; if (!m.Success) return DateTime.TryParse(s, out day) ? day.Date : (DateTime?)null; string order = Order();
            try { return new DateTime(int.Parse(m.Groups[order.IndexOf('y') + 1].Value), int.Parse(m.Groups[order.IndexOf('M') + 1].Value), int.Parse(m.Groups[order.IndexOf('d') + 1].Value)); } catch (ArgumentException) { return null; }
        }

        /// <summary>Null when the field shows that day afterwards, otherwise what it does show.</summary>
        public static string Set(IntPtr h, DateTime want)
        {
            string order = Order();
            for (int tries = 0; tries < 3 && Reads(h) != want.Date; tries++)
            {
                Native.RECT r; if (!Native.GetWindowRect(h, out r)) return ""; int high = r.B - r.T; bool tick = (Native.GetWindowLongPtr(h, -16).ToInt64() & 2) != 0;       // a box to tick stands in front of the date in some of them
                Hand.PlainLetters(); Hand.Click(new Point(r.L + (tick ? high : 0) + Math.Max(6, high / 3), (r.T + r.B) / 2), false, 1, null); Thread.Sleep(90 + 120 * tries); int at = 0;
                Action<char, string> put = (part, figures) => { int to = order.IndexOf(part); for (; at < to; at++) { Hand.Press("right"); Thread.Sleep(25); } for (; at > to; at--) { Hand.Press("left"); Thread.Sleep(25); } Hand.Type(figures); Thread.Sleep(50); };
                put('d', "01"); put('M', want.Month.ToString("00")); put('y', want.Year.ToString("0000")); put('d', want.Day.ToString("00"));       // the first of the month on the way: no month is too short for it
                Hand.Press(at > 0 ? "left" : "right"); for (long t = Clock.Ms; Clock.Ms - t < 500 && Reads(h) != want.Date; ) Thread.Sleep(40);
            }
            return Reads(h) == want.Date ? null : Older.Text(h);
        }
    }
}
