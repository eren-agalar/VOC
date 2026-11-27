# Üçüncü taraf bileşenler

VOC'un kendi kaynak kodu MIT lisanslıdır (bkz. `LICENSE`). Uygulama aşağıdaki bileşenleri **dinamik olarak** kullanır; her biri kendi lisansına tabidir.

| Bileşen | Lisans | Kaynak |
|---|---|---|
| LibVLC (VideoLAN.LibVLC.Windows) | LGPL-2.1-or-later | https://code.videolan.org/videolan/vlc |
| LibVLCSharp / LibVLCSharp.WPF | LGPL-2.1-or-later | https://code.videolan.org/videolan/LibVLCSharp |
| WPF-UI (lepoco) | MIT | https://github.com/lepoco/wpfui |
| CommunityToolkit.Mvvm | MIT | https://github.com/CommunityToolkit/dotnet |
| Microsoft.Extensions.DependencyInjection | MIT | https://github.com/dotnet/runtime |
| System.Security.Cryptography.ProtectedData | MIT | https://github.com/dotnet/runtime |

## LGPL notu

LibVLC ve LibVLCSharp, uygulamanın yanındaki ayrı DLL dosyaları olarak dağıtılır (`libvlc/` klasörü ve `LibVLCSharp*.dll`). Kullanıcılar bu kütüphaneleri uyumlu başka sürümlerle değiştirebilir. Kaynak kodlarına yukarıdaki bağlantılardan ulaşılabilir. LGPL-2.1 metni: https://www.gnu.org/licenses/old-licenses/lgpl-2.1.html
