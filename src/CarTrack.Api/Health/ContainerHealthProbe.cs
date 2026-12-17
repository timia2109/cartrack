using System.Net;

namespace CarTrack.Api.Health;

internal static class ContainerHealthProbe
{
    public static async Task<int> CheckAsync()
    {
        using var client = new HttpClient(new SocketsHttpHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
        })
        {
            Timeout = TimeSpan.FromSeconds(4),
        };

        try
        {
            using var response = await client.GetAsync("http://127.0.0.1:8080/health/ready",
                HttpCompletionOption.ResponseHeadersRead);
            return response.StatusCode == HttpStatusCode.OK ? 0 : 1;
        }
        catch (HttpRequestException)
        {
            return 1;
        }
        catch (OperationCanceledException)
        {
            return 1;
        }
    }
}
