# TrueTick — Mimari Belgesi (`v1.0.0-beta`)

## 1. Mimari İlke ("Aç-Ayarla-Kapat")

**TrueTick**, bilgisayarın gerçek donanım, sürücü, depolama, bellek, ekran, ağ ve işletim sistemi topolojisini harici NuGet paketi olmadan salt-okunur okuyup yalnızca o makineye uygun, kalıcı ve tek tıkla geri alınabilir sistem optimizasyonlarını uygulayan yerel bir Windows 11 (`WPF / .NET 10`, `x64`) masaüstü uygulamasıdır.

* **Sıfır Arka Plan Yükü:** Pencere kapandığında çalışan arka plan servisi, zamanlanmış görev veya başlangıç kaydı bırakmaz.
* **Anti-Cheat ve İzin Güvenliği:** Oyun süreçlerine `OpenProcess`, bellek enjeksiyonu veya sistem kancası (`hook`) uygulamaz. `MMDevices` ses hattı `TrustedInstaller` ACL izinlerine dokunulmadan yalnızca `SeBackupPrivilege` + `SeRestorePrivilege` (`REG_OPTION_BACKUP_RESTORE`) ile güncellenir.
* **Yerel Windows 11 Tasarım Dili:** Nötr Fluent açık (`#F3F3F3` / `#FBFBFB` / `#088756`) ve koyu (`#202020` / `#2B2B2B` / `#10E593`) temaları, `DWMWA_SYSTEMBACKDROP_TYPE = 38` (Mica) + `DWMWA_USE_IMMERSIVE_DARK_MODE = 20`, `Segoe UI Variable Text` + `Cascadia Mono` tipografi ve açılır `Expander` satırları.
* **Atomik & Modül Eşlemeli Yedekleme:** Her değişiklik öncesi yalnızca gerçekten değişecek kayıt defteri ve `powercfg` değerleri `%LOCALAPPDATA%\TrueTick\Backups\` altında `SourceModuleId` etiketiyle zaman damgalı JSON olarak saklanır; toplu paketten tekil modül geri alımında gerçek kullanıcı değerleri kurtarılır. Eski veri klasöründeki mevcut yedekler ilk açılışta silmeden ve mevcut dosyaları ezmeden kopyalanır. Yönetici yetkisinde 24 saatte en fazla 1 kez `srclient.dll` (`SRSetRestorePointW`) ile kilitlemeyen Sistem Geri Yükleme Noktası denenir.
* **OEM, Ses Yazılımı & Çok Katmanlı CPU Korumaları:** Sanal ekran bağdaştırıcıları filtrelenir; 3+ katmanlı hibrit CPU'larda ve gelişmiş ses yazılımları tespit edildiğinde ilgili modüller `AutoRecommended = false` ve açık `ConflictWarning` ile otomatik öneriden hariç tutulur.
* **Global Hata Koruması:** Beklenmedik UI veya arka plan istisnaları `%LOCALAPPDATA%\TrueTick\crash.log` dosyasına kaydedilir.

---

## 2. Depo Yapısı

```text
TrueTick/
├── TrueTick.sln
├── README.md
├── ARCHITECTURE.md
├── CHANGELOG.md
├── LICENSE
├── .gitignore
├── src/
│   └── TrueTick/                           (v1.0.0-beta — net10.0-windows, UseWPF=true, 0 NuGet)
│       ├── TrueTick.csproj                 (AssemblyName: TrueTick)
│       ├── App.xaml / App.xaml.cs          (Windows 11 Açık/Koyu tema + global hata yakalayıcı)
│       ├── MainWindow.xaml / .xaml.cs      (5 adımlı canlı tarama, 6 kimlik kartı, Akıllı Bulgular, 3 sekme)
│       └── Services/
│           ├── HardwareProbe.cs            (CPU+Katman, RAM+SMBIOS17, Gerçek GPU, Disk C:, OS+Uptime, Ağ, Ekran EDID, OEM/Ses tespiti)
│           ├── NativeAudioHelper.cs        (CoreAudio varsayılan çıkış, format çözümleme, BACKUP_RESTORE yazım)
│           ├── BackupManager.cs            (SourceModuleId etiketli JSON yedek, tek/paket geri alma, geriye dönük göç, SRSetRestorePointW)
│           └── OptimizationEngine.cs       (7 donanıma duyarlı modül, AutoRecommended/ConflictWarning, gizlilik-temiz rapor)
└── tests/
    └── TrueTick.Tests/                     (Sıfır NuGet deterministik kenar-durum test paketi — 9 test)
        ├── TrueTick.Tests.csproj
        └── Program.cs
```

---

## 3. Evrensel Donanım Sensörleri & Aşamalı Tarama

`Sistemi Tara` (`F5` / `Ctrl+R`) tetiklendiğinde 5 aşamalı tarama sırayla gerçek sensörleri okur ve her adımın süresini (`ms`) alt işlem günlüğüne yazar:

1. **İşlemci & Bellek (RAM):** `GetSystemCpuSetInformation` (hibrit P/E çekirdek maskeleri ve `EfficiencyClassCount`), `GlobalMemoryStatusEx` (kullanılabilir/kullanılan GB ve `%`), `GetSystemFirmwareTable('RSMB', 0)` (SMBIOS Type 17 kurulu kapasite, dolu slot sayısı ve `MT/s` hızı).
2. **Ekran Kartı & Sürücüler:** Display Class kayıt defterinden gerçek GPU adları (sanal ekran bağdaştırıcıları filtrelenir), `DriverVersion` ve `DriverDate`.
3. **Depolama (`C:`):** `DriveInfo("C")` kapasite/boş alan/doluluk yüzdesi + `Services\disk\Enum` disk modeli ve `NVMe`/`SATA` arayüzü.
4. **Sistem, Ağ, Ekran, Başlangıç & OEM/Ses Yazılımları:** Build `>= 22000` Windows 11 düzeltmeli sürüm adı, `Environment.TickCount64` çalışma süresi (`Uptime`), aktif `Up` Ethernet/Wi-Fi bağlantı hızı, `QueryDisplayConfig` / `DisplayConfigGetDeviceInfo` (gerçek EDID monitör adı) + `EnumDisplaySettingsW` çözünürlük/Hz verisi, etkin başlangıç uygulama sayısı ve OEM/ses yazılım tespiti.
5. **Optimizasyon Denetimi & Akıllı Bulgular:** 7 modülün canlı durumu dile bağımlı olmayan `powercfg` (GUID/hex/konum) ve kayıt defteri okumalarıyla denetlenir; gerçek anomaliler ve OEM bilgi notları **Akıllı Bulgular** altında aksiyon bağlantılarıyla listelenir.

---

## 4. Donanıma Göre Filtrelenen 7 Güvenli Modül

| # | Modül | Yetki | Koşul | Kayıt / Komut |
|---|---|---|---|---|
| 1 | **Oyun Tepkisi & Ağ Zamanlayıcısı** | Yönetici | Tüm PC'ler | `Win32PrioritySeparation=38`, `SystemResponsiveness=10`, `NetworkThrottlingIndex=10`, `Latency Sensitive="True"` |
| 2 | **NVMe SSD Gecikme Koruması** | Yönetici | Destekleyen güç planları | Aktif plan `AC`: NVMe Idle Timeout, Primary & Secondary Latency Tolerance = `0 ms` |
| 3 | **USB Çevre Birimi Güç Koruması** | Yönetici | Destekleyen güç planları | Aktif plan `AC`: USB Selective Suspend = `0` |
| 4 | **Hibrit İşlemci (P-Core / E-Core) Dengesi** | Yönetici | Hibrit CPU + hem `PERFEPP` hem `PERFEPP1` okunabiliyorsa (3+ katmanda manuel) | Aktif plan `AC`: `PERFEPP1 = 20%` (P-Core), `PERFEPP = 60%` (E-Core) |
| 5 | **Çift GPU Uygulama Yönlendirmesi** | Standart | Gerçek Entegre + Harici Çift GPU | Kurulu arka plan uygulamaları -> `GpuPreference=1;` |
| 6 | **Oyun Modu & Arka Plan Kayıt Temizliği** | Standart | Tüm PC'ler | `AutoGameModeEnabled=1`, `GameDVR_Enabled=0`, `AppCaptureEnabled=0` |
| 7 | **Ses Hattı & Saf Stereo (`DisableSysFx`)** | Yönetici | Aktif çıkış aygıtı varsa (ses yazılımı varsa manuel) | Varsayılan ses çıkışı `FxProperties\DisableSysFx = 1` (`REG_OPTION_BACKUP_RESTORE`, ACL korunur) |
