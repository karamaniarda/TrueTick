using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TrueTick.Services;

public enum ReadinessStatus
{
    Ok,
    Info,
    Warn
}

public sealed record GameReadinessCheckItem(
    string Key,
    string Title,
    ReadinessStatus Status,
    string Detail,
    string? ActionLabel = null,
    string? ActionKey = null
);

public sealed record GameReadinessReport(
    DateTime CheckedAt,
    long ElapsedMs,
    bool IsReady,
    int OkCount,
    int WarnCount,
    IReadOnlyList<GameReadinessCheckItem> Items,
    IReadOnlyList<DetectedOverlay> DetectedOverlays
);

/// <summary>
/// Elle basılan tek düğme ile çalışan ~200 ms salt-okunur "Oyuna Hazır mı?" kontrol motoru.
/// 7 kriteri denetler: şarj/güç, panel Hz, seçili oyun GPU tercihi, açık overlay sayısı,
/// bulut senkronizasyonu, Windows Update ve Defender aktif taraması.
/// Üçüncü parti süreç öldürmez; yalnızca TrueTick'in kendi geri alınabilir düzeltmelerini önerir.
/// </summary>
public static class GameReadinessService
{
    public const string ActionFixSelectedGameGpu = "fix_selected_game_gpu";

    private const string CbsSessionsPendingKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\SessionsPending";

    public static GameReadinessReport RunLiveCheck(
        HardwareSnapshot hw,
        InstalledGameEntry? selectedGame,
        ElevationContext? elevation = null)
    {
        var sw = Stopwatch.StartNew();
        var procNames = OverlayDetector.CaptureRunningProcessNames();
        var wuSignal = ProbeWindowsUpdateActivity(procNames);
        var report = Evaluate(hw, selectedGame, procNames, elevation, wuSignal);
        sw.Stop();
        return report with { ElapsedMs = sw.ElapsedMilliseconds };
    }

    /// <summary>
    /// Admin yetkisi ve OpenProcess gerektirmeyen salt-okunur aktif Windows Update göstergelerini okur:
    /// 1) Resmi WUA COM IUpdateInstaller.IsBusy (aktif kurulum/kaldırma sürerken true; boşta wuauserv/MoUsoCoreWorker varken false)
    /// 2) CBS SessionsPending\Exclusive &gt; 0 (aktif paket kurulum oturumu)
    /// 3) Gerçek aktif güncelleme kurulum süreçleri (SetupHost / WindowsUpdateBox / wusa)
    /// </summary>
    public static WindowsUpdateActivitySignal ProbeWindowsUpdateActivity(IEnumerable<string> runningProcessNames)
    {
        bool hasActiveSetupProc = OverlayDetector.IsWindowsUpdateActive(runningProcessNames);
        bool cbsExclusive = ReadCbsExclusiveSessionActive();
        bool installerBusy = ProbeUpdateInstallerIsBusy();
        return new WindowsUpdateActivitySignal(installerBusy, cbsExclusive, hasActiveSetupProc);
    }

    internal static bool ReadCbsExclusiveSessionActive()
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = root.OpenSubKey(CbsSessionsPendingKey, writable: false);
            object? val = key?.GetValue("Exclusive");
            return val is not null && Convert.ToInt32(val) > 0;
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("GameReadinessService.ReadCbsExclusiveSession", ex);
            return false;
        }
    }

    internal static bool ProbeUpdateInstallerIsBusy()
    {
        object? installer = null;
        try
        {
            Type? comType = Type.GetTypeFromProgID("Microsoft.Update.Installer", throwOnError: false);
            if (comType is null)
                return false;

            installer = Activator.CreateInstance(comType);
            if (installer is null)
                return false;

            object? busyObj = comType.InvokeMember(
                "IsBusy",
                BindingFlags.GetProperty,
                binder: null,
                target: installer,
                args: null);
            return busyObj is bool b && b;
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("GameReadinessService.ProbeUpdateInstallerIsBusy", ex);
            return false;
        }
        finally
        {
            if (installer is not null && Marshal.IsComObject(installer))
            {
                try { Marshal.FinalReleaseComObject(installer); }
                catch { }
            }
        }
    }

    public static GameReadinessReport Evaluate(
        HardwareSnapshot hw,
        InstalledGameEntry? selectedGame,
        IEnumerable<string> runningProcessNames,
        ElevationContext? elevation = null,
        WindowsUpdateActivitySignal? windowsUpdateSignal = null)
    {
        ArgumentNullException.ThrowIfNull(hw);
        var procList = runningProcessNames as IReadOnlyList<string> ?? runningProcessNames.ToList();
        var items = new List<GameReadinessCheckItem>(7);

        // 1. Şarj ve Güç Durumu
        if (hw.IsOnBattery)
        {
            items.Add(new GameReadinessCheckItem(
                Key: "power",
                Title: Strings.ReadinessCheckPowerTitle,
                Status: ReadinessStatus.Warn,
                Detail: Strings.ReadinessPowerOnBattery));
        }
        else if (PowerNative.IsEfficiencyOverlayLocked(hw.ActiveOverlayAcPowerScheme))
        {
            items.Add(hw.IsHetero
                ? new GameReadinessCheckItem(
                    Key: "power",
                    Title: Strings.ReadinessCheckPowerTitle,
                    Status: ReadinessStatus.Warn,
                    Detail: Strings.ReadinessPowerEfficiencyLock,
                    ActionLabel: Strings.BriefingGoOptimizationsAction,
                    ActionKey: AdvisorEngine.ActionGoOptimizations)
                : new GameReadinessCheckItem(
                    Key: "power",
                    Title: Strings.ReadinessCheckPowerTitle,
                    Status: ReadinessStatus.Warn,
                    Detail: Strings.ReadinessPowerEfficiencyLockManual));
        }
        else
        {
            items.Add(new GameReadinessCheckItem(
                Key: "power",
                Title: Strings.ReadinessCheckPowerTitle,
                Status: ReadinessStatus.Ok,
                Detail: Strings.ReadinessPowerOkFormat(PowerNative.LocalizePowerSchemeName(hw.ActivePowerSchemeGuid, hw.ActivePowerSchemeName))));
        }

        // 2. Panel Yenileme Hızı (Hz)
        var fixableDisplay = hw.Displays.FirstOrDefault(d => DisplayRefreshService.CanOfferRefreshFix(hw, d));
        var batteryUnderclocked = hw.Displays.FirstOrDefault(d => d.IsUnderclocked && hw.IsOnBattery);

        if (fixableDisplay is not null)
        {
            items.Add(new GameReadinessCheckItem(
                Key: "display_hz",
                Title: Strings.ReadinessCheckHzTitle,
                Status: ReadinessStatus.Warn,
                Detail: Strings.ReadinessHzUnderclockedFormat(fixableDisplay.CurrentHz, fixableDisplay.MaxSupportedHz),
                ActionLabel: Strings.BriefingDisplayFixAction(fixableDisplay.MaxSupportedHz),
                ActionKey: AdvisorEngine.BuildFixHzActionKey(fixableDisplay.DeviceName)));
        }
        else if (batteryUnderclocked is not null)
        {
            items.Add(new GameReadinessCheckItem(
                Key: "display_hz",
                Title: Strings.ReadinessCheckHzTitle,
                Status: ReadinessStatus.Info,
                Detail: Strings.ReadinessHzBatteryFormat(batteryUnderclocked.CurrentHz, batteryUnderclocked.MaxSupportedHz)));
        }
        else
        {
            var primary = hw.Displays.FirstOrDefault(d => d.IsPrimary) ?? hw.Displays.FirstOrDefault();
            string hzDetail = primary is not null
                ? Strings.ReadinessHzOkFormat(primary.CurrentHz)
                : Strings.ReadinessHzUnavailable;
            items.Add(new GameReadinessCheckItem(
                Key: "display_hz",
                Title: Strings.ReadinessCheckHzTitle,
                Status: ReadinessStatus.Ok,
                Detail: hzDetail));
        }

        // 3. Seçili Oyun GPU Tercihi (yalnızca hibrit sistemlerde aksiyon sunar)
        if (!hw.IsHybridGpu)
        {
            items.Add(new GameReadinessCheckItem(
                Key: "game_gpu",
                Title: Strings.ReadinessCheckGpuTitle,
                Status: ReadinessStatus.Ok,
                Detail: Strings.ReadinessGpuSingleOk));
        }
        else if (selectedGame is null)
        {
            items.Add(new GameReadinessCheckItem(
                Key: "game_gpu",
                Title: Strings.ReadinessCheckGpuTitle,
                Status: ReadinessStatus.Info,
                Detail: Strings.ReadinessGpuNoGameSelected));
        }
        else if (selectedGame.HasHighPerformanceGpu)
        {
            items.Add(new GameReadinessCheckItem(
                Key: "game_gpu",
                Title: Strings.ReadinessCheckGpuTitle,
                Status: ReadinessStatus.Ok,
                Detail: Strings.ReadinessGpuAssignedFormat(selectedGame.Title)));
        }
        else if (elevation?.IsCrossAccountElevation == true)
        {
            items.Add(new GameReadinessCheckItem(
                Key: "game_gpu",
                Title: Strings.ReadinessCheckGpuTitle,
                Status: ReadinessStatus.Warn,
                Detail: Strings.CrossAccountCardLockNote));
        }
        else if (string.IsNullOrWhiteSpace(selectedGame.ExecutablePath))
        {
            items.Add(new GameReadinessCheckItem(
                Key: "game_gpu",
                Title: Strings.ReadinessCheckGpuTitle,
                Status: ReadinessStatus.Info,
                Detail: Strings.ReadinessGpuExeMissingFormat(selectedGame.Title)));
        }
        else
        {
            items.Add(new GameReadinessCheckItem(
                Key: "game_gpu",
                Title: Strings.ReadinessCheckGpuTitle,
                Status: ReadinessStatus.Warn,
                Detail: Strings.ReadinessGpuNotAssignedFormat(selectedGame.Title),
                ActionLabel: Strings.GameGpuAssignButton,
                ActionKey: ActionFixSelectedGameGpu));
        }

        // 4. Katman Destekli Açık Uygulamalar (salt-okunur — süreç adından katmanın açık olduğu kesinleşmediği için daima Info)
        var overlays = OverlayDetector.DetectOverlays(procList);
        if (overlays.Count == 0)
        {
            items.Add(new GameReadinessCheckItem(
                Key: "overlays",
                Title: Strings.ReadinessCheckOverlayTitle,
                Status: ReadinessStatus.Ok,
                Detail: Strings.ReadinessOverlayNone));
        }
        else
        {
            string names = string.Join(", ", overlays.Select(o => o.DisplayName));
            items.Add(new GameReadinessCheckItem(
                Key: "overlays",
                Title: Strings.ReadinessCheckOverlayTitle,
                Status: ReadinessStatus.Info,
                Detail: Strings.ReadinessOverlayDetectedFormat(overlays.Count, names)));
        }

        // 5. Bulut Senkronizasyonu (salt-okunur)
        var cloudApps = OverlayDetector.DetectCloudSyncApps(procList);
        if (cloudApps.Count == 0)
        {
            items.Add(new GameReadinessCheckItem(
                Key: "cloud_sync",
                Title: Strings.ReadinessCheckCloudTitle,
                Status: ReadinessStatus.Ok,
                Detail: Strings.ReadinessCloudNone));
        }
        else
        {
            items.Add(new GameReadinessCheckItem(
                Key: "cloud_sync",
                Title: Strings.ReadinessCheckCloudTitle,
                Status: ReadinessStatus.Info,
                Detail: Strings.ReadinessCloudActiveFormat(string.Join(", ", cloudApps))));
        }

        // 6. Windows Update (salt-okunur — yalnızca doğrulanabilir aktif kurulum/oturum sinyali)
        bool wuActive = OverlayDetector.IsWindowsUpdateActive(procList, windowsUpdateSignal);
        items.Add(new GameReadinessCheckItem(
            Key: "windows_update",
            Title: Strings.ReadinessCheckUpdateTitle,
            Status: wuActive ? ReadinessStatus.Warn : ReadinessStatus.Ok,
            Detail: wuActive ? Strings.ReadinessUpdateActive : Strings.ReadinessUpdateIdle));

        // 7. Windows Defender Aktif Taraması (salt-okunur)
        bool defActive = OverlayDetector.IsDefenderScanActive(procList);
        items.Add(new GameReadinessCheckItem(
            Key: "defender",
            Title: Strings.ReadinessCheckDefenderTitle,
            Status: defActive ? ReadinessStatus.Warn : ReadinessStatus.Ok,
            Detail: defActive ? Strings.ReadinessDefenderScanning : Strings.ReadinessDefenderIdle));

        int okCount = items.Count(i => i.Status == ReadinessStatus.Ok);
        int warnCount = items.Count(i => i.Status == ReadinessStatus.Warn);

        return new GameReadinessReport(
            CheckedAt: DateTime.Now,
            ElapsedMs: 0,
            IsReady: warnCount == 0,
            OkCount: okCount,
            WarnCount: warnCount,
            Items: items,
            DetectedOverlays: overlays);
    }
}
