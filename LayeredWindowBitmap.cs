using System.Drawing;
using System.Runtime.InteropServices;

namespace FControl;

internal static class LayeredWindowBitmap
{
    private const uint UlwAlpha = 0x00000002;
    private const byte AcSrcOver = 0x00;
    private const byte AcSrcAlpha = 0x01;

    public static bool Apply(nint hwnd, Bitmap bitmap, int x, int y, byte opacity = 255)
    {
        var screenDc = nint.Zero;
        var memoryDc = nint.Zero;
        var bitmapHandle = nint.Zero;
        var oldBitmap = nint.Zero;

        try
        {
            screenDc = GetDC(0);
            memoryDc = CreateCompatibleDC(screenDc);
            bitmapHandle = bitmap.GetHbitmap(Color.FromArgb(0));
            oldBitmap = SelectObject(memoryDc, bitmapHandle);

            var destination = new NativePoint { X = x, Y = y };
            var size = new NativeSize { Cx = bitmap.Width, Cy = bitmap.Height };
            var source = new NativePoint { X = 0, Y = 0 };
            var blend = new BlendFunction { BlendOp = AcSrcOver, BlendFlags = 0, SourceConstantAlpha = opacity, AlphaFormat = AcSrcAlpha };
            return UpdateLayeredWindow(hwnd, screenDc, ref destination, ref size, memoryDc, ref source, 0, ref blend, UlwAlpha);
        }
        finally
        {
            if (oldBitmap != nint.Zero && memoryDc != nint.Zero) _ = SelectObject(memoryDc, oldBitmap);
            if (bitmapHandle != nint.Zero) _ = DeleteObject(bitmapHandle);
            if (memoryDc != nint.Zero) _ = DeleteDC(memoryDc);
            if (screenDc != nint.Zero) _ = ReleaseDC(0, screenDc);
        }
    }

    [DllImport("user32.dll")] private static extern nint GetDC(nint hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint hWnd, nint hdc);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint hdc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint hdc);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint hdc, nint hgdiobj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint hObject);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool UpdateLayeredWindow(nint hwnd, nint hdcDst, ref NativePoint pptDst, ref NativeSize psize, nint hdcSrc, ref NativePoint pptSrc, uint crKey, ref BlendFunction pblend, uint dwFlags);
    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X; public int Y; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeSize { public int Cx; public int Cy; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct BlendFunction { public byte BlendOp; public byte BlendFlags; public byte SourceConstantAlpha; public byte AlphaFormat; }
}
