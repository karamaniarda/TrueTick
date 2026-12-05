# TrueTick (`v1.0.0-beta`)

[English](README.md) · [Türkçe](README.tr.md)

Windows 11 sistemlerde donanım topolojisini harici bağımlılık olmadan salt-okunur okuyan ve yalnızca makineye uygun, kalıcı, tek tıkla geri alınabilir düşük gecikme ayarlarını uygulayan yerel masaüstü aracı.

`.NET 10` ve `WPF` ile sıfır harici NuGet paketi kullanılarak geliştirilmiştir.

**[TrueTick.exe İndir (`v1.0.0-beta`, 61.96 MB)](https://github.com/karamaniarda/TrueTick/releases/download/v1.0.0-beta/TrueTick.exe)** · [Sürüm Notları ve SHA-256](https://github.com/karamaniarda/TrueTick/releases/tag/v1.0.0-beta)

---

## Tasarım İlkeleri

* **Aç-Ayarla-Kapat:** Pencere kapandığında çalışan arka plan servisi, zamanlanmış görev veya başlangıç kaydı bırakmaz.
* **Oyun Süreçlerine Dokunmaz:** `OpenProcess`, sürücü yükleme veya sistem kancası (`hook`) kullanmaz. Ses hattında (`DisableSysFx`) `TrustedInstaller` ACL izinlerini bozmadan `SeBackupPrivilege` / `SeRestorePrivilege` ile yazar.
* **Tam Geri Alınabilirlik:** Değişiklik öncesinde yalnızca değişen değerler `%LOCALAPPDATA%\TrueTick\Backups\` altında modül etiketli JSON olarak yedeklenir. Yönetici işlemlerinde günde en fazla bir kez kilitlemeyen Windows Sistem Geri Yükleme Noktası denenir (`SRSetRestorePointW`).
* **Telemetri Yok:** İnternete veri göndermez. Dışa aktarılan Markdown raporlarından `%USERPROFILE%`, kullanıcı adı ve bilgisayar adı otomatik temizlenir.

---

## Desteklenen 7 Modül

| # | Modül | Yetki | Kapsam |
|---|---|---|---|
| 1 | Oyun Tepkisi & Ağ Zamanlayıcısı | Yönetici | `Win32PrioritySeparation=38`, MMCSS `SystemResponsiveness=10`, `NetworkThrottlingIndex=10`, `Latency Sensitive="True"` |
| 2 | NVMe SSD Gecikme Koruması | Yönetici | Aktif güç planı (`AC`) NVMe APST uyku ve gecikme eşiklerini `0 ms` yapar |
| 3 | USB Çevre Birimi Güç Koruması | Yönetici | Aktif güç planı (`AC`) USB Seçici Askıya Alma özelliğini kapatır |
| 4 | Hibrit İşlemci (`P-Core / E-Core`) Dengesi | Yönetici | `PERFEPP1=20%` (P-Core) ve `PERFEPP=60%` (E-Core); 3+ katmanlı işlemcilerde otomatik paketten hariç tutulur |
| 5 | Çift GPU Uygulama Yönlendirmesi | Standart | Gerçek entegre + harici çift GPU'da kurulu arka plan uygulamalarını dahili GPU'ya (`GpuPreference=1;`) yönlendirir |
| 6 | Oyun Modu & Arka Plan Kayıt Temizliği | Standart | Windows Oyun Modunu açar, arka plan `GameDVR` kaydını kapatır |
| 7 | Ses Hattı & Saf Stereo (`DisableSysFx`) | Yönetici | Varsayılan ses çıkışında APO/SysFx zincirini kapatır; G HUB, Sonar, Synapse, Nahimic veya Dolby Access tespitinde otomatik paketten hariç tutulur |

---

## Derleme ve Test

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
  -o dist/TrueTick_v1.0.0-beta_Portable
```

---

## İndirme & Doğrulama (`v1.0.0-beta`)

* **Dosya:** `TrueTick.exe` (`win-x64`, taşınabilir tek dosya, `61.96 MB`)
* **SHA-256:** `EDD485F301AB25F9E88BE07F526D506A2BC83A00CCC50BD8B526FC71AE4F7D6D`

[MIT Lisansı](LICENSE)
