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
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
    private const int DWMSBT_MAINWINDOW = 2; // Mica

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly BackupManager _backupManager;
    private readonly OptimizationEngine _engine;
    private readonly DispatcherTimer _toastTimer;
    private readonly List<string> _logLines = new();

    private HardwareSnapshot? _hardware;
    private IReadOnlyList<OptimizationModuleStatus> _modules = Array.Empty<OptimizationModuleStatus>();
    private int _activeTab;
    private string? _busyModuleId;
    private bool _isBusyRevert;
    private bool _isScanning;

    private sealed record ScanStepView(
        string Glyph,
        Brush GlyphColor,
        string Title,
        FontWeight TitleWeight,
        Brush TitleColor,
        string DurationText
    );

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
        Visibility ActionVisibility
    );

    private sealed record ModuleExpanderView(
        string Id,
        string IconGlyph,
        string Title,
        string ShortSummary,
        string EngineeringNote,
        string StateLabel,
        Brush StatusFg,
        Visibility AdminTextVisibility,
        bool CanApply,
        bool CanRevert,
        string ApplyButtonText,
        string RevertButtonText,
        IReadOnlyList<SettingDiffRow> DiffRows,
        Visibility HasDiffRowsVisibility,
        IReadOnlyList<string> AffectedItems,
        Visibility HasAffectedVisibility,
        string ConflictWarning,
        Visibility HasConflictWarningVisibility
    );

    private sealed record BackupRowView(
        string FilePath,
        string FileName,
        string ModuleTitle,
        string MetaText
    );

    private static readonly string[] ScanStepLabels =
    {
        "İşlemci ve Bellek (RAM) taranıyor...",
        "Ekran Kartı ve Sürücüler okunuyor...",
        "Depolama ve Disk alanı kontrol ediliyor...",
        "Ağ, Ekran ve Başlangıç yükü analiz ediliyor...",
        "Sistem optimizasyon durumu denetleniyor..."
    };

    public MainWindow()
    {
        InitializeComponent();

        _backupManager = new BackupManager();
        _engine = new OptimizationEngine(_backupManager);

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ToastBorder.Visibility = Visibility.Collapsed;
        };

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
    }

    private bool IsDarkMode => Application.Current is App app && app.IsDarkTheme;

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        ApplyDwmChrome(IsDarkMode);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        UpdateThemeButtonVisuals();
        UpdateRoleIndicator();
        SelectTab(0);
        Activate();
        await RunFullRefreshAsync("Başlangıç taraması", showProgressiveUi: true);
    }

    private void ApplyDwmChrome(bool dark)
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            int useDark = dark ? 1 : 0;
            _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));

            int backdrop = DWMSBT_MAINWINDOW;
            _ = DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
        }
        catch
        {
        }
    }

    private void UpdateThemeButtonVisuals()
    {
        if (IsDarkMode)
        {
            TxtThemeIcon.Text = "\uE706";
            TxtThemeLabel.Text = "Açık Tema";
        }
        else
        {
            TxtThemeIcon.Text = "\uE708";
            TxtThemeLabel.Text = "Koyu Tema";
        }
    }

    private void UpdateRoleIndicator()
    {
        bool isAdmin = OptimizationEngine.IsAdministrator();
        SidebarRoleDot.Fill = isAdmin
            ? (Brush)FindResource("StatusOkFg")
            : (Brush)FindResource("AccentBrush");
        SidebarRoleText.Text = isAdmin ? "Yönetici (Admin)" : "Standart Kullanıcı";
        BtnSidebarAdmin.Visibility = isAdmin ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SelectTab(int index)
    {
        _activeTab = index;
        PanelOverview.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        PanelOptimizations.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        PanelBackups.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;

        ApplyNavHighlight(BtnTabOverview, index == 0);
        ApplyNavHighlight(BtnTabOptimizations, index == 1);
        ApplyNavHighlight(BtnTabBackups, index == 2);

        if (index == 2)
            RefreshBackups();
    }

    private void ApplyNavHighlight(Button btn, bool active)
    {
        if (active)
        {
            btn.Background = (Brush)FindResource("BgHover");
            btn.Foreground = (Brush)FindResource("TextPrimary");
            btn.FontWeight = FontWeights.SemiBold;
        }
        else
        {
            btn.Background = Brushes.Transparent;
            btn.Foreground = (Brush)FindResource("TextSecondary");
            btn.FontWeight = FontWeights.Normal;
        }
    }

    private void AppendLog(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        _logLines.Add(line);
        if (_logLines.Count > 250)
            _logLines.RemoveAt(0);

        TxtLastLogLine.Text = line;
        TxtLogConsole.Text = string.Join(Environment.NewLine, _logLines);
        TxtLogConsole.ScrollToEnd();
        TxtDrawerToggleLabel.Text = $"İşlem Günlüğü ({_logLines.Count})";
    }

    private void ShowToast(string message, bool isError = false)
    {
        TxtToastText.Text = message;
        TxtToastIcon.Text = isError ? "\uE783" : "\uE73E";
        TxtToastIcon.Foreground = (Brush)FindResource(isError ? "StatusErrFg" : "StatusOkFg");
        ToastBorder.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void ShowBanner(OperationResult res)
    {
        BannerInfo.Visibility = Visibility.Visible;
        TxtBannerMessage.Text = res.Message;

        if (res.RequiresElevation)
        {
            BannerInfo.Background = (Brush)FindResource("StatusWarnBg");
            TxtBannerMessage.Foreground = (Brush)FindResource("StatusWarnFg");
            TxtBannerIcon.Foreground = (Brush)FindResource("StatusWarnFg");
            TxtBannerIcon.Text = "\uE7BA";
            BtnRestartAdmin.Visibility = Visibility.Visible;
        }
        else if (res.Success)
        {
            BannerInfo.Visibility = Visibility.Collapsed;
            ShowToast(res.Message, isError: false);
        }
        else
        {
            BannerInfo.Background = (Brush)FindResource("StatusErrBg");
            TxtBannerMessage.Foreground = (Brush)FindResource("StatusErrFg");
            TxtBannerIcon.Foreground = (Brush)FindResource("StatusErrFg");
            TxtBannerIcon.Text = "\uE783";
            BtnRestartAdmin.Visibility = Visibility.Collapsed;
            ShowToast(res.Message, isError: true);
        }
    }

    private void RenderScanProgress(int activeIndex, long?[] stepDurationsMs)
    {
        var okBrush = (Brush)FindResource("StatusOkFg");
        var accentBrush = (Brush)FindResource("AccentBrush");
        var mutedBrush = (Brush)FindResource("TextMuted");
        var primaryBrush = (Brush)FindResource("TextPrimary");
        var secondaryBrush = (Brush)FindResource("TextSecondary");

        int completed = stepDurationsMs.Count(d => d.HasValue);
        TxtScanCounter.Text = $"{completed} / 5";
        PbScanProgress.Value = completed * 20.0;

        var rows = new List<ScanStepView>(5);
        for (int i = 0; i < ScanStepLabels.Length; i++)
        {
            if (stepDurationsMs[i].HasValue)
            {
                rows.Add(new ScanStepView(
                    Glyph: "\uE73E",
                    GlyphColor: okBrush,
                    Title: ScanStepLabels[i].Replace("...", " — tamamlandı"),
                    TitleWeight: FontWeights.Normal,
                    TitleColor: secondaryBrush,
                    DurationText: $"{stepDurationsMs[i]!.Value} ms"));
            }
            else if (i == activeIndex)
            {
                rows.Add(new ScanStepView(
                    Glyph: "\uE76C",
                    GlyphColor: accentBrush,
                    Title: ScanStepLabels[i],
                    TitleWeight: FontWeights.SemiBold,
                    TitleColor: primaryBrush,
                    DurationText: "..."));
            }
            else
            {
                rows.Add(new ScanStepView(
                    Glyph: "\uE915",
                    GlyphColor: mutedBrush,
                    Title: ScanStepLabels[i],
                    TitleWeight: FontWeights.Normal,
                    TitleColor: mutedBrush,
                    DurationText: ""));
            }
        }

        LstScanSteps.ItemsSource = rows;
    }

    private async Task RunFullRefreshAsync(string trigger, bool showProgressiveUi = true)
    {
        if (_isScanning) return;
        _isScanning = true;

        BtnRescan.IsEnabled = false;
        TxtRescanLabel.Text = "Taranıyor...";
        var totalSw = Stopwatch.StartNew();
        long realProbeMs = 0;

        try
        {
            if (!showProgressiveUi)
            {
                var (hwQuick, modsQuick) = await Task.Run(() =>
                {
                    var snap = HardwareProbe.Probe();
                    var inspected = _engine.InspectAll(snap);
                    return (snap, inspected);
                });

                totalSw.Stop();
                _hardware = hwQuick;
                _modules = modsQuick;

                RenderOverview(hwQuick, modsQuick);
                RenderModules(modsQuick);
                RefreshBackups();

                AppendLog($"{trigger} tamamlandı ({totalSw.ElapsedMilliseconds} ms).");
                return;
            }

            const int stepFloorMs = 240;
            var stepMs = new long?[5];
            PanelScanProgress.Visibility = Visibility.Visible;
            TxtFindingsHeadline.Text = $"{trigger} yürütülüyor...";
            AppendLog($"{trigger} başlatıldı.");

            // Adım 1: CPU & RAM
            RenderScanProgress(0, stepMs);
            var s1Sw = Stopwatch.StartNew();
            var s1 = await Task.Run(HardwareProbe.ProbeStep1CpuRam);
            s1Sw.Stop();
            realProbeMs += s1Sw.ElapsedMilliseconds;
            stepMs[0] = s1Sw.ElapsedMilliseconds;
            AppendLog($"  [1/5] CPU & RAM okundu ({s1Sw.ElapsedMilliseconds} ms) • {s1.PhysicalCores}C/{s1.LogicalProcessors}T, {s1.Memory.CapacityDisplay}");
            if (s1Sw.ElapsedMilliseconds < stepFloorMs)
                await Task.Delay((int)(stepFloorMs - s1Sw.ElapsedMilliseconds));

            // Adım 2: GPU & Sürücüler
            RenderScanProgress(1, stepMs);
            var s2Sw = Stopwatch.StartNew();
            var s2 = await Task.Run(HardwareProbe.ProbeStep2Gpu);
            s2Sw.Stop();
            realProbeMs += s2Sw.ElapsedMilliseconds;
            stepMs[1] = s2Sw.ElapsedMilliseconds;
            AppendLog($"  [2/5] Ekran Kartı & Sürücüler okundu ({s2Sw.ElapsedMilliseconds} ms) • {s2.GpuDevices.Count} GPU");
            if (s2Sw.ElapsedMilliseconds < stepFloorMs)
                await Task.Delay((int)(stepFloorMs - s2Sw.ElapsedMilliseconds));

            // Adım 3: Depolama C:
            RenderScanProgress(2, stepMs);
            var s3Sw = Stopwatch.StartNew();
            var s3 = await Task.Run(HardwareProbe.ProbeStep3Storage);
            s3Sw.Stop();
            realProbeMs += s3Sw.ElapsedMilliseconds;
            stepMs[2] = s3Sw.ElapsedMilliseconds;
            AppendLog($"  [3/5] Depolama okundu ({s3Sw.ElapsedMilliseconds} ms) • C: {s3.StorageC.FreeGb:0.#}/{s3.StorageC.TotalGb:0.#} GB boş (%{s3.StorageC.UsedPercent})");
            if (s3Sw.ElapsedMilliseconds < stepFloorMs)
                await Task.Delay((int)(stepFloorMs - s3Sw.ElapsedMilliseconds));

            // Adım 4: Ağ, Ekran, OS & Başlangıç
            RenderScanProgress(3, stepMs);
            var s4Sw = Stopwatch.StartNew();
            var s4 = await Task.Run(HardwareProbe.ProbeStep4NetDisplayStartup);
            s4Sw.Stop();
            realProbeMs += s4Sw.ElapsedMilliseconds;
            stepMs[3] = s4Sw.ElapsedMilliseconds;
            AppendLog($"  [4/5] Ağ, Ekran & Başlangıç okundu ({s4Sw.ElapsedMilliseconds} ms) • {s4.Network.ConnectionType}, {s4.Displays.Count} ekran, {s4.StartupAppCount} başlangıç");
            if (s4Sw.ElapsedMilliseconds < stepFloorMs)
                await Task.Delay((int)(stepFloorMs - s4Sw.ElapsedMilliseconds));

            // Adım 5: Optimizasyon Denetimi
            RenderScanProgress(4, stepMs);
            var s5Sw = Stopwatch.StartNew();
            var (hw, mods) = await Task.Run(() =>
            {
                var snap = HardwareProbe.Combine(s1, s2, s3, s4, realProbeMs);
                var inspected = _engine.InspectAll(snap);
                return (snap, inspected);
            });
            s5Sw.Stop();
            stepMs[4] = s5Sw.ElapsedMilliseconds;
            RenderScanProgress(5, stepMs);
            AppendLog($"  [5/5] Optimizasyon modülleri denetlendi ({s5Sw.ElapsedMilliseconds} ms) • {mods.Count(m => m.State == ModuleState.Improvable)} iyileştirme fırsatı");

            if (s5Sw.ElapsedMilliseconds < 220)
                await Task.Delay((int)(220 - s5Sw.ElapsedMilliseconds));

            totalSw.Stop();
            _hardware = hw;
            _modules = mods;

            RenderOverview(hw, mods);
            RenderModules(mods);
            RefreshBackups();

            PanelScanProgress.Visibility = Visibility.Collapsed;
            AppendLog($"{trigger} tamamlandı (sensör: {realProbeMs + s5Sw.ElapsedMilliseconds} ms, toplam: {totalSw.ElapsedMilliseconds} ms).");
        }
        finally
        {
            PanelScanProgress.Visibility = Visibility.Collapsed;
            TxtRescanLabel.Text = "Sistemi Tara";
            BtnRescan.IsEnabled = true;
            _isScanning = false;
        }
    }

    private void RenderOverview(HardwareSnapshot hw, IReadOnlyList<OptimizationModuleStatus> mods)
    {
        var findings = BuildSmartFindings(hw, mods);

        TxtFindingsHeadline.Text = findings.Count == 0
            ? $"Sistem dengeli • Son tarama: {hw.ScannedAt:HH:mm:ss} ({hw.ScanElapsedMs} ms)"
            : $"{findings.Count} akıllı bulgu tespit edildi • Son tarama: {hw.ScannedAt:HH:mm:ss} ({hw.ScanElapsedMs} ms)";

        // Kart 1: İşlemci
        TxtCpuName.Text = hw.CpuName;
        TxtCpuCoresLine.Text = hw.IsHetero
            ? $"{hw.PhysicalCores} çekirdek / {hw.LogicalProcessors} izlek • {hw.TopologyLabel}"
            : $"{hw.PhysicalCores} çekirdek / {hw.LogicalProcessors} izlek • {hw.TopologyLabel}";
        TxtCpuTopologyMono.Text = hw.IsHetero
            ? $"P:{hw.PerformanceMaskHex} E:{hw.EfficiencyMaskHex}"
            : $"{hw.PhysicalCores}C/{hw.LogicalProcessors}T";

        // Kart 2: Ekran Kartı
        TxtGpuTopologyBadge.Text = hw.GpuTopologyBadge;
        if (hw.GpuDevices.Count > 0)
        {
            LstGpuDevices.ItemsSource = hw.GpuDevices.Select(g =>
            {
                string meta = !string.IsNullOrWhiteSpace(g.DriverVersion)
                    ? (!string.IsNullOrWhiteSpace(g.DriverDate) ? $"Sürücü v{g.DriverVersion} • {g.DriverDate}" : $"Sürücü v{g.DriverVersion}")
                    : "Sürücü sürümü okunamadı";
                return new GpuCardItemView(g.Name, meta);
            }).ToList();
        }
        else
        {
            LstGpuDevices.ItemsSource = new[] { new GpuCardItemView("Grafik bağdaştırıcısı okunamadı", "—") };
        }

        // Kart 3: Bellek (RAM)
        TxtRamTotal.Text = hw.Memory.CapacityDisplay;
        TxtRamUsage.Text = hw.Memory.TotalGb > 0
            ? $"Kullanım: {hw.Memory.UsedGb:0.#} / {hw.Memory.TotalGb:0.#} GB (%{hw.Memory.UsedPercent})"
            : "Kullanım okunamadı";
        PbRamUsage.Value = Math.Clamp(hw.Memory.UsedPercent, 0, 100);
        PbRamUsage.Foreground = (Brush)FindResource(hw.Memory.UsedPercent >= 85 ? "StatusWarnFg" : "AccentBrush");
        TxtRamSpeedSlots.Text = hw.Memory.SpeedAndSlotSummary;

        // Kart 4: Depolama (C:)
        TxtDiskInterface.Text = hw.StorageC.InterfaceType;
        TxtDiskModel.Text = hw.StorageC.ModelName;
        PbDiskUsage.Value = Math.Clamp(hw.StorageC.UsedPercent, 0, 100);
        PbDiskUsage.Foreground = (Brush)FindResource(hw.StorageC.UsedPercent >= 85 ? "StatusWarnFg" : "AccentBrush");
        TxtDiskSpace.Text = hw.StorageC.TotalGb > 0
            ? $"{hw.StorageC.FreeGb:0.#} GB boş / {hw.StorageC.TotalGb:0.#} GB toplam (%{hw.StorageC.UsedPercent} dolu)"
            : "Disk bilgisi okunamadı";

        // Kart 5: Sistem & Çalışma Süresi
        TxtOsVersion.Text = hw.OsInfo.WindowsVersionLabel;
        TxtDeviceAndPower.Text = $"{hw.DeviceTypeLabel} • Güç: {hw.ActivePowerSchemeName}";
        TxtUptime.Text = $"Açık: {hw.OsInfo.UptimeFormatted}";

        // Kart 6: Ağ, Ekran & Başlangıç
        TxtNetworkLine.Text = hw.Network.IsConnected
            ? $"{hw.Network.ConnectionType} • {hw.Network.LinkSpeedLabel}"
            : "Ağ bağlantısı yok";
        TxtDisplaysInline.Text = hw.Displays.Count > 0
            ? string.Join(" | ", hw.Displays.Select(d => $"{d.Width}x{d.Height}@{d.CurrentHz}Hz"))
            : "Ekran okunamadı";
        TxtStartupLine.Text = $"Başlangıç: {hw.StartupAppCount} etkin";

        // Akıllı Bulgular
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

    private List<SmartFindingView> BuildSmartFindings(HardwareSnapshot hw, IReadOnlyList<OptimizationModuleStatus> mods)
    {
        var list = new List<SmartFindingView>();
        var warnFg = (Brush)FindResource("StatusWarnFg");
        var accentFg = (Brush)FindResource("AccentBrush");

        // 1. Düşük yenileme hızı (Hz)
        foreach (var d in hw.Displays.Where(x => x.IsUnderclocked))
        {
            list.Add(new SmartFindingView(
                IconGlyph: "\uE7F4",
                IconColor: warnFg,
                Title: $"Ekran düşük yenileme hızında: {d.FriendlyName}",
                Detail: $"Şu an {d.CurrentHz} Hz çalışıyor; monitör {d.MaxSupportedHz} Hz destekliyor.",
                ActionLabel: "Ekran Ayarlarını Aç",
                ActionKey: "open_display",
                ActionVisibility: Visibility.Visible));
        }

        // 2. C: Diski %85+ dolu
        if (hw.StorageC.UsedPercent >= 85)
        {
            list.Add(new SmartFindingView(
                IconGlyph: "\uEDA2",
                IconColor: warnFg,
                Title: $"Sistem diski (C:) doluluk uyarısı (%{hw.StorageC.UsedPercent})",
                Detail: $"Yalnızca {hw.StorageC.FreeGb:0.#} GB boş alan kaldı. NVMe/SSD yazma kararlılığı için en az %15 boş alan önerilir.",
                ActionLabel: "",
                ActionKey: "",
                ActionVisibility: Visibility.Collapsed));
        }

        // 3. Uzun Uptime (>= 3 gün — Hızlı Başlatma birikimi)
        if (hw.OsInfo.Uptime.TotalDays >= 3.0)
        {
            list.Add(new SmartFindingView(
                IconGlyph: "\uE777",
                IconColor: warnFg,
                Title: $"Sistem {hw.OsInfo.UptimeFormatted} süredir yeniden başlatılmamış",
                Detail: "Windows Hızlı Başlatma çekirdek belleğini korur; tam Yeniden Başlatma bellek ve sürücü durumunu temizler.",
                ActionLabel: "",
                ActionKey: "",
                ActionVisibility: Visibility.Collapsed));
        }

        // 4. Başlangıç uygulaması >= 10
        if (hw.StartupAppCount >= 10)
        {
            list.Add(new SmartFindingView(
                IconGlyph: "\uE7B5",
                IconColor: warnFg,
                Title: $"Yüksek başlangıç yükü ({hw.StartupAppCount} etkin uygulama)",
                Detail: "Açılışta otomatik başlayan gereksiz uygulamaları kapatmak açılış süresini ve boşta RAM tüketimini düşürür.",
                ActionLabel: "Başlangıç Uygulamaları",
                ActionKey: "open_startup",
                ActionVisibility: Visibility.Visible));
        }

        // 5. Masaüstü PC'de tek RAM slotu veya düşük XMP/EXPO hızı
        if (!hw.IsLaptop && (hw.Memory.PopulatedSlots == 1 || (hw.Memory.SpeedMTs > 0 && hw.Memory.SpeedMTs <= 2400)))
        {
            string reason = hw.Memory.PopulatedSlots == 1
                ? "Tek bellek modülü (Single Channel) tespit edildi."
                : $"Bellek hızı {hw.Memory.SpeedMTs} MT/s olarak okundu.";
            list.Add(new SmartFindingView(
                IconGlyph: "\uEEA0",
                IconColor: warnFg,
                Title: "Bellek yapılandırması (XMP / EXPO / Çift Kanal) kontrolü",
                Detail: $"{reason} BIOS üzerinden XMP/EXPO profili ve çift kanal yerleşimi kontrol edilebilir.",
                ActionLabel: "",
                ActionKey: "",
                ActionVisibility: Visibility.Collapsed));
        }

        // 6. OEM Kontrol Yazılımı Uyarısı
        if (hw.OemSuites.Count > 0)
        {
            list.Add(new SmartFindingView(
                IconGlyph: "\uE946",
                IconColor: accentFg,
                Title: $"OEM kontrol yazılımı tespit edildi: {string.Join(", ", hw.OemSuites)}",
                Detail: "OEM yazılımında performans/güç modu değiştirmek Windows güç planı (powercfg) ayarlarını sıfırlayabilir.",
                ActionLabel: "",
                ActionKey: "",
                ActionVisibility: Visibility.Collapsed));
        }

        // 7. Uygulanabilir (otomatik önerilen) optimizasyon modülleri
        int improvable = mods.Count(m => m.State == ModuleState.Improvable && m.AutoRecommended);
        if (improvable > 0)
        {
            list.Add(new SmartFindingView(
                IconGlyph: "\uE9E9",
                IconColor: accentFg,
                Title: $"{improvable} optimizasyon uygulanabilir",
                Detail: "Bu bilgisayarın donanımına uygun, yedekli ve tek tıkla geri alınabilir ayarlar hazır.",
                ActionLabel: "Optimizasyonlara Git",
                ActionKey: "go_optimizations",
                ActionVisibility: Visibility.Visible));
        }

        return list;
    }

    private void BtnFindingAction_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string actionKey) return;

        switch (actionKey)
        {
            case "open_display":
                TryLaunchUri("ms-settings:display", "Windows Ekran Ayarları açıldı.");
                break;
            case "open_startup":
                TryLaunchUri("ms-settings:startupapps", "Windows Başlangıç Uygulamaları açıldı.");
                break;
            case "go_optimizations":
                SelectTab(1);
                break;
        }
    }

    private void TryLaunchUri(string uri, string logMsg)
    {
        if (uri is not ("ms-settings:display" or "ms-settings:startupapps"))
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

    private void RenderModules(IReadOnlyList<OptimizationModuleStatus> mods)
    {
        int autoImprovable = mods.Count(m => m.State == ModuleState.Improvable && m.AutoRecommended);
        int optimal = mods.Count(m => m.State == ModuleState.Optimal);
        int applicable = mods.Count(m => m.State != ModuleState.NotApplicable);

        TxtOptSubtitle.Text = $"{optimal} / {applicable} uyumlu modül optimal • Ayrıntı ve kayıt yolları için satıra tıklayın";
        BtnApplyRecommended.IsEnabled = autoImprovable > 0 && _busyModuleId is null;
        TxtApplyRecLabel.Text = autoImprovable > 0 ? $"Önerilenleri Uygula ({autoImprovable})" : "Tüm Öneriler Optimal";

        var okFg = (Brush)FindResource("StatusOkFg");
        var warnFg = (Brush)FindResource("StatusWarnFg");
        var neutralFg = (Brush)FindResource("StatusNeutralFg");

        var views = new List<ModuleExpanderView>(mods.Count);
        foreach (var m in mods)
        {
            Brush statusFg = m.State switch
            {
                ModuleState.Optimal => okFg,
                ModuleState.Improvable => warnFg,
                _ => neutralFg
            };

            string glyph = m.Id switch
            {
                OptimizationEngine.ModWinGamePrioNet => "\uE945",
                OptimizationEngine.ModNvmeApst => "\uEDA2",
                OptimizationEngine.ModUsbSelectiveSuspend => "\uE88E",
                OptimizationEngine.ModHybridCpuEpp => "\uE950",
                OptimizationEngine.ModHybridGpuRouting => "\uE7F4",
                OptimizationEngine.ModGameModeDvr => "\uE7FC",
                OptimizationEngine.ModAudioPureStereo => "\uE767",
                _ => "\uE9E9"
            };

            bool isThisBusy = string.Equals(_busyModuleId, m.Id, StringComparison.Ordinal);
            bool anyBusy = _busyModuleId is not null;
            bool isApplicable = m.State != ModuleState.NotApplicable;

            views.Add(new ModuleExpanderView(
                Id: m.Id,
                IconGlyph: glyph,
                Title: m.Title,
                ShortSummary: m.ShortSummary,
                EngineeringNote: m.EngineeringNote,
                StateLabel: m.StateLabel,
                StatusFg: statusFg,
                AdminTextVisibility: m.RequiresAdmin ? Visibility.Visible : Visibility.Collapsed,
                CanApply: !anyBusy && isApplicable && m.State != ModuleState.Optimal,
                CanRevert: !anyBusy && isApplicable && m.State == ModuleState.Optimal,
                ApplyButtonText: isThisBusy && !_isBusyRevert ? "Uygulanıyor..." : "Uygula",
                RevertButtonText: isThisBusy && _isBusyRevert ? "Geri alınıyor..." : "Geri Al",
                DiffRows: m.DiffRows,
                HasDiffRowsVisibility: m.DiffRows.Count > 0 ? Visibility.Visible : Visibility.Collapsed,
                AffectedItems: m.AffectedItems,
                HasAffectedVisibility: m.AffectedItems.Count > 0 ? Visibility.Visible : Visibility.Collapsed,
                ConflictWarning: m.ConflictWarning ?? string.Empty,
                HasConflictWarningVisibility: !string.IsNullOrWhiteSpace(m.ConflictWarning) ? Visibility.Visible : Visibility.Collapsed));
        }

        LstModules.ItemsSource = views;
    }

    private void RefreshBackups()
    {
        TxtBackupsPath.Text = _backupManager.BackupsDirectory;
        var list = _backupManager.ListBackups()
            .Select(b => new BackupRowView(
                FilePath: b.FilePath,
                FileName: b.FileName,
                ModuleTitle: b.ModuleTitle,
                MetaText: $"{b.ItemCount} kayıt • {b.CreatedAt:dd.MM.yyyy HH:mm:ss}"))
            .ToList();

        LstBackups.ItemsSource = list;
        TxtBackupsEmpty.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        BtnRestoreSelected.IsEnabled = list.Count > 0;
        BtnRestoreAll.IsEnabled = list.Count > 0;

        if (list.Count == 0)
            PanelBackupDiff.Visibility = Visibility.Collapsed;
    }

    private void LstBackups_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LstBackups.SelectedItem is not BackupRowView selected)
        {
            PanelBackupDiff.Visibility = Visibility.Collapsed;
            return;
        }

        var diffs = _backupManager.InspectBackupDiff(selected.FilePath);
        LstBackupDiff.ItemsSource = diffs;
        PanelBackupDiff.Visibility = diffs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void BtnApplyModule_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (_hardware is null || sender is not Button btn || btn.Tag is not string moduleId) return;

        _busyModuleId = moduleId;
        _isBusyRevert = false;
        RenderModules(_modules);

        var sw = Stopwatch.StartNew();
        OperationResult res = await Task.Run(() => _engine.Apply(moduleId, _hardware));
        sw.Stop();

        _busyModuleId = null;
        if (!string.IsNullOrWhiteSpace(res.RestorePointNote))
            AppendLog($"  [Geri Yükleme Noktası] {res.RestorePointNote}");
        AppendLog($"Uygula [{moduleId}] ({sw.ElapsedMilliseconds} ms): {res.Message}");
        ShowBanner(res);
        await RunFullRefreshAsync("Doğrulama okuması", showProgressiveUi: false);
    }

    private async void BtnRevertModule_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (_hardware is null || sender is not Button btn || btn.Tag is not string moduleId) return;

        _busyModuleId = moduleId;
        _isBusyRevert = true;
        RenderModules(_modules);

        var sw = Stopwatch.StartNew();
        OperationResult res = await Task.Run(() => _engine.Revert(moduleId, _hardware));
        sw.Stop();

        _busyModuleId = null;
        AppendLog($"Geri Al [{moduleId}] ({sw.ElapsedMilliseconds} ms): {res.Message}");
        ShowBanner(res);
        await RunFullRefreshAsync("Doğrulama okuması", showProgressiveUi: false);
    }

    private async void BtnApplyRecommended_Click(object sender, RoutedEventArgs e)
    {
        if (_hardware is null) return;
        _busyModuleId = "__bulk__";
        RenderModules(_modules);
        TxtApplyRecLabel.Text = "Uygulanıyor...";

        var sw = Stopwatch.StartNew();
        OperationResult res = await Task.Run(() => _engine.ApplyRecommended(_hardware));
        sw.Stop();

        _busyModuleId = null;
        if (!string.IsNullOrWhiteSpace(res.RestorePointNote))
            AppendLog($"  [Geri Yükleme Noktası] {res.RestorePointNote}");
        AppendLog($"Önerilenleri Uygula ({sw.ElapsedMilliseconds} ms): {res.Message}");
        ShowBanner(res);
        await RunFullRefreshAsync("Toplu doğrulama", showProgressiveUi: false);
    }

    private async void BtnRestoreSelected_Click(object sender, RoutedEventArgs e)
    {
        if (LstBackups.SelectedItem is not BackupRowView selected)
        {
            ShowToast("Önce listeden bir yedek seçin.", isError: true);
            return;
        }

        var sw = Stopwatch.StartNew();
        var res = await Task.Run(() => _backupManager.RestoreBackupFile(selected.FilePath, OptimizationEngine.IsAdministrator()));
        sw.Stop();

        AppendLog($"Yedek Geri Yükle [{selected.FileName}] ({sw.ElapsedMilliseconds} ms): {res.Message}");
        ShowBanner(res);
        await RunFullRefreshAsync("Yedek sonrası doğrulama", showProgressiveUi: false);
    }

    private async void BtnRestoreAll_Click(object sender, RoutedEventArgs e)
    {
        var sw = Stopwatch.StartNew();
        var res = await Task.Run(() => _backupManager.RestoreAll(OptimizationEngine.IsAdministrator()));
        sw.Stop();

        AppendLog($"Tümünü Eski Haline Döndür ({sw.ElapsedMilliseconds} ms): {res.Message}");
        ShowBanner(res);
        await RunFullRefreshAsync("Toplu geri alma doğrulaması", showProgressiveUi: false);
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
            FileName = $"TrueTick_Teshis_{DateTime.Now:yyyyMMdd_HHmm}.md"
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

    private void BtnThemeToggle_Click(object sender, RoutedEventArgs e)
    {
        if (Application.Current is not App app) return;
        bool nextDark = !app.IsDarkTheme;
        app.ApplyTheme(nextDark);
        ApplyDwmChrome(nextDark);
        UpdateThemeButtonVisuals();
        UpdateRoleIndicator();
        SelectTab(_activeTab);
        if (_hardware is not null) RenderOverview(_hardware, _modules);
        RenderModules(_modules);
    }

    private void BtnToggleLogDrawer_Click(object sender, RoutedEventArgs e)
    {
        bool open = LogDrawerBody.Visibility != Visibility.Visible;
        LogDrawerBody.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        BtnClearLog.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        TxtDrawerChevron.Text = open ? "\uE70D" : "\uE70E";
    }

    private void BtnClearLog_Click(object sender, RoutedEventArgs e)
    {
        _logLines.Clear();
        TxtLogConsole.Clear();
        TxtLastLogLine.Text = "Günlük temizlendi";
        TxtDrawerToggleLabel.Text = "İşlem Günlüğü (0)";
    }

    private async void BtnRescan_Click(object sender, RoutedEventArgs e)
    {
        BannerInfo.Visibility = Visibility.Collapsed;
        await RunFullRefreshAsync("Manuel sistem taraması", showProgressiveUi: true);
    }

    private void BtnRestartAdmin_Click(object sender, RoutedEventArgs e)
    {
        if (OptimizationEngine.RestartAsAdministrator())
            Application.Current.Shutdown();
        else
            ShowToast("Yönetici izni onaylanmadı.", isError: true);
    }

    private void BtnTabOverview_Click(object sender, RoutedEventArgs e) => SelectTab(0);
    private void BtnTabOptimizations_Click(object sender, RoutedEventArgs e) => SelectTab(1);
    private void BtnTabBackups_Click(object sender, RoutedEventArgs e) => SelectTab(2);

    private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F5 || (e.Key == Key.R && Keyboard.Modifiers == ModifierKeys.Control))
        {
            e.Handled = true;
            SelectTab(0);
            await RunFullRefreshAsync("Kısayol sistem taraması", showProgressiveUi: true);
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
            BtnToggleLogDrawer_Click(this, new RoutedEventArgs());
        }
        else if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.C)
        {
            e.Handled = true;
            BtnCopyReport_Click(this, new RoutedEventArgs());
        }
    }
}
