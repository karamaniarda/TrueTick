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
        return EvaluateStatus(ep, hw.AudioSuites, hw.IsLaptop);
    }

    internal static OptimizationModuleStatus EvaluateStatus(
        DefaultAudioEndpointInfo? ep,
        IReadOnlyList<string> detectedAudioSuites,
        bool isLaptop = false)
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
        bool isLaptopInternalSpeaker = NativeAudioHelper.IsLikelyLaptopInternalSpeaker(
            isLaptop, ep.FormFactor, ep.EnumeratorName, ep.FriendlyName);

        string? conflictWarning = null;
        if (hasSuites)
        {
            conflictWarning = $"Uyarı: {string.Join(", ", detectedAudioSuites)} tespit edildi. DisableSysFx=1 bu yazılımların EQ/surround efektlerini devre dışı bırakabileceği için otomatik öneriden çıkarıldı; manuel uygulayabilirsiniz.";
        }
        else if (isLaptopInternalSpeaker)
        {
            conflictWarning = "Uyarı: Varsayılan ses çıkışı laptop dahili hoparlörü olarak algılandı. DisableSysFx=1 OEM akıllı amfi (SmartAmp) ve dahili EQ profilini kapatıp ses seviyesini/tınısını düşürebileceği için otomatik öneriden çıkarıldı; kulaklık veya manuel kullanım için uygulayabilirsiniz.";
        }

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
            EngineeringNote: "TrustedInstaller ACL'sine dokunmadan SeBackupPrivilege/SeRestorePrivilege ile yalnızca aktif ses aygıtında DisableSysFx=1 ayarlar; PCI ses aygıtlarına MSISupported yazmaz. Değişikliğin ses motorunda tam etkinleşmesi için yeniden başlatma veya Windows Ses servisinin yenilenmesi gerekir. Not: Laptop dahili hoparlörlerinde (SmartAmp/EQ) veya DSP/EQ yazılımı kullanan oyuncu kulaklıklarında efektleri kapatabileceğinden otomatik koruma uygulanır.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Iyilestirilebilir,
            RequiresAdmin: true,
            DiffRows: rows,
            AffectedItems: new[] { $"{ep.FriendlyName} • {ep.FormatLabel}" },
            AutoRecommended: !hasSuites && !isLaptopInternalSpeaker,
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
                    $"'{ep.FriendlyName}' için saf stereo ses (DisableSysFx=1) uygulandı (tam etki için yeniden başlatma veya Windows Ses servisinin yenilenmesi gerekir).",
                    $"Pure stereo audio (DisableSysFx=1) applied for '{ep.FriendlyName}' (restart or Windows Audio service refresh required for full effect)."),
                BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException ex)
        {
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "AudioPureStereoModule.Apply");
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
        catch (UnauthorizedAccessException ex)
        {
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "AudioPureStereoModule.Revert");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Ses efektleri geri alınamadı: {ex.Message}", $"Could not revert audio effects: {ex.Message}"));
        }
    }
}
