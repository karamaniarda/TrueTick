# TrueTick — Mimari Belgesi (`v1.3.0`)

## 1. Mimari İlke ("Aç, Gör, Şeffafça Uygula, Kapat")

**TrueTick**, 64-bit Windows 11 (`x64`) sistemlerde donanım, sürücü, depolama, bellek, ekran, ses, ağ ve güç katmanı topolojisini sıfır harici NuGet paketi ve sıfır ağ çağrısı ile doğrudan Win32 P/Invoke üzerinden salt-okunur okuyup yalnızca o makineye uygun, atomik yedekli ve tek tıkla geri alınabilir ayarları uygulayan taşınabilir masaüstü ve CLI aracıdır (`.NET 10 / WPF`).

* **%100 Çevrimdışı & Sıfır Ağ Çağrısı:** Uygulama içinden hiçbir dış sunucu, yerel soket veya ICMP ping çağrısı yapılmaz.
* **Sıfır Arka Plan Yükü:** Pencere kapandığında çalışan arka plan servisi, daemon, zamanlanmış görev veya başlangıç kaydı bırakmaz; değişmiş ayar tespiti yalnızca uygulama açıldığında yapılır.
* **Anti-Cheat ve İzin Güvenliği:** Oyun süreçlerine `OpenProcess`, DLL enjeksiyonu, çekirdek sürücüsü, üçüncü parti `Process.Kill` veya sistem kancası (`hook`) uygulamaz; `HVCI / VBS` kapatmaz; GPU shader önbellekleri (`DXCache`/`D3DSCache`/`GLCache`/`NV_Cache`/`ShaderCache`), `Prefetch`, `SoftwareDistribution`, `Delivery Optimization`, `thumbcache` ve `CBS.log` dosyalarını silmez; PCIe MSI Mode yalnızca salt-okunur teşhistir. `MMDevices` ses hattı `TrustedInstaller` ACL sahipliğini değiştirmeden `SeBackupPrivilege` + `SeRestorePrivilege` (`REG_OPTION_BACKUP_RESTORE`) ile güncellenir ve `finally` bloğunda ayrıcalıklar kapatılır.
* **Katmanlı Güvenlik Ayrımı (`ModuleTier` — 22 Modül):**
  * **`Recommended` (10 modül):** Donanıma uygun, görselliği etkilemeyen çekirdek ayarlar. **"Önerilenleri Uygula"** yalnızca `Tier == Recommended && AutoRecommended == true` modülleri ortak **Dry-Run Fark Önizleme** modalıyla onaylayarak uygular.
  * **`Optional` (10 modül):** Kullanım alışkanlığına bağlı uzman ayarları (`audio_comms_ducking` ve Bit-0 erişilebilirlik kalkanlı `accessibility_hotkeys_off` dahil). Otomatik pakete asla girmez.
  * **`Maintenance` (2 modül):** Bozuk ayar onarımı ve açılışta dosya sistemi taramayan on-demand 5 kategorili şeffaf geçici dosya temizliği.
* **Nötr Grafit Kabuk, `PerMonitorV2` DPI & Sabit `1160×720` (`CanMinimize`):**
  * `app.manifest` (`asInvoker`, `PerMonitorV2`), `ApplyFixedWindowBounds()` küçük/yüksek DPI ekran sığdırma koruması ve `OnDpiChanged` (`100% Display` / `>100% Ideal`) metin keskinliği.
  * Saf XAML vektör `TrueTickLogoImage` + `Assets/truetick-icon.svg` kaynaklı 9 katmanlı `truetick.ico` (`16/20/24/32/40/48/64/128/256 px`).
  * `180 px` Sol Rail (`#1F2023`) + 5 renkli 2 parçalı kopan damla (`Özet` `#34D399` | `Optimizasyon` `#8F85F8` | `Tanılama` `#F2C94C` | `Bakım` `#DF6482` | `Yedekler` `#5DA9F6`) + `36 px` çizgisiz sağ üst caption bandı (`TR/EN`, `Yönetici`, `0 px` yerli `Min/Close` 2 parçalı pencere kontrolü).
  * Boşta `%0 GPU` kuralı: `BitmapCache`, `BlurEffect`, `MouseMove` Reveal, `Mica`, `DrawingBrush` ve `RepeatBehavior="Forever"` yasaktır; tüm mikro-animasyonlar aktif monitör Hz'ine kilitli dinamik `60–240 Hz` ve `UiMotionHelper.ShouldAnimate()` kapılıdır.
* **Atomik & Paket İçi Tek Modül Geri Alma (`BackupManager`):** `DWord`, `QWord`, `String`, `ExpandString`, `MultiString`, `Binary`, `PowerCfg`, `ServiceStartType`, `ScheduledTask`, `JsonFile` ve `DisplayMode` yedeklerini `.tmp -> File.Move` ile atomik kaydeder. `BackupDiffRow.SourceModuleId` ile paket yedekleri `BackupsView` içinde modül bazlı gruplanır ve tekil modül geri alma desteklenir.
* **Taşınabilir Profil (`.truetick.json`) & CLI:** `ExportProfile` yalnızca gerçekten `Aktif` bakım-dışı modülleri dışa aktarır; `ImportProfileAsync` ortak Dry-Run modalından ("Uygulanacak / Zaten Aktif / Bu donanımda gerek yok") geçer. Headless `--export-report <dosya.md|.txt>` ve `--apply-profile <profil.truetick.json>` CLI desteği korunur.

---

## 2. Depo Yapısı

```text
TrueTick/
├── TrueTick.sln
├── AGENTS.md
├── ARCHITECTURE.md
├── README.md / README.tr.md
├── CHANGELOG.md / CHANGELOG.tr.md
├── LICENSE
├── src/
│   └── TrueTick/                           (v1.3.0 — net10.0-windows, UseWPF=true, 0 NuGet)
│       ├── TrueTick.csproj                 (AssemblyName: TrueTick, Version: 1.3.0, ApplicationManifest: app.manifest)
│       ├── app.manifest                    (asInvoker + PerMonitorV2 DPI awareness)
│       ├── Assets/
│       │   ├── truetick-icon.svg           (Vektör kaynak)
│       │   └── truetick.ico                (9 katman: 16..256 px)
│       ├── App.xaml / App.xaml.cs          (Nötr Grafit tema, saf XAML vektör logo, single-instance Mutex, CLI)
│       ├── MainWindow.xaml / .xaml.cs      (180 px Sol Rail, 2 parçalı kopan damla, PerMonitorV2, ortak Dry-Run modalı)
│       ├── ThemedDialog.xaml / .xaml.cs    (Temalı onay / hata / geri sayım penceresi)
│       ├── Views/
│       │   ├── OverviewView.xaml(.cs)      (2 sütun Workbench: 6 satırlı Donanım + 10 çentikli Temel Ayarlar + maks. 3 Adım)
│       │   ├── OptimizationsView.xaml(.cs) (3 segment: Temel Ayarlar | İsteğe Bağlı | Oyun Bazlı DirectX 3 bayrak)
│       │   ├── DiagnosticsView.xaml(.cs)   (3 salt-okunur segment: Gecikme ve Donanım | Olay ve Sürücü | PCIe MSI Mode)
│       │   ├── MaintenanceView.xaml(.cs)   (3 segment: Başlangıç | 5-Kategori Temizlik ve Onarım | 3-Adım Sistem Sağlığı + CBS)
│       │   ├── BackupsView.xaml(.cs)       (GridSplitter + SourceModuleId gruplu paket içi tek modül geri alma)
│       │   └── ViewModels.cs               (Saf görünüm modelleri ve kişisel etki rehberi)
│       └── Services/
│           ├── HardwareProbe.cs            (CPU/SMBIOS3+17/GPU VRAM & WDDM 2.7/PCIe Width/NVMe IOCTL/USB UPS IOCTL & Pil Sağlığı/100 Mbps Ethernet)
│           ├── AdvisorEngine.cs            (Saf donanım karar motoru, maks. 3 öncelikli adım, Gerekmez ayrımı)
│           ├── AppSession.cs               (Paylaşılan oturum durumu, net reboot takibi, Önce/Sonra ölçüm referansları)
│           ├── OptimizationEngine.cs       (22 modül orkestratörü, BuildBulkDryRunPlan, OEM-korumalı gizlilik maskesi, rapor)
│           ├── BackupManager.cs            (Atomik çok-türlü yedekleme, SourceModuleId gruplama, RestoreAll)
│           ├── ProfileManager.cs           (.truetick.json şema doğrulamalı profil dışa/içe aktarma)
│           ├── UserGpuPreferencesHelper.cs (3 DirectX bayrağı: GpuPreference, SwapEffectUpgradeEnable, AutoHDREnable)
│           ├── GameLibraryScanner.cs / KnownGameCatalog.cs (Yerel oyun tarayıcısı + 3 DirectX bayrak yönetimi)
│           ├── GameLabService.cs           (5 sn Waitable Timer Jitter + 5 sn Raw Input fare yoklama — 0 ağ)
│           ├── EventLogDiagnosticService.cs (Sıfır-NuGet yerel wevtapi.dll 30 günlük Olay Günlüğü + sürücü yaşı)
│           ├── ProofSnapshotService.cs     (ReBAR, DISPLAYCONFIG HDR/Bit, Ses Formatı, deterministik Teknik Özet)
│           ├── StartupAuditorService.cs    (StartupApproved + StartupFolder parity + salt-okunur Zamanlanmış Görevler)
│           ├── SystemHealthService.cs      (DISM/SFC 3 adımlı stepper + salt-okunur CBS.log özeti)
│           ├── MsiModeDiagnosticService.cs (%100 salt-okunur PCIe MSI Mode tablosu)
│           ├── UiMotionHelper.cs           (Dinamik 60-240 Hz 2 parçalı kopan damla, yönlü geçiş, kademeli tick, ShouldAnimate kapısı)
│           ├── Strings.cs / ModuleLocalization.cs / LocalizationService.cs (Doğal TR/EN sözlük ve canlı dil geçişi)
│           └── Modules/                    (22 modül: 10 Önerilen + 10 İsteğe Bağlı + 2 Bakım)
└── tests/
    └── TrueTick.Tests/                     (Sıfır-NuGet izole deterministik test paketi — 121 deterministik + 1 CI izole canlı --ci-live-hkcu testi)
        ├── TrueTick.Tests.csproj
        └── Program.cs
```

---

## 3. 22 Modüllük Katmanlı Motor

### Temel Ayarlar (`Recommended` — 10 Modül)
1. `win_game_prio_net` — `Win32PrioritySeparation=38`, `SystemResponsiveness=10`, varsayılan `NetworkThrottlingIndex=10` ve MMCSS `Tasks\Games`.
2. `mouse_raw_precision` — `HKCU\Control Panel\Mouse` `0/0/0` + canlı `SystemParametersInfoW(SPI_SETMOUSE)`.
3. `nvme_apst_latency` — Prizde NVMe Idle/Primary/Secondary `0 ms` (`powrprof.dll`).
4. `usb_power_guard` — Prizde USB Seçmeli Askıya Alma `0` ve USB 3 Bağlantı Güç Yönetimi `0`.
5. `hybrid_cpu_epp` — Hibrit CPU `PERFEPP=60%`, `PERFEPP1=20%`, P-Core `LATENCYHINTEPP1=0%`/`LATENCYHINTPERF1=100%` + AC `PowerSetActiveOverlayScheme` (OEM kontrol yazılımında kısmi EPP drift sakinleştirme).
6. `gpu_presentation_hygiene` — Canlı WDDM 2.7 HAGS (`>= 6 GB` dGPU eşiği; tek iGPU / `< 6 GB` dGPU'da HAGS atlanır ve FSO/ULPS uygunsa `Gerekmez` döner), global FSO etkin ve gerçek AMD GPU'da `EnableUlps=0`.
7. `game_mode_dvr` — `AutoGameModeEnabled=1`, `AppCaptureEnabled=0`, `GameDVR_Enabled=0` (Dual-CCD Ryzen X3D korumalı).
8. `hybrid_gpu_routing` — Jeton-korumalı `GpuPreference=1;` + eski `Discord`/`Opera GX` temizliği + Spotify donanım hızlandırma onarımı.
9. `ethernet_eee_guard` — Aktif fiziksel Ethernet EEE/enerji tasarrufu kapatma.
10. `audio_pure_stereo` — Varsayılan ses çıkışında `DisableSysFx=1` (ses yazılımı ve laptop dahili hoparlör korumalı).

### İsteğe Bağlı (`Optional` — 10 Modül, Asla Otomatik Uygulanmaz)
11. `win_telemetry_edge_guard` — SKU uyumlu `AllowTelemetry`, `DODownloadMode=0`, Edge arka plan/başlangıç kapatma.
12. `global_timer_res` — Windows 11 `GlobalTimerResolutionRequests = 1` (Windows 10'da `Gerekmez`).
13. `nvidia_fvsvc_dgpu_sleep` — NVIDIA hibrit laptoplarda `FvSvc` devre dışı + durdurma.
14. `net_rsc_flowcontrol` — Aktif Wi-Fi/Ethernet `*RscIPv4`/`*RscIPv6 = 0`.
15. `win11_ai_widgets_brake` — Resmi `HKLM` politikalarıyla Click to Do / AI Veri Analizi / Widgets (`AllowNewsAndInterests=0`) ve `WSAIFabricSvc=Manual` (kısmi ACL/UCPD sakinleştirmeli).
16. `dwm_mpo_toggle` — `OverlayTestMode = 5` (Ekran Takılma Koruması).
17. `desktop_core_parking_off` — Prizde `CPMINCORES=100%`, `CPMINCORES1=100%`, `PCIe ASPM=0` (Dual-CCD X3D'de `Gerekmez`).
18. `os_services_faststartup` — `HiberbootEnabled=0`, `NtfsDisableLastAccessUpdate`, `DiagTrack`/`WerSvc`/`InventorySvc` ve SSD doğrulamalı `SysMain`.
19. `audio_comms_ducking` — Windows görüşme algılandığında ses kısmayı kapatır (`HKCU UserDuckingPreference=3`, yönetici gerektirmez).
20. `accessibility_hotkeys_off` — Yapışkan / Geçiş / Filtre Tuşları kısayol uyarılarını kapatır (`RequiresAdmin=false`, Bit-0 erişilebilirlik kalkanı + yalnız Bit-2 temizliği + canlı `SystemParametersInfoW`).

### Bakım (`Maintenance` — 2 Modül, Asla Otomatik Uygulanmaz)
21. `broken_tweak_repair` — `IoPageLockLimit=1`, `<100` fare/klavye kuyruğu, `NetworkThrottlingIndex=0xFFFFFFFF → 10` ve `GameDVR_DXGIHonorFSEWindowsCompatible=1` onarımı.
22. `safe_temp_cleanup` — On-demand 5 şeffaf kategori (Kullanıcı Temp katı kök doğrulamasıyla, CrashDumps, Kullanıcı+ProgramData WER, Admin Sistem Temp ve varsayılan işaretsiz Admin `MEMORY.DMP`/`Minidump`). `Prefetch`, `SoftwareDistribution`, `Delivery Optimization`, `thumbcache`, `CBS.log`, GPU shader önbellekleri ve NVIDIA kayıt klasörleri kesinlikle hariçtir.
