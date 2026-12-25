using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Yanzi
{
    /// <summary>What can be taken out of whatever somebody was sent: an address, a key, the names of two models; in one line or in ten, with or without words around them.</summary>
    sealed class Particulars
    {
        public string Url, Key, Deep, Fast; public bool Any { get { return Url != null || Key != null || Deep != null || Fast != null; } }

        static readonly Regex address = new Regex(@"https?://[^\s""'<>，。；、（）()【】「」]+|(?<![\w@./-])(?:localhost|\d{1,3}(?:\.\d{1,3}){3}|(?:[a-z0-9-]+\.)+[a-z]{2,})(?::\d+(?:/[\w./-]*)?|/[\w./-]*)", RegexOptions.IgnoreCase);
        static readonly Regex secret = new Regex(@"(?:密钥|秘钥|密匙|令牌|api[\s_-]*key|(?<![\w-])(?:secret|token|key))\s*[）)]?\s*(?:是|为|[:：=])?\s*[""'「“]?(?<k>[A-Za-z0-9_\-.+/=]{6,})", RegexOptions.IgnoreCase), bare = new Regex(@"(?<![\w/.-])(?:(?:sk|ak|gw|pk)[-_][A-Za-z0-9_\-]{6,}|(?=[A-Za-z_\-]*\d)(?=[\d_\-]*[A-Za-z])[A-Za-z0-9_\-]{24,})(?![\w/.-])");
        const string named = @"[""'「“]?(?<m>[A-Za-z][\w.\-/:]*\w)"; static readonly Regex large = new Regex(@"(?:(?:大|主|强)模型[^A-Za-z\r\n]{0,10}|(?<![\w-])(?:deep|large)\s*[:：=]\s*)" + named, RegexOptions.IgnoreCase), quick = new Regex(@"(?:(?:快|小|视觉|看图)模型[^A-Za-z\r\n]{0,10}|(?<![\w-])(?:fast|quick|vision)\s*[:：=]\s*)" + named, RegexOptions.IgnoreCase), model = new Regex(@"(?<![\w./:-])[A-Za-z][A-Za-z]*[\w.\-/]*\d[\w.\-/:]*(?![\w./:-])"), light = new Regex("flash|omni|vl|mini|lite|haiku|air|fast|turbo", RegexOptions.IgnoreCase);

        /// <summary>asked: what was asked for just now, "url", "key", "deep" or "fast". One word alone is the answer to that.</summary>
        public static Particulars Of(string text, string asked)
        {
            var p = new Particulars(); string t = Regex.Replace(text.Trim(), @"^Bearer\s+", "", RegexOptions.IgnoreCase), word = t.Trim('"', '\'', '「', '」', '“', '”', ' '); if (!Regex.IsMatch(word, @"[\s，。；]") && word.IndexOf("://", StringComparison.Ordinal) < 0) { if (asked == "key") p.Key = word; else if (asked == "deep") p.Deep = word; else if (asked == "fast") p.Fast = word; else if (asked == "url" && Regex.IsMatch(word, @"^(?:localhost|[\w-]+(?:\.[\w-]+)+)(?::\d+)?(?:/\S*)?$") && !bare.IsMatch(word)) p.Url = Door.Tidy(word); if (p.Any) return p; }
            var a = address.Match(t); if (a.Success) { string u = Door.Tidy(a.Value.TrimEnd('.', ',', ';', ':')); if (u.Length > 0) p.Url = u; t = address.Replace(t, " "); }
            var m = large.Match(t); if (m.Success) p.Deep = m.Groups["m"].Value; m = quick.Match(t); if (m.Success) p.Fast = m.Groups["m"].Value; var k = secret.Match(t); if (!k.Success) k = bare.Match(t); if (k.Success) p.Key = k.Groups["k"].Success ? k.Groups["k"].Value : k.Value; if (p.Deep != null || p.Fast != null) return p;
            if (p.Key != null) t = t.Replace(p.Key, " "); foreach (var x in model.Matches(t).Cast<Match>().Select(x => x.Value).Where(x => x.IndexOf('-') > 0 || x.IndexOf('.') > 0).Distinct().Take(2)) if (light.IsMatch(x) ? p.Fast == null : p.Deep != null) p.Fast = x; else p.Deep = x; return p;
        }

        static readonly Regex other = new Regex("embed|rerank|tts|asr|speech|voice|image|video|audio|whisper|ocr|wan\\d|moderation|guard|translate|-mt", RegexOptions.IgnoreCase), strong = new Regex("max|opus|ultra|pro(?![a-z])|sonnet|large|gpt-5|-k\\d|plus", RegexOptions.IgnoreCase), small = new Regex("mini|nano|lite|flash|haiku|tiny|omni|vl|air|turbo", RegexOptions.IgnoreCase), sees = new Regex("omni|vl|vision|4o|haiku|plus|gemini|gpt-5", RegexOptions.IgnoreCase);
        /// <summary>The names a gateway has, the likeliest first, without those that do something else.</summary>
        public static IEnumerable<string> Likely(IEnumerable<string> names, bool deep) { return names.Where(n => !other.IsMatch(n)).OrderByDescending(n => deep ? (strong.IsMatch(n) ? 2 : 0) - (small.IsMatch(n) ? 3 : 0) : (small.IsMatch(n) ? 2 : 0) + (sees.IsMatch(n) ? 3 : 0)).ThenByDescending(n => n, StringComparer.OrdinalIgnoreCase); }
    }

    sealed partial class Nest
    {
        static readonly string[] none = new string[0]; Door door; string asked = ""; bool free, begun; int trial; List<string> names = new List<string>(); readonly HashSet<string> sure = new HashSet<string>(); Action<string> once;

        /// <summary>Where the models are. Whoever was sent the particulars pastes the message as it is, and is asked only for what is not in there. The key is never shown.</summary>
        void Settings()
        {
            if (now != null) return; if (show == Card.Meet) { want = true; Placed(); return; } Close(); trial++; door = Access.Load(); door.Lost = false; begun = brain == null; free = !begun && door.Key.Length == 0 || Door.Near(Host()); names.Clear(); sure.Clear(); if (begun) { Onward(); return; }
            sure.Add("deep"); sure.Add("fast"); Meet("接的是 " + Host(), new[] { "- 大模型 " + door.Deep, "- 快模型 " + door.Fast }, "url", "换网关就贴新的地址", new[] { "换大模型", "换快模型", "换密钥" });
        }
        string Host() { Uri u; return Uri.TryCreate(door.Url, UriKind.Absolute, out u) ? u.Host : door.Url; }

        void Meet(string head, string[] more, string ask, string cue, string[] choices, bool bad = false)
        {
            if (show != Card.Meet) Shut(); else if (line.Visible) { closing = true; line.Hide(); closing = false; } line.Typed = ""; carry = ""; show = Card.Meet; asked = ask; line.Secret = ask == "key"; once = c => Meet(head, more, ask, c, choices, bad); card.Begin(Bird.Home, Rectangle.Empty, false, bad); card.picking = false; card.Soft = true; card.Tell(head); foreach (var m in more) card.Tell(m); if (choices.Length > 0) card.Add(Slip.Part.Choices, "", choices); if (cue != null) Hint(cue); Bird.Gone = true; want = cue != null; card.Lay();
        }
        const string masked = "贴在这里，不会显示出来";

        /// <summary>Asks for what is still missing. When nothing is, it tries it.</summary>
        void Onward()
        {
            if (door.Url.Length == 0) { Meet("先接上你的模型", new[] { "把网关地址和密钥贴进来，别人发你的整段话也行。", "以后屏幕画面和读到的文字会发给这个网关。" }, "url", "https://…/v1", none); return; } if (door.Key.Length == 0 && !free) { Meet("还差密钥", new[] { "- 网关 " + Host() }, "key", masked, new[] { "它不要密钥" }); return; }
            int mine = ++trial; var d = door; bool given = sure.Count > 1; Meet("在试，要几秒钟", new[] { "- 网关 " + Host() }, "", null, none); Task.Run(() =>
            {
                string told; Brain b; try
                {
                    if (!given)       // the names it has, before one is asked for that is not there
                    {
                        var all = new Brain(d).Models(); if (all.Count == 0 && !Regex.IsMatch(d.Url, @"/v\d")) { var e = new Door { Url = d.Url + "/v1", Key = d.Key }; all = new Brain(e).Models(); if (all.Count > 0) d.Url = e.Url; }
                        string miss = all.Count == 0 ? null : !sure.Contains("deep") && !all.Contains(d.Deep) ? "deep" : !sure.Contains("fast") && !all.Contains(d.Fast) ? "fast" : null; if (all.Count > 0) On(() => names = all); if (miss != null) { On(() => { if (mine == trial && show == Card.Meet) Which(miss, null); }); return; }
                    }
                    b = Trial.Run(d, out told);
                }
                catch (AggregateException e) { b = null; told = "没有测成：" + e.GetBaseException().Message; }
                On(() => { if (mine != trial || show != Card.Meet) return; if (b != null) Met(b, told); else Wrong(told); });
            });
        }

        void Which(string one, string said) { bool deep = one == "deep"; Meet(said ?? (deep ? "哪个当大模型？" : "哪个当快模型？"), new[] { deep ? "它负责想和检查，挑最强的。" : "它负责看屏幕，要快，还要能看图。" }, one, "写它的名字", Particulars.Likely(names, deep).Take(6).ToArray(), said != null); }

        /// <summary>It did not work: says why, and asks for the one thing that is wrong.</summary>
        void Wrong(string told)
        {
            if (told.StartsWith("密钥不对", StringComparison.Ordinal) || told.StartsWith("这个网关要密钥", StringComparison.Ordinal)) { door.Key = ""; free = false; Meet(told, none, "key", masked, none, true); } else if (told.StartsWith("没有找到「" + door.Deep + "」", StringComparison.Ordinal)) Which("deep", told); else if (told.StartsWith("没有找到「", StringComparison.Ordinal) || told.StartsWith("快模型「", StringComparison.Ordinal)) Which("fast", told);
            else Meet(told, none, "url", "换个地址", new[] { "再试一次", "先存着" }, true);
        }

        /// <summary>It works, and is kept. Whoever did this for the first time wants to see something now.</summary>
        void Met(Brain b, string told)
        {
            try { Access.Save(door); } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; Meet("没有存成：" + e.Message, none, "", null, new[] { "再试一次" }, true); return; } var old = brain; brain = lead.Brain = b; if (old != null) old.Rest(); Close(); if (begun && told.StartsWith("可以用了。", StringComparison.Ordinal)) { greet = "接好了，要做什么？"; Wish(); } else Bird.Set(b.How(b.Fast).Usual > 0 ? Mood.Done : Mood.Trouble, told);
        }
        string greet;

        /// <summary>Something was written or pasted on that card.</summary>
        void Given9(string text)
        {
            var p = Particulars.Of(text, asked); if (!p.Any) { once(asked == "url" ? "没看到地址，要像 https://…/v1" : "没看出来，再贴一次"); return; } if (p.Url != null) { if (!Door.Same(p.Url, door.Url)) { door.Key = ""; door.Live = null; door.Blind = false; sure.Clear(); names.Clear(); } door.Url = p.Url; free = Door.Near(Host()); } if (p.Key != null) door.Key = p.Key;
            if (p.Deep != null) { door.Deep = p.Deep; sure.Add("deep"); } if (p.Fast != null) { door.Fast = p.Fast; sure.Add("fast"); } Onward();
        }

        void Picked9(string what)
        {
            switch (what)
            {
                case "它不要密钥": free = true; Onward(); break; case "再试一次": Onward(); break; case "先存着": Met(new Brain(door), "已保存，还没有测通"); break; case "换密钥": Meet("新的密钥", new[] { "- 网关 " + Host() }, "key", masked, none); break; case "换大模型": case "换快模型": Named9(what == "换大模型" ? "deep" : "fast"); break;
                default: if (asked == "deep") door.Deep = what; else if (asked == "fast") door.Fast = what; else return; sure.Add(asked); Onward(); break;
            }
        }
        void Named9(string one) { if (names.Count > 0) { Which(one, null); return; } int mine = ++trial; var d = door; Meet("看看它有哪些", none, "", null, none); Task.Run(() => { var all = new Brain(d).Models(); On(() => { if (mine != trial || show != Card.Meet) return; names = all; Which(one, null); }); }); }

        /// <summary>
        /// Something is pasted into the line. A message with the particulars is read at once, so that the key never stands there. Files, a picture and a whole passage become what the wish is about;
        /// a few words simply go into the line. Says whether it has taken care of it.
        /// </summary>
        bool Pasted()
        {
            try
            {
                string text = System.Windows.Forms.Clipboard.ContainsText() ? System.Windows.Forms.Clipboard.GetText().Trim() : ""; if (show == Card.Meet) { if (text.Length == 0) return true; On(() => { if (show == Card.Meet) Given9(text); }); return true; } bool wish = show == Card.Wish || show == Card.Answer;
                if (text.Length > 0) { bool long9 = text.IndexOf('\n') >= 0 || text.Length > 160; if (!long9) return false; if (!wish) { line.Insert(Regex.Replace(text, @"\s*[\r\n]+\s*", " ")); return true; } var m = new Marks { Words = text.Replace("\r\n", "\n").Replace('\r', '\n'), Pasted = true }; On(() => { if (show == Card.Answer) carry = line.Typed; if (show != Card.Wish) Fresh(); marks = m; given.Clear(); Wish(); }); return true; } if (!wish) return false;
                var f = System.Windows.Forms.Clipboard.ContainsFileDropList() ? System.Windows.Forms.Clipboard.GetFileDropList().Cast<string>().ToArray() : none; if (f.Length == 0 && System.Windows.Forms.Clipboard.ContainsImage()) { string dir = Path.Combine(Access.Folder, "runs", "pasted"); Directory.CreateDirectory(dir); string file = Path.Combine(dir, "截图 " + DateTime.Now.ToString("HH-mm-ss") + ".png"); using (var i = System.Windows.Forms.Clipboard.GetImage()) { if (i == null) return false; i.Save(file, System.Drawing.Imaging.ImageFormat.Png); } f = new[] { file }; }
                if (f.Length == 0) return false; On(() => { if (show == Card.Answer) carry = line.Typed; if (show != Card.Wish) Fresh(); foreach (var x in f) if (!given.Contains(x, StringComparer.OrdinalIgnoreCase)) given.Add(x); Wish(); }); return true;
            }
            catch (System.Runtime.InteropServices.ExternalException) { return false; }
        }
        /// <summary>From an answer to a new wish, without looking at the window behind once more.</summary>
        void Fresh() { string c = carry; Shut(); carry = c; show = Card.Wish; }
    }
}
