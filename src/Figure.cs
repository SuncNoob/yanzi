using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>
    /// The drawing beside a lesson: curves, points, lines, circles and angles, written one to a line. What a step adds is drawn in red, what was there before in ink. Before anybody sees it, the program measures it:
    /// an angle that is said to be 60° and is drawn with 48° is sent back.
    /// </summary>
    sealed class Figure
    {
        sealed class Mark { public string What; public string[] Of = new string[0]; public string Text = "", Word = ""; public double From, To, R; public int Step; }
        readonly List<Mark> all = new List<Mark>(); readonly Dictionary<string, PointF> points = new Dictionary<string, PointF>(), expected = new Dictionary<string, PointF>(); bool axes;
        static readonly Color ink = Layer.Ink, red = Layer.Red, blue = Color.FromArgb(29, 79, 227), faint = Color.FromArgb(222, 222, 228);
        static readonly Regex curve = new Regex(@"^(?:函数|曲线)\s*(?:[A-Za-z]\s*(?:\(\s*[xtuv]\s*\))?\s*[=＝]\s*)?(?<f>.+?)\s*(?:从|在)\s*(?<a>\S+)\s*(?:到|至)\s*(?<b>\S+)$"), spot = new Regex(@"^点\s*(?<n>[A-Za-z][A-Za-z0-9'′]?)\s*[(（]?\s*(?<x>[^,，\s]+)\s*[,，\s]\s*(?<y>[^)）\s]+)\s*[)）]?$"),
            made = new Regex(@"^点\s*(?<n>[A-Za-z][A-Za-z0-9'′]?)\s*(?:是|为|=|＝|:|：)?\s*(?<k>垂足|中点|交点)\s*(?<p>[A-Za-z].*)$"), joined = new Regex(@"^(?<k>线段?|虚线|向量|多边形|三角形|四边形|涂|直角)\s*(?<p>[A-Za-z].*)$"), round = new Regex(@"^圆\s*(?<o>[A-Za-z][0-9'′]?)\s+(?:半径\s*)?(?<r>\S+)$"), corner = new Regex(@"^角\s*(?<p>[A-Za-z][0-9'′]?\s*[A-Za-z][0-9'′]?\s*[A-Za-z][0-9'′]?)\s*(?<t>.*)$"), label = new Regex(@"^标\s*(?<p>[A-Za-z][0-9'′]?\s*[A-Za-z][0-9'′]?)\s+(?<t>.+)$"), upright = new Regex(@"^(?:竖线|直线)\s*x\s*[=＝]\s*(?<v>\S+)$"), level = new Regex(@"^(?:横线|直线)\s*y\s*[=＝]\s*(?<v>\S+)$"), letter = new Regex(@"[A-Za-z][0-9'′]?");
        public bool Any { get { return all.Count > 0; } }

        static readonly Regex ends11 = new Regex(@"^(?:线段?|虚线|向量|多边形|三角形|四边形|涂)\s*[(（]?\s*[-−]?\d");       // 线 1,5 2,18: neither end has a name
        static readonly Regex piece = new Regex(@"^(?:坐标系|(?:函数|曲线)\s.+[从在]\s*\S+\s*[到至]\s*\S+|点\s*[A-Za-z][0-9'′]?\s*(?:[(（]?\s*[-−]?\d|(?:垂足|中点|交点)\s*[A-Z])[^\u3400-\u9fff]*|(?:线段?|虚线|向量|涂|直角|(?:直角)?三角形|四边形|多边形)(?:\s*[A-Z][0-9'′]?){1,8}|圆\s*[A-Z]\s+(?:半径\s*)?[\d.]+|角(?:\s*[A-Z]){3}\s*\d*\s*[°度]?|标\s*[A-Z]\s*[A-Z]\s+\S{1,12}|[竖横]线\s*[xy]\s*=\s*\S+)$");
        /// <summary>Whether a whole line is drawing and nothing else, though the word for it is missing at its head.</summary>
        public static bool Reads(string line) { var parts = line.Split('；', ';').Select(x => x.Trim()).Where(x => x.Length > 0).ToList(); return parts.Count > 0 && parts.All(x => piece.IsMatch(x)); }
        /// <summary>A point that is written down further on. A line that needs it earlier finds it here.</summary>
        public void Expect(string line) { var m = spot.Match(line.Trim()); double x, y; if (m.Success && !expected.ContainsKey(m.Groups["n"].Value) && Sum.Try(m.Groups["x"].Value, null, out x) && Sum.Try(m.Groups["y"].Value, null, out y)) expected[m.Groups["n"].Value] = new PointF((float)x, (float)y); }
        /// <summary>Whether the line puts a point somewhere else than it was: then another drawing begins, and the pages before keep theirs.</summary>
        public bool Moves(string line) { var m = spot.Match(line.Trim()); double x, y; PointF p; return m.Success && points.TryGetValue(m.Groups["n"].Value, out p) && Sum.Try(m.Groups["x"].Value, null, out x) && Sum.Try(m.Groups["y"].Value, null, out y) && Math.Abs(p.X - x) + Math.Abs(p.Y - y) > 0.001; }

        /// <summary>One line of the drawing. step: which step of the lesson it belongs to. Throws a Miss when it cannot be drawn.</summary>
        public void Add(string line, int step)
        {
            line = Regex.Replace(line.Trim(), @"^(?:Rt\s*[△Δ]|[△Δ]|(?:等腰|等边|正|锐角|钝角)三角形)\s*(?=[A-Za-z])", "三角形 "); line = Regex.Replace(line, @"^(?:平行四边形|正方形|长方形|矩形|菱形|梯形|五边形|六边形)\s*(?=[A-Za-z])", "四边形 "); if (line.Length == 0) return;
            var square = Regex.Match(line, @"^(?:直角三角形|Rt三角形)\s*(?<p>[A-Za-z].*)$"); if (square.Success) { Add("三角形 " + square.Groups["p"].Value, step); Add("直角 " + square.Groups["p"].Value, step); return; }
            var alone = Regex.Match(line, @"^直角\s*(?<p>[A-Za-z][0-9'′]?)$"); if (alone.Success) { string o = alone.Groups["p"].Value; var ring = all.Where(x => x.What == "多边形" && x.Of.Contains(o)).Select(x => x.Of).FirstOrDefault(); if (ring != null) { int k = Array.IndexOf(ring, o); line = "直角 " + ring[(k + ring.Length - 1) % ring.Length] + " " + o + " " + ring[(k + 1) % ring.Length]; } }
            if (Regex.IsMatch(line, "^坐标系?$")) { axes = true; return; } Match m = curve.Match(line);
            if (m.Success) { string drawn11 = m.Groups["f"].Value; if (!Regex.IsMatch(drawn11, "(?<![A-Za-z])x|x(?![A-Za-z])")) { const string alone11 = "(?=e\\^|ln|lg|sin|cos|[^A-Za-z]|$)"; var free = Regex.Matches(drawn11, "(?<![A-Za-z])[tuv]" + alone11).Cast<Match>().Select(q => q.Value).Distinct().ToList(); if (free.Count == 1) drawn11 = Regex.Replace(drawn11, "(?<![A-Za-z])" + free[0] + alone11, "x"); } /* te^t-4t+1 is drawn over x; with two letters nobody knows which */ var c = new Mark { What = "函数", Text = drawn11, From = Sum.Of(m.Groups["a"].Value), To = Sum.Of(m.Groups["b"].Value), Step = step }; if (c.To <= c.From) throw new Miss("图里的「" + line + "」左右两头写反了"); double v; int good = 0; for (int n = 1; n < 20; n++) if (Sum.Try(c.Text, new Dictionary<string, double> { { "x", c.From + (c.To - c.From) * n / 20 } }, out v)) good++; if (good == 0) { Sum.Of(c.Text, new Dictionary<string, double> { { "x", (c.From + c.To) / 2 } }); throw new Miss("图里的「" + line + "」在这一段上没有值"); } all.Add(c); axes = true; return; }
            m = spot.Match(line); if (m.Success) { var p = new PointF((float)Sum.Of(m.Groups["x"].Value), (float)Sum.Of(m.Groups["y"].Value)); points[m.Groups["n"].Value] = p; all.Add(new Mark { What = "点", Of = new[] { m.Groups["n"].Value }, Step = step }); return; }
            m = made.Match(line); if (m.Success)
            {
                string k = m.Groups["k"].Value; var of = Named(m.Groups["p"].Value, k == "中点" ? 2 : k == "垂足" ? 3 : 4, line, step).Select(p => points[p]).ToArray(); PointF at; if (k == "中点") at = new PointF((of[0].X + of[1].X) / 2, (of[0].Y + of[1].Y) / 2);
                else { PointF a = k == "垂足" ? of[1] : of[0], b = k == "垂足" ? of[2] : of[1]; double ux = b.X - a.X, uy = b.Y - a.Y, t; if (k == "垂足") { double l = ux * ux + uy * uy; if (l < 1e-9) throw new Miss("图里的「" + line + "」那条边的两头是同一点"); t = ((of[0].X - a.X) * ux + (of[0].Y - a.Y) * uy) / l; } else { double vx = of[3].X - of[2].X, vy = of[3].Y - of[2].Y, d = ux * vy - uy * vx; if (Math.Abs(d) < 1e-9) throw new Miss("图里的「" + line + "」两条线是平行的，没有交点"); t = ((of[2].X - a.X) * vy - (of[2].Y - a.Y) * vx) / d; } at = new PointF((float)(a.X + t * ux), (float)(a.Y + t * uy)); }
                points[m.Groups["n"].Value] = at; all.Add(new Mark { What = "点", Of = new[] { m.Groups["n"].Value }, Step = step }); return;
            }
            m = upright.Match(line); if (m.Success) { all.Add(new Mark { What = "竖", R = Sum.Of(m.Groups["v"].Value), Step = step }); axes = true; return; } m = level.Match(line); if (m.Success) { all.Add(new Mark { What = "横", R = Sum.Of(m.Groups["v"].Value), Step = step }); axes = true; return; }
            m = round.Match(line); if (m.Success) { all.Add(new Mark { What = "圆", Of = Named(m.Groups["o"].Value, 1, line, step), R = Sum.Of(m.Groups["r"].Value), Step = step }); return; }
            m = corner.Match(line); if (m.Success)
            {
                var of = Named(m.Groups["p"].Value, 3, line, step); string t = m.Groups["t"].Value.Trim(); var said = Regex.Match(t.Replace("$", "").Replace("^\\circ", "°").Replace("^{\\circ}", "°").Replace("\\circ", "°"), @"^(\d+(?:\.\d+)?)\s*(?:°|度)$"); if (said.Success) Turn(of, double.Parse(said.Groups[1].Value, CultureInfo.InvariantCulture)); double real = Angle(points[of[0]], points[of[1]], points[of[2]]); if (said.Success) { double v = double.Parse(said.Groups[1].Value, CultureInfo.InvariantCulture); if (Math.Abs(v - real) > 2.5) throw new Miss("图里 ∠" + string.Join("", of) + " 写的是 " + said.Groups[1].Value + "°，按点的位置画出来却是 " + real.ToString("0", CultureInfo.InvariantCulture) + "°。把点的坐标改对"); t = said.Groups[1].Value + "°"; } all.Add(new Mark { What = "角", Of = of, Text = t, Step = step }); return;
            }
            m = label.Match(line); if (m.Success) { var one = new Mark { What = "标", Of = Named(m.Groups["p"].Value, 2, line, step), Text = m.Groups["t"].Value.Trim(), Step = step }; all.Add(one); try { Scale(); } catch (Miss) { all.Remove(one); throw; } return; }
            m = joined.Match(line); if (m.Success && m.Groups["k"].Value != "直角" || ends11.IsMatch(line)) line = Regex.Replace(line, @"[(（]?\s*(?<![A-Za-z\d.])([-−]?\d+(?:\.\d+)?)\s*[,，]\s*([-−]?\d+(?:\.\d+)?)\s*[)）]?", x => { string n = null; for (int i = 0; i < 100 && n == null; i++) { string t = (char)('q' + i / 10) + (i % 10).ToString(); if (!points.ContainsKey(t)) n = t; } points[n] = new PointF((float)Sum.Of(x.Groups[1].Value), (float)Sum.Of(x.Groups[2].Value)); return " " + n + " "; });       // 「虚线 A -1,0」: the other end has no name
            m = joined.Match(line); if (m.Success) { string k = m.Groups["k"].Value; var of = Named(m.Groups["p"].Value, k == "直角" || k == "三角形" ? 3 : 2, line, step); if (k == "直角") { Turn(of, 90); double real = Angle(points[of[0]], points[of[1]], points[of[2]]); if (Math.Abs(real - 90) > 1.5) throw new Miss("图里 ∠" + string.Join("", of) + " 写的是直角，按点的位置画出来却是 " + real.ToString("0", CultureInfo.InvariantCulture) + "°。把点的坐标改对"); } all.Add(new Mark { What = k == "线段" ? "线" : k == "三角形" || k == "四边形" ? "多边形" : k, Of = of, Step = step }); return; }
            throw new Miss("图里的「" + line + "」看不懂。能写的有：函数 x^2-4x+3 从 -1 到 5；点 A 1,0；线 A B；虚线 A H；点 H 垂足 C A B；点 M 中点 A B；点 P 交点 A B C D；圆 O 3；三角形 A B C；涂 A B C；角 A B C 60°；直角 A B C；标 A B 5 cm；竖线 x=2");
        }
        /// <summary>「直角 C A B」 with the corner in the wrong place of the three: when exactly one of the others fits, that is the one that is meant.</summary>
        void Turn(string[] of, double said)
        {
            Func<int, double> off = n => Math.Abs(Angle(points[of[(n + 1) % 3]], points[of[n]], points[of[(n + 2) % 3]]) - said); if (off(1) <= 2.5) return; bool first = off(0) <= 1.5, last = off(2) <= 1.5; if (first == last) return; int k = first ? 0 : 2; string o = of[k]; of[k] = of[1]; of[1] = o;
        }
        string[] Named(string t, int least, string line, int step) { var of = letter.Matches(t).Cast<Match>().Select(m => m.Value).ToArray(); if (of.Length < least) throw new Miss("图里的「" + line + "」少写了点"); foreach (var p in of) if (!points.ContainsKey(p) && expected.ContainsKey(p)) { points[p] = expected[p]; all.Add(new Mark { What = "点", Of = new[] { p }, Step = step }); } foreach (var p in of) if (!points.ContainsKey(p)) throw new Miss("图里的「" + line + "」用到的点 " + p + " 还没有写在哪。前面先写一行 点 " + p + " 1,2"); return of; }
        static double Angle(PointF a, PointF o, PointF b) { double u = Math.Atan2(a.Y - o.Y, a.X - o.X) - Math.Atan2(b.Y - o.Y, b.X - o.X); u = Math.Abs(u) * 180 / Math.PI; return u > 180 ? 360 - u : u; }
        /// <summary>Lengths that are written on the lines must stand to each other as the lines do.</summary>
        void Scale()
        {
            var l = new List<Tuple<Mark, double, double>>(); foreach (var m in all.Where(x => x.What == "标")) { var n = Regex.Match(m.Text.Replace("$", ""), @"^(?<v>[\d.]+(?:\\sqrt\{?\d+\}?|√\d+)?|\\sqrt\{\d+\}|√\d+)\s*(?:cm|m|mm|km|厘米|米|分米)?$"); double v; if (n.Success && Sum.Try(n.Groups["v"].Value, null, out v) && v > 0) { PointF a = points[m.Of[0]], b = points[m.Of[1]]; l.Add(Tuple.Create(m, v, Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)))); } }
            for (int n = 1; n < l.Count; n++) { double one = l[0].Item3 / l[0].Item2, two = l[n].Item3 / l[n].Item2; if (one > 0 && Math.Abs(two / one - 1) > 0.05) throw new Miss("图里 " + string.Join("", l[0].Item1.Of) + " 标 " + l[0].Item1.Text + "、" + string.Join("", l[n].Item1.Of) + " 标 " + l[n].Item1.Text + "，可是按点的位置，两条线的长短不是这个比例。把点的坐标改对"); }
        }

        /// <summary>The drawing as it stands at one step.</summary>
        public Bitmap Draw(int width, float k, int step)
        {
            var now = all.Where(m => m.Step <= step).ToList(); if (now.Count == 0) return null; var xs = new List<double>(); var ys = new List<double>(); var used = new HashSet<string>(now.SelectMany(m => m.Of)); foreach (var p in used) { xs.Add(points[p].X); ys.Add(points[p].Y); } foreach (var c in now.Where(m => m.What == "圆")) { var o = points[c.Of[0]]; xs.Add(o.X - c.R); xs.Add(o.X + c.R); ys.Add(o.Y - c.R); ys.Add(o.Y + c.R); }
            bool curves = now.Any(m => m.What == "函数"); foreach (var c in all.Where(m => m.What == "函数")) { xs.Add(c.From); xs.Add(c.To); } foreach (var c in now.Where(m => m.What == "竖")) xs.Add(c.R); foreach (var c in now.Where(m => m.What == "横")) ys.Add(c.R); if (xs.Count == 0) return null; double x0 = xs.Min(), x1 = xs.Max(); if (x1 - x0 < 1e-9) { x0 -= 1; x1 += 1; }
            if (curves) { double most = (x1 - x0) * 1.6; var v = new List<double>(); foreach (var c in all.Where(m => m.What == "函数")) for (int n = 0; n <= 80; n++) { double y; if (Sum.Try(c.Text, new Dictionary<string, double> { { "x", c.From + (c.To - c.From) * n / 80 } }, out y)) v.Add(y); } v.Sort(); double mid = ys.Count > 0 ? ys.Average() : v[v.Count / 2]; double lo = v[0], hi = v[v.Count - 1]; if (hi - lo > most) { lo = Math.Max(lo, mid - most / 2); hi = Math.Min(hi, mid + most / 2); if (v.Count(y => y >= lo && y <= hi) < v.Count / 3) { lo = v[0]; hi = v[v.Count - 1]; } } ys.Add(lo); ys.Add(hi); ys.Add(0); }
            if (axes) { xs.Add(0); if (x0 > 0 && x0 < (x1 - x0) * 1.5) x0 = 0; if (x1 < 0 && -x1 < (x1 - x0) * 1.5) x1 = 0; } if (ys.Count == 0) { ys.Add(-1); ys.Add(1); } double y0 = ys.Min(), y1 = ys.Max(); if (y1 - y0 < 1e-9) { y0 -= 1; y1 += 1; } float pad = 26 * k; double wide = x1 - x0, high = y1 - y0, sx = (width - 2 * pad) / wide, sy = sx, roof = 210 * k; if (curves && high * sy > roof || high * sy < 70 * k && curves) sy = Math.Min(roof, Math.Max(110 * k, high * sy)) / high; else if (high * sy > 230 * k) sx = sy = 230 * k / high; int h = (int)(high * sy + 2 * pad); float left = (float)((width - wide * sx) / 2);
            Func<double, double, PointF> to = (x, y) => new PointF((float)(left + (x - x0) * sx), (float)(pad + (y1 - y) * sy)); var b = new Bitmap(width, Math.Max(8, h), PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(b)) using (var type = new Font("Microsoft YaHei UI", 12.5f * k, GraphicsUnit.Pixel)) using (var small = new Font("Microsoft YaHei UI", 10.5f * k, GraphicsUnit.Pixel))
            {
                g.Clear(Color.White); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; float thin = 1.3f * k; if (axes) Axes(g, to, x0, x1, y0, y1, small, k, b.Width, h);
                foreach (var m in now.Where(x => x.What == "涂")) using (var f = new SolidBrush(Color.FromArgb(34, m.Step == step && step > 0 ? red : blue))) g.FillPolygon(f, m.Of.Select(p => to(points[p].X, points[p].Y)).ToArray());
                foreach (var m in now)
                {
                    var c = m.Step == step && step > 0 ? red : m.What == "函数" ? blue : ink; Func<int, PointF> at = n => to(points[m.Of[n]].X, points[m.Of[n]].Y); using (var pen = new Pen(c, m.What == "函数" ? 2f * k : thin) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                        switch (m.What)
                        {
                            case "函数": { var part = new List<PointF>(); Action flush = () => { if (part.Count > 1) g.DrawLines(pen, part.ToArray()); part.Clear(); }; double room = (y1 - y0) * 0.04; for (int n = 0; n <= 360; n++) { double x = m.From + (m.To - m.From) * n / 360, y; if (!Sum.Try(m.Text, new Dictionary<string, double> { { "x", x } }, out y) || y < y0 - room || y > y1 + room) { flush(); continue; } var p = to(x, y); if (part.Count > 0 && Math.Abs(p.Y - part[part.Count - 1].Y) > h * 0.7) flush(); part.Add(p); } flush(); break; }
                            case "线": case "多边形": case "虚线": if (m.What == "虚线") pen.DashPattern = new[] { 4f, 3.4f }; for (int n = 0; n + 1 < m.Of.Length; n++) g.DrawLine(pen, at(n), at(n + 1)); if (m.What == "多边形") g.DrawLine(pen, at(m.Of.Length - 1), at(0)); break;
                            case "向量": using (var tip = new AdjustableArrowCap(3.4f, 4.2f)) { pen.CustomEndCap = tip; g.DrawLine(pen, at(0), at(1)); } break;
                            case "圆": { var o = at(0); g.DrawEllipse(pen, o.X - (float)(m.R * sx), o.Y - (float)(m.R * sy), (float)(2 * m.R * sx), (float)(2 * m.R * sy)); break; }
                            case "竖": pen.DashPattern = new[] { 4f, 3.4f }; g.DrawLine(pen, to(m.R, y0), to(m.R, y1)); break;
                            case "横": pen.DashPattern = new[] { 4f, 3.4f }; g.DrawLine(pen, to(x0, m.R), to(x1, m.R)); break;
                            case "角": case "直角":
                                {
                                    PointF a = at(0), o = at(1), e = at(2); double u = Math.Atan2(a.Y - o.Y, a.X - o.X), v = Math.Atan2(e.Y - o.Y, e.X - o.X), turn = v - u; while (turn > Math.PI) turn -= 2 * Math.PI; while (turn < -Math.PI) turn += 2 * Math.PI; float r = 17 * k; if (m.What == "直角") { float q = 9 * k; var p1 = new PointF(o.X + (float)Math.Cos(u) * q, o.Y + (float)Math.Sin(u) * q); var p3 = new PointF(o.X + (float)Math.Cos(v) * q, o.Y + (float)Math.Sin(v) * q); g.DrawLines(pen, new[] { p1, new PointF(p1.X + p3.X - o.X, p1.Y + p3.Y - o.Y), p3 }); break; }
                                    g.DrawArc(pen, o.X - r, o.Y - r, 2 * r, 2 * r, (float)(u * 180 / Math.PI), (float)(turn * 180 / Math.PI)); if (m.Text.Length > 0) { double w = u + turn / 2; float far = r + 13 * k; Word(g, m.Text, type, c, new PointF(o.X + (float)Math.Cos(w) * far, o.Y + (float)Math.Sin(w) * far), b.Width, h); } break;
                                }
                            case "标": { PointF a = at(0), e = at(1); var mid = new PointF((a.X + e.X) / 2, (a.Y + e.Y) / 2); double nx = -(e.Y - a.Y), ny = e.X - a.X, l = Math.Max(1, Math.Sqrt(nx * nx + ny * ny)); nx /= l; ny /= l; var heart = Heart(now, to); if ((mid.X + nx - heart.X) * nx + (mid.Y + ny - heart.Y) * ny < 0) { nx = -nx; ny = -ny; } float far = (float)(11 * k + Math.Abs(nx) * g.MeasureString(m.Text.Replace("$", ""), type).Width * 0.34); Word(g, m.Text, type, c, new PointF(mid.X + (float)nx * far, mid.Y + (float)ny * far), b.Width, h); break; }
                        }
                }
                var hub = Heart(now, to); foreach (var m in now.Where(x => x.What == "点")) { var c = m.Step == step && step > 0 ? red : ink; var p = to(points[m.Of[0]].X, points[m.Of[0]].Y); using (var f = new SolidBrush(c)) g.FillEllipse(f, p.X - 2.6f * k, p.Y - 2.6f * k, 5.2f * k, 5.2f * k); double dx = p.X - hub.X, dy = p.Y - hub.Y, l = Math.Sqrt(dx * dx + dy * dy); if (l < 1 || curves) { dx = 0.7; dy = -0.7; l = 1; } Word(g, m.Of[0], type, c, new PointF(p.X + (float)(dx / l * 13 * k), p.Y + (float)(dy / l * 13 * k)), b.Width, h); }
            }
            return b;
        }
        PointF Heart(List<Mark> now, Func<double, double, PointF> to) { var l = now.SelectMany(m => m.Of).Distinct().Select(p => to(points[p].X, points[p].Y)).ToList(); return l.Count == 0 ? new PointF() : new PointF(l.Average(p => p.X), l.Average(p => p.Y)); }
        /// <summary>Words with their middle at a place, on a little white ground, never beyond the edge.</summary>
        static void Word(Graphics g, string t, Font f, Color c, PointF at, int w, int h)
        {
            if (Tex.In(t)) { var box = Tex.Set(g, t.Replace("$", ""), f.Size * 1.05f, c); float x = Math.Max(1, Math.Min(w - box.W - 1, at.X - box.W / 2)), y = at.Y - (box.A + box.D) / 2; g.FillRectangle(Brushes.White, x, y, box.W, box.A + box.D); box.Put(g, x, y + box.A); return; }
            var s = g.MeasureString(t, f, 9999, StringFormat.GenericTypographic); float x1 = Math.Max(1, Math.Min(w - s.Width - 1, at.X - s.Width / 2)), y1 = Math.Max(0, Math.Min(h - s.Height, at.Y - s.Height / 2)); using (var ground = new SolidBrush(Color.FromArgb(210, 255, 255, 255))) g.FillRectangle(ground, x1 - 1, y1 + 1, s.Width + 2, s.Height - 2); using (var b = new SolidBrush(c)) g.DrawString(t, f, b, x1, y1, StringFormat.GenericTypographic);
        }
        static double Nice(double span) { double raw = span / 7, p = Math.Pow(10, Math.Floor(Math.Log10(raw))), m = raw / p; return (m < 1.5 ? 1 : m < 3.5 ? 2 : m < 7.5 ? 5 : 10) * p; }
        static void Axes(Graphics g, Func<double, double, PointF> to, double x0, double x1, double y0, double y1, Font f, float k, int w, int h)
        {
            using (var line = new Pen(Color.FromArgb(150, 150, 160), 1.1f * k)) using (var hair = new Pen(faint, 1)) using (var ink1 = new SolidBrush(Color.FromArgb(118, 118, 128))) using (var tip = new AdjustableArrowCap(3f, 4f))
            {
                double zx = Math.Max(x0, Math.Min(x1, 0)), zy = Math.Max(y0, Math.Min(y1, 0)), stepx = Nice(x1 - x0), stepy = Nice(y1 - y0) * (y1 - y0 > 0 && h < 200 * k ? 2 : 1); line.CustomEndCap = tip; var o = to(zx, zy); for (double x = Math.Ceiling(x0 / stepx) * stepx; x <= x1 + 1e-9; x += stepx) { var p = to(x, zy); g.DrawLine(hair, p.X, 8 * k, p.X, h - 8 * k); if (Math.Abs(x) > 1e-9) { string t = Sum.Short(x); g.DrawString(t, f, ink1, p.X - g.MeasureString(t, f).Width / 2, p.Y + 1 * k); } }
                for (double y = Math.Ceiling(y0 / stepy) * stepy; y <= y1 + 1e-9; y += stepy) { var p = to(zx, y); g.DrawLine(hair, 8 * k, p.Y, w - 8 * k, p.Y); if (Math.Abs(y) > 1e-9) { string t = Sum.Short(y); g.DrawString(t, f, ink1, p.X - g.MeasureString(t, f).Width - 1 * k, p.Y - f.Height / 2f); } } g.DrawLine(line, to(x0, zy).X - 14 * k, o.Y, to(x1, zy).X + 18 * k, o.Y); g.DrawLine(line, o.X, to(zx, y0).Y + 14 * k, o.X, to(zx, y1).Y - 18 * k); g.DrawString("O", f, ink1, o.X - 12 * k, o.Y + 1 * k);
            }
        }
    }
}
