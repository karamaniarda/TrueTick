using System.IO;

namespace TrueTick.Services.Modules;

/// <summary>
/// Maintenance #1: Broken Third-Party Tweak Repair (with full backup)
/// Repairs obsolete IoPageLockLimit=1, Mouse/KeyboardDataQueueSize < 100, broken GameDVR_DXGIHonorFSEWindowsCompatible=1,
/// and aggressive NetworkThrottlingIndex=0xFFFFFFFF.
/// </summary>
public sealed class BrokenTweakRepairModule : IOptimizationModule
{
    public const string ModuleId = "broken_tweak_repair";

    private const string MemMgmtKey = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";
    private const string MouClassKey = @"SYSTEM\CurrentControlSet\Services\mouclass\Parameters";
    private const string KbdClassKey = @"SYSTEM\CurrentControlSet\Services\kbdclass\Parameters";
    private const string GameConfigStoreKey = @"System\GameConfigStore";
    private const string SystemProfileKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";

    public string Id => ModuleId;
    public string Title => "Bozuk Ayar Onarımı";
    public string Category => "Bakım";
    public ModuleTier Tier => ModuleTier.Maintenance;
    public bool RequiresAdmin => true;
    public bool WritesHkcu => true;
    public string IconGlyph => "\uE90F";

    internal static (bool IoBad, bool MouBad, bool KbdBad, bool FseBad, bool NetThrottleBad, int IssueCount) EvaluateBrokenTweaks(
        int? ioLock,
        int? mouQ,
        int? kbdQ,
        int? fseBroken,
        int? netThrottle)
    {
        bool ioBad = ioLock.HasValue && ioLock.Value == 1;
        bool mouBad = mouQ.HasValue && mouQ.Value < 100;
        bool kbdBad = kbdQ.HasValue && kbdQ.Value < 100;
        bool fseBad = fseBroken == 1;
        bool netThrottleBad = netThrottle.HasValue && netThrottle.Value == unchecked((int)0xFFFFFFFF);
        int count = (ioBad ? 1 : 0) + (mouBad ? 1 : 0) + (kbdBad ? 1 : 0) + (fseBad ? 1 : 0) + (netThrottleBad ? 1 : 0);
        return (ioBad, mouBad, kbdBad, fseBad, netThrottleBad, count);
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        int? ioLock = ModuleHelpers.ReadRegDword("HKLM", MemMgmtKey, "IoPageLockLimit");
        int? mouQ = ModuleHelpers.ReadRegDword("HKLM", MouClassKey, "MouseDataQueueSize");
        int? kbdQ = ModuleHelpers.ReadRegDword("HKLM", KbdClassKey, "KeyboardDataQueueSize");
        int? fseBroken = ModuleHelpers.ReadRegDword("HKCU", GameConfigStoreKey, "GameDVR_DXGIHonorFSEWindowsCompatible");
        int? netThrottle = ModuleHelpers.ReadRegDword("HKLM", SystemProfileKey, "NetworkThrottlingIndex");

        var (ioBad, mouBad, kbdBad, fseBad, netThrottleBad, issueCount) =
            EvaluateBrokenTweaks(ioLock, mouQ, kbdQ, fseBroken, netThrottle);

        var rows = new List<SettingDiffRow>
        {
            new("IoPageLockLimit", ioLock?.ToString() ?? "(Yok — temiz)", ioBad ? "(Silinecek)" : "Temiz", $@"HKLM\{MemMgmtKey}"),
            new("MouseDataQueueSize", mouQ?.ToString() ?? "Varsayılan (100)", mouBad ? "100 (Güvenli)" : "Temiz", $@"HKLM\{MouClassKey}"),
            new("KeyboardDataQueueSize", kbdQ?.ToString() ?? "Varsayılan (100)", kbdBad ? "100 (Güvenli)" : "Temiz", $@"HKLM\{KbdClassKey}"),
            new("GameDVR_DXGIHonorFSE...", fseBroken?.ToString() ?? "0 / Yok", fseBad ? "0 (Temiz)" : "Temiz", $@"HKCU\{GameConfigStoreKey}"),
            new("NetworkThrottlingIndex", netThrottleBad ? "0xFFFFFFFF (Bozuk)" : (netThrottle?.ToString() ?? "Varsayılan (10)"), netThrottleBad ? "10 (Varsayılan)" : "Temiz", $@"HKLM\{SystemProfileKey}")
        };

        bool optimal = issueCount == 0;

        return new OptimizationModuleStatus(
            Id: Id, Title: Title, Category: Category,
            ShortSummary: optimal
                ? "Sistemde bozuk veya zararlı eski kayıt bulunamadı."
                : $"{issueCount} bozuk eski sistem ayarı yedekle onarılmaya hazır.",
            EngineeringNote: "Üçüncü parti performans betiklerinden kalan ve modern Windows 11'de takılma veya girdi kaybına yol açan bozuk kayıtları yedek alarak temizler. Eski ve modern Windows'ta işlevsiz olan IoPageLockLimit=1, 100 altı fare/klavye kuyruğu, bozuk tam ekran uyumluluk bayrağı ve NetworkThrottlingIndex=0xFFFFFFFF değerlerini güvenli varsayılanlara döndürür.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
            RequiresAdmin: true, DiffRows: rows, AffectedItems: Array.Empty<string>(),
            AutoRecommended: false, Tier: Tier,
            TradeoffNote: "Bakım modülüdür; otomatik önerilenler paketine dahil edilmez.",
            IconGlyph: IconGlyph);
    }

    public OperationResult Apply(
        HardwareSnapshot hw, BackupManager backupManager, bool isAdmin,
        OptimizationBackup? bundleBackup = null, List<string>? proofLines = null)
    {
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        int? ioLock = ModuleHelpers.ReadRegDword("HKLM", MemMgmtKey, "IoPageLockLimit");
        int? mouQ = ModuleHelpers.ReadRegDword("HKLM", MouClassKey, "MouseDataQueueSize");
        int? kbdQ = ModuleHelpers.ReadRegDword("HKLM", KbdClassKey, "KeyboardDataQueueSize");
        int? fseBroken = ModuleHelpers.ReadRegDword("HKCU", GameConfigStoreKey, "GameDVR_DXGIHonorFSEWindowsCompatible");
        int? netThrottle = ModuleHelpers.ReadRegDword("HKLM", SystemProfileKey, "NetworkThrottlingIndex");

        var staged = new OptimizationBackup { ModuleId = Id, ModuleTitle = Title, RequiresAdmin = true };
        int fixedCount = 0;

        try
        {
            if (ioLock == 1)
            {
                var cap = BackupManager.CaptureRegistryValue("HKLM", MemMgmtKey, "IoPageLockLimit", false, Id);
                ModuleHelpers.DeleteRegValue("HKLM", MemMgmtKey, "IoPageLockLimit");
                staged.RegistryEntries.Add(cap);
                fixedCount++;
            }
            if (mouQ.HasValue && mouQ.Value < 100)
            {
                var cap = BackupManager.CaptureRegistryValue("HKLM", MouClassKey, "MouseDataQueueSize", false, Id);
                ModuleHelpers.WriteRegDword("HKLM", MouClassKey, "MouseDataQueueSize", 100);
                staged.RegistryEntries.Add(cap);
                fixedCount++;
            }
            if (kbdQ.HasValue && kbdQ.Value < 100)
            {
                var cap = BackupManager.CaptureRegistryValue("HKLM", KbdClassKey, "KeyboardDataQueueSize", false, Id);
                ModuleHelpers.WriteRegDword("HKLM", KbdClassKey, "KeyboardDataQueueSize", 100);
                staged.RegistryEntries.Add(cap);
                fixedCount++;
            }
            if (fseBroken == 1)
            {
                var cap = BackupManager.CaptureRegistryValue("HKCU", GameConfigStoreKey, "GameDVR_DXGIHonorFSEWindowsCompatible", false, Id);
                ModuleHelpers.WriteRegDword("HKCU", GameConfigStoreKey, "GameDVR_DXGIHonorFSEWindowsCompatible", 0);
                staged.RegistryEntries.Add(cap);
                fixedCount++;
            }
            if (netThrottle.HasValue && netThrottle.Value == unchecked((int)0xFFFFFFFF))
            {
                var cap = BackupManager.CaptureRegistryValue("HKLM", SystemProfileKey, "NetworkThrottlingIndex", false, Id);
                ModuleHelpers.WriteRegDword("HKLM", SystemProfileKey, "NetworkThrottlingIndex", 10);
                staged.RegistryEntries.Add(cap);
                fixedCount++;
            }

            if (fixedCount == 0)
                return new OperationResult(true, ModuleHelpers.T("Onarılacak bozuk eski tweak bulunamadı.", "No broken legacy tweaks found to repair."));

            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add(ModuleHelpers.T(
                $"Bozuk Tweak Onarımı: {fixedCount} zararlı kayıt temizlendi/onarıldı",
                $"Broken Tweak Repair: {fixedCount} harmful entry/entries repaired"));
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    $"{fixedCount} bozuk eski tweak yedeklenerek onarıldı.",
                    $"{fixedCount} broken legacy tweak(s) backed up and repaired."),
                BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "BrokenTweakRepairModule.Apply") with { BackupFilePath = partialSaved };
        }
        catch (Exception ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return new OperationResult(
                false,
                ModuleHelpers.T($"Onarım hatası: {ex.Message}", $"Repair error: {ex.Message}"),
                BackupFilePath: partialSaved);
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        return new OperationResult(false, ModuleHelpers.T("Bu bakım işlemi için kayıtlı yedek bulunamadı.", "No saved backup was found for this maintenance action."));
    }
}

public enum TempCleanupCategoryId
{
    UserTemp,
    CrashDumps,
    WerReports,
    SystemTemp,
    KernelCrashDumps
}

public sealed record TempCleanupCategorySnapshot(
    TempCleanupCategoryId Id,
    string Title,
    string Description,
    bool DefaultChecked,
    bool RequiresAdmin,
    bool IsLockedByPrivilege,
    string? LockReason,
    string? WarningNote,
    int FileCount,
    long TotalBytes,
    int LockedCount,
    bool IsTruncated,
    bool IsScanned = true
)
{
    public double TotalMb => Math.Round(TotalBytes / (1024.0 * 1024.0), 1);
}

/// <summary>
/// Maintenance #2: Safe 5-Category Temp & CrashDump Cleanup (On-Demand — 0 ms startup impact).
/// STRICTLY excludes Prefetch, SoftwareDistribution, Delivery Optimization, thumbcache, CBS.log,
/// GPU shader caches (DXCache/GLCache/NV_Cache/D3DSCache/ShaderCache), .net self-extract,
/// active NVIDIA capture buffers, AppContext.BaseDirectory, and symlinks/junctions.
/// </summary>
public sealed class SafeTempCleanupModule : IOptimizationModule
{
    public const string ModuleId = "safe_temp_cleanup";

    // STRICT BLACKLIST — shader caches, Windows Update/Prefetch/CBS/thumbcache, .NET single-file & NVIDIA capture buffers are NEVER deleted!
    private static readonly string[] ExcludedPathSegments =
    {
        @"NVIDIA\DXCache",
        @"NVIDIA\GLCache",
        @"NVIDIA\NV_Cache",
        @"AMD\DxCache",
        @"AMD\GLCache",
        @"D3DSCache",
        @"ShaderCache",
        @"\.net\",
        @"\Prefetch\",
        @"\SoftwareDistribution\",
        @"\DeliveryOptimization\",
        @"\thumbcache",
        @"\Logs\CBS\",
        @"CBS.log",
        @"\Temp\Highlights\",
        @"\Temp\NVIDIA\",
        @"\Temp\NVIDIA Corporation\",
        @"\Temp\NvCamera\",
        @"\Temp\NvContainer\",
        @"\Temp\NvApp\",
        @"\Temp\ShadowPlay\"
    };

    private static readonly string[] ProtectedTempTopDirPrefixes =
    {
        "Highlights",
        "NVIDIA",
        "NvCamera",
        "NvContainer",
        "NvApp",
        "ShadowPlay"
    };

    internal const int DefaultInspectMaxFileBudget = 25_000;
    internal const int DefaultInspectMaxTimeBudgetMs = 1_200;

    internal sealed record FolderMeasurement(
        int FileCount,
        long TotalBytes,
        int LockedCount,
        bool IsTruncated,
        int VisitedDirectories = 0
    );

    internal static EnumerationOptions CreateSafeEnumerationOptions() => new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint
    };

    private static EnumerationOptions CreateSingleLevelSafeEnumerationOptions() => new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint
    };

    internal static bool IsReparsePointAttributes(FileAttributes attributes)
        => (attributes & FileAttributes.ReparsePoint) != 0;

    internal static bool IsReparsePointPath(string path)
    {
        try
        {
            return IsReparsePointAttributes(File.GetAttributes(path));
        }
        catch
        {
            return true;
        }
    }

    public string Id => ModuleId;
    public string Title => "Geçici Dosya Temizliği";
    public string Category => "Bakım";
    public ModuleTier Tier => ModuleTier.Maintenance;
    public bool RequiresAdmin => false;
    public bool WritesHkcu => true; // Farklı yönetici hesabında yanlış kullanıcının %LOCALAPPDATA%\Temp klasörü silinmez
    public string IconGlyph => "\uE74D";

    internal static bool IsSafeToCleanPath(string fullPath)
        => IsSafeToCleanPath(fullPath, AppContext.BaseDirectory);

    internal static bool IsSafeToCleanPath(string fullPath, string? activeBaseDirectory)
    {
        if (string.IsNullOrWhiteSpace(fullPath)) return false;
        string normalized = fullPath.Replace('/', '\\');
        string normWithTrailing = normalized.TrimEnd('\\') + "\\";

        foreach (string seg in ExcludedPathSegments)
        {
            if (normWithTrailing.Contains(seg, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        // Dar kapsamlı NVIDIA geçici kayıt koruması: herhangi bir Temp kökünün 1. düzey çocuk klasörü
        int tempIdx = normWithTrailing.IndexOf(@"\Temp\", StringComparison.OrdinalIgnoreCase);
        if (tempIdx < 0)
            tempIdx = normWithTrailing.IndexOf(@"\Tmp\", StringComparison.OrdinalIgnoreCase);
        if (tempIdx >= 0)
        {
            int slashAfterTemp = normWithTrailing.IndexOf('\\', tempIdx + 1);
            int childStart = slashAfterTemp + 1;
            int childEnd = childStart < normWithTrailing.Length ? normWithTrailing.IndexOf('\\', childStart) : -1;
            if (childEnd > childStart)
            {
                ReadOnlySpan<char> topChild = normWithTrailing.AsSpan(childStart, childEnd - childStart);
                foreach (string prefix in ProtectedTempTopDirPrefixes)
                {
                    if (topChild.StartsWith(prefix.AsSpan(), StringComparison.OrdinalIgnoreCase))
                        return false;
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(activeBaseDirectory))
        {
            string normBase = activeBaseDirectory.Replace('/', '\\').TrimEnd('\\') + "\\";
            if (normWithTrailing.StartsWith(normBase, StringComparison.OrdinalIgnoreCase)
                || normBase.StartsWith(normWithTrailing, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Strict safety validator for Path.GetTempPath() / user TEMP environment overrides.
    /// Rejects drive roots (C:\), UNC paths, ReparsePoints, %USERPROFILE%, %WINDIR%, %ProgramFiles*,
    /// %ProgramData%, and arbitrary non-Temp directories (e.g. D:\Games).
    /// </summary>
    internal static bool IsValidUserTempRoot(
        string? candidatePath,
        string? userProfile = null,
        string? windowsDir = null,
        string? programFiles = null,
        string? programFilesX86 = null,
        string? programData = null,
        Func<string, bool>? isReparsePointOverride = null,
        Func<string, bool>? directoryExistsOverride = null)
    {
        if (string.IsNullOrWhiteSpace(candidatePath))
            return false;

        string trimmed = candidatePath.Trim();
        if (trimmed.StartsWith(@"\\", StringComparison.Ordinal) || trimmed.StartsWith("//", StringComparison.Ordinal))
            return false;

        string full;
        try
        {
            if (!Path.IsPathRooted(trimmed))
                return false;
            full = Path.GetFullPath(trimmed).TrimEnd('\\', '/');
        }
        catch
        {
            return false;
        }

        // Reject drive roots like "C:" or "C:\"
        string? root = Path.GetPathRoot(full)?.TrimEnd('\\', '/');
        if (string.IsNullOrWhiteSpace(root) || string.Equals(full, root, StringComparison.OrdinalIgnoreCase))
            return false;

        string leaf = Path.GetFileName(full);
        if (!string.Equals(leaf, "Temp", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(leaf, "Tmp", StringComparison.OrdinalIgnoreCase))
            return false;

        static string NormDir(string? p)
        {
            if (string.IsNullOrWhiteSpace(p)) return string.Empty;
            try { return Path.GetFullPath(p.Trim()).TrimEnd('\\', '/'); }
            catch { return p.Trim().TrimEnd('\\', '/'); }
        }

        string normUser = NormDir(userProfile ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        string normWin = NormDir(windowsDir ?? Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        string normPf = NormDir(programFiles ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
        string normPf86 = NormDir(programFilesX86 ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
        string normProgData = NormDir(programData ?? Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));

        bool IsSameOrUnder(string path, string dir)
        {
            if (string.IsNullOrEmpty(dir)) return false;
            return string.Equals(path, dir, StringComparison.OrdinalIgnoreCase)
                || path.StartsWith(dir + "\\", StringComparison.OrdinalIgnoreCase);
        }

        // Must never equal %USERPROFILE% or live inside %WINDIR%, %ProgramFiles*, %ProgramData%
        if (!string.IsNullOrEmpty(normUser) && string.Equals(full, normUser, StringComparison.OrdinalIgnoreCase))
            return false;
        if (IsSameOrUnder(full, normWin) || IsSameOrUnder(full, normPf) || IsSameOrUnder(full, normPf86) || IsSameOrUnder(full, normProgData))
            return false;

        // Also reject if candidate is an ancestor of any protected directory
        if ((!string.IsNullOrEmpty(normUser) && normUser.StartsWith(full + "\\", StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrEmpty(normWin) && normWin.StartsWith(full + "\\", StringComparison.OrdinalIgnoreCase)))
            return false;

        var dirExists = directoryExistsOverride ?? Directory.Exists;
        if (!dirExists(full))
            return false;

        var isReparse = isReparsePointOverride ?? IsReparsePointPath;
        if (isReparse(full))
            return false;

        return IsSafeToCleanPath(full);
    }

    internal static IReadOnlyList<string> ResolveUserTempRoots(
        string? localAppDataOverride = null,
        string? envTempOverride = null,
        string? userProfileOverride = null,
        Func<string, bool>? isReparsePointOverride = null,
        Func<string, bool>? directoryExistsOverride = null)
    {
        var roots = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAdd(string? p)
        {
            if (!IsValidUserTempRoot(
                    p,
                    userProfile: userProfileOverride,
                    isReparsePointOverride: isReparsePointOverride,
                    directoryExistsOverride: directoryExistsOverride))
            {
                return;
            }
            string norm = Path.GetFullPath(p!.Trim()).TrimEnd('\\', '/');
            if (seen.Add(norm))
                roots.Add(norm);
        }

        string localApp = localAppDataOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localApp))
            TryAdd(Path.Combine(localApp, "Temp"));

        string envTemp = envTempOverride ?? Path.GetTempPath();
        TryAdd(envTemp);

        return roots;
    }

    private static readonly object LockedFilesSync = new();
    private static readonly HashSet<string> SessionLockedFiles = new(StringComparer.OrdinalIgnoreCase);

    private static readonly object InspectionCacheSync = new();
    private static (string TempDir, string CrashDir, FolderMeasurement TempMeas, FolderMeasurement CrashMeas)? _cachedInspection;
    private static IReadOnlyList<TempCleanupCategorySnapshot>? _cachedCategories;

    public static void InvalidateInspectionCache()
    {
        lock (InspectionCacheSync)
        {
            _cachedInspection = null;
            _cachedCategories = null;
        }
    }

    public static IReadOnlyList<TempCleanupCategorySnapshot>? GetCachedCategories()
    {
        lock (InspectionCacheSync)
            return _cachedCategories;
    }

    /// <summary>
    /// Startup-safe inspection used by OptimizationEngine.InspectAll: performs ZERO filesystem traversal
    /// unless a cached on-demand scan already exists.
    /// </summary>
    internal OptimizationModuleStatus InspectDeferredOrCached()
    {
        lock (InspectionCacheSync)
        {
            if (_cachedInspection is { } cached)
                return BuildStatusFromMeasurements(cached.TempMeas, cached.CrashMeas);
        }

        var rows = new List<SettingDiffRow>
        {
            new("Kullanıcı Geçici Dosyaları", "Bakım sekmesinde taranır", "İsteğe bağlı temizle", @"%LOCALAPPDATA%\Temp"),
            new("Uygulama Çökme Dökümleri", "Bakım sekmesinde taranır", "İsteğe bağlı temizle", @"%LOCALAPPDATA%\CrashDumps"),
            new("Windows Hata Raporları (WER)", "Bakım sekmesinde taranır", "İsteğe bağlı temizle", @"%LOCALAPPDATA%\Microsoft\Windows\WER"),
            new("Sistem Geçici Dosyaları", "Bakım sekmesinde taranır (Admin)", "İsteğe bağlı temizle", @"%WINDIR%\Temp"),
            new("Çekirdek Çökme Dökümleri", "Varsayılan işaretsiz (Admin)", "Yalnız kullanıcı seçerse", @"%WINDIR%\Minidump")
        };

        return new OptimizationModuleStatus(
            Id: Id,
            Title: Title,
            Category: Category,
            ShortSummary: "Bakım sekmesi açıldığında 5 kategori taranır (açılışta disk taraması yapılmaz).",
            EngineeringNote: "Oyun gölgelendirici (shader) önbelleklerine, Prefetch, Windows Update, thumbcache, CBS.log ve aktif NVIDIA kayıt klasörlerine dokunmadan 5 şeffaf geçici dosya kategorisini temizler. Açılışta dosya sistemi taraması yapmaz; yalnızca Bakım sekmesinde isteğe bağlı taranır.",
            State: ModuleState.Optimal,
            StateLabel: StateLabels.Aktif,
            RequiresAdmin: false,
            DiffRows: rows,
            AffectedItems: Array.Empty<string>(),
            AutoRecommended: false,
            Tier: Tier,
            TradeoffNote: "Bakım modülüdür (geri alınmaz, geçici dosyalar kalıcı silinir); shader önbellekleri, Prefetch, Windows Update ve kullanımdaki dosyalar korunur.",
            IconGlyph: IconGlyph);
    }

    private static FolderMeasurement SumMeasurements(IEnumerable<FolderMeasurement> list)
    {
        int files = 0, locked = 0, dirs = 0;
        long bytes = 0;
        bool trunc = false;
        foreach (var m in list)
        {
            files += m.FileCount;
            bytes += m.TotalBytes;
            locked += m.LockedCount;
            dirs += m.VisitedDirectories;
            if (m.IsTruncated) trunc = true;
        }
        return new FolderMeasurement(files, bytes, locked, trunc, dirs);
    }

    private static FolderMeasurement MeasureSingleFileSafe(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath) || IsReparsePointPath(filePath))
            return new FolderMeasurement(0, 0, 0, false, 0);

        if (IsMarkedSessionLocked(filePath))
            return new FolderMeasurement(0, 0, 1, false, 0);

        try
        {
            var fi = new FileInfo(filePath);
            return new FolderMeasurement(1, fi.Length, 0, false, 0);
        }
        catch
        {
            return new FolderMeasurement(0, 0, 0, false, 0);
        }
    }

    public static Task<IReadOnlyList<TempCleanupCategorySnapshot>> ScanCategoriesAsync(
        bool isAdmin,
        bool isCrossAccountElevation,
        CancellationToken cancellationToken = default)
        => Task.Run(() => ScanCategories(isAdmin, isCrossAccountElevation), cancellationToken);

    /// <summary>
    /// Sıfır disk taramasıyla 5 şeffaf temizlik kategorisinin taranmamış önizleme satırlarını döndürür.
    /// </summary>
    public static IReadOnlyList<TempCleanupCategorySnapshot> BuildUnscannedCategories(
        bool isAdmin,
        bool isCrossAccountElevation)
    {
        bool en = LocalizationService.IsEnglish;
        string adminLockMsg = en ? "Administrator required" : "Yönetici gerekir";
        string crossAccountLockMsg = Strings.CrossAccountHkcuLockReason;

        return new List<TempCleanupCategorySnapshot>
        {
            new(
                TempCleanupCategoryId.UserTemp,
                en ? "User Temporary Files" : "Kullanıcı Geçici Dosyaları",
                en ? "%LOCALAPPDATA%\\Temp and validated user %TEMP% (excludes shaders & active captures)" : "%LOCALAPPDATA%\\Temp ve doğrulanmış kullanıcı %TEMP% (shader ve kayıtlar korunur)",
                DefaultChecked: !isCrossAccountElevation,
                RequiresAdmin: false,
                IsLockedByPrivilege: isCrossAccountElevation,
                LockReason: isCrossAccountElevation ? crossAccountLockMsg : null,
                WarningNote: null,
                FileCount: 0, TotalBytes: 0, LockedCount: 0, IsTruncated: false, IsScanned: false),
            new(
                TempCleanupCategoryId.CrashDumps,
                en ? "Application Crash Dumps" : "Uygulama Çökme Dökümleri",
                @"%LOCALAPPDATA%\CrashDumps",
                DefaultChecked: !isCrossAccountElevation,
                RequiresAdmin: false,
                IsLockedByPrivilege: isCrossAccountElevation,
                LockReason: isCrossAccountElevation ? crossAccountLockMsg : null,
                WarningNote: null,
                FileCount: 0, TotalBytes: 0, LockedCount: 0, IsTruncated: false, IsScanned: false),
            new(
                TempCleanupCategoryId.WerReports,
                en ? "Windows Error Reports (WER)" : "Windows Hata Raporları (WER)",
                isAdmin
                    ? (en ? "User WER and System WER archives" : "Kullanıcı WER ve Sistem ProgramData WER arşivleri")
                    : (en ? "User WER archives (System WER requires Admin)" : "Kullanıcı WER arşivleri (Sistem WER için Yönetici gerekir)"),
                DefaultChecked: !isCrossAccountElevation || isAdmin,
                RequiresAdmin: false,
                IsLockedByPrivilege: isCrossAccountElevation && !isAdmin,
                LockReason: (isCrossAccountElevation && !isAdmin) ? crossAccountLockMsg : null,
                WarningNote: null,
                FileCount: 0, TotalBytes: 0, LockedCount: 0, IsTruncated: false, IsScanned: false),
            new(
                TempCleanupCategoryId.SystemTemp,
                en ? "System Temporary Files" : "Sistem Geçici Dosyaları",
                @"%WINDIR%\Temp",
                DefaultChecked: isAdmin,
                RequiresAdmin: true,
                IsLockedByPrivilege: !isAdmin,
                LockReason: !isAdmin ? adminLockMsg : null,
                WarningNote: null,
                FileCount: 0, TotalBytes: 0, LockedCount: 0, IsTruncated: false, IsScanned: false),
            new(
                TempCleanupCategoryId.KernelCrashDumps,
                en ? "Kernel Crash Dumps (BSOD)" : "Çekirdek Çökme Dökümleri",
                @"%WINDIR%\MEMORY.DMP • %WINDIR%\Minidump",
                DefaultChecked: false,
                RequiresAdmin: true,
                IsLockedByPrivilege: !isAdmin,
                LockReason: !isAdmin ? adminLockMsg : null,
                WarningNote: en
                    ? "Deleting removes BSOD crash dump evidence used by Event & Crash diagnostics."
                    : "Silinirse Olay Günlüğü / Çökme Taraması için mavi ekran döküm kanıtı kaldırılır.",
                FileCount: 0, TotalBytes: 0, LockedCount: 0, IsTruncated: false, IsScanned: false)
        };
    }

    public static IReadOnlyList<TempCleanupCategorySnapshot> ScanCategories(
        bool isAdmin,
        bool isCrossAccountElevation)
    {
        bool en = LocalizationService.IsEnglish;
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string progData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

        string adminLockMsg = en ? "Administrator required" : "Yönetici gerekir";
        string crossAccountLockMsg = Strings.CrossAccountHkcuLockReason;

        // 1. User Temp (%LOCALAPPDATA%\Temp + deduplicated validated Path.GetTempPath())
        FolderMeasurement userTempMeas;
        if (isCrossAccountElevation)
        {
            userTempMeas = new FolderMeasurement(0, 0, 0, false, 0);
        }
        else
        {
            var userTempRoots = ResolveUserTempRoots();
            userTempMeas = SumMeasurements(userTempRoots.Select(r => MeasureFolderWithBudget(r)));
        }

        // 2. App CrashDumps (%LOCALAPPDATA%\CrashDumps)
        string crashDir = Path.Combine(localApp, "CrashDumps");
        var crashMeas = isCrossAccountElevation
            ? new FolderMeasurement(0, 0, 0, false, 0)
            : MeasureFolderWithBudget(crashDir);

        // 3. Windows Error Reporting (User WER + System ProgramData WER when Admin)
        var werMeasurements = new List<FolderMeasurement>();
        if (!isCrossAccountElevation)
            werMeasurements.Add(MeasureFolderWithBudget(Path.Combine(localApp, "Microsoft", "Windows", "WER")));
        if (isAdmin)
        {
            string sysWerBase = Path.Combine(progData, "Microsoft", "Windows", "WER");
            foreach (string sub in new[] { "ReportArchive", "ReportQueue", "Temp" })
                werMeasurements.Add(MeasureFolderWithBudget(Path.Combine(sysWerBase, sub)));
        }
        var werMeas = SumMeasurements(werMeasurements);

        // 4. System Temp (%WINDIR%\Temp — Admin only)
        var sysTempMeas = isAdmin
            ? MeasureFolderWithBudget(Path.Combine(winDir, "Temp"))
            : new FolderMeasurement(0, 0, 0, false, 0);

        // 5. Kernel Crash Dumps (%WINDIR%\MEMORY.DMP + %WINDIR%\Minidump — Admin only, UNCHECKED by default)
        FolderMeasurement kernelDumpMeas;
        if (isAdmin)
        {
            var memDmp = MeasureSingleFileSafe(Path.Combine(winDir, "MEMORY.DMP"));
            var minidump = MeasureFolderWithBudget(Path.Combine(winDir, "Minidump"));
            kernelDumpMeas = SumMeasurements(new[] { memDmp, minidump });
        }
        else
        {
            kernelDumpMeas = new FolderMeasurement(0, 0, 0, false, 0);
        }

        var list = new List<TempCleanupCategorySnapshot>
        {
            new(
                TempCleanupCategoryId.UserTemp,
                en ? "User Temporary Files" : "Kullanıcı Geçici Dosyaları",
                en ? "%LOCALAPPDATA%\\Temp and validated user %TEMP% (excludes shaders & active captures)" : "%LOCALAPPDATA%\\Temp ve doğrulanmış kullanıcı %TEMP% (shader ve kayıtlar korunur)",
                DefaultChecked: !isCrossAccountElevation,
                RequiresAdmin: false,
                IsLockedByPrivilege: isCrossAccountElevation,
                LockReason: isCrossAccountElevation ? crossAccountLockMsg : null,
                WarningNote: null,
                userTempMeas.FileCount, userTempMeas.TotalBytes, userTempMeas.LockedCount, userTempMeas.IsTruncated),
            new(
                TempCleanupCategoryId.CrashDumps,
                en ? "Application Crash Dumps" : "Uygulama Çökme Dökümleri",
                @"%LOCALAPPDATA%\CrashDumps",
                DefaultChecked: !isCrossAccountElevation,
                RequiresAdmin: false,
                IsLockedByPrivilege: isCrossAccountElevation,
                LockReason: isCrossAccountElevation ? crossAccountLockMsg : null,
                WarningNote: null,
                crashMeas.FileCount, crashMeas.TotalBytes, crashMeas.LockedCount, crashMeas.IsTruncated),
            new(
                TempCleanupCategoryId.WerReports,
                en ? "Windows Error Reports (WER)" : "Windows Hata Raporları (WER)",
                isAdmin
                    ? (en ? "User WER and System WER archives" : "Kullanıcı WER ve Sistem ProgramData WER arşivleri")
                    : (en ? "User WER archives (System WER requires Admin)" : "Kullanıcı WER arşivleri (Sistem WER için Yönetici gerekir)"),
                DefaultChecked: !isCrossAccountElevation || isAdmin,
                RequiresAdmin: false,
                IsLockedByPrivilege: isCrossAccountElevation && !isAdmin,
                LockReason: (isCrossAccountElevation && !isAdmin) ? crossAccountLockMsg : null,
                WarningNote: null,
                werMeas.FileCount, werMeas.TotalBytes, werMeas.LockedCount, werMeas.IsTruncated),
            new(
                TempCleanupCategoryId.SystemTemp,
                en ? "System Temporary Files" : "Sistem Geçici Dosyaları",
                @"%WINDIR%\Temp",
                DefaultChecked: isAdmin,
                RequiresAdmin: true,
                IsLockedByPrivilege: !isAdmin,
                LockReason: !isAdmin ? adminLockMsg : null,
                WarningNote: null,
                sysTempMeas.FileCount, sysTempMeas.TotalBytes, sysTempMeas.LockedCount, sysTempMeas.IsTruncated),
            new(
                TempCleanupCategoryId.KernelCrashDumps,
                en ? "Kernel Crash Dumps (BSOD)" : "Çekirdek Çökme Dökümleri",
                @"%WINDIR%\MEMORY.DMP • %WINDIR%\Minidump",
                DefaultChecked: false,
                RequiresAdmin: true,
                IsLockedByPrivilege: !isAdmin,
                LockReason: !isAdmin ? adminLockMsg : null,
                WarningNote: en
                    ? "Deleting removes BSOD crash dump evidence used by Event & Crash diagnostics."
                    : "Silinirse Olay Günlüğü / Çökme Taraması için mavi ekran döküm kanıtı kaldırılır.",
                kernelDumpMeas.FileCount, kernelDumpMeas.TotalBytes, kernelDumpMeas.LockedCount, kernelDumpMeas.IsTruncated)
        };

        lock (InspectionCacheSync)
        {
            _cachedCategories = list;
        }
        return list;
    }

    public static OperationResult CleanSelectedCategories(
        IReadOnlySet<TempCleanupCategoryId> selectedCategories,
        bool isAdmin,
        bool isCrossAccountElevation,
        List<string>? proofLines = null)
    {
        if (selectedCategories is null || selectedCategories.Count == 0)
        {
            return new OperationResult(
                false,
                ModuleHelpers.T("Temizlenecek en az bir kategori seçin.", "Select at least one category to clean."));
        }

        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string progData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string baseDir = AppContext.BaseDirectory;

        int deletedFiles = 0;
        long freedBytes = 0;

        void CleanSingleFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath) || IsReparsePointPath(filePath) || !IsSafeToCleanPath(filePath, baseDir))
                return;
            try
            {
                long len = new FileInfo(filePath).Length;
                File.Delete(filePath);
                UnmarkSessionLockedFile(filePath);
                deletedFiles++;
                freedBytes += len;
            }
            catch
            {
                RecordSessionLockedFile(filePath);
            }
        }

        void CleanDir(string root)
        {
            var (d, b) = CleanFolderCore(root, baseDir);
            deletedFiles += d;
            freedBytes += b;
        }

        try
        {
            if (selectedCategories.Contains(TempCleanupCategoryId.UserTemp) && !isCrossAccountElevation)
            {
                foreach (string root in ResolveUserTempRoots())
                    CleanDir(root);
            }

            if (selectedCategories.Contains(TempCleanupCategoryId.CrashDumps) && !isCrossAccountElevation)
            {
                CleanDir(Path.Combine(localApp, "CrashDumps"));
            }

            if (selectedCategories.Contains(TempCleanupCategoryId.WerReports))
            {
                if (!isCrossAccountElevation)
                    CleanDir(Path.Combine(localApp, "Microsoft", "Windows", "WER"));
                if (isAdmin)
                {
                    string sysWerBase = Path.Combine(progData, "Microsoft", "Windows", "WER");
                    foreach (string sub in new[] { "ReportArchive", "ReportQueue", "Temp" })
                        CleanDir(Path.Combine(sysWerBase, sub));
                }
            }

            if (selectedCategories.Contains(TempCleanupCategoryId.SystemTemp) && isAdmin)
            {
                CleanDir(Path.Combine(winDir, "Temp"));
            }

            if (selectedCategories.Contains(TempCleanupCategoryId.KernelCrashDumps) && isAdmin)
            {
                CleanSingleFile(Path.Combine(winDir, "MEMORY.DMP"));
                CleanDir(Path.Combine(winDir, "Minidump"));
            }
        }
        finally
        {
            InvalidateInspectionCache();
        }

        double freedMb = Math.Round(freedBytes / (1024.0 * 1024.0), 1);
        proofLines?.Add(ModuleHelpers.T(
            $"Geçici Dosya Temizliği ({selectedCategories.Count} kategori): {deletedFiles} dosya silindi ({freedMb:0.#} MB kazanıldı, shader/Prefetch/WU korundu)",
            $"Temp File Cleanup ({selectedCategories.Count} categories): {deletedFiles} file(s) deleted ({freedMb:0.#} MB freed, shaders/Prefetch/WU preserved)"));
        return new OperationResult(
            true,
            ModuleHelpers.T(
                $"Geçici dosya temizliği tamamlandı: {deletedFiles} dosya ({freedMb:0.#} MB) temizlendi.",
                $"Temp file cleanup completed: {deletedFiles} file(s) ({freedMb:0.#} MB) removed."));
    }

    private static (int DeletedFiles, long FreedBytes) CleanFolderCore(string root, string baseDir)
    {
        int deletedFiles = 0;
        long freedBytes = 0;
        if (string.IsNullOrWhiteSpace(root)
            || !Directory.Exists(root)
            || IsReparsePointPath(root)
            || !IsSafeToCleanPath(root, baseDir))
        {
            return (0, 0);
        }

        try
        {
            var singleLevelOpts = CreateSingleLevelSafeEnumerationOptions();
            var stack = new Stack<DirectoryInfo>();
            var candidateSubDirs = new List<string>();
            stack.Push(new DirectoryInfo(root));

            while (stack.Count > 0)
            {
                var dirInfo = stack.Pop();
                IEnumerable<FileSystemInfo> entries;
                try { entries = dirInfo.EnumerateFileSystemInfos("*", singleLevelOpts); }
                catch { continue; }

                try
                {
                    foreach (var fsi in entries)
                    {
                        FileAttributes attrs;
                        try { attrs = fsi.Attributes; }
                        catch { continue; }

                        if (IsReparsePointAttributes(attrs))
                            continue;

                        string fullPath = fsi.FullName;
                        if (!IsSafeToCleanPath(fullPath, baseDir))
                            continue;

                        if ((attrs & FileAttributes.Directory) != 0)
                        {
                            if (fsi is DirectoryInfo subDir)
                            {
                                stack.Push(subDir);
                                candidateSubDirs.Add(fullPath);
                            }
                        }
                        else if (fsi is FileInfo fi)
                        {
                            try
                            {
                                long len = fi.Length;
                                File.Delete(fullPath);
                                UnmarkSessionLockedFile(fullPath);
                                deletedFiles++;
                                freedBytes += len;
                            }
                            catch
                            {
                                RecordSessionLockedFile(fullPath);
                            }
                        }
                    }
                }
                catch { }
            }

            for (int i = candidateSubDirs.Count - 1; i >= 0; i--)
            {
                string dir = candidateSubDirs[i];
                try
                {
                    if (IsReparsePointPath(dir)) continue;
                    if (!Directory.EnumerateFileSystemEntries(dir).Any())
                        Directory.Delete(dir, recursive: false);
                }
                catch { }
            }
        }
        catch { }

        return (deletedFiles, freedBytes);
    }

    internal static void ClearSessionLockedFilesForTest()
    {
        lock (LockedFilesSync)
            SessionLockedFiles.Clear();
        InvalidateInspectionCache();
    }

    internal static void RecordSessionLockedFile(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath)) return;
        lock (LockedFilesSync)
            SessionLockedFiles.Add(fullPath);
    }

    private static void UnmarkSessionLockedFile(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath)) return;
        lock (LockedFilesSync)
            SessionLockedFiles.Remove(fullPath);
    }

    private static bool IsMarkedSessionLocked(string fullPath)
    {
        lock (LockedFilesSync)
            return SessionLockedFiles.Contains(fullPath);
    }

    private static (string TempDir, string CrashDir) GetTargetFolders()
    {
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return (Path.Combine(localApp, "Temp"), Path.Combine(localApp, "CrashDumps"));
    }

    internal static (int FileCount, long TotalBytes, int LockedCount) MeasureFolder(string folder)
    {
        var res = MeasureFolderWithBudget(folder, maxFiles: int.MaxValue, maxElapsedMs: int.MaxValue);
        return (res.FileCount, res.TotalBytes, res.LockedCount);
    }

    internal static FolderMeasurement MeasureFolderWithBudget(
        string folder,
        int maxFiles = DefaultInspectMaxFileBudget,
        int maxElapsedMs = DefaultInspectMaxTimeBudgetMs,
        string? activeBaseDirectory = null)
    {
        string baseDir = activeBaseDirectory ?? AppContext.BaseDirectory;
        if (string.IsNullOrWhiteSpace(folder)
            || !Directory.Exists(folder)
            || IsReparsePointPath(folder)
            || !IsSafeToCleanPath(folder, baseDir))
        {
            return new FolderMeasurement(0, 0, 0, IsTruncated: false, VisitedDirectories: 0);
        }

        int count = 0;
        long bytes = 0;
        int lockedCount = 0;
        bool isTruncated = false;
        int visitedDirs = 0;

        try
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var singleLevelOpts = CreateSingleLevelSafeEnumerationOptions();
            var stack = new Stack<DirectoryInfo>();
            stack.Push(new DirectoryInfo(folder));

            while (stack.Count > 0)
            {
                if (count >= maxFiles || sw.ElapsedMilliseconds >= maxElapsedMs)
                {
                    isTruncated = true;
                    break;
                }

                var dirInfo = stack.Pop();
                visitedDirs++;

                IEnumerable<FileSystemInfo> entries;
                try
                {
                    entries = dirInfo.EnumerateFileSystemInfos("*", singleLevelOpts);
                }
                catch
                {
                    continue;
                }

                int step = 0;
                try
                {
                    foreach (var fsi in entries)
                    {
                        if ((++step & 63) == 0 && (count >= maxFiles || sw.ElapsedMilliseconds >= maxElapsedMs))
                        {
                            isTruncated = true;
                            break;
                        }

                        FileAttributes attrs;
                        try { attrs = fsi.Attributes; }
                        catch { continue; }

                        if (IsReparsePointAttributes(attrs))
                            continue;

                        string fullPath = fsi.FullName;
                        if (!IsSafeToCleanPath(fullPath, baseDir))
                            continue; // Dışlanan klasör ve dosyaları dizin kökünde budar (alt ağaca hiç inmez)

                        if ((attrs & FileAttributes.Directory) != 0)
                        {
                            if (fsi is DirectoryInfo subDir)
                                stack.Push(subDir);
                        }
                        else if (fsi is FileInfo fi)
                        {
                            if (IsMarkedSessionLocked(fullPath))
                            {
                                lockedCount++;
                                continue;
                            }

                            try
                            {
                                count++;
                                bytes += fi.Length;
                                if (count >= maxFiles)
                                {
                                    isTruncated = true;
                                    break;
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }

                if (isTruncated)
                    break;
            }
        }
        catch { }

        return new FolderMeasurement(count, bytes, lockedCount, isTruncated, visitedDirs);
    }

    private static string FormatTrFileCount(int count, bool truncated)
    {
        string formatted = count >= 1000
            ? count.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"))
            : count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return truncated ? $"{formatted}+" : formatted;
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw) =>
        Inspect(hw, useCache: false);

    internal OptimizationModuleStatus Inspect(HardwareSnapshot hw, bool useCache)
    {
        var (tempDir, crashDir) = GetTargetFolders();
        return InspectFoldersCore(
            tempDir,
            crashDir,
            useCache: useCache,
            maxFiles: DefaultInspectMaxFileBudget,
            maxElapsedMs: DefaultInspectMaxTimeBudgetMs);
    }

    internal OptimizationModuleStatus InspectFoldersCore(
        string tempDir,
        string crashDir,
        bool useCache,
        int maxFiles = DefaultInspectMaxFileBudget,
        int maxElapsedMs = DefaultInspectMaxTimeBudgetMs,
        string? activeBaseDirectory = null)
    {
        FolderMeasurement tMeas;
        FolderMeasurement cMeas;

        bool hitCache = false;
        if (useCache)
        {
            lock (InspectionCacheSync)
            {
                if (_cachedInspection is { } cached
                    && string.Equals(cached.TempDir, tempDir, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(cached.CrashDir, crashDir, StringComparison.OrdinalIgnoreCase))
                {
                    tMeas = cached.TempMeas;
                    cMeas = cached.CrashMeas;
                    hitCache = true;
                }
                else
                {
                    tMeas = default!;
                    cMeas = default!;
                }
            }
        }
        else
        {
            tMeas = default!;
            cMeas = default!;
        }

        if (!hitCache)
        {
            tMeas = MeasureFolderWithBudget(tempDir, maxFiles, maxElapsedMs, activeBaseDirectory);
            cMeas = MeasureFolderWithBudget(crashDir, maxFiles, maxElapsedMs, activeBaseDirectory);
            lock (InspectionCacheSync)
            {
                _cachedInspection = (tempDir, crashDir, tMeas, cMeas);
            }
        }

        return BuildStatusFromMeasurements(tMeas, cMeas);
    }

    internal OptimizationModuleStatus BuildStatusFromMeasurements(FolderMeasurement tMeas, FolderMeasurement cMeas)
    {
        int tCount = tMeas.FileCount;
        long tBytes = tMeas.TotalBytes;
        int tLocked = tMeas.LockedCount;
        int cCount = cMeas.FileCount;
        long cBytes = cMeas.TotalBytes;
        int cLocked = cMeas.LockedCount;

        bool anyTruncated = tMeas.IsTruncated || cMeas.IsTruncated;
        double totalMb = Math.Round((tBytes + cBytes) / (1024.0 * 1024.0), 1);
        int totalLocked = tLocked + cLocked;

        bool hasCleanable = anyTruncated || ((tCount + cCount) > 0 && totalMb >= 5.0);

        string tCountLabel = FormatTrFileCount(tCount, tMeas.IsTruncated);
        string cCountLabel = FormatTrFileCount(cCount, cMeas.IsTruncated);
        string tMbPrefix = tMeas.IsTruncated ? "≥ " : string.Empty;
        string cMbPrefix = cMeas.IsTruncated ? "≥ " : string.Empty;
        string totalMbPrefix = anyTruncated ? "≥ " : string.Empty;

        string tempDetail = tLocked > 0
            ? $"{tCountLabel} dosya ({tMbPrefix}{tBytes / (1024.0 * 1024.0):0.#} MB) • {tLocked} kilitli atlandı"
            : $"{tCountLabel} dosya ({tMbPrefix}{tBytes / (1024.0 * 1024.0):0.#} MB)";
        string crashDetail = cLocked > 0
            ? $"{cCountLabel} dosya ({cMbPrefix}{cBytes / (1024.0 * 1024.0):0.#} MB) • {cLocked} kilitli atlandı"
            : $"{cCountLabel} dosya ({cMbPrefix}{cBytes / (1024.0 * 1024.0):0.#} MB)";

        var rows = new List<SettingDiffRow>
        {
            new("%LOCALAPPDATA%\\Temp", tempDetail, "Kilitli olmayanları temizle", @"%LOCALAPPDATA%\Temp"),
            new("%LOCALAPPDATA%\\CrashDumps", crashDetail, "Temizle", @"%LOCALAPPDATA%\CrashDumps")
        };

        string cleanSummary = totalLocked > 0
            ? $"Geçici klasörler temiz ({totalMb:0.#} MB; {totalLocked} kilitli dosya atlandı)."
            : $"Geçici klasörler temiz ({totalMb:0.#} MB).";

        string improvableSummary = anyTruncated
            ? $"Oyun önbelleklerine dokunmadan {FormatTrFileCount(tCount + cCount, true)} geçici dosya ({totalMbPrefix}{totalMb:0.#} MB) temizlenir."
            : $"Oyun önbelleklerine dokunmadan {totalMb:0.#} MB geçici dosya temizlenir.";

        return new OptimizationModuleStatus(
            Id: Id, Title: Title, Category: Category,
            ShortSummary: hasCleanable
                ? improvableSummary
                : cleanSummary,
            EngineeringNote: "Oyun gölgelendirici (shader) önbelleklerine ve aktif NVIDIA kayıt klasörlerine dokunmadan kilitli olmayan geçici dosyalar ile uygulama çökme dökümlerini temizler. Yalnızca %LOCALAPPDATA%\\Temp ve %LOCALAPPDATA%\\CrashDumps hedeflenir; sembolik bağlantılar (junction/symlink) ve kullanımdaki dosyalar atlanır.",
            State: hasCleanable ? ModuleState.Improvable : ModuleState.Optimal,
            StateLabel: hasCleanable ? StateLabels.Uygulanabilir : StateLabels.Aktif,
            RequiresAdmin: false, DiffRows: rows, AffectedItems: Array.Empty<string>(),
            AutoRecommended: false, Tier: Tier,
            TradeoffNote: "Bakım modülüdür (geri alınmaz, geçici dosyalar kalıcı silinir); shader önbelleklerine dokunulmaz ve kullanımdaki dosyalar sessizce atlanır.",
            IconGlyph: IconGlyph);
    }

    public OperationResult Apply(
        HardwareSnapshot hw, BackupManager backupManager, bool isAdmin,
        OptimizationBackup? bundleBackup = null, List<string>? proofLines = null)
    {
        bool crossAccount = ElevationGuard.Current.IsCrossAccountElevation;
        var defaultCategories = new HashSet<TempCleanupCategoryId>
        {
            TempCleanupCategoryId.UserTemp,
            TempCleanupCategoryId.CrashDumps,
            TempCleanupCategoryId.WerReports
        };
        if (isAdmin)
            defaultCategories.Add(TempCleanupCategoryId.SystemTemp);

        // KernelCrashDumps (MEMORY.DMP / Minidump) is NEVER included in default Apply; user must opt in explicitly.
        return CleanSelectedCategories(defaultCategories, isAdmin, crossAccount, proofLines);
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
        => new(false, ModuleHelpers.T(
            "Geçici dosya temizliği bakım işlemidir ve geri alma gerektirmez.",
            "Temporary file cleanup is a maintenance action and does not require revert."));
}
