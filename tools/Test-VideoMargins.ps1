# PowerShell 7 ve FFmpeg. Gerçek masaüstü piksellerini ölçer, test penceresini örtmeyin.
param([Parameter(Mandatory)][string]$Exe, [switch]$Light)
$ErrorActionPreference = 'Stop'
$folder = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ('voc-bars-' + [guid]::NewGuid()))
$clip = Join-Path $folder '16-9.mp4'
& ffmpeg -hide_banner -loglevel error -f lavfi -i 'color=c=0x18cd5a:s=1280x720:r=24:d=15' -c:v libx264 -preset ultrafast -threads 2 $clip
if ($LASTEXITCODE -ne 0) { throw 'Test videosu oluşturulamadı.' }

if (!('VocBars' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class VocBars {
    struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, int flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] static extern int GetPixel(IntPtr dc, int x, int y);
    public static void Resize(IntPtr window, int width, int height) {
        if (!SetWindowPos(window, IntPtr.Zero, 0, 0, width, height, 0x16)) throw new Exception("Pencere boyutlandırılamadı.");
    }
    public static int NonBlack(IntPtr window) {
        if (!GetWindowRect(window, out Rect r)) throw new Exception("Pencere bulunamadı.");
        int w=r.Right-r.Left, h=r.Bottom-r.Top, failures=0;
        var dc=GetDC(IntPtr.Zero);
        try {
            int center=GetPixel(dc, r.Left+w/2, r.Top+h/2);
            if ((center&255)>65 || ((center>>8)&255)<150 || ((center>>16)&255)>140)
                throw new Exception("Ortada yeşil video görünmüyor.");
            bool wide=w*9>h*16;
            int padding=wide ? (w-h*16/9)/2 : (h-w*9/16)/2;
            if (padding<16) throw new Exception("Test için yeterli kenar boşluğu yok.");
            foreach (int offset in new[]{7,padding/2,padding-5}) {
                for (int i=1;i<=19;i++) {
                    int x=r.Left+w*i/20, y=r.Top+h*i/20;
                    if (GetPixel(dc,wide ? r.Left+offset : x,wide ? y : r.Top+offset)!=0) failures++;
                    if (GetPixel(dc,wide ? r.Right-1-offset : x,wide ? y : r.Bottom-1-offset)!=0) failures++;
                }
            }
            return failures;
        } finally { ReleaseDC(IntPtr.Zero,dc); }
    }
}
'@
}
$start = [Diagnostics.ProcessStartInfo]::new((Resolve-Path -LiteralPath $Exe).Path)
$start.UseShellExecute = $false
$start.Environment['VOC_DATA_DIR'] = $folder.FullName
$start.Environment['VOC_TOPMOST'] = '1'
$start.Environment['VOC_NO_UPDATE'] = '1'
$start.Environment['VOC_SNAPSHOT_THEME'] = if ($Light) { 'Light' } else { 'Dark' }
$start.ArgumentList.Add($clip)
$app = [Diagnostics.Process]::Start($start)
try {
    if (!$app.WaitForInputIdle(15000)) { throw 'Oynatıcı açılmadı.' }
    Start-Sleep -Milliseconds 2100
    $app.Refresh()
    $hwnd = $app.MainWindowHandle
    $failed = 0
    foreach ($size in @(@(0,0), @(900,740), @(1320,600), @(1280,780))) {
        if ($size[0]) {
            [VocBars]::Resize($hwnd,$size[0],$size[1])
            Start-Sleep -Milliseconds 600
        }
        $bad = [VocBars]::NonBlack($hwnd)
        $failed += $bad
        $label = if ($size[0]) { $size -join 'x' } else { 'Açılış' }
        "$label  siyah olmayan piksel sayısı $bad/114"
    }
    if ($failed) { throw "$failed örnekte siyah şerit bekleniyordu." }
} finally {
    if (!$app.HasExited) {
        $null = $app.CloseMainWindow()
        if (!$app.WaitForExit(4000)) { $app.Kill() }
    }
    $app.Dispose()
}
