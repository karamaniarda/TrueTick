using System.Windows;
using System.Windows.Threading;

namespace TrueTick.Services;

/// <summary>
/// UI async olay işleyicileri için tek merkezi güvenlik sarmalayıcısı.
/// Beklenmeyen istisnaları DiagnosticLog ile kaydeder, iptalleri sessizce kapatır
/// ve UI hata bildirimlerini Dispatcher kapanış/STA güvenliğiyle yürütür.
/// </summary>
public static class SafeAsync
{
    public static async void Run(
        string area,
        Func<Task> operation,
        Action<Exception>? onError = null,
        Dispatcher? dispatcher = null)
    {
        await RunCoreAsync(area, operation, onError, dispatcher);
    }

    public static void FireAndForget(
        string area,
        Func<Task> operation,
        Action<Exception>? onError = null,
        Dispatcher? dispatcher = null)
    {
        _ = RunCoreAsync(area, operation, onError, dispatcher);
    }

    public static async Task<bool> RunCoreAsync(
        string area,
        Func<Task> operation,
        Action<Exception>? onError = null,
        Dispatcher? dispatcher = null)
    {
        ArgumentNullException.ThrowIfNull(operation);
        string safeArea = string.IsNullOrWhiteSpace(area) ? "SafeAsync" : area;

        try
        {
            await operation();
            return true;
        }
        catch (OperationCanceledException)
        {
            return true;
        }
        catch (Exception ex)
        {
            DiagnosticLog.Error(safeArea, ex);
            NotifyErrorSafely(safeArea, ex, onError, dispatcher);
            return false;
        }
    }

    private static void NotifyErrorSafely(
        string area,
        Exception ex,
        Action<Exception>? onError,
        Dispatcher? explicitDispatcher)
    {
        if (onError is null)
            return;

        try
        {
            Dispatcher? targetDispatcher = explicitDispatcher ?? Application.Current?.Dispatcher;
            if (targetDispatcher is null)
            {
                onError(ex);
                return;
            }

            if (targetDispatcher.HasShutdownStarted || targetDispatcher.HasShutdownFinished)
                return;

            if (targetDispatcher.CheckAccess())
            {
                onError(ex);
            }
            else
            {
                targetDispatcher.Invoke(() =>
                {
                    if (!targetDispatcher.HasShutdownStarted && !targetDispatcher.HasShutdownFinished)
                        onError(ex);
                });
            }
        }
        catch (Exception notifyEx)
        {
            DiagnosticLog.Error($"{area}.NotifyError", notifyEx);
        }
    }
}
