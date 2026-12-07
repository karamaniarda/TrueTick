namespace TrueTick.Services.Modules;

public sealed class GpuPresentationHygieneModule : IOptimizationModule
{
    public const string ModuleId = "gpu_presentation_hygiene";

    private const string GraphicsDriversKey = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
    private const string GameConfigStoreKey = @"System\GameConfigStore";
    private const string NvShadowPlayKey = @"Software\NVIDIA Corporation\Global\ShadowPlay\NVSPCAPS";
    private const string DisplayClassBaseKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    public string Id => ModuleId;
    public string Title => "Grafik Sunum & Sürücü Hijyeni";
    public string Category => "Grafik & Sunum";
    public ModuleTier Tier => ModuleTier.Recommended;
    public bool RequiresAdmin => true;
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

    private static bool HasNvidiaGpu(HardwareSnapshot hw) =>
        hw.GpuDevices.Any(g => g.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)
            || g.Name.Contains("GeForce", StringComparison.OrdinalIgnoreCase));

    private static List<GpuDeviceInfo> GetAmdIntegratedGpusWithUlps(HardwareSnapshot hw)
    {
        var result = new List<GpuDeviceInfo>();
        foreach (var g in hw.GpuDevices)
        {
            if (HardwareProbe.IsIntegratedGpuName(g.Name)
                && (g.Name.Contains("AMD", StringComparison.OrdinalIgnoreCase) || g.Name.Contains("Radeon", StringComparison.OrdinalIgnoreCase))
                && !string.IsNullOrWhiteSpace(g.ClassSubKey))
            {
                string sub = $@"{DisplayClassBaseKey}\{g.ClassSubKey}";
                if (ModuleHelpers.ValueExists("HKLM", sub, "EnableUlps"))
                    result.Add(g);
            }
        }
        return result;
    }

    private static int? ReadNvDwmDvrValue()
    {
        byte[]? bin = ModuleHelpers.ReadRegBinary("HKCU", NvShadowPlayKey, "DwmDvrEnabledV1");
        if (bin is not null && bin.Length >= 1)
            return bin[0];
        return ModuleHelpers.ReadRegDword("HKCU", NvShadowPlayKey, "DwmDvrEnabledV1");
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        var (autoRec, hagsWarn, _) = EvaluateHagsEligibility(hw);

        int? hags = ModuleHelpers.ReadRegDword("HKLM", GraphicsDriversKey, "HwSchMode");
        int? fseMode = ModuleHelpers.ReadRegDword("HKCU", GameConfigStoreKey, "GameDVR_FSEBehaviorMode");
        int? fseHonor = ModuleHelpers.ReadRegDword("HKCU", GameConfigStoreKey, "GameDVR_HonorUserFSEBehaviorMode");

        bool hasNvidia = HasNvidiaGpu(hw) && ModuleHelpers.ValueExists("HKCU", NvShadowPlayKey, "DwmDvrEnabledV1");
        int? nvDwmDvr = hasNvidia ? ReadNvDwmDvrValue() : null;

        var amdUlpsGpus = GetAmdIntegratedGpusWithUlps(hw);

        bool hagsOk = hags == 2;
        bool fsoOk = (fseMode ?? 0) == 0 && (fseHonor ?? 0) == 0;
        bool nvOk = !hasNvidia || nvDwmDvr == 0;
        bool ulpsOk = true;

        var rows = new List<SettingDiffRow>
        {
            new("HwSchMode (HAGS)", hags switch { 2 => "Açık (2)", 1 => "Kapalı (1)", _ => "Varsayılan" }, "Açık (2)", $@"HKLM\{GraphicsDriversKey}"),
            new("DisableFullscreenOptimizations (Global)", fsoOk ? "0 (FSO Etkin)" : $"FSEMode={fseMode ?? 0}", "0 (FSO Etkin)", $@"HKCU\{GameConfigStoreKey}")
        };

        if (hasNvidia)
        {
            rows.Add(new SettingDiffRow(
                "NVIDIA DwmDvrEnabledV1",
                nvDwmDvr == 0 ? "0 (Kapalı)" : $"{nvDwmDvr ?? 1} (Açık)",
                "0 (Kapalı)",
                $@"HKCU\{NvShadowPlayKey}"));
        }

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

        bool optimal = hagsOk && fsoOk && nvOk && ulpsOk;

        return new OptimizationModuleStatus(
            Id: Id,
            Title: Title,
            Category: Category,
            ShortSummary: "Donanım GPU zamanlamayı ve temiz oyun sunum akışını düzenler.",
            EngineeringNote: "HwSchMode=2 (HAGS, yeniden başlatma sonrası etkinleşir), global Fullscreen Optimizations=0 (DX12 flip-model korur), NVIDIA varsa Instant Replay'e dokunmadan DwmDvrEnabledV1=0 ve AMD iGPU varsa EnableUlps=0 ayarlar.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? "Optimal" : "İyileştirilebilir",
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
        if (ModuleHelpers.RequireAdmin(isAdmin, Title) is { } adminErr) return adminErr;

        int? beforeHags = ModuleHelpers.ReadRegDword("HKLM", GraphicsDriversKey, "HwSchMode");
        bool hasNvidia = HasNvidiaGpu(hw) && ModuleHelpers.ValueExists("HKCU", NvShadowPlayKey, "DwmDvrEnabledV1");
        var amdUlpsGpus = GetAmdIntegratedGpusWithUlps(hw);

        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = true
        };

        staged.RegistryEntries.Add(BackupManager.CaptureRegistryValue("HKLM", GraphicsDriversKey, "HwSchMode", false, Id));
        staged.RegistryEntries.Add(BackupManager.CaptureRegistryValue("HKCU", GameConfigStoreKey, "GameDVR_FSEBehaviorMode", false, Id));
        staged.RegistryEntries.Add(BackupManager.CaptureRegistryValue("HKCU", GameConfigStoreKey, "GameDVR_HonorUserFSEBehaviorMode", false, Id));
        if (hasNvidia)
            staged.RegistryEntries.Add(BackupManager.CaptureRegistryValue("HKCU", NvShadowPlayKey, "DwmDvrEnabledV1", false, Id));
        foreach (var amd in amdUlpsGpus)
            staged.RegistryEntries.Add(BackupManager.CaptureRegistryValue("HKLM", $@"{DisplayClassBaseKey}\{amd.ClassSubKey}", "EnableUlps", false, Id));

        try
        {
            ModuleHelpers.WriteRegDword("HKLM", GraphicsDriversKey, "HwSchMode", 2);
            ModuleHelpers.WriteRegDword("HKCU", GameConfigStoreKey, "GameDVR_FSEBehaviorMode", 0);
            ModuleHelpers.WriteRegDword("HKCU", GameConfigStoreKey, "GameDVR_HonorUserFSEBehaviorMode", 0);

            if (hasNvidia)
            {
                byte[]? existingBin = ModuleHelpers.ReadRegBinary("HKCU", NvShadowPlayKey, "DwmDvrEnabledV1");
                if (existingBin is not null)
                    ModuleHelpers.WriteRegBinary("HKCU", NvShadowPlayKey, "DwmDvrEnabledV1", new byte[Math.Max(4, existingBin.Length)]);
                else
                    ModuleHelpers.WriteRegDword("HKCU", NvShadowPlayKey, "DwmDvrEnabledV1", 0);
            }

            foreach (var amd in amdUlpsGpus)
                ModuleHelpers.WriteRegDword("HKLM", $@"{DisplayClassBaseKey}\{amd.ClassSubKey}", "EnableUlps", 0);

            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add($"GPU Sunum: HwSchMode {beforeHags?.ToString() ?? "Varsayılan"} -> 2, FSO=Etkin"
                + (hasNvidia ? ", DwmDvrEnabledV1=0" : "")
                + (amdUlpsGpus.Count > 0 ? ", AMD EnableUlps=0" : ""));
            return new OperationResult(true, "GPU sunum ve sürücü hijyeni uygulandı (HAGS değişikliği yeniden başlatma sonrası etkinleşir).", BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException)
        {
            return new OperationResult(false, "Erişim engellendi. Yönetici olarak yeniden başlatın.", RequiresElevation: true);
        }
        catch (Exception ex)
        {
            return new OperationResult(false, $"GPU sunum ayarı uygulanamadı: {ex.Message}");
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        if (ModuleHelpers.RequireAdmin(isAdmin, Title) is { } adminErr) return adminErr;

        try
        {
            ModuleHelpers.WriteRegDword("HKLM", GraphicsDriversKey, "HwSchMode", 2);
            ModuleHelpers.WriteRegDword("HKCU", GameConfigStoreKey, "GameDVR_FSEBehaviorMode", 0);
            ModuleHelpers.WriteRegDword("HKCU", GameConfigStoreKey, "GameDVR_HonorUserFSEBehaviorMode", 0);
            foreach (var amd in GetAmdIntegratedGpusWithUlps(hw))
                ModuleHelpers.WriteRegDword("HKLM", $@"{DisplayClassBaseKey}\{amd.ClassSubKey}", "EnableUlps", 1);
            return new OperationResult(true, "GPU sunum ayarları Windows 11 varsayılanlarına döndürüldü.");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, $"Geri alma hatası: {ex.Message}");
        }
    }
}
