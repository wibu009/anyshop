using System.Buffers.Binary;

namespace AnyShop.Modules.Storefront.Domain.Media;

/// <summary>
/// What a file really is. It is read from the content, because a name or a header can claim anything. SVG is not
/// accepted: it can contain scripts.
/// </summary>
public sealed record ImageInfo(string ContentType, int Width, int Height)
{
    private const int MaxSide = 10_000;

    /// <returns>Null if the file is not a picture that every browser shows safely.</returns>
    public static ImageInfo? Read(ReadOnlySpan<byte> file)
    {
        var image = ReadPng(file) ?? ReadGif(file) ?? ReadWebP(file) ?? ReadJpeg(file);
        return image is { Width: > 0 and <= MaxSide, Height: > 0 and <= MaxSide } ? image : null;
    }

    private static ImageInfo? ReadPng(ReadOnlySpan<byte> file) =>
        file.Length > 24 && file.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])
            ? new ImageInfo("image/png", BinaryPrimitives.ReadInt32BigEndian(file[16..]), BinaryPrimitives.ReadInt32BigEndian(file[20..]))
            : null;

    private static ImageInfo? ReadGif(ReadOnlySpan<byte> file) =>
        file.Length > 10 && (file.StartsWith("GIF87a"u8) || file.StartsWith("GIF89a"u8))
            ? new ImageInfo("image/gif", BinaryPrimitives.ReadUInt16LittleEndian(file[6..]), BinaryPrimitives.ReadUInt16LittleEndian(file[8..]))
            : null;

    private static ImageInfo? ReadWebP(ReadOnlySpan<byte> file)
    {
        if (file.Length < 30 || !file.StartsWith("RIFF"u8) || !file[8..].StartsWith("WEBP"u8))
        {
            return null;
        }

        var (width, height) = (0, 0);
        if (file[12..].StartsWith("VP8X"u8))
        {
            (width, height) = (1 + (file[24] | (file[25] << 8) | (file[26] << 16)), 1 + (file[27] | (file[28] << 8) | (file[29] << 16)));
        }
        else if (file[12..].StartsWith("VP8L"u8))
        {
            var bits = BinaryPrimitives.ReadUInt32LittleEndian(file[21..]);
            (width, height) = ((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }
        else if (file[12..].StartsWith("VP8 "u8))
        {
            (width, height) = (BinaryPrimitives.ReadUInt16LittleEndian(file[26..]) & 0x3FFF, BinaryPrimitives.ReadUInt16LittleEndian(file[28..]) & 0x3FFF);
        }

        return new ImageInfo("image/webp", width, height);
    }

    private static ImageInfo? ReadJpeg(ReadOnlySpan<byte> file)
    {
        if (file.Length < 4 || file[0] != 0xFF || file[1] != 0xD8)
        {
            return null;
        }

        // A list of segments. The size is in the one that starts the frame.
        for (var at = 2; at + 9 < file.Length && file[at] == 0xFF;)
        {
            var marker = file[at + 1];
            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                return new ImageInfo("image/jpeg", BinaryPrimitives.ReadUInt16BigEndian(file[(at + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(file[(at + 5)..]));
            }

            // Fill bytes and markers without content.
            at += marker is 0xFF ? 1 : marker is 0x01 or (>= 0xD0 and <= 0xD8) ? 2 : 2 + BinaryPrimitives.ReadUInt16BigEndian(file[(at + 2)..]);
        }

        return null;
    }
}
