using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Yanzi
{
    sealed partial class Pilot
    {
        /// <summary>yanzi show …: for developing only, and never with a model. Marks, lessons and games on their own.</summary>
        public static int Show(string[] a, Eye eye)
        {
            string what = a.Length > 1 ? a[1] : ""; if (what == "sums")       // one line each: a claim, or 「said | wanted」
            {
                foreach (var l in File.ReadAllLines(a[2], Encoding.UTF8).Where(x => x.Trim().Length > 0)) { var two = l.Split('|'); if (l.StartsWith("? ", StringComparison.Ordinal)) { two = l.Substring(2).Split('|'); Console.WriteLine(l + "  → " + Sum.Right(two[0].Trim(), two[1].Trim())); } else Console.WriteLine(l + "  → " + (Sum.Wrong(l) ?? "holds")); } return 0;
            }
            if (what == "lesson")       // yanzi show lesson <file> [folder]: the pages of it as pictures, or what is wrong with it
            {
                var l1 = File.ReadAllLines(a[2], Encoding.UTF8); try { var l = Lesson.Of(l1[0].Trim('\uFEFF', ' '), l1.Skip(1).TakeWhile(x => !over9.IsMatch(x))); Console.WriteLine("ok " + l.Pages.Count + " pages, held " + l.Held); if (a.Length > 3) { Directory.CreateDirectory(a[3]); int k = 0; Action draw = () => { foreach (var p in l.Pages) { k++; using (var card = new Slip()) { card.Begin(new Rectangle(20, 1000, 40, 40), Rectangle.Empty, false); card.Tell(p.Title + "　" + k + "/" + l.Pages.Count); foreach (var w in p.Words) card.Tell(w); if (p.Ask != null) card.Tell(p.Ask); if (p.Pictured) card.Show((w, z) => p.Figure.Draw(w, z, p.At)); card.Soft = p.Ask != null; card.Add(Slip.Part.Choices, "", p.Ask != null ? new[] { "给点提示", "看答案" } : new[] { "下一步", "没懂" }); card.Add(Slip.Part.Line, p.Ask != null ? "写你的答案" : "哪里没懂，直接问"); card.Lay(); card.Face.Save(Path.Combine(a[3], "p" + k.ToString("00") + ".png")); System.Windows.Forms.Application.DoEvents(); card.Away(); } } }; Exception bad = null; var t = new Thread(() => { try { draw(); } catch (Exception e) { bad = e; } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); if (bad != null) Console.WriteLine("WRONG " + bad); } }
                catch (Miss m) { Console.WriteLine("WRONG " + m.Message); return 1; } return 0;
            }
            if (what == "fit")       // yanzi show fit <picture> l,t,r,b RxC [cross] [numbers|mines]: where the board is, and the numbers in it
            {
                var n = a[3].Split(',').Select(int.Parse).ToArray(); var z = a[4].Split('x').Select(int.Parse).ToArray(); using (var b = new Bitmap(a[2])) { var s = Shot.Of(b, new Rectangle(0, 0, b.Width, b.Height)); var f = Board.Fit(s, Rectangle.FromLTRB(n[0], n[1], n[2], n[3]), z[0], z[1], a.Contains("cross")); Console.WriteLine(f.Box + " sure " + f.Sure.ToString("0.0", CultureInfo.InvariantCulture)); if (a.Contains("mines")) { string lost; var game1 = Game.Seen(f); var v = game1.Field(s, out lost); if (a.Contains("rims")) Console.WriteLine(game1.Rims(s)); Console.WriteLine(lost ?? string.Join("\n", Enumerable.Range(0, z[0]).Select(r => string.Concat(v.Skip(r * z[1]).Take(z[1]).Select(x => x == -1 ? "#" : x == -2 ? "F" : x == -3 ? "?" : x == 0 ? "." : x.ToString()))))); } if (a.Contains("numbers")) for (int r = 0; r < z[0]; r++) Console.WriteLine(string.Join(" ", Enumerable.Range(0, z[1]).Select(c => Digits.Read(s, f.Cell(r * z[1] + c, 0.84))))); } return 0;
            }
            if (what == "lid") { var cut = a[2].Split(',').Select(int.Parse).ToArray(); foreach (var f in a.Skip(3)) using (var w = new Bitmap(f)) using (var b = w.Clone(Rectangle.FromLTRB(w.Width * cut[0] / 1000, w.Height * cut[1] / 1000, w.Width * cut[2] / 1000, w.Height * cut[3] / 1000), w.PixelFormat)) { var s = Shot.Of(b, new Rectangle(w.Width * cut[0] / 1000, w.Height * cut[1] / 1000, b.Width, b.Height)); long t = Clock.Ms; var l = Lid.Of(s); Console.WriteLine(Path.GetFileName(f) + "  " + (Clock.Ms - t) + " ms  " + (l == null ? "nothing lies over it" : l.ToString())); } return 0; }       // yanzi show lid <left,top,right,bottom in thousandths> <picture> …: what lies over the page in that part of it
            if (what == "seek") { foreach (var f in a.Skip(2)) using (var b = new Bitmap(f)) { var s = Shot.Of(b, new Rectangle(0, 0, b.Width, b.Height)); long t = Clock.Ms; var l = Seek.Boards(s); Console.WriteLine(Path.GetFileName(f) + "  " + (Clock.Ms - t) + " ms  " + string.Join("；", l.Take(8))); } return 0; }       // yanzi show seek <picture> …: the boards in it
            if (what == "solve") { foreach (var l in File.ReadAllLines(a[2], Encoding.UTF8).Where(x => x.Trim().Length > 0)) Console.WriteLine(l + "  → " + Solved(l)); return 0; }
            var reader = new Reader(); reader.Read(3000); using (var log = new Log(Path.Combine(Path.GetTempPath(), "yanzi-show"), false))
            {
                var p = new Pilot(eye, reader, new Body(eye, reader, new Apps()), null, log); p.Say = w => Console.WriteLine("  〔" + w + "〕"); Person.Watch(); if (what == "mark")       // yanzi show mark <file> <picture>: draws the lines on what is in front, and takes a picture of it
                {
                    foreach (var l in File.ReadAllLines(a[2], Encoding.UTF8).Select(x => x.Trim('\uFEFF', ' ')).Where(x => x.Length > 0)) { long t = Clock.Ms; if (l.StartsWith("!", StringComparison.Ordinal)) { var o = p.body.Do(Grammar.Parse(l.Substring(1))); Console.WriteLine(l + " " + o.Note); Thread.Sleep(900); continue; } if (l.StartsWith("shot ", StringComparison.Ordinal)) { eye.Rest(); File.WriteAllBytes(l.Substring(5).Trim(), Eye.Jpeg(eye.Now(), 1500, 85, true)); Console.WriteLine(l + "  marks there: " + Chalk.Any); continue; } var m = marks9.Match(l); try { Console.WriteLine(l + "  → " + p.Mark9(m.Groups["w"].Value, 1) + "  " + (Clock.Ms - t) + " ms"); } catch (Miss x) { Console.WriteLine(l + "  → 没做成：" + x.Message); } } Thread.Sleep(250); Console.WriteLine("marks there: " + Chalk.Any); return 0;
                }
                if (what == "play")       // yanzi show play <file> [seconds]: a game with the window in front
                {
                    var l1 = File.ReadAllLines(a[2], Encoding.UTF8).Select(x => x.Trim('\uFEFF', ' ')).ToList(); int most = a.Length > 3 ? int.Parse(a[3]) : 60; while (l1[0].StartsWith("!", StringComparison.Ordinal)) { var o = p.body.Do(Grammar.Parse(l1[0].Substring(1))); Console.WriteLine(l1[0] + "  " + o.Note + "  " + o.Ms + " ms"); l1.RemoveAt(0); Thread.Sleep(1200); } eye.Rest(); File.WriteAllBytes(a[2] + ".jpg", Eye.Jpeg(eye.Now(), 1280, 80, true)); long from = Clock.Ms; try { var g = Game.Of(Regex.Replace(l1[0], @"^game\s+", ""), l1.Skip(1).TakeWhile(x => !over9.IsMatch(x)), new Rectangle(0, 0, eye.ScreenW, eye.ScreenH)); string was = ""; g.Off = () => Clock.Ms - from > most * 1000L; g.Say = w => { if (w != was) Console.WriteLine(((Clock.Ms - from) / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + "  〔" + w + "〕"); was = w; }; g.Note = (x, y) => Console.WriteLine(((Clock.Ms - from) / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + "  " + x + " " + y); string over, back = g.Play(out over); eye.Rest(); File.WriteAllBytes(a[2] + ".end.jpg", Eye.Jpeg(eye.Now(), 1280, 80, true)); using (var b = new Bitmap(eye.ScreenW, eye.ScreenH)) { using (var v = Graphics.FromImage(b)) v.CopyFromScreen(0, 0, 0, 0, b.Size); b.Save(a[2] + ".png", ImageFormat.Png); } Console.WriteLine("moves " + g.Moves + "\nover: " + (over ?? "-") + "\nback: " + (back ?? "-")); } catch (Miss x) { Console.WriteLine("没做成：" + x.Message); return 1; } return 0;
                }
                if (what == "watch") { int hits; var l2 = File.ReadAllLines(a[2], Encoding.UTF8).Select(x => x.Trim('\uFEFF', ' ')).Where(x => x.Length > 0).ToList(); while (l2[0].StartsWith("!", StringComparison.Ordinal)) { Console.WriteLine(l2[0] + "  " + p.body.Do(Grammar.Parse(l2[0].Substring(1))).Note); l2.RemoveAt(0); } Game.Each = Console.WriteLine; var m = watch9.Match(l2[0]); int most = a.Length > 3 ? int.Parse(a[3]) : 30; long from = Clock.Ms; var box = Within9(m.Groups["b"].Value, new Rectangle(0, 0, eye.ScreenW, eye.ScreenH)); string end = Game.Reflex(box, m.Groups["k"].Value, m.Groups["l"].Success ? int.Parse(m.Groups["l"].Value) : 230, () => Clock.Ms - from > most * 1000L, out hits); Console.WriteLine(end + ", " + hits + " presses in " + (Clock.Ms - from) + " ms"); eye.Rest(); File.WriteAllBytes(a[2] + ".end.jpg", Eye.Jpeg(eye.Now(), 1280, 80, true)); return 0; }
            }
            return 2;
        }

        /// <summary>「row 3x3 3 .1.|.2.|...」, 「turn …」, 「merge …」, 「mine …」, 「nine …」: what the solvers make of a board.</summary>
        static string Solved(string l)
        {
            var w = l.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); var z = w[1].Split('x').Select(int.Parse).ToArray(); string why; Func<string, int[]> cells = s => s.Replace("|", "").Select(c => c == '.' ? 0 : c == '#' ? -1 : c - '0').ToArray(); long t = Clock.Ms; switch (w[0])
            {
                case "row": case "fall": { var b = cells(w[3]); var g = new InRow(z[0], z[1], int.Parse(w[2]), w[0] == "fall", b); int[] line; int won = g.Winner(out line); if (won != 0) return "won by " + won; int at = g.Best(1, 700, false, out why); return at / z[1] + "," + at % z[1] + " " + why + " " + (Clock.Ms - t < 1200 ? "" : "SLOW"); }
                case "duel": { var r = new Random(int.Parse(w[3])); int ours = 0, theirs = 0, even = 0; for (int n = 0; n < int.Parse(w[4]); n++) { var b = new int[z[0] * z[1]]; int who = n % 2 + 1; while (true) { var g = new InRow(z[0], z[1], int.Parse(w[2]), w.Length > 5, b); int[] line; int won = g.Winner(out line); if (won == 1) { ours++; break; } if (won == 2) { theirs++; break; } if (g.Full) { even++; break; } int at; if (who == 1) at = g.Best(1, 60, false, out why); else { var free = Enumerable.Range(0, b.Length).Where(i => b[i] == 0 && (w.Length <= 5 || i + z[1] >= b.Length || b[i + z[1]] != 0)).ToArray(); at = free[r.Next(free.Length)]; } b[at] = who; who = 3 - who; } } return "won " + ours + " lost " + theirs + " even " + even; }
                case "turn": { int at = Turning.Best(cells(w[2]), 1, 400, false, out why); return at / 8 + "," + at % 8 + " " + why; }
                case "merge": { var b = w[2].Split(',').Select(int.Parse).ToArray(); int at = Merging.Best(b, z[0], 150, out why); return at < 0 ? "stuck" : Merging.Ways[at] + " " + why; }
                case "merges": { var r = new Random(int.Parse(w[2])); var b = new int[16]; Action add = () => { var free = Enumerable.Range(0, 16).Where(i => b[i] == 0).ToArray(); b[free[r.Next(free.Length)]] = r.Next(10) == 0 ? 4 : 2; }; add(); add(); int n = 0; while (n < int.Parse(w[3])) { int way = Merging.Best(b, 4, 12, out why); if (way < 0) break; int made; b = Merging.Push(b, 4, way, out made); add(); n++; } return "best " + b.Max() + " after " + n; }
                case "mine": { var r = Mines.Read(cells(w[2]), z[0], z[1]); return "safe " + string.Join(" ", r.Safe.OrderBy(x => x).Select(i => i / z[1] + "," + i % z[1])) + " bad " + string.Join(" ", r.Bad.OrderBy(x => x).Select(i => i / z[1] + "," + i % z[1])) + (r.Guess >= 0 ? " guess " + r.Guess / z[1] + "," + r.Guess % z[1] + " " + r.Risk.ToString("0.00", CultureInfo.InvariantCulture) : ""); }
                case "nine": { int v, many, at = Nine.Next(cells(w[2]), z[0], out v, out why); var all = Nine.Whole(cells(w[2]), z[0], out many); return at + " = " + v + " " + why + "; answers " + many + " " + (all == null ? "" : string.Join("", all)); }
                case "swap": { int from, to; return Swapping.Best(cells(w[2]), z[0], z[1], out from, out to, out why) ? from / z[1] + "," + from % z[1] + " " + to / z[1] + "," + to % z[1] + " " + why : "none"; }
            }
            return "?";
        }
    }
}
