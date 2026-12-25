# stall.ps1 : an answer that stops in the middle, played by a small server on this computer. Without a model, the screen or the internet. Prints ok or WRONG for each.
param([int]$Port = 8932)
$OutputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false); $y = Split-Path -Parent $PSScriptRoot; $script:bad = 0
Add-Type -TypeDefinition @'
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Net; using System.Net.Sockets; using System.Reflection; using System.Text; using System.Text.RegularExpressions; using System.Threading;
public static class Stall {
  static TcpListener l; static readonly Dictionary<string,int> asked = new Dictionary<string,int>(); public static List<string> Lines = new List<string>(); public static string Text, Error; public static int Total, First;
  public static int Asked(string m) { lock (asked) { int n; return asked.TryGetValue(m, out n) ? n : 0; } }
  public static void Start(int port) { l = new TcpListener(IPAddress.Loopback, port); l.Start(); new Thread(() => { while (true) { TcpClient c; try { c = l.AcceptTcpClient(); } catch { return; } new Thread(() => { try { Serve(c); } catch (Exception) { } }) { IsBackground = true }.Start(); } }) { IsBackground = true }.Start(); }
  public static void Stop() { l.Stop(); }
  static string Line(Stream s) { var b = new StringBuilder(); int c; while ((c = s.ReadByte()) >= 0 && c != '\n') if (c != '\r') b.Append((char)c); return c < 0 && b.Length == 0 ? null : b.ToString(); }
  static void Serve(TcpClient c) {
    using (c) using (var s = c.GetStream()) while (true) {
      string first = Line(s); if (first == null) return; int len = 0; string h; while (!string.IsNullOrEmpty(h = Line(s))) if (h.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) len = int.Parse(h.Substring(15).Trim());
      var body = new byte[len]; for (int n = 0; n < len;) { int r = s.Read(body, n, len - n); if (r <= 0) return; n += r; } string q = Encoding.UTF8.GetString(body); string mode = Regex.Match(q, "mode=(\\w+)").Groups[1].Value; int turn; lock (asked) { asked.TryGetValue(mode, out turn); asked[mode] = ++turn; }
      Answer(s, mode, turn);
    }
  }
  static void Answer(Stream s, string mode, int turn) {
    string full = "open one\ntype two\nsave three\nclick four\ndone"; if (turn > 1 && (mode == "other" || mode == "whole")) full = "open 1\ntype 2\nsave 3"; int stop = turn == 1 && mode != "fine" ? 24 : -1, wait = mode == "hang" || mode == "whole" ? 60000 : mode == "other" ? 5000 : 9000;
    var h = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nTransfer-Encoding: chunked\r\n\r\n"); s.Write(h, 0, h.Length); Action<string> put = x => { var b = Encoding.UTF8.GetBytes(x); var a = Encoding.ASCII.GetBytes(b.Length.ToString("x") + "\r\n"); s.Write(a, 0, a.Length); s.Write(b, 0, b.Length); s.Write(new byte[] { 13, 10 }, 0, 2); s.Flush(); };
    Thread.Sleep(200); for (int i = 0; i < full.Length; i++) { if (i == stop) Thread.Sleep(wait); put("data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":\"" + (full[i] == '\n' ? "\\n" : full[i].ToString()) + "\"},\"finish_reason\":null}]}\n\n"); Thread.Sleep(8); }
    put("data: {\"choices\":[{\"index\":0,\"delta\":{},\"finish_reason\":\"stop\"}]}\n\ndata: [DONE]\n\n"); var e = Encoding.ASCII.GetBytes("0\r\n\r\n"); s.Write(e, 0, e.Length); s.Flush();
  }
  public static void Ask(object brain, string mode, bool lines) {
    lock (Lines) Lines.Clear(); var t = brain.GetType(); var any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic; var turn = t.GetMethods(any).First(m => m.Name == "Turn"); object msg = turn.Invoke(null, turn.GetParameters()[1].ParameterType == typeof(object[]) ? new object[] { "user", new object[] { "mode=" + mode } } : new object[] { "user", "mode=" + mode });
    var ask = t.GetMethods(any).First(m => m.Name == "Ask"); var p = ask.GetParameters(); var a = p.Select(x => x.HasDefaultValue ? x.DefaultValue : null).ToArray(); a[0] = "big"; var arr = Array.CreateInstance(p[1].ParameterType.GetElementType(), 1); arr.SetValue(msg, 0); a[1] = arr; a[2] = 400; a[3] = lines ? (Action<string>)(l1 => { lock (Lines) Lines.Add(l1); }) : null; a[4] = CancellationToken.None;
    object r = ask.Invoke(brain, a); var rt = r.GetType(); Text = (string)rt.GetField("Text").GetValue(r); Error = (string)rt.GetField("Error").GetValue(r); Total = (int)rt.GetField("Total").GetValue(r); First = (int)rt.GetField("First").GetValue(r);
  }
}
'@
[Stall]::Start($Port); $env:WUYING_AI_KEY = 'stand-in'; $env:WUYING_AI_URL = "http://127.0.0.1:$Port/v1"; $env:YANZI_DEEP = 'big'; $env:YANZI_FAST = 'quick'
$as = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$y\yanzi.exe")); $any = [Reflection.BindingFlags]'Static,Public,NonPublic,Instance'
$brain = ($as.GetType('Yanzi.Access').GetMethods($any) | Where-Object { $_.Name -eq 'Brain' -and $_.GetParameters().Count -eq 0 } | Select-Object -First 1).Invoke($null, @())
$same = 'open one|type two|save three|click four|done'; function Now($mode, $lines, $want, $from, $to, $asked) {
  [Stall]::Ask($brain, $mode, $lines); $l = [Stall]::Lines -join '|'; $x = [Stall]::Text -replace "`n", '|'; $t = [Stall]::Total; $n = [Stall]::Asked($mode)
  $ok = $x -eq $want -and (-not $lines -or $l -eq $want) -and $t -ge $from -and $t -le $to -and $n -eq $asked; if (-not $ok) { $script:bad++ }; "{0} {1,-6} lines {2,-5} {3,5} ms, asked {4}  {5}{6}" -f $(if ($ok) { 'ok   ' } else { 'WRONG' }), $mode, $lines, $t, $n, $(if ($ok) { '' } else { "text=$x lines=$l" }), $(if ([Stall]::Error) { " error $([Stall]::Error)" } else { '' })
}
Now 'fine' $true $same 300 2500 1
Now 'slow' $true $same 1500 4500 2
Now 'hang' $true $same 1500 4500 2
Now 'other' $true $same 5000 8000 3
Now 'whole' $false 'open 1|type 2|save 3' 1500 4500 2
[Stall]::Stop(); if ($script:bad) { "$($script:bad) WRONG" } else { 'stall all well' }
