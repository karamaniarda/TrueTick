namespace TrueTick.Services.Modules;

public sealed class NvmeApstModule : IOptimizationModule
{
    public const string ModuleId = "nvme_apst_latency";

    public string Id => ModuleId;
    public string Title => "SSD Uyku Koruması";
    public string Category => "Disk";
    public ModuleTier Tier => ModuleTier.Recommended;
    public bool RequiresAdmin => true;
    public string IconGlyph => "\uEDA2";

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        bool isNvme = hw.StorageC.IsNvmeConfirmed
            || hw.StorageC.InterfaceType.Contains("NVMe", StringComparison.OrdinalIgnoreCase);

        if (!isNvme)
        {
            return new OptimizationModuleStatus(
                Id: Id,
                Title: Title,
                Category: Category,
                ShortSummary: "Sistem diski bu güç korumasını gerektirmiyor.",
                EngineeringNote: "NVMe APST geçiş gecikmesi yalnızca NVMe protokolü kullanan sistem diskleri için geçerlidir.",
                State: ModuleState.NotApplicable,
                StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: RequiresAdmin,
                DiffRows: Array.Empty<SettingDiffRow>(),
                AffectedItems: Array.Empty<string>(),
                AutoRecommended: false,
                Tier: Tier,
                IconGlyph: IconGlyph);
        }

        string? scheme = ModuleHelpers.ResolveActivePowerScheme(hw);
        int? idle = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubDisk, PowerNative.DiskNvmeIdleTimeout);
        int? pri = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubDisk, PowerNative.DiskNvmePrimaryLatency);
        int? sec = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubDisk, PowerNative.DiskNvmeSecondaryLatency);

        bool optimal = OptimizationEngine.IsNvmeApstOptimal(idle, pri, sec);

        var rows = new List<SettingDiffRow>
        {
            new("NVMe Idle Timeout (AC)", idle.HasValue ? $"{idle} ms" : "Okunamadı", "0 ms", "powrprof SUB_DISK\\d639518a"),
            new("NVMe Primary Latency (AC)", pri.HasValue ? $"{pri} ms" : "Okunamadı", "0 ms", "powrprof SUB_DISK\\d3d55efd"),
            new("NVMe Secondary Latency (AC)", sec.HasValue ? $"{sec} ms" : "Okunamadı", "0 ms", "powrprof SUB_DISK\\dbc9e238")
        };

        return new OptimizationModuleStatus(
            Id: Id,
            Title: Title,
            Category: Category,
            ShortSummary: "Prizde yüksek hızlı diskin anlık uyku gecikmelerini önler.",
            EngineeringNote: "Oyun içi harita ve doku yüklemelerinde NVMe diskin düşük güç uykusundan uyanırken oluşturduğu anlık takılmaları önler. powrprof.dll üzerinden yalnızca aktif güç planının priz (AC) NVMe APST gecikme eşiklerini 0 ms yapar; pil (DC) verimliliğine dokunmaz.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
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

        string? scheme = ModuleHelpers.ResolveActivePowerScheme(hw);
        if (string.IsNullOrWhiteSpace(scheme))
            return new OperationResult(false, ModuleHelpers.T("Aktif güç planı GUID'i okunamadı.", "Could not read active power scheme GUID."));

        int? idle = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubDisk, PowerNative.DiskNvmeIdleTimeout);
        int? pri = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubDisk, PowerNative.DiskNvmePrimaryLatency);
        int? sec = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubDisk, PowerNative.DiskNvmeSecondaryLatency);

        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = true
        };

        int written = 0;
        try
        {
            if (idle.HasValue && ModuleHelpers.WritePowerAc(scheme, PowerNative.SubDisk, PowerNative.DiskNvmeIdleTimeout, 0))
            {
                staged.PowerCfgEntries.Add(new PowerCfgBackupEntry
                {
                    SchemeGuid = scheme, SubGroupGuid = PowerNative.SubDisk.ToString("D"),
                    SettingGuid = PowerNative.DiskNvmeIdleTimeout.ToString("D"), Label = "NVMe Idle Timeout (AC)",
                    AcValueIndex = idle.Value, SourceModuleId = Id
                });
                written++;
            }
            if (pri.HasValue && ModuleHelpers.WritePowerAc(scheme, PowerNative.SubDisk, PowerNative.DiskNvmePrimaryLatency, 0))
            {
                staged.PowerCfgEntries.Add(new PowerCfgBackupEntry
                {
                    SchemeGuid = scheme, SubGroupGuid = PowerNative.SubDisk.ToString("D"),
                    SettingGuid = PowerNative.DiskNvmePrimaryLatency.ToString("D"), Label = "NVMe Primary Latency (AC)",
                    AcValueIndex = pri.Value, SourceModuleId = Id
                });
                written++;
            }
            if (sec.HasValue && ModuleHelpers.WritePowerAc(scheme, PowerNative.SubDisk, PowerNative.DiskNvmeSecondaryLatency, 0))
            {
                staged.PowerCfgEntries.Add(new PowerCfgBackupEntry
                {
                    SchemeGuid = scheme, SubGroupGuid = PowerNative.SubDisk.ToString("D"),
                    SettingGuid = PowerNative.DiskNvmeSecondaryLatency.ToString("D"), Label = "NVMe Secondary Latency (AC)",
                    AcValueIndex = sec.Value, SourceModuleId = Id
                });
                written++;
            }

            if (written == 0)
                return new OperationResult(false, ModuleHelpers.T("NVMe APST güç parametreleri yazılamadı (desteklenmiyor veya erişim reddedildi).", "Could not write NVMe APST power parameters (unsupported or access denied)."));

            ModuleHelpers.ReactivatePowerScheme(scheme);
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add($"NVMe APST (AC): {idle?.ToString() ?? "?"}/{pri?.ToString() ?? "?"}/{sec?.ToString() ?? "?"} ms -> 0/0/0 ms");
            return new OperationResult(
                true,
                ModuleHelpers.T("NVMe APST priz (AC) gecikme değerleri 0 ms olarak ayarlandı.", "NVMe APST AC latency values set to 0 ms."),
                BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "NvmeApstModule.Apply") with { BackupFilePath = partialSaved };
        }
        catch (Exception ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return new OperationResult(
                false,
                ModuleHelpers.T($"NVMe APST hatası: {ex.Message}", $"NVMe APST error: {ex.Message}"),
                BackupFilePath: partialSaved);
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        try
        {
            string? scheme = ModuleHelpers.ResolveActivePowerScheme(hw);
            if (string.IsNullOrWhiteSpace(scheme))
                return new OperationResult(false, ModuleHelpers.T("Aktif güç planı GUID'i okunamadı.", "Could not read active power scheme GUID."));

            // True clean Windows 11 defaults: Idle=200ms, Primary=15ms, Secondary=100ms
            ModuleHelpers.WritePowerAc(scheme, PowerNative.SubDisk, PowerNative.DiskNvmeIdleTimeout, 200);
            ModuleHelpers.WritePowerAc(scheme, PowerNative.SubDisk, PowerNative.DiskNvmePrimaryLatency, 15);
            ModuleHelpers.WritePowerAc(scheme, PowerNative.SubDisk, PowerNative.DiskNvmeSecondaryLatency, 100);
            ModuleHelpers.ReactivatePowerScheme(scheme);

            return new OperationResult(
                true,
                ModuleHelpers.T("NVMe APST ayarları temiz Windows 11 varsayılanlarına (200/15/100 ms) döndürüldü.", "NVMe APST settings restored to clean Windows 11 defaults (200/15/100 ms)."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "NvmeApstModule.Revert");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}
