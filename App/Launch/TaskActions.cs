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
