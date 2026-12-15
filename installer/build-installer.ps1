# VOC kurulum dosyasını üretir: dist\VOC-Setup-<sürüm>.exe
# Kullanım: powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 [-Version 1.0.5]
param([string]$Version = "1.0.5")
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root "dist\VOC-sc"

# .NET çalışma zamanı pakete dahil edilir; kurulan bilgisayarda ayrıca .NET gerekmez.
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish (Join-Path $root "src\VOC\VOC.csproj") -c Release -r win-x64 --self-contained true `
    -p:Version=$Version -p:PublishReadyToRun=true -o $out
if ($LASTEXITCODE -ne 0) { throw "dotnet publish başarısız" }
& (Join-Path $PSScriptRoot "New-VlcPluginCache.ps1") -PublishDir $out
Get-ChildItem $out -Filter *.pdb | Remove-Item

$iscc = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw "Inno Setup 6 bulunamadı (https://jrsoftware.org/isdl.php)" }

& $iscc "/DAppVersion=$Version" (Join-Path $PSScriptRoot "VOC.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup derlemesi başarısız" }
Get-Item (Join-Path $root "dist\VOC-Setup-$Version.exe")
