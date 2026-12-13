namespace TrueTick.Services.Modules;

public sealed class GpuPresentationHygieneModule : IOptimizationModule
{
    public const string ModuleId = "gpu_presentation_hygiene";

    private const string GraphicsDriversKey = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
    private const string GameConfigStoreKey = @"System\GameConfigStore";
    private const string DisplayClassBaseKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    public string Id => ModuleId;
    public string Title => "Grafik Sunum & Sürücü Hijyeni";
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

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        var (autoRec, hagsWarn, _) = EvaluateHagsEligibility(hw);

        int? hags = ModuleHelpers.ReadRegDword("HKLM", GraphicsDriversKey, "HwSchMode");
        int? fseMode = ModuleHelpers.ReadRegDword("HKCU", GameConfigStoreKey, "GameDVR_FSEBehaviorMode");
        int? fseHonor = ModuleHelpers.ReadRegDword("HKCU", GameConfigStoreKey, "GameDVR_HonorUserFSEBehaviorMode");

        var amdUlpsGpus = GetAmdUlpsTargetGpus(hw);

        bool hagsOk = hags == 2;
        bool fsoOk = (fseMode ?? 0) == 0 && (fseHonor ?? 0) == 0;
        bool ulpsOk = true;

        var rows = new List<SettingDiffRow>
        {
            new("HwSchMode (HAGS)", hags switch { 2 => "Açık (2)", 1 => "Kapalı (1)", _ => "Varsayılan" }, "Açık (2)", $@"HKLM\{GraphicsDriversKey}"),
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

        return new OptimizationModuleStatus(
            Id: Id,
            Title: Title,
            Category: Category,
            ShortSummary: "Donanım grafik zamanlamasını ve akıcı oyun sunumunu düzenler.",
            EngineeringNote: "HwSchMode=2 (HAGS — DLSS/FSR Frame Generation için gereklidir, yeniden başlatma sonrası etkinleşir; iGPU veya <6 GB VRAM sistemlerde otomatik paketten çıkarılır, elle uygulanırsa bellek baskısı artabilir), global Fullscreen Optimizations=0 (DX12 flip-model korur) ve yalnızca gerçek AMD dGPU veya laptop AMD GPU'da EnableUlps=0 ayarlar. NVIDIA ShadowPlay / Instant Replay (DwmDvrEnabledV1) kayıt tercihine dokunmaz.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Iyilestirilebilir,
            RequiresAdmin: RequiresAdmin,
            DiffRows: rows,
            AffectedItems: Array.Empty<string>(),
            AutoRecommended: autoRec,
            ConflictWarning: hagsWarn,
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
        var amdUlpsGpus = GetAmdUlpsTargetGpus(hw);

        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = true
        };

        staged.RegistryEntries.Add(BackupManager.CaptureRegistryValue("HKLM", GraphicsDriversKey, "HwSchMode", false, Id));
        staged.RegistryEntries.Add(BackupManager.CaptureRegistryValue("HKCU", GameConfigStoreKey, "GameDVR_FSEBehaviorMode", false, Id));
        staged.RegistryEntries.Add(BackupManager.CaptureRegistryValue("HKCU", GameConfigStoreKey, "GameDVR_HonorUserFSEBehaviorMode", false, Id));
        foreach (var amd in amdUlpsGpus)
            staged.RegistryEntries.Add(BackupManager.CaptureRegistryValue("HKLM", $@"{DisplayClassBaseKey}\{amd.ClassSubKey}", "EnableUlps", false, Id));

        try
        {
            ModuleHelpers.WriteRegDword("HKLM", GraphicsDriversKey, "HwSchMode", 2);
            ModuleHelpers.WriteRegDword("HKCU", GameConfigStoreKey, "GameDVR_FSEBehaviorMode", 0);
            ModuleHelpers.WriteRegDword("HKCU", GameConfigStoreKey, "GameDVR_HonorUserFSEBehaviorMode", 0);

            foreach (var amd in amdUlpsGpus)
                ModuleHelpers.WriteRegDword("HKLM", $@"{DisplayClassBaseKey}\{amd.ClassSubKey}", "EnableUlps", 0);

            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add(ModuleHelpers.T(
                $"GPU Sunum: HwSchMode {beforeHags?.ToString() ?? "Varsayılan"} -> 2, FSO=Etkin",
                $"GPU Presentation: HwSchMode {beforeHags?.ToString() ?? "Default"} -> 2, FSO=Enabled")
                + (amdUlpsGpus.Count > 0 ? ", AMD EnableUlps=0" : ""));
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    "GPU sunum ve sürücü hijyeni uygulandı (HAGS değişikliği yeniden başlatma sonrası etkinleşir).",
                    "GPU presentation and driver hygiene applied (HAGS takes effect after restart)."),
                BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException)
        {
            return new OperationResult(false, Strings.BackupAccessDeniedAdmin, RequiresElevation: true);
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"GPU sunum ayarı uygulanamadı: {ex.Message}", $"Could not apply GPU presentation setting: {ex.Message}"));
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
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}
