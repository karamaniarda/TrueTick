using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace TrueTick.Services;

public sealed record GpuDeviceInfo(
    string Name,
    string DriverVersion,
    string DriverDate
)
{
    public string Summary => string.IsNullOrWhiteSpace(DriverVersion)
        ? Name.Trim()
        : $"{Name.Trim()}  (v{DriverVersion.Trim()})";
}

public sealed record MemorySnapshot(
    double TotalGb,
    double UsedGb,
    int UsedPercent,
    int PopulatedSlots,
    int TotalSlots,
    int SpeedMTs,
    double InstalledGb = 0
)
{
    private static readonly System.Globalization.CultureInfo TrCulture =
        System.Globalization.CultureInfo.GetCultureInfo("tr-TR");

    public string CapacityDisplay
    {
        get
        {
            if (TotalGb <= 0) return "—";
            string usable = TotalGb.ToString("0.0", TrCulture);
            if (InstalledGb > 0 && InstalledGb >= TotalGb)
                return $"{InstalledGb.ToString("0.#", TrCulture)} GB ({usable} GB kullanılabilir)";
            return $"{usable} GB kullanılabilir";
        }
    }

    public string SpeedAndSlotSummary => SpeedMTs > 0
        ? (PopulatedSlots > 0 ? $"{SpeedMTs} MT/s • {PopulatedSlots} slot dolu" : $"{SpeedMTs} MT/s")
        : (PopulatedSlots > 0 ? $"{PopulatedSlots} slot dolu" : "Hız/slot bilgisi okunamadı");
}

public sealed record StorageSnapshot(
    string DriveLetter,
    string ModelName,
    string InterfaceType,
    double TotalGb,
    double FreeGb,
    int UsedPercent
);

public sealed record OsUptimeSnapshot(
    string WindowsVersionLabel,
    TimeSpan Uptime,
    string UptimeFormatted
);

public sealed record NetworkSnapshot(
    bool IsConnected,
    string ConnectionType,
    string AdapterName,
    string LinkSpeedLabel
);

public sealed record DisplayDiagnostic(
    string DeviceName,
    string FriendlyName,
    int Width,
    int Height,
    int CurrentHz,
    int MaxSupportedHz,
    bool IsPrimary,
    bool IsUnderclocked
)
{
    public string ModeSummary => $"{Width}x{Height} @ {CurrentHz} Hz";
    public string MaxNote => IsUnderclocked
        ? $"Maksimum {MaxSupportedHz} Hz destekliyor (şu an {CurrentHz} Hz)"
        : $"Tam yenileme hızında ({MaxSupportedHz} Hz)";
}

public sealed record HardwareSnapshot(
    string DeviceTypeLabel,
    bool IsLaptop,
    string CpuName,
    string TopologyLabel,
    bool IsHetero,
    int PhysicalCores,
    int LogicalProcessors,
    int PerformanceLogicalCount,
    int EfficiencyLogicalCount,
    string PerformanceMaskHex,
    string EfficiencyMaskHex,
    MemorySnapshot Memory,
    IReadOnlyList<GpuDeviceInfo> GpuDevices,
    IReadOnlyList<string> Gpus,
    string GpuTopologyBadge,
    bool IsHybridGpu,
    StorageSnapshot StorageC,
    OsUptimeSnapshot OsInfo,
    NetworkSnapshot Network,
    int StartupAppCount,
    IReadOnlyList<DisplayDiagnostic> Displays,
    string ActivePowerSchemeGuid,
    string ActivePowerSchemeName,
    string BitLockerStatus,
    bool BitLockerActive,
    string HvciStatus,
    bool HvciEnabled,
    DateTime ScannedAt,
    long ScanElapsedMs,
    int EfficiencyClassCount = 1,
    IReadOnlyList<string>? DetectedOemSuites = null,
    IReadOnlyList<string>? DetectedAudioSuites = null
)
{
    public IReadOnlyList<string> OemSuites => DetectedOemSuites ?? Array.Empty<string>();
    public IReadOnlyList<string> AudioSuites => DetectedAudioSuites ?? Array.Empty<string>();
}

public sealed record CpuRamStepResult(
    string DeviceTypeLabel,
    bool IsLaptop,
    string CpuName,
    string TopologyLabel,
    bool IsHetero,
    int PhysicalCores,
    int LogicalProcessors,
    int PerformanceLogicalCount,
    int EfficiencyLogicalCount,
    string PerformanceMaskHex,
    string EfficiencyMaskHex,
    MemorySnapshot Memory,
    int EfficiencyClassCount = 1
);

public sealed record GpuStepResult(
    IReadOnlyList<GpuDeviceInfo> GpuDevices,
    IReadOnlyList<string> Gpus,
    string GpuTopologyBadge,
    bool IsHybridGpu
);

public sealed record StorageStepResult(
    StorageSnapshot StorageC,
    string BitLockerStatus,
    bool BitLockerActive
);

public sealed record NetDisplayStartupStepResult(
    OsUptimeSnapshot OsInfo,
    NetworkSnapshot Network,
    int StartupAppCount,
    IReadOnlyList<DisplayDiagnostic> Displays,
    string ActivePowerSchemeGuid,
    string ActivePowerSchemeName,
    string HvciStatus,
    bool HvciEnabled,
    IReadOnlyList<string> DetectedOemSuites,
    IReadOnlyList<string> DetectedAudioSuites
);

public static class HardwareProbe
{
    private const int ENUM_CURRENT_SETTINGS = -1;
    private const uint DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x00000001;
    private const uint DISPLAY_DEVICE_PRIMARY_DEVICE = 0x00000004;
    private const uint FIRMWARE_TABLE_RSMB = 0x52534D42; // 'RSMB'
    private const uint QDC_ONLY_ACTIVE_PATHS = 0x00000002;
    private const uint DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME = 1;
    private const uint DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_RATIONAL
    {
        public uint Numerator;
        public uint Denominator;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_SOURCE_INFO
    {
        public LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_TARGET_INFO
    {
        public LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint outputTechnology;
        public uint rotation;
        public uint scaling;
        public DISPLAYCONFIG_RATIONAL refreshRate;
        public uint scanLineOrdering;
        public int targetAvailable;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_PATH_INFO
    {
        public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
        public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
        public uint flags;
    }

    [StructLayout(LayoutKind.Explicit, Size = 64)]
    private struct DISPLAYCONFIG_MODE_INFO
    {
        [FieldOffset(0)] public uint infoType;
        [FieldOffset(4)] public uint id;
        [FieldOffset(8)] public LUID adapterId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DISPLAYCONFIG_DEVICE_INFO_HEADER
    {
        public uint type;
        public uint size;
        public LUID adapterId;
        public uint id;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAYCONFIG_SOURCE_DEVICE_NAME
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string viewGdiDeviceName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAYCONFIG_TARGET_DEVICE_NAME
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        public uint flags;
        public uint outputTechnology;
        public ushort edidManufactureId;
        public ushort edidProductCodeId;
        public uint connectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string monitorFriendlyDeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string monitorDevicePath;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICEW
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;
        public uint StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODEW
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
        public int dmICMMethod;
        public int dmICMIntent;
        public int dmMediaType;
        public int dmDitherType;
        public int dmReserved1;
        public int dmReserved2;
        public int dmPanningWidth;
        public int dmPanningHeight;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetSystemFirmwareTable(
        uint firmwareTableProviderSignature,
        uint firmwareTableID,
        IntPtr pFirmwareTableBuffer,
        uint bufferSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemCpuSetInformation(
        IntPtr information,
        uint bufferLength,
        out uint returnedLength,
        IntPtr process,
        uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevicesW(string? lpDevice, uint iDevNum, ref DISPLAY_DEVICEW lpDisplayDevice, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettingsW(string lpszDeviceName, int iModeNum, ref DEVMODEW lpDevMode);

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(
        uint flags,
        out uint numPathArrayElements,
        out uint numModeInfoArrayElements);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(
        uint flags,
        ref uint numPathArrayElements,
        [Out] DISPLAYCONFIG_PATH_INFO[] pathArray,
        ref uint numModeInfoArrayElements,
        [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
        IntPtr currentTopologyId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_SOURCE_DEVICE_NAME requestPacket);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_TARGET_DEVICE_NAME requestPacket);

    public static HardwareSnapshot Probe()
    {
        var sw = Stopwatch.StartNew();
        var s1 = ProbeStep1CpuRam();
        var s2 = ProbeStep2Gpu();
        var s3 = ProbeStep3Storage();
        var s4 = ProbeStep4NetDisplayStartup();
        sw.Stop();
        return Combine(s1, s2, s3, s4, sw.ElapsedMilliseconds);
    }

    public static CpuRamStepResult ProbeStep1CpuRam()
    {
        var (deviceLabel, isLaptop) = DetectDeviceType();
        string cpuName = ReadCpuName();
        var topo = DetectCpuTopology();
        var mem = ReadMemory();

        return new CpuRamStepResult(
            DeviceTypeLabel: deviceLabel,
            IsLaptop: isLaptop,
            CpuName: cpuName,
            TopologyLabel: topo.EfficiencyClassCount >= 3
                ? $"Hibrit ({topo.EfficiencyClassCount} Katmanlı)"
                : (topo.IsHetero ? "Hibrit (P-Core / E-Core)" : "Standart (Homojen)"),
            IsHetero: topo.IsHetero,
            PhysicalCores: topo.PhysicalCores,
            LogicalProcessors: topo.LogicalProcessors,
            PerformanceLogicalCount: topo.PerfCount,
            EfficiencyLogicalCount: topo.EffCount,
            PerformanceMaskHex: $"0x{topo.PerfMask:X4}",
            EfficiencyMaskHex: $"0x{topo.EffMask:X4}",
            Memory: mem,
            EfficiencyClassCount: topo.EfficiencyClassCount);
    }

    public static GpuStepResult ProbeStep2Gpu()
    {
        return ClassifyGpus(ReadGpuDevices());
    }

    private static readonly string[] VirtualGpuKeywords =
    {
        "Microsoft Basic Display",
        "Parsec",
        "spacedesk",
        "Virtual Display",
        "Indirect Display",
        "IddSampleDriver",
        "OBS",
        "Citrix",
        "VMware",
        "VBox",
        "Mirage",
        "LuminonCore",
        "Meta",
        "Oculus",
        "Amyuni"
    };

    internal static bool IsVirtualDisplayAdapter(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return true;
        foreach (string kw in VirtualGpuKeywords)
        {
            if (name.Contains(kw, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    internal static bool IsDiscreteGpuName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || IsVirtualDisplayAdapter(name)) return false;

        if (name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)
            || name.Contains("GeForce", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Quadro", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Tesla", StringComparison.OrdinalIgnoreCase))
            return true;

        if (name.Contains("Intel", StringComparison.OrdinalIgnoreCase)
            && Regex.IsMatch(name, @"\bArc(?:\(TM\))?\s+(?:[AB]\d{3}|Pro)\b", RegexOptions.IgnoreCase))
            return true;

        if ((name.Contains("AMD", StringComparison.OrdinalIgnoreCase) || name.Contains("Radeon", StringComparison.OrdinalIgnoreCase))
            && !IsIntegratedGpuName(name))
            return true;

        return false;
    }

    internal static bool IsIntegratedGpuName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || IsVirtualDisplayAdapter(name)) return false;

        if (name.Contains("Intel", StringComparison.OrdinalIgnoreCase))
        {
            bool discreteArc = Regex.IsMatch(name, @"\bArc(?:\(TM\))?\s+(?:[AB]\d{3}|Pro)\b", RegexOptions.IgnoreCase);
            return !discreteArc;
        }

        if (name.Contains("AMD", StringComparison.OrdinalIgnoreCase) || name.Contains("Radeon", StringComparison.OrdinalIgnoreCase))
        {
            if (Regex.IsMatch(name, @"\bRadeon(?:\(TM\))?\s+(?:RX|PRO|R9|R7|R5|VII)\b", RegexOptions.IgnoreCase)
                || name.Contains("FirePro", StringComparison.OrdinalIgnoreCase))
                return false;

            if (Regex.IsMatch(name, @"\bRadeon(?:\(TM\))?\s+(?:\d{3}M|Graphics|Vega)\b", RegexOptions.IgnoreCase)
                || name.Contains("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        if (name.Contains("Qualcomm", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Adreno", StringComparison.OrdinalIgnoreCase))
            return true;

        return false;
    }

    internal static GpuStepResult ClassifyGpus(IReadOnlyList<GpuDeviceInfo> rawGpus)
    {
        var realGpus = rawGpus
            .Where(g => !IsVirtualDisplayAdapter(g.Name))
            .GroupBy(g => g.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(grp => grp.First())
            .ToList();

        var names = realGpus.Select(g => g.Name).ToList();
        bool hasIntegrated = realGpus.Any(g => IsIntegratedGpuName(g.Name));
        bool hasDiscrete = realGpus.Any(g => IsDiscreteGpuName(g.Name));
        bool isHybrid = realGpus.Count >= 2 && hasIntegrated && hasDiscrete;

        string badge = realGpus.Count switch
        {
            0 => "GPU Tespit Edilemedi",
            1 => "Tek GPU",
            _ => isHybrid ? "Çift GPU (Hibrit)" : "Çoklu GPU"
        };
        return new GpuStepResult(realGpus, names, badge, isHybrid);
    }

    public static StorageStepResult ProbeStep3Storage()
    {
        var storage = ReadStorageC();
        var (blLabel, blActive) = ReadBitLockerStatus();
        return new StorageStepResult(storage, blLabel, blActive);
    }

    public static NetDisplayStartupStepResult ProbeStep4NetDisplayStartup()
    {
        var os = ReadOsAndUptime();
        var net = ReadActiveNetwork();
        int startupCount = ReadStartupAppCount();
        var displays = ReadDisplays();
        var (schemeGuid, schemeName) = ReadActivePowerScheme();
        var (hvciLabel, hvciEnabled) = ReadHvciStatus();
        var (oemSuites, audioSuites) = DetectInstalledSuites();
        return new NetDisplayStartupStepResult(os, net, startupCount, displays, schemeGuid, schemeName, hvciLabel, hvciEnabled, oemSuites, audioSuites);
    }

    public static HardwareSnapshot Combine(
        CpuRamStepResult s1,
        GpuStepResult s2,
        StorageStepResult s3,
        NetDisplayStartupStepResult s4,
        long elapsedMs)
    {
        return new HardwareSnapshot(
            DeviceTypeLabel: s1.DeviceTypeLabel,
            IsLaptop: s1.IsLaptop,
            CpuName: s1.CpuName,
            TopologyLabel: s1.TopologyLabel,
            IsHetero: s1.IsHetero,
            PhysicalCores: s1.PhysicalCores,
            LogicalProcessors: s1.LogicalProcessors,
            PerformanceLogicalCount: s1.PerformanceLogicalCount,
            EfficiencyLogicalCount: s1.EfficiencyLogicalCount,
            PerformanceMaskHex: s1.PerformanceMaskHex,
            EfficiencyMaskHex: s1.EfficiencyMaskHex,
            Memory: s1.Memory,
            GpuDevices: s2.GpuDevices,
            Gpus: s2.Gpus,
            GpuTopologyBadge: s2.GpuTopologyBadge,
            IsHybridGpu: s2.IsHybridGpu,
            StorageC: s3.StorageC,
            OsInfo: s4.OsInfo,
            Network: s4.Network,
            StartupAppCount: s4.StartupAppCount,
            Displays: s4.Displays,
            ActivePowerSchemeGuid: s4.ActivePowerSchemeGuid,
            ActivePowerSchemeName: s4.ActivePowerSchemeName,
            BitLockerStatus: s3.BitLockerStatus,
            BitLockerActive: s3.BitLockerActive,
            HvciStatus: s4.HvciStatus,
            HvciEnabled: s4.HvciEnabled,
            ScannedAt: DateTime.Now,
            ScanElapsedMs: elapsedMs,
            EfficiencyClassCount: s1.EfficiencyClassCount,
            DetectedOemSuites: s4.DetectedOemSuites,
            DetectedAudioSuites: s4.DetectedAudioSuites);
    }

    private static (string Label, bool IsLaptop) DetectDeviceType()
    {
        try
        {
            if (GetSystemPowerStatus(out var sps))
            {
                if (sps.BatteryFlag == 255) return ("Masaüstü", false);
                bool noBattery = (sps.BatteryFlag & 128) != 0;
                return noBattery ? ("Masaüstü", false) : ("Laptop (Bataryalı)", true);
            }
        }
        catch { }
        return ("Masaüstü", false);
    }

    private static string ReadCpuName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            var raw = key?.GetValue("ProcessorNameString")?.ToString();
            if (!string.IsNullOrWhiteSpace(raw)) return raw.Trim();
        }
        catch { }
        return "Bilinmeyen İşlemci";
    }

    private static MemorySnapshot ReadMemory()
    {
        double totalGb = 0;
        double usedGb = 0;
        int pct = 0;

        try
        {
            var ms = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (GlobalMemoryStatusEx(ref ms))
            {
                totalGb = Math.Round(ms.ullTotalPhys / (1024.0 * 1024.0 * 1024.0), 1);
                double availGb = ms.ullAvailPhys / (1024.0 * 1024.0 * 1024.0);
                usedGb = Math.Round(Math.Max(0, totalGb - availGb), 1);
                pct = (int)ms.dwMemoryLoad;
            }
        }
        catch { }

        var (populated, totalSlots, speed, installedGb) = ReadSmbiosType17();
        return new MemorySnapshot(totalGb, usedGb, pct, populated, totalSlots, speed, installedGb);
    }

    private static (int PopulatedSlots, int TotalSlots, int SpeedMTs, double InstalledGb) ReadSmbiosType17()
    {
        try
        {
            uint size = GetSystemFirmwareTable(FIRMWARE_TABLE_RSMB, 0, IntPtr.Zero, 0);
            if (size < 16 || size > 4 * 1024 * 1024) return (0, 0, 0, 0);

            IntPtr ptr = Marshal.AllocHGlobal((int)size);
            try
            {
                uint read = GetSystemFirmwareTable(FIRMWARE_TABLE_RSMB, 0, ptr, size);
                if (read < 16 || read > size) return (0, 0, 0, 0);

                byte[] buf = new byte[read];
                Marshal.Copy(ptr, buf, 0, (int)read);

                int populated = 0;
                int totalSlots = 0;
                int maxSpeed = 0;
                double installedMb = 0;

                int ofs = 8; // RawSMBIOSData header = 8 bytes
                while (ofs + 4 < buf.Length)
                {
                    byte type = buf[ofs];
                    byte len = buf[ofs + 1];
                    if (len < 4 || ofs + len > buf.Length) break;

                    if (type == 17) // Memory Device
                    {
                        totalSlots++;
                        if (len >= 0x0E)
                        {
                            ushort szField = BitConverter.ToUInt16(buf, ofs + 0x0C);
                            double moduleMb = 0;
                            if (szField == 0x7FFF && len >= 0x20 && ofs + 0x20 <= buf.Length)
                            {
                                uint extMb = BitConverter.ToUInt32(buf, ofs + 0x1C);
                                if (extMb > 0 && extMb < 1024u * 1024u * 16u)
                                    moduleMb = extMb;
                            }
                            else if (szField > 0 && szField != 0xFFFF)
                            {
                                bool isKb = (szField & 0x8000) != 0;
                                int mag = szField & 0x7FFF;
                                moduleMb = isKb ? mag / 1024.0 : mag;
                            }

                            if (moduleMb > 0)
                            {
                                populated++;
                                installedMb += moduleMb;

                                int nominal = (len >= 0x17 && ofs + 0x17 <= buf.Length)
                                    ? BitConverter.ToUInt16(buf, ofs + 0x15)
                                    : 0;
                                int configured = (len >= 0x22 && ofs + 0x22 <= buf.Length)
                                    ? BitConverter.ToUInt16(buf, ofs + 0x20)
                                    : 0;

                                if (nominal == 0xFFFF && len >= 0x58 && ofs + 0x58 <= buf.Length)
                                    nominal = (int)BitConverter.ToUInt32(buf, ofs + 0x54);
                                if (configured == 0xFFFF && len >= 0x5C && ofs + 0x5C <= buf.Length)
                                    configured = (int)BitConverter.ToUInt32(buf, ofs + 0x58);

                                int spd = (configured > 200 && configured < 30000)
                                    ? configured
                                    : (nominal > 200 && nominal < 30000 ? nominal : 0);

                                if (spd > maxSpeed) maxSpeed = spd;
                            }
                        }
                    }

                    // Advance past formatted struct + double-null-terminated string table
                    ofs += len;
                    while (ofs + 1 < buf.Length && !(buf[ofs] == 0 && buf[ofs + 1] == 0))
                        ofs++;
                    ofs += 2;
                }

                double installedGb = installedMb > 0 ? Math.Round(installedMb / 1024.0, 1) : 0;
                return (populated, totalSlots, maxSpeed, installedGb);
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }
        catch
        {
            return (0, 0, 0, 0);
        }
    }

    internal sealed record CpuTopology(
        bool IsHetero,
        int PhysicalCores,
        int LogicalProcessors,
        int PerfCount,
        int EffCount,
        ulong PerfMask,
        ulong EffMask,
        int EfficiencyClassCount = 1);

    internal static CpuTopology AnalyzeCpuSetEntries(
        IReadOnlyList<(short Group, byte Lp, byte Core, byte Eff)> entries,
        int fallbackLogical)
    {
        if (entries.Count == 0)
            return new CpuTopology(false, fallbackLogical, fallbackLogical, fallbackLogical, 0, 0, 0, 1);

        var distinctEff = entries.Select(e => e.Eff).Distinct().OrderBy(x => x).ToList();
        int effClassCount = distinctEff.Count;
        byte maxEff = distinctEff[^1];
        bool isHetero = effClassCount >= 2;

        var distinctCores = new HashSet<(short, byte)>();
        ulong effMask = 0;
        ulong perfMask = 0;
        int effCount = 0;
        int perfCount = 0;

        foreach (var e in entries)
        {
            distinctCores.Add((e.Group, e.Core));
            if (isHetero)
            {
                if (e.Eff == maxEff)
                {
                    perfCount++;
                    if (e.Group == 0 && e.Lp < 64) perfMask |= (1UL << e.Lp);
                }
                else
                {
                    // 2 katmanlı (E) ve 3+ katmanlı (E + LP-E) tüm verimlilik sınıflarını koru
                    effCount++;
                    if (e.Group == 0 && e.Lp < 64) effMask |= (1UL << e.Lp);
                }
            }
            else
            {
                perfCount++;
                if (e.Group == 0 && e.Lp < 64) perfMask |= (1UL << e.Lp);
            }
        }

        return new CpuTopology(
            IsHetero: isHetero && effCount > 0 && perfCount > 0,
            PhysicalCores: distinctCores.Count,
            LogicalProcessors: entries.Count,
            PerfCount: perfCount,
            EffCount: effCount,
            PerfMask: perfMask,
            EffMask: effMask,
            EfficiencyClassCount: effClassCount);
    }

    private static CpuTopology DetectCpuTopology()
    {
        int fallbackLogical = Environment.ProcessorCount;
        try
        {
            GetSystemCpuSetInformation(IntPtr.Zero, 0, out uint len, IntPtr.Zero, 0);
            if (len == 0 || len > 64 * 1024 * 1024)
                return new CpuTopology(false, fallbackLogical, fallbackLogical, fallbackLogical, 0, 0, 0, 1);

            IntPtr buf = Marshal.AllocHGlobal((int)len + 64);
            try
            {
                if (!GetSystemCpuSetInformation(buf, len, out len, IntPtr.Zero, 0))
                    return new CpuTopology(false, fallbackLogical, fallbackLogical, fallbackLogical, 0, 0, 0, 1);

                var entries = new List<(short Group, byte Lp, byte Core, byte Eff)>();
                int offset = 0;
                while (offset + 20 <= (int)len)
                {
                    int sz = Marshal.ReadInt32(buf, offset);
                    int typ = Marshal.ReadInt32(buf, offset + 4);
                    if (sz < 20 || offset + sz > (int)len) break;

                    if (typ == 0)
                    {
                        short grp = Marshal.ReadInt16(buf, offset + 12);
                        byte lp = Marshal.ReadByte(buf, offset + 14);
                        byte core = Marshal.ReadByte(buf, offset + 15);
                        byte eff = Marshal.ReadByte(buf, offset + 18);
                        entries.Add((grp, lp, core, eff));
                    }
                    offset += sz;
                }

                return AnalyzeCpuSetEntries(entries, fallbackLogical);
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
        catch
        {
            return new CpuTopology(false, fallbackLogical, fallbackLogical, fallbackLogical, 0, 0, 0, 1);
        }
    }

    private static HashSet<string> GetActivePciDisplayDriverSubKeys()
    {
        var active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        const string displayClassGuid = "{4d36e968-e325-11ce-bfc1-08002be10318}";

        try
        {
            using var pciKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\PCI", writable: false);
            if (pciKey is null) return active;

            foreach (string devId in pciKey.GetSubKeyNames())
            {
                try
                {
                    using var devKey = pciKey.OpenSubKey(devId, writable: false);
                    if (devKey is null) continue;

                    foreach (string instId in devKey.GetSubKeyNames())
                    {
                        try
                        {
                            using var instKey = devKey.OpenSubKey(instId, writable: false);
                            if (instKey is null) continue;

                            string? classGuid = instKey.GetValue("ClassGUID")?.ToString()?.Trim();
                            if (!string.Equals(classGuid, displayClassGuid, StringComparison.OrdinalIgnoreCase))
                                continue;

                            using var ctrlKey = instKey.OpenSubKey("Control", writable: false);
                            if (ctrlKey is null)
                                continue;

                            string? drv = instKey.GetValue("Driver")?.ToString()?.Trim();
                            if (string.IsNullOrWhiteSpace(drv)) continue;

                            int slash = drv.LastIndexOf('\\');
                            string sub = (slash >= 0 && slash + 1 < drv.Length) ? drv[(slash + 1)..] : drv;
                            if (sub.Length == 4 && sub.All(char.IsDigit))
                                active.Add(sub);
                        }
                        catch { }
                    }
                }
                catch { }
            }
        }
        catch { }

        return active;
    }

    private static IReadOnlyList<GpuDeviceInfo> ReadGpuDevices()
    {
        var list = new List<GpuDeviceInfo>();
        var activeSubKeys = GetActivePciDisplayDriverSubKeys();
        try
        {
            using var classKey = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (classKey is null) return list;

            foreach (var subName in classKey.GetSubKeyNames())
            {
                if (subName.Length != 4 || !subName.All(char.IsDigit)) continue;
                if (activeSubKeys.Count > 0 && !activeSubKeys.Contains(subName)) continue;

                try
                {
                    using var devKey = classKey.OpenSubKey(subName);
                    string? desc = devKey?.GetValue("DriverDesc")?.ToString()?.Trim().TrimEnd('\0').Trim();
                    if (string.IsNullOrWhiteSpace(desc)) continue;
                    if (list.Any(g => string.Equals(g.Name, desc, StringComparison.OrdinalIgnoreCase))) continue;

                    string ver = devKey?.GetValue("DriverVersion")?.ToString()?.Trim().TrimEnd('\0').Trim() ?? string.Empty;
                    string dateRaw = devKey?.GetValue("DriverDate")?.ToString()?.Trim().TrimEnd('\0').Trim() ?? string.Empty;
                    string dateFormatted = FormatDriverDate(dateRaw);

                    list.Add(new GpuDeviceInfo(desc, ver, dateFormatted));
                }
                catch { }
            }
        }
        catch { }

        return list;
    }

    internal static (IReadOnlyList<string> OemSuites, IReadOnlyList<string> AudioSuites) DetectInstalledSuites()
    {
        var services = new List<string>();
        var displayNames = new List<string>();

        try
        {
            using var svcRoot = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services", writable: false);
            if (svcRoot is not null)
                services.AddRange(svcRoot.GetSubKeyNames());
        }
        catch { }

        CollectUninstallDisplayNames(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", displayNames);
        CollectUninstallDisplayNames(RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", displayNames);
        CollectUninstallDisplayNames(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Uninstall", displayNames);

        return MatchSoftwareSuites(services, displayNames);
    }

    private static void CollectUninstallDisplayNames(RegistryHive hive, string subKey, List<string> target)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = root.OpenSubKey(subKey, writable: false);
            if (key is null) return;

            foreach (string appSub in key.GetSubKeyNames())
            {
                try
                {
                    using var item = key.OpenSubKey(appSub, writable: false);
                    string? dn = item?.GetValue("DisplayName")?.ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(dn))
                        target.Add(dn);
                }
                catch { }
            }
        }
        catch { }
    }

    internal static (IReadOnlyList<string> OemSuites, IReadOnlyList<string> AudioSuites) MatchSoftwareSuites(
        IEnumerable<string> serviceNames,
        IEnumerable<string> displayNames)
    {
        var svcList = serviceNames.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
        var appList = displayNames.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();

        bool HasAny(string[] svcPatterns, string[] appPatterns)
        {
            foreach (string p in svcPatterns)
                if (svcList.Any(s => s.Equals(p, StringComparison.OrdinalIgnoreCase) || s.Contains(p, StringComparison.OrdinalIgnoreCase)))
                    return true;
            foreach (string p in appPatterns)
                if (appList.Any(a => a.Contains(p, StringComparison.OrdinalIgnoreCase)))
                    return true;
            return false;
        }

        var oem = new List<string>();
        if (HasAny(new[] { "OmenCap", "OmenCommandCenter", "OmenInstallMonitor" }, new[] { "OMEN Gaming Hub", "OMEN Command Center" }))
            oem.Add("OMEN Gaming Hub");
        if (HasAny(new[] { "ArmouryCrate", "ASUSOptimization" }, new[] { "Armoury Crate" }))
            oem.Add("Armoury Crate");
        if (HasAny(new[] { "LenovoVantage", "ImControllerService" }, new[] { "Lenovo Vantage" }))
            oem.Add("Lenovo Vantage");
        if (HasAny(new[] { "MSI_Central_Service", "MSICenterService", "DragonCenterService" }, new[] { "MSI Center", "Dragon Center" }))
            oem.Add("MSI Center");

        var audio = new List<string>();
        if (HasAny(new[] { "LGHUBUpdaterService", "lghub_updater" }, new[] { "Logitech G HUB" }))
            audio.Add("Logitech G HUB");
        if (HasAny(new[] { "SteelSeriesUpdateService", "SSAudioSvc" }, new[] { "SteelSeries GG", "SteelSeries Sonar", "SteelSeries Engine" }))
            audio.Add("SteelSeries GG/Sonar");
        if (HasAny(new[] { "Razer Synapse", "RzActionSvc", "THXService" }, new[] { "Razer Synapse", "THX Spatial Audio" }))
            audio.Add("Razer Synapse");
        if (HasAny(new[] { "NahimicService", "NahimicBTLink" }, new[] { "Nahimic" }))
            audio.Add("Nahimic");
        if (HasAny(new[] { "DolbyDAXAPI", "DolbyAccess" }, new[] { "Dolby Access" }))
            audio.Add("Dolby Access");

        return (oem, audio);
    }

    private static string FormatDriverDate(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        if (DateTime.TryParseExact(raw, new[] { "M-d-yyyy", "MM-dd-yyyy", "yyyy-MM-dd" },
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var dt))
            return dt.ToString("dd.MM.yyyy");
        return raw;
    }

    private static StorageSnapshot ReadStorageC()
    {
        double totalGb = 0;
        double freeGb = 0;
        int usedPct = 0;

        try
        {
            var di = new DriveInfo("C");
            if (di.IsReady)
            {
                totalGb = Math.Round(di.TotalSize / (1024.0 * 1024.0 * 1024.0), 1);
                freeGb = Math.Round(di.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0), 1);
                usedPct = totalGb > 0 ? (int)Math.Round(((totalGb - freeGb) / totalGb) * 100.0) : 0;
            }
        }
        catch { }

        string model = "Sistem Diski (C:)";
        string iface = "SSD/Disk";

        try
        {
            using var enumKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\disk\Enum");
            string? disk0 = enumKey?.GetValue("0")?.ToString();
            if (!string.IsNullOrWhiteSpace(disk0))
            {
                using var devKey = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\{disk0}");
                string? friendly = devKey?.GetValue("FriendlyName")?.ToString()?.Trim();
                string? service = devKey?.GetValue("Service")?.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(friendly))
                    model = friendly;

                if (disk0.Contains("NVMe", StringComparison.OrdinalIgnoreCase)
                    || model.Contains("NVMe", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(service, "stornvme", StringComparison.OrdinalIgnoreCase))
                    iface = "NVMe";
                else if (disk0.Contains("SATA", StringComparison.OrdinalIgnoreCase)
                    || disk0.Contains("AHCI", StringComparison.OrdinalIgnoreCase)
                    || model.Contains("SATA", StringComparison.OrdinalIgnoreCase))
                    iface = "SATA";
                else if (disk0.StartsWith("SCSI\\", StringComparison.OrdinalIgnoreCase))
                    iface = "NVMe / SCSI";
            }
        }
        catch { }

        return new StorageSnapshot("C:", model, iface, totalGb, freeGb, usedPct);
    }

    private static OsUptimeSnapshot ReadOsAndUptime()
    {
        string osLabel = "Windows";
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            string product = key?.GetValue("ProductName")?.ToString()?.Trim() ?? "Windows";
            string displayVer = key?.GetValue("DisplayVersion")?.ToString()?.Trim() ?? string.Empty;
            string buildStr = key?.GetValue("CurrentBuildNumber")?.ToString()?.Trim() ?? string.Empty;

            if (int.TryParse(buildStr, out int buildNum) && buildNum >= 22000 && product.Contains("Windows 10"))
                product = product.Replace("Windows 10", "Windows 11");

            osLabel = string.IsNullOrWhiteSpace(displayVer)
                ? (string.IsNullOrWhiteSpace(buildStr) ? product : $"{product} (Build {buildStr})")
                : $"{product} {displayVer} (Build {buildStr})";
        }
        catch { }

        var uptime = TimeSpan.FromMilliseconds(Math.Max(0, Environment.TickCount64));
        string formatted = uptime.Days > 0
            ? $"{uptime.Days} gün {uptime.Hours} sa {uptime.Minutes} dk"
            : (uptime.Hours > 0 ? $"{uptime.Hours} sa {uptime.Minutes} dk" : $"{uptime.Minutes} dk");

        return new OsUptimeSnapshot(osLabel, uptime, formatted);
    }

    private static NetworkSnapshot ReadActiveNetwork()
    {
        try
        {
            var candidates = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                    && n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211
                    && !n.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase)
                    && !n.Description.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase)
                    && !n.Description.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase)
                    && !n.Name.Contains("WSL", StringComparison.OrdinalIgnoreCase)
                    && !n.Name.Contains("vEthernet", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(n => n.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
                .ThenByDescending(n => n.Speed)
                .ToList();

            var active = candidates.FirstOrDefault();
            if (active is not null)
            {
                string type = active.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? "Ethernet" : "Wi-Fi";
                string speed = active.Speed >= 1_000_000_000
                    ? $"{active.Speed / 1_000_000_000.0:0.#} Gbps"
                    : active.Speed >= 1_000_000
                        ? $"{active.Speed / 1_000_000.0:0.#} Mbps"
                        : "Aktif";
                return new NetworkSnapshot(true, type, active.Description, speed);
            }
        }
        catch { }
        return new NetworkSnapshot(false, "Bağlı değil", "Aktif ağ yok", "—");
    }

    private static int ReadStartupAppCount()
    {
        int count = 0;

        // HKCU Run + StartupApproved filtreleme
        count += CountEnabledRunEntries(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run",
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run");

        // HKLM Run (64-bit ve 32-bit)
        count += CountEnabledRunEntries(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run");
        count += CountEnabledRunEntries(RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run",
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32");

        // Kullanıcı & Ortak Startup klasörleri
        count += CountStartupFolderFiles(Environment.GetFolderPath(Environment.SpecialFolder.Startup));
        count += CountStartupFolderFiles(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup));

        return count;
    }

    private static int CountEnabledRunEntries(RegistryHive hive, string runSubKey, string approvedSubKey)
    {
        int enabled = 0;
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var runKey = root.OpenSubKey(runSubKey, writable: false);
            if (runKey is null) return 0;

            using var appKey = root.OpenSubKey(approvedSubKey, writable: false);
            foreach (string name in runKey.GetValueNames())
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                bool isDisabled = false;
                if (appKey?.GetValue(name) is byte[] bytes && bytes.Length > 0)
                {
                    // Byte0 == 2 veya 6 => Etkin; 3 vb. => Devre dışı
                    isDisabled = bytes[0] != 2 && bytes[0] != 6;
                }
                if (!isDisabled) enabled++;
            }
        }
        catch { }
        return enabled;
    }

    private static int CountStartupFolderFiles(string folder)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return 0;
            return Directory.GetFiles(folder)
                .Count(f => !string.Equals(Path.GetFileName(f), "desktop.ini", StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            return 0;
        }
    }

    private static Dictionary<string, string> ReadDisplayConfigMonitorNames()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out uint pathCount, out uint modeCount) != 0
                || pathCount == 0 || pathCount > 64 || modeCount > 256)
                return map;

            var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
            if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
                return map;

            for (int i = 0; i < pathCount; i++)
            {
                var srcName = new DISPLAYCONFIG_SOURCE_DEVICE_NAME
                {
                    header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
                    {
                        type = DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME,
                        size = (uint)Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DEVICE_NAME>(),
                        adapterId = paths[i].sourceInfo.adapterId,
                        id = paths[i].sourceInfo.id
                    }
                };
                if (DisplayConfigGetDeviceInfo(ref srcName) != 0 || string.IsNullOrWhiteSpace(srcName.viewGdiDeviceName))
                    continue;

                var tgtName = new DISPLAYCONFIG_TARGET_DEVICE_NAME
                {
                    header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
                    {
                        type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME,
                        size = (uint)Marshal.SizeOf<DISPLAYCONFIG_TARGET_DEVICE_NAME>(),
                        adapterId = paths[i].targetInfo.adapterId,
                        id = paths[i].targetInfo.id
                    }
                };
                if (DisplayConfigGetDeviceInfo(ref tgtName) != 0)
                    continue;

                string friendly = tgtName.monitorFriendlyDeviceName?.Trim().TrimEnd('\0').Trim() ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(friendly))
                {
                    string gdiDev = srcName.viewGdiDeviceName.Trim().TrimEnd('\0').Trim();
                    map[gdiDev] = friendly;
                }
            }
        }
        catch
        {
        }
        return map;
    }

    private static IReadOnlyList<DisplayDiagnostic> ReadDisplays()
    {
        var list = new List<DisplayDiagnostic>();
        var realNames = ReadDisplayConfigMonitorNames();
        try
        {
            uint devIndex = 0;
            while (devIndex < 16)
            {
                var dd = new DISPLAY_DEVICEW { cb = Marshal.SizeOf<DISPLAY_DEVICEW>() };
                if (!EnumDisplayDevicesW(null, devIndex, ref dd, 0)) break;
                devIndex++;

                if ((dd.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) == 0) continue;

                var cur = new DEVMODEW { dmSize = (short)Marshal.SizeOf<DEVMODEW>() };
                if (!EnumDisplaySettingsW(dd.DeviceName, ENUM_CURRENT_SETTINGS, ref cur)) continue;

                int maxHz = cur.dmDisplayFrequency;
                int modeNum = 0;
                while (modeNum < 1024)
                {
                    var mode = new DEVMODEW { dmSize = (short)Marshal.SizeOf<DEVMODEW>() };
                    if (!EnumDisplaySettingsW(dd.DeviceName, modeNum, ref mode)) break;
                    modeNum++;

                    if (mode.dmPelsWidth == cur.dmPelsWidth
                        && mode.dmPelsHeight == cur.dmPelsHeight
                        && mode.dmDisplayFrequency > maxHz
                        && mode.dmDisplayFrequency <= 600)
                    {
                        maxHz = mode.dmDisplayFrequency;
                    }
                }

                string shortDev = dd.DeviceName.Replace(@"\\.\", "");
                string monFriendly = shortDev;
                if (realNames.TryGetValue(dd.DeviceName, out string? edidName) && !string.IsNullOrWhiteSpace(edidName))
                {
                    monFriendly = $"{shortDev} ({edidName})";
                }
                else
                {
                    var mon = new DISPLAY_DEVICEW { cb = Marshal.SizeOf<DISPLAY_DEVICEW>() };
                    if (EnumDisplayDevicesW(dd.DeviceName, 0, ref mon, 0) && !string.IsNullOrWhiteSpace(mon.DeviceString))
                        monFriendly = $"{shortDev} ({mon.DeviceString.Trim()})";
                }

                bool isPrimary = (dd.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0;
                bool isUnderclocked = maxHz > cur.dmDisplayFrequency + 5;

                list.Add(new DisplayDiagnostic(
                    dd.DeviceName, monFriendly, cur.dmPelsWidth, cur.dmPelsHeight,
                    cur.dmDisplayFrequency, maxHz, isPrimary, isUnderclocked));
            }
        }
        catch { }
        return list;
    }

    private static (string Guid, string Name) ReadActivePowerScheme()
    {
        try
        {
            var (rc, output) = BackupManager.RunPowerCfg("/getactivescheme");
            if (rc == 0 && !string.IsNullOrWhiteSpace(output))
            {
                var gm = Regex.Match(output, @"[0-9a-fA-F]{8}-([0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}");
                string afterGuid = gm.Success ? output[(gm.Index + gm.Length)..] : output;
                var nm = Regex.Match(afterGuid, @"\(([^)]+)\)");
                return (gm.Success ? gm.Value : string.Empty, nm.Success ? nm.Groups[1].Value.Trim() : "Bilinmiyor");
            }
        }
        catch { }
        return (string.Empty, "Okunamadı");
    }

    private static (string Label, bool Active) ReadBitLockerStatus()
    {
        object? shellObj = null;
        object? nsObj = null;
        try
        {
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType is not null)
            {
                shellObj = Activator.CreateInstance(shellType);
                if (shellObj is not null)
                {
                    dynamic shell = shellObj;
                    nsObj = shell.NameSpace("C:");
                    if (nsObj is not null)
                    {
                        dynamic ns = nsObj;
                        object? prop = ns.Self?.ExtendedProperty("System.Volume.BitLockerProtection");
                        if (prop is not null)
                        {
                            int status = Convert.ToInt32(prop);
                            return status switch
                            {
                                0 => ("Kapalı (Şifresiz)", false),
                                1 => ("Aktif (Şifreli)", true),
                                2 => ("Askıda", false),
                                3 => ("Şifreleniyor", true),
                                4 => ("Şifre Çözülüyor", true),
                                _ => ($"Durum: {status}", false)
                            };
                        }
                    }
                }
            }
        }
        catch { }
        finally
        {
            if (nsObj is not null && Marshal.IsComObject(nsObj))
            {
                try { Marshal.FinalReleaseComObject(nsObj); } catch { }
            }
            if (shellObj is not null && Marshal.IsComObject(shellObj))
            {
                try { Marshal.FinalReleaseComObject(shellObj); } catch { }
            }
        }
        return ("Okunamadı", false);
    }

    private static (string Label, bool Enabled) ReadHvciStatus()
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = root.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity",
                writable: false);
            object? val = key?.GetValue("Enabled");
            if (val is not null && Convert.ToInt32(val) == 1)
                return ("Açık (Korumalı)", true);
            return ("Kapalı", false);
        }
        catch
        {
            return ("Okunamadı", false);
        }
    }
}
