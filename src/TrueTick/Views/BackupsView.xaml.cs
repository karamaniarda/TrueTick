using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TrueTick.Services;

namespace TrueTick.Views;

public partial class BackupsView : UserControl
{
    private AppSession? _session;
    private bool _needsRefresh = true;
    private int _sessionRefreshPending;
    private int _refreshVersion;
    private int _diffVersion;
    private CancellationTokenSource? _refreshCts;
    private CancellationTokenSource? _diffCts;
    private bool _suppressSelectionChanged;
    private readonly DispatcherTimer _restoreBadgeTimer;

    public event Action<BackupRowView?>? RestoreSelectedRequested;
    public event Action? RestoreAllRequested;
    public event Action<string>? RevertSingleModuleRequested;

    public BackupsView()
    {
        InitializeComponent();
        IsVisibleChanged += OnIsVisibleChanged;
        _restoreBadgeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.2) };
        _restoreBadgeTimer.Tick += (_, _) =>
        {
            _restoreBadgeTimer.Stop();
            BadgeRestoreDone.Visibility = Visibility.Collapsed;
        };
    }

    public void ShowRestoreSuccessFeedback()
    {
        BadgeRestoreDone.Visibility = Visibility.Visible;
        UiMotionHelper.AnimateFadeIn(BadgeRestoreDone, 140);
        UiMotionHelper.AnimateDrawCheckmark(PathRestoreDoneCheck);
        _restoreBadgeTimer.Stop();
        _restoreBadgeTimer.Start();
    }

    public void BindSession(AppSession session)
    {
        if (_session is not null)
            _session.Changed -= OnSessionChanged;

        _session = session;
        _session.Changed += OnSessionChanged;
        _needsRefresh = true;
        if (IsVisible)
            RefreshBackups();
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible && _needsRefresh && _session is not null)
            RefreshBackups();
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
            return;
        if (Interlocked.Exchange(ref _sessionRefreshPending, 1) != 0)
            return;

        _ = Dispatcher.InvokeAsync(() =>
        {
            Interlocked.Exchange(ref _sessionRefreshPending, 0);
            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
                return;
            if (!IsVisible)
            {
                _needsRefresh = true;
                return;
            }
            RefreshBackups();
        });
    }

    public void RefreshBackups()
    {
        if (_session is null)
            return;
        if (!IsVisible)
        {
            _needsRefresh = true;
            return;
        }

        _needsRefresh = false;
        var session = _session;
        string? previousSelectedPath = (LstBackups.SelectedItem as BackupRowView)?.FilePath;
        bool anyBusy = session.IsOperationBusy;

        string dir = session.BackupManager.BackupsDirectory;
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localApp) && dir.StartsWith(localApp, StringComparison.OrdinalIgnoreCase))
            TxtBackupsPath.Text = "%LOCALAPPDATA%" + dir[localApp.Length..];
        else
            TxtBackupsPath.Text = BackupManager.SanitizeProfilePath(dir);

        var neutralFg = (Brush)FindResource("StatusNeutralFg");
        var neutralBg = (Brush)FindResource("StatusNeutralBg");
        var warnFg = (Brush)FindResource("StatusWarnFg");
        var warnBg = (Brush)FindResource("StatusWarnBg");

        int version = Interlocked.Increment(ref _refreshVersion);
        _refreshCts?.Cancel();
        _refreshCts?.Dispose();
        var cts = new CancellationTokenSource();
        _refreshCts = cts;
        var ct = cts.Token;

        _ = Task.Run(() =>
        {
            if (ct.IsCancellationRequested)
                return;

            var backups = session.BackupManager.ListBackups()
                .OrderBy(b => b.IsRestored ? 1 : 0)
                .ThenByDescending(b => b.CreatedAt)
                .ToList();

            if (ct.IsCancellationRequested)
                return;

            var matchedBackup = !string.IsNullOrWhiteSpace(previousSelectedPath)
                ? backups.FirstOrDefault(b => string.Equals(b.FilePath, previousSelectedPath, StringComparison.OrdinalIgnoreCase))
                : null;

            IReadOnlyList<BackupDiffRow>? preloadedDiffs = matchedBackup is not null
                ? session.BackupManager.InspectBackupDiff(matchedBackup.FilePath)
                : null;

            if (ct.IsCancellationRequested || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
                return;

            _ = Dispatcher.InvokeAsync(() =>
            {
                if (ct.IsCancellationRequested || version != Volatile.Read(ref _refreshVersion)
                    || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished || _session is null)
                    return;

                bool currentBusy = _session.IsOperationBusy || anyBusy;
                var list = backups.Select(b =>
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
                }).ToList();

                bool hasActiveBackups = list.Any(r => !r.IsRestored);
                _suppressSelectionChanged = true;
                try
                {
                    LstBackups.ItemsSource = list;
                    TxtBackupsEmpty.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                    BtnRestoreSelected.IsEnabled = list.Count > 0 && !currentBusy;
                    BtnRestoreAll.IsEnabled = hasActiveBackups && !currentBusy;

                    if (list.Count == 0)
                    {
                        LstBackupDiffGroups.ItemsSource = null;
                        TxtBackupDiffHeader.Text = Strings.BackupsPreviewEmpty;
                        return;
                    }

                    if (matchedBackup is not null)
                    {
                        var match = list.FirstOrDefault(r => string.Equals(r.FilePath, matchedBackup.FilePath, StringComparison.OrdinalIgnoreCase));
                        if (match is not null && preloadedDiffs is not null)
                        {
                            LstBackups.SelectedItem = match;
                            LstBackupDiffGroups.ItemsSource = BuildGroupedDiffViews(preloadedDiffs, _session, currentBusy, match.IsRestored);
                            TxtBackupDiffHeader.Text = Strings.BackupsPreviewHeaderFormat(match.ReadableModules, preloadedDiffs.Count);
                            return;
                        }
                    }

                    LstBackupDiffGroups.ItemsSource = null;
                    TxtBackupDiffHeader.Text = Strings.BackupsPreviewSelect;
                }
                finally
                {
                    _suppressSelectionChanged = false;
                }
            });
        }, ct);
    }

    private void LstBackups_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionChanged || _session is null)
            return;

        if (LstBackups.SelectedItem is not BackupRowView selected)
        {
            LstBackupDiffGroups.ItemsSource = null;
            TxtBackupDiffHeader.Text = Strings.BackupsPreviewSelect;
            return;
        }

        var session = _session;
        int diffVersion = Interlocked.Increment(ref _diffVersion);
        _diffCts?.Cancel();
        _diffCts?.Dispose();
        var cts = new CancellationTokenSource();
        _diffCts = cts;
        var ct = cts.Token;

        _ = Task.Run(() =>
        {
            if (ct.IsCancellationRequested)
                return;

            var diffs = session.BackupManager.InspectBackupDiff(selected.FilePath);
            if (ct.IsCancellationRequested || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
                return;

            _ = Dispatcher.InvokeAsync(() =>
            {
                if (ct.IsCancellationRequested || diffVersion != Volatile.Read(ref _diffVersion)
                    || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished || _session is null)
                    return;

                LstBackupDiffGroups.ItemsSource = BuildGroupedDiffViews(diffs, _session, _session.IsOperationBusy, selected.IsRestored);
                TxtBackupDiffHeader.Text = Strings.BackupsPreviewHeaderFormat(selected.ReadableModules, diffs.Count);
                UiMotionHelper.AnimateFadeIn(LstBackupDiffGroups, 110);
            });
        }, ct);
    }

    private static List<BackupDiffGroupView> BuildGroupedDiffViews(
        IReadOnlyList<BackupDiffRow> diffs,
        AppSession session,
        bool isBusy,
        bool isBackupArchivedRestored)
    {
        var registered = session.Engine.RegisteredModuleIds;
        var groups = diffs
            .GroupBy(r => string.IsNullOrWhiteSpace(r.SourceModuleId) ? string.Empty : r.SourceModuleId.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                string modId = g.Key;
                bool isRegisteredMod = !string.IsNullOrWhiteSpace(modId) && registered.Contains(modId);
                string title = isRegisteredMod
                    ? ModuleLocalization.TranslateModuleTitle(modId, modId)
                    : (string.IsNullOrWhiteSpace(modId) ? Strings.BackupsGroupOtherLabel : modId);

                bool canRevert = isRegisteredMod && !isBusy && !isBackupArchivedRestored;
                if (canRevert && session.TryGetModule(modId, out var status) && status is not null && status.IsHkcuLocked)
                    canRevert = false;

                return new BackupDiffGroupView(
                    ModuleId: modId,
                    GroupTitle: $"{title} ({g.Count()})",
                    CanRevertModule: canRevert,
                    RevertButtonVisibility: isRegisteredMod ? Visibility.Visible : Visibility.Collapsed,
                    Rows: g.ToList());
            })
            .ToList();

        return groups;
    }

    private void BtnRestoreSelected_Click(object sender, RoutedEventArgs e) =>
        RestoreSelectedRequested?.Invoke(LstBackups.SelectedItem as BackupRowView);

    private void BtnRestoreAll_Click(object sender, RoutedEventArgs e) =>
        RestoreAllRequested?.Invoke();

    private void BtnRevertSingleModule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string moduleId && !string.IsNullOrWhiteSpace(moduleId))
            RevertSingleModuleRequested?.Invoke(moduleId);
    }
}
