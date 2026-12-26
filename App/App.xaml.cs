using Microsoft.UI.Xaml;
using System.Reflection;

namespace AstralStation.Next;

public partial class App : Application
{
    private Window? window;
    internal static nint Handle => WinRT.Interop.WindowNative.GetWindowHandle(((App)Current).window!);
    internal static string Version => typeof(App).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new MainWindow();
        window.Activate();
    }
}
