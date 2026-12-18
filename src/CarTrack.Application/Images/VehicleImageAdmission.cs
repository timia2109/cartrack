namespace CarTrack.Application.Images;

public sealed class VehicleImageAdmission(VehicleImageOptions options) : IDisposable
{
    private readonly SemaphoreSlim slots = new(options.MaxConcurrentProcessing);
    public async Task<IDisposable> AcquireAsync(CancellationToken cancellationToken)
    {
        if (!await slots.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken))
            throw new VehicleImageException("image_processing_busy");
        return new Lease(slots);
    }

    public void Dispose() => slots.Dispose();
    private sealed class Lease(SemaphoreSlim semaphore) : IDisposable
    {
        private bool disposed;
        public void Dispose() { if (disposed) return; disposed = true; semaphore.Release(); }
    }
}

public static class LimitedImageRead
{
    public static async Task<byte[]> ReadAsync(Stream source, int limit, long? contentLength, CancellationToken cancellationToken)
    {
        if (contentLength is <= 0 || contentLength > limit)
            throw new VehicleImageException("image_size_limit");
        using var buffer = new MemoryStream(contentLength is { } known ? (int)known : 0);
        var chunk = new byte[64 * 1024];
        while (true)
        {
            var read = await source.ReadAsync(chunk.AsMemory(), cancellationToken);
            if (read == 0) break;
            if (buffer.Length + read > limit)
                throw new VehicleImageException("image_size_limit");
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
        if (buffer.Length == 0) throw new VehicleImageException("image_size_limit");
        return buffer.ToArray();
    }
}
