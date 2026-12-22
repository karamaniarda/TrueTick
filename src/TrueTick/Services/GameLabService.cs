using System.Diagnostics;
using System.Runtime.InteropServices;

namespace TrueTick.Services;

public sealed record MousePollingResult(
    int SampleCount,
    double MeasuredHz,
    int EstimatedStandardHz,
    double AverageIntervalMs,
    double JitterMs,
    double PeakHz,
    double DurationSeconds
);

public sealed record TimerJitterProgress(
    double ElapsedSeconds,
    double TotalSeconds,
    int SampleCount,
    double LiveP50Ms,
    double LiveP95Ms,
    double LatestDeltaMs
);

public sealed record TimerJitterResult(
    int SampleCount,
    double TargetMs,
    double P50Ms,
    double P95Ms,
    double P99Ms,
    double MaxMs,
    double DurationSeconds,
    IReadOnlyList<double> SparklineMs,
    DateTime MeasuredAt
);

/// <summary>
/// On-demand, 100% offline latency & input diagnostics engine:
/// 1) Raw Input (WM_INPUT) 5s mouse polling & jitter test (active only while TrueTick window is open, zero background hook).
/// 2) 5s Waitable Timer Jitter test (CreateWaitableTimerExW high-res 1 ms target, p50/p95/p99/max + sparkline).
/// Zero network, socket, or ICMP calls.
/// </summary>
public static class GameLabService
{
    public const int MouseTestDurationSeconds = 5;
    public const int MouseTestTimestampCapacity = 40_000;
    public const int TimerJitterDurationSeconds = 5;
    public const int WmInputMessage = 0x00FF;

    private const uint CreateWaitableTimerHighResolution = 0x00000002u;
    private const uint TimerAllAccess = 0x001F0003u;
    private const uint WaitObject0 = 0x00000000u;

    private const ushort HidUsagePageGeneric = 0x01;
    private const ushort HidUsageGenericMouse = 0x02;
    private const uint RidevRemove = 0x00000001;
    private const uint RimTypeMouse = 0;
    private const uint RidHeader = 0x10000005;

    private static readonly int[] StandardPollingRates = { 125, 250, 500, 1000, 2000, 4000, 8000 };

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTDEVICE
    {
        public ushort usUsagePage;
        public ushort usUsage;
        public uint dwFlags;
        public IntPtr hwndTarget;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RAWINPUTHEADER
    {
        public uint dwType;
        public uint dwSize;
        public IntPtr hDevice;
        public IntPtr wParam;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices(
        [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 1)] RAWINPUTDEVICE[] pRawInputDevices,
        uint uiNumDevices,
        uint cbSize);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputData(
        IntPtr hRawInput,
        uint uiCommand,
        out RAWINPUTHEADER pData,
        ref uint pcbSize,
        uint cbSizeHeader);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWaitableTimerExW(
        IntPtr lpTimerAttributes,
        string? lpTimerName,
        uint dwFlags,
        uint dwDesiredAccess);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetWaitableTimer(
        IntPtr hTimer,
        ref long pDueTime,
        int lPeriod,
        IntPtr pfnCompletionRoutine,
        IntPtr lpArgToCompletionRoutine,
        bool fResume);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    // ---- 1. Raw Input Mouse Polling & Jitter ----

    public static bool RegisterWindowMouseRawInput(IntPtr hwnd)
        => RegisterWindowMouseRawInput(hwnd, out _);

    public static bool RegisterWindowMouseRawInput(IntPtr hwnd, out int win32Error)
    {
        win32Error = 0;
        if (hwnd == IntPtr.Zero) return false;
        var devices = new[]
        {
            new RAWINPUTDEVICE
            {
                usUsagePage = HidUsagePageGeneric,
                usUsage = HidUsageGenericMouse,
                dwFlags = 0, // Receives WM_INPUT only while TrueTick window is active
                hwndTarget = hwnd
            }
        };
        bool ok = RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
        if (!ok)
            win32Error = Marshal.GetLastWin32Error();
        return ok;
    }

    public static void UnregisterWindowMouseRawInput()
    {
        try
        {
            var devices = new[]
            {
                new RAWINPUTDEVICE
                {
                    usUsagePage = HidUsagePageGeneric,
                    usUsage = HidUsageGenericMouse,
                    dwFlags = RidevRemove,
                    hwndTarget = IntPtr.Zero
                }
            };
            RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
        }
        catch (Exception ex)
        {
            DiagnosticLog.Debug("GameLabService.UnregisterRawInput", ex);
        }
    }

    public static bool IsMouseRawInputHandle(IntPtr lParam)
    {
        if (lParam == IntPtr.Zero) return false;
        uint headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
        uint dataSize = headerSize;
        uint res = GetRawInputData(lParam, RidHeader, out var header, ref dataSize, headerSize);
        return res != uint.MaxValue && header.dwType == RimTypeMouse;
    }

    public static MousePollingResult AnalyzeMousePollingTimestampsUs(
        IReadOnlyList<double> timestampsMicroseconds,
        double durationSeconds = MouseTestDurationSeconds)
    {
        if (timestampsMicroseconds is null || timestampsMicroseconds.Count < 3)
            return new MousePollingResult(timestampsMicroseconds?.Count ?? 0, 0, 0, 0, 0, 0, durationSeconds);

        var deltasMs = new List<double>(timestampsMicroseconds.Count - 1);
        for (int i = 1; i < timestampsMicroseconds.Count; i++)
        {
            double dtMs = (timestampsMicroseconds[i] - timestampsMicroseconds[i - 1]) / 1000.0;
            // Exclude pauses (>50 ms) and invalid zero/negative intervals (<0.05 ms)
            if (dtMs >= 0.05 && dtMs <= 50.0)
                deltasMs.Add(dtMs);
        }

        if (deltasMs.Count < 2)
            return new MousePollingResult(timestampsMicroseconds.Count, 0, 0, 0, 0, 0, durationSeconds);

        deltasMs.Sort();
        double medianMs = deltasMs.Count % 2 == 1
            ? deltasMs[deltasMs.Count / 2]
            : (deltasMs[(deltasMs.Count / 2) - 1] + deltasMs[deltasMs.Count / 2]) / 2.0;

        int trimCount = Math.Max(0, (int)(deltasMs.Count * 0.05));
        int coreCount = Math.Max(2, deltasMs.Count - (trimCount * 2));
        var core = deltasMs.Skip(trimCount).Take(coreCount).ToList();

        double avgMs = core.Average();
        double variance = core.Sum(d => (d - avgMs) * (d - avgMs)) / core.Count;
        double jitterMs = Math.Sqrt(variance);

        double measuredHz = medianMs > 0 ? Math.Round(1000.0 / medianMs, 1) : 0;
        double p10Ms = deltasMs[Math.Max(0, (int)(deltasMs.Count * 0.10))];
        double peakHz = p10Ms > 0 ? Math.Round(1000.0 / p10Ms, 1) : measuredHz;
        int snappedHz = SnapToStandardPollingRate(measuredHz);

        return new MousePollingResult(
            SampleCount: deltasMs.Count + 1,
            MeasuredHz: measuredHz,
            EstimatedStandardHz: snappedHz,
            AverageIntervalMs: Math.Round(avgMs, 3),
            JitterMs: Math.Round(jitterMs, 3),
            PeakHz: peakHz,
            DurationSeconds: durationSeconds);
    }

    public static int SnapToStandardPollingRate(double measuredHz)
    {
        if (measuredHz <= 0) return 0;
        int best = StandardPollingRates[0];
        double bestDist = Math.Abs(measuredHz - best);
        foreach (int rate in StandardPollingRates)
        {
            double dist = Math.Abs(measuredHz - rate);
            if (dist < bestDist)
            {
                bestDist = dist;
                best = rate;
            }
        }
        return best;
    }

    // ---- 2. Waitable Timer Jitter (5s, 1 ms target, Task.Run, p50/p95/p99/max + sparkline) ----

    public static TimerJitterResult AnalyzeTimerJitterDeltasMs(
        IReadOnlyList<double> deltasMs,
        double targetMs = 1.0,
        double durationSeconds = TimerJitterDurationSeconds,
        int sparklinePointCount = 48,
        DateTime? measuredAt = null)
    {
        if (deltasMs is null || deltasMs.Count == 0)
        {
            return new TimerJitterResult(0, targetMs, 0, 0, 0, 0, durationSeconds, Array.Empty<double>(), measuredAt ?? DateTime.Now);
        }

        var valid = new List<double>(deltasMs.Count);
        for (int i = 0; i < deltasMs.Count; i++)
        {
            double v = deltasMs[i];
            if (!double.IsNaN(v) && !double.IsInfinity(v) && v >= 0.0 && v <= 500.0)
                valid.Add(v);
        }

        if (valid.Count == 0)
            return new TimerJitterResult(0, targetMs, 0, 0, 0, 0, durationSeconds, Array.Empty<double>(), measuredAt ?? DateTime.Now);

        var sorted = new List<double>(valid);
        sorted.Sort();

        double p50 = PercentileSorted(sorted, 0.50);
        double p95 = PercentileSorted(sorted, 0.95);
        double p99 = PercentileSorted(sorted, 0.99);
        double max = sorted[^1];

        var sparkline = DownsampleSparkline(valid, Math.Clamp(sparklinePointCount, 8, 120));

        return new TimerJitterResult(
            SampleCount: valid.Count,
            TargetMs: targetMs,
            P50Ms: Math.Round(p50, 3),
            P95Ms: Math.Round(p95, 3),
            P99Ms: Math.Round(p99, 3),
            MaxMs: Math.Round(max, 3),
            DurationSeconds: Math.Round(durationSeconds, 2),
            SparklineMs: sparkline,
            MeasuredAt: measuredAt ?? DateTime.Now);
    }

    private static double PercentileSorted(IReadOnlyList<double> sorted, double quantile)
    {
        if (sorted.Count == 0) return 0;
        if (sorted.Count == 1) return sorted[0];
        double idx = Math.Clamp(quantile, 0.0, 1.0) * (sorted.Count - 1);
        int lo = (int)Math.Floor(idx);
        int hi = Math.Min(sorted.Count - 1, lo + 1);
        double frac = idx - lo;
        return sorted[lo] + (sorted[hi] - sorted[lo]) * frac;
    }

    private static IReadOnlyList<double> DownsampleSparkline(IReadOnlyList<double> samples, int targetPoints)
    {
        if (samples.Count <= targetPoints)
            return samples.Select(v => Math.Round(v, 3)).ToList();

        var result = new List<double>(targetPoints);
        double bucketSize = (double)samples.Count / targetPoints;
        for (int b = 0; b < targetPoints; b++)
        {
            int start = (int)Math.Floor(b * bucketSize);
            int end = Math.Min(samples.Count, (int)Math.Floor((b + 1) * bucketSize));
            if (end <= start) end = Math.Min(samples.Count, start + 1);

            double peak = 0;
            for (int i = start; i < end; i++)
            {
                if (samples[i] > peak) peak = samples[i];
            }
            result.Add(Math.Round(peak, 3));
        }
        return result;
    }

    public static Task<TimerJitterResult> RunWaitableTimerJitterAsync(
        int durationSeconds = TimerJitterDurationSeconds,
        Action<TimerJitterProgress>? onProgress = null,
        CancellationToken cancellationToken = default)
    {
        int clampedSec = Math.Clamp(durationSeconds, 1, 15);
        return Task.Run(() => RunWaitableTimerJitterCore(clampedSec, onProgress, cancellationToken), cancellationToken);
    }

    private static TimerJitterResult RunWaitableTimerJitterCore(
        int durationSeconds,
        Action<TimerJitterProgress>? onProgress,
        CancellationToken cancellationToken)
    {
        const double targetMs = 1.0;
        long dueTime100Ns = -10_000L; // 1.0 ms relative
        var samples = new List<double>(durationSeconds * 1050);

        IntPtr hTimer = CreateWaitableTimerExW(IntPtr.Zero, null, CreateWaitableTimerHighResolution, TimerAllAccess);
        if (hTimer == IntPtr.Zero)
            hTimer = CreateWaitableTimerExW(IntPtr.Zero, null, 0u, TimerAllAccess);

        if (hTimer == IntPtr.Zero)
            return AnalyzeTimerJitterDeltasMs(Array.Empty<double>(), targetMs, durationSeconds);

        try
        {
            var totalSw = Stopwatch.StartNew();
            var progressSw = Stopwatch.StartNew();
            double totalLimitMs = durationSeconds * 1000.0;
            double ticksToMs = 1000.0 / Stopwatch.Frequency;

            while (totalSw.Elapsed.TotalMilliseconds < totalLimitMs && !cancellationToken.IsCancellationRequested)
            {
                long t0 = Stopwatch.GetTimestamp();
                long due = dueTime100Ns;
                if (!SetWaitableTimer(hTimer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
                    break;

                uint wait = WaitForSingleObject(hTimer, 500u);
                long t1 = Stopwatch.GetTimestamp();
                if (wait != WaitObject0)
                    break;

                double actualMs = (t1 - t0) * ticksToMs;
                double overshootMs = Math.Max(0.0, actualMs - targetMs);
                samples.Add(overshootMs);

                if (onProgress is not null && progressSw.ElapsedMilliseconds >= 200 && samples.Count >= 5)
                {
                    progressSw.Restart();
                    var snapshot = new List<double>(samples);
                    snapshot.Sort();
                    onProgress(new TimerJitterProgress(
                        ElapsedSeconds: Math.Round(totalSw.Elapsed.TotalSeconds, 1),
                        TotalSeconds: durationSeconds,
                        SampleCount: samples.Count,
                        LiveP50Ms: Math.Round(PercentileSorted(snapshot, 0.50), 3),
                        LiveP95Ms: Math.Round(PercentileSorted(snapshot, 0.95), 3),
                        LatestDeltaMs: Math.Round(overshootMs, 3)));
                }
            }

            totalSw.Stop();
            return AnalyzeTimerJitterDeltasMs(samples, targetMs, totalSw.Elapsed.TotalSeconds);
        }
        finally
        {
            _ = CloseHandle(hTimer);
        }
    }
}
