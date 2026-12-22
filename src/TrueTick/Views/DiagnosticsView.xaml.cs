using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrueTick.Services;

namespace TrueTick.Views;

public partial class DiagnosticsView : UserControl
{
    private AppSession? _session;
    private int _renderPending;
    private int _activeSegment; // 0 = Latency & Hardware, 1 = Events & Drivers, 2 = PCIe MSI Mode

    public event Action? StartTimerJitterTestRequested;
    public event Action? StartMousePollingTestRequested;
    public event Action? ScanEventDriverRequested;
    public event Action? RefreshMsiRequested;
    public event Action? MsiSegmentSelected;

    public DiagnosticsView()
    {
        InitializeComponent();
        SelectSegment(0);
    }

    public void BindSession(AppSession session)
    {
        if (_session is not null)
            _session.Changed -= OnSessionChanged;

        _session = session;
        _session.Changed += OnSessionChanged;
        RenderFromSession();
    }

    public void SelectSegment(int index)
    {
        _activeSegment = Math.Clamp(index, 0, 2);
        PanelLatencyHardware.Visibility = _activeSegment == 0 ? Visibility.Visible : Visibility.Collapsed;
        PanelEventDriver.Visibility = _activeSegment == 1 ? Visibility.Visible : Visibility.Collapsed;
        PanelMsi.Visibility = _activeSegment == 2 ? Visibility.Visible : Visibility.Collapsed;

        ApplySegmentStyle(BtnSegLatency, _activeSegment == 0);
        ApplySegmentStyle(BtnSegEventDriver, _activeSegment == 1);
        ApplySegmentStyle(BtnSegMsi, _activeSegment == 2);

        if (_activeSegment == 2)
            MsiSegmentSelected?.Invoke();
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

        RenderLatencyAndHardwareStrip();
        RenderEventDriverSection();
        RenderMsiSection();
    }

    private void RenderLatencyAndHardwareStrip()
    {
        if (_session is null) return;

        var okFg = (Brush)FindResource("StatusOkFg");
        var warnFg = (Brush)FindResource("StatusWarnFg");
        var techFg = (Brush)FindResource("TechAccentFg");
        var secondaryFg = (Brush)FindResource("TextSecondary");

        if (_session.Hardware is { } hw)
        {
            var rebar = _session.LastReBarStatus ?? ProofSnapshotService.DetectPrimaryGpuReBar(hw);
            var metrics = ProofSnapshotService.BuildDiagnosticsStripMetrics(
                hw,
                rebar,
                _session.LastAudioEndpointInfo,
                _session.LastDisplayColorInfo);

            LstDiagnosticsStrip.ItemsSource = metrics
                .Select(m => new DeterministicProofRowView(m.Label, m.Value, m.IsHealthyTone ? techFg : warnFg))
                .ToList();
        }

        bool busy = _session.IsOperationBusy;

        // 1. Waitable Timer Jitter (5 sn)
        BtnStartTimerJitter.IsEnabled = !_session.IsTimerJitterTesting && !busy;
        BtnStartTimerJitter.Content = _session.IsTimerJitterTesting
            ? Strings.DiagTimerRunningButton
            : Strings.DiagTimerStartButton;

        if (_session.IsTimerJitterTesting && _session.LastTimerJitterProgress is { } prog)
        {
            double pct = prog.TotalSeconds > 0 ? Math.Clamp(100.0 * prog.ElapsedSeconds / prog.TotalSeconds, 0, 100) : 0;
            PbTimerJitter.Value = pct;
            TxtTimerJitterResult.Text = Strings.DiagTimerProgressFormat(prog.ElapsedSeconds, prog.TotalSeconds, prog.LiveP50Ms, prog.LiveP95Ms);
            TxtTimerJitterResult.Foreground = techFg;
        }
        else if (_session.LastTimerJitterResult is { } tj)
        {
            PbTimerJitter.Value = 100;
            TxtTimerJitterResult.Text = Strings.DiagTimerResultFormat(tj.P50Ms, tj.P95Ms, tj.P99Ms, tj.MaxMs, tj.SampleCount);
            TxtTimerJitterResult.Foreground = tj.P95Ms <= 1.0 ? okFg : warnFg;
            UpdateSparkline(tj.SparklineMs);
        }
        else
        {
            PbTimerJitter.Value = 0;
            TxtTimerJitterResult.Text = Strings.DiagTimerIdleHint;
            TxtTimerJitterResult.Foreground = secondaryFg;
            SparklineTimerJitter.Points = new PointCollection();
            TxtSparklineHint.Text = "1 ms";
        }

        BtnPinTimerBaseline.IsEnabled = _session.LastTimerJitterResult is not null && !_session.IsTimerJitterTesting;
        BtnClearTimerBaseline.Visibility = _session.TimerJitterBaseline is not null ? Visibility.Visible : Visibility.Collapsed;
        if (_session.TimerJitterBaseline is { } tBase)
        {
            TxtTimerBaselineInfo.Text = Strings.DiagBaselinePinnedFormat($"p95 {Strings.FormatDecimal(tBase.P95Ms, "0.###")} ms");
            if (_session.LastTimerJitterResult is { } tCur && !ReferenceEquals(tBase, tCur))
            {
                var delta = AppSession.ComputeTimerJitterDelta(tBase, tCur);
                if (delta.WithinDeadband)
                {
                    TxtTimerDeltaInfo.Text = Strings.DiagDeltaNeutral;
                    TxtTimerDeltaInfo.Foreground = secondaryFg;
                }
                else if (delta.IsImproved)
                {
                    TxtTimerDeltaInfo.Text = Strings.DiagDeltaImprovedFormat(delta.DeltaValue);
                    TxtTimerDeltaInfo.Foreground = okFg;
                }
                else
                {
                    TxtTimerDeltaInfo.Text = Strings.DiagDeltaWorseFormat(delta.DeltaValue);
                    TxtTimerDeltaInfo.Foreground = warnFg;
                }
            }
            else
            {
                TxtTimerDeltaInfo.Text = string.Empty;
            }
        }
        else
        {
            TxtTimerBaselineInfo.Text = string.Empty;
            TxtTimerDeltaInfo.Text = string.Empty;
        }

        // 2. Raw Input Mouse Polling (5 sn)
        BtnStartMouseTest.IsEnabled = !_session.IsMouseTesting && !busy;
        if (_session.IsMouseTesting)
        {
            TxtMouseHeadlineHz.Text = $"{_session.MouseTestRemainingSeconds}s";
            TxtLabMouseResult.Text = Strings.LabMouseCountdownFormat(_session.MouseTestRemainingSeconds);
            TxtLabMouseResult.Foreground = techFg;
        }
        else if (_session.LastMousePollingResult is { } mouseRes)
        {
            if (mouseRes.SampleCount >= 3 && mouseRes.MeasuredHz > 0)
            {
                TxtMouseHeadlineHz.Text = $"~{Strings.FormatDecimal(mouseRes.MeasuredHz, "0.#")} Hz";
                TxtLabMouseResult.Text = Strings.LabMouseResultFormat(
                    mouseRes.MeasuredHz, mouseRes.EstimatedStandardHz,
                    mouseRes.AverageIntervalMs, mouseRes.JitterMs, mouseRes.SampleCount);
                TxtLabMouseResult.Foreground = okFg;
            }
            else
            {
                TxtMouseHeadlineHz.Text = "—";
                TxtLabMouseResult.Text = Strings.LabMouseInsufficientSamples;
                TxtLabMouseResult.Foreground = warnFg;
            }
        }
        else
        {
            TxtMouseHeadlineHz.Text = "—";
            TxtLabMouseResult.Text = Strings.LabMouseIdleHint;
            TxtLabMouseResult.Foreground = secondaryFg;
        }

        BtnPinMouseBaseline.IsEnabled = _session.LastMousePollingResult is { SampleCount: >= 3 } && !_session.IsMouseTesting;
        BtnClearMouseBaseline.Visibility = _session.MousePollingBaseline is not null ? Visibility.Visible : Visibility.Collapsed;
        if (_session.MousePollingBaseline is { } mBase)
        {
            TxtMouseBaselineInfo.Text = Strings.DiagBaselinePinnedFormat($"±{Strings.FormatDecimal(mBase.JitterMs, "0.###")} ms ({mBase.EstimatedStandardHz} Hz)");
            if (_session.LastMousePollingResult is { SampleCount: >= 3 } mCur && !ReferenceEquals(mBase, mCur))
            {
                var delta = AppSession.ComputeMousePollingJitterDelta(mBase, mCur);
                if (delta.WithinDeadband)
                {
                    TxtMouseDeltaInfo.Text = Strings.DiagDeltaNeutral;
                    TxtMouseDeltaInfo.Foreground = secondaryFg;
                }
                else if (delta.IsImproved)
                {
                    TxtMouseDeltaInfo.Text = Strings.DiagDeltaImprovedFormat(delta.DeltaValue);
                    TxtMouseDeltaInfo.Foreground = okFg;
                }
                else
                {
                    TxtMouseDeltaInfo.Text = Strings.DiagDeltaWorseFormat(delta.DeltaValue);
                    TxtMouseDeltaInfo.Foreground = warnFg;
                }
            }
            else
            {
                TxtMouseDeltaInfo.Text = string.Empty;
            }
        }
        else
        {
            TxtMouseBaselineInfo.Text = string.Empty;
            TxtMouseDeltaInfo.Text = string.Empty;
        }
    }

    private void UpdateSparkline(IReadOnlyList<double> points)
    {
        if (points is null || points.Count < 2)
        {
            SparklineTimerJitter.Points = new PointCollection();
            TxtSparklineHint.Text = "1 ms";
            return;
        }

        double maxVal = Math.Max(0.5, points.Max());
        var col = new PointCollection(points.Count);
        for (int i = 0; i < points.Count; i++)
        {
            double x = i * (200.0 / (points.Count - 1));
            double normY = Math.Clamp(points[i] / maxVal, 0.0, 1.0);
            double y = 36.0 - (normY * 32.0);
            col.Add(new Point(x, y));
        }

        SparklineTimerJitter.Points = col;
        TxtSparklineHint.Text = $"max {Strings.FormatDecimal(maxVal, "0.##")} ms";
    }

    private void RenderEventDriverSection()
    {
        if (_session is null) return;

        BtnScanEventDriver.IsEnabled = !_session.IsScanningEventDriver && !_session.IsOperationBusy;
        BtnScanEventDriver.Content = _session.IsScanningEventDriver
            ? Strings.DiagEventScanningButton
            : Strings.DiagEventScanButton;

        var report = _session.LastEventDriverReport;
        if (report is null)
        {
            TxtEventCountWhea.Text = "WHEA: —";
            TxtEventCountTdr.Text = "GPU TDR: —";
            TxtEventCountKp41.Text = "KP41: —";
            TxtEventCountBugCheck.Text = "BugCheck: —";
            TxtMinidumpSummary.Text = string.Empty;
            TxtEventListEmpty.Text = Strings.DiagEventIdleHint;
            TxtEventListEmpty.Visibility = Visibility.Visible;
            LstSystemEvents.Visibility = Visibility.Collapsed;
            LstSystemEvents.ItemsSource = null;
            LstDriverAges.ItemsSource = null;
            return;
        }

        var okFg = (Brush)FindResource("StatusOkFg");
        var warnFg = (Brush)FindResource("StatusWarnFg");
        var warnBg = (Brush)FindResource("StatusWarnBg");
        var errFg = (Brush)FindResource("StatusErrFg");
        var errBg = (Brush)FindResource("StatusErrBg");

        TxtEventCountWhea.Text = $"WHEA: {report.WheaCount}";
        TxtEventCountWhea.Foreground = report.WheaCount > 0 ? errFg : okFg;
        TxtEventCountTdr.Text = $"GPU TDR: {report.GpuTdrCount}";
        TxtEventCountTdr.Foreground = report.GpuTdrCount > 0 ? warnFg : okFg;
        TxtEventCountKp41.Text = $"KP41: {report.KernelPower41Count}";
        TxtEventCountKp41.Foreground = report.KernelPower41Count > 0 ? warnFg : okFg;
        TxtEventCountBugCheck.Text = $"BugCheck: {report.BugCheckCount}";
        TxtEventCountBugCheck.Foreground = report.BugCheckCount > 0 ? errFg : okFg;

        TxtMinidumpSummary.Text = report.MinidumpAccessDenied
            ? Strings.DiagMinidumpAdminOnly
            : Strings.DiagMinidumpSummaryFormat(report.MinidumpCount, report.LatestMinidumpTime);

        if (report.Events.Count == 0)
        {
            TxtEventListEmpty.Text = Strings.DiagEventCleanHint;
            TxtEventListEmpty.Visibility = Visibility.Visible;
            LstSystemEvents.Visibility = Visibility.Collapsed;
            LstSystemEvents.ItemsSource = null;
        }
        else
        {
            var rows = report.Events.Select(ev =>
            {
                bool isErr = ev.Category is SystemEventCategory.Whea or SystemEventCategory.BugCheck;
                string catLabel = ev.Category switch
                {
                    SystemEventCategory.Whea => "WHEA",
                    SystemEventCategory.GpuTdr => "GPU TDR",
                    SystemEventCategory.KernelPower41 => "KP41",
                    _ => "BugCheck"
                };
                return new SystemEventRowView(
                    TimestampText: ev.TimeCreated.ToString(LocalizationService.IsEnglish ? "yyyy-MM-dd HH:mm" : "dd.MM.yyyy HH:mm"),
                    CategoryBadge: catLabel,
                    BadgeBg: isErr ? errBg : warnBg,
                    BadgeFg: isErr ? errFg : warnFg,
                    SourceAndId: $"{ev.Source} (ID {ev.EventId})",
                    Summary: ev.Summary);
            }).ToList();

            TxtEventListEmpty.Visibility = Visibility.Collapsed;
            LstSystemEvents.Visibility = Visibility.Visible;
            LstSystemEvents.ItemsSource = rows;
        }

        LstDriverAges.ItemsSource = report.Drivers.Select(d =>
        {
            string dateAge = d.DriverDate.HasValue && d.AgeDays.HasValue
                ? $"{d.DriverDate.Value:yyyy-MM-dd} • {Strings.DiagDriverAgeDaysFormat(d.AgeDays.Value)}"
                : "—";
            return new DriverAgeRowView(
                RoleLabel: d.DeviceRole,
                DeviceName: d.DeviceName,
                VersionText: string.IsNullOrWhiteSpace(d.DriverVersion) ? "—" : $"v{d.DriverVersion}",
                DateAgeText: dateAge,
                OldBadgeVisibility: d.IsOld ? Visibility.Visible : Visibility.Collapsed);
        }).ToList();

        TxtConflictingSuites.Text = report.ConflictingSuites.Count > 0
            ? string.Join(" • ", report.ConflictingSuites)
            : Strings.DiagConflictingNone;
    }

    private void RenderMsiSection()
    {
        if (_session is null) return;

        BtnRefreshMsi.IsEnabled = !_session.IsScanningMsi && !_session.IsOperationBusy;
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

    private void BtnSegLatency_Click(object sender, RoutedEventArgs e) => SelectSegment(0);
    private void BtnSegEventDriver_Click(object sender, RoutedEventArgs e) => SelectSegment(1);
    private void BtnSegMsi_Click(object sender, RoutedEventArgs e) => SelectSegment(2);

    private void BtnStartTimerJitter_Click(object sender, RoutedEventArgs e) => StartTimerJitterTestRequested?.Invoke();
    private void BtnStartMouseTest_Click(object sender, RoutedEventArgs e) => StartMousePollingTestRequested?.Invoke();
    private void BtnScanEventDriver_Click(object sender, RoutedEventArgs e) => ScanEventDriverRequested?.Invoke();
    private void BtnRefreshMsi_Click(object sender, RoutedEventArgs e) => RefreshMsiRequested?.Invoke();

    private void BtnPinTimerBaseline_Click(object sender, RoutedEventArgs e) => _session?.PinTimerJitterBaseline();
    private void BtnClearTimerBaseline_Click(object sender, RoutedEventArgs e) => _session?.ClearTimerJitterBaseline();
    private void BtnPinMouseBaseline_Click(object sender, RoutedEventArgs e) => _session?.PinMousePollingBaseline();
    private void BtnClearMouseBaseline_Click(object sender, RoutedEventArgs e) => _session?.ClearMousePollingBaseline();
}
