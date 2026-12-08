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

namespace TrueTick;

public partial class MainWindow : Window
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly BackupManager _backupManager;
    private readonly OptimizationEngine _engine;
    private readonly DispatcherTimer _toastTimer;
    private readonly DispatcherTimer _recentAppliedTimer;
    private readonly List<string> _logLines = new();
    private readonly SemaphoreSlim _opLock = new(1, 1);
    private readonly Dictionary<ModuleTier, List<string>> _cachedTierOrder = new();

    private HardwareSnapshot? _hardware;
    private IReadOnlyList<OptimizationModuleStatus> _modules = Array.Empty<OptimizationModuleStatus>();
    private IReadOnlyList<string> _lastProofLines = Array.Empty<string>();
    private int _activeTab;
    private ModuleTier _activeTier = ModuleTier.Recommended;
    private string? _busyModuleId;
    private bool _isBusyRevert;
    private string? _recentlyAppliedModuleId;
    private bool _recentlyAppliedBulk;
    private string? _openDetailModuleId;

    private sealed record GpuCardItemView(
        string Name,
        string DriverMeta
    );

    private sealed record SmartFindingView(
        string IconGlyph,
        Brush IconColor,
        string Title,
        string Detail,
        string ActionLabel,
        string ActionKey,
        Visibility ActionVisibility,
        Cursor CardCursor
    );

    private sealed record ModuleCardView(
        string Id,
        string Title,
        string CategoryLabel,
        string ShortSummary,
        Brush CardBorderBrush,
        Brush LeftStripeBrush,
        double CardOpacity,
        string PackageLabelText,
        Visibility PackageLabelVisibility,
        Brush PackageLabelBrush,
        Visibility DriftBadgeVisibility,
        Visibility ApplyButtonVisibility,
        Visibility OptimalControlsVisibility,
        Visibility NotApplicableVisibility,
        bool CanApply,
        bool CanRevert,
        string ApplyButtonText,
        string OptimalStatusText,
        string RevertButtonText
    );

    private sealed record BackupRowView(
        string FilePath,
        string FileName,
        string ReadableModules,
        string SubtleSubtitle,
        string MetaText
    );

    public MainWindow()
    {
        InitializeComponent();
        TxtAppVersion.Text = AppInfo.DisplayVersion;

        _backupManager = new BackupManager();
        _engine = new OptimizationEngine(_backupManager);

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
            _recentlyAppliedModuleId = null;
            _recentlyAppliedBulk = false;
            if (_modules.Count > 0)
                RenderModulesSummaryAndList(_modules);
        };

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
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

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        UpdateRoleIndicator();
        SelectTab(0);
        SelectTier(ModuleTier.Recommended);
        Activate();
        await RunFullRefreshAsync("Başlangıç taraması");
    }

    private void UpdateRoleIndicator()
    {
        bool isAdmin = OptimizationEngine.IsAdministrator();
        BadgeTopAdmin.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        BtnTopAdminPill.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SelectTab(int index)
    {
        _activeTab = index;
        PanelOverview.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        PanelOptimizations.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        PanelBackups.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;

        ApplyTopTabStyle(BtnTabOverview, index == 0);
        ApplyTopTabStyle(BtnTabOptimizations, index == 1);
        ApplyTopTabStyle(BtnTabBackups, index == 2);

        if (index == 2)
            RefreshBackups();
    }

    private void ApplyTopTabStyle(Button btn, bool active)
    {
        btn.Foreground = (Brush)FindResource(active ? "TextPrimary" : "TextSecondary");
        btn.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        btn.BorderBrush = active ? (Brush)FindResource("AccentBrush") : Brushes.Transparent;
    }

    private void SelectTier(ModuleTier tier)
    {
        _activeTier = tier;
        ApplyTierPillStyle(BtnTierRecommended, tier == ModuleTier.Recommended);
        ApplyTierPillStyle(BtnTierOptional, tier == ModuleTier.Optional);
        ApplyTierPillStyle(BtnTierMaintenance, tier == ModuleTier.Maintenance);
        TxtTierGuidance.Text = tier switch
        {
            ModuleTier.Recommended => "Kişisel deneyimi bozmayan güvenli temel; 'Önerilenleri Uygula' yalnızca bu cihaz için pakete dahil edilen ayarları uygular.",
            ModuleTier.Optional => "Kullanım alışkanlığına bağlı ayarlar; uygulamadan önce ⓘ ile kişisel ayarlara etkisini inceleyin.",
            _ => "Eski bozuk ayar onarımı ve oyun önbelleklerine dokunmayan güvenli geçici dosya temizliği."
        };
        RenderActiveTierModules();
    }

    private void ApplyTierPillStyle(Button btn, bool active)
    {
        if (active)
        {
            btn.Background = (Brush)FindResource("AccentSubtleBg");
            btn.BorderBrush = (Brush)FindResource("AccentBrush");
            btn.Foreground = (Brush)FindResource("AccentBrush");
        }
        else
        {
            btn.Background = (Brush)FindResource("BgSurface");
            btn.BorderBrush = (Brush)FindResource("BorderSubtle");
            btn.Foreground = (Brush)FindResource("TextSecondary");
        }
    }

    private void AppendLog(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        _logLines.Add(line);
        if (_logLines.Count > 300)
            _logLines.RemoveAt(0);

        TxtLogConsole.Text = string.Join(Environment.NewLine, _logLines);
        TxtLogConsole.ScrollToEnd();
        TxtStatusLogLabel.Text = $"Günlük ({_logLines.Count})";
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
            ShowToast(res.Message + " Üst çubuktan 'Yönetici Aç' kullanın.", isError: false, isWarning: true);
        else if (res.Success)
            ShowToast(res.Message, isError: false);
        else
            ShowToast(res.Message, isError: true);

        if (res.ProofSummaryLines is not null && res.ProofSummaryLines.Count > 0)
        {
            _lastProofLines = res.ProofSummaryLines;
            TxtProofTitle.Text = $"Uygulama Kanıtı (Öncesi → Sonrası • {_lastProofLines.Count} değişiklik)";
            LstProofLines.ItemsSource = _lastProofLines;
            BtnShowProofLink.Visibility = Visibility.Visible;
        }
    }

    private async Task RunFullRefreshAsync(string trigger, bool recomputeSortOrder = true)
    {
        if (!await _opLock.WaitAsync(0))
            return;

        try
        {
            await RunFullRefreshCoreAsync(trigger, recomputeSortOrder);
        }
        finally
        {
            _opLock.Release();
        }
    }

    private async Task RunFullRefreshCoreAsync(string trigger, bool recomputeSortOrder = true)
    {
        BtnRescan.IsEnabled = false;
        TxtRescanLabel.Text = "Taranıyor...";
        var sw = Stopwatch.StartNew();

        try
        {
            var (hw, mods) = await Task.Run(() =>
            {
                var snap = HardwareProbe.Probe();
                var inspected = _engine.InspectAll(snap);
                return (snap, inspected);
            });
            sw.Stop();

            _hardware = hw;
            _modules = mods;

            if (recomputeSortOrder || _cachedTierOrder.Count == 0)
                RebuildCachedTierOrder(mods);

            RenderOverview(hw, mods);
            RenderModulesSummaryAndList(mods);
            RenderBottomStatusBar(mods);
            RefreshBackups();

            if (!string.IsNullOrWhiteSpace(_openDetailModuleId) && DetailModalOverlay.Visibility == Visibility.Visible)
                PopulateDetailModal(_openDetailModuleId);

            AppendLog($"{trigger} tamamlandı ({sw.ElapsedMilliseconds} ms) • {mods.Count} modül denetlendi.");
        }
        finally
        {
            TxtRescanLabel.Text = "Sistemi Tara";
            BtnRescan.IsEnabled = true;
        }
    }

    internal static (int Ready, int Total) CalculateSafeBaselineProgress(IReadOnlyList<OptimizationModuleStatus> mods) =>
        OptimizationEngine.CalculateSafeBaselineProgress(mods);

    internal static List<OptimizationModuleStatus> OrderTierModulesForScan(IEnumerable<OptimizationModuleStatus> tierModules) =>
        OptimizationEngine.OrderTierModulesForScan(tierModules);

    internal static bool RequiresRebootForModule(string moduleId) =>
        OptimizationEngine.RequiresRebootForModule(moduleId);

    internal static string BuildRecommendedApplyToolTip(IReadOnlyList<OptimizationModuleStatus> mods) =>
        OptimizationEngine.BuildRecommendedApplyToolTip(mods);

    private void RebuildCachedTierOrder(IReadOnlyList<OptimizationModuleStatus> mods)
    {
        _cachedTierOrder.Clear();
        foreach (var tier in new[] { ModuleTier.Recommended, ModuleTier.Optional, ModuleTier.Maintenance })
        {
            var ordered = OrderTierModulesForScan(mods.Where(m => m.Tier == tier));
            _cachedTierOrder[tier] = ordered.Select(m => m.Id).ToList();
        }
    }

    private void UpdateBaselineProgressBars(IReadOnlyList<OptimizationModuleStatus> mods)
    {
        var (ready, total) = CalculateSafeBaselineProgress(mods);
        string label = $"Güvenli Temel: {ready} / {total} Hazır";
        double pct = total > 0 ? Math.Round(100.0 * ready / total, 1) : 100.0;

        TxtOverviewBaseline.Text = label;
        PbOverviewBaseline.Value = pct;
        TxtOptBaseline.Text = label;
        PbOptBaseline.Value = pct;
    }

    private void ShowPostActionBar(int appliedCount, bool requiresReboot)
    {
        string summary = requiresReboot
            ? $"{appliedCount} ayar uygulandı • Tam etki için yeniden başlatma gerekiyor"
            : $"{appliedCount} ayar uygulandı • Değişiklik hemen etkinleşti";
        TxtPostActionSummary.Text = summary;
        BtnPostActionRestart.Visibility = requiresReboot ? Visibility.Visible : Visibility.Collapsed;
        PanelPostActionBar.Visibility = Visibility.Visible;
    }

    private void TriggerRecentAppliedFeedback(string? moduleId, bool isBulk)
    {
        _recentlyAppliedModuleId = moduleId;
        _recentlyAppliedBulk = isBulk;
        _recentAppliedTimer.Stop();
        _recentAppliedTimer.Start();
    }

    private void RenderBottomStatusBar(IReadOnlyList<OptimizationModuleStatus> mods)
    {
        var (ready, total) = CalculateSafeBaselineProgress(mods);
        TxtStatusSummary.Text = $"Güvenli Temel: {ready} / {total} hazır • Detay ve kişisel etki için ⓘ simgesine tıkla";

        var drifted = mods.Where(m => m.IsDrifted && m.Tier != ModuleTier.Maintenance).ToList();
        if (drifted.Count > 0)
        {
            TxtStatusDriftLabel.Text = $"{drifted.Count} ayar sürüklenmiş";
            BtnStatusRepairDrift.IsEnabled = _busyModuleId is null;
            PanelStatusDrift.Visibility = Visibility.Visible;
        }
        else
        {
            PanelStatusDrift.Visibility = Visibility.Collapsed;
        }
    }

    private static string FormatReadableCpuBadge(HardwareSnapshot hw)
    {
        if (hw.IsHetero && hw.PerformanceLogicalCount > 0 && hw.EfficiencyLogicalCount > 0)
        {
            // Estimate physical P/E split when logical > physical (SMT on P-cores), or display exact P+E count cleanly
            int pCount = hw.PhysicalCores > 0 && hw.LogicalProcessors > hw.PhysicalCores
                ? Math.Max(1, hw.LogicalProcessors - hw.PhysicalCores)
                : hw.PerformanceLogicalCount;
            int eCount = Math.Max(1, hw.PhysicalCores - pCount);
            if (pCount > 0 && eCount > 0 && pCount + eCount == hw.PhysicalCores)
                return $"{pCount} P-Core + {eCount} E-Core";
            return $"{hw.PhysicalCores} çekirdek / {hw.LogicalProcessors} izlek";
        }
        return $"{hw.PhysicalCores} çekirdek / {hw.LogicalProcessors} izlek";
    }

    private void RenderOverview(HardwareSnapshot hw, IReadOnlyList<OptimizationModuleStatus> mods)
    {
        int autoImprovable = mods.Count(m => m.Tier == ModuleTier.Recommended && m.AutoRecommended && m.State == ModuleState.Improvable);
        var rawFindings = HardwareProbe.BuildSmartFindings(hw, autoImprovable);
        var findings = MapFindingsToViews(rawFindings);

        TxtFindingsHeadline.Text = findings.Count == 0
            ? $"Sistem dengeli • Tarama: {hw.ScannedAt:HH:mm:ss} ({hw.ScanElapsedMs} ms)"
            : $"{findings.Count} akıllı bulgu • Tarama: {hw.ScannedAt:HH:mm:ss} ({hw.ScanElapsedMs} ms)";

        TxtCpuName.Text = hw.CpuName;
        TxtCpuCoreBadge.Text = FormatReadableCpuBadge(hw);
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

        UpdateBaselineProgressBars(mods);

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

    private void RenderModulesSummaryAndList(IReadOnlyList<OptimizationModuleStatus> mods)
    {
        int recCount = mods.Count(m => m.Tier == ModuleTier.Recommended);
        int optCount = mods.Count(m => m.Tier == ModuleTier.Optional);
        int mntCount = mods.Count(m => m.Tier == ModuleTier.Maintenance);

        BtnTierRecommended.Content = $"Önerilen ({recCount})";
        BtnTierOptional.Content = $"İsteğe Bağlı ({optCount})";
        BtnTierMaintenance.Content = $"Bakım ({mntCount})";

        UpdateBaselineProgressBars(mods);

        int autoImprovable = mods.Count(m => m.Tier == ModuleTier.Recommended && m.AutoRecommended && m.State == ModuleState.Improvable);
        BtnApplyRecommended.IsEnabled = autoImprovable > 0 && _busyModuleId is null;
        BtnApplyRecommended.ToolTip = BuildRecommendedApplyToolTip(mods);

        if (string.Equals(_busyModuleId, "__bulk__", StringComparison.Ordinal))
            TxtApplyRecLabel.Text = "Uygulanıyor...";
        else if (_recentlyAppliedBulk)
            TxtApplyRecLabel.Text = "Uygulandı ✓";
        else
            TxtApplyRecLabel.Text = autoImprovable > 0 ? $"Önerilenleri Uygula ({autoImprovable})" : "Tüm Öneriler Aktif";

        RenderActiveTierModules();
    }

    private void RenderActiveTierModules()
    {
        var borderSubtle = (Brush)FindResource("BorderSubtle");
        var borderAccent = (Brush)FindResource("AccentSubtleBorder");
        var accentBrush = (Brush)FindResource("AccentBrush");
        var manualStripeBrush = (Brush)FindResource("ManualStripeBrush");
        bool anyBusy = _busyModuleId is not null;

        var tierMods = _modules.Where(m => m.Tier == _activeTier).ToList();
        if (_cachedTierOrder.TryGetValue(_activeTier, out var orderList) && orderList.Count > 0)
        {
            var rankMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < orderList.Count; i++)
                rankMap[orderList[i]] = i;

            tierMods = tierMods
                .OrderBy(m => rankMap.TryGetValue(m.Id, out int r) ? r : int.MaxValue)
                .ToList();
        }
        else
        {
            tierMods = OrderTierModulesForScan(tierMods);
        }

        var filtered = tierMods.Select(m =>
        {
            bool isThisBusy = string.Equals(_busyModuleId, m.Id, StringComparison.Ordinal);
            bool isRecentlyApplied = string.Equals(_recentlyAppliedModuleId, m.Id, StringComparison.Ordinal);
            bool isApplicable = m.State != ModuleState.NotApplicable;

            bool canApply = !anyBusy && isApplicable && m.State == ModuleState.Improvable;
            bool canRevert = !anyBusy && isApplicable && (
                m.Tier == ModuleTier.Maintenance
                    ? m.HasBackup
                    : (m.State == ModuleState.Optimal || m.HasBackup));

            string applyLabel = isThisBusy && !_isBusyRevert
                ? "Uygulanıyor..."
                : (isRecentlyApplied ? "Uygulandı ✓" : (m.Tier == ModuleTier.Maintenance ? "Çalıştır" : "Uygula"));

            string optimalText = isRecentlyApplied ? "Uygulandı ✓" : "✓ Aktif";

            // 3 clean visual weights: Pakette (3 px mint), Manuel (3 px amber), Optimal/Gerekmez (no stripe, ~0.62 opacity)
            Brush leftStripe = Brushes.Transparent;
            string packageText = string.Empty;
            Visibility packageVis = Visibility.Collapsed;
            Brush packageBrush = accentBrush;

            if (m.Tier == ModuleTier.Recommended && m.State == ModuleState.Improvable)
            {
                if (m.AutoRecommended)
                {
                    leftStripe = accentBrush;
                    packageText = "Pakette";
                    packageVis = Visibility.Visible;
                    packageBrush = accentBrush;
                }
                else
                {
                    leftStripe = manualStripeBrush;
                    packageText = "Manuel";
                    packageVis = Visibility.Visible;
                    packageBrush = manualStripeBrush;
                }
            }

            double cardOpacity = (m.State == ModuleState.Optimal || m.State == ModuleState.NotApplicable) ? 0.62 : 1.0;

            return new ModuleCardView(
                Id: m.Id,
                Title: m.Title,
                CategoryLabel: m.Category,
                ShortSummary: m.ShortSummary,
                CardBorderBrush: m.State == ModuleState.Optimal ? borderAccent : borderSubtle,
                LeftStripeBrush: leftStripe,
                CardOpacity: cardOpacity,
                PackageLabelText: packageText,
                PackageLabelVisibility: packageVis,
                PackageLabelBrush: packageBrush,
                DriftBadgeVisibility: m.IsDrifted ? Visibility.Visible : Visibility.Collapsed,
                ApplyButtonVisibility: m.State == ModuleState.Improvable ? Visibility.Visible : Visibility.Collapsed,
                OptimalControlsVisibility: m.State == ModuleState.Optimal ? Visibility.Visible : Visibility.Collapsed,
                NotApplicableVisibility: m.State == ModuleState.NotApplicable ? Visibility.Visible : Visibility.Collapsed,
                CanApply: canApply,
                CanRevert: canRevert,
                ApplyButtonText: applyLabel,
                OptimalStatusText: optimalText,
                RevertButtonText: isThisBusy && _isBusyRevert ? "Geri..." : "Geri Al");
        }).ToList();

        LstActiveTierModules.ItemsSource = filtered;
    }

    private static (string Header, string Body, bool IsAmberTone) BuildPersonalImpactGuidance(OptimizationModuleStatus m)
    {
        if (m.State == ModuleState.NotApplicable)
        {
            return ("Bu cihazda gerekmez",
                "Donanım veya sürücü yapılandırmanız bu ayara ihtiyaç duymadığı için otomatik ve tekil uygulama kapalı tutulur.",
                false);
        }

        if (m.Tier == ModuleTier.Recommended)
        {
            if (m.AutoRecommended)
            {
                string extra = m.Id switch
                {
                    OptimizationEngine.ModAudioPureStereo => "Kişisel ayarlara etkisi: Kulaklığınızda özel EQ veya sanal surround yazılımı kullanıyorsanız bu ayar yazılımsal efektleri devre dışı bırakabilir; aksi hâlde doğrudan düşük gecikmeli saf stereo sağlar.",
                    OptimizationEngine.ModMouseRawPrecision => "Kişisel ayarlara etkisi: Masaüstünde Windows fare ivmesi (işaretçi hassasiyetini artır) kapanır; oyunlarda tutarlı nişan alma için güvenli temeldir.",
                    _ => "Kişisel ayarlara etkisi: Oyun içi grafik kalitesini veya günlük kişisel tercihleri bozmaz; bu cihaz için güvenli temel pakete dahil edilmiştir ve tek tıkla geri alınır."
                };
                return ("Bu cihazda: Pakette (Önerilenlere dahil)", extra, false);
            }

            string manualReason = m.Id switch
            {
                OptimizationEngine.ModHybridGpuRouting => "Bu cihaz masaüstü olduğu için monitör doğrudan harici ekran kartına bağlıdır; arka plan uygulamalarını işlemci dahili grafiğine yönlendirmek ek kopyalama yükü yaratabileceğinden paketten çıkarıldı.",
                OptimizationEngine.ModAudioPureStereo => "Sistemde ses efekt/EQ yazılımı tespit edildiği için kişisel kulaklık profilinizin bozulmaması adına paketten çıkarıldı; isterseniz tekil uygulayabilirsiniz.",
                OptimizationEngine.ModGameModeDvr => "Çift CCD Ryzen X3D çekirdek parkı Game Bar entegrasyonuna bağlı olduğundan otomatik paketten çıkarıldı.",
                OptimizationEngine.ModGpuPresentationHygiene => "Harici GPU VRAM kapasitesi eşik altında veya yalnızca dahili grafik bulunduğundan otomatik paketten çıkarıldı.",
                _ => "Donanım veya yazılım uyumluluğu nedeniyle otomatik pakete dahil edilmedi; aşağıdaki uyarıyı dikkate alarak isterseniz tekil uygulayabilirsiniz."
            };
            return ("Bu cihazda: Manuel (Pakette değil)", manualReason, true);
        }

        if (m.Tier == ModuleTier.Optional)
        {
            string body = !string.IsNullOrWhiteSpace(m.TradeoffNote)
                ? m.TradeoffNote
                : "Kullanım alışkanlığına bağlı uzman ayarıdır; otomatik pakete asla girmez.";
            return ("İsteğe Bağlı — Kişisel kullanım tercihine bağlı", body, true);
        }

        string maintBody = !string.IsNullOrWhiteSpace(m.TradeoffNote)
            ? m.TradeoffNote
            : "Tek seferlik bakım aracıdır; otomatik önerilenler paketine dahil edilmez.";
        return ("Bakım Aracı", maintBody, true);
    }

    private void PopulateDetailModal(string moduleId)
    {
        var m = _modules.FirstOrDefault(x => string.Equals(x.Id, moduleId, StringComparison.OrdinalIgnoreCase));
        if (m is null) return;

        _openDetailModuleId = m.Id;
        TxtDetailIcon.Text = m.IconGlyph;
        TxtDetailTitle.Text = m.Title;
        TxtDetailState.Text = m.State == ModuleState.Optimal
            ? StateLabels.Aktif
            : (m.State == ModuleState.NotApplicable
                ? StateLabels.Gerekmez
                : (m.Tier == ModuleTier.Recommended && !m.AutoRecommended ? StateLabels.Manuel : m.StateLabel));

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
            ModuleTier.Recommended => m.AutoRecommended ? "Önerilen (Pakette)" : "Önerilen (Manuel)",
            ModuleTier.Optional => "İsteğe Bağlı",
            _ => "Bakım"
        };
        TxtDetailMeta.Text = $"{tierLabel} • {m.Category} • {(m.RequiresAdmin ? "Yönetici gerekir" : "Standart kullanıcı")}";

        // 1. Ne değiştirir?
        TxtDetailWhatItDoes.Text = m.ShortSummary;

        // 2. Kişisel ayarlara etkisi / Neden burada?
        var (guidanceHeader, guidanceBody, isAmber) = BuildPersonalImpactGuidance(m);
        if (!isAmber)
        {
            BorderDetailGuidance.Background = (Brush)FindResource("AccentSubtleBg");
            BorderDetailGuidance.BorderBrush = (Brush)FindResource("AccentSubtleBorder");
            TxtDetailGuidanceHeader.Foreground = (Brush)FindResource("AccentBrush");
        }
        else
        {
            BorderDetailGuidance.Background = (Brush)FindResource("StatusWarnBg");
            BorderDetailGuidance.BorderBrush = (Brush)FindResource("StatusWarnBorder");
            TxtDetailGuidanceHeader.Foreground = (Brush)FindResource("StatusWarnFg");
        }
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

        // 3. Teknik Detaylar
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

        bool anyBusy = _busyModuleId is not null;
        bool isApplicable = m.State != ModuleState.NotApplicable;
        BtnDetailApply.Content = m.Tier == ModuleTier.Maintenance ? "Çalıştır" : "Uygula";
        BtnDetailApply.IsEnabled = !anyBusy && isApplicable && m.State == ModuleState.Improvable;
        // Keep Revert enabled whenever a backup exists even if module drifted to Improvable
        BtnDetailRevert.IsEnabled = !anyBusy && isApplicable && (
            m.Tier == ModuleTier.Maintenance ? m.HasBackup : (m.State == ModuleState.Optimal || m.HasBackup));

        DetailModalOverlay.Visibility = Visibility.Visible;
    }

    private void RefreshBackups()
    {
        TxtBackupsPath.Text = _backupManager.BackupsDirectory;
        var list = _backupManager.ListBackups()
            .Select(b => new BackupRowView(
                FilePath: b.FilePath,
                FileName: b.FileName,
                ReadableModules: string.IsNullOrWhiteSpace(b.ModulesSummary) ? b.ModuleTitle : b.ModulesSummary,
                SubtleSubtitle: b.ModuleId is "recommended_bundle" or "profile_bundle" or "drift_repair_bundle"
                    ? $"{b.ModuleTitle} • {b.FileName}"
                    : b.FileName,
                MetaText: $"{b.ItemCount} kayıt • {b.CreatedAt:dd.MM.yyyy HH:mm}"))
            .ToList();

        LstBackups.ItemsSource = list;
        TxtBackupsEmpty.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        BtnRestoreSelected.IsEnabled = list.Count > 0;
        BtnRestoreAll.IsEnabled = list.Count > 0;

        if (list.Count == 0)
        {
            LstBackupDiff.ItemsSource = null;
            TxtBackupDiffHeader.Text = "Yedek Önizlemesi (Kayıtlı yedek yok)";
        }
    }

    private void LstBackups_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LstBackups.SelectedItem is not BackupRowView selected)
        {
            LstBackupDiff.ItemsSource = null;
            TxtBackupDiffHeader.Text = "Yedek Önizlemesi (Listeden bir yedek seçin)";
            return;
        }

        var diffs = _backupManager.InspectBackupDiff(selected.FilePath);
        LstBackupDiff.ItemsSource = diffs;
        TxtBackupDiffHeader.Text = $"Yedek Önizlemesi: {selected.ReadableModules} ({diffs.Count} kayıt)";
    }

    private async Task RunExclusiveMutationAsync(string busyKey, bool isRevert, Func<Task> action, string refreshTrigger)
    {
        if (!await _opLock.WaitAsync(0))
        {
            ShowToast("Başka bir işlem sürüyor, lütfen bekleyin.", isError: false);
            return;
        }

        try
        {
            _busyModuleId = busyKey;
            _isBusyRevert = isRevert;
            RenderModulesSummaryAndList(_modules);
            RenderBottomStatusBar(_modules);

            await action();
        }
        finally
        {
            _busyModuleId = null;
            _isBusyRevert = false;
            try
            {
                await RunFullRefreshCoreAsync(refreshTrigger, recomputeSortOrder: false);
            }
            finally
            {
                _opLock.Release();
            }
        }
    }

    // ---- Event Handlers ----

    private void BtnMinimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

    private void BtnTabOverview_Click(object sender, RoutedEventArgs e) => SelectTab(0);
    private void BtnTabOptimizations_Click(object sender, RoutedEventArgs e) => SelectTab(1);
    private void BtnTabBackups_Click(object sender, RoutedEventArgs e) => SelectTab(2);

    private void BtnTierRecommended_Click(object sender, RoutedEventArgs e) => SelectTier(ModuleTier.Recommended);
    private void BtnTierOptional_Click(object sender, RoutedEventArgs e) => SelectTier(ModuleTier.Optional);
    private void BtnTierMaintenance_Click(object sender, RoutedEventArgs e) => SelectTier(ModuleTier.Maintenance);

    private void BtnProfileMenu_Click(object sender, RoutedEventArgs e)
    {
        if (BtnProfileMenu.ContextMenu is not null)
        {
            BtnProfileMenu.ContextMenu.PlacementTarget = BtnProfileMenu;
            BtnProfileMenu.ContextMenu.IsOpen = true;
        }
    }

    private void BtnModuleInfo_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string moduleId)
            PopulateDetailModal(moduleId);
    }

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

    private void BtnToggleLogOverlay_Click(object sender, RoutedEventArgs e)
    {
        LogModalOverlay.Visibility = LogModalOverlay.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        if (LogModalOverlay.Visibility == Visibility.Visible)
            TxtLogConsole.ScrollToEnd();
    }

    private void BtnCloseLogModal_Click(object sender, RoutedEventArgs e) => LogModalOverlay.Visibility = Visibility.Collapsed;
    private void LogModalBackdrop_MouseDown(object sender, MouseButtonEventArgs e) => LogModalOverlay.Visibility = Visibility.Collapsed;

    private void BtnShowProofLink_Click(object sender, RoutedEventArgs e) => ProofModalOverlay.Visibility = Visibility.Visible;
    private void BtnCloseProofModal_Click(object sender, RoutedEventArgs e) => ProofModalOverlay.Visibility = Visibility.Collapsed;
    private void ProofModalBackdrop_MouseDown(object sender, MouseButtonEventArgs e) => ProofModalOverlay.Visibility = Visibility.Collapsed;

    private void ModalContent_MouseDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private async void BtnApplyModule_Click(object sender, RoutedEventArgs e)
    {
        if (_hardware is null || sender is not Button btn || btn.Tag is not string moduleId) return;
        await ApplySingleModuleAsync(moduleId);
    }

    private async void BtnRevertModule_Click(object sender, RoutedEventArgs e)
    {
        if (_hardware is null || sender is not Button btn || btn.Tag is not string moduleId) return;
        await RevertSingleModuleAsync(moduleId);
    }

    private async void BtnDetailApply_Click(object sender, RoutedEventArgs e)
    {
        if (_hardware is null || string.IsNullOrWhiteSpace(_openDetailModuleId)) return;
        await ApplySingleModuleAsync(_openDetailModuleId);
    }

    private async void BtnDetailRevert_Click(object sender, RoutedEventArgs e)
    {
        if (_hardware is null || string.IsNullOrWhiteSpace(_openDetailModuleId)) return;
        await RevertSingleModuleAsync(_openDetailModuleId);
    }

    private async Task ApplySingleModuleAsync(string moduleId)
    {
        if (_hardware is null) return;
        await RunExclusiveMutationAsync(moduleId, isRevert: false, async () =>
        {
            var sw = Stopwatch.StartNew();
            OperationResult res = await Task.Run(() => _engine.Apply(moduleId, _hardware));
            sw.Stop();

            if (!string.IsNullOrWhiteSpace(res.RestorePointNote))
                AppendLog($"  [Geri Yükleme Noktası] {res.RestorePointNote}");
            AppendLog($"Uygula [{moduleId}] ({sw.ElapsedMilliseconds} ms): {res.Message}");
            HandleOperationFeedback(res);

            if (res.Success)
            {
                TriggerRecentAppliedFeedback(moduleId, isBulk: false);
                ShowPostActionBar(1, RequiresRebootForModule(moduleId));
            }
        }, "Doğrulama okuması");
    }

    private async Task RevertSingleModuleAsync(string moduleId)
    {
        if (_hardware is null) return;
        await RunExclusiveMutationAsync(moduleId, isRevert: true, async () =>
        {
            var sw = Stopwatch.StartNew();
            OperationResult res = await Task.Run(() => _engine.Revert(moduleId, _hardware));
            sw.Stop();

            AppendLog($"Geri Al [{moduleId}] ({sw.ElapsedMilliseconds} ms): {res.Message}");
            HandleOperationFeedback(res);
        }, "Doğrulama okuması");
    }

    private async void BtnApplyRecommended_Click(object sender, RoutedEventArgs e)
    {
        if (_hardware is null) return;
        var pendingIds = _modules
            .Where(m => m.Tier == ModuleTier.Recommended && m.AutoRecommended && m.State == ModuleState.Improvable)
            .Select(m => m.Id)
            .ToList();

        await RunExclusiveMutationAsync("__bulk__", isRevert: false, async () =>
        {
            TxtApplyRecLabel.Text = "Uygulanıyor...";
            var sw = Stopwatch.StartNew();
            OperationResult res = await Task.Run(() => _engine.ApplyRecommended(_hardware));
            sw.Stop();

            if (!string.IsNullOrWhiteSpace(res.RestorePointNote))
                AppendLog($"  [Geri Yükleme Noktası] {res.RestorePointNote}");
            AppendLog($"Önerilenleri Uygula ({sw.ElapsedMilliseconds} ms): {res.Message}");
            HandleOperationFeedback(res);

            if (res.Success && pendingIds.Count > 0)
            {
                int appliedCount = res.ProofSummaryLines is { Count: > 0 } ? res.ProofSummaryLines.Count : pendingIds.Count;
                bool needsReboot = pendingIds.Any(RequiresRebootForModule);
                TriggerRecentAppliedFeedback(null, isBulk: true);
                ShowPostActionBar(appliedCount, needsReboot);
            }
        }, "Toplu doğrulama");
    }

    private async void BtnRepairDrift_Click(object sender, RoutedEventArgs e)
    {
        if (_hardware is null) return;
        await RunExclusiveMutationAsync("__drift__", isRevert: false, async () =>
        {
            var sw = Stopwatch.StartNew();
            OperationResult res = await Task.Run(() => _engine.RepairDriftedModules(_hardware, _modules));
            sw.Stop();

            AppendLog($"Drift Onarımı ({sw.ElapsedMilliseconds} ms): {res.Message}");
            HandleOperationFeedback(res);
        }, "Drift doğrulaması");
    }

    private void BtnExportProfile_Click(object sender, RoutedEventArgs e)
    {
        var selectedIds = _modules
            .Where(m => m.Tier != ModuleTier.Maintenance && (m.State == ModuleState.Optimal || (m.Tier == ModuleTier.Recommended && m.AutoRecommended)))
            .Select(m => m.Id)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (selectedIds.Count == 0)
        {
            ShowToast("Dışa aktarılacak modül bulunamadı.", isError: true);
            return;
        }

        var dlg = new SaveFileDialog
        {
            Title = "TrueTick Profilini Dışa Aktar",
            Filter = "TrueTick Profili (*.truetick.json)|*.truetick.json|JSON Dosyası (*.json)|*.json",
            FileName = $"TrueTick_Profil_{DateTime.Now:yyyyMMdd}.truetick.json"
        };

        if (dlg.ShowDialog(this) == true)
        {
            try
            {
                var profile = ProfileManager.CreateFromModules(selectedIds, Path.GetFileNameWithoutExtension(dlg.FileName));
                ProfileManager.ExportToFile(dlg.FileName, profile);
                AppendLog($"Profil dışa aktarıldı ({selectedIds.Count} modül): {Path.GetFileName(dlg.FileName)}");
                ShowToast($"Profil kaydedildi ({selectedIds.Count} modül).");
            }
            catch (Exception ex)
            {
                ShowToast($"Profil dışa aktarılamadı: {ex.Message}", isError: true);
            }
        }
    }

    private async void BtnImportProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_hardware is null) return;

        var dlg = new OpenFileDialog
        {
            Title = "TrueTick Profili İçe Aktar",
            Filter = "TrueTick Profili (*.truetick.json)|*.truetick.json|JSON Dosyası (*.json)|*.json"
        };

        if (dlg.ShowDialog(this) != true) return;

        if (!ProfileManager.TryImportFromFile(dlg.FileName, _engine.RegisteredModuleIds, out var profile, out string err) || profile is null)
        {
            ShowToast($"Geçersiz profil: {err}", isError: true);
            AppendLog($"Profil içe aktarma reddedildi: {err}");
            return;
        }

        await RunExclusiveMutationAsync("__profile__", isRevert: false, async () =>
        {
            var sw = Stopwatch.StartNew();
            OperationResult res = await Task.Run(() => _engine.ApplyProfile(profile, _hardware));
            sw.Stop();

            AppendLog($"Profil Uygula [{profile.ProfileName}] ({sw.ElapsedMilliseconds} ms): {res.Message}");
            HandleOperationFeedback(res);
        }, "Profil sonrası doğrulama");
    }

    private async void BtnRestoreSelected_Click(object sender, RoutedEventArgs e)
    {
        if (LstBackups.SelectedItem is not BackupRowView selected)
        {
            ShowToast("Önce listeden bir yedek seçin.", isError: true);
            return;
        }

        await RunExclusiveMutationAsync("__restore__", isRevert: true, async () =>
        {
            var sw = Stopwatch.StartNew();
            var res = await Task.Run(() => _backupManager.RestoreBackupFile(selected.FilePath, OptimizationEngine.IsAdministrator()));
            sw.Stop();

            AppendLog($"Yedek Geri Yükle [{selected.ReadableModules}] ({sw.ElapsedMilliseconds} ms): {res.Message}");
            HandleOperationFeedback(res);
        }, "Yedek sonrası doğrulama");
    }

    private async void BtnRestoreAll_Click(object sender, RoutedEventArgs e)
    {
        await RunExclusiveMutationAsync("__restore_all__", isRevert: true, async () =>
        {
            var sw = Stopwatch.StartNew();
            var res = await Task.Run(() => _backupManager.RestoreAll(OptimizationEngine.IsAdministrator()));
            sw.Stop();

            AppendLog($"Tümünü Eski Haline Döndür ({sw.ElapsedMilliseconds} ms): {res.Message}");
            HandleOperationFeedback(res);
        }, "Toplu geri alma doğrulaması");
    }

    private void ExecuteFindingAction(string? actionKey)
    {
        if (string.IsNullOrWhiteSpace(actionKey)) return;

        switch (actionKey)
        {
            case "open_display":
                TryLaunchUri("ms-settings:display", "Windows Ekran Ayarları açıldı.");
                break;
            case "open_storage":
                TryLaunchUri("ms-settings:storage", "Windows Depolama Ayarları açıldı.");
                break;
            case "open_startup":
                TryLaunchUri("ms-settings:startupapps", "Windows Başlangıç Uygulamaları açıldı.");
                break;
            case "go_optimizations":
                SelectTab(1);
                SelectTier(ModuleTier.Recommended);
                break;
        }
    }

    private void BtnFindingAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string actionKey) return;
        e.Handled = true;
        ExecuteFindingAction(actionKey);
    }

    private void BorderFindingCard_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string actionKey && !string.IsNullOrWhiteSpace(actionKey))
            ExecuteFindingAction(actionKey);
    }

    private void BtnClosePostActionBar_Click(object sender, RoutedEventArgs e)
    {
        PanelPostActionBar.Visibility = Visibility.Collapsed;
    }

    internal static (string FileName, string Arguments) BuildSafeRestartCommand(int delaySeconds = 5)
    {
        int safeDelay = Math.Clamp(delaySeconds, 5, 60);
        return ("shutdown", $"/r /t {safeDelay} /c \"TrueTick sistem değişiklikleri için yeniden başlatılıyor.\"");
    }

    internal static (string FileName, string Arguments) BuildAbortRestartCommand()
        => ("shutdown", "/a");

    private void BtnPostActionRestart_Click(object sender, RoutedEventArgs e)
    {
        bool confirmed = ThemedDialog.ShowConfirm(
            this,
            "TrueTick — Yeniden Başlatma Onayı",
            "Uygulanan sistem değişikliklerinin tam etkinleşmesi için bilgisayar 5 saniye içinde yeniden başlatılacak.\n\nAçık çalışmalarınızı kaydettiğinizden emin misiniz?",
            confirmText: "Yeniden Başlat (5 sn)",
            cancelText: "İptal");

        if (!confirmed)
            return;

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
                "TrueTick — Yeniden Başlatma Başlatıldı",
                "Bilgisayar 5 saniye içinde yeniden başlatılacak.\n\nVazgeçmek isterseniz aşağıdan hemen iptal edebilirsiniz.",
                confirmText: "Yeniden Başlatmayı İptal Et",
                cancelText: "Devam Et");

            if (abortRequested)
            {
                var (abortExe, abortArgs) = BuildAbortRestartCommand();
                Process.Start(new ProcessStartInfo(abortExe, abortArgs)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                ShowToast("Yeniden başlatma iptal edildi.");
            }
        }
        catch (Exception ex)
        {
            ShowToast($"Yeniden başlatma başlatılamadı: {ex.Message}", isError: true);
        }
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
            ShowToast($"Ayarlar açılamadı: {ex.Message}", isError: true);
        }
    }

    private void BtnCopyReport_Click(object sender, RoutedEventArgs e)
    {
        if (_hardware is null) return;
        try
        {
            string md = _engine.BuildDiagnosticMarkdownReport(_hardware, _modules);
            Clipboard.SetText(md);
            AppendLog("Sistem teşhis raporu (Markdown) panoya kopyalandı.");
            ShowToast("Teşhis raporu panoya kopyalandı.");
        }
        catch (Exception ex)
        {
            ShowToast($"Pano erişim hatası: {ex.Message}", isError: true);
        }
    }

    private void BtnExportReport_Click(object sender, RoutedEventArgs e)
    {
        if (_hardware is null) return;
        var dlg = new SaveFileDialog
        {
            Title = "Teşhis Raporunu Kaydet",
            Filter = "Markdown Dosyası (*.md)|*.md|Metin Dosyası (*.txt)|*.txt",
            FileName = OptimizationEngine.BuildDefaultReportFileName(_hardware)
        };
        if (dlg.ShowDialog(this) == true)
        {
            try
            {
                string md = _engine.BuildDiagnosticMarkdownReport(_hardware, _modules);
                File.WriteAllText(dlg.FileName, md, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                AppendLog($"Teşhis raporu kaydedildi: {Path.GetFileName(dlg.FileName)}");
                ShowToast($"Rapor kaydedildi: {Path.GetFileName(dlg.FileName)}");
            }
            catch (Exception ex)
            {
                ShowToast($"Rapor kaydedilemedi: {ex.Message}", isError: true);
            }
        }
    }

    private void BtnClearLog_Click(object sender, RoutedEventArgs e)
    {
        _logLines.Clear();
        TxtLogConsole.Clear();
        TxtStatusLogLabel.Text = "Günlük (0)";
    }

    private async void BtnRescan_Click(object sender, RoutedEventArgs e)
    {
        await RunFullRefreshAsync("Manuel sistem taraması");
    }

    private void BtnRestartAdmin_Click(object sender, RoutedEventArgs e)
    {
        if (OptimizationEngine.RestartAsAdministrator())
            Application.Current.Shutdown();
        else
            ShowToast("Yönetici izni onaylanmadı.", isError: true);
    }

    private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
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
            await RunFullRefreshAsync("Kısayol sistem taraması");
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
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.L)
        {
            e.Handled = true;
            BtnToggleLogOverlay_Click(this, new RoutedEventArgs());
        }
        else if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.C)
        {
            e.Handled = true;
            BtnCopyReport_Click(this, new RoutedEventArgs());
        }
    }
}
