namespace TrueTick.Services.Modules;

/// <summary>
/// Optional #1: GlobalTimerResolutionRequests = 1 (Win11 22H2+ global timer resolution)
/// </summary>
public sealed class GlobalTimerResModule : IOptimizationModule
{
    public const string ModuleId = "global_timer_res";
    private const string KernelKey = @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel";

    public string Id => ModuleId;
    public string Title => "Sistem Geneli Zamanlayıcı";
    public string Category => "Sistem";
    public ModuleTier Tier => ModuleTier.Optional;
    public bool RequiresAdmin => true;
    public string IconGlyph => "\uE916";

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        if (!hw.OsInfo.IsWindows11)
        {
            return new OptimizationModuleStatus(
                Id: Id,
                Title: Title,
                Category: Category,
                ShortSummary: "Yalnızca Windows 11 sistemlerde geçerlidir (Windows 10'da zamanlayıcı zaten sistem genelindedir).",
                EngineeringNote: "GlobalTimerResolutionRequests anahtarı Windows 11'de süreç bazlı izole edilen zamanlayıcı isteklerini eski sistem geneli davranışına döndürmek için kullanılır; Windows 10'da gerekmez.",
                State: ModuleState.NotApplicable,
                StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: true,
                DiffRows: Array.Empty<SettingDiffRow>(),
                AffectedItems: Array.Empty<string>(),
                AutoRecommended: false,
                Tier: Tier,
                IconGlyph: IconGlyph);
        }

        int? val = ModuleHelpers.ReadRegDword("HKLM", KernelKey, "GlobalTimerResolutionRequests");
        bool optimal = val == 1;

        return new OptimizationModuleStatus(
            Id: Id,
            Title: Title,
            Category: Category,
            ShortSummary: "Windows 11'de süreç bazlı zamanlayıcı isteklerini sistem geneline yayar.",
            EngineeringNote: "Bir oyun veya uygulama yüksek zamanlayıcı hassasiyeti istediğinde bunun yalnızca o süreçle sınırlı kalmayıp sistem geneline uygulanmasını sağlar; böylece kare süreleri daha tutarlı hale gelir. HKLM\\SYSTEM\\CurrentControlSet\\Control\\Session Manager\\kernel altında GlobalTimerResolutionRequests=1 ayarlar ve yeniden başlatma sonrası etkinleşir.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
            RequiresAdmin: true,
            DiffRows: new[]
            {
                new SettingDiffRow("GlobalTimerResolutionRequests", val?.ToString() ?? "Varsayılan (0 / Yok)", "1 (Global)", $@"HKLM\{KernelKey}")
            },
            AffectedItems: Array.Empty<string>(),
            AutoRecommended: false,
            Tier: Tier,
            TradeoffNote: "Yeniden başlatma gerekir. Laptoplarda arka plan uygulaması 1 ms zamanlayıcı isterse pilde veya boşta ~0,5–1,5 W ek güç çekebilir.",
            IconGlyph: IconGlyph);
    }

    public OperationResult Apply(
        HardwareSnapshot hw, BackupManager backupManager, bool isAdmin,
        OptimizationBackup? bundleBackup = null, List<string>? proofLines = null)
    {
        if (!hw.OsInfo.IsWindows11)
            return new OperationResult(false, ModuleHelpers.T("Bu modül yalnızca Windows 11 sistemlerde uygulanabilir.", "This module applies only to Windows 11 systems."));
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        int? before = ModuleHelpers.ReadRegDword("HKLM", KernelKey, "GlobalTimerResolutionRequests");
        var staged = new OptimizationBackup
        {
            ModuleId = Id, ModuleTitle = Title, RequiresAdmin = true,
            RegistryEntries = new List<RegistryBackupEntry>
            {
                BackupManager.CaptureRegistryValue("HKLM", KernelKey, "GlobalTimerResolutionRequests", false, Id)
            }
        };

        try
        {
            ModuleHelpers.WriteRegDword("HKLM", KernelKey, "GlobalTimerResolutionRequests", 1);
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add(ModuleHelpers.T(
                $"GlobalTimerResolutionRequests: {before?.ToString() ?? "Yok"} -> 1 (yeniden başlatma gerekir)",
                $"GlobalTimerResolutionRequests: {before?.ToString() ?? "None"} -> 1 (reboot required)"));
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    "GlobalTimerResolutionRequests=1 ayarlandı (etkinleşmesi için yeniden başlatın).",
                    "GlobalTimerResolutionRequests=1 applied (restart required to take effect)."),
                BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException ex)
        {
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "GlobalTimerResModule.Apply");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Uygulama hatası: {ex.Message}", $"Apply error: {ex.Message}"));
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        try
        {
            ModuleHelpers.DeleteRegValue("HKLM", KernelKey, "GlobalTimerResolutionRequests");
            string winLabel = hw.OsInfo.IsWindows11 ? "Windows 11" : "Windows 10";
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    $"GlobalTimerResolutionRequests kaldırıldı ({winLabel} varsayılanı).",
                    $"GlobalTimerResolutionRequests removed ({winLabel} default)."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "GlobalTimerResModule.Revert");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}

/// <summary>
/// Optional #2: NVIDIA FvSvc dGPU Sleep Guard (NVIDIA hybrid laptops ONLY; never force-kills NVIDIA Overlay)
/// </summary>
public sealed class NvidiaFvSvcModule : IOptimizationModule
{
    public const string ModuleId = "nvidia_fvsvc_dgpu_sleep";
    private const string ServiceName = "FvSvc";

    public string Id => ModuleId;
    public string Title => "NVIDIA Boşta Uyandırma Koruması";
    public string Category => "Görüntü";
    public ModuleTier Tier => ModuleTier.Optional;
    public bool RequiresAdmin => true;
    public string IconGlyph => "\uE708";

    internal static (ModuleState State, string StateLabel) EvaluateServiceState(int? startType, bool running)
    {
        bool optimal = startType == ServiceNative.StartTypeDisabled && !running;
        return optimal
            ? (ModuleState.Optimal, StateLabels.Aktif)
            : (ModuleState.Improvable, StateLabels.Uygulanabilir);
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        bool hasNvidia = hw.GpuDevices.Any(g => g.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)
            || g.Name.Contains("GeForce", StringComparison.OrdinalIgnoreCase));
        bool svcExists = ServiceNative.ServiceExists(ServiceName);

        if (!hw.IsLaptop || !hw.IsHybridGpu || !hasNvidia || !svcExists)
        {
            return new OptimizationModuleStatus(
                Id: Id, Title: Title, Category: Category,
                ShortSummary: "Yalnızca çift grafikli NVIDIA laptoplarda geçerlidir.",
                EngineeringNote: "Sistemde hibrit NVIDIA laptop + FvSvc servisi kombinasyonu tespit edilmedi.",
                State: ModuleState.NotApplicable, StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: true, DiffRows: Array.Empty<SettingDiffRow>(), AffectedItems: Array.Empty<string>(),
                AutoRecommended: false, Tier: Tier, IconGlyph: IconGlyph);
        }

        int? startType = ServiceNative.GetServiceStartType(ServiceName);
        bool running = ServiceNative.IsServiceRunning(ServiceName);
        var (state, stateLabel) = EvaluateServiceState(startType, running);

        return new OptimizationModuleStatus(
            Id: Id, Title: Title, Category: Category,
            ShortSummary: "Boşta harici ekran kartını uyandıran yardımcı servisi durdurur.",
            EngineeringNote: "Hibrit NVIDIA dizüstü bilgisayarlarda boşta harici ekran kartının gereksiz uyanmasını ve pil/ısınma artışını engeller. FvSvc servisini Devre Dışı (4) yapıp yedekli olarak durdurur; çalışan NVIDIA Overlay sürecini zorla sonlandırmaz.",
            State: state,
            StateLabel: stateLabel,
            RequiresAdmin: true,
            DiffRows: new[]
            {
                new SettingDiffRow("FvSvc Başlangıç Türü", ServiceNative.FormatStartType(startType), "Devre Dışı (4)", $@"SCM\{ServiceName}"),
                new SettingDiffRow("FvSvc Çalışma Durumu", running ? "Çalışıyor" : "Durduruldu", "Durduruldu", $@"SCM\{ServiceName}")
            },
            AffectedItems: Array.Empty<string>(),
            AutoRecommended: false,
            Tier: Tier,
            TradeoffNote: "NVIDIA App FrameView FPS sayacı kapanır; Anında Yeniden Oynatma çalışmaya devam eder. Çalışan NVIDIA Overlay tamponu zorla kapatılmaz; tam etki için oturumu veya sistemi yeniden başlatın.",
            IconGlyph: IconGlyph);
    }

    public OperationResult Apply(
        HardwareSnapshot hw, BackupManager backupManager, bool isAdmin,
        OptimizationBackup? bundleBackup = null, List<string>? proofLines = null)
    {
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;
        if (!ServiceNative.ServiceExists(ServiceName))
            return new OperationResult(false, ModuleHelpers.T("FvSvc servisi bu sistemde bulunamadı.", "FvSvc service was not found on this system."));

        int? before = ServiceNative.GetServiceStartType(ServiceName);
        var staged = new OptimizationBackup
        {
            ModuleId = Id, ModuleTitle = Title, RequiresAdmin = true,
            ServiceEntries = new List<ServiceStartTypeBackupEntry>
            {
                BackupManager.CaptureServiceStartType(ServiceName, Id)
            }
        };

        if (!ServiceNative.TrySetStartType(ServiceName, ServiceNative.StartTypeDisabled, stopIfRunning: true, out string err))
            return new OperationResult(false, ModuleHelpers.T($"FvSvc durdurulamadı: {err}", $"Could not stop FvSvc: {err}"));

        // NEVER force-kill NVIDIA Overlay — inform user cleanly instead
        ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
        proofLines?.Add(ModuleHelpers.T(
            $"NVIDIA FvSvc: {ServiceNative.FormatStartType(before)} -> Devre Dışı (4) + Durduruldu",
            $"NVIDIA FvSvc: {ServiceNative.FormatStartType(before)} -> Disabled (4) + Stopped"));
        return new OperationResult(
            true,
            ModuleHelpers.T(
                "FvSvc devre dışı bırakılıp durduruldu. Çalışan NVIDIA Overlay'e dokunulmadı; tam etki için yeniden başlatma önerilir.",
                "FvSvc disabled and stopped. Running NVIDIA Overlay was not touched; restart recommended for full effect."),
            BackupFilePath: savedPath);
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        if (!ServiceNative.ServiceExists(ServiceName))
            return new OperationResult(false, ModuleHelpers.T("FvSvc servisi bulunamadı.", "FvSvc service was not found."));

        return ServiceNative.TrySetStartType(ServiceName, ServiceNative.StartTypeAutomatic, stopIfRunning: false, out string err)
            ? new OperationResult(true, ModuleHelpers.T("FvSvc başlangıç türü Otomatik (2) olarak geri yüklendi.", "FvSvc startup type restored to Automatic (2)."))
            : new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {err}", $"Revert error: {err}"));
    }
}

/// <summary>
/// Optional #3: Active Wi-Fi / Ethernet RSC Off (with 2.5GbE->1GbE modem tradeoff warning)
/// </summary>
public sealed class NetRscFlowControlModule : IOptimizationModule
{
    public const string ModuleId = "net_rsc_flowcontrol";
    private const string NetClassBaseKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";
    private static readonly string[] RscParams = { "*RscIPv4", "*RscIPv6" };

    public string Id => ModuleId;
    public string Title => "Ağ Paket Birleştirme Kapalı";
    public string Category => "Ağ";
    public ModuleTier Tier => ModuleTier.Optional;
    public bool RequiresAdmin => true;
    public string IconGlyph => "\uE704";

    private static List<string> FindPresentParams(string subKey)
    {
        var list = new List<string>();
        foreach (string p in RscParams)
            if (ModuleHelpers.ValueExists("HKLM", subKey, p))
                list.Add(p);
        return list;
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        if (!hw.Network.IsConnected || string.IsNullOrWhiteSpace(hw.Network.ClassSubKey))
        {
            return new OptimizationModuleStatus(
                Id: Id, Title: Title, Category: Category,
                ShortSummary: "Aktif fiziksel ağ bağdaştırıcısı bulunamadı.",
                EngineeringNote: "Bağlı fiziksel Wi-Fi veya Ethernet bağdaştırıcısı gerektirir.",
                State: ModuleState.NotApplicable, StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: true, DiffRows: Array.Empty<SettingDiffRow>(), AffectedItems: Array.Empty<string>(),
                AutoRecommended: false, Tier: Tier, IconGlyph: IconGlyph);
        }

        string subKey = $@"{NetClassBaseKey}\{hw.Network.ClassSubKey}";
        var present = FindPresentParams(subKey);
        if (present.Count == 0)
        {
            return new OptimizationModuleStatus(
                Id: Id, Title: Title, Category: Category,
                ShortSummary: "Aktif ağ sürücüsü paket birleştirme ayarını sunmuyor.",
                EngineeringNote: "Sürücü üzerinde *RscIPv4 / *RscIPv6 anahtarı bulunamadı.",
                State: ModuleState.NotApplicable, StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: true, DiffRows: Array.Empty<SettingDiffRow>(), AffectedItems: Array.Empty<string>(),
                AutoRecommended: false, Tier: Tier, IconGlyph: IconGlyph);
        }

        bool optimal = true;
        var rows = new List<SettingDiffRow>();
        foreach (string p in present)
        {
            string cur = ModuleHelpers.ReadRegString("HKLM", subKey, p) ?? "1";
            if (cur != "0") optimal = false;
            rows.Add(new SettingDiffRow(p, cur == "0" ? "Kapalı (0)" : $"Açık ({cur})", "Kapalı (0)", $@"HKLM\{subKey}"));
        }

        return new OptimizationModuleStatus(
            Id: Id, Title: Title, Category: Category,
            ShortSummary: "Wi-Fi ve kablolu ağda ping sıçraması yaratan paket birleştirmeyi kapatır.",
            EngineeringNote: "Ağ bağdaştırıcısının küçük oyun paketlerini biriktirip toplu işlemesini (RSC) kapatarak ani ping sıçramalarını azaltmayı hedefler. Aktif bağdaştırıcıda *RscIPv4 ve *RscIPv6 parametrelerini 0 yapar; etkinleşmesi için bağdaştırıcı veya sistem yeniden başlatılmalıdır.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
            RequiresAdmin: true, DiffRows: rows,
            AffectedItems: new[] { $"{hw.Network.AdapterName} ({hw.Network.LinkSpeedLabel})" },
            AutoRecommended: false, Tier: Tier,
            TradeoffNote: "Çok yüksek bant genişlikli indirmelerde işlemci ağ yükünü hafif artırabilir. Ağ akış kontrolüne dokunulmaz; bağlantı kararsızlığı görürseniz tek tıkla geri alın.",
            IconGlyph: IconGlyph);
    }

    public OperationResult Apply(
        HardwareSnapshot hw, BackupManager backupManager, bool isAdmin,
        OptimizationBackup? bundleBackup = null, List<string>? proofLines = null)
    {
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;
        if (string.IsNullOrWhiteSpace(hw.Network.ClassSubKey))
            return new OperationResult(false, ModuleHelpers.T("Aktif ağ bağdaştırıcısı bulunamadı.", "No active network adapter found."));

        string subKey = $@"{NetClassBaseKey}\{hw.Network.ClassSubKey}";
        var present = FindPresentParams(subKey);
        if (present.Count == 0)
            return new OperationResult(false, ModuleHelpers.T("Ağ sürücüsünde RSC parametresi bulunamadı.", "No RSC parameters found on the network driver."));

        var staged = new OptimizationBackup { ModuleId = Id, ModuleTitle = Title, RequiresAdmin = true };
        try
        {
            foreach (string p in present)
            {
                var captured = BackupManager.CaptureRegistryValue("HKLM", subKey, p, false, Id);
                ModuleHelpers.WriteRegString("HKLM", subKey, p, "0");
                staged.RegistryEntries.Add(captured);
            }
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add(ModuleHelpers.T(
                $"Ağ RSC ({hw.Network.ConnectionType}): {string.Join(", ", present)} -> 0",
                $"Network RSC ({hw.Network.ConnectionType}): {string.Join(", ", present)} -> 0"));
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    "Ağ RSC parametreleri kapatıldı (etkinleşmesi için bağdaştırıcıyı veya sistemi yeniden başlatın).",
                    "Network RSC parameters disabled (restart adapter or PC to take effect)."),
                BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "NetRscFlowControlModule.Apply") with { BackupFilePath = partialSaved };
        }
        catch (Exception ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return new OperationResult(
                false,
                ModuleHelpers.T($"Ağ RSC hatası: {ex.Message}", $"Network RSC error: {ex.Message}"),
                BackupFilePath: partialSaved);
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;
        if (string.IsNullOrWhiteSpace(hw.Network.ClassSubKey))
            return new OperationResult(false, ModuleHelpers.T("Aktif ağ bağdaştırıcısı bulunamadı.", "No active network adapter found."));

        try
        {
            string subKey = $@"{NetClassBaseKey}\{hw.Network.ClassSubKey}";
            foreach (string p in FindPresentParams(subKey))
                ModuleHelpers.WriteRegString("HKLM", subKey, p, "1");
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    "Ağ RSC parametreleri varsayılan (1) değerine döndürüldü.",
                    "Network RSC parameters restored to default (1)."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "NetRscFlowControlModule.Revert");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}

/// <summary>
/// Optional #4: Windows 11 AI / ClickToDo / Recall / Widgets Brake (Official Policies ONLY — zero ACL hacking)
/// </summary>
public sealed class Win11AiWidgetsBrakeModule : IOptimizationModule
{
    public const string ModuleId = "win11_ai_widgets_brake";
    private const string WindowsAiPolicyKey = @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI";
    private const string DshPolicyKey = @"SOFTWARE\Policies\Microsoft\Dsh";
    private const string ExplorerAdvKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    private const string AiFabricService = "WSAIFabricSvc";

    private readonly Func<ElevationContext> _elevationProvider;

    public Win11AiWidgetsBrakeModule(Func<ElevationContext>? elevationProvider = null)
    {
        _elevationProvider = elevationProvider ?? (() => ElevationGuard.Current);
    }

    internal bool IsCrossAccountActive => _elevationProvider().IsCrossAccountElevation;

    private static volatile bool _sessionWidgetsKeysAclLocked;

    internal static void ClearSessionAclLockForTest() => _sessionWidgetsKeysAclLocked = false;

    public string Id => ModuleId;
    public string Title => "AI ve Widget Paneli Kapalı";
    public string Category => "Sistem";
    public ModuleTier Tier => ModuleTier.Optional;
    public bool RequiresAdmin => true;
    public bool WritesHkcu => false;
    public string IconGlyph => "\uE945";

    internal static (bool Optimal, bool ShouldWriteAiService, SettingDiffRow? AiServiceRow) EvaluateState(
        int? clickToDo,
        int? aiData,
        int? taskbarDa,
        bool hasAiSvc,
        int? aiSvcStart,
        int? allowNewsAndInterests = null,
        bool widgetsAclLockedInSession = false)
    {
        bool aiCompliant = true;
        bool shouldWriteAi = false;
        SettingDiffRow? aiRow = null;

        if (hasAiSvc)
        {
            var eval = ServiceNative.EvaluateStartTypeTarget(aiSvcStart, ServiceNative.StartTypeManual);
            aiCompliant = eval.IsCompliant;
            shouldWriteAi = eval.ShouldWrite;
            aiRow = new SettingDiffRow(
                "WSAIFabricSvc",
                ServiceNative.FormatStartType(aiSvcStart),
                eval.TargetLabel,
                $@"SCM\{AiFabricService}");
        }

        // Birincil Widgets anahtarı resmi HKLM makine politikasıdır (AllowNewsAndInterests = 0).
        // HKCU\...\TaskbarDa veya AllowNewsAndInterests bu oturumda ACL/UCPD nedeniyle kilitliyse
        // diğer AI politikaları uygulandıktan sonra sonsuz tekrarlı tıklama döngüsü üretilmez (LF435).
        bool widgetsCompliant = allowNewsAndInterests == 0
            || (!allowNewsAndInterests.HasValue && taskbarDa == 0)
            || widgetsAclLockedInSession;

        bool optimal = clickToDo == 1
            && aiData == 1
            && widgetsCompliant
            && aiCompliant;

        return (optimal, shouldWriteAi, aiRow);
    }

    internal static string FormatAllowNewsTarget(int? allowNewsAndInterests, int? taskbarDa) =>
        (!allowNewsAndInterests.HasValue && taskbarDa == 0)
            ? Strings.WidgetsPreservedByTaskbarDa
            : "0 (Kapalı)";

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        if (!hw.OsInfo.IsWindows11)
        {
            return new OptimizationModuleStatus(
                Id: Id, Title: Title, Category: Category,
                ShortSummary: "Yalnızca Windows 11 sistemlerde geçerlidir.",
                EngineeringNote: "Click to Do, Recall ve Windows 11 Widgets/AI bileşen politikaları Windows 10 sistemlerde geçerli değildir.",
                State: ModuleState.NotApplicable,
                StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: true, DiffRows: Array.Empty<SettingDiffRow>(), AffectedItems: Array.Empty<string>(),
                AutoRecommended: false, Tier: Tier, IconGlyph: IconGlyph);
        }

        int? clickToDo = ModuleHelpers.ReadRegDword("HKLM", WindowsAiPolicyKey, "DisableClickToDo");
        int? aiData = ModuleHelpers.ReadRegDword("HKLM", WindowsAiPolicyKey, "DisableAIDataAnalysis");
        int? allowNews = ModuleHelpers.ReadRegDword("HKLM", DshPolicyKey, "AllowNewsAndInterests");
        int? taskbarDa = ModuleHelpers.ReadRegDword("HKCU", ExplorerAdvKey, "TaskbarDa");
        bool hasAiSvc = ServiceNative.ServiceExists(AiFabricService);
        int? aiSvcStart = hasAiSvc ? ServiceNative.GetServiceStartType(AiFabricService) : null;

        bool sessionAclLocked = _sessionWidgetsKeysAclLocked;
        var (optimal, _, aiRow) = EvaluateState(clickToDo, aiData, taskbarDa, hasAiSvc, aiSvcStart, allowNews, sessionAclLocked);

        var rows = new List<SettingDiffRow>
        {
            new("DisableClickToDo", clickToDo?.ToString() ?? "Varsayılan (0)", "1 (Kapalı)", $@"HKLM\{WindowsAiPolicyKey}"),
            new("DisableAIDataAnalysis (Recall)", aiData?.ToString() ?? "Varsayılan (0)", "1 (Kapalı)", $@"HKLM\{WindowsAiPolicyKey}"),
            new("AllowNewsAndInterests (Widgets Politikası)", allowNews?.ToString() ?? (sessionAclLocked ? "ACL Kilitli (Atlandı)" : "Varsayılan (1)"), FormatAllowNewsTarget(allowNews, taskbarDa), $@"HKLM\{DshPolicyKey}"),
            new("TaskbarDa (En İyi Çaba)", taskbarDa?.ToString() ?? (sessionAclLocked ? "ACL/UCPD Kilitli" : "Varsayılan (1)"), allowNews == 0 ? "Makine politikasıyla kapalı" : "0 (En iyi çaba)", $@"HKCU\{ExplorerAdvKey}")
        };
        if (aiRow is not null)
            rows.Add(aiRow);

        string? aclNotice = (sessionAclLocked && allowNews != 0 && taskbarDa != 0)
            ? "Not: Widgets kayıt anahtarları Windows ACL koruması nedeniyle atlandı; diğer Windows AI politikaları etkin."
            : null;

        return new OptimizationModuleStatus(
            Id: Id, Title: Title, Category: Category,
            ShortSummary: "Arka plan yapay zeka ve görev çubuğu araçlar paneli yükünü kapatır.",
            EngineeringNote: "Click to Do, Recall ekran analizi ve görev çubuğu Widgets panelinin arka planda bellek ve işlemci kullanmasını engeller. Resmi HKLM makine politikaları (DisableClickToDo, DisableAIDataAnalysis, AllowNewsAndInterests) ile çalışır; ACL korumasıyla engellenen anahtarlar güvenli biçimde atlanır ve WSAIFabricSvc başlangıç türü Elle yapılır (Devre Dışı korunur).",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
            RequiresAdmin: true, DiffRows: rows, AffectedItems: Array.Empty<string>(),
            AutoRecommended: false, ConflictWarning: aclNotice, Tier: Tier,
            TradeoffNote: "Görev çubuğu Widgets paneli, Click to Do ve Windows AI ekran analizi kapanır. Resmi HKLM politikaları uygulandığı için Windows Ayarları'nda 'Bazı ayarlar kuruluşunuz tarafından yönetiliyor' bandı görülebilir; geri alınca kaybolur.",
            IconGlyph: IconGlyph);
    }

    public OperationResult Apply(
        HardwareSnapshot hw, BackupManager backupManager, bool isAdmin,
        OptimizationBackup? bundleBackup = null, List<string>? proofLines = null)
    {
        if (!hw.OsInfo.IsWindows11)
            return new OperationResult(false, ModuleHelpers.T("Bu modül yalnızca Windows 11 sistemlerde uygulanabilir.", "This module applies only to Windows 11 systems."));
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        bool hasAiSvc = ServiceNative.ServiceExists(AiFabricService);
        var staged = new OptimizationBackup
        {
            ModuleId = Id, ModuleTitle = Title, RequiresAdmin = true
        };

        int appliedCount = 0;
        bool dshPolicyApplied = false;
        bool dshSkippedByAcl = false;
        bool taskbarSkippedByAcl = false;
        bool taskbarSkippedByCrossAccount = IsCrossAccountActive;
        var appliedParts = new List<string>();
        var skippedOtherHklmKeys = new List<string>();

        try
        {
            try
            {
                var clickToDoBackup = BackupManager.CaptureRegistryValue("HKLM", WindowsAiPolicyKey, "DisableClickToDo", false, Id);
                ModuleHelpers.WriteRegDword("HKLM", WindowsAiPolicyKey, "DisableClickToDo", 1);
                staged.RegistryEntries.Add(clickToDoBackup);
                appliedParts.Add("DisableClickToDo=1");
                appliedCount++;
            }
            catch (UnauthorizedAccessException ex) when (isAdmin)
            {
                skippedOtherHklmKeys.Add("DisableClickToDo");
                DiagnosticLog.Debug("Win11AiWidgetsBrake.ClickToDoSkipped", ex, "DisableClickToDo ACL nedeniyle atlandı");
            }

            try
            {
                var aiDataBackup = BackupManager.CaptureRegistryValue("HKLM", WindowsAiPolicyKey, "DisableAIDataAnalysis", false, Id);
                ModuleHelpers.WriteRegDword("HKLM", WindowsAiPolicyKey, "DisableAIDataAnalysis", 1);
                staged.RegistryEntries.Add(aiDataBackup);
                appliedParts.Add("DisableAIDataAnalysis=1");
                appliedCount++;
            }
            catch (UnauthorizedAccessException ex) when (isAdmin)
            {
                skippedOtherHklmKeys.Add("DisableAIDataAnalysis");
                DiagnosticLog.Debug("Win11AiWidgetsBrake.AiDataSkipped", ex, "DisableAIDataAnalysis ACL nedeniyle atlandı");
            }

            // Birincil Widgets makine politikası: HKLM\SOFTWARE\Policies\Microsoft\Dsh\AllowNewsAndInterests = 0
            try
            {
                var dshBackup = BackupManager.CaptureRegistryValue("HKLM", DshPolicyKey, "AllowNewsAndInterests", false, Id);
                ModuleHelpers.WriteRegDword("HKLM", DshPolicyKey, "AllowNewsAndInterests", 0);
                staged.RegistryEntries.Add(dshBackup);
                appliedParts.Add("AllowNewsAndInterests=0");
                dshPolicyApplied = true;
                appliedCount++;
            }
            catch (UnauthorizedAccessException ex) when (isAdmin)
            {
                dshSkippedByAcl = true;
                DiagnosticLog.Debug("Win11AiWidgetsBrake.DshSkipped", ex, "AllowNewsAndInterests ACL nedeniyle atlandı");
            }

            // HKCU\...\Explorer\Advanced\TaskbarDa yalnızca en-iyi-çaba; farklı yönetici hesabında veya ACL/UCPD kilidinde atlanır ve drift üretmez.
            if (!taskbarSkippedByCrossAccount)
            {
                try
                {
                    var taskbarBackup = BackupManager.CaptureRegistryValue("HKCU", ExplorerAdvKey, "TaskbarDa", false, Id);
                    ModuleHelpers.WriteRegDword("HKCU", ExplorerAdvKey, "TaskbarDa", 0);
                    staged.RegistryEntries.Add(taskbarBackup);
                    appliedParts.Add("TaskbarDa=0");
                    appliedCount++;
                }
                catch (UnauthorizedAccessException ex)
                {
                    taskbarSkippedByAcl = true;
                    DiagnosticLog.Debug("Win11AiWidgetsBrake.TaskbarDaSkipped", ex, "TaskbarDa ACL/UCPD nedeniyle atlandı");
                }
                catch (System.Security.SecurityException ex)
                {
                    taskbarSkippedByAcl = true;
                    DiagnosticLog.Debug("Win11AiWidgetsBrake.TaskbarDaSkipped", ex, "TaskbarDa güvenlik kısıtı nedeniyle atlandı");
                }
            }

            if (hasAiSvc)
            {
                int? curAiStart = ServiceNative.GetServiceStartType(AiFabricService);
                var aiEval = ServiceNative.EvaluateStartTypeTarget(curAiStart, ServiceNative.StartTypeManual);
                if (aiEval.ShouldWrite)
                {
                    var svcBackup = BackupManager.CaptureServiceStartType(AiFabricService, Id);
                    if (ServiceNative.TrySetStartType(AiFabricService, ServiceNative.StartTypeManual, stopIfRunning: false, out _))
                    {
                        staged.ServiceEntries.Add(svcBackup);
                        appliedParts.Add("WSAIFabricSvc=Manual");
                        appliedCount++;
                    }
                }
            }

            if (appliedCount == 0)
            {
                return new OperationResult(
                    false,
                    ModuleHelpers.T(
                        "Windows/ACL koruması nedeniyle AI ve Widgets kayıt anahtarları yazılamadı (yönetici yetkisi mevcut).",
                        "Could not write AI and Widgets registry keys due to Windows/ACL protection."),
                    RequiresElevation: false);
            }

            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            if (dshSkippedByAcl && (taskbarSkippedByAcl || taskbarSkippedByCrossAccount))
                _sessionWidgetsKeysAclLocked = true;
            var (msg, proofLine) = BuildApplyOutcomeSummary(
                appliedParts,
                dshPolicyApplied,
                dshSkippedByAcl,
                taskbarSkippedByAcl,
                taskbarSkippedByCrossAccount,
                skippedOtherHklmKeys);
            proofLines?.Add(proofLine);
            return new OperationResult(true, msg, RequiresElevation: false, BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "Win11AiWidgetsBrakeModule.Apply") with { BackupFilePath = partialSaved };
        }
        catch (Exception ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return new OperationResult(
                false,
                ModuleHelpers.T($"Uygulama hatası: {ex.Message}", $"Apply error: {ex.Message}"),
                BackupFilePath: partialSaved);
        }
    }

    internal static (string Message, string ProofLine) BuildApplyOutcomeSummary(
        IReadOnlyList<string> appliedParts,
        bool dshPolicyApplied,
        bool dshSkippedByAcl,
        bool taskbarSkippedByAcl,
        bool taskbarSkippedByCrossAccount,
        IReadOnlyList<string>? skippedOtherHklmKeys = null)
    {
        string appliedText = string.Join(", ", appliedParts);
        var skippedNotes = new List<string>();

        if (dshSkippedByAcl)
            skippedNotes.Add("AllowNewsAndInterests (ACL)");

        if (skippedOtherHklmKeys is not null)
        {
            foreach (string key in skippedOtherHklmKeys)
            {
                if (!string.IsNullOrWhiteSpace(key))
                    skippedNotes.Add($"{key} (ACL)");
            }
        }

        if (taskbarSkippedByCrossAccount)
        {
            skippedNotes.Add(ModuleHelpers.T(
                "TaskbarDa (farklı yönetici hesabı)",
                "TaskbarDa (cross-account elevation)"));
        }
        else if (taskbarSkippedByAcl)
        {
            skippedNotes.Add("TaskbarDa (ACL/UCPD)");
        }

        if (skippedNotes.Count == 0)
        {
            return (
                ModuleHelpers.T(
                    "Windows 11 AI ve Widgets arka plan politikaları uygulandı.",
                    "Windows 11 AI and Widgets background policies applied."),
                $"Win11 AI & Widgets: {appliedText}"
            );
        }

        bool onlyTaskbarSkippedWithDshActive =
            dshPolicyApplied
            && !dshSkippedByAcl
            && (skippedOtherHklmKeys is null || skippedOtherHklmKeys.Count == 0)
            && (taskbarSkippedByAcl || taskbarSkippedByCrossAccount);

        if (onlyTaskbarSkippedWithDshActive)
        {
            string skipSuffix = taskbarSkippedByCrossAccount
                ? ModuleHelpers.T(
                    " (Farklı yönetici hesabı nedeniyle TaskbarDa atlandı; HKLM politikası etkin)",
                    " (TaskbarDa skipped due to cross-account elevation; HKLM policy active)")
                : ModuleHelpers.T(
                    " (TaskbarDa ACL/UCPD nedeniyle atlandı; HKLM politikası etkin)",
                    " (TaskbarDa skipped due to ACL/UCPD; HKLM policy active)");

            return (
                ModuleHelpers.T(
                    "Windows 11 AI ve Widgets makine politikası (AllowNewsAndInterests=0) uygulandı; kullanıcı katmanı TaskbarDa güvenli biçimde atlandı.",
                    "Windows 11 AI and Widgets machine policy (AllowNewsAndInterests=0) applied; user-level TaskbarDa safely skipped."),
                $"Win11 AI & Widgets: {appliedText}{skipSuffix}"
            );
        }

        string skippedSummary = string.Join(", ", skippedNotes);
        string partialMsg = ModuleHelpers.T(
            $"Windows 11 AI ve Widgets politikaları kısmen uygulandı ({appliedText}); atlanan katmanlar: {skippedSummary}.",
            $"Windows 11 AI and Widgets policies partially applied ({appliedText}); skipped layers: {skippedSummary}.");
        string partialProof = ModuleHelpers.T(
            $"Win11 AI & Widgets: {appliedText} (atlandı: {skippedSummary})",
            $"Win11 AI & Widgets: {appliedText} (skipped: {skippedSummary})");

        return (partialMsg, partialProof);
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        _sessionWidgetsKeysAclLocked = false;
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin, isCrossAccountElevation: IsCrossAccountActive) is { } res) return res;
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        try
        {
            int reverted = 0;
            UnauthorizedAccessException? lastAclEx = null;

            foreach (var (subKey, valName) in new[]
            {
                (WindowsAiPolicyKey, "DisableClickToDo"),
                (WindowsAiPolicyKey, "DisableAIDataAnalysis"),
                (DshPolicyKey, "AllowNewsAndInterests")
            })
            {
                try
                {
                    ModuleHelpers.DeleteRegValue("HKLM", subKey, valName);
                    reverted++;
                }
                catch (UnauthorizedAccessException ex)
                {
                    lastAclEx = ex;
                    DiagnosticLog.Debug("Win11AiWidgetsBrake.RevertHklmSkipped", ex, valName);
                }
            }

            if (!IsCrossAccountActive)
            {
                try
                {
                    ModuleHelpers.WriteRegDword("HKCU", ExplorerAdvKey, "TaskbarDa", 1);
                    reverted++;
                }
                catch (UnauthorizedAccessException ex)
                {
                    DiagnosticLog.Debug("Win11AiWidgetsBrake.RevertTaskbarDaSkipped", ex);
                }
                catch (System.Security.SecurityException ex)
                {
                    DiagnosticLog.Debug("Win11AiWidgetsBrake.RevertTaskbarDaSkipped", ex);
                }
            }

            if (reverted == 0 && lastAclEx is not null)
                return ModuleHelpers.FromUnauthorizedAccess(isAdmin, lastAclEx, "Win11AiWidgetsBrakeModule.Revert");

            return new OperationResult(
                true,
                ModuleHelpers.T(
                    "Windows 11 AI ve Widgets ayarları varsayılana döndürüldü.",
                    "Windows 11 AI and Widgets settings restored to default."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "Win11AiWidgetsBrakeModule.Revert");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}

/// <summary>
/// Optional #5: DWM MPO Toggle (OverlayTestMode = 5)
/// </summary>
public sealed class DwmMpoToggleModule : IOptimizationModule
{
    public const string ModuleId = "dwm_mpo_toggle";
    private const string DwmKey = @"SOFTWARE\Microsoft\Windows\Dwm";

    public string Id => ModuleId;
    public string Title => "Ekran Takılma Koruması";
    public string Category => "Görüntü";
    public ModuleTier Tier => ModuleTier.Optional;
    public bool RequiresAdmin => true;
    public string IconGlyph => "\uE7F4";

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        int? val = ModuleHelpers.ReadRegDword("HKLM", DwmKey, "OverlayTestMode");
        bool optimal = val == 5;
        bool multiMonitor = hw.Displays.Count >= 2;
        string summary = multiMonitor
            ? "Farklı yenileme hızlı çoklu ekranlarda pencere ve video takılmasını azaltır."
            : "Tarayıcı, video veya Alt-Tab geçişinde MPO kaynaklı takılma yaşanırsa kapatılabilir.";

        return new OptimizationModuleStatus(
            Id: Id, Title: Title, Category: Category,
            ShortSummary: summary,
            EngineeringNote: "Çoklu düzlem kaplaması (MPO) kaynaklı siyah ekran, tarayıcı/video donması ve karma yenileme hızlı ekran takılmalarını gidermek için kullanılır. HKLM\\SOFTWARE\\Microsoft\\Windows\\Dwm altında OverlayTestMode=5 ayarlar ve yeniden başlatma sonrası etkinleşir.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
            RequiresAdmin: true,
            DiffRows: new[]
            {
                new SettingDiffRow("OverlayTestMode", val?.ToString() ?? "Varsayılan (MPO Açık)", "5 (MPO Kapalı)", $@"HKLM\{DwmKey}")
            },
            AffectedItems: Array.Empty<string>(),
            AutoRecommended: false, Tier: Tier,
            TradeoffNote: "Karma Hz çoklu ekran takılmalarını çözebilir; tek ekranlı sistemlerde yalnızca tarayıcı/video takılması veya siyah ekran yaşıyorsanız deneyin. Pencereli VRR, AutoHDR ve video güç verimliliğini hafif etkileyebilir.",
            IconGlyph: IconGlyph);
    }

    public OperationResult Apply(
        HardwareSnapshot hw, BackupManager backupManager, bool isAdmin,
        OptimizationBackup? bundleBackup = null, List<string>? proofLines = null)
    {
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        int? before = ModuleHelpers.ReadRegDword("HKLM", DwmKey, "OverlayTestMode");
        var staged = new OptimizationBackup
        {
            ModuleId = Id, ModuleTitle = Title, RequiresAdmin = true,
            RegistryEntries = new List<RegistryBackupEntry>
            {
                BackupManager.CaptureRegistryValue("HKLM", DwmKey, "OverlayTestMode", false, Id)
            }
        };

        try
        {
            ModuleHelpers.WriteRegDword("HKLM", DwmKey, "OverlayTestMode", 5);
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add(ModuleHelpers.T(
                $"DWM OverlayTestMode: {before?.ToString() ?? "Yok"} -> 5 (yeniden başlatma gerekir)",
                $"DWM OverlayTestMode: {before?.ToString() ?? "None"} -> 5 (reboot required)"));
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    "DWM MPO kapatma (OverlayTestMode=5) ayarlandı; yeniden başlatma sonrası etkinleşir.",
                    "DWM MPO disable (OverlayTestMode=5) applied; takes effect after restart."),
                BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException ex)
        {
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "DwmMpoToggleModule.Apply");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Uygulama hatası: {ex.Message}", $"Apply error: {ex.Message}"));
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        try
        {
            ModuleHelpers.DeleteRegValue("HKLM", DwmKey, "OverlayTestMode");
            return new OperationResult(
                true,
                ModuleHelpers.T(
                    "OverlayTestMode silindi (MPO varsayılan açık duruma döndü).",
                    "OverlayTestMode removed (MPO restored to default enabled state)."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "DwmMpoToggleModule.Revert");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}

/// <summary>
/// Optional #6: Desktop Core Parking Off + PCIe ASPM Off (Laptop heat/fan warning)
/// </summary>
public sealed class DesktopCoreParkingOffModule : IOptimizationModule
{
    public const string ModuleId = "desktop_core_parking_off";

    public string Id => ModuleId;
    public string Title => "Çekirdek Park Etme Kapalı";
    public string Category => "Sistem";
    public ModuleTier Tier => ModuleTier.Optional;
    public bool RequiresAdmin => true;
    public string IconGlyph => "\uE950";

    internal static (bool Optimal, List<SettingDiffRow> Rows) EvaluateParkingStatus(bool isHetero, int? cp0, int? cp1, int? aspm)
    {
        bool cp1Ok = !isHetero || !cp1.HasValue || cp1 == 100;
        bool optimal = cp0 == 100 && cp1Ok && (!aspm.HasValue || aspm == 0);

        var rows = new List<SettingDiffRow>
        {
            new("CPMINCORES (AC)", cp0.HasValue ? $"%{cp0}" : "Okunamadı", "%100", "powrprof SUB_PROCESSOR\\CPMINCORES")
        };
        if (isHetero && cp1.HasValue)
            rows.Add(new SettingDiffRow("CPMINCORES1 (AC)", $"%{cp1}", "%100", "powrprof SUB_PROCESSOR\\CPMINCORES1"));
        if (aspm.HasValue)
            rows.Add(new SettingDiffRow("PCIe ASPM (AC)", aspm switch { 0 => "Kapalı (0)", 1 => "Orta (1)", 2 => "Maks (2)", _ => aspm.ToString()! }, "Kapalı (0)", "powrprof SUB_PCIEXPRESS\\ASPM"));

        return (optimal, rows);
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        if (hw.IsDualCcdX3D)
        {
            return new OptimizationModuleStatus(
                Id: Id, Title: Title, Category: Category,
                ShortSummary: "Dual-CCD Ryzen X3D işlemcide 3D V-Cache çekirdek parkını korumak için uygulanmaz.",
                EngineeringNote: "7900X3D/7950X3D/9900X3D/9950X3D işlemcilerde 3D V-Cache çekirdek yönlendirmesi çekirdek parkına bağlıdır; çekirdek parkını kapatmak oyunların önbelleksiz CCD'ye kaymasına yol açabileceği için bu modül otomatik olarak devre dışı tutulur.",
                State: ModuleState.NotApplicable,
                StateLabel: StateLabels.Gerekmez,
                RequiresAdmin: true, DiffRows: Array.Empty<SettingDiffRow>(), AffectedItems: Array.Empty<string>(),
                AutoRecommended: false,
                Tier: Tier, IconGlyph: IconGlyph);
        }

        string? scheme = ModuleHelpers.ResolveActivePowerScheme(hw);
        int? cp0 = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubProcessor, PowerNative.CpMinCores);
        int? cp1 = hw.IsHetero ? ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubProcessor, PowerNative.CpMinCores1) : null;
        int? aspm = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubPciExpress, PowerNative.PcieAspm);

        var (optimal, rows) = EvaluateParkingStatus(hw.IsHetero, cp0, cp1, aspm);

        bool coresAlreadyAwake = cp0 == 100 && (!hw.IsHetero || !cp1.HasValue || cp1 == 100);
        bool onlyAspmPending = coresAlreadyAwake && aspm.HasValue && aspm != 0;

        string shortSummary = onlyAspmPending
            ? (hw.IsLaptop
                ? "Çekirdekler zaten uyanık; prizde PCIe güç tasarrufunu (ASPM) kapatır (boşta ısı artabilir)."
                : "Çekirdekler zaten uyanık; yalnızca PCIe güç tasarrufunu (ASPM) kapatır.")
            : (hw.IsLaptop
                ? "Dizüstünde prizde çekirdekleri ve PCIe hattını uyanık tutar; boşta sıcaklık ve fan sesi artabilir."
                : "Masaüstü bilgisayarda işlemci çekirdeklerini ve PCIe hattını sürekli uyanık tutar.");

        string laptopWarn = hw.IsLaptop
            ? "Bu ayar masaüstü bilgisayarlar için tasarlanmıştır; laptoplarda boşta işlemci sıcaklığını +5–7°C artırıp fanların sürekli dönmesine yol açabilir."
            : "Masaüstü sistemlerde tüm çekirdekleri ve PCIe hattını uyanık tutarak uyanma gecikmesini azaltır; boşta güç tüketimini hafif artırır.";

        return new OptimizationModuleStatus(
            Id: Id, Title: Title, Category: Category,
            ShortSummary: shortSummary,
            EngineeringNote: "İşlemci çekirdeklerinin boşta uyku durumuna geçmesini ve PCIe hattının güç kısma geçişlerini kapatarak ani yük tepkisini hızlandırır. CPMINCORES=%100 (hibrit işlemcilerde ayrıca CPMINCORES1=%100) ve PCIe ASPM=0 ayarlar; Dual-CCD Ryzen X3D işlemcilerde kapalı tutulur.",
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
            RequiresAdmin: true, DiffRows: rows, AffectedItems: Array.Empty<string>(),
            AutoRecommended: false,
            ConflictWarning: hw.IsLaptop ? "Laptop tespit edildi: Boşta ısı ve fan sesi artışı yaratır." : null,
            Tier: Tier, TradeoffNote: laptopWarn, IconGlyph: IconGlyph);
    }

    public OperationResult Apply(
        HardwareSnapshot hw, BackupManager backupManager, bool isAdmin,
        OptimizationBackup? bundleBackup = null, List<string>? proofLines = null)
    {
        if (hw.IsDualCcdX3D)
            return new OperationResult(false, ModuleHelpers.T(
                "Dual-CCD Ryzen X3D işlemcide 3D V-Cache çekirdek parkını korumak için bu ayar uygulanmaz.",
                "This setting is blocked on dual-CCD Ryzen X3D CPUs to protect 3D V-Cache core parking."));
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;
        string? scheme = ModuleHelpers.ResolveActivePowerScheme(hw);
        if (string.IsNullOrWhiteSpace(scheme))
            return new OperationResult(false, ModuleHelpers.T("Aktif güç planı GUID'i okunamadı.", "Could not read active power scheme GUID."));

        int? cp0 = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubProcessor, PowerNative.CpMinCores);
        int? cp1 = hw.IsHetero ? ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubProcessor, PowerNative.CpMinCores1) : null;
        int? aspm = ModuleHelpers.ReadPowerAc(scheme, PowerNative.SubPciExpress, PowerNative.PcieAspm);

        var staged = new OptimizationBackup { ModuleId = Id, ModuleTitle = Title, RequiresAdmin = true };
        int written = 0;

        try
        {
            if (cp0.HasValue && ModuleHelpers.WritePowerAc(scheme, PowerNative.SubProcessor, PowerNative.CpMinCores, 100))
            {
                staged.PowerCfgEntries.Add(new PowerCfgBackupEntry
                {
                    SchemeGuid = scheme, SubGroupGuid = PowerNative.SubProcessor.ToString("D"),
                    SettingGuid = PowerNative.CpMinCores.ToString("D"), Label = "CPMINCORES (AC)",
                    AcValueIndex = cp0.Value, SourceModuleId = Id
                });
                written++;
            }
            if (hw.IsHetero && cp1.HasValue && ModuleHelpers.WritePowerAc(scheme, PowerNative.SubProcessor, PowerNative.CpMinCores1, 100))
            {
                staged.PowerCfgEntries.Add(new PowerCfgBackupEntry
                {
                    SchemeGuid = scheme, SubGroupGuid = PowerNative.SubProcessor.ToString("D"),
                    SettingGuid = PowerNative.CpMinCores1.ToString("D"), Label = "CPMINCORES1 (AC)",
                    AcValueIndex = cp1.Value, SourceModuleId = Id
                });
                written++;
            }
            if (aspm.HasValue && ModuleHelpers.WritePowerAc(scheme, PowerNative.SubPciExpress, PowerNative.PcieAspm, 0))
            {
                staged.PowerCfgEntries.Add(new PowerCfgBackupEntry
                {
                    SchemeGuid = scheme, SubGroupGuid = PowerNative.SubPciExpress.ToString("D"),
                    SettingGuid = PowerNative.PcieAspm.ToString("D"), Label = "PCIe ASPM (AC)",
                    AcValueIndex = aspm.Value, SourceModuleId = Id
                });
                written++;
            }

            if (written == 0)
                return new OperationResult(false, ModuleHelpers.T("Çekirdek park etme / PCIe ASPM değerleri yazılamadı.", "Could not write Core Parking / PCIe ASPM settings."));

            ModuleHelpers.ReactivatePowerScheme(scheme);
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            proofLines?.Add($"Core Parking & ASPM (AC): CPMINCORES={cp0}%->100%, ASPM={aspm}->0");
            return new OperationResult(
                true,
                ModuleHelpers.T("Çekirdek park etme ve PCIe ASPM prizde kapatıldı.", "Core Parking and PCIe ASPM disabled on AC power."),
                BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "DesktopCoreParkingOffModule.Apply") with { BackupFilePath = partialSaved };
        }
        catch (Exception ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return new OperationResult(
                false,
                ModuleHelpers.T($"Uygulama hatası: {ex.Message}", $"Apply error: {ex.Message}"),
                BackupFilePath: partialSaved);
        }
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        try
        {
            string? scheme = ModuleHelpers.ResolveActivePowerScheme(hw);
            if (string.IsNullOrWhiteSpace(scheme))
                return new OperationResult(false, ModuleHelpers.T("Aktif güç planı GUID'i okunamadı.", "Could not read active power scheme GUID."));

            ModuleHelpers.WritePowerAc(scheme, PowerNative.SubProcessor, PowerNative.CpMinCores, 0);
            if (hw.IsHetero)
                ModuleHelpers.WritePowerAc(scheme, PowerNative.SubProcessor, PowerNative.CpMinCores1, 0);
            ModuleHelpers.WritePowerAc(scheme, PowerNative.SubPciExpress, PowerNative.PcieAspm, 1);
            ModuleHelpers.ReactivatePowerScheme(scheme);
            return new OperationResult(
                true,
                ModuleHelpers.T("Çekirdek park etme ve PCIe ASPM varsayılan değerlere döndürüldü.", "Core Parking and PCIe ASPM restored to defaults."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "DesktopCoreParkingOffModule.Revert");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}

/// <summary>
/// Optional #7: Fast Startup Off + NTFS LastAccess + Narrow Safe OS Services (SysMain ONLY if IOCTL confirms SSD)
/// </summary>
public sealed class OsServicesFastStartupModule : IOptimizationModule
{
    public const string ModuleId = "os_services_faststartup";
    private const string PowerSessionKey = @"SYSTEM\CurrentControlSet\Control\Session Manager\Power";
    private const string FileSystemKey = @"SYSTEM\CurrentControlSet\Control\FileSystem";

    public string Id => ModuleId;
    public string Title => "Hızlı Başlatma ve Sistem Servisleri";
    public string Category => "Sistem";
    public ModuleTier Tier => ModuleTier.Optional;
    public bool RequiresAdmin => true;
    public string IconGlyph => "\uE713";

    private static List<(string Name, int TargetStartType)> GetTargetServices(HardwareSnapshot hw)
    {
        var list = new List<(string, int)>
        {
            ("DiagTrack", ServiceNative.StartTypeDisabled),
            ("WerSvc", ServiceNative.StartTypeManual),
            ("InventorySvc", ServiceNative.StartTypeManual)
        };

        // STRICT SSD GUARD: SysMain is included ONLY when IOCTL_STORAGE_QUERY_PROPERTY confirms SSD!
        if (hw.StorageC.IsSsdConfirmed)
            list.Add(("SysMain", ServiceNative.StartTypeDisabled));

        return list.Where(x => ServiceNative.ServiceExists(x.Item1)).ToList();
    }

    internal static (bool Optimal, List<SettingDiffRow> Rows, List<(string Name, int TargetStartType)> ServicesToWrite) EvaluateState(
        int? hiberboot,
        int? lastAccess,
        IEnumerable<(string Name, int TargetStartType, int? CurrentStartType)> serviceStates)
    {
        bool lastAccessOptimal = lastAccess.HasValue && (lastAccess.Value & 1) == 1;
        bool optimal = hiberboot == 0 && lastAccessOptimal;

        var rows = new List<SettingDiffRow>
        {
            new("HiberbootEnabled (Fast Startup)", hiberboot?.ToString() ?? "1", "0 (Temiz Açılış)", $@"HKLM\{PowerSessionKey}"),
            new("NtfsDisableLastAccessUpdate", lastAccess.HasValue ? $"0x{lastAccess.Value:X}" : "Varsayılan", "Kapalı (bit 0 = 1)", $@"HKLM\{FileSystemKey}")
        };
        var toWrite = new List<(string Name, int TargetStartType)>();

        foreach (var (svc, target, cur) in serviceStates)
        {
            var eval = ServiceNative.EvaluateStartTypeTarget(cur, target);
            if (!eval.IsCompliant) optimal = false;
            if (eval.ShouldWrite) toWrite.Add((svc, target));
            rows.Add(new SettingDiffRow($"Servis: {svc}", ServiceNative.FormatStartType(cur), eval.TargetLabel, $@"SCM\{svc}"));
        }

        return (optimal, rows, toWrite);
    }

    public OptimizationModuleStatus Inspect(HardwareSnapshot hw)
    {
        int? hiberboot = ModuleHelpers.ReadRegDword("HKLM", PowerSessionKey, "HiberbootEnabled");
        int? lastAccess = ModuleHelpers.ReadRegDword("HKLM", FileSystemKey, "NtfsDisableLastAccessUpdate");
        var services = GetTargetServices(hw);

        var serviceStates = services
            .Select(s => (s.Name, s.TargetStartType, ServiceNative.GetServiceStartType(s.Name)))
            .ToList();
        var (optimal, rows, _) = EvaluateState(hiberboot, lastAccess, serviceStates);

        string ssdNote = hw.StorageC.IsSsdConfirmed
            ? "C: diski IOCTL ile SSD doğrulandığı için SysMain pakete dahil."
            : "C: diski SSD olarak doğrulanamadığı için SysMain güvenli şekilde hariç tutuldu.";

        return new OptimizationModuleStatus(
            Id: Id, Title: Title, Category: Category,
            ShortSummary: "Her açılışta temiz başlangıç sağlar, seçili arka plan servislerini kısar.",
            EngineeringNote: "Windows Hızlı Başlatma kaynaklı çekirdek ve sürücü şişmesini önleyerek her açılışta temiz sistem yüklenmesini sağlar, seçili telemetri/önbellek servislerinin arka plan yükünü düşürür. HiberbootEnabled=0, NtfsDisableLastAccessUpdate=1 ve DiagTrack/WerSvc/InventorySvc (+ yalnızca SSD doğrulanırsa SysMain) ayarlar. " + ssdNote,
            State: optimal ? ModuleState.Optimal : ModuleState.Improvable,
            StateLabel: optimal ? StateLabels.Aktif : StateLabels.Uygulanabilir,
            RequiresAdmin: true, DiffRows: rows, AffectedItems: Array.Empty<string>(),
            AutoRecommended: false, Tier: Tier,
            TradeoffNote: "Hızlı Başlatma kapatıldığında soğuk açılış 2–4 sn uzayabilir ancak her açılışta temiz çekirdek ve sürücü yüklenir. SysMain kapatılması yalnızca IOCTL ile SSD doğrulanan sistemlerde etkinleşir.",
            IconGlyph: IconGlyph);
    }

    internal static (List<string> AppliedServices, List<string> FailedServices, List<ServiceStartTypeBackupEntry> CapturedBackups) ApplyServiceTargetsCore(
        IReadOnlyList<(string Name, int TargetStartType)> servicesToWrite,
        Func<string, ServiceStartTypeBackupEntry> captureBackup,
        Func<string, int, bool, (bool Ok, string Error)> setStartType)
    {
        var applied = new List<string>();
        var failed = new List<string>();
        var backups = new List<ServiceStartTypeBackupEntry>();

        foreach (var (svc, target) in servicesToWrite)
        {
            var svcBackup = captureBackup(svc);
            var (ok, err) = setStartType(svc, target, target == ServiceNative.StartTypeDisabled);
            if (ok)
            {
                backups.Add(svcBackup);
                applied.Add(svc);
            }
            else
            {
                failed.Add(svc);
                DiagnosticLog.Warn(
                    "OsServicesFastStartup.TrySetStartType",
                    $"Servis başlangıç türü ayarlanamadı: {svc} -> {target} ({err})");
            }
        }

        return (applied, failed, backups);
    }

    public OperationResult Apply(
        HardwareSnapshot hw, BackupManager backupManager, bool isAdmin,
        OptimizationBackup? bundleBackup = null, List<string>? proofLines = null)
    {
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        var services = GetTargetServices(hw);
        var servicesToWrite = new List<(string Name, int TargetStartType)>();
        foreach (var (svc, target) in services)
        {
            int? cur = ServiceNative.GetServiceStartType(svc);
            if (ServiceNative.EvaluateStartTypeTarget(cur, target).ShouldWrite)
                servicesToWrite.Add((svc, target));
        }

        var staged = new OptimizationBackup
        {
            ModuleId = Id, ModuleTitle = Title, RequiresAdmin = true
        };

        try
        {
            var hiberCap = BackupManager.CaptureRegistryValue("HKLM", PowerSessionKey, "HiberbootEnabled", false, Id);
            ModuleHelpers.WriteRegDword("HKLM", PowerSessionKey, "HiberbootEnabled", 0);
            staged.RegistryEntries.Add(hiberCap);

            var laCap = BackupManager.CaptureRegistryValue("HKLM", FileSystemKey, "NtfsDisableLastAccessUpdate", false, Id);
            int curLa = ModuleHelpers.ReadRegDword("HKLM", FileSystemKey, "NtfsDisableLastAccessUpdate") ?? unchecked((int)0x80000001);
            if ((curLa & 1) == 0)
                ModuleHelpers.WriteRegDword("HKLM", FileSystemKey, "NtfsDisableLastAccessUpdate", unchecked((int)0x80000001));
            staged.RegistryEntries.Add(laCap);

            var (appliedServices, failedServices, svcBackups) = ApplyServiceTargetsCore(
                servicesToWrite,
                svc => BackupManager.CaptureServiceStartType(svc, Id),
                (svc, target, stop) =>
                {
                    bool ok = ServiceNative.TrySetStartType(svc, target, stopIfRunning: stop, out string err);
                    return (ok, err);
                });
            staged.ServiceEntries.AddRange(svcBackups);

            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? savedPath);
            string svcSummary = appliedServices.Count > 0
                ? string.Join(", ", appliedServices)
                : (failedServices.Count > 0
                    ? ModuleHelpers.T("Servis yazılamadı", "No services updated")
                    : ModuleHelpers.T("Tümü zaten uyumlu/korundu", "All already compliant/preserved"));
            string failedSuffix = failedServices.Count > 0
                ? ModuleHelpers.T($" (Başarısız: {string.Join(", ", failedServices)})", $" (Failed: {string.Join(", ", failedServices)})")
                : string.Empty;

            proofLines?.Add(ModuleHelpers.T(
                $"OS Servis & FastStartup: Hiberboot=0, LastAccess=Kapalı, Yazılan Servisler={svcSummary}{failedSuffix}",
                $"OS Services & FastStartup: Hiberboot=0, LastAccess=Off, Updated Services={svcSummary}{failedSuffix}"));

            string message = failedServices.Count > 0
                ? ModuleHelpers.T(
                    $"Hızlı Başlatma ve NTFS LastAccess ayarlandı; {appliedServices.Count}/{servicesToWrite.Count} servis güncellendi (başarısız: {string.Join(", ", failedServices)}).",
                    $"Fast Startup and NTFS LastAccess applied; {appliedServices.Count}/{servicesToWrite.Count} service(s) updated (failed: {string.Join(", ", failedServices)}).")
                : ModuleHelpers.T(
                    $"Hızlı Başlatma, NTFS LastAccess ve {appliedServices.Count} servis ayarlandı.",
                    $"Fast Startup, NTFS LastAccess, and {appliedServices.Count} service(s) configured.");

            return new OperationResult(
                true,
                message,
                BackupFilePath: savedPath);
        }
        catch (UnauthorizedAccessException ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "OsServicesFastStartupModule.Apply") with { BackupFilePath = partialSaved };
        }
        catch (Exception ex)
        {
            ModuleHelpers.CommitBackupIfStandalone(staged, backupManager, bundleBackup, out string? partialSaved);
            return new OperationResult(
                false,
                ModuleHelpers.T($"Uygulama hatası: {ex.Message}", $"Apply error: {ex.Message}"),
                BackupFilePath: partialSaved);
        }
    }

    internal static (int RestoredCount, List<string> FailedServices) RevertDefaultServicesCore(
        Func<string, bool> serviceExists,
        Func<string, int, (bool Ok, string Error)> setStartType)
    {
        var defaults = new (string Name, int DefaultStartType)[]
        {
            ("DiagTrack", ServiceNative.StartTypeAutomatic),
            ("SysMain", ServiceNative.StartTypeAutomatic),
            ("WerSvc", ServiceNative.StartTypeManual),
            ("InventorySvc", ServiceNative.StartTypeManual)
        };

        int restored = 0;
        var failed = new List<string>();
        foreach (var (name, startType) in defaults)
        {
            if (!serviceExists(name)) continue;
            var (ok, err) = setStartType(name, startType);
            if (ok)
                restored++;
            else
            {
                failed.Add(name);
                DiagnosticLog.Warn(
                    "OsServicesFastStartup.RevertFallback",
                    $"Varsayılan servis başlangıç türü geri yüklenemedi: {name} -> {startType} ({err})");
            }
        }
        return (restored, failed);
    }

    public OperationResult Revert(HardwareSnapshot hw, BackupManager backupManager, bool isAdmin)
    {
        if (ModuleHelpers.TryRevertFromBackup(Id, backupManager, isAdmin) is { } res) return res;
        if (ModuleHelpers.RequireAdmin(isAdmin, Title, Id) is { } adminErr) return adminErr;

        try
        {
            ModuleHelpers.WriteRegDword("HKLM", PowerSessionKey, "HiberbootEnabled", 1);
            ModuleHelpers.WriteRegDword("HKLM", FileSystemKey, "NtfsDisableLastAccessUpdate", unchecked((int)0x80000002));
            var (_, failedServices) = RevertDefaultServicesCore(
                ServiceNative.ServiceExists,
                (name, startType) =>
                {
                    bool ok = ServiceNative.TrySetStartType(name, startType, stopIfRunning: false, out string err);
                    return (ok, err);
                });

            string winLabel = hw.OsInfo.IsWindows11 ? "Windows 11" : "Windows 10";
            if (failedServices.Count > 0)
            {
                return new OperationResult(
                    false,
                    ModuleHelpers.T(
                        $"Hızlı Başlatma ve NTFS LastAccess {winLabel} varsayılanına döndürüldü ancak bazı servisler geri yüklenemedi: {string.Join(", ", failedServices)}.",
                        $"Fast Startup and NTFS LastAccess restored to {winLabel} defaults, but some services failed: {string.Join(", ", failedServices)}."));
            }

            return new OperationResult(
                true,
                ModuleHelpers.T(
                    $"Hızlı Başlatma, NTFS LastAccess ve servisler {winLabel} varsayılanlarına döndürüldü.",
                    $"Fast Startup, NTFS LastAccess, and services restored to {winLabel} defaults."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex, "OsServicesFastStartupModule.Revert");
        }
        catch (Exception ex)
        {
            return new OperationResult(false, ModuleHelpers.T($"Geri alma hatası: {ex.Message}", $"Revert error: {ex.Message}"));
        }
    }
}
