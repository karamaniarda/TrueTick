namespace TrueTick.Services.Modules;

public sealed class WinGamePrioNetModule : IOptimizationModule
{
    public const string ModuleId = "win_game_prio_net";

    private const string PriorityControlKey = @"SYSTEM\CurrentControlSet\Control\PriorityControl";
    private const string SystemProfileKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
    private const string GamesTaskKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games";

    public string Id => ModuleId;
    public string Title => "Oyun Zamanlayıcı Önceliği";
    public string Category => "Sistem";
    public ModuleTier Tier => ModuleTier.Recommended;
    public bool RequiresAdmin => true;
    public string IconGlyph => "\uE945";

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        int? w32 = ModuleHelpers.ReadRegDword("HKLM", PriorityControlKey, "Win32PrioritySeparation");
        int? resp = ModuleHelpers.ReadRegDword("HKLM", SystemProfileKey, "SystemResponsiveness");
        int? net = ModuleHelpers.ReadRegDword("HKLM", SystemProfileKey, "NetworkThrottlingIndex");

        int? gpuPrio = ModuleHelpers.ReadRegDword("HKLM", GamesTaskKey, "GPU Priority");
        int? prio = ModuleHelpers.ReadRegDword("HKLM", GamesTaskKey, "Priority");
        string? schedCat = ModuleHelpers.ReadRegString("HKLM", GamesTaskKey, "Scheduling Category");
        string? sfioPrio = ModuleHelpers.ReadRegString("HKLM", GamesTaskKey, "SFIO Priority");
        string? latSens = ModuleHelpers.ReadRegString("HKLM", GamesTaskKey, "Latency Sensitive");

        bool optimal = w32 == 38
            && resp == 10
            && net == 10
            && gpuPrio == 8
            && prio == 6
            && string.Equals(schedCat, "High", StringComparison.OrdinalIgnoreCase)
            && string.Equals(sfioPrio, "High", StringComparison.OrdinalIgnoreCase)
            && string.Equals(latSens, "True", StringComparison.OrdinalIgnoreCase);

        var rows = new List<SettingDiffRow>
        {
            new("Win32PrioritySeparation", w32?.ToString() ?? "Varsayılan (2)", "38 (0x26)", $@"HKLM\{PriorityControlKey}"),
            new("SystemResponsiveness", resp?.ToString() ?? "Varsayılan (20)", "10 (%10)", $@"HKLM\{SystemProfileKey}"),
            new("NetworkThrottlingIndex", net?.ToString() ?? "Varsayılan (10)", "10 (Dengeli)", $@"HKLM\{SystemProfileKey}"),
            new("Tasks\\Games\\GPU Priority", gpuPrio?.ToString() ?? "Varsayılan (8)", "8", $@"HKLM\{GamesTaskKey}"),
            new("Tasks\\Games\\Priority", prio?.ToString() ?? "Varsayılan (2)", "6", $@"HKLM\{GamesTaskKey}"),
            new("Tasks\\Games\\Scheduling Category", schedCat ?? "Medium", "High", $@"HKLM\{GamesTaskKey}"),
            new("Tasks\\Games\\SFIO Priority", sfioPrio ?? "Normal", "High", $@"HKLM\{GamesTaskKey}"),
            new("Tasks\\Games\\Latency Sensitive", latSens ?? "(Yok)", "True", $@"HKLM\{GamesTaskKey}")
        };

        return new OptimizationModuleStatus(
            Id: Id,
            Title: Title,
            Category: Category,
            ShortSummary: "Ön plandaki oyunlara işlemci ve grafik önceliği verir.",
            EngineeringNote: "Win32PrioritySeparation=38 kısa ve değişken ön plan kuantumu verir; SystemResponsiveness=10 arka plan ayrımını %20'den %10'a çeker; NetworkThrottlingIndex=10 Windows varsayılanını korur (agresif 0xFFFFFFFF uygulanmaz); Tasks\\Games altında GPU Priority=8, Priority=6, Scheduling/SFIO=High ve Latency Sensitive=True ayarlanır. Doğrudan FPS artışı vaat etmeyen, düşük riskli bir Windows zamanlayıcı tercihidir.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Iyilestirilebilir,
            RequiresAdmin: RequiresAdmin,
            DiffRows: rows,
            AffectedItems: Array.Empty<string>(),
            AutoRecommended: true,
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

        int? beforeW32 = ModuleHelpers.ReadRegDword("HKLM", PriorityControlKey, "Win32PrioritySeparation");
        int? beforeResp = ModuleHelpers.ReadRegDword("HKLM", SystemProfileKey, "SystemResponsiveness");

        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = true,
            RegistryEntries = new List<RegistryBackupEntry>
            {
                BackupManager.CaptureRegistryValue("HKLM", PriorityControlKey, "Win32PrioritySeparation", false, Id),
                BackupManager.CaptureRegistryValue("HKLM", SystemProfileKey, "SystemResponsiveness", false, Id),
                BackupManager.CaptureRegistryValue("HKLM", SystemProfileKey, "NetworkThrottlingIndex", false, Id),
                BackupManager.CaptureRegistryValue("HKLM", GamesTaskKey, "GPU Priority", false, Id),
                BackupManager.CaptureRegistryValue("HKLM", GamesTaskKey, "Priority", false, Id),
                BackupManager.CaptureRegistryValue("HKLM", GamesTaskKey, "Scheduling Category", false, Id),
                BackupManager.CaptureRegistryValue("HKLM", GamesTaskKey, "SFIO Priority", false, Id),
                BackupManager.CaptureRegistryValue("HKLM", GamesTaskKey, "Latency Sensitive", false, Id)
            }
        };

        try
        {
            ModuleHelpers.WriteRegDword("HKLM", PriorityControlKey, "Win32PrioritySeparation", 38);
            ModuleHelpers.WriteRegDword("HKLM", SystemProfileKey, "SystemResponsiveness", 10);
            ModuleHelpers.WriteRegDword("HKLM", SystemProfileKey, "NetworkThrottlingIndex", 10);
            ModuleHelpers.WriteRegDword("HKLM", GamesTaskKey, "GPU Priority", 8);
            ModuleHelpers.WriteRegDword("HKLM", GamesTaskKey, "Priority", 6);
            ModuleHelpers.WriteRegString("HKLM", GamesTaskKey, "Scheduling Category", "High");
            ModuleHelpers.WriteRegString("HKLM", GamesTaskKey, "SFIO Priority", "High");
            ModuleHelpers.WriteRegString("HKLM", GamesTaskKey, "Latency Sensitive", "True");

            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add($"Win32PrioritySeparation: {beforeW32?.ToString() ?? "2"} -> 38 | SystemResponsiveness: {beforeResp?.ToString() ?? "20"} -> 10 | MMCSS Games: High/True");
            return new OperationResult(
                true,
                ModuleHelpers.T("Oyun önceliği ve tam MMCSS ayarları uygulandı.", "Game scheduler priority and MMCSS settings applied."),
                BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException)
        {
            return new OperationResult(false, Strings.BackupAccessDeniedAdmin, RequiresElevation: true);
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Uygulama hatası: {ex.Message}", $"Apply error: {ex.Message}"));
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        try
        {
            // Clean Windows 11 defaults
            ModuleHelpers.WriteRegDword("HKLM", PriorityControlKey, "Win32PrioritySeparation", 2);
            ModuleHelpers.WriteRegDword("HKLM", SystemProfileKey, "SystemResponsiveness", 20);
            ModuleHelpers.WriteRegDword("HKLM", SystemProfileKey, "NetworkThrottlingIndex", 10);
            ModuleHelpers.WriteRegDword("HKLM", GamesTaskKey, "GPU Priority", 8);
            ModuleHelpers.WriteRegDword("HKLM", GamesTaskKey, "Priority", 2);
            ModuleHelpers.WriteRegString("HKLM", GamesTaskKey, "Scheduling Category", "Medium");
            ModuleHelpers.WriteRegString("HKLM", GamesTaskKey, "SFIO Priority", "Normal");
            ModuleHelpers.DeleteRegValue("HKLM", GamesTaskKey, "Latency Sensitive");
            string winLabel = hw.OsInfo.IsWindows11 ? "Windows 11" : "Windows 10";
            return new OperationResult(
                true,
                ModuleHelpers.T($"Oyun önceliği ve MMCSS ayarları temiz {winLabel} varsayılanlarına döndürüldü.", $"Game priority and MMCSS settings restored to clean {winLabel} defaults."));
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}
