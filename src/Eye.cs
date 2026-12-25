using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Yanzi
{
    sealed class Frame
    {
        public int W, H;
        public int[] Px;        // 0x00RRGGBB
        public long At;
        public int Moved;       // cells that differ from the frame before
        public Point Cursor;    // in frame pixels
    }

    struct Change { public int Cells; public Rectangle Box; }

    /// <summary>Watches the screen all the time, so waiting for something to happen never needs a model.</summary>
    sealed unsafe class Eye : IDisposable
    {
        const int Cell = 16;
        const int Still = 3;    // a caret or a clock moves this little; it does not count as movement
        public int ScreenW { get; private set; } public int ScreenH { get; private set; } public int W { get; private set; } public int H { get; private set; }
        readonly int most; IntPtr screen, mem, dib, old;
        int* bits;
        // What never stops, such as an advert or a blinking icon, is not news. For each cell: in which of the last sixteen quarter seconds it moved, and whether that was most of the time.
        ushort[] past; bool[] restless; int across; long turned;
        readonly Thread thread;
        volatile Frame latest;
        volatile bool stop;
        public int GrabMs;
        long movedAt; public long MovedAt { get { return Interlocked.Read(ref movedAt); } }      // when the screen last did more than blink
        public Rectangle Hide, Cover;  // where our own bird sits, and our card while it is open, in screen pixels: painted over, so neither the model nor the waiting ever notices it

        public Eye(int width)
        {
            most = width; Fit(); latest = Grab(null);
            thread = new Thread(Watch) { IsBackground = true, Name = "eye", Priority = ThreadPriority.AboveNormal };
            thread.Start();
        }

        /// <summary>Takes the size the screen has now. Whoever connects to a cloud desktop with a window of another size changes it, also in the middle of a task.</summary>
        void Fit()
        {
            Let(); ScreenW = Native.GetSystemMetrics(0); ScreenH = Native.GetSystemMetrics(1);
            W = Math.Min(most, ScreenW); H = (int)Math.Round((double)ScreenH * W / ScreenW);
            screen = Native.GetDC(IntPtr.Zero); mem = Native.CreateCompatibleDC(screen);
            var bi = new Native.BITMAPINFO { size = 40, width = ScreenW, height = -ScreenH, planes = 1, bits = 32 };
            IntPtr p; dib = Native.CreateDIBSection(mem, ref bi, 0, out p, IntPtr.Zero, 0); bits = (int*)p;
            if (bits == null) throw new InvalidOperationException("看不到屏幕");
            old = Native.SelectObject(mem, dib); across = (W + Cell - 1) / Cell; past = new ushort[across * ((H + Cell - 1) / Cell)]; restless = new bool[past.Length];
        }

        void Watch()
        {
            for (bool lost = false; !stop; ) try
            {
                long t = Clock.Ms; if (lost || Native.GetSystemMetrics(0) != ScreenW || Native.GetSystemMetrics(1) != ScreenH) { lost = false; Thread.Sleep(150); Fit(); Interlocked.Exchange(ref movedAt, Clock.Ms); latest = Grab(null); }
                latest = Grab(latest); if (latest.Moved > 2) Interlocked.Exchange(ref movedAt, latest.At);
                GrabMs = (int)(Clock.Ms - t);
                Thread.Sleep(Math.Max(5, 50 - GrabMs));
            }
            catch (Exception) { if (stop) return; lost = true; Thread.Sleep(500); }       // the screen is gone for a moment, as when somebody connects or leaves: look again soon
        }

        Frame Grab(Frame before)
        {
            var f = new Frame { W = W, H = H, Px = new int[W * H], At = Clock.Ms };
            Native.BitBlt(mem, 0, 0, ScreenW, ScreenH, screen, 0, 0, 0x00CC0020); Native.GdiFlush();
            Native.POINT c; Native.GetCursorPos(out c); f.Cursor = new Point(c.X * W / ScreenW, c.Y * H / ScreenH);
            fixed (int* pinned = f.Px)
            {
                int* dst = pinned; int* src = bits; int sw = ScreenW, sh = ScreenH, w = W, h = H;
                Parallel.For(0, h, y =>
                {
                    int y0 = (int)((long)y * sh / h), y1 = Math.Max(y0 + 1, (int)((long)(y + 1) * sh / h)); int* line = dst + (long)y * w;
                    for (int x = 0; x < w; x++)
                    {
                        int x0 = (int)((long)x * sw / w), x1 = Math.Max(x0 + 1, (int)((long)(x + 1) * sw / w)), r = 0, g = 0, b = 0, n = 0;
                        for (int yy = y0; yy < y1; yy++) { int* row = src + (long)yy * sw; for (int xx = x0; xx < x1; xx++) { int v = row[xx]; r += (v >> 16) & 255; g += (v >> 8) & 255; b += v & 255; n++; } }
                        line[x] = ((r / n) << 16) | ((g / n) << 8) | (b / n);
                    }
                });
            }
            foreach (var own in new[] { Hide, Cover }) if (own.Width > 0 && own.X < ScreenW && own.Y < ScreenH) { int x0 = Math.Max(1, own.X * W / ScreenW - 1), x1 = Math.Min(W, own.Right * W / ScreenW + 2), y1 = Math.Min(H, own.Bottom * H / ScreenH + 2); for (int y = Math.Max(0, own.Y * H / ScreenH - 1); y < y1; y++) for (int x = x0; x < x1; x++) f.Px[y * W + x] = f.Px[y * W + x0 - 1]; }
            if (f.At - turned >= 250) { turned = f.At; for (int k = 0; k < past.Length; k++) { int n = 0; for (int v = past[k]; v != 0; v &= v - 1) n++; restless[k] = n >= 7; past[k] <<= 1; } }
            f.Moved = before == null ? 0 : Diff(before, f, restless, past).Cells;
            return f;
        }

        public Frame Latest { get { return latest; } }

        /// <summary>A frame taken after this call began.</summary>
        public Frame Now()
        {
            long t = Clock.Ms; Frame f;
            while ((f = latest).At < t) Thread.Sleep(4);
            return f;
        }

        public static Change Diff(Frame a, Frame b) { return Diff(a, b, null, null); }
        /// <summary>The same, leaving out what never stops moving.</summary>
        Change News(Frame a, Frame b) { return Diff(a, b, restless, null); }

        static Change Diff(Frame a, Frame b, bool[] ignore, ushort[] learn)
        {
            if (a.W != b.W || a.H != b.H) return new Change { Cells = 9999, Box = new Rectangle(0, 0, b.W, b.H) };
            int across = (b.W + Cell - 1) / Cell; int w = b.W, h = b.H, x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1, cells = 0;
            fixed (int* pa = a.Px, pb = b.Px)
                for (int cy = 0; cy < h; cy += Cell)
                    for (int cx = 0; cx < w; cx += Cell)
                    {
                        int hits = 0, ey = Math.Min(h, cy + Cell), ex = Math.Min(w, cx + Cell);
                        for (int y = cy; y < ey && hits < 2; y += 2)
                        {
                            int* ra = pa + y * w; int* rb = pb + y * w;
                            for (int x = cx; x < ex; x += 2) if (ra[x] != rb[x] && Far(ra[x], rb[x]) > 48) hits++;
                        }
                        if (hits < 2) continue;
                        int k = cy / Cell * across + cx / Cell; if (learn != null) learn[k] |= 1; if (ignore != null && ignore[k]) continue;
                        cells++; if (cx < x0) x0 = cx; if (cy < y0) y0 = cy; if (ex > x1) x1 = ex; if (ey > y1) y1 = ey;
                    }
            return new Change { Cells = cells, Box = cells == 0 ? Rectangle.Empty : Rectangle.FromLTRB(x0, y0, x1, y1) };
        }

        /// <summary>How many pixels of a part of the screen differ between two frames.</summary>
        public int Changed(Frame a, Frame b, Rectangle real)
        {
            if (a.W != b.W || a.H != b.H) return 9999; int W = b.W, H = b.H, x0 = Math.Max(0, real.X * W / ScreenW), x1 = Math.Min(W, real.Right * W / ScreenW), y0 = Math.Max(0, real.Y * H / ScreenH), y1 = Math.Min(H, real.Bottom * H / ScreenH), n = 0;
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) if (Far(a.Px[y * W + x], b.Px[y * W + x]) > 60) n++; return n;
        }

        static int Far(int p, int q) { return Math.Abs(((p >> 16) & 255) - ((q >> 16) & 255)) + Math.Abs(((p >> 8) & 255) - ((q >> 8) & 255)) + Math.Abs((p & 255) - (q & 255)); }

        /// <summary>Whether the spot still looks as it did, so a click planned on an older picture lands on what was meant.</summary>
        public static bool Same(Frame a, Frame b, Point at, int rx, int ry)
        {
            if (a.W != b.W || a.H != b.H) return false;
            int x0 = Math.Max(0, at.X - rx), x1 = Math.Min(b.W, at.X + rx), y0 = Math.Max(0, at.Y - ry), y1 = Math.Min(b.H, at.Y + ry), n = 0, far = 0;
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) { n++; if (Far(a.Px[y * a.W + x], b.Px[y * b.W + x]) > 90) far++; }
            return n == 0 || far * 100 < n * 22;
        }

        /// <summary>Waits until the screen has reacted and come to rest. first: how long to wait for any reaction; quiet: rest needed after it.</summary>
        /// <summary>How much there is to see in a part of the screen, apart from the places that are known: letters and lines make sharp edges, an empty page with a turning wheel makes hardly any.</summary>
        public int Ink(Frame f, Rectangle real, IEnumerable<Rectangle> known)
        {
            int W = f.W, H = f.H, n = 0; var skip = new bool[W * H]; Func<Rectangle, Rectangle> small = r => Rectangle.FromLTRB(Math.Max(0, r.X * W / ScreenW), Math.Max(0, r.Y * H / ScreenH), Math.Min(W, r.Right * W / ScreenW + 1), Math.Min(H, r.Bottom * H / ScreenH + 1));
            foreach (var r in known) { var s = small(r); for (int y = s.Top; y < s.Bottom; y++) for (int x = s.Left; x < s.Right; x++) skip[y * W + x] = true; }
            var a = small(real); for (int y = a.Top; y < a.Bottom; y++) for (int x = a.Left; x < a.Right - 1; x++) if (!skip[y * W + x] && Far(f.Px[y * W + x], f.Px[y * W + x + 1]) > 120) n++; return n;
        }

        public Change Settle(Frame before, int first, int quiet, int max)
        {
            long t0 = Clock.Ms, move = 0, seen = before.At;
            while (true)
            {
                var f = latest; long now = Clock.Ms;
                if (f.At > seen)
                {
                    seen = f.At;
                    if (f.Moved > Still) move = f.At;
                    else if (move == 0 && f.At > t0 && News(before, f).Cells > 0) move = f.At;
                }
                if (now - t0 >= max || (move != 0 && now - move >= quiet) || (move == 0 && now - t0 >= first)) break;
                Thread.Sleep(8);
            }
            return News(before, latest);
        }

        /// <summary>The frame without what is the person's own business: their windows turn grey, whatever lies on top of them stays.</summary>
        public Frame Veil(Frame f, List<KeyValuePair<Rectangle, bool>> curtains)
        {
            if (!curtains.Any(c => c.Value)) return f; var hide = new bool[f.Px.Length]; int W = f.W, H = f.H;
            foreach (var c in curtains)
            {
                int x0 = Math.Max(0, c.Key.X * W / ScreenW), x1 = Math.Min(W, c.Key.Right * W / ScreenW), y0 = Math.Max(0, c.Key.Y * H / ScreenH), y1 = Math.Min(H, c.Key.Bottom * H / ScreenH);
                for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) hide[y * W + x] = c.Value;
            }
            var o = new Frame { W = f.W, H = f.H, At = f.At, Cursor = f.Cursor, Moved = f.Moved, Px = (int[])f.Px.Clone() }; for (int i = 0; i < hide.Length; i++) if (hide[i]) o.Px[i] = 0xDADADA; return o;
        }

        /// <summary>Part of the screen as large as it really is, or twice that when it is small: the whole screen shrunk to one picture blurs little things. What is the person's own is grey here too.</summary>
        public byte[] Close(Rectangle area, List<KeyValuePair<Rectangle, bool>> curtains, int most)
        {
            using (var b = new Bitmap(area.Width, area.Height, PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(b))
                using (var hidden = new Region(Rectangle.Empty))
                {
                    g.CopyFromScreen(area.Location, Point.Empty, area.Size); foreach (var c in curtains) if (c.Value) hidden.Union(c.Key); else hidden.Exclude(c.Key); if (Hide.Width > 0) hidden.Union(Hide); if (Cover.Width > 0) hidden.Union(Cover);
                    hidden.Translate(-area.X, -area.Y); g.FillRegion(Brushes.Gainsboro, hidden);
                }
                double by = Math.Min(2, (double)most / Math.Max(area.Width, area.Height)); if (Math.Abs(by - 1) < 0.05) return Encode(b, 78);
                using (var o = new Bitmap(Math.Max(1, (int)(area.Width * by)), Math.Max(1, (int)(area.Height * by)), PixelFormat.Format24bppRgb))
                { using (var g = Graphics.FromImage(o)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, 0, 0, o.Width, o.Height); } return Encode(o, 78); }
            }
        }

        public static byte[] Jpeg(Frame f, int width, long quality, bool cursor)
        {
            using (var full = new Bitmap(f.W, f.H, PixelFormat.Format32bppRgb))
            {
                var d = full.LockBits(new Rectangle(0, 0, f.W, f.H), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                for (int y = 0; y < f.H; y++) Marshal.Copy(f.Px, y * f.W, d.Scan0 + y * d.Stride, f.W);
                full.UnlockBits(d);
                if (cursor)
                    using (var g = Graphics.FromImage(full))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias; int x = f.Cursor.X, y = f.Cursor.Y;
                        var arrow = new[] { new Point(x, y), new Point(x, y + 15), new Point(x + 4, y + 11), new Point(x + 7, y + 17), new Point(x + 9, y + 16), new Point(x + 6, y + 10), new Point(x + 11, y + 10) };
                        g.FillPolygon(Brushes.White, arrow); g.DrawPolygon(Pens.Black, arrow);
                    }
                if (width >= f.W) return Encode(full, quality);
                using (var small = new Bitmap(width, f.H * width / f.W, PixelFormat.Format24bppRgb))
                {
                    using (var g = Graphics.FromImage(small)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(full, 0, 0, small.Width, small.Height); }
                    return Encode(small, quality);
                }
            }
        }

        internal static byte[] Encode(Bitmap b, long quality)
        {
            using (var ms = new MemoryStream())
            using (var p = new EncoderParameters(1))
            {
                p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                foreach (var c in ImageCodecInfo.GetImageEncoders()) if (c.FormatID == ImageFormat.Jpeg.Guid) { b.Save(ms, c, p); break; }
                return ms.ToArray();
            }
        }

        public void Dispose()
        {
            stop = true; if (thread.Join(1500)) Let();
        }

        void Let() { if (mem == IntPtr.Zero) return; Native.SelectObject(mem, old); Native.DeleteObject(dib); Native.DeleteDC(mem); Native.ReleaseDC(IntPtr.Zero, screen); mem = IntPtr.Zero; bits = null; }
    }
}
