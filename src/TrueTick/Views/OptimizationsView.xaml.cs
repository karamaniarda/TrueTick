using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrueTick.Services;

namespace TrueTick.Views;

public partial class OptimizationsView : UserControl
{
    private AppSession? _session;
    private int _renderPending;
    private ModuleTier _activeTier = ModuleTier.Recommended;
    private bool _notNeededExpanded;

    public event Action<string>? ApplyModuleRequested;
    public event Action<string>? RevertModuleRequested;
    public event Action<string>? ModuleInfoRequested;
    public event Action? ApplyRecommendedRequested;
    public event Action? ExportProfileRequested;
    public event Action? ImportProfileRequested;

    public OptimizationsView()
    {
        InitializeComponent();
        SelectTier(ModuleTier.Recommended);
    }

    public void BindSession(AppSession session)
    {
        if (_session is not null)
            _session.Changed -= OnSessionChanged;

        _session = session;
        _session.Changed += OnSessionChanged;
        RenderFromSession();
    }

    public void SelectTier(ModuleTier tier)
    {
        _activeTier = tier == ModuleTier.Optional ? ModuleTier.Optional : ModuleTier.Recommended;
        _notNeededExpanded = false;
        ApplyTierPillStyle(BtnTierRecommended, _activeTier == ModuleTier.Recommended);
        ApplyTierPillStyle(BtnTierOptional, _activeTier == ModuleTier.Optional);
        TxtTierGuidance.Text = _activeTier == ModuleTier.Recommended
            ? Strings.TierRecommendedGuidance
            : Strings.TierOptionalGuidance;
        RenderActiveTierModules();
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

        BtnTierRecommended.Content = Strings.TierPillFormat(Strings.TierRecommendedLabel, recCount);
        BtnTierOptional.Content = Strings.TierPillFormat(Strings.TierOptionalLabel, optCount);
        TxtTierGuidance.Text = _activeTier == ModuleTier.Recommended
            ? Strings.TierRecommendedGuidance
            : Strings.TierOptionalGuidance;

        int autoImprovable = mods.Count(m => m.Tier == ModuleTier.Recommended && m.AutoRecommended && !m.IsHkcuLocked && m.State == ModuleState.Improvable);
        BtnApplyRecommended.IsEnabled = autoImprovable > 0 && !_session.IsOperationBusy;
        BtnProfileMenu.IsEnabled = !_session.IsOperationBusy;
        BtnApplyRecommended.ToolTip = OptimizationEngine.BuildRecommendedApplyToolTip(mods);

        if (string.Equals(_session.BusyModuleId, "__bulk__", StringComparison.Ordinal))
            TxtApplyRecLabel.Text = Strings.ApplyingButton;
        else if (_session.RecentlyAppliedBulk)
            TxtApplyRecLabel.Text = Strings.AppliedCheckButton;
        else
            TxtApplyRecLabel.Text = autoImprovable > 0
                ? Strings.ApplyRecommendedCountFormat(autoImprovable)
                : Strings.AllRecommendedActiveButton;

        RenderActiveTierModules();
    }

    private void RenderActiveTierModules()
    {
        if (_session is null)
            return;

        var (primary, notNeeded) = ViewPresentationHelper.BuildPartitionedModuleCardViews(
            _session,
            _activeTier,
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

    private void UpdateNotNeededExpansionVisuals()
    {
        LstNotNeededModules.Visibility = _notNeededExpanded ? Visibility.Visible : Visibility.Collapsed;
        TxtNotNeededChevron.Text = _notNeededExpanded ? "\uE70E" : "\uE70D";
    }

    private void BtnToggleNotNeeded_Click(object sender, RoutedEventArgs e)
    {
        _notNeededExpanded = !_notNeededExpanded;
        UpdateNotNeededExpansionVisuals();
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

    private void BtnTierRecommended_Click(object sender, RoutedEventArgs e) => SelectTier(ModuleTier.Recommended);
    private void BtnTierOptional_Click(object sender, RoutedEventArgs e) => SelectTier(ModuleTier.Optional);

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
}
