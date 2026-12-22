using System.IO;

namespace TrueTick.Services;

/// <summary>
/// Token-preserving parser and merger for HKCU\Software\Microsoft\DirectX\UserGpuPreferences.
/// Never overwrites sibling flags such as AutoHDREnable, SwapEffectUpgradeEnable, or AppStatus.
/// Also provides Self-Healing detection for stale versioned Discord / Opera GX paths.
/// </summary>
public static class UserGpuPreferencesHelper
{
    public const string GpuPreferenceKey = "GpuPreference";
    public const string SwapEffectUpgradeEnableKey = "SwapEffectUpgradeEnable";
    public const string AutoHdrEnableKey = "AutoHDREnable";

    public static List<(string Key, string Value)> ParseTokens(string? raw)
    {
        var result = new List<(string Key, string Value)>();
        if (string.IsNullOrWhiteSpace(raw))
            return result;

        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (string segment in raw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int eq = segment.IndexOf('=');
            if (eq <= 0) continue;

            string key = segment[..eq].Trim();
            string val = segment[(eq + 1)..].Trim();
            if (string.IsNullOrEmpty(key)) continue;

            if (seen.TryGetValue(key, out int existingIdx))
            {
                result[existingIdx] = (result[existingIdx].Key, val);
            }
            else
            {
                seen[key] = result.Count;
                result.Add((key, val));
            }
        }

        return result;
    }

    public static string SerializeTokens(IReadOnlyList<(string Key, string Value)> tokens)
    {
        if (tokens.Count == 0) return string.Empty;
        return string.Concat(tokens.Select(t => $"{t.Key}={t.Value};"));
    }

    public static int? GetTokenInt(string? raw, string tokenKey)
    {
        if (string.IsNullOrWhiteSpace(tokenKey))
            return null;

        var tokens = ParseTokens(raw);
        foreach (var (key, val) in tokens)
        {
            if (string.Equals(key, tokenKey, StringComparison.OrdinalIgnoreCase)
                && int.TryParse(val, out int parsed))
            {
                return parsed;
            }
        }
        return null;
    }

    /// <summary>
    /// Updates ONLY the requested token while preserving all sibling flags in order.
    /// </summary>
    public static string SetTokenInt(string? raw, string tokenKey, int value)
    {
        if (string.IsNullOrWhiteSpace(tokenKey))
            throw new ArgumentException("Token key cannot be empty.", nameof(tokenKey));

        var tokens = ParseTokens(raw);
        string valStr = value.ToString();
        bool updated = false;

        for (int i = 0; i < tokens.Count; i++)
        {
            if (string.Equals(tokens[i].Key, tokenKey, StringComparison.OrdinalIgnoreCase))
            {
                tokens[i] = (tokenKey, valStr);
                updated = true;
                break;
            }
        }

        if (!updated)
            tokens.Add((tokenKey, valStr));

        return SerializeTokens(tokens);
    }

    /// <summary>
    /// Removes ONLY the requested token. Returns null when no sibling tokens remain (caller should delete the value),
    /// or the preserved serialized sibling tokens when other flags remain.
    /// </summary>
    public static string? RemoveToken(string? raw, string tokenKey)
    {
        if (string.IsNullOrWhiteSpace(tokenKey))
            return string.IsNullOrWhiteSpace(raw) ? null : raw;

        var tokens = ParseTokens(raw);
        int removed = tokens.RemoveAll(t => string.Equals(t.Key, tokenKey, StringComparison.OrdinalIgnoreCase));
        if (removed == 0 && tokens.Count == 0)
            return null;

        return tokens.Count == 0 ? null : SerializeTokens(tokens);
    }

    public static int? GetGpuPreference(string? raw) => GetTokenInt(raw, GpuPreferenceKey);

    public static string SetGpuPreference(string? raw, int preference) => SetTokenInt(raw, GpuPreferenceKey, preference);

    public static string? RemoveGpuPreference(string? raw) => RemoveToken(raw, GpuPreferenceKey);

    public static int? GetSwapEffectUpgrade(string? raw) => GetTokenInt(raw, SwapEffectUpgradeEnableKey);

    public static string SetSwapEffectUpgrade(string? raw, int value) => SetTokenInt(raw, SwapEffectUpgradeEnableKey, value);

    public static string? RemoveSwapEffectUpgrade(string? raw) => RemoveToken(raw, SwapEffectUpgradeEnableKey);

    public static int? GetAutoHdr(string? raw) => GetTokenInt(raw, AutoHdrEnableKey);

    public static string SetAutoHdr(string? raw, int value) => SetTokenInt(raw, AutoHdrEnableKey, value);

    public static string? RemoveAutoHdr(string? raw) => RemoveToken(raw, AutoHdrEnableKey);

    /// <summary>
    /// Identifies stale versioned Discord (Discord\app-*\Discord.exe) and Opera GX (Opera GX\*\opera.exe)
    /// entries in UserGpuPreferences whose executable no longer exists on disk.
    /// </summary>
    public static List<string> FindStaleVersionedEntries(
        IEnumerable<string> registryValueNames,
        Func<string, bool>? fileExists = null)
    {
        fileExists ??= File.Exists;
        var stale = new List<string>();

        foreach (string name in registryValueNames)
        {
            if (string.IsNullOrWhiteSpace(name)) continue;
            if (!IsVersionedManagedAppPath(name)) continue;

            bool exists;
            try
            {
                exists = fileExists(name);
            }
            catch
            {
                exists = true; // Never delete on I/O ambiguity
            }

            if (!exists)
                stale.Add(name);
        }

        return stale;
    }

    public static bool IsVersionedManagedAppPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        string normalized = path.Replace('/', '\\');

        // Discord\app-1.0.xxxx\Discord.exe (or DiscordPTB / DiscordCanary)
        if (normalized.Contains(@"\Discord\app-", StringComparison.OrdinalIgnoreCase) &&
            normalized.EndsWith(@"\Discord.exe", StringComparison.OrdinalIgnoreCase))
            return true;

        // Opera GX\<version>\opera.exe (skip root launcher.exe)
        int gxIdx = normalized.IndexOf(@"\Opera GX\", StringComparison.OrdinalIgnoreCase);
        if (gxIdx >= 0 && normalized.EndsWith(@"\opera.exe", StringComparison.OrdinalIgnoreCase))
        {
            string tail = normalized[(gxIdx + @"\Opera GX\".Length)..];
            int slash = tail.IndexOf('\\');
            if (slash > 0 && char.IsDigit(tail[0]))
                return true;
        }

        return false;
    }
}
