using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Yanzi
{
    /// <summary>Mouse and keyboard, as real input events.</summary>
    static class Hand
    {
        static readonly int size = Marshal.SizeOf(typeof(Native.INPUT));
        static readonly Dictionary<string, ushort> keys = new Dictionary<string, ushort> {
            {"ctrl",0x11},{"control",0x11},{"shift",0x10},{"alt",0x12},{"win",0x5B},{"cmd",0x5B},{"super",0x5B},{"enter",0x0D},{"return",0x0D},{"esc",0x1B},{"escape",0x1B},{"tab",0x09},{"space",0x20},{"backspace",0x08},{"delete",0x2E},{"del",0x2E},
            {"insert",0x2D},{"home",0x24},{"end",0x23},{"pageup",0x21},{"pgup",0x21},{"pagedown",0x22},{"pgdn",0x22},{"up",0x26},{"down",0x28},{"left",0x25},{"right",0x27},{"apps",0x5D},{"menu",0x5D},{"printscreen",0x2C},{"capslock",0x14},
            {"plus",0xBB},{"=",0xBB},{"-",0xBD},{"minus",0xBD},{",",0xBC},{".",0xBE},{"/",0xBF},{";",0xBA},{"'",0xDE},{"[",0xDB},{"]",0xDD},{"\\",0xDC},{"`",0xC0} };

        public static long At;      // when anything was last pressed, moved or typed
        static void Send(params Native.INPUT[] e) { Native.SendInput((uint)e.Length, e, size); Interlocked.Exchange(ref At, Clock.Ms); }
        static Native.INPUT Key(ushort vk, bool up)
        {
            bool wide = vk >= 0x21 && vk <= 0x2E || vk == 0x5B || vk == 0x5D;
            return new Native.INPUT { type = 1, u = new Native.UNION { ki = new Native.KEYBDINPUT { vk = vk, flags = (up ? 2u : 0) | (wide ? 1u : 0), extra = Native.Mine } } };
        }
        static Native.INPUT Mouse(uint flags, int x, int y, uint data) { return new Native.INPUT { u = new Native.UNION { mi = new Native.MOUSEINPUT { dx = x, dy = y, data = data, flags = flags, extra = Native.Mine } } }; }

        /// <summary>A key that does nothing: Windows lets the program that sent the last input bring windows forward.</summary>
        public static void Nudge() { long was = At; Send(Key(0xFC, false), Key(0xFC, true)); At = was; }

        public static void Move(Point p)
        {
            int w = Native.GetSystemMetrics(0), h = Native.GetSystemMetrics(1);
            Send(Mouse(0x8001, (int)((p.X * 65536L + w / 2) / w), (int)((p.Y * 65536L + h / 2) / h), 0));
        }

        static void Glide(Point to)
        {
            Native.POINT a; Native.GetCursorPos(out a);
            for (int i = 1; i <= 3; i++) { Move(new Point(a.X + (to.X - a.X) * i / 3, a.Y + (to.Y - a.Y) * i / 3)); Thread.Sleep(2); }
        }

        public static void Hover(Point p) { long t = Clock.Ms; Glide(p); Meter.Add('h', t, Clock.Ms); }

        public static void Click(Point p, bool right, int times, string hold)
        {
            long t0 = Clock.Ms; Glide(p); Thread.Sleep(8); uint down = right ? 8u : 2u, up = right ? 16u : 4u; ushort mod = hold == "ctrl" ? (ushort)0x11 : hold == "shift" ? (ushort)0x10 : (ushort)0;
            if (mod != 0) { Send(Key(mod, false)); Thread.Sleep(12); }
            for (int i = 0; i < times; i++) { if (i > 0) Thread.Sleep(40); Send(Mouse(down, 0, 0, 0)); Thread.Sleep(14); Send(Mouse(up, 0, 0, 0)); }
            if (mod != 0) { Thread.Sleep(12); Send(Key(mod, true)); } Meter.Add('h', t0, Clock.Ms);
        }

        public static void Drag(Point a, Point b, string hold)
        {
            ushort held = hold == "shift" ? (ushort)0x10 : hold == "ctrl" ? (ushort)0x11 : (ushort)0;
            long t0 = Clock.Ms; Glide(a); Thread.Sleep(45); if (held != 0) { Send(Key(held, false)); Thread.Sleep(20); } Send(Mouse(2, 0, 0, 0)); Thread.Sleep(90);
            for (int i = 1; i <= 16; i++) { Move(new Point(a.X + (b.X - a.X) * i / 16, a.Y + (b.Y - a.Y) * i / 16)); Thread.Sleep(14); }
            Thread.Sleep(140); Send(Mouse(4, 0, 0, 0)); if (held != 0) Send(Key(held, true)); Meter.Add('h', t0, Clock.Ms);
        }

        public static void Scroll(int notches, bool sideways)
        {
            long t0 = Clock.Ms; for (int i = 0; i < Math.Abs(notches); i++) { Send(Mouse(sideways ? 0x1000u : 0x800u, 0, 0, unchecked((uint)(notches > 0 ? 120 : -120)))); Thread.Sleep(12); } Meter.Add('h', t0, Clock.Ms);
        }

        /// <summary>Text goes in as characters, so the input method in use does not matter. ⏎ is the Enter key.</summary>
        public static void Type(string text)
        {
            int n = 0, at = 0; long t0 = Clock.Ms;
            foreach (char c in text)
            {
                if (Person.Struck > t0) { Meter.Add('h', t0, Clock.Ms); throw new Miss("他动了键盘或鼠标，马上停了手，只打到第 " + at + " 个字，后面的没有打"); } at++;
                if (c == '⏎' || c == '\n') { Press("enter"); Thread.Sleep(25); continue; }
                if (c == '\r') continue;
                if (c == '\t') { Press("tab"); Thread.Sleep(25); continue; }
                Send(new Native.INPUT { type = 1, u = new Native.UNION { ki = new Native.KEYBDINPUT { scan = c, flags = 4, extra = Native.Mine } } },
                     new Native.INPUT { type = 1, u = new Native.UNION { ki = new Native.KEYBDINPUT { scan = c, flags = 6, extra = Native.Mine } } });
                Thread.Sleep(char.IsLetterOrDigit(c) ? ++n % 12 == 0 ? 12 : 5 : 14);       // any faster, and a comma changes places with the letter before it
            }
            Meter.Add('h', t0, Clock.Ms);
        }

        public static ushort[] Chord(string combo)
        {
            combo = combo.Trim().ToLowerInvariant(); var parts = combo == "+" ? new[] { "plus" } : combo.Replace("++", "+plus").Split('+'); var list = new List<ushort>();
            foreach (var raw in parts)
            {
                string k = raw.Trim(); ushort vk; int f;
                if (k.Length == 0) return null;
                if (keys.TryGetValue(k, out vk)) list.Add(vk);
                else if (k.Length == 1 && (k[0] >= 'a' && k[0] <= 'z' || k[0] >= '0' && k[0] <= '9')) list.Add((ushort)char.ToUpperInvariant(k[0]));
                else if (k[0] == 'f' && int.TryParse(k.Substring(1), out f) && f >= 1 && f <= 24) list.Add((ushort)(0x6F + f));
                else return null;
            }
            return list.ToArray();
        }

        public static bool Press(string combo, int hold = 4)
        {
            var chord = Chord(combo); if (chord == null) return false; long t0 = Clock.Ms;
            foreach (var k in chord) { Send(Key(k, false)); Thread.Sleep(hold); }
            foreach (var k in chord.Reverse()) { Send(Key(k, true)); Thread.Sleep(2); }
            Meter.Add('h', t0, Clock.Ms); return true;
        }

        /// <summary>Puts the input method into plain letters, so menu keys and shortcuts are not swallowed by it.</summary>
        public static void PlainLetters()
        {
            var ime = Native.ImmGetDefaultIMEWnd(Native.GetForegroundWindow()); IntPtr r;
            if (ime != IntPtr.Zero) Native.SendMessageTimeout(ime, 0x283, new IntPtr(2), IntPtr.Zero, 2, 120, out r);
        }

        /// <summary>Lets go of every modifier, whatever state an interrupted action left behind.</summary>
        public static void Release() { foreach (ushort k in new ushort[] { 0x10, 0x11, 0x12, 0x5B }) Send(Key(k, true)); Send(Mouse(4, 0, 0, 0)); }

        /// <summary>For this text only: not kept in the history of the clipboard, not sent to other devices.</summary>
        static void Lay(string text)
        {
            var data = new DataObject(); data.SetText(text, TextDataFormat.UnicodeText); foreach (var f in new[] { "ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard" }) data.SetData(f, new System.IO.MemoryStream(new byte[4])); Clipboard.SetDataObject(data, true, 10, 50);
        }

        /// <summary>Longer text goes in through the clipboard, which is put back afterwards, once the text has arrived. False when nothing was pasted.</summary>
        public static bool Paste(string text, Func<bool> arrived)
        {
            bool ok = false; long t0 = Clock.Ms;
            using (var sent = new ManualResetEvent(false)) using (var there = new ManualResetEvent(false))
            {
                var t = new Thread(delegate()
                {
                    try
                    {
                        var held = Clipboard.GetDataObject(); bool words = Clipboard.ContainsText(); if (!words && held != null && held.GetFormats().Length > 0) return;       // a picture or files of the person: they could not be put back, so the text is typed
                        string before = words ? Clipboard.GetText() : null; Lay(text.Replace("⏎", "\r\n")); Press("ctrl+v"); ok = true; sent.Set(); there.WaitOne(3000); if (before != null) Lay(before); else Clipboard.Clear();
                    }
                    catch (Exception) { } finally { sent.Set(); }       // on a thread of its own, where nobody else could catch it
                });
                t.SetApartmentState(ApartmentState.STA); t.Start(); sent.WaitOne(); if (ok) { if (arrived == null) Thread.Sleep(350); else { for (long s = Clock.Ms; Clock.Ms - s < 1600 && !arrived(); ) Thread.Sleep(12); Thread.Sleep(30); } } there.Set(); t.Join();
            }
            Meter.Add('h', t0, Clock.Ms); return ok;
        }
    }
}
