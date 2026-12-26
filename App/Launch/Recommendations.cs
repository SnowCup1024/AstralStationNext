using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;
using System.Diagnostics;
using Windows.Storage.Pickers;

namespace AstralStation.Next;

internal static class Recommendations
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

    public static async Task<GameTask[]> Choose(XamlRoot root, IEnumerable<GameTask> existing)
    {
        var known = existing.Select(t => t.File).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var options = new List<CheckBox>();
        var list = new StackPanel { Spacing = 8, Width = 390 };
        var note = new TextBlock { Text = "正在查找游戏…" };
        var browse = new Button { Content = "选择游戏目录", IsEnabled = false };
        var dialog = new ContentDialog { XamlRoot = root, Title = "自动添加", Content = list,
            PrimaryButtonText = "添加", CloseButtonText = "取消", IsPrimaryButtonEnabled = false };
        list.Children.Add(note);
        list.Children.Add(browse);
        async Task Find(string? path)
        {
            browse.IsEnabled = false;
            try
            {
                var matches = await Task.Run(() => Scan(path is null ? Roots() : [path]));
                Journal.Info("游戏识别", $"识别到 {matches.Length} 项");
                foreach (var task in matches.Where(t => known.Add(t.File)))
                {
                    var info = new StackPanel { Spacing = 3, MaxWidth = 338 };
                    info.Children.Add(new TextBlock { Text = task.Name + "   ·   04:00" });
                    info.Children.Add(new TextBlock { Text = task.File, FontSize = 12, Opacity = .7, TextWrapping = TextWrapping.Wrap });
                    var choice = new CheckBox { Content = info, Tag = task, IsChecked = true };
                    choice.Click += (_, _) => dialog.IsPrimaryButtonEnabled = options.Any(c => c.IsChecked == true);
                    options.Add(choice);
                    list.Children.Insert(list.Children.Count - 1, choice);
                }
                note.Text = "未发现新游戏";
                note.Visibility = options.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                dialog.IsPrimaryButtonEnabled = options.Any(c => c.IsChecked == true);
            }
            catch (Exception ex) { note.Text = "查找失败"; Journal.Error("游戏识别", note.Text, ex); }
            finally { browse.IsEnabled = true; }
        }
        dialog.Opened += async (_, _) => await Find(null);
        browse.Click += async (_, _) =>
        {
            try
            {
                var picker = new FolderPicker();
                picker.FileTypeFilter.Add("*");
                WinRT.Interop.InitializeWithWindow.Initialize(picker, App.Handle);
                if (await picker.PickSingleFolderAsync() is { } folder) await Find(folder.Path);
            }
            catch (Exception) { note.Text = "无法打开目录"; }
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary
            ? options.Where(c => c.IsChecked == true).Select(c => (GameTask)c.Tag).ToArray() : [];
    }
}
