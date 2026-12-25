using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Yanzi
{
    /// <summary>The person always comes first: their mouse or keys make us wait, Esc twice stops everything.</summary>
    static class Person
    {
        public static int Touched;      // how often the person's own hand was seen
        static long last = -100000, escape = -100000, down = -100000, tap = -100000; static bool alone, pressed; static Native.POINT rest; static Native.HookProc keys, mouse; static IntPtr a, b;
        public static event Action Halt, Call;      // Esc twice, Ctrl twice

        public static void Watch()
        {
            var ready = new ManualResetEvent(false);
            var t = new Thread(delegate()
            {
                keys = Key; mouse = Mouse; var me = Native.GetModuleHandle(null); a = Native.SetWindowsHookEx(13, keys, me, 0); b = Native.SetWindowsHookEx(14, mouse, me, 0); ready.Set();
                Application.Run();
            });
            t.IsBackground = true; t.Name = "person"; t.Priority = ThreadPriority.Highest; t.SetApartmentState(ApartmentState.STA); t.Start(); ready.WaitOne(2000);
        }

        /// <summary>The key that sent the wish off is not a sign that they want the computer back.</summary>
        public static void Forget() { Interlocked.Exchange(ref last, -100000); }
        public static volatile bool Held;      // they are typing on our card
        static long left = -100000;
        /// <summary>Whether they have just pressed somewhere, or gone to another window with the keys. Otherwise it was not them who took the keyboard away from our card.</summary>
        public static bool Went { get { return Clock.Ms - Interlocked.Read(ref left) < 700; } }
        public static long Quiet { get { return Clock.Ms - Interlocked.Read(ref last); } }
        public static bool Busy { get { return Held || Clock.Ms - Interlocked.Read(ref last) < 1200; } }

        static IntPtr Key(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                var k = (Native.KBDLL)Marshal.PtrToStructure(l, typeof(Native.KBDLL)); int m = w.ToInt32();
                if (k.extra != Native.Mine && (k.vk == 0xA2 || k.vk == 0xA3 || k.vk == 0x11))       // a tap: down and up again with nothing in between
                {
                    long now = Clock.Ms; if (m == 0x100 || m == 0x104) { if (!pressed) { pressed = true; down = now; alone = true; } }
                    else { pressed = false; if (alone && now - down < 350) { if (now - tap < 450) { tap = -100000; var c = Call; if (c != null) ThreadPool.QueueUserWorkItem(delegate { c(); }); } else tap = now; } else tap = -100000; alone = false; }
                }
                else if (k.extra != Native.Mine) { alone = false; tap = -100000; }
                if (k.extra != Native.Mine && (m == 0x100 || m == 0x104))
                {
                    long now = Clock.Ms; Interlocked.Exchange(ref last, now); Interlocked.Increment(ref Touched);
                    if (k.vk == 9 && (Control.ModifierKeys & Keys.Alt) != 0 || k.vk == 0x5B || k.vk == 0x5C || k.vk == 0x73) Interlocked.Exchange(ref left, now); if (k.vk == 0x1B) { if (now - escape < 700) { var h = Halt; if (h != null) ThreadPool.QueueUserWorkItem(delegate { h(); }); escape = -100000; } else escape = now; }
                }
            }
            return Native.CallNextHookEx(a, code, w, l);
        }

        static IntPtr Mouse(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                if (w.ToInt32() != 0x200) { alone = false; if (w.ToInt32() != 0x20A) Interlocked.Exchange(ref left, Clock.Ms); } var m = (Native.MSLL)Marshal.PtrToStructure(l, typeof(Native.MSLL));
                if (m.extra != Native.Mine)
                {
                    // A nudge of the desk is not a hand on the mouse.
                    bool moved = w.ToInt32() != 0x200 || Math.Abs(m.pt.X - rest.X) + Math.Abs(m.pt.Y - rest.Y) > 24;
                    if (moved) { rest = m.pt; Interlocked.Exchange(ref last, Clock.Ms); Interlocked.Increment(ref Touched); }
                }
                else rest = m.pt;
            }
            return Native.CallNextHookEx(b, code, w, l);
        }
    }
}
