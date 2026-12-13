using System.Windows;
using System.Windows.Media;
using TrueTick.Services;

namespace TrueTick.Views;

public sealed record GpuCardItemView(
    string Name,
    string DriverMeta
);

public sealed record PriorityActionView(
    string IconGlyph,
    Brush IconColor,
    Brush LeftStripeBrush,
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

public sealed record GameReadinessItemView(
    string IconGlyph,
    Brush StatusColor,
    Brush LeftStripeBrush,
    string Title,
    string Detail,
    string ActionLabel,
    string ActionKey,
    Visibility ActionVisibility
);

public sealed record InstalledGameCardView(
    string Id,
    string Title,
    string StoreLabel,
    string ExeDisplay,
    bool IsSelected,
    Brush CardBorderBrush,
    Brush LeftStripeBrush,
    Visibility SelectedBadgeVisibility,
    Visibility SelectButtonVisibility,
    Visibility ConfirmExePanelVisibility,
    Visibility HybridGpuPanelVisibility,
    Visibility GpuAssignButtonVisibility,
    Visibility GpuAssignedPanelVisibility,
    bool CanModifyGpu,
    string GpuLockToolTip,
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
        var accentBrush = resolveBrush("AccentBrush");
        var manualStripeBrush = resolveBrush("ManualStripeBrush");
        bool anyBusy = session.BusyModuleId is not null;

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

            string optimalText = isRecentlyApplied ? Strings.AppliedCheckButton : Strings.CardActive;

            Brush leftStripe = Brushes.Transparent;
            string packageText = string.Empty;
            Visibility packageVis = Visibility.Collapsed;
            Brush packageBrush = accentBrush;

            if (m.Tier == ModuleTier.Recommended && m.State == ModuleState.Improvable)
            {
                if (m.AutoRecommended && !m.IsHkcuLocked)
                {
                    leftStripe = accentBrush;
                    packageText = Strings.CardPackage;
                    packageVis = Visibility.Visible;
                    packageBrush = accentBrush;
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

            double cardOpacity = (m.State == ModuleState.Optimal || advice.Kind == ModuleAdviceKind.NotNeeded) ? 0.62 : 1.0;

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
            return (Strings.CrossAccountAdminBadge,
                Strings.CrossAccountHkcuLockReason,
                true);
        }

        if (m.State == ModuleState.NotApplicable)
        {
            return en
                ? ("Not needed on this device",
                    "Your hardware or driver setup does not need this optimization, so automatic and manual application are disabled.",
                    false)
                : ("Bu cihazda gerekmez",
                    "Donanım veya sürücü yapılandırmanız bu ayara ihtiyaç duymadığı için otomatik ve tekil uygulama kapalı tutulur.",
                    false);
        }

        if (m.Tier == ModuleTier.Recommended)
        {
            if (m.AutoRecommended)
            {
                string extra = m.Id switch
                {
                    OptimizationEngine.ModAudioPureStereo => en
                        ? "Personal impact: If you use custom EQ or virtual surround software, this may bypass software effects; otherwise it provides lower-latency pure stereo."
                        : "Kişisel ayarlara etkisi: Kulaklığınızda özel EQ veya sanal surround yazılımı kullanıyorsanız bu ayar yazılımsal efektleri devre dışı bırakabilir; aksi hâlde doğrudan düşük gecikmeli saf stereo sağlar.",
                    OptimizationEngine.ModMouseRawPrecision => en
                        ? "Personal impact: Disables Windows pointer acceleration (Enhance pointer precision) on the desktop for consistent aiming in games."
                        : "Kişisel ayarlara etkisi: Masaüstünde Windows fare ivmesi (işaretçi hassasiyetini artır) kapanır; oyunlarda tutarlı nişan alma için güvenli temeldir.",
                    _ => en
                        ? "Personal impact: Does not alter visual quality or personal preferences; included in the safe baseline package with one-click undo."
                        : "Kişisel ayarlara etkisi: Oyun içi grafik kalitesini veya günlük kişisel tercihleri bozmaz; bu cihaz için güvenli temel pakete dahil edilmiştir ve tek tıkla geri alınır."
                };
                return (en ? "On this device: In Package (Auto-Recommended)" : "Bu cihazda: Pakette (Önerilenlere dahil)", extra, false);
            }

            string manualReason = m.Id switch
            {
                OptimizationEngine.ModHybridGpuRouting => en
                    ? "Desktop detected where the monitor connects directly to the discrete GPU; routing background apps to integrated graphics can add copy overhead."
                    : "Bu cihaz masaüstü olduğu için monitör doğrudan harici ekran kartına bağlıdır; arka plan uygulamalarını işlemci dahili grafiğine yönlendirmek ek kopyalama yükü yaratabileceğinden paketten çıkarıldı.",
                OptimizationEngine.ModAudioPureStereo => en
                    ? "Audio EQ/effects software was detected; excluded from the automatic package to protect your personal headphone profile."
                    : "Sistemde ses efekt/EQ yazılımı tespit edildiği için kişisel kulaklık profilinizin bozulmaması adına paketten çıkarıldı; isterseniz tekil uygulayabilirsiniz.",
                OptimizationEngine.ModGameModeDvr => en
                    ? "Excluded from the automatic package on dual-CCD X3D CPUs where core parking depends on Game Bar integration."
                    : "Çift CCD Ryzen X3D çekirdek parkı Game Bar entegrasyonuna bağlı olduğundan otomatik paketten çıkarıldı.",
                OptimizationEngine.ModGpuPresentationHygiene => en
                    ? "Excluded from the automatic package because discrete GPU VRAM is below 6 GB or only integrated graphics is present. Applying HAGS manually on low-VRAM hardware may increase memory pressure and requires a restart."
                    : "Harici GPU VRAM kapasitesi 6 GB eşiğinin altında veya yalnızca dahili grafik bulunduğundan otomatik paketten çıkarıldı. Düşük VRAM'li donanımda HAGS elle uygulanırsa bellek baskısı artabilir (yeniden başlatma gerekir).",
                _ => en
                    ? "Excluded from the automatic package due to hardware or software compatibility; review the note below before applying manually."
                    : "Donanım veya yazılım uyumluluğu nedeniyle otomatik pakete dahil edilmedi; aşağıdaki uyarıyı dikkate alarak isterseniz tekil uygulayabilirsiniz."
            };
            return (en ? "On this device: Manual (Not in package)" : "Bu cihazda: Manuel (Pakette değil)", manualReason, true);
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
