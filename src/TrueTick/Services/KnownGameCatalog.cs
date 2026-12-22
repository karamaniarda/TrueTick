using System.IO;
using System.Text;

namespace TrueTick.Services;

public sealed record KnownGameDefinition(
    string CanonicalId,
    string DisplayName,
    IReadOnlyList<string> MatchNames,
    IReadOnlyList<string> SteamAppIds,
    IReadOnlyList<string> RelativeExeCandidates,
    IReadOnlyList<string> ExeFileNames
);

public sealed record GameExecutableMatch(
    KnownGameDefinition? KnownGame,
    string? ExecutablePath,
    bool IsVerifiedByCatalog,
    bool NeedsUserConfirmation
);

/// <summary>
/// ~25+ rekabetçi PC oyunu için küratörlü bilinen-exe tablosu ve
/// tabloda olmayan oyunlar için deterministik sezgisel ana dosya (.exe) seçicisi.
/// Ağ erişimi yapmaz; tamamen yerel ve birim testleriyle doğrulanabilir.
/// </summary>
public static class KnownGameCatalog
{
    public static readonly IReadOnlyList<KnownGameDefinition> CompetitiveGames = new KnownGameDefinition[]
    {
        new("cs2", "Counter-Strike 2",
            new[] { "Counter-Strike 2", "Counter-Strike: Global Offensive", "cs2" },
            new[] { "730" },
            new[] { @"game\bin\win64\cs2.exe" },
            new[] { "cs2.exe" }),

        new("valorant", "VALORANT",
            new[] { "VALORANT", "Riot Game valorant.live" },
            Array.Empty<string>(),
            new[] { @"ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe", @"live\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe" },
            new[] { "VALORANT-Win64-Shipping.exe" }),

        new("lol", "League of Legends",
            new[] { "League of Legends", "Riot Game league_of_legends.live" },
            Array.Empty<string>(),
            new[] { @"Game\League of Legends.exe", @"live\Game\League of Legends.exe" },
            new[] { "League of Legends.exe" }),

        new("dota2", "Dota 2",
            new[] { "Dota 2", "dota 2 beta" },
            new[] { "570" },
            new[] { @"game\bin\win64\dota2.exe" },
            new[] { "dota2.exe" }),

        new("fortnite", "Fortnite",
            new[] { "Fortnite" },
            Array.Empty<string>(),
            new[] { @"FortniteGame\Binaries\Win64\FortniteClient-Win64-Shipping.exe" },
            new[] { "FortniteClient-Win64-Shipping.exe" }),

        new("apex_legends", "Apex Legends",
            new[] { "Apex Legends", "Apex" },
            new[] { "1172470" },
            new[] { "r5apex_dx12.exe", "r5apex.exe" },
            new[] { "r5apex_dx12.exe", "r5apex.exe" }),

        new("pubg", "PUBG: BATTLEGROUNDS",
            new[] { "PUBG: BATTLEGROUNDS", "PLAYERUNKNOWN'S BATTLEGROUNDS", "PUBG" },
            new[] { "578080" },
            new[] { @"TslGame\Binaries\Win64\TslGame.exe" },
            new[] { "TslGame.exe" }),

        new("r6_siege", "Tom Clancy's Rainbow Six Siege",
            new[] { "Tom Clancy's Rainbow Six Siege", "Rainbow Six Siege", "Rainbow Six Siege X" },
            new[] { "359550" },
            new[] { "RainbowSix_DX12.exe", "RainbowSix.exe", "RainbowSix_Vulkan.exe" },
            new[] { "RainbowSix_DX12.exe", "RainbowSix.exe", "RainbowSix_Vulkan.exe" }),

        new("overwatch2", "Overwatch 2",
            new[] { "Overwatch 2", "Overwatch" },
            new[] { "2357570" },
            new[] { @"_retail_\Overwatch.exe", "Overwatch.exe" },
            new[] { "Overwatch.exe" }),

        new("rocket_league", "Rocket League",
            new[] { "Rocket League" },
            new[] { "252950" },
            new[] { @"Binaries\Win64\RocketLeague.exe" },
            new[] { "RocketLeague.exe" }),

        new("call_of_duty", "Call of Duty",
            new[] { "Call of Duty", "Call of Duty HQ", "Call of Duty: Warzone" },
            new[] { "1938090" },
            new[] { @"_retail_\cod.exe", "cod.exe" },
            new[] { "cod.exe" }),

        new("rust", "Rust",
            new[] { "Rust" },
            new[] { "252490" },
            new[] { "RustClient.exe" },
            new[] { "RustClient.exe" }),

        new("tarkov", "Escape from Tarkov",
            new[] { "Escape from Tarkov", "EscapeFromTarkov" },
            Array.Empty<string>(),
            new[] { "EscapeFromTarkov.exe" },
            new[] { "EscapeFromTarkov.exe" }),

        new("the_finals", "THE FINALS",
            new[] { "THE FINALS" },
            new[] { "2073850" },
            new[] { @"Discovery\Binaries\Win64\Discovery.exe", "Discovery.exe" },
            new[] { "Discovery.exe" }),

        new("marvel_rivals", "Marvel Rivals",
            new[] { "Marvel Rivals" },
            new[] { "2767030" },
            new[] { @"MarvelGame\Marvel\Binaries\Win64\Marvel-Win64-Shipping.exe" },
            new[] { "Marvel-Win64-Shipping.exe" }),

        new("deadlock", "Deadlock",
            new[] { "Deadlock" },
            new[] { "1422450" },
            new[] { @"game\bin\win64\deadlock.exe", @"game\bin\win64\project8.exe" },
            new[] { "deadlock.exe", "project8.exe" }),

        new("ea_fc25", "EA SPORTS FC 25",
            new[] { "EA SPORTS FC 25", "FC 25" },
            new[] { "2669320" },
            new[] { "FC25.exe" },
            new[] { "FC25.exe" }),

        new("ea_fc24", "EA SPORTS FC 24",
            new[] { "EA SPORTS FC 24", "FC 24" },
            new[] { "2195250" },
            new[] { "FC24.exe" },
            new[] { "FC24.exe" }),

        new("bf2042", "Battlefield 2042",
            new[] { "Battlefield 2042", "Battlefield™ 2042" },
            new[] { "1517290" },
            new[] { "BF2042.exe" },
            new[] { "BF2042.exe" }),

        new("destiny2", "Destiny 2",
            new[] { "Destiny 2" },
            new[] { "1085660" },
            new[] { "destiny2.exe" },
            new[] { "destiny2.exe" }),

        new("warframe", "Warframe",
            new[] { "Warframe" },
            new[] { "230410" },
            new[] { "Warframe.x64.exe" },
            new[] { "Warframe.x64.exe" }),

        new("naraka", "NARAKA: BLADEPOINT",
            new[] { "NARAKA: BLADEPOINT", "Naraka Bladepoint" },
            new[] { "1203220" },
            new[] { "NarakaBladepoint.exe" },
            new[] { "NarakaBladepoint.exe" }),

        new("hunt_showdown", "Hunt: Showdown 1896",
            new[] { "Hunt: Showdown 1896", "Hunt: Showdown" },
            new[] { "594650" },
            new[] { @"bin\win_x64\HuntGame.exe" },
            new[] { "HuntGame.exe" }),

        new("dbd", "Dead by Daylight",
            new[] { "Dead by Daylight" },
            new[] { "381210" },
            new[] { @"DeadByDaylight\Binaries\Win64\DeadByDaylight-Win64-Shipping.exe" },
            new[] { "DeadByDaylight-Win64-Shipping.exe" }),

        new("tf2", "Team Fortress 2",
            new[] { "Team Fortress 2" },
            new[] { "440" },
            new[] { "tf_win64.exe", "hl2.exe" },
            new[] { "tf_win64.exe", "hl2.exe" }),

        new("wow", "World of Warcraft",
            new[] { "World of Warcraft" },
            Array.Empty<string>(),
            new[] { @"_retail_\Wow.exe", @"_classic_\WowClassic.exe", "Wow.exe" },
            new[] { "Wow.exe", "WowClassic.exe" })
    };

    private static readonly string[] ExcludedExeTokens =
    {
        "unins", "uninstall", "setup", "install", "vcredist", "dxsetup", "dotnet",
        "crash", "prereq", "easyanticheat", "anticheat", "eaanticheat", "battleye",
        "beservice", "vgc", "vgtray", "launcher", "updater", "patcher", "redist",
        "cefsharp", "qtwebengine", "webview", "reportbug", "bugsplat", "diagnostic",
        "helper", "service", "dedicated", "server", "editor", "modtool", "benchmark",
        "config", "bootstrapper", "start_protected_game", "epicwebhelper", "steamwebhelper",
        "unitycrashhandler", "ue4prereq", "ueprereq", "javelin", "riotclient", "vanguard"
    };

    // Doğrulanmış oyun-dışı Steam AppID'leri (uydurma AppID içermez)
    private static readonly HashSet<string> NonGameSteamAppIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "431960",  // Wallpaper Engine
        "228980",  // Steamworks Common Redistributables
        "250820",  // SteamVR
        "1070560", // Steam Linux Runtime
        "1391110", // Steam Linux Runtime - Soldier
        "1628350", // Steam Linux Runtime - Sniper
        "1493710"  // Proton Experimental
    };

    // Normalize ad eşleşmesiyle otomatik oyun taramasından dışlanan yardımcı/araç yazılımları
    private static readonly HashSet<string> NonGameUtilityNormalizedNames = new(StringComparer.Ordinal)
    {
        NormalizeKey("Wallpaper Engine"),
        NormalizeKey("Steamworks Common Redistributables"),
        NormalizeKey("Lossless Scaling"),
        NormalizeKey("Soundpad"),
        NormalizeKey("3DMark"),
        NormalizeKey("SteamVR"),
        NormalizeKey("OBS Studio"),
        NormalizeKey("ShareX"),
        NormalizeKey("Borderless Gaming"),
        NormalizeKey("Blender"),
        NormalizeKey("FPS Monitor"),
        NormalizeKey("Crosshair X"),
        NormalizeKey("TranslucentTB")
    };

    public static bool IsNonGameUtility(string? appName, string? steamAppId = null)
    {
        if (!string.IsNullOrWhiteSpace(steamAppId) && NonGameSteamAppIds.Contains(steamAppId.Trim()))
            return true;

        string norm = NormalizeKey(appName);
        if (string.IsNullOrEmpty(norm))
            return false;

        return NonGameUtilityNormalizedNames.Contains(norm);
    }

    public static string NormalizeKey(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var sb = new StringBuilder(input.Length);
        foreach (char c in input)
        {
            if (char.IsLetterOrDigit(c))
                sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    public static KnownGameDefinition? FindDefinition(string? gameName, string? steamAppId = null)
    {
        if (!string.IsNullOrWhiteSpace(steamAppId))
        {
            string trimmedAppId = steamAppId.Trim();
            foreach (var def in CompetitiveGames)
            {
                if (def.SteamAppIds.Any(id => string.Equals(id, trimmedAppId, StringComparison.OrdinalIgnoreCase)))
                    return def;
            }
        }

        string normName = NormalizeKey(gameName);
        if (string.IsNullOrEmpty(normName))
            return null;

        foreach (var def in CompetitiveGames)
        {
            if (string.Equals(NormalizeKey(def.DisplayName), normName, StringComparison.Ordinal))
                return def;

            foreach (string alias in def.MatchNames)
            {
                string normAlias = NormalizeKey(alias);
                if (!string.IsNullOrEmpty(normAlias) && string.Equals(normAlias, normName, StringComparison.Ordinal))
                    return def;
            }
        }

        return null;
    }

    public static GameExecutableMatch ResolveExecutable(
        string gameName,
        string? installDir,
        string? steamAppId = null,
        string? manifestLaunchExe = null,
        Func<string, bool>? fileExists = null,
        Func<string, IEnumerable<string>>? enumerateExes = null,
        Func<string, long>? getFileSize = null,
        Func<string, bool>? directoryExists = null)
    {
        fileExists ??= File.Exists;
        enumerateExes ??= SafeEnumerateExecutables;
        getFileSize ??= SafeGetFileLength;
        directoryExists ??= Directory.Exists;

        var known = FindDefinition(gameName, steamAppId);

        // 1. Küratörlü ~25 oyun tablosu: kesin relative path veya dosya adı eşleşmesi
        if (known is not null && !string.IsNullOrWhiteSpace(installDir))
        {
            foreach (string rel in known.RelativeExeCandidates)
            {
                string candidate = Path.Combine(installDir, rel);
                if (SafeFileExists(fileExists, candidate))
                {
                    return new GameExecutableMatch(
                        KnownGame: known,
                        ExecutablePath: Path.GetFullPath(candidate),
                        IsVerifiedByCatalog: true,
                        NeedsUserConfirmation: false);
                }
            }

            var allExes = enumerateExes(installDir).ToList();
            foreach (string targetName in known.ExeFileNames)
            {
                string? hit = allExes.FirstOrDefault(p =>
                    string.Equals(Path.GetFileName(p), targetName, StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrWhiteSpace(hit))
                {
                    return new GameExecutableMatch(
                        KnownGame: known,
                        ExecutablePath: Path.GetFullPath(hit),
                        IsVerifiedByCatalog: true,
                        NeedsUserConfirmation: false);
                }
            }
        }

        // 2. Manifest'in doğrudan verdiği LaunchExecutable (ör. Epic) — tabloda yoksa teyit ister
        if (!string.IsNullOrWhiteSpace(installDir) && !string.IsNullOrWhiteSpace(manifestLaunchExe))
        {
            string combined = Path.IsPathRooted(manifestLaunchExe)
                ? manifestLaunchExe
                : Path.Combine(installDir, manifestLaunchExe.Replace('/', '\\'));

            if (combined.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                && !IsExcludedHelperExecutable(combined)
                && SafeFileExists(fileExists, combined))
            {
                return new GameExecutableMatch(
                    KnownGame: known,
                    ExecutablePath: Path.GetFullPath(combined),
                    IsVerifiedByCatalog: false,
                    NeedsUserConfirmation: true);
            }
        }

        // 3. Bilinmeyen oyun: sezgisel aday seç + "Ana dosya doğru mu?" teyidi iste
        if (!string.IsNullOrWhiteSpace(installDir))
        {
            var candidates = enumerateExes(installDir).ToList();
            string? best = SelectHeuristicCandidateExe(installDir, gameName, candidates, getFileSize, directoryExists);
            if (!string.IsNullOrWhiteSpace(best))
            {
                return new GameExecutableMatch(
                    KnownGame: known,
                    ExecutablePath: best,
                    IsVerifiedByCatalog: false,
                    NeedsUserConfirmation: true);
            }
        }

        return new GameExecutableMatch(
            KnownGame: known,
            ExecutablePath: null,
            IsVerifiedByCatalog: false,
            NeedsUserConfirmation: true);
    }

    public static bool IsExcludedHelperExecutable(string pathOrName)
    {
        if (string.IsNullOrWhiteSpace(pathOrName))
            return true;

        string fileName = Path.GetFileNameWithoutExtension(pathOrName).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(fileName))
            return true;

        foreach (string token in ExcludedExeTokens)
        {
            if (fileName.Contains(token, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Deterministik sezgisel oyun .exe seçici.
    /// Öncelik sırası:
    /// 1) Unreal Engine: *-Win64-Shipping.exe (özellikle \Binaries\Win64\ altında)
    /// 2) Unity: kardeş &lt;Ad&gt;_Data klasörü bulunan &lt;Ad&gt;.exe
    /// 3) Genel: yardımcı/launcher/crash/uninstaller/redist/anti-cheat hariç en büyük anlamlı .exe
    /// </summary>
    public static string? SelectHeuristicCandidateExe(
        string installDir,
        string gameName,
        IEnumerable<string> candidateExePaths,
        Func<string, long>? getFileSize = null,
        Func<string, bool>? directoryExists = null)
    {
        getFileSize ??= SafeGetFileLength;
        directoryExists ??= Directory.Exists;

        var filtered = candidateExePaths
            .Where(p => !string.IsNullOrWhiteSpace(p)
                && p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                && !IsExcludedHelperExecutable(p))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (filtered.Count == 0)
            return null;

        string normGame = NormalizeKey(gameName);
        string[] nameWords = (gameName ?? string.Empty)
            .Split(new[] { ' ', ':', '-', '_', '.', '\'', '™', '®' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(NormalizeKey)
            .Where(w => w.Length >= 3)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        string normRoot = (installDir ?? string.Empty).TrimEnd('\\', '/');

        int GetPriorityTier(string fullPath)
        {
            string normPath = fullPath.Replace('/', '\\');
            string fileName = Path.GetFileName(normPath);

            // Öncelik 1: Unreal Engine (*-Win64-Shipping.exe)
            if (fileName.EndsWith("-Win64-Shipping.exe", StringComparison.OrdinalIgnoreCase))
                return normPath.Contains(@"\Binaries\Win64\", StringComparison.OrdinalIgnoreCase) ? 4 : 3;

            // Öncelik 2: Unity (<Ad>_Data klasörüyle eşleşen <Ad>.exe)
            string? parentDir = Path.GetDirectoryName(normPath);
            string baseName = Path.GetFileNameWithoutExtension(normPath);
            if (!string.IsNullOrWhiteSpace(parentDir) && !string.IsNullOrWhiteSpace(baseName))
            {
                string unityDataDir = Path.Combine(parentDir, baseName + "_Data");
                if (SafeDirectoryExists(directoryExists, unityDataDir))
                    return 2;
            }

            // Öncelik 3: Genel anlamlı .exe (en büyük dosya öncelikli)
            return 1;
        }

        int TieBreakScore(string fullPath)
        {
            int score = 0;
            string normPath = fullPath.Replace('/', '\\');
            string fileName = Path.GetFileName(normPath);
            string baseName = Path.GetFileNameWithoutExtension(normPath);
            string normBase = NormalizeKey(baseName);

            if (fileName.EndsWith("_x64.exe", StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith(".x64.exe", StringComparison.OrdinalIgnoreCase))
            {
                score += 20;
            }

            if (normPath.Contains(@"\Win64\", StringComparison.OrdinalIgnoreCase)
                || normPath.Contains(@"\win_x64\", StringComparison.OrdinalIgnoreCase)
                || normPath.Contains(@"\x64\", StringComparison.OrdinalIgnoreCase))
            {
                score += 15;
            }

            if (!string.IsNullOrEmpty(normGame) && !string.IsNullOrEmpty(normBase))
            {
                if (string.Equals(normBase, normGame, StringComparison.Ordinal))
                    score += 40;
                else if (normBase.Contains(normGame, StringComparison.Ordinal) || normGame.Contains(normBase, StringComparison.Ordinal))
                    score += 25;
                else
                {
                    int matchedWords = nameWords.Count(w => normBase.Contains(w, StringComparison.Ordinal));
                    score += Math.Min(20, matchedWords * 10);
                }
            }

            string rel = !string.IsNullOrEmpty(normRoot) && normPath.StartsWith(normRoot, StringComparison.OrdinalIgnoreCase)
                ? normPath[normRoot.Length..].TrimStart('\\')
                : fileName;
            int depth = rel.Count(c => c == '\\');
            if (depth == 0) score += 10;
            else if (depth <= 2) score += 5;
            else if (depth >= 5) score -= 10;

            return score;
        }

        return filtered
            .OrderByDescending(GetPriorityTier)
            .ThenByDescending(p => SafeGetSize(getFileSize, p))
            .ThenByDescending(TieBreakScore)
            .ThenBy(p => p, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }

    private static bool SafeDirectoryExists(Func<string, bool> check, string path)
    {
        try { return check(path); }
        catch { return false; }
    }

    private static bool SafeFileExists(Func<string, bool> check, string path)
    {
        try { return check(path); }
        catch { return false; }
    }

    private static long SafeGetSize(Func<string, long> getter, string path)
    {
        try { return getter(path); }
        catch { return 0; }
    }

    private static long SafeGetFileLength(string path)
    {
        try { return new FileInfo(path).Length; }
        catch { return 0; }
    }

    private static IEnumerable<string> SafeEnumerateExecutables(string rootDir)
    {
        var results = new List<string>();
        if (string.IsNullOrWhiteSpace(rootDir) || !Directory.Exists(rootDir))
            return results;

        var queue = new Queue<(string Dir, int Depth)>();
        queue.Enqueue((rootDir, 0));

        while (queue.Count > 0 && results.Count < 120)
        {
            var (dir, depth) = queue.Dequeue();
            try
            {
                foreach (string file in Directory.EnumerateFiles(dir, "*.exe"))
                {
                    results.Add(file);
                    if (results.Count >= 120)
                        break;
                }

                if (depth < 4)
                {
                    foreach (string sub in Directory.EnumerateDirectories(dir))
                    {
                        string name = Path.GetFileName(sub);
                        if (string.Equals(name, "_CommonRedist", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(name, "Redist", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(name, "DirectX", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(name, "Installers", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(name, "Support", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        queue.Enqueue((sub, depth + 1));
                    }
                }
            }
            catch
            {
            }
        }

        return results;
    }
}
