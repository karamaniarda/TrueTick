using System.IO;
using TrueTick.Services;

namespace TrueTick.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static int Main()
    {
        RunTest("1. Türkçe & İngilizce powercfg hex ayrıştırma (aralıklı çıktılar dahil)", Test1_PowerCfgMultilingual);
        RunTest("2. recommended_bundle içinden tekil modül Revert gerçek yedek eşleştirme", Test2_BundlePartialRevertMatch);
        RunTest("3. Sanal GPU, tek GPU ve gerçek hibrit GPU sınıflandırması", Test3_GpuClassification);
        RunTest("4. 3 katmanlı Intel Core Ultra + eksik PERFEPP1 güvenlik filtresi", Test4_ThreeTierCpuAndMissingPerfEpp1);
        RunTest("5. Ses yazılımı varken DisableSysFx AutoRecommended=false kuralı", Test5_AudioSuiteGuard);
        RunTest("6. Bozuk/eksik JSON yedek dosyası çökmeme testi", Test6_CorruptedBackupJson);
        RunTest("7. Markdown teşhis raporu gizlilik maskeleme kontrolü", Test7_MarkdownPrivacySanitization);
        RunTest("8. MigrateLegacyDataIfNeeded eski yedek göçü ve ezmeme koruması", Test8_LegacyBackupMigration);
        RunTest("9. RestoreAll kronolojik en eski orijinal değer birleştirme ve kısmi NVMe koruması", Test9_RestoreAllChronologicalConsolidation);

        Console.WriteLine();
        Console.WriteLine($"TOPLAM: {_passed}/{_passed + _failed} PASS");
        return _failed == 0 ? 0 : 1;
    }

    private static void RunTest(string name, Action body)
    {
        try
        {
            body();
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"[FAIL] {name} -> {ex.Message}");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void Test1_PowerCfgMultilingual()
    {
        const string nvmeGuid = "d639518a-e56d-4345-8af2-b9f32fb26109";
        const string eppGuid = "36687f9e-e3a5-4dbf-b1dc-15eb381c6863";
        const string usbGuid = "48e6b7a6-50f5-4782-a5d4-53bb8f07e226";

        string enRange = $"""
            Power Scheme GUID: 381b4222-f694-41f0-9685-ff5bb260df2e  (Balanced)
              Subgroup GUID: 0012ee47-9041-4b5d-9b77-535fba8b1442  (Hard disk)
                Power Setting GUID: {nvmeGuid}  (Primary NVMe Idle Timeout)
                  Minimum Possible Setting: 0x00000000
                  Maximum Possible Setting: 0x0000ea60
                  Possible Settings increment: 0x00000001
                  Possible Settings units: milliseconds
                Current AC Power Setting Index: 0x00000064
                Current DC Power Setting Index: 0x0000001e
            """;

        string trRange = $"""
            Güç Düzeni GUID'si: 381b4222-f694-41f0-9685-ff5bb260df2e  (Dengeli)
              Alt Grup GUID'si: 54533251-82be-4824-96c1-47b60b740d00  (İşlemci güç yönetimi)
                Güç Ayarı GUID'si: {eppGuid}  (İşlemci enerji performansı ilkesi)
                  En Düşük Olası Ayar: 0x00000000
                  En Yüksek Olası Ayar: 0x00000064
                  Olası Ayarlar artışı: 0x00000001
                Geçerli AC Güç Ayarı Dizini: 0x0000003c
                Geçerli DC Güç Ayarı Dizini: 0x00000050
            """;

        string trDiscrete = $"""
            Güç Düzeni GUID'si: 381b4222-f694-41f0-9685-ff5bb260df2e  (Dengeli)
              Alt Grup GUID'si: 2a737441-1930-4402-8d77-b2bebba308a3  (USB ayarları)
                Güç Ayarı GUID'si: {usbGuid}  (USB seçmeli askıya alma ayarı)
                  Olası Ayar Dizini: 000
                  Olası Ayar Açıklayıcı Adı: Devre dışı
                  Olası Ayar Dizini: 001
                  Olası Ayar Açıklayıcı Adı: Etkin
                Geçerli AC Güç Ayarı Dizini: 0x00000001
                Geçerli DC Güç Ayarı Dizini: 0x00000000
            """;

        Assert(OptimizationEngine.ParsePowerCfgAcIndexFromOutput(enRange, nvmeGuid) == 100, "EN range AC değeri 100 bekleniyordu.");
        Assert(OptimizationEngine.ParsePowerCfgAcIndexFromOutput(trRange, eppGuid) == 60, "TR range AC değeri 60 bekleniyordu.");
        Assert(OptimizationEngine.ParsePowerCfgAcIndexFromOutput(trDiscrete, usbGuid) == 1, "TR discrete AC değeri 1 bekleniyordu.");
        Assert(OptimizationEngine.ParsePowerCfgAcIndexFromOutput(trDiscrete, nvmeGuid) is null, "Yanlış GUID için null bekleniyordu.");
    }

    private static void Test2_BundlePartialRevertMatch()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTickTests_{Guid.NewGuid():N}");
        string backupDir = Path.Combine(tempRoot, "Backups");
        try
        {
            var bm = new BackupManager(backupDir);
            var bundle = new OptimizationBackup
            {
                ModuleId = "recommended_bundle",
                ModuleTitle = "Önerilenler Paketi (3 modül)",
                CreatedAt = DateTime.Now,
                RequiresAdmin = true,
                RegistryEntries = new List<RegistryBackupEntry>
                {
                    new()
                    {
                        Hive = "HKLM",
                        SubKey = @"SYSTEM\CurrentControlSet\Control\PriorityControl",
                        ValueName = "Win32PrioritySeparation",
                        Existed = true,
                        Kind = "DWord",
                        DWordValue = 26,
                        SourceModuleId = OptimizationEngine.ModWinGamePrioNet
                    },
                    new()
                    {
                        Hive = "HKCU",
                        SubKey = @"System\GameConfigStore",
                        ValueName = "GameDVR_Enabled",
                        Existed = true,
                        Kind = "DWord",
                        DWordValue = 0,
                        SourceModuleId = OptimizationEngine.ModGameModeDvr
                    }
                },
                PowerCfgEntries = new List<PowerCfgBackupEntry>
                {
                    new()
                    {
                        SchemeGuid = "381b4222-f694-41f0-9685-ff5bb260df2e",
                        SubGroupGuid = "0012ee47-9041-4b5d-9b77-535fba8b1442",
                        SettingGuid = "d639518a-e56d-4345-8af2-b9f32fb26109",
                        Label = "NVMe Idle Timeout (AC)",
                        AcValueIndex = 125,
                        SourceModuleId = OptimizationEngine.ModNvmeApst
                    }
                }
            };
            bm.SaveBackup(bundle);

            var foundPrio = bm.FindLatestEntriesForModule(OptimizationEngine.ModWinGamePrioNet, out _);
            Assert(foundPrio is not null, "recommended_bundle içinden win_game_prio_net bulunamadı.");
            Assert(foundPrio!.RegistryEntries.Count == 1 && foundPrio.PowerCfgEntries.Count == 0, "Sadece ilgili modül kayıtları dönmeli.");
            Assert(foundPrio.RegistryEntries[0].DWordValue == 26, "Kullanıcının gerçek eski değeri (26) korunmalı.");

            var foundNvme = bm.FindLatestEntriesForModule(OptimizationEngine.ModNvmeApst, out _);
            Assert(foundNvme is not null && foundNvme.PowerCfgEntries.Count == 1 && foundNvme.PowerCfgEntries[0].AcValueIndex == 125,
                "NVMe paket yedeği gerçek AC değeri (125) eşleşmedi.");

            var foundMissing = bm.FindLatestEntriesForModule(OptimizationEngine.ModUsbSelectiveSuspend, out _);
            Assert(foundMissing is null, "Pakette olmayan modül için null dönmeli.");
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static void Test3_GpuClassification()
    {
        var singleWithVirtuals = HardwareProbe.ClassifyGpus(new[]
        {
            new GpuDeviceInfo("NVIDIA GeForce RTX 4070", "32.0.15.0", "01.01.2026"),
            new GpuDeviceInfo("Parsec Virtual Display Adapter", "0.41.0", ""),
            new GpuDeviceInfo("spacedesk Graphics Adapter", "1.0.0", ""),
            new GpuDeviceInfo("OBS Virtual Display", "1.0.0", ""),
            new GpuDeviceInfo("Microsoft Basic Display Adapter", "10.0.0", "")
        });
        Assert(singleWithVirtuals.GpuDevices.Count == 1, $"Sanal adaptörler filtrelenmeli; kalan={singleWithVirtuals.GpuDevices.Count}");
        Assert(!singleWithVirtuals.IsHybridGpu && singleWithVirtuals.GpuTopologyBadge == "Tek GPU", "Tek gerçek GPU hibrit sayılmamalı.");

        var dualDiscrete = HardwareProbe.ClassifyGpus(new[]
        {
            new GpuDeviceInfo("NVIDIA GeForce RTX 5070", "32.0", ""),
            new GpuDeviceInfo("AMD Radeon RX 7900 XTX", "32.0", "")
        });
        Assert(dualDiscrete.GpuDevices.Count == 2 && !dualDiscrete.IsHybridGpu, "İki harici GPU hibrit (iGPU+dGPU) sayılmamalı.");

        var realHybrid = HardwareProbe.ClassifyGpus(new[]
        {
            new GpuDeviceInfo("AMD Radeon(TM) 860M Graphics", "32.0", ""),
            new GpuDeviceInfo("NVIDIA GeForce RTX 5070 Laptop GPU", "32.0", ""),
            new GpuDeviceInfo("IddSampleDriver Virtual Display", "1.0", "")
        });
        Assert(realHybrid.GpuDevices.Count == 2 && realHybrid.IsHybridGpu && realHybrid.GpuTopologyBadge == "Çift GPU (Hibrit)",
            "Gerçek entegre + harici GPU hibrit olarak tanınmalı.");
    }

    private static void Test4_ThreeTierCpuAndMissingPerfEpp1()
    {
        // 3 katmanlı Intel Core Ultra (P=2, E=1, LP-E=0)
        var coreUltraEntries = new List<(short Group, byte Lp, byte Core, byte Eff)>
        {
            (0, 0, 0, 2), (0, 1, 0, 2), // P-Core (2 LP)
            (0, 2, 1, 1), (0, 3, 2, 1), // E-Core (2 LP)
            (0, 4, 3, 0), (0, 5, 4, 0)  // LP-E Core (2 LP)
        };
        var topo = HardwareProbe.AnalyzeCpuSetEntries(coreUltraEntries, 6);
        Assert(topo.IsHetero && topo.EfficiencyClassCount == 3, "3 katmanlı hibrit CPU EfficiencyClassCount=3 olmalı.");
        Assert(topo.PerfCount == 2 && topo.EffCount == 4, "Orta E-Core katmanı kaybedilmemeli (Perf=2, Eff=4).");

        var hw3Tier = CreateMockHardware(isHetero: true, efficiencyClassCount: 3);
        var st3Tier = OptimizationEngine.EvaluateHybridCpuStatus(hw3Tier, epp0: 50, epp1: 50);
        Assert(st3Tier.State == ModuleState.Improvable && !st3Tier.AutoRecommended && !string.IsNullOrWhiteSpace(st3Tier.ConflictWarning),
            "3+ katmanlı CPU'da AutoRecommended=false ve ConflictWarning dolu olmalı.");

        var hw2Tier = CreateMockHardware(isHetero: true, efficiencyClassCount: 2);
        var stMissingEpp1 = OptimizationEngine.EvaluateHybridCpuStatus(hw2Tier, epp0: 50, epp1: null);
        Assert(stMissingEpp1.State == ModuleState.NotApplicable && !stMissingEpp1.AutoRecommended,
            "PERFEPP1 eksikse modül NotApplicable olmalı.");

        var stMissingEpp0 = OptimizationEngine.EvaluateHybridCpuStatus(hw2Tier, epp0: null, epp1: 20);
        Assert(stMissingEpp0.State == ModuleState.NotApplicable && !stMissingEpp0.AutoRecommended,
            "PERFEPP eksikse modül NotApplicable olmalı.");
    }

    private static void Test5_AudioSuiteGuard()
    {
        var (oem, audio) = HardwareProbe.MatchSoftwareSuites(
            new[] { "OmenCap", "SSAudioSvc", "NahimicService" },
            new[] { "Logitech G HUB", "Armoury Crate" });

        Assert(oem.Contains("OMEN Gaming Hub") && oem.Contains("Armoury Crate"), "OEM yazılımları tespit edilmeli.");
        Assert(audio.Contains("SteelSeries GG/Sonar") && audio.Contains("Nahimic") && audio.Contains("Logitech G HUB"),
            "Ses yazılımları tespit edilmeli.");

        var ep = new DefaultAudioEndpointInfo("{test-guid}", "Test Headset", "48000 Hz / 24-bit Stereo", 0, @"SOFTWARE\Test\FxProperties");
        var guarded = OptimizationEngine.EvaluateAudioPureStereoStatus(ep, new[] { "SteelSeries GG/Sonar" });
        Assert(guarded.State == ModuleState.Improvable && !guarded.AutoRecommended && guarded.ConflictWarning is not null && guarded.ConflictWarning.Contains("SteelSeries"),
            "Ses yazılımı varken DisableSysFx AutoRecommended=false ve uyarılı olmalı.");

        var clean = OptimizationEngine.EvaluateAudioPureStereoStatus(ep, Array.Empty<string>());
        Assert(clean.State == ModuleState.Improvable && clean.AutoRecommended && clean.ConflictWarning is null,
            "Ses yazılımı yokken DisableSysFx AutoRecommended=true olmalı.");
    }

    private static void Test6_CorruptedBackupJson()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTickTests_{Guid.NewGuid():N}");
        string backupDir = Path.Combine(tempRoot, "Backups");
        try
        {
            Directory.CreateDirectory(backupDir);
            string fCorrupt = Path.Combine(backupDir, "corrupt_syntax.json");
            string fNullLists = Path.Combine(backupDir, "null_lists.json");
            string fBadGuid = Path.Combine(backupDir, "bad_guid.json");

            File.WriteAllText(fCorrupt, "{ invalid json !!!");
            File.WriteAllText(fNullLists, """{"ModuleId":"test_null","RegistryEntries":null,"PowerCfgEntries":null}""");
            File.WriteAllText(fBadGuid, """{"ModuleId":"test_bad","PowerCfgEntries":[{"SchemeGuid":"not-a-guid","SubGroupGuid":"bad","SettingGuid":"bad","AcValueIndex":-5}]}""");

            var bm = new BackupManager(backupDir);
            var listed = bm.ListBackups();
            Assert(listed.Count == 2, $"Bozuk JSON atlanmalı, 2 geçerli JSON listelenmeli; gerçek={listed.Count}");

            Assert(bm.InspectBackupDiff(fCorrupt).Count == 0, "Bozuk JSON diff çökmeden boş dönmeli.");
            Assert(bm.InspectBackupDiff(fNullLists).Count == 0, "Null listeli JSON diff çökmeden boş dönmeli.");
            Assert(bm.InspectBackupDiff(fBadGuid).Count == 0, "Geçersiz GUID diff çökmeden atlanmalı.");

            var rCorrupt = bm.RestoreBackupFile(fCorrupt, isAdmin: true);
            Assert(!rCorrupt.Success, "Bozuk JSON restore başarısız dönmeli.");
            var rNull = bm.RestoreBackupFile(fNullLists, isAdmin: true);
            Assert(!rNull.Success, "Boş/null JSON restore başarısız dönmeli.");
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static void Test7_MarkdownPrivacySanitization()
    {
        string raw = """
            # Test Rapor
            - Yol: C:\Users\TestUser99\AppData\Local\Discord\app-1.0\Discord.exe
            - Kullanıcı: TestUser99
            - Makine: DESKTOP-MYPC42
            """;

        string sanitized = OptimizationEngine.SanitizeReportPrivacy(
            raw,
            userProfileOverride: @"C:\Users\TestUser99",
            userNameOverride: "TestUser99",
            machineNameOverride: "DESKTOP-MYPC42");

        Assert(!sanitized.Contains("TestUser99", StringComparison.OrdinalIgnoreCase), "Kullanıcı adı raporda sızmamalı.");
        Assert(!sanitized.Contains("DESKTOP-MYPC42", StringComparison.OrdinalIgnoreCase), "Bilgisayar adı raporda sızmamalı.");
        Assert(sanitized.Contains("%USERPROFILE%", StringComparison.Ordinal), "Profil yolu %USERPROFILE% ile maskelenmeli.");

        // Gerçek ortam değişkenleriyle de BuildDiagnosticMarkdownReport sızıntı kontrolü
        var bm = new BackupManager(Path.Combine(Path.GetTempPath(), $"TrueTickTests_{Guid.NewGuid():N}"));
        var engine = new OptimizationEngine(bm);
        var hw = CreateMockHardware(isHetero: false, efficiencyClassCount: 1);
        string report = engine.BuildDiagnosticMarkdownReport(hw, Array.Empty<OptimizationModuleStatus>());
        string realProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert(!report.Contains(realProfile, StringComparison.OrdinalIgnoreCase), "Gerçek profil yolu Markdown raporuna sızmamalı.");
    }

    private static void Test8_LegacyBackupMigration()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTickTests_{Guid.NewGuid():N}");
        string legacyDir = Path.Combine(tempRoot, "Legacy");
        string legacyBackups = Path.Combine(legacyDir, "Backups");
        string targetDir = Path.Combine(tempRoot, "TrueTick");
        string targetBackups = Path.Combine(targetDir, "Backups");

        try
        {
            Directory.CreateDirectory(legacyBackups);
            Directory.CreateDirectory(targetBackups);

            string legacyOnlyBackup = Path.Combine(legacyBackups, "backup_old_20261201.json");
            string collidingLegacy = Path.Combine(legacyBackups, "backup_same_20261202.json");
            string collidingTarget = Path.Combine(targetBackups, "backup_same_20261202.json");
            string legacyRestore = Path.Combine(legacyDir, "restore_state.json");

            File.WriteAllText(legacyOnlyBackup, """{"ModuleId":"old_mod","RegistryEntries":[]}""");
            File.WriteAllText(collidingLegacy, """{"ModuleId":"legacy_version"}""");
            File.WriteAllText(collidingTarget, """{"ModuleId":"target_existing_must_not_be_overwritten"}""");
            File.WriteAllText(legacyRestore, """{"LastSuccessUtc":"2026-12-05T10:00:00Z"}""");

            int copied = BackupManager.MigrateLegacyDataIfNeeded(legacyDir, targetDir);
            Assert(copied == 2, $"Yalnızca 2 eksik dosya kopyalanmalı (backup_old + restore_state); kopyalanan={copied}");

            string migratedOld = Path.Combine(targetBackups, "backup_old_20261201.json");
            Assert(File.Exists(migratedOld), "Eski yedek TrueTick klasörüne kopyalanmalı.");
            Assert(File.ReadAllText(collidingTarget).Contains("target_existing_must_not_be_overwritten"),
                "Hedefte mevcut olan dosya kesinlikle ezilmemeli.");
            Assert(File.Exists(Path.Combine(targetDir, "restore_state.json")), "restore_state.json kopyalanmalı.");
            Assert(Directory.Exists(legacyDir) && File.Exists(legacyOnlyBackup), "Eski klasör ve dosyaları silinmemeli.");

            // İkinci çağrı idempotent olmalı (0 dosya kopyalanır)
            int copiedSecond = BackupManager.MigrateLegacyDataIfNeeded(legacyDir, targetDir);
            Assert(copiedSecond == 0, $"Tekrar çağrıda 0 kopyalama bekleniyordu; gerçek={copiedSecond}");
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static void Test9_RestoreAllChronologicalConsolidation()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"TrueTickTests_{Guid.NewGuid():N}");
        string backupDir = Path.Combine(tempRoot, "Backups");
        try
        {
            var bm = new BackupManager(backupDir);
            var t0 = new DateTime(2026, 12, 5, 10, 0, 0);
            var t1 = t0.AddMinutes(5);

            var bundleT0 = new OptimizationBackup
            {
                ModuleId = "recommended_bundle",
                ModuleTitle = "Önerilenler Paketi",
                CreatedAt = t0,
                RequiresAdmin = true,
                RegistryEntries = new List<RegistryBackupEntry>
                {
                    new()
                    {
                        Hive = "HKCU",
                        SubKey = @"System\GameConfigStore",
                        ValueName = "GameDVR_Enabled",
                        Existed = true,
                        Kind = "DWord",
                        DWordValue = 1,
                        SourceModuleId = OptimizationEngine.ModGameModeDvr
                    },
                    new()
                    {
                        Hive = "HKLM",
                        SubKey = @"SYSTEM\CurrentControlSet\Control\PriorityControl",
                        ValueName = "Win32PrioritySeparation",
                        Existed = true,
                        Kind = "DWord",
                        DWordValue = 2,
                        SourceModuleId = OptimizationEngine.ModWinGamePrioNet
                    }
                }
            };

            var singleT1 = new OptimizationBackup
            {
                ModuleId = OptimizationEngine.ModGameModeDvr,
                ModuleTitle = "Oyun Modu & DVR",
                CreatedAt = t1,
                RequiresAdmin = false,
                RegistryEntries = new List<RegistryBackupEntry>
                {
                    new()
                    {
                        Hive = "HKCU",
                        SubKey = @"System\GameConfigStore",
                        ValueName = "GameDVR_Enabled",
                        Existed = true,
                        Kind = "DWord",
                        DWordValue = 0,
                        SourceModuleId = OptimizationEngine.ModGameModeDvr
                    }
                }
            };

            bm.SaveBackup(bundleT0);
            bm.SaveBackup(singleT1);

            var consolidated = bm.BuildConsolidatedOldestBackup();
            Assert(consolidated is not null, "Birleştirilmiş yedek null dönmemeli.");
            Assert(consolidated!.RegistryEntries.Count == 2, $"2 benzersiz kayıt bekleniyordu; gerçek={consolidated.RegistryEntries.Count}");

            var gvr = consolidated.RegistryEntries.FirstOrDefault(r => r.ValueName == "GameDVR_Enabled");
            var prio = consolidated.RegistryEntries.FirstOrDefault(r => r.ValueName == "Win32PrioritySeparation");
            Assert(gvr is not null && gvr.DWordValue == 1, $"GameDVR_Enabled en eski değer (1) olmalı; gerçek={gvr?.DWordValue}");
            Assert(prio is not null && prio.DWordValue == 2, $"Win32PrioritySeparation en eski değer (2) olmalı; gerçek={prio?.DWordValue}");

            // Kısmi NVMe APST null güvenliği
            Assert(OptimizationEngine.IsNvmeApstOptimal(0, 0, null), "İki mevcut ayar 0 ve üçüncüsü null iken Optimal kabul edilmeli.");
            Assert(!OptimizationEngine.IsNvmeApstOptimal(0, 50, null), "Desteklenen ayarlardan biri 0 değilken Optimal olmamalı.");
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static HardwareSnapshot CreateMockHardware(bool isHetero, int efficiencyClassCount)
    {
        return new HardwareSnapshot(
            DeviceTypeLabel: "Masaüstü",
            IsLaptop: false,
            CpuName: "Mock Test CPU",
            TopologyLabel: isHetero ? "Hibrit" : "Standart",
            IsHetero: isHetero,
            PhysicalCores: 8,
            LogicalProcessors: 16,
            PerformanceLogicalCount: 8,
            EfficiencyLogicalCount: isHetero ? 8 : 0,
            PerformanceMaskHex: "0x00FF",
            EfficiencyMaskHex: isHetero ? "0xFF00" : "0x0000",
            Memory: new MemorySnapshot(31.0, 12.0, 39, 2, 2, 5600, 32),
            GpuDevices: new[] { new GpuDeviceInfo("NVIDIA GeForce RTX 4070", "32.0", "01.01.2026") },
            Gpus: new[] { "NVIDIA GeForce RTX 4070" },
            GpuTopologyBadge: "Tek GPU",
            IsHybridGpu: false,
            StorageC: new StorageSnapshot("C:", "Mock NVMe", "NVMe", 950, 500, 47),
            OsInfo: new OsUptimeSnapshot("Windows 11 Pro (Build 26300)", TimeSpan.FromHours(4), "4 sa 0 dk"),
            Network: new NetworkSnapshot(true, "Ethernet", "Mock NIC", "1 Gbps"),
            StartupAppCount: 4,
            Displays: new[] { new DisplayDiagnostic(@"\\.\DISPLAY1", "DISPLAY1 (MockMon)", 2560, 1440, 240, 240, true, false) },
            ActivePowerSchemeGuid: "381b4222-f694-41f0-9685-ff5bb260df2e",
            ActivePowerSchemeName: "Balanced",
            BitLockerStatus: "Kapalı",
            BitLockerActive: false,
            HvciStatus: "Açık",
            HvciEnabled: true,
            ScannedAt: DateTime.Now,
            ScanElapsedMs: 120,
            EfficiencyClassCount: efficiencyClassCount,
            DetectedOemSuites: Array.Empty<string>(),
            DetectedAudioSuites: Array.Empty<string>());
    }
}
