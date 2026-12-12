using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Rug;

/// <summary>
/// Reads the tone of whatever the desktop is actually showing right now: static wallpaper, slideshow, a solid
/// colour, or a scene drawn by Wallpaper Engine. It captures the screen beside the rug and keeps only blocks that
/// belong to the desktop, so no wallpaper path and no specific wallpaper app is assumed.
/// </summary>
internal static class DesktopToneSampler
{
    private const int Block = 16;
    private const int Step = 32;
    private const int MinBlocks = 24;
    private const int RugMargin = 48;
    private const int IconMargin = 24;

    private const uint SPI_GETWORKAREA = 0x0030;
    private const uint SRCCOPY = 0x00CC0020;
    private const uint GA_ROOT = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int x, y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinRect { public int left, top, right, bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BITMAPINFO { public BITMAPINFOHEADER bmiHeader; }

    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("user32.dll")] private static extern bool SystemParametersInfoW(uint action, uint param, ref WinRect value, uint winIni);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(POINT point);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int maxCount);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr hdcDest, int x, int y, int cx, int cy, IntPtr hdcSrc, int x1, int y1, uint rop);

    private struct Acc
    {
        private double _l, _a, _b, _l2, _a2, _b2;
        public int N;

        public void Add(float l, float a, float b)
        {
            _l += l; _a += a; _b += b;
            _l2 += l * l; _a2 += a * a; _b2 += b * b;
            N++;
        }

        public ToneSample Build()
        {
            if (N == 0) return default;
            double n = N;
            float ml = (float)(_l / n), ma = (float)(_a / n), mb = (float)(_b / n);
            float vl = (float)Math.Max(0, _l2 / n - ml * ml);
            float va = (float)Math.Max(0, _a2 / n - ma * ma);
            float vb = (float)Math.Max(0, _b2 / n - mb * mb);
            return new ToneSample(ml, ma, mb, MathF.Sqrt(vl), MathF.Sqrt(va), MathF.Sqrt(vb), N);
        }
    }

    /// <summary>
    /// Samples the current desktop. <paramref name="nativeBounds"/> is the rug's AABB in the renderer's bottom-up
    /// screen coordinates; <paramref name="iconBumps"/> is the five-float-per-icon list the overlay already scans.
    /// The screen is tried first; a readable wallpaper file is the fallback when windows hide it.
    /// </summary>
    public static ToneSample? Sample(float[]? nativeBounds, int screenWidth, int screenHeight, float[]? iconBumps, out ToneSource source)
    {
        source = ToneSource.None;
        if (screenWidth <= 0 || screenHeight <= 0) return null;

        Rectangle rug = RugRectangle(nativeBounds, screenWidth, screenHeight);
        WinRect work = WorkArea(screenWidth, screenHeight);

        ToneSample? screen = SampleScreen(work, rug, screenWidth, screenHeight, iconBumps);
        if (screen != null)
        {
            source = ToneSource.Screen;
            return screen;
        }

        ToneSample? file = SampleWallpaperFile();
        if (file != null)
        {
            source = ToneSource.WallpaperFile;
            return file;
        }
        return null;
    }

    private static Rectangle RugRectangle(float[]? bounds, int screenWidth, int screenHeight)
    {
        if (bounds == null || bounds.Length < 4) return Rectangle.Empty;
        float minX = MathF.Min(bounds[0], bounds[2]);
        float maxX = MathF.Max(bounds[0], bounds[2]);
        float minY = MathF.Min(bounds[1], bounds[3]);
        float maxY = MathF.Max(bounds[1], bounds[3]);
        if (maxX - minX < 1 || maxY - minY < 1) return Rectangle.Empty; // the rug has not been laid out yet

        int left = (int)MathF.Round(minX);
        int right = (int)MathF.Round(maxX);
        int top = (int)MathF.Round(screenHeight - maxY);
        int bottom = (int)MathF.Round(screenHeight - minY);
        var rug = Rectangle.FromLTRB(left, top, right, bottom);
        rug.Inflate(RugMargin, RugMargin);
        return rug;
    }

    private static WinRect WorkArea(int screenWidth, int screenHeight)
    {
        var rect = new WinRect { left = 0, top = 0, right = screenWidth, bottom = screenHeight };
        if (SystemParametersInfoW(SPI_GETWORKAREA, 0, ref rect, 0))
        {
            rect.left = Math.Max(0, rect.left);
            rect.top = Math.Max(0, rect.top);
            rect.right = Math.Min(screenWidth, rect.right);
            rect.bottom = Math.Min(screenHeight, rect.bottom);
            if (rect.right - rect.left > 0 && rect.bottom - rect.top > 0) return rect;
        }
        return new WinRect { left = 0, top = 0, right = screenWidth, bottom = screenHeight };
    }

    private static ToneSample? SampleScreen(WinRect work, Rectangle rug, int screenWidth, int screenHeight, float[]? bumps)
    {
        int w = work.right - work.left, h = work.bottom - work.top;
        if (w <= 0 || h <= 0) return null;

        IntPtr screenDc = IntPtr.Zero, memDc = IntPtr.Zero, dib = IntPtr.Zero, old = IntPtr.Zero;
        try
        {
            screenDc = GetDC(IntPtr.Zero);
            if (screenDc == IntPtr.Zero) return null;
            memDc = CreateCompatibleDC(screenDc);
            if (memDc == IntPtr.Zero) return null;

            var info = new BITMAPINFO
            {
                bmiHeader = new BITMAPINFOHEADER
                {
                    biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = w,
                    biHeight = -h,
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0,
                },
            };
            dib = CreateDIBSection(memDc, ref info, 0, out IntPtr bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero) return null;
            old = SelectObject(memDc, dib);
            if (!BitBlt(memDc, 0, 0, w, h, screenDc, work.left, work.top, SRCCOPY)) return null;

            var pixels = new byte[w * h * 4];
            Marshal.Copy(bits, pixels, 0, pixels.Length);

            var acc = new Acc();
            var windows = new Dictionary<IntPtr, bool>();
            for (int y = 0; y + Block <= h; y += Step)
            {
                for (int x = 0; x + Block <= w; x += Step)
                {
                    int cx = work.left + x + Block / 2;
                    int cy = work.top + y + Block / 2;
                    if (!rug.IsEmpty && rug.Contains(cx, cy)) continue;
                    if (NearIcon(bumps, cx, cy, screenHeight)) continue;
                    if (!IsDesktopWindow(cx, cy, windows)) continue;

                    int sr = 0, sg = 0, sb = 0;
                    for (int dy = 0; dy < Block; dy++)
                    {
                        int row = (y + dy) * w;
                        for (int dx = 0; dx < Block; dx++)
                        {
                            int i = (row + x + dx) * 4;
                            sb += pixels[i];
                            sg += pixels[i + 1];
                            sr += pixels[i + 2];
                        }
                    }
                    int n = Block * Block;
                    ColorLab.SrgbToLab((byte)(sr / n), (byte)(sg / n), (byte)(sb / n), out float l, out float a, out float b);
                    acc.Add(l, a, b);
                }
            }
            return acc.N >= MinBlocks ? acc.Build() : null;
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            if (memDc != IntPtr.Zero && old != IntPtr.Zero) SelectObject(memDc, old);
            if (dib != IntPtr.Zero) DeleteObject(dib);
            if (memDc != IntPtr.Zero) DeleteDC(memDc);
            if (screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private static bool NearIcon(float[]? bumps, int x, int y, int screenHeight)
    {
        if (bumps == null) return false;
        for (int i = 0; i + 4 < bumps.Length; i += 5)
        {
            float dx = x - bumps[i];
            float dy = y - (screenHeight - bumps[i + 1]);
            float reach = bumps[i + 2] + IconMargin;
            if (dx * dx + dy * dy <= reach * reach) return true;
        }
        return false;
    }

    // A block counts only when the window under its centre belongs to the desktop or to a wallpaper engine that
    // draws behind the icons. A normal application window on top of the desktop invalidates the block.
    private static bool IsDesktopWindow(int x, int y, Dictionary<IntPtr, bool> cache)
    {
        IntPtr hit = WindowFromPoint(new POINT { x = x, y = y });
        if (hit == IntPtr.Zero) return false;
        IntPtr root = GetAncestor(hit, GA_ROOT);
        if (root == IntPtr.Zero) root = hit;

        if (cache.TryGetValue(root, out bool known)) return known;
        bool ok = IsDesktopRoot(root);
        cache[root] = ok;
        return ok;
    }

    private static bool IsDesktopRoot(IntPtr root)
    {
        var name = new StringBuilder(256);
        GetClassName(root, name, name.Capacity);
        string cls = name.ToString();
        if (cls.Equals("Progman", StringComparison.OrdinalIgnoreCase) ||
            cls.Equals("WorkerW", StringComparison.OrdinalIgnoreCase))
            return true;
        if (cls.Contains("Wallpaper", StringComparison.OrdinalIgnoreCase))
            return true;

        GetWindowThreadProcessId(root, out uint pid);
        if (pid == 0 || pid == (uint)Environment.ProcessId) return false;
        try
        {
            using var process = Process.GetProcessById((int)pid);
            return process.ProcessName.ToLowerInvariant() is "explorer" or "wallpaper32" or "wallpaper64" or "ui32" or "ui64" or "wallpaper_engine";
        }
        catch (Exception)
        {
            return false;
        }
    }

    // Fallback: decode the picture Windows records for the wallpaper. Used only when the screen is covered, and
    // it may be stale for a dynamic wallpaper, which is why the screen capture is tried first.
    private static ToneSample? SampleWallpaperFile()
    {
        try
        {
            string? path = Wallpaper.Current();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;

            lock (Assets.GdiLock)
            {
                using var original = new Bitmap(path);
                int w = original.Width, h = original.Height;
                if (w < 8 || h < 8) return null;
                double scale = Math.Min(1.0, 256.0 / Math.Max(w, h));
                int nw = Math.Max(8, (int)Math.Round(w * scale));
                int nh = Math.Max(8, (int)Math.Round(h * scale));
                using var small = new Bitmap(nw, nh, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(small))
                    g.DrawImage(original, 0, 0, nw, nh);

                var rect = new Rectangle(0, 0, nw, nh);
                var data = small.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    var bytes = new byte[nw * nh * 4];
                    Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                    var acc = new Acc();
                    int step = Math.Max(1, Math.Max(nw, nh) / 128);
                    for (int y = 0; y < nh; y += step)
                        for (int x = 0; x < nw; x += step)
                        {
                            int i = (y * nw + x) * 4;
                            if (bytes[i + 3] == 0) continue;
                            ColorLab.SrgbToLab(bytes[i + 2], bytes[i + 1], bytes[i], out float l, out float a, out float b);
                            acc.Add(l, a, b);
                        }
                    return acc.N >= 16 ? acc.Build() : null;
                }
                finally
                {
                    small.UnlockBits(data);
                }
            }
        }
        catch (Exception)
        {
            return null;
        }
    }
}
