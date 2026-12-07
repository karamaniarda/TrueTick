# Changelog

Bu projedeki tüm önemli değişiklikler bu dosyada belgelenir.
Biçim [Keep a Changelog](https://keepachangelog.com/tr/1.1.0/) standardını ve [Anlamsal Sürümleme (SemVer)](https://semver.org/) ilkelerini izler.

## [1.1.1] - 2026-12-07

### Eklenenler
* **Tek Örnek Kilidi (`Mutex`):** Uygulamanın ikinci kez açılması engellendi.
* **Servis Gevşetme Koruması:** `ServiceNative.EvaluateStartTypeTarget` ile `Devre Dışı (4)` olan servis `Elle (3)` hedefine çekilmez; `Devre Dışı (4) (Korunur)` olarak gösterilir (`WSAIFabricSvc`, `WerSvc`, `InventorySvc`).
* **Donanım Desteği:** Intel NIC EEE anahtarları (`EEELinkAdvertisement`, `ULPMode`, `ReduceSpeedOnPowerDown`), BitLocker durum kodları 5–8 Türkçe eşlemesi, Logitech G HUB (`lghub_agent`) algılama.
* **Arayüz:** `Pakette` / `Manuel` şerit ayrımı, "Güvenli Temel: X / Y Hazır" çubuğu, tıklanabilir darboğaz kartları, 3 bölümlü `ⓘ` detayı, akıllı kart sıralaması, işlem sonrası özet / yeniden başlatma şeridi.
* **Testler:** `17` → `29` deterministik test (`29/29 PASS`).

### Değişenler
* **Keskin Logo:** `truetick-logo.png` (`256×256`, gömülü `Resource`) ve çok katmanlı `truetick.ico`; 4 kol %25 inceltildi.
* **Kart Şeridi:** Sol vurgu şeridi `3 px` → `2 px`.
* **Sade Dil:** 20 modülün kart özetleri sade Türkçeye çevrildi; kart yüzeyinde uygulama adı yok, 7 tekil kategori.
* Düğmelerde üzerine gelme vurgusu ve basma (`0.97`) geri bildirimi.

### Düzeltilenler
* **NVIDIA Instant Replay:** `DwmDvrEnabledV1` değerine dokunulmaz (anında kapanma sorunu giderildi).
* **Masaüstü AMD iGPU:** `EnableUlps` koruması.
* **Masaüstü GPU Yönlendirme:** `IsLaptop == false` iken otomatik öneri kapatıldı, çakışma uyarısı eklendi.
* **Telemetri:** `AllowTelemetry = 0` değeri `1`'e yükseltilmez.
* **Çekirdek Park Etme:** Homojen CPU'larda `CPMINCORES1` atlanır.
* **Geçici Dosya Temizliği:** `\.net\` klasörü ve çalışan uygulama dizini hariç tutulur.
* **NVIDIA `FvSvc`:** Durum etiketleri netleştirildi (`Varsayılan` / `Frenli`).

## [1.1.0] - 2026-12-05

### Eklenenler
* **Modüler Motor & 3 Katmanlı Simetrik Güvenlik Ayrımı (`Services/Modules/`):** `IOptimizationModule` arayüzü ve `ModuleTier` (`Recommended` / `Optional` / `Maintenance`) ayrımı ile 7 modülden **20 modüle** çıkarıldı (**10 `Recommended` (5×2)**, **8 `Optional` (4×2)**, **2 `Maintenance` (1×2)**). *"Önerilenleri Uygula"* yalnızca `Tier == Recommended && AutoRecommended == true` modülleri uygular.
* **Sabit Boyutlu Tek Koyu Arayüz (`1020×640`), Üst Sekmeler & `ⓘ` Detay Overlay:** Açık Tema ve sol menü kaldırıldı; `WindowChrome` tabanlı tek parça koyu obsidyen üst çubuk (`#0D1014` / `#11151B` / `#151A22` / `#10E593`), kaydırmasız 2 sütunlu sade Türkçe kartlar, `ESC` ile kapanan `ⓘ` Detay / İşlem Günlüğü / Kanıt overlay'leri, okunur CPU çekirdek özeti (`4 P-Core + 4 E-Core`) ve okunur Türkçe modül adlarıyla `Yedekler` listesi eklendi.
* **Logo Vektör Onarımı (`truetick-icon.svg` & 7 Katmanlı `truetick.ico`):** Sağ üst crosshair 4 eşit simetrik beyaz kol + merkez `#10E593` kare nokta ile 16–256 px katmanlarda piksel düzeyinde net okunacak şekilde yenilendi.
* **Yeni Önerilen (`Recommended`, 10) & İsteğe Bağlı (`Optional`, 8) Modüller:** Fare Doğrudan Giriş (`mouse_raw_precision`, canlı `SPI_SETMOUSE`), GPU Sunum & Sürücü Hijyeni (`gpu_presentation_hygiene` — HAGS `>= 6 GB` dGPU VRAM koruması, global FSO, NVIDIA `DwmDvrEnabledV1`, AMD `EnableUlps`), Ethernet EEE Koruması (`ethernet_eee_guard`), USB 3 Link Power Management (`usb_power_guard`), Hibrit CPU Class 1 P-Core `LATENCYHINTEPP1`/`LATENCYHINTPERF1` + Win11 `ActiveOverlayAcPowerScheme` hizalaması ve Spotify `prefs` donanım hızlandırma onarımı.
* **İsteğe Bağlı / Uzman (`Optional`, 8):** `win_telemetry_edge_guard` (SKU uyumlu), `global_timer_res`, `nvidia_fvsvc_dgpu_sleep` (NVIDIA hibrit laptoplar), `net_rsc_flowcontrol`, `win11_ai_widgets_brake` (resmi politikalarla, ACL bozmadan), `dwm_mpo_toggle`, `desktop_core_parking_off` (laptop ısı/fan uyarılı), `os_services_faststartup` (IOCTL SSD doğrulamalı `SysMain`).
* **Yeni Bakım (`Maintenance`) Modülleri (2):** `broken_tweak_repair` ve `safe_temp_cleanup` (`NVIDIA\DXCache`, `AMD\DxCache`, `D3DSCache` kesinlikle hariç).
* **Akıllı Darboğaz Avcısı & Sıfır-Daemon Drift Tespiti:** Tek kanal RAM + yüksek boşta RAM (`>= %75`) + `16 GB` APU/UMA sıkışması, `Uptime > 5 gün`, `cfgmgr32.dll` PCIe hat genişliği düşüşü, zorlanmış HPET, kapalı TRIM, karma Hz çoklu ekran (`Mixed-Hz`) ve Pilde 60 Hz (`Info`) vs Prizde 60 Hz (`Warn`) tespiti. Açılışta sürüklenen yedekli ayarlar için üst şeritte tek tıkla *"Sürüklenen Ayarları Onar"* ve uygulama sonrası `Öncesi → Sonrası` kanıt özeti.
* **Taşınabilir Profil (`.truetick.json`) & CLI Desteği:** Kişisel veri/yol içermeyen profil dışa/içe aktarma (`ProfileManager`) ve GUI açmadan çalışan `TrueTick.exe --export-report <dosya.md>` ile `TrueTick.exe --apply-profile <profil.truetick.json>` komut satırı arayüzü.
* **Genişletilmiş Test Paketi (`17/17 PASS`):** Mevcut 9 teste ek olarak 8 yeni izole, deterministik test (jeton-korumalı `UserGpuPreferences`, `ActiveOverlayAcPowerScheme`, Dual-CCD Ryzen X3D & HAGS VRAM kuralı, çok türlü atomik `BackupManager` & aktif plan koruması, kısa kullanıcı adı maskeleme, `.truetick.json` şema doğrulama, Drift & Akıllı Darboğaz + VPN filtresi, Laptop PCIe `x8`/`x4` + Masaüstü `x8` + MPO-farkındalıklı `Mixed-Hz` ve `10/8/2` simetri).

### Düzeltilenler & Sertleştirme (Faz 0)
* **Jeton-Korumalı `UserGpuPreferences` + Self-Healing:** Mevcut `AutoHDREnable`, `SwapEffectUpgradeEnable`, `AppStatus` bayraklarını ezmeden yalnızca `GpuPreference` jetonunu güncelleyen/kaldıran ayrıştırıcı; diskte artık olmayan eski `Discord\app-*` ve `Opera GX\*` sürüm kayıtlarının yedekli temizliği.
* **Native `powrprof.dll` P/Invoke:** Tarama/yazmada 7–15 `powercfg.exe` alt süreci yerine doğrudan `powrprof.dll` kullanımı (`<1 ms`).
* **Doğrudan `\\.\C:` Depolama Tespiti:** Sabit `Services\disk\Enum\0` varsayımı yerine yönetici izni gerektirmeyen `IOCTL_STORAGE_QUERY_PROPERTY` ile NVMe (`BusType == 0x11`) ve SSD (`IncursSeekPenalty == false`) doğrulaması.
* **`BackupManager` Atomik Kayıt & Çoklu Tür Desteği:** `DWord`, `QWord`, `String`, `ExpandString`, `MultiString`, `Binary` (base64) + `ServiceStartTypeBackupEntry`, `ScheduledTaskBackupEntry`, `JsonFileBackupEntry`; mutasyon sonrası atomik `.tmp -> Move` kaydı; `RestoreAll` sırasında kullanıcının mevcut aktif güç planının korunması ve gerçek Windows 11 varsayılanlarına geri dönüş.
* **Saha Testi UX & Teşhis Düzeltmeleri:** `eDP (11)` / `LVDS (6)` dahili ekran etiketi, `Speed > 0` + Default Gateway öncelikli VPN/sanal ağ adaptör filtresi, AMD `8050S`/`8060S` & `R7` APU iGPU algılama, genişletilmiş ses yazılımı koruması (`Equalizer APO`, `Realtek/DTS`, `Waves MaxxAudio`, `FXSound`), kısa/yaygın kullanıcı adlarında (`Pro`, `AMD`, `Can`) güvenli yol-sınırlı gizlilik maskeleme, `TrueTick_Teshis_<Etiket>_yyyyMMdd_HHmm.md` rapor adı, `stepFloorMs` yapay gecikmesinin kaldırılması, `SemaphoreSlim` tarama/uygulama kilidi ve yedekli `Improvable` modüllerde `Geri Al` butonunun açık kalması.

---

## [1.0.0-beta] - 2026-12-05

### Eklenenler
* **Sıfır Arka Planlı ("Aç-Ayarla-Kapat") Windows 11 Masaüstü Uygulaması (`TrueTick`):** Harici NuGet paketi olmadan `.NET 10 / WPF (x64)` üzerinde çalışan, pencere kapandığında servis, zamanlanmış görev veya başlangıç kaydı bırakmayan mimari.
* **Evrensel Donanım & Sistem Sensörleri:** CPU topolojisi, SMBIOS Type 17 RAM, fiziksel GPU & sürücü tespiti, EDID monitör adı ve Hz denetimi, depolama (`C:`), ağ, işletim sistemi/çalışma süresi ve başlangıç uygulamaları.
* **7 Donanıma Duyarlı, Geri Alınabilir Optimizasyon Modülü** ve 9 deterministik kenar-durum testi.
