using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using CarTrack.Application.Images;

namespace CarTrack.Infrastructure.Images;

// The native tools run as short-lived child processes of the application, under the same non-root identity.
public sealed class VipsVehicleImageProcessor(VehicleImageOptions options) : IVehicleImageProcessor, IDisposable
{
    private readonly SemaphoreSlim slots = new(options.MaxConcurrentProcessing);

    public async Task<ProcessedVehicleImage> ProcessAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
    {
        if (!options.Enabled)
            throw new VehicleImageException("images_disabled");
        if (data.Length == 0 || data.Length > options.MaxUploadBytes)
            throw new VehicleImageException("image_size_limit");
        var format = ImageSignature.Detect(data.Span);
        if (!await slots.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken))
            throw new VehicleImageException("image_processing_busy");
        DirectoryInfo? directory = null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.ProcessingTimeout);
        try
        {
            directory = Directory.CreateTempSubdirectory("cartrack-image-");
            var input = Path.Combine(directory.FullName, $"input.{Extension(format)}");
            var output = Path.Combine(directory.FullName, "image.webp");
            var thumbnail = Path.Combine(directory.FullName, "thumbnail.webp");
            await File.WriteAllBytesAsync(input, data, timeout.Token);
            var header = await ReadHeaderAsync(input, timeout.Token);
            if (header.Loader != Loader(format))
                throw new VehicleImageException("image_unsupported_format");
            if (header.Pages > 1 || header.PageHeight is { } pageHeight && pageHeight != header.Height)
                throw new VehicleImageException("image_multiple_frames");
            if (header.Width <= 0 || header.Height <= 0 || (long)header.Width * header.Height > options.MaxInputPixels)
                throw new VehicleImageException("image_pixel_limit");
            await ThumbnailAsync(input, output, options.MaxEdgePixels, timeout.Token);
            await ThumbnailAsync(input, thumbnail, options.ThumbnailMaxEdgePixels, timeout.Token);
            var optimized = await ReadHeaderAsync(output, timeout.Token);
            var small = await ReadHeaderAsync(thumbnail, timeout.Token);
            if (optimized.Loader != "webpload" || small.Loader != "webpload" || optimized.Pages > 1 || small.Pages > 1 ||
                Math.Max(optimized.Width, optimized.Height) > options.MaxEdgePixels || Math.Max(small.Width, small.Height) > options.ThumbnailMaxEdgePixels ||
                optimized.HasPrivateMetadata || small.HasPrivateMetadata)
                throw new VehicleImageException("image_processing_failed");
            return new ProcessedVehicleImage(await ReadOutputAsync(output, timeout.Token), await ReadOutputAsync(thumbnail, timeout.Token), optimized.Width, optimized.Height);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new VehicleImageException("image_processing_timeout");
        }
        catch (Win32Exception)
        {
            throw new VehicleImageException("image_processing_unavailable");
        }
        finally
        {
            try { directory?.Delete(recursive: true); }
            finally { slots.Release(); }
        }
    }

    private async Task<byte[]> ReadOutputAsync(string path, CancellationToken cancellationToken)
    {
        var length = new FileInfo(path).Length;
        if (length <= 0 || length > options.MaxUploadBytes)
            throw new VehicleImageException("image_size_limit");
        return await File.ReadAllBytesAsync(path, cancellationToken);
    }

    private static async Task ThumbnailAsync(string input, string output, int edge, CancellationToken cancellationToken)
    {
        var size = edge.ToString(CultureInfo.InvariantCulture);
        _ = await RunAsync("vips", ["thumbnail", input, output + "[Q=85,keep=none]", size, "--height", size, "--size", "down", "--fail-on", "error"], cancellationToken);
    }

    private static async Task<ImageHeader> ReadHeaderAsync(string path, CancellationToken cancellationToken)
    {
        var output = await RunAsync("vipsheader", ["-a", path], cancellationToken);
        var fields = output.Split('\n').Select(line => line.Split(':', 2)).Where(parts => parts.Length == 2)
            .GroupBy(parts => parts[0].Trim(), StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First()[1].Trim(), StringComparer.Ordinal);
        int ReadInt(string key, int fallback = 0) => int.TryParse(fields.GetValueOrDefault(key), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : fallback;
        return new ImageHeader(ReadInt("width"), ReadInt("height"), ReadInt("n-pages", 1), fields.ContainsKey("page-height") ? ReadInt("page-height") : null,
            fields.GetValueOrDefault("vips-loader"), fields.Keys.Any(key => key.StartsWith("exif", StringComparison.OrdinalIgnoreCase) || key.StartsWith("xmp", StringComparison.OrdinalIgnoreCase) || key.StartsWith("iptc", StringComparison.OrdinalIgnoreCase)));
    }

    private static async Task<string> RunAsync(string executable, string[] arguments, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        start.Environment["VIPS_CONCURRENCY"] = "1";
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new VehicleImageException("image_processing_unavailable");
        var output = DrainAsync(process.StandardOutput, capture: true);
        var errors = DrainAsync(process.StandardError, capture: false);
        try { await process.WaitForExitAsync(cancellationToken); }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) when (process.HasExited) { }
            await process.WaitForExitAsync(CancellationToken.None);
            throw;
        }
        finally { await Task.WhenAll(output, errors); }
        if (process.ExitCode != 0)
            throw new VehicleImageException("image_invalid_format");
        return await output;
    }

    private static async Task<string> DrainAsync(StreamReader reader, bool capture)
    {
        var result = new StringBuilder();
        var buffer = new char[2048];
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory())) > 0)
            if (capture && result.Length < 65536) result.Append(buffer, 0, Math.Min(count, 65536 - result.Length));
        return result.ToString();
    }

    private static string Extension(SourceImageFormat format) => format switch { SourceImageFormat.Jpeg => "jpg", SourceImageFormat.Png => "png", SourceImageFormat.Webp => "webp", SourceImageFormat.Heic => "heic", _ => throw new ArgumentOutOfRangeException(nameof(format)) };
    private static string Loader(SourceImageFormat format) => format switch { SourceImageFormat.Jpeg => "jpegload", SourceImageFormat.Png => "pngload", SourceImageFormat.Webp => "webpload", SourceImageFormat.Heic => "heifload", _ => throw new ArgumentOutOfRangeException(nameof(format)) };
    private sealed record ImageHeader(int Width, int Height, int Pages, int? PageHeight, string? Loader, bool HasPrivateMetadata);
    public void Dispose() => slots.Dispose();
}
