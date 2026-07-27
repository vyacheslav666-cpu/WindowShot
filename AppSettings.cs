namespace WindowShot;

internal sealed class AppSettings
{
    public int HotkeyModifiers { get; set; } = (int)WindowShot.HotkeyModifiers.Alt;

    public int HotkeyKey { get; set; } = (int)Keys.PrintScreen;

    public bool BackgroundNoticeShown { get; set; }

    public HotkeyGesture GetHotkey()
    {
        var gesture = new HotkeyGesture(
            (HotkeyModifiers)HotkeyModifiers,
            (Keys)HotkeyKey);
        return gesture.IsValid ? gesture : HotkeyGesture.Default;
    }

    public void SetHotkey(HotkeyGesture gesture)
    {
        HotkeyModifiers = (int)gesture.Modifiers;
        HotkeyKey = (int)gesture.Key;
    }
}
