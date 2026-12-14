using System.Globalization;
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
    public string Language { get; set; } = "en";
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Kalıcı TR / EN dil yöneticisi.
/// Seçilen dili %LOCALAPPDATA%\TrueTick\language.json dosyasına atomik olarak kaydeder;
/// ilk açılışta veya geçersiz/bozuk dosyada sistem UI diline göre (tr -> TR, diğer tüm diller -> EN) başlar.
/// </summary>
public static class LocalizationService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static volatile AppLanguage _currentLanguage = ResolveDefaultLanguage();

    public static event EventHandler<AppLanguage>? LanguageChanged;

    public static AppLanguage CurrentLanguage => _currentLanguage;
    public static bool IsEnglish => _currentLanguage == AppLanguage.En;
    public static string CurrentLanguageCode => _currentLanguage == AppLanguage.En ? "en" : "tr";

    public static string DefaultPreferencePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        BackupManager.AppDataFolderName,
        "language.json");

    public static AppLanguage ResolveDefaultLanguage(CultureInfo? uiCulture = null)
    {
        var culture = uiCulture ?? CultureInfo.CurrentUICulture;
        if (culture is not null
            && string.Equals(culture.TwoLetterISOLanguageName, "tr", StringComparison.OrdinalIgnoreCase))
        {
            return AppLanguage.Tr;
        }
        return AppLanguage.En;
    }

    public static AppLanguage ParseLanguageCode(string? code, CultureInfo? uiCultureOverride = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            return ResolveDefaultLanguage(uiCultureOverride);

        string norm = code.Trim().ToLowerInvariant();
        if (norm is "tr" or "tr-tr" or "turkish" or "türkçe" or "turkce")
            return AppLanguage.Tr;

        if (norm is "en" or "en-us" or "en-gb" or "english")
            return AppLanguage.En;

        return ResolveDefaultLanguage(uiCultureOverride);
    }

    public static string ToLanguageCode(AppLanguage lang) =>
        lang == AppLanguage.En ? "en" : "tr";

    public static AppLanguage LoadSavedLanguage(string? pathOverride = null, CultureInfo? uiCultureOverride = null)
    {
        string path = string.IsNullOrWhiteSpace(pathOverride) ? DefaultPreferencePath : pathOverride;
        if (!File.Exists(path))
            return ResolveDefaultLanguage(uiCultureOverride);

        try
        {
            string raw = File.ReadAllText(path);
            var state = JsonSerializer.Deserialize<LanguagePreferenceState>(raw, JsonOptions);
            return ParseLanguageCode(state?.Language, uiCultureOverride);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("LocalizationService.Load", ex, path);
            return ResolveDefaultLanguage(uiCultureOverride);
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

    public static AppLanguage InitializeFromDisk(string? pathOverride = null, CultureInfo? uiCultureOverride = null)
    {
        var saved = LoadSavedLanguage(pathOverride, uiCultureOverride);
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
