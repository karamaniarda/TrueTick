using Microsoft.Win32;

namespace TrueTick.Services;

public enum ModuleTier
{
    Recommended,
    Optional,
    Maintenance
}

public enum ModuleState
{
    Optimal,
    Improvable,
    NotApplicable
}

public static class StateLabels
{
    public const string Aktif = "Aktif";
    public const string Iyilestirilebilir = "İyileştirilebilir";
    public const string Gerekmez = "Gerekmez";
    public const string Manuel = "Manuel";

    public static readonly IReadOnlySet<string> Allowed = new HashSet<string>(StringComparer.Ordinal)
    {
        Aktif,
        Iyilestirilebilir,
        Gerekmez,
        Manuel
    };
}

public sealed record SettingDiffRow(
    string Label,
    string CurrentValue,
    string TargetValue,
    string SourcePath
);

public sealed record OptimizationModuleStatus(
    string Id,
    string Title,
    string Category,
    string ShortSummary,
    string EngineeringNote,
    ModuleState State,
    string StateLabel,
    bool RequiresAdmin,
    IReadOnlyList<SettingDiffRow> DiffRows,
    IReadOnlyList<string> AffectedItems,
    bool AutoRecommended = true,
    string? ConflictWarning = null,
    ModuleTier Tier = ModuleTier.Recommended,
    string? TradeoffNote = null,
    bool HasBackup = false,
    bool IsDrifted = false,
    string IconGlyph = "\uE9E9",
    bool IsHkcuLocked = false
);

public interface IOptimizationModule
{
    string Id { get; }
    string Title { get; }
    string Category { get; }
    ModuleTier Tier { get; }
    bool RequiresAdmin { get; }
    bool WritesHkcu => false;
    string IconGlyph { get; }

    OptimizationModuleStatus Inspect(HardwareSnapshot hw);

    /// <summary>
    /// Applies the module. When <paramref name="bundleBackup"/> is null, the module saves its own atomic backup
    /// ONLY AFTER at least one system mutation succeeds. When non-null, captured entries are appended to the bundle backup.
    /// </summary>
    OperationResult Apply(
        HardwareSnapshot hw,
        BackupManager backupManager,
        bool isAdmin,
        OptimizationBackup? bundleBackup = null,
        List<string>? proofLines = null);

    /// <summary>
    /// Reverts using the latest saved backup for this module, or falls back to true Windows 11 defaults if no backup exists.
    /// </summary>
    OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin);
}

internal static class ModuleHelpers
{
    public static RegistryKey OpenBaseKey(string hive) =>
        string.Equals(hive, "HKLM", StringComparison.OrdinalIgnoreCase)
            ? RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
            : RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);

    public static int? ReadRegDword(string hive, string subKey, string valueName)
    {
        try
        {
            using var root = OpenBaseKey(hive);
            using var k = root.OpenSubKey(subKey, writable: false);
            object? val = k?.GetValue(valueName);
            return val is null ? null : Convert.ToInt32(val);
        }
        catch { return null; }
    }

    public static string? ReadRegString(string hive, string subKey, string valueName)
    {
        try
        {
            using var root = OpenBaseKey(hive);
            using var k = root.OpenSubKey(subKey, writable: false);
            return k?.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames)?.ToString();
        }
        catch { return null; }
    }

    public static byte[]? ReadRegBinary(string hive, string subKey, string valueName)
    {
        try
        {
            using var root = OpenBaseKey(hive);
            using var k = root.OpenSubKey(subKey, writable: false);
            return k?.GetValue(valueName) as byte[];
        }
        catch { return null; }
    }

    public static bool ValueExists(string hive, string subKey, string valueName)
    {
        try
        {
            using var root = OpenBaseKey(hive);
            using var k = root.OpenSubKey(subKey, writable: false);
            return k?.GetValue(valueName) is not null;
        }
        catch { return false; }
    }

    public static void WriteRegDword(string hive, string subKey, string valueName, int value)
    {
        using var root = OpenBaseKey(hive);
        using var k = root.CreateSubKey(subKey, writable: true)
            ?? throw new UnauthorizedAccessException($@"Kayıt anahtarı açılamadı: {hive}\{subKey}");
        k.SetValue(valueName, value, RegistryValueKind.DWord);
    }

    public static void WriteRegString(string hive, string subKey, string valueName, string value)
    {
        using var root = OpenBaseKey(hive);
        using var k = root.CreateSubKey(subKey, writable: true)
            ?? throw new UnauthorizedAccessException($@"Kayıt anahtarı açılamadı: {hive}\{subKey}");
        k.SetValue(valueName, value, RegistryValueKind.String);
    }

    public static void WriteRegBinary(string hive, string subKey, string valueName, byte[] value)
    {
        using var root = OpenBaseKey(hive);
        using var k = root.CreateSubKey(subKey, writable: true)
            ?? throw new UnauthorizedAccessException($@"Kayıt anahtarı açılamadı: {hive}\{subKey}");
        k.SetValue(valueName, value, RegistryValueKind.Binary);
    }

    public static void DeleteRegValue(string hive, string subKey, string valueName)
    {
        using var root = OpenBaseKey(hive);
        using var k = root.OpenSubKey(subKey, writable: true);
        k?.DeleteValue(valueName, throwOnMissingValue: false);
    }

    public static string? ResolveActivePowerScheme(HardwareSnapshot hw)
    {
        string? native = PowerNative.GetActiveSchemeGuidString();
        if (BackupManager.IsValidGuid(native)) return native;
        return BackupManager.IsValidGuid(hw.ActivePowerSchemeGuid) ? hw.ActivePowerSchemeGuid : null;
    }

    public static int? ReadPowerAc(string? schemeGuid, Guid subGroup, Guid setting)
    {
        if (BackupManager.IsValidGuid(schemeGuid) && Guid.TryParse(schemeGuid, out var sc))
        {
            if (PowerNative.TryReadAcValueIndex(sc, subGroup, setting, out int val, out uint err))
                return val;
            if (PowerNative.IsUnsupportedPowerSettingError(err))
                return null;
        }

        if (PowerNative.TryGetActiveScheme(out var activeScheme))
        {
            if (PowerNative.TryReadAcValueIndex(activeScheme, subGroup, setting, out int activeVal, out uint activeErr))
                return activeVal;
            if (PowerNative.IsUnsupportedPowerSettingError(activeErr))
                return null;
        }

        if (!string.IsNullOrWhiteSpace(schemeGuid))
            return OptimizationEngine.ReadPowerCfgAcIndex(schemeGuid, subGroup.ToString("D"), setting.ToString("D"));

        return null;
    }

    public static bool WritePowerAc(string schemeGuid, Guid subGroup, Guid setting, int targetValue)
    {
        if (PowerNative.TryWriteAndActivateAcValue(
                schemeGuid, subGroup.ToString("D"), setting.ToString("D"),
                targetValue, reactivateIfActive: false, out _))
            return true;

        var (rc, _) = BackupManager.RunPowerCfg($"/setacvalueindex {schemeGuid} {subGroup:D} {setting:D} {targetValue}");
        return rc == 0;
    }

    public static void ReactivatePowerScheme(string schemeGuid)
    {
        if (Guid.TryParse(schemeGuid, out var sc) && PowerNative.TryApplyScheme(sc, out _))
            return;
        BackupManager.RunPowerCfg($"/setactive {schemeGuid}");
    }

    public static string T(string tr, string en) => LocalizationService.IsEnglish ? en : tr;

    public static OperationResult? RequireAdmin(bool isAdmin, string title, string? moduleId = null)
    {
        if (isAdmin) return null;
        string displayTitle = !string.IsNullOrWhiteSpace(moduleId)
            ? ModuleLocalization.TranslateModuleTitle(moduleId, title)
            : title;
        return new OperationResult(
            false,
            Strings.EngineModuleAdminRequiredFormat(displayTitle),
            RequiresElevation: true);
    }

    public static OperationResult FromUnauthorizedAccess(bool isAdmin, Exception? ex = null, string? context = null)
    {
        if (!isAdmin)
            return new OperationResult(false, Strings.BackupAccessDeniedAdmin, RequiresElevation: true);

        if (ex is not null)
            DiagnosticLog.Warn(context ?? "ModuleHelpers.UnauthorizedAccessAsAdmin", ex);

        return new OperationResult(false, Strings.AccessDeniedAlreadyAdmin, RequiresElevation: false);
    }

    public static OperationResult? TryRevertFromBackup(
        string moduleId,
        BackupManager backupManager,
        bool isAdmin,
        bool? isCrossAccountElevation = null)
    {
        var saved = backupManager.BuildConsolidatedOldestForModule(moduleId, out _);
        if (saved is not null)
            return backupManager.RestoreBackup(
                saved,
                isAdmin,
                isCrossAccountElevation ?? ElevationGuard.Current.IsCrossAccountElevation);
        return null;
    }

    public static void CommitBackupIfStandalone(
        OptimizationBackup staged,
        BackupManager backupManager,
        OptimizationBackup? bundleBackup,
        out string? savedPath)
    {
        savedPath = null;
        if (staged.TotalEntryCount == 0) return;

        if (bundleBackup is not null)
        {
            bundleBackup.RegistryEntries.AddRange(staged.RegistryEntries);
            bundleBackup.PowerCfgEntries.AddRange(staged.PowerCfgEntries);
            bundleBackup.ServiceEntries.AddRange(staged.ServiceEntries);
            bundleBackup.ScheduledTaskEntries.AddRange(staged.ScheduledTaskEntries);
            bundleBackup.JsonFileEntries.AddRange(staged.JsonFileEntries);
            bundleBackup.DisplayModeEntries.AddRange(staged.DisplayModeEntries);
            if (staged.RequiresAdmin) bundleBackup.RequiresAdmin = true;
        }
        else
        {
            savedPath = backupManager.SaveBackup(staged);
        }
    }
}
