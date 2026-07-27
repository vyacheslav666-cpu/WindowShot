using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WindowShot;

internal sealed class HotkeyManager : NativeWindow, IDisposable
{
    private const int HotkeyId = 1;
    private const int WmHotkey = 0x0312;
    private const int WmHookHotkey = 0x8001;
    private const int WhKeyboardLowLevel = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const uint ModNoRepeat = 0x4000;

    private readonly HookProcedure _hookProcedure;
    private HotkeyGesture? _current;
    private HotkeyModifiers _pressedModifiers;
    private Keys _suppressedKey;
    private IntPtr _hookHandle;
    private long _lastPressTick;
    private bool _registered;
    private bool _disposed;

    public HotkeyManager()
    {
        _hookProcedure = HookCallback;

        CreateHandle(new CreateParams
        {
            Caption = "WindowShot.HotkeyWindow",
            Parent = new IntPtr(-3)
        });

        // Hook остаётся резервным путём для игр и полноэкранных приложений,
        // которые не всегда пропускают WM_HOTKEY обычному фоновому процессу.
        _hookHandle = SetWindowsHookEx(
            WhKeyboardLowLevel,
            _hookProcedure,
            GetModuleHandle(null),
            0);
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
        if ((message.Msg == WmHotkey && message.WParam.ToInt32() == HotkeyId) ||
            message.Msg == WmHookHotkey)
        {
            var currentTick = Environment.TickCount64;
            if (currentTick - _lastPressTick >= 250)
            {
                _lastPressTick = currentTick;
                Pressed?.Invoke(this, EventArgs.Empty);
            }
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

        if (_hookHandle != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }

        DestroyHandle();
        _disposed = true;
    }

    private IntPtr HookCallback(int code, IntPtr message, IntPtr data)
    {
        if (code < 0 || _disposed)
        {
            return CallNextHookEx(_hookHandle, code, message, data);
        }

        var messageId = message.ToInt32();
        var hookData = Marshal.PtrToStructure<KeyboardHookData>(data);
        var key = (Keys)hookData.VirtualKeyCode;

        if (messageId is WmKeyDown or WmSysKeyDown)
        {
            if (TryGetModifier(key, out var modifier))
            {
                _pressedModifiers |= modifier;
                return CallNextHookEx(_hookHandle, code, message, data);
            }

            if (_suppressedKey == key)
            {
                return new IntPtr(1);
            }

            var gesture = new HotkeyGesture(
                _pressedModifiers | ReadPressedModifiers(),
                key);

            if (_registered && _current == gesture)
            {
                _suppressedKey = key;
                PostMessage(Handle, WmHookHotkey, IntPtr.Zero, IntPtr.Zero);
                return new IntPtr(1);
            }
        }
        else if (messageId is WmKeyUp or WmSysKeyUp)
        {
            if (TryGetModifier(key, out var modifier))
            {
                _pressedModifiers &= ~modifier;
            }

            if (_suppressedKey == key)
            {
                _suppressedKey = Keys.None;
                return new IntPtr(1);
            }
        }

        return CallNextHookEx(_hookHandle, code, message, data);
    }

    private static HotkeyModifiers ReadPressedModifiers()
    {
        var modifiers = HotkeyModifiers.None;

        if (IsKeyPressed(Keys.ControlKey))
        {
            modifiers |= HotkeyModifiers.Control;
        }

        if (IsKeyPressed(Keys.Menu))
        {
            modifiers |= HotkeyModifiers.Alt;
        }

        if (IsKeyPressed(Keys.ShiftKey))
        {
            modifiers |= HotkeyModifiers.Shift;
        }

        if (IsKeyPressed(Keys.LWin) || IsKeyPressed(Keys.RWin))
        {
            modifiers |= HotkeyModifiers.Win;
        }

        return modifiers;
    }

    private static bool TryGetModifier(Keys key, out HotkeyModifiers modifier)
    {
        if (key is Keys.ControlKey or Keys.LControlKey or Keys.RControlKey)
        {
            modifier = HotkeyModifiers.Control;
            return true;
        }

        if (key is Keys.Menu or Keys.LMenu or Keys.RMenu)
        {
            modifier = HotkeyModifiers.Alt;
            return true;
        }

        if (key is Keys.ShiftKey or Keys.LShiftKey or Keys.RShiftKey)
        {
            modifier = HotkeyModifiers.Shift;
            return true;
        }

        if (key is Keys.LWin or Keys.RWin)
        {
            modifier = HotkeyModifiers.Win;
            return true;
        }

        modifier = HotkeyModifiers.None;
        return false;
    }

    private static bool IsKeyPressed(Keys key) =>
        (GetAsyncKeyState((int)key) & 0x8000) != 0;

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

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardHookData
    {
        public uint VirtualKeyCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }

    private delegate IntPtr HookProcedure(int code, IntPtr message, IntPtr data);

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

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(
        int hookId,
        HookProcedure callback,
        IntPtr moduleHandle,
        uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hookHandle);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(
        IntPtr hookHandle,
        int code,
        IntPtr message,
        IntPtr data);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(
        IntPtr windowHandle,
        int message,
        IntPtr wParam,
        IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}
