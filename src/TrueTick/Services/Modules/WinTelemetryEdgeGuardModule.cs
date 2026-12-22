namespace TrueTick.Services.Modules;

public sealed class WinTelemetryEdgeGuardModule : IOptimizationModule
{
    public const string ModuleId = "win_telemetry_edge_guard";

    private const string DataCollectionKey = @"SOFTWARE\Policies\Microsoft\Windows\DataCollection";
    private const string DeliveryOptKey = @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization";
    private const string EdgePolicyKey = @"SOFTWARE\Policies\Microsoft\Edge";

    public string Id => ModuleId;
    public string Title => "Telemetri ve Arka Plan Ön Yükleme";
    public string Category => "Sistem";
    public ModuleTier Tier => ModuleTier.Optional;
    public bool RequiresAdmin => true;
    public string IconGlyph => "\uE72E";

    internal static int GetSkuSafeTelemetryLevel(string? editionId)
    {
        if (string.IsNullOrWhiteSpace(editionId)) return 1;
        if (editionId.Contains("Enterprise", StringComparison.OrdinalIgnoreCase)
            || editionId.Contains("Education", StringComparison.OrdinalIgnoreCase))
            return 0;
        return 1; // Windows Home / Pro minimum supported level is 1 (Basic/Required)
    }

    internal static (bool ShouldWriteTelemetry, int EffectiveTarget, string TargetLabel) EvaluateTelemetryTarget(int? currentTelemetry, int skuTarget)
    {
        if (currentTelemetry.HasValue && currentTelemetry.Value <= skuTarget)
            return (false, currentTelemetry.Value, $"{currentTelemetry.Value} (Korunur)");
        return (true, skuTarget, skuTarget.ToString());
    }

    private static string ReadWindowsEditionId()
        => ModuleHelpers.ReadRegString("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID") ?? "Professional";

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        string edition = ReadWindowsEditionId();
        int targetTelemetry = GetSkuSafeTelemetryLevel(edition);

        int? telemetry = ModuleHelpers.ReadRegDword("HKLM", DataCollectionKey, "AllowTelemetry");
        int? doMode = ModuleHelpers.ReadRegDword("HKLM", DeliveryOptKey, "DODownloadMode");
        int? edgeStartup = ModuleHelpers.ReadRegDword("HKLM", EdgePolicyKey, "StartupBoostEnabled");
        int? edgeBg = ModuleHelpers.ReadRegDword("HKLM", EdgePolicyKey, "BackgroundModeEnabled");

        var (_, _, telemetryTargetLabel) = EvaluateTelemetryTarget(telemetry, targetTelemetry);

        bool optimal = telemetry.HasValue && telemetry.Value <= targetTelemetry
            && doMode == 0
            && edgeStartup == 0
            && edgeBg == 0;

        var rows = new List<SettingDiffRow>
        {
            new($"AllowTelemetry ({edition})", telemetry?.ToString() ?? "Varsayılan (3)", telemetryTargetLabel, $@"HKLM\{DataCollectionKey}"),
            new("DODownloadMode (P2P Update)", doMode?.ToString() ?? "Varsayılan (1)", "0 (Yalnız HTTP)", $@"HKLM\{DeliveryOptKey}"),
            new("Edge StartupBoostEnabled", edgeStartup?.ToString() ?? "Varsayılan (1)", "0 (Kapalı)", $@"HKLM\{EdgePolicyKey}"),
            new("Edge BackgroundModeEnabled", edgeBg?.ToString() ?? "Varsayılan (1)", "0 (Kapalı)", $@"HKLM\{EdgePolicyKey}")
        };

        return new OptimizationModuleStatus(
            Id: Id,
            Title: Title,
            Category: Category,
            ShortSummary: "Arka plan veri paylaşımını ve tarayıcı ön yükleme yükünü azaltır.",
            EngineeringNote: "Arka planda ağ ve bellek tüketen Windows tanılama verisi paylaşımını, P2P güncelleme dağıtımını ve tarayıcı başlangıç ön yüklemesini sınırlar. Resmi HKLM politikalarıyla AllowTelemetry (mevcut 0 korunur), DODownloadMode=0 ve Edge StartupBoost/BackgroundMode=0 ayarlar; Windows Update'i bozmaz.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
            RequiresAdmin: true,
            DiffRows: rows,
            AffectedItems: Array.Empty<string>(),
            AutoRecommended: false,
            Tier: Tier,
            TradeoffNote: "Microsoft Edge hızlı başlangıç ön yüklemesi kapanır. Resmi HKLM grup politikası kullanıldığı için Windows Ayarları veya Edge içinde 'kuruluşunuz tarafından yönetiliyor' bandı görülebilir; geri alınca kaybolur.",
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

        int targetTelemetry = GetSkuSafeTelemetryLevel(ReadWindowsEditionId());
        int? currentTelemetry = ModuleHelpers.ReadRegDword("HKLM", DataCollectionKey, "AllowTelemetry");
        var (shouldWriteTelemetry, effectiveTelemetry, _) = EvaluateTelemetryTarget(currentTelemetry, targetTelemetry);

        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = true
        };

        try
        {
            void WriteAndStageDword(string subKey, string name, int value)
            {
                var cap = BackupManager.CaptureRegistryValue("HKLM", subKey, name, false, Id);
                ModuleHelpers.WriteRegDword("HKLM", subKey, name, value);
                staged.RegistryEntries.Add(cap);
            }

            if (shouldWriteTelemetry)
                WriteAndStageDword(DataCollectionKey, "AllowTelemetry", effectiveTelemetry);
            WriteAndStageDword(DeliveryOptKey, "DODownloadMode", 0);
            WriteAndStageDword(EdgePolicyKey, "StartupBoostEnabled", 0);
            WriteAndStageDword(EdgePolicyKey, "BackgroundModeEnabled", 0);

            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            string telemetryProof = shouldWriteTelemetry
                ? $"AllowTelemetry={effectiveTelemetry}"
                : ModuleHelpers.T($"AllowTelemetry={effectiveTelemetry} (korundu)", $"AllowTelemetry={effectiveTelemetry} (preserved)");
            proofLines?.Add(ModuleHelpers.T(
                $"Telemetri & Edge: {telemetryProof}, DODownloadMode=0, Edge StartupBoost/Bg=0",
                $"Telemetry & Edge: {telemetryProof}, DODownloadMode=0, Edge StartupBoost/Bg=0"));
            return new OperationResult(
                true,
                ModuleHelpers.T("Windows telemetri, P2P teslimat ve Edge arka plan ön yükleme politikaları uygulandı.", "Windows telemetry, P2P delivery, and Edge background preload policies applied."),
                BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "WinTelemetryEdgeGuardModule.Apply") with { BackupFilePath = partialSaved };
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
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        try
        {
            ModuleHelpers.DeleteRegValue("HKLM", DataCollectionKey, "AllowTelemetry");
            ModuleHelpers.DeleteRegValue("HKLM", DeliveryOptKey, "DODownloadMode");
            ModuleHelpers.DeleteRegValue("HKLM", EdgePolicyKey, "StartupBoostEnabled");
            ModuleHelpers.DeleteRegValue("HKLM", EdgePolicyKey, "BackgroundModeEnabled");
            string winLabel = hw.OsInfo.IsWindows11 ? "Windows 11" : "Windows 10";
            return new OperationResult(
                true,
                ModuleHelpers.T($"Telemetri, P2P ve Edge politika kayıtları temizlendi ({winLabel} varsayılanı).", $"Telemetry, P2P, and Edge policy entries removed ({winLabel} default)."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "WinTelemetryEdgeGuardModule.Revert");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}
