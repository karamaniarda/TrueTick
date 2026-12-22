using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace TrueTick.Services;

public enum GameStoreSource
{
    Steam,
    Epic,
    Riot,
    Ea,
    BattleNet,
    Manual
}

public sealed record InstalledGameEntry(
    string Id,
    string Title,
    GameStoreSource Store,
    string InstallDir,
    string? ExecutablePath,
    bool IsVerifiedByCatalog,
    bool NeedsExecutableConfirmation,
    int? CurrentGpuPreference,
    int? CurrentSwapEffectUpgrade = null,
    int? CurrentAutoHdr = null
)
{
    public string StoreLabel => Store switch
    {
        GameStoreSource.Steam => "Steam",
        GameStoreSource.Epic => "Epic",
        GameStoreSource.Riot => "Riot",
        GameStoreSource.Ea => "EA",
        GameStoreSource.BattleNet => "Battle.net",
        _ => Strings.GameStoreManualLabel
    };

    public string ExecutableFileName =>
        string.IsNullOrWhiteSpace(ExecutablePath) ? Strings.GameExeMissingLabel : Path.GetFileName(ExecutablePath);

    public bool HasHighPerformanceGpu => CurrentGpuPreference == 2;
    public bool HasWindowedFlipOptimization => CurrentSwapEffectUpgrade == 1;
    public bool HasAutoHdrOverride => CurrentAutoHdr.HasValue;
}

public sealed class GameLibraryUserConfig
{
    public List<ManualGameRecord> ManualGames { get; set; } = new();
    public Dictionary<string, string> ConfirmedExeOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class ManualGameRecord
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ExecutablePath { get; set; } = string.Empty;
}

/// <summary>
/// Steam, Epic, Riot, EA ve Battle.net yerel manifest/kayıt tarayıcısı + elle .exe ekleme +
/// hibrit sistemler için yedekli ve jeton-korumalı UserGpuPreferences yönetimi.
/// Ağ çağrısı yapmaz.
/// </summary>
public static class GameLibraryScanner
{
    public const string GameGpuBackupModuleId = "game_gpu_preference";
    private const string UserGpuPrefsSubKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

    private static readonly HashSet<string> SteamNonGameAppIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "228980", // Steamworks Common Redistributables
        "250820", // SteamVR
        "431960", // Wallpaper Engine
        "1070560", // Steam Linux Runtime
        "1391110", // Steam Linux Runtime - Soldier
        "1628350", // Steam Linux Runtime - Sniper
        "1493710"  // Proton Experimental
    };

    private static readonly Regex SteamQuotedPairRegex = new(
        @"""([^""]+)""\s+""([^""]*)""",
        RegexOptions.Compiled);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string DefaultConfigPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        BackupManager.AppDataFolderName,
        "games_config.json");

    // ---- Pure testable manifest parsers ----

    public static IReadOnlyList<string> ParseSteamLibraryPaths(string vdfContent, string? primarySteamPath = null)
    {
        var paths = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAdd(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            string cleaned = raw.Replace(@"\\", @"\").Trim();
            if (seen.Add(cleaned))
                paths.Add(cleaned);
        }

        TryAdd(primarySteamPath);

        if (!string.IsNullOrWhiteSpace(vdfContent))
        {
            foreach (Match m in SteamQuotedPairRegex.Matches(vdfContent))
            {
                string key = m.Groups[1].Value;
                string val = m.Groups[2].Value;
                if (string.Equals(key, "path", StringComparison.OrdinalIgnoreCase))
                    TryAdd(val);
            }
        }

        return paths;
    }

    public static (string AppId, string Name, string InstallDir)? ParseSteamAppManifest(string acfContent)
    {
        if (string.IsNullOrWhiteSpace(acfContent))
            return null;

        string? appId = null;
        string? name = null;
        string? installDir = null;

        foreach (Match m in SteamQuotedPairRegex.Matches(acfContent))
        {
            string key = m.Groups[1].Value;
            string val = m.Groups[2].Value.Replace(@"\\", @"\").Trim();

            if (string.Equals(key, "appid", StringComparison.OrdinalIgnoreCase))
                appId = val;
            else if (string.Equals(key, "name", StringComparison.OrdinalIgnoreCase))
                name = val;
            else if (string.Equals(key, "installdir", StringComparison.OrdinalIgnoreCase))
                installDir = val;
        }

        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(installDir))
            return null;

        if (SteamNonGameAppIds.Contains(appId) || KnownGameCatalog.IsNonGameUtility(name, appId))
            return null;

        return (appId, name, installDir);
    }

    public static (string AppName, string DisplayName, string InstallLocation, string? LaunchExecutable)? ParseEpicManifestJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            string? displayName = TryGetJsonString(root, "DisplayName");
            string? installLoc = TryGetJsonString(root, "InstallLocation");
            string? appName = TryGetJsonString(root, "AppName") ?? displayName;
            string? launchExe = TryGetJsonString(root, "LaunchExecutable");

            if (string.IsNullOrWhiteSpace(displayName) || string.IsNullOrWhiteSpace(installLoc))
                return null;

            // Unreal Engine / eklenti / SDK paketlerini oyun listesinden hariç tut
            if (root.TryGetProperty("AppCategories", out var cats) && cats.ValueKind == JsonValueKind.Array)
            {
                bool hasGames = false;
                bool hasNonGameOnly = false;
                foreach (var c in cats.EnumerateArray())
                {
                    string cat = c.GetString() ?? string.Empty;
                    if (cat.Contains("games", StringComparison.OrdinalIgnoreCase))
                        hasGames = true;
                    else if (cat.Contains("engines", StringComparison.OrdinalIgnoreCase)
                        || cat.Contains("plugins", StringComparison.OrdinalIgnoreCase))
                        hasNonGameOnly = true;
                }
                if (!hasGames && hasNonGameOnly)
                    return null;
            }

            return (appName ?? displayName, displayName, installLoc.Replace('/', '\\'), launchExe);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Debug("GameLibraryScanner.ParseEpic", ex);
            return null;
        }
    }

    public static IReadOnlyList<(string ProductKey, string DisplayName, string InstallDir)> ParseRiotProductYaml(string yamlContent, string? fileNameHint = null)
    {
        var results = new List<(string, string, string)>();
        if (string.IsNullOrWhiteSpace(yamlContent))
            return results;

        var m = Regex.Match(yamlContent, @"product_install_full_path\s*:\s*""?([^""\r\n]+)""?", RegexOptions.IgnoreCase);
        if (!m.Success)
            return results;

        string dir = m.Groups[1].Value.Trim().Replace('/', '\\');
        if (string.IsNullOrWhiteSpace(dir))
            return results;

        string hint = (fileNameHint ?? dir).ToLowerInvariant();
        if (hint.Contains("valorant", StringComparison.Ordinal))
            results.Add(("riot_valorant", "VALORANT", dir));
        else if (hint.Contains("league_of_legends", StringComparison.Ordinal) || hint.Contains("league of legends", StringComparison.Ordinal))
            results.Add(("riot_lol", "League of Legends", dir));

        return results;
    }

    // ---- User config persistence (manual games + exe confirmations) ----

    public static GameLibraryUserConfig LoadUserConfig(string? configPathOverride = null)
    {
        string path = string.IsNullOrWhiteSpace(configPathOverride) ? DefaultConfigPath : configPathOverride;
        if (!File.Exists(path))
            return new GameLibraryUserConfig();

        try
        {
            string raw = File.ReadAllText(path);
            var cfg = JsonSerializer.Deserialize<GameLibraryUserConfig>(raw, JsonOptions);
            if (cfg is null) return new GameLibraryUserConfig();
            cfg.ManualGames ??= new List<ManualGameRecord>();
            cfg.ConfirmedExeOverrides = new Dictionary<string, string>(
                cfg.ConfirmedExeOverrides ?? new Dictionary<string, string>(),
                StringComparer.OrdinalIgnoreCase);
            return cfg;
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("GameLibraryScanner.LoadUserConfig", ex, path);
            return new GameLibraryUserConfig();
        }
    }

    public static void SaveUserConfig(GameLibraryUserConfig config, string? configPathOverride = null)
    {
        string path = string.IsNullOrWhiteSpace(configPathOverride) ? DefaultConfigPath : configPathOverride;
        string json = JsonSerializer.Serialize(config, JsonOptions);
        BackupManager.WriteFileAtomic(path, json);
    }

    public static bool CanModifyUserGameConfig(bool isCrossAccountElevation, out string? blockReason)
    {
        if (isCrossAccountElevation)
        {
            blockReason = Strings.CrossAccountGameConfigBlocked;
            return false;
        }
        blockReason = null;
        return true;
    }

    public static InstalledGameEntry? AddManualGameFromFolder(
        string folderPath,
        string? customTitle = null,
        string? configPathOverride = null,
        bool isCrossAccountElevation = false)
    {
        if (isCrossAccountElevation)
            throw new InvalidOperationException(Strings.CrossAccountGameConfigBlocked);

        if (string.IsNullOrWhiteSpace(folderPath))
            return null;

        string trimmedFolder = Path.GetFullPath(folderPath.Trim().TrimEnd('\\', '/'));
        if (!Directory.Exists(trimmedFolder))
            return null;

        string folderName = Path.GetFileName(trimmedFolder);
        string titleHint = !string.IsNullOrWhiteSpace(customTitle)
            ? customTitle.Trim()
            : (!string.IsNullOrWhiteSpace(folderName) ? folderName : trimmedFolder);

        var match = KnownGameCatalog.ResolveExecutable(titleHint, trimmedFolder);
        if (string.IsNullOrWhiteSpace(match.ExecutablePath))
            return null;

        string finalTitle = !string.IsNullOrWhiteSpace(customTitle)
            ? customTitle.Trim()
            : (match.KnownGame?.DisplayName ?? titleHint);

        return AddManualGame(match.ExecutablePath, finalTitle, configPathOverride, isCrossAccountElevation);
    }

    public static InstalledGameEntry AddManualGame(
        string exePath,
        string? customTitle = null,
        string? configPathOverride = null,
        bool isCrossAccountElevation = false)
    {
        if (isCrossAccountElevation)
            throw new InvalidOperationException(Strings.CrossAccountGameConfigBlocked);

        if (string.IsNullOrWhiteSpace(exePath))
            throw new ArgumentException("Valid .exe path is required.", nameof(exePath));

        string fullPath = Path.GetFullPath(exePath.Trim());
        string title = !string.IsNullOrWhiteSpace(customTitle)
            ? customTitle.Trim()
            : Path.GetFileNameWithoutExtension(fullPath);

        var cfg = LoadUserConfig(configPathOverride);
        string id = $"manual:{KnownGameCatalog.NormalizeKey(fullPath)}";

        cfg.ManualGames.RemoveAll(g => string.Equals(g.ExecutablePath, fullPath, StringComparison.OrdinalIgnoreCase));
        cfg.ManualGames.Add(new ManualGameRecord
        {
            Id = id,
            Title = title,
            ExecutablePath = fullPath
        });
        SaveUserConfig(cfg, configPathOverride);

        var (pref, swapFlip, autoHdr) = ReadGameDirectXPreferences(fullPath);
        return new InstalledGameEntry(
            Id: id,
            Title: title,
            Store: GameStoreSource.Manual,
            InstallDir: Path.GetDirectoryName(fullPath) ?? string.Empty,
            ExecutablePath: fullPath,
            IsVerifiedByCatalog: false,
            NeedsExecutableConfirmation: false,
            CurrentGpuPreference: pref,
            CurrentSwapEffectUpgrade: swapFlip,
            CurrentAutoHdr: autoHdr);
    }

    public static bool RemoveManualGame(string gameId, string? configPathOverride = null, bool isCrossAccountElevation = false)
    {
        if (isCrossAccountElevation)
            return false;

        var cfg = LoadUserConfig(configPathOverride);
        int removed = cfg.ManualGames.RemoveAll(g => string.Equals(g.Id, gameId, StringComparison.OrdinalIgnoreCase));
        if (removed > 0)
            SaveUserConfig(cfg, configPathOverride);
        return removed > 0;
    }

    public static void ConfirmGameExecutable(string gameId, string confirmedExePath, string? configPathOverride = null, bool isCrossAccountElevation = false)
    {
        if (isCrossAccountElevation)
            throw new InvalidOperationException(Strings.CrossAccountGameConfigBlocked);

        if (string.IsNullOrWhiteSpace(gameId) || string.IsNullOrWhiteSpace(confirmedExePath))
            return;

        var cfg = LoadUserConfig(configPathOverride);
        cfg.ConfirmedExeOverrides[gameId] = Path.GetFullPath(confirmedExePath.Trim());
        SaveUserConfig(cfg, configPathOverride);
    }

    // ---- Full local 5-store scan ----

    public static IReadOnlyList<InstalledGameEntry> ScanInstalledGames(string? configPathOverride = null)
    {
        var userCfg = LoadUserConfig(configPathOverride);
        var entries = new List<InstalledGameEntry>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenExes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAddGame(
            string id,
            string title,
            GameStoreSource store,
            string installDir,
            string? steamAppId = null,
            string? manifestLaunchExe = null)
        {
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(installDir))
                return;
            if (KnownGameCatalog.IsNonGameUtility(title, steamAppId))
                return;
            if (!Directory.Exists(installDir))
                return;
            if (!seenIds.Add(id))
                return;

            string? resolvedExe;
            bool isVerifiedByCatalog;
            bool needsConfirmation;

            if (userCfg.ConfirmedExeOverrides.TryGetValue(id, out string? confirmedPath)
                && !string.IsNullOrWhiteSpace(confirmedPath)
                && File.Exists(confirmedPath))
            {
                resolvedExe = Path.GetFullPath(confirmedPath);
                isVerifiedByCatalog = false;
                needsConfirmation = false;
            }
            else
            {
                var match = KnownGameCatalog.ResolveExecutable(
                    title,
                    installDir,
                    steamAppId: steamAppId,
                    manifestLaunchExe: manifestLaunchExe);
                resolvedExe = match.ExecutablePath;
                isVerifiedByCatalog = match.IsVerifiedByCatalog;
                needsConfirmation = match.NeedsUserConfirmation;
            }

            if (!string.IsNullOrWhiteSpace(resolvedExe) && !seenExes.Add(resolvedExe))
                return;

            var (pref, swapFlip, autoHdr) = !string.IsNullOrWhiteSpace(resolvedExe)
                ? ReadGameDirectXPreferences(resolvedExe)
                : (null, null, null);

            entries.Add(new InstalledGameEntry(
                Id: id,
                Title: title.Trim(),
                Store: store,
                InstallDir: installDir,
                ExecutablePath: resolvedExe,
                IsVerifiedByCatalog: isVerifiedByCatalog,
                NeedsExecutableConfirmation: needsConfirmation,
                CurrentGpuPreference: pref,
                CurrentSwapEffectUpgrade: swapFlip,
                CurrentAutoHdr: autoHdr));
        }

        ScanSteam(TryAddGame);
        ScanEpic(TryAddGame);
        ScanRiot(TryAddGame);
        ScanEa(TryAddGame);
        ScanBattleNet(TryAddGame);

        // Elle eklenen oyunlar
        foreach (var manual in userCfg.ManualGames)
        {
            if (string.IsNullOrWhiteSpace(manual.ExecutablePath) || !File.Exists(manual.ExecutablePath))
                continue;

            string fullExe = Path.GetFullPath(manual.ExecutablePath);
            if (!seenExes.Add(fullExe))
                continue;

            string id = string.IsNullOrWhiteSpace(manual.Id)
                ? $"manual:{KnownGameCatalog.NormalizeKey(fullExe)}"
                : manual.Id;

            var (mPref, mSwap, mHdr) = ReadGameDirectXPreferences(fullExe);
            entries.Add(new InstalledGameEntry(
                Id: id,
                Title: string.IsNullOrWhiteSpace(manual.Title) ? Path.GetFileNameWithoutExtension(fullExe) : manual.Title,
                Store: GameStoreSource.Manual,
                InstallDir: Path.GetDirectoryName(fullExe) ?? string.Empty,
                ExecutablePath: fullExe,
                IsVerifiedByCatalog: false,
                NeedsExecutableConfirmation: false,
                CurrentGpuPreference: mPref,
                CurrentSwapEffectUpgrade: mSwap,
                CurrentAutoHdr: mHdr));
        }

        return entries
            .OrderByDescending(g => g.IsVerifiedByCatalog)
            .ThenBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    // ---- Hybrid GPU Preference (Token-Preserving + Atomic Backup + Cross-Account Lock) ----

    public static int? ReadGameGpuPreference(string exePath)
        => ReadGameDirectXPreferences(exePath).GpuPreference;

    public static (int? GpuPreference, int? SwapEffectUpgradeEnable, int? AutoHdrEnable) ReadGameDirectXPreferences(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath))
            return (null, null, null);

        try
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
            using var key = root.OpenSubKey(UserGpuPrefsSubKey, writable: false);
            string? raw = key?.GetValue(exePath, null, RegistryValueOptions.DoNotExpandEnvironmentNames)?.ToString();
            return (
                UserGpuPreferencesHelper.GetGpuPreference(raw),
                UserGpuPreferencesHelper.GetSwapEffectUpgrade(raw),
                UserGpuPreferencesHelper.GetAutoHdr(raw));
        }
        catch (Exception ex)
        {
            DiagnosticLog.Debug("GameLibraryScanner.ReadDirectXPrefs", ex, exePath);
            return (null, null, null);
        }
    }

    /// <summary>
    /// Token-preserving atomic setter/remover for any DirectX UserGpuPreferences flag
    /// (GpuPreference, SwapEffectUpgradeEnable, AutoHDREnable).
    /// </summary>
    public static OperationResult SetGameDirectXFlag(
        string gameTitle,
        string exePath,
        string tokenKey,
        int? value,
        BackupManager backupManager,
        bool isCrossAccountElevation,
        Func<string, string?>? readRawOverride = null,
        Action<string, string?>? writeOrDeleteOverride = null)
    {
        if (isCrossAccountElevation)
            return new OperationResult(false, Strings.CrossAccountHkcuBlockedMessage(gameTitle), RequiresElevation: false);

        if (string.IsNullOrWhiteSpace(exePath))
            return new OperationResult(false, Strings.GameExeRequiredForGpu);

        if (string.IsNullOrWhiteSpace(tokenKey))
            return new OperationResult(false, "DirectX token key is required.");

        try
        {
            string normalizedExe = Path.GetFullPath(exePath.Trim());
            string? existingRaw = readRawOverride is not null
                ? readRawOverride(normalizedExe)
                : ReadRawGpuPref(normalizedExe);

            int? currentVal = UserGpuPreferencesHelper.GetTokenInt(existingRaw, tokenKey);
            if (currentVal == value)
            {
                return new OperationResult(
                    true,
                    LocalizationService.IsEnglish
                        ? $"{gameTitle}: {tokenKey} is already up to date."
                        : $"{gameTitle}: {tokenKey} ayarı zaten hedefte.");
            }

            var backupEntry = readRawOverride is not null
                ? new RegistryBackupEntry
                {
                    Hive = "HKCU",
                    SubKey = UserGpuPrefsSubKey,
                    ValueName = normalizedExe,
                    Existed = existingRaw is not null,
                    Kind = "String",
                    StringValue = existingRaw,
                    SourceModuleId = GameGpuBackupModuleId
                }
                : BackupManager.CaptureRegistryValue("HKCU", UserGpuPrefsSubKey, normalizedExe, false, GameGpuBackupModuleId);

            string? updated = value.HasValue
                ? UserGpuPreferencesHelper.SetTokenInt(existingRaw, tokenKey, value.Value)
                : UserGpuPreferencesHelper.RemoveToken(existingRaw, tokenKey);

            if (writeOrDeleteOverride is not null)
            {
                writeOrDeleteOverride(normalizedExe, updated);
            }
            else if (updated is null)
            {
                DeleteRawGpuPref(normalizedExe);
            }
            else
            {
                WriteRawGpuPref(normalizedExe, updated);
            }

            var backup = new OptimizationBackup
            {
                ModuleId = GameGpuBackupModuleId,
                ModuleTitle = $"{Strings.GameGpuBackupTitle}: {gameTitle}",
                CreatedAt = DateTime.Now,
                RequiresAdmin = false,
                RegistryEntries = new List<RegistryBackupEntry> { backupEntry }
            };
            string savedPath = backupManager.SaveBackup(backup);

            string valLabel = value.HasValue ? value.Value.ToString() : (LocalizationService.IsEnglish ? "Default" : "Varsayılan");
            return new OperationResult(
                Success: true,
                Message: LocalizationService.IsEnglish
                    ? $"{gameTitle}: {tokenKey} set to {valLabel}."
                    : $"{gameTitle}: {tokenKey} -> {valLabel} uygulandı.",
                BackupFilePath: savedPath,
                ProofSummaryLines: new[] { $"{gameTitle} ({Path.GetFileName(normalizedExe)}): {tokenKey}={valLabel}" });
        }
        catch (Exception ex)
        {
            DiagnosticLog.Error("GameLibraryScanner.SetDirectXFlag", ex, exePath);
            return new OperationResult(false, Strings.UnexpectedErrorToastFormat(ex.Message));
        }
    }

    public static OperationResult ApplyHighPerformanceGpu(
        string gameTitle,
        string exePath,
        BackupManager backupManager,
        bool isHybridGpu,
        bool isCrossAccountElevation,
        Func<string, string?>? readRawOverride = null,
        Action<string, string>? writeRawOverride = null)
    {
        if (!isHybridGpu)
            return new OperationResult(false, Strings.GameGpuHybridOnlyNote);

        if (isCrossAccountElevation)
            return new OperationResult(false, Strings.CrossAccountHkcuBlockedMessage(gameTitle), RequiresElevation: false);

        if (string.IsNullOrWhiteSpace(exePath))
            return new OperationResult(false, Strings.GameExeRequiredForGpu);

        try
        {
            string normalizedExe = Path.GetFullPath(exePath.Trim());
            string? existingRaw = readRawOverride is not null
                ? readRawOverride(normalizedExe)
                : ReadRawGpuPref(normalizedExe);

            if (UserGpuPreferencesHelper.GetGpuPreference(existingRaw) == 2)
                return new OperationResult(true, Strings.GameGpuAlreadyHighPerfFormat(gameTitle));

            var backupEntry = readRawOverride is not null
                ? new RegistryBackupEntry
                {
                    Hive = "HKCU",
                    SubKey = UserGpuPrefsSubKey,
                    ValueName = normalizedExe,
                    Existed = existingRaw is not null,
                    Kind = "String",
                    StringValue = existingRaw,
                    SourceModuleId = GameGpuBackupModuleId
                }
                : BackupManager.CaptureRegistryValue("HKCU", UserGpuPrefsSubKey, normalizedExe, false, GameGpuBackupModuleId);

            string merged = UserGpuPreferencesHelper.SetGpuPreference(existingRaw, 2);
            if (writeRawOverride is not null)
                writeRawOverride(normalizedExe, merged);
            else
                WriteRawGpuPref(normalizedExe, merged);

            var backup = new OptimizationBackup
            {
                ModuleId = GameGpuBackupModuleId,
                ModuleTitle = $"{Strings.GameGpuBackupTitle}: {gameTitle}",
                CreatedAt = DateTime.Now,
                RequiresAdmin = false,
                RegistryEntries = new List<RegistryBackupEntry> { backupEntry }
            };
            string savedPath = backupManager.SaveBackup(backup);

            return new OperationResult(
                Success: true,
                Message: Strings.GameGpuAppliedFormat(gameTitle),
                BackupFilePath: savedPath,
                ProofSummaryLines: new[] { Strings.GameGpuProofFormat(gameTitle, Path.GetFileName(normalizedExe)) });
        }
        catch (Exception ex)
        {
            DiagnosticLog.Error("GameLibraryScanner.ApplyHighPerfGpu", ex, exePath);
            return new OperationResult(false, Strings.UnexpectedErrorToastFormat(ex.Message));
        }
    }

    public static OperationResult RevertGameGpuPreference(
        string gameTitle,
        string exePath,
        bool isCrossAccountElevation,
        Func<string, string?>? readRawOverride = null,
        Action<string, string?>? writeOrDeleteOverride = null)
    {
        if (isCrossAccountElevation)
            return new OperationResult(false, Strings.CrossAccountHkcuBlockedMessage(gameTitle), RequiresElevation: false);

        if (string.IsNullOrWhiteSpace(exePath))
            return new OperationResult(false, Strings.GameExeRequiredForGpu);

        try
        {
            string normalizedExe = Path.GetFullPath(exePath.Trim());
            string? existingRaw = readRawOverride is not null
                ? readRawOverride(normalizedExe)
                : ReadRawGpuPref(normalizedExe);

            string? remaining = UserGpuPreferencesHelper.RemoveGpuPreference(existingRaw);
            if (writeOrDeleteOverride is not null)
            {
                writeOrDeleteOverride(normalizedExe, remaining);
            }
            else if (remaining is null)
            {
                DeleteRawGpuPref(normalizedExe);
            }
            else
            {
                WriteRawGpuPref(normalizedExe, remaining);
            }

            return new OperationResult(true, Strings.GameGpuRevertedFormat(gameTitle));
        }
        catch (Exception ex)
        {
            DiagnosticLog.Error("GameLibraryScanner.RevertGameGpu", ex, exePath);
            return new OperationResult(false, Strings.UnexpectedErrorToastFormat(ex.Message));
        }
    }

    // ---- Store-specific local readers (zero network) ----

    private static void ScanSteam(Action<string, string, GameStoreSource, string, string?, string?> add)
    {
        try
        {
            string? steamPath = ReadRegString(RegistryHive.CurrentUser, @"Software\Valve\Steam", "SteamPath")
                ?? ReadRegString(RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath")
                ?? ReadRegString(RegistryHive.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath");

            if (string.IsNullOrWhiteSpace(steamPath) || !Directory.Exists(steamPath))
                return;

            string vdfPath = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
            string vdfContent = File.Exists(vdfPath) ? File.ReadAllText(vdfPath) : string.Empty;
            var libs = ParseSteamLibraryPaths(vdfContent, steamPath);

            foreach (string lib in libs)
            {
                string steamAppsDir = Path.Combine(lib, "steamapps");
                if (!Directory.Exists(steamAppsDir))
                    continue;

                foreach (string acfFile in Directory.EnumerateFiles(steamAppsDir, "appmanifest_*.acf"))
                {
                    try
                    {
                        var parsed = ParseSteamAppManifest(File.ReadAllText(acfFile));
                        if (parsed is null) continue;
                        string gameDir = Path.Combine(steamAppsDir, "common", parsed.Value.InstallDir);
                        add($"steam:{parsed.Value.AppId}", parsed.Value.Name, GameStoreSource.Steam, gameDir, parsed.Value.AppId, null);
                    }
                    catch (Exception ex)
                    {
                        DiagnosticLog.Debug("GameLibraryScanner.SteamAcf", ex, acfFile);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("GameLibraryScanner.ScanSteam", ex);
        }
    }

    private static void ScanEpic(Action<string, string, GameStoreSource, string, string?, string?> add)
    {
        try
        {
            string manifestDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Epic", "EpicGamesLauncher", "Data", "Manifests");
            if (!Directory.Exists(manifestDir))
                return;

            foreach (string itemFile in Directory.EnumerateFiles(manifestDir, "*.item"))
            {
                try
                {
                    var parsed = ParseEpicManifestJson(File.ReadAllText(itemFile));
                    if (parsed is null) continue;
                    add($"epic:{parsed.Value.AppName}", parsed.Value.DisplayName, GameStoreSource.Epic,
                        parsed.Value.InstallLocation, null, parsed.Value.LaunchExecutable);
                }
                catch (Exception ex)
                {
                    DiagnosticLog.Debug("GameLibraryScanner.EpicItem", ex, itemFile);
                }
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("GameLibraryScanner.ScanEpic", ex);
        }
    }

    private static void ScanRiot(Action<string, string, GameStoreSource, string, string?, string?> add)
    {
        try
        {
            string metaDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Riot Games", "Metadata");

            if (Directory.Exists(metaDir))
            {
                foreach (string yamlFile in Directory.EnumerateFiles(metaDir, "*.product_settings.yaml", SearchOption.AllDirectories))
                {
                    try
                    {
                        foreach (var (key, name, dir) in ParseRiotProductYaml(File.ReadAllText(yamlFile), yamlFile))
                        {
                            string canonical = KnownGameCatalog.FindDefinition(name)?.CanonicalId ?? key;
                            add($"riot:{canonical}", name, GameStoreSource.Riot, dir, null, null);
                        }
                    }
                    catch (Exception ex)
                    {
                        DiagnosticLog.Debug("GameLibraryScanner.RiotYaml", ex, yamlFile);
                    }
                }
            }

            // HKCU Uninstall fallback for Riot titles (skip Riot Client / Vanguard helpers; canonicalize known IDs)
            using var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
            using var uninst = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall", writable: false);
            if (uninst is not null)
            {
                foreach (string subName in uninst.GetSubKeyNames())
                {
                    if (!subName.StartsWith("Riot Game", StringComparison.OrdinalIgnoreCase))
                        continue;

                    using var sk = uninst.OpenSubKey(subName, writable: false);
                    string? disp = sk?.GetValue("DisplayName")?.ToString();
                    string? loc = sk?.GetValue("InstallLocation")?.ToString();
                    if (string.IsNullOrWhiteSpace(disp) || string.IsNullOrWhiteSpace(loc))
                        continue;
                    if (disp.Contains("Riot Client", StringComparison.OrdinalIgnoreCase)
                        || disp.Contains("Vanguard", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var known = KnownGameCatalog.FindDefinition(disp);
                    string canonical = known?.CanonicalId ?? KnownGameCatalog.NormalizeKey(disp);
                    add($"riot:{canonical}", known?.DisplayName ?? disp, GameStoreSource.Riot, loc, null, null);
                }
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("GameLibraryScanner.ScanRiot", ex);
        }
    }

    private static void ScanEa(Action<string, string, GameStoreSource, string, string?, string?> add)
    {
        try
        {
            foreach (string keyPath in new[] { @"SOFTWARE\WOW6432Node\EA Games", @"SOFTWARE\EA Games" })
            {
                using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                using var eaKey = root.OpenSubKey(keyPath, writable: false);
                if (eaKey is null) continue;

                foreach (string subName in eaKey.GetSubKeyNames())
                {
                    using var gameKey = eaKey.OpenSubKey(subName, writable: false);
                    string? dir = gameKey?.GetValue("Install Dir")?.ToString()
                        ?? gameKey?.GetValue("InstallDir")?.ToString();
                    string disp = gameKey?.GetValue("DisplayName")?.ToString() ?? subName;
                    if (string.IsNullOrWhiteSpace(dir)) continue;

                    add($"ea:{KnownGameCatalog.NormalizeKey(disp)}", disp, GameStoreSource.Ea, dir, null, null);
                }
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("GameLibraryScanner.ScanEa", ex);
        }
    }

    private static void ScanBattleNet(Action<string, string, GameStoreSource, string, string?, string?> add)
    {
        try
        {
            foreach (string uninstPath in new[]
            {
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"
            })
            {
                using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                using var uninst = root.OpenSubKey(uninstPath, writable: false);
                if (uninst is null) continue;

                foreach (string subName in uninst.GetSubKeyNames())
                {
                    using var sk = uninst.OpenSubKey(subName, writable: false);
                    string? pub = sk?.GetValue("Publisher")?.ToString();
                    if (string.IsNullOrWhiteSpace(pub)
                        || !pub.Contains("Blizzard", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string? disp = sk?.GetValue("DisplayName")?.ToString();
                    string? loc = sk?.GetValue("InstallLocation")?.ToString();
                    if (string.IsNullOrWhiteSpace(disp) || string.IsNullOrWhiteSpace(loc))
                        continue;
                    if (string.Equals(disp.Trim(), "Battle.net", StringComparison.OrdinalIgnoreCase))
                        continue;

                    add($"bnet:{KnownGameCatalog.NormalizeKey(disp)}", disp, GameStoreSource.BattleNet, loc, null, null);
                }
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("GameLibraryScanner.ScanBattleNet", ex);
        }
    }

    private static string? ReadRawGpuPref(string exePath)
    {
        using var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
        using var key = root.OpenSubKey(UserGpuPrefsSubKey, writable: false);
        return key?.GetValue(exePath, null, RegistryValueOptions.DoNotExpandEnvironmentNames)?.ToString();
    }

    private static void WriteRawGpuPref(string exePath, string value)
    {
        using var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
        using var key = root.CreateSubKey(UserGpuPrefsSubKey, writable: true)
            ?? throw new UnauthorizedAccessException($@"HKCU\{UserGpuPrefsSubKey} açılamadı.");
        key.SetValue(exePath, value, RegistryValueKind.String);
    }

    private static void DeleteRawGpuPref(string exePath)
    {
        using var root = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
        using var key = root.OpenSubKey(UserGpuPrefsSubKey, writable: true);
        key?.DeleteValue(exePath, throwOnMissingValue: false);
    }

    private static string? ReadRegString(RegistryHive hive, string subKey, string valueName)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var k = root.OpenSubKey(subKey, writable: false);
            return k?.GetValue(valueName)?.ToString();
        }
        catch
        {
            return null;
        }
    }

    private static string? TryGetJsonString(JsonElement obj, string propName)
    {
        if (obj.TryGetProperty(propName, out var el) && el.ValueKind == JsonValueKind.String)
            return el.GetString();
        return null;
    }
}
