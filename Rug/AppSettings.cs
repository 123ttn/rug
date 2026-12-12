using System;
using System.IO;
using System.Text.Json;

namespace Rug;

internal sealed class AppSettings
{
    private static readonly object SaveLock = new();

    public string? RugPath { get; set; }
    public float Scale { get; set; } = 0.46f;

    public string? PrevWallpaper { get; set; }
    public string? PrevWallpaperStyle { get; set; }
    public string? PrevTileWallpaper { get; set; }

    // Interface language: "zh" (default) or "en".
    public string Language { get; set; } = "zh";

    // Tone matching: keep the rug's colour cast close to whatever the desktop shows, from any wallpaper app.
    public bool TintEnabled { get; set; } = true;
    public int TintStrength { get; set; } = 60;
    public bool TintAuto { get; set; } = true;

    // Cloth flexibility, 0 (firm) to 100 (soft). Applied to the native compliance constants.
    public int Flexibility { get; set; } = 50;

    // Last sampled desktop tone (L, A, B, StdL, StdA, StdB), so a hidden desktop can reuse it.
    public float[]? LastTone { get; set; }

    public bool English => string.Equals(Language, "en", StringComparison.OrdinalIgnoreCase);

    public static string DataDir { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Rug");

    private static string FilePath => Path.Combine(DataDir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
                if (s != null)
                {
                    s.Scale = Math.Clamp(s.Scale, 0.25f, 0.75f);
                    s.TintStrength = Math.Clamp(s.TintStrength, 0, 100);
                    s.Flexibility = Math.Clamp(s.Flexibility, 0, 100);
                    if (!s.Language.Equals("en", StringComparison.OrdinalIgnoreCase)) s.Language = "zh";
                    if (!IsUsableTone(s.LastTone)) s.LastTone = null;
                    return s;
                }
            }
        }
        catch (Exception)
        {

        }
        return new AppSettings();
    }

    private static bool IsUsableTone(float[]? tone)
    {
        if (tone == null || tone.Length < 6) return false;
        foreach (float v in tone)
            if (!float.IsFinite(v)) return false;
        return true;
    }

    public void Save()
    {
        try
        {
            lock (SaveLock)
            {
                Directory.CreateDirectory(DataDir);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            }
        }
        catch (Exception)
        {

        }
    }
}
