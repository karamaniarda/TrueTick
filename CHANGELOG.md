# Changelog

Bu projedeki tüm önemli değişiklikler bu dosyada belgelenir.
Biçim [Keep a Changelog](https://keepachangelog.com/tr/1.1.0/) standardını ve [Anlamsal Sürümleme (SemVer)](https://semver.org/) ilkelerini izler.

## [1.0.0-beta] - 2026-12-05

### Eklenenler
* **Sıfır Arka Planlı ("Aç-Ayarla-Kapat") Windows 11 Masaüstü Uygulaması (`TrueTick`):** Harici NuGet paketi olmadan `.NET 10 / WPF (x64)` üzerinde çalışan, pencere kapandığında servis, zamanlanmış görev veya başlangıç kaydı bırakmayan mimari.
* **Evrensel Donanım & Sistem Sensörleri:**
  * İşlemci çekirdek topolojisi (`GetSystemCpuSetInformation` ile P/E ve 3+ katmanlı çekirdek sınıfları).
  * Bellek (`GlobalMemoryStatusEx` + SMBIOS Type 17 kurulu kapasite, dolu slot ve `MT/s` hızı).
  * Ekran kartı, sürücü sürümü/tarihi ve sanal ekran bağdaştırıcısı filtreleme (`Parsec`, `spacedesk`, `OBS`, `Virtual/Indirect Display`, `VMware`, `VBox` vb.).
  * Gerçek EDID monitör adı (`QueryDisplayConfig` / `DisplayConfigGetDeviceInfo`) ve yenileme hızı (`Hz`) denetimi.
  * Depolama (`C:`) arayüzü (`NVMe`/`SATA`) ve doluluk analizi, aktif ağ bağlantısı, Windows 11 Build `>= 22000` sürüm/çalışma süresi (`Uptime`) ve etkin başlangıç uygulama sayısı.
* **7 Donanıma Duyarlı, Geri Alınabilir Optimizasyon Modülü:** Oyun Tepkisi & Ağ Zamanlayıcısı, NVMe APST Gecikme Koruması, USB Seçici Askıya Alma Koruması, Hibrit İşlemci EPP Dengesi, Çift GPU Uygulama Yönlendirmesi, Oyun Modu & GameDVR Temizliği, Ses Hattı & Saf Stereo (`DisableSysFx`).
* **OEM & Ses Yazılımı Korumaları:** `OMEN Gaming Hub`, `Armoury Crate`, `Lenovo Vantage`, `MSI Center` tespitinde Akıllı Bulgular güç modu uyarısı; `Logitech G HUB`, `SteelSeries GG/Sonar`, `Razer Synapse`, `Nahimic`, `Dolby Access` tespitinde `DisableSysFx` modülünün otomatik önerilerden (`AutoRecommended = false`) hariç tutulması ve satır uyarısı.
* **Kilitlemeyen Akıllı Geri Yükleme Noktası:** Yönetici yetkisinde 24 saatte en fazla bir kez `srclient.dll` (`SRSetRestorePointW`) ile Windows Sistem Geri Yükleme Noktası oluşturma (Sistem Koruması kapalıysa işlemi durdurmadan JSON yedeğiyle devam eder).
* **Atomik & Modül Eşlemeli JSON Yedekleme + Geriye Dönük Yedek Göçü:** Yalnızca değişen kayıtların `%LOCALAPPDATA%\TrueTick\Backups\` altında `SourceModuleId` etiketiyle saklanması, `Önerilenler Paketi` içinden tekil modül geri alımında kullanıcının gerçek eski değerlerinin kurtarılması ve eski uygulama veri klasöründeki mevcut yedeklerin silmeden, çakışmada ezmeden `%LOCALAPPDATA%\TrueTick` altına tek seferlik taşınması.
* **Sıfır NuGet Kenar-Durum Test Paketi (`tests/TrueTick.Tests`):** 9 deterministik test (çok dilli `powercfg`, kısmi paket geri alma, sanal/hibrit GPU sınıflandırma, 3 katmanlı CPU & eksik `PERFEPP1`, ses yazılımı koruması, bozuk JSON dayanıklılığı, gizlilik maskeleme, eski yedek göçü ve kronolojik toplu geri alma / kısmi NVMe koruması).

### Güvenlik & Sertleştirme
* Dile bağımlı kelime aramayan GUID + konum + hex tabanlı çok dilli `powercfg` ayrıştırıcısı ve tam yol (`SystemDirectory\powercfg.exe`) sabitlemesi.
* 3+ katmanlı hibrit CPU'larda `AutoRecommended = false` koruması ve hem `PERFEPP` hem `PERFEPP1` okunamıyorsa modülün `NotApplicable` durumuna alınması.
* `MMDevices` ses hattında `TrustedInstaller` ACL izinlerine dokunmadan yalnızca `SeBackupPrivilege` + `SeRestorePrivilege` (`REG_OPTION_BACKUP_RESTORE`) kullanımı.
* Global hata yakalayıcı (`%LOCALAPPDATA%\TrueTick\crash.log`) ve Markdown teşhis raporunda `%USERPROFILE%`, kullanıcı adı ve bilgisayar adı gizlilik maskelemesi.

### Bilinen Sınırlar
* Tek dosya taşınabilir `TrueTick.exe` ticari kod imzalama sertifikası ile imzalanmadığından ilk çalıştırmada Windows SmartScreen uyarısı verebilir (`README.md` içinde `SHA-256` doğrulaması sağlanır).
* OEM kontrol yazılımlarında güç/performans profili değiştirilmesi Windows güç planı (`powercfg`) değerlerini sıfırlayabilir.
