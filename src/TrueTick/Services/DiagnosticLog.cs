using System.IO;
using System.Text;

namespace TrueTick.Services;

public static class DiagnosticLog
{
    private const long MaxFileBytes = 512 * 1024; // 512 KB per file, 1 rotated archive max
    private static readonly object Sync = new();

    /// <summary>
    /// Test-only directory override so unit tests stay isolated from %LOCALAPPDATA%\TrueTick.
    /// </summary>
    internal static string? OverrideDirectory { get; set; }

    public static string LogsDirectory =>
        !string.IsNullOrWhiteSpace(OverrideDirectory)
            ? OverrideDirectory
            : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TrueTick",
                "logs");

    public static string CurrentLogPath => Path.Combine(LogsDirectory, "truetick.log");

    public static void Debug(string area, Exception ex, string? detail = null)
        => Write("DEBUG", area, FormatException(ex, detail));

    public static void Warn(string area, Exception ex, string? detail = null)
        => Write("WARN", area, FormatException(ex, detail));

    public static void Warn(string area, string message)
        => Write("WARN", area, message);

    public static void Error(string area, Exception ex, string? detail = null)
        => Write("ERROR", area, FormatException(ex, detail));

    private static string FormatException(Exception ex, string? detail)
    {
        string prefix = string.IsNullOrWhiteSpace(detail) ? string.Empty : $"{detail} — ";
        return $"{prefix}{ex.GetType().Name}: {ex.Message}";
    }

    private static void Write(string level, string area, string message)
    {
        try
        {
            lock (Sync)
            {
                string dir = LogsDirectory;
                Directory.CreateDirectory(dir);
                string logPath = Path.Combine(dir, "truetick.log");

                RotateIfNeeded(logPath);

                string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] [{area}] {message}{Environment.NewLine}";
                File.AppendAllText(logPath, line, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }
        }
        catch
        {
            // Logger itself must never crash backup/restore or UI flows.
        }
    }

    private static void RotateIfNeeded(string logPath)
    {
        if (!File.Exists(logPath))
            return;

        var info = new FileInfo(logPath);
        if (info.Length < MaxFileBytes)
            return;

        string archivePath = logPath + ".1";
        if (File.Exists(archivePath))
            File.Delete(archivePath);
        File.Move(logPath, archivePath, overwrite: true);
    }
}
