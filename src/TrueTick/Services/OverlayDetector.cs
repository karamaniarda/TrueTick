using System.Diagnostics;

namespace TrueTick.Services;

public sealed record DetectedOverlay(
    string Id,
    string DisplayName,
    string MatchedProcessName
);

/// <summary>
/// Windows Update için doğrulanabilir aktif kurulum/oturum sinyalleri.
/// Boşta çalışan wuauserv, MoUsoCoreWorker, TrustedInstaller veya UsoClient tek başına aktif sayılmaz.
/// </summary>
public sealed record WindowsUpdateActivitySignal(
    bool InstallerIsBusy,
    bool CbsExclusiveSessionActive,
    bool HasActiveSetupProcess
)
{
    public bool IsActive => InstallerIsBusy || CbsExclusiveSessionActive || HasActiveSetupProcess;
}

/// <summary>
/// Tamamen salt-okunur çalışan arayüz katmanı (overlay), bulut senkronizasyonu,
/// Windows Update ve aktif Defender taraması dedektörü.
/// OpenProcess veya süreç sonlandırma API'leri ASLA kullanılmaz.
/// </summary>
public static class OverlayDetector
{
    private sealed record OverlaySignature(string Id, string DisplayName, string[] ProcessNames);
    private sealed record CloudSyncSignature(string DisplayName, string[] ProcessNames);

    private static readonly OverlaySignature[] OverlaySignatures =
    {
        new("steam_overlay", "Steam Arayüz Katmanı", new[] { "GameOverlayUI" }),
        new("nvidia_overlay", "NVIDIA Arayüz Katmanı", new[] { "NVIDIA Overlay", "nvsphelper64", "NVIDIA Share" }),
        new("amd_overlay", "AMD Yazılım Katmanı", new[] { "RadeonSoftware", "AMDRSServ" }),
        new("discord_overlay", "Discord Katmanı", new[] { "Discord", "DiscordPTB", "DiscordCanary" }),
        new("rtss_overlay", "RivaTuner (RTSS)", new[] { "RTSS" }),
        new("afterburner", "MSI Afterburner", new[] { "MSIAfterburner" }),
        new("overwolf", "Overwolf", new[] { "Overwolf", "OverwolfBrowser" }),
        new("xbox_gamebar", "Xbox Game Bar", new[] { "GameBar" }),
        new("medal", "Medal Kayıt Katmanı", new[] { "Medal", "MedalEncoder" }),
        new("razer_cortex", "Razer Cortex", new[] { "RazerCortex" }),
        new("steelseries_gg", "SteelSeries Moments", new[] { "SteelSeriesGG" })
    };

    private static readonly CloudSyncSignature[] CloudSyncSignatures =
    {
        new("OneDrive", new[] { "OneDrive" }),
        new("Google Drive", new[] { "GoogleDriveFS" }),
        new("Dropbox", new[] { "Dropbox" }),
        new("iCloud Drive", new[] { "iCloudDrive" }),
        new("MEGA", new[] { "MEGAsync" }),
        new("Nextcloud", new[] { "nextcloud" })
    };

    // Yalnızca gerçek aktif Windows özellik/toplu güncelleme kurulum yürütücüleri.
    // Boşta/periyodik kontrolde bekleyen MoUsoCoreWorker, TrustedInstaller, UsoClient, wuauclt veya tek başına TiWorker hariçtir.
    private static readonly HashSet<string> WindowsUpdateSetupProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "SetupHost",
        "WindowsUpdateBox",
        "wusa"
    };

    private static readonly HashSet<string> DefenderActiveScanProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "MpCmdRun"
    };

    public static IReadOnlyList<string> CaptureRunningProcessNames()
    {
        var names = new List<string>();
        try
        {
            foreach (var proc in Process.GetProcesses())
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(proc.ProcessName))
                        names.Add(proc.ProcessName);
                }
                catch
                {
                }
                finally
                {
                    proc.Dispose();
                }
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("OverlayDetector.CaptureProcesses", ex);
        }
        return names;
    }

    public static IReadOnlyList<DetectedOverlay> DetectOverlays(IEnumerable<string> runningProcessNames)
    {
        var procSet = new HashSet<string>(
            runningProcessNames.Where(n => !string.IsNullOrWhiteSpace(n)).Select(NormalizeProcName),
            StringComparer.OrdinalIgnoreCase);

        var hits = new List<DetectedOverlay>();
        foreach (var sig in OverlaySignatures)
        {
            foreach (string proc in sig.ProcessNames)
            {
                if (procSet.Contains(NormalizeProcName(proc)))
                {
                    hits.Add(new DetectedOverlay(sig.Id, sig.DisplayName, proc));
                    break;
                }
            }
        }
        return hits;
    }

    public static IReadOnlyList<string> DetectCloudSyncApps(IEnumerable<string> runningProcessNames)
    {
        var procSet = new HashSet<string>(
            runningProcessNames.Where(n => !string.IsNullOrWhiteSpace(n)).Select(NormalizeProcName),
            StringComparer.OrdinalIgnoreCase);

        var hits = new List<string>();
        foreach (var sig in CloudSyncSignatures)
        {
            if (sig.ProcessNames.Any(p => procSet.Contains(NormalizeProcName(p))))
                hits.Add(sig.DisplayName);
        }
        return hits;
    }

    public static bool IsWindowsUpdateActive(IEnumerable<string> runningProcessNames)
    {
        foreach (string name in runningProcessNames)
        {
            if (!string.IsNullOrWhiteSpace(name) && WindowsUpdateSetupProcesses.Contains(NormalizeProcName(name)))
                return true;
        }
        return false;
    }

    public static bool IsWindowsUpdateActive(
        IEnumerable<string> runningProcessNames,
        WindowsUpdateActivitySignal? liveSignal)
    {
        if (liveSignal is not null)
            return liveSignal.IsActive || IsWindowsUpdateActive(runningProcessNames);

        return IsWindowsUpdateActive(runningProcessNames);
    }

    public static bool IsDefenderScanActive(IEnumerable<string> runningProcessNames)
    {
        foreach (string name in runningProcessNames)
        {
            if (!string.IsNullOrWhiteSpace(name) && DefenderActiveScanProcesses.Contains(NormalizeProcName(name)))
                return true;
        }
        return false;
    }

    private static string NormalizeProcName(string raw)
    {
        string trimmed = raw.Trim();
        return trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? trimmed[..^4]
            : trimmed;
    }
}
