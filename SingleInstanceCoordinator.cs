using System.Runtime.InteropServices;

namespace WindowShot;

internal sealed class SingleInstanceCoordinator : IDisposable
{
    private const string MutexName = @"Local\WindowShot.SingleInstance";
    private const string ShowEventName = @"Local\WindowShot.ShowSettings";
    private const uint AllowAnyProcess = uint.MaxValue;

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showEvent;
    private RegisteredWaitHandle? _registeredWait;
    private bool _disposed;

    public SingleInstanceCoordinator()
    {
        _mutex = new Mutex(true, MutexName, out var isFirstInstance);
        IsFirstInstance = isFirstInstance;
        _showEvent = new EventWaitHandle(
            false,
            EventResetMode.AutoReset,
            ShowEventName);
    }

    public bool IsFirstInstance { get; }

    public event EventHandler? ShowSettingsRequested;

    public void StartListening()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        _registeredWait ??= ThreadPool.RegisterWaitForSingleObject(
            _showEvent,
            (_, _) => ShowSettingsRequested?.Invoke(this, EventArgs.Empty),
            null,
            Timeout.Infinite,
            false);
    }

    public void ShowExistingInstance()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        // Запущенный пользователем второй процесс передаёт первому право активации окна.
        AllowSetForegroundWindow(AllowAnyProcess);
        _showEvent.Set();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _registeredWait?.Unregister(null);
        _showEvent.Dispose();

        if (IsFirstInstance)
        {
            _mutex.ReleaseMutex();
        }

        _mutex.Dispose();
        _disposed = true;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(uint processId);
}
