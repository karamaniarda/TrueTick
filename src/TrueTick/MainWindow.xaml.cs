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

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly AppSession _session;
    private readonly DispatcherTimer _toastTimer;
    private readonly DispatcherTimer _recentAppliedTimer;
    private readonly List<string> _logLines = new();
    private readonly SemaphoreSlim _opLock = new(1, 1);
    private readonly SystemHealthService _healthService = new();
    private readonly List<double> _mouseTestTimestampsUs = new();
    private DispatcherTimer? _mouseTestTimer;
    private HwndSource? _hwndSource;
    private bool _mouseRawInputHooked;
    private bool _mouseRawInputActive;
    private int _mouseTestRemaining;
    private int _activeTabIndex = -1;
    private int _tabAnimationGeneration;
    private bool _pendingRebootCloseAcknowledged;
    private bool _logoIntroStarted;
    private StartupOverlayPlan? _startupOverlayPlan;

    private string? _openDetailModuleId;
    private bool _hasScannedGames;
    private bool _hasScannedMaintenance;
    private int _lastPostActionCount;
    private bool _lastPostActionRequiresReboot;
    private int _shellRenderPending;

    public MainWindow()
    {
        InitializeComponent();
        TxtAppVersion.Text = AppInfo.ShortDisplayVersion;
        TxtAppVersion.ToolTip = AppInfo.DisplayVersion;

        if (UiMotionHelper.ShouldAnimate())
        {
            LogoIntroOverlay.Opacity = 1.0;
            LogoIntroOverlay.IsHitTestVisible = true;
            LogoIntroOverlay.Visibility = Visibility.Visible;
            ImgLogoIntro.Opacity = 0.0;
        }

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

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        ContentRendered += OnContentRendered;
        Closing += OnWindowClosing;
    }

    private void BindViews()
    {
        OverviewViewControl.BindSession(_session);
        OverviewViewControl.RescanRequested += () =>
            SafeAsync.Run("MainWindow.Rescan", () => RunFullRefreshAsync(Strings.LogTriggerManualScan), OnAsyncError, Dispatcher);
        OverviewViewControl.CopyReportRequested += CopyReport;
        OverviewViewControl.ExportReportRequested += ExportReport;
        OverviewViewControl.FindingActionRequested += ExecuteFindingAction;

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

        GameViewControl.BindSession(_session);
        GameViewControl.CheckReadinessRequested += () =>
            SafeAsync.Run("MainWindow.GameReadiness", RunGameReadinessCheckAsync, OnAsyncError, Dispatcher);
        GameViewControl.ReadinessActionRequested += ExecuteReadinessAction;
        GameViewControl.ScanGamesRequested += () =>
            SafeAsync.Run("MainWindow.ScanGames", () => ScanInstalledGamesAsync(showToast: true), OnAsyncError, Dispatcher);
        GameViewControl.AddGameFolderRequested += () =>
            SafeAsync.Run("MainWindow.AddGameFolder", AddGameFolderAsync, OnAsyncError, Dispatcher);
        GameViewControl.AddManualGameRequested += () =>
            SafeAsync.Run("MainWindow.AddManualGame", AddManualGameAsync, OnAsyncError, Dispatcher);
        GameViewControl.SelectGameRequested += gameId => _session.SelectGame(gameId);
        GameViewControl.ConfirmGameExeRequested += gameId =>
            SafeAsync.Run("MainWindow.ConfirmGameExe", () => ConfirmGameExeAsync(gameId), OnAsyncError, Dispatcher);
        GameViewControl.ChangeGameExeRequested += gameId =>
            SafeAsync.Run("MainWindow.ChangeGameExe", () => ChangeGameExeAsync(gameId), OnAsyncError, Dispatcher);
        GameViewControl.AssignHighPerfGpuRequested += gameId =>
            SafeAsync.Run("MainWindow.AssignGameGpu", () => AssignHighPerfGpuAsync(gameId), OnAsyncError, Dispatcher);
        GameViewControl.RevertGameGpuRequested += gameId =>
            SafeAsync.Run("MainWindow.RevertGameGpu", () => RevertGameGpuAsync(gameId), OnAsyncError, Dispatcher);
        GameViewControl.RemoveManualGameRequested += gameId =>
            SafeAsync.Run("MainWindow.RemoveManualGame", () => RemoveManualGameAsync(gameId), OnAsyncError, Dispatcher);
        GameViewControl.StartMousePollingTestRequested += StartMousePollingTest;
        GameViewControl.MeasureTimerResolutionRequested += MeasureTimerResolution;
        GameViewControl.MeasureGatewayPingRequested += () =>
            SafeAsync.Run("MainWindow.MeasureGatewayPing", MeasureGatewayPingAsync, OnAsyncError, Dispatcher);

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
        MaintenanceViewControl.RunHealthQuickCheckRequested += () =>
            SafeAsync.Run("MainWindow.HealthQuickCheck", RunHealthQuickCheckAsync, OnAsyncError, Dispatcher);
        MaintenanceViewControl.RunHealthDeepVerifyRequested += () =>
            SafeAsync.Run("MainWindow.HealthDeepVerify", RunHealthDeepVerifyAsync, OnAsyncError, Dispatcher);
        MaintenanceViewControl.CancelHealthVerifyRequested += CancelHealthVerifyOnly;
        MaintenanceViewControl.RunHealthRepairRequested += () =>
            SafeAsync.Run("MainWindow.HealthRepair", RunHealthRepairAsync, OnAsyncError, Dispatcher);
        MaintenanceViewControl.RefreshMsiRequested += () =>
            SafeAsync.Run("MainWindow.RefreshMsi", () => ScanMsiDiagnosticsAsync(showToast: true), OnAsyncError, Dispatcher);

        BackupsViewControl.BindSession(_session);
        BackupsViewControl.RestoreSelectedRequested += selected =>
            SafeAsync.Run("MainWindow.RestoreSelected", () => RestoreSelectedBackupAsync(selected), OnAsyncError, Dispatcher);
        BackupsViewControl.RestoreAllRequested += () =>
            SafeAsync.Run("MainWindow.RestoreAll", RestoreAllBackupsAsync, OnAsyncError, Dispatcher);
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
        }
        catch { }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        UpdateRoleIndicator();
        UpdateLanguageToggleVisuals();
        TxtStatusLogLabel.Text = Strings.StatusLogFormat(_logLines.Count);

        var welcomeState = WelcomeStateService.LoadState();
        bool shouldShowWelcome = WelcomeStateService.ShouldShowWelcome(welcomeState.LastWelcomeVersion, AppInfo.Version);
        var introPlan = UiMotionHelper.PlanStartupOverlaySequence(shouldShowWelcome);
        _startupOverlayPlan = introPlan;

        SelectTab(0, animate: !introPlan.ShowLogoIntro);
        OptimizationsViewControl.SelectTier(ModuleTier.Recommended);
        Activate();
        if (_session.Elevation.IsCrossAccountElevation)
        {
            AppendLog(Strings.LogWarnPrefixFormat(Strings.CrossAccountHkcuLockReason));
            ShowToast(Strings.CrossAccountHkcuLockReason, isError: false, isWarning: true);
        }

        // İlk tarama logo giriş animasyonu ile paralel başlar
        SafeAsync.Run("MainWindow.OnLoaded", () => RunFullRefreshAsync(Strings.LogTriggerStartupScan), OnAsyncError, Dispatcher);

        if (!introPlan.ShowLogoIntro)
        {
            _logoIntroStarted = true;
            LogoIntroOverlay.Visibility = Visibility.Collapsed;
            LogoIntroOverlay.IsHitTestVisible = false;
            if (introPlan.ShowWelcomeImmediately)
                ShowWelcomeModal();
        }
    }

    private void OnContentRendered(object? sender, EventArgs e)
    {
        if (_logoIntroStarted)
            return;

        _logoIntroStarted = true;
        var introPlan = _startupOverlayPlan ?? UiMotionHelper.PlanStartupOverlaySequence(shouldShowWelcome: false);
        if (!introPlan.ShowLogoIntro)
            return;

        UiMotionHelper.AnimateLogoIntro(
            LogoIntroOverlay,
            ImgLogoIntro,
            onCompleted: () =>
            {
                if (introPlan.DeferWelcomeUntilIntroComplete)
                    ShowWelcomeModal();
            });
    }

    private void ShowWelcomeModal()
    {
        WelcomeModalOverlay.Visibility = Visibility.Visible;
        UiMotionHelper.AnimateFadeIn(WelcomeModalOverlay);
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
        var (ready, total) = _session.GetSafeBaselineProgress();
        TxtStatusSummary.Text = Strings.StatusSummaryFormat(ready, total);

        var drifted = _session.GetDriftedModules();
        if (drifted.Count > 0)
        {
            TxtStatusDriftLabel.Text = Strings.StatusDriftCountFormat(drifted.Count);
            BtnStatusRepairDrift.IsEnabled = !_session.IsOperationBusy;
            PanelStatusDrift.Visibility = Visibility.Visible;
        }
        else
        {
            PanelStatusDrift.Visibility = Visibility.Collapsed;
        }

        if (!string.IsNullOrWhiteSpace(_openDetailModuleId) && DetailModalOverlay.Visibility == Visibility.Visible)
            PopulateDetailModal(_openDetailModuleId);
        if (ProofModalOverlay.Visibility == Visibility.Visible)
            PopulateProofModal(syncSessionTimer: false);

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
        TxtStatusLogLabel.Text = Strings.StatusLogFormat(_logLines.Count);
    }

    private void UpdateLanguageToggleVisuals()
    {
        bool isEn = LocalizationService.IsEnglish;
        var activeBg = (Brush)FindResource("AccentSubtleBg");
        var activeFg = (Brush)FindResource("AccentBrush");
        var inactiveFg = (Brush)FindResource("TextMuted");

        BtnLangTr.Background = isEn ? Brushes.Transparent : activeBg;
        BtnLangTr.Foreground = isEn ? inactiveFg : activeFg;
        BtnLangEn.Background = isEn ? activeBg : Brushes.Transparent;
        BtnLangEn.Foreground = isEn ? activeFg : inactiveFg;
    }

    private void SwitchLanguage(AppLanguage language)
    {
        if (LocalizationService.CurrentLanguage == language)
            return;

        LocalizationService.SetLanguage(language, persist: true);
        UpdateLanguageToggleVisuals();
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

    private void SelectTab(int index, bool animate = true)
    {
        bool changed = _activeTabIndex != index;
        _activeTabIndex = index;

        if (_mouseRawInputActive && index != 2)
            StopMousePollingTest(finalizeResult: false);

        OverviewViewControl.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        OptimizationsViewControl.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        GameViewControl.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
        MaintenanceViewControl.Visibility = index == 3 ? Visibility.Visible : Visibility.Collapsed;
        BackupsViewControl.Visibility = index == 4 ? Visibility.Visible : Visibility.Collapsed;

        ApplyTopTabStyle(BtnTabOverview, index == 0);
        ApplyTopTabStyle(BtnTabOptimizations, index == 1);
        ApplyTopTabStyle(BtnTabGame, index == 2);
        ApplyTopTabStyle(BtnTabMaintenance, index == 3);
        ApplyTopTabStyle(BtnTabBackups, index == 4);

        if (changed && animate)
        {
            UIElement activeControl = index switch
            {
                0 => OverviewViewControl,
                1 => OptimizationsViewControl,
                2 => GameViewControl,
                3 => MaintenanceViewControl,
                _ => BackupsViewControl
            };

            int generation = ++_tabAnimationGeneration;
            if (!UiMotionHelper.ShouldAnimate())
            {
                UiMotionHelper.AnimateTabEntrance(activeControl);
            }
            else
            {
                // İlk açılışta layout/measure maliyetinin animasyonu yutmasını önlemek için
                // öğeyi Opacity=0 hazırlayıp Loaded önceliğinde geçişi başlat.
                UiMotionHelper.PrepareTabEntrance(activeControl);
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
                {
                    if (_tabAnimationGeneration == generation
                        && _activeTabIndex == index
                        && activeControl.Visibility == Visibility.Visible)
                    {
                        UiMotionHelper.AnimateTabEntrance(activeControl);
                    }
                });
            }
        }

        if (index == 2 && !_hasScannedGames)
            SafeAsync.Run("MainWindow.InitialGameScan", () => ScanInstalledGamesAsync(showToast: false), OnAsyncError, Dispatcher);

        if (index == 3 && !_hasScannedMaintenance)
            SafeAsync.Run("MainWindow.InitialMaintenanceScan", InitialMaintenanceScanAsync, OnAsyncError, Dispatcher);

        if (index == 4)
            BackupsViewControl.RefreshBackups();
    }

    private void ApplyTopTabStyle(Button btn, bool active)
    {
        btn.Foreground = (Brush)FindResource(active ? "TextPrimary" : "TextSecondary");
        btn.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        btn.BorderBrush = active ? (Brush)FindResource("AccentBrush") : Brushes.Transparent;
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

        TxtLogConsole.Text = string.Join(Environment.NewLine, _logLines);
        TxtLogConsole.ScrollToEnd();
        TxtStatusLogLabel.Text = Strings.StatusLogFormat(_logLines.Count);
    }

    private void ShowToast(string message, bool isError = false, bool isWarning = false)
    {
        TxtToastText.Text = message;
        TxtToastIcon.Text = isError ? "\uE783" : (isWarning ? "\uE7BA" : "\uE73E");
        TxtToastIcon.Foreground = (Brush)FindResource(isError ? "StatusErrFg" : (isWarning ? "StatusWarnFg" : "StatusOkFg"));
        ToastBorder.Visibility = Visibility.Visible;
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
            BtnShowProofLink.Visibility = Visibility.Visible;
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
        PanelPostActionBar.Visibility = Visibility.Visible;
    }

    private void TriggerRecentAppliedFeedback(string? moduleId, bool isBulk)
    {
        _session.SetRecentApplied(moduleId, isBulk);
        _recentAppliedTimer.Stop();
        _recentAppliedTimer.Start();
    }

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
        var sw = Stopwatch.StartNew();

        try
        {
            var (hw, mods, rebar, timer) = await Task.Run(() =>
            {
                var snap = HardwareProbe.Probe();
                var inspected = _session.Engine.InspectAll(snap, useCachedMaintenanceScan);
                var rebarStatus = ProofSnapshotService.DetectPrimaryGpuReBar(snap);
                var timerSnap = GameLabService.QueryTimerResolution();
                return (snap, inspected, rebarStatus, timerSnap);
            });
            sw.Stop();

            _session.SetReBarStatus(rebar);
            _session.SetTimerResolution(timer);
            _session.UpdateSnapshot(hw, mods, recomputeSortOrder);
            BtnShowProofLink.Visibility = Visibility.Visible;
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
                    await RunFullRefreshCoreAsync(refreshTrigger, recomputeSortOrder: false, useCachedMaintenanceScan: true);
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

        var pendingMods = _session.Modules
            .Where(m => m.Tier == ModuleTier.Recommended && m.AutoRecommended && m.State == ModuleState.Improvable)
            .ToList();
        var pendingIds = pendingMods.Select(m => m.Id).ToList();

        if (pendingMods.Any(m => m.RequiresAdmin) && TryPromptAdminRestartIfNeeded(true, Strings.ApplyRecommendedButton))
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

            if (res.Success && pendingIds.Count > 0)
            {
                succeeded = true;
                appliedCount = res.ProofSummaryLines is { Count: > 0 } ? res.ProofSummaryLines.Count : pendingIds.Count;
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

        if (_session.Modules.Any(m => m.IsDrifted && m.RequiresAdmin)
            && TryPromptAdminRestartIfNeeded(true, Strings.StatusRepairDrift))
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
            .Where(m => m.Tier != ModuleTier.Maintenance && (m.State == ModuleState.Optimal || (m.Tier == ModuleTier.Recommended && m.AutoRecommended)))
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

        string profileActionName = $"{Strings.ProfileButton}: {profile.ProfileName}";
        bool profileNeedsAdmin = profile.ModuleIds.Any(id =>
            _session.TryGetModule(id, out var pm) && pm is not null && pm.RequiresAdmin);
        if (TryPromptAdminRestartIfNeeded(profileNeedsAdmin, profileActionName))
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

        if (succeeded && _session.PendingReboot)
            ShowPostActionBar(Math.Max(1, _session.PendingRebootModuleIds.Count), requiresReboot: true);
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

        if (succeeded && _session.PendingReboot)
            ShowPostActionBar(Math.Max(1, _session.PendingRebootModuleIds.Count), requiresReboot: true);
    }

    // ---- Detail Modal ----

    private void PopulateDetailModal(string moduleId)
    {
        if (!_session.TryGetModule(moduleId, out var m) || m is null)
            return;

        _openDetailModuleId = m.Id;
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
        TxtDetailGuidanceHeader.Foreground = (Brush)FindResource(isAmber ? "StatusWarnFg" : "AccentBrush");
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

        DetailModalOverlay.Visibility = Visibility.Visible;
    }

    // ---- Shell Actions & Reports ----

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
                TryLaunchUri("ms-settings:startupapps", Strings.LogOpenedStartupSettings);
                break;
            case AdvisorEngine.ActionGoOptimizations:
                SelectTab(1);
                OptimizationsViewControl.SelectTier(ModuleTier.Recommended);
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

    // ---- B4 Oyun Sekmesi İşlemleri ----

    private void ExecuteReadinessAction(string? actionKey)
    {
        if (string.IsNullOrWhiteSpace(actionKey)) return;

        if (string.Equals(actionKey, GameReadinessService.ActionFixSelectedGameGpu, StringComparison.OrdinalIgnoreCase))
        {
            var selected = _session.GetSelectedGame();
            if (selected is not null)
                SafeAsync.Run("MainWindow.ReadinessFixGameGpu", () => AssignHighPerfGpuAsync(selected.Id), OnAsyncError, Dispatcher);
            return;
        }

        ExecuteFindingAction(actionKey);
    }

    private async Task RunGameReadinessCheckAsync()
    {
        var hw = _session.Hardware;
        if (hw is null || _session.IsCheckingReadiness) return;

        _session.SetCheckingReadiness(true);
        try
        {
            var selected = _session.GetSelectedGame();
            var report = await Task.Run(() => GameReadinessService.RunLiveCheck(hw, selected, _session.Elevation));
            _session.SetReadinessReport(report);
            var nonOkTitles = report.Items
                .Where(i => i.Status != ReadinessStatus.Ok)
                .Select(i => i.Title)
                .ToList();
            AppendLog(Strings.LogReadinessDoneFormat(report.ElapsedMs, report.OkCount, report.Items.Count, report.DetectedOverlays.Count, nonOkTitles));
        }
        finally
        {
            _session.SetCheckingReadiness(false);
        }
    }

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

        var dlg = new OpenFolderDialog
        {
            Title = Strings.GameLibraryFolderPickerTitle
        };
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

    private async Task ConfirmGameExeAsync(string gameId)
    {
        if (!GameLibraryScanner.CanModifyUserGameConfig(_session.Elevation.IsCrossAccountElevation, out string? blockReason))
        {
            ShowToast(blockReason ?? Strings.CrossAccountGameConfigBlocked, isError: false, isWarning: true);
            return;
        }

        var game = _session.InstalledGames.FirstOrDefault(g => string.Equals(g.Id, gameId, StringComparison.OrdinalIgnoreCase));
        if (game is null || string.IsNullOrWhiteSpace(game.ExecutablePath))
            return;

        await Task.Run(() => GameLibraryScanner.ConfirmGameExecutable(
            game.Id,
            game.ExecutablePath,
            isCrossAccountElevation: _session.Elevation.IsCrossAccountElevation));
        AppendLog(Strings.LogGameExeConfirmedFormat(game.Title, game.ExecutableFileName));
        ShowToast(Strings.GameExeConfirmedFormat(game.Title, game.ExecutableFileName));
        await ScanInstalledGamesAsync(showToast: false, preferredSelectedId: game.Id);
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

    private async Task AssignHighPerfGpuAsync(string gameId)
    {
        var hw = _session.Hardware;
        var game = _session.InstalledGames.FirstOrDefault(g => string.Equals(g.Id, gameId, StringComparison.OrdinalIgnoreCase));
        if (hw is null || game is null || string.IsNullOrWhiteSpace(game.ExecutablePath))
            return;

        await RunExclusiveMutationAsync("__game_gpu__", isRevert: false, async () =>
        {
            var res = await Task.Run(() => GameLibraryScanner.ApplyHighPerformanceGpu(
                game.Title,
                game.ExecutablePath,
                _session.BackupManager,
                hw.IsHybridGpu,
                _session.Elevation.IsCrossAccountElevation));
            AppendLog(Strings.LogGameGpuApplyFormat(game.Title, res.Message));
            _session.RecordAppliedAction($"{Strings.GameGpuBackupTitle}: {game.Title}", res.Message, res.Success);
            HandleOperationFeedback(res);
            await ScanInstalledGamesAsync(showToast: false, preferredSelectedId: game.Id);
            if (_session.LastReadinessReport is not null)
                await RunGameReadinessCheckAsync();
        }, Strings.LogTriggerGameGpuVerify);
    }

    private async Task RevertGameGpuAsync(string gameId)
    {
        var game = _session.InstalledGames.FirstOrDefault(g => string.Equals(g.Id, gameId, StringComparison.OrdinalIgnoreCase));
        if (game is null || string.IsNullOrWhiteSpace(game.ExecutablePath))
            return;

        await RunExclusiveMutationAsync("__game_gpu__", isRevert: true, async () =>
        {
            var res = await Task.Run(() => GameLibraryScanner.RevertGameGpuPreference(
                game.Title,
                game.ExecutablePath,
                _session.Elevation.IsCrossAccountElevation));
            AppendLog(Strings.LogGameGpuRevertFormat(game.Title, res.Message));
            _session.RecordRevertedAction($"{Strings.GameGpuBackupTitle}: {game.Title}", res.Message, res.Success);
            HandleOperationFeedback(res);
            await ScanInstalledGamesAsync(showToast: false, preferredSelectedId: game.Id);
            if (_session.LastReadinessReport is not null)
                await RunGameReadinessCheckAsync();
        }, Strings.LogTriggerGameGpuRevertVerify);
    }

    // ---- B5 Bakım Sekmesi İşlemleri (Başlangıç Denetçisi, Sistem Sağlığı, Salt-Okunur MSI Mode) ----

    private async Task InitialMaintenanceScanAsync()
    {
        _hasScannedMaintenance = true;
        await ScanStartupAuditAsync(showToast: false);
        await ScanMsiDiagnosticsAsync(showToast: false);
    }

    private async Task ScanStartupAuditAsync(bool showToast)
    {
        if (_session.IsScanningStartup) return;
        _session.SetScanningStartup(true);
        try
        {
            var sw = Stopwatch.StartNew();
            var snapshot = await Task.Run(StartupAuditorService.ScanAll);
            sw.Stop();
            _session.UpdateStartupAudit(snapshot);
            int enabledCount = snapshot.StartupEntries.Count(e => e.IsEnabled);
            AppendLog(Strings.LogStartupScannedFormat(sw.ElapsedMilliseconds, snapshot.StartupEntries.Count, enabledCount, snapshot.ScheduledTasks.Count));
            if (snapshot.GetLocalizedScheduledTasksWarning() is { } taskWarn)
                AppendLog(Strings.LogWarnPrefixFormat(taskWarn));
            if (showToast)
                ShowToast(Strings.StartupSummaryCountFormat(
                    snapshot.StartupEntries.Count(e => e.IsEnabled),
                    snapshot.StartupEntries.Count));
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

    private async Task ScanMsiDiagnosticsAsync(bool showToast)
    {
        if (_session.IsScanningMsi) return;
        _session.SetScanningMsi(true);
        try
        {
            var sw = Stopwatch.StartNew();
            var devices = await Task.Run(MsiModeDiagnosticService.ReadPciMsiDiagnostics);
            sw.Stop();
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

    private async Task RunHealthQuickCheckAsync()
    {
        if (TryPromptAdminRestartIfNeeded(true, Strings.HealthQuickCheckButton))
            return;

        if (!await _opLock.WaitAsync(0))
        {
            ShowToast(Strings.BusyOperationToast, isError: false);
            return;
        }

        // UI thread üzerinde önceki çıktıyı anında temizle ve butonları hemen kilitle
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
                ShowToast(res.GetLocalizedSummary() + Strings.ElevationHintSuffix, isError: false, isWarning: true);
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
                ShowToast(res.GetLocalizedSummary() + Strings.ElevationHintSuffix, isError: false, isWarning: true);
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
                ShowToast(res.GetLocalizedSummary() + Strings.ElevationHintSuffix, isError: false, isWarning: true);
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

    // ---- B6 Oyun Laboratuvarı, Deterministik Kanıt & Kapanış Hatırlatması ----

    private void StartMousePollingTest()
    {
        if (_mouseRawInputActive) return;

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;

        if (!_mouseRawInputHooked)
        {
            _hwndSource = HwndSource.FromHwnd(hwnd);
            _hwndSource?.AddHook(WndProcRawInput);
            _mouseRawInputHooked = _hwndSource is not null;
        }

        if (!GameLabService.RegisterWindowMouseRawInput(hwnd, out int win32Error))
        {
            string errMsg = Strings.LabMouseRegisterFailedFormat(win32Error);
            AppendLog(errMsg);
            ShowToast(errMsg, isError: true);
            return;
        }

        _mouseTestTimestampsUs.Clear();
        _mouseRawInputActive = true;
        _mouseTestRemaining = GameLabService.MouseTestDurationSeconds;
        _session.SetMouseTesting(true, _mouseTestRemaining);

        _mouseTestTimer?.Stop();
        _mouseTestTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _mouseTestTimer.Tick += (_, _) =>
        {
            _mouseTestRemaining--;
            if (_mouseTestRemaining <= 0)
            {
                StopMousePollingTest(finalizeResult: true);
            }
            else
            {
                _session.SetMouseTesting(true, _mouseTestRemaining);
            }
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

    private IntPtr WndProcRawInput(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == GameLabService.WmInputMessage && _mouseRawInputActive && GameLabService.IsMouseRawInputHandle(lParam))
        {
            double us = Stopwatch.GetTimestamp() * 1_000_000.0 / Stopwatch.Frequency;
            _mouseTestTimestampsUs.Add(us);
        }
        return IntPtr.Zero;
    }

    private void MeasureTimerResolution()
    {
        var snap = GameLabService.QueryTimerResolution();
        _session.SetTimerResolution(snap, forceNotify: true);
        AppendLog(
            snap.IsSupported
                ? Strings.LogLabTimerResultFormat(snap.CurrentMs, snap.MaxMs, snap.MinMs)
                : Strings.LogLabTimerUnavailable,
            foldConsecutive: true);
    }

    private async Task MeasureGatewayPingAsync()
    {
        if (_session.IsPingingGateway) return;
        _session.SetPingingGateway(true);
        try
        {
            var res = await Task.Run(() => GameLabService.RunLocalGatewayPingAsync(GameLabService.GatewayPingSampleCount));
            _session.SetGatewayPingResult(res);
            AppendLog(res.Success
                ? Strings.LogLabGatewayResultFormat(res.GatewayIp, res.AverageMs, res.JitterMs, res.LossPercent)
                : Strings.LogLabGatewayErrorFormat(res.GetLocalizedErrorMessage()));
        }
        finally
        {
            _session.SetPingingGateway(false);
        }
    }

    private void PopulateProofModal(bool syncSessionTimer = true)
    {
        var hw = _session.Hardware;
        if (hw is not null)
        {
            var timer = GameLabService.QueryTimerResolution();
            if (syncSessionTimer)
                _session.SetTimerResolution(timer);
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

        StopMousePollingTest(finalizeResult: false);
        if (_mouseRawInputHooked && _hwndSource is not null)
        {
            _hwndSource.RemoveHook(WndProcRawInput);
            _mouseRawInputHooked = false;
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

    private void CopyReport()
    {
        if (_session.Hardware is null) return;
        try
        {
            string md = _session.Engine.BuildDiagnosticMarkdownReport(
                _session.Hardware,
                _session.Modules,
                _session.BuildReportSessionContext(60));
            Clipboard.SetText(md);
            AppendLog(Strings.OverviewReportCopiedLog);
            ShowToast(Strings.OverviewReportCopiedToast);
        }
        catch (Exception ex)
        {
            ShowToast(Strings.ClipboardErrorToastFormat(ex.Message), isError: true);
        }
    }

    private void ExportReport()
    {
        if (_session.Hardware is null) return;
        var dlg = new SaveFileDialog
        {
            Title = Strings.DialogReportSaveTitle,
            Filter = Strings.DialogReportFilter,
            FileName = OptimizationEngine.BuildDefaultReportFileName(_session.Hardware)
        };
        if (dlg.ShowDialog(this) != true)
            return;

        try
        {
            var ctx = _session.BuildReportSessionContext(60);
            bool isPlainText = string.Equals(Path.GetExtension(dlg.FileName), ".txt", StringComparison.OrdinalIgnoreCase);
            string reportContent = isPlainText
                ? _session.Engine.BuildDiagnosticPlainTextReport(_session.Hardware, _session.Modules, ctx)
                : _session.Engine.BuildDiagnosticMarkdownReport(_session.Hardware, _session.Modules, ctx);
            File.WriteAllText(dlg.FileName, reportContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            AppendLog(Strings.LogReportSavedFormat(Path.GetFileName(dlg.FileName)));
            ShowToast(Strings.ReportSavedToastFormat(Path.GetFileName(dlg.FileName)));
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
    private void BtnTabGame_Click(object sender, RoutedEventArgs e) => SelectTab(2);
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
        LogModalOverlay.Visibility = LogModalOverlay.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        if (LogModalOverlay.Visibility == Visibility.Visible)
            TxtLogConsole.ScrollToEnd();
    }

    private void BtnCloseLogModal_Click(object sender, RoutedEventArgs e) => LogModalOverlay.Visibility = Visibility.Collapsed;
    private void LogModalBackdrop_MouseDown(object sender, MouseButtonEventArgs e) => LogModalOverlay.Visibility = Visibility.Collapsed;

    private void BtnShowProofLink_Click(object sender, RoutedEventArgs e)
    {
        PopulateProofModal();
        ProofModalOverlay.Visibility = Visibility.Visible;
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
        TxtStatusLogLabel.Text = Strings.StatusLogFormat(0);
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
        if (LogoIntroOverlay.Visibility == Visibility.Visible)
        {
            e.Handled = true;
            return;
        }

        if (WelcomeModalOverlay.Visibility == Visibility.Visible)
            return;

        if (e.Key == Key.Escape)
        {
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
            CopyReport();
        }
    }
}
