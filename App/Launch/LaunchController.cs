using System.Diagnostics;

namespace AstralStation.Next;

internal sealed class LaunchController : IDisposable
{
    private readonly TaskBook book;
    public LaunchController(string? folder = null)
    {
        book = new TaskBook(folder ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AstralStationNext"));
    }
    private readonly CancellationTokenSource lifetime = new();
    public IReadOnlyList<GameTask> Items => book.Items;
    public event Action? Changed;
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
        try { book.Save(copy); Notice = null; }
        catch (Exception ex) { Notice = "保存失败 · " + ex.Message; }
        Changed?.Invoke();
    }

    public void Pause()
    {
        Paused = !Paused;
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
                while (await Task.Run(() => Running(task), token)) await Task.Delay(1000, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { Notice = ex.Message; }
        finally
        {
            Busy = QueueMode = Paused = false;
            Current = null;
            Report("");
        }
    }

    private static bool Running(GameTask task)
    {
        using var self = Process.GetCurrentProcess();
        int session = self.SessionId;
        bool unknown = false;
        foreach (string name in task.Processes)
        {
            var candidates = Process.GetProcessesByName(name);
            try
            {
                foreach (var process in candidates)
                {
                    try
                    {
                        if (process.SessionId != session || process.HasExited) continue;
                        if (string.Equals(Path.GetFileName(task.File), name + ".exe", StringComparison.OrdinalIgnoreCase))
                        {
                            var path = process.MainModule?.FileName;
                            if (path is null) { unknown = true; continue; }
                            if (!string.Equals(path, task.File, StringComparison.OrdinalIgnoreCase)) continue;
                        }
                        return true;
                    }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { unknown = true; }
                }
            }
            finally { foreach (var process in candidates) process.Dispose(); }
        }
        if (unknown) throw new IOException("无法确认进程身份");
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
        lifetime.Dispose();
        book.Dispose();
    }
}
