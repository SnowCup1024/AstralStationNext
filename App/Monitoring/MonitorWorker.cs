using System.Diagnostics;

namespace AstralStation.Next;

internal record MonitorStatus(DateTimeOffset Time, int Count, string? Error);

internal static class MonitorWorker
{
    private const string Gate = @"Local\AstralStation.Next.Monitor";
    private const string Refresh = Gate + ".Refresh";
    public static void RefreshTargets()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(Refresh,out var signal))
                using (signal) signal.Set();
        }
        catch (Exception ex) { Journal.Error("监测","刷新目标失败",ex); }
    }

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
        var steam = new SteamLink();
        int interval = 2;
        GameTask[] tasks = [];
        DateTime stamp = DateTime.MinValue;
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
                var changed = File.GetLastWriteTimeUtc(Path.Combine(LocalData.Root,"tasks.json"));
                if (changed != stamp)
                {
                    var next = LocalData.Read<GameTask[]>("tasks.json") ?? [];
                    foreach (var task in next) task.Validate();
                    tasks = next;
                    stamp = changed;
                }
                var targets = tasks.Concat(settings.Extra);
                if (SteamLink.TaskFor(settings) is { } linked) targets = targets.Append(linked);
                interval = targets.Any() ? 1 : 10;
                var scan = ProcessScan.Read(targets);
                var now = DateTimeOffset.Now;
                writer.Observe(scan, now);
                steam.Tick(settings,scan,now);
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
                interval = 5;
                Journal.Error("监测", "检测失败", ex);
                try { LocalData.Write("monitor-status.json", new MonitorStatus(DateTimeOffset.Now, 0, ex.Message)); }
                catch (Exception statusError) { Journal.Error("监测", "状态写入失败", statusError); }
            }
            if (WaitHandle.WaitAny(commands, TimeSpan.FromSeconds(interval)) == 0)
            {
                try { writer.Stop(); break; }
                catch (Exception ex) { Journal.Error("监测", "维护前保存失败", ex); }
            }
        }
        Journal.Info("监测", "后台停止");
    }
}
