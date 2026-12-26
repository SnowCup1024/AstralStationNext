using System.Diagnostics;

namespace AstralStation.Next;

internal sealed class LaunchController : IDisposable
{
    private readonly TaskBook book;
    public LaunchController(string? folder = null)
    {
        book = new TaskBook(folder ?? LocalData.Root);
        if (folder is null && book.Error is null) tracking = new SessionWriter("launch");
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
    public bool Writable => book.Error is null && !Busy;

    public void Change(Func<List<GameTask>, bool> edit)
    {
        if (!Writable) return;
        var copy = Items.ToList();
        if (!edit(copy)) return;
        try
        {
            int difference = copy.Count - Items.Count;
            book.Save(copy);
            Notice = null;
            Journal.Info("任务库", difference > 0 ? $"添加 {difference} 项" : difference < 0 ? $"移除 {-difference} 项" : "任务已更新");
        }
        catch (Exception ex) { Notice = "保存失败 · " + ex.Message; Journal.Error("任务库", "保存失败", ex); }
        Changed?.Invoke();
    }

    public void Pause()
    {
        Paused = !Paused;
        Journal.Info("启动安排", Paused ? "暂停" : "继续");
        Changed?.Invoke();
    }

    private void Report(string state)
    {
        State = state;
        Changed?.Invoke();
    }

    public async Task RunAsync(GameTask? single = null)
    {
        if (!Writable) return;
        var token = lifetime.Token;
        Busy = true;
        QueueMode = single is null;
        Journal.Info("启动安排", QueueMode ? "开始安排" : "手动启动");
        bool finished = false;
        Notice = null;
        try
        {
            GameTask[] queue = single is null ? Items.Where(t => t.Scheduled && !t.Done).ToArray() : [single];
            foreach (var task in queue)
            {
                Current = task.Id;
                for (int left = QueueMode ? task.Delay : 0; left > 0;)
                {
                    Report(Paused ? "已暂停" : $"{left} 秒后启动");
                    await Task.Delay(1000, token);
                    if (!Paused) left--;
                }
                bool present;
                do
                {
                    while (Paused) await Task.Delay(250, token);
                    Report("正在确认");
                    present = await Task.Run(() => Running(task), token);
                    token.ThrowIfCancellationRequested();
                } while (Paused);
                if (!present)
                {
                    Start(task);
                    Journal.Info("启动安排", $"发起启动 · {task.Id:N}");
                    Report("等待进程");
                    var clock = Stopwatch.StartNew();
                    do
                    {
                        await Task.Delay(500, token);
                        present = await Task.Run(() => Running(task), token);
                    } while (!present && clock.Elapsed.TotalSeconds < task.Timeout);
                    if (!present) throw new TimeoutException($"{task.Name} · 未检测到目标进程");
                }
                token.ThrowIfCancellationRequested();
                book.Save(Items.Select(t => t.Id == task.Id ? t with { Completed = t.Cycle(DateTime.Now) } : t));
                Report("运行中");
                Journal.Info("启动安排", $"已确认运行 · {task.Id:N}");
                while (true)
                {
                    var snapshot = await Task.Run(() => ProcessScan.Read([task]), token);
                    token.ThrowIfCancellationRequested();
                    tracking?.Observe(snapshot, DateTimeOffset.Now);
                    if (snapshot.Found.Count == 0 && snapshot.Uncertain.Count == 0) break;
                    await Task.Delay(1000, token);
                }
            }
            finished = QueueMode && queue.Length > 0 && Items.Where(t => t.Scheduled).All(t => t.Done);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { Journal.Info("启动安排", "停止等待"); }
        catch (Exception ex)
        {
            Notice = ex.Message;
            Journal.Error("启动安排", ex is TimeoutException ? "进程检测超时" : "执行失败", ex);
        }
        finally
        {
            Busy = QueueMode = Paused = false;
            Current = null;
            Report("");
            if (finished && !token.IsCancellationRequested)
            {
                Journal.Info("启动安排", "安排完成");
                PlanFinished?.Invoke();
            }
        }
    }

    private static bool Running(GameTask task)
    {
        var snapshot = ProcessScan.Read([task]);
        if (snapshot.Found.Count != 0) return true;
        if (snapshot.Uncertain.Count > 0) throw new IOException("无法确认进程身份");
        return false;
    }

    private static void Start(GameTask task)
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
        lifetime.Cancel();
        try { tracking?.Stop(); }
        catch (Exception ex) { Journal.Error("运行记录", "保存退出状态失败", ex); }
        lifetime.Dispose();
        book.Dispose();
    }
}
