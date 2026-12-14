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
    public string Title => "Bozuk Eski Ayar Onarıcı";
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
            EngineeringNote: "Eski ve modern Windows'ta işlevsiz tweak kalıntısı olan IoPageLockLimit=1, 100'den küçük fare/klavye giriş kuyruğu (paket düşüşü), bozuk GameDVR_DXGIHonorFSEWindowsCompatible=1 ve ağ/CPU dengesizliğine yol açabilen NetworkThrottlingIndex=0xFFFFFFFF (→ 10) değerlerini yedek alarak onarır.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Iyilestirilebilir,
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
                staged.RegistryEntries.Add(BackupManager.CaptureRegistryValue("HKLM", MemMgmtKey, "IoPageLockLimit", false, Id));
                ModuleHelpers.DeleteRegValue("HKLM", MemMgmtKey, "IoPageLockLimit");
                fixedCount++;
            }
            if (mouQ.HasValue && mouQ.Value < 100)
            {
                staged.RegistryEntries.Add(BackupManager.CaptureRegistryValue("HKLM", MouClassKey, "MouseDataQueueSize", false, Id));
                ModuleHelpers.WriteRegDword("HKLM", MouClassKey, "MouseDataQueueSize", 100);
                fixedCount++;
            }
            if (kbdQ.HasValue && kbdQ.Value < 100)
            {
                staged.RegistryEntries.Add(BackupManager.CaptureRegistryValue("HKLM", KbdClassKey, "KeyboardDataQueueSize", false, Id));
                ModuleHelpers.WriteRegDword("HKLM", KbdClassKey, "KeyboardDataQueueSize", 100);
                fixedCount++;
            }
            if (fseBroken == 1)
            {
                staged.RegistryEntries.Add(BackupManager.CaptureRegistryValue("HKCU", GameConfigStoreKey, "GameDVR_DXGIHonorFSEWindowsCompatible", false, Id));
                ModuleHelpers.WriteRegDword("HKCU", GameConfigStoreKey, "GameDVR_DXGIHonorFSEWindowsCompatible", 0);
                fixedCount++;
            }
            if (netThrottle.HasValue && netThrottle.Value == unchecked((int)0xFFFFFFFF))
            {
                staged.RegistryEntries.Add(BackupManager.CaptureRegistryValue("HKLM", SystemProfileKey, "NetworkThrottlingIndex", false, Id));
                ModuleHelpers.WriteRegDword("HKLM", SystemProfileKey, "NetworkThrottlingIndex", 10);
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
        catch (UnauthorizedAccessException)
        {
            return new OperationResult(false, Strings.BackupAccessDeniedAdmin, RequiresElevation: true);
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Onarım hatası: {ex.Message}", $"Repair error: {ex.Message}"));
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        return new OperationResult(false, ModuleHelpers.T("Bu bakım işlemi için kayıtlı yedek bulunamadı.", "No saved backup was found for this maintenance action."));
    }
}

/// <summary>
/// Maintenance #2: Safe Temp & CrashDump Cleanup
/// STRICTLY excludes NVIDIA\DXCache, AMD\DxCache, D3DSCache, GLCache, NV_Cache and locked files.
/// </summary>
public sealed class SafeTempCleanupModule : IOptimizationModule
{
    public const string ModuleId = "safe_temp_cleanup";

    // STRICT BLACKLIST — shader caches, .NET single-file self-extract & active NVIDIA capture temp buffers are NEVER deleted!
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

    internal static EnumerationOptions CreateSafeEnumerationOptions() => new()
    {
        RecurseSubdirectories = true,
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
    public string Title => "Güvenli Geçici Dosya Temizliği";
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

        // Dar kapsamlı NVIDIA geçici kayıt koruması: %LOCALAPPDATA%\Temp\ altındaki ilgili önekli üst dizinler
        int tempIdx = normWithTrailing.IndexOf(@"\Temp\", StringComparison.OrdinalIgnoreCase);
        if (tempIdx >= 0)
        {
            int childStart = tempIdx + @"\Temp\".Length;
            int childEnd = normWithTrailing.IndexOf('\\', childStart);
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

    private static readonly object LockedFilesSync = new();
    private static readonly HashSet<string> SessionLockedFiles = new(StringComparer.OrdinalIgnoreCase);

    internal static void ClearSessionLockedFilesForTest()
    {
        lock (LockedFilesSync)
            SessionLockedFiles.Clear();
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
        if (!Directory.Exists(folder) || IsReparsePointPath(folder)) return (0, 0, 0);
        int count = 0;
        long bytes = 0;
        int lockedCount = 0;
        try
        {
            var enumOpts = CreateSafeEnumerationOptions();
            foreach (string file in Directory.EnumerateFiles(folder, "*", enumOpts))
            {
                if (IsReparsePointPath(file) || !IsSafeToCleanPath(file)) continue;
                if (IsMarkedSessionLocked(file))
                {
                    lockedCount++;
                    continue;
                }
                try
                {
                    var fi = new FileInfo(file);
                    count++;
                    bytes += fi.Length;
                }
                catch { }
            }
        }
        catch { }
        return (count, bytes, lockedCount);
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        var (tempDir, crashDir) = GetTargetFolders();
        var (tCount, tBytes, tLocked) = MeasureFolder(tempDir);
        var (cCount, cBytes, cLocked) = MeasureFolder(crashDir);
        double totalMb = Math.Round((tBytes + cBytes) / (1024.0 * 1024.0), 1);
        int totalLocked = tLocked + cLocked;

        bool hasCleanable = (tCount + cCount) > 0 && totalMb >= 5.0;

        string tempDetail = tLocked > 0
            ? $"{tCount} dosya ({tBytes / (1024.0 * 1024.0):0.#} MB) • {tLocked} kilitli atlandı"
            : $"{tCount} dosya ({tBytes / (1024.0 * 1024.0):0.#} MB)";
        string crashDetail = cLocked > 0
            ? $"{cCount} dosya ({cBytes / (1024.0 * 1024.0):0.#} MB) • {cLocked} kilitli atlandı"
            : $"{cCount} dosya ({cBytes / (1024.0 * 1024.0):0.#} MB)";

        var rows = new List<SettingDiffRow>
        {
            new("%LOCALAPPDATA%\\Temp", tempDetail, "Kilitli olmayanları temizle", @"%LOCALAPPDATA%\Temp"),
            new("%LOCALAPPDATA%\\CrashDumps", crashDetail, "Temizle", @"%LOCALAPPDATA%\CrashDumps")
        };

        string cleanSummary = totalLocked > 0
            ? $"Geçici klasörler temiz ({totalMb:0.#} MB; {totalLocked} kilitli dosya atlandı)."
            : $"Geçici klasörler temiz ({totalMb:0.#} MB).";

        return new OptimizationModuleStatus(
            Id: Id, Title: Title, Category: Category,
            ShortSummary: hasCleanable
                ? $"Oyun önbelleklerine dokunmadan {totalMb:0.#} MB geçici dosya temizlenir."
                : cleanSummary,
            EngineeringNote: "Yalnızca %LOCALAPPDATA%\\Temp ve %LOCALAPPDATA%\\CrashDumps içindeki kilitli olmayan dosyaları temizler. NVIDIA\\DXCache, AMD\\DxCache, D3DSCache shader önbellekleri ile NVIDIA geçici kayıt klasörleri (Highlights/ShadowPlay/NvContainer/NvApp) KESİNLİKLE hariç tutulur; symlink/junction noktaları atlanır.",
            State: hasCleanable ? ModuleState.Improvable : ModuleState.Optimal,
            StateLabel: hasCleanable ? StateLabels.Iyilestirilebilir : StateLabels.Aktif,
            RequiresAdmin: false, DiffRows: rows, AffectedItems: Array.Empty<string>(),
            AutoRecommended: false, Tier: Tier,
            TradeoffNote: "Bakım modülüdür (geri alınmaz, geçici dosyalar kalıcı silinir); shader önbelleklerine dokunulmaz ve kullanımdaki dosyalar sessizce atlanır.",
            IconGlyph: IconGlyph);
    }

    public OperationResult Apply(
        HardwareSnapshot hw, BackupManager backupManager, bool isAdmin,
        OptimizationBackup? bundleBackup = null, List<string>? proofLines = null)
    {
        var (tempDir, crashDir) = GetTargetFolders();
        int deletedFiles = 0;
        long freedBytes = 0;

        void CleanFolder(string root)
        {
            if (!Directory.Exists(root) || IsReparsePointPath(root)) return;
            try
            {
                var enumOpts = CreateSafeEnumerationOptions();
                foreach (string file in Directory.EnumerateFiles(root, "*", enumOpts))
                {
                    if (IsReparsePointPath(file) || !IsSafeToCleanPath(file)) continue;
                    try
                    {
                        if (IsReparsePointPath(file)) continue;
                        long len = new FileInfo(file).Length;
                        File.Delete(file);
                        UnmarkSessionLockedFile(file);
                        deletedFiles++;
                        freedBytes += len;
                    }
                    catch
                    {
                        // Locked / in-use files are skipped and tracked for this session so the card calms to Optimal
                        RecordSessionLockedFile(file);
                    }
                }

                foreach (string dir in Directory.EnumerateDirectories(root, "*", enumOpts)
                    .OrderByDescending(d => d.Length))
                {
                    if (IsReparsePointPath(dir) || !IsSafeToCleanPath(dir)) continue;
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
        }

        CleanFolder(tempDir);
        CleanFolder(crashDir);

        double freedMb = Math.Round(freedBytes / (1024.0 * 1024.0), 1);
        proofLines?.Add(ModuleHelpers.T(
            $"Güvenli Temizlik: {deletedFiles} dosya silindi ({freedMb:0.#} MB kazanıldı, DXCache/D3DSCache korundu)",
            $"Safe Cleanup: {deletedFiles} file(s) deleted ({freedMb:0.#} MB freed, DXCache/D3DSCache preserved)"));
        return new OperationResult(
            true,
            ModuleHelpers.T(
                $"Güvenli temizlik tamamlandı: {deletedFiles} dosya ({freedMb:0.#} MB) temizlendi.",
                $"Safe cleanup completed: {deletedFiles} file(s) ({freedMb:0.#} MB) removed."));
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
        => new(false, ModuleHelpers.T(
            "Geçici dosya temizliği bakım işlemidir ve geri alma gerektirmez.",
            "Temporary file cleanup is a maintenance action and does not require revert."));
}
