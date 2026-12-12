using System;
using System.Drawing;

namespace Rug;

/// <summary>sRGB &lt;-&gt; CIELAB (D65). Only the arithmetic both the sampler and the tint renderer need.</summary>
internal static class ColorLab
{
    private const float Xn = 0.95047f, Yn = 1.00000f, Zn = 1.08883f;

    public static float SrgbToLinear(byte c)
    {
        float v = c / 255f;
        return v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f);
    }

    public static float LinearToSrgb(float v)
    {
        v = Math.Clamp(v, 0f, 1f);
        return v <= 0.0031308f ? v * 12.92f : 1.055f * MathF.Pow(v, 1f / 2.4f) - 0.055f;
    }

    private static float F(float t) => t > 0.008856f ? MathF.Cbrt(t) : 7.787f * t + 16f / 116f;

    private static float FInv(float t)
    {
        float t3 = t * t * t;
        return t3 > 0.008856f ? t3 : (t - 16f / 116f) / 7.787f;
    }

    public static void SrgbToLab(byte r, byte g, byte b, out float L, out float A, out float B)
    {
        float rl = SrgbToLinear(r), gl = SrgbToLinear(g), bl = SrgbToLinear(b);
        float x = (0.4124564f * rl + 0.3575761f * gl + 0.1804375f * bl) / Xn;
        float y = (0.2126729f * rl + 0.7151522f * gl + 0.0721750f * bl) / Yn;
        float z = (0.0193339f * rl + 0.1191920f * gl + 0.9503041f * bl) / Zn;
        float fx = F(x), fy = F(y), fz = F(z);
        L = 116f * fy - 16f;
        A = 500f * (fx - fy);
        B = 200f * (fy - fz);
    }

    public static void LabToSrgb(float L, float A, float B, out byte r, out byte g, out byte b)
    {
        float fy = (Math.Clamp(L, 0f, 100f) + 16f) / 116f;
        float fx = fy + A / 500f;
        float fz = fy - B / 200f;
        float x = FInv(fx) * Xn, y = FInv(fy) * Yn, z = FInv(fz) * Zn;
        float rl = 3.2404542f * x - 1.5371385f * y - 0.4985314f * z;
        float gl = -0.9692660f * x + 1.8760108f * y + 0.0415560f * z;
        float bl = 0.0556434f * x - 0.2040259f * y + 1.0572252f * z;
        r = (byte)Math.Clamp((int)MathF.Round(LinearToSrgb(rl) * 255f), 0, 255);
        g = (byte)Math.Clamp((int)MathF.Round(LinearToSrgb(gl) * 255f), 0, 255);
        b = (byte)Math.Clamp((int)MathF.Round(LinearToSrgb(bl) * 255f), 0, 255);
    }

    public static Color LabToColor(float L, float A, float B)
    {
        LabToSrgb(L, A, B, out byte r, out byte g, out byte b);
        return Color.FromArgb(r, g, b);
    }
}
