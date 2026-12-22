using System.Globalization;
using System.Reflection;

namespace TrueTick.Services;

/// <summary>
/// Sıfır-NuGet merkezi çift dilli (TR / EN) metin tablosu.
/// Tüm kabuk, sekme, kart, modal, laboratuvar, kanıt, karşılama ve rapor metinleri tek kaynaktan beslenir.
/// </summary>
public static class Strings
{
    private static readonly CultureInfo TrCulture = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly Lazy<Dictionary<string, PropertyInfo>> StringPropertyMap = new(() =>
        typeof(Strings)
            .GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(p => p.PropertyType == typeof(string) && p.GetIndexParameters().Length == 0)
            .ToDictionary(p => p.Name, p => p, StringComparer.Ordinal));

    private static string T(string tr, string en) => LocalizationService.IsEnglish ? en : tr;

    internal static CultureInfo ActiveNumberCulture =>
        LocalizationService.IsEnglish ? CultureInfo.InvariantCulture : TrCulture;

    internal static string FormatDecimal(double value, string format) =>
        value.ToString(format, ActiveNumberCulture);

    internal static string Plural(int count, string singular, string plural) =>
        count == 1 ? singular : plural;

    public static string GetByKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return string.Empty;

        if (StringPropertyMap.Value.TryGetValue(key, out var prop))
            return prop.GetValue(null) as string ?? string.Empty;

        return key;
    }

    public static IReadOnlyList<string> GetAllPropertyKeys() =>
        StringPropertyMap.Value.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();

    // Uygulama & Üst Kabuk
    public static string AppTitle => "TrueTick";
    public static string TabOverview => T("Özet", "Overview");
    public static string TabOptimizations => T("Optimizasyon", "Optimizations");
    public static string TabDiagnostics => T("Tanılama", "Diagnostics");
    public static string TabGame => TabDiagnostics;
    public static string TabMaintenance => T("Bakım", "Maintenance");
    public static string TabBackups => T("Yedekler", "Backups");

    public static string TabOverviewToolTip => T("Özet (Ctrl+1)", "Overview (Ctrl+1)");
    public static string TabOptimizationsToolTip => T("Optimizasyon (Ctrl+2)", "Optimizations (Ctrl+2)");
    public static string TabDiagnosticsToolTip => T("Tanılama (Ctrl+3)", "Diagnostics (Ctrl+3)");
    public static string TabGameToolTip => TabDiagnosticsToolTip;
    public static string TabMaintenanceToolTip => T("Bakım (Ctrl+4)", "Maintenance (Ctrl+4)");
    public static string TabBackupsToolTip => T("Yedekler ve Geri Al (Ctrl+5)", "Backups & Restore (Ctrl+5)");

    // Sol Rail Grup Başlıkları ve Alt Bilgi
    public static string RailGroupPerformance => T("PERFORMANS", "PERFORMANCE");
    public static string RailGroupSystem => T("SİSTEM", "SYSTEM");
    public static string RailGroupReports => T("RAPORLAR", "REPORTS");
    public static string RailSnapshotButton => T("Teknik Özet", "System Snapshot");
    public static string RailLogButtonFormat(int count) => T($"Günlük ({count})", $"Log ({count})");
    public static string RailBackupFolderButton => T("Yedek Klasörü", "Backup Folder");
    public static string RailBackupFolderToolTip => T("Yedeklerin saklandığı klasörü Dosya Gezgini'nde aç", "Open the backups folder in File Explorer");
    public static string LogBackupFolderOpenedFormat(string sanitizedPath) => T($"Yedek klasörü açıldı: {sanitizedPath}", $"Opened backups folder: {sanitizedPath}");
    public static string BackupFolderOpenFailedToastFormat(string error) => T($"Yedek klasörü açılamadı: {error}", $"Could not open backups folder: {error}");
    public static string RailPortableFooterFormat(string shortVersion) => $"{shortVersion} · Portable";
    public static string RailPendingRebootShort => T("Yeniden başlatma", "Reboot pending");
    public static string MaximizeToolTip => T("Ekranı Kapla", "Maximize");
    public static string RestoreDownToolTip => T("Önceki Boyut", "Restore Down");

    public static string LanguageToggleToolTip => T("Arayüz dilini değiştir (TR / EN)", "Switch interface language (TR / EN)");
    public static string AdminBadge => T("Yönetici", "Admin");
    public static string AdminElevateButton => T("Yönetici Aç", "Run as Admin");
    public static string AdminElevateToolTip => T("Yönetici yetkisiyle yeniden başlat", "Restart with administrator privileges");
    public static string AdminElevationDeclined => T("Yönetici izni onaylanmadı.", "Administrator elevation was cancelled.");
    public static string MinimizeToolTip => T("Küçült", "Minimize");
    public static string CloseToolTip => T("Kapat", "Close");

    // 4 Durum Sözlüğü
    public static string StateActiveLabel => T(StateLabels.Aktif, "Active");
    public static string StateImprovableLabel => T(StateLabels.Uygulanabilir, "Available");
    public static string StateNotNeededLabel => T(StateLabels.Gerekmez, "Not Needed");
    public static string StateManualLabel => T(StateLabels.Manuel, "Manual");

    // Alt Durum Çubuğu & Toast & Modallar
    public static string StatusReady => T("Hazır", "Ready");
    public static string StatusShowProof => T("Değişiklik Özeti", "Change Summary");
    public static string StatusLogToolTip => T("İşlem Günlüğünü Aç/Kapat (Ctrl+L)", "Toggle Activity Log (Ctrl+L)");
    public static string StatusDriftDefault => T("Değişmiş ayar var", "Settings changed");
    public static string StatusRepairDrift => T("Onar", "Repair");
    public static string BusyOperationToast => T("Başka bir işlem sürüyor, lütfen bekleyin.", "Another operation is in progress, please wait.");
    public static string ElevationHintSuffix => T(" Üst çubuktan 'Yönetici Aç' kullanın.", " Use 'Run as Admin' in the top bar.");
    public static string PostActionRestartButton => T("Şimdi Yeniden Başlat", "Restart Now");
    public static string PostActionCloseToolTip => T("Şeridi kapat", "Dismiss bar");
    public static string LogModalTitle => T("Canlı İşlem Günlüğü", "Live Activity Log");
    public static string LogClearButton => T("Temizle", "Clear");
    public static string ProofModalDefaultTitle => T("Değişiklik Özeti (Öncesi → Sonrası)", "Change Summary (Before → After)");
    public static string ModalCloseButton => T("Kapat", "Close");
    public static string ModalCloseEscToolTip => T("Kapat (ESC)", "Close (ESC)");
    public static string DialogConfirmDefault => T("Onayla", "Confirm");
    public static string DialogCancelDefault => T("İptal", "Cancel");
    public static string DialogOkDefault => T("Tamam", "OK");

    // ⓘ Detay Modalı Bölüm Başlıkları
    public static string DetailSectionWhatItDoes => T("1. Ne değiştirir?", "1. What does it change?");
    public static string DetailSectionPersonalImpact => T("2. Kişisel ayarlara etkisi / Neden burada?", "2. Personal impact / Why is it here?");
    public static string DetailSectionTechnical => T("3. Teknik Detaylar", "3. Technical Details");
    public static string DetailSectionDetectedTargets => T("Tespit Edilen Hedefler", "Detected Targets");
    public static string DetailMetaAdminRequired => T("Yönetici gerekir", "Admin required");
    public static string DetailMetaStandardUser => T("Standart kullanıcı", "Standard user");
    public static string DetailTierRecPackage => T("Önerilen (Pakette)", "Recommended (In Package)");
    public static string DetailTierRecManual => T("Önerilen (Manuel)", "Recommended (Manual)");
    public static string DetailTierOptional => T("İsteğe Bağlı", "Optional");
    public static string DetailTierMaintenance => T("Bakım", "Maintenance");

    // Yeniden Başlatma Diyalogları
    public static string RestartConfirmTitle => T("TrueTick — Yeniden Başlatma Onayı", "TrueTick — Restart Confirmation");
    public static string RestartConfirmBody => T(
        "Uygulanan sistem değişikliklerinin tam etkinleşmesi için bilgisayar 5 saniye içinde yeniden başlatılacak.\n\nAçık çalışmalarınızı kaydettiğinizden emin misiniz?",
        "Your PC will restart in 5 seconds so the applied system changes take full effect.\n\nHave you saved your open work?");
    public static string RestartConfirmButton => T("Yeniden Başlat (5 sn)", "Restart (5s)");
    public static string RestartCancelButton => T("İptal", "Cancel");
    public static string RestartStartedTitle => T("TrueTick — Yeniden Başlatma Başlatıldı", "TrueTick — Restart Initiated");
    public static string RestartStartedBody => T(
        "Bilgisayar 5 saniye içinde yeniden başlatılacak.\n\nVazgeçmek isterseniz aşağıdan hemen iptal edebilirsiniz.",
        "Your PC will restart in 5 seconds.\n\nYou can cancel immediately below if you changed your mind.");
    public static string RestartAbortButton => T("Yeniden Başlatmayı İptal Et", "Abort Restart");
    public static string RestartContinueButton => T("Devam Et", "Continue");
    public static string RestartAbortedToast => T("Yeniden başlatma iptal edildi.", "Restart aborted.");

    // UAC Yönetici Yükseltme Onay Diyaloğu (K-2)
    public static string UacRestartDialogTitle => T("Yönetici Yetkisi Gerekli", "Administrator Privileges Required");
    public static string UacRestartDialogBodyFormat(string actionName) => T(
        $"'{actionName}' işlemi makine düzeyinde Windows ayarlarını değiştirdiği için Yönetici yetkisi gerektirir.\n\nTrueTick'i şimdi Yönetici olarak yeniden başlatmak ister misiniz? (UAC onayı açılır)",
        $"'{actionName}' modifies machine-level Windows settings and requires Administrator privileges.\n\nRestart TrueTick as Administrator now? (Opens Windows UAC prompt)");
    public static string UacRestartConfirmButton => T("Yönetici Olarak Yeniden Başlat", "Restart as Administrator");
    public static string UacRestartCancelButton => T("Vazgeç", "Cancel");
    public static string UacRestartCancelledToast => T("Yönetici yükseltmesi iptal edildi.", "Administrator elevation was cancelled.");

    // Özet Sekmesi
    public static string OverviewTitle => T("Sistem Özeti", "System Overview");
    public static string OverviewScanningHeadline => T("Sistem taranıyor...", "Scanning system...");
    public static string OverviewCopyReport => T("Raporu Kopyala", "Copy Report");
    public static string OverviewCopyReportToolTip => T("Teşhis raporunu Markdown olarak panoya kopyala (Ctrl+Shift+C)", "Copy diagnostic report as Markdown (Ctrl+Shift+C)");
    public static string OverviewExportReport => T("Dışa Aktar", "Export");
    public static string OverviewExportReportToolTip => T("Teşhis raporunu .md veya .txt dosyası olarak kaydet", "Save diagnostic report as a .md or .txt file");
    public static string OverviewScanButton => T("Sistemi Tara", "Scan System");
    public static string OverviewScanningButton => T("Taranıyor...", "Scanning...");
    public static string OverviewScanToolTip => T("Donanım ve sistem durumunu tara (F5 / Ctrl+R)", "Scan hardware and system status (F5 / Ctrl+R)");
    public static string OverviewSmartFindingsTitle => T("Akıllı Bulgular", "Smart Findings");
    public static string OverviewPriorityActionsTitle => T("Öncelikli Eylemler", "Priority Actions");
    public static string OverviewNoFindings => T("Kritik bulgu yok — sistem yapılandırması dengeli.", "No critical findings — system configuration is balanced.");
    public static string OverviewReportCopiedToast => T(
        "Teşhis raporu panoya kopyalandı (kullanıcı/PC adı, SID ve yerel IP maskelendi).",
        "Diagnostic report copied to clipboard (username, PC name, SID, and local IPs masked).");
    public static string OverviewReportCopiedLog => T("Sistem teşhis raporu (Markdown) panoya kopyalandı.", "System diagnostic report (Markdown) copied to clipboard.");

    // Özet Donanım Kartı Başlıkları
    public static string OverviewCardCpu => T("İşlemci", "Processor");
    public static string OverviewCardGpu => T("Ekran Kartı", "Graphics");
    public static string OverviewCardRam => T("Bellek (RAM)", "Memory (RAM)");
    public static string OverviewCardStorage => T("Depolama (C:)", "Storage (C:)");
    public static string OverviewCardSystemPower => T("Sistem ve Güç", "System & Power");
    public static string OverviewCardNetDisplayStartup => T("Ağ, Ekran ve Başlangıç", "Network, Display & Startup");
    public static string OverviewGpuUnavailable => T("Grafik bağdaştırıcısı okunamadı", "Graphics adapter unavailable");
    public static string OverviewNoNetwork => T("Ağ bağlantısı yok", "No network connection");
    public static string OverviewNoDisplay => T("Ekran okunamadı", "Display unavailable");

    // Farklı Hesap HKCU Kilidi
    public static string CrossAccountAdminBadge => T("Farklı Yönetici", "Different Admin");
    public static string CrossAccountHkcuLockReason => T(
        "Uygulama farklı bir yönetici hesabıyla yükseltildiği için kullanıcı profili (HKCU) ayarları güvenlik amacıyla kilitlendi.",
        "User profile (HKCU) settings are locked for safety because TrueTick was elevated under a different administrator account.");
    public static string CrossAccountCardLockNote => T(
        "Farklı yönetici hesabı nedeniyle kullanıcı ayarları kilitli.",
        "User profile settings locked due to cross-account elevation.");
    public static string CrossAccountBundleWarning => T(
        "Farklı yönetici hesabı etkin: kullanıcı ayarlarını yazan modüller güvenlik amacıyla atlandı.",
        "Cross-account elevation active: user-profile modules were skipped for safety.");
    public static string CrossAccountBackupBlocked => T(
        "Farklı yönetici hesabı etkinken kullanıcı profili (HKCU / profil dosyası) yedekleri geri yüklenemez.",
        "User profile (HKCU / profile file) backups cannot be restored under cross-account elevation.");

    // Öncelikli Adımlar & Özet (AdvisorEngine)
    public static string BriefingHeadlineOptimal => T("Sistem dengeli ve oyuna hazır", "Your system is balanced and game-ready");
    public static string BriefingCrossAccountTitle => T("Farklı yönetici hesabı algılandı", "Different administrator account detected");
    public static string BriefingCrossAccountDetail => T(
        "Kullanıcı profili ayarlarını değiştiren modüller, yanlış hesaba yazmamak için kilitlendi; yalnızca makine düzeyi ayarlar açık.",
        "Modules that modify user-profile settings are locked to avoid writing to the wrong account; machine-level settings remain available.");
    public static string BriefingDriftDetail => T(
        "Windows veya sürücü güncellemesi sonrası bazı kayıtlı ayarlar varsayılana dönmüş; tek tıkla yeniden uygulanabilir.",
        "Some backed-up settings reverted after a Windows or driver update; reapply them in one click.");
    public static string BriefingImprovableDetail => T(
        "Bu bilgisayarın donanımına uygun, yedekli ve tek tıkla geri alınabilir temel ayarlar hazır.",
        "Hardware-matched, backed-up baseline optimizations are ready to apply with one-click undo.");
    public static string BriefingGoOptimizationsAction => T("Optimizasyonlara Git", "Go to Optimizations");

    // Kart İçi Tek Satırlık Uyarı Notları
    public static string CautionHybridGpuDesktop => T(
        "Masaüstü sistemde monitör harici karta bağlı olduğu için elle bırakıldı.",
        "Left manual on desktops where the monitor connects directly to the discrete GPU.");
    public static string CautionHybridGpuLaptopDgpuPrimary => T(
        "Birincil ekran harici GPU'ya bağlı (MUX/harici monitör); elle onay gerektirir.",
        "Primary display is driven by the discrete GPU (MUX/external monitor); left manual.");
    public static string CautionHybridGpuSpotifyRunning => T(
        "Spotify şu an çalışıyor; donanım hızlandırma onarımı için Spotify kapalıyken uygulayın.",
        "Spotify is currently running; close Spotify first to repair hardware acceleration.");
    public static string CautionAudioSuiteDetected => T(
        "Ses efekti yazılımı tespit edildi; kişisel ses profiliniz etkilenebilir.",
        "Audio effects software detected; your custom audio profile may be affected.");
    public static string CautionAudioLaptopInternalSpeaker => T(
        "Laptop dahili hoparlörü algılandı; OEM akıllı amfi/EQ etkilenebileceği için elle bırakıldı.",
        "Laptop internal speakers detected; left manual to preserve OEM SmartAmp/EQ tuning.");
    public static string CautionDualCcdX3d => T(
        "Çift çekirdek kümesi mimarisi nedeniyle otomatik paketten çıkarıldı.",
        "Excluded from auto-package on dual-CCD architecture.");
    public static string CautionLowVramOrIgpu => T(
        "Grafik belleği eşiği nedeniyle otomatik paketten çıkarıldı.",
        "Excluded from auto-package due to video memory threshold.");
    public static string CautionHagsUserDisabled => T(
        "Donanım GPU planlaması kullanıcı tarafından kapatılmış; tercihinizi korumak için elle bırakıldı.",
        "Hardware GPU scheduling was explicitly disabled; left manual to respect your preference.");
    public static string CautionThreeTierCpu => T(
        "Üç katmanlı işlemci mimarisi nedeniyle elle onay gerektirir.",
        "Requires manual confirmation on three-tier CPU architecture.");
    public static string CautionHybridCpuEfficiencyLock => T(
        "Prizde güç verimliliği kipi etkin; uygulama sırasında Dengeli kipine geçirilir.",
        "Efficiency power mode is locked on AC; switches to Balanced when applied.");
    public static string HybridCpuConflictOverlayLockedOnBattery => T(
        "Prizde 'En İyi Güç Verimliliği' katmanı algılandı (pil katmanını korumak için pilde değiştirilmez); tam P-Core tepkisi için prizdeyken Windows Ayarlar > Sistem > Güç > Güç modu üzerinden 'Dengeli' seçin.",
        "AC power mode is set to 'Best Power Efficiency' (not modified on battery to preserve battery mode); select 'Balanced' in Settings > System > Power > Power mode while plugged in.");
    public static string HybridCpuConflictOverlayStillLocked => T(
        "Prizde 'En İyi Güç Verimliliği' katmanı hâlâ etkin; tam P-Core tepkisi için cihaz prizdeyken Windows Ayarlar > Sistem > Güç > Güç modu üzerinden 'Dengeli' seçin.",
        "AC power mode is still set to 'Best Power Efficiency'; select 'Balanced' in Settings > System > Power > Power mode while plugged in.");
    public static string HybridCpuOverlayBatteryNote => T(
        "Hibrit CPU EPP ve P-Core gecikme ipuçları uygulandı (pil modunu bozmamak için güç katmanı pilde değiştirilmedi; prizde Windows Ayarlar > Sistem > Güç > Güç modu üzerinden 'Dengeli' seçebilirsiniz).",
        "Hybrid CPU EPP and P-Core latency hints applied (power overlay skipped on battery to preserve DC settings; select 'Balanced' in Settings > System > Power > Power mode while plugged in).");
    public static string HybridCpuOverlayStillLockedNote => T(
        "Hibrit CPU EPP ve P-Core gecikme ipuçları uygulandı; güç katmanı sistem tarafından kilitli kaldığı için prizde Ayarlar > Sistem > Güç > Güç modu üzerinden 'Dengeli' seçin.",
        "Hybrid CPU EPP and P-Core latency hints applied; power overlay remained locked — select 'Balanced' in Settings > System > Power > Power mode while plugged in.");
    public static string CautionHybridCpuBestPerfOverlay => T(
        "En İyi Performans güç katmanı etkin; Windows kendi katman EPP profilini önceliklendirebilir.",
        "Best Performance power overlay is active; Windows may override power-plan EPP values.");
    public static string CautionHybridCpuOemSuite => T(
        "OEM kontrol yazılımı profil değişimleri güç planı EPP değerlerini sıfırlayabilir.",
        "OEM control suite profile switches may reset Windows power-plan EPP values.");
    public static string CautionGlobalTimer => T(
        "Pil ömrünü ve boşta güç tüketimini hafifçe artırabilir.",
        "May slightly increase idle power draw and reduce battery life.");
    public static string CautionNvidiaFrameView => T(
        "Sürücü performans katmanı kapalı kalır; yeniden başlatma gerekir.",
        "Driver performance overlay stays off; reboot required.");
    public static string CautionNetRsc => T(
        "Yüksek indirme hızlarında işlemci kullanımı hafifçe artabilir.",
        "May slightly increase CPU usage during high-speed downloads.");
    public static string CautionWin11AiWidgets => T(
        "Görev çubuğu araçlar paneli ve yapay zeka özellikleri kapanır.",
        "Disables taskbar Widgets panel and Windows AI features.");
    public static string CautionDwmMpo => T(
        "Yalnızca pencereli ekran takılması yaşıyorsanız uygulayın.",
        "Apply only if you experience windowed stuttering or flicker.");
    public static string CautionCoreParking => T(
        "Masaüstü güç tüketimi ve boşta sıcaklık artabilir.",
        "Increases idle power draw and temperatures; intended for desktops.");
    public static string CautionFastStartup => T(
        "Açılış süresi birkaç saniye uzayabilir; yeniden başlatma gerekir.",
        "Cold boot may take a few seconds longer; reboot required.");
    public static string CautionTelemetryEdge => T(
        "Arka plan tarayıcı hızlandırma ve sistem telemetrisi kısıtlanır.",
        "Restricts background browser preloading and system telemetry.");
    public static string CautionGenericManual => T(
        "Donanım veya kullanım tercihi nedeniyle uygulamadan önce ⓘ detayını inceleyin.",
        "Review ⓘ details before applying due to hardware or preference tradeoffs.");

    // "Sistemin için gerekmez (N)" Gerekçeleri
    public static string NotNeededHybridCpu => T("Bu işlemci tek tip çekirdek mimarisine sahip olduğu için gerekmez.", "Not needed — this CPU uses a uniform core architecture.");
    public static string NotNeededHybridGpu => T("Sistemde tek ekran kartı bulunduğu için gerekmez.", "Not needed — single graphics adapter detected.");
    public static string NotNeededDiskType => T("Sistem diski bu güç yönetimini gerektirmiyor.", "Not needed — system drive does not require this power setting.");
    public static string NotNeededNoEthernet => T("Aktif kablolu ağ bağdaştırıcısı bulunmadığı için gerekmez.", "Not needed — no active wired Ethernet adapter detected.");
    public static string NotNeededNoAudioEndpoint => T("Varsayılan ses çıkış aygıtı tespit edilmediği için gerekmez.", "Not needed — no default audio output endpoint detected.");
    public static string NotNeededNoNvidiaService => T("İlgili ekran kartı servisi sistemde kurulu değil.", "Not needed — target graphics service is not installed.");
    public static string NotNeededDualCcdX3D => T("Dual-CCD Ryzen X3D işlemcide 3D V-Cache çekirdek parkını korumak için uygulanmaz.", "Not applied on dual-CCD Ryzen X3D CPUs to protect 3D V-Cache core parking.");
    public static string NotNeededWindows10 => T("Yalnızca Windows 11 sistemlerde geçerlidir.", "Not needed — applies only to Windows 11 systems.");
    public static string NotNeededGpuLowVramOrIgpu => T("6 GB ve üzeri harici ekran kartı bulunmadığı için gerekmez.", "Not needed — requires a 6 GB+ discrete GPU.");
    public static string NotNeededHardwareMismatch => T("Bu bilgisayarın donanım yapısına uygun olmadığı için gerekmez.", "Not needed for this system's hardware configuration.");

    // 15 Saniye Geri Sayımlı Tek Tık Hz Düzeltme
    public static string HzBackupTitle => T("Ekran Yenileme Hızı", "Display Refresh Rate");
    public static string HzConfirmDialogTitle => T("TrueTick — Yenileme Hızı Onayı", "TrueTick — Refresh Rate Confirmation");
    public static string HzConfirmKeepButton => T("Değişikliği Koru", "Keep Changes");
    public static string HzConfirmRevertButton => T("Geri Al", "Revert");
    public static string HzBatteryBlocked => T("Cihaz pilde çalışırken yenileme hızı değişikliği uygulanmaz.", "Refresh rate changes are skipped while running on battery.");
    public static string HzDeviceNotFound => T("Hedef ekran aygıtı bulunamadı.", "Target display device was not found.");
    public static string HzCurrentModeUnavailable => T("Mevcut ekran modu okunamadı.", "Current display mode could not be read.");

    // Optimizasyon Sekmesi
    public static string TierRecommendedLabel => T("Temel Ayarlar", "Core Tweaks");
    public static string TierOptionalLabel => T("İsteğe Bağlı", "Optional");
    public static string TierRecommendedGuidance => T(
        "Kişisel deneyimi bozmayan temel ayarlar; 'Önerilenleri Uygula' yalnızca bu cihaz için pakete dahil edilen ayarları uygular.",
        "Core tweaks that preserve personal preferences; 'Apply Recommended' applies only items included for this PC.");
    public static string TierOptionalGuidance => T(
        "Kullanım alışkanlığına bağlı ayarlar; uygulamadan önce ⓘ ile kişisel ayarlara etkisini inceleyin.",
        "Preference-dependent tweaks; inspect ⓘ for personal impact before applying.");
    public static string ProfileButton => T("Profil", "Profile");
    public static string ProfileExportMenu => T("Profil Dışa Aktar (.truetick.json)", "Export Profile (.truetick.json)");
    public static string ProfileImportMenu => T("Profil İçe Aktar (.truetick.json)", "Import Profile (.truetick.json)");
    public static string ProfileExportEmptyToast => T("Dışa aktarılacak modül bulunamadı.", "No modules available to export.");
    public static string ApplyRecommendedButton => T("Önerilenleri Uygula", "Apply Recommended");
    public static string ApplyingButton => T("Uygulanıyor...", "Applying...");
    public static string AppliedCheckButton => T("Uygulandı ✓", "Applied ✓");
    public static string AllRecommendedActiveButton => T("Tüm Öneriler Aktif", "All Recommended Active");

    // Ortak Modül Kartı Metinleri
    public static string CardApply => T("Uygula", "Apply");
    public static string CardRun => T("Çalıştır", "Run");
    public static string CardRevert => T("Geri Al", "Revert");
    public static string CardReverting => T("Geri...", "Reverting...");
    public static string CardActive => T("✓ Aktif", "✓ Active");
    public static string CardNotApplicable => T("Gerekmez", "Not Needed");
    public static string CardPackage => T("Pakette", "In Package");
    public static string CardManual => T("Manuel", "Manual");
    public static string CardDrifted => T("• Değişmiş", "• Changed");
    public static string CardInfoToolTip => T("Ne değiştirir, kişisel ayarlara etkisi ve teknik detaylar", "What it changes, personal impact, and technical details");

    // Oyun Sekmesi (B4 + B6)
    public static string GameTitle => T("Oyun", "Game");
    public static string GameSubtitle => T(
        "Oyuna hazırlık kontrolü, kurulu oyun GPU tercihi ve ölçüm laboratuvarı bu sekmede yer alır.",
        "Game readiness check, installed game GPU routing, and measurement lab.");
    public static string GameReadinessTitle => T("Oyuna Hazır mı?", "Game Ready?");
    public static string GameReadinessDesc => T(
        "Şarj/güç, ekran yenileme hızı, oyun GPU tercihi, katman destekli uygulamalar, bulut eşitleme, güncelleme ve tarama kontrolü.",
        "Checks power/AC, display Hz, selected game GPU preference, overlay-capable apps, cloud sync, Windows Update, and Defender scan.");
    public static string GameReadinessCheckButton => T("Şimdi Kontrol Et", "Check Now");
    public static string GameReadinessCheckingButton => T("Kontrol Ediliyor...", "Checking...");
    public static string GameReadinessIdleHint => T(
        "Kontrol yalnızca düğmeye basıldığında (~200 ms, salt-okunur) çalışır; arka planda süreç izlemez.",
        "Runs only when clicked (~200 ms, read-only); zero background process monitoring.");
    public static string GameReadinessBadgeReady => T("Oyuna Hazır", "Game Ready");
    public static string GameReadinessBadgeAttention => T("Dikkat Gerektiriyor", "Needs Attention");
    public static string GameLibraryTitle => T("Kurulu Oyunlar", "Installed Games");
    public static string GameLibraryHybridTitle => T("Kurulu Oyunlar & GPU Tercihi", "Installed Games & GPU Preference");
    public static string GameLibraryDesc => T(
        "Steam, Epic, Riot, EA ve Battle.net yerel taraması (ağ erişimi yok).",
        "Local scan of Steam, Epic, Riot, EA, and Battle.net manifests (zero network).");
    public static string GameLibraryScanButton => T("Oyunları Tara", "Scan Games");
    public static string GameLibraryScanningButton => T("Taranıyor...", "Scanning...");
    public static string GameLibraryAddFolderButton => T("Oyun Klasörü Ekle", "Add Game Folder");
    public static string GameLibraryAddManualButton => T("Dosyayı elle seç", "Pick .exe manually");
    public static string GameLibraryFolderPickerTitle => T("Oyun klasörünü seçin (ana dosya otomatik çözümlenir)", "Select game folder (main executable resolves automatically)");
    public static string GameLibraryFolderNoExeToast => T(
        "Seçilen klasörde uygun oyun dosyası bulunamadı. 'Dosyayı elle seç' ile doğrudan .exe gösterebilirsiniz.",
        "No matching game executable found in that folder. Use 'Pick .exe manually' to select it directly.");
    public static string GameLibraryEmpty => T(
        "Kurulu oyun bulunamadı. 'Oyunları Tara', 'Oyun Klasörü Ekle' veya 'Dosyayı elle seç' ile oyun ekleyebilirsiniz.",
        "No installed games found. Use 'Scan Games', 'Add Game Folder', or 'Pick .exe manually'.");
    public static string GameStoreManualLabel => T("Elle", "Manual");
    public static string GameExeMissingLabel => T("Ana dosya bulunamadı", "Executable not found");
    public static string GameExeConfirmPrompt => T("Ana dosya doğru mu?", "Is this the main executable?");
    public static string GameExeConfirmYesButton => T("Doğru", "Confirm");
    public static string GameExeChangeButton => T("Değiştir (.exe)", "Change (.exe)");
    public static string GameSelectForReadinessLabel => T("Seçili", "Selected");
    public static string GameSelectButton => T("Seç", "Select");
    public static string GameRemoveManualButton => T("Kaldır", "Remove");
    public static string GameGpuBackupTitle => T("Oyun GPU Tercihi", "Game GPU Preference");
    public static string GameGpuHybridOnlyNote => T(
        "GPU tercihi yalnızca çift GPU (hibrit) sistemlerde gösterilir ve uygulanır.",
        "Game GPU preference is only shown and applied on hybrid dual-GPU systems.");
    public static string GameGpuSingleGpuNote => T(
        "Tek ekran kartlı sistem — oyun bazlı GPU yönlendirmesi gerekmez.",
        "Single-GPU system — per-game GPU routing is not needed.");
    public static string GameGpuAssignButton => T("Yüksek Performans GPU", "High Performance GPU");
    public static string GameGpuAssignedBadge => T("✓ Yüksek Performans", "✓ High Performance");
    public static string GameGpuDefaultBadge => T("Varsayılan", "Default");
    public static string GameExeRequiredForGpu => T(
        "GPU tercihi atamak için oyunun ana .exe dosyası doğrulanmalıdır.",
        "Verify the game's main executable before assigning GPU preference.");
    public static string GameLabTitle => T("Oyun Laboratuvarı", "Game Lab");
    public static string GameLabDesc => T(
        "Yalnızca TrueTick açıkken çalışan fare yoklama hızı testi, anlık zamanlayıcı çözünürlüğü ve yerel ağ geçidi gecikme ölçümü.",
        "On-demand mouse polling/jitter test, live timer resolution readout, and local gateway ping/jitter while TrueTick is open.");
    public static string GameSubTabReadiness => T("Hazırlık & Oyunlar", "Readiness & Games");
    public static string GameSubTabLab => T("Oyun Laboratuvarı", "Game Lab");
    public static string GameZeroBackgroundNote => T(
        "Tüm kontroller yalnızca TrueTick açıkken ve sıfır arka plan servisiyle çalışır; hiçbir üçüncü parti süreç sonlandırılmaz.",
        "All checks run strictly while TrueTick is open with zero background services; no third-party processes are terminated.");

    // Oyun Laboratuvarı (B6)
    public static string LabMouseTitle => T("Fare Yoklama Hızı & Jitter (Raw Input)", "Mouse Polling Rate & Jitter (Raw Input)");
    public static string LabMouseDesc => T(
        "Yalnızca pencere içi Raw Input okur, oyunlara bağlanmaz.",
        "Reads in-window Raw Input only; never hooks or attaches to games.");
    public static string LabMouseStartButton => T("5 sn Testi Başlat", "Start 5s Test");
    public static string LabMouseIdleHint => T(
        "Testi başlattıktan sonra 5 saniye boyunca fareyi pencere üzerinde daire çizerek hareket ettirin.",
        "Start the test and move your mouse continuously in circles over this window for 5 seconds.");
    public static string LabTimerTitle => T("Anlık Zamanlayıcı Çözünürlüğü", "Live Timer Resolution");
    public static string LabTimerDesc => T(
        "Sistem zamanlayıcı çözünürlüğünü (mevcut / en ince / en kaba) değiştirmeden salt-okunur okur.",
        "Reads current, finest, and coarsest Windows timer resolution without modifying system state.");
    public static string LabTimerMeasureButton => T("Şimdi Ölç", "Measure Now");
    public static string LabTimerIdleHint => T(
        "Mevcut Windows zamanlayıcı çözünürlüğünü okumak için düğmeye tıklayın.",
        "Click to query the current Windows timer resolution.");
    public static string LabGatewayTitle => T("Yerel Ağ Geçidi (Modem) Ping & Jitter", "Local Gateway (Router) Ping & Jitter");
    public static string LabGatewayDesc => T(
        "Yerel modem gecikmesidir, oyun sunucusu pingi değildir.",
        "Measures local router latency only — not game server ping.");
    public static string LabGatewayMeasureButton => T("Modemi Ölç", "Ping Gateway");
    public static string LabGatewayMeasuringButton => T("Ölçülüyor...", "Measuring...");
    public static string LabGatewayIdleHint => T(
        "Ev/yerel ağ gecikmesini ve paket dalgalanmasını (jitter) ölçmek için düğmeye tıklayın.",
        "Click to measure local router latency and jitter.");
    public static string LabGatewayNotFound => T("Aktif yerel varsayılan ağ geçidi (modem) adresi bulunamadı.", "No active local default gateway address was found.");
    public static string LabGatewayNonLocalBlocked => T("Yalnızca yerel özel ağ geçidi adresleri ölçülür; dış sunucu adresleri engellendi.", "Only local private gateway addresses are permitted; external hosts are blocked.");
    public static string LabGatewayNoResponse => T("Yerel ağ geçidi ICMP yanıtı vermedi.", "Local gateway did not respond to ICMP ping.");
    public static string LabFooterNote => T(
        "Ölçümler yalnızca bu pencere açıkken isteğinizle çalışır; dış sunuculara ağ isteği yapılmaz ve hiçbir arka plan servisi bırakılmaz.",
        "Measurements run strictly on demand while open; zero external network requests and zero background services.");

    // Teknik Özet & Değişiklik Özeti Ekranı
    public static string ProofDeterministicHeader => T("Teknik Özet", "System Snapshot");
    public static string ProofAppliedChangesHeader => T("Son Uygulanan Değişiklikler", "Recently Applied Changes");
    public static string ProofNoAppliedChangesYet => T(
        "Bu oturumda henüz değişiklik uygulanmadı; yalnızca güncel sistem durumu gösteriliyor.",
        "No changes have been applied in this session yet; showing current system state.");
    public static string ProofMetricReBar => T("Resizable BAR (ReBAR)", "Resizable BAR (ReBAR)");
    public static string ProofMetricHpet => T("HPET Zamanlayıcı", "HPET Platform Clock");
    public static string ProofMetricTrim => T("SSD TRIM", "SSD TRIM");
    public static string ProofMetricTimer => T("Zamanlayıcı Çözünürlüğü", "Timer Resolution");
    public static string ProofMetricDisplayHz => T("Birincil Ekran Hz", "Primary Display Hz");
    public static string ProofMetricPowerPlan => T("Aktif Güç Planı", "Active Power Plan");
    public static string ProofMetricBaseline => T("Temel Ayarlar", "Core Tweaks");
    public static string ProofMetricSecurity => T("Güvenlik Bayrakları", "Security Flags");
    public static string ProofReBarUnknown => T("Okunamadı / Bilinmiyor", "Unavailable / Unknown");
    public static string ProofHpetDefault => T("Varsayılan (Zorlanmamış)", "Default (Not Forced)");
    public static string ProofHpetForced => T("Zorlanmış (Uyarı)", "Forced (Warning)");
    public static string ProofTrimEnabled => T("Açık", "Enabled");
    public static string ProofTrimDisabled => T("Kapalı (Uyarı)", "Disabled (Warning)");
    public static string ProofUnavailable => T("Okunamadı", "Unavailable");
    public static string WidgetsPreservedByTaskbarDa => T("Korunur (TaskbarDa ile kapalı)", "Preserved (disabled via TaskbarDa)");

    // İlk Açılış Karşılama Ekranı (3 cümle, pazarlama dili yok)
    public static string WelcomeTitle => T("TrueTick — Çalışma İlkeleri", "TrueTick — Operating Principles");
    public static string WelcomeSentence1 => T(
        "TrueTick arka planda servis veya süreç çalıştırmaz; yalnızca açıldığında okur, uygular ve kapanır.",
        "TrueTick runs zero background services or resident processes; it only inspects and applies when opened.");
    public static string WelcomeSentence2 => T(
        "Her sistem değişikliğinden önce atomik yedek alınır; mevcut sıkı ayarlarınız gevşetilmez ve tek tıkla geri alınabilir.",
        "An atomic backup is saved before every system change; stricter existing settings are preserved and everything is one-click reversible.");
    public static string WelcomeSentence3 => T(
        "Anti-cheat veya çalışan üçüncü parti yazılımlara dokunmaz; yalnızca doğrulanmış Windows ve donanım yapılandırmasını yönetir.",
        "It never touches anti-cheat software or terminates third-party processes; it only manages verified Windows and hardware configuration.");
    public static string WelcomeContinueButton => T("Anladım, Devam Et", "Understood, Continue");

    // Bekleyen Yeniden Başlatma Kapanış Hatırlatma Kartı (B6)
    public static string PendingRebootCloseTitle => T("TrueTick — Yeniden Başlatma Hatırlatması", "TrueTick — Pending Restart Reminder");
    public static string PendingRebootCloseBody => T(
        "Bu oturumda uygulanan bazı sistem ayarlarının tam etkinleşmesi için yeniden başlatma gerekiyor.\n\nŞimdi 5 saniye gecikmeli (iptal edilebilir) yeniden başlatma başlatabilir veya uygulamayı kapatıp daha sonra yeniden başlatabilirsiniz.",
        "Some system settings applied in this session require a restart to take full effect.\n\nYou can start a 5-second cancellable restart now or close and restart later.");
    public static string PendingRebootCloseRestartButton => T("Yeniden Başlat (5 sn)", "Restart (5s)");
    public static string PendingRebootCloseExitButton => T("Şimdilik Kapat", "Close for Now");
    public static string PendingRebootCloseModulesHeader => T("Yeniden başlatma bekleyen değişiklikler:", "Changes awaiting restart:");
    public static string PendingRebootCloseImpactHeader => T("Oturum etki özeti:", "Session impact summary:");
    public static string PendingRebootCloseMoreFormat(int extraCount) => T($" (+{extraCount} modül daha)", $" (+{extraCount} more)");
    public static string PostActionAppliedModulesHeader => T("Bu oturumda net değişen ayarlar:", "Net changed settings in this session:");

    // Oyuna Hazır mı? 7 Kontrol Başlığı & Durumları
    public static string ReadinessCheckPowerTitle => T("Şarj & Güç Durumu", "Power & AC Status");
    public static string ReadinessCheckHzTitle => T("Panel Yenileme Hızı", "Display Refresh Rate");
    public static string ReadinessCheckGpuTitle => T("Seçili Oyun GPU Tercihi", "Selected Game GPU Preference");
    public static string ReadinessCheckOverlayTitle => T("Katman Destekli Uygulamalar", "Overlay-Capable Apps");
    public static string ReadinessCheckCloudTitle => T("Bulut Senkronizasyonu", "Cloud Sync");
    public static string ReadinessCheckUpdateTitle => T("Windows Update", "Windows Update");
    public static string ReadinessCheckDefenderTitle => T("Windows Defender", "Windows Defender");

    public static string ReadinessPowerOnBattery => T(
        "Cihaz pilde çalışıyor; tam performans ve yenileme hızı için prize takmanız önerilir.",
        "Running on battery; plug into AC power for full performance and refresh rate.");
    public static string ReadinessPowerEfficiencyLock => T(
        "Prizde verimlilik kilidi aktif; işlemci tepkisini kısıtlayabilir.",
        "Efficiency power overlay is locked on AC; this may restrict CPU responsiveness.");
    public static string ReadinessPowerEfficiencyLockManual => T(
        "Prizde verimlilik kilidi aktif; Windows Ayarlar > Sistem > Güç > Güç modu üzerinden 'Dengeli' veya 'En İyi Performans' seçin.",
        "Efficiency power overlay is locked on AC; set Power Mode to 'Balanced' or 'Best performance' in Settings > System > Power.");
    public static string ReadinessHzUnavailable => T("Ekran yenileme hızı okunamadı.", "Display refresh rate could not be read.");
    public static string ReadinessGpuSingleOk => T("Tek ekran kartlı sistem; doğrudan harici GPU kullanılıyor.", "Single-GPU system; discrete GPU is used directly.");
    public static string ReadinessGpuNoGameSelected => T("Kontrol için aşağıdaki listeden bir oyun seçebilirsiniz.", "Select a game from the list below to check its GPU preference.");
    public static string ReadinessOverlayNone => T("Katman destekli açık uygulama tespit edilmedi.", "No running overlay-capable apps detected.");
    public static string ReadinessCloudNone => T("Aktif bulut eşitleme uygulaması tespit edilmedi.", "No active cloud sync apps detected.");
    public static string ReadinessUpdateActive => T(
        "Arka planda Windows güncelleme işçisi etkin; rekabetçi maç öncesi bitmesi beklenebilir.",
        "Windows Update worker is active in the background; consider letting it finish before playing.");
    public static string ReadinessUpdateIdle => T("Aktif Windows güncelleme kurulumu görünmüyor.", "No active Windows Update installation detected.");
    public static string ReadinessDefenderScanning => T(
        "Aktif Defender tarama işlemi sürüyor; tarama bitince disk/CPU yükü düşer.",
        "An active Defender scan is running; disk/CPU load will drop once complete.");
    public static string ReadinessDefenderIdle => T("Aktif tam/hızlı tarama süreci görünmüyor.", "No active quick/full Defender scan detected.");

    // Bakım Sekmesi (B5)
    public static string MaintenanceTitle => T("Bakım", "Maintenance");
    public static string MaintenanceSubtitle => T(
        "Başlangıç denetimi, 2 kademeli sistem sağlığı, salt-okunur MSI Mode teşhisi ve güvenli bakım araçları.",
        "Startup auditor, 2-tier system health, read-only MSI Mode diagnostics, and safe maintenance tools.");
    public static string MaintenanceSubTabStartup => T("Başlangıç Denetçisi", "Startup Auditor");
    public static string MaintenanceSubTabHealth => T("Sistem Sağlığı", "System Health");
    public static string MaintenanceSubTabMsi => T("MSI Mode", "MSI Mode");
    public static string MaintenanceSubTabTools => T("Bakım Araçları", "Maintenance Tools");
    public static string MaintenanceSectionTitle => T("Bakım Modülleri", "Maintenance Modules");
    public static string MaintenanceEmpty => T("Bakım modülü bulunamadı.", "No maintenance modules found.");

    // Başlangıç Denetçisi (B5)
    public static string StartupBackupTitle => T("Başlangıç Denetçisi", "Startup Auditor");
    public static string StartupAppsHeader => T("Başlangıç Uygulamaları", "Startup Applications");
    public static string StartupTasksHeader => T("Zamanlanmış Görevler", "Scheduled Tasks");
    public static string StartupTasksReadOnlyBadge => T("Salt-Okunur", "Read-Only");
    public static string StartupRefreshButton => T("Yenile", "Refresh");
    public static string StartupScanningButton => T("Taranıyor...", "Scanning...");
    public static string StartupEmpty => T("Başlangıç girdisi bulunamadı.", "No startup entries found.");
    public static string StartupTasksEmpty => T("Listelenecek üçüncü parti zamanlanmış görev bulunamadı.", "No third-party scheduled tasks found.");
    public static string StartupCriticalBadge => T("Kritik", "Critical");
    public static string StartupStateEnabled => T("Etkin", "Enabled");
    public static string StartupStateDisabled => T("Devre Dışı", "Disabled");
    public static string StartupDisableButton => T("Kapat", "Disable");
    public static string StartupEnableButton => T("Aç", "Enable");
    public static string StartupSourceHkcuRun => "HKCU Run";
    public static string StartupSourceHklmRun => "HKLM Run";
    public static string StartupSourceHklmRun32 => "HKLM Run32";
    public static string StartupSourceUserFolder => T("Kullanıcı Klasörü", "User Folder");
    public static string StartupSourceCommonFolder => T("Ortak Klasör", "Common Folder");
    public static string StartupFooterNote => T(
        "Kapatma/açma işlemleri StartupApproved bayrağı üzerinden atomik yedekle yapılır; ses/GPU sürücüleri, güvenlik ve OEM bileşenleri korunur.",
        "Toggles use the StartupApproved flag with atomic backup; audio/GPU drivers, security tools, and OEM components are protected.");

    // Sistem Sağlığı (B5 — DISM / SFC)
    public static string HealthTitle => T("Sistem Sağlığı", "System Health");
    public static string HealthSubtitle => T(
        "Önce salt-okunur kontrol yapın; onarım yalnızca bozulma tespit edilirse ayrı onayla açılır.",
        "Start with read-only checks; repair unlocks only if corruption is detected and requires separate confirmation.");
    public static string HealthQuickCheckTitle => T("1. Hızlı Kontrol", "1. Quick Check");
    public static string HealthQuickCheckDesc => T(
        "Bileşen deposu bütünlük bayrağını salt-okunur denetler (birkaç saniye sürer).",
        "Checks component store health flag in read-only mode (takes a few seconds).");
    public static string HealthQuickCheckButton => T("Hızlı Kontrol", "Quick Check");
    public static string HealthDeepVerifyTitle => T("2. Derin Doğrulama", "2. Deep Verification");
    public static string HealthDeepVerifyDesc => T(
        "Sistem dosyalarını salt-okunur tarar; canlı ilerleme gösterir ve istendiğinde iptal edilebilir.",
        "Scans protected Windows files read-only with live progress and cancellation support.");
    public static string HealthDeepVerifyButton => T("Derin Doğrulama", "Deep Verify");
    public static string HealthCancelVerifyButton => T("Doğrulamayı İptal Et", "Cancel Verification");
    public static string HealthRepairTitle => T("3. Bozulma Onarımı", "3. Corruption Repair");
    public static string HealthRepairDesc => T(
        "Önce geri yükleme noktası denenir, ardından bileşen deposu ve sistem dosyaları onarılır. Onarım başladıktan sonra yarıda kesilemez.",
        "Attempts a restore point first, then repairs the component store and system files. Cannot be cancelled once started.");
    public static string HealthRepairButton => T("Sistemi Onar", "Repair System");
    public static string HealthRepairLockedHint => T("Yalnızca bozulma tespit edildiğinde etkinleşir.", "Unlocks only when corruption is detected.");
    public static string HealthAdminRequired => T("Sistem sağlığı denetimi için Yönetici yetkisi gerekir.", "Administrator privileges are required for System Health checks.");
    public static string HealthQuickCheckRunning => T("Hızlı bileşen deposu kontrolü çalışıyor...", "Running quick component store check...");
    public static string HealthQuickCheckHealthy => T("Bileşen deposunda bozulma algılanmadı.", "No component store corruption detected.");
    public static string HealthQuickCheckCorrupt => T("Bileşen deposunda onarılabilir bozulma tespit edildi.", "Repairable component store corruption detected.");
    public static string HealthDeepVerifyConfirmTitle => T("TrueTick — Derin Doğrulama Onayı", "TrueTick — Deep Verification Confirmation");
    public static string HealthDeepVerifyConfirmBody => T(
        "Salt-okunur sistem dosyası doğrulaması başlatılacak. İşlem birkaç dakika sürebilir ve istediğiniz zaman iptal edebilirsiniz.\n\nDevam edilsin mi?",
        "Read-only Windows system file verification will start. This may take several minutes and can be cancelled at any time.\n\nContinue?");
    public static string HealthDeepVerifyConfirmButton => T("Doğrulamayı Başlat", "Start Verification");
    public static string HealthDeepVerifyHealthy => T("Sistem dosyalarında bütünlük ihlali bulunmadı.", "No Windows system file integrity violations found.");
    public static string HealthDeepVerifyCorrupt => T("Sistem dosyalarında bütünlük bozulması tespit edildi — onarım açıldı.", "System file integrity corruption detected — repair is now unlocked.");
    public static string HealthDeepVerifyCancelled => T("Salt-okunur doğrulama kullanıcı tarafından iptal edildi.", "Read-only verification was cancelled by the user.");
    public static string HealthRepairConfirmTitle => T("TrueTick — Sistem Onarım Onayı", "TrueTick — System Repair Confirmation");
    public static string HealthRepairConfirmBody => T(
        "Onarım başlamadan önce Windows Sistem Geri Yükleme Noktası oluşturulması denenecek, ardından bileşen deposu ve sistem dosyaları onarılacak.\n\nGüvenlik nedeniyle onarım başladıktan sonra yarıda kesilemez (iptal kilitlidir). Başlatılsın mı?",
        "A Windows System Restore Point will be attempted first, followed by component store and system file repair.\n\nFor safety, repair cannot be cancelled once started. Proceed?");
    public static string HealthRepairConfirmButton => T("Onarımı Başlat", "Start Repair");
    public static string HealthRepairRequiresCorruption => T("Onarım yalnızca doğrulama sırasında bozulma tespit edilirse çalıştırılabilir.", "Repair can only run after corruption is confirmed by verification.");
    public static string HealthRepairRestorePointLabel => T("TrueTick Sistem Sağlığı Onarımı", "TrueTick System Health Repair");
    public static string HealthRepairRestorePointStep => T("Geri yükleme noktası oluşturulması deneniyor...", "Attempting to create a Windows Restore Point...");
    public static string HealthRepairCompleted => T("Sistem dosyası ve bileşen deposu onarımı tamamlandı.", "Component store and system file repair completed.");
    public static string HealthIdleStatus => T("Henüz kontrol çalıştırılmadı. Önce Hızlı Kontrol ile başlayabilirsiniz.", "No check has run yet. Start with Quick Check.");
    public static string HealthCancelLockedNotice => T("Onarım aşamasında sistem kararlılığı için iptal kilitlidir.", "Cancellation is locked during repair to protect system integrity.");
    public static string HealthRepairDism62NormalNotice => T("%62 civarında birkaç dakika bekleme normaldir.", "Pausing for several minutes around 62% is normal.");
    public static string HealthRepairStallNotice => T("İlerleme bir süredir durakladı; Windows arka planda büyük paketleri işliyor olabilir, lütfen bekleyin.", "Progress has paused for a while; Windows may be processing large packages in the background, please wait.");
    public static string HealthRepairCloseBlockedTitle => T("TrueTick — Sistem Onarımı Sürüyor", "TrueTick — System Repair In Progress");
    public static string HealthRepairCloseBlockedBody => T(
        "Sistem dosyası ve bileşen deposu onarımı şu an devam ediyor. Sistem bütünlüğünü korumak için onarım bitmeden uygulama kapatılamaz.",
        "Component store and system file repair is currently running. To protect system integrity, TrueTick cannot close until repair finishes.");
    public static string HealthLogQuickStart => T("Hızlı bileşen deposu kontrolü başlatıldı (DISM /CheckHealth).", "Quick component store check started (DISM /CheckHealth).");
    public static string HealthLogDeepStart => T("Salt-okunur sistem dosyası doğrulaması başlatıldı (sfc /verifyonly).", "Read-only system file verification started (sfc /verifyonly).");
    public static string HealthLogRepairStart => T("Koşullu sistem onarımı başlatıldı (iptal kilitli).", "Conditional system repair started (cancellation locked).");
    public static string HealthLogRestorePointAttempt => T("Windows Sistem Geri Yükleme Noktası oluşturulması deneniyor...", "Attempting to create a Windows System Restore Point...");
    public static string HealthLogDismRestoreStart => T("Adım 1/2: Bileşen deposu onarımı başlatıldı (DISM /RestoreHealth).", "Step 1/2: Component store repair started (DISM /RestoreHealth).");
    public static string HealthLogSfcScanStart => T("Adım 2/2: Sistem dosyası onarımı başlatıldı (sfc /scannow).", "Step 2/2: System file repair started (sfc /scannow).");
    public static string HealthLogCancelRequested => T("Kullanıcı iptal talebi gönderdi — salt-okunur doğrulama durduruluyor.", "Cancellation requested by user — stopping read-only verification.");
    public static string HealthLogDismHealthy => T("Bileşen deposunda bozulma algılanmadı.", "No component store corruption detected.");
    public static string HealthLogDismCorrupt => T("Bileşen deposunda onarılabilir bozulma tespit edildi.", "Repairable component store corruption detected.");
    public static string HealthLogSfcHealthy => T("Windows Kaynak Koruması herhangi bir bütünlük ihlali bulmadı.", "Windows Resource Protection did not find any integrity violations.");
    public static string HealthLogSfcCorrupt => T("Windows Kaynak Koruması bozuk sistem dosyaları tespit etti.", "Windows Resource Protection found corrupt system files.");
    public static string HealthLogSfcRepaired => T("Windows Kaynak Koruması bozuk dosyaları başarıyla onardı.", "Windows Resource Protection successfully repaired corrupt files.");
    public static string HealthLogCompletedOk => T("İşlem başarıyla tamamlandı.", "Operation completed successfully.");

    public static string HealthElapsedSuffixFormat(TimeSpan elapsed) => T(
        $"Geçen süre: {(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00}",
        $"Elapsed: {(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00}");

    public static string HealthQuickCheckRunningElapsedFormat(TimeSpan elapsed) => T(
        $"Hızlı bileşen deposu kontrolü çalışıyor... ({(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00})",
        $"Running quick component store check... ({(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00})");

    public static string HealthDeepVerifyRunningElapsedFormat(int percent, TimeSpan elapsed) => T(
        $"Salt-okunur sistem dosyası doğrulaması sürüyor... %{percent} ({(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00})",
        $"Read-only system file verification running... {percent}% ({(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00})");

    public static string HealthRepairRestorePointElapsedFormat(TimeSpan elapsed) => T(
        $"Geri yükleme noktası oluşturulması deneniyor... ({(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00})",
        $"Attempting to create a Windows Restore Point... ({(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00})");

    public static string HealthRepairDismStepElapsedFormat(int percent, TimeSpan elapsed) => T(
        $"Adım 1/2 — Bileşen deposu onarılıyor (iptal kilitli)... %{percent} ({(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00})",
        $"Step 1/2 — Repairing component store (cancel locked)... {percent}% ({(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00})");

    public static string HealthRepairSfcStepElapsedFormat(int percent, TimeSpan elapsed) => T(
        $"Adım 2/2 — Sistem dosyaları onarılıyor (iptal kilitli)... %{percent} ({(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00})",
        $"Step 2/2 — Repairing system files (cancel locked)... {percent}% ({(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00})");

    public static string HealthLogPercentFormat(int percent) => T(
        $"İlerleme: %{percent}",
        $"Progress: {percent}%");

    public static string HealthLogRestorePointResultFormat(string note) => T(
        $"Geri yükleme noktası: {note}",
        $"Restore point: {note}");

    public static string HealthLogStepExitFormat(string stepName, int exitCode) => T(
        $"{stepName} tamamlandı (çıkış kodu: {exitCode}).",
        $"{stepName} finished (exit code: {exitCode}).");

    public static string HealthLogDiagnosticDetailFormat(string line) => T(
        $"Teşhis ayrıntısı: {line}",
        $"Diagnostic detail: {line}");

    // Dosya Diyalogları, Hata Pencereleri & Tostlar
    public static string DialogProfileExportTitle => T("TrueTick Profilini Dışa Aktar", "Export TrueTick Profile");
    public static string DialogProfileImportTitle => T("TrueTick Profili İçe Aktar", "Import TrueTick Profile");
    public static string DialogProfileFilter => T("TrueTick Profili (*.truetick.json)|*.truetick.json|JSON Dosyası (*.json)|*.json", "TrueTick Profile (*.truetick.json)|*.truetick.json|JSON File (*.json)|*.json");
    public static string DialogExeFilter => T("Uygulama (*.exe)|*.exe", "Application (*.exe)|*.exe");
    public static string DialogReportSaveTitle => T("Teşhis Raporunu Kaydet", "Save Diagnostic Report");
    public static string DialogReportFilter => T("Markdown Dosyası (*.md)|*.md|Metin Dosyası (*.txt)|*.txt", "Markdown File (*.md)|*.md|Text File (*.txt)|*.txt");
    public static string ProfileSavedToastFormat(int count) => T(
        $"Profil kaydedildi ({count} modül).",
        $"Profile saved ({count} {Plural(count, "module", "modules")}).");
    public static string ProfileExportFailedToastFormat(string msg) => T($"Profil dışa aktarılamadı: {msg}", $"Could not export profile: {msg}");
    public static string ProfileInvalidToastFormat(string err) => T($"Geçersiz profil: {err}", $"Invalid profile: {err}");
    public static string ReportSavedToastFormat(string fileName) => T(
        $"Rapor kaydedildi: {fileName} (kullanıcı/PC adı, SID ve yerel IP maskelendi).",
        $"Report saved: {fileName} (username, PC name, SID, and local IPs masked).");
    public static string ReportSaveFailedToastFormat(string msg) => T($"Rapor kaydedilemedi: {msg}", $"Could not save report: {msg}");
    public static string ClipboardErrorToastFormat(string msg) => T($"Pano erişim hatası: {msg}", $"Clipboard access error: {msg}");
    public static string SettingsLaunchFailedToastFormat(string msg) => T($"Ayarlar açılamadı: {msg}", $"Could not open Windows Settings: {msg}");
    public static string AppErrorDialogTitle => T("TrueTick — Hata", "TrueTick — Error");
    public static string AppErrorDialogBodyFormat(string logPath) => T(
        $"Beklenmedik bir hata oluştu.\n\nHata ayrıntısı kaydedildi:\n{logPath}",
        $"An unexpected error occurred.\n\nError details were saved to:\n{logPath}");
    public static string AppCriticalErrorDialogTitle => T("TrueTick — Kritik Hata", "TrueTick — Critical Error");
    public static string AppCriticalErrorDialogBodyFormat(string logPath) => T(
        $"Kritik bir uygulama hatası oluştu.\n\nHata ayrıntısı kaydedildi:\n{logPath}",
        $"A critical application error occurred.\n\nError details were saved to:\n{logPath}");
    public static string RestartShutdownComment => T(
        "TrueTick sistem değişiklikleri için yeniden başlatılıyor.",
        "TrueTick is restarting Windows to apply system changes.");

    // Farklı Hesap Oyun Kütüphanesi Kilidi
    public static string CrossAccountGameConfigBlocked => T(
        "Farklı yönetici hesabıyla yükseltme etkinken kullanıcı profili oyun listesi (games_config.json) değiştirilemez.",
        "User-profile game list (games_config.json) cannot be modified under cross-account elevation.");

    // Zenginleştirilmiş Rapor Bölüm Başlıkları
    public static string ReportSectionInitialRecommendations => T("## İlk Tarama Önerileri", "## Initial Scan Recommendations");
    public static string ReportSectionAppliedThisSession => T("## Bu Oturumda Uygulananlar", "## Applied in This Session");
    public static string ReportSectionRevertedThisSession => T("## Bu Oturumda Geri Alınanlar", "## Reverted in This Session");
    public static string ReportSectionSessionLog => T("## Oturum Günlüğü (Son ~60 Satır)", "## Session Activity Log (Last ~60 Lines)");
    public static string ReportInitialNone => T("- İlk taramada öncelikli öneri veya uygulanabilir paket modülü tespit edilmedi.", "- No priority actions or available package modules were detected on initial scan.");
    public static string ReportAppliedNone => T("- Bu oturumda henüz değişiklik uygulanmadı.", "- No changes were applied in this session.");
    public static string ReportRevertedNone => T("- Bu oturumda henüz geri alma işlemi yapılmadı.", "- No revert or restore operations were performed in this session.");
    public static string ReportSessionLogNone => T("- Oturum günlüğü kaydı yok.", "- No session log entries recorded.");
    public static string ReportOutOfSessionNote => T("- Oturum dışı tarama (CLI / tek seferlik anlık görüntü).", "- Out-of-session scan (CLI / one-shot snapshot).");

    // İşlem Günlüğü (TR / EN)
    public static string LogTriggerStartupScan => T("Başlangıç taraması", "Startup scan");
    public static string LogTriggerManualScan => T("Manuel sistem taraması", "Manual system scan");
    public static string LogTriggerShortcutScan => T("Kısayol sistem taraması", "Shortcut system scan");
    public static string LogTriggerVerifyRead => T("Doğrulama okuması", "Verification read");
    public static string LogTriggerBulkVerify => T("Toplu doğrulama", "Bulk verification");
    public static string LogTriggerDriftVerify => T("Değişmiş ayar doğrulaması", "Changed settings verification");
    public static string LogTriggerProfileVerify => T("Profil sonrası doğrulama", "Post-profile verification");
    public static string LogTriggerBackupVerify => T("Yedek sonrası doğrulama", "Post-restore verification");
    public static string LogTriggerRestoreAllVerify => T("Toplu geri alma doğrulaması", "Restore-all verification");
    public static string LogTriggerHzVerify => T("Ekran yenileme hızı doğrulaması", "Display refresh rate verification");
    public static string LogTriggerGameGpuVerify => T("Oyun GPU doğrulaması", "Game GPU verification");
    public static string LogTriggerGameGpuRevertVerify => T("Oyun GPU geri alma doğrulaması", "Game GPU revert verification");
    public static string LogTriggerStartupVerify => T("Başlangıç denetimi doğrulaması", "Startup audit verification");
    public static string LogOpenedDisplaySettings => T("Windows Ekran Ayarları açıldı.", "Opened Windows Display Settings.");
    public static string LogOpenedStorageSettings => T("Windows Depolama Ayarları açıldı.", "Opened Windows Storage Settings.");
    public static string LogOpenedStartupSettings => T("Windows Başlangıç Uygulamaları açıldı.", "Opened Windows Startup Apps settings.");
    public static string LogWarnPrefixFormat(string msg) => T($"[UYARI] {msg}", $"[WARN] {msg}");
    public static string LogErrorPrefixFormat(string msg) => T($"[HATA] {msg}", $"[ERROR] {msg}");
    public static string LogRestorePointNoteFormat(string note) => T($"  [Geri Yükleme Noktası] {note}", $"  [Restore Point] {note}");
    public static string LogScanCompletedFormat(string trigger, long ms, int moduleCount) => T(
        $"{trigger} tamamlandı ({ms} ms) • {moduleCount} modül denetlendi.",
        $"{trigger} completed ({ms} ms) • {moduleCount} {Plural(moduleCount, "module", "modules")} inspected.");
    public static string LogApplyModuleFormat(string id, long ms, string msg) => T(
        $"Uygula [{id}] ({ms} ms): {msg}",
        $"Apply [{id}] ({ms} ms): {msg}");
    public static string LogRevertModuleFormat(string id, long ms, string msg) => T(
        $"Geri Al [{id}] ({ms} ms): {msg}",
        $"Revert [{id}] ({ms} ms): {msg}");
    public static string LogApplyRecommendedFormat(long ms, string msg) => T(
        $"Önerilenleri Uygula ({ms} ms): {msg}",
        $"Apply Recommended ({ms} ms): {msg}");
    public static string LogRepairDriftFormat(long ms, string msg) => T(
        $"Değişmiş Ayar Onarımı ({ms} ms): {msg}",
        $"Changed Settings Repair ({ms} ms): {msg}");
    public static string LogProfileExportedFormat(int count, string fileName) => T(
        $"Profil dışa aktarıldı ({count} modül): {fileName}",
        $"Profile exported ({count} {Plural(count, "module", "modules")}): {fileName}");
    public static string LogProfileImportRejectedFormat(string err) => T(
        $"Profil içe aktarma reddedildi: {err}",
        $"Profile import rejected: {err}");
    public static string LogProfileAppliedFormat(string name, long ms, string msg) => T(
        $"Profil Uygula [{name}] ({ms} ms): {msg}",
        $"Apply Profile [{name}] ({ms} ms): {msg}");
    public static string LogBackupRestoredFormat(string name, long ms, string msg) => T(
        $"Yedek Geri Yükle [{name}] ({ms} ms): {msg}",
        $"Restore Backup [{name}] ({ms} ms): {msg}");
    public static string LogRestoreAllFormat(long ms, string msg) => T(
        $"Tümünü Eski Haline Döndür ({ms} ms): {msg}",
        $"Restore All ({ms} ms): {msg}");
    public static string LogDisplayHzFormat(string name, string msg) => T(
        $"Yenileme Hızı [{name}]: {msg}",
        $"Refresh Rate [{name}]: {msg}");
    public static string LogReadinessDoneFormat(long ms, int okCount, int totalCount, int overlayCount, IReadOnlyList<string>? attentionCriteria = null)
    {
        string baseMsg = T(
            $"Oyuna Hazır mı? kontrolü tamamlandı ({ms} ms) • {okCount}/{totalCount} uygun • {overlayCount} açık katman.",
            $"Game readiness check completed ({ms} ms) • {okCount}/{totalCount} optimal • {overlayCount} overlay-capable {Plural(overlayCount, "app", "apps")}.");
        if (attentionCriteria is null || attentionCriteria.Count == 0)
            return baseMsg;

        string list = string.Join(", ", attentionCriteria);
        return T(
            $"{baseMsg} Eksik/Dikkat: {list}.",
            $"{baseMsg} Attention: {list}.");
    }
    public static string LogGamesScannedFormat(long ms, int count) => T(
        $"Kurulu oyun taraması tamamlandı ({ms} ms) • {count} oyun bulundu.",
        $"Installed game scan completed ({ms} ms) • {count} {Plural(count, "game", "games")} found.");
    public static string LogGameFolderAddedFormat(string title, string exe) => T(
        $"Oyun klasöründen otomatik eklendi: {title} ({exe})",
        $"Auto-added from game folder: {title} ({exe})");
    public static string LogGameManualAddedFormat(string title, string exe) => T(
        $"Elle oyun eklendi: {title} ({exe})",
        $"Manual game added: {title} ({exe})");
    public static string LogGameExeConfirmedFormat(string title, string exe) => T(
        $"Oyun ana dosyası onaylandı: {title} -> {exe}",
        $"Game executable confirmed: {title} -> {exe}");
    public static string LogGameExeUpdatedFormat(string title, string exe) => T(
        $"Oyun ana dosyası güncellendi: {title} -> {exe}",
        $"Game executable updated: {title} -> {exe}");
    public static string LogGameManualRemovedFormat(string id) => T(
        $"Elle eklenen oyun kaldırıldı: {id}",
        $"Manual game removed: {id}");
    public static string LogGameGpuApplyFormat(string title, string msg) => T(
        $"Oyun GPU Tercihi [{title}]: {msg}",
        $"Game GPU Preference [{title}]: {msg}");
    public static string LogGameGpuRevertFormat(string title, string msg) => T(
        $"Oyun GPU Geri Al [{title}]: {msg}",
        $"Revert Game GPU [{title}]: {msg}");
    public static string LogStartupScannedFormat(long ms, int entryCount, int enabledCount, int taskCount) => T(
        $"Başlangıç denetimi tamamlandı ({ms} ms) • {entryCount} başlangıç girdisi ({enabledCount} etkin), {taskCount} salt-okunur zamanlanmış görev.",
        $"Startup audit completed ({ms} ms) • {entryCount} startup {Plural(entryCount, "entry", "entries")} ({enabledCount} enabled), {taskCount} read-only scheduled {Plural(taskCount, "task", "tasks")}.");
    public static string StartupTasksTimeoutWarningFormat(int timeoutMs) => T(
        $"Zamanlanmış görevler okunamadı: schtasks.exe {timeoutMs} ms zaman aşımına uğradı (liste eksik olabilir; 'Yenile' ile tekrar deneyin).",
        $"Could not read scheduled tasks: schtasks.exe timed out after {timeoutMs} ms (list may be incomplete; click 'Refresh' to retry).");
    public static string StartupTasksReadFailedWarningFormat(string? detail) => string.IsNullOrWhiteSpace(detail)
        ? T(
            "Zamanlanmış görevler okunamadı: schtasks.exe beklenmedik bir hata döndürdü ('Yenile' ile tekrar deneyin).",
            "Could not read scheduled tasks: schtasks.exe returned an unexpected error (click 'Refresh' to retry).")
        : T(
            $"Zamanlanmış görevler okunamadı ({detail}); 'Yenile' ile tekrar deneyin.",
            $"Could not read scheduled tasks ({detail}); click 'Refresh' to retry.");
    public static string LogStartupToggleFormat(string name, string msg) => T(
        $"Başlangıç [{name}]: {msg}",
        $"Startup [{name}]: {msg}");
    public static string LogMsiScannedFormat(long ms, int enabled, int total) => T(
        $"MSI Mode salt-okunur taraması tamamlandı ({ms} ms) • {enabled}/{total} aygıtta MSI etkin.",
        $"MSI Mode read-only scan completed ({ms} ms) • MSI enabled on {enabled}/{total} {Plural(total, "device", "devices")}.");
    public static string LogHealthQuickCheckFormat(string summary) => T(
        $"Sistem Sağlığı (Hızlı Kontrol): {summary}",
        $"System Health (Quick Check): {summary}");
    public static string LogHealthDeepVerifyFormat(string summary) => T(
        $"Sistem Sağlığı (Derin Doğrulama): {summary}",
        $"System Health (Deep Verify): {summary}");
    public static string LogHealthCancelVerify => T(
        "Sistem Sağlığı: sfc /verifyonly iptal talebi gönderildi.",
        "System Health: sfc /verifyonly cancellation requested.");
    public static string LogHealthRepairFormat(string summary) => T(
        $"Sistem Sağlığı (Onarım): {summary}",
        $"System Health (Repair): {summary}");
    public static string LogLabMouseStarted => T(
        "Oyun Laboratuvarı: 5 sn Raw Input (WM_INPUT) fare yoklama hızı testi başlatıldı.",
        "Game Lab: 5s Raw Input (WM_INPUT) mouse polling test started.");
    public static string LogLabMouseResultFormat(double hz, int stdHz, double jitterMs, int samples) => T(
        $"Oyun Laboratuvarı (Fare): ~{FormatDecimal(hz, "0.#")} Hz (≈{stdHz} Hz), Jitter ±{FormatDecimal(jitterMs, "0.###")} ms, {samples} örnek.",
        $"Game Lab (Mouse): ~{FormatDecimal(hz, "0.#")} Hz (≈{stdHz} Hz), Jitter ±{FormatDecimal(jitterMs, "0.###")} ms, {samples} {Plural(samples, "sample", "samples")}.");
    public static string LogLabTimerResultFormat(double curMs, double maxMs, double minMs) => T(
        $"Oyun Laboratuvarı (Timer): Güncel {FormatDecimal(curMs, "0.###")} ms (En İnce {FormatDecimal(maxMs, "0.###")} ms / En Kaba {FormatDecimal(minMs, "0.###")} ms).",
        $"Game Lab (Timer): Current {FormatDecimal(curMs, "0.###")} ms (Finest {FormatDecimal(maxMs, "0.###")} ms / Coarsest {FormatDecimal(minMs, "0.###")} ms).");
    public static string LogLabTimerUnavailable => T(
        "Oyun Laboratuvarı (Timer): Zamanlayıcı çözünürlüğü okunamadı.",
        "Game Lab (Timer): Could not query timer resolution.");
    public static string LogLabGatewayResultFormat(string ip, double avgMs, double jitterMs, double lossPct) => T(
        $"Oyun Laboratuvarı (Modem {ip}): Ort {FormatDecimal(avgMs, "0.##")} ms, Jitter ±{FormatDecimal(jitterMs, "0.##")} ms, Kayıp %{FormatDecimal(lossPct, "0.#")}.",
        $"Game Lab (Gateway {ip}): Avg {FormatDecimal(avgMs, "0.##")} ms, Jitter ±{FormatDecimal(jitterMs, "0.##")} ms, Loss {FormatDecimal(lossPct, "0.#")}%.");
    public static string LogLabGatewayErrorFormat(string err) => T(
        $"Oyun Laboratuvarı (Modem): {err}",
        $"Game Lab (Gateway): {err}");
    public static string LogReportSavedFormat(string fileName) => T(
        $"Teşhis raporu kaydedildi: {fileName}",
        $"Diagnostic report saved: {fileName}");

    // BackupManager & Geri Yükleme Noktası Metinleri
    public static string RestorePointSkippedNonAdmin => T("Geri yükleme noktası atlandı (Yönetici yetkisi gerekli).", "Restore point skipped (Administrator privileges required).");
    public static string RestorePointSkippedRecent => T("Geri yükleme noktası atlandı (son 24 saat içinde zaten oluşturuldu).", "Restore point skipped (already created within the last 24 hours).");
    public static string RestorePointCreated => T("Windows Sistem Geri Yükleme Noktası oluşturuldu.", "Windows System Restore Point created.");
    public static string RestorePointProtectionOff => T("Sistem Koruması kapalı — işlem JSON yedeğiyle devam etti.", "System Protection is disabled — continued with JSON backup.");
    public static string RestorePointProtectionOffNoJson => T("Uyarı: Sistem Koruması kapalı — Windows geri yükleme noktası olmadan onarıma devam edildi.", "Warning: System Protection is disabled — repair continued without a Windows Restore Point.");
    public static string RestorePointSkippedStatusFormat(uint status) => T(
        $"Sistem Geri Yükleme Noktası atlandı (durum={status}) — işlem JSON yedeğiyle devam etti.",
        $"System Restore Point skipped (status={status}) — continued with JSON backup.");
    public static string RestorePointSkippedStatusNoJsonFormat(uint status) => T(
        $"Uyarı: Sistem Geri Yükleme Noktası oluşturulamadı (durum={status}) — geri yükleme noktası olmadan onarıma devam edildi.",
        $"Warning: Windows Restore Point could not be created (status={status}) — repair continued without a restore point.");
    public static string RestorePointUnavailableFormat(string exType) => T(
        $"Sistem Geri Yükleme Noktası kullanılamadı ({exType}) — işlem JSON yedeğiyle devam etti.",
        $"System Restore Point unavailable ({exType}) — continued with JSON backup.");
    public static string RestorePointUnavailableNoJsonFormat(string exType) => T(
        $"Uyarı: Sistem Geri Yükleme Noktası kullanılamadı ({exType}) — geri yükleme noktası olmadan onarıma devam edildi.",
        $"Warning: Windows Restore Point unavailable ({exType}) — repair continued without a restore point.");
    public static string BackupMoreModulesSuffixFormat(int extraCount) => T($" (+{extraCount} modül)", $" (+{extraCount} more)");
    public static string BackupValueMissingDelete => T("(Yok — silinecek)", "(Absent — will be deleted)");
    public static string BackupValueMissing => T("(Yok)", "(Absent)");
    public static string BackupValueEmptyBinary => T("(boş binary)", "(empty binary)");
    public static string BackupDiffServicePrefix => T("Servis: ", "Service: ");
    public static string BackupDiffTaskPrefix => T("Görev: ", "Task: ");
    public static string BackupDiffTaskType => T("Zamanlanmış Görev", "Scheduled Task");
    public static string BackupDiffFileCharsFormat(int len) => T($"{len} karakter", $"{len} chars");
    public static string BackupDiffFilePresent => T("Mevcut", "Present");
    public static string BackupDiffDisplayTargetFormat(int hz) => T($"Hedef: {hz} Hz", $"Target: {hz} Hz");
    public static string BackupFileNotFound => T("Seçili yedek dosyası bulunamadı.", "Selected backup file was not found.");
    public static string BackupReadFailedFormat(string msg) => T($"Yedek dosyası okunamadı: {msg}", $"Could not read backup file: {msg}");
    public static string BackupInvalidContent => T("Yedek içeriği geçersiz.", "Backup content is invalid.");
    public static string BackupNoValidEntries => T("Yedek dosyasında geri yüklenecek geçerli kayıt bulunamadı.", "No valid entries found to restore in this backup.");
    public static string BackupRestoreAdminRequiredFormat(string title) => T(
        $"'{title}' yedeğini geri yüklemek için Yönetici yetkisi gerekir.",
        $"Administrator privileges are required to restore backup '{title}'.");
    public static string BackupRestoredWithWarningsFormat(string title, int warnings) => T(
        $"'{title}' yedeği tamamlanamadı ({warnings} dosya silinemedi, günlüğe kaydedildi). Dosya kilidi kapandıktan sonra tekrar deneyin.",
        $"Backup '{title}' could not be fully restored ({warnings} {Plural(warnings, "file", "files")} could not be deleted; see log). Retry after closing apps using the file.");
    public static string BackupRestoreServiceFailedFormat(string title, int failedServices) => T(
        $"'{title}' yedeği tamamlanamadı ({failedServices} servis başlangıç türü geri yüklenemedi, günlüğe kaydedildi).",
        $"Backup '{title}' could not be fully restored ({failedServices} service start {Plural(failedServices, "type", "types")} failed; see log).");
    public static string BackupRestoreRegistryFailedFormat(string title, int failedReg) => T(
        $"'{title}' yedeği kısmen geri yüklendi ({failedReg} korumalı kayıt anahtarı yazılamadı, günlüğe kaydedildi).",
        $"Backup '{title}' partially restored ({failedReg} protected registry {Plural(failedReg, "entry", "entries")} could not be written; see log).");
    public static string BackupRestoreFileWriteFailedFormat(string title, int failedFiles) => T(
        $"'{title}' yedeği tamamlanamadı ({failedFiles} yapılandırma dosyası geri yazılamadı, günlüğe kaydedildi).",
        $"Backup '{title}' could not be fully restored ({failedFiles} config {Plural(failedFiles, "file", "files")} could not be written; see log).");
    public static string BackupServicesNotAutoRestartedNotice => T(
        "Servis başlangıç türü geri yüklendi; servisler otomatik yeniden başlatılmaz (yeniden başlatma veya manuel başlatma gerekir).",
        "Service start types were restored; services are not auto-restarted (reboot or start them manually if needed).");
    public static string BackupRestoredFormat(string title) => T(
        $"'{title}' yedeği geri yüklendi.",
        $"Backup '{title}' restored.");
    public static string BackupAccessDeniedAdmin => T("Erişim engellendi. Yönetici olarak yeniden başlatın.", "Access denied. Restart as Administrator.");
    public static string AccessDeniedAlreadyAdmin => T(
        "Erişim engellendi: Korumalı Windows kayıt anahtarı veya grup politikası yazımı reddetti (ACL/UCPD).",
        "Access denied: Protected Windows registry key or policy blocked this write (ACL/UCPD).");
    public static string BackupRestoreErrorFormat(string msg) => T($"Geri yükleme hatası: {msg}", $"Restore error: {msg}");
    public static string BackupNoneSaved => T("Geri yüklenecek kayıtlı yedek bulunamadı.", "No saved backups found to restore.");
    public static string BackupNoActiveToRestore => T(
        "Geri yüklenecek aktif yedek bulunamadı (tüm arşiv kayıtları zaten geri alınmış).",
        "No active backups found to restore (all archived records have already been restored).");
    public static string BackupsArchiveRestoredBadge => T("Arşiv • Geri Alındı", "Archive • Restored");
    public static string BackupsPartiallyRestoredBadge => T("Kısmen Geri Alındı", "Partially Restored");
    public static string BackupsRestoredAtFormat(DateTime restoredAt) => T(
        $"Geri alındı: {restoredAt:dd.MM.yyyy HH:mm}",
        $"Restored: {restoredAt:yyyy-MM-dd HH:mm}");
    public static string BackupConsolidatedTitleFormat(int total) => T(
        $"Tüm Sistem ({total} en eski kayıt)",
        $"Full System ({total} oldest {Plural(total, "entry", "entries")})");
    public static string BackupFromBundleFormat(string moduleId) => T($"{moduleId} (paket yedeğinden)", $"{moduleId} (from bundle backup)");

    // Motor & Ortak Modül Sonuç Metinleri
    public static string EngineUnknownModuleFormat(string id) => T($"Bilinmeyen modül: {id}", $"Unknown module: {id}");
    public static string EngineModuleAdminRequiredFormat(string title) => T($"'{title}' için Yönetici yetkisi gerekir.", $"Administrator privileges are required for '{title}'.");
    public static string EngineAllRecommendedOptimal => T("Tüm donanıma uygun önerilen modüller zaten optimal durumda.", "All hardware-matched recommended modules are already optimal.");
    public static string EngineRecommendedAdminRequired => T("Önerilen optimizasyon paketini uygulamak için Yönetici yetkisi gerekir.", "Administrator privileges are required to apply the recommended package.");
    public static string EngineRecommendedAppliedFormat(int okCount) => T(
        $"{okCount} önerilen modül başarıyla uygulandı.",
        $"{okCount} recommended {Plural(okCount, "module", "modules")} applied successfully.");
    public static string EngineRecommendedPartialFormat(int okCount, int total, string errors) => T(
        $"{okCount}/{total} modül uygulandı; bazı uyarılar: {errors}",
        $"{okCount}/{total} {Plural(total, "module", "modules")} applied; warnings: {errors}");
    public static string EngineNoDriftFound => T("Değişmiş ayar bulunmadı.", "No changed settings found.");
    public static string EngineDriftAdminRequired => T("Değişmiş ayarları onarmak için Yönetici yetkisi gerekir.", "Administrator privileges are required to repair changed settings.");
    public static string EngineDriftRepairedFormat(int okCount, int total) => T(
        $"{okCount}/{total} değişmiş modül tek tıkla yeniden uygulandı.",
        $"{okCount}/{total} changed {Plural(total, "module", "modules")} reapplied in one click.");
    public static string EngineDriftRepairedWithModulesFormat(int okCount, int total, string modulesList) => T(
        $"{okCount}/{total} değişmiş modül yeniden uygulandı: {modulesList}.",
        $"{okCount}/{total} changed {Plural(total, "module", "modules")} reapplied: {modulesList}.");
    public static string EngineDriftPartialFailedSuffixFormat(string failedList) => T(
        $" Başarısız: {failedList}.",
        $" Failed: {failedList}.");
    public static string EngineDriftRepairFailedFormat(int total, string failedList) => T(
        $"0/{total} değişmiş modül onarılamadı: {failedList}.",
        $"0/{total} changed {Plural(total, "module", "modules")} could not be reapplied: {failedList}.");
    public static string EngineProfileNoApplicable => T("Profildeki hiçbir modül bu donanım için uygulanabilir değil.", "No modules in this profile are applicable to this hardware.");
    public static string EngineProfileAdminRequired => T("Bu profili uygulamak için Yönetici yetkisi gerekir.", "Administrator privileges are required to apply this profile.");
    public static string EngineProfileAppliedFormat(string name, int okCount) => T(
        $"'{name}' profili uygulandı ({okCount} modül).",
        $"Profile '{name}' applied ({okCount} {Plural(okCount, "module", "modules")}).");
    public static string EngineProfilePartialFormat(int okCount, int total, string errors) => T(
        $"{okCount}/{total} modül uygulandı; hatalar: {errors}",
        $"{okCount}/{total} {Plural(total, "module", "modules")} applied; errors: {errors}");
    public static string EngineBundleRecommendedTitleFormat(int count) => T(
        $"Temel Ayarlar Paketi ({count} modül)",
        $"Core Tweaks Package ({count} {Plural(count, "module", "modules")})");
    public static string EngineBundleDriftTitleFormat(int count) => T(
        $"Değişmiş Ayar Onarımı ({count} modül)",
        $"Changed Settings Repair ({count} {Plural(count, "module", "modules")})");
    public static string EngineBundleProfileTitleFormat(string name, int count) => T(
        $"Profil: {name} ({count} modül)",
        $"Profile: {name} ({count} {Plural(count, "module", "modules")})");

    // Startup Critical Reasons & Proof Lines
    public static string StartupCritWindowsSecurity => T("Windows Güvenliği", "Windows Security");
    public static string StartupCritSecuritySoftware => T("Güvenlik yazılımı", "Security software");
    public static string StartupCritAntiCheatTray => T("Güvenlik / Anti-cheat tepsi yardımcısı", "Security / Anti-cheat tray helper");
    public static string StartupCritAudioDriver => T("Ses sürücü yardımcısı", "Audio driver helper");
    public static string StartupCritAudioPeripheral => T("Ses / çevre birimi yazılımı", "Audio / peripheral software");
    public static string StartupCritPeripheral => T("Çevre birimi yazılımı", "Peripheral software");
    public static string StartupCritGpuDriver => T("GPU sürücü yardımcısı", "GPU driver helper");
    public static string StartupCritOemService => T("OEM sistem servisi", "OEM system service");
    public static string StartupToggleProofFormat(string sourceLabel, string name, string stateText) => T(
        $"Başlangıç ({sourceLabel}) — {name}: {stateText}",
        $"Startup ({sourceLabel}) — {name}: {stateText}");
    public static string GameGpuProofFormat(string gameTitle, string exeFileName) => T(
        $"{gameTitle} ({exeFileName}): GpuPreference=2 (Yüksek Performans dGPU)",
        $"{gameTitle} ({exeFileName}): GpuPreference=2 (High Performance dGPU)");

    // Service & Power Native Labels
    public static string ServiceStartAutomatic => T("Otomatik (2)", "Automatic (2)");
    public static string ServiceStartManual => T("Elle (3)", "Manual (3)");
    public static string ServiceStartDisabled => T("Devre Dışı (4)", "Disabled (4)");
    public static string ServiceNotInstalled => T("Kurulu değil", "Not installed");
    public static string ServicePreservedSuffix => T(" (Korunur)", " (Preserved)");
    public static string PowerOverlayDefaultBalanced => T("Varsayılan (Dengeli)", "Default (Balanced)");
    public static string PowerOverlayBestEfficiency => T("En İyi Güç Verimliliği", "Best Power Efficiency");
    public static string PowerOverlayBalanced => T("Dengeli", "Balanced");
    public static string PowerOverlayBestPerformance => T("En İyi Performans", "Best Performance");
    public static string PowerSchemeBalanced => T("Dengeli", "Balanced");
    public static string PowerSchemeHighPerformance => T("Yüksek Performans", "High Performance");
    public static string PowerSchemePowerSaver => T("Güç Tasarrufu", "Power Saver");
    public static string PowerSchemeUltimatePerformance => T("Nihai Performans", "Ultimate Performance");
    public static string PowerSchemeUnknown => T("Bilinmiyor", "Unknown");

    public static string ScheduledTaskStatusReady => T("Hazır", "Ready");
    public static string ScheduledTaskStatusRunning => T("Çalışıyor", "Running");
    public static string ScheduledTaskStatusDisabled => T("Devre Dışı", "Disabled");
    public static string ScheduledTaskStatusQueued => T("Kuyruğa Alındı", "Queued");
    public static string ScheduledTaskStatusUnknown => T("Bilinmiyor", "Unknown");

    // Salt-Okunur MSI Mode Teşhisi (B5)
    public static string MsiTitle => T("MSI Mode Teşhisi", "MSI Mode Diagnostics");
    public static string MsiReadOnlyBadge => T("Salt-Okunur", "Read-Only");
    public static string MsiSubtitle => T(
        "Ekran kartı, ağ, ses, depolama ve USB denetleyicilerinin kesme modu durumunu kayıt defterine dokunmadan gösterir.",
        "Displays interrupt mode status for GPU, network, audio, storage, and USB controllers without touching the registry.");
    public static string MsiRefreshButton => T("Yenile", "Refresh");
    public static string MsiEmpty => T("Uyumlu PCIe kesme kaydı bulunamadı.", "No compatible PCIe interrupt entries found.");
    public static string MsiStateEnabled => T("MSI Etkin", "MSI Enabled");
    public static string MsiStateLineBased => T("Klasik (Line-Based)", "Line-Based");
    public static string MsiStateUnknown => T("Tanımsız", "Not Configured");
    public static string MsiPriorityLow => T("Düşük", "Low");
    public static string MsiPriorityNormal => T("Normal", "Normal");
    public static string MsiPriorityHigh => T("Yüksek", "High");
    public static string MsiPriorityDefault => T("Varsayılan", "Default");

    // Yedekler Sekmesi
    public static string BackupsTitle => T("Yedekler ve Geri Al", "Backups & Restore");
    public static string BackupsRestoreSelected => T("Seçili Yedeği Geri Yükle", "Restore Selected");
    public static string BackupsRestoreAll => T("Tümünü Eski Haline Döndür", "Restore All to Original");
    public static string BackupsEmpty => T(
        "Kayıtlı yedek yok. Bir optimizasyon uygulandığında önceki sistem değerleri buraya otomatik kaydedilir.",
        "No backups saved yet. Previous system values are automatically backed up here before any change.");
    public static string BackupsPreviewEmpty => T("Yedek Önizlemesi (Kayıtlı yedek yok)", "Backup Preview (No backups)");
    public static string BackupsPreviewSelect => T("Yedek Önizlemesi (Listeden bir yedek seçin)", "Backup Preview (Select a backup from the list)");
    public static string BackupsSelectFirstToast => T("Önce listeden bir yedek seçin.", "Select a backup from the list first.");
    public static string BackupsDefaultPathLabel => @"%LOCALAPPDATA%\TrueTick\Backups";
    public static string BackupsDiffBackupLabel => T("Yedek: ", "Backup: ");
    public static string BackupsDiffLiveLabel => T("  |  Canlı: ", "  |  Live: ");

    // Biçimlendiriciler
    public static string StatusLogFormat(int count) => T($"Günlük ({count})", $"Log ({count})");
    public static string BaselineProgressFormat(int ready, int total) => T($"Temel Ayarlar: {ready} / {total} Aktif", $"Core Tweaks: {ready} / {total} Active");
    public static string StatusSummaryFormat(int ready, int total) => T(
        $"Temel Ayarlar: {ready} / {total} aktif • Ayrıntı ve etki için ⓘ simgesine tıklayın",
        $"Core Tweaks: {ready} / {total} active • Click ⓘ for details and impact");
    public static string StatusDriftCountFormat(int count) => T(
        $"{count} ayar değişmiş",
        $"{count} {Plural(count, "setting", "settings")} changed");
    public static string TierPillFormat(string label, int count) => $"{label} ({count})";
    public static string ApplyRecommendedCountFormat(int count) => T($"Önerilenleri Uygula ({count})", $"Apply Recommended ({count})");
    public static string PostActionRebootFormat(int count) => T(
        $"{count} ayar uygulandı • Tam etki için yeniden başlatma gerekiyor",
        $"{count} {Plural(count, "change", "changes")} applied • Restart required for full effect");
    public static string PostActionImmediateFormat(int count) => T(
        $"{count} ayar uygulandı • Değişiklik hemen etkinleşti",
        $"{count} {Plural(count, "change", "changes")} applied • Active immediately");
    public static string ProofModalTitleFormat(int count) => T(
        $"Değişiklik Özeti (Öncesi → Sonrası • {count} değişiklik)",
        $"Change Summary (Before → After • {count} {Plural(count, "change", "changes")})");
    public static string BackupsPreviewHeaderFormat(string title, int count) => T(
        $"Yedek Önizlemesi: {title} ({count} kayıt)",
        $"Backup Preview: {title} ({count} {Plural(count, "entry", "entries")})");
    public static string BackupsRowMetaFormat(int count, DateTime createdAt) => T(
        $"{count} kayıt • {createdAt:dd.MM.yyyy HH:mm}",
        $"{count} {Plural(count, "entry", "entries")} • {createdAt:yyyy-MM-dd HH:mm}");
    public static string UnexpectedErrorToastFormat(string message) => T(
        $"İşlem sırasında beklenmeyen hata: {message}",
        $"Unexpected error during operation: {message}");
    public static string RestartFailedToastFormat(string message) => T(
        $"Yeniden başlatma başlatılamadı: {message}",
        $"Failed to initiate restart: {message}");

    public static string CrossAccountHkcuBlockedMessage(string moduleTitle) => T(
        $"'{moduleTitle}' farklı yönetici hesabı nedeniyle kilitli. Kullanıcı profili ayarlarını değiştirmek için TrueTick'i kendi hesabınızla çalıştırın.",
        $"'{moduleTitle}' is locked due to cross-account elevation. Run TrueTick under your own account to modify user-profile settings.");

    public static string BriefingHeadlineAttention(int shownCount, int totalCount) => T(
        totalCount > shownCount
            ? $"Bu sistem için öne çıkan {shownCount} öncelikli adım (toplam {totalCount} bulgu)"
            : $"Bu sistem için {shownCount} öncelikli adım",
        totalCount > shownCount
            ? $"Top {shownCount} priority {Plural(shownCount, "step", "steps")} for this PC ({totalCount} total {Plural(totalCount, "finding", "findings")})"
            : $"{shownCount} priority {Plural(shownCount, "step", "steps")} for this PC");

    public static string BriefingSummaryOptimal(string deviceType, int ready, int total) => T(
        $"{deviceType} • Temel Ayarlar {ready}/{total} aktif • Kritik darboğaz tespit edilmedi.",
        $"{ModuleLocalization.TranslateDeviceTypeLabel(deviceType)} • Core Tweaks {ready}/{total} active • No critical bottlenecks detected.");

    public static string BriefingSummaryAttention(string deviceType, bool isOnBattery, int ready, int total)
    {
        bool alreadyHasBattery = !string.IsNullOrWhiteSpace(deviceType)
            && (deviceType.Contains("Pilde", StringComparison.OrdinalIgnoreCase)
                || deviceType.Contains("Battery", StringComparison.OrdinalIgnoreCase));
        bool appendBattery = isOnBattery && !alreadyHasBattery;

        return T(
            appendBattery
                ? $"{deviceType} (Pilde) • Temel Ayarlar {ready}/{total} aktif • Öncelikli öneriler aşağıda listelendi."
                : $"{deviceType} • Temel Ayarlar {ready}/{total} aktif • Öncelikli öneriler aşağıda listelendi.",
            appendBattery
                ? $"{ModuleLocalization.TranslateDeviceTypeLabel(deviceType)} (On Battery) • Core Tweaks {ready}/{total} active • Priority steps below."
                : $"{ModuleLocalization.TranslateDeviceTypeLabel(deviceType)} • Core Tweaks {ready}/{total} active • Priority steps below.");
    }

    public static string BriefingDisplayUnderclockTitle(string friendlyName) => T(
        $"Ekran düşük yenileme hızında: {friendlyName}",
        $"Display running below max refresh rate: {friendlyName}");

    public static string BriefingDisplayUnderclockDetail(int currentHz, int maxHz) => T(
        $"Şu an {currentHz} Hz çalışıyor; ekran {maxHz} Hz destekliyor. Tek tıkla uygulanır, 15 sn içinde onaylanmazsa otomatik geri döner.",
        $"Currently at {currentHz} Hz; supports up to {maxHz} Hz. Applies in one click and auto-reverts if not confirmed within 15s.");

    public static string BriefingDisplayFixAction(int maxHz) => T($"{maxHz} Hz Yap", $"Set {maxHz} Hz");

    public static string BriefingDriftTitle(int count) => T(
        $"{count} kayıtlı ayar varsayılana dönmüş",
        $"{count} backed-up {Plural(count, "setting", "settings")} reverted to default");

    public static string BriefingImprovableTitle(int count) => T(
        $"{count} önerilen optimizasyon uygulanabilir",
        $"{count} recommended {Plural(count, "optimization", "optimizations")} ready to apply");

    public static string NotNeededSectionHeaderFormat(int count) => T($"Bu sistemde gerek yok ({count})", $"Not needed on this PC ({count})");

    public static string OverviewScanMetaFormat(DateTime scannedAt, long elapsedMs) => T(
        $"Son tarama: {scannedAt:HH:mm:ss} ({elapsedMs} ms)",
        $"Last scan: {scannedAt:HH:mm:ss} ({elapsedMs} ms)");

    public static string OverviewCpuCoresLineFormat(int physical, int logical, string topology) => T(
        $"{physical} fiziksel çekirdek • {logical} iş parçacığı • {topology}",
        $"{physical} physical cores • {logical} threads • {ModuleLocalization.TranslateTopologyLabel(topology)}");

    public static string OverviewCpuBadgeFormat(int physical, int logical) => T(
        $"{physical} çekirdek / {logical} iş parçacığı",
        $"{physical} cores / {logical} threads");

    public static string OverviewDiskSpaceFormat(double freeGb, double totalGb, int usedPct) => T(
        $"{FormatDecimal(freeGb, "0.#")} / {FormatDecimal(totalGb, "0.#")} GB boş (%{usedPct} dolu)",
        $"{FormatDecimal(freeGb, "0.#")} / {FormatDecimal(totalGb, "0.#")} GB free ({usedPct}% used)");

    public static string OverviewDevicePowerFormat(string deviceType, string powerScheme) => T(
        $"{deviceType} • Güç: {powerScheme}",
        $"{ModuleLocalization.TranslateDeviceTypeLabel(deviceType)} • Power: {powerScheme}");

    public static string OverviewUptimeFormat(string uptimeFormatted) => T(
        $"Açık: {uptimeFormatted}",
        $"Up: {ModuleLocalization.TranslateUptime(uptimeFormatted)}");

    public static string OverviewStartupCountFormat(int count) => T(
        $"Başlangıç: {count}",
        $"Startup: {count}");

    public static string HzConfirmDialogBodyFormat(string friendlyName, int prevHz, int targetHz) => T(
        $"{friendlyName} yenileme hızı {prevHz} Hz → {targetHz} Hz olarak değiştirildi.\n\nGörüntü net ve kararlı görünüyorsa bu değişikliği koruyun.",
        $"{friendlyName} refresh rate changed from {prevHz} Hz to {targetHz} Hz.\n\nKeep this change if the display looks clear and stable.");

    public static string HzConfirmCountdownFormat(int remainingSeconds) => T(
        $"{remainingSeconds} saniye içinde onaylamazsanız eski yenileme hızına otomatik dönülecek.",
        $"Reverting automatically to the previous refresh rate in {remainingSeconds} {Plural(remainingSeconds, "second", "seconds")} if not confirmed.");

    public static string HzAlreadyMaxFormat(int currentHz) => T(
        $"Ekran zaten mevcut çözünürlükteki en yüksek yenileme hızında ({currentHz} Hz).",
        $"Display is already at its highest refresh rate for this resolution ({currentHz} Hz).");

    public static string HzTestFailedFormat(int targetHz) => T(
        $"Görüntü sürücüsü {targetHz} Hz modunu test aşamasında reddetti; değişiklik yapılmadı.",
        $"Display driver rejected {targetHz} Hz during validation; no changes were made.");

    public static string HzApplyFailedFormat(int targetHz) => T(
        $"Ekran {targetHz} Hz moduna geçirilemedi; mevcut ayar korundu.",
        $"Could not switch display to {targetHz} Hz; current setting preserved.");

    public static string HzPersistFailedRevertedFormat(int previousHz) => T(
        $"Kalıcı kayıt başarısız oldu; ekran {previousHz} Hz moduna geri döndürüldü.",
        $"Failed to persist display mode; reverted back to {previousHz} Hz.");

    public static string HzConfirmedFormat(int prevHz, int targetHz) => T(
        $"Yenileme hızı {prevHz} Hz → {targetHz} Hz olarak kalıcı uygulandı ve yedeklendi.",
        $"Refresh rate permanently updated ({prevHz} Hz → {targetHz} Hz) and backed up.");

    public static string HzTimedOutRevertedFormat(int previousHz) => T(
        $"15 saniye içinde onay verilmedi; ekran otomatik olarak {previousHz} Hz moduna döndürüldü.",
        $"No confirmation received within 15 seconds; automatically reverted to {previousHz} Hz.");

    public static string HzCancelledRevertedFormat(int previousHz) => T(
        $"İşlem iptal edildi; ekran {previousHz} Hz moduna geri döndürüldü.",
        $"Cancelled; display reverted to {previousHz} Hz.");

    public static string ReadinessPowerOkFormat(string schemeName) => T(
        $"Prizde • Güç planı: {schemeName}",
        $"On AC power • Power plan: {schemeName}");

    public static string ReadinessHzOkFormat(int currentHz) => T(
        $"Panel en yüksek hızında çalışıyor ({currentHz} Hz).",
        $"Display is running at maximum refresh rate ({currentHz} Hz).");

    public static string ReadinessHzUnderclockedFormat(int currentHz, int maxHz) => T(
        $"Ekran şu an {currentHz} Hz; {maxHz} Hz destekliyor (15 sn onaylı düzeltme hazır).",
        $"Display is at {currentHz} Hz; supports {maxHz} Hz (15s confirmed fix ready).");

    public static string ReadinessHzBatteryFormat(int currentHz, int maxHz) => T(
        $"Pilde {currentHz} Hz (maks. {maxHz} Hz) — pilde otomatik Hz değişikliği gösterilmez.",
        $"On battery at {currentHz} Hz (max {maxHz} Hz) — auto refresh fix is hidden on battery.");

    public static string ReadinessGpuAssignedFormat(string gameTitle) => T(
        $"{gameTitle} için Yüksek Performans GPU tercihi etkin.",
        $"High Performance GPU preference is active for {gameTitle}.");

    public static string ReadinessGpuNotAssignedFormat(string gameTitle) => T(
        $"{gameTitle} için henüz Yüksek Performans GPU tercihi atanmamış.",
        $"High Performance GPU preference is not yet assigned for {gameTitle}.");

    public static string ReadinessGpuExeMissingFormat(string gameTitle) => T(
        $"{gameTitle} için ana .exe dosyası henüz doğrulanmadı.",
        $"Main .exe has not been verified yet for {gameTitle}.");

    public static string ReadinessOverlayDetectedFormat(int count, string names) => T(
        $"{count} katman destekli açık uygulama: {names} (katman özelliği açık olmayabilir).",
        $"{count} running overlay-capable {Plural(count, "app", "apps")}: {names} (overlay feature may be off).");

    public static string ReadinessCloudActiveFormat(string names) => T(
        $"Çalışıyor: {names} (maç sırasında duraklatılabilir).",
        $"Running: {names} (can be paused during matches).");

    public static string ReadinessSummaryFormat(int okCount, int totalCount, long elapsedMs) => T(
        $"{okCount}/{totalCount} kriter uygun • {elapsedMs} ms (salt-okunur)",
        $"{okCount}/{totalCount} checks optimal • {elapsedMs} ms (read-only)");

    public static string GameLibraryCountFormat(int count) => T(
        count == 0 ? "Kurulu oyun yok" : $"{count} oyun bulundu",
        count == 0 ? "No installed games" : $"{count} {Plural(count, "game", "games")} found");

    public static string GameGpuAlreadyHighPerfFormat(string gameTitle) => T(
        $"{gameTitle} zaten Yüksek Performans GPU olarak ayarlı.",
        $"{gameTitle} is already set to High Performance GPU.");

    public static string GameGpuAppliedFormat(string gameTitle) => T(
        $"{gameTitle} Yüksek Performans GPU olarak ayarlandı ve yedeklendi.",
        $"{gameTitle} set to High Performance GPU and backed up.");

    public static string GameGpuRevertedFormat(string gameTitle) => T(
        $"{gameTitle} GPU tercihi Windows varsayılanına döndürüldü.",
        $"{gameTitle} GPU preference restored to Windows default.");

    public static string GameManualAddedFormat(string gameTitle) => T(
        $"{gameTitle} oyun listesine eklendi.",
        $"{gameTitle} added to the game list.");

    public static string GameExeConfirmedFormat(string gameTitle, string exeName) => T(
        $"{gameTitle} ana dosyası doğrulandı: {exeName}",
        $"{gameTitle} main executable verified: {exeName}");

    // B5 Biçimlendiriciler
    public static string StartupCriticalProtectedMessage(string name, string reason) => T(
        $"'{name}' kritik sistem/sürücü bileşeni ({reason}) olduğu için korunur ve kapatılamaz.",
        $"'{name}' is protected as a critical system/driver component ({reason}) and cannot be disabled.");

    public static string StartupAdminRequiredMessage(string name) => T(
        $"'{name}' makine düzeyi başlangıç girdisini değiştirmek için Yönetici yetkisi gerekir.",
        $"Administrator privileges are required to modify machine-level startup entry '{name}'.");

    public static string StartupToggleSuccessFormat(string name, string stateText) => T(
        $"{name} başlangıç durumu güncellendi ve yedeklendi: {stateText}.",
        $"{name} startup state updated and backed up: {stateText}.");

    public static string StartupSummaryCountFormat(int enabledCount, int totalCount) => T(
        $"{enabledCount} etkin / {totalCount} toplam",
        $"{enabledCount} enabled / {totalCount} total");

    public static string HealthDeepVerifyRunningFormat(int percent) => T(
        $"Salt-okunur sistem dosyası doğrulaması sürüyor... %{percent}",
        $"Read-only system file verification running... {percent}%");

    public static string HealthRepairDismStepFormat(int percent) => T(
        $"Adım 1/2 — Bileşen deposu onarılıyor (iptal kilitli)... %{percent}",
        $"Step 1/2 — Repairing component store (cancel locked)... {percent}%");

    public static string HealthRepairSfcStepFormat(int percent) => T(
        $"Adım 2/2 — Sistem dosyaları onarılıyor (iptal kilitli)... %{percent}",
        $"Step 2/2 — Repairing system files (cancel locked)... {percent}%");

    public static string HealthCommandFailedFormat(int exitCode) => T(
        $"Kontrol komutu hata koduyla sonlandı (kod={exitCode}).",
        $"Verification command exited with error code ({exitCode}).");

    public static string HealthRepairDismOkSfc1 => T(
        "Bileşen deposu onarıldı (DISM=0), ancak bazı sistem dosyaları yeniden başlatma veya ek doğrulama gerektiriyor (SFC=1). Bilgisayarı yeniden başlatıp doğrulamayı tekrarlayın.",
        "Component store was repaired (DISM=0), but some system files require a reboot or follow-up check (SFC=1). Restart your PC and run verification again.");

    public static string HealthRepairRebootRequiredFormat(int dismCode, int sfcCode) => T(
        $"Onarım uygulandı; bekleyen sistem değişikliklerinin tamamlanması için yeniden başlatma gerekiyor (DISM={dismCode}, SFC={sfcCode}).",
        $"Repair applied; a reboot is required to complete pending system changes (DISM={dismCode}, SFC={sfcCode}).");

    public static string HealthRepairDismOkSfcFailedFormat(int sfcCode) => T(
        $"Bileşen deposu onarıldı (DISM=0), ancak sistem dosyası taraması uyarı/hata kodu döndürdü (SFC={sfcCode}). Yeniden başlatma sonrası tekrar doğrulayın veya CBS.log'u inceleyin.",
        $"Component store was repaired (DISM=0), but system file scan returned a warning/error code (SFC={sfcCode}). Reboot and verify again or check CBS.log.");

    public static string HealthRepairPartialOrFailedFormat(int dismCode, int sfcCode) => T(
        $"Onarım tamamlandı ancak uyarı/hata kodu döndü (DISM={dismCode}, SFC={sfcCode}).",
        $"Repair finished with warning/error codes (DISM={dismCode}, SFC={sfcCode}).");

    public static string MsiSummaryCountFormat(int msiEnabledCount, int totalCount) => T(
        $"{msiEnabledCount}/{totalCount} aygıtta MSI etkin",
        $"MSI enabled on {msiEnabledCount}/{totalCount} {Plural(totalCount, "device", "devices")}");

    // B6 Biçimlendiriciler
    public static string LabMouseCountdownFormat(int remainingSeconds) => T(
        $"Ölçülüyor... ({remainingSeconds} sn) — Fareyi hareket ettirin",
        $"Measuring... ({remainingSeconds}s) — Keep moving mouse");

    public static string LabMouseResultFormat(double measuredHz, int stdHz, double avgMs, double jitterMs, int samples) => T(
        $"~{FormatDecimal(measuredHz, "0.#")} Hz (≈ {stdHz} Hz) • Ortalama: {FormatDecimal(avgMs, "0.###")} ms • Jitter: ±{FormatDecimal(jitterMs, "0.###")} ms • {samples} örnek",
        $"~{FormatDecimal(measuredHz, "0.#")} Hz (≈ {stdHz} Hz) • Avg: {FormatDecimal(avgMs, "0.###")} ms • Jitter: ±{FormatDecimal(jitterMs, "0.###")} ms • {samples} {Plural(samples, "sample", "samples")}");

    public static string LabMouseInsufficientSamples => T(
        "Yeterli fare hareketi yakalanamadı; test sırasında fareyi pencere içinde hareket ettirin.",
        "Not enough mouse movement captured; move your mouse across this window during the test.");

    public static string LabMouseRegisterFailedFormat(int win32Error) => win32Error > 0
        ? T(
            $"Raw Input fare dinleyicisi kaydedilemedi (Win32 hata kodu: {win32Error}).",
            $"Could not register Raw Input mouse listener (Win32 error: {win32Error}).")
        : T(
            "Raw Input fare dinleyicisi pencereye kaydedilemedi.",
            "Could not register Raw Input mouse listener for this window.");

    public static string LabTimerResultFormat(double currentMs, double maxMs, double minMs, DateTime measuredAt = default)
    {
        string core = T(
            $"Güncel: {FormatDecimal(currentMs, "0.###")} ms • En İnce: {FormatDecimal(maxMs, "0.###")} ms • En Kaba: {FormatDecimal(minMs, "0.###")} ms",
            $"Current: {FormatDecimal(currentMs, "0.###")} ms • Finest: {FormatDecimal(maxMs, "0.###")} ms • Coarsest: {FormatDecimal(minMs, "0.###")} ms");
        return measuredAt != default ? $"{core} • {measuredAt:HH:mm:ss}" : core;
    }

    public static string LabGatewayResultFormat(string ip, double avgMs, double minMs, double maxMs, double jitterMs, double lossPct) => T(
        $"Modem ({ip}) • Ort: {FormatDecimal(avgMs, "0.##")} ms (Min {FormatDecimal(minMs, "0.##")} / Maks {FormatDecimal(maxMs, "0.##")}) • Jitter: ±{FormatDecimal(jitterMs, "0.##")} ms • Kayıp: %{FormatDecimal(lossPct, "0.#")}",
        $"Gateway ({ip}) • Avg: {FormatDecimal(avgMs, "0.##")} ms (Min {FormatDecimal(minMs, "0.##")} / Max {FormatDecimal(maxMs, "0.##")}) • Jitter: ±{FormatDecimal(jitterMs, "0.##")} ms • Loss: {FormatDecimal(lossPct, "0.#")}%");

    public static string ProofReBarEnabledFormat(string barSizeText) => T(
        $"Açık ({barSizeText} BAR)",
        $"Enabled ({barSizeText} BAR)");

    public static string ProofReBarDisabledFormat(long barMb) => T(
        $"Kapalı ({barMb} MB BAR)",
        $"Disabled ({barMb} MB BAR)");

    // v1.3.0 Faz 2 UI: Dry-Run, Diff Copy, DirectX 3-Flag, Diagnostics, 5-Category Cleanup, Per-Module Revert
    public static string DetailCopyDiffButton => T("Farkı Kopyala", "Copy Diff");
    public static string CopiedCheckLabel => T("✓ Kopyalandı", "✓ Copied");
    public static string OverviewHardwareCardTitle => T("Donanım", "Hardware");
    public static string OverviewCoreTweaksTitle => T("Temel Ayarlar", "Core Tweaks");
    public static string OverviewBatteryHealthFormat(int pct, int cycles) => cycles > 0
        ? T($"Pil Sağlığı: %{pct} ({cycles} döngü)", $"Battery Health: {pct}% ({cycles} cycles)")
        : T($"Pil Sağlığı: %{pct}", $"Battery Health: {pct}%");

    public static string TierDirectXLabel => T("Oyun Bazlı DirectX", "Per-Game DirectX");
    public static string TierDirectXGuidance => T(
        "Her oyun için harici GPU, pencereli Flip modeli ve AutoHDR bayraklarını atomik yedekle yönetir.",
        "Manage discrete GPU, windowed Flip optimization, and AutoHDR flags per game with atomic backups.");
    public static string DirectXFlagDgpu => T("Yüksek Perf. GPU", "High-Perf GPU");
    public static string DirectXFlagFlip => T("Pencereli Flip", "Windowed Flip");
    public static string DirectXFlagAutoHdr => T("AutoHDR", "AutoHDR");
    public static string DirectXStateDefault => T("Varsayılan", "Default");
    public static string DirectXStateOn => T("Açık", "On");
    public static string DirectXStateOff => T("Kapalı", "Off");
    public static string DirectXExeConfirmTitle => T("Oyun Ana Dosyası Onayı", "Confirm Game Executable");
    public static string DirectXExeConfirmBodyFormat(string title, string exeName) => T(
        $"'{title}' için algılanan ana dosya '{exeName}'. Bu dosyaya DirectX bayrağı yazılsın mı?",
        $"Detected executable for '{title}' is '{exeName}'. Apply DirectX flag to this executable?");

    // Ortak Dry-Run Fark Önizleme Modalı
    public static string DryRunDefaultTitle => T("Değişiklik Önizlemesi", "Change Preview");
    public static string DryRunSubtitle => T(
        "Henüz hiçbir kayıt veya sistem ayarı değiştirilmedi. Aşağıdaki farkları inceleyip onaylayın.",
        "No registry keys or system settings have been modified yet. Review the changes below before applying.");
    public static string DryRunSummaryToApplyFormat(int count) => T($"Uygulanacak: {count}", $"To Apply: {count}");
    public static string DryRunSummaryAlreadyActiveFormat(int count) => T($"Zaten Aktif: {count}", $"Already Active: {count}");
    public static string DryRunSummaryNotApplicableFormat(int count) => T($"Bu donanımda gerek yok: {count}", $"Not needed on this PC: {count}");
    public static string DryRunSummaryLockedFormat(int count) => T($"Kilitli: {count}", $"Locked: {count}");
    public static string DryRunConfirmApplyButton => T("Onayla ve Uygula", "Confirm & Apply");
    public static string DryRunNoChangesNotice => T(
        "Uygulanacak yeni bir değişiklik bulunmuyor; tüm uygun ayarlar zaten aktif.",
        "No new changes to apply; all eligible settings are already active.");

    // Tanılama Sekmesi (3 Segment — %100 Salt-Okunur, On-Demand)
    public static string DiagnosticsTitle => T("Tanılama", "Diagnostics");
    public static string DiagnosticsSubtitle => T(
        "Salt-okunur ve isteğe bağlı ölçümler — açılışta çalışmaz, kayıt veya sürücü değiştirmez, sıfır ağ çağrısı.",
        "Read-only, on-demand diagnostics — never runs at startup, modifies no settings, zero network calls.");
    public static string DiagSubTabLatencyHardware => T("Gecikme ve Donanım", "Latency & Hardware");
    public static string DiagSubTabEventDriver => T("Olay ve Sürücü", "Events & Drivers");
    public static string DiagSubTabMsi => T("PCIe MSI Mode", "PCIe MSI Mode");

    public static string DiagTimerJitterTitle => T("Zamanlayıcı Sapması (5 sn)", "Timer Jitter (5s)");
    public static string DiagTimerJitterDesc => T(
        "Yüksek çözünürlüklü 1 ms hedef zamanlayıcı uyanma sapmasını (p50 / p95 / p99) ölçer.",
        "Measures high-resolution 1 ms waitable timer wakeup overshoot (p50 / p95 / p99).");
    public static string DiagTimerStartButton => T("5 sn Ölçümü Başlat", "Start 5s Test");
    public static string DiagTimerRunningButton => T("Ölçülüyor...", "Measuring...");
    public static string DiagTimerIdleHint => T(
        "Henüz ölçüm yapılmadı. Başlat'a tıklayarak 5 saniyelik zamanlayıcı kararlılığını ölçün.",
        "No measurement yet. Click Start to measure 5-second timer stability.");
    public static string DiagTimerProgressFormat(double elapsed, double total, double p50, double p95) => T(
        $"Ölçülüyor: {FormatDecimal(elapsed, "0.0")} / {FormatDecimal(total, "0")} sn • p50: {FormatDecimal(p50, "0.###")} ms • p95: {FormatDecimal(p95, "0.###")} ms",
        $"Measuring: {FormatDecimal(elapsed, "0.0")} / {FormatDecimal(total, "0")}s • p50: {FormatDecimal(p50, "0.###")} ms • p95: {FormatDecimal(p95, "0.###")} ms");
    public static string DiagTimerResultFormat(double p50, double p95, double p99, double max, int samples) => T(
        $"p50: {FormatDecimal(p50, "0.###")} ms • p95: {FormatDecimal(p95, "0.###")} ms • p99: {FormatDecimal(p99, "0.###")} ms • Maks: {FormatDecimal(max, "0.###")} ms ({samples} örnek)",
        $"p50: {FormatDecimal(p50, "0.###")} ms • p95: {FormatDecimal(p95, "0.###")} ms • p99: {FormatDecimal(p99, "0.###")} ms • Max: {FormatDecimal(max, "0.###")} ms ({samples} samples)");

    public static string DiagPinBaselineButton => T("Referans Al", "Pin Baseline");
    public static string DiagClearBaselineButton => T("Referansı Sil", "Clear Baseline");
    public static string DiagBaselinePinnedFormat(string metric) => T($"Referans: {metric}", $"Baseline: {metric}");
    public static string DiagDeltaNeutral => T("Fark gürültü eşiği içinde (< 0,05 ms)", "Within noise deadband (< 0.05 ms)");
    public static string DiagDeltaImprovedFormat(double deltaMs) => T(
        $"Referansa göre iyileşti ({FormatDecimal(deltaMs, "+0.###;-0.###;0")} ms)",
        $"Improved vs baseline ({FormatDecimal(deltaMs, "+0.###;-0.###;0")} ms)");
    public static string DiagDeltaWorseFormat(double deltaMs) => T(
        $"Referansa göre arttı ({FormatDecimal(deltaMs, "+0.###;-0.###;0")} ms)",
        $"Higher than baseline ({FormatDecimal(deltaMs, "+0.###;-0.###;0")} ms)");

    public static string DiagEventScanButton => T("30 Günlük Taramayı Başlat", "Scan Last 30 Days");
    public static string DiagEventScanningButton => T("Taranıyor...", "Scanning...");
    public static string DiagEventIdleHint => T(
        "Olay Günlüğü açılışta taranmaz. WHEA, GPU TDR, Kernel-Power 41 ve BugCheck kayıtlarını görmek için taramayı başlatın.",
        "Event Log is never scanned at startup. Click Scan to inspect WHEA, GPU TDR, Kernel-Power 41, and BugCheck entries.");
    public static string DiagEventCleanHint => T(
        "Son 30 günde kritik donanım, GPU sürücü sıfırlaması veya mavi ekran olayı bulunmadı.",
        "No critical hardware, GPU driver reset, or BSOD events found in the last 30 days.");
    public static string DiagEventHeader => T("Kritik Sistem Olayları (Son 30 Gün)", "Critical System Events (Last 30 Days)");
    public static string DiagDriversHeader => T("Aktif Sürücü Yaşı ve Çakışan Yazılımlar", "Active Driver Age & Conflicting Suites");
    public static string DiagDriverAgeDaysFormat(int days) => T($"{days} gün önce", $"{days} days ago");
    public static string DiagDriverOldBadge => T("Eski (>180 gün)", "Old (>180d)");
    public static string DiagMinidumpSummaryFormat(int count, DateTime? latest) => count > 0 && latest.HasValue
        ? T($"Minidump: {count} dosya (son: {latest.Value:dd.MM.yyyy HH:mm})", $"Minidump: {count} files (latest: {latest.Value:yyyy-MM-dd HH:mm})")
        : T("Minidump: 0 dosya", "Minidump: 0 files");
    public static string DiagMinidumpAdminOnly => T("Minidump: Yönetici gerekir", "Minidump: Admin required");
    public static string DiagConflictingNone => T("Çakışan ses veya OEM kontrol yazılımı algılanmadı.", "No conflicting audio or OEM control suites detected.");

    // Bakım Sekmesi (3 Segment + 5 Kategorili Temizlik + CBS Özeti)
    public static string MaintenanceSubTabCleanupRepair => T("Temizlik ve Onarım", "Cleanup & Repair");
    public static string TempCleanupHeader => T("Güvenli Geçici Dosya Temizliği (5 Kategori)", "Safe Temporary File Cleanup (5 Categories)");
    public static string TempCleanupProtectionBanner => T(
        "Shader önbellekleri, Prefetch, Windows Update ve aktif kayıt dosyaları korunur.",
        "Shader caches, Prefetch, Windows Update, and active capture files are protected.");
    public static string TempCleanupScanButton => T("Kategorileri Tara", "Scan Categories");
    public static string TempCleanupScanningButton => T("Taranıyor...", "Scanning...");
    public static string TempCleanupRunButton => T("Seçilenleri Temizle", "Clean Selected");
    public static string TempCleanupEmptyHint => T(
        "Temizlik kategorileri açılışta taranmaz. Güncel boyutları görmek için taramayı başlatın.",
        "Cleanup categories are not scanned at startup. Click Scan to inspect current sizes.");
    public static string TempCleanupNotScannedLabel => T("Taranmadı", "Not scanned");
    public static string TempCleanupSizeMetaFormat(int files, double mb, bool truncated) => truncated
        ? T($"{files}+ dosya • ≥ {FormatDecimal(mb, "0.#")} MB", $"{files}+ files • ≥ {FormatDecimal(mb, "0.#")} MB")
        : T($"{files} dosya • {FormatDecimal(mb, "0.#")} MB", $"{files} files • {FormatDecimal(mb, "0.#")} MB");
    public static string HealthCbsSummaryHeader => T("CBS.log Dosya Özeti (Salt-Okunur)", "CBS.log File Summary (Read-Only)");
    public static string HealthCbsSummaryCountsFormat(int repaired, int cannotRepair) => T(
        $"Onarılan: {repaired} • Onarılamayan: {cannotRepair}",
        $"Repaired: {repaired} • Unrepaired: {cannotRepair}");

    // Yedekler: Paket İçi Tek Modül Geri Alma
    public static string BackupsRevertSingleModuleButton => T("Bu Modülü Geri Al", "Revert This Module");
    public static string BackupsGroupOtherLabel => T("Genel Kayıtlar", "General Entries");

    // Faz 2.5B: Süreç -> Çizilerek Gelen Tik & Özet Sistem Durumu Kartı
    public static string OverviewScanUpToDateButton => T("Güncel", "Up to date");
    public static string OverviewRescanHoverButton => T("Yeniden Tara", "Rescan");
    public static string ScanDonePlainLabel => T("Tarandı", "Scanned");
    public static string OverviewNoOtherWarnings => T("Başka öncelikli uyarı yok", "No other priority warnings");
    public static string OverviewCopiedPlainLabel => T("Kopyalandı", "Copied");
    public static string OverviewSavedPlainLabel => T("Kaydedildi", "Saved");
    public static string OverviewSystemStatusTitle => T("Sistem Durumu", "System Status");
    public static string OverviewOpenDiagnosticsLink => T("Tanılama →", "Diagnostics →");
    public static string OverviewStatusOn => T("Açık", "On");
    public static string OverviewStatusOff => T("Kapalı", "Off");
    public static string OverviewStatusDefault => T("Varsayılan", "Default");
    public static string OverviewStatusForced => T("Zorlanmış", "Forced");
    public static string OverviewStatusUnknown => T("Bilinmiyor", "Unknown");
    public static string DiagTestDoneBadge => T("Tamamlandı", "Done");
    public static string BackupsRestoredDoneBadge => T("Geri Yüklendi", "Restored");

    /// <summary>
    /// Birim testlerinin doğrulayacağı temel metin anahtarları sözlüğü.
    /// </summary>
    public static IReadOnlyDictionary<string, string> GetCoreEntries() => new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [nameof(AppTitle)] = AppTitle,
        [nameof(TabOverview)] = TabOverview,
        [nameof(TabOptimizations)] = TabOptimizations,
        [nameof(TabDiagnostics)] = TabDiagnostics,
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
        [nameof(TierDirectXLabel)] = TierDirectXLabel,
        [nameof(ApplyRecommendedButton)] = ApplyRecommendedButton,
        [nameof(DiagnosticsTitle)] = DiagnosticsTitle,
        [nameof(DiagnosticsSubtitle)] = DiagnosticsSubtitle,
        [nameof(MaintenanceTitle)] = MaintenanceTitle,
        [nameof(MaintenanceSubtitle)] = MaintenanceSubtitle,
        [nameof(BackupsTitle)] = BackupsTitle,
        [nameof(BackupsRestoreSelected)] = BackupsRestoreSelected,
        [nameof(BackupsRestoreAll)] = BackupsRestoreAll
    };
}
