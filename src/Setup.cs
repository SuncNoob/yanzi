using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("燕子")]
[assembly: AssemblyProduct("燕子 yanzi")]
[assembly: AssemblyVersion(Yanzi.About.Version + ".0.0")]
[assembly: AssemblyFileVersion(Yanzi.About.Version + ".0.0")]

namespace Yanzi
{
    static class About { public const string Version = "0.9"; }

    /// <summary>Tries a gateway the way the work will use it: words for the large model, a picture for the fast one. What is wrong is said in words somebody can act on.</summary>
    static class Trial
    {
        /// <summary>The model that was tried, ready to work with. Null when it cannot be used; told says why, or how fast it is.</summary>
        public static Brain Run(Door d, out string told)
        {
            Uri a; d.Url = Door.Tidy(d.Url); if (!Uri.TryCreate(d.Url, UriKind.Absolute, out a) || a.Host.Length == 0) { told = "网关地址不完整，要像 https://…/v1"; return null; } if (d.Deep.Length == 0 || d.Fast.Length == 0) { told = "两个模型名都要填"; return null; }
            var brain = new Brain(d); var ask = new[] { Yanzi.Brain.Turn("user", "只回答一个字：好") }; var r = brain.Ask(brain.Deep, ask, 60, null, CancellationToken.None);
            if (r.Error != null && (r.Status == 404 || r.Status == 405 || r.Status == 0 && r.Error.StartsWith("这个地址回的不是", StringComparison.Ordinal)) && !Regex.IsMatch(a.AbsolutePath, @"/v\d", RegexOptions.IgnoreCase))       // people leave out the /v1
            {
                var e = new Door { Url = d.Url + "/v1", Key = d.Key, Deep = d.Deep, Fast = d.Fast }; var other = new Brain(e); var r2 = other.Ask(other.Deep, ask, 60, null, CancellationToken.None); if (r2.Error == null || r2.Status != 404 && r2.Status != 405 && r2.Status != 0) { d.Url = e.Url; brain = other; r = r2; }
            }
            if (r.Error != null) { told = Why(r, d.Deep, a.Host, d.Key); return null; } int deep = r.Total;
            string number; byte[] picture = Number(out number); Reply seen = null, also = null; bool live = false; int looks = 0; var b = brain; Func<string, Reply> look = m => b.Ask(m, new[] { Yanzi.Brain.Turn("user", new object[] { Yanzi.Brain.Picture(picture), Yanzi.Brain.Words("图里写着一个四位数，是多少？只回答数字。") }) }, 40, null, CancellationToken.None);
            var two = new List<Task> { Task.Run(() => { seen = look(b.Fast); }), Task.Run(() => { live = b.Awake(); if (!live) return; long t = Clock.Ms; var q = b.Quick("看图回答。", "图里写着一个四位数，是多少？只回答数字。", "只回答数字。", picture, 40, null, CancellationToken.None); live = q.Live && q.Error == null && q.Text.Contains(number); looks = (int)(Clock.Ms - t); }) }; if (d.Deep != d.Fast) two.Add(Task.Run(() => { also = look(b.Deep); })); Task.WaitAll(two.ToArray());
            if (seen.Error != null) { told = b.How(b.Fast).Blind ? "快模型「" + d.Fast + "」看不了图片，换一个能看图的" : Why(seen, d.Fast, a.Host, d.Key); return null; } if (!seen.Text.Contains(number)) { told = "快模型「" + d.Fast + "」没有看出图里的数字，换一个能看图的"; return null; }
            d.Blind = also != null && (b.How(b.Deep).Blind || also.Error == null && !also.Text.Contains(number)); bool blind = d.Blind || also != null && also.Error != null; /* an error may be gone tomorrow, so that is not kept */ if (blind) b.How(b.Deep).Blind = true; d.Live = live; bool bare = Door.Bare(d.Url);       // one line beside the bird holds about thirty characters: what matters must not be cut off
            told = blind && bare ? "可以用了，但地址没加密，密钥明文发出，大模型看不了图" : blind ? "可以用了，但大模型看不了图，错了难查出来，最好换个能看图的" : bare ? "可以用了，但这个地址没有加密，密钥是明文发出去的" : "可以用了。大模型 " + Seconds(deep) + "，快模型 " + Seconds(live ? looks : seen.Total); return b;
        }

        static string Seconds(int ms) { return (ms / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " 秒"; }

        static string Why(Reply r, string model, string host, string key)
        {
            string e = r.Error ?? ""; if (r.Status == 401 || r.Status == 403) return key.Length == 0 ? "这个网关要密钥，还没有填" : "密钥不对，或者它不能用「" + model + "」"; if (r.Status == 404 || r.Status == 400 && Regex.IsMatch(e, "model.{0,40}(?:not|n't|exist|found|unknown|invalid)|模型.{0,12}(?:不存在|未|没有|无效)", RegexOptions.IgnoreCase | RegexOptions.Singleline)) return "没有找到「" + model + "」：看看模型名，还有地址要不要带 /v1"; if (r.Status == 429) return "网关说太忙，或者额度用完了，等一会儿再试";
            if (r.Status == 0 && Regex.IsMatch(e, "remote name|无法解析|could not be resolved|connect|连接|refused|拒绝|TLS|SSL|安全通道|信任|没有按时", RegexOptions.IgnoreCase)) return "连不上 " + host + "：" + Scene.Cut(e, 80); return "「" + model + "」没有答：" + Scene.Cut(Regex.Replace(e, @"\s+", " "), 160);
        }

        /// <summary>A number nobody can guess, drawn as a picture.</summary>
        static byte[] Number(out string number)
        {
            number = Environment.GetEnvironmentVariable("YANZI_NUMBER") ?? new Random().Next(2000, 9999).ToString(); using (var b = new Bitmap(480, 200)) using (var g = Graphics.FromImage(b)) using (var f = new Font("Arial", 90, FontStyle.Bold, GraphicsUnit.Pixel)) using (var m = new MemoryStream()) { g.Clear(Color.White); g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; g.DrawString(number, f, Brushes.Black, 120, 45); b.Save(m, ImageFormat.Jpeg); return m.ToArray(); }
        }
    }

    /// <summary>The four things somebody has to say before the bird can work, and one button.</summary>
    sealed class Setup : Form
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l);
        const string first = "屏幕画面和读到的文字会发给这个网关。"; static readonly Color ink = Color.FromArgb(27, 27, 31), soft = Color.FromArgb(110, 110, 118), red = Color.FromArgb(196, 43, 20);
        readonly TextBox url = new TextBox { AccessibleName = "网关地址" }, key = new TextBox { AccessibleName = "密钥", UseSystemPasswordChar = true }; readonly ComboBox deep = new ComboBox { AccessibleName = "大模型", DropDownStyle = ComboBoxStyle.DropDown }, fast = new ComboBox { AccessibleName = "快模型", DropDownStyle = ComboBoxStyle.DropDown };
        readonly Label told = new Label { AutoSize = false, Text = first, ForeColor = soft }; readonly Button go = new Button { Text = "测试并保存", FlatStyle = FlatStyle.Flat, BackColor = ink, ForeColor = Color.White }; readonly Door old; string asked = "", failed = null; public Action<Door, Brain, string> Ready = delegate { };

        public Setup(Door now)
        {
            old = now; Text = "燕子 " + About.Version + " 设置"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterScreen; BackColor = Color.White; ForeColor = ink; AutoScaleMode = AutoScaleMode.None; ShowIcon = false; TopMost = true;
            float k = Layer.Scale(this); Font = new Font("Microsoft YaHei UI", 9.75f * k * 96 / 72, FontStyle.Regular, GraphicsUnit.Pixel); int pad = (int)(22 * k), left = (int)(100 * k), wide = (int)(340 * k), row = (int)(40 * k), y = pad; url.Text = now.Url; deep.Text = now.Deep; fast.Text = now.Fast;
            foreach (var x in new Control[] { url, key, deep, fast }) { Controls.Add(new Label { Text = x.AccessibleName, AutoSize = false, Bounds = new Rectangle(pad, y + (int)(3 * k), left - pad, row - (int)(8 * k)) }); x.SetBounds(left, y, wide, x.Height); Controls.Add(x); y += row; }
            told.SetBounds(pad, y + (int)(2 * k), left + wide - pad, (int)(46 * k)); Controls.Add(told); y += (int)(52 * k); go.FlatAppearance.BorderSize = 0; go.SetBounds(left + wide - (int)(112 * k), y, (int)(112 * k), (int)(32 * k)); Controls.Add(go); AcceptButton = go; ClientSize = new Size(left + wide + pad, y + go.Height + pad - (int)(4 * k));
            Shown += delegate { SendMessage(url.Handle, 0x1501, new IntPtr(1), "https://…/v1"); Cue(); (url.Text.Length == 0 ? url : key).Focus(); Windows.Raise(Handle); };
            KeyPreview = true; KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape && go.Enabled) Close(); }; go.Click += delegate { Try(); }; deep.DropDown += delegate { List(); }; fast.DropDown += delegate { List(); }; foreach (var x in new Control[] { url, key, deep, fast }) x.TextChanged += delegate { failed = null; if (go.Enabled) go.Text = "测试并保存"; }; url.TextChanged += delegate { if (IsHandleCreated) Cue(); };
        }

        Door Typed() { string k = key.Text.Trim(), u = Door.Tidy(url.Text); return new Door { Url = u, Key = k.Length > 0 ? k : Door.Same(u, old.Url) ? old.Key : "", Deep = deep.Text.Trim(), Fast = fast.Text.Trim() }; }

        /// <summary>What the empty key field says. A stored key is only ever used for the gateway it was stored for.</summary>
        void Cue() { bool same = Door.Same(Door.Tidy(url.Text), old.Url); SendMessage(key.Handle, 0x1501, new IntPtr(1), same && old.Key.Length > 0 ? "已经存好，不改就空着" : same && old.Lost ? "换了电脑或账号，要重新填" : ""); }

        /// <summary>The names the gateway has, for choosing instead of typing. A gateway that does not tell them leaves the list empty.</summary>
        void List()
        {
            var d = Typed(); string at = d.Url + "\n" + d.Key; if (d.Url.Length == 0 || at == asked) return; asked = at; List<string> names; UseWaitCursor = true; try { names = new Brain(d).Models(); } finally { UseWaitCursor = false; } foreach (var b in new[] { deep, fast }) { string was = b.Text; b.Items.Clear(); b.Items.AddRange(names.ToArray()); b.Text = was; b.MaxDropDownItems = 14; }
        }

        void Try()
        {
            var d = Typed(); if (failed != null && failed == d.Url + "\n" + d.Key + "\n" + d.Deep + "\n" + d.Fast) { Ready(d, new Brain(d), "已保存，还没有测通"); Close(); return; }       // pressed again on purpose
            go.Enabled = false; go.Text = "在测试…"; told.ForeColor = soft; told.Text = "正在向网关提问"; Task.Run(() =>
            {
                string say; Brain b; try { b = Trial.Run(d, out say); } catch (AggregateException e) { b = null; say = "没有测成：" + e.GetBaseException().Message; }
                if (IsDisposed) return; BeginInvoke((Action)(() => { go.Enabled = true; if (b != null) { Ready(d, b, say); Close(); return; } url.Text = d.Url.Length > 0 ? d.Url : url.Text; told.ForeColor = red; told.Text = say; failed = d.Url + "\n" + d.Key + "\n" + d.Deep + "\n" + d.Fast; go.Text = "仍然保存"; }));
            });
        }
    }
}
