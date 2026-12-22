using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrueTick.Services;
using TrueTick.Services.Modules;

namespace TrueTick.Views;

public partial class MaintenanceView : UserControl
{
    private AppSession? _session;
    private int _renderPending;
    private int _activeSubTab; // 0 = Startup, 1 = Cleanup & Repair, 2 = System Health
    private readonly HashSet<TempCleanupCategoryId> _selectedTempCategories = new();
    private bool _tempSelectionsInitialized;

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
        SelectSubTab(0);
    }

    public void BindSession(AppSession session)
    {
        if (_session is not null)
            _session.Changed -= OnSessionChanged;

        _session = session;
        _session.Changed += OnSessionChanged;
        RenderFromSession();
    }

    public void SelectSubTab(int index)
    {
        _activeSubTab = Math.Clamp(index, 0, 2);
        PanelStartup.Visibility = _activeSubTab == 0 ? Visibility.Visible : Visibility.Collapsed;
        PanelCleanupRepair.Visibility = _activeSubTab == 1 ? Visibility.Visible : Visibility.Collapsed;
        PanelHealth.Visibility = _activeSubTab == 2 ? Visibility.Visible : Visibility.Collapsed;

        ApplySegmentStyle(BtnSubTabStartup, _activeSubTab == 0);
        ApplySegmentStyle(BtnSubTabCleanup, _activeSubTab == 1);
        ApplySegmentStyle(BtnSubTabHealth, _activeSubTab == 2);

        if (_activeSubTab == 1)
            CleanupSegmentSelected?.Invoke();
    }

    private void ApplySegmentStyle(Button btn, bool active)
    {
        btn.Background = (Brush)FindResource(active ? "BgSegmentActive" : "BgRail");
        btn.BorderBrush = active ? (Brush)FindResource("BorderStrong") : Brushes.Transparent;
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
            RenderFromSession();
        });
    }

    private void RenderFromSession()
    {
        if (_session is null)
            return;

        RenderStartupSection();
        RenderCleanupAndRepairSection();
        RenderHealthSection();
    }

    private void RenderCleanupAndRepairSection()
    {
        if (_session is null) return;

        bool busy = _session.IsOperationBusy;
        BtnScanTempCategories.IsEnabled = !_session.IsScanningTempCleanup && !busy;
        BtnScanTempCategories.Content = _session.IsScanningTempCleanup
            ? Strings.TempCleanupScanningButton
            : Strings.TempCleanupScanButton;

        var cats = _session.TempCleanupCategories;
        if (cats.Count == 0)
        {
            TxtTempCleanupHint.Visibility = Visibility.Visible;
            LstTempCategories.Visibility = Visibility.Collapsed;
            LstTempCategories.ItemsSource = null;
            BtnCleanSelectedTemp.IsEnabled = false;
        }
        else
        {
            if (!_tempSelectionsInitialized)
            {
                _selectedTempCategories.Clear();
                foreach (var c in cats)
                {
                    if (c.DefaultChecked && !c.IsLockedByPrivilege)
                        _selectedTempCategories.Add(c.Id);
                }
                _tempSelectionsInitialized = true;
            }
            else
            {
                foreach (var c in cats.Where(c => c.IsLockedByPrivilege))
                    _selectedTempCategories.Remove(c.Id);
            }

            var rows = cats.Select(c => new TempCleanupCategoryRowView(
                Id: c.Id,
                Title: c.Title,
                Description: c.Description,
                SizeMeta: c.IsLockedByPrivilege
                    ? "—"
                    : Strings.TempCleanupSizeMetaFormat(c.FileCount, c.TotalMb, c.IsTruncated),
                IsChecked: !c.IsLockedByPrivilege && _selectedTempCategories.Contains(c.Id),
                IsEnabled: !c.IsLockedByPrivilege && !busy && !_session.IsScanningTempCleanup,
                LockReason: c.LockReason,
                LockBadgeVisibility: c.IsLockedByPrivilege && !string.IsNullOrWhiteSpace(c.LockReason)
                    ? Visibility.Visible
                    : Visibility.Collapsed,
                WarningNote: c.WarningNote ?? string.Empty,
                WarningVisibility: string.IsNullOrWhiteSpace(c.WarningNote) ? Visibility.Collapsed : Visibility.Visible)).ToList();

            TxtTempCleanupHint.Visibility = Visibility.Collapsed;
            LstTempCategories.Visibility = Visibility.Visible;
            LstTempCategories.ItemsSource = rows;
            BtnCleanSelectedTemp.IsEnabled = !busy && !_session.IsScanningTempCleanup && _selectedTempCategories.Count > 0;
        }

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
        BtnRefreshStartup.IsEnabled = !_session.IsScanningStartup && !busy;
        TxtRefreshStartupLabel.Text = _session.IsScanningStartup
            ? Strings.StartupScanningButton
            : Strings.StartupRefreshButton;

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

        var stepperItems = SystemHealthService.BuildRepairStepperItems(activeStep, completed: repairCompleted);
        LstHealthStepper.ItemsSource = stepperItems.Select(s => new HealthStepperRowView(
            StepIndex: s.StepIndex,
            Title: s.Title,
            EstimateLabel: s.EstimateLabel,
            StateGlyph: s.IsCompleted ? "\uE73E" : (s.IsActive ? "\uE768" : "\uEA3A"),
            IndicatorBrush: s.IsCompleted ? okFg : (s.IsActive ? warnFg : borderSubtle),
            TitleForeground: (s.IsCompleted || s.IsActive) ? primaryFg : mutedFg)).ToList();

        if (progress is not null)
        {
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
            TxtHealthStatusLine.Text = Strings.HealthIdleStatus;
            TxtHealthStatusLine.Foreground = (Brush)FindResource("TextSecondary");
            PbHealthProgress.Value = 0;
            TxtHealthRestorePointNote.Visibility = Visibility.Collapsed;
            PanelCbsSummary.Visibility = Visibility.Collapsed;
            TxtHealthOutput.Text = string.Empty;
            return;
        }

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

    private void BtnRefreshStartup_Click(object sender, RoutedEventArgs e) => RefreshStartupRequested?.Invoke();
    private void BtnScanTempCategories_Click(object sender, RoutedEventArgs e) => ScanTempCategoriesRequested?.Invoke();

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
                ToggleStartupEntryRequested?.Invoke(entry, row.TargetEnable);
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
