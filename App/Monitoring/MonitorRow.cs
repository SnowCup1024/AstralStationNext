using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace AstralStation.Next;

internal static class MonitorRow
{
    public static Grid Create(GameTask target, bool fromLibrary, Func<GameTask, Task> editTime, Action removeTarget, string sourceLabel = "任务库")
    {
        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(GameVisual.Icon(target.File, 34));
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var details = new StackPanel { Spacing = 3 };
        details.Children.Add(new TextBlock { Text = $"{target.Name}（重置时间：{target.Reset:hh\\:mm}）", FontWeight = Microsoft.UI.Text.FontWeights.Normal,
            TextTrimming = TextTrimming.CharacterEllipsis });
        details.Children.Add(GameVisual.PathLabel(target.File));
        Grid.SetColumn(details, 1);
        row.Children.Add(details);
        if (fromLibrary)
        {
            var source = new TextBlock { Text = sourceLabel, VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Opacity = .66 };
            Grid.SetColumn(source, 2);
            row.Children.Add(source);
        }
        else
        {
            var more = new Button { Style = (Style)Application.Current.Resources["IconAction"], Content = new FontIcon { Glyph = "\uE712", FontSize = 15 } };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(more, "监测项操作");
            var menu = new MenuFlyout { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedRight };
            var edit = new MenuFlyoutItem { Text = "重置时间" };
            edit.Click += async (_, _) => await editTime(target);
            var remove = new MenuFlyoutItem { Text = "移除" };
            remove.Click += (_, _) => removeTarget();
            menu.Items.Add(edit);
            menu.Items.Add(remove);
            more.Flyout = menu;
            Grid.SetColumn(more, 2);
            row.Children.Add(more);
        }
        return row;
    }
}
