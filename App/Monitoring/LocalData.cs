using System.Text.Json;

namespace AstralStation.Next;

internal sealed record Preferences
{
    public bool Monitor { get; init; }
    public string? LinkedGame { get; init; }
    public bool Login { get; init; }
    public bool Tray { get; init; }
    public bool CloseToTray { get; init; }
    public int ExitSeconds { get; init; } = 15;
    public bool AutoExit { get; init; }
    public GameTask[] Extra { get; init; } = [];
    public static Preferences Read()
    {
        try { return LocalData.Read<Preferences>("settings.json") ?? new(); }
        catch (System.Text.Json.JsonException)
        {
            var previous = LocalData.Read<Preferences>("settings.json.bak");
            if (previous == null) throw;
            Journal.Warn("设置","使用上次有效备份");
            return previous;
        }
    }
    public void Save() => LocalData.Write("settings.json", this);
}

internal static class LocalData
{
    public static readonly string Root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AstralStationNext");

    public static T? Read<T>(string relative) where T : class
    {
        string path = Path.Combine(Root, relative);
        if (!File.Exists(path)) return null;
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        return JsonSerializer.Deserialize<T>(file) ?? throw new InvalidDataException("数据文件为空");
    }

    public static void Write<T>(string relative, T data)
    {
        var file = Path.Combine(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string temp = file + ".tmp";
        using (var stream = File.Create(temp)) JsonSerializer.Serialize(stream, data);
        if (relative == "settings.json" && File.Exists(file)) File.Replace(temp,file,file+".bak");
        else File.Move(temp, file, true);
    }
}
