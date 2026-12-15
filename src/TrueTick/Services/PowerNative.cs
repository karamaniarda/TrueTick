using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TrueTick.Services;

/// <summary>
/// Native Win32 powrprof.dll P/Invoke wrappers and Windows 11 Power Overlay helpers.
/// Eliminates spawning 7-15 powercfg.exe child processes during hardware/module scans.
/// </summary>
public static class PowerNative
{
    public const string PowerSchemesSubKey = @"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes";
    public const string ActiveOverlayAcValueName = "ActiveOverlayAcPowerScheme";

    public const string OverlayBestPowerEfficiencyGuid = "961cc777-2547-4f9d-8174-7d86181b8a7a";
    public const string OverlayBalancedGuid = "00000000-0000-0000-0000-000000000000";
    public const string OverlayBestPerformanceGuid = "ded574b5-45a0-4f42-8737-46345c09c238";

    // Standard Windows Power Scheme GUIDs
    public const string SchemeBalancedGuid = "381b4222-f694-41f0-9685-ff5bb260df2e";
    public const string SchemeHighPerformanceGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    public const string SchemePowerSaverGuid = "a1841308-3541-4fab-bc81-f71556f20b4a";
    public const string SchemeUltimatePerformanceGuid = "e9a42b02-d5df-448d-aa00-03f14749eb61";

    // Subgroup GUIDs
    public static readonly Guid SubDisk = new("0012ee47-9041-4b5d-9b77-535fba8b1442");
    public static readonly Guid SubUsb = new("2a737441-1930-4402-8d77-b2bebba308a3");
    public static readonly Guid SubProcessor = new("54533251-82be-4824-96c1-47b60b740d00");
    public static readonly Guid SubPciExpress = new("501a4d13-42af-4429-9fd1-a8218c268e20");

    // Disk / NVMe APST Setting GUIDs
    public static readonly Guid DiskNvmeIdleTimeout = new("d639518a-e56d-4345-8af2-b9f32fb26109");
    public static readonly Guid DiskNvmePrimaryLatency = new("d3d55efd-c1ff-424e-9dc3-441be7833010");
    public static readonly Guid DiskNvmeSecondaryLatency = new("dbc9e238-6de9-49e3-92cd-8c2b4946b472");

    // USB Power Setting GUIDs
    public static readonly Guid UsbSelectiveSuspend = new("48e6b7a6-50f5-4782-a5d4-53bb8f07e226");
    public static readonly Guid Usb3LinkPowerManagement = new("d4e98f31-5ffe-4ce1-be31-1b38b384c009");

    // Processor EPP, Latency Hint (Class 1 P-Core ONLY) and Core Parking GUIDs
    public static readonly Guid PerfEpp = new("36687f9e-e3a5-4dbf-b1dc-15eb381c6863");
    public static readonly Guid PerfEpp1 = new("36687f9e-e3a5-4dbf-b1dc-15eb381c6864");
    public static readonly Guid LatencyHintEpp1 = new("4b70f900-cdd9-4e66-aa26-ae8417f98174");
    public static readonly Guid LatencyHintPerf1 = new("619b7505-003b-4e82-b7a6-4dd29c300972");
    public static readonly Guid CpMinCores = new("0cc5b647-c1df-4637-891a-dec35c318583");
    public static readonly Guid CpMinCores1 = new("0cc5b647-c1df-4637-891a-dec35c318584");

    // PCI Express ASPM
    public static readonly Guid PcieAspm = new("ee12f906-d277-404b-b6da-e5fa1a576df5");

    public const uint ErrorFileNotFound = 2;
    public const uint ErrorObjectNotFound = 4312;

    [DllImport("powrprof.dll")]
    private static extern uint PowerGetActiveScheme(IntPtr userRootPowerKey, out IntPtr activePolicyGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveScheme(IntPtr userRootPowerKey, ref Guid schemeGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerSetActiveOverlayScheme(ref Guid overlaySchemeGuid);

    [DllImport("powrprof.dll")]
    private static extern uint PowerReadACValueIndex(
        IntPtr rootPowerKey,
        ref Guid schemeGuid,
        ref Guid subGroupOfPowerSettingsGuid,
        ref Guid powerSettingGuid,
        out uint acValueIndex);

    [DllImport("powrprof.dll")]
    private static extern uint PowerWriteACValueIndex(
        IntPtr rootPowerKey,
        ref Guid schemeGuid,
        ref Guid subGroupOfPowerSettingsGuid,
        ref Guid powerSettingGuid,
        uint acValueIndex);

    [DllImport("powrprof.dll", CharSet = CharSet.Unicode)]
    private static extern uint PowerReadFriendlyName(
        IntPtr rootPowerKey,
        ref Guid schemeGuid,
        IntPtr subGroupOfPowerSettingsGuid,
        IntPtr powerSettingGuid,
        byte[]? buffer,
        ref uint bufferSize);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);

    public static string LocalizePowerSchemeName(string? schemeGuid, string? fallbackName)
    {
        string normGuid = (schemeGuid ?? string.Empty).Trim().Trim('{', '}');
        if (string.Equals(normGuid, SchemeBalancedGuid, StringComparison.OrdinalIgnoreCase))
            return Strings.PowerSchemeBalanced;
        if (string.Equals(normGuid, SchemeHighPerformanceGuid, StringComparison.OrdinalIgnoreCase))
            return Strings.PowerSchemeHighPerformance;
        if (string.Equals(normGuid, SchemePowerSaverGuid, StringComparison.OrdinalIgnoreCase))
            return Strings.PowerSchemePowerSaver;
        if (string.Equals(normGuid, SchemeUltimatePerformanceGuid, StringComparison.OrdinalIgnoreCase))
            return Strings.PowerSchemeUltimatePerformance;

        string raw = (fallbackName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(raw))
            return Strings.PowerSchemeUnknown;

        if (raw.Equals("Dengeli", StringComparison.OrdinalIgnoreCase)
            || raw.Equals("Balanced", StringComparison.OrdinalIgnoreCase))
            return Strings.PowerSchemeBalanced;
        if (raw.Equals("Yüksek performans", StringComparison.OrdinalIgnoreCase)
            || raw.Equals("High performance", StringComparison.OrdinalIgnoreCase))
            return Strings.PowerSchemeHighPerformance;
        if (raw.Equals("Güç tasarrufu", StringComparison.OrdinalIgnoreCase)
            || raw.Equals("Power saver", StringComparison.OrdinalIgnoreCase))
            return Strings.PowerSchemePowerSaver;
        if (raw.Equals("Nihai Performans", StringComparison.OrdinalIgnoreCase)
            || raw.Equals("Ultimate Performance", StringComparison.OrdinalIgnoreCase))
            return Strings.PowerSchemeUltimatePerformance;
        if (raw.Equals("Bilinmiyor", StringComparison.OrdinalIgnoreCase)
            || raw.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
            return Strings.PowerSchemeUnknown;
        if (raw.Equals("Okunamadı", StringComparison.OrdinalIgnoreCase)
            || raw.Equals("Unavailable", StringComparison.OrdinalIgnoreCase))
            return Strings.ProofUnavailable;

        return raw;
    }

    public static string ReadSchemeFriendlyName(Guid schemeGuid)
    {
        if (schemeGuid == Guid.Empty) return Strings.ProofUnavailable;
        string guidStr = schemeGuid.ToString("D");
        if (guidStr.Equals(SchemeBalancedGuid, StringComparison.OrdinalIgnoreCase)
            || guidStr.Equals(SchemeHighPerformanceGuid, StringComparison.OrdinalIgnoreCase)
            || guidStr.Equals(SchemePowerSaverGuid, StringComparison.OrdinalIgnoreCase)
            || guidStr.Equals(SchemeUltimatePerformanceGuid, StringComparison.OrdinalIgnoreCase))
        {
            return LocalizePowerSchemeName(guidStr, null);
        }

        try
        {
            Guid s = schemeGuid;
            uint size = 0;
            uint rc = PowerReadFriendlyName(IntPtr.Zero, ref s, IntPtr.Zero, IntPtr.Zero, null, ref size);
            if ((rc == 0 || rc == 234) && size > 2 && size <= 4096)
            {
                var buf = new byte[size];
                rc = PowerReadFriendlyName(IntPtr.Zero, ref s, IntPtr.Zero, IntPtr.Zero, buf, ref size);
                if (rc == 0)
                {
                    string name = System.Text.Encoding.Unicode.GetString(buf, 0, (int)Math.Min(size, buf.Length)).TrimEnd('\0').Trim();
                    if (!string.IsNullOrWhiteSpace(name))
                        return LocalizePowerSchemeName(guidStr, name);
                }
            }
        }
        catch { }
        return Strings.PowerSchemeUnknown;
    }

    public static bool TryGetActiveScheme(out Guid schemeGuid)
    {
        schemeGuid = Guid.Empty;
        IntPtr ptr = IntPtr.Zero;
        try
        {
            uint rc = PowerGetActiveScheme(IntPtr.Zero, out ptr);
            if (rc != 0 || ptr == IntPtr.Zero) return false;
            schemeGuid = Marshal.PtrToStructure<Guid>(ptr);
            return schemeGuid != Guid.Empty;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (ptr != IntPtr.Zero)
                LocalFree(ptr);
        }
    }

    public static string? GetActiveSchemeGuidString()
        => TryGetActiveScheme(out var g) ? g.ToString("D") : null;

    public static bool SchemeExists(string? schemeGuidStr)
    {
        if (string.IsNullOrWhiteSpace(schemeGuidStr) || !Guid.TryParse(schemeGuidStr, out var g))
            return false;

        try
        {
            using var k = Registry.LocalMachine.OpenSubKey($@"{PowerSchemesSubKey}\{g:D}", writable: false);
            return k is not null;
        }
        catch
        {
            return false;
        }
    }

    public static bool IsUnsupportedPowerSettingError(uint win32Error) =>
        win32Error is ErrorFileNotFound or ErrorObjectNotFound;

    public static bool TryReadAcValueIndex(
        Guid schemeGuid,
        Guid subGroupGuid,
        Guid settingGuid,
        out int value,
        out uint win32Error)
    {
        value = 0;
        win32Error = 87; // ERROR_INVALID_PARAMETER
        if (schemeGuid == Guid.Empty)
            return false;

        try
        {
            Guid s = schemeGuid;
            Guid sg = subGroupGuid;
            Guid st = settingGuid;
            win32Error = PowerReadACValueIndex(IntPtr.Zero, ref s, ref sg, ref st, out uint val);
            if (win32Error == 0)
            {
                value = unchecked((int)val);
                return true;
            }
            return false;
        }
        catch
        {
            win32Error = 1;
            return false;
        }
    }

    public static int? ReadAcValueIndex(Guid schemeGuid, Guid subGroupGuid, Guid settingGuid) =>
        TryReadAcValueIndex(schemeGuid, subGroupGuid, settingGuid, out int val, out _) ? val : null;

    public static int? ReadActiveAcValueIndex(Guid subGroupGuid, Guid settingGuid)
    {
        if (!TryGetActiveScheme(out var scheme)) return null;
        return ReadAcValueIndex(scheme, subGroupGuid, settingGuid);
    }

    public static int? ReadActiveAcValueIndex(string subGroupGuidStr, string settingGuidStr)
    {
        if (!Guid.TryParse(subGroupGuidStr, out var sg) || !Guid.TryParse(settingGuidStr, out var st))
            return null;
        return ReadActiveAcValueIndex(sg, st);
    }

    public static int? ReadAcValueIndex(string schemeGuidStr, string subGroupGuidStr, string settingGuidStr)
    {
        if (!Guid.TryParse(schemeGuidStr, out var sc) ||
            !Guid.TryParse(subGroupGuidStr, out var sg) ||
            !Guid.TryParse(settingGuidStr, out var st))
            return null;
        return ReadAcValueIndex(sc, sg, st);
    }

    public static bool TryWriteAcValueIndex(Guid schemeGuid, Guid subGroupGuid, Guid settingGuid, int value, out uint win32Error)
    {
        win32Error = 0;
        if (schemeGuid == Guid.Empty)
        {
            win32Error = 87; // ERROR_INVALID_PARAMETER
            return false;
        }

        try
        {
            Guid s = schemeGuid;
            Guid sg = subGroupGuid;
            Guid st = settingGuid;
            win32Error = PowerWriteACValueIndex(IntPtr.Zero, ref s, ref sg, ref st, unchecked((uint)value));
            return win32Error == 0;
        }
        catch
        {
            win32Error = 1;
            return false;
        }
    }

    public static bool TryApplyScheme(Guid schemeGuid, out uint win32Error)
    {
        win32Error = 0;
        if (schemeGuid == Guid.Empty)
        {
            win32Error = 87;
            return false;
        }

        try
        {
            Guid s = schemeGuid;
            win32Error = PowerSetActiveScheme(IntPtr.Zero, ref s);
            return win32Error == 0;
        }
        catch
        {
            win32Error = 1;
            return false;
        }
    }

    public static bool TryWriteAndActivateAcValue(
        string schemeGuidStr,
        string subGroupGuidStr,
        string settingGuidStr,
        int value,
        bool reactivateIfActive,
        out uint win32Error)
    {
        win32Error = 87;
        if (!Guid.TryParse(schemeGuidStr, out var sc) ||
            !Guid.TryParse(subGroupGuidStr, out var sg) ||
            !Guid.TryParse(settingGuidStr, out var st))
            return false;

        if (!TryWriteAcValueIndex(sc, sg, st, value, out win32Error))
            return false;

        if (reactivateIfActive && TryGetActiveScheme(out var current) && current == sc)
            _ = TryApplyScheme(sc, out _);

        return true;
    }

    public static bool TrySetActiveOverlayScheme(Guid overlayGuid, out uint win32Error)
    {
        win32Error = 0;
        try
        {
            Guid g = overlayGuid;
            win32Error = PowerSetActiveOverlayScheme(ref g);
            return win32Error == 0;
        }
        catch
        {
            win32Error = 1;
            return false;
        }
    }

    public static string? ReadActiveOverlayAcPowerScheme()
    {
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(PowerSchemesSubKey, writable: false);
            return k?.GetValue(ActiveOverlayAcValueName)?.ToString()?.Trim();
        }
        catch
        {
            return null;
        }
    }

    public static bool IsEfficiencyOverlayLocked(string? overlayGuid)
    {
        if (string.IsNullOrWhiteSpace(overlayGuid)) return false;
        string normalized = overlayGuid.Trim().Trim('{', '}');
        return string.Equals(normalized, OverlayBestPowerEfficiencyGuid, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsBestPerformanceOverlay(string? overlayGuid)
    {
        if (string.IsNullOrWhiteSpace(overlayGuid)) return false;
        string normalized = overlayGuid.Trim().Trim('{', '}');
        return string.Equals(normalized, OverlayBestPerformanceGuid, StringComparison.OrdinalIgnoreCase);
    }

    public static string FormatOverlayFriendlyName(string? overlayGuid)
    {
        if (string.IsNullOrWhiteSpace(overlayGuid)) return Strings.PowerOverlayDefaultBalanced;
        string normalized = overlayGuid.Trim().Trim('{', '}');
        if (string.Equals(normalized, OverlayBestPowerEfficiencyGuid, StringComparison.OrdinalIgnoreCase))
            return Strings.PowerOverlayBestEfficiency;
        if (string.Equals(normalized, OverlayBalancedGuid, StringComparison.OrdinalIgnoreCase))
            return Strings.PowerOverlayBalanced;
        if (string.Equals(normalized, OverlayBestPerformanceGuid, StringComparison.OrdinalIgnoreCase))
            return Strings.PowerOverlayBestPerformance;
        return normalized;
    }

    /// <summary>
    /// Pure helper for determining whether Win11 ActiveOverlayAcPowerScheme should be aligned to Balanced (00000000).
    /// Returns target overlay GUID if alignment is needed, or null if already safe.
    /// </summary>
    public static string? GetOverlayAlignmentTarget(string? currentOverlayGuid)
        => IsEfficiencyOverlayLocked(currentOverlayGuid) ? OverlayBalancedGuid : null;
}
