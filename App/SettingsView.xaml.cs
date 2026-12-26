using Microsoft.UI.Xaml.Controls;

namespace AstralStation.Next;

public sealed partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        Status.Text = App.Version;
    }
}
