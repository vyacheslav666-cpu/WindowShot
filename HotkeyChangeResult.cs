namespace WindowShot;

internal readonly record struct HotkeyChangeResult(bool Success, string? ErrorMessage)
{
    public static HotkeyChangeResult Succeeded() => new(true, null);

    public static HotkeyChangeResult Failed(string message) => new(false, message);
}
