# TrueTick — Mimari Belgesi (`v1.2.2`)

## 1. Mimari İlke ("Aç-Ayarla-Kapat")

**TrueTick**, Windows 11 (`x64`) sistemlerde donanım, sürücü, depolama, bellek, ekran, ağ ve güç katmanı topolojisini harici NuGet paketi olmadan doğrudan Win32 P/Invoke ile salt-okunur okuyup yalnızca o makineye uygun, kalıcı ve tek tıkla geri alınabilir düşük gecikme ayarlarını uygulayan yerel bir masaüstü uygulamasıdır (`.NET 10 / WPF`, 0 dış paket).

* **Sıfır Arka Plan Yükü:** Pencere kapandığında çalışan arka plan servisi, daemon, zamanlanmış görev veya başlangıç kaydı bırakmaz. Drift (sürüklenme) tespiti uygulama açıldığında sıfır-daemon mantığıyla anlık yapılır.
* **Anti-Cheat ve İzin Güvenliği:** Oyun süreçlerine `OpenProcess`, bellek enjeksiyonu, affinity veya sistem kancası (`hook`) uygulamaz; `HVCI / VBS` kapatmaz; `DXCache` / `D3DSCache` silmez; PCI ses aygıtlarına `MSISupported=1` yazmaz. `MMDevices` ses hattı `TrustedInstaller` ACL izinlerini bozmadan `SeBackupPrivilege` + `SeRestorePrivilege` (`REG_OPTION_BACKUP_RESTORE`) ile güncellenir.
* **Katmanlı Güvenlik Ayrımı (`ModuleTier`):**
  * **`Recommended` (10 modül — 5×2):** Donanıma uygun, görselliği etkilemeyen çekirdek ayarlar. **"Önerilenleri Uygula"** yalnızca `Tier == Recommended && AutoRecommended == true` olan modülleri uygular.
  * **`Optional` (8 modül — 4×2):** Kullanım senaryosuna göre ödünleşimi olan uzman ayarları (`win_telemetry_edge_guard` dahil). Otomatik pakete asla girmez; `ⓘ` karar rehberiyle tekil seçilir.
  * **`Maintenance` (2 modül — 1×2):** Bozuk eski ayar onarımı ve shader önbelleklerine dokunmayan güvenli geçici dosya temizliği. Otomatik pakete girmez.
* **Tek Koyu Obsidyen Arayüz & Sabit Pencere (`1020×640`):** Açık Tema ve sol menü olmadan `WindowChrome` (`CaptionHeight=52`) tabanlı tek parça üst sekmeli koyu kabuk (`#0D1014` / `#11151B` / `#151A22` / `#10E593`), 2 sütunlu kaydırmasız kart ızgarası ve ana listeyi hareket ettirmeyen `ⓘ` Detay / İşlem Günlüğü / Kanıt modal overlay'leri.
* **Atomik & Çok Türlü Yedekleme (`BackupManager`):** `DWord`, `QWord`, `String`, `ExpandString`, `MultiString`, `Binary` (base64) kayıt türleri ile `PowerCfg`, `ServiceStartType`, `ScheduledTask` ve `JsonFile` yedeklerini destekler (v1.0.0-beta JSON'larıyla tam geriye dönük uyumlu). Yedekler mutasyon doğrulandıktan sonra `.tmp -> File.Move` ile atomik diske yazılır; `RestoreAll` kullanıcının mevcut aktif güç planını koruyup silinmiş planları atlar.
* **Tek Örnek Kilidi (`Single-Instance Mutex`):** `App.xaml.cs` içinde uygulamanın ikinci kez başlatılmasını engeller.
* **Sıkı Ayar Koruması (`ServiceNative.EvaluateStartTypeTarget`):** Mevcut başlangıç türü `Devre Dışı (4)` ve hedef `Elle (3)` ise yazma yapılmaz, yedek kaydı eklenmez, durum uyumlu (`Korunur`) sayılır.
* **Gömülü Logo:** `Assets/truetick-logo.png` (`256×256`) ve `truetick.ico` `TrueTick.csproj` içinde `Resource` olarak gömülüdür.
* **Taşınabilir Profil (`.truetick.json`) & CLI:** Kişisel yol/kimlik içermeyen açık şema doğrulamalı profil dışa/içe aktarma (`ProfileManager`) ve GUI açmadan çalışan `--export-report <dosya.md>` / `--apply-profile <profil.truetick.json>` CLI desteği (`App.xaml.cs`).

---

## 2. Depo Yapısı

```text
TrueTick/
├── TrueTick.sln
├── README.md / README.tr.md
├── ARCHITECTURE.md
├── CHANGELOG.md
├── LICENSE
├── .gitignore
├── src/
│   └── TrueTick/                           (v1.2.2 — net10.0-windows, UseWPF=true, 0 NuGet)
│       ├── TrueTick.csproj                 (AssemblyName: TrueTick, Version: 1.2.2)
│       ├── App.xaml / App.xaml.cs          (Tek koyu obsidyen tema, global hata yakalayıcı, CLI --export-report / --apply-profile)
│       ├── MainWindow.xaml / .xaml.cs      (1020×640 sabit WindowChrome kabuğu, üst sekmeler, 10/8/2 simetrik kartlar, ⓘ Detay Overlay)
│       └── Services/
│           ├── PowerNative.cs              (powrprof.dll P/Invoke + Win11 ActiveOverlayAcPowerScheme denetimi)
│           ├── UserGpuPreferencesHelper.cs (Jeton-korumalı DirectX UserGpuPreferences ayrıştırıcı/birleştirici + Self-Healing)
│           ├── ServiceNative.cs            (Zero-NuGet advapi32.dll SCM servis başlangıç türü okuma/yazma/durdurma)
│           ├── HardwareProbe.cs            (CPU/SMBIOS17/GPU VRAM & cfgmgr32 PCIe Width/\\.\C: IOCTL NVMe-SSD/eDP-LVDS/VPN-Gateway filtresi/SmartFindings)
│           ├── NativeAudioHelper.cs        (CoreAudio varsayılan çıkış, format çözümleme, BACKUP_RESTORE yazım)
│           ├── BackupManager.cs            (6 kayıt türü + Power/Service/Task/Json atomik yedek, aktif plan korumalı RestoreAll)
│           ├── ProfileManager.cs           (.truetick.json gizlilik-temiz profil dışa/içe aktarma ve şema doğrulama)
│           ├── OptimizationEngine.cs       (20 modül orkestratörü, Drift tespiti, yol-sınırlı gizlilik maskeleme, Markdown rapor)
│           └── Modules/
│               ├── ModuleContracts.cs
│               ├── WinGamePrioNetModule.cs
│               ├── MouseRawPrecisionModule.cs
│               ├── NvmeApstModule.cs
│               ├── UsbPowerGuardModule.cs
│               ├── HybridCpuEppModule.cs
│               ├── GpuPresentationHygieneModule.cs
│               ├── GameModeDvrModule.cs
│               ├── HybridGpuRoutingModule.cs
│               ├── EthernetEeeGuardModule.cs
│               ├── WinTelemetryEdgeGuardModule.cs
│               ├── AudioPureStereoModule.cs
│               ├── OptionalModules.cs      (7 Optional modül sınıfı)
│               └── MaintenanceModules.cs   (2 Maintenance modül sınıfı)
└── tests/
    └── TrueTick.Tests/                     (Sıfır NuGet izole deterministik test paketi — 83 test)
        ├── TrueTick.Tests.csproj
        └── Program.cs
```

---

## 3. Donanım Sensörleri & Akıllı Darboğaz Avcısı

* **Doğrudan `\\.\C:` Depolama Doğrulaması:** Yönetici izni gerektirmeyen `CreateFileW("\\\\.\\C:", 0, ...)` + `IOCTL_STORAGE_QUERY_PROPERTY` (`StorageDeviceProperty` `BusType == 0x11` NVMe ve `StorageDeviceSeekPenaltyProperty` `IncursSeekPenalty == false` SSD).
* **Native `powrprof.dll` & Win11 Güç Katmanı:** `PowerGetActiveScheme`, `PowerReadACValueIndex`, `PowerWriteACValueIndex`, `PowerSetActiveScheme` ile alt süreç açmadan `<1 ms` okuma/yazma; `ActiveOverlayAcPowerScheme` prizde verimlilik kilidi (`961cc777-...`) tespiti.
* **PCIe Hat Genişliği & GPU VRAM:** `cfgmgr32.dll` (`DEVPKEY_PciDevice_CurrentLinkWidth < MaxLinkWidth`) ile gerçek hat daralması tespiti (laptoplarda doğal `x8` bağlantıda yanlış alarm üretmez, yalnızca `<= x4` uyarır; masaüstünde `< MaxLinkWidth` uyarır; boşta normal hız düşüşünü yoksayar); `HardwareInformation.qwMemorySize` ile HAGS `>= 6 GB` VRAM koruması; Strix Halo `8050S`/`8060S` ve `R7` APU iGPU tanıma.
* **Güç Kaynağı, Ekran & Ağ Filtreleri:** `GetSystemPowerStatus` ile Pilde 60 Hz (`Info`) vs Prizde 60 Hz (`Warn`) ayrımı; `DISPLAYPORT_EMBEDDED (11)` (`eDP`) ve `LVDS (6)` dahili ekran etiketi; MPO-farkındalıklı (`OverlayTestMode == 5`) karma Hz çoklu ekran kartı; `Speed > 0` + Default Gateway öncelikli ağ seçimi (`WireGuard`, `TAP`, `Radmin`, `Tailscale`, `ZeroTier`, `VMware`, `VirtualBox`, `Npcap`, `vEthernet` sanal adaptör elemesi).
* **Salt-Okunur Darboğaz Kartları:** Tek kanal RAM (`TotalSlots >= 2 && PopulatedSlots == 1`), yüksek boşta RAM (`>= %75`), `16 GB` APU/UMA sıkışması, `Uptime > 5 gün`, PCIe hat genişliği düşüşü, zorlanmış HPET (`useplatformclock`), kapalı TRIM (`DisableDeleteNotification != 0`) ve karma yenileme hızlı çift ekran (`Mixed-Hz`).

---

## 4. 20 Modüllük Katmanlı Optimizasyon Motoru

### Önerilen (`Recommended` — 10 Modül, 5×2)
1. `win_game_prio_net` — `Win32PrioritySeparation=38`, `SystemResponsiveness=10`, `NetworkThrottlingIndex=10` + tam `Tasks\Games` (`GPU Priority=8`, `Priority=6`, `Scheduling/SFIO=High`, `Latency Sensitive="True"`).
2. `mouse_raw_precision` — `HKCU\Control Panel\Mouse` `0/0/0` + canlı `SystemParametersInfoW(SPI_SETMOUSE)`.
3. `nvme_apst_latency` — AC NVMe Idle/Primary/Secondary `0 ms` (`powrprof.dll`).
4. `usb_power_guard` — AC USB Selective Suspend `0` + USB 3 Link Power Management (`d4e98f31-...`) `0`.
5. `hybrid_cpu_epp` — Hibrit CPU `PERFEPP=60%`, `PERFEPP1=20%`, yalnızca Class 1 P-Core `LATENCYHINTEPP1=0%` & `LATENCYHINTPERF1=100%` + `ActiveOverlayAcPowerScheme` Dengeli (`00000000`) hizalaması (3+ katmanlı CPU'da manuel).
6. `gpu_presentation_hygiene` — `HwSchMode=2` (HAGS, yalnızca dGPU `>= 6 GB VRAM`'de `AutoRecommended=true`), global FSO etkin (`GameDVR_FSEBehaviorMode=0`, `GameDVR_HonorUserFSEBehaviorMode=0`) ve yalnızca gerçek AMD dGPU veya laptop AMD GPU'da `EnableUlps=0` (NVIDIA ShadowPlay / Instant Replay `DwmDvrEnabledV1` tercihine dokunulmaz).
7. `game_mode_dvr` — `AutoGameModeEnabled=1`, `AppCaptureEnabled=0`, `GameDVR_Enabled=0` (yalnızca HKCU; Dual-CCD Ryzen X3D `7900X3D/7950X3D/9900X3D/9950X3D` koruması).
8. `hybrid_gpu_routing` — Jeton-korumalı `GpuPreference=1;` + eski `Discord\app-*`/`Opera GX\*` Self-Healing temizliği + Spotify kapalıyken `prefs` `ui.hardware_acceleration=true` onarımı.
9. `ethernet_eee_guard` — Aktif fiziksel Ethernet `*EEE`, `AdvancedEEE`, `PowerSavingMode`, `EnableGreenEthernet`, `GigaLite`, `EEELinkAdvertisement`, `ULPMode`, `ReduceSpeedOnPowerDown = 0`.
10. `audio_pure_stereo` — Varsayılan ses aygıtında `DisableSysFx=1` (`Equalizer APO`, `Realtek/DTS`, `Waves MaxxAudio`, `FXSound`, G HUB, Sonar, Synapse, Nahimic, Dolby korumalı).

### İsteğe Bağlı / Uzman (`Optional` — 8 Modül, 4×2)
11. `win_telemetry_edge_guard` — SKU uyumlu `AllowTelemetry` (`Home/Pro=1`, `Enterprise/Edu=0`), `DODownloadMode=0`, Edge `StartupBoostEnabled=0` & `BackgroundModeEnabled=0`.
12. `global_timer_res` — `GlobalTimerResolutionRequests = 1`.
13. `nvidia_fvsvc_dgpu_sleep` — NVIDIA hibrit laptoplarda `FvSvc` `Disabled` + `Stop` (çalışan `NVIDIA Overlay` zorla kapatılmaz).
14. `net_rsc_flowcontrol` — Aktif Wi-Fi/Ethernet `*RscIPv4` / `*RscIPv6 = 0`.
15. `win11_ai_widgets_brake` — Resmi politikalarla `DisableClickToDo=1`, `DisableAIDataAnalysis=1`, `TaskbarDa=0`, `WSAIFabricSvc=Manual`.
16. `dwm_mpo_toggle` — `OverlayTestMode = 5` (MPO kapalı).
17. `desktop_core_parking_off` — AC `CPMINCORES=100%`, `CPMINCORES1=100%`, `PCIe ASPM=0` (laptop ısı/fan uyarılı).
18. `os_services_faststartup` — `HiberbootEnabled=0`, `NtfsDisableLastAccessUpdate`, `DiagTrack`/`WerSvc`/`InventorySvc` ve yalnızca IOCTL SSD doğrulanmışsa `SysMain`.

### Bakım (`Maintenance` — 2 Modül)
19. `broken_tweak_repair` — `IoPageLockLimit=1`, `<100` fare/klavye kuyruğu ve bozuk `GameDVR_DXGIHonorFSEWindowsCompatible=1` yedekli onarımı.
20. `safe_temp_cleanup` — `%LOCALAPPDATA%\Temp` ve `CrashDumps` temizliği (`NVIDIA\DXCache`, `AMD\DxCache`, `D3DSCache` ve kilitli dosyalar kesinlikle hariç).
