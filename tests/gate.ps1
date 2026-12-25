# gate.ps1 [names] : gateways that call themselves OpenAI compatible and differ in the small print, played by a small server on this computer. Without a model, without the screen, without the internet.
param([string]$Only = '', [int]$Port = 8931)
$OutputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false); $y = Split-Path -Parent $PSScriptRoot
Add-Type -ReferencedAssemblies System.Web.Extensions -TypeDefinition @'
using System; using System.Collections.Generic; using System.IO; using System.Net; using System.Net.Sockets; using System.Text; using System.Text.RegularExpressions; using System.Threading;
public static class Gate {
  static readonly List<TcpListener> open = new List<TcpListener>(); public static Dictionary<string,int> Asked = new Dictionary<string,int>(); public static List<string> Bodies = new List<string>();
  public static void Start(int port) { var l = new TcpListener(IPAddress.Loopback, port); l.Start(); open.Add(l); new Thread(() => { while (true) { TcpClient c; try { c = l.AcceptTcpClient(); } catch { return; } ThreadPool.QueueUserWorkItem(x => { try { Serve((TcpClient)x); } catch { } }, c); } }) { IsBackground = true }.Start(); }
  public static void Stop() { foreach (var l in open) l.Stop(); open.Clear(); }
  static string Line(Stream s) { var b = new StringBuilder(); int c; while ((c = s.ReadByte()) >= 0 && c != '\n') if (c != '\r') b.Append((char)c); return c < 0 && b.Length == 0 ? null : b.ToString(); }
  static void Serve(TcpClient c) {
    using (c) using (var s = c.GetStream()) while (true) {
      string first = Line(s); if (first == null) return; int len = 0; string auth = ""; string h; while (!string.IsNullOrEmpty(h = Line(s))) { if (h.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) len = int.Parse(h.Substring(15).Trim()); if (h.StartsWith("Authorization:", StringComparison.OrdinalIgnoreCase)) auth = h.Substring(14).Trim(); }
      var body = new byte[len]; for (int n = 0; n < len;) { int r = s.Read(body, n, len - n); if (r <= 0) return; n += r; } string q = Encoding.UTF8.GetString(body); var p = Regex.Match(first, @"^(\w+) /(\w+)(\S*) "); string mode = p.Groups[2].Value, path = p.Groups[3].Value; int turn; lock (Asked) { Asked.TryGetValue(mode, out turn); Asked[mode] = ++turn; Bodies.Add(mode + " " + Regex.Replace(q, "\"data:image[^\"]*\"", "\"(picture)\"")); }
      Answer(s, mode, path, q, auth, turn);
    }
  }
  static void Send(Stream s, int code, string type, string text, string more) { var b = Encoding.UTF8.GetBytes(text); var h = Encoding.ASCII.GetBytes("HTTP/1.1 " + code + " X\r\nContent-Type: " + type + "\r\nContent-Length: " + b.Length + "\r\n" + more + "\r\n"); s.Write(h, 0, h.Length); s.Write(b, 0, b.Length); s.Flush(); }
  static void No(Stream s, int code, string why) { Send(s, code, "application/json", "{\"error\":{\"message\":\"" + why + "\",\"type\":\"invalid_request_error\"}}", ""); }
  static void Stream(Stream s, string thinks, string says, bool cut, bool full = false) {
    var h = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nTransfer-Encoding: chunked\r\n\r\n"); s.Write(h, 0, h.Length); Action<string> put = x => { var b = Encoding.UTF8.GetBytes(x); var n = Encoding.ASCII.GetBytes(b.Length.ToString("x") + "\r\n"); s.Write(n, 0, n.Length); s.Write(b, 0, b.Length); s.Write(new byte[] { 13, 10 }, 0, 2); s.Flush(); };
    put(": hello\n\n"); foreach (char ch in thinks) put("data: {\"choices\":[{\"index\":0,\"delta\":{\"reasoning_content\":\"" + ch + "\"},\"finish_reason\":null}]}\n\n"); if (!cut) foreach (char ch in says) put("data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":\"" + (ch == '\n' ? "\\n" : ch.ToString()) + "\"},\"finish_reason\":null}]}\n\n");
    put("data: {\"choices\":[{\"index\":0,\"delta\":{},\"finish_reason\":\"" + (cut || full ? "length" : "stop") + "\"}]}\n\ndata: {\"choices\":[],\"usage\":{\"prompt_tokens\":5,\"completion_tokens\":2}}\n\ndata: [DONE]\n\n"); var e = Encoding.ASCII.GetBytes("0\r\n\r\n"); s.Write(e, 0, e.Length); s.Flush();
  }
  static void Answer(Stream s, string mode, string path, string q, string auth, int turn) {
    if (path.EndsWith("/models")) { Send(s, 200, "application/json", "{\"data\":[{\"id\":\"big\"},{\"id\":\"quick\"}]}", ""); return; }
    if (mode == "nov1" && !path.StartsWith("/v1/")) { No(s, 404, "no such route"); return; } if (mode == "key" && auth != "Bearer stand-in") { No(s, 401, "wrong key"); return; } if (mode == "open" && auth.Length > 0) { No(s, 401, "no key wanted"); return; }
    if (mode == "html") { Send(s, 200, "text/html", "<html><body>Welcome to nginx</body></html>", ""); return; } if (mode == "gone" ) { No(s, 404, "The model `big` does not exist"); return; } if (mode == "broken") { No(s, 500, "oops"); return; }
    bool pic = q.Contains("\"image_url\""); string says = pic ? "4827" : "好"; int most = 0; var m = Regex.Match(q, "\"max_(?:completion_)?tokens\":(\\d+)"); if (m.Success) most = int.Parse(m.Groups[1].Value);
    if ((mode == "strict" || mode == "newer") && q.Contains("\"enable_thinking\"")) { No(s, 400, "Unrecognized request argument supplied: enable_thinking"); return; } if (mode == "newer" && q.Contains("\"max_tokens\"")) { No(s, 400, "Unsupported parameter: 'max_tokens' is not supported with this model. Use 'max_completion_tokens' instead."); return; } if (mode == "newer" && q.Contains("\"temperature\"")) { No(s, 400, "Unsupported value: 'temperature' does not support 0 with this model."); return; }
    if (mode == "vague" && (q.Contains("\"enable_thinking\"") || q.Contains("\"stream_options\""))) { No(s, 400, "bad request"); return; } if (mode == "blind" && pic && q.Contains("\"big\"")) { No(s, 400, "Failed to deserialize the JSON body: unknown variant `image_url`, expected `text`"); return; } if (mode == "drops" && pic && q.Contains("\"big\"")) { Stream(s, "", "我没有收到图片", false); return; } if (mode == "nosee" && pic) { No(s, 400, "This model does not support image input"); return; }
    if (mode == "busy" && turn % 3 == 1) { Send(s, 429, "application/json", "{\"error\":{\"message\":\"rate limit\"}}", "Retry-After: 1\r\n"); return; } if (mode == "shaky" && turn % 2 == 1) { No(s, 502, "bad gateway"); return; } if (mode == "slow") Thread.Sleep(5500);
    if (mode == "whole") { Send(s, 200, "application/json", "{\"choices\":[{\"index\":0,\"message\":{\"role\":\"assistant\",\"content\":\"" + says + "\"},\"finish_reason\":\"stop\"}]}", ""); return; } if (mode == "think") { Stream(s, "想一想再想一想", says, most < 2000); return; } if (mode == "tags") { Stream(s, "", "<think>\n让我看看\n</think>\n\n" + says, false); return; } if (mode == "wrong" && pic) { Stream(s, "", "我看不到图片", false); return; }
    if (mode == "long") { int so = Regex.Matches(q, "\"role\":\"assistant\"").Count; if (so == 0) Stream(s, "", "text {稿}\n# 报告\n第一段写在这里。\n第二段写到一", false, true); else if (turn == 2) Stream(s, "", "第一段写在这里。\n第二段写到一半也不丢。\n第三", false, true); else Stream(s, "", "第三段。\nend\nsave {稿} -> D:/x.txt", false); return; } if (mode == "same") { Stream(s, "", string.Concat(System.Linq.Enumerable.Repeat("一样的一行\n", 30)) + "一样", false, true); return; }
    Stream(s, "", says, false);
  }
}
'@
if ((Test-Path "$y\settings.json") -or (Test-Path "$y\key.bin")) { 'WRONG  this folder holds somebody''s settings, and one of the tests writes its own there. Try a copy of the folder without settings.json and key.bin.'; exit 1 }
[Gate]::Start($Port); $env:YANZI_NUMBER = '4827'; $env:YANZI_DEEP = 'big'; $env:YANZI_FAST = 'quick'; $bad = 0
$want = [ordered]@{ plain = '^可以用了。大模型 \S+ 秒，快模型 \S+ 秒$'; strict = '^可以用了'; newer = '^可以用了'; vague = '^可以用了'; whole = '^可以用了'; think = '^可以用了'; tags = '^可以用了'; key = '^可以用了'; open = '^可以用了'; busy = '^可以用了'; shaky = '^可以用了'; blind = '^可以用了.*大模型看不了图'; drops = '^可以用了.*大模型看不了图'; nov1 = '^可以用了'; nosee = '看不了图片'; wrong = '没有看出图里的数字'; html = '回的不是模型的回答.*nginx'; gone = '没有找到「big」'; broken = '「big」没有答'; badkey = '密钥不对'; dead = '连不上 127\.0\.0\.1'; none = '还没有设置网关'; slow = '^可以用了' }
foreach ($k in $want.Keys) {
  if ($Only -and $Only.Split(',') -notcontains $k) { continue }
  $env:WUYING_AI_KEY = if ($k -eq 'badkey') { 'sk-other' } elseif ($k -eq 'open') { '' } else { 'stand-in' }; $env:WUYING_AI_URL = switch ($k) { 'badkey' { "http://127.0.0.1:$Port/key/v1" } 'dead' { 'http://127.0.0.1:9/v1' } 'none' { 'https://' } 'nov1' { "http://127.0.0.1:$Port/nov1/chat/completions" } default { "127.0.0.1:$Port/$k/v1/" } }
  if ($k -eq 'open') { '{"url":"http://127.0.0.1:' + $Port + '/open/v1","deep":"big","fast":"quick"}' | Set-Content "$y\settings.json" -Encoding UTF8; Remove-Item env:WUYING_AI_KEY, env:WUYING_AI_URL -ErrorAction SilentlyContinue }
  $t = [Diagnostics.Stopwatch]::StartNew(); $r = (& "$y\yanzi.exe" check | Out-String).Trim(); $n = 0; $m = switch ($k) { 'badkey' { 'key' } default { $k } }; [void][Gate]::Asked.TryGetValue($m, [ref]$n); $ok = $r -match $want[$k]; if ($ok -and $r -match '^可以用了') { $w = 0; foreach ($c in $r.ToCharArray()) { $w += $(if ([int]$c -gt 0x2e80) { 1 } else { 0.55 }) }; if ($w -gt 30) { $ok = $false; $r += ' (cut off beside the bird)' } }; if (-not $ok) { $bad++ }; if ($k -eq 'open') { Remove-Item "$y\settings.json" }
  "{0} {1,-7} {2,5} ms  asked {3,2}  {4}" -f $(if ($ok) { 'ok   ' } else { 'WRONG' }), $k, $t.ElapsedMilliseconds, $n, $r
}
# an answer that runs into its limit in the middle of a sentence is gone on with from the last whole line; one that only repeats itself is not
if (-not $Only -or $Only.Split(',') -contains 'long') {
  $as = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$y\yanzi.exe")); $any = [Reflection.BindingFlags]'Static,Public,NonPublic,Instance'; $pilot = $as.GetType('Yanzi.Pilot'); $talk = $pilot.GetNestedType('Talk', $any); $runs = Join-Path $env:TEMP "yanzi-gate-$PID"
  foreach ($k in 'long', 'same') {
    $door = [Activator]::CreateInstance($as.GetType('Yanzi.Door'), $true); foreach ($f in @(@('Url', "http://127.0.0.1:$Port/$k/v1"), @('Key', 'stand-in'), @('Deep', 'big'), @('Fast', 'quick'))) { $door.GetType().GetField($f[0], $any).SetValue($door, $f[1]) }
    $p = [Runtime.Serialization.FormatterServices]::GetUninitializedObject($pilot); $pilot.GetField('brain', $any).SetValue($p, [Activator]::CreateInstance($as.GetType('Yanzi.Brain'), $any, $null, [object[]]@($door), $null)); $log = [Activator]::CreateInstance($as.GetType('Yanzi.Log'), $any, $null, [object[]]@($runs.PSObject.BaseObject, $false), $null); $pilot.GetField('log', $any).SetValue($p, $log)
    $t = [Activator]::CreateInstance($talk, $true); $talk.GetField('Mine', $any).SetValue($t, $true); $talk.GetField('Cut', $any).SetValue($t, [Threading.CancellationTokenSource]::new()); $whole = $talk.GetField('Whole', $any).GetValue($t); $add = [Delegate]::CreateDelegate([Action[string]], $whole, 'Add')
    $turn = $as.GetType('Yanzi.Brain').GetMethod('Turn', $any); $ask = [object[]]@($turn.Invoke($null, [object[]]@('system', 'x')), $turn.Invoke($null, [object[]]@('user', 'y'))); [void]$pilot.GetMethod('Write9', $any).Invoke($p, [object[]]@($t, $ask, $add, $talk.GetField('Cut', $any).GetValue($t).Token)); $log.Dispose(); $r = $whole -join '|'; $n = [Gate]::Asked[$k]; $full = $talk.GetField('Reply', $any).GetValue($t); $full = $full.GetType().GetField('Full', $any).GetValue($full)
    $ok = if ($k -eq 'long') { $r -eq 'text {稿}|# 报告|第一段写在这里。|第二段写到一半也不丢。|第三段。|end|save {稿} -> D:/x.txt' -and $n -eq 3 -and -not $full } else { $n -eq 1 -and $full -and $whole.Count -eq 31 }; if (-not $ok) { $bad++ }; "{0} {1,-7} asked {2,2}  {3}" -f $(if ($ok) { 'ok   ' } else { 'WRONG' }), $k, $n, $(if ($ok) { "$($whole.Count) lines" } else { $r })
  }
  Remove-Item $runs -Recurse -Force -ErrorAction SilentlyContinue
}
[Gate]::Stop(); Remove-Item env:YANZI_NUMBER, env:YANZI_DEEP, env:YANZI_FAST, env:WUYING_AI_KEY, env:WUYING_AI_URL -ErrorAction SilentlyContinue; if ($bad) { "$bad WRONG" } else { 'gate all well' }
