using Microsoft.UI.Xaml.Controls;
using System.Diagnostics;

namespace AstralStation.Next;

public sealed partial class TaskEditor
{
    private string[] processes = [];

    private async void ListProcesses(object sender, object args)
    {
        Filter.Text = "";
        try
        {
            processes = await Task.Run(() =>
            {
                using var current = Process.GetCurrentProcess();
                int session = current.SessionId;
                var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var process in Process.GetProcesses())
                {
                    using (process)
                    {
                        try
                        {
                            if (process.SessionId == session && !process.HasExited)
                                names.Add(process.ProcessName + ".exe");
                        }
                        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                    }
                }
                return names.ToArray();
            });
            FilterList();
        }
        catch (Exception ex) { Journal.Error("任务编辑", "读取进程失败", ex); ShowError("无法读取进程"); }
    }

    private void FilterChanged(object sender, TextChangedEventArgs e) => FilterList();
    private void FilterList() => Running.ItemsSource =
        processes.Where(p => p.Contains(Filter.Text.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();

    private void ChooseProcess(object sender, ItemClickEventArgs args)
    {
        string name = (string)args.ClickedItem;
        Names.Text = string.IsNullOrWhiteSpace(Names.Text) || Names.Text == suggestedProcess
            ? name : Names.Text.TrimEnd(';', '；', ' ') + "; " + name;
        Chooser.Hide();
    }
}
