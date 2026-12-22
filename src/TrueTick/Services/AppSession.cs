namespace TrueTick.Services;

public sealed record InitialRecommendationModuleItem(
    string ModuleId,
    string FallbackTitle
);

public sealed record InitialPriorityActionItem(
    string Key,
    string? TargetName = null,
    int? Count = null,
    int? CurrentHz = null,
    int? TargetHz = null,
    string? FallbackTitle = null,
    string? FallbackDetail = null
);

public sealed record InitialRecommendationSnapshot(
    DateTime CapturedAt,
    IReadOnlyList<InitialPriorityActionItem> PriorityActions,
    IReadOnlyList<InitialRecommendationModuleItem> ImprovableRecommendedModules
);

public sealed record SessionHistoryEntry(
    DateTime Timestamp,
    string Target,
    string Summary,
    bool Success
);

public sealed record DiagnosticReportSessionContext(
    InitialRecommendationSnapshot? InitialRecommendations,
    IReadOnlyList<SessionHistoryEntry> AppliedActions,
    IReadOnlyList<SessionHistoryEntry> RevertedActions,
    IReadOnlyList<string> RecentLogLines
);

/// <summary>
/// Sekmeler arasında paylaşılan ince oturum katmanı.
/// MainWindow'a bağımlı değildir; doğrudan birim testleriyle doğrulanabilir.
/// </summary>
public sealed class AppSession
{
    private readonly Dictionary<ModuleTier, List<string>> _cachedTierOrder = new();
    private Dictionary<string, OptimizationModuleStatus> _moduleMap = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _initialModuleFingerprints = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _netChangedModuleIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _pendingRebootModuleIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<SessionHistoryEntry> _appliedHistory = new();
    private readonly List<SessionHistoryEntry> _revertedHistory = new();
    private readonly List<string> _sessionLogLines = new();
    private readonly object _historySync = new();

    public AppSession()
        : this(new BackupManager())
    {
    }

    public AppSession(BackupManager backupManager, OptimizationEngine? engine = null)
    {
        BackupManager = backupManager ?? throw new ArgumentNullException(nameof(backupManager));
        Engine = engine ?? new OptimizationEngine(BackupManager);
    }

    public BackupManager BackupManager { get; }
    public OptimizationEngine Engine { get; }
    public ElevationContext Elevation => Engine.ActiveElevation;

    public HardwareSnapshot? Hardware { get; private set; }
    public IReadOnlyList<OptimizationModuleStatus> Modules { get; private set; } = Array.Empty<OptimizationModuleStatus>();
    public IReadOnlyDictionary<string, OptimizationModuleStatus> ModuleMap => _moduleMap;
    public OverviewBriefing? Briefing { get; private set; }
    public IReadOnlyList<InstalledGameEntry> InstalledGames { get; private set; } = Array.Empty<InstalledGameEntry>();
    public string? SelectedGameId { get; private set; }
    public GameReadinessReport? LastReadinessReport { get; private set; }
    public bool IsScanningGames { get; private set; }
    public bool IsCheckingReadiness { get; private set; }
    public StartupAuditSnapshot? StartupAudit { get; private set; }
    public bool IsScanningStartup { get; private set; }
    public IReadOnlyList<MsiDeviceDiagnostic> MsiDiagnostics { get; private set; } = Array.Empty<MsiDeviceDiagnostic>();
    public bool IsScanningMsi { get; private set; }
    public SystemHealthProgress? HealthProgress { get; private set; }
    public SystemHealthResult? LastHealthResult { get; private set; }
    public bool CanOfferHealthRepair { get; private set; }
    public bool IsHealthBusy => HealthProgress is not null && HealthProgress.Mode != SystemHealthOperationMode.Idle;
    public MousePollingResult? LastMousePollingResult { get; private set; }
    public MousePollingResult? MousePollingBaseline { get; private set; }
    public bool IsMouseTesting { get; private set; }
    public int MouseTestRemainingSeconds { get; private set; }
    public TimerJitterResult? LastTimerJitterResult { get; private set; }
    public TimerJitterResult? TimerJitterBaseline { get; private set; }
    public bool IsTimerJitterTesting { get; private set; }
    public TimerJitterProgress? LastTimerJitterProgress { get; private set; }
    public EventAndDriverDiagnosticReport? LastEventDriverReport { get; private set; }
    public bool IsScanningEventDriver { get; private set; }
    public TimerResolutionSnapshot? LastTimerResolution { get; private set; }
    public GatewayPingResult? LastGatewayPingResult { get; private set; }
    public bool IsPingingGateway { get; private set; }
    public ReBarStatus? LastReBarStatus { get; private set; }
    public IReadOnlyList<string> LastProofLines { get; private set; } = Array.Empty<string>();
    public InitialRecommendationSnapshot? InitialRecommendations { get; private set; }
    public IReadOnlyList<SessionHistoryEntry> AppliedHistory
    {
        get { lock (_historySync) return _appliedHistory.ToList(); }
    }
    public IReadOnlyList<SessionHistoryEntry> RevertedHistory
    {
        get { lock (_historySync) return _revertedHistory.ToList(); }
    }

    public bool IsScanning { get; private set; }
    public bool PendingReboot { get; private set; }
    public IReadOnlyCollection<string> NetChangedModuleIds => _netChangedModuleIds;
    public IReadOnlyCollection<string> PendingRebootModuleIds => _pendingRebootModuleIds;
    public string? BusyModuleId { get; private set; }
    public bool IsBusyRevert { get; private set; }
    public bool IsOperationBusy => BusyModuleId is not null || IsScanning || IsHealthBusy;
    public string? RecentlyAppliedModuleId { get; private set; }
    public bool RecentlyAppliedBulk { get; private set; }

    public event EventHandler? Changed;

    public void UpdateSnapshot(
        HardwareSnapshot hardware,
        IReadOnlyList<OptimizationModuleStatus> modules,
        bool recomputeSortOrder = true)
    {
        Hardware = hardware ?? throw new ArgumentNullException(nameof(hardware));
        Modules = modules ?? throw new ArgumentNullException(nameof(modules));

        var map = new Dictionary<string, OptimizationModuleStatus>(Modules.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var m in Modules)
            map[m.Id] = m;
        _moduleMap = map;

        if (recomputeSortOrder || _cachedTierOrder.Count == 0)
            RebuildCachedTierOrder(Modules);

        UpdateNetPendingRebootFromSnapshot(Modules);

        Briefing = AdvisorEngine.BuildOverviewBriefing(Hardware, Modules, Elevation);

        if (InitialRecommendations is null)
        {
            var initialModules = Modules
                .Where(m => m.Tier == ModuleTier.Recommended && m.AutoRecommended && !m.IsHkcuLocked && m.State == ModuleState.Improvable)
                .Select(m => new InitialRecommendationModuleItem(m.Id, m.Title))
                .ToList();
            var initialActions = Briefing.PriorityActions
                .Select(a => new InitialPriorityActionItem(
                    Key: a.Key,
                    TargetName: a.TargetFriendlyName ?? a.TargetDeviceName,
                    Count: a.Count,
                    CurrentHz: a.CurrentHz,
                    TargetHz: a.TargetHz,
                    FallbackTitle: a.RawTitle ?? a.Title,
                    FallbackDetail: a.RawDetail ?? a.Detail))
                .ToList();
            InitialRecommendations = new InitialRecommendationSnapshot(
                CapturedAt: Hardware.ScannedAt,
                PriorityActions: initialActions,
                ImprovableRecommendedModules: initialModules);
        }

        RaiseChanged();
    }

    public void RecordAppliedAction(string target, string summary, bool success = true)
    {
        if (string.IsNullOrWhiteSpace(target)) return;
        lock (_historySync)
        {
            _appliedHistory.Add(new SessionHistoryEntry(DateTime.Now, target, summary, success));
        }
    }

    public void RecordRevertedAction(string target, string summary, bool success = true)
    {
        if (string.IsNullOrWhiteSpace(target)) return;
        lock (_historySync)
        {
            _revertedHistory.Add(new SessionHistoryEntry(DateTime.Now, target, summary, success));
        }
    }

    public void AppendSessionLogLine(string formattedLine)
    {
        if (string.IsNullOrWhiteSpace(formattedLine)) return;
        lock (_historySync)
        {
            _sessionLogLines.Add(formattedLine);
            if (_sessionLogLines.Count > 300)
                _sessionLogLines.RemoveAt(0);
        }
    }

    public void AppendOrFoldSessionLogLine(string baseMessage, DateTime timestamp)
    {
        if (string.IsNullOrWhiteSpace(baseMessage)) return;
        lock (_historySync)
        {
            AppendOrFoldLogLineCore(_sessionLogLines, baseMessage, timestamp, 300);
        }
    }

    internal static bool AppendOrFoldLogLineCore(IList<string> lines, string baseMessage, DateTime timestamp, int maxLines = 300)
    {
        string prefix = $"[{timestamp:HH:mm:ss}] ";
        if (lines.Count > 0)
        {
            string last = lines[^1];
            int bracketEnd = last.IndexOf("] ", StringComparison.Ordinal);
            if (bracketEnd > 0 && bracketEnd + 2 < last.Length)
            {
                string lastBody = last[(bracketEnd + 2)..];
                if (string.Equals(lastBody, baseMessage, StringComparison.Ordinal))
                {
                    lines[^1] = $"{prefix}{baseMessage} (x2)";
                    return true;
                }

                string repeatPrefix = baseMessage + " (x";
                if (lastBody.StartsWith(repeatPrefix, StringComparison.Ordinal)
                    && lastBody.EndsWith(")", StringComparison.Ordinal))
                {
                    string numStr = lastBody[repeatPrefix.Length..^1];
                    if (int.TryParse(numStr, out int count) && count >= 2)
                    {
                        lines[^1] = $"{prefix}{baseMessage} (x{count + 1})";
                        return true;
                    }
                }
            }
        }

        lines.Add($"{prefix}{baseMessage}");
        if (lines.Count > maxLines)
            lines.RemoveAt(0);
        return false;
    }

    public void ClearSessionLogLines()
    {
        lock (_historySync)
            _sessionLogLines.Clear();
    }

    public IReadOnlyList<string> GetRecentSessionLogLines(int maxLines = 60)
    {
        int cap = Math.Clamp(maxLines, 1, 300);
        lock (_historySync)
        {
            if (_sessionLogLines.Count <= cap)
                return _sessionLogLines.ToList();
            return _sessionLogLines.Skip(_sessionLogLines.Count - cap).ToList();
        }
    }

    public DiagnosticReportSessionContext BuildReportSessionContext(int maxLogLines = 60) =>
        new(
            InitialRecommendations: InitialRecommendations,
            AppliedActions: AppliedHistory,
            RevertedActions: RevertedHistory,
            RecentLogLines: GetRecentSessionLogLines(maxLogLines));

    public bool TryGetModule(string moduleId, out OptimizationModuleStatus? status)
    {
        if (string.IsNullOrWhiteSpace(moduleId))
        {
            status = null;
            return false;
        }
        return _moduleMap.TryGetValue(moduleId, out status);
    }

    public List<OptimizationModuleStatus> GetOrderedModulesForTier(ModuleTier tier)
    {
        var tierMods = Modules.Where(m => m.Tier == tier).ToList();
        if (_cachedTierOrder.TryGetValue(tier, out var orderList) && orderList.Count > 0)
        {
            var rankMap = new Dictionary<string, int>(orderList.Count, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < orderList.Count; i++)
                rankMap[orderList[i]] = i;

            return tierMods
                .OrderBy(m => rankMap.TryGetValue(m.Id, out int r) ? r : int.MaxValue)
                .ToList();
        }

        return OptimizationEngine.OrderTierModulesForScan(tierMods);
    }

    public (int Ready, int Total) GetSafeBaselineProgress() =>
        OptimizationEngine.CalculateSafeBaselineProgress(Modules);

    public List<OptimizationModuleStatus> GetDriftedModules() =>
        Modules.Where(m => m.IsDrifted && m.Tier != ModuleTier.Maintenance && !m.IsHkcuLocked).ToList();

    public ModuleAdvice ClassifyModule(OptimizationModuleStatus module) =>
        AdvisorEngine.ClassifyModule(module, Hardware);

    public void SetScanning(bool isScanning)
    {
        if (IsScanning == isScanning)
            return;
        IsScanning = isScanning;
        RaiseChanged();
    }

    public void SetBusy(string? busyModuleId, bool isRevert = false)
    {
        BusyModuleId = busyModuleId;
        IsBusyRevert = isRevert;
        RaiseChanged();
    }

    public bool IsModulePendingReboot(string moduleId) =>
        !string.IsNullOrWhiteSpace(moduleId) && _pendingRebootModuleIds.Contains(moduleId);

    /// <summary>
    /// Bir modülün dil-bağımsız (TR/EN kanonikleştirilmiş) durum + kayıt değeri parmak izini üretir.
    /// Başlangıç snapshot'ına göre net yeniden başlatma farkı bu özet üzerinden deterministik hesaplanır.
    /// </summary>
    public static string BuildModuleRebootFingerprint(OptimizationModuleStatus module)
    {
        ArgumentNullException.ThrowIfNull(module);
        if (module.DiffRows is null || module.DiffRows.Count == 0)
            return module.State.ToString();

        var parts = new string[module.DiffRows.Count];
        for (int i = 0; i < module.DiffRows.Count; i++)
        {
            var r = module.DiffRows[i];
            string src = (r.SourcePath ?? string.Empty).Trim();
            string lbl = ModuleLocalization.TranslateCommonLabel((r.Label ?? string.Empty).Trim());
            string cur = ModuleLocalization.TranslateCommonValue((r.CurrentValue ?? string.Empty).Trim());
            parts[i] = $"{src}|{lbl}={cur}";
        }
        return $"{module.State}||{string.Join(";;", parts)}";
    }

    private void UpdateNetPendingRebootFromSnapshot(IReadOnlyList<OptimizationModuleStatus> modules)
    {
        if (_initialModuleFingerprints.Count == 0)
        {
            foreach (var m in modules)
            {
                if (m.Tier != ModuleTier.Maintenance)
                    _initialModuleFingerprints[m.Id] = BuildModuleRebootFingerprint(m);
            }
            _netChangedModuleIds.Clear();
            _pendingRebootModuleIds.Clear();
            PendingReboot = false;
            return;
        }

        _netChangedModuleIds.Clear();
        _pendingRebootModuleIds.Clear();
        foreach (var m in modules)
        {
            if (m.Tier == ModuleTier.Maintenance)
                continue;

            string currentFp = BuildModuleRebootFingerprint(m);
            if (_initialModuleFingerprints.TryGetValue(m.Id, out string? baselineFp))
            {
                if (!string.Equals(baselineFp, currentFp, StringComparison.Ordinal))
                {
                    _netChangedModuleIds.Add(m.Id);
                    if (OptimizationEngine.RequiresRebootForModule(m.Id))
                        _pendingRebootModuleIds.Add(m.Id);
                }
            }
            else
            {
                _initialModuleFingerprints[m.Id] = currentFp;
            }
        }

        PendingReboot = _pendingRebootModuleIds.Count > 0;
    }

    public string BuildPendingRebootCloseBody()
    {
        var sb = new System.Text.StringBuilder(Strings.PendingRebootCloseBody);

        var rebootTitles = ResolveOrderedModuleTitles(_pendingRebootModuleIds);
        if (rebootTitles.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine();
            sb.AppendLine(Strings.PendingRebootCloseModulesHeader);
            int showCount = Math.Min(5, rebootTitles.Count);
            for (int i = 0; i < showCount; i++)
                sb.AppendLine($"• {rebootTitles[i]}");
            if (rebootTitles.Count > showCount)
                sb.AppendLine($"•{Strings.PendingRebootCloseMoreFormat(rebootTitles.Count - showCount)}");
        }

        // Kesin kural: Etki özeti YALNIZCA oturumda net olarak kalıcı değişmiş (geri alınmamış) modüllerden üretilir.
        var impactNotes = new List<string>();
        foreach (var m in Modules)
        {
            if (m.Tier == ModuleTier.Maintenance || !_netChangedModuleIds.Contains(m.Id))
                continue;

            string? note = CleanTradeoffNote(m.TradeoffNote);
            if (string.IsNullOrWhiteSpace(note))
                continue;

            string title = ModuleLocalization.TranslateModuleTitle(m.Id, m.Title);
            impactNotes.Add($"• {title}: {note}");
            if (impactNotes.Count >= 3)
                break;
        }

        if (impactNotes.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine();
            sb.AppendLine(Strings.PendingRebootCloseImpactHeader);
            foreach (string line in impactNotes)
                sb.AppendLine(line);
        }

        return sb.ToString().TrimEnd();
    }

    public string? BuildPostActionToolTip()
    {
        if (_pendingRebootModuleIds.Count > 0)
        {
            var rebootTitles = ResolveOrderedModuleTitles(_pendingRebootModuleIds);
            if (rebootTitles.Count == 0) return null;
            int showCount = Math.Min(6, rebootTitles.Count);
            var lines = rebootTitles.Take(showCount).Select(t => $"• {t}").ToList();
            if (rebootTitles.Count > showCount)
                lines.Add($"•{Strings.PendingRebootCloseMoreFormat(rebootTitles.Count - showCount)}");
            return $"{Strings.PendingRebootCloseModulesHeader}\n{string.Join("\n", lines)}";
        }

        if (_netChangedModuleIds.Count > 0)
        {
            var changedTitles = ResolveOrderedModuleTitles(_netChangedModuleIds);
            if (changedTitles.Count == 0) return null;
            int showCount = Math.Min(6, changedTitles.Count);
            var lines = changedTitles.Take(showCount).Select(t => $"• {t}").ToList();
            if (changedTitles.Count > showCount)
                lines.Add($"•{Strings.PendingRebootCloseMoreFormat(changedTitles.Count - showCount)}");
            return $"{Strings.PostActionAppliedModulesHeader}\n{string.Join("\n", lines)}";
        }

        return null;
    }

    private List<string> ResolveOrderedModuleTitles(HashSet<string> moduleIds)
    {
        var titles = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var m in Modules)
        {
            if (moduleIds.Contains(m.Id) && seen.Add(m.Id))
                titles.Add(ModuleLocalization.TranslateModuleTitle(m.Id, m.Title));
        }

        foreach (string id in moduleIds)
        {
            if (seen.Add(id))
                titles.Add(ModuleLocalization.TranslateModuleTitle(id, id));
        }

        return titles;
    }

    private static string? CleanTradeoffNote(string? rawNote)
    {
        if (string.IsNullOrWhiteSpace(rawNote))
            return null;

        string trimmed = rawNote.Trim();
        string[] prefixes = { "Ödünleşim:", "Tradeoff:", "Trade-off:" };
        foreach (string prefix in prefixes)
        {
            if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed[prefix.Length..].Trim();
                break;
            }
        }

        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }

    public void SetPendingReboot(bool pendingReboot)
    {
        if (PendingReboot == pendingReboot)
            return;
        PendingReboot = pendingReboot;
        if (!pendingReboot)
            _pendingRebootModuleIds.Clear();
        RaiseChanged();
    }

    public void SetRecentApplied(string? moduleId, bool isBulk)
    {
        RecentlyAppliedModuleId = moduleId;
        RecentlyAppliedBulk = isBulk;
        RaiseChanged();
    }

    public void SetLastProofLines(IReadOnlyList<string>? proofLines)
    {
        LastProofLines = proofLines ?? Array.Empty<string>();
        RaiseChanged();
    }

    public InstalledGameEntry? GetSelectedGame()
    {
        if (InstalledGames.Count == 0)
            return null;

        if (!string.IsNullOrWhiteSpace(SelectedGameId))
        {
            var found = InstalledGames.FirstOrDefault(g =>
                string.Equals(g.Id, SelectedGameId, StringComparison.OrdinalIgnoreCase));
            if (found is not null)
                return found;
        }

        return InstalledGames[0];
    }

    public void UpdateInstalledGames(IReadOnlyList<InstalledGameEntry> games, string? preferredSelectedId = null)
    {
        InstalledGames = games ?? Array.Empty<InstalledGameEntry>();
        if (!string.IsNullOrWhiteSpace(preferredSelectedId)
            && InstalledGames.Any(g => string.Equals(g.Id, preferredSelectedId, StringComparison.OrdinalIgnoreCase)))
        {
            SelectedGameId = preferredSelectedId;
        }
        else if (string.IsNullOrWhiteSpace(SelectedGameId)
            || !InstalledGames.Any(g => string.Equals(g.Id, SelectedGameId, StringComparison.OrdinalIgnoreCase)))
        {
            SelectedGameId = InstalledGames.Count > 0 ? InstalledGames[0].Id : null;
        }
        RaiseChanged();
    }

    public void SelectGame(string? gameId)
    {
        if (string.Equals(SelectedGameId, gameId, StringComparison.OrdinalIgnoreCase))
            return;
        SelectedGameId = gameId;
        RaiseChanged();
    }

    public void SetReadinessReport(GameReadinessReport? report)
    {
        LastReadinessReport = report;
        RaiseChanged();
    }

    public void SetScanningGames(bool scanning)
    {
        if (IsScanningGames == scanning) return;
        IsScanningGames = scanning;
        RaiseChanged();
    }

    public void SetCheckingReadiness(bool checking)
    {
        if (IsCheckingReadiness == checking) return;
        IsCheckingReadiness = checking;
        RaiseChanged();
    }

    public void UpdateStartupAudit(StartupAuditSnapshot snapshot)
    {
        StartupAudit = snapshot;
        RaiseChanged();
    }

    public void SetScanningStartup(bool scanning)
    {
        if (IsScanningStartup == scanning) return;
        IsScanningStartup = scanning;
        RaiseChanged();
    }

    public void UpdateMsiDiagnostics(IReadOnlyList<MsiDeviceDiagnostic> devices)
    {
        MsiDiagnostics = devices ?? Array.Empty<MsiDeviceDiagnostic>();
        RaiseChanged();
    }

    public void SetScanningMsi(bool scanning)
    {
        if (IsScanningMsi == scanning) return;
        IsScanningMsi = scanning;
        RaiseChanged();
    }

    public void SetHealthProgress(SystemHealthProgress? progress)
    {
        if (progress is not null)
            LastHealthResult = null;
        HealthProgress = progress;
        RaiseChanged();
    }

    public void SetHealthResult(SystemHealthResult result)
    {
        LastHealthResult = result;
        if (result.CanOfferRepair)
            CanOfferHealthRepair = true;
        else if (result.Verdict is SystemHealthVerdict.Healthy or SystemHealthVerdict.Repaired)
            CanOfferHealthRepair = false;
        HealthProgress = null;
        RaiseChanged();
    }

    public void SetMouseTesting(bool active, int remainingSeconds = 0)
    {
        IsMouseTesting = active;
        MouseTestRemainingSeconds = remainingSeconds;
        RaiseChanged();
    }

    public void SetMousePollingResult(MousePollingResult result)
    {
        LastMousePollingResult = result;
        IsMouseTesting = false;
        MouseTestRemainingSeconds = 0;
        RaiseChanged();
    }

    public void PinMousePollingBaseline()
    {
        if (LastMousePollingResult is null) return;
        MousePollingBaseline = LastMousePollingResult;
        RaiseChanged();
    }

    public void ClearMousePollingBaseline()
    {
        if (MousePollingBaseline is null) return;
        MousePollingBaseline = null;
        RaiseChanged();
    }

    public void SetTimerJitterTesting(bool active, TimerJitterProgress? progress = null)
    {
        IsTimerJitterTesting = active;
        LastTimerJitterProgress = progress;
        RaiseChanged();
    }

    public void SetTimerJitterResult(TimerJitterResult result)
    {
        LastTimerJitterResult = result;
        IsTimerJitterTesting = false;
        LastTimerJitterProgress = null;
        RaiseChanged();
    }

    public void PinTimerJitterBaseline()
    {
        if (LastTimerJitterResult is null) return;
        TimerJitterBaseline = LastTimerJitterResult;
        RaiseChanged();
    }

    public void ClearTimerJitterBaseline()
    {
        if (TimerJitterBaseline is null) return;
        TimerJitterBaseline = null;
        RaiseChanged();
    }

    public void SetScanningEventDriver(bool scanning)
    {
        if (IsScanningEventDriver == scanning) return;
        IsScanningEventDriver = scanning;
        RaiseChanged();
    }

    public void SetEventDriverReport(EventAndDriverDiagnosticReport report)
    {
        LastEventDriverReport = report;
        IsScanningEventDriver = false;
        RaiseChanged();
    }

    public sealed record MeasurementDelta(
        double DeltaValue,
        bool WithinDeadband,
        bool IsImproved
    );

    /// <summary>
    /// Computes p95 Timer Jitter delta (current - baseline) with a 0.05 ms deadband to ignore noise.
    /// Lower jitter is better.
    /// </summary>
    public static MeasurementDelta ComputeTimerJitterDelta(
        TimerJitterResult baseline,
        TimerJitterResult current,
        double deadbandMs = 0.05)
    {
        double delta = Math.Round(current.P95Ms - baseline.P95Ms, 3);
        bool within = Math.Abs(delta) < deadbandMs;
        return new MeasurementDelta(delta, within, IsImproved: !within && delta < 0);
    }

    /// <summary>
    /// Computes Mouse Polling jitter delta (current - baseline) with a 0.05 ms deadband.
    /// Lower jitter is better.
    /// </summary>
    public static MeasurementDelta ComputeMousePollingJitterDelta(
        MousePollingResult baseline,
        MousePollingResult current,
        double deadbandMs = 0.05)
    {
        double delta = Math.Round(current.JitterMs - baseline.JitterMs, 3);
        bool within = Math.Abs(delta) < deadbandMs;
        return new MeasurementDelta(delta, within, IsImproved: !within && delta < 0);
    }

    public void SetTimerResolution(TimerResolutionSnapshot snapshot, bool forceNotify = false)
    {
        if (!forceNotify && LastTimerResolution is { } prev
            && prev.IsSupported == snapshot.IsSupported
            && prev.Min100Ns == snapshot.Min100Ns
            && prev.Max100Ns == snapshot.Max100Ns
            && prev.Current100Ns == snapshot.Current100Ns)
        {
            return;
        }
        LastTimerResolution = snapshot;
        RaiseChanged();
    }

    public void SetPingingGateway(bool pinging)
    {
        if (IsPingingGateway == pinging) return;
        IsPingingGateway = pinging;
        RaiseChanged();
    }

    public void SetGatewayPingResult(GatewayPingResult result)
    {
        LastGatewayPingResult = result;
        IsPingingGateway = false;
        RaiseChanged();
    }

    public void SetReBarStatus(ReBarStatus status)
    {
        LastReBarStatus = status;
        RaiseChanged();
    }

    public void RefreshForLanguageChange()
    {
        if (Hardware is not null)
        {
            var refreshedMods = Engine.InspectAll(Hardware, useCachedMaintenanceScan: true);
            var map = new Dictionary<string, OptimizationModuleStatus>(refreshedMods.Count, StringComparer.OrdinalIgnoreCase);
            foreach (var m in refreshedMods)
                map[m.Id] = m;
            Modules = refreshedMods;
            _moduleMap = map;
            Briefing = AdvisorEngine.BuildOverviewBriefing(Hardware, Modules, Elevation);
            if (LastReBarStatus is not null)
                LastReBarStatus = ProofSnapshotService.EvaluateReBarStatus(LastReBarStatus.MaxBarMemoryMb);
            if (LastReadinessReport is not null)
                LastReadinessReport = GameReadinessService.RunLiveCheck(Hardware, GetSelectedGame(), Elevation);
        }
        RaiseChanged();
    }

    private void RebuildCachedTierOrder(IReadOnlyList<OptimizationModuleStatus> mods)
    {
        _cachedTierOrder.Clear();
        foreach (var tier in new[] { ModuleTier.Recommended, ModuleTier.Optional, ModuleTier.Maintenance })
        {
            var ordered = OptimizationEngine.OrderTierModulesForScan(mods.Where(m => m.Tier == tier));
            _cachedTierOrder[tier] = ordered.Select(m => m.Id).ToList();
        }
    }

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
