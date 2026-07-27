using System.Drawing;
using System.Runtime.InteropServices;

namespace WindowShot;

internal sealed class ClipboardService
{
    private const int MaximumAttempts = 5;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(50);

    public void SetImage(Image image)
    {
        for (var attempt = 1; attempt <= MaximumAttempts; attempt++)
        {
            try
            {
                Clipboard.SetImage(image);
                return;
            }
            catch (ExternalException) when (attempt < MaximumAttempts)
            {
                Thread.Sleep(RetryDelay);
            }
        }
    }
}
