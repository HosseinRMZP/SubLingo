using System.Threading;
using System.Windows;

namespace SubLingo.Services;

public sealed class SingleInstanceService : IDisposable
{
    private const string MutexName = @"Local\SubLingo.Desktop.SingleInstance";
    private const string ShowEventName = @"Local\SubLingo.Desktop.ShowMainWindow";
    private readonly Mutex _mutex;
    private readonly bool _isOwner;
    private EventWaitHandle? _showEvent;
    private CancellationTokenSource? _cancellation;

    public SingleInstanceService()
    {
        _mutex = new Mutex(true, MutexName, out _isOwner);
    }

    public bool IsOwner => _isOwner;

    public void NotifyExistingInstance()
    {
        try { using var existing = EventWaitHandle.OpenExisting(ShowEventName); existing.Set(); }
        catch (WaitHandleCannotBeOpenedException) { }
    }

    public void Listen(Window mainWindow)
    {
        if (!_isOwner) return;
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _cancellation = new CancellationTokenSource();
        var token = _cancellation.Token;
        _ = Task.Run(() =>
        {
            var handles = new[] { _showEvent, token.WaitHandle };
            while (WaitHandle.WaitAny(handles) == 0)
                mainWindow.Dispatcher.BeginInvoke(() =>
                {
                    mainWindow.Show();
                    mainWindow.WindowState = WindowState.Normal;
                    mainWindow.Activate();
                });
        }, token);
    }

    public void Dispose()
    {
        _cancellation?.Cancel();
        _showEvent?.Set();
        _showEvent?.Dispose();
        _cancellation?.Dispose();
        if (_isOwner) _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
