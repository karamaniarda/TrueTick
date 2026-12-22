using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using TrueTick.Services.Modules;

namespace TrueTick.Services;

public sealed class OptimizationEngine
{
    // Recommended module IDs (11)
    public const string ModWinGamePrioNet = WinGamePrioNetModule.ModuleId;
    public const string ModMouseRawPrecision = MouseRawPrecisionModule.ModuleId;
    public const string ModNvmeApst = NvmeApstModule.ModuleId;
    public const string ModUsbPowerGuard = UsbPowerGuardModule.ModuleId;
    public const string ModUsbSelectiveSuspend = ModUsbPowerGuard; // Backwards-compatible alias for v1.0 tests
    public const string ModHybridCpuEpp = HybridCpuEppModule.ModuleId;
    public const string ModGpuPresentationHygiene = GpuPresentationHygieneModule.ModuleId;
    public const string ModGameModeDvr = GameModeDvrModule.ModuleId;
    public const string ModHybridGpuRouting = HybridGpuRoutingModule.ModuleId;
    public const string ModEthernetEeeGuard = EthernetEeeGuardModule.ModuleId;
    public const string ModWinTelemetryEdgeGuard = WinTelemetryEdgeGuardModule.ModuleId;
    public const string ModAudioPureStereo = AudioPureStereoModule.ModuleId;

    // Optional module IDs (10)
    public const string ModGlobalTimerRes = GlobalTimerResModule.ModuleId;
    public const string ModNvidiaFvSvc = NvidiaFvSvcModule.ModuleId;
    public const string ModNetRscFlowControl = NetRscFlowControlModule.ModuleId;
    public const string ModWin11AiWidgetsBrake = Win11AiWidgetsBrakeModule.ModuleId;
    public const string ModDwmMpoToggle = DwmMpoToggleModule.ModuleId;
    public const string ModDesktopCoreParkingOff = DesktopCoreParkingOffModule.ModuleId;
    public const string ModOsServicesFastStartup = OsServicesFastStartupModule.ModuleId;
    public const string ModAudioCommsDucking = AudioCommsDuckingModule.ModuleId;
    public const string ModAccessibilityHotkeysOff = AccessibilityHotkeysOffModule.ModuleId;

    // Maintenance module IDs (2)
    public const string ModBrokenTweakRepair = BrokenTweakRepairModule.ModuleId;
    public const string ModSafeTempCleanup = SafeTempCleanupModule.ModuleId;

    private readonly BackupManager _backupManager;
    private readonly ElevationContext? _elevationOverride;
    private readonly IReadOnlyList<IOptimizationModule> _modules;
    private readonly Dictionary<string, IOptimizationModule> _moduleMap;

    public OptimizationEngine(BackupManager backupManager, ElevationContext? elevationContextOverride = null)
        : this(backupManager, customModules: null, elevationContextOverride)
    {
    }

    internal OptimizationEngine(
        BackupManager backupManager,
        IEnumerable<IOptimizationModule>? customModules,
        ElevationContext? elevationContextOverride = null)
    {
        _backupManager = backupManager;
        _elevationOverride = elevationContextOverride;
        _modules = customModules is not null
            ? customModules.ToArray()
            : new IOptimizationModule[]
            {
                // Recommended (10)
                new WinGamePrioNetModule(),
                new MouseRawPrecisionModule(),
                new NvmeApstModule(),
                new UsbPowerGuardModule(),
                new HybridCpuEppModule(),
                new GpuPresentationHygieneModule(),
                new GameModeDvrModule(),
                new HybridGpuRoutingModule(),
                new EthernetEeeGuardModule(),
                new AudioPureStereoModule(),

                // Optional (10)
                new WinTelemetryEdgeGuardModule(),
                new GlobalTimerResModule(),
                new NvidiaFvSvcModule(),
                new NetRscFlowControlModule(),
                new Win11AiWidgetsBrakeModule(() => ActiveElevation),
                new DwmMpoToggleModule(),
                new DesktopCoreParkingOffModule(),
                new OsServicesFastStartupModule(),
                new AudioCommsDuckingModule(),
                new AccessibilityHotkeysOffModule(),

                // Maintenance (2)
                new BrokenTweakRepairModule(),
                new SafeTempCleanupModule()
            };

        _moduleMap = new Dictionary<string, IOptimizationModule>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in _modules)
            _moduleMap[m.Id] = m;
        // Legacy v1.0 alias
        if (_moduleMap.TryGetValue(ModUsbPowerGuard, out var usbMod))
            _moduleMap["usb_selective_suspend"] = usbMod;
    }

    public IReadOnlyCollection<string> RegisteredModuleIds => _modules.Select(m => m.Id).ToList();
    public ElevationContext ActiveElevation => _elevationOverride ?? ElevationGuard.Current;
    public bool IsCrossAccountElevated => ActiveElevation.IsCrossAccountElevation;

    public static bool IsAdministrator()
    {
        try
        {
            using var id = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(id);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public static bool RestartAsAdministrator()
    {
        try
        {
            string? exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe)) return false;
            string? callerSid = ElevationGuard.TryGetCurrentProcessUserSid();
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = ElevationGuard.BuildElevationArguments(callerSid),
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(psi);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public IReadOnlyList<OptimizationModuleStatus> InspectAll(HardwareSnapshot hw, bool useCachedMaintenanceScan = false)
    {
        var backedUpIds = _backupManager.GetBackedUpModuleIds();
        var results = new List<OptimizationModuleStatus>(_modules.Count);
        bool crossAccount = IsCrossAccountElevated;

        foreach (var mod in _modules)
        {
            var st = mod is SafeTempCleanupModule tempMod
                ? tempMod.InspectDeferredOrCached()
                : mod.Inspect(hw);
            bool hasBackup = backedUpIds.Contains(st.Id)
                || (string.Equals(st.Id, ModUsbPowerGuard, StringComparison.OrdinalIgnoreCase)
                    && backedUpIds.Contains("usb_selective_suspend"));
            bool isDrifted = EvaluateModuleDrift(st, hasBackup, _backupManager, hw);
            bool hkcuLocked = crossAccount && mod.WritesHkcu;

            // Önce modülü aktif dile (TR/EN) yerelleştir; ardından farklı-hesap kilidini uygula ki
            // EN yerelleştirme farklı-hesap uyarısını donanım uyarısıyla ezmesin.
            var localized = ModuleLocalization.LocalizeModuleStatus(st with { HasBackup = hasBackup, IsDrifted = isDrifted });

            if (hkcuLocked)
            {
                string lockWarning = string.IsNullOrWhiteSpace(localized.ConflictWarning)
                    ? Strings.CrossAccountHkcuLockReason
                    : $"{Strings.CrossAccountHkcuLockReason} {localized.ConflictWarning}";
                localized = localized with
                {
                    AutoRecommended = false,
                    ConflictWarning = lockWarning,
                    IsHkcuLocked = true
                };
            }

            results.Add(localized);
        }

        return results;
    }

    internal static bool EvaluateModuleDrift(
        OptimizationModuleStatus st,
        bool hasBackup,
        BackupManager backupManager,
        HardwareSnapshot? hw = null)
    {
        if (!hasBackup || st.State != ModuleState.Improvable || st.Tier == ModuleTier.Maintenance)
            return false;

        if (string.Equals(st.Id, ModHybridCpuEpp, StringComparison.OrdinalIgnoreCase))
        {
            return EvaluateModuleDriftCore(
                st,
                hasBackup,
                activeBackupRegEntries: null,
                hasOemSuites: hw?.OemSuites.Count > 0);
        }

        if (string.Equals(st.Id, ModAudioPureStereo, StringComparison.OrdinalIgnoreCase)
            || string.Equals(st.Id, ModNetRscFlowControl, StringComparison.OrdinalIgnoreCase)
            || string.Equals(st.Id, ModWin11AiWidgetsBrake, StringComparison.OrdinalIgnoreCase))
        {
            var consolidated = backupManager.BuildConsolidatedOldestForModule(st.Id, out _);
            return EvaluateModuleDriftCore(
                st,
                hasBackup,
                consolidated?.RegistryEntries,
                consolidated?.ServiceEntries,
                hasOemSuites: hw?.OemSuites.Count > 0);
        }

        return true;
    }

    internal static bool EvaluateModuleDriftCore(
        OptimizationModuleStatus st,
        bool hasBackup,
        IReadOnlyList<RegistryBackupEntry>? activeBackupRegEntries,
        IReadOnlyList<ServiceStartTypeBackupEntry>? activeBackupServiceEntries = null,
        Func<string, string, string, int?>? readRegDwordOverride = null,
        Func<string, int?>? getServiceStartTypeOverride = null,
        bool hasOemSuites = false)
    {
        if (!hasBackup || st.State != ModuleState.Improvable || st.Tier == ModuleTier.Maintenance)
            return false;

        // L83DC: OEM güç yazılımı (Lenovo Vantage, Armoury Crate, OMEN, MSI Center) PERFEPP/PERFEPP1 değerlerini
        // kendi profiline çekip LATENCYHINT* değerleri kalıcı kaldığında sonsuz [DRIFT] döngüsünü sakinleştir.
        if (string.Equals(st.Id, ModHybridCpuEpp, StringComparison.OrdinalIgnoreCase) && hasOemSuites)
        {
            var latEppRow = st.DiffRows.FirstOrDefault(r => r.Label.Contains("LATENCYHINTEPP1", StringComparison.OrdinalIgnoreCase));
            var latPerfRow = st.DiffRows.FirstOrDefault(r => r.Label.Contains("LATENCYHINTPERF1", StringComparison.OrdinalIgnoreCase));
            bool latEppIntact = latEppRow is not null && string.Equals(latEppRow.CurrentValue?.Trim(), "%0", StringComparison.OrdinalIgnoreCase);
            bool latPerfIntact = latPerfRow is not null && string.Equals(latPerfRow.CurrentValue?.Trim(), "%100", StringComparison.OrdinalIgnoreCase);
            if (latEppIntact && latPerfIntact)
                return false;
        }

        if (string.Equals(st.Id, ModAudioPureStereo, StringComparison.OrdinalIgnoreCase))
        {
            string? activeSubKey = ExtractRegistrySubKeyFromDiffRows(st.DiffRows, "DisableSysFx");
            if (!string.IsNullOrWhiteSpace(activeSubKey) && activeBackupRegEntries is { Count: > 0 })
            {
                return activeBackupRegEntries.Any(e =>
                    string.Equals(e.SubKey?.Trim('\\'), activeSubKey, StringComparison.OrdinalIgnoreCase));
            }
            return true;
        }

        if (string.Equals(st.Id, ModNetRscFlowControl, StringComparison.OrdinalIgnoreCase))
        {
            string? activeSubKey = ExtractRegistrySubKeyFromDiffRows(st.DiffRows, null);
            if (!string.IsNullOrWhiteSpace(activeSubKey) && activeBackupRegEntries is { Count: > 0 })
            {
                return activeBackupRegEntries.Any(e =>
                    string.Equals(e.SubKey?.Trim('\\'), activeSubKey, StringComparison.OrdinalIgnoreCase));
            }
            return true;
        }

        if (string.Equals(st.Id, ModWin11AiWidgetsBrake, StringComparison.OrdinalIgnoreCase))
        {
            bool hasAnyReg = activeBackupRegEntries is { Count: > 0 };
            bool hasAnySvc = activeBackupServiceEntries is { Count: > 0 };
            if (!hasAnyReg && !hasAnySvc)
                return false;

            var readDword = readRegDwordOverride ?? ModuleHelpers.ReadRegDword;
            if (hasAnyReg)
            {
                foreach (var entry in activeBackupRegEntries!)
                {
                    int? expected = entry.ValueName switch
                    {
                        "DisableClickToDo" => 1,
                        "DisableAIDataAnalysis" => 1,
                        "AllowNewsAndInterests" => 0,
                        "TaskbarDa" => 0,
                        _ => null
                    };
                    if (!expected.HasValue || string.IsNullOrWhiteSpace(entry.SubKey))
                        continue;

                    int? live = readDword(entry.Hive, entry.SubKey, entry.ValueName);
                    if (live != expected.Value)
                        return true;
                }
            }

            if (hasAnySvc)
            {
                var readSvc = getServiceStartTypeOverride ?? ServiceNative.GetServiceStartType;
                foreach (var svc in activeBackupServiceEntries!)
                {
                    if (string.IsNullOrWhiteSpace(svc.ServiceName)) continue;
                    int? liveStart = readSvc(svc.ServiceName);
                    if (liveStart.HasValue && liveStart.Value < ServiceNative.StartTypeManual)
                        return true;
                }
            }

            // Yalnızca ACL/UCPD nedeniyle hiç yazılamamış anahtarlar eksikse sahte [DRIFT] üretme
            return false;
        }

        return true;
    }

    private static string? ExtractRegistrySubKeyFromDiffRows(IReadOnlyList<SettingDiffRow> rows, string? preferredLabel)
    {
        if (rows is null || rows.Count == 0) return null;

        SettingDiffRow? row = !string.IsNullOrWhiteSpace(preferredLabel)
            ? rows.FirstOrDefault(r => string.Equals(r.Label, preferredLabel, StringComparison.OrdinalIgnoreCase))
            : rows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.SourcePath)
                && (r.SourcePath.StartsWith(@"HKLM\", StringComparison.OrdinalIgnoreCase)
                    || r.SourcePath.StartsWith(@"HKCU\", StringComparison.OrdinalIgnoreCase)));

        string? path = row?.SourcePath?.Trim();
        if (string.IsNullOrWhiteSpace(path)) return null;

        if (path.StartsWith(@"HKLM\", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(@"HKCU\", StringComparison.OrdinalIgnoreCase))
            return path[5..].Trim('\\');

        return null;
    }

    /// <summary>
    /// Pure zero-daemon drift detector: identifies previously backed-up non-maintenance modules
    /// whose live OS state has drifted back to Improvable (e.g., after Windows/driver update).
    /// </summary>
    public static IReadOnlyList<OptimizationModuleStatus> DetectDriftedModules(
        IReadOnlyList<OptimizationModuleStatus> statuses,
        IReadOnlySet<string> backedUpModuleIds)
    {
        var drifted = new List<OptimizationModuleStatus>();
        foreach (var st in statuses)
        {
            if (st.Tier == ModuleTier.Maintenance || st.State != ModuleState.Improvable)
                continue;
            bool hasBackup = backedUpModuleIds.Contains(st.Id)
                || (string.Equals(st.Id, ModUsbPowerGuard, StringComparison.OrdinalIgnoreCase)
                    && backedUpModuleIds.Contains("usb_selective_suspend"));
            if (hasBackup)
                drifted.Add(st with { HasBackup = true, IsDrifted = true });
        }
        return drifted;
    }

    public OperationResult Apply(string moduleId, HardwareSnapshot hw)
    {
        if (!_moduleMap.TryGetValue(moduleId, out var mod))
            return new OperationResult(false, Strings.EngineUnknownModuleFormat(moduleId));

        string displayTitle = ModuleLocalization.TranslateModuleTitle(mod.Id, mod.Title);
        if (mod.WritesHkcu && IsCrossAccountElevated)
            return new OperationResult(false, Strings.CrossAccountHkcuBlockedMessage(displayTitle), RequiresElevation: false);

        bool isAdmin = IsAdministrator();
        if (mod.RequiresAdmin && !isAdmin)
            return new OperationResult(false, Strings.EngineModuleAdminRequiredFormat(displayTitle), RequiresElevation: true);

        string? rpNote = mod.RequiresAdmin ? _backupManager.TryCreateDailyRestorePoint(isAdmin) : null;
        var proof = new List<string>();
        OperationResult res;
        try
        {
            res = mod.Apply(hw, _backupManager, isAdmin, bundleBackup: null, proofLines: proof);
        }
        catch (UnauthorizedAccessException ex)
        {
            res = ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, $"OptimizationEngine.Apply:{mod.Id}");
        }
        catch (Exception ex)
        {
            DiagnosticLog.Error($"OptimizationEngine.Apply:{mod.Id}", ex);
            res = new OperationResult(false, Strings.UnexpectedErrorToastFormat(ex.Message));
        }

        return res with
        {
            RestorePointNote = rpNote,
            ProofSummaryLines = proof.Count > 0 ? proof : res.ProofSummaryLines
        };
    }

    public OperationResult Revert(string moduleId, HardwareSnapshot hw)
    {
        if (!_moduleMap.TryGetValue(moduleId, out var mod))
            return new OperationResult(false, Strings.EngineUnknownModuleFormat(moduleId));

        string displayTitle = ModuleLocalization.TranslateModuleTitle(mod.Id, mod.Title);
        if (mod.WritesHkcu && IsCrossAccountElevated)
            return new OperationResult(false, Strings.CrossAccountHkcuBlockedMessage(displayTitle), RequiresElevation: false);

        bool isAdmin = IsAdministrator();
        OperationResult res;
        try
        {
            res = mod.Revert(hw, _backupManager, isAdmin);
        }
        catch (UnauthorizedAccessException ex)
        {
            res = ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, $"OptimizationEngine.Revert:{mod.Id}");
        }
        catch (Exception ex)
        {
            DiagnosticLog.Error($"OptimizationEngine.Revert:{mod.Id}", ex);
            res = new OperationResult(false, Strings.UnexpectedErrorToastFormat(ex.Message));
        }

        if (res.Success)
            _backupManager.MarkModulesRestored(new[] { moduleId });
        return res;
    }

    public enum BulkDryRunKind
    {
        Recommended,
        Profile,
        DriftRepair
    }

    public sealed record BulkDryRunDiffItem(
        string ModuleId,
        string ModuleTitle,
        SettingDiffRow Row
    );

    public sealed record BulkDryRunPlan(
        BulkDryRunKind Kind,
        string PlanTitle,
        IReadOnlyList<OptimizationModuleStatus> ToApply,
        IReadOnlyList<OptimizationModuleStatus> AlreadyActive,
        IReadOnlyList<OptimizationModuleStatus> NotApplicable,
        IReadOnlyList<OptimizationModuleStatus> SkippedLocked,
        IReadOnlyList<BulkDryRunDiffItem> DiffItems,
        bool RequiresAdmin
    )
    {
        public bool HasActionableChanges => ToApply.Count > 0;
    }

    /// <summary>
    /// Pure read-only Dry-Run planner for bulk actions (Apply Recommended, Import Profile, Repair Changed Settings).
    /// Performs ZERO registry, service, or disk writes.
    /// </summary>
    public BulkDryRunPlan BuildBulkDryRunPlan(
        BulkDryRunKind kind,
        IReadOnlyList<OptimizationModuleStatus> statuses,
        TrueTickProfile? profile = null)
    {
        ArgumentNullException.ThrowIfNull(statuses);

        var toApply = new List<OptimizationModuleStatus>();
        var alreadyActive = new List<OptimizationModuleStatus>();
        var notApplicable = new List<OptimizationModuleStatus>();
        var skippedLocked = new List<OptimizationModuleStatus>();

        var statusMap = statuses.ToDictionary(m => m.Id, StringComparer.OrdinalIgnoreCase);
        bool en = LocalizationService.IsEnglish;
        string planTitle;

        switch (kind)
        {
            case BulkDryRunKind.Recommended:
                planTitle = en ? "Core Tweaks — Preview" : "Temel Ayarlar — Değişiklik Önizlemesi";
                foreach (var m in statuses.Where(m => m.Tier == ModuleTier.Recommended))
                {
                    if (m.State == ModuleState.NotApplicable)
                        notApplicable.Add(m);
                    else if (m.State == ModuleState.Optimal)
                        alreadyActive.Add(m);
                    else if (m.IsHkcuLocked)
                        skippedLocked.Add(m);
                    else if (m.AutoRecommended && m.State == ModuleState.Improvable)
                        toApply.Add(m);
                }
                break;

            case BulkDryRunKind.DriftRepair:
                planTitle = en ? "Repair Changed Settings — Preview" : "Değişmiş Ayarları Onar — Önizleme";
                foreach (var m in statuses.Where(m => m.Tier != ModuleTier.Maintenance && m.IsDrifted))
                {
                    if (m.IsHkcuLocked)
                        skippedLocked.Add(m);
                    else if (m.State == ModuleState.Improvable)
                        toApply.Add(m);
                }
                break;

            case BulkDryRunKind.Profile:
                string profName = string.IsNullOrWhiteSpace(profile?.ProfileName)
                    ? (en ? "Profile" : "Profil")
                    : profile.ProfileName.Trim();
                planTitle = en ? $"Import Profile ({profName}) — Preview" : $"Profil İçe Aktar ({profName}) — Önizleme";
                if (profile is not null)
                {
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string rawId in profile.ModuleIds)
                    {
                        string id = string.Equals(rawId, "usb_selective_suspend", StringComparison.OrdinalIgnoreCase)
                            ? ModUsbPowerGuard
                            : rawId;
                        if (!seen.Add(id)) continue;
                        if (!statusMap.TryGetValue(id, out var m)) continue;
                        if (m.Tier == ModuleTier.Maintenance) continue;

                        if (m.State == ModuleState.NotApplicable)
                            notApplicable.Add(m);
                        else if (m.State == ModuleState.Optimal)
                            alreadyActive.Add(m);
                        else if (m.IsHkcuLocked)
                            skippedLocked.Add(m);
                        else
                            toApply.Add(m);
                    }
                }
                break;

            default:
                planTitle = string.Empty;
                break;
        }

        var diffItems = new List<BulkDryRunDiffItem>();
        foreach (var m in toApply)
        {
            foreach (var row in m.DiffRows)
                diffItems.Add(new BulkDryRunDiffItem(m.Id, m.Title, row));
        }

        bool requiresAdmin = toApply.Any(m => m.RequiresAdmin);
        return new BulkDryRunPlan(
            Kind: kind,
            PlanTitle: planTitle,
            ToApply: toApply,
            AlreadyActive: alreadyActive,
            NotApplicable: notApplicable,
            SkippedLocked: skippedLocked,
            DiffItems: diffItems,
            RequiresAdmin: requiresAdmin);
    }

    /// <summary>
    /// Applies ONLY modules where Tier == Recommended && AutoRecommended == true && State == Improvable.
    /// Optional and Maintenance modules NEVER enter this bundle.
    /// Cross-account elevated sessions lock and exclude all HKCU-writing modules.
    /// </summary>
    public OperationResult ApplyRecommended(HardwareSnapshot hw)
    {
        var statuses = InspectAll(hw);
        var targets = statuses
            .Where(m => m.Tier == ModuleTier.Recommended && m.AutoRecommended && !m.IsHkcuLocked && m.State == ModuleState.Improvable)
            .ToList();

        if (targets.Count == 0)
        {
            bool anyLocked = statuses.Any(m => m.Tier == ModuleTier.Recommended && m.IsHkcuLocked && m.State == ModuleState.Improvable);
            if (anyLocked)
                return new OperationResult(false, Strings.CrossAccountBundleWarning, RequiresElevation: false);
            return new OperationResult(true, Strings.EngineAllRecommendedOptimal);
        }

        bool isAdmin = IsAdministrator();
        bool anyRequiresAdmin = targets.Any(t => t.RequiresAdmin);
        if (anyRequiresAdmin && !isAdmin)
        {
            return new OperationResult(
                false,
                Strings.EngineRecommendedAdminRequired,
                RequiresElevation: true);
        }

        string? rpNote = anyRequiresAdmin ? _backupManager.TryCreateDailyRestorePoint(isAdmin) : null;
        var bundleBackup = new OptimizationBackup
        {
            ModuleId = "recommended_bundle",
            ModuleTitle = Strings.EngineBundleRecommendedTitleFormat(targets.Count),
            CreatedAt = DateTime.Now,
            RequiresAdmin = anyRequiresAdmin
        };

        var proof = new List<string>();
        int okCount = 0;
        var errors = new List<string>();
        string? savedPath = null;

        try
        {
            foreach (var target in targets)
            {
                if (!_moduleMap.TryGetValue(target.Id, out var mod)) continue;
                OperationResult res;
                try
                {
                    res = mod.Apply(hw, _backupManager, isAdmin, bundleBackup, proof);
                }
                catch (UnauthorizedAccessException ex)
                {
                    res = ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, $"OptimizationEngine.ApplyRecommended:{mod.Id}");
                }
                catch (Exception ex)
                {
                    DiagnosticLog.Error($"OptimizationEngine.ApplyRecommended:{mod.Id}", ex);
                    res = new OperationResult(false, Strings.UnexpectedErrorToastFormat(ex.Message));
                }

                if (res.Success) okCount++;
                else errors.Add($"{target.Title}: {res.Message}");
            }
        }
        finally
        {
            if (bundleBackup.TotalEntryCount > 0)
                savedPath = _backupManager.SaveBackup(bundleBackup);
        }

        string msg = errors.Count == 0
            ? Strings.EngineRecommendedAppliedFormat(okCount)
            : Strings.EngineRecommendedPartialFormat(okCount, targets.Count, string.Join(" | ", errors));

        return new OperationResult(
            Success: okCount > 0 && errors.Count == 0,
            Message: msg,
            BackupFilePath: savedPath,
            RestorePointNote: rpNote,
            ProofSummaryLines: proof);
    }

    internal static string FormatDriftRepairMessage(
        int okCount,
        int totalCount,
        IReadOnlyList<string> repairedLabels,
        IReadOnlyList<string> failedLabels)
    {
        if (okCount <= 0)
        {
            return failedLabels.Count > 0
                ? Strings.EngineDriftRepairFailedFormat(totalCount, string.Join(" | ", failedLabels))
                : Strings.EngineDriftRepairedFormat(0, totalCount);
        }

        string baseMsg = repairedLabels.Count > 0
            ? Strings.EngineDriftRepairedWithModulesFormat(okCount, totalCount, string.Join(", ", repairedLabels))
            : Strings.EngineDriftRepairedFormat(okCount, totalCount);

        if (failedLabels.Count > 0)
            return baseMsg + Strings.EngineDriftPartialFailedSuffixFormat(string.Join(" | ", failedLabels));

        return baseMsg;
    }

    public OperationResult RepairDriftedModules(HardwareSnapshot hw, IReadOnlyList<OptimizationModuleStatus> statuses)
    {
        var drifted = statuses.Where(m => m.IsDrifted && m.Tier != ModuleTier.Maintenance && !m.IsHkcuLocked).ToList();
        if (drifted.Count == 0)
        {
            if (IsCrossAccountElevated && statuses.Any(m => m.IsDrifted && m.IsHkcuLocked))
                return new OperationResult(false, Strings.CrossAccountBundleWarning, RequiresElevation: false);
            return new OperationResult(true, Strings.EngineNoDriftFound);
        }

        bool isAdmin = IsAdministrator();
        if (drifted.Any(d => d.RequiresAdmin) && !isAdmin)
        {
            return new OperationResult(
                false,
                Strings.EngineDriftAdminRequired,
                RequiresElevation: true);
        }

        var bundle = new OptimizationBackup
        {
            ModuleId = "drift_repair_bundle",
            ModuleTitle = Strings.EngineBundleDriftTitleFormat(drifted.Count),
            CreatedAt = DateTime.Now,
            RequiresAdmin = drifted.Any(d => d.RequiresAdmin)
        };

        var proof = new List<string>();
        var repairedLabels = new List<string>();
        var failedLabels = new List<string>();
        int okCount = 0;
        string? savedPath = null;

        try
        {
            foreach (var d in drifted)
            {
                if (!_moduleMap.TryGetValue(d.Id, out var mod)) continue;
                OperationResult res;
                try
                {
                    res = mod.Apply(hw, _backupManager, isAdmin, bundle, proof);
                }
                catch (UnauthorizedAccessException ex)
                {
                    res = ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, $"OptimizationEngine.RepairDrift:{mod.Id}");
                }
                catch (Exception ex)
                {
                    DiagnosticLog.Error($"OptimizationEngine.RepairDrift:{mod.Id}", ex);
                    res = new OperationResult(false, Strings.UnexpectedErrorToastFormat(ex.Message));
                }

                string label = $"{d.Title} ({d.Id})";
                if (res.Success)
                {
                    okCount++;
                    repairedLabels.Add(label);
                }
                else
                {
                    failedLabels.Add($"{label}: {res.Message}");
                }
            }
        }
        finally
        {
            if (bundle.TotalEntryCount > 0)
                savedPath = _backupManager.SaveBackup(bundle);
        }

        return new OperationResult(
            Success: okCount > 0,
            Message: FormatDriftRepairMessage(okCount, drifted.Count, repairedLabels, failedLabels),
            BackupFilePath: savedPath,
            ProofSummaryLines: proof);
    }

    public OperationResult ApplyProfile(TrueTickProfile profile, HardwareSnapshot hw)
    {
        if (!ProfileManager.TryValidate(profile, RegisteredModuleIds, out string err))
            return new OperationResult(false, Strings.ProfileInvalidToastFormat(err));

        var inspected = InspectAll(hw).ToDictionary(m => m.Id, StringComparer.OrdinalIgnoreCase);
        var toApply = new List<IOptimizationModule>();
        var lockedTitles = new List<string>();
        foreach (string id in profile.ModuleIds)
        {
            if (!_moduleMap.TryGetValue(id, out var mod)) continue;
            if (inspected.TryGetValue(mod.Id, out var st) && st.State == ModuleState.NotApplicable)
                continue;
            if (mod.WritesHkcu && IsCrossAccountElevated)
            {
                lockedTitles.Add(ModuleLocalization.TranslateModuleTitle(mod.Id, mod.Title));
                continue;
            }
            toApply.Add(mod);
        }

        if (toApply.Count == 0)
        {
            if (lockedTitles.Count > 0)
                return new OperationResult(false, Strings.CrossAccountBundleWarning, RequiresElevation: false);
            return new OperationResult(true, Strings.EngineProfileNoApplicable);
        }

        bool isAdmin = IsAdministrator();
        bool anyAdmin = toApply.Any(m => m.RequiresAdmin);
        if (anyAdmin && !isAdmin)
        {
            return new OperationResult(
                false,
                Strings.EngineProfileAdminRequired,
                RequiresElevation: true);
        }

        string? rpNote = anyAdmin ? _backupManager.TryCreateDailyRestorePoint(isAdmin) : null;
        var bundle = new OptimizationBackup
        {
            ModuleId = "profile_bundle",
            ModuleTitle = Strings.EngineBundleProfileTitleFormat(profile.ProfileName, toApply.Count),
            CreatedAt = DateTime.Now,
            RequiresAdmin = anyAdmin
        };

        var proof = new List<string>();
        int okCount = 0;
        var errors = new List<string>();
        string? savedPath = null;

        try
        {
            foreach (var mod in toApply)
            {
                OperationResult res;
                try
                {
                    res = mod.Apply(hw, _backupManager, isAdmin, bundle, proof);
                }
                catch (UnauthorizedAccessException ex)
                {
                    res = ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, $"OptimizationEngine.ApplyProfile:{mod.Id}");
                }
                catch (Exception ex)
                {
                    DiagnosticLog.Error($"OptimizationEngine.ApplyProfile:{mod.Id}", ex);
                    res = new OperationResult(false, Strings.UnexpectedErrorToastFormat(ex.Message));
                }

                if (res.Success) okCount++;
                else errors.Add($"{ModuleLocalization.TranslateModuleTitle(mod.Id, mod.Title)}: {res.Message}");
            }
        }
        finally
        {
            if (bundle.TotalEntryCount > 0)
                savedPath = _backupManager.SaveBackup(bundle);
        }

        string msg = errors.Count == 0
            ? Strings.EngineProfileAppliedFormat(profile.ProfileName, okCount)
            : Strings.EngineProfilePartialFormat(okCount, toApply.Count, string.Join(" | ", errors));

        return new OperationResult(
            Success: okCount > 0 && errors.Count == 0,
            Message: msg,
            BackupFilePath: savedPath,
            RestorePointNote: rpNote,
            ProofSummaryLines: proof);
    }

    // ---- Existing v1.0.0-beta test & compatibility static APIs ----

    internal static bool IsNvmeApstOptimal(int? idle, int? pri, int? sec)
    {
        bool anyPresent = idle.HasValue || pri.HasValue || sec.HasValue;
        return anyPresent
            && (!idle.HasValue || idle.Value == 0)
            && (!pri.HasValue || pri.Value == 0)
            && (!sec.HasValue || sec.Value == 0);
    }

    internal static OptimizationModuleStatus EvaluateHybridCpuStatus(HardwareSnapshot hw, int? epp0, int? epp1)
        => HybridCpuEppModule.EvaluateStatus(hw, epp0, epp1);

    internal static OptimizationModuleStatus EvaluateAudioPureStereoStatus(
        DefaultAudioEndpointInfo? ep,
        IReadOnlyList<string> detectedAudioSuites)
        => AudioPureStereoModule.EvaluateStatus(ep, detectedAudioSuites);

    internal static int? ReadPowerCfgAcIndex(string schemeGuid, string subGroupGuid, string settingGuid)
    {
        if (Guid.TryParse(schemeGuid, out var sc)
            && Guid.TryParse(subGroupGuid, out var sg)
            && Guid.TryParse(settingGuid, out var st))
        {
            if (PowerNative.TryReadAcValueIndex(sc, sg, st, out int native, out uint err))
                return native;
            if (PowerNative.IsUnsupportedPowerSettingError(err))
                return null;
        }

        var (rc, output) = BackupManager.RunPowerCfg($"/qh {schemeGuid} {subGroupGuid}");
        if (rc != 0 || string.IsNullOrWhiteSpace(output)) return null;
        return ParsePowerCfgAcIndexFromOutput(output, settingGuid);
    }

    internal static int? ParsePowerCfgAcIndexFromOutput(string output, string settingGuid)
    {
        if (string.IsNullOrWhiteSpace(output) || string.IsNullOrWhiteSpace(settingGuid))
            return null;

        int idx = output.IndexOf(settingGuid, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return null;

        string tail = output[idx..];
        int nextSetting = tail.IndexOf("GUID", 45, StringComparison.OrdinalIgnoreCase);
        if (nextSetting > 0)
            tail = tail[..nextSetting];

        // Match AC index line in both Turkish ("Geçerli AC Güç Ayarı Dizini: 0x...") and English ("Current AC Power Setting Index: 0x...")
        var acMatch = Regex.Match(tail, @"AC[^\r\n:]*:\s*0x([0-9a-fA-F]+)", RegexOptions.IgnoreCase);
        if (acMatch.Success && int.TryParse(acMatch.Groups[1].Value, System.Globalization.NumberStyles.HexNumber, null, out int parsed))
            return parsed;

        return null;
    }

    // ---- Privacy-Safe Markdown Report & File Naming ----

    private static readonly HashSet<string> CommonTechnicalUserWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "pro", "can", "amd", "user", "home", "core", "win", "gpu", "cpu", "ram", "ssd", "hdd",
        "admin", "administrator", "default", "public", "guest", "system", "local", "temp",
        "intel", "nvidia", "radeon", "windows", "desktop", "laptop", "gaming", "power", "basic",
        "lenovo", "asus", "dell", "acer", "razer", "omen", "legion", "msi", "gigabyte", "hp",
        "predator", "rog", "tuf", "alienware", "corsair", "logitech", "steelseries", "hyperx",
        "asrock", "zotac", "sapphire", "evga", "galax", "palit", "pny", "samsung", "crucial",
        "kingston", "kioxia", "micron", "mediatek", "qualcomm", "killer", "broadcom",
        "realtek", "nahimic", "dolby", "fxsound", "vantage", "armoury", "synapse", "icue", "ghub", "lghub"
    };

    private static readonly Regex WindowsSidRegex = new(
        @"\bS-1-(?:5-21|12-1)-\d+-\d+-\d+(?:-\d+)?\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex Ipv4CandidateRegex = new(
        @"(?<![A-Za-z0-9._-])(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})(?![A-Za-z0-9._-])",
        RegexOptions.Compiled);

    private static readonly Regex Ipv6CandidateRegex = new(
        @"(?<![A-Za-z0-9_:])(?:[0-9A-Fa-f]{0,4}:){2,7}[0-9A-Fa-f]{0,4}(?:%[A-Za-z0-9._-]+)?(?![A-Za-z0-9_:])",
        RegexOptions.Compiled);

    private static readonly Regex GatewayContextBeforeRegex = new(
        @"(?:Modem|Gateway|Ağ\s+Geçidi|Default\s+Gateway|Varsayılan\s+Ağ\s+Geçidi|Router)[\s:(\-=`\[]*$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex VersionPrefixBeforeRegex = new(
        @"(?:\bv\.?|\bver(?:sion)?|\bbuild|\bdriver|\bsürücü|\bsürüm|\bos\s+build|\bwin(?:dows)?\s+build)[\s:=(\[]*$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static bool IsGatewayContextBefore(string text, int matchIndex)
    {
        if (matchIndex <= 0) return false;
        int start = Math.Max(0, matchIndex - 32);
        string prefix = text[start..matchIndex];
        return GatewayContextBeforeRegex.IsMatch(prefix);
    }

    private static bool IsVersionContextBefore(string text, int matchIndex)
    {
        if (matchIndex <= 0) return false;
        int start = Math.Max(0, matchIndex - 24);
        string prefix = text[start..matchIndex];
        return VersionPrefixBeforeRegex.IsMatch(prefix);
    }

    private static bool IsValidIpv4Octet(string s)
    {
        if (s.Length == 0 || s.Length > 3) return false;
        if (s.Length > 1 && s[0] == '0') return false;
        return int.TryParse(s, out int val) && val is >= 0 and <= 255;
    }

    private static string MaskIpAddresses(string text)
    {
        // 1. Mask IPv4 (strict 0..255 octets, reject version prefixes like v/Build/Driver)
        text = Ipv4CandidateRegex.Replace(text, m =>
        {
            if (!IsValidIpv4Octet(m.Groups[1].Value)
                || !IsValidIpv4Octet(m.Groups[2].Value)
                || !IsValidIpv4Octet(m.Groups[3].Value)
                || !IsValidIpv4Octet(m.Groups[4].Value))
            {
                return m.Value;
            }

            if (IsVersionContextBefore(text, m.Index))
                return m.Value;

            return IsGatewayContextBefore(text, m.Index) ? "<GATEWAY>" : "<IP>";
        });

        // 2. Mask IPv6 (must contain "::" or 7 colons, validated via IPAddress.TryParse; preserves HH:mm:ss & MACs)
        text = Ipv6CandidateRegex.Replace(text, m =>
        {
            string val = m.Value;
            if (val == "::")
                return val;

            bool hasDoubleColon = val.Contains("::", StringComparison.Ordinal);
            if (!hasDoubleColon)
            {
                int colons = 0;
                for (int i = 0; i < val.Length; i++)
                    if (val[i] == ':') colons++;
                if (colons != 7)
                    return val;
            }

            if (!IPAddress.TryParse(val, out var parsed) || parsed.AddressFamily != AddressFamily.InterNetworkV6)
                return val;

            return IsGatewayContextBefore(text, m.Index) ? "<GATEWAY>" : "<IP>";
        });

        return text;
    }

    private static readonly Regex ShortDosUserBackslashRegex = new(
        @"(?<=\\Users\\)[A-Za-z0-9_!#$%&'()\-@{}~]+~\d+(?=\\|$|\s|""|'|`)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex ShortDosUserSlashRegex = new(
        @"(?<=/Users/)[A-Za-z0-9_!#$%&'()\-@{}~]+~\d+(?=/|$|\s|""|'|`)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    internal static string SanitizeReportPrivacy(
        string text,
        string? userProfileOverride = null,
        string? userNameOverride = null,
        string? machineNameOverride = null,
        string? interactiveUserNameOverride = null)
    {
        if (string.IsNullOrEmpty(text)) return text;

        string userProfile = userProfileOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string userName = userNameOverride ?? Environment.UserName;
        string machineName = machineNameOverride ?? Environment.MachineName;
        string? interactiveUser = interactiveUserNameOverride
            ?? (ElevationGuard.Current.IsCrossAccountElevation ? ElevationGuard.TryGetInteractiveSessionUserName() : null);

        // 1. Always mask full %USERPROFILE% path first (highest priority, never corrupts words)
        if (!string.IsNullOrWhiteSpace(userProfile))
        {
            text = Regex.Replace(text, Regex.Escape(userProfile), "%USERPROFILE%", RegexOptions.IgnoreCase);
            string fwdProfile = userProfile.Replace('\\', '/');
            if (!string.Equals(fwdProfile, userProfile, StringComparison.Ordinal))
                text = Regex.Replace(text, Regex.Escape(fwdProfile), "%USERPROFILE%", RegexOptions.IgnoreCase);
        }

        // 2. Mask Windows SIDs (S-1-5-21-...) and 8.3 short DOS user profile paths (C:\Users\NAME~1\...)
        text = WindowsSidRegex.Replace(text, "<SID>");
        text = ShortDosUserBackslashRegex.Replace(text, "<USER>");
        text = ShortDosUserSlashRegex.Replace(text, "<USER>");

        // 3. Mask active userName and (if distinct) interactive desktop user in cross-account sessions
        var userCandidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(userName))
            userCandidates.Add(userName.Trim());
        if (!string.IsNullOrWhiteSpace(interactiveUser)
            && !userCandidates.Contains(interactiveUser.Trim(), StringComparer.OrdinalIgnoreCase))
            userCandidates.Add(interactiveUser.Trim());

        foreach (string candidate in userCandidates)
        {
            string escUser = Regex.Escape(candidate);

            text = Regex.Replace(
                text,
                $@"(?<=\\Users\\){escUser}(?=\\|$|\s|""|'|`)",
                "<USER>",
                RegexOptions.IgnoreCase);

            text = Regex.Replace(
                text,
                $@"(?<=/Users/){escUser}(?=/|$|\s|""|'|`)",
                "<USER>",
                RegexOptions.IgnoreCase);

            if (!CommonTechnicalUserWords.Contains(candidate))
            {
                text = Regex.Replace(
                    text,
                    $@"(?<=\\){escUser}(?=\\)",
                    "<USER>",
                    RegexOptions.IgnoreCase);
            }

            text = Regex.Replace(
                text,
                $@"(?<=(?:Kullanıcı|User)\s*:\s*){escUser}\b",
                "<USER>",
                RegexOptions.IgnoreCase);

            // Standalone word masking ONLY for non-short, non-common usernames (>= 5 chars)
            if (candidate.Length >= 5 && !CommonTechnicalUserWords.Contains(candidate))
            {
                text = Regex.Replace(text, $@"\b{escUser}\b", "<USER>", RegexOptions.IgnoreCase);
            }
        }

        // 4. Mask machineName when distinct and non-common
        if (!string.IsNullOrWhiteSpace(machineName)
            && machineName.Length >= 4
            && !CommonTechnicalUserWords.Contains(machineName))
        {
            text = Regex.Replace(text, $@"\b{Regex.Escape(machineName)}\b", "<PC>", RegexOptions.IgnoreCase);
        }

        // 5. Mask gateway & other IPv4/IPv6 addresses without corrupting timestamps, MACs, driver versions, or OS builds
        text = MaskIpAddresses(text);

        return text;
    }

    public static string BuildAnonymousHardwareCode(HardwareSnapshot hw)
    {
        ArgumentNullException.ThrowIfNull(hw);

        string prefix = hw.IsLaptop ? "L" : "D";
        int memGb = (int)Math.Round(hw.Memory.InstalledGb > 0 ? hw.Memory.InstalledGb : hw.Memory.TotalGb);
        string gpus = hw.GpuDevices.Count > 0
            ? string.Join("|", hw.GpuDevices.Select(g => (g.Name ?? string.Empty).Trim().ToUpperInvariant()).OrderBy(x => x, StringComparer.Ordinal))
            : string.Empty;
        string fingerprint = string.Join("||",
            prefix,
            (hw.CpuName ?? string.Empty).Trim().ToUpperInvariant(),
            hw.PhysicalCores.ToString(),
            hw.LogicalProcessors.ToString(),
            memGb.ToString(),
            gpus,
            (hw.StorageC.ModelName ?? string.Empty).Trim().ToUpperInvariant());

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint));
        return $"{prefix}{hash[0]:X2}{hash[1]:X2}";
    }

    public static string BuildDefaultReportFileName(HardwareSnapshot hw, DateTime? timestampOverride = null)
    {
        DateTime ts = timestampOverride ?? DateTime.Now;
        string hwCode = BuildAnonymousHardwareCode(hw);
        return $"TT_{ts:yyMMdd}_{ts:HHmm}_{hwCode}.md";
    }

    private static string EscapeMdCell(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "—";
        return value.Replace("|", "\\|", StringComparison.Ordinal).Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal).Trim();
    }

    public string BuildDiagnosticMarkdownReport(
        HardwareSnapshot hw,
        IReadOnlyList<OptimizationModuleStatus> modules,
        DiagnosticReportSessionContext? sessionContext = null)
    {
        bool en = LocalizationService.IsEnglish;
        string hwCode = BuildAnonymousHardwareCode(hw);
        var (readyBaseline, totalBaseline) = CalculateSafeBaselineProgress(modules);
        int driftedCount = modules.Count(m => m.IsDrifted && m.Tier != ModuleTier.Maintenance && !m.IsHkcuLocked);

        string roleLabel = IsCrossAccountElevated
            ? (en ? "Administrator (Different Account — HKCU Locked)" : "Yönetici (Farklı Hesap — HKCU Kilitli)")
            : (IsAdministrator() ? (en ? "Administrator" : "Yönetici (Admin)") : (en ? "Standard User" : "Standart Kullanıcı"));

        var rebar = ProofSnapshotService.DetectPrimaryGpuReBar(hw);
        var timer = ProofSnapshotService.QueryTimerResolution();
        string timerSummary = timer.IsSupported
            ? $"{Strings.FormatDecimal(timer.CurrentMs, "0.###")} ms ({Strings.FormatDecimal(timer.MaxMs, "0.###")}–{Strings.FormatDecimal(timer.MinMs, "0.###")} ms)"
            : Strings.ProofUnavailable;

        string oemText = hw.OemSuites.Count > 0 ? string.Join(", ", hw.OemSuites) : (en ? "None" : "Yok");
        string audioText = hw.AudioSuites.Count > 0 ? string.Join(", ", hw.AudioSuites) : (en ? "None" : "Yok");
        string baselineCell = driftedCount > 0
            ? (en ? $"{readyBaseline}/{totalBaseline} Active ({driftedCount} changed)" : $"{readyBaseline}/{totalBaseline} Aktif ({driftedCount} değişmiş)")
            : (en ? $"{readyBaseline}/{totalBaseline} Active" : $"{readyBaseline}/{totalBaseline} Aktif");

        var sb = new StringBuilder();
        sb.AppendLine(en ? $"# {AppInfo.FullTitle} — System Diagnostic Report" : $"# {AppInfo.FullTitle} — Sistem Teşhis Raporu");
        sb.AppendLine(en
            ? "> Privacy: Username, computer name, SID, and local IP addresses are automatically masked."
            : "> Gizlilik: Kullanıcı adı, bilgisayar adı, SID ve yerel IP adresleri otomatik maskelendi.");
        sb.AppendLine();

        // 1. Kompakt Özet Tablosu
        sb.AppendLine(en ? "| Field | Value |" : "| Alan | Değer |");
        sb.AppendLine("| --- | --- |");
        sb.AppendLine(en
            ? $"| Version | `{AppInfo.DisplayVersion}` |"
            : $"| Sürüm | `{AppInfo.DisplayVersion}` |");
        sb.AppendLine(en
            ? $"| Device Code | `{hwCode}` |"
            : $"| Cihaz Kodu | `{hwCode}` |");
        sb.AppendLine(en
            ? $"| Scan | {hw.ScannedAt:yyyy-MM-dd HH:mm:ss} ({hw.ScanElapsedMs} ms) |"
            : $"| Tarama | {hw.ScannedAt:dd.MM.yyyy HH:mm:ss} ({hw.ScanElapsedMs} ms) |");
        sb.AppendLine(en
            ? $"| Privilege | {EscapeMdCell(roleLabel)} |"
            : $"| Yetki | {EscapeMdCell(roleLabel)} |");
        string chassisSuffix = hw.SmbiosChassisType.HasValue
            ? $" • SMBIOS Type 3: 0x{hw.SmbiosChassisType.Value:X2} ({HardwareProbe.ClassifyChassisType(hw.SmbiosChassisType)})"
            : string.Empty;
        string localizedScheme = PowerNative.LocalizePowerSchemeName(hw.ActivePowerSchemeGuid, hw.ActivePowerSchemeName);
        sb.AppendLine(en
            ? $"| Device & Power | {EscapeMdCell($"{ModuleLocalization.TranslateDeviceTypeLabel(hw.DeviceTypeLabel)}{chassisSuffix} • Plan: {localizedScheme} • Overlay(AC): {PowerNative.FormatOverlayFriendlyName(hw.ActiveOverlayAcPowerScheme)}")} |"
            : $"| Cihaz ve Güç | {EscapeMdCell($"{hw.DeviceTypeLabel}{chassisSuffix} • Plan: {localizedScheme} • Overlay(AC): {PowerNative.FormatOverlayFriendlyName(hw.ActiveOverlayAcPowerScheme)}")} |");
        sb.AppendLine(en
            ? $"| OS | {EscapeMdCell($"{hw.OsInfo.WindowsVersionLabel} • Uptime: {ModuleLocalization.TranslateUptime(hw.OsInfo.UptimeFormatted)}")} |"
            : $"| OS | {EscapeMdCell($"{hw.OsInfo.WindowsVersionLabel} • Çalışma Süresi: {hw.OsInfo.UptimeFormatted}")} |");
        sb.AppendLine(en
            ? $"| Core Tweaks | {EscapeMdCell(baselineCell)} |"
            : $"| Temel Ayarlar | {EscapeMdCell(baselineCell)} |");
        sb.AppendLine(en
            ? $"| Security / ReBAR / Timer | {EscapeMdCell($"HVCI: {ModuleLocalization.TranslateSecurityFlag(hw.HvciStatus)} • BitLocker: {ModuleLocalization.TranslateSecurityFlag(hw.BitLockerStatus)} • TRIM: {(hw.IsTrimEnabled ? "On" : "Off")} • HPET: {(hw.IsHpetForced ? "Forced (Warn)" : "Default")} • ReBAR: {rebar.DisplayLabel} • Timer: {timerSummary}")} |"
            : $"| Güvenlik / ReBAR / Timer | {EscapeMdCell($"HVCI: {hw.HvciStatus} • BitLocker: {hw.BitLockerStatus} • TRIM: {(hw.IsTrimEnabled ? "Açık" : "Kapalı")} • HPET: {(hw.IsHpetForced ? "Zorlanmış (Uyarı)" : "Varsayılan")} • ReBAR: {rebar.DisplayLabel} • Timer: {timerSummary}")} |");
        sb.AppendLine(en
            ? $"| OEM / Audio | {EscapeMdCell($"OEM: {oemText} • Audio: {audioText}")} |"
            : $"| OEM / Ses | {EscapeMdCell($"OEM: {oemText} • Ses: {audioText}")} |");
        sb.AppendLine();

        // 2. Donanım Profili
        sb.AppendLine(en ? "## Hardware Profile" : "## Donanım Kimliği");
        sb.AppendLine(en
            ? $"- **Processor:** {hw.CpuName} ({hw.PhysicalCores}C / {hw.LogicalProcessors}T, {ModuleLocalization.TranslateTopologyLabel(hw.TopologyLabel)})"
            : $"- **İşlemci:** {hw.CpuName} ({hw.PhysicalCores}C / {hw.LogicalProcessors}T, {hw.TopologyLabel})");
        sb.AppendLine(en
            ? $"- **Memory (RAM):** {ModuleLocalization.TranslateRamSummary(hw.Memory)} • Usage: {Strings.FormatDecimal(hw.Memory.UsedGb, "0.#")}/{Strings.FormatDecimal(hw.Memory.TotalGb, "0.#")} GB ({hw.Memory.UsedPercent}%) • {ModuleLocalization.TranslateRamSpeedSlots(hw.Memory)}"
            : $"- **Bellek (RAM):** {hw.Memory.CapacityDisplay} • Kullanım: {Strings.FormatDecimal(hw.Memory.UsedGb, "0.#")}/{Strings.FormatDecimal(hw.Memory.TotalGb, "0.#")} GB (%{hw.Memory.UsedPercent}) • {hw.Memory.SpeedAndSlotSummary}");
        sb.AppendLine(en
            ? $"- **Graphics ({ModuleLocalization.TranslateTopologyLabel(hw.GpuTopologyBadge)}):**"
            : $"- **Ekran Kartları ({hw.GpuTopologyBadge}):**");
        foreach (var g in hw.GpuDevices)
        {
            string vram = g.VramGb > 0 ? $" • {Strings.FormatDecimal(g.VramGb, "0.#")} GB VRAM" : "";
            string pcie = g.PcieCurrentLinkWidth > 0 && g.PcieMaxLinkWidth > 0
                ? $" • PCIe x{g.PcieCurrentLinkWidth}/x{g.PcieMaxLinkWidth}" : "";
            sb.AppendLine($"  - {g.Summary}{vram}{pcie}");
        }
        if (hw.HagsRuntime is { Queried: true } hagsRt)
        {
            sb.AppendLine(en
                ? $"  - WDDM 2.7 HAGS Runtime: Supported={(hagsRt.HwSchSupported ? "Yes" : "No")}, Enabled={(hagsRt.HwSchEnabled ? "Yes" : "No")}, DefaultOn={(hagsRt.HwSchEnabledByDefault ? "Yes" : "No")}"
                : $"  - WDDM 2.7 HAGS Durumu: Destek={(hagsRt.HwSchSupported ? "Evet" : "Hayır")}, Aktif={(hagsRt.HwSchEnabled ? "Evet" : "Hayır")}, VarsayılanAçık={(hagsRt.HwSchEnabledByDefault ? "Evet" : "Hayır")}");
        }
        string storageModel = ModuleLocalization.TranslateStorageModelName(hw.StorageC.ModelName);
        sb.AppendLine(en
            ? $"- **Storage (C:):** {storageModel} ({hw.StorageC.InterfaceType}, SSD Confirmed: {(hw.StorageC.IsSsdConfirmed ? "Yes" : "No")}) • {Strings.FormatDecimal(hw.StorageC.FreeGb, "0.#")}/{Strings.FormatDecimal(hw.StorageC.TotalGb, "0.#")} GB free ({hw.StorageC.UsedPercent}% used)"
            : $"- **Depolama (C:):** {storageModel} ({hw.StorageC.InterfaceType}, SSD Doğrulandı: {(hw.StorageC.IsSsdConfirmed ? "Evet" : "Hayır")}) • {Strings.FormatDecimal(hw.StorageC.FreeGb, "0.#")}/{Strings.FormatDecimal(hw.StorageC.TotalGb, "0.#")} GB boş (%{hw.StorageC.UsedPercent} dolu)");
        sb.AppendLine(en
            ? $"- **Network:** {(hw.Network.IsConnected ? $"{hw.Network.ConnectionType} • {hw.Network.AdapterName} ({ModuleLocalization.FormatNetworkLinkSpeed(hw.Network)})" : "Disconnected")}"
            : $"- **Ağ:** {(hw.Network.IsConnected ? $"{hw.Network.ConnectionType} • {hw.Network.AdapterName} ({ModuleLocalization.FormatNetworkLinkSpeed(hw.Network)})" : "Bağlı değil")}");
        sb.AppendLine(en
            ? $"- **Displays:** {(hw.Displays.Count > 0 ? string.Join(" | ", hw.Displays.Select(d => $"{ModuleLocalization.TranslateDisplayFriendlyName(d.FriendlyName)} {d.ModeSummary} (Max {d.MaxSupportedHz} Hz)")) : "Unavailable")}"
            : $"- **Ekranlar:** {(hw.Displays.Count > 0 ? string.Join(" | ", hw.Displays.Select(d => $"{ModuleLocalization.TranslateDisplayFriendlyName(d.FriendlyName)} {d.ModeSummary} (Max {d.MaxSupportedHz} Hz)")) : "Okunamadı")}");
        sb.AppendLine(en
            ? $"- **Startup Apps:** {hw.StartupAppCount} enabled"
            : $"- **Başlangıç Uygulamaları:** {hw.StartupAppCount} etkin");
        sb.AppendLine();

        // 3. Akıllı Darboğaz Bulguları
        int autoImp = modules.Count(m => m.Tier == ModuleTier.Recommended && m.AutoRecommended && m.State == ModuleState.Improvable);
        var findings = HardwareProbe.BuildSmartFindings(hw, autoImp);
        sb.AppendLine(en ? "## Smart Bottleneck Findings" : "## Akıllı Darboğaz Bulguları");
        if (findings.Count == 0)
        {
            sb.AppendLine(en ? "- No critical bottlenecks detected." : "- Kritik darboğaz tespit edilmedi.");
        }
        else
        {
            foreach (var f in findings)
                sb.AppendLine($"- **[{f.Severity}] {ModuleLocalization.TranslateSmartFindingTitle(f)}:** {ModuleLocalization.TranslateSmartFindingDetail(f)}");
        }
        sb.AppendLine();

        // 4. Modül Özeti Tablosu + Kompakt Parametre Ayrıntıları
        sb.AppendLine(en ? "## Optimization Modules" : "## Optimizasyon Modülleri");
        sb.AppendLine(en ? "### Module Summary" : "### Modül Özeti");
        sb.AppendLine(en ? "| Module | Category | Status | Summary |" : "| Modül | Kategori | Durum | Özet |");
        sb.AppendLine("| --- | --- | --- | --- |");

        foreach (var tier in new[] { ModuleTier.Recommended, ModuleTier.Optional, ModuleTier.Maintenance })
        {
            foreach (var m in modules.Where(x => x.Tier == tier))
            {
                string driftTag = m.IsDrifted ? (en ? " [Changed]" : " [Değişmiş]") : "";
                bool labelAlreadyManual = string.Equals(m.StateLabel, StateLabels.Manuel, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(m.StateLabel, Strings.StateManualLabel, StringComparison.OrdinalIgnoreCase);
                string autoTag = tier == ModuleTier.Recommended
                    && !m.AutoRecommended
                    && !labelAlreadyManual
                    && m.State != ModuleState.NotApplicable
                    ? (en ? " [Manual]" : " [Manuel]")
                    : "";
                string lockTag = m.IsHkcuLocked ? (en ? " [HKCU Locked]" : " [HKCU Kilitli]") : "";
                string statusCell = $"{m.StateLabel}{driftTag}{autoTag}{lockTag}";
                string categoryCell = FormatReportCategoryCell(m.Category, tier, en);
                sb.AppendLine($"| **{EscapeMdCell(m.Title)}** (`{m.Id}`) | {EscapeMdCell(categoryCell)} | {EscapeMdCell(statusCell)} | {EscapeMdCell(m.ShortSummary)} |");
            }
        }
        sb.AppendLine();

        sb.AppendLine(en ? "### Parameter Details" : "### Parametre Ayrıntıları");
        foreach (var tier in new[] { ModuleTier.Recommended, ModuleTier.Optional, ModuleTier.Maintenance })
        {
            foreach (var m in modules.Where(x => x.Tier == tier && x.DiffRows.Count > 0))
            {
                sb.AppendLine($"- **{m.Title}** (`{m.Id}`):");
                foreach (var r in m.DiffRows)
                    sb.AppendLine($"  - `{r.Label}`: `{r.CurrentValue}` -> `{r.TargetValue}`");
            }
        }
        sb.AppendLine();

        // 5. Zenginleştirilmiş Oturum Bölümleri (İlk Tarama Önerileri + Uygulananlar + Geri Alınanlar + Oturum Günlüğü)
        sb.AppendLine(Strings.ReportSectionInitialRecommendations);
        if (sessionContext is null)
        {
            sb.AppendLine(Strings.ReportOutOfSessionNote);
        }
        else
        {
            var initRec = sessionContext.InitialRecommendations;
            if (initRec is not null && (initRec.PriorityActions.Count > 0 || initRec.ImprovableRecommendedModules.Count > 0))
            {
                sb.AppendLine(en
                    ? $"- **Captured At:** {initRec.CapturedAt:yyyy-MM-dd HH:mm:ss}"
                    : $"- **İlk Tarama Zamanı:** {initRec.CapturedAt:dd.MM.yyyy HH:mm:ss}");
                foreach (var action in initRec.PriorityActions)
                {
                    var (actionTitle, actionDetail) = AdvisorEngine.ResolveInitialPriorityAction(action);
                    sb.AppendLine($"- **{actionTitle}:** {actionDetail}");
                }
                foreach (var modItem in initRec.ImprovableRecommendedModules)
                {
                    string title = ModuleLocalization.TranslateModuleTitle(modItem.ModuleId, modItem.FallbackTitle);
                    sb.AppendLine(en
                        ? $"- Recommended package candidate: **{title}** (`{modItem.ModuleId}`)"
                        : $"- Önerilen paket adayı: **{title}** (`{modItem.ModuleId}`)");
                }
            }
            else
            {
                sb.AppendLine(Strings.ReportInitialNone);
            }
        }
        sb.AppendLine();

        sb.AppendLine(Strings.ReportSectionAppliedThisSession);
        if (sessionContext is null)
        {
            sb.AppendLine(Strings.ReportOutOfSessionNote);
        }
        else if (sessionContext.AppliedActions is { Count: > 0 } applied)
        {
            foreach (var entry in applied)
            {
                string statusTag = entry.Success ? (en ? "OK" : "Başarılı") : (en ? "Failed" : "Hata");
                sb.AppendLine($"- `[{entry.Timestamp:HH:mm:ss}]` **[{statusTag}] {entry.Target}:** {entry.Summary}");
            }
        }
        else
        {
            sb.AppendLine(Strings.ReportAppliedNone);
        }
        sb.AppendLine();

        sb.AppendLine(Strings.ReportSectionRevertedThisSession);
        if (sessionContext is null)
        {
            sb.AppendLine(Strings.ReportOutOfSessionNote);
        }
        else if (sessionContext.RevertedActions is { Count: > 0 } reverted)
        {
            foreach (var entry in reverted)
            {
                string statusTag = entry.Success ? (en ? "OK" : "Başarılı") : (en ? "Failed" : "Hata");
                sb.AppendLine($"- `[{entry.Timestamp:HH:mm:ss}]` **[{statusTag}] {entry.Target}:** {entry.Summary}");
            }
        }
        else
        {
            sb.AppendLine(Strings.ReportRevertedNone);
        }
        sb.AppendLine();

        sb.AppendLine(Strings.ReportSectionSessionLog);
        if (sessionContext is null)
        {
            sb.AppendLine(Strings.ReportOutOfSessionNote);
        }
        else if (sessionContext.RecentLogLines is { Count: > 0 } logs)
        {
            sb.AppendLine("```text");
            foreach (string line in logs.TakeLast(60))
                sb.AppendLine(line);
            sb.AppendLine("```");
        }
        else
        {
            sb.AppendLine(Strings.ReportSessionLogNone);
        }
        sb.AppendLine();

        return SanitizeReportPrivacy(sb.ToString());
    }

    public string BuildDiagnosticPlainTextReport(
        HardwareSnapshot hw,
        IReadOnlyList<OptimizationModuleStatus> modules,
        DiagnosticReportSessionContext? sessionContext = null)
    {
        string markdown = BuildDiagnosticMarkdownReport(hw, modules, sessionContext);
        return ConvertMarkdownReportToPlainText(markdown);
    }

    internal static string ConvertMarkdownReportToPlainText(string markdown)
    {
        if (string.IsNullOrEmpty(markdown)) return string.Empty;

        var lines = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var sb = new StringBuilder(markdown.Length);

        foreach (string rawLine in lines)
        {
            string trimmed = rawLine.Trim();
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
                continue;

            // Skip Markdown table separator rows like "| --- | --- |"
            if (trimmed.StartsWith("|", StringComparison.Ordinal)
                && trimmed.EndsWith("|", StringComparison.Ordinal)
                && Regex.IsMatch(trimmed, @"^\|[\s:\-\|]+\|$"))
            {
                continue;
            }

            if (trimmed.StartsWith("|", StringComparison.Ordinal) && trimmed.EndsWith("|", StringComparison.Ordinal))
            {
                var cells = Regex.Split(trimmed[1..^1], @"(?<!\\)\|")
                    .Select(c => StripInlineMarkdown(c.Replace(@"\|", "|", StringComparison.Ordinal)).Trim())
                    .ToList();
                if (cells.Count == 2)
                    sb.AppendLine($"{cells[0]}: {cells[1]}");
                else
                    sb.AppendLine(string.Join(" | ", cells));
                continue;
            }

            string clean = rawLine;
            if (trimmed.StartsWith("### ", StringComparison.Ordinal))
                clean = trimmed[4..];
            else if (trimmed.StartsWith("## ", StringComparison.Ordinal))
                clean = trimmed[3..];
            else if (trimmed.StartsWith("# ", StringComparison.Ordinal))
                clean = trimmed[2..];
            else if (trimmed.StartsWith("> ", StringComparison.Ordinal))
                clean = trimmed[2..];

            sb.AppendLine(StripInlineMarkdown(clean));
        }

        return sb.ToString().TrimEnd() + Environment.NewLine;
    }

    private static string StripInlineMarkdown(string line)
    {
        if (string.IsNullOrEmpty(line)) return line;
        return line
            .Replace("**", string.Empty, StringComparison.Ordinal)
            .Replace("`", string.Empty, StringComparison.Ordinal);
    }

    public static (int Ready, int Total) CalculateSafeBaselineProgress(IReadOnlyList<OptimizationModuleStatus> mods)
    {
        var eligible = mods
            .Where(m => m.Tier == ModuleTier.Recommended
                && m.AutoRecommended
                && m.State != ModuleState.NotApplicable)
            .ToList();
        int ready = eligible.Count(m => m.State == ModuleState.Optimal);
        return (ready, eligible.Count);
    }

    public static int GetCategorySortRank(string? category) => (category ?? string.Empty).Trim() switch
    {
        "Giriş" or "Input" => 0,
        "Görüntü" or "Display" => 1,
        "Sistem" or "System" => 2,
        "Disk" => 3,
        "Ağ" or "Network" => 4,
        "Ses" or "Audio" => 5,
        "Bakım" or "Maintenance" => 6,
        _ => 7
    };

    public static int GetModulePriorityRank(OptimizationModuleStatus m)
    {
        if (m.State == ModuleState.Improvable)
        {
            if (m.Tier == ModuleTier.Recommended)
                return m.AutoRecommended ? 0 : 1; // 0 = Pakette, 1 = Manuel
            return 0;
        }
        if (m.State == ModuleState.Optimal)
            return 2;
        return 3; // NotApplicable (Gerekmez)
    }

    public static List<OptimizationModuleStatus> OrderTierModulesForScan(IEnumerable<OptimizationModuleStatus> tierModules)
    {
        return tierModules
            .Select((m, idx) => (Module: m, OriginalIndex: idx))
            .OrderBy(x => GetModulePriorityRank(x.Module))
            .ThenBy(x => GetCategorySortRank(x.Module.Category))
            .ThenBy(x => x.OriginalIndex)
            .Select(x => x.Module)
            .ToList();
    }

    public static bool RequiresRebootForModule(string moduleId) => moduleId switch
    {
        ModWinGamePrioNet
            or ModGpuPresentationHygiene
            or ModEthernetEeeGuard
            or ModAudioPureStereo
            or ModGlobalTimerRes
            or ModNvidiaFvSvc
            or ModNetRscFlowControl
            or ModDwmMpoToggle
            or ModOsServicesFastStartup
            or ModBrokenTweakRepair => true,
        _ => false
    };

    internal static string FormatReportCategoryCell(string category, ModuleTier tier, bool isEnglish)
    {
        string cleanCategory = string.IsNullOrWhiteSpace(category) ? string.Empty : category.Trim();
        string tierShort = tier switch
        {
            ModuleTier.Recommended => isEnglish ? "Rec" : "Önerilen",
            ModuleTier.Optional => isEnglish ? "Opt" : "İsteğe Bağlı",
            _ => isEnglish ? "Maint" : "Bakım"
        };

        if (tier == ModuleTier.Maintenance
            || string.IsNullOrEmpty(cleanCategory)
            || string.Equals(cleanCategory, tierShort, StringComparison.OrdinalIgnoreCase))
        {
            return string.IsNullOrEmpty(cleanCategory) ? tierShort : cleanCategory;
        }

        return $"{cleanCategory} ({tierShort})";
    }

    public static string BuildRecommendedApplyToolTip(IReadOnlyList<OptimizationModuleStatus> mods)
    {
        var pending = mods
            .Where(m => m.Tier == ModuleTier.Recommended && m.AutoRecommended && m.State == ModuleState.Improvable)
            .Select(m => m.Title)
            .ToList();

        if (pending.Count == 0)
            return LocalizationService.IsEnglish
                ? "All recommended baseline optimizations for this device are already active."
                : "Bu cihaz için paketteki tüm önerilen ayarlar zaten aktif.";

        return (LocalizationService.IsEnglish
            ? "Included in the safe package for this device:\n• "
            : "Bu cihaz için pakete dahil edilen ayarlar:\n• ") + string.Join("\n• ", pending);
    }
}
