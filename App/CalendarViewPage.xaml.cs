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
    private DateOnly month = CalendarRange.Month(Now);
    private DateOnly? selected = Now;
    private HashSet<DateOnly> recorded = [];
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
            bool narrow = ActualWidth < 700;
            Daily.BorderThickness = narrow ? new(0,1,0,0) : new(1,0,0,0);
            Daily.Padding = narrow ? new(0,12,0,0) : new(12,0,0,0);
            MonthPanel.Margin = narrow ? new(0) : new(0,0,12,0);
            Grid.SetRow(Daily, narrow ? 1 : 0);
            Grid.SetColumn(Daily, narrow ? 0 : 1);
            Grid.SetColumnSpan(Daily, narrow ? 2 : 1);
            Grid.SetColumnSpan(MonthPanel, narrow ? 2 : 1);
        };
    }

    private static DateOnly Now => DateOnly.FromDateTime(DateTime.Now);
    private static Brush BrushFor(string name) => (Brush)Application.Current.Resources[name];
    private void Previous(object sender, RoutedEventArgs args)
    {
        if (data != null && month > data.Earliest) ChangeMonth(month.AddMonths(-1));
    }

    private void NextMonth(object sender, RoutedEventArgs args)
    {
        if (month < CalendarRange.Month(Now)) ChangeMonth(month.AddMonths(1));
    }

    private void Today(object sender, RoutedEventArgs args) => ChangeMonth(CalendarRange.Month(Now));

    private void ChangeMonth(DateOnly target)
    {
        month = target;
        selected = null;
        recorded.Clear();
        expanded.Clear();
        painted = default;
        BackMonth.IsEnabled = Forward.IsEnabled = false;
        Reload();
    }

    private void Select(DateOnly date)
    {
        if (CalendarRange.Month(date) != month || !CalendarRange.CanSelect(date, Now, recorded) || date == selected) return;
        selected = date;
        expanded.Clear();
        if (data != null) Paint(data);
    }

    private void Paint(HistoryMonth result)
    {
        recorded = result.Rows.Select(r => r.Record.Day).ToHashSet();
        selected = CalendarRange.Selection(month, Now, selected, recorded);
        BackMonth.IsEnabled = month > result.Earliest;
        Forward.IsEnabled = month < CalendarRange.Month(Now);
        GoToday.IsEnabled = selected != Now;
        RenderMonth(recorded);
        RenderDay(result.Rows.Where(r => r.Record.Day == selected).OrderBy(r => r.Record.Start).ToList());
    }

    private async void Reload()
    {
        if (reading) return;
        reading = true;
        var today = Now;
        if (painted != default && painted != today && selected == painted)
        {
            month = CalendarRange.Month(today);
            selected = today;
            expanded.Clear();
        }
        var date = month;
        try
        {
            var result = await Task.Run(() => history.Read(date, today));
            if (!IsLoaded || date != month) return;
            if (month < result.Earliest || month > CalendarRange.Month(today))
            {
                ChangeMonth(CalendarRange.Month(today));
                return;
            }
            if (painted == today && data != null && data.Earliest == result.Earliest && data.Skipped == result.Skipped && data.Rows.SequenceEqual(result.Rows)) return;
            painted = today;
            data = result;
            Error.Visibility = result.Skipped == 0 ? Visibility.Collapsed : Visibility.Visible;
            Error.Text = $"有 {result.Skipped} 份记录无法读取";
            if (result.Skipped > 0) Journal.Warn("日历", Error.Text);
            Paint(result);
        }
        catch (Exception ex)
        {
            painted = default;
            GoToday.IsEnabled = true;
            Error.Text = ex.Message;
            Journal.Error("日历", "加载失败", ex);
            Error.Visibility = Visibility.Visible;
        }
        finally
        {
            reading = false;
            if (date != month && IsLoaded) Reload();
        }
    }

    private void RenderMonth(HashSet<DateOnly> dates)
    {
        var start = month;
        Month.Text = $"{start.Year} 年 {start.Month} 月";
        int offset = ((int)start.DayOfWeek + 6) % 7;
        int count = DateTime.DaysInMonth(start.Year, start.Month);
        int weeks = (offset + count + 6) / 7;
        for (int week = 5; week <= 6; week++)
            Days.RowDefinitions[week].Height = week <= weeks ? new(33) : GridLength.Auto;
        Days.Children.Clear();
        void Put(FrameworkElement element, int i)
        {
            Grid.SetColumn(element, i % 7);
            Grid.SetRow(element, i / 7);
            Days.Children.Add(element);
        }
        for (int i = 0; i < 7; i++)
            Put(new TextBlock { Text = "一二三四五六日"[i].ToString(), HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = BrushFor("TextFillColorSecondaryBrush"), FontSize = 12 }, i);
        for (int i = 0; i < count; i++)
        {
            var date = start.AddDays(i);
            bool chosen = date == selected;
            bool enabled = CalendarRange.CanSelect(date, Now, dates);
            var color = !enabled ? BrushFor("TextFillColorDisabledBrush") : chosen ? BrushFor("TextOnAccentFillColorPrimaryBrush") : BrushFor(date == Now ? "AccentTextFillColorPrimaryBrush" : "TextFillColorPrimaryBrush");
            var label = new Grid { Width = 32, Height = 32 };
            label.Children.Add(new TextBlock { Text = date.Day.ToString(), Foreground = color,
                FontWeight = Microsoft.UI.Text.FontWeights.Normal,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            if (dates.Contains(date))
                label.Children.Add(new Border { Height = 4, Width = 4, CornerRadius = new(2), Background = chosen ? color : BrushFor("AccentTextFillColorPrimaryBrush"),
                    VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0,0,0,2), HorizontalAlignment = HorizontalAlignment.Center });
            var button = new Button { Content = label, Padding = new(0), Style = (Style)Application.Current.Resources[chosen ? "AccentButtonStyle" : "SubtleButtonStyle"], CornerRadius = new(18), BorderThickness = new(0),
                MinWidth = 0, MinHeight = 0, IsEnabled = enabled, HorizontalAlignment = HorizontalAlignment.Center };
            AutomationProperties.SetName(button, $"{date:M月d日}" + (dates.Contains(date) ? " 有记录" : ""));
            button.Click += (_, _) => Select(date);
            Put(button, 7 + offset + i);
        }
    }

    private void RenderDay(List<Interval> rows)
    {
        DateLabel.Text = selected?.ToString("M 月 d 日（ddd）", CultureInfo.GetCultureInfo("zh-CN")) ?? Month.Text;
        Empty.Text = selected == null ? "本月暂无运行记录" : "当天暂无运行记录";
        Total.Text = History.Format(History.Duration(rows));
        double offset = CalendarScroll.VerticalOffset;
        Groups.Children.Clear();
        var groups = rows.GroupBy(r => r.Record.File, StringComparer.OrdinalIgnoreCase).ToList();
        Summary.Text = $"{groups.Count} 个程序（{rows.Count} 次运行）";
        Summary.Visibility = Totals.Visibility = groups.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        Empty.Visibility = groups.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var group in groups.OrderByDescending(g => History.Duration(g)))
            Groups.Children.Add(DailyRuns.Create(group, selected!.Value, expanded));
        if (offset > 0) DispatcherQueue.TryEnqueue(() => CalendarScroll.ChangeView(null,offset,null,true));
    }
}
