using System.Buffers.Binary;

namespace EInvoice.Core;

/// <summary>Format and size of a PNG or JPEG image, read without an imaging library.</summary>
public record ImageInfo(bool IsPng, int Width, int Height)
{
    public static ImageInfo? Read(ReadOnlySpan<byte> data)
    {
        if (data.Length > 24 && data[0] == 0x89 && data[1] == 'P')
            return new(true, BinaryPrimitives.ReadInt32BigEndian(data[16..]), BinaryPrimitives.ReadInt32BigEndian(data[20..]));
        if (data.Length > 4 && data[0] == 0xFF && data[1] == 0xD8)
            return ReadJpeg(data);
        return null;
    }

    /// <summary>Walks through the JPEG segments up to the frame header (SOFn), which contains the size.</summary>
    private static ImageInfo? ReadJpeg(ReadOnlySpan<byte> data)
    {
        int offset = 2;
        while (offset + 9 < data.Length)
        {
            byte marker = data[offset + 1];
            if (data[offset] != 0xFF || marker == 0xFF)
            {
                offset++;
                continue;
            }
            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                int height = BinaryPrimitives.ReadUInt16BigEndian(data[(offset + 5)..]);
                int width = BinaryPrimitives.ReadUInt16BigEndian(data[(offset + 7)..]);
                return new(false, width, height);
            }
            offset += 2 + BinaryPrimitives.ReadUInt16BigEndian(data[(offset + 2)..]);
        }
        return null;
    }
}
