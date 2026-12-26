using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace AstralStation.Next;

internal static class Recommendations
{
    internal static CheckBox Option(GameTask task)
    {
        var row = new Grid { ColumnSpacing = 12, Padding = new(4,6,0,6) };
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new());
        row.Children.Add(GameVisual.Icon(task.File, 40));
        var info = new StackPanel { Spacing = 4 };
        Grid.SetColumn(info, 1);
        var title = new TextBlock { FontSize = 16, TextWrapping = TextWrapping.Wrap };
        title.Inlines.Add(new Run { Text = task.Name, FontWeight = Microsoft.UI.Text.FontWeights.Normal });
        title.Inlines.Add(new Run { Text = $" （重置时间：{task.Reset:hh\\:mm}）", FontSize = 12,
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"] });
        info.Children.Add(title);
        info.Children.Add(GameVisual.PathLabel(task.File));
        row.Children.Add(info);
        var option = new CheckBox { Content = row, Tag = task, IsChecked = true,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(option, $"{task.Name}，重置时间 {task.Reset:hh\\:mm}");
        return option;
    }

    public static async Task<GameTask[]> Choose(XamlRoot root, IEnumerable<GameTask> existing, bool monitoring = false)
    {
        var known = existing.Select(t => t.File).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var options = new List<CheckBox>();
        var list = new StackPanel { Spacing = 10 };
        var note = new TextBlock { Text = "正在查找游戏…" };
        var scroll = new ScrollViewer { Content = list, Width = Math.Clamp(root.Size.Width - 110, 260, 440),
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        DialogLayout.Track(scroll, size => {
            scroll.MaxHeight = Math.Clamp(size.Height - 200, 120, 380);
            scroll.Width = Math.Clamp(size.Width - 110, 260, 440);
        });
        var dialog = new ContentDialog { XamlRoot = root, Title = "建议添加", Content = scroll,
            CloseButtonText = "关闭", IsPrimaryButtonEnabled = false };
        list.Children.Add(note);
        using var stop = new CancellationTokenSource();
        var token = stop.Token;
        dialog.Closing += (_,_) => stop.Cancel();
        dialog.Opened += async (_, _) =>
        {
            try
            {
                var matches = await Task.Run(() => GameDiscovery.Find(token,monitoring),token);
                if (!dialog.IsLoaded) return;
                Journal.Info("游戏识别", $"识别到 {matches.Length} 项");
                foreach (var task in matches.Where(t => known.Add(t.File)))
                {
                    var choice = Option(task);
                    choice.Click += (_, _) => dialog.IsPrimaryButtonEnabled = options.Any(c => c.IsChecked == true);
                    options.Add(choice);
                    list.Children.Add(choice);
                }
                if (options.Count == 0) { note.Text = "未发现可添加的游戏"; return; }
                note.Visibility = Visibility.Collapsed;
                dialog.PrimaryButtonText = "添加";
                dialog.CloseButtonText = "取消";
                dialog.IsPrimaryButtonEnabled = true;
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { note.Text = "查找失败"; Journal.Error("游戏识别", note.Text, ex); }
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary
            ? options.Where(c => c.IsChecked == true).Select(c => (GameTask)c.Tag).ToArray() : [];
    }
}
