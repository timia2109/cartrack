namespace CarTrack.Application.Images;

public sealed class VehicleImageOptions
{
    public bool Enabled { get; set; } = true;
    public int MaxUploadBytes { get; set; } = 20_000_000;
    public int MaxImagesPerVehicle { get; set; } = 20;
    public int MaxEdgePixels { get; set; } = 2560;
    public int ThumbnailMaxEdgePixels { get; set; } = 400;
    public long MaxInputPixels { get; set; } = 64_000_000;
    public int MaxConcurrentProcessing { get; set; } = 2;
    public TimeSpan ProcessingTimeout { get; set; } = TimeSpan.FromSeconds(15);
    public TimeSpan UploadTimeout { get; set; } = TimeSpan.FromMinutes(2);
    public string? WikimediaContact { get; set; }
}

public sealed record ProcessedVehicleImage(byte[] Webp, byte[] ThumbnailWebp, int Width, int Height);
public sealed class VehicleImageException(string code) : InvalidOperationException("The image could not be processed.")
{
    public string Code { get; } = code;
}

public interface IVehicleImageProcessor
{
    Task<ProcessedVehicleImage> ProcessAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken);
}
