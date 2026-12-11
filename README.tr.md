# TrueTick

[![CI & Release](https://github.com/karamaniarda/TrueTick/actions/workflows/ci-release.yml/badge.svg)](https://github.com/karamaniarda/TrueTick/actions/workflows/ci-release.yml)
[![Latest Release](https://img.shields.io/github/v/release/karamaniarda/TrueTick)](https://github.com/karamaniarda/TrueTick/releases/latest)
![.NET 10 / Windows 11](https://img.shields.io/badge/.NET_10-Windows_11_x64-512BD4)
[![GPLv3 Lisansı](https://img.shields.io/badge/License-GPLv3-10E593.svg)](LICENSE)

[English](README.md) · [Türkçe](README.tr.md)

Windows 11 (`x64`) sistemlerde donanım topolojisini harici bağımlılık olmadan doğrudan Win32 API'leriyle salt-okunur okuyan ve yalnızca makineye uygun, katmanlı, kalıcı, tek tıkla geri alınabilir düşük gecikme ayarlarını uygulayan yerel masaüstü ve CLI aracı.

`.NET 10` ve `WPF` ile **sıfır harici NuGet paketi** kullanılarak geliştirilmiştir.

**[TrueTick.exe İndir (`v1.2.1`)](https://github.com/karamaniarda/TrueTick/releases/download/v1.2.1/TrueTick.exe)** · [Sürüm Notları ve SHA-256](https://github.com/karamaniarda/TrueTick/releases/tag/v1.2.1)

![TrueTick Özet — donanım özeti ve refleksif rehber](docs/screenshots/overview.png)

---

## v1.2.1 Yenilikleri

* **v1.2.1 Cerrahi Düzeltmeler & Oturum Etki Özeti:** Tekil/paket/`RestoreAll` geri alma sonrası sahte `[DRIFT]` giderildi, `Yedekler` sekmesinde aktif/arşiv ayrımı ve drift onarım günlüğünde modül ad/ID detayı eklendi; `Win11AiWidgetsBrake` ACL atlama raporu dürüstleştirildi; `schtasks.exe` zaman aşımı `10 s` ve uyarı bayrağı eklendi; teşhis raporundaki `Bakım (Bakım)` tekrarı temizlendi; oturum net değişim takibi ile şerit oto-kapanma/araç ipucu ve kapanışta kısa etki özeti eklendi.

* **5 Sekmeli Modüler Mimari (`Özet · Optimizasyon · Oyun · Bakım · Yedekler`):** Sekme başına `UserControl`, paylaşılan `AppSession`, tek `SafeAsync` sarmalayıcı ve merkezi çift dilli `Strings` / `Loc` / `ModuleLocalization` tablosu.
* **Canlı TR ↔ EN Dil Geçişi:** Üst çubuktan yeniden başlatmasız canlı Türkçe/İngilizce geçişi (`%LOCALAPPDATA%\TrueTick\language.json`); tüm arayüz, 20 modül, işlem günlüğü, yedekler ve teşhis raporu aktif dili izler.
* **Refleksif Rehber (`AdvisorEngine`) & Tek Tıkla Hz Düzeltme:** Özet tepesinde kişisel brifing + en fazla 3 öncelikli eylem; Optimizasyon'da kapalı *"Sistemin için gerekmez (N)"* bölümü; `CDS_TEST` + 15 sn geri sayımlı otomatik geri dönüşlü ekran yenileme hızı düzeltmesi (pilde gizli).
* **Oyun Sekmesi & Oyun Laboratuvarı:** Steam, Epic, Riot, EA ve Battle.net yerel manifest tarayıcısı (~25 rekabetçi oyun tablosu, klasör/elle `.exe` ekleme, hibrit GPU tercihi), ~200 ms salt-okunur *"Oyuna Hazır mı?"* 7 kriterli kontrol (üçüncü parti `Process.Kill` yok), 5 sn Raw Input (`WM_INPUT`) fare yoklama/jitter testi, anlık `NtQueryTimerResolution` ve yalnızca yerel modem ping/jitter ölçümü.
* **Bakım Sekmesi:** Yedekli `StartupApproved` Başlangıç Denetçisi (kritik sürücü/güvenlik/OEM koruması + salt-okunur Zamanlanmış Görevler), 2 kademeli Sistem Sağlığı (`DISM /CheckHealth`, iptal edilebilir `sfc /verifyonly`, bozulma doğrulamalı ve iptal kilitli `DISM /RestoreHealth` → `sfc /scannow` + geri yükleme noktası ve kapanış engeli) ve salt-okunur PCIe MSI Mode teşhisi.
* **Deterministik Kanıt & Anonim Rapor (`TT_YYMMDD_HHmm_LXXXX.md`):** `cfgmgr32.dll` PCIe BAR ReBAR/HPET/TRIM/Timer kanıt ekranı, ilk açılış/geçiş karşılama penceresi, anonim kronolojik dosya adı (`LXXXX`/`DXXXX`), ham HTML içermeyen kompakt özet ve modül tablolu TR/EN rapor + oturum geçmişi + genişletilmiş gizlilik maskelemesi (`%USERPROFILE%`, `<USER>`, `<PC>`, `<SID>`, 8.3 kısa yollar, farklı-hesap masaüstü kullanıcısı).
* **Farklı-Hesap Koruması & `TaskbarDa` Makine Politikası:** Widgets için birincil `HKLM\SOFTWARE\Policies\Microsoft\Dsh\AllowNewsAndInterests = 0` politikası; farklı yönetici hesabıyla yükseltmede `HKCU` ve kullanıcı profili (`SafeTempCleanup`, `games_config.json`, `JsonFileEntries`) yazma/geri yüklemeleri kilitlenir.
* **70/70** izole deterministik test başarılı.

---

## Ekran Görüntüleri

![TrueTick Optimizasyon — katmanlı modüller ve durum özeti](docs/screenshots/optimizations.png)

![TrueTick Modül Detayı — 3 bölümlü teknik inceleme görünümü](docs/screenshots/detail.png)

---

## Tasarım İlkeleri

* **Aç-Ayarla-Kapat:** Pencere kapandığında çalışan arka plan servisi, daemon, zamanlanmış görev veya başlangıç kaydı bırakmaz. Drift (sürüklenme) tespiti uygulama açıldığında anlık yapılır.
* **Oyun Süreçlerine Dokunmaz:** `OpenProcess`, sürücü yükleme, `HVCI/VBS` kapatma, oyun `.ini`/`.cfg` düzenleme, shader önbelleği (`DXCache`/`D3DSCache`) silme veya PCI ses aygıtlarına `MSISupported=1` yazma yapmaz. Ses hattında (`DisableSysFx`) `TrustedInstaller` ACL izinlerini bozmadan `SeBackupPrivilege` / `SeRestorePrivilege` ile yazar.
* **Atomik & Çok Türlü Geri Alınabilirlik:** Tüm kayıt defteri türlerini (`DWord`, `QWord`, `String`, `ExpandString`, `MultiString`, `Binary`) + `PowerCfg`, `ServiceStartType`, `ScheduledTask` ve `JsonFile` kayıtlarını `%LOCALAPPDATA%\TrueTick\Backups\` altında atomik JSON olarak saklar. `RestoreAll` kullanıcının mevcut aktif güç planını korur.
* **Telemetri Yok:** İnternete veri göndermez. `TT_YYMMDD_HHmm_LXXXX.md` / `DXXXX` raporları tek yönlü SHA-256 anonim donanım kodu kullanır; `%USERPROFILE%`, yol sınırlarındaki kullanıcı adları, 8.3 kısa yollar, Windows SID dizeleri (`<SID>`), farklı-hesap etkileşimli kullanıcısı ve bilgisayar adı `Pro`/`AMD` gibi teknik kelimeleri bozmadan temizlenir.

---

## 20 Modüllük Katmanlı Motor

**"Önerilenleri Uygula"** yalnızca `Önerilen (Recommended)` bölümündeki `AutoRecommended == true` modülleri çalıştırır; `İsteğe Bağlı` ve `Bakım` modülleri otomatik pakete asla girmez.

* **Sabit Boyutlu Koyu Arayüz (`1020×640`):** Tek koyu obsidyen tema (`#0D1014` / `#10E593`), 5 üst sekme, canlı TR ↔ EN geçişi, gerektiğinde kayan içerik alanı ve `ⓘ` detay/günlük/kanıt modal overlay'leri.
* **Önerilen (10 Modül — 5×2):** `win_game_prio_net`, `mouse_raw_precision`, `nvme_apst_latency`, `usb_power_guard`, `hybrid_cpu_epp`, `gpu_presentation_hygiene` (HAGS `>= 6 GB` dGPU VRAM korumalı, gerçek AMD dGPU/laptopta `EnableUlps=0`, NVIDIA `DwmDvrEnabledV1` kayıt tercihine dokunulmaz), `game_mode_dvr` (Dual-CCD Ryzen X3D korumalı), `hybrid_gpu_routing` (jeton-korumalı + `Discord`/`Opera GX` Self-Healing + Spotify `prefs`), `ethernet_eee_guard`, `audio_pure_stereo`.
* **İsteğe Bağlı / Uzman (8 Modül — 4×2):** `win_telemetry_edge_guard` (SKU uyumlu), `global_timer_res`, `nvidia_fvsvc_dgpu_sleep` (NVIDIA hibrit laptoplar), `net_rsc_flowcontrol`, `win11_ai_widgets_brake` (`DisableClickToDo=1`, `DisableAIDataAnalysis=1`, birincil `HKLM\...\Dsh\AllowNewsAndInterests=0` politikası, en-iyi-çaba `TaskbarDa=0`, `WSAIFabricSvc=Elle`), `dwm_mpo_toggle`, `desktop_core_parking_off`, `os_services_faststartup` (IOCTL SSD doğrulamalı `SysMain`).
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

## Derleme ve Test (70/70 PASS)

Gereksinim: Windows 11 (`x64`) ve `.NET 10 SDK`.

```powershell
dotnet build src/TrueTick/TrueTick.csproj -c Release /warnaserror
dotnet run --project tests/TrueTick.Tests/TrueTick.Tests.csproj -c Release

dotnet publish src/TrueTick/TrueTick.csproj -p:PublishProfile=PortableWinX64 -o dist/TrueTick_v1.2.1_Portable
```

---

## İndirme & Doğrulama

`TrueTick.exe` ve eşleşen `TrueTick.exe.sha256` özet dosyasını [GitHub Releases](https://github.com/karamaniarda/TrueTick/releases/latest) sayfasından indirebilirsiniz. Açık kaynaklı ikili dosya ticari kod imzası taşımadığı için Windows SmartScreen ilk açılışta uyarı gösterebilir; çalıştırmadan önce dosya özetini ilgili sürümdeki `TrueTick.exe.sha256` ekiyle karşılaştırın:

```powershell
Get-FileHash .\TrueTick.exe -Algorithm SHA256
```

[GNU General Public License v3.0 (GPLv3)](LICENSE)
