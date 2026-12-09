namespace TrueTick.Services;

/// <summary>
/// Sıfır-NuGet merkezi Türkçe metin tablosu.
/// Tüm kabuk, sekme, kart, toast ve görünüm metinleri tek kaynaktan beslenir.
/// </summary>
public static class Strings
{
    // Uygulama & Üst Kabuk
    public const string AppTitle = "TrueTick";
    public const string TabOverview = "Özet";
    public const string TabOptimizations = "Optimizasyon";
    public const string TabGame = "Oyun";
    public const string TabMaintenance = "Bakım";
    public const string TabBackups = "Yedekler";

    public const string TabOverviewToolTip = "Özet (Ctrl+1)";
    public const string TabOptimizationsToolTip = "Optimizasyon (Ctrl+2)";
    public const string TabGameToolTip = "Oyun (Ctrl+3)";
    public const string TabMaintenanceToolTip = "Bakım (Ctrl+4)";
    public const string TabBackupsToolTip = "Yedekler & Geri Al (Ctrl+5)";

    public const string AdminBadge = "Yönetici";
    public const string AdminElevateButton = "Yönetici Aç";
    public const string AdminElevateToolTip = "Yönetici yetkisiyle yeniden başlat";
    public const string AdminElevationDeclined = "Yönetici izni onaylanmadı.";
    public const string MinimizeToolTip = "Küçült";
    public const string CloseToolTip = "Kapat";

    // Alt Durum Çubuğu & Toast & Modallar
    public const string StatusReady = "Hazır";
    public const string StatusShowProof = "Kanıtı Gör";
    public const string StatusLogToolTip = "İşlem Günlüğünü Aç/Kapat (Ctrl+L)";
    public const string StatusDriftDefault = "Sürüklenen ayar var";
    public const string StatusRepairDrift = "Onar";
    public const string BusyOperationToast = "Başka bir işlem sürüyor, lütfen bekleyin.";
    public const string ElevationHintSuffix = " Üst çubuktan 'Yönetici Aç' kullanın.";
    public const string PostActionRestartButton = "Şimdi Yeniden Başlat";
    public const string PostActionCloseToolTip = "Şeridi kapat";
    public const string LogModalTitle = "Canlı İşlem Günlüğü";
    public const string LogClearButton = "Temizle";
    public const string ProofModalDefaultTitle = "Uygulama Kanıtı (Öncesi → Sonrası)";
    public const string ModalCloseButton = "Kapat";
    public const string ModalCloseEscToolTip = "Kapat (ESC)";

    // Yeniden Başlatma Diyalogları
    public const string RestartConfirmTitle = "TrueTick — Yeniden Başlatma Onayı";
    public const string RestartConfirmBody = "Uygulanan sistem değişikliklerinin tam etkinleşmesi için bilgisayar 5 saniye içinde yeniden başlatılacak.\n\nAçık çalışmalarınızı kaydettiğinizden emin misiniz?";
    public const string RestartConfirmButton = "Yeniden Başlat (5 sn)";
    public const string RestartCancelButton = "İptal";
    public const string RestartStartedTitle = "TrueTick — Yeniden Başlatma Başlatıldı";
    public const string RestartStartedBody = "Bilgisayar 5 saniye içinde yeniden başlatılacak.\n\nVazgeçmek isterseniz aşağıdan hemen iptal edebilirsiniz.";
    public const string RestartAbortButton = "Yeniden Başlatmayı İptal Et";
    public const string RestartContinueButton = "Devam Et";
    public const string RestartAbortedToast = "Yeniden başlatma iptal edildi.";

    // Özet Sekmesi
    public const string OverviewTitle = "Sistem Özeti";
    public const string OverviewScanningHeadline = "Sistem taranıyor...";
    public const string OverviewCopyReport = "Raporu Kopyala";
    public const string OverviewCopyReportToolTip = "Teşhis raporunu Markdown olarak panoya kopyala (Ctrl+Shift+C)";
    public const string OverviewExportReport = "Dışa Aktar";
    public const string OverviewExportReportToolTip = "Teşhis raporunu .md dosyası olarak kaydet";
    public const string OverviewScanButton = "Sistemi Tara";
    public const string OverviewScanningButton = "Taranıyor...";
    public const string OverviewScanToolTip = "Donanım ve sistem durumunu tara (F5 / Ctrl+R)";
    public const string OverviewSmartFindingsTitle = "Akıllı Bulgular";
    public const string OverviewPriorityActionsTitle = "Öncelikli Eylemler";
    public const string OverviewNoFindings = "Kritik bulgu yok — sistem yapılandırması dengeli.";
    public const string OverviewReportCopiedToast = "Teşhis raporu panoya kopyalandı.";
    public const string OverviewReportCopiedLog = "Sistem teşhis raporu (Markdown) panoya kopyalandı.";

    // Farklı Hesap HKCU Kilidi
    public const string CrossAccountAdminBadge = "Farklı Yönetici";
    public const string CrossAccountHkcuLockReason = "Uygulama farklı bir yönetici hesabıyla yükseltildiği için kullanıcı profili (HKCU) ayarları güvenlik amacıyla kilitlendi.";
    public const string CrossAccountCardLockNote = "Farklı yönetici hesabı nedeniyle kullanıcı ayarları kilitli.";
    public const string CrossAccountBundleWarning = "Farklı yönetici hesabı etkin: kullanıcı ayarlarını yazan modüller güvenlik amacıyla atlandı.";
    public const string CrossAccountBackupBlocked = "Farklı yönetici hesabı etkinken kullanıcı profili (HKCU) yedekleri geri yüklenemez.";

    // Refleksif Brifing & Öncelikli Eylemler (AdvisorEngine)
    public const string BriefingHeadlineOptimal = "Sistemin dengeli ve oyuna hazır";
    public const string BriefingCrossAccountTitle = "Farklı yönetici hesabı algılandı";
    public const string BriefingCrossAccountDetail = "Kullanıcı profili ayarlarını değiştiren modüller, yanlış hesaba yazmamak için kilitlendi; yalnızca makine düzeyi ayarlar açık.";
    public const string BriefingDriftDetail = "Windows veya sürücü güncellemesi sonrası bazı kayıtlı ayarlar varsayılana dönmüş; tek tıkla yeniden hizalayabilirsin.";
    public const string BriefingImprovableDetail = "Bu bilgisayarın donanımına uygun, yedekli ve tek tıkla geri alınabilir temel ayarlar hazır.";
    public const string BriefingGoOptimizationsAction = "Optimizasyonlara Git";

    // Kart İçi Tek Satırlık Uyarı Notları (Caution — sıfır teknik kısaltma / kayıt yolu / uygulama adı)
    public const string CautionHybridGpuDesktop = "Masaüstü sistemde monitör harici karta bağlı olduğu için elle bırakıldı.";
    public const string CautionAudioSuiteDetected = "Ses efekti yazılımı tespit edildi; kişisel ses profiliniz etkilenebilir.";
    public const string CautionDualCcdX3d = "Çift çekirdek kümesi mimarisi nedeniyle otomatik paketten çıkarıldı.";
    public const string CautionLowVramOrIgpu = "Grafik belleği eşiği nedeniyle otomatik paketten çıkarıldı.";
    public const string CautionThreeTierCpu = "Üç katmanlı işlemci mimarisi nedeniyle elle onay gerektirir.";
    public const string CautionGlobalTimer = "Pil ömrünü ve boşta güç tüketimini hafifçe artırabilir.";
    public const string CautionNvidiaFrameView = "Sürücü performans katmanı kapalı kalır; yeniden başlatma gerekir.";
    public const string CautionNetRsc = "Yüksek indirme hızlarında işlemci kullanımı hafifçe artabilir.";
    public const string CautionWin11AiWidgets = "Görev çubuğu araçlar paneli ve yapay zeka özellikleri kapanır.";
    public const string CautionDwmMpo = "Yalnızca pencereli ekran takılması yaşıyorsanız uygulayın.";
    public const string CautionCoreParking = "Masaüstü güç tüketimi ve boşta sıcaklık artabilir.";
    public const string CautionFastStartup = "Açılış süresi birkaç saniye uzayabilir; yeniden başlatma gerekir.";
    public const string CautionTelemetryEdge = "Arka plan tarayıcı hızlandırma ve sistem telemetrisi kısıtlanır.";
    public const string CautionGenericManual = "Donanım veya kullanım tercihi nedeniyle uygulamadan önce ⓘ detayını inceleyin.";

    // "Sistemin için gerekmez (N)" Gerekçeleri (NotNeeded)
    public const string NotNeededHybridCpu = "Bu işlemci tek tip çekirdek mimarisine sahip olduğu için gerekmez.";
    public const string NotNeededHybridGpu = "Sistemde tek ekran kartı bulunduğu için gerekmez.";
    public const string NotNeededDiskType = "Sistem diski bu güç yönetimini gerektirmiyor.";
    public const string NotNeededNoEthernet = "Aktif kablolu ağ bağdaştırıcısı bulunmadığı için gerekmez.";
    public const string NotNeededNoAudioEndpoint = "Varsayılan ses çıkış aygıtı tespit edilmediği için gerekmez.";
    public const string NotNeededNoNvidiaService = "İlgili ekran kartı servisi sistemde kurulu değil.";
    public const string NotNeededLaptopBattery = "Dizüstü pil ömrü ve sıcaklık dengesi için uygulanmaz.";
    public const string NotNeededHardwareMismatch = "Bu bilgisayarın donanım yapısına uygun olmadığı için gerekmez.";

    // 15 Saniye Geri Sayımlı Tek Tık Hz Düzeltme
    public const string HzBackupTitle = "Ekran Yenileme Hızı";
    public const string HzConfirmDialogTitle = "TrueTick — Yenileme Hızı Onayı";
    public const string HzConfirmKeepButton = "Değişikliği Koru";
    public const string HzConfirmRevertButton = "Geri Al";
    public const string HzBatteryBlocked = "Cihaz pilde çalışırken yenileme hızı değişikliği uygulanmaz.";
    public const string HzDeviceNotFound = "Hedef ekran aygıtı bulunamadı.";
    public const string HzCurrentModeUnavailable = "Mevcut ekran modu okunamadı.";

    // Optimizasyon Sekmesi
    public const string TierRecommendedLabel = "Önerilen";
    public const string TierOptionalLabel = "İsteğe Bağlı";
    public const string TierRecommendedGuidance = "Kişisel deneyimi bozmayan güvenli temel; 'Önerilenleri Uygula' yalnızca bu cihaz için pakete dahil edilen ayarları uygular.";
    public const string TierOptionalGuidance = "Kullanım alışkanlığına bağlı ayarlar; uygulamadan önce ⓘ ile kişisel ayarlara etkisini inceleyin.";
    public const string ProfileButton = "Profil";
    public const string ProfileExportMenu = "Profil Dışa Aktar (.truetick.json)";
    public const string ProfileImportMenu = "Profil İçe Aktar (.truetick.json)";
    public const string ProfileExportEmptyToast = "Dışa aktarılacak modül bulunamadı.";
    public const string ApplyRecommendedButton = "Önerilenleri Uygula";
    public const string ApplyingButton = "Uygulanıyor...";
    public const string AppliedCheckButton = "Uygulandı ✓";
    public const string AllRecommendedActiveButton = "Tüm Öneriler Aktif";

    // Ortak Modül Kartı Metinleri
    public const string CardApply = "Uygula";
    public const string CardRun = "Çalıştır";
    public const string CardRevert = "Geri Al";
    public const string CardReverting = "Geri...";
    public const string CardActive = "✓ Aktif";
    public const string CardNotApplicable = "Gerekmez";
    public const string CardPackage = "Pakette";
    public const string CardManual = "Manuel";
    public const string CardDrifted = "• Sürüklendi";
    public const string CardInfoToolTip = "Ne değiştirir, kişisel ayarlara etkisi ve teknik detaylar";

    // Oyun Sekmesi (B4 — Oyuna Hazır mı?, Kurulu Oyunlar, Hibrit GPU Tercihi & Overlay Dedektörü)
    public const string GameTitle = "Oyun";
    public const string GameSubtitle = "Oyuna hazırlık kontrolü, kurulu oyun GPU tercihi ve ölçüm laboratuvarı bu sekmede yer alır.";
    public const string GameReadinessTitle = "Oyuna Hazır mı?";
    public const string GameReadinessDesc = "Şarj/güç, ekran yenileme hızı, oyun GPU tercihi, açık arayüz katmanları, bulut eşitleme, güncelleme ve tarama kontrolü.";
    public const string GameReadinessCheckButton = "Şimdi Kontrol Et";
    public const string GameReadinessCheckingButton = "Kontrol Ediliyor...";
    public const string GameReadinessIdleHint = "Kontrol yalnızca düğmeye bastığında (~200 ms, salt-okunur) çalışır; arka planda süreç izlemez.";
    public const string GameReadinessBadgeReady = "Oyuna Hazır";
    public const string GameReadinessBadgeAttention = "Dikkat Gerektiriyor";
    public const string GameLibraryTitle = "Kurulu Oyunlar";
    public const string GameLibraryHybridTitle = "Kurulu Oyunlar & GPU Tercihi";
    public const string GameLibraryDesc = "Steam, Epic, Riot, EA ve Battle.net yerel taraması (ağ erişimi yok).";
    public const string GameLibraryScanButton = "Oyunları Tara";
    public const string GameLibraryScanningButton = "Taranıyor...";
    public const string GameLibraryAddFolderButton = "Oyun Klasörü Ekle";
    public const string GameLibraryAddManualButton = "Dosyayı elle seç";
    public const string GameLibraryFolderPickerTitle = "Oyun klasörünü seç (ana dosya otomatik çözümlenir)";
    public const string GameLibraryFolderNoExeToast = "Seçilen klasörde uygun oyun dosyası bulunamadı. 'Dosyayı elle seç' ile doğrudan .exe gösterebilirsin.";
    public const string GameLibraryEmpty = "Kurulu oyun bulunamadı. 'Oyunları Tara', 'Oyun Klasörü Ekle' veya 'Dosyayı elle seç' ile oyun ekleyebilirsin.";
    public const string GameStoreManualLabel = "Elle";
    public const string GameExeMissingLabel = "Ana dosya bulunamadı";
    public const string GameExeConfirmPrompt = "Ana dosya doğru mu?";
    public const string GameExeConfirmYesButton = "Doğru";
    public const string GameExeChangeButton = "Değiştir (.exe)";
    public const string GameSelectForReadinessLabel = "Seçili";
    public const string GameSelectButton = "Seç";
    public const string GameRemoveManualButton = "Kaldır";
    public const string GameGpuBackupTitle = "Oyun GPU Tercihi";
    public const string GameGpuHybridOnlyNote = "GPU tercihi yalnızca çift GPU (hibrit) sistemlerde gösterilir ve uygulanır.";
    public const string GameGpuSingleGpuNote = "Tek ekran kartlı sistem — oyun bazlı GPU yönlendirmesi gerekmez.";
    public const string GameGpuAssignButton = "Yüksek Performans GPU";
    public const string GameGpuAssignedBadge = "✓ Yüksek Performans";
    public const string GameGpuDefaultBadge = "Varsayılan";
    public const string GameExeRequiredForGpu = "GPU tercihi atamak için oyunun ana .exe dosyası doğrulanmalıdır.";
    public const string GameLabTitle = "Oyun Laboratuvarı";
    public const string GameLabDesc = "Yalnızca TrueTick açıkken çalışan fare yoklama hızı testi, anlık zamanlayıcı çözünürlüğü ve yerel ağ geçidi gecikme ölçümü.";
    public const string GameSubTabReadiness = "Hazırlık & Oyunlar";
    public const string GameSubTabLab = "Oyun Laboratuvarı";
    public const string GameZeroBackgroundNote = "Tüm kontroller yalnızca TrueTick açıkken ve sıfır arka plan servisiyle çalışır; hiçbir üçüncü parti süreç sonlandırılmaz.";

    // Oyun Laboratuvarı (B6)
    public const string LabMouseTitle = "Fare Yoklama Hızı & Jitter (Raw Input)";
    public const string LabMouseDesc = "Yalnızca TrueTick penceresi aktifken 5 saniye boyunca ham fare rapor aralıklarını ölçer; arka plan kancası kurmaz.";
    public const string LabMouseStartButton = "5 sn Testi Başlat";
    public const string LabMouseIdleHint = "Testi başlattıktan sonra 5 saniye boyunca fareyi pencere üzerinde daire çizerek hareket ettir.";
    public const string LabTimerTitle = "Anlık Zamanlayıcı Çözünürlüğü";
    public const string LabTimerDesc = "Sistem zamanlayıcı çözünürlüğünü (mevcut / en ince / en kaba) değiştirmeden salt-okunur okur.";
    public const string LabTimerMeasureButton = "Şimdi Ölç";
    public const string LabTimerIdleHint = "Mevcut Windows zamanlayıcı çözünürlüğünü okumak için düğmeye bas.";
    public const string LabGatewayTitle = "Yerel Ağ Geçidi (Modem) Ping & Jitter";
    public const string LabGatewayDesc = "Dış sunuculara çıkmadan yalnızca yerel varsayılan ağ geçidine 10 paketle iç ağ kararlılığını ölçer.";
    public const string LabGatewayMeasureButton = "Modemi Ölç";
    public const string LabGatewayMeasuringButton = "Ölçülüyor...";
    public const string LabGatewayIdleHint = "Ev/yerel ağ gecikmesini ve paket dalgalanmasını (jitter) ölçmek için düğmeye bas.";
    public const string LabGatewayNotFound = "Aktif yerel varsayılan ağ geçidi (modem) adresi bulunamadı.";
    public const string LabGatewayNonLocalBlocked = "Yalnızca yerel özel ağ geçidi adresleri ölçülür; dış sunucu adresleri engellendi.";
    public const string LabGatewayNoResponse = "Yerel ağ geçidi ICMP yanıtı vermedi.";
    public const string LabFooterNote = "Ölçümler yalnızca bu pencere açıkken isteğinle çalışır; dış sunuculara ağ isteği yapılmaz ve hiçbir arka plan servisi bırakılmaz.";

    // Deterministik Öncesi/Sonrası Kanıt Ekranı (B6)
    public const string ProofDeterministicHeader = "Deterministik Sistem Kanıtı";
    public const string ProofAppliedChangesHeader = "Son Uygulanan Değişiklikler";
    public const string ProofNoAppliedChangesYet = "Bu oturumda henüz değişiklik uygulanmadı; yalnızca güncel deterministik sistem durumu gösteriliyor.";
    public const string ProofMetricReBar = "Resizable BAR (ReBAR)";
    public const string ProofMetricHpet = "HPET Zamanlayıcı";
    public const string ProofMetricTrim = "SSD TRIM";
    public const string ProofMetricTimer = "Zamanlayıcı Çözünürlüğü";
    public const string ProofMetricDisplayHz = "Birincil Ekran Hz";
    public const string ProofMetricPowerPlan = "Aktif Güç Planı";
    public const string ProofMetricBaseline = "Güvenli Temel";
    public const string ProofMetricSecurity = "Güvenlik Bayrakları";
    public const string ProofReBarUnknown = "Okunamadı / Bilinmiyor";
    public const string ProofHpetDefault = "Varsayılan (Zorlanmamış)";
    public const string ProofHpetForced = "Zorlanmış (Uyarı)";
    public const string ProofTrimEnabled = "Açık";
    public const string ProofTrimDisabled = "Kapalı (Uyarı)";
    public const string ProofUnavailable = "Okunamadı";
    public const string WidgetsPreservedByTaskbarDa = "Korunur (TaskbarDa ile kapalı)";

    // İlk Açılış / v1.1 -> v1.2 Karşılama Ekranı (B6 — 3 cümle, pazarlama dili yok)
    public const string WelcomeTitle = "TrueTick — Çalışma İlkeleri";
    public const string WelcomeSentence1 = "TrueTick arka planda servis veya süreç çalıştırmaz; yalnızca sen açtığında okur, uygular ve kapanır.";
    public const string WelcomeSentence2 = "Her sistem değişikliğinden önce atomik yedek alınır; mevcut sıkı ayarların gevşetilmez ve tek tıkla geri alınabilir.";
    public const string WelcomeSentence3 = "Anti-cheat veya çalışan üçüncü parti yazılımlara dokunmaz; yalnızca doğrulanmış Windows ve donanım yapılandırmasını yönetir.";
    public const string WelcomeContinueButton = "Anladım, Devam Et";

    // Bekleyen Yeniden Başlatma Kapanış Hatırlatma Kartı (B6)
    public const string PendingRebootCloseTitle = "TrueTick — Yeniden Başlatma Hatırlatması";
    public const string PendingRebootCloseBody = "Bu oturumda uygulanan bazı sistem ayarlarının tam etkinleşmesi için yeniden başlatma gerekiyor.\n\nŞimdi 5 saniye gecikmeli (iptal edilebilir) yeniden başlatma başlatabilir veya uygulamayı kapatıp daha sonra yeniden başlatabilirsin.";
    public const string PendingRebootCloseRestartButton = "Yeniden Başlat (5 sn)";
    public const string PendingRebootCloseExitButton = "Şimdilik Kapat";

    // Oyuna Hazır mı? 7 Kontrol Başlığı & Durumları
    public const string ReadinessCheckPowerTitle = "Şarj & Güç Durumu";
    public const string ReadinessCheckHzTitle = "Panel Yenileme Hızı";
    public const string ReadinessCheckGpuTitle = "Seçili Oyun GPU Tercihi";
    public const string ReadinessCheckOverlayTitle = "Katman Destekli Uygulamalar";
    public const string ReadinessCheckCloudTitle = "Bulut Senkronizasyonu";
    public const string ReadinessCheckUpdateTitle = "Windows Update";
    public const string ReadinessCheckDefenderTitle = "Windows Defender";

    public const string ReadinessPowerOnBattery = "Cihaz pilde çalışıyor; tam performans ve yenileme hızı için prize takmanız önerilir.";
    public const string ReadinessPowerEfficiencyLock = "Prizde verimlilik kilidi aktif; işlemci tepkisini kısıtlayabilir.";
    public const string ReadinessHzUnavailable = "Ekran yenileme hızı okunamadı.";
    public const string ReadinessGpuSingleOk = "Tek ekran kartlı sistem; doğrudan harici GPU kullanılıyor.";
    public const string ReadinessGpuNoGameSelected = "Kontrol için aşağıdaki listeden bir oyun seçebilirsin.";
    public const string ReadinessOverlayNone = "Katman destekli açık uygulama tespit edilmedi.";
    public const string ReadinessCloudNone = "Aktif bulut eşitleme uygulaması tespit edilmedi.";
    public const string ReadinessUpdateActive = "Arka planda Windows güncelleme işçisi etkin; rekabetçi maç öncesi bitmesi beklenebilir.";
    public const string ReadinessUpdateIdle = "Aktif Windows güncelleme kurulumu görünmüyor.";
    public const string ReadinessDefenderScanning = "Aktif Defender tarama işlemi sürüyor; tarama bitince disk/CPU yükü düşer.";
    public const string ReadinessDefenderIdle = "Aktif tam/hızlı tarama süreci görünmüyor.";

    // Bakım Sekmesi (B5 — Başlangıç Denetçisi, Sistem Sağlığı, Salt-Okunur MSI Mode & Bakım Araçları)
    public const string MaintenanceTitle = "Bakım";
    public const string MaintenanceSubtitle = "Başlangıç denetimi, 2 kademeli sistem sağlığı, salt-okunur MSI Mode teşhisi ve güvenli bakım araçları.";
    public const string MaintenanceSubTabStartup = "Başlangıç Denetçisi";
    public const string MaintenanceSubTabHealth = "Sistem Sağlığı";
    public const string MaintenanceSubTabMsi = "MSI Mode";
    public const string MaintenanceSubTabTools = "Bakım Araçları";
    public const string MaintenanceSectionTitle = "Bakım Modülleri";
    public const string MaintenanceEmpty = "Bakım modülü bulunamadı.";

    // Başlangıç Denetçisi (B5)
    public const string StartupBackupTitle = "Başlangıç Denetçisi";
    public const string StartupAppsHeader = "Başlangıç Uygulamaları";
    public const string StartupTasksHeader = "Zamanlanmış Görevler";
    public const string StartupTasksReadOnlyBadge = "Salt-Okunur";
    public const string StartupRefreshButton = "Yenile";
    public const string StartupScanningButton = "Taranıyor...";
    public const string StartupEmpty = "Başlangıç girdisi bulunamadı.";
    public const string StartupTasksEmpty = "Listelenecek üçüncü parti zamanlanmış görev bulunamadı.";
    public const string StartupCriticalBadge = "Kritik";
    public const string StartupStateEnabled = "Etkin";
    public const string StartupStateDisabled = "Devre Dışı";
    public const string StartupDisableButton = "Kapat";
    public const string StartupEnableButton = "Aç";
    public const string StartupSourceHkcuRun = "HKCU Run";
    public const string StartupSourceHklmRun = "HKLM Run";
    public const string StartupSourceHklmRun32 = "HKLM Run32";
    public const string StartupSourceUserFolder = "Kullanıcı Klasörü";
    public const string StartupSourceCommonFolder = "Ortak Klasör";
    public const string StartupFooterNote = "Kapatma/açma işlemleri StartupApproved bayrağı üzerinden atomik yedekle yapılır; ses/GPU sürücüleri, güvenlik ve OEM bileşenleri korunur.";

    // Sistem Sağlığı (B5 — DISM / SFC)
    public const string HealthTitle = "Sistem Sağlığı";
    public const string HealthSubtitle = "Önce salt-okunur kontrol yap; onarım yalnızca bozulma tespit edilirse ayrı onayla açılır.";
    public const string HealthQuickCheckTitle = "1. Hızlı Kontrol";
    public const string HealthQuickCheckDesc = "Bileşen deposu bütünlük bayrağını salt-okunur denetler (birkaç saniye sürer).";
    public const string HealthQuickCheckButton = "Hızlı Kontrol";
    public const string HealthDeepVerifyTitle = "2. Derin Doğrulama";
    public const string HealthDeepVerifyDesc = "Sistem dosyalarını salt-okunur tarar; canlı ilerleme gösterir ve istendiğinde iptal edilebilir.";
    public const string HealthDeepVerifyButton = "Derin Doğrulama";
    public const string HealthCancelVerifyButton = "Doğrulamayı İptal Et";
    public const string HealthRepairTitle = "3. Bozulma Onarımı";
    public const string HealthRepairDesc = "Önce geri yükleme noktası denenir, ardından bileşen deposu ve sistem dosyaları onarılır. Onarım başladıktan sonra yarıda kesilemez.";
    public const string HealthRepairButton = "Sistemi Onar";
    public const string HealthRepairLockedHint = "Yalnızca bozulma tespit edildiğinde etkinleşir.";
    public const string HealthAdminRequired = "Sistem sağlığı denetimi için Yönetici yetkisi gerekir.";
    public const string HealthQuickCheckRunning = "Hızlı bileşen deposu kontrolü çalışıyor...";
    public const string HealthQuickCheckHealthy = "Bileşen deposunda bozulma algılanmadı.";
    public const string HealthQuickCheckCorrupt = "Bileşen deposunda onarılabilir bozulma tespit edildi.";
    public const string HealthDeepVerifyConfirmTitle = "TrueTick — Derin Doğrulama Onayı";
    public const string HealthDeepVerifyConfirmBody = "Salt-okunur sistem dosyası doğrulaması başlatılacak. İşlem birkaç dakika sürebilir ve istediğiniz zaman iptal edebilirsiniz.\n\nDevam edilsin mi?";
    public const string HealthDeepVerifyConfirmButton = "Doğrulamayı Başlat";
    public const string HealthDeepVerifyHealthy = "Sistem dosyalarında bütünlük ihlali bulunmadı.";
    public const string HealthDeepVerifyCorrupt = "Sistem dosyalarında bütünlük bozulması tespit edildi — onarım açıldı.";
    public const string HealthDeepVerifyCancelled = "Salt-okunur doğrulama kullanıcı tarafından iptal edildi.";
    public const string HealthRepairConfirmTitle = "TrueTick — Sistem Onarım Onayı";
    public const string HealthRepairConfirmBody = "Onarım başlamadan önce Windows Sistem Geri Yükleme Noktası oluşturulması denenecek, ardından bileşen deposu ve sistem dosyaları onarılacak.\n\nGüvenlik nedeniyle onarım başladıktan sonra yarıda kesilemez (iptal kilitlidir). Başlatılsın mı?";
    public const string HealthRepairConfirmButton = "Onarımı Başlat";
    public const string HealthRepairRequiresCorruption = "Onarım yalnızca doğrulama sırasında bozulma tespit edilirse çalıştırılabilir.";
    public const string HealthRepairRestorePointLabel = "TrueTick Sistem Sağlığı Onarımı";
    public const string HealthRepairRestorePointStep = "Geri yükleme noktası oluşturulması deneniyor...";
    public const string HealthRepairCompleted = "Sistem dosyası ve bileşen deposu onarımı tamamlandı.";
    public const string HealthIdleStatus = "Henüz kontrol çalıştırılmadı. Önce Hızlı Kontrol ile başlayabilirsin.";
    public const string HealthCancelLockedNotice = "Onarım aşamasında sistem kararlılığı için iptal kilitlidir.";

    // Salt-Okunur MSI Mode Teşhisi (B5)
    public const string MsiTitle = "MSI Mode Teşhisi";
    public const string MsiReadOnlyBadge = "Yalnızca Salt-Okunur";
    public const string MsiSubtitle = "Ekran kartı, ağ, ses, depolama ve USB denetleyicilerinin kesme modu durumunu kayıt defterine dokunmadan gösterir.";
    public const string MsiRefreshButton = "Yenile";
    public const string MsiEmpty = "Uyumlu PCIe kesme kaydı bulunamadı.";
    public const string MsiStateEnabled = "MSI Etkin";
    public const string MsiStateLineBased = "Klasik (Line-Based)";
    public const string MsiStateUnknown = "Tanımsız";
    public const string MsiPriorityLow = "Düşük";
    public const string MsiPriorityNormal = "Normal";
    public const string MsiPriorityHigh = "Yüksek";
    public const string MsiPriorityDefault = "Varsayılan";

    // Yedekler Sekmesi
    public const string BackupsTitle = "Yedekler & Geri Al";
    public const string BackupsRestoreSelected = "Seçili Yedeği Geri Yükle";
    public const string BackupsRestoreAll = "Tümünü Eski Haline Döndür";
    public const string BackupsEmpty = "Kayıtlı yedek yok. Bir optimizasyon uygulandığında önceki sistem değerleri buraya otomatik kaydedilir.";
    public const string BackupsPreviewEmpty = "Yedek Önizlemesi (Kayıtlı yedek yok)";
    public const string BackupsPreviewSelect = "Yedek Önizlemesi (Listeden bir yedek seçin)";
    public const string BackupsSelectFirstToast = "Önce listeden bir yedek seçin.";
    public const string BackupsDefaultPathLabel = @"%LOCALAPPDATA%\TrueTick\Backups";

    // Biçimlendiriciler
    public static string StatusLogFormat(int count) => $"Günlük ({count})";
    public static string BaselineProgressFormat(int ready, int total) => $"Güvenli Temel: {ready} / {total} Hazır";
    public static string StatusSummaryFormat(int ready, int total) =>
        $"Güvenli Temel: {ready} / {total} hazır • Detay ve kişisel etki için ⓘ simgesine tıkla";
    public static string StatusDriftCountFormat(int count) => $"{count} ayar sürüklenmiş";
    public static string TierPillFormat(string label, int count) => $"{label} ({count})";
    public static string ApplyRecommendedCountFormat(int count) => $"Önerilenleri Uygula ({count})";
    public static string PostActionRebootFormat(int count) =>
        $"{count} ayar uygulandı • Tam etki için yeniden başlatma gerekiyor";
    public static string PostActionImmediateFormat(int count) =>
        $"{count} ayar uygulandı • Değişiklik hemen etkinleşti";
    public static string ProofModalTitleFormat(int count) =>
        $"Uygulama Kanıtı (Öncesi → Sonrası • {count} değişiklik)";
    public static string BackupsPreviewHeaderFormat(string title, int count) =>
        $"Yedek Önizlemesi: {title} ({count} kayıt)";
    public static string UnexpectedErrorToastFormat(string message) =>
        $"İşlem sırasında beklenmeyen hata: {message}";
    public static string RestartFailedToastFormat(string message) =>
        $"Yeniden başlatma başlatılamadı: {message}";

    public static string CrossAccountHkcuBlockedMessage(string moduleTitle) =>
        $"'{moduleTitle}' farklı yönetici hesabı nedeniyle kilitli. Kullanıcı profili ayarlarını değiştirmek için TrueTick'i kendi hesabınızla çalıştırın.";

    public static string BriefingHeadlineAttention(int shownCount, int totalCount) =>
        totalCount > shownCount
            ? $"Sistemin için öne çıkan {shownCount} öncelikli eylem (toplam {totalCount} bulgu)"
            : $"Sistemin için {shownCount} öncelikli eylem";

    public static string BriefingSummaryOptimal(string deviceType, int ready, int total) =>
        $"{deviceType} • Güvenli Temel {ready}/{total} hazır • Kritik darboğaz tespit edilmedi.";

    public static string BriefingSummaryAttention(string deviceType, bool isOnBattery, int ready, int total) =>
        isOnBattery
            ? $"{deviceType} (Pilde) • Güvenli Temel {ready}/{total} hazır • Öncelikli öneriler aşağıda listelendi."
            : $"{deviceType} • Güvenli Temel {ready}/{total} hazır • Öncelikli öneriler aşağıda listelendi.";

    public static string BriefingDisplayUnderclockTitle(string friendlyName) =>
        $"Ekran düşük yenileme hızında: {friendlyName}";

    public static string BriefingDisplayUnderclockDetail(int currentHz, int maxHz) =>
        $"Şu an {currentHz} Hz çalışıyor; ekran {maxHz} Hz destekliyor. Tek tıkla uygulanır, 15 sn içinde onaylamazsan otomatik geri döner.";

    public static string BriefingDisplayFixAction(int maxHz) => $"{maxHz} Hz Yap";

    public static string BriefingDriftTitle(int count) => $"{count} kayıtlı ayar varsayılana dönmüş";

    public static string BriefingImprovableTitle(int count) => $"{count} önerilen optimizasyon uygulanabilir";

    public static string NotNeededSectionHeaderFormat(int count) => $"Sistemin için gerekmez ({count})";

    public static string OverviewScanMetaFormat(DateTime scannedAt, long elapsedMs) =>
        $"Son tarama: {scannedAt:HH:mm:ss} ({elapsedMs} ms)";

    public static string HzConfirmDialogBodyFormat(string friendlyName, int prevHz, int targetHz) =>
        $"{friendlyName} yenileme hızı {prevHz} Hz → {targetHz} Hz olarak değiştirildi.\n\nGörüntü net ve kararlı görünüyorsa bu değişikliği koruyun.";

    public static string HzConfirmCountdownFormat(int remainingSeconds) =>
        $"{remainingSeconds} saniye içinde onaylamazsanız eski yenileme hızına otomatik dönülecek.";

    public static string HzAlreadyMaxFormat(int currentHz) =>
        $"Ekran zaten mevcut çözünürlükteki en yüksek yenileme hızında ({currentHz} Hz).";

    public static string HzTestFailedFormat(int targetHz) =>
        $"Görüntü sürücüsü {targetHz} Hz modunu test aşamasında reddetti; değişiklik yapılmadı.";

    public static string HzApplyFailedFormat(int targetHz) =>
        $"Ekran {targetHz} Hz moduna geçirilemedi; mevcut ayar korundu.";

    public static string HzPersistFailedRevertedFormat(int previousHz) =>
        $"Kalıcı kayıt başarısız oldu; ekran {previousHz} Hz moduna geri döndürüldü.";

    public static string HzConfirmedFormat(int prevHz, int targetHz) =>
        $"Yenileme hızı {prevHz} Hz → {targetHz} Hz olarak kalıcı uygulandı ve yedeklendi.";

    public static string HzTimedOutRevertedFormat(int previousHz) =>
        $"15 saniye içinde onay verilmedi; ekran otomatik olarak {previousHz} Hz moduna döndürüldü.";

    public static string HzCancelledRevertedFormat(int previousHz) =>
        $"İşlem iptal edildi; ekran {previousHz} Hz moduna geri döndürüldü.";

    public static string ReadinessPowerOkFormat(string schemeName) =>
        $"Prizde • Güç planı: {schemeName}";

    public static string ReadinessHzOkFormat(int currentHz) =>
        $"Panel en yüksek hızında çalışıyor ({currentHz} Hz).";

    public static string ReadinessHzUnderclockedFormat(int currentHz, int maxHz) =>
        $"Ekran şu an {currentHz} Hz; {maxHz} Hz destekliyor (15 sn onaylı düzeltme hazır).";

    public static string ReadinessHzBatteryFormat(int currentHz, int maxHz) =>
        $"Pilde {currentHz} Hz (maks. {maxHz} Hz) — pilde otomatik Hz değişikliği gösterilmez.";

    public static string ReadinessGpuAssignedFormat(string gameTitle) =>
        $"{gameTitle} için Yüksek Performans GPU tercihi etkin.";

    public static string ReadinessGpuNotAssignedFormat(string gameTitle) =>
        $"{gameTitle} için henüz Yüksek Performans GPU tercihi atanmamış.";

    public static string ReadinessGpuExeMissingFormat(string gameTitle) =>
        $"{gameTitle} için ana .exe dosyası henüz doğrulanmadı.";

    public static string ReadinessOverlayDetectedFormat(int count, string names) =>
        $"{count} katman destekli açık uygulama: {names} (katman özelliği açık olmayabilir).";

    public static string ReadinessCloudActiveFormat(string names) =>
        $"Çalışıyor: {names} (maç sırasında duraklatılabilir).";

    public static string ReadinessSummaryFormat(int okCount, int totalCount, long elapsedMs) =>
        $"{okCount}/{totalCount} kriter uygun • {elapsedMs} ms (salt-okunur)";

    public static string GameLibraryCountFormat(int count) =>
        count == 0 ? "Kurulu oyun yok" : $"{count} oyun bulundu";

    public static string GameGpuAlreadyHighPerfFormat(string gameTitle) =>
        $"{gameTitle} zaten Yüksek Performans GPU olarak ayarlı.";

    public static string GameGpuAppliedFormat(string gameTitle) =>
        $"{gameTitle} Yüksek Performans GPU olarak ayarlandı ve yedeklendi.";

    public static string GameGpuRevertedFormat(string gameTitle) =>
        $"{gameTitle} GPU tercihi Windows varsayılanına döndürüldü.";

    public static string GameManualAddedFormat(string gameTitle) =>
        $"{gameTitle} oyun listesine eklendi.";

    public static string GameExeConfirmedFormat(string gameTitle, string exeName) =>
        $"{gameTitle} ana dosyası doğrulandı: {exeName}";

    // B5 Biçimlendiriciler
    public static string StartupCriticalProtectedMessage(string name, string reason) =>
        $"'{name}' kritik sistem/sürücü bileşeni ({reason}) olduğu için korunur ve kapatılamaz.";

    public static string StartupAdminRequiredMessage(string name) =>
        $"'{name}' makine düzeyi başlangıç girdisini değiştirmek için Yönetici yetkisi gerekir.";

    public static string StartupToggleSuccessFormat(string name, string stateText) =>
        $"{name} başlangıç durumu güncellendi ve yedeklendi: {stateText}.";

    public static string StartupSummaryCountFormat(int enabledCount, int totalCount) =>
        $"{enabledCount} etkin / {totalCount} toplam";

    public static string HealthDeepVerifyRunningFormat(int percent) =>
        $"Salt-okunur sistem dosyası doğrulaması sürüyor... %{percent}";

    public static string HealthRepairDismStepFormat(int percent) =>
        $"Adım 1/2 — Bileşen deposu onarılıyor (iptal kilitli)... %{percent}";

    public static string HealthRepairSfcStepFormat(int percent) =>
        $"Adım 2/2 — Sistem dosyaları onarılıyor (iptal kilitli)... %{percent}";

    public static string HealthCommandFailedFormat(int exitCode) =>
        $"Kontrol komutu hata koduyla sonlandı (kod={exitCode}).";

    public static string HealthRepairPartialOrFailedFormat(int dismCode, int sfcCode) =>
        $"Onarım tamamlandı ancak uyarı/hata kodu döndü (DISM={dismCode}, SFC={sfcCode}).";

    public static string MsiSummaryCountFormat(int msiEnabledCount, int totalCount) =>
        $"{msiEnabledCount}/{totalCount} aygıtta MSI etkin";

    // B6 Biçimlendiriciler
    public static string LabMouseCountdownFormat(int remainingSeconds) =>
        $"Ölçülüyor... ({remainingSeconds} sn) — Fareyi hareket ettir";

    public static string LabMouseResultFormat(double measuredHz, int stdHz, double avgMs, double jitterMs, int samples) =>
        $"~{measuredHz:0.#} Hz (≈ {stdHz} Hz) • Ortalama: {avgMs:0.###} ms • Jitter: ±{jitterMs:0.###} ms • {samples} örnek";

    public static string LabMouseInsufficientSamples =>
        "Yeterli fare hareketi yakalanamadı; test sırasında fareyi pencere içinde hareket ettir.";

    public static string LabTimerResultFormat(double currentMs, double maxMs, double minMs) =>
        $"Güncel: {currentMs:0.###} ms • En İnce: {maxMs:0.###} ms • En Kaba: {minMs:0.###} ms";

    public static string LabGatewayResultFormat(string ip, double avgMs, double minMs, double maxMs, double jitterMs, double lossPct) =>
        $"Modem ({ip}) • Ort: {avgMs:0.##} ms (Min {minMs:0.##} / Maks {maxMs:0.##}) • Jitter: ±{jitterMs:0.##} ms • Kayıp: %{lossPct:0.#}";

    public static string ProofReBarEnabledFormat(string barSizeText) =>
        $"Açık ({barSizeText} BAR)";

    public static string ProofReBarDisabledFormat(long barMb) =>
        $"Kapalı ({barMb} MB BAR)";

    /// <summary>
    /// Birim testlerinin doğrulayacağı temel metin anahtarları sözlüğü.
    /// </summary>
    public static IReadOnlyDictionary<string, string> GetCoreEntries() => new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [nameof(AppTitle)] = AppTitle,
        [nameof(TabOverview)] = TabOverview,
        [nameof(TabOptimizations)] = TabOptimizations,
        [nameof(TabGame)] = TabGame,
        [nameof(TabMaintenance)] = TabMaintenance,
        [nameof(TabBackups)] = TabBackups,
        [nameof(AdminBadge)] = AdminBadge,
        [nameof(AdminElevateButton)] = AdminElevateButton,
        [nameof(StatusReady)] = StatusReady,
        [nameof(BusyOperationToast)] = BusyOperationToast,
        [nameof(OverviewTitle)] = OverviewTitle,
        [nameof(OverviewScanButton)] = OverviewScanButton,
        [nameof(TierRecommendedLabel)] = TierRecommendedLabel,
        [nameof(TierOptionalLabel)] = TierOptionalLabel,
        [nameof(ApplyRecommendedButton)] = ApplyRecommendedButton,
        [nameof(GameTitle)] = GameTitle,
        [nameof(GameSubtitle)] = GameSubtitle,
        [nameof(GameReadinessTitle)] = GameReadinessTitle,
        [nameof(GameLibraryTitle)] = GameLibraryTitle,
        [nameof(GameLabTitle)] = GameLabTitle,
        [nameof(MaintenanceTitle)] = MaintenanceTitle,
        [nameof(MaintenanceSubtitle)] = MaintenanceSubtitle,
        [nameof(BackupsTitle)] = BackupsTitle,
        [nameof(BackupsRestoreSelected)] = BackupsRestoreSelected,
        [nameof(BackupsRestoreAll)] = BackupsRestoreAll
    };
}
