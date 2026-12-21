using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using FControl.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace FControl;

internal sealed class VolumeOverlay
{
    private const int Width = 236;
    private const int Height = 52;
    private const int Margin = 20;
    private const int WsPopup = unchecked((int)0x80000000);
    private const int WsExTopmost = 0x00000008;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExLayered = 0x00080000;
    private const int WsExNoActivate = 0x08000000;
    private const int SwShowNoActivate = 4;

    private readonly DispatcherTimer _hideTimer = new();
    private nint _hwnd;
    private ulong _displayId;

    public VolumeOverlay()
    {
        _hideTimer.Tick += (_, _) => Hide();
    }

    public void Show(int percent, bool muted)
    {
        ShowForWindow(GetForegroundWindow(), percent, muted);
    }

    private void ShowForWindow(nint foreground, int percent, bool muted)
    {
        _hideTimer.Stop();
        try
        {
            var display = foreground == 0
                ? DisplayArea.Primary
                : DisplayArea.GetFromWindowId(Microsoft.UI.Win32Interop.GetWindowIdFromWindow(foreground), DisplayAreaFallback.Primary);
            if (_displayId != display.DisplayId.Value)
            {
                Hide();
                _displayId = display.DisplayId.Value;
            }

            // WorkArea includes the monitor's desktop offset and excludes its taskbar.
            var work = display.WorkArea;
            if (_hwnd == 0)
            {
                const int style = WsExTopmost | WsExTransparent | WsExToolWindow | WsExLayered | WsExNoActivate;
                // Create on the target monitor so GetDpiForWindow uses its scale.
                _hwnd = CreateWindowEx(style, "STATIC", "FControl Volume", WsPopup,
                    work.X, work.Y, 1, 1, 0, 0, 0, 0);
                if (_hwnd == 0)
                {
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                }
            }

            var config = AppServices.Configuration.Current;
            var opacity = (byte)Math.Round(config.OverlayOpacityPercent * 255 / 100.0);
            var scale = GetDpiForWindow(_hwnd) / 96f;
            var rect = GetPlacement(work, scale);
            using var bitmap = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppPArgb);
            Draw(bitmap, scale, Math.Clamp(percent, 0, 100), muted);
            if (!LayeredWindowBitmap.Apply(_hwnd, bitmap, rect.X, rect.Y, opacity))
            {
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }

            ShowWindow(_hwnd, SwShowNoActivate);
            _hideTimer.Interval = TimeSpan.FromSeconds(config.VolumeOverlayDurationSeconds);
            _hideTimer.Start();
        }
        catch (Exception ex)
        {
            Hide();
            AppServices.Log.Warn($"音量条显示失败：{ex.Message}");
        }
    }

    public void Hide()
    {
        _hideTimer.Stop();
        if (_hwnd != 0)
        {
            DestroyWindow(_hwnd);
            _hwnd = 0;
        }
    }

    private static RectInt32 GetPlacement(RectInt32 work, float scale)
    {
        var width = (int)Math.Round(Width * scale);
        var height = (int)Math.Round(Height * scale);
        var margin = (int)Math.Round(Margin * scale);
        return new RectInt32(
            work.X + Math.Max(0, work.Width - width - margin),
            work.Y + Math.Max(0, work.Height - height - margin),
            width, height);
    }

    private static void Draw(Bitmap bitmap, float scale, int percent, bool muted)
    {
        using var graphics = Graphics.FromImage(bitmap);
        graphics.ScaleTransform(scale, scale);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        using var card = RoundedRect(0.5f, 0.5f, Width - 1, Height - 1, 12);
        using var background = new SolidBrush(Color.FromArgb(18, 25, 35));
        using var outline = new Pen(Color.FromArgb(48, Color.White));
        graphics.FillPath(background, card);
        graphics.DrawPath(outline, card);

        const int trackWidth = 116;
        using var track = RoundedRect(50, 23, trackWidth, 6, 3);
        using var rail = new SolidBrush(Color.FromArgb(76, 88, 102));
        graphics.FillPath(rail, track);
        if (percent > 0)
        {
            var filled = trackWidth * percent / 100f;
            using var level = RoundedRect(50, 23, filled, 6, Math.Min(3, filled / 2));
            using var accent = new SolidBrush(muted ? Color.FromArgb(151, 161, 175) : Color.FromArgb(96, 205, 255));
            graphics.FillPath(accent, level);
        }

        var glyph = muted ? "\uE74F" : percent switch
        {
            0 => "\uE992",
            <= 33 => "\uE993",
            <= 66 => "\uE994",
            _ => "\uE995"
        };
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var icon = new Font("Segoe MDL2 Assets", 19, GraphicsUnit.Pixel);
        using var number = new Font("Segoe UI Semibold", 16, GraphicsUnit.Pixel);
        graphics.DrawString(glyph, icon, muted ? Brushes.Orange : Brushes.White, new PointF(25, 26), centered);
        graphics.DrawString($"{percent}%", number, Brushes.White, new PointF(201, 26), centered);
    }

    private static GraphicsPath RoundedRect(float x, float y, float width, float height, float radius)
    {
        var d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + width - d, y, d, d, 270, 90);
        path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
        path.AddArc(x, y + height - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern nint CreateWindowEx(int exStyle, string className, string title, int style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint hwnd, int command);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint hwnd);
}
