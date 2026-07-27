using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WindowShot;

internal sealed class HotkeyManager : NativeWindow, IDisposable
{
    private const int HotkeyId = 1;
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;

    private HotkeyGesture? _current;
    private bool _registered;
    private bool _disposed;

    public HotkeyManager()
    {
        CreateHandle(new CreateParams
        {
            Caption = "WindowShot.HotkeyWindow",
            Parent = new IntPtr(-3)
        });
    }

    public event EventHandler? Pressed;

    public HotkeyGesture? Current => _current;

    public bool TryRegister(HotkeyGesture gesture, out string? errorMessage)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!gesture.IsValid)
        {
            errorMessage =
                "Можно назначить F1–F24 без модификаторов. Для остальных клавиш " +
                "добавьте Ctrl, Alt, Shift или Win.";
            return false;
        }

        if (_registered)
        {
            errorMessage = "Горячая клавиша уже зарегистрирована приложением.";
            return false;
        }

        if (!Register(gesture, out errorMessage))
        {
            return false;
        }

        _current = gesture;
        _registered = true;
        return true;
    }

    public void Suspend()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_registered)
        {
            UnregisterHotKey(Handle, HotkeyId);
            _registered = false;
        }
    }

    public bool TryChange(HotkeyGesture gesture, out string? errorMessage)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_registered)
        {
            throw new InvalidOperationException(
                "Перед изменением горячей клавиши нужно включить режим переназначения.");
        }

        if (!gesture.IsValid)
        {
            errorMessage =
                "Можно назначить F1–F24 без модификаторов. Для остальных клавиш " +
                "добавьте Ctrl, Alt, Shift или Win.";
            return false;
        }

        if (!Register(gesture, out errorMessage))
        {
            return false;
        }

        _current = gesture;
        _registered = true;
        return true;
    }

    public bool TryResume(out string? errorMessage)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_registered)
        {
            errorMessage = null;
            return true;
        }

        if (_current is not { } current)
        {
            errorMessage = "Нет сохранённой горячей клавиши для восстановления.";
            return false;
        }

        if (!Register(current, out errorMessage))
        {
            return false;
        }

        _registered = true;
        return true;
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == WmHotkey && message.WParam.ToInt32() == HotkeyId)
        {
            Pressed?.Invoke(this, EventArgs.Empty);
        }

        base.WndProc(ref message);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Suspend();
        DestroyHandle();
        _disposed = true;
    }

    private bool Register(HotkeyGesture gesture, out string? errorMessage)
    {
        // MOD_NOREPEAT не даёт удерживаемой клавише создавать очередь снимков.
        var modifiers = (uint)gesture.Modifiers | ModNoRepeat;
        if (!RegisterHotKey(Handle, HotkeyId, modifiers, (uint)gesture.Key))
        {
            var error = new Win32Exception(Marshal.GetLastWin32Error());
            errorMessage =
                $"{gesture.DisplayText} уже используется другой программой " +
                $"или недоступна в Windows. Системная ошибка: {error.Message}";
            return false;
        }

        errorMessage = null;
        return true;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(
        IntPtr windowHandle,
        int id,
        uint modifiers,
        uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr windowHandle, int id);
}
