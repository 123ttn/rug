using System;
using System.IO;

namespace Rug;

/// <summary>Reads JPEG/PNG/BMP dimensions from the header without decoding the picture or taking the GDI+ lock.</summary>
internal static class ImageSize
{
    public static float? Aspect(string path)
    {
        return TryRead(path, out int width, out int height) && height > 0 ? width / (float)height : null;
    }

    public static bool TryRead(string path, out int width, out int height)
    {
        width = 0;
        height = 0;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var head = new byte[26];
            int n = stream.Read(head, 0, head.Length);
            if (n >= 24 && head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47)
            {
                width = BigEndian(head, 16);
                height = BigEndian(head, 20);
                return width > 0 && height > 0;
            }

            if (n >= 2 && head[0] == 0x42 && head[1] == 0x4D)
            {
                stream.Position = 18;
                var b = new byte[8];
                if (stream.Read(b, 0, 8) == 8)
                {
                    width = BitConverter.ToInt32(b, 0);
                    height = Math.Abs(BitConverter.ToInt32(b, 4));
                    return width > 0 && height > 0;
                }
                return false;
            }

            if (n >= 2 && head[0] == 0xFF && head[1] == 0xD8)
            {
                stream.Position = 2;
                while (true)
                {
                    int b = stream.ReadByte();
                    if (b < 0) break;
                    if (b != 0xFF) continue;
                    int marker = stream.ReadByte();
                    if (marker < 0) break;
                    while (marker == 0xFF) marker = stream.ReadByte();
                    if (marker == 0xD8 || marker == 0xD9) continue;
                    int length = (stream.ReadByte() << 8) | stream.ReadByte();
                    if (length < 2) break;
                    if ((marker >= 0xC0 && marker <= 0xC3) ||
                        (marker >= 0xC5 && marker <= 0xC7) ||
                        (marker >= 0xC9 && marker <= 0xCB) ||
                        (marker >= 0xCD && marker <= 0xCF))
                    {
                        var sof = new byte[5];
                        if (stream.Read(sof, 0, 5) != 5) break;
                        height = (sof[1] << 8) | sof[2];
                        width = (sof[3] << 8) | sof[4];
                        return width > 0 && height > 0;
                    }
                    stream.Seek(length - 2, SeekOrigin.Current);
                }
            }
        }
        catch (Exception)
        {
        }
        return false;
    }

    private static int BigEndian(byte[] data, int offset) =>
        (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];
}
