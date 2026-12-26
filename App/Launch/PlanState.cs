namespace AstralStation.Next;

internal sealed partial class LaunchController
{
    private sealed record PlanState(bool Paused, Guid? Active, Dictionary<Guid, DateOnly> Failed);
    private Guid? resumeId;
    private Guid? runningId;
    public bool LoginStart => Environment.GetCommandLineArgs().Contains("--login");
    public bool CanExit => Writable && !Busy && !Paused && Error == null && !interacting()
        && Items.Any(t=>t.Scheduled) && Items.Where(t=>t.Scheduled).All(t=>t.Done);

    private void RestorePlan()
    {
        try
        {
            var saved = LocalData.Read<PlanState>("plan.json");
            if (saved == null) return;
            Paused = saved.Paused;
            resumeId = runningId = saved.Active;
            foreach(var entry in saved.Failed) failed[entry.Key] = entry.Value;
        }
        catch(Exception ex) { Paused=true; Journal.Error("启动安排","恢复失败",ex); }
    }

    private void SavePlan(Guid? active = null, bool clear = false)
    {
        if (tracking == null) return;
        if (active != null || clear) runningId = active;
        try { LocalData.Write("plan.json",new PlanState(Paused,runningId,failed)); }
        catch(Exception ex)
        {
            Paused = true;
            Notice = "安排状态保存失败";
            Journal.Error("启动安排",Notice,ex);
        }
    }
}
