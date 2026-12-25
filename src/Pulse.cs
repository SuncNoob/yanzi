using System;
using System.Threading;
using System.Windows.Forms;

namespace Yanzi
{
    /// <summary>
    /// Windows says by itself when a window comes or goes, when something gets the keyboard, another name or another value, and our own eye says when the picture moves.
    /// Whoever waits for something is woken at that very moment, instead of looking again every tenth of a second and finding out late.
    /// </summary>
    static class Pulse
    {
        static readonly object gate = new object(); static long beats, near = -100000; static Native.WinEventProc heard; static int begun, fine;
        [ThreadStatic] static long known;       // how much of it this thread has already taken into account

        /// <summary>When Windows last said that something is different in the program in front, or that another window is in front.</summary>
        public static long Near { get { return begun == 0 ? Clock.Ms : Interlocked.Read(ref near); } }

        public static void Begin()
        {
            if (Interlocked.Exchange(ref begun, 1) == 1) return;
            var t = new Thread(delegate()
            {
                heard = Heard; foreach (var r in new[] { new uint[] { 0x0003, 0x0007 }, new uint[] { 0x0010, 0x0017 }, new uint[] { 0x8000, 0x800A }, new uint[] { 0x800C, 0x800E } }) Native.SetWinEventHook(r[0], r[1], IntPtr.Zero, heard, 0, 0, 2);       // not from ourselves. 800B is left out: it comes with every step of the pointer
                Application.Run();
            });
            t.IsBackground = true; t.Name = "pulse"; t.Priority = ThreadPriority.AboveNormal; t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        static void Heard(IntPtr hook, uint what, IntPtr window, int thing, int child, uint thread, uint at)
        {
            if (thing == -8 || thing == -9) return; uint one, two; Native.GetWindowThreadProcessId(window, out one); Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out two); if (what == 3 || one == two) Interlocked.Exchange(ref near, Clock.Ms); Beat();       // the caret and the pointer are no news
        }

        public static void Beat() { lock (gate) { beats++; Monitor.PulseAll(gate); } }

        /// <summary>Waits until something happens, but no longer than ms. least: a program that is busy gets no further when it is asked without a pause, so there is always a little one.</summary>
        public static void For(int ms, int least = 6)
        {
            long t = Clock.Ms; lock (gate) { if (beats == known) Monitor.Wait(gate, ms); known = beats; } int more = least - (int)(Clock.Ms - t); if (more > 0) Thread.Sleep(more); Meter.Add('s', t, Clock.Ms);
        }

        /// <summary>
        /// Without this a pause of three thousandths of a second lasts fifteen: that is how coarse the clock of Windows is as long as nobody asks for more. While something is being done it runs finely, afterwards it is let go, because it costs power.
        /// </summary>
        public static void Fine(bool on)
        {
            if (on) { if (Interlocked.Increment(ref fine) != 1) return; Native.timeBeginPeriod(1); var s = new Native.POWERTHROTTLING { version = 1, control = 4, state = 0 }; Native.SetProcessInformation(Native.GetCurrentProcess(), 4, ref s, 12); }       // Windows 11 stops keeping its word when none of our windows can be seen, unless it is told not to
            else if (Interlocked.Decrement(ref fine) == 0) Native.timeEndPeriod(1);
        }
    }
}
