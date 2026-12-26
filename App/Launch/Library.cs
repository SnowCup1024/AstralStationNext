using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace AstralStation.Next;

public sealed partial class LaunchView
{
    private void ConfigureLibrary()
    {
        Rows.DragOver += (_, e) =>
        {
            if (library && controller.Writable && e.DataView.Contains(StandardDataFormats.StorageItems))
            { e.AcceptedOperation = DataPackageOperation.Copy; e.Handled = true; }
        };
        Rows.Drop += async (_, e) =>
        {
            if (!library || !controller.Writable || !e.DataView.Contains(StandardDataFormats.StorageItems)) return;
            e.Handled = true;
            try
            {
                foreach (var file in (await e.DataView.GetStorageItemsAsync()).OfType<Windows.Storage.StorageFile>())
                    if (IsLoaded && library) await Edit(null, file.Path);
            }
            catch(Exception ex) { Failure(ex); }
        };
        Rows.DragItemsCompleted += (_,e) =>
        {
            if (!library) return;
            var ids = Rows.Items.Cast<Entry>().Select(x => x.Task.Id).ToArray();
            controller.Change(list => {
                var map = list.ToDictionary(t => t.Id);
                if (map.Count != ids.Length || ids.Any(id => !map.ContainsKey(id))) return false;
                list.Clear();
                list.AddRange(ids.Select(id => map[id]));
                return true;
            });
            Refresh();
        };
        Rows.KeyDown += Keys;
    }

    private void Failure(Exception ex)
    {
        Notice.Text = ex.Message;
        Notice.Visibility = Visibility.Visible;
        Journal.Error("任务库","操作失败",ex);
    }

    private void ContextRow(object sender, RightTappedRoutedEventArgs e)
    {
        var element = (FrameworkElement)sender;
        if (element.DataContext is not Entry row) return;
        Rows.SelectedItem = row;
        e.Handled = true;
        ShowActions(element, row.Task);
    }

    private async void DoubleRow(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not Entry row) return;
        e.Handled = true;
        if (!library) { await controller.RunAsync(row.Task); return; }
        if (controller.Current != row.Task.Id || controller.Waiting) await Edit(row.Task);
    }

    private async void Keys(object sender, KeyRoutedEventArgs e)
    {
        if (Rows.SelectedItem is not Entry row) return;
        var t = row.Task;
        bool ctrl = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        e.Handled = true;
        if (e.Key == VirtualKey.Escape) Rows.SelectedItem = null;
        else if (e.Key == VirtualKey.Application) ShowActions(Rows,t);
        else if (ctrl && e.Key == VirtualKey.C) CopyPath(t);
        else if (!library && e.Key == VirtualKey.Enter) await controller.RunAsync(t);
        else if (!library || !controller.Writable) e.Handled = false;
        else if (controller.Current == t.Id && !controller.Waiting) return;
        else if (e.Key is VirtualKey.F2 or VirtualKey.Enter) await Edit(t);
        else if (e.Key == VirtualKey.Delete) await Delete(t);
        else if (ctrl && e.Key == VirtualKey.D) Duplicate(t);
        else if (ctrl && e.Key == VirtualKey.Up) Move(t,-1);
        else if (ctrl && e.Key == VirtualKey.Down) Move(t,1);
        else e.Handled = false;
    }

    private void CopyPath(GameTask t)
    {
        try { var data = new DataPackage(); data.SetText(t.File); Clipboard.SetContent(data); }
        catch(Exception ex) { Failure(ex); }
    }
    private void Folder(GameTask t)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.GetDirectoryName(t.File)!) { UseShellExecute = true })?.Dispose(); }
        catch(Exception ex) { Failure(ex); }
    }
    private void Move(GameTask t,int delta) => controller.Change(list =>
    {
        int i = list.FindIndex(x => x.Id == t.Id);
        if (i < 0 || i + delta < 0 || i + delta >= list.Count) return false;
        (list[i],list[i+delta]) = (list[i+delta],list[i]);
        return true;
    });
    private void Duplicate(GameTask t) => controller.Change(list =>
    {
        list.Add(t with { Id = Guid.NewGuid(), Name = t.Name+"（副本）", Scheduled = false, Completed = null, Skipped = null });
        return true;
    });
    private async Task Delete(GameTask task)
    {
        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = "删除任务？", Content = task.Name,
            PrimaryButtonText = "删除", CloseButtonText = "取消", DefaultButton = ContentDialogButton.Close };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            controller.Change(list => list.RemoveAll(t => t.Id == task.Id) > 0);
    }
}
