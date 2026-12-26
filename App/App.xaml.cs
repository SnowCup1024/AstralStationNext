using Microsoft.UI.Xaml;
using System.Reflection;

namespace AstralStation.Next;

public partial class App : Application
{
    private Window? window;
    internal static nint Handle => WinRT.Interop.WindowNative.GetWindowHandle(((App)Current).window!);
    internal static string Version => typeof(App).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    public App()
    {
        UnhandledException += (_, e) => Journal.Error("界面", "未处理异常", e.Exception);
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var main = new MainWindow();
        window = main;
        window.Activate();
        if (Environment.GetCommandLineArgs().Contains("--login") && main.Desktop.HasTray)
            main.AppWindow.Hide();
    }
}
