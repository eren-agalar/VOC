# Windows, PowerShell 7, FFmpeg. Yalnızca geçici profiller kullanılır.
param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
$exePath = (Resolve-Path -LiteralPath $Exe).Path
$root = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ('voc-ui-' + [guid]::NewGuid()))
$clip = Join-Path $root 'Kısa film.MP4'
& ffmpeg -hide_banner -loglevel error -f lavfi -i 'testsrc2=s=640x360:r=24:d=12' -c:v libx264 -preset ultrafast -threads 2 $clip
if ($LASTEXITCODE -ne 0) { throw 'Video oluşturulamadı.' }

function Test-VocWindow {
    param([string]$Name, [string]$Steps, [string]$Expected, [switch]$Video, [switch]$KeepPage, [int]$Retry = 2)
    $data = New-Item -ItemType Directory -Path (Join-Path $root $Name)
    $start = [Diagnostics.ProcessStartInfo]::new($exePath)
    $start.UseShellExecute = $false
    $start.Environment['VOC_DATA_DIR'] = $data.FullName
    $start.Environment['VOC_NO_UPDATE'] = '1'
    $start.Environment['VOC_SNAPSHOT'] = Join-Path $data 'window.png'
    $start.Environment['VOC_SNAPSHOT_DELAY'] = '3'
    $start.Environment['VOC_TEST_STEPS'] = $Steps
    $settings = Join-Path $data 'settings.json'
    if ($KeepPage) {
        '{"Interface":{"RememberLastPage":true,"LastPage":"SettingsPage"}}' | Set-Content -LiteralPath $settings
        @{ Resume = @{ $clip = 4 } } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $data 'library.json')
    }
    if ($Video) { $start.ArgumentList.Add($clip) }
    $pointer = [Windows.Forms.Cursor]::Position
    $app = [Diagnostics.Process]::Start($start)
    try {
        if (!$app.WaitForExit(15000) -or $app.ExitCode -ne 0) { throw "$Name tamamlanamadı." }
        $result = Get-Content -LiteralPath (Join-Path $data 'window.png.state.txt') -Raw
        # Test sırasında fare gerçekten hareket ederse kontrollerin belirmesi beklenen davranıştır.
        if ($Retry -gt 0 -and $Expected.Contains('controls=False') -and $result.Contains('controls=True') -and
            $pointer -ne [Windows.Forms.Cursor]::Position) {
            Write-Warning "$Name sırasında fare hareket etti, tekrar deneniyor."
            Test-VocWindow "$Name-$Retry" $Steps $Expected -Video:$Video -KeepPage:$KeepPage -Retry ($Retry - 1)
            return
        }
        if (!$result.Contains($Expected)) { throw "$Name görünümü hatalı. $result" }
        if (($Video -or $Steps.Contains($clip)) -and !$result.Contains('playing=True')) {
            throw "$Name oynatmayı kesintiye uğrattı. $result"
        }
        if ($KeepPage -and (Get-Content -LiteralPath $settings -Raw | ConvertFrom-Json).Interface.LastPage -ne 'SettingsPage') {
            throw 'Windows üzerinden açılan video son sayfayı değiştirdi.'
        }
        "OK $Name"
    } finally {
        if (!$app.HasExited) { $app.Kill() }
        $app.Dispose()
    }
}

"Test görüntüleri $($root.FullName) klasöründe."
$normal = 'page=PlayerPage header=True videoOnly=False fullscreen=False'
$videoOnly = 'page=PlayerPage header=False videoOnly=True fullscreen=False controls=False banner=False'
Test-VocWindow 'DarPencere' 'wait 0.3;width 900' "$normal controls=False"
Test-VocWindow 'Windows' '' $videoOnly -Video -KeepPage
Test-VocWindow 'UygulamaIcinden' "wait 0.4;inside $clip" $normal
Test-VocWindow 'AcikUygulama' "wait 0.3;nav SettingsPage;wait 0.4;open $clip" $videoOnly
Test-VocWindow 'Esc' 'wait 0.6;key ExitFullscreen' $normal -Video
Test-VocWindow 'Simge' 'wait 0.6;normal' $normal -Video
Test-VocWindow 'TamEkran' 'wait 0.6;key Fullscreen' 'header=False videoOnly=True fullscreen=True' -Video
Test-VocWindow 'TamEkrandanDonus' 'wait 0.6;key Fullscreen;wait 0.4;key ExitFullscreen' $videoOnly -Video
