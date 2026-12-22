using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TrueTick.Services;

public sealed record DefaultAudioEndpointInfo(
    string EndpointGuid,
    string FriendlyName,
    string FormatLabel,
    int? DisableSysFx,
    string FxPropertiesSubKey,
    int? FormFactor = null,
    string EnumeratorName = "",
    uint SampleRate = 0,
    ushort ValidBitsPerSample = 0,
    ushort Channels = 0
);

public static class NativeAudioHelper
{
    private const string PropEndpointFormFactor = "{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},0";
    private const string PropDisableSysFx = "{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5";
    private const string PropDeviceFormat = "{f19f064d-082c-4e27-bc73-6882a1bb8e4c},0";
    private const string PropDeviceDesc = "{a45c254e-df1c-4efd-8020-67d146a850e0},2";
    private const string PropDeviceEnumeratorName = "{a45c254e-df1c-4efd-8020-67d146a850e0},24";
    private const string PropInterfaceFriendly = "{b3f8fa53-0004-438e-9003-51a46e139bfc},6";

    private const string RenderDevicesPrefix = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\";

    private static readonly UIntPtr HKEY_LOCAL_MACHINE = new(0x80000002u);
    private const uint REG_OPTION_BACKUP_RESTORE = 0x00000004u;
    private const uint KEY_QUERY_VALUE = 0x0001u;
    private const uint KEY_SET_VALUE = 0x0002u;
    private const uint KEY_WOW64_64KEY = 0x0100u;
    private const uint REG_DWORD = 4u;

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorCom { }

    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
    }

    [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, out IntPtr ppInterface);
        int OpenPropertyStore(int stgmAccess, out IntPtr ppProperties);
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct TOKEN_PRIVILEGES
    {
        public uint PrivilegeCount;
        public long Luid;
        public uint Attributes;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObj);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr hProc, uint desiredAccess, out IntPtr hToken);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool LookupPrivilegeValueW(string? lpSystemName, string lpName, out long lpLuid);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool AdjustTokenPrivileges(
        IntPtr hToken,
        bool disableAll,
        ref TOKEN_PRIVILEGES newState,
        uint bufLen,
        IntPtr prev,
        IntPtr retLen);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegCreateKeyExW(
        UIntPtr hKey, string lpSubKey, uint reserved, string? lpClass,
        uint dwOptions, uint samDesired, IntPtr lpSecurityAttributes,
        out UIntPtr phkResult, out uint lpdwDisposition);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegOpenKeyExW(
        UIntPtr hKey, string lpSubKey, uint ulOptions, uint samDesired, out UIntPtr phkResult);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegSetValueExW(
        UIntPtr hKey, string lpValueName, uint reserved, uint dwType, byte[] lpData, uint cbData);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegDeleteValueW(UIntPtr hKey, string lpValueName);

    [DllImport("advapi32.dll")]
    private static extern int RegCloseKey(UIntPtr hKey);

    public static DefaultAudioEndpointInfo? GetDefaultRenderEndpoint()
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? dev = null;
        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            int rc = enumerator.GetDefaultAudioEndpoint(0, 0, out dev);
            if (rc != 0 || dev is null) return null;

            rc = dev.GetId(out string fullId);
            if (rc != 0 || string.IsNullOrWhiteSpace(fullId)) return null;

            // Format: {0.0.0.00000000}.{xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx}
            int dot = fullId.LastIndexOf('.');
            string guid = dot >= 0 && dot + 1 < fullId.Length ? fullId[(dot + 1)..] : fullId;
            if (!IsValidEndpointGuid(guid))
                return null;

            string baseSubKey = RenderDevicesPrefix + guid;
            string propsSubKey = baseSubKey + @"\Properties";
            string fxSubKey = baseSubKey + @"\FxProperties";

            string friendly = ReadEndpointName(propsSubKey, guid);
            var (formatLabel, sampleRate, validBits, channels) = ReadEndpointFormatDetails(propsSubKey);
            int? disableSysFx = ReadDisableSysFx(fxSubKey);
            var (formFactor, enumeratorName) = ReadEndpointFormFactorAndEnumerator(propsSubKey);

            return new DefaultAudioEndpointInfo(
                EndpointGuid: guid,
                FriendlyName: friendly,
                FormatLabel: formatLabel,
                DisableSysFx: disableSysFx,
                FxPropertiesSubKey: fxSubKey,
                FormFactor: formFactor,
                EnumeratorName: enumeratorName,
                SampleRate: sampleRate,
                ValidBitsPerSample: validBits,
                Channels: channels);
        }
        catch
        {
            return null;
        }
        finally
        {
            if (dev is not null)
            {
                try { Marshal.FinalReleaseComObject(dev); } catch { }
            }
            if (enumerator is not null)
            {
                try { Marshal.FinalReleaseComObject(enumerator); } catch { }
            }
        }
    }

    public static string DisableSysFxValueName => PropDisableSysFx;

    internal static bool IsValidEndpointGuid(string? guid)
    {
        if (string.IsNullOrWhiteSpace(guid))
            return false;
        if (guid.Length != 38 || guid[0] != '{' || guid[^1] != '}')
            return false;
        if (guid.IndexOfAny(new[] { '\\', '/' }) >= 0 || guid.Contains("..", StringComparison.Ordinal))
            return false;
        return Guid.TryParseExact(guid, "B", out _);
    }

    internal static bool IsAllowedAudioEndpointSubKey(string? hklmSubKey)
    {
        if (string.IsNullOrWhiteSpace(hklmSubKey))
            return false;
        if (hklmSubKey.Length != hklmSubKey.Trim().Length)
            return false;
        if (hklmSubKey.Contains('/', StringComparison.Ordinal) || hklmSubKey.Contains("..", StringComparison.Ordinal))
            return false;
        if (!hklmSubKey.StartsWith(RenderDevicesPrefix, StringComparison.OrdinalIgnoreCase))
            return false;

        string remainder = hklmSubKey[RenderDevicesPrefix.Length..];
        if (string.IsNullOrEmpty(remainder))
            return false;

        string[] parts = remainder.Split('\\');
        if (parts.Length == 1)
            return IsValidEndpointGuid(parts[0]);

        if (parts.Length == 2)
        {
            return IsValidEndpointGuid(parts[0])
                && (string.Equals(parts[1], "Properties", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(parts[1], "FxProperties", StringComparison.OrdinalIgnoreCase));
        }

        return false;
    }

    private static void EnsureAllowedSubKey(string hklmSubKey)
    {
        if (!IsAllowedAudioEndpointSubKey(hklmSubKey))
            throw new ArgumentException(
                LocalizationService.IsEnglish
                    ? $"Disallowed audio registry path rejected: {hklmSubKey}"
                    : $"İzin verilmeyen ses kayıt yolu reddedildi: {hklmSubKey}",
                nameof(hklmSubKey));
    }

    public static void SetDwordWithBackupRestore(string hklmSubKey, string valueName, uint value)
    {
        EnsureAllowedSubKey(hklmSubKey);
        UIntPtr hk = UIntPtr.Zero;
        try
        {
            EnableBackupRestorePrivileges();
            hk = OpenHklmBackupRestoreWrite(hklmSubKey);
            byte[] data = BitConverter.GetBytes(value);
            int rc = RegSetValueExW(hk, valueName, 0u, REG_DWORD, data, 4u);
            if (rc != 0)
                throw new Win32Exception(rc, LocalizationService.IsEnglish
                    ? $"RegSetValueExW failed (rc={rc})."
                    : $"RegSetValueExW başarısız (rc={rc}).");
        }
        finally
        {
            if (hk != UIntPtr.Zero) _ = RegCloseKey(hk);
            DisableBackupRestorePrivileges();
        }
    }

    public static void DeleteValueWithBackupRestore(string hklmSubKey, string valueName)
    {
        EnsureAllowedSubKey(hklmSubKey);
        UIntPtr hk = UIntPtr.Zero;
        try
        {
            EnableBackupRestorePrivileges();
            hk = OpenHklmBackupRestoreWrite(hklmSubKey);
            int rc = RegDeleteValueW(hk, valueName);
            if (rc != 0 && rc != 2) // 2 = ERROR_FILE_NOT_FOUND
                throw new Win32Exception(rc, LocalizationService.IsEnglish
                    ? $"RegDeleteValueW failed (rc={rc})."
                    : $"RegDeleteValueW başarısız (rc={rc}).");
        }
        finally
        {
            if (hk != UIntPtr.Zero) _ = RegCloseKey(hk);
            DisableBackupRestorePrivileges();
        }
    }

    private static string ReadEndpointName(string propsSubKey, string fallback)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = root.OpenSubKey(propsSubKey, writable: false);
            if (key is null) return fallback;

            string? desc = key.GetValue(PropDeviceDesc)?.ToString()?.Trim();
            string? iface = key.GetValue(PropInterfaceFriendly)?.ToString()?.Trim();

            if (!string.IsNullOrWhiteSpace(desc) && !string.IsNullOrWhiteSpace(iface))
                return $"{desc} ({iface})";
            if (!string.IsNullOrWhiteSpace(desc))
                return desc;
            if (!string.IsNullOrWhiteSpace(iface))
                return iface;
        }
        catch
        {
        }
        return fallback;
    }

    private static (string FormatLabel, uint SampleRate, ushort ValidBitsPerSample, ushort Channels) ReadEndpointFormatDetails(string propsSubKey)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = root.OpenSubKey(propsSubKey, writable: false);
            if (key?.GetValue(PropDeviceFormat) is not byte[] blob || blob.Length < 26)
                return (LocalizationService.IsEnglish ? "Default format" : "Varsayılan format", 0u, 0, 0);

            // MMDevices PROPVARIANT BLOB header = 8 bytes, followed by WAVEFORMATEX/EXTENSIBLE
            int ofs = 8;
            if (blob.Length < ofs + 18)
                return (LocalizationService.IsEnglish ? "Default format" : "Varsayılan format", 0u, 0, 0);

            ushort formatTag = BitConverter.ToUInt16(blob, ofs);
            ushort channels = BitConverter.ToUInt16(blob, ofs + 2);
            uint sampleRate = BitConverter.ToUInt32(blob, ofs + 4);
            ushort containerBits = BitConverter.ToUInt16(blob, ofs + 14);
            ushort validBits = containerBits;

            if (formatTag == 0xFFFE && blob.Length >= ofs + 20)
            {
                ushort vb = BitConverter.ToUInt16(blob, ofs + 18);
                if (vb > 0 && vb <= containerBits) validBits = vb;
            }

            string chLabel = channels == 2 ? "Stereo" : $"{channels}ch";
            return ($"{sampleRate} Hz / {validBits}-bit {chLabel}", sampleRate, validBits, channels);
        }
        catch
        {
            return (LocalizationService.IsEnglish ? "Unavailable" : "Okunamadı", 0u, 0, 0);
        }
    }

    private static (int? FormFactor, string EnumeratorName) ReadEndpointFormFactorAndEnumerator(string propsSubKey)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = root.OpenSubKey(propsSubKey, writable: false);
            if (key is null) return (null, string.Empty);

            int? formFactor = null;
            object? ffObj = key.GetValue(PropEndpointFormFactor);
            if (ffObj is not null)
            {
                try { formFactor = Convert.ToInt32(ffObj); } catch { }
            }

            string enumerator = key.GetValue(PropDeviceEnumeratorName)?.ToString()?.Trim() ?? string.Empty;
            return (formFactor, enumerator);
        }
        catch
        {
            return (null, string.Empty);
        }
    }

    internal static bool IsLikelyLaptopInternalSpeaker(
        bool isLaptop,
        int? formFactor,
        string? enumeratorName,
        string? friendlyName)
    {
        if (!isLaptop) return false;

        // EndpointFormFactor.Speakers == 1 (Headphones=3, Headset=5, DigitalAudioDisplayDevice=9, SPDIF=8)
        if (formFactor.HasValue && formFactor.Value != 1)
            return false;

        string enumNorm = (enumeratorName ?? string.Empty).Trim().ToUpperInvariant();
        string nameNorm = (friendlyName ?? string.Empty).Trim();

        bool isExternalBus =
            enumNorm.StartsWith("USB", StringComparison.Ordinal)
            || enumNorm.Contains("BTH", StringComparison.Ordinal)
            || enumNorm.Contains("BLUETOOTH", StringComparison.Ordinal)
            || enumNorm.Equals("SWD", StringComparison.Ordinal)
            || enumNorm.Equals("ROOT", StringComparison.Ordinal);
        if (isExternalBus) return false;

        bool isExternalName =
            nameNorm.Contains("USB", StringComparison.OrdinalIgnoreCase)
            || nameNorm.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase)
            || nameNorm.Contains("HDMI", StringComparison.OrdinalIgnoreCase)
            || nameNorm.Contains("DisplayPort", StringComparison.OrdinalIgnoreCase)
            || nameNorm.Contains("Headset", StringComparison.OrdinalIgnoreCase)
            || nameNorm.Contains("Headphone", StringComparison.OrdinalIgnoreCase)
            || nameNorm.Contains("Kulaklık", StringComparison.OrdinalIgnoreCase)
            || nameNorm.Contains("Kulaklik", StringComparison.OrdinalIgnoreCase);
        if (isExternalName) return false;

        bool isInternalBus =
            enumNorm.Equals("HDAUDIO", StringComparison.Ordinal)
            || enumNorm.Equals("INTELAUDIO", StringComparison.Ordinal)
            || enumNorm.Equals("ACP", StringComparison.Ordinal)
            || enumNorm.Equals("AMDACP", StringComparison.Ordinal)
            || enumNorm.Equals("SOF", StringComparison.Ordinal)
            || enumNorm.Equals("ACPI", StringComparison.Ordinal)
            || enumNorm.Equals("PCI", StringComparison.Ordinal);

        if (formFactor == 1)
            return isInternalBus || string.IsNullOrEmpty(enumNorm);

        bool looksLikeSpeaker =
            nameNorm.Contains("Speaker", StringComparison.OrdinalIgnoreCase)
            || nameNorm.Contains("Hoparlör", StringComparison.OrdinalIgnoreCase)
            || nameNorm.Contains("Hoparlor", StringComparison.OrdinalIgnoreCase);

        return isInternalBus && looksLikeSpeaker;
    }

    private static int? ReadDisableSysFx(string fxSubKey)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = root.OpenSubKey(fxSubKey, writable: false);
            object? val = key?.GetValue(PropDisableSysFx);
            return val is null ? null : Convert.ToInt32(val);
        }
        catch
        {
            return null;
        }
    }

    private static void EnableBackupRestorePrivileges()
    {
        SetPrivilege("SeBackupPrivilege", enable: true, throwOnFailure: true);
        SetPrivilege("SeRestorePrivilege", enable: true, throwOnFailure: true);
    }

    internal static void DisableBackupRestorePrivileges()
    {
        SetPrivilege("SeBackupPrivilege", enable: false, throwOnFailure: false);
        SetPrivilege("SeRestorePrivilege", enable: false, throwOnFailure: false);
    }

    private static void SetPrivilege(string privName, bool enable, bool throwOnFailure)
    {
        if (!OpenProcessToken(GetCurrentProcess(), 0x0028u, out IntPtr tok))
        {
            if (throwOnFailure)
                throw new Win32Exception(Marshal.GetLastWin32Error(), LocalizationService.IsEnglish
                    ? "OpenProcessToken failed."
                    : "OpenProcessToken başarısız.");
            return;
        }

        try
        {
            if (!LookupPrivilegeValueW(null, privName, out long luid))
            {
                if (throwOnFailure)
                    throw new Win32Exception(Marshal.GetLastWin32Error(), LocalizationService.IsEnglish
                        ? $"LookupPrivilegeValueW failed: {privName}"
                        : $"LookupPrivilegeValueW başarısız: {privName}");
                return;
            }

            var tp = new TOKEN_PRIVILEGES { PrivilegeCount = 1u, Luid = luid, Attributes = enable ? 2u : 0u };
            if (!AdjustTokenPrivileges(tok, false, ref tp, 0u, IntPtr.Zero, IntPtr.Zero))
            {
                if (throwOnFailure)
                    throw new Win32Exception(Marshal.GetLastWin32Error(), LocalizationService.IsEnglish
                        ? $"AdjustTokenPrivileges failed: {privName}"
                        : $"AdjustTokenPrivileges başarısız: {privName}");
                return;
            }

            int err = Marshal.GetLastWin32Error();
            if (err != 0 && throwOnFailure)
                throw new Win32Exception(err, LocalizationService.IsEnglish
                    ? $"Failed to enable privilege: {privName} (err={err})"
                    : $"Yetki etkinleştirilemedi: {privName} (err={err})");
        }
        catch (Exception ex) when (!throwOnFailure)
        {
            DiagnosticLog.Debug("NativeAudioHelper.DisablePrivilege", ex, privName);
        }
        finally
        {
            if (tok != IntPtr.Zero) _ = CloseHandle(tok);
        }
    }

    private static UIntPtr OpenHklmBackupRestoreWrite(string subKey)
    {
        int rc = RegCreateKeyExW(
            HKEY_LOCAL_MACHINE, subKey, 0u, null,
            REG_OPTION_BACKUP_RESTORE,
            KEY_QUERY_VALUE | KEY_SET_VALUE | KEY_WOW64_64KEY,
            IntPtr.Zero, out UIntPtr hk, out _);

        if (rc != 0)
        {
            rc = RegOpenKeyExW(
                HKEY_LOCAL_MACHINE, subKey,
                REG_OPTION_BACKUP_RESTORE,
                KEY_QUERY_VALUE | KEY_SET_VALUE | KEY_WOW64_64KEY,
                out hk);
        }

        if (rc != 0)
            throw new Win32Exception(rc, LocalizationService.IsEnglish
                ? $"BACKUP_RESTORE key open failed (rc={rc}): HKLM\\{subKey}"
                : $"BACKUP_RESTORE anahtar açma hatası (rc={rc}): HKLM\\{subKey}");

        return hk;
    }
}
