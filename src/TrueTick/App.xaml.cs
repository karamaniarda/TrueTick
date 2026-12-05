using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace TrueTick;

public partial class App : Application
{
    public bool IsDarkTheme { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        base.OnStartup(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        string logPath = WriteCrashLog("UI Thread", e.Exception);
        e.Handled = true;
        try
        {
            MessageBox.Show(
                $"Beklenmedik bir hata oluştu.\n\nHata ayrıntısı kaydedildi:\n{logPath}",
                "TrueTick — Hata",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        catch
        {
        }
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        var ex = e.ExceptionObject as Exception ?? new Exception(e.ExceptionObject?.ToString() ?? "Bilinmeyen hata");
        string logPath = WriteCrashLog("AppDomain", ex);
        try
        {
            MessageBox.Show(
                $"Kritik bir uygulama hatası oluştu.\n\nHata ayrıntısı kaydedildi:\n{logPath}",
                "TrueTick — Hata",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        catch
        {
        }
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        WriteCrashLog("TaskScheduler", e.Exception);
        e.SetObserved();
    }

    private static string WriteCrashLog(string source, Exception ex)
    {
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string dir = Path.Combine(localApp, "TrueTick");
        string logPath = Path.Combine(dir, "crash.log");

        try
        {
            Directory.CreateDirectory(dir);
            var sb = new StringBuilder();
            sb.AppendLine($"=== [{DateTime.Now:yyyy-MM-dd HH:mm:ss}] TrueTick v1.0.0-beta ({source}) ===");
            sb.AppendLine($"{ex.GetType().FullName}: {ex.Message}");
            sb.AppendLine(ex.StackTrace ?? "(Yığın izi yok)");
            if (ex.InnerException is not null)
            {
                sb.AppendLine($"--- Inner: {ex.InnerException.GetType().FullName}: {ex.InnerException.Message}");
                sb.AppendLine(ex.InnerException.StackTrace ?? string.Empty);
            }
            sb.AppendLine();
            File.AppendAllText(logPath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch
        {
        }

        return logPath;
    }

    public void ApplyTheme(bool dark)
    {
        IsDarkTheme = dark;
        var res = Resources;

        if (!dark)
        {
            SetBrush(res, "BgBase", "#F3F3F3");
            SetBrush(res, "BgSidebar", "#F3F3F3");
            SetBrush(res, "BgSurface", "#FBFBFB");
            SetBrush(res, "BgSurfaceSubtle", "#F5F5F5");
            SetBrush(res, "BgHover", "#EAEAEA");
            SetBrush(res, "BgPressed", "#E0E0E0");
            SetBrush(res, "BorderSubtle", "#E5E5E5");
            SetBrush(res, "BorderStrong", "#D1D1D1");

            SetBrush(res, "AccentBrush", "#088756");
            SetBrush(res, "AccentHoverBrush", "#066E46");
            SetBrush(res, "AccentPressedBrush", "#055838");
            SetBrush(res, "AccentFgBrush", "#FFFFFF");
            SetBrush(res, "AccentSubtleBg", "#E3F7EE");

            SetBrush(res, "TextPrimary", "#1A1A1A");
            SetBrush(res, "TextSecondary", "#5D5D5D");
            SetBrush(res, "TextMuted", "#767676");

            SetBrush(res, "StatusOkFg", "#0F7B0F");
            SetBrush(res, "StatusOkBg", "#DFF6DD");
            SetBrush(res, "StatusWarnFg", "#9D5D00");
            SetBrush(res, "StatusWarnBg", "#FFF4CE");
            SetBrush(res, "StatusErrFg", "#C42B1C");
            SetBrush(res, "StatusErrBg", "#FDE7E9");
            SetBrush(res, "StatusNeutralFg", "#666666");
            SetBrush(res, "StatusNeutralBg", "#ECECEC");

            SetBrush(res, "ToastBg", "#242424");
            SetBrush(res, "ToastFg", "#F5F5F5");
            SetBrush(res, "ToastBorder", "#3D3D3D");
        }
        else
        {
            SetBrush(res, "BgBase", "#202020");
            SetBrush(res, "BgSidebar", "#202020");
            SetBrush(res, "BgSurface", "#2B2B2B");
            SetBrush(res, "BgSurfaceSubtle", "#252525");
            SetBrush(res, "BgHover", "#353535");
            SetBrush(res, "BgPressed", "#3E3E3E");
            SetBrush(res, "BorderSubtle", "#3A3A3A");
            SetBrush(res, "BorderStrong", "#4A4A4A");

            SetBrush(res, "AccentBrush", "#10E593");
            SetBrush(res, "AccentHoverBrush", "#0DC980");
            SetBrush(res, "AccentPressedBrush", "#0AB06F");
            SetBrush(res, "AccentFgBrush", "#0D1014");
            SetBrush(res, "AccentSubtleBg", "#132B22");

            SetBrush(res, "TextPrimary", "#FFFFFF");
            SetBrush(res, "TextSecondary", "#C5C5C5");
            SetBrush(res, "TextMuted", "#9A9A9A");

            SetBrush(res, "StatusOkFg", "#6CCB5F");
            SetBrush(res, "StatusOkBg", "#1B331B");
            SetBrush(res, "StatusWarnFg", "#FCE100");
            SetBrush(res, "StatusWarnBg", "#3A3214");
            SetBrush(res, "StatusErrFg", "#FF99A4");
            SetBrush(res, "StatusErrBg", "#3E1E22");
            SetBrush(res, "StatusNeutralFg", "#A6A6A6");
            SetBrush(res, "StatusNeutralBg", "#333333");

            SetBrush(res, "ToastBg", "#333333");
            SetBrush(res, "ToastFg", "#FFFFFF");
            SetBrush(res, "ToastBorder", "#4D4D4D");
        }
    }

    private static void SetBrush(ResourceDictionary res, string key, string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        res[key] = brush;
    }
}
