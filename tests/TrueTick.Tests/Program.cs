using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Text.Json;
using Microsoft.Win32;
using TrueTick.Services;
using TrueTick.Services.Modules;

namespace TrueTick.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static int Main(string[] args)
    {
        string testLogDir = Path.Combine(Path.GetTempPath(), $"TrueTickTestLogs_{Guid.NewGuid():N}");
        DiagnosticLog.OverrideDirectory = testLogDir;
        LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
        try
        {
            if (args is not null && args.Any(a => string.Equals(a, "--ci-live-hkcu", StringComparison.OrdinalIgnoreCase)))
            {
                RunTest("CI. İzole canlı HKCU\\Software\\TrueTick_CI_Test_<guid> yaz/doğrula/yedekle/geri-al/sil testi", TestCiLiveIsolatedHkcuBackupRestore);
                Console.WriteLine();
                Console.WriteLine($"CI LIVE HKCU: {_passed}/{_passed + _failed} PASS");
                return _failed == 0 ? 0 : 1;
            }
            return RunAllTests();
        }
        finally
        {
            DiagnosticLog.OverrideDirectory = null;
            try { if (Directory.Exists(testLogDir)) Directory.Delete(testLogDir, recursive: true); } catch { }
        }
    }

    private static int RunAllTests()
    {
        RunTest("1. Türkçe & İngilizce powercfg hex ayrıştırma (aralıklı çıktılar dahil)", Test1_PowerCfgMultilingual);
        RunTest("2. recommended_bundle içinden tekil modül Revert gerçek yedek eşleştirme", Test2_BundlePartialRevertMatch);
        RunTest("3. Sanal GPU, tek GPU ve gerçek hibrit GPU sınıflandırması", Test3_GpuClassification);
        RunTest("4. 3 katmanlı Intel Core Ultra + eksik PERFEPP1 güvenlik filtresi", Test4_ThreeTierCpuAndMissingPerfEpp1);
        RunTest("5. Ses yazılımı varken DisableSysFx AutoRecommended=false kuralı", Test5_AudioSuiteGuard);
        RunTest("6. Bozuk/eksik JSON yedek dosyası çökmeme testi", Test6_CorruptedBackupJson);
        RunTest("7. Markdown teşhis raporu gizlilik maskeleme kontrolü", Test7_MarkdownPrivacySanitization);
        RunTest("8. MigrateLegacyDataIfNeeded eski yedek göçü ve ezmeme koruması", Test8_LegacyBackupMigration);
        RunTest("9. RestoreAll kronolojik en eski orijinal değer birleştirme ve kısmi NVMe koruması", Test9_RestoreAllChronologicalConsolidation);
        RunTest("10. Jeton-korumalı UserGpuPreferences (mevcut bayrak korunumu + geri alma + eski sürüm tespiti)", Test10_UserGpuPreferencesTokenPreservation);
        RunTest("11. ActiveOverlayAcPowerScheme verimlilik kilidi tespiti ve hizalama mantığı", Test11_ActiveOverlayPowerSchemeLock);
        RunTest("12. Dual-CCD Ryzen X3D GameDVR koruması + HAGS VRAM >= 6 GB / <= 4 GB kuralı", Test12_X3DGameDvrAndHagsVramGuard);
        RunTest("13. Genişletilmiş BackupManager (tüm kayıt türleri + Service/Task/Json + atomik + aktif plan koruması)", Test13_ExtendedBackupManagerAndActivePlanGuard);
        RunTest("14. Kısa kullanıcı adı (Pro, AMD, Can) ile gizlilik maskeleme testi", Test14_ShortUsernamePrivacyMasking);
        RunTest("15. .truetick.json profil dışa/içe aktarma ve bozuk şema reddi", Test15_ProfileExportImportAndSchemaRejection);
        RunTest("16. Drift tespiti + Akıllı Darboğaz kuralları (Tek kanal RAM, Uptime > 5g, Pilde/Prizde 60Hz, VPN filtresi)", Test16_DriftAndSmartBottleneckRules);
        RunTest("17. Laptop PCIe x8/x4 + Masaüstü x8 kuralı, MPO-farkındalıklı Mixed-Hz ve 10/8/2 katman simetrisi", Test17_LaptopPcieMpoMixedHzAndTierSymmetry);
        RunTest("18. SafeTempCleanup \\.net\\ ve AppContext.BaseDirectory dışlama koruması", Test18_SafeTempCleanupDotNetAndBaseDirExclusion);
        RunTest("19. GpuPresentationHygiene DwmDvrEnabledV1 dokunmama + masaüstü AMD iGPU EnableUlps koruması", Test19_GpuPresentationHygieneNoDwmDvrAndDesktopAmdUlpsGuard);
        RunTest("20. HybridGpuRouting masaüstü (!IsLaptop) AutoRecommended=false + ConflictWarning koruması", Test20_HybridGpuRoutingDesktopGuard);
        RunTest("21. WinTelemetryEdgeGuard mevcut AllowTelemetry=0 korunma (0 -> 1 yükseltmeme)", Test21_WinTelemetryPreserveZeroValue);
        RunTest("22. DesktopCoreParkingOff homojen CPU (IsHetero=false) CPMINCORES1 atlama kuralı", Test22_DesktopCoreParkingHomogeneousSkipsCpMinCores1);
        RunTest("23. NvidiaFvSvcModule durum etiketi netliği (İyileştirilebilir / Aktif)", Test23_NvidiaFvSvcStateLabelClarity);
        RunTest("24. EthernetEeeGuard Intel NIC (EEELinkAdvertisement / ULPMode / ReduceSpeedOnPowerDown) eşleşmesi", Test24_EthernetEeeIntelNicKeysMatching);
        RunTest("25. BitLocker 5..8 Türkçe etiket eşlemesi ve lghub_agent ses yazılımı tespiti", Test25_BitLockerStatus5To8AndLgHubAudioDetection);
        RunTest("26. Sade kategori disiplini (7 tekil kategori) ve HybridGpuRouting kartında spesifik uygulama adı olmaması", Test26_PlainCategoriesAndNoAppNamesOnHybridGpuCard);
        RunTest("27. Akıllı kart sıralama (Pakette -> Manuel -> Aktif -> Gerekmez) ve Güvenli Temel ilerleme sayacı", Test27_SmartCardSortingAndSafeBaselineProgress);
        RunTest("28. Darboğaz kısayolları (display_mixed_hz / disk_full) ve Önerilenleri Uygula dinamik ipucu", Test28_BottleneckShortcutsAndRecommendedToolTip);
        RunTest("29. Servis gevşetme koruması (4 -> 3 engeli): Win11AiWidgetsBrake & OsServicesFastStartup", Test29_ServiceDisabledToManualPreservationGuard);
        RunTest("30. BackupManager yapılandırılmış hata günlüğü ve izole log rotasyonu", Test30_BackupManagerDiagnosticLoggingAndRotation);
        RunTest("31. AppInfo tek kaynak sürüm okuyucusu (+commit kırpma ve .csproj uyumu)", Test31_AppInfoSingleSourceVersion);
        RunTest("32. Güvenli yeniden başlatma komutu (/t 5 alt sınırı ve /a iptal)", Test32_SafeRestartCommandBuilder);
        RunTest("33. 4 durumlu StateLabel sözlüğü ve başlıklarda yasaklı jargon yokluğu", Test33_FourStateVocabularyAndTitleJargonGuard);
        RunTest("34. Tema hijyeni (sabit hex = 0, MessageBox = 0, 5 kademeli FontSize)", Test34_ThemeHygieneAndFontScaleGuard);
        RunTest("35. AppSession durum güncelleme, katman sıralama ve Changed olayı", Test35_AppSessionStateAndChangedEvent);
        RunTest("36. SafeAsync izole hata günlüğü, callback ve iptal yönetimi", Test36_SafeAsyncErrorLoggingAndCancellation);
        RunTest("37. Strings merkezi Türkçe metin tablosu bütünlüğü", Test37_StringsCoreKeysIntegrity);
        RunTest("38. TaskbarDa makine politikası (AllowNewsAndInterests=0) ve ACL atlamasında sahte drift koruması", Test38_TaskbarDaMachinePolicyAndNoFalseDrift);
        RunTest("39. Farklı-hesap HKCU kilidi ve --elevating --caller-sid / oturum SID koruması", Test39_CrossAccountElevationAndHkcuLock);
        RunTest("40. AdvisorEngine 3 öncelikli eylem sınırı, pilde Hz engeli ve Caution/NotNeeded ayrımı", Test40_AdvisorEngineBriefingAndCautionNotNeededSeparation);
        RunTest("41. 15 sn geri sayımlı tek tık Hz düzeltme (CDS_TEST, onay+yedek, iptal ve timeout otomatik geri dönüş)", Test41_DisplayRefreshConfirmationAndAutoRevert);
        RunTest("42. Küratörlü ~25 rekabetçi oyun bilinen-exe tablosu ve bilinmeyen oyun sezgisel fallback teyidi", Test42_KnownGameCatalogAndHeuristicFallback);
        RunTest("43. Steam/Epic/Riot yerel manifest ayrıştırıcıları ve izole elle .exe ekleme/onaylama", Test43_LocalStoreManifestParsersAndManualGames);
        RunTest("44. Hibrit oyun GPU tercihi (jeton korunumu, atomik yedek, tek GPU engeli, farklı-hesap kilidi)", Test44_HybridGameGpuPreferenceAndGuards);
        RunTest("45. Sıfır ağ/ICMP, sıfır eski vitrin (GameView/OverlayDetector) ve Process.Kill/OpenProcess yasağı", Test45_ZeroNetworkAndProcessSafetyGuards);
        RunTest("46. Başlangıç Denetçisi (StartupApproved yedekli kapat/aç, Kritik koruma, HKCU kilidi, salt-okunur Zamanlanmış Görevler)", Test46_StartupAuditorAndCriticalGuards);
        RunTest("47. Sistem Sağlığı (DISM/SFC 2 kademe, yalnızca /verifyonly iptal aktif, onarımda iptal kilitli + geri yükleme noktası)", Test47_SystemHealthAndVerifyOnlyCancelGuard);
        RunTest("48. Salt-okunur MSI Mode teşhisi ve B5 güvenlik / async void / yazma yasağı denetimi", Test48_MsiModeReadOnlyAndB5SafetyGuards);
        RunTest("49. Oyun-dışı Steam araçları (Wallpaper Engine 431960 vb.) tarama hariç tutma filtresi", Test49_NonGameSteamUtilitiesExcluded);
        RunTest("50. Tanılama ölçüm çekirdeği (fare polling/jitter, timer dönüşümü ve sıfır ağ çağrısı)", Test50_GameLabCoreAnalyzersAndLocalOnlyGuard);
        RunTest("51. B6 Deterministik kanıt (ReBAR/HPET/TRIM), karşılama geçişi, kapanış hatırlatma ve mikro animasyon koruması", Test51_DeterministicProofWelcomeAndMotionGuards);
        RunTest("52. Kalıcı TR/EN dil durumu (OS kültürüne göre ilk açılış, atomik kaydet/yükle, bozuk dosyada fallback, Loc bildirimi)", Test52_LocalizationPersistenceAndFallback);
        RunTest("53. TR/EN Strings tam kapsamı, XAML canlı Loc bağlama doğrulaması, 20 modül EN çevirisi ve EN Markdown raporu", Test53_BilingualStringsCompletenessAndXamlBindings);
        RunTest("54. Sistem Sağlığı: \\r akışı + UTF-16LE sfc çözümleme ve TR/EN zaman damgalı aşama günlüğü", Test54_SystemHealthCarriageReturnUtf16AndStageLog);
        RunTest("55. Kritik korumalar: onarım kapanış engeli, /verifyonly iptali, SafeTempCleanup & GameLibrary farklı-hesap kilidi ve Win11Ai ActiveElevation", Test55_CriticalCloseAndCrossAccountGuards);
        RunTest("56. Zenginleştirilmiş Markdown raporu: ezilmeyen ilk öneriler, birikimli uygulanan/geri alınanlar, 60 satır sınırı ve gizlilik maskesi (TR/EN)", Test56_EnrichedMarkdownReportHistoryAndPrivacy);
        RunTest("57. Genişletilmiş EN çeviri bütünlüğü (BitLocker, topoloji, bulgular, güç katmanı, servis, MSI, başlangıç, yedekler)", Test57_ExtendedEnglishLocalizationIntegrity);
        RunTest("58. Denetim düzeltmeleri: farklı-hesap revert + JsonFileEntries, EN IsHkcuLocked uyarısı, CP857 OEM ve paket yedek çevirisi", Test58_AuditFixesCrossAccountRevertEnConflictAndOemCodePage);
        RunTest("59. Genişletilmiş gizlilik maskelemesi: SID (<SID>), 8.3 kısa DOS yolları ve farklı-hesap etkileşimli kullanıcı", Test59_ExtendedPrivacyMaskingSidShortDosAndCrossAccountUser);
        RunTest("60. Anonim kronolojik rapor adı (TT_YYMMDD_HHmm_LXXXX.md) ve yüksek bilgi verimli TR/EN tablo raporu", Test60_AnonymousReportFileNameAndHighEfficiencyTables);
        RunTest("61. Kısa ekran sürümü biçimlendirme (1.2.0 -> v1.2, 1.2.1 -> v1.2.1, 1.2.0-dev -> v1.2.0-dev)", Test61_ShortDisplayVersionFormatting);
        RunTest("62. Faz 2 app.manifest (PerMonitorV2 + asInvoker), csproj 1.3.0 ve 9 katmanlı truetick.ico", Test62_Phase2ManifestDpiAndNineLayerIcon);
        RunTest("63. Başlangıç snapshot'ına göre net yeniden başlatma takibi (apply->revert, revert->apply, TR/EN sabitlik)", Test63_NetPendingRebootSnapshotTracking);
        RunTest("64. Aday B kayan damla, yönlü sekme geçişi, 120 fps ve ClientAreaAnimation=false koruması", Test64_LiquidPillDirectionalMotionAndReducedMotion);
        RunTest("65. Özet satır tıklama sınırı (yalnızca aksiyon düğmesi) ve SelectableTextStyle teknik metin kapsama kontrolü", Test65_OverviewRowClickGuardAndSelectableTechnicalText);
        RunTest("66. Geri Al -> Onar sahte drift engeli, başarısız geri alma koruması, RestoreAll/arşiv tutarlılığı ve drift onarım ad/ID mesajı", Test66_RevertClearsDriftAndPreservesArchiveAndFailureGuard);
        RunTest("67. Win11AiWidgetsBrake dürüst başarı/atlama özeti (AllowNewsAndInterests ACL atlamasında yanıltıcı mesaj yok)", Test67_Win11AiWidgetsHonestApplyOutcomeSummary);
        RunTest("68. Başlangıç denetimi 10 sn zaman aşımı eşiği, uyarı bayrağı ve salt-okunur log ifadesi ayrımı", Test68_StartupAuditTimeoutWarningAndLogWording);
        RunTest("69. Teşhis raporunda Bakım (Bakım) / Maintenance (Maint) tekrarı engeli", Test69_DiagnosticReportNoDuplicateMaintenanceCategory);
        RunTest("70. Oturum net değişim takibi, araç ipucu ve kapanış diyaloğunda yalnızca geri alınmamış modül etki özeti", Test70_SessionNetChangeAndCloseImpactSummary);
        RunTest("71. DefaultDllImportSearchPaths(System32) ve SystemDirectory tam araç yolları", Test71_DllSearchPathsAndSystemDirectoryToolPaths);
        RunTest("72. NativeAudioHelper endpoint GUID ve HKLM alt anahtar allowlist + traversal koruması", Test72_NativeAudioHelperGuidAndSubKeyAllowlist);
        RunTest("73. safe_temp_cleanup NVIDIA/NvContainer/NvApp geçici klasör koruması ve ReparsePoint engeli", Test73_SafeTempCleanupNvidiaProtectionAndReparsePointGuard);
        RunTest("74. SystemHealthService DISM=0/SFC=1 + 3010 insan dili, %62/stall bildirimi ve anında geri yükleme noktası akışı", Test74_SystemHealthRepairHumanSummaryStallAndImmediateRestorePoint);
        RunTest("75. BackupManager JsonFileEntries silme hatasında Success=false ve servis geri alımında yeniden başlatmama uyarısı", Test75_BackupManagerJsonDeleteFailureAndServiceRestoreNotice);
        RunTest("76. Dual-CCD X3D desktop_core_parking_off koruması, ortak IsDualCcdRyzenX3D ve laptop ShortSummary dallanması", Test76_DualCcdX3dCoreParkingGuardAndLaptopSummary);
        RunTest("77. Win10 (Build < 22000) win11_ai_widgets_brake filtresi, dinamik OS etiketi ve homojen CPU güç katmanı yönlendirmesi", Test77_Win10CompatibilityLabelsAndHomogeneousPowerOverlay);
        RunTest("78. SMBIOS Type 17 LPDDR/lehimli ve Size=0 yer tutucu tek kanal RAM yanlış uyarı filtresi", Test78_SmbiosLpddrAndZeroSizeSingleChannelFilter);
        RunTest("79. SanitizeReportPrivacy IPv4/IPv6 (<GATEWAY>/<IP>), AzureAD SID (<SID>), saat/MAC/sürücü/OS koruması ve .txt düz metin raporu", Test79_PrivacyMaskingIpAzureSidPreservationAndPlainTextReport);
        RunTest("80. GPU çift boşluk temizliği, >=6 GB dGPU ReBAR [Info] bulgusu (iGPU hariç) ve EN fallback sızıntı denetimi", Test80_GpuSpacingReBarInfoFindingAndEnFallbackGuards);
        RunTest("81. safe_temp_cleanup oturum içi kilitli dosya sakinleştirme, Timer MeasuredAt ve (xN) log katlama", Test81_TempCleanupLockedTrackingTimerTimestampAndLogFolding);
        RunTest("82. Raw Input hata ayrımı, Oyuna Hazır mı? eksik kriter, Bakım (X etkin) logu ve Oyun Lab / ⓘ dürüst metinleri", Test82_RawInputErrorReadinessStartupLogsAndHonestMicroCopy);
        RunTest("83. CLI TryParseCliArguments: --elevating/--caller-sid GUI geçişi ve tanınmayan/eksik/çakışan bayraklarda çıkış kodu 2", Test83_CliStrictArgumentParsingAndExitCode2);
        RunTest("84. Tekil modül Revert: BuildConsolidatedOldestForModule eskiden-yeniye anahtar birleştirme (K-1)", Test84_SingleModuleConsolidatedOldestBackup);
        RunTest("85. Hedef-duyarlı drift: audio_pure_stereo farklı uç nokta ve net_rsc_flowcontrol farklı NIC sahte [DRIFT] engeli (K-1)", Test85_TargetAwareDriftAudioAndNetwork);
        RunTest("86. Standart kullanıcı admin gerektiren eylemlerde NeedsAdminElevationPrompt yükseltme kararı (K-2)", Test86_AdminElevationPromptDecision);
        RunTest("87. HAGS WDDM 2.7 karar matrisi, HwSchMode=1 kullanıcı tercihi, DLSS FG düzeltmesi ve Manual [Manual] engeli (K-3)", Test87_HagsWddm27MatrixAndNoDoubleManualTag);
        RunTest("88. OEM marka kullanıcı/PC adları gizlilik koruması ve StartupAuditor %USERPROFILE% normalizasyonu (K-4)", Test88_OemUsernamePrivacyAndStartupUserProfileNormalization);
        RunTest("89. AdvisorEngine dinamik tek-satır uyarı eşlemesi ve Best Performance (ded574b5) overlay notu (O-1/K-3/O-6)", Test89_AdvisorDynamicCautionNotesAndBestPerfOverlay);
        RunTest("90. mouse_raw_precision MouseSpeed==0 optimal tespiti, WM_INPUT notu ve BackupManager fare geri yükleme tespiti (O-2)", Test90_MouseRawPrecisionSpeedZeroWmInputAndRestoreSync);
        RunTest("91. win_game_prio_net Latency Sensitive kaldırılması ve broken_tweak_repair NetworkThrottlingIndex=0xFFFFFFFF + IoPageLockLimit (O-3)", Test91_GamePrioNoLatencySensitiveAndBrokenTweakNetThrottling);
        RunTest("92. global_timer_res Windows 10 NotApplicable + Apply reddi ve Windows 11 gerçekçi açıklama (O-4)", Test92_GlobalTimerResWin10NotApplicableAndHonestCopy);
        RunTest("93. win11_ai_widgets_brake kısmi ACL/UCPD sahte [DRIFT] engeli ve os_services_faststartup TrySetStartType/fallback revert (O-5)", Test93_Win11AiPartialAclNoFalseDriftAndOsServicesErrorCheck);
        RunTest("94. hybrid_gpu_routing NVIDIA Overlay hariç + laptop dGPU koruması, audio dahili hoparlör koruması + reboot ve 10 modül Personal impact (O-6)", Test94_HybridGpuLaptopDgpuAudioInternalSpeakerAndPersonalImpact);
        RunTest("95. SMBIOS Type 3 chassis ayrıştırıcı: masaüstü+USB UPS ve pil sökük laptop koruması + fallback (O-7)", Test95_SmbiosType3ChassisDesktopUpsAndLaptopGuards);
        RunTest("96. SystemHealthService DISM /English argüman doğrulaması (QuickCheck ve Repair) (O-8)", Test96_SystemHealthDismEnglishFlag);
        RunTest("97. Faz 2 EN ilk izlenim: Cleanle, çift (On Battery), InvariantCulture nokta, Read-Only, Guard/Limiter, çoğul, güç planı GUID, schtasks, NativeAudio ve NetRsc NotNeeded", Test97_Phase2EnFirstImpressionAndLiveLocalization);
        RunTest("98. Faz 2 Emre D3CD4: NotApplicable [Manuel]/[Manual] soneki engeli ve masaüstü DDR5 4800 MT/s EXPO [Info] kuralı", Test98_Phase2D3cd4NotApplicableTagAndDdr5ExpoInfo);
        RunTest("99. Faz 2 XAML kırılma ve hizalama doğrulaması (OverviewView, GameView, OptimizationsView, MainWindow, MaintenanceView, BackupsView)", Test99_Phase2XamlWrappingAndOverflowGuards);
        RunTest("100. Toplu uygulama/onarım/profil hata izolasyonu ve kısmi paket yedeği korunumu (P0-2)", Test100_BundleFaultIsolationAndPartialBackupIntegrity);
        RunTest("101. Yönetici oturumunda UnauthorizedAccess sahte UAC engeli ve girdi bazlı yedek geri yükleme izolasyonu (P0-3)", Test101_AdminUnauthorizedNoFalseUacAndPerEntryRestoreIsolation);
        RunTest("102. HybridCpuEpp pilde katman güvenliği, PowerSchemes yazmama ve kilitli katmanda sahte [DRIFT] engeli (P0-1/P1-1)", Test102_HybridCpuEppBatteryOverlaySafetyNoPowerSchemesWriteAndNoFalseDrift);
        RunTest("103. SafeTempCleanup dizin kökü dışlama budaması, doğrulama önbelleği ve 25.000+/25,000+ tavan bütçesi (P0-5)", Test103_SafeTempCleanupRootDirectoryPruningCacheAndBudgetCap);
        RunTest("104. AppSession.IsOperationBusy birleşik UI kilidi ve StartupAuditor görev-korumalı hızlı yenileme (P0-4/P1-3)", Test104_AppSessionIsOperationBusyAndStartupTaskPreservingRefresh);
        RunTest("105. L83DC: OEM marka maskeleme, iGPU HAGS atlama ve OEM EPP kısmi sapma sakinleştirme", Test105_L83dcOemMaskingHagsIgpuNotApplicableAndOemEppDriftCalm);
        RunTest("106. LF435: StartupApproved StartupFolder parity, Win11 AI ACL sakinleştirme ve modül özetleri", Test106_Lf435StartupFolderApprovedWidgetsAclCalmAndCoreParkingAspmSummary);
        RunTest("107. yetkisizadmin: USB UPS BATTERY_IS_SHORT_TERM IOCTL, pil sağlığı ve DDR5 5200/5600 JEDEC", Test107_YetkisizAdminUsbUpsIoctlBatteryHealthAndDdr5Jedec5200_5600);
        RunTest("108. DE527: 100 Mbps Ethernet darboğazı, gizlilik özeti ve MPO tek-ekran başlık/not uyumu", Test108_De527Ethernet100MbpsReportPrivacyToastAndMpoSingleMonitorTitle);
        RunTest("109. BackupDiffRow SourceModuleId ve Faz 1A doğal TR/EN sözlük bekçisi", Test109_BackupDiffSourceModuleIdAndPhase1aNaturalVocabularyGuard);
        RunTest("110. Modül 21 audio_comms_ducking: değerlendirme, atomik yedekli uygulama ve EN yerelleştirme", Test110_AudioCommsDuckingModule);
        RunTest("111. Modül 22 accessibility_hotkeys_off: Bit-0 erişilebilirlik kalkanı, yalnız Bit-2 temizliği ve canlı senkron", Test111_AccessibilityHotkeysOffBit0ShieldAndBit2Only);
        RunTest("112. UserGpuPreferencesHelper 3 DirectX bayrağı, SetGameDirectXFlag ve Riot katalog sadeleştirmesi", Test112_DirectXThreeFlagsAndRiotSimplification);
        RunTest("113. OptimizationEngine.BuildBulkDryRunPlan: sıfır yazmalı Önerilen/Profil/Değişmiş önizleme", Test113_BuildBulkDryRunPlanZeroWrite);
        RunTest("114. SafeTempCleanup 5 kategori, 0 ms ertelenmiş açılış, IsValidUserTempRoot ve katı kara liste", Test114_SafeTempCleanupFiveCategoriesAndRootValidation);
        RunTest("115. Waitable Timer Jitter (p50/p95/p99), AppSession Önce/Sonra referans ölü-bant ve Tanılama 6 metrik şeridi", Test115_TimerJitterSessionBaselineAndDiagnosticsStrip);
        RunTest("116. EventLogDiagnosticService XML/sürücü/maskeleme ve SystemHealthService CBS.log + 3 adımlı stepper", Test116_EventLogDiagnosticAndCbsLogSummary);
        RunTest("117. Faz 2 kabuk, DiagnosticsView salt-okunurluğu, ImportProfile Dry-Run, 5 renkli damla ve kırmızı çizgi bekçisi", Test117_Phase2ShellDiagnosticsDryRunAndVocabularyGuards);
        RunTest("118. Faz 2.5C native Segoe UI Variable Display+Text, ShortDisplayVersion (v1.3 · Portable), rapor temizliği ve IsScanFresh", Test118_Phase25cNativeTypographyDisplayVersionReportCleanupAndScanFreshness);
        RunTest("119. Faz 2.5B T-birleşimi, 2 parçalı Preset C damla, Sistem Durumu/Onay Yuvası, kayan haplar ve sıfır yasaklı efekt bekçisi", Test119_Phase25bShellMotionOverviewAndZeroForbiddenEffectsGuard);
        RunTest("120. Faz 2.5C/D/E sıfır DrawingBrush, sabit 1160x720, 2+1 Overview, 900 ms paralel logo ve lazy render", Test120_Phase25cZeroFreezeFixedWindowOvershootLogoIntroCheckmarkAndLazyRender);
        RunTest("121. Faz 2.5E Tek Katman Işık, buton ortalama, sol rail 1B, Overview 2B ve 6 tarama butonu tik standardı", Test121_Phase25eSingleLayerGlowButtonCenteringRail1bOverview2bAndSixScanButtons);

        Console.WriteLine();
        Console.WriteLine($"TOPLAM: {_passed}/{_passed + _failed} PASS");
        return _failed == 0 ? 0 : 1;
    }

    private static void RunTest(string name, Action body)
    {
        try
        {
            body();
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"[FAIL] {name} -> {ex.Message}");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void Test1_PowerCfgMultilingual()
    {
        const string nvmeGuid = "d639518a-e56d-4345-8af2-b9f32fb26109";
        const string eppGuid = "36687f9e-e3a5-4dbf-b1dc-15eb381c6863";
        const string usbGuid = "48e6b7a6-50f5-4782-a5d4-53bb8f07e226";

        string enRange = $"""
            Power Scheme GUID: 381b4222-f694-41f0-9685-ff5bb260df2e  (Balanced)
              Subgroup GUID: 0012ee47-9041-4b5d-9b77-535fba8b1442  (Hard disk)
                Power Setting GUID: {nvmeGuid}  (Primary NVMe Idle Timeout)
                  Minimum Possible Setting: 0x00000000
                  Maximum Possible Setting: 0x0000ea60
                  Possible Settings increment: 0x00000001
                  Possible Settings units: milliseconds
                Current AC Power Setting Index: 0x00000064
                Current DC Power Setting Index: 0x0000001e
            """;

        string trRange = $"""
            Güç Düzeni GUID'si: 381b4222-f694-41f0-9685-ff5bb260df2e  (Dengeli)
              Alt Grup GUID'si: 54533251-82be-4824-96c1-47b60b740d00  (İşlemci güç yönetimi)
                Güç Ayarı GUID'si: {eppGuid}  (İşlemci enerji performansı ilkesi)
                  En Düşük Olası Ayar: 0x00000000
                  En Yüksek Olası Ayar: 0x00000064
                  Olası Ayarlar artışı: 0x00000001
                Geçerli AC Güç Ayarı Dizini: 0x0000003c
                Geçerli DC Güç Ayarı Dizini: 0x00000050
            """;

        string trDiscrete = $"""
            Güç Düzeni GUID'si: 381b4222-f694-41f0-9685-ff5bb260df2e  (Dengeli)
              Alt Grup GUID'si: 2a737441-1930-4402-8d77-b2bebba308a3  (USB ayarları)
                Güç Ayarı GUID'si: {usbGuid}  (USB seçmeli askıya alma ayarı)
                  Olası Ayar Dizini: 000
                  Olası Ayar Açıklayıcı Adı: Devre dışı
                  Olası Ayar Dizini: 001
                  Olası Ayar Açıklayıcı Adı: Etkin
                Geçerli AC Güç Ayarı Dizini: 0x00000001
                Geçerli DC Güç Ayarı Dizini: 0x00000000
            """;

        Assert(OptimizationEngine.ParsePowerCfgAcIndexFromOutput(enRange, nvmeGuid) == 100, "EN range AC değeri 100 bekleniyordu.");
        Assert(OptimizationEngine.ParsePowerCfgAcIndexFromOutput(trRange, eppGuid) == 60, "TR range AC değeri 60 bekleniyordu.");
        Assert(OptimizationEngine.ParsePowerCfgAcIndexFromOutput(trDiscrete, usbGuid) == 1, "TR discrete AC değeri 1 bekleniyordu.");
        Assert(OptimizationEngine.ParsePowerCfgAcIndexFromOutput(trDiscrete, nvmeGuid) is null, "Yanlış GUID için null bekleniyordu.");
    }

    private static void Test2_BundlePartialRevertMatch()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTickTests_{Guid.NewGuid():N}");
        string backupDir = Path.Combine(tempRoot, "Backups");
        try
        {
            var bm = new BackupManager(backupDir);
            var bundle = new OptimizationBackup
            {
                ModuleId = "recommended_bundle",
                ModuleTitle = "Önerilenler Paketi (3 modül)",
                CreatedAt = DateTime.Now,
                RequiresAdmin = true,
                RegistryEntries = new List<RegistryBackupEntry>
                {
                    new()
                    {
                        Hive = "HKLM",
                        SubKey = @"SYSTEM\CurrentControlSet\Control\PriorityControl",
                        ValueName = "Win32PrioritySeparation",
                        Existed = true,
                        Kind = "DWord",
                        DWordValue = 26,
                        SourceModuleId = OptimizationEngine.ModWinGamePrioNet
                    },
                    new()
                    {
                        Hive = "HKCU",
                        SubKey = @"System\GameConfigStore",
                        ValueName = "GameDVR_Enabled",
                        Existed = true,
                        Kind = "DWord",
                        DWordValue = 0,
                        SourceModuleId = OptimizationEngine.ModGameModeDvr
                    }
                },
                PowerCfgEntries = new List<PowerCfgBackupEntry>
                {
                    new()
                    {
                        SchemeGuid = "381b4222-f694-41f0-9685-ff5bb260df2e",
                        SubGroupGuid = "0012ee47-9041-4b5d-9b77-535fba8b1442",
                        SettingGuid = "d639518a-e56d-4345-8af2-b9f32fb26109",
                        Label = "NVMe Idle Timeout (AC)",
                        AcValueIndex = 125,
                        SourceModuleId = OptimizationEngine.ModNvmeApst
                    }
                }
            };
            bm.SaveBackup(bundle);

            var foundPrio = bm.FindLatestEntriesForModule(OptimizationEngine.ModWinGamePrioNet, out _);
            Assert(foundPrio is not null, "recommended_bundle içinden win_game_prio_net bulunamadı.");
            Assert(foundPrio!.RegistryEntries.Count == 1 && foundPrio.PowerCfgEntries.Count == 0, "Sadece ilgili modül kayıtları dönmeli.");
            Assert(foundPrio.RegistryEntries[0].DWordValue == 26, "Kullanıcının gerçek eski değeri (26) korunmalı.");

            var foundNvme = bm.FindLatestEntriesForModule(OptimizationEngine.ModNvmeApst, out _);
            Assert(foundNvme is not null && foundNvme.PowerCfgEntries.Count == 1 && foundNvme.PowerCfgEntries[0].AcValueIndex == 125,
                "NVMe paket yedeği gerçek AC değeri (125) eşleşmedi.");

            var foundMissing = bm.FindLatestEntriesForModule(OptimizationEngine.ModUsbSelectiveSuspend, out _);
            Assert(foundMissing is null, "Pakette olmayan modül için null dönmeli.");
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static void Test3_GpuClassification()
    {
        var singleWithVirtuals = HardwareProbe.ClassifyGpus(new[]
        {
            new GpuDeviceInfo("NVIDIA GeForce RTX 4070", "32.0.15.0", "01.01.2026"),
            new GpuDeviceInfo("Parsec Virtual Display Adapter", "0.41.0", ""),
            new GpuDeviceInfo("spacedesk Graphics Adapter", "1.0.0", ""),
            new GpuDeviceInfo("OBS Virtual Display", "1.0.0", ""),
            new GpuDeviceInfo("Microsoft Basic Display Adapter", "10.0.0", "")
        });
        Assert(singleWithVirtuals.GpuDevices.Count == 1, $"Sanal adaptörler filtrelenmeli; kalan={singleWithVirtuals.GpuDevices.Count}");
        Assert(!singleWithVirtuals.IsHybridGpu && singleWithVirtuals.GpuTopologyBadge == "Tek GPU", "Tek gerçek GPU hibrit sayılmamalı.");

        var dualDiscrete = HardwareProbe.ClassifyGpus(new[]
        {
            new GpuDeviceInfo("NVIDIA GeForce RTX 5070", "32.0", ""),
            new GpuDeviceInfo("AMD Radeon RX 7900 XTX", "32.0", "")
        });
        Assert(dualDiscrete.GpuDevices.Count == 2 && !dualDiscrete.IsHybridGpu, "İki harici GPU hibrit (iGPU+dGPU) sayılmamalı.");

        var realHybrid = HardwareProbe.ClassifyGpus(new[]
        {
            new GpuDeviceInfo("AMD Radeon(TM) 860M Graphics", "32.0", ""),
            new GpuDeviceInfo("NVIDIA GeForce RTX 5070 Laptop GPU", "32.0", ""),
            new GpuDeviceInfo("IddSampleDriver Virtual Display", "1.0", "")
        });
        Assert(realHybrid.GpuDevices.Count == 2 && realHybrid.IsHybridGpu && realHybrid.GpuTopologyBadge == "Çift GPU (Hibrit)",
            "Gerçek entegre + harici GPU hibrit olarak tanınmalı.");
    }

    private static void Test4_ThreeTierCpuAndMissingPerfEpp1()
    {
        // 3 katmanlı Intel Core Ultra (P=2, E=1, LP-E=0)
        var coreUltraEntries = new List<(short Group, byte Lp, byte Core, byte Eff)>
        {
            (0, 0, 0, 2), (0, 1, 0, 2), // P-Core (2 LP)
            (0, 2, 1, 1), (0, 3, 2, 1), // E-Core (2 LP)
            (0, 4, 3, 0), (0, 5, 4, 0)  // LP-E Core (2 LP)
        };
        var topo = HardwareProbe.AnalyzeCpuSetEntries(coreUltraEntries, 6);
        Assert(topo.IsHetero && topo.EfficiencyClassCount == 3, "3 katmanlı hibrit CPU EfficiencyClassCount=3 olmalı.");
        Assert(topo.PerfCount == 2 && topo.EffCount == 4, "Orta E-Core katmanı kaybedilmemeli (Perf=2, Eff=4).");

        var hw3Tier = CreateMockHardware(isHetero: true, efficiencyClassCount: 3);
        var st3Tier = OptimizationEngine.EvaluateHybridCpuStatus(hw3Tier, epp0: 50, epp1: 50);
        Assert(st3Tier.State == ModuleState.Improvable && !st3Tier.AutoRecommended && !string.IsNullOrWhiteSpace(st3Tier.ConflictWarning),
            "3+ katmanlı CPU'da AutoRecommended=false ve ConflictWarning dolu olmalı.");

        var hw2Tier = CreateMockHardware(isHetero: true, efficiencyClassCount: 2);
        var stMissingEpp1 = OptimizationEngine.EvaluateHybridCpuStatus(hw2Tier, epp0: 50, epp1: null);
        Assert(stMissingEpp1.State == ModuleState.NotApplicable && !stMissingEpp1.AutoRecommended,
            "PERFEPP1 eksikse modül NotApplicable olmalı.");

        var stMissingEpp0 = OptimizationEngine.EvaluateHybridCpuStatus(hw2Tier, epp0: null, epp1: 20);
        Assert(stMissingEpp0.State == ModuleState.NotApplicable && !stMissingEpp0.AutoRecommended,
            "PERFEPP eksikse modül NotApplicable olmalı.");
    }

    private static void Test5_AudioSuiteGuard()
    {
        var (oem, audio) = HardwareProbe.MatchSoftwareSuites(
            new[] { "OmenCap", "SSAudioSvc", "NahimicService" },
            new[] { "Logitech G HUB", "Armoury Crate" });

        Assert(oem.Contains("OMEN Gaming Hub") && oem.Contains("Armoury Crate"), "OEM yazılımları tespit edilmeli.");
        Assert(audio.Contains("SteelSeries GG/Sonar") && audio.Contains("Nahimic") && audio.Contains("Logitech G HUB"),
            "Ses yazılımları tespit edilmeli.");

        var ep = new DefaultAudioEndpointInfo("{test-guid}", "Test Headset", "48000 Hz / 24-bit Stereo", 0, @"SOFTWARE\Test\FxProperties");
        var guarded = OptimizationEngine.EvaluateAudioPureStereoStatus(ep, new[] { "SteelSeries GG/Sonar" });
        Assert(guarded.State == ModuleState.Improvable && !guarded.AutoRecommended && guarded.ConflictWarning is not null && guarded.ConflictWarning.Contains("SteelSeries"),
            "Ses yazılımı varken DisableSysFx AutoRecommended=false ve uyarılı olmalı.");

        var clean = OptimizationEngine.EvaluateAudioPureStereoStatus(ep, Array.Empty<string>());
        Assert(clean.State == ModuleState.Improvable && clean.AutoRecommended && clean.ConflictWarning is null,
            "Ses yazılımı yokken DisableSysFx AutoRecommended=true olmalı.");
    }

    private static void Test6_CorruptedBackupJson()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTickTests_{Guid.NewGuid():N}");
        string backupDir = Path.Combine(tempRoot, "Backups");
        try
        {
            Directory.CreateDirectory(backupDir);
            string fCorrupt = Path.Combine(backupDir, "corrupt_syntax.json");
            string fNullLists = Path.Combine(backupDir, "null_lists.json");
            string fBadGuid = Path.Combine(backupDir, "bad_guid.json");

            File.WriteAllText(fCorrupt, "{ invalid json !!!");
            File.WriteAllText(fNullLists, """{"ModuleId":"test_null","RegistryEntries":null,"PowerCfgEntries":null}""");
            File.WriteAllText(fBadGuid, """{"ModuleId":"test_bad","PowerCfgEntries":[{"SchemeGuid":"not-a-guid","SubGroupGuid":"bad","SettingGuid":"bad","AcValueIndex":-5}]}""");

            var bm = new BackupManager(backupDir);
            var listed = bm.ListBackups();
            Assert(listed.Count == 2, $"Bozuk JSON atlanmalı, 2 geçerli JSON listelenmeli; gerçek={listed.Count}");

            Assert(bm.InspectBackupDiff(fCorrupt).Count == 0, "Bozuk JSON diff çökmeden boş dönmeli.");
            Assert(bm.InspectBackupDiff(fNullLists).Count == 0, "Null listeli JSON diff çökmeden boş dönmeli.");
            Assert(bm.InspectBackupDiff(fBadGuid).Count == 0, "Geçersiz GUID diff çökmeden atlanmalı.");

            var rCorrupt = bm.RestoreBackupFile(fCorrupt, isAdmin: true);
            Assert(!rCorrupt.Success, "Bozuk JSON restore başarısız dönmeli.");
            var rNull = bm.RestoreBackupFile(fNullLists, isAdmin: true);
            Assert(!rNull.Success, "Boş/null JSON restore başarısız dönmeli.");
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static void Test7_MarkdownPrivacySanitization()
    {
        string raw = """
            # Test Rapor
            - Yol: C:\Users\TestUser99\AppData\Local\Discord\app-1.0\Discord.exe
            - Kullanıcı: TestUser99
            - Makine: DESKTOP-MYPC42
            """;

        string sanitized = OptimizationEngine.SanitizeReportPrivacy(
            raw,
            userProfileOverride: @"C:\Users\TestUser99",
            userNameOverride: "TestUser99",
            machineNameOverride: "DESKTOP-MYPC42");

        Assert(!sanitized.Contains("TestUser99", StringComparison.OrdinalIgnoreCase), "Kullanıcı adı raporda sızmamalı.");
        Assert(!sanitized.Contains("DESKTOP-MYPC42", StringComparison.OrdinalIgnoreCase), "Bilgisayar adı raporda sızmamalı.");
        Assert(sanitized.Contains("%USERPROFILE%", StringComparison.Ordinal), "Profil yolu %USERPROFILE% ile maskelenmeli.");

        // Gerçek ortam değişkenleriyle de BuildDiagnosticMarkdownReport sızıntı kontrolü
        var bm = new BackupManager(Path.Combine(Path.GetTempPath(), $"TrueTickTests_{Guid.NewGuid():N}"));
        var engine = new OptimizationEngine(bm);
        var hw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1);
        string report = engine.BuildDiagnosticMarkdownReport(hw, Array.Empty<OptimizationModuleStatus>());
        string realProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert(!report.Contains(realProfile, StringComparison.OrdinalIgnoreCase), "Gerçek profil yolu Markdown raporuna sızmamalı.");
    }

    private static void Test8_LegacyBackupMigration()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTickTests_{Guid.NewGuid():N}");
        string legacyDir = Path.Combine(tempRoot, "Legacy");
        string legacyBackups = Path.Combine(legacyDir, "Backups");
        string targetDir = Path.Combine(tempRoot, "TrueTick");
        string targetBackups = Path.Combine(targetDir, "Backups");

        try
        {
            Directory.CreateDirectory(legacyBackups);
            Directory.CreateDirectory(targetBackups);

            string legacyOnlyBackup = Path.Combine(legacyBackups, "backup_old_20261201.json");
            string collidingLegacy = Path.Combine(legacyBackups, "backup_same_20261202.json");
            string collidingTarget = Path.Combine(targetBackups, "backup_same_20261202.json");
            string legacyRestore = Path.Combine(legacyDir, "restore_state.json");

            File.WriteAllText(legacyOnlyBackup, """{"ModuleId":"old_mod","RegistryEntries":[]}""");
            File.WriteAllText(collidingLegacy, """{"ModuleId":"legacy_version"}""");
            File.WriteAllText(collidingTarget, """{"ModuleId":"target_existing_must_not_be_overwritten"}""");
            File.WriteAllText(legacyRestore, """{"LastSuccessUtc":"2026-12-05T10:00:00Z"}""");

            int copied = BackupManager.MigrateLegacyDataIfNeeded(legacyDir, targetDir);
            Assert(copied == 2, $"Yalnızca 2 eksik dosya kopyalanmalı (backup_old + restore_state); kopyalanan={copied}");

            string migratedOld = Path.Combine(targetBackups, "backup_old_20261201.json");
            Assert(File.Exists(migratedOld), "Eski yedek TrueTick klasörüne kopyalanmalı.");
            Assert(File.ReadAllText(collidingTarget).Contains("target_existing_must_not_be_overwritten"),
                "Hedefte mevcut olan dosya kesinlikle ezilmemeli.");
            Assert(File.Exists(Path.Combine(targetDir, "restore_state.json")), "restore_state.json kopyalanmalı.");
            Assert(Directory.Exists(legacyDir) && File.Exists(legacyOnlyBackup), "Eski klasör ve dosyaları silinmemeli.");

            // İkinci çağrı idempotent olmalı (0 dosya kopyalanır)
            int copiedSecond = BackupManager.MigrateLegacyDataIfNeeded(legacyDir, targetDir);
            Assert(copiedSecond == 0, $"Tekrar çağrıda 0 kopyalama bekleniyordu; gerçek={copiedSecond}");
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static void Test9_RestoreAllChronologicalConsolidation()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTickTests_{Guid.NewGuid():N}");
        string backupDir = Path.Combine(tempRoot, "Backups");
        try
        {
            var bm = new BackupManager(backupDir);
            var t0 = new DateTime(2026, 12, 5, 10, 0, 0);
            var t1 = t0.AddMinutes(5);

            var bundleT0 = new OptimizationBackup
            {
                ModuleId = "recommended_bundle",
                ModuleTitle = "Önerilenler Paketi",
                CreatedAt = t0,
                RequiresAdmin = true,
                RegistryEntries = new List<RegistryBackupEntry>
                {
                    new()
                    {
                        Hive = "HKCU",
                        SubKey = @"System\GameConfigStore",
                        ValueName = "GameDVR_Enabled",
                        Existed = true,
                        Kind = "DWord",
                        DWordValue = 1,
                        SourceModuleId = OptimizationEngine.ModGameModeDvr
                    },
                    new()
                    {
                        Hive = "HKLM",
                        SubKey = @"SYSTEM\CurrentControlSet\Control\PriorityControl",
                        ValueName = "Win32PrioritySeparation",
                        Existed = true,
                        Kind = "DWord",
                        DWordValue = 2,
                        SourceModuleId = OptimizationEngine.ModWinGamePrioNet
                    }
                }
            };

            var singleT1 = new OptimizationBackup
            {
                ModuleId = OptimizationEngine.ModGameModeDvr,
                ModuleTitle = "Oyun Modu & DVR",
                CreatedAt = t1,
                RequiresAdmin = false,
                RegistryEntries = new List<RegistryBackupEntry>
                {
                    new()
                    {
                        Hive = "HKCU",
                        SubKey = @"System\GameConfigStore",
                        ValueName = "GameDVR_Enabled",
                        Existed = true,
                        Kind = "DWord",
                        DWordValue = 0,
                        SourceModuleId = OptimizationEngine.ModGameModeDvr
                    }
                }
            };

            bm.SaveBackup(bundleT0);
            bm.SaveBackup(singleT1);

            var consolidated = bm.BuildConsolidatedOldestBackup();
            Assert(consolidated is not null, "Birleştirilmiş yedek null dönmemeli.");
            Assert(consolidated!.RegistryEntries.Count == 2, $"2 benzersiz kayıt bekleniyordu; gerçek={consolidated.RegistryEntries.Count}");

            var gvr = consolidated.RegistryEntries.FirstOrDefault(r => r.ValueName == "GameDVR_Enabled");
            var prio = consolidated.RegistryEntries.FirstOrDefault(r => r.ValueName == "Win32PrioritySeparation");
            Assert(gvr is not null && gvr.DWordValue == 1, $"GameDVR_Enabled en eski değer (1) olmalı; gerçek={gvr?.DWordValue}");
            Assert(prio is not null && prio.DWordValue == 2, $"Win32PrioritySeparation en eski değer (2) olmalı; gerçek={prio?.DWordValue}");

            // Kısmi NVMe APST null güvenliği
            Assert(OptimizationEngine.IsNvmeApstOptimal(0, 0, null), "İki mevcut ayar 0 ve üçüncüsü null iken Optimal kabul edilmeli.");
            Assert(!OptimizationEngine.IsNvmeApstOptimal(0, 50, null), "Desteklenen ayarlardan biri 0 değilken Optimal olmamalı.");
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static void Test10_UserGpuPreferencesTokenPreservation()
    {
        string existing = "AutoHDREnable=1;SwapEffectUpgradeEnable=0;";
        string merged = UserGpuPreferencesHelper.SetGpuPreference(existing, 1);

        Assert(merged.Contains("AutoHDREnable=1;", StringComparison.Ordinal), "AutoHDREnable=1 korunmalıydı.");
        Assert(merged.Contains("SwapEffectUpgradeEnable=0;", StringComparison.Ordinal), "SwapEffectUpgradeEnable=0 korunmalıydı.");
        Assert(UserGpuPreferencesHelper.GetGpuPreference(merged) == 1, "GpuPreference=1 okunmalıydı.");

        // Update existing GpuPreference=2 -> 1 without dropping siblings
        string updated = UserGpuPreferencesHelper.SetGpuPreference("AutoHDREnable=1;GpuPreference=2;SwapEffectUpgradeEnable=0;", 1);
        Assert(UserGpuPreferencesHelper.GetGpuPreference(updated) == 1, "GpuPreference 2 -> 1 güncellenmeliydi.");
        Assert(updated.Contains("AutoHDREnable=1;", StringComparison.Ordinal) && updated.Contains("SwapEffectUpgradeEnable=0;", StringComparison.Ordinal),
            "Güncelleme sonrası kardeş bayraklar korunmalıydı.");

        // Revert removes ONLY GpuPreference and preserves siblings
        string? revertedWithSiblings = UserGpuPreferencesHelper.RemoveGpuPreference(merged);
        Assert(revertedWithSiblings is not null, "Kardeş bayraklar varken null dönmemeli.");
        Assert(!revertedWithSiblings!.Contains("GpuPreference=", StringComparison.OrdinalIgnoreCase), "GpuPreference kaldırılmalıydı.");
        Assert(revertedWithSiblings.Contains("AutoHDREnable=1;", StringComparison.Ordinal)
            && revertedWithSiblings.Contains("SwapEffectUpgradeEnable=0;", StringComparison.Ordinal),
            "Geri alma sonrası kardeş bayraklar sağlam kalmalıydı.");

        // Revert when ONLY GpuPreference existed -> null (delete value)
        string? revertedOnly = UserGpuPreferencesHelper.RemoveGpuPreference("GpuPreference=1;");
        Assert(revertedOnly is null, "Tek başına GpuPreference silindiğinde null (kayıt silme) dönmeli.");

        // Self-healing stale Discord/Opera GX detection
        var stale = UserGpuPreferencesHelper.FindStaleVersionedEntries(
            new[]
            {
                @"C:\Users\Demo\AppData\Local\Discord\app-1.0.9001\Discord.exe",
                @"C:\Users\Demo\AppData\Local\Discord\app-1.0.9271\Discord.exe",
                @"C:\Users\Demo\AppData\Local\Programs\Opera GX\108.0.0.0\opera.exe",
                @"C:\Program Files\Google\Chrome\Application\chrome.exe"
            },
            fileExists: p => p.Contains("9271", StringComparison.Ordinal) || p.Contains("chrome.exe", StringComparison.OrdinalIgnoreCase));

        Assert(stale.Count == 2, $"2 ölü sürüm kaydı bekleniyordu; gerçek={stale.Count}");
        Assert(stale.Any(s => s.Contains("9001")) && stale.Any(s => s.Contains("108.0.0.0")), "Eski Discord ve Opera GX tespit edilmeliydi.");
    }

    private static void Test11_ActiveOverlayPowerSchemeLock()
    {
        Assert(PowerNative.IsEfficiencyOverlayLocked(PowerNative.OverlayBestPowerEfficiencyGuid),
            "961cc777-... verimlilik kilidi olarak algılanmalıydı.");
        Assert(!PowerNative.IsEfficiencyOverlayLocked(PowerNative.OverlayBalancedGuid),
            "00000000-... dengeli katman kilitli sayılmamalı.");
        Assert(PowerNative.GetOverlayAlignmentTarget(PowerNative.OverlayBestPowerEfficiencyGuid) == PowerNative.OverlayBalancedGuid,
            "Verimlilik kilidi için hedef 00000000-... (Balanced) olmalıydı.");
        Assert(PowerNative.GetOverlayAlignmentTarget(PowerNative.OverlayBalancedGuid) is null,
            "Zaten dengeli iken hizalama hedefi null olmalıydı.");

        var hw = CreateMockHardware(isHetero: true, efficiencyClassCount: 2);
        var improvableLocked = HybridCpuEppModule.EvaluateStatus(hw, epp0: 50, epp1: 50, latEpp1: 0, latPerf1: 100,
            overlayAc: PowerNative.OverlayBestPowerEfficiencyGuid);
        Assert(improvableLocked.State == ModuleState.Improvable,
            "EPP parametreleri hizalanmamışken HybridCpuEpp Improvable olmalıydı.");

        var eppAlignedOverlayLocked = HybridCpuEppModule.EvaluateStatus(hw, epp0: 60, epp1: 20, latEpp1: 0, latPerf1: 100,
            overlayAc: PowerNative.OverlayBestPowerEfficiencyGuid);
        Assert(eppAlignedOverlayLocked.State == ModuleState.Optimal
            && !string.IsNullOrWhiteSpace(eppAlignedOverlayLocked.ConflictWarning),
            "4 powrprof AC parametresi tam iken kilitli overlay sonsuz Improvable/[DRIFT] üretmemeli, ConflictWarning göstermeliydi.");

        var alignedStatus = HybridCpuEppModule.EvaluateStatus(hw, epp0: 60, epp1: 20, latEpp1: 0, latPerf1: 100,
            overlayAc: PowerNative.OverlayBalancedGuid);
        Assert(alignedStatus.State == ModuleState.Optimal && alignedStatus.ConflictWarning is null,
            "Overlay dengeli ve EPP/LatencyHint tam iken Optimal ve uyarısız olmalıydı.");
    }

    private static void Test12_X3DGameDvrAndHagsVramGuard()
    {
        // Dual-CCD Ryzen X3D protection
        Assert(GameModeDvrModule.IsDualCcdRyzenX3D("AMD Ryzen 9 7950X3D 16-Core Processor"), "7950X3D algılanmalıydı.");
        Assert(GameModeDvrModule.IsDualCcdRyzenX3D("AMD Ryzen 9 9950X3D 16-Core Processor"), "9950X3D algılanmalıydı.");
        Assert(GameModeDvrModule.IsDualCcdRyzenX3D("AMD Ryzen 9 7900X3D 12-Core Processor"), "7900X3D algılanmalıydı.");
        Assert(GameModeDvrModule.IsDualCcdRyzenX3D("AMD Ryzen 9 9900X3D 12-Core Processor"), "9900X3D algılanmalıydı.");
        Assert(!GameModeDvrModule.IsDualCcdRyzenX3D("AMD Ryzen 7 9800X3D 8-Core Processor"), "Tek CCD 9800X3D hariç tutulmalıydı.");

        var hwX3d = CreateMockHardware(false, 1) with { CpuName = "AMD Ryzen 9 7950X3D 16-Core Processor" };
        var dvrX3d = GameModeDvrModule.EvaluateStatus(hwX3d, gameMode: 1, appCapture: 1, dvrEnabled: 1);
        Assert(!dvrX3d.AutoRecommended, "Dual-CCD X3D işlemcide GameDVR AutoRecommended=false olmalıydı.");
        Assert(!string.IsNullOrWhiteSpace(dvrX3d.ConflictWarning), "Dual-CCD X3D için bilgilendirme metni olmalıydı.");

        // HAGS VRAM >= 6 GB vs <= 4 GB / single iGPU guard
        var hw8Gb = CreateMockHardware(false, 1) with
        {
            GpuDevices = new[] { new GpuDeviceInfo("NVIDIA GeForce RTX 5070 Laptop GPU", "32.0", "01.01.2026", VramBytes: 8L * 1024 * 1024 * 1024) }
        };
        var (ok8, warn8, _) = GpuPresentationHygieneModule.EvaluateHagsEligibility(hw8Gb);
        Assert(ok8 && warn8 is null, "8 GB dGPU için HAGS AutoRecommended=true olmalıydı.");

        var hw4Gb = CreateMockHardware(false, 1) with
        {
            GpuDevices = new[] { new GpuDeviceInfo("NVIDIA GeForce RTX 3050 Laptop GPU", "32.0", "01.01.2026", VramBytes: 4L * 1024 * 1024 * 1024) }
        };
        var (ok4, warn4, _) = GpuPresentationHygieneModule.EvaluateHagsEligibility(hw4Gb);
        Assert(!ok4 && !string.IsNullOrWhiteSpace(warn4), "4 GB dGPU için HAGS AutoRecommended=false ve uyarı olmalıydı.");

        var hwIgpuOnly = CreateMockHardware(false, 1) with
        {
            GpuDevices = new[] { new GpuDeviceInfo("AMD Radeon(TM) 660M Graphics", "32.0", "01.01.2026", VramBytes: 512L * 1024 * 1024) }
        };
        var (okIgpu, warnIgpu, _) = GpuPresentationHygieneModule.EvaluateHagsEligibility(hwIgpuOnly);
        Assert(!okIgpu && !string.IsNullOrWhiteSpace(warnIgpu), "Tek iGPU sistemde HAGS AutoRecommended=false olmalıydı.");
    }

    private static void Test13_ExtendedBackupManagerAndActivePlanGuard()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTickTests_{Guid.NewGuid():N}");
        string backupDir = Path.Combine(tempRoot, "Backups");
        try
        {
            var bm = new BackupManager(backupDir);
            var doc = new OptimizationBackup
            {
                ModuleId = "extended_test",
                ModuleTitle = "Genişletilmiş Yedek Testi",
                RequiresAdmin = true,
                RegistryEntries = new List<RegistryBackupEntry>
                {
                    new() { Hive = "HKCU", SubKey = @"Software\Test", ValueName = "Dw", Existed = true, Kind = "DWord", DWordValue = 42, SourceModuleId = "extended_test" },
                    new() { Hive = "HKCU", SubKey = @"Software\Test", ValueName = "Qw", Existed = true, Kind = "QWord", QWordValue = 9_000_000_000L, SourceModuleId = "extended_test" },
                    new() { Hive = "HKCU", SubKey = @"Software\Test", ValueName = "Sz", Existed = true, Kind = "String", StringValue = "hello", SourceModuleId = "extended_test" },
                    new() { Hive = "HKCU", SubKey = @"Software\Test", ValueName = "Exp", Existed = true, Kind = "ExpandString", StringValue = "%SystemRoot%\\test", SourceModuleId = "extended_test" },
                    new() { Hive = "HKCU", SubKey = @"Software\Test", ValueName = "Multi", Existed = true, Kind = "MultiString", MultiStringValue = new[] { "A", "B" }, SourceModuleId = "extended_test" },
                    new() { Hive = "HKCU", SubKey = @"Software\Test", ValueName = "Bin", Existed = true, Kind = "Binary", BinaryBase64 = Convert.ToBase64String(new byte[] { 1, 0, 0, 0 }), SourceModuleId = "extended_test" }
                },
                ServiceEntries = new List<ServiceStartTypeBackupEntry>
                {
                    new() { ServiceName = "FvSvc", Existed = true, OriginalStartType = ServiceNative.StartTypeAutomatic, SourceModuleId = "extended_test" }
                },
                ScheduledTaskEntries = new List<ScheduledTaskBackupEntry>
                {
                    new() { TaskPath = @"\Microsoft\Windows\SampleTask", Existed = true, WasEnabled = true, SourceModuleId = "extended_test" }
                },
                JsonFileEntries = new List<JsonFileBackupEntry>
                {
                    new() { FilePath = Path.Combine(tempRoot, "prefs"), Existed = true, OriginalContent = "ui.hardware_acceleration=false", SourceModuleId = "extended_test" }
                }
            };

            string path = bm.SaveBackup(doc);
            Assert(File.Exists(path), "Atomik yedek dosyası oluşturulmalıydı.");
            Assert(!Directory.GetFiles(backupDir, "*.tmp.*").Any(), "Geçici .tmp dosyası artığı kalmamalıydı.");

            var roundTripped = JsonSerializer.Deserialize<OptimizationBackup>(File.ReadAllText(path), BackupManager.JsonOptions);
            Assert(roundTripped is not null, "JSON geri serileştirilemedi.");
            Assert(roundTripped!.RegistryEntries.Count == 6, "6 kayıt türü serileşmeliydi.");
            Assert(roundTripped.RegistryEntries.Single(r => r.Kind == "QWord").QWordValue == 9_000_000_000L, "QWord korunmalıydı.");
            Assert(roundTripped.RegistryEntries.Single(r => r.Kind == "ExpandString").StringValue == "%SystemRoot%\\test", "ExpandString korunmalıydı.");
            Assert(roundTripped.RegistryEntries.Single(r => r.Kind == "MultiString").MultiStringValue?.Length == 2, "MultiString korunmalıydı.");
            Assert(roundTripped.RegistryEntries.Single(r => r.Kind == "Binary").BinaryBase64 == Convert.ToBase64String(new byte[] { 1, 0, 0, 0 }), "Binary base64 korunmalıydı.");
            Assert(roundTripped.ServiceEntries.Count == 1 && roundTripped.ServiceEntries[0].ServiceName == "FvSvc", "ServiceStartTypeBackupEntry korunmalıydı.");
            Assert(roundTripped.ScheduledTaskEntries.Count == 1, "ScheduledTaskBackupEntry korunmalıydı.");
            Assert(roundTripped.JsonFileEntries.Count == 1, "JsonFileBackupEntry korunmalıydı.");

            // RestoreAll active scheme preservation + deleted scheme skipping
            const string currentScheme = "381b4222-f694-41f0-9685-ff5bb260df2e";
            const string oldExistingScheme = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
            const string deletedScheme = "11111111-2222-3333-4444-555555555555";
            var pwrEntries = new List<PowerCfgBackupEntry>
            {
                new() { SchemeGuid = oldExistingScheme, SubGroupGuid = PowerNative.SubUsb.ToString("D"), SettingGuid = PowerNative.UsbSelectiveSuspend.ToString("D"), AcValueIndex = 1 },
                new() { SchemeGuid = deletedScheme, SubGroupGuid = PowerNative.SubUsb.ToString("D"), SettingGuid = PowerNative.UsbSelectiveSuspend.ToString("D"), AcValueIndex = 1 }
            };

            var (applicable, toReactivate) = BackupManager.PlanPowerRestore(
                pwrEntries,
                currentActiveSchemeGuid: currentScheme,
                schemeExists: g => !string.Equals(g, deletedScheme, StringComparison.OrdinalIgnoreCase));

            Assert(applicable.Count == 1 && applicable[0].SchemeGuid == oldExistingScheme, "Silinmiş güç planı atlanmalıydı.");
            Assert(toReactivate is null, "Kullanıcının aktif güç planı eski yedekteki plana zorla değiştirilmemeliydi.");
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static void Test14_ShortUsernamePrivacyMasking()
    {
        string rawPro = "Windows 11 Pro 25H2 | Yol: C:\\Users\\Pro\\AppData\\Local\\Discord\\Discord.exe";
        string maskedPro = OptimizationEngine.SanitizeReportPrivacy(rawPro, @"C:\Users\Pro", "Pro", "DESKTOP-TEST");
        Assert(maskedPro.Contains("Windows 11 Pro 25H2", StringComparison.Ordinal), "'Pro' kullanıcı adı 'Windows 11 Pro' metnini bozmamalı.");
        Assert(maskedPro.Contains(@"%USERPROFILE%\AppData\Local\Discord\Discord.exe", StringComparison.Ordinal), "Tam %USERPROFILE% yolu maskelenmeliydi.");

        string rawAmd = "AMD Ryzen 7 8845HS • C:\\Users\\AMD\\Desktop\\test.md";
        string maskedAmd = OptimizationEngine.SanitizeReportPrivacy(rawAmd, @"C:\Users\AMD", "AMD", "PC-1");
        Assert(maskedAmd.Contains("AMD Ryzen 7 8845HS", StringComparison.Ordinal), "'AMD' kullanıcı adı 'AMD Ryzen' metnini bozmamalı.");
        Assert(maskedAmd.Contains(@"%USERPROFILE%\Desktop\test.md", StringComparison.Ordinal), "AMD profil yolu maskelenmeliydi.");

        string rawCan = "Canlı Tarama: \\Users\\Can\\Documents\\log.txt";
        string maskedCan = OptimizationEngine.SanitizeReportPrivacy(rawCan, @"C:\Users\Can", "Can", "PC-2");
        Assert(maskedCan.Contains("Canlı Tarama", StringComparison.Ordinal), "'Can' kullanıcı adı 'Canlı' kelimesini bozmamalı.");
        Assert(maskedCan.Contains(@"\Users\<USER>\Documents\log.txt", StringComparison.Ordinal), "Yol içindeki Can kullanıcı adı maskelenmeliydi.");
    }

    private static void Test15_ProfileExportImportAndSchemaRejection()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTickTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            var engine = new OptimizationEngine(new BackupManager(Path.Combine(tempRoot, "Backups")));
            var profile = ProfileManager.CreateFromModules(
                new[] { OptimizationEngine.ModWinGamePrioNet, OptimizationEngine.ModMouseRawPrecision },
                profileName: "RekabetciProfil",
                customAppNames: new[] { @"C:\Users\SecretName\Desktop\MyApp.exe", "Discord.exe" });

            // Privacy check: custom app path stripped to filename only!
            Assert(profile.CustomAppNames.Contains("MyApp.exe") && !profile.CustomAppNames.Any(a => a.Contains("SecretName")),
                "Profil hiçbir kullanıcı klasör yolu içermemeliydi.");

            string filePath = Path.Combine(tempRoot, "test.truetick.json");
            ProfileManager.ExportToFile(filePath, profile);
            string rawJson = File.ReadAllText(filePath);
            Assert(!rawJson.Contains("SecretName", StringComparison.OrdinalIgnoreCase), "Dışa aktarılan JSON kişisel yol içermemeliydi.");

            Assert(ProfileManager.TryImportFromFile(filePath, engine.RegisteredModuleIds, out var loaded, out string err) && loaded is not null,
                $"Geçerli profil içe aktarılmalıydı: {err}");
            Assert(loaded!.ModuleIds.Count == 2, "2 modül kimliği geri yüklenmeliydi.");

            // Corrupted / invalid schema rejections
            Assert(!ProfileManager.TryParseAndValidate("{ invalid json", engine.RegisteredModuleIds, out _, out _), "Bozuk JSON reddedilmeliydi.");
            Assert(!ProfileManager.TryParseAndValidate("{\"SchemaVersion\": 99, \"ModuleIds\": [\"win_game_prio_net\"]}", engine.RegisteredModuleIds, out _, out _),
                "Desteklenmeyen SchemaVersion reddedilmeliydi.");
            Assert(!ProfileManager.TryParseAndValidate("{\"SchemaVersion\": 1, \"ModuleIds\": [\"unknown_bad_mod\"]}", engine.RegisteredModuleIds, out _, out _),
                "Bilinmeyen modül kimliği reddedilmeliydi.");
            Assert(!ProfileManager.TryParseAndValidate("{\"SchemaVersion\": 1, \"ModuleIds\": [\"win_game_prio_net\"], \"CustomAppNames\": [\"C:\\\\Users\\\\foo\\\\a.exe\"]}",
                engine.RegisteredModuleIds, out _, out _), "Yol içeren CustomAppNames reddedilmeliydi.");
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static void Test16_DriftAndSmartBottleneckRules()
    {
        // 1. Drift detection: backed-up module reverted to Improvable -> detected; maintenance ignored
        var mockStatuses = new List<OptimizationModuleStatus>
        {
            new(OptimizationEngine.ModWinGamePrioNet, "MMCSS", "Cat", "S", "E", ModuleState.Improvable, "Uygulanabilir", true,
                Array.Empty<SettingDiffRow>(), Array.Empty<string>(), true, null, ModuleTier.Recommended),
            new(OptimizationEngine.ModMouseRawPrecision, "Mouse", "Cat", "S", "E", ModuleState.Optimal, StateLabels.Aktif, false,
                Array.Empty<SettingDiffRow>(), Array.Empty<string>(), true, null, ModuleTier.Recommended),
            new(OptimizationEngine.ModSafeTempCleanup, "Temp", "Cat", "S", "E", ModuleState.Improvable, StateLabels.Uygulanabilir, false,
                Array.Empty<SettingDiffRow>(), Array.Empty<string>(), false, null, ModuleTier.Maintenance)
        };
        var backedUp = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            OptimizationEngine.ModWinGamePrioNet,
            OptimizationEngine.ModMouseRawPrecision,
            OptimizationEngine.ModSafeTempCleanup
        };
        var drifted = OptimizationEngine.DetectDriftedModules(mockStatuses, backedUp);
        Assert(drifted.Count == 1 && drifted[0].Id == OptimizationEngine.ModWinGamePrioNet,
            $"Yalnızca win_game_prio_net drift olarak yakalanmalıydı; gerçek={drifted.Count}");

        // 2. Smart Bottlenecks: Single-Channel RAM + Uptime > 5 days + Battery 60Hz (Info) vs AC 60Hz (Warn)
        var hwBattery = CreateMockHardware(false, 1) with
        {
            IsLaptop = true,
            IsOnBattery = true,
            Memory = new MemorySnapshot(15.2, 12.1, 80, PopulatedSlots: 1, TotalSlots: 2, SpeedMTs: 4800, InstalledGb: 16),
            OsInfo = new OsUptimeSnapshot("Windows 11 Home", TimeSpan.FromDays(6.5), "6 gün 12 sa 0 dk"),
            Displays = new[] { new DisplayDiagnostic(@"\\.\DISPLAY1", "DISPLAY1 (Dahili Ekran)", 1920, 1080, 60, 144, true, true, true) }
        };
        var batteryFindings = HardwareProbe.BuildSmartFindings(hwBattery);
        Assert(batteryFindings.Any(f => f.Key == "ram_single_channel"), "Tek kanal RAM bulgusu üretilmeliydi.");
        Assert(batteryFindings.Any(f => f.Key == "uptime_over_5_days"), "Uptime > 5 gün bulgusu üretilmeliydi.");
        var batDisp = batteryFindings.SingleOrDefault(f => f.Key == "display_battery_60hz");
        Assert(batDisp is not null && batDisp.Severity == "Info", "Pilde 60 Hz uyarı değil Info olmalıydı.");

        var hwAc = hwBattery with { IsOnBattery = false };
        var acFindings = HardwareProbe.BuildSmartFindings(hwAc);
        var acDisp = acFindings.SingleOrDefault(f => f.Key == "display_underclocked");
        Assert(acDisp is not null && acDisp.Severity == "Warn", "Prizde 60 Hz Warn olarak raporlanmalıydı.");

        // 3. VPN / Virtual Adapter filter & Default Gateway priority
        var candidates = new[]
        {
            new HardwareProbe.NetworkCandidate("1", "WireGuard Tunnel", "WireGuard Tunnel Adapter", NetworkInterfaceType.Ethernet, OperationalStatus.Up, 10_000_000_000, true),
            new HardwareProbe.NetworkCandidate("2", "Radmin VPN", "Radmin VPN Ethernet", NetworkInterfaceType.Ethernet, OperationalStatus.Up, 1_000_000_000, true),
            new HardwareProbe.NetworkCandidate("3", "ZeroLink", "Realtek PCIe GbE", NetworkInterfaceType.Ethernet, OperationalStatus.Up, 0, true),
            new HardwareProbe.NetworkCandidate("4", "Wi-Fi", "Intel Wi-Fi 6E AX211", NetworkInterfaceType.Wireless80211, OperationalStatus.Up, 866_000_000, true),
            new HardwareProbe.NetworkCandidate("5", "Ethernet 2", "Realtek Gaming 2.5GbE", NetworkInterfaceType.Ethernet, OperationalStatus.Up, 2_500_000_000, false)
        };
        var chosen = HardwareProbe.SelectBestNetworkCandidate(candidates);
        Assert(chosen is not null && chosen.Id == "4",
            $"VPN/0-speed elenip Default Gateway'li fiziksel Wi-Fi (id=4) seçilmeliydi; gerçek={chosen?.Id}");
    }

    private static void Test17_LaptopPcieMpoMixedHzAndTierSymmetry()
    {
        // 1. 10 Recommended / 8 Optional / 2 Maintenance symmetry check
        var tempDir = Path.Combine(Path.GetTempPath(), $"TrueTickTests_{Guid.NewGuid():N}");
        try
        {
            var engine = new OptimizationEngine(new BackupManager(Path.Combine(tempDir, "Backups")));
            var snap = CreateMockHardware(true, 2);
            var mods = engine.InspectAll(snap);
            int rec = mods.Count(m => m.Tier == ModuleTier.Recommended);
            int opt = mods.Count(m => m.Tier == ModuleTier.Optional);
            int mnt = mods.Count(m => m.Tier == ModuleTier.Maintenance);
            Assert(rec == 10 && opt == 10 && mnt == 2, $"10/10/2 dağılımı bekleniyordu; gerçek={rec}/{opt}/{mnt}");

            var telem = mods.Single(m => m.Id == OptimizationEngine.ModWinTelemetryEdgeGuard);
            Assert(telem.Tier == ModuleTier.Optional && !telem.AutoRecommended,
                "win_telemetry_edge_guard Optional katmanında ve AutoRecommended=false olmalıydı.");
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }

        // 2. Laptop PCIe x8 / x16 -> NO false-positive warning
        var laptopX8 = CreateMockHardware(false, 1) with
        {
            IsLaptop = true,
            GpuDevices = new[] { new GpuDeviceInfo("NVIDIA GeForce RTX 5070 Laptop GPU", "32.0", "01.01.2026", 8L * 1024 * 1024 * 1024, "0001", "PCI\\VEN_10DE", PcieCurrentLinkWidth: 8, PcieMaxLinkWidth: 16) }
        };
        var fLaptopX8 = HardwareProbe.BuildSmartFindings(laptopX8);
        Assert(!fLaptopX8.Any(f => f.Key == "pcie_link_width_drop"), "Laptop x8/x16 için yanlış PCIe uyarısı üretilmemeliydi.");

        // 3. Laptop PCIe x4 / x16 -> Warn expected
        var laptopX4 = laptopX8 with
        {
            GpuDevices = new[] { new GpuDeviceInfo("NVIDIA GeForce RTX 5070 Laptop GPU", "32.0", "01.01.2026", 8L * 1024 * 1024 * 1024, "0001", "PCI\\VEN_10DE", PcieCurrentLinkWidth: 4, PcieMaxLinkWidth: 16) }
        };
        var fLaptopX4 = HardwareProbe.BuildSmartFindings(laptopX4);
        Assert(fLaptopX4.Any(f => f.Key == "pcie_link_width_drop"), "Laptop x4/x16 için PCIe uyarısı üretilmeliydi.");

        // 4. Desktop PCIe x8 / x16 -> Warn expected
        var desktopX8 = laptopX8 with { IsLaptop = false };
        var fDesktopX8 = HardwareProbe.BuildSmartFindings(desktopX8);
        Assert(fDesktopX8.Any(f => f.Key == "pcie_link_width_drop"), "Masaüstü x8/x16 için PCIe uyarısı üretilmeliydi.");

        // 5. MPO-aware Mixed-Hz card
        var mixedDisplays = new[]
        {
            new DisplayDiagnostic(@"\\.\DISPLAY1", "DISPLAY1 (Dahili)", 2560, 1600, 240, 240, true, false, true),
            new DisplayDiagnostic(@"\\.\DISPLAY2", "DISPLAY2 (Harici)", 1920, 1080, 180, 180, false, false, false)
        };
        var hwMpoActive = CreateMockHardware(false, 1) with { Displays = mixedDisplays, IsMpoDisabled = true };
        var mpoActiveCard = HardwareProbe.BuildSmartFindings(hwMpoActive).SingleOrDefault(f => f.Key == "display_mixed_hz");
        Assert(mpoActiveCard is not null && mpoActiveCard.Detail.Contains("zaten etkin", StringComparison.OrdinalIgnoreCase),
            "OverlayTestMode=5 aktifken Mixed-Hz kartı MPO korumasının zaten etkin olduğunu belirtmeliydi.");
        Assert(!mpoActiveCard!.Detail.Contains("değerlendirilebilir", StringComparison.OrdinalIgnoreCase),
            "MPO zaten etkinken öneri metni gösterilmemeliydi.");

        var hwMpoDefault = hwMpoActive with { IsMpoDisabled = false };
        var mpoDefaultCard = HardwareProbe.BuildSmartFindings(hwMpoDefault).SingleOrDefault(f => f.Key == "display_mixed_hz");
        Assert(mpoDefaultCard is not null && mpoDefaultCard.Detail.Contains("değerlendirilebilir", StringComparison.OrdinalIgnoreCase),
            "MPO aktif değilken Mixed-Hz kartı MPO ayarını önerebilmeliydi.");
    }

    private static void Test18_SafeTempCleanupDotNetAndBaseDirExclusion()
    {
        Assert(!SafeTempCleanupModule.IsSafeToCleanPath(@"C:\Users\test\AppData\Local\Temp\.net\TrueTick\abc123\clrjit.dll"),
            @"\.net\ altındaki tek-dosya çıkarım DLL'i temizlikten kesinlikle hariç tutulmalıydı.");
        Assert(!SafeTempCleanupModule.IsSafeToCleanPath(@"C:\Users\test\AppData\Local\Temp\.net"),
            @"\.net kök klasörünün kendisi temizlikten hariç tutulmalıydı.");
        Assert(!SafeTempCleanupModule.IsSafeToCleanPath(@"C:/Users/test/AppData/Local/Temp/.NET/TrueTick/hostfxr.dll"),
            "Büyük/küçük harf ve eğik çizgi farkında .NET klasörü hariç tutulmalıydı.");

        string activeExeFile = Path.Combine(AppContext.BaseDirectory, "TrueTick.dll");
        Assert(!SafeTempCleanupModule.IsSafeToCleanPath(activeExeFile),
            "Aktif AppContext.BaseDirectory içindeki dosya temizlikten hariç tutulmalıydı.");
        Assert(!SafeTempCleanupModule.IsSafeToCleanPath(@"C:\CustomRunDir\sub\native.dll", @"C:\CustomRunDir\"),
            "Özel activeBaseDirectory altındaki dosya hariç tutulmalıydı.");

        Assert(SafeTempCleanupModule.IsSafeToCleanPath(@"C:\Users\test\AppData\Local\Temp\old_log_123.tmp", @"C:\Program Files\TrueTick\"),
            "Normal kilitli olmayan geçici dosya temizlenebilir olmalıydı.");
    }

    private static void Test19_GpuPresentationHygieneNoDwmDvrAndDesktopAmdUlpsGuard()
    {
        var desktopNvWithAmdIgpu = CreateMockHardware(false, 1) with
        {
            IsLaptop = false,
            IsHybridGpu = true,
            GpuDevices = new[]
            {
                new GpuDeviceInfo("NVIDIA GeForce RTX 5070 Ti", "32.0", "01.01.2026", 16L * 1024 * 1024 * 1024, "0000"),
                new GpuDeviceInfo("AMD Radeon(TM) Graphics", "32.0", "01.01.2026", 512L * 1024 * 1024, "0001")
            }
        };

        var mod = new GpuPresentationHygieneModule();
        var status = mod.Inspect(desktopNvWithAmdIgpu);
        Assert(!status.DiffRows.Any(r => r.Label.Contains("DwmDvrEnabledV1", StringComparison.OrdinalIgnoreCase)),
            "GpuPresentationHygiene NVIDIA DwmDvrEnabledV1 anahtarına dokunmamalıydı.");

        Assert(!GpuPresentationHygieneModule.ShouldApplyAmdUlps(desktopNvWithAmdIgpu, desktopNvWithAmdIgpu.GpuDevices[1]),
            "Masaüstü NVIDIA dGPU sistemde boşta duran AMD CPU iGPU için EnableUlps uygulanmamalıydı.");

        var desktopAmdDgpu = new GpuDeviceInfo("AMD Radeon RX 7800 XT", "32.0", "01.01.2026", 16L * 1024 * 1024 * 1024, "0000");
        Assert(GpuPresentationHygieneModule.ShouldApplyAmdUlps(desktopNvWithAmdIgpu, desktopAmdDgpu),
            "Masaüstü gerçek AMD harici GPU için EnableUlps izinli olmalıydı.");

        var laptopWithAmdIgpu = desktopNvWithAmdIgpu with { IsLaptop = true };
        Assert(GpuPresentationHygieneModule.ShouldApplyAmdUlps(laptopWithAmdIgpu, laptopWithAmdIgpu.GpuDevices[1]),
            "Laptop AMD iGPU için EnableUlps izinli olmalıydı.");
    }

    private static void Test20_HybridGpuRoutingDesktopGuard()
    {
        var desktopHybrid = CreateMockHardware(false, 1) with
        {
            IsLaptop = false,
            IsHybridGpu = true
        };

        var (desktopAuto, desktopWarn) = HybridGpuRoutingModule.EvaluateDesktopGuard(desktopHybrid);
        Assert(!desktopAuto, "Masaüstü PC'de (!IsLaptop) hybrid_gpu_routing AutoRecommended=false olmalıydı.");
        Assert(!string.IsNullOrWhiteSpace(desktopWarn) && desktopWarn.Contains("PCIe", StringComparison.OrdinalIgnoreCase),
            "Masaüstü PC'de hybrid_gpu_routing açık PCIe kopyalama uyarısı (ConflictWarning) içermeliydi.");

        var inspectedDesktop = new HybridGpuRoutingModule().Inspect(desktopHybrid);
        Assert(!inspectedDesktop.AutoRecommended && !string.IsNullOrWhiteSpace(inspectedDesktop.ConflictWarning),
            "Inspect çıktısı masaüstü PC'de AutoRecommended=false ve ConflictWarning dönmeliydi.");

        var laptopHybrid = desktopHybrid with { IsLaptop = true };
        var (laptopAuto, laptopWarn) = HybridGpuRoutingModule.EvaluateDesktopGuard(laptopHybrid);
        Assert(laptopAuto && laptopWarn is null, "Laptop hibrit GPU'da AutoRecommended=true ve uyarı null olmalıydı.");
    }

    private static void Test21_WinTelemetryPreserveZeroValue()
    {
        var (writeWhenZero, effZero, labelZero) = WinTelemetryEdgeGuardModule.EvaluateTelemetryTarget(0, 1);
        Assert(!writeWhenZero && effZero == 0 && labelZero.Contains("0") && labelZero.Contains("Korunur", StringComparison.OrdinalIgnoreCase),
            "Mevcut AllowTelemetry=0 iken 1'e yükseltilmemeli ve korunduğu belirtilmeliydi.");

        var (writeWhenEqual, effEqual, _) = WinTelemetryEdgeGuardModule.EvaluateTelemetryTarget(1, 1);
        Assert(!writeWhenEqual && effEqual == 1, "Mevcut AllowTelemetry=1 hedefle eşitken üzerine yazılmamalıydı.");

        var (writeWhenThree, effThree, labelThree) = WinTelemetryEdgeGuardModule.EvaluateTelemetryTarget(3, 1);
        Assert(writeWhenThree && effThree == 1 && labelThree == "1", "Mevcut AllowTelemetry=3 iken hedef 1 yazılmalıydı.");

        var (writeWhenNull, effNull, _) = WinTelemetryEdgeGuardModule.EvaluateTelemetryTarget(null, 1);
        Assert(writeWhenNull && effNull == 1, "AllowTelemetry yokken hedef 1 yazılmalıydı.");
    }

    private static void Test22_DesktopCoreParkingHomogeneousSkipsCpMinCores1()
    {
        var (homogOptimal, homogRows) = DesktopCoreParkingOffModule.EvaluateParkingStatus(
            isHetero: false, cp0: 100, cp1: 0, aspm: 0);
        Assert(homogOptimal, "Homojen CPU'da CPMINCORES=100 ve ASPM=0 iken CPMINCORES1=0 yüzünden suboptimal sayılmamalıydı.");
        Assert(!homogRows.Any(r => r.Label.Contains("CPMINCORES1", StringComparison.OrdinalIgnoreCase)),
            "Homojen CPU'da CPMINCORES1 satırı DiffRows içinde yer almamalıydı.");

        var (heteroOptimal, heteroRows) = DesktopCoreParkingOffModule.EvaluateParkingStatus(
            isHetero: true, cp0: 100, cp1: 0, aspm: 0);
        Assert(!heteroOptimal, "Hibrit CPU'da CPMINCORES1=0 iken suboptimal dönmeliydi.");
        Assert(heteroRows.Any(r => r.Label.Contains("CPMINCORES1", StringComparison.OrdinalIgnoreCase)),
            "Hibrit CPU'da CPMINCORES1 satırı DiffRows içinde yer almalıydı.");
    }

    private static void Test23_NvidiaFvSvcStateLabelClarity()
    {
        var (notAppliedState, notAppliedLabel) = NvidiaFvSvcModule.EvaluateServiceState(
            ServiceNative.StartTypeManual, running: true);
        Assert(notAppliedState == ModuleState.Improvable
            && string.Equals(notAppliedLabel, StateLabels.Uygulanabilir, StringComparison.Ordinal)
            && !string.Equals(notAppliedLabel, StateLabels.Aktif, StringComparison.OrdinalIgnoreCase),
            $"FvSvc çalışırken (modül uygulanmamışken) etiket 'İyileştirilebilir' olmalıydı; gerçek='{notAppliedLabel}'");

        var (appliedState, appliedLabel) = NvidiaFvSvcModule.EvaluateServiceState(
            ServiceNative.StartTypeDisabled, running: false);
        Assert(appliedState == ModuleState.Optimal && string.Equals(appliedLabel, StateLabels.Aktif, StringComparison.Ordinal),
            $"FvSvc devre dışı + durdurulmuşken etiket 'Aktif' olmalıydı; gerçek='{appliedLabel}'");
    }

    private static void Test24_EthernetEeeIntelNicKeysMatching()
    {
        var intelAdapterKeys = new[]
        {
            "EEELinkAdvertisement",
            "ULPMode",
            "ReduceSpeedOnPowerDown",
            "*FlowControl",
            "*InterruptModeration"
        };

        var matched = EthernetEeeGuardModule.MatchSupportedEeeParams(intelAdapterKeys);
        Assert(matched.Count == 3
            && matched.Contains("EEELinkAdvertisement")
            && matched.Contains("ULPMode")
            && matched.Contains("ReduceSpeedOnPowerDown"),
            $"Intel NIC'te yalnızca 3 resmi EEE anahtarı eşleşmeliydi; gerçek={string.Join(",", matched)}");
        Assert(!matched.Contains("*EEE") && !matched.Contains("GigaLite"),
            "Adaptörde bulunmayan Realtek anahtarları uydurulmamalıydı.");
        Assert(!matched.Contains("*FlowControl") && !matched.Contains("*InterruptModeration"),
            "*FlowControl ve *InterruptModeration EEE listesine dahil edilmemeliydi.");
    }

    private static void Test25_BitLockerStatus5To8AndLgHubAudioDetection()
    {
        Assert(HardwareProbe.MapBitLockerStatus(5) == ("Duraklatıldı", false), "BitLocker 5 eşlemesi hatalı.");
        Assert(HardwareProbe.MapBitLockerStatus(6) == ("Kilitli", true), "BitLocker 6 eşlemesi hatalı.");
        Assert(HardwareProbe.MapBitLockerStatus(7) == ("Etkinleştirme Bekliyor", false), "BitLocker 7 eşlemesi hatalı.");
        Assert(HardwareProbe.MapBitLockerStatus(8) == ("Kısmi Şifreli", true), "BitLocker 8 eşlemesi hatalı.");

        var (_, audioSuites) = HardwareProbe.MatchSoftwareSuites(new[] { "lghub_agent" }, Array.Empty<string>());
        Assert(audioSuites.Contains("Logitech G HUB"), "lghub_agent servisi Logitech G HUB olarak tanınmalıydı.");
    }

    private static void Test26_PlainCategoriesAndNoAppNamesOnHybridGpuCard()
    {
        var allowedCategories = new HashSet<string>(StringComparer.Ordinal)
        {
            "Giriş", "Görüntü", "Sistem", "Disk", "Ağ", "Ses", "Bakım"
        };

        var tempDir = Path.Combine(Path.GetTempPath(), $"TrueTickTests_{Guid.NewGuid():N}");
        try
        {
            var engine = new OptimizationEngine(new BackupManager(Path.Combine(tempDir, "Backups")));
            var snap = CreateMockHardware(true, 2) with { IsLaptop = true, IsHybridGpu = true };
            var mods = engine.InspectAll(snap);

            Assert(mods.Count == 22, $"22 modül bekleniyordu; gerçek={mods.Count}");
            foreach (var m in mods)
            {
                Assert(allowedCategories.Contains(m.Category),
                    $"Modül '{m.Id}' izin verilen 7 tekil kategoriden birine sahip olmalıydı; gerçek='{m.Category}'");
            }

            var hybrid = mods.Single(m => m.Id == OptimizationEngine.ModHybridGpuRouting);
            Assert(!hybrid.ShortSummary.Contains("Discord", StringComparison.OrdinalIgnoreCase)
                && !hybrid.ShortSummary.Contains("Spotify", StringComparison.OrdinalIgnoreCase)
                && !hybrid.ShortSummary.Contains("Tarayıcı", StringComparison.OrdinalIgnoreCase),
                $"HybridGpuRouting kart özeti spesifik uygulama adları içermemeliydi; gerçek='{hybrid.ShortSummary}'");
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    private static void Test27_SmartCardSortingAndSafeBaselineProgress()
    {
        static OptimizationModuleStatus Make(string id, string title, string cat, ModuleState state, bool autoRec, ModuleTier tier = ModuleTier.Recommended) =>
            new(id, title, cat, "Özet", "Not", state, state.ToString(), true,
                Array.Empty<SettingDiffRow>(), Array.Empty<string>(), autoRec, null, tier);

        var input = new List<OptimizationModuleStatus>
        {
            Make("na_disk", "Gerekmez Disk", "Disk", ModuleState.NotApplicable, true),
            Make("opt_sys", "Aktif Sistem", "Sistem", ModuleState.Optimal, true),
            Make("man_audio", "Manuel Ses", "Ses", ModuleState.Improvable, false),
            Make("pkg_net", "Pakette Ağ", "Ağ", ModuleState.Improvable, true),
            Make("pkg_input", "Pakette Giriş", "Giriş", ModuleState.Improvable, true),
            Make("opt_manual", "Aktif Manuel", "Görüntü", ModuleState.Optimal, false),
            Make("opt_optional", "İsteğe Bağlı", "Sistem", ModuleState.Optimal, false, ModuleTier.Optional),
            Make("maint_temp", "Bakım", "Bakım", ModuleState.Improvable, false, ModuleTier.Maintenance)
        };

        var orderedRec = OptimizationEngine.OrderTierModulesForScan(input.Where(m => m.Tier == ModuleTier.Recommended));
        var ids = orderedRec.Select(m => m.Id).ToList();
        var expected = new[] { "pkg_input", "pkg_net", "man_audio", "opt_manual", "opt_sys", "na_disk" };
        Assert(ids.SequenceEqual(expected),
            $"Beklenen sıralama [{string.Join(", ", expected)}], gerçek [{string.Join(", ", ids)}]");

        // Safe baseline progress counts ONLY Recommended + AutoRecommended + != NotApplicable:
        // Eligible = { opt_sys (Optimal), pkg_net (Improvable), pkg_input (Improvable) } -> 1 / 3
        var (ready, total) = OptimizationEngine.CalculateSafeBaselineProgress(input);
        Assert(ready == 1 && total == 3,
            $"Güvenli Temel sayacı yalnızca Pakette + uygulanabilir modülleri saymalıydı (1/3); gerçek={ready}/{total}");
    }

    private static void Test28_BottleneckShortcutsAndRecommendedToolTip()
    {
        var hw = CreateMockHardware(false, 1) with
        {
            StorageC = new StorageSnapshot("C:", "Mock NVMe", "NVMe", 500, 20, 96),
            Displays = new[]
            {
                new DisplayDiagnostic(@"\\.\DISPLAY1", "DISPLAY1 (Dahili)", 2560, 1440, 240, 240, true, false, true),
                new DisplayDiagnostic(@"\\.\DISPLAY2", "DISPLAY2 (Harici)", 1920, 1080, 144, 144, false, false, false)
            }
        };

        var findings = HardwareProbe.BuildSmartFindings(hw, 2);
        var mixedHz = findings.SingleOrDefault(f => f.Key == "display_mixed_hz");
        Assert(mixedHz is not null && mixedHz.ActionKey == "open_display" && !string.IsNullOrWhiteSpace(mixedHz.ActionLabel),
            "display_mixed_hz kartı open_display kısayoluna sahip olmalıydı.");

        var diskFull = findings.SingleOrDefault(f => f.Key == "disk_full");
        Assert(diskFull is not null && diskFull.ActionKey == "open_storage" && !string.IsNullOrWhiteSpace(diskFull.ActionLabel),
            "disk_full kartı open_storage kısayoluna sahip olmalıydı.");

        var mods = new List<OptimizationModuleStatus>
        {
            new("a", "Fare Hassasiyeti", "Giriş", "s", "e", ModuleState.Improvable, "Uygulanabilir", false,
                Array.Empty<SettingDiffRow>(), Array.Empty<string>(), true, null, ModuleTier.Recommended),
            new("b", "Manuel Ses", "Ses", "s", "e", ModuleState.Improvable, "Uygulanabilir", true,
                Array.Empty<SettingDiffRow>(), Array.Empty<string>(), false, null, ModuleTier.Recommended),
            new("c", "NVMe Güç", "Disk", "s", "e", ModuleState.Improvable, "Uygulanabilir", true,
                Array.Empty<SettingDiffRow>(), Array.Empty<string>(), true, null, ModuleTier.Recommended)
        };

        string tip = OptimizationEngine.BuildRecommendedApplyToolTip(mods);
        Assert(tip.Contains("• Fare Hassasiyeti") && tip.Contains("• NVMe Güç") && !tip.Contains("Manuel Ses"),
            $"Önerilenleri Uygula ipucu yalnızca Pakette bekleyen modülleri listelemeliydi; gerçek='{tip}'");
    }

    private static void Test29_ServiceDisabledToManualPreservationGuard()
    {
        // 1. Core shared rule: current=4, target=3 -> compliant, no write, "Devre Dışı (4) (Korunur)"
        var guard = ServiceNative.EvaluateStartTypeTarget(ServiceNative.StartTypeDisabled, ServiceNative.StartTypeManual);
        Assert(guard.IsCompliant && !guard.ShouldWrite && guard.TargetLabel == "Devre Dışı (4) (Korunur)",
            $"4 -> 3 koruması başarısız: compliant={guard.IsCompliant}, shouldWrite={guard.ShouldWrite}, label='{guard.TargetLabel}'");

        var autoToManual = ServiceNative.EvaluateStartTypeTarget(ServiceNative.StartTypeAutomatic, ServiceNative.StartTypeManual);
        Assert(!autoToManual.IsCompliant && autoToManual.ShouldWrite && autoToManual.TargetLabel == "Elle (3)",
            $"2 -> 3 hedefi yazılmalıydı: compliant={autoToManual.IsCompliant}, shouldWrite={autoToManual.ShouldWrite}, label='{autoToManual.TargetLabel}'");

        var manualToDisabled = ServiceNative.EvaluateStartTypeTarget(ServiceNative.StartTypeManual, ServiceNative.StartTypeDisabled);
        Assert(!manualToDisabled.IsCompliant && manualToDisabled.ShouldWrite && manualToDisabled.TargetLabel == "Devre Dışı (4)",
            $"3 -> 4 hedefi yazılmalıydı: compliant={manualToDisabled.IsCompliant}, shouldWrite={manualToDisabled.ShouldWrite}");

        // 2. Win11AiWidgetsBrakeModule: WSAIFabricSvc already Disabled (4) -> optimal=true, no write, preserved label
        var (aiOpt, aiWrite, aiRow) = Win11AiWidgetsBrakeModule.EvaluateState(
            clickToDo: 1, aiData: 1, taskbarDa: 0, hasAiSvc: true, aiSvcStart: ServiceNative.StartTypeDisabled);
        Assert(aiOpt && !aiWrite && aiRow is not null
            && aiRow.CurrentValue == "Devre Dışı (4)"
            && aiRow.TargetValue == "Devre Dışı (4) (Korunur)",
            $"Win11AiWidgetsBrake WSAIFabricSvc=4 iken korunmalıydı: opt={aiOpt}, write={aiWrite}, target='{aiRow?.TargetValue}'");

        // 3. OsServicesFastStartupModule: WerSvc=4, InventorySvc=4, DiagTrack=4, SysMain=4 -> optimal=true, zero writes, preserved labels
        var allReadyStates = new (string Name, int TargetStartType, int? CurrentStartType)[]
        {
            ("DiagTrack", ServiceNative.StartTypeDisabled, ServiceNative.StartTypeDisabled),
            ("WerSvc", ServiceNative.StartTypeManual, ServiceNative.StartTypeDisabled),
            ("InventorySvc", ServiceNative.StartTypeManual, ServiceNative.StartTypeDisabled),
            ("SysMain", ServiceNative.StartTypeDisabled, ServiceNative.StartTypeDisabled)
        };
        var (osOpt, osRows, osToWrite) = OsServicesFastStartupModule.EvaluateState(
            hiberboot: 0, lastAccess: unchecked((int)0x80000001), allReadyStates);
        Assert(osOpt, "WerSvc ve InventorySvc zaten Devre Dışı (4) iken OsServicesFastStartup optimal sayılmalıydı.");
        Assert(osToWrite.Count == 0, $"Zaten uyumlu/korunan servislerde yazma listesi boş olmalıydı; gerçek={osToWrite.Count}");

        var werRow = osRows.Single(r => r.Label == "Servis: WerSvc");
        var invRow = osRows.Single(r => r.Label == "Servis: InventorySvc");
        Assert(werRow.CurrentValue == "Devre Dışı (4)" && werRow.TargetValue == "Devre Dışı (4) (Korunur)",
            $"WerSvc DiffRow korunur etiketi bekleniyordu; gerçek='{werRow.TargetValue}'");
        Assert(invRow.CurrentValue == "Devre Dışı (4)" && invRow.TargetValue == "Devre Dışı (4) (Korunur)",
            $"InventorySvc DiffRow korunur etiketi bekleniyordu; gerçek='{invRow.TargetValue}'");

        // 4. Partial case: DiagTrack=2 (needs write), WerSvc=4 (must be skipped/preserved)
        var mixedStates = new (string Name, int TargetStartType, int? CurrentStartType)[]
        {
            ("DiagTrack", ServiceNative.StartTypeDisabled, ServiceNative.StartTypeAutomatic),
            ("WerSvc", ServiceNative.StartTypeManual, ServiceNative.StartTypeDisabled),
            ("InventorySvc", ServiceNative.StartTypeManual, ServiceNative.StartTypeManual)
        };
        var (mixOpt, _, mixToWrite) = OsServicesFastStartupModule.EvaluateState(0, unchecked((int)0x80000001), mixedStates);
        Assert(!mixOpt && mixToWrite.Count == 1 && mixToWrite[0].Name == "DiagTrack",
            $"Yalnızca DiagTrack yazma listesinde olmalıydı; gerçek=[{string.Join(",", mixToWrite.Select(x => x.Name))}]");
    }

    private static void Test30_BackupManagerDiagnosticLoggingAndRotation()
    {
        string prevLogDir = DiagnosticLog.OverrideDirectory ?? string.Empty;
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTick_Test30_{Guid.NewGuid():N}");
        string isolatedLogDir = Path.Combine(tempRoot, "logs");
        string isolatedBackupsDir = Path.Combine(tempRoot, "backups");
        try
        {
            Directory.CreateDirectory(isolatedBackupsDir);
            DiagnosticLog.OverrideDirectory = isolatedLogDir;

            string corruptFile = Path.Combine(isolatedBackupsDir, "20261207_120000_broken.json");
            File.WriteAllText(corruptFile, "{ bozuk json");

            var bm = new BackupManager(isolatedBackupsDir);
            var list = bm.ListBackups();
            Assert(list.Count == 0, "Bozuk JSON yedek listesini çökertmemeli.");

            string logPath = DiagnosticLog.CurrentLogPath;
            Assert(File.Exists(logPath), "Bozuk JSON okuma hatası izole günlüğe yazılmalıydı.");
            string logText = File.ReadAllText(logPath);
            Assert(logText.Contains("BackupManager.ListBackups", StringComparison.Ordinal) && logText.Contains("[WARN]", StringComparison.Ordinal),
                "Günlük kaydı [WARN] ve BackupManager.ListBackups etiketini içermeliydi.");

            // Rotasyon kontrolü (>512 KB olduğunda .1 arşivine dönmeli)
            File.WriteAllText(logPath, new string('X', 520 * 1024));
            DiagnosticLog.Warn("Test30.Rotation", "rotasyon tetikleyici");
            Assert(File.Exists(logPath + ".1"), "512 KB eşiği geçilince truetick.log.1 arşivi oluşmalıydı.");
            Assert(new FileInfo(logPath).Length < 4096, "Yeni truetick.log rotasyon sonrası küçük başlamalıydı.");
        }
        finally
        {
            DiagnosticLog.OverrideDirectory = string.IsNullOrEmpty(prevLogDir) ? null : prevLogDir;
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    private static void Test31_AppInfoSingleSourceVersion()
    {
        Assert(AppInfo.StripBuildMetadata("1.2.0-dev+abcdef123456") == "1.2.0-dev",
            "AppInfo.StripBuildMetadata +commit ekini kırpmalıydı.");
        Assert(AppInfo.StripBuildMetadata("1.2.0") == "1.2.0",
            "AppInfo.StripBuildMetadata sade sürümü korumalıydı.");
        Assert(!string.IsNullOrWhiteSpace(AppInfo.Version) && AppInfo.Version != "0.0.0",
            $"AppInfo.Version geçerli bir sürüm döndürmeliydi; gerçek={AppInfo.Version}");
        Assert(AppInfo.DisplayVersion == $"v{AppInfo.Version}",
            $"AppInfo.DisplayVersion 'v' önekiyle eşleşmeliydi; gerçek={AppInfo.DisplayVersion}");
        Assert(AppInfo.FullTitle == $"TrueTick v{AppInfo.Version}",
            $"AppInfo.FullTitle hatalı: {AppInfo.FullTitle}");
        Assert(!AppInfo.Version.Contains('+'),
            $"AppInfo.Version commit eki içermemeli: {AppInfo.Version}");
    }

    private static void Test32_SafeRestartCommandBuilder()
    {
        string expectedShutdown = Path.Combine(Environment.SystemDirectory, "shutdown.exe");
        var (exe, args) = TrueTick.MainWindow.BuildSafeRestartCommand(0);
        Assert(string.Equals(exe, expectedShutdown, StringComparison.OrdinalIgnoreCase)
            && args.Contains("/r /t 5", StringComparison.Ordinal) && !args.Contains("/t 0", StringComparison.Ordinal),
            $"Güvenli yeniden başlatma tam SystemDirectory shutdown.exe yolu ve en az 5 sn bekleme vermeliydi; gerçek={exe} {args}");

        var (abortExe, abortArgs) = TrueTick.MainWindow.BuildAbortRestartCommand();
        Assert(string.Equals(abortExe, expectedShutdown, StringComparison.OrdinalIgnoreCase) && abortArgs == "/a",
            $"İptal komutu tam SystemDirectory shutdown.exe /a olmalıydı; gerçek={abortExe} {abortArgs}");
    }

    private static void Test33_FourStateVocabularyAndTitleJargonGuard()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test33_{Guid.NewGuid():N}");
        try
        {
            var bm = new BackupManager(tempDir);
            var engine = new OptimizationEngine(bm);
            var hw = CreateMockHardware(isHetero: true, efficiencyClassCount: 2);
            var statuses = engine.InspectAll(hw);

            string[] forbiddenTitleTokens = { "(RSC)", "(MPO)", "NVMe", "CrashDump" };
            foreach (var st in statuses)
            {
                Assert(StateLabels.Allowed.Contains(st.StateLabel),
                    $"Modül '{st.Id}' geçersiz StateLabel döndürdü: '{st.StateLabel}'");
                foreach (string token in forbiddenTitleTokens)
                {
                    Assert(!st.Title.Contains(token, StringComparison.OrdinalIgnoreCase),
                        $"Modül başlığı '{st.Title}' yasaklı teknik kısaltma içeriyor: '{token}'");
                }
            }
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test34_ThemeHygieneAndFontScaleGuard()
    {
        // Deterministically locate src/TrueTick via TrueTick.csproj climbing from AppContext.BaseDirectory (CWD-independent)
        string? dir = AppContext.BaseDirectory;
        string? srcDir = null;
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir, "src", "TrueTick");
            if (File.Exists(Path.Combine(candidate, "TrueTick.csproj")))
            {
                srcDir = candidate;
                break;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        Assert(srcDir is not null, "src/TrueTick/TrueTick.csproj bulunamadı.");

        foreach (string csFile in Directory.GetFiles(srcDir!, "*.cs", SearchOption.AllDirectories))
        {
            if (csFile.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                || csFile.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                continue;
            string content = File.ReadAllText(csFile);
            Assert(!content.Contains("MessageBox", StringComparison.Ordinal),
                $"Beyaz MessageBox kullanımı tespit edildi: {csFile}");
            Assert(!content.Contains("#59461E", StringComparison.OrdinalIgnoreCase),
                $"Sabit #59461E hex tespit edildi: {csFile}");
        }

        var allowedFonts = new HashSet<string>(StringComparer.Ordinal) { "10", "11.5", "13", "15", "20" };
        var fontRegex = new System.Text.RegularExpressions.Regex(@"(?:FontSize=""|Property=""FontSize""\s+Value="")([\d.]+)""");
        foreach (string xamlFile in Directory.GetFiles(srcDir!, "*.xaml", SearchOption.AllDirectories))
        {
            if (xamlFile.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                || xamlFile.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                continue;
            string content = File.ReadAllText(xamlFile);
            Assert(!content.Contains("#59461E", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(xamlFile).Equals("App.xaml", StringComparison.OrdinalIgnoreCase),
                $"Sabit #59461E hex XAML içinde fırça dışı kullanıldı: {xamlFile}");
            foreach (System.Text.RegularExpressions.Match m in fontRegex.Matches(content))
            {
                string sz = m.Groups[1].Value;
                Assert(allowedFonts.Contains(sz),
                    $"5 kademeli ölçek dışı FontSize='{sz}' bulundu: {xamlFile}");
            }
        }
    }

    private static void Test35_AppSessionStateAndChangedEvent()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test35_{Guid.NewGuid():N}");
        try
        {
            var bm = new BackupManager(tempDir);
            var session = new AppSession(bm);
            int changedCount = 0;
            session.Changed += (_, _) => changedCount++;

            var hw = CreateMockHardware(isHetero: true, efficiencyClassCount: 2);
            var mods = session.Engine.InspectAll(hw);
            session.UpdateSnapshot(hw, mods, recomputeSortOrder: true);

            Assert(changedCount == 1, $"UpdateSnapshot Changed olayını 1 kez tetiklemeliydi; gerçek={changedCount}");
            Assert(ReferenceEquals(session.Hardware, hw), "AppSession.Hardware güncellenmeliydi.");
            Assert(session.Modules.Count == mods.Count && session.ModuleMap.Count == mods.Count,
                "AppSession.Modules ve ModuleMap eşleşmeliydi.");
            Assert(session.TryGetModule(OptimizationEngine.ModSafeTempCleanup, out var tempMod) && tempMod is not null,
                "TryGetModule bakım modülünü bulmalıydı.");
            Assert(session.GetOrderedModulesForTier(ModuleTier.Maintenance).Count == 2,
                "Maintenance katmanında 2 modül bekleniyordu.");

            session.SetPendingReboot(true);
            Assert(session.PendingReboot && changedCount == 2, "SetPendingReboot(true) durumu ve Changed olayını güncellemeliydi.");

            session.SetPendingReboot(true);
            Assert(changedCount == 2, "Aynı PendingReboot değeri tekrar Changed tetiklememeliydi.");

            session.SetBusy("test_mod", isRevert: true);
            Assert(session.BusyModuleId == "test_mod" && session.IsBusyRevert && changedCount == 3,
                "SetBusy durumu ve Changed olayını güncellemeliydi.");

            session.SetBusy(null);
            Assert(session.BusyModuleId is null && !session.IsBusyRevert && changedCount == 4,
                "SetBusy(null) meşguliyet durumunu temizlemeliydi.");
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test36_SafeAsyncErrorLoggingAndCancellation()
    {
        string prevLogDir = DiagnosticLog.OverrideDirectory ?? string.Empty;
        string tempLogDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test36_{Guid.NewGuid():N}");
        try
        {
            DiagnosticLog.OverrideDirectory = tempLogDir;

            Exception? captured = null;
            bool okResult = SafeAsync.RunCoreAsync(
                "Test36.Success",
                () => Task.CompletedTask,
                ex => captured = ex).GetAwaiter().GetResult();
            Assert(okResult && captured is null, "Başarılı SafeAsync true dönmeli ve onError tetiklememeliydi.");

            bool cancelResult = SafeAsync.RunCoreAsync(
                "Test36.Cancel",
                () => throw new OperationCanceledException("İptal testi"),
                ex => captured = ex).GetAwaiter().GetResult();
            Assert(cancelResult && captured is null, "OperationCanceledException sessizce kapanmalıydı.");
            Assert(!File.Exists(DiagnosticLog.CurrentLogPath), "İptal durumunda hata günlüğü oluşturulmamalıydı.");

            bool failResult = SafeAsync.RunCoreAsync(
                "Test36.Boom",
                () => throw new InvalidOperationException("Beklenmeyen test hatası"),
                ex => captured = ex).GetAwaiter().GetResult();
            Assert(!failResult, "Beklenmeyen istisnada SafeAsync false dönmeliydi.");
            Assert(captured is InvalidOperationException && captured.Message.Contains("Beklenmeyen test hatası", StringComparison.Ordinal),
                "SafeAsync onError callback'ini çağırmalıydı.");
            Assert(File.Exists(DiagnosticLog.CurrentLogPath), "Beklenmeyen istisna DiagnosticLog dosyasına yazılmalıydı.");
            string logText = File.ReadAllText(DiagnosticLog.CurrentLogPath);
            Assert(logText.Contains("[ERROR]", StringComparison.Ordinal) && logText.Contains("Test36.Boom", StringComparison.Ordinal),
                "DiagnosticLog kaydı [ERROR] ve Test36.Boom içermeliydi.");
        }
        finally
        {
            DiagnosticLog.OverrideDirectory = string.IsNullOrEmpty(prevLogDir) ? null : prevLogDir;
            try { if (Directory.Exists(tempLogDir)) Directory.Delete(tempLogDir, recursive: true); } catch { }
        }
    }

    private static void Test37_StringsCoreKeysIntegrity()
    {
        var entries = Strings.GetCoreEntries();
        Assert(entries.Count >= 20, $"Strings temel sözlüğü en az 20 anahtar içermeliydi; gerçek={entries.Count}");
        foreach (var kv in entries)
        {
            Assert(!string.IsNullOrWhiteSpace(kv.Value), $"Strings.{kv.Key} boş veya null olamaz.");
        }

        Assert(Strings.TabOverview == "Özet"
            && Strings.TabOptimizations == "Optimizasyon"
            && Strings.TabDiagnostics == "Tanılama"
            && Strings.TabMaintenance == "Bakım"
            && Strings.TabBackups == "Yedekler",
            "5 üst sekme adı anayasayla birebir eşleşmeliydi.");
        Assert(Strings.StatusLogFormat(7) == "Günlük (7)", "StatusLogFormat çıktısı hatalı.");
        Assert(Strings.BaselineProgressFormat(8, 10) == "Temel Ayarlar: 8 / 10 Aktif", "BaselineProgressFormat çıktısı hatalı.");
        Assert(!string.IsNullOrWhiteSpace(Strings.BackupsPreviewHeaderFormat("Test", 3)), "BackupsPreviewHeaderFormat boş olmamalı.");
        Assert(!string.IsNullOrWhiteSpace(Strings.UnexpectedErrorToastFormat("deneme")), "UnexpectedErrorToastFormat boş olmamalı.");
    }

    private static void Test38_TaskbarDaMachinePolicyAndNoFalseDrift()
    {
        // 1. Resmi HKLM makine politikası (AllowNewsAndInterests=0) etkinse, TaskbarDa=1 veya null olsa bile Optimal olmalı
        var (optAclSkipped, _, _) = Win11AiWidgetsBrakeModule.EvaluateState(
            clickToDo: 1,
            aiData: 1,
            taskbarDa: 1,
            hasAiSvc: true,
            aiSvcStart: ServiceNative.StartTypeManual,
            allowNewsAndInterests: 0);
        Assert(optAclSkipped, "AllowNewsAndInterests=0 iken ACL nedeniyle TaskbarDa=1 kalsa bile modül Optimal olmalıydı.");

        var (optTaskbarNull, _, _) = Win11AiWidgetsBrakeModule.EvaluateState(
            clickToDo: 1,
            aiData: 1,
            taskbarDa: null,
            hasAiSvc: false,
            aiSvcStart: null,
            allowNewsAndInterests: 0);
        Assert(optTaskbarNull, "AllowNewsAndInterests=0 ve TaskbarDa=null iken modül Optimal olmalıydı.");

        // 2. Optimal durumdaki modül yedeği olsa bile sahte [DRIFT] üretmemeli
        var aiOptimalStatus = new OptimizationModuleStatus(
            Id: OptimizationEngine.ModWin11AiWidgetsBrake,
            Title: "Windows 11 AI & Widgets Freni",
            Category: "Sistem",
            ShortSummary: "Test",
            EngineeringNote: "Test",
            State: ModuleState.Optimal,
            StateLabel: StateLabels.Aktif,
            RequiresAdmin: true,
            DiffRows: Array.Empty<SettingDiffRow>(),
            AffectedItems: Array.Empty<string>(),
            AutoRecommended: false,
            Tier: ModuleTier.Optional);

        var drifted = OptimizationEngine.DetectDriftedModules(
            new[] { aiOptimalStatus },
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { OptimizationEngine.ModWin11AiWidgetsBrake });
        Assert(drifted.Count == 0, "AllowNewsAndInterests=0 ile Optimal olan modül asla [DRIFT] üretmemeliydi.");

        // 3. Makine politikası açık (1) ise TaskbarDa=0 olsa bile Optimal olmamalı
        var (policyEnabled, _, _) = Win11AiWidgetsBrakeModule.EvaluateState(
            clickToDo: 1,
            aiData: 1,
            taskbarDa: 0,
            hasAiSvc: false,
            aiSvcStart: null,
            allowNewsAndInterests: 1);
        Assert(!policyEnabled, "AllowNewsAndInterests=1 iken modül Optimal sayılmamalıydı.");
        // 4. TaskbarDa=0 ile zaten Optimal olan sistemde AllowNewsAndInterests hedef metni dürüstçe Korunur göstermeli
        string preservedTarget = Win11AiWidgetsBrakeModule.FormatAllowNewsTarget(allowNewsAndInterests: null, taskbarDa: 0);
        Assert(preservedTarget == Strings.WidgetsPreservedByTaskbarDa,
            $"TaskbarDa=0 ile kapalı sistemde AllowNewsAndInterests hedefi '{Strings.WidgetsPreservedByTaskbarDa}' olmalıydı; gerçek='{preservedTarget}'");
    }

    private static void Test39_CrossAccountElevationAndHkcuLock()
    {
        const string userSid = "S-1-5-21-1111111111-2222222222-3333333333-1001";
        const string otherAdminSid = "S-1-5-21-1111111111-2222222222-3333333333-500";

        // 1. --elevating --caller-sid üretimi ve ayrıştırması
        string builtArgs = ElevationGuard.BuildElevationArguments(userSid);
        Assert(builtArgs == $"--elevating --caller-sid {userSid}", $"Beklenmeyen argüman dizgesi: {builtArgs}");

        var (isElev1, parsedSid1) = ElevationGuard.ParseCommandLineArgs(builtArgs.Split(' '));
        Assert(isElev1 && parsedSid1 == userSid, "Boşlukla ayrılmış --caller-sid doğru okunmalıydı.");

        var (isElev2, parsedSid2) = ElevationGuard.ParseCommandLineArgs(new[] { "--elevating", $"--caller-sid={userSid}" });
        Assert(isElev2 && parsedSid2 == userSid, "Eşittir biçimli --caller-sid= doğru okunmalıydı.");

        var (_, invalidSid) = ElevationGuard.ParseCommandLineArgs(new[] { "--elevating", "--caller-sid", "not-a-sid;calc" });
        Assert(invalidSid is null, "Geçersiz SID reddedilmeliydi.");

        // 2. SID eşleşme ve dışarıdan yükseltme (explorer / oturum sahibi) kuralları
        var sameUserElev = ElevationGuard.Evaluate(isAdministrator: true, processUserSid: userSid, callerSid: userSid, interactiveDesktopSid: null);
        Assert(!sameUserElev.IsCrossAccountElevation, "Aynı kullanıcı UAC yükseltmesinde HKCU kilitlenmemeliydi.");

        var crossViaArg = ElevationGuard.Evaluate(isAdministrator: true, processUserSid: otherAdminSid, callerSid: userSid, interactiveDesktopSid: null);
        Assert(crossViaArg.IsCrossAccountElevation && !string.IsNullOrWhiteSpace(crossViaArg.LockReason),
            "--elevating --caller-sid farklı kullanıcı olduğunda HKCU kilitlenmeliydi.");

        var crossViaExternal = ElevationGuard.Evaluate(isAdministrator: true, processUserSid: otherAdminSid, callerSid: null, interactiveDesktopSid: userSid);
        Assert(crossViaExternal.IsCrossAccountElevation, "Dışarıdan farklı hesapla yükseltmede oturum sahibi uyuşmazlığı HKCU'yu kilitlemeliydi.");

        var sameViaExternal = ElevationGuard.Evaluate(isAdministrator: true, processUserSid: userSid, callerSid: null, interactiveDesktopSid: userSid);
        Assert(!sameViaExternal.IsCrossAccountElevation, "Dışarıdan aynı hesapla yükseltmede HKCU kilitlenmemeliydi.");

        var standardUser = ElevationGuard.Evaluate(isAdministrator: false, processUserSid: userSid, callerSid: otherAdminSid, interactiveDesktopSid: otherAdminSid);
        Assert(!standardUser.IsCrossAccountElevation, "Standart kullanıcıda farklı-hesap kilidi tetiklenmemeliydi.");

        // 3. OptimizationEngine + BackupManager farklı-hesap HKCU engeli
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test39_{Guid.NewGuid():N}");
        try
        {
            var bm = new BackupManager(tempDir);
            var engine = new OptimizationEngine(bm, crossViaArg);
            var hw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1);

            var statuses = engine.InspectAll(hw).ToDictionary(m => m.Id, StringComparer.OrdinalIgnoreCase);
            Assert(statuses[OptimizationEngine.ModMouseRawPrecision].IsHkcuLocked
                && !statuses[OptimizationEngine.ModMouseRawPrecision].AutoRecommended,
                "MouseRawPrecision (HKCU) farklı hesapta kilitlenmeli ve paketten çıkarılmalıydı.");
            Assert(statuses[OptimizationEngine.ModGameModeDvr].IsHkcuLocked, "GameModeDvr (HKCU) kilitlenmeliydi.");
            Assert(statuses[OptimizationEngine.ModGpuPresentationHygiene].IsHkcuLocked, "GpuPresentationHygiene (HKCU) kilitlenmeliydi.");
            Assert(statuses[OptimizationEngine.ModHybridGpuRouting].IsHkcuLocked, "HybridGpuRouting (HKCU) kilitlenmeliydi.");
            Assert(statuses[OptimizationEngine.ModBrokenTweakRepair].IsHkcuLocked, "BrokenTweakRepair (HKCU) kilitlenmeliydi.");
            Assert(!statuses[OptimizationEngine.ModWinGamePrioNet].IsHkcuLocked, "Yalnızca HKLM yazan WinGamePrioNet kilitlenmemeliydi.");
            Assert(!statuses[OptimizationEngine.ModWin11AiWidgetsBrake].IsHkcuLocked, "Birincil HKLM makine politikası kullanan Win11AiWidgetsBrake kilitlenmemeliydi.");

            var applyBlocked = engine.Apply(OptimizationEngine.ModMouseRawPrecision, hw);
            Assert(!applyBlocked.Success && !applyBlocked.RequiresElevation, "Farklı hesapta HKCU modülü Apply engellenmeliydi.");

            var revertBlocked = engine.Revert(OptimizationEngine.ModGameModeDvr, hw);
            Assert(!revertBlocked.Success && !revertBlocked.RequiresElevation, "Farklı hesapta HKCU modülü Revert engellenmeliydi.");

            var hkcuBackup = new OptimizationBackup
            {
                ModuleId = OptimizationEngine.ModMouseRawPrecision,
                ModuleTitle = "Fare",
                RegistryEntries = new List<RegistryBackupEntry>
                {
                    new() { Hive = "HKCU", SubKey = @"Control Panel\Mouse", ValueName = "MouseSpeed", Existed = true, Kind = "String", StringValue = "1" }
                }
            };
            var restoreBlocked = bm.RestoreBackup(hkcuBackup, isAdmin: true, isCrossAccountElevation: true);
            Assert(!restoreBlocked.Success, "Farklı hesapta HKCU yedeği geri yükleme engellenmeliydi.");
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test40_AdvisorEngineBriefingAndCautionNotNeededSeparation()
    {
        // 1. Çok sayıda bulguda en fazla 3 öncelikli eylem sınırı
        var noisyHw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1) with
        {
            IsLaptop = false,
            IsOnBattery = false,
            Displays = new[] { new DisplayDiagnostic(@"\\.\DISPLAY1", "DISPLAY1 (144HzPanel)", 1920, 1080, 60, 144, true, true) },
            Memory = new MemorySnapshot(15.5, 13.0, 84, 2, 1, 2133, 16),
            StorageC = new StorageSnapshot("C:", "Mock NVMe", "NVMe", 500, 40, 92),
            OsInfo = new OsUptimeSnapshot("Windows 11 Pro", TimeSpan.FromDays(9), "9 gün 0 sa"),
            StartupAppCount = 15,
            IsHpetForced = true,
            IsTrimEnabled = false
        };

        var sampleModules = new[]
        {
            new OptimizationModuleStatus(
                Id: OptimizationEngine.ModWinGamePrioNet, Title: "Oyun Zamanlayıcı Önceliği", Category: "Sistem",
                ShortSummary: "Özet", EngineeringNote: "Not", State: ModuleState.Improvable, StateLabel: StateLabels.Uygulanabilir,
                RequiresAdmin: true, DiffRows: Array.Empty<SettingDiffRow>(), AffectedItems: Array.Empty<string>(),
                AutoRecommended: true, Tier: ModuleTier.Recommended),
            new OptimizationModuleStatus(
                Id: OptimizationEngine.ModAudioPureStereo, Title: "Saf Stereo Ses Çıkışı", Category: "Ses",
                ShortSummary: "Özet", EngineeringNote: "Not", State: ModuleState.Improvable, StateLabel: StateLabels.Manuel,
                RequiresAdmin: true, DiffRows: Array.Empty<SettingDiffRow>(), AffectedItems: Array.Empty<string>(),
                AutoRecommended: false, ConflictWarning: "SteelSeries GG/Sonar tespit edildi.", Tier: ModuleTier.Recommended),
            new OptimizationModuleStatus(
                Id: OptimizationEngine.ModHybridCpuEpp, Title: "Hibrit İşlemci Dengesi", Category: "Sistem",
                ShortSummary: "Özet", EngineeringNote: "Not", State: ModuleState.NotApplicable, StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: true, DiffRows: Array.Empty<SettingDiffRow>(), AffectedItems: Array.Empty<string>(),
                AutoRecommended: false, Tier: ModuleTier.Recommended),
            new OptimizationModuleStatus(
                Id: OptimizationEngine.ModDwmMpoToggle, Title: "Çoklu Ekran Akıcılık", Category: "Görüntü",
                ShortSummary: "Özet", EngineeringNote: "Not", State: ModuleState.Improvable, StateLabel: StateLabels.Uygulanabilir,
                RequiresAdmin: true, DiffRows: Array.Empty<SettingDiffRow>(), AffectedItems: Array.Empty<string>(),
                AutoRecommended: false, Tier: ModuleTier.Optional, TradeoffNote: "Ödünleşim notu")
        };

        var briefing = AdvisorEngine.BuildOverviewBriefing(noisyHw, sampleModules);
        Assert(briefing.PriorityActions.Count == AdvisorEngine.MaxPriorityActions,
            $"Özet brifingi en fazla 3 öncelikli eylem göstermeliydi; gerçek={briefing.PriorityActions.Count}");
        Assert(briefing.TotalFindingsCount > AdvisorEngine.MaxPriorityActions,
            $"Toplam bulgu 3'ten fazla olmalıydı; gerçek={briefing.TotalFindingsCount}");
        Assert(briefing.PriorityActions[0].Key == "fix_display_hz"
            && AdvisorEngine.TryParseFixHzActionKey(briefing.PriorityActions[0].ActionKey, out string targetDev)
            && targetDev == @"\\.\DISPLAY1",
            "Prizde düşük Hz ekran ilk öncelikli eylem olarak tek tık Hz aksiyonu üretmeliydi.");

        // 2. Pilde çalışan laptopta tek tık Hz düzeltme eylemi ASLA gösterilmemeli
        var batteryLaptop = noisyHw with
        {
            IsLaptop = true,
            IsOnBattery = true,
            DeviceTypeLabel = "Dizüstü (Pilde)"
        };
        Assert(!DisplayRefreshService.CanOfferRefreshFix(batteryLaptop, batteryLaptop.Displays[0]),
            "Pilde çalışan laptopta CanOfferRefreshFix false dönmeliydi.");
        var batteryBriefing = AdvisorEngine.BuildOverviewBriefing(batteryLaptop, sampleModules);
        Assert(!batteryBriefing.PriorityActions.Any(a => a.Key == "fix_display_hz"),
            "Pilde çalışan laptop brifinginde fix_display_hz eylemi olmamalıydı.");

        // 3. Caution / NotNeeded / Standard ayrımı + kart yüzeyinde yasaklı teknik jargon yokluğu
        var stdAdvice = AdvisorEngine.ClassifyModule(sampleModules[0], noisyHw);
        var cautionRecAdvice = AdvisorEngine.ClassifyModule(sampleModules[1], noisyHw);
        var notNeededAdvice = AdvisorEngine.ClassifyModule(sampleModules[2], noisyHw);
        var cautionOptAdvice = AdvisorEngine.ClassifyModule(sampleModules[3], noisyHw);

        Assert(stdAdvice.Kind == ModuleAdviceKind.Standard && stdAdvice.CautionNote is null, "Paketteki modül Standard olmalıydı.");
        Assert(cautionRecAdvice.Kind == ModuleAdviceKind.Caution && !string.IsNullOrWhiteSpace(cautionRecAdvice.CautionNote),
            "Manuel korumalı modül Caution olmalıydı.");
        Assert(!cautionRecAdvice.CautionNote!.Contains("SteelSeries", StringComparison.OrdinalIgnoreCase),
            $"Caution kart notu spesifik uygulama adı içermemeliydi: '{cautionRecAdvice.CautionNote}'");
        Assert(notNeededAdvice.Kind == ModuleAdviceKind.NotNeeded && !string.IsNullOrWhiteSpace(notNeededAdvice.NotNeededReason),
            "NotApplicable modül NotNeeded olmalıydı.");
        Assert(cautionOptAdvice.Kind == ModuleAdviceKind.Caution && !string.IsNullOrWhiteSpace(cautionOptAdvice.CautionNote),
            "Tradeoff'lu Optional modül Caution olmalıydı.");
        Assert(!cautionOptAdvice.CautionNote!.Contains("MPO", StringComparison.OrdinalIgnoreCase),
            $"Caution kart notu teknik kısaltma içermemeliydi: '{cautionOptAdvice.CautionNote}'");

        var (primary, notNeeded) = AdvisorEngine.PartitionTierModules(sampleModules.Where(m => m.Tier == ModuleTier.Recommended), noisyHw);
        Assert(primary.Count == 2 && notNeeded.Count == 1 && notNeeded[0].Id == OptimizationEngine.ModHybridCpuEpp,
            "PartitionTierModules NotNeeded kartlarını ayrı bölüme ayırmalıydı.");
    }

    private sealed class MockDisplayModeBackend : IDisplayModeBackend
    {
        public DisplayModeSpec CurrentMode { get; set; }
        public DisplayModeSpec MaxMode { get; set; }
        public bool TestSucceeds { get; set; } = true;
        public bool ApplySucceeds { get; set; } = true;
        public List<(int Hz, bool Persist)> ApplyCalls { get; } = new();
        public int TestCallCount { get; private set; }

        public MockDisplayModeBackend(DisplayModeSpec current, DisplayModeSpec max)
        {
            CurrentMode = current;
            MaxMode = max;
        }

        public DisplayModeSpec? GetCurrentMode(string deviceName) => CurrentMode;
        public DisplayModeSpec? FindHighestSupportedModeAtSameResolution(string deviceName, DisplayModeSpec currentMode) => MaxMode;

        public bool TestMode(DisplayModeSpec mode, out int nativeCode)
        {
            TestCallCount++;
            nativeCode = TestSucceeds ? 0 : -2;
            return TestSucceeds;
        }

        public bool ApplyMode(DisplayModeSpec mode, bool persistToRegistry, out int nativeCode)
        {
            ApplyCalls.Add((mode.FrequencyHz, persistToRegistry));
            if (!ApplySucceeds)
            {
                nativeCode = -1;
                return false;
            }
            CurrentMode = mode;
            nativeCode = 0;
            return true;
        }
    }

    private static void Test41_DisplayRefreshConfirmationAndAutoRevert()
    {
        Assert(DisplayRefreshService.ConfirmationTimeoutSeconds == 15,
            "Onay geri sayımı 15 saniye olarak sabitlenmeliydi.");

        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTick_Test41_{Guid.NewGuid():N}");
        string backupDir = Path.Combine(tempRoot, "Backups");
        try
        {
            var bm = new BackupManager(backupDir);
            var mode60 = new DisplayModeSpec(@"\\.\DISPLAY1", 1920, 1080, 32, 60);
            var mode144 = new DisplayModeSpec(@"\\.\DISPLAY1", 1920, 1080, 32, 144);

            // 1. Pilde engeli
            var batBackend = new MockDisplayModeBackend(mode60, mode144);
            var batRes = DisplayRefreshService.TryApplyWithConfirmationAsync(
                batBackend, bm, mode60.DeviceName, "Dahili Ekran", isOnBattery: true,
                (_, _, _) => Task.FromResult(DisplayConfirmDecision.Confirmed)).GetAwaiter().GetResult();
            Assert(!batRes.Success && batBackend.TestCallCount == 0 && batBackend.ApplyCalls.Count == 0,
                "Pilde çalışırken CDS_TEST veya ApplyMode çağrılmamalıydı.");

            // 2. CDS_TEST başarısız -> hiçbir mod değişikliği yok
            var badTestBackend = new MockDisplayModeBackend(mode60, mode144) { TestSucceeds = false };
            var badTestRes = DisplayRefreshService.TryApplyWithConfirmationAsync(
                badTestBackend, bm, mode60.DeviceName, "Monitör", isOnBattery: false,
                (_, _, _) => Task.FromResult(DisplayConfirmDecision.Confirmed)).GetAwaiter().GetResult();
            Assert(!badTestRes.Success && badTestBackend.TestCallCount == 1 && badTestBackend.ApplyCalls.Count == 0,
                "CDS_TEST başarısızsa ekran modu değiştirilmemeliydi.");

            // 3. Kullanıcı iptal ederse önceki moda (60 Hz) otomatik geri dönüş
            var cancelBackend = new MockDisplayModeBackend(mode60, mode144);
            var cancelRes = DisplayRefreshService.TryApplyWithConfirmationAsync(
                cancelBackend, bm, mode60.DeviceName, "Monitör", isOnBattery: false,
                (_, _, _) => Task.FromResult(DisplayConfirmDecision.Cancelled)).GetAwaiter().GetResult();
            Assert(!cancelRes.Success && cancelRes.Reverted && !cancelRes.TimedOut,
                "İptalde Success=false, Reverted=true, TimedOut=false dönmeliydi.");
            Assert(cancelBackend.CurrentMode.FrequencyHz == 60, "İptal sonrası ekran 60 Hz'e geri dönmeliydi.");
            Assert(cancelBackend.ApplyCalls.Count == 2
                && cancelBackend.ApplyCalls[0] == (144, false)
                && cancelBackend.ApplyCalls[1] == (60, true),
                "İptal akışı önce geçici 144 Hz, sonra kalıcı 60 Hz geri dönüş yapmalıydı.");
            Assert(bm.ListBackups().Count == 0, "İptal edilen işlemde yedek dosyası oluşturulmamalıydı.");

            // 4. Zaman aşımı (kullanıcı yanıt vermediğinde otomatik 60 Hz geri dönüş)
            var timeoutBackend = new MockDisplayModeBackend(mode60, mode144);
            bool tokenCancelled = false;
            var timeoutRes = DisplayRefreshService.TryApplyWithConfirmationAsync(
                timeoutBackend, bm, mode60.DeviceName, "Monitör", isOnBattery: false,
                async (_, _, ct) =>
                {
                    ct.Register(() => tokenCancelled = true);
                    await Task.Delay(TimeSpan.FromSeconds(5), ct);
                    return DisplayConfirmDecision.Confirmed;
                },
                confirmationTimeout: TimeSpan.FromMilliseconds(120)).GetAwaiter().GetResult();
            Assert(!timeoutRes.Success && timeoutRes.Reverted && timeoutRes.TimedOut,
                "Zaman aşımında Success=false, Reverted=true, TimedOut=true dönmeliydi.");
            Assert(tokenCancelled, "Zaman aşımında onay isteminin CancellationToken'ı iptal edilmeliydi.");
            Assert(timeoutBackend.CurrentMode.FrequencyHz == 60, "Zaman aşımında ekran 60 Hz'e otomatik geri dönmeliydi.");

            // 5. Onay istemi beklenmeyen hata fırlatırsa yine güvenli geri dönüş
            var errBackend = new MockDisplayModeBackend(mode60, mode144);
            var errRes = DisplayRefreshService.TryApplyWithConfirmationAsync(
                errBackend, bm, mode60.DeviceName, "Monitör", isOnBattery: false,
                (_, _, _) => throw new InvalidOperationException("UI dialog error")).GetAwaiter().GetResult();
            Assert(!errRes.Success && errRes.Reverted && errBackend.CurrentMode.FrequencyHz == 60,
                "Onay istemi hata verirse ekran 60 Hz'e otomatik dönmeliydi.");

            // 6. Kullanıcı onaylarsa kalıcı uygulama + BackupManager yedeği
            var confirmBackend = new MockDisplayModeBackend(mode60, mode144);
            var confirmRes = DisplayRefreshService.TryApplyWithConfirmationAsync(
                confirmBackend, bm, mode60.DeviceName, "Monitör", isOnBattery: false,
                (_, _, _) => Task.FromResult(DisplayConfirmDecision.Confirmed)).GetAwaiter().GetResult();
            Assert(confirmRes.Success && !confirmRes.Reverted && !confirmRes.TimedOut,
                "Onayda Success=true dönmeliydi.");
            Assert(confirmBackend.CurrentMode.FrequencyHz == 144, "Onay sonrası ekran 144 Hz olmalıydı.");
            Assert(confirmBackend.ApplyCalls.Count == 2
                && confirmBackend.ApplyCalls[0] == (144, false)
                && confirmBackend.ApplyCalls[1] == (144, true),
                "Onay akışı önce geçici 144 Hz, sonra CDS_UPDATEREGISTRY ile kalıcı 144 Hz uygulamalıydı.");
            Assert(!string.IsNullOrWhiteSpace(confirmRes.BackupFilePath) && File.Exists(confirmRes.BackupFilePath),
                "Onaylanan Hz değişikliği BackupManager ile yedeklenmeliydi.");

            var diffRows = bm.InspectBackupDiff(confirmRes.BackupFilePath!);
            Assert(diffRows.Count == 1 && diffRows[0].BackupOriginalValue.Contains("60 Hz", StringComparison.Ordinal),
                "Yedek önizlemesi orijinal 60 Hz değerini göstermeliydi.");
        }
        finally
        {
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    private static void Test42_KnownGameCatalogAndHeuristicFallback()
    {
        // 1. Küratörlü tablo en az 25 benzersiz rekabetçi oyun içermeli
        Assert(KnownGameCatalog.CompetitiveGames.Count >= 25,
            $"Bilinen oyun tablosu en az 25 oyun içermeliydi; gerçek={KnownGameCatalog.CompetitiveGames.Count}");
        var uniqueIds = KnownGameCatalog.CompetitiveGames.Select(g => g.CanonicalId).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        Assert(uniqueIds == KnownGameCatalog.CompetitiveGames.Count, "Tüm bilinen oyun CanonicalId değerleri benzersiz olmalıydı.");
        foreach (var g in KnownGameCatalog.CompetitiveGames)
        {
            Assert(!string.IsNullOrWhiteSpace(g.DisplayName) && g.ExeFileNames.Count > 0,
                $"Geçersiz katalog girdisi: {g.CanonicalId}");
        }

        // 2. Steam AppID ile kesin eşleşme (CS2) -> doğrulandı, teyit gerekmez
        string cs2Exe = @"C:\Games\CS2\game\bin\win64\cs2.exe";
        var cs2Match = KnownGameCatalog.ResolveExecutable(
            gameName: "Counter-Strike 2",
            installDir: @"C:\Games\CS2",
            steamAppId: "730",
            fileExists: p => string.Equals(Path.GetFullPath(p), Path.GetFullPath(cs2Exe), StringComparison.OrdinalIgnoreCase),
            enumerateExes: _ => Array.Empty<string>());
        Assert(cs2Match.IsVerifiedByCatalog && !cs2Match.NeedsUserConfirmation
            && string.Equals(cs2Match.ExecutablePath, cs2Exe, StringComparison.OrdinalIgnoreCase),
            "CS2 bilinen tablo ile kesin eşleşmeli ve teyit gerektirmemeliydi.");

        // 3. Riot / Epic / Battle.net bilinen isim eşleşmeleri
        string valExe = @"C:\Riot Games\VALORANT\live\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe";
        var valMatch = KnownGameCatalog.ResolveExecutable(
            gameName: "VALORANT",
            installDir: @"C:\Riot Games\VALORANT",
            fileExists: p => string.Equals(Path.GetFullPath(p), Path.GetFullPath(valExe), StringComparison.OrdinalIgnoreCase),
            enumerateExes: _ => Array.Empty<string>());
        Assert(valMatch.IsVerifiedByCatalog && !valMatch.NeedsUserConfirmation, "VALORANT bilinen tablodan doğrulanmalıydı.");

        string owExe = @"D:\Games\Overwatch\_retail_\Overwatch.exe";
        var owMatch = KnownGameCatalog.ResolveExecutable(
            gameName: "Overwatch 2",
            installDir: @"D:\Games\Overwatch",
            fileExists: p => string.Equals(Path.GetFullPath(p), Path.GetFullPath(owExe), StringComparison.OrdinalIgnoreCase),
            enumerateExes: _ => Array.Empty<string>());
        Assert(owMatch.IsVerifiedByCatalog && !owMatch.NeedsUserConfirmation, "Overwatch 2 bilinen tablodan doğrulanmalıydı.");

        // 4. Bilinmeyen oyun sezgisel seçimi -> yardımcı/crash/uninstall exe'lerini dışla, ana exe'yi seç ve teyit iste
        var unknownExes = new[]
        {
            @"D:\Games\Hades II\unins000.exe",
            @"D:\Games\Hades II\UnityCrashHandler64.exe",
            @"D:\Games\Hades II\vcredist_x64.exe",
            @"D:\Games\Hades II\Hades2.exe"
        };
        var hadesMatch = KnownGameCatalog.ResolveExecutable(
            gameName: "Hades II",
            installDir: @"D:\Games\Hades II",
            fileExists: _ => false,
            enumerateExes: _ => unknownExes,
            getFileSize: p => p.EndsWith("Hades2.exe", StringComparison.OrdinalIgnoreCase) ? 45_000_000 : 1_000_000);
        Assert(!hadesMatch.IsVerifiedByCatalog && hadesMatch.NeedsUserConfirmation
            && hadesMatch.ExecutablePath is not null
            && hadesMatch.ExecutablePath.EndsWith("Hades2.exe", StringComparison.OrdinalIgnoreCase),
            $"Bilinmeyen oyun sezgisel olarak Hades2.exe seçip teyit istemeliydi; gerçek={hadesMatch.ExecutablePath}");

        // 5. Unreal Engine shipping ikilisi kök stub, launcher ve anti-cheat kurulumuna baskın gelmeli
        var ueExes = new[]
        {
            @"D:\Games\SampleUE\SampleUE.exe",
            @"D:\Games\SampleUE\SampleUELauncher.exe",
            @"D:\Games\SampleUE\EasyAntiCheat_EOS_Setup.exe",
            @"D:\Games\SampleUE\SampleUE\Binaries\Win64\SampleUE-Win64-Shipping.exe"
        };
        var ueMatch = KnownGameCatalog.ResolveExecutable(
            gameName: "SampleUE",
            installDir: @"D:\Games\SampleUE",
            fileExists: _ => false,
            enumerateExes: _ => ueExes,
            getFileSize: p => p.EndsWith("SampleUE.exe", StringComparison.OrdinalIgnoreCase) ? 120_000_000 : 10_000_000,
            directoryExists: _ => false);
        Assert(ueMatch.NeedsUserConfirmation
            && ueMatch.ExecutablePath is not null
            && ueMatch.ExecutablePath.EndsWith("SampleUE-Win64-Shipping.exe", StringComparison.OrdinalIgnoreCase),
            $"UE shipping ikilisi seçilmeliydi; gerçek={ueMatch.ExecutablePath}");

        // 6. Unity (<Ad>_Data klasörüyle eşleşen <Ad>.exe) diğer anlamlı exe'lerden öncelikli olmalı
        var unityExes = new[]
        {
            @"D:\Games\HollowArena\UnityCrashHandler64.exe",
            @"D:\Games\HollowArena\ModToolAux.exe",
            @"D:\Games\HollowArena\HollowArena.exe"
        };
        var unityMatch = KnownGameCatalog.ResolveExecutable(
            gameName: "Hollow Arena",
            installDir: @"D:\Games\HollowArena",
            fileExists: _ => false,
            enumerateExes: _ => unityExes,
            getFileSize: p => p.EndsWith("ModToolAux.exe", StringComparison.OrdinalIgnoreCase) ? 25_000_000 : 800_000,
            directoryExists: d => string.Equals(Path.GetFullPath(d), Path.GetFullPath(@"D:\Games\HollowArena\HollowArena_Data"), StringComparison.OrdinalIgnoreCase));
        Assert(unityMatch.NeedsUserConfirmation
            && unityMatch.ExecutablePath is not null
            && unityMatch.ExecutablePath.EndsWith("HollowArena.exe", StringComparison.OrdinalIgnoreCase),
            $"Unity _Data eşleşmeli ana exe seçilmeliydi; gerçek={unityMatch.ExecutablePath}");

        // 7. Genel oyun: yardımcı/anti-cheat hariç en büyük anlamlı .exe seçilmeli
        var generalExes = new[]
        {
            @"D:\Games\SpaceDrift\SmallTool.exe",
            @"D:\Games\SpaceDrift\EAAntiCheat.Installer.exe",
            @"D:\Games\SpaceDrift\SpaceDriftClient.exe"
        };
        var genMatch = KnownGameCatalog.ResolveExecutable(
            gameName: "Space Drift",
            installDir: @"D:\Games\SpaceDrift",
            fileExists: _ => false,
            enumerateExes: _ => generalExes,
            getFileSize: p => p.EndsWith("SpaceDriftClient.exe", StringComparison.OrdinalIgnoreCase) ? 60_000_000 : 2_000_000,
            directoryExists: _ => false);
        Assert(genMatch.ExecutablePath is not null
            && genMatch.ExecutablePath.EndsWith("SpaceDriftClient.exe", StringComparison.OrdinalIgnoreCase),
            $"Genel en büyük anlamlı .exe seçilmeliydi; gerçek={genMatch.ExecutablePath}");
    }

    private static void Test43_LocalStoreManifestParsersAndManualGames()
    {
        // 1. Steam libraryfolders.vdf ayrıştırma
        const string sampleVdf = """
            "libraryfolders"
            {
                "0" { "path" "C:\\Program Files (x86)\\Steam" }
                "1" { "path" "D:\\SteamLibrary" }
            }
            """;
        var steamLibs = GameLibraryScanner.ParseSteamLibraryPaths(sampleVdf, @"C:\Program Files (x86)\Steam");
        Assert(steamLibs.Count == 2 && steamLibs.Contains(@"D:\SteamLibrary", StringComparer.OrdinalIgnoreCase),
            $"2 Steam kütüphanesi bekleniyordu; gerçek={steamLibs.Count}");

        // 2. Steam appmanifest_*.acf ayrıştırma + Steamworks Redist dışlama
        const string cs2Acf = """
            "AppState"
            {
                "appid" "730"
                "name" "Counter-Strike 2"
                "installdir" "Counter-Strike Global Offensive"
            }
            """;
        var parsedCs2 = GameLibraryScanner.ParseSteamAppManifest(cs2Acf);
        Assert(parsedCs2 is not null && parsedCs2.Value.AppId == "730" && parsedCs2.Value.Name == "Counter-Strike 2",
            "CS2 ACF manifesti doğru ayrıştırılmalıydı.");

        const string redistAcf = """
            "AppState" { "appid" "228980" "name" "Steamworks Common Redistributables" "installdir" "Steamworks Shared" }
            """;
        Assert(GameLibraryScanner.ParseSteamAppManifest(redistAcf) is null,
            "Steamworks Common Redistributables (228980) oyun listesinden filtrelenmeliydi.");

        // 3. Epic *.item JSON ayrıştırma + Unreal Engine paketini dışlama
        const string epicGameJson = """
            {
                "AppName": "Fortnite",
                "DisplayName": "Fortnite",
                "InstallLocation": "D:/Epic/Fortnite",
                "LaunchExecutable": "FortniteGame/Binaries/Win64/FortniteClient-Win64-Shipping.exe",
                "AppCategories": ["games", "public"]
            }
            """;
        var parsedEpic = GameLibraryScanner.ParseEpicManifestJson(epicGameJson);
        Assert(parsedEpic is not null && parsedEpic.Value.DisplayName == "Fortnite"
            && parsedEpic.Value.InstallLocation == @"D:\Epic\Fortnite",
            "Epic Fortnite manifesti ayrıştırılmalıydı.");

        const string epicEngineJson = """
            {
                "AppName": "UE_5.4",
                "DisplayName": "Unreal Engine 5.4",
                "InstallLocation": "C:/Epic/UE_5.4",
                "AppCategories": ["engines"]
            }
            """;
        Assert(GameLibraryScanner.ParseEpicManifestJson(epicEngineJson) is null,
            "Unreal Engine girdisi Epic oyun listesinden hariç tutulmalıydı.");

        // 4. Riot product_settings.yaml ayrıştırma
        const string riotYaml = "product_install_full_path: \"C:/Riot Games/VALORANT/live\"";
        var riotHits = GameLibraryScanner.ParseRiotProductYaml(riotYaml, "valorant.live.product_settings.yaml");
        Assert(riotHits.Count == 1 && riotHits[0].DisplayName == "VALORANT",
            "Riot YAML ayrıştırıcısı VALORANT dizinini okumalıydı.");

        // 5. İzole elle .exe ekleme, teyit ve kaldırma (%LOCALAPPDATA%\TrueTick'e dokunmadan)
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTick_Test43_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempRoot);
            string cfgPath = Path.Combine(tempRoot, "games_config.json");
            string fakeExe = Path.Combine(tempRoot, "MyArenaGame.exe");
            File.WriteAllText(fakeExe, "stub");

            var added = GameLibraryScanner.AddManualGame(fakeExe, "My Arena Game", cfgPath);
            Assert(added.Store == GameStoreSource.Manual && !added.NeedsExecutableConfirmation,
                "Elle eklenen oyun teyit istememeliydi.");

            GameLibraryScanner.ConfirmGameExecutable("steam:999999", fakeExe, cfgPath);
            var loadedCfg = GameLibraryScanner.LoadUserConfig(cfgPath);
            Assert(loadedCfg.ManualGames.Count == 1 && loadedCfg.ConfirmedExeOverrides.ContainsKey("steam:999999"),
                "Manual oyun ve exe teyit kaydı JSON dosyasına kalıcı yazılmalıydı.");

            Assert(GameLibraryScanner.RemoveManualGame(added.Id, cfgPath), "Elle eklenen oyun kaldırılabilmeliydi.");
            Assert(GameLibraryScanner.LoadUserConfig(cfgPath).ManualGames.Count == 0, "Kaldırma sonrası liste boş olmalıydı.");

            // 6. Klasör seçerek otomatik oyun .exe çözümleme (Unity _Data + boş klasör)
            string unityFolder = Path.Combine(tempRoot, "StarlightRunner");
            Directory.CreateDirectory(Path.Combine(unityFolder, "StarlightRunner_Data"));
            File.WriteAllBytes(Path.Combine(unityFolder, "StarlightRunner.exe"), new byte[1024]);
            File.WriteAllBytes(Path.Combine(unityFolder, "UnityCrashHandler64.exe"), new byte[8192]);
            var folderAdded = GameLibraryScanner.AddManualGameFromFolder(unityFolder, configPathOverride: cfgPath);
            Assert(folderAdded is not null
                && folderAdded.ExecutablePath is not null
                && folderAdded.ExecutablePath.EndsWith("StarlightRunner.exe", StringComparison.OrdinalIgnoreCase),
                $"Klasörden otomatik Unity çözümlemesi başarısız: {folderAdded?.ExecutablePath}");

            string emptyFolder = Path.Combine(tempRoot, "EmptyGameDir");
            Directory.CreateDirectory(emptyFolder);
            Assert(GameLibraryScanner.AddManualGameFromFolder(emptyFolder, configPathOverride: cfgPath) is null,
                "Boş klasörde AddManualGameFromFolder null dönmeliydi.");
        }
        finally
        {
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    private static void Test44_HybridGameGpuPreferenceAndGuards()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTick_Test44_{Guid.NewGuid():N}");
        string backupDir = Path.Combine(tempRoot, "Backups");
        try
        {
            var bm = new BackupManager(backupDir);
            string fakeExe = Path.Combine(tempRoot, "cs2.exe");
            var store = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [fakeExe] = "AutoHDREnable=1;SwapEffectUpgradeEnable=0;"
            };

            // 1. Tek GPU sistemde reddedilmeli
            var singleRes = GameLibraryScanner.ApplyHighPerformanceGpu(
                "Counter-Strike 2", fakeExe, bm, isHybridGpu: false, isCrossAccountElevation: false,
                readRawOverride: k => store.TryGetValue(k, out var v) ? v : null,
                writeRawOverride: (k, v) => store[k] = v);
            Assert(!singleRes.Success, "Tek GPU sistemde oyun GPU tercihi uygulanmamalıydı.");

            // 2. Farklı yönetici hesabında HKCU kilitli olmalı
            var crossRes = GameLibraryScanner.ApplyHighPerformanceGpu(
                "Counter-Strike 2", fakeExe, bm, isHybridGpu: true, isCrossAccountElevation: true,
                readRawOverride: k => store.TryGetValue(k, out var v) ? v : null,
                writeRawOverride: (k, v) => store[k] = v);
            Assert(!crossRes.Success && !crossRes.RequiresElevation, "Farklı yönetici hesabında HKCU oyun GPU yazımı kilitlenmeliydi.");

            var crossRev = GameLibraryScanner.RevertGameGpuPreference(
                "Counter-Strike 2", fakeExe, isCrossAccountElevation: true,
                readRawOverride: k => store.TryGetValue(k, out var v) ? v : null,
                writeOrDeleteOverride: (k, v) => { if (v is null) store.Remove(k); else store[k] = v; });
            Assert(!crossRev.Success, "Farklı yönetici hesabında HKCU oyun GPU geri alma kilitlenmeliydi.");

            // 3. Hibrit sistemde kardeş bayrakları koruyarak GpuPreference=2 yaz + atomik yedek al
            var okRes = GameLibraryScanner.ApplyHighPerformanceGpu(
                "Counter-Strike 2", fakeExe, bm, isHybridGpu: true, isCrossAccountElevation: false,
                readRawOverride: k => store.TryGetValue(k, out var v) ? v : null,
                writeRawOverride: (k, v) => store[k] = v);
            Assert(okRes.Success && !string.IsNullOrWhiteSpace(okRes.BackupFilePath) && File.Exists(okRes.BackupFilePath),
                "Hibrit sistemde oyun GPU tercihi uygulanıp yedeklenmeliydi.");
            Assert(UserGpuPreferencesHelper.GetGpuPreference(store[fakeExe]) == 2
                && store[fakeExe].Contains("AutoHDREnable=1;", StringComparison.Ordinal)
                && store[fakeExe].Contains("SwapEffectUpgradeEnable=0;", StringComparison.Ordinal),
                $"Kardeş bayraklar korunarak GpuPreference=2 eklenmeliydi; gerçek='{store[fakeExe]}'");

            // 4. Geri alma yalnızca GpuPreference jetonunu kaldırıp kardeş bayrakları korumalı
            var revRes = GameLibraryScanner.RevertGameGpuPreference(
                "Counter-Strike 2", fakeExe, isCrossAccountElevation: false,
                readRawOverride: k => store.TryGetValue(k, out var v) ? v : null,
                writeOrDeleteOverride: (k, v) => { if (v is null) store.Remove(k); else store[k] = v; });
            Assert(revRes.Success
                && UserGpuPreferencesHelper.GetGpuPreference(store[fakeExe]) is null
                && store[fakeExe].Contains("AutoHDREnable=1;", StringComparison.Ordinal),
                $"Geri alma sonrası kardeş bayraklar korunmalıydı; gerçek='{store[fakeExe]}'");
        }
        finally
        {
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    private static void Test45_ZeroNetworkAndProcessSafetyGuards()
    {
        string? dir = AppContext.BaseDirectory;
        string? srcDir = null;
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir, "src", "TrueTick");
            if (File.Exists(Path.Combine(candidate, "TrueTick.csproj")))
            {
                srcDir = candidate;
                break;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        Assert(srcDir is not null, "src/TrueTick bulunamadı.");

        // 1. Silinen eski dosyalar diskte kesinlikle bulunmamalı
        Assert(!File.Exists(Path.Combine(srcDir!, "Services", "OverlayDetector.cs")), "OverlayDetector.cs silinmiş olmalıydı.");
        Assert(!File.Exists(Path.Combine(srcDir!, "Services", "GameReadinessService.cs")), "GameReadinessService.cs silinmiş olmalıydı.");
        Assert(!File.Exists(Path.Combine(srcDir!, "Views", "GameView.xaml")), "GameView.xaml silinmiş olmalıydı.");
        Assert(!File.Exists(Path.Combine(srcDir!, "Views", "GameView.xaml.cs")), "GameView.xaml.cs silinmiş olmalıydı.");
        Assert(!File.Exists(Path.Combine(srcDir!, "Assets", "truetick-logo.png")), "truetick-logo.png silinmiş olmalıydı.");

        // 2. Tüm kaynak dosyalarında sıfır ağ/ICMP, sıfır OpenProcess, sıfır yasaklı WPF deseni
        foreach (string f in Directory.GetFiles(srcDir!, "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(srcDir!, "*.xaml", SearchOption.AllDirectories)))
        {
            if (f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                || f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                continue;

            string text = File.ReadAllText(f);
            Assert(!text.Contains("Ping(", StringComparison.Ordinal), $"Yasaklı ICMP Ping() çağrısı bulundu: {f}");
            Assert(!text.Contains("RepeatBehavior=\"Forever\"", StringComparison.Ordinal), $"Yasaklı RepeatBehavior='Forever' bulundu: {f}");
            Assert(!text.Contains("BitmapCache", StringComparison.Ordinal), $"Yasaklı BitmapCache bulundu: {f}");
            Assert(!text.Contains("GameReadinessService", StringComparison.Ordinal), $"Silinen GameReadinessService kalıntısı bulundu: {f}");
            Assert(!text.Contains("OverlayDetector", StringComparison.Ordinal), $"Silinen OverlayDetector kalıntısı bulundu: {f}");
            Assert(!text.Contains("GameView", StringComparison.Ordinal), $"Silinen GameView kalıntısı bulundu: {f}");
            if (!Path.GetFileName(f).Equals("SystemHealthService.cs", StringComparison.OrdinalIgnoreCase))
            {
                Assert(!text.Contains("Process.Kill", StringComparison.Ordinal), $"Yasaklı Process.Kill bulundu: {f}");
            }
            if (!Path.GetFileName(f).Equals("ElevationGuard.cs", StringComparison.OrdinalIgnoreCase))
            {
                Assert(!text.Contains("OpenProcess(", StringComparison.Ordinal), $"Yasaklı OpenProcess bulundu: {f}");
            }
        }
    }

    private static void Test46_StartupAuditorAndCriticalGuards()
    {
        // 1. StartupApproved 12-bayt ikili bayrak kodlama/çözümleme
        Assert(StartupAuditorService.IsStartupApprovedEnabled(null), "Null StartupApproved etkin sayılmalıydı.");
        byte[] enabledBytes = StartupAuditorService.BuildStartupApprovedBytes(enable: true);
        Assert(enabledBytes.Length == 12 && enabledBytes[0] == 0x02 && StartupAuditorService.IsStartupApprovedEnabled(enabledBytes),
            "Etkin StartupApproved 12 bayt ve ilk baytı 0x02 olmalıydı.");

        byte[] disabledBytes = StartupAuditorService.BuildStartupApprovedBytes(enable: false, utcNow: new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc));
        Assert(disabledBytes.Length == 12 && disabledBytes[0] == 0x03 && !StartupAuditorService.IsStartupApprovedEnabled(disabledBytes),
            "Devre dışı StartupApproved 12 bayt ve ilk baytı 0x03 olmalıydı.");
        Assert(StartupAuditorService.IsStartupApprovedEnabled(new byte[] { 0x06, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }),
            "0x06 baytı Windows'ta etkin sayılmalıydı.");

        // 2. Kritik bileşen koruması (Ses, GPU, Güvenlik, OEM)
        Assert(StartupAuditorService.ClassifyCriticality("SecurityHealth", @"%windir%\system32\SecurityHealthSystray.exe").Criticality == StartupCriticality.Critical,
            "SecurityHealth Kritik olarak korunmalıydı.");
        Assert(StartupAuditorService.ClassifyCriticality("RtkAudUService", @"C:\Windows\System32\RtkAudUService64.exe").Criticality == StartupCriticality.Critical,
            "Realtek ses yardımcısı Kritik olarak korunmalıydı.");
        Assert(StartupAuditorService.ClassifyCriticality("NVIDIA App", @"C:\Program Files\NVIDIA Corporation\nvcontainer.exe").Criticality == StartupCriticality.Critical,
            "NVIDIA GPU yardımcısı Kritik olarak korunmalıydı.");
        Assert(StartupAuditorService.ClassifyCriticality("ArmouryCrate", @"C:\Program Files\ASUS\ArmouryCrate.exe").Criticality == StartupCriticality.Critical,
            "OEM ArmouryCrate Kritik olarak korunmalıydı.");
        Assert(StartupAuditorService.ClassifyCriticality("Spotify", @"C:\Users\u\AppData\Roaming\Spotify\Spotify.exe").Criticality == StartupCriticality.Normal,
            "Spotify normal başlangıç girdisi olmalıydı.");

        // 3. Kapatma/açma güvenlik korumaları ve atomik yedek
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTick_Test46_{Guid.NewGuid():N}");
        string backupDir = Path.Combine(tempRoot, "Backups");
        try
        {
            var bm = new BackupManager(backupDir);
            var written = new List<(string Hive, string Key, string Name, byte[] Payload)>();

            var critEntry = new StartupEntry(
                "HkcuRun:SecurityHealth", "SecurityHealth", "SecurityHealthSystray.exe",
                StartupEntrySource.HklmRun, "HKLM", StartupAuditorService.HklmApprovedRunKey, "SecurityHealth",
                IsEnabled: true, StartupCriticality.Critical, "Windows Güvenliği");

            var critRes = StartupAuditorService.SetEntryEnabled(
                critEntry, enable: false, bm, isAdmin: true, isCrossAccountElevation: false,
                captureOverride: (h, k, n) => new RegistryBackupEntry { Hive = h, SubKey = k, ValueName = n, Existed = false, SourceModuleId = StartupAuditorService.BackupModuleId },
                writeBinaryOverride: (h, k, n, b) => written.Add((h, k, n, b)));
            Assert(!critRes.Success && written.Count == 0, "Kritik başlangıç bileşeni kapatılamamalıydı.");

            var normalHkcu = new StartupEntry(
                "HkcuRun:Spotify", "Spotify", @"C:\Spotify\Spotify.exe",
                StartupEntrySource.HkcuRun, "HKCU", StartupAuditorService.HkcuApprovedRunKey, "Spotify",
                IsEnabled: true, StartupCriticality.Normal, null);

            // Farklı-hesap HKCU kilidi
            var crossRes = StartupAuditorService.SetEntryEnabled(
                normalHkcu, enable: false, bm, isAdmin: true, isCrossAccountElevation: true,
                captureOverride: (h, k, n) => new RegistryBackupEntry { Hive = h, SubKey = k, ValueName = n, Existed = false, SourceModuleId = StartupAuditorService.BackupModuleId },
                writeBinaryOverride: (h, k, n, b) => written.Add((h, k, n, b)));
            Assert(!crossRes.Success && !crossRes.RequiresElevation && written.Count == 0,
                "Farklı-hesap yükseltmede HKCU başlangıç girdisi kilitlenmeliydi.");

            // HKLM standart kullanıcı yönetici kilidi
            var normalHklm = new StartupEntry(
                "HklmRun:Updater", "SomeUpdater", @"C:\App\Updater.exe",
                StartupEntrySource.HklmRun, "HKLM", StartupAuditorService.HklmApprovedRunKey, "SomeUpdater",
                IsEnabled: true, StartupCriticality.Normal, null);
            var nonAdminRes = StartupAuditorService.SetEntryEnabled(
                normalHklm, enable: false, bm, isAdmin: false, isCrossAccountElevation: false,
                captureOverride: (h, k, n) => new RegistryBackupEntry { Hive = h, SubKey = k, ValueName = n, Existed = false, SourceModuleId = StartupAuditorService.BackupModuleId },
                writeBinaryOverride: (h, k, n, b) => written.Add((h, k, n, b)));
            Assert(!nonAdminRes.Success && nonAdminRes.RequiresElevation && written.Count == 0,
                "HKLM başlangıç girdisi standart kullanıcıda yönetici yetkisi istemeliydi.");

            // Başarılı HKCU kapatma + atomik yedek
            var okRes = StartupAuditorService.SetEntryEnabled(
                normalHkcu, enable: false, bm, isAdmin: false, isCrossAccountElevation: false,
                captureOverride: (h, k, n) => new RegistryBackupEntry
                {
                    Hive = h, SubKey = k, ValueName = n, Existed = true, Kind = "Binary",
                    BinaryBase64 = Convert.ToBase64String(enabledBytes),
                    SourceModuleId = StartupAuditorService.BackupModuleId
                },
                writeBinaryOverride: (h, k, n, b) => written.Add((h, k, n, b)));
            Assert(okRes.Success && written.Count == 1 && written[0].Payload[0] == 0x03,
                "Spotify devre dışı bırakılıp 0x03 StartupApproved bayrağı yazılmalıydı.");
            Assert(!string.IsNullOrWhiteSpace(okRes.BackupFilePath) && File.Exists(okRes.BackupFilePath),
                "Başlangıç değişikliği atomik yedek dosyası üretmeliydi.");

            // 4. Salt-okunur Zamanlanmış Görev CSV ayrıştırıcı (\Microsoft\Windows\ hariç tutulmalı)
            const string sampleCsv = """
                "HostName","TaskName","Next Run Time","Status","Logon Mode","Last Run Time","Last Result","Author","Task To Run"
                "PC","\Microsoft\Windows\Defrag\ScheduledDefrag","N/A","Ready","Interactive","N/A","0","Microsoft","defrag.exe"
                "PC","\GoogleSystem\GoogleUpdater\GoogleUpdaterTask","10:00","Ready","Interactive","09:00","0","Google","C:\Google\updater.exe"
                "PC","\GoogleSystem\GoogleUpdater\GoogleUpdaterTask","10:00","Ready","Interactive","09:00","0","Google","C:\Google\updater.exe"
                "PC","\OneDrive Reporting Task","11:00","Disabled","Interactive","N/A","0","User","OneDrive.exe /report"
                """;
            var tasks = StartupAuditorService.ParseScheduledTasksCsv(sampleCsv);
            Assert(tasks.Count == 2 && !tasks.Any(t => t.TaskPath.StartsWith(@"\Microsoft\Windows\", StringComparison.OrdinalIgnoreCase)),
                $"2 benzersiz üçüncü parti görev bekleniyordu; gerçek={tasks.Count}");
        }
        finally
        {
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    private sealed class MockSystemHealthRunner : ISystemHealthCommandRunner
    {
        public List<(string FileName, string Args, bool CanBeCanceled)> Invocations { get; } = new();
        public Func<string, string, Action<int>?, CancellationToken, Task<SystemHealthCommandResult>>? Handler { get; set; }

        public Task<SystemHealthCommandResult> RunAsync(
            string fileName,
            string arguments,
            Action<int>? onPercent,
            CancellationToken cancellationToken)
        {
            Invocations.Add((fileName, arguments, cancellationToken.CanBeCanceled));
            if (Handler is not null)
                return Handler(fileName, arguments, onPercent, cancellationToken);
            return Task.FromResult(new SystemHealthCommandResult(0, string.Empty, false));
        }
    }

    private static void Test47_SystemHealthAndVerifyOnlyCancelGuard()
    {
        // 1. Yüzde ayrıştırma (İngilizce, Türkçe ve UTF-16 null baytlı çıktılar)
        Assert(SystemHealthService.TryParsePercent("Verification 42% complete.") == 42, "EN %42 ayrıştırılmalıydı.");
        Assert(SystemHealthService.TryParsePercent("Doğrulama %78 tamamlandı.") == 78, "TR %78 ayrıştırılmalıydı.");
        Assert(SystemHealthService.TryParsePercent("V\0e\0r\0i\0f\0i\0c\0a\0t\0i\0o\0n\0 \09\05\0%\0") == 95, "Null baytlı %95 ayrıştırılmalıydı.");
        Assert(SystemHealthService.TryParsePercent("Herhangi bir sayı yok") is null, "Yüzde içermeyen satır null dönmeliydi.");

        // 2. Mod bazlı iptal politikası (YALNIZCA DeepVerify izinli, Repair/QuickCheck yasak)
        Assert(SystemHealthService.IsCancelAllowedForMode(SystemHealthOperationMode.DeepVerify),
            "sfc /verifyonly (DeepVerify) modunda iptal izinli olmalıydı.");
        Assert(!SystemHealthService.IsCancelAllowedForMode(SystemHealthOperationMode.Repair),
            "Onarım (Repair) modunda iptal KESİNLİKLE kapalı olmalıydı.");
        Assert(!SystemHealthService.IsCancelAllowedForMode(SystemHealthOperationMode.QuickCheck),
            "Hızlı Kontrol (QuickCheck) modunda iptal kapalı olmalıydı.");

        // 3. Hızlı Kontrol (DISM /CheckHealth) bozulma tespiti -> CanOfferRepair=true
        var quickRunner = new MockSystemHealthRunner
        {
            Handler = (_, _, _, _) => Task.FromResult(new SystemHealthCommandResult(0, "The component store is repairable.", false))
        };
        var healthSvc = new SystemHealthService(quickRunner);
        var nonAdminQuick = healthSvc.RunQuickCheckAsync(isAdmin: false).GetAwaiter().GetResult();
        Assert(nonAdminQuick.RequiresElevation && quickRunner.Invocations.Count == 0,
            "Standart kullanıcıda DISM çalıştırılmamalı ve yükseltme istemeliydi.");

        var corruptQuick = healthSvc.RunQuickCheckAsync(isAdmin: true).GetAwaiter().GetResult();
        Assert(corruptQuick.Verdict == SystemHealthVerdict.CorruptionDetected && corruptQuick.CanOfferRepair,
            "Bozulma tespitinde CanOfferRepair=true olmalıydı.");
        Assert(quickRunner.Invocations.Count == 1
            && quickRunner.Invocations[0].Args.Contains("/CheckHealth", StringComparison.OrdinalIgnoreCase)
            && quickRunner.Invocations[0].Args.Contains("/English", StringComparison.OrdinalIgnoreCase)
            && !quickRunner.Invocations[0].CanBeCanceled,
            "Hızlı kontrol /CheckHealth /English ve iptalsiz çalışmalıydı.");

        // 4. Derin Doğrulama (sfc /verifyonly) -> canlı yüzde + İptal AKTİF ve çalışıyor
        var verifyStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var verifyProgressList = new List<SystemHealthProgress>();
        var verifyRunner = new MockSystemHealthRunner
        {
            Handler = async (_, _, onPct, ct) =>
            {
                onPct?.Invoke(35);
                verifyStarted.TrySetResult();
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), ct);
                    return new SystemHealthCommandResult(0, "Windows Resource Protection did not find any integrity violations.", false);
                }
                catch (OperationCanceledException)
                {
                    return new SystemHealthCommandResult(-1, string.Empty, true);
                }
            }
        };
        var verifySvc = new SystemHealthService(verifyRunner);
        var verifyTask = verifySvc.RunDeepVerifyAsync(isAdmin: true, p => verifyProgressList.Add(p));
        Assert(verifyStarted.Task.Wait(TimeSpan.FromSeconds(2)), "sfc /verifyonly başlamalıydı.");
        Assert(verifySvc.CanCancelCurrentOperation, "sfc /verifyonly çalışırken CanCancelCurrentOperation=true olmalıydı.");
        Assert(verifySvc.TryCancelVerifyOnly(), "sfc /verifyonly çalışırken TryCancelVerifyOnly() true dönmeliydi.");
        var verifyRes = verifyTask.GetAwaiter().GetResult();
        Assert(verifyRes.Verdict == SystemHealthVerdict.Cancelled, "İptal edilen sfc /verifyonly Cancelled dönmeliydi.");
        Assert(verifyRunner.Invocations.Count == 1 && verifyRunner.Invocations[0].Args == "/verifyonly" && verifyRunner.Invocations[0].CanBeCanceled,
            "sfc /verifyonly iptal edilebilir CancellationToken ile çalışmalıydı.");
        Assert(verifyProgressList.Any(p => p.CanCancel && p.Percent == 35), "Canlı yüzde ve CanCancel=true bildirilmeliydi.");

        // 5. Onarım (DISM /RestoreHealth -> sfc /scannow) -> bozulma yoksa reddet, bozulma varsa geri yükleme noktası + İPTAL KİLİTLİ
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTick_Test47_{Guid.NewGuid():N}");
        try
        {
            var bm = new BackupManager(Path.Combine(tempRoot, "Backups"));
            var repairStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var allowRepairFinish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var repairProgressList = new List<SystemHealthProgress>();
            bool restorePointCalled = false;

            var repairRunner = new MockSystemHealthRunner
            {
                Handler = async (exe, args, onPct, ct) =>
                {
                    Assert(!ct.CanBeCanceled, $"Onarım adımı ({exe} {args}) iptal edilebilir token almamalıydı!");
                    onPct?.Invoke(50);
                    if (args.Contains("/RestoreHealth", StringComparison.OrdinalIgnoreCase))
                    {
                        repairStarted.TrySetResult();
                        await allowRepairFinish.Task;
                    }
                    return new SystemHealthCommandResult(0, "The operation completed successfully.", false);
                }
            };
            var repairSvc = new SystemHealthService(repairRunner);

            // Bozulma doğrulanmadan onarım reddedilmeli
            var rejectedRepair = repairSvc.RunRepairAsync(isAdmin: true, corruptionConfirmed: false, bm).GetAwaiter().GetResult();
            Assert(rejectedRepair.Verdict == SystemHealthVerdict.Failed && repairRunner.Invocations.Count == 0,
                "Bozulma tespit edilmeden onarım çalıştırılamamalıydı.");

            // Bozulma doğrulandıktan sonra onarım sırasında iptal talebi KESİNLİKLE reddedilmeli
            var repairTask = repairSvc.RunRepairAsync(
                isAdmin: true,
                corruptionConfirmed: true,
                bm,
                p => repairProgressList.Add(p),
                restorePointOverride: (_, desc) =>
                {
                    restorePointCalled = !string.IsNullOrWhiteSpace(desc);
                    return "Test geri yükleme noktası denendi.";
                });

            Assert(repairStarted.Task.Wait(TimeSpan.FromSeconds(2)), "Onarım DISM adımı başlamalıydı.");
            Assert(!repairSvc.CanCancelCurrentOperation, "Onarım sırasında CanCancelCurrentOperation kesinlikle false olmalıydı.");
            Assert(!repairSvc.TryCancelVerifyOnly(), "Onarım sırasında TryCancelVerifyOnly() kesinlikle false dönmeliydi.");

            allowRepairFinish.TrySetResult();
            var repairRes = repairTask.GetAwaiter().GetResult();
            Assert(repairRes.Verdict == SystemHealthVerdict.Repaired && restorePointCalled,
                "Onarım öncesi geri yükleme noktası denenmeli ve Repaired dönmeliydi.");
            Assert(repairRunner.Invocations.Count == 2
                && repairRunner.Invocations[0].Args.Contains("/RestoreHealth", StringComparison.OrdinalIgnoreCase)
                && repairRunner.Invocations[0].Args.Contains("/English", StringComparison.OrdinalIgnoreCase)
                && repairRunner.Invocations[1].Args.Equals("/scannow", StringComparison.OrdinalIgnoreCase),
                "Onarım sırası kesinlikle DISM /RestoreHealth /English -> sfc /scannow olmalıydı.");
            Assert(repairProgressList.All(p => !p.CanCancel), "Onarım ilerleme bildirimlerinin hiçbirinde CanCancel=true olmamalıydı.");
        }
        finally
        {
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    private static void Test48_MsiModeReadOnlyAndB5SafetyGuards()
    {
        // 1. MSI Mode yorumlayıcıları ve aygıt adı temizleme
        Assert(MsiModeDiagnosticService.InterpretMsiSupportedValue(1) == MsiInterruptState.MsiEnabled, "1 -> MsiEnabled olmalıydı.");
        Assert(MsiModeDiagnosticService.InterpretMsiSupportedValue(0) == MsiInterruptState.LineBased, "0 -> LineBased olmalıydı.");
        Assert(MsiModeDiagnosticService.InterpretMsiSupportedValue(null) == MsiInterruptState.NotConfigured, "null -> NotConfigured olmalıydı.");
        Assert(MsiModeDiagnosticService.InterpretDevicePriority(3) == Strings.MsiPriorityHigh, "3 -> Yüksek öncelik olmalıydı.");
        Assert(MsiModeDiagnosticService.CleanDeviceDisplayName(null, "@oem12.inf,%nvidia_dev.2803%;NVIDIA GeForce RTX 4070", "VEN_10DE") == "NVIDIA GeForce RTX 4070",
            "INF öneki aygıt adından temizlenmeliydi.");

        // 2. Statik kaynak denetimi: MSI Mode %100 salt-okunur, B5 dosyalarında OpenProcess ve çıplak async void yasak
        string? dir = AppContext.BaseDirectory;
        string? srcDir = null;
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir, "src", "TrueTick");
            if (File.Exists(Path.Combine(candidate, "TrueTick.csproj")))
            {
                srcDir = candidate;
                break;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        Assert(srcDir is not null, "src/TrueTick bulunamadı.");

        string msiSrc = File.ReadAllText(Path.Combine(srcDir!, "Services", "MsiModeDiagnosticService.cs"));
        Assert(!msiSrc.Contains("SetValue", StringComparison.Ordinal)
            && !msiSrc.Contains("CreateSubKey", StringComparison.Ordinal)
            && !msiSrc.Contains("DeleteValue", StringComparison.Ordinal)
            && !msiSrc.Contains("writable: true", StringComparison.Ordinal),
            "MsiModeDiagnosticService tamamen salt-okunur olmalıdır; yazma çağrısı bulunamaz!");

        string[] b5Files =
        {
            Path.Combine(srcDir!, "Services", "StartupAuditorService.cs"),
            Path.Combine(srcDir!, "Services", "SystemHealthService.cs"),
            Path.Combine(srcDir!, "Services", "MsiModeDiagnosticService.cs"),
            Path.Combine(srcDir!, "Views", "MaintenanceView.xaml.cs")
        };
        foreach (string f in b5Files)
        {
            string text = File.ReadAllText(f);
            Assert(!text.Contains("OpenProcess", StringComparison.Ordinal),
                $"B5 dosyasında yasaklı OpenProcess bulundu: {f}");
            Assert(!text.Contains("async void", StringComparison.Ordinal),
                $"B5 dosyasında çıplak async void bulundu (SafeAsync kullanılmalı): {f}");
        }
    }

    private static void Test49_NonGameSteamUtilitiesExcluded()
    {
        // 1. Wallpaper Engine (431960) hem AppID hem ad üzerinden dışlanmalı
        const string wallpaperAcf = """
            "AppState"
            {
                "appid" "431960"
                "name" "Wallpaper Engine"
                "installdir" "wallpaper_engine"
            }
            """;
        Assert(GameLibraryScanner.ParseSteamAppManifest(wallpaperAcf) is null,
            "Wallpaper Engine (431960) otomatik oyun taramasından hariç tutulmalıydı.");
        Assert(KnownGameCatalog.IsNonGameUtility("Wallpaper Engine", "431960"),
            "IsNonGameUtility Wallpaper Engine için true dönmeliydi.");

        // 2. Normalize ad eşleşmesiyle dışlanan tüm oyun-dışı araçlar
        string[] excludedTools =
        {
            "Wallpaper Engine",
            "Steamworks Common Redistributables",
            "Lossless Scaling",
            "Soundpad",
            "3DMark",
            "SteamVR",
            "OBS Studio",
            "ShareX",
            "Borderless Gaming",
            "Blender",
            "FPS Monitor",
            "Crosshair X",
            "TranslucentTB"
        };
        foreach (string tool in excludedTools)
        {
            Assert(KnownGameCatalog.IsNonGameUtility(tool), $"Oyun-dışı araç dışlanmalıydı: {tool}");
            string acf = $"\"AppState\" {{ \"appid\" \"999999\" \"name\" \"{tool}\" \"installdir\" \"{tool}\" }}";
            Assert(GameLibraryScanner.ParseSteamAppManifest(acf) is null,
                $"Steam manifest ayrıştırıcısı '{tool}' aracını oyun listesinden dışlamalıydı.");
        }

        // 3. Gerçek oyunlar etkilenmemeli
        Assert(!KnownGameCatalog.IsNonGameUtility("Counter-Strike 2", "730"), "CS2 yanlışlıkla dışlanmamalıydı.");
        Assert(!KnownGameCatalog.IsNonGameUtility("Hades II", "1145350"), "Hades II yanlışlıkla dışlanmamalıydı.");
    }

    private static void Test50_GameLabCoreAnalyzersAndLocalOnlyGuard()
    {
        // 1. Sentetik 1000 Hz fare zaman damgaları (arada 200 ms duraklama filtrelenmeli)
        var timestamps = new List<double>();
        double t = 0;
        for (int i = 0; i < 120; i++)
        {
            t += (i == 60) ? 200_000.0 : (1000.0 + (i % 2 == 0 ? 40.0 : -40.0)); // ~1.00 ms ±0.04 ms
            timestamps.Add(t);
        }
        var mouseRes = GameLabService.AnalyzeMousePollingTimestampsUs(timestamps, 5.0);
        Assert(mouseRes.EstimatedStandardHz == 1000 && mouseRes.MeasuredHz >= 950 && mouseRes.MeasuredHz <= 1050,
            $"1000 Hz sentetik akış ~1000 Hz ölçülmeliydi; gerçek={mouseRes.MeasuredHz} (std={mouseRes.EstimatedStandardHz})");
        Assert(mouseRes.JitterMs >= 0 && mouseRes.JitterMs < 0.2,
            $"Sentetik düşük jitter 0..0.2 ms aralığında olmalıydı; gerçek={mouseRes.JitterMs}");

        // 2. Timer çözünürlüğü 100-ns -> ms dönüşümü (ProofSnapshotService)
        var timer = TimerResolutionSnapshot.From100Ns(156250, 5000, 10000);
        Assert(timer.IsSupported && timer.MinMs == 15.625 && timer.MaxMs == 0.5 && timer.CurrentMs == 1.0,
            $"Timer dönüşümü hatalı: cur={timer.CurrentMs}, max={timer.MaxMs}, min={timer.MinMs}");

        // 3. Waitable Timer Jitter analizi (p50/p95/p99/max ve sparkline)
        var jitter = GameLabService.AnalyzeTimerJitterDeltasMs(new[] { 0.1, 0.2, 0.3, 0.4, 1.2 }, targetMs: 1.0, durationSeconds: 5.0, sparklinePointCount: 8);
        Assert(jitter.SampleCount == 5 && jitter.P50Ms == 0.3 && jitter.MaxMs == 1.2 && jitter.SparklineMs.Count == 5,
            $"Waitable Timer Jitter analizi hatalı: p50={jitter.P50Ms}, max={jitter.MaxMs}");
    }

    private static void Test51_DeterministicProofWelcomeAndMotionGuards()
    {
        // 1. ReBAR ve deterministik kanıt metrikleri (anlık boşta RAM / süreç sayısı YOK)
        var rebarOn = ProofSnapshotService.EvaluateReBarStatus(8192);
        var rebarOff = ProofSnapshotService.EvaluateReBarStatus(256);
        var rebarUnknown = ProofSnapshotService.EvaluateReBarStatus(null);
        Assert(rebarOn.State == ReBarState.Enabled && rebarOn.DisplayLabel.Contains("8 GB", StringComparison.Ordinal),
            $"8192 MB BAR Açık (8 GB BAR) olmalıydı; gerçek='{rebarOn.DisplayLabel}'");
        Assert(rebarOff.State == ReBarState.Disabled, "256 MB BAR Kapalı olmalıydı.");
        Assert(rebarUnknown.State == ReBarState.Unknown, "Null BAR Bilinmiyor olmalıydı.");

        var hw = CreateMockHardware(isHetero: true, efficiencyClassCount: 2);
        var timer = TimerResolutionSnapshot.From100Ns(156250, 5000, 10000);
        var metrics = ProofSnapshotService.BuildDeterministicMetrics(hw, (8, 10), timer, rebarOn);
        var keys = metrics.Select(m => m.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert(keys.Contains("rebar") && keys.Contains("hpet") && keys.Contains("trim") && keys.Contains("timer"),
            "Deterministik kanıt ReBAR, HPET, TRIM ve Timer içermeliydi.");
        Assert(!metrics.Any(m => m.Label.Contains("RAM", StringComparison.OrdinalIgnoreCase)
            || m.Label.Contains("Süreç", StringComparison.OrdinalIgnoreCase)),
            "Deterministik kanıt anlık oynayan boşta RAM veya süreç sayısı içermemeliydi.");

        // 1b. Markdown teşhis raporu ReBAR ve Timer bilgisini içermeli
        string mdReport = new OptimizationEngine(new BackupManager(Path.Combine(Path.GetTempPath(), $"TrueTick_Test51Md_{Guid.NewGuid():N}")))
            .BuildDiagnosticMarkdownReport(hw, Array.Empty<OptimizationModuleStatus>());
        Assert(mdReport.Contains("ReBAR:", StringComparison.Ordinal) && mdReport.Contains("Timer:", StringComparison.Ordinal),
            "Markdown teşhis raporu ReBAR ve Timer çözünürlüğü bilgisini içermeliydi.");

        // 2. Karşılama ekranı: yalnızca ilk açılış ve Major.Minor geçişinde (v1.1 -> v1.2)
        Assert(WelcomeStateService.ShouldShowWelcome(null, "1.2.0-dev"), "İlk açılışta karşılama gösterilmeliydi.");
        Assert(WelcomeStateService.ShouldShowWelcome("1.1.1", "1.2.0-dev"), "v1.1 -> v1.2 geçişinde karşılama gösterilmeliydi.");
        Assert(!WelcomeStateService.ShouldShowWelcome("1.2.0-dev", "1.2.0-dev"), "Aynı sürümde tekrar gösterilmemeliydi.");
        Assert(!WelcomeStateService.ShouldShowWelcome("1.2.0-dev", "1.2.0"), "1.2.0-dev -> 1.2.0 aynı minör sürümde tekrar gösterilmemeliydi.");

        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTick_Test51_{Guid.NewGuid():N}");
        try
        {
            string stateFile = Path.Combine(tempRoot, "app_state.json");
            WelcomeStateService.MarkWelcomeShown("1.2.0-dev", stateFile);
            var loaded = WelcomeStateService.LoadState(stateFile);
            Assert(loaded.LastWelcomeVersion == "1.2.0-dev"
                && !WelcomeStateService.ShouldShowWelcome(loaded.LastWelcomeVersion, "1.2.0-dev"),
                "Kaydedilen karşılama sürümü tekrar açılışta engellenmeliydi.");
        }
        finally
        {
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true); } catch { }
        }

        // 3. Mikro animasyon süre/mesafe ve ClientAreaAnimation koruması + bekleyen yeniden başlatma kapanış kuralı
        Assert(!UiMotionHelper.ShouldAnimate(false) && UiMotionHelper.ShouldAnimate(true),
            "UiMotionHelper sistem animasyon bayrağına uymalıydı.");
        int tabMs = UiMotionHelper.TabTransitionDurationMs;
        double tabOffsetY = UiMotionHelper.TabTransitionOffsetY;
        Assert(tabMs is >= 120 and <= 160,
            $"Sekme geçiş süresi 120–160 ms aralığında olmalıydı; gerçek={tabMs}");
        Assert(tabOffsetY is >= 6.0 and <= 8.0,
            $"Sekme geçiş Y kayması 6–8 px aralığında olmalıydı; gerçek={tabOffsetY}");
        Assert(TrueTick.MainWindow.ShouldPromptPendingRebootOnClose(pendingReboot: true, alreadyAcknowledged: false),
            "Bekleyen yeniden başlatmada kapanış hatırlatması aktif olmalıydı.");
        Assert(!TrueTick.MainWindow.ShouldPromptPendingRebootOnClose(pendingReboot: false, alreadyAcknowledged: false),
            "Bekleyen yeniden başlatma yoksa hatırlatma çıkmamalıydı.");

        // 4. Statik güvenlik denetimi: B6 dosyalarında OpenProcess/async void/Margin animasyonu yasak + sürüm 1.3.0
        Assert(AppInfo.Version == "1.3.0", $"Sürüm 1.3.0 olmalıydı; gerçek={AppInfo.Version}");
        string? dir = AppContext.BaseDirectory;
        string? srcDir = null;
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir, "src", "TrueTick");
            if (File.Exists(Path.Combine(candidate, "TrueTick.csproj")))
            {
                srcDir = candidate;
                break;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        Assert(srcDir is not null, "src/TrueTick bulunamadı.");

        string motionSrc = File.ReadAllText(Path.Combine(srcDir!, "Services", "UiMotionHelper.cs"));
        Assert(!motionSrc.Contains("MarginProperty", StringComparison.Ordinal) && !motionSrc.Contains("ThicknessAnimation", StringComparison.Ordinal),
            "UiMotionHelper Margin/boyut animasyonu kullanmamalıydı.");

        string[] b6Files =
        {
            Path.Combine(srcDir!, "Services", "GameLabService.cs"),
            Path.Combine(srcDir!, "Services", "ProofSnapshotService.cs"),
            Path.Combine(srcDir!, "Services", "WelcomeStateService.cs"),
            Path.Combine(srcDir!, "Services", "UiMotionHelper.cs")
        };
        foreach (string f in b6Files)
        {
            string text = File.ReadAllText(f);
            Assert(!text.Contains("OpenProcess", StringComparison.Ordinal), $"B6 dosyasında yasaklı OpenProcess: {f}");
            Assert(!text.Contains("async void", StringComparison.Ordinal), $"B6 dosyasında yasaklı async void: {f}");
        }
    }

    private static void Test52_LocalizationPersistenceAndFallback()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTick_Test52_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempRoot);
            string prefPath = Path.Combine(tempRoot, "language.json");

            var trCulture = CultureInfo.GetCultureInfo("tr-TR");
            var enCulture = CultureInfo.GetCultureInfo("en-US");
            var deCulture = CultureInfo.GetCultureInfo("de-DE");

            // 1. Dosya yokken OS kültürüne göre ilk açılış dili (tr -> Tr, diğerleri -> En)
            Assert(LocalizationService.ResolveDefaultLanguage(trCulture) == AppLanguage.Tr,
                "tr-TR kültüründe varsayılan AppLanguage.Tr olmalıydı.");
            Assert(LocalizationService.ResolveDefaultLanguage(enCulture) == AppLanguage.En,
                "en-US kültüründe varsayılan AppLanguage.En olmalıydı.");
            Assert(LocalizationService.ResolveDefaultLanguage(deCulture) == AppLanguage.En,
                "de-DE (tr dışı) kültüründe varsayılan AppLanguage.En olmalıydı.");
            Assert(LocalizationService.LoadSavedLanguage(prefPath, trCulture) == AppLanguage.Tr,
                "language.json yokken tr-TR kültüründe AppLanguage.Tr dönmeliydi.");
            Assert(LocalizationService.LoadSavedLanguage(prefPath, enCulture) == AppLanguage.En,
                "language.json yokken en-US kültüründe AppLanguage.En dönmeliydi.");

            // 2. Dil kodu ayrıştırma ve geçersiz değerde kültür tabanlı güvenli fallback
            Assert(LocalizationService.ParseLanguageCode("tr", enCulture) == AppLanguage.Tr, "tr -> Tr olmalıydı.");
            Assert(LocalizationService.ParseLanguageCode("en", trCulture) == AppLanguage.En, "en -> En olmalıydı.");
            Assert(LocalizationService.ParseLanguageCode("en-US", trCulture) == AppLanguage.En, "en-US -> En olmalıydı.");
            Assert(LocalizationService.ParseLanguageCode("invalid_lang", trCulture) == AppLanguage.Tr, "Geçersiz dil kodu tr-TR kültürde Tr'ye düşmeliydi.");
            Assert(LocalizationService.ParseLanguageCode("invalid_lang", enCulture) == AppLanguage.En, "Geçersiz dil kodu en-US kültürde En'e düşmeliydi.");
            Assert(LocalizationService.ParseLanguageCode(null, enCulture) == AppLanguage.En, "Null dil kodu en-US kültürde En'e düşmeliydi.");

            // 3. Atomik kaydet/yükle + Loc PropertyChanged canlı bildirimi
            int locNotified = 0;
            System.ComponentModel.PropertyChangedEventHandler handler = (_, _) => locNotified++;
            Loc.Current.PropertyChanged += handler;
            try
            {
                LocalizationService.SetLanguage(AppLanguage.En, persist: true, pathOverride: prefPath);
                Assert(LocalizationService.CurrentLanguage == AppLanguage.En && LocalizationService.IsEnglish,
                    "Dil AppLanguage.En olarak güncellenmeliydi.");
                Assert(locNotified > 0, "Dil değişiminde Loc.Current PropertyChanged tetiklenmeliydi.");
                Assert(File.Exists(prefPath) && LocalizationService.LoadSavedLanguage(prefPath, trCulture) == AppLanguage.En,
                    "Seçilen EN dili diske atomik kaydedilip tr-TR kültürde bile EN olarak okunabilmeliydi.");

                LocalizationService.SetLanguage(AppLanguage.Tr, persist: true, pathOverride: prefPath);
                Assert(LocalizationService.LoadSavedLanguage(prefPath, enCulture) == AppLanguage.Tr,
                    "TR seçimi diske kaydedilip en-US kültürde bile TR olarak okunabilmeliydi.");
            }
            finally
            {
                Loc.Current.PropertyChanged -= handler;
            }

            // 4. Bozuk JSON dosyasında çökmeden kültür fallback
            File.WriteAllText(prefPath, "{ bozuk json");
            Assert(LocalizationService.LoadSavedLanguage(prefPath, trCulture) == AppLanguage.Tr,
                "Bozuk language.json dosyasında tr-TR kültürde AppLanguage.Tr dönmeliydi.");
            Assert(LocalizationService.LoadSavedLanguage(prefPath, enCulture) == AppLanguage.En,
                "Bozuk language.json dosyasında en-US kültürde AppLanguage.En dönmeliydi.");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    private static void Test53_BilingualStringsCompletenessAndXamlBindings()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test53_{Guid.NewGuid():N}");
        try
        {
            var allKeys = Strings.GetAllPropertyKeys();
            Assert(allKeys.Count >= 180, $"Strings tablosunda en az 180 anahtar bekleniyordu; gerçek={allKeys.Count}");

            // 1. Tüm anahtarlar hem TR hem EN modda boş/null olmamalı
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            var trValues = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string k in allKeys)
            {
                string val = Strings.GetByKey(k);
                Assert(!string.IsNullOrWhiteSpace(val), $"TR modda Strings.{k} boş veya null!");
                trValues[k] = val;
            }

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            int translatedCount = 0;
            foreach (string k in allKeys)
            {
                string val = Strings.GetByKey(k);
                Assert(!string.IsNullOrWhiteSpace(val), $"EN modda Strings.{k} boş veya null!");
                if (!string.Equals(val, trValues[k], StringComparison.Ordinal))
                    translatedCount++;
            }
            Assert(translatedCount >= 150, $"EN modda en az 150 anahtarın İngilizce karşılığı farklı olmalıydı; gerçek={translatedCount}");
            Assert(Strings.TabOverview == "Overview" && Strings.TabOptimizations == "Optimizations"
                && Strings.TabDiagnostics == "Diagnostics" && Strings.TabMaintenance == "Maintenance" && Strings.TabBackups == "Backups",
                "EN üst sekme adları hatalı.");

            // 2. 20 modülün tamamı EN modda İngilizce başlık/kategori ve EN Markdown raporu üretmeli
            var engine = new OptimizationEngine(new BackupManager(Path.Combine(tempDir, "Backups")));
            var hw = CreateMockHardware(isHetero: true, efficiencyClassCount: 2);
            var enMods = engine.InspectAll(hw);
            var enAllowedCategories = new HashSet<string>(StringComparer.Ordinal)
            {
                "Input", "Display", "System", "Disk", "Network", "Audio", "Maintenance"
            };
            Assert(enMods.Count == 22, $"EN modda 22 modül bekleniyordu; gerçek={enMods.Count}");
            foreach (var m in enMods)
            {
                Assert(enAllowedCategories.Contains(m.Category),
                    $"EN modda modül '{m.Id}' İngilizce kategoriye çevrilmemiş: '{m.Category}'");
                Assert(!m.Title.Contains("Brake", StringComparison.OrdinalIgnoreCase),
                    $"EN modül başlığında yapay 'Brake' kalmamalıydı: '{m.Title}'");
            }
            Assert(Strings.MsiReadOnlyBadge == "Read-Only",
                $"MsiReadOnlyBadge EN değeri 'Read-Only' olmalıydı; gerçek='{Strings.MsiReadOnlyBadge}'");
            string enReport = engine.BuildDiagnosticMarkdownReport(hw, enMods);
            Assert(enReport.Contains("System Diagnostic Report", StringComparison.Ordinal)
                && enReport.Contains("ReBAR:", StringComparison.Ordinal)
                && enReport.Contains("Timer:", StringComparison.Ordinal),
                "EN Markdown teşhis raporu İngilizce başlık, ReBAR ve Timer içermeliydi.");

            // 3. XAML dosyalarındaki tüm Loc.Current bağlamaları gerçek Strings anahtarlarına karşılık gelmeli
            string? dir = AppContext.BaseDirectory;
            string? srcDir = null;
            for (int i = 0; i < 10 && dir is not null; i++)
            {
                string candidate = Path.Combine(dir, "src", "TrueTick");
                if (File.Exists(Path.Combine(candidate, "TrueTick.csproj")))
                {
                    srcDir = candidate;
                    break;
                }
                dir = Directory.GetParent(dir)?.FullName;
            }
            Assert(srcDir is not null, "src/TrueTick bulunamadı.");

            var keySet = new HashSet<string>(allKeys, StringComparer.Ordinal);
            var locBindingRegex = new System.Text.RegularExpressions.Regex(@"\{Binding\s+\[([A-Za-z0-9_]+)\],\s*Source=\{x:Static\s+svc:Loc\.Current\}\}");
            int totalBound = 0;
            foreach (string xamlFile in Directory.GetFiles(srcDir!, "*.xaml", SearchOption.AllDirectories))
            {
                if (xamlFile.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                    || xamlFile.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                    continue;
                string content = File.ReadAllText(xamlFile);
                Assert(!content.Contains("x:Static svc:Strings.", StringComparison.Ordinal),
                    $"Canlı dil değişimini engelleyen statik Strings bağlaması kaldı: {xamlFile}");
                foreach (System.Text.RegularExpressions.Match m in locBindingRegex.Matches(content))
                {
                    totalBound++;
                    string key = m.Groups[1].Value;
                    Assert(keySet.Contains(key), $"XAML içinde tanımsız Loc anahtarı '[{key}]': {xamlFile}");
                }
            }
            Assert(totalBound >= 140, $"En az 140 canlı Loc.Current XAML bağlaması bekleniyordu; gerçek={totalBound}");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test54_SystemHealthCarriageReturnUtf16AndStageLog()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test54_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);

            // 1. \r-only DISM progress segments
            byte[] dismBytes = System.Text.Encoding.UTF8.GetBytes(
                "Deployment Image Servicing and Management tool\r[=== 20.0% ]\r[========= 55.5% ]\r[=========== 100.0% ]\rThe operation completed successfully.");
            var dismSegments = new List<string>();
            var dismPercents = new List<int>();
            using (var ms = new MemoryStream(dismBytes))
            {
                _ = SystemHealthService.ReadStreamSegmentsAsync(
                    ms,
                    seg =>
                    {
                        dismSegments.Add(seg);
                        if (SystemHealthService.TryParsePercent(seg) is int p) dismPercents.Add(p);
                    },
                    CancellationToken.None).GetAwaiter().GetResult();
            }
            Assert(dismPercents.Contains(20) && dismPercents.Contains(55) && dismPercents.Contains(100),
                $"DISM \\r yüzdeleri anında ayrıştırılmalıydı; bulunan={string.Join(",", dismPercents)}");

            // 2. UTF-16LE (no BOM) sfc.exe stream with Turkish characters + \r
            string sfcRaw = "Sistem taraması başlıyor.\rDoğrulama %35 tamamlandı.\rDoğrulama %100 tamamlandı.\rWindows Kaynak Koruması herhangi bir bütünlük ihlali bulmadı.";
            byte[] sfcUtf16Bytes = System.Text.Encoding.Unicode.GetBytes(sfcRaw);
            var sfcPercents = new List<int>();
            string sfcCombined;
            using (var ms = new MemoryStream(sfcUtf16Bytes))
            {
                sfcCombined = SystemHealthService.ReadStreamSegmentsAsync(
                    ms,
                    seg =>
                    {
                        if (SystemHealthService.TryParsePercent(seg) is int p) sfcPercents.Add(p);
                    },
                    CancellationToken.None).GetAwaiter().GetResult();
            }
            Assert(sfcPercents.Contains(35) && sfcPercents.Contains(100),
                $"UTF-16LE sfc \\r yüzdeleri ayrıştırılmalıydı; bulunan={string.Join(",", sfcPercents)}");
            Assert(sfcCombined.Contains("bütünlük ihlali bulmadı", StringComparison.OrdinalIgnoreCase),
                $"UTF-16LE Türkçe metin bozulmadan çözümlenmeliydi: {sfcCombined}");

            // 3. TR/EN timestamped stage log (no raw English DISM banner or hardcoded 'kod=')
            var bm = new BackupManager(tempDir);
            var runner = new MockSystemHealthRunner
            {
                Handler = (exe, _, onPct, _) =>
                {
                    onPct?.Invoke(50);
                    onPct?.Invoke(100);
                    string outText = exe.Contains("dism", StringComparison.OrdinalIgnoreCase)
                        ? "Deployment Image Servicing and Management tool\r[=== 100.0% ]\rThe operation completed successfully."
                        : "Windows Resource Protection found corrupt files and successfully repaired them.";
                    return Task.FromResult(new SystemHealthCommandResult(0, outText, false));
                }
            };
            var svc = new SystemHealthService(runner);

            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            var res = svc.RunRepairAsync(
                isAdmin: true,
                corruptionConfirmed: true,
                backupManager: bm,
                restorePointOverride: (_, _) => "Mock RP OK").GetAwaiter().GetResult();

            Assert(res.Verdict == SystemHealthVerdict.Repaired, "Onarım Repaired dönmeliydi.");
            Assert(res.LogEntries is { Count: >= 6 }, "Zaman damgalı aşama günlüğü kayıtları oluşmalıydı.");
            string trLog = res.GetLocalizedLogOutput();
            Assert(!trLog.Contains("kod=", StringComparison.OrdinalIgnoreCase)
                && !trLog.Contains("Deployment Image Servicing", StringComparison.OrdinalIgnoreCase),
                $"Ham CLI başlığı veya sabit 'kod=' ekrana sızmamalıydı:\n{trLog}");
            Assert(trLog.Contains("Bileşen deposu onarımı başlatıldı", StringComparison.OrdinalIgnoreCase),
                "TR aşama günlüğü adım mesajı içermeliydi.");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            string enLog = res.GetLocalizedLogOutput();
            string enSummary = res.GetLocalizedSummary();
            Assert(enLog.Contains("Component store repair started", StringComparison.OrdinalIgnoreCase)
                && enSummary.Contains("repair completed", StringComparison.OrdinalIgnoreCase),
                $"EN dil değişiminde sağlık günlüğü ve özeti canlı İngilizceye dönmeliydi:\n{enSummary}\n{enLog}");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test55_CriticalCloseAndCrossAccountGuards()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test55_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);

            // 1. Window close guards for System Health
            Assert(MainWindow.ShouldBlockCloseDuringHealthOperation(SystemHealthOperationMode.Repair),
                "Onarım sürerken pencere kapanışı engellenmeliydi.");
            Assert(!MainWindow.ShouldBlockCloseDuringHealthOperation(SystemHealthOperationMode.DeepVerify),
                "DeepVerify sırasında kapanış engellenmemeli (iptal edilmeliydi).");
            Assert(MainWindow.ShouldCancelVerifyOnClose(SystemHealthOperationMode.DeepVerify),
                "DeepVerify sürerken kapanışta TryCancelVerifyOnly tetiklenmeliydi.");
            Assert(!MainWindow.ShouldCancelVerifyOnClose(SystemHealthOperationMode.Repair),
                "Onarım sırasında kapanışta iptal tetiklenmemeliydi.");

            // 2. SafeTempCleanupModule cross-account lock
            var crossElev = new ElevationContext(
                IsAdministrator: true,
                ProcessUserSid: "S-1-5-21-1000-2000-3000-500",
                CallerSid: "S-1-5-21-1000-2000-3000-1001",
                InteractiveDesktopSid: "S-1-5-21-1000-2000-3000-1001",
                IsCrossAccountElevation: true,
                LockReason: Strings.CrossAccountHkcuLockReason);
            var bm = new BackupManager(tempDir);
            var engine = new OptimizationEngine(bm, crossElev);
            var hw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1);
            var mods = engine.InspectAll(hw).ToDictionary(m => m.Id, StringComparer.OrdinalIgnoreCase);

            Assert(mods[OptimizationEngine.ModSafeTempCleanup].IsHkcuLocked,
                "SafeTempCleanupModule farklı yönetici hesabında kilitli olmalıydı.");
            var tempApply = engine.Apply(OptimizationEngine.ModSafeTempCleanup, hw);
            Assert(!tempApply.Success, "SafeTempCleanupModule farklı yönetici hesabında çalıştırılmamalıydı.");

            // 3. GameLibraryScanner cross-account lock
            Assert(!GameLibraryScanner.CanModifyUserGameConfig(isCrossAccountElevation: true, out string? reason)
                && !string.IsNullOrWhiteSpace(reason),
                "Farklı yönetici hesabında oyun listesi düzenleme engellenmeliydi.");
            bool threwAdd = false;
            try
            {
                GameLibraryScanner.AddManualGame(@"C:\Games\mock.exe", "Mock", Path.Combine(tempDir, "games.json"), isCrossAccountElevation: true);
            }
            catch (InvalidOperationException)
            {
                threwAdd = true;
            }
            Assert(threwAdd && !File.Exists(Path.Combine(tempDir, "games.json")),
                "Farklı yönetici hesabında AddManualGame games_config.json yazmadan reddetmeliydi.");

            // 4. Win11AiWidgetsBrakeModule uses injected ActiveElevation (not static ElevationGuard.Current)
            var injectedCrossMod = new Win11AiWidgetsBrakeModule(() => crossElev);
            Assert(injectedCrossMod.IsCrossAccountActive,
                "Win11AiWidgetsBrakeModule enjekte edilen ActiveElevation bağlamını okumalıydı.");
            var injectedNormalMod = new Win11AiWidgetsBrakeModule(() => ElevationContext.StandardUser());
            Assert(!injectedNormalMod.IsCrossAccountActive,
                "Standart bağlam enjekte edildiğinde IsCrossAccountActive false olmalıydı.");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test56_EnrichedMarkdownReportHistoryAndPrivacy()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test56_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);
            var engine = new OptimizationEngine(bm, ElevationContext.StandardUser());
            var session = new AppSession(bm, engine);
            var hw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1);

            var initialMods = new List<OptimizationModuleStatus>
            {
                new(OptimizationEngine.ModMouseRawPrecision, "Doğrudan Fare Hassasiyeti", "Giriş", "S", "E",
                    ModuleState.Improvable, StateLabels.Uygulanabilir, false,
                    Array.Empty<SettingDiffRow>(), Array.Empty<string>(), AutoRecommended: true, Tier: ModuleTier.Recommended)
            };
            session.UpdateSnapshot(hw, initialMods, recomputeSortOrder: true);

            // Second scan marks the module Optimal — initial scan snapshot MUST remain unchanged!
            var postMods = new List<OptimizationModuleStatus>
            {
                initialMods[0] with { State = ModuleState.Optimal, StateLabel = StateLabels.Aktif }
            };
            session.UpdateSnapshot(hw, postMods, recomputeSortOrder: false);

            Assert(session.InitialRecommendations is not null
                && session.InitialRecommendations.ImprovableRecommendedModules.Count == 1
                && session.InitialRecommendations.ImprovableRecommendedModules[0].ModuleId == OptimizationEngine.ModMouseRawPrecision,
                "İlk tarama önerileri sonraki yeniden taramada ezilmemeliydi.");

            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            session.RecordAppliedAction("Doğrudan Fare Hassasiyeti", $"Uygulandı: {Path.Combine(userProfile, "secret_apply.json")}", true);
            session.RecordAppliedAction("Oyun Modu", "Etkinleştirildi", true);
            session.RecordRevertedAction("Doğrudan Fare Hassasiyeti", $"Geri alındı: {Path.Combine(userProfile, "secret_revert.json")}", true);

            for (int i = 1; i <= 75; i++)
                session.AppendSessionLogLine($"[12:00:{i % 60:00}] LogEntry #{i:00} path={Path.Combine(userProfile, "AppData", "file.txt")}");

            var ctx = session.BuildReportSessionContext(60);
            Assert(ctx.AppliedActions.Count == 2 && ctx.RevertedActions.Count == 1 && ctx.RecentLogLines.Count == 60,
                $"Oturum bağlamı beklenen sayılarda olmalıydı (applied={ctx.AppliedActions.Count}, reverted={ctx.RevertedActions.Count}, logs={ctx.RecentLogLines.Count}).");

            // TR report check
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            string trReport = engine.BuildDiagnosticMarkdownReport(hw, postMods, ctx);
            Assert(trReport.Contains("## İlk Tarama Önerileri", StringComparison.Ordinal)
                && trReport.Contains("## Bu Oturumda Uygulananlar", StringComparison.Ordinal)
                && trReport.Contains("## Bu Oturumda Geri Alınanlar", StringComparison.Ordinal)
                && trReport.Contains("## Oturum Günlüğü (Son ~60 Satır)", StringComparison.Ordinal),
                "TR zenginleştirilmiş rapor tüm 4 yeni bölümü içermeliydi.");
            Assert(trReport.Contains("LogEntry #75", StringComparison.Ordinal) && !trReport.Contains("LogEntry #01", StringComparison.Ordinal),
                "Oturum günlüğü yalnızca son 60 satırı içermeliydi.");
            Assert(!trReport.Contains(userProfile, StringComparison.OrdinalIgnoreCase) && trReport.Contains("%USERPROFILE%", StringComparison.Ordinal),
                "TR rapordaki tüm yeni bölümler %USERPROFILE% ile maskelenmeliydi.");

            // EN report check
            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            string enReport = engine.BuildDiagnosticMarkdownReport(hw, postMods, ctx);
            Assert(enReport.Contains("## Initial Scan Recommendations", StringComparison.Ordinal)
                && enReport.Contains("1:1 Mouse Precision", StringComparison.Ordinal)
                && enReport.Contains("## Applied in This Session", StringComparison.Ordinal)
                && enReport.Contains("## Reverted in This Session", StringComparison.Ordinal)
                && enReport.Contains("## Session Activity Log (Last ~60 Lines)", StringComparison.Ordinal),
                "EN zenginleştirilmiş rapor tüm 4 yeni bölümü İngilizce başlık ve modül adıyla içermeliydi.");
            Assert(!enReport.Contains(userProfile, StringComparison.OrdinalIgnoreCase) && enReport.Contains("%USERPROFILE%", StringComparison.Ordinal),
                "EN rapordaki tüm yeni bölümler %USERPROFILE% ile maskelenmeliydi.");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test57_ExtendedEnglishLocalizationIntegrity()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        try
        {
            LocalizationService.SetLanguage(AppLanguage.En, persist: false);

            Assert(ModuleLocalization.TranslateSecurityFlag("Aktif (Şifreli)") == "On (Encrypted)",
                "BitLocker 'Aktif (Şifreli)' EN çevirisi başarısız.");
            Assert(ModuleLocalization.TranslateTopologyLabel("Hibrit (3 Katmanlı)") == "Hybrid (3 Tier)",
                "3 katmanlı CPU topolojisi EN çevirisi başarısız.");
            Assert(ModuleLocalization.TranslateTopologyLabel("Standart (Homojen)") == "Standard (Uniform)",
                "Homojen CPU topolojisi EN çevirisi başarısız.");

            var apuFinding = new SmartFindingRecord("ram_16gb_apu_uma", "Warn", "TR", "TR");
            Assert(ModuleLocalization.TranslateSmartFindingTitle(apuFinding).Contains("APU / UMA", StringComparison.Ordinal),
                "ram_16gb_apu_uma EN başlığı eksik.");

            Assert(PowerNative.FormatOverlayFriendlyName(PowerNative.OverlayBestPowerEfficiencyGuid) == "Best Power Efficiency",
                "PowerNative EN overlay çevirisi başarısız.");
            Assert(ServiceNative.FormatStartType(null) == "Not installed",
                "ServiceNative null start type EN çevirisi başarısız.");

            var msiDev = new MsiDeviceDiagnostic("Mock GPU", "Ekran Kartı", @"PCI\VEN_10DE", MsiInterruptState.MsiEnabled, "Yüksek", 3);
            Assert(msiDev.PriorityDisplay == "High" && msiDev.CategoryDisplay == "Graphics",
                $"MsiDeviceDiagnostic canlı EN çevirisi başarısız: {msiDev.CategoryDisplay} / {msiDev.PriorityDisplay}");

            Assert(StartupAuditorService.LocalizeCriticalReason("Ses sürücü yardımcısı") == "Audio driver helper",
                "StartupAuditorService kritik neden EN çevirisi başarısız.");
            Assert(StartupAuditorService.LocalizeScheduledTaskStatus("Hazır") == "Ready"
                && StartupAuditorService.LocalizeScheduledTaskStatus("Devre Dışı") == "Disabled"
                && StartupAuditorService.LocalizeScheduledTaskStatus("Çalışıyor") == "Running",
                "StartupAuditorService schtasks durum EN çevirisi başarısız.");
            Assert(PowerNative.LocalizePowerSchemeName(PowerNative.SchemeBalancedGuid, "Dengeli") == "Balanced"
                && PowerNative.LocalizePowerSchemeName(PowerNative.SchemeHighPerformanceGuid, "Yüksek performans") == "High Performance"
                && PowerNative.LocalizePowerSchemeName(PowerNative.SchemePowerSaverGuid, "Güç tasarrufu") == "Power Saver"
                && PowerNative.LocalizePowerSchemeName(PowerNative.SchemeUltimatePerformanceGuid, "Nihai Performans") == "Ultimate Performance",
                "PowerNative 4 standart güç planı GUID EN çevirisi başarısız.");

            var sampleBackup = new OptimizationBackup
            {
                ModuleId = "recommended_bundle",
                RegistryEntries = new List<RegistryBackupEntry>
                {
                    new() { Hive = "HKCU", SubKey = "K", ValueName = "V", Existed = false, SourceModuleId = OptimizationEngine.ModMouseRawPrecision }
                }
            };
            Assert(BackupManager.BuildReadableModulesSummary(sampleBackup) == "1:1 Mouse Precision",
                "BackupManager EN modül adı çevirisi başarısız.");
            Assert(BackupManager.FormatRegistryEntryValue(sampleBackup.RegistryEntries[0], true).Contains("Absent", StringComparison.Ordinal),
                "BackupManager EN fark değeri çevirisi başarısız.");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
        }
    }

    private static void Test58_AuditFixesCrossAccountRevertEnConflictAndOemCodePage()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test58_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);
            var hw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1);
            var crossElev = new ElevationContext(true, "S-1-5-21-1000-2", "S-1-5-21-1000-1", "S-1-5-21-1000-1", true, Strings.CrossAccountHkcuLockReason);

            // 1. Win11AiWidgetsBrakeModule.Revert must pass IsCrossAccountActive into TryRevertFromBackup
            bm.SaveBackup(new OptimizationBackup
            {
                ModuleId = OptimizationEngine.ModWin11AiWidgetsBrake,
                ModuleTitle = "Windows 11 AI & Widgets Freni",
                RequiresAdmin = true,
                RegistryEntries = new List<RegistryBackupEntry>
                {
                    new()
                    {
                        Hive = "HKCU",
                        SubKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                        ValueName = "TaskbarDa",
                        Existed = true,
                        Kind = "DWord",
                        DWordValue = 1,
                        SourceModuleId = OptimizationEngine.ModWin11AiWidgetsBrake
                    }
                }
            });
            var win11Mod = new Win11AiWidgetsBrakeModule(() => crossElev);
            var revertRes = win11Mod.Revert(hw, bm, isAdmin: true);
            Assert(!revertRes.Success && revertRes.Message.Contains("HKCU", StringComparison.OrdinalIgnoreCase),
                $"Farklı yönetici hesabında Win11AiWidgetsBrakeModule HKCU içeren yedeği geri yüklememeliydi; msg={revertRes.Message}");

            // 2. BackupManager.RestoreBackup blocks JsonFileEntries-only backup under cross-account elevation
            var jsonOnlyBackup = new OptimizationBackup
            {
                ModuleId = OptimizationEngine.ModHybridGpuRouting,
                ModuleTitle = "Arka Plan Uygulama GPU Ayrımı",
                RequiresAdmin = false,
                JsonFileEntries = new List<JsonFileBackupEntry>
                {
                    new()
                    {
                        FilePath = Path.Combine(tempDir, "Spotify", "prefs"),
                        Existed = true,
                        OriginalContent = "ui.hardware_acceleration=false",
                        SourceModuleId = OptimizationEngine.ModHybridGpuRouting
                    }
                }
            };
            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            var jsonRestoreEn = bm.RestoreBackup(jsonOnlyBackup, isAdmin: true, isCrossAccountElevation: true);
            Assert(!jsonRestoreEn.Success && jsonRestoreEn.Message.Contains("cross-account", StringComparison.OrdinalIgnoreCase),
                $"Farklı yönetici hesabında JsonFileEntries geri yüklemesi EN gerekçeyle engellenmeliydi; msg={jsonRestoreEn.Message}");

            // 3. EN ModuleLocalization.LocalizeModuleStatus must NOT overwrite IsHkcuLocked warning with desktop/X3D cautions
            var lockedLaptopGpuMod = new OptimizationModuleStatus(
                Id: OptimizationEngine.ModHybridGpuRouting,
                Title: "Arka Plan Uygulama GPU Ayrımı",
                Category: "Görüntü",
                ShortSummary: "S",
                EngineeringNote: "E",
                State: ModuleState.Improvable,
                StateLabel: StateLabels.Uygulanabilir,
                RequiresAdmin: false,
                DiffRows: Array.Empty<SettingDiffRow>(),
                AffectedItems: Array.Empty<string>(),
                AutoRecommended: false,
                ConflictWarning: Strings.CrossAccountHkcuLockReason,
                Tier: ModuleTier.Recommended,
                IsHkcuLocked: true);
            var locLocked = ModuleLocalization.LocalizeModuleStatus(lockedLaptopGpuMod);
            Assert(locLocked.ConflictWarning is not null
                && locLocked.ConflictWarning.Contains("different administrator account", StringComparison.OrdinalIgnoreCase)
                && !locLocked.ConflictWarning.Contains("Desktop", StringComparison.OrdinalIgnoreCase),
                $"EN IsHkcuLocked uyarısı sahte masaüstü metniyle ezilmemeliydi; gerçek={locLocked.ConflictWarning}");

            // 4. CP857 Turkish OEM codepage decoding
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
            byte[] cp857Sample = System.Text.Encoding.GetEncoding(857).GetBytes("Hazır,Çalışıyor,Devre Dışı");
            string decoded = StartupAuditorService.DecodeOemOutput(cp857Sample, codePageOverride: 857);
            Assert(decoded == "Hazır,Çalışıyor,Devre Dışı",
                $"CP857 OEM çözümlemesi Türkçe karakterleri korumalıydı; gerçek={decoded}");

            // 5. Bundle backup title single-source translation in EN
            string recEn = ModuleLocalization.TranslateBackupTitle("recommended_bundle", "Temel Ayarlar Paketi (6 modül)");
            string driftEn = ModuleLocalization.TranslateBackupTitle("drift_repair_bundle", "Değişmiş Ayar Onarımı (2 modül)");
            string profEn = ModuleLocalization.TranslateBackupTitle("profile_bundle", "Profil: FPS (5 modül)");
            Assert(recEn == "Core Tweaks Package (6 modules)"
                && driftEn == "Changed Settings Repair (2 modules)"
                && profEn == "Profile: FPS (5 modules)",
                $"Paket yedek başlıkları EN modda çevrilmeliydi: {recEn} | {driftEn} | {profEn}");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test59_ExtendedPrivacyMaskingSidShortDosAndCrossAccountUser()
    {
        const string raw =
            "Profile: C:\\Users\\ArdaPersonal\\AppData\\Local\\Temp\\x.tmp\n" +
            "Short83: C:\\Users\\ILHAMI~1\\AppData\\Local\\Temp\\y.tmp | C:/Users/KARAM~1/file.txt\n" +
            "SID: HKU\\S-1-5-21-3623811015-3361044348-30300820-1001\\Software\\Test\n" +
            "CrossAccountDesktop: C:\\Users\\DesktopOwner\\Games\\game.exe (Owner: DesktopOwner)\n" +
            "TechKeep: Windows 11 Pro • AMD Ryzen 7 • MSI Mode";

        string masked = OptimizationEngine.SanitizeReportPrivacy(
            raw,
            userProfileOverride: @"C:\Users\ArdaPersonal",
            userNameOverride: "Pro",
            machineNameOverride: "DESKTOP-9988",
            interactiveUserNameOverride: "DesktopOwner");

        Assert(!masked.Contains("ArdaPersonal", StringComparison.OrdinalIgnoreCase) && masked.Contains("%USERPROFILE%", StringComparison.Ordinal),
            "Aktif kullanıcı profili maskelenmeliydi.");
        Assert(!masked.Contains("ILHAMI~1", StringComparison.OrdinalIgnoreCase) && !masked.Contains("KARAM~1", StringComparison.OrdinalIgnoreCase),
            $"8.3 kısa DOS kullanıcı yolları maskelenmeliydi: {masked}");
        Assert(!masked.Contains("S-1-5-21-3623811015", StringComparison.OrdinalIgnoreCase) && masked.Contains("<SID>", StringComparison.Ordinal),
            $"Windows SID dizeleri <SID> ile maskelenmeliydi: {masked}");
        Assert(!masked.Contains("DesktopOwner", StringComparison.OrdinalIgnoreCase),
            $"Farklı-hesap etkileşimli masaüstü kullanıcısı maskelenmeliydi: {masked}");
        Assert(masked.Contains("Windows 11 Pro", StringComparison.Ordinal) && masked.Contains("AMD Ryzen 7", StringComparison.Ordinal),
            "Teknik kelimeler (Pro, AMD) bozulmamalıydı.");
    }

    private static void Test60_AnonymousReportFileNameAndHighEfficiencyTables()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test60_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);
            var engine = new OptimizationEngine(bm, ElevationContext.StandardUser());
            var session = new AppSession(bm, engine);

            var fixedTs = new DateTime(2026, 12, 11, 14, 35, 0);
            var desktopHw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1);
            var laptopHw = desktopHw with { IsLaptop = true, DeviceTypeLabel = "Dizüstü" };

            string desktopFile = OptimizationEngine.BuildDefaultReportFileName(desktopHw, fixedTs);
            string desktopFileAgain = OptimizationEngine.BuildDefaultReportFileName(desktopHw, fixedTs);
            string laptopFile = OptimizationEngine.BuildDefaultReportFileName(laptopHw, fixedTs);

            Assert(desktopFile == desktopFileAgain, "Anonim rapor dosya adı deterministik olmalıydı.");
            Assert(System.Text.RegularExpressions.Regex.IsMatch(desktopFile, @"^TT_261211_1435_D[0-9A-F]{4}\.md$"),
                $"Masaüstü rapor dosya adı TT_YYMMDD_HHmm_DXXXX.md formatında olmalıydı; gerçek={desktopFile}");
            Assert(System.Text.RegularExpressions.Regex.IsMatch(laptopFile, @"^TT_261211_1435_L[0-9A-F]{4}\.md$"),
                $"Laptop rapor dosya adı TT_YYMMDD_HHmm_LXXXX.md formatında olmalıydı; gerçek={laptopFile}");
            Assert(!desktopFile.Contains("Mock", StringComparison.OrdinalIgnoreCase) && !desktopFile.Contains("TrueTick", StringComparison.OrdinalIgnoreCase),
                "Rapor dosya adı donanım marka/kullanıcı adı sızdırmamalıydı.");

            // Capture initial scan in TR, then export report in EN -> Initial Recommendations MUST dynamically translate!
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            var mods = new List<OptimizationModuleStatus>
            {
                new(OptimizationEngine.ModMouseRawPrecision, "Doğrudan Fare Hassasiyeti", "Giriş",
                    "Windows işaretçi ivmesini kapatır.", "E",
                    ModuleState.Improvable, StateLabels.Uygulanabilir, false,
                    new[] { new SettingDiffRow("MouseSpeed", "1", "0", @"HKCU\Control Panel\Mouse") },
                    Array.Empty<string>(), AutoRecommended: true, Tier: ModuleTier.Recommended)
            };
            session.UpdateSnapshot(desktopHw, mods, recomputeSortOrder: true);

            string trMd = engine.BuildDiagnosticMarkdownReport(desktopHw, mods, session.BuildReportSessionContext(60));
            Assert(!trMd.Contains("<details", StringComparison.OrdinalIgnoreCase)
                && trMd.Contains("| Alan | Değer |", StringComparison.Ordinal)
                && trMd.Contains("| Cihaz Kodu | `D", StringComparison.Ordinal)
                && trMd.Contains("| Modül | Kategori | Durum | Özet |", StringComparison.Ordinal)
                && trMd.Contains("### Parametre Ayrıntıları", StringComparison.Ordinal),
                "TR rapor kompakt özet tablosu, modül özeti tablosu ve parametre ayrıntılarını ham HTML olmadan içermeliydi.");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            var enMods = mods.Select(ModuleLocalization.LocalizeModuleStatus).ToList();
            string enMd = engine.BuildDiagnosticMarkdownReport(desktopHw, enMods, session.BuildReportSessionContext(60));
            Assert(!enMd.Contains("<details", StringComparison.OrdinalIgnoreCase)
                && enMd.Contains("| Field | Value |", StringComparison.Ordinal)
                && enMd.Contains("| Device Code | `D", StringComparison.Ordinal)
                && enMd.Contains("| Module | Category | Status | Summary |", StringComparison.Ordinal)
                && enMd.Contains("### Parameter Details", StringComparison.Ordinal)
                && enMd.Contains("## Initial Scan Recommendations", StringComparison.Ordinal)
                && (enMd.Contains("recommended optimization ready to apply", StringComparison.OrdinalIgnoreCase)
                    || enMd.Contains("recommended optimizations ready to apply", StringComparison.OrdinalIgnoreCase))
                && !enMd.Contains("önerilen optimizasyon uygulanabilir", StringComparison.OrdinalIgnoreCase),
                $"TR ilk tarama sonrası EN raporda ilk öneriler İngilizceye çözümlenmeliydi.");

            // CLI out-of-session (sessionContext == null) check
            string cliEn = engine.BuildDiagnosticMarkdownReport(desktopHw, enMods, sessionContext: null);
            Assert(cliEn.Contains("Out-of-session scan", StringComparison.Ordinal),
                "CLI oturumsuz raporu temiz oturum dışı tarama notu yazmalıydı.");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test61_ShortDisplayVersionFormatting()
    {
        Assert(AppInfo.FormatShortDisplayVersion("1.2.0") == "v1.2",
            $"1.2.0 -> v1.2 olmalıydı; gerçek={AppInfo.FormatShortDisplayVersion("1.2.0")}");
        Assert(AppInfo.FormatShortDisplayVersion("1.2.1") == "v1.2.1",
            $"1.2.1 -> v1.2.1 olmalıydı; gerçek={AppInfo.FormatShortDisplayVersion("1.2.1")}");
        Assert(AppInfo.FormatShortDisplayVersion("1.2.0-dev") == "v1.2.0-dev",
            $"1.2.0-dev -> v1.2.0-dev olmalıydı; gerçek={AppInfo.FormatShortDisplayVersion("1.2.0-dev")}");
        Assert(AppInfo.FormatShortDisplayVersion("v1.2.0+abc1234") == "v1.2",
            $"v1.2.0+abc1234 -> v1.2 olmalıydı; gerçek={AppInfo.FormatShortDisplayVersion("v1.2.0+abc1234")}");
        Assert(AppInfo.FormatShortDisplayVersion("2.0.0") == "v2.0",
            $"2.0.0 -> v2.0 olmalıydı; gerçek={AppInfo.FormatShortDisplayVersion("2.0.0")}");

        // Teknik sürüm 1.3.0 korunmalı, kısa sürüm v1.3 olmalı
        Assert(AppInfo.Version == "1.3.0", $"AppInfo.Version 1.3.0 olmalıydı; gerçek={AppInfo.Version}");
        Assert(AppInfo.DisplayVersion == "v1.3.0", $"AppInfo.DisplayVersion v1.3.0 olmalıydı; gerçek={AppInfo.DisplayVersion}");
        Assert(AppInfo.ShortDisplayVersion == "v1.3", $"AppInfo.ShortDisplayVersion v1.3 olmalıydı; gerçek={AppInfo.ShortDisplayVersion}");
    }

    private static void Test62_Phase2ManifestDpiAndNineLayerIcon()
    {
        string? dir = AppContext.BaseDirectory;
        string? srcDir = null;
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir, "src", "TrueTick");
            if (File.Exists(Path.Combine(candidate, "TrueTick.csproj")))
            {
                srcDir = candidate;
                break;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        Assert(srcDir is not null, "src/TrueTick bulunamadı.");

        string manifestPath = Path.Combine(srcDir!, "app.manifest");
        Assert(File.Exists(manifestPath), "app.manifest bulunamadı.");
        string manifest = File.ReadAllText(manifestPath);
        Assert(manifest.Contains("PerMonitorV2", StringComparison.Ordinal)
            && manifest.Contains("asInvoker", StringComparison.Ordinal)
            && !manifest.Contains("requireAdministrator", StringComparison.OrdinalIgnoreCase),
            "app.manifest PerMonitorV2 ve asInvoker içermeli, UAC zorlamamalıydı.");

        string csproj = File.ReadAllText(Path.Combine(srcDir!, "TrueTick.csproj"));
        Assert(csproj.Contains("<ApplicationManifest>app.manifest</ApplicationManifest>", StringComparison.Ordinal)
            && csproj.Contains("<Version>1.3.0</Version>", StringComparison.Ordinal)
            && !csproj.Contains("truetick-logo.png", StringComparison.OrdinalIgnoreCase),
            "TrueTick.csproj manifest, 1.3.0 sürüm ve vektör logo geçişini yansıtmalıydı.");

        byte[] ico = File.ReadAllBytes(Path.Combine(srcDir!, "Assets", "truetick.ico"));
        Assert(ico.Length > 1000, "truetick.ico geçersiz boyutta.");
        ushort layerCount = BitConverter.ToUInt16(ico, 4);
        Assert(layerCount == 9, $"truetick.ico 9 katmanlı olmalıydı; gerçek={layerCount}");
        var dims = new HashSet<int>();
        for (int i = 0; i < layerCount; i++)
        {
            int w = ico[6 + i * 16];
            if (w == 0) w = 256;
            dims.Add(w);
        }
        foreach (int expected in new[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 })
            Assert(dims.Contains(expected), $"truetick.ico içinde {expected}x{expected} katmanı eksik.");
    }

    private static void Test63_NetPendingRebootSnapshotTracking()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test63_{Guid.NewGuid():N}");
        try
        {
            var bm = new BackupManager(tempDir);
            var session = new AppSession(bm);
            var hw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1);

            static OptimizationModuleStatus MakeMod(string id, ModuleState state, string label, string cur, string target, string path) =>
                new(id, id, "Sistem", "S", "E", state,
                    state == ModuleState.Optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
                    RequiresAdmin: true,
                    DiffRows: new[] { new SettingDiffRow(label, cur, target, path) },
                    AffectedItems: Array.Empty<string>(),
                    AutoRecommended: true,
                    Tier: ModuleTier.Recommended);

            // Başlangıç snapshot'ı: prio=Improvable (2), gpu=Optimal (2), mouse=Improvable (1)
            var baselineMods = new[]
            {
                MakeMod(OptimizationEngine.ModWinGamePrioNet, ModuleState.Improvable, "Win32PrioritySeparation", "2", "38", @"HKLM\SYSTEM\PriorityControl"),
                MakeMod(OptimizationEngine.ModGpuPresentationHygiene, ModuleState.Optimal, "HwSchMode", "Açık (2)", "Açık (2)", @"HKLM\SYSTEM\GraphicsDrivers"),
                MakeMod(OptimizationEngine.ModMouseRawPrecision, ModuleState.Improvable, "MouseSpeed", "1", "0", @"HKCU\Control Panel\Mouse")
            };
            session.UpdateSnapshot(hw, baselineMods, recomputeSortOrder: true);
            Assert(!session.PendingReboot && session.PendingRebootModuleIds.Count == 0,
                "İlk taramada bekleyen yeniden başlatma false olmalıydı.");

            // 1. Reboot gerektirmeyen modül (mouse) değişse bile PendingReboot false kalmalı
            var mouseApplied = new[]
            {
                baselineMods[0],
                baselineMods[1],
                MakeMod(OptimizationEngine.ModMouseRawPrecision, ModuleState.Optimal, "MouseSpeed", "0", "0", @"HKCU\Control Panel\Mouse")
            };
            session.UpdateSnapshot(hw, mouseApplied, recomputeSortOrder: false);
            Assert(!session.PendingReboot, "Reboot gerektirmeyen modül PendingReboot tetiklememeliydi.");

            // 2. Apply -> Revert: prio uygulanır (PendingReboot=true), sonra başlangıç değerine geri alınır (PendingReboot=false)
            var prioApplied = new[]
            {
                MakeMod(OptimizationEngine.ModWinGamePrioNet, ModuleState.Optimal, "Win32PrioritySeparation", "38", "38", @"HKLM\SYSTEM\PriorityControl"),
                baselineMods[1],
                mouseApplied[2]
            };
            session.UpdateSnapshot(hw, prioApplied, recomputeSortOrder: false);
            Assert(session.PendingReboot && session.IsModulePendingReboot(OptimizationEngine.ModWinGamePrioNet),
                "Reboot modülü başlangıçtan farklılaştığında PendingReboot=true olmalıydı.");

            session.UpdateSnapshot(hw, new[] { baselineMods[0], baselineMods[1], mouseApplied[2] }, recomputeSortOrder: false);
            Assert(!session.PendingReboot && session.PendingRebootModuleIds.Count == 0,
                "Apply -> Revert ile başlangıç değerine dönülünce PendingReboot=false olmalıydı.");

            // 3. Revert -> Apply (başlangıçta Optimal olan gpu modülü geri alınıp tekrar başlangıçtaki Optimal değerine döndürülür)
            var gpuReverted = new[]
            {
                baselineMods[0],
                MakeMod(OptimizationEngine.ModGpuPresentationHygiene, ModuleState.Improvable, "HwSchMode", "Kapalı (1)", "Açık (2)", @"HKLM\SYSTEM\GraphicsDrivers"),
                mouseApplied[2]
            };
            session.UpdateSnapshot(hw, gpuReverted, recomputeSortOrder: false);
            Assert(session.PendingReboot && session.IsModulePendingReboot(OptimizationEngine.ModGpuPresentationHygiene),
                "Başlangıçta Optimal olan reboot modülü geri alındığında PendingReboot=true olmalıydı.");

            // Başlangıç TR ("Açık (2)"), yeni tarama EN ("On (2)") ile dönse bile net fark = 0 -> PendingReboot=false!
            var gpuRestoredInEn = new[]
            {
                baselineMods[0],
                MakeMod(OptimizationEngine.ModGpuPresentationHygiene, ModuleState.Optimal, "HwSchMode", "On (2)", "On (2)", @"HKLM\SYSTEM\GraphicsDrivers"),
                mouseApplied[2]
            };
            session.UpdateSnapshot(hw, gpuRestoredInEn, recomputeSortOrder: false);
            Assert(!session.PendingReboot && session.PendingRebootModuleIds.Count == 0,
                "Başlangıç değerine dönülünce (EN dilinde bile) net yeniden başlatma false olmalıydı.");

            // 4. İki reboot modülü birlikte değişir -> biri geri dönünce hala true, ikisi de dönünce false
            session.UpdateSnapshot(hw, new[] { prioApplied[0], gpuReverted[1], mouseApplied[2] }, recomputeSortOrder: false);
            Assert(session.PendingReboot && session.PendingRebootModuleIds.Count == 2,
                "İki reboot modülü değiştiğinde sayı 2 olmalıydı.");

            session.UpdateSnapshot(hw, new[] { baselineMods[0], gpuReverted[1], mouseApplied[2] }, recomputeSortOrder: false);
            Assert(session.PendingReboot && session.PendingRebootModuleIds.Count == 1 && session.IsModulePendingReboot(OptimizationEngine.ModGpuPresentationHygiene),
                "Yalnızca biri geri döndüğünde kalan diğer modül nedeniyle PendingReboot=true kalmalıydı.");

            session.UpdateSnapshot(hw, new[] { baselineMods[0], baselineMods[1], mouseApplied[2] }, recomputeSortOrder: false);
            Assert(!session.PendingReboot && session.PendingRebootModuleIds.Count == 0,
                "Tüm reboot modülleri başlangıç snapshot'ına döndüğünde PendingReboot=false olmalıydı.");
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test64_LiquidPillDirectionalMotionAndReducedMotion()
    {
        Assert(UiMotionHelper.DesiredFrameRate == 120, $"Hedef kare hızı varsayılanı 120 olmalıydı; gerçek={UiMotionHelper.DesiredFrameRate}");
        Assert(UiMotionHelper.TabTransitionDurationMs == 120 && UiMotionHelper.TabTransitionOffsetY == 6.0,
            "Sıfır offscreen Opacity yönlü sekme geçişi 120 ms ve ±6 px olmalıydı.");

        int prevActiveHz = UiMotionHelper.ActiveFrameRate;
        try
        {
            UiMotionHelper.SetActiveMonitorFrameRate(240);
            Assert(UiMotionHelper.ActiveFrameRate == 240, "240 Hz monitör senkronu 240 olmalıydı.");
            UiMotionHelper.SetActiveMonitorFrameRate(180);
            Assert(UiMotionHelper.ActiveFrameRate == 180, "180 Hz monitör senkronu 180 olmalıydı.");
            UiMotionHelper.SetActiveMonitorFrameRate(360);
            Assert(UiMotionHelper.ActiveFrameRate == 240, "360 Hz üst sınırı 240'a kırpılmalıydı.");
            UiMotionHelper.SetActiveMonitorFrameRate(30);
            Assert(UiMotionHelper.ActiveFrameRate == 60, "30 Hz alt sınırı 60'a kırpılmalıydı.");
            UiMotionHelper.SetActiveMonitorFrameRate(0);
            Assert(UiMotionHelper.ActiveFrameRate == 120, "Geçersiz Hz fallback 120 olmalıydı.");
        }
        finally
        {
            UiMotionHelper.SetActiveMonitorFrameRate(prevActiveHz);
        }

        Exception? staError = null;
        var staThread = new System.Threading.Thread(() =>
        {
            try
            {
                var tabTarget = new System.Windows.Controls.Grid { Opacity = 1.0 };
                UiMotionHelper.PrepareTabEntrance(tabTarget, direction: 1, clientAreaAnimationOverride: true);
                Assert(tabTarget.Opacity == 1.0
                    && tabTarget.RenderTransform is System.Windows.Media.TranslateTransform ttDown
                    && ttDown.Y == UiMotionHelper.TabTransitionOffsetY,
                    "Aşağı inişte PrepareTabEntrance Opacity=1.0 ve +6 px hazırlamalıydı.");

                UiMotionHelper.PrepareTabEntrance(tabTarget, direction: -1, clientAreaAnimationOverride: true);
                Assert(tabTarget.Opacity == 1.0
                    && tabTarget.RenderTransform is System.Windows.Media.TranslateTransform ttUp
                    && ttUp.Y == -UiMotionHelper.TabTransitionOffsetY,
                    "Yukarı çıkışta PrepareTabEntrance Opacity=1.0 ve -6 px hazırlamalıydı.");

                UiMotionHelper.PrepareTabEntrance(tabTarget, direction: 1, clientAreaAnimationOverride: false);
                Assert(tabTarget.Opacity == 1.0
                    && tabTarget.RenderTransform is System.Windows.Media.TranslateTransform ttOff
                    && ttOff.Y == 0.0,
                    "ClientAreaAnimation=false iken PrepareTabEntrance anında sıfır ofsetle görünür bırakmalıydı.");

                var pill = new System.Windows.Controls.Border { Width = 3, Height = 18 };
                var targetColor = System.Windows.Media.Color.FromRgb(0x34, 0xD3, 0x99);
                UiMotionHelper.AnimateRailIndicator(pill, 42.0, targetColor, animate: true, clientAreaAnimationOverride: false);
                Assert(pill.RenderTransform is System.Windows.Media.TransformGroup tg
                    && tg.Children[1] is System.Windows.Media.TranslateTransform pillT
                    && pillT.Y == 42.0
                    && pill.Background is System.Windows.Media.SolidColorBrush sb
                    && sb.Color == targetColor,
                    "ClientAreaAnimation=false iken kayan damla hedef Y ve renge anında oturmalıydı.");
            }
            catch (Exception ex)
            {
                staError = ex;
            }
        });
        staThread.SetApartmentState(System.Threading.ApartmentState.STA);
        staThread.Start();
        staThread.Join();
        if (staError is not null)
            throw staError;

        string? dir = AppContext.BaseDirectory;
        string? mainWindowCs = null;
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir, "src", "TrueTick", "MainWindow.xaml.cs");
            if (File.Exists(candidate))
            {
                mainWindowCs = candidate;
                break;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        Assert(mainWindowCs is not null, "MainWindow.xaml.cs bulunamadı.");
        string mwText = File.ReadAllText(mainWindowCs!);
        int swIdx = mwText.IndexOf("private void SwitchLanguage(", StringComparison.Ordinal);
        Assert(swIdx >= 0, "SwitchLanguage metodu bulunamadı.");
        int swEnd = mwText.IndexOf("}", swIdx, StringComparison.Ordinal);
        string swBody = mwText[swIdx..swEnd];
        Assert(!swBody.Contains("AnimateTabEntrance", StringComparison.Ordinal)
            && !swBody.Contains("SelectTab", StringComparison.Ordinal),
            "TR|EN dil değişimi sekme geçiş animasyonunu tetiklememeliydi.");
    }

    private static void Test65_OverviewRowClickGuardAndSelectableTechnicalText()
    {
        string? dir = AppContext.BaseDirectory;
        string? srcDir = null;
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir, "src", "TrueTick");
            if (File.Exists(Path.Combine(candidate, "TrueTick.csproj")))
            {
                srcDir = candidate;
                break;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        Assert(srcDir is not null, "src/TrueTick bulunamadı.");

        // 1. OverviewView: Öncelikli eylem / çoklu ekran satırında satır geneli tıklama ve el imleci olmamalı;
        //    aksiyon yalnızca düğme Click işleyicisinde olmalı.
        string overviewXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "OverviewView.xaml"));
        string overviewCs = File.ReadAllText(Path.Combine(srcDir!, "Views", "OverviewView.xaml.cs"));
        Assert(!overviewXaml.Contains("BorderFindingCard_MouseUp", StringComparison.Ordinal)
            && !overviewXaml.Contains("MouseLeftButtonUp", StringComparison.Ordinal)
            && !overviewXaml.Contains("CardCursor", StringComparison.Ordinal),
            "OverviewView.xaml öncelikli eylem / çoklu ekran satırında satır geneli tıklama veya el imleci bulunmamalıydı.");
        Assert(!overviewCs.Contains("BorderFindingCard_MouseUp", StringComparison.Ordinal),
            "OverviewView.xaml.cs satır geneli tıklama işleyicisi kaldırılmış olmalıydı.");
        Assert(overviewXaml.Contains("Click=\"BtnFindingAction_Click\"", StringComparison.Ordinal),
            "OverviewView.xaml aksiyon düğmeleri BtnFindingAction_Click işleyicisine bağlı olmalıydı.");

        // 2. App.xaml: SelectableTextStyle tanımı (IsReadOnly=True, BorderThickness=0, FocusVisualStyle=null, SelectionBrush)
        string appXaml = File.ReadAllText(Path.Combine(srcDir!, "App.xaml"));
        int styleStart = appXaml.IndexOf("x:Key=\"SelectableTextStyle\"", StringComparison.Ordinal);
        Assert(styleStart >= 0, "App.xaml içinde SelectableTextStyle tanımı bulunamadı.");
        int styleEnd = appXaml.IndexOf("</Style>", styleStart, StringComparison.Ordinal);
        Assert(styleEnd > styleStart, "SelectableTextStyle kapanış etiketi bulunamadı.");
        string styleBlock = appXaml[styleStart..styleEnd];
        Assert(styleBlock.Contains("TargetType=\"TextBox\"", StringComparison.Ordinal)
            && styleBlock.Contains("Property=\"IsReadOnly\" Value=\"True\"", StringComparison.Ordinal)
            && styleBlock.Contains("Property=\"BorderThickness\" Value=\"0\"", StringComparison.Ordinal)
            && styleBlock.Contains("Property=\"IsTabStop\" Value=\"False\"", StringComparison.Ordinal)
            && styleBlock.Contains("Property=\"FocusVisualStyle\" Value=\"{x:Null}\"", StringComparison.Ordinal)
            && styleBlock.Contains("Property=\"SelectionBrush\"", StringComparison.Ordinal),
            "SelectableTextStyle gerekli salt-okunur, kenarlıksız ve odaksız özellikleri içermeliydi.");

        // 3. İlgili teknik görünümlerde SelectableTextStyle kullanımı + konsolların salt-okunur TextBox teyidi
        string mainWindowXaml = File.ReadAllText(Path.Combine(srcDir!, "MainWindow.xaml"));
        string backupsXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "BackupsView.xaml"));
        string maintenanceXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "MaintenanceView.xaml"));

        Assert(mainWindowXaml.Contains("Style=\"{StaticResource SelectableTextStyle}\"", StringComparison.Ordinal),
            "MainWindow.xaml Detay ve Kanıt modalları SelectableTextStyle kullanmalıydı.");
        Assert(backupsXaml.Contains("Style=\"{StaticResource SelectableTextStyle}\"", StringComparison.Ordinal),
            "BackupsView.xaml yedek yolu ve fark satırları SelectableTextStyle kullanmalıydı.");
        Assert(mainWindowXaml.Contains("x:Name=\"TxtLogConsole\"", StringComparison.Ordinal)
            && maintenanceXaml.Contains("x:Name=\"TxtHealthOutput\"", StringComparison.Ordinal),
            "İşlem Günlüğü ve Sistem Sağlığı konsol alanları mevcut olmalıydı.");
    }

    private static void Test66_RevertClearsDriftAndPreservesArchiveAndFailureGuard()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), "TrueTick_Test66_" + Guid.NewGuid().ToString("N"));
        string backupsDir = Path.Combine(tempDir, "Backups");
        string targetA = Path.Combine(tempDir, "targetA.json");
        string targetB = Path.Combine(tempDir, "targetB.json");
        try
        {
            Directory.CreateDirectory(backupsDir);
            File.WriteAllText(targetA, "{\"v\":1}");
            File.WriteAllText(targetB, "{\"v\":1}");

            var bm = new BackupManager(backupsDir);

            // T0 bundle: mouse_raw_precision (A) + game_mode_dvr (B)
            var t0Bundle = new OptimizationBackup
            {
                ModuleId = "recommended_bundle",
                ModuleTitle = "Önerilenler Paketi (2 modül)",
                CreatedAt = DateTime.Now.AddMinutes(-10),
                RequiresAdmin = false,
                JsonFileEntries = new List<JsonFileBackupEntry>
                {
                    new() { FilePath = targetA, Existed = true, OriginalContent = "{\"v\":0}", SourceModuleId = OptimizationEngine.ModMouseRawPrecision },
                    new() { FilePath = targetB, Existed = true, OriginalContent = "{\"v\":0}", SourceModuleId = OptimizationEngine.ModGameModeDvr }
                }
            };
            bm.SaveBackup(t0Bundle);

            // T1 standalone: mouse_raw_precision (A) ikinci yedek dosyası
            var t1Standalone = new OptimizationBackup
            {
                ModuleId = OptimizationEngine.ModMouseRawPrecision,
                ModuleTitle = "Fare Hassasiyeti",
                CreatedAt = DateTime.Now.AddMinutes(-5),
                RequiresAdmin = false,
                JsonFileEntries = new List<JsonFileBackupEntry>
                {
                    new() { FilePath = targetA, Existed = true, OriginalContent = "{\"v\":0}", SourceModuleId = OptimizationEngine.ModMouseRawPrecision }
                }
            };
            bm.SaveBackup(t1Standalone);

            var mockStatuses = new[]
            {
                new OptimizationModuleStatus(
                    Id: OptimizationEngine.ModMouseRawPrecision,
                    Title: "Fare",
                    Category: "Giriş",
                    ShortSummary: "Özet",
                    EngineeringNote: "Not",
                    State: ModuleState.Improvable,
                    StateLabel: StateLabels.Uygulanabilir,
                    RequiresAdmin: false,
                    DiffRows: Array.Empty<SettingDiffRow>(),
                    AffectedItems: Array.Empty<string>(),
                    AutoRecommended: true,
                    Tier: ModuleTier.Recommended,
                    HasBackup: true),
                new OptimizationModuleStatus(
                    Id: OptimizationEngine.ModGameModeDvr,
                    Title: "Oyun Modu",
                    Category: "Oyun",
                    ShortSummary: "Özet",
                    EngineeringNote: "Not",
                    State: ModuleState.Improvable,
                    StateLabel: StateLabels.Uygulanabilir,
                    RequiresAdmin: false,
                    DiffRows: Array.Empty<SettingDiffRow>(),
                    AffectedItems: Array.Empty<string>(),
                    AutoRecommended: true,
                    Tier: ModuleTier.Recommended,
                    HasBackup: true)
            };

            Assert(bm.HasBackupForModule(OptimizationEngine.ModMouseRawPrecision) && bm.HasBackupForModule(OptimizationEngine.ModGameModeDvr),
                "Başlangıçta her iki modül de aktif yedekli görünmeliydi.");
            Assert(OptimizationEngine.DetectDriftedModules(mockStatuses, bm.GetBackedUpModuleIds()).Count == 2,
                "Başlangıçta her iki modül de drift listesinde olmalıydı.");

            // Ek Koruma 1: Başarısız geri alma (farklı hesap / yetki engeli) yedek JSON'larını geçersizlememeli
            var failedRevert = bm.RestoreBackup(t1Standalone, isAdmin: false, isCrossAccountElevation: true);
            Assert(!failedRevert.Success, "Farklı hesap yükseltmesinde dosya yedeği geri alma başarısız olmalıydı.");
            Assert(bm.HasBackupForModule(OptimizationEngine.ModMouseRawPrecision),
                "Başarısız geri alma sonrası modül yedek kaydı geçersizlenmemeliydi.");

            // Tekil geri alma: mouse_raw_precision geri alınır -> hem T1 tekil hem T0 bundle içindeki A geçersizlenir, B aktif kalır
            var partialEntry = bm.FindLatestEntriesForModule(OptimizationEngine.ModMouseRawPrecision, out _);
            Assert(partialEntry is not null, "Aktif A yedeği bulunmalıydı.");
            var revertA = bm.RestoreBackup(partialEntry!, isAdmin: false);
            Assert(revertA.Success, $"A geri alma başarılı olmalıydı: {revertA.Message}");
            Assert(!bm.HasBackupForModule(OptimizationEngine.ModMouseRawPrecision),
                "Geri alınan modül (çoklu eski yedek dosyası olsa bile) artık aktif yedekli sayılmamalıydı.");
            Assert(bm.HasBackupForModule(OptimizationEngine.ModGameModeDvr),
                "Paket içi kısmi geri almada kardeş modül B aktif yedekli kalmalıydı.");
            Assert(bm.FindLatestEntriesForModule(OptimizationEngine.ModMouseRawPrecision, out _) is null,
                "Geri alınan modül FindLatestEntriesForModule tarafından aktif kayıt olarak dönmemeliydi.");

            var driftedAfterA = OptimizationEngine.DetectDriftedModules(mockStatuses, bm.GetBackedUpModuleIds());
            Assert(driftedAfterA.Count == 1 && driftedAfterA[0].Id == OptimizationEngine.ModGameModeDvr,
                "Geri alınan A sürüklenmiş sayılmamalı, yalnızca B drift kalmalıydı.");

            // Ek Koruma 2: Kısmen geri alınmış paketten A, BuildConsolidatedOldestBackup içine girmemeli; yalnızca B dahil olmalı
            var consolidatedPartial = bm.BuildConsolidatedOldestBackup();
            Assert(consolidatedPartial is not null
                && consolidatedPartial.JsonFileEntries.Count == 1
                && string.Equals(consolidatedPartial.JsonFileEntries[0].SourceModuleId, OptimizationEngine.ModGameModeDvr, StringComparison.OrdinalIgnoreCase),
                "BuildConsolidatedOldestBackup önceden geri alınmış A girdisini tekrar dahil etmemeliydi.");

            // ListBackups arşiv özetleri: T1 tamamen geri alındı, T0 kısmen geri alındı
            var summariesAfterA = bm.ListBackups();
            Assert(summariesAfterA.Count == 2, "Arşiv JSON dosyaları diskten silinmemeliydi.");
            Assert(summariesAfterA.Any(s => s.ModuleId == OptimizationEngine.ModMouseRawPrecision && s.IsRestored),
                "T1 tekil yedek özeti IsRestored=true olmalıydı.");
            Assert(summariesAfterA.Any(s => s.ModuleId == "recommended_bundle" && !s.IsRestored && s.IsPartiallyRestored),
                "T0 paket yedek özeti IsPartiallyRestored=true, IsRestored=false olmalıydı.");

            // RestoreAll: kalan B geri alınır -> tüm dosyalar IsRestored=true, drift=0, arşiv korunur
            var restoreAllRes = bm.RestoreAll(isAdmin: false);
            Assert(restoreAllRes.Success, $"RestoreAll başarılı olmalıydı: {restoreAllRes.Message}");
            Assert(bm.GetBackedUpModuleIds().Count == 0, "RestoreAll sonrası aktif yedekli modül kalmamalıydı.");
            Assert(OptimizationEngine.DetectDriftedModules(mockStatuses, bm.GetBackedUpModuleIds()).Count == 0,
                "RestoreAll sonrası sürüklenen modül kalmamalıydı.");
            Assert(bm.ListBackups().Count == 2 && bm.ListBackups().All(s => s.IsRestored),
                "RestoreAll sonrası arşiv dosyaları korunmalı ve tümü IsRestored=true olmalıydı.");

            // Ek Koruma 2 (ikinci çağrı): Tüm arşivler geri alındıysa RestoreAll tekrar uygulama yapmamalı
            Assert(bm.BuildConsolidatedOldestBackup() is null, "Tüm yedekler geri alındıktan sonra konsolide yedek null olmalıydı.");
            var secondRestoreAll = bm.RestoreAll(isAdmin: false);
            Assert(!secondRestoreAll.Success && secondRestoreAll.Message == Strings.BackupNoActiveToRestore,
                $"Aktif yedek yokken RestoreAll reddetmeliydi; gerçek={secondRestoreAll.Message}");

            // Yeniden uygulama: yeni SaveBackup ile modül tekrar aktif yedekli ve drift izlenebilir olur
            bm.SaveBackup(new OptimizationBackup
            {
                ModuleId = OptimizationEngine.ModMouseRawPrecision,
                ModuleTitle = "Fare Hassasiyeti",
                CreatedAt = DateTime.Now,
                JsonFileEntries = new List<JsonFileBackupEntry>
                {
                    new() { FilePath = targetA, Existed = true, OriginalContent = "{\"v\":0}", SourceModuleId = OptimizationEngine.ModMouseRawPrecision }
                }
            });
            Assert(bm.HasBackupForModule(OptimizationEngine.ModMouseRawPrecision),
                "Yeniden uygulanan modül yeni yedekle tekrar aktif yedekli olmalıydı.");

            // Eski sürüm alan-sız JSON geriye dönük uyumluluğu
            string legacyPath = Path.Combine(backupsDir, "backup_legacy_20250101_000000.json");
            File.WriteAllText(legacyPath, "{\"Id\":\"legacy\",\"ModuleId\":\"win_game_prio_net\",\"ModuleTitle\":\"Legacy\",\"CreatedAt\":\"2025-01-01T00:00:00\",\"RequiresAdmin\":true,\"RegistryEntries\":[]}");
            Assert(bm.HasBackupForModule(OptimizationEngine.ModWinGamePrioNet),
                "RestoredAt/RestoredModuleIds içermeyen eski JSON yedekleri aktif olarak okunmalıydı.");

            // Drift onarım mesajı TR/EN ad + ID detayı
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            string trOk = OptimizationEngine.FormatDriftRepairMessage(1, 2, new[] { "Fare Hassasiyeti (mouse_raw_precision)" }, new[] { "Oyun Modu (game_mode_dvr): Yetki" });
            Assert(trOk.Contains("Fare Hassasiyeti (mouse_raw_precision)", StringComparison.Ordinal)
                && trOk.Contains("Oyun Modu (game_mode_dvr)", StringComparison.Ordinal)
                && trOk.Contains("Başarısız:", StringComparison.Ordinal),
                $"TR drift onarım mesajı ad/ID ve başarısız detayını içermeliydi; gerçek={trOk}");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            string enOk = OptimizationEngine.FormatDriftRepairMessage(1, 1, new[] { "Raw Mouse Precision (mouse_raw_precision)" }, Array.Empty<string>());
            Assert(enOk.Contains("Raw Mouse Precision (mouse_raw_precision)", StringComparison.Ordinal)
                && enOk.Contains("1/1", StringComparison.Ordinal),
                $"EN drift onarım mesajı ad/ID bilgisini içermeliydi; gerçek={enOk}");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test67_Win11AiWidgetsHonestApplyOutcomeSummary()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        try
        {
            foreach (var lang in new[] { AppLanguage.Tr, AppLanguage.En })
            {
                LocalizationService.SetLanguage(lang, persist: false);

                // 1. AllowNewsAndInterests ACL ile atlandı + TaskbarDa ACL ile atlandı, yalnızca diğer 2 anahtar yazıldı
                var (partialMsg, partialProof) = Win11AiWidgetsBrakeModule.BuildApplyOutcomeSummary(
                    appliedParts: new[] { "DisableClickToDo=1", "DisableAIDataAnalysis=1" },
                    dshPolicyApplied: false,
                    dshSkippedByAcl: true,
                    taskbarSkippedByAcl: true,
                    taskbarSkippedByCrossAccount: false,
                    skippedOtherHklmKeys: Array.Empty<string>());

                Assert(!partialMsg.Contains("AllowNewsAndInterests=0", StringComparison.Ordinal)
                    && !partialProof.Contains("AllowNewsAndInterests=0", StringComparison.Ordinal),
                    $"[{lang}] AllowNewsAndInterests atlandığında mesaj/kanıt AllowNewsAndInterests=0 dememeliydi: {partialMsg} | {partialProof}");
                Assert(!partialProof.Contains("HKLM politikası etkin", StringComparison.Ordinal)
                    && !partialProof.Contains("HKLM policy active", StringComparison.Ordinal),
                    $"[{lang}] Dsh politikası yazılmamışken HKLM politikası etkin denmemeliydi: {partialProof}");
                Assert(partialMsg.Contains("DisableClickToDo=1", StringComparison.Ordinal)
                    && partialMsg.Contains("AllowNewsAndInterests (ACL)", StringComparison.Ordinal)
                    && partialMsg.Contains("TaskbarDa (ACL/UCPD)", StringComparison.Ordinal),
                    $"[{lang}] Kısmi mesaj yalnızca yazılanları ve atlananları dürüstçe listelemeliydi: {partialMsg}");

                // 2. AllowNewsAndInterests başarıyla yazıldı + yalnızca TaskbarDa ACL ile atlandı
                var (dshOkMsg, dshOkProof) = Win11AiWidgetsBrakeModule.BuildApplyOutcomeSummary(
                    appliedParts: new[] { "DisableClickToDo=1", "DisableAIDataAnalysis=1", "AllowNewsAndInterests=0" },
                    dshPolicyApplied: true,
                    dshSkippedByAcl: false,
                    taskbarSkippedByAcl: true,
                    taskbarSkippedByCrossAccount: false,
                    skippedOtherHklmKeys: Array.Empty<string>());

                Assert(dshOkMsg.Contains("AllowNewsAndInterests=0", StringComparison.Ordinal)
                    && dshOkProof.Contains("TaskbarDa", StringComparison.Ordinal),
                    $"[{lang}] Dsh politikası gerçekten yazıldığında dürüst makine politikası mesajı korunmalıydı: {dshOkMsg}");

                // 3. Hiç atlanan yok
                var (fullMsg, fullProof) = Win11AiWidgetsBrakeModule.BuildApplyOutcomeSummary(
                    appliedParts: new[] { "DisableClickToDo=1", "AllowNewsAndInterests=0", "TaskbarDa=0" },
                    dshPolicyApplied: true,
                    dshSkippedByAcl: false,
                    taskbarSkippedByAcl: false,
                    taskbarSkippedByCrossAccount: false,
                    skippedOtherHklmKeys: Array.Empty<string>());

                Assert(!string.IsNullOrWhiteSpace(fullMsg) && fullProof.StartsWith("Win11 AI & Widgets:", StringComparison.Ordinal),
                    $"[{lang}] Tam başarı mesajı ve kanıtı üretilmeliydi.");
            }
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
        }
    }

    private static void Test68_StartupAuditTimeoutWarningAndLogWording()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        try
        {
            Assert(StartupAuditorService.ScheduledTasksTimeoutMs >= 10_000,
                $"schtasks zaman aşımı en az 10000 ms olmalıydı; gerçek={StartupAuditorService.ScheduledTasksTimeoutMs}");

            var okSnap = new StartupAuditSnapshot(DateTime.Now, Array.Empty<StartupEntry>(), Array.Empty<ReadOnlyScheduledTaskItem>());
            Assert(!okSnap.HasScheduledTasksWarning && okSnap.GetLocalizedScheduledTasksWarning() is null,
                "Normal taramada zamanlanmış görev uyarısı olmamalıydı.");

            var timeoutSnap = new StartupAuditSnapshot(
                DateTime.Now,
                Array.Empty<StartupEntry>(),
                Array.Empty<ReadOnlyScheduledTaskItem>(),
                ScheduledTasksReadStatus.TimedOut,
                $"timeout {StartupAuditorService.ScheduledTasksTimeoutMs} ms");

            var failedSnap = new StartupAuditSnapshot(
                DateTime.Now,
                Array.Empty<StartupEntry>(),
                Array.Empty<ReadOnlyScheduledTaskItem>(),
                ScheduledTasksReadStatus.Failed,
                "exit=1");

            Assert(timeoutSnap.HasScheduledTasksWarning && failedSnap.HasScheduledTasksWarning,
                "Zaman aşımı ve okuma hatası uyarı bayrağını set etmeliydi.");

            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            string? trTimeout = timeoutSnap.GetLocalizedScheduledTasksWarning();
            string? trFail = failedSnap.GetLocalizedScheduledTasksWarning();
            Assert(trTimeout is not null && trTimeout.Contains("10000 ms", StringComparison.Ordinal),
                $"TR zaman aşımı uyarısı süreyi içermeliydi; gerçek={trTimeout}");
            Assert(trFail is not null && trFail.Contains("exit=1", StringComparison.Ordinal),
                $"TR okuma hatası uyarısı detayı içermeliydi; gerçek={trFail}");
            string trLog = Strings.LogStartupScannedFormat(120, 5, 2, 3);
            Assert(trLog.Contains("5 başlangıç girdisi (2 etkin)", StringComparison.Ordinal)
                && trLog.Contains("3 salt-okunur zamanlanmış görev", StringComparison.Ordinal),
                $"TR başlangıç log ifadesi etkin sayısı ve salt-okunur kapsamını netleştirmeliydi; gerçek={trLog}");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            string? enTimeout = timeoutSnap.GetLocalizedScheduledTasksWarning();
            string? enFail = failedSnap.GetLocalizedScheduledTasksWarning();
            Assert(enTimeout is not null && enTimeout.Contains("10000 ms", StringComparison.Ordinal),
                $"EN zaman aşımı uyarısı süreyi içermeliydi; gerçek={enTimeout}");
            Assert(enFail is not null && enFail.Contains("exit=1", StringComparison.Ordinal),
                $"EN okuma hatası uyarısı detayı içermeliydi; gerçek={enFail}");
            string enLog = Strings.LogStartupScannedFormat(120, 5, 2, 3);
            Assert(enLog.Contains("5 startup entries (2 enabled)", StringComparison.Ordinal)
                && enLog.Contains("3 read-only scheduled tasks", StringComparison.Ordinal),
                $"EN başlangıç log ifadesi enabled sayısı ve read-only kapsamını netleştirmeliydi; gerçek={enLog}");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
        }
    }

    private static void Test69_DiagnosticReportNoDuplicateMaintenanceCategory()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        try
        {
            Assert(OptimizationEngine.FormatReportCategoryCell("Bakım", ModuleTier.Maintenance, isEnglish: false) == "Bakım",
                "TR bakım kategorisi Bakım (Bakım) tekrarını yapmamalıydı.");
            Assert(OptimizationEngine.FormatReportCategoryCell("Maintenance", ModuleTier.Maintenance, isEnglish: true) == "Maintenance",
                "EN bakım kategorisi Maintenance (Maint) tekrarını yapmamalıydı.");
            Assert(OptimizationEngine.FormatReportCategoryCell("Giriş", ModuleTier.Recommended, isEnglish: false) == "Giriş (Önerilen)",
                "TR önerilen katman etiketi korunmalıydı.");
            Assert(OptimizationEngine.FormatReportCategoryCell("Input", ModuleTier.Recommended, isEnglish: true) == "Input (Rec)",
                "EN önerilen katman etiketi korunmalıydı.");
            Assert(OptimizationEngine.FormatReportCategoryCell("Sistem", ModuleTier.Optional, isEnglish: false) == "Sistem (İsteğe Bağlı)",
                "TR isteğe bağlı katman etiketi korunmalıydı.");
            Assert(OptimizationEngine.FormatReportCategoryCell("System", ModuleTier.Optional, isEnglish: true) == "System (Opt)",
                "EN isteğe bağlı katman etiketi korunmalıydı.");

            string tempDir = Path.Combine(Path.GetTempPath(), "TrueTick_Test69_" + Guid.NewGuid().ToString("N"));
            try
            {
                var engine = new OptimizationEngine(new BackupManager(Path.Combine(tempDir, "Backups")));
                var hw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1);
                var modsTr = new[]
                {
                    new OptimizationModuleStatus(OptimizationEngine.ModSafeTempCleanup, "Geçici Dosya Temizliği", "Bakım", "Özet", "Not", ModuleState.Improvable, StateLabels.Uygulanabilir, false, Array.Empty<SettingDiffRow>(), Array.Empty<string>(), AutoRecommended: false, Tier: ModuleTier.Maintenance),
                    new OptimizationModuleStatus(OptimizationEngine.ModMouseRawPrecision, "Fare Hassasiyeti", "Giriş", "Özet", "Not", ModuleState.Optimal, StateLabels.Aktif, false, Array.Empty<SettingDiffRow>(), Array.Empty<string>(), AutoRecommended: true, Tier: ModuleTier.Recommended)
                };

                LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
                string mdTr = engine.BuildDiagnosticMarkdownReport(hw, modsTr);
                Assert(!mdTr.Contains("Bakım (Bakım)", StringComparison.Ordinal)
                    && mdTr.Contains("| Bakım |", StringComparison.Ordinal)
                    && mdTr.Contains("| Giriş (Önerilen) |", StringComparison.Ordinal),
                    "TR teşhis raporunda Bakım (Bakım) tekrarı olmamalıydı.");

                var modsEn = new[]
                {
                    new OptimizationModuleStatus(OptimizationEngine.ModSafeTempCleanup, "Safe Temp Cleanup", "Maintenance", "Summary", "Note", ModuleState.Improvable, "Improvable", false, Array.Empty<SettingDiffRow>(), Array.Empty<string>(), AutoRecommended: false, Tier: ModuleTier.Maintenance),
                    new OptimizationModuleStatus(OptimizationEngine.ModMouseRawPrecision, "Raw Mouse Precision", "Input", "Summary", "Note", ModuleState.Optimal, "Active", false, Array.Empty<SettingDiffRow>(), Array.Empty<string>(), AutoRecommended: true, Tier: ModuleTier.Recommended)
                };

                LocalizationService.SetLanguage(AppLanguage.En, persist: false);
                string mdEn = engine.BuildDiagnosticMarkdownReport(hw, modsEn);
                Assert(!mdEn.Contains("Maintenance (Maint)", StringComparison.Ordinal)
                    && mdEn.Contains("| Maintenance |", StringComparison.Ordinal)
                    && mdEn.Contains("| Input (Rec) |", StringComparison.Ordinal),
                    "EN teşhis raporunda Maintenance (Maint) tekrarı olmamalıydı.");
            }
            finally
            {
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
            }
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
        }
    }

    private static void Test70_SessionNetChangeAndCloseImpactSummary()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), "TrueTick_Test70_" + Guid.NewGuid().ToString("N"));
        try
        {
            var bm = new BackupManager(Path.Combine(tempDir, "Backups"));
            var session = new AppSession(bm, new OptimizationEngine(bm));
            var hw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1);

            static OptimizationModuleStatus MakeMod(
                string id,
                string title,
                ModuleState state,
                string curVal,
                string targetVal,
                string? tradeoffNote) =>
                new(
                    Id: id,
                    Title: title,
                    Category: "Sistem",
                    ShortSummary: "Özet",
                    EngineeringNote: "Detay",
                    State: state,
                    StateLabel: state == ModuleState.Optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
                    RequiresAdmin: true,
                    DiffRows: new[] { new SettingDiffRow("Val", curVal, targetVal, @"HKLM\Test") },
                    AffectedItems: Array.Empty<string>(),
                    AutoRecommended: false,
                    Tier: ModuleTier.Optional,
                    TradeoffNote: tradeoffNote,
                    HasBackup: false);

            var baseline = new[]
            {
                MakeMod(OptimizationEngine.ModOsServicesFastStartup, "Hızlı Başlatma Kapat", ModuleState.Improvable, "1", "0", "Ödünleşim: Soğuk açılış birkaç saniye uzayabilir."),
                MakeMod(OptimizationEngine.ModWin11AiWidgetsBrake, "AI & Widgets Freni", ModuleState.Improvable, "1", "0", "Ödünleşim: Görev çubuğu Widgets paneli kapanır."),
                MakeMod(OptimizationEngine.ModGlobalTimerRes, "Zamanlayıcı Kararlılığı", ModuleState.Improvable, "0", "1", "Ödünleşim: Boşta güç tüketimi hafifçe artabilir.")
            };

            session.UpdateSnapshot(hw, baseline, recomputeSortOrder: true);
            Assert(session.NetChangedModuleIds.Count == 0 && !session.PendingReboot && session.BuildPostActionToolTip() is null,
                "İlk taramada net değişim ve araç ipucu boş olmalıydı.");

            // 1. Üç modül uygulanır (2 reboot + 1 anlık)
            var allApplied = new[]
            {
                MakeMod(OptimizationEngine.ModOsServicesFastStartup, "Hızlı Başlatma Kapat", ModuleState.Optimal, "0", "0", "Ödünleşim: Soğuk açılış birkaç saniye uzayabilir."),
                MakeMod(OptimizationEngine.ModWin11AiWidgetsBrake, "AI & Widgets Freni", ModuleState.Optimal, "0", "0", "Ödünleşim: Görev çubuğu Widgets paneli kapanır."),
                MakeMod(OptimizationEngine.ModGlobalTimerRes, "Zamanlayıcı Kararlılığı", ModuleState.Optimal, "1", "1", "Ödünleşim: Boşta güç tüketimi hafifçe artabilir.")
            };
            session.UpdateSnapshot(hw, allApplied, recomputeSortOrder: false);
            Assert(session.NetChangedModuleIds.Count == 3 && session.PendingRebootModuleIds.Count == 2 && session.PendingReboot,
                "Üç modül uygulandığında net değişim=3, reboot=2 olmalıydı.");

            // 2. Ek Koruma 3: AI & Widgets geri alınır -> NetChangedModuleIds'den düşer ve kapanış etki özetinde YER ALMAZ
            var widgetsReverted = new[]
            {
                allApplied[0],
                baseline[1],
                allApplied[2]
            };
            session.UpdateSnapshot(hw, widgetsReverted, recomputeSortOrder: false);
            Assert(session.NetChangedModuleIds.Count == 2
                && !session.NetChangedModuleIds.Contains(OptimizationEngine.ModWin11AiWidgetsBrake)
                && session.PendingRebootModuleIds.Count == 2,
                "Geri alınan anlık modül NetChangedModuleIds listesinden düşmeliydi.");

            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            string closeTr = session.BuildPendingRebootCloseBody();
            Assert(closeTr.Contains(Strings.PendingRebootCloseModulesHeader, StringComparison.Ordinal)
                && closeTr.Contains(Strings.PendingRebootCloseImpactHeader, StringComparison.Ordinal)
                && closeTr.Contains("Soğuk açılış birkaç saniye uzayabilir.", StringComparison.Ordinal)
                && closeTr.Contains("Boşta güç tüketimi hafifçe artabilir.", StringComparison.Ordinal)
                && !closeTr.Contains("Görev çubuğu Widgets paneli kapanır.", StringComparison.Ordinal),
                $"TR kapanış diyaloğu yalnızca geri alınmamış modüllerin etki özetini içermeliydi; gerçek:\n{closeTr}");

            string? tipTr = session.BuildPostActionToolTip();
            Assert(!string.IsNullOrWhiteSpace(tipTr) && tipTr.Contains(Strings.PendingRebootCloseModulesHeader, StringComparison.Ordinal),
                $"PostActionBar araç ipucu bekleyen reboot modüllerini içermeliydi; gerçek={tipTr}");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            string closeEn = session.BuildPendingRebootCloseBody();
            Assert(closeEn.Contains(Strings.PendingRebootCloseModulesHeader, StringComparison.Ordinal)
                && closeEn.Contains(Strings.PendingRebootCloseImpactHeader, StringComparison.Ordinal)
                && !closeEn.Contains("Widgets paneli", StringComparison.Ordinal),
                $"EN kapanış diyaloğu EN başlıkları içermeliydi; gerçek:\n{closeEn}");

            // 3. Tümü başlangıca dönünce NetChangedModuleIds=0, PendingReboot=false, ToolTip=null
            session.UpdateSnapshot(hw, baseline, recomputeSortOrder: false);
            Assert(session.NetChangedModuleIds.Count == 0 && !session.PendingReboot && session.BuildPostActionToolTip() is null,
                "Tüm modüller başlangıca dönünce net değişim, reboot ve araç ipucu sıfırlanmalıydı.");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test71_DllSearchPathsAndSystemDirectoryToolPaths()
    {
        var attr = (System.Runtime.InteropServices.DefaultDllImportSearchPathsAttribute?)
            Attribute.GetCustomAttribute(
                typeof(TrueTick.MainWindow).Assembly,
                typeof(System.Runtime.InteropServices.DefaultDllImportSearchPathsAttribute));

        Assert(attr is not null && attr.Paths == System.Runtime.InteropServices.DllImportSearchPath.System32,
            $"TrueTick assembly üzerinde [DefaultDllImportSearchPaths(DllImportSearchPath.System32)] bulunmalıydı; gerçek={attr?.Paths}");

        string expectedDism = Path.Combine(Environment.SystemDirectory, "dism.exe");
        string expectedSfc = Path.Combine(Environment.SystemDirectory, "sfc.exe");
        string expectedShutdown = Path.Combine(Environment.SystemDirectory, "shutdown.exe");

        Assert(string.Equals(SystemHealthService.ResolveSystemToolPath("dism.exe"), expectedDism, StringComparison.OrdinalIgnoreCase),
            $"dism.exe tam SystemDirectory yoluna çözümlenmeliydi; gerçek={SystemHealthService.ResolveSystemToolPath("dism.exe")}");
        Assert(string.Equals(SystemHealthService.ResolveSystemToolPath("sfc.exe"), expectedSfc, StringComparison.OrdinalIgnoreCase),
            $"sfc.exe tam SystemDirectory yoluna çözümlenmeliydi; gerçek={SystemHealthService.ResolveSystemToolPath("sfc.exe")}");

        var (safeExe, _) = TrueTick.MainWindow.BuildSafeRestartCommand(5);
        var (abortExe, _) = TrueTick.MainWindow.BuildAbortRestartCommand();
        Assert(string.Equals(safeExe, expectedShutdown, StringComparison.OrdinalIgnoreCase)
            && string.Equals(abortExe, expectedShutdown, StringComparison.OrdinalIgnoreCase),
            $"shutdown.exe çağrıları SystemDirectory tam yolunu kullanmalıydı; safe={safeExe}, abort={abortExe}");
    }

    private static void Test72_NativeAudioHelperGuidAndSubKeyAllowlist()
    {
        const string validGuid = "{12345678-1234-1234-1234-123456789abc}";
        Assert(NativeAudioHelper.IsValidEndpointGuid(validGuid), "Geçerli süslü parantezli GUID kabul edilmeliydi.");
        Assert(!NativeAudioHelper.IsValidEndpointGuid("12345678-1234-1234-1234-123456789abc"), "Süslü parantezsiz GUID reddedilmeliydi.");
        Assert(!NativeAudioHelper.IsValidEndpointGuid(@"..\{12345678-1234-1234-1234-123456789abc}"), "Traversal içeren GUID reddedilmeliydi.");
        Assert(!NativeAudioHelper.IsValidEndpointGuid(null), "Null GUID reddedilmeliydi.");

        string renderBase = $@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\{validGuid}";
        Assert(NativeAudioHelper.IsAllowedAudioEndpointSubKey(renderBase), "Geçerli Render/{GUID} yolu kabul edilmeliydi.");
        Assert(NativeAudioHelper.IsAllowedAudioEndpointSubKey(renderBase + @"\Properties"), "Properties alt yolu kabul edilmeliydi.");
        Assert(NativeAudioHelper.IsAllowedAudioEndpointSubKey(renderBase + @"\FxProperties"), "FxProperties alt yolu kabul edilmeliydi.");

        Assert(!NativeAudioHelper.IsAllowedAudioEndpointSubKey(renderBase + @"\..\Run"), "Traversal (..\\) içeren alt anahtar reddedilmeliydi.");
        Assert(!NativeAudioHelper.IsAllowedAudioEndpointSubKey(renderBase + @"\FxProperties\Nested"), "Beklenmeyen derin alt anahtar reddedilmeliydi.");
        Assert(!NativeAudioHelper.IsAllowedAudioEndpointSubKey(renderBase + @"\Other"), "İzin dışı alt anahtar reddedilmeliydi.");
        Assert(!NativeAudioHelper.IsAllowedAudioEndpointSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run"), "Ses dışı HKLM anahtarı reddedilmeliydi.");

        bool threwSet = false;
        try { NativeAudioHelper.SetDwordWithBackupRestore(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "Test", 1u); }
        catch (ArgumentException) { threwSet = true; }
        Assert(threwSet, "SetDwordWithBackupRestore izin dışı alt anahtarda ArgumentException fırlatmalıydı.");

        bool threwDelete = false;
        try { NativeAudioHelper.DeleteValueWithBackupRestore(renderBase + @"\..\Run", "Test"); }
        catch (ArgumentException) { threwDelete = true; }
        Assert(threwDelete, "DeleteValueWithBackupRestore traversal yolunda ArgumentException fırlatmalıydı.");
    }

    private static void Test73_SafeTempCleanupNvidiaProtectionAndReparsePointGuard()
    {
        string[] protectedPaths =
        {
            @"C:\Users\test\AppData\Local\Temp\Highlights\clip.mp4",
            @"C:\Users\test\AppData\Local\Temp\NVIDIA\capture.tmp",
            @"C:\Users\test\AppData\Local\Temp\NVIDIA Corporation\nv.dat",
            @"C:\Users\test\AppData\Local\Temp\NvCamera\frame.raw",
            @"C:\Users\test\AppData\Local\Temp\NvContainer\session.tmp",
            @"C:\Users\test\AppData\Local\Temp\NvApp\overlay.tmp",
            @"C:\Users\test\AppData\Local\Temp\ShadowPlay\replay.mp4",
            @"C:\Users\test\AppData\Local\Temp\NvContainer_1234\lock.tmp",
            @"C:\Users\test\AppData\Local\Temp\NvAppCache\buf.dat",
            @"C:\Users\test\AppData\Local\Temp\NVIDIA_InstantReplay\seg.mp4"
        };

        foreach (string p in protectedPaths)
        {
            Assert(!SafeTempCleanupModule.IsSafeToCleanPath(p, @"C:\Program Files\TrueTick\"),
                $"NVIDIA/Highlights geçici yolu korunmalıydı: {p}");
        }

        Assert(SafeTempCleanupModule.IsSafeToCleanPath(@"C:\Users\test\AppData\Local\Temp\old_log_123.tmp", @"C:\Program Files\TrueTick\"),
            "Normal geçici dosya temizlenebilir kalmalıydı.");

        var enumOpts = SafeTempCleanupModule.CreateSafeEnumerationOptions();
        Assert(enumOpts.RecurseSubdirectories && enumOpts.IgnoreInaccessible
            && (enumOpts.AttributesToSkip & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint,
            "SafeTempCleanup EnumerationOptions RecurseSubdirectories, IgnoreInaccessible ve ReparsePoint atlama içermeliydi.");
        Assert(SafeTempCleanupModule.IsReparsePointAttributes(FileAttributes.Directory | FileAttributes.ReparsePoint)
            && !SafeTempCleanupModule.IsReparsePointAttributes(FileAttributes.Directory),
            "IsReparsePointAttributes yalnızca ReparsePoint bayrağını yakalamalıydı.");

        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTick_Test73_{Guid.NewGuid():N}");
        string targetDir = Path.Combine(tempRoot, "real_target");
        string normalFile = Path.Combine(targetDir, "sample.txt");
        string junctionDir = Path.Combine(tempRoot, "junction_link");
        try
        {
            Directory.CreateDirectory(targetDir);
            File.WriteAllText(normalFile, "ok");

            Assert(!SafeTempCleanupModule.IsReparsePointPath(targetDir), "Normal dizin ReparsePoint sayılmamalıydı.");
            Assert(!SafeTempCleanupModule.IsReparsePointPath(normalFile), "Normal dosya ReparsePoint sayılmamalıydı.");
            Assert(SafeTempCleanupModule.IsReparsePointPath(Path.Combine(tempRoot, "missing_path")),
                "Okunamayan/olmayan yol fail-closed olarak atlanmalıydı.");

            // NTFS junction desteklenen ortamlarda gerçek junction üzerinden de doğrula
            try
            {
                using var proc = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                    $"/c mklink /J \"{junctionDir}\" \"{targetDir}\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                });
                proc?.WaitForExit(3000);
                if (Directory.Exists(junctionDir))
                    Assert(SafeTempCleanupModule.IsReparsePointPath(junctionDir), "NTFS junction ReparsePoint olarak engellenmeliydi.");
            }
            catch
            {
                // Kısıtlı sandbox ortamında mklink izni yoksa üstteki EnumerationOptions + öznitelik doğrulaması yeterlidir
            }
        }
        finally
        {
            try { if (Directory.Exists(junctionDir)) Directory.Delete(junctionDir, recursive: false); } catch { }
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    private static void Test74_SystemHealthRepairHumanSummaryStallAndImmediateRestorePoint()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test74_{Guid.NewGuid():N}");
        try
        {
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            string sfc1Tr = SystemHealthService.FormatRepairSummary(0, 1);
            Assert(sfc1Tr.Contains("DISM=0", StringComparison.Ordinal) && sfc1Tr.Contains("SFC=1", StringComparison.Ordinal)
                && sfc1Tr.Contains("yeniden başlat", StringComparison.OrdinalIgnoreCase),
                $"DISM=0 / SFC=1 TR özeti insan dilinde yeniden başlatma yönlendirmesi vermeliydi; gerçek={sfc1Tr}");

            string rebootTr = SystemHealthService.FormatRepairSummary(0, 3010);
            Assert(rebootTr.Contains("3010", StringComparison.Ordinal) && rebootTr.Contains("yeniden başlat", StringComparison.OrdinalIgnoreCase),
                $"3010 TR özeti yeniden başlatma gerektiğini belirtmeliydi; gerçek={rebootTr}");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            string sfc1En = SystemHealthService.FormatRepairSummary(0, 1);
            Assert(sfc1En.Contains("DISM=0", StringComparison.Ordinal) && sfc1En.Contains("SFC=1", StringComparison.Ordinal)
                && sfc1En.Contains("reboot", StringComparison.OrdinalIgnoreCase),
                $"DISM=0 / SFC=1 EN özeti reboot yönlendirmesi vermeliydi; gerçek={sfc1En}");

            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            Assert(!SystemHealthService.IsRepairStalled(TimeSpan.FromSeconds(179)), "179 sn stall sayılmamalıydı.");
            Assert(SystemHealthService.IsRepairStalled(TimeSpan.FromSeconds(180)), "180 sn stall sayılmalıydı.");

            var p62 = new SystemHealthProgress(SystemHealthOperationMode.Repair, "", 38, false, TimeSpan.FromMinutes(4), null, ActiveStep: 1, StepPercent: 62);
            Assert(p62.GetLocalizedStepLabel().Contains(Strings.HealthRepairDism62NormalNotice, StringComparison.Ordinal),
                $"DISM %62 ilerleme etiketi normal bekleme notunu içermeliydi; gerçek={p62.GetLocalizedStepLabel()}");

            var pStall = new SystemHealthProgress(SystemHealthOperationMode.Repair, "", 38, false, TimeSpan.FromMinutes(7), null, ActiveStep: 1, IsStalled: true, StepPercent: 62);
            Assert(pStall.GetLocalizedStepLabel().Contains(Strings.HealthRepairStallNotice, StringComparison.Ordinal),
                $"Stall durumunda sakinleştirici stall uyarısı görünmeliydi; gerçek={pStall.GetLocalizedStepLabel()}");

            Assert(!Strings.RestorePointProtectionOffNoJson.Contains("JSON", StringComparison.OrdinalIgnoreCase)
                && BackupManager.IsRestorePointFailureNote(Strings.RestorePointProtectionOffNoJson),
                "DISM/SFC geri yükleme noktası hatası JSON yedeğinden bahsetmemeli ve failure olarak işaretlenmeliydi.");

            // Onarım akışında RestorePointNote DISM bitmeden progress üzerinden anında gelmeli
            var bm = new BackupManager(tempDir);
            bool sawRestorePointBeforeDism = false;
            bool dismInvoked = false;
            var runner = new MockSystemHealthRunner
            {
                Handler = (exe, args, onPct, ct) =>
                {
                    if (args.Contains("/RestoreHealth", StringComparison.OrdinalIgnoreCase))
                        dismInvoked = true;
                    onPct?.Invoke(100);
                    int code = args.Equals("/scannow", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                    return Task.FromResult(new SystemHealthCommandResult(code, string.Empty, false));
                }
            };
            var svc = new SystemHealthService(runner);
            var repairRes = svc.RunRepairAsync(
                isAdmin: true,
                corruptionConfirmed: true,
                backupManager: bm,
                onProgress: p =>
                {
                    if (!dismInvoked && !string.IsNullOrWhiteSpace(p.RestorePointNote) && p.RestorePointFailed)
                        sawRestorePointBeforeDism = true;
                },
                restorePointOverride: (_, _) => Strings.RestorePointProtectionOffNoJson).GetAwaiter().GetResult();

            Assert(sawRestorePointBeforeDism, "RestorePointNote ve RestorePointFailed DISM başlamadan anında bildirilmeliydi.");
            Assert(repairRes.RestorePointFailed && repairRes.GetLocalizedSummary().Contains("SFC=1", StringComparison.Ordinal),
                $"Onarım sonucu RestorePointFailed=true ve insan dili SFC=1 özetini taşımalıydı; gerçek={repairRes.GetLocalizedSummary()}");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test75_BackupManagerJsonDeleteFailureAndServiceRestoreNotice()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test75_{Guid.NewGuid():N}");
        string lockedFile = Path.Combine(tempDir, "locked_config.json");
        try
        {
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);

            // 1. JsonFileEntries silme hatası -> Success=false ve yedek IsRestored=false kalmalı
            var jsonBackup = new OptimizationBackup
            {
                ModuleId = "test_json_locked",
                ModuleTitle = "Kilitli Dosya Testi",
                RequiresAdmin = false,
                JsonFileEntries = new List<JsonFileBackupEntry>
                {
                    new() { FilePath = lockedFile, Existed = false, OriginalContent = null }
                }
            };
            string savedPath = bm.SaveBackup(jsonBackup);

            using (var lockStream = new FileStream(lockedFile, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                var restoreRes = bm.RestoreBackupFile(savedPath, isAdmin: false);
                Assert(!restoreRes.Success,
                    $"Silinemeyen JsonFileEntries durumunda RestoreBackupFile Success=false dönmeliydi; gerçek={restoreRes.Message}");
                var summaries = bm.ListBackups();
                Assert(summaries.Count == 1 && !summaries[0].IsRestored,
                    "Başarısız dosya silme sonrası yedek IsRestored=true işaretlenmemeliydi.");
            }

            // 2. Servis geri alımı başarılı -> otomatik yeniden başlatılmadığı açıkça bildirilmeli
            var svcBackup = new OptimizationBackup
            {
                ModuleId = "test_svc_restore",
                ModuleTitle = "Servis Geri Alım Testi",
                RequiresAdmin = true,
                ServiceEntries = new List<ServiceStartTypeBackupEntry>
                {
                    new() { ServiceName = "MockSvc", Existed = true, OriginalStartType = 3 }
                }
            };
            bm.SaveBackup(svcBackup);

            var svcOkRes = bm.RestoreBackupForTest(
                svcBackup,
                isAdmin: true,
                isCrossAccountElevation: false,
                serviceExistsOverride: _ => true,
                setServiceStartTypeOverride: (_, _) => (true, string.Empty));

            Assert(svcOkRes.Success && svcOkRes.Message.Contains(Strings.BackupServicesNotAutoRestartedNotice, StringComparison.Ordinal),
                $"Servis geri alımı başarılı olunca otomatik yeniden başlatılmadığı bildirilmeliydi; gerçek={svcOkRes.Message}");

            // 3. Servis geri alımı başarısız -> Success=false dönmeli
            var svcFailRes = bm.RestoreBackupForTest(
                svcBackup,
                isAdmin: true,
                isCrossAccountElevation: false,
                serviceExistsOverride: _ => true,
                setServiceStartTypeOverride: (_, _) => (false, "Access denied"));

            Assert(!svcFailRes.Success,
                $"Servis başlangıç türü geri yüklenemediğinde Success=false dönmeliydi; gerçek={svcFailRes.Message}");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test76_DualCcdX3dCoreParkingGuardAndLaptopSummary()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test76_{Guid.NewGuid():N}");
        try
        {
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            Assert(HardwareProbe.IsDualCcdRyzenX3D("AMD Ryzen 9 7950X3D 16-Core Processor"), "7950X3D Dual-CCD X3D olmalıydı.");
            Assert(HardwareProbe.IsDualCcdRyzenX3D("AMD Ryzen 9 9950X3D"), "9950X3D Dual-CCD X3D olmalıydı.");
            Assert(!HardwareProbe.IsDualCcdRyzenX3D("AMD Ryzen 7 9800X3D"), "9800X3D tek CCD X3D olduğu için hariç tutulmamalıydı.");
            Assert(GameModeDvrModule.IsDualCcdRyzenX3D("AMD Ryzen 9 7900X3D") == HardwareProbe.IsDualCcdRyzenX3D("AMD Ryzen 9 7900X3D"),
                "GameModeDvrModule ortak HardwareProbe.IsDualCcdRyzenX3D yardımcısını kullanmalıydı.");

            var mod = new DesktopCoreParkingOffModule();
            var x3dHw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1) with
            {
                CpuName = "AMD Ryzen 9 7950X3D 16-Core Processor",
                IsLaptop = false
            };
            var x3dStatus = mod.Inspect(x3dHw);
            Assert(x3dStatus.State == ModuleState.NotApplicable && x3dStatus.StateLabel == StateLabels.Gerekmez,
                $"Dual-CCD X3D üzerinde desktop_core_parking_off NotApplicable olmalıydı; gerçek={x3dStatus.State}");

            var bm = new BackupManager(tempDir);
            var applyRes = mod.Apply(x3dHw, bm, isAdmin: true);
            Assert(!applyRes.Success && applyRes.Message.Contains("X3D", StringComparison.OrdinalIgnoreCase),
                $"Dual-CCD X3D Apply engellenmeliydi; gerçek={applyRes.Message}");

            var advisorDec = AdvisorEngine.ClassifyModule(x3dStatus, x3dHw);
            Assert(advisorDec.NotNeededReason == Strings.NotNeededDualCcdX3D,
                $"AdvisorEngine Dual-CCD X3D için NotNeededDualCcdX3D dönmeliydi; gerçek={advisorDec.NotNeededReason}");

            // Laptopta kart Optional kalır, ShortSummary laptopa özel dallanır (TR + EN)
            var laptopHw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1) with
            {
                IsLaptop = true,
                DeviceTypeLabel = "Laptop (Prizde)",
                ActivePowerSchemeGuid = ""
            };
            var laptopStatusTr = mod.Inspect(laptopHw);
            Assert(laptopStatusTr.State != ModuleState.NotApplicable, "Laptopta desktop_core_parking_off Optional olarak erişilebilir kalmalıydı.");
            Assert(laptopStatusTr.ShortSummary.Contains("Dizüstü", StringComparison.OrdinalIgnoreCase)
                && !laptopStatusTr.ShortSummary.Contains("Masaüstü", StringComparison.OrdinalIgnoreCase),
                $"Laptop TR ShortSummary dizüstü bağlamına dallanmalıydı; gerçek={laptopStatusTr.ShortSummary}");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            var laptopStatusEn = ModuleLocalization.LocalizeModuleStatus(laptopStatusTr);
            Assert(laptopStatusEn.ShortSummary.Contains("laptop", StringComparison.OrdinalIgnoreCase),
                $"Laptop EN ShortSummary laptop uyarısı içermeliydi; gerçek={laptopStatusEn.ShortSummary}");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test77_Win10CompatibilityLabelsAndHomogeneousPowerOverlay()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test77_{Guid.NewGuid():N}");
        try
        {
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);

            var osWin10 = new OsUptimeSnapshot("Windows 10 Home 22H2 (Build 19045)", TimeSpan.FromHours(3), "3 sa 0 dk", BuildNumber: 19045);
            var osWin11 = new OsUptimeSnapshot("Windows 11 Pro 26H2 (Build 26300)", TimeSpan.FromHours(3), "3 sa 0 dk", BuildNumber: 26300);
            Assert(!osWin10.IsWindows11 && osWin11.IsWindows11, "BuildNumber < 22000 Win10, >= 22000 Win11 sayılmalıydı.");

            var win10HomoHw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1) with
            {
                OsInfo = osWin10,
                ActiveOverlayAcPowerScheme = PowerNative.OverlayBestPowerEfficiencyGuid
            };

            // 1. Win10'da win11_ai_widgets_brake NotApplicable + Apply koruma + AdvisorEngine Win10 nedeni
            var aiMod = new Win11AiWidgetsBrakeModule();
            var aiStatus = aiMod.Inspect(win10HomoHw);
            Assert(aiStatus.State == ModuleState.NotApplicable && aiStatus.StateLabel == StateLabels.Gerekmez,
                $"Win10 üzerinde win11_ai_widgets_brake NotApplicable olmalıydı; gerçek={aiStatus.State}");
            var bm = new BackupManager(tempDir);
            var aiApply = aiMod.Apply(win10HomoHw, bm, isAdmin: true);
            Assert(!aiApply.Success, "Win10 üzerinde win11_ai_widgets_brake Apply reddedilmeliydi.");
            var aiDec = AdvisorEngine.ClassifyModule(aiStatus, win10HomoHw);
            Assert(aiDec.NotNeededReason == Strings.NotNeededWindows10,
                $"AdvisorEngine Win10 için NotNeededWindows10 dönmeliydi; gerçek={aiDec.NotNeededReason}");

            // 2. Win10 + Homojen CPU power_overlay_efficiency_lock bulgusu: "Windows 10" yazmalı ve hybrid_cpu_epp'e yönlendirmemeli
            var findings = HardwareProbe.BuildSmartFindings(win10HomoHw);
            var overlayFinding = findings.Single(f => f.Key == "power_overlay_efficiency_lock");
            Assert(overlayFinding.Title.Contains("Windows 10", StringComparison.Ordinal)
                && !overlayFinding.Title.Contains("Windows 11", StringComparison.Ordinal),
                $"Win10 bulgu başlığı Windows 10 yazmalıydı; gerçek={overlayFinding.Title}");
            Assert(!overlayFinding.Detail.Contains("Hibrit CPU EPP", StringComparison.OrdinalIgnoreCase)
                && overlayFinding.Detail.Contains("Ayarlar > Sistem > Güç", StringComparison.OrdinalIgnoreCase)
                && string.IsNullOrEmpty(overlayFinding.ActionKey),
                $"Homojen CPU verimlilik uyarısı Hibrit CPU EPP yerine Windows Güç Moduna yönlendirmeliydi; gerçek={overlayFinding.Detail}");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test78_SmbiosLpddrAndZeroSizeSingleChannelFilter()
    {
        static byte[] BuildSmbiosTable(params (ushort SizeMb, byte FormFactor, byte MemoryType, ushort Speed)[] entries)
        {
            using var ms = new MemoryStream();
            ms.Write(new byte[8]); // RawSMBIOSData header
            foreach (var e in entries)
            {
                var rec = new byte[0x24];
                rec[0] = 17;   // Type 17
                rec[1] = 0x24; // Length
                BitConverter.GetBytes(e.SizeMb).CopyTo(rec, 0x0C);
                rec[0x0E] = e.FormFactor;
                rec[0x12] = e.MemoryType;
                BitConverter.GetBytes(e.Speed).CopyTo(rec, 0x15);
                BitConverter.GetBytes(e.Speed).CopyTo(rec, 0x20);
                ms.Write(rec);
                ms.WriteByte(0);
                ms.WriteByte(0);
            }
            return ms.ToArray();
        }

        // 1. Lehimli LPDDR5 (FormFactor=0x0B Row of chips, MemoryType=0x23 LPDDR5) + boş 0x02 yer tutucu -> IsLpddrOrSoldered=true, uyarı yok
        byte[] lpddrBuf = BuildSmbiosTable(
            (16384, 0x0B, 0x23, 6400),
            (0, 0x02, 0x02, 0));
        var lpddrParsed = HardwareProbe.ParseSmbiosType17Table(lpddrBuf);
        Assert(lpddrParsed.IsLpddrOrSoldered && lpddrParsed.PopulatedSlots == 1,
            $"LPDDR5 lehimli tablo IsLpddrOrSoldered=true olmalıydı; gerçek={lpddrParsed}");

        var lpddrHw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1) with
        {
            Memory = new MemorySnapshot(15.5, 6.0, 39, lpddrParsed.PopulatedSlots, 2, lpddrParsed.SpeedMTs, lpddrParsed.InstalledGb, lpddrParsed.IsLpddrOrSoldered)
        };
        Assert(!HardwareProbe.BuildSmartFindings(lpddrHw).Any(f => f.Key == "ram_single_channel"),
            "LPDDR/lehimli bellekte ram_single_channel uyarısı bastırılmalıydı.");

        // 2. Size=0 Unknown (0x02) yer tutucu kayıtları totalSlots'u şişirmemeli -> yanlış tek kanal uyarısı yok
        byte[] placeholderBuf = BuildSmbiosTable(
            (16384, 0x09, 0x22, 5600),
            (0, 0x02, 0x02, 0),
            (0, 0x00, 0x00, 0));
        var phParsed = HardwareProbe.ParseSmbiosType17Table(placeholderBuf);
        Assert(phParsed.PopulatedSlots == 1 && phParsed.TotalSlots == 1 && !phParsed.IsLpddrOrSoldered,
            $"Size=0 yer tutucular TotalSlots'a eklenmemeliydi; gerçek={phParsed}");

        // 3. Gerçek 2 SODIMM yuvada 1 dolu + 1 boş (FormFactor=0x0D) -> ram_single_channel uyarısı vermeye devam etmeli
        byte[] realSingleBuf = BuildSmbiosTable(
            (8192, 0x0D, 0x1A, 3200),
            (0, 0x0D, 0x02, 0));
        var realSingle = HardwareProbe.ParseSmbiosType17Table(realSingleBuf);
        Assert(realSingle.PopulatedSlots == 1 && realSingle.TotalSlots == 2 && !realSingle.IsLpddrOrSoldered,
            $"Gerçek 1/2 SODIMM tablo tek kanal olarak tespit edilmeliydi; gerçek={realSingle}");
        var realSingleHw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1) with
        {
            Memory = new MemorySnapshot(7.8, 3.0, 38, realSingle.PopulatedSlots, realSingle.TotalSlots, realSingle.SpeedMTs, realSingle.InstalledGb, realSingle.IsLpddrOrSoldered)
        };
        Assert(HardwareProbe.BuildSmartFindings(realSingleHw).Any(f => f.Key == "ram_single_channel"),
            "Gerçek tek kanal 1/2 SODIMM kurulumunda ram_single_channel uyarısı üretilmeliydi.");
    }

    private static void Test79_PrivacyMaskingIpAzureSidPreservationAndPlainTextReport()
    {
        string raw = string.Join(Environment.NewLine, new[]
        {
            "[22:58:14] Oyun Laboratuvarı (Modem 10.158.241.198): Ort 2,2 ms",
            "[22:58:15] Game Lab (Gateway 192.168.1.1): Avg 1.64 ms",
            "[22:58:16] Modem (fe80::1) • Gateway: 2001:db8::1",
            "External probe: 8.8.8.8 and 2001:0db8:85a3:0000:0000:8a2e:0370:7334",
            "AzureAD SID: S-1-12-1-1234567890-123456789-987654321-1001",
            "Local SID: S-1-5-21-111111111-222222222-333333333-1001",
            "GPU: NVIDIA GeForce RTX 4060 (v32.0.15.6636) • PCI\\VEN_10DE&DEV_2882&SUBSYS_12345678",
            "OS: Windows 11 Pro 26H2 (Build 10.0.26300.1) • MAC: AA:BB:CC:DD:EE:FF • v1.2.2.0"
        });

        string masked = OptimizationEngine.SanitizeReportPrivacy(raw, @"C:\Users\TestUser", "TestUser", "TEST-PC");

        Assert(masked.Contains("Modem <GATEWAY>", StringComparison.Ordinal)
            && masked.Contains("Gateway <GATEWAY>", StringComparison.Ordinal)
            && masked.Contains("Modem (<GATEWAY>)", StringComparison.Ordinal)
            && masked.Contains("Gateway: <GATEWAY>", StringComparison.Ordinal),
            $"Gateway IPv4/IPv6 adresleri <GATEWAY> olmalıydı; gerçek=\n{masked}");
        Assert(!masked.Contains("10.158.241.198", StringComparison.Ordinal)
            && !masked.Contains("192.168.1.1", StringComparison.Ordinal)
            && !masked.Contains("fe80::1", StringComparison.Ordinal)
            && !masked.Contains("2001:db8::1", StringComparison.Ordinal)
            && !masked.Contains("8.8.8.8", StringComparison.Ordinal)
            && !masked.Contains("2001:0db8:85a3", StringComparison.Ordinal),
            $"Hiçbir ham IPv4/IPv6 sızmamalıydı; gerçek=\n{masked}");
        Assert(masked.Contains("External probe: <IP> and <IP>", StringComparison.Ordinal),
            $"Gateway dışı IPv4/IPv6 adresleri <IP> olmalıydı; gerçek=\n{masked}");
        Assert(masked.Contains("AzureAD SID: <SID>", StringComparison.Ordinal)
            && masked.Contains("Local SID: <SID>", StringComparison.Ordinal)
            && !masked.Contains("S-1-12-1-", StringComparison.Ordinal),
            $"AzureAD ve klasik SID'ler <SID> olmalıydı; gerçek=\n{masked}");

        // Kritik koruma doğrulamaları: saat, MAC, PCI yolu, GPU sürücüsü, OS build ve v-sürüm bozulmamalı
        Assert(masked.Contains("[22:58:14]", StringComparison.Ordinal)
            && masked.Contains("AA:BB:CC:DD:EE:FF", StringComparison.Ordinal)
            && masked.Contains(@"PCI\VEN_10DE&DEV_2882", StringComparison.Ordinal)
            && masked.Contains("v32.0.15.6636", StringComparison.Ordinal)
            && masked.Contains("10.0.26300.1", StringComparison.Ordinal)
            && masked.Contains("v1.2.2.0", StringComparison.Ordinal),
            $"Saat, MAC, PCI yolu, GPU sürücü ve OS build korunmalıydı; gerçek=\n{masked}");

        // .txt düz metin dönüştürücü Markdown biçim işaretlerini temizlemeli
        string sampleMd = "# TrueTick Report\n\n| Field | Value |\n| --- | --- |\n| **Version** | `v1.2.2` |\n\n```text\n[22:58:14] OK\n```\n";
        string plain = OptimizationEngine.ConvertMarkdownReportToPlainText(sampleMd);
        Assert(!plain.Contains("**", StringComparison.Ordinal)
            && !plain.Contains("`", StringComparison.Ordinal)
            && !plain.Contains("| --- |", StringComparison.Ordinal)
            && plain.Contains("Version: v1.2.2", StringComparison.Ordinal)
            && plain.Contains("[22:58:14] OK", StringComparison.Ordinal),
            $"Düz metin raporu Markdown işaretlerini temizleyip okunabilir metin üretmeliydi; gerçek=\n{plain}");
    }

    private static void Test80_GpuSpacingReBarInfoFindingAndEnFallbackGuards()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        try
        {
            // 1. GPU Summary tek boşluk olmalı
            var dgpu = new GpuDeviceInfo("  NVIDIA GeForce RTX 4060  ", " 32.0.15.6636 ", "01.01.2026", VramBytes: 8L * 1024 * 1024 * 1024, MaxBarMemoryMb: 256);
            Assert(dgpu.Summary == "NVIDIA GeForce RTX 4060 (v32.0.15.6636)",
                $"GPU özeti çift boşluk içermemeliydi; gerçek='{dgpu.Summary}'");

            // 2. >= 6 GB harici dGPU + 256 MB BAR -> ReBAR [Info] bulgusu üretmeli; iGPU/APU üretmemeli
            var hwDgpu = CreateMockHardware(isHetero: false, efficiencyClassCount: 1) with { GpuDevices = new[] { dgpu } };
            var dgpuFindings = HardwareProbe.BuildSmartFindings(hwDgpu);
            var rebarFinding = dgpuFindings.FirstOrDefault(f => f.Key == "rebar_disabled");
            Assert(rebarFinding is not null && rebarFinding.Severity == "Info" && rebarFinding.Title.Contains("256 MB BAR", StringComparison.Ordinal),
                $"8 GB dGPU + 256 MB BAR için rebar_disabled Info bulgusu üretilmeliydi; gerçek={rebarFinding?.Title}");
            Assert(ProofSnapshotService.DetectPrimaryGpuReBar(hwDgpu).State == ReBarState.Disabled,
                "ProofSnapshotService 256 MB BAR dGPU'yu Disabled olarak okumalıydı.");

            var igpu = new GpuDeviceInfo("AMD Radeon(TM) 660M Graphics", "32.0", "01.01.2026", VramBytes: 8L * 1024 * 1024 * 1024, MaxBarMemoryMb: 256);
            var hwIgpu = CreateMockHardware(isHetero: false, efficiencyClassCount: 1) with { GpuDevices = new[] { igpu } };
            Assert(!HardwareProbe.BuildSmartFindings(hwIgpu).Any(f => f.Key == "rebar_disabled"),
                "iGPU/APU için rebar_disabled bulgusu üretilmemeliydi.");

            // 3. EN fallback sızıntı kontrolleri
            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            Assert(ModuleLocalization.TranslateDeviceTypeLabel("Laptop (Pilde • Enerji Tasarrufu)") == "Laptop (On Battery • Energy Saver)",
                "Pilde • Enerji Tasarrufu EN'e çevrilmeliydi.");
            Assert(ModuleLocalization.TranslateTopologyLabel("GPU Tespit Edilemedi") == "No GPU Detected"
                && ModuleLocalization.TranslateTopologyLabel("Çoklu GPU") == "Multi GPU",
                "GPU topoloji etiketleri EN'e çevrilmeliydi.");
            Assert(ModuleLocalization.TranslateSecurityFlag("Okunamadı") == "Unavailable",
                "Okunamadı EN'e çevrilmeliydi.");
            Assert(ModuleLocalization.TranslateCommonValue("Varsayılan format") == "Default format",
                "Varsayılan format EN'e çevrilmeliydi.");

            var enRebarTitle = ModuleLocalization.TranslateSmartFindingTitle(rebarFinding!);
            Assert(enRebarTitle.Contains("Disabled", StringComparison.Ordinal), $"ReBAR EN başlığı Disabled olmalıydı; gerçek={enRebarTitle}");

            var hybridWarnStatus = new OptimizationModuleStatus(
                Id: OptimizationEngine.ModHybridCpuEpp, Title: "Hibrit İşlemci Dengesi", Category: "Sistem",
                ShortSummary: "", EngineeringNote: "", State: ModuleState.Improvable, StateLabel: StateLabels.Uygulanabilir,
                RequiresAdmin: true, DiffRows: Array.Empty<SettingDiffRow>(), AffectedItems: Array.Empty<string>(),
                AutoRecommended: false, ConflictWarning: "Uyarı: 3 katmanlı hibrit mimari tespit edildi", Tier: ModuleTier.Recommended);
            var locHybrid = ModuleLocalization.LocalizeModuleStatus(hybridWarnStatus);
            Assert(locHybrid.ConflictWarning == Strings.CautionThreeTierCpu,
                $"ModHybridCpuEpp uyarısı EN modda çevrilmeliydi; gerçek={locHybrid.ConflictWarning}");

            bool okProfile = ProfileManager.TryParseAndValidate("", null, out _, out string profErr);
            Assert(!okProfile && !profErr.Contains("boş", StringComparison.OrdinalIgnoreCase) && profErr.Contains("empty", StringComparison.OrdinalIgnoreCase),
                $"ProfileManager EN hata mesajı Türkçe sızdırmamalıydı; gerçek={profErr}");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
        }
    }

    private static void Test81_TempCleanupLockedTrackingTimerTimestampAndLogFolding()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test81_{Guid.NewGuid():N}");
        try
        {
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            SafeTempCleanupModule.ClearSessionLockedFilesForTest();
            Directory.CreateDirectory(tempDir);

            string cleanFile = Path.Combine(tempDir, "cleanable.tmp");
            string lockedFile = Path.Combine(tempDir, "locked.tmp");
            File.WriteAllBytes(cleanFile, new byte[4096]);
            File.WriteAllBytes(lockedFile, new byte[8192]);

            var before = SafeTempCleanupModule.MeasureFolder(tempDir);
            Assert(before.FileCount == 2 && before.LockedCount == 0 && before.TotalBytes == 12288,
                $"Başlangıç ölçümü 2 dosya olmalıydı; gerçek={before}");

            SafeTempCleanupModule.RecordSessionLockedFile(lockedFile);
            var after = SafeTempCleanupModule.MeasureFolder(tempDir);
            Assert(after.FileCount == 1 && after.LockedCount == 1 && after.TotalBytes == 4096,
                $"Oturum içi kilitli dosya temizlenebilir boyuttan düşülüp LockedCount=1 sayılmalıydı; gerçek={after}");

            // Timer MeasuredAt & HH:mm:ss biçimi
            var ts = new DateTime(2026, 12, 13, 14, 35, 22);
            var snap = TimerResolutionSnapshot.From100Ns(156250, 5000, 10000, ts);
            Assert(snap.MeasuredAt == ts, "TimerResolutionSnapshot.MeasuredAt korunmalıydı.");
            string formattedTimer = Strings.LabTimerResultFormat(snap.CurrentMs, snap.MaxMs, snap.MinMs, snap.MeasuredAt);
            Assert(formattedTimer.Contains("14:35:22", StringComparison.Ordinal),
                $"Timer UI metni HH:mm:ss saat damgasını göstermeliydi; gerçek={formattedTimer}");

            // Ardışık özdeş log katlama (x2 -> x3)
            var lines = new List<string>();
            string msg = Strings.LogLabTimerResultFormat(1.0, 0.5, 15.625);
            AppSession.AppendOrFoldLogLineCore(lines, msg, new DateTime(2026, 12, 13, 14, 0, 1));
            AppSession.AppendOrFoldLogLineCore(lines, msg, new DateTime(2026, 12, 13, 14, 0, 2));
            AppSession.AppendOrFoldLogLineCore(lines, msg, new DateTime(2026, 12, 13, 14, 0, 3));
            Assert(lines.Count == 1 && lines[0].Contains("[14:00:03]", StringComparison.Ordinal) && lines[0].EndsWith("(x3)", StringComparison.Ordinal),
                $"Ardışık özdeş Timer logları tek satırda (x3) olarak katlanmalıydı; gerçek={string.Join(" | ", lines)}");
        }
        finally
        {
            SafeTempCleanupModule.ClearSessionLockedFilesForTest();
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test82_RawInputErrorReadinessStartupLogsAndHonestMicroCopy()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        try
        {
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            string rawErrTr = Strings.LabMouseRegisterFailedFormat(87);
            Assert(rawErrTr != Strings.LabMouseInsufficientSamples && rawErrTr.Contains("87", StringComparison.Ordinal),
                $"Raw Input kayıt hatası yetersiz hareket uyarısından ayrı olmalıydı; gerçek={rawErrTr}");

            string readyLogTr = Strings.LogReadinessDoneFormat(180, 6, 7, 2, new[] { "Şarj & Güç Durumu" });
            Assert(readyLogTr.Contains("Şarj & Güç Durumu", StringComparison.Ordinal),
                $"Oyuna Hazır mı? günlüğü eksik kriter adını içermeliydi; gerçek={readyLogTr}");

            string startupLogTr = Strings.LogStartupScannedFormat(45, 13, 4, 8);
            Assert(startupLogTr.Contains("(4 etkin)", StringComparison.Ordinal),
                $"Bakım başlangıç günlüğü etkin sayısını içermeliydi; gerçek={startupLogTr}");

            Assert(Strings.LabMouseDesc.Contains("Raw Input", StringComparison.Ordinal)
                && Strings.LabMouseDesc.Contains("oyunlara bağlanmaz", StringComparison.OrdinalIgnoreCase),
                $"LabMouseDesc dürüst sınır notu içermeliydi; gerçek={Strings.LabMouseDesc}");
            Assert(Strings.LabGatewayDesc.Contains("oyun sunucusu pingi değildir", StringComparison.OrdinalIgnoreCase),
                $"LabGatewayDesc dürüst sınır notu içermeliydi; gerçek={Strings.LabGatewayDesc}");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            Assert(Strings.LabMouseDesc.Contains("never hooks", StringComparison.OrdinalIgnoreCase),
                $"EN LabMouseDesc dürüst sınır notu içermeliydi; gerçek={Strings.LabMouseDesc}");
            Assert(Strings.LabGatewayDesc.Contains("not game server ping", StringComparison.OrdinalIgnoreCase),
                $"EN LabGatewayDesc dürüst sınır notu içermeliydi; gerçek={Strings.LabGatewayDesc}");
            Assert(Strings.LogStartupScannedFormat(45, 13, 4, 8).Contains("(4 enabled)", StringComparison.Ordinal),
                "EN başlangıç günlüğü enabled sayısını içermeliydi.");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
        }
    }

    private static void Test83_CliStrictArgumentParsingAndExitCode2()
    {
        // 1. Boş veya yalnızca --elevating / --caller-sid -> GUI modu
        var guiEmpty = App.TryParseCliArguments(Array.Empty<string>());
        Assert(guiEmpty.Mode == App.CliMode.Gui && guiEmpty.ExitCode == 0, "Boş argüman GUI moduna gitmeliydi.");

        var guiElev = App.TryParseCliArguments(new[] { "--elevating", "--caller-sid", "S-1-5-21-1-2-3-1001" });
        Assert(guiElev.Mode == App.CliMode.Gui && guiElev.ExitCode == 0, "--elevating ve --caller-sid GUI moduna geçmeliydi.");

        // 2. Geçerli --export-report (.txt) ve --apply-profile
        var expTxt = App.TryParseCliArguments(new[] { "--export-report", @"C:\Temp\report.txt" });
        Assert(expTxt.Mode == App.CliMode.ExportReport && expTxt.FilePath == @"C:\Temp\report.txt",
            "Geçerli --export-report .txt ayrıştırılmalıydı.");

        var applyProf = App.TryParseCliArguments(new[] { "--apply-profile", "my.truetick.json" });
        Assert(applyProf.Mode == App.CliMode.ApplyProfile && applyProf.FilePath == "my.truetick.json",
            "Geçerli --apply-profile ayrıştırılmalıydı.");

        // 3. Tanınmayan bayrak -> Error (exit code 2), sessiz GUI açılmamalı
        var unknown = App.TryParseCliArguments(new[] { "--unknown-flag" });
        Assert(unknown.Mode == App.CliMode.Error && unknown.ExitCode == 2,
            $"Tanınmayan CLI bayrağı exit code 2 dönmeliydi; gerçek={unknown}");

        // 4. Eksik veya bayrak benzeri değer -> Error (exit code 2)
        var missingVal = App.TryParseCliArguments(new[] { "--export-report" });
        var flagVal = App.TryParseCliArguments(new[] { "--export-report", "--apply-profile" });
        Assert(missingVal.Mode == App.CliMode.Error && missingVal.ExitCode == 2
            && flagVal.Mode == App.CliMode.Error && flagVal.ExitCode == 2,
            "Eksik veya bayrak benzeri CLI değeri exit code 2 dönmeliydi.");

        // 5. Çakışan --export-report + --apply-profile -> Error (exit code 2)
        var conflict = App.TryParseCliArguments(new[] { "--export-report", "a.md", "--apply-profile", "b.json" });
        Assert(conflict.Mode == App.CliMode.Error && conflict.ExitCode == 2,
            $"Çakışan CLI bayrakları exit code 2 dönmeliydi; gerçek={conflict}");
    }

    private static void Test84_SingleModuleConsolidatedOldestBackup()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test84_{Guid.NewGuid():N}");
        try
        {
            var bm = new BackupManager(tempDir);
            var t1 = new DateTime(2026, 12, 1, 10, 0, 0);
            var t2 = new DateTime(2026, 12, 2, 10, 0, 0);

            // İlk (en eski) yedek: KeyA = 20 (orijinal), KeyB yok
            bm.SaveBackup(new OptimizationBackup
            {
                Id = "b1",
                ModuleId = "win_game_prio_net",
                ModuleTitle = "Oyun Zamanlayıcı Önceliği",
                CreatedAt = t1,
                RequiresAdmin = true,
                RegistryEntries = new List<RegistryBackupEntry>
                {
                    new() { Hive = "HKLM", SubKey = @"SOFTWARE\Test", ValueName = "KeyA", Existed = true, Kind = "DWord", DWordValue = 20, SourceModuleId = "win_game_prio_net" }
                }
            });

            // İkinci (daha yeni) yedek: KeyA = 10 (zaten optimize edilmiş ara değer!), KeyB = 5 (yeni eklenen anahtar)
            bm.SaveBackup(new OptimizationBackup
            {
                Id = "b2",
                ModuleId = "bundle_recommended",
                ModuleTitle = "Önerilenler Paketi",
                CreatedAt = t2,
                RequiresAdmin = true,
                RegistryEntries = new List<RegistryBackupEntry>
                {
                    new() { Hive = "HKLM", SubKey = @"SOFTWARE\Test", ValueName = "KeyA", Existed = true, Kind = "DWord", DWordValue = 10, SourceModuleId = "win_game_prio_net" },
                    new() { Hive = "HKLM", SubKey = @"SOFTWARE\Test", ValueName = "KeyB", Existed = true, Kind = "DWord", DWordValue = 5, SourceModuleId = "win_game_prio_net" }
                }
            });

            var consolidated = bm.BuildConsolidatedOldestForModule("win_game_prio_net", out string? oldestPath);
            Assert(consolidated is not null && !string.IsNullOrWhiteSpace(oldestPath), "Birleştirilmiş tekil modül yedeği dönmeliydi.");
            Assert(consolidated!.RegistryEntries.Count == 2, $"2 benzersiz anahtar birleşmeliydi; gerçek={consolidated.RegistryEntries.Count}");
            var keyA = consolidated.RegistryEntries.First(e => e.ValueName == "KeyA");
            var keyB = consolidated.RegistryEntries.First(e => e.ValueName == "KeyB");
            Assert(keyA.DWordValue == 20, $"KeyA en eski orijinal değer (20) olmalıydı; gerçek={keyA.DWordValue}");
            Assert(keyB.DWordValue == 5, $"KeyB ikinci yedekten eklenmeliydi (5); gerçek={keyB.DWordValue}");
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test85_TargetAwareDriftAudioAndNetwork()
    {
        const string audioKeyA = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\{11111111-1111-1111-1111-111111111111}\FxProperties";
        const string audioKeyB = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\{22222222-2222-2222-2222-222222222222}\FxProperties";

        var audioStatusOnB = new OptimizationModuleStatus(
            Id: OptimizationEngine.ModAudioPureStereo, Title: "Saf Stereo", Category: "Ses",
            ShortSummary: "", EngineeringNote: "", State: ModuleState.Improvable, StateLabel: StateLabels.Uygulanabilir,
            RequiresAdmin: true,
            DiffRows: new[] { new SettingDiffRow("DisableSysFx", "0", "1", $@"HKLM\{audioKeyB}") },
            AffectedItems: Array.Empty<string>(), AutoRecommended: true, Tier: ModuleTier.Recommended);

        var audioBackupOnA = new List<RegistryBackupEntry>
        {
            new() { Hive = "HKLM", SubKey = audioKeyA, ValueName = NativeAudioHelper.DisableSysFxValueName, Existed = false, SourceModuleId = OptimizationEngine.ModAudioPureStereo }
        };

        Assert(!OptimizationEngine.EvaluateModuleDriftCore(audioStatusOnB, hasBackup: true, audioBackupOnA),
            "Farklı ses uç noktasına (GUID B) geçildiğinde GUID A yedeği sahte [DRIFT] üretmemeliydi.");

        var audioStatusOnA = audioStatusOnB with
        {
            DiffRows = new[] { new SettingDiffRow("DisableSysFx", "0", "1", $@"HKLM\{audioKeyA}") }
        };
        Assert(OptimizationEngine.EvaluateModuleDriftCore(audioStatusOnA, hasBackup: true, audioBackupOnA),
            "Aynı ses uç noktası (GUID A) tekrar Improvable olursa gerçek [DRIFT] yakalanmalıydı.");

        const string nicKey1 = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}\0001";
        const string nicKey2 = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}\0002";

        var netStatusOn2 = new OptimizationModuleStatus(
            Id: OptimizationEngine.ModNetRscFlowControl, Title: "Ağ RSC", Category: "Ağ",
            ShortSummary: "", EngineeringNote: "", State: ModuleState.Improvable, StateLabel: StateLabels.Uygulanabilir,
            RequiresAdmin: true,
            DiffRows: new[] { new SettingDiffRow("*RscIPv4", "Açık (1)", "Kapalı (0)", $@"HKLM\{nicKey2}") },
            AffectedItems: Array.Empty<string>(), AutoRecommended: false, Tier: ModuleTier.Optional);

        var netBackupOn1 = new List<RegistryBackupEntry>
        {
            new() { Hive = "HKLM", SubKey = nicKey1, ValueName = "*RscIPv4", Existed = true, Kind = "String", StringValue = "1", SourceModuleId = OptimizationEngine.ModNetRscFlowControl }
        };

        Assert(!OptimizationEngine.EvaluateModuleDriftCore(netStatusOn2, hasBackup: true, netBackupOn1),
            "Farklı ağ adaptörüne (0002) geçildiğinde 0001 yedeği sahte [DRIFT] üretmemeliydi.");

        var netStatusOn1 = netStatusOn2 with
        {
            DiffRows = new[] { new SettingDiffRow("*RscIPv4", "Açık (1)", "Kapalı (0)", $@"HKLM\{nicKey1}") }
        };
        Assert(OptimizationEngine.EvaluateModuleDriftCore(netStatusOn1, hasBackup: true, netBackupOn1),
            "Aynı ağ adaptörü (0001) tekrar Improvable olursa gerçek [DRIFT] yakalanmalıydı.");
    }

    private static void Test86_AdminElevationPromptDecision()
    {
        Assert(MainWindow.NeedsAdminElevationPrompt(actionRequiresAdmin: true, isAdministrator: false),
            "Standart kullanıcıda admin gerektiren eylem UAC yükseltme onayı tetiklemeliydi.");
        Assert(!MainWindow.NeedsAdminElevationPrompt(actionRequiresAdmin: true, isAdministrator: true),
            "Yönetici oturumunda UAC yükseltme onayı gerekmemeliydi.");
        Assert(!MainWindow.NeedsAdminElevationPrompt(actionRequiresAdmin: false, isAdministrator: false),
            "Admin gerektirmeyen HKCU eylemleri standart kullanıcıda yükseltme istememeliydi.");
    }

    private static void Test87_HagsWddm27MatrixAndNoDoubleManualTag()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        try
        {
            var rtx8Gb = new GpuDeviceInfo("NVIDIA GeForce RTX 4060", "32.0", "01.01.2026", VramBytes: 8L * 1024 * 1024 * 1024);
            var hwRtx = CreateMockHardware(isHetero: false, efficiencyClassCount: 1) with { GpuDevices = new[] { rtx8Gb } };

            // 1. Temiz Win11 RTX: HwSchMode == null && WDDM 2.7 HwSchEnabled == true => Optimal (yanlış pozitif yok)
            var cleanWin11 = GpuPresentationHygieneModule.EvaluateHagsState(
                hwRtx, regHwSchMode: null, new HagsRuntimeStatus(Queried: true, HwSchSupported: true, HwSchEnabled: true, HwSchEnabledByDefault: true));
            Assert(cleanWin11.HagsOptimal && !cleanWin11.ShouldWriteHags && cleanWin11.AutoRecommended,
                $"Temiz Win11 RTX (HwSchMode=null, HwSchEnabled=1) Optimal olmalıydı; gerçek={cleanWin11}");

            // 2. Açık kullanıcı tercihi HwSchMode == 1 => AutoRecommended = false + uyarı
            var userDisabled = GpuPresentationHygieneModule.EvaluateHagsState(
                hwRtx, regHwSchMode: 1, new HagsRuntimeStatus(Queried: true, HwSchSupported: true, HwSchEnabled: false));
            Assert(!userDisabled.HagsOptimal && !userDisabled.AutoRecommended && !string.IsNullOrWhiteSpace(userDisabled.Warning),
                $"HwSchMode=1 açık kullanıcı tercihine saygı gösterip AutoRecommended=false dönmeliydi; gerçek={userDisabled}");

            // 3. WDDM 2.7 HwSchSupported == false => yanlış pozitif yok, yazma yok
            var unsupported = GpuPresentationHygieneModule.EvaluateHagsState(
                hwRtx, regHwSchMode: null, new HagsRuntimeStatus(Queried: true, HwSchSupported: false, HwSchEnabled: false));
            Assert(unsupported.HagsOptimal && !unsupported.ShouldWriteHags,
                $"HwSchSupported=false iken HAGS yanlış pozitif üretmemeliydi; gerçek={unsupported}");

            // 4. FSR FG yanlış iddiası kaldırılmış, NVIDIA DLSS FG yazılmış olmalı
            var inspected = new GpuPresentationHygieneModule().Inspect(hwRtx with
            {
                HagsRuntime = new HagsRuntimeStatus(true, true, true, true)
            });
            Assert(inspected.EngineeringNote.Contains("NVIDIA DLSS Frame Generation", StringComparison.Ordinal)
                && !inspected.EngineeringNote.Contains("FSR", StringComparison.OrdinalIgnoreCase),
                $"GPU Sunum notu FSR değil NVIDIA DLSS yazmalıydı; gerçek={inspected.EngineeringNote}");

            // 5. EN raporda "Manual [Manual]" veya TR raporda "Manuel [Manuel]" çift etiketi olmamalı
            string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test87_{Guid.NewGuid():N}");
            try
            {
                var engine = new OptimizationEngine(new BackupManager(tempDir));
                LocalizationService.SetLanguage(AppLanguage.En, persist: false);
                var manualMod = new OptimizationModuleStatus(
                    Id: OptimizationEngine.ModGpuPresentationHygiene, Title: "Graphics Presentation", Category: "Display",
                    ShortSummary: "Summary", EngineeringNote: "Note", State: ModuleState.Improvable, StateLabel: Strings.StateManualLabel,
                    RequiresAdmin: true, DiffRows: Array.Empty<SettingDiffRow>(), AffectedItems: Array.Empty<string>(),
                    AutoRecommended: false, Tier: ModuleTier.Recommended);
                string enMd = engine.BuildDiagnosticMarkdownReport(hwRtx, new[] { manualMod });
                Assert(!enMd.Contains("Manual [Manual]", StringComparison.OrdinalIgnoreCase),
                    "EN raporda 'Manual [Manual]' çift etiketi olmamalıydı.");

                LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
                var manualModTr = manualMod with { StateLabel = StateLabels.Manuel };
                string trMd = engine.BuildDiagnosticMarkdownReport(hwRtx, new[] { manualModTr });
                Assert(!trMd.Contains("Manuel [Manuel]", StringComparison.OrdinalIgnoreCase),
                    "TR raporda 'Manuel [Manuel]' çift etiketi olmamalıydı.");
            }
            finally
            {
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
            }
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
        }
    }

    private static void Test88_OemUsernamePrivacyAndStartupUserProfileNormalization()
    {
        // 1. OEM marka kullanıcı/PC adları donanım/OEM metinlerini bozmamalı, sadece profil yolunu maskelemeli
        string raw = @"Path: C:\Users\Lenovo\AppData\Local\App.exe | Prog: C:\Program Files\Lenovo\Vantage\Vantage.exe | OEM: Lenovo Vantage | Device: Legion Pro 7 | Audio: Nahimic";
        string masked = OptimizationEngine.SanitizeReportPrivacy(
            raw,
            userProfileOverride: @"C:\Users\Lenovo",
            userNameOverride: "Lenovo",
            machineNameOverride: "LEGION");
        Assert(masked.Contains(@"%USERPROFILE%\AppData\Local\App.exe", StringComparison.Ordinal),
            $"Profil yolu maskelenmeliydi; gerçek={masked}");
        Assert(masked.Contains(@"C:\Program Files\Lenovo\Vantage\Vantage.exe", StringComparison.Ordinal)
            && masked.Contains("OEM: Lenovo Vantage", StringComparison.Ordinal)
            && masked.Contains("Legion Pro 7", StringComparison.Ordinal),
            $"OEM kullanıcı/PC adı yüzünden donanım/OEM satırları <USER>/<PC> olmamalıydı; gerçek={masked}");

        // 2. StartupAuditorService %USERPROFILE% normalizasyonu: C:\Users\Lenovo\... altındaki normal uygulama Kritik olmamalı
        var normalUnderOemUser = StartupAuditorService.ClassifyCriticality(
            "MyCustomNoteApp",
            @"C:\Users\Lenovo\AppData\Local\MyCustomNoteApp\notes.exe",
            userProfileOverride: @"C:\Users\Lenovo");
        Assert(normalUnderOemUser.Criticality == StartupCriticality.Normal,
            $"C:\\Users\\Lenovo altındaki sıradan uygulama Kritik sayılmamalıydı; gerçek={normalUnderOemUser}");

        // Gerçek OEM yazılımı Program Files altında hâlâ Kritik sayılmalı
        var realOem = StartupAuditorService.ClassifyCriticality(
            "LenovoVantageService",
            @"C:\Program Files\Lenovo\Vantage\Vantage.exe",
            userProfileOverride: @"C:\Users\Lenovo");
        Assert(realOem.Criticality == StartupCriticality.Critical,
            "Gerçek Program Files Lenovo Vantage girdisi Kritik kalmalıydı.");
    }

    private static void Test89_AdvisorDynamicCautionNotesAndBestPerfOverlay()
    {
        var hwBase = CreateMockHardware(isHetero: true, efficiencyClassCount: 2);

        // 1. hybrid_cpu_epp: 3-tier vs Efficiency Lock vs Best Performance (ded574b5) vs OEM Suite
        Assert(PowerNative.IsBestPerformanceOverlay(PowerNative.OverlayBestPerformanceGuid),
            "IsBestPerformanceOverlay ded574b5 GUID'ini tanımalıydı.");

        var stOem = HybridCpuEppModule.EvaluateStatus(
            hwBase with { DetectedOemSuites = new[] { "Lenovo Vantage" } },
            epp0: 33, epp1: 33, overlayAc: PowerNative.OverlayBalancedGuid);
        Assert(stOem.AutoRecommended, "2 katmanlı hibrit CPU'da OEM varken AutoRecommended=true korunmalıydı.");
        var advOem = AdvisorEngine.ClassifyModule(stOem, hwBase with { DetectedOemSuites = new[] { "Lenovo Vantage" } });
        Assert(advOem.CautionNote == Strings.CautionHybridCpuOemSuite,
            $"OEM senaryosunda CautionHybridCpuOemSuite dönmeliydi; gerçek={advOem.CautionNote}");

        var stBestPerf = HybridCpuEppModule.EvaluateStatus(
            hwBase, epp0: 33, epp1: 33, overlayAc: PowerNative.OverlayBestPerformanceGuid);
        Assert(stBestPerf.ConflictWarning is not null && stBestPerf.ConflictWarning.Contains("ded574b5", StringComparison.OrdinalIgnoreCase),
            $"Best Performance overlay notu ded574b5 içermeliydi; gerçek={stBestPerf.ConflictWarning}");
        var advBestPerf = AdvisorEngine.ClassifyModule(stBestPerf, hwBase with { ActiveOverlayAcPowerScheme = PowerNative.OverlayBestPerformanceGuid });
        Assert(advBestPerf.CautionNote == Strings.CautionHybridCpuBestPerfOverlay,
            $"Best Performance senaryosunda CautionHybridCpuBestPerfOverlay dönmeliydi; gerçek={advBestPerf.CautionNote}");

        var stEffLock = HybridCpuEppModule.EvaluateStatus(
            hwBase, epp0: 33, epp1: 33, overlayAc: PowerNative.OverlayBestPowerEfficiencyGuid);
        var advEffLock = AdvisorEngine.ClassifyModule(stEffLock, hwBase with { ActiveOverlayAcPowerScheme = PowerNative.OverlayBestPowerEfficiencyGuid });
        Assert(advEffLock.CautionNote == Strings.CautionHybridCpuEfficiencyLock,
            $"Efficiency lock senaryosunda CautionHybridCpuEfficiencyLock dönmeliydi; gerçek={advEffLock.CautionNote}");

        var stThreeTier = HybridCpuEppModule.EvaluateStatus(
            hwBase with { EfficiencyClassCount = 3 }, epp0: 33, epp1: 33);
        Assert(!stThreeTier.AutoRecommended, "3 katmanlı CPU Manuel kalmalıydı.");
        var advThreeTier = AdvisorEngine.ClassifyModule(stThreeTier, hwBase with { EfficiencyClassCount = 3 });
        Assert(advThreeTier.CautionNote == Strings.CautionThreeTierCpu,
            $"3 katmanlı CPU senaryosunda CautionThreeTierCpu dönmeliydi; gerçek={advThreeTier.CautionNote}");

        // 2. gpu_presentation_hygiene: HwSchMode=1 kullanıcı tercihi vs low VRAM
        var stHagsUser = new OptimizationModuleStatus(
            Id: OptimizationEngine.ModGpuPresentationHygiene, Title: "GPU", Category: "Görüntü",
            ShortSummary: "", EngineeringNote: "", State: ModuleState.Improvable, StateLabel: StateLabels.Uygulanabilir,
            RequiresAdmin: true, DiffRows: Array.Empty<SettingDiffRow>(), AffectedItems: Array.Empty<string>(),
            AutoRecommended: false, ConflictWarning: "Uyarı: HAGS (HwSchMode=1) kullanıcı tarafından açıkça kapatılmış", Tier: ModuleTier.Recommended);
        Assert(AdvisorEngine.ClassifyModule(stHagsUser, hwBase).CautionNote == Strings.CautionHagsUserDisabled,
            "HwSchMode=1 için CautionHagsUserDisabled dönmeliydi.");
    }

    private static void Test90_MouseRawPrecisionSpeedZeroWmInputAndRestoreSync()
    {
        Assert(MouseRawPrecisionModule.IsPointerAccelerationOff("0"), "MouseSpeed='0' Optimal sayılmalıydı.");
        Assert(!MouseRawPrecisionModule.IsPointerAccelerationOff("1"), "MouseSpeed='1' Optimal olmamalıydı.");
        Assert(!MouseRawPrecisionModule.IsPointerAccelerationOff(null), "MouseSpeed=null Optimal olmamalıydı.");

        var inspected = new MouseRawPrecisionModule().Inspect(CreateMockHardware(false, 1));
        Assert(inspected.EngineeringNote.Contains("WM_INPUT", StringComparison.Ordinal)
            && inspected.EngineeringNote.Contains("Raw Input", StringComparison.Ordinal),
            $"mouse_raw_precision açıklaması dürüst WM_INPUT notu içermeliydi; gerçek={inspected.EngineeringNote}");

        Assert(BackupManager.ContainsMouseRegistryRestore(new[]
        {
            new RegistryBackupEntry { Hive = "HKCU", SubKey = @"Control Panel\Mouse", ValueName = "MouseSpeed", Existed = true, StringValue = "1" }
        }), "BackupManager HKCU\\Control Panel\\Mouse geri yüklemesini tanımalıydı.");

        Assert(!BackupManager.ContainsMouseRegistryRestore(new[]
        {
            new RegistryBackupEntry { Hive = "HKLM", SubKey = @"SYSTEM\CurrentControlSet\Control\PriorityControl", ValueName = "Win32PrioritySeparation", Existed = true, DWordValue = 2 }
        }), "Alakasız anahtar fare SPI senkronizasyonu tetiklememeliydi.");
    }

    private static void Test91_GamePrioNoLatencySensitiveAndBrokenTweakNetThrottling()
    {
        var hw = CreateMockHardware(false, 1);
        var prioStatus = new WinGamePrioNetModule().Inspect(hw);
        Assert(!prioStatus.DiffRows.Any(r => r.Label.Contains("Latency Sensitive", StringComparison.OrdinalIgnoreCase)),
            "win_game_prio_net DiffRows içinde plasebo Latency Sensitive olmamalıydı.");
        Assert(!prioStatus.EngineeringNote.Contains("Latency Sensitive", StringComparison.OrdinalIgnoreCase),
            "win_game_prio_net EngineeringNote içinde plasebo Latency Sensitive olmamalıydı.");

        var brokenEval = BrokenTweakRepairModule.EvaluateBrokenTweaks(
            ioLock: 1, mouQ: 50, kbdQ: 100, fseBroken: 0, netThrottle: unchecked((int)0xFFFFFFFF));
        Assert(brokenEval.IoBad && brokenEval.MouBad && !brokenEval.KbdBad && !brokenEval.FseBad && brokenEval.NetThrottleBad && brokenEval.IssueCount == 3,
            $"NetworkThrottlingIndex=0xFFFFFFFF bozuk tweak olarak algılanmalıydı; gerçek={brokenEval}");

        var cleanEval = BrokenTweakRepairModule.EvaluateBrokenTweaks(null, 100, 100, 0, 10);
        Assert(cleanEval.IssueCount == 0 && !cleanEval.NetThrottleBad, "Temiz değerlerde IssueCount=0 olmalıydı.");

        var brokenStatus = new BrokenTweakRepairModule().Inspect(hw);
        Assert(brokenStatus.DiffRows.Any(r => r.Label == "NetworkThrottlingIndex"),
            "broken_tweak_repair DiffRows içinde NetworkThrottlingIndex satırı bulunmalıydı.");
        Assert(brokenStatus.EngineeringNote.Contains("işlevsiz", StringComparison.OrdinalIgnoreCase)
            && !brokenStatus.EngineeringNote.Contains("bellek kilidi hatası", StringComparison.OrdinalIgnoreCase),
            $"IoPageLockLimit açıklaması dürüstleştirilmeliydi; gerçek={brokenStatus.EngineeringNote}");
    }

    private static void Test92_GlobalTimerResWin10NotApplicableAndHonestCopy()
    {
        var mod = new GlobalTimerResModule();
        var hwWin10 = CreateMockHardware(false, 1) with
        {
            OsInfo = new OsUptimeSnapshot("Windows 10 Pro (Build 19045)", TimeSpan.FromHours(1), "1 sa 0 dk", BuildNumber: 19045)
        };
        var stWin10 = mod.Inspect(hwWin10);
        Assert(stWin10.State == ModuleState.NotApplicable && stWin10.StateLabel == StateLabels.Gerekmez,
            $"global_timer_res Win10'da NotApplicable olmalıydı; gerçek={stWin10.State}");

        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test92_{Guid.NewGuid():N}");
        try
        {
            var applyWin10 = mod.Apply(hwWin10, new BackupManager(tempDir), isAdmin: true);
            Assert(!applyWin10.Success, "global_timer_res Apply Win10'da reddedilmeliydi.");
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }

        var hwWin11 = CreateMockHardware(false, 1) with
        {
            OsInfo = new OsUptimeSnapshot("Windows 11 Pro (Build 26100)", TimeSpan.FromHours(1), "1 sa 0 dk", BuildNumber: 26100)
        };
        var stWin11 = mod.Inspect(hwWin11);
        Assert(stWin11.State != ModuleState.NotApplicable
            && stWin11.ShortSummary.Contains("sistem geneline yayar", StringComparison.OrdinalIgnoreCase),
            $"global_timer_res Win11'de gerçekçi açıklama üretmeliydi; gerçek={stWin11.ShortSummary}");
    }

    private static void Test93_Win11AiPartialAclNoFalseDriftAndOsServicesErrorCheck()
    {
        // 1. win11_ai_widgets_brake: yalnızca DisableClickToDo ve DisableAIDataAnalysis yazılabilmiş (AllowNews ACL/UCPD ile atlanmış)
        var aiImprovable = new OptimizationModuleStatus(
            Id: OptimizationEngine.ModWin11AiWidgetsBrake, Title: "Win11 AI", Category: "Sistem",
            ShortSummary: "", EngineeringNote: "", State: ModuleState.Improvable, StateLabel: StateLabels.Uygulanabilir,
            RequiresAdmin: true, DiffRows: Array.Empty<SettingDiffRow>(), AffectedItems: Array.Empty<string>(),
            AutoRecommended: false, Tier: ModuleTier.Optional);

        var partialBackup = new List<RegistryBackupEntry>
        {
            new() { Hive = "HKLM", SubKey = @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", ValueName = "DisableClickToDo", Existed = false, SourceModuleId = OptimizationEngine.ModWin11AiWidgetsBrake },
            new() { Hive = "HKLM", SubKey = @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", ValueName = "DisableAIDataAnalysis", Existed = false, SourceModuleId = OptimizationEngine.ModWin11AiWidgetsBrake }
        };

        // Yazılan iki anahtar hâlâ hedefte (1) => sahte [DRIFT] YOK
        bool falseDrift = OptimizationEngine.EvaluateModuleDriftCore(
            aiImprovable,
            hasBackup: true,
            partialBackup,
            readRegDwordOverride: (_, _, name) => name is "DisableClickToDo" or "DisableAIDataAnalysis" ? 1 : null);
        Assert(!falseDrift, "Kısmi ACL/UCPD atlaması sonrası gerçekten yazılan anahtarlar hedefteyse sahte [DRIFT] üretilmemeliydi.");

        // Yazılan anahtarlardan biri (DisableClickToDo) 0'a dönmüşse => gerçek [DRIFT] VAR
        bool realDrift = OptimizationEngine.EvaluateModuleDriftCore(
            aiImprovable,
            hasBackup: true,
            partialBackup,
            readRegDwordOverride: (_, _, name) => name == "DisableClickToDo" ? 0 : 1);
        Assert(realDrift, "Gerçekten yazılmış bir anahtar hedeften saptığında gerçek [DRIFT] yakalanmalıydı.");

        // 2. os_services_faststartup: başarısız TrySetStartType yedeğe eklenmemeli, başarısız listesinde raporlanmalı
        var (applied, failed, backups) = OsServicesFastStartupModule.ApplyServiceTargetsCore(
            new[] { ("DiagTrack", ServiceNative.StartTypeDisabled), ("WerSvc", ServiceNative.StartTypeManual) },
            svc => new ServiceStartTypeBackupEntry { ServiceName = svc, Existed = true, OriginalStartType = 2, SourceModuleId = OptimizationEngine.ModOsServicesFastStartup },
            (svc, _, _) => svc == "DiagTrack" ? (true, "") : (false, "Access Denied"));
        Assert(applied.Count == 1 && applied[0] == "DiagTrack"
            && failed.Count == 1 && failed[0] == "WerSvc"
            && backups.Count == 1 && backups[0].ServiceName == "DiagTrack",
            "Başarısız servis yedeğe alınmamalı ve failed listesinde dönmeliydi.");

        // 3. Fallback revert tüm 4 servisi (DiagTrack, SysMain, WerSvc, InventorySvc) denetlemeli
        var revertedNames = new List<string>();
        var (restoredCount, failedRevert) = OsServicesFastStartupModule.RevertDefaultServicesCore(
            _ => true,
            (name, start) =>
            {
                revertedNames.Add($"{name}={start}");
                return (true, "");
            });
        Assert(restoredCount == 4 && failedRevert.Count == 0
            && revertedNames.Contains("WerSvc=3") && revertedNames.Contains("InventorySvc=3"),
            $"Fallback revert 4 servisi (WerSvc/InventorySvc dahil) geri yüklemeliydi; gerçek={string.Join(",", revertedNames)}");
    }

    private static void Test94_HybridGpuLaptopDgpuAudioInternalSpeakerAndPersonalImpact()
    {
        // 1. NVIDIA Overlay.exe hybrid_gpu_routing kaynağından çıkarılmış olmalı
        string? dir = AppContext.BaseDirectory;
        string? srcDir = null;
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir, "src", "TrueTick");
            if (File.Exists(Path.Combine(candidate, "TrueTick.csproj"))) { srcDir = candidate; break; }
            dir = Directory.GetParent(dir)?.FullName;
        }
        Assert(srcDir is not null, "src/TrueTick bulunamadı.");
        string hybridGpuSrc = File.ReadAllText(Path.Combine(srcDir!, "Services", "Modules", "HybridGpuRoutingModule.cs"));
        Assert(!hybridGpuSrc.Contains("NVIDIA Overlay.exe", StringComparison.OrdinalIgnoreCase),
            "NVIDIA Overlay.exe hybrid_gpu_routing hedef listesinden çıkarılmalıydı.");

        // 2. Birincil ekran dGPU'daysa laptopta da hybrid_gpu_routing Manuel olmalı
        var laptopDgpuPrimary = CreateMockHardware(false, 1) with
        {
            IsLaptop = true,
            IsHybridGpu = true,
            Displays = new[]
            {
                new DisplayDiagnostic(@"\\.\DISPLAY1", "DISPLAY1 (External)", 2560, 1440, 165, 165, IsPrimary: true, IsUnderclocked: false, IsInternal: false, AdapterName: "NVIDIA GeForce RTX 4070 Laptop GPU")
            }
        };
        var (autoLaptopDgpu, warnLaptopDgpu) = HybridGpuRoutingModule.EvaluateDesktopGuard(laptopDgpuPrimary);
        Assert(!autoLaptopDgpu && !string.IsNullOrWhiteSpace(warnLaptopDgpu),
            "Birincil ekranı dGPU'da olan laptopta hybrid_gpu_routing Manuel (AutoRecommended=false) olmalıydı.");

        var laptopIgpuPrimary = laptopDgpuPrimary with
        {
            Displays = new[]
            {
                new DisplayDiagnostic(@"\\.\DISPLAY1", "DISPLAY1 (Internal)", 2560, 1600, 165, 165, IsPrimary: true, IsUnderclocked: false, IsInternal: true, AdapterName: "Intel(R) UHD Graphics")
            }
        };
        var (autoLaptopIgpu, _) = HybridGpuRoutingModule.EvaluateDesktopGuard(laptopIgpuPrimary);
        Assert(autoLaptopIgpu, "Birincil ekranı iGPU'da olan laptopta hybrid_gpu_routing AutoRecommended=true olmalıydı.");

        // 3. audio_pure_stereo: laptop dahili hoparlörü Manuel, USB/3.5mm kulaklık Pakette; RequiresRebootForModule=true
        var internalSpeaker = new DefaultAudioEndpointInfo(
            "{11111111-1111-1111-1111-111111111111}", "Speakers (Realtek(R) Audio)", "48000 Hz / 24-bit Stereo", 0, "Fx",
            FormFactor: 1, EnumeratorName: "HDAUDIO");
        var stSpeakerLaptop = AudioPureStereoModule.EvaluateStatus(internalSpeaker, Array.Empty<string>(), isLaptop: true);
        Assert(!stSpeakerLaptop.AutoRecommended && stSpeakerLaptop.ConflictWarning is not null,
            "Laptop dahili hoparlöründe audio_pure_stereo AutoRecommended=false olmalıydı.");

        var usbHeadset = new DefaultAudioEndpointInfo(
            "{22222222-2222-2222-2222-222222222222}", "Headset Earphone (HyperX Cloud)", "48000 Hz / 16-bit Stereo", 0, "Fx",
            FormFactor: 5, EnumeratorName: "USB");
        var stUsbLaptop = AudioPureStereoModule.EvaluateStatus(usbHeadset, Array.Empty<string>(), isLaptop: true);
        Assert(stUsbLaptop.AutoRecommended, "USB kulaklıkta (ses yazılımı yokken) audio_pure_stereo AutoRecommended=true olmalıydı.");

        var analogHeadphone = new DefaultAudioEndpointInfo(
            "{33333333-3333-3333-3333-333333333333}", "Headphones (Realtek(R) Audio)", "48000 Hz / 24-bit Stereo", 0, "Fx",
            FormFactor: 3, EnumeratorName: "HDAUDIO");
        var stJackLaptop = AudioPureStereoModule.EvaluateStatus(analogHeadphone, Array.Empty<string>(), isLaptop: true);
        Assert(stJackLaptop.AutoRecommended, "3.5mm kulaklıkta (FormFactor=3) audio_pure_stereo AutoRecommended=true olmalıydı.");

        Assert(OptimizationEngine.RequiresRebootForModule(OptimizationEngine.ModAudioPureStereo),
            "audio_pure_stereo RequiresRebootForModule listesinde olmalıydı.");

        // 4. 10 Recommended modülün tamamı kendine özgü dürüst Personal impact metnine sahip olmalı (tek genel kalıp yok)
        string[] recommendedIds =
        {
            OptimizationEngine.ModWinGamePrioNet,
            OptimizationEngine.ModMouseRawPrecision,
            OptimizationEngine.ModNvmeApst,
            OptimizationEngine.ModUsbPowerGuard,
            OptimizationEngine.ModHybridCpuEpp,
            OptimizationEngine.ModGpuPresentationHygiene,
            OptimizationEngine.ModGameModeDvr,
            OptimizationEngine.ModHybridGpuRouting,
            OptimizationEngine.ModEthernetEeeGuard,
            OptimizationEngine.ModAudioPureStereo
        };
        var prevLang = LocalizationService.CurrentLanguage;
        try
        {
            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            var uniqueImpacts = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in recommendedIds)
            {
                var st = new OptimizationModuleStatus(
                    Id: id, Title: id, Category: "System", ShortSummary: "", EngineeringNote: "",
                    State: ModuleState.Improvable, StateLabel: StateLabels.Uygulanabilir,
                    RequiresAdmin: false, DiffRows: Array.Empty<SettingDiffRow>(), AffectedItems: Array.Empty<string>(),
                    AutoRecommended: true, Tier: ModuleTier.Recommended);
                var (_, body, _) = TrueTick.Views.ViewPresentationHelper.BuildPersonalImpactGuidance(st);
                Assert(uniqueImpacts.Add(body), $"Recommended modül '{id}' için benzersiz Personal impact metni tanımlanmalıydı.");
            }
            Assert(uniqueImpacts.Count == 10, "10 Recommended modülün tamamı kendine özgü Personal impact metni üretmeliydi.");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
        }
    }

    private static void Test95_SmbiosType3ChassisDesktopUpsAndLaptopGuards()
    {
        // Sentetik SMBIOS RSMB tamponu: 8 bayt başlık + Type 3 (uzunluk 9, ofs+5 = 0x83 => bit 7 lock + Desktop 3) + double-null
        byte[] desktopTable = new byte[8 + 9 + 2];
        desktopTable[8] = 3; // Type 3 (System Enclosure)
        desktopTable[9] = 9; // Length
        desktopTable[8 + 5] = 0x83; // Chassis Type 3 (Desktop) with lock bit 0x80 set
        byte? parsedDesktop = HardwareProbe.ParseSmbiosType3ChassisType(desktopTable);
        Assert(parsedDesktop == 3, $"SMBIOS Type 3 0x83 -> 3 ayrıştırılmalıydı; gerçek={parsedDesktop}");

        // Masaüstü (chassis 3) + USB UPS pil bayrağı (BatteryFlag=1, ACLineStatus=0) => Masaüstü (IsLaptop=false, IsOnBattery=false)
        var desktopWithUps = HardwareProbe.EvaluateDevicePowerState(
            chassisType: 3, powerStatusOk: true, acLineStatus: 0, batteryFlag: 1, systemStatusFlag: 0);
        Assert(!desktopWithUps.IsLaptop && !desktopWithUps.IsOnBattery && desktopWithUps.Label == "Masaüstü",
            $"USB UPS bağlı masaüstü Laptop sayılmamalıydı; gerçek={desktopWithUps}");

        // Laptop (chassis 10 = Notebook) pili sökük (BatteryFlag=128) => hâlâ Laptop (Prizde)
        var laptopNoBattery = HardwareProbe.EvaluateDevicePowerState(
            chassisType: 10, powerStatusOk: true, acLineStatus: 1, batteryFlag: 128, systemStatusFlag: 0);
        Assert(laptopNoBattery.IsLaptop && !laptopNoBattery.IsOnBattery && laptopNoBattery.Label == "Laptop (Prizde)",
            $"Pili sökük laptop (chassis 10) yine Laptop sayılmalıydı; gerçek={laptopNoBattery}");

        // Bilinmeyen / eksik SMBIOS Type 3 => mevcut GetSystemPowerStatus fallback'i
        var unknownWithBattery = HardwareProbe.EvaluateDevicePowerState(
            chassisType: null, powerStatusOk: true, acLineStatus: 0, batteryFlag: 1, systemStatusFlag: 0);
        Assert(unknownWithBattery.IsLaptop && unknownWithBattery.IsOnBattery,
            $"Bilinmeyen chassis + pil var => Laptop fallback çalışmalıydı; gerçek={unknownWithBattery}");

        var unknownNoBattery = HardwareProbe.EvaluateDevicePowerState(
            chassisType: 2, powerStatusOk: true, acLineStatus: 1, batteryFlag: 128, systemStatusFlag: 0);
        Assert(!unknownNoBattery.IsLaptop && unknownNoBattery.Label == "Masaüstü",
            $"Bilinmeyen chassis (2) + pil yok => Masaüstü fallback çalışmalıydı; gerçek={unknownNoBattery}");
    }

    private static void Test96_SystemHealthDismEnglishFlag()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTick_Test96_{Guid.NewGuid():N}");
        try
        {
            var runner = new MockSystemHealthRunner
            {
                Handler = (_, _, _, _) => Task.FromResult(new SystemHealthCommandResult(0, "No component store corruption detected.", false))
            };
            var svc = new SystemHealthService(runner);
            _ = svc.RunQuickCheckAsync(isAdmin: true).GetAwaiter().GetResult();
            _ = svc.RunRepairAsync(isAdmin: true, corruptionConfirmed: true, new BackupManager(Path.Combine(tempRoot, "Backups")),
                restorePointOverride: (_, _) => "OK").GetAwaiter().GetResult();

            var dismCalls = runner.Invocations.Where(i => i.FileName.EndsWith("dism.exe", StringComparison.OrdinalIgnoreCase)).ToList();
            Assert(dismCalls.Count == 2, $"2 DISM çağrısı bekleniyordu; gerçek={dismCalls.Count}");
            Assert(dismCalls.All(c => c.Args.Contains("/English", StringComparison.OrdinalIgnoreCase)),
                $"Tüm DISM çağrıları /English içermeliydi; gerçek={string.Join(" | ", dismCalls.Select(c => c.Args))}");
        }
        finally
        {
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    private static void Test97_Phase2EnFirstImpressionAndLiveLocalization()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        try
        {
            LocalizationService.SetLanguage(AppLanguage.En, persist: false);

            // [K2] "Temizle" -> "Clean" (asla "Cleanle" olmamalı)
            string cleanVal = ModuleLocalization.TranslateCommonValue("Temizle (42,5 MB, %60)");
            Assert(!cleanVal.Contains("Cleanle", StringComparison.OrdinalIgnoreCase)
                && cleanVal.Contains("Clean", StringComparison.Ordinal)
                && cleanVal.Contains("42.5 MB", StringComparison.Ordinal)
                && cleanVal.Contains("60%", StringComparison.Ordinal)
                && !cleanVal.Contains("%60", StringComparison.Ordinal),
                $"TranslateCommonValue Cleanle/%/ondalık düzeltmesi başarısız: '{cleanVal}'");

            string pctParen = ModuleLocalization.TranslateCommonValue("(%10)");
            Assert(pctParen == "(10%)", $"Parantez içi yüzde EN çevirisi hatalı: '{pctParen}'");

            // [K3] BriefingSummaryAttention çift (On Battery) tekrarı olmamalı
            string batSummary = Strings.BriefingSummaryAttention("Laptop (Pilde)", isOnBattery: true, ready: 6, total: 8);
            int firstIdx = batSummary.IndexOf("On Battery", StringComparison.OrdinalIgnoreCase);
            int lastIdx = batSummary.LastIndexOf("On Battery", StringComparison.OrdinalIgnoreCase);
            Assert(firstIdx >= 0 && firstIdx == lastIdx,
                $"BriefingSummaryAttention çift (On Battery) üretmemeliydi: '{batSummary}'");

            // [K5] Depolama kartı ve EN InvariantCulture nokta formatı
            string diskEn = Strings.OverviewDiskSpaceFormat(123.4, 953.8, 87);
            Assert(diskEn == "123.4 / 953.8 GB free (87% used)",
                $"OverviewDiskSpaceFormat EN hatalı: '{diskEn}'");
            string ramEn = ModuleLocalization.TranslateRamSummary(new MemorySnapshot(31.2, 12.5, 40, 1, 2, 5600, 32.0));
            Assert(ramEn == "32 GB (31.2 GB usable)", $"TranslateRamSummary EN noktalı olmalıydı: '{ramEn}'");
            string ramSlot1 = ModuleLocalization.TranslateRamSpeedSlots(new MemorySnapshot(31.2, 12.5, 40, 1, 2, 5600, 32.0));
            string ramSlot2 = ModuleLocalization.TranslateRamSpeedSlots(new MemorySnapshot(31.2, 12.5, 40, 2, 2, 5600, 32.0));
            Assert(ramSlot1.Contains("1 slot used", StringComparison.Ordinal) && ramSlot2.Contains("2 slots used", StringComparison.Ordinal),
                $"RAM slot tekil/çoğul hatalı: '{ramSlot1}' / '{ramSlot2}'");

            // [O1] Read-Only, Hz dialog, tekil/çoğul yardımcısı
            Assert(Strings.MsiReadOnlyBadge == "Read-Only", $"MsiReadOnlyBadge hatalı: '{Strings.MsiReadOnlyBadge}'");
            string hzBody = Strings.HzConfirmDialogBodyFormat("Monitor", 60, 144);
            Assert(hzBody.Contains("from 60 Hz to 144 Hz", StringComparison.Ordinal),
                $"HzConfirmDialogBodyFormat EN ok/to hatası: '{hzBody}'");
            Assert(Strings.PostActionImmediateFormat(1).Contains("1 change applied", StringComparison.Ordinal)
                && Strings.PostActionImmediateFormat(3).Contains("3 changes applied", StringComparison.Ordinal),
                "PostActionImmediateFormat tekil/çoğul hatalı.");
            Assert(Strings.StatusDriftCountFormat(1) == "1 setting changed"
                && Strings.StatusDriftCountFormat(2) == "2 settings changed",
                "StatusDriftCountFormat tekil/çoğul hatalı.");
            Assert(Strings.BriefingHeadlineAttention(1, 1) == "1 priority step for this PC"
                && Strings.BriefingHeadlineAttention(2, 2) == "2 priority steps for this PC",
                "BriefingHeadlineAttention tekil/çoğul hatalı.");

            // [O2] Dinamik SysMain EN notu + ModNetRscFlowControl tekrarlı NotNeeded alt satırı temizliği
            var sysMainExcluded = new OptimizationModuleStatus(
                OptimizationEngine.ModOsServicesFastStartup, "Hızlı Başlatma & Sistem Servisleri", "Sistem",
                "S", "C: diski SSD olarak doğrulanamadığı için SysMain güvenli şekilde hariç tutuldu.",
                ModuleState.Improvable, StateLabels.Uygulanabilir, true,
                Array.Empty<SettingDiffRow>(), Array.Empty<string>(), false, Tier: ModuleTier.Optional);
            var localizedOs = ModuleLocalization.LocalizeModuleStatus(sysMainExcluded);
            Assert(localizedOs.EngineeringNote.Contains("excluded", StringComparison.OrdinalIgnoreCase),
                $"EN SysMain dinamik HDD/unverified notu eksik: '{localizedOs.EngineeringNote}'");

            var netRscNa = new OptimizationModuleStatus(
                OptimizationEngine.ModNetRscFlowControl, "Ağ Paket Birleştirme Kapalı", "Ağ",
                "Aktif ağ sürücüsü paket birleştirme ayarını sunmuyor.", "E",
                ModuleState.NotApplicable, StateLabels.Gerekmez, true,
                Array.Empty<SettingDiffRow>(), Array.Empty<string>(), false, Tier: ModuleTier.Optional);
            var netRscAdvice = AdvisorEngine.ClassifyModule(netRscNa);
            Assert(netRscAdvice.Kind == ModuleAdviceKind.NotNeeded && string.IsNullOrEmpty(netRscAdvice.NotNeededReason),
                $"ModNetRscFlowControl NotNeeded tekrarlı alt satırı boş olmalıydı; gerçek='{netRscAdvice.NotNeededReason}'");

            // [O3] StartupAuditorService ham TR anahtar saklayıp canlı çevirmeli + HardwareProbe canlı çeviri
            var (crit, rawReason) = StartupAuditorService.ClassifyCriticality("RealtekAudio", @"C:\Program Files\Realtek\rtkaud.exe");
            Assert(crit == StartupCriticality.Critical && rawReason == "Ses sürücü yardımcısı",
                $"ClassifyCriticality ham TR anahtar saklamalıydı; gerçek='{rawReason}'");
            Assert(StartupAuditorService.LocalizeCriticalReason(rawReason) == "Audio driver helper",
                "Canlı EN çeviride CriticalReason İngilizceye dönmeliydi.");

            Assert(ModuleLocalization.TranslateDisplayFriendlyName("DISPLAY1 (Dahili Ekran)") == "DISPLAY1 (Internal Display)",
                "Dahili Ekran canlı EN çevirisi başarısız.");
            Assert(ModuleLocalization.FormatNetworkLinkSpeed(new NetworkSnapshot(true, "Wi-Fi", "Mock", "1,2 Gbps", LinkSpeedBps: 1_200_000_000)) == "1.2 Gbps",
                "Ağ hızı EN noktalı biçimlendirme başarısız.");

            // [O3] NativeAudioHelper iki dilli hata metni
            bool caughtEn = false;
            try { NativeAudioHelper.SetDwordWithBackupRestore(@"SOFTWARE\Invalid\Path", "Val", 1); }
            catch (ArgumentException ex) { caughtEn = ex.Message.Contains("Disallowed audio registry path", StringComparison.Ordinal); }
            Assert(caughtEn, "NativeAudioHelper EN modda İngilizce hata metni döndürmeliydi.");

            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            Assert(Strings.OverviewDiskSpaceFormat(123.4, 953.8, 87) == "123,4 / 953,8 GB boş (%87 dolu)",
                $"OverviewDiskSpaceFormat TR hatalı: '{Strings.OverviewDiskSpaceFormat(123.4, 953.8, 87)}'");
            Assert(StartupAuditorService.LocalizeCriticalReason(rawReason) == "Ses sürücü yardımcısı",
                "TR'ye geri dönünce CriticalReason Türkçe olmalıydı.");
            Assert(StartupAuditorService.LocalizeScheduledTaskStatus("Ready") == "Hazır",
                "TR modda Ready -> Hazır çevrilmeliydi.");
            Assert(PowerNative.LocalizePowerSchemeName(PowerNative.SchemeBalancedGuid, "Balanced") == "Dengeli",
                "TR modda Balanced GUID -> Dengeli olmalıydı.");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
        }
    }

    private static void Test98_Phase2D3cd4NotApplicableTagAndDdr5ExpoInfo()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test98_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var engine = new OptimizationEngine(new BackupManager(tempDir), ElevationContext.StandardUser());

            // 1. D3CD4: NotApplicable modülde [Manuel] / [Manual] soneki ASLA eklenmemeli
            var hwDesktopDdr5 = CreateMockHardware(isHetero: false, efficiencyClassCount: 1) with
            {
                IsLaptop = false,
                DeviceTypeLabel = "Masaüstü",
                Memory = new MemorySnapshot(31.2, 10.0, 32, 2, 4, 4800, 32, IsLpddrOrSoldered: false)
            };

            var naRecModule = new OptimizationModuleStatus(
                Id: OptimizationEngine.ModHybridCpuEpp,
                Title: "Hibrit İşlemci Dengesi",
                Category: "Sistem",
                ShortSummary: "Tek tip CPU.",
                EngineeringNote: "E",
                State: ModuleState.NotApplicable,
                StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: true,
                DiffRows: Array.Empty<SettingDiffRow>(),
                AffectedItems: Array.Empty<string>(),
                AutoRecommended: false,
                Tier: ModuleTier.Recommended);

            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            string trReport = engine.BuildDiagnosticMarkdownReport(hwDesktopDdr5, new[] { naRecModule });
            Assert(!trReport.Contains("Gerekmez [Manuel]", StringComparison.Ordinal),
                "TR raporda 'Gerekmez [Manuel]' soneki üretilmemeliydi.");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            var enNaRec = ModuleLocalization.LocalizeModuleStatus(naRecModule);
            string enReport = engine.BuildDiagnosticMarkdownReport(hwDesktopDdr5, new[] { enNaRec });
            Assert(!enReport.Contains("Not Needed [Manual]", StringComparison.Ordinal),
                "EN raporda 'Not Needed [Manual]' soneki üretilmemeliydi.");

            // 2. D3CD4: Masaüstü DDR5 4800 MT/s -> [Info] EXPO/XMP kontrolü; laptop/LPDDR'de false positive yok
            var desktopFindings = HardwareProbe.BuildSmartFindings(hwDesktopDdr5, autoImprovableCount: 0);
            var expoFinding = desktopFindings.FirstOrDefault(f => f.Key == "ram_ddr5_jedec_4800");
            Assert(expoFinding is not null && expoFinding.Severity == "Info",
                "Masaüstü DDR5 4800 MT/s sistemde 'ram_ddr5_jedec_4800' [Info] bulgusu üretilmeliydi.");
            Assert(ModuleLocalization.TranslateSmartFindingTitle(expoFinding!).Contains("4800 MT/s", StringComparison.Ordinal)
                && ModuleLocalization.TranslateSmartFindingDetail(expoFinding!).Contains("XMP/EXPO", StringComparison.Ordinal),
                "ram_ddr5_jedec_4800 EN çevirisi eksik.");

            var laptopDdr5 = hwDesktopDdr5 with { IsLaptop = true, DeviceTypeLabel = "Laptop (Prizde)" };
            Assert(!HardwareProbe.BuildSmartFindings(laptopDdr5, 0).Any(f => f.Key == "ram_ddr5_jedec_4800"),
                "Laptop DDR5 4800 MT/s sistemde EXPO uyarısı üretilmemeliydi.");

            var desktopLpddr = hwDesktopDdr5 with
            {
                Memory = hwDesktopDdr5.Memory with { IsLpddrOrSoldered = true }
            };
            Assert(!HardwareProbe.BuildSmartFindings(desktopLpddr, 0).Any(f => f.Key == "ram_ddr5_jedec_4800"),
                "Lehimli/LPDDR bellekte EXPO uyarısı üretilmemeliydi.");

            var desktopExpoOn = hwDesktopDdr5 with
            {
                Memory = hwDesktopDdr5.Memory with { SpeedMTs = 6000 }
            };
            Assert(!HardwareProbe.BuildSmartFindings(desktopExpoOn, 0).Any(f => f.Key == "ram_ddr5_jedec_4800"),
                "6000 MT/s DDR5 sistemde EXPO uyarısı üretilmemeliydi.");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test99_Phase2XamlWrappingAndOverflowGuards()
    {
        string? dir = AppContext.BaseDirectory;
        string? srcDir = null;
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir, "src", "TrueTick");
            if (File.Exists(Path.Combine(candidate, "TrueTick.csproj")))
            {
                srcDir = candidate;
                break;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        Assert(srcDir is not null, "src/TrueTick bulunamadı.");

        string optXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "OptimizationsView.xaml"));
        int toggleIdx = optXaml.IndexOf("x:Name=\"BtnToggleNotNeeded\"", StringComparison.Ordinal);
        Assert(toggleIdx >= 0 && optXaml.Substring(toggleIdx, 260).Contains("HorizontalContentAlignment=\"Stretch\"", StringComparison.Ordinal),
            "OptimizationsView BtnToggleNotNeeded HorizontalContentAlignment='Stretch' olmalıydı.");

        string maintXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "MaintenanceView.xaml"));
        int rpIdx = maintXaml.IndexOf("x:Name=\"TxtHealthRestorePointNote\"", StringComparison.Ordinal);
        Assert(rpIdx >= 0 && maintXaml.Substring(rpIdx, 260).Contains("TextWrapping=\"Wrap\"", StringComparison.Ordinal),
            "MaintenanceView TxtHealthRestorePointNote TextWrapping='Wrap' içermeliydi.");

        string mainXaml = File.ReadAllText(Path.Combine(srcDir!, "MainWindow.xaml"));
        int proofNoChgIdx = mainXaml.IndexOf("x:Name=\"TxtProofNoChanges\"", StringComparison.Ordinal);
        Assert(proofNoChgIdx >= 0 && mainXaml.Substring(proofNoChgIdx, 450).Contains("TextWrapping=\"Wrap\"", StringComparison.Ordinal),
            "MainWindow TxtProofNoChanges TextWrapping='Wrap' içermeliydi.");
        int detailDiffIdx = mainXaml.IndexOf("x:Name=\"LstDetailDiffRows\"", StringComparison.Ordinal);
        Assert(detailDiffIdx >= 0 && mainXaml.Substring(detailDiffIdx, 2400).Contains("<WrapPanel Grid.Column=\"1\"", StringComparison.Ordinal),
            "MainWindow DetailModal DiffRows Grid + WrapPanel kullanmalıydı.");

        string backupsXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "BackupsView.xaml"));
        int backupDiffIdx = backupsXaml.IndexOf("x:Name=\"LstBackupDiffGroups\"", StringComparison.Ordinal);
        Assert(backupDiffIdx >= 0 && backupsXaml.Contains("Width=\"1.35*\"", StringComparison.Ordinal)
            && backupsXaml.Contains("<GridSplitter", StringComparison.Ordinal),
            "BackupsView GridSplitter ve LstBackupDiffGroups orantılı genişlik kullanmalıydı.");

        int gamesIdx = optXaml.IndexOf("x:Name=\"LstInstalledGames\"", StringComparison.Ordinal);
        Assert(gamesIdx >= 0
            && optXaml.Substring(gamesIdx).Contains("ToolTip=\"{Binding Title}\"", StringComparison.Ordinal)
            && optXaml.Substring(gamesIdx).Contains("TextTrimming=\"CharacterEllipsis\"", StringComparison.Ordinal),
            "OptimizationsView LstInstalledGames oyun adı CharacterEllipsis/ToolTip koruması içermeliydi.");

        string diagXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "DiagnosticsView.xaml"));
        Assert(diagXaml.Contains("x:Name=\"SparklineTimerJitter\"", StringComparison.Ordinal)
            && diagXaml.Contains("<VirtualizingStackPanel/>", StringComparison.Ordinal),
            "DiagnosticsView Polyline sparkline ve sanallaştırma içermeliydi.");

        string overviewXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "OverviewView.xaml"));
        int prioIdx = overviewXaml.IndexOf("x:Name=\"LstPriorityActions\"", StringComparison.Ordinal);
        int prioEnd = prioIdx >= 0 ? overviewXaml.IndexOf("</ItemsControl>", prioIdx, StringComparison.Ordinal) : -1;
        string prioBlock = prioIdx >= 0 && prioEnd > prioIdx ? overviewXaml[prioIdx..prioEnd] : string.Empty;
        Assert(prioBlock.Contains("<ColumnDefinition Width=\"Auto\"/>", StringComparison.Ordinal)
            && prioBlock.Contains("<ColumnDefinition Width=\"*\"/>", StringComparison.Ordinal),
            "OverviewView LstPriorityActions 2 sütunlu Grid (Auto + *) kullanmalıydı.");
    }

    private sealed class MockFaultIsolationModule : IOptimizationModule
    {
        private readonly Func<OptimizationBackup?, List<string>?, OperationResult> _onApply;

        public MockFaultIsolationModule(
            string id,
            string title,
            Func<OptimizationBackup?, List<string>?, OperationResult> onApply,
            bool requiresAdmin = false)
        {
            Id = id;
            Title = title;
            RequiresAdmin = requiresAdmin;
            _onApply = onApply;
        }

        public string Id { get; }
        public string Title { get; }
        public string Category => "Sistem";
        public ModuleTier Tier => ModuleTier.Recommended;
        public bool RequiresAdmin { get; }
        public string IconGlyph => "\uE945";
        public int ApplyCallCount { get; private set; }

        public OptimizationModuleStatus Inspect(HardwareSnapshot hw) =>
            new(
                Id: Id,
                Title: Title,
                Category: Category,
                ShortSummary: "Mock özet",
                EngineeringNote: "Mock not",
                State: ModuleState.Improvable,
                StateLabel: StateLabels.Uygulanabilir,
                RequiresAdmin: RequiresAdmin,
                DiffRows: Array.Empty<SettingDiffRow>(),
                AffectedItems: Array.Empty<string>(),
                AutoRecommended: true,
                Tier: Tier);

        public OperationResult Apply(
            HardwareSnapshot hw,
            BackupManager backupManager,
            bool isAdmin,
            OptimizationBackup? bundleBackup = null,
            List<string>? proofLines = null)
        {
            ApplyCallCount++;
            return _onApply(bundleBackup, proofLines);
        }

        public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin) =>
            throw new InvalidOperationException("Simulated Revert exception");
    }

    private static void Test100_BundleFaultIsolationAndPartialBackupIntegrity()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test100_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);
            var hw = CreateMockHardware(isHetero: true, efficiencyClassCount: 2);

            static void AppendMockBackupEntry(OptimizationBackup? bundle, string moduleId, string valueName)
            {
                bundle?.RegistryEntries.Add(new RegistryBackupEntry
                {
                    Hive = "HKCU",
                    SubKey = @"Software\TrueTickMock",
                    ValueName = valueName,
                    Existed = true,
                    Kind = "DWord",
                    DWordValue = 1,
                    SourceModuleId = moduleId
                });
            }

            var mod1 = new MockFaultIsolationModule("win_game_prio_net", "Mod 1", (bundle, proof) =>
            {
                AppendMockBackupEntry(bundle, "win_game_prio_net", "Key1");
                proof?.Add("Mod1 OK");
                return new OperationResult(true, "Mod1 uygulandı");
            });

            var mod2Throws = new MockFaultIsolationModule("hybrid_cpu_epp", "Mod 2 Patlayan", (bundle, _) =>
            {
                AppendMockBackupEntry(bundle, "hybrid_cpu_epp", "PartialBeforeThrow");
                throw new UnauthorizedAccessException("Simulated PowerSchemes ACL denied");
            });

            var mod3 = new MockFaultIsolationModule("game_mode_dvr", "Mod 3", (bundle, proof) =>
            {
                AppendMockBackupEntry(bundle, "game_mode_dvr", "Key3");
                proof?.Add("Mod3 OK");
                return new OperationResult(true, "Mod3 uygulandı");
            });

            var engine = new OptimizationEngine(bm, new IOptimizationModule[] { mod1, mod2Throws, mod3 }, ElevationContext.StandardUser() with { IsAdministrator = true });

            // 1. ApplyRecommended: ortadaki modül exception atsa bile 3. modül çalışmalı ve 1+2(kısmi)+3 yedekleri diske yazılmalı
            var recRes = engine.ApplyRecommended(hw);
            Assert(!recRes.Success, "Bir modül hata verdiğinde ApplyRecommended kısmi uyarı için Success=false dönmeliydi.");
            Assert(mod1.ApplyCallCount == 1 && mod2Throws.ApplyCallCount == 1 && mod3.ApplyCallCount == 1,
                $"Ortadaki exception sonraki modülleri kesmemeliydi; çağrılar={mod1.ApplyCallCount}/{mod2Throws.ApplyCallCount}/{mod3.ApplyCallCount}");
            Assert(!string.IsNullOrWhiteSpace(recRes.BackupFilePath) && File.Exists(recRes.BackupFilePath),
                "Kısmi başarıda bundleBackup mutlaka diske kaydedilmeliydi.");

            var savedBundle = JsonSerializer.Deserialize<OptimizationBackup>(File.ReadAllText(recRes.BackupFilePath!));
            Assert(savedBundle is not null && savedBundle.RegistryEntries.Count == 3,
                $"Kaydedilen paket yedeği mod1, mod2 kısmi ve mod3 kayıtlarını içermeliydi; gerçek={savedBundle?.RegistryEntries.Count}");

            // 2. RepairDriftedModules: ortadaki exception onarımı yarıda kesmemeli ve yedeği kaydetmeli
            var driftedStatuses = new[]
            {
                mod1.Inspect(hw) with { HasBackup = true, IsDrifted = true },
                mod2Throws.Inspect(hw) with { HasBackup = true, IsDrifted = true },
                mod3.Inspect(hw) with { HasBackup = true, IsDrifted = true }
            };
            var driftRes = engine.RepairDriftedModules(hw, driftedStatuses);
            Assert(driftRes.Success && mod3.ApplyCallCount == 2 && !string.IsNullOrWhiteSpace(driftRes.BackupFilePath) && File.Exists(driftRes.BackupFilePath!),
                $"RepairDriftedModules ortadaki hataya rağmen mod3'ü onarmalı ve yedeği diske yazmalıydı; msg={driftRes.Message}");

            // 3. ApplyProfile + tekil Apply/Revert yakalanmamış exception fırlatmamalı
            var profile = ProfileManager.CreateFromModules(new[] { "win_game_prio_net", "hybrid_cpu_epp", "game_mode_dvr" }, "TestFaultProfile");
            var profRes = engine.ApplyProfile(profile, hw);
            Assert(mod3.ApplyCallCount == 3 && !string.IsNullOrWhiteSpace(profRes.BackupFilePath) && File.Exists(profRes.BackupFilePath!),
                "ApplyProfile ortadaki hataya rağmen sonraki modülü çalıştırmalı ve yedeği kaydetmeliydi.");

            var singleThrowApply = engine.Apply("hybrid_cpu_epp", hw);
            Assert(!singleThrowApply.Success, "Tekil Apply exception'ı yakalayıp OperationResult(false) döndürmeliydi.");

            var singleThrowRevert = engine.Revert("win_game_prio_net", hw);
            Assert(!singleThrowRevert.Success, "Tekil Revert exception'ı yakalayıp OperationResult(false) döndürmeliydi.");
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test101_AdminUnauthorizedNoFalseUacAndPerEntryRestoreIsolation()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test101_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);

            // 1. isAdmin == true iken UnauthorizedAccessException -> RequiresElevation == false (TR & EN temiz)
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            var adminDeniedTr = ModuleHelpers.FromUnauthorizedAccess(isAdmin: true, new UnauthorizedAccessException("ACL denied"));
            Assert(!adminDeniedTr.Success && !adminDeniedTr.RequiresElevation,
                "isAdmin=true iken UnauthorizedAccessException asla RequiresElevation=true döndürmemeliydi.");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            var adminDeniedEn = ModuleHelpers.FromUnauthorizedAccess(isAdmin: true, new UnauthorizedAccessException("ACL denied"));
            Assert(!adminDeniedEn.Success && !adminDeniedEn.RequiresElevation
                && adminDeniedEn.Message.Contains("Protected Windows registry key", StringComparison.Ordinal),
                $"EN modda korumalı anahtar mesajı dönmeliydi; gerçek='{adminDeniedEn.Message}'");

            var stdDenied = ModuleHelpers.FromUnauthorizedAccess(isAdmin: false, new UnauthorizedAccessException("Need UAC"));
            Assert(!stdDenied.Success && stdDenied.RequiresElevation,
                "isAdmin=false iken RequiresElevation=true korunmalıydı.");

            // 2. BackupManager.RestoreBackup girdi bazlı hata izolasyonu:
            // 1. kayıt ACL hatası fırlatsa bile 2. kayıt, servis ve JSON dosyası yine geri yüklenmeli ve isAdmin=true iken RequiresElevation=false dönmeli!
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            string jsonTarget = Path.Combine(tempDir, "spotify_prefs_mock.txt");
            File.WriteAllText(jsonTarget, "ui.hardware_acceleration=true");

            var mixedBackup = new OptimizationBackup
            {
                ModuleId = "recommended_bundle",
                ModuleTitle = "Önerilenler Paketi (2 modül)",
                RequiresAdmin = true,
                RegistryEntries = new List<RegistryBackupEntry>
                {
                    new()
                    {
                        Hive = "HKLM",
                        SubKey = PowerNative.PowerSchemesSubKey,
                        ValueName = PowerNative.ActiveOverlayAcValueName,
                        Existed = true,
                        Kind = "String",
                        StringValue = PowerNative.OverlayBestPowerEfficiencyGuid,
                        SourceModuleId = OptimizationEngine.ModHybridCpuEpp
                    },
                    new()
                    {
                        Hive = "HKCU",
                        SubKey = @"Control Panel\Mouse",
                        ValueName = "MouseSpeed",
                        Existed = true,
                        Kind = "String",
                        StringValue = "1",
                        SourceModuleId = OptimizationEngine.ModMouseRawPrecision
                    }
                },
                ServiceEntries = new List<ServiceStartTypeBackupEntry>
                {
                    new() { ServiceName = "MockSvc", Existed = true, OriginalStartType = 2, SourceModuleId = OptimizationEngine.ModOsServicesFastStartup }
                },
                JsonFileEntries = new List<JsonFileBackupEntry>
                {
                    new() { FilePath = jsonTarget, Existed = true, OriginalContent = "ui.hardware_acceleration=false", SourceModuleId = OptimizationEngine.ModHybridGpuRouting }
                }
            };
            bm.SaveBackup(mixedBackup);

            var restoredRegNames = new List<string>();
            bool mouseSynced = false;
            bool serviceRestored = false;

            var restoreRes = bm.RestoreBackupForTest(
                mixedBackup,
                isAdmin: true,
                isCrossAccountElevation: false,
                serviceExistsOverride: _ => true,
                setServiceStartTypeOverride: (_, _) =>
                {
                    serviceRestored = true;
                    return (true, string.Empty);
                },
                syncMouseOverride: () => mouseSynced = true,
                writeRegistryEntryOverride: entry =>
                {
                    if (string.Equals(entry.ValueName, PowerNative.ActiveOverlayAcValueName, StringComparison.OrdinalIgnoreCase))
                        throw new UnauthorizedAccessException("PowerSchemes SYSTEM-only key");
                    restoredRegNames.Add(entry.ValueName);
                });

            Assert(!restoreRes.Success && !restoreRes.RequiresElevation,
                $"Kısmi kilitli geri yüklemede isAdmin=true iken Success=false ve RequiresElevation=false dönmeliydi; msg={restoreRes.Message}");
            Assert(restoredRegNames.Count == 1 && restoredRegNames[0] == "MouseSpeed" && mouseSynced,
                "İlk kayıt patlasa bile ikinci kayıt (MouseSpeed) ve SPI_SETMOUSE senkronu çalışmalıydı.");
            Assert(serviceRestored, "İlk kayıt patlasa bile servis geri yüklemesi kesilmemeliydi.");
            Assert(File.ReadAllText(jsonTarget) == "ui.hardware_acceleration=false",
                "İlk kayıt patlasa bile JSON/yapılandırma dosyası geri yüklenmeliydi.");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test102_HybridCpuEppBatteryOverlaySafetyNoPowerSchemesWriteAndNoFalseDrift()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test102_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);
            var mod = new HybridCpuEppModule();

            // P1-1: Desteklenmeyen güç GUID hata kodları (2 ve 4312)
            Assert(PowerNative.IsUnsupportedPowerSettingError(PowerNative.ErrorFileNotFound)
                && PowerNative.IsUnsupportedPowerSettingError(PowerNative.ErrorObjectNotFound)
                && !PowerNative.IsUnsupportedPowerSettingError(0),
                "ERROR_FILE_NOT_FOUND (2) ve ERROR_OBJECT_NOT_FOUND (4312) desteklenmeyen GUID hatası olarak tanınmalıydı.");

            // LBF39 senaryosu: Hibrit 2-tier laptop, PİLDE (IsOnBattery=true) ve ActiveOverlayAcPowerScheme verimlilik kilidinde
            var batteryHw = CreateMockHardware(isHetero: true, efficiencyClassCount: 2) with
            {
                IsLaptop = true,
                IsOnBattery = true,
                DeviceTypeLabel = "Dizüstü (Pilde)",
                ActiveOverlayAcPowerScheme = PowerNative.OverlayBestPowerEfficiencyGuid
            };

            var writtenSettings = new Dictionary<Guid, int>();
            int overlaySetCallCount = 0;
            bool schemeReactivated = false;
            var bundle = new OptimizationBackup { ModuleId = "recommended_bundle", ModuleTitle = "Bundle" };
            var proof = new List<string>();

            var applyBatteryRes = mod.ApplyCore(
                batteryHw,
                bm,
                isAdmin: true,
                bundleBackup: bundle,
                proofLines: proof,
                resolveScheme: _ => PowerNative.SchemeBalancedGuid,
                readPowerAc: (_, _, setting) =>
                {
                    if (setting == PowerNative.PerfEpp) return 50;
                    if (setting == PowerNative.PerfEpp1) return 50;
                    if (setting == PowerNative.LatencyHintEpp1) return 50;
                    if (setting == PowerNative.LatencyHintPerf1) return 0;
                    return null;
                },
                writePowerAc: (_, _, setting, val) =>
                {
                    writtenSettings[setting] = val;
                    return true;
                },
                reactivateScheme: _ => schemeReactivated = true,
                readOverlayAc: () => PowerNative.OverlayBestPowerEfficiencyGuid,
                trySetOverlayScheme: _ =>
                {
                    overlaySetCallCount++;
                    return true;
                });

            Assert(applyBatteryRes.Success && schemeReactivated,
                $"Pilde HybridCpuEpp.ApplyCore başarılı olmalıydı; msg={applyBatteryRes.Message}");
            Assert(overlaySetCallCount == 0,
                "Pilde çalışırken DC pil katmanını bozmamak için PowerSetActiveOverlayScheme ASLA çağrılmamalıydı.");
            Assert(bundle.RegistryEntries.Count == 0 && bundle.PowerCfgEntries.Count == 4,
                $"PowerSchemes RegistryEntries yedeği/yazımı kesinlikle olmamalı, yalnız 4 PowerCfg kaydı olmalıydı; reg={bundle.RegistryEntries.Count}, pwr={bundle.PowerCfgEntries.Count}");
            Assert(writtenSettings[PowerNative.PerfEpp] == 60
                && writtenSettings[PowerNative.PerfEpp1] == 20
                && writtenSettings[PowerNative.LatencyHintEpp1] == 0
                && writtenSettings[PowerNative.LatencyHintPerf1] == 100,
                "4 AC EPP/LatencyHint değeri eksiksiz yazılmalıydı.");

            bm.SaveBackup(bundle);

            // Uygulama sonrası ActiveOverlayAcPowerScheme hâlâ 961cc777 kilitli kalsa bile optimal=true ve sahte [DRIFT]=false olmalı!
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            var postStatusTr = HybridCpuEppModule.EvaluateStatus(
                batteryHw,
                epp0: 60,
                epp1: 20,
                latEpp1: 0,
                latPerf1: 100,
                overlayAc: PowerNative.OverlayBestPowerEfficiencyGuid);
            Assert(postStatusTr.State == ModuleState.Optimal,
                "4 powrprof AC ayarı tam iken kilitli overlay yüzünden modül Improvable kalmamalıydı.");
            Assert(!OptimizationEngine.EvaluateModuleDrift(postStatusTr, hasBackup: true, bm),
                "Kilitli overlay altında sahte [DRIFT] üretilmemeliydi.");
            Assert(!string.IsNullOrWhiteSpace(postStatusTr.ConflictWarning)
                && postStatusTr.ConflictWarning.Contains("Dengeli", StringComparison.Ordinal),
                $"TR ConflictWarning kullanıcıyı prizde Dengeli seçmeye yönlendirmeliydi; gerçek='{postStatusTr.ConflictWarning}'");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            var postStatusEn = ModuleLocalization.LocalizeModuleStatus(postStatusTr);
            Assert(!string.IsNullOrWhiteSpace(postStatusEn.ConflictWarning)
                && postStatusEn.ConflictWarning.Contains("Balanced", StringComparison.Ordinal)
                && !postStatusEn.ConflictWarning.Contains("Dengeli", StringComparison.Ordinal),
                $"EN ConflictWarning temiz İngilizce olmalıydı; gerçek='{postStatusEn.ConflictWarning}'");

            // Prizde (!IsOnBattery) ise TrySetActiveOverlayScheme(Guid.Empty) en-iyi-çaba çağrılmalı
            var acHw = batteryHw with { IsOnBattery = false, DeviceTypeLabel = "Dizüstü (Prizde)" };
            Guid? passedGuid = null;
            var applyAcLockedRes = mod.ApplyCore(
                acHw,
                bm,
                isAdmin: true,
                bundleBackup: null,
                proofLines: null,
                resolveScheme: _ => PowerNative.SchemeBalancedGuid,
                readPowerAc: (_, _, _) => 50,
                writePowerAc: (_, _, _, _) => true,
                reactivateScheme: _ => { },
                readOverlayAc: () => PowerNative.OverlayBestPowerEfficiencyGuid,
                trySetOverlayScheme: g =>
                {
                    passedGuid = g;
                    return false; // OEM/sistem tarafından kilitli senaryo
                });
            Assert(applyAcLockedRes.Success && passedGuid == Guid.Empty,
                "Prizdeyken TrySetActiveOverlayScheme(Guid.Empty) çağrılmalı ve başarısız olsa bile EPP yazımı korunmalıydı.");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test103_SafeTempCleanupRootDirectoryPruningCacheAndBudgetCap()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string rootDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test103_{Guid.NewGuid():N}");
        string fakeTemp = Path.Combine(rootDir, "Temp");
        string fakeCrash = Path.Combine(rootDir, "CrashDumps");
        string fakeBaseDir = @"C:\Program Files\TrueTick\";
        try
        {
            SafeTempCleanupModule.ClearSessionLockedFilesForTest();
            Directory.CreateDirectory(fakeTemp);
            Directory.CreateDirectory(fakeCrash);

            // Dışlanan alt klasörler (köklerinde budanmalı, alt ağaçlarına hiç inilmemeli)
            string excludedDotNetNested = Path.Combine(fakeTemp, ".net", "bundle_abc", "deep");
            string excludedShadowPlayNested = Path.Combine(fakeTemp, "ShadowPlay", "clips", "sub");
            string excludedDxCacheNested = Path.Combine(fakeTemp, "NVIDIA", "DXCache", "shaders");
            Directory.CreateDirectory(excludedDotNetNested);
            Directory.CreateDirectory(excludedShadowPlayNested);
            Directory.CreateDirectory(excludedDxCacheNested);
            File.WriteAllBytes(Path.Combine(excludedDotNetNested, "hostfxr.dll"), new byte[2048]);
            File.WriteAllBytes(Path.Combine(excludedShadowPlayNested, "clip.mp4"), new byte[2048]);
            File.WriteAllBytes(Path.Combine(excludedDxCacheNested, "shader.bin"), new byte[2048]);

            // Temizlenebilir alt klasör (12 dosya)
            string cleanSub = Path.Combine(fakeTemp, "app_logs");
            Directory.CreateDirectory(cleanSub);
            for (int i = 0; i < 12; i++)
                File.WriteAllBytes(Path.Combine(cleanSub, $"log_{i}.tmp"), new byte[1024]);

            // 1. Dizin kökü budama doğrulaması: yalnız fakeTemp + cleanSub ziyaret edilmeli (VisitedDirectories == 2)
            var fullMeas = SafeTempCleanupModule.MeasureFolderWithBudget(
                fakeTemp,
                maxFiles: 1000,
                maxElapsedMs: 5000,
                activeBaseDirectory: fakeBaseDir);
            Assert(fullMeas.FileCount == 12 && !fullMeas.IsTruncated && fullMeas.VisitedDirectories == 2,
                $"Dışlanan klasörler kökünde budanmalıydı (beklenen 12 dosya, 2 dizin); gerçek={fullMeas}");

            // 2. Tavan bütçesi (maxFiles: 5) -> 5 dosyada durmalı, IsTruncated=true ve <5 MB olsa bile Improvable olmalı
            var cappedMeas = SafeTempCleanupModule.MeasureFolderWithBudget(
                fakeTemp,
                maxFiles: 5,
                maxElapsedMs: 5000,
                activeBaseDirectory: fakeBaseDir);
            Assert(cappedMeas.FileCount == 5 && cappedMeas.IsTruncated,
                $"Dosya bütçesi aşıldığında IsTruncated=true olmalıydı; gerçek={cappedMeas}");

            var mod = new SafeTempCleanupModule();
            var cappedStatus = mod.InspectFoldersCore(fakeTemp, fakeCrash, useCache: false, maxFiles: 5, maxElapsedMs: 5000, activeBaseDirectory: fakeBaseDir);
            Assert(cappedStatus.State == ModuleState.Improvable,
                "Tavan bütçesi aşılan (truncated) Temp taraması küçük boyutta bile Improvable olmalıydı.");

            // 25.000+ (TR) / 25,000+ (EN) biçimlendirme doğrulaması
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            var status25kTr = mod.BuildStatusFromMeasurements(
                new SafeTempCleanupModule.FolderMeasurement(25_000, 150L * 1024 * 1024, 0, IsTruncated: true),
                new SafeTempCleanupModule.FolderMeasurement(0, 0, 0, IsTruncated: false));
            Assert(status25kTr.State == ModuleState.Improvable
                && status25kTr.DiffRows[0].CurrentValue.Contains("25.000+ dosya", StringComparison.Ordinal)
                && status25kTr.ShortSummary.Contains("25.000+", StringComparison.Ordinal),
                $"TR 25.000+ gösterimi hatalı: row='{status25kTr.DiffRows[0].CurrentValue}', summary='{status25kTr.ShortSummary}'");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            var status25kEn = ModuleLocalization.LocalizeModuleStatus(status25kTr);
            Assert(status25kEn.DiffRows[0].CurrentValue.Contains("25,000+ files", StringComparison.Ordinal)
                && status25kEn.ShortSummary.Contains("25,000+", StringComparison.Ordinal),
                $"EN 25,000+ gösterimi hatalı: row='{status25kEn.DiffRows[0].CurrentValue}', summary='{status25kEn.ShortSummary}'");

            // 3. Doğrulama önbelleği ve InvalidateInspectionCache doğrulaması
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            SafeTempCleanupModule.InvalidateInspectionCache();
            var firstFull = mod.InspectFoldersCore(fakeTemp, fakeCrash, useCache: false, maxFiles: 1000, maxElapsedMs: 5000, activeBaseDirectory: fakeBaseDir);
            Assert(firstFull.DiffRows[0].CurrentValue.StartsWith("12 dosya", StringComparison.Ordinal),
                $"İlk tam ölçüm 12 dosya olmalıydı; gerçek='{firstFull.DiffRows[0].CurrentValue}'");

            // Yeni dosya eklendikten sonra useCache=true önbellekten dönmeli
            File.WriteAllBytes(Path.Combine(cleanSub, "extra_after_cache.tmp"), new byte[1024]);
            var cachedRead = mod.InspectFoldersCore(fakeTemp, fakeCrash, useCache: true, maxFiles: 1000, maxElapsedMs: 5000, activeBaseDirectory: fakeBaseDir);
            Assert(cachedRead.DiffRows[0].CurrentValue.StartsWith("12 dosya", StringComparison.Ordinal),
                $"Doğrulama turu (useCache=true) önbellekteki 12 dosya değerini döndürmeliydi; gerçek='{cachedRead.DiffRows[0].CurrentValue}'");

            // InvalidateInspectionCache sonrası useCache=true bile diski yeniden ölçüp 13 dosyayı görmeli
            SafeTempCleanupModule.InvalidateInspectionCache();
            var invalidatedRead = mod.InspectFoldersCore(fakeTemp, fakeCrash, useCache: true, maxFiles: 1000, maxElapsedMs: 5000, activeBaseDirectory: fakeBaseDir);
            Assert(invalidatedRead.DiffRows[0].CurrentValue.StartsWith("13 dosya", StringComparison.Ordinal),
                $"InvalidateInspectionCache sonrası güncel 13 dosya okunmalıydı; gerçek='{invalidatedRead.DiffRows[0].CurrentValue}'");
        }
        finally
        {
            SafeTempCleanupModule.ClearSessionLockedFilesForTest();
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(rootDir)) Directory.Delete(rootDir, recursive: true); } catch { }
        }
    }

    private static void Test104_AppSessionIsOperationBusyAndStartupTaskPreservingRefresh()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test104_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);
            var session = new AppSession(bm, new OptimizationEngine(bm, ElevationContext.StandardUser()));

            // 1. IsOperationBusy birleşik kilit doğrulaması (BusyModuleId || IsScanning || IsHealthBusy)
            Assert(!session.IsOperationBusy, "Başlangıçta IsOperationBusy=false olmalıydı.");

            session.SetScanning(true);
            Assert(session.IsOperationBusy, "Tarama sürerken IsOperationBusy=true olmalıydı.");
            session.SetScanning(false);
            Assert(!session.IsOperationBusy, "Tarama bitince IsOperationBusy=false olmalıydı.");

            // RunExclusiveMutationAsync simülasyonu: mutasyon + doğrulama taraması bitene kadar BusyModuleId dolu kalır
            session.SetBusy(OptimizationEngine.ModMouseRawPrecision);
            Assert(session.IsOperationBusy, "Mutasyon sırasında IsOperationBusy=true olmalıydı.");
            session.SetScanning(true);
            Assert(session.IsOperationBusy, "Doğrulama taraması sürerken IsOperationBusy=true kalmalıydı.");
            session.SetScanning(false);
            Assert(session.IsOperationBusy, "SetBusy(null) çağrılana kadar IsOperationBusy=true kalmalıydı.");
            session.SetBusy(null);
            Assert(!session.IsOperationBusy, "SetBusy(null) sonrası IsOperationBusy=false olmalıydı.");

            session.SetHealthProgress(new SystemHealthProgress(
                SystemHealthOperationMode.QuickCheck, "Çalışıyor", 10, CanCancel: false, TimeSpan.Zero, Array.Empty<SystemHealthLogEntry>()));
            Assert(session.IsHealthBusy && session.IsOperationBusy,
                "Sistem Sağlığı çalışırken IsOperationBusy=true olmalıydı.");
            session.SetHealthResult(new SystemHealthResult(
                SystemHealthOperationMode.QuickCheck, SystemHealthVerdict.Healthy, "OK", "OK", false));
            Assert(!session.IsHealthBusy && !session.IsOperationBusy,
                "Sistem Sağlığı tamamlanınca IsOperationBusy=false olmalıydı.");

            // 2. StartupAuditorService görev-korumalı hızlı yenileme (schtasks.exe /v tekrar çalışmaz)
            var existingTasks = new[]
            {
                new ReadOnlyScheduledTaskItem("UpdaterTask", @"\Vendor\UpdaterTask", "Ready", "Vendor", "updater.exe")
            };
            var prevAudit = new StartupAuditSnapshot(
                ScannedAt: DateTime.Now.AddMinutes(-2),
                StartupEntries: new[]
                {
                    new StartupEntry("HkcuRun:Discord", "Discord", "Discord.exe", StartupEntrySource.HkcuRun, "HKCU",
                        StartupAuditorService.HkcuApprovedRunKey, "Discord", IsEnabled: true, StartupCriticality.Normal, null)
                },
                ScheduledTasks: existingTasks,
                ScheduledTasksStatus: ScheduledTasksReadStatus.Ok,
                ScheduledTasksErrorDetail: null);

            var fastRefreshed = StartupAuditorService.ScanStartupEntriesPreservingTasks(
                prevAudit,
                readEntriesOverride: () => new[]
                {
                    new StartupEntry("HkcuRun:Discord", "Discord", "Discord.exe", StartupEntrySource.HkcuRun, "HKCU",
                        StartupAuditorService.HkcuApprovedRunKey, "Discord", IsEnabled: false, StartupCriticality.Normal, null)
                });

            Assert(fastRefreshed.StartupEntries.Count == 1 && !fastRefreshed.StartupEntries[0].IsEnabled,
                "Hızlı yenileme güncel StartupEntries durumunu döndürmeliydi.");
            Assert(ReferenceEquals(fastRefreshed.ScheduledTasks, prevAudit.ScheduledTasks)
                && fastRefreshed.ScheduledTasks.Count == 1
                && fastRefreshed.ScheduledTasks[0].TaskName == "UpdaterTask",
                "Hızlı yenileme mevcut salt-okunur ScheduledTasks listesini schtasks.exe çalıştırmadan korumalıydı.");
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test105_L83dcOemMaskingHagsIgpuNotApplicableAndOemEppDriftCalm()
    {
        // 1. OEM marka kullanıcı adları (Lenovo, HyperX) raporda maskelenmemeli
        string raw = "OEM: Lenovo Vantage | Kulaklık: HyperX Cloud III | Yol: C:\\Users\\Lenovo\\AppData\\Local\\Temp";
        string sanitized = OptimizationEngine.SanitizeReportPrivacy(
            raw,
            userProfileOverride: @"C:\Users\Lenovo",
            userNameOverride: "Lenovo",
            machineNameOverride: "MY-PC-99");
        Assert(sanitized.Contains("OEM: Lenovo Vantage", StringComparison.Ordinal),
            $"Lenovo marka adı maskelenmemeliydi; gerçek='{sanitized}'");
        Assert(!sanitized.Contains(@"C:\Users\Lenovo", StringComparison.OrdinalIgnoreCase)
            && sanitized.Contains("%USERPROFILE%", StringComparison.Ordinal),
            $"Kullanıcı profili yolu maskelenmeliydi; gerçek='{sanitized}'");

        // 2. Tek iGPU (2 GB Intel Iris Xe) veya <6 GB dGPU'da HAGS yazılmamalı
        var hwIgpu = CreateMockHardware(false, 1) with
        {
            IsLaptop = true,
            GpuDevices = new[] { new GpuDeviceInfo("Intel(R) Iris(R) Xe Graphics", "32.0", "01.01.2026", VramBytes: 2L * 1024 * 1024 * 1024) }
        };
        var hagsIgpu = GpuPresentationHygieneModule.EvaluateHagsState(
            hwIgpu, regHwSchMode: null, new HagsRuntimeStatus(true, true, false));
        Assert(hagsIgpu.HagsOptimal && !hagsIgpu.ShouldWriteHags && !hagsIgpu.AutoRecommended,
            $"Tek iGPU'da HAGS yazılmamalıydı; gerçek={hagsIgpu}");

        // 3. OEM suite (Lenovo Vantage) varken yalnızca PERFEPP değişip LATENCYHINT* kalıcıysa sahte drift engellenmeli
        var eppStatus = new OptimizationModuleStatus(
            Id: OptimizationEngine.ModHybridCpuEpp,
            Title: "Hibrit İşlemci Dengesi",
            Category: "Sistem",
            ShortSummary: "S",
            EngineeringNote: "E",
            State: ModuleState.Improvable,
            StateLabel: StateLabels.Uygulanabilir,
            RequiresAdmin: true,
            DiffRows: new[]
            {
                new SettingDiffRow("PERFEPP (E-Core / Class 0 AC)", "%45", "%60", "powrprof"),
                new SettingDiffRow("PERFEPP1 (P-Core / Class 1 AC)", "%45", "%20", "powrprof"),
                new SettingDiffRow("LATENCYHINTEPP1 (P-Core AC)", "%0", "%0", "powrprof"),
                new SettingDiffRow("LATENCYHINTPERF1 (P-Core AC)", "%100", "%100", "powrprof")
            },
            AffectedItems: Array.Empty<string>());

        Assert(!OptimizationEngine.EvaluateModuleDriftCore(eppStatus, hasBackup: true, activeBackupRegEntries: null, hasOemSuites: true),
            "OEM suite etkinken yalnız PERFEPP değişimi sahte drift üretmemeliydi.");
        Assert(OptimizationEngine.EvaluateModuleDriftCore(eppStatus, hasBackup: true, activeBackupRegEntries: null, hasOemSuites: false),
            "OEM suite yokken PERFEPP değişimi gerçek drift olarak raporlanmalıydı.");
    }

    private static void Test106_Lf435StartupFolderApprovedWidgetsAclCalmAndCoreParkingAspmSummary()
    {
        // 1. StartupFolder StartupApproved bayt filtreleme parity (LF435)
        var files = new[] { "desktop.ini", "Discord.lnk", "Steam.lnk", "DisabledApp.lnk" };
        int enabled = HardwareProbe.CountEnabledStartupFolderFiles(files, name => name switch
        {
            "Discord.lnk" => new byte[] { 2, 0, 0, 0 }, // etkin
            "Steam.lnk" => null, // onay anahtarı yok => etkin
            "DisabledApp.lnk" => new byte[] { 3, 0, 0, 0 }, // devre dışı
            _ => null
        });
        Assert(enabled == 2, $"StartupFolder etkin sayısı 2 olmalıydı (desktop.ini ve devre dışı hariç); gerçek={enabled}");

        // 2. Win11AiWidgetsBrake ACL kilitli kısmi uygulama sakinleştirme (LF435)
        var (optAcl, _, _) = Win11AiWidgetsBrakeModule.EvaluateState(
            clickToDo: 1, aiData: 1, taskbarDa: 1, hasAiSvc: true, aiSvcStart: ServiceNative.StartTypeManual,
            allowNewsAndInterests: null, widgetsAclLockedInSession: true);
        Assert(optAcl, "AI politikaları uygulandıktan sonra ACL kilitli Widgets anahtarı tekrarlı tıklama döngüsü yaratmamalıydı.");

        var (optWithoutAcl, _, _) = Win11AiWidgetsBrakeModule.EvaluateState(
            clickToDo: 1, aiData: 1, taskbarDa: 1, hasAiSvc: true, aiSvcStart: ServiceNative.StartTypeManual,
            allowNewsAndInterests: null, widgetsAclLockedInSession: false);
        Assert(!optWithoutAcl, "ACL kilidi yokken Widgets hâlâ uygulanabilir olmalıydı.");

        // 3. NvidiaFvSvc laptop özetinde "Masaüstünde" yerine "Boşta" olmalı
        Assert(new NvidiaFvSvcModule().Title == "NVIDIA Boşta Uyandırma Koruması",
            "NvidiaFvSvcModule başlığı kilitli sözlükle eşleşmeliydi.");
    }

    private static void Test107_YetkisizAdminUsbUpsIoctlBatteryHealthAndDdr5Jedec5200_5600()
    {
        // 1. USB UPS BATTERY_IS_SHORT_TERM (0x20000000) tespiti
        var upsSnap = HardwareProbe.EvaluateBatteryInfoSamples(new[] { (0xA0000000u, 50000u, 48000u, 5u) });
        Assert(upsSnap.HasBattery && upsSnap.IsShortTermUps,
            $"BATTERY_IS_SHORT_TERM bayrağı USB UPS olarak sınıflandırılmalıydı; gerçek={upsSnap}");

        var (labelUps, isLaptopUps, isOnBatUps, _) = HardwareProbe.EvaluateDevicePowerState(
            chassisType: 1, powerStatusOk: true, acLineStatus: 1, batteryFlag: 1, systemStatusFlag: 0, isShortTermUps: true);
        Assert(!isLaptopUps && !isOnBatUps && labelUps == "Masaüstü",
            $"SMBIOS Type 3 = Other (1) + USB UPS sistem Masaüstü olmalıydı; gerçek={labelUps}");

        // 2. Gerçek laptop pili sağlık yüzdesi ve döngü sayısı
        var laptopBat = HardwareProbe.EvaluateBatteryInfoSamples(new[] { (0x80000000u, 80000u, 72000u, 114u) });
        Assert(laptopBat.HasBattery && !laptopBat.IsShortTermUps && laptopBat.HasCapacityData
            && Math.Abs(laptopBat.HealthPercent - 90.0) < 0.01 && laptopBat.CycleCount == 114,
            $"Laptop pil sağlığı %90 ve 114 döngü hesaplanmalıydı; gerçek={laptopBat}");

        // 3. Masaüstü DDR5 5200 ve 5600 MT/s JEDEC yumuşatılmış bilgi bulgusu
        var hw5200 = CreateMockHardware(false, 1) with
        {
            IsLaptop = false,
            Memory = new MemorySnapshot(31.2, 10.0, 32, 2, 4, 5200, 32, IsLpddrOrSoldered: false)
        };
        var hw5600 = hw5200 with { Memory = hw5200.Memory with { SpeedMTs = 5600 } };
        Assert(HardwareProbe.BuildSmartFindings(hw5200, 0).Any(f => f.Key == "ram_ddr5_jedec_4800" && f.Title.Contains("5200", StringComparison.Ordinal)),
            "Masaüstü DDR5 5200 MT/s için yumuşatılmış JEDEC kontrol bilgisi üretilmeliydi.");
        Assert(HardwareProbe.BuildSmartFindings(hw5600, 0).Any(f => f.Key == "ram_ddr5_jedec_4800" && f.Title.Contains("5600", StringComparison.Ordinal)),
            "Masaüstü DDR5 5600 MT/s için yumuşatılmış JEDEC kontrol bilgisi üretilmeliydi.");
    }

    private static void Test108_De527Ethernet100MbpsReportPrivacyToastAndMpoSingleMonitorTitle()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        try
        {
            // 1. 100 Mbps Ethernet darboğazı tespiti (1 Gbps Ethernet veya 100 Mbps Wi-Fi tetiklememeli)
            var hw100Eth = CreateMockHardware(false, 1) with
            {
                Network = new NetworkSnapshot(true, "Ethernet", "Intel(R) Ethernet Controller I226-V", "100 Mbps", LinkSpeedBps: 100_000_000)
            };
            var ethFinding = HardwareProbe.BuildSmartFindings(hw100Eth, 0).FirstOrDefault(f => f.Key == "net_ethernet_100mbps");
            Assert(ethFinding is not null && ethFinding.Severity == "Warn",
                "100 Mbps kablolu Ethernet için 'net_ethernet_100mbps' uyarısı üretilmeliydi.");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            Assert(ModuleLocalization.TranslateSmartFindingTitle(ethFinding!).Contains("100 Mbps", StringComparison.Ordinal),
                "net_ethernet_100mbps EN başlığı eksik.");

            var hw1gEth = hw100Eth with { Network = hw100Eth.Network with { LinkSpeedLabel = "1 Gbps", LinkSpeedBps = 1_000_000_000 } };
            Assert(!HardwareProbe.BuildSmartFindings(hw1gEth, 0).Any(f => f.Key == "net_ethernet_100mbps"),
                "1 Gbps Ethernet için 100 Mbps uyarısı üretilmemeliydi.");

            var hw100Wifi = hw100Eth with { Network = hw100Eth.Network with { ConnectionType = "Wi-Fi" } };
            Assert(!HardwareProbe.BuildSmartFindings(hw100Wifi, 0).Any(f => f.Key == "net_ethernet_100mbps"),
                "Wi-Fi için Ethernet 100 Mbps uyarısı üretilmemeliydi.");

            // 2. Rapor kaydetme ve kopyalama toast'larında ve dışa aktarılan raporda 1 satır gizlilik maskeleme özeti (DE527)
            Assert(Strings.ReportSavedToastFormat("r.md").Contains("masked", StringComparison.OrdinalIgnoreCase)
                && Strings.OverviewReportCopiedToast.Contains("masked", StringComparison.OrdinalIgnoreCase),
                "EN rapor bildirimlerinde gizlilik maskeleme özeti bulunmalıydı.");
            var tempEngine = new OptimizationEngine(new BackupManager(Path.Combine(Path.GetTempPath(), $"TrueTick_T108_{Guid.NewGuid():N}")));
            string enRep = tempEngine.BuildDiagnosticMarkdownReport(hw100Eth, Array.Empty<OptimizationModuleStatus>());
            Assert(enRep.Contains("Privacy:", StringComparison.Ordinal) && enRep.Contains("masked", StringComparison.OrdinalIgnoreCase),
                "EN Markdown raporunda 1 satır gizlilik özeti bulunmalıydı.");
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            Assert(Strings.ReportSavedToastFormat("r.md").Contains("maskelendi", StringComparison.OrdinalIgnoreCase)
                && Strings.OverviewReportCopiedToast.Contains("maskelendi", StringComparison.OrdinalIgnoreCase),
                "TR rapor bildirimlerinde gizlilik maskeleme özeti bulunmalıydı.");
            string trRep = tempEngine.BuildDiagnosticMarkdownReport(hw100Eth, Array.Empty<OptimizationModuleStatus>());
            Assert(trRep.Contains("Gizlilik:", StringComparison.Ordinal) && trRep.Contains("maskelendi", StringComparison.OrdinalIgnoreCase),
                "TR Markdown raporunda 1 satır gizlilik özeti bulunmalıydı.");

            // 3. MPO başlığı tek monitörle uyumlu olmalı (AGENTS.md: kart başlığında teknik kısaltma yasak)
            var mpoMod = new DwmMpoToggleModule();
            Assert(mpoMod.Title == "Ekran Takılma Koruması", $"DwmMpoToggleModule başlığı hatalı: '{mpoMod.Title}'");
            var singleMon = mpoMod.Inspect(CreateMockHardware(false, 1));
            Assert(singleMon.ShortSummary.Contains("Alt-Tab", StringComparison.OrdinalIgnoreCase)
                || singleMon.ShortSummary.Contains("video", StringComparison.OrdinalIgnoreCase),
                $"Tek monitörde MPO özeti tek ekrana uygun olmalıydı; gerçek='{singleMon.ShortSummary}'");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
        }
    }

    private static void Test109_BackupDiffSourceModuleIdAndPhase1aNaturalVocabularyGuard()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test109_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);

            // 1. InspectBackupDiff her girdide SourceModuleId taşımalı
            var bundle = new OptimizationBackup
            {
                ModuleId = "recommended_bundle",
                ModuleTitle = "Temel Ayarlar Paketi (2 modül)",
                RegistryEntries = new List<RegistryBackupEntry>
                {
                    new() { Hive = "HKCU", SubKey = @"Software\TrueTick_Test109", ValueName = "A", Existed = false, SourceModuleId = OptimizationEngine.ModMouseRawPrecision },
                    new() { Hive = "HKCU", SubKey = @"Software\TrueTick_Test109", ValueName = "B", Existed = false, SourceModuleId = OptimizationEngine.ModGameModeDvr }
                }
            };
            string savedPath = bm.SaveBackup(bundle);
            var diffs = bm.InspectBackupDiff(savedPath);
            Assert(diffs.Count == 2
                && diffs[0].SourceModuleId == OptimizationEngine.ModMouseRawPrecision
                && diffs[1].SourceModuleId == OptimizationEngine.ModGameModeDvr,
                "BackupDiffRow her kayıt için doğru SourceModuleId taşımalıydı.");

            // 2. Yasaklı yapay/çeviri kelimeleri TR ve EN arayüz metinlerinde geçmemeli
            string[] bannedTr = { "hijyen", "deterministik", "brifing", "freni", "sürüklen", "iyileştirilebilir", "güvenli temel", "zayıflatma", "izlek", "yalnızca salt-okunur" };
            string[] bannedEn = { "hygiene", "deterministic proof", "briefing", "brake", "drifted", "realign", "safe baseline", "improvable", "tiered engine" };

            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            foreach (string key in Strings.GetAllPropertyKeys())
            {
                string val = Strings.GetByKey(key);
                foreach (string bad in bannedTr)
                {
                    Assert(!val.Contains(bad, StringComparison.OrdinalIgnoreCase),
                        $"TR Strings.{key} yasaklı terim '{bad}' içeriyor: '{val}'");
                }
            }

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            foreach (string key in Strings.GetAllPropertyKeys())
            {
                string val = Strings.GetByKey(key);
                foreach (string bad in bannedEn)
                {
                    Assert(!val.Contains(bad, StringComparison.OrdinalIgnoreCase),
                        $"EN Strings.{key} yasaklı terim '{bad}' içeriyor: '{val}'");
                }
            }

            // 20 modül başlık ve özetleri iki dilde temiz olmalı
            var engine = new OptimizationEngine(bm);
            var hw = CreateMockHardware(true, 2);
            foreach (var lang in new[] { AppLanguage.Tr, AppLanguage.En })
            {
                LocalizationService.SetLanguage(lang, persist: false);
                var mods = engine.InspectAll(hw);
                string[] banned = lang == AppLanguage.Tr ? bannedTr : bannedEn;
                foreach (var m in mods)
                {
                    foreach (string bad in banned)
                    {
                        Assert(!m.Title.Contains(bad, StringComparison.OrdinalIgnoreCase)
                            && !m.ShortSummary.Contains(bad, StringComparison.OrdinalIgnoreCase),
                            $"{lang} modül '{m.Id}' yasaklı terim '{bad}' içeriyor: '{m.Title}' / '{m.ShortSummary}'");
                    }
                }
            }
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }


    private static void Test110_AudioCommsDuckingModule()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test110_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);
            var mod = new AudioCommsDuckingModule();

            Assert(mod.Tier == ModuleTier.Optional && !mod.RequiresAdmin && mod.WritesHkcu,
                "audio_comms_ducking non-admin Optional ve WritesHkcu=true olmalıydı.");

            var stDefault = mod.InspectCore(1);
            Assert(stDefault.State == ModuleState.Improvable && stDefault.StateLabel == StateLabels.Uygulanabilir,
                $"UserDuckingPreference=1 Uygulanabilir olmalıydı; gerçek={stDefault.State}");

            var stOpt = mod.InspectCore(3);
            Assert(stOpt.State == ModuleState.Optimal && stOpt.StateLabel == StateLabels.Aktif,
                $"UserDuckingPreference=3 Aktif olmalıydı; gerçek={stOpt.State}");

            int? liveVal = 1;
            var proof = new List<string>();
            var applyRes = mod.ApplyCore(
                bm,
                bundleBackup: null,
                proofLines: proof,
                readDword: () => liveVal,
                captureBackup: () => new RegistryBackupEntry
                {
                    Hive = "HKCU",
                    SubKey = AudioCommsDuckingModule.AudioSubKey,
                    ValueName = AudioCommsDuckingModule.DuckingValueName,
                    Existed = true,
                    Kind = "DWord",
                    DWordValue = liveVal,
                    SourceModuleId = mod.Id
                },
                writeDword: v => liveVal = v);

            Assert(applyRes.Success && liveVal == 3 && !string.IsNullOrWhiteSpace(applyRes.BackupFilePath) && File.Exists(applyRes.BackupFilePath),
                $"audio_comms_ducking ApplyCore başarılı olup 3 yazmalı ve yedek almalıydı; msg={applyRes.Message}");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            var loc = ModuleLocalization.LocalizeModuleStatus(stDefault);
            Assert(loc.Title == "Call Audio Ducking Off" && loc.Category == "Audio",
                $"EN yerelleştirme hatalı: '{loc.Title}' / '{loc.Category}'");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test111_AccessibilityHotkeysOffBit0ShieldAndBit2Only()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test111_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);
            var mod = new AccessibilityHotkeysOffModule();

            Assert(mod.Tier == ModuleTier.Optional && !mod.RequiresAdmin && mod.WritesHkcu,
                "accessibility_hotkeys_off non-admin Optional ve WritesHkcu=true olmalıydı.");

            // 1. Bit-0 aktif olan anahtara KESİNLİKLE dokunulmamalı
            var stickyActive = AccessibilityHotkeysOffModule.EvaluateKeyFlags("Sticky", AccessibilityHotkeysOffModule.StickyKeysSubKey, "511", 510u);
            Assert(stickyActive.IsFeatureActive && !stickyActive.ShouldModify && stickyActive.TargetFlags == 511u,
                "Bit-0 = 1 iken StickyKeys kesinlikle değiştirilmemeliydi.");

            // 2. 3'ü de aktif (Bit-0 = 1) -> NotApplicable ve Apply reddi
            var allActiveStatus = mod.InspectCore("511", "63", "127");
            Assert(allActiveStatus.State == ModuleState.NotApplicable && allActiveStatus.StateLabel == StateLabels.Gerekmez,
                $"3 erişilebilirlik özelliği aktifken Gerekmez dönmeliydi; gerçek={allActiveStatus.State}");

            // 3. Kısmi koruma: StickyKeys Bit-0=1 (korunur), ToggleKeys=62 (Bit-2=1 -> 58), FilterKeys=126 (Bit-2=1 -> 122)
            var store = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [AccessibilityHotkeysOffModule.StickyKeysSubKey] = "511",
                [AccessibilityHotkeysOffModule.ToggleKeysSubKey] = "62",
                [AccessibilityHotkeysOffModule.FilterKeysSubKey] = "126"
            };
            bool syncedSticky = false, syncedToggle = false, syncedFilter = false;
            var applyRes = mod.ApplyCore(
                bm,
                bundleBackup: null,
                proofLines: new List<string>(),
                readString: k => store[k],
                captureBackup: k => new RegistryBackupEntry
                {
                    Hive = "HKCU",
                    SubKey = k,
                    ValueName = AccessibilityHotkeysOffModule.FlagsValueName,
                    Existed = true,
                    Kind = "String",
                    StringValue = store[k],
                    SourceModuleId = mod.Id
                },
                writeString: (k, v) => store[k] = v,
                syncLive: (_, _, _, s, t, f) => { syncedSticky = s; syncedToggle = t; syncedFilter = f; });

            Assert(applyRes.Success && !string.IsNullOrWhiteSpace(applyRes.BackupFilePath) && File.Exists(applyRes.BackupFilePath),
                $"Kısmi Bit-2 temizliği başarılı olup yedek almalıydı; msg={applyRes.Message}");
            Assert(store[AccessibilityHotkeysOffModule.StickyKeysSubKey] == "511" && !syncedSticky,
                "Bit-0=1 olan StickyKeys asla değiştirilmemeliydi.");
            Assert(store[AccessibilityHotkeysOffModule.ToggleKeysSubKey] == "58" && syncedToggle,
                $"ToggleKeys 62 -> 58 (yalnız Bit-2 temiz) olmalıydı; gerçek={store[AccessibilityHotkeysOffModule.ToggleKeysSubKey]}");
            Assert(store[AccessibilityHotkeysOffModule.FilterKeysSubKey] == "122" && syncedFilter,
                $"FilterKeys 126 -> 122 (yalnız Bit-2 temiz) olmalıydı; gerçek={store[AccessibilityHotkeysOffModule.FilterKeysSubKey]}");

            var afterInspect = mod.InspectCore(store[AccessibilityHotkeysOffModule.StickyKeysSubKey], store[AccessibilityHotkeysOffModule.ToggleKeysSubKey], store[AccessibilityHotkeysOffModule.FilterKeysSubKey]);
            Assert(afterInspect.State == ModuleState.Optimal,
                $"Uygulama sonrası kalan anahtarlar temiz olduğundan Optimal dönmeliydi; gerçek={afterInspect.State}");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            var enLoc = ModuleLocalization.LocalizeModuleStatus(afterInspect);
            Assert(enLoc.Title == "Accessibility Hotkeys Off" && enLoc.Category == "Input",
                $"EN yerelleştirme hatalı: '{enLoc.Title}'");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test112_DirectXThreeFlagsAndRiotSimplification()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test112_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);

            // 1. 3 bayrak + bilinmeyen kardeş bayrak korunumu
            string raw = "AppStatus=1;";
            raw = UserGpuPreferencesHelper.SetGpuPreference(raw, 2);
            raw = UserGpuPreferencesHelper.SetSwapEffectUpgrade(raw, 1);
            raw = UserGpuPreferencesHelper.SetAutoHdr(raw, 0);
            Assert(UserGpuPreferencesHelper.GetGpuPreference(raw) == 2
                && UserGpuPreferencesHelper.GetSwapEffectUpgrade(raw) == 1
                && UserGpuPreferencesHelper.GetAutoHdr(raw) == 0
                && raw.Contains("AppStatus=1;", StringComparison.Ordinal),
                $"3 DirectX bayrağı ve AppStatus korunmalıydı; gerçek='{raw}'");

            string? afterRemove = UserGpuPreferencesHelper.RemoveSwapEffectUpgrade(raw);
            Assert(afterRemove is not null
                && UserGpuPreferencesHelper.GetSwapEffectUpgrade(afterRemove) is null
                && UserGpuPreferencesHelper.GetGpuPreference(afterRemove) == 2
                && UserGpuPreferencesHelper.GetAutoHdr(afterRemove) == 0,
                $"SwapEffectUpgradeEnable silinirken kardeş bayraklar korunmalıydı; gerçek='{afterRemove}'");

            string? allGone = UserGpuPreferencesHelper.RemoveToken(
                UserGpuPreferencesHelper.RemoveAutoHdr(UserGpuPreferencesHelper.RemoveGpuPreference(afterRemove)),
                "AppStatus");
            Assert(allGone is null, "Tüm token'lar kaldırılınca null dönmeliydi.");

            // 2. GameLibraryScanner.SetGameDirectXFlag atomik yedek + yazma
            string fakeExe = Path.Combine(tempDir, "VALORANT-Win64-Shipping.exe");
            var regStore = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var setFlip = GameLibraryScanner.SetGameDirectXFlag(
                "VALORANT", fakeExe, UserGpuPreferencesHelper.SwapEffectUpgradeEnableKey, 1, bm, isCrossAccountElevation: false,
                readRawOverride: k => regStore.TryGetValue(k, out var v) ? v : null,
                writeOrDeleteOverride: (k, v) => { if (v is null) regStore.Remove(k); else regStore[k] = v; });
            Assert(setFlip.Success && File.Exists(setFlip.BackupFilePath!)
                && UserGpuPreferencesHelper.GetSwapEffectUpgrade(regStore[fakeExe]) == 1,
                "SetGameDirectXFlag SwapEffectUpgradeEnable=1 yazıp yedeklemeliydi.");

            // 3. RiotClientServices.exe dışlanmalı ve Riot VALORANT katalogda doğrulanmalı
            Assert(KnownGameCatalog.IsExcludedHelperExecutable(@"C:\Riot Games\Riot Client\RiotClientServices.exe"),
                "RiotClientServices.exe yardımcı dosya olarak dışlanmalıydı.");
            var lolMatch = KnownGameCatalog.ResolveExecutable(
                "League of Legends",
                @"C:\Riot Games\League of Legends",
                fileExists: p => p.EndsWith(@"Game\League of Legends.exe", StringComparison.OrdinalIgnoreCase),
                enumerateExes: _ => Array.Empty<string>());
            Assert(lolMatch.IsVerifiedByCatalog && !lolMatch.NeedsUserConfirmation,
                "Katalogdaki League of Legends sarı .exe onayı istememeliydi.");
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test113_BuildBulkDryRunPlanZeroWrite()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test113_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);
            var engine = new OptimizationEngine(bm);

            var statuses = new List<OptimizationModuleStatus>
            {
                new("win_game_prio_net", "Oyun Önceliği", "Sistem", "S", "E", ModuleState.Improvable, StateLabels.Uygulanabilir, true,
                    new[] { new SettingDiffRow("Win32PrioritySeparation", "2", "38", @"HKLM\...") }, Array.Empty<string>(), true, null, ModuleTier.Recommended),
                new("mouse_raw_precision", "1:1 Fare", "Giriş", "S", "E", ModuleState.Optimal, StateLabels.Aktif, false,
                    Array.Empty<SettingDiffRow>(), Array.Empty<string>(), true, null, ModuleTier.Recommended),
                new("hybrid_cpu_epp", "Hibrit İşlemci", "Sistem", "S", "E", ModuleState.NotApplicable, StateLabels.Gerekmez, true,
                    Array.Empty<SettingDiffRow>(), Array.Empty<string>(), false, null, ModuleTier.Recommended),
                new("audio_comms_ducking", "Ses Kısma", "Ses", "S", "E", ModuleState.Improvable, StateLabels.Uygulanabilir, false,
                    new[] { new SettingDiffRow("UserDuckingPreference", "1", "3", @"HKCU\...") }, Array.Empty<string>(), false, "Locked", ModuleTier.Optional, IsHkcuLocked: true)
            };

            var recPlan = engine.BuildBulkDryRunPlan(OptimizationEngine.BulkDryRunKind.Recommended, statuses);
            Assert(recPlan.ToApply.Count == 1 && recPlan.AlreadyActive.Count == 1 && recPlan.NotApplicable.Count == 1
                && recPlan.DiffItems.Count == 1 && recPlan.RequiresAdmin,
                $"Recommended Dry-Run dağılımı hatalı: apply={recPlan.ToApply.Count}, active={recPlan.AlreadyActive.Count}, na={recPlan.NotApplicable.Count}");

            var profile = ProfileManager.CreateFromModules(new[] { "win_game_prio_net", "mouse_raw_precision", "hybrid_cpu_epp", "audio_comms_ducking" }, "FPS");
            var profPlan = engine.BuildBulkDryRunPlan(OptimizationEngine.BulkDryRunKind.Profile, statuses, profile);
            Assert(profPlan.ToApply.Count == 1 && profPlan.AlreadyActive.Count == 1
                && profPlan.NotApplicable.Count == 1 && profPlan.SkippedLocked.Count == 1,
                $"Profile Dry-Run dağılımı hatalı: {profPlan.ToApply.Count}/{profPlan.AlreadyActive.Count}/{profPlan.NotApplicable.Count}/{profPlan.SkippedLocked.Count}");

            // Dry-Run diske hiç yedek yazmamış olmalı
            Assert(Directory.GetFiles(tempDir).Length == 0, "Dry-Run planlayıcısı diske hiçbir dosya yazmamalıydı.");
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test114_SafeTempCleanupFiveCategoriesAndRootValidation()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTick_Test114_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempRoot);
            SafeTempCleanupModule.InvalidateInspectionCache();

            // 1. Açılış InspectDeferredOrCached disk taraması yapmadan 5 satır özet döndürmeli
            var mod = new SafeTempCleanupModule();
            var deferred = mod.InspectDeferredOrCached();
            Assert(deferred.State == ModuleState.Optimal && deferred.DiffRows.Count == 5
                && deferred.ShortSummary.Contains("Bakım sekmesi açıldığında", StringComparison.OrdinalIgnoreCase),
                $"InspectDeferredOrCached ertelenmiş 5 kategori döndürmeliydi; gerçek='{deferred.ShortSummary}'");

            // 2. IsValidUserTempRoot katı güvenlik kontrolleri
            Assert(!SafeTempCleanupModule.IsValidUserTempRoot(@"C:\", @"C:\Users\Test", @"C:\Windows", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\ProgramData", _ => false, _ => true),
                "Sürücü kökü C:\\ reddedilmeliydi.");
            Assert(!SafeTempCleanupModule.IsValidUserTempRoot(@"D:\", @"C:\Users\Test", @"C:\Windows", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\ProgramData", _ => false, _ => true),
                "Sürücü kökü D:\\ reddedilmeliydi.");
            Assert(!SafeTempCleanupModule.IsValidUserTempRoot(@"\\fileserver\share\Temp", @"C:\Users\Test", @"C:\Windows", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\ProgramData", _ => false, _ => true),
                "UNC yolu reddedilmeliydi.");
            Assert(!SafeTempCleanupModule.IsValidUserTempRoot(@"C:\Users\Test", @"C:\Users\Test", @"C:\Windows", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\ProgramData", _ => false, _ => true),
                "%USERPROFILE% kökü reddedilmeliydi.");
            Assert(!SafeTempCleanupModule.IsValidUserTempRoot(@"D:\Games", @"C:\Users\Test", @"C:\Windows", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\ProgramData", _ => false, _ => true),
                "Temp/Tmp olmayan D:\\Games klasörü reddedilmeliydi.");
            Assert(!SafeTempCleanupModule.IsValidUserTempRoot(@"C:\Windows\Temp", @"C:\Users\Test", @"C:\Windows", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\ProgramData", _ => false, _ => true),
                "%WINDIR%\\Temp kullanıcı temp kökü olarak reddedilmeliydi.");
            Assert(!SafeTempCleanupModule.IsValidUserTempRoot(@"C:\Users\Test\AppData\Local\Temp", @"C:\Users\Test", @"C:\Windows", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\ProgramData", _ => true, _ => true),
                "ReparsePoint (symlink/junction) reddedilmeliydi.");
            Assert(SafeTempCleanupModule.IsValidUserTempRoot(@"C:\Users\Test\AppData\Local\Temp", @"C:\Users\Test", @"C:\Windows", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\ProgramData", _ => false, _ => true),
                "Geçerli kullanıcı Temp klasörü kabul edilmeliydi.");
            Assert(SafeTempCleanupModule.IsValidUserTempRoot(@"D:\Tmp", @"C:\Users\Test", @"C:\Windows", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\ProgramData", _ => false, _ => true),
                "Geçerli D:\\Tmp klasörü kabul edilmeliydi.");

            // 3. Kesin hariç tutulan sistem/önbellek yolları
            Assert(!SafeTempCleanupModule.IsSafeToCleanPath(@"C:\Windows\Prefetch\GAME.pf"), "Prefetch reddedilmeliydi.");
            Assert(!SafeTempCleanupModule.IsSafeToCleanPath(@"C:\Windows\SoftwareDistribution\Download\x.cab"), "SoftwareDistribution reddedilmeliydi.");
            Assert(!SafeTempCleanupModule.IsSafeToCleanPath(@"C:\Windows\ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache\x"), "DeliveryOptimization reddedilmeliydi.");
            Assert(!SafeTempCleanupModule.IsSafeToCleanPath(@"C:\Users\Test\AppData\Local\Microsoft\Windows\Explorer\thumbcache_256.db"), "thumbcache reddedilmeliydi.");
            Assert(!SafeTempCleanupModule.IsSafeToCleanPath(@"C:\Windows\Logs\CBS\CBS.log"), "CBS.log reddedilmeliydi.");

            // 4. 5 kategori yetki/varsayılan işaretsizlik kontrolü (Standart kullanıcı vs Çapraz-hesap Admin)
            var stdCats = SafeTempCleanupModule.ScanCategories(isAdmin: false, isCrossAccountElevation: false);
            Assert(stdCats.Count == 5, $"5 kategori bekleniyordu; gerçek={stdCats.Count}");
            var sysTempStd = stdCats.Single(c => c.Id == TempCleanupCategoryId.SystemTemp);
            var kernelStd = stdCats.Single(c => c.Id == TempCleanupCategoryId.KernelCrashDumps);
            Assert(sysTempStd.IsLockedByPrivilege && !sysTempStd.DefaultChecked, "Standart kullanıcıda Sistem Temp kilitli olmalıydı.");
            Assert(!kernelStd.DefaultChecked && !string.IsNullOrWhiteSpace(kernelStd.WarningNote), "Çekirdek Çökme Dökümleri varsayılan işaretsiz ve uyarılı olmalıydı.");

            var crossCats = SafeTempCleanupModule.ScanCategories(isAdmin: true, isCrossAccountElevation: true);
            Assert(crossCats.Single(c => c.Id == TempCleanupCategoryId.UserTemp).IsLockedByPrivilege
                && crossCats.Single(c => c.Id == TempCleanupCategoryId.CrashDumps).IsLockedByPrivilege
                && !crossCats.Single(c => c.Id == TempCleanupCategoryId.KernelCrashDumps).DefaultChecked,
                "Farklı hesap yükseltmesinde kullanıcı kategorileri kilitli, KernelCrashDumps yine işaretsiz olmalıydı.");
        }
        finally
        {
            SafeTempCleanupModule.InvalidateInspectionCache();
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }

    private static void Test115_TimerJitterSessionBaselineAndDiagnosticsStrip()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test115_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);

            // 1. Waitable Timer Jitter p50 / p95 / p99 / max + sparkline downsampling
            var samples = Enumerable.Range(1, 200).Select(i => i * 0.01).ToList(); // 0.01 .. 2.00 ms
            var jitter = GameLabService.AnalyzeTimerJitterDeltasMs(samples, targetMs: 1.0, durationSeconds: 5.0, sparklinePointCount: 40);
            Assert(jitter.SampleCount == 200
                && jitter.P50Ms is >= 0.99 and <= 1.02
                && jitter.P95Ms is >= 1.88 and <= 1.92
                && jitter.P99Ms is >= 1.96 and <= 2.00
                && Math.Abs(jitter.MaxMs - 2.0) < 0.001
                && jitter.SparklineMs.Count == 40,
                $"TimerJitter yüzdelikleri veya sparkline hatalı: {jitter}");

            // 2. AppSession Önce/Sonra referans + ölü-bant delta hesabı
            var bm = new BackupManager(tempDir);
            var session = new AppSession(bm, new OptimizationEngine(bm));
            session.SetTimerJitterResult(jitter);
            session.PinTimerJitterBaseline();
            Assert(session.TimerJitterBaseline is not null, "TimerJitterBaseline sabitlenmeliydi.");

            var noisySame = jitter with { P95Ms = jitter.P95Ms + 0.02 };
            var dNoise = AppSession.ComputeTimerJitterDelta(session.TimerJitterBaseline!, noisySame);
            Assert(dNoise.WithinDeadband && !dNoise.IsImproved, "0.02 ms fark gürültü ölü-bandında kalmalıydı.");

            var improved = jitter with { P95Ms = jitter.P95Ms - 0.35 };
            var dImp = AppSession.ComputeTimerJitterDelta(session.TimerJitterBaseline!, improved);
            Assert(!dImp.WithinDeadband && dImp.IsImproved && dImp.DeltaValue < 0, "0.35 ms düşüş iyileşme olarak işaretlenmeliydi.");

            session.ClearTimerJitterBaseline();
            Assert(session.TimerJitterBaseline is null, "TimerJitterBaseline temizlenmeliydi.");

            // 3. Tanılama 2x3 üst şerit (6 metrik: ReBAR, HPET, TRIM, Ses Formatı, HDR/Bit, HVCI ve BitLocker)
            var hw = CreateMockHardware(true, 2);
            var rebar = ProofSnapshotService.EvaluateReBarStatus(8192);
            var audio = new DefaultAudioEndpointInfo("{11111111-1111-1111-1111-111111111111}", "DAC", "48000 Hz / 24-bit Stereo", 1, "fx", SampleRate: 48000, ValidBitsPerSample: 24, Channels: 2);
            var color = ProofSnapshotService.EvaluateDisplayColorInfo(supported: true, enabled: false, bitsPerChannel: 10);
            var strip = ProofSnapshotService.BuildDiagnosticsStripMetrics(hw, rebar, audio, color);
            Assert(strip.Count == 6
                && strip.Any(m => m.Key == "audio_format" && m.Value.Contains("48000 Hz", StringComparison.Ordinal))
                && strip.Any(m => m.Key == "hdr_bit" && m.Value.Contains("10-bit", StringComparison.Ordinal)),
                $"Tanılama şeridi 6 metriği doğru üretmeliydi; gerçek={strip.Count}");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test116_EventLogDiagnosticAndCbsLogSummary()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test116_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);

            // 1. EventLog XPath + XML ayrıştırma + gizlilik maskeleme (ham XML dönmez)
            string xpath = EventLogDiagnosticService.BuildSystemEventsXPath(30);
            Assert(xpath.Contains("WHEA-Logger", StringComparison.Ordinal)
                && xpath.Contains("EventID=4101", StringComparison.Ordinal)
                && xpath.Contains("EventID=41", StringComparison.Ordinal)
                && xpath.Contains("EventID=1001", StringComparison.Ordinal),
                $"XPath gerekli kaynakları içermeliydi: {xpath}");

            const string sampleTdrXml = """
                <Event xmlns="http://schemas.microsoft.com/win/2004/08/events/event">
                  <System>
                    <Provider Name="Display" />
                    <EventID>4101</EventID>
                    <Level>3</Level>
                    <TimeCreated SystemTime="2026-12-20T12:00:00.0000000Z" />
                  </System>
                  <EventData>
                    <Data Name="Driver">nvlddmkm</Data>
                  </EventData>
                </Event>
                """;
            var parsedTdr = EventLogDiagnosticService.ParseEventXml(sampleTdrXml);
            Assert(parsedTdr is not null
                && parsedTdr.Category == SystemEventCategory.GpuTdr
                && parsedTdr.EventId == 4101
                && !parsedTdr.Summary.Contains("<Event", StringComparison.Ordinal),
                $"GPU TDR XML olayı doğru sınıflandırılmalıydı; gerçek={parsedTdr}");

            // Sürücü yaşı hesabı
            var hw = CreateMockHardware(false, 1) with
            {
                GpuDevices = new[] { new GpuDeviceInfo("RTX 4070", "32.0.15.6636", "2025-01-15") },
                Network = new NetworkSnapshot(true, "Ethernet", "Intel I226-V", "1 Gbps", DriverVersion: "2.1.4.3", DriverDate: "2026-11-01"),
                AudioDriver = new ActiveDriverInfo("Audio", "Realtek Audio", "6.0.9700.1", "2026-08-01")
            };
            var drivers = EventLogDiagnosticService.BuildDriverAgeList(hw, new DateTime(2026, 12, 22));
            Assert(drivers.Count == 3 && drivers[0].IsOld && !drivers[1].IsOld,
                $"Sürücü yaşı sınıflandırması hatalı: {string.Join(", ", drivers.Select(d => $"{d.DeviceRole}:{d.AgeDays}d"))}");

            // Minidump özet okuyucu
            File.WriteAllBytes(Path.Combine(tempDir, "122226-12345-01.dmp"), new byte[16]);
            var (dumpCount, latestDump, dumpDenied) = EventLogDiagnosticService.ReadMinidumpSummary(tempDir);
            Assert(dumpCount == 1 && latestDump.HasValue && !dumpDenied,
                $"Minidump özeti 1 döküm okumalıydı; gerçek={dumpCount}");

            // 2. CBS.log ayrıştırıcı + 3 adımlı onarım stepper
            const string sampleCbs = """
                2026-12-22 10:00:01, Info CSI 00000101 [SR] Cannot repair member file [l:12]'d3d11.dll' of Microsoft-Windows-DirectX
                2026-12-22 10:00:02, Info CSI 00000102 [SR] Repairing corrupted file \??\C:\Windows\System32\kernelbase.dll from store
                2026-12-22 10:00:03, Info CSI 00000103 [SR] Cannot repair member file "dxgi.dll"
                """;
            var cbs = SystemHealthService.ParseCbsLogSummary(sampleCbs);
            Assert(cbs.CannotRepairCount == 2 && cbs.RepairedCount == 1
                && cbs.CannotRepairFiles.Contains("d3d11.dll", StringComparer.OrdinalIgnoreCase)
                && cbs.CannotRepairFiles.Contains("dxgi.dll", StringComparer.OrdinalIgnoreCase)
                && cbs.RepairedFiles.Contains("kernelbase.dll", StringComparer.OrdinalIgnoreCase),
                $"CBS.log ayrıştırıcısı hatalı: {cbs}");

            var steps = SystemHealthService.BuildRepairStepperItems(activeStep: 1, completed: false);
            Assert(steps.Count == 3 && steps[0].IsCompleted && steps[1].IsActive && !steps[2].IsActive,
                "3 adımlı sistem sağlığı stepper durumu hatalı.");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test117_Phase2ShellDiagnosticsDryRunAndVocabularyGuards()
    {
        string? dir = AppContext.BaseDirectory;
        string? srcDir = null;
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir, "src", "TrueTick");
            if (File.Exists(Path.Combine(candidate, "TrueTick.csproj")))
            {
                srcDir = candidate;
                break;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        Assert(srcDir is not null, "src/TrueTick bulunamadı.");

        string appXaml = File.ReadAllText(Path.Combine(srcDir!, "App.xaml"));
        string mainXaml = File.ReadAllText(Path.Combine(srcDir!, "MainWindow.xaml"));
        string mainCs = File.ReadAllText(Path.Combine(srcDir!, "MainWindow.xaml.cs"));
        string diagCs = File.ReadAllText(Path.Combine(srcDir!, "Views", "DiagnosticsView.xaml.cs"));

        // 1. Saf Nötr Grafit palet + 5 renkli damla fırçaları + saf XAML vektör logo
        foreach (string token in new[] { "#1F2023", "#252629", "#2C2D31", "#11825A", "#34D399", "#8F85F8", "#F2C94C", "#DF6482", "#5DA9F6", "TrueTickLogoImage" })
            Assert(appXaml.Contains(token, StringComparison.OrdinalIgnoreCase), $"App.xaml içinde beklenen v1.3.0 token eksik: {token}");

        // 2. Pencere sabit 1160x720 (CanMinimize + ResizeBorderThickness=0) + 180 px Sol Rail + Aday B kayan damla + ortak Dry-Run modalı
        Assert(mainXaml.Contains("ResizeMode=\"CanMinimize\"", StringComparison.Ordinal)
            && mainXaml.Contains("ResizeBorderThickness=\"0\"", StringComparison.Ordinal)
            && mainXaml.Contains("MinWidth=\"1160\"", StringComparison.Ordinal)
            && mainXaml.Contains("MaxWidth=\"1160\"", StringComparison.Ordinal)
            && mainXaml.Contains("MinHeight=\"720\"", StringComparison.Ordinal)
            && mainXaml.Contains("MaxHeight=\"720\"", StringComparison.Ordinal)
            && mainXaml.Contains("Width=\"180\"", StringComparison.Ordinal)
            && mainXaml.Contains("x:Name=\"RailActiveIndicator\"", StringComparison.Ordinal)
            && mainXaml.Contains("x:Name=\"DryRunModalOverlay\"", StringComparison.Ordinal),
            "MainWindow.xaml v1.3.0 sabit kabuk bileşenleri eksik.");

        // 3. ImportProfileAsync, ApplyRecommendedAsync ve RepairDriftAsync ortak Dry-Run modalından geçmeli
        int impIdx = mainCs.IndexOf("private async Task ImportProfileAsync(", StringComparison.Ordinal);
        Assert(impIdx >= 0, "ImportProfileAsync bulunamadı.");
        string impSlice = mainCs.Substring(impIdx, Math.Min(1600, mainCs.Length - impIdx));
        Assert(impSlice.Contains("BuildBulkDryRunPlan(OptimizationEngine.BulkDryRunKind.Profile", StringComparison.Ordinal)
            && impSlice.Contains("ShowDryRunModalAsync(plan)", StringComparison.Ordinal),
            "ImportProfileAsync ortak Dry-Run fark önizleme modalından geçmeliydi.");

        // 4. CopyReportAsync ve ExportReportAsync Task.Run ile UI thread'i dondurmamalı
        Assert(mainCs.Contains("private async Task CopyReportAsync()", StringComparison.Ordinal)
            && mainCs.Contains("private async Task ExportReportAsync()", StringComparison.Ordinal),
            "CopyReportAsync ve ExportReportAsync asenkron olmalıydı.");

        // 5. DiagnosticsView %100 salt-okunur olmalı (kayıt/servis yazma çağrısı yok)
        Assert(!diagCs.Contains("SetValue", StringComparison.Ordinal)
            && !diagCs.Contains("Apply(", StringComparison.Ordinal)
            && !diagCs.Contains("Revert(", StringComparison.Ordinal),
            "DiagnosticsView %100 salt-okunur olmalıdır.");
    }

    private static void Test118_Phase25cNativeTypographyDisplayVersionReportCleanupAndScanFreshness()
    {
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test118_{Guid.NewGuid():N}");
        try
        {
            string? dir = AppContext.BaseDirectory;
            string? srcDir = null;
            for (int i = 0; i < 10 && dir is not null; i++)
            {
                string candidate = Path.Combine(dir, "src", "TrueTick");
                if (File.Exists(Path.Combine(candidate, "TrueTick.csproj")))
                {
                    srcDir = candidate;
                    break;
                }
                dir = Directory.GetParent(dir)?.FullName;
            }
            Assert(srcDir is not null, "src/TrueTick bulunamadı.");

            // 1. Inter gömülü font klasörü kaldırılmış, Windows 11 native DisplayFont + AppFont tanımlı olmalı
            string fontsDir = Path.Combine(srcDir!, "Assets", "Fonts");
            Assert(!Directory.Exists(fontsDir), "Assets/Fonts klasörü Faz 2.5C ile kaldırılmış olmalıydı.");

            string csproj = File.ReadAllText(Path.Combine(srcDir!, "TrueTick.csproj"));
            Assert(!csproj.Contains(@"Assets\Fonts\Inter-", StringComparison.OrdinalIgnoreCase),
                "TrueTick.csproj içinde Inter font Resource kaydı kalmamalıydı.");

            string appXaml = File.ReadAllText(Path.Combine(srcDir!, "App.xaml"));
            Assert(appXaml.Contains("x:Key=\"DisplayFont\">Segoe UI Variable Display", StringComparison.Ordinal)
                && appXaml.Contains("x:Key=\"AppFont\">Segoe UI Variable Text", StringComparison.Ordinal)
                && !appXaml.Contains("Assets/Fonts/#Inter", StringComparison.OrdinalIgnoreCase)
                && appXaml.Contains("CardSurfaceNeutralBrush", StringComparison.Ordinal)
                && appXaml.Contains("InfoBoxEmeraldBrush", StringComparison.Ordinal)
                && appXaml.Contains("RecessedApprovalBg", StringComparison.Ordinal),
                "App.xaml Faz 2.5C native tipografi veya fırça kaynakları eksik.");

            // 2. MainWindow.xaml.cs ShortDisplayVersion kullanımı (v1.3 · Portable, ToolTip = v1.3.0)
            string mainCs = File.ReadAllText(Path.Combine(srcDir!, "MainWindow.xaml.cs"));
            Assert(mainCs.Contains("Strings.RailPortableFooterFormat(AppInfo.ShortDisplayVersion)", StringComparison.Ordinal)
                && mainCs.Contains("TxtRailVersionFooter.ToolTip = AppInfo.DisplayVersion", StringComparison.Ordinal),
                "Sol rail sürüm metni AppInfo.ShortDisplayVersion (ToolTip=AppInfo.DisplayVersion) kullanmalıydı.");
            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            Assert(Strings.RailPortableFooterFormat("v1.3") == "v1.3 · Portable",
                "TR sol rail alt sürümü 'v1.3 · Portable' olmalıydı.");
            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            Assert(Strings.RailPortableFooterFormat("v1.3") == "v1.3 · Portable",
                "EN sol rail alt sürümü 'v1.3 · Portable' olmalıydı.");

            // 3. Rapor çıktısında [DRIFT] ve Self-Healing Temizlik kalmamalı
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);
            var engine = new OptimizationEngine(bm);
            var hw = CreateMockHardware(true, 2);

            var driftedStatus = new OptimizationModuleStatus(
                Id: "test_mod",
                Title: "Test Modülü",
                Category: "Sistem",
                ShortSummary: "Özet",
                EngineeringNote: "Teknik",
                State: ModuleState.Improvable,
                StateLabel: "Uygulanabilir",
                RequiresAdmin: false,
                DiffRows: new[] { new SettingDiffRow("Eski Discord/Opera GX Kayıtları", "1 ölü kayıt", "Otomatik Temizlik", @"HKCU\Test") },
                AffectedItems: Array.Empty<string>(),
                AutoRecommended: true,
                Tier: ModuleTier.Recommended,
                HasBackup: true,
                IsDrifted: true);

            LocalizationService.SetLanguage(AppLanguage.Tr, persist: false);
            string trReport = engine.BuildDiagnosticMarkdownReport(hw, new[] { driftedStatus });
            Assert(trReport.Contains("[Değişmiş]", StringComparison.Ordinal)
                && !trReport.Contains("[DRIFT]", StringComparison.Ordinal)
                && !trReport.Contains("Self-Healing", StringComparison.OrdinalIgnoreCase),
                "TR raporu [Değişmiş] kullanmalı, [DRIFT] veya Self-Healing içermemeliydi.");

            LocalizationService.SetLanguage(AppLanguage.En, persist: false);
            string enReport = engine.BuildDiagnosticMarkdownReport(hw, new[] { driftedStatus });
            Assert(enReport.Contains("[Changed]", StringComparison.Ordinal)
                && !enReport.Contains("[DRIFT]", StringComparison.Ordinal)
                && !enReport.Contains("Self-Healing", StringComparison.OrdinalIgnoreCase),
                "EN raporu [Changed] kullanmalı, [DRIFT] veya Self-Healing içermemeliydi.");
            Assert(ModuleLocalization.TranslateCommonValue("Otomatik Temizlik") == "Automatic Cleanup",
                "Otomatik Temizlik EN karşılığı 'Automatic Cleanup' olmalıydı.");

            // 4. AppSession.IsScanFresh yaşam döngüsü
            var session = new AppSession(bm, engine);
            Assert(!session.IsScanFresh, "Yeni AppSession başlangıçta IsScanFresh=false olmalıydı.");
            var mods = engine.InspectAll(hw);
            session.UpdateSnapshot(hw, mods);
            Assert(session.IsScanFresh, "UpdateSnapshot sonrası IsScanFresh=true olmalıydı.");
            session.InvalidateScanFreshness();
            Assert(!session.IsScanFresh, "InvalidateScanFreshness sonrası IsScanFresh=false olmalıydı.");
            session.UpdateSnapshot(hw, mods);
            Assert(session.IsScanFresh, "İkinci UpdateSnapshot sonrası IsScanFresh=true olmalıydı.");
            session.RefreshForLanguageChange();
            Assert(!session.IsScanFresh, "RefreshForLanguageChange sonrası IsScanFresh=false olmalıydı.");
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void Test119_Phase25bShellMotionOverviewAndZeroForbiddenEffectsGuard()
    {
        string? dir = AppContext.BaseDirectory;
        string? srcDir = null;
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir, "src", "TrueTick");
            if (File.Exists(Path.Combine(candidate, "TrueTick.csproj")))
            {
                srcDir = candidate;
                break;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        Assert(srcDir is not null, "src/TrueTick bulunamadı.");

        string mainXaml = File.ReadAllText(Path.Combine(srcDir!, "MainWindow.xaml"));
        string motionCs = File.ReadAllText(Path.Combine(srcDir!, "Services", "UiMotionHelper.cs"));
        string overviewXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "OverviewView.xaml"));
        string optXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "OptimizationsView.xaml"));
        string diagXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "DiagnosticsView.xaml"));
        string maintXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "MaintenanceView.xaml"));

        // 1. MainWindow T-birleşimi + 2 parçalı Preset C damla + UiMotionHelper _railAnimSeq ve AnimateDrawCheckmark
        Assert(mainXaml.Contains("x:Name=\"TopTabSyncLine\"", StringComparison.Ordinal)
            && mainXaml.Contains("x:Name=\"RailDividerSyncLine\"", StringComparison.Ordinal)
            && mainXaml.Contains("x:Name=\"RailTrailDroplet1\"", StringComparison.Ordinal)
            && mainXaml.Contains("x:Name=\"RailTrailDroplet2\"", StringComparison.Ordinal),
            "MainWindow.xaml T-birleşimi veya 2 parçalı damla öğeleri eksik.");
        Assert(motionCs.Contains("_railAnimSeq", StringComparison.Ordinal)
            && motionCs.Contains("AnimateDrawCheckmark", StringComparison.Ordinal)
            && motionCs.Contains("AnimateSlidingPill", StringComparison.Ordinal)
            && motionCs.Contains("AnimateScanSweep", StringComparison.Ordinal),
            "UiMotionHelper.cs Faz 2.5B animasyon yardımcıları eksik.");

        // 2. OverviewView Sistem Durumu (ReBAR/HVCI/TRIM/HPET) + Seçenek A RecessedApprovalStyle
        Assert(overviewXaml.Contains("x:Name=\"BtnSystemStatusCard\"", StringComparison.Ordinal)
            && overviewXaml.Contains("x:Name=\"TxtStatusReBarVal\"", StringComparison.Ordinal)
            && overviewXaml.Contains("x:Name=\"TxtStatusHvciVal\"", StringComparison.Ordinal)
            && overviewXaml.Contains("x:Name=\"TxtStatusTrimVal\"", StringComparison.Ordinal)
            && overviewXaml.Contains("x:Name=\"TxtStatusHpetVal\"", StringComparison.Ordinal)
            && overviewXaml.Contains("Style=\"{StaticResource RecessedApprovalStyle}\"", StringComparison.Ordinal),
            "OverviewView.xaml Sistem Durumu veya RecessedApprovalStyle bağlantısı eksik.");

        // 3. 3 sekmede segment kayan hap + TR/EN kayan hap
        Assert(mainXaml.Contains("x:Name=\"LangTogglePill\"", StringComparison.Ordinal)
            && optXaml.Contains("x:Name=\"OptSegmentPill\"", StringComparison.Ordinal)
            && diagXaml.Contains("x:Name=\"DiagSegmentPill\"", StringComparison.Ordinal)
            && maintXaml.Contains("x:Name=\"MaintSegmentPill\"", StringComparison.Ordinal),
            "TR/EN veya 3 sekmedeki kayan segment haplarından biri eksik.");

        // 4. src/TrueTick genelinde 0 adet RepeatBehavior="Forever", BlurEffect, BitmapCache
        foreach (string file in Directory.GetFiles(srcDir!, "*.*", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && !file.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
                continue;

            string content = File.ReadAllText(file);
            Assert(!content.Contains("RepeatBehavior=\"Forever\"", StringComparison.Ordinal),
                $"Yasaklı RepeatBehavior='Forever' tespit edildi: {file}");
            Assert(!content.Contains("BlurEffect", StringComparison.Ordinal),
                $"Yasaklı BlurEffect tespit edildi: {file}");
            Assert(!content.Contains("BitmapCache", StringComparison.Ordinal),
                $"Yasaklı BitmapCache tespit edildi: {file}");
        }
    }

    private static void Test120_Phase25cZeroFreezeFixedWindowOvershootLogoIntroCheckmarkAndLazyRender()
    {
        string? dir = AppContext.BaseDirectory;
        string? srcDir = null;
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir, "src", "TrueTick");
            if (File.Exists(Path.Combine(candidate, "TrueTick.csproj")))
            {
                srcDir = candidate;
                break;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        Assert(srcDir is not null, "src/TrueTick bulunamadı.");

        string appXaml = File.ReadAllText(Path.Combine(srcDir!, "App.xaml"));
        string mainXaml = File.ReadAllText(Path.Combine(srcDir!, "MainWindow.xaml"));
        string mainCs = File.ReadAllText(Path.Combine(srcDir!, "MainWindow.xaml.cs"));
        string motionCs = File.ReadAllText(Path.Combine(srcDir!, "Services", "UiMotionHelper.cs"));
        string overviewXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "OverviewView.xaml"));
        string overviewCs = File.ReadAllText(Path.Combine(srcDir!, "Views", "OverviewView.xaml.cs"));
        string optCs = File.ReadAllText(Path.Combine(srcDir!, "Views", "OptimizationsView.xaml.cs"));
        string diagCs = File.ReadAllText(Path.Combine(srcDir!, "Views", "DiagnosticsView.xaml.cs"));
        string maintCs = File.ReadAllText(Path.Combine(srcDir!, "Views", "MaintenanceView.xaml.cs"));

        // 1. Sabit pencere (CanMinimize + ResizeBorderThickness=0) ve BtnMaximizeRestore kaldırılmış olmalı
        Assert(mainXaml.Contains("ResizeMode=\"CanMinimize\"", StringComparison.Ordinal)
            && mainXaml.Contains("ResizeBorderThickness=\"0\"", StringComparison.Ordinal)
            && !mainXaml.Contains("BtnMaximizeRestore", StringComparison.Ordinal)
            && !mainCs.Contains("BtnMaximizeRestore", StringComparison.Ordinal),
            "MainWindow sabit 1160x720 (CanMinimize, ResizeBorderThickness=0, BtnMaximizeRestore yok) kuralını sağlamalıydı.");

        // 2. App.xaml içinde 0 adet DrawingBrush ve önbellekli sıfır-tahsisli rail fırçaları
        Assert(!appXaml.Contains("DrawingBrush", StringComparison.Ordinal),
            "App.xaml içinde yazılım tile rasterizasyonu yapan DrawingBrush kalmamalıydı.");
        Assert(mainCs.Contains("_railTabVisuals", StringComparison.Ordinal)
            && !mainCs.Contains("CreateActiveRailTabBrushes", StringComparison.Ordinal),
            "MainWindow.xaml.cs her tıklamada fırça tahsis etmek yerine _railTabVisuals önbelleğini kullanmalıydı.");

        // 3. Kayan damla hedef taşması (DoubleAnimationUsingKeyFrames) + paralel 900 ms vektör LogoIntroOverlay
        int animIdx = motionCs.IndexOf("public static void AnimateRailIndicator(", StringComparison.Ordinal);
        Assert(animIdx >= 0, "AnimateRailIndicator bulunamadı.");
        string animSlice = motionCs.Substring(animIdx, Math.Min(3500, motionCs.Length - animIdx));
        Assert(animSlice.Contains("DoubleAnimationUsingKeyFrames", StringComparison.Ordinal)
            && animSlice.Contains("overshoot", StringComparison.OrdinalIgnoreCase),
            "AnimateRailIndicator içinde DoubleAnimationUsingKeyFrames overshoot bulunamadı.");
        Assert(UiMotionHelper.LogoIntroTotalDurationMs == 900
            && UiMotionHelper.LogoIntroFadeInMs == 260
            && UiMotionHelper.LogoIntroHoldMs == 360
            && UiMotionHelper.LogoIntroFadeOutMs == 280
            && motionCs.Contains("public static void AnimateLogoIntro(", StringComparison.Ordinal)
            && mainXaml.Contains("x:Name=\"LogoIntroOverlay\"", StringComparison.Ordinal)
            && mainXaml.Contains("Source=\"{StaticResource TrueTickLogoImage}\"", StringComparison.Ordinal),
            "900 ms (260/360/280 ms) vektör LogoIntroOverlay ve AnimateLogoIntro eksik.");

        // 3b. STA reduced-motion doğrulaması: ClientAreaAnimation=false iken LogoIntroOverlay anında kapanmalı
        Exception? staErr = null;
        var sta = new System.Threading.Thread(() =>
        {
            try
            {
                var ov = new System.Windows.Controls.Grid { Visibility = System.Windows.Visibility.Visible, Opacity = 1.0 };
                var content = new System.Windows.Controls.StackPanel();
                bool doneCalled = false;
                UiMotionHelper.AnimateLogoIntro(ov, content, onCompleted: () => doneCalled = true, clientAreaAnimationOverride: false);
                Assert(doneCalled && ov.Visibility == System.Windows.Visibility.Collapsed && ov.Opacity == 0.0 && !ov.IsHitTestVisible,
                    "ClientAreaAnimation=false iken AnimateLogoIntro overlay'i anında kapatmalıydı.");
            }
            catch (Exception ex)
            {
                staErr = ex;
            }
        });
        sta.SetApartmentState(System.Threading.ApartmentState.STA);
        sta.Start();
        sta.Join();
        if (staErr is not null)
            throw staErr;

        // 4. Ortak ScanButtonFeedbackController _awaitingMouseLeave tik koruması + PathRescanCheck StrokeDashOffset="10"
        Assert(motionCs.Contains("public sealed class ScanButtonFeedbackController", StringComparison.Ordinal)
            && motionCs.Contains("_awaitingMouseLeave", StringComparison.Ordinal)
            && overviewCs.Contains("_rescanController", StringComparison.Ordinal)
            && overviewXaml.Contains("x:Name=\"PathRescanCheck\" Style=\"{StaticResource AnimatedCheckmarkPathStyle}\" StrokeDashOffset=\"10\"", StringComparison.Ordinal),
            "OverviewView Sistemi Tara tik koruması (ScanButtonFeedbackController / _awaitingMouseLeave / StrokeDashOffset=10) eksik.");

        // 5. 4 View içinde _needsRefresh + IsVisibleChanged lazy render
        foreach (var (name, code) in new[]
        {
            ("OverviewView", overviewCs),
            ("OptimizationsView", optCs),
            ("DiagnosticsView", diagCs),
            ("MaintenanceView", maintCs)
        })
        {
            Assert(code.Contains("_needsRefresh", StringComparison.Ordinal)
                && code.Contains("IsVisibleChanged", StringComparison.Ordinal),
                $"{name} içinde _needsRefresh + IsVisibleChanged lazy render eksik.");
        }

        // 6. MaintenanceView 5 kategorili taranmamış önizleme (sıfır disk taraması)
        var unscanned = SafeTempCleanupModule.BuildUnscannedCategories(isAdmin: false, isCrossAccountElevation: false);
        Assert(unscanned.Count == 5 && unscanned.All(c => !c.IsScanned && c.TotalBytes == 0),
            "BuildUnscannedCategories 5 taranmamış kategori döndürmeliydi.");

        // 7. Faz 2.5D/E: OverviewView 2+1 kilitli ızgara (4x1 Sistem Durumu), BtnRescan MinWidth="134", manuel tik ayrımı ve alt RAPORLAR
        Assert(overviewXaml.Contains("x:Name=\"BtnSystemStatusCard\"", StringComparison.Ordinal)
            && overviewXaml.Contains("Grid.ColumnSpan=\"2\"", StringComparison.Ordinal)
            && overviewXaml.Contains("<UniformGrid Columns=\"4\" Rows=\"1\"", StringComparison.Ordinal)
            && overviewXaml.Contains("x:Name=\"BtnRescan\"", StringComparison.Ordinal)
            && overviewXaml.Contains("MinWidth=\"134\"", StringComparison.Ordinal),
            "OverviewView 2+1 kilitli ızgara (4x1 Sistem Durumu) veya BtnRescan MinWidth=134 eksik.");
        Assert(overviewCs.Contains("public void MarkManualScanRequested()", StringComparison.Ordinal)
            && mainCs.Contains("OverviewViewControl.MarkManualScanRequested()", StringComparison.Ordinal),
            "Manuel tarama / F5 tik ayrımı (MarkManualScanRequested) eksik.");
        Assert(mainXaml.Contains("x:Name=\"PanelRailReports\" Grid.Row=\"2\"", StringComparison.Ordinal)
            && mainXaml.Contains("<StackPanel Grid.Row=\"3\"", StringComparison.Ordinal),
            "MainWindow sol rail RAPORLAR alt yerleşimi (Grid.Row=2) eksik.");
    }

    private static void Test121_Phase25eSingleLayerGlowButtonCenteringRail1bOverview2bAndSixScanButtons()
    {
        string? dir = AppContext.BaseDirectory;
        string? srcDir = null;
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir, "src", "TrueTick");
            if (File.Exists(Path.Combine(candidate, "TrueTick.csproj")))
            {
                srcDir = candidate;
                break;
            }
            dir = Directory.GetParent(dir)?.FullName;
        }
        Assert(srcDir is not null, "src/TrueTick bulunamadı.");

        string appXaml = File.ReadAllText(Path.Combine(srcDir!, "App.xaml"));
        string mainXaml = File.ReadAllText(Path.Combine(srcDir!, "MainWindow.xaml"));
        string mainCs = File.ReadAllText(Path.Combine(srcDir!, "MainWindow.xaml.cs"));
        string overviewXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "OverviewView.xaml"));
        string overviewCs = File.ReadAllText(Path.Combine(srcDir!, "Views", "OverviewView.xaml.cs"));
        string optXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "OptimizationsView.xaml"));
        string optCs = File.ReadAllText(Path.Combine(srcDir!, "Views", "OptimizationsView.xaml.cs"));
        string diagXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "DiagnosticsView.xaml"));
        string diagCs = File.ReadAllText(Path.Combine(srcDir!, "Views", "DiagnosticsView.xaml.cs"));
        string maintXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "MaintenanceView.xaml"));
        string maintCs = File.ReadAllText(Path.Combine(srcDir!, "Views", "MaintenanceView.xaml.cs"));
        string backupsXaml = File.ReadAllText(Path.Combine(srcDir!, "Views", "BackupsView.xaml"));

        // 1. Buton hizalama & ortalama (TemplateBinding) + RailNavButtonStyle 42 px & simetrik 10,0,10,0 padding
        Assert(appXaml.Contains("HorizontalAlignment=\"{TemplateBinding HorizontalContentAlignment}\"", StringComparison.Ordinal)
            && appXaml.Contains("VerticalAlignment=\"{TemplateBinding VerticalContentAlignment}\"", StringComparison.Ordinal)
            && appXaml.Contains("<Setter Property=\"Height\" Value=\"42\"/>", StringComparison.Ordinal)
            && appXaml.Contains("<Setter Property=\"Padding\" Value=\"10,0,10,0\"/>", StringComparison.Ordinal),
            "App.xaml buton TemplateBinding ortalama veya RailNavButtonStyle 42 px / 10,0,10,0 padding eksik.");

        // 2. Tek Katman Işık + Faz 2.5F/G kalibrasyonu: iç satırları koyu nötr olan Tanılama/Bakım/Yedekler kartları sakin sekme ışığını taşır
        Assert(overviewXaml.Contains("Background=\"{StaticResource CardSurfaceNeutralBrush}\"", StringComparison.Ordinal)
            && optXaml.Contains("Background=\"{StaticResource CardSurfaceNeutralBrush}\"", StringComparison.Ordinal)
            && diagXaml.Contains("x:Name=\"PanelMsi\" Grid.Row=\"2\" Style=\"{StaticResource CardBorderStyle}\" Background=\"{StaticResource CardSurfaceDiagnosticsBrush}\"", StringComparison.Ordinal)
            && diagXaml.Contains("Grid.Row=\"0\" Style=\"{StaticResource CardBorderStyle}\" Background=\"{StaticResource CardSurfaceNeutralBrush}\"", StringComparison.Ordinal)
            && maintXaml.Contains("Background=\"{StaticResource CardSurfaceMaintenanceBrush}\"", StringComparison.Ordinal)
            && maintXaml.Contains("Background=\"{StaticResource CardSurfaceNeutralBrush}\"", StringComparison.Ordinal)
            && backupsXaml.Contains("Background=\"{StaticResource CardSurfaceBackupsBrush}\"", StringComparison.Ordinal)
            && backupsXaml.Contains("x:Name=\"PanelBackupDiff\" Grid.Row=\"3\" Style=\"{StaticResource CardBorderStyle}\" Background=\"{StaticResource CardSurfaceBackupsBrush}\"", StringComparison.Ordinal),
            "Tek Katman Işık / Faz 2.5G Tanılama-Bakım-Yedekler kart ışığı kurallarından biri eksik.");

        // 2b. Faz 2.5G: Tanılama sekmesinde klasik yeşil (EmeraldAccent) + nötr gümüş (RailTextDefault), sıfır TechAccentFg / DiagnosticsValueBrush, Badge ölçüm kutusu sol üstte, 24 ms damla & jank korumaları
        Assert(!appXaml.Contains("x:Key=\"DiagnosticsValueBrush\"", StringComparison.Ordinal)
            && !diagXaml.Contains("DiagnosticsValueBrush", StringComparison.Ordinal)
            && !diagCs.Contains("DiagnosticsValueBrush", StringComparison.Ordinal)
            && !diagXaml.Contains("TechAccentFg", StringComparison.Ordinal)
            && !diagCs.Contains("TechAccentFg", StringComparison.Ordinal)
            && diagXaml.Contains("Foreground=\"{StaticResource EmeraldAccent}\"", StringComparison.Ordinal)
            && diagXaml.Contains("Foreground=\"{StaticResource RailTextDefault}\"", StringComparison.Ordinal)
            && diagCs.Contains("FindResource(\"EmeraldAccent\")", StringComparison.Ordinal),
            "DiagnosticsView Faz 2.5G EmeraldAccent + RailTextDefault renk ayrımı veya DiagnosticsValueBrush temizliği eksik.");
        Assert(diagXaml.Contains("x:Name=\"BadgeTimerDone\"", StringComparison.Ordinal)
            && diagXaml.Contains("x:Name=\"BadgeMouseDone\"", StringComparison.Ordinal)
            && diagXaml.Contains("Panel.ZIndex=\"2\"", StringComparison.Ordinal),
            "DiagnosticsView BadgeTimerDone/BadgeMouseDone Row 2 ölçüm kutusu sol üst yerleşimi eksik.");
        Assert(UiMotionHelper.RailDropletDetachDelayMs == 24,
            $"RailDropletDetachDelayMs 24 ms olmalıydı, mevcut: {UiMotionHelper.RailDropletDetachDelayMs}.");
        Assert(mainXaml.Contains("UseLayoutRounding=\"False\"", StringComparison.Ordinal)
            && optXaml.Contains("UseLayoutRounding=\"False\"", StringComparison.Ordinal)
            && diagXaml.Contains("UseLayoutRounding=\"False\"", StringComparison.Ordinal)
            && maintXaml.Contains("UseLayoutRounding=\"False\"", StringComparison.Ordinal)
            && mainCs.Contains("SyncActiveMonitorFrameRate(", StringComparison.Ordinal)
            && mainCs.Contains("EnumDisplaySettingsW(", StringComparison.Ordinal)
            && mainCs.Contains("if (LogModalOverlay.Visibility == Visibility.Visible)", StringComparison.Ordinal)
            && !mainCs.Contains("if (index == 4)\r\n            BackupsViewControl.RefreshBackups();", StringComparison.Ordinal)
            && !mainCs.Contains("if (index == 4)\n            BackupsViewControl.RefreshBackups();", StringComparison.Ordinal)
            && overviewCs.Contains("_hasRenderedOnce", StringComparison.Ordinal)
            && optCs.Contains("_hasRenderedOnce", StringComparison.Ordinal)
            && diagCs.Contains("_hasRenderedOnce", StringComparison.Ordinal)
            && maintCs.Contains("_hasRenderedOnce", StringComparison.Ordinal),
            "Faz 2.5G jank korumaları (dinamik Hz, UseLayoutRounding=False, _hasRenderedOnce, AppendLog/Backups temizliği) eksik.");

        // 3. Sol Rail 1B: 17x17 Viewbox ikon yuvaları (28 px kolon), 22 px damla ve Yedek Klasörü kısayolu
        Assert(mainXaml.Contains("x:Name=\"RailActiveIndicator\"\r\n                                Width=\"3\"\r\n                                Height=\"22\"", StringComparison.Ordinal)
               || mainXaml.Contains("x:Name=\"RailActiveIndicator\"\n                                Width=\"3\"\n                                Height=\"22\"", StringComparison.Ordinal),
            "RailActiveIndicator Height='22' bulunamadı.");
        Assert(mainXaml.Contains("<ColumnDefinition Width=\"28\"/>", StringComparison.Ordinal)
            && mainXaml.Contains("Width=\"17\" Height=\"17\"", StringComparison.Ordinal)
            && mainXaml.Contains("x:Name=\"BtnOpenBackupFolder\"", StringComparison.Ordinal)
            && mainCs.Contains("private void BtnOpenBackupFolder_Click(", StringComparison.Ordinal)
            && mainCs.Contains("_session.BackupManager.BackupsDirectory", StringComparison.Ordinal),
            "Sol rail 1B (28 px kolon, 17x17 Viewbox ikon, BtnOpenBackupFolder) eksik.");

        // 4. OverviewView 2B: 1 veya 2 öncelikli eylemde sakin alt durum notu
        Assert(overviewXaml.Contains("x:Name=\"BorderOtherFindingsClean\"", StringComparison.Ordinal)
            && overviewXaml.Contains("OverviewNoOtherWarnings", StringComparison.Ordinal)
            && overviewCs.Contains("actions.Count is 1 or 2", StringComparison.Ordinal),
            "OverviewView 2B (BorderOtherFindingsClean / 1 veya 2 eylem kuralı) eksik.");

        // 5. Tüm 6 tarama/yenile butonunda ortak ScanButtonFeedbackController + sabit MinWidth + StrokeDashOffset="10"
        Assert(overviewXaml.Contains("MinWidth=\"134\"", StringComparison.Ordinal) && overviewCs.Contains("new ScanButtonFeedbackController(", StringComparison.Ordinal),
            "OverviewView BtnRescan standart kontrolü başarısız.");
        Assert(optXaml.Contains("MinWidth=\"130\"", StringComparison.Ordinal)
            && optXaml.Contains("PathScanGamesCheck", StringComparison.Ordinal)
            && optCs.Contains("_scanGamesController", StringComparison.Ordinal),
            "OptimizationsView BtnScanGames standart kontrolü başarısız.");
        Assert(diagXaml.Contains("MinWidth=\"198\"", StringComparison.Ordinal)
            && diagXaml.Contains("PathScanEventCheck", StringComparison.Ordinal)
            && diagXaml.Contains("MinWidth=\"122\"", StringComparison.Ordinal)
            && diagXaml.Contains("PathRefreshMsiCheck", StringComparison.Ordinal)
            && diagCs.Contains("_scanEventController", StringComparison.Ordinal)
            && diagCs.Contains("_refreshMsiController", StringComparison.Ordinal),
            "DiagnosticsView BtnScanEventDriver / BtnRefreshMsi standart kontrolü başarısız.");
        Assert(maintXaml.Contains("MinWidth=\"122\"", StringComparison.Ordinal)
            && maintXaml.Contains("PathRefreshStartupCheck", StringComparison.Ordinal)
            && maintXaml.Contains("MinWidth=\"144\"", StringComparison.Ordinal)
            && maintXaml.Contains("PathScanTempCheck", StringComparison.Ordinal)
            && maintCs.Contains("_refreshStartupController", StringComparison.Ordinal)
            && maintCs.Contains("_scanTempController", StringComparison.Ordinal),
            "MaintenanceView BtnRefreshStartup / BtnScanTempCategories standart kontrolü başarısız.");

        // 6. OptimalStatusText çift tik temizliği (✓ yok, Strings.CardActive korunur) ve MaintenanceSubtitle güncelliği
        var prevLang = LocalizationService.CurrentLanguage;
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_Test121_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);
            var engine = new OptimizationEngine(bm);
            var session = new AppSession(bm, engine);
            var hw = CreateMockHardware(false, 1);
            var optimalMod = new OptimizationModuleStatus(
                Id: "test_opt",
                Title: "Test",
                Category: "Sistem",
                ShortSummary: "Özet",
                EngineeringNote: "Not",
                State: ModuleState.Optimal,
                StateLabel: StateLabels.Aktif,
                RequiresAdmin: false,
                DiffRows: Array.Empty<SettingDiffRow>(),
                AffectedItems: Array.Empty<string>(),
                AutoRecommended: true,
                Tier: ModuleTier.Recommended);
            session.UpdateSnapshot(hw, new[] { optimalMod }, recomputeSortOrder: false);

            foreach (var lang in new[] { AppLanguage.Tr, AppLanguage.En })
            {
                LocalizationService.SetLanguage(lang, persist: false);
                var cards = TrueTick.Views.ViewPresentationHelper.BuildModuleCardViews(session, ModuleTier.Recommended, _ => System.Windows.Media.Brushes.Transparent);
                Assert(cards.Count == 1
                    && !string.IsNullOrWhiteSpace(cards[0].OptimalStatusText)
                    && !cards[0].OptimalStatusText.Contains('✓'),
                    $"OptimalStatusText içinde çift tik oluşturacak '✓' karakteri bulunmamalıydı ({lang}): '{cards[0].OptimalStatusText}'");
                Assert(Strings.CardActive.Contains('✓'), "Strings.CardActive korunmalıydı.");

                string mSub = Strings.MaintenanceSubtitle;
                Assert(!mSub.Contains("MSI", StringComparison.OrdinalIgnoreCase)
                    && !mSub.Contains("2-tier", StringComparison.OrdinalIgnoreCase)
                    && !mSub.Contains("2 kademeli", StringComparison.OrdinalIgnoreCase),
                    $"MaintenanceSubtitle güncel olmalıydı ({lang}): '{mSub}'");
            }
        }
        finally
        {
            LocalizationService.SetLanguage(prevLang, persist: false);
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static void TestCiLiveIsolatedHkcuBackupRestore()
    {
        string testSubKey = $@"Software\TrueTick_CI_Test_{Guid.NewGuid():N}";
        string tempDir = Path.Combine(Path.GetTempPath(), $"TrueTick_CI_HKCU_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var bm = new BackupManager(tempDir);

            // 1. Mevcut olmayan değer için başlangıç yedeği al, yaz, doğrula
            var capNew = BackupManager.CaptureRegistryValue("HKCU", testSubKey, "NewDword", false, "ci_live_test");
            Assert(!capNew.Existed, "Yeni anahtar başlangıçta Existed=false olmalıydı.");

            ModuleHelpers.WriteRegDword("HKCU", testSubKey, "NewDword", 42);
            ModuleHelpers.WriteRegString("HKCU", testSubKey, "ExistingStr", "OriginalVal");

            // 2. Mevcut string değerin yedeğini al, üzerine yaz, doğrula
            var capExisting = BackupManager.CaptureRegistryValue("HKCU", testSubKey, "ExistingStr", false, "ci_live_test");
            Assert(capExisting.Existed && capExisting.StringValue == "OriginalVal",
                "Mevcut değer yedeği OriginalVal yakalamalıydı.");
            ModuleHelpers.WriteRegString("HKCU", testSubKey, "ExistingStr", "ModifiedVal");

            Assert(ModuleHelpers.ReadRegDword("HKCU", testSubKey, "NewDword") == 42
                && ModuleHelpers.ReadRegString("HKCU", testSubKey, "ExistingStr") == "ModifiedVal",
                "Canlı HKCU yazımı doğrulanamadı.");

            // 3. BackupManager ile tam geri yükle ve canlı oku
            var backup = new OptimizationBackup
            {
                ModuleId = "ci_live_test",
                ModuleTitle = "CI Live HKCU Test",
                RequiresAdmin = false,
                RegistryEntries = new List<RegistryBackupEntry> { capNew, capExisting }
            };
            string saved = bm.SaveBackup(backup);
            Assert(File.Exists(saved), "Yedek dosyası kaydedilemedi.");

            var restoreRes = bm.RestoreBackup(backup, isAdmin: false, isCrossAccountElevation: false);
            Assert(restoreRes.Success, $"Canlı HKCU geri yükleme başarısız: {restoreRes.Message}");
            Assert(ModuleHelpers.ReadRegDword("HKCU", testSubKey, "NewDword") is null,
                "Existed=false olan NewDword geri yükleme sonrası silinmeliydi.");
            Assert(ModuleHelpers.ReadRegString("HKCU", testSubKey, "ExistingStr") == "OriginalVal",
                "ExistingStr geri yükleme sonrası OriginalVal değerine dönmeliydi.");
        }
        finally
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
                root.DeleteSubKeyTree(testSubKey, throwOnMissingSubKey: false);
            }
            catch { }
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static HardwareSnapshot CreateMockHardware(bool isHetero, int efficiencyClassCount)
    {
        return new HardwareSnapshot(
            DeviceTypeLabel: "Masaüstü",
            IsLaptop: false,
            CpuName: "Mock Test CPU",
            TopologyLabel: isHetero ? "Hibrit" : "Standart",
            IsHetero: isHetero,
            PhysicalCores: 8,
            LogicalProcessors: 16,
            PerformanceLogicalCount: 8,
            EfficiencyLogicalCount: isHetero ? 8 : 0,
            PerformanceMaskHex: "0x00FF",
            EfficiencyMaskHex: isHetero ? "0xFF00" : "0x0000",
            Memory: new MemorySnapshot(31.0, 12.0, 39, 2, 2, 5600, 32),
            GpuDevices: new[] { new GpuDeviceInfo("NVIDIA GeForce RTX 4070", "32.0", "01.01.2026") },
            Gpus: new[] { "NVIDIA GeForce RTX 4070" },
            GpuTopologyBadge: "Tek GPU",
            IsHybridGpu: false,
            StorageC: new StorageSnapshot("C:", "Mock NVMe", "NVMe", 950, 500, 47),
            OsInfo: new OsUptimeSnapshot("Windows 11 Pro (Build 26300)", TimeSpan.FromHours(4), "4 sa 0 dk"),
            Network: new NetworkSnapshot(true, "Ethernet", "Mock NIC", "1 Gbps"),
            StartupAppCount: 4,
            Displays: new[] { new DisplayDiagnostic(@"\\.\DISPLAY1", "DISPLAY1 (MockMon)", 2560, 1440, 240, 240, true, false) },
            ActivePowerSchemeGuid: "381b4222-f694-41f0-9685-ff5bb260df2e",
            ActivePowerSchemeName: "Balanced",
            BitLockerStatus: "Kapalı",
            BitLockerActive: false,
            HvciStatus: "Açık",
            HvciEnabled: true,
            ScannedAt: DateTime.Now,
            ScanElapsedMs: 120,
            EfficiencyClassCount: efficiencyClassCount,
            DetectedOemSuites: Array.Empty<string>(),
            DetectedAudioSuites: Array.Empty<string>());
    }
}
