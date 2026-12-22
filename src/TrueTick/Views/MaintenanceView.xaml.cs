using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TrueTick.Services;
using TrueTick.Services.Modules;

namespace TrueTick.Views;

public partial class MaintenanceView : UserControl
{
    private AppSession? _session;
    private bool _needsRefresh = true;
    private bool _hasRenderedOnce;
    private int _renderPending;
    private int _activeSubTab = -1; // 0 = Startup, 1 = Cleanup & Repair, 2 = System Health
    private readonly HashSet<TempCleanupCategoryId> _selectedTempCategories = new();
    private bool _tempSelectionsInitialized;
    private bool _wasHealthBusy;
    private readonly ScanButtonFeedbackController _refreshStartupController;
    private readonly ScanButtonFeedbackController _scanTempController;

    public event Action<string>? ApplyModuleRequested;
    public event Action<string>? RevertModuleRequested;
    public event Action<string>? ModuleInfoRequested;

    public event Action? RefreshStartupRequested;
    public event Action<StartupEntry, bool>? ToggleStartupEntryRequested;
    public event Action? CleanupSegmentSelected;
    public event Action? ScanTempCategoriesRequested;
    public event Action<IReadOnlySet<TempCleanupCategoryId>>? CleanSelectedTempRequested;
    public event Action? RunHealthQuickCheckRequested;
    public event Action? RunHealthDeepVerifyRequested;
    public event Action? CancelHealthVerifyRequested;
    public event Action? RunHealthRepairRequested;

    public MaintenanceView()
    {
        InitializeComponent();
        _refreshStartupController = new ScanButtonFeedbackController(
            BtnRefreshStartup,
            TxtRefreshStartupIcon,
            ViewboxRefreshStartupCheck,
            PathRefreshStartupCheck,
            TxtRefreshStartupLabel,
            () => Strings.StartupRefreshButton,
            () => Strings.StartupScanningButton,
            () => Strings.OverviewScanUpToDateButton,
            () => Strings.OverviewRescanHoverButton);
        _scanTempController = new ScanButtonFeedbackController(
            BtnScanTempCategories,
            TxtScanTempIcon,
            ViewboxScanTempCheck,
            PathScanTempCheck,
            TxtScanTempLabel,
            () => Strings.TempCleanupScanButton,
            () => Strings.TempCleanupScanningButton,
            () => Strings.ScanDonePlainLabel,
            () => Strings.OverviewRescanHoverButton);
        IsVisibleChanged += OnIsVisibleChanged;
        Loaded += (_, _) => PositionSegmentPill(animate: false);
        SelectSubTab(0, animate: false);
    }

    public void BindSession(AppSession session)
    {
        if (_session is not null)
            _session.Changed -= OnSessionChanged;

        _session = session;
        _session.Changed += OnSessionChanged;
        _needsRefresh = true;
        if (IsVisible)
            RenderFromSession();
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsVisible)
            return;

        if (_needsRefresh && _session is not null)
        {
            if (!_hasRenderedOnce)
            {
                RenderFromSession();
            }
            else
            {
                _ = Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () =>
                {
                    if (IsVisible && _needsRefresh && _session is not null)
                        RenderFromSession();
                });
            }
        }
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => PositionSegmentPill(animate: false));
    }

    public void SelectSubTab(int index, bool animate = true)
    {
        int clamped = Math.Clamp(index, 0, 2);
        bool changed = _activeSubTab != clamped;
        _activeSubTab = clamped;
        PanelStartup.Visibility = _activeSubTab == 0 ? Visibility.Visible : Visibility.Collapsed;
        PanelCleanupRepair.Visibility = _activeSubTab == 1 ? Visibility.Visible : Visibility.Collapsed;
        PanelHealth.Visibility = _activeSubTab == 2 ? Visibility.Visible : Visibility.Collapsed;

        ApplySegmentStyle(BtnSubTabStartup, _activeSubTab == 0);
        ApplySegmentStyle(BtnSubTabCleanup, _activeSubTab == 1);
        ApplySegmentStyle(BtnSubTabHealth, _activeSubTab == 2);

        if (_activeSubTab == 1)
            CleanupSegmentSelected?.Invoke();

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => PositionSegmentPill(animate: animate && changed));
        if (animate && changed)
        {
            UIElement activePanel = _activeSubTab switch
            {
                0 => PanelStartup,
                1 => PanelCleanupRepair,
                _ => PanelHealth
            };
            UiMotionHelper.AnimatePanelSlide(activePanel);
        }
    }

    private void PositionSegmentPill(bool animate)
    {
        if (!MaintSegmentGrid.IsLoaded || _activeSubTab < 0)
            return;

        Button activeBtn = _activeSubTab switch
        {
            0 => BtnSubTabStartup,
            1 => BtnSubTabCleanup,
            _ => BtnSubTabHealth
        };
        if (activeBtn.ActualWidth <= 0)
            return;

        try
        {
            double x = activeBtn.TransformToAncestor(MaintSegmentGrid).Transform(new Point(0, 0)).X;
            UiMotionHelper.AnimateSlidingPill(MaintSegmentPill, x, activeBtn.ActualWidth, animate);
        }
        catch { }
    }

    private void MaintSegmentGrid_SizeChanged(object sender, SizeChangedEventArgs e) =>
        PositionSegmentPill(animate: false);

    private void ApplySegmentStyle(Button btn, bool active)
    {
        btn.Foreground = (Brush)FindResource(active ? "TextPrimary" : "TextSecondary");
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
            return;
        if (Interlocked.Exchange(ref _renderPending, 1) != 0)
            return;

        _ = Dispatcher.InvokeAsync(() =>
        {
            Interlocked.Exchange(ref _renderPending, 0);
            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
                return;
            if (!IsVisible)
            {
                _needsRefresh = true;
                return;
            }
            RenderFromSession();
        });
    }

    private void RenderFromSession()
    {
        if (_session is null)
            return;
        if (!IsVisible)
        {
            _needsRefresh = true;
            return;
        }
        _needsRefresh = false;
        _hasRenderedOnce = true;

        RenderStartupSection();
        RenderCleanupAndRepairSection();
        RenderHealthSection();
    }

    private void RenderCleanupAndRepairSection()
    {
        if (_session is null) return;

        bool busy = _session.IsOperationBusy;
        _scanTempController.Sync(_session.IsScanningTempCleanup, busy);

        var scannedCats = _session.TempCleanupCategories;
        bool hasScannedData = scannedCats.Count > 0;
        var displayCats = hasScannedData
            ? scannedCats
            : SafeTempCleanupModule.BuildUnscannedCategories(
                OptimizationEngine.IsAdministrator(),
                _session.Elevation.IsCrossAccountElevation);

        if (hasScannedData)
        {
            if (!_tempSelectionsInitialized)
            {
                _selectedTempCategories.Clear();
                foreach (var c in displayCats)
                {
                    if (c.DefaultChecked && !c.IsLockedByPrivilege)
                        _selectedTempCategories.Add(c.Id);
                }
                _tempSelectionsInitialized = true;
            }
            else
            {
                foreach (var c in displayCats.Where(c => c.IsLockedByPrivilege))
                    _selectedTempCategories.Remove(c.Id);
            }
        }

        var rows = displayCats.Select(c =>
        {
            string sizeMeta;
            if (c.IsLockedByPrivilege)
                sizeMeta = "—";
            else if (!hasScannedData || !c.IsScanned)
                sizeMeta = _session.IsScanningTempCleanup ? Strings.TempCleanupScanningButton : Strings.TempCleanupNotScannedLabel;
            else
                sizeMeta = Strings.TempCleanupSizeMetaFormat(c.FileCount, c.TotalMb, c.IsTruncated);

            bool isChecked = hasScannedData && c.IsScanned && !c.IsLockedByPrivilege && _selectedTempCategories.Contains(c.Id);
            bool isEnabled = hasScannedData && c.IsScanned && !c.IsLockedByPrivilege && !busy && !_session.IsScanningTempCleanup;

            return new TempCleanupCategoryRowView(
                Id: c.Id,
                Title: c.Title,
                Description: c.Description,
                SizeMeta: sizeMeta,
                IsChecked: isChecked,
                IsEnabled: isEnabled,
                LockReason: c.LockReason,
                LockBadgeVisibility: c.IsLockedByPrivilege && !string.IsNullOrWhiteSpace(c.LockReason)
                    ? Visibility.Visible
                    : Visibility.Collapsed,
                WarningNote: c.WarningNote ?? string.Empty,
                WarningVisibility: string.IsNullOrWhiteSpace(c.WarningNote) ? Visibility.Collapsed : Visibility.Visible);
        }).ToList();

        TxtTempCleanupHint.Visibility = hasScannedData ? Visibility.Collapsed : Visibility.Visible;
        LstTempCategories.Visibility = Visibility.Visible;
        LstTempCategories.ItemsSource = rows;
        BtnCleanSelectedTemp.IsEnabled = hasScannedData && !busy && !_session.IsScanningTempCleanup && _selectedTempCategories.Count > 0;

        // Bozuk Ayar Onarımı (safe_temp_cleanup zaten üstteki 5 kategorili panelde)
        var maintCards = ViewPresentationHelper.BuildModuleCardViews(
            _session,
            ModuleTier.Maintenance,
            key => (Brush)FindResource(key))
            .Where(c => !string.Equals(c.Id, SafeTempCleanupModule.ModuleId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        LstRepairModules.ItemsSource = maintCards;
    }

    private void RenderStartupSection()
    {
        if (_session is null) return;

        bool busy = _session.IsOperationBusy;
        _refreshStartupController.Sync(_session.IsScanningStartup, busy);

        var audit = _session.StartupAudit;
        if (audit is null)
        {
            TxtStartupCount.Text = string.Empty;
            TxtStartupEmpty.Visibility = Visibility.Visible;
            LstStartupEntries.Visibility = Visibility.Collapsed;
            TxtTasksCount.Text = string.Empty;
            TxtTasksEmpty.Visibility = Visibility.Visible;
            LstScheduledTasks.Visibility = Visibility.Collapsed;
            return;
        }

        int enabledCount = audit.StartupEntries.Count(e => e.IsEnabled);
        TxtStartupCount.Text = Strings.StartupSummaryCountFormat(enabledCount, audit.StartupEntries.Count);

        var okFg = (Brush)FindResource("StatusOkFg");
        var mutedFg = (Brush)FindResource("TextMuted");
        var warnStripe = (Brush)FindResource("ManualStripeBrush");
        var emeraldBrush = (Brush)FindResource("EmeraldAccent");
        bool isCrossAccount = _session.Elevation.IsCrossAccountElevation;

        if (audit.StartupEntries.Count == 0)
        {
            TxtStartupEmpty.Visibility = Visibility.Visible;
            LstStartupEntries.Visibility = Visibility.Collapsed;
            LstStartupEntries.ItemsSource = null;
        }
        else
        {
            var rows = audit.StartupEntries.Select(entry =>
            {
                bool targetEnable = !entry.IsEnabled;
                bool lockedByCritical = entry.IsCritical && !targetEnable;
                bool lockedByCrossAccount = entry.IsHkcu && isCrossAccount;
                bool canToggle = !busy && !_session.IsScanningStartup && !lockedByCritical && !lockedByCrossAccount;

                string localizedCritReason = StartupAuditorService.LocalizeCriticalReason(entry.CriticalReason);
                string tip = lockedByCritical
                    ? Strings.StartupCriticalProtectedMessage(entry.Name, localizedCritReason)
                    : (lockedByCrossAccount
                        ? Strings.CrossAccountHkcuLockReason
                        : (targetEnable ? Strings.StartupEnableButton : Strings.StartupDisableButton));

                Brush stripe = entry.IsCritical
                    ? warnStripe
                    : (entry.IsEnabled ? emeraldBrush : Brushes.Transparent);

                return new StartupEntryRowView(
                    Id: entry.Id,
                    Name: entry.Name,
                    SourceLabel: entry.SourceLabel,
                    CommandDisplay: string.IsNullOrWhiteSpace(entry.Command) ? "—" : entry.Command,
                    StateLabel: entry.IsEnabled ? Strings.StartupStateEnabled : Strings.StartupStateDisabled,
                    StateForeground: entry.IsEnabled ? okFg : mutedFg,
                    LeftStripeBrush: stripe,
                    CriticalBadgeVisibility: entry.IsCritical ? Visibility.Visible : Visibility.Collapsed,
                    CriticalReasonToolTip: localizedCritReason,
                    ActionButtonText: targetEnable ? Strings.StartupEnableButton : Strings.StartupDisableButton,
                    CanToggle: canToggle,
                    ActionToolTip: tip,
                    TargetEnable: targetEnable);
            }).ToList();

            TxtStartupEmpty.Visibility = Visibility.Collapsed;
            LstStartupEntries.Visibility = Visibility.Visible;
            LstStartupEntries.ItemsSource = rows;
        }

        TxtTasksCount.Text = $"({audit.ScheduledTasks.Count})";
        if (audit.ScheduledTasks.Count == 0)
        {
            string? warnText = audit.GetLocalizedScheduledTasksWarning();
            TxtTasksEmpty.Text = !string.IsNullOrWhiteSpace(warnText) ? warnText : Strings.StartupTasksEmpty;
            TxtTasksEmpty.Foreground = (Brush)FindResource(audit.HasScheduledTasksWarning ? "StatusWarnFg" : "TextMuted");
            TxtTasksEmpty.Visibility = Visibility.Visible;
            LstScheduledTasks.Visibility = Visibility.Collapsed;
            LstScheduledTasks.ItemsSource = null;
        }
        else
        {
            TxtTasksEmpty.Text = Strings.StartupTasksEmpty;
            TxtTasksEmpty.Foreground = mutedFg;
            TxtTasksEmpty.Visibility = Visibility.Collapsed;
            LstScheduledTasks.Visibility = Visibility.Visible;
            LstScheduledTasks.ItemsSource = audit.ScheduledTasks
                .Select(t => t with { Status = StartupAuditorService.LocalizeScheduledTaskStatus(t.Status) })
                .ToList();
        }
    }

    private void RenderHealthSection()
    {
        if (_session is null) return;

        bool anyBusy = _session.IsOperationBusy;

        BtnHealthQuickCheck.IsEnabled = !anyBusy;
        BtnHealthDeepVerify.IsEnabled = !anyBusy;
        BtnHealthRepair.IsEnabled = !anyBusy && _session.CanOfferHealthRepair;
        TxtHealthRepairLockedHint.Visibility = _session.CanOfferHealthRepair ? Visibility.Collapsed : Visibility.Visible;

        var progress = _session.HealthProgress;
        var last = _session.LastHealthResult;

        int activeStep = progress?.Mode == SystemHealthOperationMode.Repair ? progress.ActiveStep : -1;
        bool repairCompleted = progress is null && last?.Mode == SystemHealthOperationMode.Repair && last.Verdict == SystemHealthVerdict.Repaired;
        var okFg = (Brush)FindResource("StatusOkFg");
        var warnFg = (Brush)FindResource("StatusWarnFg");
        var borderSubtle = (Brush)FindResource("BorderSubtle");
        var primaryFg = (Brush)FindResource("TextPrimary");
        var mutedFg = (Brush)FindResource("TextMuted");
        var subtleBg = (Brush)FindResource("BgSurfaceSubtle");
        var infoBoxEmerald = (Brush)FindResource("InfoBoxEmeraldBrush");
        var infoBoxAmber = (Brush)FindResource("InfoBoxAmberBrush");

        var stepperItems = SystemHealthService.BuildRepairStepperItems(activeStep, completed: repairCompleted);
        LstHealthStepper.ItemsSource = stepperItems.Select(s => new HealthStepperRowView(
            StepIndex: s.StepIndex,
            Title: s.Title,
            EstimateLabel: s.EstimateLabel,
            StateGlyph: s.IsCompleted ? "\uE73E" : (s.IsActive ? "\uE768" : "\uEA3A"),
            IndicatorBrush: s.IsCompleted ? okFg : (s.IsActive ? warnFg : borderSubtle),
            TitleForeground: (s.IsCompleted || s.IsActive) ? primaryFg : mutedFg,
            CardBackgroundBrush: s.IsCompleted ? infoBoxEmerald : (s.IsActive ? infoBoxAmber : subtleBg))).ToList();

        bool healthJustFinished = _wasHealthBusy && progress is null && last is not null;
        _wasHealthBusy = progress is not null;

        if (progress is not null)
        {
            ViewboxHealthDoneCheck.Visibility = Visibility.Collapsed;
            PanelCbsSummary.Visibility = Visibility.Collapsed;
            TxtHealthStatusLine.Text = progress.GetLocalizedStepLabel();
            TxtHealthStatusLine.Foreground = (Brush)FindResource(
                progress.Mode == SystemHealthOperationMode.Repair ? "StatusWarnFg" : "EmeraldAccent");
            PbHealthProgress.Value = progress.Percent;

            // İptal düğmesi YALNIZCA sfc /verifyonly aşamasında görünür ve etkindir.
            bool allowCancel = progress.CanCancel && SystemHealthService.IsCancelAllowedForMode(progress.Mode);
            BtnHealthCancelVerify.Visibility = allowCancel ? Visibility.Visible : Visibility.Collapsed;
            BtnHealthCancelVerify.IsEnabled = allowCancel;

            if (progress.Mode == SystemHealthOperationMode.Repair)
            {
                if (!string.IsNullOrWhiteSpace(progress.RestorePointNote))
                {
                    TxtHealthRestorePointNote.Text = $"{Strings.HealthCancelLockedNotice} • {progress.RestorePointNote}";
                    TxtHealthRestorePointNote.Foreground = (Brush)FindResource(progress.RestorePointFailed ? "StatusWarnFg" : "TextSecondary");
                }
                else
                {
                    TxtHealthRestorePointNote.Text = Strings.HealthCancelLockedNotice;
                    TxtHealthRestorePointNote.Foreground = (Brush)FindResource("TextSecondary");
                }
                TxtHealthRestorePointNote.Visibility = Visibility.Visible;
            }
            else
            {
                TxtHealthRestorePointNote.Visibility = Visibility.Collapsed;
            }

            string liveLog = SystemHealthService.FormatLogEntries(progress.LogEntries);
            if (!string.Equals(TxtHealthOutput.Text, liveLog, StringComparison.Ordinal))
            {
                TxtHealthOutput.Text = liveLog;
                TxtHealthOutput.ScrollToEnd();
            }
            return;
        }

        BtnHealthCancelVerify.Visibility = Visibility.Collapsed;
        BtnHealthCancelVerify.IsEnabled = false;

        if (last is null)
        {
            ViewboxHealthDoneCheck.Visibility = Visibility.Collapsed;
            TxtHealthStatusLine.Text = Strings.HealthIdleStatus;
            TxtHealthStatusLine.Foreground = (Brush)FindResource("TextSecondary");
            PbHealthProgress.Value = 0;
            TxtHealthRestorePointNote.Visibility = Visibility.Collapsed;
            PanelCbsSummary.Visibility = Visibility.Collapsed;
            TxtHealthOutput.Text = string.Empty;
            return;
        }

        bool isHealthyDone = last.Verdict is SystemHealthVerdict.Healthy or SystemHealthVerdict.Repaired;
        ViewboxHealthDoneCheck.Visibility = isHealthyDone ? Visibility.Visible : Visibility.Collapsed;
        if (isHealthyDone && healthJustFinished)
            UiMotionHelper.AnimateDrawCheckmark(PathHealthDoneCheck);

        TxtHealthStatusLine.Text = last.GetLocalizedSummary();
        string fgKey = last.Verdict switch
        {
            SystemHealthVerdict.Healthy or SystemHealthVerdict.Repaired => "StatusOkFg",
            SystemHealthVerdict.CorruptionDetected or SystemHealthVerdict.Cancelled => "StatusWarnFg",
            SystemHealthVerdict.Failed => "StatusErrFg",
            _ => "TextPrimary"
        };
        TxtHealthStatusLine.Foreground = (Brush)FindResource(fgKey);
        PbHealthProgress.Value = last.Verdict == SystemHealthVerdict.Cancelled ? 0 : 100;

        if (!string.IsNullOrWhiteSpace(last.RestorePointNote))
        {
            TxtHealthRestorePointNote.Text = last.RestorePointNote;
            TxtHealthRestorePointNote.Foreground = (Brush)FindResource(last.RestorePointFailed ? "StatusWarnFg" : "TextSecondary");
            TxtHealthRestorePointNote.Visibility = Visibility.Visible;
        }
        else
        {
            TxtHealthRestorePointNote.Visibility = Visibility.Collapsed;
        }

        if (last.CbsSummary is { HasFindings: true } cbs)
        {
            TxtCbsCounts.Text = Strings.HealthCbsSummaryCountsFormat(cbs.RepairedCount, cbs.CannotRepairCount);
            var files = cbs.CannotRepairFiles.Concat(cbs.RepairedFiles).Distinct(StringComparer.OrdinalIgnoreCase).Take(10).ToList();
            TxtCbsFiles.Text = files.Count > 0 ? string.Join(", ", files) : string.Empty;
            PanelCbsSummary.Background = cbs.CannotRepairCount > 0 ? infoBoxAmber : infoBoxEmerald;
            PanelCbsSummary.Visibility = Visibility.Visible;
        }
        else
        {
            PanelCbsSummary.Visibility = Visibility.Collapsed;
        }

        string finalLog = last.GetLocalizedLogOutput();
        if (!string.Equals(TxtHealthOutput.Text, finalLog, StringComparison.Ordinal))
            TxtHealthOutput.Text = finalLog;
        TxtHealthOutput.ScrollToEnd();
    }

    private void BtnSubTabStartup_Click(object sender, RoutedEventArgs e) => SelectSubTab(0);
    private void BtnSubTabCleanup_Click(object sender, RoutedEventArgs e) => SelectSubTab(1);
    private void BtnSubTabHealth_Click(object sender, RoutedEventArgs e) => SelectSubTab(2);

    private void BtnRefreshStartup_Click(object sender, RoutedEventArgs e)
    {
        _refreshStartupController.NotifyManualStart();
        RefreshStartupRequested?.Invoke();
    }

    private void BtnScanTempCategories_Click(object sender, RoutedEventArgs e)
    {
        _scanTempController.NotifyManualStart();
        ScanTempCategoriesRequested?.Invoke();
    }

    private void ChkTempCategory_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox cb && cb.Tag is TempCleanupCategoryId catId)
        {
            if (cb.IsChecked == true)
                _selectedTempCategories.Add(catId);
            else
                _selectedTempCategories.Remove(catId);

            BtnCleanSelectedTemp.IsEnabled = _session is not null
                && !_session.IsOperationBusy
                && !_session.IsScanningTempCleanup
                && _selectedTempCategories.Count > 0;
        }
    }

    private void BtnCleanSelectedTemp_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedTempCategories.Count == 0)
            return;
        _scanTempController.Invalidate();
        CleanSelectedTempRequested?.Invoke(new HashSet<TempCleanupCategoryId>(_selectedTempCategories));
    }

    private void BtnHealthQuickCheck_Click(object sender, RoutedEventArgs e) => RunHealthQuickCheckRequested?.Invoke();
    private void BtnHealthDeepVerify_Click(object sender, RoutedEventArgs e) => RunHealthDeepVerifyRequested?.Invoke();
    private void BtnHealthCancelVerify_Click(object sender, RoutedEventArgs e) => CancelHealthVerifyRequested?.Invoke();
    private void BtnHealthRepair_Click(object sender, RoutedEventArgs e) => RunHealthRepairRequested?.Invoke();

    private void BtnToggleStartup_Click(object sender, RoutedEventArgs e)
    {
        if (_session?.StartupAudit is null) return;
        if (sender is Button btn && btn.Tag is StartupEntryRowView row)
        {
            var entry = _session.StartupAudit.StartupEntries.FirstOrDefault(x =>
                string.Equals(x.Id, row.Id, StringComparison.OrdinalIgnoreCase));
            if (entry is not null)
            {
                _refreshStartupController.Invalidate();
                ToggleStartupEntryRequested?.Invoke(entry, row.TargetEnable);
            }
        }
    }

    private void BtnApplyModule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string moduleId)
            ApplyModuleRequested?.Invoke(moduleId);
    }

    private void BtnRevertModule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string moduleId)
            RevertModuleRequested?.Invoke(moduleId);
    }

    private void BtnModuleInfo_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string moduleId)
            ModuleInfoRequested?.Invoke(moduleId);
    }
}
