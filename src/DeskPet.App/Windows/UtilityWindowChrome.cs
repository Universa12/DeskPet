using System.Windows;

namespace DeskPet.App.Windows;

internal static class UtilityWindowChrome
{
    public static void AttachHideOnClose(Window window, Action? onShown = null)
    {
        window.Closing += (_, e) =>
        {
            e.Cancel = true;
            window.Hide();
        };

        if (onShown is null) return;

        window.IsVisibleChanged += (_, _) =>
        {
            if (window.IsVisible)
                onShown();
        };
    }

    public static void ShowOrReload(Window window, Action reload)
    {
        if (window.IsVisible)
            reload();
        else
            window.Show();
        window.Activate();
    }
}
