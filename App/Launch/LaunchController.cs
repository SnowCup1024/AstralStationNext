using System.Diagnostics;

namespace AstralStation.Next;

internal sealed partial class LaunchController : IDisposable
{
    private readonly TaskBook book;
    public LaunchController(string? folder = null)
    {
        book = new TaskBook(folder ?? LocalData.Root);
        if (folder is null && book.Error is null) { tracking = new SessionWriter("launch"); RestorePlan(); }
    }
    private readonly CancellationTokenSource lifetime = new();
    private readonly SessionWriter? tracking;
    public IReadOnlyList<GameTask> Items => book.Items;
    public event Action? Changed;
    public event Action? PlanFinished;
    public bool Busy { get; private set; }
    public bool Paused { get; private set; }
    public bool QueueMode { get; private set; }
    public Guid? Current { get; private set; }
    public string State { get; private set; } = "";
    public string? Notice { get; private set; }
    public string? Error => book.Error ?? Notice;
    public bool Writable => book.Error is null && !lifetime.IsCancellationRequested;

    public void Change(Func<List<GameTask>, bool> edit)
    {
        if (!Writable) return;
        var copy = Items.ToList();
        if (!edit(copy)) return;
        try
        {
            int difference = copy.Count - Items.Count;
            foreach(var changed in copy.Where(t => !Items.Contains(t))) failed.Remove(changed.Id);
            book.Save(copy);
            SavePlan();
            if (tracking != null) MonitorWorker.RefreshTargets();
            Notice = null;
            Journal.Info("任务库", difference > 0 ? $"添加 {difference} 项" : difference < 0 ? $"移除 {-difference} 项" : "任务已更新");
        }
        catch (Exception ex) { Notice = "保存失败，" + ex.Message; Journal.Error("任务库", "保存失败", ex); }
        Changed?.Invoke();
    }

    public void Pause()
    {
        Paused = !Paused;
        SavePlan();
        Journal.Info("启动安排", Paused ? "暂停" : "继续");
        Changed?.Invoke();
    }

    private void Report(string state)
    {
        State = state;
        Changed?.Invoke();
    }

    private static bool Running(GameTask task)
    {
        var snapshot = ProcessScan.Read([task]);
        if (snapshot.Found.Count != 0) return true;
        if (snapshot.Uncertain.Count > 0) throw new IOException("无法确认进程身份");
        return false;
    }

    internal static void Start(GameTask task)
    {
        if (!File.Exists(task.File)) throw new FileNotFoundException("找不到启动文件");
        var info = new ProcessStartInfo(task.File)
        {
            UseShellExecute = true, Arguments = task.Arguments,
            WorkingDirectory = task.Directory.Length > 0 ? task.Directory : Path.GetDirectoryName(task.File)!
        };
        if (task.File.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase))
        {
            info.FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
            info.Arguments = $"-NoProfile -File \"{task.File}\" {task.Arguments}";
        }
        using var started = Process.Start(info);
    }

    public void Dispose()
    {
        timer?.Stop();
        lifetime.Cancel();
        try { tracking?.Stop(); }
        catch (Exception ex) { Journal.Error("运行记录", "保存退出状态失败", ex); }
        lifetime.Dispose();
        book.Dispose();
    }
}
