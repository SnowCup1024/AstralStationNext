using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace AstralStation.Next;

internal static class Recommendations
{
    public static async Task<GameTask[]> Choose(XamlRoot root, IEnumerable<GameTask> existing)
    {
        var known = existing.Select(t => t.File).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var options = new List<CheckBox>();
        var list = new StackPanel { Spacing = 6, Width = Math.Min(370, root.Size.Width - 100) };
        var note = new TextBlock { Text = "正在查找游戏…" };
        var browse = new Button { Content = "选择游戏目录", IsEnabled = false };
        var scroll = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        DialogLayout.Track(scroll, size => scroll.MaxHeight = Math.Clamp(size.Height - 200, 120, 380));
        var dialog = new ContentDialog { XamlRoot = root, Title = "自动添加", Content = scroll,
            PrimaryButtonText = "添加", CloseButtonText = "取消", IsPrimaryButtonEnabled = false };
        list.Children.Add(note);
        list.Children.Add(browse);
        async Task Find(string? path)
        {
            browse.IsEnabled = false;
            try
            {
                var matches = await Task.Run(() => GameDiscovery.Find(path));
                Journal.Info("游戏识别", $"识别到 {matches.Length} 项");
                foreach (var task in matches.Where(t => known.Add(t.File)))
                {
                    var info = new StackPanel { Spacing = 3, MaxWidth = list.Width - 48 };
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
