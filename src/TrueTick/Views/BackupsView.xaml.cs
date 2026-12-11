using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TrueTick.Services;

namespace TrueTick.Views;

public partial class BackupsView : UserControl
{
    private AppSession? _session;

    public event Action<BackupRowView?>? RestoreSelectedRequested;
    public event Action? RestoreAllRequested;

    public BackupsView()
    {
        InitializeComponent();
    }

    public void BindSession(AppSession session)
    {
        if (_session is not null)
            _session.Changed -= OnSessionChanged;

        _session = session;
        _session.Changed += OnSessionChanged;
        RefreshBackups();
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
            return;
        if (Dispatcher.CheckAccess())
            RefreshBackups();
        else
            Dispatcher.Invoke(RefreshBackups);
    }

    public void RefreshBackups()
    {
        if (_session is null)
            return;

        string? previousSelectedPath = (LstBackups.SelectedItem as BackupRowView)?.FilePath;

        string dir = _session.BackupManager.BackupsDirectory;
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localApp) && dir.StartsWith(localApp, StringComparison.OrdinalIgnoreCase))
            TxtBackupsPath.Text = "%LOCALAPPDATA%" + dir[localApp.Length..];
        else
            TxtBackupsPath.Text = BackupManager.SanitizeProfilePath(dir);

        var neutralFg = (Brush)FindResource("StatusNeutralFg");
        var neutralBg = (Brush)FindResource("StatusNeutralBg");
        var warnFg = (Brush)FindResource("StatusWarnFg");
        var warnBg = (Brush)FindResource("StatusWarnBg");

        var list = _session.BackupManager.ListBackups()
            .OrderBy(b => b.IsRestored ? 1 : 0)
            .ThenByDescending(b => b.CreatedAt)
            .Select(b =>
            {
                string baseSub = b.ModuleId is "recommended_bundle" or "profile_bundle" or "drift_repair_bundle"
                    ? $"{b.ModuleTitle} • {b.FileName}"
                    : b.FileName;
                string subtitle = b.RestoredAt.HasValue
                    ? $"{baseSub} • {Strings.BackupsRestoredAtFormat(b.RestoredAt.Value)}"
                    : baseSub;

                string badgeText = b.IsRestored
                    ? Strings.BackupsArchiveRestoredBadge
                    : (b.IsPartiallyRestored ? Strings.BackupsPartiallyRestoredBadge : string.Empty);

                return new BackupRowView(
                    FilePath: b.FilePath,
                    FileName: b.FileName,
                    ReadableModules: string.IsNullOrWhiteSpace(b.ModulesSummary) ? b.ModuleTitle : b.ModulesSummary,
                    SubtleSubtitle: subtitle,
                    MetaText: Strings.BackupsRowMetaFormat(b.ItemCount, b.CreatedAt),
                    IsRestored: b.IsRestored,
                    StatusBadgeText: badgeText,
                    StatusBadgeVisibility: string.IsNullOrEmpty(badgeText) ? Visibility.Collapsed : Visibility.Visible,
                    StatusBadgeForeground: b.IsRestored ? neutralFg : warnFg,
                    StatusBadgeBackground: b.IsRestored ? neutralBg : warnBg,
                    RowOpacity: b.IsRestored ? 0.62 : 1.0);
            })
            .ToList();

        bool anyBusy = _session.BusyModuleId is not null;
        bool hasActiveBackups = list.Any(r => !r.IsRestored);
        LstBackups.ItemsSource = list;
        TxtBackupsEmpty.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        BtnRestoreSelected.IsEnabled = list.Count > 0 && !anyBusy;
        BtnRestoreAll.IsEnabled = hasActiveBackups && !anyBusy;

        if (list.Count == 0)
        {
            LstBackupDiff.ItemsSource = null;
            TxtBackupDiffHeader.Text = Strings.BackupsPreviewEmpty;
            return;
        }

        if (!string.IsNullOrWhiteSpace(previousSelectedPath))
        {
            var match = list.FirstOrDefault(r => string.Equals(r.FilePath, previousSelectedPath, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                LstBackups.SelectedItem = match;
                var diffs = _session.BackupManager.InspectBackupDiff(match.FilePath);
                LstBackupDiff.ItemsSource = diffs;
                TxtBackupDiffHeader.Text = Strings.BackupsPreviewHeaderFormat(match.ReadableModules, diffs.Count);
                return;
            }
        }

        LstBackupDiff.ItemsSource = null;
        TxtBackupDiffHeader.Text = Strings.BackupsPreviewSelect;
    }

    private void LstBackups_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_session is null)
            return;

        if (LstBackups.SelectedItem is not BackupRowView selected)
        {
            LstBackupDiff.ItemsSource = null;
            TxtBackupDiffHeader.Text = Strings.BackupsPreviewSelect;
            return;
        }

        var diffs = _session.BackupManager.InspectBackupDiff(selected.FilePath);
        LstBackupDiff.ItemsSource = diffs;
        TxtBackupDiffHeader.Text = Strings.BackupsPreviewHeaderFormat(selected.ReadableModules, diffs.Count);
    }

    private void BtnRestoreSelected_Click(object sender, RoutedEventArgs e) =>
        RestoreSelectedRequested?.Invoke(LstBackups.SelectedItem as BackupRowView);

    private void BtnRestoreAll_Click(object sender, RoutedEventArgs e) =>
        RestoreAllRequested?.Invoke();
}
