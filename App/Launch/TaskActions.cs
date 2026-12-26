using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AstralStation.Next;

public sealed partial class LaunchView
{
    private async void AddTask(object sender, RoutedEventArgs args) => await Edit(null);

    private async void AutoAdd(object sender, RoutedEventArgs args)
    {
        var selected = await Recommendations.Choose(XamlRoot, controller.Items);
        if (selected.Length > 0 && IsLoaded)
            controller.Change(list => { list.AddRange(selected); return true; });
    }

    private async Task Edit(GameTask? task, string? file = null)
    {
        if (!controller.Writable) return;
        var editor = new TaskEditor(task);
        if (file != null) editor.Seed(file);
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
            if (task == null && controller.Items.Any(t => t.File.Equals(result.File,StringComparison.OrdinalIgnoreCase) && t.Arguments == result.Arguments && t.Directory.Equals(result.Directory,StringComparison.OrdinalIgnoreCase)))
            { editor.ShowError("相同的启动配置已存在"); return; }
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
        ShowActions(button,row.Task);
    }

    private void ShowActions(FrameworkElement button, GameTask task)
    {
        var menu = new MenuFlyout { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedRight };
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
        Option("复制路径", () => CopyPath(task));
        Option("打开所在目录", () => Folder(task));
        Option(task.IsSkipped || controller.Failed(task) ? "重试" : "立即启动", () => _ = controller.RunAsync(task), !controller.Busy || controller.Waiting);
        if (task.Scheduled && !task.Done && !task.IsSkipped) Option("跳过本周期", () => controller.Skip(task), controller.Current != task.Id || controller.Waiting);
        Option("重置全部进度", async () => {
            var confirm = new ContentDialog { XamlRoot = XamlRoot, Title = "暂停安排并重置全部进度？", PrimaryButtonText = "重置", CloseButtonText = "取消" };
            if (await confirm.ShowAsync() == ContentDialogResult.Primary) controller.Reset();
        });
        Option("编辑任务", async () => await Edit(task), controller.Current != task.Id || controller.Waiting);
        if (controller.Current != task.Id || controller.Waiting) Option(task.Done ? "重置进度" : "标记完成", () => Replace(task with { Skipped = null, Completed = task.Done ? null : task.Cycle(DateTime.Now) }));
        Option(task.Scheduled ? "移出安排" : "加入安排", () => Replace(task with { Scheduled = !task.Scheduled }));
        if (library)
        {
            int index = controller.Items.ToList().IndexOf(task);
            Option("复制任务", () => Duplicate(task));
            Option("上移", () => Move(task,-1), index > 0);
            Option("下移", () => Move(task,1), index >= 0 && index + 1 < controller.Items.Count);
            Option("删除任务", async () => await Delete(task), controller.Current != task.Id || controller.Waiting);
        }
        menu.ShowAt(button);
    }
}
