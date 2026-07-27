using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;

namespace WindowShot;

internal sealed class ActiveWindowCapture
{
    private const int DwmwaExtendedFrameBounds = 9;
    private const int Srccopy = 0x00CC0020;
    private const int CaptureBlt = 0x40000000;

    public Bitmap Capture()
    {
        var windowHandle = GetForegroundWindow();
        if (windowHandle == IntPtr.Zero)
        {
            throw new InvalidOperationException("Не удалось определить активное окно.");
        }

        var bounds = GetVisibleBounds(windowHandle);
        var width = bounds.Right - bounds.Left;
        var height = bounds.Bottom - bounds.Top;

        if (width <= 0 || height <= 0)
        {
            throw new InvalidOperationException("Активное окно не имеет видимой области.");
        }

        return CaptureScreenArea(bounds.Left, bounds.Top, width, height);
    }

    private static Rect GetVisibleBounds(IntPtr windowHandle)
    {
        // DWM возвращает видимые границы без невидимой рамки изменения размера.
        var result = DwmGetWindowAttribute(
            windowHandle,
            DwmwaExtendedFrameBounds,
            out var bounds,
            Marshal.SizeOf<Rect>());

        if (result == 0)
        {
            return bounds;
        }

        if (!GetWindowRect(windowHandle, out bounds))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        return bounds;
    }

    private static Bitmap CaptureScreenArea(int left, int top, int width, int height)
    {
        var screenDc = GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        var memoryDc = IntPtr.Zero;
        var bitmapHandle = IntPtr.Zero;
        var previousObject = IntPtr.Zero;

        try
        {
            memoryDc = CreateCompatibleDC(screenDc);
            if (memoryDc == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            bitmapHandle = CreateCompatibleBitmap(screenDc, width, height);
            if (bitmapHandle == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            previousObject = SelectObject(memoryDc, bitmapHandle);
            if (previousObject == IntPtr.Zero || previousObject == new IntPtr(-1))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            // CAPTUREBLT включает в результат многослойные окна, если это поддерживает DWM.
            if (!BitBlt(
                    memoryDc,
                    0,
                    0,
                    width,
                    height,
                    screenDc,
                    left,
                    top,
                    Srccopy | CaptureBlt))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            using var capturedImage = Image.FromHbitmap(bitmapHandle);
            return new Bitmap(capturedImage);
        }
        finally
        {
            if (previousObject != IntPtr.Zero && memoryDc != IntPtr.Zero)
            {
                SelectObject(memoryDc, previousObject);
            }

            if (bitmapHandle != IntPtr.Zero)
            {
                DeleteObject(bitmapHandle);
            }

            if (memoryDc != IntPtr.Zero)
            {
                DeleteDC(memoryDc);
            }

            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr windowHandle, out Rect rectangle);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(
        IntPtr windowHandle,
        int attribute,
        out Rect value,
        int valueSize);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetDC(IntPtr windowHandle);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr windowHandle, IntPtr deviceContext);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateCompatibleDC(IntPtr deviceContext);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateCompatibleBitmap(
        IntPtr deviceContext,
        int width,
        int height);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr SelectObject(IntPtr deviceContext, IntPtr gdiObject);

    [DllImport("gdi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool BitBlt(
        IntPtr destination,
        int destinationX,
        int destinationY,
        int width,
        int height,
        IntPtr source,
        int sourceX,
        int sourceY,
        int rasterOperation);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr gdiObject);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr deviceContext);
}
