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
    public string? StringValue { get; set; }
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

public sealed class OptimizationBackup
{
    public string Id { get; set; } = string.Empty;
    public string ModuleId { get; set; } = string.Empty;
    public string ModuleTitle { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public bool RequiresAdmin { get; set; }
    public List<RegistryBackupEntry> RegistryEntries { get; set; } = new();
    public List<PowerCfgBackupEntry> PowerCfgEntries { get; set; } = new();
}

public sealed record BackupSummary(
    string FilePath,
    string FileName,
    string ModuleId,
    string ModuleTitle,
    DateTime CreatedAt,
    bool RequiresAdmin,
    int ItemCount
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
    string? RestorePointNote = null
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

    private static readonly JsonSerializerOptions JsonOptions = new()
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
                    catch
                    {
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
                catch
                {
                }
            }
        }
        catch
        {
        }
        return copied;
    }

    public string TryCreateDailyRestorePoint(bool isAdmin, string description = "TrueTick v1.0.0-beta")
    {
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
        catch
        {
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
                    File.WriteAllText(_restoreStatePath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                }
                catch
                {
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
        bool useBackupRestorePrivilege = false)
    {
        var entry = new RegistryBackupEntry
        {
            Hive = hive,
            SubKey = subKey,
            ValueName = valueName,
            Existed = false,
            UseBackupRestorePrivilege = useBackupRestorePrivilege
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
            if (kind == RegistryValueKind.DWord)
            {
                entry.Kind = "DWord";
                entry.DWordValue = Convert.ToInt32(val);
            }
            else
            {
                entry.Kind = "String";
                entry.StringValue = val.ToString() ?? string.Empty;
            }
        }
        catch
        {
        }

        return entry;
    }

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
        File.WriteAllText(path, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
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

                int count = (data.RegistryEntries?.Count ?? 0) + (data.PowerCfgEntries?.Count ?? 0);
                list.Add(new BackupSummary(
                    FilePath: file,
                    FileName: Path.GetFileName(file),
                    ModuleId: data.ModuleId,
                    ModuleTitle: string.IsNullOrWhiteSpace(data.ModuleTitle) ? data.ModuleId : data.ModuleTitle,
                    CreatedAt: data.CreatedAt,
                    RequiresAdmin: data.RequiresAdmin,
                    ItemCount: count));
            }
            catch
            {
            }
        }

        list.Sort((a, b) => b.CreatedAt.CompareTo(a.CreatedAt));
        return list;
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

            // Dosya adı çakışmalarını önceden tespit et (ör. app-1.0.9271\Discord.exe vs Discord\Discord.exe)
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
                string origStr = !r.Existed
                    ? "(Yok — silinecek)"
                    : (r.Kind == "DWord" ? (r.DWordValue?.ToString() ?? "—") : (r.StringValue ?? ""));
                string liveStr = !live.Existed
                    ? "(Yok)"
                    : (live.Kind == "DWord" ? (live.DWordValue?.ToString() ?? "—") : (live.StringValue ?? ""));

                string displayLabel = FormatReadableEntryLabel(r.ValueName, fileNameCounts);
                string techPath = r.ValueName.StartsWith("{", StringComparison.Ordinal)
                    ? $@"{r.Hive}\{r.SubKey}\{r.ValueName}"
                    : (r.ValueName.Contains('\\') ? SanitizeProfilePath(r.ValueName) : $@"{r.Hive}\{r.SubKey}");

                rows.Add(new BackupDiffRow(
                    ItemName: displayLabel,
                    BackupOriginalValue: origStr,
                    CurrentLiveValue: liveStr,
                    TargetPath: techPath));
            }

            foreach (var p in pwrEntries)
            {
                if (!IsValidGuid(p.SchemeGuid) || !IsValidGuid(p.SubGroupGuid) || !IsValidGuid(p.SettingGuid))
                    continue;
                int? liveVal = OptimizationEngine.ReadPowerCfgAcIndex(p.SchemeGuid, p.SubGroupGuid, p.SettingGuid);
                rows.Add(new BackupDiffRow(
                    ItemName: string.IsNullOrWhiteSpace(p.Label) ? p.SettingGuid : p.Label,
                    BackupOriginalValue: $"AC={p.AcValueIndex}",
                    CurrentLiveValue: liveVal.HasValue ? $"AC={liveVal.Value}" : "—",
                    TargetPath: $"powercfg {p.SubGroupGuid}\\{p.SettingGuid}"));
            }
        }
        catch
        {
        }

        return rows;
    }

    public OptimizationBackup? FindLatestForModule(string moduleId, out string? filePath)
    {
        return FindLatestEntriesForModule(moduleId, out filePath);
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

                if (string.Equals(data.ModuleId, moduleId, StringComparison.OrdinalIgnoreCase))
                {
                    filePath = summary.FilePath;
                    return data;
                }

                var regHits = (data.RegistryEntries ?? new List<RegistryBackupEntry>())
                    .Where(r => string.Equals(r.SourceModuleId, moduleId, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                var pwrHits = (data.PowerCfgEntries ?? new List<PowerCfgBackupEntry>())
                    .Where(p => string.Equals(p.SourceModuleId, moduleId, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (regHits.Count > 0 || pwrHits.Count > 0)
                {
                    filePath = summary.FilePath;
                    return new OptimizationBackup
                    {
                        Id = data.Id,
                        ModuleId = moduleId,
                        ModuleTitle = $"{moduleId} (paket yedeğinden)",
                        CreatedAt = data.CreatedAt,
                        RequiresAdmin = regHits.Any(r => string.Equals(r.Hive, "HKLM", StringComparison.OrdinalIgnoreCase)) || pwrHits.Count > 0,
                        RegistryEntries = regHits,
                        PowerCfgEntries = pwrHits
                    };
                }
            }
            catch
            {
            }
        }
        return null;
    }

    public OperationResult RestoreBackupFile(string filePath, bool isAdmin)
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

        return RestoreBackup(backup, isAdmin);
    }

    public OperationResult RestoreBackup(OptimizationBackup backup, bool isAdmin)
    {

        var regEntries = backup.RegistryEntries ?? new List<RegistryBackupEntry>();
        var pwrEntries = backup.PowerCfgEntries ?? new List<PowerCfgBackupEntry>();
        if (regEntries.Count == 0 && pwrEntries.Count == 0)
            return new OperationResult(false, "Yedek dosyasında geri yüklenecek geçerli kayıt bulunamadı.");

        bool needsAdmin = backup.RequiresAdmin
            || regEntries.Any(r => string.Equals(r.Hive, "HKLM", StringComparison.OrdinalIgnoreCase))
            || pwrEntries.Count > 0;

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
                    if (string.Equals(entry.Kind, "DWord", StringComparison.OrdinalIgnoreCase) && entry.DWordValue.HasValue)
                    {
                        key.SetValue(entry.ValueName, entry.DWordValue.Value, RegistryValueKind.DWord);
                    }
                    else
                    {
                        key.SetValue(entry.ValueName, entry.StringValue ?? string.Empty, RegistryValueKind.String);
                    }
                }
            }

            var touchedSchemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in pwrEntries)
            {
                if (!IsValidGuid(p.SchemeGuid) || !IsValidGuid(p.SubGroupGuid) || !IsValidGuid(p.SettingGuid) || p.AcValueIndex < 0)
                    continue;
                RunPowerCfg($"/setacvalueindex {p.SchemeGuid} {p.SubGroupGuid} {p.SettingGuid} {p.AcValueIndex}");
                touchedSchemes.Add(p.SchemeGuid);
            }
            foreach (var sch in touchedSchemes)
            {
                RunPowerCfg($"/setactive {sch}");
            }

            return new OperationResult(true, $"'{backup.ModuleTitle}' yedeği geri yüklendi.");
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

    internal OptimizationBackup? BuildConsolidatedOldestBackup()
    {
        var backups = ListBackups()
            .OrderBy(b => b.CreatedAt)
            .ThenBy(b => b.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (backups.Count == 0) return null;

        var seenReg = new HashSet<(string Hive, string SubKey, string ValueName)>(new RegTupleComparer());
        var seenPwr = new HashSet<(string Scheme, string SubGroup, string Setting)>(new PwrTupleComparer());
        var regList = new List<RegistryBackupEntry>();
        var pwrList = new List<PowerCfgBackupEntry>();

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
            }
            catch
            {
            }
        }

        if (regList.Count == 0 && pwrList.Count == 0)
            return null;

        bool requiresAdmin = regList.Any(r => string.Equals(r.Hive, "HKLM", StringComparison.OrdinalIgnoreCase))
            || pwrList.Count > 0;

        return new OptimizationBackup
        {
            Id = "consolidated_oldest",
            ModuleId = "consolidated_oldest",
            ModuleTitle = $"Tüm Sistem ({regList.Count + pwrList.Count} en eski kayıt)",
            CreatedAt = backups[0].CreatedAt,
            RequiresAdmin = requiresAdmin,
            RegistryEntries = regList,
            PowerCfgEntries = pwrList
        };
    }

    public OperationResult RestoreAll(bool isAdmin)
    {
        var backups = ListBackups();
        if (backups.Count == 0)
            return new OperationResult(false, "Geri yüklenecek kayıtlı yedek bulunamadı.");

        var consolidated = BuildConsolidatedOldestBackup();
        if (consolidated is null)
            return new OperationResult(false, "Yedek dosyalarında geri yüklenecek geçerli kayıt bulunamadı.");

        return RestoreBackup(consolidated, isAdmin);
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
                try { proc.Kill(); } catch { }
                return (-1, string.Empty);
            }
            try { errTask.Wait(500); } catch { }
            return (proc.ExitCode, output);
        }
        catch
        {
            return (-1, string.Empty);
        }
    }
}
