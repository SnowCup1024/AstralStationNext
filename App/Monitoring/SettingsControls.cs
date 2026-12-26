using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Storage.Pickers;

namespace AstralStation.Next;

public sealed partial class SettingsView
{
    private void Configure(Desktop desktop, LaunchController controller)
    {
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
                    ? "等待后台响应" : status.Error ?? $"监测中   ·   {status.Count} 个进程运行";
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
            ShowGames.Content = $"监测清单  {targets.Length}   {(open ? "−" : "+")}";
            Games.Children.Clear();
            if (!open) return;
            foreach (var target in targets)
            {
                var row = new Grid { ColumnSpacing = 8 };
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var details = new StackPanel { Spacing = 3 };
                details.Children.Add(new TextBlock { Text = target.Name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis });
                var path = new TextBlock { Text = $"{target.Reset:hh\\:mm}   ·   {target.File}",
                    TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 12, Foreground = (Brush)Application.Current.Resources["Muted"] };
                ToolTipService.SetToolTip(path, target.File);
                details.Children.Add(path);
                row.Children.Add(details);
                if (controller.Items.Any(t => t.Id == target.Id))
                {
                    var source = new TextBlock { Text = "任务库", VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Opacity = .66 };
                    Grid.SetColumn(source, 1);
                    row.Children.Add(source);
                }
                else
                {
                    var more = new Button { Content = new FontIcon { Glyph = "\uE712", FontSize = 15 } };
                    var menu = new MenuFlyout();
                    var edit = new MenuFlyoutItem { Text = "重置时间" };
                    edit.Click += async (_, _) => await EditTime(target);
                    var remove = new MenuFlyoutItem { Text = "移除" };
                    remove.Click += (_, _) => SetExtra(desktop.Settings.Extra.Where(t => t.Id != target.Id));
                    menu.Items.Add(edit);
                    menu.Items.Add(remove);
                    more.Flyout = menu;
                    Grid.SetColumn(more, 1);
                    row.Children.Add(more);
                }
                Games.Children.Add(row);
            }
        }

        async Task EditTime(GameTask target)
        {
            var time = new TimePicker { ClockIdentifier = "24HourClock", Time = target.Reset, Header = "每日重置" };
            var dialog = new ContentDialog { XamlRoot = XamlRoot, Title = target.Name, Content = time,
                PrimaryButtonText = "保存", CloseButtonText = "取消" };
            if (await dialog.ShowAsync() == ContentDialogResult.Primary)
                SetExtra(desktop.Settings.Extra.Where(t => t.Id != target.Id).Append(target with { Reset = time.Time }));
        }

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
            var selected = await Recommendations.Choose(XamlRoot, Targets());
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
