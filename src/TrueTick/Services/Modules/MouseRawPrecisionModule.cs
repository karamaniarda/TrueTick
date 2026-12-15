using System.Runtime.InteropServices;

namespace TrueTick.Services.Modules;

public sealed class MouseRawPrecisionModule : IOptimizationModule
{
    public const string ModuleId = "mouse_raw_precision";
    private const string MouseKey = @"Control Panel\Mouse";

    private const uint SPI_SETMOUSE = 0x0004;
    private const uint SPIF_UPDATEINIFILE = 0x01;
    private const uint SPIF_SENDCHANGE = 0x02;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, int[] pvParam, uint fWinIni);

    public string Id => ModuleId;
    public string Title => "Doğrudan Fare Hassasiyeti";
    public string Category => "Giriş";
    public ModuleTier Tier => ModuleTier.Recommended;
    public bool RequiresAdmin => false;
    public bool WritesHkcu => true;
    public string IconGlyph => "\uE962";

    internal static bool IsPointerAccelerationOff(string? mouseSpeed)
        => string.Equals(mouseSpeed?.Trim(), "0", StringComparison.Ordinal);

    internal static void SyncMouseParamsFromRegistry()
    {
        try
        {
            int sp = int.TryParse(ModuleHelpers.ReadRegString("HKCU", MouseKey, "MouseSpeed"), out int s) ? s : 1;
            int th1 = int.TryParse(ModuleHelpers.ReadRegString("HKCU", MouseKey, "MouseThreshold1"), out int a) ? a : 6;
            int th2 = int.TryParse(ModuleHelpers.ReadRegString("HKCU", MouseKey, "MouseThreshold2"), out int b) ? b : 10;
            _ = SystemParametersInfoW(SPI_SETMOUSE, 0, new[] { th1, th2, sp }, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
        }
        catch { }
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        string? speed = ModuleHelpers.ReadRegString("HKCU", MouseKey, "MouseSpeed");
        string? t1 = ModuleHelpers.ReadRegString("HKCU", MouseKey, "MouseThreshold1");
        string? t2 = ModuleHelpers.ReadRegString("HKCU", MouseKey, "MouseThreshold2");

        bool optimal = IsPointerAccelerationOff(speed);

        var rows = new List<SettingDiffRow>
        {
            new("MouseSpeed (EPP)", speed ?? "1", "0 (Kapalı)", $@"HKCU\{MouseKey}"),
            new("MouseThreshold1", t1 ?? "6", "0", $@"HKCU\{MouseKey}"),
            new("MouseThreshold2", t2 ?? "10", "0", $@"HKCU\{MouseKey}")
        };

        return new OptimizationModuleStatus(
            Id: Id,
            Title: Title,
            Category: Category,
            ShortSummary: "Windows fare ivmesini kapatarak birebir hedef hareketi sağlar.",
            EngineeringNote: "HKCU\\Control Panel\\Mouse altında MouseSpeed=0 (EPP kapalı), Threshold1/2=0 yazar ve SystemParametersInfoW(SPI_SETMOUSE) ile anında uygular. Not: Modern oyunların çoğu doğrudan Raw Input (WM_INPUT) kullandığı için bu ayar esasen masaüstü imlecini, oyun menülerini ve Raw Input kullanmayan eski oyunları etkiler.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Iyilestirilebilir,
            RequiresAdmin: RequiresAdmin,
            DiffRows: rows,
            AffectedItems: Array.Empty<string>(),
            AutoRecommended: true,
            Tier: Tier,
            IconGlyph: IconGlyph);
    }

    public OperationResult Apply(
        HardwareSnapshot hw,
        BackupManager backupManager,
        bool isAdmin,
        OptimizationBackup? bundleBackup = null,
        List<string>? proofLines = null)
    {
        string before = ModuleHelpers.ReadRegString("HKCU", MouseKey, "MouseSpeed") ?? "1";
        var staged = new OptimizationBackup
        {
            ModuleId = Id,
            ModuleTitle = Title,
            RequiresAdmin = false
        };

        try
        {
            void WriteAndStage(string name, string val)
            {
                var cap = BackupManager.CaptureRegistryValue("HKCU", MouseKey, name, false, Id);
                ModuleHelpers.WriteRegString("HKCU", MouseKey, name, val);
                staged.RegistryEntries.Add(cap);
            }

            WriteAndStage("MouseSpeed", "0");
            WriteAndStage("MouseThreshold1", "0");
            WriteAndStage("MouseThreshold2", "0");
            _ = SystemParametersInfoW(SPI_SETMOUSE, 0, new[] { 0, 0, 0 }, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);

            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add(ModuleHelpers.T(
                $"Fare İvmesi (MouseSpeed): {before} -> 0 (SPI_SETMOUSE canlı uygulandı)",
                $"Pointer Acceleration (MouseSpeed): {before} -> 0 (SPI_SETMOUSE applied live)"));
            return new OperationResult(
                true,
                ModuleHelpers.T("Windows fare ivmesi (EPP) canlı olarak kapatıldı.", "Windows pointer acceleration (EPP) disabled live."),
                BackupFilePath: savedPath);
        }
        catch (Exception ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return new OperationResult(
                false,
                ModuleHelpers.T($"Fare ayarı uygulanamadı: {ex.Message}", $"Could not apply mouse setting: {ex.Message}"),
                BackupFilePath: partialSaved);
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res)
        {
            if (res.Success)
                SyncMouseParamsFromRegistry();
            return res;
        }

        try
        {
            ModuleHelpers.WriteRegString("HKCU", MouseKey, "MouseSpeed", "1");
            ModuleHelpers.WriteRegString("HKCU", MouseKey, "MouseThreshold1", "6");
            ModuleHelpers.WriteRegString("HKCU", MouseKey, "MouseThreshold2", "10");
            _ = SystemParametersInfoW(SPI_SETMOUSE, 0, new[] { 6, 10, 1 }, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
            return new OperationResult(
                true,
                ModuleHelpers.T("Fare işaretçi hassasiyeti Windows 11 varsayılanına döndürüldü.", "Mouse pointer precision restored to Windows 11 default."));
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}
