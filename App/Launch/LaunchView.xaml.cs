using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
namespace AstralStation.Next;

public sealed partial class LaunchView : UserControl
{
    private sealed record Entry(string Number, GameTask Task, string Detail);
    private readonly LaunchController controller;
    private readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromSeconds(10) };
    private bool library;
    internal bool Managing => library;
    private string cycles = "";

    internal LaunchView(LaunchController controller, bool library)
    {
        this.controller = controller;
        this.library = library;
        InitializeComponent();
        ConfigureLibrary();
        Tabs.SelectedItem = Tabs.Items[library ? 1 : 0];
        Tabs.SelectionChanged += (_, _) =>
        {
            this.library = Tabs.SelectedItem == Tabs.Items[1];
            Refresh();
        };
        Loaded += (_, _) => { controller.Changed += Refresh; clock.Start(); Refresh(); };
        Unloaded += (_, _) => { controller.Changed -= Refresh; clock.Stop(); };
        clock.Tick += (_, _) => { if (cycles != Cycles()) Refresh(); };
        SizeChanged += (_, _) => ArrangeBody();
    }

    private string Cycles() => string.Join(',', controller.Items.Select(t => t.Done));
    private void ArrangeBody()
    {
        bool compact = ActualWidth < 610 || ActualHeight < 410;
        Summary.Visibility = library ? Visibility.Collapsed : Visibility.Visible;
        Summary.Orientation = compact ? Orientation.Horizontal : Orientation.Vertical;
        Summary.Width = compact ? double.NaN : Math.Clamp(ActualWidth * .26, 176, 260);
        Dial.Width = Dial.Height = Math.Clamp(ActualWidth * .19, 132, 184);
        Grid.SetColumnSpan(Summary, compact ? 2 : 1);
        Summary.HorizontalAlignment = HorizontalAlignment.Center;
        Summary.VerticalAlignment = compact ? VerticalAlignment.Top : VerticalAlignment.Center;
        Dial.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        ListArea.BorderThickness = library ? new Thickness(0) :
            compact ? new Thickness(0,1,0,0) : new Thickness(1,0,0,0);
        ListArea.Padding = new Thickness(compact || library ? 0 : 16, compact && !library ? 6 : 0, 0, 0);
        Grid.SetColumn(ListArea, compact || library ? 0 : 1);
        Grid.SetColumnSpan(ListArea, compact || library ? 2 : 1);
        ListArea.Margin = new Thickness(0, compact && !library ? 42 : 0, 0, 0);
    }

    private void Refresh()
    {
        cycles = Cycles();
        Create.IsEnabled = controller.Writable;
        ArrangeBody();
        Notice.Text = controller.Error ?? "";
        Notice.Visibility = controller.Error is null ? Visibility.Collapsed : Visibility.Visible;
        var items = controller.Items.Where(t => library || t.Scheduled).ToList();
        int done = items.Count(t => t.Done);
        Count.Text = $"{done} / {items.Count}  已完成";
        bool complete = items.Count > 0 && done == items.Count;
        Caption.Text = items.Count == 0 ? "暂无安排" : controller.Paused ? "已暂停" :
            controller.Busy ? "运行中" : complete ? "已完成" : "待启动";
        Ring.Visibility = done == 0 ? Visibility.Collapsed : Visibility.Visible;
        Ring.StrokeDashArray = new DoubleCollection { 55 * Math.PI * done / Math.Max(1, items.Count), 200 };
        var brush = (Brush)Application.Current.Resources[complete ? "SystemFillColorSuccessBrush" : "AccentFillColorDefaultBrush"];
        Ring.Stroke = brush;
        Caption.Foreground = complete ? brush : (Brush)Application.Current.Resources["TextFillColorPrimaryBrush"];
        Run.IsEnabled = controller.Paused || controller.QueueMode || (controller.Writable && done < items.Count);
        Run.Content = controller.Paused ? "继续安排" : controller.QueueMode ? "暂停安排" : "开始安排";
        Rows.CanReorderItems = Rows.CanDragItems = library && controller.Writable;
        var entries = items.Select((t, i) => new Entry($"{i+1:00}", t, Detail(t))).ToList();
        if (!entries.SequenceEqual(Rows.Items.Cast<Entry>()))
        {
            var id = (Rows.SelectedItem as Entry)?.Task.Id;
            Rows.ItemsSource = new System.Collections.ObjectModel.ObservableCollection<Entry>(entries);
            Rows.SelectedItem = entries.FirstOrDefault(e => e.Task.Id == id);
        }
        Empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyIcon.Glyph = library ? "\uE8B7" : "\uE8FD";
        EmptyTitle.Text = library ? "任务库为空" : "暂无启动任务";
    }

    private string Detail(GameTask task)
    {
        string status = controller.Current == task.Id ? controller.State :
            library ? task.Scheduled ? $"等待 {task.Delay} 秒" : "未安排" : task.Done ? "已完成" : "待启动";
        return $"{status}（重置时间：{task.Reset:hh\\:mm}）";
    }

    private async void RunPlan(object sender, RoutedEventArgs e)
    {
        if (controller.QueueMode || controller.Paused) controller.Pause();
        else await controller.RunAsync();
    }

    private void LoadIcon(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        if (args.NewValue is Entry row) GameVisual.Load((Image)sender, row.Task.File);
    }

    private void BindPath(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        if (args.NewValue is Entry row) GameVisual.BindPath((TextBlock)sender, row.Task.File);
    }
}
