<div align="center">

<img src="docs/images/banner.png" alt="LR Media Downloader" width="100%">

<h3>YouTube, Instagram, X ve 1.300'den fazla siteden video, ses ve müzik indiren hızlı ve sade bir Windows uygulaması</h3>

<p>
  <a href="../../releases/latest"><img src="https://img.shields.io/badge/s%C3%BCr%C3%BCm-1.0.0-4c8dff?style=flat-square" alt="Sürüm"></a>
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078d6?style=flat-square" alt="Platform">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8-512bd4?style=flat-square" alt=".NET Framework 4.8">
  <img src="https://img.shields.io/badge/aray%C3%BCz-T%C3%BCrk%C3%A7e-e30a17?style=flat-square" alt="Arayüz Türkçe">
  <a href="LICENSE"><img src="https://img.shields.io/badge/lisans-MIT-22c55e?style=flat-square" alt="Lisans MIT"></a>
</p>

<p>
  <a href="../../releases/latest"><b>⬇️ İndir</b></a> ·
  <a href="#özellikler">Özellikler</a> ·
  <a href="#ekran-görüntüleri">Ekran görüntüleri</a> ·
  <a href="#kurulum">Kurulum</a> ·
  <a href="#kullanım">Kullanım</a> ·
  <a href="#sık-sorulan-sorular">SSS</a> ·
  <a href="#kaynaktan-derleme">Derleme</a>
</p>

</div>

---

**LR Media Downloader**, bir bağlantıyı yapıştırıp istediğin kalitede indirmeni sağlayan ücretsiz ve açık kaynaklı bir masaüstü uygulamasıdır. Videoyu 4K'ya kadar, sesi MP3'ten FLAC'a kadar istediğin biçimde kaydedebilirsin. İndirmeden önce içeriği uygulamanın içinde izleyebilir, yalnızca istediğin bölümü kırpıp indirebilirsin.

- **Kurulum gerektirmez.** Yaklaşık 1 MB'lık tek bir `.exe` dosyasıdır.
- **Reklam, hesap ve veri toplama yoktur.**
- **İndirme motoru kendini günceller.** Arka planda güçlü ve sürekli güncellenen [yt-dlp](https://github.com/yt-dlp/yt-dlp) çalışır. Siteler değiştikçe uygulama motoru kendiliğinden günceller.

<div align="center">
  <img src="docs/images/video.png" alt="Video Downloader: bağlantı incelemesi ve kalite seçimi" width="90%">
</div>

## Özellikler

### 🎬 Video indirme
- **144p'den 8K'ya kadar** her çözünürlük; 60 FPS ve HDR dahil. Her seçenekte yaklaşık dosya boyutu görünür.
- **Dosya biçimi:** MP4 (en uyumlu), MKV, WEBM ya da sitenin verdiği orijinal biçim.
- **Uyumluluk modu:** MP4 seçildiğinde aynı çözünürlükte H.264 / AAC tercih edilir. Böylece dosya telefon, TV ve tüm oynatıcılarda açılır.
- **Altyazılar:** İstediğin dilde; videoya gömülü ya da ayrı `.srt` dosyası olarak.
- **Ekstralar:** Kapak resmi, başlık ve açıklama bilgileri, bölüm işaretleri, SponsorBlock ile sponsor bölümlerini atlama.
- **Tüm formatlar:** Sitenin sunduğu her akışı kodek, bit hızı ve boyutuyla görüp tam olarak istediğini seçebilirsin.

### 🎵 Ses ve müzik indirme
- **MP3, M4A, OPUS, FLAC, WAV** ya da dönüştürmeden orijinal biçim.
- **Kalite:** En iyi, 320, 256, 192 veya 128 kbps.
- **Albüm kapağı ve etiketler** (başlık, sanatçı, albüm, tarih) dosyaya yazılır, müzik çalarlarda düzgün görünür.
- **Adla arama:** Bağlantı yerine şarkı adı yazarsan YouTube'da aranır ve sonuçlardan istediklerini seçersin.

### ✂️ Önizle ve kırp
- İçeriği indirmeden önce **uygulamanın içinde izle ya da dinle**.
- Zaman çizelgesinde **sesin dalga formu** görünür. İndirmek istediğin bölümü iki tutamacı sürükleyerek seç.
- "Başlangıç burası / Bitiş burası" düğmeleri, ← → tuşlarıyla ince ayar ve elle zaman yazma desteklenir.
- YouTube gibi sitelerde önizleme 1080p'ye kadar keskin oynar ve anında sarılır. Yalnızca HLS akışı olan sitelerde (SoundCloud, Dailymotion…) önizleme ffmpeg ile anlık dönüştürülür.

### 📋 Oynatma listeleri ve toplu indirme
- Oynatma listeleri, kanallar ve albümler öğe öğe listelenir. İstediklerini seç, tek seferde indir.
- Birden fazla bağlantıyı alt alta yapıştırırsan hepsi toplu indirilir.

### 📥 Download Manager
- Hız, kalan süre ve boyut canlı görünür.
- **Duraklat, sürdür, iptal et, tekrar dene.** Dosyayı aç ya da klasörde göster.
- Tümü / Aktif / Tamamlanan / Hatalı süzgeçleri ve listede arama vardır.
- Uygulama kapanırsa yarım kalan indirmeler kaydedilir ve tekrar açınca kaldığı yerden sürer.

### ⚡ Kolaylıklar
- **Pano yakalama:** Bir bağlantı kopyaladığında uygulama tek tıkla indirmeyi önerir.
- **Sürükle-bırak:** Bağlantıyı pencereye bırakabilir ya da sayfada <kbd>Ctrl</kbd> + <kbd>V</kbd> yapabilirsin.
- **Sistem tepsisi:** Pencereyi kapatsan da indirmeler sürer. Tepsi menüsünde aktif indirmeler ve kısayollar bulunur.
- **Bildirimler:** İndirme bitince bildirim gelir. Bildirime tıklamak dosyayı klasörde gösterir.
- **Giriş gerektiren içerikler:** Tarayıcı çerezleriyle gizli hesap ve yaş sınırlı videoları indirebilirsin.
- **Ayrıntılı ayarlar:** Proxy, hız sınırı, dosya adı şablonu, aynı anda 1–5 indirme ve Windows ile başlatma.

### 🪶 Hafif ve hızlı
- Arayüz, Windows'ta hazır gelen **Microsoft Edge WebView2** ile uygulamanın kendi penceresinde çizilir. Tüm arayüz dosyaları exe'nin içindedir.
- Uygulama **hiçbir port açmaz** ve yerel web sunucusu çalıştırmaz.
- Tepsideyken arayüz askıya alınır, böylece bellek kullanımı düşer ve boşta işlemci neredeyse hiç kullanılmaz.
- Önceden hazırlanan motor süreci ve sonuç önbelleği sayesinde bağlantı incelemesi birkaç saniye içinde biter.

## Ekran görüntüleri

<table>
  <tr>
    <td width="50%"><img src="docs/images/home.png" alt="Ana Menü"><p align="center"><b>Ana Menü</b><br><sub>Hızlı indirme kutusu ve bölümler</sub></p></td>
    <td width="50%"><img src="docs/images/trim.png" alt="Önizle ve kırp"><p align="center"><b>Önizle ve kırp</b><br><sub>Dalga formlu zaman çizelgesiyle bölüm seçimi</sub></p></td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/images/audio-search.png" alt="Audio Downloader"><p align="center"><b>Audio Downloader</b><br><sub>Adla arama, biçim ve kalite seçimi</sub></p></td>
    <td width="50%"><img src="docs/images/downloads.png" alt="Download Manager"><p align="center"><b>Download Manager</b><br><sub>Canlı hız, kalan süre ve dosya işlemleri</sub></p></td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/images/sites.png" alt="Desteklenen siteler"><p align="center"><b>Desteklenen siteler</b><br><sub>1.300'den fazla site, aranabilir liste</sub></p></td>
    <td width="50%"><img src="docs/images/settings.png" alt="Ayarlar"><p align="center"><b>Ayarlar</b><br><sub>İndirme, kalite, bağlantı ve motor ayarları</sub></p></td>
  </tr>
</table>

<sub>Ekran görüntülerindeki içerikler, Blender Foundation'ın Creative Commons lisanslı açık filmleridir.</sub>

## Desteklenen siteler

[yt-dlp](https://github.com/yt-dlp/yt-dlp) sayesinde **1.300'den fazla site** desteklenir. Bunlardan bazıları:

> YouTube · YouTube Music · Instagram · X (Twitter) · TikTok · Facebook · Twitch · Vimeo · SoundCloud · Reddit · Dailymotion · Bilibili · Bandcamp · Mixcloud · Kick · Rumble · Bluesky · Pinterest · Tumblr · VK · Niconico · TED ve daha fazlası

Listede olmayan sayfalardaki gömülü videolar ve doğrudan medya bağlantıları (`.mp4`, `.m3u8`, `.mp3`…) da çoğu zaman indirilebilir. Güncel tam liste uygulamadaki **Desteklenen siteler** sayfasındadır.

## Kurulum

**Gereksinimler**
- Windows 10 veya Windows 11 (64 bit)
- .NET Framework 4.8 ve Microsoft Edge WebView2 (ikisi de Windows'ta hazır gelir. WebView2 eksikse uygulama bunu söyler ve kurulum sayfasını açmayı önerir.)
- İlk açılış için internet bağlantısı

**Adımlar**
1. [**Releases**](../../releases/latest) sayfasından son sürümün `.zip` dosyasını indir.
2. Zip'i bir klasöre çıkar (ör. `Belgeler\LR Media Downloader`).
3. `LRMediaDownloader.exe` dosyasını çalıştır.
4. İlk açılışta indirme motoru (yt-dlp, ffmpeg ve Deno; toplam ~120 MB) resmi GitHub sürümlerinden bir kez indirilir. İlerleme Ana Menü'de görünür. Bittiğinde uygulama kullanıma hazırdır.

> [!NOTE]
> Uygulama dijital olarak imzalanmadığı için Windows SmartScreen ilk açılışta **"Windows bilgisayarınızı korudu"** uyarısı gösterebilir. **Ek bilgi → Yine de çalıştır** ile açabilirsin. Kaynak kodun tamamı bu depodadır. İstersen exe'yi [kendin derleyebilirsin](#kaynaktan-derleme).

**Kaldırma:** Ayarlar'dan *Windows ile başlat* seçeneğini kapat, uygulamadan çık ve exe'yi sil. Ayarları ve indirme motorunu da silmek istersen şu iki klasörü kaldır:
```
%APPDATA%\LR Media Downloader
%LOCALAPPDATA%\LR Media Downloader
```

## Kullanım

1. **Bağlantıyı kopyala.** Bir video, şarkı, oynatma listesi ya da kanal bağlantısını kopyala. Bağlantı yerine şarkı veya video adı da yazabilirsin.
2. **Bölümü seç.** Ana Menü'deki kutuya yapıştırıp **Video** ya da **Ses**'e bas.
3. **İncele.** Uygulama içeriğin bilgilerini, kapağını ve mevcut tüm kalite seçeneklerini birkaç saniye içinde listeler.
4. **Ayarla.** Çözünürlüğü veya ses kalitesini, dosya biçimini ve ekstraları seç.
5. **İstersen kırp.** **İzle ve bölüm seç** ile içeriği önizle ve yalnızca istediğin kısmı işaretle.
6. **İndir.** İndirme Download Manager'da başlar. Bittiğinde bildirim gelir; dosyayı oradan açabilir ya da klasöründe gösterebilirsin.

> [!TIP]
> - Oynatma listesi bağlantısı yapıştırırsan tüm öğeler listelenir. İstediklerini seçip tek seferde indirebilirsin.
> - Birden fazla bağlantıyı alt alta yapıştırarak toplu indirme yapabilirsin.
> - Bir bağlantı kopyaladığında uygulama açıksa tek tıkla indirmeyi önerir.
> - Dosyalar varsayılan olarak `İndirilenler\LR Media Downloader` klasörüne kaydedilir. Bunu Ayarlar'dan değiştirebilirsin.

## Sık sorulan sorular

<details>
<summary><b>Bir site indirmeyi reddediyor ya da hata veriyor. Ne yapmalıyım?</b></summary>

Siteler sık değiştiği için indirme motoru günde bir kez kendiliğinden güncellenir. Yine de sorun sürerse **Ayarlar → İndirme motoru → Şimdi güncelle**'yi dene. *Nightly* kanalı düzeltmeleri daha erken alır. Sorun devam ederse Download Manager'da satırdaki **…** düğmesiyle motorun kaydını aç ve bu kayıtla birlikte bir [issue](../../issues) oluştur.
</details>

<details>
<summary><b>"Bot olmadığını doğrula", gizli hesap ya da yaş sınırı uyarısı alıyorum.</b></summary>

**Ayarlar → Tarayıcı çerezleri** bölümünden siteye giriş yaptığın tarayıcıyı seç. Chrome ve Edge açıkken çerezleri okunamayabilir. Bu durumda uygulama çerezsiz devam eder ve nedenini söyleyen bir uyarı gösterir. En sorunsuz sonuç Firefox ile alınır.
</details>

<details>
<summary><b>Netflix, Spotify veya Disney+ içeriklerini indirebilir miyim?</b></summary>

Hayır. DRM korumalı içerikler indirilemez.
</details>

<details>
<summary><b>Uygulama internete ne gönderiyor?</b></summary>

Uygulamanın kendisi kullanım verisi toplamaz ve hiçbir yere göndermez. Hesap istemez, reklam içermez. Ağ bağlantıları yalnızca indirdiğin içeriğin sitesine (açtıysan SponsorBlock'a) ve indirme motorunu kurup güncellemek için GitHub'a yapılır.
</details>

<details>
<summary><b>Ayarlar ve indirme listesi nerede saklanıyor?</b></summary>

Ayarlar, indirme listesi ve log `%APPDATA%\LR Media Downloader` klasöründe tutulur. İndirme motoru ve önbellek `%LOCALAPPDATA%\LR Media Downloader` klasöründedir. `yt-dlp.exe`, `ffmpeg.exe` veya `deno.exe` exe'nin yanında ya da PATH'te varsa onlar kullanılır.
</details>

<details>
<summary><b>Pencereyi kapattım ama uygulama hâlâ çalışıyor.</b></summary>

Uygulama, indirmeler sürsün diye sistem tepsisinde çalışmaya devam eder. Tamamen kapatmak için tepsi simgesine sağ tıklayıp **Çıkış**'ı seç.
</details>

## Kaynaktan derleme

Visual Studio ya da başka bir araç gerekmez. Derleme, Windows'ta hazır gelen .NET Framework C# derleyicisiyle yapılır ve hiçbir şey indirilmez.

```powershell
git clone <bu deponun adresi>
cd LR-Media-Downloader
powershell -ExecutionPolicy Bypass -File build.ps1
```

Çıktı `dist\LRMediaDownloader.exe` dosyasıdır. Derleme sırasında:
- İkonlar ve web logosu `assets\logo.png` dosyasından üretilir.
- `src\web` klasöründeki tüm dosyalar exe'nin içine gömülür.

**Geliştirme seçenekleri**

| Parametre | Açıklama |
|---|---|
| `--webroot <src\web yolu>` | Arayüz dosyalarını yeniden derlemeden diskten okur |
| `--devtools` | WebView2 geliştirici araçlarını açar |
| `--no-ui` | Pencereyi açmadan, tepside başlatır |
| `<bağlantı>` | Uygulamayı verilen bağlantıyı inceleyerek açar |

<details>
<summary><b>Proje yapısı</b></summary>

| Yol | İçerik |
|---|---|
| `src/Program.cs` | Giriş noktası, tek kopya denetimi (named pipe) |
| `src/Window.cs` | WebView2 penceresi, istek yakalama ve askıya alma |
| `src/AppHost.cs` | Arayüzün istekleri: sayfa dosyaları, API, kapaklar ve önizleme (ağ sunucusu yoktur) |
| `src/ComStream.cs` | Yanıtları pencereye aktaran COM akışı |
| `src/Tools.cs` | İndirme motoru: yt-dlp, ffmpeg ve Deno'nun kurulumu ve güncellenmesi |
| `src/Media.cs` | Bağlantı analizi, sonuç önbelleği, küçük resimler, site listesi, pano izleme |
| `src/Preview.cs` | Uygulama içi önizleme ve ses dalgası |
| `src/Cover.cs` | Kapaklardaki şeritleri bulup gerçek alanı çıkarma |
| `src/Downloads.cs` | İndirme kuyruğu, ilerleme, duraklat / sürdür / iptal, kayıt |
| `src/TrayMenu.cs` | Sistem tepsisi menüsü |
| `src/Settings.cs`, `src/Util.cs`, `src/FolderPicker.cs` | Ayarlar, yardımcılar, klasör seçici |
| `src/web/` | Arayüz: HTML, CSS, JavaScript modülleri ve Inter yazı tipi |
| `assets/logo.png` | Uygulama logosu (ikonlar bundan üretilir) |
| `build.ps1` | Derleme betiği |

</details>

<details>
<summary><b>Nasıl çalışır?</b></summary>

- **Uygulama:** C# ile yazılmıştır ve .NET Framework 4.8 üzerinde çalışır.
- **Arayüz:** HTML / CSS / JavaScript ile yazılmıştır ve WebView2 içinde çizilir. Sayfa, yalnızca uygulamanın içinde geçerli olan `https://lrmedia.example/` adresinden yüklenir. Her istek WebView2'nin istek yakalama özelliğiyle doğrudan uygulamaya sorulur, dolayısıyla port ya da yerel sunucu yoktur.
- **Bağlantı analizi ve indirme:** yt-dlp ile yapılır. Dönüştürme, birleştirme ve önizleme ffmpeg ile yapılır. Deno, YouTube'un JavaScript doğrulamaları için yt-dlp tarafından kullanılır.
- **İlk açılış ve güncellemeler:** Araçlar ilk açılışta resmi GitHub sürümlerinden indirilir. yt-dlp günde bir kez denetlenir ve yeni sürüm, süren indirmeler beklemeden devreye alınır.

</details>

## Katkıda bulunma

Hata bildirimleri, öneriler ve pull request'ler memnuniyetle karşılanır.

- **Hata bildirimi:** [Issues](../../issues) sayfasından *Hata bildirimi* şablonuyla yeni bir kayıt aç. Uygulama ve yt-dlp sürümünü, bağlantıyı ve varsa motor kaydını ekle.
- **Kod katkısı:** Depoyu fork'la, değişikliğini yap ve `build.ps1` ile derlenip çalıştığını doğrula. Ardından bir pull request aç. Kod, Windows'taki yerleşik derleyiciyle derlenebilmesi için C# 5 sözdizimiyle yazılır.

## Yasal uyarı

Bu uygulama yalnızca indirme hakkına sahip olduğun içerikler için tasarlanmıştır. Telif haklarına ve sitelerin kullanım koşullarına uymak kullanıcının sorumluluğundadır. Geliştirici, uygulamanın kötüye kullanımından sorumlu tutulamaz. LR Media Downloader; YouTube, Instagram, X veya listelenen diğer sitelerin hiçbiriyle bağlantılı değildir.

## Teşekkürler

LR Media Downloader, şu açık kaynak projeler sayesinde mümkün:

| Proje | Kullanım | Lisans |
|---|---|---|
| [yt-dlp](https://github.com/yt-dlp/yt-dlp) | Bağlantı analizi ve indirme motoru | Unlicense |
| [FFmpeg](https://ffmpeg.org) ([yt-dlp/FFmpeg-Builds](https://github.com/yt-dlp/FFmpeg-Builds)) | Dönüştürme, birleştirme, önizleme | LGPL / GPL |
| [Deno](https://github.com/denoland/deno) | YouTube doğrulamaları için JavaScript çalışma ortamı | MIT |
| [Inter](https://github.com/rsms/inter) | Arayüz yazı tipi (exe'ye gömülü) | SIL OFL 1.1 |
| [Microsoft Edge WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) | Arayüzün çizildiği bileşen | Microsoft |

yt-dlp, FFmpeg ve Deno bu depoda bulunmaz. Kullanıcının bilgisayarına ilk açılışta kendi resmi sürümlerinden indirilir.

## Lisans

Bu proje [MIT Lisansı](LICENSE) ile lisanslanmıştır. Inter yazı tipi kendi lisansıyla ([OFL](src/web/fonts/OFL.txt)) dağıtılır.

---

<details>
<summary><b>🇬🇧 English</b></summary>

**LR Media Downloader** is a free, open-source Windows app for downloading video and audio from YouTube, Instagram, X and 1,300+ other sites, powered by [yt-dlp](https://github.com/yt-dlp/yt-dlp). The user interface is in Turkish.

- Video up to 8K (60 FPS, HDR) as MP4, MKV or WEBM, with subtitles, chapters and SponsorBlock.
- Audio as MP3, M4A, OPUS, FLAC or WAV, with cover art and tags. You can search by song name.
- An in-app preview player with a waveform timeline, so you can trim before downloading.
- Playlists, channels and batch links; a download manager with pause, resume and retry.
- A single portable ~1 MB `.exe` with no installer, ads or telemetry. The download engine installs and updates itself.

**Install:** Download the latest `.zip` from [Releases](../../releases/latest), extract it and run `LRMediaDownloader.exe`. It requires Windows 10/11 with WebView2, which is built in.

**Build:** Run `powershell -ExecutionPolicy Bypass -File build.ps1`. It uses the C# compiler that ships with Windows.

Licensed under the [MIT License](LICENSE).
</details>

<div align="center">
<sub>LR Media Downloader beğendiysen depoya ⭐ vererek destek olabilirsin.</sub>
</div>
