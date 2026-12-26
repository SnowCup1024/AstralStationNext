using Microsoft.UI.Xaml.Controls;
using System.Globalization;

namespace AstralStation.Next;

public sealed partial class Home : UserControl
{
    public Home()
    {
        InitializeComponent();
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
