using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WindowShot;

internal sealed class KeyboardCapture : IDisposable
{
    private const int WhKeyboardLowLevel = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;

    private readonly HookProcedure _hookProcedure;
    private IntPtr _hookHandle;
    private HotkeyModifiers _pressedModifiers;

    public KeyboardCapture()
    {
        _hookProcedure = HookCallback;
    }

    public event EventHandler<HotkeyCapturedEventArgs>? GestureCaptured;

    public event EventHandler? InvalidCombinationEntered;

    public event EventHandler? CancelRequested;

    public bool IsCapturing => _hookHandle != IntPtr.Zero;

    public void Start()
    {
        if (IsCapturing)
        {
            return;
        }

        // Низкоуровневый hook нужен, чтобы перехватить Win-комбинации до оболочки Windows.
        _hookHandle = SetWindowsHookEx(
            WhKeyboardLowLevel,
            _hookProcedure,
            GetModuleHandle(null),
            0);

        if (_hookHandle == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    public void Stop()
    {
        if (!IsCapturing)
        {
            return;
        }

        UnhookWindowsHookEx(_hookHandle);
        _hookHandle = IntPtr.Zero;
        _pressedModifiers = HotkeyModifiers.None;
    }

    public void Dispose()
    {
        Stop();
    }

    private IntPtr HookCallback(int code, IntPtr message, IntPtr data)
    {
        if (code < 0 || !IsCapturing)
        {
            return CallNextHookEx(_hookHandle, code, message, data);
        }

        var messageId = message.ToInt32();
        if (messageId is WmKeyDown or WmSysKeyDown)
        {
            var hookData = Marshal.PtrToStructure<KeyboardHookData>(data);
            var key = (Keys)hookData.VirtualKeyCode;

            if (TryGetModifier(key, out var modifier))
            {
                _pressedModifiers |= modifier;
                return new IntPtr(1);
            }

            if (key == Keys.Escape)
            {
                CancelRequested?.Invoke(this, EventArgs.Empty);
                return new IntPtr(1);
            }

            var gesture = new HotkeyGesture(_pressedModifiers, key);
            if (gesture.IsValid)
            {
                GestureCaptured?.Invoke(
                    this,
                    new HotkeyCapturedEventArgs(gesture));
            }
            else
            {
                InvalidCombinationEntered?.Invoke(this, EventArgs.Empty);
            }

            return new IntPtr(1);
        }

        if (messageId is WmKeyUp or WmSysKeyUp)
        {
            var hookData = Marshal.PtrToStructure<KeyboardHookData>(data);
            var key = (Keys)hookData.VirtualKeyCode;
            if (TryGetModifier(key, out var modifier))
            {
                _pressedModifiers &= ~modifier;
            }

            return new IntPtr(1);
        }

        return CallNextHookEx(_hookHandle, code, message, data);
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

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}

internal sealed class HotkeyCapturedEventArgs(HotkeyGesture gesture) : EventArgs
{
    public HotkeyGesture Gesture { get; } = gesture;
}
