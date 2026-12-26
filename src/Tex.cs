using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>
    /// Sets formulas the way they stand in a book: fractions over a line, powers up, roots under a roof, brackets as high as what is in them. It takes the part of LaTeX that school mathematics needs; a command it does not know is written out as its name.
    /// </summary>
    sealed class Tex
    {
        /// <summary>A piece that has been set: how wide it is, how far it goes up and down from the line it stands on, and how it is drawn there.</summary>
        internal sealed class Box { public float W, A, D; public Action<Graphics, float, float> Put; public int Kind; }       // Kind: 0 a thing, 1 an operation, 2 a relation, 3 opens, 4 closes or a comma, 5 a large sign with something under it

        static readonly HashSet<string> installed = new HashSet<string>(FontFamily.Families.Select(f => f.Name), StringComparer.OrdinalIgnoreCase); static readonly string book = installed.Contains("Cambria") ? "Cambria" : "Times New Roman", signs = installed.Contains("Cambria Math") ? "Segoe UI Symbol" : "Segoe UI Symbol";
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        static Font Type(string family, float size, FontStyle style) { string key = family + "|" + size.ToString("0.0") + "|" + style; lock (fonts) { Font f; if (fonts.TryGetValue(key, out f)) return f; if (fonts.Count > 200) fonts.Clear(); return fonts[key] = new Font(family, size, style, GraphicsUnit.Pixel); } }
        static readonly StringFormat tight = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormat.GenericTypographic.FormatFlags | StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap };

        readonly Graphics g; readonly Color ink; readonly string s; int i; Tex(Graphics g, string s, Color ink) { this.g = g; this.s = s; this.ink = ink; }

        /// <summary>One formula, without the dollar signs.</summary>
        public static Box Set(Graphics g, string formula, float size, Color ink) { var t = new Tex(g, formula.Trim(), ink); return t.Line(size, true, '\0'); }

        static readonly Regex inline = new Regex(@"\$\$(?<m>.+?)\$\$|\$(?<m>[^\s$](?:[^$]*?[^\s$])?)\$(?!\d)|\\\((?<m>.+?)\\\)|\\\[(?<m>.+?)\\\]", RegexOptions.Singleline), han = new Regex("[\u3400-\u9fff，。；：！？]");
        /// <summary>A text cut into words and formulas. 100 dollars and 200 dollars are not a formula.</summary>
        public static List<KeyValuePair<bool, string>> Cut(string text)
        {
            var o = new List<KeyValuePair<bool, string>>(); int at = 0; foreach (Match m in inline.Matches(text)) { string f = m.Groups["m"].Value; if (han.IsMatch(Regex.Replace(f, @"\\(?:text|mbox|mathrm)\{[^{}]*\}", ""))) continue; if (m.Index > at) o.Add(new KeyValuePair<bool, string>(false, text.Substring(at, m.Index - at))); o.Add(new KeyValuePair<bool, string>(true, f)); at = m.Index + m.Length; } if (at < text.Length) o.Add(new KeyValuePair<bool, string>(false, text.Substring(at))); return o;
        }
        public static bool In(string text) { return (text.IndexOf('$') >= 0 || text.IndexOf('\\') >= 0) && Cut(text).Any(x => x.Key); }

        // ---- the pieces ----
        static float Rise(Font f) { return f.Size * f.FontFamily.GetCellAscent(f.Style) / f.FontFamily.GetEmHeight(f.Style); }
        Box Glyph(string t, string family, float size, FontStyle style, float up = 0.7f, float down = 0.2f) { var f = Type(family, size, style); float w = g.MeasureString(t, f, 99999, tight).Width, rise = Rise(f); if (style == FontStyle.Italic) w += size * 0.04f; var c = ink; return new Box { W = w, A = size * up, D = size * down, Put = (h, x, y) => { using (var b = new SolidBrush(c)) h.DrawString(t, f, b, x, y - rise, tight); } }; }
        static Box Gap(float w) { return new Box { W = w, Put = (h, x, y) => { } }; }
        static Box Row(List<Box> all) { float w = 0, a = 0, d = 0; var at = new List<float>(); foreach (var b in all) { at.Add(w); w += b.W; a = Math.Max(a, b.A); d = Math.Max(d, b.D); } return new Box { W = w, A = a, D = d, Put = (h, x, y) => { for (int n = 0; n < all.Count; n++) all[n].Put(h, x + at[n], y); } }; }
        Pen Stroke(float size) { return new Pen(ink, Math.Max(1f, size * 0.055f)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round }; }

        Box Over(Box a, Box b, float size)
        {
            float pad = size * 0.12f, w = Math.Max(a.W, b.W) + 2 * pad, axis = size * 0.27f, gap = size * 0.16f; return new Box { W = w + size * 0.1f, A = axis + gap + a.D + a.A, D = gap + b.A + b.D - axis, Put = (h, x, y) => { x += size * 0.05f; using (var p = Stroke(size)) h.DrawLine(p, x, y - axis, x + w, y - axis); a.Put(h, x + (w - a.W) / 2, y - axis - gap - a.D); b.Put(h, x + (w - b.W) / 2, y - axis + gap + b.A); } };
        }
        Box Root(Box a, Box n, float size)
        {
            float lead = size * 0.55f, up = a.A + size * 0.14f, extra = n == null ? 0 : Math.Max(0, n.W - lead * 0.45f); return new Box { W = extra + lead + a.W + size * 0.12f, A = Math.Max(up + size * 0.06f, n == null ? 0 : up * 0.55f + n.A + n.D), D = a.D + size * 0.04f, Put = (h, x, y) => { float x0 = x + extra; using (var p = Stroke(size)) h.DrawLines(p, new[] { new PointF(x0 + size * 0.06f, y - up * 0.42f), new PointF(x0 + size * 0.17f, y - up * 0.5f), new PointF(x0 + size * 0.32f, y + a.D), new PointF(x0 + lead - size * 0.06f, y - up), new PointF(x0 + lead + a.W + size * 0.08f, y - up) }); if (n != null) n.Put(h, x, y - up * 0.55f - n.D); a.Put(h, x0 + lead, y); } };
        }
        Box Scripts(Box a, Box up, Box down, float size)
        {
            if (a.Kind == 5) { float w5 = Math.Max(a.W, Math.Max(up == null ? 0 : up.W, down == null ? 0 : down.W)), g5 = size * 0.1f; return new Box { W = w5 + size * 0.1f, A = a.A + (up == null ? 0 : g5 + up.A + up.D), D = a.D + (down == null ? 0 : g5 + down.A + down.D), Kind = 5, Put = (h, x, y) => { a.Put(h, x + (w5 - a.W) / 2, y); if (up != null) up.Put(h, x + (w5 - up.W) / 2, y - a.A - g5 - up.D); if (down != null) down.Put(h, x + (w5 - down.W) / 2, y + a.D + g5 + down.A); } }; }
            float lift = Math.Max(size * 0.36f, a.A - size * 0.38f), drop = Math.Max(size * 0.18f, a.D); if (up != null) lift = Math.Max(lift, up.D + size * 0.28f); float w = Math.Max(up == null ? 0 : up.W, down == null ? 0 : down.W); return new Box { W = a.W + w + size * 0.05f, A = Math.Max(a.A, up == null ? 0 : lift + up.A), D = Math.Max(a.D, down == null ? 0 : drop + down.D), Put = (h, x, y) => { a.Put(h, x, y); if (up != null) up.Put(h, x + a.W + size * 0.02f, y - lift); if (down != null) down.Put(h, x + a.W + size * 0.02f, y + drop); } };
        }
        /// <summary>A bracket as high as what stands beside it.</summary>
        Box Bracket(char c, float a, float d, float size)
        {
            if (c == '.') return Gap(size * 0.05f); if (a <= size * 0.85f && d <= size * 0.3f) return Glyph(c.ToString(), book, size, FontStyle.Regular, 0.75f, 0.22f); a += size * 0.08f; d += size * 0.08f; float w = size * (c == '|' ? 0.2f : c == '{' || c == '}' ? 0.42f : 0.34f), t = a + d;
            return new Box { W = w, A = a, D = d, Put = (h, x, y) => { float top = y - a, l = x + w * 0.28f, r = x + w * 0.78f; using (var p = Stroke(size)) using (var q = new GraphicsPath()) { switch (c) { case '(': q.AddBezier(r, top, l - w * 0.1f, top + t * 0.28f, l - w * 0.1f, top + t * 0.72f, r, top + t); break; case ')': q.AddBezier(l, top, r + w * 0.1f, top + t * 0.28f, r + w * 0.1f, top + t * 0.72f, l, top + t); break; case '[': q.AddLines(new[] { new PointF(r, top), new PointF(l, top), new PointF(l, top + t), new PointF(r, top + t) }); break; case ']': q.AddLines(new[] { new PointF(l, top), new PointF(r, top), new PointF(r, top + t), new PointF(l, top + t) }); break; case '{': case '}': { float o = c == '{' ? r : l, i1 = c == '{' ? l : r, m = (o + i1) / 2, e = c == '{' ? l - w * 0.18f : r + w * 0.18f, u = Math.Min(size * 0.3f, t / 4); q.AddBezier(o, top, m, top, m, top + u * 0.4f, m, top + u); q.AddLine(m, top + u, m, top + t / 2 - u); q.AddBezier(m, top + t / 2 - u, m, top + t / 2 - u * 0.3f, e, top + t / 2, e, top + t / 2); q.AddBezier(e, top + t / 2, e, top + t / 2, m, top + t / 2 + u * 0.3f, m, top + t / 2 + u); q.AddLine(m, top + t / 2 + u, m, top + t - u); q.AddBezier(m, top + t - u, m, top + t - u * 0.4f, m, top + t, o, top + t); break; } default: q.AddLine((l + r) / 2, top, (l + r) / 2, top + t); break; } h.DrawPath(p, q); } } };
        }
        Box Table(List<List<Box>> rows, float size, bool left)
        {
            int cols = rows.Max(r => r.Count); var w = new float[cols]; foreach (var r in rows) for (int c = 0; c < r.Count; c++) w[c] = Math.Max(w[c], r[c].W); float gap = left ? size * 0.12f : size * 0.7f, lead = size * 0.32f; var a = rows.Select(r => Math.Max(size * 0.7f, r.Max(b => b.A))).ToArray(); var d = rows.Select(r => Math.Max(size * 0.2f, r.Max(b => b.D))).ToArray(); float high = a.Sum() + d.Sum() + lead * (rows.Count - 1), up = high / 2 + size * 0.27f, wide = w.Sum() + gap * (cols - 1);
            return new Box { W = wide, A = up, D = high - up, Put = (h, x, y) => { float yy = y - up; for (int r = 0; r < rows.Count; r++) { yy += a[r]; float xx = x; for (int c = 0; c < rows[r].Count; c++) { var b = rows[r][c]; b.Put(h, left ? c % 2 == 0 && rows.Any(z => z.Count > 1) ? xx + w[c] - b.W : xx : xx + (w[c] - b.W) / 2, yy); xx += w[c] + gap; } yy += d[r] + lead; } } };
        }

        // ---- reading it ----
        static readonly Dictionary<string, string> known = Pairs("alpha α beta β gamma γ delta δ epsilon ε varepsilon ε theta θ lambda λ mu μ pi π rho ρ sigma σ tau τ phi φ varphi φ omega ω Delta Δ Omega Ω Sigma Σ Phi Φ infty ∞ angle ∠ triangle △ circ ° degree ° perp ⊥ parallel ∥ prime ′ forall ∀ exists ∃ emptyset ∅ varnothing ∅ ldots … cdots ⋯ dots … therefore ∴ because ∵ odot ⊙ sim ∽ square □ lbrace { rbrace } vert | mid | lvert | rvert | { { } } % % # # & & _ _"),
            does = Pairs("times × div ÷ cdot · pm ± mp ∓ cup ∪ cap ∩ setminus ∖ ast ∗"), says = Pairs("le ≤ leq ≤ leqslant ≤ ge ≥ geq ≥ geqslant ≥ ne ≠ neq ≠ approx ≈ equiv ≡ cong ≅ in ∈ notin ∉ subset ⊂ subseteq ⊆ to → rightarrow → Rightarrow ⇒ Leftrightarrow ⇔ iff ⇔ implies ⇒ longrightarrow → lt < gt > propto ∝"), large = Pairs("sum ∑ prod ∏ lim lim max max min min int ∫");
        static Dictionary<string, string> Pairs(string t) { var a = t.Split(' '); var o = new Dictionary<string, string>(); for (int n = 0; n + 1 < a.Length; n += 2) o[a[n]] = a[n + 1]; return o; }
        static readonly HashSet<string> upright = new HashSet<string> { "sin", "cos", "tan", "cot", "sec", "csc", "log", "ln", "lg", "arcsin", "arccos", "arctan", "exp", "gcd", "det", "sqrt" };

        /// <summary>Everything up to a closing brace, a cell's end or the end of the text.</summary>
        Box Line(float size, bool open, char until)
        {
            var o = new List<Box>(); while (i < s.Length) { char c = s[i]; if (c == until) { i++; break; } if (until == '&' && (c == '&' || At("\\\\") || At("\\end"))) break; if (until == ']' && c == ']') { i++; break; } if (until == 'R' && At("\\right")) break; if (c == '}' && until != '}') { i++; continue; } var b = One(size, open); if (b != null) o.Add(b); }
            var spaced = new List<Box>(); for (int n = 0; n < o.Count; n++) { var b = o[n]; bool sole = n == 0 || o[n - 1].Kind == 1 || o[n - 1].Kind == 2 || o[n - 1].Kind == 3 || n == o.Count - 1; float side = b.Kind == 2 ? size * 0.26f : b.Kind == 1 && !sole ? size * 0.2f : 0; if (b.Kind == 2 && n == 0) side = 0; if (side > 0) spaced.Add(Gap(side)); spaced.Add(b); if (side > 0) spaced.Add(Gap(side)); else if (b.Kind == 4 && b.W < size * 0.32f && n + 1 < o.Count && s.IndexOf(',') >= 0 && b.A < size * 0.3f) spaced.Add(Gap(size * 0.16f)); }
            return Row(spaced.Count > 0 ? spaced : new List<Box> { Gap(0) });
        }
        bool At(string w) { return string.CompareOrdinal(s, i, w, 0, w.Length) == 0; }
        Box Arg(float size, bool open) { while (i < s.Length && s[i] == ' ') i++; if (i >= s.Length) return Gap(0); if (s[i] == '{') { i++; return Line(size, open, '}'); } return Bare(size, open) ?? Gap(0); }
        string Name() { while (i < s.Length && s[i] == ' ') i++; if (i >= s.Length || s[i] != '{') return ""; int e = s.IndexOf('}', i); if (e < 0) e = s.Length; string n = s.Substring(i + 1, Math.Max(0, e - i - 1)); i = Math.Min(s.Length, e + 1); return n; }

        Box One(float size, bool open)
        {
            var b = Bare(size, open); if (b == null) return null; Box up = null, down = null; while (true) { int back = i; while (i < s.Length && s[i] == ' ') i++; if (i < s.Length && s[i] == '^' && up == null) { i++; up = Arg(Math.Max(9, size * 0.7f), false); } else if (i < s.Length && s[i] == '_' && down == null) { i++; down = Arg(Math.Max(9, size * 0.7f), false); } else if (i < s.Length && s[i] == '\'' && up == null) { int n = 0; while (i < s.Length && s[i] == '\'') { n++; i++; } up = Glyph(new string('′', n), book, size * 0.8f, FontStyle.Regular); } else { i = back; break; } }
            return up == null && down == null ? b : Scripts(b, up, down, size);
        }

        Box Bare(float size, bool open)
        {
            char c = s[i]; if (char.IsWhiteSpace(c)) { i++; return null; } if (c == '{') { i++; return Line(size, open, '}'); } if (c == '&') { i++; return null; }
            if (c != '\\')
            {
                i++; if (char.IsDigit(c) || c == '.') { int from = i - 1; while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.' && i + 1 < s.Length && char.IsDigit(s[i + 1]))) i++; return Glyph(s.Substring(from, i - from), book, size, FontStyle.Regular, 0.7f, 0.05f); }
                if (c < 128 && char.IsLetter(c) || c >= 'α' && c <= 'ω') return Glyph(c.ToString(), book, size, FontStyle.Italic, char.IsUpper(c) || "bdfhklt".IndexOf(c) >= 0 ? 0.7f : 0.5f, "gjpqy".IndexOf(c) >= 0 ? 0.22f : 0.04f);
                if (c >= 0x3400 && c <= 0x9fff || c >= 0xff00 || c >= 0x3000 && c <= 0x303f) { int from = i - 1; while (i < s.Length && (s[i] >= 0x3400 && s[i] <= 0x9fff || s[i] >= 0x3000 && s[i] <= 0x303f)) i++; return Glyph(s.Substring(from, i - from), "Microsoft YaHei UI", size * 0.86f, FontStyle.Regular, 0.8f, 0.15f); }
                if (c == '-' || c == '+' || c == '−' || c == '*' || c == '×' || c == '÷' || c == '±' || c == '·') { var b = Glyph(c == '-' ? "−" : c == '*' ? "∗" : c.ToString(), book, size, FontStyle.Regular, 0.55f, 0.05f); b.Kind = 1; return b; } if (c == '/') return Glyph("/", book, size, FontStyle.Regular, 0.72f, 0.2f);
                if ("=<>≤≥≠≈≡∈→⇒".IndexOf(c) >= 0) { var b = Glyph(c.ToString(), book, size, FontStyle.Regular, 0.55f, 0.05f); b.Kind = 2; return b; }
                if (c == '(' || c == '[') { int back = i, deep = 0; for (; i < s.Length; i++) { if (s[i] == '(' || s[i] == '[') deep++; else if ((s[i] == ')' || s[i] == ']') && deep-- == 0) break; else if (s[i] == '&' || s[i] == '\\' && At("\\\\")) { i = s.Length; break; } } if (i < s.Length) { int end = i; string whole = s; var inner = new Tex(g, s.Substring(back, end - back), ink).Line(size, open, '\0'); char shut = s[end]; i = end + 1; return Row(new List<Box> { Bracket(c, inner.A, inner.D, size), inner, Bracket(shut, inner.A, inner.D, size) }); } i = back; }
                var other = Glyph(c.ToString(), c > 0x2000 && "′…⋯π°".IndexOf(c) < 0 ? signs : book, size, FontStyle.Regular, c == ',' ? 0.12f : 0.72f, 0.2f); if (c == ',' || c == ';' || c == ')') other.Kind = 4; if (c == '(') other.Kind = 3; return other;
            }
            i++; if (i >= s.Length) return null; string w; if (char.IsLetter(s[i])) { int from = i; while (i < s.Length && s[i] < 128 && char.IsLetter(s[i])) i++; w = s.Substring(from, i - from); } else w = s[i++].ToString();
            switch (w)
            {
                case "frac": case "dfrac": case "tfrac": { float z = open ? size * 0.92f : size * 0.86f; var a = Arg(z, false); var b = Arg(z, false); return Over(a, b, size); }
                case "sqrt": { while (i < s.Length && s[i] == ' ') i++; Box n = null; if (i < s.Length && s[i] == '[') { i++; n = Line(Math.Max(8, size * 0.58f), false, ']'); } return Root(Arg(size, open), n, size); }
                case "left": { char l = i < s.Length ? s[i++] : '('; if (l == '\\' && i < s.Length) { if (s[i] == '{') { l = '{'; i++; } else l = '|'; } var inner = Line(size, open, 'R'); char r = '.'; if (At("\\right")) { i += 6; r = i < s.Length ? s[i++] : '.'; if (r == '\\' && i < s.Length) { r = s[i] == '}' ? '}' : '|'; i++; } } return Row(new List<Box> { Bracket(l, inner.A, inner.D, size), inner, Bracket(r, inner.A, inner.D, size) }); }
                case "right": if (i < s.Length) i++; return null;
                case "text": case "mbox": case "mathrm": case "operatorname": case "textbf": case "mathbf": case "boldsymbol": { string t = Name(); return t.Length == 0 ? null : Glyph(t, t.Any(x => x > 0x2fff) ? "Microsoft YaHei UI" : book, t.Any(x => x > 0x2fff) ? size * 0.86f : size, w.EndsWith("bf", StringComparison.Ordinal) || w == "boldsymbol" ? FontStyle.Bold : FontStyle.Regular); }
                case "overline": case "bar": { var a = Arg(size, open); return new Box { W = a.W, A = a.A + size * 0.16f, D = a.D, Put = (h, x, y) => { using (var p = Stroke(size)) h.DrawLine(p, x, y - a.A - size * 0.1f, x + a.W, y - a.A - size * 0.1f); a.Put(h, x, y); } }; }
                case "vec": case "overrightarrow": { var a = Arg(size, open); return new Box { W = a.W + size * 0.06f, A = a.A + size * 0.28f, D = a.D, Put = (h, x, y) => { float ty = y - a.A - size * 0.15f, r = x + Math.Max(a.W, size * 0.5f); using (var p = Stroke(size)) { h.DrawLine(p, x, ty, r, ty); h.DrawLines(p, new[] { new PointF(r - size * 0.13f, ty - size * 0.1f), new PointF(r, ty), new PointF(r - size * 0.13f, ty + size * 0.1f) }); } a.Put(h, x, y); } }; }
                case "hat": return Scripts(Arg(size, open), Glyph("^", book, size * 0.6f, FontStyle.Regular), null, size);
                case "boxed": case "fbox": { var a = Arg(size, open); float pad = size * 0.25f; return new Box { W = a.W + 2 * pad + size * 0.1f, A = a.A + pad, D = a.D + pad, Put = (h, x, y) => { using (var p = Stroke(size)) h.DrawRectangle(p, x, y - a.A - pad, a.W + 2 * pad, a.A + a.D + 2 * pad); a.Put(h, x + pad, y); } }; }
                case "begin":
                    {
                        string kind = Name(); var rows = new List<List<Box>> { new List<Box>() }; if (kind == "array") Name(); bool left = kind == "cases" || kind.StartsWith("align", StringComparison.Ordinal); while (i < s.Length) { rows[rows.Count - 1].Add(Line(size, open, '&')); while (i < s.Length && char.IsWhiteSpace(s[i])) i++; if (At("\\end")) { i += 4; Name(); break; } if (At("\\\\")) { i += 2; rows.Add(new List<Box>()); } else if (i < s.Length && s[i] == '&') i++; }
                        rows.RemoveAll(r => r.All(b => b.W < 0.01f)); if (rows.Count == 0) return null; Box t = kind == "cases" ? CaseTable(rows, size) : Table(rows, size, left); char l = kind == "cases" ? '{' : kind == "pmatrix" ? '(' : kind == "bmatrix" ? '[' : kind == "vmatrix" ? '|' : '.', e = kind == "pmatrix" ? ')' : kind == "bmatrix" ? ']' : kind == "vmatrix" ? '|' : '.'; return l == '.' ? t : Row(new List<Box> { Bracket(l, t.A, t.D, size), Gap(size * 0.12f), t, Bracket(e, t.A, t.D, size) });
                    }
                case "quad": return Gap(size); case "qquad": return Gap(size * 2); case ",": case ":": case ";": case " ": return Gap(size * 0.2f); case "!": case "displaystyle": case "limits": case "nolimits": case "big": case "Big": case "bigg": case "textstyle": return null; case "\\": return Gap(size * 0.6f);
            }
            string sign; if (large.TryGetValue(w, out sign)) { bool letters = sign.Length > 1; var b = Glyph(sign, letters ? book : book, letters ? size : size * (open ? 1.45f : 1.15f), FontStyle.Regular, letters ? 0.7f : 0.78f, letters ? 0.05f : 0.24f); b.Kind = w == "int" ? 0 : open ? 5 : 0; return b; }
            if (does.TryGetValue(w, out sign)) { var b = Glyph(sign, book, size, FontStyle.Regular, 0.55f, 0.05f); b.Kind = 1; return b; } if (says.TryGetValue(w, out sign)) { var b = Glyph(sign, "≅⊆∉⇔∝".IndexOf(sign, StringComparison.Ordinal) >= 0 ? signs : book, size, FontStyle.Regular, 0.6f, 0.08f); b.Kind = 2; return b; }
            if (known.TryGetValue(w, out sign)) return Glyph(sign, "∠△⊥∥∴∵⊙□∅∽".IndexOf(sign, StringComparison.Ordinal) >= 0 ? signs : book, size, sign[0] >= 'α' && sign[0] <= 'ω' ? FontStyle.Italic : FontStyle.Regular, sign == "°" ? 0.7f : 0.68f, 0.1f);
            var word = Glyph(w, book, size, FontStyle.Regular); return upright.Contains(w) ? Row(new List<Box> { word, Gap(size * 0.12f) }) : word;
        }
        Box CaseTable(List<List<Box>> rows, float size) { foreach (var r in rows) for (int n = 1; n < r.Count; n++) { var b = r[n]; float lead = size * 0.8f; r[n] = new Box { W = b.W + lead, A = b.A, D = b.D, Put = (h, x, y) => b.Put(h, x + lead, y) }; } int cols = rows.Max(r => r.Count); var w = new float[cols]; foreach (var r in rows) for (int c = 0; c < r.Count; c++) w[c] = Math.Max(w[c], r[c].W); foreach (var r in rows) for (int c = 0; c < r.Count; c++) { var b = r[c]; if (b.W < w[c]) r[c] = new Box { W = w[c], A = b.A, D = b.D, Put = b.Put }; } return Table(rows.Select(r => new List<Box> { Row(r) }).ToList(), size, true); }
    }
}

namespace Yanzi
{
    /// <summary>Words and formulas in one text, broken into lines. A line with a tall formula in it gets as much room as that needs.</summary>
    static class Flow
    {
        sealed class Atom { public string Text; public Tex.Box Box; public float W; }
        static readonly Regex bits = new Regex(@"[A-Za-z0-9_.,:/\\%+\-#@&=?~]+|\s+|."); static readonly StringFormat tight = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormat.GenericTypographic.FormatFlags | StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap };

        /// <summary>Draws it, or only finds out how much room it takes.</summary>
        public static SizeF Lay(Graphics g, bool real, string text, Font f, Color c, float x, float y, float room, float high)
        {
            float top = y, widest = 0, fh = f.GetHeight(g), asc = f.Size * f.FontFamily.GetCellAscent(f.Style) / f.FontFamily.GetEmHeight(f.Style), stand = (high - fh) / 2 + asc;
            foreach (var part in text.Split('\n'))
            {
                var line = new List<Atom>(); float wide = 0; var pieces = Tex.Cut(part); bool alone = pieces.Count(p => p.Key || p.Value.Trim().Length > 0) == 1; Action flush = () =>
                {
                    while (line.Count > 0 && line[line.Count - 1].Text != null && line[line.Count - 1].Text.Trim().Length == 0) line.RemoveAt(line.Count - 1); float up = stand, down = high - stand; foreach (var a in line) if (a.Box != null) { up = Math.Max(up, a.Box.A + f.Size * 0.28f); down = Math.Max(down, a.Box.D + f.Size * 0.28f); } float at = x; if (real) using (var ink = new SolidBrush(c)) foreach (var a in line) { if (a.Box != null) a.Box.Put(g, at + f.Size * 0.1f, y + up); else g.DrawString(a.Text, f, ink, at, y + up - asc, tight); at += a.W; }
                    widest = Math.Max(widest, line.Sum(a => a.W)); y += up + down; line.Clear(); wide = 0;
                };
                foreach (var p in pieces)
                {
                    if (p.Key) { float size = f.Size * (alone ? 1.24f : 1.12f); var b = Tex.Set(g, p.Value, size, c); if (b.W > room - f.Size * 0.3f) b = Tex.Set(g, p.Value, Math.Max(f.Size * 0.62f, size * (room - f.Size * 0.3f) / b.W), c); float w = b.W + f.Size * 0.2f; if (wide + w > room && line.Count > 0) flush(); line.Add(new Atom { Box = b, W = w }); wide += w; continue; }
                    foreach (Match m in bits.Matches(p.Value)) { string t = m.Value; float w = g.MeasureString(t, f, 99999, tight).Width; if (wide + w > room && line.Count > 0 && !(t.Length == 1 && "，。、；：！？）」』》】”’…,.;:!?)".IndexOf(t[0]) >= 0)) { flush(); if (t.Trim().Length == 0) continue; } while (w > room && t.Length > 1) { int n = t.Length; while (n > 1 && g.MeasureString(t.Substring(0, n), f, 99999, tight).Width > room - wide) n--; line.Add(new Atom { Text = t.Substring(0, n), W = room - wide }); flush(); t = t.Substring(n); w = g.MeasureString(t, f, 99999, tight).Width; } line.Add(new Atom { Text = t, W = w }); wide += w; }
                }
                flush();
            }
            return new SizeF(widest, y - top);
        }
    }
}
