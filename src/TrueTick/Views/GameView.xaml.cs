using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrueTick.Services;

namespace TrueTick.Views;

public partial class GameView : UserControl
{
    private AppSession? _session;
    private int _renderPending;

    public event Action? CheckReadinessRequested;
    public event Action<string>? ReadinessActionRequested;
    public event Action? ScanGamesRequested;
    public event Action? AddGameFolderRequested;
    public event Action? AddManualGameRequested;
    public event Action<string>? SelectGameRequested;
    public event Action<string>? ConfirmGameExeRequested;
    public event Action<string>? ChangeGameExeRequested;
    public event Action<string>? AssignHighPerfGpuRequested;
    public event Action<string>? RevertGameGpuRequested;
    public event Action<string>? RemoveManualGameRequested;
    public event Action? StartMousePollingTestRequested;
    public event Action? MeasureTimerResolutionRequested;
    public event Action? MeasureGatewayPingRequested;

    public GameView()
    {
        InitializeComponent();
        SelectSubTab(0);
    }

    public void SelectSubTab(int index)
    {
        PanelReadinessAndGames.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        PanelGameLab.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        ApplySubTabPillStyle(BtnSubTabReadiness, index == 0);
        ApplySubTabPillStyle(BtnSubTabLab, index == 1);
    }

    private void ApplySubTabPillStyle(Button btn, bool active)
    {
        btn.Background = (Brush)FindResource(active ? "AccentSubtleBg" : "BgSurface");
        btn.BorderBrush = (Brush)FindResource(active ? "AccentSubtleBorder" : "BorderSubtle");
        btn.Foreground = (Brush)FindResource(active ? "AccentBrush" : "TextSecondary");
    }

    public void BindSession(AppSession session)
    {
        if (_session is not null)
            _session.Changed -= OnSessionChanged;

        _session = session;
        _session.Changed += OnSessionChanged;
        RenderFromSession();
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

        bool busy = _session.BusyModuleId is not null;
        BtnCheckReadiness.IsEnabled = !_session.IsCheckingReadiness && !busy && _session.Hardware is not null;
        TxtCheckReadinessLabel.Text = _session.IsCheckingReadiness
            ? Strings.GameReadinessCheckingButton
            : Strings.GameReadinessCheckButton;

        bool crossAccount = _session.Elevation.IsCrossAccountElevation;
        BtnScanGames.IsEnabled = !_session.IsScanningGames && !busy;
        TxtScanGamesLabel.Text = _session.IsScanningGames
            ? Strings.GameLibraryScanningButton
            : Strings.GameLibraryScanButton;
        BtnAddGameFolder.IsEnabled = !_session.IsScanningGames && !busy && !crossAccount;
        BtnAddManualGame.IsEnabled = !_session.IsScanningGames && !busy && !crossAccount;
        BtnAddGameFolder.ToolTip = crossAccount ? Strings.CrossAccountGameConfigBlocked : null;
        BtnAddManualGame.ToolTip = crossAccount ? Strings.CrossAccountGameConfigBlocked : null;

        RenderReadinessSection();
        RenderGamesSection(busy);
        RenderLabSection(busy);
    }

    private void RenderLabSection(bool busy)
    {
        if (_session is null) return;

        var accentFg = (Brush)FindResource("AccentBrush");
        var okFg = (Brush)FindResource("StatusOkFg");
        var warnFg = (Brush)FindResource("StatusWarnFg");
        var secondaryFg = (Brush)FindResource("TextSecondary");

        BtnStartMouseTest.IsEnabled = !_session.IsMouseTesting && !busy;
        if (_session.IsMouseTesting)
        {
            TxtLabMouseResult.Text = Strings.LabMouseCountdownFormat(_session.MouseTestRemainingSeconds);
            TxtLabMouseResult.Foreground = accentFg;
        }
        else if (_session.LastMousePollingResult is { } mouseRes)
        {
            if (mouseRes.SampleCount >= 3 && mouseRes.MeasuredHz > 0)
            {
                TxtLabMouseResult.Text = Strings.LabMouseResultFormat(
                    mouseRes.MeasuredHz, mouseRes.EstimatedStandardHz,
                    mouseRes.AverageIntervalMs, mouseRes.JitterMs, mouseRes.SampleCount);
                TxtLabMouseResult.Foreground = okFg;
            }
            else
            {
                TxtLabMouseResult.Text = Strings.LabMouseInsufficientSamples;
                TxtLabMouseResult.Foreground = warnFg;
            }
        }
        else
        {
            TxtLabMouseResult.Text = Strings.LabMouseIdleHint;
            TxtLabMouseResult.Foreground = secondaryFg;
        }

        BtnMeasureTimer.IsEnabled = !busy;
        if (_session.LastTimerResolution is { } timer)
        {
            TxtLabTimerResult.Text = timer.IsSupported
                ? Strings.LabTimerResultFormat(timer.CurrentMs, timer.MaxMs, timer.MinMs, timer.MeasuredAt)
                : Strings.ProofUnavailable;
            TxtLabTimerResult.Foreground = timer.IsSupported ? okFg : warnFg;
        }
        else
        {
            TxtLabTimerResult.Text = Strings.LabTimerIdleHint;
            TxtLabTimerResult.Foreground = secondaryFg;
        }

        BtnMeasureGateway.IsEnabled = !_session.IsPingingGateway && !busy;
        BtnMeasureGateway.Content = _session.IsPingingGateway
            ? Strings.LabGatewayMeasuringButton
            : Strings.LabGatewayMeasureButton;
        if (_session.LastGatewayPingResult is { } ping)
        {
            if (ping.Success)
            {
                TxtLabGatewayResult.Text = Strings.LabGatewayResultFormat(
                    ping.GatewayIp, ping.AverageMs, ping.MinMs, ping.MaxMs, ping.JitterMs, ping.LossPercent);
                TxtLabGatewayResult.Foreground = ping.LossPercent == 0 ? okFg : warnFg;
            }
            else
            {
                TxtLabGatewayResult.Text = ping.GetLocalizedErrorMessage();
                TxtLabGatewayResult.Foreground = warnFg;
            }
        }
        else
        {
            TxtLabGatewayResult.Text = Strings.LabGatewayIdleHint;
            TxtLabGatewayResult.Foreground = secondaryFg;
        }
    }

    private void RenderReadinessSection()
    {
        if (_session is null) return;
        var report = _session.LastReadinessReport;

        if (report is null)
        {
            BadgeReadinessStatus.Visibility = Visibility.Collapsed;
            TxtReadinessSummary.Text = Strings.GameReadinessDesc;
            BorderReadinessIdle.Visibility = Visibility.Visible;
            LstReadinessItems.Visibility = Visibility.Collapsed;
            LstReadinessItems.ItemsSource = null;
            return;
        }

        var okFg = (Brush)FindResource("StatusOkFg");
        var okBg = (Brush)FindResource("StatusOkBg");
        var okBorder = (Brush)FindResource("AccentSubtleBorder");
        var warnFg = (Brush)FindResource("StatusWarnFg");
        var warnBg = (Brush)FindResource("StatusWarnBg");
        var warnBorder = (Brush)FindResource("StatusWarnBorder");
        var accentFg = (Brush)FindResource("AccentBrush");
        var manualStripe = (Brush)FindResource("ManualStripeBrush");

        BadgeReadinessStatus.Visibility = Visibility.Visible;
        BadgeReadinessStatus.Background = report.IsReady ? okBg : warnBg;
        BadgeReadinessStatus.BorderBrush = report.IsReady ? okBorder : warnBorder;
        TxtReadinessBadge.Foreground = report.IsReady ? okFg : warnFg;
        TxtReadinessBadge.Text = report.IsReady ? Strings.GameReadinessBadgeReady : Strings.GameReadinessBadgeAttention;
        TxtReadinessSummary.Text = Strings.ReadinessSummaryFormat(report.OkCount, report.Items.Count, report.ElapsedMs);

        var views = report.Items.Select(item =>
        {
            string glyph = item.Status switch
            {
                ReadinessStatus.Ok => "\uE73E",
                ReadinessStatus.Warn => "\uE7BA",
                _ => "\uE946"
            };
            Brush fg = item.Status switch
            {
                ReadinessStatus.Ok => okFg,
                ReadinessStatus.Warn => warnFg,
                _ => accentFg
            };
            Brush stripe = item.Status switch
            {
                ReadinessStatus.Ok => okFg,
                ReadinessStatus.Warn => manualStripe,
                _ => accentFg
            };
            bool hasAction = !string.IsNullOrWhiteSpace(item.ActionKey) && !string.IsNullOrWhiteSpace(item.ActionLabel);

            return new GameReadinessItemView(
                IconGlyph: glyph,
                StatusColor: fg,
                LeftStripeBrush: stripe,
                Title: item.Title,
                Detail: item.Detail,
                ActionLabel: item.ActionLabel ?? string.Empty,
                ActionKey: item.ActionKey ?? string.Empty,
                ActionVisibility: hasAction ? Visibility.Visible : Visibility.Collapsed);
        }).ToList();

        BorderReadinessIdle.Visibility = Visibility.Collapsed;
        LstReadinessItems.Visibility = Visibility.Visible;
        LstReadinessItems.ItemsSource = views;
    }

    private void RenderGamesSection(bool busy)
    {
        if (_session is null) return;

        bool isHybridGpu = _session.Hardware?.IsHybridGpu == true;
        bool isCrossAccount = _session.Elevation.IsCrossAccountElevation;
        TxtGameLibraryTitle.Text = isHybridGpu ? Strings.GameLibraryHybridTitle : Strings.GameLibraryTitle;
        TxtSingleGpuNote.Visibility = _session.Hardware is not null && !isHybridGpu ? Visibility.Visible : Visibility.Collapsed;

        var games = _session.InstalledGames;
        TxtGameCountMeta.Text = Strings.GameLibraryCountFormat(games.Count);

        if (games.Count == 0)
        {
            TxtGamesEmpty.Visibility = Visibility.Visible;
            LstInstalledGames.Visibility = Visibility.Collapsed;
            LstInstalledGames.ItemsSource = null;
            return;
        }

        var borderSubtle = (Brush)FindResource("BorderSubtle");
        var borderAccent = (Brush)FindResource("AccentSubtleBorder");
        var accentBrush = (Brush)FindResource("AccentBrush");
        var manualStripe = (Brush)FindResource("ManualStripeBrush");
        string? selectedId = _session.GetSelectedGame()?.Id;

        var cards = games.Select(g =>
        {
            bool isSelected = string.Equals(g.Id, selectedId, StringComparison.OrdinalIgnoreCase);
            bool hasExe = !string.IsNullOrWhiteSpace(g.ExecutablePath);
            bool canModifyGpu = !busy && isHybridGpu && !isCrossAccount && hasExe;
            string gpuTip = isCrossAccount
                ? Strings.CrossAccountHkcuLockReason
                : (!hasExe ? Strings.GameExeRequiredForGpu : Strings.GameGpuAssignButton);

            Brush stripe = g.NeedsExecutableConfirmation
                ? manualStripe
                : (isSelected ? accentBrush : Brushes.Transparent);

            return new InstalledGameCardView(
                Id: g.Id,
                Title: g.Title,
                StoreLabel: g.StoreLabel,
                ExeDisplay: g.ExecutableFileName,
                IsSelected: isSelected,
                CardBorderBrush: isSelected ? borderAccent : borderSubtle,
                LeftStripeBrush: stripe,
                SelectedBadgeVisibility: isSelected ? Visibility.Visible : Visibility.Collapsed,
                SelectButtonVisibility: isSelected ? Visibility.Collapsed : Visibility.Visible,
                ConfirmExePanelVisibility: g.NeedsExecutableConfirmation ? Visibility.Visible : Visibility.Collapsed,
                HybridGpuPanelVisibility: isHybridGpu ? Visibility.Visible : Visibility.Collapsed,
                GpuAssignButtonVisibility: isHybridGpu && !g.HasHighPerformanceGpu ? Visibility.Visible : Visibility.Collapsed,
                GpuAssignedPanelVisibility: isHybridGpu && g.HasHighPerformanceGpu ? Visibility.Visible : Visibility.Collapsed,
                CanModifyGpu: canModifyGpu,
                GpuLockToolTip: gpuTip,
                RemoveManualVisibility: g.Store == GameStoreSource.Manual ? Visibility.Visible : Visibility.Collapsed);
        }).ToList();

        TxtGamesEmpty.Visibility = Visibility.Collapsed;
        LstInstalledGames.Visibility = Visibility.Visible;
        LstInstalledGames.ItemsSource = cards;
    }

    private void BtnCheckReadiness_Click(object sender, RoutedEventArgs e) => CheckReadinessRequested?.Invoke();
    private void BtnScanGames_Click(object sender, RoutedEventArgs e) => ScanGamesRequested?.Invoke();
    private void BtnAddGameFolder_Click(object sender, RoutedEventArgs e) => AddGameFolderRequested?.Invoke();
    private void BtnAddManualGame_Click(object sender, RoutedEventArgs e) => AddManualGameRequested?.Invoke();

    private void BtnReadinessAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string actionKey && !string.IsNullOrWhiteSpace(actionKey))
            ReadinessActionRequested?.Invoke(actionKey);
    }

    private void BtnSelectGame_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
            SelectGameRequested?.Invoke(id);
    }

    private void BtnConfirmExe_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
            ConfirmGameExeRequested?.Invoke(id);
    }

    private void BtnChangeExe_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
            ChangeGameExeRequested?.Invoke(id);
    }

    private void BtnAssignHighPerfGpu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
            AssignHighPerfGpuRequested?.Invoke(id);
    }

    private void BtnRevertGameGpu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
            RevertGameGpuRequested?.Invoke(id);
    }

    private void BtnRemoveManualGame_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
            RemoveManualGameRequested?.Invoke(id);
    }

    private void BtnSubTabReadiness_Click(object sender, RoutedEventArgs e) => SelectSubTab(0);
    private void BtnSubTabLab_Click(object sender, RoutedEventArgs e) => SelectSubTab(1);
    private void BtnStartMouseTest_Click(object sender, RoutedEventArgs e) => StartMousePollingTestRequested?.Invoke();
    private void BtnMeasureTimer_Click(object sender, RoutedEventArgs e) => MeasureTimerResolutionRequested?.Invoke();
    private void BtnMeasureGateway_Click(object sender, RoutedEventArgs e) => MeasureGatewayPingRequested?.Invoke();
}
