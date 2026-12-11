namespace TrueTick.Services.Modules;

public sealed class AudioPureStereoModule : IOptimizationModule
{
    public const string ModuleId = "audio_pure_stereo";
    private const string PropDisableSysFx = "{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5";

    public string Id => ModuleId;
    public string Title => "Saf Stereo Ses Çıkışı";
    public string Category => "Ses";
    public ModuleTier Tier => ModuleTier.Recommended;
    public bool RequiresAdmin => true;
    public string IconGlyph => "\uE767";

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        var ep = NativeAudioHelper.GetDefaultRenderEndpoint();
        return EvaluateStatus(ep, hw.AudioSuites);
    }

    internal static OptimizationModuleStatus EvaluateStatus(
        DefaultAudioEndpointInfo? ep,
        IReadOnlyList<string> detectedAudioSuites)
    {
        if (ep is null)
        {
            return new OptimizationModuleStatus(
                Id: ModuleId,
                Title: "Saf Stereo Ses Çıkışı",
                Category: "Ses",
                ShortSummary: "Varsayılan ses çıkış aygıtı okunamadı.",
                EngineeringNote: "Aktif bir MMDevice ses çıkış aygıtı tespit edilemedi.",
                State: ModuleState.NotApplicable,
                StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: true,
                DiffRows: Array.Empty<SettingDiffRow>(),
                AffectedItems: Array.Empty<string>(),
                AutoRecommended: false,
                Tier: ModuleTier.Recommended,
                IconGlyph: "\uE767");
        }

        bool optimal = ep.DisableSysFx == 1;
        bool hasSuites = detectedAudioSuites.Count > 0;
        string? conflictWarning = hasSuites
            ? $"Uyarı: {string.Join(", ", detectedAudioSuites)} tespit edildi. DisableSysFx=1 bu yazılımların EQ/surround efektlerini devre dışı bırakabileceği için otomatik öneriden çıkarıldı; manuel uygulayabilirsiniz."
            : null;

        var rows = new List<SettingDiffRow>
        {
            new("Varsayılan Çıkış", ep.FriendlyName, ep.FormatLabel, "MMDevice Audio Render"),
            new("DisableSysFx", ep.DisableSysFx == 1 ? "Kapalı / Saf (1)" : "Efektler Açık (0)", "Saf Stereo (1)", $@"HKLM\{ep.FxPropertiesSubKey}")
        };

        return new OptimizationModuleStatus(
            Id: ModuleId,
            Title: "Saf Stereo Ses Çıkışı",
            Category: "Ses",
            ShortSummary: "Varsayılan ses çıkışındaki yazılımsal efekt gecikmesini kapatır.",
            EngineeringNote: "TrustedInstaller ACL'sine dokunmadan SeBackupPrivilege/SeRestorePrivilege ile yalnızca aktif ses aygıtında DisableSysFx=1 ayarlar; PCI ses aygıtlarına MSISupported yazmaz. Not: Logitech G733 gibi dahili DSP/EQ veya sanal surround yazılımı kullanan USB oyuncu kulaklıklarında EQ/efekt kullanıyorsanız DisableSysFx=1 bu efektleri devre dışı bırakabilir.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Iyilestirilebilir,
            RequiresAdmin: true,
            DiffRows: rows,
            AffectedItems: new[] { $"{ep.FriendlyName} • {ep.FormatLabel}" },
            AutoRecommended: !hasSuites,
            ConflictWarning: conflictWarning,
            Tier: ModuleTier.Recommended,
            IconGlyph: "\uE767");
    }

    public OperationResult Apply(
        HardwareSnapshot hw,
        BackupManager backupManager,
        bool isAdmin,
        OptimizationBackup? bundleBackup = null,
        List<string>? proofLines = null)
    {
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        var ep = NativeAudioHelper.GetDefaultRenderEndpoint();
        if (ep is null)
            return new OperationResult(false, ModuleHelpers.T("Varsayılan ses çıkış uç noktası bulunamadı.", "Default audio output endpoint was not found."));

        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = true,
            RegistryEntries = new List<RegistryBackupEntry>
            {
                BackupManager.CaptureRegistryValue("HKLM", ep.FxPropertiesSubKey, PropDisableSysFx, useBackupRestorePrivilege: true, sourceModuleId: Id)
            }
        };

        try
        {
            NativeAudioHelper.SetDwordWithBackupRestore(ep.FxPropertiesSubKey, PropDisableSysFx, 1u);
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add(ModuleHelpers.T(
                $"Ses ({ep.FriendlyName}): DisableSysFx {ep.DisableSysFx?.ToString() ?? "0"} -> 1",
                $"Audio ({ep.FriendlyName}): DisableSysFx {ep.DisableSysFx?.ToString() ?? "0"} -> 1"));
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    $"'{ep.FriendlyName}' için saf stereo ses (DisableSysFx=1) uygulandı.",
                    $"Pure stereo audio (DisableSysFx=1) applied for '{ep.FriendlyName}'."),
                BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException)
        {
            return new OperationResult(false, Strings.BackupAccessDeniedAdmin, RequiresElevation: true);
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Ses uç noktası DisableSysFx yazılamadı: {ex.Message}", $"Could not write audio endpoint DisableSysFx: {ex.Message}"));
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        var ep = NativeAudioHelper.GetDefaultRenderEndpoint();
        if (ep is null)
            return new OperationResult(false, ModuleHelpers.T("Varsayılan ses çıkış uç noktası bulunamadı.", "Default audio output endpoint was not found."));

        try
        {
            NativeAudioHelper.DeleteValueWithBackupRestore(ep.FxPropertiesSubKey, PropDisableSysFx);
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    $"'{ep.FriendlyName}' ses efektleri Windows varsayılanına döndürüldü.",
                    $"Audio effects for '{ep.FriendlyName}' restored to Windows default."));
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Ses efektleri geri alınamadı: {ex.Message}", $"Could not revert audio effects: {ex.Message}"));
        }
    }
}
