namespace TrueTick.Services.Modules;

public sealed class UsbPowerGuardModule : IOptimizationModule
{
    public const string ModuleId = "usb_power_guard";

    public string Id => ModuleId;
    public string Title => "USB Uyku Koruması";
    public string Category => "Giriş";
    public ModuleTier Tier => ModuleTier.Recommended;
    public bool RequiresAdmin => true;
    public string IconGlyph => "\uE88E";

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        string? scheme = ModuleHelpers.ResolveActivePowerScheme(hw);
        int? sus = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubUsb, PowerNative.UsbSelectiveSuspend);
        int? lpm = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubUsb, PowerNative.Usb3LinkPowerManagement);

        bool susOk = sus == 0;
        bool lpmOk = !lpm.HasValue || lpm == 0;
        bool optimal = susOk && lpmOk;

        var rows = new List<SettingDiffRow>
        {
            new("USB Selective Suspend (AC)", sus switch { 0 => "Devre Dışı (0)", 1 => "Etkin (1)", _ => "Okunamadı" }, "Devre Dışı (0)", "powrprof SUB_USB\\48e6b7a6"),
            new("USB 3 Link Power Mgmt (AC)", lpm switch { 0 => "Kapalı (0)", 1 => "En Az (1)", 2 => "Orta (2)", 3 => "Maksimum (3)", _ => "Desteklenmiyor" }, "Kapalı (0)", "powrprof SUB_USB\\d4e98f31")
        };

        return new OptimizationModuleStatus(
            Id: Id,
            Title: Title,
            Category: Category,
            ShortSummary: "Fare, klavye ve kulaklıklarda USB uyku kesintisini önler.",
            EngineeringNote: "Oyun sırasında fare, klavye veya USB ses aygıtlarının güç tasarrufu nedeniyle anlık uykuya geçip gecikme ya da kopma yaratmasını önler. Yalnızca prizde (AC) USB Selective Suspend ve USB 3 Link Power Management değerlerini 0 yapar; pil (DC) ayarlarını korur.",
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

        int? sus = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubUsb, PowerNative.UsbSelectiveSuspend);
        int? lpm = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubUsb, PowerNative.Usb3LinkPowerManagement);

        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = true
        };

        int written = 0;
        try
        {
            if (sus.HasValue && ModuleHelpers.WritePowerAc(scheme, PowerNative.SubUsb, PowerNative.UsbSelectiveSuspend, 0))
            {
                staged.PowerCfgEntries.Add(new PowerCfgBackupEntry
                {
                    SchemeGuid = scheme, SubGroupGuid = PowerNative.SubUsb.ToString("D"),
                    SettingGuid = PowerNative.UsbSelectiveSuspend.ToString("D"), Label = "USB Selective Suspend (AC)",
                    AcValueIndex = sus.Value, SourceModuleId = Id
                });
                written++;
            }

            if (lpm.HasValue && ModuleHelpers.WritePowerAc(scheme, PowerNative.SubUsb, PowerNative.Usb3LinkPowerManagement, 0))
            {
                staged.PowerCfgEntries.Add(new PowerCfgBackupEntry
                {
                    SchemeGuid = scheme, SubGroupGuid = PowerNative.SubUsb.ToString("D"),
                    SettingGuid = PowerNative.Usb3LinkPowerManagement.ToString("D"), Label = "USB 3 Link Power Management (AC)",
                    AcValueIndex = lpm.Value, SourceModuleId = Id
                });
                written++;
            }

            if (written == 0)
                return new OperationResult(false, ModuleHelpers.T("USB güç ayarları yazılamadı.", "Could not write USB power settings."));

            ModuleHelpers.ReactivatePowerScheme(scheme);
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add($"USB Suspend/LPM (AC): {sus?.ToString() ?? "?"}/{lpm?.ToString() ?? "?"} -> 0/0");
            return new OperationResult(
                true,
                ModuleHelpers.T("USB Seçmeli Askıya Alma ve USB 3 LPM prizde kapatıldı.", "USB Selective Suspend and USB 3 LPM disabled on AC."),
                BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "UsbPowerGuardModule.Apply") with { BackupFilePath = partialSaved };
        }
        catch (Exception ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return new OperationResult(
                false,
                ModuleHelpers.T($"USB güç ayarı hatası: {ex.Message}", $"USB power setting error: {ex.Message}"),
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

            ModuleHelpers.WritePowerAc(scheme, PowerNative.SubUsb, PowerNative.UsbSelectiveSuspend, 1);
            ModuleHelpers.WritePowerAc(scheme, PowerNative.SubUsb, PowerNative.Usb3LinkPowerManagement, 2);
            ModuleHelpers.ReactivatePowerScheme(scheme);
            string winLabel = hw.OsInfo.IsWindows11 ? "Windows 11" : "Windows 10";
            return new OperationResult(
                true,
                ModuleHelpers.T($"USB güç ayarları {winLabel} varsayılanlarına (Suspend=1, LPM=2) döndürüldü.", $"USB power settings restored to {winLabel} defaults (Suspend=1, LPM=2)."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "UsbPowerGuardModule.Revert");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}
