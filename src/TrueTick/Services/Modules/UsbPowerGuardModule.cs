namespace TrueTick.Services.Modules;

public sealed class UsbPowerGuardModule : IOptimizationModule
{
    public const string ModuleId = "usb_power_guard";

    public string Id => ModuleId;
    public string Title => "USB Çevre Birimi Güç Koruması";
    public string Category => "Giriş & Çevre Birimleri";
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
            ShortSummary: "Yüksek Hz fare ve USB kulaklıklarda uyku kesintisini önler.",
            EngineeringNote: "Prizde (AC) USB Selective Suspend ve USB 3 Link Power Management (d4e98f31-5ffe-4ce1-be31-1b38b384c009) değerlerini 0 yapar; pil (DC) ayarlarını korur.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? "Optimal" : "İyileştirilebilir",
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
        if (ModuleHelpers.RequireAdmin(isAdmin, Title) is { } adminErr) return adminErr;

        string? scheme = ModuleHelpers.ResolveActivePowerScheme(hw);
        if (string.IsNullOrWhiteSpace(scheme))
            return new OperationResult(false, "Aktif güç planı GUID'i okunamadı.");

        int? sus = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubUsb, PowerNative.UsbSelectiveSuspend);
        int? lpm = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubUsb, PowerNative.Usb3LinkPowerManagement);

        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = true
        };

        int written = 0;
        if (sus.HasValue)
        {
            staged.PowerCfgEntries.Add(new PowerCfgBackupEntry
            {
                SchemeGuid = scheme, SubGroupGuid = PowerNative.SubUsb.ToString("D"),
                SettingGuid = PowerNative.UsbSelectiveSuspend.ToString("D"), Label = "USB Selective Suspend (AC)",
                AcValueIndex = sus.Value, SourceModuleId = Id
            });
            if (ModuleHelpers.WritePowerAc(scheme, PowerNative.SubUsb, PowerNative.UsbSelectiveSuspend, 0)) written++;
        }

        if (lpm.HasValue)
        {
            staged.PowerCfgEntries.Add(new PowerCfgBackupEntry
            {
                SchemeGuid = scheme, SubGroupGuid = PowerNative.SubUsb.ToString("D"),
                SettingGuid = PowerNative.Usb3LinkPowerManagement.ToString("D"), Label = "USB 3 Link Power Management (AC)",
                AcValueIndex = lpm.Value, SourceModuleId = Id
            });
            if (ModuleHelpers.WritePowerAc(scheme, PowerNative.SubUsb, PowerNative.Usb3LinkPowerManagement, 0)) written++;
        }

        if (written == 0)
            return new OperationResult(false, "USB güç ayarları yazılamadı.");

        ModuleHelpers.ReactivatePowerScheme(scheme);
        ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
        proofLines?.Add($"USB Suspend/LPM (AC): {sus?.ToString() ?? "?"}/{lpm?.ToString() ?? "?"} -> 0/0");
        return new OperationResult(true, "USB Seçmeli Askıya Alma ve USB 3 LPM prizde kapatıldı.", BackupFilePath: savedPath);
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        if (ModuleHelpers.RequireAdmin(isAdmin, Title) is { } adminErr) return adminErr;

        string? scheme = ModuleHelpers.ResolveActivePowerScheme(hw);
        if (string.IsNullOrWhiteSpace(scheme))
            return new OperationResult(false, "Aktif güç planı GUID'i okunamadı.");

        ModuleHelpers.WritePowerAc(scheme, PowerNative.SubUsb, PowerNative.UsbSelectiveSuspend, 1);
        ModuleHelpers.WritePowerAc(scheme, PowerNative.SubUsb, PowerNative.Usb3LinkPowerManagement, 2);
        ModuleHelpers.ReactivatePowerScheme(scheme);
        return new OperationResult(true, "USB güç ayarları Windows 11 varsayılanlarına (Suspend=1, LPM=2) döndürüldü.");
    }
}
