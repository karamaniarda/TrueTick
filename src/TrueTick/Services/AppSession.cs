namespace TrueTick.Services;

/// <summary>
/// Sekmeler arasında paylaşılan ince oturum katmanı.
/// MainWindow'a bağımlı değildir; doğrudan birim testleriyle doğrulanabilir.
/// </summary>
public sealed class AppSession
{
    private readonly Dictionary<ModuleTier, List<string>> _cachedTierOrder = new();
    private Dictionary<string, OptimizationModuleStatus> _moduleMap = new(StringComparer.OrdinalIgnoreCase);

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
    public bool IsMouseTesting { get; private set; }
    public int MouseTestRemainingSeconds { get; private set; }
    public TimerResolutionSnapshot? LastTimerResolution { get; private set; }
    public GatewayPingResult? LastGatewayPingResult { get; private set; }
    public bool IsPingingGateway { get; private set; }
    public ReBarStatus? LastReBarStatus { get; private set; }
    public IReadOnlyList<string> LastProofLines { get; private set; } = Array.Empty<string>();

    public bool IsScanning { get; private set; }
    public bool PendingReboot { get; private set; }
    public string? BusyModuleId { get; private set; }
    public bool IsBusyRevert { get; private set; }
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

        Briefing = AdvisorEngine.BuildOverviewBriefing(Hardware, Modules, Elevation);
        RaiseChanged();
    }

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

    public void SetPendingReboot(bool pendingReboot)
    {
        if (PendingReboot == pendingReboot)
            return;
        PendingReboot = pendingReboot;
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

    public void SetTimerResolution(TimerResolutionSnapshot snapshot)
    {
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
