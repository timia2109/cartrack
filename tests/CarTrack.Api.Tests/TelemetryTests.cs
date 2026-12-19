using System.IO.Compression;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using CarTrack.Api.Telemetry;
using OpenTelemetry.Metrics;
using Xunit;
using CarTrack.IntegrationTests;

namespace CarTrack.Api.Tests;

public sealed class TelemetryTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OptionalMetricsContainOnlyRouteTemplateAndBoundedHttpDimensions()
    {
        var sent = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var collectorBuilder = WebApplication.CreateSlimBuilder();
        collectorBuilder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        await using var collector = collectorBuilder.Build();
        collector.MapPost("/v1/metrics", async (HttpContext context) =>
        {
            var stream = context.Request.Body;
            if (context.Request.Headers.ContentEncoding == "gzip")
                stream = new GZipStream(stream, CompressionMode.Decompress, leaveOpen: true);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, context.RequestAborted);
            sent.TrySetResult(buffer.ToArray());
            return Results.Bytes([], "application/x-protobuf");
        });
        await collector.StartAsync(Token);
        var address = collector.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        var connectionString = await postgres.CreateDatabaseAsync(Token);

        await using (var disabled = CarTrackTestHost.Create(connectionString))
        {
            using var disabledClient = disabled.CreateClient();
            using var live = await disabledClient.GetAsync("/health/live", Token);
            Assert.Equal(HttpStatusCode.OK, live.StatusCode);
            Assert.Null(disabled.Services.GetRequiredService<CarTrackTelemetry>().Provider);
        }
        await using var host = CarTrackTestHost.Create(connectionString).WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Telemetry:OtlpMetricsEndpoint"] = $"{address}/v1/metrics",
            })));
        using var client = host.CreateClient();
        using var ready = await client.GetAsync("/health/ready", Token);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        var privateId = Guid.CreateVersion7();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/vehicles/{privateId}?q=PRIVATE-FICTIONAL-PLATE");
        request.Headers.Add("X-Example-Private", "PRIVATE-FICTIONAL-TOKEN");
        using var denied = await client.SendAsync(request, Token);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        var provider = host.Services.GetRequiredService<CarTrackTelemetry>().Provider;
        Assert.NotNull(provider);
        Assert.True(provider.ForceFlush(10_000));
        var payload = Encoding.UTF8.GetString(await sent.Task.WaitAsync(TimeSpan.FromSeconds(15), Token));
        Assert.Contains("cartrack.http.request.duration", payload);
        Assert.Contains("http.route", payload);
        Assert.Contains("/api/v1/vehicles/{id:guid}", payload);
        Assert.DoesNotContain(privateId.ToString(), payload);
        Assert.DoesNotContain("PRIVATE-FICTIONAL", payload);
        Assert.DoesNotContain("X-Example-Private", payload);
        await collector.StopAsync(Token);
    }
}
