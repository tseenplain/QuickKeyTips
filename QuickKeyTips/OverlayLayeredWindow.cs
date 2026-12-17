using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace QuickKeyTips;

/// <summary>将预乘 Alpha 的提示位图交给 Windows 进行逐像素合成。</summary>
internal static class OverlayLayeredWindow
{
    private const uint UlwAlpha = 2;
    private const byte AcSrcAlpha = 1;

    internal static void Present(IntPtr handle, Point position, OverlayTipLayout layout, SizeF dpi,
        Font font, OverlayStyleSettings style)
    {
        IntPtr dc = CreateCompatibleDC(IntPtr.Zero);
        if (dc == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        IntPtr bitmap = IntPtr.Zero;
        IntPtr previous = IntPtr.Zero;
        try
        {
            Size size = layout.Size;
            var header = new BitmapInfoHeader
            {
                Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
                Width = size.Width,
                Height = -size.Height, // 自上而下排列，与绘图位图的坐标方向一致。
                Planes = 1,
                BitCount = 32
            };
            bitmap = CreateDIBSection(dc, in header, 0, out IntPtr bits, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            using (var surface = new Bitmap(size.Width, size.Height, size.Width * 4, PixelFormat.Format32bppPArgb, bits))
            {
                layout.DrawSurface(surface, dpi, font, style);
            }

            previous = SelectObject(dc, bitmap);
            if (previous == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            var blend = new BlendFunction
            {
                SourceConstantAlpha = (byte)Math.Round(style.Opacity * 255),
                AlphaFormat = AcSrcAlpha
            };
            Point origin = Point.Empty;
            if (!UpdateLayeredWindow(handle, IntPtr.Zero, in position, in size, dc, in origin, 0, in blend, UlwAlpha))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }
        finally
        {
            if (previous != IntPtr.Zero)
            {
                SelectObject(dc, previous);
            }

            if (bitmap != IntPtr.Zero)
            {
                DeleteObject(bitmap);
            }

            DeleteDC(dc);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        internal uint Size;
        internal int Width;
        internal int Height;
        internal ushort Planes;
        internal ushort BitCount;
        internal uint Compression;
        internal uint SizeImage;
        internal int XPelsPerMeter;
        internal int YPelsPerMeter;
        internal uint ColorsUsed;
        internal uint ColorsImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlendFunction
    {
        internal byte Operation;
        internal byte Flags;
        internal byte SourceConstantAlpha;
        internal byte AlphaFormat;
    }

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateDIBSection(IntPtr dc, in BitmapInfoHeader header, uint usage,
        out IntPtr bits, IntPtr section, uint offset);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr SelectObject(IntPtr dc, IntPtr handle);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr handle);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteDC(IntPtr dc);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr destinationDc, in Point position, in Size size,
        IntPtr sourceDc, in Point source, uint colorKey, in BlendFunction blend, uint flags);
}
