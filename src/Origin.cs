using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace Yanzi
{
    /// <summary>Where a file came from, and who answers for it: what Windows wrote down when it was downloaded, and whether the signature in it is a true one. Nothing is started and nothing is asked over the network.</summary>
    static class Origin
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint how, uint flags, IntPtr like);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Named { public int Size; public string Path; public IntPtr Handle, Known; }
        [StructLayout(LayoutKind.Sequential)] struct Asked { public int Size; public IntPtr Policy, Sip; public int Ui, Revoked, Choice; public IntPtr File; public int Action; public IntPtr State, Url; public int Flags, Context; public IntPtr Settings; }
        [DllImport("wintrust.dll")] static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref Asked data);

        /// <summary>The address it was downloaded from, and the page on which that stood. Null when Windows has noted nothing.</summary>
        public static string From(string path)
        {
            using (var h = CreateFile(path + ":Zone.Identifier", 0x80000000, 7, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) return null; string s; try { using (var f = new FileStream(h, FileAccess.Read)) { var b = new byte[4000]; int n = f.Read(b, 0, b.Length); s = Encoding.UTF8.GetString(b, 0, n); } } catch (IOException) { return null; }
                if (!Regex.IsMatch(s, @"ZoneId\s*=\s*[34]")) return null; string at = Address(s, "HostUrl"), page = Address(s, "ReferrerUrl"); return "是从网上下载来的" + (at != null ? "，来自 " + at : "") + (page != null && page != at ? (at != null ? "，下载的那个页面是 " : "，下载的页面是 ") + page : "");
            }
        }
        static string Address(string s, string name) { var m = Regex.Match(s, name + @"\s*=\s*(https?://\S+)"); if (!m.Success) return null; Uri u; return Uri.TryCreate(m.Groups[1].Value, UriKind.Absolute, out u) ? u.Host + (u.AbsolutePath.Length > 1 && u.AbsolutePath.Length < 60 ? u.AbsolutePath : "") : null; }

        /// <summary>Who signed it, and whether that holds.</summary>
        public static string Signed(string path)
        {
            var file = new Named { Size = Marshal.SizeOf(typeof(Named)), Path = path }; IntPtr p = Marshal.AllocHGlobal(file.Size); int said; try { Marshal.StructureToPtr(file, p, false); var way = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); var d = new Asked { Ui = 2, Choice = 1, File = p, Flags = 0x1010 }; d.Size = Marshal.SizeOf(typeof(Asked)); said = WinVerifyTrust(new IntPtr(-1), ref way, ref d); } finally { Marshal.DestroyStructure(p, typeof(Named)); Marshal.FreeHGlobal(p); }
            string who = null; try { who = new X509Certificate2(X509Certificate.CreateFromSignedFile(path)).GetNameInfo(X509NameType.SimpleName, false); } catch (CryptographicException) { }
            if (said == 0) return "有真的数字签名，签的是「" + (who ?? "不知道是谁") + "」"; if (unchecked((uint)said) == 0x800B0100 && who == null) return path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase) ? null : "没有数字签名，不知道是谁做的。大公司的安装包都有自己的签名"; if (unchecked((uint)said) == 0x80096010) return "数字签名对不上：签名写的是「" + who + "」，可文件后来被人改过，不能信"; return "数字签名不被这台电脑承认" + (who == null ? "" : "，写的是「" + who + "」");
        }
    }
}
