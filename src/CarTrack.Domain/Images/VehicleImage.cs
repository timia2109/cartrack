using CarTrack.Domain.History;

namespace CarTrack.Domain.Images;

public enum VehicleImageSource { Upload, Wikimedia }
public sealed record WikimediaAttribution(string Title, string SourceUrl, string Author, string LicenseName, string LicenseUrl, string? Credit, string Changes);

public sealed class VehicleImage : IRecyclableHistoryEntry
{
    private VehicleImage() { }
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid VehicleId { get; private set; }
    public Guid SharedImageId { get; private set; }
    public Guid Version { get; private set; }
    public VehicleImageSource Source { get; private set; }
    public bool IsPrimary { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public Guid? DeletionOperationId { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public byte[]? PrivateWebp { get; private set; }
    public byte[]? PrivateThumbnailWebp { get; private set; }
    public Guid? PublicContentId { get; private set; }
    public string? SourceTitle { get; private set; }
    public string? SourceUrl { get; private set; }
    public string? Author { get; private set; }
    public string? LicenseName { get; private set; }
    public string? LicenseUrl { get; private set; }
    public string? Credit { get; private set; }
    public string? Changes { get; private set; }

    public static VehicleImage CreateUpload(Guid userId, Guid vehicleId, byte[] webp, byte[] thumbnail, int width, int height, DateTimeOffset now)
    {
        PublicVehicleImageContent.ValidateImage(webp, thumbnail, width, height);
        var image = Create(userId, vehicleId, width, height, now);
        image.Source = VehicleImageSource.Upload;
        image.PrivateWebp = webp;
        image.PrivateThumbnailWebp = thumbnail;
        return image;
    }

    public static VehicleImage CreateWikimedia(Guid userId, Guid vehicleId, PublicVehicleImageContent content, WikimediaAttribution attribution, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(attribution);
        ArgumentException.ThrowIfNullOrWhiteSpace(attribution.Title);
        ArgumentException.ThrowIfNullOrWhiteSpace(attribution.SourceUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(attribution.Author);
        ArgumentException.ThrowIfNullOrWhiteSpace(attribution.LicenseName);
        ArgumentException.ThrowIfNullOrWhiteSpace(attribution.LicenseUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(attribution.Changes);
        var image = Create(userId, vehicleId, content.Width, content.Height, now);
        image.Source = VehicleImageSource.Wikimedia;
        image.PublicContentId = content.Id;
        image.SourceTitle = attribution.Title;
        image.SourceUrl = attribution.SourceUrl;
        image.Author = attribution.Author;
        image.LicenseName = attribution.LicenseName;
        image.LicenseUrl = attribution.LicenseUrl;
        image.Credit = attribution.Credit;
        image.Changes = attribution.Changes;
        return image;
    }

    public void SetPrimary(bool value)
    {
        if (IsPrimary == value) return;
        IsPrimary = value;
        Version = Guid.CreateVersion7();
    }

    public void Delete(Guid operationId, DateTimeOffset now)
    {
        if (DeletedAt.HasValue || operationId == Guid.Empty) throw new InvalidOperationException("Image deletion requires an active record.");
        DeletedAt = now.ToUniversalTime();
        DeletionOperationId = operationId;
        IsPrimary = false;
        Version = Guid.CreateVersion7();
    }

    public void Restore()
    {
        if (DeletedAt is null) throw new InvalidOperationException("Image is not in the recycle bin.");
        DeletedAt = null;
        DeletionOperationId = null;
        Version = Guid.CreateVersion7();
    }

    public void SynchronizeFrom(VehicleImage original)
    {
        if (DeletedAt != original.DeletedAt || DeletionOperationId != original.DeletionOperationId)
        {
            DeletedAt = original.DeletedAt;
            DeletionOperationId = original.DeletionOperationId;
            Version = Guid.CreateVersion7();
        }
        SetPrimary(original.IsPrimary);
    }

    public VehicleImage CopyTo(Guid userId, Guid vehicleId)
    {
        var copy = new VehicleImage
        {
            Id = Guid.CreateVersion7(), UserId = userId, VehicleId = vehicleId, SharedImageId = SharedImageId,
            Version = Guid.CreateVersion7(), Source = Source, IsPrimary = IsPrimary, CreatedAt = CreatedAt,
            DeletedAt = DeletedAt, DeletionOperationId = DeletionOperationId,
            Width = Width, Height = Height, PrivateWebp = PrivateWebp, PrivateThumbnailWebp = PrivateThumbnailWebp,
            PublicContentId = PublicContentId, SourceTitle = SourceTitle, SourceUrl = SourceUrl, Author = Author,
            LicenseName = LicenseName, LicenseUrl = LicenseUrl, Credit = Credit, Changes = Changes,
        };
        return copy;
    }

    private static VehicleImage Create(Guid userId, Guid vehicleId, int width, int height, DateTimeOffset now)
    {
        if (userId == Guid.Empty || vehicleId == Guid.Empty)
            throw new ArgumentException("A vehicle image requires the owner and vehicle.");
        var id = Guid.CreateVersion7();
        return new VehicleImage { Id = id, SharedImageId = id, Version = Guid.CreateVersion7(), UserId = userId, VehicleId = vehicleId, Width = width, Height = height, CreatedAt = now.ToUniversalTime() };
    }
}
