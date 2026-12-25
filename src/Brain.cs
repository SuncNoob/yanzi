using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Yanzi
{
    sealed class Reply
    {
        public string Text = "", Error;
        public int First, Total, In, Out;       // ms to the first word, ms to the last; tokens
        public bool Live, Mused, Cut;       // Cut: it was stopped, because what came was no use any more. Mused: it thought, and said nothing
        public bool Full; public string Tail = "";       // Full: it ran into the limit of one answer while it was still writing. Tail: the line it was at
        public int Status, Wait;       // what the gateway answered instead, and for how long it asks to be left alone (ms)
    }

    /// <summary>How one model wants to be asked. Gateways that all call themselves OpenAI compatible differ in the small print: what one of them refuses is left out from then on.</summary>
    sealed class Manner
    {
        public bool Still = true, Budget = true, Count = true, Cool = true, Text = true, Old = true, Low, Blind;       // enable_thinking can be set; thinking_budget; stream_options; temperature 0; modalities; max_tokens by its old name; reasoning_effort low; it cannot look at pictures
        public int Extra; public double Usual;       // room for the thinking it cannot leave; ms to its first word
        public Manner Copy() { return (Manner)MemberwiseClone(); }

        /// <summary>The next way to ask after a refusal. Null when nothing is left to try.</summary>
        public Manner Bent(string why, bool omni)
        {
            var n = Copy(); Func<string, bool> says = w => Regex.IsMatch(why, w, RegexOptions.IgnoreCase);
            if (Low && says("reasoning_effort|reasoning effort")) { n.Low = false; return n; } if (Budget && says("thinking_budget|thinking budget")) { n.Budget = false; return n; } if (Still && says("enable_thinking|chat_template")) { n.Still = false; return n; } if (Text && omni && says("modalit")) { n.Text = false; return n; } if (Count && says("stream_options|include_usage")) { n.Count = false; return n; }
            if (Cool && says("temperature")) { n.Cool = false; return n; } if (Old && says("max_completion_tokens|max_tokens")) { n.Old = false; return n; }
            if (Still) n.Still = false; else if (Count) n.Count = false; else if (Text && omni) n.Text = false; else if (Cool) n.Cool = false; else if (Old) n.Old = false; else return null; return n;       // it does not say what it dislikes: the least usual goes first
        }
    }

    /// <summary>Any model behind an OpenAI-style chat address. Lines are handed over as they are written.</summary>
    sealed class Brain
    {
        static readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 100 };
        readonly HttpClient http; readonly string url, root, secret; readonly object door = new object(); Task<Live> spare; int deaf; readonly Dictionary<string, Manner> manners = new Dictionary<string, Manner>();
        public readonly string Fast, Deep; public readonly Door Where;

        public Brain(Door at)
        {
            Access.Net(); Where = at; root = at.Url; secret = at.Key; Fast = at.Fast; Deep = at.Deep; url = root.TrimEnd('/') + "/chat/completions";
            http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan }; if (secret.Length > 0) http.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", "Bearer " + secret);
            if (at.Live == false || !Omni(Fast)) deaf = 2;       // only those have a realtime line
            if (at.Blind && Deep != Fast) How(Deep).Blind = true;
        }

        static bool Omni(string model) { return model.IndexOf("omni", StringComparison.OrdinalIgnoreCase) >= 0; }
        /// <summary>Whether it understands speech.</summary>
        public bool Ears { get { return Omni(Fast) || Fast.IndexOf("audio", StringComparison.OrdinalIgnoreCase) >= 0; } }
        /// <summary>Whether the realtime line is there. Waits for it.</summary>
        public bool Awake() { var l = Take(); if (l == null) return false; l.Dispose(); return true; }

        public Manner How(string model) { lock (manners) { Manner m; if (!manners.TryGetValue(model, out m)) manners[model] = m = new Manner(); return m; } }
        void Keep(string model, Manner m) { lock (manners) manners[model] = m; }

        static readonly Regex sightless = new Regex(@"image|vision|visual|multi-?modal|content\s*(?:type|must be a string|should be a string)|图片|图像|视觉|多模态", RegexOptions.IgnoreCase);
        static bool Pictured(object[] messages) { foreach (var m in messages) { object c; if (((Dictionary<string, object>)m).TryGetValue("content", out c) && c is object[]) foreach (var p in (object[])c) if ((string)((Dictionary<string, object>)p)["type"] == "image_url") return true; } return false; }
        /// <summary>The same question without its pictures.</summary>
        static object[] Unseen(object[] messages)
        {
            var l = new List<object>(); foreach (Dictionary<string, object> m in messages) { var parts = m["content"] as object[]; if (parts == null) { l.Add(m); continue; } var text = new StringBuilder(); foreach (Dictionary<string, object> p in parts) if ((string)p["type"] == "text") text.Append(text.Length > 0 ? "\n" : "").Append(p["text"]); l.Add(Turn((string)m["role"], text.ToString())); } return l.ToArray();
        }

        /// <summary>Opens the next realtime line ahead of time, so a look never waits for one.</summary>
        public void Prepare()
        {
            lock (door) { if (deaf < 2 && spare == null) spare = Task.Run(() => { var l = new Live(root, secret, Fast + "-realtime"); if (l.Begin("等用户发来画面。")) return l; l.Dispose(); return null; }); }
        }

        /// <summary>Closes the line that was kept ready.</summary>
        public void Rest() { Task<Live> t; lock (door) { t = spare; spare = null; } if (t != null) t.ContinueWith(x => { if (x.Status == TaskStatus.RanToCompletion && x.Result != null) x.Result.Dispose(); }); }

        Live Take()
        {
            for (int i = 0; i < 2 && deaf < 2; i++)
            {
                Prepare(); Task<Live> t; lock (door) { t = spare; spare = null; } if (t == null) return null; Live l = null;
                try { if (t.Wait(6000)) l = t.Result; } catch (AggregateException) { }
                Prepare(); if (l != null && l.Alive) return l; if (l != null) l.Dispose(); else deaf++;      // an old line may have been closed meanwhile; none at all means there is no realtime model here
            }
            return null;
        }

        /// <summary>One look by the fast model: over a realtime line, which answers in about half a second, or the ordinary way when there is none.</summary>
        public Reply Quick(string rules, string words, string cue, byte[] jpeg, int most, Action<string> each, CancellationToken stop)
        {
            long t = Clock.Ms; bool asked; Meter.Shown(Convert.ToBase64String(jpeg)); var r = Quick7(rules, words, cue, jpeg, most, each, stop, out asked); if (!asked) Meter.Asked(t, r.First, Clock.Ms, 1); return r;
        }
        Reply Quick7(string rules, string words, string cue, byte[] jpeg, int most, Action<string> each, CancellationToken stop, out bool asked)
        {
            asked = false;
            for (int i = 0; i < 2; i++)
            {
                var l = Take(); if (l == null) break; using (l)       // a line that says nothing for four seconds is given up for the next one
                {
                    try { l.Post(rules + "\n用户发来的图就是现在的屏幕，声音是空的，不用管。" + cue + "\n\n" + words); l.Quiet(); l.Show(jpeg); l.Commit(); var r = l.Answer(each, stop); r.Live = true; if (r.Error == null || r.Text.Length > 0 || stop.IsCancellationRequested) return r; }
                    catch (AggregateException) { }
                    catch (InvalidOperationException) { }
                }
            }
            asked = true; return Ask(Fast, new[] { Turn("system", rules), Turn("user", new object[] { Words(words), Picture(jpeg), Words("这是现在的屏幕。" + cue) }) }, most, each, stop);
        }

        /// <summary>Where something is in the picture, 0 to 1000 both ways. null when the model does not see it.</summary>
        public System.Drawing.Point? Find(string name, byte[] jpeg, CancellationToken stop)
        {
            var r = Quick("在屏幕画面里找到用户说的东西，给出它中心的位置，坐标用 0 到 1000 的相对值（左上角 0,0，右下角 1000,1000）。只回答 x,y。画面里没有就只回答 无。", "要找的是：" + name, "回答它的位置。", jpeg, 20, null, stop);
            var m = System.Text.RegularExpressions.Regex.Match(r.Text, @"^\W*(\d{1,4})\D+(\d{1,4})\W*$"); if (r.Error != null || !m.Success) return null; return new System.Drawing.Point(Math.Min(999, int.Parse(m.Groups[1].Value)), Math.Min(999, int.Parse(m.Groups[2].Value)));
        }

        static readonly System.Text.RegularExpressions.Regex icons = new System.Text.RegularExpressions.Regex(@"([\uE000-\uF8FF])(?:(?:\s|⏎|\\[rnt])*\1)+|[\uE000-\uF8FF]");
        /// <summary>The icons of a web page come as signs of a private font. Five stars are the same five signs whether one of them is lit or all, so a model must not take them for a value.</summary>
        public static string Unlit(string s)
        {
            bool any = false; foreach (char c in s) if (c >= '\uE000' && c <= '\uF8FF') { any = true; break; } if (!any) return s;
            return icons.Replace(s, m => { int n = 0; foreach (char c in m.Value) if (c == m.Value[0]) n++; return n < 2 ? "" : "〔" + n + " 个图标，几个是亮的只有画面上看得出〕"; });
        }

        public static object Words(string text) { return new Dictionary<string, object> { { "type", "text" }, { "text", text } }; }
        public static object Picture(byte[] jpeg) { return new Dictionary<string, object> { { "type", "image_url" }, { "image_url", new Dictionary<string, object> { { "url", "data:image/jpeg;base64," + Convert.ToBase64String(jpeg) } } } }; }
        public static object Sound(byte[] wav) { return new Dictionary<string, object> { { "type", "input_audio" }, { "input_audio", new Dictionary<string, object> { { "data", "data:audio/wav;base64," + Convert.ToBase64String(wav) }, { "format", "wav" } } } }; }
        public static object Turn(string role, object content) { return new Dictionary<string, object> { { "role", role }, { "content", content } }; }

        /// <summary>What the person said, as text.</summary>
        public string Hear(byte[] wav, out string error)
        {
            var l = Take();
            if (l != null) using (l)
                {
                    try { var pcm = new byte[Math.Max(0, wav.Length - 44)]; Buffer.BlockCopy(wav, 44, pcm, 0, pcm.Length); l.Post("把用户说的话原样写成文字。只输出原话，不加解释，不回答它。"); l.Sound(pcm); l.Commit(); var heard = l.Answer(null, CancellationToken.None); if (heard.Error == null) { error = null; return heard.Text.Trim(); } }
                    catch (AggregateException) { }
                    catch (InvalidOperationException) { }
                }
            var r = Ask(Fast, new[] { Turn("user", new object[] { Sound(wav), Words("把这段话原样写成文字。只输出原话，不加解释，不回答它。") }) }, 200, null, CancellationToken.None); error = r.Error; return r.Text.Trim();
        }

        /// <summary>A minute of a recording, word for word. Null when it could not be heard.</summary>
        public string Dictated(byte[] wav, CancellationToken stop, string known = null)
        {
            if (known != null) { if (known.Length > 6000) known = null; else { var k = Ask(Fast, new[] { Turn("user", new object[] { Sound(wav), Words("这是一段录音里剪下来的一小截。整段录音的文字是：\n" + known + "\n\n只写出这一小截里说的话，一字不差，标点和人名、数字的写法照整段的来。前后没听到的不要补。只输出这一小截的字；没有人说话就写 〔没有人说话〕。") }) }, 200, null, stop); return k.Error != null || k.Text.Trim().Length == 0 ? null : k.Text.Trim(); } }
            var r = Ask(Fast, new[] { Turn("user", new object[] { Sound(wav), Words("把这段录音里说的话逐字写成文字：不翻译，不概括，不补全，不回答它。换了一个人说话就另起一行。数字、日期、金额写成阿拉伯数字。听不清的地方写 〔听不清〕；从头到尾没有人说话，只写 〔没有人说话〕。") }) }, 900, null, stop); return r.Error != null || r.Text.Trim().Length == 0 ? null : r.Text.Trim();
        }

        /// <summary>spare: the picture only helps, the words alone will do for a model that cannot look. think: how many words it may think to itself first; 0 is none. whole: a line that was cut off by the limit is not handed on, it stays in Tail.</summary>
        public Reply Ask(string model, object[] messages, int most, Action<string> line, CancellationToken stop, bool spare = false, int think = 0, bool whole = false, Func<string, bool> enough = null)
        {
            long t = Clock.Ms; int shown = messages.OfType<Dictionary<string, object>>().Select(x => x["content"] as object[]).Where(x => x != null).Sum(x => x.OfType<Dictionary<string, object>>().Count(y => { if ((string)y["type"] != "image_url") return false; Meter.Shown((string)((Dictionary<string, object>)y["image_url"])["url"]); return true; })); var r = Ask7(model, messages, most, line, stop, spare, think, whole, enough); Meter.Asked(t, r.First, Clock.Ms, shown); return r;
        }
        Reply Ask7(string model, object[] messages, int most, Action<string> line, CancellationToken stop, bool spare, int think, bool whole, Func<string, bool> enough = null)
        {
            var how = How(model); bool shown = Pictured(messages); Reply first = null; int bent = 0, same = 0; for (int tries = 0; ;)
            {
                if (shown && how.Blind) { if (spare) { messages = Unseen(messages); shown = false; } else if (model != Fast && !How(Fast).Blind) return Ask7(Fast, messages, most, line, stop, false, 0, whole, enough); }
                bool began; var r = Raced7(model, messages, most, line, stop, how, out began, think, whole, enough); if (r.Error == null) { if (r.First > 0) how.Usual = how.Usual == 0 ? r.First : how.Usual * 0.7 + r.First * 0.3; if (bent > 0) Keep(model, how); return r; }
                if (began || stop.IsCancellationRequested || r.Status == 401 || r.Status == 403 || r.Status == 404) return r;       // nothing had been written yet, so asking again repeats nothing
                if (r.Mused && bent < 8) { how = how.Copy(); if (how.Extra == 0) how.Low = true; how.Extra = Math.Min(16000, Math.Max(3000, how.Extra * 3)); bent++; continue; }       // all the room went into thinking
                if (r.Status == 400 || r.Status == 415 || r.Status == 422)
                {
                    first = first ?? r; if (shown && sightless.IsMatch(r.Error) && !how.Blind) { how = how.Copy(); how.Blind = true; Keep(model, how); if (spare || model != Fast) continue; return r; }
                    if (same++ == 0 && !Regex.IsMatch(r.Error, "enable_thinking|thinking_budget|stream_options|temperature|max_tokens|max_completion_tokens|modalit|reasoning_effort", RegexOptions.IgnoreCase)) continue; var next = bent < 8 ? how.Bent(r.Error, Omni(model)) : null; if (next == null) return first; how = next; bent++; continue;
                }
                if (tries >= 2) return r; Thread.Sleep(r.Wait > 0 ? Math.Min(20000, r.Wait) : r.Status == 429 ? 2000 + tries * 4000 : 400 + tries * 1200); tries++;
            }
        }

        /// <summary>
        /// One question in a hundred never gets an answer, and waiting for it once cost 45 seconds. The first word usually comes within two seconds: when it takes more than twice as long as usual, the same question is asked again beside the first one.
        /// Whoever says the first word is listened to, the others are hung up on, so nothing is ever heard twice.
        /// </summary>
        Reply Raced7(string model, object[] messages, int most, Action<string> line, CancellationToken stop, Manner how, out bool began, int think = 0, bool whole = false, Func<string, bool> enough = null)
        {
            var hearts = new List<Heart>(); int won = 0, patience = how.Usual == 0 ? 4000 : (int)Math.Min(12000, Math.Max(2600, how.Usual * 2.2)); long t = Clock.Ms, spoke = 0; var cuts = new List<CancellationTokenSource>(); var runs = new List<Task<KeyValuePair<Reply, bool>>>();
            Action start = () =>
            {
                int me = runs.Count + 1; var cut = CancellationTokenSource.CreateLinkedTokenSource(stop); cuts.Add(cut); var heart = new Heart { At = Clock.Ms }; hearts.Add(heart);
                runs.Add(Task.Factory.StartNew(() => { bool b; var one = Once(model, messages, most, line, cut.Token, how, out b, () => { if (Interlocked.CompareExchange(ref won, me, 0) != 0) return false; spoke = Clock.Ms; return true; }, think, whole, heart, enough); return new KeyValuePair<Reply, bool>(one, b); }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default));
            };
            start(); while (true)
            {
                int w = Thread.VolatileRead(ref won); if (w != 0)
                {
                    for (int i = 0; i < cuts.Count; i++) if (i != w - 1) cuts[i].Cancel(); var other = Beside8(runs[w - 1], hearts[w - 1], token => { bool b; return Once(model, messages, most, null, token, how, out b, () => true, think, whole, null, enough); }, line, stop); if (other != null) { cuts[w - 1].Cancel(); began = true; other.First = (int)(spoke - t); other.Total = (int)(Clock.Ms - t); return other; } var first = runs[w - 1].Result; began = first.Key.Text.Length > 0; first.Key.First = (int)(spoke - t); first.Key.Total = (int)(Clock.Ms - t); return first.Key;
                }
                if (runs.TrueForAll(x => x.IsCompleted)) { if (Thread.VolatileRead(ref won) != 0) continue; var last = runs[runs.Count - 1].Result; began = last.Value; last.Key.Total = (int)(Clock.Ms - t); return last.Key; }
                if (runs.Count < 3 && Clock.Ms - t > (long)patience * runs.Count && !stop.IsCancellationRequested) start(); Thread.Sleep(5);
            }
        }

        /// <summary>What has been handed on of an answer that is still being written, and when the last of it came.</summary>
        sealed class Heart { public long At; public bool Off; public readonly StringBuilder Given = new StringBuilder(); }
        public static int Stuck8;       // how often an answer has stopped in the middle, for the log

        /// <summary>
        /// One answer in two hundred stops in the middle and goes on seconds later, or never. After a second and a half of silence the same question is asked again beside it. Whichever is complete first is taken:
        /// the new one only when it begins with exactly the lines that were handed on already, so that nothing is ever heard twice or changed afterwards. Null when the first one came to its end by itself.
        /// </summary>
        static Reply Beside8(Task<KeyValuePair<Reply, bool>> main, Heart heart, Func<CancellationToken, Reply> ask, Action<string> line, CancellationToken stop)
        {
            Task<Reply> other = null; CancellationTokenSource cut = null; int asked = 0; try
            {
                while (!stop.IsCancellationRequested && (!main.IsCompleted || other != null && main.Result.Key.Error != null))
                {
                    if (other == null && asked < 2 && !main.IsCompleted && Clock.Ms - Interlocked.Read(ref heart.At) > 1500 * (asked + 1)) { asked++; Interlocked.Increment(ref Stuck8); cut = CancellationTokenSource.CreateLinkedTokenSource(stop); var token = cut.Token; other = Task.Factory.StartNew(() => ask(token), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default); }
                    if (other != null && other.IsCompleted)
                    {
                        var got = other.Status == TaskStatus.RanToCompletion ? other.Result : null; other = null; if (got == null || got.Error != null || got.Full || got.Text.Trim().Length == 0) continue;
                        lock (heart)
                        {
                            string given = heart.Given.ToString(), all = got.Text.EndsWith("\n", StringComparison.Ordinal) ? got.Text : got.Text + "\n"; if (main.IsCompleted && main.Result.Key.Error == null || !all.StartsWith(given, StringComparison.Ordinal)) continue;
                            heart.Off = true; string rest = all.Substring(given.Length); if (line != null && rest.Length > 0) foreach (var l in rest.Substring(0, rest.Length - 1).Split('\n')) line(l); return got;
                        }
                    }
                    Thread.Sleep(5);
                }
                return null;
            }
            finally { if (cut != null) cut.Cancel(); }
        }

        Reply Once(string model, object[] messages, int most, Action<string> line, CancellationToken stop, Manner how, out bool began, Func<bool> mine, int think = 0, bool whole = false, Heart heart = null, Func<string, bool> enough = null)
        {
            var r = new Reply(); began = false; long t = Clock.Ms; var all = new StringBuilder(); var open = new StringBuilder(); var plain = new StringBuilder(); var head = new StringBuilder(); int thought = 0; bool heard = false, mused = false; string ended = null;
            var body = new Dictionary<string, object> { { "model", model }, { "messages", messages }, { "stream", true }, { how.Old ? "max_tokens" : "max_completion_tokens", most + think + how.Extra } };
            if (how.Count) body["stream_options"] = new Dictionary<string, object> { { "include_usage", true } }; if (how.Cool) body["temperature"] = 0; if (how.Still) { body["enable_thinking"] = think > 0; if (think > 0 && how.Budget) body["thinking_budget"] = think; } if (how.Low && think == 0) body["reasoning_effort"] = "low"; if (how.Text && Omni(model)) body["modalities"] = new[] { "text" };
            Func<string, bool> hand = l => { if (heart == null) { line(l); return true; } lock (heart) { if (heart.Off) return false; line(l); heart.Given.Append(l).Append('\n'); return true; } };
            Func<bool> life = () => { if (heard) return true; if (!mine()) return false; heard = true; r.First = (int)(Clock.Ms - t); return true; };       // thinking counts as a sign of life, so nobody else is asked meanwhile
            Func<string, bool> say = bit =>       // false when somebody else was faster
            {
                if (thought == 0) { head.Append(bit); string h = head.ToString().TrimStart(); if (h.Length < 7 && "<think>".StartsWith(h, StringComparison.Ordinal)) return true; if (h.StartsWith("<think>", StringComparison.Ordinal)) { thought = 1; bit = h.Substring(7); head.Length = 0; } else { thought = 2; bit = head.ToString(); } }
                if (thought == 1) { head.Append(bit); mused = true; if (!life()) return false; string h = head.ToString(); int end = h.IndexOf("</think>", StringComparison.Ordinal); if (end < 0) return true; thought = 2; bit = h.Substring(end + 8).TrimStart('\n', '\r', ' '); if (bit.Length == 0) return true; }       // what it thinks aloud in front of the answer is no part of it
                if (!life()) return false; all.Append(bit); if (line == null) return true; foreach (char ch in bit) { if (ch != '\n') { open.Append(ch); continue; } if (!hand(open.ToString())) return false; open.Length = 0; } return true;
            };
            using (var limit = CancellationTokenSource.CreateLinkedTokenSource(stop))
            {
                limit.CancelAfter(45000);
                try
                {
                    var ask = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(Unlit(json.Serialize(body)), Encoding.UTF8, "application/json") };
                    using (var answer = http.SendAsync(ask, HttpCompletionOption.ResponseHeadersRead, limit.Token).Result)
                    {
                        if (!answer.IsSuccessStatusCode) { string why = answer.Content.ReadAsStringAsync().Result; if (secret.Length > 5) why = why.Replace(secret, "***"); r.Status = (int)answer.StatusCode; var later = answer.Headers.RetryAfter; if (later != null && later.Delta != null) r.Wait = (int)later.Delta.Value.TotalMilliseconds; r.Error = "HTTP " + r.Status + " " + (why.Length > 300 ? why.Substring(0, 300) : why); return r; }
                        using (var stream = answer.Content.ReadAsStreamAsync().Result)
                        using (limit.Token.Register(stream.Dispose))
                        using (var read = new StreamReader(stream, Encoding.UTF8))
                        {
                            string s;
                            while ((s = read.ReadLine()) != null)
                            {
                                limit.CancelAfter(15000); if (heart != null) Interlocked.Exchange(ref heart.At, Clock.Ms);       // it is talking. When it falls silent in the middle, that is the end of it
                                if (!s.StartsWith("data:", StringComparison.Ordinal)) { if (s.Length > 0 && s[0] != ':' && !s.StartsWith("event:", StringComparison.Ordinal) && !s.StartsWith("id:", StringComparison.Ordinal) && !s.StartsWith("retry:", StringComparison.Ordinal)) plain.Append(s).Append('\n'); continue; } s = s.Substring(5).Trim(); if (s == "[DONE]") break; if (s.Length == 0) continue;
                                var d = json.DeserializeObject(s) as Dictionary<string, object>; if (d == null) continue; object x;
                                if (d.TryGetValue("error", out x) && x != null) { r.Error = json.Serialize(x); break; }
                                if (d.TryGetValue("usage", out x) && x is Dictionary<string, object>) { var u = (Dictionary<string, object>)x; r.In = Number(u, "prompt_tokens"); r.Out = Number(u, "completion_tokens"); }
                                if (!d.TryGetValue("choices", out x)) continue; var c = x as object[]; if (c == null || c.Length == 0) continue;
                                var one = (Dictionary<string, object>)c[0]; if (one.TryGetValue("finish_reason", out x) && x is string) ended = (string)x; if (!one.TryGetValue("delta", out x) || !(x is Dictionary<string, object>)) continue; var said = (Dictionary<string, object>)x;
                                if (said.TryGetValue("reasoning_content", out x) && x is string && ((string)x).Length > 0 || said.TryGetValue("reasoning", out x) && x is string && ((string)x).Length > 0) { mused = true; if (!life()) { r.Error = "另一次先答了"; return r; } }
                                if (!said.TryGetValue("content", out x)) continue; string bit = x as string; if (string.IsNullOrEmpty(bit)) continue; if (!say(bit)) { r.Error = "另一次先答了"; return r; } if (enough != null && enough(all.ToString())) { r.Cut = true; break; }
                            }
                            if (all.Length == 0 && r.Error == null && plain.Length > 0)       // it did not stream: the whole answer came in one piece
                            {
                                var d = Whole(plain.ToString()); object x; if (d == null) r.Error = "这个地址回的不是模型的回答：" + Scene.Cut(Regex.Replace(plain.ToString(), @"<[^>]*>|\s+", " ").Trim(), 80); else if (d.TryGetValue("error", out x) && x != null) r.Error = json.Serialize(x);
                                else if (d.TryGetValue("choices", out x) && x is object[] && ((object[])x).Length > 0) { var one = (Dictionary<string, object>)((object[])x)[0]; if (one.TryGetValue("finish_reason", out x) && x is string) ended = (string)x; if (one.TryGetValue("message", out x) && x is Dictionary<string, object> && ((Dictionary<string, object>)x).TryGetValue("content", out x) && x is string && !say((string)x)) { r.Error = "另一次先答了"; return r; } }
                            }
                            if (thought == 0 && head.Length > 0) { thought = 2; string left = head.ToString(); head.Length = 0; if (life()) { all.Append(left); open.Append(left); } }
                        }
                    }
                    r.Full = r.Error == null && all.Length > 0 && (ended == "length" || ended == null && r.Out >= most); if (r.Full) r.Tail = open.ToString(); if (line != null && open.Length > 0 && !(whole && r.Full)) hand(open.ToString()); if (r.Error == null && all.Length == 0 && (mused || ended == "length")) { r.Mused = true; r.Error = "只想了，没有回答"; }
                }
                catch (AggregateException e) { if (!stop.IsCancellationRequested) r.Error = limit.IsCancellationRequested ? "没有按时回答" : Root(e); }
                catch (IOException e) { if (!stop.IsCancellationRequested) r.Error = e.Message; }
                catch (ObjectDisposedException) { if (!stop.IsCancellationRequested) r.Error = "没有按时回答"; }
                catch (WebException e) { if (!stop.IsCancellationRequested) r.Error = e.Message; }
            }
            r.Text = all.ToString(); r.Total = (int)(Clock.Ms - t); began = all.Length > 0;
            return r;
        }

        /// <summary>What really went wrong, below the wrapping.</summary>
        static string Root(Exception e) { while (e.InnerException != null) e = e.InnerException; return e.Message; }
        static Dictionary<string, object> Whole(string s) { try { return json.DeserializeObject(s) as Dictionary<string, object>; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } }

        /// <summary>The names of the models the gateway has, as far as it tells.</summary>
        public List<string> Models()
        {
            var l = new List<string>(); using (var limit = new CancellationTokenSource(6000)) try { using (var a = http.GetAsync(root.TrimEnd('/') + "/models", limit.Token).Result) { object x; var d = a.IsSuccessStatusCode ? Whole(a.Content.ReadAsStringAsync().Result) : null; if (d != null && d.TryGetValue("data", out x) && x is object[]) foreach (var m in (object[])x) { var o = m as Dictionary<string, object>; if (o != null && o.TryGetValue("id", out x) && x is string) l.Add((string)x); } } } catch (AggregateException) { } l.Sort(StringComparer.OrdinalIgnoreCase); return l;
        }

        static int Number(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is int ? (int)v : 0; }
    }
}
