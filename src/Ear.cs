using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Yanzi
{
    /// <summary>Records one spoken sentence and stops by itself when the person falls silent.</summary>
    static class Ear
    {
        const int Rate = 16000, Bytes = 3200;       // 100 ms of 16-bit sound at a time
        [StructLayout(LayoutKind.Sequential)] struct FORMAT { public short tag, channels; public int rate, bytes; public short align, bits, extra; }
        [StructLayout(LayoutKind.Sequential)] struct HEADER { public IntPtr data; public int length, recorded; public IntPtr user; public int flags, loops; public IntPtr next, reserved; }
        [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, int device, ref FORMAT f, IntPtr callback, IntPtr instance, int flags);
        [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr header, int size);
        [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr header, int size);
        [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr header, int size);
        [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);

        /// <summary>A WAV file in memory, or null when nothing was said or there is no microphone.</summary>
        public static byte[] Listen(int mostSeconds, Action<double> level, CancellationToken stop)
        {
            var f = new FORMAT { tag = 1, channels = 1, rate = Rate, bytes = Rate * 2, align = 2, bits = 16 }; IntPtr h;
            if (waveInOpen(out h, -1, ref f, IntPtr.Zero, IntPtr.Zero, 0) != 0) return null;
            int size = Marshal.SizeOf(typeof(HEADER)); var heads = new IntPtr[6]; var data = new IntPtr[6]; var all = new List<byte[]>();
            try
            {
                for (int i = 0; i < heads.Length; i++) { data[i] = Marshal.AllocHGlobal(Bytes); heads[i] = Marshal.AllocHGlobal(size); Marshal.StructureToPtr(new HEADER { data = data[i], length = Bytes }, heads[i], false); waveInPrepareHeader(h, heads[i], size); waveInAddBuffer(h, heads[i], size); }
                waveInStart(h); long t = Clock.Ms, said = 0; double floor = 200; int k = 0, loud = 0;
                while (Clock.Ms - t < mostSeconds * 1000 && !stop.IsCancellationRequested)
                {
                    var head = (HEADER)Marshal.PtrToStructure(heads[k], typeof(HEADER)); if ((head.flags & 1) == 0) { Thread.Sleep(10); continue; }
                    var chunk = new byte[head.recorded]; Marshal.Copy(data[k], chunk, 0, chunk.Length); all.Add(chunk); double sum = 0; for (int i = 0; i + 1 < chunk.Length; i += 2) { double v = BitConverter.ToInt16(chunk, i); sum += v * v; }
                    double rms = chunk.Length == 0 ? 0 : Math.Sqrt(sum / (chunk.Length / 2)); if (level != null) level(Math.Min(1, rms / 4000)); bool voice = rms > Math.Max(260, floor * 2.6); if (!voice) floor = floor * 0.9 + rms * 0.1;
                    if (voice) { loud++; said = Clock.Ms; } waveInAddBuffer(h, heads[k], size); k = (k + 1) % heads.Length;
                    if (loud >= 3 && Clock.Ms - said > 900) break;
                    if (loud < 3 && Clock.Ms - t > 6000) break;
                }
                return loud >= 3 ? Wav(all) : null;
            }
            finally
            {
                waveInReset(h); for (int i = 0; i < heads.Length; i++) if (heads[i] != IntPtr.Zero) { waveInUnprepareHeader(h, heads[i], size); Marshal.FreeHGlobal(heads[i]); Marshal.FreeHGlobal(data[i]); }
                waveInClose(h);
            }
        }

        static byte[] Wav(List<byte[]> parts)
        {
            int n = 0; foreach (var p in parts) n += p.Length;
            using (var m = new MemoryStream()) using (var w = new BinaryWriter(m))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n);
                foreach (var p in parts) w.Write(p); w.Flush(); return m.ToArray();
            }
        }
    }
}
