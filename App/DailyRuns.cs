using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AstralStation.Next;

internal static class DailyRuns
{
    private static Brush BrushFor(string name) => (Brush)Application.Current.Resources[name];

    public static FrameworkElement Create(IGrouping<string, Interval> group, DateOnly selected, HashSet<string> expanded)
    {
        var panel = new StackPanel();
        var header = new Grid { ColumnSpacing = 10 };
        header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        header.Children.Add(GameVisual.Icon(group.Key, 36));
        header.ColumnDefinitions.Add(new());
        header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var names = new StackPanel { Spacing = 4 };
        names.Children.Add(new TextBlock { Text = group.First().Record.Name, TextTrimming = TextTrimming.CharacterEllipsis,
            FontSize = 15, Foreground = BrushFor("TextFillColorPrimaryBrush"), FontWeight = Microsoft.UI.Text.FontWeights.Normal });
        names.Children.Add(GameVisual.PathLabel(group.Key));
        Grid.SetColumn(names, 1);
        header.Children.Add(names);
        var metrics = new StackPanel { Spacing = 3 };
        metrics.Children.Add(new TextBlock { Text = History.Format(History.Duration(group)), FontWeight = Microsoft.UI.Text.FontWeights.Normal, FontSize = 15, HorizontalAlignment = HorizontalAlignment.Right });
        metrics.Children.Add(new TextBlock { Text = group.Any(i=>i.Active) ? $"运行中（{group.Count()} 次）" : $"{group.Count()} 次运行", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right,
            Foreground = BrushFor("TextFillColorSecondaryBrush") });
        Grid.SetColumn(metrics, 2);
        header.Children.Add(metrics);
        var arrow = new FontIcon { FontSize = 12 };
        Grid.SetColumn(arrow, 3);
        header.Children.Add(arrow);
        var toggle = new Button { Content = header, Padding = new(6,8,6,8), Style = (Style)Application.Current.Resources["SubtleButtonStyle"],
            BorderThickness = new(0), CornerRadius = new(8), HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch };
        var menu = new MenuFlyout();
        void Action(string text,Action invoke)
        {
            var option = new MenuFlyoutItem { Text = text };
            option.Click += (_,_) =>
            {
                try { invoke(); }
                catch(Exception ex) { Journal.Error("日历","记录操作失败",ex); }
            };
            menu.Items.Add(option);
        }
        void Copy(string text)
        {
            var pack = new Windows.ApplicationModel.DataTransfer.DataPackage();
            pack.SetText(text);
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(pack);
        }
        Action("复制完整记录", () => Copy(string.Join(Environment.NewLine,
            group.Select(i => $"{i.Record.Name}  {i.Record.Start:yyyy-MM-dd HH:mm:ss} — {i.Record.End:yyyy-MM-dd HH:mm:ss}  {History.Format(i.Record.End-i.Record.Start)}  {group.Key}"))));
        Action("复制路径", () => Copy(group.Key));
        Action("打开所在目录", () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.GetDirectoryName(group.Key)!) { UseShellExecute = true })?.Dispose());
        toggle.ContextFlyout = menu;
        panel.Children.Add(toggle);
        var parts = new StackPanel { Padding = new(52,0,28,10), Spacing = 6 };
        foreach (var interval in group)
        {
            var item = interval.Record;
            string Format(DateTimeOffset t) => t.ToString(DateOnly.FromDateTime(t.DateTime) == selected ? "HH:mm:ss" : "MM/dd HH:mm:ss");
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new());
            row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            row.Children.Add(new TextBlock { Text = $"{Format(item.Start)} – {(interval.Active ? "运行中" : Format(item.End))}",
                TextWrapping = TextWrapping.Wrap, Foreground = BrushFor("TextFillColorSecondaryBrush"), FontSize = 13 });
            var duration = new TextBlock { Text = History.Format(item.End - item.Start), FontSize = 13, Foreground = BrushFor("TextFillColorSecondaryBrush") };
            Grid.SetColumn(duration, 1);
            row.Children.Add(duration);
            parts.Children.Add(row);
        }
        void Update()
        {
            bool show = expanded.Contains(group.Key);
            parts.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            arrow.Glyph = show ? "\uE70E" : "\uE70D";
        }
        toggle.Click += (_, _) => { if (!expanded.Remove(group.Key)) expanded.Add(group.Key); Update(); };
        Update();
        panel.Children.Add(parts);
        return panel;
    }
}
