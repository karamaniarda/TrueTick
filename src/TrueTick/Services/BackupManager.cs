using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace TrueTick.Services;

public sealed class RegistryBackupEntry
{
    public string Hive { get; set; } = "HKCU";
    public string SubKey { get; set; } = string.Empty;
    public string ValueName { get; set; } = string.Empty;
    public bool Existed { get; set; }
    public string Kind { get; set; } = "DWord";
    public int? DWordValue { get; set; }
    public long? QWordValue { get; set; }
    public string? StringValue { get; set; }
    public string[]? MultiStringValue { get; set; }
    public string? BinaryBase64 { get; set; }
    public bool UseBackupRestorePrivilege { get; set; }
    public string? SourceModuleId { get; set; }
}

public sealed class PowerCfgBackupEntry
{
    public string SchemeGuid { get; set; } = string.Empty;
    public string SubGroupGuid { get; set; } = string.Empty;
    public string SettingGuid { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public int AcValueIndex { get; set; }
    public string? SourceModuleId { get; set; }
}

public sealed class ServiceStartTypeBackupEntry
{
    public string ServiceName { get; set; } = string.Empty;
    public bool Existed { get; set; }
    public int? OriginalStartType { get; set; }
    public string? SourceModuleId { get; set; }
}

public sealed class ScheduledTaskBackupEntry
{
    public string TaskPath { get; set; } = string.Empty;
    public bool Existed { get; set; }
    public bool WasEnabled { get; set; }
    public string? SourceModuleId { get; set; }
}

public sealed class JsonFileBackupEntry
{
    public string FilePath { get; set; } = string.Empty;
    public bool Existed { get; set; }
    public string? OriginalContent { get; set; }
    public string? SourceModuleId { get; set; }
}

public sealed class DisplayModeBackupEntry
{
    public string DeviceName { get; set; } = string.Empty;
    public string FriendlyName { get; set; } = string.Empty;
    public int Width { get; set; }
    public int Height { get; set; }
    public int BitsPerPel { get; set; }
    public int OriginalHz { get; set; }
    public int TargetHz { get; set; }
    public string? SourceModuleId { get; set; }
}

public sealed class OptimizationBackup
{
    public string Id { get; set; } = string.Empty;
    public string ModuleId { get; set; } = string.Empty;
    public string ModuleTitle { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public bool RequiresAdmin { get; set; }
    public List<RegistryBackupEntry> RegistryEntries { get; set; } = new();
    public List<PowerCfgBackupEntry> PowerCfgEntries { get; set; } = new();
    public List<ServiceStartTypeBackupEntry> ServiceEntries { get; set; } = new();
    public List<ScheduledTaskBackupEntry> ScheduledTaskEntries { get; set; } = new();
    public List<JsonFileBackupEntry> JsonFileEntries { get; set; } = new();
    public List<DisplayModeBackupEntry> DisplayModeEntries { get; set; } = new();

    public int TotalEntryCount =>
        (RegistryEntries?.Count ?? 0)
        + (PowerCfgEntries?.Count ?? 0)
        + (ServiceEntries?.Count ?? 0)
        + (ScheduledTaskEntries?.Count ?? 0)
        + (JsonFileEntries?.Count ?? 0)
        + (DisplayModeEntries?.Count ?? 0);
}

public sealed record BackupSummary(
    string FilePath,
    string FileName,
    string ModuleId,
    string ModuleTitle,
    DateTime CreatedAt,
    bool RequiresAdmin,
    int ItemCount,
    string ModulesSummary = ""
);

public sealed record BackupDiffRow(
    string ItemName,
    string BackupOriginalValue,
    string CurrentLiveValue,
    string TargetPath
);

public sealed record OperationResult(
    bool Success,
    string Message,
    bool RequiresElevation = false,
    string? BackupFilePath = null,
    string? RestorePointNote = null,
    IReadOnlyList<string>? ProofSummaryLines = null
);

public sealed class BackupManager
{
    private const uint BEGIN_SYSTEM_CHANGE = 100u;
    private const uint MODIFY_SETTINGS = 12u;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct RESTOREPOINTINFOW
    {
        public uint dwEventType;
        public uint dwRestorePtType;
        public long llSequenceNumber;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szDescription;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct STATEMGRSTATUS
    {
        public uint nStatus;
        public long llSequenceNumber;
    }

    [DllImport("srclient.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SRSetRestorePointW(ref RESTOREPOINTINFOW pRestorePtSpec, out STATEMGRSTATUS pSMgrStatus);

    private sealed class RestorePointState
    {
        public DateTime LastSuccessUtc { get; set; }
    }

    internal const string AppDataFolderName = "TrueTick";
    internal const string LegacyAppDataFolderName = "ReflexiveOptimizer";

    private static int _autoMigrated;

    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string BackupsDirectory { get; }
    private readonly string _restoreStatePath;

    public BackupManager(string? customBackupsDirectory = null)
    {
        if (!string.IsNullOrWhiteSpace(customBackupsDirectory))
        {
            BackupsDirectory = customBackupsDirectory;
            string parent = Path.GetDirectoryName(customBackupsDirectory) ?? customBackupsDirectory;
            _restoreStatePath = Path.Combine(parent, "restore_state.json");
        }
        else
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appDir = Path.Combine(localApp, AppDataFolderName);
            string legacyAppDir = Path.Combine(localApp, LegacyAppDataFolderName);
            BackupsDirectory = Path.Combine(appDir, "Backups");
            _restoreStatePath = Path.Combine(appDir, "restore_state.json");

            if (Interlocked.Exchange(ref _autoMigrated, 1) == 0)
                MigrateLegacyDataIfNeeded(legacyAppDir, appDir);
        }
    }

    internal static int MigrateLegacyDataIfNeeded(string legacyAppDir, string targetAppDir)
    {
        int copied = 0;
        try
        {
            if (string.IsNullOrWhiteSpace(legacyAppDir) || string.IsNullOrWhiteSpace(targetAppDir))
                return 0;
            if (!Directory.Exists(legacyAppDir))
                return 0;

            string legacyBackups = Path.Combine(legacyAppDir, "Backups");
            string targetBackups = Path.Combine(targetAppDir, "Backups");
            if (Directory.Exists(legacyBackups))
            {
                Directory.CreateDirectory(targetBackups);
                foreach (string srcFile in Directory.GetFiles(legacyBackups, "*.json"))
                {
                    try
                    {
                        string destFile = Path.Combine(targetBackups, Path.GetFileName(srcFile));
                        if (!File.Exists(destFile))
                        {
                            File.Copy(srcFile, destFile, overwrite: false);
                            copied++;
                        }
                    }
                    catch (Exception ex)
                    {
                        DiagnosticLog.Warn("BackupManager.MigrateLegacyFile", ex, srcFile);
                    }
                }
            }

            string legacyRestore = Path.Combine(legacyAppDir, "restore_state.json");
            if (File.Exists(legacyRestore))
            {
                try
                {
                    Directory.CreateDirectory(targetAppDir);
                    string destRestore = Path.Combine(targetAppDir, "restore_state.json");
                    if (!File.Exists(destRestore))
                    {
                        File.Copy(legacyRestore, destRestore, overwrite: false);
                        copied++;
                    }
                }
                catch (Exception ex)
                {
                    DiagnosticLog.Warn("BackupManager.MigrateLegacyRestoreState", ex, legacyRestore);
                }
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("BackupManager.MigrateLegacy", ex, legacyAppDir);
        }
        return copied;
    }

    public string TryCreateDailyRestorePoint(bool isAdmin, string? description = null)
    {
        description ??= AppInfo.FullTitle;
        if (!isAdmin)
            return "Geri yükleme noktası atlandı (Yönetici yetkisi gerekli).";

        try
        {
            if (File.Exists(_restoreStatePath))
            {
                string raw = File.ReadAllText(_restoreStatePath);
                var state = JsonSerializer.Deserialize<RestorePointState>(raw, JsonOptions);
                if (state is not null && (DateTime.UtcNow - state.LastSuccessUtc).TotalHours < 24.0)
                    return "Geri yükleme noktası atlandı (son 24 saat içinde zaten oluşturuldu).";
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Debug("BackupManager.ReadRestorePointState", ex, _restoreStatePath);
        }

        try
        {
            var rp = new RESTOREPOINTINFOW
            {
                dwEventType = BEGIN_SYSTEM_CHANGE,
                dwRestorePtType = MODIFY_SETTINGS,
                llSequenceNumber = 0,
                szDescription = description.Length > 250 ? description[..250] : description
            };

            bool ok = SRSetRestorePointW(ref rp, out var status);
            if (ok && status.nStatus == 0)
            {
                try
                {
                    string? dir = Path.GetDirectoryName(_restoreStatePath);
                    if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
                    string json = JsonSerializer.Serialize(new RestorePointState { LastSuccessUtc = DateTime.UtcNow }, JsonOptions);
                    WriteFileAtomic(_restoreStatePath, json);
                }
                catch (Exception ex)
                {
                    DiagnosticLog.Warn("BackupManager.WriteRestorePointState", ex, _restoreStatePath);
                }
                return "Windows Sistem Geri Yükleme Noktası oluşturuldu.";
            }

            if (status.nStatus == 1058u)
                return "Sistem Koruması kapalı — işlem JSON yedeğiyle devam etti.";

            return $"Sistem Geri Yükleme Noktası atlandı (durum={status.nStatus}) — işlem JSON yedeğiyle devam etti.";
        }
        catch (Exception ex)
        {
            return $"Sistem Geri Yükleme Noktası kullanılamadı ({ex.GetType().Name}) — işlem JSON yedeğiyle devam etti.";
        }
    }

    public static RegistryBackupEntry CaptureRegistryValue(
        string hive,
        string subKey,
        string valueName,
        bool useBackupRestorePrivilege = false,
        string? sourceModuleId = null)
    {
        var entry = new RegistryBackupEntry
        {
            Hive = hive,
            SubKey = subKey,
            ValueName = valueName,
            Existed = false,
            UseBackupRestorePrivilege = useBackupRestorePrivilege,
            SourceModuleId = sourceModuleId
        };

        try
        {
            using var root = OpenBaseKey(hive);
            using var key = root.OpenSubKey(subKey, writable: false);
            if (key is null) return entry;

            object? val = key.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (val is null) return entry;

            entry.Existed = true;
            var kind = key.GetValueKind(valueName);
            switch (kind)
            {
                case RegistryValueKind.DWord:
                    entry.Kind = "DWord";
                    entry.DWordValue = Convert.ToInt32(val);
                    break;
                case RegistryValueKind.QWord:
                    entry.Kind = "QWord";
                    entry.QWordValue = Convert.ToInt64(val);
                    break;
                case RegistryValueKind.ExpandString:
                    entry.Kind = "ExpandString";
                    entry.StringValue = val.ToString() ?? string.Empty;
                    break;
                case RegistryValueKind.MultiString:
                    entry.Kind = "MultiString";
                    entry.MultiStringValue = val as string[] ?? Array.Empty<string>();
                    break;
                case RegistryValueKind.Binary:
                    entry.Kind = "Binary";
                    entry.BinaryBase64 = val is byte[] bytes ? Convert.ToBase64String(bytes) : string.Empty;
                    break;
                default:
                    entry.Kind = "String";
                    entry.StringValue = val.ToString() ?? string.Empty;
                    break;
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("BackupManager.CaptureRegistryValue", ex, $@"{hive}\{subKey}\{valueName}");
        }

        return entry;
    }

    public static ServiceStartTypeBackupEntry CaptureServiceStartType(string serviceName, string? sourceModuleId = null)
    {
        bool existed = ServiceNative.ServiceExists(serviceName);
        int? startType = existed ? ServiceNative.GetServiceStartType(serviceName) : null;
        return new ServiceStartTypeBackupEntry
        {
            ServiceName = serviceName,
            Existed = existed,
            OriginalStartType = startType,
            SourceModuleId = sourceModuleId
        };
    }

    public static JsonFileBackupEntry CaptureJsonFile(string filePath, string? sourceModuleId = null)
    {
        bool existed = File.Exists(filePath);
        string? content = null;
        if (existed)
        {
            try { content = File.ReadAllText(filePath, Encoding.UTF8); }
            catch (Exception ex)
            {
                DiagnosticLog.Warn("BackupManager.CaptureJsonFile", ex, filePath);
            }
        }
        return new JsonFileBackupEntry
        {
            FilePath = filePath,
            Existed = existed,
            OriginalContent = content,
            SourceModuleId = sourceModuleId
        };
    }

    internal static void WriteFileAtomic(string targetPath, string content)
    {
        string? dir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        string tmpPath = $"{targetPath}.tmp.{Guid.NewGuid():N}";
        try
        {
            File.WriteAllText(tmpPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tmpPath, targetPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tmpPath))
            {
                try { File.Delete(tmpPath); }
                catch (Exception ex) { DiagnosticLog.Debug("BackupManager.DeleteTempFile", ex, tmpPath); }
            }
        }
    }

    /// <summary>
    /// Atomically persists a backup document via temp-file + atomic move.
    /// Callers MUST invoke this only AFTER at least one system mutation has been verified.
    /// </summary>
    public string SaveBackup(OptimizationBackup backup)
    {
        Directory.CreateDirectory(BackupsDirectory);
        string stamp = backup.CreatedAt.ToString("yyyyMMdd_HHmmss");
        string safeMod = SanitizeFileName(backup.ModuleId);
        string id = $"backup_{safeMod}_{stamp}";
        backup.Id = id;

        string path = Path.Combine(BackupsDirectory, id + ".json");
        int seq = 1;
        while (File.Exists(path))
        {
            path = Path.Combine(BackupsDirectory, $"{id}_{seq}.json");
            seq++;
        }

        string json = JsonSerializer.Serialize(backup, JsonOptions);
        WriteFileAtomic(path, json);
        return path;
    }

    private static readonly Dictionary<string, string> FriendlyModuleNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["win_game_prio_net"] = "Oyun Zamanlayıcı Önceliği",
        ["mouse_raw_precision"] = "Doğrudan Fare Hassasiyeti",
        ["nvme_apst_latency"] = "Disk Gecikme Koruması",
        ["usb_power_guard"] = "USB Çevre Birimi Güç Koruması",
        ["usb_selective_suspend"] = "USB Çevre Birimi Güç Koruması",
        ["hybrid_cpu_epp"] = "Hibrit İşlemci Dengesi",
        ["gpu_presentation_hygiene"] = "Grafik Sunum & Sürücü Hijyeni",
        ["game_mode_dvr"] = "Oyun Modu & Arka Plan Kaydı",
        ["hybrid_gpu_routing"] = "Arka Plan Uygulama GPU Ayrımı",
        ["ethernet_eee_guard"] = "Ethernet Enerji Tasarrufu Freni",
        ["win_telemetry_edge_guard"] = "Telemetri, P2P & Edge Freni",
        ["audio_pure_stereo"] = "Saf Stereo Ses Çıkışı",
        ["global_timer_res"] = "Genel Zamanlayıcı Hassasiyeti",
        ["nvidia_fvsvc_dgpu_sleep"] = "NVIDIA Boşta GPU Uyandırma Freni",
        ["net_rsc_flowcontrol"] = "Ağ Paket Birleştirme Kapalı",
        ["win11_ai_widgets_brake"] = "Windows 11 AI & Widgets Freni",
        ["dwm_mpo_toggle"] = "Çoklu Ekran Akıcılık",
        ["desktop_core_parking_off"] = "Çekirdek Park Etme Kapalı",
        ["os_services_faststartup"] = "Hızlı Başlatma & Sistem Servisleri",
        ["broken_tweak_repair"] = "Bozuk Eski Ayar Onarıcı",
        ["safe_temp_cleanup"] = "Güvenli Geçici Dosya Temizliği",
        ["display_refresh_rate"] = "Ekran Yenileme Hızı",
        ["game_gpu_preference"] = "Oyun GPU Tercihi",
        ["startup_auditor"] = "Başlangıç Denetçisi"
    };

    internal static string BuildReadableModulesSummary(OptimizationBackup data)
    {
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAdd(string? modId)
        {
            if (string.IsNullOrWhiteSpace(modId)) return;
            if (FriendlyModuleNames.TryGetValue(modId.Trim(), out string? friendly))
            {
                if (seen.Add(friendly)) names.Add(friendly);
            }
        }

        foreach (var r in data.RegistryEntries ?? Enumerable.Empty<RegistryBackupEntry>()) TryAdd(r.SourceModuleId);
        foreach (var p in data.PowerCfgEntries ?? Enumerable.Empty<PowerCfgBackupEntry>()) TryAdd(p.SourceModuleId);
        foreach (var s in data.ServiceEntries ?? Enumerable.Empty<ServiceStartTypeBackupEntry>()) TryAdd(s.SourceModuleId);
        foreach (var t in data.ScheduledTaskEntries ?? Enumerable.Empty<ScheduledTaskBackupEntry>()) TryAdd(t.SourceModuleId);
        foreach (var f in data.JsonFileEntries ?? Enumerable.Empty<JsonFileBackupEntry>()) TryAdd(f.SourceModuleId);
        foreach (var d in data.DisplayModeEntries ?? Enumerable.Empty<DisplayModeBackupEntry>()) TryAdd(d.SourceModuleId);

        if (names.Count == 0)
            TryAdd(data.ModuleId);

        if (names.Count == 0)
            return string.IsNullOrWhiteSpace(data.ModuleTitle) ? data.ModuleId : data.ModuleTitle;

        if (names.Count <= 3)
            return string.Join(", ", names);

        return $"{string.Join(", ", names.Take(3))} (+{names.Count - 3} modül)";
    }

    public IReadOnlyList<BackupSummary> ListBackups()
    {
        var list = new List<BackupSummary>();
        if (!Directory.Exists(BackupsDirectory)) return list;

        foreach (string file in Directory.GetFiles(BackupsDirectory, "*.json"))
        {
            try
            {
                string raw = File.ReadAllText(file);
                var data = JsonSerializer.Deserialize<OptimizationBackup>(raw, JsonOptions);
                if (data is null) continue;

                string readableTitle = FriendlyModuleNames.TryGetValue(data.ModuleId ?? "", out string? mapped)
                    ? mapped
                    : (string.IsNullOrWhiteSpace(data.ModuleTitle) ? data.ModuleId ?? Path.GetFileNameWithoutExtension(file) : data.ModuleTitle);
                string modulesSummary = BuildReadableModulesSummary(data);

                list.Add(new BackupSummary(
                    FilePath: file,
                    FileName: Path.GetFileName(file),
                    ModuleId: data.ModuleId ?? string.Empty,
                    ModuleTitle: readableTitle,
                    CreatedAt: data.CreatedAt,
                    RequiresAdmin: data.RequiresAdmin,
                    ItemCount: data.TotalEntryCount,
                    ModulesSummary: modulesSummary));
            }
            catch (Exception ex)
            {
                DiagnosticLog.Warn("BackupManager.ListBackups", ex, file);
            }
        }

        list.Sort((a, b) => b.CreatedAt.CompareTo(a.CreatedAt));
        return list;
    }

    public HashSet<string> GetBackedUpModuleIds()
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var summary in ListBackups())
        {
            if (!string.IsNullOrWhiteSpace(summary.ModuleId)
                && !string.Equals(summary.ModuleId, "recommended_bundle", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(summary.ModuleId, "profile_bundle", StringComparison.OrdinalIgnoreCase))
            {
                ids.Add(summary.ModuleId);
            }

            try
            {
                string raw = File.ReadAllText(summary.FilePath);
                var data = JsonSerializer.Deserialize<OptimizationBackup>(raw, JsonOptions);
                if (data is null) continue;

                foreach (var r in data.RegistryEntries ?? Enumerable.Empty<RegistryBackupEntry>())
                    if (!string.IsNullOrWhiteSpace(r.SourceModuleId)) ids.Add(r.SourceModuleId);
                foreach (var p in data.PowerCfgEntries ?? Enumerable.Empty<PowerCfgBackupEntry>())
                    if (!string.IsNullOrWhiteSpace(p.SourceModuleId)) ids.Add(p.SourceModuleId);
                foreach (var s in data.ServiceEntries ?? Enumerable.Empty<ServiceStartTypeBackupEntry>())
                    if (!string.IsNullOrWhiteSpace(s.SourceModuleId)) ids.Add(s.SourceModuleId);
                foreach (var t in data.ScheduledTaskEntries ?? Enumerable.Empty<ScheduledTaskBackupEntry>())
                    if (!string.IsNullOrWhiteSpace(t.SourceModuleId)) ids.Add(t.SourceModuleId);
                foreach (var f in data.JsonFileEntries ?? Enumerable.Empty<JsonFileBackupEntry>())
                    if (!string.IsNullOrWhiteSpace(f.SourceModuleId)) ids.Add(f.SourceModuleId);
                foreach (var d in data.DisplayModeEntries ?? Enumerable.Empty<DisplayModeBackupEntry>())
                    if (!string.IsNullOrWhiteSpace(d.SourceModuleId)) ids.Add(d.SourceModuleId);
            }
            catch (Exception ex)
            {
                DiagnosticLog.Warn("BackupManager.GetBackedUpModuleIds", ex, summary.FilePath);
            }
        }
        return ids;
    }

    public bool HasBackupForModule(string moduleId)
    {
        if (string.IsNullOrWhiteSpace(moduleId)) return false;
        var ids = GetBackedUpModuleIds();
        if (ids.Contains(moduleId)) return true;
        // Compatibility alias between v1.0.0-beta usb_selective_suspend and v1.1.0 usb_power_guard
        if (string.Equals(moduleId, "usb_power_guard", StringComparison.OrdinalIgnoreCase))
            return ids.Contains("usb_selective_suspend");
        if (string.Equals(moduleId, "usb_selective_suspend", StringComparison.OrdinalIgnoreCase))
            return ids.Contains("usb_power_guard");
        return false;
    }

    internal static string FormatRegistryEntryValue(RegistryBackupEntry r, bool forBackupDisplay)
    {
        if (!r.Existed)
            return forBackupDisplay ? "(Yok — silinecek)" : "(Yok)";

        if (string.Equals(r.Kind, "DWord", StringComparison.OrdinalIgnoreCase))
            return r.DWordValue?.ToString() ?? "—";
        if (string.Equals(r.Kind, "QWord", StringComparison.OrdinalIgnoreCase))
            return r.QWordValue?.ToString() ?? "—";
        if (string.Equals(r.Kind, "MultiString", StringComparison.OrdinalIgnoreCase))
            return r.MultiStringValue is not null ? string.Join(" | ", r.MultiStringValue) : "";
        if (string.Equals(r.Kind, "Binary", StringComparison.OrdinalIgnoreCase))
            return string.IsNullOrEmpty(r.BinaryBase64) ? "(boş binary)" : $"Binary({r.BinaryBase64.Length} b64)";
        return r.StringValue ?? "";
    }

    public IReadOnlyList<BackupDiffRow> InspectBackupDiff(string filePath)
    {
        var rows = new List<BackupDiffRow>();
        if (!File.Exists(filePath)) return rows;

        try
        {
            string raw = File.ReadAllText(filePath);
            var data = JsonSerializer.Deserialize<OptimizationBackup>(raw, JsonOptions);
            if (data is null) return rows;

            var regEntries = data.RegistryEntries ?? new List<RegistryBackupEntry>();
            var pwrEntries = data.PowerCfgEntries ?? new List<PowerCfgBackupEntry>();
            var svcEntries = data.ServiceEntries ?? new List<ServiceStartTypeBackupEntry>();
            var taskEntries = data.ScheduledTaskEntries ?? new List<ScheduledTaskBackupEntry>();
            var fileEntries = data.JsonFileEntries ?? new List<JsonFileBackupEntry>();
            var displayEntries = data.DisplayModeEntries ?? new List<DisplayModeBackupEntry>();

            var fileNameCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in regEntries)
            {
                if (!string.IsNullOrEmpty(r.ValueName) && r.ValueName.Contains('\\'))
                {
                    string fn = Path.GetFileName(r.ValueName);
                    fileNameCounts[fn] = fileNameCounts.TryGetValue(fn, out int c) ? c + 1 : 1;
                }
            }

            foreach (var r in regEntries)
            {
                if (string.IsNullOrWhiteSpace(r.SubKey) || r.ValueName is null) continue;
                var live = CaptureRegistryValue(r.Hive, r.SubKey, r.ValueName, r.UseBackupRestorePrivilege);
                string origStr = FormatRegistryEntryValue(r, forBackupDisplay: true);
                string liveStr = FormatRegistryEntryValue(live, forBackupDisplay: false);

                string displayLabel = FormatReadableEntryLabel(r.ValueName, fileNameCounts);
                string techPath = r.ValueName.StartsWith("{", StringComparison.Ordinal)
                    ? $@"{r.Hive}\{r.SubKey}\{r.ValueName}"
                    : (r.ValueName.Contains('\\') ? SanitizeProfilePath(r.ValueName) : $@"{r.Hive}\{r.SubKey}");

                rows.Add(new BackupDiffRow(displayLabel, origStr, liveStr, techPath));
            }

            foreach (var p in pwrEntries)
            {
                if (!IsValidGuid(p.SchemeGuid) || !IsValidGuid(p.SubGroupGuid) || !IsValidGuid(p.SettingGuid))
                    continue;
                int? liveVal = PowerNative.ReadAcValueIndex(p.SchemeGuid, p.SubGroupGuid, p.SettingGuid);
                rows.Add(new BackupDiffRow(
                    ItemName: string.IsNullOrWhiteSpace(p.Label) ? p.SettingGuid : p.Label,
                    BackupOriginalValue: $"AC={p.AcValueIndex}",
                    CurrentLiveValue: liveVal.HasValue ? $"AC={liveVal.Value}" : "—",
                    TargetPath: $"powercfg {p.SubGroupGuid}\\{p.SettingGuid}"));
            }

            foreach (var s in svcEntries)
            {
                if (string.IsNullOrWhiteSpace(s.ServiceName)) continue;
                int? liveStart = ServiceNative.GetServiceStartType(s.ServiceName);
                rows.Add(new BackupDiffRow(
                    ItemName: $"Servis: {s.ServiceName}",
                    BackupOriginalValue: ServiceNative.FormatStartType(s.OriginalStartType),
                    CurrentLiveValue: ServiceNative.FormatStartType(liveStart),
                    TargetPath: $@"SCM\{s.ServiceName}"));
            }

            foreach (var t in taskEntries)
            {
                if (string.IsNullOrWhiteSpace(t.TaskPath)) continue;
                rows.Add(new BackupDiffRow(
                    ItemName: $"Görev: {t.TaskPath}",
                    BackupOriginalValue: t.WasEnabled ? "Etkin" : "Devre Dışı",
                    CurrentLiveValue: "Zamanlanmış Görev",
                    TargetPath: $"TaskScheduler\\{t.TaskPath}"));
            }

            foreach (var f in fileEntries)
            {
                if (string.IsNullOrWhiteSpace(f.FilePath)) continue;
                rows.Add(new BackupDiffRow(
                    ItemName: Path.GetFileName(f.FilePath),
                    BackupOriginalValue: f.Existed ? $"{f.OriginalContent?.Length ?? 0} karakter" : "(Yok — silinecek)",
                    CurrentLiveValue: File.Exists(f.FilePath) ? "Mevcut" : "(Yok)",
                    TargetPath: SanitizeProfilePath(f.FilePath)));
            }

            foreach (var d in displayEntries)
            {
                if (string.IsNullOrWhiteSpace(d.DeviceName)) continue;
                rows.Add(new BackupDiffRow(
                    ItemName: string.IsNullOrWhiteSpace(d.FriendlyName) ? d.DeviceName : d.FriendlyName,
                    BackupOriginalValue: $"{d.Width}x{d.Height} @ {d.OriginalHz} Hz",
                    CurrentLiveValue: $"Hedef: {d.TargetHz} Hz",
                    TargetPath: d.DeviceName));
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("BackupManager.InspectBackupDiff", ex, filePath);
        }

        return rows;
    }

    public OptimizationBackup? FindLatestForModule(string moduleId, out string? filePath)
        => FindLatestEntriesForModule(moduleId, out filePath);

    private static bool MatchesModuleId(string? candidate, string target)
    {
        if (string.IsNullOrWhiteSpace(candidate)) return false;
        if (string.Equals(candidate, target, StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(target, "usb_power_guard", StringComparison.OrdinalIgnoreCase)
            && string.Equals(candidate, "usb_selective_suspend", StringComparison.OrdinalIgnoreCase))
            return true;
        if (string.Equals(target, "usb_selective_suspend", StringComparison.OrdinalIgnoreCase)
            && string.Equals(candidate, "usb_power_guard", StringComparison.OrdinalIgnoreCase))
            return true;
        return false;
    }

    public OptimizationBackup? FindLatestEntriesForModule(string moduleId, out string? filePath)
    {
        filePath = null;
        foreach (var summary in ListBackups())
        {
            try
            {
                string raw = File.ReadAllText(summary.FilePath);
                var data = JsonSerializer.Deserialize<OptimizationBackup>(raw, JsonOptions);
                if (data is null) continue;

                if (MatchesModuleId(data.ModuleId, moduleId))
                {
                    filePath = summary.FilePath;
                    return data;
                }

                var regHits = (data.RegistryEntries ?? new List<RegistryBackupEntry>())
                    .Where(r => MatchesModuleId(r.SourceModuleId, moduleId)).ToList();
                var pwrHits = (data.PowerCfgEntries ?? new List<PowerCfgBackupEntry>())
                    .Where(p => MatchesModuleId(p.SourceModuleId, moduleId)).ToList();
                var svcHits = (data.ServiceEntries ?? new List<ServiceStartTypeBackupEntry>())
                    .Where(s => MatchesModuleId(s.SourceModuleId, moduleId)).ToList();
                var taskHits = (data.ScheduledTaskEntries ?? new List<ScheduledTaskBackupEntry>())
                    .Where(t => MatchesModuleId(t.SourceModuleId, moduleId)).ToList();
                var fileHits = (data.JsonFileEntries ?? new List<JsonFileBackupEntry>())
                    .Where(f => MatchesModuleId(f.SourceModuleId, moduleId)).ToList();
                var dispHits = (data.DisplayModeEntries ?? new List<DisplayModeBackupEntry>())
                    .Where(d => MatchesModuleId(d.SourceModuleId, moduleId)).ToList();

                if (regHits.Count > 0 || pwrHits.Count > 0 || svcHits.Count > 0 || taskHits.Count > 0 || fileHits.Count > 0 || dispHits.Count > 0)
                {
                    filePath = summary.FilePath;
                    return new OptimizationBackup
                    {
                        Id = data.Id,
                        ModuleId = moduleId,
                        ModuleTitle = $"{moduleId} (paket yedeğinden)",
                        CreatedAt = data.CreatedAt,
                        RequiresAdmin = regHits.Any(r => string.Equals(r.Hive, "HKLM", StringComparison.OrdinalIgnoreCase))
                            || pwrHits.Count > 0 || svcHits.Count > 0 || taskHits.Count > 0,
                        RegistryEntries = regHits,
                        PowerCfgEntries = pwrHits,
                        ServiceEntries = svcHits,
                        ScheduledTaskEntries = taskHits,
                        JsonFileEntries = fileHits,
                        DisplayModeEntries = dispHits
                    };
                }
            }
            catch (Exception ex)
            {
                DiagnosticLog.Warn("BackupManager.FindLatestEntriesForModule", ex, summary.FilePath);
            }
        }
        return null;
    }

    /// <summary>
    /// Pure planner for powercfg restore: skips deleted power schemes and NEVER switches the user's active scheme.
    /// Only requests reactivation if at least one restored setting belongs to the currently active scheme.
    /// </summary>
    internal static (List<PowerCfgBackupEntry> ApplicableEntries, string? SchemeToReactivate) PlanPowerRestore(
        IReadOnlyList<PowerCfgBackupEntry> entries,
        string? currentActiveSchemeGuid,
        Func<string, bool> schemeExists)
    {
        var applicable = new List<PowerCfgBackupEntry>();
        bool touchedCurrentActive = false;

        foreach (var p in entries)
        {
            if (!IsValidGuid(p.SchemeGuid) || !IsValidGuid(p.SubGroupGuid) || !IsValidGuid(p.SettingGuid) || p.AcValueIndex < 0)
                continue;
            if (!schemeExists(p.SchemeGuid))
                continue;

            applicable.Add(p);
            if (!string.IsNullOrWhiteSpace(currentActiveSchemeGuid)
                && string.Equals(p.SchemeGuid.Trim(), currentActiveSchemeGuid.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                touchedCurrentActive = true;
            }
        }

        return (applicable, touchedCurrentActive ? currentActiveSchemeGuid : null);
    }

    public OperationResult RestoreBackupFile(string filePath, bool isAdmin, bool isCrossAccountElevation = false)
    {
        if (!File.Exists(filePath))
            return new OperationResult(false, "Seçili yedek dosyası bulunamadı.");

        OptimizationBackup? backup;
        try
        {
            string raw = File.ReadAllText(filePath);
            backup = JsonSerializer.Deserialize<OptimizationBackup>(raw, JsonOptions);
        }
        catch (Exception ex)
        {
            return new OperationResult(false, $"Yedek dosyası okunamadı: {ex.Message}");
        }

        if (backup is null)
            return new OperationResult(false, "Yedek içeriği geçersiz.");

        return RestoreBackup(backup, isAdmin, isCrossAccountElevation);
    }

    public OperationResult RestoreBackup(OptimizationBackup backup, bool isAdmin, bool isCrossAccountElevation = false)
    {
        var regEntries = backup.RegistryEntries ?? new List<RegistryBackupEntry>();
        var pwrEntries = backup.PowerCfgEntries ?? new List<PowerCfgBackupEntry>();
        var svcEntries = backup.ServiceEntries ?? new List<ServiceStartTypeBackupEntry>();
        var taskEntries = backup.ScheduledTaskEntries ?? new List<ScheduledTaskBackupEntry>();
        var fileEntries = backup.JsonFileEntries ?? new List<JsonFileBackupEntry>();
        var displayEntries = backup.DisplayModeEntries ?? new List<DisplayModeBackupEntry>();

        if (regEntries.Count == 0 && pwrEntries.Count == 0 && svcEntries.Count == 0 && taskEntries.Count == 0 && fileEntries.Count == 0 && displayEntries.Count == 0)
            return new OperationResult(false, "Yedek dosyasında geri yüklenecek geçerli kayıt bulunamadı.");

        bool hasHkcuEntries = regEntries.Any(r => string.Equals(r.Hive, "HKCU", StringComparison.OrdinalIgnoreCase));
        if (isCrossAccountElevation && hasHkcuEntries)
        {
            return new OperationResult(false, Strings.CrossAccountBackupBlocked, RequiresElevation: false);
        }

        bool needsAdmin = backup.RequiresAdmin
            || regEntries.Any(r => string.Equals(r.Hive, "HKLM", StringComparison.OrdinalIgnoreCase))
            || pwrEntries.Count > 0
            || svcEntries.Count > 0
            || taskEntries.Count > 0;

        if (needsAdmin && !isAdmin)
        {
            return new OperationResult(
                false,
                $"'{backup.ModuleTitle}' yedeğini geri yüklemek için Yönetici yetkisi gerekir.",
                RequiresElevation: true);
        }

        try
        {
            foreach (var entry in regEntries)
            {
                if (string.IsNullOrWhiteSpace(entry.SubKey) || entry.ValueName is null)
                    continue;
                if (!string.Equals(entry.Hive, "HKCU", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(entry.Hive, "HKLM", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (entry.UseBackupRestorePrivilege && string.Equals(entry.Hive, "HKLM", StringComparison.OrdinalIgnoreCase))
                {
                    if (!entry.Existed)
                        NativeAudioHelper.DeleteValueWithBackupRestore(entry.SubKey, entry.ValueName);
                    else if (entry.DWordValue.HasValue)
                        NativeAudioHelper.SetDwordWithBackupRestore(entry.SubKey, entry.ValueName, (uint)entry.DWordValue.Value);
                    continue;
                }

                using var root = OpenBaseKey(entry.Hive);
                if (!entry.Existed)
                {
                    using var key = root.OpenSubKey(entry.SubKey, writable: true);
                    key?.DeleteValue(entry.ValueName, throwOnMissingValue: false);
                }
                else
                {
                    using var key = root.CreateSubKey(entry.SubKey, writable: true);
                    if (key is null) continue;
                    WriteTypedRegistryValue(key, entry);
                }
            }

            // PowerCfg restore: preserve user's active power scheme, skip deleted schemes
            string? currentActive = PowerNative.GetActiveSchemeGuidString();
            var (applicablePwr, schemeToReactivate) = PlanPowerRestore(pwrEntries, currentActive, PowerNative.SchemeExists);
            foreach (var p in applicablePwr)
            {
                if (!PowerNative.TryWriteAndActivateAcValue(
                        p.SchemeGuid, p.SubGroupGuid, p.SettingGuid, p.AcValueIndex,
                        reactivateIfActive: false, out _))
                {
                    RunPowerCfg($"/setacvalueindex {p.SchemeGuid} {p.SubGroupGuid} {p.SettingGuid} {p.AcValueIndex}");
                }
            }
            if (!string.IsNullOrWhiteSpace(schemeToReactivate) && Guid.TryParse(schemeToReactivate, out var activeGuid))
            {
                if (!PowerNative.TryApplyScheme(activeGuid, out _))
                    RunPowerCfg($"/setactive {schemeToReactivate}");
            }

            // Services restore
            foreach (var s in svcEntries)
            {
                if (string.IsNullOrWhiteSpace(s.ServiceName) || !s.Existed || !s.OriginalStartType.HasValue)
                    continue;
                if (ServiceNative.ServiceExists(s.ServiceName))
                    ServiceNative.TrySetStartType(s.ServiceName, s.OriginalStartType.Value, stopIfRunning: false, out _);
            }

            // Scheduled Tasks restore
            foreach (var t in taskEntries)
            {
                if (string.IsNullOrWhiteSpace(t.TaskPath) || !t.Existed)
                    continue;
                ServiceNative.TrySetScheduledTaskEnabled(t.TaskPath, t.WasEnabled, out _);
            }

            // JSON / config files restore
            int fileDeleteWarnings = 0;
            foreach (var f in fileEntries)
            {
                if (string.IsNullOrWhiteSpace(f.FilePath)) continue;
                if (!f.Existed)
                {
                    if (File.Exists(f.FilePath))
                    {
                        try { File.Delete(f.FilePath); }
                        catch (Exception ex)
                        {
                            fileDeleteWarnings++;
                            DiagnosticLog.Warn("BackupManager.RestoreDeleteFile", ex, f.FilePath);
                        }
                    }
                }
                else if (f.OriginalContent is not null)
                {
                    WriteFileAtomic(f.FilePath, f.OriginalContent);
                }
            }

            // Display refresh rate restore
            foreach (var d in displayEntries)
            {
                if (string.IsNullOrWhiteSpace(d.DeviceName) || d.OriginalHz <= 0)
                    continue;
                if (!DisplayRefreshService.RestoreBackupEntry(d))
                    DiagnosticLog.Warn("BackupManager.RestoreDisplayMode", $"Ekran modu geri yüklenemedi: {d.DeviceName} @ {d.OriginalHz} Hz");
            }

            string doneMessage = fileDeleteWarnings > 0
                ? $"'{backup.ModuleTitle}' yedeği geri yüklendi ({fileDeleteWarnings} geçici dosya silinemedi, günlüğe kaydedildi)."
                : $"'{backup.ModuleTitle}' yedeği geri yüklendi.";
            return new OperationResult(true, doneMessage);
        }
        catch (UnauthorizedAccessException)
        {
            return new OperationResult(false, "Erişim engellendi. Yönetici olarak yeniden başlatın.", RequiresElevation: true);
        }
        catch (Exception ex)
        {
            return new OperationResult(false, $"Geri yükleme hatası: {ex.Message}");
        }
    }

    internal static void WriteTypedRegistryValue(RegistryKey key, RegistryBackupEntry entry)
    {
        string kind = entry.Kind ?? "String";
        if (string.Equals(kind, "DWord", StringComparison.OrdinalIgnoreCase) && entry.DWordValue.HasValue)
        {
            key.SetValue(entry.ValueName, entry.DWordValue.Value, RegistryValueKind.DWord);
        }
        else if (string.Equals(kind, "QWord", StringComparison.OrdinalIgnoreCase) && entry.QWordValue.HasValue)
        {
            key.SetValue(entry.ValueName, entry.QWordValue.Value, RegistryValueKind.QWord);
        }
        else if (string.Equals(kind, "ExpandString", StringComparison.OrdinalIgnoreCase))
        {
            key.SetValue(entry.ValueName, entry.StringValue ?? string.Empty, RegistryValueKind.ExpandString);
        }
        else if (string.Equals(kind, "MultiString", StringComparison.OrdinalIgnoreCase))
        {
            key.SetValue(entry.ValueName, entry.MultiStringValue ?? Array.Empty<string>(), RegistryValueKind.MultiString);
        }
        else if (string.Equals(kind, "Binary", StringComparison.OrdinalIgnoreCase))
        {
            byte[] bytes = string.IsNullOrEmpty(entry.BinaryBase64)
                ? Array.Empty<byte>()
                : Convert.FromBase64String(entry.BinaryBase64);
            key.SetValue(entry.ValueName, bytes, RegistryValueKind.Binary);
        }
        else
        {
            key.SetValue(entry.ValueName, entry.StringValue ?? string.Empty, RegistryValueKind.String);
        }
    }

    internal OptimizationBackup? BuildConsolidatedOldestBackup()
    {
        var backups = ListBackups()
            .OrderBy(b => b.CreatedAt)
            .ThenBy(b => b.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (backups.Count == 0) return null;

        var seenReg = new HashSet<(string Hive, string SubKey, string ValueName)>(new RegTupleComparer());
        var seenPwr = new HashSet<(string Scheme, string SubGroup, string Setting)>(new PwrTupleComparer());
        var seenSvc = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenTask = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenDisplay = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var regList = new List<RegistryBackupEntry>();
        var pwrList = new List<PowerCfgBackupEntry>();
        var svcList = new List<ServiceStartTypeBackupEntry>();
        var taskList = new List<ScheduledTaskBackupEntry>();
        var fileList = new List<JsonFileBackupEntry>();
        var displayList = new List<DisplayModeBackupEntry>();

        foreach (var summary in backups)
        {
            try
            {
                string raw = File.ReadAllText(summary.FilePath);
                var data = JsonSerializer.Deserialize<OptimizationBackup>(raw, JsonOptions);
                if (data is null) continue;

                foreach (var r in data.RegistryEntries ?? Enumerable.Empty<RegistryBackupEntry>())
                {
                    if (string.IsNullOrWhiteSpace(r.SubKey) || r.ValueName is null) continue;
                    if (!string.Equals(r.Hive, "HKCU", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(r.Hive, "HKLM", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var key = (r.Hive.Trim(), r.SubKey.Trim('\\'), r.ValueName);
                    if (seenReg.Add(key))
                        regList.Add(r);
                }

                foreach (var p in data.PowerCfgEntries ?? Enumerable.Empty<PowerCfgBackupEntry>())
                {
                    if (!IsValidGuid(p.SchemeGuid) || !IsValidGuid(p.SubGroupGuid) || !IsValidGuid(p.SettingGuid) || p.AcValueIndex < 0)
                        continue;

                    var key = (p.SchemeGuid.Trim(), p.SubGroupGuid.Trim(), p.SettingGuid.Trim());
                    if (seenPwr.Add(key))
                        pwrList.Add(p);
                }

                foreach (var s in data.ServiceEntries ?? Enumerable.Empty<ServiceStartTypeBackupEntry>())
                {
                    if (string.IsNullOrWhiteSpace(s.ServiceName)) continue;
                    if (seenSvc.Add(s.ServiceName.Trim()))
                        svcList.Add(s);
                }

                foreach (var t in data.ScheduledTaskEntries ?? Enumerable.Empty<ScheduledTaskBackupEntry>())
                {
                    if (string.IsNullOrWhiteSpace(t.TaskPath)) continue;
                    if (seenTask.Add(t.TaskPath.Trim()))
                        taskList.Add(t);
                }

                foreach (var f in data.JsonFileEntries ?? Enumerable.Empty<JsonFileBackupEntry>())
                {
                    if (string.IsNullOrWhiteSpace(f.FilePath)) continue;
                    if (seenFile.Add(f.FilePath.Trim()))
                        fileList.Add(f);
                }

                foreach (var d in data.DisplayModeEntries ?? Enumerable.Empty<DisplayModeBackupEntry>())
                {
                    if (string.IsNullOrWhiteSpace(d.DeviceName)) continue;
                    if (seenDisplay.Add(d.DeviceName.Trim()))
                        displayList.Add(d);
                }
            }
            catch (Exception ex)
            {
                DiagnosticLog.Warn("BackupManager.BuildConsolidatedOldestBackup", ex, summary.FilePath);
            }
        }

        int total = regList.Count + pwrList.Count + svcList.Count + taskList.Count + fileList.Count + displayList.Count;
        if (total == 0)
            return null;

        bool requiresAdmin = regList.Any(r => string.Equals(r.Hive, "HKLM", StringComparison.OrdinalIgnoreCase))
            || pwrList.Count > 0 || svcList.Count > 0 || taskList.Count > 0;

        return new OptimizationBackup
        {
            Id = "consolidated_oldest",
            ModuleId = "consolidated_oldest",
            ModuleTitle = $"Tüm Sistem ({total} en eski kayıt)",
            CreatedAt = backups[0].CreatedAt,
            RequiresAdmin = requiresAdmin,
            RegistryEntries = regList,
            PowerCfgEntries = pwrList,
            ServiceEntries = svcList,
            ScheduledTaskEntries = taskList,
            JsonFileEntries = fileList,
            DisplayModeEntries = displayList
        };
    }

    public OperationResult RestoreAll(bool isAdmin, bool isCrossAccountElevation = false)
    {
        var backups = ListBackups();
        if (backups.Count == 0)
            return new OperationResult(false, "Geri yüklenecek kayıtlı yedek bulunamadı.");

        var consolidated = BuildConsolidatedOldestBackup();
        if (consolidated is null)
            return new OperationResult(false, "Yedek dosyalarında geri yüklenecek geçerli kayıt bulunamadı.");

        return RestoreBackup(consolidated, isAdmin, isCrossAccountElevation);
    }

    private sealed class RegTupleComparer : IEqualityComparer<(string Hive, string SubKey, string ValueName)>
    {
        public bool Equals((string Hive, string SubKey, string ValueName) x, (string Hive, string SubKey, string ValueName) y) =>
            string.Equals(x.Hive, y.Hive, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.SubKey, y.SubKey, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.ValueName, y.ValueName, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string Hive, string SubKey, string ValueName) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Hive),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.SubKey),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.ValueName));
    }

    private sealed class PwrTupleComparer : IEqualityComparer<(string Scheme, string SubGroup, string Setting)>
    {
        public bool Equals((string Scheme, string SubGroup, string Setting) x, (string Scheme, string SubGroup, string Setting) y) =>
            string.Equals(x.Scheme, y.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.SubGroup, y.SubGroup, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.Setting, y.Setting, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string Scheme, string SubGroup, string Setting) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Scheme),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.SubGroup),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Setting));
    }

    internal static string FormatReadableEntryLabel(string valueName, Dictionary<string, int> fileNameCounts)
    {
        if (valueName.StartsWith("{1da5d803-d492-4edd-8c23-e0c0ffee7f0e}", StringComparison.OrdinalIgnoreCase))
            return "Ses Efektleri (DisableSysFx)";

        if (valueName.Contains('\\'))
        {
            string fileName = Path.GetFileName(valueName);
            string? dir = Path.GetDirectoryName(valueName);
            string parent = string.IsNullOrWhiteSpace(dir) ? string.Empty : Path.GetFileName(dir);
            bool hasCollision = fileNameCounts.TryGetValue(fileName, out int cnt) && cnt > 1;
            bool isVersionedParent = !string.IsNullOrEmpty(parent)
                && (parent.StartsWith("app-", StringComparison.OrdinalIgnoreCase)
                    || char.IsDigit(parent[0])
                    || parent.StartsWith("cef.", StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrEmpty(parent) && (hasCollision || isVersionedParent))
                return $@"{parent}\{fileName}";

            return fileName;
        }

        if (valueName.StartsWith("SpotifyAB.SpotifyMusic", StringComparison.OrdinalIgnoreCase))
            return "Spotify (Store)";
        if (valueName.StartsWith("AppleInc.AppleMusic", StringComparison.OrdinalIgnoreCase))
            return "Apple Music (Store)";

        return valueName;
    }

    internal static string SanitizeProfilePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(userProfile)
            && path.StartsWith(userProfile, StringComparison.OrdinalIgnoreCase))
        {
            return "%USERPROFILE%" + path[userProfile.Length..];
        }
        return path;
    }

    internal static bool IsValidGuid(string? value) =>
        !string.IsNullOrWhiteSpace(value) && Guid.TryParse(value, out _);

    private static RegistryKey OpenBaseKey(string hive)
    {
        return string.Equals(hive, "HKLM", StringComparison.OrdinalIgnoreCase)
            ? RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
            : RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
    }

    private static string SanitizeFileName(string input)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(input.Length);
        foreach (char c in input)
            sb.Append(invalid.Contains(c) ? '_' : c);
        return sb.ToString();
    }

    internal static (int ExitCode, string Output) RunPowerCfg(string args)
    {
        try
        {
            string exePath = Path.Combine(Environment.SystemDirectory, "powercfg.exe");
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = args,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var proc = Process.Start(psi);
            if (proc is null) return (-1, string.Empty);

            var errTask = proc.StandardError.ReadToEndAsync();
            string output = proc.StandardOutput.ReadToEnd();
            if (!proc.WaitForExit(5000))
            {
                try { proc.Kill(); }
                catch (Exception ex) { DiagnosticLog.Debug("BackupManager.RunPowerCfg.Kill", ex, args); }
                return (-1, string.Empty);
            }
            try { errTask.Wait(500); }
            catch (Exception ex) { DiagnosticLog.Debug("BackupManager.RunPowerCfg.ErrWait", ex, args); }
            return (proc.ExitCode, output);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("BackupManager.RunPowerCfg", ex, args);
            return (-1, string.Empty);
        }
    }
}
