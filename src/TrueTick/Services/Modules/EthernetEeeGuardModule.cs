namespace TrueTick.Services.Modules;

public sealed class EthernetEeeGuardModule : IOptimizationModule
{
    public const string ModuleId = "ethernet_eee_guard";
    private const string NetClassBaseKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";

    // Strictly power-saving parameters ONLY (Realtek + Intel I219-V/I225-V/I226-V) — NEVER *FlowControl or *InterruptModeration!
    internal static readonly string[] EeeParams =
    {
        "*EEE",
        "AdvancedEEE",
        "PowerSavingMode",
        "EnableGreenEthernet",
        "GigaLite",
        "EEELinkAdvertisement",
        "ULPMode",
        "ReduceSpeedOnPowerDown"
    };

    public string Id => ModuleId;
    public string Title => "Ethernet Güç Koruması";
    public string Category => "Ağ";
    public ModuleTier Tier => ModuleTier.Recommended;
    public bool RequiresAdmin => true;
    public string IconGlyph => "\uE839";

    internal static List<string> MatchSupportedEeeParams(IEnumerable<string> availableValueNames)
    {
        var available = new HashSet<string>(
            availableValueNames.Where(n => !string.IsNullOrWhiteSpace(n)),
            StringComparer.OrdinalIgnoreCase);

        var matched = new List<string>();
        foreach (string p in EeeParams)
        {
            if (available.Contains(p))
                matched.Add(p);
        }
        return matched;
    }

    private static List<string> FindPresentEeeParams(string subKey)
    {
        var found = new List<string>();
        foreach (string p in EeeParams)
        {
            if (ModuleHelpers.ValueExists("HKLM", subKey, p))
                found.Add(p);
        }
        return found;
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        if (!hw.Network.IsConnected
            || !string.Equals(hw.Network.ConnectionType, "Ethernet", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(hw.Network.ClassSubKey))
        {
            return new OptimizationModuleStatus(
                Id: Id,
                Title: Title,
                Category: Category,
                ShortSummary: "Yalnızca aktif kablolu Ethernet bağlantısında uygulanır.",
                EngineeringNote: "Yalnızca aktif fiziksel Ethernet bağdaştırıcısında halihazırda mevcut Realtek/Intel EEE parametrelerini (*EEE, AdvancedEEE, PowerSavingMode, EnableGreenEthernet, GigaLite, EEELinkAdvertisement, ULPMode, ReduceSpeedOnPowerDown) kapatır (*FlowControl ve *InterruptModeration değiştirilmez).",
                State: ModuleState.NotApplicable,
                StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: true,
                DiffRows: Array.Empty<SettingDiffRow>(),
                AffectedItems: Array.Empty<string>(),
                AutoRecommended: false,
                Tier: Tier,
                IconGlyph: IconGlyph);
        }

        string subKey = $@"{NetClassBaseKey}\{hw.Network.ClassSubKey}";
        var present = FindPresentEeeParams(subKey);
        if (present.Count == 0)
        {
            return new OptimizationModuleStatus(
                Id: Id,
                Title: Title,
                Category: Category,
                ShortSummary: "Kablolu ağ sürücüsü bu güç tasarrufu ayarını sunmuyor.",
                EngineeringNote: "Sürücü üzerinde uyumlu EEE parametresi tespit edilmedi.",
                State: ModuleState.NotApplicable,
                StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: true,
                DiffRows: Array.Empty<SettingDiffRow>(),
                AffectedItems: Array.Empty<string>(),
                AutoRecommended: false,
                Tier: Tier,
                IconGlyph: IconGlyph);
        }

        bool optimal = true;
        var rows = new List<SettingDiffRow>();
        foreach (string p in present)
        {
            string cur = ModuleHelpers.ReadRegString("HKLM", subKey, p) ?? "1";
            if (cur != "0") optimal = false;
            rows.Add(new SettingDiffRow(p, cur == "0" ? "Kapalı (0)" : $"Açık ({cur})", "Kapalı (0)", $@"HKLM\{subKey}"));
        }

        return new OptimizationModuleStatus(
            Id: Id,
            Title: Title,
            Category: Category,
            ShortSummary: "Kablolu ağda güç tasarrufu kaynaklı ping dalgalanmasını keser.",
            EngineeringNote: "Kablolu Ethernet bağdaştırıcısının düşük trafikte uyku durumuna geçip oyun sırasında ani ping sıçraması yaratmasını engeller. Yalnızca sürücüde halihazırda bulunan Realtek/Intel EEE, Green Ethernet ve ULP güç tasarrufu değerlerini 0 yapar; *FlowControl ve *InterruptModeration ayarlarına dokunmaz.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
            RequiresAdmin: true,
            DiffRows: rows,
            AffectedItems: new[] { $"{hw.Network.AdapterName} ({hw.Network.LinkSpeedLabel})" },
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
        if (!hw.Network.IsConnected || !string.Equals(hw.Network.ConnectionType, "Ethernet", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(hw.Network.ClassSubKey))
            return new OperationResult(false, ModuleHelpers.T("Aktif fiziksel Ethernet bağdaştırıcısı bulunamadı.", "No active physical Ethernet adapter found."));

        string subKey = $@"{NetClassBaseKey}\{hw.Network.ClassSubKey}";
        var present = FindPresentEeeParams(subKey);
        if (present.Count == 0)
            return new OperationResult(false, ModuleHelpers.T("Ethernet bağdaştırıcısında ayarlanabilir EEE parametresi yok.", "No configurable EEE parameters found on Ethernet adapter."));

        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = true
        };

        try
        {
            foreach (string p in present)
            {
                var captured = BackupManager.CaptureRegistryValue("HKLM", subKey, p, false, Id);
                ModuleHelpers.WriteRegString("HKLM", subKey, p, "0");
                staged.RegistryEntries.Add(captured);
            }

            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add($"Ethernet EEE ({hw.Network.ClassSubKey}): {string.Join(", ", present)} -> 0");
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    $"Ethernet EEE güç tasarrufu kapatıldı ({present.Count} parametre).",
                    $"Ethernet EEE power saving disabled ({present.Count} parameter(s))."),
                BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "EthernetEeeGuardModule.Apply") with { BackupFilePath = partialSaved };
        }
        catch (Exception ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return new OperationResult(
                false,
                ModuleHelpers.T($"Ethernet ayarı uygulanamadı: {ex.Message}", $"Could not apply Ethernet setting: {ex.Message}"),
                BackupFilePath: partialSaved);
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        if (string.IsNullOrWhiteSpace(hw.Network.ClassSubKey))
            return new OperationResult(false, ModuleHelpers.T("Aktif Ethernet bağdaştırıcısı bulunamadı.", "No active Ethernet adapter found."));

        try
        {
            string subKey = $@"{NetClassBaseKey}\{hw.Network.ClassSubKey}";
            foreach (string p in FindPresentEeeParams(subKey))
                ModuleHelpers.WriteRegString("HKLM", subKey, p, "1");

            return new OperationResult(
                true,
                ModuleHelpers.T(
                    "Ethernet EEE parametreleri varsayılan (1) değerine döndürüldü.",
                    "Ethernet EEE parameters restored to default (1)."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "EthernetEeeGuardModule.Revert");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}
