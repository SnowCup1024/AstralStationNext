using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;

namespace AstralStation.Next;

public sealed partial class SettingsView : UserControl
{
    internal SettingsView(Desktop desktop, LaunchController controller)
    {
        InitializeComponent();
        Status.Text = App.Version;
        DataPath.Text = LocalData.Root;
        ToolTipService.SetToolTip(DataPath, LocalData.Root);
        Configure(desktop, controller);
    }

    private async void CopyPath(object sender, RoutedEventArgs args)
    {
        try
        {
            StorageError.Visibility = Visibility.Collapsed;
            var data = new DataPackage();
            data.SetText(LocalData.Root);
            Clipboard.SetContent(data);
            CopyGlyph.Glyph = "\uE73E";
            await Task.Delay(1200);
            CopyGlyph.Glyph = "\uE8C8";
        }
        catch (Exception ex) { StorageFailure(ex); }
    }

    private void OpenFolder(object sender, RoutedEventArgs args)
    {
        try
        {
            StorageError.Visibility = Visibility.Collapsed;
            string path = ((Button)sender).Tag is "Logs" ? Path.Combine(LocalData.Root, "Logs") : LocalData.Root;
            Directory.CreateDirectory(path);
            using var folder = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) { StorageFailure(ex); }
    }

    private async void ViewLogs(object sender, RoutedEventArgs args)
    {
        var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = "运行日志", Content = new LogViewer(), CloseButtonText = "关闭" };
        await dialog.ShowAsync();
    }

    private void StorageFailure(Exception ex)
    {
        Journal.Error("数据", "目录操作失败", ex);
        StorageError.Text = ex.Message;
        StorageError.Visibility = Visibility.Visible;
    }

    private Update? available;

    private async void CheckUpdate(object sender, RoutedEventArgs args)
    {
        Check.IsEnabled = false;
        Copy.Visibility = Visibility.Collapsed;
        Copy.Content = "复制发布链接";
        Status.Text = $"{App.Version}   ·   正在检查…";
        try
        {
            var latest = await UpdateService.LatestAsync();
            available = latest?.Number > typeof(App).Assembly.GetName().Version!.Build ? latest : null;
            string result = latest is null ? "暂无发布版本" : available is null ? "已是最新版本" : $"发现 Alpha{available.Number}";
            Status.Text = $"{App.Version}   ·   {result}";
            Journal.Info("更新", result);
            if (available is not null) Copy.Visibility = Visibility.Visible;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            Status.Text = $"{App.Version}   ·   检查失败，请稍后重试";
            Journal.Error("更新", "检查失败", ex);
        }
        finally { Check.IsEnabled = true; }
    }

    private void CopyLink(object sender, RoutedEventArgs args)
    {
        if (available is null) return;
        try
        {
            var data = new DataPackage();
            data.SetText(available.Url);
            Clipboard.SetContent(data);
            Copy.Content = "已复制";
        }
        catch (System.Runtime.InteropServices.COMException) { Copy.Content = "重试复制"; }
    }
}
