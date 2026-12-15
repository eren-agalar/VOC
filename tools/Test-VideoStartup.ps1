# PowerShell 7, Windows ve ffmpeg. Test sırasında VOC penceresini örtmeyin.
# Örnek: ./tools/Test-VideoStartup.ps1 -Exe ./dist/VOC-sc/VOC.exe -DelayMs 3000 -RequireEarlyFrame
param(
    [Parameter(Mandatory)][string]$Exe,
    [ValidateRange(0,10000)][int]$DelayMs = 3000,
    [int]$Runs = 1,
    [switch]$RequireEarlyFrame,
    [switch]$CheckTiming,
    [switch]$LivePreview,
    [string]$LastPage,
    [switch]$NoUpdate
)
$ErrorActionPreference = 'Stop'
if (Get-Process -Name VOC -ErrorAction SilentlyContinue) { throw 'Önce açık VOC pencerelerini kapatın.' }
$exePath = (Resolve-Path -LiteralPath $Exe).Path
$folder = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ('voc-perf-' + [guid]::NewGuid()))
$clip = Join-Path $folder 'VOC test.mp4'
& ffmpeg -hide_banner -loglevel error -f lavfi -i 'color=c=0x18cd5a:s=1920x1080:r=30:d=16' -f lavfi -i 'anullsrc=r=48000:cl=stereo' -shortest -c:v libx264 -preset ultrafast -threads 4 -c:a aac -movflags +faststart $clip
if ($LASTEXITCODE -ne 0) { throw 'Test videosu üretilemedi.' }

if (-not ('VocFrame' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class VocFrame {
    static IntPtr lastWindow;
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
    struct Rect { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] static extern int GetPixel(IntPtr dc, int x, int y);
    public static bool Visible(IntPtr window, bool preview) {
        if (!GetWindowRect(window, out var r) || r.R-r.L < 700) return false;
        // Deneme penceresi arka planda kalırsa başka bir pencerenin rengi ölçülür.
        if (lastWindow != window) {
            SetWindowPos(window, new IntPtr(-1), 0, 0, 0, 0, 0x13);
            lastWindow = window;
        }
        var dc = GetDC(IntPtr.Zero);
        try {
            foreach (int offset in new[]{-64, 0, 64}) {
                int x = preview ? r.L + (r.R-r.L)*82/100 : (r.L+r.R)/2;
                int y = preview ? r.T + (r.B-r.T)*32/100 : (r.T+r.B)/2;
                int c = GetPixel(dc, x + offset, y);
                // Ekran renk profili ve video aralığı nedeniyle RGB değerleri biraz değişebilir.
                if (Math.Abs((c&255)-24)>36 || Math.Abs(((c>>8)&255)-205)>36 || Math.Abs(((c>>16)&255)-90)>36) return false;
            }
            return true;
        } finally { ReleaseDC(IntPtr.Zero, dc); }
    }
}
'@
}
for ($trial=1; $trial -le $Runs; $trial++) {
    $proxy = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    $proxy.Start()
    $client = $null
    $app = $null
    try {
        $start = [Diagnostics.ProcessStartInfo]::new($exePath)
        $start.UseShellExecute = $false
        $start.Environment['VOC_DATA_DIR'] = (Join-Path $folder "data-$trial")
        if ($LivePreview) {
            $CheckTiming = $true
            $profile = New-Item -ItemType Directory -Path $start.Environment['VOC_DATA_DIR']
            $list = Join-Path $profile 'test.m3u'
            [IO.File]::WriteAllLines($list, [string[]]@('#EXTM3U','#EXTINF:-1,Test',$clip))
            $id = [guid]::NewGuid()
            $settings = @{ActiveId=$id; Profiles=@(@{Id=$id; Kind='M3u'; Name='Test'; Url=$list})}
            [IO.File]::WriteAllText((Join-Path $profile 'profiles.json'), ($settings | ConvertTo-Json -Depth 4))
            $start.Environment['VOC_SNAPSHOT_PAGE'] = 'LiveTvPage'
            $start.Environment['VOC_TEST_STEPS'] = 'wait 0.8;live 0;wait 1.6;watch'
        } else { $start.ArgumentList.Add($clip) }
        if ($LastPage) { $start.Environment['VOC_SNAPSHOT_PAGE'] = $LastPage }
        if ($CheckTiming) { $start.Environment['VOC_TIMINGS'] = '1' }
        $start.Environment['VOC_UPDATE_DRYRUN'] = (Join-Path $folder 'dryrun')
        $start.Environment['HTTPS_PROXY'] = "http://127.0.0.1:$($proxy.LocalEndpoint.Port)"
        $start.Environment['NO_PROXY'] = ''
        if ($NoUpdate) { $start.Environment['VOC_NO_UPDATE'] = '1' }
        $requested = $null
        $responded = $null
        $frame = $null
        $preview = $null
        $watch = [Diagnostics.Stopwatch]::StartNew()
        $app = [Diagnostics.Process]::Start($start)
        while ($watch.ElapsedMilliseconds -lt 15000) {
            $app.Refresh()
            if ($app.HasExited) { throw "VOC erken kapandı ($($app.ExitCode))." }
            if ($null -eq $client -and $proxy.Pending()) {
                $client = $proxy.AcceptTcpClient()
                $stream = $client.GetStream()
                $stream.ReadTimeout = 1000
                $reader = [IO.StreamReader]::new($stream)
                if ($reader.ReadLine() -notlike 'CONNECT api.github.com:443 *') { throw 'Beklenmeyen güncelleme isteği.' }
                while ($reader.ReadLine()) {}
                $requested = $watch.ElapsedMilliseconds
            }
            # Yalnız bu sürecin denetimine yerel bir ağ hatası döndürür. Trafik dışarı iletilmez.
            if ($null -ne $requested -and $null -eq $responded -and $watch.ElapsedMilliseconds -ge $requested+$DelayMs) {
                $stream.Write([Text.Encoding]::ASCII.GetBytes("HTTP/1.1 503 Unavailable$([Environment]::NewLine)Content-Length: 0$([Environment]::NewLine)$([Environment]::NewLine)"))
                $responded = $watch.ElapsedMilliseconds
            }
            if ($LivePreview -and $null -eq $preview -and $app.MainWindowHandle -and [VocFrame]::Visible($app.MainWindowHandle, $true)) {
                $preview = $watch.ElapsedMilliseconds
            }
            if ($null -eq $frame -and $app.MainWindowHandle -and [VocFrame]::Visible($app.MainWindowHandle, $false)) {
                $frame = $watch.ElapsedMilliseconds
            }
            if ($null -ne $frame -and ($NoUpdate -or $null -ne $requested)) { break }
            Start-Sleep -Milliseconds 10
        }
        [pscustomobject]@{Run=$trial; DelayMs=$DelayMs; RequestMs=$requested; ReplyMs=$responded; PreviewMs=$preview; FirstFrameMs=$frame}
        if ($LivePreview -and ($null -eq $preview -or $preview -ge $frame)) { throw 'Önizleme ve oynatıcı sırayla görünmedi.' }
        if ($null -eq $frame) { throw 'Test videosunun ilk görüntüsü saptanamadı.' }
        if (!$NoUpdate -and $null -eq $requested) { throw 'Güncelleme denetimi başlamadı.' }
        if ($RequireEarlyFrame -and ($NoUpdate -or $frame -ge $requested+$DelayMs)) { throw 'Video güncelleme yanıtını bekledi.' }
        if ($CheckTiming) {
            if ($LivePreview) { Start-Sleep -Milliseconds 900 }
            $trace = Join-Path $start.Environment['VOC_DATA_DIR'] 'logs\playback.log'
            while (!(Test-Path $trace) -and $watch.ElapsedMilliseconds -lt $frame+2500) { Start-Sleep -Milliseconds 25 }
            if (!(Test-Path $trace)) { throw 'Açılış ölçüm günlüğü yok.' }
            $events = @(Get-Content -LiteralPath $trace)
            Write-Verbose ($events -join [Environment]::NewLine)
            if ($events -match 'VOC test|\.mp4|://') { throw 'Günlükte medya adresi var.' }
            if ($events.Count -ne 1 -or $events[0] -notmatch 'firstFrameMs=\d+') { throw 'Tek dosya bir kez açılıp görüntülenmeli.' }
        }
    } finally {
        if ($app -and !$app.HasExited) {
            $null = $app.CloseMainWindow()
            if (!$app.WaitForExit(4500)) { $app.Kill(); $app.WaitForExit() }
        }
        if ($client) { $client.Dispose() }
        $proxy.Stop()
    }
}
