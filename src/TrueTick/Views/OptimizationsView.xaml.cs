using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using TrueTick.Services;

namespace TrueTick.Views;

public partial class OptimizationsView : UserControl
{
    private AppSession? _session;
    private bool _needsRefresh = true;
    private bool _hasRenderedOnce;
    private int _renderPending;
    private int _activeSegment = -1; // 0 = Core Tweaks, 1 = Optional, 2 = Per-Game DirectX
    private bool _notNeededExpanded;
    private readonly HashSet<string> _animatedAppliedIds = new(StringComparer.OrdinalIgnoreCase);
    private bool _animatedBulkCheck;
    private readonly ScanButtonFeedbackController _scanGamesController;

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
        _scanGamesController = new ScanButtonFeedbackController(
            BtnScanGames,
            TxtScanGamesIcon,
            ViewboxScanGamesCheck,
            PathScanGamesCheck,
            TxtScanGamesLabel,
            () => Strings.GameLibraryScanButton,
            () => Strings.GameLibraryScanningButton,
            () => Strings.OverviewScanUpToDateButton,
            () => Strings.OverviewRescanHoverButton);
        IsVisibleChanged += OnIsVisibleChanged;
        Loaded += (_, _) => PositionSegmentPill(animate: false);
        SelectSegment(0, animate: false);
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

    public void SelectTier(ModuleTier tier) =>
        SelectSegment(tier == ModuleTier.Optional ? 1 : 0);

    public void SelectSegment(int segmentIndex, bool animate = true)
    {
        int clamped = Math.Clamp(segmentIndex, 0, 2);
        bool changed = _activeSegment != clamped;
        _activeSegment = clamped;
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
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => PositionSegmentPill(animate: animate && changed));
        if (animate && changed)
            UiMotionHelper.AnimatePanelSlide(isDirectX ? PanelDirectXGames : PanelModulesList);
    }

    private void PositionSegmentPill(bool animate)
    {
        if (!OptSegmentGrid.IsLoaded || _activeSegment < 0)
            return;

        Button activeBtn = _activeSegment switch
        {
            0 => BtnTierRecommended,
            1 => BtnTierOptional,
            _ => BtnTierDirectX
        };
        if (activeBtn.ActualWidth <= 0)
            return;

        try
        {
            double x = activeBtn.TransformToAncestor(OptSegmentGrid).Transform(new Point(0, 0)).X;
            UiMotionHelper.AnimateSlidingPill(OptSegmentPill, x, activeBtn.ActualWidth, animate);
        }
        catch { }
    }

    private void OptSegmentGrid_SizeChanged(object sender, SizeChangedEventArgs e) =>
        PositionSegmentPill(animate: false);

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
        {
            ViewboxApplyRecCheck.Visibility = Visibility.Collapsed;
            TxtApplyRecIcon.Visibility = Visibility.Visible;
            TxtApplyRecLabel.Text = Strings.ApplyingButton;
            _animatedBulkCheck = false;
        }
        else if (_session.RecentlyAppliedBulk)
        {
            TxtApplyRecIcon.Visibility = Visibility.Collapsed;
            ViewboxApplyRecCheck.Visibility = Visibility.Visible;
            TxtApplyRecLabel.Text = Strings.AppliedCheckButton.TrimStart('✓', ' ');
            if (!_animatedBulkCheck)
            {
                _animatedBulkCheck = true;
                UiMotionHelper.AnimateDrawCheckmark(PathApplyRecCheck);
            }
        }
        else
        {
            ViewboxApplyRecCheck.Visibility = Visibility.Collapsed;
            TxtApplyRecIcon.Visibility = Visibility.Visible;
            _animatedBulkCheck = false;
            TxtApplyRecLabel.Text = autoImprovable > 0
                ? Strings.ApplyRecommendedCountFormat(autoImprovable)
                : Strings.AllRecommendedActiveButton;
        }

        if (string.IsNullOrWhiteSpace(_session.RecentlyAppliedModuleId))
            _animatedAppliedIds.Clear();

        bool crossAccount = _session.Elevation.IsCrossAccountElevation;
        _scanGamesController.Sync(_session.IsScanningGames, busy);
        BtnAddGameFolder.IsEnabled = !_session.IsScanningGames && !busy && !crossAccount;
        BtnAddManualGame.IsEnabled = !_session.IsScanningGames && !busy && !crossAccount;

        RenderActiveSegmentContent();
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => PositionSegmentPill(animate: false));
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

        // Sanallaştırma-güvenli tek seferlik tik çizimi: yalnız görünür hedef satırda (Loaded'da değil!)
        if (!string.IsNullOrWhiteSpace(_session.RecentlyAppliedModuleId)
            && _animatedAppliedIds.Add(_session.RecentlyAppliedModuleId))
        {
            string targetId = _session.RecentlyAppliedModuleId;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => AnimateVisibleModuleCheckmark(primary, targetId));
        }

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
            BorderGamesEmpty.Visibility = Visibility.Visible;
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

        BorderGamesEmpty.Visibility = Visibility.Collapsed;
        LstInstalledGames.Visibility = Visibility.Visible;
        LstInstalledGames.ItemsSource = list;
    }

    private void AnimateVisibleModuleCheckmark(IReadOnlyList<ModuleCardView> items, string moduleId)
    {
        var item = items.FirstOrDefault(x => string.Equals(x.Id, moduleId, StringComparison.OrdinalIgnoreCase));
        if (item is null)
            return;

        if (LstActiveTierModules.ItemContainerGenerator.ContainerFromItem(item) is not DependencyObject container)
            return;

        var path = FindDescendantByName<Path>(container, "PathRowAppliedCheck");
        if (path is not null)
            UiMotionHelper.AnimateDrawCheckmark(path);
    }

    private static T? FindDescendantByName<T>(DependencyObject root, string name) where T : FrameworkElement
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T typed && string.Equals(typed.Name, name, StringComparison.Ordinal))
                return typed;
            var nested = FindDescendantByName<T>(child, name);
            if (nested is not null)
                return nested;
        }
        return null;
    }

    private void UpdateNotNeededExpansionVisuals()
    {
        bool wasHidden = LstNotNeededModules.Visibility != Visibility.Visible;
        LstNotNeededModules.Visibility = _notNeededExpanded ? Visibility.Visible : Visibility.Collapsed;
        UiMotionHelper.AnimateChevronRotation(TxtNotNeededChevron, _notNeededExpanded);
        if (_notNeededExpanded && wasHidden)
            UiMotionHelper.AnimatePanelSlide(LstNotNeededModules);
    }

    private void BtnToggleNotNeeded_Click(object sender, RoutedEventArgs e)
    {
        _notNeededExpanded = !_notNeededExpanded;
        UpdateNotNeededExpansionVisuals();
    }

    private void ApplySegmentStyle(Button btn, bool active)
    {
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

    private void BtnScanGames_Click(object sender, RoutedEventArgs e)
    {
        _scanGamesController.NotifyManualStart();
        ScanGamesRequested?.Invoke();
    }

    private void BtnAddGameFolder_Click(object sender, RoutedEventArgs e)
    {
        _scanGamesController.Invalidate();
        AddGameFolderRequested?.Invoke();
    }

    private void BtnAddManualGame_Click(object sender, RoutedEventArgs e)
    {
        _scanGamesController.Invalidate();
        AddManualGameRequested?.Invoke();
    }

    private void BtnChangeExe_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
        {
            _scanGamesController.Invalidate();
            ChangeGameExeRequested?.Invoke(id);
        }
    }

    private void BtnRemoveManualGame_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
        {
            _scanGamesController.Invalidate();
            RemoveManualGameRequested?.Invoke(id);
        }
    }

    private void BtnToggleGameDgpu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
        {
            _scanGamesController.Invalidate();
            ToggleGameDirectXFlagRequested?.Invoke(id, UserGpuPreferencesHelper.GpuPreferenceKey);
        }
    }

    private void BtnToggleGameFlip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
        {
            _scanGamesController.Invalidate();
            ToggleGameDirectXFlagRequested?.Invoke(id, UserGpuPreferencesHelper.SwapEffectUpgradeEnableKey);
        }
    }

    private void BtnToggleGameAutoHdr_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string id)
        {
            _scanGamesController.Invalidate();
            ToggleGameDirectXFlagRequested?.Invoke(id, UserGpuPreferencesHelper.AutoHdrEnableKey);
        }
    }
}
