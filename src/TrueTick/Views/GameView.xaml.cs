using System.Windows.Controls;
using TrueTick.Services;

namespace TrueTick.Views;

public partial class GameView : UserControl
{
    public AppSession? Session { get; private set; }

    public GameView()
    {
        InitializeComponent();
    }

    public void BindSession(AppSession session)
    {
        Session = session;
    }
}
