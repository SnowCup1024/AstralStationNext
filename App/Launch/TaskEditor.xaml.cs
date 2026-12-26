using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Diagnostics;
using Windows.Storage.Pickers;

namespace AstralStation.Next;

public sealed partial class TaskEditor : UserControl
{
    private static readonly string[] Extensions = [".exe", ".lnk", ".bat", ".cmd", ".ps1"];
    private readonly GameTask? original;
    private string suggestedName = "", suggestedProcess = "";
    private string[] processes = [];

    internal TaskEditor(GameTask? original)
    {
        this.original = original;
        InitializeComponent();
        Loaded += (_, _) => Fields.MaxHeight = Math.Clamp(XamlRoot.Size.Height - 245, 165, 520);
        Reset.Time = original?.Reset ?? TimeSpan.Zero;
        Delay.Value = original?.Delay ?? 5;
        Timeout.Value = original?.Timeout ?? 15;
        Include.IsOn = original?.Scheduled ?? true;
        if (original is null) return;
        Target.Text = original.File;
        TitleField.Text = original.Name;
        Names.Text = string.Join("; ", original.Processes);
        Arguments.Text = original.Arguments;
        Folder.Text = original.Directory;
        suggestedName = Path.GetFileNameWithoutExtension(original.File);
        suggestedProcess = Path.GetFileNameWithoutExtension(original.File);
    }

    private void FillDefaults(object sender, RoutedEventArgs e) => Suggest();

    private void Suggest()
    {
        string path = Target.Text.Trim().Trim('"');
        if (!Path.IsPathFullyQualified(path)) return;
        string stem = Path.GetFileNameWithoutExtension(path);
        string process = path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? Path.GetFileName(path) : "";
        if (TitleField.Text.Trim() is "" || TitleField.Text == suggestedName) TitleField.Text = stem;
        if (Names.Text.Trim() is "" || Names.Text == suggestedProcess) Names.Text = process;
        suggestedName = stem;
        suggestedProcess = process;
    }

    private async void PickFile(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, App.Handle);
            foreach (var extension in Extensions) picker.FileTypeFilter.Add(extension);
            if (await picker.PickSingleFileAsync() is { } file)
            {
                Target.Text = file.Path;
                Suggest();
            }
        }
        catch (Exception ex) { Journal.Error("任务编辑", "选择文件失败", ex); ShowError("无法打开文件选择器"); }
    }

    private async void PickFolder(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FolderPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, App.Handle);
            picker.FileTypeFilter.Add("*");
            if (await picker.PickSingleFolderAsync() is { } folder) Folder.Text = folder.Path;
        }
        catch (Exception ex) { Journal.Error("任务编辑", "选择目录失败", ex); ShowError("无法打开目录选择器"); }
    }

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

    private void ToggleOptions(object sender, RoutedEventArgs e)
    {
        bool show = Advanced.Visibility == Visibility.Collapsed;
        Advanced.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        Chevron.Glyph = show ? "\uE70E" : "\uE70D";
        if (show) DispatcherQueue.TryEnqueue(() => Advanced.StartBringIntoView());
    }

    internal void ShowError(string message)
    {
        Error.Text = message;
        Error.Visibility = Visibility.Visible;
    }

    internal bool TryRead(out GameTask result)
    {
        result = null!;
        try
        {
            Suggest();
            string path = Target.Text.Trim().Trim('"');
            string folder = Folder.Text.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(path) || !File.Exists(path)
                || !Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException("请选择有效的启动文件");
            if (string.IsNullOrWhiteSpace(TitleField.Text)) throw new InvalidDataException("请输入任务名称");
            var names = Names.Text.Split([';', '；'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(n => n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? n[..^4] : n)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (names.Length == 0 || names.Any(n => string.IsNullOrWhiteSpace(n) || n.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
                throw new InvalidDataException("请输入有效的进程名称");
            if (folder.Length > 0 && (!Path.IsPathFullyQualified(folder) || !Directory.Exists(folder)))
                throw new InvalidDataException("工作目录不存在");
            if (!double.IsInteger(Delay.Value) || !double.IsInteger(Timeout.Value))
                throw new InvalidDataException("等待和超时需填写整数秒");
            var next = new GameTask(TitleField.Text.Trim(), Path.GetFullPath(path), names, Reset.Time,
                Arguments.Text, folder, (int)Delay.Value, (int)Timeout.Value) { Scheduled = Include.IsOn };
            next.Validate();
            result = original is null ? next : next with { Id = original.Id, Completed = original.Completed };
            return true;
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IOException)
        {
            ShowError(ex.Message);
            return false;
        }
    }
}
