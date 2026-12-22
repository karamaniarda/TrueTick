# TrueTick — Proje Anayasası

Bu kurallar yalnızca TrueTick'e özgüdür; her görevde istisnasız uygulanır.

## 1. Ürün Felsefesi
- Sıfır arka plan servisi/süreci: aç, uygula, kapat.
- Anti-cheat ile temas yok (`OpenProcess`, hook, sürücü, `HVCI/VBS` yok).
- Plasebo veya kara liste ayarları yasak.
- Açılış her zaman salt-okunur kalır; manifest eklense bile UAC zorlanmaz.
- Üçüncü parti süreç öldürme (`Process.Kill`) yasak; MSI Mode yalnızca salt-okunur teşhistir.

## 2. Görsel Sistem
- Saf Nötr Grafit koyu tema (`#1F2023` Rail / `#252629` Tuval / `#2C2D31` Kart / `#34363B` Hover / `#292B30` Aktif Rail / `#11825A` tek dolu CTA / `#7CC0F2` teknik vurgu / `#34D399` klasik yeşil & Tanılama sağlıklı değerleri / `#D6D9E0` Tanılama kategori/rol gümüşü / `#F5A623` uyarı amberi / `#F87171` hata; sıfır mavi ton, tuvalde sıfır sis); yalnızca tanımlı XAML fırçaları (`LinearGradientBrush` / `SolidColorBrush`, `DrawingBrush` yasak) kullanılır, sabit hex yasak. "Tek Katman Işık" kuralı esastır: yalnız iç kutuları `InfoBox*Brush` ile parlayan kapsayıcılar (ör. `Öncelikli Eylemler`, `Olay ve Sürücü` üst sayaç şeridi, 3 Adımlı Onarım Stepper) ve yoğun renkli rozetli listeler nötr (`CardSurfaceNeutralBrush`) kalır; iç satırları koyu nötr olan `Tanılama` (`Olaylar`, `Sürücü Yaşı`, `MSI Mode`), `Bakım` ve `Yedekler` kapsayıcıları dahil ana bilgi/eylem kartları sakin sekme ışığını taşır.
- Sol rail `180 px` genişlikte (`42 px` düğme yüksekliği, `17 px` vektör sönük→parlayan LED sekme ikonları `~%48 -> %100`, hover'da hafif sekme renk dolgusu, `RAPORLAR` bloğu altında tek tık `Yedek Klasörü` kısayolu ve alt satırda `v1.3 · Portable` kısa sürüm etiketi; teknik SemVer `1.3.0` `.csproj`'ta korunur), 5 renkli akışkan damla (`Özet` `#34D399` | `Optimizasyon` `#8F85F8` | `Tanılama` `#F2C94C` | `Bakım` `#DF6482` | `Yedekler` `#5DA9F6`) aktif 2 parçalı damlada, sekme ikonunda (`150 ms ColorAnimation`, döndürme/ölçekleme yok), aktif sekme yumuşak renk dolgusunda ve pencere üst `1 px` çizgisi + sol rail/içerik dikey `1 px` T-birleşiminde (`220 ms ColorAnimation`) kullanılır.
- Tipografi 5 kademe: `10 / 11.5 / 13 / 15 / 20`; Windows 11 native `Segoe UI Variable Display` (`20 / 15 px` başlıklar) + `Segoe UI Variable Text` (`13 / 11.5 / 10 px` gövde, menü, buton, etiketler) + `Cascadia Mono` yalnızca saf sayısal/sürüm/kod/yol verilerinde kullanılır.
- Kart şeridi `2 px`; tıklama ölçeği `0.950`; `BitmapCache`, `BlurEffect`, `MouseMove` Reveal, `Mica` ve `RepeatBehavior="Forever"` yasak (boşta `%0 GPU`).
- Beyaz Windows `MessageBox` yerine temalı onay/hata penceresi kullanılır.
- Pencere sabit `1160×720` (`CanMinimize`, `ResizeBorderThickness="0"`, yalnız `1160×720`'den küçük çalışma alanlarında açılış sığdırma korumalı), `PerMonitorV2` DPI-farkında ve 5 sekme (`Özet · Optimizasyon · Tanılama · Bakım · Yedekler`) düzenindedir; yalnızca sekme içerik alanı gerektiğinde dikey kayar.
- Yapay tarama beklemesi eklenmez (`900 ms` [`260/360/280 ms`] vektör `LogoIntroOverlay` arka plandaki açılış taramasına tam paralel çalışır, `0 ms` yapay tarama beklemesi; `120 ms` sıfır-offscreen-Opacity yönlü sekme geçişi [`±6 px`], `100 ms` saf `TranslateTransform` segment kayması [`4 px`], `Preset C` 2 parçalı overshoot'lu kopan damla [`275 ms`, mesafe-orantılı `ScaleY 1.65–2.65x`, `24 ms` kopma, `3–5.5 px` hedef taşması, `0.82` oturma], hareketli damla/hap kapsüllerinde `UseLayoutRounding="False"`, 6 tarama/yenile butonunda ortak süreç→çizilerek gelen tik geri bildirimi, aktif monitör Hz'ine kilitli dinamik `60–240 fps` senkron); Windows sistem animasyonları kapalıysa tüm uygulama animasyonları devre dışı kalır.

## 3. Dil, Ton ve Sözlük Kuralları
- Kart başlığında ve yüzeyinde teknik kısaltma, kayıt anahtarı ve spesifik uygulama adı yasak; tüm teknik kanıt 3 bölümlü `ⓘ` detayındadır (`ⓘ` 1. bölüm 2 cümlelik somut etki anlatır).
- `v1.3` itibarıyla tek durum sözlüğü: `Aktif`, `Uygulanabilir`, `Gerekmez`, `Manuel` (+ `Değişmiş`).
- Çekirdek karşılıklar iki dilde de birebir çeviri değil doğal kullanıcı/mühendislik dilindedir: `Temel Ayarlar / Core Tweaks`, `Teknik Özet / System Snapshot`, `Değişiklik Özeti / Change Summary`, `Bu sistemde gerek yok / Not needed on this PC`.
- Yasaklı yapay/çeviri kalıpları: TR (`hijyen`, `deterministik`, `brifing`, `freni`, `sürüklenme`, `drift`, `hizala`, `refleksif`, `iyileştirilebilir`, `güvenli temel`, `zayıflatma`, `izlek`, `yalnızca salt-okunur`); EN (`hygiene`, `deterministic proof`, `briefing`, `brake`, `drifted`, `realign`, `reflexive`, `safe baseline`, `improvable`, `tiered engine`).
- Ton ve hitap birliği: `sen` hitabı kesinlikle yasaktır; aksiyon düğmeleri kısa ve doğrudan (`Uygula`, `Geri Al`, `İncele`), açıklamalar nötr/edilgen, kullanıcıya doğrudan seslenen onay/hata/uyarı metinleri sakin ve tutarlı `siz` dilindedir. Türkçe başlıklarda `&` yerine `ve` kullanılır.
- Tüm donanım karar kuralları saf ve test edilebilir `AdvisorEngine` içinde toplanır; sekmelerin tepesine ayrı brifing çubuğu eklenmez.
- UI ve dokümantasyonda sahte "AI/FPS booster" iddiası ve emoji başlık şablonu yasaktır; donanım eşikleri deterministik ve savunulabilir kalır.

## 4. Güvenlik & Geri Alma
- Geri alınabilir her yazmadan önce atomik yedek (`BackupManager`; isteğe bağlı `safe_temp_cleanup` bakım aracı hariç — 5 şeffaf kategori: Kullanıcı Temp, CrashDumps, WER, Admin Sistem Temp ve varsayılan işaretsiz Admin `MEMORY.DMP`/`Minidump`). `Prefetch`, `SoftwareDistribution`, `Delivery Optimization`, `thumbcache`, `CBS.log`, shader önbellekleri ve NVIDIA kayıt klasörleri kesinlikle hariçtir.
- Mevcut sıkı kullanıcı ayarı asla gevşetilmez (`AllowTelemetry 0 -> 1` ve servis `4 -> 3` yasak).
- `BackupManager` içinde sessiz `catch { }` yasak; hata günlüğe yazılır.
- ACL/UCPD nedeniyle atlanan kullanıcı anahtarları (ör. `HKCU\...\TaskbarDa`) sahte `[DRIFT]` üretmemeli; mümkün olan yerlerde resmi `HKLM` makine politikası tercih edilir.
- Farklı hesapla yönetici yükseltmesinde `HKCU` yazan tüm modüller kilitlenir ve uyarı gösterilir.
- Yeniden başlatma komutlarında anlık `/t 0` yasaktır; en az `5 sn` gecikme (`/t 5`) ve iptal (`/a`) seçeneği sunulur.
- Sistem Sağlığı (`DISM`/`SFC`) iptal düğmesi yalnızca salt-okunur doğrulamada (`sfc /verifyonly`) aktiftir; onarım aşamasında (`DISM /RestoreHealth` → `sfc /scannow`) süreç yarıda kesilmez ve öncesinde geri yükleme noktası denenir.
- Her yeni modül geri alma testi ve donanım eşiği testiyle gelir.
- Testler `DiagnosticLog.OverrideDirectory` ve geçici dizinlerle izole çalışır; `%LOCALAPPDATA%\TrueTick` ve canlı sistem ayarlarına asla dokunmaz.

## 5. Mimari & Tek Kaynak Sürüm
- Saf karar/sıralama/durum mantığı `Services/` içinde test edilebilir kalır; `MainWindow.xaml.cs` ince tutulur.
- Sekme başına `UserControl`, paylaşılan ince `AppSession`, tek `SafeAsync` sarmalayıcı ve merkezi `Strings` tablosu kullanılır.
- Arka plan thread'lerinden (`AppDomain.UnhandledException` vb.) WPF UI açılırken `Dispatcher` kapanış durumu (`HasShutdownStarted`/`HasShutdownFinished`) ve `CheckAccess()` zorunlu kontrol edilir.
- Sürüm yalnızca `.csproj` `<Version>` alanından okunur.
- Tek-dosya publish daima sıkıştırmalı profille yapılır (`-p:EnableCompressionInSingleFile=true`, `~62 MB`).
- Testler repo kökünü çalışma dizinine göre değil, `AppContext.BaseDirectory` üzerinden yukarı tarayarak bulur.

## 6. Kanıt & Repo Hijyeni
- Öncesi/sonrası kanıt ekranında yalnızca deterministik metrikler gösterilir (anlık oynayan boşta RAM/süreç sayısı yok).
- Uygulama içi ağ/telemetri geri bildirimi yasaktır; release çıktıları `SHA-256` ve GitHub Build Provenance ile doğrulanabilir sunulur.
- `bin/`, `obj/`, `dist/`, `*.zip` ve kişisel raporlar git'e girmez.
