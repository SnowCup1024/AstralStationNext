using System.Text.Json;

namespace AstralStation.Next;

internal sealed record GameTask(string Name, string File, string[] Processes, TimeSpan Reset,
    string Arguments, string Directory, int Delay, int Timeout)
{
    public string[] ProcessFiles { get; init; } = [];
    public Guid Id { get; init; } = Guid.NewGuid();
    public bool Scheduled { get; init; } = true;
    public DateOnly? Completed { get; init; }
    public DateOnly Cycle(DateTime now) => DateOnly.FromDateTime(now - Reset);
    public DateOnly? Skipped { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsSkipped => Skipped == Cycle(DateTime.Now);
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Done => Completed == Cycle(DateTime.Now);

    public void Validate()
    {
        if (ProcessFiles == null || ProcessFiles.Any(p => !Path.IsPathFullyQualified(p)) || Id == Guid.Empty || string.IsNullOrWhiteSpace(Name) || !Path.IsPathFullyQualified(File)
            || !new[] { ".exe", ".lnk", ".cmd", ".bat", ".ps1" }.Contains(Path.GetExtension(File), StringComparer.OrdinalIgnoreCase)
            || Processes is not { Length: > 0 } || Processes.Any(string.IsNullOrWhiteSpace)
            || Delay is < 0 or > 3600 || Timeout is < 1 or > 600 || Reset < TimeSpan.Zero
            || Reset >= TimeSpan.FromDays(1) || Arguments is null || Directory is null)
            throw new InvalidDataException("任务信息不完整");
    }
}

internal sealed class TaskBook : IDisposable
{
    private readonly string file;
    private readonly FileStream? lease;
    public IReadOnlyList<GameTask> Items { get; private set; } = [];
    public string? Error { get; }

    public TaskBook(string folder)
    {
        file = Path.Combine(folder, "tasks.json");
        try
        {
            Directory.CreateDirectory(folder);
            lease = new FileStream(file + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            if (!File.Exists(file)) return;
            static GameTask[] Load(string path)
            {
                var items = JsonSerializer.Deserialize<GameTask[]>(File.ReadAllBytes(path)) ?? throw new InvalidDataException();
                Validate(items);
                return items;
            }
            try { Items = Load(file); }
            catch (Exception ex) when (ex is InvalidDataException or JsonException)
            {
                Items = Load(file+".bak");
                File.Copy(file,file+".damaged",true);
                File.Copy(file+".bak",file,true);
                Journal.Warn("任务库","已从备份恢复任务库");
            }
        }
        catch (Exception ex)
        {
            Error = lease is null ? "任务库被占用或无法访问" : "任务库读取失败";
            Journal.Error("任务库", Error, ex);
        }
    }

    private static void Validate(GameTask[] items)
    {
        foreach (var item in items) item.Validate();
        if (items.DistinctBy(x => x.Id).Count() != items.Length) throw new InvalidDataException("任务编号重复");
    }

    public void Save(IEnumerable<GameTask> source)
    {
        if (Error is not null) throw new InvalidOperationException(Error);
        var items = source.ToArray();
        Validate(items);
        string temp = file + ".tmp";
        using (var stream = File.Create(temp))
        {
            JsonSerializer.Serialize(stream, items);
            stream.Flush(true);
        }
        if (File.Exists(file)) File.Replace(temp, file, file + ".bak");
        else File.Move(temp, file);
        Items = items;
    }

    public void Dispose() => lease?.Dispose();
}
