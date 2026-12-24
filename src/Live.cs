using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Yanzi
{
    /// <summary>A standing line to a realtime model. It remembers what it was shown, so each look sends only what is new.</summary>
    sealed class Live : IDisposable
    {
        static readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 100 };
        static readonly string silence = Convert.ToBase64String(new byte[3200]);        // 0.1 s: the service takes a picture only after some sound
        readonly ClientWebSocket line = new ClientWebSocket(); readonly CancellationTokenSource end = new CancellationTokenSource(); readonly object sending = new object();
        readonly BlockingCollection<Dictionary<string, object>> inbox = new BlockingCollection<Dictionary<string, object>>();
        public Action<string, string> Trace = delegate { };
        public string Error;

        public Live(string baseUrl, string key, string model)
        {
            Access.Net(); var at = new Uri(baseUrl); line.Options.SetRequestHeader("Authorization", "Bearer " + key); line.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
            // Until .NET has once heard from this host it adds "Keep-Alive" to the request, and the gateway then never answers it. Any small question settles that.
            try { using (var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(6) }) http.GetAsync("https://" + at.Authority + "/v1/models").Wait(); } catch (AggregateException) { }
            line.ConnectAsync(new Uri("wss://" + at.Authority + "/api-ws/v1/realtime?model=" + Uri.EscapeDataString(model)), end.Token).Wait(8000); if (line.State != WebSocketState.Open) { Error = "实时接口连不上"; inbox.CompleteAdding(); return; }
            Task.Run(() => Hear());
        }

        void Hear()
        {
            var part = new byte[65536]; var all = new MemoryStream();
            try
            {
                while (line.State == WebSocketState.Open)
                {
                    var r = line.ReceiveAsync(new ArraySegment<byte>(part), end.Token).Result; if (r.MessageType == WebSocketMessageType.Close) { Error = "对方关闭了连接：" + line.CloseStatusDescription; break; }
                    all.Write(part, 0, r.Count); if (!r.EndOfMessage) continue; string s = Encoding.UTF8.GetString(all.ToArray()); all.SetLength(0);
                    var d = json.DeserializeObject(s) as Dictionary<string, object>; if (d == null) continue; Trace("<", s); inbox.Add(d);
                }
            }
            catch (AggregateException e) { if (!end.IsCancellationRequested) Error = e.GetBaseException().Message; }
            finally { inbox.CompleteAdding(); }
        }

        void Send(string type, params object[] more)
        {
            var d = new Dictionary<string, object> { { "type", type } }; for (int i = 0; i + 1 < more.Length; i += 2) d[(string)more[i]] = more[i + 1];
            var b = Encoding.UTF8.GetBytes(Brain.Unlit(json.Serialize(d))); Trace(">", type); lock (sending) line.SendAsync(new ArraySegment<byte>(b), WebSocketMessageType.Text, true, end.Token).Wait(15000);
        }

        /// <summary>Waits for one kind of message. null when it does not come.</summary>
        Dictionary<string, object> Until(string type, int ms)
        {
            long t = Clock.Ms; Dictionary<string, object> d;
            while (Clock.Ms - t < ms && inbox.TryTake(out d, (int)Math.Max(1, ms - (Clock.Ms - t)))) { string got = d["type"] as string; if (got == type) return d; if (got == "error") { Error = json.Serialize(d["error"]); return null; } }
            return null;
        }

        public bool Begin(string rules)
        {
            return Error == null && Until("session.created", 8000) != null && Tell(rules, true);
        }

        /// <summary>Words can only go in as standing instructions; the new ones replace the old.</summary>
        public bool Tell(string rules, bool first = false)
        {
            var s = new Dictionary<string, object> { { "instructions", rules } };
            if (first) { s["modalities"] = new[] { "text" }; s["turn_detection"] = null; s["temperature"] = 0.01; s["max_tokens"] = 400; }
            Send("session.update", "session", s); return Until("session.updated", 8000) != null;
        }

        /// <summary>The same without waiting for the answer: messages are handled in order, so what follows already counts on it.</summary>
        public void Post(string rules) { Send("session.update", "session", new Dictionary<string, object> { { "instructions", rules } }); }
        public bool Alive { get { return Error == null && line.State == WebSocketState.Open; } }

        public void Quiet() { Send("input_audio_buffer.append", "audio", silence); }
        public void Sound(byte[] pcm) { for (int i = 0; i < pcm.Length; i += 32000) { var b = new byte[Math.Min(32000, pcm.Length - i)]; Buffer.BlockCopy(pcm, i, b, 0, b.Length); Send("input_audio_buffer.append", "audio", Convert.ToBase64String(b)); } }
        public void Show(byte[] jpeg) { Send("input_image_buffer.append", "image", Convert.ToBase64String(jpeg)); }

        /// <summary>Answers a call the model made, which is the other way words can go in.</summary>
        public void Return(string call, string text) { Send("conversation.item.create", "item", new Dictionary<string, object> { { "type", "function_call_output" }, { "call_id", call }, { "output", text } }); }
        public void Commit() { Send("input_audio_buffer.commit"); }

        public Reply Answer(Action<string> each, CancellationToken stop)
        {
            var r = new Reply(); long t = Clock.Ms; var all = new StringBuilder(); var open = new StringBuilder(); Send("response.create"); Dictionary<string, object> d;
            try
            {
                while (true)
                {
                    int left = all.Length == 0 ? (int)(4000 - (Clock.Ms - t)) : 8000; if (Clock.Ms - t > 45000 || left <= 0 || !inbox.TryTake(out d, left, stop)) { r.Error = "没有按时回答"; break; }
                    string type = d["type"] as string;
                    if (type == "error") { r.Error = json.Serialize(d["error"]); break; }
                    if (type == "response.text.delta")
                    {
                        string bit = d["delta"] as string ?? ""; if (all.Length == 0) r.First = (int)(Clock.Ms - t); all.Append(bit); if (each == null) continue;
                        foreach (char ch in bit) { if (ch != '\n') { open.Append(ch); continue; } each(open.ToString()); open.Length = 0; }
                    }
                    if (type == "response.done")
                    {
                        object x, u; if (((Dictionary<string, object>)d["response"]).TryGetValue("usage", out x) && x is Dictionary<string, object>) { var use = (Dictionary<string, object>)x; if (use.TryGetValue("input_tokens", out u) && u is int) r.In = (int)u; if (use.TryGetValue("output_tokens", out u) && u is int) r.Out = (int)u; }
                        break;
                    }
                }
                if (each != null && open.Length > 0) each(open.ToString());
            }
            catch (OperationCanceledException) { Send("response.cancel"); }
            r.Text = all.ToString(); r.Total = (int)(Clock.Ms - t); if (r.Error == null && Error != null) r.Error = Error; return r;
        }

        public void Dispose()
        {
            end.Cancel(); line.Abort(); line.Dispose();
        }
    }
}
