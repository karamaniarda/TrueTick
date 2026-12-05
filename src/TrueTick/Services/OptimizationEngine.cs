using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace TrueTick.Services;

public enum ModuleState
{
    Optimal,
    Improvable,
    NotApplicable
}

public sealed record SettingDiffRow(
    string Label,
    string CurrentValue,
    string TargetValue,
    string SourcePath
);

public sealed record OptimizationModuleStatus(
    string Id,
    string Title,
    string ShortSummary,
    string EngineeringNote,
    bool RequiresAdmin,
    ModuleState State,
    string StateLabel,
    IReadOnlyList<SettingDiffRow> DiffRows,
    IReadOnlyList<string> AffectedItems,
    bool AutoRecommended = true,
    string? ConflictWarning = null
);

public sealed class OptimizationEngine
{
    public const string ModWinGamePrioNet = "win_game_prio_net";
    public const string ModNvmeApst = "nvme_apst_latency";
    public const string ModUsbSelectiveSuspend = "usb_selective_suspend";
    public const string ModHybridCpuEpp = "hybrid_cpu_epp";
    public const string ModHybridGpuRouting = "hybrid_gpu_routing";
    public const string ModGameModeDvr = "game_mode_dvr";
    public const string ModAudioPureStereo = "audio_pure_stereo";

    private const string SubGroupDisk = "0012ee47-9041-4b5d-9b77-535fba8b1442";
    private const string SettingNvmeIdleTimeout = "d639518a-e56d-4345-8af2-b9f32fb26109";
    private const string SettingNvmePriLat = "fc95af4d-40e7-4b6d-835a-56d131dbc80e";
    private const string SettingNvmeSecLat = "dbc9e238-6de9-49e3-92cd-8c2b4946b472";

    private const string SubGroupUsb = "2a737441-1930-4402-8d77-b2bebba308a3";
    private const string SettingUsbSuspend = "48e6b7a6-50f5-4782-a5d4-53bb8f07e226";

    private const string SubGroupProc = "54533251-82be-4824-96c1-47b60b740d00";
    private const string SettingPerfEpp0 = "36687f9e-e3a5-4dbf-b1dc-15eb381c6863";
    private const string SettingPerfEpp1 = "36687f9e-e3a5-4dbf-b1dc-15eb381c6864";

    private readonly BackupManager _backups;

    public OptimizationEngine(BackupManager backups)
    {
        _backups = backups;
    }

    public static bool IsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public static bool RestartAsAdministrator()
    {
        try
        {
            string? exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe)) return false;

            var psi = new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(psi);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public IReadOnlyList<OptimizationModuleStatus> InspectAll(HardwareSnapshot hw)
    {
        return new List<OptimizationModuleStatus>
        {
            InspectWinGamePrioNet(),
            InspectNvmeApst(hw),
            InspectUsbSelectiveSuspend(hw),
            InspectHybridCpuEpp(hw),
            InspectHybridGpuRouting(hw),
            InspectGameModeDvr(),
            InspectAudioPureStereo(hw)
        };
    }

    public OperationResult Apply(string moduleId, HardwareSnapshot hw)
    {
        bool isAdmin = IsAdministrator();
        bool needsAdmin = moduleId is ModWinGamePrioNet or ModNvmeApst or ModUsbSelectiveSuspend or ModHybridCpuEpp or ModAudioPureStereo;
        if (needsAdmin && !isAdmin)
        {
            string label = moduleId switch
            {
                ModWinGamePrioNet => "Oyun Tepkisi & Ağ Zamanlayıcısı",
                ModNvmeApst => "NVMe SSD Gecikme Koruması",
                ModUsbSelectiveSuspend => "USB Çevre Birimi Güç Koruması",
                ModHybridCpuEpp => "Hibrit İşlemci Dengesi",
                ModAudioPureStereo => "Ses Hattı & Saf Stereo",
                _ => "Optimizasyon"
            };
            return NeedAdminResult(label);
        }

        string? rpNote = needsAdmin
            ? _backups.TryCreateDailyRestorePoint(isAdmin, $"TrueTick — {moduleId}")
            : null;

        OperationResult res = moduleId switch
        {
            ModWinGamePrioNet => ApplyWinGamePrioNet(saveBackup: true, out _),
            ModNvmeApst => ApplyNvmeApst(hw, saveBackup: true, out _),
            ModUsbSelectiveSuspend => ApplyUsbSelectiveSuspend(hw, saveBackup: true, out _),
            ModHybridCpuEpp => ApplyHybridCpuEpp(hw, saveBackup: true, out _),
            ModHybridGpuRouting => ApplyHybridGpuRouting(hw, saveBackup: true, out _),
            ModGameModeDvr => ApplyGameModeDvr(saveBackup: true, out _),
            ModAudioPureStereo => ApplyAudioPureStereo(saveBackup: true, out _),
            _ => new OperationResult(false, "Bilinmeyen optimizasyon modülü.")
        };

        return rpNote is not null ? res with { RestorePointNote = rpNote } : res;
    }

    public OperationResult ApplyRecommended(HardwareSnapshot hw)
    {
        var all = InspectAll(hw);
        var todo = all.Where(m => m.State == ModuleState.Improvable && m.AutoRecommended).ToList();
        if (todo.Count == 0)
            return new OperationResult(true, "Otomatik önerilen tüm uyumlu modüller zaten optimal.");

        bool isAdmin = IsAdministrator();
        int adminNeeded = todo.Count(m => m.RequiresAdmin);
        if (adminNeeded > 0 && !isAdmin)
        {
            return new OperationResult(
                false,
                $"Önerilen {todo.Count} modülden {adminNeeded} tanesi Yönetici yetkisi gerektiriyor.",
                RequiresElevation: true);
        }

        string? rpNote = adminNeeded > 0
            ? _backups.TryCreateDailyRestorePoint(isAdmin, "TrueTick — Önerilenler Paketi")
            : null;

        var bundleBackup = new OptimizationBackup
        {
            ModuleId = "recommended_bundle",
            ModuleTitle = $"Önerilenler Paketi ({todo.Count} modül)",
            RequiresAdmin = adminNeeded > 0
        };

        // Önce her modülün mevcut durumunu SourceModuleId ile etiketleyip tek atomik yedekte topla
        var preSnapshots = new List<OptimizationBackup>();
        int applied = 0;
        var errors = new List<string>();

        foreach (var mod in todo)
        {
            var res = ApplyInternalWithCapture(mod.Id, hw, out var captured);
            if (captured is not null)
            {
                TagSourceModule(captured, mod.Id);
                preSnapshots.Add(captured);
            }
            if (res.Success) applied++;
            else errors.Add($"{mod.Title}: {res.Message}");
        }

        foreach (var cap in preSnapshots)
        {
            bundleBackup.RegistryEntries.AddRange(cap.RegistryEntries);
            bundleBackup.PowerCfgEntries.AddRange(cap.PowerCfgEntries);
        }

        string? bkPath = null;
        if (bundleBackup.RegistryEntries.Count > 0 || bundleBackup.PowerCfgEntries.Count > 0)
            bkPath = _backups.SaveBackup(bundleBackup);

        if (errors.Count == 0)
            return new OperationResult(true, $"{applied} önerilen optimizasyon uygulandı • Tek yedek kaydedildi.", BackupFilePath: bkPath, RestorePointNote: rpNote);

        return new OperationResult(false, $"{applied}/{todo.Count} modül uygulandı; hata: {errors[0]}", BackupFilePath: bkPath, RestorePointNote: rpNote);
    }

    internal static void TagSourceModule(OptimizationBackup backup, string moduleId)
    {
        foreach (var r in backup.RegistryEntries)
            r.SourceModuleId ??= moduleId;
        foreach (var p in backup.PowerCfgEntries)
            p.SourceModuleId ??= moduleId;
    }

    private OperationResult ApplyInternalWithCapture(string moduleId, HardwareSnapshot hw, out OptimizationBackup? captured)
    {
        captured = null;
        return moduleId switch
        {
            ModWinGamePrioNet => ApplyWinGamePrioNet(saveBackup: false, out captured),
            ModNvmeApst => ApplyNvmeApst(hw, saveBackup: false, out captured),
            ModUsbSelectiveSuspend => ApplyUsbSelectiveSuspend(hw, saveBackup: false, out captured),
            ModHybridCpuEpp => ApplyHybridCpuEpp(hw, saveBackup: false, out captured),
            ModHybridGpuRouting => ApplyHybridGpuRouting(hw, saveBackup: false, out captured),
            ModGameModeDvr => ApplyGameModeDvr(saveBackup: false, out captured),
            ModAudioPureStereo => ApplyAudioPureStereo(saveBackup: false, out captured),
            _ => new OperationResult(false, "Bilinmeyen modül.")
        };
    }

    public OperationResult Revert(string moduleId, HardwareSnapshot hw)
    {
        bool isAdmin = IsAdministrator();
        bool needsAdmin = moduleId is ModWinGamePrioNet or ModNvmeApst or ModUsbSelectiveSuspend or ModHybridCpuEpp or ModAudioPureStereo;
        if (needsAdmin && !isAdmin)
            return NeedAdminResult("Seçili modülü geri alma");

        var existingBackup = _backups.FindLatestEntriesForModule(moduleId, out _);
        if (existingBackup is not null)
            return _backups.RestoreBackup(existingBackup, isAdmin);

        return moduleId switch
        {
            ModWinGamePrioNet => RevertWinGamePrioNetDefault(),
            ModNvmeApst => RevertNvmeApstDefault(hw),
            ModUsbSelectiveSuspend => RevertUsbSelectiveSuspendDefault(hw),
            ModHybridCpuEpp => RevertHybridCpuEppDefault(hw),
            ModHybridGpuRouting => RevertHybridGpuRoutingDefault(hw),
            ModGameModeDvr => RevertGameModeDvrDefault(),
            ModAudioPureStereo => RevertAudioPureStereoDefault(),
            _ => new OperationResult(false, "Bilinmeyen optimizasyon modülü.")
        };
    }

    public string BuildDiagnosticMarkdownReport(HardwareSnapshot hw, IReadOnlyList<OptimizationModuleStatus> modules)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# TrueTick Sistem Teşhis Raporu (v1.0.0-beta)");
        sb.AppendLine($"- **Tarama Zamanı:** {hw.ScannedAt:dd.MM.yyyy HH:mm:ss} ({hw.ScanElapsedMs} ms)");
        sb.AppendLine($"- **İşletim Sistemi:** {hw.OsInfo.WindowsVersionLabel} | Çalışma Süresi: `{hw.OsInfo.UptimeFormatted}`");
        sb.AppendLine($"- **Cihaz Tipi:** {hw.DeviceTypeLabel}");
        sb.AppendLine($"- **İşlemci:** {hw.CpuName} (`{hw.TopologyLabel}`, {hw.PhysicalCores}C/{hw.LogicalProcessors}T)");
        sb.AppendLine($"- **Bellek (RAM):** {hw.Memory.CapacityDisplay} (Kullanılan: {hw.Memory.UsedGb:0.#} GB / %{hw.Memory.UsedPercent}) — {hw.Memory.SpeedAndSlotSummary}");
        sb.AppendLine($"- **Ekran Kartı:** {hw.GpuTopologyBadge} — {string.Join(" + ", hw.GpuDevices.Select(g => g.Summary))}");
        sb.AppendLine($"- **Depolama (C:):** {hw.StorageC.ModelName} (`{hw.StorageC.InterfaceType}`) — {hw.StorageC.FreeGb:0.#} / {hw.StorageC.TotalGb:0.#} GB boş (%{hw.StorageC.UsedPercent} dolu)");
        sb.AppendLine($"- **Ağ & Başlangıç:** {hw.Network.ConnectionType} (`{hw.Network.LinkSpeedLabel}`) | Etkin Başlangıç Uygulaması: `{hw.StartupAppCount}`");
        sb.AppendLine($"- **Aktif Güç Planı:** {hw.ActivePowerSchemeName} (`{hw.ActivePowerSchemeGuid}`)");
        sb.AppendLine($"- **Güvenlik (Tanı):** BitLocker `C:` = `{hw.BitLockerStatus}` | Bellek Bütünlüğü (`HVCI`) = `{hw.HvciStatus}`");
        sb.AppendLine();
        sb.AppendLine("## Ekranlar");
        foreach (var d in hw.Displays)
            sb.AppendLine($"- `{d.FriendlyName}`: `{d.ModeSummary}` — {d.MaxNote}");

        sb.AppendLine();
        sb.AppendLine("## Optimizasyon Durumu");
        foreach (var m in modules)
        {
            sb.AppendLine($"- **{m.Title}** — `{m.StateLabel}`");
            foreach (var row in m.DiffRows)
                sb.AppendLine($"  - `{row.Label}`: `{row.CurrentValue}` -> `{row.TargetValue}` (`{row.SourcePath}`)");
        }
        return SanitizeReportPrivacy(sb.ToString());
    }

    internal static string SanitizeReportPrivacy(
        string text,
        string? userProfileOverride = null,
        string? userNameOverride = null,
        string? machineNameOverride = null)
    {
        if (string.IsNullOrEmpty(text)) return text;

        string userProfile = userProfileOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(userProfile))
            text = text.Replace(userProfile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);

        text = Regex.Replace(text, @"[A-Za-z]:\\Users\\[^\\\r\n`""]+", "%USERPROFILE%", RegexOptions.IgnoreCase);

        string userName = userNameOverride ?? Environment.UserName;
        if (!string.IsNullOrWhiteSpace(userName) && userName.Length >= 3)
            text = Regex.Replace(text, $@"\b{Regex.Escape(userName)}\b", "<USER>", RegexOptions.IgnoreCase);

        string machine = machineNameOverride ?? Environment.MachineName;
        if (!string.IsNullOrWhiteSpace(machine) && machine.Length >= 3)
            text = Regex.Replace(text, $@"\b{Regex.Escape(machine)}\b", "<HOST>", RegexOptions.IgnoreCase);

        return text;
    }

    // =========================================================================
    // 1. Oyun Tepkisi & Ağ Zamanlayıcısı (Admin)
    // =========================================================================
    private OptimizationModuleStatus InspectWinGamePrioNet()
    {
        const string prioKey = @"SYSTEM\CurrentControlSet\Control\PriorityControl";
        const string mmcssKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
        const string gamesKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games";

        int? w32 = ReadDword(RegistryHive.LocalMachine, prioKey, "Win32PrioritySeparation");
        int? resp = ReadDword(RegistryHive.LocalMachine, mmcssKey, "SystemResponsiveness");
        int? net = ReadDword(RegistryHive.LocalMachine, mmcssKey, "NetworkThrottlingIndex");
        string? lat = ReadString(RegistryHive.LocalMachine, gamesKey, "Latency Sensitive");

        bool optimal = (w32 == 38) && (resp == 10) && (net == 10)
            && string.Equals(lat, "True", StringComparison.OrdinalIgnoreCase);

        var rows = new List<SettingDiffRow>
        {
            new("Win32PrioritySeparation", FormatOpt(w32), "38 (0x26)", $@"HKLM\{prioKey}"),
            new("SystemResponsiveness", FormatOpt(resp), "10", $@"HKLM\{mmcssKey}"),
            new("NetworkThrottlingIndex", FormatOpt(net), "10", $@"HKLM\{mmcssKey}"),
            new("Latency Sensitive", lat ?? "(Yok)", "True", $@"HKLM\{gamesKey}")
        };

        return new OptimizationModuleStatus(
            Id: ModWinGamePrioNet,
            Title: "Oyun Tepkisi & Ağ Zamanlayıcısı",
            ShortSummary: "Ön plan kuantumu (0x26) ve MMCSS oyun/ağ gecikme önceliği.",
            EngineeringNote: "Kısa değişken kuantum ve MMCSS düşük gecikme profili, oyun iş parçacıklarının arka plan görevleri tarafından ertelenmesini azaltır.",
            RequiresAdmin: true,
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? "Optimal" : "İyileştirilebilir",
            DiffRows: rows,
            AffectedItems: Array.Empty<string>());
    }

    private OperationResult ApplyWinGamePrioNet(bool saveBackup, out OptimizationBackup? captured)
    {
        const string prioKey = @"SYSTEM\CurrentControlSet\Control\PriorityControl";
        const string mmcssKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
        const string gamesKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games";

        var entries = new List<RegistryBackupEntry>();
        bool chW32 = ReadDword(RegistryHive.LocalMachine, prioKey, "Win32PrioritySeparation") != 38;
        bool chResp = ReadDword(RegistryHive.LocalMachine, mmcssKey, "SystemResponsiveness") != 10;
        bool chNet = ReadDword(RegistryHive.LocalMachine, mmcssKey, "NetworkThrottlingIndex") != 10;
        bool chLat = !string.Equals(ReadString(RegistryHive.LocalMachine, gamesKey, "Latency Sensitive"), "True", StringComparison.OrdinalIgnoreCase);

        if (chW32) entries.Add(BackupManager.CaptureRegistryValue("HKLM", prioKey, "Win32PrioritySeparation"));
        if (chResp) entries.Add(BackupManager.CaptureRegistryValue("HKLM", mmcssKey, "SystemResponsiveness"));
        if (chNet) entries.Add(BackupManager.CaptureRegistryValue("HKLM", mmcssKey, "NetworkThrottlingIndex"));
        if (chLat) entries.Add(BackupManager.CaptureRegistryValue("HKLM", gamesKey, "Latency Sensitive"));

        if (entries.Count == 0)
        {
            captured = null;
            return new OperationResult(true, "Oyun Tepkisi & Ağ Zamanlayıcısı zaten optimal.");
        }

        captured = new OptimizationBackup
        {
            ModuleId = ModWinGamePrioNet,
            ModuleTitle = "Oyun Tepkisi & Ağ Zamanlayıcısı",
            RequiresAdmin = true,
            RegistryEntries = entries
        };
        TagSourceModule(captured, ModWinGamePrioNet);

        try
        {
            string? bk = saveBackup ? _backups.SaveBackup(captured) : null;
            if (chW32) WriteDword(RegistryHive.LocalMachine, prioKey, "Win32PrioritySeparation", 38);
            if (chResp) WriteDword(RegistryHive.LocalMachine, mmcssKey, "SystemResponsiveness", 10);
            if (chNet) WriteDword(RegistryHive.LocalMachine, mmcssKey, "NetworkThrottlingIndex", 10);
            if (chLat) WriteString(RegistryHive.LocalMachine, gamesKey, "Latency Sensitive", "True");
            return new OperationResult(true, $"Oyun Tepkisi & Ağ Zamanlayıcısı uygulandı ({entries.Count} kayıt) • Yedek kaydedildi.", BackupFilePath: bk);
        }
        catch (UnauthorizedAccessException)
        {
            return NeedAdminResult("Oyun Tepkisi & Ağ Zamanlayıcısı");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, $"Hata: {ex.Message}");
        }
    }

    private static OperationResult RevertWinGamePrioNetDefault()
    {
        try
        {
            WriteDword(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 2);
            WriteDword(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "SystemResponsiveness", 20);
            WriteDword(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "NetworkThrottlingIndex", 10);
            WriteString(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "Latency Sensitive", "False");
            return new OperationResult(true, "Oyun Tepkisi & Ağ Zamanlayıcısı varsayılana döndürüldü.");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, $"Geri alma hatası: {ex.Message}");
        }
    }

    // =========================================================================
    // 2. NVMe SSD Gecikme Koruması (Admin — powercfg AC)
    // =========================================================================
    private OptimizationModuleStatus InspectNvmeApst(HardwareSnapshot hw)
    {
        string sch = hw.ActivePowerSchemeGuid;
        if (!BackupManager.IsValidGuid(sch))
        {
            return new OptimizationModuleStatus(
                ModNvmeApst, "NVMe SSD Gecikme Koruması",
                "Aktif güç planı tespit edilemedi.",
                "Prizde NVMe APST uyku eşiklerini 0 ms yapmak oyun içi doku ve harita yükleme takılmalarını önler.",
                true, ModuleState.NotApplicable, "Uygulanamaz",
                Array.Empty<SettingDiffRow>(), Array.Empty<string>());
        }

        int? idle = ReadPowerCfgAcIndex(sch, SubGroupDisk, SettingNvmeIdleTimeout);
        int? pri = ReadPowerCfgAcIndex(sch, SubGroupDisk, SettingNvmePriLat);
        int? sec = ReadPowerCfgAcIndex(sch, SubGroupDisk, SettingNvmeSecLat);

        if (idle is null && pri is null && sec is null)
        {
            return new OptimizationModuleStatus(
                ModNvmeApst, "NVMe SSD Gecikme Koruması",
                "Bu güç planında NVMe APST parametreleri okunamadı.",
                "Prizde NVMe APST uyku eşiklerini 0 ms yapmak oyun içi doku ve harita yükleme takılmalarını önler.",
                true, ModuleState.NotApplicable, "Uygulanamaz",
                Array.Empty<SettingDiffRow>(), Array.Empty<string>());
        }

        bool optimal = IsNvmeApstOptimal(idle, pri, sec);
        var rows = new List<SettingDiffRow>
        {
            new("Primary NVMe Idle Timeout (AC)", FormatMs(idle), "0 ms", $"powercfg {SubGroupDisk}\\{SettingNvmeIdleTimeout}"),
            new("Primary Latency Tolerance (AC)", FormatMs(pri), "0 ms", $"powercfg {SubGroupDisk}\\{SettingNvmePriLat}"),
            new("Secondary Latency Tolerance (AC)", FormatMs(sec), "0 ms", $"powercfg {SubGroupDisk}\\{SettingNvmeSecLat}")
        };

        return new OptimizationModuleStatus(
            Id: ModNvmeApst,
            Title: "NVMe SSD Gecikme Koruması",
            ShortSummary: "Prizde (AC) NVMe APST uyku gecikmesini 0 ms'ye sabitler.",
            EngineeringNote: "Oyun içi harita ve shader akışında NVMe denetleyicisinin düşük güç durumundan (APST) uyanma gecikmesini ortadan kaldırır.",
            RequiresAdmin: true,
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? "Optimal" : "İyileştirilebilir",
            DiffRows: rows,
            AffectedItems: new[] { $"Aktif güç planı: {hw.ActivePowerSchemeName} ({sch})" });
    }

    internal static bool IsNvmeApstOptimal(int? idle, int? pri, int? sec) =>
        (!idle.HasValue || idle.Value == 0)
        && (!pri.HasValue || pri.Value == 0)
        && (!sec.HasValue || sec.Value == 0);

    private OperationResult ApplyNvmeApst(HardwareSnapshot hw, bool saveBackup, out OptimizationBackup? captured)
    {
        captured = null;
        string sch = hw.ActivePowerSchemeGuid;
        if (!BackupManager.IsValidGuid(sch))
            return new OperationResult(false, "Aktif güç planı okunamadı.");

        int? pIdle = ReadPowerCfgAcIndex(sch, SubGroupDisk, SettingNvmeIdleTimeout);
        int? pPri = ReadPowerCfgAcIndex(sch, SubGroupDisk, SettingNvmePriLat);
        int? pSec = ReadPowerCfgAcIndex(sch, SubGroupDisk, SettingNvmeSecLat);

        var pEntries = new List<PowerCfgBackupEntry>();
        if (pIdle.HasValue && pIdle.Value != 0) pEntries.Add(new() { SchemeGuid = sch, SubGroupGuid = SubGroupDisk, SettingGuid = SettingNvmeIdleTimeout, Label = "NVMe Idle Timeout (AC)", AcValueIndex = pIdle.Value });
        if (pPri.HasValue && pPri.Value != 0) pEntries.Add(new() { SchemeGuid = sch, SubGroupGuid = SubGroupDisk, SettingGuid = SettingNvmePriLat, Label = "NVMe Primary Latency (AC)", AcValueIndex = pPri.Value });
        if (pSec.HasValue && pSec.Value != 0) pEntries.Add(new() { SchemeGuid = sch, SubGroupGuid = SubGroupDisk, SettingGuid = SettingNvmeSecLat, Label = "NVMe Secondary Latency (AC)", AcValueIndex = pSec.Value });

        if (pEntries.Count == 0)
            return new OperationResult(true, "NVMe APST ayarları zaten 0 ms.");

        captured = new OptimizationBackup
        {
            ModuleId = ModNvmeApst,
            ModuleTitle = "NVMe SSD Gecikme Koruması",
            RequiresAdmin = true,
            PowerCfgEntries = pEntries
        };
        TagSourceModule(captured, ModNvmeApst);

        string? bk = saveBackup ? _backups.SaveBackup(captured) : null;
        int rcSum = 0;
        foreach (var pe in pEntries)
            rcSum |= BackupManager.RunPowerCfg($"/setacvalueindex {sch} {pe.SubGroupGuid} {pe.SettingGuid} 0").ExitCode;
        rcSum |= BackupManager.RunPowerCfg($"/setactive {sch}").ExitCode;

        if (rcSum != 0)
            return NeedAdminResult("NVMe SSD Gecikme Koruması");

        return new OperationResult(true, "NVMe Güç Koruması uygulandı • Yedek kaydedildi.", BackupFilePath: bk);
    }

    private static OperationResult RevertNvmeApstDefault(HardwareSnapshot hw)
    {
        string sch = hw.ActivePowerSchemeGuid;
        if (!BackupManager.IsValidGuid(sch))
            return new OperationResult(false, "Aktif güç planı okunamadı.");

        BackupManager.RunPowerCfg($"/setacvalueindex {sch} {SubGroupDisk} {SettingNvmeIdleTimeout} 100");
        BackupManager.RunPowerCfg($"/setacvalueindex {sch} {SubGroupDisk} {SettingNvmePriLat} 50");
        BackupManager.RunPowerCfg($"/setacvalueindex {sch} {SubGroupDisk} {SettingNvmeSecLat} 100");
        BackupManager.RunPowerCfg($"/setactive {sch}");
        return new OperationResult(true, "NVMe APST (AC) varsayılan gecikme değerlerine döndürüldü.");
    }

    // =========================================================================
    // 3. USB Çevre Birimi Güç Koruması (Admin — powercfg AC)
    // =========================================================================
    private OptimizationModuleStatus InspectUsbSelectiveSuspend(HardwareSnapshot hw)
    {
        string sch = hw.ActivePowerSchemeGuid;
        if (!BackupManager.IsValidGuid(sch))
        {
            return new OptimizationModuleStatus(
                ModUsbSelectiveSuspend, "USB Çevre Birimi Güç Koruması",
                "Aktif güç planı okunamadı.",
                "USB seçici askıya almayı prizde kapatmak yüksek Hz fare, klavye ve alıcıların mikro uykuya geçmesini engeller.",
                true, ModuleState.NotApplicable, "Uygulanamaz",
                Array.Empty<SettingDiffRow>(), Array.Empty<string>());
        }

        int? acVal = ReadPowerCfgAcIndex(sch, SubGroupUsb, SettingUsbSuspend);
        if (acVal is null)
        {
            return new OptimizationModuleStatus(
                ModUsbSelectiveSuspend, "USB Çevre Birimi Güç Koruması",
                "Bu güç planında USB Seçici Askıya Alma ayarı okunamadı.",
                "USB seçici askıya almayı prizde kapatmak yüksek Hz fare, klavye ve alıcıların mikro uykuya geçmesini engeller.",
                true, ModuleState.NotApplicable, "Uygulanamaz",
                Array.Empty<SettingDiffRow>(), Array.Empty<string>());
        }
        bool optimal = acVal == 0;

        var rows = new List<SettingDiffRow>
        {
            new("USB Selective Suspend (AC)", acVal == 0 ? "0 (Kapalı)" : acVal == 1 ? "1 (Etkin)" : "—", "0 (Kapalı)", $"powercfg {SubGroupUsb}\\{SettingUsbSuspend}")
        };

        return new OptimizationModuleStatus(
            Id: ModUsbSelectiveSuspend,
            Title: "USB Çevre Birimi Güç Koruması",
            ShortSummary: "Prizde (AC) USB Seçici Askıya Alma özelliğini kapatır.",
            EngineeringNote: "1000+ Hz kablosuz fare alıcıları, mekanik klavyeler ve ses kartlarında USB portunun güç tasarrufu kaynaklı mikro gecikmesini engeller.",
            RequiresAdmin: true,
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? "Optimal" : "İyileştirilebilir",
            DiffRows: rows,
            AffectedItems: new[] { $"Aktif güç planı: {hw.ActivePowerSchemeName} ({sch})" });
    }

    private OperationResult ApplyUsbSelectiveSuspend(HardwareSnapshot hw, bool saveBackup, out OptimizationBackup? captured)
    {
        captured = null;
        string sch = hw.ActivePowerSchemeGuid;
        if (!BackupManager.IsValidGuid(sch))
            return new OperationResult(false, "Aktif güç planı okunamadı.");

        int? prevOpt = ReadPowerCfgAcIndex(sch, SubGroupUsb, SettingUsbSuspend);
        if (prevOpt == 0)
            return new OperationResult(true, "USB Seçici Askıya Alma (AC) zaten kapalı.");

        int prev = prevOpt ?? 1;
        captured = new OptimizationBackup
        {
            ModuleId = ModUsbSelectiveSuspend,
            ModuleTitle = "USB Çevre Birimi Güç Koruması",
            RequiresAdmin = true,
            PowerCfgEntries = new List<PowerCfgBackupEntry>
            {
                new() { SchemeGuid = sch, SubGroupGuid = SubGroupUsb, SettingGuid = SettingUsbSuspend, Label = "USB Selective Suspend (AC)", AcValueIndex = prev, SourceModuleId = ModUsbSelectiveSuspend }
            }
        };

        string? bk = saveBackup ? _backups.SaveBackup(captured) : null;
        var (r1, _) = BackupManager.RunPowerCfg($"/setacvalueindex {sch} {SubGroupUsb} {SettingUsbSuspend} 0");
        var (r2, _) = BackupManager.RunPowerCfg($"/setactive {sch}");
        if (r1 != 0 || r2 != 0)
            return NeedAdminResult("USB Çevre Birimi Güç Koruması");

        return new OperationResult(true, "USB Güç Koruması uygulandı • Yedek kaydedildi.", BackupFilePath: bk);
    }

    private static OperationResult RevertUsbSelectiveSuspendDefault(HardwareSnapshot hw)
    {
        string sch = hw.ActivePowerSchemeGuid;
        if (!BackupManager.IsValidGuid(sch))
            return new OperationResult(false, "Aktif güç planı okunamadı.");

        BackupManager.RunPowerCfg($"/setacvalueindex {sch} {SubGroupUsb} {SettingUsbSuspend} 1");
        BackupManager.RunPowerCfg($"/setactive {sch}");
        return new OperationResult(true, "USB Seçici Askıya Alma (AC) varsayılana (Etkin) döndürüldü.");
    }

    // =========================================================================
    // 4. Hibrit İşlemci (P-Core / E-Core) Dengesi (Admin — Yalnızca Hibrit CPU)
    // =========================================================================
    private OptimizationModuleStatus InspectHybridCpuEpp(HardwareSnapshot hw)
    {
        if (!hw.IsHetero)
            return EvaluateHybridCpuStatus(hw, null, null);

        string sch = hw.ActivePowerSchemeGuid;
        int? epp0 = BackupManager.IsValidGuid(sch) ? ReadPowerCfgAcIndex(sch, SubGroupProc, SettingPerfEpp0) : null;
        int? epp1 = BackupManager.IsValidGuid(sch) ? ReadPowerCfgAcIndex(sch, SubGroupProc, SettingPerfEpp1) : null;
        return EvaluateHybridCpuStatus(hw, epp0, epp1);
    }

    internal static OptimizationModuleStatus EvaluateHybridCpuStatus(HardwareSnapshot hw, int? epp0, int? epp1)
    {
        if (!hw.IsHetero)
        {
            return new OptimizationModuleStatus(
                Id: ModHybridCpuEpp,
                Title: "Hibrit İşlemci (P-Core / E-Core) Dengesi",
                ShortSummary: "Homojen işlemcide çekirdek sınıfı ayrımı uygulanmaz.",
                EngineeringNote: "Tüm çekirdekleri aynı sınıfta olan (homojen) işlemcilerde heterojen EPP ayrımı tanımlı değildir.",
                RequiresAdmin: true,
                State: ModuleState.NotApplicable,
                StateLabel: "Uygulanamaz",
                DiffRows: Array.Empty<SettingDiffRow>(),
                AffectedItems: new[] { $"Tespit edilen CPU: {hw.CpuName} (Homojen)" },
                AutoRecommended: false);
        }

        // Güvenlik kuralı: Aktif güç planında hem PERFEPP hem PERFEPP1 birlikte okunabilmeli
        if (epp0 is null || epp1 is null)
        {
            return new OptimizationModuleStatus(
                Id: ModHybridCpuEpp,
                Title: "Hibrit İşlemci (P-Core / E-Core) Dengesi",
                ShortSummary: "Aktif güç planında PERFEPP ve PERFEPP1 birlikte desteklenmiyor.",
                EngineeringNote: "Çekirdek sınıfı ayrımının güvenli çalışması için hem PERFEPP hem PERFEPP1 okunabilir olmalıdır; aksi durumda tüm çekirdekleri kısma riskine karşı modül devre dışı bırakılır.",
                RequiresAdmin: true,
                State: ModuleState.NotApplicable,
                StateLabel: "Uygulanamaz",
                DiffRows: Array.Empty<SettingDiffRow>(),
                AffectedItems: new[] { $"PERFEPP={FormatPct(epp0)}, PERFEPP1={FormatPct(epp1)}" },
                AutoRecommended: false);
        }

        bool optimal = epp0 == 60 && epp1 == 20;
        bool isThreePlusTier = hw.EfficiencyClassCount >= 3;
        string? conflictWarning = isThreePlusTier
            ? $"{hw.EfficiencyClassCount} katmanlı hibrit mimari tespit edildi (ör. P/E/LP-E): OEM sınıf eşlemesi farklılık gösterebileceği için Önerilenler paketinden hariç tutuldu."
            : null;

        var rows = new List<SettingDiffRow>
        {
            new("PERFEPP1 (P-Core / Sınıf 1 AC)", FormatPct(epp1), "20%", $"powercfg {SubGroupProc}\\{SettingPerfEpp1}"),
            new("PERFEPP (E-Core / Sınıf 0 AC)", FormatPct(epp0), "60%", $"powercfg {SubGroupProc}\\{SettingPerfEpp0}")
        };

        return new OptimizationModuleStatus(
            Id: ModHybridCpuEpp,
            Title: "Hibrit İşlemci (P-Core / E-Core) Dengesi",
            ShortSummary: "P-Core yüksek tepki (%20 EPP), E-Core serin verimlilik (%60 EPP).",
            EngineeringNote: "P-çekirdeklerini düşük EPP (%20) ile oyun yükünde hazır tutarken, E-çekirdeklerini (%60) arka plan işlerinde serin ve sessiz çalıştırır.",
            RequiresAdmin: true,
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? "Optimal" : "İyileştirilebilir",
            DiffRows: rows,
            AffectedItems: new[] { $"P-Core: {hw.PerformanceLogicalCount} izlek ({hw.PerformanceMaskHex}) • E/Diğer: {hw.EfficiencyLogicalCount} izlek ({hw.EfficiencyMaskHex}) • Sınıf: {hw.EfficiencyClassCount}" },
            AutoRecommended: !isThreePlusTier,
            ConflictWarning: conflictWarning);
    }

    private OperationResult ApplyHybridCpuEpp(HardwareSnapshot hw, bool saveBackup, out OptimizationBackup? captured)
    {
        captured = null;
        if (!hw.IsHetero)
            return new OperationResult(false, "Homojen işlemcide bu modül uygulanmaz.");

        string sch = hw.ActivePowerSchemeGuid;
        if (!BackupManager.IsValidGuid(sch))
            return new OperationResult(false, "Aktif güç planı okunamadı.");

        int? prev0Opt = ReadPowerCfgAcIndex(sch, SubGroupProc, SettingPerfEpp0);
        int? prev1Opt = ReadPowerCfgAcIndex(sch, SubGroupProc, SettingPerfEpp1);
        if (prev0Opt is null || prev1Opt is null)
            return new OperationResult(false, "Aktif güç planında PERFEPP ve PERFEPP1 birlikte okunamadı; işlem güvenlik amacıyla iptal edildi.");

        var pEntries = new List<PowerCfgBackupEntry>();
        if (prev0Opt != 60) pEntries.Add(new() { SchemeGuid = sch, SubGroupGuid = SubGroupProc, SettingGuid = SettingPerfEpp0, Label = "PERFEPP (E-Core AC)", AcValueIndex = prev0Opt.Value, SourceModuleId = ModHybridCpuEpp });
        if (prev1Opt != 20) pEntries.Add(new() { SchemeGuid = sch, SubGroupGuid = SubGroupProc, SettingGuid = SettingPerfEpp1, Label = "PERFEPP1 (P-Core AC)", AcValueIndex = prev1Opt.Value, SourceModuleId = ModHybridCpuEpp });

        if (pEntries.Count == 0)
            return new OperationResult(true, "Hibrit işlemci EPP dengesi zaten optimal.");

        captured = new OptimizationBackup
        {
            ModuleId = ModHybridCpuEpp,
            ModuleTitle = "Hibrit İşlemci (P-Core / E-Core) Dengesi",
            RequiresAdmin = true,
            PowerCfgEntries = pEntries
        };

        string? bk = saveBackup ? _backups.SaveBackup(captured) : null;
        int rcSum = 0;
        if (prev0Opt != 60) rcSum |= BackupManager.RunPowerCfg($"/setacvalueindex {sch} {SubGroupProc} {SettingPerfEpp0} 60").ExitCode;
        if (prev1Opt != 20) rcSum |= BackupManager.RunPowerCfg($"/setacvalueindex {sch} {SubGroupProc} {SettingPerfEpp1} 20").ExitCode;
        rcSum |= BackupManager.RunPowerCfg($"/setactive {sch}").ExitCode;
        if (rcSum != 0)
            return NeedAdminResult("Hibrit İşlemci Dengesi");

        return new OperationResult(true, "Hibrit İşlemci EPP Dengesi uygulandı • Yedek kaydedildi.", BackupFilePath: bk);
    }

    private static OperationResult RevertHybridCpuEppDefault(HardwareSnapshot hw)
    {
        string sch = hw.ActivePowerSchemeGuid;
        if (!BackupManager.IsValidGuid(sch))
            return new OperationResult(false, "Aktif güç planı okunamadı.");

        BackupManager.RunPowerCfg($"/setacvalueindex {sch} {SubGroupProc} {SettingPerfEpp0} 50");
        BackupManager.RunPowerCfg($"/setacvalueindex {sch} {SubGroupProc} {SettingPerfEpp1} 50");
        BackupManager.RunPowerCfg($"/setactive {sch}");
        return new OperationResult(true, "Hibrit işlemci EPP değerleri varsayılana (%50 / %50) döndürüldü.");
    }

    // =========================================================================
    // 5. Çift GPU Uygulama Yönlendirmesi (Standart — Yalnızca Çift GPU)
    // =========================================================================
    private OptimizationModuleStatus InspectHybridGpuRouting(HardwareSnapshot hw)
    {
        if (!hw.IsHybridGpu)
        {
            return new OptimizationModuleStatus(
                Id: ModHybridGpuRouting,
                Title: "Çift GPU Uygulama Yönlendirmesi",
                ShortSummary: "Tek ekran kartlı sistemde gerekmez.",
                EngineeringNote: "Yalnızca dahili + harici ekran kartı bulunan hibrit sistemlerde arka plan tarayıcı/sohbet uygulamalarının dGPU uyandırmasını önler.",
                RequiresAdmin: false,
                State: ModuleState.NotApplicable,
                StateLabel: "Uygulanamaz",
                DiffRows: Array.Empty<SettingDiffRow>(),
                AffectedItems: hw.Gpus);
        }

        var targets = DiscoverBackgroundGpuTargets();
        if (targets.Count == 0)
        {
            return new OptimizationModuleStatus(
                ModHybridGpuRouting, "Çift GPU Uygulama Yönlendirmesi",
                "Hedeflenen arka plan uygulamalarından kurulu olan bulunamadı.",
                "Kurulu arka plan uygulamalarını dahili GPU'ya (GpuPreference=1) yönlendirir.",
                false, ModuleState.NotApplicable, "Uygulanamaz",
                Array.Empty<SettingDiffRow>(), Array.Empty<string>());
        }

        var fileNameCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in targets)
        {
            if (t.Contains('\\'))
            {
                string fn = Path.GetFileName(t);
                fileNameCounts[fn] = fileNameCounts.TryGetValue(fn, out int c) ? c + 1 : 1;
            }
        }

        int matched = 0;
        var rows = new List<SettingDiffRow>();
        var displayAffected = new List<string>(targets.Count);
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences", writable: false);
        foreach (var t in targets)
        {
            string? val = key?.GetValue(t)?.ToString();
            bool ok = string.Equals(val, "GpuPreference=1;", StringComparison.OrdinalIgnoreCase);
            if (ok) matched++;

            string label = BackupManager.FormatReadableEntryLabel(t, fileNameCounts);
            rows.Add(new SettingDiffRow(label, string.IsNullOrWhiteSpace(val) ? "(Varsayılan)" : val, "GpuPreference=1;", @"HKCU\Software\Microsoft\DirectX\UserGpuPreferences"));
            displayAffected.Add(BackupManager.SanitizeProfilePath(t));
        }

        bool optimal = matched == targets.Count;
        return new OptimizationModuleStatus(
            Id: ModHybridGpuRouting,
            Title: "Çift GPU Uygulama Yönlendirmesi",
            ShortSummary: $"{matched} / {targets.Count} kurulu arka plan uygulaması dahili GPU'ya sabitli.",
            EngineeringNote: "Chromium/Electron tabanlı uygulamaların harici ekran kartını (dGPU) uyandırıp VRAM ve güç tüketmesini engeller.",
            RequiresAdmin: false,
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? "Optimal" : "İyileştirilebilir",
            DiffRows: rows,
            AffectedItems: displayAffected);
    }

    private OperationResult ApplyHybridGpuRouting(HardwareSnapshot hw, bool saveBackup, out OptimizationBackup? captured)
    {
        captured = null;
        if (!hw.IsHybridGpu)
            return new OperationResult(false, "Tek ekran kartlı sistemde gerekmez.");

        var targets = DiscoverBackgroundGpuTargets();
        if (targets.Count == 0)
            return new OperationResult(false, "Kurulu hedef uygulama bulunamadı.");

        const string subKey = @"Software\Microsoft\DirectX\UserGpuPreferences";
        var toChange = new List<string>();
        var entries = new List<RegistryBackupEntry>();

        using (var readKey = Registry.CurrentUser.OpenSubKey(subKey, writable: false))
        {
            foreach (string t in targets)
            {
                string? curVal = readKey?.GetValue(t)?.ToString();
                if (!string.Equals(curVal, "GpuPreference=1;", StringComparison.OrdinalIgnoreCase))
                {
                    toChange.Add(t);
                    entries.Add(BackupManager.CaptureRegistryValue("HKCU", subKey, t));
                }
            }
        }

        if (toChange.Count == 0)
            return new OperationResult(true, "Tüm kurulu arka plan uygulamaları zaten dahili GPU'ya yönlendirilmiş.");

        captured = new OptimizationBackup
        {
            ModuleId = ModHybridGpuRouting,
            ModuleTitle = "Çift GPU Uygulama Yönlendirmesi",
            RequiresAdmin = false,
            RegistryEntries = entries
        };
        TagSourceModule(captured, ModHybridGpuRouting);

        try
        {
            string? bk = saveBackup ? _backups.SaveBackup(captured) : null;
            using var key = Registry.CurrentUser.CreateSubKey(subKey, writable: true);
            if (key is null) return new OperationResult(false, "UserGpuPreferences anahtarı açılamadı.");

            foreach (string t in toChange)
                key.SetValue(t, "GpuPreference=1;", RegistryValueKind.String);

            return new OperationResult(true, $"{toChange.Count} uygulama dahili GPU'ya yönlendirildi • Yedek kaydedildi.", BackupFilePath: bk);
        }
        catch (Exception ex)
        {
            return new OperationResult(false, $"Hata: {ex.Message}");
        }
    }

    private static OperationResult RevertHybridGpuRoutingDefault(HardwareSnapshot hw)
    {
        if (!hw.IsHybridGpu)
            return new OperationResult(false, "Tek ekran kartlı sistemde gerekmez.");

        var targets = DiscoverBackgroundGpuTargets();
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences", writable: true);
        if (key is not null)
        {
            foreach (string t in targets)
                key.DeleteValue(t, throwOnMissingValue: false);
        }
        return new OperationResult(true, "Arka plan uygulamalarının dahili GPU yönlendirmesi kaldırıldı.");
    }

    // =========================================================================
    // 6. Oyun Modu & Arka Plan Kayıt Temizliği (Standart — HKCU)
    // =========================================================================
    private OptimizationModuleStatus InspectGameModeDvr()
    {
        const string k1 = @"Software\Microsoft\GameBar";
        const string k2 = @"Software\Microsoft\Windows\CurrentVersion\GameDVR";
        const string k3 = @"System\GameConfigStore";

        int? gm = ReadDword(RegistryHive.CurrentUser, k1, "AutoGameModeEnabled");
        int? cap = ReadDword(RegistryHive.CurrentUser, k2, "AppCaptureEnabled");
        int? dvr = ReadDword(RegistryHive.CurrentUser, k3, "GameDVR_Enabled");

        bool optimal = gm == 1 && cap == 0 && dvr == 0;
        var rows = new List<SettingDiffRow>
        {
            new("AutoGameModeEnabled", FormatOpt(gm), "1", $@"HKCU\{k1}"),
            new("AppCaptureEnabled", FormatOpt(cap), "0", $@"HKCU\{k2}"),
            new("GameDVR_Enabled", FormatOpt(dvr), "0", $@"HKCU\{k3}")
        };

        return new OptimizationModuleStatus(
            Id: ModGameModeDvr,
            Title: "Oyun Modu & Arka Plan Kayıt Temizliği",
            ShortSummary: "Windows Oyun Modu açık, Xbox GameDVR arka plan yakalaması kapalı.",
            EngineeringNote: "Oyun içi odak önceliğini korurken DWM üzerinde sürekli arka plan video tamponu tutan GameDVR kancasını kapatır.",
            RequiresAdmin: false,
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? "Optimal" : "İyileştirilebilir",
            DiffRows: rows,
            AffectedItems: Array.Empty<string>());
    }

    private OperationResult ApplyGameModeDvr(bool saveBackup, out OptimizationBackup? captured)
    {
        const string k1 = @"Software\Microsoft\GameBar";
        const string k2 = @"Software\Microsoft\Windows\CurrentVersion\GameDVR";
        const string k3 = @"System\GameConfigStore";

        bool c1 = ReadDword(RegistryHive.CurrentUser, k1, "AutoGameModeEnabled") != 1;
        bool c2 = ReadDword(RegistryHive.CurrentUser, k2, "AppCaptureEnabled") != 0;
        bool c3 = ReadDword(RegistryHive.CurrentUser, k3, "GameDVR_Enabled") != 0;

        var entries = new List<RegistryBackupEntry>();
        if (c1) entries.Add(BackupManager.CaptureRegistryValue("HKCU", k1, "AutoGameModeEnabled"));
        if (c2) entries.Add(BackupManager.CaptureRegistryValue("HKCU", k2, "AppCaptureEnabled"));
        if (c3) entries.Add(BackupManager.CaptureRegistryValue("HKCU", k3, "GameDVR_Enabled"));

        if (entries.Count == 0)
        {
            captured = null;
            return new OperationResult(true, "Oyun Modu & GameDVR zaten optimal.");
        }

        captured = new OptimizationBackup
        {
            ModuleId = ModGameModeDvr,
            ModuleTitle = "Oyun Modu & Arka Plan Kayıt Temizliği",
            RequiresAdmin = false,
            RegistryEntries = entries
        };
        TagSourceModule(captured, ModGameModeDvr);

        try
        {
            string? bk = saveBackup ? _backups.SaveBackup(captured) : null;
            if (c1) WriteDword(RegistryHive.CurrentUser, k1, "AutoGameModeEnabled", 1);
            if (c2) WriteDword(RegistryHive.CurrentUser, k2, "AppCaptureEnabled", 0);
            if (c3) WriteDword(RegistryHive.CurrentUser, k3, "GameDVR_Enabled", 0);
            return new OperationResult(true, "Oyun Modu & GameDVR ayarı uygulandı • Yedek kaydedildi.", BackupFilePath: bk);
        }
        catch (Exception ex)
        {
            return new OperationResult(false, $"Hata: {ex.Message}");
        }
    }

    private static OperationResult RevertGameModeDvrDefault()
    {
        WriteDword(RegistryHive.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1);
        WriteDword(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 1);
        WriteDword(RegistryHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", 1);
        return new OperationResult(true, "Oyun Modu & GameDVR varsayılan değerlerine döndürüldü.");
    }

    // =========================================================================
    // 7. Ses Hattı & Saf Stereo (DisableSysFx) (Admin — ACL Bozmadan)
    // =========================================================================
    private OptimizationModuleStatus InspectAudioPureStereo(HardwareSnapshot hw)
    {
        var ep = NativeAudioHelper.GetDefaultRenderEndpoint();
        return EvaluateAudioPureStereoStatus(ep, hw.AudioSuites);
    }

    internal static OptimizationModuleStatus EvaluateAudioPureStereoStatus(
        DefaultAudioEndpointInfo? ep,
        IReadOnlyList<string> detectedAudioSuites)
    {
        if (ep is null)
        {
            return new OptimizationModuleStatus(
                ModAudioPureStereo, "Ses Hattı & Saf Stereo (DisableSysFx)",
                "Aktif varsayılan ses çıkışı okunamadı.",
                "Windows ses motorundaki (APO/SysFx) ek DSP işleme zincirini kapatarak ses gecikmesini ve CPU ek yükünü azaltır.",
                true, ModuleState.NotApplicable, "Uygulanamaz",
                Array.Empty<SettingDiffRow>(), Array.Empty<string>(),
                AutoRecommended: false);
        }

        bool optimal = ep.DisableSysFx == 1;
        bool hasAudioSuite = detectedAudioSuites is { Count: > 0 };
        string? conflictWarning = hasAudioSuite
            ? $"Ses yazılımı tespit edildi ({string.Join(", ", detectedAudioSuites)}): DisableSysFx bu yazılımların ekolayzer/surround efektlerini kapatabileceği için Önerilenler paketinden hariç tutuldu; isterseniz tekil olarak uygulayabilirsiniz."
            : null;

        var rows = new List<SettingDiffRow>
        {
            new("Varsayılan Çıkış Formatı", ep.FormatLabel, ep.FormatLabel, ep.FriendlyName),
            new("DisableSysFx", ep.DisableSysFx == 1 ? "1 (Saf Stereo)" : (ep.DisableSysFx == 0 ? "0 (Efektler Açık)" : "(Varsayılan / 0)"), "1 (Saf Stereo)", $@"HKLM\{ep.FxPropertiesSubKey}")
        };

        return new OptimizationModuleStatus(
            Id: ModAudioPureStereo,
            Title: "Ses Hattı & Saf Stereo (DisableSysFx)",
            ShortSummary: $"{ep.FriendlyName} • {ep.FormatLabel}",
            EngineeringNote: "TrustedInstaller ACL izinlerini bozmadan SeRestorePrivilege ile APO/SysFx efekt zincirini devre dışı bırakarak temiz ve düşük gecikmeli ses akışı sağlar.",
            RequiresAdmin: true,
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? "Optimal" : "İyileştirilebilir",
            DiffRows: rows,
            AffectedItems: new[] { $"Aygıt: {ep.FriendlyName}", $"GUID: {ep.EndpointGuid}", $"Format: {ep.FormatLabel}" },
            AutoRecommended: !hasAudioSuite,
            ConflictWarning: conflictWarning);
    }

    private OperationResult ApplyAudioPureStereo(bool saveBackup, out OptimizationBackup? captured)
    {
        captured = null;
        var ep = NativeAudioHelper.GetDefaultRenderEndpoint();
        if (ep is null)
            return new OperationResult(false, "Varsayılan ses çıkışı tespit edilemedi.");

        if (ep.DisableSysFx == 1)
            return new OperationResult(true, $"{ep.FriendlyName} için DisableSysFx zaten 1.");

        captured = new OptimizationBackup
        {
            ModuleId = ModAudioPureStereo,
            ModuleTitle = "Ses Hattı & Saf Stereo (DisableSysFx)",
            RequiresAdmin = true,
            RegistryEntries = new List<RegistryBackupEntry>
            {
                BackupManager.CaptureRegistryValue("HKLM", ep.FxPropertiesSubKey, NativeAudioHelper.DisableSysFxValueName, useBackupRestorePrivilege: true)
            }
        };
        TagSourceModule(captured, ModAudioPureStereo);

        try
        {
            string? bk = saveBackup ? _backups.SaveBackup(captured) : null;
            NativeAudioHelper.SetDwordWithBackupRestore(ep.FxPropertiesSubKey, NativeAudioHelper.DisableSysFxValueName, 1u);
            return new OperationResult(true, $"{ep.FriendlyName} için DisableSysFx=1 uygulandı • Yedek kaydedildi.", BackupFilePath: bk);
        }
        catch (Exception ex)
        {
            return new OperationResult(false, $"Ses ayarı hatası: {ex.Message}");
        }
    }

    private static OperationResult RevertAudioPureStereoDefault()
    {
        var ep = NativeAudioHelper.GetDefaultRenderEndpoint();
        if (ep is null)
            return new OperationResult(false, "Varsayılan ses çıkışı tespit edilemedi.");

        try
        {
            NativeAudioHelper.SetDwordWithBackupRestore(ep.FxPropertiesSubKey, NativeAudioHelper.DisableSysFxValueName, 0u);
            return new OperationResult(true, $"{ep.FriendlyName} için ses efektleri (DisableSysFx=0) geri açıldı.");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, $"Ses geri alma hatası: {ex.Message}");
        }
    }

    // =========================================================================
    // Dinamik Uygulama Keşfi & Yardımcılar
    // =========================================================================
    private static List<string> DiscoverBackgroundGpuTargets()
    {
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roamingApp = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string progFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        // Discord
        string discDir = Path.Combine(localApp, "Discord");
        if (Directory.Exists(discDir))
        {
            AddIfFileExists(targets, Path.Combine(discDir, "Discord.exe"));
            try
            {
                foreach (var dir in Directory.GetDirectories(discDir, "app-*"))
                    AddIfFileExists(targets, Path.Combine(dir, "Discord.exe"));
            }
            catch { }
        }

        // Opera GX
        string operaDir = Path.Combine(localApp, @"Programs\Opera GX");
        if (Directory.Exists(operaDir))
        {
            AddIfFileExists(targets, Path.Combine(operaDir, "opera.exe"));
            try
            {
                foreach (var dir in Directory.GetDirectories(operaDir))
                {
                    string name = Path.GetFileName(dir);
                    if (!string.IsNullOrEmpty(name) && char.IsDigit(name[0]))
                        AddIfFileExists(targets, Path.Combine(dir, "opera.exe"));
                }
            }
            catch { }
        }

        // Google Chrome
        AddIfFileExists(targets, Path.Combine(progFiles, @"Google\Chrome\Application\chrome.exe"));
        AddIfFileExists(targets, Path.Combine(progFilesX86, @"Google\Chrome\Application\chrome.exe"));
        AddIfFileExists(targets, Path.Combine(localApp, @"Google\Chrome\Application\chrome.exe"));

        // Microsoft Edge
        AddIfFileExists(targets, Path.Combine(progFilesX86, @"Microsoft\Edge\Application\msedge.exe"));
        AddIfFileExists(targets, Path.Combine(progFiles, @"Microsoft\Edge\Application\msedge.exe"));
        AddIfFileExists(targets, Path.Combine(progFilesX86, @"Microsoft\EdgeWebView\Application\msedgewebview2.exe"));

        // Steam WebHelper
        string? steamPath = ReadString(RegistryHive.CurrentUser, @"Software\Valve\Steam", "SteamPath");
        if (string.IsNullOrWhiteSpace(steamPath))
            steamPath = @"C:\Program Files (x86)\Steam";
        steamPath = steamPath.Replace('/', '\\');
        if (Directory.Exists(steamPath))
        {
            AddIfFileExists(targets, Path.Combine(steamPath, @"bin\cef\cef.win64\steamwebhelper.exe"));
            AddIfFileExists(targets, Path.Combine(steamPath, @"bin\cef\cef.win7x64\steamwebhelper.exe"));
        }

        // Spotify
        AddIfFileExists(targets, Path.Combine(roamingApp, @"Spotify\Spotify.exe"));
        if (HasStorePackage("SpotifyAB.SpotifyMusic"))
            targets.Add("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify");

        // Apple Music
        if (HasStorePackage("AppleInc.AppleMusicWin"))
            targets.Add("AppleInc.AppleMusicWin_nzyj5cx40ttqa!App");

        return targets.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static void AddIfFileExists(HashSet<string> set, string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string full = Path.GetFullPath(path);
            if (File.Exists(full)) set.Add(full);
        }
        catch
        {
        }
    }

    private static bool HasStorePackage(string prefix)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages");
            if (key is null) return false;
            return key.GetSubKeyNames().Any(n => n.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            return false;
        }
    }

    internal static int? ReadPowerCfgAcIndex(string schemeGuid, string subGroupGuid, string settingGuid)
    {
        if (!BackupManager.IsValidGuid(schemeGuid)
            || !BackupManager.IsValidGuid(subGroupGuid)
            || !BackupManager.IsValidGuid(settingGuid))
            return null;

        var (rc, output) = BackupManager.RunPowerCfg($"/qh {schemeGuid} {subGroupGuid} {settingGuid}");
        if (rc != 0 || string.IsNullOrWhiteSpace(output)) return null;

        return ParsePowerCfgAcIndexFromOutput(output, settingGuid);
    }

    internal static int? ParsePowerCfgAcIndexFromOutput(string output, string settingGuid)
    {
        if (string.IsNullOrWhiteSpace(output) || string.IsNullOrWhiteSpace(settingGuid))
            return null;

        // Dile bağımlı kelime aramadan GUID + satır konumu + hex bazlı ayrıştırma:
        // powercfg /qh tek ayar bloğunda son iki `:\s*0xHHHHHHHH` satırı her dilde sırasıyla AC ve DC değeridir.
        int guidPos = output.IndexOf(settingGuid, StringComparison.OrdinalIgnoreCase);
        if (guidPos < 0) return null;

        string tail = output[(guidPos + settingGuid.Length)..];
        var hexMatches = Regex.Matches(tail, @":\s*0x([0-9a-fA-F]{1,8})");
        if (hexMatches.Count >= 2
            && int.TryParse(hexMatches[^2].Groups[1].Value, System.Globalization.NumberStyles.HexNumber, null, out int acVal))
        {
            return acVal;
        }

        if (hexMatches.Count == 1
            && int.TryParse(hexMatches[0].Groups[1].Value, System.Globalization.NumberStyles.HexNumber, null, out int singleVal))
        {
            return singleVal;
        }

        return null;
    }

    private static OperationResult NeedAdminResult(string title) =>
        new(false, $"'{title}' için Yönetici yetkisi gerekiyor.", RequiresElevation: true);

    private static int? ReadDword(RegistryHive hive, string subKey, string valueName)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = root.OpenSubKey(subKey, writable: false);
            object? val = key?.GetValue(valueName);
            return val is null ? null : Convert.ToInt32(val);
        }
        catch
        {
            return null;
        }
    }

    private static string? ReadString(RegistryHive hive, string subKey, string valueName)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = root.OpenSubKey(subKey, writable: false);
            return key?.GetValue(valueName)?.ToString();
        }
        catch
        {
            return null;
        }
    }

    private static void WriteDword(RegistryHive hive, string subKey, string valueName, int value)
    {
        using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        using var key = root.CreateSubKey(subKey, writable: true)
            ?? throw new InvalidOperationException($"Kayıt anahtarı açılamadı: {subKey}");
        key.SetValue(valueName, value, RegistryValueKind.DWord);
    }

    private static void WriteString(RegistryHive hive, string subKey, string valueName, string value)
    {
        using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        using var key = root.CreateSubKey(subKey, writable: true)
            ?? throw new InvalidOperationException($"Kayıt anahtarı açılamadı: {subKey}");
        key.SetValue(valueName, value, RegistryValueKind.String);
    }

    private static string FormatOpt(int? v) => v.HasValue ? v.Value.ToString() : "—";
    private static string FormatMs(int? v) => v.HasValue ? $"{v.Value} ms" : "—";
    private static string FormatPct(int? v) => v.HasValue ? $"{v.Value}%" : "—";
}
