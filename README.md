# VOC

VOC, Windows için modern görünümlü bir medya oynatıcı ve IPTV istemcisidir. Oynatma motoru olarak LibVLC kullanır. Bu yüzden VLC'nin açtığı hemen her dosyayı ve yayını açar: MKV, MP4, HEVC, AC3/DTS, MPEG-TS, HLS ve daha fazlası.

## Kurulum

[Releases](https://github.com/eren-agalar/VOC/releases) sayfasından `VOC-Setup-<sürüm>.exe` dosyasını indirip çalıştırın. Kurulum Windows 10/11 (64 bit) gerektirir ve .NET çalışma zamanını içinde taşır; ayrıca bir şey kurmanıza gerek yoktur. Kurulum sırasında isterseniz VOC, video ve müzik dosyalarının "Birlikte aç" listesine eklenir (varsayılan oynatıcınız değişmez).

## Özellikler

**Oynatıcı**
- Dosya, klasör veya ağ adresi açma; sürükle-bırak
- Oynatma listesi: sonraki/önceki, karıştır, tekrarla
- Ses kanalı ve altyazı seçimi, harici altyazı yükleme (.srt, .ass, .vtt)
- Hız (0.25×–4×), en-boy oranı, ses yükseltme (%200'e kadar)
- Tam ekran, kendiliğinden gizlenen kontrol çubuğu, kaldığı yerden devam

**IPTV**
- M3U adresi ya da yerel M3U dosyası
- Xtream Codes API (sunucu + kullanıcı adı + şifre)
- Birden çok liste kaydetme ve aralarında geçiş
- Canlı TV, Filmler ve Diziler (sezon → bölüm); kategoriler ve arama
- Kanallarda önizleme ve "şu an / sırada" yayın akışı (EPG)
- Favoriler ve son izlenenler

**Görünüm ve ayarlar**
- Koyu, açık ya da Windows temasını izleyen tasarım
- VLC'deki gibi bölümlü ayarlar: Arayüz, Video, Ses, Altyazı, Oynatma, Ağ / IPTV, Kısayollar, Gelişmiş

## Klavye kısayolları

| Tuş | İşlev |
|---|---|
| Space | Oynat / duraklat |
| ← / → | 10 sn geri / ileri (ayardan değiştirilebilir) |
| Shift + ← / → | 60 sn geri / ileri |
| ↑ / ↓ | Ses |
| M | Sessiz |
| F veya çift tık | Tam ekran |
| Esc | Tam ekrandan çık |
| N / P | Sonraki / önceki (canlı TV'de kanal) |
| Ctrl+O | Dosya aç |
| Ctrl+N | Ağ adresi aç |

Kısayolların hepsi **Ayarlar → Kısayollar** bölümünden değiştirilebilir.

## Derleme

Gerekenler: Windows 10/11 x64 ve .NET 10 SDK.

```powershell
dotnet build VOC.slnx
dotnet test tests/VOC.Tests
dotnet publish src/VOC/VOC.csproj -c Release -r win-x64 --self-contained false -o dist/VOC
```

`dist/VOC/VOC.exe` çalıştırılabilir. Hedef bilgisayarda .NET 10 Desktop Runtime kurulu olmalıdır.

Kurulum dosyası (Inno Setup 6 gerekir):

```powershell
powershell -ExecutionPolicy Bypass -File installer/build-installer.ps1 -Version 1.0.0
```

Çıktı: `dist\VOC-Setup-1.0.0.exe` (.NET çalışma zamanı dahil).

## Veriler

Ayarlar, listeler, favoriler ve önbellek `%AppData%\VOC` altında tutulur. Xtream şifreleri Windows DPAPI ile, oturum açan kullanıcıya bağlı olarak şifrelenir. Taşınabilir kullanım ya da test için `VOC_DATA_DIR` ortam değişkeni başka bir klasör gösterebilir.

## Geliştirici araçları

- `tools/IconGen`: simgeyi (`src/VOC/Assets/voc.ico`, `voc.png`) üretir.
- `tools/fake_xtream.py`: arayüzü gerçek hesap olmadan denemek için sahte Xtream sunucusu.
- `tools/realsnap.ps1`, `snap.sh`: geliştirme sırasında ekran görüntüsü almak için.

## Lisans

VOC'un kaynak kodu [MIT](LICENSE) lisanslıdır. LibVLC ve LibVLCSharp LGPL-2.1 lisanslıdır ve uygulamaya dinamik olarak bağlanır. Ayrıntılar için [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) dosyasına bakın.
