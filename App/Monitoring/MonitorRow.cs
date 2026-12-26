using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AstralStation.Next;

internal static class MonitorRow
{
    public static Grid Create(GameTask target, bool fromLibrary, Func<GameTask, Task> editTime, Action removeTarget)
    {
        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var details = new StackPanel { Spacing = 3 };
        details.Children.Add(new TextBlock { Text = target.Name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis });
        var path = new TextBlock { Text = $"{target.Reset:hh\\:mm}   ·   {target.File}",
            TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 12, Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"] };
        ToolTipService.SetToolTip(path, target.File);
        details.Children.Add(path);
        row.Children.Add(details);
        if (fromLibrary)
        {
            var source = new TextBlock { Text = "任务库", VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Opacity = .66 };
            Grid.SetColumn(source, 1);
            row.Children.Add(source);
        }
        else
        {
            var more = new Button { Style = (Style)Application.Current.Resources["SubtleButtonStyle"], Content = new FontIcon { Glyph = "\uE712", FontSize = 15 } };
            var menu = new MenuFlyout();
            var edit = new MenuFlyoutItem { Text = "重置时间" };
            edit.Click += async (_, _) => await editTime(target);
            var remove = new MenuFlyoutItem { Text = "移除" };
            remove.Click += (_, _) => removeTarget();
            menu.Items.Add(edit);
            menu.Items.Add(remove);
            more.Flyout = menu;
            Grid.SetColumn(more, 1);
            row.Children.Add(more);
        }
        return row;
    }
}
