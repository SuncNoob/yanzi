# build.ps1: makes yanzi.exe with the C# compiler that ships in Windows. Nothing is downloaded or installed.
$ErrorActionPreference = 'Stop'; $here = Split-Path -Parent $MyInvocation.MyCommand.Path; $uia = Join-Path $here 'UIA.dll'
if (-not (Test-Path $uia)) {
  # Windows describes its accessibility interface in a type library; this turns that into something the compiler can use.
  Add-Type -TypeDefinition @'
using System; using System.Reflection; using System.Reflection.Emit; using System.Runtime.InteropServices; using System.Runtime.InteropServices.ComTypes;
public class YanziImport : ITypeLibImporterNotifySink {
  [DllImport("oleaut32.dll", CharSet=CharSet.Unicode, PreserveSig=false)] static extern void LoadTypeLibEx(string f, int kind, out ITypeLib lib);
  public void ReportEvent(ImporterEventKind k, int c, string m) {}
  public Assembly ResolveRef(object lib) { return null; }
  public static void Go(string tlb, string dir) { ITypeLib lib; LoadTypeLibEx(tlb, 2, out lib); Environment.CurrentDirectory = dir;
    new TypeLibConverter().ConvertTypeLibToAssembly(lib, System.IO.Path.Combine(dir, "UIA.dll"), 0, new YanziImport(), null, null, "UIAutomationClient", null).Save("UIA.dll"); }
}
'@
  [YanziImport]::Go("$env:WINDIR\System32\UIAutomationCore.dll", $here)
}
$csc = (Get-ChildItem "$env:WINDIR\Microsoft.NET\Framework64\v4*\csc.exe" | Select-Object -Last 1).FullName; $wpf = Join-Path (Split-Path $csc) 'WPF'
$icon = @(if (Test-Path "$here\yanzi.ico") { "/win32icon:$here\yanzi.ico" }); $out = & $csc /nologo /target:winexe $icon /platform:x64 /optimize+ /unsafe+ /codepage:65001 /utf8output "/win32manifest:$here\yanzi.manifest" "/out:$here\yanzi.new.exe" "/link:$uia" /r:System.dll /r:System.Core.dll /r:Microsoft.CSharp.dll /r:System.Drawing.dll /r:System.Data.dll /r:System.Xml.dll "/r:$wpf\PresentationCore.dll" "/r:$wpf\WindowsBase.dll" "/r:$(Split-Path $csc)\System.Xaml.dll" /r:System.Windows.Forms.dll /r:System.Net.Http.dll /r:System.ServiceProcess.dll /r:System.Web.Extensions.dll /r:System.Security.dll /r:System.Data.dll /r:System.Data.DataSetExtensions.dll /r:System.Xml.dll /r:Accessibility.dll /r:System.IO.Compression.dll "/r:$(Split-Path $csc)\System.Runtime.dll" "/r:$(Split-Path $csc)\System.Runtime.InteropServices.WindowsRuntime.dll" "/r:$(Split-Path $csc)\System.Runtime.WindowsRuntime.dll" "/r:$env:WINDIR\System32\WinMetadata\Windows.Foundation.winmd" "/r:$env:WINDIR\System32\WinMetadata\Windows.Media.winmd" "/r:$env:WINDIR\System32\WinMetadata\Windows.Storage.winmd" "/r:$env:WINDIR\System32\WinMetadata\Windows.Data.winmd" "/r:$env:WINDIR\System32\WinMetadata\Windows.UI.winmd" "/r:$env:WINDIR\System32\WinMetadata\Windows.Graphics.winmd" "/r:$env:WINDIR\System32\WinMetadata\Windows.Globalization.winmd" "$here\src\*.cs" 2>&1
$out | Where-Object { $_ -match 'error|warning' } | Select-Object -First 25
if ($LASTEXITCODE -ne 0) { "build failed"; exit 1 }
Move-Item -Force "$here\yanzi.new.exe" "$here\yanzi.exe"; "built $((Get-Item "$here\yanzi.exe").Length) bytes"
