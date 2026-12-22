using System.Windows;
using System.Windows.Media;
using TrueTick.Services;
using TrueTick.Services.Modules;

namespace TrueTick.Views;

public sealed record GpuCardItemView(
    string Name,
    string DriverMeta
);

public sealed record PriorityActionView(
    string IconGlyph,
    Brush IconColor,
    Brush LeftStripeBrush,
    Brush CardBackgroundBrush,
    Brush CardBorderBrush,
    string Title,
    string Detail,
    string ActionLabel,
    string ActionKey,
    Visibility AccentActionVisibility,
    Visibility StandardActionVisibility
);

public sealed record ModuleCardView(
    string Id,
    string Title,
    string CategoryLabel,
    string ShortSummary,
    ModuleAdviceKind AdviceKind,
    string CautionNote,
    Visibility CautionNoteVisibility,
    string NotNeededReason,
    Visibility NotNeededReasonVisibility,
    bool IsHkcuLocked,
    Brush CardBorderBrush,
    Brush LeftStripeBrush,
    double CardOpacity,
    string PackageLabelText,
    Visibility PackageLabelVisibility,
    Brush PackageLabelBrush,
    Visibility DriftBadgeVisibility,
    Visibility ApplyButtonVisibility,
    Visibility OptimalControlsVisibility,
    Visibility NotApplicableVisibility,
    bool CanApply,
    bool CanRevert,
    string ApplyButtonText,
    string OptimalStatusText,
    string RevertButtonText
);

public sealed record BackupRowView(
    string FilePath,
    string FileName,
    string ReadableModules,
    string SubtleSubtitle,
    string MetaText,
    bool IsRestored,
    string StatusBadgeText,
    Visibility StatusBadgeVisibility,
    Brush StatusBadgeForeground,
    Brush StatusBadgeBackground,
    double RowOpacity
);

public sealed record BackupDiffGroupView(
    string ModuleId,
    string GroupTitle,
    bool CanRevertModule,
    Visibility RevertButtonVisibility,
    IReadOnlyList<BackupDiffRow> Rows
);

public sealed record InstalledGameCardView(
    string Id,
    string Title,
    string StoreLabel,
    string ExeDisplay,
    bool HasExe,
    bool NeedsExeConfirm,
    bool IsHybridGpu,
    bool CanModifyDirectX,
    string DirectXLockToolTip,
    bool HighPerfGpuActive,
    string HighPerfGpuLabel,
    Brush HighPerfGpuBg,
    Brush HighPerfGpuFg,
    bool FlipActive,
    string FlipLabel,
    Brush FlipBg,
    Brush FlipFg,
    int? AutoHdrValue,
    string AutoHdrLabel,
    Brush AutoHdrBg,
    Brush AutoHdrFg,
    Visibility RemoveManualVisibility
);

public sealed record StartupEntryRowView(
    string Id,
    string Name,
    string SourceLabel,
    string CommandDisplay,
    string StateLabel,
    Brush StateForeground,
    Brush LeftStripeBrush,
    Visibility CriticalBadgeVisibility,
    string CriticalReasonToolTip,
    string ActionButtonText,
    bool CanToggle,
    string ActionToolTip,
    bool TargetEnable
);

public sealed record MsiDeviceRowView(
    string DeviceName,
    string Category,
    string MsiStatusLabel,
    Brush StatusForeground,
    Brush StatusBackground,
    string PriorityLabel,
    string PnpInstancePath
);

public sealed record DeterministicProofRowView(
    string Label,
    string Value,
    Brush ValueForeground
);

public sealed record SystemEventRowView(
    string TimestampText,
    string CategoryBadge,
    Brush BadgeBg,
    Brush BadgeFg,
    string SourceAndId,
    string Summary
);

public sealed record DriverAgeRowView(
    string RoleLabel,
    string DeviceName,
    string VersionText,
    string DateAgeText,
    Visibility OldBadgeVisibility
);

public sealed record TempCleanupCategoryRowView(
    TempCleanupCategoryId Id,
    string Title,
    string Description,
    string SizeMeta,
    bool IsChecked,
    bool IsEnabled,
    string? LockReason,
    Visibility LockBadgeVisibility,
    string WarningNote,
    Visibility WarningVisibility
);

public sealed record DryRunDiffRowView(
    string ModuleTitle,
    string Label,
    string CurrentValue,
    string TargetValue,
    string SourcePath
);

public sealed record HealthStepperRowView(
    int StepIndex,
    string Title,
    string EstimateLabel,
    string StateGlyph,
    Brush IndicatorBrush,
    Brush TitleForeground,
    Brush CardBackgroundBrush
);

internal static class ViewPresentationHelper
{
    public static List<ModuleCardView> BuildModuleCardViews(
        AppSession session,
        ModuleTier tier,
        Func<string, Brush> resolveBrush)
    {
        var tierMods = session.GetOrderedModulesForTier(tier);
        return BuildModuleCardViewsFromList(session, tierMods, resolveBrush);
    }

    public static (List<ModuleCardView> Primary, List<ModuleCardView> NotNeeded) BuildPartitionedModuleCardViews(
        AppSession session,
        ModuleTier tier,
        Func<string, Brush> resolveBrush)
    {
        var ordered = session.GetOrderedModulesForTier(tier);
        var (primaryMods, notNeededMods) = AdvisorEngine.PartitionTierModules(ordered, session.Hardware);
        return (
            BuildModuleCardViewsFromList(session, primaryMods, resolveBrush),
            BuildModuleCardViewsFromList(session, notNeededMods, resolveBrush));
    }

    private static List<ModuleCardView> BuildModuleCardViewsFromList(
        AppSession session,
        IReadOnlyList<OptimizationModuleStatus> mods,
        Func<string, Brush> resolveBrush)
    {
        var borderSubtle = resolveBrush("BorderSubtle");
        var borderAccent = resolveBrush("AccentSubtleBorder");
        var borderWarn = resolveBrush("StatusWarnBorder");
        var emeraldBrush = resolveBrush("EmeraldAccent");
        var manualStripeBrush = resolveBrush("ManualStripeBrush");
        bool anyBusy = session.IsOperationBusy;

        return mods.Select(m =>
        {
            var advice = session.ClassifyModule(m);
            bool isThisBusy = string.Equals(session.BusyModuleId, m.Id, StringComparison.Ordinal);
            bool isRecentlyApplied = string.Equals(session.RecentlyAppliedModuleId, m.Id, StringComparison.Ordinal);
            bool isApplicable = advice.Kind != ModuleAdviceKind.NotNeeded && m.State != ModuleState.NotApplicable;

            bool canApply = !anyBusy && !m.IsHkcuLocked && isApplicable && m.State == ModuleState.Improvable;
            bool canRevert = !anyBusy && !m.IsHkcuLocked && isApplicable && (
                m.Tier == ModuleTier.Maintenance
                    ? m.HasBackup
                    : (m.State == ModuleState.Optimal || m.HasBackup));

            string applyLabel = isThisBusy && !session.IsBusyRevert
                ? Strings.ApplyingButton
                : (isRecentlyApplied
                    ? Strings.AppliedCheckButton
                    : (m.Tier == ModuleTier.Maintenance ? Strings.CardRun : Strings.CardApply));

            string optimalText = (isRecentlyApplied ? Strings.AppliedCheckButton : Strings.CardActive)
                .Replace("✓", string.Empty, StringComparison.Ordinal)
                .Trim();

            Brush leftStripe = Brushes.Transparent;
            string packageText = string.Empty;
            Visibility packageVis = Visibility.Collapsed;
            Brush packageBrush = emeraldBrush;

            if (m.Tier == ModuleTier.Recommended && m.State == ModuleState.Improvable)
            {
                if (m.AutoRecommended && !m.IsHkcuLocked)
                {
                    leftStripe = emeraldBrush;
                    packageText = Strings.CardPackage;
                    packageVis = Visibility.Visible;
                    packageBrush = emeraldBrush;
                }
                else
                {
                    leftStripe = manualStripeBrush;
                    packageText = Strings.CardManual;
                    packageVis = Visibility.Visible;
                    packageBrush = manualStripeBrush;
                }
            }
            else if (advice.Kind == ModuleAdviceKind.Caution)
            {
                leftStripe = manualStripeBrush;
            }

            double cardOpacity = (m.State == ModuleState.Optimal || advice.Kind == ModuleAdviceKind.NotNeeded) ? 0.72 : 1.0;

            Brush cardBorder = m.State == ModuleState.Optimal
                ? borderAccent
                : (m.IsHkcuLocked ? borderWarn : borderSubtle);

            string cautionNote = advice.Kind == ModuleAdviceKind.Caution ? (advice.CautionNote ?? string.Empty) : string.Empty;
            string notNeededReason = advice.Kind == ModuleAdviceKind.NotNeeded ? (advice.NotNeededReason ?? string.Empty) : string.Empty;

            return new ModuleCardView(
                Id: m.Id,
                Title: m.Title,
                CategoryLabel: m.Category,
                ShortSummary: m.ShortSummary,
                AdviceKind: advice.Kind,
                CautionNote: cautionNote,
                CautionNoteVisibility: string.IsNullOrWhiteSpace(cautionNote) ? Visibility.Collapsed : Visibility.Visible,
                NotNeededReason: notNeededReason,
                NotNeededReasonVisibility: string.IsNullOrWhiteSpace(notNeededReason) ? Visibility.Collapsed : Visibility.Visible,
                IsHkcuLocked: m.IsHkcuLocked,
                CardBorderBrush: cardBorder,
                LeftStripeBrush: leftStripe,
                CardOpacity: cardOpacity,
                PackageLabelText: packageText,
                PackageLabelVisibility: packageVis,
                PackageLabelBrush: packageBrush,
                DriftBadgeVisibility: m.IsDrifted ? Visibility.Visible : Visibility.Collapsed,
                ApplyButtonVisibility: m.State == ModuleState.Improvable ? Visibility.Visible : Visibility.Collapsed,
                OptimalControlsVisibility: m.State == ModuleState.Optimal ? Visibility.Visible : Visibility.Collapsed,
                NotApplicableVisibility: advice.Kind == ModuleAdviceKind.NotNeeded ? Visibility.Visible : Visibility.Collapsed,
                CanApply: canApply,
                CanRevert: canRevert,
                ApplyButtonText: applyLabel,
                OptimalStatusText: optimalText,
                RevertButtonText: isThisBusy && session.IsBusyRevert ? Strings.CardReverting : Strings.CardRevert);
        }).ToList();
    }

    public static (string Header, string Body, bool IsAmberTone) BuildPersonalImpactGuidance(OptimizationModuleStatus m)
    {
        bool en = LocalizationService.IsEnglish;

        if (m.IsHkcuLocked)
        {
            return (Strings.CrossAccountAdminBadge, Strings.CrossAccountHkcuLockReason, true);
        }

        if (m.State == ModuleState.NotApplicable)
        {
            return en
                ? ("Not needed on this PC",
                    "Your hardware or driver setup does not need this optimization, so automatic and manual application are disabled.",
                    false)
                : ("Bu sistemde gerek yok",
                    "Donanım veya sürücü yapılandırmanız bu ayara ihtiyaç duymadığı için otomatik ve tekil uygulama kapalı tutulur.",
                    false);
        }

        if (m.Tier == ModuleTier.Recommended)
        {
            if (m.AutoRecommended)
            {
                string extra = m.Id switch
                {
                    OptimizationEngine.ModWinGamePrioNet => en
                        ? "Personal impact: Adjusts Windows foreground scheduler quantum and MMCSS Games priority without altering visuals or personal preferences; requires a restart for full effect."
                        : "Kişisel ayarlara etkisi: Görsel kaliteyi veya uygulama tercihlerini bozmadan Windows ön plan zamanlayıcısı ve MMCSS Games önceliğini ayarlar; tam etki için yeniden başlatma gerekir.",
                    OptimizationEngine.ModMouseRawPrecision => en
                        ? "Personal impact: Disables Windows pointer acceleration (Enhance pointer precision) immediately. Modern games mostly use Raw Input (WM_INPUT), so this mainly affects the desktop cursor, game menus, and legacy titles."
                        : "Kişisel ayarlara etkisi: Windows fare ivmesini (işaretçi hassasiyetini artır) anında kapatır. Modern oyunların çoğu Raw Input (WM_INPUT) kullandığından esasen masaüstü imlecini, oyun menülerini ve eski oyunları etkiler.",
                    OptimizationEngine.ModNvmeApst => en
                        ? "Personal impact: Prevents NVMe SSD aggressive idle sleep on AC power to avoid wake-up stutters; battery power settings are untouched."
                        : "Kişisel ayarlara etkisi: Prizde çalışırken NVMe SSD'nin agresif uyku moduna geçip takılma yaratmasını önler; pil ayarlarına dokunmaz.",
                    OptimizationEngine.ModUsbPowerGuard => en
                        ? "Personal impact: Disables USB selective suspend and USB 3 link power saving on AC power to keep mice, headsets, and DACs awake; battery settings are untouched."
                        : "Kişisel ayarlara etkisi: Prizde USB seçmeli askıya alma ve USB 3 bağlantı güç tasarrufunu kapatarak fare, kulaklık ve ses cihazlarının uyumasını önler; pil ayarlarına dokunmaz.",
                    OptimizationEngine.ModHybridCpuEpp => en
                        ? "Personal impact: Tunes AC P-Core/E-Core EPP and P-Core latency hints (and clears Efficiency lock if active) without touching core parking or battery mode; OEM suite profile switches may reset it."
                        : "Kişisel ayarlara etkisi: Çekirdek park etmeye ve pil moduna dokunmadan prizde P-Core/E-Core EPP ve gecikme ipuçlarını ayarlar; OEM yazılımında profil değiştirmek bu değerleri sıfırlayabilir.",
                    OptimizationEngine.ModGpuPresentationHygiene => en
                        ? "Personal impact: Keeps HAGS (required for NVIDIA DLSS Frame Generation; reboot required) and DX12 Fullscreen Optimizations active without changing ShadowPlay/Instant Replay or visual quality."
                        : "Kişisel ayarlara etkisi: HAGS (NVIDIA DLSS Frame Generation için gereklidir; yeniden başlatma gerekir) ve DX12 Tam Ekran İyileştirmelerini etkin tutar; ShadowPlay/Instant Replay veya görsel kaliteye dokunmaz.",
                    OptimizationEngine.ModGameModeDvr => en
                        ? "Personal impact: Enables Windows Game Mode and turns off Xbox Game Bar background DVR clip recording; if you rely on Win+G background recording, revert this module."
                        : "Kişisel ayarlara etkisi: Windows Oyun Modu'nu açar ve Xbox Game Bar arka plan DVR kaydını kapatır; Win+G arka plan kaydını kullanıyorsanız bu modülü geri alabilirsiniz.",
                    OptimizationEngine.ModHybridGpuRouting => en
                        ? "Personal impact: Routes detected browsers, launchers, and chat apps to integrated graphics while keeping games on the discrete GPU; sibling DirectX flags (such as AutoHDR) are preserved."
                        : "Kişisel ayarlara etkisi: Algılanan tarayıcı, başlatıcı ve sohbet uygulamalarını dahili grafiğe yönlendirirken oyunları harici GPU'da tutar; AutoHDR gibi diğer DirectX bayraklarını korur.",
                    OptimizationEngine.ModEthernetEeeGuard => en
                        ? "Personal impact: Disables Ethernet Energy-Efficient Ethernet (EEE) power saving to prevent wired link wake latency; adds negligible AC NIC draw and requires a restart or adapter reconnect."
                        : "Kişisel ayarlara etkisi: Kablolu ağda enerji tasarrufu uyanma gecikmesini önlemek için EEE'yi kapatır; prizde güç etkisi ihmal edilebilir düzeydedir ve yeniden başlatma veya bağdaştırıcı yenilemesi gerekir.",
                    OptimizationEngine.ModAudioPureStereo => en
                        ? "Personal impact: Disables Windows software audio effects (DisableSysFx=1) on the active output endpoint; bypasses software EQ or virtual surround if used, and requires a restart or Windows Audio service refresh."
                        : "Kişisel ayarlara etkisi: Aktif ses çıkışında yazılımsal efektleri (DisableSysFx=1) kapatır; özel EQ veya sanal surround yazılımı kullanıyorsanız bu efektler devre dışı kalabilir ve tam etki için yeniden başlatma veya Windows Ses servisinin yenilenmesi gerekir.",
                    _ => en
                        ? "Personal impact: Included in the hardware-matched core tweaks package with atomic backup and one-click undo."
                        : "Kişisel ayarlara etkisi: Donanıma uygun temel ayarlar paketine dahildir; atomik yedekle tek tıkla geri alınabilir."
                };
                return (en ? "On this PC: In Package (Auto-Recommended)" : "Bu sistemde: Pakette (Önerilenlere dahil)", extra, false);
            }

            string warnText = m.ConflictWarning ?? string.Empty;
            string manualReason = m.Id switch
            {
                OptimizationEngine.ModHybridGpuRouting when warnText.Contains("MUX", StringComparison.OrdinalIgnoreCase)
                    || warnText.Contains("birincil ekran", StringComparison.OrdinalIgnoreCase)
                    || warnText.Contains("primary display", StringComparison.OrdinalIgnoreCase) => en
                    ? "Your laptop's primary display is driven directly by the discrete GPU (MUX dGPU mode or external monitor); routing background apps to iGPU can add frame-copy overhead, so it was left manual."
                    : "Laptop birincil ekranı doğrudan harici GPU'ya bağlı (MUX dGPU modu veya harici monitör); arka plan uygulamalarını iGPU'ya yönlendirmek kare kopyalama yükü yaratabileceğinden manuel bırakıldı.",
                OptimizationEngine.ModHybridGpuRouting => en
                    ? "Desktop detected where the monitor connects directly to the discrete GPU; routing background apps to integrated graphics can add copy overhead."
                    : "Bu cihaz masaüstü olduğu için monitör doğrudan harici ekran kartına bağlıdır; arka plan uygulamalarını işlemci dahili grafiğine yönlendirmek ek kopyalama yükü yaratabileceğinden paketten çıkarıldı.",
                OptimizationEngine.ModAudioPureStereo when warnText.Contains("hoparlör", StringComparison.OrdinalIgnoreCase)
                    || warnText.Contains("speaker", StringComparison.OrdinalIgnoreCase)
                    || warnText.Contains("SmartAmp", StringComparison.OrdinalIgnoreCase) => en
                    ? "Laptop internal speakers were detected as the active output; DisableSysFx=1 can disable OEM SmartAmp/EQ tuning and reduce volume or clarity, so it was left manual."
                    : "Aktif çıkış laptop dahili hoparlörü olarak algılandı; DisableSysFx=1 OEM SmartAmp/EQ profilini kapatıp ses seviyesini veya tınıyı düşürebileceğinden manuel bırakıldı.",
                OptimizationEngine.ModAudioPureStereo => en
                    ? "Audio EQ/effects software was detected; excluded from the automatic package to protect your personal headphone profile."
                    : "Sistemde ses efekt/EQ yazılımı tespit edildiği için kişisel kulaklık profilinizin bozulmaması adına paketten çıkarıldı; isterseniz tekil uygulayabilirsiniz.",
                OptimizationEngine.ModGameModeDvr => en
                    ? "Excluded from the automatic package on dual-CCD X3D CPUs where core parking depends on Game Bar integration."
                    : "Çift CCD Ryzen X3D çekirdek parkı Game Bar entegrasyonuna bağlı olduğundan otomatik paketten çıkarıldı.",
                OptimizationEngine.ModGpuPresentationHygiene when warnText.Contains("HwSchMode=1", StringComparison.OrdinalIgnoreCase)
                    || warnText.Contains("açıkça kapatılmış", StringComparison.OrdinalIgnoreCase)
                    || warnText.Contains("explicitly disabled", StringComparison.OrdinalIgnoreCase) => en
                    ? "HAGS (HwSchMode=1) was explicitly disabled on this system; excluded from the automatic package to respect your existing preference (you can enable it manually)."
                    : "HAGS (HwSchMode=1) bu sistemde açıkça kapatılmış; mevcut tercihinize saygı göstermek için otomatik paketten çıkarıldı (isterseniz elle etkinleştirebilirsiniz).",
                OptimizationEngine.ModGpuPresentationHygiene => en
                    ? "Excluded from the automatic package because discrete GPU VRAM is below 6 GB or only integrated graphics is present. Applying HAGS manually on low-VRAM hardware may increase memory pressure and requires a restart."
                    : "Harici GPU VRAM kapasitesi 6 GB eşiğinin altında veya yalnızca dahili grafik bulunduğundan otomatik paketten çıkarıldı. Düşük VRAM'li donanımda HAGS elle uygulanırsa bellek baskısı artabilir (yeniden başlatma gerekir).",
                OptimizationEngine.ModHybridCpuEpp => en
                    ? "Three-tier hybrid CPU architecture (e.g., P/E/LP-E cores) was detected; left manual so you can review EPP behavior before applying."
                    : "Üç katmanlı hibrit işlemci mimarisi (ör. P/E/LP-E çekirdekler) tespit edildi; uygulamadan önce EPP davranışını inceleyebilmeniz için manuel bırakıldı.",
                _ => en
                    ? "Excluded from the automatic package due to hardware or software compatibility; review the note below before applying manually."
                    : "Donanım veya yazılım uyumluluğu nedeniyle otomatik pakete dahil edilmedi; aşağıdaki uyarıyı dikkate alarak isterseniz tekil uygulayabilirsiniz."
            };
            return (en ? "On this PC: Manual (Not in package)" : "Bu sistemde: Manuel (Pakette değil)", manualReason, true);
        }

        if (m.Tier == ModuleTier.Optional)
        {
            string body = !string.IsNullOrWhiteSpace(m.TradeoffNote)
                ? m.TradeoffNote
                : (en ? "Preference-dependent advanced setting; never enters the automatic package." : "Kullanım alışkanlığına bağlı uzman ayarıdır; otomatik pakete asla girmez.");
            return (en ? "Optional — Preference-dependent" : "İsteğe Bağlı — Kişisel kullanım tercihine bağlı", body, true);
        }

        string maintBody = !string.IsNullOrWhiteSpace(m.TradeoffNote)
            ? m.TradeoffNote
            : (en ? "One-time maintenance tool; never included in the recommended package." : "Tek seferlik bakım aracıdır; otomatik önerilenler paketine dahil edilmez.");
        return (en ? "Maintenance Tool" : "Bakım Aracı", maintBody, true);
    }

    public static string FormatReadableCpuBadge(HardwareSnapshot hw)
    {
        if (hw.IsHetero && hw.PerformanceLogicalCount > 0 && hw.EfficiencyLogicalCount > 0)
        {
            int pCount = hw.PhysicalCores > 0 && hw.LogicalProcessors > hw.PhysicalCores
                ? Math.Max(1, hw.LogicalProcessors - hw.PhysicalCores)
                : hw.PerformanceLogicalCount;
            int eCount = Math.Max(1, hw.PhysicalCores - pCount);
            if (pCount > 0 && eCount > 0 && pCount + eCount == hw.PhysicalCores)
                return $"{pCount} P-Core + {eCount} E-Core";
            return Strings.OverviewCpuBadgeFormat(hw.PhysicalCores, hw.LogicalProcessors);
        }
        return Strings.OverviewCpuBadgeFormat(hw.PhysicalCores, hw.LogicalProcessors);
    }
}
