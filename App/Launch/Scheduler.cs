using Microsoft.UI.Xaml;
using System.Diagnostics;

namespace AstralStation.Next;

internal sealed partial class LaunchController
{
    private DispatcherTimer? timer;
    private Func<bool> interacting = () => false;
    private readonly Dictionary<Guid,DateOnly> failed = [];
    private GameTask? requested;
    private int revision;
    public bool Waiting { get; private set; }
    public bool Failed(GameTask task) => !task.Done && !task.IsSkipped && failed.TryGetValue(task.Id,out var day) && day == task.Cycle(DateTime.Now);
    public void Enable(Func<bool> hold)
    {
        if (timer != null) return;
        interacting = hold;
        timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(750) };
        timer.Tick += async (_,_) => {
            if (!Busy && Writable && !interacting())
            {
                if (resumeId is Guid id)
                {
                    resumeId = null;
                    var previous = Items.FirstOrDefault(t => t.Id == id);
                    if (previous != null) await RunAsync(previous,true);
                    else SavePlan();
                }
                else if (!Paused) await RunAsync();
            }
        };
        timer.Start();
    }

    public void Skip(GameTask task) => Change(list =>
    {
        int i = list.FindIndex(t => t.Id == task.Id);
        if (i < 0 || (Current == task.Id && !Waiting)) return false;
        list[i] = list[i] with { Skipped = task.Cycle(DateTime.Now) };
        return true;
    });

    public void Reset()
    {
        if (!Paused) Pause();
        revision++;
        failed.Clear();
        requested = null;
        Change(list => {
            for(int i=0;i<list.Count;i++) list[i]=list[i] with { Completed=null, Skipped=null };
            return true;
        });
    }

    private GameTask? Next() => Items.FirstOrDefault(t => t.Scheduled && !t.Done && !t.IsSkipped && !Failed(t));

    public async Task RunAsync(GameTask? single = null, bool resume = false)
    {
        if (!Writable) return;
        if (Busy)
        {
            if (single != null && Waiting) requested = single;
            else if (single != null) { Notice = "请等待当前任务结束"; Changed?.Invoke(); }
            return;
        }
        var task = single ?? Next();
        if (task == null || single == null && (Paused || interacting())) return;
        var token = lifetime.Token;
        int generation = revision;
        Busy = true;
        QueueMode = single == null;
        Current = task.Id;
        Notice = null;
        if (!QueueMode) Report("正在确认");
        failed.Remove(task.Id);
        bool complete = false;
        try
        {
            Waiting = QueueMode;
            int delay = QueueMode ? task.Delay : 0;
            while (true)
            {
                while (QueueMode && (Paused || interacting()) && requested == null && Next() == task)
                    await Task.Delay(250,token);
                if (QueueMode && (requested != null || Next() != task)) return;
                Report(delay > 0 ? $"{delay} 秒后启动" : "正在确认");
                bool present = await Task.Run(() => Running(task),token);
                token.ThrowIfCancellationRequested();
                if (QueueMode && (requested != null || Paused || interacting() || Next() != task)) return;
                if (present) break;
                if (resume) { tracking?.Observe(new Snapshot([],new()),DateTimeOffset.Now); return; }
                if (delay-- > 0) { await Task.Delay(1000,token); continue; }
                Waiting = false;
                SavePlan(task.Id);
                if (Notice != null) return;
                Start(task);
                Journal.Info("启动安排",$"发起启动（{task.Id:N}）");
                Report("等待进程");
                var clock = Stopwatch.StartNew();
                do
                {
                    await Task.Delay(500,token);
                    present = await Task.Run(() => Running(task),token);
                } while (!present && clock.Elapsed.TotalSeconds < task.Timeout);
                if (!present) throw new TimeoutException($"{task.Name} 未检测到目标进程");
                break;
            }
            token.ThrowIfCancellationRequested();
            Waiting = false;
            SavePlan(task.Id);
            if (!resume && generation == revision)
                book.Save(Items.Select(t => t.Id == task.Id ? t with { Completed=t.Cycle(DateTime.Now), Skipped=null } : t));
            Report("运行中");
            while (true)
            {
                var scan = await Task.Run(() => ProcessScan.Read([task]),token);
                token.ThrowIfCancellationRequested();
                tracking?.Observe(scan,DateTimeOffset.Now);
                if (scan.Found.Count == 0 && scan.Uncertain.Count == 0) break;
                await Task.Delay(1000,token);
            }
            complete = QueueMode && !Paused && Items.Any(t => t.Scheduled) && Items.Where(t=>t.Scheduled).All(t=>t.Done);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            failed[task.Id] = task.Cycle(DateTime.Now);
            Notice = ex.Message;
            Journal.Error("启动安排","执行失败",ex);
        }
        finally
        {
            Waiting = Busy = QueueMode = false;
            if (!token.IsCancellationRequested) SavePlan(null,true);
            Current = null;
            Report("");
            if (complete && !token.IsCancellationRequested && !interacting()) PlanFinished?.Invoke();
            var manual = requested;
            requested = null;
            if (manual != null && !token.IsCancellationRequested && Items.Contains(manual)) _ = RunAsync(manual);
        }
    }
}
