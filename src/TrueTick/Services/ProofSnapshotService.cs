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

public sealed record DeterministicProofMetric(
    string Key,
    string Label,
    string Value,
    bool IsHealthyTone
);

/// <summary>
/// Öncesi/Sonrası Kanıt ekranı için tamamen deterministik metrik sağlayıcı (B6).
/// Anlık oynayan boşta RAM veya çalışan süreç sayısı KESİNLİKLE dahil edilmez.
/// ReBAR (cfgmgr32 PCIe BAR bellek boyutu), HPET, TRIM, Timer çözünürlüğü,
/// ekran yenileme hızı, aktif güç planı ve Güvenli Temel durumunu okur.
/// </summary>
public static class ProofSnapshotService
{
    private const uint AllocLogConf = 0x00000002;
    private const uint ResTypeMem = 0x00000001;
    private const uint ResTypeMemLarge = 0x00000007;

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Locate_DevNodeW(out uint pdnDevInst, string pDeviceID, uint ulFlags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_First_Log_Conf(out IntPtr plcLogConf, uint dnDevInst, uint ulFlags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_Next_Res_Des(out IntPtr prdResDes, IntPtr rdResDes, uint forResource, out uint pResourceId, uint ulFlags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_Res_Des_Data_Size(out uint pulSize, IntPtr rdResDes, uint ulFlags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_Res_Des_Data(IntPtr rdResDes, [Out] byte[] buffer, uint bufferLen, uint ulFlags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Free_Res_Des_Handle(IntPtr rdResDes);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Free_Log_Conf_Handle(IntPtr lcLogConf);

    public static ReBarStatus EvaluateReBarStatus(long? maxBarMemoryMb)
    {
        if (!maxBarMemoryMb.HasValue || maxBarMemoryMb.Value <= 0)
            return new ReBarStatus(ReBarState.Unknown, null, Strings.ProofReBarUnknown);

        // Standart PCIe GPU BAR sınırı 256 MB'tır; >256 MB (tipik 512 MB..24 GB) ReBAR etkin olduğunu gösterir
        if (maxBarMemoryMb.Value > 256)
        {
            string sizeText = maxBarMemoryMb.Value >= 1024
                ? $"{Math.Round(maxBarMemoryMb.Value / 1024.0, 1):0.#} GB"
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
            if (string.IsNullOrWhiteSpace(gpu.PciInstanceId)
                || !gpu.PciInstanceId.StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            long? barMb = TryQueryMaxPciMemoryRangeMb(gpu.PciInstanceId);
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
                ? $"{timer.CurrentMs:0.###} ms (range: {timer.MaxMs:0.###}–{timer.MinMs:0.###} ms)"
                : $"{timer.CurrentMs:0.###} ms (aralık: {timer.MaxMs:0.###}–{timer.MinMs:0.###} ms)")
            : Strings.ProofUnavailable;

        string secVal = LocalizationService.IsEnglish
            ? $"HVCI: {ModuleLocalization.TranslateSecurityFlag(hw.HvciStatus)} • BitLocker: {ModuleLocalization.TranslateSecurityFlag(hw.BitLockerStatus)}"
            : $"HVCI: {hw.HvciStatus} • BitLocker: {hw.BitLockerStatus}";

        return new[]
        {
            new DeterministicProofMetric("rebar", Strings.ProofMetricReBar, rebar.DisplayLabel, rebar.State == ReBarState.Enabled),
            new DeterministicProofMetric("hpet", Strings.ProofMetricHpet, hw.IsHpetForced ? Strings.ProofHpetForced : Strings.ProofHpetDefault, !hw.IsHpetForced),
            new DeterministicProofMetric("trim", Strings.ProofMetricTrim, hw.IsTrimEnabled ? Strings.ProofTrimEnabled : Strings.ProofTrimDisabled, hw.IsTrimEnabled),
            new DeterministicProofMetric("timer", Strings.ProofMetricTimer, timerVal, timer.IsSupported),
            new DeterministicProofMetric("display_hz", Strings.ProofMetricDisplayHz, displayVal, primaryDisplay is null || !primaryDisplay.IsUnderclocked),
            new DeterministicProofMetric("power_plan", Strings.ProofMetricPowerPlan, hw.ActivePowerSchemeName, !PowerNative.IsEfficiencyOverlayLocked(hw.ActiveOverlayAcPowerScheme)),
            new DeterministicProofMetric("baseline", Strings.ProofMetricBaseline, $"{safeBaseline.Ready} / {safeBaseline.Total}", safeBaseline.Total > 0 && safeBaseline.Ready == safeBaseline.Total),
            new DeterministicProofMetric("security", Strings.ProofMetricSecurity, secVal, true)
        };
    }

    private static long? TryQueryMaxPciMemoryRangeMb(string pnpInstanceId)
    {
        IntPtr logConf = IntPtr.Zero;
        IntPtr current = IntPtr.Zero;
        try
        {
            if (CM_Locate_DevNodeW(out uint devInst, pnpInstanceId, 0) != 0)
                return null;

            if (CM_Get_First_Log_Conf(out logConf, devInst, AllocLogConf) != 0 || logConf == IntPtr.Zero)
                return null;

            current = logConf;
            long maxMb = 0;

            while (CM_Get_Next_Res_Des(out IntPtr next, current, 0, out uint resId, 0) == 0)
            {
                if (current != logConf)
                    CM_Free_Res_Des_Handle(current);
                current = next;

                uint resType = resId & 0x1Fu;
                if (resType != ResTypeMem && resType != ResTypeMemLarge)
                    continue;

                if (CM_Get_Res_Des_Data_Size(out uint size, current, 0) != 0 || size < 24)
                    continue;

                var buffer = new byte[size];
                if (CM_Get_Res_Des_Data(current, buffer, size, 0) != 0)
                    continue;

                // MEM_DES / MEM_LARGE_DES başlığında offset 8 = Alloc_Base (ulong), offset 16 = Alloc_End (ulong)
                ulong start = BitConverter.ToUInt64(buffer, 8);
                ulong end = BitConverter.ToUInt64(buffer, 16);
                if (end > start)
                {
                    ulong lengthBytes = (end - start) + 1;
                    long mb = (long)(lengthBytes / (1024UL * 1024UL));
                    if (mb > maxMb) maxMb = mb;
                }
            }

            return maxMb > 0 ? maxMb : null;
        }
        catch (Exception ex)
        {
            DiagnosticLog.Debug("ProofSnapshotService.QueryReBar", ex, pnpInstanceId);
            return null;
        }
        finally
        {
            if (current != IntPtr.Zero && current != logConf)
                try { CM_Free_Res_Des_Handle(current); } catch { }
            if (logConf != IntPtr.Zero)
                try { CM_Free_Log_Conf_Handle(logConf); } catch { }
        }
    }
}
