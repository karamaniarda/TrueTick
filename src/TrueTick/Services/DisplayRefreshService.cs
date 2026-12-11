using System.Runtime.InteropServices;

namespace TrueTick.Services;

public sealed record DisplayModeSpec(
    string DeviceName,
    int Width,
    int Height,
    int BitsPerPel,
    int FrequencyHz
)
{
    public string Summary => $"{Width}x{Height} @ {FrequencyHz} Hz";
}

public enum DisplayConfirmDecision
{
    Confirmed,
    Cancelled,
    TimedOut
}

public sealed record DisplayRefreshActionResult(
    bool Success,
    bool Reverted,
    bool TimedOut,
    string Message,
    string? BackupFilePath = null,
    DisplayModeSpec? PreviousMode = null,
    DisplayModeSpec? AppliedMode = null
);

public interface IDisplayModeBackend
{
    DisplayModeSpec? GetCurrentMode(string deviceName);
    DisplayModeSpec? FindHighestSupportedModeAtSameResolution(string deviceName, DisplayModeSpec currentMode);
    bool TestMode(DisplayModeSpec mode, out int nativeCode);
    bool ApplyMode(DisplayModeSpec mode, bool persistToRegistry, out int nativeCode);
}

/// <summary>
/// Win32 EnumDisplaySettingsW / ChangeDisplaySettingsExW tabanlı ekran yenileme hızı arka ucu.
/// Önce CDS_TEST ile doğrular, sonra geçici uygular; kullanıcı onaylarsa CDS_UPDATEREGISTRY ile kalıcı yapar.
/// </summary>
public sealed class Win32DisplayModeBackend : IDisplayModeBackend
{
    private const int ENUM_CURRENT_SETTINGS = -1;
    private const uint CDS_UPDATEREGISTRY = 0x00000001;
    private const uint CDS_TEST = 0x00000002;
    private const int DISP_CHANGE_SUCCESSFUL = 0;

    private const int DM_BITSPERPEL = 0x00040000;
    private const int DM_PELSWIDTH = 0x00080000;
    private const int DM_PELSHEIGHT = 0x00100000;
    private const int DM_DISPLAYFREQUENCY = 0x00400000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODEW
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
        public int dmICMMethod;
        public int dmICMIntent;
        public int dmMediaType;
        public int dmDitherType;
        public int dmReserved1;
        public int dmReserved2;
        public int dmPanningWidth;
        public int dmPanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettingsW(string lpszDeviceName, int iModeNum, ref DEVMODEW lpDevMode);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettingsExW(
        string lpszDeviceName,
        ref DEVMODEW lpDevMode,
        IntPtr hwnd,
        uint dwflags,
        IntPtr lParam);

    public DisplayModeSpec? GetCurrentMode(string deviceName)
    {
        if (string.IsNullOrWhiteSpace(deviceName))
            return null;

        try
        {
            var cur = new DEVMODEW { dmSize = (short)Marshal.SizeOf<DEVMODEW>() };
            if (!EnumDisplaySettingsW(deviceName, ENUM_CURRENT_SETTINGS, ref cur))
                return null;

            return new DisplayModeSpec(
                deviceName,
                cur.dmPelsWidth,
                cur.dmPelsHeight,
                cur.dmBitsPerPel,
                cur.dmDisplayFrequency);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("DisplayRefresh.GetCurrentMode", ex, deviceName);
            return null;
        }
    }

    public DisplayModeSpec? FindHighestSupportedModeAtSameResolution(string deviceName, DisplayModeSpec currentMode)
    {
        if (string.IsNullOrWhiteSpace(deviceName))
            return null;

        try
        {
            DisplayModeSpec best = currentMode;
            int modeNum = 0;
            while (modeNum < 1024)
            {
                var mode = new DEVMODEW { dmSize = (short)Marshal.SizeOf<DEVMODEW>() };
                if (!EnumDisplaySettingsW(deviceName, modeNum, ref mode))
                    break;
                modeNum++;

                if (mode.dmPelsWidth == currentMode.Width
                    && mode.dmPelsHeight == currentMode.Height
                    && mode.dmBitsPerPel == currentMode.BitsPerPel
                    && mode.dmDisplayFrequency > best.FrequencyHz
                    && mode.dmDisplayFrequency <= 600)
                {
                    best = new DisplayModeSpec(
                        deviceName,
                        mode.dmPelsWidth,
                        mode.dmPelsHeight,
                        mode.dmBitsPerPel,
                        mode.dmDisplayFrequency);
                }
            }

            return best;
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("DisplayRefresh.EnumModes", ex, deviceName);
            return null;
        }
    }

    public bool TestMode(DisplayModeSpec mode, out int nativeCode)
    {
        nativeCode = -1;
        try
        {
            if (!TryBuildTargetDevMode(mode, out var dm))
                return false;

            nativeCode = ChangeDisplaySettingsExW(mode.DeviceName, ref dm, IntPtr.Zero, CDS_TEST, IntPtr.Zero);
            return nativeCode == DISP_CHANGE_SUCCESSFUL;
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("DisplayRefresh.TestMode", ex, mode.Summary);
            return false;
        }
    }

    public bool ApplyMode(DisplayModeSpec mode, bool persistToRegistry, out int nativeCode)
    {
        nativeCode = -1;
        try
        {
            if (!TryBuildTargetDevMode(mode, out var dm))
                return false;

            uint flags = persistToRegistry ? CDS_UPDATEREGISTRY : 0u;
            nativeCode = ChangeDisplaySettingsExW(mode.DeviceName, ref dm, IntPtr.Zero, flags, IntPtr.Zero);
            return nativeCode == DISP_CHANGE_SUCCESSFUL;
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("DisplayRefresh.ApplyMode", ex, mode.Summary);
            return false;
        }
    }

    private static bool TryBuildTargetDevMode(DisplayModeSpec target, out DEVMODEW dm)
    {
        dm = new DEVMODEW { dmSize = (short)Marshal.SizeOf<DEVMODEW>() };
        if (!EnumDisplaySettingsW(target.DeviceName, ENUM_CURRENT_SETTINGS, ref dm))
            return false;

        dm.dmPelsWidth = target.Width;
        dm.dmPelsHeight = target.Height;
        if (target.BitsPerPel > 0)
            dm.dmBitsPerPel = target.BitsPerPel;
        dm.dmDisplayFrequency = target.FrequencyHz;
        dm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY
            | (target.BitsPerPel > 0 ? DM_BITSPERPEL : 0);
        return true;
    }
}

/// <summary>
/// Tek tıkla ekran yenileme hızı düzeltme akışı:
/// - Pilde çalışan laptopta engellenir.
/// - Önce CDS_TEST ile doğrulanır.
/// - Geçici uygulanır ve 15 saniyelik onay penceresi açılır.
/// - Kullanıcı 15 sn içinde onaylamazsa, iptal ederse veya hata oluşursa önceki görüntü moduna otomatik döner.
/// - Onaylandığında CDS_UPDATEREGISTRY ile kalıcı yapılır ve BackupManager yedeği kaydedilir.
/// </summary>
public static class DisplayRefreshService
{
    public const int ConfirmationTimeoutSeconds = 15;
    public const string BackupModuleId = "display_refresh_rate";

    public static bool CanOfferRefreshFix(HardwareSnapshot hw, DisplayDiagnostic display)
    {
        if (hw is null || display is null)
            return false;
        if (hw.IsOnBattery)
            return false;
        return display.IsUnderclocked && display.MaxSupportedHz > display.CurrentHz;
    }

    public static async Task<DisplayRefreshActionResult> TryApplyWithConfirmationAsync(
        IDisplayModeBackend backend,
        BackupManager backupManager,
        string deviceName,
        string friendlyName,
        bool isOnBattery,
        Func<DisplayModeSpec, DisplayModeSpec, CancellationToken, Task<DisplayConfirmDecision>> confirmPromptAsync,
        TimeSpan? confirmationTimeout = null)
    {
        ArgumentNullException.ThrowIfNull(backend);
        ArgumentNullException.ThrowIfNull(backupManager);
        ArgumentNullException.ThrowIfNull(confirmPromptAsync);

        if (isOnBattery)
            return new DisplayRefreshActionResult(false, Reverted: false, TimedOut: false, Strings.HzBatteryBlocked);

        if (string.IsNullOrWhiteSpace(deviceName))
            return new DisplayRefreshActionResult(false, Reverted: false, TimedOut: false, Strings.HzDeviceNotFound);

        DisplayModeSpec? current = backend.GetCurrentMode(deviceName);
        if (current is null)
            return new DisplayRefreshActionResult(false, Reverted: false, TimedOut: false, Strings.HzCurrentModeUnavailable);

        DisplayModeSpec? target = backend.FindHighestSupportedModeAtSameResolution(deviceName, current);
        if (target is null || target.FrequencyHz <= current.FrequencyHz)
        {
            return new DisplayRefreshActionResult(
                false,
                Reverted: false,
                TimedOut: false,
                Strings.HzAlreadyMaxFormat(current.FrequencyHz),
                PreviousMode: current,
                AppliedMode: current);
        }

        if (!backend.TestMode(target, out int testCode))
        {
            DiagnosticLog.Warn("DisplayRefresh.CdsTestFailed", $"Device={deviceName}, Target={target.Summary}, Code={testCode}");
            return new DisplayRefreshActionResult(
                false,
                Reverted: false,
                TimedOut: false,
                Strings.HzTestFailedFormat(target.FrequencyHz),
                PreviousMode: current);
        }

        if (!backend.ApplyMode(target, persistToRegistry: false, out int applyCode))
        {
            DiagnosticLog.Warn("DisplayRefresh.ApplyFailed", $"Device={deviceName}, Target={target.Summary}, Code={applyCode}");
            return new DisplayRefreshActionResult(
                false,
                Reverted: false,
                TimedOut: false,
                Strings.HzApplyFailedFormat(target.FrequencyHz),
                PreviousMode: current);
        }

        TimeSpan effectiveTimeout = confirmationTimeout ?? TimeSpan.FromSeconds(ConfirmationTimeoutSeconds);
        if (effectiveTimeout <= TimeSpan.Zero)
            effectiveTimeout = TimeSpan.FromSeconds(ConfirmationTimeoutSeconds);

        bool confirmed = false;
        bool timedOut = false;

        using (var cts = new CancellationTokenSource())
        using (var timeoutCts = new CancellationTokenSource())
        {
            try
            {
                Task<DisplayConfirmDecision> promptTask = confirmPromptAsync(current, target, cts.Token);
                Task timeoutTask = Task.Delay(effectiveTimeout, timeoutCts.Token);
                Task finished = await Task.WhenAny(promptTask, timeoutTask);

                if (finished == promptTask)
                {
                    timeoutCts.Cancel();
                    var decision = await promptTask;
                    confirmed = decision == DisplayConfirmDecision.Confirmed;
                    timedOut = decision == DisplayConfirmDecision.TimedOut
                        || (!confirmed && cts.IsCancellationRequested);
                }
                else
                {
                    timedOut = true;
                    cts.Cancel();
                }
            }
            catch (OperationCanceledException)
            {
                confirmed = false;
                timedOut = true;
            }
            catch (Exception ex)
            {
                DiagnosticLog.Error("DisplayRefresh.ConfirmPrompt", ex);
                confirmed = false;
            }
        }

        if (confirmed)
        {
            if (!backend.ApplyMode(target, persistToRegistry: true, out int persistCode))
            {
                DiagnosticLog.Warn("DisplayRefresh.PersistFailed", $"Device={deviceName}, Target={target.Summary}, Code={persistCode}");
                backend.ApplyMode(current, persistToRegistry: true, out _);
                return new DisplayRefreshActionResult(
                    false,
                    Reverted: true,
                    TimedOut: false,
                    Strings.HzPersistFailedRevertedFormat(current.FrequencyHz),
                    PreviousMode: current);
            }

            var backup = new OptimizationBackup
            {
                ModuleId = BackupModuleId,
                ModuleTitle = Strings.HzBackupTitle,
                CreatedAt = DateTime.Now,
                RequiresAdmin = false,
                DisplayModeEntries = new List<DisplayModeBackupEntry>
                {
                    new()
                    {
                        DeviceName = current.DeviceName,
                        FriendlyName = string.IsNullOrWhiteSpace(friendlyName) ? current.DeviceName : friendlyName,
                        Width = current.Width,
                        Height = current.Height,
                        BitsPerPel = current.BitsPerPel,
                        OriginalHz = current.FrequencyHz,
                        TargetHz = target.FrequencyHz,
                        SourceModuleId = BackupModuleId
                    }
                }
            };

            string? savedPath = null;
            try
            {
                savedPath = backupManager.SaveBackup(backup);
            }
            catch (Exception ex)
            {
                DiagnosticLog.Warn("DisplayRefresh.SaveBackup", ex);
            }

            return new DisplayRefreshActionResult(
                Success: true,
                Reverted: false,
                TimedOut: false,
                Message: Strings.HzConfirmedFormat(current.FrequencyHz, target.FrequencyHz),
                BackupFilePath: savedPath,
                PreviousMode: current,
                AppliedMode: target);
        }

        // Kullanıcı iptal etti veya 15 saniye içinde onaylamadı -> önceki moda garantili geri dönüş
        bool restored = backend.ApplyMode(current, persistToRegistry: true, out int revertCode);
        if (!restored)
            DiagnosticLog.Error("DisplayRefresh.RevertFailed", new InvalidOperationException($"Code={revertCode}, Mode={current.Summary}"));

        string revertMsg = timedOut
            ? Strings.HzTimedOutRevertedFormat(current.FrequencyHz)
            : Strings.HzCancelledRevertedFormat(current.FrequencyHz);

        return new DisplayRefreshActionResult(
            Success: false,
            Reverted: restored,
            TimedOut: timedOut,
            Message: revertMsg,
            PreviousMode: current);
    }

    public static bool RestoreBackupEntry(DisplayModeBackupEntry entry, IDisplayModeBackend? backend = null)
    {
        if (entry is null || string.IsNullOrWhiteSpace(entry.DeviceName) || entry.OriginalHz <= 0)
            return false;

        var activeBackend = backend ?? new Win32DisplayModeBackend();
        var spec = new DisplayModeSpec(
            entry.DeviceName,
            entry.Width,
            entry.Height,
            entry.BitsPerPel,
            entry.OriginalHz);

        if (!activeBackend.TestMode(spec, out _))
            return false;

        return activeBackend.ApplyMode(spec, persistToRegistry: true, out _);
    }
}
