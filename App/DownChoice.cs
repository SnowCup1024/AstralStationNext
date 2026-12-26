using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AstralStation.Next;

public sealed partial class DownChoice : UserControl
{
    private readonly Button button = new() { Style = (Style)Application.Current.Resources["ActionButton"],
        HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock label = new();
    private readonly FontIcon arrow = new() { Glyph = "\uE70D", FontSize = 12 };
    private readonly ListView list = new() { MaxHeight = 146, Visibility = Visibility.Collapsed, IsItemClickEnabled = true };
    public event EventHandler? SelectionChanged;
    private IReadOnlyList<string> values = [];
    public IReadOnlyList<string> ItemsSource
    {
        set { values = value; list.ItemsSource = value; SelectedIndex = 0; }
    }
    public string? SelectedItem => values.ElementAtOrDefault(SelectedIndex);
    private int index;
    public int SelectedIndex
    {
        get => index;
        set
        {
            bool changed = index != value;
            index = value;
            label.Text = SelectedItem ?? "";
            list.SelectedIndex = index;
            Expand(false);
            if (changed) SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    public DownChoice()
    {
        var head = new Grid();
        head.ColumnDefinitions.Add(new());
        head.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        head.Children.Add(label);
        Grid.SetColumn(arrow,1);
        head.Children.Add(arrow);
        button.Content = head;
        var panel = new StackPanel();
        panel.Children.Add(button);
        panel.Children.Add(list);
        Content = panel;
        button.Click += (_,_) => Expand(list.Visibility != Visibility.Visible);
        list.ItemClick += (_,e) => SelectedIndex = Array.IndexOf(values.ToArray(), (string)e.ClickedItem);
        IsEnabledChanged += (_,_) => Expand(false);
        KeyDown += (_,e) => { if (e.Key == Windows.System.VirtualKey.Escape && list.Visibility == Visibility.Visible) { Expand(false); e.Handled = true; } };
    }
    private void Expand(bool open)
    {
        if (values.Count == 0) open = false;
        arrow.Glyph = open ? "\uE70E" : "\uE70D";
        list.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (open && SelectedItem != null) list.ScrollIntoView(SelectedItem);
    }
}
