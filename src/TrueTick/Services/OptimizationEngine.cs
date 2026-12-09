using System.Diagnostics;
using System.IO;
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

    // Optional module IDs (7)
    public const string ModGlobalTimerRes = GlobalTimerResModule.ModuleId;
    public const string ModNvidiaFvSvc = NvidiaFvSvcModule.ModuleId;
    public const string ModNetRscFlowControl = NetRscFlowControlModule.ModuleId;
    public const string ModWin11AiWidgetsBrake = Win11AiWidgetsBrakeModule.ModuleId;
    public const string ModDwmMpoToggle = DwmMpoToggleModule.ModuleId;
    public const string ModDesktopCoreParkingOff = DesktopCoreParkingOffModule.ModuleId;
    public const string ModOsServicesFastStartup = OsServicesFastStartupModule.ModuleId;

    // Maintenance module IDs (2)
    public const string ModBrokenTweakRepair = BrokenTweakRepairModule.ModuleId;
    public const string ModSafeTempCleanup = SafeTempCleanupModule.ModuleId;

    private readonly BackupManager _backupManager;
    private readonly ElevationContext? _elevationOverride;
    private readonly IReadOnlyList<IOptimizationModule> _modules;
    private readonly Dictionary<string, IOptimizationModule> _moduleMap;

    public OptimizationEngine(BackupManager backupManager, ElevationContext? elevationContextOverride = null)
    {
        _backupManager = backupManager;
        _elevationOverride = elevationContextOverride;
        _modules = new IOptimizationModule[]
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

            // Optional (8)
            new WinTelemetryEdgeGuardModule(),
            new GlobalTimerResModule(),
            new NvidiaFvSvcModule(),
            new NetRscFlowControlModule(),
            new Win11AiWidgetsBrakeModule(),
            new DwmMpoToggleModule(),
            new DesktopCoreParkingOffModule(),
            new OsServicesFastStartupModule(),

            // Maintenance (2)
            new BrokenTweakRepairModule(),
            new SafeTempCleanupModule()
        };

        _moduleMap = new Dictionary<string, IOptimizationModule>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in _modules)
            _moduleMap[m.Id] = m;
        // Legacy v1.0 alias
        _moduleMap["usb_selective_suspend"] = _moduleMap[ModUsbPowerGuard];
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

    public IReadOnlyList<OptimizationModuleStatus> InspectAll(HardwareSnapshot hw)
    {
        var backedUpIds = _backupManager.GetBackedUpModuleIds();
        var results = new List<OptimizationModuleStatus>(_modules.Count);
        bool crossAccount = IsCrossAccountElevated;

        foreach (var mod in _modules)
        {
            var st = mod.Inspect(hw);
            bool hasBackup = backedUpIds.Contains(st.Id)
                || (string.Equals(st.Id, ModUsbPowerGuard, StringComparison.OrdinalIgnoreCase)
                    && backedUpIds.Contains("usb_selective_suspend"));
            bool isDrifted = hasBackup && st.State == ModuleState.Improvable && st.Tier != ModuleTier.Maintenance;
            bool hkcuLocked = crossAccount && mod.WritesHkcu;

            if (hkcuLocked)
            {
                string lockWarning = string.IsNullOrWhiteSpace(st.ConflictWarning)
                    ? Strings.CrossAccountHkcuLockReason
                    : $"{Strings.CrossAccountHkcuLockReason} {st.ConflictWarning}";
                st = st with
                {
                    AutoRecommended = false,
                    ConflictWarning = lockWarning,
                    IsHkcuLocked = true
                };
            }

            results.Add(st with { HasBackup = hasBackup, IsDrifted = isDrifted });
        }

        return results;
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
            return new OperationResult(false, $"Bilinmeyen modül: {moduleId}");

        if (mod.WritesHkcu && IsCrossAccountElevated)
            return new OperationResult(false, Strings.CrossAccountHkcuBlockedMessage(mod.Title), RequiresElevation: false);

        bool isAdmin = IsAdministrator();
        if (mod.RequiresAdmin && !isAdmin)
            return new OperationResult(false, $"'{mod.Title}' için Yönetici yetkisi gerekir.", RequiresElevation: true);

        string? rpNote = mod.RequiresAdmin ? _backupManager.TryCreateDailyRestorePoint(isAdmin) : null;
        var proof = new List<string>();
        var res = mod.Apply(hw, _backupManager, isAdmin, bundleBackup: null, proofLines: proof);
        return res with
        {
            RestorePointNote = rpNote,
            ProofSummaryLines = proof.Count > 0 ? proof : res.ProofSummaryLines
        };
    }

    public OperationResult Revert(string moduleId, HardwareSnapshot hw)
    {
        if (!_moduleMap.TryGetValue(moduleId, out var mod))
            return new OperationResult(false, $"Bilinmeyen modül: {moduleId}");

        if (mod.WritesHkcu && IsCrossAccountElevated)
            return new OperationResult(false, Strings.CrossAccountHkcuBlockedMessage(mod.Title), RequiresElevation: false);

        return mod.Revert(hw, _backupManager, IsAdministrator());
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
            return new OperationResult(true, "Tüm donanıma uygun önerilen modüller zaten optimal durumda.");
        }

        bool isAdmin = IsAdministrator();
        bool anyRequiresAdmin = targets.Any(t => t.RequiresAdmin);
        if (anyRequiresAdmin && !isAdmin)
        {
            return new OperationResult(
                false,
                "Önerilen optimizasyon paketini uygulamak için Yönetici yetkisi gerekir.",
                RequiresElevation: true);
        }

        string? rpNote = anyRequiresAdmin ? _backupManager.TryCreateDailyRestorePoint(isAdmin) : null;
        var bundleBackup = new OptimizationBackup
        {
            ModuleId = "recommended_bundle",
            ModuleTitle = $"Önerilenler Paketi ({targets.Count} modül)",
            CreatedAt = DateTime.Now,
            RequiresAdmin = anyRequiresAdmin
        };

        var proof = new List<string>();
        int okCount = 0;
        var errors = new List<string>();

        foreach (var target in targets)
        {
            if (!_moduleMap.TryGetValue(target.Id, out var mod)) continue;
            var res = mod.Apply(hw, _backupManager, isAdmin, bundleBackup, proof);
            if (res.Success) okCount++;
            else errors.Add($"{target.Title}: {res.Message}");
        }

        string? savedPath = bundleBackup.TotalEntryCount > 0
            ? _backupManager.SaveBackup(bundleBackup)
            : null;

        string msg = errors.Count == 0
            ? $"{okCount} önerilen modül başarıyla uygulandı."
            : $"{okCount}/{targets.Count} modül uygulandı; bazı uyarılar: {string.Join(" | ", errors)}";

        return new OperationResult(
            Success: okCount > 0 && errors.Count == 0,
            Message: msg,
            BackupFilePath: savedPath,
            RestorePointNote: rpNote,
            ProofSummaryLines: proof);
    }

    public OperationResult RepairDriftedModules(HardwareSnapshot hw, IReadOnlyList<OptimizationModuleStatus> statuses)
    {
        var drifted = statuses.Where(m => m.IsDrifted && m.Tier != ModuleTier.Maintenance && !m.IsHkcuLocked).ToList();
        if (drifted.Count == 0)
        {
            if (IsCrossAccountElevated && statuses.Any(m => m.IsDrifted && m.IsHkcuLocked))
                return new OperationResult(false, Strings.CrossAccountBundleWarning, RequiresElevation: false);
            return new OperationResult(true, "Sürüklenen ayar bulunmadı.");
        }

        bool isAdmin = IsAdministrator();
        if (drifted.Any(d => d.RequiresAdmin) && !isAdmin)
        {
            return new OperationResult(
                false,
                "Sürüklenen ayarları onarmak için Yönetici yetkisi gerekir.",
                RequiresElevation: true);
        }

        var bundle = new OptimizationBackup
        {
            ModuleId = "drift_repair_bundle",
            ModuleTitle = $"Drift Onarımı ({drifted.Count} modül)",
            CreatedAt = DateTime.Now,
            RequiresAdmin = drifted.Any(d => d.RequiresAdmin)
        };

        var proof = new List<string>();
        int okCount = 0;
        foreach (var d in drifted)
        {
            if (!_moduleMap.TryGetValue(d.Id, out var mod)) continue;
            var res = mod.Apply(hw, _backupManager, isAdmin, bundle, proof);
            if (res.Success) okCount++;
        }

        string? savedPath = bundle.TotalEntryCount > 0 ? _backupManager.SaveBackup(bundle) : null;
        return new OperationResult(
            Success: okCount > 0,
            Message: $"{okCount}/{drifted.Count} sürüklenen modül tek tıkla yeniden hizalandı.",
            BackupFilePath: savedPath,
            ProofSummaryLines: proof);
    }

    public OperationResult ApplyProfile(TrueTickProfile profile, HardwareSnapshot hw)
    {
        if (!ProfileManager.TryValidate(profile, RegisteredModuleIds, out string err))
            return new OperationResult(false, $"Geçersiz profil: {err}");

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
                lockedTitles.Add(mod.Title);
                continue;
            }
            toApply.Add(mod);
        }

        if (toApply.Count == 0)
        {
            if (lockedTitles.Count > 0)
                return new OperationResult(false, Strings.CrossAccountBundleWarning, RequiresElevation: false);
            return new OperationResult(true, "Profildeki hiçbir modül bu donanım için uygulanabilir değil.");
        }

        bool isAdmin = IsAdministrator();
        bool anyAdmin = toApply.Any(m => m.RequiresAdmin);
        if (anyAdmin && !isAdmin)
        {
            return new OperationResult(
                false,
                "Bu profili uygulamak için Yönetici yetkisi gerekir.",
                RequiresElevation: true);
        }

        string? rpNote = anyAdmin ? _backupManager.TryCreateDailyRestorePoint(isAdmin) : null;
        var bundle = new OptimizationBackup
        {
            ModuleId = "profile_bundle",
            ModuleTitle = $"Profil: {profile.ProfileName} ({toApply.Count} modül)",
            CreatedAt = DateTime.Now,
            RequiresAdmin = anyAdmin
        };

        var proof = new List<string>();
        int okCount = 0;
        var errors = new List<string>();

        foreach (var mod in toApply)
        {
            var res = mod.Apply(hw, _backupManager, isAdmin, bundle, proof);
            if (res.Success) okCount++;
            else errors.Add($"{mod.Title}: {res.Message}");
        }

        string? savedPath = bundle.TotalEntryCount > 0 ? _backupManager.SaveBackup(bundle) : null;
        string msg = errors.Count == 0
            ? $"'{profile.ProfileName}' profili uygulandı ({okCount} modül)."
            : $"{okCount}/{toApply.Count} modül uygulandı; hatalar: {string.Join(" | ", errors)}";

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
        int? native = PowerNative.ReadAcValueIndex(schemeGuid, subGroupGuid, settingGuid);
        if (native.HasValue) return native;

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
        "intel", "nvidia", "radeon", "windows", "desktop", "laptop", "gaming", "power", "basic"
    };

    internal static string SanitizeReportPrivacy(
        string text,
        string? userProfileOverride = null,
        string? userNameOverride = null,
        string? machineNameOverride = null)
    {
        if (string.IsNullOrEmpty(text)) return text;

        string userProfile = userProfileOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string userName = userNameOverride ?? Environment.UserName;
        string machineName = machineNameOverride ?? Environment.MachineName;

        // 1. Always mask full %USERPROFILE% path first (highest priority, never corrupts words)
        if (!string.IsNullOrWhiteSpace(userProfile))
        {
            text = Regex.Replace(text, Regex.Escape(userProfile), "%USERPROFILE%", RegexOptions.IgnoreCase);
            string fwdProfile = userProfile.Replace('\\', '/');
            if (!string.Equals(fwdProfile, userProfile, StringComparison.Ordinal))
                text = Regex.Replace(text, Regex.Escape(fwdProfile), "%USERPROFILE%", RegexOptions.IgnoreCase);
        }

        // 2. Mask userName inside path boundaries (\Users\<name>, \<name>\) or explicit user labels ("Kullanıcı: <name>")
        if (!string.IsNullOrWhiteSpace(userName))
        {
            string escUser = Regex.Escape(userName);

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

            text = Regex.Replace(
                text,
                $@"(?<=\\){escUser}(?=\\)",
                "<USER>",
                RegexOptions.IgnoreCase);

            text = Regex.Replace(
                text,
                $@"(?<=(?:Kullanıcı|User)\s*:\s*){escUser}\b",
                "<USER>",
                RegexOptions.IgnoreCase);

            // Standalone word masking ONLY for non-short, non-common usernames (>= 5 chars)
            if (userName.Length >= 5 && !CommonTechnicalUserWords.Contains(userName))
            {
                text = Regex.Replace(text, $@"\b{escUser}\b", "<USER>", RegexOptions.IgnoreCase);
            }
        }

        // 3. Mask machineName when distinct and non-common
        if (!string.IsNullOrWhiteSpace(machineName)
            && machineName.Length >= 4
            && !CommonTechnicalUserWords.Contains(machineName))
        {
            text = Regex.Replace(text, $@"\b{Regex.Escape(machineName)}\b", "<PC>", RegexOptions.IgnoreCase);
        }

        return text;
    }

    public static string BuildDefaultReportFileName(HardwareSnapshot hw)
    {
        string rawTag = hw.IsLaptop ? "Laptop" : "Desktop";
        if (!string.IsNullOrWhiteSpace(hw.CpuName))
        {
            var m = Regex.Match(hw.CpuName, @"(Ryzen(?:\s+AI)?\s+\d+|Core(?:\s+Ultra)?\s+i?\d+)", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                string cpuTag = Regex.Replace(m.Value, @"[^a-zA-Z0-9]+", "");
                if (!string.IsNullOrWhiteSpace(cpuTag))
                    rawTag = $"{rawTag}_{cpuTag}";
            }
        }

        string safeTag = Regex.Replace(rawTag, @"[^a-zA-Z0-9_\-]", "");
        if (string.IsNullOrWhiteSpace(safeTag)) safeTag = "PC";
        return $"TrueTick_Teshis_{safeTag}_{DateTime.Now:yyyyMMdd_HHmm}.md";
    }

    public string BuildDiagnosticMarkdownReport(
        HardwareSnapshot hw,
        IReadOnlyList<OptimizationModuleStatus> modules)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {AppInfo.FullTitle} — Sistem Teşhis Raporu");
        sb.AppendLine($"- **Tarama Zamanı:** {hw.ScannedAt:dd.MM.yyyy HH:mm:ss} ({hw.ScanElapsedMs} ms)");
        string roleLabel = IsCrossAccountElevated
            ? "Yönetici (Farklı Hesap — HKCU Kilitli)"
            : (IsAdministrator() ? "Yönetici (Admin)" : "Standart Kullanıcı");
        sb.AppendLine($"- **Yetki Seviyesi:** {roleLabel}");
        sb.AppendLine($"- **Cihaz & Güç:** {hw.DeviceTypeLabel} • Plan: {hw.ActivePowerSchemeName} • Overlay(AC): {PowerNative.FormatOverlayFriendlyName(hw.ActiveOverlayAcPowerScheme)}");
        sb.AppendLine($"- **İşletim Sistemi:** {hw.OsInfo.WindowsVersionLabel} • Çalışma Süresi: {hw.OsInfo.UptimeFormatted}");
        var rebar = ProofSnapshotService.DetectPrimaryGpuReBar(hw);
        var timer = GameLabService.QueryTimerResolution();
        string timerSummary = timer.IsSupported
            ? $"{timer.CurrentMs:0.###} ms ({timer.MaxMs:0.###}–{timer.MinMs:0.###} ms)"
            : Strings.ProofUnavailable;
        sb.AppendLine($"- **Güvenlik & Depolama Bayrakları:** HVCI: {hw.HvciStatus} | BitLocker: {hw.BitLockerStatus} | TRIM: {(hw.IsTrimEnabled ? "Açık" : "Kapalı")} | Zorlanmış HPET: {(hw.IsHpetForced ? "Evet (Uyarı)" : "Hayır")} | ReBAR: {rebar.DisplayLabel} | Timer: {timerSummary}");

        string oemText = hw.OemSuites.Count > 0 ? string.Join(", ", hw.OemSuites) : "Yok";
        string audioText = hw.AudioSuites.Count > 0 ? string.Join(", ", hw.AudioSuites) : "Yok";
        sb.AppendLine($"- **Tespit Edilen OEM / Ses Paketleri:** OEM: {oemText} | Ses: {audioText}");
        sb.AppendLine();

        sb.AppendLine("## Donanım Kimliği");
        sb.AppendLine($"- **İşlemci:** {hw.CpuName} ({hw.PhysicalCores}C / {hw.LogicalProcessors}T, {hw.TopologyLabel})");
        sb.AppendLine($"- **Bellek (RAM):** {hw.Memory.CapacityDisplay} • Kullanım: {hw.Memory.UsedGb:0.#}/{hw.Memory.TotalGb:0.#} GB (%{hw.Memory.UsedPercent}) • {hw.Memory.SpeedAndSlotSummary}");
        sb.AppendLine($"- **Ekran Kartları ({hw.GpuTopologyBadge}):**");
        foreach (var g in hw.GpuDevices)
        {
            string vram = g.VramGb > 0 ? $" • {g.VramGb:0.#} GB VRAM" : "";
            string pcie = g.PcieCurrentLinkWidth > 0 && g.PcieMaxLinkWidth > 0
                ? $" • PCIe x{g.PcieCurrentLinkWidth}/x{g.PcieMaxLinkWidth}" : "";
            sb.AppendLine($"  - {g.Summary}{vram}{pcie}");
        }
        sb.AppendLine($"- **Depolama (C:):** {hw.StorageC.ModelName} ({hw.StorageC.InterfaceType}, SSD Doğrulandı: {(hw.StorageC.IsSsdConfirmed ? "Evet" : "Hayır")}) • {hw.StorageC.FreeGb:0.#}/{hw.StorageC.TotalGb:0.#} GB boş (%{hw.StorageC.UsedPercent} dolu)");
        sb.AppendLine($"- **Ağ:** {(hw.Network.IsConnected ? $"{hw.Network.ConnectionType} • {hw.Network.AdapterName} ({hw.Network.LinkSpeedLabel})" : "Bağlı değil")}");
        sb.AppendLine($"- **Ekranlar:** {(hw.Displays.Count > 0 ? string.Join(" | ", hw.Displays.Select(d => $"{d.FriendlyName} {d.ModeSummary} (Max {d.MaxSupportedHz} Hz)")) : "Okunamadı")}");
        sb.AppendLine($"- **Başlangıç Uygulamaları:** {hw.StartupAppCount} etkin");
        sb.AppendLine();

        int autoImp = modules.Count(m => m.Tier == ModuleTier.Recommended && m.AutoRecommended && m.State == ModuleState.Improvable);
        var findings = HardwareProbe.BuildSmartFindings(hw, autoImp);
        sb.AppendLine("## Akıllı Darboğaz Bulguları");
        if (findings.Count == 0)
        {
            sb.AppendLine("- Kritik darboğaz tespit edilmedi.");
        }
        else
        {
            foreach (var f in findings)
                sb.AppendLine($"- **[{f.Severity}] {f.Title}:** {f.Detail}");
        }
        sb.AppendLine();

        sb.AppendLine("## Optimizasyon Modülleri");
        foreach (var tier in new[] { ModuleTier.Recommended, ModuleTier.Optional, ModuleTier.Maintenance })
        {
            string tierTitle = tier switch
            {
                ModuleTier.Recommended => "Önerilen (Recommended)",
                ModuleTier.Optional => "İsteğe Bağlı / Uzman (Optional)",
                _ => "Bakım (Maintenance)"
            };
            sb.AppendLine($"### {tierTitle}");
            foreach (var m in modules.Where(x => x.Tier == tier))
            {
                string driftTag = m.IsDrifted ? " [DRIFT]" : "";
                string autoTag = tier == ModuleTier.Recommended && !m.AutoRecommended ? " [Manuel]" : "";
                sb.AppendLine($"- **{m.Title}** (`{m.Id}`): {m.StateLabel}{driftTag}{autoTag}");
                foreach (var r in m.DiffRows)
                    sb.AppendLine($"  - `{r.Label}`: `{r.CurrentValue}` -> `{r.TargetValue}`");
            }
            sb.AppendLine();
        }

        return SanitizeReportPrivacy(sb.ToString());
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
        "Giriş" => 0,
        "Görüntü" => 1,
        "Sistem" => 2,
        "Disk" => 3,
        "Ağ" => 4,
        "Ses" => 5,
        "Bakım" => 6,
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
            or ModGlobalTimerRes
            or ModNvidiaFvSvc
            or ModNetRscFlowControl
            or ModDwmMpoToggle
            or ModOsServicesFastStartup
            or ModBrokenTweakRepair => true,
        _ => false
    };

    public static string BuildRecommendedApplyToolTip(IReadOnlyList<OptimizationModuleStatus> mods)
    {
        var pending = mods
            .Where(m => m.Tier == ModuleTier.Recommended && m.AutoRecommended && m.State == ModuleState.Improvable)
            .Select(m => m.Title)
            .ToList();

        if (pending.Count == 0)
            return "Bu cihaz için paketteki tüm önerilen ayarlar zaten aktif.";

        return "Bu cihaz için pakete dahil edilen ayarlar:\n• " + string.Join("\n• ", pending);
    }
}
