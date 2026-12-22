using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace TrueTick.Services.Modules;

public sealed class HybridGpuRoutingModule : IOptimizationModule
{
    public const string ModuleId = "hybrid_gpu_routing";
    private const string UserGpuPrefsSubKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

    public string Id => ModuleId;
    public string Title => "Arka Plan GPU Yönlendirme";
    public string Category => "Görüntü";
    public ModuleTier Tier => ModuleTier.Recommended;
    public bool RequiresAdmin => false;
    public bool WritesHkcu => true;
    public string IconGlyph => "\uE7F4";

    private sealed record ManagedAppTarget(string DisplayName, string RegistryValueName);

    private static List<ManagedAppTarget> DiscoverInstalledTargets()
    {
        var targets = new List<ManagedAppTarget>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddIfExists(string label, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            if (File.Exists(path) && seen.Add(path))
                targets.Add(new ManagedAppTarget(label, path));
        }

        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string progFiles86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        // Discord (latest app-* folder)
        string discordRoot = Path.Combine(localApp, "Discord");
        if (Directory.Exists(discordRoot))
        {
            try
            {
                string? latestApp = Directory.GetDirectories(discordRoot, "app-*")
                    .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault();
                if (!string.IsNullOrEmpty(latestApp))
                    AddIfExists("Discord", Path.Combine(latestApp, "Discord.exe"));
            }
            catch { }
        }

        // Opera GX (latest version folder + launcher)
        string operaGxRoot = Path.Combine(localApp, "Programs", "Opera GX");
        if (Directory.Exists(operaGxRoot))
        {
            try
            {
                string? latestVer = Directory.GetDirectories(operaGxRoot)
                    .Where(d => char.IsDigit(Path.GetFileName(d)[0]))
                    .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault();
                if (!string.IsNullOrEmpty(latestVer))
                    AddIfExists("Opera GX", Path.Combine(latestVer, "opera.exe"));
                AddIfExists("Opera GX Launcher", Path.Combine(operaGxRoot, "launcher.exe"));
            }
            catch { }
        }

        // Chrome
        AddIfExists("Google Chrome", Path.Combine(progFiles, "Google", "Chrome", "Application", "chrome.exe"));
        AddIfExists("Google Chrome", Path.Combine(progFiles86, "Google", "Chrome", "Application", "chrome.exe"));
        AddIfExists("Google Chrome", Path.Combine(localApp, "Google", "Chrome", "Application", "chrome.exe"));

        // Edge
        AddIfExists("Microsoft Edge", Path.Combine(progFiles86, "Microsoft", "Edge", "Application", "msedge.exe"));
        AddIfExists("Microsoft Edge", Path.Combine(progFiles, "Microsoft", "Edge", "Application", "msedge.exe"));

        // Spotify (Desktop + Store)
        AddIfExists("Spotify", Path.Combine(appData, "Spotify", "Spotify.exe"));
        string? spotifyAumid = FindStorePackageAumid("SpotifyAB.SpotifyMusic");
        if (!string.IsNullOrEmpty(spotifyAumid) && seen.Add(spotifyAumid))
            targets.Add(new ManagedAppTarget("Spotify (Store)", spotifyAumid));

        // Apple Music (Store)
        string? appleMusicAumid = FindStorePackageAumid("AppleInc.AppleMusic");
        if (!string.IsNullOrEmpty(appleMusicAumid) && seen.Add(appleMusicAumid))
            targets.Add(new ManagedAppTarget("Apple Music (Store)", appleMusicAumid));

        // Steam & steamwebhelper
        string steamDir = Path.Combine(progFiles86, "Steam");
        AddIfExists("Steam", Path.Combine(steamDir, "steam.exe"));
        AddIfExists("Steam WebHelper", Path.Combine(steamDir, "bin", "cef", "cef.win7x64", "steamwebhelper.exe"));

        // Epic Games Launcher
        AddIfExists("Epic Games Launcher", Path.Combine(progFiles86, "Epic Games", "Launcher", "Portal", "Binaries", "Win64", "EpicGamesLauncher.exe"));
        AddIfExists("Epic Games Launcher", Path.Combine(progFiles, "Epic Games", "Launcher", "Portal", "Binaries", "Win64", "EpicGamesLauncher.exe"));

        // EA Desktop
        AddIfExists("EA App", Path.Combine(progFiles, "Electronic Arts", "EA Desktop", "EA Desktop", "EADesktop.exe"));

        // Wallpaper Engine
        AddIfExists("Wallpaper Engine", Path.Combine(steamDir, "steamapps", "common", "wallpaper_engine", "wallpaper64.exe"));

        return targets;
    }

    private static string? FindStorePackageAumid(string prefix)
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(
                @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages",
                writable: false);
            if (k is null) return null;
            foreach (string pkg in k.GetSubKeyNames())
            {
                if (pkg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    int idx = pkg.IndexOf('_');
                    int lastIdx = pkg.LastIndexOf('_');
                    if (idx > 0 && lastIdx > idx)
                    {
                        string family = pkg[..idx] + pkg[lastIdx..];
                        return $"{family}!App";
                    }
                }
            }
        }
        catch { }
        return null;
    }

    private static List<string> FindStaleEntriesInRegistry()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(UserGpuPrefsSubKey, writable: false);
            if (k is null) return new List<string>();
            return UserGpuPreferencesHelper.FindStaleVersionedEntries(k.GetValueNames());
        }
        catch
        {
            return new List<string>();
        }
    }

    private static (string? PrefsPath, bool NeedsRepair, bool IsSpotifyRunning) CheckSpotifyHardwareAccel()
    {
        string prefsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Spotify", "prefs");

        if (!File.Exists(prefsPath)) return (null, false, false);

        try
        {
            string content = File.ReadAllText(prefsPath);
            bool hasDisabled = content.Contains("ui.hardware_acceleration=false", StringComparison.OrdinalIgnoreCase);
            bool running = Process.GetProcessesByName("Spotify").Length > 0;
            return (prefsPath, hasDisabled, running);
        }
        catch
        {
            return (prefsPath, false, false);
        }
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        if (!hw.IsHybridGpu)
        {
            return new OptimizationModuleStatus(
                Id: Id,
                Title: Title,
                Category: Category,
                ShortSummary: "Tek ekran kartlı sistemlerde uygulama ayrımı gerekmez.",
                EngineeringNote: "Bu modül yalnızca dahili (iGPU) + harici (dGPU) çift grafik mimarisine sahip sistemlerde etkindir.",
                State: ModuleState.NotApplicable,
                StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: false,
                DiffRows: Array.Empty<SettingDiffRow>(),
                AffectedItems: Array.Empty<string>(),
                AutoRecommended: false,
                Tier: Tier,
                IconGlyph: IconGlyph);
        }

        var targets = DiscoverInstalledTargets();
        var staleEntries = FindStaleEntriesInRegistry();
        var (spotifyPrefs, spotifyNeedsRepair, spotifyRunning) = CheckSpotifyHardwareAccel();

        int alreadyOk = 0;
        var rows = new List<SettingDiffRow>();
        var affected = new List<string>();

        foreach (var t in targets)
        {
            string? raw = ModuleHelpers.ReadRegString("HKCU", UserGpuPrefsSubKey, t.RegistryValueName);
            int? pref = UserGpuPreferencesHelper.GetGpuPreference(raw);
            bool ok = pref == 1;
            if (ok) alreadyOk++;

            string curLabel = pref switch
            {
                1 => "iGPU (1)",
                2 => "dGPU (2)",
                0 => "Windows Seçsin (0)",
                _ => "Ayarlı Değil"
            };
            rows.Add(new SettingDiffRow(t.DisplayName, curLabel, "iGPU (1)", $@"HKCU\{UserGpuPrefsSubKey}"));
            affected.Add($"{t.DisplayName}: {BackupManager.SanitizeProfilePath(t.RegistryValueName)}");
        }

        if (staleEntries.Count > 0)
        {
            rows.Add(new SettingDiffRow(
                "Eski Discord/Opera GX Kayıtları",
                $"{staleEntries.Count} ölü kayıt",
                "Self-Healing Temizlik",
                $@"HKCU\{UserGpuPrefsSubKey}"));
        }

        if (spotifyNeedsRepair)
        {
            rows.Add(new SettingDiffRow(
                "Spotify ui.hardware_acceleration",
                "false (WARP CPU yükü)",
                spotifyRunning ? "Spotify kapatılınca true" : "true (iGPU)",
                "%APPDATA%\\Spotify\\prefs"));
        }

        bool optimal = alreadyOk == targets.Count && staleEntries.Count == 0 && !spotifyNeedsRepair;
        var (autoRecommended, desktopWarn) = EvaluateDesktopGuard(hw);

        string? spotifyWarn = spotifyNeedsRepair && spotifyRunning
            ? "Not: Spotify şu an çalışıyor; ui.hardware_acceleration onarımı için Spotify kapalıyken tekrar uygulayabilirsiniz."
            : null;
        string? warn = desktopWarn is not null && spotifyWarn is not null
            ? $"{desktopWarn} {spotifyWarn}"
            : desktopWarn ?? spotifyWarn;

        return new OptimizationModuleStatus(
            Id: Id,
            Title: Title,
            Category: Category,
            ShortSummary: $"Oyun dışı arka plan uygulamalarını dahili grafiğe yönlendirir ({alreadyOk}/{targets.Count}).",
            EngineeringNote: "Çift grafikli dizüstü bilgisayarlarda tarayıcı, sohbet ve başlatıcı uygulamalarını dahili GPU'ya yönlendirerek harici ekran kartının VRAM ve bellek bant genişliğini oyunlara ayırır. Mevcut AutoHDREnable / SwapEffectUpgradeEnable bayraklarını koruyarak yalnızca GpuPreference=1 değerini yazar ve silinmiş eski sürüm kayıtlarını temizler.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
            RequiresAdmin: false,
            DiffRows: rows,
            AffectedItems: affected,
            AutoRecommended: autoRecommended,
            ConflictWarning: warn,
            Tier: Tier,
            IconGlyph: IconGlyph);
    }

    internal static (bool AutoRecommended, string? ConflictWarning) EvaluateDesktopGuard(HardwareSnapshot hw)
    {
        if (!hw.IsLaptop)
        {
            return (false,
                "Uyarı (Masaüstü PC): Masaüstü bilgisayarlarda monitör doğrudan harici ekran kartına (dGPU) bağlıdır; arka plan uygulamalarını işlemci dahili GPU'suna (iGPU) yönlendirmek güç tasarrufu yerine PCIe üzerinden kare kopyalama yükü oluşturabileceği için otomatik öneriden çıkarıldı.");
        }

        if (hw.Displays.Any(d => d.IsPrimary && d.IsOnDiscreteGpu))
        {
            return (false,
                "Uyarı (dGPU Birincil Ekran / MUX): Laptop birincil ekranı doğrudan harici GPU'ya (dGPU) bağlı görünüyor (MUX dGPU modu veya harici monitör); arka plan uygulamalarını iGPU'ya yönlendirmek ek kare kopyalama yükü oluşturabileceği için otomatik öneriden çıkarıldı.");
        }

        return (true, null);
    }

    public OperationResult Apply(
        HardwareSnapshot hw,
        BackupManager backupManager,
        bool isAdmin,
        OptimizationBackup? bundleBackup = null,
        List<string>? proofLines = null)
    {
        if (!hw.IsHybridGpu)
            return new OperationResult(false, ModuleHelpers.T("Bu modül yalnızca çift GPU (hibrit) sistemlerde uygulanabilir.", "This module only applies to hybrid dual-GPU systems."));

        var targets = DiscoverInstalledTargets();
        var staleEntries = FindStaleEntriesInRegistry();
        var (spotifyPrefs, spotifyNeedsRepair, spotifyRunning) = CheckSpotifyHardwareAccel();

        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = false
        };

        int updatedApps = 0;
        int cleanedStale = 0;
        bool fixedSpotify = false;

        try
        {
            foreach (var t in targets)
            {
                string? existingRaw = ModuleHelpers.ReadRegString("HKCU", UserGpuPrefsSubKey, t.RegistryValueName);
                string merged = UserGpuPreferencesHelper.SetGpuPreference(existingRaw, 1);
                if (!string.Equals(existingRaw, merged, StringComparison.Ordinal))
                {
                    var captured = BackupManager.CaptureRegistryValue("HKCU", UserGpuPrefsSubKey, t.RegistryValueName, false, Id);
                    ModuleHelpers.WriteRegString("HKCU", UserGpuPrefsSubKey, t.RegistryValueName, merged);
                    staged.RegistryEntries.Add(captured);
                    updatedApps++;
                }
            }

            // Self-Healing cleanup of non-existent Discord\app-* and Opera GX\* entries
            foreach (string stale in staleEntries)
            {
                var captured = BackupManager.CaptureRegistryValue("HKCU", UserGpuPrefsSubKey, stale, false, Id);
                ModuleHelpers.DeleteRegValue("HKCU", UserGpuPrefsSubKey, stale);
                staged.RegistryEntries.Add(captured);
                cleanedStale++;
            }

            // Spotify hardware acceleration repair ONLY when Spotify is NOT running
            if (spotifyNeedsRepair && !spotifyRunning && !string.IsNullOrWhiteSpace(spotifyPrefs))
            {
                var capturedJson = BackupManager.CaptureJsonFile(spotifyPrefs, Id);
                string content = File.ReadAllText(spotifyPrefs);
                string replaced = content.Replace("ui.hardware_acceleration=false", "ui.hardware_acceleration=true", StringComparison.OrdinalIgnoreCase);
                BackupManager.WriteFileAtomic(spotifyPrefs, replaced);
                staged.JsonFileEntries.Add(capturedJson);
                fixedSpotify = true;
            }

            if (staged.TotalEntryCount == 0)
                return new OperationResult(true, ModuleHelpers.T("Tüm tespit edilen uygulamalar zaten iGPU (GpuPreference=1) durumunda.", "All detected apps are already routed to iGPU (GpuPreference=1)."));

            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add(ModuleHelpers.T(
                $"Hibrit GPU Yönlendirme: {updatedApps} uygulama -> GpuPreference=1"
                + (cleanedStale > 0 ? $", {cleanedStale} eski kayıt temizlendi" : "")
                + (fixedSpotify ? ", Spotify donanım hızlandırma=true" : ""),
                $"Hybrid GPU Routing: {updatedApps} app(s) -> GpuPreference=1"
                + (cleanedStale > 0 ? $", {cleanedStale} stale entry/entries cleaned" : "")
                + (fixedSpotify ? ", Spotify hardware acceleration=true" : "")));

            return new OperationResult(
                true,
                ModuleHelpers.T(
                    $"{updatedApps} uygulama iGPU'ya yönlendirildi"
                    + (cleanedStale > 0 ? $", {cleanedStale} eski sürüm kaydı temizlendi" : "")
                    + (fixedSpotify ? ", Spotify prefs onarıldı." : "."),
                    $"{updatedApps} app(s) routed to iGPU"
                    + (cleanedStale > 0 ? $", {cleanedStale} stale entry/entries cleaned" : "")
                    + (fixedSpotify ? ", Spotify prefs repaired." : ".")),
                BackupFilePath: savedPath);
        }
        catch (Exception ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return new OperationResult(
                false,
                ModuleHelpers.T($"GPU yönlendirme hatası: {ex.Message}", $"GPU routing error: {ex.Message}"),
                BackupFilePath: partialSaved);
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;

        try
        {
            // Token-preserving fallback revert: remove ONLY GpuPreference token, keep sibling flags intact
            foreach (var t in DiscoverInstalledTargets())
            {
                string? existingRaw = ModuleHelpers.ReadRegString("HKCU", UserGpuPrefsSubKey, t.RegistryValueName);
                if (existingRaw is null) continue;
                string? remaining = UserGpuPreferencesHelper.RemoveGpuPreference(existingRaw);
                if (remaining is null)
                    ModuleHelpers.DeleteRegValue("HKCU", UserGpuPrefsSubKey, t.RegistryValueName);
                else
                    ModuleHelpers.WriteRegString("HKCU", UserGpuPrefsSubKey, t.RegistryValueName, remaining);
            }
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    "Uygulama GpuPreference jetonları diğer DirectX bayrakları korunarak kaldırıldı.",
                    "App GpuPreference tokens removed while preserving sibling DirectX flags."));
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}
