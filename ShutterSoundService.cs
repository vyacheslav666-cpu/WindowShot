using System.Reflection;
using System.Runtime.InteropServices;

namespace WindowShot;

internal sealed class ShutterSoundService
{
    private const string ResourceName = "WindowShot.Assets.shutter.mp3";
    private static readonly byte[] Sound = LoadSound();

    public void Play()
    {
        if (Sound.Length == 0)
        {
            return;
        }

        var temporaryFile = Path.Combine(
            Path.GetTempPath(),
            $"WindowShot-{Guid.NewGuid():N}.mp3");
        var alias = $"WindowShotShutter{Guid.NewGuid():N}";

        try
        {
            File.WriteAllBytes(temporaryFile, Sound);

            // MCI позволяет воспроизвести встроенный MP3 штатными средствами Windows.
            if (MciSendString(
                    $"open \"{temporaryFile}\" type mpegvideo alias {alias}",
                    null,
                    0,
                    IntPtr.Zero) != 0)
            {
                return;
            }

            MciSendString($"play {alias} wait", null, 0, IntPtr.Zero);
        }
        catch
        {
            // Ошибка звука не должна отменять уже сделанный снимок.
        }
        finally
        {
            MciSendString($"close {alias}", null, 0, IntPtr.Zero);

            try
            {
                File.Delete(temporaryFile);
            }
            catch
            {
                // Временный файл будет очищен Windows позднее.
            }
        }
    }

    private static byte[] LoadSound()
    {
        using var stream = Assembly
            .GetExecutingAssembly()
            .GetManifestResourceStream(ResourceName);

        if (stream is null)
        {
            return [];
        }

        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    [DllImport("winmm.dll", EntryPoint = "mciSendStringW", CharSet = CharSet.Unicode)]
    private static extern int MciSendString(
        string command,
        System.Text.StringBuilder? returnValue,
        int returnLength,
        IntPtr callback);
}
