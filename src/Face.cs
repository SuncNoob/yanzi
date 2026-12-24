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
        }
    }

    /// <summary>The white card behind the line to type in.</summary>
    sealed class Card : Layer
    {
        public void Lay(Rectangle r, float k)
        {
            using (var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppPArgb))
            {
                float line = 1.15f * k;
                using (var g = Graphics.FromImage(b)) using (var p = Round(line / 2, line / 2, r.Width - line, r.Height - line, 14 * k)) using (var pen = new Pen(Ink, line)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(Brushes.White, p); g.DrawPath(pen, p); }
                if (!Visible) Show(); Put(b, r.X, r.Y); OnTop();
            }
        }
    }

    /// <summary>Sits on the empty part of the taskbar, where it never covers anybody's work. One wing beat for each thing it does.</summary>
    sealed class Perch : Layer
    {
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 400 };
        Mood mood = Mood.Idle; string text = ""; bool up = true; long since; public Rectangle Spot;
        public event Action Pressed, Asked; public Action<Rectangle> Moved = delegate { };       // the left button, the right button

        public Perch()
        {
            Cursor = Cursors.Hand; AccessibleName = "燕子";
            tick.Tick += delegate
            {
                if ((mood == Mood.Done || mood == Mood.Trouble) && Clock.Ms - since > (mood == Mood.Done ? 6000 : 15000)) Set(Mood.Idle, "");
                OnTop();       // stay above the taskbar, never take the focus
            };
            tick.Start(); Click += (s, e) => { var m = e as MouseEventArgs; var p = m != null && m.Button == MouseButtons.Right ? Asked : Pressed; if (p != null) p(); };
        }

        protected override void OnShown(EventArgs e) { base.OnShown(e); Paint(); }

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
        public void Set(Mood m, string words) { if (InvokeRequired) { BeginInvoke((Action)(() => Set(m, words))); return; } mood = m; text = words ?? ""; up = m == Mood.Working ? !up : true; since = Clock.Ms; Paint(); }

        new void Paint()
        {
            float k = Scale(this); var bar = Windows.All().Find(w => w.Class == "Shell_TrayWnd"); var screen = Screen.PrimaryScreen.Bounds;
            Rectangle r = bar != null && bar.Box.Width > bar.Box.Height ? bar.Box : new Rectangle(screen.X, screen.Bottom - (int)(48 * k), screen.Width, (int)(48 * k));
            int h = (int)(36 * k), pad = (int)(8 * k), bird = (int)(28 * k), x = r.X + (int)(136 * k), y = r.Y + (r.Height - h) / 2, end = bar != null && Lefty() ? Tray(bar.Handle) : 0; string shown = text;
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
                        if (shown.Length > 0)
                            using (var p = new GraphicsPath())
                            {
                                p.AddArc(line / 2, line / 2, d, d, 90, 180); p.AddArc(w - d - line / 2, line / 2, d, d, 270, 180); p.CloseFigure(); g.FillPath(Brushes.White, p);
                                using (var pen = new Pen(mood == Mood.Trouble ? Red : Ink, line)) g.DrawPath(pen, p);
                                using (var ink = new SolidBrush(Ink)) g.DrawString(shown, font, ink, pad + bird + pad, (h - font.GetHeight(g)) / 2, StringFormat.GenericTypographic);
                            }
                        else using (var clear = new SolidBrush(Color.FromArgb(1, 255, 255, 255))) g.FillRectangle(clear, 0, 0, w, h);     // so a press between the feathers still counts
                        Bird.Draw(g, pad, (h - bird) / 2f, bird, up);
                    }
                    Put(b, x, y);
                }
                Spot = new Rectangle(x, y, w, h); Moved(Spot);
            }
        }
    }

    /// <summary>One line to say what should be done, or to answer a question.</summary>
    sealed class Ask : Form
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l);
        readonly TextBox box = new TextBox { BorderStyle = BorderStyle.None, ForeColor = Color.FromArgb(27, 27, 31), BackColor = Color.White };
        readonly Label question = new Label { ForeColor = Color.FromArgb(27, 27, 31), BackColor = Color.White, AutoSize = false };
        readonly Button talk = new Button { FlatStyle = FlatStyle.Flat, BackColor = Color.White, TabStop = false, AccessibleName = "说话", Cursor = Cursors.Hand };
        [DllImport("user32.dll")] static extern IntPtr GetFocus();
        [DllImport("user32.dll")] static extern IntPtr SetFocus(IntPtr h);
        readonly System.Windows.Forms.Timer settle = new System.Windows.Forms.Timer { Interval = 50 }; int tries; bool opening;       // while it is brought to the front, Windows takes the focus away for a moment and gives it back: that is nobody leaving
        readonly Card card = new Card();
        public event Action<string> Said; public event Action Talk; public bool Listening; double level;

        public Ask()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true; BackColor = Color.White; KeyPreview = true; AccessibleName = "燕子"; AutoScaleMode = AutoScaleMode.None;
            talk.FlatAppearance.BorderSize = 0; talk.FlatAppearance.MouseOverBackColor = Color.FromArgb(244, 244, 246); talk.FlatAppearance.MouseDownBackColor = Color.FromArgb(236, 236, 240); talk.Paint += Mic; talk.Click += delegate { var t = Talk; if (t != null) t(); };
            Controls.Add(question); Controls.Add(box); Controls.Add(talk);
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; Hide(); }
                if (e.KeyCode == Keys.Enter && box.Text.Trim().Length > 0) { e.SuppressKeyPress = true; string t = box.Text.Trim(); Hide(); var f = Said; if (f != null) f(t); }
            };
            Deactivate += delegate { if (!opening && question.Text.Length == 0 && !Listening) Hide(); };
            VisibleChanged += delegate { if (!Visible) card.Hide(); };
            // Windows hands the focus over in its own time, sometimes to the window and not to the line in it.
            settle.Tick += delegate { if (!Visible || ++tries > 8) { settle.Stop(); opening = false; return; } if (GetFocus() != box.Handle) { Windows.Raise(Handle); SetFocus(box.Handle); } };
        }

        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x80; return c; } }

        public void Open(Rectangle perch, string ask, bool ears = true)
        {
            talk.Visible = ears;
            float k = Layer.Scale(this); int w = (int)(420 * k), row = (int)(48 * k), pad = (int)(16 * k), mic = (int)(32 * k), head = string.IsNullOrEmpty(ask) ? 0 : (int)(38 * k), edge = (int)(6 * k);
            var font = new Font("Microsoft YaHei UI", 11 * k * 96 / 72, FontStyle.Regular, GraphicsUnit.Pixel); box.Font = font; question.Font = font; question.Text = ask ?? ""; box.Text = "";
            var all = new Rectangle(perch.X, perch.Y - row - head - (int)(16 * k), w, row + head); card.Lay(all, k); all.Inflate(-edge, -edge); Bounds = all;
            question.SetBounds(pad - edge - (int)(3 * k), (int)(12 * k) - edge, w - 2 * pad, head); question.Visible = head > 0;
            box.SetBounds(pad - edge, head + (row - box.PreferredHeight) / 2 - edge, w - 2 * pad - mic, box.PreferredHeight); talk.SetBounds(w - mic - (int)(8 * k) - edge, head + (row - mic) / 2 - edge, mic, mic); SendMessage(box.Handle, 0x1501, new IntPtr(1), head > 0 ? "回答" : "要做什么？");
            opening = true; ActiveControl = box; Show(); Windows.Raise(Handle); Activate(); box.Focus(); tries = 0; settle.Start();
        }

        public void Hear(bool on, double loud) { if (InvokeRequired) { BeginInvoke((Action)(() => Hear(on, loud))); return; } Listening = on; level = loud; talk.Invalidate(); }

        void Mic(object s, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; float k = talk.Width / 32f; g.ScaleTransform(k, k); var c = Listening ? Layer.Red : Layer.Ink;
            using (var pen = new Pen(c, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                using (var p = new GraphicsPath()) { p.AddArc(13, 8, 6, 6, 180, 180); p.AddArc(13, 13, 6, 6, 0, 180); p.CloseFigure(); if (Listening) using (var f = new SolidBrush(Color.FromArgb((int)(60 + 195 * Math.Min(1, level)), c))) g.FillPath(f, p); g.DrawPath(pen, p); }
                g.DrawArc(pen, 10, 10, 12, 12, 20, 140); g.DrawLine(pen, 16, 22, 16, 25);
            }
        }
    }
}
