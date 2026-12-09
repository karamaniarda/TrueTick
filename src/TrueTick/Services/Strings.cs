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
    public const string OverviewNoFindings = "Kritik bulgu yok — sistem yapılandırması dengeli.";
    public const string OverviewReportCopiedToast = "Teşhis raporu panoya kopyalandı.";
    public const string OverviewReportCopiedLog = "Sistem teşhis raporu (Markdown) panoya kopyalandı.";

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

    // Oyun Sekmesi (B2 İskelet — B4/B6 için hazır)
    public const string GameTitle = "Oyun";
    public const string GameSubtitle = "Oyuna hazırlık kontrolü, kurulu oyun GPU tercihi ve ölçüm laboratuvarı bu sekmede yer alır.";
    public const string GameReadinessTitle = "Oyuna Hazır mı?";
    public const string GameReadinessDesc = "Şarj durumu, ekran yenileme hızı, oyun GPU tercihi, açık arayüz katmanları ve arka plan yüklerinin salt-okunur kontrolü.";
    public const string GameLibraryTitle = "Kurulu Oyunlar & GPU Tercihi";
    public const string GameLibraryDesc = "Yerel Steam, Epic, Riot, EA ve Battle.net taraması ile hibrit sistemlerde oyun bazlı yüksek performanslı GPU tercihi.";
    public const string GameLabTitle = "Oyun Laboratuvarı";
    public const string GameLabDesc = "Yalnızca TrueTick açıkken çalışan fare yoklama hızı testi, anlık zamanlayıcı çözünürlüğü ve yerel ağ geçidi gecikme ölçümü.";
    public const string GameSectionSoonBadge = "Yakında";
    public const string GameZeroBackgroundNote = "Tüm kontroller yalnızca TrueTick açıkken ve sıfır arka plan servisiyle çalışır.";

    // Bakım Sekmesi
    public const string MaintenanceTitle = "Bakım";
    public const string MaintenanceSubtitle = "Eski bozuk ayar onarımı ve oyun önbelleklerine dokunmayan güvenli geçici dosya temizliği.";
    public const string MaintenanceSectionTitle = "Bakım Modülleri";
    public const string MaintenanceEmpty = "Bakım modülü bulunamadı.";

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
