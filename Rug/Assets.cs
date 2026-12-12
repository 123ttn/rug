using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace Rug;

internal static class Assets
{
    private static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png", ".bmp" };

    // System.Drawing (GDI+) is not safe to call from several threads at once. Thumbnails and the tone renderer
    // both run through this lock, so a tint pass and a settings refresh never overlap.
    public static readonly object GdiLock = new();

    // Extraction runs from the overlay thread and the settings loader; serialize so they never write the same
    // picture at the same time.
    private static readonly object AssetLock = new();

    public static string UserRugDir => Path.Combine(AppSettings.DataDir, "rugs");
    public static string UserFloorDir => Path.Combine(AppSettings.DataDir, "floors");

    private static string CacheDir => Path.Combine(AppSettings.DataDir, "assets");
    private static string ThumbnailDir => Path.Combine(AppSettings.DataDir, "thumbnails");
    private static string FallbackRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rug", "assets");
    private static string SessionRoot => Path.Combine(Path.GetTempPath(), "Rug", "assets-" + Environment.ProcessId);

    public static List<string> BuiltinRugs() => Bundled("rugs");

    public static List<string> UserRugs() => ListImages(UserRugDir);

    public static List<string> AllRugs() => BuiltinRugs().Concat(UserRugs()).ToList();

    public static List<string> Floors() => Bundled("floors").Concat(ListImages(UserFloorDir)).ToList();

    /// <summary>The first built-in rug, extracting only that one picture. The overlay needs no other asset to start.</summary>
    public static string? FirstBuiltinRug()
    {
        lock (AssetLock)
        {
            var assembly = Assembly.GetExecutingAssembly();
            const string prefix = "rugs/";
            string? resource = assembly.GetManifestResourceNames()
                .Where(n => n.StartsWith(prefix, StringComparison.Ordinal))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
            return resource == null ? null : EnsureBuiltinResource(assembly, resource);
        }
    }

    /// <summary>
    /// Turns a saved rug path into a readable one. A built-in picture whose shared cache is locked is re-extracted
    /// to the local fallback; a missing selection falls back to the first built-in.
    /// </summary>
    public static string? ResolveRugPath(string? path)
    {
        if (!string.IsNullOrEmpty(path))
        {
            if (File.Exists(path) && CanRead(path)) return path;
            if (IsManagedAsset(path))
            {
                string? resolved = EnsureBuiltinByName(Path.GetFileName(path));
                if (resolved != null) return resolved;
            }
        }
        return FirstBuiltinRug();
    }

    // The pictures are embedded in Rug.exe. The renderer and the wallpaper need real files,
    // so they are copied to a cache folder first and the paths of those copies are returned.
    private static List<string> Bundled(string folder)
    {
        lock (AssetLock)
        {
            var assembly = Assembly.GetExecutingAssembly();
            string prefix = folder + "/";

            string shared = Path.Combine(CacheDir, folder);
            try
            {
                Extract(assembly, prefix, shared);
                return ListImages(shared);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Diagnostics.Write($"assets '{folder}' shared cache unavailable: {e.Message}");
            }

            // A stable per-user copy: reused across launches even when the roaming cache is locked.
            string fallback = Path.Combine(FallbackRoot, folder);
            try
            {
                Extract(assembly, prefix, fallback);
                return ListImages(fallback);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Diagnostics.Write($"assets '{folder}' local fallback unavailable: {e.Message}");
            }

            // Last resort: a fresh folder for this process only.
            string session = Path.Combine(SessionRoot, folder);
            Extract(assembly, prefix, session);
            return ListImages(session);
        }
    }

    private static void Extract(Assembly assembly, string prefix, string dir)
    {
        foreach (string name in assembly.GetManifestResourceNames())
        {
            if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
            ExtractOne(assembly, name, dir, name.Substring(prefix.Length));
        }
    }

    private static void ExtractOne(Assembly assembly, string resource, string dir, string fileName)
    {
        string target = Path.Combine(dir, fileName);
        using Stream? src = assembly.GetManifestResourceStream(resource);
        if (src == null) throw new IOException("Embedded resource missing: " + resource);
        // A matching length is not enough: the file may be locked exclusively by another process. Reading it
        // here catches that case, and the caller falls back to another copy.
        if (File.Exists(target) && new FileInfo(target).Length == src.Length && CanRead(target)) return;

        Directory.CreateDirectory(dir);
        // Write beside the target and move it into place, so a half-written picture is never handed to the renderer.
        string temp = target + "." + Environment.ProcessId + ".tmp";
        using (var dst = File.Create(temp)) src.CopyTo(dst);
        try
        {
            File.Move(temp, target, overwrite: true);
        }
        catch (Exception)
        {
            try { File.Delete(temp); } catch (Exception) { }
            throw;
        }
    }

    private static string? EnsureBuiltinByName(string fileName)
    {
        lock (AssetLock)
        {
            var assembly = Assembly.GetExecutingAssembly();
            string resource = "rugs/" + fileName;
            string? actual = assembly.GetManifestResourceNames()
                .FirstOrDefault(n => string.Equals(n, resource, StringComparison.OrdinalIgnoreCase));
            return actual == null ? null : EnsureBuiltinResource(assembly, actual);
        }
    }

    private static string? EnsureBuiltinResource(Assembly assembly, string resource)
    {
        const string prefix = "rugs/";
        if (!resource.StartsWith(prefix, StringComparison.Ordinal)) return null;
        string fileName = resource.Substring(prefix.Length);
        foreach (string dir in new[]
                 {
                     Path.Combine(CacheDir, "rugs"),
                     Path.Combine(FallbackRoot, "rugs"),
                     Path.Combine(SessionRoot, "rugs"),
                 })
        {
            try
            {
                ExtractOne(assembly, resource, dir, fileName);
                return Path.Combine(dir, fileName);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Diagnostics.Write($"rug asset '{dir}' unavailable: {e.Message}");
            }
        }
        return null;
    }

    private static bool CanRead(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return stream.Length > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void CleanupOldSessionAssets()
    {
        try
        {
            string root = Path.Combine(Path.GetTempPath(), "Rug");
            if (!Directory.Exists(root)) return;
            foreach (string dir in Directory.GetDirectories(root, "assets-*"))
            {
                try
                {
                    if (Path.GetFileName(dir) == "assets-" + Environment.ProcessId) continue;
                    if (Directory.GetLastWriteTimeUtc(dir) < DateTime.UtcNow.AddDays(-1))
                        Directory.Delete(dir, true);
                }
                catch (Exception)
                {
                    // A copy still in use by another run is left alone.
                }
            }
        }
        catch (Exception)
        {
        }
    }

    static Assets()
    {
        CleanupOldSessionAssets();
    }

    // The app icon is embedded in Rug.exe too. size 0 keeps every size the icon file has.
    public static Icon AppIcon(int size)
    {
        using Stream? src = Assembly.GetExecutingAssembly().GetManifestResourceStream("codeblanks.ico");
        if (src == null) return SystemIcons.Application;
        return size > 0 ? new Icon(src, new Size(size, size)) : new Icon(src);
    }

    private static List<string> ListImages(string dir)
    {
        if (!Directory.Exists(dir)) return new List<string>();
        return Directory.GetFiles(dir)
            .Where(f => ImageExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string DisplayName(string path)
    {
        string n = Path.GetFileNameWithoutExtension(path);
        int space = n.IndexOf(' ');
        if (space > 0 && n.Substring(0, space).All(char.IsDigit)) n = n.Substring(space + 1);
        return n.ToLowerInvariant() switch
        {
            "persian" => Loc.NamePersian,
            "neuro" => Loc.NameNeural,
            "soviet" => Loc.NameSoviet,
            "pixel" => Loc.NamePixel,
            "turkish" => Loc.NameTurkish,
            "soviet-herringbone" => Loc.NameHerringbone,
            "soviet-mosaic" => Loc.NameMosaic,
            "oak-planks" => Loc.NameOak,
            _ => n,
        };
    }

    public static bool IsUserRug(string path) => IsUnder(path, UserRugDir);

    public static bool IsUserFloor(string path) => IsUnder(path, UserFloorDir);

    private static bool IsUnder(string path, string dir)
    {
        try
        {
            string full = Path.GetFullPath(path);
            string root = Path.GetFullPath(dir);
            return full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>True for a built-in picture extracted by Rug (shared cache, local fallback or session copy).</summary>
    public static bool IsManagedAsset(string path)
    {
        try
        {
            string full = Path.GetFullPath(path);
            foreach (string root in new[] { CacheDir, FallbackRoot, SessionRoot })
            {
                string dir = Path.GetFullPath(root);
                if (full.StartsWith(dir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return true;
            }
        }
        catch (Exception)
        {
        }
        return false;
    }

    /// <summary>Compares picture paths, treating the same built-in file name in different cache folders as equal.</summary>
    public static bool SameImage(string? a, string? b)
    {
        if (a == null || b == null) return false;
        if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
        if (IsManagedAsset(a) && IsManagedAsset(b))
            return string.Equals(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase);
        return false;
    }

    /// <summary>A cache key that survives the same built-in file living in a different fallback folder.</summary>
    public static string StableKey(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return IsManagedAsset(path)
                ? $"{info.Name}|{info.Length}"
                : $"{info.FullName}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
        }
        catch (Exception)
        {
            return path;
        }
    }

    // Decoding a 5000 px picture takes about 120 ms (measured 2026-10-14), so each thumbnail is kept as a
    // lossless PNG; a cached one has the same pixels as a fresh one. The name changes when the picture changes.
    // fresh is true when the picture was decoded now and the result belongs in the cache.
    public static Bitmap Thumbnail(string path, out bool fresh, int width = 100, int height = 68)
    {
        lock (GdiLock)
        {
            fresh = false;
            string? cached = ThumbnailCachePath(path, width, height);
            if (cached != null && File.Exists(cached))
            {
                try
                {
                    using var stored = new Bitmap(cached);
                    return new Bitmap(stored);
                }
                catch (Exception)
                {
                    // A damaged cache file is decoded again and overwritten.
                }
            }

            var bmp = new Bitmap(width, height);
            try
            {
                using var src = new Bitmap(path);
                using var g = Graphics.FromImage(bmp);
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.Clear(Color.FromArgb(40, 40, 40));
                float s = Math.Max(width / (float)src.Width, height / (float)src.Height);
                float w = src.Width * s, h = src.Height * s;
                g.DrawImage(src, (width - w) / 2, (height - h) / 2, w, h);
            }
            catch (Exception)
            {
                return bmp;
            }
            fresh = cached != null;
            return bmp;
        }
    }

    // Written straight under its final name. On 2026-10-14 Trend Micro's ransomware protection stopped Rug
    // when it wrote a randomly named .tmp file and renamed it over the .png, the way ransomware replaces a file.
    public static void StoreThumbnail(string path, Bitmap bmp, int width = 100, int height = 68)
    {
        string? target = ThumbnailCachePath(path, width, height);
        if (target == null) return;
        lock (GdiLock)
        {
            try
            {
                Directory.CreateDirectory(ThumbnailDir);
                bmp.Save(target, ImageFormat.Png);
            }
            catch (Exception)
            {
                // Without the cache the next start decodes the picture again.
            }
        }
    }

    private static string? ThumbnailCachePath(string path, int width, int height)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return null;
            string key = $"{StableKey(path)}|{width}x{height}";
            string name = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)), 0, 16) + ".png";
            return Path.Combine(ThumbnailDir, name);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
