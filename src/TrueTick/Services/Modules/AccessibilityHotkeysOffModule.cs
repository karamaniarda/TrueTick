using System.Globalization;
using System.Runtime.InteropServices;

namespace TrueTick.Services.Modules;

/// <summary>
/// Optional #10 (Module 22): Accessibility Hotkeys Off (StickyKeys / ToggleKeys / FilterKeys)
/// Bit-0 Safety Shield: If Bit 0 (0x01, feature actively enabled) is 1 on any key, that key is NEVER modified.
/// Only Bit 2 (0x04, keyboard shortcut trigger such as 5x Shift or 8s Right Shift) is cleared when Bit 0 == 0.
/// Non-admin, HKCU-scoped, live-applied via SystemParametersInfoW without requiring restart.
/// </summary>
public sealed class AccessibilityHotkeysOffModule : IOptimizationModule
{
    public const string ModuleId = "accessibility_hotkeys_off";

    internal const string StickyKeysSubKey = @"Control Panel\Accessibility\StickyKeys";
    internal const string ToggleKeysSubKey = @"Control Panel\Accessibility\ToggleKeys";
    internal const string FilterKeysSubKey = @"Control Panel\Accessibility\Keyboard Response";
    internal const string FlagsValueName = "Flags";

    internal const uint FeatureEnabledBit = 0x00000001u; // SKF_STICKYKEYSON / TKF_TOGGLEKEYSON / FKF_FILTERKEYSON
    internal const uint HotkeyActiveBit = 0x00000004u;   // SKF_HOTKEYACTIVE / TKF_HOTKEYACTIVE / FKF_HOTKEYACTIVE

    private const uint SPI_GETFILTERKEYS = 0x0032;
    private const uint SPI_SETFILTERKEYS = 0x0033;
    private const uint SPI_GETTOGGLEKEYS = 0x0034;
    private const uint SPI_SETTOGGLEKEYS = 0x0035;
    private const uint SPI_GETSTICKYKEYS = 0x003A;
    private const uint SPI_SETSTICKYKEYS = 0x003B;
    private const uint SPIF_UPDATEINIFILE = 0x01;
    private const uint SPIF_SENDCHANGE = 0x02;

    [StructLayout(LayoutKind.Sequential)]
    private struct STICKYKEYS
    {
        public uint cbSize;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TOGGLEKEYS
    {
        public uint cbSize;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILTERKEYS
    {
        public uint cbSize;
        public uint dwFlags;
        public uint iWaitMSec;
        public uint iDelayMSec;
        public uint iRepeatMSec;
        public uint iBounceMSec;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, ref STICKYKEYS pvParam, uint fWinIni);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, ref TOGGLEKEYS pvParam, uint fWinIni);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, ref FILTERKEYS pvParam, uint fWinIni);

    internal sealed record AccessibilityKeyEval(
        string Label,
        string SubKey,
        uint RawFlags,
        bool Parsed,
        bool IsFeatureActive,
        bool IsHotkeyActive,
        bool ShouldModify,
        uint TargetFlags
    );

    public string Id => ModuleId;
    public string Title => "Yapışkan Tuş Kısayolları Kapalı";
    public string Category => "Giriş";
    public ModuleTier Tier => ModuleTier.Optional;
    public bool RequiresAdmin => false;
    public bool WritesHkcu => true;
    public string IconGlyph => "\uE765";

    internal static AccessibilityKeyEval EvaluateKeyFlags(string label, string subKey, string? rawFlags, uint defaultFlags)
    {
        bool parsed = uint.TryParse(rawFlags?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint flags);
        if (!parsed)
            flags = defaultFlags;

        bool featureActive = (flags & FeatureEnabledBit) != 0;
        bool hotkeyActive = (flags & HotkeyActiveBit) != 0;

        // Bit-0 Safety Shield: never touch if accessibility feature itself is enabled
        bool shouldModify = !featureActive && hotkeyActive;
        uint targetFlags = shouldModify ? (flags & ~HotkeyActiveBit) : flags;

        return new AccessibilityKeyEval(
            Label: label,
            SubKey: subKey,
            RawFlags: flags,
            Parsed: parsed,
            IsFeatureActive: featureActive,
            IsHotkeyActive: hotkeyActive,
            ShouldModify: shouldModify,
            TargetFlags: targetFlags);
    }

    internal static void SyncAccessibilityFromRegistry()
    {
        try
        {
            var sticky = EvaluateKeyFlags("StickyKeys", StickyKeysSubKey, ModuleHelpers.ReadRegString("HKCU", StickyKeysSubKey, FlagsValueName), 510u);
            var toggle = EvaluateKeyFlags("ToggleKeys", ToggleKeysSubKey, ModuleHelpers.ReadRegString("HKCU", ToggleKeysSubKey, FlagsValueName), 62u);
            var filter = EvaluateKeyFlags("FilterKeys", FilterKeysSubKey, ModuleHelpers.ReadRegString("HKCU", FilterKeysSubKey, FlagsValueName), 126u);
            ApplyLiveSystemParameters(sticky.RawFlags, toggle.RawFlags, filter.RawFlags, syncSticky: true, syncToggle: true, syncFilter: true);
        }
        catch { }
    }

    private static void ApplyLiveSystemParameters(
        uint stickyFlags,
        uint toggleFlags,
        uint filterFlags,
        bool syncSticky,
        bool syncToggle,
        bool syncFilter)
    {
        if (syncSticky)
        {
            var sk = new STICKYKEYS { cbSize = (uint)Marshal.SizeOf<STICKYKEYS>() };
            if (SystemParametersInfoW(SPI_GETSTICKYKEYS, sk.cbSize, ref sk, 0))
            {
                sk.dwFlags = stickyFlags;
                _ = SystemParametersInfoW(SPI_SETSTICKYKEYS, sk.cbSize, ref sk, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
            }
        }

        if (syncToggle)
        {
            var tk = new TOGGLEKEYS { cbSize = (uint)Marshal.SizeOf<TOGGLEKEYS>() };
            if (SystemParametersInfoW(SPI_GETTOGGLEKEYS, tk.cbSize, ref tk, 0))
            {
                tk.dwFlags = toggleFlags;
                _ = SystemParametersInfoW(SPI_SETTOGGLEKEYS, tk.cbSize, ref tk, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
            }
        }

        if (syncFilter)
        {
            var fk = new FILTERKEYS { cbSize = (uint)Marshal.SizeOf<FILTERKEYS>() };
            if (SystemParametersInfoW(SPI_GETFILTERKEYS, fk.cbSize, ref fk, 0))
            {
                fk.dwFlags = filterFlags;
                _ = SystemParametersInfoW(SPI_SETFILTERKEYS, fk.cbSize, ref fk, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
            }
        }
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
        => InspectCore(
            ModuleHelpers.ReadRegString("HKCU", StickyKeysSubKey, FlagsValueName),
            ModuleHelpers.ReadRegString("HKCU", ToggleKeysSubKey, FlagsValueName),
            ModuleHelpers.ReadRegString("HKCU", FilterKeysSubKey, FlagsValueName));

    internal OptimizationModuleStatus InspectCore(string? stickyRaw, string? toggleRaw, string? filterRaw)
    {
        var evals = new[]
        {
            EvaluateKeyFlags("StickyKeys (5x Shift)", StickyKeysSubKey, stickyRaw, 510u),
            EvaluateKeyFlags("ToggleKeys (NumLock 5 sn)", ToggleKeysSubKey, toggleRaw, 62u),
            EvaluateKeyFlags("FilterKeys (Sağ Shift 8 sn)", FilterKeysSubKey, filterRaw, 126u)
        };

        bool allActiveByUser = evals.All(e => e.IsFeatureActive);
        bool anyToModify = evals.Any(e => e.ShouldModify);
        bool anyProtected = evals.Any(e => e.IsFeatureActive);

        var rows = new List<SettingDiffRow>(3);
        foreach (var e in evals)
        {
            string cur = e.IsFeatureActive
                ? $"{e.RawFlags} (Özellik etkin — korunur)"
                : (e.IsHotkeyActive ? $"{e.RawFlags} (Kısayol açık)" : $"{e.RawFlags} (Kısayol kapalı)");
            string target = e.IsFeatureActive
                ? "Dokunulmaz (Bit-0 koruması)"
                : $"{e.TargetFlags} (Kısayol kapalı)";
            rows.Add(new SettingDiffRow(e.Label, cur, target, $@"HKCU\{e.SubKey}"));
        }

        ModuleState state = allActiveByUser
            ? ModuleState.NotApplicable
            : (anyToModify ? ModuleState.Improvable : ModuleState.Optimal);

        string stateLabel = state switch
        {
            ModuleState.NotApplicable => StateLabels.Gerekmez,
            ModuleState.Optimal => StateLabels.Aktif,
            _ => StateLabels.Uygulanabilir
        };

        string summary = state switch
        {
            ModuleState.NotApplicable => "Erişilebilirlik özellikleri aktif kullanıldığı için kısayollara dokunulmaz.",
            ModuleState.Optimal => "Oyun ortasında 5x Shift ve benzeri yapışkan tuş kısayol uyarıları kapalı.",
            _ => "Oyun sırasında yanlışlıkla tetiklenen 5x Shift, NumLock ve sağ Shift kısayol uyarılarını kapatır."
        };

        string? conflictWarning = !allActiveByUser && anyProtected
            ? "Etkin erişilebilirlik özelliği algılandı; aktif kullanılan özelliklere dokunulmaz, yalnız kapalı olanların kısayolu kapatılır."
            : null;

        return new OptimizationModuleStatus(
            Id: Id,
            Title: Title,
            Category: Category,
            ShortSummary: summary,
            EngineeringNote: "Oyun ortasında 5 kez Shift veya 8 sn sağ Shift basıldığında masaüstüne atan erişilebilirlik kısayol uyarılarını kapatır. Yalnızca özellik aktif değilken (Bit 0 = 0) HKCU\\Control Panel\\Accessibility altındaki Bit 2 kısayol bayrağını temizler ve SystemParametersInfoW ile yeniden başlatmadan uygular.",
            State: state,
            StateLabel: stateLabel,
            RequiresAdmin: false,
            DiffRows: rows,
            AffectedItems: Array.Empty<string>(),
            AutoRecommended: false,
            ConflictWarning: conflictWarning,
            Tier: Tier,
            TradeoffNote: "Erişilebilirlik özelliklerinin kendisi açık ise dokunulmaz; yalnızca kısayol tuşu tetikleyicisi kapatılır ve tek tıkla geri alınabilir.",
            IconGlyph: IconGlyph);
    }

    public OperationResult Apply(
        HardwareSnapshot hw,
        BackupManager backupManager,
        bool isAdmin,
        OptimizationBackup? bundleBackup = null,
        List<string>? proofLines = null)
        => ApplyCore(
            backupManager,
            bundleBackup,
            proofLines,
            readString: subKey => ModuleHelpers.ReadRegString("HKCU", subKey, FlagsValueName),
            captureBackup: subKey => BackupManager.CaptureRegistryValue("HKCU", subKey, FlagsValueName, false, Id),
            writeString: (subKey, val) => ModuleHelpers.WriteRegString("HKCU", subKey, FlagsValueName, val),
            syncLive: ApplyLiveSystemParameters);

    internal OperationResult ApplyCore(
        BackupManager backupManager,
        OptimizationBackup? bundleBackup,
        List<string>? proofLines,
        Func<string, string?> readString,
        Func<string, RegistryBackupEntry> captureBackup,
        Action<string, string> writeString,
        Action<uint, uint, uint, bool, bool, bool> syncLive)
    {
        var sticky = EvaluateKeyFlags("StickyKeys", StickyKeysSubKey, readString(StickyKeysSubKey), 510u);
        var toggle = EvaluateKeyFlags("ToggleKeys", ToggleKeysSubKey, readString(ToggleKeysSubKey), 62u);
        var filter = EvaluateKeyFlags("FilterKeys", FilterKeysSubKey, readString(FilterKeysSubKey), 126u);

        if (sticky.IsFeatureActive && toggle.IsFeatureActive && filter.IsFeatureActive)
        {
            return new OperationResult(
                false,
                ModuleHelpers.T(
                    "Erişilebilirlik özellikleri aktif kullanıldığı için değişiklik yapılmadı.",
                    "Accessibility features are actively enabled; no changes were made."));
        }

        var targets = new[] { sticky, toggle, filter }.Where(e => e.ShouldModify).ToList();
        if (targets.Count == 0)
        {
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    "Yapışkan tuş kısayolları zaten kapalı.",
                    "Accessibility hotkey triggers are already disabled."));
        }

        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = false
        };

        try
        {
            foreach (var item in targets)
            {
                var cap = captureBackup(item.SubKey);
                writeString(item.SubKey, item.TargetFlags.ToString(CultureInfo.InvariantCulture));
                staged.RegistryEntries.Add(cap);
                proofLines?.Add(ModuleHelpers.T(
                    $"{item.Label} Flags: {item.RawFlags} -> {item.TargetFlags}",
                    $"{item.Label} Flags: {item.RawFlags} -> {item.TargetFlags}"));
            }

            syncLive(
                sticky.TargetFlags,
                toggle.TargetFlags,
                filter.TargetFlags,
                sticky.ShouldModify,
                toggle.ShouldModify,
                filter.ShouldModify);

            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    $"{targets.Count} erişilebilirlik kısayol tetikleyicisi canlı olarak kapatıldı.",
                    $"{targets.Count} accessibility hotkey trigger(s) disabled live."),
                BackupFilePath: savedPath);
        }
        catch (Exception ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return new OperationResult(
                false,
                ModuleHelpers.T($"Erişilebilirlik kısayolları güncellenemedi: {ex.Message}", $"Could not update accessibility hotkeys: {ex.Message}"),
                BackupFilePath: partialSaved);
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res)
        {
            if (res.Success)
                SyncAccessibilityFromRegistry();
            return res;
        }

        try
        {
            // Fallback: restore Bit-2 only on keys whose Bit-0 is off (do not disturb active accessibility users)
            foreach (var (subKey, defFlags) in new[]
            {
                (StickyKeysSubKey, 510u),
                (ToggleKeysSubKey, 62u),
                (FilterKeysSubKey, 126u)
            })
            {
                var eval = EvaluateKeyFlags(subKey, subKey, ModuleHelpers.ReadRegString("HKCU", subKey, FlagsValueName), defFlags);
                if (!eval.IsFeatureActive)
                {
                    uint restored = eval.RawFlags | HotkeyActiveBit;
                    ModuleHelpers.WriteRegString("HKCU", subKey, FlagsValueName, restored.ToString(CultureInfo.InvariantCulture));
                }
            }

            SyncAccessibilityFromRegistry();
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    "Yapışkan tuş kısayol tetikleyicileri Windows varsayılanına döndürüldü.",
                    "Accessibility hotkey triggers were restored to Windows defaults."));
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}
