using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Storage.Pickers;

namespace AstralStation.Next;

public sealed partial class SettingsView
{
    private void Configure(Desktop desktop, LaunchController controller)
    {
        StorageSection.SizeChanged += (_,args) =>
        {
            bool compact = args.NewSize.Width < 650;
            Grid.SetRow(StorageActions,compact ? 1 : 0);
            Grid.SetColumn(StorageActions,compact ? 0 : 2);
            Grid.SetColumnSpan(StorageActions,compact ? 3 : 1);
            StorageActions.Margin = new(0,compact ? 8 : 0,0,0);
        };
        MonitorCommands.SizeChanged += (_, args) =>
        {
            bool stack = args.NewSize.Width < 408;
            Grid.SetColumn(AddCommands, stack ? 0 : 1);
            Grid.SetRow(AddCommands, stack ? 1 : 0);
            Grid.SetColumnSpan(AddCommands, stack ? 2 : 1);
            AddCommands.Margin = new(0, stack ? 8 : 0, 0, 0);
        };
        Closing.ItemsSource = ["退出应用","收至托盘"];
        After.ItemsSource = ["保持打开","倒计时退出"];
        bool syncing = false;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        timer.Tick += (_, _) => ReadHealth();
        Loaded += (_, _) => { Sync(); timer.Start(); };
        Unloaded += (_, _) => timer.Stop();

        GameTask[] Targets() => controller.Items.Concat(desktop.Settings.Extra)
            .DistinctBy(t => t.File, StringComparer.OrdinalIgnoreCase).ToArray();

        void ReadHealth()
        {
            if (!desktop.Settings.Monitor) { Health.Text = "已关闭"; return; }
            try
            {
                var status = LocalData.Read<MonitorStatus>("monitor-status.json");
                Health.Text = status is null || DateTimeOffset.Now - status.Time > TimeSpan.FromSeconds(45)
                    ? "等待后台响应" : status.Error ?? $"监测中（{status.Count} 个进程运行）";
            }
            catch (Exception) { Health.Text = "状态不可用"; }
        }

        void Sync()
        {
            syncing = true;
            var s = desktop.Settings;
            Tracking.IsOn = s.Monitor;
            Login.IsOn = s.Login;
            Tray.IsOn = s.Tray;
            Closing.IsEnabled = s.Tray;
            Closing.SelectedIndex = s.Tray && s.CloseToTray ? 1 : 0;
            After.SelectedIndex = s.AutoExit ? 1 : 0;
            ExitRow.Visibility = s.AutoExit ? Visibility.Visible : Visibility.Collapsed;
            Seconds.Value = Math.Clamp(s.ExitSeconds,1,3600);
            SaveError.Text = desktop.Error ?? "";
            SaveError.Visibility = desktop.Error is null ? Visibility.Collapsed : Visibility.Visible;
            ReadHealth();
            Render();
            syncing = false;
        }

        void Update()
        {
            if (syncing) return;
            desktop.Save(desktop.Settings with
            {
                ExitSeconds = double.IsInteger(Seconds.Value) ? (int)Math.Clamp(Seconds.Value,1,3600) : 15,
                Monitor = Tracking.IsOn, Login = Login.IsOn, Tray = Tray.IsOn,
                CloseToTray = Tray.IsOn && Closing.SelectedIndex == 1, AutoExit = After.SelectedIndex == 1
            });
            Sync();
        }

        void SetExtra(IEnumerable<GameTask> extra)
        {
            desktop.Save(desktop.Settings with { Extra = extra.ToArray() });
            Games.Visibility = Visibility.Visible;
            Sync();
        }

        void Render()
        {
            var targets = Targets();
            bool open = Games.Visibility == Visibility.Visible;
            var linked = SteamLink.TaskFor(desktop.Settings);
            bool includeLinked = linked != null && !targets.Any(t => string.Equals(t.File,linked.File,StringComparison.OrdinalIgnoreCase));
            if (includeLinked) targets = [.. targets,linked!];
            GameCount.Text = $"监测清单（{targets.Length}）";
            ShowGames.IsEnabled = targets.Length > 0;
            if (targets.Length == 0) Games.Visibility = Visibility.Collapsed;
            GameChevron.Visibility = targets.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            GameChevron.Glyph = open ? "\uE70E" : "\uE70D";
            Games.Children.Clear();
            if (!open) return;
            foreach (var target in targets)
            {
                if (target == linked)
                {
                    Games.Children.Add(MonitorRow.Create(target,true,EditTime,()=>{},"Steam"));
                    continue;
                }
                bool fromLibrary = controller.Items.Any(t => t.Id == target.Id);
                Games.Children.Add(MonitorRow.Create(target, fromLibrary, EditTime,
                    () => SetExtra(desktop.Settings.Extra.Where(t => t.Id != target.Id))));
            }
        }

        async Task EditTime(GameTask target)
        {
            var time = new TimePicker { CornerRadius = (CornerRadius)Application.Current.Resources["FieldRadius"], ClockIdentifier = "24HourClock", Time = target.Reset, Header = "每日重置" };
            var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = target.Name, Content = time,
                PrimaryButtonText = "保存", CloseButtonText = "取消" };
            if (await dialog.ShowAsync() == ContentDialogResult.Primary)
                SetExtra(desktop.Settings.Extra.Where(t => t.Id != target.Id).Append(target with { Reset = time.Time }));
        }

        Seconds.ValueChanged += (_, _) => Update();
        Tracking.Toggled += (_, _) => Update();
        Tray.Toggled += (_, _) => Update();
        Login.Toggled += (_, _) => Update();
        Closing.SelectionChanged += (_, _) => Update();
        After.SelectionChanged += (_, _) => Update();
        ShowGames.Click += (_, _) =>
        {
            Games.Visibility = Games.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            Render();
        };
        Recommend.Click += async (_, _) =>
        {
            var selected = await Recommendations.Choose(XamlRoot, Targets(), true);
            if (selected.Length != 0) SetExtra(desktop.Settings.Extra.Concat(selected));
        };
        Manual.Click += async (_, _) =>
        {
            try
            {
                var picker = new FileOpenPicker();
                picker.FileTypeFilter.Add(".exe");
                WinRT.Interop.InitializeWithWindow.Initialize(picker, App.Handle);
                if (await picker.PickSingleFileAsync() is not { } file) return;
                if (Targets().Any(t => t.File.Equals(file.Path, StringComparison.OrdinalIgnoreCase)))
                { Games.Visibility = Visibility.Visible; Render(); return; }
                string name = Path.GetFileNameWithoutExtension(file.Path);
                await EditTime(new(name, file.Path, [name], TimeSpan.Zero, "", "", 0, 15));
            }
            catch (Exception ex) { SaveError.Text = ex.Message; SaveError.Visibility = Visibility.Visible; }
        };
        Refresh.Click += (_, _) =>
        {
            if (desktop.Settings.Monitor) desktop.Save(desktop.Settings);
            Sync();
        };
    }
}
