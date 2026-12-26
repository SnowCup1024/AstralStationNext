using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace AstralStation.Next;

public sealed partial class TaskEditor : UserControl
{
    private static readonly string[] Extensions = [".exe", ".lnk", ".bat", ".cmd", ".ps1"];
    private readonly GameTask? original;
    private string suggestedName = "", suggestedProcess = "";

    internal TaskEditor(GameTask? original)
    {
        this.original = original;
        InitializeComponent();
        Target.TextChanged += (_,_) => { if (Target.Text != original?.File) bindings = []; };
        Unloaded += (_,_) => identifying?.Cancel();
        Modes.SelectedItem = Modes.Items[0];
        Modes.SelectionChanged += (_, _) =>
        {
            bool basic = Modes.SelectedItem == Modes.Items[0];
            Basics.Visibility = basic ? Visibility.Visible : Visibility.Collapsed;
            Advanced.Visibility = basic ? Visibility.Collapsed : Visibility.Visible;
            Fields.ChangeView(null, 0, null, true);
        };
        DialogLayout.Track(this, size =>
        {
            Fields.MaxHeight = Math.Clamp(size.Height - 210, 116, 300);
            Width = Math.Clamp(size.Width - 116, 360, 420);
        });
        Reset.Time = original?.Reset ?? TimeSpan.Zero;
        Delay.Value = original?.Delay ?? 5;
        Timeout.Value = original?.Timeout ?? 15;
        Include.IsChecked = original?.Scheduled ?? true;
        if (original is null) return;
        bindings = original.ProcessFiles;
        Target.Text = original.File;
        TitleField.Text = original.Name;
        Names.Text = string.Join("; ", original.Processes);
        Arguments.Text = original.Arguments;
        Folder.Text = original.Directory;
        suggestedName = Path.GetFileNameWithoutExtension(original.File);
        suggestedProcess = Path.GetFileNameWithoutExtension(original.File);
    }

    internal void Seed(string path) { Target.Text = path; Suggest(); }

    private void FillDefaults(object sender, RoutedEventArgs e) => Suggest();

    private void Suggest()
    {
        string path = Target.Text.Trim().Trim('"');
        if (!Path.IsPathFullyQualified(path)) return;
        string stem = Path.GetFileNameWithoutExtension(path);
        string target = Resolve(path);
        string process = target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? Path.GetFileName(target) : "";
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

    internal void ShowError(string message)
    {
        Error.Text = message;
        Error.Visibility = Visibility.Visible;
    }

    internal bool TryRead(out GameTask result)
    {
        result = null!;
        if (identifying != null) { ShowError("请先结束识别"); return false; }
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
                Arguments.Text, folder, (int)Delay.Value, (int)Timeout.Value) { Scheduled = Include.IsChecked == true };
            var paths = bindings.Where(p => names.Contains(Path.GetFileNameWithoutExtension(p), StringComparer.OrdinalIgnoreCase));
            if (path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase) && Resolve(path) is string exe &&
                exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) && names.Contains(Path.GetFileNameWithoutExtension(exe),StringComparer.OrdinalIgnoreCase))
                paths = paths.Append(exe);
            next = next with { ProcessFiles = paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray() };
            next.Validate();
            result = original is null ? next : next with { Id = original.Id, Completed = original.Completed, Skipped = original.Skipped };
            return true;
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IOException)
        {
            Modes.SelectedItem = Modes.Items[ex.Message.Contains("工作目录") || ex.Message.Contains("超时") ? 1 : 0];
            ShowError(ex.Message);
            return false;
        }
    }
}
