using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Yanzi
{
    /// <summary>The swallow, drawn from outlines so it stays sharp at any size.</summary>
    static class Bird
    {
        static readonly Color ink = Color.FromArgb(27, 27, 31), blue = Color.FromArgb(29, 79, 227), sky = Color.FromArgb(79, 168, 245), red = Color.FromArgb(242, 69, 42);
        const string TailA = "M35 61 C26 70 14 82 3 95 C17 89 28 80 36 69 Z", TailB = "M40 62 C38 74 32 86 23 98 C36 89 44 76 47 62 Z", Far = "M66 43 C75 55 81 72 79 93 C71 79 61 68 50 60 Z",
            Back = "M93 29 C87 20 74 17 65 23 C54 31 44 46 34 64 C48 65 64 57 74 45 C79 39 82 34 84 31 Z", Belly = "M84 31 C82 36 79 41 74 46 C64 57 48 65 34 64 C48 58 60 48 67 37 C71 31 78 29 84 31 Z",
            Throat = "M85 30.5 C83 37 79 42 73 45 C67 43 65 38 68 34 C72 29 79 28 85 30.5 Z", Up = "M62 32 C50 18 31 8 5 7 C20 15 31 26 38 41 C42 49 52 50 60 43 Z", Down = "M61 34 C46 31 28 37 12 55 C27 51 38 52 46 55 C53 57 59 53 63 45 Z";

        static GraphicsPath Path(string d)
        {
            var p = new GraphicsPath(); var t = d.Split(' '); PointF at = PointF.Empty; int i = 0;
            Func<string, float> n = s => float.Parse(s.TrimStart('M', 'C', 'L'), CultureInfo.InvariantCulture);
            while (i < t.Length)
            {
                char c = t[i][0];
                if (c == 'Z') { p.CloseFigure(); i++; }
                else if (c == 'M') { at = new PointF(n(t[i]), n(t[i + 1])); p.StartFigure(); i += 2; }
                else { var a = new PointF(n(t[i]), n(t[i + 1])); var b = new PointF(n(t[i + 2]), n(t[i + 3])); var e = new PointF(n(t[i + 4]), n(t[i + 5])); p.AddBezier(at, a, b, e); at = e; i += 6; }
            }
            return p;
        }

        const string SitTailA = "M37 62 C30 74 21 86 10 97 C24 92 35 83 43 70 Z", SitTailB = "M42 66 C39 78 34 89 27 99 C38 92 46 81 49 69 Z", SitBelly = "M82 30 C84 44 80 60 66 71 C58 77 47 77 41 71 C46 56 55 42 66 33 Z",
            SitBack = "M92 29 C87 17 74 12 63 17 C52 22 45 36 40 50 C37 58 36 66 38 73 C49 69 60 57 66 44 C69 38 76 33 85 31.5 Z", SitThroat = "M85 31.3 C84 39 79 45 71 47 C66 44 65 39 68 35 C73 31 79 30 85 31.3 Z", SitWing = "M57 36 C46 44 36 60 25 83 C40 77 55 64 62 50 C66 41 63 35 57 36 Z";

        /// <summary>The bird at rest, standing on whatever is at 80 of its 100 units. With a question it puts its head to one side.</summary>
        public static void Sit(Graphics g, float x, float y, float size, bool tilt)
        {
            var old = g.Save(); g.SmoothingMode = SmoothingMode.AntiAlias; g.TranslateTransform(x, y); g.ScaleTransform(size / 100, size / 100); float w = Math.Max(1.9f, 118 / size); using (var leg = new Pen(ink, w * 0.8f) { StartCap = LineCap.Round, EndCap = LineCap.Flat }) { g.DrawLine(leg, 56, 74, 56, 80); g.DrawLine(leg, 62, 72, 62, 80); } if (tilt) { g.TranslateTransform(59, 78); g.RotateTransform(-9); g.TranslateTransform(-59, -78); }
            using (var pen = new Pen(ink, w) { LineJoin = LineJoin.Round })
            {
                Action<string, Color> part = (d, c) => { using (var p = Path(d)) using (var f = new SolidBrush(c)) { g.FillPath(f, p); g.DrawPath(pen, p); } };
                part(SitTailA, blue); part(SitTailB, blue); part(SitBelly, Color.White); part(SitBack, blue); part(SitThroat, red); part(SitWing, sky);
            }
            g.FillEllipse(Brushes.White, 75.4f, 22.9f, 4.2f, 4.2f); g.Restore(old);
        }

        public static void Draw(Graphics g, float x, float y, float size, bool up)
        {
            var old = g.Save(); g.SmoothingMode = SmoothingMode.AntiAlias; g.TranslateTransform(x, y); g.ScaleTransform(size / 100, size / 100);
            using (var pen = new Pen(ink, Math.Max(1.9f, 118 / size)) { LineJoin = LineJoin.Round })
            {
                Action<string, Color> part = (d, c) => { using (var p = Path(d)) using (var f = new SolidBrush(c)) { g.FillPath(f, p); g.DrawPath(pen, p); } };
                part(TailA, blue); part(TailB, blue); part(Far, sky); part(Back, blue); part(Belly, Color.White); part(Throat, red); part(up ? Up : Down, blue);
            }
            g.FillEllipse(Brushes.White, 76.4f, 23.8f, 4.2f, 4.2f); g.Restore(old);
        }
    }

    /// <summary>The bird as the program's icon, in every size Windows asks for.</summary>
    static class Badge
    {
        public static void Save(string file)
        {
            var all = new System.Collections.Generic.List<byte[]>(); var sizes = new[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 }; foreach (int s in sizes) using (var b = new Bitmap(s, s, PixelFormat.Format32bppArgb)) using (var g = Graphics.FromImage(b)) using (var m = new System.IO.MemoryStream()) { Bird.Draw(g, 0, 0, s, true); b.Save(m, ImageFormat.Png); all.Add(m.ToArray()); }
            using (var w = new System.IO.BinaryWriter(System.IO.File.Create(file))) { w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length); int at = 6 + 16 * sizes.Length; for (int i = 0; i < sizes.Length; i++) { w.Write((byte)(sizes[i] % 256)); w.Write((byte)(sizes[i] % 256)); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(all[i].Length); w.Write(at); at += all[i].Length; } foreach (var x in all) w.Write(x); }
        }
    }

    enum Mood { Idle, Listening, Working, Done, Trouble }

    /// <summary>A window that is only its drawing, with soft edges. Windows draws no round corners on a desktop without a graphics card, so we do.</summary>
    class Layer : Form
    {
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte op, flags, alpha, format; }
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref Native.POINT at, ref SIZE size, IntPtr src, ref Native.POINT from, int key, ref BLEND b, int flags);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        public static readonly Color Ink = Color.FromArgb(27, 27, 31), Red = Color.FromArgb(242, 69, 42);

        public Layer() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true; AutoScaleMode = AutoScaleMode.None; }
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08080080; return c; } }      // layered, no activation, not in Alt+Tab
        protected override bool ShowWithoutActivation { get { return true; } }
        public static float Scale(Control c) { uint dpi = GetDpiForWindow(c.Handle); return dpi == 0 ? 1 : dpi / 96f; }
        protected void OnTop() { SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); }

        // ---- files let go over it. From the desktop nothing gets through to a program that runs as administrator, except the old way ----
        [DllImport("shell32.dll")] static extern void DragAcceptFiles(IntPtr h, bool on); [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint DragQueryFile(IntPtr d, uint i, System.Text.StringBuilder s, uint n); [DllImport("shell32.dll")] static extern void DragFinish(IntPtr d); [DllImport("user32.dll")] static extern bool ChangeWindowMessageFilterEx(IntPtr h, uint m, uint how, IntPtr z);
        static readonly bool high = Above(); static bool Above() { using (var p = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System")) { object on = p == null ? null : p.GetValue("EnableLUA"); if (on is int && (int)on == 0) return Environment.GetEnvironmentVariable("YANZI_OLDDROP") == "1"; } return new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator); } protected static bool Ours;      // Ours: a file from our own card is on its way
        public event Action<string[]> Handed; public Func<bool> Free = () => false; protected virtual void Hover(bool on) { }
        void Give(string[] f) { var h = Handed; if (h != null && f != null && f.Length > 0 && Free() && !Ours) BeginInvoke((Action)(() => h(f))); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); if (!high) { AllowDrop = true; return; } foreach (uint m in new uint[] { 0x233, 0x4A, 0x49 }) ChangeWindowMessageFilterEx(Handle, m, 1, IntPtr.Zero); DragAcceptFiles(Handle, true); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0F || m.Msg == 0x14) Heal(); if (m.Msg != 0x233) { base.WndProc(ref m); return; } var f = new System.Collections.Generic.List<string>(); uint n = DragQueryFile(m.WParam, 0xFFFFFFFF, null, 0); for (uint i = 0; i < n; i++) { var s = new System.Text.StringBuilder(1024); DragQueryFile(m.WParam, i, s, 1024); if (s.Length > 0) f.Add(s.ToString()); } DragFinish(m.WParam); Give(f.ToArray());
        }
        protected override void OnDragEnter(DragEventArgs e) { if (Ours || !Free() || !e.Data.GetDataPresent(DataFormats.FileDrop)) return; e.Effect = DragDropEffects.Copy; Hover(true); }
        protected override void OnDragLeave(EventArgs e) { Hover(false); }
        protected override void OnDragDrop(DragEventArgs e) { Hover(false); Give(e.Data.GetData(DataFormats.FileDrop) as string[]); }

        public static GraphicsPath Round(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath(); float d = 2 * r; p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90); p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90); p.CloseFigure(); return p;
        }

        protected void Put(Bitmap b, int x, int y)
        {
            IntPtr screen = Native.GetDC(IntPtr.Zero), mem = Native.CreateCompatibleDC(screen), hb = b.GetHbitmap(Color.FromArgb(0)), old = Native.SelectObject(mem, hb);
            var at = new Native.POINT { X = x, Y = y }; var from = new Native.POINT(); var size = new SIZE { W = b.Width, H = b.Height }; var how = new BLEND { alpha = 255, format = 1 };
            UpdateLayeredWindow(Handle, screen, ref at, ref size, mem, ref from, 0, ref how, 2);
            Native.SelectObject(mem, old); Native.DeleteObject(hb); Native.DeleteDC(mem); Native.ReleaseDC(IntPtr.Zero, screen);
            if (!ReferenceEquals(b, kept1)) { if (kept1 != null) kept1.Dispose(); kept1 = (Bitmap)b.Clone(); } kept2 = new Point(x, y);
        }
        Bitmap kept1; Point kept2; System.Windows.Forms.Timer heal;
        /// <summary>When another program takes a picture of this one window, Windows paints it plain white, and it would stay so. The drawing is put back as soon as that is over.</summary>
        void Heal() { if (kept1 == null) return; if (heal == null) { heal = new System.Windows.Forms.Timer { Interval = 120 }; heal.Tick += delegate { heal.Stop(); if (kept1 != null && Visible) Put(kept1, kept2.X, kept2.Y); }; } heal.Stop(); heal.Start(); }
        protected override void Dispose(bool all) { if (all) { if (heal != null) heal.Dispose(); if (kept1 != null) { kept1.Dispose(); kept1 = null; } } base.Dispose(all); }
    }

    /// <summary>
    /// The bird at home, on the empty part of the taskbar, where it never covers anybody's work. At rest it sits; while it works it flies, one wing beat for each thing it does.
    /// Pressed, it asks what to do; held down, it listens until it is let go; files can be dropped on it.
    /// </summary>
    sealed class Perch : Layer
    {
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 400 }, hold = new System.Windows.Forms.Timer { Interval = 340 };
        Mood mood = Mood.Idle; string text = ""; bool up = true, gone, open, held; long since; public Rectangle Spot, Home;       // Spot: everything it covers now. Home: the place of the bird alone
        public event Action Pressed, Asked, Held, Released; public Action<Rectangle> Moved = delegate { };       // the left button, the right button, the left button held down and let go

        public Perch()
        {
            Cursor = Cursors.Hand; AccessibleName = "燕子";
            tick.Tick += delegate
            {
                if ((mood == Mood.Done || mood == Mood.Trouble) && Clock.Ms - since > (mood == Mood.Done ? 6000 : 15000)) Set(Mood.Idle, "");
                OnTop();       // stay above the taskbar, never take the focus
            };
            tick.Start(); hold.Tick += delegate { hold.Stop(); if ((MouseButtons & MouseButtons.Left) == 0) return; held = true; var h = Held; if (h != null) h(); };
        }

        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { held = false; hold.Start(); } }
        protected override void OnMouseUp(MouseEventArgs e) { hold.Stop(); var p = e.Button == MouseButtons.Right ? Asked : e.Button != MouseButtons.Left ? null : held ? Released : Pressed; held = false; if (p != null) p(); }
        protected override void Hover(bool on) { open = on; Paint(); }

        protected override void OnShown(EventArgs e) { base.OnShown(e); Paint(); }
        /// <summary>Whether the bird is somewhere else: there is only one of it.</summary>
        public bool Gone { get { return gone; } set { if (gone != value) { gone = value; Paint(); } } }
        /// <summary>Where the bird itself is drawn, and how large.</summary>
        public Point Bird1 { get { float k = Scale(this); return new Point(Home.X + (int)(8 * k), Home.Y + (int)(4 * k)); } } public int Size1 { get { return (int)(28 * Scale(this)); } }

        /// <summary>The bird by itself, on a thread of its own, for a run that was started without the resident form.</summary>
        public static Perch Up(Action<Rectangle> moved)
        {
            Perch p = null; var up = new System.Threading.ManualResetEvent(false); var t = new System.Threading.Thread(delegate() { using (p = new Perch { Moved = moved }) { p.Shown += delegate { up.Set(); }; Application.Run(p); } });
            t.SetApartmentState(System.Threading.ApartmentState.STA); t.IsBackground = true; t.Start(); return up.WaitOne(3000) ? p : null;
        }

        /// <summary>Whether the taskbar has its programs on the left: always in Windows 10, and in Windows 11 for whoever chose it.</summary>
        static bool Lefty()
        {
            if (Environment.GetEnvironmentVariable("YANZI_LEFT") == "1") return true; int build; using (var v = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) if (v == null || !int.TryParse(v.GetValue("CurrentBuildNumber") as string, out build)) build = 22000; if (build < 22000) return true;
            using (var a = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced")) { object on = a == null ? null : a.GetValue("TaskbarAl"); return on is int && (int)on == 0; }
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string type, string title);
        static int Tray(IntPtr bar) { var t = FindWindowEx(bar, IntPtr.Zero, "TrayNotifyWnd", null); return t == IntPtr.Zero ? 0 : Windows.Describe(t).Box.X; }

        public Mood Mood { get { return mood; } }
        public void Set(Mood m, string words) { if (InvokeRequired) { BeginInvoke((Action)(() => Set(m, words))); return; } mood = m; text = words ?? ""; up = m == Mood.Working ? !up : true; since = Clock.Ms; Paint(); } public string Words { get { return text; } }

        new void Paint()
        {
            float k = Scale(this); var bar = Windows.All().Find(w => w.Class == "Shell_TrayWnd"); var screen = Screen.PrimaryScreen.Bounds;
            Rectangle r = bar != null && bar.Box.Width > bar.Box.Height ? bar.Box : new Rectangle(screen.X, screen.Bottom - (int)(48 * k), screen.Width, (int)(48 * k));
            int h = (int)(36 * k), pad = (int)(8 * k), bird = (int)(28 * k), x = r.X + (int)(136 * k), y = r.Y + (r.Height - h) / 2, end = bar != null && Lefty() ? Tray(bar.Handle) : 0; string shown = gone ? "" : text;
            using (var font = new Font("Microsoft YaHei UI", 9.75f * k * 96 / 72, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                int most = (int)(400 * k), wide = 0;
                using (var m = Graphics.FromHwnd(IntPtr.Zero)) if (shown.Length > 0) { while (shown.Length > 2 && (wide = (int)Math.Ceiling(m.MeasureString(shown, font, 9999, StringFormat.GenericTypographic).Width)) > most) shown = shown.TrimEnd('…').Substring(0, shown.TrimEnd('…').Length - 1) + "…"; }
                int w = pad + bird + pad + (shown.Length > 0 ? wide + pad + (int)(6 * k) : 0); if (end > r.X + most + bird) x = end - w - pad;       // the programs stand on the left there, and the free place is before the clock
                using (var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                {
                    using (var g = Graphics.FromImage(b))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; float line = 1.15f * k, d = h - line;
                        if (gone) { }
                        else if (shown.Length > 0)
                            using (var p = new GraphicsPath())
                            {
                                p.AddArc(line / 2, line / 2, d, d, 90, 180); p.AddArc(w - d - line / 2, line / 2, d, d, 270, 180); p.CloseFigure(); g.FillPath(Brushes.White, p);
                                using (var pen = new Pen(mood == Mood.Trouble ? Red : Ink, line)) g.DrawPath(pen, p);
                                using (var ink = new SolidBrush(Ink)) g.DrawString(shown, font, ink, pad + bird + pad, (h - font.GetHeight(g)) / 2, StringFormat.GenericTypographic);
                            }
                        else using (var clear = new SolidBrush(Color.FromArgb(1, 255, 255, 255))) g.FillRectangle(clear, 0, 0, w, h);     // so a press between the feathers still counts
                        if (gone) { } else if (mood == Mood.Working || open) Bird.Draw(g, pad, (h - bird) / 2f, bird, open || up); else Bird.Sit(g, pad, (h - bird) / 2f, bird, mood == Mood.Trouble);
                    }
                    Put(b, x, y);
                }
                Spot = new Rectangle(x, y, w, h); if (shown.Length == 0 || Home.IsEmpty) Home = new Rectangle(x, y, pad + bird + pad, h); Moved(Spot);
            }
        }
    }
}
