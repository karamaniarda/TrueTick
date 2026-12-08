using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace TrueTick;

public partial class ThemedDialog : Window
{
    public bool Confirmed { get; private set; }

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
    }

    private void BtnPrimary_Click(object sender, RoutedEventArgs e)
    {
        Confirmed = true;
        Close();
    }

    private void BtnSecondary_Click(object sender, RoutedEventArgs e)
    {
        Confirmed = false;
        Close();
    }

    public static bool ShowConfirm(
        Window? owner,
        string title,
        string message,
        string confirmText = "Onayla",
        string cancelText = "İptal")
    {
        var dlg = new ThemedDialog(title, message, confirmText, cancelText, isError: false);
        AttachOwner(dlg, owner);
        dlg.ShowDialog();
        return dlg.Confirmed;
    }

    public static void ShowError(Window? owner, string title, string message, string okText = "Tamam")
    {
        var dlg = new ThemedDialog(title, message, okText, secondaryText: null, isError: true);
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
