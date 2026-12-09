using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TrueTick.Services;

namespace TrueTick.Views;

public partial class OverviewView : UserControl
{
    private AppSession? _session;

    public event Action? RescanRequested;
    public event Action? CopyReportRequested;
    public event Action? ExportReportRequested;
    public event Action<string>? FindingActionRequested;

    public OverviewView()
    {
        InitializeComponent();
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
        if (Dispatcher.CheckAccess())
            RenderFromSession();
        else
            Dispatcher.Invoke(RenderFromSession);
    }

    private void RenderFromSession()
    {
        if (_session is null)
            return;

        BtnRescan.IsEnabled = !_session.IsScanning;
        TxtRescanLabel.Text = _session.IsScanning ? Strings.OverviewScanningButton : Strings.OverviewScanButton;

        var hw = _session.Hardware;
        if (hw is null)
            return;

        var mods = _session.Modules;
        int autoImprovable = mods.Count(m => m.Tier == ModuleTier.Recommended && m.AutoRecommended && m.State == ModuleState.Improvable);
        var rawFindings = HardwareProbe.BuildSmartFindings(hw, autoImprovable);
        var findings = MapFindingsToViews(rawFindings);

        TxtFindingsHeadline.Text = findings.Count == 0
            ? $"Sistem dengeli • Tarama: {hw.ScannedAt:HH:mm:ss} ({hw.ScanElapsedMs} ms)"
            : $"{findings.Count} akıllı bulgu • Tarama: {hw.ScannedAt:HH:mm:ss} ({hw.ScanElapsedMs} ms)";

        TxtCpuName.Text = hw.CpuName;
        TxtCpuCoreBadge.Text = ViewPresentationHelper.FormatReadableCpuBadge(hw);
        TxtCpuCoresLine.Text = $"{hw.PhysicalCores} fiziksel çekirdek • {hw.LogicalProcessors} izlek • {hw.TopologyLabel}";

        TxtGpuTopologyBadge.Text = hw.GpuTopologyBadge;
        if (hw.GpuDevices.Count > 0)
        {
            LstGpuDevices.ItemsSource = hw.GpuDevices.Select(g =>
            {
                string meta = !string.IsNullOrWhiteSpace(g.DriverVersion) ? $"v{g.DriverVersion}" : "—";
                if (g.VramGb > 0) meta += $" • {g.VramGb:0.#} GB";
                return new GpuCardItemView(g.Name, meta);
            }).ToList();
        }
        else
        {
            LstGpuDevices.ItemsSource = new[] { new GpuCardItemView("Grafik bağdaştırıcısı okunamadı", "—") };
        }

        TxtRamTotal.Text = hw.Memory.CapacityDisplay;
        TxtRamUsage.Text = hw.Memory.TotalGb > 0
            ? $"{hw.Memory.UsedGb:0.#} / {hw.Memory.TotalGb:0.#} GB (%{hw.Memory.UsedPercent})"
            : "Okunamadı";
        PbRamUsage.Value = Math.Clamp(hw.Memory.UsedPercent, 0, 100);
        PbRamUsage.Foreground = (Brush)FindResource(hw.Memory.UsedPercent >= 75 ? "StatusWarnFg" : "AccentBrush");
        TxtRamSpeedSlots.Text = hw.Memory.SpeedAndSlotSummary;

        TxtDiskInterface.Text = hw.StorageC.InterfaceType;
        TxtDiskModel.Text = hw.StorageC.ModelName;
        PbDiskUsage.Value = Math.Clamp(hw.StorageC.UsedPercent, 0, 100);
        PbDiskUsage.Foreground = (Brush)FindResource(hw.StorageC.UsedPercent >= 85 ? "StatusWarnFg" : "AccentBrush");
        TxtDiskSpace.Text = hw.StorageC.TotalGb > 0
            ? $"{hw.StorageC.FreeGb:0.#} / {hw.StorageC.TotalGb:0.#} GB boş (%{hw.StorageC.UsedPercent})"
            : "Okunamadı";

        TxtOsVersion.Text = hw.OsInfo.WindowsVersionLabel;
        TxtDeviceAndPower.Text = $"{hw.DeviceTypeLabel} • Güç: {hw.ActivePowerSchemeName}";
        TxtUptime.Text = $"Açık: {hw.OsInfo.UptimeFormatted}";

        TxtNetworkLine.Text = hw.Network.IsConnected
            ? $"{hw.Network.ConnectionType} • {hw.Network.LinkSpeedLabel}"
            : "Ağ bağlantısı yok";
        TxtDisplaysInline.Text = hw.Displays.Count > 0
            ? string.Join(" | ", hw.Displays.Select(d => $"{d.Width}x{d.Height}@{d.CurrentHz}Hz"))
            : "Ekran okunamadı";
        TxtStartupLine.Text = $"Başlangıç: {hw.StartupAppCount}";

        var (ready, total) = _session.GetSafeBaselineProgress();
        TxtOverviewBaseline.Text = Strings.BaselineProgressFormat(ready, total);
        PbOverviewBaseline.Value = total > 0 ? Math.Round(100.0 * ready / total, 1) : 100.0;

        if (findings.Count == 0)
        {
            BorderNoFindings.Visibility = Visibility.Visible;
            LstSmartFindings.Visibility = Visibility.Collapsed;
            LstSmartFindings.ItemsSource = null;
        }
        else
        {
            BorderNoFindings.Visibility = Visibility.Collapsed;
            LstSmartFindings.Visibility = Visibility.Visible;
            LstSmartFindings.ItemsSource = findings;
        }
    }

    private List<SmartFindingView> MapFindingsToViews(IReadOnlyList<SmartFindingRecord> records)
    {
        var warnFg = (Brush)FindResource("StatusWarnFg");
        var accentFg = (Brush)FindResource("AccentBrush");
        var list = new List<SmartFindingView>(records.Count);

        foreach (var r in records)
        {
            string glyph = r.Key switch
            {
                "display_underclocked" or "display_battery_60hz" or "display_mixed_hz" => "\uE7F4",
                "disk_full" or "disk_low_space" or "trim_disabled" => "\uEDA2",
                "uptime_over_5_days" or "hpet_forced" => "\uE777",
                "startup_heavy" => "\uE7B5",
                "ram_single_channel" or "ram_low_xmp" or "ram_high_idle" or "ram_16gb_apu_uma" => "\uEEA0",
                "pcie_link_width_drop" => "\uE7F8",
                "power_overlay_efficiency_lock" => "\uE945",
                "improvable_modules" => "\uE9E9",
                _ => "\uE946"
            };

            bool hasAction = !string.IsNullOrWhiteSpace(r.ActionKey);
            list.Add(new SmartFindingView(
                IconGlyph: glyph,
                IconColor: string.Equals(r.Severity, "Warn", StringComparison.OrdinalIgnoreCase) ? warnFg : accentFg,
                Title: r.Title,
                Detail: r.Detail,
                ActionLabel: r.ActionLabel,
                ActionKey: r.ActionKey,
                ActionVisibility: string.IsNullOrWhiteSpace(r.ActionLabel) ? Visibility.Collapsed : Visibility.Visible,
                CardCursor: hasAction ? Cursors.Hand : Cursors.Arrow));
        }

        return list;
    }

    private void BtnCopyReport_Click(object sender, RoutedEventArgs e) => CopyReportRequested?.Invoke();
    private void BtnExportReport_Click(object sender, RoutedEventArgs e) => ExportReportRequested?.Invoke();
    private void BtnRescan_Click(object sender, RoutedEventArgs e) => RescanRequested?.Invoke();

    private void BtnFindingAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string actionKey) return;
        e.Handled = true;
        FindingActionRequested?.Invoke(actionKey);
    }

    private void BorderFindingCard_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string actionKey && !string.IsNullOrWhiteSpace(actionKey))
            FindingActionRequested?.Invoke(actionKey);
    }
}
