using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace TrueTick.Services;

public sealed record GpuDeviceInfo(
    string Name,
    string DriverVersion,
    string DriverDate,
    long VramBytes = 0,
    string ClassSubKey = "",
    string PciInstanceId = "",
    int PcieCurrentLinkWidth = 0,
    int PcieMaxLinkWidth = 0,
    long? MaxBarMemoryMb = null
)
{
    public double VramGb => VramBytes > 0 ? Math.Round(VramBytes / (1024.0 * 1024.0 * 1024.0), 1) : 0;

    public string Summary => string.IsNullOrWhiteSpace(DriverVersion)
        ? Name.Trim()
        : $"{Name.Trim()} (v{DriverVersion.Trim()})";
}

public sealed record MemorySnapshot(
    double TotalGb,
    double UsedGb,
    int UsedPercent,
    int PopulatedSlots,
    int TotalSlots,
    int SpeedMTs,
    double InstalledGb = 0,
    bool IsLpddrOrSoldered = false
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
    int UsedPercent,
    bool IsSsdConfirmed = false,
    bool IsNvmeConfirmed = false
);

public sealed record OsUptimeSnapshot(
    string WindowsVersionLabel,
    TimeSpan Uptime,
    string UptimeFormatted,
    int BuildNumber = 0
)
{
    public bool IsWindows11 => BuildNumber == 0 || BuildNumber >= 22000;
}

public sealed record NetworkSnapshot(
    bool IsConnected,
    string ConnectionType,
    string AdapterName,
    string LinkSpeedLabel,
    string AdapterId = "",
    string ClassSubKey = "",
    long LinkSpeedBps = 0,
    string DriverVersion = "",
    string DriverDate = ""
);

public sealed record BatteryHealthSnapshot(
    bool HasBattery,
    bool IsShortTermUps,
    int DesignedCapacityMwh,
    int FullChargedCapacityMwh,
    int CycleCount,
    double HealthPercent
)
{
    public bool HasCapacityData => DesignedCapacityMwh > 0 && FullChargedCapacityMwh > 0;
}

public sealed record ActiveDriverInfo(
    string Category,
    string DeviceName,
    string DriverVersion,
    string DriverDate
);

public sealed record HagsRuntimeStatus(
    bool Queried,
    bool HwSchSupported,
    bool HwSchEnabled,
    bool HwSchEnabledByDefault = false
);

public sealed record DisplayDiagnostic(
    string DeviceName,
    string FriendlyName,
    int Width,
    int Height,
    int CurrentHz,
    int MaxSupportedHz,
    bool IsPrimary,
    bool IsUnderclocked,
    bool IsInternal = false,
    string AdapterName = ""
)
{
    public bool IsOnDiscreteGpu =>
        HardwareProbe.IsDiscreteGpuName(AdapterName) && !HardwareProbe.IsIntegratedGpuName(AdapterName);

    public string ModeSummary => $"{Width}x{Height} @ {CurrentHz} Hz";
    public string MaxNote => LocalizationService.IsEnglish
        ? (IsUnderclocked
            ? $"Supports up to {MaxSupportedHz} Hz (currently {CurrentHz} Hz)"
            : $"Running at full refresh rate ({MaxSupportedHz} Hz)")
        : (IsUnderclocked
            ? $"Maksimum {MaxSupportedHz} Hz destekliyor (şu an {CurrentHz} Hz)"
            : $"Tam yenileme hızında ({MaxSupportedHz} Hz)");
}

public sealed record SmartFindingRecord(
    string Key,
    string Severity, // "Warn" | "Info"
    string Title,
    string Detail,
    string ActionLabel = "",
    string ActionKey = ""
);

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
    IReadOnlyList<string>? DetectedAudioSuites = null,
    bool IsOnBattery = false,
    bool IsEnergySaverOn = false,
    string ActiveOverlayAcPowerScheme = "",
    bool IsTrimEnabled = true,
    bool IsHpetForced = false,
    bool IsMpoDisabled = false,
    byte? SmbiosChassisType = null,
    HagsRuntimeStatus? HagsRuntime = null,
    BatteryHealthSnapshot? BatteryHealth = null,
    ActiveDriverInfo? AudioDriver = null
)
{
    public IReadOnlyList<string> OemSuites => DetectedOemSuites ?? Array.Empty<string>();
    public IReadOnlyList<string> AudioSuites => DetectedAudioSuites ?? Array.Empty<string>();
    public bool IsDualCcdX3D => HardwareProbe.IsDualCcdRyzenX3D(CpuName);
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
    int EfficiencyClassCount = 1,
    bool IsOnBattery = false,
    bool IsEnergySaverOn = false,
    byte? SmbiosChassisType = null,
    BatteryHealthSnapshot? BatteryHealth = null
);

public sealed record GpuStepResult(
    IReadOnlyList<GpuDeviceInfo> GpuDevices,
    IReadOnlyList<string> Gpus,
    string GpuTopologyBadge,
    bool IsHybridGpu,
    HagsRuntimeStatus? HagsRuntime = null
);

public sealed record StorageStepResult(
    StorageSnapshot StorageC,
    string BitLockerStatus,
    bool BitLockerActive,
    bool IsTrimEnabled = true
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
    IReadOnlyList<string> DetectedAudioSuites,
    string ActiveOverlayAcPowerScheme = "",
    bool IsHpetForced = false,
    bool IsMpoDisabled = false,
    ActiveDriverInfo? AudioDriver = null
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
    private const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_LVDS = 6;
    private const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EMBEDDED = 11;
    private const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL = 0x80000000;
    private const uint DIGCF_PRESENT = 0x00000002;
    private const uint DIGCF_DEVICEINTERFACE = 0x00000010;
    private const uint IOCTL_BATTERY_QUERY_TAG = 0x00294040;
    private const uint IOCTL_BATTERY_QUERY_INFORMATION = 0x00294044;
    private const uint BATTERY_IS_SHORT_TERM = 0x20000000;
    private const uint GENERIC_READ_WRITE = 0xC0000000;
    private const uint FILE_SHARE_READ_WRITE = 0x00000003;
    private const uint OPEN_EXISTING_DISPOSITION = 3;
    private static readonly Guid GuidDeviceBattery = new(0x72631e54, 0x78a4, 0x11d0, 0xbc, 0xf7, 0x00, 0xaa, 0x00, 0xb7, 0xb3, 0x2a);

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVICE_INTERFACE_DATA
    {
        public uint cbSize;
        public Guid InterfaceClassGuid;
        public uint Flags;
        public UIntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BATTERY_QUERY_INFORMATION
    {
        public uint BatteryTag;
        public int InformationLevel; // 0 = BatteryInformation
        public int AtRate;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BATTERY_INFORMATION
    {
        public uint Capabilities;
        public byte Technology;
        public byte Reserved0;
        public byte Reserved1;
        public byte Reserved2;
        public byte Chemistry0;
        public byte Chemistry1;
        public byte Chemistry2;
        public byte Chemistry3;
        public uint DesignedCapacity;
        public uint FullChargedCapacity;
        public uint DefaultAlert1;
        public uint DefaultAlert2;
        public uint CriticalBias;
        public uint CycleCount;
    }

    private const uint FILE_SHARE_READ = 0x00000001;
    private const uint FILE_SHARE_WRITE = 0x00000002;
    private const uint OPEN_EXISTING = 3;
    private const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400;
    private const uint CM_LOCATE_DEVNODE_NORMAL = 0x00000000;
    private const uint AllocLogConf = 0x00000002;
    private const uint ResTypeMem = 0x00000001;
    private const uint ResTypeMemLarge = 0x00000007;
    private const uint KMTQAITYPE_WDDM_2_7_CAPS = 70;
    private const uint MaxD3dKmtQueryAdapters = 32;
    private const uint MaxD3dKmtEnumBufferAdapters = 256;

    internal enum ChassisCategory
    {
        Unknown,
        Desktop,
        Portable
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct D3DKMT_ADAPTERINFO
    {
        public uint hAdapter;
        public LUID AdapterLuid;
        public uint NumOfSources;
        public int bPresentMoveRegionsPreferred;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct D3DKMT_ENUMADAPTERS2
    {
        public uint NumAdapters;
        public IntPtr pAdapters;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct D3DKMT_QUERYADAPTERINFO
    {
        public uint hAdapter;
        public uint Type;
        public IntPtr pPrivateDriverData;
        public uint PrivateDriverDataSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct D3DKMT_CLOSEADAPTER
    {
        public uint hAdapter;
    }

    private static readonly Regex DualCcdX3DRegex = new(
        @"\b(?:7900|7950|9900|9950)\s*X3D\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static bool IsDualCcdRyzenX3D(string? cpuName)
        => !string.IsNullOrWhiteSpace(cpuName) && DualCcdX3DRegex.IsMatch(cpuName);

    internal static bool IsReBarEligibleDiscreteGpu(GpuDeviceInfo gpu)
        => IsDiscreteGpuName(gpu.Name) && !IsIntegratedGpuName(gpu.Name) && gpu.VramGb >= 5.5;

    [StructLayout(LayoutKind.Sequential)]
    private struct STORAGE_PROPERTY_QUERY
    {
        public uint PropertyId;
        public uint QueryType;
        public byte AdditionalParameters;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DEVPROPKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    private static readonly Guid PciDevicePropFmtId = new("3ab22e31-8264-4b4e-9af5-a8d2d8e33e62");
    private const uint PidPciCurrentLinkWidth = 10;
    private const uint PidPciMaxLinkWidth = 12;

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

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateFileW(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(
        IntPtr hDevice,
        uint dwIoControlCode,
        ref STORAGE_PROPERTY_QUERY lpInBuffer,
        uint nInBufferSize,
        byte[] lpOutBuffer,
        uint nOutBufferSize,
        out uint lpBytesReturned,
        IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(
        IntPtr hDevice,
        uint dwIoControlCode,
        ref uint lpInBuffer,
        uint nInBufferSize,
        out uint lpOutBuffer,
        uint nOutBufferSize,
        out uint lpBytesReturned,
        IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(
        IntPtr hDevice,
        uint dwIoControlCode,
        ref BATTERY_QUERY_INFORMATION lpInBuffer,
        uint nInBufferSize,
        out BATTERY_INFORMATION lpOutBuffer,
        uint nOutBufferSize,
        out uint lpBytesReturned,
        IntPtr lpOverlapped);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevsW(
        ref Guid classGuid,
        IntPtr enumerator,
        IntPtr hwndParent,
        uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(
        IntPtr deviceInfoSet,
        IntPtr deviceInfoData,
        ref Guid interfaceClassGuid,
        uint memberIndex,
        ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInterfaceDetailW(
        IntPtr deviceInfoSet,
        ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData,
        IntPtr deviceInterfaceDetailData,
        uint deviceInterfaceDetailDataSize,
        out uint requiredSize,
        IntPtr deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern uint CM_Locate_DevNodeW(out uint pdnDevInst, string pDeviceID, uint ulFlags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern uint CM_Get_DevNode_PropertyW(
        uint dnDevInst,
        ref DEVPROPKEY propertyKey,
        out uint propertyType,
        byte[]? propertyBuffer,
        ref uint propertyBufferSize,
        uint ulFlags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_First_Log_Conf(out IntPtr plcLogConf, uint dnDevInst, uint ulFlags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_Next_Res_Des(out IntPtr prdResDes, IntPtr rdResDes, uint forResource, out uint pResourceId, uint ulFlags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_Res_Des_Data_Size(out uint pulSize, IntPtr rdResDes, uint ulFlags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_Res_Des_Data(IntPtr rdResDes, [Out] byte[] buffer, uint bufferLen, uint ulFlags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Free_Res_Des_Handle(IntPtr rdResDes);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Free_Log_Conf_Handle(IntPtr lcLogConf);

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTEnumAdapters2(ref D3DKMT_ENUMADAPTERS2 pData);

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTQueryAdapterInfo(ref D3DKMT_QUERYADAPTERINFO pData);

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTCloseAdapter(ref D3DKMT_CLOSEADAPTER pData);

    public static HagsRuntimeStatus QueryWddm27HagsStatus()
    {
        try
        {
            var enumInfo = new D3DKMT_ENUMADAPTERS2
            {
                NumAdapters = 0,
                pAdapters = IntPtr.Zero
            };

            int status = D3DKMTEnumAdapters2(ref enumInfo);
            if (status != 0 || enumInfo.NumAdapters == 0 || enumInfo.NumAdapters > MaxD3dKmtEnumBufferAdapters)
                return new HagsRuntimeStatus(false, false, false, false);

            uint count = enumInfo.NumAdapters;
            int itemSize = Marshal.SizeOf<D3DKMT_ADAPTERINFO>();
            IntPtr adaptersPtr = Marshal.AllocHGlobal(checked((int)count * itemSize));
            IntPtr capsPtr = Marshal.AllocHGlobal(sizeof(uint));
            uint openedCount = 0;

            try
            {
                enumInfo.NumAdapters = count;
                enumInfo.pAdapters = adaptersPtr;
                status = D3DKMTEnumAdapters2(ref enumInfo);
                if (status != 0 || enumInfo.NumAdapters == 0)
                    return new HagsRuntimeStatus(false, false, false, false);

                openedCount = Math.Min(enumInfo.NumAdapters, count);
                uint queryLimit = Math.Min(openedCount, MaxD3dKmtQueryAdapters);
                bool anyQueried = false;
                bool anySupported = false;
                bool anyEnabled = false;
                bool anyEnabledByDefault = false;

                for (int i = 0; i < queryLimit; i++)
                {
                    IntPtr elemPtr = IntPtr.Add(adaptersPtr, i * itemSize);
                    var adapter = Marshal.PtrToStructure<D3DKMT_ADAPTERINFO>(elemPtr);
                    if (adapter.hAdapter == 0) continue;

                    Marshal.WriteInt32(capsPtr, 0);
                    var query = new D3DKMT_QUERYADAPTERINFO
                    {
                        hAdapter = adapter.hAdapter,
                        Type = KMTQAITYPE_WDDM_2_7_CAPS,
                        pPrivateDriverData = capsPtr,
                        PrivateDriverDataSize = sizeof(uint)
                    };

                    if (D3DKMTQueryAdapterInfo(ref query) == 0)
                    {
                        anyQueried = true;
                        uint caps = unchecked((uint)Marshal.ReadInt32(capsPtr));
                        if ((caps & 0x01u) != 0) anySupported = true;
                        if ((caps & 0x02u) != 0) anyEnabled = true;
                        if ((caps & 0x04u) != 0) anyEnabledByDefault = true;
                    }
                }

                return new HagsRuntimeStatus(anyQueried, anySupported, anyEnabled, anyEnabledByDefault);
            }
            finally
            {
                for (int i = 0; i < openedCount; i++)
                {
                    try
                    {
                        IntPtr elemPtr = IntPtr.Add(adaptersPtr, i * itemSize);
                        uint hAdapter = unchecked((uint)Marshal.ReadInt32(elemPtr));
                        if (hAdapter != 0)
                        {
                            var close = new D3DKMT_CLOSEADAPTER { hAdapter = hAdapter };
                            _ = D3DKMTCloseAdapter(ref close);
                        }
                    }
                    catch { }
                }

                Marshal.FreeHGlobal(capsPtr);
                Marshal.FreeHGlobal(adaptersPtr);
            }
        }
        catch
        {
            return new HagsRuntimeStatus(false, false, false, false);
        }
    }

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
        byte[]? smbios = ReadRawSmbiosTable();
        byte? chassisType = ParseSmbiosType3ChassisType(smbios);
        var (deviceLabel, isLaptop, isOnBattery, isEnergySaverOn, batteryHealth) = DetectDevicePowerState(chassisType);
        string cpuName = ReadCpuName();
        var topo = DetectCpuTopology();
        var mem = ReadMemory(smbios);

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
            EfficiencyClassCount: topo.EfficiencyClassCount,
            IsOnBattery: isOnBattery,
            IsEnergySaverOn: isEnergySaverOn,
            SmbiosChassisType: chassisType,
            BatteryHealth: batteryHealth);
    }

    public static GpuStepResult ProbeStep2Gpu()
    {
        var classified = ClassifyGpus(ReadGpuDevices());
        var hagsRuntime = QueryWddm27HagsStatus();
        return classified with { HagsRuntime = hagsRuntime };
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
            // Strix Halo iGPUs (8050S / 8060S) and AMD R7 APU graphics
            if (Regex.IsMatch(name, @"\bRadeon(?:\(TM\))?\s+(?:8050S|8060S)\b", RegexOptions.IgnoreCase)
                || Regex.IsMatch(name, @"\bRadeon(?:\(TM\))?\s+R7\s+(?:Graphics|APU)\b", RegexOptions.IgnoreCase)
                || Regex.IsMatch(name, @"\bR7\s+Graphics\b", RegexOptions.IgnoreCase))
                return true;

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
        bool trimEnabled = ReadTrimEnabled();
        return new StorageStepResult(storage, blLabel, blActive, trimEnabled);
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
        string overlayAc = PowerNative.ReadActiveOverlayAcPowerScheme() ?? string.Empty;
        bool hpetForced = ReadHpetForced();
        bool mpoDisabled = ReadMpoDisabled();
        var audioDriver = ReadPrimaryAudioDriver();
        return new NetDisplayStartupStepResult(
            os, net, startupCount, displays, schemeGuid, schemeName,
            hvciLabel, hvciEnabled, oemSuites, audioSuites, overlayAc, hpetForced, mpoDisabled, audioDriver);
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
            DetectedAudioSuites: s4.DetectedAudioSuites,
            IsOnBattery: s1.IsOnBattery,
            IsEnergySaverOn: s1.IsEnergySaverOn,
            ActiveOverlayAcPowerScheme: s4.ActiveOverlayAcPowerScheme,
            IsTrimEnabled: s3.IsTrimEnabled,
            IsHpetForced: s4.IsHpetForced,
            IsMpoDisabled: s4.IsMpoDisabled,
            SmbiosChassisType: s1.SmbiosChassisType,
            HagsRuntime: s2.HagsRuntime,
            BatteryHealth: s1.BatteryHealth,
            AudioDriver: s4.AudioDriver);
    }

    internal static ChassisCategory ClassifyChassisType(byte? chassisType)
    {
        if (!chassisType.HasValue) return ChassisCategory.Unknown;
        return chassisType.Value switch
        {
            // Desktop / Workstation / All-in-One / Tower / Mini PC / Rack / Blade
            3 or 4 or 5 or 6 or 7 or 13 or 15 or 16 or 17 or 23 or 24 or 34 or 35 or 36 => ChassisCategory.Desktop,
            // Portable / Laptop / Notebook / Hand Held / Sub Notebook / Tablet / Convertible / Detachable
            8 or 9 or 10 or 11 or 14 or 30 or 31 or 32 => ChassisCategory.Portable,
            _ => ChassisCategory.Unknown
        };
    }

    internal static (string Label, bool IsLaptop, bool IsOnBattery, bool IsEnergySaverOn) EvaluateDevicePowerState(
        byte? chassisType,
        bool powerStatusOk,
        byte acLineStatus,
        byte batteryFlag,
        byte systemStatusFlag,
        bool isShortTermUps = false)
    {
        bool isOnBattery = powerStatusOk && acLineStatus == 0;
        bool isEnergySaver = powerStatusOk && (systemStatusFlag & 1) != 0;
        bool hasBattery = powerStatusOk && batteryFlag != 255 && (batteryFlag & 128) == 0;

        ChassisCategory chassis = ClassifyChassisType(chassisType);
        if (chassis == ChassisCategory.Desktop)
        {
            // Masaüstü şasi (SMBIOS Type 3) USB UPS pil bayrağını ezer
            return ("Masaüstü", false, false, isEnergySaver);
        }

        if (chassis == ChassisCategory.Portable)
        {
            if (!hasBattery)
                return ("Laptop (Prizde)", true, false, isEnergySaver);

            string portableTag = isOnBattery
                ? (isEnergySaver ? "Laptop (Pilde • Enerji Tasarrufu)" : "Laptop (Pilde)")
                : "Laptop (Prizde)";
            return (portableTag, true, isOnBattery, isEnergySaver);
        }

        // SMBIOS Type 3 belirsizse (01h Other / 02h Unknown) USB UPS (BATTERY_IS_SHORT_TERM) cihazını masaüstü ayır
        if (!hasBattery || isShortTermUps)
            return ("Masaüstü", false, false, isEnergySaver);

        string powerTag = isOnBattery
            ? (isEnergySaver ? "Laptop (Pilde • Enerji Tasarrufu)" : "Laptop (Pilde)")
            : "Laptop (Prizde)";
        return (powerTag, true, isOnBattery, isEnergySaver);
    }

    internal static BatteryHealthSnapshot EvaluateBatteryInfoSamples(
        IReadOnlyList<(uint Capabilities, uint DesignedCapacity, uint FullChargedCapacity, uint CycleCount)> samples)
    {
        if (samples is null || samples.Count == 0)
            return new BatteryHealthSnapshot(false, false, 0, 0, 0, 0);

        bool allShortTermUps = samples.All(s => (s.Capabilities & BATTERY_IS_SHORT_TERM) != 0);
        if (allShortTermUps)
            return new BatteryHealthSnapshot(true, IsShortTermUps: true, 0, 0, 0, 0);

        var primary = samples.FirstOrDefault(s => (s.Capabilities & BATTERY_IS_SHORT_TERM) == 0 && s.DesignedCapacity > 0);
        if (primary.DesignedCapacity == 0)
            primary = samples.First(s => (s.Capabilities & BATTERY_IS_SHORT_TERM) == 0);

        int designed = (int)Math.Min(primary.DesignedCapacity, int.MaxValue);
        int full = (int)Math.Min(primary.FullChargedCapacity, int.MaxValue);
        int cycles = (int)Math.Min(primary.CycleCount, int.MaxValue);
        double pct = designed > 0 && full > 0
            ? Math.Round(Math.Clamp(100.0 * full / designed, 0.0, 100.0), 1)
            : 0;
        return new BatteryHealthSnapshot(true, IsShortTermUps: false, designed, full, cycles, pct);
    }

    private static BatteryHealthSnapshot? TryQueryBatteryHealthIoctl()
    {
        IntPtr devInfo = IntPtr.Zero;
        try
        {
            Guid batteryGuid = GuidDeviceBattery;
            devInfo = SetupDiGetClassDevsW(ref batteryGuid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
            if (devInfo == IntPtr.Zero || devInfo == new IntPtr(-1))
                return null;

            var samples = new List<(uint Capabilities, uint DesignedCapacity, uint FullChargedCapacity, uint CycleCount)>();
            for (uint i = 0; i < 4; i++)
            {
                var ifaceData = new SP_DEVICE_INTERFACE_DATA { cbSize = (uint)Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>() };
                if (!SetupDiEnumDeviceInterfaces(devInfo, IntPtr.Zero, ref batteryGuid, i, ref ifaceData))
                    break;

                _ = SetupDiGetDeviceInterfaceDetailW(devInfo, ref ifaceData, IntPtr.Zero, 0, out uint reqSize, IntPtr.Zero);
                if (reqSize == 0 || reqSize > 4096)
                    continue;

                IntPtr detailBuf = Marshal.AllocHGlobal((int)reqSize);
                try
                {
                    Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetailW(devInfo, ref ifaceData, detailBuf, reqSize, out _, IntPtr.Zero))
                        continue;

                    string? devicePath = Marshal.PtrToStringUni(IntPtr.Add(detailBuf, 4));
                    if (string.IsNullOrWhiteSpace(devicePath))
                        continue;

                    IntPtr hBattery = CreateFileW(
                        devicePath,
                        GENERIC_READ_WRITE,
                        FILE_SHARE_READ_WRITE,
                        IntPtr.Zero,
                        OPEN_EXISTING_DISPOSITION,
                        0,
                        IntPtr.Zero);
                    if (hBattery == IntPtr.Zero || hBattery == new IntPtr(-1))
                        continue;

                    try
                    {
                        uint wait = 0;
                        if (!DeviceIoControl(hBattery, IOCTL_BATTERY_QUERY_TAG, ref wait, sizeof(uint), out uint tag, sizeof(uint), out _, IntPtr.Zero) || tag == 0)
                            continue;

                        var query = new BATTERY_QUERY_INFORMATION { BatteryTag = tag, InformationLevel = 0, AtRate = 0 };
                        if (DeviceIoControl(
                            hBattery,
                            IOCTL_BATTERY_QUERY_INFORMATION,
                            ref query,
                            (uint)Marshal.SizeOf<BATTERY_QUERY_INFORMATION>(),
                            out var info,
                            (uint)Marshal.SizeOf<BATTERY_INFORMATION>(),
                            out _,
                            IntPtr.Zero))
                        {
                            samples.Add((info.Capabilities, info.DesignedCapacity, info.FullChargedCapacity, info.CycleCount));
                        }
                    }
                    finally
                    {
                        CloseHandle(hBattery);
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(detailBuf);
                }
            }

            return samples.Count > 0 ? EvaluateBatteryInfoSamples(samples) : null;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (devInfo != IntPtr.Zero && devInfo != new IntPtr(-1))
                SetupDiDestroyDeviceInfoList(devInfo);
        }
    }

    private static (string Label, bool IsLaptop, bool IsOnBattery, bool IsEnergySaverOn, BatteryHealthSnapshot? BatteryHealth) DetectDevicePowerState(byte? chassisType = null)
    {
        try
        {
            bool ok = GetSystemPowerStatus(out var sps);
            bool hasBatteryFlag = ok && sps.BatteryFlag != 255 && (sps.BatteryFlag & 128) == 0;
            ChassisCategory chassis = ClassifyChassisType(chassisType);
            BatteryHealthSnapshot? batteryHealth = (hasBatteryFlag && chassis != ChassisCategory.Desktop)
                ? TryQueryBatteryHealthIoctl()
                : null;

            bool isShortTermUps = batteryHealth?.IsShortTermUps == true;
            var (label, isLaptop, isOnBattery, isEnergySaverOn) = EvaluateDevicePowerState(
                chassisType,
                ok,
                sps.ACLineStatus,
                sps.BatteryFlag,
                sps.SystemStatusFlag,
                isShortTermUps);

            return (label, isLaptop, isOnBattery, isEnergySaverOn, isLaptop ? batteryHealth : null);
        }
        catch
        {
            var (label, isLaptop, isOnBattery, isEnergySaverOn) = EvaluateDevicePowerState(chassisType, false, 1, 128, 0);
            return (label, isLaptop, isOnBattery, isEnergySaverOn, null);
        }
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
        return LocalizationService.IsEnglish ? "Unknown Processor" : "Bilinmeyen İşlemci";
    }

    private static MemorySnapshot ReadMemory(byte[]? smbiosBuf = null)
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

        byte[]? table = smbiosBuf ?? ReadRawSmbiosTable();
        var (populated, totalSlots, speed, installedGb, isLpddrOrSoldered) = table is not null
            ? ParseSmbiosType17Table(table)
            : (0, 0, 0, 0.0, false);
        return new MemorySnapshot(totalGb, usedGb, pct, populated, totalSlots, speed, installedGb, isLpddrOrSoldered);
    }

    private static byte[]? ReadRawSmbiosTable()
    {
        try
        {
            uint size = GetSystemFirmwareTable(FIRMWARE_TABLE_RSMB, 0, IntPtr.Zero, 0);
            if (size < 16 || size > 4 * 1024 * 1024) return null;

            IntPtr ptr = Marshal.AllocHGlobal((int)size);
            try
            {
                uint read = GetSystemFirmwareTable(FIRMWARE_TABLE_RSMB, 0, ptr, size);
                if (read < 16 || read > size) return null;

                byte[] buf = new byte[read];
                Marshal.Copy(ptr, buf, 0, (int)read);
                return buf;
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }
        catch
        {
            return null;
        }
    }

    internal static byte? ParseSmbiosType3ChassisType(byte[]? buf)
    {
        if (buf is null || buf.Length < 14)
            return null;

        int ofs = 8; // RawSMBIOSData header = 8 bytes
        while (ofs + 4 < buf.Length)
        {
            byte type = buf[ofs];
            byte len = buf[ofs + 1];
            if (len < 4 || ofs + len > buf.Length) break;

            if (type == 3 && len >= 6 && ofs + 5 < buf.Length)
                return (byte)(buf[ofs + 5] & 0x7F);

            ofs += len;
            while (ofs + 1 < buf.Length && !(buf[ofs] == 0 && buf[ofs + 1] == 0))
                ofs++;
            ofs += 2;
        }

        return null;
    }

    internal static (int PopulatedSlots, int TotalSlots, int SpeedMTs, double InstalledGb, bool IsLpddrOrSoldered) ParseSmbiosType17Table(byte[] buf)
    {
        if (buf is null || buf.Length < 12)
            return (0, 0, 0, 0, false);

        int populated = 0;
        int totalSlots = 0;
        int maxSpeed = 0;
        double installedMb = 0;
        bool isLpddrOrSoldered = false;

        int ofs = 8; // RawSMBIOSData header = 8 bytes
        while (ofs + 4 < buf.Length)
        {
            byte type = buf[ofs];
            byte len = buf[ofs + 1];
            if (len < 4 || ofs + len > buf.Length) break;

            if (type == 17) // Memory Device
            {
                byte formFactor = (len >= 0x0F && ofs + 0x0E < buf.Length) ? buf[ofs + 0x0E] : (byte)0;
                byte memoryType = (len >= 0x13 && ofs + 0x12 < buf.Length) ? buf[ofs + 0x12] : (byte)0;

                bool entrySolderedFormFactor = formFactor is 0x0B or 0x10; // Row of chips / Die
                bool entryLpddrType = memoryType is 0x1B or 0x1C or 0x1D or 0x1E or 0x23; // LPDDR1..5
                bool entryUpgradeableSlot = formFactor is 0x09 or 0x0D; // DIMM / SODIMM

                double moduleMb = 0;
                if (len >= 0x0E && ofs + 0x0E <= buf.Length)
                {
                    ushort szField = BitConverter.ToUInt16(buf, ofs + 0x0C);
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
                }

                if (moduleMb > 0)
                {
                    populated++;
                    totalSlots++;
                    installedMb += moduleMb;

                    if (entrySolderedFormFactor || entryLpddrType)
                        isLpddrOrSoldered = true;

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
                else if (entryUpgradeableSlot)
                {
                    // Yalnızca gerçek fiziksel DIMM/SODIMM boş yuvalarını say; Size=0 yer tutucularını hariç tut
                    totalSlots++;
                }
            }

            // Advance past formatted struct + double-null-terminated string table
            ofs += len;
            while (ofs + 1 < buf.Length && !(buf[ofs] == 0 && buf[ofs + 1] == 0))
                ofs++;
            ofs += 2;
        }

        double installedGb = installedMb > 0 ? Math.Round(installedMb / 1024.0, 1) : 0;
        return (populated, totalSlots, maxSpeed, installedGb, isLpddrOrSoldered);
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

    private static Dictionary<string, string> GetActivePciDisplayDriverSubKeys()
    {
        var active = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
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
                                active[sub] = $@"PCI\{devId}\{instId}";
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

    private static (int CurrentWidth, int MaxWidth) ReadPciLinkWidth(string pciInstanceId)
    {
        if (string.IsNullOrWhiteSpace(pciInstanceId)) return (0, 0);
        try
        {
            if (CM_Locate_DevNodeW(out uint devInst, pciInstanceId, CM_LOCATE_DEVNODE_NORMAL) != 0)
                return (0, 0);

            int current = ReadDevNodeUInt32Prop(devInst, PidPciCurrentLinkWidth);
            int max = ReadDevNodeUInt32Prop(devInst, PidPciMaxLinkWidth);
            return (current, max);
        }
        catch
        {
            return (0, 0);
        }
    }

    private static int ReadDevNodeUInt32Prop(uint devInst, uint pid)
    {
        try
        {
            var key = new DEVPROPKEY { fmtid = PciDevicePropFmtId, pid = pid };
            uint size = 4;
            var buf = new byte[4];
            uint rc = CM_Get_DevNode_PropertyW(devInst, ref key, out _, buf, ref size, 0);
            if (rc == 0 && size >= 4)
                return (int)BitConverter.ToUInt32(buf, 0);
        }
        catch { }
        return 0;
    }

    private static long ReadGpuVramBytes(RegistryKey? devKey)
    {
        if (devKey is null) return 0;
        try
        {
            object? qw = devKey.GetValue("HardwareInformation.qwMemorySize");
            if (qw is long l && l > 0) return l;
            if (qw is ulong ul && ul > 0 && ul <= long.MaxValue) return (long)ul;
            if (qw is byte[] qwb && qwb.Length >= 8)
            {
                long v = BitConverter.ToInt64(qwb, 0);
                if (v > 0) return v;
            }

            object? mem = devKey.GetValue("HardwareInformation.MemorySize");
            if (mem is int i && i > 0) return i;
            if (mem is uint ui && ui > 0) return ui;
            if (mem is byte[] mb && mb.Length >= 4)
            {
                uint v = BitConverter.ToUInt32(mb, 0);
                if (v > 0) return v;
            }
        }
        catch { }
        return 0;
    }

    internal static long? TryQueryMaxPciMemoryRangeMb(string pnpInstanceId)
    {
        if (string.IsNullOrWhiteSpace(pnpInstanceId)
            || !pnpInstanceId.StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase))
            return null;

        IntPtr logConf = IntPtr.Zero;
        IntPtr current = IntPtr.Zero;
        try
        {
            if (CM_Locate_DevNodeW(out uint devInst, pnpInstanceId, CM_LOCATE_DEVNODE_NORMAL) != 0)
                return null;

            if (CM_Get_First_Log_Conf(out logConf, devInst, AllocLogConf) != 0 || logConf == IntPtr.Zero)
                return null;

            current = logConf;
            long maxMb = 0;

            while (CM_Get_Next_Res_Des(out IntPtr next, current, 0, out uint resId, 0) == 0)
            {
                if (current != logConf)
                    CM_Free_Res_Des_Handle(current);
                current = next;

                uint resType = resId & 0x1Fu;
                if (resType != ResTypeMem && resType != ResTypeMemLarge)
                    continue;

                if (CM_Get_Res_Des_Data_Size(out uint size, current, 0) != 0 || size < 24)
                    continue;

                var buffer = new byte[size];
                if (CM_Get_Res_Des_Data(current, buffer, size, 0) != 0)
                    continue;

                // MEM_DES / MEM_LARGE_DES başlığında offset 8 = Alloc_Base (ulong), offset 16 = Alloc_End (ulong)
                ulong start = BitConverter.ToUInt64(buffer, 8);
                ulong end = BitConverter.ToUInt64(buffer, 16);
                if (end > start)
                {
                    ulong lengthBytes = (end - start) + 1;
                    long mb = (long)(lengthBytes / (1024UL * 1024UL));
                    if (mb > maxMb) maxMb = mb;
                }
            }

            return maxMb > 0 ? maxMb : null;
        }
        catch (Exception ex)
        {
            DiagnosticLog.Debug("HardwareProbe.QueryReBar", ex, pnpInstanceId);
            return null;
        }
        finally
        {
            if (current != IntPtr.Zero && current != logConf)
                try { CM_Free_Res_Des_Handle(current); } catch { }
            if (logConf != IntPtr.Zero)
                try { CM_Free_Log_Conf_Handle(logConf); } catch { }
        }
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
                if (activeSubKeys.Count > 0 && !activeSubKeys.ContainsKey(subName)) continue;

                try
                {
                    using var devKey = classKey.OpenSubKey(subName);
                    string? desc = devKey?.GetValue("DriverDesc")?.ToString()?.Trim().TrimEnd('\0').Trim();
                    if (string.IsNullOrWhiteSpace(desc)) continue;
                    if (list.Any(g => string.Equals(g.Name, desc, StringComparison.OrdinalIgnoreCase))) continue;

                    string ver = devKey?.GetValue("DriverVersion")?.ToString()?.Trim().TrimEnd('\0').Trim() ?? string.Empty;
                    string dateRaw = devKey?.GetValue("DriverDate")?.ToString()?.Trim().TrimEnd('\0').Trim() ?? string.Empty;
                    string dateFormatted = FormatDriverDate(dateRaw);
                    long vramBytes = ReadGpuVramBytes(devKey);
                    string pciId = activeSubKeys.TryGetValue(subName, out string? pid) ? pid : string.Empty;
                    bool isDiscrete = IsDiscreteGpuName(desc) && !IsIntegratedGpuName(desc);
                    var (curWidth, maxWidth) = isDiscrete ? ReadPciLinkWidth(pciId) : (0, 0);
                    long? maxBarMb = isDiscrete ? TryQueryMaxPciMemoryRangeMb(pciId) : null;

                    list.Add(new GpuDeviceInfo(desc, ver, dateFormatted, vramBytes, subName, pciId, curWidth, maxWidth, maxBarMb));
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

        // Additional Logitech G HUB check (registry / lghub_agent executable) for installations without standard Uninstall entries
        try
        {
            bool hasLgHub = false;
            string lgHubExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LGHUB", "lghub_agent.exe");
            if (File.Exists(lgHubExe))
                hasLgHub = true;

            if (!hasLgHub)
            {
                using var lm64 = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                using var k1 = lm64.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\lghub.exe", writable: false);
                using var k2 = lm64.OpenSubKey(@"SOFTWARE\Logitech\LGHUB", writable: false);
                if (k1 is not null || k2 is not null)
                    hasLgHub = true;
            }

            if (!hasLgHub)
            {
                using var cu = Registry.CurrentUser.OpenSubKey(@"Software\Logitech\G HUB", writable: false);
                if (cu is not null)
                    hasLgHub = true;
            }

            if (hasLgHub)
                displayNames.Add("Logitech G HUB");
        }
        catch { }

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
        if (HasAny(new[] { "LGHUBUpdaterService", "lghub_updater", "lghub_agent", "LogiRegistryService" }, new[] { "Logitech G HUB", "LGHUB" }))
            audio.Add("Logitech G HUB");
        if (HasAny(new[] { "SteelSeriesUpdateService", "SSAudioSvc" }, new[] { "SteelSeries GG", "SteelSeries Sonar", "SteelSeries Engine" }))
            audio.Add("SteelSeries GG/Sonar");
        if (HasAny(new[] { "Razer Synapse", "RzActionSvc", "THXService" }, new[] { "Razer Synapse", "THX Spatial Audio" }))
            audio.Add("Razer Synapse");
        if (HasAny(new[] { "NahimicService", "NahimicBTLink" }, new[] { "Nahimic" }))
            audio.Add("Nahimic");
        if (HasAny(new[] { "DolbyDAXAPI", "DolbyAccess" }, new[] { "Dolby Access" }))
            audio.Add("Dolby Access");
        if (HasAny(new[] { "EqualizerAPO" }, new[] { "Equalizer APO" }))
            audio.Add("Equalizer APO");
        if (HasAny(new[] { "DtsApo4Service", "RtkAudioUniversalService" }, new[] { "DTS:X", "DTS Audio", "DTS Sound Unbound", "Realtek Audio Console" }))
            audio.Add("Realtek/DTS");
        if (HasAny(new[] { "WavesSysSvc", "WavesAudioService" }, new[] { "Waves MaxxAudio", "MaxxAudio" }))
            audio.Add("Waves MaxxAudio");
        if (HasAny(new[] { "FxSound" }, new[] { "FxSound", "FXSound" }))
            audio.Add("FXSound");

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

        string model = LocalizationService.IsEnglish ? "System Drive (C:)" : "Sistem Diski (C:)";
        string iface = "SSD/Disk";
        bool isSsdConfirmed = false;
        bool isNvmeConfirmed = false;

        // Primary: Direct \\.\C: IOCTL_STORAGE_QUERY_PROPERTY (does not require administrator rights)
        if (TryQueryVolumeStorageProperties(@"\\.\C:", out string ioctlModel, out string ioctlIface, out bool ioctlSsd, out bool ioctlNvme))
        {
            if (!string.IsNullOrWhiteSpace(ioctlModel)) model = ioctlModel;
            if (!string.IsNullOrWhiteSpace(ioctlIface)) iface = ioctlIface;
            isSsdConfirmed = ioctlSsd;
            isNvmeConfirmed = ioctlNvme;
        }
        else
        {
            // Fallback to legacy disk Enum\0 read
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
                    {
                        iface = "NVMe";
                        isNvmeConfirmed = true;
                        isSsdConfirmed = true;
                    }
                    else if (disk0.Contains("SATA", StringComparison.OrdinalIgnoreCase)
                        || disk0.Contains("AHCI", StringComparison.OrdinalIgnoreCase)
                        || model.Contains("SATA", StringComparison.OrdinalIgnoreCase))
                        iface = "SATA";
                    else if (disk0.StartsWith("SCSI\\", StringComparison.OrdinalIgnoreCase))
                        iface = "NVMe / SCSI";
                }
            }
            catch { }
        }

        return new StorageSnapshot("C:", model, iface, totalGb, freeGb, usedPct, isSsdConfirmed, isNvmeConfirmed);
    }

    private static bool TryQueryVolumeStorageProperties(
        string volumePath,
        out string modelName,
        out string interfaceType,
        out bool isSsdConfirmed,
        out bool isNvmeConfirmed)
    {
        modelName = string.Empty;
        interfaceType = string.Empty;
        isSsdConfirmed = false;
        isNvmeConfirmed = false;

        IntPtr handle = CreateFileW(
            volumePath,
            dwDesiredAccess: 0,
            dwShareMode: FILE_SHARE_READ | FILE_SHARE_WRITE,
            lpSecurityAttributes: IntPtr.Zero,
            dwCreationDisposition: OPEN_EXISTING,
            dwFlagsAndAttributes: 0,
            hTemplateFile: IntPtr.Zero);

        if (handle == IntPtr.Zero || handle == new IntPtr(-1))
            return false;

        try
        {
            bool anyOk = false;

            // 1. StorageDeviceProperty (PropertyId = 0)
            var devQuery = new STORAGE_PROPERTY_QUERY { PropertyId = 0, QueryType = 0 };
            var devBuf = new byte[1024];
            if (DeviceIoControl(
                    handle, IOCTL_STORAGE_QUERY_PROPERTY,
                    ref devQuery, (uint)Marshal.SizeOf<STORAGE_PROPERTY_QUERY>(),
                    devBuf, (uint)devBuf.Length, out uint devBytes, IntPtr.Zero)
                && devBytes >= 32)
            {
                anyOk = true;
                uint vendorOffset = BitConverter.ToUInt32(devBuf, 12);
                uint productOffset = BitConverter.ToUInt32(devBuf, 16);
                byte busType = devBuf[28];

                string vendor = ReadAsciiZ(devBuf, vendorOffset, devBytes);
                string product = ReadAsciiZ(devBuf, productOffset, devBytes);
                modelName = string.Join(" ", new[] { vendor, product }.Where(s => !string.IsNullOrWhiteSpace(s))).Trim();

                if (busType == 0x11) // BusTypeNvme
                {
                    interfaceType = "NVMe";
                    isNvmeConfirmed = true;
                    isSsdConfirmed = true;
                }
                else if (busType == 0x0B || busType == 0x03) // SATA / ATA
                {
                    interfaceType = "SATA";
                }
                else if (busType == 0x07)
                {
                    interfaceType = "USB";
                }
                else if (busType == 0x0A || busType == 0x01)
                {
                    interfaceType = "SCSI / SAS";
                }
                else if (busType == 0x10)
                {
                    interfaceType = "RAID";
                }
                else
                {
                    interfaceType = "SSD/Disk";
                }
            }

            // 2. StorageDeviceSeekPenaltyProperty (PropertyId = 7)
            var seekQuery = new STORAGE_PROPERTY_QUERY { PropertyId = 7, QueryType = 0 };
            var seekBuf = new byte[16];
            if (DeviceIoControl(
                    handle, IOCTL_STORAGE_QUERY_PROPERTY,
                    ref seekQuery, (uint)Marshal.SizeOf<STORAGE_PROPERTY_QUERY>(),
                    seekBuf, (uint)seekBuf.Length, out uint seekBytes, IntPtr.Zero)
                && seekBytes >= 9)
            {
                anyOk = true;
                bool incursSeekPenalty = seekBuf[8] != 0;
                if (!incursSeekPenalty)
                {
                    isSsdConfirmed = true;
                    if (interfaceType == "SATA") interfaceType = "SATA SSD";
                }
                else if (!isNvmeConfirmed && interfaceType == "SATA")
                {
                    interfaceType = "SATA HDD";
                }
            }

            return anyOk;
        }
        catch
        {
            return false;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private static string ReadAsciiZ(byte[] buf, uint offset, uint maxLen)
    {
        if (offset == 0 || offset >= maxLen || offset >= buf.Length) return string.Empty;
        int start = (int)offset;
        int limit = (int)Math.Min(maxLen, (uint)buf.Length);
        int end = start;
        while (end < limit && buf[end] != 0) end++;
        if (end <= start) return string.Empty;
        return Encoding.ASCII.GetString(buf, start, end - start).Trim();
    }

    private static OsUptimeSnapshot ReadOsAndUptime()
    {
        string osLabel = "Windows";
        int buildNumber = 0;
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            string product = key?.GetValue("ProductName")?.ToString()?.Trim() ?? "Windows";
            string displayVer = key?.GetValue("DisplayVersion")?.ToString()?.Trim() ?? string.Empty;
            string buildStr = key?.GetValue("CurrentBuildNumber")?.ToString()?.Trim() ?? string.Empty;

            if (int.TryParse(buildStr, out int buildNum))
            {
                buildNumber = buildNum;
                if (buildNum >= 22000 && product.Contains("Windows 10"))
                    product = product.Replace("Windows 10", "Windows 11");
            }

            osLabel = string.IsNullOrWhiteSpace(displayVer)
                ? (string.IsNullOrWhiteSpace(buildStr) ? product : $"{product} (Build {buildStr})")
                : $"{product} {displayVer} (Build {buildStr})";
        }
        catch { }

        var uptime = TimeSpan.FromMilliseconds(Math.Max(0, Environment.TickCount64));
        string formatted = uptime.Days > 0
            ? $"{uptime.Days} gün {uptime.Hours} sa {uptime.Minutes} dk"
            : (uptime.Hours > 0 ? $"{uptime.Hours} sa {uptime.Minutes} dk" : $"{uptime.Minutes} dk");

        return new OsUptimeSnapshot(osLabel, uptime, formatted, buildNumber);
    }

    private static readonly string[] VirtualNetworkKeywords =
    {
        "Virtual", "Hyper-V", "Bluetooth", "WSL", "vEthernet",
        "WireGuard", "TAP", "Radmin", "Tailscale", "ZeroTier",
        "VMware", "VirtualBox", "Npcap", "OpenVPN", "NordLynx",
        "Hamachi", "Wintun", "Tunnel", "Loopback"
    };

    internal sealed record NetworkCandidate(
        string Id,
        string Name,
        string Description,
        NetworkInterfaceType InterfaceType,
        OperationalStatus Status,
        long SpeedBps,
        bool HasDefaultGateway
    );

    internal static bool IsVirtualOrVpnAdapter(string? name, string? description)
    {
        foreach (string kw in VirtualNetworkKeywords)
        {
            if ((!string.IsNullOrWhiteSpace(name) && name.Contains(kw, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrWhiteSpace(description) && description.Contains(kw, StringComparison.OrdinalIgnoreCase)))
                return true;
        }
        return false;
    }

    internal static NetworkCandidate? SelectBestNetworkCandidate(IEnumerable<NetworkCandidate> candidates)
    {
        return candidates
            .Where(n => n.Status == OperationalStatus.Up
                && n.SpeedBps > 0
                && n.InterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211
                && !IsVirtualOrVpnAdapter(n.Name, n.Description))
            .OrderByDescending(n => n.HasDefaultGateway)
            .ThenByDescending(n => n.InterfaceType == NetworkInterfaceType.Ethernet)
            .ThenByDescending(n => n.SpeedBps)
            .FirstOrDefault();
    }

    private static (string ClassSubKey, string DriverVersion, string DriverDate) FindNetworkAdapterClassInfo(string? netCfgInstanceId)
    {
        if (string.IsNullOrWhiteSpace(netCfgInstanceId)) return (string.Empty, string.Empty, string.Empty);
        try
        {
            using var cls = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}", writable: false);
            if (cls is null) return (string.Empty, string.Empty, string.Empty);
            foreach (string sub in cls.GetSubKeyNames())
            {
                if (sub.Length != 4 || !sub.All(char.IsDigit)) continue;
                try
                {
                    using var k = cls.OpenSubKey(sub, writable: false);
                    string? id = k?.GetValue("NetCfgInstanceId")?.ToString()?.Trim();
                    if (string.Equals(id, netCfgInstanceId, StringComparison.OrdinalIgnoreCase))
                    {
                        string ver = k?.GetValue("DriverVersion")?.ToString()?.Trim().TrimEnd('\0').Trim() ?? string.Empty;
                        string rawDate = k?.GetValue("DriverDate")?.ToString()?.Trim().TrimEnd('\0').Trim() ?? string.Empty;
                        return (sub, ver, FormatDriverDate(rawDate));
                    }
                }
                catch { }
            }
        }
        catch { }
        return (string.Empty, string.Empty, string.Empty);
    }

    private static ActiveDriverInfo? ReadPrimaryAudioDriver()
    {
        try
        {
            using var cls = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Class\{4d36e96c-e325-11ce-bfc1-08002be10318}", writable: false);
            if (cls is null) return null;

            ActiveDriverInfo? fallback = null;
            foreach (string sub in cls.GetSubKeyNames())
            {
                if (sub.Length != 4 || !sub.All(char.IsDigit)) continue;
                try
                {
                    using var k = cls.OpenSubKey(sub, writable: false);
                    string desc = k?.GetValue("DriverDesc")?.ToString()?.Trim().TrimEnd('\0').Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(desc)) continue;
                    string ver = k?.GetValue("DriverVersion")?.ToString()?.Trim().TrimEnd('\0').Trim() ?? string.Empty;
                    string rawDate = k?.GetValue("DriverDate")?.ToString()?.Trim().TrimEnd('\0').Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(ver) && string.IsNullOrWhiteSpace(rawDate)) continue;

                    var info = new ActiveDriverInfo("Audio", desc, ver, FormatDriverDate(rawDate));
                    if (desc.Contains("Realtek", StringComparison.OrdinalIgnoreCase)
                        || desc.Contains("High Definition Audio", StringComparison.OrdinalIgnoreCase)
                        || desc.Contains("USB Audio", StringComparison.OrdinalIgnoreCase))
                    {
                        return info;
                    }
                    fallback ??= info;
                }
                catch { }
            }
            return fallback;
        }
        catch
        {
            return null;
        }
    }

    private static NetworkSnapshot ReadActiveNetwork()
    {
        try
        {
            var rawList = new List<NetworkCandidate>();
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                bool hasGw = false;
                try
                {
                    var gws = n.GetIPProperties().GatewayAddresses;
                    hasGw = gws.Any(g => g.Address is not null
                        && !g.Address.Equals(IPAddress.Any)
                        && !g.Address.Equals(IPAddress.IPv6Any)
                        && !g.Address.Equals(IPAddress.None));
                }
                catch { }

                rawList.Add(new NetworkCandidate(
                    n.Id, n.Name, n.Description, n.NetworkInterfaceType, n.OperationalStatus, n.Speed, hasGw));
            }

            var active = SelectBestNetworkCandidate(rawList);
            if (active is not null)
            {
                string type = active.InterfaceType == NetworkInterfaceType.Ethernet ? "Ethernet" : "Wi-Fi";
                string speed = active.SpeedBps >= 1_000_000_000
                    ? $"{Strings.FormatDecimal(active.SpeedBps / 1_000_000_000.0, "0.#")} Gbps"
                    : active.SpeedBps >= 1_000_000
                        ? $"{Strings.FormatDecimal(active.SpeedBps / 1_000_000.0, "0.#")} Mbps"
                        : (LocalizationService.IsEnglish ? "Active" : "Aktif");
                var (classSub, drvVer, drvDate) = FindNetworkAdapterClassInfo(active.Id);
                return new NetworkSnapshot(true, type, active.Description, speed, active.Id, classSub, active.SpeedBps, drvVer, drvDate);
            }
        }
        catch { }
        return new NetworkSnapshot(
            false,
            LocalizationService.IsEnglish ? "Disconnected" : "Bağlı değil",
            LocalizationService.IsEnglish ? "No active network" : "Aktif ağ yok",
            "—");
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

        // Kullanıcı & Ortak Startup klasörleri (LF435: StartupApproved\StartupFolder baytlarını da denetle)
        count += CountEnabledStartupFolderEntries(
            Environment.GetFolderPath(Environment.SpecialFolder.Startup),
            RegistryHive.CurrentUser,
            StartupAuditorService.HkcuApprovedFolderKey);
        count += CountEnabledStartupFolderEntries(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup),
            RegistryHive.LocalMachine,
            StartupAuditorService.HklmApprovedFolderKey);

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
                byte[]? bytes = appKey?.GetValue(name) as byte[];
                if (StartupAuditorService.IsStartupApprovedEnabled(bytes))
                    enabled++;
            }
        }
        catch { }
        return enabled;
    }

    private static int CountEnabledStartupFolderEntries(string folder, RegistryHive hive, string approvedSubKey)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return 0;
            using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var appKey = root.OpenSubKey(approvedSubKey, writable: false);
            return CountEnabledStartupFolderFiles(
                Directory.GetFiles(folder).Select(Path.GetFileName).Where(f => !string.IsNullOrWhiteSpace(f))!,
                fileName => appKey?.GetValue(fileName) as byte[]);
        }
        catch
        {
            return 0;
        }
    }

    internal static int CountEnabledStartupFolderFiles(
        IEnumerable<string> fileNames,
        Func<string, byte[]?> readApprovedBytes)
    {
        int enabled = 0;
        foreach (string rawName in fileNames)
        {
            if (string.IsNullOrWhiteSpace(rawName)
                || string.Equals(rawName, "desktop.ini", StringComparison.OrdinalIgnoreCase))
                continue;

            byte[]? bytes = readApprovedBytes(rawName);
            if (StartupAuditorService.IsStartupApprovedEnabled(bytes))
                enabled++;
        }
        return enabled;
    }

    private static bool IsInternalDisplayTechnology(uint outputTechnology)
        => outputTechnology == DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL
        || outputTechnology == DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EMBEDDED
        || outputTechnology == DISPLAYCONFIG_OUTPUT_TECHNOLOGY_LVDS;

    private static bool IsGenericMonitorName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return true;
        string trimmed = name.Trim();
        return trimmed.Equals("Generic PnP Monitor", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("Genel PnP Monitör", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("Generic Non-PnP Monitor", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("Genel PnP Olmayan Monitör", StringComparison.OrdinalIgnoreCase);
    }

    private static Dictionary<string, (string FriendlyName, bool IsInternal)> ReadDisplayConfigMonitorInfo()
    {
        var map = new Dictionary<string, (string FriendlyName, bool IsInternal)>(StringComparer.OrdinalIgnoreCase);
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

                bool isInternal = IsInternalDisplayTechnology(tgtName.outputTechnology)
                    || IsInternalDisplayTechnology(paths[i].targetInfo.outputTechnology);
                string friendly = tgtName.monitorFriendlyDeviceName?.Trim().TrimEnd('\0').Trim() ?? string.Empty;
                if (isInternal && IsGenericMonitorName(friendly))
                    friendly = LocalizationService.IsEnglish ? "Internal Display" : "Dahili Ekran";

                string gdiDev = srcName.viewGdiDeviceName.Trim().TrimEnd('\0').Trim();
                map[gdiDev] = (friendly, isInternal);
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
        var realInfo = ReadDisplayConfigMonitorInfo();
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
                bool isInternal = false;

                if (realInfo.TryGetValue(dd.DeviceName, out var info))
                {
                    isInternal = info.IsInternal;
                    if (!string.IsNullOrWhiteSpace(info.FriendlyName))
                        monFriendly = $"{shortDev} ({info.FriendlyName})";
                }

                if (monFriendly == shortDev)
                {
                    var mon = new DISPLAY_DEVICEW { cb = Marshal.SizeOf<DISPLAY_DEVICEW>() };
                    if (EnumDisplayDevicesW(dd.DeviceName, 0, ref mon, 0) && !string.IsNullOrWhiteSpace(mon.DeviceString))
                    {
                        string monStr = mon.DeviceString.Trim();
                        if (isInternal && IsGenericMonitorName(monStr))
                            monStr = LocalizationService.IsEnglish ? "Internal Display" : "Dahili Ekran";
                        monFriendly = $"{shortDev} ({monStr})";
                    }
                    else if (isInternal)
                    {
                        monFriendly = $"{shortDev} ({(LocalizationService.IsEnglish ? "Internal Display" : "Dahili Ekran")})";
                    }
                }

                bool isPrimary = (dd.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0;
                bool isUnderclocked = maxHz > cur.dmDisplayFrequency + 5;

                list.Add(new DisplayDiagnostic(
                    dd.DeviceName, monFriendly, cur.dmPelsWidth, cur.dmPelsHeight,
                    cur.dmDisplayFrequency, maxHz, isPrimary, isUnderclocked, isInternal,
                    AdapterName: dd.DeviceString?.Trim() ?? string.Empty));
            }
        }
        catch { }
        return list;
    }

    private static (string Guid, string Name) ReadActivePowerScheme()
    {
        try
        {
            if (PowerNative.TryGetActiveScheme(out var activeGuid))
            {
                string name = PowerNative.ReadSchemeFriendlyName(activeGuid);
                return (activeGuid.ToString("D"), name);
            }
        }
        catch { }

        try
        {
            var (rc, output) = BackupManager.RunPowerCfg("/getactivescheme");
            if (rc == 0 && !string.IsNullOrWhiteSpace(output))
            {
                var gm = Regex.Match(output, @"[0-9a-fA-F]{8}-([0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}");
                string afterGuid = gm.Success ? output[(gm.Index + gm.Length)..] : output;
                var nm = Regex.Match(afterGuid, @"\(([^)]+)\)");
                return (gm.Success ? gm.Value : string.Empty, nm.Success ? nm.Groups[1].Value.Trim() : (LocalizationService.IsEnglish ? "Unknown" : "Bilinmiyor"));
            }
        }
        catch { }
        return (string.Empty, LocalizationService.IsEnglish ? "Unavailable" : "Okunamadı");
    }

    private static bool ReadTrimEnabled()
    {
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\FileSystem", writable: false);
            object? val = k?.GetValue("DisableDeleteNotification");
            if (val is null) return true;
            return Convert.ToInt32(val) == 0;
        }
        catch
        {
            return true;
        }
    }

    private static bool ReadHpetForced()
    {
        try
        {
            // Read-only inspection of active Windows Boot Loader BCD element 26000010 (useplatformclock)
            using var objects = Registry.LocalMachine.OpenSubKey(@"BCD00000000\Objects", writable: false);
            if (objects is null) return false;

            using var bootMgr = objects.OpenSubKey(@"{9dea862c-5cdd-4e70-acc1-f32b344d4795}\Elements\23000003", writable: false);
            string? defaultLoader = bootMgr?.GetValue("Element")?.ToString()?.Trim();
            if (string.IsNullOrWhiteSpace(defaultLoader)) return false;

            using var hpetElem = objects.OpenSubKey($@"{defaultLoader}\Elements\26000010", writable: false);
            if (hpetElem?.GetValue("Element") is byte[] bytes && bytes.Length > 0)
                return bytes[0] != 0;
        }
        catch { }
        return false;
    }

    private static bool ReadMpoDisabled()
    {
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\Dwm", writable: false);
            object? val = k?.GetValue("OverlayTestMode");
            return val is not null && Convert.ToInt32(val) == 5;
        }
        catch
        {
            return false;
        }
    }

    public static List<SmartFindingRecord> BuildSmartFindings(HardwareSnapshot hw, int autoImprovableCount = 0)
    {
        var list = new List<SmartFindingRecord>();

        // 1. Display refresh rate: Battery 60 Hz is Info, AC/non-battery underclock is Warn
        foreach (var d in hw.Displays.Where(x => x.IsUnderclocked))
        {
            if (hw.IsOnBattery && d.CurrentHz <= 62)
            {
                list.Add(new SmartFindingRecord(
                    Key: "display_battery_60hz",
                    Severity: "Info",
                    Title: $"Pilde 60 Hz güç tasarrufu aktif: {d.FriendlyName}",
                    Detail: $"Cihaz pilde çalışırken yenileme hızı {d.CurrentHz} Hz düzeyinde (panel maksimum {d.MaxSupportedHz} Hz destekliyor). Prize takıldığında panelin tam hızına dönmesi beklenir."));
            }
            else
            {
                list.Add(new SmartFindingRecord(
                    Key: "display_underclocked",
                    Severity: "Warn",
                    Title: $"Ekran düşük yenileme hızında: {d.FriendlyName}",
                    Detail: $"Şu an {d.CurrentHz} Hz çalışıyor; monitör {d.MaxSupportedHz} Hz destekliyor.",
                    ActionLabel: "Ekran Ayarlarını Aç",
                    ActionKey: "open_display"));
            }
        }

        // 2. Mixed-Hz multi-monitor informational card (MPO-aware)
        if (hw.Displays.Count >= 2 && hw.Displays.Select(d => d.CurrentHz).Distinct().Count() >= 2)
        {
            string summary = string.Join(", ", hw.Displays.Select(d => $"{d.CurrentHz} Hz"));
            string detail = hw.IsMpoDisabled
                ? "Farklı yenileme hızlı ekranlar algılandı; ekran takılma koruması sistemde zaten etkin."
                : "Farklı yenileme hızlı monitörlerde pencereli uygulamalarda takılma hissedilirse İsteğe Bağlı bölümdeki Ekran Takılma Koruması ayarı değerlendirilebilir.";

            list.Add(new SmartFindingRecord(
                Key: "display_mixed_hz",
                Severity: "Info",
                Title: $"Karma yenileme hızlı çoklu ekran ({summary})",
                Detail: detail,
                ActionLabel: "Ekran Ayarlarını Aç",
                ActionKey: "open_display"));
        }

        // 3. Power Overlay Efficiency Lock
        if (PowerNative.IsEfficiencyOverlayLocked(hw.ActiveOverlayAcPowerScheme))
        {
            string winName = hw.OsInfo.IsWindows11 ? "Windows 11" : "Windows 10";
            if (hw.IsHetero)
            {
                list.Add(new SmartFindingRecord(
                    Key: "power_overlay_efficiency_lock",
                    Severity: "Warn",
                    Title: $"{winName} prizde \"En İyi Güç Verimliliği\" kipinde kilitli",
                    Detail: "Güç verimliliği kipi işlemcinin anlık frekans tepkisini bastırabilir. Hibrit İşlemci Dengesi uygulandığında Dengeli kipine geçirilir.",
                    ActionLabel: "Optimizasyonlara Git",
                    ActionKey: "go_optimizations"));
            }
            else
            {
                list.Add(new SmartFindingRecord(
                    Key: "power_overlay_efficiency_lock",
                    Severity: "Warn",
                    Title: $"{winName} prizde \"En İyi Güç Verimliliği\" kipinde kilitli",
                    Detail: "Güç verimliliği kipi işlemcinin anlık frekans tepkisini bastırabilir. Windows Ayarlar > Sistem > Güç > Güç modu üzerinden 'Dengeli' veya 'En İyi Performans' seçin."));
            }
        }

        // 4. Single-Channel RAM (excluding LPDDR / soldered memory) + High Idle RAM (>=75%) + 16 GB APU/UMA pressure
        if (!hw.Memory.IsLpddrOrSoldered && hw.Memory.TotalSlots >= 2 && hw.Memory.PopulatedSlots == 1)
        {
            list.Add(new SmartFindingRecord(
                Key: "ram_single_channel",
                Severity: "Warn",
                Title: "Tek kanal bellek darboğazı",
                Detail: $"{hw.Memory.TotalSlots} bellek yuvasından yalnızca 1 tanesi dolu. İkinci bellek modülü (çift kanal) bellek bant genişliğini ikiye katlayarak akıcılığı belirgin artırır."));
        }
        else if (!hw.IsLaptop && hw.Memory.SpeedMTs > 0 && hw.Memory.SpeedMTs <= 2400)
        {
            list.Add(new SmartFindingRecord(
                Key: "ram_low_xmp",
                Severity: "Warn",
                Title: "Bellek hızı (XMP / EXPO) kontrolü",
                Detail: $"Bellek hızı {hw.Memory.SpeedMTs} MT/s olarak okundu. BIOS üzerinden XMP/EXPO profili kontrol edilebilir."));
        }
        else if (!hw.IsLaptop && !hw.Memory.IsLpddrOrSoldered && hw.Memory.SpeedMTs is 4800 or 5200 or 5600)
        {
            list.Add(new SmartFindingRecord(
                Key: "ram_ddr5_jedec_4800",
                Severity: "Info",
                Title: $"DDR5 temel hız ({hw.Memory.SpeedMTs} MT/s) — XMP / EXPO kontrolü",
                Detail: $"Masaüstü DDR5 bellek {hw.Memory.SpeedMTs} MT/s standart JEDEC hızında çalışıyor. Bellek kiti daha yüksek hız destekliyorsa BIOS üzerinden XMP/EXPO profilinin etkin olup olmadığını kontrol edebilirsiniz."));
        }

        if (hw.Memory.UsedPercent >= 75)
        {
            list.Add(new SmartFindingRecord(
                Key: "ram_high_idle",
                Severity: "Warn",
                Title: $"Yüksek boşta RAM kullanımı (%{hw.Memory.UsedPercent})",
                Detail: $"{hw.Memory.UsedGb:0.#} / {hw.Memory.TotalGb:0.#} GB kullanımda. Arka plandaki yoğun bellek tüketimi oyunlarda disk takas (paging) kaynaklı takılmalara yol açabilir."));
        }

        if (hw.Memory.InstalledGb is >= 14 and <= 17 && hw.Memory.TotalGb > 0 && hw.Memory.TotalGb <= 14.5
            && hw.GpuDevices.Any(g => IsIntegratedGpuName(g.Name)))
        {
            list.Add(new SmartFindingRecord(
                Key: "ram_16gb_apu_uma",
                Severity: "Warn",
                Title: "16 GB APU / UMA bellek sıkışması",
                Detail: $"Takılı {hw.Memory.InstalledGb:0.#} GB RAM'in yalnızca {hw.Memory.TotalGb:0.0} GB bölümü Windows'a ayrılmış (dahili GPU UMA paylaşımı). Ağır oyunlarda bellek daralması yaşanabilir."));
        }

        // 5. C: Disk >= 85% full
        if (hw.StorageC.UsedPercent >= 85)
        {
            list.Add(new SmartFindingRecord(
                Key: "disk_full",
                Severity: "Warn",
                Title: $"Sistem diski (C:) doluluk uyarısı (%{hw.StorageC.UsedPercent})",
                Detail: $"Yalnızca {hw.StorageC.FreeGb:0.#} GB boş alan kaldı. NVMe/SSD yazma kararlılığı için en az %15 boş alan önerilir.",
                ActionLabel: "Depolama Ayarlarını Aç",
                ActionKey: "open_storage"));
        }

        // 6. Long Uptime (> 5 days — Fast Startup accumulation)
        if (hw.OsInfo.Uptime.TotalDays > 5.0)
        {
            list.Add(new SmartFindingRecord(
                Key: "uptime_over_5_days",
                Severity: "Warn",
                Title: $"Sistem {hw.OsInfo.UptimeFormatted} süredir tam yeniden başlatılmamış",
                Detail: "Windows Hızlı Başlatma çekirdek belleğini oturumlar arasında korur; 5 günü aşan çalışma süresinde tam Yeniden Başlatma bellek ve sürücü durumunu tazeler."));
        }

        // 7. PCIe Link Width downgrade (Laptops: x8 is normal, warn only <= x4; Desktops: warn whenever Current < Max)
        foreach (var gpu in hw.GpuDevices)
        {
            bool hasLinkData = gpu.PcieCurrentLinkWidth > 0 && gpu.PcieMaxLinkWidth > 0;
            bool isDowngraded = hasLinkData && (hw.IsLaptop
                ? (gpu.PcieCurrentLinkWidth <= 4 && gpu.PcieCurrentLinkWidth < gpu.PcieMaxLinkWidth)
                : (gpu.PcieCurrentLinkWidth < gpu.PcieMaxLinkWidth));

            if (isDowngraded)
            {
                list.Add(new SmartFindingRecord(
                    Key: "pcie_link_width_drop",
                    Severity: "Warn",
                    Title: $"PCIe hat genişliği düşüşü: {gpu.Name} (x{gpu.PcieCurrentLinkWidth} / x{gpu.PcieMaxLinkWidth})",
                    Detail: $"Ekran kartı maksimum x{gpu.PcieMaxLinkWidth} hat yerine x{gpu.PcieCurrentLinkWidth} ile bağlı. Boşta hız düşüşünden bağımsız fiziksel hat genişliği daralması mevcut; yuva veya BIOS ayarı kontrol edilebilir."));
            }
        }

        // 7b. Resizable BAR (ReBAR) disabled on >= 6 GB discrete dGPU (excludes iGPU / APU)
        foreach (var gpu in hw.GpuDevices)
        {
            if (IsReBarEligibleDiscreteGpu(gpu) && gpu.MaxBarMemoryMb is > 0 and <= 256)
            {
                list.Add(new SmartFindingRecord(
                    Key: "rebar_disabled",
                    Severity: "Info",
                    Title: $"ReBAR: Kapalı ({gpu.MaxBarMemoryMb.Value} MB BAR)",
                    Detail: $"{gpu.Name.Trim()} için Resizable BAR kapalı görünüyor ({gpu.MaxBarMemoryMb.Value} MB PCIe BAR). Anakart BIOS üzerinden Above 4G Decoding ve ReBAR etkinleştirilebilir."));
                break;
            }
        }

        // 8. Forced HPET (useplatformclock = Yes)
        if (hw.IsHpetForced)
        {
            list.Add(new SmartFindingRecord(
                Key: "hpet_forced",
                Severity: "Warn",
                Title: "Zorlanmış platform zamanlayıcısı (HPET) aktif",
                Detail: "Önyükleme yapılandırmasında zorlanmış HPET zamanlayıcısı yüksek gecikme ve akıcılık düşüşüne yol açabilir."));
        }

        // 9. Disabled TRIM
        if (!hw.IsTrimEnabled)
        {
            list.Add(new SmartFindingRecord(
                Key: "trim_disabled",
                Severity: "Warn",
                Title: "SSD TRIM desteği kapalı",
                Detail: "TRIM devre dışı bırakıldığında SSD yazma performansı ve hücre ömrü zamanla olumsuz etkilenir."));
        }

        // 9b. Wired Ethernet <= 100 Mbps bottleneck (DE527)
        if (hw.Network.IsConnected
            && string.Equals(hw.Network.ConnectionType, "Ethernet", StringComparison.OrdinalIgnoreCase)
            && hw.Network.LinkSpeedBps is > 0 and <= 100_000_000)
        {
            list.Add(new SmartFindingRecord(
                Key: "net_ethernet_100mbps",
                Severity: "Warn",
                Title: $"Kablolu ağ bağlantısı {hw.Network.LinkSpeedLabel} hızında sınırlı",
                Detail: $"{hw.Network.AdapterName} bağdaştırıcısı 1 Gbps yerine {hw.Network.LinkSpeedLabel} ile bağlı. Ethernet kablosu (en az Cat5e/Cat6) veya modem/router portu kontrol edilebilir."));
        }

        // 10. High Startup Apps (>= 10)
        if (hw.StartupAppCount >= 10)
        {
            list.Add(new SmartFindingRecord(
                Key: "startup_heavy",
                Severity: "Warn",
                Title: $"Yüksek başlangıç yükü ({hw.StartupAppCount} etkin uygulama)",
                Detail: "Açılışta otomatik başlayan gereksiz uygulamaları kapatmak açılış süresini ve boşta RAM tüketimini düşürür.",
                ActionLabel: "Başlangıç Uygulamaları",
                ActionKey: "open_startup"));
        }

        // 11. OEM Control Suites
        if (hw.OemSuites.Count > 0)
        {
            list.Add(new SmartFindingRecord(
                Key: "oem_suite_detected",
                Severity: "Info",
                Title: $"OEM kontrol yazılımı tespit edildi: {string.Join(", ", hw.OemSuites)}",
                Detail: "OEM yazılımında performans/güç modu değiştirmek Windows güç planı ayarlarını sıfırlayabilir."));
        }

        // 12. Auto-Recommended Improvable Modules
        if (autoImprovableCount > 0)
        {
            list.Add(new SmartFindingRecord(
                Key: "improvable_modules",
                Severity: "Info",
                Title: $"{autoImprovableCount} önerilen optimizasyon uygulanabilir",
                Detail: "Bu bilgisayarın donanımına uygun, yedekli ve tek tıkla geri alınabilir ayarlar hazır.",
                ActionLabel: "Optimizasyonlara Git",
                ActionKey: "go_optimizations"));
        }

        return list;
    }

    internal static (string Label, bool Active) MapBitLockerStatus(int status) => status switch
    {
        0 => ("Kapalı (Şifresiz)", false),
        1 => ("Aktif (Şifreli)", true),
        2 => ("Askıda", false),
        3 => ("Şifreleniyor", true),
        4 => ("Şifre Çözülüyor", true),
        5 => ("Duraklatıldı", false),
        6 => ("Kilitli", true),
        7 => ("Etkinleştirme Bekliyor", false),
        8 => ("Kısmi Şifreli", true),
        _ => ($"Durum: {status}", false)
    };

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
                            return MapBitLockerStatus(status);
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
