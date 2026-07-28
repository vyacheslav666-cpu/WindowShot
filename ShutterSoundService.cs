using System.Runtime.InteropServices;

namespace WindowShot;

internal sealed class ShutterSoundService
{
    private const uint SndMemory = 0x0004;
    private const uint SndNodefault = 0x0002;
    private const int SampleRate = 22050;
    private static readonly byte[] Sound = CreateSound();

    public void Play()
    {
        // SND_SYNC гарантирует, что массив WAV остаётся в памяти до конца короткого звука.
        PlaySound(Sound, IntPtr.Zero, SndMemory | SndNodefault);
    }

    private static byte[] CreateSound()
    {
        const int durationMilliseconds = 105;
        var sampleCount = SampleRate * durationMilliseconds / 1000;
        var pcmSize = sampleCount * sizeof(short);
        var wav = new byte[44 + pcmSize];

        WriteAscii(wav, 0, "RIFF");
        WriteInt32(wav, 4, 36 + pcmSize);
        WriteAscii(wav, 8, "WAVE");
        WriteAscii(wav, 12, "fmt ");
        WriteInt32(wav, 16, 16);
        WriteInt16(wav, 20, 1);
        WriteInt16(wav, 22, 1);
        WriteInt32(wav, 24, SampleRate);
        WriteInt32(wav, 28, SampleRate * sizeof(short));
        WriteInt16(wav, 32, sizeof(short));
        WriteInt16(wav, 34, 16);
        WriteAscii(wav, 36, "data");
        WriteInt32(wav, 40, pcmSize);

        var random = new Random(1984);
        for (var index = 0; index < sampleCount; index++)
        {
            var time = index / (double)SampleRate;
            var firstClick = Envelope(time, 0.000, 0.026);
            var secondClick = Envelope(time, 0.047, 0.035);
            var noise = random.NextDouble() * 2.0 - 1.0;
            var tone = Math.Sin(2.0 * Math.PI * 1450.0 * time);
            var sample = (short)(short.MaxValue * (noise * 0.72 + tone * 0.28) *
                                 Math.Min(1.0, firstClick + secondClick) * 0.55);
            WriteInt16(wav, 44 + index * sizeof(short), sample);
        }

        return wav;
    }

    private static double Envelope(double time, double start, double duration)
    {
        var elapsed = time - start;
        return elapsed >= 0 && elapsed < duration
            ? Math.Pow(1.0 - elapsed / duration, 3)
            : 0.0;
    }

    private static void WriteAscii(byte[] target, int offset, string value) =>
        System.Text.Encoding.ASCII.GetBytes(value, target.AsSpan(offset));

    private static void WriteInt16(byte[] target, int offset, short value) =>
        BitConverter.TryWriteBytes(target.AsSpan(offset), value);

    private static void WriteInt32(byte[] target, int offset, int value) =>
        BitConverter.TryWriteBytes(target.AsSpan(offset), value);

    [DllImport("winmm.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(
        byte[] sound,
        IntPtr moduleHandle,
        uint flags);
}
