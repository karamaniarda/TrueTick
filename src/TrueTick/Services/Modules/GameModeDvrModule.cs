namespace TrueTick.Services.Modules;

public sealed class GameModeDvrModule : IOptimizationModule
{
    public const string ModuleId = "game_mode_dvr";

    private const string GameBarKey = @"Software\Microsoft\GameBar";
    private const string GameDvrKey = @"Software\Microsoft\Windows\CurrentVersion\GameDVR";
    private const string GameConfigStoreKey = @"System\GameConfigStore";

    public string Id => ModuleId;
    public string Title => "Oyun Modu ve Arka Plan Kaydı";
    public string Category => "Sistem";
    public ModuleTier Tier => ModuleTier.Recommended;
    public bool RequiresAdmin => false;
    public bool WritesHkcu => true;
    public string IconGlyph => "\uE7FC";

    internal static bool IsDualCcdRyzenX3D(string? cpuName)
        => HardwareProbe.IsDualCcdRyzenX3D(cpuName);

    internal static OptimizationModuleStatus EvaluateStatus(
        HardwareSnapshot hw,
        int? gameMode,
        int? appCapture,
        int? dvrEnabled)
    {
        bool isDualCcdX3d = IsDualCcdRyzenX3D(hw.CpuName);
        bool optimal = (gameMode ?? 1) == 1 && appCapture == 0 && dvrEnabled == 0;

        var rows = new List<SettingDiffRow>
        {
            new("AutoGameModeEnabled", (gameMode ?? 1) == 1 ? "Açık (1)" : "Kapalı (0)", "Açık (1)", $@"HKCU\{GameBarKey}"),
            new("AppCaptureEnabled", appCapture.HasValue ? (appCapture == 0 ? "Kapalı (0)" : "Açık (1)") : "Varsayılan", "Kapalı (0)", $@"HKCU\{GameDvrKey}"),
            new("GameDVR_Enabled", dvrEnabled.HasValue ? (dvrEnabled == 0 ? "Kapalı (0)" : "Açık (1)") : "Varsayılan (1)", "Kapalı (0)", $@"HKCU\{GameConfigStoreKey}")
        };

        string? warning = isDualCcdX3d
            ? "Bilgi: Dual-CCD Ryzen X3D işlemci (7900X3D/7950X3D/9900X3D/9950X3D) tespit edildi. 3D V-Cache çekirdek parkı Game Bar / Game Mode entegrasyonuna bağlı olduğundan otomatik paketten çıkarıldı."
            : null;

        return new OptimizationModuleStatus(
            Id: ModuleId,
            Title: "Oyun Modu ve Arka Plan Kaydı",
            Category: "Sistem",
            ShortSummary: "Windows Oyun Modunu korur, arka planda gizli kaydı kapatır.",
            EngineeringNote: "Windows Oyun Modunu açık tutarken ekran kartı ve bellek yükü yaratan gizli arka plan video kaydını kapatır. Yalnızca HKCU kullanıcı anahtarlarını düzenler (Policies\\AllowGameDVR yazmaz; Xbox Game Bar parti/ses veya X3D çekirdek parkı yapısını bozmaz).",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
            RequiresAdmin: false,
            DiffRows: rows,
            AffectedItems: Array.Empty<string>(),
            AutoRecommended: !isDualCcdX3d,
            ConflictWarning: warning,
            Tier: ModuleTier.Recommended,
            IconGlyph: "\uE7FC");
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        int? gm = ModuleHelpers.ReadRegDword("HKCU", GameBarKey, "AutoGameModeEnabled");
        int? cap = ModuleHelpers.ReadRegDword("HKCU", GameDvrKey, "AppCaptureEnabled");
        int? dvr = ModuleHelpers.ReadRegDword("HKCU", GameConfigStoreKey, "GameDVR_Enabled");
        return EvaluateStatus(hw, gm, cap, dvr);
    }

    public OperationResult Apply(
        HardwareSnapshot hw,
        BackupManager backupManager,
        bool isAdmin,
        OptimizationBackup? bundleBackup = null,
        List<string>? proofLines = null)
    {
        int? beforeDvr = ModuleHelpers.ReadRegDword("HKCU", GameConfigStoreKey, "GameDVR_Enabled");

        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = false
        };

        try
        {
            void WriteAndStage(string subKey, string name, int val)
            {
                var cap = BackupManager.CaptureRegistryValue("HKCU", subKey, name, false, Id);
                ModuleHelpers.WriteRegDword("HKCU", subKey, name, val);
                staged.RegistryEntries.Add(cap);
            }

            // Strictly HKCU user layer ONLY — NEVER write Policies\AllowGameDVR
            WriteAndStage(GameBarKey, "AutoGameModeEnabled", 1);
            WriteAndStage(GameDvrKey, "AppCaptureEnabled", 0);
            WriteAndStage(GameConfigStoreKey, "GameDVR_Enabled", 0);

            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add(ModuleHelpers.T(
                $"Oyun Modu / GameDVR: AutoGameMode=1, AppCapture=0, GameDVR_Enabled {beforeDvr?.ToString() ?? "1"} -> 0",
                $"Game Mode / GameDVR: AutoGameMode=1, AppCapture=0, GameDVR_Enabled {beforeDvr?.ToString() ?? "1"} -> 0"));
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    "Oyun Modu etkinleştirildi, GameDVR arka plan kaydı kapatıldı.",
                    "Game Mode enabled and GameDVR background capture disabled."),
                BackupFilePath: savedPath);
        }
        catch (Exception ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return new OperationResult(
                false,
                ModuleHelpers.T($"Uygulama hatası: {ex.Message}", $"Apply error: {ex.Message}"),
                BackupFilePath: partialSaved);
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;

        try
        {
            // Clean Windows 11 defaults: AutoGameModeEnabled=1, delete AppCaptureEnabled, GameDVR_Enabled=1
            ModuleHelpers.WriteRegDword("HKCU", GameBarKey, "AutoGameModeEnabled", 1);
            ModuleHelpers.DeleteRegValue("HKCU", GameDvrKey, "AppCaptureEnabled");
            ModuleHelpers.WriteRegDword("HKCU", GameConfigStoreKey, "GameDVR_Enabled", 1);
            string winLabel = hw.OsInfo.IsWindows11 ? "Windows 11" : "Windows 10";
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    $"Oyun Modu ve GameDVR temiz {winLabel} varsayılanlarına döndürüldü.",
                    $"Game Mode and GameDVR restored to clean {winLabel} defaults."));
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}
