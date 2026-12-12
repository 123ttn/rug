using System;

namespace Rug;

/// <summary>Where the tone came from, so the settings window can say what happened.</summary>
internal enum ToneSource
{
    None,
    Screen,
    WallpaperFile,
}

/// <summary>Mean and spread of a desktop in CIELAB. The spread is kept so the transfer can preserve texture.</summary>
internal readonly struct ToneSample
{
    public readonly float L, A, B;
    public readonly float StdL, StdA, StdB;
    public readonly int Blocks;

    public ToneSample(float l, float a, float b, float stdL, float stdA, float stdB, int blocks = 0)
    {
        L = l; A = a; B = b;
        StdL = stdL; StdA = stdA; StdB = stdB;
        Blocks = blocks;
    }

    // CIE76 difference of the means, used to decide whether a re-match is worth doing.
    public float DistanceTo(in ToneSample other)
    {
        float dl = L - other.L, da = A - other.A, db = B - other.B;
        return MathF.Sqrt(dl * dl + da * da + db * db);
    }

    public float[] ToArray() => new[] { L, A, B, StdL, StdA, StdB };

    public static ToneSample? FromArray(float[]? values)
    {
        if (values == null || values.Length < 6) return null;
        foreach (float v in values)
            if (!float.IsFinite(v)) return null;
        return new ToneSample(values[0], values[1], values[2], values[3], values[4], values[5]);
    }
}
