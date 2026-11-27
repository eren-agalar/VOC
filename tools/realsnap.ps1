# Geliştirme yardımcısı: VOC'u en üstte açar, pencere alanının gerçek ekran görüntüsünü alır ve kapatır.
# Kullanım: powershell -File tools/realsnap.ps1 -Out shot.png [-Delay 3] [-Page LiveTvPage] [-Theme Dark] [-Arg dosya] [-Keys "F"]
param([string]$Out, [double]$Delay = 3, [string]$Page = "", [string]$Theme = "", [string]$Arg = "", [string]$Keys = "")
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class W32 {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
}
"@
[W32]::SetProcessDPIAware() | Out-Null
$exe = Join-Path $PSScriptRoot "..\src\VOC\bin\Debug\net10.0-windows\VOC.exe"
$env:VOC_TOPMOST = "1"; $env:VOC_SNAPSHOT_PAGE = $Page; $env:VOC_SNAPSHOT_THEME = $Theme
$p = if ($Arg) { Start-Process $exe -ArgumentList "`"$Arg`"" -PassThru } else { Start-Process $exe -PassThru }
Start-Sleep -Milliseconds 1500
$p.Refresh()
[W32]::SetForegroundWindow($p.MainWindowHandle) | Out-Null
if ($Keys) { Start-Sleep -Milliseconds 800; [System.Windows.Forms.SendKeys]::SendWait($Keys) }
Start-Sleep -Milliseconds ([int]($Delay * 1000))
$p.Refresh()
$r = New-Object W32+RECT
[W32]::GetWindowRect($p.MainWindowHandle, [ref]$r) | Out-Null
$w = $r.R - $r.L; $h = $r.B - $r.T
$bmp = New-Object System.Drawing.Bitmap $w, $h
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size)
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
Stop-Process -Id $p.Id -Force
"saved $w x $h"
