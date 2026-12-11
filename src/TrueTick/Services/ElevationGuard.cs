using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.RegularExpressions;

namespace TrueTick.Services;

public sealed record ElevationContext(
    bool IsAdministrator,
    string? ProcessUserSid,
    string? CallerSid,
    string? InteractiveDesktopSid,
    bool IsCrossAccountElevation,
    string? LockReason
)
{
    public static ElevationContext StandardUser(string? processUserSid = null) =>
        new(
            IsAdministrator: false,
            ProcessUserSid: processUserSid,
            CallerSid: null,
            InteractiveDesktopSid: processUserSid,
            IsCrossAccountElevation: false,
            LockReason: null);
}

/// <summary>
/// Farklı kullanıcı hesabıyla yönetici yükseltmesini (Over-the-Shoulder UAC) tespit eder.
/// 1) TrueTick içinden yükseltmede: --elevating --caller-sid &lt;SID&gt; argümanı ile mevcut süreç SID karşılaştırılır.
/// 2) Dışarıdan yükseltmede ("Yönetici olarak çalıştır"): etkileşimli masaüstü oturum sahibi (WTS oturumu) ile süreç SID karşılaştırılır.
/// OpenProcess çağrısı yapmaz.
/// </summary>
public static class ElevationGuard
{
    public const string ElevatingFlag = "--elevating";
    public const string CallerSidFlag = "--caller-sid";

    private const int WTSUserName = 5;
    private const int WTSDomainName = 7;

    private static readonly Regex SidRegex = new(@"^S-1-\d+(?:-\d+)+$", RegexOptions.Compiled);

    private static ElevationContext? _current;

    [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool WTSQuerySessionInformationW(
        IntPtr hServer,
        int sessionId,
        int wtsInfoClass,
        out IntPtr ppBuffer,
        out int pBytesReturned);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr pointer);

    public static ElevationContext Current => _current ??= InitializeFromArgs(Array.Empty<string>());

    public static bool IsValidSidFormat(string? sid) =>
        !string.IsNullOrWhiteSpace(sid) && SidRegex.IsMatch(sid.Trim());

    public static string BuildElevationArguments(string? callerSid)
    {
        if (IsValidSidFormat(callerSid))
            return $"{ElevatingFlag} {CallerSidFlag} {callerSid!.Trim()}";
        return ElevatingFlag;
    }

    public static (bool IsElevating, string? CallerSid) ParseCommandLineArgs(string[]? args)
    {
        if (args is null || args.Length == 0)
            return (false, null);

        bool isElevating = false;
        string? callerSid = null;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i] ?? string.Empty;
            if (string.Equals(arg, ElevatingFlag, StringComparison.OrdinalIgnoreCase))
            {
                isElevating = true;
            }
            else if (string.Equals(arg, CallerSidFlag, StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 < args.Length)
                {
                    string candidate = args[++i];
                    if (IsValidSidFormat(candidate))
                        callerSid = candidate.Trim();
                }
            }
            else if (arg.StartsWith(CallerSidFlag + "=", StringComparison.OrdinalIgnoreCase))
            {
                string candidate = arg[(CallerSidFlag.Length + 1)..];
                if (IsValidSidFormat(candidate))
                    callerSid = candidate.Trim();
            }
        }

        return (isElevating, callerSid);
    }

    public static ElevationContext Evaluate(
        bool isAdministrator,
        string? processUserSid,
        string? callerSid,
        string? interactiveDesktopSid)
    {
        string? normProc = IsValidSidFormat(processUserSid) ? processUserSid!.Trim() : null;
        string? normCaller = IsValidSidFormat(callerSid) ? callerSid!.Trim() : null;
        string? normDesktop = IsValidSidFormat(interactiveDesktopSid) ? interactiveDesktopSid!.Trim() : null;

        if (!isAdministrator)
        {
            return new ElevationContext(
                IsAdministrator: false,
                ProcessUserSid: normProc,
                CallerSid: normCaller,
                InteractiveDesktopSid: normDesktop,
                IsCrossAccountElevation: false,
                LockReason: null);
        }

        // 1. Explicit --elevating --caller-sid handoff takes precedence
        if (normCaller is not null && normProc is not null)
        {
            bool mismatch = !string.Equals(normCaller, normProc, StringComparison.OrdinalIgnoreCase);
            return new ElevationContext(
                IsAdministrator: true,
                ProcessUserSid: normProc,
                CallerSid: normCaller,
                InteractiveDesktopSid: normDesktop,
                IsCrossAccountElevation: mismatch,
                LockReason: mismatch ? Strings.CrossAccountHkcuLockReason : null);
        }

        // 2. External elevation (e.g. Run as administrator): compare interactive desktop session owner with process owner
        if (normDesktop is not null && normProc is not null)
        {
            bool mismatch = !string.Equals(normDesktop, normProc, StringComparison.OrdinalIgnoreCase);
            return new ElevationContext(
                IsAdministrator: true,
                ProcessUserSid: normProc,
                CallerSid: normCaller,
                InteractiveDesktopSid: normDesktop,
                IsCrossAccountElevation: mismatch,
                LockReason: mismatch ? Strings.CrossAccountHkcuLockReason : null);
        }

        return new ElevationContext(
            IsAdministrator: true,
            ProcessUserSid: normProc,
            CallerSid: normCaller,
            InteractiveDesktopSid: normDesktop,
            IsCrossAccountElevation: false,
            LockReason: null);
    }

    public static ElevationContext InitializeFromArgs(string[]? args)
    {
        var (_, callerSid) = ParseCommandLineArgs(args);
        bool isAdmin = OptimizationEngine.IsAdministrator();
        string? processSid = TryGetCurrentProcessUserSid();
        string? desktopSid = isAdmin && string.IsNullOrWhiteSpace(callerSid)
            ? TryGetInteractiveSessionUserSid()
            : null;

        var ctx = Evaluate(isAdmin, processSid, callerSid, desktopSid);
        _current = ctx;
        if (ctx.IsCrossAccountElevation)
        {
            DiagnosticLog.Warn(
                "ElevationGuard.CrossAccount",
                $"Farklı yönetici hesabı algılandı (Caller={ctx.CallerSid ?? "-"}, Desktop={ctx.InteractiveDesktopSid ?? "-"}, Process={ctx.ProcessUserSid ?? "-"}). HKCU modülleri kilitlendi.");
        }
        return ctx;
    }

    public static string? TryGetCurrentProcessUserSid()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            string? sid = identity.User?.Value;
            return IsValidSidFormat(sid) ? sid : null;
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("ElevationGuard.CurrentSid", ex);
            return null;
        }
    }

    /// <summary>
    /// Etkileşimli masaüstü oturum sahibinin kullanıcı adını WTS API ile salt-okunur okur.
    /// OpenProcess kullanmaz.
    /// </summary>
    public static string? TryGetInteractiveSessionUserName()
    {
        try
        {
            int sessionId = Process.GetCurrentProcess().SessionId;
            return QueryWtsString(sessionId, WTSUserName);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Debug("ElevationGuard.InteractiveSessionUserName", ex);
            return null;
        }
    }

    /// <summary>
    /// Etkileşimli masaüstü oturum sahibinin (explorer oturumu) SID bilgisini WTS API ile salt-okunur okur.
    /// OpenProcess kullanmaz.
    /// </summary>
    public static string? TryGetInteractiveSessionUserSid()
    {
        try
        {
            int sessionId = Process.GetCurrentProcess().SessionId;
            string? user = QueryWtsString(sessionId, WTSUserName);
            if (string.IsNullOrWhiteSpace(user))
                return null;

            string? domain = QueryWtsString(sessionId, WTSDomainName);
            NTAccount account = string.IsNullOrWhiteSpace(domain)
                ? new NTAccount(user)
                : new NTAccount(domain, user);

            if (account.Translate(typeof(SecurityIdentifier)) is SecurityIdentifier sid && IsValidSidFormat(sid.Value))
                return sid.Value;
        }
        catch (Exception ex)
        {
            DiagnosticLog.Debug("ElevationGuard.InteractiveSessionSid", ex);
        }
        return null;
    }

    private static string? QueryWtsString(int sessionId, int infoClass)
    {
        IntPtr buffer = IntPtr.Zero;
        try
        {
            if (!WTSQuerySessionInformationW(IntPtr.Zero, sessionId, infoClass, out buffer, out int bytes)
                || buffer == IntPtr.Zero
                || bytes <= 0)
            {
                return null;
            }

            string? value = Marshal.PtrToStringUni(buffer);
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
        finally
        {
            if (buffer != IntPtr.Zero)
                WTSFreeMemory(buffer);
        }
    }
}
