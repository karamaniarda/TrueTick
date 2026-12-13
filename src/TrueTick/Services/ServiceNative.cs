using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TrueTick.Services;

/// <summary>
/// Zero-NuGet Win32 Service Control Manager (advapi32.dll) P/Invoke helper for reading/changing
/// Windows service StartType and cleanly stopping services.
/// </summary>
public static class ServiceNative
{
    public const int StartTypeAutomatic = 2;
    public const int StartTypeManual = 3;
    public const int StartTypeDisabled = 4;

    private const uint SC_MANAGER_CONNECT = 0x0001;
    private const uint SERVICE_QUERY_CONFIG = 0x0001;
    private const uint SERVICE_CHANGE_CONFIG = 0x0002;
    private const uint SERVICE_QUERY_STATUS = 0x0004;
    private const uint SERVICE_STOP = 0x0020;

    private const uint SERVICE_NO_CHANGE = 0xFFFFFFFFu;
    private const uint SERVICE_CONTROL_STOP = 0x00000001u;
    private const uint SERVICE_STOPPED = 0x00000001u;
    private const uint SERVICE_RUNNING = 0x00000004u;

    [StructLayout(LayoutKind.Sequential)]
    private struct SERVICE_STATUS
    {
        public uint dwServiceType;
        public uint dwCurrentState;
        public uint dwControlsAccepted;
        public uint dwWin32ExitCode;
        public uint dwServiceSpecificExitCode;
        public uint dwCheckPoint;
        public uint dwWaitHint;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenSCManagerW(string? machineName, string? databaseName, uint dwAccess);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenServiceW(IntPtr hSCManager, string lpServiceName, uint dwDesiredAccess);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ChangeServiceConfigW(
        IntPtr hService,
        uint dwServiceType,
        uint dwStartType,
        uint dwErrorControl,
        string? lpBinaryPathName,
        string? lpLoadOrderGroup,
        IntPtr lpdwTagId,
        string? lpDependencies,
        string? lpServiceStartName,
        string? lpPassword,
        string? lpDisplayName);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool ControlService(IntPtr hService, uint dwControl, out SERVICE_STATUS lpServiceStatus);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool QueryServiceStatus(IntPtr hService, out SERVICE_STATUS lpServiceStatus);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CloseServiceHandle(IntPtr hSCObject);

    public static bool ServiceExists(string serviceName)
    {
        if (string.IsNullOrWhiteSpace(serviceName)) return false;
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{serviceName}", writable: false);
            return k is not null;
        }
        catch
        {
            return false;
        }
    }

    public static int? GetServiceStartType(string serviceName)
    {
        if (string.IsNullOrWhiteSpace(serviceName)) return null;
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{serviceName}", writable: false);
            object? val = k?.GetValue("Start");
            return val is int i ? i : null;
        }
        catch
        {
            return null;
        }
    }

    public static bool IsServiceRunning(string serviceName)
    {
        if (string.IsNullOrWhiteSpace(serviceName)) return false;
        IntPtr scm = IntPtr.Zero;
        IntPtr svc = IntPtr.Zero;
        try
        {
            scm = OpenSCManagerW(null, null, SC_MANAGER_CONNECT);
            if (scm == IntPtr.Zero) return false;
            svc = OpenServiceW(scm, serviceName, SERVICE_QUERY_STATUS);
            if (svc == IntPtr.Zero) return false;
            if (!QueryServiceStatus(svc, out var status)) return false;
            return status.dwCurrentState == SERVICE_RUNNING;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (svc != IntPtr.Zero) CloseServiceHandle(svc);
            if (scm != IntPtr.Zero) CloseServiceHandle(scm);
        }
    }

    public static string FormatStartType(int? startType) => startType switch
    {
        0 => "Boot (0)",
        1 => "System (1)",
        StartTypeAutomatic => Strings.ServiceStartAutomatic,
        StartTypeManual => Strings.ServiceStartManual,
        StartTypeDisabled => Strings.ServiceStartDisabled,
        null => Strings.ServiceNotInstalled,
        _ => startType.Value.ToString()
    };

    /// <summary>
    /// Evaluates whether a service's current StartType satisfies the target without ever loosening
    /// an already stricter Disabled (4) service back to Manual (3).
    /// </summary>
    public static (bool IsCompliant, bool ShouldWrite, string TargetLabel) EvaluateStartTypeTarget(
        int? currentStartType,
        int targetStartType)
    {
        if (currentStartType == StartTypeDisabled && targetStartType == StartTypeManual)
            return (true, false, $"{FormatStartType(StartTypeDisabled)}{Strings.ServicePreservedSuffix}");

        bool compliant = currentStartType == targetStartType;
        return (compliant, !compliant, FormatStartType(targetStartType));
    }

    public static bool TrySetStartType(string serviceName, int startType, bool stopIfRunning, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(serviceName))
        {
            error = "Geçersiz servis adı.";
            return false;
        }

        IntPtr scm = IntPtr.Zero;
        IntPtr svc = IntPtr.Zero;
        try
        {
            scm = OpenSCManagerW(null, null, SC_MANAGER_CONNECT);
            if (scm == IntPtr.Zero)
            {
                error = $"SCM açılamadı (Win32 {Marshal.GetLastWin32Error()}).";
                return false;
            }

            uint access = SERVICE_CHANGE_CONFIG | SERVICE_QUERY_STATUS | (stopIfRunning ? SERVICE_STOP : 0u);
            svc = OpenServiceW(scm, serviceName, access);
            if (svc == IntPtr.Zero)
            {
                int err = Marshal.GetLastWin32Error();
                error = $"Servis '{serviceName}' açılamadı (Win32 {err}).";
                return false;
            }

            if (!ChangeServiceConfigW(
                    svc,
                    SERVICE_NO_CHANGE,
                    unchecked((uint)startType),
                    SERVICE_NO_CHANGE,
                    null, null, IntPtr.Zero, null, null, null, null))
            {
                int err = Marshal.GetLastWin32Error();
                error = $"Servis '{serviceName}' başlangıç türü değiştirilemedi (Win32 {err}).";
                return false;
            }

            if (stopIfRunning && QueryServiceStatus(svc, out var status) && status.dwCurrentState != SERVICE_STOPPED)
            {
                _ = ControlService(svc, SERVICE_CONTROL_STOP, out _);
                var sw = Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < 2500)
                {
                    if (!QueryServiceStatus(svc, out var cur) || cur.dwCurrentState == SERVICE_STOPPED)
                        break;
                    Thread.Sleep(100);
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
        finally
        {
            if (svc != IntPtr.Zero) CloseServiceHandle(svc);
            if (scm != IntPtr.Zero) CloseServiceHandle(scm);
        }
    }

    public static bool TrySetScheduledTaskEnabled(string taskPath, bool enabled, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(taskPath))
        {
            error = "Geçersiz görev yolu.";
            return false;
        }

        try
        {
            string flag = enabled ? "/ENABLE" : "/DISABLE";
            string schtasksPath = System.IO.Path.Combine(Environment.SystemDirectory, "schtasks.exe");
            var psi = new ProcessStartInfo(schtasksPath, $"/Change /TN \"{taskPath}\" {flag}")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var p = Process.Start(psi);
            if (p is null)
            {
                error = "schtasks.exe başlatılamadı.";
                return false;
            }
            string stderr = p.StandardError.ReadToEnd();
            p.WaitForExit(5000);
            if (p.ExitCode != 0)
            {
                error = string.IsNullOrWhiteSpace(stderr) ? $"schtasks çıkış kodu: {p.ExitCode}" : stderr.Trim();
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
