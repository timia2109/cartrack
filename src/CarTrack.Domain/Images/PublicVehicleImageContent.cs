using System.Security.Cryptography;

namespace CarTrack.Domain.Images;

public sealed class PublicVehicleImageContent
{
    private PublicVehicleImageContent() { }
    public Guid Id { get; private set; }
    public string ContentHash { get; private set; } = null!;
    public byte[] Webp { get; private set; } = null!;
    public byte[] ThumbnailWebp { get; private set; } = null!;
    public int Width { get; private set; }
    public int Height { get; private set; }

    public static PublicVehicleImageContent Create(byte[] webp, byte[] thumbnailWebp, int width, int height)
    {
        ValidateImage(webp, thumbnailWebp, width, height);
        var hash = SHA256.HashData([.. SHA256.HashData(webp), .. SHA256.HashData(thumbnailWebp)]);
        return new PublicVehicleImageContent
        {
            Id = Guid.CreateVersion7(), ContentHash = Convert.ToHexStringLower(hash), Webp = webp, ThumbnailWebp = thumbnailWebp,
            Width = width, Height = height,
        };
    }

    internal static void ValidateImage(byte[] webp, byte[] thumbnail, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(webp);
        ArgumentNullException.ThrowIfNull(thumbnail);
        if (webp.Length == 0 || thumbnail.Length == 0 || width <= 0 || height <= 0)
            throw new ArgumentException("A vehicle image requires both optimized renditions and positive dimensions.");
    }
}
