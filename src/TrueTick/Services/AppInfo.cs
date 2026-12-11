using System.Reflection;

namespace TrueTick.Services;

public static class AppInfo
{
    public static string Version { get; } = ResolveVersion();

    public static string DisplayVersion => $"v{Version}";

    public static string ShortDisplayVersion => FormatShortDisplayVersion(Version);

    public static string FullTitle => $"TrueTick {DisplayVersion}";

    internal static string FormatShortDisplayVersion(string? raw)
    {
        string clean = StripBuildMetadata(raw).TrimStart('v', 'V');
        if (string.IsNullOrWhiteSpace(clean))
            return "v0.0";

        // Prerelease sürümlerde (ör. 1.2.0-dev) sondaki .0 gizlenmez.
        if (clean.Contains('-'))
            return $"v{clean}";

        string[] parts = clean.Split('.');
        if (parts.Length == 3
            && int.TryParse(parts[0], out _)
            && int.TryParse(parts[1], out _)
            && int.TryParse(parts[2], out int patch)
            && patch == 0)
        {
            return $"v{parts[0]}.{parts[1]}";
        }

        return $"v{clean}";
    }

    internal static string StripBuildMetadata(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "0.0.0";

        int plusIdx = raw.IndexOf('+');
        return (plusIdx >= 0 ? raw[..plusIdx] : raw).Trim();
    }

    private static string ResolveVersion()
    {
        var asm = typeof(AppInfo).Assembly;
        string? info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
            return StripBuildMetadata(info);

        var ver = asm.GetName().Version;
        return ver is not null ? $"{ver.Major}.{ver.Minor}.{ver.Build}" : "0.0.0";
    }
}
