# TrueTick (`v1.1.1`)

[English](README.md) · [Türkçe](README.tr.md)

Windows 11 (`x64`) sistemlerde donanım topolojisini harici bağımlılık olmadan doğrudan Win32 API'leriyle salt-okunur okuyan ve yalnızca makineye uygun, katmanlı, kalıcı, tek tıkla geri alınabilir düşük gecikme ayarlarını uygulayan yerel masaüstü ve CLI aracı.

`.NET 10` ve `WPF` ile **sıfır harici NuGet paketi** kullanılarak geliştirilmiştir.

**[TrueTick.exe İndir (`v1.1.1`, 62.01 MB)](https://github.com/karamaniarda/TrueTick/releases/download/v1.1.1/TrueTick.exe)** · [Sürüm Notları ve SHA-256](https://github.com/karamaniarda/TrueTick/releases/tag/v1.1.1)

---

## v1.1.1 Yenilikleri

* **Saha güvenlik düzeltmeleri:** NVIDIA Instant Replay artık bozulmuyor (`DwmDvrEnabledV1`'e dokunulmaz); masaüstü AMD iGPU `EnableUlps` koruması; masaüstü PC'lerde arka plan uygulama GPU yönlendirmesi otomatik önerilmez.
* **Sıkı ayarlar asla gevşetilmez:** `AllowTelemetry = 0` olarak kalır; zaten `Devre Dışı (4)` olan servisler `Elle (3)` durumuna çekilmez.
* **Donanım desteği:** Intel NIC EEE anahtarları, BitLocker durum kodları 5–8, Logitech G HUB algılama, homojen CPU çekirdek park etme düzeltmesi.
* **Tek örnek kilidi** (`Mutex`) ve daha güvenli geçici dosya temizliği (`.NET` açma klasörleri ve çalışan uygulama dizini hariç).
* **Sadeleşen arayüz:** keskin logo, sade Türkçe kartlar, `Pakette` / `Manuel` ayrımı, 3 bölümlü `ⓘ` detayı, "Güvenli Temel" çubuğu, tıklanabilir darboğaz kartları ve işlem sonrası özet şeridi.
* **29/29** deterministik test başarılı.

---

## Tasarım İlkeleri

* **Aç-Ayarla-Kapat:** Pencere kapandığında çalışan arka plan servisi, daemon, zamanlanmış görev veya başlangıç kaydı bırakmaz. Drift (sürüklenme) tespiti uygulama açıldığında anlık yapılır.
* **Oyun Süreçlerine Dokunmaz:** `OpenProcess`, sürücü yükleme, `HVCI/VBS` kapatma, oyun `.ini`/`.cfg` düzenleme, shader önbelleği (`DXCache`/`D3DSCache`) silme veya PCI ses aygıtlarına `MSISupported=1` yazma yapmaz. Ses hattında (`DisableSysFx`) `TrustedInstaller` ACL izinlerini bozmadan `SeBackupPrivilege` / `SeRestorePrivilege` ile yazar.
* **Atomik & Çok Türlü Geri Alınabilirlik:** Tüm kayıt defteri türlerini (`DWord`, `QWord`, `String`, `ExpandString`, `MultiString`, `Binary`) + `PowerCfg`, `ServiceStartType`, `ScheduledTask` ve `JsonFile` kayıtlarını `%LOCALAPPDATA%\TrueTick\Backups\` altında atomik JSON olarak saklar. `RestoreAll` kullanıcının mevcut aktif güç planını korur.
* **Telemetri Yok:** İnternete veri göndermez. `TrueTick_Teshis_<Etiket>_yyyyMMdd_HHmm.md` raporlarından `%USERPROFILE%`, yol sınırları içindeki kullanıcı adları ve bilgisayar adı `Pro`/`AMD` gibi teknik kelimeleri bozmadan temizlenir.

---

## 20 Modüllük Katmanlı Motor

**"Önerilenleri Uygula"** yalnızca `Önerilen (Recommended)` bölümündeki `AutoRecommended == true` modülleri çalıştırır; `İsteğe Bağlı` ve `Bakım` modülleri otomatik pakete asla girmez.

* **Sabit Boyutlu Koyu Arayüz (`1020×640`):** Tek koyu obsidyen tema (`#0D1014` / `#10E593`), üst sekmeler, kaydırmasız `10 / 8 / 2` simetrik kart ızgarası ve `ⓘ` detay modal overlay'i.
* **Önerilen (10 Modül — 5×2):** `win_game_prio_net`, `mouse_raw_precision`, `nvme_apst_latency`, `usb_power_guard`, `hybrid_cpu_epp`, `gpu_presentation_hygiene` (HAGS `>= 6 GB` dGPU VRAM korumalı), `game_mode_dvr` (Dual-CCD Ryzen X3D korumalı), `hybrid_gpu_routing` (jeton-korumalı + `Discord`/`Opera GX` Self-Healing + Spotify `prefs`), `ethernet_eee_guard`, `audio_pure_stereo`.
* **İsteğe Bağlı / Uzman (8 Modül — 4×2):** `win_telemetry_edge_guard` (SKU uyumlu), `global_timer_res`, `nvidia_fvsvc_dgpu_sleep` (NVIDIA hibrit laptoplar), `net_rsc_flowcontrol`, `win11_ai_widgets_brake`, `dwm_mpo_toggle`, `desktop_core_parking_off`, `os_services_faststartup` (IOCTL SSD doğrulamalı `SysMain`).
* **Bakım (2 Modül — 1×2):** `broken_tweak_repair` ve `safe_temp_cleanup` (`NVIDIA\DXCache`, `AMD\DxCache`, `D3DSCache` kesinlikle hariç).

---

## Taşınabilir Profil (`.truetick.json`) & CLI

```powershell
# GUI açmadan tam Markdown teşhis raporu dışa aktar
.\TrueTick.exe --export-report C:\Temp\rapor.md

# Taşınabilir .truetick.json profilini doğrulayıp yedekli uygula
.\TrueTick.exe --apply-profile .\profilim.truetick.json
```

---

## Derleme ve Test (29/29 PASS)

Gereksinim: Windows 11 (`x64`) ve `.NET 10 SDK`.

```powershell
dotnet build TrueTick.sln -c Release
dotnet run --project tests/TrueTick.Tests/TrueTick.Tests.csproj -c Release

dotnet publish src/TrueTick/TrueTick.csproj -c Release -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none `
  -p:DebugSymbols=false `
  -o dist/TrueTick_v1.1.1_Portable
```

---

## İndirme & Doğrulama (`v1.1.1`)

* **Dosya:** `TrueTick.exe` (`win-x64`, taşınabilir tek dosya, `62.01 MB`)
* **SHA-256:** `7E7F9EFC096AB165625E112D9099E538892EB9848D77F888CE029E154AF7BDC2`

[MIT Lisansı](LICENSE)
