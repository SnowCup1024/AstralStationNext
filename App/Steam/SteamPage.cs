using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;

namespace AstralStation.Next;

internal sealed partial class SteamPage : UserControl
{
    private readonly StackPanel body = new() { Spacing=12, Padding=new(0,0,12,16) };
    private readonly TextBlock status = new() { TextWrapping=TextWrapping.Wrap };
    private readonly DownChoice account = new(), library = new();
    private readonly TextBox steam = Field(), launcher = Field(), game = Field();
    private readonly ToggleSwitch link = new() { Style=StyleOf("SwitchOnly") };
    private bool updating;
    private SteamLaunch service = null!;
    private readonly Desktop desktop;

    public SteamPage(Desktop desktop)
    {
        this.desktop = desktop;
        Content = new ScrollViewer { Content=body };
        body.Children.Add(new TextBlock { Text="Steam 启动国服", Style=StyleOf("Heading") });
        body.Children.Add(new TextBlock { Text=SteamLaunch.GameName, FontSize=18 });
        Location("Steam",steam,"steam.exe");
        Row("账号",account);
        Row("游戏库",library);
        Location("官方启动器",launcher,"Launcher.exe");
        Location("游戏目录",game,"Endfield.exe");
        body.Children.Add(status);
        var actions = new StackPanel { Orientation=Orientation.Horizontal, Spacing=8, HorizontalAlignment=HorizontalAlignment.Right };
        actions.Children.Add(Command("重新检测",Scan));
        actions.Children.Add(Command("撤销配置",()=>Change(true)));
        actions.Children.Add(Command("预览配置",()=>Change(false)));
        body.Children.Add(actions);
        var copy = Command("复制 Steam 启动选项",() => {
            var data = new DataPackage();
            data.SetText(service.LaunchOptions);
            Clipboard.SetContent(data);
            status.Text = "已复制启动选项";
            return Task.CompletedTask;
        });
        copy.HorizontalAlignment=HorizontalAlignment.Right;
        body.Children.Add(copy);
        body.Children.Add(new Border { Style=StyleOf("Divider") });
        Row("时长联动",link);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(link,"Steam 时长联动");
        link.IsOn = desktop.Settings.LinkedGame != null;
        link.Toggled += (_,_) =>
        {
            if (updating) return;
            updating = true;
            try
            {
                string? path = null;
                if (link.IsOn)
                {
                    var saved = new SteamLaunch();
                    var result = saved.ConfigurationStatus();
                    if (!result.Ready) throw new InvalidOperationException(result.Message);
                    path = SteamRuntime.Read(saved.ConfigPath).GamePath;
                }
                desktop.Save(desktop.Settings with { LinkedGame=path, Monitor=link.IsOn || desktop.Settings.Monitor });
                status.Text=desktop.Error ?? (link.IsOn ? "已启用后台监测" : "时长联动已关闭");
            }
            catch(Exception ex) { status.Text=ex.Message; }
            finally { link.IsOn=desktop.Settings.LinkedGame!=null; updating=false; }
        };
        Loaded += async (_,_) => await Guard(Scan);
    }

    private static Style StyleOf(string key) => (Style)Application.Current.Resources[key];
    private static TextBox Field() => new() { IsReadOnly=true, CornerRadius=new(8), MinWidth=0 };
    private Button Command(string label, Func<Task> action)
    {
        var b = new Button { Content=label, Style=StyleOf("ActionButton") };
        b.Click += async (_,_) => await Guard(action);
        return b;
    }

    private async Task Guard(Func<Task> action)
    {
        if (!IsEnabled) return;
        IsEnabled=false;
        try { await action(); }
        catch(Exception ex) { status.Text=ex.GetBaseException().Message; Journal.Error("Steam","操作失败",ex); }
        finally { IsEnabled=true; }
    }

    private void Row(string label,FrameworkElement value,Button? select=null)
    {
        var row = new Grid { ColumnSpacing=8 };
        row.ColumnDefinitions.Add(new() { Width=new(82) });
        row.ColumnDefinitions.Add(new());
        row.ColumnDefinitions.Add(new() { Width=GridLength.Auto });
        row.Children.Add(new TextBlock { Text=label, Margin=new(0,6,0,0) });
        Grid.SetColumn(value,1);
        row.Children.Add(value);
        if (select != null) { Grid.SetColumn(select,2); row.Children.Add(select); }
        body.Children.Add(row);
    }

    private void Location(string label,TextBox field,string filename)
    {
        Row(label,field,Command("选择",async () => {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(".exe");
            WinRT.Interop.InitializeWithWindow.Initialize(picker,App.Handle);
            if (await picker.PickSingleFileAsync() is not { } file) return;
            if (!file.Name.Equals(filename,StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException($"请选择 {filename}");
            field.Text = field == launcher ? file.Path : Path.GetDirectoryName(file.Path)!;
            if (field == steam) { service = new SteamLaunch(steamRoot:field.Text); Locations(); }
        }));
    }

    private void Locations()
    {
        steam.Text=service.SteamRoot;
        account.ItemsSource=service.Accounts.Select(a=>a.ToString()).ToList();
        account.SelectedIndex=Math.Max(0,service.Accounts.FindIndex(a=>a.Id==service.Config.Account));
        library.ItemsSource=service.Libraries;
        library.SelectedIndex=Math.Max(0,service.Libraries.IndexOf(service.Config.Library));
    }

    private async Task<string> Pick(string title,List<string> values,string saved)
    {
        if (values.Count <= 1 || !IsLoaded) return values.FirstOrDefault() ?? saved;
        var choice=new DownChoice { ItemsSource=values, Width=340 };
        choice.SelectedIndex=Math.Max(0,values.IndexOf(saved));
        var dialog=new ContentDialog { XamlRoot=XamlRoot,Title=title,Content=choice,PrimaryButtonText="选择",CloseButtonText="取消" };
        return await dialog.ShowAsync() == ContentDialogResult.Primary ? choice.SelectedItem! : saved;
    }

    private async Task Scan()
    {
        status.Text="正在检测…";
        service=await Task.Run(()=>new SteamLaunch());
        var roots=await Task.Run(SteamLaunch.DetectSteam);
        var root=await Pick("Steam 安装位置",roots,service.SteamRoot);
        if (root != service.SteamRoot) service.SetSteamRoot(root);
        Locations();
        var cfg=service.Config;
        launcher.Text=await Pick("官方启动器",await Task.Run(()=>SteamLaunch.Detect(true,cfg.Launcher)),cfg.Launcher);
        game.Text=await Pick("游戏目录",await Task.Run(()=>SteamLaunch.Detect(false,cfg.GameDirectory)),cfg.GameDirectory);
        status.Text=service.Configured() ? "配置已就绪" : "尚未完成配置";
        if (link.IsOn && !desktop.Settings.Monitor) status.Text="后台监测已关闭，联动已暂停";
        else if (SteamBridge.Running && await SteamBridge.Query(service.ConfigPath) is { } state) status.Text=state.Error ?? state.State;
    }

    private async Task Change(bool undo)
    {
        var cfg=service.Config;
        cfg.Account=service.Accounts.ElementAtOrDefault(account.SelectedIndex)?.Id ?? "";
        cfg.Library=library.SelectedItem ?? "";
        cfg.Launcher=launcher.Text;
        cfg.GameDirectory=game.Text;
        if (!undo)
        {
            service.Require("all");
            status.Text="正在获取构建信息…";
            await service.Fetch(false);
        }
        var plan=undo ? service.Undo() : service.Prepare("all");
        status.Text="";
        if (!IsLoaded) return;
        var preview = new TextBlock { TextWrapping=TextWrapping.Wrap,IsTextSelectionEnabled=true,
            Text=string.Join("\n\n",plan.Changes.Select(c=>c.Description+"\n"+c.Path)) };
        var confirm=new ContentDialog { XamlRoot=XamlRoot,Title=plan.Description.StartsWith("撤销")?"撤销配置":"变更预览",
            Content=new ScrollViewer { Content=preview,MaxHeight=300,Width=360 },PrimaryButtonText="确认",CloseButtonText="取消" };
        if (await confirm.ShowAsync()!=ContentDialogResult.Primary) return;
        service.Apply(plan);
        if (undo && link.IsOn) link.IsOn=false;
        status.Text=undo ? "已撤销配置" : "已应用，请在 Steam 游戏属性中填写启动选项";
    }
}
