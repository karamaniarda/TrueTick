using System.IO;

namespace TrueTick.Services.Modules;

/// <summary>
/// Maintenance #1: Broken Third-Party Tweak Repair (with full backup)
/// Repairs IoPageLockLimit=1, Mouse/KeyboardDataQueueSize < 100, and broken GameDVR_DXGIHonorFSEWindowsCompatible=1.
/// </summary>
public sealed class BrokenTweakRepairModule : IOptimizationModule
{
    public const string ModuleId = "broken_tweak_repair";

    private const string MemMgmtKey = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";
    private const string MouClassKey = @"SYSTEM\CurrentControlSet\Services\mouclass\Parameters";
    private const string KbdClassKey = @"SYSTEM\CurrentControlSet\Services\kbdclass\Parameters";
    private const string GameConfigStoreKey = @"System\GameConfigStore";

    public string Id => ModuleId;
    public string Title => "Bozuk Eski Ayar Onarıcı";
    public string Category => "Bakım";
    public ModuleTier Tier => ModuleTier.Maintenance;
    public bool RequiresAdmin => true;
    public bool WritesHkcu => true;
    public string IconGlyph => "\uE90F";

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        int? ioLock = ModuleHelpers.ReadRegDword("HKLM", MemMgmtKey, "IoPageLockLimit");
        int? mouQ = ModuleHelpers.ReadRegDword("HKLM", MouClassKey, "MouseDataQueueSize");
        int? kbdQ = ModuleHelpers.ReadRegDword("HKLM", KbdClassKey, "KeyboardDataQueueSize");
        int? fseBroken = ModuleHelpers.ReadRegDword("HKCU", GameConfigStoreKey, "GameDVR_DXGIHonorFSEWindowsCompatible");

        bool ioBad = ioLock.HasValue && ioLock.Value == 1;
        bool mouBad = mouQ.HasValue && mouQ.Value < 100;
        bool kbdBad = kbdQ.HasValue && kbdQ.Value < 100;
        bool fseBad = fseBroken == 1;

        var rows = new List<SettingDiffRow>
        {
            new("IoPageLockLimit", ioLock?.ToString() ?? "(Yok — temiz)", ioBad ? "(Silinecek)" : "Temiz", $@"HKLM\{MemMgmtKey}"),
            new("MouseDataQueueSize", mouQ?.ToString() ?? "Varsayılan (100)", mouBad ? "100 (Güvenli)" : "Temiz", $@"HKLM\{MouClassKey}"),
            new("KeyboardDataQueueSize", kbdQ?.ToString() ?? "Varsayılan (100)", kbdBad ? "100 (Güvenli)" : "Temiz", $@"HKLM\{KbdClassKey}"),
            new("GameDVR_DXGIHonorFSE...", fseBroken?.ToString() ?? "0 / Yok", fseBad ? "0 (Temiz)" : "Temiz", $@"HKCU\{GameConfigStoreKey}")
        };

        int issueCount = (ioBad ? 1 : 0) + (mouBad ? 1 : 0) + (kbdBad ? 1 : 0) + (fseBad ? 1 : 0);
        bool optimal = issueCount == 0;

        return new OptimizationModuleStatus(
            Id: Id, Title: Title, Category: Category,
            ShortSummary: optimal
                ? "Sistemde bozuk veya zararlı eski kayıt bulunamadı."
                : $"{issueCount} bozuk eski sistem ayarı yedekle onarılmaya hazır.",
            EngineeringNote: "IoPageLockLimit=1 (bellek kilidi hatası), 100'den küçük fare/klavye giriş kuyruğu (paket düşüşü) ve bozuk GameDVR_DXGIHonorFSEWindowsCompatible=1 değerlerini yedek alarak onarır.",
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

    // STRICT BLACKLIST — shader caches & .NET single-file self-extract folders are NEVER deleted!
    private static readonly string[] ExcludedPathSegments =
    {
        @"NVIDIA\DXCache",
        @"NVIDIA\GLCache",
        @"NVIDIA\NV_Cache",
        @"AMD\DxCache",
        @"AMD\GLCache",
        @"D3DSCache",
        @"ShaderCache",
        @"\.net\"
    };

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

        if (!string.IsNullOrWhiteSpace(activeBaseDirectory))
        {
            string normBase = activeBaseDirectory.Replace('/', '\\').TrimEnd('\\') + "\\";
            if (normWithTrailing.StartsWith(normBase, StringComparison.OrdinalIgnoreCase)
                || normBase.StartsWith(normWithTrailing, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    private static (string TempDir, string CrashDir) GetTargetFolders()
    {
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return (Path.Combine(localApp, "Temp"), Path.Combine(localApp, "CrashDumps"));
    }

    private static (int FileCount, long TotalBytes) MeasureFolder(string folder)
    {
        if (!Directory.Exists(folder)) return (0, 0);
        int count = 0;
        long bytes = 0;
        try
        {
            foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                if (!IsSafeToCleanPath(file)) continue;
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
        return (count, bytes);
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        var (tempDir, crashDir) = GetTargetFolders();
        var (tCount, tBytes) = MeasureFolder(tempDir);
        var (cCount, cBytes) = MeasureFolder(crashDir);
        double totalMb = Math.Round((tBytes + cBytes) / (1024.0 * 1024.0), 1);

        bool hasCleanable = (tCount + cCount) > 0 && totalMb >= 5.0;

        var rows = new List<SettingDiffRow>
        {
            new("%LOCALAPPDATA%\\Temp", $"{tCount} dosya ({tBytes / (1024.0 * 1024.0):0.#} MB)", "Kilitli olmayanları temizle", @"%LOCALAPPDATA%\Temp"),
            new("%LOCALAPPDATA%\\CrashDumps", $"{cCount} dosya ({cBytes / (1024.0 * 1024.0):0.#} MB)", "Temizle", @"%LOCALAPPDATA%\CrashDumps")
        };

        return new OptimizationModuleStatus(
            Id: Id, Title: Title, Category: Category,
            ShortSummary: hasCleanable
                ? $"Oyun önbelleklerine dokunmadan {totalMb:0.#} MB geçici dosya temizlenir."
                : $"Geçici klasörler temiz ({totalMb:0.#} MB).",
            EngineeringNote: "Yalnızca %LOCALAPPDATA%\\Temp ve %LOCALAPPDATA%\\CrashDumps içindeki kilitli olmayan dosyaları temizler. NVIDIA\\DXCache, AMD\\DxCache ve D3DSCache shader önbellekleri KESİNLİKLE hariç tutulur.",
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
            if (!Directory.Exists(root)) return;
            try
            {
                foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                {
                    if (!IsSafeToCleanPath(file)) continue;
                    try
                    {
                        long len = new FileInfo(file).Length;
                        File.Delete(file);
                        deletedFiles++;
                        freedBytes += len;
                    }
                    catch
                    {
                        // Locked / in-use files are silently skipped
                    }
                }

                foreach (string dir in Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories)
                    .OrderByDescending(d => d.Length))
                {
                    if (!IsSafeToCleanPath(dir)) continue;
                    try
                    {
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
