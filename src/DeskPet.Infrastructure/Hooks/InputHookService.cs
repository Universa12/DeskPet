using System.Diagnostics;
using System.Runtime.InteropServices;
using DeskPet.Core.Abstractions;
using Microsoft.Extensions.Logging;

namespace DeskPet.Infrastructure.Hooks;

public sealed class InputHookService : IDisposable
{
    private static readonly TimeSpan ErrorLogCooldown = TimeSpan.FromSeconds(30);

    private readonly IActivityIngress _ingress;
    private readonly IAppClock _clock;
    private readonly ILogger<InputHookService> _logger;
    private IntPtr _mouseHook;
    private IntPtr _keyboardHook;
    private NativeMethods.LowLevelProc? _mouseProc;
    private NativeMethods.LowLevelProc? _keyboardProc;
    private bool _disposed;
    private IntPtr _ignoredHwnd;
    private DateTimeOffset _lastHookErrorLogUtc = DateTimeOffset.MinValue;

    public InputHookService(
        IActivityIngress ingress,
        IAppClock clock,
        ILogger<InputHookService> logger)
    {
        _ingress = ingress;
        _clock = clock;
        _logger = logger;
    }

    public void SetIgnoredWindow(IntPtr hwnd) => _ignoredHwnd = hwnd;

    public void Attach()
    {
        if (_mouseHook != IntPtr.Zero) return;

        _mouseProc = MouseCallback;
        _keyboardProc = KeyboardCallback;

        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule!;
        var moduleHandle = NativeMethods.GetModuleHandle(curModule.ModuleName);

        _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WhMouseLl, _mouseProc, moduleHandle, 0);
        _keyboardHook = NativeMethods.SetWindowsHookEx(NativeMethods.WhKeyboardLl, _keyboardProc, moduleHandle, 0);

        if (_mouseHook == IntPtr.Zero || _keyboardHook == IntPtr.Zero)
        {
            Detach();
            throw new InvalidOperationException("Failed to install input hooks.");
        }
    }

    public void Detach()
    {
        if (_mouseHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }

        if (_keyboardHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = IntPtr.Zero;
        }

        _mouseProc = null;
        _keyboardProc = null;
    }

    private IntPtr MouseCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0)
            {
                var msg = (int)wParam;
                var isClick = msg is NativeMethods.WmLbuttonDown
                    or NativeMethods.WmRbuttonDown
                    or NativeMethods.WmMbuttonDown;

                if (isClick && !IsClickOnIgnoredWindow(lParam))
                    _ingress.OnClick(_clock.UtcNow);
            }
        }
        catch (Exception ex)
        {

            LogHookFailure(ex);
        }

        return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private IntPtr KeyboardCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0 && (int)wParam is NativeMethods.WmKeyDown or NativeMethods.WmSysKeyDown)
            {
                var info = Marshal.PtrToStructure<NativeMethods.KbdLlHookStruct>(lParam);
                _ingress.OnKey(new KeySignal(info.VkCode), _clock.UtcNow);
            }
        }
        catch (Exception ex)
        {

            LogHookFailure(ex);
        }

        return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    private void LogHookFailure(Exception ex)
    {
        var now = _clock.UtcNow;
        if (now - _lastHookErrorLogUtc < ErrorLogCooldown)
            return;

        _lastHookErrorLogUtc = now;
        _logger.LogWarning(ex, "Input hook callback failed (swallowed)");
    }

    private bool IsClickOnIgnoredWindow(IntPtr lParam)
    {
        if (_ignoredHwnd == IntPtr.Zero) return false;

        var info = Marshal.PtrToStructure<NativeMethods.MsLlHookStruct>(lParam);
        var hwnd = NativeMethods.WindowFromPoint(info.Pt);
        while (hwnd != IntPtr.Zero)
        {
            if (hwnd == _ignoredHwnd) return true;
            hwnd = NativeMethods.GetParent(hwnd);
        }

        return false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Detach();
    }

    private static class NativeMethods
    {
        public const int WhMouseLl = 14;
        public const int WhKeyboardLl = 13;
        public const int WmLbuttonDown = 0x0201;
        public const int WmRbuttonDown = 0x0204;
        public const int WmMbuttonDown = 0x0207;
        public const int WmKeyDown = 0x0100;
        public const int WmSysKeyDown = 0x0104;

        public delegate IntPtr LowLevelProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct Point
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MsLlHookStruct
        {
            public Point Pt;
            public int MouseData;
            public int Flags;
            public int Time;
            public IntPtr DwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KbdLlHookStruct
        {
            public int VkCode;
            public int ScanCode;
            public int Flags;
            public int Time;
            public IntPtr DwExtraInfo;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandle(string? lpModuleName);

        [DllImport("user32.dll")]
        public static extern IntPtr WindowFromPoint(Point point);

        [DllImport("user32.dll")]
        public static extern IntPtr GetParent(IntPtr hWnd);
    }
}
