# TrueTick

[![CI & Release](https://github.com/karamaniarda/TrueTick/actions/workflows/ci-release.yml/badge.svg)](https://github.com/karamaniarda/TrueTick/actions/workflows/ci-release.yml)
[![Latest Release](https://img.shields.io/github/v/release/karamaniarda/TrueTick)](https://github.com/karamaniarda/TrueTick/releases/latest)
![.NET 10 / Windows 11](https://img.shields.io/badge/.NET_10-Windows_11_x64-512BD4)
[![GPLv3 Lisansı](https://img.shields.io/badge/License-GPLv3-10E593.svg)](LICENSE)

[English](README.md) · [Türkçe](README.tr.md)

TrueTick, 64-bit Windows 11 (`x64`) için `.NET 10` ve `WPF` ile harici NuGet paketi olmadan yazılmış, kurulumsuz tek dosya taşınabilir bir masaüstü ve CLI aracıdır. Salt-okunur başlar, arka plan servisi bırakmaz ve dış ağa veri göndermez.

Sihirli bir FPS artırıcı değildir. Bir ayar donanımınıza uymuyorsa veya sisteminiz zaten sağlıklıysa bunu *"Gerekmez"* olarak işaretler ve dokunmaz. Değişiklik yapmadan önce her modül sade özetini, dürüst yan etkisini ve kesin `Mevcut → Hedef` Kayıt Defteri, Servis veya PowerCfg yolunu gösterir.

**[TrueTick.exe İndir (`v1.2.4`)](https://github.com/karamaniarda/TrueTick/releases/download/v1.2.4/TrueTick.exe)** · [Sürüm Notları ve SHA-256](https://github.com/karamaniarda/TrueTick/releases/tag/v1.2.4) · [Değişiklik Günlüğü (`v1.2.4`)](CHANGELOG.tr.md)

*Ticari kod imzası taşımayan açık kaynaklı ikili dosya: Windows SmartScreen ilk açılışta uyarı gösterebilir. Çalıştırmadan önce SHA-256 özetini ve GitHub Build Provenance kaydını kontrol edin; bkz. [Dosya Doğrulama ve SmartScreen](#dosya-doğrulama-ve-smartscreen).*

![TrueTick Özet ekranı: donanım özeti ve öncelikli kontroller](docs/screenshots/overview.png)

![TrueTick Modül Detayı: sade özet, yan etki notu ve kesin Mevcut-Hedef teknik yolu](docs/screenshots/detail.png)

<details>
<summary>Diğer ekran görüntüleri</summary>

![TrueTick Optimizasyon ekranı: katmanlı modüller ve donanıma göre filtrelenen Gerekmez bölümü](docs/screenshots/optimizations.png)

</details>

---

## Ne Yapar?

TrueTick araçlarını beş sekmede toplar:

* **Özet:** Salt-okunur donanım ve güç özeti, makinenize özel öncelikli bulgular, Güvenli Temel hazırlık sayacı ve tek tıkla anonim teşhis raporu dışa aktarımı (`.md` veya `.txt`).
* **Optimizasyon:** Önerilen, İsteğe Bağlı ve Bakım katmanlarında 20 donanım farkındalıklı modül; her biri için üç bölümlü bilgi (`ⓘ`) detay penceresi.
* **Oyun:** Steam, Epic ve Riot yerel oyun taraması, oyun bazlı hibrit GPU tercihi yönetimi, salt-okunur Oyuna Hazır mı kontrolü ve Oyun Laboratuvarı ölçümleri (Raw Input fare yoklama hızı, sistem zamanlayıcı çözünürlüğü, isteğe bağlı yerel modem ICMP pingi).
* **Bakım:** Başlangıç uygulamaları denetçisi (Windows `StartupApproved` ile), salt-okunur zamanlanmış görev listesi, iki kademeli Windows Sistem Sağlığı (`DISM` / `SFC`) ve salt-okunur PCIe MSI Mode teşhisi.
* **Yedekler:** Atomik JSON yedeklerinin kronolojik listesi, tekil modül geri alma ve toplu **Tümünü Geri Yükle**.

Donanıma göre şekillenen somut karar örnekleri:

* **Dual-CCD Ryzen X3D koruması:** `7900X3D`, `7950X3D`, `9900X3D` ve `9950X3D` işlemcilerde 3D V-Cache çekirdek parkını korumak için Oyun Modu / DVR otomatik öneriden çıkarılır, Çekirdek Park Etme Kapalı modülü ise *"Gerekmez"* işaretlenir.
* **Dizüstü güç ve PCIe farkındalığı:** Pilde 60 Hz çalışma uyarı değil bilgi olarak gösterilir; dizüstü ekran kartlarında normal `x8` PCIe hat genişliği darboğaz sayılmaz, yalnızca `<= x4` düşüşü uyarılır.
* **Ses yazılımı ve dahili hoparlör koruması:** Üçüncü parti ses/EQ yazılımı veya dizüstü dahili hoparlörü algılandığında Saf Stereo Ses (`DisableSysFx=1`) otomatik öneriden çıkarılır.
* **OEM kontrol yazılımı uyarısı:** `MSI Center`, `OMEN Gaming Hub` veya `Armoury Crate` tespit edildiğinde, OEM yazılımında güç modu değiştirmenin Windows güç planı ayarlarını sıfırlayabileceği bildirilir.

---

## Ne Yapmaz ve Sınırlar

* **Arka plan servisi veya başlangıç ajanı bırakmaz:** Aç, uygula, kapat. Pencere kapandığında çalışan daemon, Windows servisi, zamanlanmış görev veya başlangıç kaydı kalmaz; ayar kayması kontrolü yalnızca uygulamayı açtığınızda yapılır.
* **İnternet trafiği ve telemetri yoktur:** Makinenizden dış ağa veri çıkmaz; tek ağ işlemi Oyun sekmesindeki isteğe bağlı, kullanıcı tetiklemeli yerel modem ICMP pingidir. Dışa aktarılan `.md` / `.txt` raporları yerelde kalır, tek yönlü SHA-256 anonim donanım kodu kullanır ve `%USERPROFILE%`, kullanıcı adları (OEM marka yollarını koruyarak), 8.3 kısa yollar, Windows/AzureAD SID dizeleri (`<SID>`), bilgisayar adı ile IPv4/IPv6 adreslerini (`<GATEWAY>` / `<IP>`) maskeler.
* **Debloat veya uygulama kaldırma yoktur:** Windows Store uygulamalarını silmez, üçüncü parti paket kurmaz ve debloat betikleri çalıştırmaz. Uygulama içinde geri alınamayan tek işlem isteğe bağlı `safe_temp_cleanup` bakım aracıdır.
* **Çekirdek sürücüsü yoktur (yalnızca kullanıcı modu):** Çekirdek sürücüsü yüklemez; bu nedenle SMBus SPD bellek verisi okumaz, fan eğrisi yönetmez ve BIOS/UEFI ayarlarına dokunmaz. Yalnızca 64-bit Windows 11 (`x64`) hedefler.
* **Anti-cheat dürüstlük notu:** `OpenProcess` çağırmaz, çekirdek sürücüsü yüklemez, DLL enjeksiyonu yapmaz, üçüncü parti süreçleri öldürmez (`Process.Kill`), oyun `.ini`/`.cfg` dosyalarını düzenlemez, GPU shader önbelleklerini (`DXCache`/`D3DSCache`) silmez ve `HVCI`/`VBS` güvenlik sınırlarını zayıflatmaz. Yine de hiçbir araç her anti-cheat sisteminin her Windows ayarından memnun kalacağını %100 garanti edemez; bir oyun veya anti-cheat itiraz ederse değişikliği **Yedekler** sekmesinden tek tıkla geri alabilirsiniz.
* **Mevcut sıkı kullanıcı tercihini gevşetmez:** Daha sıkı ayarlanmış kayıtlar (ör. `AllowTelemetry = 0` veya zaten `Devre Dışı` olan bir servis) asla gevşetilmez.

---

## Geri Alınabilirlik, Veri ve Sorun Giderme

* **Atomik yedekleme ve geri alma:** Geri alınabilir her yazma işleminden önce `%LOCALAPPDATA%\TrueTick\Backups\*.json` altında atomik JSON yedeği alınır ve geri yükleme durumu `restore_state.json` içinde tutulur. Tüm Kayıt Defteri türleri (`DWord`, `QWord`, `String`, `ExpandString`, `MultiString`, `Binary`) ile `PowerCfg`, `ServiceStartType`, `ScheduledTask`, `JsonFile` ve `DisplayMode` kayıtları saklanır. Tekil geri alımlar aktif yedekleri eskiden yeniye anahtar bazında birleştirerek ilk durumu geri yükler; toplu geri yükleme aktif güç planınızı korur. *(İstisna: isteğe bağlı `safe_temp_cleanup` bakım aracı `%LOCALAPPDATA%\Temp` ve `CrashDumps` içindeki kilitli olmayan dosyaları yedek almadan kalıcı siler. Resmi `HKLM` politikası kullanan isteğe bağlı `win_telemetry_edge_guard` ve `win11_ai_widgets_brake` modülleri etkinken Windows Ayarları veya Edge üzerinde "Kuruluşunuz tarafından yönetiliyor" bandı görünebilir; geri alınınca bant kalkar.)*
* **Yerel veri ve günlükler:** `%LOCALAPPDATA%\TrueTick\` klasöründe yedeklere ek olarak `logs\truetick.log` (512 KB rotasyonlu tanı günlüğü), `crash.log` (çökme günlüğü), `language.json` (dil tercihi) ve `games_config.json` (oyun listesi yapılandırması) tutulur.
* **Temiz kaldırma:** Taşınabilir olduğu için kaldırma sihirbazı yoktur. Değişiklikleri geri almak istiyorsanız önce **Yedekler** sekmesinden tümünü geri yükleyin, uygulamayı kapatın ve `TrueTick.exe` ile birlikte isterseniz `%LOCALAPPDATA%\TrueTick\` klasörünü silin. Uygulanan ayarları korumak istiyorsanız ileride geri alabilmek için yerel klasörü bırakın.
* **Hata bildirimi:** Yanlış donanım okuması veya hata durumunda **Özet** sekmesinden dışa aktarılan anonim `.md` / `.txt` raporu (gerekirse `logs\truetick.log` veya `crash.log` ile birlikte) GitHub Issues üzerinden paylaşabilirsiniz.

---

## Üç Katmanda 20 Modül

TrueTick, 20 donanım farkındalıklı modülü üç katmanda toplar:

* **Önerilen (10 modül):** **"Önerilenleri Uygula"** yalnızca algılanan donanım için `AutoRecommended == true` olan modülleri çalıştırır; sisteminize uymayanlar *"Sistemin için gerekmez"* altında kapalı kalır.
* **İsteğe Bağlı / Uzman (8 modül):** Otomatik pakete asla girmez. Her biri açık kullanıcı onayı gerektirir ve yan etkisini açıkça belirtir.
* **Bakım (2 modül):** Otomatik pakete asla girmez. Bozuk ayar onarımı ve shader önbelleğini koruyan geçici dosya temizliğini içerir.

<details>
<summary>20 modül ve donanım denetim kurallarının tam dökümü</summary>

### Donanım Denetim Kuralları (Win32 P/Invoke)
Sistem durumunu doğrudan `powrprof.dll`, `gdi32.dll` (`D3DKMTQueryAdapterInfo`), `cfgmgr32.dll`, `IOCTL_STORAGE_QUERY_PROPERTY`, `QueryDisplayConfig`, `GetSystemCpuSetInformation` ve SMBIOS Type 3 / Type 17 üzerinden okur:

* Hibrit CPU topolojisi (`P/E` ve 3+ katmanlı mimariler) ve Windows 11 `ActiveOverlayAcPowerScheme` verimlilik kilidi / En İyi Performans (`ded574b5`) tespiti
* Bellek kullanımı, kurulu kapasite, dolu yuvalar ve `MT/s` hızı (LPDDR/lehimli hariç Tek Kanal RAM, `<= 2400 MT/s` temel DDR4, masaüstü DDR5 `4800 MT/s` EXPO/XMP `[Info]`, `>= %75` boşta kullanım ve `16 GB` APU/UMA baskısı uyarıları)
* Fiziksel GPU'lar, sürücü sürüm/tarihleri, VRAM kapasitesi (`>= 6 GB` HAGS eşiği), canlı WDDM 2.7 HAGS durumu (`HwSchSupported`/`HwSchEnabled`), AMD `8050S`/`8060S`/`R7` APU iGPU tanıma, `cfgmgr32.dll` PCIe hat genişliği düşüşü (masaüstü `< MaxLinkWidth`; laptoplar normal `x8`'i yok sayar, `<= x4` uyarır) ve ReBAR BAR boyutu okuması
* Doğrudan `\\.\C:` `IOCTL_STORAGE_QUERY_PROPERTY` NVMe/SSD doğrulaması, TRIM (`DisableDeleteNotification`) ve zorlanmış HPET (`useplatformclock`) kontrolleri
* SMBIOS Type 3 kasa türü ayrımı (geçerli masaüstü kasa türü bildiren anakartlarda USB UPS bağlı masaüstülerinin yanlışlıkla dizüstü sayılmasını önler), güç kaynağı (`AC`/Pil ve Enerji Tasarrufu) farkındalığı (pilde 60 Hz bilgi, prizde 60 Hz uyarı), `eDP`/`LVDS` dahili panel etiketleme, MPO farkındalıklı karma-Hz çoklu monitör bilgisi, `> 5 gün` çalışma süresi Hızlı Başlatma uyarısı ve VPN/sanal bağdaştırıcıları (`WireGuard`, `TAP`, `Radmin`, `Tailscale`, `ZeroTier`, `VMware`, `VirtualBox`, `Npcap`, `vEthernet`) eleyen Varsayılan Ağ Geçidi seçimi

### Önerilen (10 Modül, 5x2)
1. `win_game_prio_net`: `Win32PrioritySeparation=38`, `SystemResponsiveness=10`, Windows varsayılan `NetworkThrottlingIndex=10` korunur ve MMCSS `Tasks\Games` (`GPU Priority=8`, `Priority=6`, `Scheduling/SFIO=High`) ayarlanır.
2. `mouse_raw_precision`: İşaretçi hassasiyetini artır ayarını (`0/0/0`) kapatır ve `SystemParametersInfoW(SPI_SETMOUSE)` ile anında uygular (yedek geri yükleme dahil); modern oyunların çoğunun Raw Input (`WM_INPUT`) kullandığını açıkça belirtir.
3. `nvme_apst_latency`: AC NVMe Idle/Primary/Secondary gecikme toleransını `powrprof.dll` ile `0 ms` yapar.
4. `usb_power_guard`: AC USB Seçmeli Askıya Alma ve USB 3 Bağlantı Güç Yönetimini (`d4e98f31-...`) kapatır.
5. `hybrid_cpu_epp`: Hibrit CPU'lar: `PERFEPP=%60`, `PERFEPP1=%20`, yalnızca Class 1 P-Core `LATENCYHINTEPP1=%0` ve `LATENCYHINTPERF1=%100`, ayrıca doğrudan `PowerSchemes` kayıt defterine yazmadan yalnızca prizde `powrprof.dll!PowerSetActiveOverlayScheme` Dengeli hizalaması (3+ katmanlı CPU'larda manuel).
6. `gpu_presentation_hygiene`: Canlı WDDM 2.7 HAGS durumunu doğrular (varsayılan açık RTX sistemlerde yanlış pozitif üretmez), gerektiğinde `HwSchMode=2` uygular (NVIDIA DLSS Frame Generation için gereklidir; yalnızca `>= 6 GB VRAM` dGPU'da otomatik önerilir, kullanıcı `HwSchMode=1` ile açıkça kapattıysa manuel bırakılır, yeniden başlatma gerekir), genel FSO etkin (`GameDVR_FSEBehaviorMode=0` ve `GameDVR_HonorUserFSEBehaviorMode=0`) ve gerçek AMD dGPU/laptop GPU'da `EnableUlps=0`; NVIDIA ShadowPlay / Instant Replay (`DwmDvrEnabledV1`) tercihine dokunulmaz.
7. `game_mode_dvr`: `AutoGameModeEnabled=1`, `AppCaptureEnabled=0`, `GameDVR_Enabled=0` (yalnızca HKCU; Dual-CCD Ryzen `7900X3D`/`7950X3D`/`9900X3D`/`9950X3D` işlemcilerde otomatik hariç).
8. `hybrid_gpu_routing`: Mevcut bayrakları (`AutoHDREnable`/`SwapEffectUpgradeEnable`) koruyarak `GpuPreference=1;` yazar, ölü `Discord\app-*` ve `Opera GX\*` yollarını otomatik temizler ve Spotify kapalıyken `prefs` donanım hızlandırma ayarını onarır (masaüstülerde ve birincil ekranı doğrudan dGPU'ya bağlı laptoplarda manuel bırakılır).
9. `ethernet_eee_guard`: Aktif fiziksel Ethernet üzerinde `*EEE`, `AdvancedEEE`, `PowerSavingMode`, `EnableGreenEthernet`, `GigaLite`, `EEELinkAdvertisement`, `ULPMode` ve `ReduceSpeedOnPowerDown` kapatılır.
10. `audio_pure_stereo`: Varsayılan ses çıkışında `DisableSysFx=1` (üçüncü parti ses/EQ yazılımları veya laptop dahili hoparlörü algılanırsa otomatik hariç; yeniden başlatma veya Windows Ses servisi yenilemesi gerekir).

### İsteğe Bağlı / Uzman (8 Modül, 4x2, Asla Otomatik Uygulanmaz)
11. `win_telemetry_edge_guard`: SKU uyumlu `AllowTelemetry` (`Home/Pro=1`, `Enterprise/Edu=0`), `DODownloadMode=0`, Edge `StartupBoostEnabled=0` ve `BackgroundModeEnabled=0`. Resmi `HKLM` politikaları geri alınana kadar Windows Ayarları/Edge'de "Kuruluşunuz tarafından yönetiliyor" bandı gösterebilir.
12. `global_timer_res`: Windows 11'de `GlobalTimerResolutionRequests = 1` (yeniden başlatma gerekir; laptop boşta güç notu).
13. `nvidia_fvsvc_dgpu_sleep`: NVIDIA hibrit laptoplarda `FvSvc` servisini devre dışı bırakır ve durdurur (çalışan `NVIDIA Overlay` sürecini zorla kapatmaz; Instant Replay korunur).
14. `net_rsc_flowcontrol`: Aktif Wi-Fi/Ethernet üzerinde `*RscIPv4`/`*RscIPv6` kapatır.
15. `win11_ai_widgets_brake`: Resmi `HKLM` politikaları `DisableClickToDo=1`, `DisableAIDataAnalysis=1`, birincil Widgets politikası `HKLM\SOFTWARE\Policies\Microsoft\Dsh\AllowNewsAndInterests=0`, ikincil `HKCU\...\TaskbarDa=0` (farklı-hesap yükseltmede veya erişim engeli durumunda atlanır) ve `WSAIFabricSvc=Elle` (`Devre Dışı` korunur). Geri alınana kadar Windows Ayarları'nda "Kuruluşunuz tarafından yönetiliyor" bandı gösterebilir.
16. `dwm_mpo_toggle`: `OverlayTestMode = 5` (karma-Hz kurulumlar için MPO anahtarı).
17. `desktop_core_parking_off`: AC `CPMINCORES=%100`, `CPMINCORES1=%100`, `PCIe ASPM=0` (laptop ısı/fan uyarısı; Dual-CCD Ryzen `7900X3D`/`7950X3D`/`9900X3D`/`9950X3D` işlemcilerde 3D V-Cache çekirdek parkını korumak için otomatik `Gerekmez` olur).
18. `os_services_faststartup`: `HiberbootEnabled=0`, `NtfsDisableLastAccessUpdate`, `DiagTrack`/`WerSvc`/`InventorySvc` ve yalnızca `IOCTL_STORAGE_QUERY_PROPERTY` SSD doğruladığında `SysMain`.

### Bakım (2 Modül, Asla Otomatik Uygulanmaz)
19. `broken_tweak_repair`: Eski/etkisiz `IoPageLockLimit=1` kaydını temizler, `<100` fare/klavye kuyruk boyutlarını, `NetworkThrottlingIndex=0xFFFFFFFF → 10` ve eski `GameDVR_DXGIHonorFSEWindowsCompatible=1` kayıtlarını yedekli onarır.
20. `safe_temp_cleanup`: `%LOCALAPPDATA%\Temp` ve `%LOCALAPPDATA%\CrashDumps` içindeki kilitli olmayan dosyaları sınırlı önizleme (`1200 ms` / `25.000` dosya tavanı + doğrulama önbelleği, sınırsız temizlik) ile kalıcı siler (geri alınmayan bakım aracı); `NVIDIA\DXCache`, `AMD\DxCache`, `D3DSCache`, aktif NVIDIA geçici kayıt/Highlights klasörleri, symlink/junction (`ReparsePoint`) noktaları ve kilitli dosyaları kesinlikle hariç tutar.

</details>

---

## Dosya Doğrulama ve SmartScreen

`TrueTick.exe` ve eşleşen `TrueTick.exe.sha256` özet dosyasını [GitHub Releases](https://github.com/karamaniarda/TrueTick/releases/latest) sayfasından indirebilirsiniz. Açık kaynaklı ikili dosya ticari Authenticode kod imzası taşımadığı için Windows SmartScreen ilk açılışta uyarı gösterebilir. Önce dosya özetini ve GitHub Build Provenance doğrulamasını kontrol edin; yalnızca değerler birebir eşleşiyorsa **Ek bilgi > Yine de çalıştır** adımına geçin (veya aşağıdan doğrudan kaynaktan derleyin):

```powershell
# SHA-256 özetini TrueTick.exe.sha256 ile karşılaştır
Get-FileHash .\TrueTick.exe -Algorithm SHA256

# GitHub CLI ile CI derleme kökenini (Build Provenance) doğrula
gh attestation verify TrueTick.exe -R karamaniarda/TrueTick
```

---

## Neden Yönetici Yetkisi?

* **Varsayılan olarak salt-okunur:** TrueTick UAC zorlamadan standart kullanıcı yetkisiyle açılır (ilk açılışta Türkçe Windows sistemlerde Türkçe, diğer tüm sistemlerde İngilizce başlar; üst çubuktan anlık TR ↔ EN geçişi yapılır). Donanım taraması, Oyuna Hazır mı kontrolü, PCIe MSI Mode teşhisi ve anonim rapor dışa aktarımı yönetici yetkisi gerektirmez.
* **Yalnızca yazma anında yükseltme:** Yönetici yetkisi yalnızca siz açıkça sistem düzeyinde ayar uygularken, Windows servisi veya başlangıç kaydı düzenlerken, `DISM`/`SFC` çalıştırırken veya makine düzeyi yedek geri yüklerken (`HKLM`, Service Control Manager, `powrprof.dll`) temalı UAC yeniden başlatma onay penceresiyle istenir.
* **Farklı-hesap güvenlik kilidi:** Oturum açmış kullanıcıdan farklı bir yönetici hesabıyla yükseltme yapıldığında, yanlış kullanıcı profiline yazmamak için tüm `HKCU` ve kullanıcı profili değişiklikleri otomatik kilitlenir.
* **En az yetkili ses yazımı:** Ses ayarı (`DisableSysFx`), `TrustedInstaller` ACL sahipliğini değiştirmeden `SeBackupPrivilege` / `SeRestorePrivilege` ile uygulanır.

---

## Taşınabilir Profil (`.truetick.json`) ve CLI

Arayüzden gizlilik temiz `.truetick.json` profilleri dışa/içe aktarabilir (yalnızca modül ID'leri ve isteğe bağlı uygulama adları, kullanıcı yolu yok) veya CLI üzerinden çalıştırabilirsiniz:

```powershell
# GUI açmadan tam Markdown teşhis raporu dışa aktar
.\TrueTick.exe --export-report C:\Temp\rapor.md

# Taşınabilir .truetick.json profilini doğrulayıp yedekli uygula
.\TrueTick.exe --apply-profile .\profilim.truetick.json
```

---

## Derleme ve Test

Gereksinim: Windows 11 (`x64`) ve `.NET 10 SDK`.

```powershell
# Çözümü derle (0 hata, 0 uyarı) ve 104 deterministik testi çalıştır
dotnet build src/TrueTick/TrueTick.csproj -c Release /warnaserror
dotnet run --project tests/TrueTick.Tests/TrueTick.Tests.csproj -c Release

# Tek dosya taşınabilir sürüm üret
dotnet publish src/TrueTick/TrueTick.csproj -p:PublishProfile=PortableWinX64 -o dist/TrueTick_v1.2.4_Portable
```

---

## Nasıl Geliştirildi?

TrueTick'i bireysel olarak geliştiriyor ve sürdürüyorum. Geliştirme sırasında yapay zeka kodlama araçlarından yararlanıyorum; ancak mimari kararlar, proje kuralları ([AGENTS.md](AGENTS.md)), otomatik test denetimleri ve gerçek donanım testleri doğrudan benim kontrolümde ilerler. TrueTick'in kendisi hiçbir yapay zeka özelliği içermez ve herhangi bir yapay zeka veya bulut servisine bağlanmaz.

---

## Lisans

[GNU General Public License v3.0 (GPLv3)](LICENSE)
