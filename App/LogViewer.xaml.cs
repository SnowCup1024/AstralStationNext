using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace AstralStation.Next;

public sealed partial class LogViewer : UserControl
{
    private LogEntry[] items = [];
    private int revision;

    public LogViewer()
    {
        InitializeComponent();
        Level.ItemsSource = ["全部级别","信息","警告","错误"];
        Dates.ItemsSource = Enumerable.Range(0, 30).Select(i => DateTime.Today.AddDays(-i).ToString("yyyy-MM-dd")).ToList();
        Dates.SelectedIndex = 0;
        Dates.SelectionChanged += (_, _) => Load();
        Level.SelectionChanged += (_, _) => Filter();
        Search.TextChanged += (_, _) => Filter();
        DialogLayout.Track(this, size =>
        {
            Rows.Height = Math.Clamp(size.Height - 294, 84, 392);
            Width = Math.Clamp(size.Width - 116, 344, 440);
        });
        Loaded += (_, _) => Load();
    }

    private void Refresh(object sender, RoutedEventArgs args) => Load();
    private async void Load()
    {
        int request = ++revision;
        try
        {
            var date = DateOnly.FromDateTime(DateTime.Today.AddDays(-Dates.SelectedIndex));
            var result = await Task.Run(() => Journal.Read(date));
            if (revision != request) return;
            items = result;
            Filter();
        }
        catch (Exception)
        {
            if (revision != request) return;
            items = [];
            Filter();
            Count.Text = "日志不可用";
        }
    }

    private void Filter()
    {
        string query = Search.Text.Trim();
        var matches = items.Where(row => (Level.SelectedIndex == 0 || row.Level == Level.SelectedItem?.ToString())
            && row.Text.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        Rows.ItemsSource = matches;
        Count.Text = Journal.Unavailable ? "日志写入失败" : matches.Length == 0 ? "暂无记录" : $"{matches.Length} 条记录";
        CopyLog.IsEnabled = matches.Length > 0;
    }

    private void Copy(object sender, RoutedEventArgs args)
    {
        try
        {
            var selected = Rows.SelectedItem is LogEntry row ? [row] : (LogEntry[])Rows.ItemsSource;
            var data = new DataPackage();
            data.SetText(string.Join(Environment.NewLine, selected.Select(x => $"{x.Time:yyyy-MM-dd} {x.Version} {x.Text}")));
            Clipboard.SetContent(data);
            Count.Text = $"已复制 {selected.Length} 条";
        }
        catch (Exception) { Count.Text = "复制失败"; }
    }
}
