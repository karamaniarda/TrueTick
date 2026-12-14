using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrueTick.Services;

namespace TrueTick.Views;

public partial class MaintenanceView : UserControl
{
    private AppSession? _session;
    private int _renderPending;

    public event Action<string>? ApplyModuleRequested;
    public event Action<string>? RevertModuleRequested;
    public event Action<string>? ModuleInfoRequested;

    public event Action? RefreshStartupRequested;
    public event Action<StartupEntry, bool>? ToggleStartupEntryRequested;
    public event Action? RunHealthQuickCheckRequested;
    public event Action? RunHealthDeepVerifyRequested;
    public event Action? CancelHealthVerifyRequested;
    public event Action? RunHealthRepairRequested;
    public event Action? RefreshMsiRequested;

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
        PanelStartup.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        PanelHealth.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        PanelMsi.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
        PanelTools.Visibility = index == 3 ? Visibility.Visible : Visibility.Collapsed;

        ApplySubTabPillStyle(BtnSubTabStartup, index == 0);
        ApplySubTabPillStyle(BtnSubTabHealth, index == 1);
        ApplySubTabPillStyle(BtnSubTabMsi, index == 2);
        ApplySubTabPillStyle(BtnSubTabTools, index == 3);
    }

    private void ApplySubTabPillStyle(Button btn, bool active)
    {
        btn.Background = (Brush)FindResource(active ? "AccentSubtleBg" : "BgSurface");
        btn.BorderBrush = (Brush)FindResource(active ? "AccentSubtleBorder" : "BorderSubtle");
        btn.Foreground = (Brush)FindResource(active ? "AccentBrush" : "TextSecondary");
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

        RenderMaintenanceModules();
        RenderStartupSection();
        RenderHealthSection();
        RenderMsiSection();
    }

    private void RenderMaintenanceModules()
    {
        if (_session is null) return;

        var cards = ViewPresentationHelper.BuildModuleCardViews(
            _session,
            ModuleTier.Maintenance,
            key => (Brush)FindResource(key));

        TxtMaintSection.Text = Strings.TierPillFormat(Strings.MaintenanceSectionTitle, cards.Count);
        TxtMaintEmpty.Visibility = cards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        LstMaintenanceModules.ItemsSource = cards;
    }

    private void RenderStartupSection()
    {
        if (_session is null) return;

        bool busy = _session.BusyModuleId is not null;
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
        var accentBrush = (Brush)FindResource("AccentBrush");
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
                    : (entry.IsEnabled ? accentBrush : Brushes.Transparent);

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

        bool healthBusy = _session.IsHealthBusy;
        bool anyBusy = healthBusy || _session.BusyModuleId is not null;

        BtnHealthQuickCheck.IsEnabled = !anyBusy;
        BtnHealthDeepVerify.IsEnabled = !anyBusy;
        BtnHealthRepair.IsEnabled = !anyBusy && _session.CanOfferHealthRepair;
        TxtHealthRepairLockedHint.Visibility = _session.CanOfferHealthRepair ? Visibility.Collapsed : Visibility.Visible;

        var progress = _session.HealthProgress;
        var last = _session.LastHealthResult;

        if (progress is not null)
        {
            TxtHealthStatusLine.Text = progress.GetLocalizedStepLabel();
            TxtHealthStatusLine.Foreground = (Brush)FindResource(
                progress.Mode == SystemHealthOperationMode.Repair ? "StatusWarnFg" : "AccentBrush");
            PbHealthProgress.Value = progress.Percent;

            // KESİN KORUMA: İptal düğmesi YALNIZCA sfc /verifyonly aşamasında görünür ve etkindir.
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

        string finalLog = last.GetLocalizedLogOutput();
        if (!string.Equals(TxtHealthOutput.Text, finalLog, StringComparison.Ordinal))
            TxtHealthOutput.Text = finalLog;
        TxtHealthOutput.ScrollToEnd();
    }

    private void RenderMsiSection()
    {
        if (_session is null) return;

        BtnRefreshMsi.IsEnabled = !_session.IsScanningMsi && _session.BusyModuleId is null;
        var devices = _session.MsiDiagnostics;

        if (devices.Count == 0)
        {
            TxtMsiSummary.Text = string.Empty;
            TxtMsiEmpty.Visibility = Visibility.Visible;
            LstMsiDevices.Visibility = Visibility.Collapsed;
            LstMsiDevices.ItemsSource = null;
            return;
        }

        int msiCount = devices.Count(d => d.MsiState == MsiInterruptState.MsiEnabled);
        TxtMsiSummary.Text = Strings.MsiSummaryCountFormat(msiCount, devices.Count);

        var okFg = (Brush)FindResource("StatusOkFg");
        var okBg = (Brush)FindResource("StatusOkBg");
        var warnFg = (Brush)FindResource("StatusWarnFg");
        var warnBg = (Brush)FindResource("StatusWarnBg");
        var neutralFg = (Brush)FindResource("StatusNeutralFg");
        var neutralBg = (Brush)FindResource("StatusNeutralBg");

        var rows = devices.Select(d =>
        {
            var (fg, bg) = d.MsiState switch
            {
                MsiInterruptState.MsiEnabled => (okFg, okBg),
                MsiInterruptState.LineBased => (warnFg, warnBg),
                _ => (neutralFg, neutralBg)
            };

            return new MsiDeviceRowView(
                DeviceName: d.DeviceName,
                Category: d.CategoryDisplay,
                MsiStatusLabel: d.MsiStatusLabel,
                StatusForeground: fg,
                StatusBackground: bg,
                PriorityLabel: d.PriorityDisplay,
                PnpInstancePath: d.PnpInstancePath);
        }).ToList();

        TxtMsiEmpty.Visibility = Visibility.Collapsed;
        LstMsiDevices.Visibility = Visibility.Visible;
        LstMsiDevices.ItemsSource = rows;
    }

    private void BtnSubTabStartup_Click(object sender, RoutedEventArgs e) => SelectSubTab(0);
    private void BtnSubTabHealth_Click(object sender, RoutedEventArgs e) => SelectSubTab(1);
    private void BtnSubTabMsi_Click(object sender, RoutedEventArgs e) => SelectSubTab(2);
    private void BtnSubTabTools_Click(object sender, RoutedEventArgs e) => SelectSubTab(3);

    private void BtnRefreshStartup_Click(object sender, RoutedEventArgs e) => RefreshStartupRequested?.Invoke();
    private void BtnRefreshMsi_Click(object sender, RoutedEventArgs e) => RefreshMsiRequested?.Invoke();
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
