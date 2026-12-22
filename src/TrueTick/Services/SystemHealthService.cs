using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace TrueTick.Services;

public enum SystemHealthOperationMode
{
    Idle,
    QuickCheck,
    DeepVerify,
    Repair
}

public enum SystemHealthVerdict
{
    Unknown,
    Healthy,
    CorruptionDetected,
    Repaired,
    Cancelled,
    Failed
}

public enum SystemHealthLogKind
{
    QuickStart,
    DeepStart,
    RepairStart,
    RestorePointAttempt,
    RestorePointResult,
    DismRestoreStart,
    SfcScanStart,
    ProgressPercent,
    DismHealthy,
    DismCorrupt,
    SfcHealthy,
    SfcCorrupt,
    SfcRepaired,
    CompletedOk,
    CancelRequested,
    StepExit,
    DiagnosticDetail
}

public sealed record SystemHealthLogEntry(
    DateTime Timestamp,
    SystemHealthLogKind Kind,
    int? Percent = null,
    int? ExitCode = null,
    string? Detail = null
);

public sealed record SystemHealthCommandResult(
    int ExitCode,
    string Output,
    bool Cancelled
);

public sealed record SystemHealthProgress(
    SystemHealthOperationMode Mode,
    string StepLabel,
    int Percent,
    bool CanCancel,
    TimeSpan Elapsed = default,
    IReadOnlyList<SystemHealthLogEntry>? LogEntries = null,
    int ActiveStep = 0,
    string? RestorePointNote = null,
    bool RestorePointFailed = false,
    bool IsStalled = false,
    int StepPercent = 0
)
{
    public string GetLocalizedStepLabel() => Mode switch
    {
        SystemHealthOperationMode.QuickCheck => Strings.HealthQuickCheckRunningElapsedFormat(Elapsed),
        SystemHealthOperationMode.DeepVerify => Strings.HealthDeepVerifyRunningElapsedFormat(Percent, Elapsed),
        SystemHealthOperationMode.Repair => BuildRepairStepLabel(),
        _ => StepLabel
    };

    private string BuildRepairStepLabel()
    {
        if (ActiveStep == 0)
            return Strings.HealthRepairRestorePointElapsedFormat(Elapsed);

        if (ActiveStep == 1)
        {
            int dismPct = StepPercent > 0 ? StepPercent : Math.Clamp((int)Math.Round((Percent - 10) / 0.45), 0, 100);
            string baseText = Strings.HealthRepairDismStepElapsedFormat(dismPct, Elapsed);
            if (IsStalled)
                return $"{baseText} — {Strings.HealthRepairStallNotice}";
            if (dismPct is >= 60 and <= 65)
                return $"{baseText} — {Strings.HealthRepairDism62NormalNotice}";
            return baseText;
        }

        if (ActiveStep == 2)
        {
            int sfcPct = StepPercent > 0 ? StepPercent : Math.Clamp((int)Math.Round((Percent - 55) / 0.45), 0, 100);
            string baseText = Strings.HealthRepairSfcStepElapsedFormat(sfcPct, Elapsed);
            return IsStalled ? $"{baseText} — {Strings.HealthRepairStallNotice}" : baseText;
        }

        return StepLabel;
    }
}

public sealed record CbsLogSummary(
    int RepairedCount,
    int CannotRepairCount,
    IReadOnlyList<string> RepairedFiles,
    IReadOnlyList<string> CannotRepairFiles,
    bool LogAccessible
)
{
    public bool HasFindings => RepairedCount > 0 || CannotRepairCount > 0;
}

public sealed record SystemHealthStepperItem(
    int StepIndex,
    string Title,
    string EstimateLabel,
    bool IsCompleted,
    bool IsActive
);

public sealed record SystemHealthResult(
    SystemHealthOperationMode Mode,
    SystemHealthVerdict Verdict,
    string Summary,
    string DetailOutput,
    bool CanOfferRepair,
    bool RequiresElevation = false,
    string? RestorePointNote = null,
    IReadOnlyList<SystemHealthLogEntry>? LogEntries = null,
    int PrimaryExitCode = 0,
    int? SecondaryExitCode = null,
    bool RejectedWithoutCorruption = false,
    TimeSpan Elapsed = default,
    bool RestorePointFailed = false,
    string? SfcRawOutput = null,
    CbsLogSummary? CbsSummary = null
)
{
    public string GetLocalizedSummary()
    {
        if (RequiresElevation)
            return Strings.HealthAdminRequired;
        if (RejectedWithoutCorruption)
            return Strings.HealthRepairRequiresCorruption;

        return Mode switch
        {
            SystemHealthOperationMode.QuickCheck => Verdict switch
            {
                SystemHealthVerdict.Healthy => Strings.HealthQuickCheckHealthy,
                SystemHealthVerdict.CorruptionDetected => Strings.HealthQuickCheckCorrupt,
                _ => Strings.HealthCommandFailedFormat(PrimaryExitCode)
            },
            SystemHealthOperationMode.DeepVerify => Verdict switch
            {
                SystemHealthVerdict.Healthy => Strings.HealthDeepVerifyHealthy,
                SystemHealthVerdict.CorruptionDetected => Strings.HealthDeepVerifyCorrupt,
                SystemHealthVerdict.Cancelled => Strings.HealthDeepVerifyCancelled,
                _ => Strings.HealthCommandFailedFormat(PrimaryExitCode)
            },
            SystemHealthOperationMode.Repair => Verdict switch
            {
                SystemHealthVerdict.Repaired => Strings.HealthRepairCompleted,
                _ => SystemHealthService.FormatRepairSummary(PrimaryExitCode, SecondaryExitCode ?? -1, SfcRawOutput)
            },
            _ => Summary
        };
    }

    public string GetLocalizedLogOutput() =>
        LogEntries is { Count: > 0 }
            ? SystemHealthService.FormatLogEntries(LogEntries)
            : DetailOutput;
}

public interface ISystemHealthCommandRunner
{
    Task<SystemHealthCommandResult> RunAsync(
        string fileName,
        string arguments,
        Action<int>? onPercent,
        CancellationToken cancellationToken);
}

/// <summary>
/// Sistem Sağlığı motoru (B5 — 2 Kademeli Kontrol + Koşullu Onarım):
/// - Kademe 1: Hızlı Kontrol (DISM /Online /Cleanup-Image /CheckHealth)
/// - Kademe 2: Derin Doğrulama (sfc /verifyonly — canlı yüzde + İptal AKTİF)
/// - Koşullu Onarım: Yalnızca bozulma tespit edildiyse, ayrı onay + geri yükleme noktası denemesiyle
///   DISM /Online /Cleanup-Image /RestoreHealth -> sfc /scannow (İptal KESİNLİKLE KAPALI).
/// </summary>
public sealed class SystemHealthService
{
    private static readonly Regex PercentAfterRegex = new(@"(\d{1,3})(?:[.,]\d+)?\s*%", RegexOptions.Compiled);
    private static readonly Regex PercentBeforeRegex = new(@"%\s*(\d{1,3})(?:[.,]\d+)?", RegexOptions.Compiled);
    private static readonly Regex ProgressBarOnlyRegex = new(@"^[\[\]=\s\.\-0-9,%]+$", RegexOptions.Compiled);
    private static readonly Regex CbsFileNameRegex = new(@"""([^""\\/\r\n]+\.[A-Za-z0-9]{1,8})""|\b([A-Za-z0-9_\-\.]+\.(?:dll|exe|sys|mui|cat|inf|winmd|ocx|cpl|msc))\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    internal const int StallWarningThresholdSeconds = 180;

    public static IReadOnlyList<SystemHealthStepperItem> BuildRepairStepperItems(int activeStep, bool completed = false)
    {
        bool en = LocalizationService.IsEnglish;
        return new[]
        {
            new SystemHealthStepperItem(
                0,
                en ? "1. Restore Point" : "1. Geri Yükleme Noktası",
                en ? "< 1 min" : "< 1 dk",
                IsCompleted: completed || activeStep > 0,
                IsActive: !completed && activeStep == 0),
            new SystemHealthStepperItem(
                1,
                en ? "2. Component Store (DISM)" : "2. Bileşen Deposu (DISM)",
                en ? "5–25 min" : "5–25 dk",
                IsCompleted: completed || activeStep > 1,
                IsActive: !completed && activeStep == 1),
            new SystemHealthStepperItem(
                2,
                en ? "3. System Files (SFC)" : "3. Sistem Dosyaları (SFC)",
                en ? "3–10 min" : "3–10 dk",
                IsCompleted: completed,
                IsActive: !completed && activeStep == 2)
        };
    }

    /// <summary>
    /// Pure read-only parser for the tail of %WINDIR%\Logs\CBS\CBS.log.
    /// Extracts up to maxFiles repaired / cannot-repair system filenames without leaking user paths.
    /// </summary>
    public static CbsLogSummary ParseCbsLogSummary(string? logTailText, int maxFiles = 10)
    {
        if (string.IsNullOrWhiteSpace(logTailText))
            return new CbsLogSummary(0, 0, Array.Empty<string>(), Array.Empty<string>(), LogAccessible: true);

        int cap = Math.Clamp(maxFiles, 1, 30);
        var repaired = new List<string>();
        var cannotRepair = new List<string>();
        var repairedSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cannotSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int repairedTotal = 0;
        int cannotTotal = 0;

        string[] lines = logTailText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = lines.Length - 1; i >= 0; i--)
        {
            string line = lines[i];
            if (!line.Contains("[SR]", StringComparison.OrdinalIgnoreCase))
                continue;

            bool isCannotRepair = line.Contains("Cannot repair member file", StringComparison.OrdinalIgnoreCase)
                || line.Contains("Could not reproject corrupted file", StringComparison.OrdinalIgnoreCase);
            bool isRepaired = !isCannotRepair
                && (line.Contains("Repairing corrupted file", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("Repaired file", StringComparison.OrdinalIgnoreCase));

            if (!isCannotRepair && !isRepaired)
                continue;

            string? fileName = ExtractSanitizedCbsFileName(line);
            if (isCannotRepair)
            {
                cannotTotal++;
                if (!string.IsNullOrWhiteSpace(fileName) && cannotRepair.Count < cap && cannotSeen.Add(fileName))
                    cannotRepair.Add(fileName);
            }
            else if (isRepaired)
            {
                repairedTotal++;
                if (!string.IsNullOrWhiteSpace(fileName) && repaired.Count < cap && repairedSeen.Add(fileName))
                    repaired.Add(fileName);
            }
        }

        return new CbsLogSummary(repairedTotal, cannotTotal, repaired, cannotRepair, LogAccessible: true);
    }

    private static string? ExtractSanitizedCbsFileName(string line)
    {
        var matches = CbsFileNameRegex.Matches(line);
        for (int i = matches.Count - 1; i >= 0; i--)
        {
            string candidate = matches[i].Groups[1].Success
                ? matches[i].Groups[1].Value
                : matches[i].Groups[2].Value;
            if (string.IsNullOrWhiteSpace(candidate))
                continue;
            string name = Path.GetFileName(candidate.Trim());
            if (string.IsNullOrWhiteSpace(name))
                continue;
            return OptimizationEngine.SanitizeReportPrivacy(name);
        }
        return null;
    }

    public static CbsLogSummary ReadRecentCbsLogSummary(string? cbsLogPathOverride = null, int maxFiles = 10)
    {
        string path = !string.IsNullOrWhiteSpace(cbsLogPathOverride)
            ? cbsLogPathOverride
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Logs", "CBS", "CBS.log");

        if (!File.Exists(path))
            return new CbsLogSummary(0, 0, Array.Empty<string>(), Array.Empty<string>(), LogAccessible: false);

        try
        {
            const int maxTailBytes = 256 * 1024;
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            long start = Math.Max(0, fs.Length - maxTailBytes);
            fs.Seek(start, SeekOrigin.Begin);
            using var reader = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            string tail = reader.ReadToEnd();
            return ParseCbsLogSummary(tail, maxFiles);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Debug("SystemHealthService.ReadCbsLog", ex, path);
            return new CbsLogSummary(0, 0, Array.Empty<string>(), Array.Empty<string>(), LogAccessible: false);
        }
    }

    internal static string ResolveSystemToolPath(string exeName)
        => Path.IsPathRooted(exeName) ? exeName : Path.Combine(Environment.SystemDirectory, exeName);

    internal static bool IsRepairStalled(TimeSpan timeSinceLastProgress, int thresholdSeconds = StallWarningThresholdSeconds)
        => timeSinceLastProgress.TotalSeconds >= thresholdSeconds;

    internal static string FormatRepairSummary(int dismExit, int sfcExit, string? sfcOutput = null)
    {
        if (dismExit == 0 && sfcExit == 0)
            return Strings.HealthRepairCompleted;
        if (dismExit == 3010 || sfcExit == 3010)
            return Strings.HealthRepairRebootRequiredFormat(dismExit, sfcExit);
        if (dismExit == 0 && sfcExit == 1)
            return Strings.HealthRepairDismOkSfc1;
        if (dismExit == 0 && sfcExit != 0)
            return Strings.HealthRepairDismOkSfcFailedFormat(sfcExit);
        return Strings.HealthRepairPartialOrFailedFormat(dismExit, sfcExit);
    }

    private readonly ISystemHealthCommandRunner _runner;
    private readonly object _cancelLock = new();
    private CancellationTokenSource? _verifyOnlyCts;
    private SystemHealthOperationMode _activeMode = SystemHealthOperationMode.Idle;

    public SystemHealthService(ISystemHealthCommandRunner? runner = null)
    {
        _runner = runner ?? new WinSystemHealthCommandRunner();
    }

    public SystemHealthOperationMode ActiveMode
    {
        get { lock (_cancelLock) return _activeMode; }
    }

    /// <summary>
    /// İptal düğmesi YALNIZCA salt-okunur doğrulama (sfc /verifyonly) aşamasında aktiftir.
    /// Onarım aşamasında (DISM /RestoreHealth -> sfc /scannow) kesinlikle false döner.
    /// </summary>
    public bool CanCancelCurrentOperation
    {
        get
        {
            lock (_cancelLock)
                return _activeMode == SystemHealthOperationMode.DeepVerify && _verifyOnlyCts is not null;
        }
    }

    public static bool IsCancelAllowedForMode(SystemHealthOperationMode mode) =>
        mode == SystemHealthOperationMode.DeepVerify;

    /// <summary>
    /// Yalnızca sfc /verifyonly modunda aktif doğrulamayı iptal eder.
    /// Onarım (Repair) veya Hızlı Kontrol (QuickCheck) modlarında iptal talebini reddeder.
    /// </summary>
    public bool TryCancelVerifyOnly()
    {
        lock (_cancelLock)
        {
            if (_activeMode != SystemHealthOperationMode.DeepVerify || _verifyOnlyCts is null)
                return false;

            try
            {
                if (!_verifyOnlyCts.IsCancellationRequested)
                    _verifyOnlyCts.Cancel();
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public static int? TryParsePercent(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;

        string clean = line.Replace("\0", string.Empty);
        var m = PercentAfterRegex.Match(clean);
        if (!m.Success)
            m = PercentBeforeRegex.Match(clean);

        if (m.Success && int.TryParse(m.Groups[1].Value, out int pct))
            return Math.Clamp(pct, 0, 100);

        return null;
    }

    public static string FormatLogEntry(SystemHealthLogEntry entry)
    {
        string ts = entry.Timestamp.ToString("HH:mm:ss");
        string body = entry.Kind switch
        {
            SystemHealthLogKind.QuickStart => Strings.HealthLogQuickStart,
            SystemHealthLogKind.DeepStart => Strings.HealthLogDeepStart,
            SystemHealthLogKind.RepairStart => Strings.HealthLogRepairStart,
            SystemHealthLogKind.RestorePointAttempt => Strings.HealthLogRestorePointAttempt,
            SystemHealthLogKind.RestorePointResult => Strings.HealthLogRestorePointResultFormat(entry.Detail ?? string.Empty),
            SystemHealthLogKind.DismRestoreStart => Strings.HealthLogDismRestoreStart,
            SystemHealthLogKind.SfcScanStart => Strings.HealthLogSfcScanStart,
            SystemHealthLogKind.ProgressPercent => Strings.HealthLogPercentFormat(entry.Percent ?? 0),
            SystemHealthLogKind.DismHealthy => Strings.HealthLogDismHealthy,
            SystemHealthLogKind.DismCorrupt => Strings.HealthLogDismCorrupt,
            SystemHealthLogKind.SfcHealthy => Strings.HealthLogSfcHealthy,
            SystemHealthLogKind.SfcCorrupt => Strings.HealthLogSfcCorrupt,
            SystemHealthLogKind.SfcRepaired => Strings.HealthLogSfcRepaired,
            SystemHealthLogKind.CompletedOk => Strings.HealthLogCompletedOk,
            SystemHealthLogKind.CancelRequested => Strings.HealthLogCancelRequested,
            SystemHealthLogKind.StepExit => Strings.HealthLogStepExitFormat(entry.Detail ?? "CLI", entry.ExitCode ?? 0),
            SystemHealthLogKind.DiagnosticDetail => Strings.HealthLogDiagnosticDetailFormat(entry.Detail ?? string.Empty),
            _ => entry.Detail ?? string.Empty
        };
        return $"[{ts}] {body}";
    }

    public static string FormatLogEntries(IReadOnlyList<SystemHealthLogEntry>? entries)
    {
        if (entries is null || entries.Count == 0)
            return string.Empty;

        return string.Join(Environment.NewLine, entries.Select(FormatLogEntry));
    }

    public static SystemHealthVerdict InterpretDismCheckHealth(int exitCode, string output)
    {
        string clean = NormalizeOutput(output);
        if (clean.Contains("no component store corruption detected", StringComparison.OrdinalIgnoreCase)
            || clean.Contains("bileşen deposu bozulması algılanmadı", StringComparison.OrdinalIgnoreCase)
            || clean.Contains("bozulma algılanmadı", StringComparison.OrdinalIgnoreCase))
        {
            return SystemHealthVerdict.Healthy;
        }

        if (clean.Contains("component store is repairable", StringComparison.OrdinalIgnoreCase)
            || clean.Contains("bileşen deposu onarılabilir", StringComparison.OrdinalIgnoreCase)
            || clean.Contains("corruption", StringComparison.OrdinalIgnoreCase)
            || clean.Contains("bozulma", StringComparison.OrdinalIgnoreCase))
        {
            return SystemHealthVerdict.CorruptionDetected;
        }

        return exitCode == 0 ? SystemHealthVerdict.Healthy : SystemHealthVerdict.Failed;
    }

    public static SystemHealthVerdict InterpretSfcVerifyOnly(int exitCode, string output, bool cancelled)
    {
        if (cancelled)
            return SystemHealthVerdict.Cancelled;

        string clean = NormalizeOutput(output);
        if (clean.Contains("did not find any integrity violations", StringComparison.OrdinalIgnoreCase)
            || clean.Contains("herhangi bir bütünlük ihlali bulmadı", StringComparison.OrdinalIgnoreCase)
            || clean.Contains("bütünlük ihlali bulamadı", StringComparison.OrdinalIgnoreCase))
        {
            return SystemHealthVerdict.Healthy;
        }

        if (clean.Contains("found integrity violations", StringComparison.OrdinalIgnoreCase)
            || clean.Contains("bütünlük ihlalleri buldu", StringComparison.OrdinalIgnoreCase)
            || clean.Contains("bütünlük ihlali buldu", StringComparison.OrdinalIgnoreCase)
            || clean.Contains("corrupt files", StringComparison.OrdinalIgnoreCase)
            || clean.Contains("bozuk dosya", StringComparison.OrdinalIgnoreCase))
        {
            return SystemHealthVerdict.CorruptionDetected;
        }

        return exitCode == 0 ? SystemHealthVerdict.Healthy : SystemHealthVerdict.Failed;
    }

    internal static bool DetectsSfcRepaired(string output)
    {
        string clean = NormalizeOutput(output);
        return clean.Contains("successfully repaired", StringComparison.OrdinalIgnoreCase)
            || clean.Contains("başarıyla onardı", StringComparison.OrdinalIgnoreCase);
    }

    internal static List<string> ExtractDiagnosticErrorLines(string output, int maxLines = 3)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(output))
            return result;

        string[] parts = NormalizeOutput(output).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (string raw in parts)
        {
            string line = raw.Trim();
            if (line.Length < 4) continue;
            if (ProgressBarOnlyRegex.IsMatch(line)) continue;
            if (line.StartsWith("Deployment Image Servicing", StringComparison.OrdinalIgnoreCase)) continue;
            if (line.StartsWith("Version:", StringComparison.OrdinalIgnoreCase)) continue;
            if (line.StartsWith("Image Version:", StringComparison.OrdinalIgnoreCase)) continue;
            if (line.StartsWith("Beginning system scan", StringComparison.OrdinalIgnoreCase)) continue;
            if (line.StartsWith("Beginning verification phase", StringComparison.OrdinalIgnoreCase)) continue;
            if (TryParsePercent(line).HasValue && line.Length < 45) continue;

            if (!result.Contains(line, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(line);
                if (result.Count >= maxLines)
                    break;
            }
        }
        return result;
    }

    /// <summary>
    /// Hem \r hem \n ayırıcılarını anında yayan ve UTF-16LE (sfc.exe null-byte) akışlarını otomatik çözen
    /// asenkron akış okuyucusu (StreamReader.ReadAsync tabanlı).
    /// </summary>
    internal static async Task<string> ReadStreamSegmentsAsync(
        Stream stream,
        Action<string>? onSegment,
        CancellationToken cancellationToken,
        Encoding? encodingOverride = null)
    {
        var peekBuf = new byte[64];
        int peeked = await stream.ReadAsync(peekBuf.AsMemory(0, peekBuf.Length), cancellationToken);
        if (peeked == 0)
            return string.Empty;

        Encoding enc = encodingOverride ?? DetectStreamEncoding(peekBuf.AsSpan(0, peeked));
        bool hasUtf16LeBom = peeked >= 2 && peekBuf[0] == 0xFF && peekBuf[1] == 0xFE;
        int startOffset = hasUtf16LeBom ? 2 : 0;

        using var combined = new PrependedStream(peekBuf, startOffset, peeked - startOffset, stream);
        using var reader = new StreamReader(combined, enc, detectEncodingFromByteOrderMarks: !hasUtf16LeBom, bufferSize: 1024, leaveOpen: true);

        var allOutput = new StringBuilder();
        var segBuf = new StringBuilder();
        var charBuf = new char[512];

        void FlushSegment()
        {
            if (segBuf.Length == 0) return;
            string seg = segBuf.ToString().Replace("\0", string.Empty).Trim();
            segBuf.Clear();
            if (string.IsNullOrWhiteSpace(seg)) return;

            allOutput.AppendLine(seg);
            onSegment?.Invoke(seg);
        }

        while (true)
        {
            int read = await reader.ReadAsync(charBuf.AsMemory(0, charBuf.Length), cancellationToken);
            if (read == 0)
                break;

            for (int i = 0; i < read; i++)
            {
                char ch = charBuf[i];
                if (ch == '\r' || ch == '\n')
                    FlushSegment();
                else if (ch != '\0')
                    segBuf.Append(ch);
            }
        }

        FlushSegment();
        return allOutput.ToString();
    }

    internal static Encoding DetectStreamEncoding(ReadOnlySpan<byte> sample)
    {
        if (sample.Length >= 2 && sample[0] == 0xFF && sample[1] == 0xFE)
            return Encoding.Unicode;
        if (sample.Length >= 3 && sample[0] == 0xEF && sample[1] == 0xBB && sample[2] == 0xBF)
            return Encoding.UTF8;

        if (sample.Length >= 4)
        {
            int oddNulls = 0;
            int evenNulls = 0;
            int pairs = sample.Length / 2;
            for (int i = 0; i < pairs * 2; i += 2)
            {
                if (sample[i] == 0) evenNulls++;
                if (sample[i + 1] == 0) oddNulls++;
            }

            if (oddNulls >= 2 && oddNulls * 4 >= pairs && oddNulls > evenNulls)
                return Encoding.Unicode;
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

    public async Task<SystemHealthResult> RunQuickCheckAsync(
        bool isAdmin,
        Action<SystemHealthProgress>? onProgress = null)
    {
        if (!isAdmin)
        {
            return new SystemHealthResult(
                SystemHealthOperationMode.QuickCheck,
                SystemHealthVerdict.Failed,
                Strings.HealthAdminRequired,
                string.Empty,
                CanOfferRepair: false,
                RequiresElevation: true);
        }

        lock (_cancelLock)
        {
            _activeMode = SystemHealthOperationMode.QuickCheck;
            _verifyOnlyCts = null;
        }

        var logEntries = new List<SystemHealthLogEntry>();
        var logSync = new object();
        var sw = Stopwatch.StartNew();
        int currentPercent = 10;

        void AddLog(SystemHealthLogKind kind, int? percent = null, int? exitCode = null, string? detail = null)
        {
            lock (logSync)
                logEntries.Add(new SystemHealthLogEntry(DateTime.Now, kind, percent, exitCode, detail));
        }

        IReadOnlyList<SystemHealthLogEntry> SnapshotLogs()
        {
            lock (logSync) return logEntries.ToList();
        }

        void EmitProgress(int pct)
        {
            currentPercent = Math.Clamp(pct, 0, 100);
            onProgress?.Invoke(new SystemHealthProgress(
                SystemHealthOperationMode.QuickCheck,
                Strings.HealthQuickCheckRunningElapsedFormat(sw.Elapsed),
                currentPercent,
                CanCancel: false,
                Elapsed: sw.Elapsed,
                LogEntries: SnapshotLogs(),
                ActiveStep: 0));
        }

        using var tickerCts = new CancellationTokenSource();
        Task tickerTask = StartElapsedHeartbeatAsync(() => EmitProgress(currentPercent), tickerCts.Token);

        try
        {
            AddLog(SystemHealthLogKind.QuickStart);
            EmitProgress(10);

            int lastLoggedPct = -1;
            var res = await _runner.RunAsync(
                ResolveSystemToolPath("dism.exe"),
                "/Online /Cleanup-Image /CheckHealth /English",
                pct =>
                {
                    if (pct > lastLoggedPct && (pct == 100 || pct - lastLoggedPct >= 20))
                    {
                        lastLoggedPct = pct;
                        AddLog(SystemHealthLogKind.ProgressPercent, percent: pct);
                    }
                    EmitProgress(Math.Max(10, pct));
                },
                CancellationToken.None);

            await StopHeartbeatAsync(tickerCts, tickerTask);
            sw.Stop();

            var verdict = InterpretDismCheckHealth(res.ExitCode, res.Output);
            if (verdict == SystemHealthVerdict.Healthy)
                AddLog(SystemHealthLogKind.DismHealthy);
            else if (verdict == SystemHealthVerdict.CorruptionDetected)
                AddLog(SystemHealthLogKind.DismCorrupt);
            else
            {
                foreach (string diag in ExtractDiagnosticErrorLines(res.Output))
                    AddLog(SystemHealthLogKind.DiagnosticDetail, detail: diag);
            }

            AddLog(SystemHealthLogKind.StepExit, exitCode: res.ExitCode, detail: "DISM /CheckHealth");

            string summary = verdict switch
            {
                SystemHealthVerdict.Healthy => Strings.HealthQuickCheckHealthy,
                SystemHealthVerdict.CorruptionDetected => Strings.HealthQuickCheckCorrupt,
                _ => Strings.HealthCommandFailedFormat(res.ExitCode)
            };

            var finalLogs = SnapshotLogs();
            onProgress?.Invoke(new SystemHealthProgress(
                SystemHealthOperationMode.QuickCheck,
                summary,
                100,
                CanCancel: false,
                Elapsed: sw.Elapsed,
                LogEntries: finalLogs,
                ActiveStep: 0));

            return new SystemHealthResult(
                SystemHealthOperationMode.QuickCheck,
                verdict,
                summary,
                FormatLogEntries(finalLogs),
                CanOfferRepair: verdict == SystemHealthVerdict.CorruptionDetected,
                LogEntries: finalLogs,
                PrimaryExitCode: res.ExitCode,
                Elapsed: sw.Elapsed);
        }
        finally
        {
            await StopHeartbeatAsync(tickerCts, tickerTask);
            lock (_cancelLock)
            {
                _activeMode = SystemHealthOperationMode.Idle;
                _verifyOnlyCts = null;
            }
        }
    }

    public async Task<SystemHealthResult> RunDeepVerifyAsync(
        bool isAdmin,
        Action<SystemHealthProgress>? onProgress = null)
    {
        if (!isAdmin)
        {
            return new SystemHealthResult(
                SystemHealthOperationMode.DeepVerify,
                SystemHealthVerdict.Failed,
                Strings.HealthAdminRequired,
                string.Empty,
                CanOfferRepair: false,
                RequiresElevation: true);
        }

        var cts = new CancellationTokenSource();
        lock (_cancelLock)
        {
            _activeMode = SystemHealthOperationMode.DeepVerify;
            _verifyOnlyCts = cts;
        }

        var logEntries = new List<SystemHealthLogEntry>();
        var logSync = new object();
        var sw = Stopwatch.StartNew();
        int currentPercent = 0;

        void AddLog(SystemHealthLogKind kind, int? percent = null, int? exitCode = null, string? detail = null)
        {
            lock (logSync)
                logEntries.Add(new SystemHealthLogEntry(DateTime.Now, kind, percent, exitCode, detail));
        }

        IReadOnlyList<SystemHealthLogEntry> SnapshotLogs()
        {
            lock (logSync) return logEntries.ToList();
        }

        void EmitProgress(int pct)
        {
            currentPercent = Math.Clamp(pct, 0, 100);
            onProgress?.Invoke(new SystemHealthProgress(
                SystemHealthOperationMode.DeepVerify,
                Strings.HealthDeepVerifyRunningElapsedFormat(currentPercent, sw.Elapsed),
                currentPercent,
                CanCancel: true,
                Elapsed: sw.Elapsed,
                LogEntries: SnapshotLogs(),
                ActiveStep: 0));
        }

        using var tickerCts = new CancellationTokenSource();
        Task tickerTask = StartElapsedHeartbeatAsync(() => EmitProgress(currentPercent), tickerCts.Token);

        try
        {
            AddLog(SystemHealthLogKind.DeepStart);
            EmitProgress(0);

            int lastLoggedPct = -1;
            var res = await _runner.RunAsync(
                ResolveSystemToolPath("sfc.exe"),
                "/verifyonly",
                pct =>
                {
                    if (pct > lastLoggedPct && (pct == 100 || lastLoggedPct < 0 || pct - lastLoggedPct >= 10))
                    {
                        lastLoggedPct = pct;
                        AddLog(SystemHealthLogKind.ProgressPercent, percent: pct);
                    }
                    EmitProgress(pct);
                },
                cts.Token);

            await StopHeartbeatAsync(tickerCts, tickerTask);
            sw.Stop();

            bool wasCancelled = res.Cancelled || cts.IsCancellationRequested;
            var verdict = InterpretSfcVerifyOnly(res.ExitCode, res.Output, wasCancelled);

            if (verdict == SystemHealthVerdict.Cancelled)
                AddLog(SystemHealthLogKind.CancelRequested);
            else if (verdict == SystemHealthVerdict.Healthy)
                AddLog(SystemHealthLogKind.SfcHealthy);
            else if (verdict == SystemHealthVerdict.CorruptionDetected)
                AddLog(SystemHealthLogKind.SfcCorrupt);
            else
            {
                foreach (string diag in ExtractDiagnosticErrorLines(res.Output))
                    AddLog(SystemHealthLogKind.DiagnosticDetail, detail: diag);
            }

            if (!wasCancelled)
                AddLog(SystemHealthLogKind.StepExit, exitCode: res.ExitCode, detail: "sfc /verifyonly");

            string summary = verdict switch
            {
                SystemHealthVerdict.Healthy => Strings.HealthDeepVerifyHealthy,
                SystemHealthVerdict.CorruptionDetected => Strings.HealthDeepVerifyCorrupt,
                SystemHealthVerdict.Cancelled => Strings.HealthDeepVerifyCancelled,
                _ => Strings.HealthCommandFailedFormat(res.ExitCode)
            };

            var finalLogs = SnapshotLogs();
            onProgress?.Invoke(new SystemHealthProgress(
                SystemHealthOperationMode.DeepVerify,
                summary,
                verdict == SystemHealthVerdict.Cancelled ? 0 : 100,
                CanCancel: false,
                Elapsed: sw.Elapsed,
                LogEntries: finalLogs,
                ActiveStep: 0));

            var cbsSummary = verdict == SystemHealthVerdict.CorruptionDetected
                ? ReadRecentCbsLogSummary()
                : null;

            return new SystemHealthResult(
                SystemHealthOperationMode.DeepVerify,
                verdict,
                summary,
                FormatLogEntries(finalLogs),
                CanOfferRepair: verdict == SystemHealthVerdict.CorruptionDetected,
                LogEntries: finalLogs,
                PrimaryExitCode: res.ExitCode,
                Elapsed: sw.Elapsed,
                CbsSummary: cbsSummary);
        }
        finally
        {
            await StopHeartbeatAsync(tickerCts, tickerTask);
            lock (_cancelLock)
            {
                _activeMode = SystemHealthOperationMode.Idle;
                _verifyOnlyCts = null;
            }
            cts.Dispose();
        }
    }

    /// <summary>
    /// Onarım aşaması (DISM /RestoreHealth -> sfc /scannow).
    /// Yalnızca bozulma tespit edildiğinde çağrılmalıdır.
    /// İptal düğmesi kesinlikle kapalıdır ve öncesinde geri yükleme noktası denenir.
    /// </summary>
    public async Task<SystemHealthResult> RunRepairAsync(
        bool isAdmin,
        bool corruptionConfirmed,
        BackupManager backupManager,
        Action<SystemHealthProgress>? onProgress = null,
        Func<bool, string, string>? restorePointOverride = null)
    {
        ArgumentNullException.ThrowIfNull(backupManager);

        if (!isAdmin)
        {
            return new SystemHealthResult(
                SystemHealthOperationMode.Repair,
                SystemHealthVerdict.Failed,
                Strings.HealthAdminRequired,
                string.Empty,
                CanOfferRepair: corruptionConfirmed,
                RequiresElevation: true);
        }

        if (!corruptionConfirmed)
        {
            return new SystemHealthResult(
                SystemHealthOperationMode.Repair,
                SystemHealthVerdict.Failed,
                Strings.HealthRepairRequiresCorruption,
                string.Empty,
                CanOfferRepair: false,
                RejectedWithoutCorruption: true);
        }

        lock (_cancelLock)
        {
            _activeMode = SystemHealthOperationMode.Repair;
            _verifyOnlyCts = null; // Onarım modunda iptal kesinlikle kilitli
        }

        var logEntries = new List<SystemHealthLogEntry>();
        var logSync = new object();
        var sw = Stopwatch.StartNew();
        int activeStep = 0; // 0=RestorePoint, 1=DISM, 2=SFC
        int stepPercent = 0;
        int overallPercent = 5;
        string? rpNote = null;
        bool rpFailed = false;
        long lastProgressTicks = DateTime.UtcNow.Ticks;

        void MarkProgressActivity()
            => Interlocked.Exchange(ref lastProgressTicks, DateTime.UtcNow.Ticks);

        void AddLog(SystemHealthLogKind kind, int? percent = null, int? exitCode = null, string? detail = null)
        {
            lock (logSync)
                logEntries.Add(new SystemHealthLogEntry(DateTime.Now, kind, percent, exitCode, detail));
        }

        IReadOnlyList<SystemHealthLogEntry> SnapshotLogs()
        {
            lock (logSync) return logEntries.ToList();
        }

        void EmitRepairProgress()
        {
            long prevTicks = Interlocked.Read(ref lastProgressTicks);
            bool stalled = (activeStep == 1 || activeStep == 2)
                && IsRepairStalled(DateTime.UtcNow - new DateTime(prevTicks, DateTimeKind.Utc));

            var progress = new SystemHealthProgress(
                SystemHealthOperationMode.Repair,
                string.Empty,
                overallPercent,
                CanCancel: false,
                Elapsed: sw.Elapsed,
                LogEntries: SnapshotLogs(),
                ActiveStep: activeStep,
                RestorePointNote: rpNote,
                RestorePointFailed: rpFailed,
                IsStalled: stalled,
                StepPercent: stepPercent);

            onProgress?.Invoke(progress with { StepLabel = progress.GetLocalizedStepLabel() });
        }

        using var tickerCts = new CancellationTokenSource();
        Task tickerTask = StartElapsedHeartbeatAsync(EmitRepairProgress, tickerCts.Token);

        try
        {
            AddLog(SystemHealthLogKind.RepairStart);
            AddLog(SystemHealthLogKind.RestorePointAttempt);
            EmitRepairProgress();

            if (restorePointOverride is not null)
            {
                rpNote = await Task.Run(() => restorePointOverride(isAdmin, Strings.HealthRepairRestorePointLabel));
                rpFailed = BackupManager.IsRestorePointFailureNote(rpNote);
            }
            else
            {
                var rpResult = await Task.Run(() =>
                    backupManager.TryCreateDailyRestorePointWithStatus(isAdmin, Strings.HealthRepairRestorePointLabel, hasJsonBackup: false));
                rpNote = rpResult.Note;
                rpFailed = rpResult.IsFailure;
            }

            AddLog(SystemHealthLogKind.RestorePointResult, detail: rpNote);
            MarkProgressActivity();
            EmitRepairProgress();

            // Adım 1: DISM /Online /Cleanup-Image /RestoreHealth (CancellationToken.None — yarıda kesilmez!)
            activeStep = 1;
            stepPercent = 0;
            overallPercent = 10;
            MarkProgressActivity();
            AddLog(SystemHealthLogKind.DismRestoreStart);
            EmitRepairProgress();

            int lastDismLogged = -1;
            var dismRes = await _runner.RunAsync(
                ResolveSystemToolPath("dism.exe"),
                "/Online /Cleanup-Image /RestoreHealth /English",
                pct =>
                {
                    int clamped = Math.Clamp(pct, 0, 100);
                    if (clamped != stepPercent)
                        MarkProgressActivity();
                    stepPercent = clamped;
                    overallPercent = 10 + (int)(stepPercent * 0.45);
                    if (stepPercent > lastDismLogged && (stepPercent == 100 || lastDismLogged < 0 || stepPercent - lastDismLogged >= 15))
                    {
                        lastDismLogged = stepPercent;
                        AddLog(SystemHealthLogKind.ProgressPercent, percent: stepPercent);
                    }
                    EmitRepairProgress();
                },
                CancellationToken.None);

            if (dismRes.ExitCode == 0)
                AddLog(SystemHealthLogKind.CompletedOk);
            else
            {
                foreach (string diag in ExtractDiagnosticErrorLines(dismRes.Output))
                    AddLog(SystemHealthLogKind.DiagnosticDetail, detail: diag);
            }
            AddLog(SystemHealthLogKind.StepExit, exitCode: dismRes.ExitCode, detail: "DISM /RestoreHealth");

            // Adım 2: sfc /scannow (CancellationToken.None — yarıda kesilmez!)
            activeStep = 2;
            stepPercent = 0;
            overallPercent = 55;
            MarkProgressActivity();
            AddLog(SystemHealthLogKind.SfcScanStart);
            EmitRepairProgress();

            int lastSfcLogged = -1;
            var sfcRes = await _runner.RunAsync(
                ResolveSystemToolPath("sfc.exe"),
                "/scannow",
                pct =>
                {
                    int clamped = Math.Clamp(pct, 0, 100);
                    if (clamped != stepPercent)
                        MarkProgressActivity();
                    stepPercent = clamped;
                    overallPercent = 55 + (int)(stepPercent * 0.45);
                    if (stepPercent > lastSfcLogged && (stepPercent == 100 || lastSfcLogged < 0 || stepPercent - lastSfcLogged >= 15))
                    {
                        lastSfcLogged = stepPercent;
                        AddLog(SystemHealthLogKind.ProgressPercent, percent: stepPercent);
                    }
                    EmitRepairProgress();
                },
                CancellationToken.None);

            await StopHeartbeatAsync(tickerCts, tickerTask);
            sw.Stop();

            if (DetectsSfcRepaired(sfcRes.Output))
                AddLog(SystemHealthLogKind.SfcRepaired);
            else if (InterpretSfcVerifyOnly(sfcRes.ExitCode, sfcRes.Output, false) == SystemHealthVerdict.Healthy)
                AddLog(SystemHealthLogKind.SfcHealthy);
            else if (sfcRes.ExitCode != 0)
            {
                foreach (string diag in ExtractDiagnosticErrorLines(sfcRes.Output))
                    AddLog(SystemHealthLogKind.DiagnosticDetail, detail: diag);
            }
            AddLog(SystemHealthLogKind.StepExit, exitCode: sfcRes.ExitCode, detail: "sfc /scannow");

            bool ok = dismRes.ExitCode == 0 && sfcRes.ExitCode == 0;
            string summary = FormatRepairSummary(dismRes.ExitCode, sfcRes.ExitCode, sfcRes.Output);
            var finalLogs = SnapshotLogs();

            onProgress?.Invoke(new SystemHealthProgress(
                SystemHealthOperationMode.Repair,
                summary,
                100,
                CanCancel: false,
                Elapsed: sw.Elapsed,
                LogEntries: finalLogs,
                ActiveStep: 2,
                RestorePointNote: rpNote,
                RestorePointFailed: rpFailed,
                IsStalled: false,
                StepPercent: 100));

            var cbsSummary = ReadRecentCbsLogSummary();

            return new SystemHealthResult(
                SystemHealthOperationMode.Repair,
                ok ? SystemHealthVerdict.Repaired : SystemHealthVerdict.Failed,
                summary,
                FormatLogEntries(finalLogs),
                CanOfferRepair: !ok,
                RestorePointNote: rpNote,
                LogEntries: finalLogs,
                PrimaryExitCode: dismRes.ExitCode,
                SecondaryExitCode: sfcRes.ExitCode,
                Elapsed: sw.Elapsed,
                RestorePointFailed: rpFailed,
                SfcRawOutput: sfcRes.Output,
                CbsSummary: cbsSummary);
        }
        finally
        {
            await StopHeartbeatAsync(tickerCts, tickerTask);
            lock (_cancelLock)
            {
                _activeMode = SystemHealthOperationMode.Idle;
                _verifyOnlyCts = null;
            }
        }
    }

    private static Task StartElapsedHeartbeatAsync(Action tick, CancellationToken cancellationToken)
    {
        return Task.Run(async () =>
        {
            try
            {
                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
                while (await timer.WaitForNextTickAsync(cancellationToken))
                {
                    tick();
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                DiagnosticLog.Debug("SystemHealth.Heartbeat", ex);
            }
        }, CancellationToken.None);
    }

    private static async Task StopHeartbeatAsync(CancellationTokenSource cts, Task tickerTask)
    {
        try
        {
            if (!cts.IsCancellationRequested)
                cts.Cancel();
            await tickerTask;
        }
        catch
        {
        }
    }

    private static string NormalizeOutput(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;
        return raw.Replace("\0", string.Empty).Trim();
    }

    private sealed class PrependedStream : Stream
    {
        private readonly byte[] _prefix;
        private int _prefixOffset;
        private readonly int _prefixEnd;
        private readonly Stream _inner;

        public PrependedStream(byte[] prefix, int offset, int count, Stream inner)
        {
            _prefix = prefix;
            _prefixOffset = offset;
            _prefixEnd = offset + count;
            _inner = inner;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            int remaining = _prefixEnd - _prefixOffset;
            if (remaining > 0)
            {
                int toCopy = Math.Min(remaining, count);
                Buffer.BlockCopy(_prefix, _prefixOffset, buffer, offset, toCopy);
                _prefixOffset += toCopy;
                return toCopy;
            }
            return _inner.Read(buffer, offset, count);
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            int remaining = _prefixEnd - _prefixOffset;
            if (remaining > 0)
            {
                int toCopy = Math.Min(remaining, buffer.Length);
                _prefix.AsSpan(_prefixOffset, toCopy).CopyTo(buffer.Span);
                _prefixOffset += toCopy;
                return ValueTask.FromResult(toCopy);
            }
            return _inner.ReadAsync(buffer, cancellationToken);
        }
    }

    private sealed class WinSystemHealthCommandRunner : ISystemHealthCommandRunner
    {
        public async Task<SystemHealthCommandResult> RunAsync(
            string fileName,
            string arguments,
            Action<int>? onPercent,
            CancellationToken cancellationToken)
        {
            string resolvedPath = ResolveSystemToolPath(fileName);
            var sb = new StringBuilder();
            var psi = new ProcessStartInfo(resolvedPath, arguments)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var proc = Process.Start(psi)
                ?? throw new InvalidOperationException($"{fileName} could not be started.");

            void HandleSegment(string seg)
            {
                if (string.IsNullOrWhiteSpace(seg)) return;
                lock (sb) sb.AppendLine(seg);
                if (TryParsePercent(seg) is int pct)
                    onPercent?.Invoke(pct);
            }

            // sfc.exe çıktısı UTF-16LE ve \r ayırıcılıdır; StreamReader.ReadAsync ile canlı çözülür.
            Task stdoutTask = ReadStreamSegmentsAsync(proc.StandardOutput.BaseStream, HandleSegment, CancellationToken.None);
            Task stderrTask = ReadStreamSegmentsAsync(proc.StandardError.BaseStream, HandleSegment, CancellationToken.None);

            bool cancelled = false;
            try
            {
                await proc.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
                try
                {
                    if (!proc.HasExited)
                        proc.Kill(entireProcessTree: true);
                }
                catch (Exception ex)
                {
                    DiagnosticLog.Debug("SystemHealth.CancelVerifyProcess", ex, fileName);
                }
            }

            try
            {
                await Task.WhenAll(stdoutTask, stderrTask).WaitAsync(TimeSpan.FromSeconds(2));
            }
            catch
            {
            }

            int exitCode = cancelled ? -1 : proc.ExitCode;
            string output;
            lock (sb) output = sb.ToString();
            return new SystemHealthCommandResult(exitCode, output, cancelled);
        }
    }
}
