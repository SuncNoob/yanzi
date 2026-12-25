using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Windows.Foundation;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace Yanzi
{
    /// <summary>
    /// Sound and films turned into another kind, made smaller or cut, by what Windows itself brings for it: nobody has to hand a recording to a web page for that, and nothing leaves this machine.
    /// </summary>
    static class Film
    {
        public static readonly Regex Kinds = new Regex(@"\.(?:mp3|m4a|aac|wav|wma|flac|ogg|amr|mp4|m4v|mov|avi|wmv|mkv|webm|3gp|ts|mts|mpe?g)$", RegexOptions.IgnoreCase), Sounds = new Regex(@"\.(?:mp3|m4a|aac|wav|wma|flac)$", RegexOptions.IgnoreCase);

        /// <summary>These parts of Windows answer on the thread that asked when it has windows of its own, and would wait for each other. So they are always asked from a thread without any.</summary>
        static T Apart<T>(Func<T> f) { return Thread.CurrentThread.GetApartmentState() == ApartmentState.MTA ? f() : System.Threading.Tasks.Task.Run(f).GetAwaiter().GetResult(); }
        static T Wait<T>(IAsyncOperation<T> o) { long till = Clock.Ms + 60000; while (o.Status == AsyncStatus.Started) { if (Clock.Ms > till) { o.Cancel(); throw new TimeoutException("一分钟了还没有反应"); } Thread.Sleep(4); } if (o.Status == AsyncStatus.Error) throw o.ErrorCode; if (o.Status == AsyncStatus.Canceled) throw new OperationCanceledException(); return o.GetResults(); }

        /// <summary>How long it runs, how large its picture is, and whether it lies on its side.</summary>
        sealed class Facts { public double Seconds; public int Wide, High; public bool Turned; }
        static Facts Of(StorageFile f)
        {
            var v = Wait(f.Properties.GetVideoPropertiesAsync()); var o = new Facts { Seconds = v.Duration.TotalSeconds, Wide = (int)v.Width, High = (int)v.Height, Turned = v.Orientation == global::Windows.Storage.FileProperties.VideoOrientation.Rotate90 || v.Orientation == global::Windows.Storage.FileProperties.VideoOrientation.Rotate270 }; if (o.Seconds <= 0) o.Seconds = Wait(f.Properties.GetMusicPropertiesAsync()).Duration.TotalSeconds; return o;
        }
        public static string Long(double s) { int n = (int)Math.Round(s); return n < 60 ? (s < 10 ? Math.Round(s, 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : n.ToString()) + " 秒" : n < 3600 ? n / 60 + " 分" + (n % 60 > 0 ? " " + n % 60 + " 秒" : "钟") : n / 3600 + " 小时 " + n % 3600 / 60 + " 分"; }

        /// <summary>What can be said about it without playing it. Null when this Windows cannot tell.</summary>
        public static string About(string path) { try { return Apart(() => Told(path)); } catch (Exception e) { if (!Known(e)) throw; return null; } }
        static string Told(string path) { var f = Of(Wait(StorageFile.GetFileFromPathAsync(path))); return f.Seconds <= 0 ? null : "长 " + Long(f.Seconds) + (f.High > 0 ? "，画面 " + (f.Turned ? f.High + "×" + f.Wide : f.Wide + "×" + f.High) : "，只有声音"); }
        static bool Known(Exception e) { return e is COMException || e is TimeoutException || e is TypeLoadException || e is FileNotFoundException || e is FileLoadException || e is UnauthorizedAccessException || e is InvalidOperationException || e is ArgumentException || e is NotImplementedException || e is InvalidCastException || e.GetType() == typeof(Exception); }

        const string clock = @"(?:(?:\d{1,2}:)?\d{1,3}:\d{2}(?:\.\d+)?|\d+\s*(?:小时|时)(?:\s*\d+\s*分钟?)?(?:\s*\d+\s*秒)?|\d+\s*分钟?(?:\s*\d+\s*秒)?|\d+(?:\.\d+)?\s*秒?)";
        static readonly Regex part = new Regex(@"(?:从\s*)?(?<a>" + clock + @"|开头|头)\s*(?:开始)?\s*(?:到|至|-|~|—|–)\s*(?<b>" + clock + @"|结尾|最后|末尾|完)"), first = new Regex(@"前\s*(?<n>" + clock + ")"), last = new Regex(@"(?:最后|末尾|后)\s*(?<n>" + clock + ")"), after = new Regex(@"从\s*(?<a>" + clock + ")"), size = new Regex(@"(?<n>\d+(?:\.\d+)?)\s*(?<u>[KMGkmg])[Bb]?(?![A-Za-z])"), lines = new Regex(@"(?<n>\d{3,4})\s*[pP](?![A-Za-z])");
        static readonly Regex mute = new Regex(@"(?:去掉|去除|删掉|关掉|不要|不带|没有)\s*(?:原来的|里面的|视频的)?\s*(?:声音|音频|原声|音轨)|静音|无声|消音"), idle = new Regex(@"小于|不超过|不大于|最多|以内|以下|之内|左右|大约|压缩?到?小?|缩小?到?|剪[掉切成]?|截取?|裁掉|去掉|去除|删掉|不要|只要|只留|保留|留下|声音|音频|视频|画面|清晰度|分辨率|高清|大小|体积|文件|格式|转[成换为]?|换[成]?|每个|都|全部|整[个段]|这?一?[段份点些]|部分|开头|结尾|开始|结束|最后|末尾|从|到|至|前|后|和|再|并|成|为|的|了|用|[,，、。;；:：~\-—–\s]");
        /// <summary>What was asked for a recording or a film that nothing here can do, in its own words. null when all of it is understood.</summary>
        public static string Odd(string how)
        {
            string left = Regex.Replace(how ?? "", @"\.?(?:mp3|m4a|aac|wav|wma|flac|ogg|amr|mp4|m4v|mov|avi|wmv|mkv|webm)(?![A-Za-z0-9])", " ", RegexOptions.IgnoreCase); foreach (var r in new[] { mute, part, size, lines, last, first, after, new Regex(clock) }) left = r.Replace(left, " "); left = Regex.Replace(idle.Replace(left, " "), @"\s+", " ").Trim(); return left.Length == 0 ? null : left;
        }
        static double Seconds(string s)
        {
            s = s.Trim(); var c = System.Globalization.CultureInfo.InvariantCulture; if (s.IndexOf(':') >= 0) return s.Split(':').Aggregate(0.0, (n, x) => n * 60 + double.Parse(x, c)); var m = Regex.Match(s, @"^(?:(\d+)\s*(?:小时|时))?\s*(?:(\d+)\s*分钟?)?\s*(?:(\d+(?:\.\d+)?)\s*秒?)?$"); return m.Success ? (m.Groups[1].Success ? 3600 * double.Parse(m.Groups[1].Value, c) : 0) + (m.Groups[2].Success ? 60 * double.Parse(m.Groups[2].Value, c) : 0) + (m.Groups[3].Success ? double.Parse(m.Groups[3].Value, c) : 0) : 0;
        }
        /// <summary>Which part of it is wanted, in seconds. All of it when nothing is said.</summary>
        public static double[] Part(string how, double all)
        {
            how = Regex.Replace(size.Replace(lines.Replace(how ?? "", " "), " "), @"小于|不超过|以内", " "); Match m; if ((m = part.Match(how)).Success) { double a = Regex.IsMatch(m.Groups["a"].Value, "头") ? 0 : Seconds(m.Groups["a"].Value), b = Regex.IsMatch(m.Groups["b"].Value, "[结最末完]") ? all : Seconds(m.Groups["b"].Value); return new[] { a, Math.Min(b, all) }; }
            bool off = Regex.IsMatch(how, "去掉|剪掉|删掉|不要|去除"); if (off && (m = last.Match(how)).Success) return new[] { 0, Math.Max(0, all - Seconds(m.Groups["n"].Value)) }; if (off && (m = first.Match(how)).Success) return new[] { Math.Min(all, Seconds(m.Groups["n"].Value)), all }; if ((m = last.Match(how)).Success) return new[] { Math.Max(0, all - Seconds(m.Groups["n"].Value)), all }; if ((m = first.Match(how)).Success) return new[] { 0, Math.Min(all, Seconds(m.Groups["n"].Value)) }; if ((m = after.Match(how)).Success) return new[] { Seconds(m.Groups["a"].Value), all }; return new[] { 0, all };
        }

        /// <summary>One file into another. how: 从 0:30 到 1:20, 小于 20MB, 720p. Says what has come out.</summary>
        public static string Turn(string from, string to, string how, Action<string> say, CancellationToken stop)
        {
            try { return Apart(() => Turned(from, to, how, say, stop, false)); }
            catch (Miss) { Drop(to); throw; } catch (OperationCanceledException) { Drop(to); throw; }
            catch (Exception e) { if (!Known(e)) throw; Drop(to); throw new Miss("Windows 自带的转换没有做成" + (e is TypeLoadException || e is FileNotFoundException ? "：这台电脑没有装音视频组件" : "（" + Yanzi.Scene.Cut(e.Message.Trim(), 80) + "）") + "。换一种格式试试，还不行就要装别的软件，先问他"); }
        }
        static void Drop(string f) { try { if (File.Exists(f)) File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

        static string Turned(string from, string to, string how, Action<string> say, CancellationToken stop, bool plain)
        {
            var src = Wait(StorageFile.GetFileFromPathAsync(from)); var f = Of(src); string end = Path.GetExtension(to).ToLowerInvariant(); bool sound = Sounds.IsMatch(to); var cut = Part(how, f.Seconds); double runs = cut[1] - cut[0]; if (f.Seconds > 0 && runs <= 0.05) throw new Miss("它一共只有 " + Long(f.Seconds) + "，剪不出那一段"); if (!sound && f.High == 0) throw new Miss("「" + Path.GetFileName(from) + "」只有声音，没有画面，存成 .mp3 或 .m4a");
            var s = size.Match(how ?? ""); double most = s.Success ? double.Parse(s.Groups["n"].Value, System.Globalization.CultureInfo.InvariantCulture) * (char.ToUpperInvariant(s.Groups["u"].Value[0]) == 'K' ? 1024 : char.ToUpperInvariant(s.Groups["u"].Value[0]) == 'M' ? 1048576 : 1073741824) : 0, tight = 0.95; var l = lines.Match(how ?? ""); int high = l.Success ? int.Parse(l.Groups["n"].Value) : 0; string told = "";
            for (int tries = 0; ; tries++)
            {
                MediaEncodingProfile p; if (plain) { p = MediaEncodingProfile.CreateWav(AudioEncodingQuality.Medium); p.Audio = AudioEncodingProperties.CreatePcm(16000, 1, 16); }
                else if (sound)
                {
                    p = end == ".mp3" ? MediaEncodingProfile.CreateMp3(AudioEncodingQuality.High) : end == ".wav" ? MediaEncodingProfile.CreateWav(AudioEncodingQuality.High) : end == ".wma" ? MediaEncodingProfile.CreateWma(AudioEncodingQuality.High) : end == ".flac" ? MediaEncodingProfile.CreateFlac(AudioEncodingQuality.High) : MediaEncodingProfile.CreateM4a(AudioEncodingQuality.High);
                    if (most > 0 && runs > 0 && (end == ".mp3" || end == ".m4a" || end == ".aac")) { double can = most * 8 * tight / runs; uint rate = new uint[] { 320000, 256000, 192000, 160000, 128000, 96000, 64000, 48000, 32000 }.FirstOrDefault(x => x <= can); if (rate == 0) throw new Miss(Long(runs) + "的声音压不到这么小，最少也要 " + Stuff.Told((long)(runs * 32000 / 8)) + "。剪短一点，或者放宽一点"); if (end != ".mp3") rate = rate >= 192000 ? 192000u : rate >= 160000 ? 160000u : rate >= 128000 ? 128000u : 96000u; if (rate < p.Audio.Bitrate) p.Audio.Bitrate = rate; if (rate < 96000 && end == ".mp3") p.Audio.ChannelCount = 1; }
                }
                else
                {
                    p = end == ".wmv" ? MediaEncodingProfile.CreateWmv(VideoEncodingQuality.HD720p) : end == ".avi" ? MediaEncodingProfile.CreateAvi(VideoEncodingQuality.HD720p) : MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD720p); var was = Wait(MediaEncodingProfile.CreateFromFileAsync(src)); double pace = was.Video != null && was.Video.FrameRate.Denominator > 0 ? (double)was.Video.FrameRate.Numerator / was.Video.FrameRate.Denominator : 30; if (pace < 1 || pace > 121) pace = 30; if (pace > 31 && most > 0) pace = 30; int w = f.Turned ? f.High : f.Wide, h = f.Turned ? f.Wide : f.High; double fine = was.Video != null && was.Video.Bitrate > 0 ? was.Video.Bitrate : 8e6, speech = was.Audio == null ? 0 : 128000;
                    Func<int, int[]> to2 = small => { double k = Math.Min(1, small / (double)Math.Min(w, h)); return new[] { (int)Math.Round(w * k / 2) * 2, (int)Math.Round(h * k / 2) * 2 }; }; var now = to2(high > 0 ? high : Math.Min(w, h)); double rate = Math.Min(fine, now[0] * now[1] * pace * 0.11);
                    if (most > 0 && runs > 0) { double can = most * 8 * tight / runs; if (can < 500000 && speech > 0) speech = 96000; can -= speech; if (can < 90000) throw new Miss(Long(runs) + "的视频压到这么小就看不清了。剪短一点，或者放宽到 " + Stuff.Told((long)((250000 + speech) * runs / 8)) + " 左右"); foreach (int small in new[] { 1080, 720, 540, 480, 360, 270 }) { if (can >= now[0] * now[1] * pace * 0.035) break; if (small < Math.Min(now[0], now[1])) now = to2(small); } rate = Math.Min(rate, can); }
                    p.Video.Width = (uint)now[0]; p.Video.Height = (uint)now[1]; p.Video.Bitrate = (uint)rate; p.Video.FrameRate.Numerator = (uint)Math.Round(pace * 1000); p.Video.FrameRate.Denominator = 1000; if (speech > 0) p.Audio.Bitrate = (uint)speech; told = "，" + now[0] + "×" + now[1]; if (mute.IsMatch(how ?? "")) { p.Audio = null; told += "，没有声音"; }
                }
                var into = Wait(StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(to))); var dst = Wait(into.CreateFileAsync(Path.GetFileName(to), CreationCollisionOption.ReplaceExisting)); var t = new MediaTranscoder { VideoProcessingAlgorithm = MediaVideoProcessingAlgorithm.MrfCrf444 }; if (cut[0] > 0) t.TrimStartTime = TimeSpan.FromSeconds(cut[0]); if (cut[1] < f.Seconds) t.TrimStopTime = TimeSpan.FromSeconds(cut[1]);
                var ready = Wait(t.PrepareFileTranscodeAsync(src, dst, p)); if (!ready.CanTranscode) throw new Miss(ready.FailureReason == TranscodeFailureReason.CodecNotFound ? "这台电脑的 Windows 没有这种格式的编码，转不了" + (sound ? "，换成 .mp3 或 .m4a" : "，换成 .mp4") : "这个文件 Windows 读不了，可能坏了，或者是少见的格式");
                var go = ready.TranscodeAsync(); double done = 0; go.Progress = (a, v) => done = v; for (long at = Clock.Ms, tell = at; go.Status == AsyncStatus.Started; Thread.Sleep(5)) { if (stop.IsCancellationRequested) { go.Cancel(); throw new OperationCanceledException(); } if (Clock.Ms - tell > 900) { tell = Clock.Ms; if (say != null) say("转到 " + (int)done + "%"); } } if (go.Status == AsyncStatus.Error) throw go.ErrorCode;
                long got = new FileInfo(to).Length; if (got == 0) throw new Miss("转出来是空的，这个文件可能坏了"); if (plain) return ""; if (most > 0 && got > most && tries < 3) { tight *= most / got * 0.96; continue; }
                return to + "，" + Long(runs > 0 ? runs : Of(Wait(StorageFile.GetFileFromPathAsync(to))).Seconds) + told + "，" + Stuff.Told(got) + "（原来 " + Stuff.Told(new FileInfo(from).Length) + "）" + (most > 0 && got > most ? "，没能压到他要的大小" : "") + "。是在这台电脑上转的，没有传出去";
            }
        }

        /// <summary>Several recordings, or several films, one after the other in one file.</summary>
        public static string Join(List<string> from, string to, Action<string> say, CancellationToken stop) { return Apart(() => Joined(from, to, say, stop)); }
        static string Joined(List<string> from, string to, Action<string> say, CancellationToken stop)
        {
            try
            {
                if (Sounds.IsMatch(to))
                {
                    var tmp = new List<string>(); string all = Path.Combine(Path.GetTempPath(), "yanzi-" + Guid.NewGuid().ToString("N") + ".wav"); tmp.Add(all); try
                    {
                        using (var o = new FileStream(all, FileMode.Create, FileAccess.ReadWrite)) { var w = new BinaryWriter(o); Head(w, 44100, 2, 0); long n = 0; foreach (var f in from) { string one = Path.Combine(Path.GetTempPath(), "yanzi-" + Guid.NewGuid().ToString("N") + ".wav"); tmp.Add(one); if (say != null) say("接上 " + Path.GetFileName(f)); var p = MediaEncodingProfile.CreateWav(AudioEncodingQuality.High); p.Audio = AudioEncodingProperties.CreatePcm(44100, 2, 16); Through(f, one, p, stop); byte[] b = File.ReadAllBytes(one); int at = Begin(b); o.Write(b, at, b.Length - at); n += b.Length - at; } o.Position = 0; Head(w, 44100, 2, (int)n); }
                        return Turned(all, to, "", say, stop, false);
                    }
                    finally { foreach (var t in tmp) Drop(t); }
                }
                var c = new global::Windows.Media.Editing.MediaComposition(); foreach (var f in from) c.Clips.Add(Wait(global::Windows.Media.Editing.MediaClip.CreateFromFileAsync(Wait(StorageFile.GetFileFromPathAsync(f))))); var first = Of(Wait(StorageFile.GetFileFromPathAsync(from[0]))); var into = Wait(StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(to))); var dst = Wait(into.CreateFileAsync(Path.GetFileName(to), CreationCollisionOption.ReplaceExisting)); var shape = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p); int w0 = first.Turned ? first.High : first.Wide, h0 = first.Turned ? first.Wide : first.High; double k = Math.Min(1, 1080.0 / Math.Min(w0, h0)); shape.Video.Width = (uint)((int)(w0 * k / 2) * 2); shape.Video.Height = (uint)((int)(h0 * k / 2) * 2);
                var go = c.RenderToFileAsync(dst, global::Windows.Media.Editing.MediaTrimmingPreference.Precise, shape); double done = 0; go.Progress = (a, v) => done = v; for (long tell = Clock.Ms; go.Status == AsyncStatus.Started; Thread.Sleep(5)) { if (stop.IsCancellationRequested) { go.Cancel(); throw new OperationCanceledException(); } if (Clock.Ms - tell > 900) { tell = Clock.Ms; if (say != null) say("合到 " + (int)done + "%"); } } if (go.Status == AsyncStatus.Error) throw go.ErrorCode; if (go.GetResults() != TranscodeFailureReason.None) throw new Miss("这几段格式不一样，Windows 合不起来");
                return to + "，" + About(to) + "，" + Stuff.Told(new FileInfo(to).Length) + "，" + from.Count + " 段按次序接起来的。是在这台电脑上做的，没有传出去";
            }
            catch (Miss) { Drop(to); throw; } catch (OperationCanceledException) { Drop(to); throw; }
            catch (Exception e) { if (!Known(e)) throw; Drop(to); throw new Miss("没有合成（" + Yanzi.Scene.Cut(e.Message.Trim(), 80) + "）"); }
        }
        /// <summary>The lines of a file of words with times: .srt, .vtt or .lrc.</summary>
        public static List<Line> Read(string text)
        {
            var o = new List<Line>(); Func<Match, int, int> at = (m, i) => (m.Groups[i].Success ? int.Parse(m.Groups[i].Value) * 3600000 : 0) + int.Parse(m.Groups[i + 1].Value) * 60000 + int.Parse(m.Groups[i + 2].Value) * 1000 + int.Parse((m.Groups[i + 3].Value + "000").Substring(0, 3)); var time = new Regex(@"^\s*(?:(\d+):)?(\d{1,2}):(\d{2})[,.](\d{1,3})\s*-->\s*(?:(\d+):)?(\d{1,2}):(\d{2})[,.](\d{1,3})"); Line now = null; var all = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'); for (int i = 0; i < all.Length; i++) { var m = time.Match(all[i]); if (m.Success) { now = new Line { From = at(m, 1), To = at(m, 5), Text = "" }; o.Add(now); continue; } if (now == null) continue; if (all[i].Trim().Length == 0) { now = null; continue; } now.Text += (now.Text.Length > 0 ? "\n" : "") + Regex.Replace(all[i].Trim(), "<[^>]+>", ""); }
            if (o.Count == 0) { foreach (Match m in Regex.Matches(text, @"(?m)^\s*\[(\d{1,3}):(\d{2})(?:[.:](\d{1,3}))?\]\s*(\S.*?)\s*$")) o.Add(new Line { From = int.Parse(m.Groups[1].Value) * 60000 + int.Parse(m.Groups[2].Value) * 1000 + int.Parse((m.Groups[3].Value + "000").Substring(0, 3)), Text = m.Groups[4].Value }); for (int i = 0; i < o.Count; i++) o[i].To = Math.Min(o[i].From + 6000, i + 1 < o.Count ? o[i + 1].From : int.MaxValue); } return o.Where(x => x.Text.Length > 0 && x.To > x.From).OrderBy(x => x.From).ToList();
        }

        /// <summary>The words written into the picture of a film, white with a dark edge, at the bottom. The film itself stays as it is.</summary>
        public static string Burn(string from, List<Line> lines, string to, Action<string> say, CancellationToken stop) { return Apart(() => Burnt(from, lines, to, say, stop)); }
        static string Burnt(string from, List<Line> lines, string to, Action<string> say, CancellationToken stop)
        {
            string box = Path.Combine(Path.GetTempPath(), "yanzi-words-" + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(box); try
            {
                var src = Wait(StorageFile.GetFileFromPathAsync(from)); var f = Of(src); if (f.High == 0) throw new Miss("「" + Path.GetFileName(from) + "」只有声音，没有画面，字幕写不上去"); if (lines.Count > 1200) throw new Miss("字幕太多了，先把视频剪短"); int w0 = f.Turned ? f.High : f.Wide, h0 = f.Turned ? f.Wide : f.High; double k = Math.Min(1, 1080.0 / Math.Min(w0, h0)); int w = (int)(w0 * k / 2) * 2, h = (int)(h0 * k / 2) * 2; var c = new global::Windows.Media.Editing.MediaComposition(); var clip = Wait(global::Windows.Media.Editing.MediaClip.CreateFromFileAsync(src)); c.Clips.Add(clip); double all = clip.OriginalDuration.TotalMilliseconds; var layer = new global::Windows.Media.Editing.MediaOverlayLayer(); int n = 0;
                foreach (var l in lines) { if (l.From >= all - 60) continue; int long1 = (int)Math.Min(l.To, all) - l.From; if (long1 < 40) continue; if (stop.IsCancellationRequested) throw new OperationCanceledException(); string one = Path.Combine(box, ++n + ".png"); var size9 = Lettered(l.Text, w, h, one); var still = Wait(global::Windows.Media.Editing.MediaClip.CreateFromImageFileAsync(Wait(StorageFile.GetFileFromPathAsync(one)), TimeSpan.FromMilliseconds(long1))); layer.Overlays.Add(new global::Windows.Media.Editing.MediaOverlay(still, new Rect((w - size9.Width) / 2.0, h - size9.Height - h * 0.055, size9.Width, size9.Height), 1) { Delay = TimeSpan.FromMilliseconds(l.From), AudioEnabled = false }); } if (n == 0) throw new Miss("字幕的时间都在视频结束以后，对不上"); c.OverlayLayers.Add(layer);
                var into = Wait(StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(to))); var dst = Wait(into.CreateFileAsync(Path.GetFileName(to), CreationCollisionOption.ReplaceExisting)); var was = Wait(MediaEncodingProfile.CreateFromFileAsync(src)); var shape = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p); shape.Video.Width = (uint)w; shape.Video.Height = (uint)h; double pace = was.Video != null && was.Video.FrameRate.Denominator > 0 ? (double)was.Video.FrameRate.Numerator / was.Video.FrameRate.Denominator : 30; if (pace < 10 || pace > 61) pace = 30; shape.Video.FrameRate.Numerator = (uint)Math.Round(pace * 1000); shape.Video.FrameRate.Denominator = 1000; shape.Video.Bitrate = (uint)Math.Max(900000, Math.Min(was.Video != null && was.Video.Bitrate > 0 ? was.Video.Bitrate * 1.25 : 8e6, w * h * pace * 0.12));
                var go = c.RenderToFileAsync(dst, global::Windows.Media.Editing.MediaTrimmingPreference.Precise, shape); double done = 0; go.Progress = (a, v) => done = v; for (long tell = Clock.Ms; go.Status == AsyncStatus.Started; Thread.Sleep(5)) { if (stop.IsCancellationRequested) { go.Cancel(); throw new OperationCanceledException(); } if (Clock.Ms - tell > 900) { tell = Clock.Ms; if (say != null) say("写字幕 " + (int)done + "%"); } } if (go.Status == AsyncStatus.Error) throw go.ErrorCode; if (go.GetResults() != TranscodeFailureReason.None) throw new Miss("这个视频 Windows 写不进字幕，换成 .mp4 再试");
                return "字幕写进画面了：" + to + "，" + About(to) + "，" + Stuff.Told(new FileInfo(to).Length) + "，" + n + " 句。原来的视频没有动，是在这台电脑上做的，没有传出去";
            }
            catch (Miss) { Drop(to); throw; } catch (OperationCanceledException) { Drop(to); throw; }
            catch (Exception e) { if (!Known(e)) throw; Drop(to); throw new Miss("字幕没有写进去（" + (e is TypeLoadException || e is FileNotFoundException ? "这台电脑没有装音视频组件" : Yanzi.Scene.Cut(e.Message.Trim(), 80)) + "）。.srt 文件和视频同名放在一起，播放器打开也会显示"); }
            finally { try { Directory.Delete(box, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }
        /// <summary>Words that need more than one row are broken into rows of about the same length, after a comma or a space where there is one. most: how many narrow letters fit into a row.</summary>
        internal static string Evenly(string text, double most)
        {
            if (text.IndexOf('\n') >= 0) return text; Func<char, double> wide = c => c < 0x2000 ? 1.12 : 2; double all = text.Sum(wide); if (all <= most) return text; for (int rows = (int)Math.Ceiling(all / most), tries = 0; tries < 3; tries++, rows++) { var o = new StringBuilder(); int from = 0, row = rows; for (; row > 1; row--)
            {
                double left = text.Substring(from).Sum(wide), want = left / row, run = 0, least = double.MaxValue; int cut = -1; for (int i = from; i < text.Length - 1; i++) { run += wide(text[i]); if (run > most) break; char a = text[i], b = text[i + 1]; if ("，。！？、；：,.!?;:）)”」".IndexOf(b) >= 0 || a < 128 && b < 128 && char.IsLetterOrDigit(a) && char.IsLetterOrDigit(b)) continue; double off = Math.Abs(run - want) - ("，。！？、；：,.!?;:".IndexOf(a) >= 0 ? want * 0.35 : a == ' ' || b == ' ' ? want * 0.1 : 0); if (left - run > most * (row - 1)) continue; if (off < least) { least = off; cut = i + 1; } } if (cut < 0) break; o.Append(text.Substring(from, cut - from).Trim()).Append('\n'); from = cut;
            } if (row <= 1) return o.Append(text.Substring(from).Trim()).ToString(); } return text;
        }
        /// <summary>One line as a picture without ground, as large as its words. Says how large.</summary>
        static System.Drawing.Size Lettered(string text, int w, int h, string to)
        {
            float em = (float)Math.Max(16, Math.Min(h * 0.062, w * 0.052)); text = Evenly(text.Trim(), w * 0.86 / em * 2); using (var font = new System.Drawing.FontFamily("Microsoft YaHei")) using (var path = new System.Drawing.Drawing2D.GraphicsPath()) using (var middle = new System.Drawing.StringFormat { Alignment = System.Drawing.StringAlignment.Center })
            {
                path.AddString(text, font, (int)System.Drawing.FontStyle.Bold, em, new System.Drawing.RectangleF(0, 0, w * 0.88f, h), middle); var b = path.GetBounds(); float edge = Math.Max(2, em * 0.13f), air = edge * 2; var size9 = new System.Drawing.Size((int)Math.Ceiling(b.Width + air * 2) / 2 * 2 + 2, (int)Math.Ceiling(b.Height + air * 2) / 2 * 2 + 2); using (var p = new System.Drawing.Bitmap(size9.Width, size9.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb)) { using (var g = System.Drawing.Graphics.FromImage(p)) { g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.TranslateTransform(air - b.X, air - b.Y); using (var pen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(225, 16, 18, 24), edge * 2) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round }) g.DrawPath(pen, path); g.FillPath(System.Drawing.Brushes.White, path); } p.Save(to, System.Drawing.Imaging.ImageFormat.Png); } return size9;
            }
        }
        static void Head(BinaryWriter w, int rate, int ways, int n) { w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)ways); w.Write(rate); w.Write(rate * ways * 2); w.Write((short)(ways * 2)); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n); w.Flush(); }
        static int Begin(byte[] all) { for (int i = 12; i + 8 < Math.Min(all.Length, 4096); ) { int n = BitConverter.ToInt32(all, i + 4); if (all[i] == 'd' && all[i + 1] == 'a' && all[i + 2] == 't') return i + 8; i += 8 + n + (n & 1); } return 44; }
        static void Through(string from, string to, MediaEncodingProfile p, CancellationToken stop)
        {
            var src = Wait(StorageFile.GetFileFromPathAsync(from)); var into = Wait(StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(to))); var dst = Wait(into.CreateFileAsync(Path.GetFileName(to), CreationCollisionOption.ReplaceExisting)); var ready = Wait(new MediaTranscoder().PrepareFileTranscodeAsync(src, dst, p)); if (!ready.CanTranscode) throw new Miss("「" + Path.GetFileName(from) + "」Windows 读不了，可能坏了，或者是少见的格式"); var go = ready.TranscodeAsync(); while (go.Status == AsyncStatus.Started) { if (stop.IsCancellationRequested) { go.Cancel(); throw new OperationCanceledException(); } Thread.Sleep(5); } if (go.Status == AsyncStatus.Error) throw go.ErrorCode;
        }

        /// <summary>What is said in a recording, a minute at a time, with the time in front. It is cut where it is quiet, so that no word is split.</summary>
        public static string Words(string path, Func<byte[], string> hear, Action<string> say, CancellationToken stop)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "yanzi-" + Guid.NewGuid().ToString("N") + ".wav"); byte[] all; try { Apart(() => Turned(path, tmp, "", null, stop, true)); all = File.ReadAllBytes(tmp); } catch (Exception e) { if (!Known(e)) throw; throw new Miss("「" + Path.GetFileName(path) + "」里的声音放不出来：" + (e is TypeLoadException || e is FileNotFoundException ? "这台电脑没有装音视频组件" : Yanzi.Scene.Cut(e.Message.Trim(), 80))); } finally { Drop(tmp); }
            int from = Begin(all); const int second = 32000; int whole = (all.Length - from) / 2 * 2, room = 2400 * second; var parts = new List<int[]>(); Func<int, double> loud = at => { double sum = 0; int n = 0; for (int i = at; i + 1 < Math.Min(at + 3200, from + whole); i += 4) { double v = BitConverter.ToInt16(all, i); sum += v * v; n++; } return n == 0 ? 0 : Math.Sqrt(sum / n); };
            for (int at = from; at < from + Math.Min(whole, room); ) { int end = from + whole; if (end - at > 58 * second) { int best = at + 55 * second; double least = double.MaxValue; for (int q = at + 40 * second; q < at + 58 * second; q += 3200) { double v = loud(q); if (v < least) { least = v; best = q + 1600; } } end = best / 2 * 2; if ((end - from) % 2 != 0) end++; } parts.Add(new[] { at, end }); at = end; }
            int heard = 0; var said = parts.AsParallel().AsOrdered().WithDegreeOfParallelism(5).Select(p =>
            {
                if (stop.IsCancellationRequested) return null; string when = "[" + (p[0] - from) / second / 60 + ":" + ((p[0] - from) / second % 60).ToString("00") + "] "; double top = 0; for (int q = p[0]; q < p[1]; q += 3200) top = Math.Max(top, loud(q)); string got = top < 60 ? "（没有声音）" : hear(Wave(all, p[0], p[1] - p[0])); int n = Interlocked.Increment(ref heard); if (say != null && parts.Count > 1) say("听了 " + n + "/" + parts.Count); return when + (got ?? "（这一段没有听出来）");
            }).ToList(); stop.ThrowIfCancellationRequested(); return string.Join("\n", said) + (whole > room ? "\n（只听了前 40 分钟，后面还有 " + Long((whole - room) / (double)second) + "）" : "");
        }
        /// <summary>One line of what is said: from when to when, in thousandths of a second.</summary>
        public sealed class Line { public int From, To; public string Text; }

        /// <summary>
        /// What is said, sentence by sentence, each with the moment it begins and the moment it ends. Where it begins is taken from the sound itself: it is cut where nobody speaks, and every piece is written down by itself.
        /// </summary>
        public static List<Line> Lines(string path, Func<byte[], string, string> hear, Action<string> say, CancellationToken stop)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "yanzi-" + Guid.NewGuid().ToString("N") + ".wav"); byte[] all; try { Apart(() => Turned(path, tmp, "", null, stop, true)); all = File.ReadAllBytes(tmp); } catch (Exception e) { if (!Known(e)) throw; throw new Miss("「" + Path.GetFileName(path) + "」里的声音放不出来：" + (e is TypeLoadException || e is FileNotFoundException ? "这台电脑没有装音视频组件" : Yanzi.Scene.Cut(e.Message.Trim(), 80))); } finally { Drop(tmp); }
            int from = Begin(all); var cuts = Pieces(all, from, (all.Length - from) / 2 * 2); if (cuts.Count == 0) throw new Miss("「" + Path.GetFileName(path) + "」里没有听到有人说话"); if (cuts.Count > 900) throw new Miss("这段太长了，先剪成一小时以内的几段再做字幕");
            string known = null; if (cuts.Count > 1) { var parts = new List<int[]>(); foreach (var c in cuts) { if (parts.Count == 0 || c[1] - parts[parts.Count - 1][0] > 55000) parts.Add(new[] { c[0], c[1] }); else parts[parts.Count - 1][1] = c[1]; } if (say != null) say("先听一遍"); known = string.Join("\n", parts.Take(24).AsParallel().AsOrdered().WithDegreeOfParallelism(5).Select(c => stop.IsCancellationRequested ? null : hear(Piece(all, from, c, 60), null)).ToList().Where(x => x != null)); stop.ThrowIfCancellationRequested(); }
            int heard = 0; var got = cuts.AsParallel().AsOrdered().WithDegreeOfParallelism(6).Select(c => { if (stop.IsCancellationRequested) return null; string t = hear(Piece(all, from, c, 120), known); int n = Interlocked.Increment(ref heard); if (say != null && (n % 5 == 0 || n == cuts.Count)) say("对时间 " + n + "/" + cuts.Count); return t; }).ToList(); stop.ThrowIfCancellationRequested();
            var o = new List<Line>(); for (int i = 0; i < cuts.Count; i++) { string t = Regex.Replace(Regex.Replace(got[i] ?? "", "〔(?:没有人说话|听不清)〕", ""), @"\s*\n\s*", " ").Trim(); if (Regex.Replace(t, @"[\W_]+", "").Length == 0) continue; o.AddRange(Shared(t, cuts[i][0], cuts[i][1])); }
            for (int i = 0; i < o.Count; i++) { int next = i + 1 < o.Count ? o[i + 1].From : int.MaxValue; o[i].To = Math.Max(o[i].To, Math.Min(next - 40, Math.Min(o[i].From + 900, (int)((all.Length - from) / 32.0)))); } if (o.Count == 0) throw new Miss("「" + Path.GetFileName(path) + "」里的话没有听出来"); return o;
        }
        static byte[] Piece(byte[] all, int from, int[] c, int air) { int a = from + Math.Max(0, c[0] - air) * 32, b = Math.Min(all.Length, from + (c[1] + air) * 32); return Wave(all, a, (b - a) / 2 * 2); }

        /// <summary>Where somebody speaks, in thousandths of a second. A pause ends a piece; one that goes on for long without a pause is cut where it is quietest.</summary>
        internal static List<int[]> Pieces(byte[] all, int from, int whole)
        {
            const int step = 640; int n = whole / step; var level = new double[n]; for (int k = 0; k < n; k++) { double sum = 0; int at = from + k * step; for (int i = at; i + 1 < at + step; i += 2) { double v = BitConverter.ToInt16(all, i); sum += v * v; } level[k] = Math.Sqrt(sum / (step / 2)); } if (n == 0) return new List<int[]>();       // a fiftieth of a second each
            var sorted = level.OrderBy(x => x).ToArray(); double calm = sorted[n / 10], loud = sorted[Math.Min(n - 1, n * 95 / 100)]; if (loud < 60) return new List<int[]>(); double edge = Math.Max(45, Math.Min(calm + (loud - calm) * 0.10, loud * 0.35)); if (calm > loud * 0.35) edge = loud > calm * 1.8 ? calm * 1.35 : calm * 0.5; /* music under all of it: what is louder than the music; the same all along: everything */
            var o = new List<int[]>(); int start = -1, last = -1; for (int k = 0; k <= n; k++) { if (k < n && level[k] > edge) { if (start < 0) start = k; last = k; } else if (start >= 0 && (k == n || k - last > 13)) { if (last - start >= 5) o.Add(new[] { start, last + 1 }); start = -1; } }
            for (int i = 0; i + 1 < o.Count; ) { int gap = o[i + 1][0] - o[i][1], a = o[i][1] - o[i][0], b = o[i + 1][1] - o[i + 1][0]; if ((gap <= 22 && (a < 40 || b < 40) || gap <= 34 && (a < 45 || b < 30)) && a + gap + b <= 260) { o[i][1] = o[i + 1][1]; o.RemoveAt(i + 1); } else i++; }
            for (int i = 0; i < o.Count; ) { int a = o[i][0], b = o[i][1]; if (b - a <= 360) { i++; continue; } int best = -1; double least = double.MaxValue; for (int k = a + 90; k < Math.Min(b - 60, a + 340); k++) { double v = level[k - 1] + level[k] + level[k + 1] + Math.Abs(k - a - 220) * loud * 0.0004; if (v < least) { least = v; best = k; } } o[i][1] = best; o.Insert(i + 1, new[] { best, b }); i++; }
            return o.Select(x => new[] { x[0] * 20, x[1] * 20 }).ToList();
        }

        /// <summary>A long piece becomes several lines, at its commas; each gets its share of the time.</summary>
        internal static List<Line> Shared(string text, int from, int to)
        {
            Func<string, int> wide = x => x.Sum(c => c < 256 ? 1 : 2); var parts = new List<string>(); foreach (Match m in Regex.Matches(text, @"[^，。！？；、,!?;：:]+[，。！？；、,!?;：:]*[」”""）)]*|[，。！？；、,!?;：:]+")) { string x = m.Value; if (parts.Count > 0 && (wide(parts[parts.Count - 1]) + wide(x) <= 40 && !Regex.IsMatch(parts[parts.Count - 1], "[。！？!?]$") || wide(x) < 8 && wide(parts[parts.Count - 1]) + wide(x) <= 48 || Regex.IsMatch(x, @"^\W+$") || Regex.IsMatch(parts[parts.Count - 1], @"\d[,.:：]$") && Regex.IsMatch(x, @"^\d"))) parts[parts.Count - 1] += x; else parts.Add(x); }
            var o = new List<Line>(); double all = parts.Sum(x => (double)Math.Max(1, wide(x))), at = from; foreach (var x in parts) { double end = at + (to - from) * Math.Max(1, wide(x)) / all; string t = Regex.Replace(x.Trim(), "[，。；、,;]+$", ""); if (t.Length > 0) o.Add(new Line { From = (int)at, To = (int)end, Text = t }); at = end; } return o;
        }

        /// <summary>The lines in the way players read them: .srt, .vtt, .lrc, or plain text.</summary>
        public static string Told(List<Line> l, string end)
        {
            Func<int, string, string> t = (ms, dot) => (ms / 3600000).ToString("00") + ":" + (ms / 60000 % 60).ToString("00") + ":" + (ms / 1000 % 60).ToString("00") + dot + (ms % 1000).ToString("000"); if (end == ".srt") return string.Join("\n", l.Select((x, i) => (i + 1) + "\n" + t(x.From, ",") + " --> " + t(x.To, ",") + "\n" + x.Text + "\n")); if (end == ".vtt") return "WEBVTT\n\n" + string.Join("\n", l.Select(x => t(x.From, ".") + " --> " + t(x.To, ".") + "\n" + x.Text + "\n")); if (end == ".lrc") return string.Join("\n", l.Select(x => "[" + (x.From / 60000).ToString("00") + ":" + (x.From / 1000 % 60).ToString("00") + "." + (x.From % 1000 / 10).ToString("00") + "]" + x.Text)); return string.Join("\n", l.Select(x => "[" + x.From / 60000 + ":" + (x.From / 1000 % 60).ToString("00") + "." + x.From % 1000 / 100 + "] " + x.Text));
        }
        static byte[] Wave(byte[] all, int at, int n) { using (var m = new MemoryStream()) using (var w = new BinaryWriter(m)) { Head(w, 16000, 1, n); w.Write(all, at, n); w.Flush(); return m.ToArray(); } }
    }
}
