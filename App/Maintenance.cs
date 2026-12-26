using Microsoft.UI.Xaml.Media;

namespace AstralStation.Next;

internal static class Maintenance
{
    // Match the installer only for this executable's directory.
    internal static EventWaitHandle Signal(string role)
    {
        string location = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory).Replace('\\', '|');
        return new EventWaitHandle(false, EventResetMode.AutoReset,
            $@"Local\AstralStation.Next.Stop.{role}.{location}");
    }

    internal static RegisteredWaitHandle Listen(MainWindow window, LaunchController controller)
    {
        var dispatcher = window.DispatcherQueue;
        return ThreadPool.RegisterWaitForSingleObject(Program.Stop, (_, _) =>
        {
            dispatcher.TryEnqueue(() =>
            {
                var root = window.Content?.XamlRoot;
                if (root == null) return;
                if (controller.Busy || VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Count > 0)
                {
                    Journal.Info("维护", "等待任务或弹窗结束");
                    window.Desktop.Restore();
                    return;
                }
                Journal.Info("维护", "退出主程序");
                window.Desktop.Exit();
            });
        }, null, Timeout.Infinite, false);
    }
}
