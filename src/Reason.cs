using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UIAutomationClient;

namespace Yanzi
{
    sealed partial class Reader
    {
        static readonly Regex tracks = new Regex(@"(?<=[?&])(?:spm(?:_id_from|_id)?|from(?:_spmid|_source|_module|_id)?|utm_\w+|vd_source|share_\w+|trackid|seid|plat_id|scm|pvid|refer_\w+|jump_\w+|unique_k|launch_id|session_id|msource|bsource)=[^&#]*&?", RegexOptions.IgnoreCase);
        /// <summary>An address without what only tells a site where somebody came from.</summary>
        internal static string Short(string url) { string s = tracks.Replace(url, "").TrimEnd('&', '?'); return Regex.Replace(s, @"[?&](?=#)", ""); }

        /// <summary>The words that are marked in the window in front, or null, and the text they stand in.</summary>
        public string Marked(IntPtr window, out string around)
        {
            string all = null; string got = Ask1<string>(() =>
            {
                string best = null; var found = uia.ElementFromHandle(window).FindAll(TreeScope.TreeScope_Subtree, uia.CreateAndCondition(uia.CreatePropertyCondition(30040, true), uia.CreateOrCondition(uia.CreatePropertyCondition(Kind, 50030), uia.CreatePropertyCondition(Kind, 50004))));
                for (int i = 0; i < Math.Min(found.Length, 8); i++) try { var t = found.GetElement(i).GetCurrentPattern(10014) as IUIAutomationTextPattern; if (t == null) continue; var r = t.GetSelection(); if (r == null) continue; string s = ""; for (int k = 0; k < Math.Min(r.Length, 6); k++) s += r.GetElement(k).GetText(9000); if (s.Trim().Length > 1 && (best == null || s.Length > best.Length)) { best = s; all = t.DocumentRange.GetText(5000); } } catch (System.Runtime.InteropServices.COMException) { }
                return best;
            }, null, 1800); around = got != null && all != null && all.Trim().Length > got.Trim().Length + 6 ? all.Trim() : null; return got;
        }

        /// <summary>Marks these words in the window in front, so that what is written next stands in their place. Gives what is marked now, to the letter. Null when they are not there, or when nothing can be written there.</summary>
        public string Mark9(string words)
        {
            string want = Bare9(words); return want.Length == 0 ? null : Ask1<string>(() =>
            {
                var found = uia.ElementFromHandle(Native.GetForegroundWindow()).FindAll(TreeScope.TreeScope_Subtree, uia.CreateAndCondition(uia.CreatePropertyCondition(30040, true), uia.CreateOrCondition(uia.CreatePropertyCondition(Kind, 50030), uia.CreatePropertyCondition(Kind, 50004))));
                for (int i = 0; i < Math.Min(found.Length, 8); i++) try
                    {
                        var e = found.GetElement(i); var t = e.GetCurrentPattern(10014) as IUIAutomationTextPattern; if (t == null) continue; object fixed9 = t.DocumentRange.GetAttributeValue(40015); if (fixed9 is bool && (bool)fixed9) continue;
                        var r = t.GetSelection(); string marked = r != null && r.Length > 0 ? r.GetElement(0).GetText(9000) : null; if (marked != null && Bare9(marked) == want) { e.SetFocus(); return marked; }
                        var lines = words.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Where(x => x.Trim().Length > 0).ToArray(); var from = t.DocumentRange.FindText(lines[0], 0, 0); if (from == null) continue; if (lines.Length > 1) { var to = t.DocumentRange.FindText(lines[lines.Length - 1], 0, 0); if (to == null) continue; from.MoveEndpointByRange(TextPatternRangeEndpoint.TextPatternRangeEndpoint_End, to, TextPatternRangeEndpoint.TextPatternRangeEndpoint_End); }
                        string found9 = from.GetText(9000); if (Bare9(found9) != want) continue; e.SetFocus(); from.Select(); return found9;
                    }
                    catch (System.Runtime.InteropServices.COMException) { }
                return null;
            }, null, 2500);
        }
        static string Bare9(string s) { return Regex.Replace(s ?? "", @"\s+", ""); }

        /// <summary>Whether these words stand somewhere in the window in front in which something can be written.</summary>
        public bool Holds9(string words)
        {
            string want = Bare9(words); return Ask1<bool>(() =>
            {
                var found = uia.ElementFromHandle(Native.GetForegroundWindow()).FindAll(TreeScope.TreeScope_Subtree, uia.CreateAndCondition(uia.CreatePropertyCondition(30040, true), uia.CreateOrCondition(uia.CreatePropertyCondition(Kind, 50030), uia.CreatePropertyCondition(Kind, 50004))));
                for (int i = 0; i < Math.Min(found.Length, 8); i++) try { var t = found.GetElement(i).GetCurrentPattern(10014) as IUIAutomationTextPattern; if (t != null && Bare9(t.DocumentRange.GetText(400000)).Contains(want)) return true; } catch (System.Runtime.InteropServices.COMException) { }
                return false;
            }, false, 2500);
        }

        static readonly Regex figures9 = new Regex(@"^[\d.,:：/\-+%万亿k\s]+$|^\d+\s*(?:分钟|小时|天)前$", RegexOptions.IgnoreCase), chores9 = new Regex(@"^(?:稍后再看|添加至稍后再看|收藏|点赞|分享|更多|关注|播放|详情|查看|查看更多|查看详情|阅读全文|直达链接|去购买|评论|回复|举报|展开|收起|登录|注册|下载|首页|图片|封面|广告)$");
        /// <summary>The pieces of writing on the page whose links were asked for last, in their order.</summary>
        public List<string> Runs = new List<string>();
        /// <summary>A browser hands out a line without the gaps that one sees: a mark of 9.7 and 3375514 votes come as 9.73375514. Where two pieces of writing touch, a digit on either side, a blank goes between them.</summary>
        public static string Unglued(string text, List<string> runs)
        {
            for (int i = 0; i + 1 < runs.Count; i++) { string a = runs[i], b = runs[i + 1]; if (a.Length + b.Length < 3 || !char.IsDigit(a[a.Length - 1]) || !char.IsDigit(b[0])) continue; string both = a + b; if (text.IndexOf(both, StringComparison.Ordinal) >= 0) text = text.Replace(both, a + " " + b); } return text;
        }

        /// <summary>
        /// The links of the page in front in their order: what each is called, and where it goes. Only the longest name of an address counts.
        /// A picture has an address and no name: then the words that come right after it say what it is.
        /// </summary>
        public List<KeyValuePair<string, string>> Links(int most)
        {
            var o = Ask1<List<KeyValuePair<string, string>>>(() =>
            {
                var l = new List<KeyValuePair<string, string>>(); var ask = uia.CreateCacheRequest(); foreach (var p in new[] { Name, Value, Kind }) ask.AddProperty(p); ask.AutomationElementMode = AutomationElementMode.AutomationElementMode_None;
                var found = uia.ElementFromHandle(Native.GetForegroundWindow()).FindAllBuildCache(TreeScope.TreeScope_Descendants, uia.CreateOrCondition(uia.CreatePropertyCondition(Kind, 50005), uia.CreatePropertyCondition(Kind, 50020)), ask); string bare = null; int after = 0; string best1 = ""; Action close = () => { if (bare != null && best1.Length > 0) l.Add(new KeyValuePair<string, string>(best1, bare)); bare = null; best1 = ""; after = 0; };
                Runs = new List<string>(); for (int i = 0; i < Math.Min(found.Length, 6000); i++)
                {
                    var e = found.GetElement(i); string n = Regex.Replace(Text(e, Name), @"\s+", " ").Trim(); int kind = e.GetCachedPropertyValue(Kind) is int ? (int)e.GetCachedPropertyValue(Kind) : 0; if (kind == 50020 && n.Length > 0) Runs.Add(n);
                    if (kind == 50005) { string u = Text(e, Value); if (!Regex.IsMatch(u, "^https?://", RegexOptions.IgnoreCase)) continue; u = Short(u); if (bare != null && u != bare) close(); if (n.Length > 0 && !figures9.IsMatch(n) && !chores9.IsMatch(n)) l.Add(new KeyValuePair<string, string>(n, u)); else if (bare == null) bare = u; continue; }
                    if (bare == null || n.Length == 0) continue; if (++after > 6) { close(); continue; } if (n.Length > best1.Length && !figures9.IsMatch(n) && !chores9.IsMatch(n)) { best1 = n; if (n.Length > 12) close(); }
                }
                close(); return l;
            }, new List<KeyValuePair<string, string>>(), 6000);
            var best = new Dictionary<string, string>(); var order = new List<string>(); foreach (var x in o) { string was; if (!best.TryGetValue(x.Value, out was)) { best[x.Value] = x.Key; order.Add(x.Value); } else if (x.Key.Length > was.Length) best[x.Value] = x.Key; } return order.Where(u => best[u].Length > 3).Take(most).Select(u => new KeyValuePair<string, string>(best[u], u)).ToList();
        }
    }

    sealed partial class Body
    {
        /// <summary>A name for a text, so that {甲} can stand for it in whatever is typed.</summary>
        public Dictionary<string, string> Tables8() { return sheets.Tables8(); }
        public void Know(string name, string text) { sheets.Name(name, text.Replace("\r\n", "\n").Replace('\n', '⏎')); }
        public string Held(string name) { string v = sheets.Held(name); return v == null ? null : v.Replace('⏎', '\n'); }
        /// <summary>What the goal is about, although it does not name it: these files may be touched.</summary>
        public void Grant(IEnumerable<string> paths) { foreach (var p in paths) sheets.Said.Add(p); }

        /// <summary>All links of the page that was read last, also those that were not told.</summary>
        public List<KeyValuePair<string, string>> Ways = new List<KeyValuePair<string, string>>();
        /// <summary>The page or the document in front as text, with where its links go.</summary>
        public Stock Before9(int most, int links)
        {
            Back(); var front = Windows.Describe(Native.GetForegroundWindow()); if (Windows.Shell(front) || Windows.Bar(front)) throw new Miss("前台没有打开的窗口"); Ours(front); front = Beneath(front); var s = new Stock(); if (front.Class == "CabinetWClass") { string at = Here(); if (at != null) { var f = Paper.Folder(at); var on = Picked(front.Handle); if (on.Count > 0) f.Sure.Add("他在这个窗口里选中着 " + on.Count + " 个：" + string.Join("、", on.Take(30).Select(Path.GetFileName))); return f; } }
            bool web = Web(front); if (web) { Loaded(7000); int was = -1; for (long t = Clock.Ms, same = t; Clock.Ms - t < 2600; Nap.For(150)) { string some = reader.Whole(6000); int now = some == null ? 0 : some.Trim().Length; bool rests = was >= 0 && Math.Abs(now - was) * 50 <= now; if (now >= 800 && rests) break; if (!rests) { was = now; same = Clock.Ms; } else if (now > 60 && Clock.Ms - same > 900) break; } } string text = reader.Whole(most * 2) ?? ""; if (text.Trim().Length < 40 && !web) { var seen = reader.Read(1500, true); text = string.Join("\n", seen.Items.Where(i => i.Name.Trim().Length > 0 && i.Window == front.Handle).Select(i => i.Name.Trim() + (i.Value.Length > 0 && i.Value != i.Name ? "：" + Yanzi.Scene.Cut(i.Value, 400) : "")).Distinct()); }
            if (web) { int n; text = reader.Full(text, out n); } text = Regex.Replace(text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\uFFFC", " "), @"[ \t]*\n(?:[ \t]*\n)+", "\n").Trim(); s.Text = text.Length > most ? text.Substring(0, most) + "……" : text; string address = web ? Address() : null; s.Address = address; s.Title = (web ? "前台网页「" : "前台窗口「") + Yanzi.Scene.Cut(Regex.Replace(front.Title, @"\s+-\s+(?:用户配置|个人|Profile).*$|\s+-\s+[^-]*Edge$", ""), 80) + "」" + (address != null ? " " + Reader.Short(address) : "");
            if (web && links > 0) { var l = reader.Links(900); if (l.Count < 8 && text.Length > 200) for (int k = 0; k < 3; k++) { Nap.Fixed(300); var more = reader.Links(900); if (more.Count <= l.Count) { if (l.Count > 0) break; continue; } l = more; string again = reader.Whole(most * 2); if (again != null && again.Length > text.Length) { int n; again = Regex.Replace(reader.Full(again, out n).Replace("\r\n", "\n").Replace('\r', '\n').Replace("\uFFFC", " "), @"[ \t]*\n(?:[ \t]*\n)+", "\n").Trim(); s.Text = again.Length > most ? again.Substring(0, most) + "……" : again; } } s.Text = Reader.Unglued(s.Text, reader.Runs); Ways = l; if (l.Count > 0) s.Text += linked9 + string.Join("\n", l.Take(links).Select(x => Yanzi.Scene.Cut(x.Key, 90) + " → " + Yanzi.Scene.Cut(x.Value, 160))) + (l.Count > links + 3 ? "\n（还有 " + (l.Count - links) + " 个链接没有列。要看哪一条，写 read 「那一条的标题」，程序自己找到它的地址）" : ""); } return s;
        }

        /// <summary>The window in front as a picture, as large as it stands there. Neither the bird nor anything that lies over it is on it.</summary>
        public string Snapped9(string to)
        {
            string end = Path.GetExtension(to).ToLowerInvariant(); if (!Make.Drawn(end)) throw new Miss("截图存成 .png 或 .jpg"); Back(); var w = Windows.Describe(Native.GetForegroundWindow()); if (Windows.Shell(w) || Windows.Bar(w)) throw new Miss("前台没有打开的窗口"); Ours(w); w = Beneath(w); if (w.Box.Width < 8 || w.Box.Height < 8) throw new Miss("前台的窗口是最小化的"); Native.RECT r; var see = Native.DwmGetWindowAttribute(w.Handle, 9, out r, 16) == 0 ? System.Drawing.Rectangle.FromLTRB(r.L, r.T, r.R, r.B) : w.Box; see.Intersect(w.Box); if (see.Width < 8) see = w.Box;
            using (var p = new System.Drawing.Bitmap(w.Box.Width, w.Box.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb)) using (var g = System.Drawing.Graphics.FromImage(p))
            {
                bool done; IntPtr dc = g.GetHdc(); try { done = Native.PrintWindow(w.Handle, dc, 2); } finally { g.ReleaseHdc(dc); } if (!done) g.CopyFromScreen(w.Box.Location, System.Drawing.Point.Empty, w.Box.Size); g.Flush(); using (var cut = p.Clone(new System.Drawing.Rectangle(see.X - w.Box.X, see.Y - w.Box.Y, see.Width, see.Height), p.PixelFormat)) return Store9(to, "", x => Make.Coded(cut, end)) + "，" + see.Width + "×" + see.Height + "，截的是「" + Yanzi.Scene.Cut(w.Title, 60) + "」这个窗口现在看得见的样子";
            }
        }

        /// <summary>A film in front: what it shows at six different times, side by side in one picture. The arrow key takes every player on the web a few seconds ahead.</summary>
        public Stock Watch9()
        {
            var front = Windows.Describe(Native.GetForegroundWindow()); Ours(front); if (Web(front)) Loaded(6000); var area = reader.Stage(); var veil = reader.Curtains(); var shots = new List<byte[]>(); for (int i = 0; i < 6; i++)
            {
                if (i > 0) { for (int k = 0; k < (i < 3 ? 3 : 6); k++) { Hand.Press("right"); Nap.Fixed(45); } Nap.Fixed(520); } eye.Now(); shots.Add(eye.Close(area, veil, 640));
            }
            using (var all = new Bitmap(1920, 1080 * area.Height / Math.Max(1, area.Width) * 16 / 9 + 2, System.Drawing.Imaging.PixelFormat.Format24bppRgb)) using (var g = Graphics.FromImage(all)) using (var f = new Font("Microsoft YaHei UI", 22, GraphicsUnit.Pixel))
            {
                g.Clear(Color.White); g.InterpolationMode = InterpolationMode.HighQualityBicubic; int h = 640 * area.Height / Math.Max(1, area.Width); for (int i = 0; i < shots.Count; i++) using (var b = Image.FromStream(new MemoryStream(shots[i]))) { int x = i % 3 * 640, y = i / 3 * h; g.DrawImage(b, x, y, 638, h - 2); g.FillRectangle(Brushes.White, x, y, 34, 30); g.DrawString((i + 1).ToString(), f, Brushes.Black, x + 9, y + 1); }
                return new Stock { Title = "前台视频的 6 个画面，按时间先后，左上角是序号。画面里的字幕和人物动作都看", Shown = { Eye.Encode(all, 78) } };
            }
        }

        static readonly Regex plainly = new Regex(@"\.(?:txt|csv|tsv|md|json|xml|html?|srt|ass|vtt|lrc|log|ini|conf|cfg|toml|yaml|yml|ics|vcf|url|svg|tex|bat|ps1|sh|py|js|ts|css|sql|c|h|cpp|cs|java|go|rs|php|rb|vue)$", RegexOptions.IgnoreCase);
        /// <summary>A text straight to the disk, without a window. What stood there before is kept for the way back.</summary>
        public string Store9(string path, string text, Func<string, byte[]> make = null)
        {
            path = Disk.Theirs9(Environment.ExpandEnvironmentVariables(path.Trim().Trim('「', '」', '"', '“', '”').Trim())); if (!Regex.IsMatch(path, @"^[A-Za-z]:\\") || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || Path.GetFileName(path).IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new Miss("save 后面要写完整路径，名字里不能有 \\ / : * ? \" < > |"); string sort = Path.GetExtension(path).ToLowerInvariant(); if (make == null && !plainly.IsMatch(path)) { if (sort == ".docx") make = Make.Word; else if (sort == ".xlsx") make = Make.Excel; else if (sort == ".pdf") make = Make.Pdf; else if (sort == ".pptx") make = x => { string told; var b = Deck.Of(x, out told); pages9 = told; return b; }; else if (Make.Drawn(sort)) { if (!Make.Drawing(text)) throw new Miss("要存成图片，{名} 里得是画出来的东西。折线、柱、占比：js 里写 print(chart({ 图: '折线', 标题: '…', 横: […], 数: […], 单位: '…' }))；海报、卡片、日历：用 text 写一页 <html>，body 写明 width 和 height。照片换格式用 image"); make = x => Make.Shot(x, null, sort); } else throw new Miss("save {名} 能存文字类的（txt、csv、md、html、ics、vcf……）、docx、xlsx、pdf、pptx，和画出来的 png、jpg。照片用 image；老的 doc、xls、ppt 改存 docx、xlsx、pptx"); } if (sort == ".html" || sort == ".htm" || sort == ".pdf" || Make.Drawn(sort)) text = Codes.Inlined(text); string dir = Path.GetDirectoryName(path); Disk.Mine(new[] { path }, "写"); bool there = File.Exists(path);
            try
            {
                if (!Directory.Exists(dir)) { Directory.CreateDirectory(dir); Undo.Made(dir); } Undo.Keep(path); if (make != null) { pages9 = ""; byte[] b = make(text); if (make == Make.Word || make == Make.Pdf) { int shown = Make.Pictures(text); if (shown > 0) pages9 = "，里面放进了 " + shown + " 张图"; } File.WriteAllBytes(path, b); Undo.Made(path); made.Add(path); Agreed.Add(path); papers.Remove(path); papers.Add(path); return (there ? "已经写回 " : "已经存好 ") + path + "，" + Stuff.Told(b.Length) + (sort == ".xlsx" ? Rows9(text) : "") + pages9 + (there ? "，原来的那份留了底，可以还原" : ""); } string end = Path.GetExtension(path).ToLowerInvariant(); if (end == ".ics") text = Make.Diary(text); text = text.Replace("\r\n", "\n").Replace('⏎', '\n').Replace("\n", "\r\n"); if (text.Length > 0 && !text.EndsWith("\n", StringComparison.Ordinal) && (end == ".csv" || end == ".tsv")) text += "\r\n"; Encoding way = Spelt9(end, ref text); File.WriteAllText(path, text, way); Undo.Made(path); if (File.ReadAllText(path, way) != text) throw new Miss("写进去和读出来的不一样，没有存好");
            }
            catch (IOException e) { string who = there ? Stuff.Holder(path) : null; throw new Miss("没有存成：" + (who != null ? "它正被「" + who + "」占着" : e.Message)); } catch (UnauthorizedAccessException) { throw new Miss("没有存成：「" + dir + "」不让写，换个地方，比如桌面"); }
            made.Add(path); Agreed.Add(path); papers.Remove(path); papers.Add(path); return (there ? "已经写回 " : "已经存好 ") + path + "，" + text.Count(x => !char.IsWhiteSpace(x)) + " 个字" + (sort == ".csv" ? Rows9(text) : "") + (there ? "，原来的那份留了底，可以还原" : "");
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern int GetOEMCP();
        /// <summary>The letters a file is written in. The command window of an old make reads the letters of the country and not those of the world; a script that holds others says so in its first line.</summary>
        internal static Encoding Spelt9(string end, ref string text)
        {
            bool plain = text.All(c => c < 128); if (end == ".csv" || end == ".tsv" || end == ".ps1") return new UTF8Encoding(!plain); if (plain || end != ".bat" && end != ".cmd" && end != ".vbs") return new UTF8Encoding(false); if (end == ".vbs") return Encoding.Unicode; bool world = Regex.IsMatch(text, @"(?im)^\s*@?chcp\s+65001"); string t = text; if (!world) try { var own = Encoding.GetEncoding(GetOEMCP(), EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback); own.GetBytes(t); return own; } catch (EncoderFallbackException) { } catch (ArgumentException) { } catch (NotSupportedException) { }
            if (!world) text = "@chcp 65001 >nul\r\n" + text; return new UTF8Encoding(false);
        }
        /// <summary>A script saved by an editor in the letters of the world, which the command window would not understand: written once more in its own.</summary>
        static void Respelt9(string path)
        {
            string end = Path.GetExtension(path).ToLowerInvariant(); if (end != ".bat" && end != ".cmd" && end != ".vbs" && end != ".ps1") return; try { byte[] b = File.ReadAllBytes(path); if (b.Length == 0 || b.Length > 2000000 || b.All(x => x < 128)) return; string t; try { t = new UTF8Encoding(false, true).GetString(b).TrimStart('\uFEFF'); } catch (DecoderFallbackException) { return; } Encoding way = Spelt9(end, ref t); File.WriteAllText(path, t, way); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        internal const string linked9 = "\n\n这一页上的链接（名字 → 地址）：\n"; bool titles9;       // titles9: of a name only the name itself, without what it is called elsewhere
        /// <summary>A page comes with the list of its links behind it, which says every title a second time. Models get the page without that list; where an address is wanted the program looks it up by the title.</summary>
        void Linked9(List<Col9> cols, Source9 s)
        {
            Action<List<Col9>, Source9> copy = (c, x) => { if (x.Text.Length < 2600) Prose9(c, x); else Parted9(c, x); }; int cut = s.Text.IndexOf(linked9, StringComparison.Ordinal), k = cols.FindIndex(c => Regex.IsMatch(c.Name, "(?:链接|网址|url|link)$", RegexOptions.IgnoreCase)); if (cut < 0 || k >= 0 && cols.Count == 1) { copy(cols, s); return; }
            var body = new Source9 { Name = s.Name, Text = s.Text.Substring(0, cut) }; copy(cols.Where((c, i) => i != k).ToList(), body); s.Odd = body.Odd; if (k < 0) { s.Rows.AddRange(body.Rows); return; }
            var to = s.Text.Substring(cut + linked9.Length).Split('\n').Select(x => { int p = x.LastIndexOf(" → ", StringComparison.Ordinal); return p < 0 ? null : new[] { Flat9(x.Substring(0, p).TrimEnd('…', '.')), x.Substring(p + 3).Trim() }; }).Where(x => x != null && x[0].Length > 1).ToList(); int none = 0;
            foreach (var r in body.Rows) { string at = null; foreach (var name in r.Select(Flat9).Where(x => x.Length > 1 && !Regex.IsMatch(x, @"^[\d.,:%/\-]+$")).OrderByDescending(x => x.Length)) { var hit = to.Where(x => x[0] == name).Take(1).ToList(); if (hit.Count == 0) hit = to.Where(x => x[0].StartsWith(name, StringComparison.Ordinal) && (name.Length > 5 || !char.IsLetterOrDigit(x[0][name.Length])) || x[0].Length > 5 && name.StartsWith(x[0], StringComparison.Ordinal)).Take(2).ToList(); if (hit.Count == 1) { at = hit[0][1]; break; } } if (at == null) none++; var l = r.ToList(); l.Insert(k, at ?? ""); s.Rows.Add(l.ToArray()); }
            if (none > 0 && s.Rows.Count > 0) s.Odd = (s.Odd == null ? "" : s.Odd + "；") + "有 " + none + " 行的链接在页面上对不上，空着";
        }

        /// <summary>A long list goes to the model in eight pieces at once. Each piece begins a little before the last one ended, so that nothing is cut in two; what both have copied is there only once.</summary>
        void Parted9(List<Col9> cols, Source9 s)
        {
            var lines = s.Text.Split('\n'); int size = Math.Max(1500, Math.Min(9000, s.Text.Length / 7)), over = Math.Min(500, size / 3); var bits = new List<Source9>(); for (int i = 0; i < lines.Length; ) { int k = i, n = 0; while (k < lines.Length && (n == 0 || n + lines[k].Length < size)) n += lines[k++].Length + 1; bits.Add(new Source9 { Name = s.Name, Text = string.Join("\n", lines, i, k - i), Part = true }); if (k >= lines.Length) break; int back = k, m = 0; while (back > i + 1 && m + lines[back - 1].Length < over) m += lines[--back].Length + 1; i = back; }
            System.Threading.Tasks.Parallel.ForEach(bits, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 8 }, b => Prose9(cols, b)); foreach (var b in bits) { Joined9(s.Rows, b.Rows); if (b.Odd != null && s.Odd == null) s.Odd = b.Odd; }
        }
        /// <summary>Rows of the next piece behind those of the last one. The end of one and the beginning of the other may be the same rows, and the one that was cut off has cells missing.</summary>
        internal static void Joined9(List<string[]> all, List<string[]> next)
        {
            Func<string[], string[], bool> like = (a, b) => { int same = 0; for (int i = 0; i < a.Length; i++) { string x = a[i].Trim(), y = b[i].Trim(); if (x.Length == 0 || y.Length == 0) continue; if (x != y && !(Regex.IsMatch(x.Length < y.Length ? x : y, @"[^\d.,:：%\-/ ]") && (x.StartsWith(y, StringComparison.Ordinal) || y.StartsWith(x, StringComparison.Ordinal) || x.EndsWith(y, StringComparison.Ordinal) || y.EndsWith(x, StringComparison.Ordinal)))) return false; same++; } return same > 0; };
            for (int k = Math.Min(all.Count, next.Count); k > 0; k--) { bool fits = true; for (int i = 0; i < k && fits; i++) fits = like(all[all.Count - k + i], next[i]); if (!fits) continue; for (int i = 0; i < k; i++) { var a = all[all.Count - k + i]; var b = next[i]; for (int c = 0; c < a.Length; c++) if (b[c].Trim().Length > a[c].Trim().Length) a[c] = b[c]; } all.AddRange(next.Skip(k)); return; } all.AddRange(next);
        }

        static readonly Regex grouped8 = new Regex(@"^[-+]?\d{1,3}(?:[,，]\d{3})+(?:\.\d+)?$");
        /// <summary>A table taken out of running text or out of pictures. Every cell is looked up in the text, and pictures are read by both models: nothing in it has been made up, and it takes a fraction of the time that writing a program for it would.</summary>
        public Stock Drawn9(string columns, string of, Func<string, string> text)
        {
            if (Think == null) throw new Miss("现在问不了模型，自己读了再写"); var cols = Columns9(columns); if (cols.Count == 0) throw new Miss("要抄哪几列没有写，写成 extract 列1,列2 from {甲} 为 {表}"); var src = new List<Source9>(); foreach (Match m in Regex.Matches(of, @"\{\s*([^{}]{1,60}?)\s*\}")) { string t = text(m.Groups[1].Value); if (t == null) throw new Miss("没有叫 {" + m.Groups[1].Value + "} 的资料"); src.Add(new Source9 { Name = m.Groups[1].Value, Text = t }); }
            if (src.Count == 0) src = From9(of, new Outcome()); if (src.Count > 1) cols.RemoveAll(c => Regex.IsMatch(c.Name, "^(?:文件名|文件|图片名?|来源)$")); string kept = only8; only8 = ""; titles9 = true; try { System.Threading.Tasks.Parallel.ForEach(src, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 5 }, s => { if (s.Shown != null) Picture9(cols, s, null); else Linked9(cols, s); }); } finally { only8 = kept; titles9 = false; } string twice8 = Doubles8(src);
            if (src.All(s => s.Rows.Count == 0)) throw new Miss("里面没有找到 " + string.Join("、", cols.Select(c => c.Name)) + (src[0].Odd != null ? "：" + src[0].Odd : "")); bool bare8 = false; for (int c = 0; c < cols.Count; c++) { var cells8 = src.SelectMany(s => s.Rows).Where(x => c < x.Length).Select(x => x[c].Trim()).ToList(); if (!cells8.Any(x => grouped8.IsMatch(x)) || !cells8.All(x => grouped8.IsMatch(x) || Regex.IsMatch(x, @"^[-+]?\d*(?:\.\d+)?$|^[-—–/\s无]*$"))) continue; foreach (var x in src.SelectMany(s => s.Rows)) if (c < x.Length && grouped8.IsMatch(x[c].Trim())) x[c] = x[c].Trim().Replace(",", "").Replace("，", ""); bare8 = true; } Func<string, string> cell = x => x.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + x.Replace("\"", "\"\"") + "\"" : x; bool many = src.Count > 1; var rows = new List<string> { (many ? "文件名," : "") + string.Join(",", cols.Select(c => cell(c.Name))) }; foreach (var s in src) foreach (var r in s.Rows) rows.Add((many ? cell(s.Name) + "," : "") + string.Join(",", r.Select(x => cell(x.Trim()))));
            var made9 = new Stock { Title = "抄出来的表", Text = string.Join("\n", rows) }; made9.Sure.Add("一共 " + (rows.Count - 1) + " 行" + (src.Any(s => s.Shown != null) ? "，图由两个模型各看了一遍" : cols.Any(c => c.Judged) ? "" : "，每一格都在原文里核对过")); if (bare8) made9.Sure.Add("数里的千分位逗号已经去掉，能直接拿来算"); if (twice8 != null) made9.Sure.Add(twice8 + "，多的那张没有抄进来。告诉他一声"); foreach (var s in src.Where(x => x.Twin == null && (x.Odd != null || x.Rows.Count == 0))) made9.Sure.Add((many ? s.Name + "：" : "") + (s.Odd ?? "里面没有找到")); return made9;
        }

        string pages9 = ""; internal string Pages9 { get { return pages9; } }       // what the maker of slides says about its pages
        static string Rows9(string text) { int n = Audit.Rows(text); return n > 0 ? "，表头下面有 " + n + " 行" : ""; }

        /// <summary>Pictures made smaller, turned, cut, turned into another kind or put together in one PDF. What is there already stays.</summary>
        public string Pictured9(List<string> from, string how, string to)
        {
            to = Disk.Theirs9(Environment.ExpandEnvironmentVariables(to.Trim())); if (from.Count == 1 && from[0].Contains("*")) { string dir = Path.GetDirectoryName(from[0]); from = Directory.Exists(dir) ? Directory.GetFiles(dir, Path.GetFileName(from[0])).Where(f => Regex.IsMatch(f, @"\.(?:jpe?g|png|bmp|gif|tiff?|webp|heic|jfif)$", RegexOptions.IgnoreCase)).ToList() : from; } var gone = from.Where(f => !File.Exists(f)).ToList(); if (from.Count == 0 || gone.Count > 0) throw new Miss(from.Count == 0 ? "没有找到图片" : Paper.Absent(gone[0])); if (!Regex.IsMatch(to, @"^[A-Za-z]:\\")) throw new Miss("-> 后面要写完整路径"); from = from.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
            string kind = Path.GetExtension(to).ToLowerInvariant(), odd = Make.Odd(how); if (odd != null) throw new Miss("image 不会「" + odd + "」，图没有动。它会：写「字」 右下角、小于 200KB、宽 1080、转 90、裁 3:4、上下拼、左右拼、换格式。要它做的事只写这些，别的照实告诉他做不了"); int join = Make.Joined(how); Disk.Mine(new[] { to }, "写"); var said = new List<string>(); try
            {
                if (join > 0 && kind != ".pdf") { if (from.Count < 2) throw new Miss("拼图至少要两张"); string end = kind.Length == 0 ? ".jpg" : kind; Size s; byte[] b = Make.Strip(from, how, ref end, out s); string at = kind.Length == 0 ? Path.Combine(to, "拼图.jpg") : Path.ChangeExtension(to, end); at = Fresh9(at); File.WriteAllBytes(at, b); Undo.Made(at); made.Add(at); Agreed.Add(at); return from.Count + " 张" + (join == 2 ? "左右" : "上下") + "拼成了一张：" + at + "，" + s.Width + "×" + s.Height + "，" + Stuff.Told(b.Length) + "，次序是 " + string.Join("、", from.Select(Path.GetFileName).Take(12)); }
                if (kind == ".pdf") { byte[] b = Make.Album(from, how); to = Fresh9(to); File.WriteAllBytes(to, b); Undo.Made(to); made.Add(to); Agreed.Add(to); return from.Count + " 张合成了一个 PDF，一张一页：" + to + "，" + Stuff.Told(b.Length); }
                bool many = kind.Length == 0 || to.EndsWith("\\", StringComparison.Ordinal) || Path.GetFileName(to).Contains("*") || from.Count > 1; string into = many ? (kind.Length > 0 && !to.EndsWith("\\", StringComparison.Ordinal) ? Path.GetDirectoryName(to) : to.TrimEnd('\\')) : Path.GetDirectoryName(to); foreach (var f in from)
                {
                    string end = many && kind.Length == 0 || to.EndsWith("\\", StringComparison.Ordinal) ? Path.GetExtension(f).ToLowerInvariant() : kind; if (end == ".heic" || end == ".webp" || end == ".jfif") end = ".jpg"; Size s; if (!Make.Asks(how) && string.Equals(end.Replace("jpeg", "jpg"), Path.GetExtension(f).ToLowerInvariant().Replace("jpeg", "jpg"), StringComparison.Ordinal)) throw new Miss("这一行没有说要对图做什么，照原样再存一张没有用。要做的写在图的后面，比如 写「字」 右下角、宽 1080、小于 200KB；只是要一份一样的，用 copy"); byte[] b = Make.Picture(f, how, ref end, out s); string at = many ? Path.Combine(into, Path.GetFileNameWithoutExtension(f) + end) : Path.ChangeExtension(to, end); if (string.Equals(at, f, StringComparison.OrdinalIgnoreCase)) at = Path.Combine(into, Path.GetFileNameWithoutExtension(f) + "_新" + end); at = Fresh9(at); File.WriteAllBytes(at, b); Undo.Made(at); made.Add(at); Agreed.Add(at); if (from.Count <= 4) papers.Add(at); said.Add(Path.GetFileName(at) + "（" + Stuff.Told(new FileInfo(f).Length) + " → " + Stuff.Told(b.Length) + "，" + s.Width + "×" + s.Height + "）");
                } return said.Count + " 张好了，在 " + into + "：" + string.Join("、", said.Take(12)) + (said.Count > 12 ? " 等" : "");
            } catch (IOException e) { throw new Miss("图片没有存成：" + e.Message); } catch (UnauthorizedAccessException) { throw new Miss("那里不让写，换个地方，比如桌面"); }
        }
        /// <summary>A code to point a telephone at. It is read back before anybody gets it.</summary>
        public string Coded9(string text, string to)
        {
            string how = Store9(to, text, x => { byte[] b = Codes.Picture(x, Path.GetExtension(to).ToLowerInvariant() == ".png" ? ".png" : ".jpg"); var back = Codes.Read(b); if (back.Count != 1 || back[0] != x) throw new Miss("二维码做出来自己读不回来，没有存"); return b; }); return how + "，" + Make.shot + "，读回来核对过，一字不差";
        }
        /// <summary>A film with its words written into the picture.</summary>
        public string Burned9(string film, string words, string to, Action<string> say, CancellationToken stop)
        {
            to = Disk.Theirs9(Environment.ExpandEnvironmentVariables(to.Trim())); foreach (var f in new[] { film, words }) if (!File.Exists(f)) throw new Miss(Paper.Absent(f)); if (!Regex.IsMatch(to, @"^[A-Za-z]:\\.+\.mp4$", RegexOptions.IgnoreCase)) throw new Miss("带字幕的视频存成 .mp4，-> 后面写完整路径"); Disk.Mine(new[] { to }, "写"); to = Fresh9(to); string how; var lines = Film.Read(Stuff.Decode(File.ReadAllBytes(words), out how)); if (lines.Count == 0) throw new Miss("「" + Path.GetFileName(words) + "」里没有读到带时间的字幕"); string told = Film.Burn(film, lines, to, say, stop); Undo.Made(to); made.Add(to); Agreed.Add(to); return told;
        }
        /// <summary>Recordings and films in another kind, smaller, cut, or several made into one. The originals stay.</summary>
        public string Filmed9(List<string> from, string how, string to, Action<string> say, CancellationToken stop)
        {
            to = Disk.Theirs9(Environment.ExpandEnvironmentVariables(to.Trim())); if (from.Count == 1 && from[0].Contains("*")) { string dir = Path.GetDirectoryName(from[0]); if (Directory.Exists(dir)) from = Directory.GetFiles(dir, Path.GetFileName(from[0])).Where(f => Film.Kinds.IsMatch(f)).OrderBy(f => f, new Yanzi.Folder.Natural()).ToList(); } var gone = from.Where(f => !File.Exists(f)).ToList(); if (from.Count == 0 || gone.Count > 0) throw new Miss(from.Count == 0 ? "没有找到声音或视频" : Paper.Absent(gone[0])); if (!Regex.IsMatch(to, @"^[A-Za-z]:\\")) throw new Miss("-> 后面要写完整路径"); Disk.Mine(new[] { to }, "写"); string odd = Film.Odd(how); if (odd != null) throw new Miss("「" + odd + "」这里做不了，什么都没有动。能做的是：换格式、剪出一段（从 0:30 到 1:20）、小于 20MB、720p、去掉声音、几个接成一段。加字幕另有写法：media 视频 字幕 C:\\…\\名字.srt -> 新视频.mp4。变速、调大小声要用别的软件，照实告诉他");
            string kind = Path.GetExtension(to).ToLowerInvariant(); bool each = kind.Length == 0 || to.EndsWith("\\", StringComparison.Ordinal) || Path.GetFileName(to).Contains("*"); if (kind.Length > 0 && !Regex.IsMatch(kind, "^\\.(?:mp3|m4a|aac|wav|wma|flac|mp4|wmv|avi)$")) throw new Miss("Windows 自己存不了 " + kind + "。声音存 .mp3 或 .m4a，视频存 .mp4"); var said = new List<string>(); try
            {
                if (from.Count > 1 && !each) { if (how.Trim(' ', ',', '，').Length > 0 && !Regex.IsMatch(how, @"^[\s，,]*(?:接[成起来]*|合[成并]*|拼[成接]*|连[成起来]*)*\s*一?[段个]?[\s，,]*$")) throw new Miss("接成一段的时候不能同时剪或者压小，什么都没有动。先接好，再给接好的那个写一行 media"); to = Fresh9(to); string one = Film.Join(from, to, say, stop); Undo.Made(to); made.Add(to); Agreed.Add(to); return one; }
                string into = kind.Length > 0 && !to.EndsWith("\\", StringComparison.Ordinal) ? Path.GetDirectoryName(to) : to.TrimEnd('\\'); foreach (var f in from)
                {
                    string end = kind.Length > 0 && !to.EndsWith("\\", StringComparison.Ordinal) ? kind : Path.GetExtension(f).ToLowerInvariant(); if (!Regex.IsMatch(end, "^\\.(?:mp3|m4a|aac|wav|wma|flac|mp4|wmv|avi)$")) end = Film.Sounds.IsMatch(f) || Regex.IsMatch(end, "ogg|amr") ? ".m4a" : ".mp4"; string at = each ? Path.Combine(into, Path.GetFileNameWithoutExtension(f) + end) : to; if (string.Equals(at, f, StringComparison.OrdinalIgnoreCase)) at = Path.Combine(into, Path.GetFileNameWithoutExtension(f) + "_新" + end); at = Fresh9(at); said.Add(Film.Turn(f, at, how, say, stop)); Undo.Made(at); made.Add(at); Agreed.Add(at);
                } return said.Count == 1 ? "好了，" + said[0] : said.Count + " 个都好了：\n- " + string.Join("\n- ", said);
            } catch (IOException e) { throw new Miss("没有存成：" + e.Message); } catch (UnauthorizedAccessException) { throw new Miss("那里不让写，换个地方，比如桌面"); }
        }

        /// <summary>Presentations, documents, workbooks and PDF files made small enough to be sent. The originals stay.</summary>
        public string Slimmed9(List<string> from, string how, string to, CancellationToken stop)
        {
            to = Disk.Theirs9(Environment.ExpandEnvironmentVariables(to.Trim())); if (!Regex.IsMatch(to, @"^[A-Za-z]:\\")) throw new Miss("-> 后面要写完整路径"); Disk.Mine(new[] { to }, "写"); string odd = Slim.Odd(how); if (odd != null) throw new Miss("shrink 只会压小，不会「" + odd + "」，什么都没有动。后面只写要多小，比如 小于 20MB"); long limit = Slim.Limit(how); var gone = from.Where(f => !File.Exists(f)).ToList(); if (from.Count == 0 || gone.Count > 0) throw new Miss(from.Count == 0 ? "没有找到要压的文件" : Paper.Absent(gone[0])); bool each = from.Count > 1 || Path.GetExtension(to).Length == 0 || to.EndsWith("\\", StringComparison.Ordinal); var said = new List<string>(); try
            {
                foreach (var f in from)
                {
                    byte[] b; try { b = Paper.Bytes(f, 700000000); } catch (IOException) { string who = Stuff.Holder(f); throw new Miss("「" + Path.GetFileName(f) + "」正被" + (who == null ? "别的程序" : "「" + who + "」") + "占着，现在读不了"); }
                    string into = each ? (Path.GetExtension(to).Length == 0 || to.EndsWith("\\", StringComparison.Ordinal) ? to.TrimEnd('\\') : Path.GetDirectoryName(to)) : Path.GetDirectoryName(to), at = each ? Path.Combine(into, Path.GetFileName(f)) : Path.ChangeExtension(to, Path.GetExtension(f)); if (string.Equals(at, f, StringComparison.OrdinalIgnoreCase)) at = Path.Combine(into, Path.GetFileNameWithoutExtension(f) + "_小" + Path.GetExtension(f)); bool signed = Stuff.Kind(b) == "pdf" && Pdf.Signed(b); string told; byte[] o = Slim.Of(b, Path.GetFileName(f), limit, stop, out told); at = Fresh9(at); File.WriteAllBytes(at, o); Undo.Made(at); made.Add(at); Agreed.Add(at); said.Add(at + "，" + told + (signed ? "。原件里有电子签名，压小的这份验不了签" : ""));
                } return (said.Count == 1 ? "好了，" : said.Count + " 个都好了：") + string.Join("；", said) + "。原件没有动";
            } catch (IOException e) { throw new Miss("没有存成：" + e.Message); } catch (UnauthorizedAccessException) { throw new Miss("那里不让写，换个地方，比如桌面"); }
        }

        static readonly Regex leaf9 = new Regex(@"\.(?:pdf|jpe?g|png|bmp|gif|tiff?)(?![A-Za-z])", RegexOptions.IgnoreCase);
        /// <summary>C:\a.pdf 第 1,3 页, b.pdf: every file with what is said behind it. A name begins behind the last comma, or where a drive is named.</summary>
        internal static List<KeyValuePair<string, string>> Leafed9(string what)
        {
            var o = new List<KeyValuePair<string, string>>(); string path = null; int from = 0; foreach (Match m in leaf9.Matches(what))
            {
                string mid = what.Substring(from, m.Index - from), how = ""; int cut = Regex.Match(mid, @"[「""“]?[A-Za-z]:\\").Index; if (!Regex.IsMatch(mid, @"[A-Za-z]:\\")) cut = path == null ? 0 : mid.LastIndexOfAny(new[] { ',', '，', '、', ';', '；', '+', '＋' }) + 1; if (path != null) { how = mid.Substring(0, cut).Trim(' ', ',', '，', '、', ';', '；', '+', '＋', '」', '"', '”'); o.Add(new KeyValuePair<string, string>(path, how)); } path = (mid.Substring(cut) + m.Value).Trim().Trim('「', '」', '"', '“', '”').Trim(); from = m.Index + m.Length;
            }
            if (path != null) o.Add(new KeyValuePair<string, string>(path, what.Substring(from).Trim(' ', '」', '"', '”'))); return o;
        }
        /// <summary>Pages of PDF files: taken out, put together, turned, or every one in a file of its own. what: C:\a.pdf 第 2-4 页, b.pdf, 封面.jpg</summary>
        public string Bound9(string what, string to)
        {
            to = Disk.Theirs9(Environment.ExpandEnvironmentVariables(to.Trim())); if (!Regex.IsMatch(to, @"^[A-Za-z]:\\")) throw new Miss("-> 后面要写完整路径"); Disk.Mine(new[] { to }, "写"); var parts = new List<Pdf.Part>(); var from = new List<string>(); string dir = null; bool signed = false; var turned = Regex.Match(what, @"(?<left>向左|逆时针)?[^\d]{0,4}转\s*(?<n>90|180|270)"); int turn = turned.Success ? int.Parse(turned.Groups["n"].Value) * (turned.Groups["left"].Success ? -1 : 1) : 0; bool bare = Pdf.Bares.IsMatch(what);
            foreach (var m in Leafed9(what.Trim())) { string p = m.Key; if (Regex.IsMatch(p, @"^[A-Za-z]:\\")) dir = Path.GetDirectoryName(p); else if (dir != null) p = Path.Combine(dir, p); var some = Path.GetFileName(p).Contains("*") && Directory.Exists(dir) ? Directory.GetFiles(dir, Path.GetFileName(p)).OrderBy(f => f, new Yanzi.Folder.Natural()).ToList() : new List<string> { p }; if (some.Count == 0) throw new Miss("「" + dir + "」里没有 " + Path.GetFileName(p)); foreach (var f in some) { if (!File.Exists(f)) throw new Miss(Paper.Absent(f)); from.Add(f); byte[] b; if (f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) { try { b = Paper.Bytes(f, 400000000); } catch (IOException) { string who = Stuff.Holder(f); throw new Miss("「" + Path.GetFileName(f) + "」正被" + (who == null ? "别的程序" : "「" + who + "」") + "占着，现在读不了"); } if (Stuff.Kind(b) != "pdf") throw new Miss("「" + Path.GetFileName(f) + "」其实不是 PDF"); signed |= Pdf.Signed(b); } else b = Make.Album(new List<string> { f }, ""); parts.Add(new Pdf.Part { File = b, Name = Path.GetFileName(f), Which = m.Value, Turn = turn, Bare = bare }); } }
            if (parts.Count == 0) throw new Miss("没有看懂是哪个 PDF。写成 pdf C:\\目录\\a.pdf 第 2-4 页, b.pdf -> C:\\目录\\新.pdf"); string note = signed ? "。原件里有电子签名，新的这份验不了签，要验签得用原件" : ""; var many = Regex.Match(what, @"每\s*(?<n>\d+|[一二两三四五六七八九十]+)?\s*页"); int count; try
            {
                if (many.Success || !to.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    if (bare) throw new Miss("拆开和去掉空白页分两步：先 pdf 原件 去掉空白页 -> 新的，再拿新的每页拆开"); int step = many.Groups["n"].Success ? Math.Max(1, Num9(many.Groups["n"].Value)) : 1; string into = to.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(to) : to.TrimEnd('\\'); var said = new List<string>(); foreach (var p in parts) { int n = Pdf.Count(p.File); if (n == 0) throw new Miss("「" + p.Name + "」读不出页，可能加了密或者坏了"); if (n / step > 2000) throw new Miss("要拆出 " + n / step + " 个文件，太多了"); for (int i = 1; i <= n; i += step) { int end = Math.Min(n, i + step - 1); string at = Path.Combine(into, Path.GetFileNameWithoutExtension(p.Name) + (step == 1 ? "_第" + i.ToString(n > 99 ? "000" : n > 9 ? "00" : "0") + "页" : "_" + i + "-" + end + "页") + ".pdf"); at = Fresh9(at); byte[] b = Pdf.Bound(new[] { new Pdf.Part { File = p.File, Name = p.Name, Which = i + "-" + end, Turn = p.Turn } }, out count); File.WriteAllBytes(at, b); Undo.Made(at); made.Add(at); Agreed.Add(at); said.Add(Path.GetFileName(at)); } } return "拆成了 " + said.Count + " 个，在 " + into + "：" + string.Join("、", said.Take(8)) + (said.Count > 8 ? " 等" : "") + note;
                }
                byte[] one = Pdf.Bound(parts, out count); if (from.Any(f => string.Equals(f, to, StringComparison.OrdinalIgnoreCase))) throw new Miss("新的不能盖在原件上，换个名字"); to = Fresh9(to); File.WriteAllBytes(to, one); Undo.Made(to); made.Add(to); Agreed.Add(to); papers.Remove(to); papers.Add(to); return "好了，" + to + "，" + count + " 页，" + Stuff.Told(one.Length) + (parts.Count > 1 ? "，次序是 " + string.Join("、", parts.Select(p => p.Name)) : "") + (bare ? parts.All(p => p.Left.Count == 0) ? "。一页一页看过，没有空白页，都留着" : "。去掉的空白页：" + string.Join("；", parts.Where(p => p.Left.Count > 0).Select(p => p.Name + " 第 " + string.Join("、", p.Left) + " 页")) : "") + "，留下的每一页都是原样" + note;
            } catch (IOException e) { throw new Miss("没有存成：" + e.Message); } catch (UnauthorizedAccessException) { throw new Miss("那里不让写，换个地方，比如桌面"); }
        }
        static int Num9(string s) { int n; return int.TryParse(s, out n) ? n : Math.Max(1, "零一二三四五六七八九十".IndexOf(s.Replace('两', '二'), StringComparison.Ordinal)); }

        /// <summary>One file for each row: the words of the heading, wherever they stand in the pattern, give way to what the row holds.</summary>
        /// <summary>The heads of a list as they stand in the pattern: 姓名 is 【姓名】 there. A place that is left over takes the one column that is left over and has the same words in it. Says which.</summary>
        internal static string Placed9(string pattern, string[] heads)
        {
            string told = ""; var forms = new[] { "【{0}】", "{{{{{0}}}}}", "{{{0}}}", "<<{0}>>", "«{0}»", "〔{0}〕", "[{0}]", "［{0}］", "《{0}》" }; for (int i = 0; i < heads.Length; i++) { string h = heads[i]; if (h.Length == 0 || forms.Any(f => { string x = string.Format(f, "|"); return h.StartsWith(x.Substring(0, x.IndexOf('|')), StringComparison.Ordinal); })) continue; string form = forms.Select(f => string.Format(f, h)).FirstOrDefault(pattern.Contains); if (form != null) heads[i] = form; }
            var gaps = Regex.Matches(pattern, @"【([^【】\n]{1,20})】").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().Where(g => !heads.Contains("【" + g + "】")).ToList(); foreach (var g in gaps) { var like = Enumerable.Range(0, heads.Length).Where(i => heads[i].Length > 1 && heads[i][0] != '【' && !pattern.Contains(heads[i]) && (heads[i].Contains(g) || g.Contains(heads[i]))).ToList(); if (like.Count != 1 || gaps.Count(x => heads[like[0]].Contains(x) || x.Contains(heads[like[0]])) != 1) continue; told += "，【" + g + "】填的是「" + heads[like[0]] + "」那一列"; heads[like[0]] = "【" + g + "】"; } return told;
        }

        public string Merged9(Stock pattern, string list, string to)
        {
            to = Disk.Theirs9(Environment.ExpandEnvironmentVariables(to.Trim())); if (!Regex.IsMatch(to, @"^[A-Za-z]:\\")) throw new Miss("-> 后面要写完整路径"); string from = pattern.From ?? pattern.Path, end = Path.GetExtension(to).ToLowerInvariant(); if (end.Length == 0) throw new Miss("-> 后面要写到文件名，比如 C:\\目录\\通知_【姓名】.docx"); bool word = end == ".docx"; if (word && (from == null || !from.EndsWith(".docx", StringComparison.OrdinalIgnoreCase))) throw new Miss("模板不是 Word 文件，只能存成文字类的，或者先把模板存成 .docx");
            var rows = Make.Table(list.Replace("\r\n", "\n")).Where(r => r.Any(x => x.Trim().Length > 0)).ToList(); if (rows.Count < 2) throw new Miss("名单里没有内容。第一行写模板里要换掉的原字，下面一行一份"); if (rows.Count > 501) throw new Miss("一次最多 500 份"); var heads = rows[0].Select(x => x.Trim()).ToArray(); string taken = Placed9(pattern.Text, heads); var there = Enumerable.Range(0, heads.Length).Where(i => heads[i].Length > 0 && pattern.Text.Contains(heads[i])).ToArray(); if (there.Length == 0) throw new Miss("名单的表头「" + string.Join("」「", heads.Take(8)) + "」没有一个在模板里。表头要写模板里原原本本的字，比如 【姓名】"); string name = Path.GetFileName(to); foreach (var h in heads.Where(h => h.Length > 2 && !char.IsLetterOrDigit(h[0]))) { string bare = h.Trim('【', '】', '{', '}', '<', '>', '«', '»', '〔', '〕', '[', ']', '［', '］', '《', '》'); if (!name.Contains(h) && bare.Length > 0 && name.Contains(bare)) name = name.Replace(bare, h); } if (rows.Count > 2 && !heads.Any(h => h.Length > 0 && name.Contains(h))) throw new Miss("文件名里要带一列的表头，不然几份会叫同一个名字，比如 " + Path.Combine(Path.GetDirectoryName(to), "通知_" + heads[there[0]] + end));
            var said = new List<string>(); foreach (var r in rows.Skip(1)) { Func<int, string> cell = i => i < r.Length ? r[i].Trim() : ""; string at = Path.Combine(Path.GetDirectoryName(to), Regex.Replace(Enumerable.Range(0, heads.Length).Where(i => heads[i].Length > 0).OrderByDescending(i => heads[i].Length).Aggregate(name, (s, i) => s.Replace(heads[i], cell(i))), @"[\\/:*?""<>|]", "-")); for (int k = 2; File.Exists(at); k++) at = Path.Combine(Path.GetDirectoryName(to), Path.GetFileNameWithoutExtension(name) == "" ? k + end : Regex.Replace(Path.GetFileNameWithoutExtension(at), @"_\d+$", "") + "_" + k + end); var swaps = there.OrderByDescending(i => heads[i].Length).Select(i => new KeyValuePair<string, string>(heads[i], cell(i))).ToList(); if (word) Store9(at, "", x => Make.Edited(from, swaps)); else Store9(at, swaps.Aggregate(pattern.Text, (s, x) => s.Replace(x.Key, x.Value))); said.Add(Path.GetFileName(at)); }
            var left = heads.Where((h, i) => h.Length > 0 && !there.Contains(i) && !name.Contains(h)).ToArray(); var gaps = heads.Any(h => h.StartsWith("【", StringComparison.Ordinal)) ? Regex.Matches(pattern.Text, "【[^【】\n]{1,20}】").Cast<Match>().Select(x => x.Value).Distinct().Where(x => !heads.Contains(x)).ToArray() : new string[0]; if (gaps.Length > 0) taken += "。模板里还有" + string.Join("", gaps) + "没有填上，名单里没有这一列"; return "做好 " + said.Count + " 份，在 " + Path.GetDirectoryName(to) + "：" + string.Join("、", said.Take(12)) + (said.Count > 12 ? " 等" : "") + "，原来的版式没有动" + taken + (left.Length > 0 ? "。模板里没有「" + string.Join("」「", left) + "」这几个字，这几列没有用上" : "");
        }

        /// <summary>Things that lie in an archive are taken out to where only this program looks, so that they can be worked on. gone: what is to be cleared away afterwards.</summary>
        public static List<string> Lent9(List<string> files, out string gone)
        {
            gone = null; var o = new List<string>(); foreach (var f in files) { var m = Paper.Inner.Match(f); if (!m.Success || File.Exists(f) || !File.Exists(m.Groups["z"].Value)) { o.Add(f); continue; } if (gone == null) { gone = Path.Combine(Path.GetTempPath(), "yanzi-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(gone); } o.AddRange(Paper.Out(m.Groups["z"].Value, new[] { m.Groups["e"].Value }, gone)); } return o;
        }
        /// <summary>Some of what lies in an archive, put into a folder.</summary>
        public string Unpacked9(List<string> files, string to)
        {
            to = Disk.Theirs9(Environment.ExpandEnvironmentVariables(to.Trim())).TrimEnd('\\'); Disk.Mine(new[] { to + "\\x" }, "放"); if (!Directory.Exists(to)) { Directory.CreateDirectory(to); Undo.Made(to); } var o = new List<string>(); foreach (var g in files.GroupBy(f => Paper.Inner.Match(f).Groups["z"].Value)) o.AddRange(Paper.Out(g.Key, g.Select(f => Paper.Inner.Match(f).Groups["e"].Value), to)); foreach (var f in o) { Undo.Made(f); made.Add(f); Agreed.Add(f); } return "取出来 " + o.Count + " 个，放在 " + to + "：" + string.Join("、", o.Take(12).Select(Path.GetFileName)) + "。压缩包没有动";
        }

        static readonly Regex hands9 = new Regex("上传|传到|传上|传给|传一?下|发到|发给|寄给|附件|附上|投稿|投递|提交|导入|发布|上架|头像|识图|以图搜|upload|attach", RegexOptions.IgnoreCase), asksfile9 = new Regex("^(?:打开|选择|浏览|上传|open|choose|select|file upload)", RegexOptions.IgnoreCase);
        public bool Handing;       // they have said that a file of theirs may go to a web page
        internal static bool Hands9(string words) { return hands9.IsMatch(words ?? ""); }
        /// <summary>A web page asks for a file. What it is given leaves this machine for good: that is for the person to say.</summary>
        void Kept9(Act a)
        {
            if (a.Verb == "wait" || a.Verb == "look" || a.Verb == "get" || a.Verb == "read" || a.Verb == "ask" || a.Verb == "switch" || a.Verb == "close") return; var front = Windows.Describe(Native.GetForegroundWindow()); if (!Dialog(front) || !Web(front) || !asksfile9.IsMatch(front.Title.Trim()) || Handing || hands9.IsMatch(Goal ?? "") || Notes.Any(n => n.StartsWith("用户说：", StringComparison.Ordinal) && hands9.IsMatch(n))) return;
            if (a.Verb == "key" && Regex.IsMatch(a.Text ?? "", @"^\s*(?:esc|escape|alt\+f4)\s*$", RegexOptions.IgnoreCase) || a.Verb == "click" && Regex.IsMatch(a.Target ?? "", "取消|关闭|cancel|close", RegexOptions.IgnoreCase)) return;
            throw new Miss("是网页在要文件，给了它就传到别人的网站上去了，他没有说过可以，没有给。先 key esc 关掉，换个在这台电脑上就能做的办法（media、image、pdf、js）；真的非传不可，先 ask 他，说清是哪个网站");
        }

        /// <summary>A place for something new: its folder is there, and nothing else has its name.</summary>
        string Fresh9(string path) { string dir = Path.GetDirectoryName(path); if (!Directory.Exists(dir)) { Directory.CreateDirectory(dir); Undo.Made(dir); } return Vacant9(path); }

        /// <summary>What was there before stays as it is: a new file with a taken name gets the next free one, "(2)", and that is said.</summary>
        internal string Vacant9(string path)
        {
            if (!File.Exists(path) || made.Contains(path)) return path; if (Ours8(path)) { Undo.Keep(path); return path; } string dir = Path.GetDirectoryName(path), name = Path.GetFileNameWithoutExtension(path), end = Path.GetExtension(path); for (int n = 2; n < 100; n++) { string p = Path.Combine(dir, name + " (" + n + ")" + end); if (File.Exists(p) && !made.Contains(p)) continue; Beside9 = "那里原来就有「" + Path.GetFileName(path) + "」，没有动它，这份叫「" + Path.GetFileName(p) + "」，答的时候说一声"; return p; } throw new Miss("已经有「" + Path.GetFileName(path) + "」了，没有盖掉它。换个名字");
        }
        internal string Beside9;

        /// <summary>What they had marked in that window: files, or words with what stands around them.</summary>
        /// <summary>The same, when another window has come in front of the folder: the uppermost folder in which something is marked.</summary>
        public static Marks Near9() { foreach (var w in Windows.All().Where(w => w.Class == "CabinetWClass").Take(5)) { var l = Picked(w.Handle); if (l.Count > 0) return new Marks { Files = l }; } return null; }
        public static Marks Marked9(IntPtr window)
        {
            var m = new Marks(); var w = Windows.Describe(window); if (w.Handle == IntPtr.Zero || w.App == "yanzi" || !Windows.Shown(window)) return m; if (w.Class == "CabinetWClass") { m.Files = Picked(window); return m; } if (Windows.Shell(w) || Windows.Bar(w)) return m; string around, words = new Reader().Marked(window, out around); if (words != null && words.Trim().Length > 1) { m.Words = words.Trim().Replace("\r\n", "\n").Replace('\r', '\n'); m.Around = around; } return m;
        }

        /// <summary>Puts new words in the place of those they have marked. The old ones are kept, so that one press brings them back.</summary>
        public string Swap9(string old, string text)
        {
            Back(); var front = Windows.Describe(Native.GetForegroundWindow()); string marked = reader.Mark9(old); if (marked == null) throw new Miss("他选中的那段字不在了，或者那里不能改字，没有换。把写好的放在 答： 里给他"); marked = marked.Replace("\r\n", "\n").Replace('\r', '\n'); text = text.Trim().Replace("\r\n", "\n"); var o = new Outcome();
            string bare = marked.Trim(); int at = marked.IndexOf(bare, StringComparison.Ordinal); Write((marked.Substring(0, at) + text + marked.Substring(at + bare.Length)).Replace("\n", "⏎"), eye.Now(), o);       // the line break that was marked with it stays
            for (long t = Clock.Ms; !reader.Holds9(text); Nap.For(60)) if (Clock.Ms - t > 1200) throw new Miss("没有换成" + (o.Note.Length > 0 ? "：" + o.Note : "，那里的字没有变")); IntPtr w = front.Handle; Undo.Did(Yanzi.Scene.Cut(text, 12), () => Again9(w, text, bare)); return "已经原地换好。还没有保存，存不存由他定";
        }
        static bool Again9(IntPtr window, string now, string was)
        {
            if (!Native.IsWindow(window)) return false; Windows.Raise(window); Nap.Fixed(150); var r = new Reader(); if (Native.GetForegroundWindow() != window || r.Mark9(now) == null) return false; if (!SaveAs.Insert(window, was.Replace("\n", "\r\n")) && !Hand.Paste(was, () => r.Holds9(was))) Hand.Type(was); for (long t = Clock.Ms; Clock.Ms - t < 1500; Nap.For(60)) if (r.Holds9(was)) return true; return false;
        }

        /// <summary>
        /// The text with some words of it changed: 「old」 => 「new」, one or several. All the rest stays as it is, to the letter, and need not be written again.
        /// </summary>
        /// <summary>The same changes, one by one.</summary>
        public static List<KeyValuePair<string, string>> Swaps(string how, Func<string, string> full = null) { return alter9.Matches(how).Cast<Match>().Select(m => new KeyValuePair<string, string>(m.Groups["a"].Value.Replace('⏎', '\n'), Lined9(full == null ? m.Groups["b"].Value : full(m.Groups["b"].Value)))).ToList(); }
        /// <summary>A change stands on one line, so a model writes the end of a line as \n: that is meant, unless it is part of a path.</summary>
        static string Lined9(string s) { return Regex.Replace(s.Replace('⏎', '\n'), @"(?<![A-Za-z]:\\[^\s，。；]{0,200})\\n(?![A-Za-z])", "\n"); }
        public static string Altered(string text, string how, out int places, Func<string, string> full = null)
        {
            places = 0; var l = alter9.Matches(how).Cast<Match>().ToList(); if (l.Count == 0) throw new Miss("change 要写成：change {甲} 「原来的字」 => 「新的字」 为 {稿}"); string s = text.Replace("\r\n", "\n"); foreach (var m in l)
            {
                string a = m.Groups["a"].Value.Replace('⏎', '\n'), b = Lined9(full == null ? m.Groups["b"].Value : full(m.Groups["b"].Value)); int n = Regex.Matches(s, Regex.Escape(a)).Count; if (n == 0 && a.Contains("\\n")) { a = Lined9(a); n = Regex.Matches(s, Regex.Escape(a)).Count; } if (n == 0) { var near = s.Split('\n').Where(x => x.Trim().Length > 0).OrderByDescending(x => a.Distinct().Count(c => x.IndexOf(c) >= 0)).Take(3); throw new Miss("原文里没有一字不差的「" + Yanzi.Scene.Cut(a, 60) + "」。像的有：" + string.Join(" ／ ", near.Select(x => Yanzi.Scene.Cut(x, 80)))); } s = s.Replace(a, b); places += n;
            } string twice = Twice9(text.Replace("\r\n", "\n"), s); if (twice != null) throw new Miss("换完这一句重复了，读不通：「" + Yanzi.Scene.Cut(twice, 90) + "」。整句重写：「原来的整句」 => 「新的整句」"); return s;
        }
        /// <summary>A sentence that says the same words twice since some of it was replaced. Null when all reads well.</summary>
        internal static string Twice9(string was, string now)
        {
            var old = new HashSet<string>(was.Split('\n')); foreach (var line in now.Split('\n').Where(x => !old.Contains(x))) foreach (var part in Regex.Split(line, "[，。；、！？,;!?|]"))
            {
                var m = Regex.Match(part, @"(?<w>[\u4e00-\u9fa5A-Za-z][\u4e00-\u9fa5A-Za-z ]{1,}[\u4e00-\u9fa5A-Za-z])[^：:/／＝=（）()]{0,12}\k<w>"); if (m.Success && m.Groups["w"].Value.Replace(" ", "").Length >= 3 && !was.Contains(m.Value)) return part.Trim();
            } return null;
        }
        static readonly Regex alter9 = new Regex(@"[「""“](?<a>.+?)[」""”]\s*(?:=>|->|→|＝>|改成|换成)\s*[「""“](?<b>.*?)[」""”](?=\s*(?:[；;，,、]|为|成|->|→|$|[「""“]))");

        /// <summary>Whether something with one of these names stands in the window in front.</summary>
        public bool Stands(Func<Item, bool> fits) { var s = reader.Read(900, true); return s.Items.Any(i => i.Window == s.Front.Handle && fits(i)); }
        /// <summary>The boxes below the draft that are still empty and that the page says have to be filled in.</summary>
        public string[] Blank9(string draft)
        {
            var at = Whereabouts(draft); if (at.IsEmpty) return new string[0]; var s = reader.Read(1200, true); var near = s.Items.Where(i => i.Window == s.Front.Handle && Math.Abs(i.Box.X - at.X) < at.Width + 200 && i.Box.Y > at.Bottom - 10 && i.Box.Y < at.Bottom + 900).ToList();
            return near.Where(i => i.Kind == "输入框" && string.IsNullOrEmpty(i.Value) && i.Name.Trim().Length > 0 && (must9.IsMatch(i.Name) || near.Any(x => x != i && must9.IsMatch(x.Name) && Math.Abs(x.Box.Y + x.Box.Height / 2 - i.Box.Y - i.Box.Height / 2) < 24))).Select(i => Regex.Replace(must9.Replace(i.Name, ""), @"[\s:：*«»\-—（）()]+$|^[\s*]+", "")).Where(x => x.Length > 0).Distinct().Take(4).ToArray();
        }
        static readonly Regex must9 = new Regex(@"必填|必须填|^\s*\*|\*\s*$|required", RegexOptions.IgnoreCase);

        /// <summary>Where on the screen something with this name is, for the card to come and sit beside it.</summary>
        public Rectangle Whereabouts(string name) { string k = Key(name.Trim().Trim('「', '」', '"')); if (k.Length == 0) return Rectangle.Empty; var n = numbered.Match(name.Trim()); var i = n.Success && Scene != null ? Scene.Items.FirstOrDefault(x => "e" + x.Id == name.Trim().ToLowerInvariant()) : null; if (i == null) i = reader.Read(900).Items.Where(x => Key(x.Name) == k).OrderBy(x => x.Kind == "输入框" || x.Kind == "文档" ? 0 : 1).FirstOrDefault(); return i == null ? Rectangle.Empty : i.Box; }
        static readonly Regex[] doors9 = { new Regex("扫码|二维码|扫一扫|QR ?code", RegexOptions.IgnoreCase), new Regex("密码|验证码|手机号|邮箱|账号|用户名|password|e-?mail|phone|user ?name", RegexOptions.IgnoreCase), new Regex(@"^(?:立即|马上)?\s*(?:登录|登入|登陆|sign ?in|log ?in)(?:/注册)?$", RegexOptions.IgnoreCase) };
        /// <summary>Which site the page in front belongs to (bilibili.com), and which window that is. Signing in may lead through other pages of the same site.</summary>
        public string Site9() { string a = null; try { a = Address(); } catch (Miss) { } var h = Regex.Match(a ?? "", @"^(?:https?://)?([^/:?#]+)", RegexOptions.IgnoreCase); if (!h.Success) return Windows.Describe(Native.GetForegroundWindow()).App; var p = h.Groups[1].Value.ToLowerInvariant().Split('.'); int n = p.Length > 2 && Regex.IsMatch(p[p.Length - 2], "^(com|net|org|gov|edu|co|ac)$") ? 3 : 2; return string.Join(".", p.Skip(Math.Max(0, p.Length - n))); }
        /// <summary>Whether there is a page at all: while one is loading, everything is gone from it for a moment.</summary>
        public bool Filled9() { var s = reader.Read(900, true); return s.Items.Count(i => i.Window == s.Front.Handle && i.Name.Trim().Length > 1) >= 14; }
        static bool Field9(Item i) { return doors9[0].IsMatch(i.Name) || i.Name.Trim().Length <= 24 && doors9[1].IsMatch(i.Name); }
        static readonly Regex signing9 = new Regex("登录|登入|登陆|扫码|sign ?in|log ?in", RegexOptions.IgnoreCase);
        /// <summary>Whether what is in front has a place to sign in at all, when that is what the person is asked for.</summary>
        public bool Doorway9(string words) { if (!signing9.IsMatch(words)) return true; try { var s = reader.Read(900, true); return s.Items.Any(i => i.Window == s.Front.Handle && (Field9(i) || signing9.IsMatch(i.Name) && i.Name.Trim().Length <= 24)); } catch (Miss) { return false; } }
        /// <summary>When a page only has the button that leads to signing in, it is pressed for them, so that the code and the fields are there when they are asked.</summary>
        public void Door9(string words)
        {
            if (!signing9.IsMatch(words) || !Web(Windows.Describe(Native.GetForegroundWindow()))) return;
            try
            {
                var s = reader.Read(900, true); var all = s.Items.Where(i => i.Window == s.Front.Handle && i.Box.Width > 1 && i.Box.Height > 1).ToList(); if (all.Any(Field9)) return; var door = all.Where(i => doors9[2].IsMatch(i.Name.Trim())).OrderByDescending(i => i.Box.Width * i.Box.Height).FirstOrDefault(); if (door == null) return;
                Hand.Click(door.Center, false, 1, null); for (long t = Clock.Ms; Clock.Ms - t < 4000; ) { Nap.For(200); s = reader.Read(900, true); if (s.Items.Any(i => i.Window == s.Front.Handle && i.Box.Width > 1 && Field9(i))) break; } Nap.Fixed(300);
            }
            catch (Miss) { }
        }
        /// <summary>Where the person has to do something with their own hands: around the code to scan and the boxes to fill in, or whatever else the words name.</summary>
        public Rectangle Place9(string words)
        {
            try
            {
                var s = reader.Read(900, true); var all = s.Items.Where(i => i.Window == s.Front.Handle && i.Box.Width > 1 && i.Box.Height > 1 && i.Box.Height < 500).ToList(); var o = Rectangle.Empty; foreach (var d in doors9) foreach (var i in all.Where(x => d == doors9[2] ? d.IsMatch(x.Name.Trim()) : Field9(x) && d.IsMatch(x.Name))) { if (o.IsEmpty) { o = i.Box; continue; } var near = o; near.Inflate(260, 220); if (near.IntersectsWith(i.Box) && (d != doors9[2] || i.Box.Y > o.Y - 40)) o = Rectangle.Union(o, i.Box); }
                if (o.IsEmpty) { var named = all.Where(x => x.Name.Trim().Length >= 2 && words.Contains(x.Name.Trim())).OrderByDescending(x => x.Name.Trim().Length).FirstOrDefault(); if (named != null) o = named.Box; } return o.IsEmpty ? Aimed : o;
            }
            catch (Miss) { return Aimed; }
        }
        /// <summary>The files that are marked in the folder window in front.</summary>
        public List<string> Chosen9() { var f = Windows.Describe(Native.GetForegroundWindow()); return f.Class == "CabinetWClass" ? Picked(f.Handle) : new List<string>(); }
        public Rectangle Aimed { get { return aimed == null ? Rectangle.Empty : aimed.Box; } }
    }

    /// <summary>What the person had marked when they called: words in a window, or files in a folder.</summary>
    sealed class Marks { public bool Pasted; public string Words, Around; public List<string> Files = new List<string>(); public bool Any { get { return Words != null || Files.Count > 0; } } public string Told { get { return Words != null ? Regex.Replace(Words, @"\s+", " ") : Files.Count == 1 ? System.IO.Path.GetFileName(Files[0]) : Files.Count + " 个文件：" + string.Join("、", Files.Take(6).Select(System.IO.Path.GetFileName)); } } }
}
