using Microsoft.UI.Xaml;
using System.Reflection;

namespace AstralStation.Next;

public partial class App : Application
{
    private Window? window;
    private string phase = "资源初始化";
    internal static nint Handle => WinRT.Interop.WindowNative.GetWindowHandle(((App)Current).window!);
    internal static string Version => typeof(App).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    public App()
    {
        UnhandledException += (_, e) => Journal.Error("界面", phase + "异常", e.Exception);
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        phase = "窗口创建";
        var main = new MainWindow();
        window = main;
        phase = "页面加载";
        ((FrameworkElement)main.Content).Loaded += OnFirstLoad;
        window.Activate();
        if (Environment.GetCommandLineArgs().Contains("--login") && main.Desktop.HasTray)
            main.AppWindow.Hide();
    }

    private void OnFirstLoad(object sender, RoutedEventArgs args)
    {
        ((FrameworkElement)sender).Loaded -= OnFirstLoad;
        phase = "界面运行";
        Journal.Info("系统", "主窗口加载完成");
    }
}
