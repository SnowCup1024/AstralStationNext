using Microsoft.Win32;
using System.Diagnostics;

namespace AstralStation.Next;

internal static class GameDiscovery
{
    private static readonly (string Name, string Exe)[] Games =
        [("原神", "YuanShen.exe"), ("崩坏：星穹铁道", "StarRail.exe")];

    internal static GameTask[] Scan(IEnumerable<string> roots)
    {
        var results = new Dictionary<string, GameTask>(StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<(string Path, int Depth)>();
        foreach (string root in roots) queue.Enqueue((root, 0));
        while (queue.TryDequeue(out var entry) && visited.Count < 3000)
        {
            try
            {
                string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(entry.Path));
                if (!visited.Add(path) || !Directory.Exists(path) || File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) continue;
                foreach (var game in Games)
                {
                    var file = new FileInfo(Path.Combine(path, game.Exe));
                    if (!file.Exists || file.Length == 0 || file.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
                    results[file.FullName] = new(game.Name, file.FullName, [Path.GetFileNameWithoutExtension(game.Exe)],
                        TimeSpan.FromHours(4), "", "", 5, 15);
                }
                if (entry.Depth >= 4) continue;
                foreach (var dir in Directory.EnumerateDirectories(path).Take(160))
                    queue.Enqueue((dir, entry.Depth + 1));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
        return results.Values.ToArray();
    }

    internal static GameTask[] Find(string? directory) => Scan(directory is null ? Roots() : [directory]);

    private static IEnumerable<string> Roots()
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in Games)
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(game.Exe)))
        {
            using (p)
            try { if (p.MainModule?.FileName is string path) roots.Add(Path.GetDirectoryName(path)!); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        }
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed))
        foreach (string prefix in new[] { "", "Program Files", "Program Files (x86)", "Games", "Game", "游戏" })
        foreach (string name in new[] { "HoYoPlay", "miHoYo Launcher", "miHoYo", "Genshin Impact", "Genshin Impact Game", "Star Rail", "Star Rail Games", "原神", "崩坏：星穹铁道" })
            roots.Add(Path.Combine(drive.Name, prefix, name));
        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
        try
        {
            using var registry = RegistryKey.OpenBaseKey(hive, view);
            using var uninstall = registry.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall");
            foreach (var key in uninstall?.GetSubKeyNames() ?? [])
            {
                using var item = uninstall!.OpenSubKey(key);
                string title = item?.GetValue("DisplayName") as string ?? "";
                if (!new[] { "原神", "星穹铁道", "米哈游", "HoYoPlay", "miHoYo", "Star Rail", "Genshin" }
                    .Any(s => title.Contains(s, StringComparison.OrdinalIgnoreCase))) continue;
                if (item?.GetValue("InstallLocation") is string folder && Path.IsPathFullyQualified(folder.Trim('"')))
                    roots.Add(folder.Trim('"'));
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException) { }
        return roots;
    }
}
