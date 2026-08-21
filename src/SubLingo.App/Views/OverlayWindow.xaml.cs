using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using SubLingo.ViewModels;

namespace SubLingo.Views;

public partial class OverlayWindow : Window
{
    private readonly System.Windows.Threading.DispatcherTimer _timer;
    private string _position;
    private readonly bool _persistent;
    public OverlayWindow(OverlayViewModel viewModel, int durationSeconds, string position, bool persistent)
    {
        InitializeComponent(); DataContext = viewModel;
        _position = position;
        _persistent = persistent;
        _timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Clamp(durationSeconds, 2, 30)) };
        _timer.Tick += (_, _) => { if (!IsMouseOver) FadeOut(); };
        MouseEnter += (_, _) => { if (!_persistent) _timer.Stop(); };
        MouseLeave += (_, _) => { if (!_persistent) _timer.Start(); };
        Loaded += (_, _) => { if (!_persistent) _timer.Start(); };
    }

    public void UpdateContent(OverlayViewModel viewModel, string position)
    {
        DataContext = viewModel;
        _position = position;
        UpdateLayout();
        PlaceNearVlc();
    }

    public void ShowNearVlc()
    {
        PlaceNearVlc(initialShow: true);
    }

    private void PlaceNearVlc(bool initialShow = false)
    {
        var vlc = Process.GetProcessesByName("vlc").FirstOrDefault(p => p.MainWindowHandle != IntPtr.Zero);
        var screen = vlc is null ? System.Windows.Forms.Screen.PrimaryScreen! : System.Windows.Forms.Screen.FromHandle(vlc.MainWindowHandle);
        var area = screen.WorkingArea;
        Left = _position switch
        {
            "BottomLeft" or "TopLeft" => area.Left + 48,
            "BottomRight" or "TopRight" => area.Right - Width - 48,
            _ => area.Left + (area.Width - Width) / 2.0
        };
        Top = _position.StartsWith("Top", StringComparison.Ordinal) ? area.Top + 48 : area.Bottom - 48 - Math.Max(ActualHeight, 260);
        if (initialShow && !IsVisible) Show();
        Top = _position.StartsWith("Top", StringComparison.Ordinal) ? area.Top + 48 : area.Bottom - ActualHeight - 48;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        var styles = GetWindowLongPtr(handle, -20).ToInt64();
        SetWindowLongPtr(handle, -20, new IntPtr(styles | 0x08000000L | 0x00000080L));
    }

    private void FadeOut()
    {
        _timer.Stop();
        var animation = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(260));
        animation.Completed += (_, _) => Close();
        BeginAnimation(OpacityProperty, animation);
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
}
