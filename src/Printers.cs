using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Yanzi
{
    /// <summary>The printers this computer knows: which one is used when nothing is said, what is wrong with each, and what is still waiting in front of it. Read and put right without the settings.</summary>
    static class Printers
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct ONE { public string Server, Name, Share, Port, Driver, Comment, Place; public IntPtr Mode; public string Between, Processor, Kind, More; public IntPtr Rights; public uint Is, First, Usual, From, Until, State, Waiting, Speed; }
        [StructLayout(LayoutKind.Sequential)] struct WHEN { public ushort Year, Month, Week, Day, Hour, Minute, Second, Milli; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct JOB { public uint Id; public string Printer, Machine, User, Paper, Kind, Said; public uint State, First, Place, Pages, Printed; public WHEN Since; }
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool EnumPrinters(int which, string name, int level, IntPtr to, int room, out int need, out int n);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool EnumJobs(IntPtr printer, int from, int most, int level, IntPtr to, int room, out int need, out int n);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool OpenPrinter(string name, out IntPtr printer, IntPtr how);
        [DllImport("winspool.drv")] static extern bool ClosePrinter(IntPtr printer);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode)] static extern bool GetDefaultPrinter(StringBuilder name, ref int room);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetDefaultPrinter(string name);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetJob(IntPtr printer, uint id, int level, IntPtr job, int what);
        [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetPrinter(IntPtr printer, int level, IntPtr to, int what);

        static List<ONE> All() { int need, n; EnumPrinters(6, null, 2, IntPtr.Zero, 0, out need, out n); var o = new List<ONE>(); if (need == 0) return o; IntPtr p = Marshal.AllocHGlobal(need); try { if (EnumPrinters(6, null, 2, p, need, out need, out n)) for (int i = 0; i < n; i++) o.Add((ONE)Marshal.PtrToStructure(p + i * Marshal.SizeOf(typeof(ONE)), typeof(ONE))); return o; } finally { Marshal.FreeHGlobal(p); } }
        static List<JOB> Jobs(string name) { var o = new List<JOB>(); IntPtr h; if (!OpenPrinter(name, out h, IntPtr.Zero)) return o; try { int need, n; EnumJobs(h, 0, 200, 1, IntPtr.Zero, 0, out need, out n); if (need == 0) return o; IntPtr p = Marshal.AllocHGlobal(need); try { if (EnumJobs(h, 0, 200, 1, p, need, out need, out n)) for (int i = 0; i < n; i++) o.Add((JOB)Marshal.PtrToStructure(p + i * Marshal.SizeOf(typeof(JOB)), typeof(JOB))); return o; } finally { Marshal.FreeHGlobal(p); } } finally { ClosePrinter(h); } }
        static string Usual() { int n = 0; GetDefaultPrinter(null, ref n); if (n == 0) return null; var b = new StringBuilder(n); return GetDefaultPrinter(b, ref n) ? b.ToString() : null; }
        static string Wrong(ONE p) { var o = new List<string>(); foreach (var x in new[] { Tuple.Create(1u, "被暂停了"), Tuple.Create(2u, "报错"), Tuple.Create(8u, "卡纸"), Tuple.Create(0x10u, "缺纸"), Tuple.Create(0x40u, "纸有问题"), Tuple.Create(0x80u, "脱机"), Tuple.Create(0x1000u, "连不上"), Tuple.Create(0x20000u, "墨粉快没了"), Tuple.Create(0x40000u, "没有墨粉了"), Tuple.Create(0x100000u, "要人去机器那边处理"), Tuple.Create(0x400000u, "盖子开着") }) if ((p.State & x.Item1) != 0) o.Add(x.Item2); if ((p.Is & 0x400) != 0) o.Add("设成了「脱机使用」，这样什么都不会印"); return string.Join("、", o); }
        static readonly Regex paperless = new Regex("PDF|XPS|OneNote|Fax|传真|Root Print|导出", RegexOptions.IgnoreCase);

        public static Stock State()
        {
            var s = new Stock { Title = "这台电脑的打印机（刚刚从系统里读的）" }; var o = new StringBuilder(); try { using (var c = new System.ServiceProcess.ServiceController("Spooler")) if (c.Status != System.ServiceProcess.ServiceControllerStatus.Running) { s.Sure.Add("Windows 的打印服务（Print Spooler）没有在运行，所以什么都印不出来，也看不到打印机。要管理员在「服务」里启动它"); s.Text = "打印服务没有运行"; return s; } } catch (InvalidOperationException) { }
            var all = All(); string usual = Usual(); foreach (var p in all)
            {
                string wrong = Wrong(p); var jobs = Jobs(p.Name); o.Append(p.Name).Append(p.Name == usual ? " | 默认的" : " | ").Append(" | ").Append(paperless.IsMatch(p.Name) ? "不是真的打印机，只存成文件" : "接在 " + p.Port).Append(" | ").Append(wrong.Length > 0 ? wrong : "没有报错").Append(" | 排着 ").Append(jobs.Count).Append(" 份\n");
                foreach (var j in jobs.Take(8)) { DateTime t; try { t = new DateTime(j.Since.Year, j.Since.Month, j.Since.Day, j.Since.Hour, j.Since.Minute, 0, DateTimeKind.Utc).ToLocalTime(); } catch (ArgumentException) { t = DateTime.Now; } o.Append("  排着：").Append(j.Paper).Append(" | ").Append(j.User).Append(" | ").Append(t.ToString("M月d日 HH:mm")).Append(" 发的 | ").Append(!string.IsNullOrEmpty(j.Said) ? j.Said : (j.State & 2) != 0 ? "报错" : (j.State & 1) != 0 ? "被暂停" : (j.State & 0x10) != 0 ? "正在印" : "等着").Append('\n'); }
                if (wrong.Length > 0) s.Sure.Add("「" + p.Name + "」" + wrong); if (jobs.Count > 0) s.Sure.Add("「" + p.Name + "」前面排着 " + jobs.Count + " 份没印出来的，头一份是「" + jobs[0].Paper + "」。头一份卡住，后面的都出不来：写 printer 清空 " + p.Name);
            }
            var real = all.Where(p => !paperless.IsMatch(p.Name)).ToList(); if (all.Count == 0) s.Sure.Add("一台打印机都没有装"); else if (real.Count == 0) s.Sure.Add("装着的 " + all.Count + " 个都只是存成文件的，没有一台真的打印机。要先把打印机接上、加进来"); else if (usual != null && paperless.IsMatch(usual)) s.Sure.Add("默认的是「" + usual + "」，它只存文件不出纸，所以点打印没有纸出来。改过来写 printer 默认 " + real[0].Name);
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Windows")) if (k != null && Convert.ToString(k.GetValue("LegacyDefaultPrinterMode")) == "0") s.Sure.Add("Windows 现在自己换默认打印机（总是上次用过的那台）。用 printer 默认 定下来以后就不会再变"); s.Text = o.ToString(); return s;
        }
        static ONE Meant(string name) { var all = All(); name = name.Trim().Trim('「', '」', '"'); var hit = all.Where(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).Concat(all.Where(p => name.Length > 1 && p.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)).ToList(); if (hit.Count == 0) throw new Miss("没有叫「" + name + "」的打印机。有的是：" + string.Join("、", all.Select(p => p.Name))); return hit[0]; }
        /// <summary>How many papers wait, for the question that comes before they are thrown away.</summary>
        public static string Waiting(string name) { var p = Meant(name); var j = Jobs(p.Name); return j.Count == 0 ? null : p.Name + "|" + string.Join("、", j.Take(6).Select(x => x.Paper)) + (j.Count > 6 ? " 等" : "") + "|" + j.Count; }
        /// <summary>默认 某台, 清空 某台, 恢复 某台.</summary>
        public static string Do(string what, string name)
        {
            var p = Meant(name); if (what == "默认") { string was = Usual(); object mode; using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Windows")) { mode = k.GetValue("LegacyDefaultPrinterMode"); k.SetValue("LegacyDefaultPrinterMode", 1, RegistryValueKind.DWord); } if (!SetDefaultPrinter(p.Name) || Usual() != p.Name) throw new Miss("没有改成：Windows 不让设「" + p.Name + "」"); Undo.Did("默认打印机", () => { if (mode != null) using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Windows")) k.SetValue("LegacyDefaultPrinterMode", mode, RegistryValueKind.DWord); return was == null || SetDefaultPrinter(was); }); return "默认打印机现在是「" + p.Name + "」" + (was == null || was == p.Name ? "" : "，原来是「" + was + "」"); }
            IntPtr h; if (!OpenPrinter(p.Name, out h, IntPtr.Zero)) throw new Miss("打不开「" + p.Name + "」"); try
            {
                if (what == "清空") { var l = Jobs(p.Name); foreach (var j in l) SetJob(h, j.Id, 0, IntPtr.Zero, 5); for (long t = Clock.Ms; Jobs(p.Name).Count > 0 && Clock.Ms - t < 4000; ) System.Threading.Thread.Sleep(150); var left = Jobs(p.Name); if (left.Count > 0) throw new Miss("还有 " + left.Count + " 份删不掉（" + string.Join("、", left.Take(4).Select(j => j.Paper)) + "）：是别人发的，或者卡在打印服务里。要管理员重新启动 Print Spooler 服务，或者重启电脑"); return "清掉了 " + l.Count + " 份，现在前面没有排着的了。要印的重新点一次打印"; }
                if (!SetPrinter(h, 0, IntPtr.Zero, 2)) throw new Miss("恢复不了，要管理员才行"); return "「" + p.Name + "」接着印了";
            } finally { ClosePrinter(h); }
        }
    }
}
