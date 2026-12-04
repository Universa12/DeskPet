using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;

namespace DeskPet.App.Overlay;

internal static class OverlayMonitorBounds
{
    public static void ClampToScreens(Window window)
    {
        if (GetScreen(window) is not { } target) return;
        var work = WorkArea(window, target);
        var left = double.IsFinite(window.Left) ? window.Left : work.Left;
        var top = double.IsFinite(window.Top) ? window.Top : work.Top;
        window.Left = Math.Clamp(left, work.Left, Math.Max(work.Left, work.Right - window.Width));
        window.Top = Math.Clamp(top, work.Top, Math.Max(work.Top, work.Bottom - window.Height));
    }

    public static string? ResolveDeviceName(Window window) => GetScreen(window)?.DeviceName;

    public static bool TryGetWorkAreaDip(Window window, string? deviceName, out Rect workAreaDip)
    {
        var target = string.IsNullOrWhiteSpace(deviceName) ? Screen.PrimaryScreen :
            Screen.AllScreens.FirstOrDefault(x => string.Equals(x.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase))
            ?? Screen.PrimaryScreen;
        if (target is null)
        {
            workAreaDip = default;
            return false;
        }
        workAreaDip = WorkArea(window, target);
        return true;
    }

    private static Screen? GetScreen(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        return hwnd != IntPtr.Zero ? Screen.FromHandle(hwnd) : Screen.PrimaryScreen;
    }

    private static Rect WorkArea(Window window, Screen screen)
    {
        var area = screen.WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(window);
        var hwnd = new WindowInteropHelper(window).Handle;
        // Anchor relative to the live HWND. Do not divide global monitor coordinates by another monitor's DPI.
        if (hwnd != IntPtr.Zero && GetWindowRect(hwnd, out var current) &&
            double.IsFinite(window.Left) && double.IsFinite(window.Top))
        {
            return new Rect(window.Left + (area.Left - current.Left) / dpi.DpiScaleX,
                window.Top + (area.Top - current.Top) / dpi.DpiScaleY,
                area.Width / dpi.DpiScaleX, area.Height / dpi.DpiScaleY);
        }

        return new Rect(area.Left / dpi.DpiScaleX, area.Top / dpi.DpiScaleY,
            area.Width / dpi.DpiScaleX, area.Height / dpi.DpiScaleY);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rectangle);
}
