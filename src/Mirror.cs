using System;
using System.Runtime.InteropServices;

namespace Yanzi
{
    /// <summary>
    /// The screen the way Windows puts it together. Windows says by itself when something on it is different, and hands the picture over in two or three thousandths of a second.
    /// Copying the whole screen takes forty, every time, whether anything has changed or not. Where a computer cannot do this, the old way is used.
    /// </summary>
    sealed unsafe class Mirror : IDisposable
    {
        [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int kind, IntPtr software, uint flags, IntPtr levels, uint count, uint sdk, out IntPtr device, out int level, out IntPtr context);
        [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid iid, out IntPtr factory);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Query(IntPtr o, ref Guid iid, out IntPtr r);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint Release(IntPtr o);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Nth(IntPtr o, uint i, out IntPtr r);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Describe(IntPtr o, byte* to);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Duplicate(IntPtr o, IntPtr device, out IntPtr twin);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Acquire(IntPtr o, uint ms, byte* info, out IntPtr picture);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Free(IntPtr o);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Texture(IntPtr o, uint* what, IntPtr with, out IntPtr t);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Map(IntPtr o, IntPtr t, uint part, int kind, uint flags, long* to);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Unmap(IntPtr o, IntPtr t, uint part);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void Copy(IntPtr o, IntPtr to, IntPtr from);
        static T Of<T>(IntPtr o, int i) where T : class { return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), i * IntPtr.Size), typeof(T)) as T; }
        static void Drop(ref IntPtr o) { if (o != IntPtr.Zero) Of<Release>(o, 2)(o); o = IntPtr.Zero; }

        static readonly Guid factory1 = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"), output1 = new Guid("00cddea8-939b-4b83-a340-a685226666cc"), texture2 = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
        IntPtr device, context, twin, paper; Acquire acquire; Free free; Map map; Unmap unmap; Copy copy;
        public delegate void Take(byte* data, int pitch);

        /// <summary>The main screen, or null when it cannot be had this way.</summary>
        public static Mirror Of(int w, int h)
        {
            var m = new Mirror(); IntPtr factory = IntPtr.Zero; try { if (m.Find(w, h, ref factory)) return m; } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } finally { Drop(ref factory); } m.Dispose(); return null;
        }

        bool Find(int w, int h, ref IntPtr factory)
        {
            Guid g = factory1; if (CreateDXGIFactory1(ref g, out factory) != 0) return false;
            for (uint a = 0; a < 8; a++)
            {
                IntPtr card; if (Of<Nth>(factory, 12)(factory, a, out card) != 0) return false;
                try
                {
                    for (uint o = 0; o < 8; o++)
                    {
                        IntPtr plug; if (Of<Nth>(card, 7)(card, o, out plug) != 0) break; IntPtr plug1 = IntPtr.Zero;
                        try
                        {
                            var said = new byte[200]; int x, y, r, b, on, turned; fixed (byte* p = said) { if (Of<Describe>(plug, 7)(plug, p) != 0) continue; int* i = (int*)(p + 64); x = i[0]; y = i[1]; r = i[2]; b = i[3]; on = i[4]; turned = i[5]; }
                            if (on == 0 || x != 0 || y != 0 || r != w || b != h || turned > 1) continue;       // only the main one, and only when it stands upright
                            int level; g = output1; if (D3D11CreateDevice(card, 0, IntPtr.Zero, 0, IntPtr.Zero, 0, 7, out device, out level, out context) != 0 || Of<Query>(plug, 0)(plug, ref g, out plug1) != 0 || Of<Duplicate>(plug1, 22)(plug1, device, out twin) != 0) return false;
                            uint* form = stackalloc uint[11]; var mode = new byte[64]; fixed (byte* p = mode) { Of<Describe>(twin, 7)(twin, p); uint* u = (uint*)p; if (u[0] != w || u[1] != h || u[4] != 87) return false; }       // 87: eight bits each of blue, green and red
                            form[0] = (uint)w; form[1] = (uint)h; form[2] = 1; form[3] = 1; form[4] = 87; form[5] = 1; form[6] = 0; form[7] = 3; form[8] = 0; form[9] = 0x20000; form[10] = 0; if (Of<Texture>(device, 5)(device, form, IntPtr.Zero, out paper) != 0) return false;
                            acquire = Of<Acquire>(twin, 8); free = Of<Free>(twin, 14); map = Of<Map>(context, 14); unmap = Of<Unmap>(context, 15); copy = Of<Copy>(context, 47); return true;
                        }
                        finally { Drop(ref plug1); Drop(ref plug); }
                    }
                }
                finally { Drop(ref card); }
            }
            return false;
        }

        /// <summary>Waits until the screen is different, but no longer than ms. 1: it is, and take has had the picture. 0: it still looks the same. -1: it cannot be had any more, as when somebody else signs in or the size changes.</summary>
        public int Next(int ms, Take take)
        {
            byte* info = stackalloc byte[64]; IntPtr picture; int r = acquire(twin, (uint)ms, info, out picture); if (r == unchecked((int)0x887A0027)) return 0; if (r != 0) return -1;
            IntPtr t = IntPtr.Zero; try
            {
                if (*(long*)info == 0) return 0;       // only the pointer has moved
                Guid g = texture2; if (Of<Query>(picture, 0)(picture, ref g, out t) != 0) return -1; copy(context, paper, t); long* to = stackalloc long[2]; if (map(context, paper, 0, 1, 0, to) != 0) return -1;
                try { take((byte*)to[0], (int)(to[1] & 0xffffffff)); } finally { unmap(context, paper, 0); } return 1;
            }
            finally { Drop(ref t); Drop(ref picture); free(twin); }
        }

        public void Dispose() { Drop(ref paper); Drop(ref twin); Drop(ref context); Drop(ref device); }
    }
}
