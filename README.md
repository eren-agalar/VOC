<p align="center">
  <img src="docs/images/banner.png" alt="VOC — modern medya oynatıcı ve IPTV istemcisi" width="100%">
</p>

<p align="center">
  <a href="https://github.com/eren-agalar/VOC/releases/latest"><img alt="Sürüm" src="https://img.shields.io/github/v/release/eren-agalar/VOC?style=for-the-badge&color=8B5CF6&label=s%C3%BCr%C3%BCm"></a>
  <a href="LICENSE"><img alt="Lisans: MIT" src="https://img.shields.io/badge/lisans-MIT-EC4899?style=for-the-badge"></a>
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-7C3AED?style=for-the-badge&logo=windows11&logoColor=white">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-6D28D9?style=for-the-badge&logo=dotnet&logoColor=white">
  <img alt="LibVLC" src="https://img.shields.io/badge/motor-LibVLC%203-DB2777?style=for-the-badge">
</p>

<p align="center">
  <b>VLC'nin açtığı her şeyi açar, ama bugünün uygulaması gibi görünür.</b><br>
  Yerel dosyalar, M3U listeleri ve Xtream hesapları tek, sade ve hızlı bir arayüzde.
</p>

<p align="center">
  <a href="https://github.com/eren-agalar/VOC/releases/latest">
    <img alt="Windows için indir" src="https://img.shields.io/badge/%E2%AC%87%20%20Windows%20i%C3%A7in%20indir-VOC--Setup.exe-8B5CF6?style=for-the-badge&labelColor=1E1B2E">
  </a>
</p>

<br>

<p align="center">
  <img src="docs/images/player.png" alt="VOC oynatıcı ekranı" width="92%">
</p>

## ✨ Neden VOC?

<table>
  <tr>
    <td width="33%" valign="top">
      <h3>🎬 Her format</h3>
      LibVLC motoru sayesinde MKV, MP4, HEVC, AV1, AC3/DTS, MPEG-TS, HLS ve daha fazlası. Codec paketi aramak yok.
    </td>
    <td width="33%" valign="top">
      <h3>📺 Gerçek bir IPTV istemcisi</h3>
      M3U ve Xtream Codes; Canlı TV, Filmler, Diziler, yayın akışı (EPG), favoriler ve son izlenenler.
    </td>
    <td width="33%" valign="top">
      <h3>🎨 Modern tasarım</h3>
      Windows 11 Fluent görünümü, Mica arka plan, koyu ve açık tema. Kontroller videonun üstünde, sade ve göze batmayan.
    </td>
  </tr>
  <tr>
    <td width="33%" valign="top">
      <h3>⚡ Büyük listelerde akıcı</h3>
      100 bin kanallık listeler arka planda okunur, listeler sanallaştırılır, arama Türkçe karakterleri dert etmez.
    </td>
    <td width="33%" valign="top">
      <h3>🔒 Hesabın güvende</h3>
      Xtream şifresi Windows DPAPI ile şifrelenir; önbelleğe ve geçmişe hiçbir zaman düz metin yazılmaz.
    </td>
    <td width="33%" valign="top">
      <h3>⚙️ VLC kadar ayar</h3>
      Arayüz, Video, Ses, Altyazı, Oynatma, Ağ / IPTV, Kısayollar ve Gelişmiş bölümleri; her kısayol değiştirilebilir.
    </td>
  </tr>
</table>

## 🖼️ Ekran görüntüleri

<table>
  <tr>
    <td width="50%"><img src="docs/images/livetv.png" alt="Canlı TV"><p align="center"><b>Canlı TV</b> · kategori, önizleme ve "şu an / sırada"</p></td>
    <td width="50%"><img src="docs/images/movies.png" alt="Filmler"><p align="center"><b>Filmler</b> · afiş ızgarası ve ayrıntılar</p></td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/images/series.png" alt="Diziler"><p align="center"><b>Diziler</b> · sezon ve bölümler (açık tema)</p></td>
    <td width="50%"><img src="docs/images/settings.png" alt="Ayarlar"><p align="center"><b>Ayarlar</b> · VLC tarzı bölümlü</p></td>
  </tr>
</table>

<sub>Ekran görüntülerindeki kanal, film ve dizi adları, logolar ve afişler demo amaçlı üretilmiştir; gerçek yayıncılarla ilgisi yoktur.</sub>

## 🚀 Kurulum

1. [Releases](https://github.com/eren-agalar/VOC/releases/latest) sayfasından **`VOC-Setup-<sürüm>.exe`** dosyasını indir.
2. Çalıştır ve adımları izle. .NET çalışma zamanı kurulumun içindedir, ayrıca bir şey kurman gerekmez.
3. İstersen kurulumda VOC'u video ve müzik dosyalarının **"Birlikte aç"** listesine ekle (varsayılan oynatıcın değişmez).

VOC her açılışta (ve açık kaldıkça 3 saatte bir) yeni sürüm olup olmadığına bakar. Yeni sürüm yayınlandığında güncelleme ekranı açılır, kurulum dosyası indirilip SHA-256 ile doğrulanır, kurulur ve VOC kendiliğinden yeniden başlar. Güncelleme zorunludur; internet yoksa VOC normal açılır.

> [!NOTE]
> Kurulum dosyası dijital olarak imzalı olmadığından Windows SmartScreen ilk açılışta uyarı gösterebilir. **Ek bilgi → Yine de çalıştır** ile devam edebilirsin.

## 📡 IPTV listeni ekle

**Listeler** sayfasında **Yeni liste**ye tıkla:

| Tür | Gerekenler |
|---|---|
| **Xtream API** | Sunucu adresi (`http://sunucu.com:8080`), kullanıcı adı, şifre |
| **M3U** | `http(s)://…/liste.m3u` adresi ya da bilgisayardaki `.m3u` / `.m3u8` dosyası |

**Bağlantıyı test et** ile hesabı doğrula; hesap bitiş tarihi ve bağlantı sınırı kartta görünür. Birden çok liste ekleyip tek tıkla aralarında geçiş yapabilirsin. Listeler yerel olarak önbelleğe alınır, açılışta anında gelir ve ayarlanan aralıkta (varsayılan 24 saat) yenilenir.

## 🧩 Özellikler

<details open>
<summary><b>Oynatıcı</b></summary>

- Dosya, klasör ya da ağ adresi aç; sürükle-bırak
- Oynatma listesi: sonraki / önceki, karıştır, tekrarla
- Ses kanalı ve altyazı seçimi, harici altyazı yükleme (`.srt`, `.ass`, `.vtt`)
- Hız (0.25× – 4×), en-boy oranı, %200'e kadar ses yükseltme
- Tam ekran, kendiliğinden gizlenen kontroller, kaldığı yerden devam
- Tek pencere modu: dosyaya çift tıklayınca açık VOC'ta oynar
- Otomatik güncelleme: GitHub'da yeni sürüm çıkınca indirir, doğrular ve kurar
</details>

<details>
<summary><b>IPTV</b></summary>

- M3U (`tvg-id`, `tvg-logo`, `group-title`, `#EXTGRP`, `url-tvg` XMLTV) ve Xtream Codes API
- Canlı TV'de tek tıkla önizleme, çift tıkla tam ekran; **N / P** ile kanal değiştirme
- Filmlerde özet, tür, süre, yönetmen ve oyuncular; dizilerde sezon → bölüm
- Kanal başına "şu an / sırada" yayın akışı (Xtream kısa EPG ya da XMLTV)
- Profil bazında favoriler ve son izlenenler
</details>

<details>
<summary><b>Ayarlar</b></summary>

| Bölüm | Neler var |
|---|---|
| Arayüz | Tema, kontrol gizleme süresi, tek pencere, son sayfayı hatırla, pencereyi videoya uydur |
| Video | Donanım hızlandırma (D3D11 / DXVA2), en-boy oranı, deinterlace |
| Ses | Varsayılan seviye, yükseltme sınırı, tercih edilen dil, normalizasyon |
| Altyazı | Otomatik yükleme, dil, kodlama (Windows-1254 varsayılan), boyut, renk, kenar |
| Oynatma | Kaldığı yerden devam, liste sonu davranışı, sarma adımı, varsayılan hız |
| Ağ / IPTV | Önbellek süreleri, TS / HLS, liste yenileme, EPG, User-Agent, zaman aşımı |
| Kısayollar | Her eylemin tuşu değiştirilebilir, çakışma uyarısı |
| Gelişmiş | Ek LibVLC parametreleri, günlük kaydı, önbelleği temizle, ayarları dışa/içe aktar |
</details>

## ⌨️ Klavye kısayolları

| Tuş | İşlev | Tuş | İşlev |
|:---:|---|:---:|---|
| <kbd>Space</kbd> | Oynat / duraklat | <kbd>M</kbd> | Sessiz |
| <kbd>←</kbd> <kbd>→</kbd> | 10 sn geri / ileri | <kbd>F</kbd> · çift tık | Tam ekran |
| <kbd>Shift</kbd>+<kbd>←</kbd> <kbd>→</kbd> | 60 sn geri / ileri | <kbd>Esc</kbd> | Tam ekrandan çık |
| <kbd>↑</kbd> <kbd>↓</kbd> | Ses | <kbd>N</kbd> <kbd>P</kbd> | Sonraki / önceki (kanal) |
| <kbd>Ctrl</kbd>+<kbd>O</kbd> | Dosya aç | <kbd>Ctrl</kbd>+<kbd>N</kbd> | Ağ adresi aç |

Hepsi **Ayarlar → Kısayollar**'dan değiştirilebilir.

## 🔐 Gizlilik

- VOC hiçbir sunucuya veri göndermez; yalnızca senin eklediğin listelere bağlanır.
- Ayarlar, listeler ve önbellek `%AppData%\VOC` altında durur.
- Xtream şifresi Windows hesabına bağlı olarak (DPAPI) şifrelenir. Yayın adresleri kimlik bilgisi içerdiğinden diske yazılmaz, oynatma anında üretilir.

## 🛠️ Geliştirme

<details>
<summary><b>Derleme ve test</b></summary>

Gerekenler: Windows 10/11 x64, [.NET 10 SDK](https://dotnet.microsoft.com/download), kurulum için [Inno Setup 6](https://jrsoftware.org/isdl.php).

```powershell
dotnet build VOC.slnx
dotnet test tests/VOC.Tests
```

Kurulum dosyası (`dist\VOC-Setup-<sürüm>.exe`, .NET çalışma zamanı dahil):

```powershell
powershell -ExecutionPolicy Bypass -File installer/build-installer.ps1 -Version 1.0.1
```
</details>

<details>
<summary><b>Proje yapısı</b></summary>

```
src/VOC          WPF uygulaması (görünümler, oynatıcı, tema)
src/VOC.Core     Arayüzden bağımsız çekirdek: M3U, Xtream, EPG, ayarlar, depolar
tests/VOC.Tests  xUnit testleri
installer/       Inno Setup betiği ve derleme betiği
tools/           Simge ve demo görsel üreticileri, sahte Xtream sunucusu
docs/            Tasarım dokümanı, plan ve README görselleri
```
</details>

<details>
<summary><b>Gerçek hesap olmadan deneme</b></summary>

```powershell
dotnet run --project tools/DemoAssets -- .
python tools/fake_xtream.py tools/demo-assets/art.png
```

Ardından VOC'ta Xtream listesi ekle: `http://127.0.0.1:8765`, kullanıcı `demo`, şifre `demo123`. Uygulama verisini ayrı tutmak için `VOC_DATA_DIR` ortam değişkenini kullanabilirsin.
</details>

## 📄 Lisans

VOC'un kaynak kodu [MIT](LICENSE) lisanslıdır. Oynatma motoru [LibVLC](https://www.videolan.org/vlc/libvlc.html) ve [LibVLCSharp](https://code.videolan.org/videolan/LibVLCSharp) LGPL-2.1 lisanslıdır ve uygulamaya dinamik olarak bağlanır; ayrıntılar için [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

<p align="center"><sub>VLC ve VideoLAN, VideoLAN derneğinin markalarıdır. VOC bağımsız bir projedir; VideoLAN ile bağlantısı yoktur.</sub></p>
