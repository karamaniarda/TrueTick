using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TrueTick.Services;

namespace TrueTick.Views;

public partial class OverviewView : UserControl
{
    private AppSession? _session;
    private int _renderPending;
    private int _lastBaselineReady = -1;
    private int _lastBaselineTotal = -1;
    private readonly DispatcherTimer _copyResetTimer;

    public event Action? RescanRequested;
    public event Action? CopyReportRequested;
    public event Action? ExportReportRequested;
    public event Action? ApplyRecommendedRequested;
    public event Action<string>? FindingActionRequested;

    public OverviewView()
    {
        InitializeComponent();
        _copyResetTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        _copyResetTimer.Tick += (_, _) =>
        {
            _copyResetTimer.Stop();
            TxtCopyReportLabel.Text = Strings.OverviewCopyReport;
        };
    }

    public void BindSession(AppSession session)
    {
        if (_session is not null)
            _session.Changed -= OnSessionChanged;

        _session = session;
        _session.Changed += OnSessionChanged;
        RenderFromSession();
    }

    public void ShowCopySuccessFeedback()
    {
        TxtCopyReportLabel.Text = Strings.CopiedCheckLabel;
        _copyResetTimer.Stop();
        _copyResetTimer.Start();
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

        BtnRescan.IsEnabled = !_session.IsOperationBusy;
        TxtRescanLabel.Text = _session.IsScanning ? Strings.OverviewScanningButton : Strings.OverviewScanButton;
        if (!_copyResetTimer.IsEnabled)
            TxtCopyReportLabel.Text = Strings.OverviewCopyReport;

        var hw = _session.Hardware;
        if (hw is null)
            return;

        var briefing = _session.Briefing ?? AdvisorEngine.BuildOverviewBriefing(hw, _session.Modules, _session.Elevation);
        var actions = MapPriorityActionsToViews(briefing.PriorityActions);

        TxtScanMeta.Text = Strings.OverviewScanMetaFormat(hw.ScannedAt, hw.ScanElapsedMs);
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

        // Tek Ana CTA (Önerilenleri Uygula)
        int autoImprovable = _session.Modules.Count(m =>
            m.Tier == ModuleTier.Recommended && m.AutoRecommended && !m.IsHkcuLocked && m.State == ModuleState.Improvable);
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

        if (actions.Count == 0)
        {
            BorderNoFindings.Visibility = Visibility.Visible;
            LstPriorityActions.Visibility = Visibility.Collapsed;
            LstPriorityActions.ItemsSource = null;
        }
        else
        {
            BorderNoFindings.Visibility = Visibility.Collapsed;
            LstPriorityActions.Visibility = Visibility.Visible;
            LstPriorityActions.ItemsSource = actions;
        }
    }

    private List<PriorityActionView> MapPriorityActionsToViews(IReadOnlyList<PriorityAction> actions)
    {
        var warnFg = (Brush)FindResource("StatusWarnFg");
        var emeraldFg = (Brush)FindResource("EmeraldAccent");
        var manualStripe = (Brush)FindResource("ManualStripeBrush");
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

            list.Add(new PriorityActionView(
                IconGlyph: glyph,
                IconColor: iconBrush,
                LeftStripeBrush: stripeBrush,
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
    private void BtnRescan_Click(object sender, RoutedEventArgs e) => RescanRequested?.Invoke();
    private void BtnApplyRecommended_Click(object sender, RoutedEventArgs e) => ApplyRecommendedRequested?.Invoke();

    private void BtnFindingAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string actionKey || string.IsNullOrWhiteSpace(actionKey)) return;
        e.Handled = true;
        FindingActionRequested?.Invoke(actionKey);
    }
}
