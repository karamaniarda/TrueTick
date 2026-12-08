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

        if (e.Args is not null && e.Args.Length > 0 && TryHandleCli(e.Args, out int exitCode))
        {
            Shutdown(exitCode);
            return;
        }

        bool isElevating = e.Args is not null
            && e.Args.Any(a => string.Equals(a, "--elevating", StringComparison.OrdinalIgnoreCase));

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

    private static bool TryHandleCli(string[] args, out int exitCode)
    {
        exitCode = 0;

        string? exportReportPath = null;
        string? applyProfilePath = null;
        bool isCli = false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (string.Equals(arg, "--export-report", StringComparison.OrdinalIgnoreCase))
            {
                isCli = true;
                if (i + 1 < args.Length) exportReportPath = args[++i];
            }
            else if (string.Equals(arg, "--apply-profile", StringComparison.OrdinalIgnoreCase))
            {
                isCli = true;
                if (i + 1 < args.Length) applyProfilePath = args[++i];
            }
        }

        if (!isCli) return false;

        try { _ = AttachConsole(ATTACH_PARENT_PROCESS); } catch { }

        try
        {
            var backupManager = new BackupManager();
            var engine = new OptimizationEngine(backupManager);

            if (exportReportPath is not null)
            {
                if (string.IsNullOrWhiteSpace(exportReportPath))
                {
                    Console.Error.WriteLine("[TrueTick] Hata: --export-report için çıktı dosya yolu belirtilmedi.");
                    exitCode = 2;
                    return true;
                }

                var hw = HardwareProbe.Probe();
                var modules = engine.InspectAll(hw);
                string md = engine.BuildDiagnosticMarkdownReport(hw, modules);

                string fullPath = Path.GetFullPath(exportReportPath);
                string? dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(fullPath, md, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

                Console.WriteLine($"[TrueTick] Teşhis raporu dışa aktarıldı: {fullPath}");
                exitCode = 0;
                return true;
            }

            if (applyProfilePath is not null)
            {
                if (string.IsNullOrWhiteSpace(applyProfilePath))
                {
                    Console.Error.WriteLine("[TrueTick] Hata: --apply-profile için profil dosya yolu belirtilmedi.");
                    exitCode = 2;
                    return true;
                }

                if (!ProfileManager.TryImportFromFile(applyProfilePath, engine.RegisteredModuleIds, out var profile, out string err) || profile is null)
                {
                    Console.Error.WriteLine($"[TrueTick] Profil geçersiz: {err}");
                    exitCode = 3;
                    return true;
                }

                var hw = HardwareProbe.Probe();
                var res = engine.ApplyProfile(profile, hw);
                Console.WriteLine($"[TrueTick] {(res.Success ? "BAŞARILI" : "HATA")}: {res.Message}");
                if (res.ProofSummaryLines is not null)
                {
                    foreach (string line in res.ProofSummaryLines)
                        Console.WriteLine($"  - {line}");
                }

                exitCode = res.Success ? 0 : (res.RequiresElevation ? 5 : 1);
                return true;
            }

            Console.Error.WriteLine("[TrueTick] Geçersiz CLI argümanı. Kullanım: --export-report <dosya.md> | --apply-profile <profil.truetick.json>");
            exitCode = 2;
            return true;
        }
        catch (Exception ex)
        {
            WriteCrashLog("CLI", ex);
            Console.Error.WriteLine($"[TrueTick] Beklenmeyen CLI hatası: {ex.Message}");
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
                "TrueTick — Hata",
                $"Beklenmedik bir hata oluştu.\n\nHata ayrıntısı kaydedildi:\n{logPath}");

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
                "TrueTick — Kritik Hata",
                $"Kritik bir uygulama hatası oluştu.\n\nHata ayrıntısı kaydedildi:\n{logPath}");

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
