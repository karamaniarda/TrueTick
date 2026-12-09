namespace TrueTick.Services;

public enum ModuleAdviceKind
{
    Standard,
    Caution,
    NotNeeded
}

public sealed record ModuleAdvice(
    string ModuleId,
    ModuleAdviceKind Kind,
    string? CautionNote,
    string? NotNeededReason
);

public enum PriorityActionSeverity
{
    Critical,
    Warn,
    Info
}

public sealed record PriorityAction(
    string Key,
    PriorityActionSeverity Severity,
    string Title,
    string Detail,
    string? ActionLabel,
    string? ActionKey,
    string? TargetDeviceName = null,
    int? CurrentHz = null,
    int? TargetHz = null
);

public sealed record OverviewBriefing(
    string Headline,
    string Summary,
    IReadOnlyList<PriorityAction> PriorityActions,
    int TotalFindingsCount,
    bool HasCrossAccountWarning
);

/// <summary>
/// Tüm refleksif donanım karar kurallarını, kart sınıflandırmasını (Standard / Caution / NotNeeded)
/// ve Özet sekmesi kişisel brifingini (en fazla 3 öncelikli eylem) üreten saf ve test edilebilir motor.
/// </summary>
public static class AdvisorEngine
{
    public const int MaxPriorityActions = 3;
    public const string ActionFixDisplayHzPrefix = "fix_hz:";
    public const string ActionRepairDrift = "repair_drift";
    public const string ActionGoOptimizations = "go_optimizations";
    public const string ActionOpenDisplay = "open_display";
    public const string ActionOpenStorage = "open_storage";
    public const string ActionOpenStartup = "open_startup";

    public static ModuleAdvice ClassifyModule(OptimizationModuleStatus module, HardwareSnapshot? hw = null)
    {
        ArgumentNullException.ThrowIfNull(module);

        if (module.State == ModuleState.NotApplicable)
        {
            return new ModuleAdvice(
                ModuleId: module.Id,
                Kind: ModuleAdviceKind.NotNeeded,
                CautionNote: null,
                NotNeededReason: BuildNotNeededReason(module, hw));
        }

        if (module.IsHkcuLocked)
        {
            return new ModuleAdvice(
                ModuleId: module.Id,
                Kind: ModuleAdviceKind.Caution,
                CautionNote: Strings.CrossAccountCardLockNote,
                NotNeededReason: null);
        }

        if (module.State == ModuleState.Improvable)
        {
            bool isManualGuard = module.Tier == ModuleTier.Recommended && !module.AutoRecommended;
            bool hasConflict = !string.IsNullOrWhiteSpace(module.ConflictWarning);
            bool isOptionalWithTradeoff = module.Tier == ModuleTier.Optional && !string.IsNullOrWhiteSpace(module.TradeoffNote);

            if (isManualGuard || hasConflict || isOptionalWithTradeoff)
            {
                return new ModuleAdvice(
                    ModuleId: module.Id,
                    Kind: ModuleAdviceKind.Caution,
                    CautionNote: BuildSingleLineCautionNote(module),
                    NotNeededReason: null);
            }
        }

        return new ModuleAdvice(
            ModuleId: module.Id,
            Kind: ModuleAdviceKind.Standard,
            CautionNote: null,
            NotNeededReason: null);
    }

    public static (List<OptimizationModuleStatus> Primary, List<OptimizationModuleStatus> NotNeeded) PartitionTierModules(
        IEnumerable<OptimizationModuleStatus> tierModules,
        HardwareSnapshot? hw = null)
    {
        var primary = new List<OptimizationModuleStatus>();
        var notNeeded = new List<OptimizationModuleStatus>();

        foreach (var mod in tierModules)
        {
            var advice = ClassifyModule(mod, hw);
            if (advice.Kind == ModuleAdviceKind.NotNeeded)
                notNeeded.Add(mod);
            else
                primary.Add(mod);
        }

        return (primary, notNeeded);
    }

    public static OverviewBriefing BuildOverviewBriefing(
        HardwareSnapshot hw,
        IReadOnlyList<OptimizationModuleStatus> modules,
        ElevationContext? elevation = null)
    {
        ArgumentNullException.ThrowIfNull(hw);
        ArgumentNullException.ThrowIfNull(modules);

        var candidates = new List<PriorityAction>();
        bool hasCrossAccount = elevation?.IsCrossAccountElevation == true;

        // 1. Farklı-hesap HKCU kilidi uyarısı (en yüksek öncelik)
        if (hasCrossAccount)
        {
            candidates.Add(new PriorityAction(
                Key: "cross_account_hkcu_lock",
                Severity: PriorityActionSeverity.Critical,
                Title: Strings.BriefingCrossAccountTitle,
                Detail: Strings.BriefingCrossAccountDetail,
                ActionLabel: null,
                ActionKey: null));
        }

        // 2. Tek tıkla ekran yenileme hızı düzeltmesi (pildeki laptopta ASLA eylem gösterilmez)
        foreach (var d in hw.Displays)
        {
            if (!DisplayRefreshService.CanOfferRefreshFix(hw, d))
                continue;

            candidates.Add(new PriorityAction(
                Key: "fix_display_hz",
                Severity: PriorityActionSeverity.Critical,
                Title: Strings.BriefingDisplayUnderclockTitle(d.FriendlyName),
                Detail: Strings.BriefingDisplayUnderclockDetail(d.CurrentHz, d.MaxSupportedHz),
                ActionLabel: Strings.BriefingDisplayFixAction(d.MaxSupportedHz),
                ActionKey: BuildFixHzActionKey(d.DeviceName),
                TargetDeviceName: d.DeviceName,
                CurrentHz: d.CurrentHz,
                TargetHz: d.MaxSupportedHz));
        }

        // 3. Sürüklenen (drift) modüller
        int driftedCount = modules.Count(m => m.IsDrifted && m.Tier != ModuleTier.Maintenance && !m.IsHkcuLocked);
        if (driftedCount > 0)
        {
            candidates.Add(new PriorityAction(
                Key: "repair_drift",
                Severity: PriorityActionSeverity.Critical,
                Title: Strings.BriefingDriftTitle(driftedCount),
                Detail: Strings.BriefingDriftDetail,
                ActionLabel: Strings.StatusRepairDrift,
                ActionKey: ActionRepairDrift));
        }

        // 4. Donanıma uygun uygulanabilir önerilen modüller
        int autoImprovable = modules.Count(m =>
            m.Tier == ModuleTier.Recommended
            && m.AutoRecommended
            && !m.IsHkcuLocked
            && m.State == ModuleState.Improvable);
        if (autoImprovable > 0)
        {
            candidates.Add(new PriorityAction(
                Key: "improvable_modules",
                Severity: PriorityActionSeverity.Warn,
                Title: Strings.BriefingImprovableTitle(autoImprovable),
                Detail: Strings.BriefingImprovableDetail,
                ActionLabel: Strings.BriefingGoOptimizationsAction,
                ActionKey: ActionGoOptimizations));
        }

        // 5. Diğer donanım bulguları (display_underclocked ve improvable_modules hariç)
        var rawFindings = HardwareProbe.BuildSmartFindings(hw, autoImprovableCount: 0);
        foreach (var f in rawFindings)
        {
            if (string.Equals(f.Key, "display_underclocked", StringComparison.OrdinalIgnoreCase)
                || string.Equals(f.Key, "improvable_modules", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Pilde çalışan laptopta 60 Hz bilgilendirmesinde hiçbir eylem düğmesi sunulmaz
            bool isBattery60 = string.Equals(f.Key, "display_battery_60hz", StringComparison.OrdinalIgnoreCase);
            var sev = string.Equals(f.Severity, "Warn", StringComparison.OrdinalIgnoreCase)
                ? PriorityActionSeverity.Warn
                : PriorityActionSeverity.Info;

            candidates.Add(new PriorityAction(
                Key: f.Key,
                Severity: sev,
                Title: f.Title,
                Detail: f.Detail,
                ActionLabel: isBattery60 ? null : (string.IsNullOrWhiteSpace(f.ActionLabel) ? null : f.ActionLabel),
                ActionKey: isBattery60 ? null : (string.IsNullOrWhiteSpace(f.ActionKey) ? null : f.ActionKey)));
        }

        var ordered = candidates
            .Select((item, idx) => (Item: item, Index: idx))
            .OrderBy(x => x.Item.Severity)
            .ThenBy(x => x.Index)
            .Select(x => x.Item)
            .ToList();

        var topActions = ordered.Take(MaxPriorityActions).ToList();
        var (ready, total) = OptimizationEngine.CalculateSafeBaselineProgress(modules);

        string headline;
        string summary;
        if (ordered.Count == 0)
        {
            headline = Strings.BriefingHeadlineOptimal;
            summary = Strings.BriefingSummaryOptimal(hw.DeviceTypeLabel, ready, total);
        }
        else
        {
            headline = Strings.BriefingHeadlineAttention(topActions.Count, ordered.Count);
            summary = Strings.BriefingSummaryAttention(hw.DeviceTypeLabel, hw.IsOnBattery, ready, total);
        }

        return new OverviewBriefing(
            Headline: headline,
            Summary: summary,
            PriorityActions: topActions,
            TotalFindingsCount: ordered.Count,
            HasCrossAccountWarning: hasCrossAccount);
    }

    public static string BuildFixHzActionKey(string deviceName) =>
        ActionFixDisplayHzPrefix + deviceName;

    public static bool TryParseFixHzActionKey(string? actionKey, out string deviceName)
    {
        deviceName = string.Empty;
        if (string.IsNullOrWhiteSpace(actionKey)
            || !actionKey.StartsWith(ActionFixDisplayHzPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string dev = actionKey[ActionFixDisplayHzPrefix.Length..].Trim();
        if (string.IsNullOrWhiteSpace(dev))
            return false;

        deviceName = dev;
        return true;
    }

    private static string BuildSingleLineCautionNote(OptimizationModuleStatus module)
    {
        return module.Id switch
        {
            OptimizationEngine.ModHybridGpuRouting => Strings.CautionHybridGpuDesktop,
            OptimizationEngine.ModAudioPureStereo => Strings.CautionAudioSuiteDetected,
            OptimizationEngine.ModGameModeDvr => Strings.CautionDualCcdX3d,
            OptimizationEngine.ModGpuPresentationHygiene => Strings.CautionLowVramOrIgpu,
            OptimizationEngine.ModHybridCpuEpp => Strings.CautionThreeTierCpu,
            OptimizationEngine.ModGlobalTimerRes => Strings.CautionGlobalTimer,
            OptimizationEngine.ModNvidiaFvSvc => Strings.CautionNvidiaFrameView,
            OptimizationEngine.ModNetRscFlowControl => Strings.CautionNetRsc,
            OptimizationEngine.ModWin11AiWidgetsBrake => Strings.CautionWin11AiWidgets,
            OptimizationEngine.ModDwmMpoToggle => Strings.CautionDwmMpo,
            OptimizationEngine.ModDesktopCoreParkingOff => Strings.CautionCoreParking,
            OptimizationEngine.ModOsServicesFastStartup => Strings.CautionFastStartup,
            OptimizationEngine.ModWinTelemetryEdgeGuard => Strings.CautionTelemetryEdge,
            _ => Strings.CautionGenericManual
        };
    }

    private static string BuildNotNeededReason(OptimizationModuleStatus module, HardwareSnapshot? hw)
    {
        return module.Id switch
        {
            OptimizationEngine.ModHybridCpuEpp => Strings.NotNeededHybridCpu,
            OptimizationEngine.ModHybridGpuRouting => Strings.NotNeededHybridGpu,
            OptimizationEngine.ModNvmeApst => Strings.NotNeededDiskType,
            OptimizationEngine.ModEthernetEeeGuard => Strings.NotNeededNoEthernet,
            OptimizationEngine.ModAudioPureStereo => Strings.NotNeededNoAudioEndpoint,
            OptimizationEngine.ModNvidiaFvSvc => Strings.NotNeededNoNvidiaService,
            OptimizationEngine.ModDesktopCoreParkingOff => hw?.IsLaptop == true
                ? Strings.NotNeededLaptopBattery
                : Strings.NotNeededHardwareMismatch,
            _ => Strings.NotNeededHardwareMismatch
        };
    }
}
