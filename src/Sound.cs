using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Yanzi
{
    /// <summary>What comes out of the loudspeaker: through which device, how loud, switched off or not, and which programs have been turned down. Read and set at the source, without the settings.</summary>
    static class Sound
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Devices { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevices { [PreserveSig] int EnumAudioEndpoints(int flow, int state, out IDeviceList list); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device); }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDeviceList { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IDevice d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice { [PreserveSig] int Activate(ref Guid kind, int where, IntPtr with, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int OpenPropertyStore(int how, out IStore s); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); [PreserveSig] int GetState(out int state); }
        [StructLayout(LayoutKind.Sequential)] struct KEY { public Guid of; public int n; }
        [StructLayout(LayoutKind.Sequential)] struct VALUE { public short kind, a, b, c; public IntPtr text, more; }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetAt(int i, out KEY k); [PreserveSig] int GetValue(ref KEY k, out VALUE v); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVolume { [PreserveSig] int A(IntPtr p); [PreserveSig] int B(IntPtr p); [PreserveSig] int GetChannelCount(out int n); [PreserveSig] int C(float f, ref Guid by); [PreserveSig] int SetMasterVolumeLevelScalar(float f, ref Guid by); [PreserveSig] int D(out float f); [PreserveSig] int GetMasterVolumeLevelScalar(out float f); [PreserveSig] int E(int n, float f, ref Guid by); [PreserveSig] int F(int n, float f, ref Guid by); [PreserveSig] int G(int n, out float f); [PreserveSig] int H(int n, out float f); [PreserveSig] int SetMute(int on, ref Guid by); [PreserveSig] int GetMute(out int on); }
        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISessions { [PreserveSig] int A(IntPtr id, int flags, out IntPtr control); [PreserveSig] int B(IntPtr id, int flags, out IntPtr volume); [PreserveSig] int GetSessionEnumerator(out ISessionList list); }
        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISessionList { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object session); }
        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISession { [PreserveSig] int GetState(out int state); [PreserveSig] int GetDisplayName(out IntPtr name); [PreserveSig] int A(IntPtr p, IntPtr q); [PreserveSig] int B(out IntPtr p); [PreserveSig] int C(IntPtr p, IntPtr q); [PreserveSig] int D(out Guid g); [PreserveSig] int E(IntPtr p, IntPtr q); [PreserveSig] int F(IntPtr p); [PreserveSig] int G(IntPtr p); [PreserveSig] int H(out IntPtr p); [PreserveSig] int I(out IntPtr p); [PreserveSig] int GetProcessId(out int pid); [PreserveSig] int IsSystemSoundsSession(); }
        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IOwn { [PreserveSig] int SetMasterVolume(float f, ref Guid by); [PreserveSig] int GetMasterVolume(out float f); [PreserveSig] int SetMute(int on, ref Guid by); [PreserveSig] int GetMute(out int on); }

        static object Of(IDevice d, string kind) { var id = new Guid(kind); object o; return d != null && d.Activate(ref id, 23, IntPtr.Zero, out o) == 0 ? o : null; }
        static string Name(IDevice d) { IStore s; if (d == null || d.OpenPropertyStore(0, out s) != 0) return "没有名字的设备"; var k = new KEY { of = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), n = 14 }; VALUE v; return s.GetValue(ref k, out v) == 0 && v.kind == 31 && v.text != IntPtr.Zero ? Marshal.PtrToStringUni(v.text) : "没有名字的设备"; }
        static IDevice Now(bool ear = false) { IDevice d; return ((IDevices)new Devices()).GetDefaultAudioEndpoint(ear ? 1 : 0, ear ? 2 : 1, out d) == 0 ? d : null; }
        /// <summary>What a program is called on the shelf where the loudness of each one stands.</summary>
        static string Who(ISession s) { int pid; if (s.IsSystemSoundsSession() == 0) return "系统提示音"; if (s.GetProcessId(out pid) != 0 || pid == 0) return ""; try { using (var p = Process.GetProcessById(pid)) return p.ProcessName; } catch (ArgumentException) { return ""; } catch (InvalidOperationException) { return ""; } }
        static List<KeyValuePair<string, IOwn>> Programs(IDevice d)
        {
            var o = new List<KeyValuePair<string, IOwn>>(); var m = Of(d, "77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F") as ISessions; ISessionList l; int n; if (m == null || m.GetSessionEnumerator(out l) != 0 || l.GetCount(out n) != 0) return o; for (int i = 0; i < n; i++) { object x; if (l.GetSession(i, out x) != 0) continue; var s = x as ISession; var v = x as IOwn; if (s == null || v == null) continue; string who = Who(s); if (who.Length > 0) o.Add(new KeyValuePair<string, IOwn>(who, v)); } return o;
        }
        static string Percent(float f) { return Math.Round(f * 100) + "%"; }

        public static Stock State()
        {
            var s = new Stock { Title = "这台电脑的声音（刚刚从系统里读的）" }; var o = new StringBuilder(); var d = Now(); try { using (var c = new System.ServiceProcess.ServiceController("Audiosrv")) if (c.Status != System.ServiceProcess.ServiceControllerStatus.Running) s.Sure.Add("Windows 的声音服务（Windows Audio）没有在运行，所以什么声音都没有。要管理员在「服务」里启动它"); } catch (InvalidOperationException) { }
            if (d == null) { s.Sure.Add("Windows 现在找不到能出声的设备：耳机音箱没接好、被停用了，或者声卡驱动没装好"); s.Text = "没有输出设备"; return s; }
            var v = Of(d, "5CDF2C82-841E-4546-9722-0CF74078229A") as IVolume; int mute = 0; float loud = 0; if (v != null) { v.GetMute(out mute); v.GetMasterVolumeLevelScalar(out loud); } string name = Name(d); o.Append("声音从「").Append(name).Append("」出来 | 音量 ").Append(Percent(loud)).Append(" | ").Append(mute != 0 ? "静音" : "没有静音").Append('\n');
            foreach (var p in Programs(d).GroupBy(x => x.Key)) { float f = 0; int off = 0; foreach (var x in p) { float g; int q; x.Value.GetMasterVolume(out g); x.Value.GetMute(out q); f = Math.Max(f, g); off |= q; } o.Append(p.Key).Append(" | 音量 ").Append(Percent(f)).Append(" | ").Append(off != 0 ? "这个程序被静音了" : "没有静音").Append('\n'); if (off != 0) s.Sure.Add("「" + p.Key + "」这个程序单独被静音了"); else if (f < 0.02) s.Sure.Add("「" + p.Key + "」这个程序的音量调到了 0"); }
            var ear = Now(true); var heard = ear == null ? null : Of(ear, "5CDF2C82-841E-4546-9722-0CF74078229A") as IVolume; if (heard == null) o.Append("麦克风：没有找到\n"); else { int shut; float strong; heard.GetMute(out shut); heard.GetMasterVolumeLevelScalar(out strong); o.Append("麦克风「").Append(Name(ear)).Append("」 | 音量 ").Append(Percent(strong)).Append(" | ").Append(shut != 0 ? "静音" : "没有静音").Append('\n'); if (shut != 0) s.Sure.Add("麦克风现在是静音的，别人听不见他。写 volume 麦克风 取消静音 就好"); }
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone")) if (k != null && Convert.ToString(k.GetValue("Value")) == "Deny") s.Sure.Add("Windows 的隐私设置里把麦克风整个关掉了，哪个程序都用不了。他自己在 设置 → 隐私和安全性 → 麦克风 里打开");
            var others = new List<string>(); IDeviceList all; int n; if (((IDevices)new Devices()).EnumAudioEndpoints(0, 1, out all) == 0 && all.GetCount(out n) == 0) for (int i = 0; i < n; i++) { IDevice x; if (all.Item(i, out x) == 0) { string w = Name(x); if (w != name) others.Add(w); } }
            if (others.Count > 0) { o.Append("另外还能选的输出设备：").Append(string.Join("、", others)).Append('\n'); s.Sure.Add("现在声音走「" + name + "」；另外还接着 " + string.Join("、", others) + "，他要是从那边听，得换过去"); }
            s.Sure.Insert(0, mute != 0 ? "整台电脑现在是静音的，所以没有声音。写 volume 取消静音 就好" : loud < 0.02 ? "音量现在是 0，所以听不见。写 volume 50 就好" : "没有静音，音量 " + Percent(loud) + (loud < 0.15 ? "，很小" : "")); s.Text = o.ToString(); return s;
        }

        /// <summary>取消静音, 静音, 50, 大一点: does it, and says how it is now. What it was before can be brought back.</summary>
        public static string Set(string how)
        {
            bool ear = Regex.IsMatch(how, "麦克风|话筒|mic", RegexOptions.IgnoreCase); var d = Now(ear); var v = d == null ? null : Of(d, "5CDF2C82-841E-4546-9722-0CF74078229A") as IVolume; if (v == null) throw new Miss(ear ? "Windows 现在找不到麦克风，调不了" : "Windows 现在找不到能出声的设备，调不了"); int mute, was; float loud, before; v.GetMute(out was); v.GetMasterVolumeLevelScalar(out before); mute = was; loud = before; var n = Regex.Match(how, @"([+\-＋－]?)\s*(\d{1,3})"); bool off = Regex.IsMatch(how, @"静音|mute|关(?:掉|闭)?声|\boff\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(how, @"取消|解除|关闭?静音|关掉静音|不要静音|别静音|unmute|\bon\b", RegexOptions.IgnoreCase);
            if (n.Success) { float f = int.Parse(n.Groups[2].Value) / 100f; loud = Math.Max(0, Math.Min(1, n.Groups[1].Value == "+" || n.Groups[1].Value == "＋" ? loud + f : n.Groups[1].Value.Length > 0 ? loud - f : f)); mute = 0; } else if (off) mute = 1; else if (Regex.IsMatch(how, "大|响|up", RegexOptions.IgnoreCase)) { loud = Math.Min(1, loud + 0.2f); mute = 0; } else if (Regex.IsMatch(how, "小|轻|down", RegexOptions.IgnoreCase)) loud = Math.Max(0, loud - 0.2f); else if (Regex.IsMatch(how, @"取消|解除|静音|unmute|\bon\b|打开", RegexOptions.IgnoreCase)) { mute = 0; if (loud < 0.02f) loud = 0.5f; } else throw new Miss("volume 只会：取消静音、静音、50、大一点、小一点");
            var by = Guid.Empty; v.SetMasterVolumeLevelScalar(loud, ref by); v.SetMute(mute, ref by); int m2; float l2; v.GetMute(out m2); v.GetMasterVolumeLevelScalar(out l2); if (m2 != mute || Math.Abs(l2 - loud) > 0.02) throw new Miss("调了，但是没有生效：现在音量 " + Percent(l2) + (m2 != 0 ? "，还是静音" : "")); if (m2 != was || Math.Abs(l2 - before) > 0.005) Undo.Did(ear ? "麦克风" : "音量", () => { var b = Guid.Empty; v.SetMasterVolumeLevelScalar(before, ref b); v.SetMute(was, ref b); return true; }); return (ear ? "麦克风现在" : "现在") + (m2 != 0 ? "是静音" : "没有静音，音量 " + Percent(l2)) + "（原来" + (was != 0 ? "是静音" : "没有静音") + "，音量 " + Percent(before) + "）";
        }
    }
}
