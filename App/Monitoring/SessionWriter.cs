namespace AstralStation.Next;

internal sealed record Session(string Key, string Name, string File, TimeSpan Reset,
    DateTimeOffset Start, DateTimeOffset End, Guid Id)
{
    public DateOnly Day => DateOnly.FromDateTime(Start.DateTime - Reset);
}

internal sealed class SessionWriter(string channel)
{
    private readonly string checkpoint = $"History/{channel}.json";
    private Dictionary<string, Session>? active;
    private DateTimeOffset saved;
    private bool dirty;

    public void Observe(Snapshot snapshot, DateTimeOffset now)
    {
        bool recovering = active is null;
        active ??= (LocalData.Read<Session[]>(checkpoint) ?? []).ToDictionary(s => s.Key);
        var found = snapshot.Found.ToDictionary(o => o.Key);
        foreach (var old in active.Values.ToArray())
        {
            if (now < old.End || now - old.End > TimeSpan.FromSeconds(30))
            {
                Finish(old);
                continue;
            }
            if (found.ContainsKey(old.Key)) { active[old.Key] = old with { End = now }; continue; }
            if (snapshot.Uncertain.Contains(Path.GetFileNameWithoutExtension(old.File))) continue;
            Finish(recovering ? old : old with { End = now });
        }
        foreach (var o in snapshot.Found)
        {
            var start = now;
            if (long.TryParse(o.Key.Split('-').Last(),out var created) && created > 0 && created <= now.ToFileTime())
            {
                var actual = DateTimeOffset.FromFileTime(created);
                if (now - actual <= TimeSpan.FromSeconds(2)) start = actual;
            }
            if (active.TryAdd(o.Key, new(o.Key, o.Name, o.File, o.Reset, start, now, Guid.NewGuid())))
            {
                dirty = true;
                Journal.Info("运行记录", $"开始记录，{o.Key}");
            }
        }
        if (dirty || active.Count > 0 && now - saved >= TimeSpan.FromSeconds(10)) Save(now);
    }

    private void Finish(Session value)
    {
        LocalData.Write(FormattableString.Invariant($"History/{value.Day:yyyy-MM}/{value.Id:N}.json"), value);
        active!.Remove(value.Key);
        Journal.Info("运行记录", $"结束记录，{value.Key}，{(int)(value.End-value.Start).TotalSeconds} 秒");
        dirty = true;
    }

    private void Save(DateTimeOffset now)
    {
        LocalData.Write(checkpoint, active!.Values.ToArray());
        saved = now;
        dirty = false;
    }

    public void Stop()
    {
        active ??= (LocalData.Read<Session[]>(checkpoint) ?? []).ToDictionary(s => s.Key);
        foreach (var run in active.Values.ToArray()) Finish(run);
        if (dirty) Save(DateTimeOffset.Now);
    }
}
