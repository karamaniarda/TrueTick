using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrueTick.Services;

/// <summary>
/// Portable, privacy-safe TrueTick profile (.truetick.json).
/// Contains ONLY schema version, profile name, selected module IDs, and optional custom app executable names.
/// Never stores user paths, machine names, or personal identifiers.
/// </summary>
public sealed class TrueTickProfile
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public string ProfileName { get; set; } = "TrueTick Profili";
    public DateTime ExportedAtUtc { get; set; } = DateTime.UtcNow;
    public List<string> ModuleIds { get; set; } = new();
    public List<string> CustomAppNames { get; set; } = new();
}

public static class ProfileManager
{
    private static readonly Regex ValidModuleIdRegex = new(@"^[a-z0-9_]{3,64}$", RegexOptions.Compiled);
    private static readonly Regex ValidAppNameRegex = new(@"^[a-zA-Z0-9._\- ]{2,64}$", RegexOptions.Compiled);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static TrueTickProfile CreateFromModules(
        IEnumerable<string> selectedModuleIds,
        string profileName = "TrueTick Profili",
        IEnumerable<string>? customAppNames = null)
    {
        var cleanModules = selectedModuleIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim().ToLowerInvariant())
            .Where(id => ValidModuleIdRegex.IsMatch(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var cleanApps = (customAppNames ?? Enumerable.Empty<string>())
            .Where(a => !string.IsNullOrWhiteSpace(a))
            .Select(a => Path.GetFileName(a.Trim())) // Never store directory paths
            .Where(a => ValidAppNameRegex.IsMatch(a) && !a.Contains('\\') && !a.Contains('/') && !a.Contains(':'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new TrueTickProfile
        {
            SchemaVersion = TrueTickProfile.CurrentSchemaVersion,
            ProfileName = string.IsNullOrWhiteSpace(profileName) ? "TrueTick Profili" : profileName.Trim(),
            ExportedAtUtc = DateTime.UtcNow,
            ModuleIds = cleanModules,
            CustomAppNames = cleanApps
        };
    }

    public static string Serialize(TrueTickProfile profile)
        => JsonSerializer.Serialize(profile, JsonOptions);

    public static void ExportToFile(string filePath, TrueTickProfile profile)
    {
        if (!TryValidate(profile, knownModuleIds: null, out string error))
            throw new InvalidOperationException(error);

        string json = Serialize(profile);
        BackupManager.WriteFileAtomic(filePath, json);
    }

    public static bool TryImportFromFile(
        string filePath,
        IReadOnlyCollection<string>? knownModuleIds,
        out TrueTickProfile? profile,
        out string error)
    {
        profile = null;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            error = "Profil dosyası bulunamadı.";
            return false;
        }

        try
        {
            string raw = File.ReadAllText(filePath);
            return TryParseAndValidate(raw, knownModuleIds, out profile, out error);
        }
        catch (Exception ex)
        {
            error = $"Profil dosyası okunamadı: {ex.Message}";
            return false;
        }
    }

    public static bool TryParseAndValidate(
        string json,
        IReadOnlyCollection<string>? knownModuleIds,
        out TrueTickProfile? profile,
        out string error)
    {
        profile = null;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(json))
        {
            error = "Profil içeriği boş.";
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                error = "Geçersiz profil şeması (JSON nesnesi bekleniyor).";
                return false;
            }

            if (!doc.RootElement.TryGetProperty("SchemaVersion", out var svProp)
                && !doc.RootElement.TryGetProperty("schemaVersion", out svProp))
            {
                error = "Eksik alan: SchemaVersion.";
                return false;
            }

            if (svProp.ValueKind != JsonValueKind.Number || !svProp.TryGetInt32(out int sv) || sv != TrueTickProfile.CurrentSchemaVersion)
            {
                error = $"Desteklenmeyen veya geçersiz SchemaVersion (beklenen: {TrueTickProfile.CurrentSchemaVersion}).";
                return false;
            }

            var parsed = JsonSerializer.Deserialize<TrueTickProfile>(json, JsonOptions);
            if (parsed is null)
            {
                error = "Profil ayrıştırılamadı.";
                return false;
            }

            if (!TryValidate(parsed, knownModuleIds, out error))
                return false;

            profile = parsed;
            return true;
        }
        catch (JsonException ex)
        {
            error = $"Bozuk JSON biçimi: {ex.Message}";
            return false;
        }
        catch (Exception ex)
        {
            error = $"Profil doğrulama hatası: {ex.Message}";
            return false;
        }
    }

    public static bool TryValidate(
        TrueTickProfile profile,
        IReadOnlyCollection<string>? knownModuleIds,
        out string error)
    {
        error = string.Empty;
        if (profile.SchemaVersion != TrueTickProfile.CurrentSchemaVersion)
        {
            error = $"Desteklenmeyen şema sürümü: {profile.SchemaVersion}.";
            return false;
        }

        if (profile.ModuleIds is null || profile.ModuleIds.Count == 0)
        {
            error = "Profilde en az bir modül kimliği (ModuleIds) bulunmalıdır.";
            return false;
        }

        var knownSet = knownModuleIds is not null
            ? new HashSet<string>(knownModuleIds, StringComparer.OrdinalIgnoreCase)
            : null;

        foreach (string id in profile.ModuleIds)
        {
            if (string.IsNullOrWhiteSpace(id) || !ValidModuleIdRegex.IsMatch(id.Trim()))
            {
                error = $"Geçersiz modül kimliği: '{id}'.";
                return false;
            }
            if (knownSet is not null && !knownSet.Contains(id.Trim()))
            {
                error = $"Bilinmeyen modül kimliği: '{id}'.";
                return false;
            }
        }

        if (profile.CustomAppNames is not null)
        {
            foreach (string app in profile.CustomAppNames)
            {
                if (string.IsNullOrWhiteSpace(app)
                    || app.Contains('\\') || app.Contains('/') || app.Contains(':')
                    || !ValidAppNameRegex.IsMatch(app.Trim()))
                {
                    error = $"Geçersiz veya dosya yolu içeren uygulama adı: '{app}'.";
                    return false;
                }
            }
        }

        return true;
    }
}
