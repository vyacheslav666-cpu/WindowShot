namespace WindowShot;

[Flags]
internal enum HotkeyModifiers : uint
{
    None = 0,
    Alt = 0x0001,
    Control = 0x0002,
    Shift = 0x0004,
    Win = 0x0008
}

internal readonly record struct HotkeyGesture(HotkeyModifiers Modifiers, Keys Key)
{
    public static HotkeyGesture Default => new(HotkeyModifiers.Alt, Keys.PrintScreen);

    public bool IsValid =>
        Key != Keys.None &&
        !IsModifierKey(Key) &&
        (int)Key is > 0 and <= 0xFF &&
        (Modifiers != HotkeyModifiers.None || IsStandaloneKeyAllowed(Key));

    public string DisplayText
    {
        get
        {
            var parts = new List<string>(5);

            AddModifier(parts, HotkeyModifiers.Control, "Ctrl");
            AddModifier(parts, HotkeyModifiers.Alt, "Alt");
            AddModifier(parts, HotkeyModifiers.Shift, "Shift");
            AddModifier(parts, HotkeyModifiers.Win, "Win");
            parts.Add(FormatKey(Key));

            return string.Join(" + ", parts);
        }
    }

    public static bool IsModifierKey(Keys key) =>
        key is Keys.ControlKey
            or Keys.LControlKey
            or Keys.RControlKey
            or Keys.Menu
            or Keys.LMenu
            or Keys.RMenu
            or Keys.ShiftKey
            or Keys.LShiftKey
            or Keys.RShiftKey
            or Keys.LWin
            or Keys.RWin;

    public static bool IsStandaloneKeyAllowed(Keys key) =>
        key is >= Keys.F1 and <= Keys.F24;

    private void AddModifier(
        ICollection<string> parts,
        HotkeyModifiers modifier,
        string displayName)
    {
        if (Modifiers.HasFlag(modifier))
        {
            parts.Add(displayName);
        }
    }

    private static string FormatKey(Keys key)
    {
        if (key is >= Keys.A and <= Keys.Z)
        {
            return key.ToString();
        }

        if (key is >= Keys.D0 and <= Keys.D9)
        {
            return ((int)key - (int)Keys.D0).ToString();
        }

        return key switch
        {
            Keys.PrintScreen => "PrintScreen",
            Keys.Space => "Space",
            Keys.Enter => "Enter",
            Keys.Escape => "Esc",
            Keys.Back => "Backspace",
            Keys.Delete => "Delete",
            Keys.Insert => "Insert",
            Keys.PageUp => "PageUp",
            Keys.PageDown => "PageDown",
            _ => key.ToString()
        };
    }
}
