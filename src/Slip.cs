using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Yanzi
{
    /// <summary>
    /// The one card there is. Its upper edge is a wire, and the bird stands on it: as the words come, the wire rises and the bird with it. It holds whatever there is to say just now, a line to type in, an answer, or a question with its choices,
    /// and nothing that is only there to explain. When the person has to do something with their own hands, the wire leads to the very place.
    /// </summary>
    sealed class Slip : Layer
    {
        public enum Part { Head, Point, Plain, Quote, Mark, Files, Choices, Next, Foot, Line, Picture, Link }
        sealed class Piece { public Part Kind; public string Text = ""; public string[] Several = new string[0]; public Bitmap Image; public List<string> Links = new List<string>(); public string Raw; public string Copied { get { return Raw ?? Text + string.Concat(Links.Select(u => (Text.Length > 0 ? " " : "") + u)); } } }
        sealed class Spot { public Rectangle At; public string Text = ""; public Part Kind; public int Number; public string File; }

        static readonly Color grey = Color.FromArgb(118, 118, 128), faint = Color.FromArgb(245, 245, 247), hair = Color.FromArgb(224, 224, 229), blue = Color.FromArgb(29, 79, 227);
        readonly List<Piece> pieces = new List<Piece>(); readonly List<Spot> spots = new List<Spot>(); readonly System.Windows.Forms.Timer pace = new System.Windows.Forms.Timer { Interval = 15 };
        Bitmap face; float k = 1; int full, shown, width; Rectangle ground, aim; bool right = true, tilt; Spot over; Point pressed; Spot held; string copied; int scroll; bool ears = true, trouble; public bool Listening, Soft; public double Level; public string Hint; bool typing;       // Soft: none of the choices is the one to be pressed. Hint: instead of the grey words in the line

        public event Action<string> Chosen, Clicked;        // a choice or a suggestion; anything else: "复制", "还原", "说话", "关", "写"
        public event Action<string> Unpicked;               // a file that was handed over is taken back
        public Rectangle LineAt { get; private set; }       // where the line to type in goes, on the screen
        public bool Asking { get; private set; } public bool Open9 { get { return Visible; } }
        public Func<bool> Undoable = () => false; public string Words { get { return string.Join("\n", pieces.Where(p => p.Kind == Part.Head || p.Kind == Part.Point || p.Kind == Part.Plain || p.Kind == Part.Quote).Select(p => p.Kind == Part.Point ? (p.Several.Length > 0 && p.Several[0].Length > 0 ? p.Several[0] + ". " : "- ") + p.Copied : p.Copied)); } }

        public Slip() { AccessibleName = "燕子"; pace.Tick += delegate { Step(); }; }

        const int Hill = 46, Wide = 456, Pad = 22;        // how much room the bird needs above the wire; the width of the card; the margin in it
        int Px(double v) { return (int)Math.Round(v * k); }

        /// <summary>Starts anew. from: the bird's place on the taskbar. to: what on the screen this is about, or empty.</summary>
        public void Begin(Rectangle from, Rectangle to, bool hears, bool bad = false)
        {
            k = Scale(this); pieces.Clear(); scroll = 0; copied = null; over = null; Asking = false; trouble = bad; ears = hears; typing = false; loose = false; Soft = false; Hint = null; ground = from; aim = to; tilt = false; width = Px(Wide); if (!Visible) shown = 0; if (face != null) { face.Dispose(); face = null; }
        }

        public void Add(Part kind, string text, params string[] several) { pieces.Add(new Piece { Kind = kind, Text = text ?? "", Several = several }); if (kind == Part.Choices) Asking = true; }
        /// <summary>A drawing, as wide as the words. draw: makes it for a width and a scale.</summary>
        public void Show(Func<int, float, Bitmap> draw) { var b = draw(width - 2 * Px(Pad), k); if (b != null) pieces.Add(new Piece { Kind = Part.Picture, Image = b }); }
        /// <summary>The whole of it as a picture, for checking.</summary>
        internal Bitmap Face { get { return face; } }
        /// <summary>Where the card stands just now: nothing is written on the screen there.</summary>
        public static Rectangle Stands;
        /// <summary>It is a question: the bird puts its head to one side.</summary>
        public void Wonder() { tilt = true; }
        public void Drop(Part kind) { pieces.RemoveAll(p => p.Kind == kind); }
        /// <summary>One more line of an answer. What it is can be told from how it begins.</summary>
        public void Tell(string line)
        {
            string t = line.Trim(); if (t.Length == 0) { loose = true; return; } var q = quoted.Match(t); if (q.Success) { string w = q.Groups[1].Value.Trim(); var before = pieces.LastOrDefault(); if (before != null && before.Kind == Part.Quote && !loose) before.Text += "\n" + w; else if (w.Length > 0) Add(Part.Quote, w); loose = false; return; }
            var links = new List<string>(); string raw = t; t = Parted(t, links); loose = false; if (pieces.All(p => p.Kind != Part.Head)) Add(Part.Head, t.TrimEnd('：', ':')); else { var m = point.Match(t); if (m.Success) Add(Part.Point, m.Groups["t"].Value, m.Groups["n"].Value); else Add(Part.Plain, Regex.IsMatch(t, @"^[-*•·]\s*$") ? "" : t); } pieces[pieces.Count - 1].Links = links; if (links.Count > 0) { var m = point.Match(raw); pieces[pieces.Count - 1].Raw = m.Success && pieces[pieces.Count - 1].Kind == Part.Point ? m.Groups["t"].Value : raw; }
        }
        const string url9 = @"https?://[A-Za-z0-9.\-:@%]+(?:[/?#](?:\([^\s()]*\)|[^\s，。；、！？：…（）「」《》【】()\]>""“”`|])*)?"; static readonly Regex link = new Regex(@"\[(?<n>[^\]\n]{1,120})\]\((?<u>" + url9 + @")\)|(?<u>" + url9 + ")", RegexOptions.IgnoreCase),
            command = new Regex(@"(?:^|[\s`（(：:])(?:curl|wget|irm|iwr|(?:pip3?|python3?|py|npm|npx|pnpm|yarn|git|conda|docker|winget|choco|scoop|ssh|cargo|apt|sudo|powershell|cmd|setx?|export|[A-Z][a-z]+-[A-Z]\w+|[\w.-]+\.exe)\s+[\x21-\x7e]+)[\s=][^\u4e00-\u9fff]*https?://|(?:^|\s)(?:set|export)\s+\w+=https?://");       // a line to be typed somewhere is left as it is
        /// <summary>A line without the addresses in it. They are no reading matter: each becomes something that can be pressed, below the words it belongs to. An address in the middle of a sentence leaves its name behind.</summary>
        internal static string Parted(string t, List<string> links)
        {
            if (command.IsMatch(t)) return t; t = link.Replace(t, m => { if (m.Index + m.Length < t.Length && t[m.Index + m.Length] == '…') return m.Value; /* cut short, and leads nowhere */ string u = m.Groups["u"].Value.TrimEnd('.', ',', ';', ':', '!', '?', '\''); if (links.Count < 6 && !links.Contains(u)) links.Add(u); if (m.Groups["n"].Success) return m.Groups["n"].Value; string after = t.Substring(m.Index + m.Length); return Regex.Replace(after.Split(new[] { "http" }, StringSplitOptions.None)[0], @"[\W\d_]+", "").Length >= 2 ? Host(u) : ""; });
            return links.Count == 0 ? t : Regex.Replace(Regex.Replace(t, @"[（(]\s*[）)]", ""), @"[\s：:，,、；;—–→|]+$", "").Trim();
        }
        static string Host(string url) { Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) ? Regex.Replace(u.Host, @"^www\.", "") : url; }
        readonly HashSet<string> gone = new HashSet<string>();       // links that have been pressed
        bool loose; static readonly System.Text.RegularExpressions.Regex quoted = new System.Text.RegularExpressions.Regex(@"^[>＞]\s?(.*)$"), point = new System.Text.RegularExpressions.Regex(@"^(?:[-*•·]|(?<n>\d{1,2})[.、)）])\s*(?<t>.+)$");
        /// <summary>One more thing to say, after everything else but before the line to type in. The last such words are replaced.</summary>
        public void Last(string words) { pieces.RemoveAll(p => p.Kind == Part.Plain && p.Several.Length > 0 && p.Several[0] == "later"); int at = pieces.FindIndex(p => p.Kind == Part.Line); pieces.Insert(at < 0 ? pieces.Count : at, new Piece { Kind = Part.Plain, Text = words, Several = new[] { "later" } }); }
        /// <summary>Puts words in the place of something that has had its time.</summary>
        public void Turn(Part from, string words) { int at = pieces.FindIndex(p => p.Kind == from); if (at < 0) return; pieces[at] = new Piece { Kind = Part.Plain, Text = words, Several = new[] { "later" } }; }

        /// <summary>A note for one place, not a page: only as wide as a sentence.</summary>
        public void Slim() { width = Px(320); }

        /// <summary>Shows it, or what has changed in it.</summary>
        public void Lay() { using (var b = new Bitmap(4, 4)) using (var g = Graphics.FromImage(b)) full = Draw(g, false); var old = face; face = new Bitmap(width, Math.Max(1, full), PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(face)) { g.Clear(Color.White); Draw(g, true); } if (old != null) old.Dispose(); if (!Visible) { shown = 0; Show(); } if (full != shown) pace.Start(); Paint9(); string w = Words; if (w != spoken) { spoken = w; AccessibilityNotifyClients(AccessibleEvents.NameChange, -1); } } string spoken = "";

        void Step() { int goal = Math.Min(full, Most()), d = goal - shown; if (Math.Abs(d) < 3) { shown = goal; pace.Stop(); } else shown += (int)(d * 0.34) + Math.Sign(d); Paint9(); }
        int Most() { var s = Screen.FromRectangle(ground).WorkingArea; return Math.Min(Px(620), s.Height - Px(Hill + 24)); }
        public void Away() { pace.Stop(); over = null; held = null; if (Visible) Hide(); shown = 0; Stands = Rectangle.Empty; pieces.Clear(); spots.Clear(); LineAt = Rectangle.Empty; }
        /// <summary>All at once, for a picture.</summary>
        public void Now() { pace.Stop(); shown = Math.Min(full, Most()); Paint9(); }

        // ---- words ----
        Font Type(double size, bool bold = false) { return new Font("Microsoft YaHei UI", (float)(size * k), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }
        static readonly StringFormat tight = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormat.GenericTypographic.FormatFlags | StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap };
        static float Long(Graphics g, string s, Font f) { return s.Length == 0 ? 0 : g.MeasureString(s, f, 99999, tight).Width; }

        /// <summary>Breaks a text into lines: between any two Chinese characters, but never inside a word or a number, and no line begins with a comma or a closing bracket.</summary>
        static List<string> Break(Graphics g, string text, Font f, float room)
        {
            var o = new List<string>(); foreach (var part in text.Split('\n'))
            {
                var bits = System.Text.RegularExpressions.Regex.Matches(part, @"[A-Za-z0-9_.,:/\\%+\-#@&=?~]+|\s+|.").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).ToList(); string line = ""; float wide = 0; var known = new Dictionary<string, float>(); foreach (var b0 in bits)
                {
                    string b = b0; float w; if (!known.TryGetValue(b, out w)) known[b] = w = Long(g, b, f); if (wide + w > room && line.Length > 0 && !(b.Length == 1 && "，。、；：！？）」』》】”’…,.;:!?)".IndexOf(b[0]) >= 0)) { string next = ""; while (line.Length > 1 && "（「『《【“‘(".IndexOf(line[line.Length - 1]) >= 0) { next = line[line.Length - 1] + next; line = line.Substring(0, line.Length - 1); } o.Add(line.TrimEnd()); line = next; wide = Long(g, next, f); if (b.Trim().Length == 0) continue; }
                    while (w > room && b.Length > 1) { int n = b.Length; while (n > 1 && Long(g, b.Substring(0, n), f) > room - wide) n--; o.Add(line + b.Substring(0, n)); line = ""; wide = 0; b = b.Substring(n); w = Long(g, b, f); } line += b; wide += w;
                }
                o.Add(line.TrimEnd());
            }
            return o;
        }

        int Write(Graphics g, bool real, string text, Font f, Color c, int x, int y, int room, double high) { if (Tex.In(text)) return y + (int)Math.Ceiling(Flow.Lay(g, real, text, f, c, x, y, room, Px(high)).Height); int step = Px(high); foreach (var l in Break(g, text, f, room)) { if (real) using (var ink = new SolidBrush(c)) g.DrawString(l, f, ink, x, y + (step - f.GetHeight(g)) / 2, tight); y += step; } return y; }

        static void Pill(Graphics g, Rectangle r, float round, Color? fill, Color? line, float thick) { using (var p = Round(r.X + thick / 2, r.Y + thick / 2, r.Width - thick, r.Height - thick, Math.Min(round, (r.Height - thick) / 2))) { if (fill != null) using (var b = new SolidBrush(fill.Value)) g.FillPath(b, p); if (line != null) using (var pen = new Pen(line.Value, thick)) g.DrawPath(pen, p); } }

        /// <summary>Draws what is on the card, or only finds out how high it gets. Every place that can be pressed is noted on the way.</summary>
        int Draw(Graphics g, bool real)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.PixelOffsetMode = PixelOffsetMode.HighQuality; spots.Clear(); int x = Px(Pad), room = width - 2 * x, y = Px(20); float thin = 1.15f * k; Part? last = null;
            using (var head = Type(17, true)) using (var body = Type(14)) using (var small = Type(13)) foreach (var p in pieces)
                {
                    int top = y; switch (p.Kind)
                    {
                        case Part.Head: { int from = x; if (trouble) { if (real) using (var b = new SolidBrush(Red)) g.FillEllipse(b, x, y + Px(9.5), Px(8), Px(8)); from += Px(16); } y = Write(g, real, p.Text, head, Ink, from, y, room - (from - x), 27); break; }
                        case Part.Point: { y += Px(last == Part.Head ? 8 : 5); string n = p.Several.Length > 0 ? p.Several[0] : ""; int off = Px(n.Length > 0 ? 22 : 16); if (real) using (var b = new SolidBrush(blue)) if (n.Length > 0) g.DrawString(n, body, b, x, y + (Px(23) - body.GetHeight(g)) / 2, tight); else g.FillEllipse(b, x + Px(1), y + Px(9.5), Px(5), Px(5)); y = Write(g, real, p.Text, body, Ink, x + off, y, room - off, 23); break; }
                        case Part.Plain: { y += Px(last == Part.Head ? 8 : 4); y = Write(g, real, p.Text, body, Ink, x, y, room, 23); break; }
                        case Part.Picture: { y += Px(12); if (real) g.DrawImage(p.Image, new Rectangle(x + (room - p.Image.Width) / 2, y, p.Image.Width, p.Image.Height)); y += p.Image.Height; break; }
                        case Part.Mark:       // what they have marked, on one line, with a thin bar before it
                            {
                                string t = p.Text; int most = room - Px(14); if (t.Length > 120) t = t.Substring(0, 120) + "…"; if (Long(g, t, small) > most) { t = t.TrimEnd('…'); while (t.Length > 4 && Long(g, t + "…", small) > most) t = t.Substring(0, t.Length - 1); t += "…"; } int h = Px(22); if (real) { using (var b = new SolidBrush(blue)) g.FillRectangle(b, x, y + Px(3.5), Px(2), h - Px(7)); using (var ink = new SolidBrush(grey)) g.DrawString(t, small, ink, x + Px(12), y + (h - small.GetHeight(g)) / 2, tight); } y += h; break;
                            }
                        case Part.Quote:
                            {
                                y += Px(10); int inner = room - Px(28) - Px(26), h = Write(g, false, p.Text, body, Ink, 0, 0, inner, 23) + Px(20); var r = new Rectangle(x, y, room, h); bool on = over != null && over.Kind == Part.Quote && over.Text == p.Text; if (real) { Pill(g, r, 10 * k, on ? Color.FromArgb(238, 238, 242) : faint, null, thin); Write(g, true, p.Text, body, Ink, x + Px(14), y + Px(10), inner, 23); if (copied == p.Text) Tick(g, r.Right - Px(27), y + Px(13)); else Twin(g, r.Right - Px(28), y + Px(13), on ? Ink : grey); }
                                spots.Add(new Spot { At = r, Kind = Part.Quote, Text = p.Text }); y += h; break;
                            }
                        case Part.Files:
                            {
                                y += Px(last == null ? 0 : 12); int at = x, h = Px(32); foreach (var f in p.Several) { string name = Path.GetFileName(f.TrimEnd('\\')); if (name.Length == 0) name = f; int most = room - Px(44); while (name.Length > 6 && Long(g, name, small) > most) name = name.Substring(0, name.Length / 2 - 2) + "…" + name.Substring(name.Length / 2 + 1); int w = (int)Long(g, name, small) + Px(44); if (at > x && at + w > x + room) { at = x; y += h + Px(8); } var r = new Rectangle(at, y, w, h); bool on = over != null && over.File == f; if (real) { Pill(g, r, 9 * k, on ? faint : (Color?)null, on ? Ink : Color.FromArgb(196, 196, 204), thin); Leaf(g, at + Px(12), y + Px(8), Directory.Exists(f)); using (var ink = new SolidBrush(Ink)) g.DrawString(name, small, ink, at + Px(32), y + (h - small.GetHeight(g)) / 2, tight); } spots.Add(new Spot { At = r, Kind = Part.Files, File = f, Text = name }); at += w + Px(8); } y += h; break;
                            }
                        case Part.Choices:
                        case Part.Next:
                            {
                                y += Px(last == null ? 0 : 16); int at = x, h = Px(36), n = 0; foreach (var c in p.Several) { int w = (int)Long(g, c, body) + Px(34); if (w > room) w = room; if (at > x && at + w > x + room) { at = x; y += h + Px(8); } var r = new Rectangle(at, y, w, h); bool on = over != null && over.Kind == p.Kind && over.Number == n, first = p.Kind == Part.Choices && n == 0 && !Soft; if (real) { Pill(g, r, 18 * k, first ? on ? Color.FromArgb(62, 62, 70) : Ink : on ? faint : (Color?)null, first ? (Color?)null : Ink, thin); string said = c; while (said.Length > 3 && Long(g, said, body) > w - Px(30)) said = said.TrimEnd('…').Substring(0, said.TrimEnd('…').Length - 1) + "…"; using (var ink = new SolidBrush(first ? Color.White : Ink)) g.DrawString(said, body, ink, at + (w - Long(g, said, body)) / 2, y + (h - body.GetHeight(g)) / 2, tight); } spots.Add(new Spot { At = r, Kind = p.Kind, Text = c, Number = n }); n++; at += w + Px(8); } y += h; break;
                            }
                        case Part.Foot:
                            {
                                int need = p.Several.Sum(c => (int)Long(g, c, small) + Px(20)), h = Px(24); bool beside = (last == Part.Next || last == Part.Files) && spots.Count > 0 && x + room - spots[spots.Count - 1].At.Right > need + Px(8); int back = y; if (beside) y = spots[spots.Count - 1].At.Y + (spots[spots.Count - 1].At.Height - h) / 2; else y += Px(12); int at = x + room; foreach (var c in p.Several.Reverse()) { string said = c == "复制" && copied == "" ? "已复制" : c; int w = (int)Math.Ceiling(Long(g, said, small)); at -= w; bool on = over != null && over.Kind == Part.Foot && over.Text == c; if (real) using (var ink = new SolidBrush(on ? Ink : grey)) g.DrawString(said, small, ink, at, y + (h - small.GetHeight(g)) / 2, tight); spots.Add(new Spot { At = new Rectangle(at - Px(8), y, w + Px(16), h), Kind = Part.Foot, Text = c }); at -= Px(20); } y = beside ? back : y + h; break;
                            }
                        case Part.Line:
                            {
                                bool alone = last == null || last == Part.Mark || last == Part.Files && pieces.Count(q => q.Kind != Part.Files && q.Kind != Part.Line) == 0; if (!alone) { y += Px(14); if (real) using (var pen = new Pen(hair, thin)) g.DrawLine(pen, x, y, x + room, y); } else y += Px(last == null ? -10 : 2); int h = Px(alone ? 52 : 48); var r = new Rectangle(x, y, room - (ears ? Px(40) : 0), h); if (real && !typing) using (var ink = new SolidBrush(grey)) g.DrawString(Hint ?? p.Text, body, ink, x, y + (h - body.GetHeight(g)) / 2, tight); spots.Add(new Spot { At = r, Kind = Part.Line, Text = "写" });
                                if (ears) { var m = new Rectangle(x + room - Px(32), y + (h - Px(32)) / 2, Px(32), Px(32)); bool on = over != null && over.Text == "说话"; if (real) { if (on) Pill(g, m, 16 * k, faint, null, thin); Mic(g, m); } spots.Add(new Spot { At = m, Kind = Part.Line, Text = "说话" }); } y += h - Px(20); break;
                            }
                    }
                    if (p.Links.Count > 0) y = Doors(g, real, p, small, top, x + (p.Kind == Part.Point ? Px(p.Several.Length > 0 && p.Several[0].Length > 0 ? 22 : 16) : 0), y);
                    last = p.Kind;
                }
            return y + Px(20);
        }

        /// <summary>Where the words above lead: the name of the site and a small arrow. The whole width can be pressed, and the words themselves when they lead to one place only, so that nobody has to aim.</summary>
        int Doors(Graphics g, bool real, Piece p, Font small, int top, int x, int y)
        {
            foreach (var u in p.Links)
            {
                int h = Px(24), n = spots.Count; string name = Host(u); bool on = over != null && over.Kind == Part.Link && over.File == u && over.Text == p.Text; var c = gone.Contains(u) && !on ? grey : blue; int most = width - Px(Pad) - x - Px(20); while (name.Length > 4 && Long(g, name, small) > most) name = name.TrimEnd('…').Substring(0, name.TrimEnd('…').Length - 1) + "…"; int w = (int)Math.Ceiling(Long(g, name, small));
                if (real) { using (var ink = new SolidBrush(c)) g.DrawString(name, small, ink, x, y + (h - small.GetHeight(g)) / 2, tight); using (var pen = new Pen(c, 1.15f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) { float ax = x + w + 6 * k, ay = y + h / 2f + 3.5f * k, d = 7 * k; g.DrawLine(pen, ax, ay, ax + d, ay - d); g.DrawLines(pen, new[] { new PointF(ax + d - 5 * k, ay - d), new PointF(ax + d, ay - d), new PointF(ax + d, ay - d + 5 * k) }); if (on) g.DrawLine(pen, x, y + h / 2f + small.GetHeight(g) / 2, x + w, y + h / 2f + small.GetHeight(g) / 2); } }
                spots.Add(new Spot { At = p.Links.Count == 1 ? new Rectangle(Px(Pad), top, width - 2 * Px(Pad), y + h - top) : new Rectangle(x - Px(4), y, width - Px(Pad) - x + Px(4), h), Kind = Part.Link, Text = p.Text, File = u, Number = n }); y += h;
            }
            return y;
        }

        void Mic(Graphics g, Rectangle at)
        {
            var old = g.Save(); g.TranslateTransform(at.X, at.Y); float z = at.Width / 32f; g.ScaleTransform(z, z); var c = Listening ? Red : Ink; using (var pen = new Pen(c, 1.35f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                using (var p = new GraphicsPath()) { p.AddArc(13, 8, 6, 6, 180, 180); p.AddArc(13, 13, 6, 6, 0, 180); p.CloseFigure(); if (Listening) using (var f = new SolidBrush(Color.FromArgb((int)(60 + 195 * Math.Min(1, Level)), c))) g.FillPath(f, p); g.DrawPath(pen, p); } g.DrawArc(pen, 10, 10, 12, 12, 20, 140); g.DrawLine(pen, 16, 22, 16, 25);
            }
            g.Restore(old);
        }
        void Leaf(Graphics g, int x, int y, bool folder) { float z = k; using (var pen = new Pen(Ink, 1.1f * k) { LineJoin = LineJoin.Round }) using (var p = new GraphicsPath()) { if (folder) p.AddPolygon(new[] { new PointF(x, y + 3 * z), new PointF(x + 5 * z, y + 3 * z), new PointF(x + 7 * z, y + 5 * z), new PointF(x + 14 * z, y + 5 * z), new PointF(x + 14 * z, y + 14 * z), new PointF(x, y + 14 * z) }); else p.AddPolygon(new[] { new PointF(x + 1 * z, y + 1 * z), new PointF(x + 8 * z, y + 1 * z), new PointF(x + 12 * z, y + 5 * z), new PointF(x + 12 * z, y + 15 * z), new PointF(x + 1 * z, y + 15 * z) }); using (var b = new SolidBrush(folder ? Color.FromArgb(255, 214, 92) : Color.White)) g.FillPath(b, p); g.DrawPath(pen, p); if (!folder) g.DrawLines(pen, new[] { new PointF(x + 8 * z, y + 1 * z), new PointF(x + 8 * z, y + 5 * z), new PointF(x + 12 * z, y + 5 * z) }); } }
        void Twin(Graphics g, int x, int y, Color c) { using (var pen = new Pen(c, 1.15f * k)) { using (var p = Round(x + 4 * k, y, 9 * k, 11 * k, 2 * k)) g.DrawPath(pen, p); using (var p = Round(x, y + 4 * k, 9 * k, 11 * k, 2 * k)) { g.FillPath(Brushes.White, p); g.DrawPath(pen, p); } } }
        void Tick(Graphics g, int x, int y) { using (var pen = new Pen(blue, 1.8f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawLines(pen, new[] { new PointF(x, y + 7 * k), new PointF(x + 5 * k, y + 12 * k), new PointF(x + 13 * k, y + 3 * k) }); }

        // ---- where it stands ----
        Rectangle Place(int high)
        {
            var s = Screen.FromRectangle(ground).WorkingArea; if (aim.IsEmpty) { int left = Math.Max(s.X + Px(12), Math.Min(ground.X - Px(20), s.Right - width - Px(12))); return new Rectangle(left, Math.Min(ground.Y, s.Bottom) - Px(10) - high, width, high); }
            int gap = Px(30), h = Math.Min(full, Most()); right = aim.Right + gap + width < s.Right; bool leftish = !right && aim.X - gap - width > s.X; int x = right ? aim.Right + gap : leftish ? aim.X - gap - width : Math.Max(s.X + Px(12), Math.Min(aim.X, s.Right - width - Px(12))), y = right || leftish ? aim.Y + Math.Min(aim.Height / 2, Px(18)) : aim.Bottom + Px(Hill + 12); if (!right && !leftish && y + h > s.Bottom) y = aim.Y - h - Px(14);
            y = Math.Max(s.Y + Px(Hill + 4), Math.Min(y, s.Bottom - h - Px(12))); return new Rectangle(x, y, width, high);
        }
        /// <summary>Where the card with an answer is going to stand, as high as it can get.</summary>
        public Rectangle Usual(Rectangle from) { float z = Scale(this); var s = Screen.FromRectangle(from).WorkingArea; int w = (int)(Wide * z), edge = (int)(12 * z), high = Math.Min((int)(620 * z), s.Height - (int)(70 * z)), left = Math.Max(s.X + edge, Math.Min(from.X - (int)(20 * z), s.Right - w - edge)); return new Rectangle(left, Math.Min(from.Y, s.Bottom) - (int)(10 * z) - high, w, high); }
        /// <summary>Where the bird comes down when it flies to this card.</summary>
        public Point Landing() { using (var b = new Bitmap(4, 4)) using (var g = Graphics.FromImage(b)) full = Draw(g, false); var r = Place(Px(8)); return new Point(r.X + Px(20), r.Y - Px(35)); }
        public int BirdSize { get { return Px(44); } }

        void Paint9()
        {
            if (face == null || !Visible) return; var card = Place(Math.Max(Px(6), shown)); int hill = Px(Hill), lead = aim.IsEmpty ? 0 : Px(26); bool wired = !aim.IsEmpty && (right ? card.X > aim.Right : card.Right < aim.X); if (!wired) lead = 0; var all = new Rectangle(card.X - (right ? lead : 0), card.Y - hill, card.Width + lead, card.Height + hill + 1); float thin = 1.15f * k;
            using (var b = new Bitmap(all.Width, all.Height, PixelFormat.Format32bppPArgb))
            {
                int cx = card.X - all.X; using (var g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias; using (var p = Round(cx + thin / 2, hill + thin / 2, card.Width - thin, Math.Max(2, card.Height - thin), Math.Min(14 * k, Math.Max(1, card.Height / 2f - 1))))
                    {
                        g.FillPath(Brushes.White, p); var old = g.Save(); g.SetClip(p); g.DrawImage(face, new Rectangle(cx, hill, width, card.Height), new Rectangle(0, scroll, width, card.Height), GraphicsUnit.Pixel); g.Restore(old); using (var pen = new Pen(Ink, thin)) g.DrawPath(pen, p);
                    }
                    if (wired) { using (var pen = new Pen(Ink, thin)) g.DrawLine(pen, right ? 0 : cx + card.Width - 14 * k, hill + thin / 2, right ? cx + 14 * k : all.Width, hill + thin / 2); using (var dot = new SolidBrush(Red)) g.FillEllipse(dot, right ? 0 : all.Width - Px(7), hill - Px(3), Px(7), Px(7)); }
                    if (over != null && over.Text == "关" || pieces.Any(p => p.Kind == Part.Head)) using (var pen = new Pen(over != null && over.Text == "关" ? Ink : Color.FromArgb(178, 178, 186), 1.25f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { float ex = cx + card.Width - 22 * k, ey = hill + 14 * k, d = 7.5f * k; if (card.Height > Px(40)) { g.DrawLine(pen, ex, ey, ex + d, ey + d); g.DrawLine(pen, ex + d, ey, ex, ey + d); } }
                    float z = (aim.IsEmpty ? 28 + 16 * Math.Min(1f, shown / (90f * k)) : 44) * k; Bird.Sit(g, cx + 20 * k + (44 * k - z) * 0.3f, hill + thin / 2 - 0.8f * z, z, tilt);
                }
                Put(b, all.X, all.Y); OnTop();
            }
            origin = new Point(card.X, card.Y); Stands = Whole; var l = spots.FirstOrDefault(s => s.Kind == Part.Line && s.Text == "写"); LineAt = l == null || shown < full - 2 ? Rectangle.Empty : new Rectangle(card.X + l.At.X, card.Y + l.At.Y - scroll, l.At.Width, l.At.Height); var f = Placed; if (f != null) f();
        }
        Point origin; public event Action Placed; public Rectangle Whole { get { return Visible ? new Rectangle(origin.X, origin.Y - Px(Hill), width, shown + Px(Hill)) : Rectangle.Empty; } }
        public void Typing(bool on) { if (typing == on) return; typing = on; if (Visible) Lay(); }
        public void Refresh9() { if (Visible) Lay(); }

        // ---- for those who cannot see it: everything that is said and everything that can be pressed ----
        protected override AccessibleObject CreateAccessibilityInstance() { return new Whole1(this); }
        sealed class Whole1 : ControlAccessibleObject
        {
            readonly Slip slip; public Whole1(Slip s) : base(s) { slip = s; } public override string Name { get { return slip.Words.Length > 0 ? slip.Words : "燕子"; } set { } } public override AccessibleRole Role { get { return AccessibleRole.Alert; } }
            public override int GetChildCount() { return slip.spots.Count; } public override AccessibleObject GetChild(int i) { var s = slip.spots.Skip(Math.Max(0, i)).FirstOrDefault(); return s == null ? null : new Place1(slip, this, s); }
        }
        sealed class Place1 : AccessibleObject
        {
            readonly Slip slip; readonly AccessibleObject whole; readonly Spot spot; public Place1(Slip s, AccessibleObject w, Spot p) { slip = s; whole = w; spot = p; } public override string Name { get { return spot.Kind == Part.Link ? "打开 " + (spot.Text.Length > 0 ? spot.Text + "，" : "") + Host(spot.File) : spot.Text == "写" ? slip.pieces.Where(p => p.Kind == Part.Line).Select(p => p.Text).FirstOrDefault() ?? spot.Text : spot.Text; } set { } } public override AccessibleObject Parent { get { return whole; } } public override AccessibleRole Role { get { return AccessibleRole.PushButton; } } public override AccessibleStates State { get { return AccessibleStates.Focusable; } }
            public override Rectangle Bounds { get { var r = spot.At; var o = slip.origin; r.Offset(o.X, o.Y - slip.scroll); return r; } } public override string DefaultAction { get { return "按"; } } public override void DoDefaultAction() { slip.Press(spot); }
        }

        // ---- the hand on it ----
        Spot Under(Point screen) { var p = new Point(screen.X - origin.X, screen.Y - origin.Y); if (p.Y < 0) return p.X > Px(14) && p.X < Px(70) ? new Spot { Text = "关" } : null; if (p.X > width - Px(34) && p.Y < Px(34) && pieces.Any(x => x.Kind == Part.Head)) return new Spot { Text = "关" }; p.Y += scroll; return spots.LastOrDefault(s => s.At.Contains(p)); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!Visible) return; var p = Cursor.Position; if (held != null && held.File != null && held.Kind != Part.Link && (Math.Abs(p.X - pressed.X) > 6 || Math.Abs(p.Y - pressed.Y) > 6)) { var f = held.File; held = null; if (File.Exists(f) || Directory.Exists(f)) { var d = new DataObject(); d.SetFileDropList(new StringCollection { f }); Ours = true; try { DoDragDrop(d, DragDropEffects.Copy | DragDropEffects.Link); } finally { Ours = false; } } return; }       // the file is taken right off the card
            var was = over; over = Under(p); Cursor = over == null ? Cursors.Default : over.Kind == Part.Line && over.Text == "写" ? Cursors.IBeam : Cursors.Hand; if ((was == null) != (over == null) || was != null && over != null && (was.Text != over.Text || was.Kind != over.Kind || was.File != over.File || was.Number != over.Number)) Lay();
        }
        protected override void OnMouseLeave(EventArgs e) { if (over != null) { over = null; if (Visible) Lay(); } }       // a card that has gone does not come back, empty, because the mouse has left it
        protected override void OnMouseDown(MouseEventArgs e) { pressed = Cursor.Position; held = Under(pressed); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            var s = held; held = null; if (s == null || e.Button != MouseButtons.Left) return; var now = Under(Cursor.Position); if (now == null || now.Text != s.Text || now.Kind != s.Kind || now.File != s.File) return; Press(s);
        }

        void Press(Spot s)
        {
            if (s.Kind == Part.Link) { Uri u; if (Uri.TryCreate(s.File, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https")) try { using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true })) { } gone.Add(s.File); Lay(); } catch (System.ComponentModel.Win32Exception) { } return; }
            if (s.Kind == Part.Choices || s.Kind == Part.Next) { var f = Chosen; if (f != null) f(s.Text); } else if (s.Kind == Part.Files) { if (picking) { var f = Unpicked; if (f != null) f(s.File); } else try { System.Diagnostics.Process.Start(s.File); } catch (System.ComponentModel.Win32Exception) { } catch (FileNotFoundException) { } } else if (s.Kind == Part.Quote) { Copy(s.Text); copied = s.Text; Lay(); } else { if (s.Text == "复制") { Copy(Words); copied = ""; Lay(); return; } var f = Clicked; if (f != null) f(s.Text); }
        }
        public bool picking;      // the files on it are ones that were handed over: a press takes one off again
        static void Copy(string text) { for (int i = 0; i < 3; i++) try { Clipboard.SetText(text.Replace("\n", "\r\n")); return; } catch (ExternalException) { System.Threading.Thread.Sleep(60); } }
        protected override void OnMouseWheel(MouseEventArgs e) { Wheel(e.Delta); }
        public void Wheel(int d) { int most = Math.Max(0, full - shown); int to = Math.Max(0, Math.Min(most, scroll - d / 2)); if (to != scroll) { scroll = to; Paint9(); } }
        /// <summary>The choice with this number, or null.</summary>
        public string Choice(int n) { var c = pieces.FirstOrDefault(p => p.Kind == Part.Choices); return c == null || n < 0 || n >= c.Several.Length ? null : c.Several[n]; }
    }

    /// <summary>The field itself. Whatever is pasted is looked at first: a field of one line would keep only the first line of it, and nothing of a file or a picture.</summary>
    sealed class Box : TextBox { public Func<bool> Pasting = () => false; protected override void WndProc(ref Message m) { if (m.Msg == 0x302 && Pasting()) return; base.WndProc(ref m); } }

    /// <summary>The line to type in, on the card. It is a window of its own, because words can only be typed into one.</summary>
    sealed class Line : Form
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l);
        [DllImport("user32.dll")] static extern IntPtr GetFocus(); [DllImport("user32.dll")] static extern IntPtr SetFocus(IntPtr h);
        readonly Box box = new Box { BorderStyle = BorderStyle.None, ForeColor = Layer.Ink, BackColor = Color.White }; readonly System.Windows.Forms.Timer settle = new System.Windows.Forms.Timer { Interval = 50 }; int tries; public bool Opening { get; private set; }
        public event Action<string> Said; public event Action Parted, Escaped; public event Action<int> Numbered; string cue = "";

        public Line()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true; BackColor = Color.White; KeyPreview = true; AccessibleName = "燕子"; AutoScaleMode = AutoScaleMode.None; Controls.Add(box);
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; var f = Escaped; if (f != null) f(); return; } string t = box.Text.Trim(); if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; if (t.Length > 0) { box.Text = ""; var f = Said; if (f != null) f(t); } else { var f = Numbered; if (f != null) f(0); } }
                else if (t.Length == 0 && e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D4 && !e.Shift) { var f = Numbered; if (f != null && f.GetInvocationList().Length > 0) { asked = e.KeyCode - Keys.D1; } }
            };
            box.KeyPress += (s, e) => { if (asked >= 0) { int n = asked; asked = -1; if (Takes(n)) { e.Handled = true; Numbered(n); } } }; Deactivate += delegate { if (!Opening && Visible) { var f = Parted; if (f != null) f(); } };
            // Windows hands the focus over in its own time, sometimes to the window and not to the line in it.
            settle.Tick += delegate
            {
                bool ours = Native.GetForegroundWindow() == Handle; if (!Visible || ++tries > 8) { settle.Stop(); Opening = false; if (Visible && !ours) { var f = Parted; if (f != null) f(); } return; }
                if (!ours || GetFocus() != box.Handle) { Windows.Raise(Handle); SetFocus(box.Handle); } else if (!locked) locked = Native.LockSetForegroundWindow(1);
            };
        }
        bool locked;       // while they are writing, a program that is just starting does not take the keyboard from them
        protected override void SetVisibleCore(bool value) { if (!value && locked) { locked = false; Native.LockSetForegroundWindow(2); } base.SetVisibleCore(value); }
        int asked = -1; public Func<int, bool> Takes = n => false; public Func<bool> Pasted { set { box.Pasting = value; } }
        /// <summary>What is written there is not to be seen: only dots.</summary>
        public bool Secret { set { if (box.UseSystemPasswordChar == value) return; box.UseSystemPasswordChar = value; cue = ""; } }
        public void Insert(string words) { box.SelectedText = words; }
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x80; return c; } }
        public string Typed { get { return box.Text; } set { box.Text = value; box.SelectionStart = value.Length; } }

        public void Open(Rectangle at, string hint) { float k = Layer.Scale(this); box.Font = new Font("Microsoft YaHei UI", 14 * k, FontStyle.Regular, GraphicsUnit.Pixel); cue = hint; Lie(at); SendMessage(box.Handle, 0x1501, new IntPtr(1), cue); Opening = true; ActiveControl = box; Show(); Windows.Raise(Handle); Activate(); box.Focus(); tries = 0; settle.Start(); }
        /// <summary>A window has come up by itself and taken the keyboard while they were writing here: back to the line, with all that stands in it.</summary>
        public void Again() { if (!Visible || Opening) return; Opening = true; Windows.Raise(Handle); Activate(); box.Focus(); tries = 0; settle.Start(); }
        public void Cue(string hint) { if (hint == cue) return; cue = hint; SendMessage(box.Handle, 0x1501, new IntPtr(1), cue); }
        /// <summary>The card has moved: the line goes with it.</summary>
        public void Lie(Rectangle at) { int h = box.PreferredHeight; Bounds = new Rectangle(at.X, at.Y + (at.Height - h) / 2, at.Width, h); box.SetBounds(0, 0, at.Width, h); }
    }

    /// <summary>The bird on its way from one place to another, along a bow, with its wings beating.</summary>
    sealed class Flight : Layer
    {
        readonly System.Windows.Forms.Timer beat = new System.Windows.Forms.Timer { Interval = 15 }; PointF a, b, c; int size, small, large; long from, time; Action then;
        public Flight() { beat.Tick += delegate { Step(); }; }
        public Rectangle At { get { return Visible ? Bounds9 : Rectangle.Empty; } } Rectangle Bounds9;
        public void Go(Point start, int smaller, Point end, int larger, Action then)
        {
            small = smaller; large = larger; a = start; b = end; double far = Math.Sqrt(Math.Pow(end.X - start.X, 2) + Math.Pow(end.Y - start.Y, 2)); time = (long)Math.Min(820, 260 + far * 0.42); c = new PointF((a.X + b.X) / 2, Math.Min(a.Y, b.Y) - (float)Math.Min(180, far * 0.22)); from = Clock.Ms; this.then = then; if (!Visible) Show(); Step(); beat.Start();
        }
        void Step()
        {
            double t = Math.Min(1, (Clock.Ms - from) / (double)time), e = t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2; float x = (float)((1 - e) * (1 - e) * a.X + 2 * (1 - e) * e * c.X + e * e * b.X), y = (float)((1 - e) * (1 - e) * a.Y + 2 * (1 - e) * e * c.Y + e * e * b.Y); bool up = (Clock.Ms - from) / 85 % 2 == 0; size = (int)(small + (large - small) * e); Bounds9 = new Rectangle((int)x, (int)y, size + 4, size + 4);
            using (var p = new Bitmap(size + 4, size + 4, PixelFormat.Format32bppPArgb)) { using (var g = Graphics.FromImage(p)) { if (b.X < a.X - 40) { g.TranslateTransform(size + 4, 0); g.ScaleTransform(-1, 1); } Bird.Draw(g, 2, 2, size, up); } Put(p, (int)x, (int)y); OnTop(); } if (t >= 1) { beat.Stop(); var f = then; then = null; if (f != null) f(); Hide(); }
        }
    }
}
