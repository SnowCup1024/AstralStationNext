using System.Diagnostics;

namespace AstralStation.Next;

internal record MonitorStatus(DateTimeOffset Time, int Count, string? Error);

internal static class MonitorWorker
{
    private const string Gate = @"Local\AstralStation.Next.Monitor";
    private const string Refresh = Gate + ".Refresh";
    public static void Apply(bool enabled, bool restarting = false)
    {
        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset, Refresh);
        signal.Set();
        if (!enabled) return;
        if (!restarting && Mutex.TryOpenExisting(Gate, out var current)) { current.Dispose(); return; }
        using var process = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--monitor")
            { UseShellExecute = false, CreateNoWindow = true });
    }

    public static void Run()
    {
        using var gate = new Mutex(false, Gate);
        try { if (!gate.WaitOne(TimeSpan.FromSeconds(2))) return; }
        catch (AbandonedMutexException) { }
        try { Watch(); }
        finally { gate.ReleaseMutex(); }
    }

    private static void Watch()
    {
        Journal.Info("监测", "后台启动");
        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset, Refresh);
        var writer = new SessionWriter("monitor");
        using var stop = Maintenance.Signal("Monitor");
        WaitHandle[] commands = [stop, signal];
        var last = DateTimeOffset.MinValue;
        int count = -1;
        while (true)
        {
            try
            {
                var settings = Preferences.Read();
                if (!settings.Monitor)
                {
                    writer.Stop();
                    if (Preferences.Read().Monitor) continue;
                    break;
                }
                var tasks = LocalData.Read<GameTask[]>("tasks.json") ?? [];
                var scan = ProcessScan.Read(tasks.Concat(settings.Extra));
                var now = DateTimeOffset.Now;
                writer.Observe(scan, now);
                if (scan.Found.Count != count || now - last >= TimeSpan.FromSeconds(30))
                {
                    count = scan.Found.Count;
                    if (scan.Uncertain.Count > 0) Journal.Warn("监测", "部分进程身份无法确认");
                    last = now;
                    LocalData.Write("monitor-status.json", new MonitorStatus(now, count,
                        scan.Uncertain.Count == 0 ? null : "部分进程无法确认"));
                }
            }
            catch (Exception ex)
            {
                count = -1;
                Journal.Error("监测", "检测失败", ex);
                try { LocalData.Write("monitor-status.json", new MonitorStatus(DateTimeOffset.Now, 0, ex.Message)); }
                catch (Exception statusError) { Journal.Error("监测", "状态写入失败", statusError); }
            }
            if (WaitHandle.WaitAny(commands, TimeSpan.FromSeconds(count > 0 ? 2 : 5)) == 0)
            {
                try { writer.Stop(); break; }
                catch (Exception ex) { Journal.Error("监测", "维护前保存失败", ex); }
            }
        }
        Journal.Info("监测", "后台停止");
    }
}
