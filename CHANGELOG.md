# Changelog

Bu projedeki tüm önemli değişiklikler bu dosyada belgelenir.
Biçim [Keep a Changelog](https://keepachangelog.com/tr/1.1.0/) standardını ve [Anlamsal Sürümleme (SemVer)](https://semver.org/) ilkelerini izler.

## [1.2.1] - 2026-12-11

### Düzeltilenler
* **Geri Al → Onar Sahte Drift & Arşiv Ayrımı:** Tekil, paket içi kısmi ve `RestoreAll` geri alımları yalnızca başarılı olduğunda ilgili tüm eski yedek JSON kayıtlarını geçersizler (başarısız geri alımda dokunulmaz, arşiv dosyaları diskte korunur); `RestoreAll` geri alınmış kayıtları tekrar uygulamaz ve `Yedekler` sekmesi aktif yedeklerle arşivleri görsel/işlevsel olarak ayırır. Drift onarım sonucu ve oturum günlüğü artık onarılan/başarısız modüllerin ad ve ID bilgisini içerir.
* **`Win11AiWidgetsBrake` Dürüst Sonuç Mesajı:** `AllowNewsAndInterests` yazımı ACL nedeniyle atlandığında yanıltıcı `AllowNewsAndInterests=0` / `HKLM politikası etkin` mesajı yerine yalnızca gerçekten yazılan parçalar ve atlanan katmanlar TR/EN raporlanır.
* **Başlangıç Denetimi Soğuk Açılış Zaman Aşımı & Log Netliği:** `schtasks.exe` zaman aşımı `10 s` eşiğine yükseltildi; zaman aşımı veya okuma hatasında sessiz boş liste yerine uyarı bayrağı ve oturum günlüğü uyarısı üretilir. Log ifadesinde `(salt-okunur)` niteliği yalnızca zamanlanmış görevleri kapsayacak şekilde netleştirildi.
* **Teşhis Raporu Kategori Temizliği:** Bakım modülleri için tablodaki `Bakım (Bakım)` / `Maintenance (Maint)` tekrarı kaldırıldı.

### Değişenler
* **Oturum Bazlı Net Değişim Takibi & Kapanış Özeti:** `AppSession` tüm bakım-dışı modüller için net değişimleri izler; geri alma ile net değişim sıfırlandığında işlem sonrası şerit (`PanelPostActionBar`) otomatik kapanır ve araç ipucunda değişen modülleri listeler. Kapanıştaki yeniden başlatma hatırlatması bekleyen modül listesi ile yalnızca geri alınmamış modüllerin kısa etki özetini (`TradeoffNote`) gösterir.
* **Test Paketi:** `65` → `70` izole deterministik test (`70/70 PASS`).

## [1.2.0] - 2026-12-11

### Eklenenler
* **5 Sekmeli Modüler Mimari (`Özet · Optimizasyon · Oyun · Bakım · Yedekler`):** Sekme başına `UserControl`, paylaşılan `AppSession`, tek `SafeAsync` hata sarmalayıcı ve merkezi `Strings` / `Loc` / `ModuleLocalization` tablosu.
* **Canlı TR ↔ EN Dil Desteği:** Üst çubuktan yeniden başlatmasız canlı Türkçe/İngilizce geçişi (`%LOCALAPPDATA%\TrueTick\language.json` atomik kalıcılık); arayüz, 20 modül, işlem günlüğü, yedekler ve teşhis raporunun tamamı aktif dili izler.
* **Refleksif Karar Motoru (`AdvisorEngine`) & Tek Tıkla Hz Düzeltme:** Özet sekmesinde kişisel brifing + en fazla 3 öncelikli eylem; Optimizasyon'da kapalı *"Sistemin için gerekmez (N)"* bölümü; `CDS_TEST` + 15 sn geri sayımlı otomatik geri dönüşlü ekran yenileme hızı (`DisplayRefreshService`, pilde gizli).
* **Oyun Sekmesi & Oyun Laboratuvarı:** Steam, Epic, Riot, EA ve Battle.net yerel manifest tarayıcısı (ağ çağrısı yok, ~25 rekabetçi oyun bilinen `.exe` tablosu, klasör/elle `.exe` ekleme, hibrit GPU tercihi), ~200 ms salt-okunur *"Oyuna Hazır mı?"* 7 kriterli kontrol (üçüncü parti `Process.Kill` yok) ve 5 sn Raw Input (`WM_INPUT`) fare yoklama/jitter testi + anlık `NtQueryTimerResolution` + yalnızca yerel ağ geçidi (modem) ping/jitter ölçümü.
* **Bakım Sekmesi:** Yedekli `StartupApproved` Başlangıç Denetçisi (kritik sürücü/güvenlik/OEM koruması + salt-okunur Zamanlanmış Görevler), 2 kademeli Sistem Sağlığı (`DISM /CheckHealth` + iptal edilebilir `sfc /verifyonly` + yalnızca bozulmada açılan iptal kilitli ve geri yükleme noktalı `DISM /RestoreHealth` → `sfc /scannow`) ve tamamen salt-okunur PCIe MSI Mode teşhisi.
* **Deterministik Kanıt, Karşılama & Anonim Rapor Formatı:** `cfgmgr32.dll` PCIe BAR tabanlı ReBAR, HPET, TRIM ve Timer çözünürlüğü kanıt ekranı; ilk açılış / `v1.1 → v1.2` ürün sözü karşılama penceresi; `TT_YYMMDD_HHmm_LXXXX.md` / `DXXXX` anonim kronolojik dosya adı ve ham HTML içermeyen kompakt özet/modül tablolu, oturum geçmişli (`İlk Tarama Önerileri`, `Uygulananlar`, `Geri Alınanlar`, son ~60 günlük satırı) Markdown raporu.
* **Test Paketi:** `29` → `65` izole deterministik test (`65/65 PASS`).

### Değişenler
* **Sadeleştirilmiş `1020×640` Yerleşim:** `OverviewView` içerik alanına dikey kaydırma koruması eklendi; `GameView`/`MaintenanceView` alt tabanındaki tekrarlayan ilke şeritleri ve `OptimizationsView` içindeki ikinci `Güvenli Temel` çubuğu kaldırıldı; modül/yedek başlık eşlemeleri `ModuleLocalization` altında tek kaynakta birleştirildi.
* **Sertleştirilmiş `TaskbarDa` & Farklı-Hesap Koruması:** Widgets için birincil resmi makine politikası `HKLM\SOFTWARE\Policies\Microsoft\Dsh\AllowNewsAndInterests = 0` (`TaskbarDa` en-iyi-çaba, ACL atlamasında sahte `[DRIFT]` yok); farklı yönetici hesabıyla yükseltmede (`--elevating --caller-sid` veya WTS oturum SID doğrulaması) `HKCU`, `SafeTempCleanup`, `games_config.json` ve profil dosyası (`JsonFileEntries`) yedek geri yüklemeleri kilitlenir.

### Düzeltilenler
* **Sistem Sağlığı Canlı Akış & Kapanış Koruması:** `sfc.exe` UTF-16LE ve `\r`/`\n` parçalama okuyucusu, zaman damgalı TR/EN aşama günlüğü, onarım aşamasında pencere kapanış engeli ve kapanışta `/verifyonly` otomatik iptali.
* **Farklı-Hesap Geri Yükleme & EN Uyarı Koruması:** `ModuleHelpers.TryRevertFromBackup` farklı-hesap bağlamını `BackupManager.RestoreBackup`'a iletir; EN modda `IsHkcuLocked` uyarısı masaüstü/X3D çakışma metniyle ezilmez.
* **Zamanlanmış Görevler OEM Kod Sayfası & Boru Güvenliği:** `schtasks.exe` çıktısı `stdout`/`stderr` eşzamanlı okunarak sistem OEM kod sayfasıyla (ör. CP857) çözülür.
* **Genişletilmiş Rapor Gizlilik Maskelemesi:** `%USERPROFILE%`, `<USER>` ve `<PC>` yanında Windows SID (`S-1-5-21-...` → `<SID>`), 8.3 kısa DOS kullanıcı yolları ve farklı-hesap etkileşimli masaüstü kullanıcısı da maskelenir.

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
