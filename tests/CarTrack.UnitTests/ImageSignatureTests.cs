using System.Buffers.Binary;
using CarTrack.Application.Images;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class ImageSignatureTests
{
    [Fact]
    public void IdentifiesSupportedBinaryFormatsAndRejectsUnsupportedContent()
    {
        Assert.Equal(SourceImageFormat.Jpeg, ImageSignature.Detect([0xff, 0xd8, 0xff, 0xda]));
        Assert.Equal(SourceImageFormat.Png, ImageSignature.Detect(Png("IEND")));
        Assert.Equal(SourceImageFormat.Webp, ImageSignature.Detect(Webp("VP8 ", [1, 2])));
        Assert.Equal(SourceImageFormat.Heic, ImageSignature.Detect([0,0,0,20, .. "ftypmif1"u8.ToArray(), 0,0,0,0, .. "heic"u8.ToArray()]));
        Assert.Equal("image_unsupported_format", Assert.Throws<VehicleImageException>(() => ImageSignature.Detect("<svg>"u8.ToArray())).Code);
        Assert.Equal("image_unsupported_format", Assert.Throws<VehicleImageException>(() => ImageSignature.Detect([0,0,0,16, .. "ftypavif"u8.ToArray(),0,0,0,0])).Code);
    }

    [Fact]
    public void RejectsAnimationAndMultipictureMarkersEvenWhenTheFileSignatureIsSupported()
    {
        Assert.Equal("image_multiple_frames", Assert.Throws<VehicleImageException>(() => ImageSignature.Detect(Png("acTL", "IEND"))).Code);
        Assert.Equal("image_multiple_frames", Assert.Throws<VehicleImageException>(() => ImageSignature.Detect(Webp("ANIM", [1, 2]))).Code);
        Assert.Equal("image_multiple_frames", Assert.Throws<VehicleImageException>(() => ImageSignature.Detect(Webp("VP8X", [2,0]))).Code);
        Assert.Equal("image_multiple_frames", Assert.Throws<VehicleImageException>(() => ImageSignature.Detect([0xff,0xd8,0xff,0xe2,0,6, .. "MPF\0"u8.ToArray(),0xff,0xda])).Code);
    }

    private static byte[] Png(params string[] chunks)
    {
        var data = new List<byte> { 137,80,78,71,13,10,26,10 };
        foreach (var chunk in chunks) data.AddRange([0,0,0,0, .. System.Text.Encoding.ASCII.GetBytes(chunk),0,0,0,0]);
        return data.ToArray();
    }
    private static byte[] Webp(string type, byte[] payload)
    {
        var result = new byte[20 + payload.Length];
        "RIFF"u8.CopyTo(result); BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), (uint)result.Length - 8);
        "WEBP"u8.CopyTo(result.AsSpan(8)); System.Text.Encoding.ASCII.GetBytes(type).CopyTo(result,12);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(16), (uint)payload.Length); payload.CopyTo(result,20);
        return result;
    }
}
