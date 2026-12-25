using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Yanzi
{
    /// <summary>One gateway that speaks the OpenAI way, and the names of the two models there.</summary>
    sealed class Door
    {
        public string Url = "", Key = "", Deep = "qwen3.8-max", Fast = "qwen3.8-omni-flash"; public bool? Live;       // Live: whether it has a realtime line; null as long as nobody has tried
        public bool Blind;       // the large model gets nothing out of a picture: it cannot see, or this gateway drops pictures without a word
        public bool Lost;       // there is a key, but it was stored on another computer or for another account

        /// <summary>What people paste: with quotes around it, without https, with /chat/completions behind it.</summary>
        public static string Tidy(string url)
        {
            string u = Regex.Replace((url ?? "").Trim().Trim('"', '\'', '「', '」', '“', '”', '<', '>', ' '), @"[?#].*$", "").TrimEnd('/'); if (u.Length == 0 || Regex.IsMatch(u, "^https?:?/*$", RegexOptions.IgnoreCase)) return ""; if (!Regex.IsMatch(u, "^https?://", RegexOptions.IgnoreCase)) u = (Near(Regex.Match(u, @"^[^/:]+").Value) ? "http://" : "https://") + u;
            return Regex.Replace(u, @"/(?:chat/completions|chat|completions|responses|models|embeddings)$", "", RegexOptions.IgnoreCase).TrimEnd('/');
        }

        /// <summary>Two addresses of the same server. A key for one is nobody else's business.</summary>
        public static bool Same(string one, string other) { Uri a, b; return Uri.TryCreate(one, UriKind.Absolute, out a) && Uri.TryCreate(other, UriKind.Absolute, out b) && Uri.Compare(a, b, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0; }

        /// <summary>The key would go through the open net readable for everybody.</summary>
        public static bool Bare(string url) { Uri a; return Uri.TryCreate(url, UriKind.Absolute, out a) && a.Scheme == "http" && !Near(a.Host); }
        /// <summary>A computer of their own, or one in the same house.</summary>
        public static bool Near(string host) { return host.IndexOf('.') < 0 || Regex.IsMatch(host, @"^(?:127\.|10\.|192\.168\.|172\.(?:1[6-9]|2\d|3[01])\.|169\.254\.)|\.(?:local|lan|internal|localhost)$", RegexOptions.IgnoreCase); }
    }

    /// <summary>Where the models are and how to get in. A key pasted here is encrypted by Windows for this account on this computer, and is never written to a log.</summary>
    static class Access
    {
        /// <summary>Everything stays beside the program, so that deleting the folder removes all of it. Only where nothing may be written there it goes to the account's own folder.</summary>
        public static readonly string Folder = Own(AppDomain.CurrentDomain.BaseDirectory);
        static readonly string secret = Path.Combine(Folder, "key.bin"), place = Path.Combine(Folder, "address.txt"), kept = Path.Combine(Folder, "settings.json"); static readonly JavaScriptSerializer json = new JavaScriptSerializer();

        static string Own(string here)
        {
            string probe = Path.Combine(here, "." + Guid.NewGuid().ToString("N")); try { File.WriteAllText(probe, ""); File.Delete(probe); return here; } catch (UnauthorizedAccessException) { } catch (IOException) { }
            string own = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yanzi"); Directory.CreateDirectory(own); return own;
        }

        public static void Save(Door d)
        {
            var o = new Dictionary<string, object> { { "url", d.Url }, { "deep", d.Deep }, { "fast", d.Fast } }; if (d.Live != null) o["live"] = d.Live.Value; if (d.Blind) o["blind"] = true; File.WriteAllText(kept, json.Serialize(o), new UTF8Encoding(false));
            if (d.Key.Length > 0 && d.Key == Environment.GetEnvironmentVariable("WUYING_AI_KEY")) return; /* lent for this run only: that one is not kept */ if (d.Key.Length > 0) File.WriteAllBytes(secret, ProtectedData.Protect(Encoding.UTF8.GetBytes(d.Key), null, DataProtectionScope.CurrentUser)); else File.Delete(secret);
        }

        static bool ready;
        /// <summary>Settings for every connection. Without a proxy of their own, Windows would first search the network for one, which holds up the first question for seconds.</summary>
        public static void Net()
        {
            if (ready) return; ready = true; ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; ServicePointManager.DefaultConnectionLimit = 16; ServicePointManager.Expect100Continue = false; ServicePointManager.UseNagleAlgorithm = false;
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
                if (k == null || !(k.GetValue("ProxyEnable") is int && (int)k.GetValue("ProxyEnable") != 0) && string.IsNullOrEmpty(k.GetValue("AutoConfigURL") as string)) WebRequest.DefaultWebProxy = null;
        }

        /// <summary>What was set up so far, complete or not.</summary>
        public static Door Load()
        {
            var d = new Door(); bool set = false; if (File.Exists(kept)) try { var o = json.DeserializeObject(File.ReadAllText(kept)) as Dictionary<string, object>; if (o != null) { set = true; object x; if (o.TryGetValue("url", out x)) d.Url = Door.Tidy(x as string); if (o.TryGetValue("deep", out x) && x is string) d.Deep = ((string)x).Trim(); if (o.TryGetValue("fast", out x) && x is string) d.Fast = ((string)x).Trim(); if (o.TryGetValue("live", out x) && x is bool) d.Live = (bool)x; if (o.TryGetValue("blind", out x) && x is bool) d.Blind = (bool)x; } } catch (ArgumentException) { } catch (InvalidOperationException) { }
            string url = Environment.GetEnvironmentVariable("WUYING_AI_URL"), key = Environment.GetEnvironmentVariable("WUYING_AI_KEY"); if (!string.IsNullOrEmpty(url)) { d.Url = Door.Tidy(url); d.Live = null; d.Blind = false; } else if (!set && File.Exists(place)) d.Url = Door.Tidy(File.ReadAllText(place));
            if (!string.IsNullOrEmpty(key)) d.Key = key; else if (File.Exists(secret)) try { d.Key = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(secret), null, DataProtectionScope.CurrentUser)); } catch (CryptographicException) { d.Lost = true; } else if (!set) d.Lost = true;
            d.Fast = Environment.GetEnvironmentVariable("YANZI_FAST") ?? d.Fast; string deep = Environment.GetEnvironmentVariable("YANZI_DEEP"); if (deep != null && deep != d.Deep) { d.Deep = deep; d.Blind = false; } if (Environment.GetEnvironmentVariable("YANZI_LIVE") == "0") d.Live = false; if (Environment.GetEnvironmentVariable("YANZI_BLIND") == "1") d.Blind = true; return d;
        }

        public static Brain Brain() { var d = Load(); return d.Url.Length == 0 || d.Lost || d.Deep.Length == 0 || d.Fast.Length == 0 ? null : new Brain(d); }
    }
}
