using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Windows.Data.Pdf;
using Windows.Foundation;
using Windows.Storage.Streams;

namespace Yanzi
{
    /// <summary>Pages of a PDF file the way they look, drawn by the part of Windows that shows such files: letters, scans, stamps, everything in its place.</summary>
    static class Leaf
    {
        static T Wait<T>(IAsyncOperation<T> o) { long till = Clock.Ms + 20000; while (o.Status == AsyncStatus.Started) { if (Clock.Ms > till) { o.Cancel(); throw new TimeoutException(); } Thread.Sleep(2); } if (o.Status == AsyncStatus.Error) throw o.ErrorCode; if (o.Status == AsyncStatus.Canceled) throw new OperationCanceledException(); return o.GetResults(); }
        static void Wait(IAsyncAction o) { long till = Clock.Ms + 20000; while (o.Status == AsyncStatus.Started) { if (Clock.Ms > till) { o.Cancel(); throw new TimeoutException(); } Thread.Sleep(2); } if (o.Status == AsyncStatus.Error) throw o.ErrorCode; }

        /// <summary>Hands over some pages, counted from 1, so many dots wide. False when Windows cannot show the file.</summary>
        public static bool Each(byte[] file, Func<int, IEnumerable<int>> which, int wide, Action<int, Bitmap> page)
        {
            try
            {
                using (var s = new InMemoryRandomAccessStream())
                {
                    using (var w = new DataWriter(s)) { w.WriteBytes(file); Wait(w.StoreAsync()); w.DetachStream(); } var d = Wait(PdfDocument.LoadFromStreamAsync(s)); foreach (int n in which((int)d.PageCount)) if (n >= 1 && n <= d.PageCount) using (var p = d.GetPage((uint)n - 1)) using (var o = new InMemoryRandomAccessStream())
                    {
                        Wait(p.RenderToStreamAsync(o, new PdfPageRenderOptions { DestinationWidth = (uint)wide })); var b = new byte[o.Size]; using (var r = new DataReader(o.GetInputStreamAt(0))) { Wait(r.LoadAsync((uint)o.Size)); r.ReadBytes(b); } using (var i = new Bitmap(new MemoryStream(b))) page(n, i);
                    }
                } return true;
            }
            catch (COMException) { return false; } catch (ArgumentException) { return false; } catch (UnauthorizedAccessException) { return false; } catch (TypeLoadException) { return false; } catch (FileNotFoundException) { return false; } catch (TimeoutException) { return false; } catch (InvalidCastException) { return false; } catch (ExternalException) { return false; }
        }

        /// <summary>The first pages as JPEG, for eyes. Null when Windows cannot show the file.</summary>
        public static List<byte[]> Shown(byte[] file, int most) { var o = new List<byte[]>(); return Each(file, n => Enumerable.Range(1, Math.Min(n, most)), 1500, (n, b) => o.Add(Eye.Encode(b, 85))) && o.Count > 0 ? o : null; }

        /// <summary>The pages with nothing on them. A page number alone is nothing; one line of words is something. Null when that cannot be seen here.</summary>
        public static List<int> Bare(byte[] file) { var o = new List<int>(); return Each(file, n => Enumerable.Range(1, n), 600, (n, b) => { if (Ink(b) <= 70) o.Add(n); }) ? o : null; }

        /// <summary>How many dots differ from the paper, whatever its colour. The outer rim does not count: a scan has shadows and punched holes there.</summary>
        internal static int Ink(Bitmap from)
        {
            using (var b = from.Clone(new Rectangle(0, 0, from.Width, from.Height), PixelFormat.Format24bppRgb))
            {
                int w = b.Width, h = b.Height; var at = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, b.PixelFormat); var d = new byte[at.Stride * h]; Marshal.Copy(at.Scan0, d, 0, d.Length); int row = at.Stride; b.UnlockBits(at); var paper = new int[3]; int x0 = w * 8 / 100, y0 = h * 4 / 100; for (int c = 0; c < 3; c++) { var many = new int[256]; for (int y = y0; y < h - y0; y += 2) for (int x = x0; x < w - x0; x += 2) many[d[y * row + x * 3 + c]]++; paper[c] = Array.IndexOf(many, many.Max()); }
                int ink = 0; for (int y = y0; y < h - y0; y++) for (int x = x0; x < w - x0; x++) { int i = y * row + x * 3; if (Math.Abs(d[i] - paper[0]) > 48 || Math.Abs(d[i + 1] - paper[1]) > 48 || Math.Abs(d[i + 2] - paper[2]) > 48) ink++; } return ink;
            }
        }
    }
}
