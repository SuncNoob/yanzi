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
        static long last = -100000, spell = -100000, struck = -100000, escape = -100000, down = -100000, tap = -100000; static int strikes; static bool alone, pressed; static Native.POINT rest; static Native.HookProc keys, mouse; static IntPtr a, b;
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
        public static void Forget() { Interlocked.Exchange(ref last, -100000); Volatile.Write(ref strikes, 0); }
        public static volatile bool Held;      // they are typing on our card
        /// <summary>Waits while they are writing on our card. Somebody who has walked away from half a sentence does not hold things up for ever.</summary>
        public static void Lets() { long t = Clock.Ms; while (Held && (Clock.Ms - t < 60000 || Quiet < 60000)) Nap.For(40); Meter.Add('p', t, Clock.Ms); }
        static long left = -100000;
        /// <summary>Whether they have just pressed somewhere, or gone to another window with the keys. Otherwise it was not them who took the keyboard away from our card.</summary>
        public static bool Went { get { return Clock.Ms - Interlocked.Read(ref left) < 700; } }
        /// <summary>For the log: what the hands did meanwhile, in numbers. Never which keys.</summary>
        public static string Told8 { get { return (Held ? "on our card, " : "") + "touched " + Touched + ", pressed " + Volatile.Read(ref strikes) + ", still for " + Quiet + " ms"; } }
        public static long Quiet { get { return Clock.Ms - Interlocked.Read(ref last); } }
        public static bool Busy { get { return Held || Clock.Ms - Interlocked.Read(ref last) < Need; } }
        /// <summary>How long their hands must have been still before we go on: a mouse that was only pushed aside is soon over, somebody who works there is not to be interrupted at the first pause.</summary>
        static int Need { get { int n = Volatile.Read(ref strikes); return n == 0 ? 700 : Taken ? 4000 : 1200; } }
        /// <summary>They are working on the computer themselves, and not just passing by.</summary>
        public static bool Taken { get { int n = Volatile.Read(ref strikes); return n >= 6 || n > 0 && Interlocked.Read(ref last) - Interlocked.Read(ref spell) > 6000; } }
        /// <summary>When they last pressed a key or a button of the mouse on something that is not ours: then the screen may be another one than it was.</summary>
        public static long Struck { get { return Interlocked.Read(ref struck); } }
        static readonly System.Collections.Concurrent.ConcurrentDictionary<IntPtr, bool> inside = new System.Collections.Concurrent.ConcurrentDictionary<IntPtr, bool>();
        /// <summary>Whether they have pressed, scrolled or typed in this window since the job began.</summary>
        public static bool In(IntPtr window) { return inside.ContainsKey(window); }
        public static void Out() { inside.Clear(); }
        static readonly uint me9 = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        static bool Ours(IntPtr window) { uint pid; Native.GetWindowThreadProcessId(window, out pid); return pid == me9; }
        static void Noted(bool strike) { long now = Clock.Ms; if (now - Interlocked.Read(ref last) > 5000) { Interlocked.Exchange(ref spell, now); Volatile.Write(ref strikes, 0); } Interlocked.Exchange(ref last, now); Interlocked.Increment(ref Touched); if (strike) { Interlocked.Increment(ref strikes); Interlocked.Exchange(ref struck, now); } }

        // A program that looks up what has been marked sends Ctrl+C by itself as soon as somebody has drawn the mouse over something. Down and up again within a few milliseconds: no finger does that, and nobody has to be waited for.
        static long chord8 = -100000; static int chords8, cleared8; static bool Holds8(uint vk) { return vk >= 0x10 && vk <= 0x12 || vk >= 0xA0 && vk <= 0xA5 || vk == 0x5B || vk == 0x5C; }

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
                if (k.extra != Native.Mine && (m == 0x101 || m == 0x105) && Holds8(k.vk) && Clock.Ms - chord8 < 14) Volatile.Write(ref cleared8, Volatile.Read(ref chords8));
                if (k.extra != Native.Mine && (m == 0x100 || m == 0x104))
                {
                    long now = Clock.Ms; bool strike = !Ours(Native.GetForegroundWindow()), holds = Holds8(k.vk); if (strike && !holds && (k.flags & 0x10) == 0) inside[Native.GetAncestor(Native.GetForegroundWindow(), 2)] = true; if ((k.flags & 0x10) != 0 && (holds || now - chord8 < 14)) { if (holds && now - chord8 >= 14) chord8 = now; int one = Interlocked.Increment(ref chords8); ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(16); if (Volatile.Read(ref cleared8) < one) Noted(strike); }); } else Noted(strike);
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
                    if (moved) { rest = m.pt; int what = w.ToInt32(); IntPtr on = what == 0x201 || what == 0x204 || what == 0x207 || what == 0x20A ? Native.GetAncestor(Native.WindowFromPoint(m.pt), 2) : IntPtr.Zero; bool struck1 = on != IntPtr.Zero && !Ours(on); if (struck1) inside[on] = true; Noted(struck1); }
                }
                else rest = m.pt;
            }
            return Native.CallNextHookEx(b, code, w, l);
        }
    }
}
