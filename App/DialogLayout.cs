using Microsoft.UI.Xaml;
using Windows.Foundation;

namespace AstralStation.Next;

internal static class DialogLayout
{
    public static void Track(FrameworkElement content, Action<Size> resize)
    {
        XamlRoot? root = null;
        void Changed(XamlRoot sender, XamlRootChangedEventArgs args) => resize(sender.Size);
        content.Loaded += (_, _) =>
        {
            root = content.XamlRoot;
            root.Changed += Changed;
            resize(root.Size);
        };
        content.Unloaded += (_, _) =>
        {
            if (root != null) root.Changed -= Changed;
            root = null;
        };
    }
}
