using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrueTick.Services;

namespace TrueTick.Views;

public partial class OptimizationsView : UserControl
{
    private AppSession? _session;
    private int _renderPending;
    private int _activeSegment; // 0 = Core Tweaks, 1 = Optional, 2 = Per-Game DirectX
    private bool _notNeededExpanded;

    public event Action<string>? ApplyModuleRequested;
    public event Action<string>? RevertModuleRequested;
    public event Action<string>? ModuleInfoRequested;
    public event Action? ApplyRecommendedRequested;
    public event Action? ExportProfileRequested;
    public event Action? ImportProfileRequested;

    public event Action? DirectXSegmentSelected;
    public event Action? ScanGamesRequested;
    public event Action? AddGameFolderRequested;
    public event Action? AddManualGameRequested;
    public event Action<string>? ChangeGameExeRequested;
    public event Action<string>? RemoveManualGameRequested;
    public event Action<string, string>? ToggleGameDirectXFlagRequested;

    public OptimizationsView()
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

    public void SelectTier(ModuleTier tier) =>
        SelectSegment(tier == ModuleTier.Optional ? 1 : 0);

    public void SelectSegment(int segmentIndex)
    {
        _activeSegment = Math.Clamp(segmentIndex, 0, 2);
        _notNeededExpanded = false;
        UiMotionHelper.AnimateChevronRotation(TxtNotNeededChevron, expanded: false);

        ApplySegmentStyle(BtnTierRecommended, _activeSegment == 0);
        ApplySegmentStyle(BtnTierOptional, _activeSegment == 1);
        ApplySegmentStyle(BtnTierDirectX, _activeSegment == 2);

        bool isDirectX = _activeSegment == 2;
        PanelModulesList.Visibility = isDirectX ? Visibility.Collapsed : Visibility.Visible;
        PanelDirectXGames.Visibility = isDirectX ? Visibility.Visible : Visibility.Collapsed;
        PanelModuleActions.Visibility = isDirectX ? Visibility.Collapsed : Visibility.Visible;
        PanelDirectXActions.Visibility = isDirectX ? Visibility.Visible : Visibility.Collapsed;

        TxtTierGuidance.Text = _activeSegment switch
        {
            0 => Strings.TierRecommendedGuidance,
            1 => Strings.TierOptionalGuidance,
            _ => Strings.TierDirectXGuidance
        };

        if (isDirectX)
            DirectXSegmentSelected?.Invoke();

        RenderActiveSegmentContent();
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

        var mods = _session.Modules;
        int recCount = mods.Count(m => m.Tier == ModuleTier.Recommended);
        int optCount = mods.Count(m => m.Tier == ModuleTier.Optional);
        int gameCount = _session.InstalledGames.Count;

        BtnTierRecommended.Content = Strings.TierPillFormat(Strings.TierRecommendedLabel, recCount);
        BtnTierOptional.Content = Strings.TierPillFormat(Strings.TierOptionalLabel, optCount);
        BtnTierDirectX.Content = gameCount > 0
            ? Strings.TierPillFormat(Strings.TierDirectXLabel, gameCount)
            : Strings.TierDirectXLabel;

        TxtTierGuidance.Text = _activeSegment switch
        {
            0 => Strings.TierRecommendedGuidance,
            1 => Strings.TierOptionalGuidance,
            _ => Strings.TierDirectXGuidance
        };

        bool busy = _session.IsOperationBusy;
        int autoImprovable = mods.Count(m => m.Tier == ModuleTier.Recommended && m.AutoRecommended && !m.IsHkcuLocked && m.State == ModuleState.Improvable);
        BtnApplyRecommended.IsEnabled = autoImprovable > 0 && !busy;
        BtnProfileMenu.IsEnabled = !busy;
        BtnApplyRecommended.ToolTip = OptimizationEngine.BuildRecommendedApplyToolTip(mods);

        if (string.Equals(_session.BusyModuleId, "__bulk__", StringComparison.Ordinal))
            TxtApplyRecLabel.Text = Strings.ApplyingButton;
        else if (_session.RecentlyAppliedBulk)
            TxtApplyRecLabel.Text = Strings.AppliedCheckButton;
        else
            TxtApplyRecLabel.Text = autoImprovable > 0
                ? Strings.ApplyRecommendedCountFormat(autoImprovable)
                : Strings.AllRecommendedActiveButton;

        bool crossAccount = _session.Elevation.IsCrossAccountElevation;
        BtnScanGames.IsEnabled = !_session.IsScanningGames && !busy;
        TxtScanGamesLabel.Text = _session.IsScanningGames
            ? Strings.GameLibraryScanningButton
            : Strings.GameLibraryScanButton;
        BtnAddGameFolder.IsEnabled = !_session.IsScanningGames && !busy && !crossAccount;
        BtnAddManualGame.IsEnabled = !_session.IsScanningGames && !busy && !crossAccount;

        RenderActiveSegmentContent();
    }

    private void RenderActiveSegmentContent()
    {
        if (_session is null)
            return;

        if (_activeSegment == 2)
        {
            RenderDirectXGames();
            return;
        }

        ModuleTier tier = _activeSegment == 1 ? ModuleTier.Optional : ModuleTier.Recommended;
        var (primary, notNeeded) = ViewPresentationHelper.BuildPartitionedModuleCardViews(
            _session,
            tier,
            key => (Brush)FindResource(key));

        LstActiveTierModules.ItemsSource = primary;

        if (notNeeded.Count > 0)
        {
            TxtNotNeededHeader.Text = Strings.NotNeededSectionHeaderFormat(notNeeded.Count);
            LstNotNeededModules.ItemsSource = notNeeded;
            PanelNotNeededSection.Visibility = Visibility.Visible;
            UpdateNotNeededExpansionVisuals();
        }
        else
        {
            PanelNotNeededSection.Visibility = Visibility.Collapsed;
            LstNotNeededModules.ItemsSource = null;
        }
    }

    private void RenderDirectXGames()
    {
        if (_session is null) return;

        var games = _session.InstalledGames;
        if (games.Count == 0)
        {
            TxtGamesEmpty.Visibility = Visibility.Visible;
            LstInstalledGames.Visibility = Visibility.Collapsed;
            LstInstalledGames.ItemsSource = null;
            return;
        }

        bool busy = _session.IsOperationBusy;
        bool isHybridGpu = _session.Hardware?.IsHybridGpu == true;
        bool isCrossAccount = _session.Elevation.IsCrossAccountElevation;

        var okBg = (Brush)FindResource("StatusOkBg");
        var okFg = (Brush)FindResource("StatusOkFg");
        var techBg = (Brush)FindResource("TechAccentBg");
        var techFg = (Brush)FindResource("TechAccentFg");
        var warnBg = (Brush)FindResource("StatusWarnBg");
        var warnFg = (Brush)FindResource("StatusWarnFg");
        var neutralBg = (Brush)FindResource("BgSurfaceSubtle");
        var neutralFg = (Brush)FindResource("TextSecondary");

        var list = games.Select(g =>
        {
            bool hasExe = !string.IsNullOrWhiteSpace(g.ExecutablePath);
            bool canModify = !busy && !isCrossAccount && hasExe;
            string lockTip = isCrossAccount
                ? Strings.CrossAccountHkcuLockReason
                : (!hasExe ? Strings.GameExeRequiredForGpu : g.ExecutableFileName);

            bool dgpuOn = g.HasHighPerformanceGpu;
            string dgpuLabel = isHybridGpu
                ? $"{Strings.DirectXFlagDgpu}: {(dgpuOn ? Strings.DirectXStateOn : Strings.DirectXStateDefault)}"
                : $"{Strings.DirectXFlagDgpu}: —";

            bool flipOn = g.HasWindowedFlipOptimization;
            string flipLabel = $"{Strings.DirectXFlagFlip}: {(flipOn ? Strings.DirectXStateOn : Strings.DirectXStateDefault)}";

            string hdrState = g.CurrentAutoHdr switch
            {
                1 => Strings.DirectXStateOn,
                0 => Strings.DirectXStateOff,
                _ => Strings.DirectXStateDefault
            };
            string hdrLabel = $"{Strings.DirectXFlagAutoHdr}: {hdrState}";
            Brush hdrBg = g.CurrentAutoHdr switch { 1 => techBg, 0 => warnBg, _ => neutralBg };
            Brush hdrFg = g.CurrentAutoHdr switch { 1 => techFg, 0 => warnFg, _ => neutralFg };

            return new InstalledGameCardView(
                Id: g.Id,
                Title: g.Title,
                StoreLabel: g.StoreLabel,
                ExeDisplay: g.ExecutableFileName,
                HasExe: hasExe,
                NeedsExeConfirm: g.NeedsExecutableConfirmation,
                IsHybridGpu: isHybridGpu,
                CanModifyDirectX: canModify,
                DirectXLockToolTip: lockTip,
                HighPerfGpuActive: dgpuOn,
                HighPerfGpuLabel: dgpuLabel,
                HighPerfGpuBg: dgpuOn ? okBg : neutralBg,
                HighPerfGpuFg: dgpuOn ? okFg : neutralFg,
                FlipActive: flipOn,
                FlipLabel: flipLabel,
                FlipBg: flipOn ? techBg : neutralBg,
                FlipFg: flipOn ? techFg : neutralFg,
                AutoHdrValue: g.CurrentAutoHdr,
                AutoHdrLabel: hdrLabel,
                AutoHdrBg: hdrBg,
                AutoHdrFg: hdrFg,
                RemoveManualVisibility: g.Store == GameStoreSource.Manual ? Visibility.Visible : Visibility.Collapsed);
        }).ToList();

        TxtGamesEmpty.Visibility = Visibility.Collapsed;
        LstInstalledGames.Visibility = Visibility.Visible;
        LstInstalledGames.ItemsSource = list;
    }

    private void UpdateNotNeededExpansionVisuals()
    {
        LstNotNeededModules.Visibility = _notNeededExpanded ? Visibility.Visible : Visibility.Collapsed;
        UiMotionHelper.AnimateChevronRotation(TxtNotNeededChevron, _notNeededExpanded);
    }

    private void BtnToggleNotNeeded_Click(object sender, RoutedEventArgs e)
    {
        _notNeededExpanded = !_notNeededExpanded;
        UpdateNotNeededExpansionVisuals();
    }

    private void ApplySegmentStyle(Button btn, bool active)
    {
        btn.Background = (Brush)FindResource(active ? "BgSegmentActive" : "BgRail");
        btn.BorderBrush = active ? (Brush)FindResource("BorderStrong") : Brushes.Transparent;
        btn.Foreground = (Brush)FindResource(active ? "TextPrimary" : "TextSecondary");
    }

    private void BtnTierRecommended_Click(object sender, RoutedEventArgs e) => SelectSegment(0);
    private void BtnTierOptional_Click(object sender, RoutedEventArgs e) => SelectSegment(1);
    private void BtnTierDirectX_Click(object sender, RoutedEventArgs e) => SelectSegment(2);

    private void BtnProfileMenu_Click(object sender, RoutedEventArgs e)
    {
        if (BtnProfileMenu.ContextMenu is not null)
        {
            BtnProfileMenu.ContextMenu.PlacementTarget = BtnProfileMenu;
            BtnProfileMenu.ContextMenu.IsOpen = true;
        }
    }

    private void BtnExportProfile_Click(object sender, RoutedEventArgs e) => ExportProfileRequested?.Invoke();
    private void BtnImportProfile_Click(object sender, RoutedEventArgs e) => ImportProfileRequested?.Invoke();
    private void BtnApplyRecommended_Click(object sender, RoutedEventArgs e) => ApplyRecommendedRequested?.Invoke();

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

    private void BtnScanGames_Click(object sender, RoutedEventArgs e) => ScanGamesRequested?.Invoke();
    private void BtnAddGameFolder_Click(object sender, RoutedEventArgs e) => AddGameFolderRequested?.Invoke();
    private void BtnAddManualGame_Click(object sender, RoutedEventArgs e) => AddManualGameRequested?.Invoke();

    private void BtnChangeExe_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
            ChangeGameExeRequested?.Invoke(id);
    }

    private void BtnRemoveManualGame_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
            RemoveManualGameRequested?.Invoke(id);
    }

    private void BtnToggleGameDgpu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
            ToggleGameDirectXFlagRequested?.Invoke(id, UserGpuPreferencesHelper.GpuPreferenceKey);
    }

    private void BtnToggleGameFlip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
            ToggleGameDirectXFlagRequested?.Invoke(id, UserGpuPreferencesHelper.SwapEffectUpgradeEnableKey);
    }

    private void BtnToggleGameAutoHdr_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
            ToggleGameDirectXFlagRequested?.Invoke(id, UserGpuPreferencesHelper.AutoHdrEnableKey);
    }
}
