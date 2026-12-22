using System.Runtime.InteropServices;

namespace TrueTick.Services;

public enum ReBarState
{
    Enabled,
    Disabled,
    Unknown
}

public sealed record ReBarStatus(
    ReBarState State,
    long? MaxBarMemoryMb,
    string DisplayLabel
);

public sealed record DisplayColorInfo(
    bool IsSupported,
    bool IsAdvancedColorSupported,
    bool IsAdvancedColorEnabled,
    int BitsPerColorChannel,
    string DisplayLabel
);

public sealed record TimerResolutionSnapshot(
    uint Min100Ns,
    uint Max100Ns,
    uint Current100Ns,
    double MinMs,
    double MaxMs,
    double CurrentMs,
    bool IsSupported,
    DateTime MeasuredAt = default
)
{
    public static TimerResolutionSnapshot From100Ns(uint min100Ns, uint max100Ns, uint current100Ns, DateTime? measuredAt = null) =>
        new(
            Min100Ns: min100Ns,
            Max100Ns: max100Ns,
            Current100Ns: current100Ns,
            MinMs: Math.Round(min100Ns / 10_000.0, 3),
            MaxMs: Math.Round(max100Ns / 10_000.0, 3),
            CurrentMs: Math.Round(current100Ns / 10_000.0, 3),
            IsSupported: true,
            MeasuredAt: measuredAt ?? DateTime.Now);

    public static TimerResolutionSnapshot Unavailable =>
        new(0, 0, 0, 0, 0, 0, false, DateTime.Now);
}

public sealed record DeterministicProofMetric(
    string Key,
    string Label,
    string Value,
    bool IsHealthyTone
);

/// <summary>
/// Teknik Özet ve Tanılama 2x3 üst şeridi için tamamen deterministik metrik sağlayıcı.
/// Anlık oynayan boşta RAM veya çalışan süreç sayısı KESİNLİKLE dahil edilmez.
/// </summary>
public static class ProofSnapshotService
{
    private const uint QdcOnlyActivePaths = 0x00000002u;
    private const int DisplayConfigDeviceInfoGetAdvancedColorInfo = 9;

    [StructLayout(LayoutKind.Sequential)]
    private struct LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_RATIONAL
    {
        public uint Numerator;
        public uint Denominator;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_SOURCE_INFO
    {
        public LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_TARGET_INFO
    {
        public LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint outputTechnology;
        public uint rotation;
        public uint scaling;
        public DISPLAYCONFIG_RATIONAL refreshRate;
        public uint scanLineOrdering;
        [MarshalAs(UnmanagedType.Bool)]
        public bool targetAvailable;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_INFO
    {
        public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
        public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
        public uint flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_MODE_INFO
    {
        public uint infoType;
        public uint id;
        public LUID adapterId;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 48)]
        public byte[] data;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_DEVICE_INFO_HEADER
    {
        public int type;
        public uint size;
        public LUID adapterId;
        public uint id;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        public uint value;
        public uint colorEncoding;
        public int bitsPerColorChannel;
    }

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(
        uint flags,
        ref uint numPathArrayElements,
        [Out] DISPLAYCONFIG_PATH_INFO[] pathArray,
        ref uint numModeInfoArrayElements,
        [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
        IntPtr currentTopologyId);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO requestPacket);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryTimerResolution(
        out uint minimumResolution,
        out uint maximumResolution,
        out uint currentResolution);

    public static TimerResolutionSnapshot QueryTimerResolution()
    {
        try
        {
            int status = NtQueryTimerResolution(out uint minRes, out uint maxRes, out uint curRes);
            if (status == 0 && curRes > 0)
                return TimerResolutionSnapshot.From100Ns(minRes, maxRes, curRes);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Debug("ProofSnapshotService.QueryTimerResolution", ex);
        }
        return TimerResolutionSnapshot.Unavailable;
    }

    public static DisplayColorInfo EvaluateDisplayColorInfo(bool supported, bool enabled, int bitsPerChannel)
    {
        bool en = LocalizationService.IsEnglish;
        string bitText = bitsPerChannel > 0 ? $"{bitsPerChannel}-bit" : (en ? "Unknown bit" : "Bilinmiyor");
        string hdrText = enabled
            ? (en ? "HDR On" : "HDR Açık")
            : (supported ? (en ? "HDR Off (Supported)" : "HDR Kapalı (Destekli)") : "SDR");
        return new DisplayColorInfo(
            IsSupported: true,
            IsAdvancedColorSupported: supported,
            IsAdvancedColorEnabled: enabled,
            BitsPerColorChannel: bitsPerChannel,
            DisplayLabel: $"{bitText} • {hdrText}");
    }

    public static DisplayColorInfo QueryPrimaryDisplayColorInfo()
    {
        try
        {
            if (GetDisplayConfigBufferSizes(QdcOnlyActivePaths, out uint pathCount, out uint modeCount) != 0
                || pathCount == 0 || pathCount > 64 || modeCount > 256)
            {
                return new DisplayColorInfo(false, false, false, 0, Strings.ProofUnavailable);
            }

            var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
            if (QueryDisplayConfig(QdcOnlyActivePaths, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
                return new DisplayColorInfo(false, false, false, 0, Strings.ProofUnavailable);

            for (int i = 0; i < pathCount; i++)
            {
                var info = new DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO
                {
                    header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
                    {
                        type = DisplayConfigDeviceInfoGetAdvancedColorInfo,
                        size = (uint)Marshal.SizeOf<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO>(),
                        adapterId = paths[i].targetInfo.adapterId,
                        id = paths[i].targetInfo.id
                    }
                };
                if (DisplayConfigGetDeviceInfo(ref info) == 0 && info.bitsPerColorChannel > 0)
                {
                    bool advSupported = (info.value & 0x1u) != 0;
                    bool advEnabled = (info.value & 0x2u) != 0;
                    return EvaluateDisplayColorInfo(advSupported, advEnabled, info.bitsPerColorChannel);
                }
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Debug("ProofSnapshotService.QueryDisplayColor", ex);
        }

        return new DisplayColorInfo(false, false, false, 0, Strings.ProofUnavailable);
    }

    public static IReadOnlyList<DeterministicProofMetric> BuildDiagnosticsStripMetrics(
        HardwareSnapshot hw,
        ReBarStatus rebar,
        DefaultAudioEndpointInfo? audioEndpoint = null,
        DisplayColorInfo? colorInfo = null)
    {
        ArgumentNullException.ThrowIfNull(hw);

        bool en = LocalizationService.IsEnglish;
        string audioVal = audioEndpoint is not null && !string.IsNullOrWhiteSpace(audioEndpoint.FormatLabel)
            ? audioEndpoint.FormatLabel
            : Strings.ProofUnavailable;
        bool audioHealthy = audioEndpoint is null || audioEndpoint.SampleRate is 0 or 48000 or 44100 or 96000;

        var color = colorInfo ?? new DisplayColorInfo(false, false, false, 0, Strings.ProofUnavailable);

        string secVal = en
            ? $"HVCI: {ModuleLocalization.TranslateSecurityFlag(hw.HvciStatus)} • BitLocker: {ModuleLocalization.TranslateSecurityFlag(hw.BitLockerStatus)}"
            : $"HVCI: {hw.HvciStatus} • BitLocker: {hw.BitLockerStatus}";

        return new[]
        {
            new DeterministicProofMetric("rebar", Strings.ProofMetricReBar, rebar.DisplayLabel, rebar.State == ReBarState.Enabled),
            new DeterministicProofMetric("hpet", Strings.ProofMetricHpet, hw.IsHpetForced ? Strings.ProofHpetForced : Strings.ProofHpetDefault, !hw.IsHpetForced),
            new DeterministicProofMetric("trim", Strings.ProofMetricTrim, hw.IsTrimEnabled ? Strings.ProofTrimEnabled : Strings.ProofTrimDisabled, hw.IsTrimEnabled),
            new DeterministicProofMetric("audio_format", en ? "Audio Format" : "Ses Formatı", audioVal, audioHealthy),
            new DeterministicProofMetric("hdr_bit", "HDR / Bit", color.DisplayLabel, color.IsSupported),
            new DeterministicProofMetric("security", en ? "HVCI & BitLocker" : "HVCI ve BitLocker", secVal, true)
        };
    }
    public static ReBarStatus EvaluateReBarStatus(long? maxBarMemoryMb)
    {
        if (!maxBarMemoryMb.HasValue || maxBarMemoryMb.Value <= 0)
            return new ReBarStatus(ReBarState.Unknown, null, Strings.ProofReBarUnknown);

        // Standart PCIe GPU BAR sınırı 256 MB'tır; >256 MB (tipik 512 MB..24 GB) ReBAR etkin olduğunu gösterir
        if (maxBarMemoryMb.Value > 256)
        {
            string sizeText = maxBarMemoryMb.Value >= 1024
                ? $"{Strings.FormatDecimal(Math.Round(maxBarMemoryMb.Value / 1024.0, 1), "0.#")} GB"
                : $"{maxBarMemoryMb.Value} MB";
            return new ReBarStatus(ReBarState.Enabled, maxBarMemoryMb.Value, Strings.ProofReBarEnabledFormat(sizeText));
        }

        return new ReBarStatus(ReBarState.Disabled, maxBarMemoryMb.Value, Strings.ProofReBarDisabledFormat(maxBarMemoryMb.Value));
    }

    public static ReBarStatus DetectPrimaryGpuReBar(HardwareSnapshot? hw)
    {
        if (hw is null || hw.GpuDevices.Count == 0)
            return EvaluateReBarStatus(null);

        long bestBarMb = 0;
        foreach (var gpu in hw.GpuDevices)
        {
            if (!HardwareProbe.IsReBarEligibleDiscreteGpu(gpu))
                continue;

            long? barMb = gpu.MaxBarMemoryMb is > 0
                ? gpu.MaxBarMemoryMb
                : HardwareProbe.TryQueryMaxPciMemoryRangeMb(gpu.PciInstanceId);
            if (barMb.HasValue && barMb.Value > bestBarMb)
                bestBarMb = barMb.Value;
        }

        return EvaluateReBarStatus(bestBarMb > 0 ? bestBarMb : null);
    }

    public static IReadOnlyList<DeterministicProofMetric> BuildDeterministicMetrics(
        HardwareSnapshot hw,
        (int Ready, int Total) safeBaseline,
        TimerResolutionSnapshot timer,
        ReBarStatus rebar)
    {
        ArgumentNullException.ThrowIfNull(hw);

        var primaryDisplay = hw.Displays.FirstOrDefault(d => d.IsPrimary) ?? hw.Displays.FirstOrDefault();
        string displayVal = primaryDisplay is not null
            ? (LocalizationService.IsEnglish
                ? $"{primaryDisplay.CurrentHz} Hz / max {primaryDisplay.MaxSupportedHz} Hz"
                : $"{primaryDisplay.CurrentHz} Hz / maks. {primaryDisplay.MaxSupportedHz} Hz")
            : "—";

        string timerVal = timer.IsSupported
            ? (LocalizationService.IsEnglish
                ? $"{Strings.FormatDecimal(timer.CurrentMs, "0.###")} ms (range: {Strings.FormatDecimal(timer.MaxMs, "0.###")}–{Strings.FormatDecimal(timer.MinMs, "0.###")} ms)"
                : $"{Strings.FormatDecimal(timer.CurrentMs, "0.###")} ms (aralık: {Strings.FormatDecimal(timer.MaxMs, "0.###")}–{Strings.FormatDecimal(timer.MinMs, "0.###")} ms)")
            : Strings.ProofUnavailable;

        string secVal = LocalizationService.IsEnglish
            ? $"HVCI: {ModuleLocalization.TranslateSecurityFlag(hw.HvciStatus)} • BitLocker: {ModuleLocalization.TranslateSecurityFlag(hw.BitLockerStatus)}"
            : $"HVCI: {hw.HvciStatus} • BitLocker: {hw.BitLockerStatus}";

        string powerSchemeVal = PowerNative.LocalizePowerSchemeName(hw.ActivePowerSchemeGuid, hw.ActivePowerSchemeName);

        return new[]
        {
            new DeterministicProofMetric("rebar", Strings.ProofMetricReBar, rebar.DisplayLabel, rebar.State == ReBarState.Enabled),
            new DeterministicProofMetric("hpet", Strings.ProofMetricHpet, hw.IsHpetForced ? Strings.ProofHpetForced : Strings.ProofHpetDefault, !hw.IsHpetForced),
            new DeterministicProofMetric("trim", Strings.ProofMetricTrim, hw.IsTrimEnabled ? Strings.ProofTrimEnabled : Strings.ProofTrimDisabled, hw.IsTrimEnabled),
            new DeterministicProofMetric("timer", Strings.ProofMetricTimer, timerVal, timer.IsSupported),
            new DeterministicProofMetric("display_hz", Strings.ProofMetricDisplayHz, displayVal, primaryDisplay is null || !primaryDisplay.IsUnderclocked),
            new DeterministicProofMetric("power_plan", Strings.ProofMetricPowerPlan, powerSchemeVal, !PowerNative.IsEfficiencyOverlayLocked(hw.ActiveOverlayAcPowerScheme)),
            new DeterministicProofMetric("baseline", Strings.ProofMetricBaseline, $"{safeBaseline.Ready} / {safeBaseline.Total}", safeBaseline.Total > 0 && safeBaseline.Ready == safeBaseline.Total),
            new DeterministicProofMetric("security", Strings.ProofMetricSecurity, secVal, true)
        };
    }
}
