using System.Buffers.Binary;

namespace CarTrack.Application.Images;

public enum SourceImageFormat { Jpeg, Png, Webp, Heic }

public static class ImageSignature
{
    public static SourceImageFormat Detect(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith(new byte[] { 0xff, 0xd8, 0xff }))
        {
            CheckJpeg(data);
            return SourceImageFormat.Jpeg;
        }
        if (data.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            CheckPng(data);
            return SourceImageFormat.Png;
        }
        if (data.Length >= 12 && data.StartsWith("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            CheckWebp(data);
            return SourceImageFormat.Webp;
        }
        if (data.Length >= 16 && data.Slice(4, 4).SequenceEqual("ftyp"u8))
        {
            var size = BinaryPrimitives.ReadUInt32BigEndian(data);
            if (size >= 16 && size <= data.Length)
            {
                var heic = IsHeicBrand(data.Slice(8, 4));
                for (var offset = 16; offset + 4 <= size; offset += 4)
                    heic |= IsHeicBrand(data.Slice(offset, 4));
                if (heic)
                    return SourceImageFormat.Heic;
            }
        }
        throw new VehicleImageException("image_unsupported_format");
    }

    private static bool IsHeicBrand(ReadOnlySpan<byte> brand) => brand.SequenceEqual("heic"u8) || brand.SequenceEqual("heix"u8) ||
        brand.SequenceEqual("hevc"u8) || brand.SequenceEqual("hevx"u8) || brand.SequenceEqual("heim"u8) || brand.SequenceEqual("heis"u8);

    private static void CheckPng(ReadOnlySpan<byte> data)
    {
        for (var offset = 8; offset + 12 <= data.Length;)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(offset, 4));
            if (length > data.Length - offset - 12)
                throw new VehicleImageException("image_invalid_format");
            var kind = data.Slice(offset + 4, 4);
            if (kind.SequenceEqual("acTL"u8) || kind.SequenceEqual("fcTL"u8) || kind.SequenceEqual("fdAT"u8))
                throw new VehicleImageException("image_multiple_frames");
            if (kind.SequenceEqual("IEND"u8))
                return;
            offset += 12 + (int)length;
        }
        throw new VehicleImageException("image_invalid_format");
    }

    private static void CheckWebp(ReadOnlySpan<byte> data)
    {
        var riffSize = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(4, 4));
        if (riffSize != data.Length - 8)
            throw new VehicleImageException("image_invalid_format");
        for (var offset = 12; offset + 8 <= data.Length;)
        {
            var length = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 4, 4));
            if (length > data.Length - offset - 8)
                throw new VehicleImageException("image_invalid_format");
            var kind = data.Slice(offset, 4);
            if (kind.SequenceEqual("ANIM"u8) || kind.SequenceEqual("ANMF"u8) ||
                kind.SequenceEqual("VP8X"u8) && length > 0 && (data[offset + 8] & 0x02) != 0)
                throw new VehicleImageException("image_multiple_frames");
            offset += 8 + (int)length + ((int)length & 1);
        }
    }

    private static void CheckJpeg(ReadOnlySpan<byte> data)
    {
        var offset = 2;
        while (offset + 2 <= data.Length && data[offset] == 0xff)
        {
            while (offset < data.Length && data[offset] == 0xff) offset++;
            if (offset >= data.Length) break;
            var marker = data[offset++];
            if (marker is 0xda or 0xd9) return;
            if (marker is 0x01 or >= 0xd0 and <= 0xd7) continue;
            if (offset + 2 > data.Length) break;
            var length = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(offset, 2));
            if (length < 2 || length > data.Length - offset) break;
            if (marker == 0xe2 && data.Slice(offset + 2, length - 2).StartsWith("MPF\0"u8))
                throw new VehicleImageException("image_multiple_frames");
            offset += length;
        }
    }
}
