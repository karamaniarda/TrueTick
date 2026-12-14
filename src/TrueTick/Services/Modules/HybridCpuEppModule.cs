namespace TrueTick.Services.Modules;

public sealed class HybridCpuEppModule : IOptimizationModule
{
    public const string ModuleId = "hybrid_cpu_epp";

    public string Id => ModuleId;
    public string Title => "Hibrit İşlemci Dengesi";
    public string Category => "Sistem";
    public ModuleTier Tier => ModuleTier.Recommended;
    public bool RequiresAdmin => true;
    public string IconGlyph => "\uE950";

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        string? scheme = ModuleHelpers.ResolveActivePowerScheme(hw);
        int? epp0 = hw.IsHetero ? ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubProcessor, PowerNative.PerfEpp) : null;
        int? epp1 = hw.IsHetero ? ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubProcessor, PowerNative.PerfEpp1) : null;
        int? latEpp1 = hw.IsHetero ? ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubProcessor, PowerNative.LatencyHintEpp1) : null;
        int? latPerf1 = hw.IsHetero ? ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubProcessor, PowerNative.LatencyHintPerf1) : null;
        string overlayAc = string.IsNullOrWhiteSpace(hw.ActiveOverlayAcPowerScheme)
            ? (PowerNative.ReadActiveOverlayAcPowerScheme() ?? string.Empty)
            : hw.ActiveOverlayAcPowerScheme;

        return EvaluateStatus(hw, epp0, epp1, latEpp1, latPerf1, overlayAc);
    }

    internal static OptimizationModuleStatus EvaluateStatus(
        HardwareSnapshot hw,
        int? epp0,
        int? epp1,
        int? latEpp1 = 0,
        int? latPerf1 = 100,
        string? overlayAc = null)
    {
        if (!hw.IsHetero)
        {
            return new OptimizationModuleStatus(
                Id: ModuleId,
                Title: "Hibrit İşlemci Dengesi",
                Category: "Sistem",
                ShortSummary: "Standart işlemcide hibrit çekirdek ayrımı gerekmez.",
                EngineeringNote: "Bu modül yalnızca heterojen (P-Core / E-Core) işlemcilerde etkindir.",
                State: ModuleState.NotApplicable,
                StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: true,
                DiffRows: Array.Empty<SettingDiffRow>(),
                AffectedItems: Array.Empty<string>(),
                AutoRecommended: false,
                Tier: ModuleTier.Recommended,
                IconGlyph: "\uE950");
        }

        if (!epp0.HasValue || !epp1.HasValue)
        {
            return new OptimizationModuleStatus(
                Id: ModuleId,
                Title: "Hibrit İşlemci Dengesi",
                Category: "Sistem",
                ShortSummary: "Aktif güç planı hibrit çekirdek ayarlarını desteklemiyor.",
                EngineeringNote: "Hem Class 0 (PERFEPP) hem Class 1 (PERFEPP1) doğrulanamadığı için bu sistemde otomatik uygulanmaz.",
                State: ModuleState.NotApplicable,
                StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: true,
                DiffRows: new[]
                {
                    new SettingDiffRow("PERFEPP (Class 0)", epp0.HasValue ? $"%{epp0}" : "Okunamadı", "%60", "powrprof SUB_PROCESSOR\\36687f9e-...63"),
                    new SettingDiffRow("PERFEPP1 (Class 1)", epp1.HasValue ? $"%{epp1}" : "Okunamadı", "%20", "powrprof SUB_PROCESSOR\\36687f9e-...64")
                },
                AffectedItems: Array.Empty<string>(),
                AutoRecommended: false,
                Tier: ModuleTier.Recommended,
                IconGlyph: "\uE950");
        }

        bool isThreeTier = hw.EfficiencyClassCount >= 3;
        bool overlayLocked = PowerNative.IsEfficiencyOverlayLocked(overlayAc);
        bool bestPerfOverlay = PowerNative.IsBestPerformanceOverlay(overlayAc);

        bool eppOk = epp0.Value >= 50 && epp1.Value <= 25;
        bool latEpp1Ok = !latEpp1.HasValue || latEpp1.Value == 0;
        bool latPerf1Ok = !latPerf1.HasValue || latPerf1.Value == 100;
        bool optimal = eppOk && latEpp1Ok && latPerf1Ok && !overlayLocked;

        var rows = new List<SettingDiffRow>
        {
            new("PERFEPP (E-Core / Class 0 AC)", $"%{epp0}", "%60", "powrprof SUB_PROCESSOR\\PERFEPP"),
            new("PERFEPP1 (P-Core / Class 1 AC)", $"%{epp1}", "%20", "powrprof SUB_PROCESSOR\\PERFEPP1")
        };

        if (latEpp1.HasValue)
            rows.Add(new SettingDiffRow("LATENCYHINTEPP1 (P-Core AC)", $"%{latEpp1}", "%0", "powrprof SUB_PROCESSOR\\LATENCYHINTEPP1"));
        if (latPerf1.HasValue)
            rows.Add(new SettingDiffRow("LATENCYHINTPERF1 (P-Core AC)", $"%{latPerf1}", "%100", "powrprof SUB_PROCESSOR\\LATENCYHINTPERF1"));
        if (overlayLocked || !string.IsNullOrWhiteSpace(overlayAc))
            rows.Add(new SettingDiffRow(
                "ActiveOverlayAcPowerScheme",
                PowerNative.FormatOverlayFriendlyName(overlayAc),
                overlayLocked ? "Dengeli (00000000)" : PowerNative.FormatOverlayFriendlyName(overlayAc),
                $@"HKLM\{PowerNative.PowerSchemesSubKey}"));

        string winLabel = hw.OsInfo.IsWindows11 ? "Windows 11" : "Windows 10";
        string? warning = null;
        if (isThreeTier)
            warning = $"Uyarı: {hw.EfficiencyClassCount} katmanlı hibrit mimari tespit edildi (ör. Intel Core Ultra LP-E/E/P); otomatik öneriden çıkarıldı, manuel uygulanabilir.";
        else if (overlayLocked)
            warning = $"{winLabel} prizde 'En İyi Güç Verimliliği' katmanında kilitli; uygulama sırasında Dengeli (00000000) katmanı ile hizalanır.";
        else if (bestPerfOverlay)
            warning = $"Not: {winLabel} prizde 'En İyi Performans' (ded574b5) güç katmanı aktif; Windows katman EPP profili güç planı değerlerini önceliklendirebilir.";
        else if (hw.OemSuites.Count > 0)
            warning = $"Not: {string.Join(", ", hw.OemSuites)} profil değişimleri Windows güç planı değerlerini sıfırlayabilir.";

        return new OptimizationModuleStatus(
            Id: ModuleId,
            Title: "Hibrit İşlemci Dengesi",
            Category: "Sistem",
            ShortSummary: "Performans çekirdeklerini hızlandırır, boşta sessizliği korur.",
            EngineeringNote: "Yalnızca aktif planda PERFEPP=%60, PERFEPP1=%20, Class 1 P-Core LATENCYHINTEPP1=%0 ve LATENCYHINTPERF1=%100 ayarlar; Class 0 E-Core gecikme ipuçlarına ve çekirdek park etmeye dokunmaz.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Iyilestirilebilir,
            RequiresAdmin: true,
            DiffRows: rows,
            AffectedItems: Array.Empty<string>(),
            AutoRecommended: !isThreeTier,
            ConflictWarning: warning,
            Tier: ModuleTier.Recommended,
            IconGlyph: "\uE950");
    }

    public OperationResult Apply(
        HardwareSnapshot hw,
        BackupManager backupManager,
        bool isAdmin,
        OptimizationBackup? bundleBackup = null,
        List<string>? proofLines = null)
    {
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;
        if (!hw.IsHetero)
            return new OperationResult(false, ModuleHelpers.T("Bu modül yalnızca hibrit (P-Core/E-Core) işlemcilerde uygulanabilir.", "This module only applies to hybrid (P-Core/E-Core) processors."));

        string? scheme = ModuleHelpers.ResolveActivePowerScheme(hw);
        if (string.IsNullOrWhiteSpace(scheme))
            return new OperationResult(false, ModuleHelpers.T("Aktif güç planı GUID'i okunamadı.", "Could not read active power scheme GUID."));

        int? epp0 = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubProcessor, PowerNative.PerfEpp);
        int? epp1 = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubProcessor, PowerNative.PerfEpp1);
        if (!epp0.HasValue || !epp1.HasValue)
            return new OperationResult(false, ModuleHelpers.T("PERFEPP / PERFEPP1 parametreleri bu sistemde okunamadı.", "PERFEPP / PERFEPP1 parameters could not be read on this system."));

        int? latEpp1 = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubProcessor, PowerNative.LatencyHintEpp1);
        int? latPerf1 = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubProcessor, PowerNative.LatencyHintPerf1);
        string? curOverlay = PowerNative.ReadActiveOverlayAcPowerScheme();
        string? overlayTarget = PowerNative.GetOverlayAlignmentTarget(curOverlay);

        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = true
        };

        int written = 0;

        staged.PowerCfgEntries.Add(new PowerCfgBackupEntry
        {
            SchemeGuid = scheme, SubGroupGuid = PowerNative.SubProcessor.ToString("D"),
            SettingGuid = PowerNative.PerfEpp.ToString("D"), Label = "PERFEPP (E-Core AC)",
            AcValueIndex = epp0.Value, SourceModuleId = Id
        });
        if (ModuleHelpers.WritePowerAc(scheme, PowerNative.SubProcessor, PowerNative.PerfEpp, 60)) written++;

        staged.PowerCfgEntries.Add(new PowerCfgBackupEntry
        {
            SchemeGuid = scheme, SubGroupGuid = PowerNative.SubProcessor.ToString("D"),
            SettingGuid = PowerNative.PerfEpp1.ToString("D"), Label = "PERFEPP1 (P-Core AC)",
            AcValueIndex = epp1.Value, SourceModuleId = Id
        });
        if (ModuleHelpers.WritePowerAc(scheme, PowerNative.SubProcessor, PowerNative.PerfEpp1, 20)) written++;

        if (latEpp1.HasValue)
        {
            staged.PowerCfgEntries.Add(new PowerCfgBackupEntry
            {
                SchemeGuid = scheme, SubGroupGuid = PowerNative.SubProcessor.ToString("D"),
                SettingGuid = PowerNative.LatencyHintEpp1.ToString("D"), Label = "LATENCYHINTEPP1 (P-Core AC)",
                AcValueIndex = latEpp1.Value, SourceModuleId = Id
            });
            if (ModuleHelpers.WritePowerAc(scheme, PowerNative.SubProcessor, PowerNative.LatencyHintEpp1, 0)) written++;
        }

        if (latPerf1.HasValue)
        {
            staged.PowerCfgEntries.Add(new PowerCfgBackupEntry
            {
                SchemeGuid = scheme, SubGroupGuid = PowerNative.SubProcessor.ToString("D"),
                SettingGuid = PowerNative.LatencyHintPerf1.ToString("D"), Label = "LATENCYHINTPERF1 (P-Core AC)",
                AcValueIndex = latPerf1.Value, SourceModuleId = Id
            });
            if (ModuleHelpers.WritePowerAc(scheme, PowerNative.SubProcessor, PowerNative.LatencyHintPerf1, 100)) written++;
        }

        if (overlayTarget is not null)
        {
            staged.RegistryEntries.Add(BackupManager.CaptureRegistryValue(
                "HKLM", PowerNative.PowerSchemesSubKey, PowerNative.ActiveOverlayAcValueName, false, Id));
            ModuleHelpers.WriteRegString("HKLM", PowerNative.PowerSchemesSubKey, PowerNative.ActiveOverlayAcValueName, overlayTarget);
            written++;
        }

        if (written == 0)
            return new OperationResult(false, ModuleHelpers.T("Hibrit CPU EPP parametreleri yazılamadı.", "Could not write Hybrid CPU EPP parameters."));

        ModuleHelpers.ReactivatePowerScheme(scheme);
        ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
        proofLines?.Add(ModuleHelpers.T(
            $"Hibrit CPU EPP: E={epp0}%->60%, P={epp1}%->20%, Class1 LatencyHint=0%/100%",
            $"Hybrid CPU EPP: E={epp0}%->60%, P={epp1}%->20%, Class1 LatencyHint=0%/100%")
            + (overlayTarget is not null ? ", Overlay->Balanced" : ""));
        return new OperationResult(
            true,
            ModuleHelpers.T("Hibrit CPU EPP ve P-Core gecikme ipuçları uygulandı.", "Hybrid CPU EPP and P-Core latency hints applied."),
            BackupFilePath: savedPath);
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        string? scheme = ModuleHelpers.ResolveActivePowerScheme(hw);
        if (string.IsNullOrWhiteSpace(scheme))
            return new OperationResult(false, ModuleHelpers.T("Aktif güç planı GUID'i okunamadı.", "Could not read active power scheme GUID."));

        ModuleHelpers.WritePowerAc(scheme, PowerNative.SubProcessor, PowerNative.PerfEpp, 50);
        ModuleHelpers.WritePowerAc(scheme, PowerNative.SubProcessor, PowerNative.PerfEpp1, 50);
        ModuleHelpers.WritePowerAc(scheme, PowerNative.SubProcessor, PowerNative.LatencyHintEpp1, 50);
        ModuleHelpers.WritePowerAc(scheme, PowerNative.SubProcessor, PowerNative.LatencyHintPerf1, 0);
        ModuleHelpers.ReactivatePowerScheme(scheme);

        string winLabel = hw.OsInfo.IsWindows11 ? "Windows 11" : "Windows 10";
        return new OperationResult(
            true,
            ModuleHelpers.T(
                $"Hibrit CPU EPP ve P-Core gecikme ipuçları {winLabel} varsayılanlarına döndürüldü.",
                $"Hybrid CPU EPP and P-Core latency hints restored to {winLabel} defaults."));
    }
}
