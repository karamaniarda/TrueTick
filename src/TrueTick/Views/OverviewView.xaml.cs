using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using TrueTick.Services;

namespace TrueTick.Views;

public partial class OverviewView : UserControl
{
    private AppSession? _session;
    private bool _needsRefresh = true;
    private bool _hasRenderedOnce;
    private int _renderPending;
    private int _lastBaselineReady = -1;
    private int _lastBaselineTotal = -1;
    private bool _wasScanning;
    private bool _wasAllRecommendedActive;
    private readonly ScanButtonFeedbackController _rescanController;
    private readonly DispatcherTimer _copyResetTimer;
    private readonly DispatcherTimer _exportResetTimer;

    public event Action? RescanRequested;
    public event Action? CopyReportRequested;
    public event Action? ExportReportRequested;
    public event Action? ApplyRecommendedRequested;
    public event Action<string>? FindingActionRequested;
    public event Action? NavigateDiagnosticsRequested;

    public OverviewView()
    {
        InitializeComponent();
        _rescanController = new ScanButtonFeedbackController(
            BtnRescan,
            TxtRescanIcon,
            ViewboxRescanCheck,
            PathRescanCheck,
            TxtRescanLabel,
            () => Strings.OverviewScanButton,
            () => Strings.OverviewScanningButton,
            () => Strings.OverviewScanUpToDateButton,
            () => Strings.OverviewRescanHoverButton);
        IsVisibleChanged += OnIsVisibleChanged;
        _copyResetTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
        _copyResetTimer.Tick += (_, _) =>
        {
            _copyResetTimer.Stop();
            ViewboxCopyCheck.Visibility = Visibility.Collapsed;
            TxtCopyReportIcon.Visibility = Visibility.Visible;
            TxtCopyReportLabel.Text = Strings.OverviewCopyReport;
            TxtCopyReportLabel.Foreground = (Brush)FindResource("TextPrimary");
        };

        _exportResetTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
        _exportResetTimer.Tick += (_, _) =>
        {
            _exportResetTimer.Stop();
            ViewboxExportCheck.Visibility = Visibility.Collapsed;
            TxtExportReportIcon.Visibility = Visibility.Visible;
            TxtExportReportLabel.Text = Strings.OverviewExportReport;
            TxtExportReportLabel.Foreground = (Brush)FindResource("TextPrimary");
        };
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
        if (!IsVisible || !_needsRefresh || _session is null)
            return;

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

    public void MarkManualScanRequested() =>
        _rescanController.NotifyManualStart();

    public void ShowCopySuccessFeedback()
    {
        TxtCopyReportIcon.Visibility = Visibility.Collapsed;
        ViewboxCopyCheck.Visibility = Visibility.Visible;
        TxtCopyReportLabel.Text = Strings.OverviewCopiedPlainLabel;
        TxtCopyReportLabel.Foreground = (Brush)FindResource("EmeraldAccent");
        UiMotionHelper.AnimateDrawCheckmark(PathCopyCheck);
        _copyResetTimer.Stop();
        _copyResetTimer.Start();
    }

    public void ShowExportSuccessFeedback()
    {
        TxtExportReportIcon.Visibility = Visibility.Collapsed;
        ViewboxExportCheck.Visibility = Visibility.Visible;
        TxtExportReportLabel.Text = Strings.OverviewSavedPlainLabel;
        TxtExportReportLabel.Foreground = (Brush)FindResource("EmeraldAccent");
        UiMotionHelper.AnimateDrawCheckmark(PathExportCheck);
        _exportResetTimer.Stop();
        _exportResetTimer.Start();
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

        bool justFinishedScan = _wasScanning && !_session.IsScanning;
        _wasScanning = _session.IsScanning;

        bool otherBusy = _session.BusyModuleId is not null || _session.IsHealthBusy;
        _rescanController.Sync(_session.IsScanning, otherBusy, externalFreshOverride: _session.IsScanFresh);

        if (!_copyResetTimer.IsEnabled)
        {
            ViewboxCopyCheck.Visibility = Visibility.Collapsed;
            TxtCopyReportIcon.Visibility = Visibility.Visible;
            TxtCopyReportLabel.Text = Strings.OverviewCopyReport;
            TxtCopyReportLabel.Foreground = (Brush)FindResource("TextPrimary");
        }
        if (!_exportResetTimer.IsEnabled)
        {
            ViewboxExportCheck.Visibility = Visibility.Collapsed;
            TxtExportReportIcon.Visibility = Visibility.Visible;
            TxtExportReportLabel.Text = Strings.OverviewExportReport;
            TxtExportReportLabel.Foreground = (Brush)FindResource("TextPrimary");
        }

        var hw = _session.Hardware;
        if (hw is null)
            return;

        var briefing = _session.Briefing ?? AdvisorEngine.BuildOverviewBriefing(hw, _session.Modules, _session.Elevation);
        var actions = MapPriorityActionsToViews(briefing.PriorityActions);

        TxtScanMeta.Text = Strings.OverviewScanMetaFormat(hw.ScannedAt, hw.ScanElapsedMs);
        if (justFinishedScan)
        {
            var techColor = ((SolidColorBrush)FindResource("TechAccentFg")).Color;
            var mutedColor = ((SolidColorBrush)FindResource("TextMuted")).Color;
            UiMotionHelper.AnimateTextHighlightPulse(TxtScanMeta, techColor, mutedColor);
        }

        TxtBriefingHeadline.Text = briefing.Headline;
        TxtBriefingSummary.Text = briefing.Summary;

        TxtCpuName.Text = hw.CpuName;
        TxtCpuCoreBadge.Text = ViewPresentationHelper.FormatReadableCpuBadge(hw);
        TxtCpuCoresLine.Text = Strings.OverviewCpuCoresLineFormat(hw.PhysicalCores, hw.LogicalProcessors, hw.TopologyLabel);

        TxtGpuTopologyBadge.Text = ModuleLocalization.TranslateTopologyLabel(hw.GpuTopologyBadge);
        if (hw.GpuDevices.Count > 0)
        {
            LstGpuDevices.ItemsSource = hw.GpuDevices.Select(g =>
            {
                string meta = !string.IsNullOrWhiteSpace(g.DriverVersion) ? $"v{g.DriverVersion}" : "—";
                if (g.VramGb > 0) meta += $" • {Strings.FormatDecimal(g.VramGb, "0.#")} GB";
                return new GpuCardItemView(g.Name, meta);
            }).ToList();
        }
        else
        {
            LstGpuDevices.ItemsSource = new[] { new GpuCardItemView(Strings.OverviewGpuUnavailable, "—") };
        }

        TxtRamTotal.Text = ModuleLocalization.TranslateRamSummary(hw.Memory);
        TxtRamUsage.Text = hw.Memory.TotalGb > 0
            ? (LocalizationService.IsEnglish
                ? $"{Strings.FormatDecimal(hw.Memory.UsedGb, "0.#")} / {Strings.FormatDecimal(hw.Memory.TotalGb, "0.#")} GB ({hw.Memory.UsedPercent}%)"
                : $"{Strings.FormatDecimal(hw.Memory.UsedGb, "0.#")} / {Strings.FormatDecimal(hw.Memory.TotalGb, "0.#")} GB (%{hw.Memory.UsedPercent})")
            : Strings.ProofUnavailable;
        PbRamUsage.Value = Math.Clamp(hw.Memory.UsedPercent, 0, 100);
        PbRamUsage.Foreground = (Brush)FindResource(hw.Memory.UsedPercent >= 75 ? "StatusWarnFg" : "EmeraldAccent");
        TxtRamSpeedSlots.Text = ModuleLocalization.TranslateRamSpeedSlots(hw.Memory);

        TxtDiskInterface.Text = hw.StorageC.InterfaceType;
        TxtDiskModel.Text = ModuleLocalization.TranslateStorageModelName(hw.StorageC.ModelName);
        PbDiskUsage.Value = Math.Clamp(hw.StorageC.UsedPercent, 0, 100);
        PbDiskUsage.Foreground = (Brush)FindResource(hw.StorageC.UsedPercent >= 85 ? "StatusWarnFg" : "EmeraldAccent");
        TxtDiskSpace.Text = hw.StorageC.TotalGb > 0
            ? Strings.OverviewDiskSpaceFormat(hw.StorageC.FreeGb, hw.StorageC.TotalGb, hw.StorageC.UsedPercent)
            : Strings.ProofUnavailable;

        TxtOsVersion.Text = hw.OsInfo.WindowsVersionLabel;
        TxtDeviceAndPower.Text = Strings.OverviewDevicePowerFormat(
            hw.DeviceTypeLabel,
            PowerNative.LocalizePowerSchemeName(hw.ActivePowerSchemeGuid, hw.ActivePowerSchemeName));
        TxtUptime.Text = Strings.OverviewUptimeFormat(hw.OsInfo.UptimeFormatted);

        if (hw.BatteryHealth is { HasBattery: true, IsShortTermUps: false, HasCapacityData: true } bat && bat.HealthPercent > 0)
        {
            int pct = (int)Math.Round(bat.HealthPercent);
            TxtBatteryHealth.Text = Strings.OverviewBatteryHealthFormat(pct, bat.CycleCount);
            TxtBatteryHealth.Foreground = (Brush)FindResource(pct < 75 ? "StatusWarnFg" : "EmeraldAccent");
            TxtBatteryHealth.Visibility = Visibility.Visible;
        }
        else
        {
            TxtBatteryHealth.Visibility = Visibility.Collapsed;
        }

        bool has100MbpsWarn = briefing.PriorityActions.Any(a => string.Equals(a.Key, "net_ethernet_100mbps", StringComparison.OrdinalIgnoreCase))
            || (hw.Network.IsConnected
                && string.Equals(hw.Network.ConnectionType, "Ethernet", StringComparison.OrdinalIgnoreCase)
                && hw.Network.LinkSpeedBps is > 0 and <= 100_000_000L);
        TxtNetworkLine.Text = hw.Network.IsConnected
            ? $"{hw.Network.ConnectionType} • {ModuleLocalization.FormatNetworkLinkSpeed(hw.Network)}"
            : Strings.OverviewNoNetwork;
        TxtNetworkLine.Foreground = (Brush)FindResource(has100MbpsWarn ? "StatusWarnFg" : "TextPrimary");

        TxtDisplaysInline.Text = hw.Displays.Count > 0
            ? string.Join(" | ", hw.Displays.Select(d => $"{d.Width}x{d.Height}@{d.CurrentHz}Hz"))
            : Strings.OverviewNoDisplay;
        TxtStartupLine.Text = Strings.OverviewStartupCountFormat(hw.StartupAppCount);

        // 10 çentikli dinamik Temel Ayarlar çubuğu + sayaç animasyonu
        var (ready, total) = _session.GetSafeBaselineProgress();
        TxtOverviewBaseline.Text = $"{ready} / {total}";

        int filledTicks = total > 0 ? (int)Math.Round(10.0 * ready / total, MidpointRounding.AwayFromZero) : 10;
        filledTicks = Math.Clamp(filledTicks, 0, 10);

        bool baselineChanged = _lastBaselineReady != -1 && (_lastBaselineReady != ready || _lastBaselineTotal != total);
        var activeColor = ((SolidColorBrush)FindResource("EmeraldAccent")).Color;
        var inactiveColor = ((SolidColorBrush)FindResource("BorderSubtle")).Color;
        var tickBorders = TickBarGrid.Children.OfType<Border>().ToList();
        UiMotionHelper.AnimateStaggeredTicks(tickBorders, filledTicks, activeColor, inactiveColor, animate: baselineChanged);
        if (baselineChanged)
            UiMotionHelper.AnimateCounterBump(TxtOverviewBaseline);

        _lastBaselineReady = ready;
        _lastBaselineTotal = total;

        // Tek Ana CTA vs Seçenek A Gömülü Onay Yuvası
        int autoImprovable = _session.Modules.Count(m =>
            m.Tier == ModuleTier.Recommended && m.AutoRecommended && !m.IsHkcuLocked && m.State == ModuleState.Improvable);
        bool showRecessedWell = autoImprovable == 0 && !_session.IsOperationBusy;

        if (showRecessedWell)
        {
            BtnOverviewApplyRecommended.Visibility = Visibility.Collapsed;
            BorderAllRecommendedActive.Visibility = Visibility.Visible;
            TxtAllRecommendedActive.Text = Strings.AllRecommendedActiveButton;
            if (!_wasAllRecommendedActive)
                UiMotionHelper.AnimateDrawCheckmark(PathAllRecommendedCheck);
        }
        else
        {
            BorderAllRecommendedActive.Visibility = Visibility.Collapsed;
            BtnOverviewApplyRecommended.Visibility = Visibility.Visible;
            BtnOverviewApplyRecommended.IsEnabled = autoImprovable > 0 && !_session.IsOperationBusy;
            BtnOverviewApplyRecommended.ToolTip = OptimizationEngine.BuildRecommendedApplyToolTip(_session.Modules);

            if (string.Equals(_session.BusyModuleId, "__bulk__", StringComparison.Ordinal))
                TxtOverviewApplyRecLabel.Text = Strings.ApplyingButton;
            else if (_session.RecentlyAppliedBulk)
                TxtOverviewApplyRecLabel.Text = Strings.AppliedCheckButton;
            else
                TxtOverviewApplyRecLabel.Text = autoImprovable > 0
                    ? Strings.ApplyRecommendedCountFormat(autoImprovable)
                    : Strings.AllRecommendedActiveButton;
        }
        _wasAllRecommendedActive = showRecessedWell;

        if (actions.Count == 0)
        {
            BorderNoFindings.Visibility = Visibility.Visible;
            LstPriorityActions.Visibility = Visibility.Collapsed;
            LstPriorityActions.ItemsSource = null;
            BorderOtherFindingsClean.Visibility = Visibility.Collapsed;
        }
        else
        {
            BorderNoFindings.Visibility = Visibility.Collapsed;
            LstPriorityActions.Visibility = Visibility.Visible;
            LstPriorityActions.ItemsSource = actions;
            BorderOtherFindingsClean.Visibility = actions.Count is 1 or 2 ? Visibility.Visible : Visibility.Collapsed;
        }

        RenderSystemStatusCard(hw);
    }

    private void RenderSystemStatusCard(HardwareSnapshot hw)
    {
        var okFg = (Brush)FindResource("EmeraldAccent");
        var warnFg = (Brush)FindResource("StatusWarnFg");
        var techFg = (Brush)FindResource("TechAccentFg");
        var mutedFg = (Brush)FindResource("TextSecondary");

        var rebar = _session?.LastReBarStatus;
        if (rebar is not null)
        {
            TxtStatusReBarVal.Text = rebar.State switch
            {
                ReBarState.Enabled => Strings.OverviewStatusOn,
                ReBarState.Disabled => Strings.OverviewStatusOff,
                _ => Strings.OverviewStatusUnknown
            };
            TxtStatusReBarVal.Foreground = rebar.State switch
            {
                ReBarState.Enabled => okFg,
                ReBarState.Disabled => warnFg,
                _ => mutedFg
            };
        }
        else
        {
            TxtStatusReBarVal.Text = Strings.OverviewStatusUnknown;
            TxtStatusReBarVal.Foreground = mutedFg;
        }

        TxtStatusHvciVal.Text = hw.HvciEnabled ? Strings.OverviewStatusOn : Strings.OverviewStatusOff;
        TxtStatusHvciVal.Foreground = hw.HvciEnabled ? techFg : mutedFg;

        TxtStatusTrimVal.Text = hw.IsTrimEnabled ? Strings.OverviewStatusOn : Strings.OverviewStatusOff;
        TxtStatusTrimVal.Foreground = hw.IsTrimEnabled ? okFg : warnFg;

        TxtStatusHpetVal.Text = hw.IsHpetForced ? Strings.OverviewStatusForced : Strings.OverviewStatusDefault;
        TxtStatusHpetVal.Foreground = hw.IsHpetForced ? warnFg : okFg;
    }

    private List<PriorityActionView> MapPriorityActionsToViews(IReadOnlyList<PriorityAction> actions)
    {
        var warnFg = (Brush)FindResource("StatusWarnFg");
        var emeraldFg = (Brush)FindResource("EmeraldAccent");
        var manualStripe = (Brush)FindResource("ManualStripeBrush");
        var infoBoxEmerald = (Brush)FindResource("InfoBoxEmeraldBrush");
        var infoBoxAmber = (Brush)FindResource("InfoBoxAmberBrush");
        var emeraldBorder = (Brush)FindResource("AccentSubtleBorder");
        var warnBorder = (Brush)FindResource("StatusWarnBorder");
        var list = new List<PriorityActionView>(actions.Count);

        foreach (var a in actions)
        {
            string glyph = a.Key switch
            {
                "cross_account_hkcu_lock" => "\uE72E",
                "fix_display_hz" or "display_underclocked" or "display_battery_60hz" or "display_mixed_hz" => "\uE7F4",
                "repair_drift" => "\uE72C",
                "disk_full" or "disk_low_space" or "trim_disabled" => "\uEDA2",
                "uptime_over_5_days" or "hpet_forced" => "\uE777",
                "startup_heavy" => "\uE7B5",
                "ram_single_channel" or "ram_low_xmp" or "ram_ddr5_jedec_4800" or "ram_high_idle" or "ram_16gb_apu_uma" => "\uEEA0",
                "pcie_link_width_drop" or "rebar_disabled" => "\uE7F8",
                "power_overlay_efficiency_lock" => "\uE945",
                "net_ethernet_100mbps" => "\uE704",
                "improvable_modules" => "\uE9E9",
                _ => "\uE946"
            };

            bool hasAction = !string.IsNullOrWhiteSpace(a.ActionKey) && !string.IsNullOrWhiteSpace(a.ActionLabel);
            bool useAccentButton = hasAction && (
                AdvisorEngine.TryParseFixHzActionKey(a.ActionKey, out _)
                || string.Equals(a.ActionKey, AdvisorEngine.ActionRepairDrift, StringComparison.OrdinalIgnoreCase));

            Brush iconBrush = a.Severity == PriorityActionSeverity.Info ? emeraldFg : warnFg;
            Brush stripeBrush = a.Severity switch
            {
                PriorityActionSeverity.Critical => useAccentButton ? emeraldFg : manualStripe,
                PriorityActionSeverity.Warn => manualStripe,
                _ => emeraldFg
            };
            Brush cardBg = a.Severity == PriorityActionSeverity.Info ? infoBoxEmerald : infoBoxAmber;
            Brush cardBorder = a.Severity == PriorityActionSeverity.Info ? emeraldBorder : warnBorder;

            list.Add(new PriorityActionView(
                IconGlyph: glyph,
                IconColor: iconBrush,
                LeftStripeBrush: stripeBrush,
                CardBackgroundBrush: cardBg,
                CardBorderBrush: cardBorder,
                Title: a.Title,
                Detail: a.Detail,
                ActionLabel: a.ActionLabel ?? string.Empty,
                ActionKey: a.ActionKey ?? string.Empty,
                AccentActionVisibility: hasAction && useAccentButton ? Visibility.Visible : Visibility.Collapsed,
                StandardActionVisibility: hasAction && !useAccentButton ? Visibility.Visible : Visibility.Collapsed));
        }

        return list;
    }

    private void BtnCopyReport_Click(object sender, RoutedEventArgs e) => CopyReportRequested?.Invoke();
    private void BtnExportReport_Click(object sender, RoutedEventArgs e) => ExportReportRequested?.Invoke();

    private void BtnRescan_Click(object sender, RoutedEventArgs e)
    {
        MarkManualScanRequested();
        RescanRequested?.Invoke();
    }

    private void BtnApplyRecommended_Click(object sender, RoutedEventArgs e) => ApplyRecommendedRequested?.Invoke();
    private void BtnSystemStatusCard_Click(object sender, RoutedEventArgs e) => NavigateDiagnosticsRequested?.Invoke();

    private void BtnFindingAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string actionKey || string.IsNullOrWhiteSpace(actionKey)) return;
        e.Handled = true;
        FindingActionRequested?.Invoke(actionKey);
    }
}
