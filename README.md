# TrueTick (`v1.0.0-beta`)

Windows 11 sistemlerde donanım topolojisini harici bağımlılık olmadan salt-okunur tespit eden ve yalnızca makineye uygun, kalıcı, tek tıkla geri alınabilir düşük gecikme ayarlarını uygulayan açık kaynaklı yerel masaüstü uygulaması.

## Ne Yapar?

* **Evrensel Donanım & Sistem Taraması:** İşlemci çekirdek topolojisi (P-Core / E-Core ve 3+ katmanlı hibrit ayrımı), bellek kapasitesi ve SMBIOS Type 17 slot/hız bilgisi, bağlı gerçek ekran kartları (sanal ekran bağdaştırıcıları filtrelenir) ve sürücü sürümleri, sistem diski (`C:`) arayüzü ve doluluğu, gerçek monitör EDID adları ve yenileme hızları, aktif ağ bağlantısı, çalışma süresi (`Uptime`) ve etkin başlangıç uygulama sayısını doğrudan Win32/Registry üzerinden okur.
* **Akıllı Bulgular:** Düşük Hz çalışan monitör, yüksek disk doluluğu, uzun yeniden başlatmasız çalışma süresi, kalabalık başlangıç listesi, OEM güç modu uyarısı veya masaüstünde tek kanal / düşük RAM hızı gibi somut bulguları ilgili Windows ayar kısayollarıyla listeler.
* **Tam Şeffaflık, Korumalar & Geri Alınabilirlik:** Her optimizasyon modülü dokunacağı kayıt defteri anahtarını veya `powercfg` GUID değerini `Mevcut -> Hedef` biçiminde gösterir. Değişiklik öncesinde yalnızca değişen değerler `%LOCALAPPDATA%\TrueTick\Backups\` klasörüne modül etiketli JSON olarak yedeklenir ve Yönetici yetkisinde 24 saatte en fazla 1 kez kilitlemeyen Windows Sistem Geri Yükleme Noktası denenir. OEM kontrol yazılımları ve gelişmiş ses yazılımları otomatik tespit edilerek çakışma koruması uygulanır.
* **Gizlilik Temiz Teşhis Raporu:** Markdown formatında kopyalanabilir/dışa aktarılabilir sistem raporu (`TrueTick_Teshis_*.md`) üretir; kullanıcı adı, bilgisayar adı veya ham profil yolu içermez.

## Ne Yapmaz?

* **Arka Planda Çalışmaz:** Pencere kapandığında hiçbir arka plan servisi, zamanlanmış görev veya başlangıç kaydı bırakmaz ("Aç-Ayarla-Kapat").
* **Oyun Süreçlerine Dokunmaz:** `OpenProcess`, bellek müdahalesi, sürücü yükleme veya sistem kancası (`hook`) kullanmaz; anti-cheat sistemleriyle çakışacak işlem yapmaz.
* **Sistem ACL İzinlerini Bozmaz:** Ses hattı (`DisableSysFx`) ayarında sahiplik almaz veya ACL değiştirmez; yalnızca `SeBackupPrivilege` + `SeRestorePrivilege` ile yazar.
* **Harici Paket / Telemetri İçermez:** Sıfır NuGet paketi ile derlenir, internete veri göndermez.

## Desteklenen 7 Optimizasyon Modülü

| # | Modül | Yetki | Kapsam |
|---|---|---|---|
| 1 | **Oyun Tepkisi & Ağ Zamanlayıcısı** | Yönetici | Ön plan kuantumu (`0x26`) ve MMCSS oyun/ağ öncelik parametreleri |
| 2 | **NVMe SSD Gecikme Koruması** | Yönetici | Aktif güç planı (`AC`) NVMe APST uyku ve gecikme eşiklerini `0 ms` yapar |
| 3 | **USB Çevre Birimi Güç Koruması** | Yönetici | Aktif güç planı (`AC`) USB Seçici Askıya Alma özelliğini kapatır |
| 4 | **Hibrit İşlemci (P-Core / E-Core) Dengesi** | Yönetici | Hibrit işlemcilerde `PERFEPP1=20%` (P-Core) ve `PERFEPP=60%` (E-Core); 3+ katmanlı mimaride manuel |
| 5 | **Çift GPU Uygulama Yönlendirmesi** | Standart | Gerçek entegre + harici çift GPU'lu sistemlerde kurulu arka plan uygulamalarını dahili GPU'ya (`GpuPreference=1;`) yönlendirir |
| 6 | **Oyun Modu & Arka Plan Kayıt Temizliği** | Standart | Windows Oyun Modunu açar, GameDVR arka plan kaydını kapatır |
| 7 | **Ses Hattı & Saf Stereo (`DisableSysFx`)** | Yönetici | Varsayılan ses çıkışında APO/SysFx ek DSP zincirini ACL bozmadan kapatır; gelişmiş ses yazılımı tespitinde manuel |

## Kaynak Koddan Derleme

Gereksinim: Windows 11 (`x64`) ve `.NET 10 SDK`.

```powershell
# Çözüm derleme ve otomatik kenar-durum testleri (9 test)
dotnet build TrueTick.sln -c Release
dotnet run --project tests/TrueTick.Tests/TrueTick.Tests.csproj -c Release

# Tek dosya taşınabilir (Self-Contained) yayın
dotnet publish src/TrueTick/TrueTick.csproj -c Release -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none `
  -p:DebugSymbols=false `
  -o dist/TrueTick_v1.0.0-beta_Portable
```

## Windows SmartScreen ve Bütünlük Doğrulaması (`SHA-256`)

Açık kaynaklı taşınabilir `.exe` dosyası ticari kod imzalama sertifikası ile imzalanmadığı için ilk çalıştırmada Windows Defender SmartScreen *"Windows kişisel bilgisayarınızı korudu"* uyarısı gösterebilir. Dosya bütünlüğünü aşağıdaki `SHA-256` özetiyle doğrulayabilir veya doğrudan kaynak koddan kendiniz derleyebilirsiniz:

```powershell
Get-FileHash .\TrueTick.exe -Algorithm SHA256
```

* **Sürüm:** `v1.0.0-beta` (`win-x64`, Self-Contained Single-File)
* **Dosya:** `TrueTick.exe`
* **SHA-256:** `EDD485F301AB25F9E88BE07F526D506A2BC83A00CCC50BD8B526FC71AE4F7D6D`

## Lisans

Bu proje [MIT Lisansı](LICENSE) altında lisanslanmıştır.
