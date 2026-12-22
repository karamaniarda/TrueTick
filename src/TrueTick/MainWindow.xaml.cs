using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using TrueTick.Services;
using TrueTick.Services.Modules;
using TrueTick.Views;

namespace TrueTick;

public partial class MainWindow : Window
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;
    private const int WM_GETMINMAXINFO = 0x0024;
    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
    private const int CCHDEVICENAME = 32;
    private const int ENUM_CURRENT_SETTINGS = -1;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEXW
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCHDEVICENAME)]
        public string szDevice;
    }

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

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MONITORINFOEXW lpmi);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettingsW(string lpszDeviceName, int iModeNum, ref DEVMODEW lpDevMode);

    private const double FixedWindowWidth = 1160.0;
    private const double FixedWindowHeight = 720.0;

    private sealed record RailTabVisualSet(
        Color AccentColor,
        Color MutedIconColor,
        Brush ActiveFill,
        Brush ActiveBorder,
        Brush HoverFill,
        Brush HoverBorder,
        Brush MutedIconBrush,
        Brush LitIconBrush);

    private readonly AppSession _session;
    private readonly RailTabVisualSet[] _railTabVisuals;
    private readonly Brush _railTextActive;
    private readonly Brush _railTextDefault;
    private readonly DispatcherTimer _toastTimer;
    private readonly DispatcherTimer _recentAppliedTimer;
    private readonly DispatcherTimer _detailCopyResetTimer;
    private readonly List<string> _logLines = new();
    private readonly SemaphoreSlim _opLock = new(1, 1);
    private readonly SystemHealthService _healthService = new();
    private readonly List<double> _mouseTestTimestampsUs = new();
    private DispatcherTimer? _mouseTestTimer;
    private HwndSource? _hwndSource;
    private bool _wndProcHooked;
    private bool _mouseRawInputActive;
    private int _mouseTestRemaining;
    private int _activeTabIndex = -1;
    private int _tabAnimationGeneration;
    private bool _pendingRebootCloseAcknowledged;
    private CancellationTokenSource? _timerJitterCts;

    private string? _openDetailModuleId;
    private TaskCompletionSource<bool>? _dryRunTcs;
    private bool _hasScannedGames;
    private bool _hasScannedStartup;
    private bool _hasScannedMsi;
    private bool _hasScannedTempCategories;
    private bool _hasScannedDiagnosticsExtras;
    private int _lastPostActionCount;
    private bool _lastPostActionRequiresReboot;
    private int _shellRenderPending;
    private IntPtr _lastMonitorHandle;

    public MainWindow()
    {
        InitializeComponent();
        _railTextActive = (Brush)FindResource("RailTextActive");
        _railTextDefault = (Brush)FindResource("RailTextDefault");
        _railTabVisuals = BuildRailTabVisualCache();
        TxtRailVersionFooter.Text = Strings.RailPortableFooterFormat(AppInfo.ShortDisplayVersion);
        TxtRailVersionFooter.ToolTip = AppInfo.DisplayVersion;

        _session = new AppSession();
        _session.Changed += OnSessionChanged;

        BindViews();

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ToastBorder.Visibility = Visibility.Collapsed;
        };

        _recentAppliedTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.6) };
        _recentAppliedTimer.Tick += (_, _) =>
        {
            _recentAppliedTimer.Stop();
            _session.SetRecentApplied(null, isBulk: false);
        };

        _detailCopyResetTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        _detailCopyResetTimer.Tick += (_, _) =>
        {
            _detailCopyResetTimer.Stop();
            BtnDetailCopyDiff.Content = Strings.DetailCopyDiffButton;
        };

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        LocationChanged += (_, _) => SyncActiveMonitorFrameRate(force: false);
        StateChanged += OnWindowStateChanged;
        Closing += OnWindowClosing;
    }

    private void BindViews()
    {
        OverviewViewControl.BindSession(_session);
        OverviewViewControl.RescanRequested += () =>
            SafeAsync.Run("MainWindow.Rescan", () => RunFullRefreshAsync(Strings.LogTriggerManualScan), OnAsyncError, Dispatcher);
        OverviewViewControl.CopyReportRequested += () =>
            SafeAsync.Run("MainWindow.CopyReport", CopyReportAsync, OnAsyncError, Dispatcher);
        OverviewViewControl.ExportReportRequested += () =>
            SafeAsync.Run("MainWindow.ExportReport", ExportReportAsync, OnAsyncError, Dispatcher);
        OverviewViewControl.ApplyRecommendedRequested += () =>
            SafeAsync.Run("MainWindow.ApplyRecommended", ApplyRecommendedAsync, OnAsyncError, Dispatcher);
        OverviewViewControl.FindingActionRequested += ExecuteFindingAction;
        OverviewViewControl.NavigateDiagnosticsRequested += () => SelectTab(2);

        OptimizationsViewControl.BindSession(_session);
        OptimizationsViewControl.ApplyModuleRequested += moduleId =>
            SafeAsync.Run("MainWindow.ApplyModule", () => ApplySingleModuleAsync(moduleId), OnAsyncError, Dispatcher);
        OptimizationsViewControl.RevertModuleRequested += moduleId =>
            SafeAsync.Run("MainWindow.RevertModule", () => RevertSingleModuleAsync(moduleId), OnAsyncError, Dispatcher);
        OptimizationsViewControl.ModuleInfoRequested += PopulateDetailModal;
        OptimizationsViewControl.ApplyRecommendedRequested += () =>
            SafeAsync.Run("MainWindow.ApplyRecommended", ApplyRecommendedAsync, OnAsyncError, Dispatcher);
        OptimizationsViewControl.ExportProfileRequested += ExportProfile;
        OptimizationsViewControl.ImportProfileRequested += () =>
            SafeAsync.Run("MainWindow.ImportProfile", ImportProfileAsync, OnAsyncError, Dispatcher);
        OptimizationsViewControl.DirectXSegmentSelected += () =>
        {
            if (!_hasScannedGames)
                SafeAsync.Run("MainWindow.InitialGameScan", () => ScanInstalledGamesAsync(showToast: false), OnAsyncError, Dispatcher);
        };
        OptimizationsViewControl.ScanGamesRequested += () =>
            SafeAsync.Run("MainWindow.ScanGames", () => ScanInstalledGamesAsync(showToast: true), OnAsyncError, Dispatcher);
        OptimizationsViewControl.AddGameFolderRequested += () =>
            SafeAsync.Run("MainWindow.AddGameFolder", AddGameFolderAsync, OnAsyncError, Dispatcher);
        OptimizationsViewControl.AddManualGameRequested += () =>
            SafeAsync.Run("MainWindow.AddManualGame", AddManualGameAsync, OnAsyncError, Dispatcher);
        OptimizationsViewControl.ChangeGameExeRequested += gameId =>
            SafeAsync.Run("MainWindow.ChangeGameExe", () => ChangeGameExeAsync(gameId), OnAsyncError, Dispatcher);
        OptimizationsViewControl.RemoveManualGameRequested += gameId =>
            SafeAsync.Run("MainWindow.RemoveManualGame", () => RemoveManualGameAsync(gameId), OnAsyncError, Dispatcher);
        OptimizationsViewControl.ToggleGameDirectXFlagRequested += (gameId, tokenKey) =>
            SafeAsync.Run("MainWindow.ToggleDirectXFlag", () => ToggleGameDirectXFlagAsync(gameId, tokenKey), OnAsyncError, Dispatcher);

        DiagnosticsViewControl.BindSession(_session);
        DiagnosticsViewControl.StartTimerJitterTestRequested += () =>
            SafeAsync.Run("MainWindow.TimerJitter", RunTimerJitterTestAsync, OnAsyncError, Dispatcher);
        DiagnosticsViewControl.StartMousePollingTestRequested += StartMousePollingTest;
        DiagnosticsViewControl.ScanEventDriverRequested += () =>
            SafeAsync.Run("MainWindow.EventDriverScan", ScanEventAndDriverDiagnosticsAsync, OnAsyncError, Dispatcher);
        DiagnosticsViewControl.RefreshMsiRequested += () =>
            SafeAsync.Run("MainWindow.RefreshMsi", () => ScanMsiDiagnosticsAsync(showToast: true), OnAsyncError, Dispatcher);
        DiagnosticsViewControl.MsiSegmentSelected += () =>
        {
            if (!_hasScannedMsi)
                SafeAsync.Run("MainWindow.InitialMsiScan", () => ScanMsiDiagnosticsAsync(showToast: false), OnAsyncError, Dispatcher);
        };

        MaintenanceViewControl.BindSession(_session);
        MaintenanceViewControl.ApplyModuleRequested += moduleId =>
            SafeAsync.Run("MainWindow.ApplyMaintenance", () => ApplySingleModuleAsync(moduleId), OnAsyncError, Dispatcher);
        MaintenanceViewControl.RevertModuleRequested += moduleId =>
            SafeAsync.Run("MainWindow.RevertMaintenance", () => RevertSingleModuleAsync(moduleId), OnAsyncError, Dispatcher);
        MaintenanceViewControl.ModuleInfoRequested += PopulateDetailModal;
        MaintenanceViewControl.RefreshStartupRequested += () =>
            SafeAsync.Run("MainWindow.RefreshStartup", () => ScanStartupAuditAsync(showToast: true), OnAsyncError, Dispatcher);
        MaintenanceViewControl.ToggleStartupEntryRequested += (entry, enable) =>
            SafeAsync.Run("MainWindow.ToggleStartup", () => ToggleStartupEntryAsync(entry, enable), OnAsyncError, Dispatcher);
        MaintenanceViewControl.CleanupSegmentSelected += () =>
        {
            if (!_hasScannedTempCategories)
                SafeAsync.Run("MainWindow.InitialTempScan", () => ScanTempCleanupCategoriesAsync(showToast: false), OnAsyncError, Dispatcher);
        };
        MaintenanceViewControl.ScanTempCategoriesRequested += () =>
            SafeAsync.Run("MainWindow.ScanTempCategories", () => ScanTempCleanupCategoriesAsync(showToast: true), OnAsyncError, Dispatcher);
        MaintenanceViewControl.CleanSelectedTempRequested += selected =>
            SafeAsync.Run("MainWindow.CleanSelectedTemp", () => CleanSelectedTempCategoriesAsync(selected), OnAsyncError, Dispatcher);
        MaintenanceViewControl.RunHealthQuickCheckRequested += () =>
            SafeAsync.Run("MainWindow.HealthQuickCheck", RunHealthQuickCheckAsync, OnAsyncError, Dispatcher);
        MaintenanceViewControl.RunHealthDeepVerifyRequested += () =>
            SafeAsync.Run("MainWindow.HealthDeepVerify", RunHealthDeepVerifyAsync, OnAsyncError, Dispatcher);
        MaintenanceViewControl.CancelHealthVerifyRequested += CancelHealthVerifyOnly;
        MaintenanceViewControl.RunHealthRepairRequested += () =>
            SafeAsync.Run("MainWindow.HealthRepair", RunHealthRepairAsync, OnAsyncError, Dispatcher);

        BackupsViewControl.BindSession(_session);
        BackupsViewControl.RestoreSelectedRequested += selected =>
            SafeAsync.Run("MainWindow.RestoreSelected", () => RestoreSelectedBackupAsync(selected), OnAsyncError, Dispatcher);
        BackupsViewControl.RestoreAllRequested += () =>
            SafeAsync.Run("MainWindow.RestoreAll", RestoreAllBackupsAsync, OnAsyncError, Dispatcher);
        BackupsViewControl.RevertSingleModuleRequested += moduleId =>
            SafeAsync.Run("MainWindow.RevertSingleFromBackup", () => RevertSingleModuleAsync(moduleId), OnAsyncError, Dispatcher);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            int useDark = 1;
            _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));

            int cornerPref = DWMWCP_ROUND;
            _ = DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));

            if (!_wndProcHooked)
            {
                _hwndSource = HwndSource.FromHwnd(hwnd);
                _hwndSource?.AddHook(WndProc);
                _wndProcHooked = _hwndSource is not null;
            }

            ApplyDpiTextFormatting(VisualTreeHelper.GetDpi(this));
            ApplyFixedWindowBounds();
            SyncActiveMonitorFrameRate(force: true);
        }
        catch { }
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        ApplyDpiTextFormatting(newDpi);
        ApplyFixedWindowBounds();
        SyncActiveMonitorFrameRate(force: true);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => PositionRailIndicatorForTab(_activeTabIndex, animate: false));
    }

    private void SyncActiveMonitorFrameRate(bool force = false)
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero)
                return;

            IntPtr hMon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            if (hMon == IntPtr.Zero)
                return;
            if (!force && hMon == _lastMonitorHandle)
                return;

            _lastMonitorHandle = hMon;
            UiMotionHelper.SetActiveMonitorFrameRate(QueryMonitorRefreshRate(hMon));
        }
        catch
        {
            UiMotionHelper.SetActiveMonitorFrameRate(UiMotionHelper.DesiredFrameRate);
        }
    }

    private static int QueryMonitorRefreshRate(IntPtr hMonitor)
    {
        var mi = new MONITORINFOEXW { cbSize = Marshal.SizeOf<MONITORINFOEXW>() };
        if (!GetMonitorInfoW(hMonitor, ref mi) || string.IsNullOrWhiteSpace(mi.szDevice))
            return UiMotionHelper.DesiredFrameRate;

        var dm = new DEVMODEW { dmSize = (short)Marshal.SizeOf<DEVMODEW>() };
        if (!EnumDisplaySettingsW(mi.szDevice, ENUM_CURRENT_SETTINGS, ref dm) || dm.dmDisplayFrequency <= 1)
            return UiMotionHelper.DesiredFrameRate;

        return Math.Clamp(dm.dmDisplayFrequency, UiMotionHelper.MinMonitorFrameRate, UiMotionHelper.MaxMonitorFrameRate);
    }

    private void ApplyFixedWindowBounds()
    {
        var work = SystemParameters.WorkArea;
        double targetW = FixedWindowWidth;
        double targetH = FixedWindowHeight;
        bool clamped = false;

        if (work.Width > 0 && work.Width < FixedWindowWidth)
        {
            targetW = Math.Max(800.0, Math.Floor(work.Width - 16.0));
            clamped = true;
        }
        if (work.Height > 0 && work.Height < FixedWindowHeight)
        {
            targetH = Math.Max(540.0, Math.Floor(work.Height - 16.0));
            clamped = true;
        }

        MinWidth = targetW;
        MaxWidth = targetW;
        Width = targetW;
        MinHeight = targetH;
        MaxHeight = targetH;
        Height = targetH;

        if (clamped)
        {
            Left = work.Left + Math.Max(0, (work.Width - targetW) / 2.0);
            Top = work.Top + Math.Max(0, (work.Height - targetH) / 2.0);
        }
    }

    private void ApplyDpiTextFormatting(DpiScale dpi)
    {
        var mode = Math.Abs(dpi.DpiScaleX - 1.0) < 0.01
            ? TextFormattingMode.Display
            : TextFormattingMode.Ideal;
        TextOptions.SetTextFormattingMode(this, mode);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            WindowState = WindowState.Normal;
            return;
        }

        WindowOuterBorder.BorderThickness = new Thickness(1);
        if (WindowState == WindowState.Normal)
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => PositionRailIndicatorForTab(_activeTabIndex, animate: false));
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        UpdateRoleIndicator();
        UpdateLanguageToggleVisuals(animate: false);
        TxtStatusLogLabel.Text = Strings.RailLogButtonFormat(_logLines.Count);
        TxtRailVersionFooter.Text = Strings.RailPortableFooterFormat(AppInfo.ShortDisplayVersion);

        SelectTab(0, animate: false);
        OptimizationsViewControl.SelectSegment(0);
        Activate();

        if (_session.Elevation.IsCrossAccountElevation)
        {
            AppendLog(Strings.LogWarnPrefixFormat(Strings.CrossAccountHkcuLockReason));
            ShowToast(Strings.CrossAccountHkcuLockReason, isError: false, isWarning: true);
        }

        // Açılış taraması ve 900 ms vektör LogoIntroOverlay tam paralel çalışır (0 ms yapay bekleme)
        SafeAsync.Run("MainWindow.OnLoaded", () => RunFullRefreshAsync(Strings.LogTriggerStartupScan), OnAsyncError, Dispatcher);

        var welcomeState = WelcomeStateService.LoadState();
        bool showWelcome = WelcomeStateService.ShouldShowWelcome(welcomeState.LastWelcomeVersion, AppInfo.Version);
        UiMotionHelper.AnimateLogoIntro(LogoIntroOverlay, LogoIntroContent, onCompleted: () =>
        {
            if (showWelcome && !Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
            {
                WelcomeModalOverlay.Visibility = Visibility.Visible;
                UiMotionHelper.AnimateModalOpen(WelcomeModalOverlay, WelcomeModalCard);
            }
        });
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
            return;
        if (Interlocked.Exchange(ref _shellRenderPending, 1) != 0)
            return;

        _ = Dispatcher.InvokeAsync(() =>
        {
            Interlocked.Exchange(ref _shellRenderPending, 0);
            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
                return;
            RenderShellFromSession();
        });
    }

    private void RenderShellFromSession()
    {
        TxtRailVersionFooter.Text = Strings.RailPortableFooterFormat(AppInfo.ShortDisplayVersion);

        int availableOptCount = _session.Modules.Count(m =>
            m.Tier == ModuleTier.Recommended && m.AutoRecommended && !m.IsHkcuLocked && m.State == ModuleState.Improvable);
        if (availableOptCount > 0)
        {
            TxtOptCountBadge.Text = availableOptCount.ToString();
            BadgeOptCount.Visibility = Visibility.Visible;
        }
        else
        {
            BadgeOptCount.Visibility = Visibility.Collapsed;
        }

        var drifted = _session.GetDriftedModules();
        if (drifted.Count > 0)
        {
            TxtStatusDriftLabel.Text = Strings.StatusDriftCountFormat(drifted.Count);
            BtnStatusRepairDrift.IsEnabled = !_session.IsOperationBusy;
            PanelRailDrift.Visibility = Visibility.Visible;
        }
        else
        {
            PanelRailDrift.Visibility = Visibility.Collapsed;
        }

        PanelRailReboot.Visibility = _session.PendingReboot ? Visibility.Visible : Visibility.Collapsed;

        if (!string.IsNullOrWhiteSpace(_openDetailModuleId) && DetailModalOverlay.Visibility == Visibility.Visible)
            PopulateDetailModal(_openDetailModuleId);
        if (ProofModalOverlay.Visibility == Visibility.Visible)
            PopulateProofModal();

        if (!_session.PendingReboot)
        {
            _pendingRebootCloseAcknowledged = false;
            if (PanelPostActionBar.Visibility == Visibility.Visible
                && (_lastPostActionRequiresReboot || _session.NetChangedModuleIds.Count == 0))
            {
                PanelPostActionBar.Visibility = Visibility.Collapsed;
                BtnPostActionRestart.Visibility = Visibility.Collapsed;
                TxtPostActionSummary.ToolTip = null;
                _lastPostActionRequiresReboot = false;
                _lastPostActionCount = 0;
            }
        }

        if (PanelPostActionBar.Visibility == Visibility.Visible && _lastPostActionCount > 0)
        {
            TxtPostActionSummary.Text = _lastPostActionRequiresReboot
                ? Strings.PostActionRebootFormat(_lastPostActionCount)
                : Strings.PostActionImmediateFormat(_lastPostActionCount);
            TxtPostActionSummary.ToolTip = _session.BuildPostActionToolTip();
            BtnPostActionRestart.Visibility = _lastPostActionRequiresReboot ? Visibility.Visible : Visibility.Collapsed;
        }

        TxtStatusLogLabel.Text = Strings.RailLogButtonFormat(_logLines.Count);
        RefreshBackupCountBadgeAsync();
    }

    private void RefreshBackupCountBadgeAsync()
    {
        var mgr = _session.BackupManager;
        _ = Task.Run(() =>
        {
            int activeCount = mgr.ListBackups().Count(b => !b.IsRestored);
            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
                return;
            _ = Dispatcher.InvokeAsync(() =>
            {
                if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
                    return;
                if (activeCount > 0)
                {
                    TxtBackupCountBadge.Text = activeCount.ToString();
                    BadgeBackupCount.Visibility = Visibility.Visible;
                }
                else
                {
                    BadgeBackupCount.Visibility = Visibility.Collapsed;
                }
            });
        });
    }

    private void UpdateLanguageToggleVisuals(bool animate = true)
    {
        bool isEn = LocalizationService.IsEnglish;
        var activeFg = (Brush)FindResource("RailTextActive");
        var inactiveFg = (Brush)FindResource("TextMuted");

        BtnLangTr.Foreground = isEn ? inactiveFg : activeFg;
        BtnLangEn.Foreground = isEn ? activeFg : inactiveFg;

        double halfWidth = LangToggleGrid.ActualWidth > 0 ? LangToggleGrid.ActualWidth / 2.0 : 31.0;
        UiMotionHelper.AnimateSlidingPill(LangTogglePill, isEn ? halfWidth : 0.0, targetWidth: 0, animate: animate);
    }

    private void SwitchLanguage(AppLanguage language)
    {
        if (LocalizationService.CurrentLanguage == language)
            return;

        LocalizationService.SetLanguage(language, persist: true);
        UpdateLanguageToggleVisuals(animate: true);
        _session.InvalidateScanFreshness();
        _session.RefreshForLanguageChange();
        RenderShellFromSession();
    }

    private void BtnLangTr_Click(object sender, RoutedEventArgs e) => SwitchLanguage(AppLanguage.Tr);
    private void BtnLangEn_Click(object sender, RoutedEventArgs e) => SwitchLanguage(AppLanguage.En);

    private void OnAsyncError(Exception ex)
    {
        AppendLog(Strings.LogErrorPrefixFormat(ex.Message));
        ShowToast(Strings.UnexpectedErrorToastFormat(ex.Message), isError: true);
    }

    private void UpdateRoleIndicator()
    {
        bool isAdmin = OptimizationEngine.IsAdministrator();
        bool isCrossAccount = _session.Elevation.IsCrossAccountElevation;
        BadgeTopCrossAccount.Visibility = isAdmin && isCrossAccount ? Visibility.Visible : Visibility.Collapsed;
        BadgeTopAdmin.Visibility = isAdmin && !isCrossAccount ? Visibility.Visible : Visibility.Collapsed;
        BtnTopAdminPill.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;
    }

    private Button GetRailButton(int index) => index switch
    {
        0 => BtnTabOverview,
        1 => BtnTabOptimizations,
        2 => BtnTabDiagnostics,
        3 => BtnTabMaintenance,
        _ => BtnTabBackups
    };

    private TextBlock GetRailIcon(int index) => index switch
    {
        0 => TxtIconOverview,
        1 => TxtIconOptimizations,
        2 => TxtIconDiagnostics,
        3 => TxtIconMaintenance,
        _ => TxtIconBackups
    };

    private Color GetTabAccentColor(int index) =>
        _railTabVisuals[Math.Clamp(index, 0, _railTabVisuals.Length - 1)].AccentColor;

    private RailTabVisualSet[] BuildRailTabVisualCache()
    {
        Color railBg = ((SolidColorBrush)FindResource("BgRail")).Color;
        Color[] accents =
        {
            (Color)FindResource("TabColorOverview"),
            (Color)FindResource("TabColorOptimizations"),
            (Color)FindResource("TabColorDiagnostics"),
            (Color)FindResource("TabColorMaintenance"),
            (Color)FindResource("TabColorBackups")
        };

        var cache = new RailTabVisualSet[accents.Length];
        for (int i = 0; i < accents.Length; i++)
        {
            Color accent = accents[i];
            Color muted = BlendColor(accent, railBg, 0.50);

            var activeFill = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5),
                EndPoint = new Point(1, 0.5)
            };
            activeFill.GradientStops.Add(new GradientStop(Color.FromArgb(0x2C, accent.R, accent.G, accent.B), 0.0));
            activeFill.GradientStops.Add(new GradientStop(Color.FromArgb(0x0A, accent.R, accent.G, accent.B), 1.0));
            activeFill.Freeze();

            var activeBorder = new SolidColorBrush(Color.FromArgb(0x4C, accent.R, accent.G, accent.B));
            activeBorder.Freeze();

            var hoverFill = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5),
                EndPoint = new Point(1, 0.5)
            };
            hoverFill.GradientStops.Add(new GradientStop(Color.FromArgb(0x1D, accent.R, accent.G, accent.B), 0.0));
            hoverFill.GradientStops.Add(new GradientStop(Color.FromArgb(0x06, accent.R, accent.G, accent.B), 1.0));
            hoverFill.Freeze();

            var hoverBorder = new SolidColorBrush(Color.FromArgb(0x32, accent.R, accent.G, accent.B));
            hoverBorder.Freeze();

            var mutedIconBrush = new SolidColorBrush(muted);
            mutedIconBrush.Freeze();

            var litIconBrush = new SolidColorBrush(accent);
            litIconBrush.Freeze();

            cache[i] = new RailTabVisualSet(
                accent,
                muted,
                activeFill,
                activeBorder,
                hoverFill,
                hoverBorder,
                mutedIconBrush,
                litIconBrush);
        }

        return cache;
    }

    private static Color BlendColor(Color fg, Color bg, double fgWeight)
    {
        byte r = (byte)Math.Clamp(Math.Round((fg.R * fgWeight) + (bg.R * (1.0 - fgWeight))), 0, 255);
        byte g = (byte)Math.Clamp(Math.Round((fg.G * fgWeight) + (bg.G * (1.0 - fgWeight))), 0, 255);
        byte b = (byte)Math.Clamp(Math.Round((fg.B * fgWeight) + (bg.B * (1.0 - fgWeight))), 0, 255);
        return Color.FromRgb(r, g, b);
    }

    private void ApplyPassiveRailTabVisual(int index, bool isHovered, bool animateIcon)
    {
        var btn = GetRailButton(index);
        var icon = GetRailIcon(index);
        var vis = _railTabVisuals[index];

        btn.Background = isHovered ? vis.HoverFill : Brushes.Transparent;
        btn.BorderBrush = isHovered ? vis.HoverBorder : Brushes.Transparent;
        btn.Foreground = isHovered ? _railTextActive : _railTextDefault;
        btn.FontWeight = FontWeights.Medium;
        UiMotionHelper.AnimateIconForeground(icon, isHovered ? vis.AccentColor : vis.MutedIconColor, animate: animateIcon);
    }

    private void RailTab_HoverChanged(object sender, MouseEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string tagStr || !int.TryParse(tagStr, out int index))
            return;
        if (index < 0 || index >= _railTabVisuals.Length || index == _activeTabIndex)
            return;

        ApplyPassiveRailTabVisual(index, isHovered: btn.IsMouseOver, animateIcon: true);
    }

    private void PositionRailIndicatorForTab(int index, bool animate)
    {
        if (index < 0 || index > 4)
            return;

        var btn = GetRailButton(index);
        if (!btn.IsLoaded || btn.ActualHeight <= 0 || !RailNavContainer.IsLoaded)
            return;

        try
        {
            var pt = btn.TransformToAncestor(RailNavContainer).Transform(new Point(0, 0));
            double targetY = pt.Y + Math.Max(0, (btn.ActualHeight - RailActiveIndicator.Height) / 2.0);
            UiMotionHelper.AnimateRailIndicator(
                RailActiveIndicator,
                targetY,
                GetTabAccentColor(index),
                trail1: RailTrailDroplet1,
                trail2: RailTrailDroplet2,
                animate: animate);
        }
        catch { }
    }

    private void SyncTabTJunctionLines(Color tabColor, bool animate)
    {
        Color topStrong = Color.FromArgb(0xD2, tabColor.R, tabColor.G, tabColor.B);
        Color topMid = Color.FromArgb(0x52, tabColor.R, tabColor.G, tabColor.B);
        Color railStrong = Color.FromArgb(0xCC, tabColor.R, tabColor.G, tabColor.B);
        Color railMid = Color.FromArgb(0x48, tabColor.R, tabColor.G, tabColor.B);

        UiMotionHelper.AnimateGradientStopColor(TopSyncStop0, topStrong, UiMotionHelper.TabSyncLineDurationMs, animate);
        UiMotionHelper.AnimateGradientStopColor(TopSyncStop1, topMid, UiMotionHelper.TabSyncLineDurationMs, animate);
        UiMotionHelper.AnimateGradientStopColor(RailSyncStop0, railStrong, UiMotionHelper.TabSyncLineDurationMs, animate);
        UiMotionHelper.AnimateGradientStopColor(RailSyncStop1, railMid, UiMotionHelper.TabSyncLineDurationMs, animate);
    }

    private void SelectTab(int index, bool animate = true)
    {
        int prevIndex = _activeTabIndex;
        bool changed = prevIndex != index;
        int direction = prevIndex < 0 ? 1 : (index >= prevIndex ? 1 : -1);
        _activeTabIndex = index;

        if (_mouseRawInputActive && index != 2)
            StopMousePollingTest(finalizeResult: false);

        OverviewViewControl.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        OptimizationsViewControl.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        DiagnosticsViewControl.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
        MaintenanceViewControl.Visibility = index == 3 ? Visibility.Visible : Visibility.Collapsed;
        BackupsViewControl.Visibility = index == 4 ? Visibility.Visible : Visibility.Collapsed;

        var activeVis = _railTabVisuals[index];

        for (int i = 0; i < 5; i++)
        {
            var btn = GetRailButton(i);
            var icon = GetRailIcon(i);
            if (i == index)
            {
                btn.Background = activeVis.ActiveFill;
                btn.BorderBrush = activeVis.ActiveBorder;
                btn.Foreground = _railTextActive;
                btn.FontWeight = FontWeights.SemiBold;
                UiMotionHelper.AnimateIconForeground(icon, activeVis.AccentColor, animate: animate && changed);
            }
            else
            {
                ApplyPassiveRailTabVisual(i, isHovered: btn.IsMouseOver, animateIcon: animate && changed);
            }
        }

        SyncTabTJunctionLines(activeVis.AccentColor, animate: animate && changed);

        UIElement activeControl = index switch
        {
            0 => OverviewViewControl,
            1 => OptimizationsViewControl,
            2 => DiagnosticsViewControl,
            3 => MaintenanceViewControl,
            _ => BackupsViewControl
        };

        bool doTabEntrance = changed && animate;
        if (doTabEntrance && UiMotionHelper.ShouldAnimate())
            UiMotionHelper.PrepareTabEntrance(activeControl, direction);
        else if (doTabEntrance)
            UiMotionHelper.AnimateTabEntrance(activeControl, direction);

        int generation = ++_tabAnimationGeneration;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (_tabAnimationGeneration != generation || _activeTabIndex != index)
                return;

            PositionRailIndicatorForTab(index, animate: animate && changed);
            if (doTabEntrance && UiMotionHelper.ShouldAnimate() && activeControl.Visibility == Visibility.Visible)
                UiMotionHelper.AnimateTabEntrance(activeControl, direction);
        });

        if (index == 2 && !_hasScannedDiagnosticsExtras)
            SafeAsync.Run("MainWindow.DiagExtras", RefreshDiagnosticsStripExtrasAsync, OnAsyncError, Dispatcher);

        if (index == 3 && !_hasScannedStartup)
            SafeAsync.Run("MainWindow.InitialStartupScan", () => ScanStartupAuditAsync(showToast: false), OnAsyncError, Dispatcher);
    }

    private void AppendLog(string message, bool foldConsecutive = false)
    {
        DateTime now = DateTime.Now;
        if (foldConsecutive)
        {
            AppSession.AppendOrFoldLogLineCore(_logLines, message, now, 300);
            _session.AppendOrFoldSessionLogLine(message, now);
        }
        else
        {
            string line = $"[{now:HH:mm:ss}] {message}";
            _logLines.Add(line);
            if (_logLines.Count > 300)
                _logLines.RemoveAt(0);
            _session.AppendSessionLogLine(line);
        }

        if (LogModalOverlay.Visibility == Visibility.Visible)
        {
            TxtLogConsole.Text = string.Join(Environment.NewLine, _logLines);
            TxtLogConsole.ScrollToEnd();
        }
        TxtStatusLogLabel.Text = Strings.RailLogButtonFormat(_logLines.Count);
    }

    private void ShowToast(string message, bool isError = false, bool isWarning = false)
    {
        TxtToastText.Text = message;
        TxtToastIcon.Text = isError ? "\uE783" : (isWarning ? "\uE7BA" : "\uE73E");
        TxtToastIcon.Foreground = (Brush)FindResource(isError ? "StatusErrFg" : (isWarning ? "StatusWarnFg" : "StatusOkFg"));
        ToastBorder.Visibility = Visibility.Visible;
        UiMotionHelper.AnimateSlideUpFadeIn(ToastBorder, 150);
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void HandleOperationFeedback(OperationResult res)
    {
        if (res.RequiresElevation)
            ShowToast(res.Message + Strings.ElevationHintSuffix, isError: false, isWarning: true);
        else if (res.Success)
            ShowToast(res.Message, isError: false);
        else
            ShowToast(res.Message, isError: true);

        if (res.ProofSummaryLines is not null && res.ProofSummaryLines.Count > 0)
        {
            _session.SetLastProofLines(res.ProofSummaryLines);
            TxtProofTitle.Text = Strings.ProofModalTitleFormat(res.ProofSummaryLines.Count);
            LstProofLines.ItemsSource = res.ProofSummaryLines;
        }
    }

    private void ShowPostActionBar(int appliedCount, bool requiresReboot)
    {
        _lastPostActionCount = appliedCount;
        _lastPostActionRequiresReboot = requiresReboot;

        TxtPostActionSummary.Text = requiresReboot
            ? Strings.PostActionRebootFormat(appliedCount)
            : Strings.PostActionImmediateFormat(appliedCount);
        TxtPostActionSummary.ToolTip = _session.BuildPostActionToolTip();
        BtnPostActionRestart.Visibility = requiresReboot ? Visibility.Visible : Visibility.Collapsed;
        bool wasHidden = PanelPostActionBar.Visibility != Visibility.Visible;
        PanelPostActionBar.Visibility = Visibility.Visible;
        if (wasHidden)
            UiMotionHelper.AnimateSlideUpFadeIn(PanelPostActionBar, 170);
    }

    private void TriggerRecentAppliedFeedback(string? moduleId, bool isBulk)
    {
        _session.SetRecentApplied(moduleId, isBulk);
        _recentAppliedTimer.Stop();
        _recentAppliedTimer.Start();
    }

    // ---- Shared Dry-Run Diff Preview Modal ----

    private Task<bool> ShowDryRunModalAsync(OptimizationEngine.BulkDryRunPlan plan)
    {
        _dryRunTcs?.TrySetResult(false);
        _dryRunTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        TxtDryRunTitle.Text = plan.PlanTitle;
        TxtDryRunToApply.Text = Strings.DryRunSummaryToApplyFormat(plan.ToApply.Count);
        TxtDryRunAlreadyActive.Text = Strings.DryRunSummaryAlreadyActiveFormat(plan.AlreadyActive.Count);
        TxtDryRunNotApplicable.Text = Strings.DryRunSummaryNotApplicableFormat(plan.NotApplicable.Count);

        if (plan.SkippedLocked.Count > 0)
        {
            TxtDryRunLocked.Text = Strings.DryRunSummaryLockedFormat(plan.SkippedLocked.Count);
            BadgeDryRunLocked.Visibility = Visibility.Visible;
        }
        else
        {
            BadgeDryRunLocked.Visibility = Visibility.Collapsed;
        }

        if (plan.DiffItems.Count == 0)
        {
            TxtDryRunNoChanges.Visibility = Visibility.Visible;
            LstDryRunDiffRows.Visibility = Visibility.Collapsed;
            LstDryRunDiffRows.ItemsSource = null;
        }
        else
        {
            TxtDryRunNoChanges.Visibility = Visibility.Collapsed;
            LstDryRunDiffRows.Visibility = Visibility.Visible;
            LstDryRunDiffRows.ItemsSource = plan.DiffItems
                .Select(d => new DryRunDiffRowView(d.ModuleTitle, d.Row.Label, d.Row.CurrentValue, d.Row.TargetValue, d.Row.SourcePath))
                .ToList();
        }

        BtnDryRunConfirm.IsEnabled = plan.HasActionableChanges;
        DryRunModalOverlay.Visibility = Visibility.Visible;
        UiMotionHelper.AnimateModalOpen(DryRunModalOverlay, DryRunModalCard);

        return _dryRunTcs.Task;
    }

    private void CloseDryRunModal(bool confirmed)
    {
        DryRunModalOverlay.Visibility = Visibility.Collapsed;
        var tcs = _dryRunTcs;
        _dryRunTcs = null;
        tcs?.TrySetResult(confirmed);
    }

    private void BtnConfirmDryRun_Click(object sender, RoutedEventArgs e) => CloseDryRunModal(confirmed: true);
    private void BtnCancelDryRun_Click(object sender, RoutedEventArgs e) => CloseDryRunModal(confirmed: false);
    private void DryRunModalBackdrop_MouseDown(object sender, MouseButtonEventArgs e) => CloseDryRunModal(confirmed: false);

    // ---- Scanning & Mutation Core ----

    private async Task RunFullRefreshAsync(string trigger, bool recomputeSortOrder = true)
    {
        if (!await _opLock.WaitAsync(0))
        {
            ShowToast(Strings.BusyOperationToast, isError: false);
            return;
        }

        try
        {
            SafeTempCleanupModule.InvalidateInspectionCache();
            await RunFullRefreshCoreAsync(trigger, recomputeSortOrder, useCachedMaintenanceScan: false);
        }
        finally
        {
            _opLock.Release();
        }
    }

    private async Task RunFullRefreshCoreAsync(
        string trigger,
        bool recomputeSortOrder = true,
        bool useCachedMaintenanceScan = false)
    {
        _session.SetScanning(true);
        if (_activeTabIndex >= 0)
            UiMotionHelper.AnimateScanSweep(WorkspaceScanSweepBar, GetTabAccentColor(_activeTabIndex));
        var sw = Stopwatch.StartNew();

        try
        {
            var (hw, mods, rebar) = await Task.Run(() =>
            {
                var snap = HardwareProbe.Probe();
                var inspected = _session.Engine.InspectAll(snap, useCachedMaintenanceScan);
                var rebarStatus = ProofSnapshotService.DetectPrimaryGpuReBar(snap);
                return (snap, inspected, rebarStatus);
            });
            sw.Stop();

            _session.SetReBarStatus(rebar);
            _session.UpdateSnapshot(hw, mods, recomputeSortOrder);
            AppendLog(Strings.LogScanCompletedFormat(trigger, sw.ElapsedMilliseconds, mods.Count));
        }
        finally
        {
            _session.SetScanning(false);
        }
    }

    private async Task RunExclusiveMutationAsync(
        string busyKey,
        bool isRevert,
        Func<Task<bool>> action,
        string refreshTrigger)
    {
        if (!await _opLock.WaitAsync(0))
        {
            ShowToast(Strings.BusyOperationToast, isError: false);
            return;
        }

        bool shouldRefresh = true;
        try
        {
            _session.SetBusy(busyKey, isRevert);
            try
            {
                shouldRefresh = await action();
            }
            finally
            {
                if (shouldRefresh)
                {
                    await RunFullRefreshCoreAsync(refreshTrigger, recomputeSortOrder: false, useCachedMaintenanceScan: true);
                    _session.InvalidateScanFreshness();
                }
            }
        }
        finally
        {
            try
            {
                _session.SetBusy(null, isRevert: false);
            }
            finally
            {
                _opLock.Release();
            }
        }
    }

    private Task RunExclusiveMutationAsync(string busyKey, bool isRevert, Func<Task> action, string refreshTrigger)
        => RunExclusiveMutationAsync(busyKey, isRevert, async () =>
        {
            await action();
            return true;
        }, refreshTrigger);

    private bool TryPromptAdminRestartIfNeeded(bool actionRequiresAdmin, string actionName)
    {
        if (!NeedsAdminElevationPrompt(actionRequiresAdmin, OptimizationEngine.IsAdministrator()))
            return false;

        PromptAdminRestartDialog(actionName);
        return true;
    }

    private void PromptAdminRestartDialog(string actionName)
    {
        bool confirmed = ThemedDialog.ShowConfirm(
            this,
            Strings.UacRestartDialogTitle,
            Strings.UacRestartDialogBodyFormat(actionName),
            confirmText: Strings.UacRestartConfirmButton,
            cancelText: Strings.UacRestartCancelButton);

        if (!confirmed)
        {
            ShowToast(Strings.UacRestartCancelledToast, isError: false);
            return;
        }

        if (OptimizationEngine.RestartAsAdministrator())
            Application.Current.Shutdown();
        else
            ShowToast(Strings.AdminElevationDeclined, isError: true);
    }

    // ---- Test-visible pure static helpers ----

    internal static bool NeedsAdminElevationPrompt(bool actionRequiresAdmin, bool isAdministrator)
        => actionRequiresAdmin && !isAdministrator;

    internal static (int Ready, int Total) CalculateSafeBaselineProgress(IReadOnlyList<OptimizationModuleStatus> mods) =>
        OptimizationEngine.CalculateSafeBaselineProgress(mods);

    internal static List<OptimizationModuleStatus> OrderTierModulesForScan(IEnumerable<OptimizationModuleStatus> tierModules) =>
        OptimizationEngine.OrderTierModulesForScan(tierModules);

    internal static bool RequiresRebootForModule(string moduleId) =>
        OptimizationEngine.RequiresRebootForModule(moduleId);

    internal static string BuildRecommendedApplyToolTip(IReadOnlyList<OptimizationModuleStatus> mods) =>
        OptimizationEngine.BuildRecommendedApplyToolTip(mods);

    internal static (string FileName, string Arguments) BuildSafeRestartCommand(int delaySeconds = 5)
    {
        int safeDelay = Math.Clamp(delaySeconds, 5, 60);
        string shutdownExe = Path.Combine(Environment.SystemDirectory, "shutdown.exe");
        return (shutdownExe, $"/r /t {safeDelay} /c \"{Strings.RestartShutdownComment}\"");
    }

    internal static (string FileName, string Arguments) BuildAbortRestartCommand()
        => (Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/a");

    internal static bool ShouldPromptPendingRebootOnClose(bool pendingReboot, bool alreadyAcknowledged)
        => pendingReboot && !alreadyAcknowledged;

    internal static bool ShouldBlockCloseDuringHealthOperation(SystemHealthOperationMode activeMode)
        => activeMode == SystemHealthOperationMode.Repair;

    internal static bool ShouldCancelVerifyOnClose(SystemHealthOperationMode activeMode)
        => activeMode == SystemHealthOperationMode.DeepVerify;

    // ---- Module & Backup Operations ----

    private async Task ApplySingleModuleAsync(string moduleId)
    {
        var hw = _session.Hardware;
        if (hw is null) return;

        string actionName = _session.TryGetModule(moduleId, out var preMod) && preMod is not null ? preMod.Title : moduleId;
        if (TryPromptAdminRestartIfNeeded(preMod?.RequiresAdmin == true, actionName))
            return;

        bool succeeded = false;
        string? elevationAction = null;
        await RunExclusiveMutationAsync(moduleId, isRevert: false, async () =>
        {
            var sw = Stopwatch.StartNew();
            OperationResult res = await Task.Run(() => _session.Engine.Apply(moduleId, hw));
            sw.Stop();

            if (res.RequiresElevation)
            {
                elevationAction = actionName;
                return false;
            }

            if (!string.IsNullOrWhiteSpace(res.RestorePointNote))
                AppendLog(Strings.LogRestorePointNoteFormat(res.RestorePointNote));
            AppendLog(Strings.LogApplyModuleFormat(moduleId, sw.ElapsedMilliseconds, res.Message));
            _session.RecordAppliedAction(actionName, res.Message, res.Success);
            HandleOperationFeedback(res);
            succeeded = res.Success;
            return true;
        }, Strings.LogTriggerVerifyRead);

        if (elevationAction is not null)
        {
            PromptAdminRestartDialog(elevationAction);
            return;
        }

        if (succeeded)
        {
            TriggerRecentAppliedFeedback(moduleId, isBulk: false);
            bool netNeedsReboot = _session.PendingReboot;
            int count = netNeedsReboot ? Math.Max(1, _session.PendingRebootModuleIds.Count) : 1;
            ShowPostActionBar(count, netNeedsReboot);
        }
    }

    private async Task RevertSingleModuleAsync(string moduleId)
    {
        var hw = _session.Hardware;
        if (hw is null) return;

        string actionName = _session.TryGetModule(moduleId, out var preMod) && preMod is not null ? preMod.Title : moduleId;
        bool needsAdmin = preMod?.RequiresAdmin == true
            || _session.BackupManager.BuildConsolidatedOldestForModule(moduleId, out _)?.RequiresAdmin == true;
        if (TryPromptAdminRestartIfNeeded(needsAdmin, actionName))
            return;

        bool succeeded = false;
        string? elevationAction = null;
        await RunExclusiveMutationAsync(moduleId, isRevert: true, async () =>
        {
            var sw = Stopwatch.StartNew();
            OperationResult res = await Task.Run(() => _session.Engine.Revert(moduleId, hw));
            sw.Stop();

            if (res.RequiresElevation)
            {
                elevationAction = actionName;
                return false;
            }

            AppendLog(Strings.LogRevertModuleFormat(moduleId, sw.ElapsedMilliseconds, res.Message));
            _session.RecordRevertedAction(actionName, res.Message, res.Success);
            HandleOperationFeedback(res);
            succeeded = res.Success;
            return true;
        }, Strings.LogTriggerVerifyRead);

        if (elevationAction is not null)
        {
            PromptAdminRestartDialog(elevationAction);
            return;
        }

        if (succeeded && _session.PendingReboot)
            ShowPostActionBar(Math.Max(1, _session.PendingRebootModuleIds.Count), requiresReboot: true);
    }

    private async Task ApplyRecommendedAsync()
    {
        var hw = _session.Hardware;
        if (hw is null) return;

        var plan = _session.Engine.BuildBulkDryRunPlan(OptimizationEngine.BulkDryRunKind.Recommended, _session.Modules);
        if (!plan.HasActionableChanges)
        {
            ShowToast(Strings.EngineAllRecommendedOptimal, isError: false);
            return;
        }

        bool confirmed = await ShowDryRunModalAsync(plan);
        if (!confirmed)
            return;

        if (plan.RequiresAdmin && TryPromptAdminRestartIfNeeded(true, Strings.ApplyRecommendedButton))
            return;

        bool succeeded = false;
        int appliedCount = 0;
        string? elevationAction = null;
        await RunExclusiveMutationAsync("__bulk__", isRevert: false, async () =>
        {
            var sw = Stopwatch.StartNew();
            OperationResult res = await Task.Run(() => _session.Engine.ApplyRecommended(hw));
            sw.Stop();

            if (res.RequiresElevation)
            {
                elevationAction = Strings.ApplyRecommendedButton;
                return false;
            }

            if (!string.IsNullOrWhiteSpace(res.RestorePointNote))
                AppendLog(Strings.LogRestorePointNoteFormat(res.RestorePointNote));
            AppendLog(Strings.LogApplyRecommendedFormat(sw.ElapsedMilliseconds, res.Message));
            _session.RecordAppliedAction(Strings.ApplyRecommendedButton, res.Message, res.Success);
            HandleOperationFeedback(res);

            if (res.Success)
            {
                succeeded = true;
                appliedCount = res.ProofSummaryLines is { Count: > 0 } ? res.ProofSummaryLines.Count : plan.ToApply.Count;
            }
            return true;
        }, Strings.LogTriggerBulkVerify);

        if (elevationAction is not null)
        {
            PromptAdminRestartDialog(elevationAction);
            return;
        }

        if (succeeded && appliedCount > 0)
        {
            TriggerRecentAppliedFeedback(null, isBulk: true);
            ShowPostActionBar(appliedCount, _session.PendingReboot);
        }
    }

    private async Task RepairDriftAsync()
    {
        var hw = _session.Hardware;
        if (hw is null) return;

        var plan = _session.Engine.BuildBulkDryRunPlan(OptimizationEngine.BulkDryRunKind.DriftRepair, _session.Modules);
        if (!plan.HasActionableChanges)
        {
            ShowToast(Strings.EngineNoDriftFound, isError: false);
            return;
        }

        bool confirmed = await ShowDryRunModalAsync(plan);
        if (!confirmed)
            return;

        if (plan.RequiresAdmin && TryPromptAdminRestartIfNeeded(true, Strings.StatusRepairDrift))
            return;

        bool succeeded = false;
        string? elevationAction = null;
        await RunExclusiveMutationAsync("__drift__", isRevert: false, async () =>
        {
            var sw = Stopwatch.StartNew();
            OperationResult res = await Task.Run(() => _session.Engine.RepairDriftedModules(hw, _session.Modules));
            sw.Stop();

            if (res.RequiresElevation)
            {
                elevationAction = Strings.StatusRepairDrift;
                return false;
            }

            AppendLog(Strings.LogRepairDriftFormat(sw.ElapsedMilliseconds, res.Message));
            _session.RecordAppliedAction(Strings.StatusRepairDrift, res.Message, res.Success);
            HandleOperationFeedback(res);
            succeeded = res.Success;
            return true;
        }, Strings.LogTriggerDriftVerify);

        if (elevationAction is not null)
        {
            PromptAdminRestartDialog(elevationAction);
            return;
        }

        if (succeeded)
        {
            if (_session.PendingReboot)
                ShowPostActionBar(Math.Max(1, _session.PendingRebootModuleIds.Count), requiresReboot: true);
            else if (_session.NetChangedModuleIds.Count > 0)
                ShowPostActionBar(_session.NetChangedModuleIds.Count, requiresReboot: false);
        }
    }

    private void ExportProfile()
    {
        var selectedIds = _session.Modules
            .Where(m => m.Tier != ModuleTier.Maintenance && m.State == ModuleState.Optimal)
            .Select(m => m.Id)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (selectedIds.Count == 0)
        {
            ShowToast(Strings.ProfileExportEmptyToast, isError: true);
            return;
        }

        var dlg = new SaveFileDialog
        {
            Title = Strings.DialogProfileExportTitle,
            Filter = Strings.DialogProfileFilter,
            FileName = $"TrueTick_Profile_{DateTime.Now:yyyyMMdd}.truetick.json"
        };

        if (dlg.ShowDialog(this) != true)
            return;

        try
        {
            var profile = ProfileManager.CreateFromModules(selectedIds, Path.GetFileNameWithoutExtension(dlg.FileName));
            ProfileManager.ExportToFile(dlg.FileName, profile);
            AppendLog(Strings.LogProfileExportedFormat(selectedIds.Count, Path.GetFileName(dlg.FileName)));
            ShowToast(Strings.ProfileSavedToastFormat(selectedIds.Count));
        }
        catch (Exception ex)
        {
            ShowToast(Strings.ProfileExportFailedToastFormat(ex.Message), isError: true);
        }
    }

    private async Task ImportProfileAsync()
    {
        var hw = _session.Hardware;
        if (hw is null) return;

        var dlg = new OpenFileDialog
        {
            Title = Strings.DialogProfileImportTitle,
            Filter = Strings.DialogProfileFilter
        };

        if (dlg.ShowDialog(this) != true)
            return;

        if (!ProfileManager.TryImportFromFile(dlg.FileName, _session.Engine.RegisteredModuleIds, out var profile, out string err) || profile is null)
        {
            ShowToast(Strings.ProfileInvalidToastFormat(err), isError: true);
            AppendLog(Strings.LogProfileImportRejectedFormat(err));
            return;
        }

        // Ortak Dry-Run fark önizleme modalı ("Uygulanacak / Zaten Aktif / Bu donanımda gerek yok")
        var plan = _session.Engine.BuildBulkDryRunPlan(OptimizationEngine.BulkDryRunKind.Profile, _session.Modules, profile);
        bool confirmed = await ShowDryRunModalAsync(plan);
        if (!confirmed || !plan.HasActionableChanges)
            return;

        string profileActionName = $"{Strings.ProfileButton}: {profile.ProfileName}";
        if (TryPromptAdminRestartIfNeeded(plan.RequiresAdmin, profileActionName))
            return;

        bool succeeded = false;
        string? elevationAction = null;
        await RunExclusiveMutationAsync("__profile__", isRevert: false, async () =>
        {
            var sw = Stopwatch.StartNew();
            OperationResult res = await Task.Run(() => _session.Engine.ApplyProfile(profile, hw));
            sw.Stop();

            if (res.RequiresElevation)
            {
                elevationAction = profileActionName;
                return false;
            }

            AppendLog(Strings.LogProfileAppliedFormat(profile.ProfileName, sw.ElapsedMilliseconds, res.Message));
            _session.RecordAppliedAction(profileActionName, res.Message, res.Success);
            HandleOperationFeedback(res);
            succeeded = res.Success;
            return true;
        }, Strings.LogTriggerProfileVerify);

        if (elevationAction is not null)
        {
            PromptAdminRestartDialog(elevationAction);
            return;
        }

        if (succeeded)
        {
            if (_session.PendingReboot)
                ShowPostActionBar(Math.Max(1, _session.PendingRebootModuleIds.Count), requiresReboot: true);
            else if (_session.NetChangedModuleIds.Count > 0)
                ShowPostActionBar(_session.NetChangedModuleIds.Count, requiresReboot: false);
        }
    }

    private async Task RestoreSelectedBackupAsync(BackupRowView? selected)
    {
        if (selected is null)
        {
            ShowToast(Strings.BackupsSelectFirstToast, isError: true);
            return;
        }

        bool selectedNeedsAdmin = _session.BackupManager.ListBackups()
            .FirstOrDefault(b => string.Equals(b.FilePath, selected.FilePath, StringComparison.OrdinalIgnoreCase))
            ?.RequiresAdmin == true;
        if (TryPromptAdminRestartIfNeeded(selectedNeedsAdmin, selected.ReadableModules))
            return;

        bool succeeded = false;
        string? elevationAction = null;
        await RunExclusiveMutationAsync("__restore__", isRevert: true, async () =>
        {
            var sw = Stopwatch.StartNew();
            var res = await Task.Run(() => _session.BackupManager.RestoreBackupFile(
                selected.FilePath,
                OptimizationEngine.IsAdministrator(),
                _session.Elevation.IsCrossAccountElevation));
            sw.Stop();

            if (res.RequiresElevation)
            {
                elevationAction = selected.ReadableModules;
                return false;
            }

            AppendLog(Strings.LogBackupRestoredFormat(selected.ReadableModules, sw.ElapsedMilliseconds, res.Message));
            _session.RecordRevertedAction(selected.ReadableModules, res.Message, res.Success);
            HandleOperationFeedback(res);
            succeeded = res.Success;
            return true;
        }, Strings.LogTriggerBackupVerify);

        if (elevationAction is not null)
        {
            PromptAdminRestartDialog(elevationAction);
            return;
        }

        if (succeeded)
        {
            BackupsViewControl.ShowRestoreSuccessFeedback();
            if (_session.PendingReboot)
                ShowPostActionBar(Math.Max(1, _session.PendingRebootModuleIds.Count), requiresReboot: true);
        }
    }

    private async Task RestoreAllBackupsAsync()
    {
        bool restoreAllNeedsAdmin = _session.BackupManager.BuildConsolidatedOldestBackup()?.RequiresAdmin == true;
        if (TryPromptAdminRestartIfNeeded(restoreAllNeedsAdmin, Strings.BackupsRestoreAll))
            return;

        bool succeeded = false;
        string? elevationAction = null;
        await RunExclusiveMutationAsync("__restore_all__", isRevert: true, async () =>
        {
            var sw = Stopwatch.StartNew();
            var res = await Task.Run(() => _session.BackupManager.RestoreAll(
                OptimizationEngine.IsAdministrator(),
                _session.Elevation.IsCrossAccountElevation));
            sw.Stop();

            if (res.RequiresElevation)
            {
                elevationAction = Strings.BackupsRestoreAll;
                return false;
            }

            AppendLog(Strings.LogRestoreAllFormat(sw.ElapsedMilliseconds, res.Message));
            _session.RecordRevertedAction(Strings.BackupsRestoreAll, res.Message, res.Success);
            HandleOperationFeedback(res);
            succeeded = res.Success;
            return true;
        }, Strings.LogTriggerRestoreAllVerify);

        if (elevationAction is not null)
        {
            PromptAdminRestartDialog(elevationAction);
            return;
        }

        if (succeeded)
        {
            BackupsViewControl.ShowRestoreSuccessFeedback();
            if (_session.PendingReboot)
                ShowPostActionBar(Math.Max(1, _session.PendingRebootModuleIds.Count), requiresReboot: true);
        }
    }

    // ---- Detail Modal (+ One-Click Diff Copy) ----

    private void PopulateDetailModal(string moduleId)
    {
        if (!_session.TryGetModule(moduleId, out var m) || m is null)
            return;

        _openDetailModuleId = m.Id;
        BtnDetailCopyDiff.Content = Strings.DetailCopyDiffButton;
        TxtDetailIcon.Text = m.IconGlyph;
        TxtDetailTitle.Text = m.Title;
        TxtDetailState.Text = ModuleLocalization.TranslateStateLabel(
            m.State,
            isManualRecommended: m.Tier == ModuleTier.Recommended && !m.AutoRecommended);

        string stateBgKey = m.State switch
        {
            ModuleState.Optimal => "StatusOkBg",
            ModuleState.Improvable => "StatusWarnBg",
            _ => "StatusNeutralBg"
        };
        string stateFgKey = m.State switch
        {
            ModuleState.Optimal => "StatusOkFg",
            ModuleState.Improvable => "StatusWarnFg",
            _ => "StatusNeutralFg"
        };
        BadgeDetailState.Background = (Brush)FindResource(stateBgKey);
        TxtDetailState.Foreground = (Brush)FindResource(stateFgKey);

        string tierLabel = m.Tier switch
        {
            ModuleTier.Recommended => m.AutoRecommended ? Strings.DetailTierRecPackage : Strings.DetailTierRecManual,
            ModuleTier.Optional => Strings.DetailTierOptional,
            _ => Strings.DetailTierMaintenance
        };
        TxtDetailMeta.Text = $"{tierLabel} • {m.Category} • {(m.RequiresAdmin ? Strings.DetailMetaAdminRequired : Strings.DetailMetaStandardUser)}";
        TxtDetailWhatItDoes.Text = m.ShortSummary;

        var (guidanceHeader, guidanceBody, isAmber) = ViewPresentationHelper.BuildPersonalImpactGuidance(m);
        BorderDetailGuidance.Background = (Brush)FindResource(isAmber ? "StatusWarnBg" : "AccentSubtleBg");
        BorderDetailGuidance.BorderBrush = (Brush)FindResource(isAmber ? "StatusWarnBorder" : "AccentSubtleBorder");
        TxtDetailGuidanceHeader.Foreground = (Brush)FindResource(isAmber ? "StatusWarnFg" : "EmeraldAccent");
        TxtDetailGuidanceHeader.Text = guidanceHeader;
        TxtDetailGuidanceBody.Text = guidanceBody;

        if (!string.IsNullOrWhiteSpace(m.ConflictWarning))
        {
            TxtDetailWarning.Text = m.ConflictWarning;
            BorderDetailWarning.Visibility = Visibility.Visible;
        }
        else
        {
            BorderDetailWarning.Visibility = Visibility.Collapsed;
        }

        TxtDetailEngineeringNote.Text = m.EngineeringNote;
        LstDetailDiffRows.ItemsSource = m.DiffRows;
        if (m.AffectedItems.Count > 0)
        {
            LstDetailAffected.ItemsSource = m.AffectedItems;
            PanelDetailAffected.Visibility = Visibility.Visible;
        }
        else
        {
            PanelDetailAffected.Visibility = Visibility.Collapsed;
        }

        bool anyBusy = _session.IsOperationBusy;
        bool isApplicable = m.State != ModuleState.NotApplicable;
        BtnDetailApply.Content = m.Tier == ModuleTier.Maintenance ? Strings.CardRun : Strings.CardApply;
        BtnDetailApply.IsEnabled = !anyBusy && !m.IsHkcuLocked && isApplicable && m.State == ModuleState.Improvable;
        BtnDetailRevert.IsEnabled = !anyBusy && !m.IsHkcuLocked && isApplicable && (
            m.Tier == ModuleTier.Maintenance ? m.HasBackup : (m.State == ModuleState.Optimal || m.HasBackup));

        bool detailWasHidden = DetailModalOverlay.Visibility != Visibility.Visible;
        DetailModalOverlay.Visibility = Visibility.Visible;
        if (detailWasHidden)
            UiMotionHelper.AnimateModalOpen(DetailModalOverlay, DetailModalCard);
    }

    private void BtnDetailCopyDiff_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_openDetailModuleId)
            || !_session.TryGetModule(_openDetailModuleId, out var m)
            || m is null)
            return;

        try
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{m.Title} ({m.Id})");
            foreach (var r in m.DiffRows)
                sb.AppendLine($"- {r.Label}: {r.CurrentValue} -> {r.TargetValue} [{r.SourcePath}]");
            Clipboard.SetText(sb.ToString().TrimEnd());
            BtnDetailCopyDiff.Content = Strings.CopiedCheckLabel;
            _detailCopyResetTimer.Stop();
            _detailCopyResetTimer.Start();
        }
        catch (Exception ex)
        {
            ShowToast(Strings.ClipboardErrorToastFormat(ex.Message), isError: true);
        }
    }

    // ---- Shell Actions & Reports (Task.Run Offload) ----

    private void ExecuteFindingAction(string? actionKey)
    {
        if (string.IsNullOrWhiteSpace(actionKey)) return;

        if (AdvisorEngine.TryParseFixHzActionKey(actionKey, out string deviceName))
        {
            SafeAsync.Run("MainWindow.FixDisplayHz", () => FixDisplayHzAsync(deviceName), OnAsyncError, Dispatcher);
            return;
        }

        switch (actionKey)
        {
            case AdvisorEngine.ActionRepairDrift:
                SafeAsync.Run("MainWindow.RepairDrift", RepairDriftAsync, OnAsyncError, Dispatcher);
                break;
            case AdvisorEngine.ActionOpenDisplay:
                TryLaunchUri("ms-settings:display", Strings.LogOpenedDisplaySettings);
                break;
            case AdvisorEngine.ActionOpenStorage:
                TryLaunchUri("ms-settings:storage", Strings.LogOpenedStorageSettings);
                break;
            case AdvisorEngine.ActionOpenStartup:
                SelectTab(3);
                MaintenanceViewControl.SelectSubTab(0);
                break;
            case AdvisorEngine.ActionGoOptimizations:
                SelectTab(1);
                OptimizationsViewControl.SelectSegment(0);
                break;
        }
    }

    private async Task FixDisplayHzAsync(string deviceName)
    {
        var hw = _session.Hardware;
        if (hw is null) return;

        var display = hw.Displays.FirstOrDefault(d =>
            string.Equals(d.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase));
        string friendlyName = display?.FriendlyName ?? deviceName;

        await RunExclusiveMutationAsync("__fix_hz__", isRevert: false, async () =>
        {
            var backend = new Win32DisplayModeBackend();
            var result = await Task.Run(() => DisplayRefreshService.TryApplyWithConfirmationAsync(
                backend: backend,
                backupManager: _session.BackupManager,
                deviceName: deviceName,
                friendlyName: friendlyName,
                isOnBattery: hw.IsOnBattery,
                confirmPromptAsync: (prev, target, token) =>
                {
                    if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
                        return Task.FromResult(DisplayConfirmDecision.Cancelled);

                    var (confirmed, timedOut) = Dispatcher.Invoke(() =>
                        ThemedDialog.ShowCountdownConfirm(
                            owner: this,
                            title: Strings.HzConfirmDialogTitle,
                            message: Strings.HzConfirmDialogBodyFormat(friendlyName, prev.FrequencyHz, target.FrequencyHz),
                            countdownSeconds: DisplayRefreshService.ConfirmationTimeoutSeconds,
                            confirmText: Strings.HzConfirmKeepButton,
                            cancelText: Strings.HzConfirmRevertButton,
                            formatCountdown: Strings.HzConfirmCountdownFormat,
                            cancellationToken: token));
                    var decision = confirmed
                        ? DisplayConfirmDecision.Confirmed
                        : (timedOut ? DisplayConfirmDecision.TimedOut : DisplayConfirmDecision.Cancelled);
                    return Task.FromResult(decision);
                }));

            AppendLog(Strings.LogDisplayHzFormat(friendlyName, result.Message));
            if (result.Success)
            {
                _session.RecordAppliedAction($"{Strings.HzBackupTitle}: {friendlyName}", result.Message, true);
                ShowToast(result.Message, isError: false);
                ShowPostActionBar(1, requiresReboot: false);
            }
            else if (result.Reverted)
            {
                _session.RecordRevertedAction($"{Strings.HzBackupTitle}: {friendlyName}", result.Message, true);
                ShowToast(result.Message, isError: false, isWarning: true);
            }
            else
            {
                ShowToast(result.Message, isError: true);
            }
        }, Strings.LogTriggerHzVerify);
    }

    // ---- Per-Game DirectX Operations (Optimizasyon -> Segment 3) ----

    private async Task ScanInstalledGamesAsync(bool showToast, string? preferredSelectedId = null)
    {
        if (_session.IsScanningGames) return;
        _session.SetScanningGames(true);
        try
        {
            var sw = Stopwatch.StartNew();
            var games = await Task.Run(() => GameLibraryScanner.ScanInstalledGames());
            sw.Stop();
            _hasScannedGames = true;
            _session.UpdateInstalledGames(games, preferredSelectedId);
            AppendLog(Strings.LogGamesScannedFormat(sw.ElapsedMilliseconds, games.Count));
            if (showToast)
                ShowToast(Strings.GameLibraryCountFormat(games.Count));
        }
        finally
        {
            _session.SetScanningGames(false);
        }
    }

    private async Task AddGameFolderAsync()
    {
        if (!GameLibraryScanner.CanModifyUserGameConfig(_session.Elevation.IsCrossAccountElevation, out string? blockReason))
        {
            ShowToast(blockReason ?? Strings.CrossAccountGameConfigBlocked, isError: false, isWarning: true);
            return;
        }

        var dlg = new OpenFolderDialog { Title = Strings.GameLibraryFolderPickerTitle };
        if (dlg.ShowDialog(this) != true || string.IsNullOrWhiteSpace(dlg.FolderName))
            return;

        var added = await Task.Run(() => GameLibraryScanner.AddManualGameFromFolder(
            dlg.FolderName,
            isCrossAccountElevation: _session.Elevation.IsCrossAccountElevation));
        if (added is null)
        {
            ShowToast(Strings.GameLibraryFolderNoExeToast, isError: false, isWarning: true);
            return;
        }

        AppendLog(Strings.LogGameFolderAddedFormat(added.Title, added.ExecutableFileName));
        ShowToast(Strings.GameManualAddedFormat(added.Title));
        await ScanInstalledGamesAsync(showToast: false, preferredSelectedId: added.Id);
    }

    private async Task AddManualGameAsync()
    {
        if (!GameLibraryScanner.CanModifyUserGameConfig(_session.Elevation.IsCrossAccountElevation, out string? blockReason))
        {
            ShowToast(blockReason ?? Strings.CrossAccountGameConfigBlocked, isError: false, isWarning: true);
            return;
        }

        var dlg = new OpenFileDialog
        {
            Title = Strings.GameLibraryAddManualButton,
            Filter = Strings.DialogExeFilter
        };
        if (dlg.ShowDialog(this) != true)
            return;

        var added = await Task.Run(() => GameLibraryScanner.AddManualGame(
            dlg.FileName,
            isCrossAccountElevation: _session.Elevation.IsCrossAccountElevation));
        AppendLog(Strings.LogGameManualAddedFormat(added.Title, added.ExecutableFileName));
        ShowToast(Strings.GameManualAddedFormat(added.Title));
        await ScanInstalledGamesAsync(showToast: false, preferredSelectedId: added.Id);
    }

    private async Task ChangeGameExeAsync(string gameId)
    {
        if (!GameLibraryScanner.CanModifyUserGameConfig(_session.Elevation.IsCrossAccountElevation, out string? blockReason))
        {
            ShowToast(blockReason ?? Strings.CrossAccountGameConfigBlocked, isError: false, isWarning: true);
            return;
        }

        var game = _session.InstalledGames.FirstOrDefault(g => string.Equals(g.Id, gameId, StringComparison.OrdinalIgnoreCase));
        if (game is null) return;

        var dlg = new OpenFileDialog
        {
            Title = $"{game.Title} — {Strings.GameExeChangeButton}",
            Filter = Strings.DialogExeFilter,
            InitialDirectory = Directory.Exists(game.InstallDir) ? game.InstallDir : string.Empty
        };
        if (dlg.ShowDialog(this) != true)
            return;

        await Task.Run(() => GameLibraryScanner.ConfirmGameExecutable(
            game.Id,
            dlg.FileName,
            isCrossAccountElevation: _session.Elevation.IsCrossAccountElevation));
        string fileName = Path.GetFileName(dlg.FileName);
        AppendLog(Strings.LogGameExeUpdatedFormat(game.Title, fileName));
        ShowToast(Strings.GameExeConfirmedFormat(game.Title, fileName));
        await ScanInstalledGamesAsync(showToast: false, preferredSelectedId: game.Id);
    }

    private async Task RemoveManualGameAsync(string gameId)
    {
        if (!GameLibraryScanner.CanModifyUserGameConfig(_session.Elevation.IsCrossAccountElevation, out string? blockReason))
        {
            ShowToast(blockReason ?? Strings.CrossAccountGameConfigBlocked, isError: false, isWarning: true);
            return;
        }

        bool removed = await Task.Run(() => GameLibraryScanner.RemoveManualGame(
            gameId,
            isCrossAccountElevation: _session.Elevation.IsCrossAccountElevation));
        if (removed)
        {
            AppendLog(Strings.LogGameManualRemovedFormat(gameId));
            await ScanInstalledGamesAsync(showToast: false);
        }
    }

    private async Task ToggleGameDirectXFlagAsync(string gameId, string tokenKey)
    {
        var hw = _session.Hardware;
        var game = _session.InstalledGames.FirstOrDefault(g => string.Equals(g.Id, gameId, StringComparison.OrdinalIgnoreCase));
        if (hw is null || game is null || string.IsNullOrWhiteSpace(game.ExecutablePath))
            return;

        if (string.Equals(tokenKey, UserGpuPreferencesHelper.GpuPreferenceKey, StringComparison.OrdinalIgnoreCase) && !hw.IsHybridGpu)
        {
            ShowToast(Strings.GameGpuHybridOnlyNote, isError: false, isWarning: true);
            return;
        }

        if (game.NeedsExecutableConfirmation)
        {
            bool confirmed = ThemedDialog.ShowConfirm(
                this,
                Strings.DirectXExeConfirmTitle,
                Strings.DirectXExeConfirmBodyFormat(game.Title, game.ExecutableFileName));
            if (!confirmed)
                return;

            await Task.Run(() => GameLibraryScanner.ConfirmGameExecutable(
                game.Id,
                game.ExecutablePath,
                isCrossAccountElevation: _session.Elevation.IsCrossAccountElevation));
        }

        int? nextValue = tokenKey switch
        {
            UserGpuPreferencesHelper.GpuPreferenceKey => game.HasHighPerformanceGpu ? null : 2,
            UserGpuPreferencesHelper.SwapEffectUpgradeEnableKey => game.HasWindowedFlipOptimization ? null : 1,
            UserGpuPreferencesHelper.AutoHdrEnableKey => game.CurrentAutoHdr switch
            {
                null => 1,
                1 => 0,
                _ => null
            },
            _ => null
        };

        await RunExclusiveMutationAsync("__game_dx__", isRevert: nextValue is null, async () =>
        {
            var res = await Task.Run(() => GameLibraryScanner.SetGameDirectXFlag(
                game.Title,
                game.ExecutablePath,
                tokenKey,
                nextValue,
                _session.BackupManager,
                _session.Elevation.IsCrossAccountElevation));

            AppendLog(Strings.LogGameGpuApplyFormat(game.Title, res.Message));
            _session.RecordAppliedAction($"{Strings.GameGpuBackupTitle}: {game.Title}", res.Message, res.Success);
            HandleOperationFeedback(res);
            await ScanInstalledGamesAsync(showToast: false, preferredSelectedId: game.Id);
        }, Strings.LogTriggerGameGpuVerify);
    }

    // ---- On-Demand Diagnostics Operations (Tanılama) ----

    private async Task RefreshDiagnosticsStripExtrasAsync()
    {
        _hasScannedDiagnosticsExtras = true;
        var (color, audio) = await Task.Run(() =>
        {
            var c = ProofSnapshotService.QueryPrimaryDisplayColorInfo();
            var a = NativeAudioHelper.GetDefaultRenderEndpoint();
            return (c, a);
        });
        _session.SetDiagnosticsStripExtras(color, audio);
    }

    private async Task RunTimerJitterTestAsync()
    {
        if (_session.IsTimerJitterTesting) return;

        _timerJitterCts?.Cancel();
        _timerJitterCts?.Dispose();
        _timerJitterCts = new CancellationTokenSource();
        var ct = _timerJitterCts.Token;

        _session.SetTimerJitterTesting(true);
        try
        {
            var res = await GameLabService.RunWaitableTimerJitterAsync(
                GameLabService.TimerJitterDurationSeconds,
                prog =>
                {
                    if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                        _session.SetTimerJitterTesting(true, prog);
                },
                ct);

            if (!ct.IsCancellationRequested)
            {
                _session.SetTimerJitterResult(res);
                AppendLog(Strings.DiagTimerResultFormat(res.P50Ms, res.P95Ms, res.P99Ms, res.MaxMs, res.SampleCount));
            }
        }
        catch (OperationCanceledException)
        {
            _session.SetTimerJitterTesting(false);
        }
    }

    private async Task ScanEventAndDriverDiagnosticsAsync()
    {
        if (_session.IsScanningEventDriver) return;
        _session.SetScanningEventDriver(true);
        try
        {
            var sw = Stopwatch.StartNew();
            var report = await EventLogDiagnosticService.ScanAsync(_session.Hardware);
            sw.Stop();
            _session.SetEventDriverReport(report);
            AppendLog($"Olay & Sürücü taraması ({sw.ElapsedMilliseconds} ms): {report.TotalCriticalEventCount} kritik olay, {report.Drivers.Count} sürücü.");
        }
        finally
        {
            _session.SetScanningEventDriver(false);
        }
    }

    private async Task ScanMsiDiagnosticsAsync(bool showToast)
    {
        if (_session.IsScanningMsi) return;
        _session.SetScanningMsi(true);
        try
        {
            var sw = Stopwatch.StartNew();
            var devices = await Task.Run(MsiModeDiagnosticService.ReadPciMsiDiagnostics);
            sw.Stop();
            _hasScannedMsi = true;
            _session.UpdateMsiDiagnostics(devices);
            int enabled = devices.Count(d => d.MsiState == MsiInterruptState.MsiEnabled);
            AppendLog(Strings.LogMsiScannedFormat(sw.ElapsedMilliseconds, enabled, devices.Count));
            if (showToast)
                ShowToast(Strings.MsiSummaryCountFormat(enabled, devices.Count));
        }
        finally
        {
            _session.SetScanningMsi(false);
        }
    }

    // ---- Maintenance Operations (Başlangıç, 5-Kategori Temizlik, DISM/SFC) ----

    private async Task ScanStartupAuditAsync(bool showToast)
    {
        if (_session.IsScanningStartup) return;
        _session.SetScanningStartup(true);
        try
        {
            var sw = Stopwatch.StartNew();
            var snapshot = await Task.Run(StartupAuditorService.ScanAll);
            sw.Stop();
            _hasScannedStartup = true;
            _session.UpdateStartupAudit(snapshot);
            int enabledCount = snapshot.StartupEntries.Count(e => e.IsEnabled);
            AppendLog(Strings.LogStartupScannedFormat(sw.ElapsedMilliseconds, snapshot.StartupEntries.Count, enabledCount, snapshot.ScheduledTasks.Count));
            if (snapshot.GetLocalizedScheduledTasksWarning() is { } taskWarn)
                AppendLog(Strings.LogWarnPrefixFormat(taskWarn));
            if (showToast)
                ShowToast(Strings.StartupSummaryCountFormat(enabledCount, snapshot.StartupEntries.Count));
        }
        finally
        {
            _session.SetScanningStartup(false);
        }
    }

    private async Task ToggleStartupEntryAsync(StartupEntry entry, bool enable)
    {
        if (TryPromptAdminRestartIfNeeded(entry.RequiresAdmin, entry.Name))
            return;

        string? elevationAction = null;
        await RunExclusiveMutationAsync("__startup_toggle__", isRevert: false, async () =>
        {
            var res = await Task.Run(() => StartupAuditorService.SetEntryEnabled(
                entry,
                enable,
                _session.BackupManager,
                OptimizationEngine.IsAdministrator(),
                _session.Elevation.IsCrossAccountElevation));

            if (res.RequiresElevation)
            {
                elevationAction = entry.Name;
                return false;
            }

            AppendLog(Strings.LogStartupToggleFormat(entry.Name, res.Message));
            _session.RecordAppliedAction($"{Strings.StartupBackupTitle}: {entry.Name}", res.Message, res.Success);
            HandleOperationFeedback(res);
            var refreshedSnapshot = await Task.Run(() =>
                StartupAuditorService.ScanStartupEntriesPreservingTasks(_session.StartupAudit));
            _session.UpdateStartupAudit(refreshedSnapshot);
            return true;
        }, Strings.LogTriggerStartupVerify);

        if (elevationAction is not null)
            PromptAdminRestartDialog(elevationAction);
    }

    private async Task ScanTempCleanupCategoriesAsync(bool showToast)
    {
        if (_session.IsScanningTempCleanup) return;
        _session.SetScanningTempCleanup(true);
        try
        {
            bool isAdmin = OptimizationEngine.IsAdministrator();
            bool isCross = _session.Elevation.IsCrossAccountElevation;
            var sw = Stopwatch.StartNew();
            var cats = await SafeTempCleanupModule.ScanCategoriesAsync(isAdmin, isCross);
            sw.Stop();
            _hasScannedTempCategories = true;
            _session.UpdateTempCleanupCategories(cats);
            double totalMb = Math.Round(cats.Where(c => !c.IsLockedByPrivilege).Sum(c => c.TotalBytes) / (1024.0 * 1024.0), 1);
            AppendLog($"{Strings.TempCleanupHeader} ({sw.ElapsedMilliseconds} ms): {Strings.FormatDecimal(totalMb, "0.#")} MB.");
            if (showToast)
                ShowToast($"{Strings.FormatDecimal(totalMb, "0.#")} MB");
        }
        finally
        {
            _session.SetScanningTempCleanup(false);
        }
    }

    private async Task CleanSelectedTempCategoriesAsync(IReadOnlySet<TempCleanupCategoryId> selected)
    {
        bool isAdmin = OptimizationEngine.IsAdministrator();
        bool isCross = _session.Elevation.IsCrossAccountElevation;

        if ((selected.Contains(TempCleanupCategoryId.SystemTemp) || selected.Contains(TempCleanupCategoryId.KernelCrashDumps))
            && TryPromptAdminRestartIfNeeded(true, Strings.TempCleanupHeader))
            return;

        await RunExclusiveMutationAsync(SafeTempCleanupModule.ModuleId, isRevert: false, async () =>
        {
            var proof = new List<string>();
            var sw = Stopwatch.StartNew();
            var res = await Task.Run(() => SafeTempCleanupModule.CleanSelectedCategories(selected, isAdmin, isCross, proof));
            sw.Stop();

            AppendLog(Strings.LogApplyModuleFormat(SafeTempCleanupModule.ModuleId, sw.ElapsedMilliseconds, res.Message));
            _session.RecordAppliedAction(Strings.TempCleanupHeader, res.Message, res.Success);
            HandleOperationFeedback(res with { ProofSummaryLines = proof.Count > 0 ? proof : res.ProofSummaryLines });
            var updatedCats = await SafeTempCleanupModule.ScanCategoriesAsync(isAdmin, isCross);
            _session.UpdateTempCleanupCategories(updatedCats);
            return false; // No need for full hardware rescan after temp cleanup
        }, Strings.LogTriggerVerifyRead);
    }

    private async Task RunHealthQuickCheckAsync()
    {
        if (TryPromptAdminRestartIfNeeded(true, Strings.HealthQuickCheckButton))
            return;

        if (!await _opLock.WaitAsync(0))
        {
            ShowToast(Strings.BusyOperationToast, isError: false);
            return;
        }

        _session.SetHealthProgress(new SystemHealthProgress(
            SystemHealthOperationMode.QuickCheck,
            Strings.HealthQuickCheckRunningElapsedFormat(TimeSpan.Zero),
            10,
            CanCancel: false,
            Elapsed: TimeSpan.Zero,
            LogEntries: Array.Empty<SystemHealthLogEntry>()));

        try
        {
            var res = await Task.Run(() => _healthService.RunQuickCheckAsync(
                OptimizationEngine.IsAdministrator(),
                p => _session.SetHealthProgress(p)));

            _session.SetHealthResult(res);
            AppendLog(Strings.LogHealthQuickCheckFormat(res.GetLocalizedSummary()));
            if (res.RequiresElevation)
                PromptAdminRestartDialog(Strings.HealthQuickCheckButton);
            else if (res.Verdict == SystemHealthVerdict.Healthy)
                ShowToast(res.GetLocalizedSummary(), isError: false);
            else
                ShowToast(res.GetLocalizedSummary(), isError: res.Verdict == SystemHealthVerdict.Failed, isWarning: res.Verdict == SystemHealthVerdict.CorruptionDetected);
        }
        catch
        {
            _session.SetHealthProgress(null);
            throw;
        }
        finally
        {
            _opLock.Release();
        }
    }

    private async Task RunHealthDeepVerifyAsync()
    {
        if (TryPromptAdminRestartIfNeeded(true, Strings.HealthDeepVerifyButton))
            return;

        bool confirmed = ThemedDialog.ShowConfirm(
            this,
            Strings.HealthDeepVerifyConfirmTitle,
            Strings.HealthDeepVerifyConfirmBody,
            confirmText: Strings.HealthDeepVerifyConfirmButton,
            cancelText: Strings.RestartCancelButton);
        if (!confirmed)
            return;

        if (!await _opLock.WaitAsync(0))
        {
            ShowToast(Strings.BusyOperationToast, isError: false);
            return;
        }

        _session.SetHealthProgress(new SystemHealthProgress(
            SystemHealthOperationMode.DeepVerify,
            Strings.HealthDeepVerifyRunningElapsedFormat(0, TimeSpan.Zero),
            0,
            CanCancel: true,
            Elapsed: TimeSpan.Zero,
            LogEntries: Array.Empty<SystemHealthLogEntry>()));

        try
        {
            var res = await Task.Run(() => _healthService.RunDeepVerifyAsync(
                OptimizationEngine.IsAdministrator(),
                p => _session.SetHealthProgress(p)));

            _session.SetHealthResult(res);
            AppendLog(Strings.LogHealthDeepVerifyFormat(res.GetLocalizedSummary()));
            if (res.RequiresElevation)
                PromptAdminRestartDialog(Strings.HealthDeepVerifyButton);
            else if (res.Verdict == SystemHealthVerdict.Healthy)
                ShowToast(res.GetLocalizedSummary(), isError: false);
            else if (res.Verdict is SystemHealthVerdict.Cancelled or SystemHealthVerdict.CorruptionDetected)
                ShowToast(res.GetLocalizedSummary(), isError: false, isWarning: true);
            else
                ShowToast(res.GetLocalizedSummary(), isError: true);
        }
        catch
        {
            _session.SetHealthProgress(null);
            throw;
        }
        finally
        {
            _opLock.Release();
        }
    }

    private void CancelHealthVerifyOnly()
    {
        if (_healthService.TryCancelVerifyOnly())
            AppendLog(Strings.LogHealthCancelVerify);
    }

    private async Task RunHealthRepairAsync()
    {
        if (!_session.CanOfferHealthRepair)
        {
            ShowToast(Strings.HealthRepairRequiresCorruption, isError: false, isWarning: true);
            return;
        }

        if (TryPromptAdminRestartIfNeeded(true, Strings.HealthRepairButton))
            return;

        bool confirmed = ThemedDialog.ShowConfirm(
            this,
            Strings.HealthRepairConfirmTitle,
            Strings.HealthRepairConfirmBody,
            confirmText: Strings.HealthRepairConfirmButton,
            cancelText: Strings.RestartCancelButton);
        if (!confirmed)
            return;

        if (!await _opLock.WaitAsync(0))
        {
            ShowToast(Strings.BusyOperationToast, isError: false);
            return;
        }

        _session.SetHealthProgress(new SystemHealthProgress(
            SystemHealthOperationMode.Repair,
            Strings.HealthRepairRestorePointElapsedFormat(TimeSpan.Zero),
            5,
            CanCancel: false,
            Elapsed: TimeSpan.Zero,
            LogEntries: Array.Empty<SystemHealthLogEntry>(),
            ActiveStep: 0));

        try
        {
            int restorePointLogged = 0;
            var res = await Task.Run(() => _healthService.RunRepairAsync(
                OptimizationEngine.IsAdministrator(),
                _session.CanOfferHealthRepair,
                _session.BackupManager,
                p =>
                {
                    _session.SetHealthProgress(p);
                    if (!string.IsNullOrWhiteSpace(p.RestorePointNote)
                        && Interlocked.Exchange(ref restorePointLogged, 1) == 0)
                    {
                        string note = p.RestorePointNote;
                        bool rpFailed = p.RestorePointFailed;
                        _ = Dispatcher.InvokeAsync(() =>
                        {
                            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
                                return;
                            AppendLog(Strings.LogRestorePointNoteFormat(note));
                            if (rpFailed)
                                ShowToast(note, isError: false, isWarning: true);
                        });
                    }
                }));

            _session.SetHealthResult(res);
            if (!string.IsNullOrWhiteSpace(res.RestorePointNote)
                && Interlocked.Exchange(ref restorePointLogged, 1) == 0)
            {
                AppendLog(Strings.LogRestorePointNoteFormat(res.RestorePointNote));
                if (res.RestorePointFailed)
                    ShowToast(res.RestorePointNote, isError: false, isWarning: true);
            }
            AppendLog(Strings.LogHealthRepairFormat(res.GetLocalizedSummary()));
            _session.RecordAppliedAction(Strings.HealthRepairTitle, res.GetLocalizedSummary(), res.Verdict == SystemHealthVerdict.Repaired);
            if (res.RequiresElevation)
                PromptAdminRestartDialog(Strings.HealthRepairButton);
            else if (res.Verdict == SystemHealthVerdict.Repaired)
                ShowToast(res.GetLocalizedSummary(), isError: false);
            else
                ShowToast(res.GetLocalizedSummary(), isError: true);
        }
        catch
        {
            _session.SetHealthProgress(null);
            throw;
        }
        finally
        {
            _opLock.Release();
        }
    }

    // ---- Raw Input Mouse Polling & Win32 WM_GETMINMAXINFO ----

    private void StartMousePollingTest()
    {
        if (_mouseRawInputActive) return;

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;

        if (!_wndProcHooked)
        {
            _hwndSource = HwndSource.FromHwnd(hwnd);
            _hwndSource?.AddHook(WndProc);
            _wndProcHooked = _hwndSource is not null;
        }

        if (!GameLabService.RegisterWindowMouseRawInput(hwnd, out int win32Error))
        {
            string errMsg = Strings.LabMouseRegisterFailedFormat(win32Error);
            AppendLog(errMsg);
            ShowToast(errMsg, isError: true);
            return;
        }

        _mouseTestTimestampsUs.Clear();
        _mouseTestTimestampsUs.EnsureCapacity(GameLabService.MouseTestTimestampCapacity);
        _mouseRawInputActive = true;
        _mouseTestRemaining = GameLabService.MouseTestDurationSeconds;
        _session.SetMouseTesting(true, _mouseTestRemaining);

        _mouseTestTimer?.Stop();
        _mouseTestTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _mouseTestTimer.Tick += (_, _) =>
        {
            _mouseTestRemaining--;
            if (_mouseTestRemaining <= 0)
                StopMousePollingTest(finalizeResult: true);
            else
                _session.SetMouseTesting(true, _mouseTestRemaining);
        };
        _mouseTestTimer.Start();
        AppendLog(Strings.LogLabMouseStarted);
    }

    private void StopMousePollingTest(bool finalizeResult)
    {
        _mouseTestTimer?.Stop();
        _mouseTestTimer = null;

        if (_mouseRawInputActive)
        {
            _mouseRawInputActive = false;
            GameLabService.UnregisterWindowMouseRawInput();
        }

        if (finalizeResult)
        {
            var res = GameLabService.AnalyzeMousePollingTimestampsUs(_mouseTestTimestampsUs, GameLabService.MouseTestDurationSeconds);
            _session.SetMousePollingResult(res);
            AppendLog(Strings.LogLabMouseResultFormat(res.MeasuredHz, res.EstimatedStandardHz, res.JitterMs, res.SampleCount));
        }
        else
        {
            _session.SetMouseTesting(false, 0);
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_GETMINMAXINFO)
        {
            WmGetMinMaxInfo(hwnd, lParam);
            handled = true;
            return IntPtr.Zero;
        }

        if (msg == GameLabService.WmInputMessage && _mouseRawInputActive && GameLabService.IsMouseRawInputHandle(lParam))
        {
            double us = Stopwatch.GetTimestamp() * 1_000_000.0 / Stopwatch.Frequency;
            _mouseTestTimestampsUs.Add(us);
        }

        return IntPtr.Zero;
    }

    private static void WmGetMinMaxInfo(IntPtr hwnd, IntPtr lParam)
    {
        var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
        IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        if (monitor != IntPtr.Zero)
        {
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (GetMonitorInfoW(monitor, ref info))
            {
                RECT work = info.rcWork;
                RECT mon = info.rcMonitor;
                mmi.ptMaxPosition.X = Math.Abs(work.Left - mon.Left);
                mmi.ptMaxPosition.Y = Math.Abs(work.Top - mon.Top);
                mmi.ptMaxSize.X = Math.Abs(work.Right - work.Left);
                mmi.ptMaxSize.Y = Math.Abs(work.Bottom - work.Top);
            }
        }
        Marshal.StructureToPtr(mmi, lParam, fDeleteOld: true);
    }

    private void PopulateProofModal()
    {
        var hw = _session.Hardware;
        if (hw is not null)
        {
            var timer = ProofSnapshotService.QueryTimerResolution();
            var rebar = _session.LastReBarStatus ?? ProofSnapshotService.DetectPrimaryGpuReBar(hw);
            var metrics = ProofSnapshotService.BuildDeterministicMetrics(hw, _session.GetSafeBaselineProgress(), timer, rebar);

            var okFg = (Brush)FindResource("StatusOkFg");
            var warnFg = (Brush)FindResource("StatusWarnFg");
            LstDeterministicProof.ItemsSource = metrics
                .Select(m => new DeterministicProofRowView(m.Label, m.Value, m.IsHealthyTone ? okFg : warnFg))
                .ToList();
        }

        bool hasApplied = _session.LastProofLines.Count > 0;
        TxtProofTitle.Text = hasApplied
            ? Strings.ProofModalTitleFormat(_session.LastProofLines.Count)
            : Strings.ProofModalDefaultTitle;
        TxtProofNoChanges.Visibility = hasApplied ? Visibility.Collapsed : Visibility.Visible;
        LstProofLines.ItemsSource = _session.LastProofLines;
    }

    private void BtnWelcomeContinue_Click(object sender, RoutedEventArgs e)
    {
        WelcomeModalOverlay.Visibility = Visibility.Collapsed;
        try
        {
            WelcomeStateService.MarkWelcomeShown(AppInfo.Version);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("MainWindow.MarkWelcomeShown", ex);
        }
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (ShouldBlockCloseDuringHealthOperation(_healthService.ActiveMode))
        {
            e.Cancel = true;
            ThemedDialog.ShowError(
                this,
                Strings.HealthRepairCloseBlockedTitle,
                Strings.HealthRepairCloseBlockedBody);
            return;
        }

        if (ShouldCancelVerifyOnClose(_healthService.ActiveMode))
            _healthService.TryCancelVerifyOnly();

        _timerJitterCts?.Cancel();
        StopMousePollingTest(finalizeResult: false);
        if (_wndProcHooked && _hwndSource is not null)
        {
            _hwndSource.RemoveHook(WndProc);
            _wndProcHooked = false;
        }

        if (!ShouldPromptPendingRebootOnClose(_session.PendingReboot, _pendingRebootCloseAcknowledged))
            return;

        _pendingRebootCloseAcknowledged = true;
        bool wantRestart = ThemedDialog.ShowConfirm(
            this,
            Strings.PendingRebootCloseTitle,
            _session.BuildPendingRebootCloseBody(),
            confirmText: Strings.PendingRebootCloseRestartButton,
            cancelText: Strings.PendingRebootCloseExitButton);

        if (wantRestart)
            TriggerSafeRestartSequence();
    }

    private void TryLaunchUri(string uri, string logMsg)
    {
        if (uri is not ("ms-settings:display" or "ms-settings:storage" or "ms-settings:startupapps"))
            return;
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
            AppendLog(logMsg);
        }
        catch (Exception ex)
        {
            ShowToast(Strings.SettingsLaunchFailedToastFormat(ex.Message), isError: true);
        }
    }

    private async Task CopyReportAsync()
    {
        var hw = _session.Hardware;
        if (hw is null) return;
        var mods = _session.Modules;
        var ctx = _session.BuildReportSessionContext(60);

        try
        {
            string md = await Task.Run(() => _session.Engine.BuildDiagnosticMarkdownReport(hw, mods, ctx));
            Clipboard.SetText(md);
            OverviewViewControl.ShowCopySuccessFeedback();
            AppendLog(Strings.OverviewReportCopiedLog);
            ShowToast(Strings.OverviewReportCopiedToast);
        }
        catch (Exception ex)
        {
            ShowToast(Strings.ClipboardErrorToastFormat(ex.Message), isError: true);
        }
    }

    private async Task ExportReportAsync()
    {
        var hw = _session.Hardware;
        if (hw is null) return;

        var dlg = new SaveFileDialog
        {
            Title = Strings.DialogReportSaveTitle,
            Filter = Strings.DialogReportFilter,
            FileName = OptimizationEngine.BuildDefaultReportFileName(hw)
        };
        if (dlg.ShowDialog(this) != true)
            return;

        var mods = _session.Modules;
        var ctx = _session.BuildReportSessionContext(60);
        string targetPath = dlg.FileName;
        bool isPlainText = string.Equals(Path.GetExtension(targetPath), ".txt", StringComparison.OrdinalIgnoreCase);

        try
        {
            await Task.Run(() =>
            {
                string content = isPlainText
                    ? _session.Engine.BuildDiagnosticPlainTextReport(hw, mods, ctx)
                    : _session.Engine.BuildDiagnosticMarkdownReport(hw, mods, ctx);
                File.WriteAllText(targetPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            });

            OverviewViewControl.ShowExportSuccessFeedback();
            AppendLog(Strings.LogReportSavedFormat(Path.GetFileName(targetPath)));
            ShowToast(Strings.ReportSavedToastFormat(Path.GetFileName(targetPath)));
        }
        catch (Exception ex)
        {
            ShowToast(Strings.ReportSaveFailedToastFormat(ex.Message), isError: true);
        }
    }

    // ---- Shell Event Handlers ----

    private void BtnMinimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

    private void BtnTabOverview_Click(object sender, RoutedEventArgs e) => SelectTab(0);
    private void BtnTabOptimizations_Click(object sender, RoutedEventArgs e) => SelectTab(1);
    private void BtnTabDiagnostics_Click(object sender, RoutedEventArgs e) => SelectTab(2);
    private void BtnTabMaintenance_Click(object sender, RoutedEventArgs e) => SelectTab(3);
    private void BtnTabBackups_Click(object sender, RoutedEventArgs e) => SelectTab(4);

    private void BtnCloseDetailModal_Click(object sender, RoutedEventArgs e)
    {
        DetailModalOverlay.Visibility = Visibility.Collapsed;
        _openDetailModuleId = null;
    }

    private void DetailModalBackdrop_MouseDown(object sender, MouseButtonEventArgs e)
    {
        DetailModalOverlay.Visibility = Visibility.Collapsed;
        _openDetailModuleId = null;
    }

    private void BtnDetailApply_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_openDetailModuleId)) return;
        string targetId = _openDetailModuleId;
        SafeAsync.Run("MainWindow.DetailApply", () => ApplySingleModuleAsync(targetId), OnAsyncError, Dispatcher);
    }

    private void BtnDetailRevert_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_openDetailModuleId)) return;
        string targetId = _openDetailModuleId;
        SafeAsync.Run("MainWindow.DetailRevert", () => RevertSingleModuleAsync(targetId), OnAsyncError, Dispatcher);
    }

    private void BtnToggleLogOverlay_Click(object sender, RoutedEventArgs e)
    {
        bool opening = LogModalOverlay.Visibility != Visibility.Visible;
        LogModalOverlay.Visibility = opening ? Visibility.Visible : Visibility.Collapsed;
        if (opening)
        {
            TxtLogConsole.Text = string.Join(Environment.NewLine, _logLines);
            TxtLogConsole.ScrollToEnd();
            UiMotionHelper.AnimateModalOpen(LogModalOverlay, LogModalCard);
        }
    }

    private void BtnCloseLogModal_Click(object sender, RoutedEventArgs e) => LogModalOverlay.Visibility = Visibility.Collapsed;
    private void LogModalBackdrop_MouseDown(object sender, MouseButtonEventArgs e) => LogModalOverlay.Visibility = Visibility.Collapsed;

    private void BtnOpenBackupFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string dir = _session.BackupManager.BackupsDirectory;
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
            AppendLog(Strings.LogBackupFolderOpenedFormat(dir));
        }
        catch (Exception ex)
        {
            ShowToast(Strings.BackupFolderOpenFailedToastFormat(ex.Message), isError: true);
        }
    }

    private void BtnShowProofLink_Click(object sender, RoutedEventArgs e)
    {
        PopulateProofModal();
        ProofModalOverlay.Visibility = Visibility.Visible;
        UiMotionHelper.AnimateModalOpen(ProofModalOverlay, ProofModalCard);
    }
    private void BtnCloseProofModal_Click(object sender, RoutedEventArgs e) => ProofModalOverlay.Visibility = Visibility.Collapsed;
    private void ProofModalBackdrop_MouseDown(object sender, MouseButtonEventArgs e) => ProofModalOverlay.Visibility = Visibility.Collapsed;

    private void ModalContent_MouseDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private void BtnRepairDrift_Click(object sender, RoutedEventArgs e) =>
        SafeAsync.Run("MainWindow.RepairDrift", RepairDriftAsync, OnAsyncError, Dispatcher);

    private void BtnClosePostActionBar_Click(object sender, RoutedEventArgs e) =>
        PanelPostActionBar.Visibility = Visibility.Collapsed;

    private void BtnPostActionRestart_Click(object sender, RoutedEventArgs e)
    {
        bool confirmed = ThemedDialog.ShowConfirm(
            this,
            Strings.RestartConfirmTitle,
            Strings.RestartConfirmBody,
            confirmText: Strings.RestartConfirmButton,
            cancelText: Strings.RestartCancelButton);

        if (!confirmed)
            return;

        TriggerSafeRestartSequence();
    }

    private void TriggerSafeRestartSequence()
    {
        try
        {
            var (fileName, arguments) = BuildSafeRestartCommand(5);
            Process.Start(new ProcessStartInfo(fileName, arguments)
            {
                CreateNoWindow = true,
                UseShellExecute = false
            });

            bool abortRequested = ThemedDialog.ShowConfirm(
                this,
                Strings.RestartStartedTitle,
                Strings.RestartStartedBody,
                confirmText: Strings.RestartAbortButton,
                cancelText: Strings.RestartContinueButton);

            if (abortRequested)
            {
                var (abortExe, abortArgs) = BuildAbortRestartCommand();
                Process.Start(new ProcessStartInfo(abortExe, abortArgs)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                ShowToast(Strings.RestartAbortedToast);
            }
        }
        catch (Exception ex)
        {
            ShowToast(Strings.RestartFailedToastFormat(ex.Message), isError: true);
        }
    }

    private void BtnClearLog_Click(object sender, RoutedEventArgs e)
    {
        _logLines.Clear();
        _session.ClearSessionLogLines();
        TxtLogConsole.Clear();
        TxtStatusLogLabel.Text = Strings.RailLogButtonFormat(0);
    }

    private void BtnRestartAdmin_Click(object sender, RoutedEventArgs e)
    {
        if (OptimizationEngine.RestartAsAdministrator())
            Application.Current.Shutdown();
        else
            ShowToast(Strings.AdminElevationDeclined, isError: true);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (WelcomeModalOverlay.Visibility == Visibility.Visible)
            return;

        if (e.Key == Key.Escape)
        {
            if (DryRunModalOverlay.Visibility == Visibility.Visible)
            {
                CloseDryRunModal(confirmed: false);
                e.Handled = true;
                return;
            }
            if (DetailModalOverlay.Visibility == Visibility.Visible)
            {
                DetailModalOverlay.Visibility = Visibility.Collapsed;
                _openDetailModuleId = null;
                e.Handled = true;
                return;
            }
            if (LogModalOverlay.Visibility == Visibility.Visible)
            {
                LogModalOverlay.Visibility = Visibility.Collapsed;
                e.Handled = true;
                return;
            }
            if (ProofModalOverlay.Visibility == Visibility.Visible)
            {
                ProofModalOverlay.Visibility = Visibility.Collapsed;
                e.Handled = true;
                return;
            }
        }

        if (e.Key == Key.F5 || (e.Key == Key.R && Keyboard.Modifiers == ModifierKeys.Control))
        {
            e.Handled = true;
            SelectTab(0);
            OverviewViewControl.MarkManualScanRequested();
            SafeAsync.Run("MainWindow.ShortcutRescan", () => RunFullRefreshAsync(Strings.LogTriggerShortcutScan), OnAsyncError, Dispatcher);
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.D1)
        {
            e.Handled = true;
            SelectTab(0);
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.D2)
        {
            e.Handled = true;
            SelectTab(1);
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.D3)
        {
            e.Handled = true;
            SelectTab(2);
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.D4)
        {
            e.Handled = true;
            SelectTab(3);
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.D5)
        {
            e.Handled = true;
            SelectTab(4);
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.L)
        {
            e.Handled = true;
            BtnToggleLogOverlay_Click(this, new RoutedEventArgs());
        }
        else if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.C)
        {
            e.Handled = true;
            SafeAsync.Run("MainWindow.ShortcutCopyReport", CopyReportAsync, OnAsyncError, Dispatcher);
        }
    }
}
