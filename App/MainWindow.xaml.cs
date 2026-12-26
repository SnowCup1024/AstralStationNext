using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace AstralStation.Next;

public sealed partial class MainWindow : Window
{
    private Button? selected;
    internal Desktop Desktop { get; }

    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(DragRegion);
        var area = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(AppWindow.Id,
            Microsoft.UI.Windowing.DisplayAreaFallback.Primary).WorkArea;
        double scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96d;
        if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = Math.Min(area.Width, (int)(790 * scale));
            presenter.PreferredMinimumHeight = Math.Min(area.Height, (int)(530 * scale));
        }
        int width = Math.Min(area.Width, (int)(1080 * scale));
        int height = Math.Min(area.Height, (int)(730 * scale));
        AppWindow.MoveAndResize(new RectInt32(area.X + (area.Width - width) / 2,
            area.Y + (area.Height - height) / 2, width, height));
        AppWindow.TitleBar.PreferredHeightOption = Microsoft.UI.Windowing.TitleBarHeightOption.Standard;
        AppWindow.TitleBar.ButtonForegroundColor = Windows.UI.Color.FromArgb(255, 35, 37, 52);
        var controller = new LaunchController();
        Desktop = new Desktop(this);
        Closed += (_, _) => Desktop.Dispose();
        Closed += (_, _) => controller.Dispose();
        Action launch = null!;
        bool library = false;
        var home = Add(Menu, "首页", "\uE80F", () => new Home(controller, showLibrary =>
        {
            library = showLibrary;
            launch();
        }));
        launch = Add(Menu, "启动管理", "\uE768", () =>
        {
            var view = new LaunchView(controller, library);
            library = false;
            return view;
        });
        Add(Menu, "运行日历", "\uE787", () => new CalendarViewPage());
        controller.PlanFinished += () => Countdown(controller);
        Add(Footer, "设置", "\uE713", () => new SettingsView(Desktop, controller));
        Add(Footer, "关于", "\uE946", () => new AboutView());
        home();
    }

    private async void Countdown(LaunchController controller)
    {
        if (!Desktop.Settings.AutoExit || controller.Error != null || Surface.XamlRoot is null) return;
        Desktop.Restore();
        int remaining = 15;
        var prompt = new ContentDialog { Title = "任务已完成", Content = "15 秒后退出",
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
            if (remaining <= 0 && controller.Writable && controller.Error is null &&
                controller.Items.Where(t => t.Scheduled).All(t => t.Done)) Desktop.Exit();
        }
        catch (System.Runtime.InteropServices.COMException) { }
        finally { timer.Stop(); }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);

    private Action Add(Panel group, string name, string glyph, Func<FrameworkElement> create)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        row.Children.Add(new FontIcon { Glyph = glyph, FontSize = 17 });
        row.Children.Add(new TextBlock { Text = name, FontSize = 15 });
        var button = new Button { Content = row, Style = (Style)Application.Current.Resources["Rail"] };
        group.Children.Add(button);
        void Navigate()
        {
            selected?.ClearValue(Control.BackgroundProperty);
            selected?.ClearValue(Control.ForegroundProperty);
            selected = button;
            button.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 231, 230, 252));
            button.Foreground = (Brush)Application.Current.Resources["Iris"];
            Surface.Content = create();
        }
        button.Click += (_, _) => Navigate();
        return Navigate;
    }
}
