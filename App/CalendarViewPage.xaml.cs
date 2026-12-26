using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Globalization;

namespace AstralStation.Next;

public sealed partial class CalendarViewPage : UserControl
{
    private readonly History history = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(10) };
    private readonly HashSet<string> expanded = new(StringComparer.OrdinalIgnoreCase);
    private DateOnly selected = DateOnly.FromDateTime(DateTime.Now);
    private DateOnly painted;
    private HistoryMonth? data;
    private bool reading;

    public CalendarViewPage()
    {
        InitializeComponent();
        Loaded += (_, _) => { timer.Start(); Reload(); };
        Unloaded += (_, _) => timer.Stop();
        timer.Tick += (_, _) => Reload();
        SizeChanged += (_, _) =>
        {
            bool narrow = ActualWidth < 670;
            Grid.SetRow(Daily, narrow ? 1 : 0);
            Grid.SetColumn(Daily, narrow ? 0 : 1);
            Grid.SetColumnSpan(Daily, narrow ? 2 : 1);
            Grid.SetColumnSpan(MonthPanel, narrow ? 2 : 1);
        };
    }

    private static DateOnly Now => DateOnly.FromDateTime(DateTime.Now);
    private static Brush BrushFor(string name) => (Brush)Application.Current.Resources[name];
    private static string Duration(TimeSpan span) => $"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}";
    private void Previous(object sender, RoutedEventArgs args) => Select(selected.AddMonths(-1));
    private void NextMonth(object sender, RoutedEventArgs args) => Select(selected.AddMonths(1));
    private void Today(object sender, RoutedEventArgs args) => Select(Now);
    private void Select(DateOnly date)
    {
        selected = date > Now ? Now : date;
        expanded.Clear();
        painted = default;
        Reload();
    }

    private async void Reload()
    {
        if (reading) return;
        reading = true;
        var date = selected;
        try
        {
            var result = await Task.Run(() => history.Read(date));
            if (!IsLoaded || date != selected) return;
            if (painted == Now && data != null && data.Skipped == result.Skipped && data.Rows.SequenceEqual(result.Rows)) return;
            painted = Now;
            data = result;
            Error.Visibility = result.Skipped == 0 ? Visibility.Collapsed : Visibility.Visible;
            Error.Text = $"有 {result.Skipped} 份记录无法读取";
            if (result.Skipped > 0) Journal.Warn("日历", Error.Text);
            RenderMonth(result.Rows.Select(r => r.Record.Day).ToHashSet());
            RenderDay(result.Rows.Where(r => r.Record.Day == date).OrderBy(r => r.Record.Start).ToList());
        }
        catch (Exception ex)
        {
            painted = default;
            Error.Text = ex.Message;
            Journal.Error("日历", "加载失败", ex);
            Error.Visibility = Visibility.Visible;
        }
        finally
        {
            reading = false;
            if (date != selected && IsLoaded) Reload();
        }
    }

    private void RenderMonth(HashSet<DateOnly> dates)
    {
        var start = new DateOnly(selected.Year, selected.Month, 1);
        Month.Text = $"{start.Year} 年 {start.Month} 月";
        Forward.IsEnabled = start.AddMonths(1) <= Now;
        Days.Children.Clear();
        void Put(FrameworkElement element, int i)
        {
            Grid.SetColumn(element, i % 7);
            Grid.SetRow(element, i / 7);
            Days.Children.Add(element);
        }
        for (int i = 0; i < 7; i++)
            Put(new TextBlock { Text = "一二三四五六日"[i].ToString(), HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = BrushFor("Muted"), FontSize = 12 }, i);
        int offset = ((int)start.DayOfWeek + 6) % 7;
        for (int i = 0; i < DateTime.DaysInMonth(start.Year, start.Month); i++)
        {
            var date = start.AddDays(i);
            bool chosen = date == selected;
            var color = chosen ? new SolidColorBrush(Microsoft.UI.Colors.White) : BrushFor(date == Now ? "Iris" : "Ink");
            var label = new Grid { Width = 34, Height = 34 };
            label.Children.Add(new TextBlock { Text = date.Day.ToString(), Foreground = color,
                FontWeight = date == Now || chosen ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            if (dates.Contains(date))
                label.Children.Add(new Border { Height = 4, Width = 4, CornerRadius = new(2), Background = chosen ? color : BrushFor("Iris"),
                    VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0,0,0,2), HorizontalAlignment = HorizontalAlignment.Center });
            var button = new Button { Content = label, Padding = new(0), CornerRadius = new(11), BorderThickness = new(0),
                IsEnabled = date <= Now, HorizontalAlignment = HorizontalAlignment.Center,
                Background = chosen ? BrushFor("Iris") : new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
            AutomationProperties.SetName(button, $"{date:M月d日}" + (dates.Contains(date) ? " 有记录" : ""));
            button.Click += (_, _) => Select(date);
            Put(button, 7 + offset + i);
        }
    }

    private void RenderDay(List<Interval> rows)
    {
        DateLabel.Text = selected.ToString("M 月 d 日  ddd", CultureInfo.GetCultureInfo("zh-CN"));
        Total.Text = Duration(History.Duration(rows));
        Groups.Children.Clear();
        var groups = rows.GroupBy(r => r.Record.File, StringComparer.OrdinalIgnoreCase).ToList();
        Summary.Text = $"{groups.Count} 个程序   ·   {rows.Count} 次运行";
        Empty.Visibility = groups.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var group in groups)
        {
            var panel = new StackPanel { Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255,247,248,252)),
                CornerRadius = new(14) };
            var header = new Grid { ColumnSpacing = 10 };
            header.ColumnDefinitions.Add(new());
            header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            var names = new StackPanel { Spacing = 4 };
            names.Children.Add(new TextBlock { Text = group.First().Record.Name, TextTrimming = TextTrimming.CharacterEllipsis,
                FontSize = 16, Foreground = BrushFor("Ink"), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            names.Children.Add(new TextBlock { Text = group.Key, FontSize = 12, Foreground = BrushFor("Muted"),
                TextTrimming = TextTrimming.CharacterEllipsis });
            ToolTipService.SetToolTip(names, group.Key);
            header.Children.Add(names);
            var metrics = new StackPanel { Spacing = 3 };
            metrics.Children.Add(new TextBlock { Text = Duration(History.Duration(group)), FontFamily = new("Consolas"), FontSize = 16 });
            metrics.Children.Add(new TextBlock { Text = $"{group.Count()} 次", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right,
                Foreground = BrushFor("Muted") });
            Grid.SetColumn(metrics, 1);
            header.Children.Add(metrics);
            var arrow = new FontIcon { FontSize = 12 };
            Grid.SetColumn(arrow, 2);
            header.Children.Add(arrow);
            var toggle = new Button { Content = header, Padding = new(16,15,16,15), Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new(0), CornerRadius = new(14), HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch };
            panel.Children.Add(toggle);
            var parts = new StackPanel { Padding = new(16,0,16,14), Spacing = 10 };
            foreach (var interval in group)
            {
                var item = interval.Record;
                string Format(DateTimeOffset t) => t.ToString(DateOnly.FromDateTime(t.DateTime) == selected ? "HH:mm:ss" : "MM/dd HH:mm:ss");
                var row = new Grid { ColumnSpacing = 8 };
                row.ColumnDefinitions.Add(new());
                row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
                row.Children.Add(new TextBlock { Text = $"{Format(item.Start)} – {(interval.Active ? "运行中" : Format(item.End))}",
                    TextWrapping = TextWrapping.Wrap, Foreground = BrushFor("Muted"), FontSize = 13 });
                var duration = new TextBlock { Text = Duration(item.End - item.Start), FontFamily = new("Consolas"), Foreground = BrushFor("Iris") };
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
            Groups.Children.Add(panel);
        }
    }
}
