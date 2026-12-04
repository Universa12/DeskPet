using System.Runtime.InteropServices;
using System.Windows.Interop;
using DeskPet.Core.Persistence;
using Serilog;

namespace DeskPet.App.Hotkeys;

public sealed class ToggleVisibilityHotkeyService(Action toggle) : IDisposable
{
    private const int FirstId = 0x4450;
    private const int SecondId = FirstId + 1;
    private const uint NoRepeat = 0x4000;
    private const int WmHotkey = 0x0312;
    private readonly Action _toggle = toggle;
    private HwndSource? _source;
    private int? _activeId;
    private PetHotkey _registered;
    private bool _disposed;

    public void Attach()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_source is not null) return;
        _source = new HwndSource(new HwndSourceParameters("DeskPetHotkey")
        {
            Width = 0, Height = 0, WindowStyle = unchecked((int)0x80000000)
        });
        _source.AddHook(WndProc);
    }

    public bool TryConfigure(SettingsSave settings)
    {
        if (_source is null) return false;
        if (!settings.ToggleVisibilityHotkeyEnabled)
        {
            UnregisterActive();
            return true;
        }

        if (!PetHotkey.TryParse(settings.VisibilityHotkey, out var next))
            PetHotkey.TryParse(PetPreferences.DefaultHotkey, out next);
        if (_activeId is not null && next == _registered) return true;

        // Reserve the candidate first. Windows keeps the previous chord on a conflict.
        var id = _activeId == FirstId ? SecondId : FirstId;
        if (!NativeMethods.RegisterHotKey(_source.Handle, id, next.Modifiers | NoRepeat, next.VirtualKey))
        {
            Log.Warning("Failed to register {Hotkey} (error {Error})", next.Label, Marshal.GetLastWin32Error());
            return false;
        }

        UnregisterActive();
        _activeId = id;
        _registered = next;
        return true;
    }

    private void UnregisterActive()
    {
        if (_source is not null && _activeId is { } id && !NativeMethods.UnregisterHotKey(_source.Handle, id))
            Log.Warning("Could not release DeskPet hotkey (error {Error})", Marshal.GetLastWin32Error());
        _activeId = null;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && _activeId == wParam.ToInt32() && _source is { } source)
        {
            handled = true;
            _ = source.Dispatcher.BeginInvoke(new Action(() =>
            {
                try { _toggle(); }
                catch (Exception ex) { Log.Warning(ex, "Toggle visibility hotkey handler failed"); }
            }));
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_source is null) return;
        UnregisterActive();
        _source.RemoveHook(WndProc);
        _source.Dispose();
        _source = null;
    }

    private static class NativeMethods
    {
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    }
}
