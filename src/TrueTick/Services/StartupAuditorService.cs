using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace TrueTick.Services;

public enum StartupEntrySource
{
    HkcuRun,
    HklmRun,
    HklmRun32,
    UserStartupFolder,
    CommonStartupFolder
}

public enum StartupCriticality
{
    Normal,
    Critical
}

public sealed record StartupEntry(
    string Id,
    string Name,
    string Command,
    StartupEntrySource Source,
    string RegistryHiveName,
    string ApprovedSubKey,
    string ApprovedValueName,
    bool IsEnabled,
    StartupCriticality Criticality,
    string? CriticalReason
)
{
    public bool RequiresAdmin => Source is StartupEntrySource.HklmRun
        or StartupEntrySource.HklmRun32
        or StartupEntrySource.CommonStartupFolder;

    public bool IsHkcu => Source is StartupEntrySource.HkcuRun
        or StartupEntrySource.UserStartupFolder;

    public bool IsCritical => Criticality == StartupCriticality.Critical;

    public string SourceLabel => Source switch
    {
        StartupEntrySource.HkcuRun => Strings.StartupSourceHkcuRun,
        StartupEntrySource.HklmRun => Strings.StartupSourceHklmRun,
        StartupEntrySource.HklmRun32 => Strings.StartupSourceHklmRun32,
        StartupEntrySource.UserStartupFolder => Strings.StartupSourceUserFolder,
        _ => Strings.StartupSourceCommonFolder
    };
}

public sealed record ReadOnlyScheduledTaskItem(
    string TaskName,
    string TaskPath,
    string Status,
    string AuthorOrRunAs,
    string CommandSummary
);

public enum ScheduledTasksReadStatus
{
    Ok,
    TimedOut,
    Failed
}

public sealed record StartupAuditSnapshot(
    DateTime ScannedAt,
    IReadOnlyList<StartupEntry> StartupEntries,
    IReadOnlyList<ReadOnlyScheduledTaskItem> ScheduledTasks,
    ScheduledTasksReadStatus ScheduledTasksStatus = ScheduledTasksReadStatus.Ok,
    string? ScheduledTasksErrorDetail = null
)
{
    public bool HasScheduledTasksWarning => ScheduledTasksStatus != ScheduledTasksReadStatus.Ok;

    public string? GetLocalizedScheduledTasksWarning() => ScheduledTasksStatus switch
    {
        ScheduledTasksReadStatus.TimedOut => Strings.StartupTasksTimeoutWarningFormat(StartupAuditorService.ScheduledTasksTimeoutMs),
        ScheduledTasksReadStatus.Failed => Strings.StartupTasksReadFailedWarningFormat(ScheduledTasksErrorDetail),
        _ => null
    };
}

/// <summary>
/// Başlangıç Denetçisi (B5):
/// - HKCU/HKLM Run + Başlangıç klasörlerini StartupApproved ikili bayrağıyla yedekli kapatır/açar.
/// - Ses/GPU sürücü yardımcıları, güvenlik yazılımları ve OEM servislerini "Kritik" etiketiyle korur.
/// - Zamanlanmış Görevleri yalnızca salt-okunur listeler.
/// - Farklı hesapla yönetici yükseltmesinde HKCU yazımını engeller.
/// </summary>
public static class StartupAuditorService
{
    public const string BackupModuleId = "startup_auditor";
    internal const int ScheduledTasksTimeoutMs = 10_000;

    public const string HkcuRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string HklmRunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    public const string HklmRun32Key = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";

    public const string HkcuApprovedRunKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    public const string HklmApprovedRunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    public const string HklmApprovedRun32Key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32";
    public const string HkcuApprovedFolderKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";
    public const string HklmApprovedFolderKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

    private sealed record CriticalRule(string Token, string Reason);

    private static readonly CriticalRule[] CriticalRules =
    {
        // Güvenlik yazılımları & anti-cheat çekirdek tepsisi
        new("securityhealth", "Windows Güvenliği"),
        new("msascui", "Windows Güvenliği"),
        new("defender", "Güvenlik yazılımı"),
        new("vgtray", "Güvenlik / Anti-cheat tepsi yardımcısı"),
        new("bitdefender", "Güvenlik yazılımı"),
        new("kaspersky", "Güvenlik yazılımı"),
        new("eset", "Güvenlik yazılımı"),
        new("egui", "Güvenlik yazılımı"),
        new("malwarebytes", "Güvenlik yazılımı"),
        new("avast", "Güvenlik yazılımı"),
        new("avgui", "Güvenlik yazılımı"),
        new("norton", "Güvenlik yazılımı"),
        new("mcafee", "Güvenlik yazılımı"),
        new("crowdstrike", "Güvenlik yazılımı"),
        new("sentinel", "Güvenlik yazılımı"),

        // Ses sürücü yardımcıları
        new("rtkaud", "Ses sürücü yardımcısı"),
        new("ravcpl", "Ses sürücü yardımcısı"),
        new("realtek", "Ses sürücü yardımcısı"),
        new("nahimic", "Ses sürücü yardımcısı"),
        new("waves", "Ses sürücü yardımcısı"),
        new("maxxaudio", "Ses sürücü yardımcısı"),
        new("dolby", "Ses sürücü yardımcısı"),
        new("dtsaudio", "Ses sürücü yardımcısı"),
        new("steelseries", "Ses / çevre birimi yazılımı"),
        new("lghub", "Ses / çevre birimi yazılımı"),
        new("logioptions", "Çevre birimi yazılımı"),
        new("razer", "Ses / çevre birimi yazılımı"),
        new("icue", "Çevre birimi yazılımı"),

        // GPU sürücü yardımcıları
        new("nvidia", "GPU sürücü yardımcısı"),
        new("nvbackend", "GPU sürücü yardımcısı"),
        new("nvcontainer", "GPU sürücü yardımcısı"),
        new("radeon", "GPU sürücü yardımcısı"),
        new("amdsoftware", "GPU sürücü yardımcısı"),
        new("cncmd", "GPU sürücü yardımcısı"),
        new("igfx", "GPU sürücü yardımcısı"),
        new("intelgraphics", "GPU sürücü yardımcısı"),

        // OEM sistem / fan / güç kontrol yazılımları
        new("armourycrate", "OEM sistem servisi"),
        new("ghelper", "OEM sistem servisi"),
        new("lenovo", "OEM sistem servisi"),
        new("vantage", "OEM sistem servisi"),
        new("legion", "OEM sistem servisi"),
        new("omen", "OEM sistem servisi"),
        new("hpcommand", "OEM sistem servisi"),
        new("dell", "OEM sistem servisi"),
        new("predator", "OEM sistem servisi"),
        new("nitrosense", "OEM sistem servisi"),
        new("msicenter", "OEM sistem servisi"),
        new("dragoncenter", "OEM sistem servisi"),
        new("gigabyte", "OEM sistem servisi"),
        new("asus", "OEM sistem servisi"),
        new("acer", "OEM sistem servisi")
    };

    // ---- Pure testable StartupApproved binary helpers ----

    public static bool IsStartupApprovedEnabled(byte[]? approvedBytes)
    {
        if (approvedBytes is null || approvedBytes.Length == 0)
            return true;

        // Windows Task Manager / StartupApproved kuralı:
        // İlk bayt 0x02 veya 0x06 (çift değerler) => Etkin; 0x03, 0x07 vb. (tek değerler) => Devre dışı
        return approvedBytes[0] == 0x02 || approvedBytes[0] == 0x06 || (approvedBytes[0] & 0x01) == 0;
    }

    public static byte[] BuildStartupApprovedBytes(bool enable, DateTime? utcNow = null)
    {
        var payload = new byte[12];
        if (enable)
        {
            payload[0] = 0x02;
            return payload;
        }

        payload[0] = 0x03;
        long fileTime = (utcNow ?? DateTime.UtcNow).ToFileTimeUtc();
        byte[] ftBytes = BitConverter.GetBytes(fileTime);
        Buffer.BlockCopy(ftBytes, 0, payload, 4, Math.Min(8, ftBytes.Length));
        return payload;
    }

    public static string LocalizeCriticalReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return Strings.StartupCriticalBadge;

        return reason switch
        {
            "Windows Güvenliği" => Strings.StartupCritWindowsSecurity,
            "Güvenlik yazılımı" => Strings.StartupCritSecuritySoftware,
            "Güvenlik / Anti-cheat tepsi yardımcısı" => Strings.StartupCritAntiCheatTray,
            "Ses sürücü yardımcısı" => Strings.StartupCritAudioDriver,
            "Ses / çevre birimi yazılımı" => Strings.StartupCritAudioPeripheral,
            "Çevre birimi yazılımı" => Strings.StartupCritPeripheral,
            "GPU sürücü yardımcısı" => Strings.StartupCritGpuDriver,
            "OEM sistem servisi" => Strings.StartupCritOemService,
            _ => reason
        };
    }

    public static string LocalizeScheduledTaskStatus(string? rawStatus)
    {
        if (string.IsNullOrWhiteSpace(rawStatus))
            return "—";

        string norm = rawStatus.Trim();
        if (norm == "—")
            return "—";

        if (norm.Equals("Ready", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("Hazır", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("Hazir", StringComparison.OrdinalIgnoreCase))
            return Strings.ScheduledTaskStatusReady;

        if (norm.Equals("Running", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("Çalışıyor", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("Calisiyor", StringComparison.OrdinalIgnoreCase))
            return Strings.ScheduledTaskStatusRunning;

        if (norm.Equals("Disabled", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("Devre Dışı", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("Devre Disi", StringComparison.OrdinalIgnoreCase))
            return Strings.ScheduledTaskStatusDisabled;

        if (norm.Equals("Queued", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("Kuyruğa Alındı", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("Kuyruga Alindi", StringComparison.OrdinalIgnoreCase))
            return Strings.ScheduledTaskStatusQueued;

        if (norm.Equals("Unknown", StringComparison.OrdinalIgnoreCase)
            || norm.Equals("Bilinmiyor", StringComparison.OrdinalIgnoreCase))
            return Strings.ScheduledTaskStatusUnknown;

        return norm;
    }

    public static (StartupCriticality Criticality, string? Reason) ClassifyCriticality(
        string? name,
        string? command,
        string? userProfileOverride = null)
    {
        string normalizedCommand = NormalizeUserProfileInCommand(command, userProfileOverride);
        string haystack = $"{name ?? string.Empty} {normalizedCommand}".ToLowerInvariant();
        foreach (var rule in CriticalRules)
        {
            if (haystack.Contains(rule.Token, StringComparison.Ordinal))
                return (StartupCriticality.Critical, rule.Reason);
        }
        return (StartupCriticality.Normal, null);
    }

    internal static string NormalizeUserProfileInCommand(string? command, string? userProfileOverride = null)
    {
        if (string.IsNullOrWhiteSpace(command))
            return string.Empty;

        string profile = string.IsNullOrWhiteSpace(userProfileOverride)
            ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            : userProfileOverride.Trim();

        if (string.IsNullOrWhiteSpace(profile))
            return command;

        string trimmed = profile.TrimEnd('\\', '/');
        if (trimmed.Length < 4)
            return command;

        string result = command.Replace(trimmed, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
        string slashVariant = trimmed.Replace('\\', '/');
        if (!string.Equals(slashVariant, trimmed, StringComparison.OrdinalIgnoreCase))
            result = result.Replace(slashVariant, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);

        return result;
    }

    // ---- Read-only scan ----

    public static StartupAuditSnapshot ScanAll()
    {
        var orderedEntries = ScanStartupEntriesOnly();
        var (scheduledTasks, tasksStatus, tasksError) = ReadScheduledTasksReadOnly();
        return new StartupAuditSnapshot(DateTime.Now, orderedEntries, scheduledTasks, tasksStatus, tasksError);
    }

    /// <summary>
    /// Başlangıç girdisi kapatma/açma sonrası salt-okunur zamanlanmış görevleri (schtasks.exe /v)
    /// baştan çalıştırmadan yalnızca hızlı kayıt/klasör başlangıç girdilerini yeniler.
    /// </summary>
    public static StartupAuditSnapshot ScanStartupEntriesPreservingTasks(
        StartupAuditSnapshot? previousSnapshot,
        Func<IReadOnlyList<StartupEntry>>? readEntriesOverride = null)
    {
        if (previousSnapshot is null && readEntriesOverride is null)
            return ScanAll();

        var orderedEntries = readEntriesOverride is not null
            ? readEntriesOverride()
            : ScanStartupEntriesOnly();

        if (previousSnapshot is null)
            return new StartupAuditSnapshot(DateTime.Now, orderedEntries, Array.Empty<ReadOnlyScheduledTaskItem>());

        return new StartupAuditSnapshot(
            ScannedAt: DateTime.Now,
            StartupEntries: orderedEntries,
            ScheduledTasks: previousSnapshot.ScheduledTasks,
            ScheduledTasksStatus: previousSnapshot.ScheduledTasksStatus,
            ScheduledTasksErrorDetail: previousSnapshot.ScheduledTasksErrorDetail);
    }

    private static List<StartupEntry> ScanStartupEntriesOnly()
    {
        var entries = new List<StartupEntry>();

        ReadRunKeyEntries(entries, RegistryHive.CurrentUser, "HKCU", HkcuRunKey, HkcuApprovedRunKey, StartupEntrySource.HkcuRun);
        ReadRunKeyEntries(entries, RegistryHive.LocalMachine, "HKLM", HklmRunKey, HklmApprovedRunKey, StartupEntrySource.HklmRun);
        ReadRunKeyEntries(entries, RegistryHive.LocalMachine, "HKLM", HklmRun32Key, HklmApprovedRun32Key, StartupEntrySource.HklmRun32);

        ReadStartupFolderEntries(
            entries,
            Environment.GetFolderPath(Environment.SpecialFolder.Startup),
            RegistryHive.CurrentUser,
            "HKCU",
            HkcuApprovedFolderKey,
            StartupEntrySource.UserStartupFolder);

        ReadStartupFolderEntries(
            entries,
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup),
            RegistryHive.LocalMachine,
            "HKLM",
            HklmApprovedFolderKey,
            StartupEntrySource.CommonStartupFolder);

        return entries
            .OrderBy(e => e.IsCritical ? 1 : 0)
            .ThenByDescending(e => e.IsEnabled)
            .ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    // ---- Backup-protected StartupApproved toggle ----

    public static OperationResult SetEntryEnabled(
        StartupEntry entry,
        bool enable,
        BackupManager backupManager,
        bool isAdmin,
        bool isCrossAccountElevation,
        Func<string, string, string, RegistryBackupEntry>? captureOverride = null,
        Action<string, string, string, byte[]>? writeBinaryOverride = null,
        DateTime? utcNowOverride = null)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(backupManager);

        if (entry.IsCritical && !enable)
            return new OperationResult(false, Strings.StartupCriticalProtectedMessage(entry.Name, LocalizeCriticalReason(entry.CriticalReason)));

        if (entry.IsHkcu && isCrossAccountElevation)
            return new OperationResult(false, Strings.CrossAccountHkcuBlockedMessage(entry.Name), RequiresElevation: false);

        if (entry.RequiresAdmin && !isAdmin)
            return new OperationResult(false, Strings.StartupAdminRequiredMessage(entry.Name), RequiresElevation: true);

        try
        {
            var backupEntry = captureOverride is not null
                ? captureOverride(entry.RegistryHiveName, entry.ApprovedSubKey, entry.ApprovedValueName)
                : BackupManager.CaptureRegistryValue(entry.RegistryHiveName, entry.ApprovedSubKey, entry.ApprovedValueName, false, BackupModuleId);

            byte[] payload = BuildStartupApprovedBytes(enable, utcNowOverride);

            if (writeBinaryOverride is not null)
                writeBinaryOverride(entry.RegistryHiveName, entry.ApprovedSubKey, entry.ApprovedValueName, payload);
            else
                WriteApprovedBinary(entry.RegistryHiveName, entry.ApprovedSubKey, entry.ApprovedValueName, payload);

            var backup = new OptimizationBackup
            {
                ModuleId = BackupModuleId,
                ModuleTitle = $"{Strings.StartupBackupTitle}: {entry.Name}",
                CreatedAt = DateTime.Now,
                RequiresAdmin = entry.RequiresAdmin,
                RegistryEntries = new List<RegistryBackupEntry> { backupEntry }
            };
            string savedPath = backupManager.SaveBackup(backup);

            string stateText = enable ? Strings.StartupStateEnabled : Strings.StartupStateDisabled;
            return new OperationResult(
                Success: true,
                Message: Strings.StartupToggleSuccessFormat(entry.Name, stateText),
                BackupFilePath: savedPath,
                ProofSummaryLines: new[] { Strings.StartupToggleProofFormat(entry.SourceLabel, entry.Name, stateText) });
        }
        catch (UnauthorizedAccessException ex)
        {
            if (!isAdmin)
                return new OperationResult(false, Strings.StartupAdminRequiredMessage(entry.Name), RequiresElevation: true);
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "StartupAuditorService.SetEntryEnabled");
        }
        catch (Exception ex)
        {
            DiagnosticLog.Error("StartupAuditorService.SetEntryEnabled", ex, entry.Name);
            return new OperationResult(false, Strings.UnexpectedErrorToastFormat(ex.Message));
        }
    }

    // ---- Pure testable Scheduled Tasks CSV parser (read-only) ----

    public static IReadOnlyList<ReadOnlyScheduledTaskItem> ParseScheduledTasksCsv(string csvOutput, int maxItems = 40)
    {
        var results = new List<ReadOnlyScheduledTaskItem>();
        if (string.IsNullOrWhiteSpace(csvOutput))
            return results;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var reader = new StringReader(csvOutput);
        string? headerLine = reader.ReadLine();
        if (headerLine is null)
            return results;

        var headers = ParseCsvLine(headerLine);
        if (headers.Count < 4)
            return results;

        // schtasks /query /fo CSV /v kolon konumları dile göre başlık metni değişse de sabit sıradadır:
        // [0] HostName, [1] TaskName, [2] Next Run Time, [3] Status, [4] Logon Mode, ... [7] Author, [8] Task To Run
        int idxTaskName = 1;
        int idxStatus = 3;
        int idxAuthor = headers.Count > 7 ? 7 : -1;
        int idxAction = headers.Count > 8 ? 8 : -1;

        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var cols = ParseCsvLine(line);
            if (cols.Count <= idxStatus) continue;

            string taskPath = cols[idxTaskName].Trim();
            if (string.IsNullOrWhiteSpace(taskPath) || !taskPath.StartsWith('\\'))
                continue;

            // Gürültülü dahili Microsoft/Windows alt görevlerini filtrele; üçüncü parti / kök görevleri öne çıkar
            if (taskPath.StartsWith(@"\Microsoft\Windows\", StringComparison.OrdinalIgnoreCase))
                continue;

            if (!seen.Add(taskPath))
                continue;

            string status = cols[idxStatus].Trim();
            string author = idxAuthor >= 0 && idxAuthor < cols.Count ? cols[idxAuthor].Trim() : string.Empty;
            string action = idxAction >= 0 && idxAction < cols.Count ? cols[idxAction].Trim() : string.Empty;
            string shortName = taskPath.TrimStart('\\');
            int lastSlash = shortName.LastIndexOf('\\');
            if (lastSlash >= 0 && lastSlash + 1 < shortName.Length)
                shortName = shortName[(lastSlash + 1)..];

            results.Add(new ReadOnlyScheduledTaskItem(
                TaskName: shortName,
                TaskPath: taskPath,
                Status: string.IsNullOrWhiteSpace(status) ? "—" : status,
                AuthorOrRunAs: string.IsNullOrWhiteSpace(author) ? "—" : author,
                CommandSummary: string.IsNullOrWhiteSpace(action) ? "—" : action));

            if (results.Count >= maxItems)
                break;
        }

        return results.OrderBy(t => t.TaskName, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static List<string> ParseCsvLine(string line)
    {
        var cols = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                cols.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(c);
            }
        }
        cols.Add(sb.ToString());
        return cols;
    }

    private static void ReadRunKeyEntries(
        List<StartupEntry> target,
        RegistryHive hive,
        string hiveName,
        string runSubKey,
        string approvedSubKey,
        StartupEntrySource source)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var runKey = root.OpenSubKey(runSubKey, writable: false);
            if (runKey is null) return;

            using var appKey = root.OpenSubKey(approvedSubKey, writable: false);
            foreach (string valueName in runKey.GetValueNames())
            {
                if (string.IsNullOrWhiteSpace(valueName)) continue;
                string command = runKey.GetValue(valueName)?.ToString() ?? string.Empty;
                byte[]? approvedBytes = appKey?.GetValue(valueName) as byte[];
                bool isEnabled = IsStartupApprovedEnabled(approvedBytes);
                var (crit, reason) = ClassifyCriticality(valueName, command);

                target.Add(new StartupEntry(
                    Id: $"{source}:{valueName}",
                    Name: valueName.Trim(),
                    Command: command.Trim(),
                    Source: source,
                    RegistryHiveName: hiveName,
                    ApprovedSubKey: approvedSubKey,
                    ApprovedValueName: valueName,
                    IsEnabled: isEnabled,
                    Criticality: crit,
                    CriticalReason: reason));
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Debug("StartupAuditorService.ReadRunKey", ex, $@"{hiveName}\{runSubKey}");
        }
    }

    private static void ReadStartupFolderEntries(
        List<StartupEntry> target,
        string folderPath,
        RegistryHive hive,
        string hiveName,
        string approvedSubKey,
        StartupEntrySource source)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
                return;

            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var appKey = root.OpenSubKey(approvedSubKey, writable: false);

            foreach (string file in Directory.EnumerateFiles(folderPath))
            {
                string fileName = Path.GetFileName(file);
                if (string.IsNullOrWhiteSpace(fileName)
                    || string.Equals(fileName, "desktop.ini", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                byte[]? approvedBytes = appKey?.GetValue(fileName) as byte[];
                bool isEnabled = IsStartupApprovedEnabled(approvedBytes);
                string displayName = Path.GetFileNameWithoutExtension(fileName);
                var (crit, reason) = ClassifyCriticality(displayName, file);

                target.Add(new StartupEntry(
                    Id: $"{source}:{fileName}",
                    Name: displayName,
                    Command: file,
                    Source: source,
                    RegistryHiveName: hiveName,
                    ApprovedSubKey: approvedSubKey,
                    ApprovedValueName: fileName,
                    IsEnabled: isEnabled,
                    Criticality: crit,
                    CriticalReason: reason));
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Debug("StartupAuditorService.ReadStartupFolder", ex, folderPath);
        }
    }

    private static int _codePagesRegistered;

    internal static Encoding ResolveOemConsoleEncoding(int? codePageOverride = null)
    {
        try
        {
            if (Interlocked.Exchange(ref _codePagesRegistered, 1) == 0)
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            int cp = codePageOverride ?? CultureInfo.CurrentCulture.TextInfo.OEMCodePage;
            if (cp > 0)
                return Encoding.GetEncoding(cp);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Debug("StartupAuditorService.OemEncoding", ex);
        }

        try
        {
            return Console.OutputEncoding ?? Encoding.UTF8;
        }
        catch
        {
            return Encoding.UTF8;
        }
    }

    internal static string DecodeOemOutput(byte[] rawBytes, int? codePageOverride = null)
    {
        if (rawBytes is null || rawBytes.Length == 0)
            return string.Empty;
        return ResolveOemConsoleEncoding(codePageOverride).GetString(rawBytes);
    }

    private static (IReadOnlyList<ReadOnlyScheduledTaskItem> Tasks, ScheduledTasksReadStatus Status, string? ErrorDetail) ReadScheduledTasksReadOnly()
    {
        try
        {
            Encoding oemEncoding = ResolveOemConsoleEncoding();
            string schtasksPath = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
            var psi = new ProcessStartInfo(schtasksPath, "/query /fo CSV /v")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = oemEncoding,
                StandardErrorEncoding = oemEncoding
            };
            using var proc = Process.Start(psi);
            if (proc is null)
            {
                DiagnosticLog.Warn("StartupAuditorService.ReadScheduledTasks", "schtasks.exe süreci başlatılamadı.");
                return (Array.Empty<ReadOnlyScheduledTaskItem>(), ScheduledTasksReadStatus.Failed, "Process.Start returned null");
            }

            Task<string> stdoutTask = proc.StandardOutput.ReadToEndAsync();
            Task<string> stderrTask = proc.StandardError.ReadToEndAsync();

            if (!proc.WaitForExit(ScheduledTasksTimeoutMs))
            {
                DiagnosticLog.Warn("StartupAuditorService.ReadScheduledTasks", $"schtasks.exe {ScheduledTasksTimeoutMs} ms zaman aşımına uğradı.");
                return (Array.Empty<ReadOnlyScheduledTaskItem>(), ScheduledTasksReadStatus.TimedOut, $"timeout {ScheduledTasksTimeoutMs} ms");
            }

            try
            {
                Task.WhenAll(stdoutTask, stderrTask).Wait(500);
            }
            catch (Exception ex)
            {
                DiagnosticLog.Debug("StartupAuditorService.ReadScheduledTasksDrain", ex);
            }

            string output = stdoutTask.IsCompletedSuccessfully ? stdoutTask.Result : string.Empty;
            string errorText = stderrTask.IsCompletedSuccessfully ? stderrTask.Result.Trim() : string.Empty;

            if (proc.ExitCode != 0 && string.IsNullOrWhiteSpace(output))
            {
                string detail = string.IsNullOrWhiteSpace(errorText)
                    ? $"exit={proc.ExitCode}"
                    : $"exit={proc.ExitCode}: {errorText}";
                DiagnosticLog.Warn("StartupAuditorService.ReadScheduledTasks", $"schtasks.exe hata döndü ({detail}).");
                return (Array.Empty<ReadOnlyScheduledTaskItem>(), ScheduledTasksReadStatus.Failed, detail);
            }

            return (ParseScheduledTasksCsv(output), ScheduledTasksReadStatus.Ok, null);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("StartupAuditorService.ReadScheduledTasks", ex);
            return (Array.Empty<ReadOnlyScheduledTaskItem>(), ScheduledTasksReadStatus.Failed, ex.Message);
        }
    }

    private static void WriteApprovedBinary(string hiveName, string subKey, string valueName, byte[] payload)
    {
        var hive = string.Equals(hiveName, "HKLM", StringComparison.OrdinalIgnoreCase)
            ? RegistryHive.LocalMachine
            : RegistryHive.CurrentUser;
        using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        using var key = root.CreateSubKey(subKey, writable: true)
            ?? throw new UnauthorizedAccessException($@"{hiveName}\{subKey} açılamadı.");
        key.SetValue(valueName, payload, RegistryValueKind.Binary);
    }
}
