using CarTrack.Application.Images;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class LimitedImageReadTests
{
    [Theory]
    [InlineData(20_000_000, 20_000_000, true)]
    [InlineData(20_000_001, 20_000_000, false)]
    [InlineData(64, 64, true)]
    [InlineData(65, 64, false)]
    public async Task KnownAndUnknownLengthStreamsRespectTheConfiguredByteLimit(int length, int limit, bool accepted)
    {
        foreach (var knownLength in new long?[] { null, length })
        {
            using var stream = new MemoryStream(new byte[length]);
            if (accepted)
                Assert.Equal(length, (await LimitedImageRead.ReadAsync(stream, limit, knownLength, TestContext.Current.CancellationToken)).Length);
            else
                Assert.Equal("image_size_limit", (await Assert.ThrowsAsync<VehicleImageException>(() =>
                    LimitedImageRead.ReadAsync(stream, limit, knownLength, TestContext.Current.CancellationToken))).Code);
        }
    }
}
