using System.Diagnostics;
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

public sealed record SystemHealthCommandResult(
    int ExitCode,
    string Output,
    bool Cancelled
);

public sealed record SystemHealthProgress(
    SystemHealthOperationMode Mode,
    string StepLabel,
    int Percent,
    bool CanCancel
);

public sealed record SystemHealthResult(
    SystemHealthOperationMode Mode,
    SystemHealthVerdict Verdict,
    string Summary,
    string DetailOutput,
    bool CanOfferRepair,
    bool RequiresElevation = false,
    string? RestorePointNote = null
);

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
    private static readonly Regex PercentAfterRegex = new(@"(\d{1,3})\s*%", RegexOptions.Compiled);
    private static readonly Regex PercentBeforeRegex = new(@"%\s*(\d{1,3})", RegexOptions.Compiled);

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

        try
        {
            onProgress?.Invoke(new SystemHealthProgress(
                SystemHealthOperationMode.QuickCheck,
                Strings.HealthQuickCheckRunning,
                15,
                CanCancel: false));

            var res = await _runner.RunAsync(
                "dism.exe",
                "/Online /Cleanup-Image /CheckHealth",
                pct => onProgress?.Invoke(new SystemHealthProgress(
                    SystemHealthOperationMode.QuickCheck,
                    Strings.HealthQuickCheckRunning,
                    pct,
                    CanCancel: false)),
                CancellationToken.None);

            var verdict = InterpretDismCheckHealth(res.ExitCode, res.Output);
            string summary = verdict switch
            {
                SystemHealthVerdict.Healthy => Strings.HealthQuickCheckHealthy,
                SystemHealthVerdict.CorruptionDetected => Strings.HealthQuickCheckCorrupt,
                _ => Strings.HealthCommandFailedFormat(res.ExitCode)
            };

            onProgress?.Invoke(new SystemHealthProgress(
                SystemHealthOperationMode.QuickCheck,
                summary,
                100,
                CanCancel: false));

            return new SystemHealthResult(
                SystemHealthOperationMode.QuickCheck,
                verdict,
                summary,
                NormalizeOutput(res.Output),
                CanOfferRepair: verdict == SystemHealthVerdict.CorruptionDetected);
        }
        finally
        {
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

        try
        {
            onProgress?.Invoke(new SystemHealthProgress(
                SystemHealthOperationMode.DeepVerify,
                Strings.HealthDeepVerifyRunningFormat(0),
                0,
                CanCancel: true));

            var res = await _runner.RunAsync(
                "sfc.exe",
                "/verifyonly",
                pct => onProgress?.Invoke(new SystemHealthProgress(
                    SystemHealthOperationMode.DeepVerify,
                    Strings.HealthDeepVerifyRunningFormat(pct),
                    pct,
                    CanCancel: true)),
                cts.Token);

            var verdict = InterpretSfcVerifyOnly(res.ExitCode, res.Output, res.Cancelled || cts.IsCancellationRequested);
            string summary = verdict switch
            {
                SystemHealthVerdict.Healthy => Strings.HealthDeepVerifyHealthy,
                SystemHealthVerdict.CorruptionDetected => Strings.HealthDeepVerifyCorrupt,
                SystemHealthVerdict.Cancelled => Strings.HealthDeepVerifyCancelled,
                _ => Strings.HealthCommandFailedFormat(res.ExitCode)
            };

            onProgress?.Invoke(new SystemHealthProgress(
                SystemHealthOperationMode.DeepVerify,
                summary,
                verdict == SystemHealthVerdict.Cancelled ? 0 : 100,
                CanCancel: false));

            return new SystemHealthResult(
                SystemHealthOperationMode.DeepVerify,
                verdict,
                summary,
                NormalizeOutput(res.Output),
                CanOfferRepair: verdict == SystemHealthVerdict.CorruptionDetected);
        }
        finally
        {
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
                CanOfferRepair: false);
        }

        lock (_cancelLock)
        {
            _activeMode = SystemHealthOperationMode.Repair;
            _verifyOnlyCts = null; // Onarım modunda iptal kesinlikle kilitli
        }

        try
        {
            onProgress?.Invoke(new SystemHealthProgress(
                SystemHealthOperationMode.Repair,
                Strings.HealthRepairRestorePointStep,
                5,
                CanCancel: false));

            string rpNote = restorePointOverride is not null
                ? restorePointOverride(isAdmin, Strings.HealthRepairRestorePointLabel)
                : backupManager.TryCreateDailyRestorePoint(isAdmin, Strings.HealthRepairRestorePointLabel);

            // Adım 1: DISM /Online /Cleanup-Image /RestoreHealth (CancellationToken.None — yarıda kesilmez!)
            onProgress?.Invoke(new SystemHealthProgress(
                SystemHealthOperationMode.Repair,
                Strings.HealthRepairDismStepFormat(0),
                10,
                CanCancel: false));

            var dismRes = await _runner.RunAsync(
                "dism.exe",
                "/Online /Cleanup-Image /RestoreHealth",
                pct =>
                {
                    int mapped = 10 + (int)(pct * 0.45);
                    onProgress?.Invoke(new SystemHealthProgress(
                        SystemHealthOperationMode.Repair,
                        Strings.HealthRepairDismStepFormat(pct),
                        mapped,
                        CanCancel: false));
                },
                CancellationToken.None);

            // Adım 2: sfc /scannow (CancellationToken.None — yarıda kesilmez!)
            onProgress?.Invoke(new SystemHealthProgress(
                SystemHealthOperationMode.Repair,
                Strings.HealthRepairSfcStepFormat(0),
                55,
                CanCancel: false));

            var sfcRes = await _runner.RunAsync(
                "sfc.exe",
                "/scannow",
                pct =>
                {
                    int mapped = 55 + (int)(pct * 0.45);
                    onProgress?.Invoke(new SystemHealthProgress(
                        SystemHealthOperationMode.Repair,
                        Strings.HealthRepairSfcStepFormat(pct),
                        mapped,
                        CanCancel: false));
                },
                CancellationToken.None);

            bool ok = dismRes.ExitCode == 0 && sfcRes.ExitCode == 0;
            string combined = $"[DISM /RestoreHealth (kod={dismRes.ExitCode})]\n{NormalizeOutput(dismRes.Output)}\n\n[sfc /scannow (kod={sfcRes.ExitCode})]\n{NormalizeOutput(sfcRes.Output)}";
            string summary = ok ? Strings.HealthRepairCompleted : Strings.HealthRepairPartialOrFailedFormat(dismRes.ExitCode, sfcRes.ExitCode);

            onProgress?.Invoke(new SystemHealthProgress(
                SystemHealthOperationMode.Repair,
                summary,
                100,
                CanCancel: false));

            return new SystemHealthResult(
                SystemHealthOperationMode.Repair,
                ok ? SystemHealthVerdict.Repaired : SystemHealthVerdict.Failed,
                summary,
                combined,
                CanOfferRepair: !ok,
                RestorePointNote: rpNote);
        }
        finally
        {
            lock (_cancelLock)
            {
                _activeMode = SystemHealthOperationMode.Idle;
                _verifyOnlyCts = null;
            }
        }
    }

    private static string NormalizeOutput(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;
        return raw.Replace("\0", string.Empty).Trim();
    }

    private sealed class WinSystemHealthCommandRunner : ISystemHealthCommandRunner
    {
        public async Task<SystemHealthCommandResult> RunAsync(
            string fileName,
            string arguments,
            Action<int>? onPercent,
            CancellationToken cancellationToken)
        {
            var sb = new StringBuilder();
            var psi = new ProcessStartInfo(fileName, arguments)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var proc = Process.Start(psi)
                ?? throw new InvalidOperationException($"{fileName} başlatılamadı.");

            void HandleChunk(string? data)
            {
                if (string.IsNullOrEmpty(data)) return;
                string cleaned = data.Replace("\0", string.Empty);
                lock (sb) sb.AppendLine(cleaned);
                if (TryParsePercent(cleaned) is int pct)
                    onPercent?.Invoke(pct);
            }

            proc.OutputDataReceived += (_, e) => HandleChunk(e.Data);
            proc.ErrorDataReceived += (_, e) => HandleChunk(e.Data);
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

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

            int exitCode = cancelled ? -1 : proc.ExitCode;
            string output;
            lock (sb) output = sb.ToString();
            return new SystemHealthCommandResult(exitCode, output, cancelled);
        }
    }
}
