using Microsoft.Win32;

namespace TrueTick.Services;

public enum MsiInterruptState
{
    MsiEnabled,
    LineBased,
    NotConfigured
}

public sealed record MsiDeviceDiagnostic(
    string DeviceName,
    string Category,
    string PnpInstancePath,
    MsiInterruptState MsiState,
    string PriorityLabel,
    int? PriorityDword = null
)
{
    public string CategoryDisplay => LocalizationService.IsEnglish
        ? Category switch
        {
            "Ekran Kartı" => "Graphics",
            "Ağ" => "Network",
            "Ses" => "Audio",
            "Depolama" => "Storage",
            _ => Category
        }
        : Category;

    public string MsiStatusLabel => MsiState switch
    {
        MsiInterruptState.MsiEnabled => Strings.MsiStateEnabled,
        MsiInterruptState.LineBased => Strings.MsiStateLineBased,
        _ => Strings.MsiStateUnknown
    };

    public string PriorityDisplay => PriorityDword.HasValue
        ? MsiModeDiagnosticService.InterpretDevicePriority(PriorityDword)
        : PriorityLabel switch
        {
            "Düşük" or "Low" => Strings.MsiPriorityLow,
            "Normal" => Strings.MsiPriorityNormal,
            "Yüksek" or "High" => Strings.MsiPriorityHigh,
            "Varsayılan" or "Default" => Strings.MsiPriorityDefault,
            _ => PriorityLabel
        };
}

/// <summary>
/// Tamamen SALT-OKUNUR PCIe MSI Mode teşhis okuyucusu (B5).
/// Kayıt defterine ASLA yazmaz; yalnızca GPU, Ağ, Ses, Depolama ve USB denetleyicilerinin
/// MessageSignaledInterruptProperties (MSISupported) durumunu raporlar.
/// </summary>
public static class MsiModeDiagnosticService
{
    private const string PciEnumSubKey = @"SYSTEM\CurrentControlSet\Enum\PCI";

    private static readonly Dictionary<string, string> TrackedClassGuids = new(StringComparer.OrdinalIgnoreCase)
    {
        ["{4d36e968-e325-11ce-bfc1-08002be10318}"] = "Ekran Kartı",
        ["{4d36e972-e325-11ce-bfc1-08002be10318}"] = "Ağ",
        ["{4d36e96c-e325-11ce-bfc1-08002be10318}"] = "Ses",
        ["{4d36e97b-e325-11ce-bfc1-08002be10318}"] = "Depolama",
        ["{36fc9e60-c465-11cf-8056-444553540000}"] = "USB"
    };

    public static MsiInterruptState InterpretMsiSupportedValue(int? msiSupportedDword) =>
        msiSupportedDword switch
        {
            1 => MsiInterruptState.MsiEnabled,
            0 => MsiInterruptState.LineBased,
            _ => MsiInterruptState.NotConfigured
        };

    public static string InterpretDevicePriority(int? priorityDword) =>
        priorityDword switch
        {
            1 => Strings.MsiPriorityLow,
            2 => Strings.MsiPriorityNormal,
            3 => Strings.MsiPriorityHigh,
            _ => Strings.MsiPriorityDefault
        };

    public static string CleanDeviceDisplayName(string? friendlyName, string? deviceDesc, string fallbackId)
    {
        string? raw = !string.IsNullOrWhiteSpace(friendlyName) ? friendlyName : deviceDesc;
        if (string.IsNullOrWhiteSpace(raw))
            return fallbackId;

        int semiIdx = raw.LastIndexOf(';');
        string cleaned = semiIdx >= 0 && semiIdx + 1 < raw.Length
            ? raw[(semiIdx + 1)..].Trim()
            : raw.Trim();

        return string.IsNullOrWhiteSpace(cleaned) ? fallbackId : cleaned;
    }

    public static IReadOnlyList<MsiDeviceDiagnostic> ReadPciMsiDiagnostics()
    {
        var results = new List<MsiDeviceDiagnostic>();
        try
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var pciKey = root.OpenSubKey(PciEnumSubKey, writable: false);
            if (pciKey is null) return results;

            foreach (string devId in pciKey.GetSubKeyNames())
            {
                using var devKey = pciKey.OpenSubKey(devId, writable: false);
                if (devKey is null) continue;

                foreach (string instId in devKey.GetSubKeyNames())
                {
                    try
                    {
                        using var instKey = devKey.OpenSubKey(instId, writable: false);
                        if (instKey is null) continue;

                        string? classGuid = instKey.GetValue("ClassGUID")?.ToString();
                        if (string.IsNullOrWhiteSpace(classGuid) || !TrackedClassGuids.TryGetValue(classGuid, out string? category))
                            continue;

                        // Yalnızca MSI Properties veya Affinity Policy alt anahtarı bulunan gerçek PCIe aygıtlarını oku
                        using var msiKey = instKey.OpenSubKey(@"Device Parameters\Interrupt Management\MessageSignaledInterruptProperties", writable: false);
                        using var affKey = instKey.OpenSubKey(@"Device Parameters\Interrupt Management\Affinity Policy", writable: false);

                        int? msiVal = msiKey?.GetValue("MSISupported") is object mv ? Convert.ToInt32(mv) : null;
                        int? prioVal = affKey?.GetValue("DevicePriority") is object pv ? Convert.ToInt32(pv) : null;

                        if (msiVal is null && prioVal is null)
                            continue;

                        string name = CleanDeviceDisplayName(
                            instKey.GetValue("FriendlyName")?.ToString(),
                            instKey.GetValue("DeviceDesc")?.ToString(),
                            devId);

                        results.Add(new MsiDeviceDiagnostic(
                            DeviceName: name,
                            Category: category,
                            PnpInstancePath: $@"PCI\{devId}\{instId}",
                            MsiState: InterpretMsiSupportedValue(msiVal),
                            PriorityLabel: InterpretDevicePriority(prioVal),
                            PriorityDword: prioVal));
                    }
                    catch (Exception ex)
                    {
                        DiagnosticLog.Debug("MsiModeDiagnosticService.ReadInstance", ex, $@"{devId}\{instId}");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            DiagnosticLog.Warn("MsiModeDiagnosticService.ReadPci", ex);
        }

        return results
            .OrderBy(d => CategoryRank(d.Category))
            .ThenBy(d => d.MsiState == MsiInterruptState.LineBased ? 0 : 1)
            .ThenBy(d => d.DeviceName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static int CategoryRank(string category) => category switch
    {
        "Ekran Kartı" => 0,
        "Ağ" => 1,
        "Ses" => 2,
        "Depolama" => 3,
        "USB" => 4,
        _ => 5
    };
}
