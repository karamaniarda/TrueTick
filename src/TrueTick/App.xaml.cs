using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using TrueTick.Services;

namespace TrueTick;

public partial class App : Application
{
    private const int ATTACH_PARENT_PROCESS = -1;
    private const int SW_SHOW = 5;
    private const int SW_RESTORE = 9;
    private const string SingleInstanceMutexName = @"Local\TrueTick_SingleInstance_v1";

    private Mutex? _singleInstanceMutex;
    private bool _ownsSingleInstanceMutex;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int dwProcessId);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        base.OnStartup(e);

        var (isElevating, _) = ElevationGuard.ParseCommandLineArgs(e.Args);
        _ = ElevationGuard.InitializeFromArgs(e.Args);
        _ = LocalizationService.InitializeFromDisk();

        if (e.Args is not null && e.Args.Length > 0 && TryHandleCli(e.Args, out int exitCode))
        {
            Shutdown(exitCode);
            return;
        }

        if (!TryAcquireSingleInstanceMutex(isElevating))
        {
            BringExistingInstanceToFront();
            Shutdown(0);
            return;
        }

        ShutdownMode = ShutdownMode.OnMainWindowClose;
        var win = new MainWindow();
        MainWindow = win;
        win.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ReleaseSingleInstanceMutex();
        base.OnExit(e);
    }

    private bool TryAcquireSingleInstanceMutex(bool isElevating)
    {
        try
        {
            var mutex = new Mutex(initiallyOwned: false, SingleInstanceMutexName);
            bool acquired;
            try
            {
                acquired = mutex.WaitOne(isElevating ? 3000 : 0, exitContext: false);
            }
            catch (AbandonedMutexException)
            {
                acquired = true;
            }

            if (acquired)
            {
                _singleInstanceMutex = mutex;
                _ownsSingleInstanceMutex = true;
                return true;
            }

            mutex.Dispose();
            return false;
        }
        catch
        {
            return true;
        }
    }

    private void ReleaseSingleInstanceMutex()
    {
        var mutex = _singleInstanceMutex;
        _singleInstanceMutex = null;
        bool owns = _ownsSingleInstanceMutex;
        _ownsSingleInstanceMutex = false;

        if (mutex is null) return;
        try
        {
            if (owns) mutex.ReleaseMutex();
        }
        catch { }
        finally
        {
            try { mutex.Dispose(); } catch { }
        }
    }

    private static void BringExistingInstanceToFront()
    {
        try
        {
            using var current = Process.GetCurrentProcess();
            foreach (var proc in Process.GetProcessesByName(current.ProcessName))
            {
                try
                {
                    if (proc.Id == current.Id) continue;
                    IntPtr hWnd = proc.MainWindowHandle;
                    if (hWnd == IntPtr.Zero) continue;
                    ShowWindow(hWnd, IsIconic(hWnd) ? SW_RESTORE : SW_SHOW);
                    SetForegroundWindow(hWnd);
                    break;
                }
                catch { }
                finally
                {
                    proc.Dispose();
                }
            }
        }
        catch { }
    }

    internal enum CliMode
    {
        Gui,
        ExportReport,
        ApplyProfile,
        Error
    }

    internal sealed record CliParseResult(
        CliMode Mode,
        string? FilePath = null,
        int ExitCode = 0,
        string? ErrorMessage = null);

    private static string CliText(string tr, string en) => LocalizationService.IsEnglish ? en : tr;

    private static string CliUsageText => CliText(
        "Kullanım: --export-report <dosya.md|dosya.txt> | --apply-profile <profil.truetick.json>",
        "Usage: --export-report <file.md|file.txt> | --apply-profile <profile.truetick.json>");

    internal static CliParseResult TryParseCliArguments(string[]? args)
    {
        if (args is null || args.Length == 0)
            return new CliParseResult(CliMode.Gui);

        string? exportReportPath = null;
        string? applyProfilePath = null;
        bool hasExportFlag = false;
        bool hasApplyFlag = false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i] ?? string.Empty;
            if (string.IsNullOrWhiteSpace(arg))
                continue;

            if (string.Equals(arg, "--elevating", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.Equals(arg, "--caller-sid", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1].StartsWith("-", StringComparison.Ordinal))
                {
                    return new CliParseResult(
                        CliMode.Error,
                        ExitCode: 2,
                        ErrorMessage: CliText(
                            $"[TrueTick] Hata: --caller-sid için değer belirtilmedi. {CliUsageText}",
                            $"[TrueTick] Error: missing value for --caller-sid. {CliUsageText}"));
                }
                i++;
                continue;
            }

            if (string.Equals(arg, "--export-report", StringComparison.OrdinalIgnoreCase))
            {
                if (hasExportFlag)
                {
                    return new CliParseResult(
                        CliMode.Error,
                        ExitCode: 2,
                        ErrorMessage: CliText(
                            $"[TrueTick] Hata: --export-report birden fazla kez belirtilemez. {CliUsageText}",
                            $"[TrueTick] Error: --export-report cannot be specified multiple times. {CliUsageText}"));
                }
                hasExportFlag = true;
                if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1].StartsWith("-", StringComparison.Ordinal))
                {
                    return new CliParseResult(
                        CliMode.Error,
                        ExitCode: 2,
                        ErrorMessage: CliText(
                            $"[TrueTick] Hata: --export-report için çıktı dosya yolu belirtilmedi. {CliUsageText}",
                            $"[TrueTick] Error: missing output file path for --export-report. {CliUsageText}"));
                }
                exportReportPath = args[++i].Trim();
                continue;
            }

            if (string.Equals(arg, "--apply-profile", StringComparison.OrdinalIgnoreCase))
            {
                if (hasApplyFlag)
                {
                    return new CliParseResult(
                        CliMode.Error,
                        ExitCode: 2,
                        ErrorMessage: CliText(
                            $"[TrueTick] Hata: --apply-profile birden fazla kez belirtilemez. {CliUsageText}",
                            $"[TrueTick] Error: --apply-profile cannot be specified multiple times. {CliUsageText}"));
                }
                hasApplyFlag = true;
                if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1].StartsWith("-", StringComparison.Ordinal))
                {
                    return new CliParseResult(
                        CliMode.Error,
                        ExitCode: 2,
                        ErrorMessage: CliText(
                            $"[TrueTick] Hata: --apply-profile için profil dosya yolu belirtilmedi. {CliUsageText}",
                            $"[TrueTick] Error: missing profile file path for --apply-profile. {CliUsageText}"));
                }
                applyProfilePath = args[++i].Trim();
                continue;
            }

            return new CliParseResult(
                CliMode.Error,
                ExitCode: 2,
                ErrorMessage: CliText(
                    $"[TrueTick] Hata: Tanınmayan CLI argümanı '{arg}'. {CliUsageText}",
                    $"[TrueTick] Error: Unrecognized CLI argument '{arg}'. {CliUsageText}"));
        }

        if (hasExportFlag && hasApplyFlag)
        {
            return new CliParseResult(
                CliMode.Error,
                ExitCode: 2,
                ErrorMessage: CliText(
                    $"[TrueTick] Hata: --export-report ve --apply-profile birlikte kullanılamaz. {CliUsageText}",
                    $"[TrueTick] Error: --export-report and --apply-profile cannot be combined. {CliUsageText}"));
        }

        if (hasExportFlag)
            return new CliParseResult(CliMode.ExportReport, FilePath: exportReportPath);

        if (hasApplyFlag)
            return new CliParseResult(CliMode.ApplyProfile, FilePath: applyProfilePath);

        return new CliParseResult(CliMode.Gui);
    }

    private static bool TryHandleCli(string[] args, out int exitCode)
    {
        exitCode = 0;

        var parsed = TryParseCliArguments(args);
        if (parsed.Mode == CliMode.Gui)
            return false;

        try { _ = AttachConsole(ATTACH_PARENT_PROCESS); } catch { }

        if (parsed.Mode == CliMode.Error)
        {
            Console.Error.WriteLine(parsed.ErrorMessage ?? CliUsageText);
            exitCode = parsed.ExitCode != 0 ? parsed.ExitCode : 2;
            return true;
        }

        try
        {
            var backupManager = new BackupManager();
            var engine = new OptimizationEngine(backupManager);

            if (parsed.Mode == CliMode.ExportReport && !string.IsNullOrWhiteSpace(parsed.FilePath))
            {
                var hw = HardwareProbe.Probe();
                var modules = engine.InspectAll(hw);
                string fullPath = Path.GetFullPath(parsed.FilePath);
                bool isPlainText = string.Equals(Path.GetExtension(fullPath), ".txt", StringComparison.OrdinalIgnoreCase);
                string content = isPlainText
                    ? engine.BuildDiagnosticPlainTextReport(hw, modules)
                    : engine.BuildDiagnosticMarkdownReport(hw, modules);

                string? dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(fullPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

                Console.WriteLine(CliText(
                    $"[TrueTick] Teşhis raporu dışa aktarıldı: {fullPath}",
                    $"[TrueTick] Diagnostic report exported: {fullPath}"));
                exitCode = 0;
                return true;
            }

            if (parsed.Mode == CliMode.ApplyProfile && !string.IsNullOrWhiteSpace(parsed.FilePath))
            {
                if (!ProfileManager.TryImportFromFile(parsed.FilePath, engine.RegisteredModuleIds, out var profile, out string err) || profile is null)
                {
                    Console.Error.WriteLine(CliText(
                        $"[TrueTick] Profil geçersiz: {err}",
                        $"[TrueTick] Invalid profile: {err}"));
                    exitCode = 3;
                    return true;
                }

                var hw = HardwareProbe.Probe();
                var res = engine.ApplyProfile(profile, hw);
                string statusTag = res.Success ? CliText("BAŞARILI", "OK") : CliText("HATA", "ERROR");
                Console.WriteLine($"[TrueTick] {statusTag}: {res.Message}");
                if (res.ProofSummaryLines is not null)
                {
                    foreach (string line in res.ProofSummaryLines)
                        Console.WriteLine($"  - {line}");
                }

                exitCode = res.Success ? 0 : (res.RequiresElevation ? 5 : 1);
                return true;
            }

            Console.Error.WriteLine(CliText(
                $"[TrueTick] Geçersiz CLI argümanı. {CliUsageText}",
                $"[TrueTick] Invalid CLI argument. {CliUsageText}"));
            exitCode = 2;
            return true;
        }
        catch (Exception ex)
        {
            WriteCrashLog("CLI", ex);
            Console.Error.WriteLine(CliText(
                $"[TrueTick] Beklenmeyen CLI hatası: {ex.Message}",
                $"[TrueTick] Unexpected CLI error: {ex.Message}"));
            exitCode = 1;
            return true;
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        DiagnosticLog.Error("App.DispatcherUnhandledException", e.Exception);
        string logPath = WriteCrashLog("UI Thread", e.Exception);
        e.Handled = true;
        try
        {
            var dispatcher = Current?.Dispatcher;
            if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
                return;

            void ShowUiError() => ThemedDialog.ShowError(
                Current?.MainWindow,
                Strings.AppErrorDialogTitle,
                Strings.AppErrorDialogBodyFormat(logPath));

            if (dispatcher.CheckAccess())
                ShowUiError();
            else
                dispatcher.Invoke(ShowUiError);
        }
        catch (Exception ex)
        {
            DiagnosticLog.Error("App.ShowUnhandledDialog", ex);
        }
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        var ex = e.ExceptionObject as Exception ?? new Exception(e.ExceptionObject?.ToString() ?? "Bilinmeyen hata");
        DiagnosticLog.Error("App.DomainUnhandledException", ex);
        string logPath = WriteCrashLog("AppDomain", ex);
        try
        {
            var dispatcher = Current?.Dispatcher;
            if (dispatcher is null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
                return;

            void ShowCriticalError() => ThemedDialog.ShowError(
                Current?.MainWindow,
                Strings.AppCriticalErrorDialogTitle,
                Strings.AppCriticalErrorDialogBodyFormat(logPath));

            if (dispatcher.CheckAccess())
                ShowCriticalError();
            else
                dispatcher.Invoke(ShowCriticalError);
        }
        catch (Exception dialogEx)
        {
            DiagnosticLog.Error("App.ShowDomainUnhandledDialog", dialogEx);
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
            sb.AppendLine($"=== [{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {AppInfo.FullTitle} ({source}) ===");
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
        catch { }

        return logPath;
    }
}
