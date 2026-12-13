# TrueTick — Proje Anayasası

Bu kurallar yalnızca TrueTick'e özgüdür; her görevde istisnasız uygulanır.

## 1. Ürün Felsefesi
- Sıfır arka plan servisi/süreci: aç, uygula, kapat.
- Anti-cheat ile temas yok (`OpenProcess`, hook, sürücü, `HVCI/VBS` yok).
- Plasebo veya kara liste ayarları yasak.
- Açılış her zaman salt-okunur kalır; manifest eklense bile UAC zorlanmaz.
- Üçüncü parti süreç öldürme (`Process.Kill`) yasak; MSI Mode yalnızca salt-okunur teşhistir.

## 2. Görsel Sistem
- Obsidyen + nanomint koyu tema; yalnızca tanımlı XAML fırçaları kullanılır, sabit hex yasak.
- Tipografi 5 kademe: `10 / 11.5 / 13 / 15 / 17`.
- Kart şeridi `2 px`; tıklama ölçeği `0.97`.
- Beyaz Windows `MessageBox` yerine temalı onay/hata penceresi kullanılır.
- Pencere `1020×640` sabit ve 5 üst sekme (`Özet · Optimizasyon · Oyun · Bakım · Yedekler`) düzenindedir; yalnızca sekme içerik alanı gerektiğinde dikey kayar.
- Yapay tarama beklemesi eklenmez (`150 ms` içerik fade-in, `135 ms` sekme geçişi; mevcut `900 ms` `LogoIntroOverlay` açılış geçişi `v1.3.0`'da kaldırılacak); Windows sistem animasyonları kapalıysa tüm uygulama animasyonları devre dışı kalır.

## 3. Dil & UX
- Kart başlığında ve yüzeyinde teknik kısaltma, kayıt anahtarı ve spesifik uygulama adı yasak; tüm teknik kanıt 3 bölümlü `ⓘ` detayındadır.
- `v1.2` itibarıyla tek durum sözlüğü: `Aktif`, `İyileştirilebilir`, `Gerekmez`, `Manuel`.
- Tüm refleksif donanım karar kuralları saf ve test edilebilir `AdvisorEngine` içinde toplanır; sekmelerin tepesine ayrı brifing çubuğu eklenmez.
- UI ve dokümantasyonda sahte "AI/FPS booster" iddiası ve emoji başlık şablonu yasaktır; donanım eşikleri deterministik ve savunulabilir kalır.

## 4. Güvenlik & Geri Alma
- Geri alınabilir her yazmadan önce atomik yedek (`BackupManager`; isteğe bağlı `safe_temp_cleanup` bakım aracı hariç — `%LOCALAPPDATA%\Temp` ve `CrashDumps` kalıcı temizler).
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
