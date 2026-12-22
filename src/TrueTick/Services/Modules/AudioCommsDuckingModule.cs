namespace TrueTick.Services.Modules;

/// <summary>
/// Optional #9 (Module 21): Call Audio Ducking Off (HKCU UserDuckingPreference = 3)
/// Prevents Windows from lowering game or media volume by 50–80% during voice calls.
/// Non-admin, HKCU-scoped, fully reversible via BackupManager.
/// </summary>
public sealed class AudioCommsDuckingModule : IOptimizationModule
{
    public const string ModuleId = "audio_comms_ducking";
    internal const string AudioSubKey = @"Software\Microsoft\Multimedia\Audio";
    internal const string DuckingValueName = "UserDuckingPreference";
    internal const int TargetDoNothing = 3;
    internal const int DefaultReduce80 = 1;

    public string Id => ModuleId;
    public string Title => "Görüşmede Ses Kısma Kapalı";
    public string Category => "Ses";
    public ModuleTier Tier => ModuleTier.Optional;
    public bool RequiresAdmin => false;
    public bool WritesHkcu => true;
    public string IconGlyph => "\uE767";

    internal static (bool IsOptimal, string CurrentLabel) EvaluateDuckingState(int? rawValue)
    {
        if (rawValue == TargetDoNothing)
            return (true, "3 (Hiçbir şey yapma)");

        string label = rawValue switch
        {
            0 => "0 (Tüm sesleri kapat)",
            1 => "1 (%80 azalt — Varsayılan)",
            2 => "2 (%50 azalt)",
            null => "Varsayılan (%80 azalt)",
            _ => $"{rawValue.Value} (Özel)"
        };
        return (false, label);
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
        => InspectCore(ModuleHelpers.ReadRegDword("HKCU", AudioSubKey, DuckingValueName));

    internal OptimizationModuleStatus InspectCore(int? rawValue)
    {
        var (optimal, currentLabel) = EvaluateDuckingState(rawValue);

        var rows = new List<SettingDiffRow>
        {
            new(DuckingValueName, currentLabel, "3 (Hiçbir şey yapma)", $@"HKCU\{AudioSubKey}")
        };

        return new OptimizationModuleStatus(
            Id: Id,
            Title: Title,
            Category: Category,
            ShortSummary: optimal
                ? "Sesli görüşmelerde Windows otomatik ses kısma devre dışı."
                : "Sesli görüşme algılandığında oyun ve medya seslerinin otomatik kısılmasını önler.",
            EngineeringNote: "Discord veya sesli görüşme etkinleştiğinde Windows'un diğer uygulamaların sesini otomatik %50–%80 kısmasını durdurur. HKCU\\Software\\Microsoft\\Multimedia\\Audio altında UserDuckingPreference=3 (Hiçbir şey yapma) yazar ve tam yedekle tek tıkla geri alınabilir.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
            RequiresAdmin: false,
            DiffRows: rows,
            AffectedItems: Array.Empty<string>(),
            AutoRecommended: false,
            Tier: Tier,
            TradeoffNote: "Görüşme sırasında diğer uygulamaların ses seviyesi sabit kalır; ses dengesini uygulama karıştırıcısından yönetebilirsiniz.",
            IconGlyph: IconGlyph);
    }

    public OperationResult Apply(
        HardwareSnapshot hw,
        BackupManager backupManager,
        bool isAdmin,
        OptimizationBackup? bundleBackup = null,
        List<string>? proofLines = null)
        => ApplyCore(
            backupManager,
            bundleBackup,
            proofLines,
            readDword: () => ModuleHelpers.ReadRegDword("HKCU", AudioSubKey, DuckingValueName),
            captureBackup: () => BackupManager.CaptureRegistryValue("HKCU", AudioSubKey, DuckingValueName, false, Id),
            writeDword: v => ModuleHelpers.WriteRegDword("HKCU", AudioSubKey, DuckingValueName, v));

    internal OperationResult ApplyCore(
        BackupManager backupManager,
        OptimizationBackup? bundleBackup,
        List<string>? proofLines,
        Func<int?> readDword,
        Func<RegistryBackupEntry> captureBackup,
        Action<int> writeDword)
    {
        int? before = readDword();
        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = false
        };

        try
        {
            var cap = captureBackup();
            writeDword(TargetDoNothing);
            staged.RegistryEntries.Add(cap);

            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add(ModuleHelpers.T(
                $"Görüşmede Ses Kısma (UserDuckingPreference): {before?.ToString() ?? "Varsayılan"} -> 3",
                $"Call Audio Ducking (UserDuckingPreference): {before?.ToString() ?? "Default"} -> 3"));

            return new OperationResult(
                true,
                ModuleHelpers.T(
                    "Sesli görüşmelerde otomatik ses kısma devre dışı bırakıldı.",
                    "Automatic volume ducking during voice calls has been disabled."),
                BackupFilePath: savedPath);
        }
        catch (Exception ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return new OperationResult(
                false,
                ModuleHelpers.T($"Ses kısma ayarı uygulanamadı: {ex.Message}", $"Could not apply call ducking setting: {ex.Message}"),
                BackupFilePath: partialSaved);
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res)
            return res;

        try
        {
            ModuleHelpers.WriteRegDword("HKCU", AudioSubKey, DuckingValueName, DefaultReduce80);
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    "Görüşmede ses kısma Windows varsayılanına (%80 azalt) döndürüldü.",
                    "Call audio ducking was restored to the Windows default (reduce by 80%)."));
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}
