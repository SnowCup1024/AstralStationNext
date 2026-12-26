using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace AstralStation.Next;

public sealed partial class LaunchView : UserControl
{
    private sealed record Entry(string Number, GameTask Task, string Detail);
    private readonly LaunchController controller;
    private readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromSeconds(10) };
    private bool library;
    private string cycles = "";

    internal LaunchView(LaunchController controller, bool library)
    {
        this.controller = controller;
        this.library = library;
        InitializeComponent();
        Loaded += (_, _) => { controller.Changed += Refresh; clock.Start(); Refresh(); };
        Unloaded += (_, _) => { controller.Changed -= Refresh; clock.Stop(); };
        clock.Tick += (_, _) => { if (cycles != Cycles()) Refresh(); };
        SizeChanged += (_, _) => ArrangeBody();
    }

    private string Cycles() => string.Join(',', controller.Items.Select(t => t.Done));
    private void ShowPlan(object sender, RoutedEventArgs e) { library = false; Refresh(); }
    private void ShowLibrary(object sender, RoutedEventArgs e) { library = true; Refresh(); }

    private void ArrangeBody()
    {
        bool compact = ActualWidth < 610 || ActualHeight < 410;
        Summary.Visibility = library ? Visibility.Collapsed : Visibility.Visible;
        Summary.Orientation = compact ? Orientation.Horizontal : Orientation.Vertical;
        Summary.Width = compact ? double.NaN : 204;
        Summary.HorizontalAlignment = HorizontalAlignment.Center;
        Summary.VerticalAlignment = compact ? VerticalAlignment.Top : VerticalAlignment.Center;
        Summary.Children[0].Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        CompactCount.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumn(ListArea, compact || library ? 0 : 1);
        Grid.SetColumnSpan(ListArea, compact || library ? 2 : 1);
        ListArea.Margin = new Thickness(0, compact && !library ? 54 : 0, 0, 0);
    }

    private void Refresh()
    {
        cycles = Cycles();
        Create.IsEnabled = controller.Writable;
        ArrangeBody();
        var active = library ? Library : Plan;
        var other = library ? Plan : Library;
        active.Background = new SolidColorBrush(Microsoft.UI.Colors.White);
        active.Foreground = (Brush)Application.Current.Resources["Iris"];
        other.ClearValue(BackgroundProperty);
        other.ClearValue(ForegroundProperty);
        Notice.Text = controller.Error ?? "";
        Notice.Visibility = controller.Error is null ? Visibility.Collapsed : Visibility.Visible;
        var items = controller.Items.Where(t => library || t.Scheduled).ToList();
        int done = items.Count(t => t.Done);
        Count.Text = $"{done} / {items.Count}";
        CompactCount.Text = Count.Text + " 已完成";
        Caption.Text = items.Count == 0 ? "暂无安排" : done == items.Count ? "全部完成" : "已完成";
        Ring.Value = items.Count == 0 ? 0 : 100d * done / items.Count;
        Run.IsEnabled = controller.QueueMode || (controller.Writable && done < items.Count);
        Run.Content = controller.QueueMode ? controller.Paused ? "继续安排" : "暂停安排" : "开始安排";
        Rows.ItemsSource = items.Select((t, i) => new Entry($"{i+1:00}", t, Detail(t))).ToList();
        Empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyIcon.Glyph = library ? "\uE8B7" : "\uE8FD";
        EmptyTitle.Text = library ? "任务库为空" : "暂无启动任务";
    }

    private string Detail(GameTask task)
    {
        string status = controller.Current == task.Id ? controller.State :
            library ? task.Scheduled ? $"等待 {task.Delay} 秒" : "未安排" : task.Done ? "已完成" : "待启动";
        return $"{status}   ·   {task.Reset:hh\\:mm} 重置";
    }

    private async void RunPlan(object sender, RoutedEventArgs e)
    {
        if (controller.QueueMode) controller.Pause();
        else await controller.RunAsync();
    }

    private async void LoadIcon(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        var image = (Image)sender;
        image.Source = null;
        if (image.DataContext is not Entry row) return;
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(row.Task.File);
            using var icon = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, 96);
            if (icon is null) return;
            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(icon);
            if (ReferenceEquals(image.DataContext, row)) image.Source = bitmap;
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    private async void AddTask(object sender, RoutedEventArgs args) => await Edit(null);

    private async void AutoAdd(object sender, RoutedEventArgs args)
    {
        var selected = await Recommendations.Choose(XamlRoot, controller.Items);
        if (selected.Length > 0 && IsLoaded)
            controller.Change(list => { list.AddRange(selected); return true; });
    }

    private async Task Edit(GameTask? task)
    {
        if (!controller.Writable) return;
        var editor = new TaskEditor(task);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot, Title = task is null ? "添加任务" : "编辑任务",
            Content = editor, PrimaryButtonText = task is null ? "添加" : "保存",
            CloseButtonText = "取消"
        };
        dialog.PrimaryButtonClick += (_, e) =>
        {
            e.Cancel = true;
            if (!editor.TryRead(out var result)) return;
            controller.Change(list =>
            {
                if (task is null) list.Add(result);
                else list[list.FindIndex(t => t.Id == task.Id)] = result;
                return true;
            });
            if (controller.Error is { } error) editor.ShowError(error);
            else e.Cancel = false;
        };
        await dialog.ShowAsync();
    }

    private void More(object sender, RoutedEventArgs args)
    {
        var button = (Button)sender;
        if (button.DataContext is not Entry row) return;
        var task = row.Task;
        var menu = new MenuFlyout();
        void Option(string label, Action action, bool enabled = true)
        {
            var item = new MenuFlyoutItem { Text = label, IsEnabled = enabled && controller.Writable };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
        void Replace(GameTask next) => controller.Change(list =>
        {
            int index = list.FindIndex(x => x.Id == task.Id);
            if (index < 0) return false;
            list[index] = next;
            return true;
        });
        Option("立即启动", () => _ = controller.RunAsync(task));
        Option("编辑任务", async () => await Edit(task));
        Option(task.Done ? "重置进度" : "标记完成", () => Replace(task with { Completed = task.Done ? null : task.Cycle(DateTime.Now) }));
        Option(task.Scheduled ? "移出安排" : "加入安排", () => Replace(task with { Scheduled = !task.Scheduled }));
        if (library)
        {
            int index = controller.Items.ToList().IndexOf(task);
            void Move(int offset) => controller.Change(list =>
            {
                list.RemoveAt(index);
                list.Insert(index + offset, task);
                return true;
            });
            Option("上移", () => Move(-1), index > 0);
            Option("下移", () => Move(1), index + 1 < controller.Items.Count);
            Option("删除任务", async () =>
            {
                var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = "删除任务？", Content = task.Name,
                    PrimaryButtonText = "删除", CloseButtonText = "取消", DefaultButton = ContentDialogButton.Close };
                if (await dialog.ShowAsync() == ContentDialogResult.Primary) controller.Change(list => list.Remove(task));
            });
        }
        menu.ShowAt(button);
    }
}
