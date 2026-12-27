using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Yanzi
{
    /// <summary>
    /// Looks something up on the open web without a window, for what the program wants to know itself and to choose what is worth being shown: what three search engines find, and what the best of those pages say, all at the same time. A person needs a minute for that and a browser that is being
    /// driven half a minute, this takes about three seconds. Sends nothing but the words that are looked for, keeps no cookies, and passes over every site that does not want to be read this way.
    /// </summary>
    static class Look
    {
        public sealed class Page { public string Title = "", Url = "", Said = "", Text = "", Flaw;       /* Flaw: why it is not to be shown to anybody, or null */ public string Host { get { Uri u; return Uri.TryCreate(Url, UriKind.Absolute, out u) ? Regex.Replace(u.Host, "^www\\.", "") : ""; } } }

        static readonly Lazy<HttpClient> http = new Lazy<HttpClient>(() =>
        {
            Access.Net(); var c = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, MaxAutomaticRedirections = 6, UseCookies = false, AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate }) { Timeout = TimeSpan.FromSeconds(8) };
            c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) yanzi/1.1"); c.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,text/plain;q=0.9,*/*;q=0.5"); c.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "zh-CN,zh;q=0.9,en;q=0.6"); return c;
        });

        /// <summary>A public page: no address of this computer or of the network it is in.</summary>
        static bool Public(string url) { Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https") && u.Host.IndexOf('.') > 0 && !Regex.IsMatch(u.Host, @"^(?:127\.|10\.|0\.|192\.168\.|172\.(?:1[6-9]|2\d|3[01])\.|169\.254\.|100\.(?:6[4-9]|[7-9]\d|1[01]\d|12[0-7])\.)|\.(?:local|lan|internal|localhost)$", RegexOptions.IgnoreCase); }

        /// <summary>Whether anybody answers at an address, whatever they say. A browser can stand before an empty page for a long time.</summary>
        public static Task<bool> Reach(string url, int ms)
        {
            return Task.Run(async () => { if (!Public(url)) return true; try { using (var most = new CancellationTokenSource(ms)) using (var r = await http.Value.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, most.Token).ConfigureAwait(false)) return true; } catch (HttpRequestException) { return false; } catch (OperationCanceledException) { return false; } });
        }

        static async Task<KeyValuePair<string, string>> Get(string url, CancellationToken stop) { long t = Clock.Ms; try { return await Get7(url, stop).ConfigureAwait(false); } finally { Meter.Add('n', t, Clock.Ms); } }
        static async Task<KeyValuePair<string, string>> Get7(string url, CancellationToken stop)
        {
            using (var r = await http.Value.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, stop).ConfigureAwait(false))
            {
                if (!r.IsSuccessStatusCode) return new KeyValuePair<string, string>(url, null); string kind = r.Content.Headers.ContentType == null ? "" : r.Content.Headers.ContentType.MediaType ?? ""; if (kind.Length > 0 && !Regex.IsMatch(kind, "html|text|xml|json|javascript", RegexOptions.IgnoreCase)) return new KeyValuePair<string, string>(url, null);
                string at = r.RequestMessage.RequestUri.AbsoluteUri; if (!Public(at)) return new KeyValuePair<string, string>(url, null); using (var from = await r.Content.ReadAsStreamAsync().ConfigureAwait(false)) using (var to = new MemoryStream())
                {
                    var b = new byte[32768]; int n; while (to.Length < 3000000 && (n = await from.ReadAsync(b, 0, b.Length, stop).ConfigureAwait(false)) > 0) to.Write(b, 0, n); var all = to.ToArray(); string set = r.Content.Headers.ContentType == null ? null : r.Content.Headers.ContentType.CharSet; if (string.IsNullOrEmpty(set)) { var m = Regex.Match(Encoding.ASCII.GetString(all, 0, Math.Min(4096, all.Length)), @"charset\s*=\s*[""']?\s*([\w\-]+)", RegexOptions.IgnoreCase); set = m.Success ? m.Groups[1].Value : "utf-8"; }
                    Encoding e; try { e = Encoding.GetEncoding(Regex.IsMatch(set.Trim('"', '\''), "^(?:gb2312|gbk)$", RegexOptions.IgnoreCase) ? "GB18030" : set.Trim('"', '\'')); } catch (ArgumentException) { e = Encoding.UTF8; } return new KeyValuePair<string, string>(at, e.GetString(all));
                }
            }
        }

        static readonly Dictionary<string, string> pictures = new Dictionary<string, string>();
        /// <summary>A public picture, fetched for a document it is to stand in: where it lies on this computer, or null. The copy is in the folder for things that nobody misses.</summary>
        public static string Picture(string url, int ms)
        {
            string had; lock (pictures) if (pictures.TryGetValue(url, out had) && File.Exists(had)) return had; if (!Public(url)) return null; byte[] all = null; long t = Clock.Ms; try
            {
                all = Task.Run(async () => { using (var most = new CancellationTokenSource(ms)) using (var q = new HttpRequestMessage(HttpMethod.Get, url)) { Uri u = new Uri(url); q.Headers.TryAddWithoutValidation("Referer", u.GetLeftPart(UriPartial.Authority) + "/"); q.Headers.TryAddWithoutValidation("Accept", "image/png,image/jpeg,image/gif;q=0.9,image/*;q=0.5"); using (var r = await http.Value.SendAsync(q, HttpCompletionOption.ResponseHeadersRead, most.Token).ConfigureAwait(false)) { if (!r.IsSuccessStatusCode || !Public(r.RequestMessage.RequestUri.AbsoluteUri)) return null; using (var from = await r.Content.ReadAsStreamAsync().ConfigureAwait(false)) using (var to = new MemoryStream()) { var b = new byte[65536]; int n; while (to.Length < 20000000 && (n = await from.ReadAsync(b, 0, b.Length, most.Token).ConfigureAwait(false)) > 0) to.Write(b, 0, n); return to.ToArray(); } } } }).Result;
            }
            catch (AggregateException) { return null; } finally { Meter.Add('n', t, Clock.Ms); } if (all == null || all.Length < 100) return null; string end = all[0] == 0x89 && all[1] == 0x50 ? ".png" : all[0] == 0xFF && all[1] == 0xD8 ? ".jpg" : all[0] == 0x47 && all[1] == 0x49 ? ".gif" : all[0] == 0x42 && all[1] == 0x4D ? ".bmp" : all[0] == 0x52 && all[8] == 0x57 ? ".webp" : null; if (end == null) return null;
            string dir = Path.Combine(Path.GetTempPath(), "yanzi-pictures"); Directory.CreateDirectory(dir); string at = Path.Combine(dir, Guid.NewGuid().ToString("N").Substring(0, 12) + end); File.WriteAllBytes(at, all); lock (pictures) pictures[url] = at; return at;
        }

        /// <summary>A public text just as it is, or null.</summary>
        public static string Plain(string url, int ms) { try { using (var most = new CancellationTokenSource(ms)) return Task.Run(() => Get(url, most.Token)).Result.Value; } catch (AggregateException) { return null; } }

        static string Quiet(Task<KeyValuePair<string, string>> t) { return t.Status == TaskStatus.RanToCompletion ? t.Result.Value : null; }
        static string Bare(string html) { return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html ?? "", "<[^>]+>", "")), @"\s+", " ").Trim(); }

        /// <summary>Where the end tag of such a part stands, from here on. -1 when it is never closed.</summary>
        static int Shut(string html, string name, int from)
        {
            for (int i = from; (i = html.IndexOf("</" + name, i, StringComparison.OrdinalIgnoreCase)) >= 0; i += 2) { int e = i + 2 + name.Length; if (e >= html.Length || html[e] == '>' || char.IsWhiteSpace(html[e])) return i; } return -1;
        }
        /// <summary>The page without these parts and what stands in them. Every letter is looked at once: a page with a thousand parts that are never closed keeps nobody waiting.</summary>
        internal static string Rid(string html, string with, params string[] names)
        {
            var o = new StringBuilder(html.Length); var open = new HashSet<string>(); int at = 0; while (at < html.Length)
            {
                int lt = html.IndexOf('<', at); if (lt < 0) break; if (string.CompareOrdinal(html, lt, "<!--", 0, 4) == 0) { int end = html.IndexOf("-->", lt + 4, StringComparison.Ordinal); o.Append(html, at, lt - at).Append(with); at = end < 0 ? lt + 4 : end + 3; continue; }
                int e = lt + 1; while (e < html.Length && e - lt < 14 && (html[e] >= 'a' && html[e] <= 'z' || html[e] >= 'A' && html[e] <= 'Z' || html[e] >= '0' && html[e] <= '9' || html[e] == '-')) e++; string name = html.Substring(lt + 1, e - lt - 1).ToLowerInvariant(); if (Array.IndexOf(names, name) < 0) { o.Append(html, at, e - at); at = e; continue; }
                o.Append(html, at, lt - at).Append(with); int to = open.Contains(name) ? -1 : Shut(html, name, e); if (to < 0) { open.Add(name); to = e; } int gt = html.IndexOf('>', to); at = gt < 0 ? html.Length : gt + 1;
            }
            if (at < html.Length) o.Append(html, at, html.Length - at); return o.ToString();
        }
        /// <summary>The longest piece of a page that calls itself its main part. Null when there is none.</summary>
        static string Core(string html)
        {
            string best = null; foreach (var name in new[] { "article", "main" }) for (int at = 0; (at = html.IndexOf("<" + name, at, StringComparison.OrdinalIgnoreCase)) >= 0; )
            {
                int e = at + 1 + name.Length; if (e < html.Length && (char.IsLetterOrDigit(html[e]) || html[e] == '-')) { at = e; continue; } int gt = html.IndexOf('>', e); if (gt < 0) break; int to = Shut(html, name, gt + 1); if (to < 0) break; if (best == null || to - gt - 1 > best.Length) best = html.Substring(gt + 1, to - gt - 1); at = to + 2;
            } return best;
        }

        static readonly Regex button = new Regex(@"(?is)<button\b[^>]*>(?<t>.{0,300}?)</button\s*>|<(?<k>a|div|span)\b[^>]*\bclass\s*=\s*[""'][^""']*\b(?:btn|button)[^""']*[""'][^>]*>(?<t>.{0,300}?)</\k<k>\s*>");
        /// <summary>What is written on the buttons of a page. It is no part of what the page says, but it tells what the page is after.</summary>
        static string Buttons(string html) { return string.Join("\n", button.Matches(html).Cast<Match>().Select(m => Bare(m.Groups["t"].Value)).Where(x => x.Length > 1 && x.Length < 15).Distinct().Take(80)); }

        /// <summary>The words of a page, without what stands around them.</summary>
        public static string Words(string html)
        {
            html = Rid(html, " ", "script", "style", "noscript", "svg", "iframe", "template", "head", "select", "button"); string body = Core(html); if (body != null && Bare(body).Length > 500) html = body;
            html = Rid(html, "\n", "nav", "footer", "header", "aside", "form"); html = Regex.Replace(html, @"(?i)<(?:br|hr|/p|/div|/li|/tr|/h[1-6]|/section|/article|/dd|/dt|/table|/ul|/ol|p|div|li|tr|h[1-6])\b[^>]*>", "\n"); html = Regex.Replace(html, @"(?i)</t[dh]\s*>", "\t"); html = Regex.Replace(html, "<[^>]+>", "");
            var o = new List<string>(); var had = new HashSet<string>(); foreach (var l in WebUtility.HtmlDecode(html).Split('\n')) { string x = Regex.Replace(l.Replace('\u00A0', ' '), @"[ \r\f\v]+", " ").Trim(); if (x.Length > 1 && (x.Length < 12 || had.Add(x))) o.Add(x); } return string.Join("\n", o);
        }

        /// <summary>The pieces of a long page that speak of what is looked for, in their order.</summary>
        internal static string Near(string text, string what, int most)
        {
            if (text.Length <= most) return text; string w = Regex.Replace(what.ToLowerInvariant(), @"[\s\p{P}]+", " "); var bits = new HashSet<string>(); foreach (Match m in Regex.Matches(w, @"[a-z0-9.]{2,}|[\u4e00-\u9fff]{2,}")) { if (m.Value[0] < 128) bits.Add(m.Value); else for (int i = 0; i + 2 <= m.Length; i++) bits.Add(m.Value.Substring(i, 2)); }
            var l = text.Split('\n'); var worth = l.Select((x, i) => { string y = x.ToLowerInvariant(); double hit = bits.Count(b => y.IndexOf(b, StringComparison.Ordinal) >= 0); return new { i, v = x.Length < 14 && !x.Any(char.IsDigit) ? hit * 0.4 : hit + (x.Any(char.IsDigit) ? 0.6 : 0) + Math.Min(1.0, x.Length / 160.0) + (i < 12 ? 0.8 : 0) }; }).OrderByDescending(x => x.v).ToList();
            var take = new HashSet<int>(); int sum = 0; foreach (var x in worth) { int n = Math.Min(l[x.i].Length, 700) + 1; if (sum + n > most) { if (sum > most * 9 / 10) break; continue; } take.Add(x.i); sum += n; } return string.Join("\n", take.OrderBy(i => i).Select(i => Scene.Cut(l[i], 700)));
        }

        static readonly Regex bing = new Regex(@"<li class=""b_algo""", RegexOptions.IgnoreCase), so = new Regex(@"<li[^>]{0,300}class=""res-list""", RegexOptions.IgnoreCase), sogou = new Regex(@"<h3\b", RegexOptions.IgnoreCase), door = new Regex(@"(?is)<a\b(?<a>[^>]*)\bhref=""(?<u>[^""]+)""(?<b>[^>]*)>(?<t>.{0,2500}?)</a>"), ad = new Regex(@"广告|推广|/s\?q=|e\.so\.com|bing\.com/aclick|bill_cpc", RegexOptions.IgnoreCase);

        static readonly Regex paid = new Regex(@">\s*(?:广告|推广)\s*<");       // so marked by the search engine
        /// <summary>The page of results is cut where each of them begins; then only its own piece is looked at.</summary>
        static List<Page> Found(string html, Regex form)
        {
            var o = new List<Page>(); if (html == null) return o; var at = form.Matches(html).Cast<Match>().Select(m => m.Index).ToList(); for (int i = 0; i < at.Count && o.Count < 30; i++)
            {
                string x = html.Substring(at[i], Math.Min(12000, (i + 1 < at.Count ? at[i + 1] : html.Length) - at[i])); int h = x.IndexOf("<h2", StringComparison.OrdinalIgnoreCase); if (h < 0) h = x.IndexOf("<h3", StringComparison.OrdinalIgnoreCase); if (h < 0) continue; var m = door.Match(x, h); if (!m.Success) continue; string rest = x.Substring(m.Index + m.Length); foreach (var end in new[] { "</ol>", "<script" }) { int cut = rest.IndexOf(end, StringComparison.OrdinalIgnoreCase); if (cut >= 0) rest = rest.Substring(0, cut); }
                string u = WebUtility.HtmlDecode(m.Groups["u"].Value), real = Regex.Match(m.Groups["a"].Value + " " + m.Groups["b"].Value, @"data-(?:mdurl|url)=""(https?://[^""]+)""").Groups[1].Value; if (real.Length > 0) u = WebUtility.HtmlDecode(real); if (u.StartsWith("/link?", StringComparison.Ordinal)) u = "https://www.sogou.com" + u; if (!Public(u) || ad.IsMatch(u) || paid.IsMatch(rest)) continue; string t = Bare(m.Groups["t"].Value), said = Bare(Rid(rest, " ", "style")); if (t.Length > 0) o.Add(new Page { Title = t, Url = u, Said = Scene.Cut(said, 300) });
            }
            return o;
        }

        /// <summary>How much of what is looked for a text speaks of, 0 to 1.</summary>
        internal static double Fits(string what, string text)
        {
            string t = Regex.Replace(text.ToLowerInvariant(), @"\s+", ""); var w = Regex.Matches(what.ToLowerInvariant(), @"[a-z0-9.]{2,}|[\u4e00-\u9fff]{2,}").Cast<Match>().SelectMany(m => m.Value[0] < 128 ? new[] { m.Value } : Enumerable.Range(0, m.Length - 1).Select(i => m.Value.Substring(i, 2))).Distinct().ToList(); return w.Count == 0 ? 1 : w.Count(x => t.Contains(x)) / (double)w.Count;
        }
        /// <summary>Several pages at once, each cut to what speaks of these words. What does not come in time or says nothing is left out.</summary>
        internal static List<Page> Several(IList<Page> list, string what, int letters, int ms, CancellationToken stop)
        {
            using (var c = CancellationTokenSource.CreateLinkedTokenSource(stop))
            {
                var got = list.Select(p => Task.Run(() => At(p.Url, c.Token))).ToArray(); try { Task.WaitAll(got, ms, stop); } catch (AggregateException) { } c.Cancel(); foreach (var g in got) g.ContinueWith(x => { var ignore = x.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                var o = new List<Page>(); for (int i = 0; i < got.Length; i++) { var p = got[i].Status == TaskStatus.RanToCompletion ? got[i].Result : null; if (p == null) continue; int cut = p.Text.IndexOf(Body.linked9, StringComparison.Ordinal); string t = cut < 0 ? p.Text : p.Text.Substring(0, cut); if (t.Length >= 160) o.Add(new Page { Title = p.Title.Length > 0 ? p.Title : list[i].Title, Url = p.Url, Said = list[i].Said, Text = Near(t, what, letters), Flaw = Vet.Flaw(t) }); } return o;
            }
        }

        /// <summary>What the web says about these words. each: how many pages are really read. Never throws; empty when nothing can be reached. took: when each step was through, for the log.</summary>
        public static List<Page> For(string what, int each, int letters, CancellationToken stop, StringBuilder took = null)
        {
            using (var c = CancellationTokenSource.CreateLinkedTokenSource(stop))
            {
                long from = Clock.Ms; Action<string> step = n => { if (took != null) lock (took) took.Append(n).Append(' ').Append(Clock.Ms - from).Append(" ms, "); };
                string q = Uri.EscapeDataString(what); var ask = new[] { Get("https://www.sogou.com/web?query=" + q, c.Token), Get("https://www.so.com/s?q=" + q, c.Token), Get("https://cn.bing.com/search?q=" + q, c.Token) }; var form = new[] { sogou, so, bing }; var said = new List<Page>[3];
                Action read = () => { for (int i = 0; i < 3; i++) if (said[i] == null && ask[i].IsCompleted) said[i] = Found(Quiet(ask[i]), form[i]); }; for (long t = Clock.Ms; Clock.Ms - t < 7000; Thread.Sleep(20)) { read(); if (said.All(x => x != null) || Clock.Ms - t > 1500 && said.Any(x => x != null && x.Count >= 4) || Clock.Ms - t > 3500 && said.Any(x => x != null && x.Count > 0)) break; } step("asked");
                Func<Page, double> fits = p => Fits(what, p.Title + p.Said); var whole = Regex.Matches(what.ToLowerInvariant(), @"[a-z0-9.]{2,}|[\u4e00-\u9fff]{2,}").Cast<Match>().Select(m => m.Value).Distinct().ToArray(); Func<Page, double> full = p => { string x = Regex.Replace((p.Title + p.Said).ToLowerInvariant(), @"\s+", ""); return whole.Length == 0 ? 0 : whole.Count(y => x.Contains(y)) / (double)whole.Length; };       // 露营 is not yet 露营灯
                var all = new List<Page>(); for (int i = 0; i < 12; i++) foreach (var x in said) if (x != null && i < x.Count) all.Add(x[i]); var best = all.Select((p, i) => new { p, v = fits(p) + full(p) * 0.3 - i * 0.02 }).Where(x => fits(x.p) >= 0.34).OrderByDescending(x => x.v).Select(x => x.p).GroupBy(p => p.Title.Length > 12 ? p.Title.Substring(0, 12) : p.Title).Select(g => g.First()).Take(each + 3).ToList(); if (best.Count == 0) best = all.Where(p => fits(p) >= 0.2).Take(each).ToList();       // what has nothing to do with it is worse than nothing
                var asked = best.Select(p => p.Url).ToArray(); var got = best.Select(p => Get(p.Url, c.Token)).ToArray(); long t0 = Clock.Ms; while (Clock.Ms - t0 < 4200 && got.Count(g => g.IsCompleted) < got.Length && (Clock.Ms - t0 < 1600 || got.Count(g => Quiet(g) != null) < each)) Thread.Sleep(25); step("fetched");
                for (int i = 0; i < best.Count; i++) { string html = Quiet(got[i]); if (html == null) continue; best[i].Url = got[i].Result.Key; var jump = html.Length < 3000 ? Regex.Match(html, @"(?:location(?:\.href)?\s*=\s*|location\.replace\(\s*|url=['""]?)['""]?(https?://[^'"" >]+)", RegexOptions.IgnoreCase) : Match.Empty; if (jump.Success && Public(jump.Groups[1].Value)) { var then = Get(jump.Groups[1].Value, c.Token); try { then.Wait(2500); } catch (AggregateException) { } string real = Quiet(then); if (real != null) { best[i].Url = then.Result.Key; html = real; } } string text = Words(html); if (text.Length >= 160) { best[i].Text = Near(text, what, letters); best[i].Flaw = Vet.Flaw(text, Buttons(html)); Vet.Keep(best[i].Title, text, Buttons(html), best[i].Url, asked[i]); } step(best[i].Host); }
                c.Cancel(); step("closed"); foreach (var g in got.Concat(ask)) g.ContinueWith(x => { var ignore = x.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                return best.Where(p => p.Text.Length > 0 || p.Said.Length > 20).OrderByDescending(p => p.Text.Length > 0 && p.Flaw == null).ThenByDescending(p => p.Text.Length > 0).GroupBy(p => p.Url).Select(g => g.First()).Take(each).ToList();
            }
        }

        static readonly Regex anchor = new Regex(@"(?is)<a\b[^>]*?\bhref\s*=\s*[""']?(?<u>[^""'\s>]+)[^>]*>(?<t>.{0,2500}?)</a\s*>");
        /// <summary>What the links of a page are called, and where they go: only those that say something and lead further than to the front door.</summary>
        static string Doors(string html, string from, int most)
        {
            Uri home; if (!Uri.TryCreate(from, UriKind.Absolute, out home)) return ""; html = Rid(html, " ", "script", "style", "nav", "footer", "svg"); var best = new Dictionary<string, string>(); var order = new List<string>(); foreach (Match m in anchor.Matches(html))
            {
                string t = Bare(m.Groups["t"].Value); if (t.Length < 5) { var alt = Regex.Match(m.Value, @"(?i)\b(?:title|alt)\s*=\s*""([^""]{5,})"""); if (!alt.Success) continue; t = Bare(alt.Groups[1].Value); } Uri u; if (!Uri.TryCreate(home, WebUtility.HtmlDecode(m.Groups["u"].Value), out u) || !u.Scheme.StartsWith("http", StringComparison.Ordinal) || u.AbsolutePath.Length < 3) continue; string to = Reader.Short(u.AbsoluteUri); if (to.Length > 220) continue; string was; if (!best.TryGetValue(to, out was)) { best[to] = t; order.Add(to); } else if (t.Length > was.Length) best[to] = t;
            }
            return order.Count < 4 ? "" : "\n\n这一页上的链接（名字 → 地址）：\n" + string.Join("\n", order.Take(most).Select(x => Scene.Cut(best[x], 90) + " → " + x));
        }

        /// <summary>One page by its address. Null when it gives nothing without a browser.</summary>
        /// <summary>Sites that gave no answer at all to the program itself, by name, and when that was.</summary>
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> silent = new System.Collections.Concurrent.ConcurrentDictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Whether a site gave no answer just now, so that nobody waits for it a second time. The net may be back after a while.</summary>
        public static bool Mute(string host) { Uri u; if (Uri.TryCreate(host, UriKind.Absolute, out u)) host = u.Host; long t; return silent.TryGetValue(host, out t) && Clock.Ms - t < 180000; }

        /// <summary>Asked once more, for two and a half seconds: ten pages read at the same moment make each of them slow, and a slow site is not a dead one. Any answer counts, a refusal too.</summary>
        public static bool Stirs(string host)
        {
            using (var c = new CancellationTokenSource(2500)) { try { var ask = http.Value.GetAsync("https://" + host + "/", HttpCompletionOption.ResponseHeadersRead, c.Token); ask.Wait(2600); if (ask.Status != TaskStatus.RanToCompletion) return false; ask.Result.Dispose(); } catch (AggregateException) { return false; } } long t; silent.TryRemove(host, out t); return true;
        }

        public static Page At(string url, CancellationToken stop)
        {
            if (!Public(url)) return null; var tube = Tube.Of(url, stop); if (tube != null) { Vet.Keep(tube.Title, tube.Text, null, url, tube.Url); return tube; } var g = Get(url, stop); try { g.Wait(8000); } catch (AggregateException) { } string html = Quiet(g); if (g.Status != TaskStatus.RanToCompletion && !stop.IsCancellationRequested) silent[new Uri(url).Host] = Clock.Ms; if (html == null) return null; string t = Words(html); if (t.Length < 300) return null; if (html.TrimStart().StartsWith("<", StringComparison.Ordinal)) t = Scene.Cut(t, 16000) + Doors(html, g.Result.Key, 60); var m = Regex.Match(html, @"(?is)<title[^>]*>(.*?)</title>"); string on = Buttons(html); Vet.Keep(Bare(m.Groups[1].Value), t, on, url, g.Result.Key); return new Page { Title = Bare(m.Groups[1].Value), Url = g.Result.Key, Text = t, Flaw = Vet.Flaw(t, on) };
        }
    }
}
