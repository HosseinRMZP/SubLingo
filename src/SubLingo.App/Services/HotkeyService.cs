using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace SubLingo.Services;

public sealed class HotkeyService : IDisposable
{
    private const int HotkeyId = 0x534C;
    private const int WmHotkey = 0x0312;
    private HwndSource? _source;
    public event EventHandler? Pressed;

    public void Register(IntPtr handle, string gesture)
    {
        Unregister();
        if (!TryParse(gesture, out var modifiers, out var key)) throw new ArgumentException("Invalid hotkey. Example: F1 or Ctrl+Alt+T.", nameof(gesture));
        if (!RegisterHotKey(handle, HotkeyId, modifiers, (uint)KeyInterop.VirtualKeyFromKey(key)))
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Hotkey {gesture} is already in use.");
        _source = HwndSource.FromHwnd(handle);
        _source.AddHook(WndProc);
    }

    public void Unregister()
    {
        if (_source is null) return;
        _source.RemoveHook(WndProc);
        UnregisterHotKey(_source.Handle, HotkeyId);
        _source = null;
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            Pressed?.Invoke(this, EventArgs.Empty);
        }
        return IntPtr.Zero;
    }

    private static bool TryParse(string gesture, out uint modifiers, out Key key)
    {
        modifiers = 0; key = Key.None;
        foreach (var part in gesture.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase)) modifiers |= 0x0002;
            else if (part.Equals("Alt", StringComparison.OrdinalIgnoreCase)) modifiers |= 0x0001;
            else if (part.Equals("Shift", StringComparison.OrdinalIgnoreCase)) modifiers |= 0x0004;
            else if (part.Equals("Win", StringComparison.OrdinalIgnoreCase)) modifiers |= 0x0008;
            else if (!Enum.TryParse(part, true, out key)) return false;
        }
        return key != Key.None;
    }

    public void Dispose() => Unregister();
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint virtualKey);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}
