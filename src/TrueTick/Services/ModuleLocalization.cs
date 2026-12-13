using System.Text.RegularExpressions;

namespace TrueTick.Services;

/// <summary>
/// 20 optimizasyon/bakım modülü, yedek başlıkları, donanım bulguları ve sistem etiketleri için tek kaynak TR/EN yerelleştirme katmanı.
/// </summary>
public static class ModuleLocalization
{
    private static readonly Regex BundleCountRegex = new(@"\((\d+)\s*(?:modül|modules?|en eski kayıt|oldest entries)\)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex ProfileBundleTitleRegex = new(@"^(?:Profil|Profile):\s*(.+?)\s*\((\d+)\s*(?:modül|modules?)\)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private sealed record ModuleMeta(
        string TrTitle,
        string EnTitle,
        string Category,
        string SummaryOptimal,
        string SummaryImprovable,
        string SummaryNotApplicable,
        string EngineeringNote,
        string? TradeoffNote
    );

    private static readonly Dictionary<string, ModuleMeta> Modules = new(StringComparer.OrdinalIgnoreCase)
    {
        ["win_game_prio_net"] = new(
            "Oyun Zamanlayıcı Önceliği",
            "Game Scheduler Priority",
            "System",
            "Game thread scheduling and multimedia priority are configured for low latency.",
            "Prioritizes active game threads and reduces background multimedia scheduling overhead.",
            "Not applicable on this system.",
            "Configures Win32PrioritySeparation=0x26, SystemResponsiveness=10%, preserves the Windows default NetworkThrottlingIndex=10, and sets MMCSS Games profile priorities (GPU/CPU/SFIO/Latency Sensitive). Low-risk scheduler preference with no direct FPS gain claims.",
            null),

        ["mouse_raw_precision"] = new(
            "Doğrudan Fare Hassasiyeti",
            "Direct Mouse Precision",
            "Input",
            "Pointer acceleration is disabled for 1:1 mouse movement.",
            "Disables Windows pointer acceleration for consistent 1:1 aiming precision.",
            "Not applicable on this system.",
            "Sets MouseSpeed=0, MouseThreshold1=0, and MouseThreshold2=0 under HKCU\\Control Panel\\Mouse.",
            null),

        ["nvme_apst_latency"] = new(
            "Disk Gecikme Koruması",
            "Storage Latency Guard",
            "Disk",
            "NVMe idle power transitions are disabled on AC power to prevent micro-stutter.",
            "Prevents NVMe sleep transitions on AC power that can cause in-game asset loading stutters.",
            "System drive does not require NVMe power state management.",
            "Sets NVMe Idle Timeout and Primary/Secondary Latency Tolerances to 0 ms on the active AC power plan.",
            null),

        ["usb_power_guard"] = new(
            "USB Çevre Birimi Güç Koruması",
            "USB Peripheral Power Guard",
            "Input",
            "USB selective suspend and USB 3 link power saving are disabled on AC.",
            "Prevents Windows from putting USB gaming peripherals into low-power sleep on AC.",
            "Not applicable on this system.",
            "Disables USB Selective Suspend and USB 3 Link Power Management on AC in the active power plan.",
            null),

        ["hybrid_cpu_epp"] = new(
            "Hibrit İşlemci Dengesi",
            "Hybrid CPU Balance",
            "System",
            "Performance and efficiency core EPP targets are balanced for responsive gaming on AC.",
            "Tunes heterogeneous P-Core / E-Core responsiveness and clears AC efficiency locks.",
            "Single-tier CPU architecture — hybrid core tuning is not needed.",
            "Configures AC PERFEPP (E-Core 60%), PERFEPP1 (P-Core 20%), LatencyHintEPP1 (0%), LatencyHintPerf1 (100%), and aligns AC power overlay.",
            "Three-tier architectures require manual confirmation before applying."),

        ["gpu_presentation_hygiene"] = new(
            "Grafik Sunum & Sürücü Hijyeni",
            "Graphics Presentation & Driver Hygiene",
            "Display",
            "Hardware GPU scheduling, flip presentation, and driver sleep guards are optimal.",
            "Optimizes hardware GPU scheduling, fullscreen optimizations, and prevents idle driver stalls.",
            "Not applicable on this GPU configuration.",
            "Ensures HwSchMode=2 (HAGS — required for DLSS/FSR Frame Generation; takes effect after restart), global FSO enabled (GameDVR_FSEBehaviorMode=0, GameDVR_HonorUserFSEBehaviorMode=0), and disables AMD EnableUlps on supported GPUs.",
            "Automatically excluded from the safe package on integrated-only or <6 GB VRAM GPUs; applying manually on low-VRAM hardware may increase memory pressure. Restart required for HAGS."),

        ["game_mode_dvr"] = new(
            "Oyun Modu & Arka Plan Kaydı",
            "Game Mode & Background Capture",
            "System",
            "Windows Game Mode is enabled and background DVR recording is disabled.",
            "Enables Windows Game Mode while turning off background video capture overhead.",
            "Not applicable on this system.",
            "Sets AutoGameModeEnabled=1, AppCaptureEnabled=0, and GameDVR_Enabled=0.",
            "Excluded from auto-package on dual-CCD X3D CPUs where core parking relies on Game Bar."),

        ["hybrid_gpu_routing"] = new(
            "Arka Plan Uygulama GPU Ayrımı",
            "Background App GPU Separation",
            "Display",
            "Detected background apps are routed to integrated graphics to keep discrete GPU dedicated to games.",
            "Routes detected background apps to integrated graphics so games keep full discrete GPU headroom.",
            "Single-GPU system — hybrid GPU separation is not needed.",
            "Writes token-preserving GpuPreference=1 entries in HKCU\\Software\\Microsoft\\DirectX\\UserGpuPreferences.",
            "Left manual on desktops where the monitor connects directly to the discrete GPU."),

        ["ethernet_eee_guard"] = new(
            "Ethernet Enerji Tasarrufu Freni",
            "Ethernet Energy Saving Brake",
            "Network",
            "Ethernet power-saving features are disabled on the active wired adapter.",
            "Disables wired adapter energy-saving states that can cause micro-latency spikes.",
            "No active wired Ethernet adapter detected.",
            "Disables supported EEE, Green Ethernet, and GigaLite power-saving keys on the active NIC driver.",
            null),

        ["audio_pure_stereo"] = new(
            "Saf Stereo Ses Çıkışı",
            "Pure Stereo Audio Output",
            "Audio",
            "Software audio post-processing effects are disabled on the default output device.",
            "Bypasses Windows software audio enhancements for lower latency pure stereo output.",
            "No default audio output endpoint detected.",
            "Sets Disable_SysFx=1 on the active default render endpoint in MMDevices with backup/restore.",
            "May disable virtual surround or EQ suites if you actively use third-party audio software."),

        ["win_telemetry_edge_guard"] = new(
            "Telemetri, P2P & Edge Freni",
            "Telemetry, P2P & Edge Brake",
            "System",
            "Telemetry level, P2P update sharing, and background Edge processes are constrained.",
            "Restricts background telemetry, P2P Windows Update uploads, and Edge background launch.",
            "Not applicable on this system.",
            "Sets AllowTelemetry (preserving stricter 0), DODownloadMode=0 (HTTP only), and disables Edge StartupBoost/BackgroundMode.",
            "Tradeoff: Browser cold launch may take slightly longer without background preloading. Because official HKLM policies are used, Windows Settings or Edge may show a 'Managed by your organization' banner until reverted."),

        ["global_timer_res"] = new(
            "Genel Zamanlayıcı Hassasiyeti",
            "Global Timer Precision",
            "System",
            "Global timer resolution requests are enabled.",
            "Enables system-wide propagation of fine-grained timer resolution requests.",
            "Not applicable on this system.",
            "Sets HKLM\\SYSTEM\\CurrentControlSet\\Control\\Session Manager\\kernel\\GlobalTimerResolutionRequests=1.",
            "Tradeoff: May slightly increase idle power draw and reduce laptop battery life."),

        ["nvidia_fvsvc_dgpu_sleep"] = new(
            "NVIDIA Boşta GPU Uyandırma Freni",
            "NVIDIA Idle GPU Wake Brake",
            "Display",
            "NVIDIA FrameView SDK service is disabled so it does not keep the discrete GPU awake.",
            "Disables NVIDIA FrameView SDK service to prevent unnecessary idle GPU wakeups.",
            "NVIDIA FrameView SDK service is not installed on this system.",
            "Sets FvSvc start type to Disabled (4) and stops the service cleanly.",
            "Tradeoff: NVIDIA performance overlay metrics remain unavailable while disabled; reboot recommended."),

        ["net_rsc_flowcontrol"] = new(
            "Ağ Paket Birleştirme Kapalı",
            "Network Packet Coalescing Off",
            "Network",
            "Receive Segment Coalescing is disabled on the active network adapter.",
            "Disables packet coalescing (RSC) that can introduce ping spikes in competitive games.",
            "Active network adapter does not expose RSC driver parameters.",
            "Disables supported *RscIPv4 / *RscIPv6 keys on the active adapter class registry key.",
            "Tradeoff: May slightly increase CPU usage during very high-bandwidth downloads."),

        ["win11_ai_widgets_brake"] = new(
            "Windows 11 AI & Widgets Freni",
            "Windows 11 AI & Widgets Brake",
            "System",
            "Windows AI features, Widgets policy, and AI fabric service are restrained.",
            "Disables taskbar Widgets, Click to Do, Recall data analysis, and curbs AI fabric overhead.",
            "Applies only to Windows 11 systems.",
            "Applies official HKLM policies (DisableClickToDo=1, DisableAIDataAnalysis=1, AllowNewsAndInterests=0), best-effort TaskbarDa=0, and preserves stricter service states.",
            "Tradeoff: Taskbar Widgets panel, Click to Do, and Windows AI screen analysis are disabled. Because official HKLM policies are used, Windows Settings may show 'Some settings are managed by your organization' until reverted."),

        ["dwm_mpo_toggle"] = new(
            "Çoklu Ekran Akıcılık",
            "Multi-Display Smoothness",
            "Display",
            "Multi-Plane Overlay (MPO) workaround is active (OverlayTestMode=5).",
            "Disables DWM Multi-Plane Overlay to eliminate windowed/mixed-Hz stuttering or flicker.",
            "Not applicable on this system.",
            "Sets HKLM\\SOFTWARE\\Microsoft\\Windows\\Dwm\\OverlayTestMode=5 (reboot required).",
            "Tradeoff: Usually unnecessary on single-display setups; apply only if you experience windowed stuttering or multi-monitor flicker."),

        ["desktop_core_parking_off"] = new(
            "Çekirdek Park Etme Kapalı",
            "Core Parking Disabled",
            "System",
            "All CPU cores remain unparked and PCIe ASPM is disabled on AC power.",
            "Keeps all CPU cores awake and disables PCIe link power saving on AC.",
            "Not applied on dual-CCD Ryzen X3D CPUs to protect 3D V-Cache core parking.",
            "Sets AC CPMINCORES=100% (plus CPMINCORES1=100% on hybrid CPUs) and PCIe ASPM=0. Disabled automatically on dual-CCD Ryzen X3D CPUs.",
            "Tradeoff: Designed for desktops; on laptops it raises idle temperatures and fan activity."),

        ["os_services_faststartup"] = new(
            "Hızlı Başlatma & Sistem Servisleri",
            "Fast Startup & System Services",
            "System",
            "Fast Startup is disabled, NTFS last-access tracking is off, and background services are tuned.",
            "Disables Fast Startup hibernation state, NTFS access writes, and non-essential telemetry services.",
            "Not applicable on this system.",
            "Sets HiberbootEnabled=0, NtfsDisableLastAccessUpdate, and sets DiagTrack/SysMain=4 and WerSvc/InventorySvc=3 (preserving existing 4).",
            "Tradeoff: Cold boot takes a few seconds longer in exchange for clean kernel sessions."),

        ["broken_tweak_repair"] = new(
            "Bozuk Eski Ayar Onarıcı",
            "Broken Legacy Tweak Repair",
            "Maintenance",
            "No broken or harmful legacy registry tweaks were found.",
            "Repairs broken legacy registry tweaks with automatic backup.",
            "No issues detected.",
            "Safely repairs IoPageLockLimit=1, Mouse/KeyboardDataQueueSize < 100, and broken GameDVR_DXGIHonorFSEWindowsCompatible=1.",
            "Maintenance tool; excluded from the automatic recommended package."),

        ["safe_temp_cleanup"] = new(
            "Güvenli Geçici Dosya Temizliği",
            "Safe Temporary File Cleanup",
            "Maintenance",
            "Temporary folders are clean.",
            "Cleans unlocked temporary files while strictly protecting GPU shader caches.",
            "Temporary folders are clean.",
            "Cleans unlocked files in %LOCALAPPDATA%\\Temp and CrashDumps while strictly excluding NVIDIA/AMD/D3D shader caches and .NET single-file extract directories.",
            "Maintenance tool (permanent deletion of unlocked temp files); shader caches are never touched.")
    };

    public static string TranslateStateLabel(ModuleState state, bool isManualRecommended = false)
    {
        if (!LocalizationService.IsEnglish)
        {
            return state switch
            {
                ModuleState.Optimal => StateLabels.Aktif,
                ModuleState.NotApplicable => StateLabels.Gerekmez,
                _ => isManualRecommended ? StateLabels.Manuel : StateLabels.Iyilestirilebilir
            };
        }

        return state switch
        {
            ModuleState.Optimal => Strings.StateActiveLabel,
            ModuleState.NotApplicable => Strings.StateNotNeededLabel,
            _ => isManualRecommended ? Strings.StateManualLabel : Strings.StateImprovableLabel
        };
    }

    public static string TranslateCategory(string trCategory)
    {
        if (!LocalizationService.IsEnglish)
            return trCategory;

        return trCategory switch
        {
            "Giriş" => "Input",
            "Görüntü" => "Display",
            "Sistem" => "System",
            "Disk" => "Disk",
            "Ağ" => "Network",
            "Ses" => "Audio",
            "Bakım" => "Maintenance",
            _ => trCategory
        };
    }

    public static bool TryGetModuleTitle(string moduleId, out string title)
    {
        title = string.Empty;
        if (string.IsNullOrWhiteSpace(moduleId))
            return false;

        string key = moduleId.Trim();
        if (Modules.TryGetValue(key, out var meta))
        {
            title = LocalizationService.IsEnglish ? meta.EnTitle : meta.TrTitle;
            return true;
        }

        switch (key.ToLowerInvariant())
        {
            case "usb_selective_suspend":
                var usb = Modules["usb_power_guard"];
                title = LocalizationService.IsEnglish ? usb.EnTitle : usb.TrTitle;
                return true;
            case "display_refresh_rate":
                title = Strings.HzBackupTitle;
                return true;
            case "game_gpu_preference":
                title = Strings.GameGpuBackupTitle;
                return true;
            case "startup_auditor":
                title = Strings.StartupBackupTitle;
                return true;
            default:
                return false;
        }
    }

    public static string TranslateModuleTitle(string moduleId, string fallbackTitle)
    {
        if (TryGetModuleTitle(moduleId, out string known))
            return known;

        return fallbackTitle;
    }

    public static string TranslateBackupTitle(string? moduleId, string? storedTitle, int entryCount = 0)
    {
        string id = (moduleId ?? string.Empty).Trim();
        if (TryGetModuleTitle(id, out string knownTitle))
            return knownTitle;

        string raw = storedTitle ?? string.Empty;
        switch (id.ToLowerInvariant())
        {
            case "recommended_bundle":
            {
                var m = BundleCountRegex.Match(raw);
                if (m.Success && int.TryParse(m.Groups[1].Value, out int count))
                    return Strings.EngineBundleRecommendedTitleFormat(count);
                return LocalizationService.IsEnglish ? "Recommended Package" : "Önerilenler Paketi";
            }
            case "drift_repair_bundle":
            {
                var m = BundleCountRegex.Match(raw);
                if (m.Success && int.TryParse(m.Groups[1].Value, out int count))
                    return Strings.EngineBundleDriftTitleFormat(count);
                return LocalizationService.IsEnglish ? "Drift Repair" : "Drift Onarımı";
            }
            case "profile_bundle":
            {
                var pm = ProfileBundleTitleRegex.Match(raw.Trim());
                if (pm.Success && int.TryParse(pm.Groups[2].Value, out int count))
                    return Strings.EngineBundleProfileTitleFormat(pm.Groups[1].Value.Trim(), count);
                return LocalizationService.IsEnglish ? "Profile Package" : "Profil Paketi";
            }
            case "consolidated_oldest":
            {
                var m = BundleCountRegex.Match(raw);
                int count = m.Success && int.TryParse(m.Groups[1].Value, out int parsed) ? parsed : entryCount;
                return Strings.BackupConsolidatedTitleFormat(Math.Max(0, count));
            }
            default:
                return string.IsNullOrWhiteSpace(raw) ? id : raw;
        }
    }

    public static OptimizationModuleStatus LocalizeModuleStatus(OptimizationModuleStatus status)
    {
        if (!LocalizationService.IsEnglish)
            return status;

        string stateLabel = TranslateStateLabel(
            status.State,
            isManualRecommended: status.Tier == ModuleTier.Recommended && !status.AutoRecommended);

        if (!Modules.TryGetValue(status.Id, out var meta))
        {
            return status with
            {
                Category = TranslateCategory(status.Category),
                StateLabel = stateLabel
            };
        }

        string summary = status.State switch
        {
            ModuleState.Optimal => meta.SummaryOptimal,
            ModuleState.NotApplicable => meta.SummaryNotApplicable,
            _ => meta.SummaryImprovable
        };

        if (string.Equals(status.Id, OptimizationEngine.ModDesktopCoreParkingOff, StringComparison.OrdinalIgnoreCase)
            && status.State != ModuleState.NotApplicable
            && !string.IsNullOrWhiteSpace(status.ConflictWarning))
        {
            summary = "Keeps CPU cores awake on AC power; may raise laptop idle heat and fan noise.";
        }

        var localizedRows = status.DiffRows
            .Select(r => r with
            {
                Label = TranslateCommonLabel(r.Label),
                CurrentValue = TranslateCommonValue(r.CurrentValue),
                TargetValue = TranslateCommonValue(r.TargetValue)
            })
            .ToList();

        string? conflict = string.IsNullOrWhiteSpace(status.ConflictWarning)
            ? null
            : TranslateConflictWarning(status.Id, status.ConflictWarning, status.IsHkcuLocked);

        return status with
        {
            Title = meta.EnTitle,
            Category = meta.Category,
            ShortSummary = summary,
            EngineeringNote = meta.EngineeringNote,
            StateLabel = stateLabel,
            TradeoffNote = meta.TradeoffNote ?? status.TradeoffNote,
            ConflictWarning = conflict,
            DiffRows = localizedRows
        };
    }

    public static string TranslateDeviceTypeLabel(string raw)
    {
        if (!LocalizationService.IsEnglish || string.IsNullOrWhiteSpace(raw))
            return raw;

        return raw
            .Replace("Masaüstü", "Desktop", StringComparison.OrdinalIgnoreCase)
            .Replace("Dizüstü", "Laptop", StringComparison.OrdinalIgnoreCase)
            .Replace("(Pilde • Enerji Tasarrufu)", "(On Battery • Energy Saver)", StringComparison.OrdinalIgnoreCase)
            .Replace("Enerji Tasarrufu", "Energy Saver", StringComparison.OrdinalIgnoreCase)
            .Replace("(Prizde)", "(AC Power)", StringComparison.OrdinalIgnoreCase)
            .Replace("(Pilde)", "(On Battery)", StringComparison.OrdinalIgnoreCase);
    }

    public static string TranslateTopologyLabel(string raw)
    {
        if (!LocalizationService.IsEnglish || string.IsNullOrWhiteSpace(raw))
            return raw;

        return raw
            .Replace("GPU Tespit Edilemedi", "No GPU Detected", StringComparison.OrdinalIgnoreCase)
            .Replace("Çoklu GPU", "Multi GPU", StringComparison.OrdinalIgnoreCase)
            .Replace("Hibrit", "Hybrid", StringComparison.OrdinalIgnoreCase)
            .Replace("Katmanlı", "Tier", StringComparison.OrdinalIgnoreCase)
            .Replace("Standart", "Standard", StringComparison.OrdinalIgnoreCase)
            .Replace("Homojen", "Uniform", StringComparison.OrdinalIgnoreCase)
            .Replace("Tek GPU", "Single GPU", StringComparison.OrdinalIgnoreCase)
            .Replace("Çift GPU", "Dual GPU", StringComparison.OrdinalIgnoreCase);
    }

    public static string TranslateUptime(string raw)
    {
        if (!LocalizationService.IsEnglish || string.IsNullOrWhiteSpace(raw))
            return raw;

        return raw
            .Replace(" gün", "d", StringComparison.Ordinal)
            .Replace(" sa", "h", StringComparison.Ordinal)
            .Replace(" dk", "m", StringComparison.Ordinal);
    }

    public static string TranslateSecurityFlag(string raw)
    {
        if (!LocalizationService.IsEnglish || string.IsNullOrWhiteSpace(raw))
            return raw;

        return raw
            .Replace("Açık (Korumalı)", "On (Protected)", StringComparison.OrdinalIgnoreCase)
            .Replace("Kapalı (Şifresiz)", "Off (Unencrypted)", StringComparison.OrdinalIgnoreCase)
            .Replace("Aktif (Şifreli)", "On (Encrypted)", StringComparison.OrdinalIgnoreCase)
            .Replace("Kısmi Şifreli", "Partially Encrypted", StringComparison.OrdinalIgnoreCase)
            .Replace("Etkinleştirme Bekliyor", "Pending Activation", StringComparison.OrdinalIgnoreCase)
            .Replace("Şifre Çözülüyor", "Decrypting", StringComparison.OrdinalIgnoreCase)
            .Replace("Şifreleniyor", "Encrypting", StringComparison.OrdinalIgnoreCase)
            .Replace("Askıda", "Suspended", StringComparison.OrdinalIgnoreCase)
            .Replace("Durum:", "Status:", StringComparison.OrdinalIgnoreCase)
            .Replace("Açık", "On", StringComparison.OrdinalIgnoreCase)
            .Replace("Kapalı", "Off", StringComparison.OrdinalIgnoreCase)
            .Replace("Duraklatıldı", "Paused", StringComparison.OrdinalIgnoreCase)
            .Replace("Kilitli", "Locked", StringComparison.OrdinalIgnoreCase)
            .Replace("Okunamadı", "Unavailable", StringComparison.OrdinalIgnoreCase)
            .Replace("Bilinmiyor", "Unknown", StringComparison.OrdinalIgnoreCase);
    }

    public static string TranslateRamSummary(MemorySnapshot mem)
    {
        if (!LocalizationService.IsEnglish)
            return mem.CapacityDisplay;
        if (mem.TotalGb <= 0) return "—";
        if (mem.InstalledGb > 0 && mem.InstalledGb >= mem.TotalGb)
            return $"{mem.InstalledGb:0.#} GB ({mem.TotalGb:0.0} GB usable)";
        return $"{mem.TotalGb:0.0} GB usable";
    }

    public static string TranslateRamSpeedSlots(MemorySnapshot mem)
    {
        if (!LocalizationService.IsEnglish)
            return mem.SpeedAndSlotSummary;

        if (mem.SpeedMTs > 0)
            return mem.PopulatedSlots > 0 ? $"{mem.SpeedMTs} MT/s • {mem.PopulatedSlots} slots used" : $"{mem.SpeedMTs} MT/s";
        return mem.PopulatedSlots > 0 ? $"{mem.PopulatedSlots} slots used" : "Speed/slot info unavailable";
    }

    public static string TranslateSmartFindingTitle(SmartFindingRecord f)
    {
        if (!LocalizationService.IsEnglish)
            return f.Title;

        return f.Key switch
        {
            "display_underclocked" => "Display running below max refresh rate",
            "display_mixed_hz" => "Mixed refresh-rate multi-monitor setup",
            "display_battery_60hz" => "Display running at reduced refresh rate on battery",
            "oem_suite_detected" => "OEM control software detected",
            "disk_full" => "System drive (C:) critically low on free space",
            "disk_low_space" => "System drive (C:) running low on free space",
            "uptime_over_5_days" => "Long system uptime detected",
            "startup_heavy" => "High startup app load",
            "ram_single_channel" => "Single-channel RAM detected",
            "ram_low_xmp" => "Memory running at base JEDEC speed",
            "ram_high_idle" => "High memory utilization",
            "ram_16gb_apu_uma" => "16 GB APU / UMA memory pressure",
            "pcie_link_width_drop" => "GPU PCIe link width below maximum",
            "rebar_disabled" => f.Title.Replace("Kapalı", "Disabled", StringComparison.OrdinalIgnoreCase),
            "hpet_forced" => "Forced HPET platform clock detected",
            "trim_disabled" => "SSD TRIM is disabled",
            "power_overlay_efficiency_lock" => "Power efficiency overlay lock active on AC",
            "improvable_modules" => "Recommended optimizations ready to apply",
            _ => f.Title
        };
    }

    public static string TranslateSmartFindingDetail(SmartFindingRecord f)
    {
        if (!LocalizationService.IsEnglish)
            return f.Detail;

        return f.Key switch
        {
            "display_underclocked" => "Display is running below its maximum supported refresh rate; raise it in Display Settings or via one-click fix.",
            "display_mixed_hz" => f.Detail.Contains("zaten etkin", StringComparison.OrdinalIgnoreCase)
                ? "Different refresh rates detected across displays; MPO protection (OverlayTestMode=5) is already active."
                : "Different refresh rates detected across displays; if you experience windowed stutter, consider the Multi-Display Smoothness option.",
            "display_battery_60hz" => "Display is running at 60 Hz while on battery to conserve power; automatic refresh change is paused on battery.",
            "oem_suite_detected" => "Changing power/performance modes inside OEM software may reset Windows power plan settings.",
            "disk_full" or "disk_low_space" => "Keeping at least 15% free space on C: helps preserve NVMe/SSD write consistency.",
            "uptime_over_5_days" => "A clean restart clears accumulated kernel/driver state (especially with Fast Startup).",
            "startup_heavy" => "Many startup apps launch at sign-in; review them in Maintenance -> Startup Auditor.",
            "ram_single_channel" => "Only 1 memory slot is populated; dual-channel memory improves 1% low frame times.",
            "ram_low_xmp" => "Memory appears to be running at default JEDEC speed; check XMP/EXPO in BIOS if supported.",
            "ram_high_idle" => "High RAM usage leaves less headroom for modern games.",
            "ram_16gb_apu_uma" => "Integrated GPU UMA allocation reduces available system memory; heavy games may experience memory pressure.",
            "pcie_link_width_drop" => "Discrete GPU is operating below its rated PCIe lane width; verify slot seating or power state.",
            "rebar_disabled" => "Resizable BAR appears disabled on your discrete GPU (<=256 MB PCIe BAR window). You can enable Above 4G Decoding and ReBAR in BIOS if supported.",
            "hpet_forced" => "Forced platform clock (useplatformclock) can increase timer overhead.",
            "trim_disabled" => "Enabling TRIM preserves long-term SSD/NVMe write performance.",
            "power_overlay_efficiency_lock" => f.Detail.Contains("Ayarlar > Sistem > Güç", StringComparison.OrdinalIgnoreCase)
                ? "Windows power slider is locked to efficiency mode on AC power. Set Power Mode to 'Balanced' or 'Best performance' in Settings > System > Power."
                : "Windows power slider is locked to efficiency mode on AC power; applying Hybrid CPU Balance aligns it to Balanced.",
            "improvable_modules" => "Hardware-matched, backed-up baseline optimizations are ready to apply with one-click undo.",
            _ => f.Detail
        };
    }

    public static string? TranslateSmartFindingAction(string? actionKey, string? fallbackLabel)
    {
        if (!LocalizationService.IsEnglish || string.IsNullOrWhiteSpace(fallbackLabel))
            return fallbackLabel;

        return actionKey switch
        {
            AdvisorEngine.ActionOpenDisplay => "Display Settings",
            AdvisorEngine.ActionOpenStorage => "Storage Settings",
            AdvisorEngine.ActionOpenStartup => "Startup Apps",
            AdvisorEngine.ActionGoOptimizations => Strings.BriefingGoOptimizationsAction,
            AdvisorEngine.ActionRepairDrift => Strings.StatusRepairDrift,
            _ => fallbackLabel
        };
    }

    private static string TranslateConflictWarning(string moduleId, string fallback, bool isHkcuLocked)
    {
        if (isHkcuLocked
            || fallback.Contains("farklı bir yönetici", StringComparison.OrdinalIgnoreCase)
            || fallback.Contains("different administrator account", StringComparison.OrdinalIgnoreCase))
        {
            return Strings.CrossAccountHkcuLockReason;
        }

        return moduleId switch
        {
            OptimizationEngine.ModHybridCpuEpp => fallback.Contains("katmanlı", StringComparison.OrdinalIgnoreCase)
                ? Strings.CautionThreeTierCpu
                : fallback.Contains("verimlilik", StringComparison.OrdinalIgnoreCase)
                    ? "Windows is locked to 'Best Power Efficiency' on AC; applying aligns it to Balanced (00000000)."
                    : fallback.Contains("profil değişimleri", StringComparison.OrdinalIgnoreCase)
                        ? "Note: Changing power/performance modes in OEM control software may reset Windows power plan settings."
                        : Strings.CautionThreeTierCpu,
            OptimizationEngine.ModHybridGpuRouting => Strings.CautionHybridGpuDesktop,
            OptimizationEngine.ModAudioPureStereo => Strings.CautionAudioSuiteDetected,
            OptimizationEngine.ModDesktopCoreParkingOff => Strings.CautionCoreParking,
            OptimizationEngine.ModGameModeDvr => Strings.CautionDualCcdX3d,
            OptimizationEngine.ModGpuPresentationHygiene => Strings.CautionLowVramOrIgpu,
            _ => fallback
        };
    }

    internal static string TranslateCommonLabel(string label)
    {
        if (string.IsNullOrWhiteSpace(label)) return label;
        return label
            .Replace("Varsayılan Çıkış", "Default Output", StringComparison.Ordinal)
            .Replace("Eski Discord/Opera GX Kayıtları", "Stale Discord/Opera GX Entries", StringComparison.Ordinal)
            .Replace("FvSvc Başlangıç Türü", "FvSvc Startup Type", StringComparison.Ordinal)
            .Replace("FvSvc Çalışma Durumu", "FvSvc Running State", StringComparison.Ordinal)
            .Replace("(Widgets Politikası)", "(Widgets Policy)", StringComparison.Ordinal)
            .Replace("(En İyi Çaba)", "(Best Effort)", StringComparison.Ordinal)
            .Replace("Servis: ", "Service: ", StringComparison.Ordinal);
    }

    internal static string TranslateCommonValue(string val)
    {
        if (string.IsNullOrWhiteSpace(val)) return val;
        return val
            .Replace("Windows Seçsin", "Let Windows decide", StringComparison.Ordinal)
            .Replace("Ayarlı Değil", "Not Set", StringComparison.Ordinal)
            .Replace("ölü kayıt", "stale entries", StringComparison.Ordinal)
            .Replace("Self-Healing Temizlik", "Self-Healing Cleanup", StringComparison.Ordinal)
            .Replace("Spotify kapatılınca true", "true when Spotify closes", StringComparison.Ordinal)
            .Replace("WARP CPU yükü", "WARP CPU load", StringComparison.Ordinal)
            .Replace("Kurulu değil", "Not installed", StringComparison.Ordinal)
            .Replace("Desteklenmiyor", "Unsupported", StringComparison.Ordinal)
            .Replace("Efektler Açık", "Effects On", StringComparison.Ordinal)
            .Replace("Kapalı / Saf", "Off / Pure", StringComparison.Ordinal)
            .Replace("Varsayılan format", "Default format", StringComparison.Ordinal)
            .Replace("Varsayılan", "Default", StringComparison.Ordinal)
            .Replace("Devre Dışı", "Disabled", StringComparison.Ordinal)
            .Replace("Kapalı", "Off", StringComparison.Ordinal)
            .Replace("Açık", "On", StringComparison.Ordinal)
            .Replace("Korunur", "Preserved", StringComparison.Ordinal)
            .Replace("Silinecek", "Will be deleted", StringComparison.Ordinal)
            .Replace("Güvenli", "Safe", StringComparison.Ordinal)
            .Replace("Temiz Açılış", "Clean Boot", StringComparison.Ordinal)
            .Replace("Temiz", "Clean", StringComparison.Ordinal)
            .Replace("Yok — temiz", "None — clean", StringComparison.Ordinal)
            .Replace("Yok", "None", StringComparison.Ordinal)
            .Replace("Dengeli", "Balanced", StringComparison.Ordinal)
            .Replace("Elle", "Manual", StringComparison.Ordinal)
            .Replace("Otomatik", "Automatic", StringComparison.Ordinal)
            .Replace("Çalışıyor", "Running", StringComparison.Ordinal)
            .Replace("Durduruldu", "Stopped", StringComparison.Ordinal)
            .Replace("En iyi çaba", "Best effort", StringComparison.Ordinal)
            .Replace("Makine politikasıyla kapalı", "Disabled via machine policy", StringComparison.Ordinal)
            .Replace("Saf Stereo", "Pure Stereo", StringComparison.Ordinal)
            .Replace("Kilitli olmayanları temizle", "Clean unlocked files", StringComparison.Ordinal)
            .Replace("kilitli atlandı", "locked skipped", StringComparison.Ordinal)
            .Replace("Temizle", "Clean", StringComparison.Ordinal)
            .Replace("dosya", "files", StringComparison.Ordinal)
            .Replace("Yalnız HTTP", "HTTP Only", StringComparison.Ordinal)
            .Replace("FSO Etkin", "FSO Enabled", StringComparison.Ordinal)
            .Replace("Etkin", "Enabled", StringComparison.Ordinal)
            .Replace("En Az", "Minimal", StringComparison.Ordinal)
            .Replace("Maksimum", "Maximum", StringComparison.Ordinal)
            .Replace("Orta", "Moderate", StringComparison.Ordinal)
            .Replace("Maks", "Max", StringComparison.Ordinal)
            .Replace("Okunamadı", "Unavailable", StringComparison.Ordinal);
    }
}
