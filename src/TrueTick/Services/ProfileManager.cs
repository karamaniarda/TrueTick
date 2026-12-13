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

    private static string T(string tr, string en) => LocalizationService.IsEnglish ? en : tr;

    public static TrueTickProfile CreateFromModules(
        IEnumerable<string> selectedModuleIds,
        string? profileName = null,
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

        string defaultName = T("TrueTick Profili", "TrueTick Profile");
        return new TrueTickProfile
        {
            SchemaVersion = TrueTickProfile.CurrentSchemaVersion,
            ProfileName = string.IsNullOrWhiteSpace(profileName) ? defaultName : profileName.Trim(),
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
            error = T("Profil dosyası bulunamadı.", "Profile file not found.");
            return false;
        }

        try
        {
            string raw = File.ReadAllText(filePath);
            return TryParseAndValidate(raw, knownModuleIds, out profile, out error);
        }
        catch (Exception ex)
        {
            error = T($"Profil dosyası okunamadı: {ex.Message}", $"Could not read profile file: {ex.Message}");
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
            error = T("Profil içeriği boş.", "Profile content is empty.");
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                error = T("Geçersiz profil şeması (JSON nesnesi bekleniyor).", "Invalid profile schema (expected a JSON object).");
                return false;
            }

            if (!doc.RootElement.TryGetProperty("SchemaVersion", out var svProp)
                && !doc.RootElement.TryGetProperty("schemaVersion", out svProp))
            {
                error = T("Eksik alan: SchemaVersion.", "Missing field: SchemaVersion.");
                return false;
            }

            if (svProp.ValueKind != JsonValueKind.Number || !svProp.TryGetInt32(out int sv) || sv != TrueTickProfile.CurrentSchemaVersion)
            {
                error = T(
                    $"Desteklenmeyen veya geçersiz SchemaVersion (beklenen: {TrueTickProfile.CurrentSchemaVersion}).",
                    $"Unsupported or invalid SchemaVersion (expected: {TrueTickProfile.CurrentSchemaVersion}).");
                return false;
            }

            var parsed = JsonSerializer.Deserialize<TrueTickProfile>(json, JsonOptions);
            if (parsed is null)
            {
                error = T("Profil ayrıştırılamadı.", "Could not parse profile.");
                return false;
            }

            if (!TryValidate(parsed, knownModuleIds, out error))
                return false;

            profile = parsed;
            return true;
        }
        catch (JsonException ex)
        {
            error = T($"Bozuk JSON biçimi: {ex.Message}", $"Malformed JSON format: {ex.Message}");
            return false;
        }
        catch (Exception ex)
        {
            error = T($"Profil doğrulama hatası: {ex.Message}", $"Profile validation error: {ex.Message}");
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
            error = T($"Desteklenmeyen şema sürümü: {profile.SchemaVersion}.", $"Unsupported schema version: {profile.SchemaVersion}.");
            return false;
        }

        if (profile.ModuleIds is null || profile.ModuleIds.Count == 0)
        {
            error = T("Profilde en az bir modül kimliği (ModuleIds) bulunmalıdır.", "Profile must contain at least one module ID (ModuleIds).");
            return false;
        }

        var knownSet = knownModuleIds is not null
            ? new HashSet<string>(knownModuleIds, StringComparer.OrdinalIgnoreCase)
            : null;

        foreach (string id in profile.ModuleIds)
        {
            if (string.IsNullOrWhiteSpace(id) || !ValidModuleIdRegex.IsMatch(id.Trim()))
            {
                error = T($"Geçersiz modül kimliği: '{id}'.", $"Invalid module ID: '{id}'.");
                return false;
            }
            if (knownSet is not null && !knownSet.Contains(id.Trim()))
            {
                error = T($"Bilinmeyen modül kimliği: '{id}'.", $"Unknown module ID: '{id}'.");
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
                    error = T($"Geçersiz veya dosya yolu içeren uygulama adı: '{app}'.", $"Invalid app name or path not allowed: '{app}'.");
                    return false;
                }
            }
        }

        return true;
    }
}
