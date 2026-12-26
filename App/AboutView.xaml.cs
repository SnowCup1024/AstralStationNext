using Microsoft.UI.Xaml.Controls;

namespace AstralStation.Next;

public sealed partial class AboutView : UserControl
{
    public AboutView()
    {
        InitializeComponent();
        VersionLabel.Text = App.Version;
    }
}
