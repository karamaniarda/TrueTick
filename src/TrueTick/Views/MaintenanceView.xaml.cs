using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrueTick.Services;

namespace TrueTick.Views;

public partial class MaintenanceView : UserControl
{
    private AppSession? _session;

    public event Action<string>? ApplyModuleRequested;
    public event Action<string>? RevertModuleRequested;
    public event Action<string>? ModuleInfoRequested;

    public MaintenanceView()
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

        var cards = ViewPresentationHelper.BuildModuleCardViews(
            _session,
            ModuleTier.Maintenance,
            key => (Brush)FindResource(key));

        TxtMaintSection.Text = Strings.TierPillFormat(Strings.MaintenanceSectionTitle, cards.Count);
        TxtMaintEmpty.Visibility = cards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        LstMaintenanceModules.ItemsSource = cards;
    }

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
