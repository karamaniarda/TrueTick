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
