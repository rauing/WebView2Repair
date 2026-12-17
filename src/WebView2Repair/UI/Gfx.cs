using System.Runtime.InteropServices;
using WebView2Repair.Core;

namespace WebView2Repair.UI;

/// <summary>
/// GDI+ 扁平 API 与双缓冲绘制辅助，用于自绘圆角卡片、按钮与进度条。
/// </summary>
internal static class Gfx
{
    private static IntPtr _token;

    [StructLayout(LayoutKind.Sequential)]
    private struct GdiplusStartupInput
    {
        public uint GdiplusVersion;
        public IntPtr DebugEventCallback;
        public int SuppressBackgroundThread;
        public int SuppressExternalCodecs;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TRACKMOUSEEVENT
    {
        public int cbSize;
        public uint dwFlags;
        public IntPtr hwndTrack;
        public uint dwHoverTime;
    }

    private const string GdiPlus = "gdiplus.dll";

    [DllImport(GdiPlus)]
    private static extern int GdiplusStartup(out IntPtr token, ref GdiplusStartupInput input, IntPtr output);

    [DllImport(GdiPlus)]
    private static extern int GdipCreateFromHDC(IntPtr hdc, out IntPtr graphics);

    [DllImport(GdiPlus)]
    private static extern int GdipDeleteGraphics(IntPtr graphics);

    [DllImport(GdiPlus)]
    private static extern int GdipSetSmoothingMode(IntPtr graphics, int smoothingMode);

    [DllImport(GdiPlus)]
    private static extern int GdipSetPixelOffsetMode(IntPtr graphics, int pixelOffsetMode);

    [DllImport(GdiPlus)]
    private static extern int GdipCreatePath(int brushMode, out IntPtr path);

    [DllImport(GdiPlus)]
    private static extern int GdipAddPathArc(IntPtr path, float x, float y, float width, float height, float startAngle, float sweepAngle);

    [DllImport(GdiPlus)]
    private static extern int GdipClosePathFigure(IntPtr path);

    [DllImport(GdiPlus)]
    private static extern int GdipDeletePath(IntPtr path);

    [DllImport(GdiPlus)]
    private static extern int GdipCreateSolidFill(uint color, out IntPtr brush);

    [DllImport(GdiPlus)]
    private static extern int GdipDeleteBrush(IntPtr brush);

    [DllImport(GdiPlus)]
    private static extern int GdipFillPath(IntPtr graphics, IntPtr brush, IntPtr path);

    [DllImport(GdiPlus)]
    private static extern int GdipCreatePen1(uint color, float width, int unit, out IntPtr pen);

    [DllImport(GdiPlus)]
    private static extern int GdipDrawPath(IntPtr graphics, IntPtr pen, IntPtr path);

    [DllImport(GdiPlus)]
    private static extern int GdipDrawLine(IntPtr graphics, IntPtr pen, float x1, float y1, float x2, float y2);

    [DllImport(GdiPlus)]
    private static extern int GdipDeletePen(IntPtr pen);

    [DllImport(GdiPlus)]
    private static extern int GdipFillRectangleI(IntPtr graphics, IntPtr brush, int x, int y, int width, int height);

    [DllImport(GdiPlus)]
    private static extern int GdipFillEllipse(IntPtr graphics, IntPtr brush, float x, float y, float width, float height);

    [DllImport("user32.dll")]
    public static extern IntPtr BeginPaint(IntPtr hWnd, IntPtr lpPaint);

    [DllImport("user32.dll")]
    public static extern bool EndPaint(IntPtr hWnd, IntPtr lpPaint);

    [DllImport("user32.dll")]
    public static extern bool InvalidateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);

    [DllImport("user32.dll")]
    public static extern bool GetClientRect(IntPtr hWnd, out NativeMethods.RECT lpRect);

    [DllImport("user32.dll")]
    public static extern IntPtr SetCapture(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool ReleaseCapture();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT lpEventTrack);

    [DllImport("user32.dll")]
    public static extern IntPtr SetTimer(IntPtr hWnd, IntPtr nIDEvent, uint uElapse, IntPtr lpTimerFunc);

    [DllImport("user32.dll")]
    public static extern bool KillTimer(IntPtr hWnd, IntPtr uIDEvent);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int DrawTextW(IntPtr hdc, string lpchText, int cchText, ref NativeMethods.RECT lprc, uint format);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int width, int height);

    [DllImport("gdi32.dll")]
    public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(IntPtr dst, int x, int y, int width, int height, IntPtr src, int sx, int sy, uint rop);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr obj);

    public static void Startup()
    {
        if (_token != IntPtr.Zero)
            return;
        var input = new GdiplusStartupInput { GdiplusVersion = 1 };
        if (GdiplusStartup(out var token, ref input, IntPtr.Zero) == 0)
            _token = token;
    }

    public static IntPtr BeginGraphics(IntPtr hdc)
    {
        if (GdipCreateFromHDC(hdc, out var g) != 0 || g == IntPtr.Zero)
            return IntPtr.Zero;
        GdipSetSmoothingMode(g, 4 /* AntiAlias */);
        GdipSetPixelOffsetMode(g, 2 /* HighQuality */);
        return g;
    }

    public static void EndGraphics(IntPtr g)
    {
        if (g != IntPtr.Zero)
            GdipDeleteGraphics(g);
    }

    public static void FillRect(IntPtr g, int x, int y, int width, int height, uint argb)
    {
        if (g == IntPtr.Zero || width <= 0 || height <= 0)
            return;
        if (GdipCreateSolidFill(argb, out var brush) != 0)
            return;
        GdipFillRectangleI(g, brush, x, y, width, height);
        GdipDeleteBrush(brush);
    }

    public static void FillRound(IntPtr g, float x, float y, float width, float height, float radius, uint argb)
    {
        if (g == IntPtr.Zero || width <= 0 || height <= 0)
            return;
        var path = CreateRoundPath(x, y, width, height, radius);
        if (path == IntPtr.Zero)
            return;
        if (GdipCreateSolidFill(argb, out var brush) == 0)
        {
            GdipFillPath(g, brush, path);
            GdipDeleteBrush(brush);
        }
        GdipDeletePath(path);
    }

    public static void DrawRound(IntPtr g, float x, float y, float width, float height, float radius, uint argb, float strokeWidth)
    {
        if (g == IntPtr.Zero || width <= 0 || height <= 0)
            return;
        var path = CreateRoundPath(x, y, width, height, radius);
        if (path == IntPtr.Zero)
            return;
        if (GdipCreatePen1(argb, strokeWidth, 0 /* UnitWorld */, out var pen) == 0)
        {
            GdipDrawPath(g, pen, path);
            GdipDeletePen(pen);
        }
        GdipDeletePath(path);
    }

    public static void FillCircle(IntPtr g, float x, float y, float size, uint argb)
    {
        if (g == IntPtr.Zero || size <= 0)
            return;
        if (GdipCreateSolidFill(argb, out var brush) == 0)
        {
            GdipFillEllipse(g, brush, x, y, size, size);
            GdipDeleteBrush(brush);
        }
    }

    public static void DrawLine(IntPtr g, float x1, float y1, float x2, float y2, uint argb, float strokeWidth)
    {
        if (g == IntPtr.Zero)
            return;
        if (GdipCreatePen1(argb, strokeWidth, 0 /* UnitWorld */, out var pen) == 0)
        {
            GdipDrawLine(g, pen, x1, y1, x2, y2);
            GdipDeletePen(pen);
        }
    }

    public static uint Rgb(uint argb)
    {
        uint r = (argb >> 16) & 0xFF;
        uint gg = (argb >> 8) & 0xFF;
        uint b = argb & 0xFF;
        return r | (gg << 8) | (b << 16);
    }

    private static IntPtr CreateRoundPath(float x, float y, float width, float height, float radius)
    {
        if (width <= 0 || height <= 0)
            return IntPtr.Zero;
        radius = Math.Max(0f, Math.Min(radius, Math.Min(width, height) / 2f));
        if (GdipCreatePath(0 /* FillModeAlternate */, out var path) != 0)
            return IntPtr.Zero;

        if (radius <= 0.01f)
        {
            GdipAddPathArc(path, x, y, width, height, 0, 360);
            GdipClosePathFigure(path);
            return path;
        }

        var d = radius * 2f;
        GdipAddPathArc(path, x, y, d, d, 180, 90);
        GdipAddPathArc(path, x + width - d, y, d, d, 270, 90);
        GdipAddPathArc(path, x + width - d, y + height - d, d, d, 0, 90);
        GdipAddPathArc(path, x, y + height - d, d, d, 90, 90);
        GdipClosePathFigure(path);
        return path;
    }

    /// <summary>双缓冲绘制：调用 draw 绘制到内存位图后一次性输出，避免闪烁。</summary>
    public static void RenderDoubleBuffered(IntPtr hWnd, int width, int height, Action<IntPtr, int, int> draw)
    {
        if (width <= 0 || height <= 0)
            return;

        var ps = Marshal.AllocHGlobal(128);
        try
        {
            var hdc = BeginPaint(hWnd, ps);
            if (hdc == IntPtr.Zero)
                return;
            try
            {
                var memDc = CreateCompatibleDC(hdc);
                if (memDc == IntPtr.Zero)
                    return;
                try
                {
                    var bmp = CreateCompatibleBitmap(hdc, width, height);
                    if (bmp == IntPtr.Zero)
                        return;
                    try
                    {
                        var old = SelectObject(memDc, bmp);
                        draw(memDc, width, height);
                        BitBlt(hdc, 0, 0, width, height, memDc, 0, 0, 0x00CC0020 /* SRCCOPY */);
                        SelectObject(memDc, old);
                    }
                    finally
                    {
                        DeleteObject(bmp);
                    }
                }
                finally
                {
                    DeleteDC(memDc);
                }
            }
            finally
            {
                EndPaint(hWnd, ps);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(ps);
        }
    }
}