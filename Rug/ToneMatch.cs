using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Rug;

/// <summary>
/// Moves a rug picture's colour cast toward the sampled desktop tone while keeping its wool texture and light.
/// Only the chroma is fully harmonised; lightness follows by half, and the spread is matched only partly, so the
/// result reads as a soft blend instead of a recoloured picture. The output is cached as a PNG and handed to the
/// native renderer; nothing in rug_native.dll changes.
/// </summary>
internal static class ToneMatch
{
    private const int MaxEdge = 1600;
    private const int StatsEdge = 256;
    private const string Version = "tint-v2";

    private static string CacheDir => Path.Combine(AppSettings.DataDir, "tinted");

    /// <summary>Returns the path of the tinted copy, the original path when tinting is off, or null on failure.</summary>
    public static string? Apply(string sourcePath, ToneSample target, int strengthPercent)
    {
        int strength = Math.Clamp(strengthPercent, 0, 100);
        if (strength == 0) return sourcePath;

        try
        {
            if (!File.Exists(sourcePath)) return null;
            string cache = CachePath(sourcePath, target, strength);
            if (File.Exists(cache)) return cache;

            lock (Assets.GdiLock)
            {
                if (File.Exists(cache)) return cache;
                using Bitmap source = LoadScaled(sourcePath);
                ToneSample stats = Stats(source);
                using Bitmap output = Render(source, stats, target, strength / 100f);
                Directory.CreateDirectory(CacheDir);
                output.Save(cache, ImageFormat.Png);
                DeleteOtherCacheFiles(cache);
            }
            return cache;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static Bitmap LoadScaled(string path)
    {
        using var original = new Bitmap(path);
        int w = original.Width, h = original.Height;
        double scale = Math.Min(1.0, MaxEdge / (double)Math.Max(w, h));
        int nw = Math.Max(1, (int)Math.Round(w * scale));
        int nh = Math.Max(1, (int)Math.Round(h * scale));

        var bmp = new Bitmap(nw, nh, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(original, 0, 0, nw, nh);
        }
        return bmp;
    }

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

    private static ToneSample Stats(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height;
        byte[] pixels = ReadPixels(bmp);
        int step = Math.Max(1, Math.Max(w, h) / StatsEdge);
        var acc = new Acc();
        for (int y = 0; y < h; y += step)
            for (int x = 0; x < w; x += step)
            {
                int i = (y * w + x) * 4;
                if (pixels[i + 3] == 0) continue;
                ColorLab.SrgbToLab(pixels[i + 2], pixels[i + 1], pixels[i], out float l, out float a, out float b);
                acc.Add(l, a, b);
            }
        return acc.Build();
    }

    private static Bitmap Render(Bitmap source, ToneSample stats, ToneSample target, float strength)
    {
        int w = source.Width, h = source.Height;
        byte[] pixels = ReadPixels(source);

        float meanL = stats.L + (target.L - stats.L) * strength * 0.5f;
        float meanA = stats.A + (target.A - stats.A) * strength;
        float meanB = stats.B + (target.B - stats.B) * strength;
        float kL = Spread(stats.StdL, target.StdL, strength * 0.20f, 0.4f, 1.8f);
        float kA = Spread(stats.StdA, target.StdA, strength * 0.35f, 0.5f, 2.0f);
        float kB = Spread(stats.StdB, target.StdB, strength * 0.35f, 0.5f, 2.0f);

        var output = new byte[pixels.Length];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            byte b = pixels[i], g = pixels[i + 1], r = pixels[i + 2], alpha = pixels[i + 3];
            ColorLab.SrgbToLab(r, g, b, out float l, out float a, out float labB);
            float outL = meanL + (l - stats.L) * kL;
            float outA = meanA + (a - stats.A) * kA;
            float outB = meanB + (labB - stats.B) * kB;
            ColorLab.LabToSrgb(outL, outA, outB, out byte nr, out byte ng, out byte nb);
            output[i] = nb;
            output[i + 1] = ng;
            output[i + 2] = nr;
            output[i + 3] = alpha;
        }

        var result = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var rect = new Rectangle(0, 0, w, h);
        var data = result.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            Marshal.Copy(output, 0, data.Scan0, output.Length);
        }
        finally
        {
            result.UnlockBits(data);
        }
        return result;
    }

    private static byte[] ReadPixels(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height;
        var rect = new Rectangle(0, 0, w, h);
        var data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var bytes = new byte[w * h * 4];
            Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            return bytes;
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    private static float Spread(float rugStd, float targetStd, float mix, float min, float max)
    {
        float ratio = Math.Clamp(targetStd / Math.Max(rugStd, 0.5f), min, max);
        return 1f + (ratio - 1f) * mix;
    }

    private static string CachePath(string sourcePath, ToneSample tone, int strength)
    {
        string key = string.Join('|',
            Assets.StableKey(sourcePath),
            strength.ToString(CultureInfo.InvariantCulture),
            Version,
            Math.Round(tone.L, 1).ToString("0.0", CultureInfo.InvariantCulture),
            Math.Round(tone.A, 1).ToString("0.0", CultureInfo.InvariantCulture),
            Math.Round(tone.B, 1).ToString("0.0", CultureInfo.InvariantCulture),
            Math.Round(tone.StdL, 1).ToString("0.0", CultureInfo.InvariantCulture),
            Math.Round(tone.StdA, 1).ToString("0.0", CultureInfo.InvariantCulture),
            Math.Round(tone.StdB, 1).ToString("0.0", CultureInfo.InvariantCulture));
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)), 0, 16);
        return Path.Combine(CacheDir, hash + ".png");
    }

    private static void DeleteOtherCacheFiles(string keep)
    {
        try
        {
            foreach (string file in Directory.GetFiles(CacheDir, "*.png"))
                if (!string.Equals(file, keep, StringComparison.OrdinalIgnoreCase))
                    File.Delete(file);
        }
        catch (Exception)
        {
            // A file still held open is left for the next run.
        }
    }
}
