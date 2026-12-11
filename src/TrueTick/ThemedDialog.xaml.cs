using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace TrueTick;

public partial class ThemedDialog : Window
{
    private DispatcherTimer? _countdownTimer;
    private int _remainingSeconds;
    private Func<int, string>? _countdownFormatter;

    public bool Confirmed { get; private set; }
    public bool TimedOut { get; private set; }

    private ThemedDialog(string title, string message, string primaryText, string? secondaryText, bool isError)
    {
        InitializeComponent();

        Title = title;
        TxtTitle.Text = title;
        TxtMessage.Text = message;
        BtnPrimary.Content = primaryText;

        if (string.IsNullOrWhiteSpace(secondaryText))
        {
            BtnSecondary.Visibility = Visibility.Collapsed;
        }
        else
        {
            BtnSecondary.Content = secondaryText;
            BtnSecondary.Visibility = Visibility.Visible;
        }

        if (isError && TryFindResource("StatusErrFg") is Brush errBrush)
        {
            AccentBar.Background = errBrush;
        }

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Confirmed = false;
                Close();
            }
        };

        Closed += (_, _) => StopCountdownTimer();
    }

    private void StartCountdown(int seconds, Func<int, string> formatter)
    {
        _remainingSeconds = Math.Max(1, seconds);
        _countdownFormatter = formatter;
        TxtCountdown.Text = _countdownFormatter(_remainingSeconds);
        TxtCountdown.Visibility = Visibility.Visible;

        if (TryFindResource("StatusWarnFg") is Brush warnBrush)
            AccentBar.Background = warnBrush;

        // Kör ekranda kazara Enter/Space basıldığında güvenle Geri Al tetiklensin
        Loaded += (_, _) =>
        {
            if (BtnSecondary.Visibility == Visibility.Visible)
                BtnSecondary.Focus();
        };

        _countdownTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _countdownTimer.Tick += (_, _) =>
        {
            _remainingSeconds--;
            if (_remainingSeconds <= 0)
            {
                StopCountdownTimer();
                Confirmed = false;
                TimedOut = true;
                Close();
                return;
            }

            if (_countdownFormatter is not null)
                TxtCountdown.Text = _countdownFormatter(_remainingSeconds);
        };
        _countdownTimer.Start();
    }

    private void StopCountdownTimer()
    {
        if (_countdownTimer is null)
            return;
        _countdownTimer.Stop();
        _countdownTimer = null;
    }

    private void BtnPrimary_Click(object sender, RoutedEventArgs e)
    {
        StopCountdownTimer();
        Confirmed = true;
        Close();
    }

    private void BtnSecondary_Click(object sender, RoutedEventArgs e)
    {
        StopCountdownTimer();
        Confirmed = false;
        Close();
    }

    public static bool ShowConfirm(
        Window? owner,
        string title,
        string message,
        string? confirmText = null,
        string? cancelText = null)
    {
        var dlg = new ThemedDialog(
            title,
            message,
            confirmText ?? TrueTick.Services.Strings.DialogConfirmDefault,
            cancelText ?? TrueTick.Services.Strings.DialogCancelDefault,
            isError: false);
        AttachOwner(dlg, owner);
        dlg.ShowDialog();
        return dlg.Confirmed;
    }

    public static (bool Confirmed, bool TimedOut) ShowCountdownConfirm(
        Window? owner,
        string title,
        string message,
        int countdownSeconds,
        string confirmText,
        string cancelText,
        Func<int, string> formatCountdown,
        CancellationToken cancellationToken = default)
    {
        var dlg = new ThemedDialog(title, message, confirmText, cancelText, isError: false);
        AttachOwner(dlg, owner);
        dlg.StartCountdown(countdownSeconds, formatCountdown);

        using CancellationTokenRegistration reg = cancellationToken.Register(() =>
        {
            var disp = dlg.Dispatcher;
            if (disp is null || disp.HasShutdownStarted || disp.HasShutdownFinished)
                return;
            disp.BeginInvoke(() =>
            {
                if (!dlg.IsVisible) return;
                dlg.StopCountdownTimer();
                dlg.Confirmed = false;
                dlg.TimedOut = true;
                dlg.Close();
            });
        });

        dlg.ShowDialog();
        return (dlg.Confirmed, dlg.TimedOut);
    }

    public static void ShowError(Window? owner, string title, string message, string? okText = null)
    {
        var dlg = new ThemedDialog(title, message, okText ?? TrueTick.Services.Strings.DialogOkDefault, secondaryText: null, isError: true);
        AttachOwner(dlg, owner);
        dlg.ShowDialog();
    }

    private static void AttachOwner(Window dialog, Window? owner)
    {
        if (owner is not null && owner.IsLoaded && owner.IsVisible)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
    }
}
