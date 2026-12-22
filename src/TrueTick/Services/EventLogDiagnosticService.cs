using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Xml.Linq;

namespace TrueTick.Services;

public enum SystemEventCategory
{
    Whea,
    GpuTdr,
    KernelPower41,
    BugCheck
}

public sealed record SystemEventRecord(
    DateTime TimeCreated,
    SystemEventCategory Category,
    string Source,
    int EventId,
    string LevelLabel,
    string Summary
);

public sealed record DriverAgeRecord(
    string DeviceRole,
    string DeviceName,
    string DriverVersion,
    DateTime? DriverDate,
    int? AgeDays,
    bool IsOld
);

public sealed record EventAndDriverDiagnosticReport(
    DateTime ScannedAt,
    int LookbackDays,
    IReadOnlyList<SystemEventRecord> Events,
    int WheaCount,
    int GpuTdrCount,
    int KernelPower41Count,
    int BugCheckCount,
    int MinidumpCount,
    DateTime? LatestMinidumpTime,
    bool MinidumpAccessDenied,
    IReadOnlyList<DriverAgeRecord> Drivers,
    IReadOnlyList<string> ConflictingSuites,
    bool EventLogAccessDenied = false
)
{
    public int TotalCriticalEventCount => WheaCount + GpuTdrCount + KernelPower41Count + BugCheckCount;
}

/// <summary>
/// On-demand, read-only, 100% offline Windows System Event Log & Driver Age diagnostic service.
/// Never runs during startup InspectAll; uses native wevtapi.dll (zero NuGet dependencies).
/// Raw event XML is never returned to UI or reports; all text is privacy-sanitized.
/// </summary>
public static class EventLogDiagnosticService
{
    public const int DefaultLookbackDays = 30;
    public const int DefaultMaxEvents = 150;
    public const int OldDriverThresholdDays = 180;

    private const uint EvtQueryChannelPath = 0x1;
    private const uint EvtQueryReverseDirection = 0x200;
    private const uint EvtRenderEventXml = 1;
    private const int ErrorInsufficientBuffer = 122;
    private const int ErrorNoMoreItems = 259;

    [DllImport("wevtapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr EvtQuery(
        IntPtr session,
        string path,
        string? query,
        uint flags);

    [DllImport("wevtapi.dll", SetLastError = true)]
    private static extern bool EvtNext(
        IntPtr resultSet,
        int eventArraySize,
        [Out] IntPtr[] eventArray,
        uint timeout,
        uint flags,
        out int returned);

    [DllImport("wevtapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool EvtRender(
        IntPtr context,
        IntPtr fragment,
        uint flags,
        int bufferSize,
        IntPtr buffer,
        out int bufferUsed,
        out int propertyCount);

    [DllImport("wevtapi.dll", SetLastError = true)]
    private static extern bool EvtClose(IntPtr handle);

    internal static string BuildSystemEventsXPath(int lookbackDays = DefaultLookbackDays)
    {
        int days = Math.Clamp(lookbackDays, 1, 90);
        long ms = (long)days * 24L * 60L * 60L * 1000L;
        return $"*[System[(TimeCreated[timediff(@SystemTime) <= {ms}]) and (" +
               "Provider[@Name='Microsoft-Windows-WHEA-Logger'] or " +
               "(Provider[@Name='Display'] and EventID=4101) or " +
               "Provider[@Name='nvlddmkm'] or " +
               "Provider[@Name='amdkmdag'] or " +
               "(Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41) or " +
               "((Provider[@Name='Microsoft-Windows-WER-SystemErrorReporting'] or Provider[@Name='BugCheck']) and EventID=1001)" +
               ")]]";
    }

    public static Task<EventAndDriverDiagnosticReport> ScanAsync(
        HardwareSnapshot? hw,
        int lookbackDays = DefaultLookbackDays,
        int maxEvents = DefaultMaxEvents,
        CancellationToken cancellationToken = default)
        => Task.Run(() => Scan(hw, lookbackDays, maxEvents, cancellationToken), cancellationToken);

    public static EventAndDriverDiagnosticReport Scan(
        HardwareSnapshot? hw,
        int lookbackDays = DefaultLookbackDays,
        int maxEvents = DefaultMaxEvents,
        CancellationToken cancellationToken = default)
    {
        int days = Math.Clamp(lookbackDays, 1, 90);
        int cap = Math.Clamp(maxEvents, 1, 300);

        var (events, logDenied) = ReadSystemEventsNative(days, cap, cancellationToken);
        var (dumpCount, latestDump, dumpDenied) = ReadMinidumpSummary(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Minidump"));
        var drivers = BuildDriverAgeList(hw, DateTime.Now);
        var suites = BuildConflictingSuitesSummary(hw);

        return BuildReportFromData(
            events,
            drivers,
            suites,
            dumpCount,
            latestDump,
            dumpDenied,
            logDenied,
            days);
    }

    internal static EventAndDriverDiagnosticReport BuildReportFromData(
        IReadOnlyList<SystemEventRecord> events,
        IReadOnlyList<DriverAgeRecord> drivers,
        IReadOnlyList<string> conflictingSuites,
        int minidumpCount,
        DateTime? latestMinidumpTime,
        bool minidumpAccessDenied,
        bool eventLogAccessDenied,
        int lookbackDays = DefaultLookbackDays,
        DateTime? scannedAt = null)
    {
        var ordered = (events ?? Array.Empty<SystemEventRecord>())
            .OrderByDescending(e => e.TimeCreated)
            .ToList();

        return new EventAndDriverDiagnosticReport(
            ScannedAt: scannedAt ?? DateTime.Now,
            LookbackDays: lookbackDays,
            Events: ordered,
            WheaCount: ordered.Count(e => e.Category == SystemEventCategory.Whea),
            GpuTdrCount: ordered.Count(e => e.Category == SystemEventCategory.GpuTdr),
            KernelPower41Count: ordered.Count(e => e.Category == SystemEventCategory.KernelPower41),
            BugCheckCount: ordered.Count(e => e.Category == SystemEventCategory.BugCheck),
            MinidumpCount: Math.Max(0, minidumpCount),
            LatestMinidumpTime: latestMinidumpTime,
            MinidumpAccessDenied: minidumpAccessDenied,
            Drivers: drivers ?? Array.Empty<DriverAgeRecord>(),
            ConflictingSuites: conflictingSuites ?? Array.Empty<string>(),
            EventLogAccessDenied: eventLogAccessDenied);
    }

    internal static SystemEventRecord? ParseEventXml(string? xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
            return null;

        try
        {
            var doc = XDocument.Parse(xml, LoadOptions.None);
            var root = doc.Root;
            if (root is null) return null;

            XNamespace ns = root.Name.Namespace;
            var sys = root.Element(ns + "System");
            if (sys is null) return null;

            string provider = sys.Element(ns + "Provider")?.Attribute("Name")?.Value?.Trim() ?? string.Empty;
            int eventId = int.TryParse(sys.Element(ns + "EventID")?.Value?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedId)
                ? parsedId
                : 0;
            int level = int.TryParse(sys.Element(ns + "Level")?.Value?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedLvl)
                ? parsedLvl
                : 4;

            var category = ClassifyEvent(provider, eventId);
            if (!category.HasValue)
                return null;

            string? timeAttr = sys.Element(ns + "TimeCreated")?.Attribute("SystemTime")?.Value;
            DateTime timeCreated = DateTime.TryParse(timeAttr, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt)
                ? dt.ToLocalTime()
                : DateTime.Now;

            var dataParts = new List<string>();
            var eventData = root.Element(ns + "EventData");
            if (eventData is not null)
            {
                foreach (var d in eventData.Elements(ns + "Data"))
                {
                    string val = (d.Value ?? string.Empty).Trim();
                    if (string.IsNullOrWhiteSpace(val) || val.Length > 120)
                        continue;
                    string? name = d.Attribute("Name")?.Value?.Trim();
                    if (!string.IsNullOrWhiteSpace(name)
                        && (name.Contains("Bugcheck", StringComparison.OrdinalIgnoreCase)
                            || name.Contains("ErrorSource", StringComparison.OrdinalIgnoreCase)
                            || name.Contains("Driver", StringComparison.OrdinalIgnoreCase)
                            || name.Equals("param1", StringComparison.OrdinalIgnoreCase)))
                    {
                        dataParts.Add(val);
                    }
                    if (dataParts.Count >= 2)
                        break;
                }
            }

            string rawSummary = BuildSafeEventSummary(category.Value, provider, eventId, dataParts);
            string sanitized = OptimizationEngine.SanitizeReportPrivacy(rawSummary);

            return new SystemEventRecord(
                TimeCreated: timeCreated,
                Category: category.Value,
                Source: provider,
                EventId: eventId,
                LevelLabel: MapLevelLabel(level),
                Summary: sanitized);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Debug("EventLogDiagnosticService.ParseXml", ex);
            return null;
        }
    }

    internal static SystemEventCategory? ClassifyEvent(string? provider, int eventId)
    {
        if (string.IsNullOrWhiteSpace(provider))
            return null;

        if (string.Equals(provider, "Microsoft-Windows-WHEA-Logger", StringComparison.OrdinalIgnoreCase))
            return SystemEventCategory.Whea;

        if ((string.Equals(provider, "Display", StringComparison.OrdinalIgnoreCase) && eventId == 4101)
            || string.Equals(provider, "nvlddmkm", StringComparison.OrdinalIgnoreCase)
            || string.Equals(provider, "amdkmdag", StringComparison.OrdinalIgnoreCase))
            return SystemEventCategory.GpuTdr;

        if (string.Equals(provider, "Microsoft-Windows-Kernel-Power", StringComparison.OrdinalIgnoreCase) && eventId == 41)
            return SystemEventCategory.KernelPower41;

        if ((string.Equals(provider, "Microsoft-Windows-WER-SystemErrorReporting", StringComparison.OrdinalIgnoreCase)
             || string.Equals(provider, "BugCheck", StringComparison.OrdinalIgnoreCase))
            && eventId == 1001)
            return SystemEventCategory.BugCheck;

        return null;
    }

    private static string MapLevelLabel(int level) => level switch
    {
        1 => LocalizationService.IsEnglish ? "Critical" : "Kritik",
        2 => LocalizationService.IsEnglish ? "Error" : "Hata",
        3 => LocalizationService.IsEnglish ? "Warning" : "Uyarı",
        _ => LocalizationService.IsEnglish ? "Info" : "Bilgi"
    };

    private static string BuildSafeEventSummary(
        SystemEventCategory category,
        string provider,
        int eventId,
        IReadOnlyList<string> dataParts)
    {
        bool en = LocalizationService.IsEnglish;
        string suffix = dataParts.Count > 0 ? $" ({string.Join(" • ", dataParts)})" : string.Empty;

        return category switch
        {
            SystemEventCategory.Whea => en
                ? $"Hardware error logged (WHEA Event {eventId}){suffix}"
                : $"Donanım hatası günlüğü (WHEA Olay {eventId}){suffix}",
            SystemEventCategory.GpuTdr => en
                ? $"Display driver reset / TDR ({provider}, Event {eventId}){suffix}"
                : $"Ekran sürücüsü sıfırlama / TDR ({provider}, Olay {eventId}){suffix}",
            SystemEventCategory.KernelPower41 => en
                ? "Unexpected power loss or hard reboot (Kernel-Power 41)"
                : "Beklenmeyen güç kesintisi veya ani yeniden başlatma (Kernel-Power 41)",
            SystemEventCategory.BugCheck => en
                ? $"System bugcheck / BSOD recorded (Event 1001){suffix}"
                : $"Sistem çökmesi / mavi ekran kaydı (Olay 1001){suffix}",
            _ => $"{provider} ({eventId}){suffix}"
        };
    }

    private static (List<SystemEventRecord> Events, bool AccessDenied) ReadSystemEventsNative(
        int lookbackDays,
        int maxEvents,
        CancellationToken cancellationToken)
    {
        var results = new List<SystemEventRecord>();
        IntPtr queryHandle = IntPtr.Zero;

        try
        {
            string xpath = BuildSystemEventsXPath(lookbackDays);
            queryHandle = EvtQuery(IntPtr.Zero, "System", xpath, EvtQueryChannelPath | EvtQueryReverseDirection);
            if (queryHandle == IntPtr.Zero)
            {
                int err = Marshal.GetLastWin32Error();
                bool denied = err == 5; // ERROR_ACCESS_DENIED
                return (results, denied);
            }

            const int batchSize = 16;
            var handles = new IntPtr[batchSize];

            while (results.Count < maxEvents && !cancellationToken.IsCancellationRequested)
            {
                if (!EvtNext(queryHandle, batchSize, handles, 2000, 0, out int returned))
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err == ErrorNoMoreItems)
                        break;
                    break;
                }

                if (returned <= 0)
                    break;

                try
                {
                    for (int i = 0; i < returned && results.Count < maxEvents; i++)
                    {
                        if (handles[i] == IntPtr.Zero) continue;
                        string? xml = RenderEventXml(handles[i]);
                        var parsed = ParseEventXml(xml);
                        if (parsed is not null)
                            results.Add(parsed);
                    }
                }
                finally
                {
                    for (int i = 0; i < returned; i++)
                    {
                        if (handles[i] != IntPtr.Zero)
                        {
                            _ = EvtClose(handles[i]);
                            handles[i] = IntPtr.Zero;
                        }
                    }
                }
            }

            return (results, false);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("EventLogDiagnosticService.ReadNative", ex);
            return (results, false);
        }
        finally
        {
            if (queryHandle != IntPtr.Zero)
                _ = EvtClose(queryHandle);
        }
    }

    private static string? RenderEventXml(IntPtr eventHandle)
    {
        _ = EvtRender(IntPtr.Zero, eventHandle, EvtRenderEventXml, 0, IntPtr.Zero, out int bufUsed, out _);
        int err = Marshal.GetLastWin32Error();
        if (err != ErrorInsufficientBuffer || bufUsed <= 0 || bufUsed > 128 * 1024)
            return null;

        IntPtr buffer = Marshal.AllocHGlobal(bufUsed);
        try
        {
            if (!EvtRender(IntPtr.Zero, eventHandle, EvtRenderEventXml, bufUsed, buffer, out _, out _))
                return null;
            return Marshal.PtrToStringUni(buffer);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    internal static (int Count, DateTime? LatestTime, bool AccessDenied) ReadMinidumpSummary(string minidumpDir)
    {
        if (string.IsNullOrWhiteSpace(minidumpDir) || !Directory.Exists(minidumpDir))
            return (0, null, false);

        try
        {
            int count = 0;
            DateTime? latest = null;
            foreach (string file in Directory.EnumerateFiles(minidumpDir, "*.dmp"))
            {
                count++;
                try
                {
                    DateTime wt = File.GetLastWriteTime(file);
                    if (!latest.HasValue || wt > latest.Value)
                        latest = wt;
                }
                catch { }
            }
            return (count, latest, false);
        }
        catch (UnauthorizedAccessException)
        {
            return (0, null, true);
        }
        catch
        {
            return (0, null, false);
        }
    }

    internal static IReadOnlyList<DriverAgeRecord> BuildDriverAgeList(HardwareSnapshot? hw, DateTime referenceDate)
    {
        var list = new List<DriverAgeRecord>();
        if (hw is null)
            return list;

        bool en = LocalizationService.IsEnglish;

        foreach (var gpu in hw.GpuDevices)
        {
            var dt = TryParseDriverDate(gpu.DriverDate);
            int? age = dt.HasValue ? Math.Max(0, (int)(referenceDate.Date - dt.Value.Date).TotalDays) : null;
            list.Add(new DriverAgeRecord(
                DeviceRole: en ? "GPU" : "Ekran Kartı",
                DeviceName: gpu.Name,
                DriverVersion: string.IsNullOrWhiteSpace(gpu.DriverVersion) ? "—" : gpu.DriverVersion,
                DriverDate: dt,
                AgeDays: age,
                IsOld: age.HasValue && age.Value >= OldDriverThresholdDays));
        }

        if (hw.Network.IsConnected && !string.IsNullOrWhiteSpace(hw.Network.AdapterName))
        {
            var dt = TryParseDriverDate(hw.Network.DriverDate);
            int? age = dt.HasValue ? Math.Max(0, (int)(referenceDate.Date - dt.Value.Date).TotalDays) : null;
            list.Add(new DriverAgeRecord(
                DeviceRole: en ? "Network" : "Ağ",
                DeviceName: hw.Network.AdapterName,
                DriverVersion: string.IsNullOrWhiteSpace(hw.Network.DriverVersion) ? "—" : hw.Network.DriverVersion,
                DriverDate: dt,
                AgeDays: age,
                IsOld: age.HasValue && age.Value >= OldDriverThresholdDays * 2));
        }

        if (hw.AudioDriver is { } audio && !string.IsNullOrWhiteSpace(audio.DeviceName))
        {
            var dt = TryParseDriverDate(audio.DriverDate);
            int? age = dt.HasValue ? Math.Max(0, (int)(referenceDate.Date - dt.Value.Date).TotalDays) : null;
            list.Add(new DriverAgeRecord(
                DeviceRole: en ? "Audio" : "Ses",
                DeviceName: audio.DeviceName,
                DriverVersion: string.IsNullOrWhiteSpace(audio.DriverVersion) ? "—" : audio.DriverVersion,
                DriverDate: dt,
                AgeDays: age,
                IsOld: age.HasValue && age.Value >= OldDriverThresholdDays * 2));
        }

        return list;
    }

    internal static IReadOnlyList<string> BuildConflictingSuitesSummary(HardwareSnapshot? hw)
    {
        if (hw is null)
            return Array.Empty<string>();

        var combined = new List<string>();
        foreach (string s in hw.OemSuites)
            combined.Add($"OEM: {s}");
        foreach (string s in hw.AudioSuites)
            combined.Add(LocalizationService.IsEnglish ? $"Audio: {s}" : $"Ses: {s}");
        return combined;
    }

    internal static DateTime? TryParseDriverDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        string s = raw.Trim();
        string[] formats =
        {
            "M-d-yyyy", "MM-dd-yyyy", "yyyy-MM-dd", "dd.MM.yyyy", "d.M.yyyy", "M/d/yyyy", "MM/dd/yyyy", "yyyy/MM/dd"
        };
        if (DateTime.TryParseExact(s, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return dt;

        if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
            return dt;

        return null;
    }
}
