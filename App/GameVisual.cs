using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;
using System.Globalization;

namespace AstralStation.Next;

internal static class GameVisual
{
    public static TextBlock PathLabel(string path)
    {
        var label = new TextBlock { FontSize = 12, Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"] };
        BindPath(label, path);
        return label;
    }

    public static void BindPath(TextBlock label, string path)
    {
        label.SizeChanged -= Resize;
        label.Tag = path;
        label.TextWrapping = TextWrapping.NoWrap;
        label.TextTrimming = TextTrimming.Clip;
        label.Loaded -= OnLoaded;
        label.Loaded += OnLoaded;
        ToolTipService.SetToolTip(label, path);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(label, path);
        label.SizeChanged += Resize;
        Fit(label);
    }

    private static void OnLoaded(object sender, RoutedEventArgs e) => Fit((TextBlock)sender);
    private static void Resize(object sender, SizeChangedEventArgs e) => Fit((TextBlock)sender, e.NewSize.Width);

    private static void Fit(TextBlock label, double? available = null)
    {
        if (label.Tag is not string path) return;
        var width = available ?? label.ActualWidth;
        if (width <= 0) { label.Text = path; return; }
        var probe = new TextBlock { FontSize = label.FontSize, FontFamily = label.FontFamily };
        bool Fits(string value)
        {
            probe.Text = value;
            probe.Measure(new(double.PositiveInfinity, double.PositiveInfinity));
            return probe.DesiredSize.Width <= width;
        }
        if (Fits(path)) { label.Text = path; return; }
        var indices = StringInfo.ParseCombiningCharacters(path);
        int lo = 0, hi = indices.Length;
        string best = "…";
        while (lo < hi)
        {
            int keep = (lo + hi + 1) / 2;
            int left = keep * 2 / 5;
            string candidate = path[..indices[left]] + "…" + path[indices[indices.Length - keep + left]..];
            if (Fits(candidate)) { lo = keep; best = candidate; }
            else hi = keep - 1;
        }
        label.Text = best;
    }

    public static Grid Icon(string path, double size)
    {
        var box = new Grid { Width = size, Height = size, CornerRadius = new(size / 5), VerticalAlignment = VerticalAlignment.Center };
        var image = new Image();
        box.Children.Add(new FontIcon { Glyph = "\uE7FC", FontSize = 20 });
        box.Children.Add(image);
        image.Loaded += (_, _) => { if (image.Source == null) Load(image, path); };
        return box;
    }

    public static async void Load(Image image, string path)
    {
        image.Tag = path;
        image.Source = null;
        var fallback = (image.Parent as Grid)?.Children.FirstOrDefault() as FontIcon;
        if (fallback != null) fallback.Visibility = Visibility.Visible;
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path);
            using var icon = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, 96);
            if (icon == null) return;
            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(icon);
            if (!Equals(image.Tag, path)) return;
            image.Source = bitmap;
            if (fallback != null) fallback.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }
}
