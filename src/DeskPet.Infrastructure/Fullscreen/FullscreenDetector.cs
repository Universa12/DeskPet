using System.Runtime.InteropServices;
using System.Text;
using DeskPet.Core.Abstractions;
using Microsoft.Extensions.Logging;

namespace DeskPet.Infrastructure.Fullscreen;

public sealed class FullscreenDetector
{
    private const int RequiredFullscreenSamples = 3;
    private static readonly TimeSpan ErrorLogCooldown = TimeSpan.FromSeconds(30);

    private readonly IAppClock _clock;
    private readonly ILogger<FullscreenDetector> _logger;
    private int _fullscreenStreak;
    private string? _lastClass;
    private DateTimeOffset _lastErrorLogUtc = DateTimeOffset.MinValue;

    public FullscreenDetector(IAppClock clock, ILogger<FullscreenDetector> logger)
    {
        _clock = clock;
        _logger = logger;
    }

    public string? LastForegroundClass => _lastClass;

    public bool IsForegroundFullscreen()
    {
        try
        {
            var hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return Fail();

            NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == (uint)Environment.ProcessId) return Fail();

            var shell = NativeMethods.GetShellWindow();
            if (hwnd == shell) return Fail();

            var className = GetClassName(hwnd);
            _lastClass = className;
            if (className is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
                return Fail();

            var style = NativeMethods.GetWindowLong(hwnd, NativeMethods.GwlStyle);
            if ((style & NativeMethods.WsCaption) != 0)
                return Fail();

            if (!NativeMethods.GetWindowRect(hwnd, out var rect)) return Fail();

            var monitor = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MonitorDefaultToNearest);
            if (monitor == IntPtr.Zero) return Fail();

            var info = new NativeMethods.MonitorInfo { Size = Marshal.SizeOf<NativeMethods.MonitorInfo>() };
            if (!NativeMethods.GetMonitorInfo(monitor, ref info)) return Fail();

            var screenW = info.Monitor.Right - info.Monitor.Left;
            var screenH = info.Monitor.Bottom - info.Monitor.Top;
            var width = rect.Right - rect.Left;
            var height = rect.Bottom - rect.Top;

            var isFullscreen = width >= screenW - 2 && height >= screenH - 2
                               && rect.Left <= info.Monitor.Left + 2
                               && rect.Top <= info.Monitor.Top + 2;
            if (!isFullscreen)
                return Fail();

            _fullscreenStreak++;
            return _fullscreenStreak >= RequiredFullscreenSamples;
        }
        catch (Exception ex)
        {
            LogFailure(ex);
            return Fail();
        }
    }

    private void LogFailure(Exception ex)
    {
        var now = _clock.UtcNow;
        if (now - _lastErrorLogUtc < ErrorLogCooldown)
            return;

        _lastErrorLogUtc = now;
        _logger.LogWarning(ex, "Fullscreen detection failed (swallowed)");
    }

    private bool Fail()
    {
        _fullscreenStreak = 0;
        return false;
    }

    private static string GetClassName(IntPtr hwnd)
    {
        var buf = new StringBuilder(256);
        var len = NativeMethods.GetClassName(hwnd, buf, buf.Capacity);
        return len > 0 ? buf.ToString() : string.Empty;
    }

    private static class NativeMethods
    {
        public const int GwlStyle = -16;
        public const int WsCaption = 0x00C00000;
        public const uint MonitorDefaultToNearest = 2;

        [StructLayout(LayoutKind.Sequential)]
        public struct Rect
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MonitorInfo
        {
            public int Size;
            public Rect Monitor;
            public Rect Work;
            public uint Flags;
        }

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern IntPtr GetShellWindow();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetWindowRect(IntPtr hWnd, out Rect lpRect);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);
    }
}
