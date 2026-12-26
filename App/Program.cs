using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace AstralStation.Next;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) Journal.Error("系统", "未处理异常", ex);
        };
        TaskScheduler.UnobservedTaskException += (_, e) => Journal.Error("系统", "异步操作异常", e.Exception);
        if (args is ["--steam-bridge","--config",var file,..])
        {
            if (string.Equals(file,SteamBridge.DefaultConfigPath,StringComparison.OrdinalIgnoreCase))
                new SteamSession(SteamBridge.DefaultConfigPath).Run().GetAwaiter().GetResult();
            return;
        }
        if (args is ["--monitor"])
        {
            MonitorWorker.Run();
            return;
        }
        WinRT.ComWrappersSupport.InitializeComWrappers();
        using var activate = new EventWaitHandle(false, EventResetMode.AutoReset,
            @"Local\AstralStation.Next.Activate", out bool first);
        if (!first) { activate.Set(); return; }
        using var stop = Maintenance.Signal("App");
        Stop = stop;
        Journal.Info("系统", args.Contains("--login") ? "登录启动" : "应用启动");
        Activation = activate;
        Application.Start(_ =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            new App();
        });
        Journal.Info("系统", "应用退出");
    }
    internal static EventWaitHandle Activation { get; private set; } = null!;
    internal static EventWaitHandle Stop { get; private set; } = null!;
}
