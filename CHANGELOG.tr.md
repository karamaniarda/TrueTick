# Değişiklik Günlüğü

[English](CHANGELOG.md) · [Türkçe](CHANGELOG.tr.md)

Bu projedeki tüm önemli değişiklikler bu dosyada belgelenir.
Biçim [Keep a Changelog](https://keepachangelog.com/tr/1.1.0/) standardını ve [Anlamsal Sürümleme (SemVer)](https://semver.org/) ilkelerini izler.

## [1.3.0] - 2026-12-23

### Eklenenler
* **Nötr Grafit Kabuk, Sabit `1160×720` (`CanMinimize`), `PerMonitorV2` DPI & Dinamik `60–240 Hz` Hareket Sistemi:** `app.manifest` (`PerMonitorV2`, `asInvoker`), küçük/yüksek DPI ekranlara sığdırma korumalı `ApplyFixedWindowBounds()`, `OnDpiChanged` (`Display`/`Ideal`) metin keskinliği, saf XAML vektör logo + 9 katmanlı `truetick.ico` (`16..256 px`), `180 px` Sol Rail (`42 px` satırlar, `17 px` LED ikonlar, tek tık `Yedek Klasörü` kısayolu, `v1.3 · Portable` alt bilgisi) ve T-birleşimli sekme çizgileriyle `24 ms` yön-duyarlı 2 parçalı sıvı damla (`Özet` `#34D399` | `Optimizasyon` `#8F85F8` | `Tanılama` `#F2C94C` | `Bakım` `#DF6482` | `Yedekler` `#5DA9F6`), çizgisiz `36 px` sağ üst caption bandı (`Min/Close`), native `Segoe UI Variable Display` / `Text` + `Cascadia Mono` tipografi, dondurulmuş Direct3D `LinearGradientBrush` yüzeyler (`0 DrawingBrush`, `0 BlurEffect`, `0 BitmapCache`, boşta `%0 GPU`), Win32 aktif monitör yenileme hızına dinamik `60–240 Hz` animasyon senkronu, sıfır offscreen `Opacity` panel geçişleri ve açılış taramasına tam paralel `900 ms` (`260/360/280 ms`) vektör logo girişi (`0 ms` yapay bekleme) eklendi.
* **`Özet` `2+1` Kilitli Izgara & 6 Tarama Butonunda Çizilen Tik Standardı:** Üstte dengeli `Donanım` + `Temel Ayarlar` + `Öncelikli Eylemler`, altta tam genişlik `4×1 Sistem Durumu` şeridi (`ReBAR`, `HVCI`, `TRIM`, `HPET` -> Tanılama) ve tüm 6 tarama/yenile butonunda ortak `ScanButtonFeedbackController` çizilen tik geri bildirimi kuruldu.
* **Ortak Dry-Run Fark Önizleme Modalı:** `Önerilenleri Uygula`, `Değişmiş Ayarları Onar` ve `Profil İçe Aktar` akışları kayıt yazmadan önce tüm `Mevcut → Hedef` farklarını ve `"Uygulanacak / Zaten Aktif / Bu donanımda gerek yok"` özet dağılımını tek pencereden onaylatır.
* **Yönetici Gerektirmeyen 2 Yeni İsteğe Bağlı Modül (20 → 22):**
  * `audio_comms_ducking`: Görüşme algılandığında Windows ses kısmasını kapatır (`HKCU UserDuckingPreference = 3`).
  * `accessibility_hotkeys_off`: Yapışkan / Geçiş / Filtre Tuşları kısayol tetikleyicilerini (`Bit 2`) canlı `SystemParametersInfoW` ile kapatır; erişilebilirlik özelliği aktifse (`Bit 0` kalkanı) kesinlikle dokunmaz.
* **Ayrı %100 Salt-Okunur `Tanılama` Sekmesi (Açılışta `0 ms`, Sıfır Ağ):**
  * Klasik yeşil (`#34D399`) sağlıklı değerler ve nötr gümüş (`#D6D9E0`) kategori/rol hiyerarşisiyle 6 kartlı donanım/ses/HDR şeridi (`ReBAR`, `HPET`, `SSD TRIM`, Ses Formatı, `DISPLAYCONFIG` HDR/Bit, `HVCI ve BitLocker`).
  * 5 sn yüksek çözünürlüklü Zamanlayıcı Sapması (`CreateWaitableTimerExW`, `p50/p95/p99/max`, genişletilmiş `120+ px` saf WPF `Polyline` sparkline) ve 5 sn Raw Input fare yoklama testi (`EnsureCapacity(40_000)`), her ikisinde oturum içi Önce/Sonra referans karşılaştırması (`0,05 ms` ölü-bant).
  * Sıfır-NuGet yerel `wevtapi.dll` ile on-demand 30 günlük Windows Olay Günlüğü tarayıcısı (`WHEA-Logger`, GPU TDR `4101`/`nvlddmkm`/`amdkmdag`, `Kernel-Power 41`, `BugCheck 1001`, isteğe bağlı Admin `Minidump`) ve çevrimdışı aktif GPU/Ağ/Ses sürücü yaşı & çakışan yazılım özeti.
  * Salt-okunur PCIe MSI Mode tablosu Bakım'dan Tanılama sekmesine taşındı.
* **Oyun Bazlı DirectX 3 Bayrak & Sade `.exe` Akışı:** `Optimizasyon -> Oyun Bazlı DirectX` altına taşındı; `GpuPreference`, `SwapEffectUpgradeEnable` ve `AutoHDREnable` bayraklarını kardeş jetonları koruyarak yönetir; sarı `.exe` onay şeridi kaldırılıp tek temiz onay diyaloğuna geçirildi.
* **5 Kategorili On-Demand Güvenli Temizlik & `CBS.log` Özeti:** `safe_temp_cleanup` açılışta taranmayan 5 şeffaf kategoriye yükseltildi (katı `IsValidUserTempRoot` + `ReparsePoint` koruması; Kullanıcı Temp, CrashDumps, Kullanıcı+ProgramData WER, Admin Sistem Temp ve varsayılan işaretsiz Admin `MEMORY.DMP`/`Minidump` uyarısı). Sistem Sağlığına 3 adımlı görsel stepper ve salt-okunur `CBS.log` bozuk/onarılan dosya özeti eklendi.
* **Paket İçi Tek Modül Geri Alma & `GridSplitter`:** `BackupDiffRow.SourceModuleId` ile `Yedekler` sekmesinde modül bazlı gruplama ve tek tık `Bu Modülü Geri Al` eklendi.
* **CI Canlı İzole `HKCU` Testi & 121 Testlik Paket:** `ci-release.yml` içine izole `HKCU\Software\TrueTick_CI_Test_<guid>` yaz/doğrula/yedekle/geri-al/sil adımı eklendi; test paketi `121/121 PASS` oldu.

### Değişenler
* **%100 Sıfır Ağ Çağrısı & Eski Vitrinin Kaldırılması:** `GameReadinessService`, `OverlayDetector`, `GameView`, `truetick-logo.png`, yerel modem ICMP pingi ve anlık zamanlayıcı düğmesi tamamen kaldırıldı.
* **Doğal TR/EN Sözlük, Ton Birliği & Sanallaştırma:** Tüm başlıklar, 4 durum sözlüğü (`Aktif`/`Uygulanabilir`/`Gerekmez`/`Manuel` + `Değişmiş`), 2 cümlelik `ⓘ` etki metinleri + tek tık `Farkı Kopyala` ve rapor gizlilik özeti hizalandı; `CopyReport` / `ExportReport` `Task.Run`'a taşındı; ağır listeler `VirtualizingStackPanel` (`Recycling`) ile sanallaştırıldı.
* **Kesin Profil Dışa Aktarma:** `ExportProfile` yalnızca gerçekten `Aktif` bakım-dışı modülleri dışa aktarır.

### Düzeltilenler
* **Saha Raporu Düzeltmeleri (`L83DC`, `LF435`, `yetkisizadmin`, `DE527`):** OEM marka adı gizlilik koruma listesi (`L83DC`), OEM kontrol yazılımında kısmi EPP drift sakinleştirme (`L83DC`), tek iGPU / `< 6 GB` dGPU'da HAGS atlama ve `Gerekmez` dönüşü (`L83DC`), standart kullanıcıda tutarlı UAC diyaloğu (`L83DC`), `StartupApproved\StartupFolder` sayaç eşitlemesi (`LF435`), `nvidia_fvsvc_dgpu_sleep` "Boşta" metni ve `desktop_core_parking_off` PCIe ASPM özeti (`LF435`), `win11_ai_widgets_brake` kısmi ACL sakinleştirmesi (`LF435`), USB UPS `BATTERY_IS_SHORT_TERM` IOCTL + laptop pil sağlığı (`yetkisizadmin`), yumuşatılmış DDR5 `5200/5600` JEDEC uyarısı (`yetkisizadmin`) ve 100 Mbps Ethernet darboğaz tespiti (`DE527`).

## [1.2.4] - 2026-12-15

### Düzeltilenler
* **`HybridCpuEppModule` `PowerSchemes` ACL Hatası & Pilde Katman Güvenliği (`P0-1`):** `SYSTEM` sahipliğindeki (`Administrators = ReadKey`) `HKLM\...\Power\User\PowerSchemes` anahtarına doğrudan kayıt defteri yazımı ve `RegistryEntries` yedeği kaldırıldı. Yalnızca cihaz prizdeyken (`!IsOnBattery`) en-iyi-çaba `powrprof.dll!PowerSetActiveOverlayScheme` çağrısı eklendi (pil DC katmanına dokunulmaz); `optimal` durumu 4 `powrprof` AC parametresine bağlanarak kilitli katmanlarda sonsuz `İyileştirilebilir` / `[DRIFT]` döngüsü yerine dürüst `ConflictWarning` yönlendirmesi sağlandı.
* **Toplu İşlem Hata İzolasyonu & Kısmi Yazım Yedek Bütünlüğü (`P0-2`, `P1-2`):** `ApplyRecommended`, `RepairDriftedModules`, `ApplyProfile`, `Apply` ve `Revert` akışlarında her modül kendi `try/catch` bloğunda izole edildi ve `finally` içinde `SaveBackup` güvenceye alındı; tek bir modül hata fırlatsa bile sonraki modüller çalışmaya devam eder ve önceki modüllerin yedekleri diske eksiksiz yazılır. Çok-anahtarlı modüllerde kısmi yazım sonrası hata oluşursa yazılan anahtarların yedeği korunur ve yedeksiz `Revert` geri dönüş yolları `try/catch` ile sarıldı.
* **Yönetici Oturumunda Sahte UAC Döngüsü Engeli & Girdi Bazlı Geri Yükleme (`P0-3`):** Tüm modüllerde, `StartupAuditorService` ve `BackupManager` içinde `ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex)` (`RequiresElevation: !isAdmin`) kullanımına geçildi; zaten Yönetici olan süreçte ACL/UCPD/GPO engeli oluştuğunda sahte *"Yönetici olarak yeniden başlat"* UAC penceresi yerine dürüst korumalı anahtar hatası gösterilir. `BackupManager.RestoreBackupCore` içinde `regEntries` ve `fileEntries` girdi bazlı `try/catch` ile izole edilerek tek kilitli kaydın kalan `powercfg`, servis ve dosya geri yüklemelerini kesmesi önlendi.
* **UI Meşguliyet & Kilit Senkronizasyonu (`P0-4`):** `AppSession.IsOperationBusy` (`BusyModuleId != null || IsScanning || IsHealthBusy`) eklendi, tüm aksiyon ve `Sistemi Tara` düğmeleri tek kilit durumuna bağlandı ve `RunExclusiveMutationAsync` içinde `_session.SetBusy(null)` çağrısı doğrulama taraması sonrasına (`_opLock.Release()` yanına, `try/finally` garantili) taşınarak doğrulama sürerken butonların erken açılıp *"Başka bir işlem sürüyor"* hatası üretmesi giderildi.

### Değişenler
* **Dizin Budamalı Hızlı `SafeTempCleanupModule` & Doğrulama Önbelleği (`P0-5`):** Özyinelemeli `Directory.EnumerateFiles` yerine `ReparsePoint` ve dışlanan shader/kayıt/runtime klasörlerini dizin kökünde budayan stack tabanlı `DirectoryInfo.EnumerateFileSystemInfos()` taramasına geçildi; `Inspect` ölçümüne güvenli `1200 ms` / `25.000` dosya tavan bütçesi (`25.000+` gösterimi; `Apply` temizliği sınırsız çalışır) ve yalnızca başlangıçta, manuel `Sistemi Tara`da ve `safe_temp_cleanup.Apply` sonunda sıfırlanan bellek içi doğrulama önbelleği eklendi (100k+ dosyalı `Temp` klasörlerinde her işlem sonrası yaşanan 17–23 sn doğrulama beklemesi kaldırıldı).
* **Desteklenmeyen Güç GUID Kısa Devresi & Hızlı Başlangıç Girdisi Yenileme (`P1-1`, `P1-3`):** `ModuleHelpers.ReadPowerAc` ve `ReadPowerCfgAcIndex`, `PowerReadACValueIndex` Win32 hata kodlarını (`2` / `4312`) kontrol ederek sistemde bulunmayan güç ayarları için gereksiz `powercfg.exe` alt süreci başlatmaz; `StartupAuditorService` başlangıç girdisi açma/kapatma sonrasında mevcut salt-okunur `ScheduledTasks` listesini koruyarak `schtasks.exe /v` çağrısını tekrarlamadan anında yeniler.
* **Test Paketi:** `99` → `104` izole deterministik test (`104/104 PASS`).

## [1.2.3] - 2026-12-15

### Eklenenler
* **Canlı WDDM 2.7 HAGS Doğrulaması (`gdi32.dll`):** `D3DKMTEnumAdapters2` + `D3DKMTQueryAdapterInfo(KMTQAITYPE_WDDM_2_7_CAPS)` ile aktif donanımın HAGS desteğini ve çalışma durumunu okur (`finally` içinde tüm adaptör tanıtıcıları kapatılır, hata durumunda kayıt defteri geri dönüşü korunur). Temiz Windows 11 RTX kurulumlarında (`HwSchMode == null && HwSchEnabled == 1`) yanlış pozitif iyileştirme kaldırıldı; `HwSchMode == 1` ile HAGS'ı açıkça kapatan kullanıcı tercihi otomatik paketten çıkarılıp saygıyla korunur.
* **SMBIOS Type 3 Kasa Türü Ayrımı:** Ortak `ReadRawSmbiosTable()` üzerinden SMBIOS Type 3 (`Chassis Type`) ayrıştırması eklendi; USB UPS bağlı masaüstü sistemler artık yanlışlıkla dizüstü olarak sınıflandırılmaz (bilinmeyen kodlarda `GetSystemPowerStatus` geri dönüşü korunur).
* **Masaüstü DDR5 4800 MT/s EXPO/XMP `[Info]` Kontrolü:** Masaüstü DDR5 sistemlerde (`!IsLaptop && !IsLpddrOrSoldered && SpeedMTs == 4800`) temel JEDEC hızı için hafif bilgilendirme önerisi eklendi (laptoplarda yanlış pozitif üretmez).

### Değişenler
* **İlk Açılış Dili (OS Kültürüne Duyarlı):** `language.json` henüz yoksa Windows UI kültürü Türkçe (`tr`) olan sistemlerde Türkçe, diğer tüm sistemlerde İngilizce (`en`) varsayılanıyla başlar; üst çubuktan anlık TR ↔ EN geçişi korunur.
* **Standart Kullanıcıda Doğrudan UAC Onay Diyaloğu:** Yönetici gerektiren eylemlerde (`Uygula`, `Önerilenleri Uygula`, `Geri Al`, `Onar`, `Profil İçe Aktar`, `Yedek Geri Yükle`, `Başlangıç`, `Sistem Sağlığı`) standart kullanıcıda sahte `[Hata]` + tam tarama yerine doğrudan temalı UAC yeniden başlatma onay penceresi açılır.
* **Dürüst Modül Kuralları & Korumalar:**
  * `win_game_prio_net` içinden etkisiz (plasebo) `Latency Sensitive = "True"` kaydı kaldırıldı; `broken_tweak_repair` içine `NetworkThrottlingIndex = 0xFFFFFFFF → 10` onarımı ve dürüst `IoPageLockLimit` açıklaması eklendi.
  * `global_timer_res` Windows 10'da `Gerekmez` döner (Windows 10 zamanlayıcı çözünürlüğünü zaten sistem genelinde uygular); Windows 11 metni dürüstleştirildi.
  * `hybrid_gpu_routing` içinden `NVIDIA Overlay.exe` çıkarıldı ve birincil ekranın doğrudan dGPU'ya bağlı olduğu (MUX/harici monitör) laptoplar için manuel koruma eklendi.
  * `audio_pure_stereo` (`FormFactor` + `EnumeratorName` ile) laptop dahili hoparlörlerini OEM SmartAmp/EQ profilini korumak için manuel bırakır ve yeniden başlatma/ses servisi gereksinimini bildirir.
  * `mouse_raw_precision` yalnızca `MouseSpeed == "0"` iken `Aktif` sayılır; `BackupsView` üzerinden fare yedeği geri yüklendiğinde `SPI_SETMOUSE` canlı tetiklenir ve `WM_INPUT` (Raw Input) sınırı açıkça belirtilir.
  * `AdvisorEngine` tek satırlık kart uyarıları (`hybrid_cpu_epp` 3-katman/Verimlilik Kilidi/Best Performance `ded574b5`/OEM, `hybrid_gpu_routing`, `audio_pure_stereo`, `gpu_presentation_hygiene`) gerçek nedene göre dinamik üretilir; 10 Önerilen modül için `ⓘ` detayında özgün kişisel etki metinleri eklendi.
* **İngilizce İlk İzlenim, Doğal Başlıklar & Çoğul Uyumu:** `"Read-Only Only"` → `"Read-Only"`, yapay `"Brake"` başlıkları (`Guard`/`Limiter`/`Disabler`), `"Temizle"`/`"Cleanle"` sıralama hatası, çift `(On Battery)` etiketi, EN ondalık nokta (`InvariantCulture`), EN yüzde biçimi (`60%`), tekil/çoğul yardımcısı, 4 standart Windows güç planı GUID'inin (`Balanced`/`High Performance`/`Power Saver`/`Ultimate Performance`) aktif dile eşlenmesi ve `schtasks` / `StartupAuditorService` / `NativeAudioHelper` canlı dil desteği tamamlandı.
* **Test Paketi:** `83` → `99` izole deterministik test (`99/99 PASS`).

### Düzeltilenler
* **Tekil `Geri Al` En Eski Birleştirilmiş Yedek & Hedef-Duyarlı Drift:** Tekil modül geri alımı tüm aktif yedekleri eskiden yeniye anahtar bazında birleştirerek gerçek ilk değerleri geri yükler (`BuildConsolidatedOldestForModule`); `audio_pure_stereo` ve `net_rsc_flowcontrol` aktif uç nokta/bağdaştırıcı değiştiğinde sahte `[DRIFT]` üretmez.
* **Kısmi ACL Drift & Servis Yazım Dürüstlüğü:** `win11_ai_widgets_brake` `ucpd.sys` kısmi engelinde yalnızca yedeklenen anahtarları denetleyerek sahte `[DRIFT]` döngüsünü önler; `os_services_faststartup` `TrySetStartType` dönüşünü denetler ve fallback geri almada `NtfsDisableLastAccessUpdate` / `WerSvc` / `InventorySvc` adımlarını eksiksiz yürütür.
* **OEM Kullanıcı/Bilgisayar Adı Gizlilik Koruması:** `SanitizeReportPrivacy` içinde OEM marka adları (`Lenovo`, `Asus`, `Dell`, `Acer`, `Razer`, `Omen`, `Legion` vb.) koruma listesine eklendi (`C:\Program Files\Lenovo\...` bozulmaz); `StartupAuditorService.ClassifyCriticality` `%USERPROFILE%` normalizasyonu ile kullanıcı adı kaynaklı yanlış pozitifleri engeller.
* **DISM İngilizce Çıktı & Rapor Etiket Temizliği:** `SystemHealthService` `dism.exe` çağrılarına `/English` eklendi; teşhis raporunda çift `Manual [Manual]` ve `Gerekmez [Manuel]` / `Not Needed [Manual]` sonekleri giderildi; `gpu_presentation_hygiene` içindeki yanlış `"FSR Frame Generation"` ifadesi `"NVIDIA DLSS Frame Generation"` olarak düzeltildi.
* **XAML Taşma & Hizalama Düzeltmeleri:** `OverviewView` (`LstPriorityActions`), `GameView` (`LstReadinessItems` & `LstInstalledGames` rozet kırpılması), `OptimizationsView` (`BtnToggleNotNeeded` chevron aralığı), `MainWindow` (`DetailModal` `DiffRows` & `TxtProofNoChanges`), `MaintenanceView` (`TxtHealthRestorePointNote` / `TxtHealthRepairLockedHint`) ve `BackupsView` (`LstBackupDiff` sütun oranları) düzenlendi.

## [1.2.2] - 2026-12-13

### Güvenlik
* **DLL Arama Yolu & Tam `System32` Yolları:** Assembly düzeyinde `[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]` eklendi; `schtasks.exe`, `dism.exe`, `sfc.exe` ve `shutdown.exe` çağrıları `Environment.SystemDirectory` tam yoluna sabitlendi.
* **`NativeAudioHelper` Sıkılaştırma:** `SeBackupPrivilege` / `SeRestorePrivilege` ayrıcalıkları yazma/silme bitiminde `finally` içinde geri kapatılır; ses uç noktası GUID formatı (`{GUID}`) ve `MMDevices\Audio\Render\{GUID}` (`Properties`/`FxProperties`) alt anahtar izin listesi (path traversal reddi) zorunlu doğrulamaya alındı.
* **`safe_temp_cleanup` ReparsePoint & NVIDIA Geçici Kayıt Koruması:** Kök ve alt taramalarda `FileAttributes.ReparsePoint` (symlink/junction) açıkça atlanır; `%LOCALAPPDATA%\Temp` altındaki NVIDIA geçici kayıt klasörleri (`Highlights`, `NVIDIA`, `NVIDIA Corporation`, `NvCamera`, `NvContainer`, `NvApp`, `ShadowPlay`) temizlik dışı bırakıldı.

### Düzeltilenler
* **Saha Doğruluğu & Donanım Kapıları:** Dual-CCD Ryzen X3D işlemcilerde `desktop_core_parking_off` otomatik `Gerekmez` + uygulama korumasına alındı (`HardwareProbe.IsDualCcdRyzenX3D` ortaklaştırıldı); laptop özeti dallandırıldı ve ölü `NotNeededLaptopBattery` dalı kaldırıldı. Windows 10 (`Build < 22000`) sistemlerde `win11_ai_widgets_brake` `Gerekmez` döner ve modüllerdeki sabit `"Windows 11"` dizeleri işletim sistemine göre hizalanır. Homojen CPU'larda `ActiveOverlayAcPowerScheme` uyarısı artık kapalı olan `hybrid_cpu_epp` yerine doğrudan Windows Güç Modu ayarına yönlendirir. SMBIOS Type 17 okuyucusunda `LPDDR` / lehimli (`Row of chips` / `Die`) ve `Size=0` yer tutucu kayıtları yanlış tek-kanal RAM uyarısından hariç tutuldu.
* **Gizlilik Maskeleme & `.txt` Rapor:** `SanitizeReportPrivacy` AzureAD (`S-1-12-1-*`) SID'lerini `<SID>`, modem/ağ geçidi IP'lerini `<GATEWAY>` ve diğer geçerli IPv4/IPv6 adreslerini `<IP>` olarak maskeler (saat, MAC, GPU sürücü ve OS build numaraları korunur). Rapor dışa aktarma (GUI + `--export-report`) `.txt` seçildiğinde Markdown işaretlerinden arındırılmış düz metin üretir.
* **Performans, DISM/SFC Dayanıklılığı & Geri Alma Dürüstlüğü:** `BackupsView` gizliyken disk/Registry fark taraması yapmaz, görünürken asenkron yeniler ve tüm `_session.Changed` aboneleri `Dispatcher.InvokeAsync` + coalescing kullanır. `DISM /RestoreHealth` pencere kapatma kilidi korunurken `%62` normal bekleme notu, `180 sn` stall bilgilendirmesi, anlık tekil `[Geri Yükleme Noktası]` logu, `SRSetRestorePointW` başarısızlığında dürüst uyarı ve `DISM=0 / SFC=1` ile `3010` çıktılarının sade özeti eklendi. `BackupManager` `JsonFileEntries` veya servis geri yükleme hatalarında `Success: false` döner ve geri yüklenen servislerin otomatik yeniden başlatılmadığını açıkça bildirir.
* **UX, Günlükler, EN Sızıntıları & CLI:** `safe_temp_cleanup` aynı oturumda silinemeyen kilitli dosyaları takip edip kartı `Aktif` durumuna sakinleştirir (`DiffRows` notuyla şeffaf); Oyun Lab `Timer` saat damgası (`HH:mm:ss`) ve ardışık özdeş log katlama `(xN)` eklendi; Raw Input kayıt hatası ayrıştırıldı; `Oyuna Hazır mı?` günlüğüne eksik kriter adları, Bakım başlangıç günlüğüne `(X etkin)` sayısı eklendi; GPU başlığındaki çift boşluk ve EN moddaki Türkçe fallback sızıntıları temizlendi; harici dGPU (`>= 6 GB`) için `ReBAR: Kapalı (256 MB BAR)` `[Info]` bulgusu eklendi; tanınmayan/eksik/çakışan CLI bayrakları artık sessiz GUI açmak yerine çıkış kodu `2` ile hata döner.

### Değişenler
* **Dürüst Mikro-Metinler & Doküman Eşitleme:** Oyun Laboratuvarı fare/modem sınır notları ve `ⓘ` detay notları (`kuruluşunuz tarafından yönetiliyor` bandı, HAGS Frame Gen/düşük VRAM uyarısı, `NetworkThrottlingIndex=10`, tek ekran MPO) netleştirildi; `README.md`, `README.tr.md`, `SECURITY.md`, `AGENTS.md` ve `ARCHITECTURE.md` kodla eşitlendi.
* **Test Paketi:** `70` → `83` izole deterministik test (`83/83 PASS`).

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
