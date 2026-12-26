using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace AstralStation.Next;

public sealed partial class MainWindow : Window
{
    internal Desktop Desktop { get; }

    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(DragRegion);
        var area = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(AppWindow.Id,
            Microsoft.UI.Windowing.DisplayAreaFallback.Primary).WorkArea;
        double scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96d;
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "App.ico"));
        void UpdateLimits(double dpi)
        {
            if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
            {
                var work = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(AppWindow.Id,
                    Microsoft.UI.Windowing.DisplayAreaFallback.Primary).WorkArea;
                presenter.PreferredMinimumWidth = Math.Min(work.Width, (int)(540 * dpi));
                presenter.PreferredMinimumHeight = Math.Min(work.Height, (int)(420 * dpi));
            }
        }
        UpdateLimits(scale);
        Root.Loaded += (_, _) =>
        {
            var root = Root.XamlRoot;
            root.Changed += (_, _) =>
            {
                if (scale == root.RasterizationScale) return;
                scale = root.RasterizationScale;
                UpdateLimits(scale);
            };
        };
        Root.SizeChanged += (_, e) => Surface.Margin = e.NewSize.Width < 740
            ? new Thickness(12, 8, 12, 10) : new Thickness(18, 12, 18, 14);
        int width = Math.Min((int)(area.Width * .94), (int)(1020 * scale));
        int height = Math.Min((int)(area.Height * .92), (int)(700 * scale));
        AppWindow.MoveAndResize(new RectInt32(area.X + (area.Width - width) / 2,
            area.Y + (area.Height - height) / 2, width, height));
        AppWindow.TitleBar.PreferredHeightOption = Microsoft.UI.Windowing.TitleBarHeightOption.Standard;
        var controller = new LaunchController();
        Desktop = new Desktop(this) { Schedule = controller };
        var maintenance = Maintenance.Listen(this, controller);
        Closed += (_, _) => maintenance.Unregister(null);
        Closed += (_, _) => Desktop.Dispose();
        Closed += (_, _) => controller.Dispose();
        controller.PlanFinished += () => Countdown(controller);
        var launch = new LaunchView(controller, false);
        Navigation.SelectionChanged += (_, args) =>
        {
            if (args.SelectedItem is not NavigationViewItem item) return;
            Surface.Content = item.Tag switch
            {
                "steam" => new SteamPage(Desktop),
                "calendar" => new CalendarViewPage(),
                "settings" => new SettingsView(Desktop, controller),
                "about" => new AboutView(),
                _ => launch
            };
        };
        Navigation.SelectedItem = Navigation.MenuItems[0];
        Root.Loaded += (_,_) => controller.Enable(() =>
            (ReferenceEquals(Surface.Content, launch) && launch.Managing) ||
            Microsoft.UI.Xaml.Media.VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot).Count > 0);
    }

    private async void Countdown(LaunchController controller)
    {
        if (!Desktop.Settings.AutoExit || controller.Error != null || Surface.XamlRoot is null) return;
        if (!Desktop.HasTray || !controller.LoginStart) Desktop.Restore();
        else { await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(Desktop.Settings.ExitSeconds,1,3600))); if (!AppWindow.IsVisible && controller.CanExit && Desktop.Settings.AutoExit) Desktop.Exit(); return; }
        int remaining = Math.Clamp(Desktop.Settings.ExitSeconds, 1, 3600);
        var prompt = new ContentDialog { Title = "任务已完成", Content = $"{remaining} 秒后退出",
            XamlRoot = Surface.XamlRoot, CloseButtonText = "保持打开" };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) =>
        {
            if (--remaining <= 0) prompt.Hide();
            else prompt.Content = $"{remaining} 秒后退出";
        };
        try
        {
            timer.Start();
            await prompt.ShowAsync();
            if (remaining <= 0 && controller.CanExit &&
                controller.Items.Where(t => t.Scheduled).All(t => t.Done)) Desktop.Exit();
        }
        catch (System.Runtime.InteropServices.COMException) { }
        finally { timer.Stop(); }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);
}
