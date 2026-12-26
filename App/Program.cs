using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace AstralStation.Next;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args is ["--monitor"])
        {
            MonitorWorker.Run();
            return;
        }
        WinRT.ComWrappersSupport.InitializeComWrappers();
        using var activate = new EventWaitHandle(false, EventResetMode.AutoReset,
            @"Local\AstralStation.Next.Activate", out bool first);
        if (!first) { activate.Set(); return; }
        Activation = activate;
        Application.Start(_ =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            new App();
        });
    }
    internal static EventWaitHandle Activation { get; private set; } = null!;
}
