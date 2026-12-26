using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Yanzi
{
    /// <summary>One thing drawn on the picture: how, around what, and what is written beside it.</summary>
    sealed class Sign { public string Kind = "圈", Text = ""; public Rectangle Box; public int Number; public string Asked = ""; }

    /// <summary>
    /// The bird's pen. It draws rings, arrows, lines and a few words over whatever is on the screen; the mouse goes right through. Each sign knows what it was drawn around: when that is scrolled away, covered or changed, the sign goes as well, so that nothing ever points at the wrong thing.
    /// The same pen writes into picture files.
    /// </summary>
    static class Chalk
    {
        static readonly Color ink = Layer.Ink, red = Layer.Red;
        sealed class Sheet : Layer
        {
            public Sheet() { AccessibleName = "燕子的标注"; } protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x20; return c; } }       // 0x20: the mouse goes through
            public new void Put(Bitmap b, int x, int y) { base.Put(b, x, y); OnTop(); }
        }
        sealed class Held { public Sign Sign; public int[] Look; public int Off; }
        static readonly object door = new object(); static Sheet sheet; static System.Windows.Forms.Timer watch; static List<Held> held = new List<Held>(); static IntPtr on; static Rectangle where; static Rectangle[] kept = new Rectangle[0]; static bool loose; static volatile bool any;
        public static bool Any { get { return any; } }

        static bool Up()
        {
            lock (door)
            {
                if (sheet != null) return true; var up = new ManualResetEvent(false); var t = new Thread(delegate() { using (var s = new Sheet()) { s.Shown += delegate { s.Hide(); up.Set(); }; sheet = s; watch = new System.Windows.Forms.Timer { Interval = 180 }; watch.Tick += delegate { Look(); }; Application.Run(s); } });
                t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start(); if (!up.WaitOne(3000)) { sheet = null; return false; } return true;
            }
        }

        /// <summary>Draws all of it, in place of whatever was drawn before. avoid: where no words may go. still: it stays although the picture under it changes, as in a game.</summary>
        public static void Show(IList<Sign> signs, IEnumerable<Rectangle> avoid = null, bool still = false)
        {
            if (signs == null || signs.Count == 0) { Clear(); return; } if (!Up()) return; var all = signs.ToList(); var no = avoid == null ? new Rectangle[0] : avoid.ToArray(); any = true;
            sheet.Invoke((Action)(() =>
            {
                watch.Stop(); held = all.Select(s => new Held { Sign = s }).ToList(); kept = no; loose = still; on = Front(); where = Windows.Describe(on).Box; if (!sheet.Visible) { if (!still) foreach (var h in held) h.Look = Print(h.Sign.Box); } else if (!still) { sheet.Hide(); Thread.Sleep(30); foreach (var h in held) h.Look = Print(h.Sign.Box); }
                sheet.Show(); for (int n = 1; n <= 4; n++) { Paint(still ? 1 : n / 4f); if (still) break; Thread.Sleep(8); } if (!still) foreach (var h in held) h.Look = Print(h.Sign.Box) ?? h.Look; watch.Start();
            }));
        }
        public static void Clear() { if (!any || sheet == null) return; any = false; try { sheet.BeginInvoke((Action)(() => { watch.Stop(); held.Clear(); sheet.Hide(); })); } catch (InvalidOperationException) { } }

        static IntPtr Front() { return Native.GetAncestor(Native.GetForegroundWindow(), 3); }
        static readonly uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        /// <summary>The middle of what a sign stands around, small: enough to tell whether it is still the same.</summary>
        static int[] Print(Rectangle r)
        {
            r.Inflate(-Math.Min(4, r.Width / 5), -Math.Min(3, r.Height / 5)); if (r.Width > 160) r = new Rectangle(r.X + (r.Width - 160) / 2, r.Y, 160, r.Height); if (r.Height > 60) r = new Rectangle(r.X, r.Y + (r.Height - 60) / 2, r.Width, 60); r.Intersect(Screen.PrimaryScreen.Bounds); if (r.Width < 3 || r.Height < 3) return null; var s = Shot.Of(r); return s == null ? null : s.Px;
        }
        static bool Same(int[] a, int[] b) { if (a == null || b == null || a.Length != b.Length) return true; int off = 0; for (int n = 0; n < a.Length; n++) { int p = a[n], q = b[n]; if (Math.Abs((p >> 16 & 255) - (q >> 16 & 255)) + Math.Abs((p >> 8 & 255) - (q >> 8 & 255)) + Math.Abs((p & 255) - (q & 255)) > 96) off++; } return off < Math.Max(6, a.Length / 14); }

        static void Look()
        {
            if (held.Count == 0) return; if (loose) return; var f = Front(); uint pid; Native.GetWindowThreadProcessId(f, out pid); if (pid == me) return; if (f != on || Windows.Describe(f).Box != where) { Clear(); return; }       // another window is in front, or this one has been moved
            bool gone = false; foreach (var h in held.ToList()) { if (Same(h.Look, Print(h.Sign.Box))) { h.Off = 0; continue; } if (++h.Off >= 2) { held.Remove(h); gone = true; } } if (!gone) return; if (held.Count == 0) Clear(); else Paint(1);
        }

        static void Paint(float part)
        {
            var s = Screen.PrimaryScreen.Bounds; using (var b = new Bitmap(s.Width, s.Height, PixelFormat.Format32bppPArgb)) { using (var g = Graphics.FromImage(b)) Draw(g, held.Select(h => h.Sign).ToList(), new Rectangle(Point.Empty, s.Size), Layer.Scale(sheet), kept, part); sheet.Put(b, s.X, s.Y); }
        }

        // ---- the pen itself ----
        /// <summary>k: how large a stroke is. part: how much of the strokes has been drawn yet, 0 to 1.</summary>
        internal static void Draw(Graphics g, IList<Sign> signs, Rectangle ground, float k, IEnumerable<Rectangle> avoid, float part)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; var taken = new List<Rectangle>(avoid ?? new Rectangle[0]); foreach (var s in signs) taken.Add(s.Box); var words = new List<Rectangle>(); float pen1 = 2.6f * k;
            foreach (var s in signs)
            {
                var r = s.Box; Rectangle edge = r; using (var halo = new Pen(Color.FromArgb(170, 255, 255, 255), pen1 + 2.6f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) using (var pen = new Pen(red, pen1) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) foreach (var p in new[] { halo, pen })
                        switch (s.Kind)
                        {
                            case "圈": { float ax = r.Width * 0.12f + 9 * k, ay = r.Height * 0.16f + 7 * k; var e = RectangleF.FromLTRB(r.X - ax, r.Y - ay, r.Right + ax, r.Bottom + ay); g.DrawArc(p, e.X, e.Y, e.Width, e.Height, -70, 360 * part); edge = Rectangle.Round(e); break; }
                            case "框": { var e = r; e.Inflate((int)(5 * k), (int)(5 * k)); using (var q = Layer.Round(e.X, e.Y, e.Width, e.Height, 6 * k)) g.DrawPath(p, q); edge = e; break; }
                            case "线": { float y = r.Bottom + 2 * k; g.DrawLine(p, r.X, y, r.X + r.Width * part, y); edge = Rectangle.FromLTRB(r.X, r.Y, r.Right, (int)(y + 2 * k)); break; }
                            case "点": { var e = r; e.Inflate((int)(3 * k), (int)(3 * k)); g.DrawEllipse(p, e); edge = e; break; }
                        }
                if (s.Kind == "号") { edge.Inflate((int)(3 * k), (int)(3 * k)); }
                string t = s.Text; Rectangle card = Rectangle.Empty; if (t.Length > 0 && part > 0.55f || s.Kind == "箭头")
                {
                    using (var font = new Font("Microsoft YaHei UI", 13.5f * k, FontStyle.Regular, GraphicsUnit.Pixel))
                    {
                        float room = 230 * k; float step = 21 * k; var size = t.Length == 0 ? new SizeF(1, 1) : Flow.Lay(g, false, t, font, ink, 0, 0, room, step); int w = (int)(size.Width + 20 * k), h = (int)(size.Height + 11 * k); if (t.Length == 0) { w = (int)(30 * k); h = (int)(8 * k); } card = Beside(edge, w, h, ground, taken, words, k, s.Kind == "箭头" ? 46 * k : 13 * k); words.Add(card); var a = Rim(card, edge); var z = Rim(edge, card);
                        if (s.Kind == "箭头") { var end = new PointF(a.X + (z.X - a.X) * part, a.Y + (z.Y - a.Y) * part); foreach (var c in new[] { Color.FromArgb(170, 255, 255, 255), red }) using (var p = new Pen(c, c == red ? pen1 : pen1 + 2.6f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) { g.DrawLine(p, a, end); double u = Math.Atan2(end.Y - a.Y, end.X - a.X); float l = 11 * k; g.DrawLines(p, new[] { new PointF(end.X - (float)Math.Cos(u - 0.5) * l, end.Y - (float)Math.Sin(u - 0.5) * l), end, new PointF(end.X - (float)Math.Cos(u + 0.5) * l, end.Y - (float)Math.Sin(u + 0.5) * l) }); } }
                        else if (Math.Abs(a.X - z.X) + Math.Abs(a.Y - z.Y) > 6 * k) using (var p = new Pen(ink, 1.15f * k)) g.DrawLine(p, a, z);
                        if (t.Length > 0) { using (var q = Layer.Round(card.X, card.Y, card.Width, card.Height, Math.Min(9 * k, card.Height / 2f))) { g.FillPath(Brushes.White, q); using (var p = new Pen(ink, 1.15f * k)) g.DrawPath(p, q); } Flow.Lay(g, true, t, font, ink, card.X + 10 * k, card.Y + 5.5f * k, room, step); }
                    }
                }
                if (s.Number > 0 && part > 0.4f) { float d = 22 * k, x = edge.X - d * 0.62f, y = edge.Y - d * 0.62f; if (x < ground.X) x = ground.X + 1; if (y < ground.Y) y = ground.Y + 1; using (var f = new SolidBrush(red)) g.FillEllipse(f, x, y, d, d); using (var w = new Pen(Color.White, 1.6f * k)) g.DrawEllipse(w, x, y, d, d); using (var font = new Font("Microsoft YaHei UI", 12.5f * k, FontStyle.Bold, GraphicsUnit.Pixel)) { string n = s.Number.ToString(); var z = g.MeasureString(n, font, 999, StringFormat.GenericTypographic); g.DrawString(n, font, Brushes.White, x + (d - z.Width) / 2, y + (d - z.Height) / 2, StringFormat.GenericTypographic); } }
            }
        }
        static PointF Rim(Rectangle r, Rectangle to) { float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, x = Math.Max(r.X, Math.Min(r.Right, to.X + to.Width / 2f)), y = Math.Max(r.Y, Math.Min(r.Bottom, to.Y + to.Height / 2f)); if (to.X > r.Right) x = r.Right; else if (to.Right < r.X) x = r.X; else if (to.Y > r.Bottom) y = r.Bottom; else y = r.Y; return new PointF(x, y); }
        /// <summary>The best place for the words: near what they belong to, inside the picture, and on top of nothing that is meant.</summary>
        static Rectangle Beside(Rectangle of, int w, int h, Rectangle ground, List<Rectangle> taken, List<Rectangle> words, float k, float gap)
        {
            Rectangle best = Rectangle.Empty; double least = double.MaxValue; int cx = of.X + of.Width / 2, cy = of.Y + of.Height / 2; foreach (float far in new[] { gap, gap * 2.4f, gap * 5, gap * 9 }) for (int side = 0; side < 12; side++)
                {
                    int f = (int)far, x, y; switch (side) { case 0: x = of.Right + f; y = cy - h / 2; break; case 1: x = of.X - f - w; y = cy - h / 2; break; case 2: x = cx - w / 2; y = of.Bottom + f; break; case 3: x = cx - w / 2; y = of.Y - f - h; break; case 4: x = of.X; y = of.Bottom + f; break; case 5: x = of.X; y = of.Y - f - h; break; case 6: x = of.Right - w; y = of.Bottom + f; break; case 7: x = of.Right - w; y = of.Y - f - h; break; case 8: x = of.Right + f; y = of.Bottom - h / 2; break; case 9: x = of.Right + f; y = of.Y - h / 2; break; case 10: x = of.X - f - w; y = of.Bottom - h / 2; break; default: x = of.X - f - w; y = of.Y - h / 2; break; }
                    var r = new Rectangle(x, y, w, h); var m = r; m.Inflate((int)(3 * k), (int)(3 * k)); double bad = far * 0.8 + side * 0.6; var inside = Rectangle.Intersect(ground, r); bad += (w * (double)h - inside.Width * (double)inside.Height) * 6; foreach (var t in taken) { var o = Rectangle.Intersect(m, t); bad += o.Width * (double)o.Height * 0.5 + (o.IsEmpty ? 0 : 60); } foreach (var t in words) { var o = Rectangle.Intersect(m, t); bad += o.Width * (double)o.Height * 3 + (o.IsEmpty ? 0 : 200); } if (bad < least) { least = bad; best = r; }
                }
            return best;
        }

        /// <summary>The same signs drawn into a picture. Its own size decides how thick the pen is.</summary>
        public static byte[] Onto(Bitmap picture, IList<Sign> signs, string sort)
        {
            using (var b = new Bitmap(picture.Width, picture.Height, PixelFormat.Format32bppArgb)) { using (var g = Graphics.FromImage(b)) { g.DrawImage(picture, new Rectangle(0, 0, b.Width, b.Height)); Draw(g, signs, new Rectangle(0, 0, b.Width, b.Height), Math.Max(0.8f, Math.Min(b.Width, b.Height * 1.4f) / 1100f), null, 1); } return Make.As(b, sort); }
        }
    }

    /// <summary>A part of the screen in full size, as numbers.</summary>
    sealed class Shot
    {
        public int W, H; public int[] Px; public Rectangle At;
        public static Shot Of(Rectangle r) { if (r.Width < 1 || r.Height < 1) return null; try { using (var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb)) { using (var g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size); return Of(b, r); } } catch (System.ComponentModel.Win32Exception) { return null; } }
        public static Shot Of(Bitmap b, Rectangle at) { var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); var px = new int[b.Width * b.Height]; try { for (int y = 0; y < b.Height; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), px, y * b.Width, b.Width); } finally { b.UnlockBits(d); } return new Shot { W = b.Width, H = b.Height, Px = px, At = at }; }
    }
}
