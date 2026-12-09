using System.IO;
using System.Text.Json;

namespace TrueTick.Services;

public sealed class AppPersistedState
{
    public string? LastWelcomeVersion { get; set; }
    public DateTime? WelcomeAcknowledgedAtUtc { get; set; }
}

/// <summary>
/// İlk açılış ve majör/minör sürüm geçişi (ör. v1.1 -> v1.2) karşılama durumu yöneticisi (B6).
/// </summary>
public static class WelcomeStateService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static string DefaultStatePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        BackupManager.AppDataFolderName,
        "app_state.json");

    public static (int Major, int Minor)? ParseMajorMinor(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
            return null;

        string clean = version.Trim().TrimStart('v', 'V');
        int dash = clean.IndexOfAny(new[] { '-', '+' });
        if (dash >= 0)
            clean = clean[..dash];

        string[] parts = clean.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
            return null;

        if (int.TryParse(parts[0], out int major) && int.TryParse(parts[1], out int minor))
            return (major, minor);

        return null;
    }

    /// <summary>
    /// Karşılama ekranı YALNIZCA ilk açılışta (lastSeenVersion yok) veya
    /// majör/minör sürüm geçişinde (ör. 1.1.x -> 1.2.x) gösterilir.
    /// </summary>
    public static bool ShouldShowWelcome(string? lastSeenVersion, string currentVersion)
    {
        if (string.IsNullOrWhiteSpace(lastSeenVersion))
            return true;

        var prev = ParseMajorMinor(lastSeenVersion);
        var curr = ParseMajorMinor(currentVersion);
        if (prev is null || curr is null)
            return !string.Equals(lastSeenVersion.Trim(), currentVersion.Trim(), StringComparison.OrdinalIgnoreCase);

        return prev.Value.Major != curr.Value.Major || prev.Value.Minor != curr.Value.Minor;
    }

    public static AppPersistedState LoadState(string? statePathOverride = null)
    {
        string path = string.IsNullOrWhiteSpace(statePathOverride) ? DefaultStatePath : statePathOverride;
        if (!File.Exists(path))
            return new AppPersistedState();

        try
        {
            string raw = File.ReadAllText(path);
            return JsonSerializer.Deserialize<AppPersistedState>(raw, JsonOptions) ?? new AppPersistedState();
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("WelcomeStateService.LoadState", ex, path);
            return new AppPersistedState();
        }
    }

    public static void MarkWelcomeShown(string currentVersion, string? statePathOverride = null)
    {
        string path = string.IsNullOrWhiteSpace(statePathOverride) ? DefaultStatePath : statePathOverride;
        var state = new AppPersistedState
        {
            LastWelcomeVersion = currentVersion,
            WelcomeAcknowledgedAtUtc = DateTime.UtcNow
        };
        string json = JsonSerializer.Serialize(state, JsonOptions);
        BackupManager.WriteFileAtomic(path, json);
    }
}
