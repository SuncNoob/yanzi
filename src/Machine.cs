using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Yanzi
{
    /// <summary>What the computer can tell about itself: what is in it, what starts with it, what is running, what is installed, the network, the files that were used last. Read at the source, without opening a window, in a second or two.</summary>
    static class Machine
    {
        [StructLayout(LayoutKind.Sequential)] sealed class MEMORY { public uint size = 64, load; public ulong total, free, pageTotal, pageFree, virtualTotal, virtualFree, extended; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] MEMORY m);
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, uint flags, StringBuilder name, ref int size);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFile(string name, uint access, uint share, IntPtr security, uint how, uint flags, IntPtr like);
        [DllImport("kernel32.dll")] static extern bool DeviceIoControl(IntPtr h, uint code, int[] ask, int asked, int[] said, int room, out int got, IntPtr later);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SCREEN { public int size; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string text; public int flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string id; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string key; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, uint n, ref SCREEN s, uint flags);

        static readonly Regex starts = new Regex("开机|自启|自动启动|启动项|开机启动|startup", RegexOptions.IgnoreCase), runs = new Regex("正在运行|运行(?:中|着)|进程|后台|占用|process", RegexOptions.IgnoreCase), has = new Regex("装(?:了|过|的|好).*(?:软件|程序|应用)|(?:软件|程序|应用)(?:列表|清单)|installed", RegexOptions.IgnoreCase), net = new Regex("网络|网速|联网|上网|wi-?fi|network", RegexOptions.IgnoreCase), late = new Regex("最近.*(?:文件|文档|东西)|recent", RegexOptions.IgnoreCase), loud = new Regex("^(?:电脑|系统|这台电脑|现在)?的?(?:声音|音量|扬声器|喇叭|耳机|麦克风|话筒)(?:设置|状态|情况|设备)?$|^sound$|^volume$", RegexOptions.IgnoreCase), inked = new Regex("打印机|打印队列|打印任务|printer", RegexOptions.IgnoreCase), self = new Regex("^(?:我?(?:这|本)台?)?(?:电脑|本机|计算机|机器|系统)(?:的|自己的)?(?:配置|信息|情况|硬件|状态|参数)?$|^(?:硬件|配置|电脑配置|系统信息|显卡|内存|处理器)$");
        [System.Runtime.InteropServices.DllImport("shlwapi.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "StrFormatByteSizeW")] static extern IntPtr Sized8(long bytes, StringBuilder into, int most);
        /// <summary>What is left on a drive, written the way the Explorer writes it. Null when there is no such drive.</summary>
        public static string Left8(char letter)
        {
            try { var d = new DriveInfo(char.ToUpperInvariant(letter) + ":\\"); if (!d.IsReady) return null; var s = new StringBuilder(64); return Sized8(d.TotalFreeSpace, s, 64) == IntPtr.Zero ? null : s.ToString(); }
            catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; }
        }

        /// <summary>What is meant by "read 开机启动项". Null when it is none of these.</summary>
        public static Func<Stock> About(string what)
        {
            what = what.Trim().Trim('「', '」', '"', ' '); if (what.Length == 0 || what.Length > 16 || what.IndexOfAny("{}\\/:".ToCharArray()) >= 0) return null;
            return what.Contains("回收站") ? (Func<Stock>)Undo.Bin : Regex.IsMatch(what, "提醒|闹钟") ? (Func<Stock>)Later.List : loud.IsMatch(what) ? (Func<Stock>)Sound.State : inked.IsMatch(what) ? (Func<Stock>)Printers.State : starts.IsMatch(what) ? (Func<Stock>)Startup : has.IsMatch(what) ? Installed : runs.IsMatch(what) ? Running : net.IsMatch(what) ? Network : late.IsMatch(what) ? Recent : self.IsMatch(what) ? Computer : (Func<Stock>)null;
        }

        static readonly Regex slow = new Regex("(?:电脑|机器|系统|笔记本|好|太|很|越来越|有点|最近|老是|总是|突然|这么)[^，。]{0,6}(?:卡(?!片|号|通|包|车)|慢)|卡死|卡顿|风扇|发烫|(?:占|吃)[^，。]{0,4}(?:内存|CPU|处理器)|内存[^，。]{0,4}(?:不够|不足|满|高)", RegexOptions.IgnoreCase), able = new Regex("(?:这台|我的?|本)(?:这?台)?(?:电脑|机器|笔记本)[^，。]{0,12}(?:能|可以|配置|带得动|跑|玩|升级|几年|怎么样)|显卡|什么配置|配置(?:够|怎么样|单)|带得动", RegexOptions.IgnoreCase), mute = new Regex("(?:没有?|没了|没|出不来|听不[到见清]|不出|不响)[^，。]{0,4}(?:声音?|动静)|声音?[^，。]{0,6}(?:没了?|出不来|听不[到见]|太?小|不响)|听不[到见][^，。]{0,4}(?:我|声)|静音|音量|(?:喇叭|扬声器|音箱|耳机|麦克风|话筒)[^，。]{0,8}(?:没|不|坏|哑|小)|不出声|哑了|没声", RegexOptions.IgnoreCase), papers = new Regex("打印机|打印不了|打不出来|印不出来|打印[^，。]{0,6}(?:没反应|不出|失败|卡|脱机)|默认打印", RegexOptions.IgnoreCase), offline = new Regex("上不了网|上不去网|没网|断网|网(?:络)?(?:[^，。页站址盘上店]{0,4})(?:慢|断|不通|有问题|卡|不好)|wi-?fi|网页(?:都|全|全都)?打不开|打不开网页|连不上网", RegexOptions.IgnoreCase), boots = new Regex("开机[^，。]{0,8}(?:启动|自启|运行|弹出|打开|冒出)|自启动|启动项"), software = new Regex("装了(?:些|哪些|多少|什么|一堆)|(?:哪些|什么)(?:软件|程序)[^，。]{0,8}(?:没用|不用|占|大|能卸|可以卸|装)|卸载(?:哪|掉没)"), lost = new Regex("(?:昨天|前天|上周|刚才|刚刚|刚|早上|上午|下午|晚上|今天|那天|前几天|最近)[^，。]{0,10}(?:下载|存|保存|改|写|做)[^。]*(?:哪|找不到|不见)|(?:下载|存|保存)(?:的|好的?)?[^。]{0,12}(?:找不到|不见了|哪(?:里|儿)?(?:去)?了|放哪|在哪)|忘(?:了|记)(?:存|放|保存)?在?哪");
        /// <summary>What a wish is surely about, when it speaks of the computer itself: that is read before anybody thinks.</summary>
        public static List<Func<Stock>> For(string goal) { var o = new List<Func<Stock>>(); if (Regex.IsMatch(goal, "提醒|闹钟") && (Later.Any || Regex.IsMatch(goal, "取消|不要|不用|别|删|去掉|哪些|什么|几个|看"))) o.Add(Later.List); if (Regex.IsMatch(goal, "回收站|误删|删错|(?:不小心|刚才?|手滑)[^，。]{0,6}删")) o.Add(Undo.Bin); if (Regex.IsMatch(goal, @"[A-Za-z]:\\|https?://")) { if (lost.IsMatch(goal)) o.Add(Recent); return o; } if (mute.IsMatch(goal)) o.Add(Sound.State); if (papers.IsMatch(goal)) o.Add(Printers.State); if (boots.IsMatch(goal)) o.Add(Startup); if (slow.IsMatch(goal)) { o.Add(Running); o.Add(Startup); } if (able.IsMatch(goal)) o.Add(Computer); if (offline.IsMatch(goal)) o.Add(Network); if (software.IsMatch(goal)) o.Add(Installed); if (lost.IsMatch(goal)) o.Add(Recent); return o.Distinct().ToList(); }

        static string Big(double n) { return n >= 1099511627776.0 ? (n / 1099511627776.0).ToString("0.0") + " TB" : n >= 1073741824.0 ? (n / 1073741824.0).ToString("0.0") + " GB" : (n / 1048576.0).ToString("0") + " MB"; }
        static string Value(RegistryKey root, string path, string name) { try { using (var k = root.OpenSubKey(path)) return k == null ? null : Convert.ToString(k.GetValue(name), CultureInfo.InvariantCulture); } catch (System.Security.SecurityException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        static string Awake() { var t = TimeSpan.FromMilliseconds(GetTickCount64()); return "已经开着 " + (t.TotalDays >= 1 ? (int)t.TotalDays + " 天 " : "") + t.Hours + " 小时" + (t.TotalDays < 1 ? " " + t.Minutes + " 分钟" : "") + "没有重启"; }

        /// <summary>Whether a drive has to move a head to read. Null when it does not say.</summary>
        static bool? Spins(char letter)
        {
            IntPtr h = CreateFile(@"\\.\" + letter + ":", 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h == new IntPtr(-1)) return null; try { var said = new int[4]; int got; return DeviceIoControl(h, 0x2D1400, new[] { 7, 0, 0 }, 12, said, 16, out got, IntPtr.Zero) && got >= 9 ? (said[2] & 0xFF) != 0 : (bool?)null; } finally { CloseHandle(h); }
        }

        public static Stock Computer()
        {
            var o = new StringBuilder(); var s = new Stock { Title = "这台电脑（直接从系统里读的）" }; const string bios = @"HARDWARE\DESCRIPTION\System\BIOS", now = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", cpu = @"HARDWARE\DESCRIPTION\System\CentralProcessor\0"; string maker = (Value(Registry.LocalMachine, bios, "SystemManufacturer") + " " + Value(Registry.LocalMachine, bios, "SystemProductName")).Trim();
            if (maker.Length > 0) o.Append("机型：").Append(maker).Append('\n'); int build; int.TryParse(Value(Registry.LocalMachine, now, "CurrentBuild"), out build); string edition = Value(Registry.LocalMachine, now, "ProductName") ?? "Windows"; if (build >= 22000 && !edition.Contains("Server")) edition = edition.Replace("Windows 10", "Windows 11"); o.Append("系统：").Append(edition).Append(' ').Append(Value(Registry.LocalMachine, now, "DisplayVersion")).Append("（").Append(build).Append("）").Append(Environment.Is64BitOperatingSystem ? "，64 位" : "，32 位").Append('\n');
            o.Append("处理器：").Append(Regex.Replace(Value(Registry.LocalMachine, cpu, "ProcessorNameString") ?? "不清楚", @"\s+", " ").Trim()).Append("，").Append(Environment.ProcessorCount).Append(" 个线程，").Append(Value(Registry.LocalMachine, cpu, "~MHz")).Append(" MHz\n"); var m = new MEMORY(); GlobalMemoryStatusEx(m); o.Append("内存：一共 ").Append(Big(m.total)).Append("，用了 ").Append(m.load).Append("%，还剩 ").Append(Big(m.free)).Append('\n');
            var shown = new HashSet<string>(); for (uint i = 0; i < 16; i++) { var d = new SCREEN { size = Marshal.SizeOf(typeof(SCREEN)) }; if (!EnumDisplayDevices(null, i, ref d, 0)) break; if ((d.flags & 1) != 0) shown.Add(d.text); } var cards = new List<string>(); const string video = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"; for (int i = 0; i < 12; i++) try { using (var k = Registry.LocalMachine.OpenSubKey(video + "\\" + i.ToString("0000"))) { if (k == null) continue; string name = k.GetValue("DriverDesc") as string; if (name == null) continue; object room = k.GetValue("HardwareInformation.qwMemorySize"); cards.Add(name + (room is long && (long)room > 0 ? "，显存 " + Big((long)room) : "，没有写显存") + (shown.Contains(name) ? "，正在用" : "") + (Regex.IsMatch(name, "virtual|idd|Basic|remote|mirror|虚拟|dod", RegexOptions.IgnoreCase) ? "（虚拟的，不是真的显卡）" : "")); } } catch (System.Security.SecurityException) { }
            o.Append("显卡：").Append(cards.Count == 0 ? "没有找到" : string.Join("；", cards.Distinct())).Append('\n'); foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady)) { bool? turn = Spins(d.Name[0]); o.Append("磁盘 ").Append(d.Name).Append(" 一共 ").Append(Big(d.TotalSize)).Append("，还剩 ").Append(Big(d.AvailableFreeSpace)).Append(turn == null ? "" : turn.Value ? "，机械硬盘" : "，固态硬盘").Append('\n'); if (d.AvailableFreeSpace < Math.Min(d.TotalSize / 10, 15L << 30)) s.Sure.Add(d.Name + " 只剩 " + Big(d.AvailableFreeSpace) + "，快满了"); }
            var b = System.Windows.Forms.Screen.PrimaryScreen.Bounds; o.Append("屏幕：").Append(b.Width).Append("×").Append(b.Height).Append('\n'); var power = System.Windows.Forms.SystemInformation.PowerStatus; if ((power.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) == 0 && power.BatteryLifePercent <= 1) o.Append("电池：").Append((power.BatteryLifePercent * 100).ToString("0")).Append('%').Append(power.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? "，插着电" : "，没插电").Append('\n'); o.Append(Awake()).Append('\n'); s.Text = o.ToString(); return s;
        }

        /// <summary>The program behind a command line, and what it says it is.</summary>
        static string File1(string line) { line = Environment.ExpandEnvironmentVariables(line ?? "").Trim(); var m = Regex.Match(line, "^\"([^\"]+)\""); if (m.Success) return m.Groups[1].Value; m = Regex.Match(line, @"^(.+?\.(?:exe|cmd|bat|lnk|vbs|ps1))(?=\s|$|,)", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : line; }
        static readonly Dictionary<string, string> known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static string Is(string file) { lock (known) { string s; if (known.TryGetValue(file, out s)) return s; try { var v = FileVersionInfo.GetVersionInfo(file); s = ((v.FileDescription ?? "").Trim() + (string.IsNullOrEmpty(v.CompanyName) ? "" : "，" + v.CompanyName.Trim())).Trim('，'); } catch (IOException) { s = ""; } catch (ArgumentException) { s = ""; } return known[file] = s; } }

        sealed class Start { public string Name, Line, List; public bool On = true; public RegistryKey Root; }
        const string approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
        static List<Start> Starts()
        {
            var o = new List<Start>(); foreach (var w in new[] { Tuple.Create(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "Run"), Tuple.Create(Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Run", "Run"), Tuple.Create(Registry.LocalMachine, @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Run32") })
                using (var k = w.Item1.OpenSubKey(w.Item2)) if (k != null) foreach (var n in k.GetValueNames().Where(n => n.Length > 0)) o.Add(new Start { Name = n, Line = Convert.ToString(k.GetValue(n)), List = w.Item3, Root = w.Item1 });
            foreach (var w in new[] { Tuple.Create(Registry.CurrentUser, Environment.SpecialFolder.Startup), Tuple.Create(Registry.LocalMachine, Environment.SpecialFolder.CommonStartup) }) { string dir = Environment.GetFolderPath(w.Item2); if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir).Where(f => !f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase))) o.Add(new Start { Name = Path.GetFileName(f), Line = Aim(f), List = "StartupFolder", Root = w.Item1 }); }
            foreach (var s in o) using (var k = s.Root.OpenSubKey(approved + s.List)) { var b = k == null ? null : k.GetValue(s.Name) as byte[]; s.On = b == null || b.Length == 0 || (b[0] & 1) == 0; } return o;
        }

        /// <summary>Where a shortcut leads.</summary>
        static string Aim(string link)
        {
            if (!link.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return link; string to = null; var t = new Thread(() => { try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); to = sh.CreateShortcut(link).TargetPath; } catch (COMException) { } catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(1500); return string.IsNullOrEmpty(to) ? link : to;
        }

        public static Stock Startup()
        {
            var all = Starts(); var o = new StringBuilder(); foreach (var s in all.OrderByDescending(s => s.On).ThenBy(s => s.Name)) { string file = File1(s.Line), is1 = Is(file); o.Append(s.Name).Append(" | ").Append(s.On ? "开着" : "已经关了").Append(" | ").Append(is1.Length > 0 ? is1 : "没写是谁家的").Append(" | ").Append(Yanzi.Scene.Cut(s.Line ?? "", 160)).Append(file.IndexOf('\\') > 0 && !System.IO.File.Exists(file) ? " | 【程序已经不在了】" : "").Append('\n'); }
            return new Stock { Title = "开机自己启动的软件：开着 " + all.Count(s => s.On) + " 个，已经关掉 " + all.Count(s => !s.On) + " 个。每行是 名字 | 开没开 | 是什么 | 命令。和任务管理器「启动应用」里是同一张表。要关就写 autostart off 名字, 名字", Text = all.Count == 0 ? "（一个都没有）" : o.ToString() };
        }

        /// <summary>Keeps programs from starting with Windows, or lets them again, the way the Task Manager does it. The programs stay. What was there is written down for Undo.</summary>
        public static string Set(List<string> names, bool on)
        {
            var all = Starts(); var done = new List<string>(); foreach (var s in all.Where(s => names.Contains(s.Name, StringComparer.OrdinalIgnoreCase) && s.On != on))
            {
                string at = approved + s.List, name = s.Name; var root = s.Root; object was; try { using (var k = root.CreateSubKey(at)) { was = k.GetValue(name); var b = new byte[12]; b[0] = (byte)(on ? 2 : 3); if (!on) BitConverter.GetBytes(DateTime.Now.ToFileTime()).CopyTo(b, 4); k.SetValue(name, b, RegistryValueKind.Binary); } } catch (UnauthorizedAccessException) { throw new Miss("「" + name + "」是给所有用户装的，要管理员才能改。请他右键开始按钮 → 任务管理器 → 启动应用，自己关" + (done.Count > 0 ? "。这几个已经关了：" + string.Join("、", done) : "")); }
                Undo.Did(name + " 的开机启动", () => { using (var k = root.CreateSubKey(at)) { if (was == null) k.DeleteValue(name, false); else k.SetValue(name, was, RegistryValueKind.Binary); } return true; }); done.Add(name);
            }
            if (done.Count == 0) throw new Miss("没有要改的：" + string.Join("、", names) + "。现在开着的有：" + string.Join("、", all.Where(s => s.On).Select(s => s.Name))); return (on ? "又会随开机启动了：" : "下次开机就不自己启动了：") + string.Join("、", done);
        }
        /// <summary>The names in the list that are meant, for the question that comes before.</summary>
        public static List<string> Meant(string said) { var all = Starts().Select(s => s.Name).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(n => n.Length).ToList(); var o = new List<string>(); foreach (var n in all) { int at = said.IndexOf(n, StringComparison.OrdinalIgnoreCase); if (at < 0) continue; o.Add(n); said = said.Remove(at, n.Length); } return o; }

        static string Of(int pid) { IntPtr h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return ""; try { var s = new StringBuilder(600); int n = 600; return QueryFullProcessImageName(h, 0, s, ref n) ? s.ToString() : ""; } finally { CloseHandle(h); } }

        [StructLayout(LayoutKind.Sequential)] struct Used { public uint Size, Faults; public UIntPtr Peak, Set, A, B, C, D, Page, PeakPage, Private, Own; public ulong Shared; }
        [DllImport("kernel32.dll")] static extern bool K32GetProcessMemoryInfo(IntPtr process, ref Used used, uint size);
        /// <summary>The memory a program really holds: the number that stands in the Task Manager. What it has only reserved is often several times as much.</summary>
        static long Held(Process p) { try { var u = new Used { Size = (uint)Marshal.SizeOf(typeof(Used)) }; if (K32GetProcessMemoryInfo(p.Handle, ref u, u.Size) && u.Own.ToUInt64() > 0) return (long)u.Own.ToUInt64(); } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { } return p.WorkingSet64; }

        public static Stock Running()
        {
            Func<Dictionary<int, double>> spent = () => { var d = new Dictionary<int, double>(); foreach (var p in Process.GetProcesses()) using (p) try { d[p.Id] = p.TotalProcessorTime.TotalMilliseconds; } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { } return d; };
            long i0, k0, u0, i1, k1, u1; GetSystemTimes(out i0, out k0, out u0); var was = spent(); long t = Clock.Ms; Thread.Sleep(600); var now = spent(); double took = Clock.Ms - t; GetSystemTimes(out i1, out k1, out u1); double all = k1 - k0 + u1 - u0, busy = all <= 0 ? 0 : (all - (i1 - i0)) * 100 / all; var m = new MEMORY(); GlobalMemoryStatusEx(m);
            var l = new List<Tuple<string, string, long, double, bool>>(); foreach (var p in Process.GetProcesses()) using (p) try { double a, b; double share = now.TryGetValue(p.Id, out a) && was.TryGetValue(p.Id, out b) ? (a - b) / took / Environment.ProcessorCount * 100 : 0; l.Add(Tuple.Create(p.ProcessName, Of(p.Id), Held(p), Math.Max(0, share), p.MainWindowHandle != IntPtr.Zero)); } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
            string self; using (var me = Process.GetCurrentProcess()) self = me.ProcessName; var groups = l.Where(x => x.Item1 != "Idle" && x.Item1 != self).GroupBy(x => x.Item1, StringComparer.OrdinalIgnoreCase).Select(g => new { g.Key, n = g.Count(), size = g.Sum(x => x.Item3), cpu = g.Sum(x => x.Item4), file = g.Select(x => x.Item2).FirstOrDefault(x => x.Length > 0) ?? "", open = g.Any(x => x.Item5) }).ToList(); var top = groups.OrderByDescending(g => g.size).Take(22).Union(groups.Where(g => g.cpu >= 1).OrderByDescending(g => g.cpu).Take(8)).ToList();
            var o = new StringBuilder(); foreach (var g in top) { string is1 = g.Key == "Memory Compression" ? "Windows 把不常用的内存压起来省地方，平时就有，不是毛病" : g.file.Length > 0 ? Is(g.file) : ""; o.Append(g.Key).Append(" | ").Append(is1.Length > 0 ? is1 : "—").Append(" | 内存 ").Append(Big(g.size)).Append(" | 处理器 ").Append(g.cpu.ToString("0.0")).Append("% | ").Append(g.n).Append(" 个进程 | ").Append(g.open ? "开着窗口" : "在后台").Append('\n'); }
            var s = new Stock { Title = "正在运行的程序，按内存从大到小（一共 " + l.Count + " 个进程，这里是最大的 " + top.Count + " 种）。每行是 名字 | 是什么 | 内存 | 处理器 | 进程数 | 有没有窗口", Text = o.ToString() }; s.Sure.Add("处理器一共用了 " + busy.ToString("0") + "%（只看了刚才半秒多），" + (busy >= 85 ? "几乎用满了，会卡" : busy >= 60 ? "偏忙" : "不忙")); s.Sure.Add("内存一共 " + Big(m.total) + "，用了 " + m.load + "%，还剩 " + Big(m.free) + "，" + (m.load >= 90 ? "快满了，会卡" : m.load >= 80 ? "偏紧" : "不算满，不是内存不够")); s.Sure.Add(Awake());
            foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady)) s.Sure.Add(d.Name + " 还剩 " + Big(d.AvailableFreeSpace) + "，一共 " + Big(d.TotalSize) + (Spins(d.Name[0]) == true ? "，是机械硬盘" : "")); return s;
        }

        public static Stock Installed()
        {
            var l = new Dictionary<string, Tuple<string, string, string, long>>(StringComparer.OrdinalIgnoreCase); foreach (var w in new[] { Tuple.Create(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"), Tuple.Create(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"), Tuple.Create(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Uninstall") })
                using (var k = w.Item1.OpenSubKey(w.Item2)) if (k != null) foreach (var n in k.GetSubKeyNames()) try { using (var x = k.OpenSubKey(n)) { string name = x == null ? null : x.GetValue("DisplayName") as string; if (string.IsNullOrWhiteSpace(name) || Convert.ToString(x.GetValue("SystemComponent")) == "1" || x.GetValue("ParentKeyName") != null || Regex.IsMatch(name, @"\bKB\d{6}")) continue; long size; long.TryParse(Convert.ToString(x.GetValue("EstimatedSize")), out size); l[name.Trim()] = Tuple.Create(Convert.ToString(x.GetValue("DisplayVersion")), Convert.ToString(x.GetValue("Publisher")), Regex.Replace(Convert.ToString(x.GetValue("InstallDate")), @"^(\d{4})(\d\d)(\d\d)$", "$1-$2-$3"), size * 1024); } } catch (System.Security.SecurityException) { }
            var o = new StringBuilder(); foreach (var x in l.OrderByDescending(x => x.Value.Item4).Take(150)) o.Append(x.Key).Append(" | ").Append(x.Value.Item1).Append(" | ").Append(x.Value.Item2).Append(" | 装于 ").Append(x.Value.Item3.Length > 0 ? x.Value.Item3 : "不清楚").Append(" | ").Append(x.Value.Item4 > 0 ? Big(x.Value.Item4) : "没写大小").Append('\n'); return new Stock { Title = "装着的软件，按大小从大到小，一共 " + l.Count + " 个。每行是 名字 | 版本 | 出自 | 装的日子 | 大小。应用商店里装的不在这张表里", Text = o.ToString() };
        }

        public static Stock Network()
        {
            var o = new StringBuilder(); var s = new Stock { Title = "网络（刚刚试过的）" }; var gates = new List<string>(); foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel))
            {
                if (n.OperationalStatus != OperationalStatus.Up) { if (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || n.NetworkInterfaceType == NetworkInterfaceType.Ethernet) o.Append(n.Name).Append(" | 没有连上\n"); continue; } var ip = n.GetIPProperties(); var mine = ip.UnicastAddresses.Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork).Select(a => a.Address.ToString()).ToList(); var gate = ip.GatewayAddresses.Select(g => g.Address).Where(a => a.AddressFamily == AddressFamily.InterNetwork).Select(a => a.ToString()).ToList(); gates.AddRange(gate);
                o.Append(n.Name).Append(" | ").Append(n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "无线" : "有线").Append("，连着，").Append(n.Speed > 0 ? n.Speed / 1000000 + " Mbps" : "").Append(" | 地址 ").Append(string.Join("、", mine)).Append(" | 网关 ").Append(gate.Count > 0 ? string.Join("、", gate) : "没有").Append(" | DNS ").Append(string.Join("、", ip.DnsAddresses.Where(a => a.AddressFamily == AddressFamily.InterNetwork))).Append('\n'); if (mine.Any(a => a.StartsWith("169.254.", StringComparison.Ordinal))) s.Sure.Add(n.Name + " 没有拿到地址（169.254 开头），多半是路由器没分配");
            }
            Func<string, int, string> reach = (host, port) => { long t = Clock.Ms; try { using (var c = new TcpClient()) return c.ConnectAsync(host, port).Wait(2500) ? (Clock.Ms - t) + " 毫秒" : null; } catch (AggregateException) { return null; } }; Func<string, string> ping = host => { try { using (var p = new Ping()) { var r = p.Send(host, 1500); return r.Status == IPStatus.Success ? r.RoundtripTime + " 毫秒" : null; } } catch (PingException) { return null; } };
            string proxy = null; if (Value(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Internet Settings", "ProxyEnable") == "1") proxy = Value(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Internet Settings", "ProxyServer"); var at = proxy == null ? null : Regex.Match(proxy, @"(?:https?=)?([\w.\-]+):(\d{2,5})");
            var near = Task.Run(() => gates.Count == 0 ? null : ping(gates[0])); var name = Task.Run(() => { long t = Clock.Ms; try { return System.Net.Dns.GetHostAddressesAsync("www.baidu.com").Wait(2500) ? (Clock.Ms - t) + " 毫秒" : null; } catch (AggregateException) { return null; } }); var far = Task.Run(() => reach("www.baidu.com", 443)); var bare = Task.Run(() => reach("223.5.5.5", 53)); var relay = Task.Run(() => at == null || !at.Success ? null : reach(at.Groups[1].Value, int.Parse(at.Groups[2].Value))); Task.WaitAll(near, name, far, bare, relay);
            s.Sure.Add(gates.Count == 0 ? "没有网关：没连上路由器，或者没拿到地址" : near.Result != null ? "路由器（" + gates[0] + "）通，" + near.Result : "路由器（" + gates[0] + "）不回 ping，有的路由器和云电脑本来就不回"); s.Sure.Add(bare.Result != null ? "外网通，连 223.5.5.5 用了 " + bare.Result : "外网不通：连 223.5.5.5 没有回应"); s.Sure.Add(name.Result != null ? "网址能解析，用了 " + name.Result : "网址解析不了：DNS 有问题"); s.Sure.Add(far.Result != null ? "www.baidu.com 连得上，" + far.Result : "www.baidu.com 连不上"); s.Sure.Add(proxy == null ? "没有开代理" : "开着代理 " + proxy + (relay.Result == null && at != null && at.Success ? "，可是那个地址没有程序在听：网页会全都打不开，关掉代理就好" : "，那边有回应")); s.Text = o.ToString(); return s;
        }

        static readonly Regex inner = new Regex(@"^\.(?:lnk|url|tmp|dat|db|db-\w+|sqlite\w*|log|ini|lock|cache|crdownload|part)$", RegexOptions.IgnoreCase), theirs = new Regex(@"^(?:node_modules|xwechat_files|WeChat Files|Tencent Files|WXWork|DingTalk|obj|bin|dist|__pycache__|AppData)$", RegexOptions.IgnoreCase);       // what programs keep for themselves
        /// <summary>The files that were changed or opened last, wherever they are among the person's own folders.</summary>
        public static Stock Recent()
        {
            var got = new Dictionary<string, Tuple<DateTime, string>>(StringComparer.OrdinalIgnoreCase); long until = Clock.Ms + 1500; string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); Action<string, int> walk = null; walk = (dir, deep) =>
            {
                if (Clock.Ms > until) return; try { foreach (var f in new DirectoryInfo(dir).EnumerateFiles()) if (f.Extension.Length > 1 && !inner.IsMatch(f.Extension) && (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && f.LastWriteTime > DateTime.Now.AddDays(-60)) got[f.FullName] = Tuple.Create(f.LastWriteTime > f.CreationTime ? f.LastWriteTime : f.CreationTime, Stuff.Told(f.Length)); if (deep > 0) foreach (var d in new DirectoryInfo(dir).EnumerateDirectories()) if ((d.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) == 0 && !d.Name.StartsWith(".", StringComparison.Ordinal) && !theirs.IsMatch(d.Name)) walk(d.FullName, deep - 1); } catch (UnauthorizedAccessException) { } catch (IOException) { }
            };
            foreach (var d in new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Path.Combine(home, "Downloads"), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) }) if (Directory.Exists(d)) walk(d, 3);
            var opened = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase); string links = Environment.GetFolderPath(Environment.SpecialFolder.Recent); if (Directory.Exists(links)) { var newest = new DirectoryInfo(links).GetFiles("*.lnk").OrderByDescending(f => f.LastWriteTime).Take(60).ToList(); var t = new Thread(() => { try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); foreach (var f in newest) { string to = sh.CreateShortcut(f.FullName).TargetPath; if (!string.IsNullOrEmpty(to) && System.IO.File.Exists(to)) lock (opened) if (!opened.ContainsKey(to)) opened[to] = f.LastWriteTime; } } catch (COMException) { } catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { } }); t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(1800); }
            Dictionary<string, DateTime> seen; lock (opened) seen = new Dictionary<string, DateTime>(opened, StringComparer.OrdinalIgnoreCase); foreach (var x in seen) if (!got.ContainsKey(x.Key)) try { got[x.Key] = Tuple.Create(System.IO.File.GetLastWriteTime(x.Key), Stuff.Told(new FileInfo(x.Key).Length)); } catch (IOException) { }
            Func<string, DateTime> when = p => { DateTime d; return seen.TryGetValue(p, out d) && d > got[p].Item1 ? d : got[p].Item1; }; var l = got.Keys.OrderByDescending(when).Take(70).ToList(); return new Stock { Title = "最近用过的文件，新的在前（桌面、下载、文档、图片里 60 天内的，加上最近打开过的）。每行是 时间 | 做了什么 | 大小 | 路径", Text = l.Count == 0 ? "（一个都没有）" : string.Join("\n", l.Select(p => when(p).ToString("M月d日 HH:mm") + " | " + (seen.ContainsKey(p) && seen[p] >= got[p].Item1 ? "打开过" : "改过或新存的") + " | " + got[p].Item2 + " | " + p)) };
        }
    }
}
