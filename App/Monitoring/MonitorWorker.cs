using System.Diagnostics;

namespace AstralStation.Next;

internal record MonitorStatus(DateTimeOffset Time, int Count, string? Error);

internal static class MonitorWorker
{
    private const string Gate = @"Local\AstralStation.Next.Monitor";
    private const string Refresh = Gate + ".Refresh";
    public static void Apply(bool enabled)
    {
        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset, Refresh);
        signal.Set();
        if (!enabled) return;
        using var process = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--monitor")
            { UseShellExecute = false, CreateNoWindow = true });
    }

    public static void Run()
    {
        using var gate = new Mutex(true, Gate, out bool first);
        if (!first) return;
        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset, Refresh);
        var writer = new SessionWriter("monitor");
        var last = DateTimeOffset.MinValue;
        int count = -1;
        while (true)
        {
            try
            {
                var settings = Preferences.Read();
                if (!settings.Monitor) { writer.Stop(); break; }
                var tasks = LocalData.Read<GameTask[]>("tasks.json") ?? [];
                var scan = ProcessScan.Read(tasks.Concat(settings.Extra));
                var now = DateTimeOffset.Now;
                writer.Observe(scan, now);
                if (scan.Found.Count != count || now - last >= TimeSpan.FromSeconds(30))
                {
                    count = scan.Found.Count;
                    last = now;
                    LocalData.Write("monitor-status.json", new MonitorStatus(now, count,
                        scan.Uncertain.Count == 0 ? null : "部分进程无法确认"));
                }
            }
            catch (Exception ex)
            {
                count = -1;
                try { LocalData.Write("monitor-status.json", new MonitorStatus(DateTimeOffset.Now, 0, ex.Message)); }
                catch (IOException) { }
            }
            signal.WaitOne(TimeSpan.FromSeconds(count > 0 ? 2 : 5));
        }
    }
}
