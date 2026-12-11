using System.IO;
using System.Text.Json;

namespace TrueTick.Services;

public enum AppLanguage
{
    Tr,
    En
}

public sealed class LanguagePreferenceState
{
    public string Language { get; set; } = "tr";
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Kalıcı TR / EN dil yöneticisi.
/// Seçilen dili %LOCALAPPDATA%\TrueTick\language.json dosyasına atomik olarak kaydeder;
/// ilk açılışta veya geçersiz/bozuk dosyada güvenle Türkçe (tr) varsayılanına döner.
/// </summary>
public static class LocalizationService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static volatile AppLanguage _currentLanguage = AppLanguage.Tr;

    public static event EventHandler<AppLanguage>? LanguageChanged;

    public static AppLanguage CurrentLanguage => _currentLanguage;
    public static bool IsEnglish => _currentLanguage == AppLanguage.En;
    public static string CurrentLanguageCode => _currentLanguage == AppLanguage.En ? "en" : "tr";

    public static string DefaultPreferencePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        BackupManager.AppDataFolderName,
        "language.json");

    public static AppLanguage ParseLanguageCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return AppLanguage.Tr;

        string norm = code.Trim().ToLowerInvariant();
        if (norm is "en" or "en-us" or "en-gb" or "english")
            return AppLanguage.En;

        return AppLanguage.Tr;
    }

    public static string ToLanguageCode(AppLanguage lang) =>
        lang == AppLanguage.En ? "en" : "tr";

    public static AppLanguage LoadSavedLanguage(string? pathOverride = null)
    {
        string path = string.IsNullOrWhiteSpace(pathOverride) ? DefaultPreferencePath : pathOverride;
        if (!File.Exists(path))
            return AppLanguage.Tr;

        try
        {
            string raw = File.ReadAllText(path);
            var state = JsonSerializer.Deserialize<LanguagePreferenceState>(raw, JsonOptions);
            return ParseLanguageCode(state?.Language);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("LocalizationService.Load", ex, path);
            return AppLanguage.Tr;
        }
    }

    public static void SaveLanguagePreference(AppLanguage language, string? pathOverride = null)
    {
        string path = string.IsNullOrWhiteSpace(pathOverride) ? DefaultPreferencePath : pathOverride;
        var state = new LanguagePreferenceState
        {
            Language = ToLanguageCode(language),
            UpdatedAtUtc = DateTime.UtcNow
        };
        string json = JsonSerializer.Serialize(state, JsonOptions);
        BackupManager.WriteFileAtomic(path, json);
    }

    public static AppLanguage InitializeFromDisk(string? pathOverride = null)
    {
        var saved = LoadSavedLanguage(pathOverride);
        _currentLanguage = saved;
        Loc.Current.NotifyLanguageChanged();
        return saved;
    }

    public static void SetLanguage(AppLanguage language, bool persist = true, string? pathOverride = null)
    {
        bool changed = _currentLanguage != language;
        _currentLanguage = language;

        if (persist)
        {
            try
            {
                SaveLanguagePreference(language, pathOverride);
            }
            catch (Exception ex)
            {
                DiagnosticLog.Warn("LocalizationService.Save", ex, pathOverride ?? DefaultPreferencePath);
            }
        }

        if (changed)
        {
            Loc.Current.NotifyLanguageChanged();
            LanguageChanged?.Invoke(null, language);
        }
    }
}
