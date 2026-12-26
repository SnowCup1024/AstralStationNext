using Microsoft.UI.Xaml.Controls;
using System.Globalization;

namespace AstralStation.Next;

public sealed partial class Home : UserControl
{
    internal Home(LaunchController controller, Action<bool> open)
    {
        InitializeComponent();
        Schedule.Click += (_, _) => open(false);
        Library.Click += (_, _) => open(true);
        void Update()
        {
            var plan = controller.Items.Where(t => t.Scheduled).ToArray();
            Progress.Text = $"{plan.Count(t => t.Done)} / {plan.Length} 已完成";
            Total.Text = $"{controller.Items.Count} 个任务";
            UpdateGreeting();
        }
        var timer = new Microsoft.UI.Xaml.DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        timer.Tick += (_, _) => Update();
        Loaded += (_, _) => { controller.Changed += Update; timer.Start(); Update(); };
        Unloaded += (_, _) => { controller.Changed -= Update; timer.Stop(); };
    }

    private void UpdateGreeting()
    {
        var now = DateTime.Now;
        DateLabel.Text = now.ToString("M 月 d 日   dddd", CultureInfo.GetCultureInfo("zh-CN"));
        Greeting.Text = now.Hour switch
        {
            < 5 => "夜深了",
            < 12 => "早上好",
            < 14 => "中午好",
            < 18 => "下午好",
            _ => "晚上好"
        };
    }
}
