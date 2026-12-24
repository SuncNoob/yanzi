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
        static long last = -100000, escape = -100000; static Native.POINT rest; static Native.HookProc keys, mouse; static IntPtr a, b;
        public static event Action Halt;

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
        public static bool Busy { get { return Clock.Ms - Interlocked.Read(ref last) < 1200; } }

        static IntPtr Key(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                var k = (Native.KBDLL)Marshal.PtrToStructure(l, typeof(Native.KBDLL)); int m = w.ToInt32();
                if (k.extra != Native.Mine && (m == 0x100 || m == 0x104))
                {
                    long now = Clock.Ms; Interlocked.Exchange(ref last, now); Interlocked.Increment(ref Touched);
                    if (k.vk == 0x1B) { if (now - escape < 700) { var h = Halt; if (h != null) ThreadPool.QueueUserWorkItem(delegate { h(); }); escape = -100000; } else escape = now; }
                }
            }
            return Native.CallNextHookEx(a, code, w, l);
        }

        static IntPtr Mouse(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                var m = (Native.MSLL)Marshal.PtrToStructure(l, typeof(Native.MSLL));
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
