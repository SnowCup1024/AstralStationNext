using Microsoft.UI.Xaml;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace AstralStation.Next;

public sealed partial class TaskEditor
{
    private CancellationTokenSource? identifying;
    private string[] bindings = [];
    private static string Resolve(string path)
    {
        if (!path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return path;
        object? shell = null, shortcut = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true)!)!;
            shortcut = ((dynamic)shell).CreateShortcut(path);
            return (string)((dynamic)shortcut).TargetPath;
        }
        catch (Exception) { return path; }
        finally
        {
            if (shortcut != null) Marshal.ReleaseComObject(shortcut);
            if (shell != null) Marshal.ReleaseComObject(shell);
        }
    }

    private static Dictionary<int,string> SnapshotPaths()
    {
        using var self = Process.GetCurrentProcess();
        var files = new Dictionary<int,string>();
        foreach(var p in Process.GetProcesses())
        {
            using(p)
            try
            {
                if (p.SessionId == self.SessionId && p.MainModule?.FileName is string file) files[p.Id] = file;
            }
            catch(Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
        }
        return files;
    }

    private async void Identify(object sender, RoutedEventArgs args)
    {
        if (identifying != null) { identifying.Cancel(); return; }
        Suggest();
        string file = Target.Text.Trim().Trim('"');
        if (!Path.IsPathFullyQualified(file) || !File.Exists(file) || !Extensions.Contains(Path.GetExtension(file),StringComparer.OrdinalIgnoreCase))
        { ShowError("请选择有效的启动文件"); return; }
        using var stop = identifying = new();
        Discover.Content = "取消识别";
        Target.IsEnabled = Modes.IsEnabled = false;
        Error.Visibility = Visibility.Collapsed;
        try
        {
            var target = Resolve(file);
            var before = await Task.Run(SnapshotPaths);
            stop.Token.ThrowIfCancellationRequested();
            if (!before.Values.Contains(target,StringComparer.OrdinalIgnoreCase))
                LaunchController.Start(new("识别",file,[],TimeSpan.Zero,Arguments.Text,Folder.Text.Trim(),0,15));
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var clock = Stopwatch.StartNew();
            do
            {
                await Task.Delay(750,stop.Token);
                var current = await Task.Run(SnapshotPaths);
                stop.Token.ThrowIfCancellationRequested();
                found.Clear();
                foreach(var (pid,path) in current)
                {
                    if (path.Equals(target,StringComparison.OrdinalIgnoreCase) ||
                        (!before.ContainsKey(pid) && !path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)))
                        found.Add(path);
                }
                if (found.Count > 0 && clock.Elapsed.TotalSeconds >= 3) break;
            } while (clock.Elapsed.TotalSeconds < Math.Clamp(Timeout.Value,3,600));
            if (found.Count == 0) { ShowError("未识别到新进程"); return; }
            var candidates = found.ToArray();
            if (candidates.Length > 1)
            {
                var pick = new Microsoft.UI.Xaml.Controls.MenuFlyout { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.Bottom };
                foreach (var path in candidates)
                {
                    var item = new Microsoft.UI.Xaml.Controls.MenuFlyoutItem { Text = Path.GetFileName(path) };
                    Microsoft.UI.Xaml.Controls.ToolTipService.SetToolTip(item,path);
                    item.Click += (_,_) => Bind(path);
                    pick.Items.Add(item);
                }
                pick.ShowAt(Discover);
            }
            else Bind(candidates[0]);
        }
        catch(OperationCanceledException) { }
        catch(Exception ex) { ShowError(ex.Message); Journal.Error("任务编辑","识别失败",ex); }
        finally
        {
            identifying = null;
            Target.IsEnabled = Modes.IsEnabled = true;
            Discover.Content = "启动并识别进程";
        }
    }

    private void Bind(string path)
    {
        bindings = [path];
        Names.Text = Path.GetFileName(path);
    }
}
