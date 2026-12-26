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
        Application.Start(_ =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            new App();
        });
    }
}
