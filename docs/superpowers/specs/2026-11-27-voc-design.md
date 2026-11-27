# VOC — Tasarım Dokümanı

Tarih: 2026-11-27
Durum: Onaylandı (2026-11-27), ad/simge/tema/ayarlar revizyonu eklendi

## 1. Amaç ve neden

VLC gibi her formatı açabilen, ama modern görünen (Windows 11 / Fluent) bir Windows medya oynatıcısı. Ek olarak IPTV: M3U URL'si ve Xtream Codes API ile giriş, kanalları / filmleri / dizileri kategorili listeleme ve oynatma. Uygulama kodu MIT lisanslı olacak.

## 2. Kimlik

- **Ad: VOC.** Adın herhangi bir açılımı uygulamada, belgelerde, kodda ya da meta verilerde **hiçbir yerde** yazılmaz. Her yerde sadece "VOC" geçer.
- **Simge:** Bir koni ile oynat üçgenini birleştiren, VLC'yi hatırlatan ama ondan açıkça farklı bir tasarım. Turuncu-beyaz trafik konisi **kullanılmaz** (VLC'nin tescilli görünümü). Bunun yerine: yukarı bakan, köşeleri yuvarlatılmış bir üçgen; içinde iki çapraz şerit ve ortada negatif boşlukla oluşan küçük bir "oynat" üçgeni; mor→pembe degrade. SVG kaynak + çok boyutlu `.ico` (16/24/32/48/64/128/256).
- **Vurgu rengi:** Dikkat çekici elektrik moru → sıcak pembe degrade (`#7C3AED` → `#EC4899`). Tek renk gerektiğinde `#8B5CF6`.
- **Tema:** Koyu ve Açık, ayrıca "Sistemi izle" seçeneği. Ayarlardan anında değiştirilir, kaydedilir.

## 3. Hedefler

**Yerel oynatıcı**
- Dosya açma (Ctrl+O), klasör açma, sürükle-bırak, URL açma (Ctrl+N).
- Oynatma listesi (sıra, sonraki/önceki, karıştır, tekrar).
- Oynat/duraklat, ileri-geri sarma çubuğu, ses, sessiz, hız (0.25×–4×).
- Ses kanalı ve altyazı kanalı seçimi, harici altyazı dosyası yükleme (.srt/.ass/.vtt).
- Tam ekran, otomatik gizlenen kontrol çubuğu.
- Klavye: Space oynat/duraklat, ←/→ 10 sn, Shift+←/→ 60 sn, ↑/↓ ses, M sessiz, F / çift tık tam ekran, Esc tam ekrandan çık, N/P sonraki/önceki.

**IPTV**
- Birden çok liste profili kaydetme, düzenleme, silme, aralarında geçiş. İki tür:
  - M3U URL (veya yerel .m3u/.m3u8 dosyası)
  - Xtream: sunucu adresi + kullanıcı adı + şifre
- Sekmeler: **Canlı TV**, **Filmler**, **Diziler**. Her biri: sol tarafta kategoriler, ortada içerik listesi (logo/afiş + ad), arama kutusu.
- Diziler: dizi → sezon → bölüm.
- Film/dizi detayında Xtream'den gelen bilgi (afiş, özet, yıl, puan) varsa gösterilir.
- Canlı kanallarda "Şu an / Sırada" EPG bilgisi.
- **Favoriler** ve **Son İzlenenler** (profil bazında).

**Ayarlar (VLC'deki gibi bölümlü)**
Solda bölüm listesi, sağda o bölümün ayarları. Altta "Varsayılanlara dön" ve "Kaydet". Ayarlar `settings.json`'a yazılır. Oynatma motoru gerektirenler (donanım hızlandırma, ağ önbelleği vb.) bir sonraki medya açılışında uygulanır ve bu durum ekranda belirtilir.

| Bölüm | Ayarlar |
|---|---|
| Arayüz | Tema (Koyu / Açık / Sistem), kontrol çubuğunu gizleme süresi, tek pencere modu (ikinci açılan dosya mevcut pencereye gitsin), açılışta son sekmeyi hatırla, pencere boyutunu videoya uydur |
| Video | Donanım hızlandırma (Otomatik / D3D11 / DXVA2 / Kapalı), varsayılan en-boy oranı, deinterlace (Kapalı / Otomatik / Açık) ve yöntemi, ekran koruyucuyu engelle |
| Ses | Varsayılan ses seviyesi, ses yükseltme sınırı (%100 / %125 / %200), tercih edilen ses dili, ses normalizasyonu |
| Altyazı | Otomatik altyazı yükle (aynı adlı dosya), tercih edilen altyazı dili, varsayılan kodlama (**Windows-1254**, UTF-8...), yazı boyutu, renk, kenar/gölge |
| Oynatma | Kaldığı yerden devam (film/bölüm/yerel dosya), oynatma listesi bitince (Dur / Tekrarla), sarma adımı (sn), varsayılan hız |
| Ağ / IPTV | Ağ önbelleği (ms), canlı yayın önbelleği (ms), User-Agent, Xtream canlı yayın formatı (TS / HLS), liste yenileme aralığı (saat), EPG açık/kapalı, bağlantı zaman aşımı |
| Kısayollar | Tüm kısayolların listesi; satıra tıklayıp yeni tuş atanabilir, çakışma uyarısı |
| Gelişmiş | Ek LibVLC parametreleri, günlük kaydı (log) aç/kapat ve klasörünü aç, önbelleği temizle, ayarları dışa/içe aktar |

> Not: "Kaldığı yerden devam" bu revizyonla eklendi; Oynatma bölümünde ayar olarak istendiği için kapsama alındı.

## 4. Kapsam dışı (ilk sürüm)

- Tam haftalık EPG tablo görünümü
- Kayıt, timeshift, catch-up / arşiv
- Chromecast / DLNA, macOS/Linux
- Ebeveyn kilidi, çoklu kullanıcı
- Kurulum sihirbazı (çıktı: `dotnet publish` klasörü / tek klasör dağıtım)
- Arayüz dilinin değiştirilmesi (sadece Türkçe)

## 5. Başarısızlık sayılacak durumlar (anti-hedefler)

- Büyük listede (50–100 bin kayıt) arayüzün donması. Yükleme ve ayrıştırma arka planda olmalı, listeler sanallaştırılmalı (VirtualizingStackPanel).
- Xtream şifresinin düz metin olarak diske yazılması.
- Eski VLC gibi görünmesi (gri araç çubukları, menü çubuğu ağırlıklı arayüz).
- Simgenin VLC'nin konisiyle karıştırılabilecek kadar benzemesi.
- Adın açılımının herhangi bir yerde görünmesi.
- Bozuk bir yayın açılınca uygulamanın çökmesi veya takılı kalması. Kullanıcıya anlaşılır bir hata gösterilmeli.
- Açık temada okunmayan metin ya da kaybolan kontroller (her ekran iki temada da kontrol edilecek).

## 6. Kısıtlar

- Platform: Windows 10/11 x64. Makinede .NET 10 SDK var.
- Lisans: uygulama kodu MIT. LibVLC ve LibVLCSharp **LGPL-2.1**. Dinamik bağlandıkları için uygulamanın MIT olması uygun, ama dağıtımda `THIRD-PARTY-NOTICES.md` dosyası ile lisans metinleri ve kaynak bağlantıları yer almalı.
- Arayüz dili: Türkçe.

## 7. Yaklaşımlar

| Yol | Artı | Eksi |
|---|---|---|
| **C# WPF + LibVLCSharp** (seçilen) | VLC motoru: her format ve IPTV akışı (TS, HLS) açılır. Modern Fluent görünüm mümkün. .NET 10 hazır. | Uygulama yaklaşık 150 MB. WPF'de video üstüne kontrol bindirmek için LibVLCSharp'ın overlay mekanizması gerekiyor. |
| Electron + hls.js/mpegts.js | Arayüzde en esnek seçenek | Tarayıcı codec'leriyle sınırlı (MKV/AC3/DTS/bazı HEVC açılmaz), "VLC gibi" olamaz |
| Python + PySide6 + mpv | Hızlı denenir | Paketleme ve dağıtım zahmetli, arayüz daha az akıcı |

Kullanıcı tasarımı onayladı. WPF + LibVLCSharp ile ilerleniyor.

## 8. Teknik tasarım

### Bileşenler (NuGet, hepsi MIT veya LGPL)
- `LibVLCSharp.WPF` + `VideoLAN.LibVLC.Windows`: oynatma motoru
- `WPF-UI` (lepoco, MIT): Fluent kontroller, Mica arka plan, koyu/açık tema
- `CommunityToolkit.Mvvm` (MIT): MVVM
- Test: xUnit

### Proje yapısı
```
VOC/
  src/VOC/                   WPF uygulaması
    Assets/                  voc.svg, voc.ico
    Models/                  Channel, Category, Movie, Series, Episode, PlaylistProfile, EpgEntry, AppSettings
    Services/
      PlayerService          LibVLC MediaPlayer sarmalayıcısı (tek örnek)
      M3uParser              #EXTM3U / #EXTINF ayrıştırıcı
      XtreamClient           player_api.php istemcisi
      EpgService             Xtream get_short_epg + M3U için XMLTV (gz destekli)
      ProfileStore           profiller (şifre DPAPI ile şifreli)
      LibraryStore           favoriler, son izlenenler, kaldığı yer
      SettingsService        ayarlar, tema uygulama
    ViewModels/  Views/
  tests/VOC.Tests/           ayrıştırıcı, Xtream eşleme, EPG, depo/ayar testleri (örnek JSON/M3U dosyalarıyla)
  LICENSE (MIT), THIRD-PARTY-NOTICES.md, README.md
```

### Ekran düzeni
```
┌───────────┬──────────────────────────────────────────────┐
│ ▶ Oynatıcı │  [Profil: Benim IPTV ▾]      [🔍 Ara...]     │
│ 📺 Canlı TV│ ┌──────────┬───────────────┬──────────────┐ │
│ 🎬 Filmler │ │Kategoriler│ Kanallar      │ Önizleme     │ │
│ 🎞 Diziler │ │ Ulusal    │ [logo] TRT 1  │  (video)     │ │
│ ★ Favoriler│ │ Spor      │  Şu an: Haber │ Şu an / Sırada│ │
│ 🕘 Son     │ │ Haber     │ [logo] ...    │              │ │
│ ☰ Listeler │ └──────────┴───────────────┴──────────────┘ │
│ ⚙ Ayarlar  │                                              │
└───────────┴──────────────────────────────────────────────┘
```
- Canlı TV'de kanala tek tık: sağ panelde önizleme oynar. Çift tık veya Enter: tam oynatıcı ekranı.
- Film/bölümde tek tık detay açar, "Oynat" tam oynatıcıda başlatır.
- Oynatıcı ekranı: video tüm alanı kaplar, alttaki kontrol çubuğu ve üstteki başlık ayarlanan sürede hareketsizlikte gizlenir.

### M3U
- `#EXTINF:-1 tvg-id="" tvg-name="" tvg-logo="" group-title="",Ad` satırını ayrıştır. Takip eden ilk URL satırı yayın adresidir. `#EXTGRP` desteği de olacak.
- Başlıktaki `url-tvg` / `x-tvg-url` varsa XMLTV EPG yüklenir.
- Sınıflandırma: URL'de `/movie/` geçiyorsa Filmler, `/series/` geçiyorsa Diziler (M3U'da sezon yapısı olmadığı için düz liste), diğerleri Canlı TV.

### Xtream
- Doğrulama: `player_api.php?username=&password=`, `user_info.auth == 1`. Bitiş tarihi ve maksimum bağlantı Listeler ekranında gösterilir.
- Eylemler: `get_live_categories`, `get_live_streams`, `get_vod_categories`, `get_vod_streams`, `get_vod_info`, `get_series_categories`, `get_series`, `get_series_info`, `get_short_epg` (başlık/açıklama base64).
- Yayın adresleri: `{sunucu}/live/{u}/{p}/{id}.ts` (ya da ayara göre `.m3u8`), `/movie/{u}/{p}/{id}.{container_extension}`, `/series/{u}/{p}/{episode_id}.{container_extension}`.
- JSON alanları sunucudan sunucuya tutarsız gelebiliyor (sayı veya string). Esnek dönüştürücülerle okunacak.

### Saklama
- `%AppData%\VOC\` altında JSON: `profiles.json`, `library.json` (favoriler, son izlenenler, kaldığı yer), `settings.json`.
- Liste içerikleri her profil için `cache\{profilId}\` altında önbelleğe alınır. Açılışta önbellekten anında gösterilir, "Yenile" ile ya da ayardaki aralıkta (varsayılan 24 saat) güncellenir.

### Hata durumları
- Ağ hatası, yanlış Xtream bilgisi, bozuk M3U: profil ekranında Türkçe hata mesajı.
- Yayın açılamazsa (LibVLC `EncounteredError`): oynatıcıda "Yayın açılamadı" bildirimi ve tekrar dene butonu.

## 9. Kullanıcının verdiği kararlar
- M3U URL ve Xtream API desteği
- Önerilen tüm özellikler kalsın
- MIT lisans
- Ad **VOC**; açılımı hiçbir yerde geçmeyecek
- Simge VLC'yi andırsın ama aynısı olmasın; dikkat çekici renkler
- Koyu ve açık tema
- Ayarlar VLC gibi bölümlü olsun

## 10. Uygulayıcıya bırakılanlar (Claude'un kararları)
- Proje konumu: `F:\VOC`
- WPF-UI ve CommunityToolkit.Mvvm seçimi, ikon seti (Fluent System Icons)
- Vurgu rengi mor→pembe; simgenin tam çizimi
- Ayar bölümlerinin içeriği (yukarıdaki tablo)
- M3U'da film/dizi ayrımını URL'ye bakarak yapmak
- Önbellek süresi varsayılan 24 saat, altyazı kodlaması varsayılan Windows-1254
- Şifre saklama: Windows DPAPI (CurrentUser)
