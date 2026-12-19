using System.Diagnostics;
using System.Diagnostics.Metrics;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;

namespace CarTrack.Api.Telemetry;

public sealed class CarTrackTelemetry : IDisposable
{
    public MeterProvider? Provider { get; }

    public CarTrackTelemetry(IConfiguration configuration)
    {
        var endpoint = configuration["Telemetry:OtlpMetricsEndpoint"];
        if (string.IsNullOrWhiteSpace(endpoint))
            return;
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
            string.IsNullOrEmpty(uri.Host) || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new InvalidOperationException("Telemetry__OtlpMetricsEndpoint must be an absolute HTTP(S) endpoint without credentials or a query string.");

        Provider = OpenTelemetry.Sdk.CreateMeterProviderBuilder()
            .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("CarTrack",
                serviceVersion: typeof(CarTrackTelemetry).Assembly.GetName().Version?.ToString(3)))
            .AddMeter(CarTrackRequestMetrics.MeterName)
            .AddOtlpExporter(options =>
            {
                options.Protocol = OtlpExportProtocol.HttpProtobuf;
                options.Endpoint = uri;
            })
            .Build();
    }

    public void Dispose() => Provider?.Dispose();
}

internal sealed class CarTrackRequestMetrics
{
    public const string MeterName = "CarTrack.Requests";
    private readonly Histogram<double> duration;

    public CarTrackRequestMetrics(IMeterFactory meters)
    {
        var meter = meters.Create(MeterName);
        duration = meter.CreateHistogram<double>("cartrack.http.request.duration", "s", "Duration of incoming HTTP requests.");
    }

    public void Record(HttpContext context, long startedAt, int statusCode)
    {
        var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unmatched";
        var method = context.Request.Method is "GET" or "HEAD" or "POST" or "PUT" or "PATCH" or "DELETE" or "OPTIONS"
            ? context.Request.Method : "OTHER";
        duration.Record(Stopwatch.GetElapsedTime(startedAt).TotalSeconds,
            new KeyValuePair<string, object?>("http.route", route),
            new KeyValuePair<string, object?>("http.request.method", method),
            new KeyValuePair<string, object?>("http.response.status_code", statusCode));
    }
}

internal sealed class CarTrackRequestMetricsMiddleware(RequestDelegate next, CarTrackRequestMetrics metrics)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var started = Stopwatch.GetTimestamp();
        var failed = false;
        try { await next(context); }
        catch
        {
            failed = true;
            throw;
        }
        finally
        {
            metrics.Record(context, started, failed ? StatusCodes.Status500InternalServerError : context.Response.StatusCode);
        }
    }
}
