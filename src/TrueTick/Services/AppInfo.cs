using System.Reflection;

namespace TrueTick.Services;

public static class AppInfo
{
    public static string Version { get; } = ResolveVersion();

    public static string DisplayVersion => $"v{Version}";

    public static string FullTitle => $"TrueTick {DisplayVersion}";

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
