namespace TrueTick.Services.Modules;

public sealed class GpuPresentationHygieneModule : IOptimizationModule
{
    public const string ModuleId = "gpu_presentation_hygiene";

    private const string GraphicsDriversKey = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
    private const string GameConfigStoreKey = @"System\GameConfigStore";
    private const string DisplayClassBaseKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    public string Id => ModuleId;
    public string Title => "GPU Planlama ve Tam Ekran";
    public string Category => "Görüntü";
    public ModuleTier Tier => ModuleTier.Recommended;
    public bool RequiresAdmin => true;
    public bool WritesHkcu => true;
    public string IconGlyph => "\uE7F8";

    /// <summary>
    /// Pure VRAM & GPU topology guard for HAGS AutoRecommended eligibility.
    /// AutoRecommended is TRUE only when a discrete GPU with >= 6 GB VRAM is present.
    /// Single iGPU or <= 4 GB (i.e., < 6 GB) VRAM cards return AutoRecommended = false with an explicit warning.
    /// </summary>
    internal static (bool AutoRecommended, string? Warning, double MaxDiscreteVramGb) EvaluateHagsEligibility(HardwareSnapshot hw)
    {
        var discreteGpus = hw.GpuDevices
            .Where(g => HardwareProbe.IsDiscreteGpuName(g.Name))
            .ToList();

        if (discreteGpus.Count == 0)
        {
            return (false,
                "Uyarı: Sistemde yalnızca dahili GPU (iGPU) tespit edildi. HAGS paylaşımlı sistem belleğinde ek baskı yaratabileceği için otomatik öneriden çıkarıldı.",
                0);
        }

        double maxVramGb = discreteGpus.Max(g => g.VramGb);
        if (maxVramGb < 5.5) // >= 6 GB required (<= 4 GB or unknown excluded from auto-recommend)
        {
            string vramText = maxVramGb > 0 ? $"{maxVramGb:0.#} GB" : "doğrulanamadı";
            return (false,
                $"Uyarı: Harici GPU VRAM kapasitesi ({vramText}) 6 GB eşiğinin altında. Düşük VRAM'li kartlarda HAGS takılma yapabileceği için otomatik öneriden çıkarıldı.",
                maxVramGb);
        }

        return (true, null, maxVramGb);
    }

    internal static bool IsAmdGpuName(string? name) =>
        !string.IsNullOrWhiteSpace(name)
        && (name.Contains("AMD", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Radeon", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Restricts AMD EnableUlps to true AMD discrete GPUs or laptop setups.
    /// Never touches idle CPU AMD iGPUs on desktop PCs where an NVIDIA/Intel discrete GPU is primary.
    /// </summary>
    internal static bool ShouldApplyAmdUlps(HardwareSnapshot hw, GpuDeviceInfo gpu)
    {
        if (!IsAmdGpuName(gpu.Name))
            return false;

        if (HardwareProbe.IsDiscreteGpuName(gpu.Name))
            return true;

        if (hw.IsLaptop && HardwareProbe.IsIntegratedGpuName(gpu.Name))
            return true;

        return false;
    }

    private static List<GpuDeviceInfo> GetAmdUlpsTargetGpus(HardwareSnapshot hw)
    {
        var result = new List<GpuDeviceInfo>();
        foreach (var g in hw.GpuDevices)
        {
            if (ShouldApplyAmdUlps(hw, g) && !string.IsNullOrWhiteSpace(g.ClassSubKey))
            {
                string sub = $@"{DisplayClassBaseKey}\{g.ClassSubKey}";
                if (ModuleHelpers.ValueExists("HKLM", sub, "EnableUlps"))
                    result.Add(g);
            }
        }
        return result;
    }

    internal sealed record HagsEvaluation(
        bool HagsOptimal,
        bool ShouldWriteHags,
        bool AutoRecommended,
        string? Warning,
        string CurrentDisplay,
        string TargetDisplay
    );

    /// <summary>
    /// Pure decision logic combining VRAM/GPU topology, registry HwSchMode, and WDDM 2.7 runtime caps.
    /// - Clean Win11 RTX (HwSchMode==null && HwSchEnabled==1) => HagsOptimal=true (no false positive).
    /// - Driver reports !HwSchSupported => HagsOptimal=true, ShouldWriteHags=false (no false positive).
    /// - Explicit user HwSchMode==1 => AutoRecommended=false with preference-respect warning.
    /// </summary>
    internal static HagsEvaluation EvaluateHagsState(
        HardwareSnapshot hw,
        int? regHwSchMode,
        HagsRuntimeStatus? runtimeHags)
    {
        var (hwAutoRec, hwWarn, _) = EvaluateHagsEligibility(hw);
        HagsRuntimeStatus rt = runtimeHags ?? new HagsRuntimeStatus(false, false, false, false);

        if (!hwAutoRec)
        {
            string curText = regHwSchMode switch
            {
                2 => "Açık (2)",
                1 => "Kapalı (1)",
                _ => rt.Queried ? (rt.HwSchEnabled ? "Açık (WDDM 2.7 Varsayılan)" : "Kapalı (Varsayılan)") : "Varsayılan"
            };
            return new HagsEvaluation(
                HagsOptimal: true,
                ShouldWriteHags: false,
                AutoRecommended: false,
                Warning: hwWarn,
                CurrentDisplay: curText,
                TargetDisplay: "Gerekmez (iGPU / < 6 GB)");
        }

        if (rt.Queried && !rt.HwSchSupported)
        {
            return new HagsEvaluation(
                HagsOptimal: true,
                ShouldWriteHags: false,
                AutoRecommended: hwAutoRec,
                Warning: hwWarn,
                CurrentDisplay: "Desteklenmiyor (WDDM)",
                TargetDisplay: "Gerekmez");
        }

        if (regHwSchMode == 2)
        {
            return new HagsEvaluation(
                HagsOptimal: true,
                ShouldWriteHags: false,
                AutoRecommended: hwAutoRec,
                Warning: hwWarn,
                CurrentDisplay: "Açık (2)",
                TargetDisplay: "Açık (2)");
        }

        if (regHwSchMode is null && rt.Queried && rt.HwSchEnabled)
        {
            return new HagsEvaluation(
                HagsOptimal: true,
                ShouldWriteHags: false,
                AutoRecommended: hwAutoRec,
                Warning: hwWarn,
                CurrentDisplay: "Açık (WDDM 2.7 Varsayılan)",
                TargetDisplay: "Açık (2)");
        }

        if (regHwSchMode == 1)
        {
            const string userPrefWarn = "Uyarı: HAGS (HwSchMode=1) kullanıcı tarafından açıkça kapatılmış; mevcut tercihinize saygı göstermek için otomatik paketten çıkarıldı (elle etkinleştirebilirsiniz).";
            string combinedWarn = string.IsNullOrWhiteSpace(hwWarn) ? userPrefWarn : $"{hwWarn} {userPrefWarn}";
            return new HagsEvaluation(
                HagsOptimal: false,
                ShouldWriteHags: true,
                AutoRecommended: false,
                Warning: combinedWarn,
                CurrentDisplay: "Kapalı (1)",
                TargetDisplay: "Açık (2)");
        }

        return new HagsEvaluation(
            HagsOptimal: false,
            ShouldWriteHags: true,
            AutoRecommended: hwAutoRec,
            Warning: hwWarn,
            CurrentDisplay: rt.Queried ? "Kapalı (Varsayılan)" : "Varsayılan",
            TargetDisplay: "Açık (2)");
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        int? hags = ModuleHelpers.ReadRegDword("HKLM", GraphicsDriversKey, "HwSchMode");
        int? fseMode = ModuleHelpers.ReadRegDword("HKCU", GameConfigStoreKey, "GameDVR_FSEBehaviorMode");
        int? fseHonor = ModuleHelpers.ReadRegDword("HKCU", GameConfigStoreKey, "GameDVR_HonorUserFSEBehaviorMode");
        var runtimeHags = hw.HagsRuntime ?? HardwareProbe.QueryWddm27HagsStatus();

        var (hwEligible, _, _) = EvaluateHagsEligibility(hw);
        var hagsEval = EvaluateHagsState(hw, hags, runtimeHags);
        var amdUlpsGpus = GetAmdUlpsTargetGpus(hw);

        bool hagsOk = hagsEval.HagsOptimal;
        bool fsoOk = (fseMode ?? 0) == 0 && (fseHonor ?? 0) == 0;
        bool ulpsOk = true;

        var rows = new List<SettingDiffRow>
        {
            new("HwSchMode (HAGS)", hagsEval.CurrentDisplay, hagsEval.TargetDisplay, $@"HKLM\{GraphicsDriversKey}"),
            new("DisableFullscreenOptimizations (Global)", fsoOk ? "0 (FSO Etkin)" : $"FSEMode={fseMode ?? 0}", "0 (FSO Etkin)", $@"HKCU\{GameConfigStoreKey}")
        };

        foreach (var amd in amdUlpsGpus)
        {
            string sub = $@"{DisplayClassBaseKey}\{amd.ClassSubKey}";
            int? ulps = ModuleHelpers.ReadRegDword("HKLM", sub, "EnableUlps");
            if (ulps != 0) ulpsOk = false;
            rows.Add(new SettingDiffRow(
                $"AMD EnableUlps ({amd.ClassSubKey})",
                ulps?.ToString() ?? "1",
                "0 (Kapalı)",
                $@"HKLM\{sub}"));
        }

        bool optimal = hagsOk && fsoOk && ulpsOk;

        if (!hwEligible && fsoOk && ulpsOk)
        {
            return new OptimizationModuleStatus(
                Id: Id,
                Title: Title,
                Category: Category,
                ShortSummary: "6 GB ve üzeri harici ekran kartı bulunmadığından donanım grafik planlaması uygulanmaz.",
                EngineeringNote: "Donanım hızlandırmalı GPU planlaması (HAGS) yalnızca 6 GB ve üzeri harici ekran kartlarında önerilir; dahili veya düşük VRAM'li kartlarda sistem belleğinde ek baskı yaratabileceği için değiştirilmez. Tam ekran iyileştirmeleri ve AMD güç tasarrufu ayarları bu sistemde zaten uygun durumdadır.",
                State: ModuleState.NotApplicable,
                StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: RequiresAdmin,
                DiffRows: rows,
                AffectedItems: Array.Empty<string>(),
                AutoRecommended: false,
                ConflictWarning: null,
                Tier: Tier,
                IconGlyph: IconGlyph);
        }

        bool effectiveAutoRec = hwEligible ? hagsEval.AutoRecommended : (!fsoOk || !ulpsOk);
        string? effectiveWarning = hwEligible ? hagsEval.Warning : null;

        return new OptimizationModuleStatus(
            Id: Id,
            Title: Title,
            Category: Category,
            ShortSummary: "Donanım grafik planlamasını ve tam ekran oyun sunumunu düzenler.",
            EngineeringNote: "6 GB ve üzeri harici ekran kartlarında donanım hızlandırmalı GPU planlamasını (HwSchMode=2) ve modern DX12 pencereli/tam ekran geçişlerini (Fullscreen Optimizations) etkin tutar; NVIDIA DLSS Frame Generation için ön koşuldur ve yeniden başlatma sonrası etkinleşir. Dahili GPU, 6 GB altı VRAM veya kullanıcı tarafından açıkça kapatılmış (HwSchMode=1) sistemlerde HAGS'e dokunmaz; yalnızca gerçek AMD ekran kartlarında EnableUlps=0 uygular ve NVIDIA kayıt tercihlerini korur.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
            RequiresAdmin: RequiresAdmin,
            DiffRows: rows,
            AffectedItems: Array.Empty<string>(),
            AutoRecommended: effectiveAutoRec,
            ConflictWarning: effectiveWarning,
            Tier: Tier,
            IconGlyph: IconGlyph);
    }

    public OperationResult Apply(
        HardwareSnapshot hw,
        BackupManager backupManager,
        bool isAdmin,
        OptimizationBackup? bundleBackup = null,
        List<string>? proofLines = null)
    {
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        int? beforeHags = ModuleHelpers.ReadRegDword("HKLM", GraphicsDriversKey, "HwSchMode");
        var runtimeHags = hw.HagsRuntime ?? HardwareProbe.QueryWddm27HagsStatus();
        var hagsEval = EvaluateHagsState(hw, beforeHags, runtimeHags);
        var amdUlpsGpus = GetAmdUlpsTargetGpus(hw);

        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = true
        };

        try
        {
            if (hagsEval.ShouldWriteHags)
            {
                var hagsCap = BackupManager.CaptureRegistryValue("HKLM", GraphicsDriversKey, "HwSchMode", false, Id);
                ModuleHelpers.WriteRegDword("HKLM", GraphicsDriversKey, "HwSchMode", 2);
                staged.RegistryEntries.Add(hagsCap);
            }

            var fseCap = BackupManager.CaptureRegistryValue("HKCU", GameConfigStoreKey, "GameDVR_FSEBehaviorMode", false, Id);
            ModuleHelpers.WriteRegDword("HKCU", GameConfigStoreKey, "GameDVR_FSEBehaviorMode", 0);
            staged.RegistryEntries.Add(fseCap);

            var honorCap = BackupManager.CaptureRegistryValue("HKCU", GameConfigStoreKey, "GameDVR_HonorUserFSEBehaviorMode", false, Id);
            ModuleHelpers.WriteRegDword("HKCU", GameConfigStoreKey, "GameDVR_HonorUserFSEBehaviorMode", 0);
            staged.RegistryEntries.Add(honorCap);

            foreach (var amd in amdUlpsGpus)
            {
                string amdSub = $@"{DisplayClassBaseKey}\{amd.ClassSubKey}";
                var ulpsCap = BackupManager.CaptureRegistryValue("HKLM", amdSub, "EnableUlps", false, Id);
                ModuleHelpers.WriteRegDword("HKLM", amdSub, "EnableUlps", 0);
                staged.RegistryEntries.Add(ulpsCap);
            }

            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            string hagsProofTr = hagsEval.ShouldWriteHags
                ? $"HwSchMode {beforeHags?.ToString() ?? "Varsayılan"} -> 2, "
                : $"HwSchMode={hagsEval.CurrentDisplay} (korundu), ";
            string hagsProofEn = hagsEval.ShouldWriteHags
                ? $"HwSchMode {beforeHags?.ToString() ?? "Default"} -> 2, "
                : $"HwSchMode={hagsEval.CurrentDisplay} (preserved), ";
            proofLines?.Add(ModuleHelpers.T(
                $"GPU Sunum: {hagsProofTr}FSO=Etkin",
                $"GPU Presentation: {hagsProofEn}FSO=Enabled")
                + (amdUlpsGpus.Count > 0 ? ", AMD EnableUlps=0" : ""));
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    "GPU planlama ve tam ekran ayarları uygulandı (HAGS değişikliği yeniden başlatma sonrası etkinleşir).",
                    "GPU scheduling and fullscreen settings applied (HAGS takes effect after restart)."),
                BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "GpuPresentationHygieneModule.Apply") with { BackupFilePath = partialSaved };
        }
        catch (Exception ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return new OperationResult(
                false,
                ModuleHelpers.T($"GPU sunum ayarı uygulanamadı: {ex.Message}", $"Could not apply GPU presentation setting: {ex.Message}"),
                BackupFilePath: partialSaved);
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        try
        {
            ModuleHelpers.WriteRegDword("HKLM", GraphicsDriversKey, "HwSchMode", 2);
            ModuleHelpers.WriteRegDword("HKCU", GameConfigStoreKey, "GameDVR_FSEBehaviorMode", 0);
            ModuleHelpers.WriteRegDword("HKCU", GameConfigStoreKey, "GameDVR_HonorUserFSEBehaviorMode", 0);
            foreach (var amd in GetAmdUlpsTargetGpus(hw))
                ModuleHelpers.WriteRegDword("HKLM", $@"{DisplayClassBaseKey}\{amd.ClassSubKey}", "EnableUlps", 1);
            string winLabel = hw.OsInfo.IsWindows11 ? "Windows 11" : "Windows 10";
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    $"GPU sunum ayarları {winLabel} varsayılanlarına döndürüldü.",
                    $"GPU presentation settings restored to {winLabel} defaults."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "GpuPresentationHygieneModule.Revert");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}
